using System; // 직렬화 특성 사용
using System.Collections.Generic; // 이동 경로 목록 사용
using UnityEngine; // 유니티 좌표와 보간 기능 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    [Serializable] // 훈련 전장 설정 직렬화
    public sealed class TrainingMap // 훈련 전장 데이터
    {
        [Serializable] // 웨이브 설정 직렬화
        public class Wave // 웨이브별 적 출현 규칙
        {
            public int count, hp, armor, portal; // 적 수와 방어 능력 및 포탈 체력
            public float interval, speed; // 적 출현 간격과 이동 속도
        }
        [Serializable] // 개체 능력치 직렬화
        public class Stats // 시설과 소총수의 능력치
        {
            public string ko, en; // 한국어와 영어 명칭
            public int cost, hp, armor, damage; // 배치 비용과 전투 능력치
            public float interval, range; // 공격 간격과 사거리
            public string Name => PanelUI.L(ko, en); // 선택 언어의 명칭 조회
        }
        public int halfWidth, halfDepth, prepareSeconds, hq; // 전장 범위와 준비 시간 및 지휘소 내구도
        public int energy, energyMax, people, peopleMax, stamina; // 초기 자원과 보유 상한
        public float energyRate, peopleRate, rewardTime, zoomMin, zoomMax; // 회복량과 보상 시간 및 확대 범위
        public int rewardEnergy, rewardPeople, enemyDamage, upgradeCost, levelMax; // 자원 보상과 공격력 및 강화 설정
        public float enemyRange, enemyInterval, rifleSpeed, upgradeRatio; // 적 공격 조건과 소총수 속도 및 강화 배율
        [Serializable] public sealed class Branch { public Vector2Int[] nodes; } // 분기 도로의 노드 연결 순서
        public Branch[] branches; // 분기 도로 목록
        public StreetPlan.Prop[] props; // 건물과 소품의 배치 정보
        [NonSerialized] public StreetPlan plan; // 실행 중 생성한 도로와 점유 정보
        public Vector2Int[] route; // 포탈에서 지휘소까지의 경로 노드
        public Wave[] waves; // 웨이브별 설정 목록
        public Stats[] sites; // 편성한 시설별 능력치
        public Stats rifle; // 소총수 능력치
        [NonSerialized] public List<Vector2Int> path = new(); // 실행 중 계산한 이동 경로

        public static TrainingMap Read() // 훈련 설정과 이동 경로 준비
        {
            var d = JsonUtility.FromJson<TrainingMap>(Resources.Load<TextAsset>("Training").text); // 훈련용 JSON 데이터 불러오기
            d.plan = new StreetPlan(d); // 도로 연결과 시설 배치 검증
            return d; // 준비된 전장 설정 반환
        }
        public bool Inside(Vector2Int p) => Mathf.Abs(p.x) <= halfWidth && Mathf.Abs(p.y) <= halfDepth; // 전장 범위 내 타일 판별
        public Vector2 At(float distance) // 경로 진행도에 따른 위치 계산
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(distance), 0, path.Count - 2); // 현재 이동 구간의 첫 타일 선택
            return Vector2.Lerp(path[i], path[i + 1], distance - i); // 인접 타일 사이의 좌표 보간
        }
    }
}
