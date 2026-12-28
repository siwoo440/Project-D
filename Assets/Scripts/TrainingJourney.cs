#if PROJECT_D_QA // 검증용 빌드에서만 자동 조작과 화면 기록을 포함한다.
using System; // 실행 인수와 시험 실패 사유를 처리한다.
using System.Collections; // 화면 전환과 렌더링을 프레임 단위로 기다린다.
using System.Collections.Generic; // 버튼 중심을 가린 화면 요소를 조회한다.
using System.IO; // 전장 화면을 지정한 폴더에 저장한다.
using System.Linq; // 활성 버튼과 팝업을 구분한다.
using UnityEngine; // 장면을 넘나드는 시험 객체와 화면을 관리한다.
using UnityEngine.EventSystems; // 전환 뒤 입력 복구와 버튼의 적중 여부를 확인한다.
using UnityEngine.Rendering; // 숨겨진 창에서도 카메라에 별도 렌더링을 요청한다.
using UnityEngine.SceneManagement; // 실제로 열린 장면을 확인한다.
using UnityEngine.UI; // 표시 중인 버튼의 클릭 이벤트를 호출한다.

namespace ProjectD // 훈련 화면과 같은 프로젝트에서 검증한다.
{
    public sealed class TrainingJourney : MonoBehaviour // 첫 실행부터 종료까지 사용자 화면을 차례로 검사한다.
    {
        string journey, profilePath; // 독립 실행 이름과 검증용 캠페인 폴더를 보관한다.
        Transform scope; // 현재 조작할 수 있는 화면 또는 확인창을 기억한다.
        bool english; // 재실행 전후에 기대하는 언어를 따로 관리한다.
        double deadline; // 게임 배속이나 일시정지에 영향받지 않는 제한 시각을 저장한다.
        string step = "intro"; // 실패 지점을 로그에 남긴다.
        bool failed, confirmingExit; // 중복 오류와 정상 종료를 구분한다.

        static string Argument(string option) // 지정한 실행 옵션의 다음 값을 읽는다.
        {
            string[] args = Environment.GetCommandLineArgs(); // 플레이어에 전달된 인수를 가져온다.
            int index = Array.IndexOf(args, option); // 정확히 일치하는 옵션을 찾는다.
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; // 값이 없으면 기본 동작을 유지한다.
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 최초 화면이 열리기 전에 시험 요청을 확인한다.
        static void Launch() // 명령행에서 선택한 동선만 실행한다.
        {
            string mode = Argument("-journey"); // 첫 실행과 두 종류의 재실행을 구분한다.
            if (mode != "intro" && mode != "resume" && mode != "english") return; // 자동 시험을 요청하지 않은 실행에는 개입하지 않는다.
            Application.runInBackground = true; // 창에 초점이 없어도 화면을 갱신한다.
            var runner = new GameObject("Training Journey").AddComponent<TrainingJourney>(); // 독립적인 시험 객체를 만든다.
            runner.journey = mode; // 종료할 때까지 같은 검증 항목을 식별한다.
            DontDestroyOnLoad(runner.gameObject); // 장면이 바뀌어도 동선을 유지한다.
            runner.deadline = Time.realtimeSinceStartupAsDouble + 90; // 전체 동선과 실제 종료에 90초를 허용한다.
            Application.logMessageReceived += runner.CheckLog; // 게임과 시험에서 발생한 예외도 실패로 판정한다.
        }

        void Update() // 코루틴이 화면을 기다리는 동안에도 제한시간을 감시한다.
        {
            if (Time.realtimeSinceStartupAsDouble >= deadline) Fail(2, "시간 초과"); // 전환이나 종료가 멈추면 별도 코드로 종료한다.
        }

        void CheckLog(string message, string trace, LogType type) // 실행 중 오류와 일반 진행 기록을 구별한다.
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) Fail(1, message); // 오류가 있는 실행의 성공 처리를 막는다.
        }

        void Fail(int code, string reason) // 실패한 동선과 종료 코드를 함께 남긴다.
        {
            if (failed) return; // 첫 번째 원인만 기록한다.
            failed = true; // 종료 처리 중에 성공이 기록되지 않게 한다.
            StopAllCoroutines(); // 남은 버튼을 누르지 않는다.
            Debug.LogError($"JOURNEY_FAIL {journey} code={code} scene={SceneManager.GetActiveScene().name} step={step} reason={reason}"); // 마지막 단계와 실제 장면을 보고한다.
            Application.Quit(code); // 검증 호출자에게 실패 유형을 전달한다.
        }

        void OnApplicationQuit() // 종료 버튼이 실제 플레이어 종료를 요청했는지 확인한다.
        {
            Application.logMessageReceived -= CheckLog; // 종료 중에는 이전 오류를 다시 처리하지 않는다.
            if (failed) return; // 앞서 기록한 실패를 유지한다.
            if (confirmingExit) Debug.Log($"JOURNEY_OK {journey}"); // 마지막 확인 버튼이 호출한 정상 종료를 기록한다.
            else Fail(3, "종료 확인 전 중단"); // 도중에 종료된 실행을 구분한다.
        }

        static bool Ready(string scene) // 로딩 막이 사라지고 목표 장면에서 조작할 수 있는지 확인한다.
        {
            return SceneFlow.Instance && !SceneFlow.Instance.Busy && SceneManager.GetActiveScene().name == scene; // 이전 장면의 버튼이 선택되는 것을 막는다.
        }

        static void Require(bool pass, string reason) // 실패 원인을 현재 검사 단계와 함께 전달한다.
        {
            if (!pass) throw new InvalidOperationException(reason); // 예외를 공통 실패 처리기로 보낸다.
        }

        string L(string ko, string en) => english ? en : ko; // 게임의 번역 결과와 별개로 기대 문구를 결정한다.

        static T SingleActive<T>() where T : Behaviour // 비활성으로 남은 이전 장면의 관리자도 검사한다.
        {
            var items = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None); // 모든 장면과 장면 유지 영역을 함께 검색한다.
            Require(items.Length == 1 && items[0].isActiveAndEnabled, $"{typeof(T).Name} 개수 또는 활성 상태 오류 {items.Length}"); // 한 개만 존재하고 작동해야 한다.
            return items[0]; // 검사한 실제 객체를 사용한다.
        }

        IEnumerator WaitForScreen(string scene, string capture = null, bool modal = false) // 화면과 입력이 모두 준비될 때까지 기다린다.
        {
            step = scene + (modal ? "/popup" : "/screen"); // 시간 초과 시 목표 화면을 식별한다.
            yield return null; // 이전 확인창과 조작 프레임을 분리한다.
            while (!Ready(scene)) yield return null; // 로딩 도중에는 입력을 보내지 않는다.
            yield return null; // 복구된 이벤트 시스템이 입력 모듈을 선택할 시간을 준다.
            var flow = SingleActive<SceneFlow>(); // 전환 관리자가 중복 생성되지 않았는지 확인한다.
            Require(Ready(scene) && flow == SceneFlow.Instance && !flow.transform.Find("Loading").gameObject.activeInHierarchy, "로딩 화면 해제 실패"); // 로딩 중인 화면의 통과를 막는다.
            var events = SingleActive<EventSystem>(); // 장면을 바꾼 뒤에도 하나의 입력 시스템만 허용한다.
            Require(events == EventSystem.current && events.currentInputModule && events.currentInputModule.isActiveAndEnabled, "입력 모듈 미복구"); // 버튼을 처리할 모듈이 실제로 활성화됐는지 확인한다.
            var panel = SingleActive<PanelUI>(); // 전투와 메뉴 화면이 겹쳐 남지 않게 한다.
            Require(panel.gameObject.scene == SceneManager.GetActiveScene(), "이전 장면의 화면이 남아 있습니다."); // 현재 장면에 속한 UI만 검사한다.
            var area = panel.transform.Find("HUD/Safe Area"); // 공통 캔버스의 기준 영역을 찾는다.
            var popups = area.GetComponentsInChildren<Button>().Select(b => b.transform.parent).Where(p => p.parent == area && p.name == "Panel").Distinct().ToArray(); // 같은 확인창의 두 버튼을 한 창으로 계산한다.
            Require(popups.Length == (modal ? 1 : 0), $"확인창 개수 오류 {popups.Length}"); // 확인 중에는 하나만 있어야 하고 취소 후에는 없어야 한다.
            scope = modal ? popups[0] : area; // 배경과 확인창의 동일한 문구를 구분한다.
            Canvas.ForceUpdateCanvases(); // 실제 해상도에 맞춘 글자와 버튼 위치를 반영한다.
            if (capture != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) // 화면을 그리는 빌드에서 증빙을 남긴다.
            {
                yield return new WaitForSecondsRealtime(.12f); // 기본 0.1초 버튼 색상 전환이 반영된 화면을 기록한다.
                Capture(capture, area.GetComponentInParent<Canvas>()); // 실제 카메라와 현재 화면의 HUD를 한 이미지에 담는다.
                yield return null; // 원래 캔버스의 버튼 좌표와 글자 배치가 복구된 뒤 검사한다.
            }
            Debug.Log($"JOURNEY_SCREEN {scene} flow=1 events=1 panel=1 popup={popups.Length} input=ready"); // 반복 진입마다 화면 수와 입력 상태를 남긴다.
        }

        static void CheckText(Text label) // 확인창의 실제 글자 배치와 화면 경계를 검사한다.
        {
            string value = label.text; // 표시된 문구를 검사에 사용한다.
            Require(label.isActiveAndEnabled && !label.canvasRenderer.cull && label.font && !string.IsNullOrWhiteSpace(value), "확인창 문구 미표시"); // 빈 글자나 숨겨진 문구를 거부한다.
            Require(value.All(c => char.IsWhiteSpace(c) || label.font.HasCharacter(c)), $"글리프 누락 {value}"); // 현재 글꼴에 필요한 한글과 영어가 있는지 확인한다.
            var rect = label.rectTransform.rect; // 글자를 그릴 실제 영역을 가져온다.
            var corners = new Vector3[4]; // 화면 좌표로 변환할 네 모서리를 준비한다.
            label.rectTransform.GetWorldCorners(corners); // 화면 오버레이 캔버스에서 모서리 위치를 읽는다.
            Require(corners.All(p => p.x >= -1 && p.y >= -1 && p.x <= Screen.width + 1 && p.y <= Screen.height + 1), $"화면 밖 문구 {value}"); // 반올림 한 픽셀만 허용한다.
            var actual = label.cachedTextGenerator; // 캔버스가 생성한 실제 글자 정보를 참조한다.
            var settings = label.GetGenerationSettings(rect.size); // 실제 글꼴과 줄 간격을 동일하게 맞춘다.
            settings.verticalOverflow = VerticalWrapMode.Overflow; // 잘림이 없는 경우의 글자 수를 별도로 구한다.
            using var full = new TextGenerator(); // 화면에 적용된 생성기의 결과를 덮어쓰지 않는다.
            Require(full.Populate(value, settings) && actual.characterCountVisible == full.characterCountVisible && actual.vertexCount > 0, $"확인창 글자 잘림 {value}"); // 마지막 줄이 누락되는 경우를 검출한다.
            float scale = label.pixelsPerUnit; // 실제 화면 픽셀을 캔버스 단위로 환산한다.
            var bounds = new Bounds(actual.verts[0].position / scale, Vector3.zero); // 첫 글자 꼭짓점을 기준으로 범위를 만든다.
            foreach (var vertex in actual.verts) bounds.Encapsulate(vertex.position / scale); // 그려진 모든 글자의 외곽을 구한다.
            float tolerance = 2f / scale; // 픽셀 반올림과 글꼴 가장자리의 두 픽셀을 허용한다.
            Require(bounds.size.x > 0 && bounds.size.y > 0 && bounds.min.x >= rect.xMin - tolerance && bounds.min.y >= rect.yMin - tolerance && bounds.max.x <= rect.xMax + tolerance && bounds.max.y <= rect.yMax + tolerance, $"글자 영역 초과 {value}"); // 글자가 레이블 밖으로 넘어가는지 검사한다.
            Debug.Log($"JOURNEY_TEXT font={label.font.name} size={actual.fontSizeUsedForBestFit} rect={rect} bounds={bounds} value={value}"); // 실제 글꼴과 표시 범위를 기록한다.
        }

        Button FindButton(string label) // 현재 활성 영역에서 정확히 일치하는 버튼만 선택한다.
        {
            var button = scope.GetComponentsInChildren<Button>().SingleOrDefault(b => b.transform.parent == scope && b.GetComponentInChildren<Text>().text == label); // 같은 문구의 배경 버튼을 제외한다.
            Require(button && button.isActiveAndEnabled, $"버튼 없음 {label}"); // 표시되지 않은 버튼을 구분한다.
            return button; // 비활성 상태 검증에도 같은 검색을 이용한다.
        }

        void Click(string label, bool exit = false) // 버튼 중앙을 다른 UI가 가리지 않는지 확인하고 등록된 동작을 호출한다.
        {
            step = $"{SceneManager.GetActiveScene().name}/{scope.name}/{label}"; // 마지막 조작을 로그로 추적한다.
            var button = FindButton(label); // 현재 영역의 버튼을 찾는다.
            Require(button.IsInteractable(), $"버튼 비활성 {label}"); // 비활성 버튼을 강제로 실행하지 않는다.
            var rect = (RectTransform)button.transform; // 실제 버튼 사각형을 읽는다.
            var pointer = new PointerEventData(EventSystem.current) { position = rect.TransformPoint(rect.rect.center) }; // 물리 포인터를 옮기지 않고 화면 중심점을 검사한다.
            var hits = new List<RaycastResult>(); // 버튼 앞에 있는 입력 대상을 수집한다.
            EventSystem.current.RaycastAll(pointer, hits); // 실제 게임의 UI 입력 마스크를 사용한다.
            Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button, $"버튼 가림 {label}"); // 보이지 않는 차단막이나 팝업 뒤의 클릭을 거부한다.
            Debug.Log($"JOURNEY_CLICK {step}"); // 실제로 선택한 문구를 기록한다.
            confirmingExit = exit; // 최종 종료 승인 뒤에만 정상 종료를 인정한다.
            button.onClick.Invoke(); // 실제 버튼에 연결된 게임 동작을 실행한다.
        }

        IEnumerator Popup(string trigger, string yes, string no, string capture = null) // 확인창의 언어와 두 선택지를 검사한다.
        {
            string scene = SceneManager.GetActiveScene().name; // 팝업이 원래 화면을 유지하는지 확인한다.
            Click(trigger); // 메인 메뉴나 전장의 버튼으로 확인창을 연다.
            yield return WaitForScreen(scene, capture, true); // 배경 버튼과 분리된 창을 기다린다.
            var labels = scope.GetComponentsInChildren<Text>(); // 질문과 선택지 문구를 가져온다.
            Require(labels.Length == 3 && scope.GetComponentsInChildren<Button>().Length == 2, "확인창 구성 오류"); // 중복 질문이나 선택지 누락을 찾는다.
            Require(FindButton(yes).IsInteractable() && FindButton(no).IsInteractable(), "확인창 응답 불가"); // 현재 언어의 승인과 취소 버튼이 모두 활성인지 검사한다.
            string question = labels.Single(t => t.transform.parent == scope).text; // 버튼 문구를 제외한 질문만 선택한다.
            bool korean = question.Any(c => c >= '가' && c <= '힣'); // 질문에 한글이 있는지 확인한다.
            Require(english ? !korean && question.Any(char.IsLetter) : korean, $"확인창 언어 오류 {question}"); // 영문 선택 후 한국어 질문이 남는 문제를 검출한다.
            foreach (var label in labels) CheckText(label); // 질문과 두 버튼의 실제 글자 범위를 확인한다.
        }

        void Capture(string name, Canvas canvas) // 윈도우 표시 상태와 관계없이 전장과 HUD를 함께 렌더한다.
        {
            string directory = Argument("-captures") ?? Application.temporaryCachePath; // 별도 설정이 없으면 임시 저장소를 사용한다.
            Directory.CreateDirectory(directory); // 지정한 저장 폴더가 없으면 만든다.
            string path = Path.Combine(directory, $"{journey}-{name}.png"); // 언어와 장면에 따라 별도 파일을 만든다.
            var eye = Camera.main; // 게임이 실제로 사용하는 카메라를 가져온다.
            var previous = RenderTexture.active; // 호출 전의 읽기 대상을 보관한다.
            var mode = canvas.renderMode; // 기존 화면 오버레이 방식을 기억한다.
            var originalCamera = canvas.worldCamera; // 원래 UI를 표시하던 카메라를 보관한다.
            float distance = canvas.planeDistance; // 기존 캔버스의 카메라 거리를 보관한다.
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); // 화면 전체에 맞는 읽기 버퍼를 만든다.
            var target = RenderTexture.GetTemporary(frame.width, frame.height, 24, RenderTextureFormat.ARGB32); // 깊이 버퍼를 갖춘 별도 렌더 대상을 확보한다.
            try // 기록 실패 시에도 게임 입력과 카메라 상태를 원래대로 되돌린다.
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera; // 화면에만 그리던 HUD를 카메라에 포함한다.
                canvas.worldCamera = eye; // 전장과 메뉴를 표시하던 실제 카메라에 맞춘다.
                canvas.planeDistance = eye.nearClipPlane + .1f; // 게임 모형보다 앞쪽에 확인창과 HUD를 둔다.
                Canvas.ForceUpdateCanvases(); // 변경된 모드로 캔버스 형상을 다시 계산한다.
                RenderPipeline.SubmitRenderRequest(eye, new RenderPipeline.StandardRequest { destination = target }); // URP에 이 카메라의 렌더링을 동기 요청한다.
                RenderTexture.active = target; // 운영체제의 화면 버퍼를 사용하지 않고 별도 결과를 읽는다.
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false); // 완성된 렌더 대상에서 픽셀을 복사한다.
                File.WriteAllBytes(path, frame.EncodeToPNG()); // 다음 화면에 들어가기 전에 PNG 기록을 마친다.
                Debug.Log($"JOURNEY_CAPTURE {path}"); // 파일을 확인할 위치를 보고한다.
            }
            finally // 자동 조작에 원래 캔버스와 입력 좌표를 사용하도록 복원한다.
            {
                RenderTexture.active = previous; // 이전 렌더 대상을 복원한다.
                canvas.planeDistance = distance; // 캔버스의 기존 거리를 복원한다.
                canvas.worldCamera = originalCamera; // 카메라 참조를 복원한다.
                canvas.renderMode = mode; // 화면 오버레이 모드로 돌아간다.
                Canvas.ForceUpdateCanvases(); // 다음 UI 적중 검사에 원래 좌표를 사용한다.
                RenderTexture.ReleaseTemporary(target); // 임시 렌더 대상을 반환한다.
                Destroy(frame); // 임시 텍스처를 해제한다.
            }
        }

        string[] ReadRecords() // 복구나 자동 저장 없이 검증용 파일 내용만 읽는다.
        {
            var names = new[] { "campaign.json", "campaign.1.json", "campaign.2.json", "campaign.3.json" }; // 활성 기록과 세 백업을 함께 확인한다.
            return names.Select(name => Path.Combine(profilePath, name)).Select(path => File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null).ToArray(); // 없는 파일과 빈 파일을 구분하고 원본 바이트를 보존한다.
        }

        IEnumerator CancelNew(bool exists) // 새 게임을 취소해 저장 상태를 보존하는지 검사한다.
        {
            string[] before = ReadRecords(); // 확인창을 열기 전의 기록을 보관한다.
            string label = L("새 게임", "New game"); // 언어별 버튼의 정확한 대소문자를 지정한다.
            string cancel = L("취소", "Cancel"); // 취소 동작의 표시 문구를 지정한다.
            string resume = exists ? L("이어하기", "Continue") : L("이어하기   ·   기록 없음", "Continue   /   No session"); // 빈 기록에서는 비활성 사유도 검사한다.
            Require(exists ? !string.IsNullOrEmpty(before[0]) : before.All(s => s == null), "캠페인 초기 상태 불일치"); // 격리된 저장 폴더에서만 시험한다.
            Require(FindButton(resume).IsInteractable() == exists, "이어하기 초기 상태 오류"); // 파일이 없으면 이어하기가 비활성인지 확인한다.
            yield return Popup(label, label, cancel, exists ? "new-existing" : "new-empty"); // 저장 유무에 따른 새 게임 확인창을 검증한다.
            Click(cancel); // 초기화를 거부한다.
            yield return WaitForScreen("MainMenu"); // 확인창이 닫히고 메뉴 조작이 복구되는지 확인한다.
            Require(before.SequenceEqual(ReadRecords()) && FindButton(resume).IsInteractable() == exists, "새 게임 취소 후 기록 또는 버튼 상태 변경"); // 백업을 포함해 모든 파일과 버튼 상태를 대조한다.
            Debug.Log($"JOURNEY_CANCEL_NEW existing={exists} records=unchanged"); // 취소 경로 통과를 기록한다.
        }

        IEnumerator Battle() // 각 언어에서 전장 진입과 두 가지 복귀 동작을 검사한다.
        {
            Click(L("작전 선택", "Select operation")); // 로비에서 작전 목록을 연다.
            yield return WaitForScreen("StageSelect", "stage"); // 실제 훈련 작전의 미리보기를 확인한다.
            Click(L("작전 개시", "Deploy")); // 전장에 진입한다.
            yield return WaitForScreen("Battle", "battle"); // 전장 화면을 저장한다.
            var district = SingleActive<BattleScreen>().GetComponent<District>(); // 실제 전투 화면에 연결된 배경을 읽는다.
            var eye = district.Eye; // 게임에서 사용하는 카메라를 가져온다.
            Require(district.Grid && district.Gate && eye.isActiveAndEnabled && eye.orthographic, "전장 구성 누락"); // 모형과 직교 카메라가 있는지 확인한다.
            Require(Quaternion.Angle(eye.transform.rotation, Quaternion.Euler(75, 0, 0)) < .1f, $"전장 시점 오류 {eye.transform.eulerAngles}"); // 수직에서 15도 기울고 좌우 회전이 없는지 검사한다.
            Debug.Log($"JOURNEY_BATTLE camera={eye.transform.eulerAngles:F2} size={Screen.width}x{Screen.height}"); // 전장 시점과 해상도를 남긴다.
            string menu = L("메뉴", "Menu"); // 전장 메뉴 문구를 정한다.
            string lobby = L("로비로 복귀", "Return to lobby"); // 전장 이탈 버튼을 구분한다.
            string resume = L("전투 복귀", "Resume"); // 전투 유지 버튼을 구분한다.
            yield return Popup(menu, lobby, resume, "battle-menu"); // 현재 언어의 전장 확인창을 검사한다.
            Click(resume); // 작전을 유지한다.
            yield return WaitForScreen("Battle"); // 취소 후 전장 입력 복구를 확인한다.
            yield return Popup(menu, lobby, resume); // 전장 메뉴가 다시 열리는지 확인한다.
            Click(lobby); // 작전 포기를 확정한다.
            yield return WaitForScreen("Lobby"); // 로비로 복귀하는지 확인한다.
        }

        IEnumerator Start() // 독립된 세 번의 실행에서 저장 상태와 화면 동선을 점검한다.
        {
            string profile = Environment.GetEnvironmentVariable("PROJECT_D_PROFILE"); // 호출자가 지정한 검증 프로필을 읽는다.
            Require(!string.IsNullOrWhiteSpace(profile) && profile != "." && profile != ".." && Path.GetFileName(profile) == profile, "검증 프로필 누락 또는 경로 오류"); // 정상적인 검증 폴더 이름만 허용한다.
            profilePath = Path.Combine(Application.persistentDataPath, "QA", profile); // 실사용자의 캠페인과 별개로 검증 경로를 정한다.
            english = journey == "english"; // 세 번째 실행에서만 영어가 유지되어야 한다.
            if (journey == "intro") // 최초 실행에서 한국어 선택과 빈 기록을 검증한다.
            {
                yield return WaitForScreen("LanguageSelect", "language"); // 사용 언어를 처음 선택하는 화면을 기다린다.
                Require(!PanelUI.HasLanguage, "최초 실행에 이전 언어가 남았습니다."); // 기존 설정이 없는지 확인한다.
                Click("한국어"); // 한국어 버튼을 사용한다.
            }
            yield return WaitForScreen("MainMenu", "main"); // 재기동에서는 언어 선택을 건너뛰고 메인 메뉴를 기다린다.
            Require(PanelUI.HasLanguage && PanelUI.English == english, "실행 직후 언어 불일치"); // 저장한 언어와 예상한 언어를 비교한다.
            yield return CancelNew(journey != "intro"); // 빈 기록과 기존 기록에서 취소 동작을 각각 확인한다.
            if (journey == "intro") // 빈 프로필에만 새 게임을 만든다.
            {
                yield return Popup("새 게임", "새 게임", "취소"); // 취소했던 새 게임을 다시 요청한다.
                Click("새 게임"); // 확인창 내부의 승인 버튼을 사용한다.
            }
            else Click(L("이어하기", "Continue")); // 재실행 시 저장했던 캠페인을 불러온다.
            yield return WaitForScreen("Lobby", "lobby"); // 각 실행에서 최초 로비 도착을 확인한다.
            Require(!string.IsNullOrEmpty(ReadRecords()[0]), "로비 캠페인 누락"); // 활성 기록이 실제 디스크에 저장됐는지 확인한다.
            if (journey != "resume") yield return Battle(); // 한국어와 영어의 전장 동선을 확인한다.
            Click(L("뒤로", "Back")); // 메인 메뉴로 돌아간다.
            yield return WaitForScreen("MainMenu", "main-saved"); // 이어하기가 활성화된 메뉴를 확인한다.
            if (journey == "intro") yield return CancelNew(true); // 생성한 캠페인도 취소로 보존되는지 확인한다.
            for (int i = 1; i <= 3; i++) // 세 차례 왕복하면서 중복 객체와 입력 장애를 확인한다.
            {
                Click(L("이어하기", "Continue")); // 기록을 이용해 로비로 재진입한다.
                yield return WaitForScreen("Lobby"); // 로비의 단일 화면과 입력 복구를 검사한다.
                Click(L("뒤로", "Back")); // 로비에서 메인 메뉴로 돌아간다.
                yield return WaitForScreen("MainMenu"); // 복귀한 메뉴의 관리자와 입력 상태도 확인한다.
                Debug.Log($"JOURNEY_RETURN {journey} {i}/3"); // 성공한 왕복 순서를 기록한다.
            }
            if (journey == "resume") // 두 번째 실행에서 다음 실행의 언어를 변경한다.
            {
                Click("언어 선택"); // 설정 화면을 연다.
                yield return WaitForScreen("LanguageSelect", "language"); // 기존 선택이 있는 언어 화면을 확인한다.
                Click("English"); // 영어를 저장한다.
                english = true; // 이후 문구는 영문으로 검증한다.
                yield return WaitForScreen("MainMenu", "english"); // 영어 메뉴가 열린 화면을 저장한다.
                Require(PanelUI.English && FindButton("Continue").IsInteractable(), "영어 변경 후 언어 또는 캠페인 오류"); // 설정 변경으로 기록이 사라지지 않았는지 검사한다.
            }
            string quit = L("종료", "Quit"); // 종료 버튼 문구를 현재 언어에 맞춘다.
            string cancel = L("취소", "Cancel"); // 사용자 취소 동작의 문구를 정한다.
            yield return Popup(quit, quit, cancel, "quit"); // 종료 질문과 두 응답을 검사한다.
            Click(cancel); // 첫 번째 종료를 취소한다.
            yield return WaitForScreen("MainMenu"); // 메뉴 입력이 복구됐는지 검사한다.
            yield return Popup(quit, quit, cancel); // 다시 종료를 요청한다.
            Click(quit, true); // 실제 플레이어 종료 콜백에서 성공을 판정한다.
        }
    }
}
#endif // 일반 배포본에서 검증 코드를 제외한다.
