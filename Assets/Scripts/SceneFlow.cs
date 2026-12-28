using System; // 장면 준비 이벤트 형식 사용
using System.Collections; // 비동기 처리용 열거자 사용
using UnityEngine; // 유니티 객체 수명 관리 기능 사용
using UnityEngine.EventSystems; // 화면 입력 이벤트 기능 사용
using UnityEngine.InputSystem.UI; // 새 입력 시스템의 UI 모듈 사용
using UnityEngine.SceneManagement; // 비동기 장면 전환 기능 사용
using UnityEngine.UI; // 로딩 화면용 UI 요소 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public sealed class SceneFlow : MonoBehaviour // 장면 전환과 공통 입력 관리
    {
        public static SceneFlow Instance { get; private set; } // 현재 장면 관리자 참조
        public static event Action<string> Ready; // 장면 준비 완료 이벤트
        public bool Busy { get; private set; } // 장면 전환 진행 여부
        EventSystem events; // 화면 입력과 선택 관리
        GameObject curtain; // 로딩 화면 덮개
        Image progress; // 로딩 진행 막대

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] // 실행 환경 등록 시 초기화 지정
        static void ResetSession() // 이전 실행 상태 초기화
        {
            Instance = null; // 기존 관리자 참조 해제
            Ready = null; // 이전 장면 이벤트 구독 해제
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] // 첫 장면 로드 후 실행 지정
        static void Boot() // 공통 장면 관리자 구성
        {
            if (Instance != null) return; // 관리자 중복 생성 방지
            Instance = new GameObject("Project D").AddComponent<SceneFlow>(); // 공통 최상위 객체 생성
            DontDestroyOnLoad(Instance.gameObject); // 장면 전환 시 관리자 유지
            Instance.Initialize(); // 입력과 로딩 화면 초기화
        }

        void Initialize() // 화면 전환 환경 준비
        {
            events = gameObject.AddComponent<EventSystem>(); // 공통 이벤트 시스템 생성
            gameObject.AddComponent<InputSystemUIInputModule>(); // 마우스와 키보드 입력 모듈 연결
            curtain = new GameObject("Loading", typeof(Canvas), typeof(Image)); // 로딩 패널 생성
            curtain.transform.SetParent(transform, false); // 공통 관리자에 패널 연결
            Canvas canvas = curtain.GetComponent<Canvas>(); // 로딩 캔버스 조회
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // 화면 전체에 캔버스 표시
            canvas.sortingOrder = 500; // 일반 UI보다 높은 표시 순서 지정
            curtain.GetComponent<Image>().color = new Color32(8, 17, 28, 255); // 남색 로딩 배경 적용
            progress = new GameObject("Progress", typeof(Image)).GetComponent<Image>(); // 진행 막대 생성
            progress.transform.SetParent(canvas.transform, false); // 로딩 캔버스에 막대 연결
            progress.color = new Color32(70, 236, 213, 255); // 청록색 진행 막대 적용
            progress.rectTransform.anchorMin = new Vector2(.35f, .5f); // 막대의 왼쪽 기준점 고정
            progress.rectTransform.sizeDelta = new Vector2(0, 4); // 진행 막대 높이 지정
            progress.rectTransform.anchoredPosition = Vector2.zero; // 기준점에 맞춰 막대 정렬
            Go(SceneManager.GetActiveScene().name == "Bootstrap" ? "Splash" : "Bootstrap"); // 현재 장면에 따라 진입 화면 선택
        }

        public bool Go(string scene) // 장면 전환 요청 처리
        {
            if (Busy || !Application.CanStreamedLevelBeLoaded(scene)) return false; // 중복 요청과 미등록 장면 차단
            StartCoroutine(Load(scene)); // 장면 전환 코루틴 실행
            return true; // 전환 요청 수락 결과 반환
        }

        IEnumerator Load(string scene) // 비동기 장면 전환 처리
        {
            Busy = true; // 추가 전환 요청 잠금
            events.SetSelectedGameObject(null); // 이전 화면의 선택 해제
            events.enabled = false; // 로딩 중 화면 입력 차단
            curtain.SetActive(true); // 로딩 패널 표시
            try // 장면 불러오기 시도
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(scene); // 대상 장면 비동기 로드
                while (!op.isDone) // 장면 활성화까지 진행 상태 확인
                {
                    progress.rectTransform.anchorMax = new Vector2(.35f + .3f * op.progress, .5f); // 진행률에 따른 막대 너비 갱신
                    yield return null; // 다음 프레임 대기
                }
                yield return null; // 이전 클릭 차단을 위한 한 프레임 대기
            }
            finally // 전환 후 입력과 화면 복구
            {
                curtain.SetActive(false); // 로딩 패널 숨김
                events.enabled = true; // 화면 입력 복원
                Busy = false; // 장면 전환 잠금 해제
            }
            if (scene == "Bootstrap") Go("Splash"); // 진입 장면에서 로고 화면으로 전환
            else Ready?.Invoke(scene); // 장면 준비 완료 알림
        }
    }
}
