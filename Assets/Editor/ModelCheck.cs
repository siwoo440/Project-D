using System; // 검사 예외 형식 사용
using ProjectD; // 훈련 모형 생성 기능 참조
using UnityEditor; // 유니티 편집기 검사 기능 사용
using UnityEngine; // 모형과 재질 정보 사용

public static class ModelCheck // 훈련 모형의 크기와 동작 검증
{
    static void Require(bool pass, string reason) // 검사 통과 여부 확인
    {
        if (!pass) throw new InvalidOperationException(reason); // 검사 실패 사유 전달
    }

    static Transform Part(Transform root, string name) // 이름으로 하위 부품 탐색
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true)) // 비활성 부품을 포함한 전체 계층 순회
        {
            if (child.name == name) return child; // 이름이 일치하는 부품 반환
        }
        throw new InvalidOperationException(root.name + "에 없는 파츠 " + name); // 누락된 부품 오류 보고
    }

    static void CheckAim(Transform model, bool cannon) // 초소와 대포의 조준 회전 검사
    {
        var aim = Part(model, "Aim"); // 조준 축 조회
        var tube = Part(model, cannon ? "04_Barrel" : "Gun"); // 포신 또는 기관총 조회
        var basePart = Part(model, cannon ? "01_Undercarriage" : "Sandbags"); // 포가 또는 모래주머니 조회
        var companion = Part(model, cannon ? "Pivot_Gun" : "Supply"); // 조준부와 함께 회전할 부품 조회
        Require(tube.IsChildOf(aim) && companion.IsChildOf(aim) && !basePart.IsChildOf(aim), model.name + "의 조준 계층 오류"); // 회전부와 고정부의 계층 확인
        var fixedRotation = basePart.rotation; // 기초 부품의 기존 회전값 저장
        var barrel = tube.GetComponent<MeshRenderer>(); // 포신 렌더러 조회
        Vector3 forward = barrel.bounds.center - aim.position; // 조준 축과 포신 중심의 위치 차이 계산
        Debug.Log($"MODEL_AIM {model.name} offset={forward:F4}"); // 모형별 포신 위치 차이 기록
        Require(forward.z > .01f, model.name + "의 포신이 +Z 정면을 향하지 않습니다."); // 포신의 양의 Z축 정렬 확인
        aim.forward = Vector3.right; // 조준부를 오른쪽으로 회전
        Vector3 right = barrel.bounds.center - aim.position; // 회전 후 포신 위치 차이 계산
        Require(Mathf.Abs(right.x - forward.z) < .002f && Quaternion.Angle(fixedRotation, basePart.rotation) < .1f, model.name + "의 조준 회전 오류"); // 포신 회전과 기초 부품 고정 여부 검증
    }

    [MenuItem("Project D/훈련 모델 검증")] // 훈련 모형 검증 메뉴 등록
    public static void Run() // 모형 검사 일괄 실행
    {
        var solid = Resources.Load<Material>("Solid"); // 기본 재질 불러오기
        var neon = Resources.Load<Material>("Neon"); // 발광 재질 불러오기
        foreach (var mat in new[] { solid, neon }) // 공통 재질 두 종류 순회
        {
            Require(mat && mat.shader && mat.shader.name != "Hidden/InternalErrorShader" && mat.HasProperty("_BaseColor"), "공통 셰이더와 기본색 속성을 확인하세요."); // 셰이더 유효성과 기본색 속성 검증
            Debug.Log($"MODEL_SHADER {mat.name} {mat.shader.name}"); // 재질별 셰이더 이름 기록
        }
        var test = EditorUtility.CreateGameObjectWithHideFlags("ModelCheck", HideFlags.HideAndDontSave); // 임시 검사 객체 생성
        try // 훈련 모형 검사 시도
        {
            string[] ids = { TrainingModels.Outpost, TrainingModels.Cannon, TrainingModels.Barracks, TrainingModels.Rifleman, TrainingModels.Invader, TrainingModels.Headquarters, TrainingModels.Rift }; // 검사할 모형 7종 지정
            foreach (string id in ids) // 모형 식별자 순회
            {
                var obj = TrainingModels.Spawn(test.transform, id, .87f, code => code[0] == '+' ? neon : solid); // 공통 재질을 적용한 검사 모형 생성
                var box = TrainingModels.Measure(obj); // 모형 경계 상자 측정
                Require(Mathf.Abs(Mathf.Max(box.size.x, box.size.z) - .87f) < .001f && box.size.y > 0, id + "의 배율 오류"); // 목표 너비와 유효 높이 검증
                Require(Mathf.Abs(box.min.y) < .001f && Mathf.Abs(box.center.x) < .001f && Mathf.Abs(box.center.z) < .001f, id + "의 접지점 오류"); // 바닥 접점과 가로 중심 검증
                bool glowing = false; // 발광 재질 감지 상태 초기화
                foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>(true)) // 하위 메시 렌더러 순회
                {
                    var materials = renderer.sharedMaterials; // 공유 재질 목록 조회
                    Require(materials.Length == renderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount, id + "의 서브메시와 재질 개수 불일치"); // 서브메시 수와 재질 수 대조
                    foreach (var mat in materials) // 렌더러별 재질 순회
                    {
                        Require(mat == solid || mat == neon, id + "의 공통 재질 연결 오류"); // 공통 재질 연결 확인
                        glowing |= mat == neon; // 발광 재질 사용 여부 누적
                    }
                }
                if (id == TrainingModels.Rift || id == TrainingModels.Invader) Require(glowing, id + "의 발광 재질 누락"); // 포탈과 침입자의 발광 여부 검증
                if (id == TrainingModels.Outpost || id == TrainingModels.Cannon) CheckAim(obj, id == TrainingModels.Cannon); // 초소와 대포의 조준 동작 검증
                if (id == TrainingModels.Barracks) Require(Part(obj, "Mat").GetComponent<Renderer>().bounds.center.z > .1f, "훈련소 입구 방향 오류"); // 훈련소 입구 방향 검증
                Debug.Log($"MODEL_OK {id} size={box.size:F4} glow={glowing}"); // 모형별 크기와 발광 결과 기록
            }
        }
        finally // 검사 후 임시 객체 정리
        {
            UnityEngine.Object.DestroyImmediate(test); // 검사용 모형과 하위 객체 즉시 삭제
        }
    }
}
