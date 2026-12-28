#if PROJECT_D_QA // QA 전용 검증 코드
using System; // 실행 인수와 예외 처리
using System.Collections; // 프레임별 대기 처리
using System.Collections.Generic; // 버튼 적중 결과 수집
using System.IO; // 캡처 파일 입출력
using System.Linq; // 버튼과 확인창 필터링
using UnityEngine; // 검증 객체와 화면 관리
using UnityEngine.EventSystems; // 입력 복구와 적중 확인
using UnityEngine.Rendering; // 별도 렌더링 요청
using UnityEngine.SceneManagement; // 활성 장면 조회
using UnityEngine.UI; // 화면 버튼 조작

namespace ProjectD // 프로젝트 네임스페이스
{
    public sealed partial class TrainingJourney : MonoBehaviour // 첫 실행부터 종료까지 동선 검증
    {
        string journey, profilePath; // 시험 이름과 저장 경로
        Transform scope; // 현재 버튼 탐색 범위
        bool english; // 예상 표시 언어
        double deadline; // 실제 시간 기준 제한 시각
        string step = "intro"; // 현재 검증 단계
        bool failed, confirmingExit; // 실패와 종료 승인 상태

        static string Argument(string option) // 실행 옵션 값 조회
        {
            string[] args = Environment.GetCommandLineArgs(); // 명령행 인수 수집
            int index = Array.IndexOf(args, option); // 옵션 위치 검색
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; // 옵션 값 또는 null 반환
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 첫 장면 로드 전 초기화
        static void Launch() // 지정한 동선 실행
        {
            string mode = Argument("-journey"); // 검증 동선 조회
            if (mode != "intro" && mode != "resume" && mode != "english") return; // 미지정 동선 제외
            Application.runInBackground = true; // 백그라운드 실행 허용
            var runner = new GameObject("Training Journey").AddComponent<TrainingJourney>(); // 검증 객체 생성
            runner.journey = mode; // 선택한 동선 저장
            DontDestroyOnLoad(runner.gameObject); // 장면 전환 시 검증 객체 유지
            runner.deadline = Time.realtimeSinceStartupAsDouble + 90; // 제한 시간 90초 설정
            Application.logMessageReceived += runner.CheckLog; // 실행 로그 감시 등록
        }

        void Update() // 프레임별 시간 초과 감시
        {
            if (Time.realtimeSinceStartupAsDouble >= deadline) Fail(2, "시간 초과"); // 시간 초과 시 코드 2 반환
        }

        void CheckLog(string message, string trace, LogType type) // 실행 로그 분류
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) Fail(1, message); // 오류와 예외 발생 시 실패 처리
        }

        void Fail(int code, string reason) // 실패 기록과 실행 중단
        {
            if (failed) return; // 중복 실패 보고 방지
            failed = true; // 실패 상태 확정
            StopAllCoroutines(); // 남은 자동 조작 중단
            Debug.LogError($"JOURNEY_FAIL {journey} code={code} scene={SceneManager.GetActiveScene().name} step={step} reason={reason}"); // 실패 단계와 원인 기록
            Application.Quit(code); // 실패 코드 전달
        }

        void OnApplicationQuit() // 실제 앱 종료 확인
        {
            Application.logMessageReceived -= CheckLog; // 로그 감시 해제
            if (failed) return; // 기존 실패 판정 유지
            if (confirmingExit) Debug.Log($"JOURNEY_OK {journey}"); // 정상 종료 기록
            else Fail(3, "종료 확인 전 중단"); // 승인 전 종료 시 코드 3 반환
        }

        static bool Ready(string scene) // 목표 장면 준비 상태 확인
        {
            return SceneFlow.Instance && !SceneFlow.Instance.Busy && SceneManager.GetActiveScene().name == scene; // 로딩 완료와 장면 일치 확인
        }

        static void Require(bool pass, string reason) // 검증 조건 판정
        {
            if (!pass) throw new InvalidOperationException(reason); // 실패 사유와 함께 예외 발생
        }

        string L(string ko, string en) => english ? en : ko; // 예상 언어별 문구 선택

        static T SingleActive<T>() where T : Behaviour // 단일 활성 객체 확인
        {
            var items = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None); // 비활성 객체 포함 전체 검색
            Require(items.Length == 1 && items[0].isActiveAndEnabled, $"{typeof(T).Name} 개수 또는 활성 상태 오류 {items.Length}"); // 객체 수와 활성 상태 검증
            return items[0]; // 검증된 객체 반환
        }

        IEnumerator WaitForScreen(string scene, string capture = null, bool modal = false) // 화면과 입력 준비 대기
        {
            step = scene + (modal ? "/popup" : "/screen"); // 대상 장면과 창 구분
            yield return null; // 이전 입력과 한 프레임 분리
            while (!Ready(scene)) yield return null; // 장면 로딩 완료 대기
            yield return null; // 입력 모듈 복구 대기
            var flow = SingleActive<SceneFlow>(); // 장면 관리자 중복 검사
            Require(Ready(scene) && flow == SceneFlow.Instance && !flow.transform.Find("Loading").gameObject.activeInHierarchy, "로딩 화면 해제 실패"); // 로딩 화면 해제 확인
            var events = SingleActive<EventSystem>(); // 이벤트 시스템 중복 검사
            Require(events == EventSystem.current && events.currentInputModule && events.currentInputModule.isActiveAndEnabled, "입력 모듈 미복구"); // 입력 모듈 활성 확인
            var panel = SingleActive<PanelUI>(); // 화면 패널 중복 검사
            Require(panel.gameObject.scene == SceneManager.GetActiveScene(), "이전 장면의 화면이 남아 있습니다."); // 현재 장면 소속 확인
            var area = panel.GetComponentInChildren<Canvas>().transform.Find("Safe Area"); // HUD 안전 영역 조회
            var popups = area.GetComponentsInChildren<Button>().Select(b => b.transform.parent).Where(p => p.parent == area && p.name == "Panel").Distinct().ToArray(); // 확인창별 버튼 그룹 구분
            Require(popups.Length == (modal ? 1 : 0), $"확인창 개수 오류 {popups.Length}"); // 활성 확인창 개수 검증
            scope = modal ? popups[0] : area; // 버튼 탐색 범위 지정
            Canvas.ForceUpdateCanvases(); // 캔버스 배치 갱신
            if (capture != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) // 캡처 요청과 그래픽 장치 확인
            {
                yield return new WaitForSecondsRealtime(.12f); // 버튼 색상 전환 대기
                Capture(capture, area.GetComponentInParent<Canvas>()); // 게임 화면과 HUD 동시 캡처
                yield return null; // 캔버스 좌표 복구 대기
            }
            Debug.Log($"JOURNEY_SCREEN {scene} flow=1 events=1 panel=1 popup={popups.Length} input=ready"); // 화면 구성과 입력 상태 기록
        }

        static void CheckText(Text label) // 확인창 문구 표시 검증
        {
            string value = label.text; // 실제 표시 문구 조회
            Require(label.isActiveAndEnabled && !label.canvasRenderer.cull && label.font && !string.IsNullOrWhiteSpace(value), "확인창 문구 미표시"); // 문구와 글꼴 표시 상태 확인
            Require(value.All(c => char.IsWhiteSpace(c) || label.font.HasCharacter(c)), $"글리프 누락 {value}"); // 글꼴의 문자 지원 확인
            var rect = label.rectTransform.rect; // 문구 표시 영역 조회
            var corners = new Vector3[4]; // 네 모서리 좌표 준비
            label.rectTransform.GetWorldCorners(corners); // 모서리의 월드 좌표 조회
            Require(corners.All(p => p.x >= -1 && p.y >= -1 && p.x <= Screen.width + 1 && p.y <= Screen.height + 1), $"화면 밖 문구 {value}"); // 화면 경계 오차 1픽셀 허용
            var actual = label.cachedTextGenerator; // 실제 글자 생성 결과 참조
            var settings = label.GetGenerationSettings(rect.size); // 글꼴과 줄 간격 설정 조회
            settings.verticalOverflow = VerticalWrapMode.Overflow; // 비교용 세로 잘림 제한 해제
            using var full = new TextGenerator(); // 비교용 글자 생성기 준비
            Require(full.Populate(value, settings) && actual.characterCountVisible == full.characterCountVisible && actual.vertexCount > 0, $"확인창 글자 잘림 {value}"); // 표시 글자 수와 누락 검사
            float scale = label.pixelsPerUnit; // 픽셀 환산 배율 조회
            var bounds = new Bounds(actual.verts[0].position / scale, Vector3.zero); // 첫 꼭짓점 기준 경계 설정
            foreach (var vertex in actual.verts) bounds.Encapsulate(vertex.position / scale); // 전체 글자 외곽 계산
            float tolerance = 2f / scale; // 글꼴 가장자리 오차 2픽셀 허용
            Require(bounds.size.x > 0 && bounds.size.y > 0 && bounds.min.x >= rect.xMin - tolerance && bounds.min.y >= rect.yMin - tolerance && bounds.max.x <= rect.xMax + tolerance && bounds.max.y <= rect.yMax + tolerance, $"글자 영역 초과 {value}"); // 문구 표시 영역 초과 검사
            Debug.Log($"JOURNEY_TEXT font={label.font.name} size={actual.fontSizeUsedForBestFit} rect={rect} bounds={bounds} value={value}"); // 글꼴 크기와 표시 범위 기록
        }

        Button FindButton(string label) // 현재 영역의 버튼 검색
        {
            var button = scope.GetComponentsInChildren<Button>().SingleOrDefault(b => b.transform.parent == scope && b.GetComponentInChildren<Text>().text == label); // 상위 영역과 문구로 버튼 식별
            Require(button && button.isActiveAndEnabled, $"버튼 없음 {label}"); // 버튼 존재와 활성 상태 확인
            return button; // 검색한 버튼 반환
        }

        void Click(string label, bool exit = false) // 버튼 가림 검사와 클릭
        {
            step = $"{SceneManager.GetActiveScene().name}/{scope.name}/{label}"; // 조작 대상 경로 기록
            var button = FindButton(label); // 대상 버튼 조회
            Require(button.IsInteractable(), $"버튼 비활성 {label}"); // 버튼 조작 가능 여부 확인
            var rect = (RectTransform)button.transform; // 버튼 사각 영역 조회
            var pointer = new PointerEventData(EventSystem.current) { position = rect.TransformPoint(rect.rect.center) }; // 버튼 중앙의 가상 포인터 설정
            var hits = new List<RaycastResult>(); // 적중 결과 목록 준비
            EventSystem.current.RaycastAll(pointer, hits); // 입력 위치의 UI 적중 검사
            Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button, $"버튼 가림 {label}"); // 최상단 입력 대상 일치 확인
            Debug.Log($"JOURNEY_CLICK {step}"); // 실제 클릭 대상 기록
            confirmingExit = exit; // 최종 종료 승인 여부 저장
            button.onClick.Invoke(); // 버튼 클릭 이벤트 호출
        }

        IEnumerator Popup(string trigger, string yes, string no, string capture = null) // 확인창 언어와 선택지 검증
        {
            string scene = SceneManager.GetActiveScene().name; // 확인창 호출 전 장면 저장
            Click(trigger); // 확인창 호출
            yield return WaitForScreen(scene, capture, true); // 같은 장면의 확인창 대기
            var labels = scope.GetComponentsInChildren<Text>(); // 질문과 버튼 문구 조회
            Require(labels.Length == 3 && scope.GetComponentsInChildren<Button>().Length == 2, "확인창 구성 오류"); // 질문과 선택지 개수 확인
            Require(FindButton(yes).IsInteractable() && FindButton(no).IsInteractable(), "확인창 응답 불가"); // 승인과 취소 버튼 활성 확인
            string question = labels.Single(t => t.transform.parent == scope).text; // 확인 질문 추출
            bool korean = question.Any(c => c >= '가' && c <= '힣'); // 질문의 한글 포함 여부 확인
            Require(english ? !korean && question.Any(char.IsLetter) : korean, $"확인창 언어 오류 {question}"); // 질문과 설정 언어 일치 확인
            foreach (var label in labels) CheckText(label); // 질문과 버튼 글자 범위 검증
        }

        void Capture(string name, Canvas canvas) // 별도 렌더 대상으로 화면 캡처
        {
            string directory = Argument("-captures") ?? Application.temporaryCachePath; // 캡처 폴더 또는 임시 경로 선택
            Directory.CreateDirectory(directory); // 저장 폴더 생성
            string path = Path.Combine(directory, $"{journey}-{name}.png"); // 동선별 화면 파일명 지정
            var eye = Camera.main; // 게임 카메라 조회
            var previous = RenderTexture.active; // 기존 렌더 대상 보관
            var mode = canvas.renderMode; // 기존 캔버스 표시 방식 보관
            var originalCamera = canvas.worldCamera; // 기존 UI 카메라 보관
            float distance = canvas.planeDistance; // 기존 캔버스 거리 보관
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); // 화면 크기의 픽셀 버퍼 생성
            var target = RenderTexture.GetTemporary(frame.width, frame.height, 24, RenderTextureFormat.ARGB32); // 깊이 버퍼 포함 렌더 대상 확보
            try // 임시 렌더 설정과 화면 캡처
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera; // HUD 표시를 카메라 방식으로 전환
                canvas.worldCamera = eye; // 게임 카메라와 캔버스 연결
                canvas.planeDistance = eye.nearClipPlane + .1f; // 확인창과 HUD 전면 배치
                Canvas.ForceUpdateCanvases(); // 캔버스 형상 재계산
                RenderPipeline.SubmitRenderRequest(eye, new RenderPipeline.StandardRequest { destination = target }); // 카메라 렌더링 동기 요청
                RenderTexture.active = target; // 임시 렌더 대상으로 전환
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false); // 렌더 결과의 픽셀 복사
                File.WriteAllBytes(path, frame.EncodeToPNG()); // 화면을 PNG로 저장
                Debug.Log($"JOURNEY_CAPTURE {path}"); // 캡처 경로 기록
            }
            finally // 캡처 전 화면 상태 복원
            {
                RenderTexture.active = previous; // 기존 렌더 대상 복원
                canvas.planeDistance = distance; // 캔버스 거리 복원
                canvas.worldCamera = originalCamera; // UI 카메라 복원
                canvas.renderMode = mode; // 캔버스 표시 방식 복원
                Canvas.ForceUpdateCanvases(); // 입력 좌표 재계산
                RenderTexture.ReleaseTemporary(target); // 임시 렌더 대상 반환
                Destroy(frame); // 픽셀 버퍼 해제
            }
        }

        string[] ReadRecords() // 검증용 저장 파일 읽기
        {
            var names = new[] { "campaign.json", "campaign.1.json", "campaign.2.json", "campaign.3.json" }; // 활성 기록과 백업 3개 지정
            return names.Select(name => Path.Combine(profilePath, name)).Select(path => File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null).ToArray(); // 파일별 원본 바이트의 Base64 변환
        }

        IEnumerator CancelNew(bool exists) // 새 게임 취소 후 기록 보존 검증
        {
            string[] before = ReadRecords(); // 취소 전 저장 내용 보관
            string label = L("새 게임", "New game"); // 언어별 새 게임 문구 선택
            string cancel = L("취소", "Cancel"); // 언어별 취소 문구 선택
            string resume = exists ? L("이어하기", "Continue") : L("이어하기   ·   기록 없음", "Continue   /   No session"); // 기록 유무별 이어하기 문구 선택
            Require(exists ? !string.IsNullOrEmpty(before[0]) : before.All(s => s == null), "캠페인 초기 상태 불일치"); // 캠페인 초기 상태 검증
            Require(FindButton(resume).IsInteractable() == exists, "이어하기 초기 상태 오류"); // 이어하기 활성 상태 확인
            yield return Popup(label, label, cancel, exists ? "new-existing" : "new-empty"); // 저장 상태별 새 게임 확인창 검사
            Click(cancel); // 새 게임 취소
            yield return WaitForScreen("MainMenu"); // 메인 메뉴 복구 대기
            Require(before.SequenceEqual(ReadRecords()) && FindButton(resume).IsInteractable() == exists, "새 게임 취소 후 기록 또는 버튼 상태 변경"); // 취소 전후 기록과 버튼 상태 비교
            Debug.Log($"JOURNEY_CANCEL_NEW existing={exists} records=unchanged"); // 취소 검증 결과 기록
        }

        IEnumerator Battle() // 전장 진입과 복귀 동선 검증
        {
            Click(L("작전 선택", "Select operation")); // 작전 목록 열기
            yield return WaitForScreen("StageSelect", "stage"); // 훈련 작전 미리보기 확인
            Click(L("작전 개시", "Deploy")); // 작전 개시 요청
            yield return WaitForScreen("Battle", "battle"); // 전장 화면 캡처
            var district = SingleActive<BattleScreen>().GetComponent<District>(); // 전장 구성 객체 조회
            var eye = district.Eye; // 전장 카메라 조회
            Require(district.Grid && district.Gate && eye.isActiveAndEnabled && eye.orthographic, "전장 구성 누락"); // 전장 모형과 직교 카메라 확인
            Require(Quaternion.Angle(eye.transform.rotation, Quaternion.Euler(60, 0, 0)) < .1f, $"전장 시점 오류 {eye.transform.eulerAngles}"); // 카메라 고정 각도 검증 확인
            Debug.Log($"JOURNEY_BATTLE camera={eye.transform.eulerAngles:F2} size={Screen.width}x{Screen.height}"); // 전장 시점과 해상도 기록
            var manager = SingleActive<BattleManager>(); // 전투 관리자 중복 검사
            foreach (var group in new[] { "MapRoot", "UnitRoot", "FacilityRoot", "EnemyRoot", "EffectRoot", "UIRoot" }) Require(manager.transform.Find(group), "전장 계층 누락 " + group); // 계층별 책임 확인
            yield return FieldOrders(manager); // 시설 설치와 실제 첫 교전
            string menu = L("메뉴", "Menu"); // 전장 메뉴 문구 선택
            string lobby = L("로비로 복귀", "Return to lobby"); // 로비 복귀 문구 선택
            string resume = L("전투 복귀", "Resume"); // 전투 복귀 문구 선택
            yield return Popup(menu, lobby, resume, "battle-menu"); // 언어별 전장 확인창 검사
            Click(resume); // 전투 복귀 선택
            yield return WaitForScreen("Battle"); // 전장 입력 복구 확인
            yield return Popup(menu, lobby, resume); // 전장 메뉴 재호출
            Click(lobby); // 작전 포기 승인
            yield return WaitForScreen("Lobby"); // 로비 복귀 확인
        }

        IEnumerator Start() // 세 가지 실행 동선 검증
        {
            string profile = Environment.GetEnvironmentVariable("PROJECT_D_PROFILE"); // 검증 프로필 환경 변수 조회
            Require(!string.IsNullOrWhiteSpace(profile) && profile != "." && profile != ".." && Path.GetFileName(profile) == profile, "검증 프로필 누락 또는 경로 오류"); // 프로필 폴더명 검증
            profilePath = Path.Combine(Application.persistentDataPath, "QA", profile); // 검증 전용 저장 경로 설정
            english = journey == "english"; // 영어 유지 검증 여부 설정
            if (journey == "intro") // 최초 실행 여부 확인
            {
                yield return WaitForScreen("LanguageSelect", "language"); // 최초 언어 선택 화면 대기
                Require(!PanelUI.HasLanguage, "최초 실행에 이전 언어가 남았습니다."); // 기존 언어 설정 부재 확인
                Click("한국어"); // 한국어 선택
            }
            yield return WaitForScreen("MainMenu", "main"); // 메인 메뉴 진입 확인
            Require(PanelUI.HasLanguage && PanelUI.English == english, "실행 직후 언어 불일치"); // 저장 언어와 예상 언어 비교
            CheckText(FindButton(L("새 게임", "New game")).GetComponentInChildren<Text>()); // 첫 메뉴 언어와 글자 경계
            CheckText(FindButton(L("언어 선택", "Language")).GetComponentInChildren<Text>()); // 설정 진입 문구 검증
            yield return SoundSettings(); // 채널별 조정과 취소
            yield return CancelNew(journey != "intro"); // 저장 상태별 새 게임 취소 검사
            if (journey == "intro") // 최초 실행의 새 캠페인 생성
            {
                yield return Popup("새 게임", "새 게임", "취소"); // 새 게임 확인창 재호출
                Click("새 게임"); // 새 게임 생성 승인
            }
            else Click(L("이어하기", "Continue")); // 기존 캠페인 불러오기
            yield return WaitForScreen("Lobby", "lobby"); // 첫 로비 진입 확인
            Require(!string.IsNullOrEmpty(ReadRecords()[0]), "로비 캠페인 누락"); // 활성 캠페인 파일 확인
            Require(Campaign.MatchesDisk(), "캠페인과 로비 상태 불일치"); // 재실행 후 실제 JSON 대조
            Require(music && music.GetComponent<AudioManager>() == SingleActive<AudioManager>(), "음악 재생기 교체"); // 로비 진입 후 참조 유지
            Debug.Log("JOURNEY_SAVE_OK " + journey); // 실행 유형별 복원 확인
            if (journey != "resume") yield return Battle(); // 한영 전장 동선 검증
            Click(L("뒤로", "Back")); // 메인 메뉴 복귀 요청
            yield return WaitForScreen("MainMenu", "main-saved"); // 저장 후 메뉴 화면 확인
            if (journey == "intro") yield return CancelNew(true); // 새 캠페인의 기록 보존 확인
            for (int i = 1; i <= 3; i++) // 로비와 메인 메뉴 3회 왕복
            {
                Click(L("이어하기", "Continue")); // 이어하기로 로비 재진입
                yield return WaitForScreen("Lobby"); // 로비 화면과 입력 복구 확인
                Click(L("뒤로", "Back")); // 로비에서 뒤로 이동
                yield return WaitForScreen("MainMenu"); // 메뉴 관리자와 입력 복구 확인
                Debug.Log($"JOURNEY_RETURN {journey} {i}/3"); // 왕복 횟수 기록
            }
            if (journey == "resume") // 두 번째 실행의 언어 변경
            {
                Click("언어 선택"); // 언어 선택 화면 열기
                yield return WaitForScreen("LanguageSelect", "language"); // 기존 언어 선택 화면 확인
                Click("English"); // 영어 선택
                english = true; // 예상 언어를 영어로 변경
                yield return WaitForScreen("MainMenu", "english"); // 영어 메인 메뉴 캡처
                Require(PanelUI.English && FindButton("Continue").IsInteractable(), "영어 변경 후 언어 또는 캠페인 오류"); // 영어 설정과 이어하기 활성 확인
            }
            string quit = L("종료", "Quit"); // 언어별 종료 문구 선택
            string cancel = L("취소", "Cancel"); // 언어별 취소 문구 선택
            yield return Popup(quit, quit, cancel, "quit"); // 종료 질문과 선택지 검증
            Click(cancel); // 첫 종료 요청 취소
            yield return WaitForScreen("MainMenu"); // 메뉴 입력 복구 확인
            yield return Popup(quit, quit, cancel); // 종료 확인창 재호출
            Click(quit, true); // 최종 종료 승인
        }
    }
}
#endif // 일반 배포본에서 검증 코드 제외
