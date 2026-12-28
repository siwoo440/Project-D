using System.Collections.Generic; // 일시정지 명령 대기열
using UnityEngine; // 전장 화면과 입력 처리
using UnityEngine.EventSystems; // 화면과 전장 클릭 구분
using UnityEngine.UI; // 전투 정보와 버튼 표시

namespace ProjectD // 전장 조작과 화면 연결
{
    public sealed class BattleScreen : PanelUI // 훈련 작전 실행
    {
        BattleManager manager; // 전장 관리자 참조
        Defense battle; // 전투 규칙과 개체 상태
        TrainingMap map; // 현재 훈련 설정
        District city; // 전장과 카메라
        BattleView view; // 이동과 사격 표시
        Defense.Actor selected; // 선택한 시설
        int slot = -1; // 배치 슬롯 미선택 상태
        Vector2Int direction = Vector2Int.up; // 훈련소 출구 방향
        Vector3 focus; // 카메라 중심 좌표
        float messageUntil, nextLabel; // 전투 판정과 화면 갱신 시각
        bool paused, fast, ended; // 정지와 배속 및 결과 상태
        Text health, wave, enemyCount, hint, status, gateText, pauseText, speedText, startText; // 전투 정보와 시간 조작 문구
        Text crewText, energyText, focusText, trainText, upgradeText, recallText; // 재화와 시설 명령 문구
        Image hpFill; // 지휘소 체력 막대
        Button train, upgrade, recall, start; // 시설 명령과 웨이브 버튼
        BattleHudGraphic pauseIcon; // 정지와 재개 기호
        BattleHudGraphic[] cards; // 선택 표시용 카드 테두리
        Text[] prices; // 시설별 배치 비용
        static readonly Color HudNavy = Hex("11283BEA"); // 반투명 남색 패널
        static readonly Color HudEdge = Hex("74CECBCD"); // 연청록색 테두리
        static readonly Color HudBlue = Hex("285C88F5"); // 보조 명령 표시색
        static readonly Color HudOrange = Hex("FFA346"); // 웨이브 명령 강조색
        static readonly Color ActiveCard = Hex("1E5C66F2"); // 선택 카드 배경색
        readonly Queue<System.Action> pending = new(); // 예약 명령 실행 순서
        static readonly TextAnchor Center = TextAnchor.MiddleCenter; // 상태 문구 중앙 정렬
        bool Ready => battle.State == Defense.Phase.Ready; // 배치 준비 여부

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 전투 화면 자동 구성
        static void Listen() // 장면 이벤트 구독
        {
            SceneFlow.Ready += name => // 로딩 완료 장면 확인
            {
                if (name == "Battle") new GameObject("BattleRoot").AddComponent<BattleScreen>().Open(); // 전투 진입 시 전장 생성
            };
        }
        void Open() // 전투 자료와 화면 연결
        {
            map = TrainingMap.Read(); // 훈련 지도 로드
            manager = gameObject.AddComponent<BattleManager>(); // 전장 관리 책임 분리
            manager.Prepare(map); // 노드와 모델 조립
            battle = manager.State; // 전투 규칙 연결
            city = manager.City; // 지면 기준 60도 시점
            view = manager.View; // 선택과 배치 미리보기
            Setup(); // 공통 캔버스
            root.parent.name = "UIRoot"; // 전투 UI 전용 계층
            DrawObjectives(); // 지휘소와 웨이브 상태 배치
            DrawResources(); // 재화와 시간 조작 배치
            DrawConstruction(); // 시설과 명령 카드 배치
            Refresh(); // 입력 전 초기 상태 표시
        }

        void AskStart() // 조기 전투 개시 확인
        {
            if (Ready && !paused) Confirm(L("지금 웨이브를 시작할까요?","Start this wave now?"), Words.Start, () => battle.BeginWave(), Words.Cancel); // 승인 시 웨이브 진행
        }
        void Menu() => Confirm(L("전투를 포기하고 로비로 돌아갈까요?","Abandon the operation and return to the lobby?"), Words.Lobby, () => SceneFlow.Instance.Go("Lobby"), L("전투 복귀","Resume")); // 전투 복귀와 포기 선택
        void Speed() => fast = !fast; // 전투 배속 전환
        void Pause() // 전술 정지와 재개 처리
        {
            paused = !paused; // 카메라 이동을 허용한 시간 정지
            if (!paused) while (pending.Count > 0) pending.Dequeue().Invoke(); // 재개 시 예약 명령 순차 실행
        }
        void Request(System.Action command) // 명령 예약과 즉시 실행 구분
        {
            if (paused) pending.Enqueue(command); else command(); // 실행 시점의 자원 판정
        }
        void Pick(int index) // 배치할 시설 선택
        {
            slot = index; // 다음 배치 슬롯 저장
            selected = null; // 기존 시설 선택 해제
            messageUntil = 0; // 이전 오류 안내 제거
        }
        void Notice(string message) // 일시 안내 표시
        {
            hint.text = message; // 상황별 안내 문구 적용
            messageUntil = Time.unscaledTime + 1.8f; // 기본 도움말 복귀 시각
        }
        void Order() // 선택한 시설의 명령 처리
        {
            var target = selected; // 예약 대상 고정
            if (target == null) return; // 미선택 명령 무시
            if (target.kind == 2) Request(() => { if (!battle.Train(target)) Notice(L("전투 중 훈련소와 인력을 확인하세요","Check battle status, barracks and personnel")); }); // 교전 중 소총수 출격
            else Request(() => { if (!battle.Upgrade(target)) Notice(L("강화 한도 또는 에너지를 확인하세요","Check level cap and energy")); }); // 강화 단계와 비용 재검사
        }
        void Recall() // 회수 비용 안내
        {
            var target = selected; // 회수 대상 고정
            Confirm(L("시설을 회수할까요? 에너지는 반환되지 않습니다.","Recall this facility without an energy refund?"),L("회수","Recall"),() => Request(() => battle.Recall(target)),Words.Cancel); // 승인한 시설만 회수
        }
        BattleHudGraphic Graphic(BattleHudGraphic.Mark mark, float x, float y, float w, float h, Color tint, Transform parent = null) // 조작 기호와 패널 배치
        {
            var rect = new GameObject(mark.ToString(), typeof(RectTransform)).GetComponent<RectTransform>(); // 그래픽 영역 생성
            rect.SetParent(parent ? parent : root, false); // 기준 부모 지정
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up; // 좌측 상단 기준점
            rect.anchoredPosition = new Vector2(x, -y); // 화면 좌표 변환
            rect.sizeDelta = new Vector2(w, h); // 그래픽 크기 적용
            var graphic = rect.gameObject.AddComponent<BattleHudGraphic>(); // 전투 화면 그래픽 추가
            graphic.Style(mark, tint, HudEdge); // 상태별 색 적용
            graphic.raycastTarget = mark == BattleHudGraphic.Mark.Panel; // 패널 뒤의 전장 클릭 차단
            return graphic; // 갱신용 그래픽 반환
        }

        void Art(string id, float x, float y, float w, float h, Transform parent = null) // 훈련 원화 배치
        {
            var sprite = Resources.Load<Sprite>("TrainingArt/" + id); // 식별자로 스프라이트 조회
            if (!sprite) return; // 누락된 그림 생략
            var image = Box(x, y, w, h, Color.white, parent); // 클릭을 차단하지 않는 그림 영역
            image.name = id; // 계층에 소재 이름 지정
            image.sprite = sprite; // 스프라이트 연결
            image.preserveAspect = true; // 그림 가로세로 비율 유지
        }

        Button HudButton(string title, float x, float y, float w, float h, System.Action command, Color fill, out Text caption) // 전투 전용 버튼 구성
        {
            var button = Btn(title, x, y, w, h, command); // 공통 팝업과 입력 규칙 적용
            button.GetComponent<Image>().color = Color.clear; // 직각 바탕 숨김
            var plate = Graphic(BattleHudGraphic.Mark.Panel, 0, 0, w, h, fill, button.transform); // 버튼 크기의 패널 생성
            plate.transform.SetAsFirstSibling(); // 그림과 문구 뒤로 패널 이동
            button.targetGraphic = plate; // 상태별 색 전환 대상 지정
            var colors = button.colors; // 기존 버튼 색 설정 조회
            colors.normalColor = colors.selectedColor = Color.white; // 기본색과 초점 색 통일
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f); // 포인터 접근 강조색
            colors.pressedColor = new Color(.72f, .82f, .9f); // 누름 상태 명도 조절
            colors.disabledColor = new Color(.54f, .62f, .68f, .86f); // 비활성 버튼 색상
            button.colors = colors; // 상태별 색 전환 적용
            caption = button.GetComponentInChildren<Text>(); // 버튼 식별용 문구 조회
            Fit(caption, 4, 0, w-8, h, 17); // 번역 문구 영역 조절
            return button; // 명령 버튼 반환
        }

        static void Fit(Text label, float x, float y, float w, float h, int size) // 아이콘 옆 문구 배치
        {
            label.rectTransform.anchoredPosition = new Vector2(x, -y); // 버튼 기준 상대 위치
            label.rectTransform.sizeDelta = new Vector2(w, h); // 번역 문구 표시 영역
            label.fontSize = label.resizeTextMaxSize = size; // 기본 글자 크기와 최대 크기 통일
        }

        void DrawObjectives() // 상단 목표와 웨이브 배치
        {
            Graphic(BattleHudGraphic.Mark.Panel, 32, 28, 308, 75, HudNavy); // 지휘소 정보 패널
            Art("HQ_Command", 38, 30, 71, 70); // 지휘소 원화 표시
            Label(L("방어 목표", "OBJECTIVE"), 117, 32, 142, 21, 14, Mint, true); // 방어 목표 표제
            Label(L("지휘소", "Command post"), 117, 52, 144, 29, 21, Light, true); // 방어 건물 이름
            health = Label("", 261, 51, 64, 30, 20, Light, true, TextAnchor.MiddleRight); // 내구도 수치 우측 정렬
            Box(117, 85, 208, 7, Hex("435662")); // 소모된 체력 영역
            hpFill = Box(117, 85, 208, 7, Mint); // 남은 체력 막대
            for (int i = 1; i < map.hq; i++) Box(116 + 208f*i/map.hq, 85, 2, 7, Ink); // 피격 단위 구분선
            Graphic(BattleHudGraphic.Mark.Panel, 587, 30, 421, 55, HudNavy); // 중앙 웨이브 상태 패널
            Label("WAVE", 605, 33, 65, 48, 18, Mint, true, Center); // 웨이브 표제
            wave = Label("", 673, 31, 111, 50, 25, Light, true, Center); // 현재와 전체 웨이브 번호
            Box(795, 42, 1, 31, HudEdge); // 적 수와 웨이브 구분선
            Art("Enemy_Invader", 802, 33, 51, 49); // 침략자 원화 표시
            Label("ENEMY", 855, 33, 76, 48, 18, Coral, true, Center); // 적 표제 강조색
            enemyCount = Label("", 931, 31, 65, 50, 25, Light, true, Center); // 남은 적 수
            Graphic(BattleHudGraphic.Mark.Panel, 607, 90, 381, 35, Hex("091D2BD9")); // 전투 상태와 포탈 정보 패널
            status = Label("", 616, 91, 176, 33, 17, Mint, true, Center); // 준비 시간과 예약 명령 수
            Box(798, 98, 1, 18, HudEdge); // 상태와 포탈 구분선
            Art("Gate_Rift", 809, 92, 31, 31); // 포탈 원화 표시
            gateText = Label("", 843, 91, 135, 33, 16, Light, true, Center); // 포탈 체력 표시
        }

        Text Resource(BattleHudGraphic.Mark icon, string name, float x, Color tint) // 재화 표시 규격 통일
        {
            Graphic(icon, x+9, 41, 23, 23, tint); // 재화별 기호와 색 구분
            Label(name, x+38, 33, 74, 16, 13, tint, true); // 한영 재화 이름
            return Label("", x+38, 47, 76, 25, 20, Light, true); // 수량 표시 영역 반환
        }

        void DrawResources() // 우상단 재화와 시간 조작
        {
            Graphic(BattleHudGraphic.Mark.Panel, 1193, 30, 367, 45, HudNavy); // 재화 세 칸 배경
            crewText = Resource(BattleHudGraphic.Mark.Crew, L("인력", "Crew"), 1198, Mint); // 소총수 출격 인력
            energyText = Resource(BattleHudGraphic.Mark.Energy, L("에너지", "Energy"), 1320, Gold); // 설치와 강화 에너지
            focusText = Resource(BattleHudGraphic.Mark.Focus, L("기력", "Focus"), 1442, Hex("8FC4FF")); // 보유 기력
            for (int i = 0; i < 2; i++) Box(1315+122*i, 39, 1, 27, HudEdge); // 재화 구분선
            var speed = HudButton("1x", 1294, 83, 76, 40, Speed, HudNavy, out speedText); // 배속 버튼 배치
            Graphic(BattleHudGraphic.Mark.Fast, 10, 9, 22, 22, Mint, speed.transform); // 배속 기호 표시
            Fit(speedText, 33, 0, 36, 40, 18); // 배율과 기호 간격 확보
            var pause = HudButton(L("정지", "Pause"), 1377, 83, 90, 40, Pause, HudNavy, out pauseText); // 전술 정지 버튼 배치
            pauseIcon = Graphic(BattleHudGraphic.Mark.Pause, 7, 9, 22, 22, Mint, pause.transform); // 정지와 재개 기호 연결
            Fit(pauseText, 28, 0, 56, 40, 16); // 정지 문구 영역 조절
            var menu = HudButton(L("메뉴", "Menu"), 1474, 83, 86, 40, Menu, HudNavy, out var caption); // 한영 메뉴와 확인창 연결
            Graphic(BattleHudGraphic.Mark.Menu, 9, 10, 20, 20, Light, menu.transform); // 메뉴 목록 기호
            Fit(caption, 29, 0, 52, 40, 16); // 메뉴 이름 표시 영역
        }

        void DrawConstruction() // 하단 시설 카드와 명령 배치
        {
            string[] ids = { "F008_Outpost", "F009_Cannon", "F006_Barracks" }; // 설치 순서별 그림 식별자
            cards = new BattleHudGraphic[map.sites.Length]; // 선택 카드 목록
            prices = new Text[map.sites.Length]; // 시설별 비용 표시 목록
            for (int i = 0; i < map.sites.Length; i++) // 시설 슬롯 순회
            {
                int index = i; // 버튼별 슬롯 번호 고정
                var site = map.sites[i]; // 시설 이름과 비용 조회
                var button = HudButton(site.Name, 37+131*i, 754, 122, 115, () => Pick(index), HudNavy, out var title); // 카드 전체 선택 버튼
                var p = button.transform; // 카드 장식 기준점
                cards[i] = (BattleHudGraphic)button.targetGraphic; // 선택 테두리 등록
                if (i < ids.Length) Art(ids[i], 11, 1, 100, 85, p); // 시설 원화 배치
                Box(6, 6, 54, 23, Hex("05121DF5"), p); // 좌측 상단 비용 배경
                Graphic(BattleHudGraphic.Mark.Energy, 9, 9, 14, 17, Gold, p); // 에너지 비용 기호
                prices[i] = Label(site.cost.ToString(), 23, 6, 34, 23, 16, Gold, true, Center, p); // 시설 설치비 표시
                Box(97, 6, 19, 20, Hex("061420DB"), p); // 우측 슬롯 번호 배경
                Label((i+1).ToString(), 97, 6, 19, 20, 14, Light, true, Center, p); // 단축키 슬롯 번호
                Box(8, 86, 106, 1, HudEdge, p); // 그림과 이름 구분선
                Fit(title, 4, 86, 114, 27, 17); // 카드 하단 이름 영역
            }
            train = HudButton(L("소총수 출격", "Deploy rifleman"), 438, 754, 203, 59, Order, HudBlue, out trainText); // 훈련소 출격 버튼
            Art("U001_Rifleman", 5, 3, 54, 53, train.transform); // 소총수 원화 배치
            Fit(trainText, 59, 2, 136, 29, 17); // 출격 문구 영역
            Graphic(BattleHudGraphic.Mark.Crew, 97, 32, 17, 17, Mint, train.transform); // 인력 비용 기호
            Label(map.rifle.cost.ToString(), 119, 28, 66, 25, 16, Light, true, TextAnchor.MiddleLeft, train.transform); // 소총수 한 명의 출격비
            upgrade = HudButton("", 438, 821, 118, 48, Order, HudBlue, out upgradeText); // 공격 시설 강화 버튼
            Graphic(BattleHudGraphic.Mark.Upgrade, 8, 14, 19, 19, Mint, upgrade.transform); // 강화 화살표 표시
            Fit(upgradeText, 29, 0, 84, 48, 16); // 강화비와 이름 영역
            recall = HudButton(L("회수", "Recall"), 563, 821, 78, 48, Recall, HudNavy, out recallText); // 회수 확인창 연결
            Graphic(BattleHudGraphic.Mark.Panel, 659, 821, 560, 48, Hex("081825D8")).raycastTarget = false; // 도움말 뒤 클릭 허용
            hint = Label("", 667, 822, 544, 46, 15, Light, true, Center); // 설치 사유와 조작 안내 영역
            var home = HudButton(L("지휘소", "HQ"), 1240, 805, 116, 64, () => // 지휘소 시점 이동 버튼
            {
                focus = city.ClampFocus(District.World(map.path[^1])); // 경로 마지막 칸 선택
                city.Look(focus); // 기존 확대율로 지휘소 이동
            }, HudBlue, out var homeText); // 카메라 이동 버튼 색상
            Graphic(BattleHudGraphic.Mark.Aim, 11, 19, 26, 26, Light, home.transform); // 시점 이동 기호 표시
            Fit(homeText, 39, 0, 68, 64, 18); // 지휘소 이름 영역
            start = HudButton(Words.Start, 1366, 805, 194, 64, AskStart, HudOrange, out startText); // 우하단 웨이브 개시 버튼
            ((BattleHudGraphic)start.targetGraphic).Style(BattleHudGraphic.Mark.Panel, HudOrange, Hex("FFD49B"), 2, 9); // 전투 개시 명령 강조색
            Graphic(BattleHudGraphic.Mark.Play, 13, 18, 28, 28, Ink, start.transform); // 전투 개시 방향 표시
            Fit(startText, 44, 0, 139, 64, 21); // 한영 웨이브 문구 영역
        }

        void Refresh() // 전투 정보와 버튼 상태 갱신
        {
            if (selected != null && !battle.allies.Contains(selected)) selected = null; // 파괴된 시설 선택 해제
            health.text = $"{battle.HQ} / {map.hq}"; // 지휘소 내구도 표시
            hpFill.rectTransform.sizeDelta = new Vector2(208f * battle.HQ / map.hq, 7); // 남은 체력 비율 반영
            hpFill.color = health.color = battle.HQ <= 1 ? Coral : Mint; // 지휘소 함락 위험 경고
            wave.text = $"{battle.Number+1:00} / {map.waves.Length:00}"; // 웨이브 번호 두 자리 표시
            enemyCount.text = battle.Remaining.ToString("00"); // 출현 예정 적과 생존 적의 합계
            string phase = Ready ? battle.Number == 0 ? L("배치 준비", "PREPARE") : L("중간 점검", "REGROUP") : L("교전 중", "ACTIVE"); // 현재 전투 국면
            int sec = Mathf.CeilToInt(battle.Timer); // 초 단위 시간 올림
            status.text = paused ? L("전술 정지   예약 ", "PAUSED   QUEUED ") + pending.Count : $"{phase}   {sec/60:00}:{sec%60:00}"; // 정지 시 예약 명령 수 표시
            status.color = paused ? Gold : Mint; // 정지 상태 강조색
            gateText.text = L("포탈", "RIFT") + $"  {battle.Portal} / {battle.Wave.portal}"; // 포탈 체력 갱신
            crewText.text = ((int)battle.People).ToString(); // 가용 인력 표시
            energyText.text = ((int)battle.Energy).ToString(); // 설치와 강화용 에너지 표시
            focusText.text = map.stamina.ToString(); // 훈련 기력 표시
            for (int i = 0; i < cards.Length; i++) // 시설 카드별 상태 갱신
            {
                bool chosen = slot == i || selected?.kind == i; // 배치 대기 또는 시설 선택 여부
                cards[i].Style(BattleHudGraphic.Mark.Panel, chosen ? ActiveCard : HudNavy, chosen ? Mint : HudEdge, chosen ? 3 : 1.5f); // 선택 테두리 두께와 색상 조절
                prices[i].color = battle.Energy < map.sites[i].cost ? Coral : Gold; // 에너지 부족 시 비용 경고색
            }
            bool camp = selected?.kind == 2; // 훈련소 선택 여부
            train.interactable = camp && !Ready && battle.People >= map.rifle.cost; // 교전 중 출격 인력 확인
            upgrade.interactable = selected != null && !camp && selected.level < map.levelMax && battle.Energy >= map.upgradeCost; // 공격 시설 강화 조건 검사
            recall.interactable = selected != null; // 선택 시설만 회수 허용
            trainText.color = train.interactable ? Light : Dim; // 출격 가능 여부별 글자색
            upgradeText.color = upgrade.interactable ? Light : Dim; // 강화 가능 여부별 글자색
            recallText.color = recall.interactable ? Light : Dim; // 회수 가능 여부별 글자색
            upgradeText.text = !camp && selected?.level == map.levelMax ? "MAX" : L("강화 ", "Upgrade ") + map.upgradeCost; // 강화 비용과 최대 단계 구분
            start.interactable = Ready && !paused; // 웨이브 개시 조건 확인
            startText.color = Ink; // 주황색 배경의 문구 대비
            startText.text = Ready ? Words.Start : L("처치  ", "Eliminated  ") + battle.Kills; // 교전 중 처치 수 표시
            speedText.text = fast ? "2x" : "1x"; // 현재 배속 표시
            pauseText.text = paused ? L("재개", "Play") : L("정지", "Pause"); // 정지와 재개 문구 선택
            pauseIcon.Style(paused ? BattleHudGraphic.Mark.Play : BattleHudGraphic.Mark.Pause, paused ? Gold : Mint); // 전투 시간 조작 기호 갱신
            if (Time.unscaledTime < messageUntil || slot >= 0) return; // 배치 안내와 오류 사유 우선 표시
            if (selected == null) // 미선택 상태의 도움말
            {
                hint.text = Words.Sector + L("    /    Shift+1~3 시설 선택    ·    빈칸 클릭 설치    ·    우클릭 취소\nWASD 이동    ·    휠 확대    ·    Space 정지    ·    T 배속    ·    F 지휘소", "    /    Shift+1–3 Select    ·    Click to place    ·    RMB Cancel\nWASD Pan    ·    Wheel Zoom    ·    Space Pause    ·    T Speed    ·    F HQ"); // 구역과 조작법 두 줄 표시
            }
            else // 선택 시설 상태 안내
            {
                hint.text = $"{selected.stats.Name}   Lv.{selected.level}   HP {selected.hp}/{selected.max}    " + (camp ? L("전투 중 소총수 버튼 또는 숫자 1로 출격", "Deploy with Rifleman or 1 during a wave") : L("사거리 ", "Range ") + selected.stats.range); // 출격 단축키와 사거리 구분
            }
        }
        PointerEventData pointerData; // 화면 선택 좌표 버퍼
        readonly List<RaycastResult> hits = new(); // 화면 적중 결과 재사용
        bool PointerOverPanel() // 포인터 위치와 UI 가림 대조
        {
            if (!controls.HasMouse || !EventSystem.current) return false; // 입력 장치와 이벤트 상태
            pointerData ??= new PointerEventData(EventSystem.current); // 포인터 데이터 재사용
            pointerData.position = controls.Pointer; // 전장과 동일한 입력 위치
            EventSystem.current.RaycastAll(pointerData, hits); // 현재 좌표의 UI 조회
            return hits.Count > 0; // 패널 뒤 설치 차단
        }
        void Controls() // 전장 입력 우선순위 처리
        {
            bool ui = PointerOverPanel(); // 패널 뒤 클릭 차단
            if (controls.Menu) { Menu(); return; } // 작전 중단 창 우선 처리
            if (controls.Pause) Pause(); // 전술 정지 전환
            if (controls.Speed) Speed(); // 전투 배속 전환
            if (controls.Rotate) direction = new Vector2Int(direction.y, -direction.x); // 출구 직각 회전
            if (controls.Slot >= 0) Pick(controls.Slot); // 시설 단축키 선택
            else if (controls.Train && selected?.kind == 2) Order(); // 선택 훈련소 출격 명령
            if (controls.HasMouse && !ui) city.Eye.orthographicSize = Mathf.Clamp(city.Eye.orthographicSize - Mathf.Clamp(controls.Scroll, -1, 1) * .65f, map.zoomMin, map.zoomMax); // 확대 범위 제한
            focus += District.World(controls.Move) * (8 * Time.unscaledDeltaTime); // 화면 축 기준 카메라 이동
            if (controls.Focus) focus = District.World(map.path[^1]); // 지휘소 시점 이동
            focus = city.ClampFocus(focus); // 확대율에 맞춘 이동 범위 제한
            city.Look(focus); // 타일 판정 전 시점 갱신
            if (!controls.HasMouse) return; // 마우스 미연결 시 좌표 입력 무시
            if (controls.RightClick) Pick(-1); // 비용 없는 배치 취소
            if (!city.TryTile(controls.Pointer, out var tile)) return; // 포인터와 지면 교차점 조회
#if PROJECT_D_QA // 검증용 포인터 추적
            if (controls.LeftClick) Debug.Log($"BATTLE_CLICK tile={tile} pointer={controls.Pointer} ui={ui} slot={slot}"); // 실제 전장 판정 기록
#endif // 배포본 로그 생략
            if (slot >= 0) // 시설 배치 미리보기
            {
                int type = slot; // 예약 시설 종류 고정
                var dir = direction; // 예약 출구 방향 고정
                string reason = battle.Denied(type, tile, dir); // 설치 가능 여부 확인
                city.Highlight(true, tile, reason == null); // 배치 대상 칸 강조
                view.Show(tile, !ui && map.Inside(tile) ? type : -1, dir, reason != null); // 사거리와 출구 표시
                string help = type == 2 ? L("도로 옆 설치   /   R 출구 회전   /   노란 칸을 도로에 맞추세요","Beside road   /   R rotates the yellow exit onto the road") : L("빈칸 클릭으로 설치   /   우클릭 취소","Click a free tile   /   RMB to cancel"); // 시설별 배치 방법 안내
                hint.text = map.sites[type].Name + "    /    " + (ui || !map.Inside(tile) ? help : reason ?? help); // 설치 불가 사유 우선 표시
                if (!ui && reason == null && controls.LeftClick) // 유효한 칸만 설치 요청
                {
                    Pick(-1); // 연속 클릭 중복 배치 방지
                    Request(() => { selected = battle.Place(type, tile, dir); if (selected == null) Notice(L("배치 조건이 바뀌었습니다","Placement no longer valid")); }); // 실행 시 재검사와 선택
                }
            }
            else // 기존 시설 선택 처리
            {
                if (!ui && controls.LeftClick) selected = battle.Site(tile); // 빈칸 클릭 시 선택 해제
                city.Highlight(false, tile, false); // 기본 바닥 복원
                var chosen = selected == null ? tile : Vector2Int.RoundToInt(selected.pos); // 선택한 위치 조회
                view.Show(chosen, selected?.kind ?? -1, selected?.kind == 2 ? map.path[selected.entry] - chosen : direction, false); // 선택 시설의 상세 범위 표시
            }
        }
        void Update() // 전투 진행과 결과 처리
        {
            if (ended || Blocked) return; // 확인창과 로딩 중 상태 유지
            Controls(); // 배치와 시간 입력 처리
            if (Blocked) return; // 새 확인창 뒤의 시간 진행 차단
            float delta = paused ? 0 : Time.deltaTime * (fast ? 2 : 1); // 정지와 배속 반영
            manager.Advance(delta); // 시간과 화면 갱신 위임
            if (Time.unscaledTime >= nextLabel) { Refresh(); nextLabel = Time.unscaledTime + .08f; } // 문구 갱신 주기 제한
            if (battle.State == Defense.Phase.Victory || battle.State == Defense.Phase.Defeat) Result(); // 승패 결과 중복 방지
        }
        void Result() // 결과와 재도전 화면 구성
        {
            ended = true; // 전장 명령 잠금
            Refresh(); // 최종 체력과 처치 수 표시
            bool won = battle.State == Defense.Phase.Victory; // 지휘소 생존 판정
            var panel = Box(-2000,-2000,5600,4900,Hex("06101EEB")); // 작전 결과 배경
            panel.raycastTarget = true; // 배경 클릭 차단
            Label(won ? L("방어 성공","VICTORY") : L("지휘소 함락","DEFEAT"),340,264,920,112,68,won ? Mint : Coral,true,Center); // 승패 문구 구분
            Label($"WAVE  {battle.Number + 1} / {map.waves.Length}      ·      " + L($"처치 {battle.Kills}      ·      포탈 파괴 {battle.Rifts}", $"Kills {battle.Kills}      ·      Rifts {battle.Rifts}"),350,389,900,60,25,Light,true,Center); // 작전 통계 표시
            if (!Campaign.Record(won, battle.Number + 1)) Label(L("저장 실패 · 로비에서 다시 시도합니다.", "Save failed. Retrying in the lobby."),350,450,900,48,21,Coral,true,Center); // 전적 저장 실패 안내
            Btn(Words.Lobby,495,512,292,76,() => SceneFlow.Instance.Go("Lobby")); // 로비 복귀 버튼
            Btn(Words.Retry,812,512,292,76,() => SceneFlow.Instance.Go("Battle"),true); // 초기 자원으로 재도전
        }
    }
}
