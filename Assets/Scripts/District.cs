using System.Collections.Generic; // 재질과 타일 목록
using UnityEngine; // 전장 메시와 조명 제어
using UnityEngine.Rendering; // 도심 환경광 설정

namespace ProjectD // 전장 표현 영역
{
    public sealed class District : MonoBehaviour // 도심 교차로와 카메라
    {
        public const float Pitch = 60f; // 지면 기준 60도 시점
        Mesh ground; // 도로 통합 메시
        Material asphalt; // 노면 전용 재질
        Transform route; // 이동 노드 안내선
        readonly List<Mesh> blocks = new(); // 건물별 통합 메시
        readonly Dictionary<string, Material> paints = new(); // 색상별 공유 재질
        public Camera Eye { get; private set; } // 전장 카메라
        public Transform Gate { get; private set; } // 포탈 회전 고리
        public Transform Grid { get; private set; } // 바닥 모형 묶음
        public Transform Trace { get; private set; } // 사격 효과 기준점
        TrainingMap map; // 공통 훈련 지도
        Vector3 frameOffset; // 화면 중심 보정값

        public static Vector3 World(Vector2 p, float y = 0) => new(p.x, y, p.y); // 격자 좌표를 지면 좌표로 변환
        public Transform Group(string id, Transform parent, Vector3 pos) // 하위 모형 묶음 구성
        {
            var t = new GameObject(id).transform; // 모형 루트 생성
            t.SetParent(parent, false); // 부모 기준 좌표 적용
            t.localPosition = pos; // 타일 위치 지정
            return t; // 모형 기준점 반환
        }
        public Material Surface(string code) => Paint(code); // 전투 모형 재질 공유
        Material Paint(string code) // 표면과 발광 재질 선택
        {
            if (paints.TryGetValue(code, out var mat)) return mat; // 기존 재질 재사용
            bool glow = code[0] == '+'; // 발광 표시 확인
            mat = glow ? new Material(Resources.Load<Material>("Neon")) : new Material(Resources.Load<Shader>("CitySurface")); // 발광부와 셀 채색 분리
            ColorUtility.TryParseHtmlString("#" + code.TrimStart('+'), out var color); // 색상 코드 변환
            mat.SetColor("_BaseColor", color); // 기본색 적용
            paints.Add(code, mat); // 공유 재질 등록
            return mat; // 새 재질 반환
        }
        void OnDestroy() // 장면 전환용 자원 정리
        {
            if (ground) Destroy(ground); // 노면 메시 해제
            if (asphalt) Destroy(asphalt); // 노면 재질 해제
            foreach (var mesh in blocks) Destroy(mesh); // 도심 장식 메시 정리
            foreach (var mat in paints.Values) Destroy(mat); // 생성한 재질 해제
        }
        public Transform Part(Transform parent, string color, float x, float y, float z, float w, float h, float d, PrimitiveType shape = PrimitiveType.Cube) // 크기별 모형 부품 생성
        {
            var o = GameObject.CreatePrimitive(shape); // 기본 입체 도형 생성
            Destroy(o.GetComponent<Collider>()); // 불필요한 물리 충돌 제거
            o.GetComponent<Renderer>().sharedMaterial = Paint(color); // 공통 재질 연결
            var t = o.transform; // 좌표 변환 참조
            t.SetParent(parent, false); // 상위 모형 지정
            t.localPosition = new Vector3(x, y, z); // 부품 위치 지정
            t.localScale = new Vector3(w, shape == PrimitiveType.Cylinder ? h / 2 : h, d); // 원통 기본 높이 보정
            return t; // 회전용 부품 참조 반환
        }
        public void ConfigureCamera(Camera eye, bool menu) // 메뉴와 전장 공통 시점 설정
        {
            Eye = eye; // 카메라 참조 공유
            Eye.orthographic = true; // 직교 투영 적용
            Eye.orthographicSize = menu ? 3.78f : Mathf.Max(6.12f, 10.6f / Eye.aspect); // 양쪽 목표를 담는 시야 크기
            Eye.transform.rotation = Quaternion.Euler(Pitch, 0, 0); // 도로와 화면 축 정렬
            frameOffset = menu ? World((map ?? TrainingMap.Read()).path[^1]) + new Vector3(-2.45f, .65f, 0) : Vector3.forward * .14f; // 메뉴 오른쪽 지휘소 배치
            Look(Vector3.zero); // 초기 시점 설정
            Eye.clearFlags = CameraClearFlags.SolidColor; // 도시 외곽 단색 배경
            Eye.backgroundColor = new Color32(16, 32, 53, 255); // 밤하늘 배경색
        }
        public void Build(TrainingMap data, bool menu) // 전장과 메뉴 배경 생성
        {
            map = data; // 지도 데이터 참조
            ConfigureCamera(Camera.main, menu); // 장면 카메라 구도 적용
            RenderSettings.ambientMode = AmbientMode.Flat; // 균일한 환경광 적용
            RenderSettings.ambientLight = new Color(.48f, .57f, .72f); // 도심의 푸른 간접광
            var sun = FindFirstObjectByType<Light>(); // 주광 선택
            sun.transform.rotation = Quaternion.Euler(46, -42, 0); // 왼쪽 위에서 비추는 햇빛
            sun.shadows = LightShadows.Hard; // 선명한 셀 그림자
            sun.shadowStrength = .86f; // 건물 아래의 밝기 확보
            Grid = Group("MapRoot", transform, Vector3.zero); // 지도 원점
            Trace = Group("EffectRoot", transform, Vector3.zero); // 전투 효과
            var streets = Group("RoadTiles", Grid, Vector3.zero); // 타일 묶음
            ground = StreetTiles.Board(map); // 1×1 타일 조립
            asphalt = StreetTiles.RoadMaterial(); // 횡단보도와 차선 도안
            streets.gameObject.AddComponent<MeshFilter>().sharedMesh = ground; // 통합 메시 지정
            var renderer = streets.gameObject.AddComponent<MeshRenderer>(); // 도로 그리기
            renderer.shadowCastingMode = ShadowCastingMode.Off; // 노면에는 그림자 수신만 적용
            renderer.sharedMaterial = asphalt; // 도로 표면 연결
            City(); // 도심 건물과 소품
            Portal(); // 우측 침공 지점
            Headquarters(); // 좌측 방어 목표
            route = Group("Route", Grid, Vector3.zero); // 시설 배치용 노선
            for (int i = 1; i < map.path.Count - 1; i++) // 목표와 포탈 제외
            {
                var node = Group("Node " + i, route, World(map.path[i])); // 이동 지점
                node.forward = World(map.path[i + 1] - map.path[i]); // 다음 노드 방향
                foreach (int k in new[] { -1, 1 }) Part(node, "+FFB45F", .08f*k, .024f, 0, .052f, .02f, .23f).localRotation = Quaternion.Euler(0, -k*45, 0); // 노드 화살표
            }
            route.gameObject.SetActive(false); // 평시 안내선 숨김
        }
        public Vector3 ClampFocus(Vector3 focus) // 줌에 맞춰 화면 밖 여백 제한
        {
            float dx = Mathf.Max(0, map.halfWidth + .48f - Eye.orthographicSize * Eye.aspect); // 좌우 이동 한계
            float dz = Mathf.Max(0, map.halfDepth + .48f - Eye.orthographicSize / Mathf.Sin(Pitch * Mathf.Deg2Rad)); // 상하 이동 한계
            return new Vector3(Mathf.Clamp(focus.x, -dx, dx), 0, Mathf.Clamp(focus.z + frameOffset.z, -dz, dz) - frameOffset.z); // 보정된 화면 중심
        }
        public void Look(Vector3 focus) => Eye.transform.position = focus + frameOffset - Eye.transform.forward * 28; // 고정 구도의 카메라 이동
        public bool TryTile(Vector2 pointer, out Vector2Int tile) // 포인터 위치를 격자 좌표로 변환
        {
            Ray ray = Eye.ScreenPointToRay(pointer); // 카메라 기준 광선 생성
            if (!new Plane(Vector3.up, 0).Raycast(ray, out float depth)) // 지면 교차 여부 확인
            {
                tile = default; // 무효 타일 좌표 초기화
                return false; // 지면 밖 입력 무시
            }
            Vector3 hit = ray.GetPoint(depth); // 지면의 월드 좌표
            tile = new Vector2Int(Mathf.RoundToInt(hit.x), Mathf.RoundToInt(hit.z)); // 가장 가까운 타일 좌표
            return true; // 좌표 변환 성공 반환
        }
        public void Highlight(bool show, Vector2Int hover, bool valid) // 설치 중 이동 경로 표시
        {
            if (route.gameObject.activeSelf != show) route.gameObject.SetActive(show); // 배치 상태 전환
        }
        void City() // 크기가 같은 도심 모형 재사용
        {
            var templates = new Dictionary<(string, Vector3Int), Transform>(); // 종류별 모형 원본
            foreach (var prop in map.props) // 등록된 점유 정보 순회
            {
                var key = (prop.kind, prop.Size); // 가로·깊이·높이 조합
                if (templates.TryGetValue(key, out var source)) // 같은 규격의 모형 복제
                {
                    var clone = Instantiate(source, Grid, false); // 메시와 재질 공유
                    clone.localPosition = prop.Center; // 대상 구역의 중심
                    continue; // 중복 모델링 생략
                }
                var item = CityProps.Build(this, Grid, prop.kind, prop.Center, prop.Size); // 실측 구역에 모형 생성
                Merge(item); // 같은 재질의 세부 파츠 통합
                templates.Add(key, item); // 복제 원본 등록
            }
        }
        void Merge(Transform item) // 고정 건물의 그리기 호출 절약
        {
            var materials = new Dictionary<Material, List<CombineInstance>>(); // 재질별 정점 묶음
            foreach (var part in item.GetComponentsInChildren<MeshFilter>()) // 각 부속 모형 순회
            {
                var mat = part.GetComponent<MeshRenderer>().sharedMaterial; // 기존 표면 보존
                if (!materials.TryGetValue(mat, out var group)) materials.Add(mat, group = new List<CombineInstance>()); // 색상별 목록
                group.Add(new CombineInstance { mesh = part.sharedMesh, transform = item.worldToLocalMatrix * part.transform.localToWorldMatrix }); // 건물 기준 좌표 변환
            }
            for (int i = item.childCount - 1; i >= 0; i--) // 임시 부품 분리
            {
                var child = item.GetChild(i); // 기존 모형 참조
                child.SetParent(null, false); // 복제할 계층에서 제외
                child.gameObject.SetActive(false); // 한 프레임 중복 방지
                Destroy(child.gameObject); // 임시 모형 해제
            }
            foreach (var pair in materials) // 재질별 최종 메시 생성
            {
                var part = Group("Surface", item, Vector3.zero); // 해당 건물 하위 배치
                var mesh = new Mesh { name = item.name, indexFormat = IndexFormat.UInt32 }; // 다수의 정점 지원
                mesh.CombineMeshes(pair.Value.ToArray()); // 조각을 하나로 결합
                blocks.Add(mesh); // 해제할 자원 기록
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; // 공유할 기하 정보
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = pair.Key; // 기존 셀 도색
            }
        }
        void Portal() // 포탈 바위와 회전 효과 분리
        {
            var origin = Group("Gate", Grid, World(map.path[0])); // 침공 경로 입구
            var rift = TrainingModels.Spawn(this, origin, TrainingModels.Rift, 2.1f); // 블렌더 균열 모델
            rift.localRotation = Quaternion.Euler(0,-90,0); // 도로 방향
            Gate = Group("Flecks", origin, Vector3.up * .64f); // 회전하는 빛 조각
            Gate.rotation = Eye.transform.rotation; // 화면을 향하는 입자
            for (int i = 0; i < 9; i++) // 외곽 마력 불씨
            {
                float a = 2 * Mathf.PI * i / 9; // 입자 방향
                Part(Gate, i % 3 == 0 ? "+FFD5AB" : "+FF4486", .95f*Mathf.Cos(a), .86f*Mathf.Sin(a), 0, .04f, .075f, .04f); // 균열 둘레의 분홍색 잔광
            }
        }
        void Headquarters() // 방어 목표 강조
        {
            var hq = Group("HQ", Grid, World(map.path[^1])); // 마지막 이동 노드
            Part(hq, "34354B", 0,.015f,0,2.46f,.03f,2.46f); // 방어구역 바닥
            for (int i = 0; i < 4; i++) // 네 방향 안전선
            {
                var edge = Group("Boundary", hq, Vector3.zero); // 가장자리 한 면
                edge.localRotation = Quaternion.Euler(0, i * 90, 0); // 직각 회전
                Part(edge,"+FFBC54",0,.043f,1.19f,2.36f,.012f,.035f); // 주황색 외곽선
                for (int j = -4; j <= 4; j++) Part(edge,"+E59832",j*.245f,.04f,1.07f,.115f,.01f,.18f).localRotation = Quaternion.Euler(0,35,0); // 사선 경계 표시
            }
            TrainingModels.Spawn(this, hq, TrainingModels.Headquarters, 1.94f).localPosition = Vector3.up * .038f; // 지휘소 모형 배치
        }
    }
}
