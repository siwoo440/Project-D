using UnityEngine; // 장면별 메뉴 표시

namespace ProjectD // 전투 외 화면
{
    public sealed class CommandMenu : PanelUI // 로고와 작전 선택 연결
    {
        string screen; // 현재 화면
        string back; // 이전 화면
        District city; // 메뉴 배경
        float elapsed; // 로고 노출 시간

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 로딩 후 화면 구성
        static void Subscribe() // 화면 이벤트 등록
        {
            Campaign.Initialize(); // 저장소 초기화
            SceneFlow.Ready += Show; // 장면 진입 감지
        }
        static void Show(string scene) // 일반 메뉴 생성
        {
            if (scene == "Battle") return; // 전투 화면 제외
            new GameObject(scene + " UI").AddComponent<CommandMenu>().Open(scene); // 현재 메뉴 열기
        }
        void Go(string scene) => SceneFlow.Instance.Go(scene); // 장면 이동
        void Open(string scene) // 화면별 동작과 문구
        {
            Setup(); // 공통 화면 설정
            screen = scene; // 화면 이름 기록
            if (scene == "Splash") // 첫 실행 로고
            {
                Box(-2000, -2000, 5600, 4900, Ink); // 화면 배경
                Label("P R O J E C T   D", 400, 380, 800, 125, 62, Light, true, TextAnchor.MiddleCenter); // 중앙 로고
                Box(740, 515, 120, 5, Mint); // 강조선
                return; // 로고 단독 표시
            }
            city = gameObject.AddComponent<District>(); // 메뉴 전경
            city.Build(TrainingMap.Read(), true); // 훈련 지역 배경
            Box(-2000,-2000,2600,4900,Hex("071525F4")); // 왼쪽 메뉴 패널
            Box(65, 84, 42, 7, Mint); // 작전 표식
            Label("GATE ORDER     /     01", 127, 63, 410, 46, 18, Mint, true); // 소속 표시
            Label("PROJECT", 60, 152, 480, 84, 75, Light, true); // 프로젝트 이름
            Label("D", 52, 210, 320, 191, 171, Mint, true); // 이니셜 강조
            Label("DEFENSE     /     TRAINING     0.1.0", 66, 807, 490, 38, 17, Dim, true); // 훈련 버전
            switch (scene) // 화면별 명령 구성
            {
                case "LanguageSelect": // 언어 선택
                    Heading("언어 선택    /    LANGUAGE"); // 한영 제목
                    Btn("한국어",65,511,460,74,() => Choose(false),true); // 한국어 선택
                    Btn("English",65,601,460,74,() => Choose(true)); // 영어 선택
                    if (HasLanguage) back = "MainMenu"; // 기존 언어 선택 취소 허용
                    break; // 언어 창 완성
                case "MainMenu": // 주 메뉴
                    Heading(L("작전 지휘 시스템", "Operations command")); // 메뉴 제목
                    bool exists = Campaign.Exists; // 저장 기록 확인
                    Btn(Words.NewGame,65,502,460,65,AskNew,true); // 초기화 확인
                    Btn(exists ? Words.Continue : L("이어하기   ·   기록 없음", "Continue   /   No session"),65,579,460,65,() => Enter(false)).interactable = exists; // 기록 없는 경우 비활성화
                    Btn(L("언어 선택","Language"),65,656,223,61,() => Go("LanguageSelect")); // 언어 변경
                    Btn(L("종료","Quit"),302,656,223,61,Quit); // 종료 확인
                    Btn(L("소리 설정","Audio settings"),65,729,460,58,OpenAudioSettings); // 여섯 채널 음량 설정
                    break; // 메뉴 버튼 완성
                case "Lobby": // 지휘부 진입
                    Heading(L("지휘부   /   작전 로비", "Headquarters   /   Lobby")); // 로비 제목
                    Label(L("시설을 배치해 지휘소를 지키세요.", "Build your defenses and protect HQ."),65,474,485,43,22,Light); // 훈련 목표
                    Label(Campaign.Summary(),65,520,480,73,20,Mint); // 최근 전적과 저장 시각
                    Btn(L("작전 선택","Select operation"),65,609,460,69,() => Go("StageSelect"),true); // 작전 선택
                    back = "MainMenu"; // 주 메뉴 복귀
                    break; // 로비 화면 완성
                case "StageSelect": // 작전 목록
                    Heading("T–01    /    " + Words.Sector); // 훈련 작전 번호
                    var data = TrainingMap.Read(); // 전장 설정 조회
                    Label(L($"지휘소 체력 {data.hq}    /    {data.waves.Length}개 웨이브\n초소와 대포를 도로 옆에 설치하세요.\n훈련소에서 소총수를 보내 포탈을 파괴할 수 있습니다.", $"HQ integrity {data.hq}    /    {data.waves.Length} waves\nPlace guns along the road.\nDeploy riflemen from barracks to destroy the rift."),65,478,467,130,21,Light); // 방어 방법
                    Btn(Words.Deploy,65,624,460,70,() => Go("Battle"),true); // 전장 진입
                    back = "Lobby"; // 로비 복귀
                    break; // 작전 화면 완성
            }
            if (back != null) Btn(Words.Back,65,712,460,58,() => Go(back)); // 공통 복귀 버튼
        }
        void Heading(string title) => Label(title,65,404,490,61,30,Light,true); // 화면 제목 위치
        void AskNew() // 설정 보존 안내
        {
            string prompt = Campaign.Exists ? L("기존 진행 기록과 백업을 지우고 새 게임을 시작할까요? 설정은 유지됩니다.", "Clear progress and backups for a new game? Settings will be kept.") : L("새 게임을 시작할까요?", "Start a new game?"); // 기존 기록 유무별 경고
            Confirm(prompt, Words.NewGame, () => Enter(true), Words.Cancel); // 취소 시 파일 유지
        }
        void Enter(bool fresh) // 저장 성공 후 진입
        {
            if (fresh ? Campaign.NewGame() : Campaign.Resume()) Go("Lobby"); // 지휘부 기록 사용
            else Confirm(L("기록을 열 수 없습니다. 파일과 저장 공간, 게임 버전을 확인하세요.", "Cannot open save. Check files, space and game version."), Words.Retry, () => Enter(fresh), Words.Cancel); // 실패 재시도
        }
        void Choose(bool en) // 선택한 언어 적용
        {
            Language(en); // 언어 저장
            Go("MainMenu"); // 주 메뉴 전환
        }
        void Quit() => Confirm(L("게임을 종료할까요?","Quit the game?"),L("종료","Quit"),ExitGame,Words.Cancel); // 종료 확인창
        void ExitGame() // 실행 환경별 종료
        {
#if UNITY_EDITOR // 편집기 실행 유지
            UnityEditor.EditorApplication.isPlaying = false; // 플레이 모드 중단
#else // 윈도우 실행 파일
            Application.Quit(); // 프로세스 종료
#endif // 환경별 분기
        }
        void Update() // 메뉴 입력 갱신
        {
            if (Blocked) return; // 팝업 우선 처리
            elapsed += Time.unscaledDeltaTime; // 실시간 경과
            if (screen == "Splash" && elapsed > 1.15f) Go(HasLanguage ? "MainMenu" : "LanguageSelect"); // 최초 언어 선택
            if (city) city.Gate.Rotate(0, 0, 18 * Time.deltaTime); // 포탈 불씨 회전
            if (!controls.Cancel) return; // 뒤로 가기 입력
            if (back != null) Go(back); else if (screen == "MainMenu") Quit(); // 이전 메뉴 또는 종료 확인
        }
    }
}
