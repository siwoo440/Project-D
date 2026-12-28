using UnityEngine; // 장면에 맞는 메뉴를 표시한다.
using UnityEngine.InputSystem; // 키보드 뒤로 가기를 지원한다.

namespace ProjectD // 전투 외의 화면을 관리한다.
{
    public sealed class CommandMenu : PanelUI // 로고에서 작전 선택까지 화면을 연결한다.
    {
        string screen; // 현재 화면을 식별한다.
        string back; // 뒤로 가기 경로를 저장한다.
        District city; // 메뉴의 3D 배경을 관리한다.
        float elapsed; // 로고 노출 시간을 잰다.

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 공통 로딩이 끝날 때마다 화면을 구성한다.
        static void Subscribe() // 최초 진입 전에 이벤트를 등록한다.
        {
            Campaign.Initialize(); // 저장소와 종료 시 처리를 연결한다.
            SceneFlow.Ready += Show; // 장면별 화면을 요청한다.
        }
        static void Show(string scene) // 전투 이외의 화면을 연다.
        {
            if (scene == "Battle") return; // 전투 HUD는 전투 장면이 맡는다.
            new GameObject(scene + " UI").AddComponent<CommandMenu>().Open(scene); // 현재 장면에 맞는 화면을 만든다.
        }
        void Go(string scene) => SceneFlow.Instance.Go(scene); // 한 번에 한 장면만 이동한다.
        void Open(string scene) // 화면에 맞는 동작과 텍스트를 지정한다.
        {
            Setup(); // 공통 해상도와 글꼴을 준비한다.
            screen = scene; // 현재 화면을 기록한다.
            if (scene == "Splash") // 첫 화면에 프로젝트명만 표시한다.
            {
                Box(-2000, -2000, 5600, 4900, Ink); // 화면 전체를 어둡게 덮는다.
                Label("P R O J E C T   D", 400, 380, 800, 125, 62, Light, true, TextAnchor.MiddleCenter); // 가제 로고를 가운데 배치한다.
                Box(740, 515, 120, 5, Mint); // 로고 아래 강조선을 그린다.
                return; // 다른 메뉴는 다음 장면에서 연다.
            }
            city = gameObject.AddComponent<District>(); // 메뉴 전경을 준비한다.
            city.Build(TrainingMap.Read(), true); // 훈련 지역을 입체 배경으로 사용한다.
            Box(-2000,-2000,2600,4900,Hex("071525F4")); // 왼쪽에 메뉴를 모은다.
            Box(65, 84, 42, 7, Mint); // 작전 화면 표식을 그린다.
            Label("GATE ORDER     /     01", 127, 63, 410, 46, 18, Mint, true); // 지휘 세력을 표시한다.
            Label("PROJECT", 60, 152, 480, 84, 75, Light, true); // 프로젝트 이름을 두 줄로 나눈다.
            Label("D", 52, 210, 320, 191, 171, Mint, true); // 프로젝트 이니셜을 강조한다.
            Label("DEFENSE     /     TRAINING     0.1.0", 66, 807, 490, 38, 17, Dim, true); // 훈련 빌드를 구분한다.
            switch (scene) // 현재 장면의 명령만 제공한다.
            {
                case "LanguageSelect": // 최초 선택 또는 설정 변경을 처리한다.
                    Heading("언어 선택    /    LANGUAGE"); // 선택 전 두 언어를 함께 표시한다.
                    Btn("한국어",65,511,460,74,() => Choose(false),true); // 한글 메뉴로 이동한다.
                    Btn("English",65,601,460,74,() => Choose(true)); // 영어 메뉴로 이동한다.
                    if (HasLanguage) back = "MainMenu"; // 이미 설정한 경우에만 취소할 수 있다.
                    break; // 언어 화면 구성을 마친다.
                case "MainMenu": // 게임을 새로 열거나 기존 로비로 복귀한다.
                    Heading(L("작전 지휘 시스템", "Operations command")); // 현재 메뉴를 안내한다.
                    bool exists = Campaign.Exists; // 최신 저장이나 백업이 있는지 확인한다.
                    Btn(Words.NewGame,65,502,460,65,AskNew,true); // 진행 초기화 전에 동의를 받는다.
                    Btn(exists ? Words.Continue : L("이어하기   ·   기록 없음", "Continue   /   No session"),65,579,460,65,() => Enter(false)).interactable = exists; // 기록이 없으면 이어하기를 막는다.
                    Btn(L("언어 선택","Language"),65,656,223,61,() => Go("LanguageSelect")); // 사용 언어를 바꾼다.
                    Btn(L("종료","Quit"),302,656,223,61,Quit); // 확인 후 빌드를 종료한다.
                    break; // 시작 메뉴 구성을 마친다.
                case "Lobby": // 사용 가능한 훈련으로 연결한다.
                    Heading(L("지휘부   /   작전 로비", "Headquarters   /   Lobby")); // 로비를 식별한다.
                    Label(L("시설을 배치해 지휘소를 지키세요.", "Build your defenses and protect HQ."),65,474,485,43,22,Light); // 훈련 목표를 안내한다.
                    Label(Campaign.Summary(),65,520,480,73,20,Mint); // 진행 기록과 저장 상태를 표시한다.
                    Btn(L("작전 선택","Select operation"),65,609,460,69,() => Go("StageSelect"),true); // 스테이지 선택으로 이동한다.
                    back = "MainMenu"; // 주 메뉴로 복귀할 수 있다.
                    break; // 로비 구성을 마친다.
                case "StageSelect": // 현재 플레이할 수 있는 작전을 표시한다.
                    Heading("T–01    /    " + Words.Sector); // 시험 작전 번호를 표시한다.
                    var data = TrainingMap.Read(); // 전장과 같은 수치로 미리보기를 작성한다.
                    Label(L($"지휘소 체력 {data.hq}    /    {data.waves.Length}개 웨이브\n초소와 대포를 도로 옆에 설치하세요.\n훈련소에서 소총수를 보내 포탈을 파괴할 수 있습니다.", $"HQ integrity {data.hq}    /    {data.waves.Length} waves\nPlace guns along the road.\nDeploy riflemen from barracks to destroy the rift."),65,478,467,130,21,Light); // 방어와 공략 방법을 안내한다.
                    Btn(Words.Deploy,65,624,460,70,() => Go("Battle"),true); // 훈련 전장으로 진입한다.
                    back = "Lobby"; // 작전을 취소하면 로비로 돌아간다.
                    break; // 작전 화면 구성을 마친다.
            }
            if (back != null) Btn(Words.Back,65,712,460,58,() => Go(back)); // 공통 뒤로 가기를 표시한다.
        }
        void Heading(string title) => Label(title,65,404,490,61,30,Light,true); // 모든 화면 제목을 같은 위치에 둔다.
        void AskNew() // 캠페인 이외의 설정은 유지한다고 알린다.
        {
            string prompt = Campaign.Exists ? L("기존 진행 기록과 백업을 지우고 새 게임을 시작할까요? 설정은 유지됩니다.", "Clear progress and backups for a new game? Settings will be kept.") : L("새 게임을 시작할까요?", "Start a new game?"); // 이전 저장 유무에 따라 질문을 바꾼다.
            Confirm(prompt, Words.NewGame, () => Enter(true), Words.Cancel); // 취소하면 파일을 건드리지 않는다.
        }
        void Enter(bool fresh) // 저장 또는 복원 성공 이후에만 지휘부로 전환한다.
        {
            if (fresh ? Campaign.NewGame() : Campaign.Resume()) Go("Lobby"); // 실제 저장 기록으로 로비를 연다.
            else Confirm(L("기록을 열 수 없습니다. 파일과 저장 공간, 게임 버전을 확인하세요.", "Cannot open save. Check files, space and game version."), Words.Retry, () => Enter(fresh), Words.Cancel); // 실패 시 다시 시도할 수 있다.
        }
        void Choose(bool en) // 선택한 언어로 주 메뉴를 연다.
        {
            Language(en); // 언어를 저장한다.
            Go("MainMenu"); // 변경된 화면으로 전환한다.
        }
        void Quit() => Confirm(L("게임을 종료할까요?","Quit the game?"),L("종료","Quit"),ExitGame,Words.Cancel); // 잘못된 종료 요청을 취소할 수 있게 한다.
        void ExitGame() // 실행 환경에 따라 안전하게 종료한다.
        {
#if UNITY_EDITOR // 에디터에서는 프로젝트를 열어 둔다.
            UnityEditor.EditorApplication.isPlaying = false; // 플레이 모드만 중단한다.
#else // Windows 플레이어의 종료 요청을 처리한다.
            Application.Quit(); // 게임 프로세스를 정상 종료한다.
#endif // 플랫폼별 종료 처리를 구분한다.
        }
        void Update() // 로고 재생과 메뉴 입력을 갱신한다.
        {
            if (Blocked) return; // 팝업과 로딩을 우선한다.
            elapsed += Time.unscaledDeltaTime; // 전투 시간과 분리한 경과시간을 구한다.
            if (screen == "Splash" && elapsed > 1.15f) Go(HasLanguage ? "MainMenu" : "LanguageSelect"); // 첫 실행에서만 언어를 요청한다.
            if (city) city.Gate.Rotate(0, 0, 18 * Time.deltaTime); // 포탈 파편을 회전시킨다.
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return; // 뒤로 가기 요청만 받는다.
            if (back != null) Go(back); else if (screen == "MainMenu") Quit(); // 뒤로 가거나 종료 여부를 확인한다.
        }
    }
}
