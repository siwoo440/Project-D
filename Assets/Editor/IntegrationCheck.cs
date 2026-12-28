using System; // 검증 단계별 예외 수집
using UnityEditor; // 메뉴와 자동 실행 연결
using UnityEngine; // 검사 결과 로그

public static class IntegrationCheck // 주요 전장 기능 일괄 검사
{
    [MenuItem("Project D/통합 검사")] // 편집기에서 재검사
    public static void Run() // 검증 순서 고정
    {
        int errors = 0; // 실패한 검사 개수
        Action[] checks = { CameraCheck.Run, SaveCheck.Run, DefinitionCheck.Run, ModelCheck.Run, StreetCheck.Run, DefenseCheck.Run, InputCheck.Run, AudioCheck.Run }; // 독립 검사 목록
        foreach (var check in checks) // 다른 검사에 영향 없이 실행
        {
            try // 단계별 결과 기록
            {
                check(); // 실제 검사 수행
                Debug.Log("PASS " + check.Method.DeclaringType.Name); // 통과 단계 표시
            }
            catch (Exception error) // 실패한 항목 식별
            {
                errors++; // 실패 횟수 누적
                Debug.LogError($"FAIL {check.Method.DeclaringType.Name} {error}"); // 원인과 위치 기록
            }
        }
        if (errors > 0) throw new InvalidOperationException($"통합 검사 실패 {errors}건"); // 배치 오류 전달
        Debug.Log($"INTEGRATION_OK {checks.Length}"); // 전 항목 통과
    }
}
