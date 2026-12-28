using System; // 파일 경로 비교 기능 사용
using UnityEditor; // 유니티 에셋 가져오기 기능 사용
using UnityEngine; // 텍스처와 스프라이트 설정 사용

public sealed class TrainingArtImport : AssetPostprocessor // 훈련 원화의 가져오기 설정 관리
{
    const string Folder = "Assets/Resources/TrainingArt/"; // 훈련 원화 폴더 경로

    void OnPreprocessTexture() // 텍스처 변환 전 설정 적용
    {
        if (!assetPath.StartsWith(Folder, StringComparison.Ordinal) || assetPath.IndexOf('/', Folder.Length) >= 0 || !assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) // 지정 폴더 바로 아래의 PNG 여부 확인
        {
            return; // 대상 외 파일 제외
        }
        var importer = (TextureImporter)assetImporter; // 텍스처 임포터 참조
        importer.textureType = TextureImporterType.Sprite; // 스프라이트 형식 지정
        importer.spriteImportMode = SpriteImportMode.Single; // 단일 스프라이트 모드 설정
        importer.npotScale = TextureImporterNPOTScale.None; // 비정규 크기 이미지의 원본 비율 유지
        importer.sRGBTexture = true; // sRGB 색상 공간 적용
        importer.alphaSource = TextureImporterAlphaSource.FromInput; // 원본 알파 채널 사용
        importer.alphaIsTransparency = true; // 투명도 처리 활성화
        importer.mipmapEnabled = false; // 밉맵 생성 해제
        importer.filterMode = FilterMode.Bilinear; // 쌍선형 필터 적용
        importer.wrapMode = TextureWrapMode.Clamp; // 텍스처 경계 반복 방지
        var sprite = new TextureImporterSettings(); // 스프라이트 설정 객체 생성
        importer.ReadTextureSettings(sprite); // 기존 텍스처 설정 읽기
        sprite.spriteMeshType = SpriteMeshType.FullRect; // 전체 사각형 메시 사용
        sprite.spriteGenerateFallbackPhysicsShape = false; // 자동 물리 형상 생성 해제
        importer.SetTextureSettings(sprite); // 스프라이트 설정 반영
        var defaults = importer.GetDefaultPlatformTextureSettings(); // 기본 플랫폼의 텍스처 설정 조회
        defaults.maxTextureSize = 512; // 최대 크기를 512픽셀로 제한
        defaults.resizeAlgorithm = TextureResizeAlgorithm.Mitchell; // 미첼 크기 조정 필터 선택
        defaults.textureCompression = TextureImporterCompression.Uncompressed; // 텍스처 압축 해제
        importer.SetPlatformTextureSettings(defaults); // 기본 플랫폼 설정 적용
    }
}
