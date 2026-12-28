using System.Linq; // 빌드에 포함한 씬만 순서대로 추출한다.
using UnityEditor; // 독립 실행 파일을 빌드한다.
using UnityEditor.Build; // 실패 원인을 명시해 배치 실행을 중단한다.
using UnityEditor.Build.Reporting; // 파일 작성 결과를 판정한다.

public static class WindowsBuild // 시험 실행과 사용자 실행의 코드를 분리한다.
{
    public static void QA() => Build(true); // 독립 시험 프로필과 화면 검증 기능을 넣는다.
    public static void Release() => Build(false); // 사용자 빌드에서 검증 전용 코드를 제외한다.
    static void Build(bool test) // 동일한 씬 구성으로 두 종류의 빌드를 생성한다.
    {
        var options = new BuildPlayerOptions // 대상 장치와 진입 순서를 정의한다.
        {
            target = BuildTarget.StandaloneWindows64, // 윈도우 64비트에서 실행한다.
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), // 등록 순서를 유지한다.
            locationPathName = test ? "Builds/QA/Project-D.exe" : "Builds/Windows/Project-D.exe", // 검증 파일이 배포본을 덮지 않게 한다.
            extraScriptingDefines = test ? new[] { "PROJECT_D_QA" } : new string[0] // 자동 입력은 시험 빌드에만 허용한다.
        };
        var summary = BuildPipeline.BuildPlayer(options).summary; // 플레이어 생성 결과를 확인한다.
        if (summary.result != BuildResult.Succeeded) throw new BuildFailedException(summary.result.ToString()); // 실패를 배치 실행에 전달한다.
        UnityEngine.Debug.Log($"BUILD_OK {summary.outputPath} {summary.totalSize}"); // 결과 파일의 경로와 크기를 남긴다.
    }
}
