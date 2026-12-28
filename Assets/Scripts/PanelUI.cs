using System; // 버튼과 팝업 응답 처리
using UnityEngine; // 해상도와 색상 및 글꼴 관리
using UnityEngine.UI; // 화면 조작 요소 구성

namespace ProjectD // 게임 화면 범위
{
    public partial class PanelUI : MonoBehaviour // 메뉴와 전투의 공통 화면
    {
#if PROJECT_D_QA // 검증용 언어 설정 분리
        static string LocaleKey => "ProjectD.QA.Language." + Environment.GetEnvironmentVariable("PROJECT_D_PROFILE"); // 검증 프로필별 언어 키
#else // 일반 배포본 설정
        const string LocaleKey = "ProjectD.Language"; // 언어 설정 전용 키
#endif // 공통 언어 처리
        public static bool English => PlayerPrefs.GetInt(LocaleKey, 0) == 1; // 영어 선택 여부
        public static bool HasLanguage => PlayerPrefs.HasKey(LocaleKey); // 언어 설정 유무
        public static string L(string ko, string en) => English ? en : ko; // 선택 언어의 문구 반환
        public static void Language(bool english) // 언어 설정 저장
        {
            PlayerPrefs.SetInt(LocaleKey, english ? 1 : 0); // 언어 선택 기록
            PlayerPrefs.Save(); // 디스크에 설정 반영
        }

        protected static readonly Color Ink = Hex("0B1725"); // 남색 화면 배경
        protected static readonly Color Slate = Hex("203547"); // 보조 버튼 기본색
        protected static readonly Color Mint = Hex("53E8D1"); // 아군과 확정 강조색
        protected static readonly Color Coral = Hex("FF795F"); // 위험 표시색
        protected static readonly Color Light = Hex("ECF6F8"); // 주요 문구 색상
        protected static readonly Color Dim = Hex("A2BACE"); // 보조 설명 색상
        protected static readonly Color Gold = Hex("FFC765"); // 에너지와 경고 색상
        protected RectTransform root; // 가상 해상도 기준 영역
        static Font font; // 공용 한글 글꼴
        GameObject popup; // 최상위 팝업 참조
        int openedFrame; // 팝업 표시 프레임
        Action accept, reject; // 승인과 취소 동작
        int closedFrame = -1; // 닫기 클릭의 전장 전달 방지
        protected CommandInput controls; // 현재 화면 입력 구성
#if PROJECT_D_QA // 검증 빌드 전용
        internal void SelectPointer(UnityEngine.InputSystem.Mouse pointer) => controls.Battle.devices = new UnityEngine.InputSystem.InputDevice[] { pointer }; // 실제 사용자 마우스와 분리
#endif // 일반 입력 유지
        protected bool Blocked // 팝업과 장면 전환 우선 처리
        {
            get // 장면 전환과 입력 상태 확인
            {
                controls.Loading = SceneFlow.Instance.Busy; // 로딩 중 단축키 차단
                return popup != null || controls.Story || closedFrame == Time.frameCount || controls.Loading; // 창을 닫은 프레임의 입력 무시
            }
        }
        protected void OnDestroy() => controls?.Dispose(); // 이전 입력 맵 해제
        protected static Color Hex(string value) // 색상 코드 변환
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color result); // 투명도 포함 색상 해석
            return result; // 변환한 색상 반환
        }

        protected void Setup() // 공통 캔버스 구성
        {
            controls = new CommandInput(this is BattleScreen); // 전장 단축키 활성화 조건
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); // 한영 글꼴 선택
            Canvas canvas = new GameObject("HUD", typeof(Canvas)).GetComponent<Canvas>(); // 고정 화면 캔버스 생성
            canvas.transform.SetParent(transform, false); // 장면과 수명 공유
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // 전장 위 화면 표시
            canvas.gameObject.AddComponent<GraphicRaycaster>(); // 화면과 전장 클릭 구분
            var scale = canvas.gameObject.AddComponent<CanvasScaler>(); // 화면 크기 보정 설정
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // 해상도에 맞춘 크기 조절
            scale.referenceResolution = new Vector2(1600, 900); // 16대9 기준 해상도
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 좁은 화면의 버튼 잘림 방지
            root = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>(); // 안전 영역 생성
            root.SetParent(canvas.transform, false); // 캔버스 중앙 고정
            root.sizeDelta = scale.referenceResolution; // 기준 폭과 높이 적용
        }

        RectTransform Place(string id, float x, float y, float w, float h, Transform parent) // 좌측 상단 기준 배치
        {
            var r = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>(); // 화면 요소 생성
            r.SetParent(parent ? parent : root, false); // 기본 부모로 안전 영역 지정
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); // 좌측 상단 기준점
            r.anchoredPosition = new Vector2(x, -y); // 아래쪽 양의 좌표 적용
            r.sizeDelta = new Vector2(w, h); // 요소 크기 지정
            return r; // 배치한 요소 반환
        }

        protected Image Box(float x, float y, float w, float h, Color color, Transform parent = null) // 배경과 구분선 생성
        {
            var image = Place("Panel", x, y, w, h, parent).gameObject.AddComponent<Image>(); // 사각 배경 추가
            image.color = color; // 색과 투명도 적용
            image.raycastTarget = false; // 장식 영역의 클릭 통과
            return image; // 배경 이미지 반환
        }

        protected Text Label(string s, float x, float y, float w, float h, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, Transform parent = null) // 화면 문구 배치
        {
            var label = Place("Label", x, y, w, h, parent).gameObject.AddComponent<Text>(); // 문구 영역 생성
            label.font = font; // 운영체제 글꼴 연결
            label.fontSize = size; // 글자 크기 지정
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; // 굵기 설정
            label.alignment = align; // 문구 정렬 기준
            label.text = s; // 표시 문구 지정
            label.color = color; // 문자 대비 설정
            label.raycastTarget = false; // 글자 아래 버튼으로 입력 전달
            label.resizeTextForBestFit = true; // 긴 번역 자동 맞춤
            label.resizeTextMinSize = Mathf.Min(size, 13); // 최소 글자 크기
            label.resizeTextMaxSize = size; // 최대 글자 크기
            return label; // 갱신용 문구 반환
        }

        protected Button Btn(string title, float x, float y, float w, float h, Action onClick, bool primary = false, Transform parent = null) // 명령 버튼 생성
        {
            Image bg = Box(x, y, w, h, Color.white, parent); // 버튼 배경 구성
            bg.name = title; // 계층 표시 이름
            bg.raycastTarget = true; // 버튼 전체 클릭 허용
            Button button = bg.gameObject.AddComponent<Button>(); // 버튼 입력 연결
            button.targetGraphic = bg; // 색을 바꿀 배경 지정
            ColorBlock c = button.colors; // 상태별 기본색 조회
            c.normalColor = c.selectedColor = primary ? Mint : Slate; // 주요 동작과 보조 동작 구분
            c.highlightedColor = primary ? Hex("A8FFF2") : Hex("385771"); // 포인터 접근 강조색
            c.pressedColor = primary ? Hex("35BDA6") : Hex("172834"); // 누름 상태 표시색
            c.disabledColor = Hex("172533"); // 비활성 버튼 색상
            button.colors = c; // 버튼 상태별 색 반영
            Label(title, 8, 1, w - 16, h - 2, 21, primary ? Ink : Light, true, TextAnchor.MiddleCenter, bg.transform); // 버튼 문구 중앙 정렬
            button.onClick.AddListener(() => { if (!SceneFlow.Instance.Busy && (!popup || parent == popup.transform)) onClick(); }); // 팝업 뒤와 로딩 중 클릭 차단
            return button; // 생성한 버튼 반환
        }

        protected void Confirm(string question, string yes, Action confirm, string no, Action cancel = null) // 공통 확인창 표시
        {
            if (popup) return; // 팝업 중복 방지
            openedFrame = Time.frameCount; // 표시 프레임 기록
            accept = confirm; // 승인 동작 등록
            reject = cancel; // 취소 동작 등록
            var shade = Box(-2000, -2000, 5600, 4900, Hex("050B14D9")); // 팝업 뒤 배경 음영
            shade.raycastTarget = true; // 뒤쪽 버튼 클릭 차단
            controls.Popup = true; // 확인창 전용 입력 적용
            popup = shade.gameObject; // 현재 팝업 저장
            Transform p = popup.transform; // 팝업 내부 배치 기준
            Box(2480, 2310, 640, 280, Ink, p); // 확인창 본문 배경
            Box(2480, 2310, 640, 5, Mint, p); // 상단 강조선
            Label(question, 2510, 2330, 580, 128, 28, Light, true, TextAnchor.MiddleCenter, p); // 확인 문구 중앙 표시
            Btn(no, 2530, 2480, 260, 68, () => Close(false), false, p); // 변경 없는 취소 버튼
            Btn(yes, 2810, 2480, 260, 68, () => Close(true), true, p); // 한 번만 실행할 승인 버튼
        }

        void Close(bool ok) // 팝업 응답과 화면 복구
        {
            if (!popup) return; // 중복 응답 차단
            Destroy(popup); // 배경과 버튼 제거
            controls.Popup = false; // 남은 차단 조건에 따른 입력 복구
            popup = null; // 현재 팝업 참조 해제
            closedFrame = Time.frameCount; // 같은 프레임의 전장 입력 차단
            (ok ? accept : reject)?.Invoke(); // 선택한 응답 실행
        }

        protected void LateUpdate() // 확인창 키보드 입력
        {
            if (!popup || SceneFlow.Instance.Busy || openedFrame == Time.frameCount) return; // 표시 직후의 중복 입력 무시
            if (controls.Cancel && closedFrame != Time.frameCount) Close(false); // 취소 요청 처리
            else if (controls.Confirm) Close(true); // 승인 요청 처리
        }
    }
}
