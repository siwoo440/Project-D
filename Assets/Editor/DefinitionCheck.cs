using System; // 검사 예외와 문자열 비교 기능 사용
using System.Collections.Generic; // 공통 데이터 목록 사용
using System.IO; // 파일과 폴더 조회 기능 사용
using ProjectD; // 프로젝트 공통 데이터 참조
using UnityEditor; // 편집기 에셋 관리 기능 사용
using UnityEngine; // 유니티 데이터와 로그 기능 사용

public static class DefinitionCheck // 공통 데이터 생성과 검증
{
    const string Root = "Assets/Resources"; // 리소스 최상위 경로
    const string Folder = Root + "/" + Definition.Folder; // 공통 데이터 저장 폴더
    static readonly (string id, string ko, string en)[] Defaults = // 필수 식별자와 언어별 기본 이름
    {
        ("U001_Rifleman", "소총수", "Rifleman"), // 소총수 기본 정보
        ("F006_Barracks", "훈련소", "Barracks"), // 훈련소 기본 정보
        ("F008_Outpost", "초소", "Outpost"), // 초소 기본 정보
        ("F009_Cannon", "대포", "Cannon"), // 대포 기본 정보
        ("HQ_Command", "지휘소", "Command post"), // 지휘소 기본 정보
        ("Enemy_Invader", "침략자", "Invader"), // 침략자 기본 정보
        ("Gate_Rift", "포탈", "Rift") // 포탈 기본 정보
    };

    [MenuItem("Project D/공통 데이터 생성 및 검증")] // 공통 데이터 생성과 검증 메뉴 등록
    public static void Run() // 공통 데이터 일괄 처리
    {
        CheckRules(); // 유효성 검사 규칙 검증
        var items = ReadAll(); // 기존 데이터 전체 조회
        Validate(items); // 기존 데이터의 유효성 검사
        var missing = new List<(string id, string ko, string en)>(); // 누락된 항목 목록 생성
        foreach (var row in Defaults) // 필수 데이터 순회
        {
            string path = $"{Folder}/{row.id}.asset"; // 데이터별 에셋 경로 구성
            Require(AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/TrainingArt/{row.id}.png"), $"훈련 원화 누락 {row.id}"); // 식별자에 해당하는 훈련 원화 확인
            var existing = AssetDatabase.LoadAssetAtPath<Definition>(path); // 기존 공통 에셋 조회
            if (existing) // 기존 에셋 유무 확인
            {
                Require(existing.id == row.id, $"파일명과 고유 ID 불일치 {path}"); // 파일명과 내부 식별자 대조
                continue; // 기존 에셋 생성 생략
            }
            Require(!Occupied(path), $"다른 파일이 사용 중인 경로 {path}"); // 동일 경로의 다른 파일 확인
            Require(!items.Exists(item => string.Equals(item.id, row.id, StringComparison.OrdinalIgnoreCase)), $"다른 경로에 등록된 ID {row.id}"); // 다른 경로의 식별자 중복 검사
            missing.Add(row); // 생성할 항목 목록에 추가
        }
        if (!AssetDatabase.IsValidFolder(Folder)) // 공통 데이터 폴더 누락 확인
        {
            Require(!Occupied(Folder), $"공통 데이터 폴더 경로 충돌 {Folder}"); // 폴더 생성 경로 충돌 검사
            AssetDatabase.CreateFolder(Root, Definition.Folder); // 공통 데이터 폴더 생성
            Require(AssetDatabase.IsValidFolder(Folder), "공통 데이터 폴더 생성 실패"); // 폴더 생성 결과 확인
        }
        foreach (var row in missing) // 누락된 필수 항목 순회
        {
            string path = $"{Folder}/{row.id}.asset"; // 새 에셋 저장 경로 지정
            Require(!Occupied(path), $"생성 전 경로 변경 감지 {path}"); // 생성 직전 경로 점유 여부 확인
            var item = ScriptableObject.CreateInstance<Definition>(); // 공통 데이터 객체 생성
            item.id = row.id; // 고유 식별자 지정
            item.ko = row.ko; // 한국어 이름 설정
            item.en = row.en; // 영어 이름 설정
            item.status = DefinitionStatus.Temporary; // 신규 데이터의 임시 상태 지정
            AssetDatabase.CreateAsset(item, path); // 지정 경로에 에셋 생성
            AssetDatabase.SaveAssetIfDirty(item); // 변경한 에셋만 저장
        }
        items = ReadAll(); // 생성 후 전체 데이터 재조회
        Validate(items); // 생성 결과 유효성 재검사
        foreach (var row in Defaults) // 필수 데이터별 조회 점검
        {
            var item = Definition.Load(row.id); // 실행 환경의 로드 방식으로 에셋 조회
            Require(item && AssetDatabase.GetAssetPath(item) == $"{Folder}/{row.id}.asset", $"공통 데이터 조회 실패 {row.id}"); // 실제 에셋 경로와 예상 경로 대조
        }
        Debug.Log($"DEFINITION_CHECK_PASS required={Defaults.Length} created={missing.Count} total={items.Count}"); // 필수 항목과 생성 및 전체 개수 기록
    }

    static bool Occupied(string path) => File.Exists(path) || Directory.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path); // 파일과 폴더 및 에셋의 경로 점유 확인

    static List<Definition> ReadAll() // 프로젝트의 공통 데이터 전체 조회
    {
        var result = new List<Definition>(); // 조회 결과 목록 생성
        foreach (string guid in AssetDatabase.FindAssets("t:Definition", new[] { "Assets" })) // 공통 에셋의 고유 식별자 순회
        {
            string path = AssetDatabase.GUIDToAssetPath(guid); // 식별자를 에셋 경로로 변환
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path)) // 해당 경로의 하위 에셋까지 순회
            {
                if (obj is Definition item) result.Add(item); // 공통 데이터만 결과에 추가
            }
        }
        return result; // 조회 결과 목록 반환
    }

    static void Validate(List<Definition> items) // 공통 데이터 목록 검증
    {
        string error = Definition.ValidateAll(items); // 목록의 유효성 오류 조회
        Require(error == null, error); // 유효성 검사 통과 확인
    }

    static void CheckRules() // 공통 데이터 검증 규칙 시험
    {
        var a = ScriptableObject.CreateInstance<Definition>(); // 첫 검사 객체 생성
        var b = ScriptableObject.CreateInstance<Definition>(); // 두 번째 검사 객체 생성
        try // 정상값과 오류 사례 검사 시도
        {
            a.id = b.id = "Test_Only"; // 중복 확인용 식별자 지정
            a.ko = b.ko = "검사"; // 검사용 한국어 이름 지정
            a.en = b.en = "Test"; // 검사용 영어 이름 지정
            Require(a.ValidationError() == null && b.ValidationError() == null, "정상 정의 거부"); // 정상 데이터 허용 확인
            Require(Definition.ValidateAll(new[] { a, b }) != null, "중복된 ID 허용"); // 중복 식별자 차단 확인
            b.id = " "; // 공백 식별자 입력
            Require(b.ValidationError() != null, "빈 ID 허용"); // 빈 식별자 차단 확인
            b.id = "Test_Other"; // 별도 식별자로 변경
            b.ko = null; // 한국어 이름 제거
            Require(b.ValidationError() != null, "빈 한국어 이름 허용"); // 한국어 이름 누락 검출 확인
            b.ko = a.ko; // 한국어 이름 복원
            b.en = " "; // 영어 이름에 공백 지정
            Require(b.ValidationError() != null, "빈 영어 이름 허용"); // 영어 이름 누락 검출 확인
            b.en = a.en; // 영어 이름 복원
            b.status = (DefinitionStatus)99; // 범위를 벗어난 확정 상태 지정
            Require(b.ValidationError() != null, "잘못된 확정 상태 허용"); // 잘못된 확정 상태 차단 확인
        }
        finally // 검사 후 임시 객체 정리
        {
            UnityEngine.Object.DestroyImmediate(a); // 첫 검사 객체 즉시 삭제
            UnityEngine.Object.DestroyImmediate(b); // 두 번째 검사 객체 즉시 삭제
        }
    }

    static void Require(bool valid, string error) // 검사 결과와 오류 문구 처리
    {
        if (!valid) throw new InvalidOperationException(error); // 검사 실패 시 오류 전달
    }
}
