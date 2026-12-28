using System; // 지도 오류와 검사 실패 구분
using System.Collections.Generic; // 점유 칸과 무늬 좌표 목록
using System.IO; // 기존 파일 경로 검사
using ProjectD; // 전투 도로 규격 참조
using UnityEditor; // 편집용 도로 에셋 관리
using UnityEngine; // 격자와 메시 검사
using Object = UnityEngine.Object; // 임시 객체 해제
using Tile = ProjectD.StreetPlan.Tile; // 노면 종류 참조

public static class StreetCheck // 도로와 이동망 통합 검사
{
    const string Folder = "Assets/Art/StreetTiles"; // 타일 저장 위치
    const string Road = Folder + "/Street.mat"; // 공용 재질 경로

    [MenuItem("Project D/도로 타일 생성 및 지도 검증")] // 에디터 검사 메뉴
    public static void Run() // 훈련 지도와 도로 에셋 검사
    {
        var map = TrainingMap.Read(); // 훈련 지도 로드
        CheckMap(map); // 점유와 설치 규칙 검사
        for (int x = -3; x <= 3; x++) // 교차로 가로 7칸
        {
            for (int z = -3; z <= 3; z++) // 교차로 세로 7칸
            {
                var tile = StreetPlan.Ground(new Vector2Int(x, z), out int turn); // 도안과 회전 확인
                bool cross = (Mathf.Abs(x) == 3) != (Mathf.Abs(z) == 3); // 바깥 네 변의 각 다섯 칸
                Require((tile == Tile.Crossing) == cross, $"횡단보도 위치 오류 {x},{z}"); // 교차로 내부와 모서리 제외
                if (cross) Require(turn == (Mathf.Abs(x) == 3 ? 0 : 1), "횡단보도 방향 오류"); // 노면 표시 방향 대조
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) <= 2) Require(tile == Tile.Junction, "교차로 내부 무늬 오류"); // 중앙 5×5칸 비움
            }
        }
        CheckBranches(); // 분기와 최단 경로 검사
        CheckInvalid(); // 잘못된 입력 검증
        var kinds = (Tile[])Enum.GetValues(typeof(Tile)); // 전체 타일 목록
        Require(kinds.Length == 10, "훈련 도로 타일 10종 누락"); // 타일 열 종류 확인
        CheckBoard(map, kinds); // 전체 도로 크기와 무늬 대조
        EnsureFolder("Assets", "Art"); // 아트 폴더 준비
        EnsureFolder("Assets/Art", "StreetTiles"); // 도로 폴더 준비
        int created = 0; // 신규 파일 수
        var shared = EnsureAsset(Road, StreetTiles.RoadMaterial, ref created); // 공용 재질 확보
        Require(shared.shader == Resources.Load<Shader>("CitySurface") && shared.HasProperty("_Mode") && Mathf.Approximately(shared.GetFloat("_Mode"), 1), "공용 재질의 도로 셰이더 또는 노면 모드 불일치"); // 노면 셰이더와 도안 모드 확인
        foreach (Tile kind in kinds) // 종류별 독립 파일 검증
        {
            string path = $"{Folder}/{kind}"; // 타일별 경로
            var mesh = EnsureAsset(path + ".asset", () => StreetTiles.Single(kind), ref created); // 한 칸 메시 확보
            CheckSingle(mesh, kind); // 타일 실제 규격 대조
            EnsurePrefab(path + ".prefab", kind, mesh, shared, ref created); // 프리팹 생성과 재검증
        }
        Debug.Log($"STREET_CHECK_PASS kinds={kinds.Length} created={created} nodes={map.path.Count} props={map.props.Length}"); // 검사 수치 기록
    }

    static void CheckMap(TrainingMap map) // 전투 경로와 건물 점유 확인
    {
        var path = map.path; // 실제 이동 경로
        Require(path.Count >= 2 && path[0] == map.route[0] && path[^1] == map.route[^1], "포탈 또는 지휘소 노드 불일치"); // 포탈과 지휘소 좌표 대조
        var battle = new Defense(map); // 설치 규칙 검사 대상
        for (int i = 0; i < path.Count; i++) // 경로 순회
        {
            Vector2Int p = path[i]; // 현재 타일 좌표
            Require(map.Inside(p) && map.plan.OnLane(p) && map.At(i) == (Vector2)p, $"잘못된 이동 노드 {p}"); // 이동 좌표 정합성 확인
            Require(battle.Place(0, p, Vector2Int.up) == null, $"주 경로에 설치 허용 {p}"); // 주 경로 설치 차단 검사
            if (i == 0) continue; // 첫 칸의 이전 노드 검사 생략
            Require((p-path[i-1]).sqrMagnitude == 1 && map.plan.Linked(path[i-1], p), $"끊어지거나 한 칸을 넘는 연결 {p}"); // 지정 방향 한 칸 이동 확인
        }
        Require(map.branches != null && map.branches.Length > 0, "훈련 지도 분기 누락"); // 분기 데이터 확인
        foreach (var branch in map.branches) // 우회로별 점검
        {
            foreach (var p in branch.nodes) Require(map.plan.OnLane(p) && battle.Place(1, p, Vector2Int.up) == null, $"지선에 설치 허용 {p}"); // 분기점의 대포 설치 차단 검사
        }
        var shop = Array.Find(map.props, p => p.kind == "Shop" && p.width == 4 && p.depth == 5 && p.height == 3); // 기준 상점 검색
        Require(shop != null && shop.Size == new Vector3Int(4, 3, 5) && shop.Center == new Vector3(shop.x+1.5f, 0, shop.z+2), "상점의 폭·깊이·높이 또는 중심 불일치"); // 상점 중심과 높이축 대조
        var occupied = new HashSet<Vector2Int>(); // 중복 점유 확인용 집합
        int shopCells = 0; // 상점 바닥 면적
        foreach (var prop in map.props) // 건물과 소품 순회
        {
            for (int x = prop.x; x < prop.x + prop.width; x++) // 가로 점유 범위
            {
                for (int z = prop.z; z < prop.z + prop.depth; z++) // 세로 점유 범위
                {
                    var p = new Vector2Int(x, z); // 대상 칸 좌표
                    Require(occupied.Add(p) && map.plan.At(p) == prop && !map.plan.OnLane(p), $"점유 누락 또는 중복 {prop.kind} {p}"); // 중복과 도로 침범 및 객체 일치 확인
                    if (prop == shop) shopCells++; // 상점 점유 칸 집계
                    for (int kind = 0; kind < map.sites.Length; kind++) // 편성 시설별 설치 시도
                    {
                        Require(battle.Denied(kind, p, Vector2Int.up) != null && battle.Place(kind, p, Vector2Int.up) == null, $"점유 칸 설치 허용 {prop.kind} {p}"); // 미리보기와 실제 설치 거부 확인
                    }
                }
            }
        }
        Require(shopCells == 20 && battle.Energy == map.energy && battle.allies.Count == 0, "상점 20칸 차단 또는 거부된 설치의 비용 보존 실패"); // 상점 20칸 차단과 자원 보존 확인
        Debug.Log($"STREET_MAP_OK shop={shopCells} occupied={occupied.Count} edges={path.Count-1}"); // 점유 면적과 이동 거리 기록
    }

    static TrainingMap Sample() => new TrainingMap // 우회로 검사 지도
    {
        halfWidth = 4, halfDepth = 4, // 임시 격자 범위
        route = new Vector2Int[] { new(-4,0), new(-2,0), new(-2,2), new(2,2), new(2,0), new(4,0) } // 북쪽 경유 경로
    };

    static void CheckBranches() // 분기와 합류 및 지름길 검사
    {
        var map = Sample(); // 분기 없는 초기 지도
        var original = new StreetPlan(map); // 주 경로 연결
        Require(map.path.Count == 13 && !original.OnLane(Vector2Int.zero), "기본 우회로 거리 오류"); // 우회 거리 확인
        var fork = new Vector2Int(-2, 0); // 분기 위치
        var join = new Vector2Int(2, 0); // 합류 위치
        map.branches = new[] { new TrainingMap.Branch { nodes = new[] { fork, join } } }; // 직선 지름길 추가
        var plan = new StreetPlan(map); // 분기 이동망 재구성
        Require(plan.Linked(fork, fork+Vector2Int.up) && plan.Linked(fork, fork+Vector2Int.right), "분기점의 출구 누락"); // 분기 출구 두 곳 확인
        Require(plan.Linked(join+Vector2Int.up, join) && plan.Linked(join+Vector2Int.left, join), "주 경로와 지선 합류 실패"); // 합류 방향 두 곳 확인
        Require(map.path.Count == 9 && map.path[4] == Vector2Int.zero && plan.Shortest(fork, join).Count == 5, "분기 후 최단 경로 선택 실패"); // 구간과 전체 최단 거리 대조
        Require(!plan.Linked(join, join+Vector2Int.left), "허가되지 않은 역주행 연결"); // 역방향 연결 차단 검사
        Reject(() => plan.Shortest(join, fork), "진행 반대 방향의 경로 탐색 허용"); // 역주행 경로 거부 확인
    }

    static void CheckInvalid() // 오류 입력 검증
    {
        var map = Sample(); // 독립 검사 지도
        map.branches = new[] { new TrainingMap.Branch { nodes = new Vector2Int[] { new(-2,0), new(0,0) } } }; // 합류점이 없는 지선
        Reject(() => new StreetPlan(map), "고립 지선 허용"); // 고립 지선 거부 확인
        map.branches = null; // 검사 지선 제거
        map.route = new Vector2Int[] { new(0,0), new(1,1) }; // 대각선 이동 예시
        Reject(() => new StreetPlan(map), "대각선 도로 허용"); // 직교 이동 검사
        map.route = new Vector2Int[] { new(0,0), new(3,0), new(1,0) }; // 구간 되짚기 예시
        Reject(() => new StreetPlan(map), "중복 경로 허용"); // 중복 노드 차단 검사
        map.route = new Vector2Int[] { new(0,0), new(5,0) }; // 격자 밖 노드 예시
        Reject(() => new StreetPlan(map), "지도 밖 노드 허용"); // 경계 이탈 차단 검사
        map = Sample(); // 소품 검사 지도 초기화
        var bench = new StreetPlan.Prop { kind = "Bench", x = 0, z = -2, width = 2, depth = 1, height = 1 }; // 두 칸 폭 벤치
        var tree = new StreetPlan.Prop { kind = "Tree", x = 1, z = -2, width = 1, depth = 1, height = 2 }; // 벤치 두 번째 칸의 가로수
        map.props = new[] { bench, tree }; // 두 소품의 점유 중복 설정
        Reject(() => new StreetPlan(map), "벤치와 가로수 겹침 허용"); // 부분 충돌 차단 검사
        tree.z = 2; // 가로수 도로 침범
        Reject(() => new StreetPlan(map), "도로 위 소품 허용"); // 도로 점유 충돌 검사
        tree.z = -5; // 가로수 경계 이탈
        Reject(() => new StreetPlan(map), "경계 밖 소품 허용"); // 소품 배치 범위 검사
        tree.z = -3; // 정상 위치 복원
        tree.height = 0; // 높이 누락 예시
        Reject(() => new StreetPlan(map), "잘못된 오브젝트 높이 허용"); // 높이 유효성 검사
        tree.height = 2; // 정상 높이 복원
        tree.kind = " "; // 빈 식별자 예시
        Reject(() => new StreetPlan(map), "빈 소품 종류 허용"); // 필수 식별자 검사
    }

    static void CheckBoard(TrainingMap map, Tile[] kinds) // 전장 도로 묶음 검사
    {
        var mesh = StreetTiles.Board(map); // 전체 노면 메시
        try // 검사 후 메시 정리 보장
        {
            int width = 2*map.halfWidth+1, depth = 2*map.halfDepth+1; // 전장 전체 가로와 세로
            Require(mesh.bounds.size == new Vector3(width, 0, depth) && mesh.vertexCount == width*depth*4, "전장 타일 크기 또는 정점 수 불일치"); // 실제 크기와 정점 수 대조
            var uv = new List<Vector3>(); // 무늬 좌표 목록
            mesh.GetUVs(0, uv); // 첫 좌표 채널 조회
            var seen = new HashSet<Tile>(); // 사용한 노면 종류
            var vertices = mesh.vertices; // 정점 배열 재사용
            for (int i = 0; i < width*depth; i++) // 전체 타일 순회
            {
                var p = new Vector2Int(i%width-map.halfWidth, i/width-map.halfDepth); // 격자 좌표 환산
                Tile kind = StreetPlan.Ground(p, out int turn); // 도안과 회전 확인
                seen.Add(kind); // 타일 종류 수집
                int j = i*4; // 첫 모서리 인덱스
                Require(vertices[j+1]-vertices[j] == Vector3.forward && vertices[j+3]-vertices[j] == Vector3.right, $"타일 단위 오차 {p}"); // 가로와 세로 단위 길이 대조
                Require(uv[j].z == (int)kind && turn >= 0 && turn < 4 && uv[j+turn] == new Vector3(0,0,(int)kind), $"노면 도안 또는 회전 불일치 {p}"); // 무늬 기준점과 회전 대조
            }
            Require(seen.SetEquals(kinds), "훈련 전장에 사용되지 않은 타일 종류"); // 모든 노면의 출현 확인
        }
        finally // 임시 바닥 정리
        {
            Object.DestroyImmediate(mesh); // 검사용 메시 해제
        }
    }

    static void CheckSingle(Mesh mesh, Tile kind) // 독립 타일 규격 확인
    {
        Require(mesh && mesh.bounds.center == Vector3.zero && mesh.bounds.size == new Vector3(1,0,1), $"중심 또는 한 칸 크기 불일치 {kind}"); // 원점과 단위 면적 검사
        var uv = new List<Vector3>(); // 타일 도안 목록
        mesh.GetUVs(0, uv); // 무늬 채널 조회
        Require(mesh.vertexCount == 4 && mesh.triangles.Length == 6 && uv.Count == 4 && uv.TrueForAll(p => p.z == (int)kind), $"도로 메시 또는 도안 번호 오류 {kind}"); // 정점과 삼각형 및 도안 번호 대조
        Require(mesh.normals.Length == 4 && Array.TrueForAll(mesh.normals, n => n == Vector3.up), $"뒤집힌 도로 윗면 {kind}"); // 윗면 법선 확인
    }

    static void EnsureFolder(string root, string child) // 에셋 하위 폴더 준비
    {
        string path = root + "/" + child; // 대상 폴더 경로
        if (AssetDatabase.IsValidFolder(path)) return; // 기존 폴더 유지
        Require(!Occupied(path), $"폴더 경로 충돌 {path}"); // 이름 충돌 확인
        AssetDatabase.CreateFolder(root, child); // 새 폴더 등록
        Require(AssetDatabase.IsValidFolder(path), $"폴더 생성 실패 {path}"); // 생성 경로 재확인
    }

    static bool Occupied(string path) => File.Exists(path) || Directory.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path); // 기존 파일과 에셋 보호

    static T EnsureAsset<T>(string path, Func<T> make, ref int created) where T : Object // 재질과 메시 확보
    {
        if (!Occupied(path)) // 미등록 경로 확인
        {
            var obj = make(); // 공통 생성기 호출
            AssetDatabase.CreateAsset(obj, path); // 신규 에셋 등록
            AssetDatabase.SaveAssetIfDirty(obj); // 신규 에셋만 저장
            created++; // 신규 파일 집계
        }
        var result = AssetDatabase.LoadAssetAtPath<T>(path); // 기존 파일과 새 에셋 재조회
        Require(result && AssetDatabase.GetAssetPath(result) == path, $"에셋 조회 또는 종류 오류 {path}"); // 형식과 경로 대조
        return result; // 검증된 참조 반환
    }

    static void EnsurePrefab(string path, Tile kind, Mesh mesh, Material material, ref int created) // 독립 프리팹 생성과 검사
    {
        if (!Occupied(path)) // 기존 프리팹 보존
        {
            var tile = new GameObject(kind.ToString(), typeof(MeshFilter), typeof(MeshRenderer)); // 임시 타일 구성
            try // 실패 시 임시 객체 정리 보장
            {
                tile.GetComponent<MeshFilter>().sharedMesh = mesh; // 타일 전용 메시 연결
                tile.GetComponent<MeshRenderer>().sharedMaterial = material; // 공용 재질 연결
                PrefabUtility.SaveAsPrefabAsset(tile, path, out bool saved); // 독립 프리팹 저장
                Require(saved, $"프리팹 저장 실패 {kind}"); // 저장 성공 확인
                created++; // 신규 프리팹 집계
            }
            finally // 임시 타일 정리
            {
                Object.DestroyImmediate(tile); // 장면 객체만 제거
            }
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path); // 저장 프리팹 재조회
        Require(prefab && PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Regular, $"독립 프리팹 누락 {kind}"); // 독립 프리팹 유형 확인
        Require(prefab.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh == mesh, $"프리팹 메시 참조 오류 {kind}"); // 연결된 메시 확인
        Require(prefab.TryGetComponent<MeshRenderer>(out var renderer) && renderer.sharedMaterial == material, $"공용 재질 참조 오류 {kind}"); // 재질 공유 확인
        Require(prefab.transform.localPosition == Vector3.zero && prefab.transform.localScale == Vector3.one && prefab.transform.localRotation == Quaternion.identity, $"프리팹 변환 불일치 {kind}"); // 변환과 축척 검사
    }

    static void Reject(Action test, string reason) // 예상 오류 판정
    {
        try // 잘못된 입력 전달
        {
            test(); // 검사 대상 실행
        }
        catch (FormatException) // 지도 형식 오류 구분
        {
            return; // 잘못된 지도 거부 확인
        }
        throw new InvalidOperationException(reason); // 비정상 입력 허용 보고
    }

    static void Require(bool valid, string reason) // 검사 결과 판정
    {
        if (!valid) throw new InvalidOperationException(reason); // 실패 사유 전달
    }
}
