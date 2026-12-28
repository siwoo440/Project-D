using System; // 입력 자원 해제 인터페이스 사용
using UnityEngine; // 이동 벡터와 화면 좌표 사용
using UnityEngine.InputSystem; // 유니티 입력 시스템 사용
using UnityEngine.InputSystem.LowLevel; // 입력 갱신 회차 조회 기능 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public sealed class CommandInput : IDisposable // 단축키와 마우스 입력 관리
    {
        public InputActionMap UI { get; } = new("UI"); // 메뉴와 확인창용 입력 맵
        public InputActionMap Battle { get; } = new("Battle"); // 전투 조작용 입력 맵
        readonly bool battlefield; // 전장 화면 여부
        readonly InputAction cancel, confirm, menu, pause, speed, rotate, focus; // 화면과 전투 단축키
        readonly InputAction shift, first, second, third, move; // 시설 선택과 카메라 이동 입력
        readonly InputAction pointer, scroll, left, right; // 마우스 위치와 휠 및 버튼 입력
        bool popup, story, loading, disposed; // 입력 차단 조건별 상태
        uint uiOpened, battleOpened; // 입력 맵별 활성화 회차

        public CommandInput(bool battle = false) // 화면 종류별 입력 설정
        {
            battlefield = battle; // 전장 화면 여부 저장
            cancel = UI.AddAction("Cancel", InputActionType.Button, "<Keyboard>/escape"); // Esc 키에 취소 연결
            confirm = UI.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter"); // Enter 키에 확인 연결
            menu = Battle.AddAction("Menu", InputActionType.Button, "<Keyboard>/escape"); // Esc 키에 전투 메뉴 연결
            pause = Battle.AddAction("Pause", InputActionType.Button, "<Keyboard>/space"); // 스페이스바에 전술 정지 연결
            speed = Battle.AddAction("Speed", InputActionType.Button, "<Keyboard>/t"); // T 키에 배속 전환 연결
            rotate = Battle.AddAction("Rotate", InputActionType.Button, "<Keyboard>/r"); // R 키에 시설 회전 연결
            focus = Battle.AddAction("Focus", InputActionType.Button, "<Keyboard>/f"); // F 키에 지휘소 시점 이동 연결
            shift = Battle.AddAction("Shift", InputActionType.Value, "<Keyboard>/shift"); // 양쪽 Shift 키 연결
            first = Battle.AddAction("First", InputActionType.Button, "<Keyboard>/1"); // 숫자 1에 초소 선택과 출격 연결
            second = Battle.AddAction("Second", InputActionType.Button, "<Keyboard>/2"); // 숫자 2에 대포 선택 연결
            third = Battle.AddAction("Third", InputActionType.Button, "<Keyboard>/3"); // 숫자 3에 훈련소 선택 연결
            move = Battle.AddAction("Move", InputActionType.Value); // 카메라 이동 입력 생성
            move.AddCompositeBinding("2DVector(mode=1)") // 두 축의 이동 키 조합 설정
                .With("Up", "<Keyboard>/w") // W 키에 전진 연결
                .With("Down", "<Keyboard>/s") // S 키에 후진 연결
                .With("Left", "<Keyboard>/a") // A 키에 왼쪽 이동 연결
                .With("Right", "<Keyboard>/d"); // D 키에 오른쪽 이동 연결
            pointer = Battle.AddAction("Pointer", InputActionType.Value, "<Mouse>/position"); // 마우스 화면 좌표 연결
            scroll = Battle.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y"); // 세로 휠에 확대와 축소 연결
            left = Battle.AddAction("LeftClick", InputActionType.Button, "<Mouse>/leftButton"); // 왼쪽 버튼에 설치와 선택 연결
            right = Battle.AddAction("RightClick", InputActionType.Button, "<Mouse>/rightButton"); // 오른쪽 버튼에 취소 연결
            Refresh(); // 초기 입력 맵 상태 적용
        }

        public bool Popup // 확인창 입력 차단 설정
        {
            get => popup; // 확인창 상태 조회
            set => SetBlock(ref popup, value); // 확인창 차단 조건 갱신
        }

        public bool Story // 스토리 재생 중 입력 차단 설정
        {
            get => story; // 스토리 재생 상태 조회
            set => SetBlock(ref story, value); // 스토리 차단 조건 갱신
        }

        public bool Loading // 장면 전환 중 입력 차단 설정
        {
            get => loading; // 로딩 상태 조회
            set => SetBlock(ref loading, value); // 로딩 차단 조건 갱신
        }

        void SetBlock(ref bool state, bool value) // 입력 차단 조건 변경 처리
        {
            if (disposed || state == value) return; // 해제된 맵과 동일 상태 제외
            state = value; // 새 차단 상태 저장
            Refresh(); // 모든 차단 조건 재평가
        }

        void Refresh() // 입력 맵별 활성 상태 갱신
        {
            SetEnabled(UI, !loading, ref uiOpened); // 로딩 외에는 화면 입력 허용
            SetEnabled(Battle, battlefield && !loading && !popup && !story, ref battleOpened); // 차단 조건이 없는 전장만 조작 허용
        }

        static void SetEnabled(InputActionMap map, bool enabled, ref uint opened) // 입력 맵 활성화와 회차 관리
        {
            if (map.enabled == enabled) return; // 중복 상태 변경 방지
            if (enabled) // 맵 활성화 요청 확인
            {
                opened = InputState.updateCount; // 현재 입력 갱신 회차 기록
                map.Enable(); // 입력 맵 활성화
            }
            else map.Disable(); // 입력 맵 비활성화
        }

        bool UIReady => !disposed && UI.enabled && InputState.updateCount != uiOpened; // 활성화 직후의 화면 입력 제외
        bool BattleReady => !disposed && Battle.enabled && InputState.updateCount != battleOpened; // 활성화 직후의 전투 입력 제외
        public bool Cancel => UIReady && cancel.WasPressedThisFrame(); // 취소 키 누름 확인
        public bool Confirm => UIReady && confirm.WasPressedThisFrame(); // 확인 키 누름 확인
        public bool Menu => BattleReady && menu.WasPressedThisFrame(); // 전투 메뉴 호출 확인
        public bool Pause => BattleReady && pause.WasPressedThisFrame(); // 전술 정지 전환 확인
        public bool Speed => BattleReady && speed.WasPressedThisFrame(); // 배속 변경 요청 확인
        public bool Rotate => BattleReady && rotate.WasPressedThisFrame(); // 시설 회전 요청 확인
        public bool Focus => BattleReady && focus.WasPressedThisFrame(); // 지휘소 시점 이동 확인
        public bool Train => BattleReady && !shift.IsPressed() && first.WasPressedThisFrame(); // Shift 없이 숫자 1로 출격 요청
        public Vector2 Move => BattleReady ? move.ReadValue<Vector2>() : Vector2.zero; // 카메라 이동 벡터 조회
        public bool HasMouse => BattleReady && pointer.controls.Count > 0; // 마우스 입력 가능 여부 확인
        public Vector2 Pointer => BattleReady ? pointer.ReadValue<Vector2>() : Vector2.zero; // 포인터 화면 좌표 조회
        public float Scroll => BattleReady ? scroll.ReadValue<float>() : 0; // 세로 휠 이동량 조회
        public bool LeftClick => BattleReady && left.WasPressedThisFrame(); // 왼쪽 버튼 누름 확인
        public bool RightClick => BattleReady && right.WasPressedThisFrame(); // 오른쪽 버튼 누름 확인

        public int Slot // 선택한 시설 슬롯 번호
        {
            get // 동시 입력의 슬롯 우선순위 판별
            {
                if (!BattleReady || !shift.IsPressed()) return -1; // Shift 조합 외 입력 제외
                if (third.WasPressedThisFrame()) return 2; // 훈련소 슬롯 선택
                if (second.WasPressedThisFrame()) return 1; // 대포 슬롯 선택
                return first.WasPressedThisFrame() ? 0 : -1; // 초소 선택 또는 미선택 판별
            }
        }

        public void Dispose() // 두 입력 맵의 자원 해제
        {
            if (disposed) return; // 중복 해제 방지
            disposed = true; // 추가 입력 차단
            Battle.Disable(); // 전투 입력 감시 중지
            UI.Disable(); // 화면 입력 감시 중지
            Battle.Dispose(); // 전투 입력 맵 자원 반환
            UI.Dispose(); // 화면 입력 맵 자원 반환
        }
    }
}
