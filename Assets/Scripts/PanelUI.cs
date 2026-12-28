using System; // 버튼과 팝업 처리 함수를 전달한다.
using UnityEngine; // 해상도와 색상, 글꼴을 관리한다.
using UnityEngine.UI; // Unity UI로 실제 조작 요소를 구성한다.
using UnityEngine.InputSystem; // 확인과 취소 단축키를 읽는다.

namespace ProjectD // 게임 화면 구현을 모은다.
{
    public class PanelUI : MonoBehaviour // 메뉴와 전투 화면의 공통 UI를 제공한다.
    {
#if PROJECT_D_QA // 시험 실행의 언어 설정을 실제 사용자와 분리한다.
        static string LocaleKey => "ProjectD.QA.Language." + Environment.GetEnvironmentVariable("PROJECT_D_PROFILE"); // 검증 프로필의 선택을 기억한다.
#else // 일반 배포본에서 기존 설정 키를 유지한다.
        const string LocaleKey = "ProjectD.Language"; // 게임 진행과 별도로 언어 설정을 보관한다.
#endif // 공통 언어 판정을 사용한다.
        public static bool English => PlayerPrefs.GetInt(LocaleKey, 0) == 1; // 선택된 언어를 확인한다.
        public static bool HasLanguage => PlayerPrefs.HasKey(LocaleKey); // 최초 실행 여부를 확인한다.
        public static string L(string ko, string en) => English ? en : ko; // 선택한 언어의 문구를 반환한다.
        public static void Language(bool english) // 다음 실행에도 같은 언어를 적용한다.
        {
            PlayerPrefs.SetInt(LocaleKey, english ? 1 : 0); // 선택한 언어를 기록한다.
            PlayerPrefs.Save(); // 설정을 디스크에 반영한다.
        }

        protected static readonly Color Ink = Hex("0B1725"); // 화면 바탕의 남색을 지정한다.
        protected static readonly Color Slate = Hex("203547"); // 보조 버튼의 기본색을 지정한다.
        protected static readonly Color Mint = Hex("53E8D1"); // 확정과 아군을 강조한다.
        protected static readonly Color Coral = Hex("FF795F"); // 위험한 선택을 표시한다.
        protected static readonly Color Light = Hex("ECF6F8"); // 주요 문구의 명도를 높인다.
        protected static readonly Color Dim = Hex("A2BACE"); // 부가 설명의 색상을 지정한다.
        protected static readonly Color Gold = Hex("FFC765"); // 에너지와 경고를 구분한다.
        protected RectTransform root; // 가상 해상도를 기준으로 배치한다.
        static Font font; // 장면마다 한글 글꼴을 중복 생성하지 않는다.
        GameObject popup; // 최상위 팝업의 입력 우선권을 관리한다.
        int openedFrame; // 팝업을 연 키가 같은 프레임에 취소 동작을 하지 않도록 한다.
        Action accept, reject; // 팝업 응답에 따른 처리를 보관한다.
        int closedFrame = -1; // 팝업을 닫은 클릭이 전장에 전달되지 않도록 한다.
        protected bool Blocked => popup != null || closedFrame == Time.frameCount || SceneFlow.Instance.Busy; // 전환과 확인 중에는 뒤쪽 입력을 막는다.
        protected static Color Hex(string value) // 팔레트의 색상 코드를 변환한다.
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color result); // 투명도를 포함한 색상도 지원한다.
            return result; // 변환한 색상을 반환한다.
        }

        protected void Setup() // 화면 종류에 맞는 공통 캔버스를 구성한다.
        {
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); // 설치된 글꼴로 한국어와 영어를 표시한다.
            Canvas canvas = new GameObject("HUD", typeof(Canvas)).GetComponent<Canvas>(); // 화면에 고정되는 UI를 만든다.
            canvas.transform.SetParent(transform, false); // 장면과 함께 해제한다.
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // 전장 위에 글자와 버튼을 표시한다.
            canvas.gameObject.AddComponent<GraphicRaycaster>(); // 전장과 UI 클릭을 분리한다.
            var scale = canvas.gameObject.AddComponent<CanvasScaler>(); // 화면 크기에 따라 요소를 확대한다.
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // 해상도 비율을 반영한다.
            scale.referenceResolution = new Vector2(1600, 900); // 16대9 화면을 기준으로 삼는다.
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 좁은 화면에서도 버튼을 자르지 않는다.
            root = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>(); // 안전 영역을 정의한다.
            root.SetParent(canvas.transform, false); // 캔버스 중앙에 고정한다.
            root.sizeDelta = scale.referenceResolution; // 좌표의 기준 폭과 높이를 통일한다.
        }

        RectTransform Place(string id, float x, float y, float w, float h, Transform parent) // 왼쪽 위 기준 좌표로 요소를 배치한다.
        {
            var r = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>(); // UI 요소를 생성한다.
            r.SetParent(parent ? parent : root, false); // 별도 부모가 없으면 안전 영역을 사용한다.
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); // 왼쪽 위가 위치 기준이 되게 한다.
            r.anchoredPosition = new Vector2(x, -y); // 아래로 증가하는 화면 좌표를 적용한다.
            r.sizeDelta = new Vector2(w, h); // 지정한 크기를 사용한다.
            return r; // 만들어진 요소를 전달한다.
        }

        protected Image Box(float x, float y, float w, float h, Color color, Transform parent = null) // 배경과 구분선에 사용할 직사각형을 만든다.
        {
            var image = Place("Panel", x, y, w, h, parent).gameObject.AddComponent<Image>(); // 배경을 추가한다.
            image.color = color; // 지정된 색과 투명도를 적용한다.
            image.raycastTarget = false; // 장식용 요소는 클릭을 가로채지 않는다.
            return image; // 필요하면 이후에 색을 갱신할 수 있도록 한다.
        }

        protected Text Label(string s, float x, float y, float w, float h, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, Transform parent = null) // 화면과 버튼에 문구를 배치한다.
        {
            var label = Place("Label", x, y, w, h, parent).gameObject.AddComponent<Text>(); // 문구 영역을 만든다.
            label.font = font; // 운영체제 글꼴을 연결한다.
            label.fontSize = size; // 글꼴 크기를 적용한다.
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; // 강조 단계를 지정한다.
            label.alignment = align; // 문구의 기준점을 정한다.
            label.text = s; // 표시할 내용을 넣는다.
            label.color = color; // 문자 대비를 지정한다.
            label.raycastTarget = false; // 글자 아래의 버튼이 입력을 받게 한다.
            label.resizeTextForBestFit = true; // 긴 번역이 잘리지 않도록 한다.
            label.resizeTextMinSize = Mathf.Min(size, 13); // 지나치게 작은 글씨를 제한한다.
            label.resizeTextMaxSize = size; // 기본 크기보다 커지지 않도록 한다.
            return label; // 상태가 바뀌면 텍스트만 교체한다.
        }

        protected Button Btn(string title, float x, float y, float w, float h, Action onClick, bool primary = false, Transform parent = null) // 화면 이동과 명령용 버튼을 만든다.
        {
            Image bg = Box(x, y, w, h, Color.white, parent); // 버튼 배경을 구성한다.
            bg.name = title; // 계층에서 버튼의 역할을 표시한다.
            bg.raycastTarget = true; // 배경 전체에서 클릭을 허용한다.
            Button button = bg.gameObject.AddComponent<Button>(); // UI 입력과 버튼 상태를 연결한다.
            button.targetGraphic = bg; // 버튼 상태에 따라 배경색을 변경한다.
            ColorBlock c = button.colors; // 상태별 기본값을 가져온다.
            c.normalColor = c.selectedColor = primary ? Mint : Slate; // 주요 행동과 보조 행동을 구분한다.
            c.highlightedColor = primary ? Hex("A8FFF2") : Hex("385771"); // 포인터가 올라간 버튼을 강조한다.
            c.pressedColor = primary ? Hex("35BDA6") : Hex("172834"); // 클릭 상태에 피드백을 준다.
            c.disabledColor = Hex("172533"); // 비활성 버튼을 어둡게 처리한다.
            button.colors = c; // 버튼 상태 색상을 적용한다.
            Label(title, 8, 1, w - 16, h - 2, 21, primary ? Ink : Light, true, TextAnchor.MiddleCenter, bg.transform); // 버튼 중앙에 문구를 배치한다.
            button.onClick.AddListener(() => { if (!SceneFlow.Instance.Busy && (!popup || parent == popup.transform)) onClick(); }); // 팝업 뒤의 버튼이나 로딩 중인 버튼 실행을 차단한다.
            return button; // 활성화 상태 변경을 지원한다.
        }

        protected void Confirm(string question, string yes, Action confirm, string no, Action cancel = null) // 확인과 취소를 지원하는 공통 창을 연다.
        {
            if (popup) return; // 팝업 중첩을 막는다.
            openedFrame = Time.frameCount; // 입력을 받은 프레임을 기록한다.
            accept = confirm; // 승인 동작을 저장한다.
            reject = cancel; // 취소 동작을 저장한다.
            var shade = Box(-2000, -2000, 5600, 4900, Hex("050B14D9")); // 배경과 활성 창을 구분한다.
            shade.raycastTarget = true; // 뒤쪽 버튼에 클릭이 전달되지 않게 한다.
            popup = shade.gameObject; // 현재 팝업을 기록한다.
            Transform p = popup.transform; // 팝업 자식들의 기준을 맞춘다.
            Box(2480, 2310, 640, 280, Ink, p); // 확인창 본문을 만든다.
            Box(2480, 2310, 640, 5, Mint, p); // 상단에 강조선을 넣는다.
            Label(question, 2510, 2330, 580, 128, 28, Light, true, TextAnchor.MiddleCenter, p); // 요청 내용을 중앙에 표시한다.
            Btn(no, 2530, 2480, 260, 68, () => Close(false), false, p); // 변경 없이 돌아갈 수 있다.
            Btn(yes, 2810, 2480, 260, 68, () => Close(true), true, p); // 요청을 한 번만 실행한다.
        }

        void Close(bool ok) // 팝업 입력을 처리하고 화면을 복구한다.
        {
            if (!popup) return; // 중복 확정을 막는다.
            Destroy(popup); // 배경과 버튼을 함께 제거한다.
            popup = null; // 다음 팝업을 허용한다.
            closedFrame = Time.frameCount; // 같은 프레임의 전장 입력을 무시한다.
            (ok ? accept : reject)?.Invoke(); // 선택한 응답에 맞는 처리를 실행한다.
        }

        protected void LateUpdate() // 키보드로 확인창을 선택한다.
        {
            var keyboard = Keyboard.current; // 키보드가 연결되어 있는지 확인한다.
            if (!popup || keyboard == null || SceneFlow.Instance.Busy || openedFrame == Time.frameCount) return; // 이전 프레임에서 열린 창만 처리한다.
            if (keyboard.escapeKey.wasPressedThisFrame && closedFrame != Time.frameCount) Close(false); // 취소하면 이전 상태로 돌아간다.
            else if (keyboard.enterKey.wasPressedThisFrame) Close(true); // 엔터 키로 동작을 확정한다.
        }
    }
}
