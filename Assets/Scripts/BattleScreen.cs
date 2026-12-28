using System.Collections.Generic; // 일시정지 중 예약한 명령을 보관한다.
using UnityEngine; // 전장 화면과 마우스 판정을 제어한다.
using UnityEngine.EventSystems; // UI 입력과 전장 입력을 구분한다.
using UnityEngine.InputSystem; // 마우스와 키보드 동작을 조회한다.
using UnityEngine.UI; // 전투 정보와 버튼을 표시한다.

namespace ProjectD // 전장 조작과 HUD를 연결한다.
{
    public sealed class BattleScreen : PanelUI // 한 번의 훈련 작전을 실행한다.
    {
        Defense battle; // 전투 규칙과 개체 상태를 참조한다.
        TrainingMap map; // 현재 훈련의 설정을 읽는다.
        District city; // 전장과 카메라를 관리한다.
        BattleView view; // 개체 움직임과 사격을 표시한다.
        Defense.Actor selected; // 선택한 시설을 기록한다.
        int slot = -1; // 배치할 시설이 없으면 음수를 사용한다.
        Vector2Int direction = Vector2Int.up; // 훈련소 출구와 회전 방향을 기억한다.
        Vector3 focus; // 제한된 카메라의 중심 좌표를 저장한다.
        float carry, messageUntil, nextLabel; // 판정과 화면 갱신 시점을 분리한다.
        bool paused, fast, ended; // 시간 제어와 결과 상태를 구분한다.
        Text health, wave, economy, hint, status, actionText, pauseText, speedText, gateText; // 자주 바뀌는 문구를 재사용한다.
        Image hpFill; // 지휘소의 체력 비율을 표시한다.
        Button action, recall, start; // 선택에 따라 가능한 명령을 조정한다.
        readonly Queue<System.Action> pending = new(); // 전술 일시정지 중 등록한 순서를 유지한다.
        static readonly TextAnchor Center = TextAnchor.MiddleCenter; // 상태 문구를 중앙에 배치한다.
        bool Ready => battle.State == Defense.Phase.Ready; // 준비와 점검을 구분한다.

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 진입 시 전투 화면을 자동 구성한다.
        static void Listen() // 장면 이벤트를 구독한다.
        {
            SceneFlow.Ready += name => // 로딩이 끝난 장면을 확인한다.
            {
                if (name == "Battle") new GameObject("BattleRoot").AddComponent<BattleScreen>().Open(); // 전투에 들어올 때마다 새 전장을 만든다.
            };
        }
        void Open() // 전투 자료와 화면을 연결한다.
        {
            map = TrainingMap.Read(); // 현재 전장의 데이터만 불러온다.
            battle = new Defense(map); // 시작 체력과 자원을 지급한다.
            city = gameObject.AddComponent<District>(); // 전장 객체를 준비한다.
            city.Build(map, false); // 고정된 쿼터뷰로 전장을 만든다.
            view = gameObject.AddComponent<BattleView>(); // 모형 표시기를 생성한다.
            view.Bind(city, battle); // 판정 이벤트를 모형에 연결한다.
            Setup(); // 공통 캔버스를 준비한다.
            Box(20,20,380,95,Ink).raycastTarget = true; // 지휘소 패널 뒤의 클릭을 차단한다.
            Box(20,20,6,95,Mint); // 아군 상태를 나타낸다.
            health = Label("",46,26,340,47,25,Light,true); // 지휘소 체력을 숫자로 보여준다.
            Box(46,81,326,10,Slate); // 체력 막대 배경을 그린다.
            hpFill = Box(46,81,326,10,Mint); // 지휘소 내구도에 맞춰 채운다.
            Box(513,20,574,95,Ink).raycastTarget = true; // 웨이브 정보 영역을 고정한다.
            wave = Label("",521,23,558,50,27,Light,true,Center); // 웨이브 번호를 표시한다.
            status = Label("",521,68,558,36,18,Mint,true,Center); // 현재 전투 진행 상태를 알린다.
            Box(1115,20,465,95,Ink).raycastTarget = true; // 우측 상단에 자원을 모은다.
            economy = Label("",1125,28,445,79,21,Gold,true,Center); // 세 재화의 보유량을 보여준다.
            Box(20,126,327,47,Hex("081321E8")); // 목표를 읽기 쉽게 바탕을 그린다.
            Label(L("주 목표    /    지휘소 방어","OBJECTIVE    /    Defend HQ"),35,129,304,40,18,Light,true); // 방어 목표를 고정 표시한다.
            Box(1253,126,327,47,Hex("081321E8")); // 포탈 체력 영역을 구분한다.
            gateText = Label("",1260,129,313,40,19,Coral,true,Center); // 포탈을 공격할 때 남은 체력을 보여준다.
            Box(20,754,1560,126,Ink).raycastTarget = true; // 조작 패널을 전장과 구분한다.
            hint = Label("",42,759,1516,37,19,Dim,true,Center); // 설치 오류와 단축키를 안내한다.
            for (int i = 0; i < map.sites.Length; i++) // 설치 가능한 시설을 하단에 배치한다.
            {
                int index = i; // 각 버튼이 고유한 슬롯을 가리키게 한다.
                var s = map.sites[i]; // 이름과 실제 비용을 가져온다.
                Btn($"{s.Name}   ·   {s.cost}",39 + i * 172,804,162,60,() => Pick(index)); // 비용을 표시하고 설치 모드로 바꾼다.
            }
            action = Btn("",555,804,212,60,Order); // 강화와 소총수 출격을 선택에 따라 제공한다.
            actionText = action.GetComponentInChildren<Text>(); // 명령 설명을 갱신한다.
            recall = Btn(L("회수","Recall"),777,804,108,60,Recall); // 회수할 시설을 다시 확인한다.
            pauseText = Btn("Ⅱ",904,804,95,60,Pause).GetComponentInChildren<Text>(); // 전술 일시정지를 전환한다.
            speedText = Btn("1x",1009,804,83,60,Speed).GetComponentInChildren<Text>(); // 배속을 전환한다.
            Btn(L("메뉴","Menu"),1102,804,103,60,Menu); // 작전 복귀 또는 포기를 요청한다.
            start = Btn(Words.Start,1225,804,335,60,AskStart,true); // 준비 시간이 끝나기 전에 전투를 시작한다.
            Refresh(); // 입력 전에 초기 상태를 적용한다.
        }

        void AskStart() // 조기 시작을 확인한다.
        {
            if (Ready && !paused) Confirm(L("지금 웨이브를 시작할까요?","Start this wave now?"), Words.Start, () => battle.BeginWave(), Words.Cancel); // 취소 시 준비를 유지한다.
        }
        void Menu() => Confirm(L("전투를 포기하고 로비로 돌아갈까요?","Abandon the operation and return to the lobby?"), Words.Lobby, () => SceneFlow.Instance.Go("Lobby"), L("전투 복귀","Resume")); // 전투를 계속하거나 포기한다.
        void Speed() => fast = !fast; // 현재 배속을 바꾼다.
        void Pause() // 전투 시간을 정지하거나 재개한다.
        {
            paused = !paused; // 카메라는 계속 사용할 수 있도록 전투 시간만 정지한다.
            if (!paused) while (pending.Count > 0) pending.Dequeue().Invoke(); // 재개 시 주문을 순서대로 재검사한다.
        }
        void Request(System.Action command) // 전술 일시정지 상태를 반영한다.
        {
            if (paused) pending.Enqueue(command); else command(); // 실행 시점에만 자원을 계산한다.
        }
        void Pick(int index) // 배치할 시설을 선택한다.
        {
            slot = index; // 다음 클릭에 사용할 슬롯을 기록한다.
            selected = null; // 기존 시설 선택을 해제한다.
            messageUntil = 0; // 지난 오류의 안내를 지운다.
        }
        void Notice(string message) // 일시적으로 안내를 표시한다.
        {
            hint.text = message; // 상황에 맞는 문구를 알린다.
            messageUntil = Time.unscaledTime + 1.8f; // 짧은 시간 뒤 일반 도움말로 돌아간다.
        }
        void Order() // 선택한 시설에 명령한다.
        {
            var target = selected; // 대기열에 넣을 대상을 고정한다.
            if (target == null) return; // 선택한 시설이 없으면 실행하지 않는다.
            if (target.kind == 2) Request(() => { if (!battle.Train(target)) Notice(L("전투 중 훈련소와 인력을 확인하세요","Check battle status, barracks and personnel")); }); // 전투 중 소총수를 생산한다.
            else Request(() => { if (!battle.Upgrade(target)) Notice(L("강화 한도 또는 에너지를 확인하세요","Check level cap and energy")); }); // 강화 단계와 비용을 다시 검사한다.
        }
        void Recall() // 회수로 인한 손실을 안내한다.
        {
            var target = selected; // 선택한 시설을 기억한다.
            Confirm(L("시설을 회수할까요? 에너지는 반환되지 않습니다.","Recall this facility without an energy refund?"),L("회수","Recall"),() => Request(() => battle.Recall(target)),Words.Cancel); // 확인을 받은 시설만 제거한다.
        }
        void Refresh() // 버튼과 수치의 상태를 함께 갱신한다.
        {
            if (selected != null && !battle.allies.Contains(selected)) selected = null; // 파괴된 시설의 선택을 해제한다.
            health.text = L("지휘소","HQ") + $"     {battle.HQ}  /  {map.hq}"; // 실제 남은 내구도를 표시한다.
            hpFill.rectTransform.sizeDelta = new Vector2(326f * battle.HQ / map.hq, 10); // 남은 내구도만큼 막대를 그린다.
            hpFill.color = battle.HQ <= 1 ? Coral : Mint; // 한 번 더 피격되면 패배하는 상태를 경고한다.
            wave.text = $"WAVE    {battle.Number + 1:00}   /   {map.waves.Length:00}"; // 전체 진행률을 표시한다.
            string phase = Ready ? battle.Number == 0 ? L("배치 준비","PREPARE") : L("중간 점검","REGROUP") : L("교전 중","ACTIVE"); // 전투 국면을 표기한다.
            int sec = Mathf.CeilToInt(battle.Timer); // 준비시간 표시를 초 단위로 올림한다.
            status.text = paused ? L("전술 정지   /   예약 ","PAUSED   /   QUEUED ") + pending.Count : $"{phase}     {sec/60:00} : {sec%60:00}     /     {Words.Sector}"; // 일시정지 중에는 예약 건수를 보여준다.
            gateText.text = L("포탈","RIFT") + $"    {battle.Portal} / {battle.Wave.portal}"; // 포탈의 현재 체력을 갱신한다.
            economy.text = L($"인력  {(int)battle.People}     에너지  {(int)battle.Energy}     기력  {map.stamina}", $"Crew  {(int)battle.People}     Energy  {(int)battle.Energy}     Focus  {map.stamina}"); // 훈련에서 사용하는 자원량을 표시한다.
            bool camp = selected?.kind == 2; // 선택 시설이 훈련소인지 확인한다.
            actionText.text = selected == null ? L("시설 선택","Select facility") : camp ? map.rifle.Name + "  ·  " + map.rifle.cost : selected.level == map.levelMax ? "MAX" : L("강화","Upgrade") + "  ·  " + map.upgradeCost; // 선택에 맞는 행동과 비용을 표시한다.
            action.interactable = selected != null && (camp ? !Ready && battle.People >= map.rifle.cost : selected.level < map.levelMax && battle.Energy >= map.upgradeCost); // 수행 불가능한 명령은 비활성화한다.
            recall.interactable = selected != null; // 선택한 시설만 회수한다.
            start.interactable = Ready && !paused; // 이미 전투 중이면 재시작할 수 없다.
            start.GetComponentInChildren<Text>().text = Ready ? Words.Start : L("처치  ","Eliminated  ") + battle.Kills; // 전투 중에는 처치 기록을 보여준다.
            speedText.text = fast ? "2x" : "1x"; // 현재 배속을 확인한다.
            pauseText.text = paused ? L("재개","Play") : L("정지","Pause"); // 다음 시간 조작을 안내한다.
            if (Time.unscaledTime < messageUntil || slot >= 0) return; // 설치 모드와 안내 메시지를 우선한다.
            if (selected == null) hint.text = L("시설 선택 후 빈칸 클릭     /     우클릭 취소     /     이동 WASD     /     확대 휠     /     정지 Space     /     배속 T","Pick a facility, click a tile    /    Cancel RMB    /    Pan WASD    /    Zoom wheel    /    Pause Space    /    Speed T"); // 기본 조작을 안내한다.
            else hint.text = $"{selected.stats.Name}   Lv.{selected.level}     HP {selected.hp}/{selected.max}    " + (camp ? L("전투 중 소총수 버튼 또는 숫자 1로 출격","During a wave click Rifleman or press 1") : L("사거리  ","Range  ") + selected.stats.range); // 선택한 시설의 정보를 표시한다.
        }
        void Controls() // 조작 우선순위를 적용하고 포인터를 맵에 투영한다.
        {
            var k = Keyboard.current; // 연결된 키보드를 읽는다.
            var m = Mouse.current; // 마우스 좌표와 버튼을 읽는다.
            bool ui = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(); // UI 위에서는 전장 클릭을 차단한다.
            if (k != null) // 키보드 단축키를 적용한다.
            {
                if (k.escapeKey.wasPressedThisFrame) { Menu(); return; } // 메뉴가 다른 명령보다 우선한다.
                if (k.spaceKey.wasPressedThisFrame) Pause(); // 전술 일시정지를 전환한다.
                if (k.tKey.wasPressedThisFrame) Speed(); // 배속을 바꾼다.
                if (k.rKey.wasPressedThisFrame) direction = new Vector2Int(direction.y, -direction.x); // 훈련소를 시계 방향으로 90도 회전한다.
                if (k.shiftKey.isPressed) // 시설 슬롯을 빠르게 선택한다.
                {
                    if (k.digit1Key.wasPressedThisFrame) Pick(0); // 초소를 선택한다.
                    if (k.digit2Key.wasPressedThisFrame) Pick(1); // 대포를 선택한다.
                    if (k.digit3Key.wasPressedThisFrame) Pick(2); // 훈련소를 선택한다.
                }
                else if (k.digit1Key.wasPressedThisFrame && selected?.kind == 2) Order(); // 훈련소에 소총수 출격을 요청한다.
                float dx = k.dKey.ReadValue() - k.aKey.ReadValue(); // 좌우 이동량을 구한다.
                float dz = k.wKey.ReadValue() - k.sKey.ReadValue(); // 위아래 이동량을 구한다.
                focus += Quaternion.Euler(0, city.Eye.transform.eulerAngles.y, 0) * new Vector3(dx, 0, dz) * (8 * Time.unscaledDeltaTime); // 카메라 방향을 기준으로 이동한다.
                if (k.fKey.wasPressedThisFrame) focus = District.World(map.path[^1]); // 지휘소로 화면을 이동한다.
                focus.x = Mathf.Clamp(focus.x, -map.halfWidth, map.halfWidth); // 좌우 범위를 제한한다.
                focus.z = Mathf.Clamp(focus.z, -map.halfDepth, map.halfDepth); // 상하 범위를 제한한다.
                city.Look(focus); // 이동을 반영한다.
            }
            if (m == null) return; // 포인터가 없을 때 입력을 생략한다.
            if (m.rightButton.wasPressedThisFrame) Pick(-1); // 비용 없이 배치와 선택을 취소한다.
            if (!ui) city.Eye.orthographicSize = Mathf.Clamp(city.Eye.orthographicSize - Mathf.Clamp(m.scroll.ReadValue().y, -1, 1) * .65f, map.zoomMin, map.zoomMax); // 맵 설정 안에서 확대와 축소를 적용한다.
            Ray ray = city.Eye.ScreenPointToRay(m.position.ReadValue()); // 화면의 위치에서 전장 방향으로 투영한다.
            if (!new Plane(Vector3.up, 0).Raycast(ray, out float depth)) return; // 바닥 평면을 찾는다.
            Vector3 hit = ray.GetPoint(depth); // 바닥의 월드 좌표를 구한다.
            Vector2Int tile = new(Mathf.RoundToInt(hit.x), Mathf.RoundToInt(hit.z)); // 가장 가까운 타일 중심으로 맞춘다.
            if (slot >= 0) // 시설 배치를 미리 보여준다.
            {
                int type = slot; // 예약 시에도 시설 종류를 유지한다.
                var dir = direction; // 예약 시에도 출구 방향을 유지한다.
                string reason = battle.Denied(type, tile, dir); // 실제 설치 조건을 검사한다.
                city.Highlight(true, tile, reason == null); // 설치 중인 칸을 표시한다.
                view.Show(tile, !ui && map.Inside(tile) ? type : -1, dir, reason != null); // 사거리와 출구를 표시한다.
                string help = type == 2 ? L("도로 옆 설치   /   R 출구 회전   /   노란 칸을 도로에 맞추세요","Beside road   /   R rotates the yellow exit onto the road") : L("빈칸 클릭으로 설치   /   우클릭 취소","Click a free tile   /   RMB to cancel"); // 시설별 배치 방법을 안내한다.
                hint.text = map.sites[type].Name + "    /    " + (ui || !map.Inside(tile) ? help : reason ?? help); // 불가 사유를 우선 표시한다.
                if (!ui && reason == null && m.leftButton.wasPressedThisFrame) // 가능한 타일에서만 요청을 보낸다.
                {
                    Pick(-1); // 연속 클릭에 의한 중복 설치를 막는다.
                    Request(() => { selected = battle.Place(type, tile, dir); if (selected == null) Notice(L("배치 조건이 바뀌었습니다","Placement no longer valid")); }); // 실행 시 다시 검사하고 선택한다.
                }
            }
            else // 타일에 이미 있는 시설을 선택한다.
            {
                if (!ui && m.leftButton.wasPressedThisFrame) selected = battle.Site(tile); // 빈칸을 누르면 선택을 해제한다.
                city.Highlight(false, tile, false); // 일반 바닥으로 되돌린다.
                var chosen = selected == null ? tile : Vector2Int.RoundToInt(selected.pos); // 선택한 위치를 조회한다.
                view.Show(chosen, selected?.kind ?? -1, selected?.kind == 2 ? map.path[selected.entry] - chosen : direction, false); // 선택 시설의 상세 범위를 표시한다.
            }
        }
        void Update() // 조작과 게임 시간 및 결과를 연결한다.
        {
            if (ended || Blocked) return; // 팝업과 로딩 중에는 상태를 유지한다.
            Controls(); // 배치와 시간 제어를 적용한다.
            if (Blocked) return; // 방금 연 팝업 뒤에서 시간을 진행하지 않는다.
            float delta = paused ? 0 : Time.deltaTime * (fast ? 2 : 1); // 전술 일시정지와 배속을 적용한다.
            carry += delta; // 남은 시간을 다음 프레임과 합친다.
            while (carry >= .02f) // 50Hz 단위로 전투를 처리한다.
            {
                battle.Tick(.02f); // 이동과 공격을 동일한 순서로 진행한다.
                carry -= .02f; // 처리한 시간을 차감한다.
            }
            view.Draw(delta); // 모델을 새 좌표로 이동한다.
            if (Time.unscaledTime >= nextLabel) { Refresh(); nextLabel = Time.unscaledTime + .08f; } // 매 프레임 문자열 생성을 피한다.
            if (battle.State == Defense.Phase.Victory || battle.State == Defense.Phase.Defeat) Result(); // 승패를 한 번만 표시한다.
        }
        void Result() // 결과 확인과 재도전 경로를 제공한다.
        {
            ended = true; // 전장 명령을 잠근다.
            Refresh(); // 마지막 체력과 처치 수를 표시한다.
            bool won = battle.State == Defense.Phase.Victory; // 지휘소 생존 여부를 판정한다.
            var panel = Box(-2000,-2000,5600,4900,Hex("06101EEB")); // 전장 위에 결과 배경을 표시한다.
            panel.raycastTarget = true; // 배경 조작을 막는다.
            Label(won ? L("방어 성공","VICTORY") : L("지휘소 함락","DEFEAT"),340,264,920,112,68,won ? Mint : Coral,true,Center); // 결과를 구분한다.
            Label($"WAVE  {battle.Number + 1} / {map.waves.Length}      ·      " + L($"처치 {battle.Kills}      ·      포탈 파괴 {battle.Rifts}", $"Kills {battle.Kills}      ·      Rifts {battle.Rifts}"),350,389,900,60,25,Light,true,Center); // 작전 통계를 표시한다.
            Btn(Words.Lobby,495,512,292,76,() => SceneFlow.Instance.Go("Lobby")); // 로비로 복귀한다.
            Btn(Words.Retry,812,512,292,76,() => SceneFlow.Instance.Go("Battle"),true); // 초기 자원으로 전장을 다시 연다.
        }
    }
}
