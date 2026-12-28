using System; // 예외와 재질 선택 함수 사용
using UnityEngine; // 유니티 모형과 재질 기능 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public static class TrainingModels // 훈련용 모형 생성과 배치
    {
        public const string Outpost = "F008_Outpost", Cannon = "F009_Cannon", Barracks = "F006_Barracks"; // 시설 모형 식별자
        public const string Rifleman = "U001_Rifleman", Invader = "Enemy_Invader"; // 아군과 적군 유닛 식별자
        public const string Headquarters = "HQ_Command", Rift = "Gate_Rift"; // 지휘소와 포탈 모형 식별자

        public static Transform Spawn(District city, Transform parent, string id, float width) // 전장 재질로 모형 생성
        {
            return Spawn(parent, id, width, city.Surface); // 전장 재질 선택 함수 전달
        }

        public static Transform Spawn(Transform parent, string id, float width, Func<string, Material> surface) // 지정한 폭과 재질로 모형 생성
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width)); // 유효하지 않은 너비 차단
            var source = Resources.Load<GameObject>("TrainingModels/" + id); // 식별자로 원본 모형 조회
            if (!source) throw new InvalidOperationException("훈련 모델을 찾지 못했습니다. " + id); // 누락된 모형 오류 보고
            var anchor = new GameObject(id).transform; // 모형 기준점 생성
            anchor.SetParent(parent, false); // 상위 그룹에 기준점 연결
            var content = UnityEngine.Object.Instantiate(source, anchor, false).transform; // 기준점 아래 원본 모형 복제
            foreach (var renderer in content.GetComponentsInChildren<MeshRenderer>(true)) // 하위 메시 렌더러 순회
            {
                var slots = renderer.sharedMaterials; // 기존 공유 재질 목록 조회
                for (int i = 0; i < slots.Length; i++) // 재질 슬롯별 처리
                {
                    if (!slots[i]) throw new InvalidOperationException(id + "의 모델 재질이 누락되었습니다."); // 누락된 재질 오류 보고
                    slots[i] = surface(ColorCode(slots[i].name)); // 색상 코드에 맞는 공통 재질 선택
                }
                renderer.sharedMaterials = slots; // 교체한 공유 재질 목록 적용
            }
            Bounds bounds = Measure(anchor); // 모형 경계 상자 측정
            float scale = width / Mathf.Max(bounds.size.x, bounds.size.z); // 바닥의 긴 변 기준 배율 계산
            content.localScale *= scale; // 원본 모형에 배율 적용
            content.localPosition = (content.localPosition - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)) * scale; // 바닥 중앙을 기준점에 정렬
            if (id == Outpost || id == Cannon) // 초소와 대포의 조준부 판별
            {
                var pivot = FindPart(content, id == Outpost ? "Gun" : "Pivot_Gun"); // 모형별 회전 중심 부품 조회
                Transform aim = new GameObject("Aim").transform; // 독립 조준 축 생성
                aim.SetParent(anchor, false); // 모형 기준점에 조준 축 연결
                aim.position = pivot.position; // 조준 축을 회전 중심에 배치
                if (id == Outpost) FindPart(content, "Supply").SetParent(aim, true); // 초소 보급품을 조준부에 연결
                pivot.SetParent(aim, true); // 현재 위치를 유지하며 회전부 연결
            }
            return anchor; // 조립한 모형의 기준점 반환
        }

        static Transform FindPart(Transform source, string name) // 이름으로 모형 부품 조회
        {
            foreach (var part in source.GetComponentsInChildren<Transform>(true)) // 비활성 부품까지 계층 순회
            {
                if (part.name == name) return part; // 이름이 일치하는 부품 반환
            }
            throw new InvalidOperationException(source.name + "에서 부품을 찾지 못했습니다. " + name); // 해당 부품 누락 오류 보고
        }

        static string ColorCode(string name) // 재질 이름에서 색상 코드 추출
        {
            int tail = name.LastIndexOf('_') + 1; // 마지막 밑줄 다음 위치 계산
            string code = name.Substring(tail).TrimStart('+'); // 색상 코드에서 발광 기호 제거
            if (code.Length != 6 || !ColorUtility.TryParseHtmlString("#" + code, out _)) throw new FormatException("모델 색상 코드가 올바르지 않습니다. " + name); // 여섯 자리 색상 코드 검증
            string role = tail > 0 ? name.Substring(0, tail - 1) : string.Empty; // 색상 앞의 재질 역할 추출
            role = role.Substring(Math.Max(role.LastIndexOf('-'),role.LastIndexOf('_')) + 1); // 구분자 뒤의 역할명 선택
            bool glow = name.Contains("+") || role is "Glow" or "Hot" or "Magma" or "Flare" or "Iris"; // 기호와 역할명으로 발광 여부 판별
            return glow ? "+" + code : code; // 발광 표시를 반영한 색상 코드 반환
        }

        public static Bounds Measure(Transform root) // 모형 전체의 경계 상자 측정
        {
            Bounds total = default; // 전체 경계 초기화
            bool first = true; // 첫 꼭짓점 여부 초기화
            Matrix4x4 inverse = root.worldToLocalMatrix; // 모형 기준의 좌표 변환 행렬 조회
            foreach (var part in root.GetComponentsInChildren<MeshFilter>(true)) // 하위 메시 필터 순회
            {
                Bounds b = part.sharedMesh.bounds; // 부품 메시의 경계 상자 조회
                Matrix4x4 matrix = inverse * part.transform.localToWorldMatrix; // 부품에서 모형 기준으로 변환 행렬 계산
                for (int i = 0; i < 8; i++) // 경계 상자의 꼭짓점 여덟 개 순회
                {
                    Vector3 p = new((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z); // 축별 최소값과 최댓값으로 꼭짓점 구성
                    p = matrix.MultiplyPoint3x4(p); // 꼭짓점을 모형 기준 좌표로 변환
                    if (first) total = new Bounds(p, Vector3.zero); // 첫 꼭짓점으로 전체 경계 설정
                    else total.Encapsulate(p); // 새 꼭짓점까지 경계 확장
                    first = false; // 첫 꼭짓점 처리 완료 표시
                }
            }
            if (first || total.size.x <= 0 || total.size.z <= 0) throw new InvalidOperationException(root.name + "에 유효한 메시가 없습니다."); // 메시 누락과 유효하지 않은 크기 검사
            return total; // 전체 경계 상자 반환
        }
    }
}
