using System; // 예외와 수학 함수 사용
using System.Collections.Generic; // 경로와 점유 칸 자료 구조 사용
using UnityEngine; // 유니티 격자 좌표 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public sealed class StreetPlan // 도로와 시설 배치 관리
    {
        public enum Tile { Asphalt, Center, Divider, Crossing, Junction, Walk, Curb, Plaza, Drain, StopLine } // 노면 타일 종류
        [Serializable] // 시설 배치 정보 직렬화
        public sealed class Prop // 시설의 위치와 크기 정보
        {
            public string kind; // 시설 종류
            public int x, z, width, depth, height; // 기준 좌표와 시설 치수
            public Vector3 Center => new(x + (width - 1) * .5f, 0, z + (depth - 1) * .5f); // 시설 바닥의 중심 좌표 계산
            public Vector3Int Size => new(width, height, depth); // 시설 크기를 3축 좌표로 변환
        }
        readonly Dictionary<Vector2Int, List<Vector2Int>> links = new(); // 칸별 이동 경로 목록
        readonly Dictionary<Vector2Int, Prop> occupied = new(); // 칸별 점유 시설 정보
        Vector2Int gate, headquarters; // 포탈과 지휘소 기준점
        public bool Reserved(Vector2Int p) => Near(p, gate) || Near(p, headquarters); // 두 거점의 점유 영역
        static bool Near(Vector2Int p, Vector2Int anchor) => Mathf.Abs(p.x - anchor.x) <= 1 && Mathf.Abs(p.y - anchor.y) <= 1; // 중심과 주변 여덟 칸
        public Prop At(Vector2Int p) => occupied.TryGetValue(p, out var prop) ? prop : null; // 해당 칸의 시설 조회
        public bool OnLane(Vector2Int p) => links.ContainsKey(p); // 이동 경로 포함 여부 확인
        public bool Linked(Vector2Int p, Vector2Int next) => links.TryGetValue(p, out var exits) && exits.Contains(next); // 두 칸의 연결 여부 확인
        public static Tile Ground(Vector2Int p, out int turn) // 노면 종류와 회전 방향 결정
        {
            int x = Mathf.Abs(p.x), z = Mathf.Abs(p.y); // 교차로 중심과의 축별 거리 계산
            bool vertical = z > x; // 남북 방향 도로 판별
            turn = vertical ? 1 : 0; // 90도 단위 회전 횟수 지정
            int along = vertical ? z : x, across = vertical ? x : z; // 진행 방향과 폭 방향 거리 구분
            if (across > 2) // 차도 바깥 구역 판별
            {
                if (across == 3) // 경계석 구역 판별
                {
                    turn = vertical ? p.x > 0 ? 1 : 3 : p.y > 0 ? 0 : 2; // 도로 방향에 맞춰 경계석 회전
                    return along % 5 == 0 ? Tile.Drain : Tile.Curb; // 다섯 칸마다 빗물받이 배치
                }
                return (x + z) % 5 == 0 ? Tile.Plaza : Tile.Walk; // 광장과 보도 타일 선택
            }
            if (along <= 2) return Tile.Junction; // 교차로 중앙 타일 선택
            if (along == 3) return Tile.Crossing; // 횡단보도 타일 선택
            if (along == 4 && across > 0 && p.x * p.y * (vertical ? -1 : 1) > 0) return Tile.StopLine; // 진입 차로 정지선 배치
            return across == 0 ? Tile.Center : across == 1 ? Tile.Divider : Tile.Asphalt; // 중앙선과 차선 및 아스팔트 구분
        }
        public StreetPlan(TrainingMap map) // 지도 검증과 이동 경로 구성
        {
            if (map.route == null || map.route.Length < 2 || !map.Inside(map.route[0])) throw new FormatException("포탈과 지휘소 노드가 필요합니다."); // 경로 노드 수와 출발점 검증
            Connect(map, map.route); // 포탈과 지휘소의 주 경로 연결
            if (map.branches != null) foreach (var branch in map.branches) // 분기 경로 순회
            {
                if (branch?.nodes == null || branch.nodes.Length < 2 || !OnLane(branch.nodes[0]) || !OnLane(branch.nodes[^1])) throw new FormatException("분기 양끝을 기존 경로에 연결하세요."); // 분기 양단의 연결 상태 검증
                Connect(map, branch.nodes); // 분기 노드 연결
            }
            gate = map.route[0]; // 침공 거점
            headquarters = map.route[^1]; // 방어 거점
            map.path = Shortest(map.route[0], map.route[^1]); // 훈련용 최단 경로 저장
            foreach (var prop in map.props ?? Array.Empty<Prop>()) // 지도 내 시설 순회
            {
                if (string.IsNullOrWhiteSpace(prop.kind) || prop.width < 1 || prop.depth < 1 || prop.height < 1 || prop.depth > map.halfDepth * 2 + 1 || prop.width > map.halfWidth * 2 + 1) throw new FormatException("오브젝트의 종류와 크기를 확인하세요."); // 시설 종류와 크기 검증
                for (int dx = 0; dx < prop.width; dx++) // 가로 칸 순회
                {
                    for (int dz = 0; dz < prop.depth; dz++) // 세로 칸 순회
                    {
                        var p = new Vector2Int(prop.x + dx, prop.z + dz); // 점유할 타일 좌표 계산
                        if (!map.Inside(p) || OnLane(p) || Reserved(p) || !occupied.TryAdd(p, prop)) throw new FormatException($"{prop.kind} 배치 충돌 {p}"); // 경계 이탈과 배치 충돌 검사
                    }
                }
            }
        }
        void Connect(TrainingMap map, Vector2Int[] nodes) // 인접한 경로 노드 연결
        {
            var visited = new HashSet<Vector2Int> { nodes[0] }; // 중복 검사용 방문 기록 생성
            for (int i = 1; i < nodes.Length; i++) // 순서대로 경로 노드 순회
            {
                var delta = nodes[i] - nodes[i - 1]; // 다음 노드까지의 변위 계산
                if (!map.Inside(nodes[i]) || delta.x * delta.y != 0 || delta == Vector2Int.zero) throw new FormatException("경로는 격자 안에서 상하좌우로만 연결합니다."); // 격자 범위와 이동 방향 검증
                var step = new Vector2Int(Math.Sign(delta.x), Math.Sign(delta.y)); // 한 칸의 이동 방향 계산
                for (var p = nodes[i - 1]; p != nodes[i]; p += step) // 구간 내 타일 순회
                {
                    var next = p + step; // 다음 타일 좌표 계산
                    if (!visited.Add(next)) throw new FormatException($"중복 경로 {next}"); // 경로 내 중복 칸 확인
                    if (!OnLane(p)) links[p] = new List<Vector2Int>(); // 현재 칸의 출구 목록 생성
                    if (!OnLane(next)) links[next] = new List<Vector2Int>(); // 다음 칸의 출구 목록 생성
                    if (!links[p].Contains(next)) links[p].Add(next); // 중복 없이 이동 방향 등록
                }
            }
        }
        public List<Vector2Int> Shortest(Vector2Int from, Vector2Int goal) // 칸 수 기준 최단 경로 탐색
        {
            var frontier = new Queue<Vector2Int>(); // 탐색 대기열 생성
            var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from }; // 직전 칸 기록 초기화
            frontier.Enqueue(from); // 출발점 대기열 등록
            while (frontier.Count > 0) // 남은 탐색 후보 확인
            {
                var p = frontier.Dequeue(); // 다음 탐색 대상 추출
                if (p == goal) break; // 목표 도착 시 탐색 중지
                if (!links.TryGetValue(p, out var exits)) continue; // 출구 없는 칸 제외
                foreach (var next in exits) if (prev.TryAdd(next, p)) frontier.Enqueue(next); // 미방문 이웃 칸 등록
            }
            if (!prev.ContainsKey(goal) || from == goal) throw new FormatException("목표로 연결되는 경로가 없습니다."); // 목표 도달 여부와 출발점 검증
            var path = new List<Vector2Int> { goal }; // 목표부터 경로 복원 준비
            while (path[^1] != from) path.Add(prev[path[^1]]); // 출발점까지 직전 칸 추적
            path.Reverse(); // 출발 순서로 경로 정렬
            return path; // 최단 경로 반환
        }
    }
}
