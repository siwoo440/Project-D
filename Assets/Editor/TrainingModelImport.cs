using System; // 경로 비교
using UnityEditor; // FBX 임포터 설정

public sealed class TrainingModelImport : AssetPostprocessor // 훈련용 FBX 전용 설정
{
    const string Folder = "Assets/Resources/TrainingModels"; // 모델 리소스 폴더
    static bool IsModel(string path) => path.StartsWith(Folder + "/", StringComparison.Ordinal) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase); // 적용 대상 구분
    void OnPreprocessModel() // 최초 임포트와 갱신에 동일한 설정 적용
    {
        if (IsModel(assetPath)) Configure((ModelImporter)assetImporter); // 훈련 모델만 처리
    }
    static void Configure(ModelImporter source) // 원본 도색 이름과 조준축 유지
    {
        source.materialLocation = ModelImporterMaterialLocation.InPrefab; // 외부 재질 참조 분리
        source.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; // 가져올 재질 슬롯 보존
        source.importAnimation = false; // 고정형 파츠만 사용
        source.importLights = false; // 전장 광원 유지
        source.importCameras = false; // 전장 카메라 유지
    }
    public static void Refresh() // 기존 외부 재질 참조 갱신
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder })) // 훈련 FBX 목록
        {
            string path = AssetDatabase.GUIDToAssetPath(guid); // 실제 에셋 경로
            if (!IsModel(path)) continue; // 다른 파일 제외
            var importer = (ModelImporter)AssetImporter.GetAtPath(path); // 현재 임포터 조회
            Configure(importer); // 내장 재질로 통일
            importer.SaveAndReimport(); // 식별자와 설정 저장
        }
        ModelCheck.Run(); // 게임과 같은 로딩 경로 재검증
    }
}
