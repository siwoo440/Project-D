using System; // 검증 실패 사유를 배치 실행에 전달한다.
using ProjectD; // 실제 전장과 동일한 카메라와 훈련 데이터를 이용한다.
using UnityEditor; // 장면에 저장되지 않는 시험 객체를 만든다.
using UnityEngine; // 카메라 투영과 좌표 변환을 검사한다.

public static class CameraCheck // 장면과 저장 데이터를 변경하지 않고 탑다운 구도를 검증한다.
{
    static void Require(bool pass, string reason) // 실패한 조건을 로그에 남기고 배치 실행을 중단한다.
    {
        if (!pass) throw new InvalidOperationException(reason); // 오류가 생긴 구도나 타일을 보고한다.
    }

    static void CheckDirection(Camera eye) // 전장과 메뉴의 공통 방향을 확인한다.
    {
        Require(eye.orthographic, "직교 투영이 필요합니다."); // 원근에 따라 타일 크기가 달라지지 않게 한다.
        var forward = eye.transform.forward; // 카메라가 바라보는 월드 방향을 읽는다.
        Require(Mathf.Abs(Vector3.Angle(forward, Vector3.down) - 15f) < .01f, "수직 아래 기준 15도 기울기를 확인하세요."); // 실제 시선과 수직선의 각도를 비교한다.
        Require(forward.z > 0 && Vector3.Distance(eye.transform.right, Vector3.right) < .0001f, "화면 축이 전장 축과 어긋납니다."); // 좌우 회전과 기울어짐을 검사한다.
    }

    static void CheckTile(District city, Vector2Int tile) // 실제 클릭 판정으로 타일 중심을 다시 찾는다.
    {
        Vector3 point = city.Eye.WorldToScreenPoint(District.World(tile)); // 타일 중심을 마우스 입력 좌표로 변환한다.
        Require(point.z > 0 && city.TryTile(point, out var picked) && picked == tile, $"타일 선택 불일치 {tile}"); // 화면에서 지면으로 역투영한 칸을 비교한다.
    }

    [MenuItem("Project D/탑다운 카메라 검증")] // 에디터 메뉴와 배치 모드에서 같은 검사를 실행한다.
    public static void Run() // 훈련 전장의 초기 구도와 조작 후 시점을 검사한다.
    {
        var map = TrainingMap.Read(); // 현재 훈련 전장의 크기와 줌 한계를 읽는다.
        var frame = new RenderTexture(1600, 900, 0) { hideFlags = HideFlags.HideAndDontSave }; // 실제 창 크기와 분리된 HUD 기준 렌더 대상을 준비한다.
        var test = EditorUtility.CreateGameObjectWithHideFlags("CameraCheck", HideFlags.HideAndDontSave, typeof(Camera), typeof(District)); // 장면의 기존 카메라를 건드리지 않는다.
        try // 검증 중 문제가 생겨도 임시 객체를 정리한다.
        {
            var eye = test.GetComponent<Camera>(); // 검증 전용 카메라를 가져온다.
            eye.enabled = false; // 실제 게임 화면은 렌더링하지 않는다.
            eye.targetTexture = frame; // 배치 실행에서도 마우스 판정에 기준 해상도를 쓴다.
            eye.aspect = 16f / 9f; // 에디터 창 크기와 무관하게 화면 비율을 고정한다.
            var city = test.GetComponent<District>(); // 모형 생성 없이 게임의 구도 설정만 사용한다.
            city.ConfigureCamera(eye, false); // 전투 진입 직후의 카메라 배치를 적용한다.
            CheckDirection(eye); // 최초 전투 시점을 확인한다.
            Require(eye.orthographicSize >= map.zoomMin && eye.orthographicSize <= map.zoomMax, "초기 줌이 훈련 범위를 벗어납니다."); // 첫 입력에서 배율이 튀는 경우를 찾는다.
            var upper = eye.WorldToScreenPoint(new Vector3(-map.halfWidth - 1, .18f, map.halfDepth + .855f)); // 위쪽 방호벽의 바깥 모서리를 구한다.
            var lower = eye.WorldToScreenPoint(new Vector3(map.halfWidth + 1, -.1f, -map.halfDepth - .855f)); // 아래쪽 방호벽의 바깥 모서리를 구한다.
            Debug.Log($"CAMERA_FRAME {eye.pixelRect} upper={upper} lower={lower}"); // 출력 크기와 방호벽의 투영 결과를 검사 전에 기록한다.
            Require(upper.x > 0 && lower.x < 1600 && 900 - upper.y > 173 && 900 - lower.y < 754, "방호벽이 화면 밖이거나 상하 패널과 겹칩니다."); // 왼쪽 위 기준으로 HUD와의 여백을 검사한다.
            for (int x = -map.halfWidth; x <= map.halfWidth; x++) // 전장의 모든 열을 검사한다.
            {
                for (int z = -map.halfDepth; z <= map.halfDepth; z++) // 양쪽 경계를 포함한 모든 행을 검사한다.
                {
                    CheckTile(city, new Vector2Int(x, z)); // 포탈과 지휘소를 포함한 각 칸의 선택을 검증한다.
                }
            }
            Debug.Log($"CAMERA_OK 전장 {(map.halfWidth * 2 + 1) * (map.halfDepth * 2 + 1)}칸 선택, 방호벽 상단 {900 - upper.y:F1}, 하단 {900 - lower.y:F1}"); // 실제 투영한 방호벽 위치를 기록한다.
            foreach (float zoom in new[] { map.zoomMin, map.zoomMax }) // 최대 확대와 최대 축소를 모두 시험한다.
            {
                eye.orthographicSize = zoom; // 실제 훈련의 줌 한계를 적용한다.
                city.Look(Vector3.zero); // 원점을 기준으로 이동량을 비교한다.
                var origin = eye.WorldToScreenPoint(Vector3.zero); // 화면 이동 전의 기준점을 기록한다.
                foreach (int sign in new[] { -1, 1 }) // 왼쪽과 오른쪽 이동을 모두 확인한다.
                {
                    city.Look(Vector3.right * sign); // 수평으로 한 칸 이동한다.
                    var after = eye.WorldToScreenPoint(Vector3.zero); // 이동 뒤 같은 점을 다시 투영한다.
                    Require((origin.x - after.x) * sign > 0 && Mathf.Abs(origin.y - after.y) < .01f, "좌우 이동 중 화면이 대각선으로 움직입니다."); // 수평 이동이 세로 위치에 영향을 주지 않는지 확인한다.
                    var corner = new Vector2Int(sign * map.halfWidth, sign * map.halfDepth); // 카메라가 도달할 수 있는 끝 칸을 정한다.
                    city.Look(District.World(corner)); // 전장 경계로 초점을 옮긴다.
                    CheckDirection(eye); // 이동 후에도 각도가 유지되는지 확인한다.
                    CheckTile(city, corner); // 확대와 이동 뒤에도 끝 칸을 선택할 수 있는지 검사한다.
                }
            }
            city.ConfigureCamera(eye, true); // 메뉴에서 사용하는 지휘소 구도로 바꾼다.
            CheckDirection(eye); // 메뉴도 같은 탑다운 축을 쓰는지 검사한다.
            var hq = eye.WorldToScreenPoint(District.World(map.path[^1])); // 도로 마지막 칸의 지휘소 위치를 계산한다.
            Require(Mathf.Abs(hq.x - 1100) < 100 && Mathf.Abs(hq.y - 450) < 100, "지휘소가 메뉴 오른쪽 중앙에서 벗어납니다."); // 600픽셀 너비의 메뉴를 제외한 영역 가운데에 지휘소를 둔다.
            Debug.Log("CAMERA_OK 좌우 이동, 확대·축소, 메뉴 구도 및 수직 기준 15도 유지"); // 모든 검증을 통과한 결과를 기록한다.
        }
        finally // 검증 결과와 관계없이 임시 카메라를 제거한다.
        {
            UnityEngine.Object.DestroyImmediate(test); // 현재 장면에 검사 객체를 남기지 않는다.
            UnityEngine.Object.DestroyImmediate(frame); // 검증에만 사용한 렌더 대상을 해제한다.
        }
    }
}
