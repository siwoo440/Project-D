using System; // 시험 수치를 외부 데이터에서 읽는다.
using System.Collections.Generic; // 타일 중심과 시설 위치를 관리한다.
using UnityEngine; // 전장 좌표 변환과 거리 계산을 사용한다.

namespace ProjectD // 훈련 전장 설정을 분리한다.
{
    [Serializable] // 전투와 시각화가 같은 훈련 데이터를 읽도록 한다.
    public sealed class TrainingMap // 미확정 수치는 훈련 전용 JSON에 둔다.
    {
        [Serializable] // 웨이브별 적과 포탈 정보를 저장한다.
        public class Wave // 한 웨이브의 출현 규칙을 묶는다.
        {
            public int count, hp, armor, portal; // 출현 수와 적의 방어 능력 및 포탈 체력을 읽는다.
            public float interval, speed; // 출현 간격과 타일 이동 속도를 읽는다.
        }
        [Serializable] // 시설과 소총수의 능력치를 불러온다.
        public class Stats // 배치와 공격에 쓰는 값을 관리한다.
        {
            public string ko, en; // 이름의 두 언어 표기를 관리한다.
            public int cost, hp, armor, damage; // 비용과 생존 및 공격 능력치를 정의한다.
            public float interval, range; // 공격 간격과 사거리를 타일 단위로 관리한다.
            public string Name => PanelUI.L(ko, en); // 선택한 언어에 맞게 표시한다.
        }
        public int halfWidth, halfDepth, prepareSeconds, hq; // 타일 경계와 준비시간 및 지휘소 내구도를 지정한다.
        public int energy, energyMax, people, peopleMax, stamina; // 훈련 전장의 초기 재화와 상한을 읽는다.
        public float energyRate, peopleRate, rewardTime, zoomMin, zoomMax; // 회복과 보상 및 카메라 범위를 불러온다.
        public int rewardEnergy, rewardPeople, enemyDamage, upgradeCost, levelMax; // 공격 및 시설의 조정 가능한 시험값을 보관한다.
        public float enemyRange, enemyInterval, rifleSpeed, upgradeRatio; // 교전과 강화 배율을 설정한다.
        public Vector2Int[] route; // 포탈에서 지휘소까지 경로의 모서리를 읽는다.
        public Wave[] waves; // 웨이브 순서를 기록한다.
        public Stats[] sites; // 편성한 시설 슬롯과 연결한다.
        public Stats rifle; // 시험 출격용 소총수 정보를 보관한다.
        [NonSerialized] public List<Vector2Int> path = new(); // 실행 시 이동 타일을 한 번만 펼친다.

        public static TrainingMap Read() // 모든 개체에서 공유할 타일 경로를 생성한다.
        {
            var d = JsonUtility.FromJson<TrainingMap>(Resources.Load<TextAsset>("Training").text); // 외부 훈련 규격을 불러온다.
            d.path = new List<Vector2Int> { d.route[0] }; // 포탈을 첫 타일로 등록한다.
            for (int i = 1; i < d.route.Length; i++) // 직선 구간별로 이동 경로를 채운다.
            {
                var delta = d.route[i] - d.route[i - 1]; // 두 모서리의 상대 위치를 확인한다.
                if (delta.x * delta.y != 0 || delta == Vector2Int.zero) throw new FormatException("경로는 상하좌우로만 연결합니다."); // 잘못된 경로를 차단한다.
                var dir = new Vector2Int(Math.Sign(delta.x), Math.Sign(delta.y)); // 단위 이동 방향을 구한다.
                for (var p = d.route[i - 1]; p != d.route[i];) // 다음 모서리까지 타일을 추가한다.
                {
                    p += dir; // 타일 한 칸을 전진한다.
                    if (!d.Inside(p) || d.path.Contains(p)) throw new FormatException("훈련 경로의 범위 또는 중복을 확인하세요."); // 범위 밖 경로와 중복을 검출한다.
                    d.path.Add(p); // 지상 이동과 설치 검사에 같은 타일을 쓴다.
                }
            }
            return d; // 준비된 훈련 설정을 반환한다.
        }
        public bool Inside(Vector2Int p) => Mathf.Abs(p.x) <= halfWidth && Mathf.Abs(p.y) <= halfDepth; // 경계를 포함한 유효 칸을 판별한다.
        public Vector2 At(float distance) // 이동 중에도 타일 중심 사이를 따라가도록 한다.
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(distance), 0, path.Count - 2); // 현재 구간의 두 타일을 선택한다.
            return Vector2.Lerp(path[i], path[i + 1], distance - i); // X와 Z에 대응하는 평면 좌표를 반환한다.
        }
    }
}
