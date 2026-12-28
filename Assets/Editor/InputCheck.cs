using System; // 예외와 형식 조회 기능 사용
using ProjectD; // 프로젝트 입력 처리 기능 참조
using Unity.Collections; // 네이티브 메모리 누수 감지 기능 사용
using UnityEditor; // 유니티 편집기 메뉴 사용
using UnityEngine; // 좌표와 검사 로그 기능 사용
using UnityEngine.InputSystem; // 가상 입력 장치 사용
using UnityEngine.InputSystem.LowLevel; // 입력 장치 상태와 이벤트 사용

public static class InputCheck // 화면과 전투 입력 검증
{
    static void Require(bool pass, string label) // 항목별 입력 검사 결과 확인
    {
        if (!pass) throw new InvalidOperationException(label); // 검사 실패 시 예외 발생
        Debug.Log("INPUT_OK " + label); // 통과한 입력 항목 기록
    }

    [MenuItem("Project D/화면과 전투 입력 검증")] // 편집기 입력 검증 메뉴 등록
    public static void Run() // 입력 검사 일괄 실행
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("편집 모드에서 검사하세요."); // 실행 모드에서 검사 차단
        var type = Type.GetType("UnityEngine.InputSystem.InputTestFixture, Unity.InputSystem.TestFramework", true); // 입력 시험 환경의 형식 조회
        var fixture = Activator.CreateInstance(type); // 입력 시험 환경 생성
        var previous = NativeLeakDetection.Mode; // 기존 메모리 누수 감지 설정 보관
        try // 격리된 입력 시험 시도
        {
            type.GetMethod("Setup").Invoke(fixture, null); // 입력 시험 환경 초기화
            CheckCommands(); // 단축키와 마우스 동작 검증
        }
        finally // 검사 후 입력 환경 정리
        {
            type.GetMethod("TearDown").Invoke(fixture, null); // 입력 시험 환경 해제
            NativeLeakDetection.Mode = previous; // 메모리 누수 감지 설정 복원
        }
        Debug.Log("INPUT_CHECK_PASS"); // 전체 입력 검사 통과 기록
    }

    static void CheckCommands() // 화면별 입력 명령 검사
    {
        var keyboard = InputSystem.AddDevice<Keyboard>(); // 가상 키보드 추가
        var mouse = InputSystem.AddDevice<Mouse>(); // 가상 마우스 추가
        void Send(MouseState state, params Key[] keys) // 키보드와 마우스 상태 전송
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); // 키보드 상태 이벤트 등록
            InputSystem.QueueStateEvent(mouse, state); // 마우스 상태 이벤트 등록
            InputSystem.Update(); // 대기 중인 입력 반영
        }

        using (var menu = new CommandInput()) // 메뉴용 입력 맵 생성
        {
            Send(default, Key.Escape, Key.Space); // 취소와 전술 정지 키 동시 입력
            Require(menu.UI.enabled && !menu.Battle.enabled && menu.Cancel && !menu.Pause, "메뉴의 UI 입력만 활성화"); // 메뉴의 화면 입력만 활성화 확인
            Send(default); // 이전 키 입력 해제
        }
        using var game = new CommandInput(true); // 전장용 입력 맵 생성
        var point = new Vector2(340, 214); // 검사용 포인터 좌표 설정
        var click = new MouseState { position = point, scroll = Vector2.up }.WithButton(MouseButton.Left); // 왼쪽 클릭과 휠 입력 구성
        Send(click, Key.W, Key.D, Key.Space, Key.R, Key.T, Key.F, Key.Digit1); // 전장 단축키와 마우스 동시 입력
        Require(game.Move == Vector2.one && game.Pause && game.Rotate && game.Speed && game.Focus, "대각선 이동과 정지·회전·배속·초점 이동"); // 대각선 이동과 전투 단축키 검증
        Require(game.Train && game.Slot == -1, "숫자 1 단독 소총수 출격"); // 숫자 1 단독 입력의 소총수 출격 확인
        Require(game.HasMouse && game.Pointer == point && game.LeftClick && !game.RightClick && game.Scroll > 0, "마우스 위치와 좌클릭 및 확대 휠"); // 포인터 위치와 클릭 및 휠 입력 검증
        Send(default, Key.Space); // 스페이스바 누름 유지
        Require(!game.Pause && !game.Train && !game.LeftClick, "누른 상태의 일회성 명령 반복 금지"); // 일회성 명령의 중복 실행 차단 확인
        for (int i = 0; i < 3; i++) // 시설 슬롯 세 개 순회
        {
            Send(default, i == 1 ? Key.RightShift : Key.LeftShift, (Key)((int)Key.Digit1 + i)); // 좌우 Shift 키와 숫자 키 조합 입력
            Require(game.Slot == i && !game.Train, $"시설 {i + 1} 선택과 출격 분리"); // 시설 선택과 출격 구분 확인
        }
        Send(new MouseState().WithButton(MouseButton.Right), Key.Escape, Key.A, Key.S); // 우클릭과 메뉴 및 역방향 이동 입력
        Require(game.Menu && game.RightClick && game.Move == -Vector2.one, "전투 메뉴와 우클릭 및 역방향 이동"); // 전투 메뉴와 우클릭 및 역방향 이동 검증
        game.Popup = true; // 확인창 열기
        Require(game.UI.enabled && !game.Battle.enabled && !game.Menu && !game.RightClick, "팝업이 열린 회차의 입력 즉시 차단"); // 확인창 표시 즉시 전투 입력 차단 확인
        Send(click, Key.Enter, Key.Space, Key.W, Key.Digit1); // 확인 키와 전투 명령 동시 입력
        Require(game.Confirm && !game.Pause && !game.Train && game.Move == Vector2.zero && !game.HasMouse && !game.LeftClick && game.Scroll == 0, "팝업 승인만 허용하고 후방 명령 차단"); // 확인창 승인 외 전투 명령 차단 확인
        game.Story = true; // 스토리 진행 상태 설정
        game.Popup = false; // 확인창 닫기
        Send(default, Key.Escape, Key.R); // 취소와 회전 키 동시 입력
        Require(game.Cancel && !game.Rotate && !game.Battle.enabled, "팝업 종료 후 진행 중인 스토리 우선"); // 확인창 종료 후 스토리 입력 우선 확인
        game.Loading = true; // 로딩 상태 설정
        game.Story = false; // 스토리 재생 상태 해제
        Send(click, Key.Enter, Key.Space); // 로딩 중 마우스와 단축키 입력
        Require(!game.UI.enabled && !game.Battle.enabled && !game.Confirm && !game.Pause, "로딩 중 UI와 전투 맵 모두 차단"); // 로딩 중 모든 입력 맵 차단 확인
        game.Loading = false; // 로딩 상태 해제
        Require(game.UI.enabled && game.Battle.enabled && !game.LeftClick && !game.Confirm, "맵 복구 회차의 클릭 재사용 금지"); // 맵 복원 직후 기존 입력 차단 확인
        Send(default); // 이전 입력 상태 해제
        Send(click, Key.Space, Key.F); // 복원 후 마우스와 전투 단축키 입력
        Require(game.LeftClick && game.Pause && game.Focus, "전투 마우스와 단축키 정상 복구"); // 마우스와 전투 단축키 복원 확인
        game.Popup = true; // 같은 입력 회차에 확인창 열기
        game.Popup = false; // 추가 입력 없이 확인창 닫기
        Require(!game.LeftClick && !game.Pause, "같은 회차에 팝업을 닫아도 이전 입력 미전달"); // 같은 회차의 이전 명령 차단 확인
    }
}
