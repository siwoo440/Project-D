using System; // 장면 준비를 알리는 이벤트를 사용한다.
using System.Collections; // 비동기 로딩을 프레임 단위로 처리한다.
using UnityEngine; // 공통 관리자의 수명과 화면을 제어한다.
using UnityEngine.EventSystems; // UI 입력을 잠시 차단한다.
using UnityEngine.InputSystem.UI; // 새 입력 시스템과 UI를 연결한다.
using UnityEngine.SceneManagement; // 등록된 장면을 비동기로 불러온다.
using UnityEngine.UI; // 전환 중 표시할 진행 막대를 그린다.

namespace ProjectD // 프로젝트의 장면 관리 코드를 구분한다.
{
    public sealed class SceneFlow : MonoBehaviour // 모든 장면이 하나의 로딩 관리자와 입력 장치를 공유한다.
    {
        public static SceneFlow Instance { get; private set; } // 활성 관리자에 접근한다.
        public static event Action<string> Ready; // 전환이 끝나면 장면별 초기화를 요청한다.
        public bool Busy { get; private set; } // 전환 도중 중복 요청과 전장 조작을 막는다.
        EventSystem events; // 현재 선택된 UI 버튼과 입력 상태를 관리한다.
        GameObject curtain; // 로딩이 끝날 때까지 이전 장면을 가린다.
        Image progress; // 비동기 작업 진행률을 표시한다.

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] // 도메인을 다시 불러오지 않는 플레이 모드도 지원한다.
        static void ResetSession() // 이전 실행의 참조가 남지 않도록 한다.
        {
            Instance = null; // 파괴된 관리자 참조를 비운다.
            Ready = null; // 이전 실행에서 등록한 화면 콜백을 해제한다.
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] // 에디터에서 어떤 장면을 열었든 초기화한다.
        static void Boot() // 최초 실행에서만 공통 객체를 구성한다.
        {
            if (Instance != null) return; // 중복 관리자를 만들지 않는다.
            Instance = new GameObject("Project D").AddComponent<SceneFlow>(); // 공통 관리자 루트를 만든다.
            DontDestroyOnLoad(Instance.gameObject); // 화면이 바뀌어도 입력과 전환 상태를 유지한다.
            Instance.Initialize(); // 입력 장치와 로딩 화면을 연결한다.
        }

        void Initialize() // 장면을 이동하기 전에 화면과 입력을 준비한다.
        {
            events = gameObject.AddComponent<EventSystem>(); // 전역 이벤트 처리를 생성한다.
            gameObject.AddComponent<InputSystemUIInputModule>(); // 마우스와 키보드로 버튼을 조작한다.
            curtain = new GameObject("Loading", typeof(Canvas), typeof(Image)); // 화면을 덮는 로딩 패널을 만든다.
            curtain.transform.SetParent(transform, false); // 공통 루트 아래에 두어 장면 변경을 견딘다.
            Canvas canvas = curtain.GetComponent<Canvas>(); // 로딩 패널의 표시 순서를 지정한다.
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // 카메라 교체 중에도 화면을 유지한다.
            canvas.sortingOrder = 500; // 일반 UI보다 앞에 표시한다.
            curtain.GetComponent<Image>().color = new Color32(8, 17, 28, 255); // 로딩 배경에 어두운 남색을 적용한다.
            progress = new GameObject("Progress", typeof(Image)).GetComponent<Image>(); // 진행률을 표시할 막대를 만든다.
            progress.transform.SetParent(canvas.transform, false); // 로딩 화면에 막대를 연결한다.
            progress.color = new Color32(70, 236, 213, 255); // 진행 상태를 청록색으로 표시한다.
            progress.rectTransform.anchorMin = new Vector2(.35f, .5f); // 막대의 왼쪽 기준점을 고정한다.
            progress.rectTransform.sizeDelta = new Vector2(0, 4); // 막대의 높이를 지정한다.
            progress.rectTransform.anchoredPosition = Vector2.zero; // 화면 중심을 기준으로 정렬한다.
            Go(SceneManager.GetActiveScene().name == "Bootstrap" ? "Splash" : "Bootstrap"); // 에디터에서도 진입 장면을 먼저 거친다.
        }

        public bool Go(string scene) // 유효한 전환 요청 한 건만 수락한다.
        {
            if (Busy || !Application.CanStreamedLevelBeLoaded(scene)) return false; // 잘못된 요청이면 현재 화면을 유지한다.
            StartCoroutine(Load(scene)); // 전환 도중에도 프레임 갱신을 허용한다.
            return true; // 호출자에게 수락 여부를 알린다.
        }

        IEnumerator Load(string scene) // 장면을 불러오고 완료 후 조작을 복구한다.
        {
            Busy = true; // 다음 전환 요청을 잠근다.
            events.SetSelectedGameObject(null); // 이전 화면의 버튼 초점을 없앤다.
            events.enabled = false; // 로딩 중 버튼 클릭을 받지 않는다.
            curtain.SetActive(true); // 전환 화면을 표시한다.
            try // 장면을 읽는 도중에도 복구 절차를 보장한다.
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(scene); // 요청한 장면 하나만 활성화한다.
                while (!op.isDone) // 읽기와 활성화가 끝날 때까지 기다린다.
                {
                    progress.rectTransform.anchorMax = new Vector2(.35f + .3f * op.progress, .5f); // 진행률에 비례해 막대 폭을 갱신한다.
                    yield return null; // 다음 프레임에서 진행 상태를 다시 확인한다.
                }
                yield return null; // 이전 화면의 클릭이 다음 화면으로 전달되지 않게 한다.
            }
            finally // 취소되거나 예외가 발생해도 잠금을 해제한다.
            {
                curtain.SetActive(false); // 로딩 화면을 감춘다.
                events.enabled = true; // UI 입력을 다시 허용한다.
                Busy = false; // 다음 요청을 받을 수 있게 한다.
            }
            if (scene == "Bootstrap") Go("Splash"); // 진입 장면에서 로고 화면으로 이동한다.
            else Ready?.Invoke(scene); // 장면에 필요한 화면 구성을 요청한다.
        }
    }
}
