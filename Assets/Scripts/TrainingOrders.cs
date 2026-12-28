#if PROJECT_D_QA // 검증용 빌드 전용
using System.Collections; // 입력 처리와 렌더링 대기
using UnityEngine; // 화면과 지도 좌표 변환
using UnityEngine.InputSystem; // 가상 포인터
using UnityEngine.InputSystem.LowLevel; // 마우스 버튼 상태

namespace ProjectD // 전장 동작 시험
{
    public sealed partial class TrainingJourney // 실제 명령 버튼과 타일 선택 경로
    {
        IEnumerator Place(Mouse pointer, BattleManager manager, int type, int x, int z) // 카드 선택과 타일 입력
        {
            var p = new Vector2Int(x, z); // 대상 칸
            var sim = manager.State; // 실제 전투 상태
            Click(sim.map.sites[type].Name); // 카드 가림과 클릭 검사
            Vector2 pixel = manager.City.Eye.WorldToScreenPoint(District.World(p)); // 카메라 기준 클릭 좌표
            var state = new MouseState { position = pixel }; // 버튼을 놓은 채 포인터 이동
            InputSystem.QueueStateEvent(pointer, state); // 이전 UI 선택 해제
            yield return null; // 포인터 갱신 대기
            yield return null; // UI 적중 상태 갱신
            InputSystem.QueueStateEvent(pointer, state.WithButton(MouseButton.Left)); // 설치 지점 누름
            double due = Time.realtimeSinceStartupAsDouble + 3; // 숨긴 창의 장치 처리 대기 한도
            while (!pointer.leftButton.isPressed && Time.realtimeSinceStartupAsDouble < due) yield return null; // 실제 입력 처리 프레임 확인
            Debug.Log($"JOURNEY_POINT {p} expected={pixel} actual={pointer.position.ReadValue()} down={pointer.leftButton.isPressed} enabled={pointer.enabled}"); // 가상 포인터 좌표 기록
            yield return null; // 배치 결과 반영
            InputSystem.QueueStateEvent(pointer, new MouseState { position = pixel }); // 마우스 놓기
            yield return new WaitForSecondsRealtime(.15f); // 카드 강조와 명령 갱신
            Require(sim.Site(p)?.kind == type, $"시설 배치 실패 {p} {type}"); // 실제 설치 위치 확인
        }

        IEnumerator FieldOrders(BattleManager manager) // 한영 명령과 교전 검사
        {
            var behavior = InputSystem.settings.backgroundBehavior; // 실행 환경의 포커스 정책 저장
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // 숨긴 검증 창의 포인터 유지
            var pointer = InputSystem.AddDevice<Mouse>(); // 실제 마우스와 분리
            try // 실패 시 가상 장치 정리
            {
                if (!pointer.enabled) InputSystem.EnableDevice(pointer); // 시험 장치만 활성화
                manager.GetComponent<BattleScreen>().SelectPointer(pointer); // 검증 마우스 전용 입력
                yield return null; // 장치 변경 반영
                yield return Place(pointer, manager, 0, -2, 1); // 교차로 상단 초소
                yield return Place(pointer, manager, 1, -2, 0); // 좌측 대포
                yield return Place(pointer, manager, 0, 0, 0); // 중앙 초소
                yield return Place(pointer, manager, 2, 3, 0); // 도로 방향 훈련소
                yield return Popup(Words.Start, Words.Start, Words.Cancel); // 웨이브 확인창
                Click(Words.Start); // 실제 교전 개시
                yield return WaitForScreen("Battle"); // 전투 입력 복원
                yield return new WaitForSecondsRealtime(.16f); // 훈련소 활성 대기
                Click(L("소총수 출격","Deploy rifleman")); // 인력 소모와 유닛 생성
                yield return new WaitForSecondsRealtime(1.26f); // 양쪽 경로 진행
                var state = manager.State; // 판정 결과 확인
                Require(state.enemies.Count > 0 && state.allies.Exists(a => a.kind == 3) && state.People < state.map.people, "출격 또는 적 등장 실패"); // 아군과 적 동시 출현
                Click(L("정지","Pause")); // 명령 중 일시정지
                yield return WaitForScreen("Battle", "combat"); // 모델 7종 동시 표시
                float frozen = state.Timer; // 정지 시각
                yield return new WaitForSecondsRealtime(.15f); // 실제 시간만 경과
                Require(frozen == state.Timer, "전술 정지 중 시간 진행"); // 정지 상태 검증
                Click(L("재개", "Play")); // 작전 재개
                yield return new WaitForSecondsRealtime(.15f); // 시간 복귀 대기
                Require(state.Timer > frozen, "전술 정지 해제 실패"); // 시간 갱신 확인
                Debug.Log("JOURNEY_COMBAT_OK " + journey); // 명령 검증 기록
            }
            finally // 입력 장치 복구
            {
                InputSystem.settings.backgroundBehavior = behavior; // 포커스 정책 복원
                InputSystem.RemoveDevice(pointer); // 시험 마우스 제거
            }
        }
    }
}
#endif // 배포본에서 제외
