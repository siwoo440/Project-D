using System.Collections.Generic; // 전장 재질과 타일을 재사용한다.
using UnityEngine; // 입체 전장의 메시와 조명을 제어한다.
using UnityEngine.Rendering; // 도심 환경광을 조정한다.

namespace ProjectD // 전장 표현을 게임 판정과 분리한다.
{
    public sealed class District : MonoBehaviour // 임시 3D 모형으로 도심 교차로를 구성한다.
    {
        const string Steel = "445974", Dark = "152335", Cyan = "+36F7E7", Hot = "+FF583E", Amber = "+FFC561"; // 표면과 발광부를 구분한다.
        const float TiltFromVertical = 15f; // 수직으로 내려다보는 방향에서 벗어나는 각도를 지정한다.
        readonly Dictionary<string, Material> paints = new(); // 같은 색상의 재질을 공유한다.
        readonly Dictionary<Vector2Int, Renderer> tiles = new(); // 선택 중인 칸의 설치 가능 상태를 갱신한다.
        public Camera Eye { get; private set; } // 전장을 바라보는 카메라를 공개한다.
        public Transform Gate { get; private set; } // 포탈 회전 링을 보관한다.
        public Transform Grid { get; private set; } // 바닥 모형을 묶는다.
        public Transform Trace { get; private set; } // 사격 효과가 들어갈 곳을 지정한다.
        TrainingMap map; // 전장과 메뉴가 같은 경로를 사용한다.
        Vector3 frameOffset; // 이동 초점과 별도로 화면 구성에 맞는 중심 보정을 보관한다.

        public static Vector3 World(Vector2 p, float y = 0) => new(p.x, y, p.y); // 2차원 타일을 XZ 평면에 배치한다.
        public Transform Group(string id, Transform parent, Vector3 pos) // 독립적으로 움직일 하위 모형을 묶는다.
        {
            var t = new GameObject(id).transform; // 모형 루트를 만든다.
            t.SetParent(parent, false); // 부모를 기준으로 위치를 설정한다.
            t.localPosition = pos; // 원하는 타일에 배치한다.
            return t; // 회전과 이동이 가능한 참조를 반환한다.
        }
        public Material Surface(string code) => Paint(code); // 전투 표시에서도 기존 재질을 재사용한다.
        Material Paint(string code) // 실내등과 일반 표면을 구분한다.
        {
            if (paints.TryGetValue(code, out var mat)) return mat; // 생성한 재질을 다시 사용한다.
            bool glow = code[0] == '+'; // 발광 모형은 조명에 영향받지 않게 한다.
            mat = new Material(Resources.Load<Material>(glow ? "Neon" : "Solid")); // 빌드에 포함된 URP 재질을 복제한다.
            ColorUtility.TryParseHtmlString("#" + code.TrimStart('+'), out var color); // 팔레트를 변환한다.
            mat.SetColor("_BaseColor", color); // 기본색을 적용한다.
            paints.Add(code, mat); // 같은 모형끼리 재질을 공유한다.
            return mat; // 새 표면을 반환한다.
        }
        void OnDestroy() // 장면 재진입 시 임시 재질을 정리한다.
        {
            foreach (var mat in paints.Values) Destroy(mat); // 새로 만든 재질만 해제한다.
        }
        public Transform Part(Transform parent, string color, float x, float y, float z, float w, float h, float d, PrimitiveType shape = PrimitiveType.Cube) // 구획별 크기의 메시를 만든다.
        {
            var o = GameObject.CreatePrimitive(shape); // 메시가 갖춰진 도형을 만든다.
            Destroy(o.GetComponent<Collider>()); // 타일 판정에 불필요한 물리 충돌을 제거한다.
            o.GetComponent<Renderer>().sharedMaterial = Paint(color); // 공통 재질을 연결한다.
            var t = o.transform; // 지역 좌표를 적용한다.
            t.SetParent(parent, false); // 소속 모형 아래에 묶는다.
            t.localPosition = new Vector3(x, y, z); // 부품 위치를 지정한다.
            t.localScale = new Vector3(w, shape == PrimitiveType.Cylinder ? h / 2 : h, d); // 원통의 기본 높이 차이를 보정한다.
            return t; // 추가 회전을 허용한다.
        }
        public void ConfigureCamera(Camera eye, bool menu) // 메뉴와 전장에 같은 고정 탑다운 방향을 적용한다.
        {
            Eye = eye; // 이동과 타일 선택에 같은 카메라를 사용한다.
            Eye.orthographic = true; // 원근에 따른 타일 크기 변화를 없앤다.
            Eye.orthographicSize = menu ? 5.15f : 7.45f; // 메뉴는 지휘소를 확대하고 전장은 상하 패널 사이에 방호벽까지 담는다.
            Eye.transform.rotation = Quaternion.Euler(90f - TiltFromVertical, 0f, 0f); // 가로세로 축을 유지하고 화면 위쪽을 향해 조금 기울인다.
            frameOffset = menu ? Vector3.right * 3.5f : Vector3.forward * .24f; // 메뉴는 오른쪽에 지휘소를 놓고 전장은 패널 사이의 중앙에 맞춘다.
            Look(Vector3.zero); // 첫 화면부터 이동할 때와 같은 보정을 적용한다.
            Eye.clearFlags = CameraClearFlags.SolidColor; // 먼 도시가 끝나는 곳은 안개색으로 채운다.
            Eye.backgroundColor = new Color32(16, 32, 53, 255); // 밤하늘 바탕색을 지정한다.
        }
        public void Build(TrainingMap data, bool menu) // 공통 전장과 메인 메뉴 배경을 생성한다.
        {
            map = data; // 타일 경계와 이동 경로를 가져온다.
            ConfigureCamera(Camera.main, menu); // 각 장면의 기본 카메라에 탑다운 구도를 적용한다.
            RenderSettings.ambientMode = AmbientMode.Flat; // 어두운 면에도 간접광을 비춘다.
            RenderSettings.ambientLight = new Color(.48f, .57f, .72f); // 차가운 도시의 그늘을 표현한다.
            var sun = FindFirstObjectByType<Light>(); // 기본 방향 조명을 찾는다.
            sun.transform.rotation = Quaternion.Euler(48, -36, 0); // 시설 뒤에 입체적인 그림자를 만든다.
            sun.color = new Color(.89f, .94f, 1); // 달빛에 맞게 조명색을 지정한다.
            sun.intensity = 1.25f; // 지면의 밝기를 조정한다.
            Grid = Group("MapRoot", transform, Vector3.zero); // 전장 바닥과 배경을 정리한다.
            Trace = Group("EffectRoot", transform, Vector3.zero); // 일시적인 탄도 효과를 분리한다.
            Part(Grid, Dark, 0, -.62f, 0, 48, .65f, 40); // 도심 전체의 기초 지면을 만든다.
            Part(Grid, "0C1722", 0, -.21f, 0, map.halfWidth * 2 + 1.25f, .3f, map.halfDepth * 2 + 1.25f); // 타일 사이에 어두운 줄눈을 만든다.
            for (int x = -map.halfWidth; x <= map.halfWidth; x++) // 전장 너비만큼 채운다.
            {
                for (int z = -map.halfDepth; z <= map.halfDepth; z++) // 깊이 방향으로 1미터 칸을 만든다.
                {
                    var p = new Vector2Int(x, z); // 칸을 식별한다.
                    int i = map.path.IndexOf(p); // 적의 이동 경로인지 확인한다.
                    var slab = Part(Grid, i < 0 ? Paving(p) : "1C2A3B", x, -.055f, z, .979f, .11f, .979f); // 일반 칸과 도로의 색상을 구분한다.
                    if (i < 0) tiles.Add(p, slab.GetComponent<Renderer>()); // 일반 칸만 설치 후보로 기록한다.
                    else if (i > 0 && i < map.path.Count - 1) Arrow(p, map.path[i + 1] - p, i); // 출현 방향을 표시한다.
                }
            }
            City(); // 전장 바깥을 근미래 도심으로 채운다.
            Portal(); // 적의 진입 지점을 만든다.
            Headquarters(); // 아군의 방어 목표를 만든다.
        }
        public void Look(Vector3 focus) => Eye.transform.position = focus + frameOffset - Eye.transform.forward * 28; // 구도를 유지하며 카메라 초점만 이동한다.
        public bool TryTile(Vector2 pointer, out Vector2Int tile) // 포인터 아래의 지면을 찾아 가장 가까운 칸으로 변환한다.
        {
            Ray ray = Eye.ScreenPointToRay(pointer); // 현재 카메라 위치와 확대율로 광선을 만든다.
            if (!new Plane(Vector3.up, 0).Raycast(ray, out float depth)) // 지면과 만나는 지점이 있는지 확인한다.
            {
                tile = default; // 교차하지 않으면 사용할 좌표를 비운다.
                return false; // 지면 밖으로 향하는 입력을 무시한다.
            }
            Vector3 hit = ray.GetPoint(depth); // 바닥의 월드 좌표를 구한다.
            tile = new Vector2Int(Mathf.RoundToInt(hit.x), Mathf.RoundToInt(hit.z)); // 전장 경계 검사를 위해 외부 좌표도 그대로 돌려준다.
            return true; // 타일 좌표가 계산되었음을 알린다.
        }
        static string Paving(Vector2Int p) => (p.x + p.y) % 2 == 0 ? "455B70" : "40556B"; // 명도를 교차시켜 타일을 읽기 쉽게 한다.
        public void Highlight(bool show, Vector2Int hover, bool valid) // 배치할 때만 설치 가능 영역을 드러낸다.
        {
            foreach (var pair in tiles) pair.Value.sharedMaterial = Paint(show && pair.Key == hover ? valid ? "+50EFAB" : Hot : show ? "426F74" : Paving(pair.Key)); // 마우스 위치에 맞춰 칸을 강조한다.
        }
        void Arrow(Vector2Int p, Vector2Int dir, int i) // 도로에 진행 방향과 가장자리 라인을 표시한다.
        {
            var road = Group("Lane", Grid, World(p)); // 도로 중심을 기준으로 배치한다.
            road.forward = World(dir); // 다음 타일로 방향을 맞춘다.
            foreach (int k in new[] { -1, 1 }) // 도로 양쪽에 표시를 추가한다.
            {
                Part(road, "+B3764F", .449f * k, .01f, 0, .028f, .012f, .76f); // 경로에 주황색 가장자리를 긋는다.
                if (i % 2 == 1) Part(road, "+FFB865", .108f * k, .02f, 0, .065f, .022f, .335f).localRotation = Quaternion.Euler(0, -k * 45, 0); // 방향을 나타내는 갈매기 표시를 그린다.
            }
        }
        void City() // 빌딩과 경계등으로 전장을 둘러싼다.
        {
            var rng = new System.Random(73); // 전투 난수와 분리하여 같은 야경을 재현한다.
            var blocks = Group("Skyline", Grid, Vector3.zero); // 도심 장식을 묶는다.
            for (int i = -6; i <= 6; i++) // 좌우 구역의 건물을 배열한다.
            {
                for (int j = -5; j <= 5; j++) // 전장 앞뒤에 도심 구획을 배치한다.
                {
                    if (Mathf.Abs(i) < 4 && Mathf.Abs(j) < 3) continue; // 게임 영역을 비워 둔다.
                    float h = .6f + (float)rng.NextDouble() * (j < 0 || Mathf.Abs(i) == 4 ? 1.15f : 4.4f); // 앞쪽 건물이 전장을 가리지 않게 한다.
                    var b = Group("Block", blocks, new Vector3(i * 2.85f, -.29f, j * 2.33f)); // 건물 사이에 샛길을 둔다.
                    Part(b, rng.Next(2) == 1 ? "213348" : "2D4359", 0, h / 2, 0, 2.35f, h, 1.89f); // 건물 본체를 세운다.
                    Part(b, Dark, 0, h, 0, 2.43f, .14f, 1.98f); // 지붕 끝을 강조한다.
                    Part(b, Steel, -.33f, h + .18f, .16f, .93f, .32f, .65f); // 옥상 기계실을 만든다.
                    Part(b, "+FB6953", -.7f, h + .41f, .2f, .075f, .13f, .075f); // 건물마다 경고등을 설치한다.
                    for (float y = .43f; y < h - .2f; y += .54f) // 외벽의 층을 표현한다.
                    {
                        Part(b, rng.Next(6) == 0 ? "+FFBD75" : "+4C7990", 0, y, -.95f, 1.94f, .09f, .016f); // 창문 띠의 밝기를 달리한다.
                    }
                }
            }
            foreach (int k in new[] { -1, 1 }) // 작전 지역의 앞뒤를 표시한다.
            {
                for (int x = -8; x <= 8; x += 2) // 방호벽과 빛나는 표식을 번갈아 배치한다.
                {
                    Part(Grid, Steel, x, .04f, 4.74f * k, 1.88f, .28f, .23f); // 낮은 방벽을 세운다.
                    Part(Grid, x < 0 ? Amber : Cyan, x, .19f, 4.74f * k, .58f, .035f, .09f); // 양 진영의 색으로 경계를 구분한다.
                }
            }
        }
        void Portal() // 보랏빛 틈과 회전하는 붉은 고리를 만든다.
        {
            var origin = Group("Gate", Grid, World(map.path[0])); // 경로의 첫 칸에 배치한다.
            Part(origin, "502557", 0, .1f, 0, 1.54f, .17f, 1.54f, PrimitiveType.Cylinder); // 이계화된 바닥을 만든다.
            Gate = Group("Rift", origin, Vector3.up * 1.05f); // 회전하는 균열을 중앙에 띄운다.
            Gate.rotation = Eye.transform.rotation; // 카메라에서 고리가 보이게 한다.
            Part(Gate, "+8F2366", 0, 0, 0, 1.24f, 1.24f, .26f, PrimitiveType.Sphere); // 균열의 내부를 채운다.
            Part(Gate, "+250D32", 0, 0, -.11f, .78f, 1.11f, .23f, PrimitiveType.Sphere); // 어두운 핵을 넣는다.
            for (int i = 0; i < 24; i++) // 고리를 여러 조각으로 나눈다.
            {
                float a = i * Mathf.PI / 12; // 원 위의 위치를 구한다.
                Part(Gate, i % 4 == 0 ? "+FFF2CE" : Hot, .72f * Mathf.Cos(a), .72f * Mathf.Sin(a), 0, i % 4 == 0 ? .32f : .12f, .165f, .17f).localRotation = Quaternion.Euler(0, 0, i * 15); // 빛나는 파편을 둘러놓는다.
            }
        }
        void Headquarters() // 청록색 지휘소와 옥상 비콘을 만든다.
        {
            var baseCamp = Group("HQ", Grid, World(map.path[^1])); // 지휘소를 도로 마지막 칸에 세운다.
            Part(baseCamp, Dark, 0, .3f, 0, 1.02f, .6f, 1.02f); // 강화 기단을 만든다.
            Part(baseCamp, Cyan, 0, .65f, 0, .94f, .15f, .94f); // 청록색 식별등을 두른다.
            Part(baseCamp, "BDD6DF", 0, .87f, 0, 1, .29f, 1); // 밝은 상부 장갑을 덮는다.
            Part(baseCamp, Dark, 0, 1.07f, 0, .79f, .18f, .79f); // 표식 받침대를 배치한다.
            Part(baseCamp, Cyan, 0, 1.46f, 0, .39f, .39f, .39f).localRotation = Quaternion.Euler(45, 0, 45); // 떠 있는 마름모로 목표를 강조한다.
            foreach (int i in new[] { -1, 1 }) Part(baseCamp, "88A6B5", i * .43f, .6f, -.43f, .17f, 1.2f, .19f); // 양쪽 기둥을 세운다.
        }
    }
}
