using System; // 문자열 비교와 열거형 검사 기능 사용
using System.Collections.Generic; // 목록과 중복 검사용 집합 사용
using UnityEngine; // 유니티 에셋 관리 기능 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public enum DefinitionStatus // 공통 데이터 확정 상태
    {
        [InspectorName("미정")] Undecided = 0, // 신규 데이터의 미정 상태
        [InspectorName("임시")] Temporary = 1, // 훈련용 임시 상태
        [InspectorName("확정")] Confirmed = 2 // 검토 완료 후 확정 상태
    }

    [CreateAssetMenu(menuName = "Project D/공통 데이터", fileName = "Definition")] // 공통 데이터 생성 메뉴 등록
    public class Definition : ScriptableObject // 시설과 유닛의 공통 데이터 규격
    {
        public const string Folder = "Definitions"; // 공통 리소스 폴더 이름
        [Tooltip("원화와 게임 데이터를 연결할 고유 ID")] public string id; // 원화와 연결할 고유 식별자
        [Tooltip("한국어 이름")] public string ko; // 한국어 표시 이름
        [Tooltip("영어 이름")] public string en; // 영어 표시 이름
        [Tooltip("데이터 확정 여부")] public DefinitionStatus status; // 데이터 확정 단계

        public string DisplayName(bool english) => english ? en : ko; // 선택 언어의 이름 반환

        public static Definition Load(string id) // 식별자로 공통 에셋 조회
        {
            if (!ValidId(id)) return null; // 잘못된 식별자의 조회 차단
            var item = Resources.Load<Definition>($"{Folder}/{id}"); // 식별자와 일치하는 파일 로드
            return item && item.id == id ? item : null; // 파일명과 내부 식별자 대조
        }

        static bool ValidId(string value) // 파일명용 식별자 검증
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() != value) return false; // 빈 값과 앞뒤 공백 제외
            return value != "." && value != ".." && !value.Contains('/') && !value.Contains('\\'); // 폴더 경로와 구분 문자 차단
        }

        public virtual string ValidationError() // 개별 에셋의 필수 항목 검사
        {
            if (!ValidId(id)) return "고유 ID가 비어 있거나 경로 또는 앞뒤 공백을 포함합니다."; // 고유 식별자 오류 안내
            if (string.IsNullOrWhiteSpace(ko)) return $"{id}의 한국어 이름이 비어 있습니다."; // 한국어 이름 누락 확인
            if (string.IsNullOrWhiteSpace(en)) return $"{id}의 영어 이름이 비어 있습니다."; // 영어 이름 누락 확인
            if (!Enum.IsDefined(typeof(DefinitionStatus), status)) return $"{id}의 확정 상태가 올바르지 않습니다."; // 확정 상태 범위 검사
            return null; // 개별 검사 통과
        }

        public static string ValidateAll(IEnumerable<Definition> items) // 데이터 목록과 식별자 중복 검사
        {
            if (items == null) return "공통 데이터 목록이 없습니다."; // 검사 목록 누락 확인
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // 대소문자를 구분하지 않는 식별자 집합 생성
            foreach (var item in items) // 전체 데이터 순회
            {
                if (!item) return "공통 데이터 참조가 비어 있습니다."; // 에셋 참조 누락 확인
                string error = item.ValidationError(); // 개별 데이터 규칙 검사
                if (error != null) return error; // 첫 검사 오류 반환
                if (!ids.Add(item.id)) return $"중복된 고유 ID가 있습니다. {item.id}"; // 중복 식별자 검출
            }
            return null; // 전체 목록 검사 통과
        }
    }
}
