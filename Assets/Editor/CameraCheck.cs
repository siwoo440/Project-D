using System; // 실패 예외
using ProjectD; // 훈련 데이터
using UnityEditor; // 임시 객체
using UnityEngine; // 시점과 좌표

public static class CameraCheck // 카메라 검사
{
    static void Require(bool pass, string reason) // 실패 즉시 중단
    {
        if (!pass) throw new InvalidOperationException(reason); // 오류 사유
    }

    static void CheckDirection(Camera eye) // 공통 시선
    {
        Require(eye.orthographic, "직교 투영이 필요합니다."); // 직교 카메라
        var forward = eye.transform.forward; // 카메라 방향
        Require(Mathf.Abs(Vector3.Angle(forward, Vector3.down) - 30f) < .01f, "지면 기준 60도 기울기를 확인하세요."); // 수직선과 각도 차이
        Require(forward.z > 0 && Vector3.Distance(eye.transform.right, Vector3.right) < .0001f, "화면 축이 전장 축과 어긋납니다."); // 수평축 정렬
    }

    static void CheckTile(District city, Vector2Int tile) // 타일 선택 복원
    {
        Vector3 point = city.Eye.WorldToScreenPoint(District.World(tile)); // 화면 좌표 변환
        Require(point.z > 0 && city.TryTile(point, out var picked) && picked == tile, $"타일 선택 불일치 {tile}"); // 선택한 칸 대조
    }

    [MenuItem("Project D/탑다운 카메라 검증")] // 편집기 메뉴
    public static void Run() // 시점 검증
    {
        var map = TrainingMap.Read(); // 맵 설정
        var frame = new RenderTexture(1600, 900, 0) { hideFlags = HideFlags.HideAndDontSave }; // 기준 해상도
        var test = EditorUtility.CreateGameObjectWithHideFlags("CameraCheck", HideFlags.HideAndDontSave, typeof(Camera), typeof(District)); // 임시 카메라 생성
        try // 검사 후 정리
        {
            var eye = test.GetComponent<Camera>(); // 카메라 참조
            eye.enabled = false; // 자동 렌더링 제외
            eye.targetTexture = frame; // 출력 대상 지정
            eye.aspect = 16f / 9f; // 화면 비율 고정
            var city = test.GetComponent<District>(); // 구도 전용 객체
            city.ConfigureCamera(eye, false); // 전장 구도 적용
            CheckDirection(eye); // 초기 방향 확인
            Require(eye.orthographicSize >= map.zoomMin && eye.orthographicSize <= map.zoomMax, "초기 줌이 훈련 범위를 벗어납니다."); // 확대 범위 확인
            var upper = eye.WorldToScreenPoint(new Vector3(-6.25f, 1.65f, 2.5f)); // 상단 건물과 HUD 여백
            var lower = eye.WorldToScreenPoint(new Vector3(10.1f, 0, -2.5f)); // 포탈 측면과 하단 여백
            Require(upper.x > 0 && lower.x < 1600 && 900 - upper.y > 145 && 900 - lower.y < 730, "목표가 조작 패널과 겹칩니다."); // 주요 전투 영역 노출
            var home = eye.WorldToViewportPoint(District.World(map.path[^1])); // 지휘소 위치
            var gate = eye.WorldToViewportPoint(District.World(map.path[0])); // 진입로 위치
            Require(home.x > .21f && home.x < .33f && gate.x > .85f && gate.x < .98f, "양측 거점 위치 오류"); // 왼쪽 지휘소와 오른쪽 포탈
            for (int x = -map.halfWidth; x <= map.halfWidth; x++) // 모든 열 순회
            {
                for (int z = -map.halfDepth; z <= map.halfDepth; z++) // 모든 행 순회
                {
                    CheckTile(city, new Vector2Int(x, z)); // 개별 타일 선택
                }
            }
            Debug.Log($"CAMERA_OK 전장 {(map.halfWidth * 2 + 1) * (map.halfDepth * 2 + 1)}칸 선택, 전장 상단 {900 - upper.y:F1}, 하단 {900 - lower.y:F1}"); // 전장 여백 기록
            foreach (float zoom in new[] { map.zoomMin, map.zoomMax }) // 확대와 축소
            {
                eye.orthographicSize = zoom; // 최소·최대 배율
                city.Look(Vector3.zero); // 초점 초기화
                var origin = eye.WorldToScreenPoint(Vector3.zero); // 이동 전 원점
                foreach (int sign in new[] { -1, 1 }) // 양방향 이동
                {
                    city.Look(Vector3.right * sign); // 한 칸 수평 이동
                    var after = eye.WorldToScreenPoint(Vector3.zero); // 이동 후 원점
                    Require((origin.x - after.x) * sign > 0 && Mathf.Abs(origin.y - after.y) < .01f, "좌우 이동 중 화면이 대각선으로 움직입니다."); // 수평 이동 오차
                    var corner = new Vector2Int(sign * map.halfWidth, sign * map.halfDepth); // 가장자리 좌표
                    city.Look(District.World(corner)); // 경계로 이동
                    CheckDirection(eye); // 회전 유지
                    CheckTile(city, corner); // 경계 타일 선택
                }
            }
            city.ConfigureCamera(eye, true); // 메뉴 구도
            CheckDirection(eye); // 메뉴 카메라 확인
            var hq = eye.WorldToScreenPoint(District.World(map.path[^1])); // 지휘소 화면 위치
            Require(Mathf.Abs(hq.x - 1100) < 100 && Mathf.Abs(hq.y - 450) < 100, "지휘소가 메뉴 오른쪽 중앙에서 벗어납니다."); // 메뉴 오른쪽 중심
            Debug.Log("CAMERA_OK 좌우 이동, 확대·축소, 메뉴 구도 및 지면 기준 60도 유지"); // 검사 통과 기록
        }
        finally // 임시 자원 정리
        {
            UnityEngine.Object.DestroyImmediate(test); // 임시 객체 해제
            UnityEngine.Object.DestroyImmediate(frame); // 렌더 대상 해제
        }
    }
}
