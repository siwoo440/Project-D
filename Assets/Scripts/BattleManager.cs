using UnityEngine; // 전투 장면 수명 관리

namespace ProjectD // 지휘부와 분리된 전투 영역
{
    [DisallowMultipleComponent] // 전투 관리자 중복 방지
    public sealed class BattleManager : MonoBehaviour // 전장 생성과 고정 간격 전투 처리
    {
        public Defense State { get; private set; } // 현재 방어 작전
        public District City { get; private set; } // 환경과 카메라
        public BattleView View { get; private set; } // 유닛과 사격 효과
        float pendingTime; // 다음 판정까지 남은 누적 시간

        public void Prepare(TrainingMap map) // 작전당 전장 하나 생성
        {
            if (State != null) throw new System.InvalidOperationException("전투가 이미 준비되었습니다."); // 중복 초기화 차단
            State = new Defense(map); // 체력과 자원 설정
            City = gameObject.AddComponent<District>(); // 전장 표시와 좌표 처리
            City.Build(map, false); // 도로와 목표 구성
            View = gameObject.AddComponent<BattleView>(); // 진영별 모형 관리
            View.Bind(City, State); // 생성과 소멸 및 공격 반영
        }

        public void Advance(float seconds) // 배속 적용 후 전투 시간
        {
            pendingTime += seconds; // 판정 간격 미만의 시간 보존
            while (pendingTime >= .02f) // 초당 50회 판정
            {
                State.Tick(.02f); // 이동과 사격 및 웨이브 갱신
                pendingTime -= .02f; // 처리한 시간 차감
            }
            View.Draw(seconds); // 프레임당 한 번 화면 갱신
        }
    }
}
