using System.Linq; // 빌드 대상 씬 추출
using UnityEditor; // 독립 실행 파일 생성
using UnityEditor.Build; // 배치 빌드 예외 처리
using UnityEditor.Build.Reporting; // 빌드 결과 판정

public static class WindowsBuild // 윈도우 빌드 유형 구분
{
    public static void QA() => Build(true); // 독립 검증 프로필 적용
    public static void Release() => Build(false); // 배포본의 검증 코드 제외
    static void Build(bool test) // 공통 빌드 설정 적용
    {
        var options = new BuildPlayerOptions // 빌드 옵션 구성
        {
            target = BuildTarget.StandaloneWindows64, // 윈도우 64비트 대상
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), // 등록된 씬 순서 유지
            locationPathName = test ? "Builds/QA/Project-D.exe" : "Builds/Windows/Project-D.exe", // 검증용과 배포용 경로 분리
            extraScriptingDefines = test ? new[] { "PROJECT_D_QA" } : new string[0] // 검증 빌드 전용 자동 입력
        };
        if (options.scenes.Length == 0 || !options.scenes[0].EndsWith("/Bootstrap.unity")) throw new BuildFailedException("Bootstrap 진입 씬 누락"); // 첫 실행 경로 확인
        var summary = BuildPipeline.BuildPlayer(options).summary; // 플레이어 빌드 결과
        if (summary.result != BuildResult.Succeeded) throw new BuildFailedException(summary.result.ToString()); // 배치 빌드 실패 보고
        if (!System.IO.File.Exists(summary.outputPath)) throw new BuildFailedException("실행 파일 누락"); // 실제 산출물 확인
        UnityEngine.Debug.Log($"BUILD_OK {summary.outputPath} {summary.totalSize}"); // 실행 파일 경로와 크기 기록
    }
}
