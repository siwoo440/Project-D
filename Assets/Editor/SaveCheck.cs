using System; // 예외와 고유 식별자 사용
using System.IO; // 저장 파일 입출력 기능 사용
using ProjectD; // 캠페인 저장 기능 참조
using UnityEditor; // 유니티 편집기 메뉴 사용
using UnityEngine; // JSON 해석과 로그 기능 사용

public static class SaveCheck // 캠페인 저장과 복구 검증
{
    static void Require(bool pass, string label) // 항목별 검사 결과 확인
    {
        if (!pass) throw new InvalidOperationException(label); // 검사 실패 시 예외 발생
        Debug.Log("SAVE_OK " + label); // 통과한 검사 항목 기록
    }

    [MenuItem("Project D/캠페인 저장 검증")] // 캠페인 저장 검증 메뉴 등록
    public static void Run() // 저장 검사 일괄 실행
    {
        string root = Path.Combine(Path.GetTempPath(), "ProjectD-" + Guid.NewGuid().ToString("N")); // 검사용 임시 경로 생성
        Directory.CreateDirectory(root); // 임시 폴더 생성
        try // 격리된 저장소 검사 시도
        {
            CheckCampaign(root); // 캠페인 저장과 복구 검사
            CheckFailure(root); // 파일 접근 실패 검사
        }
        finally // 검사 후 환경 정리
        {
            Directory.Delete(root, true); // 임시 폴더와 내용 삭제
        }
        Debug.Log("SAVE_CHECK_PASS"); // 전체 저장 검사 통과 기록
    }

    static void CheckCampaign(string root) // 캠페인 저장 시나리오 검증
    {
        var store = new CampaignStore(root); // 임시 캠페인 저장소 생성
        string active = Path.Combine(root, "campaign.json"); // 활성 파일 경로 지정
        string first = Path.Combine(root, "campaign.1.json"); // 첫 번째 백업 경로 지정
        string second = Path.Combine(root, "campaign.2.json"); // 두 번째 백업 경로 지정
        string third = Path.Combine(root, "campaign.3.json"); // 세 번째 백업 경로 지정
        string settings = Path.Combine(root, "settings.json"); // 사용자 설정 경로 지정
        File.WriteAllText(settings, "{\"language\":\"en\"}"); // 보존 확인용 언어 설정 기록
        Require(!store.Exists && !store.TryLoad(out _, out _) && !store.Exists, "저장 기록이 없으면 자동 생성하지 않음"); // 빈 저장소 자동 생성 방지 확인
        Require(store.TryNew(out var data) && store.ActivePath == active && store.Exists, "첫 캠페인 생성"); // 첫 캠페인과 파일 경로 확인
        Require(data.version == 1 && data.checkpoint == "Lobby" && data.savedUtcTicks > 0 && data.attempts == 0 && data.bestWave == 0 && data.victories == 0, "로비 초기 기록"); // 로비 초기 기록과 저장 시각 검증
        data.attempts = 1; // 첫 도전 횟수 설정
        data.bestWave = 2; // 최고 웨이브를 2로 지정
        Require(store.TrySave(data), "패배 결과 저장"); // 패배 결과 저장 확인
        string original = File.ReadAllText(active); // 비교용 활성 기록 보관
        long saved = data.savedUtcTicks; // 저장 시각 보관
        data.checkpoint = "Battle"; // 전투 중간 저장 상황 설정
        Require(!store.TrySave(data) && data.savedUtcTicks == saved, "전투 중간 저장 차단"); // 중간 저장 차단과 시각 보존 확인
        data.checkpoint = "Lobby"; // 저장 지점을 로비로 복구
        data.victories = 2; // 도전 횟수를 넘는 승리 수 설정
        Require(!store.TrySave(data) && File.ReadAllText(active) == original && !File.Exists(second), "잘못된 기록 거부 및 원본과 백업 유지"); // 잘못된 전적 차단과 원본 보존 확인
        store = new CampaignStore(root); // 재실행을 위한 저장소 재생성
        Require(store.TryLoad(out data, out int source) && source == 0 && data.attempts == 1 && data.victories == 0 && data.bestWave == 2 && data.savedUtcTicks == saved, "재실행 후 패배 기록 복원"); // 패배 기록과 저장 시각 복원 확인
        data.victories = 1; // 승리 횟수 1회 설정
        data.bestWave = 8; // 최고 웨이브를 8로 지정
        for (int attempt = 2; attempt <= 4; attempt++) // 두 번째부터 네 번째 도전까지 반복
        {
            data.attempts = attempt; // 도전 횟수 갱신
            Require(store.TrySave(data), "재도전 결과 저장 " + attempt); // 재도전 결과 저장 확인
        }
        Require(Directory.GetFiles(root, "campaign*").Length == 4 && Attempts(first) == 3 && Attempts(second) == 2 && Attempts(third) == 1, "활성 한 개와 최신순 정상 백업 세 개"); // 활성 파일 수와 백업 순서 검증
        string current = File.ReadAllText(active); // 현재 활성 기록 보관
        string future = "{\"version\":99}"; // 상위 버전 시험 데이터 생성
        File.WriteAllText(active, future); // 활성 파일에 상위 버전 기록
        Require(!store.TryLoad(out _, out _) && !store.TrySave(data) && !store.TryNew(out _) && File.ReadAllText(active) == future && Attempts(first) == 3, "미래 버전의 복구 덮어쓰기와 초기화 차단"); // 상위 버전의 복구와 덮어쓰기 차단 확인
        File.WriteAllText(active, current); // 기존 활성 파일 복원
        File.WriteAllText(first, future); // 첫 백업에 상위 버전 기록
        Require(!store.TrySave(data) && !store.TryNew(out _) && File.ReadAllText(active) == current && File.ReadAllText(first) == future, "미래 버전 백업 보호"); // 상위 버전 백업 보존 확인
        File.WriteAllText(first, "{\"version\":1,\"checkpoint\":\"Lobby\",\"savedUtcTicks\":1}"); // 필수 전적이 누락된 백업 구성
        File.WriteAllText(active, "{"); // 활성 파일의 JSON 손상 재현
        Require(store.Exists && store.TryLoad(out data, out source) && source == 2 && data.attempts == 2 && data.victories == 1 && data.bestWave == 8, "손상 및 필수값 누락 시 두 번째 백업 복구"); // 두 번째 백업 복원 확인
        Require(new CampaignStore(root).TryLoad(out data, out source) && source == 0 && data.attempts == 2, "복구한 활성 파일 재사용"); // 복원한 활성 파일의 재사용 검증
        data.attempts++; // 복구 후 도전 횟수 증가
        Require(store.TrySave(data) && Attempts(first) == 2 && Attempts(second) == 1 && !File.Exists(third), "복구 후 재저장 및 중복과 손상 백업 제외"); // 재저장 시 중복과 손상 백업 제외 확인
        File.Delete(active); // 활성 파일 누락 재현
        Require(store.Exists && store.TryLoad(out data, out source) && source == 1 && data.attempts == 2, "활성 파일 누락 시 첫 백업 복구"); // 첫 번째 백업 복원 확인
        File.Move(second, third); // 두 번째 백업을 세 번째로 이동
        File.WriteAllText(first, "{\"version\":0}"); // 첫 백업에 구버전 기록
        File.WriteAllText(active, "{}"); // 활성 파일에 빈 객체 기록
        Require(store.TryLoad(out data, out source) && source == 3 && data.attempts == 1, "잘못된 버전과 빈 슬롯을 건너뛰고 세 번째 백업 복구"); // 앞선 후보 제외 후 세 번째 백업 복원 확인
        File.WriteAllText(active, "{}"); // 복원한 활성 기록 손상 재현
        File.WriteAllText(third, ""); // 마지막 백업 비우기
        Require(store.Exists && !store.TryLoad(out data, out _) && data == null && !string.IsNullOrEmpty(store.LastError) && File.ReadAllText(active) == "{}", "모든 기록 손상 시 자동 초기화 금지"); // 전체 손상 시 자동 초기화 방지 확인
        Require(store.TryNew(out data) && data.attempts == 0 && !File.Exists(first) && !File.Exists(second) && !File.Exists(third) && File.ReadAllText(settings) == "{\"language\":\"en\"}", "새 게임 확인 후 캠페인만 초기화"); // 새 게임 생성 후 사용자 설정 보존 확인
    }

    static int Attempts(string path) => JsonUtility.FromJson<CampaignData>(File.ReadAllText(path)).attempts; // 저장 파일의 도전 횟수 조회

    static void CheckFailure(string root) // 저장 실패와 재시도 검증
    {
        string blocked = Path.Combine(root, "blocked"); // 쓰기 제한 시험 경로 지정
        File.WriteAllText(blocked, "keep"); // 폴더와 같은 이름의 파일 생성
        var store = new CampaignStore(blocked); // 충돌 경로를 저장소로 지정
        Require(!store.TryNew(out var data) && data == null && !string.IsNullOrEmpty(store.LastError) && File.ReadAllText(blocked) == "keep", "쓰기 실패 보고 및 기존 파일 유지"); // 쓰기 실패 안내와 기존 파일 보존 확인
        File.Delete(blocked); // 경로 충돌 파일 삭제
        Require(store.TryNew(out data) && string.IsNullOrEmpty(store.LastError), "저장 경로 복구 후 재시도"); // 저장 재시도와 오류 초기화 확인
        string before = File.ReadAllText(store.ActivePath); // 잠금 전 활성 기록 보관
        using (File.Open(store.ActivePath, FileMode.Open, FileAccess.Read, FileShare.None)) // 활성 파일 독점 잠금
        {
            Require(!store.TrySave(data) && !store.TryNew(out _), "잠긴 캠페인 보호"); // 잠금 중 저장과 초기화 차단 확인
        }
        Require(File.ReadAllText(store.ActivePath) == before && store.TrySave(data), "잠금 해제 후 기존 파일 확인 및 재저장"); // 잠금 해제 후 원본 보존과 재저장 확인
        if (Path.DirectorySeparatorChar != '\\') return; // 윈도우 외 환경의 교체 검사 생략
        string backup = Path.Combine(blocked, "campaign.1.json"); // 첫 백업 경로 조회
        string previous = File.ReadAllText(backup); // 교체 전 백업 보관
        before = File.ReadAllText(store.ActivePath); // 교체 전 활성 기록 보관
        data.attempts = 1; // 도전 횟수 1회 설정
        data.bestWave = 1; // 최고 웨이브를 1로 지정
        using (File.Open(store.ActivePath, FileMode.Open, FileAccess.Read, FileShare.Read)) // 활성 파일에 읽기 공유만 허용
        {
            Require(!store.TrySave(data) && !store.TryNew(out _), "백업 변경 후 활성 파일 교체 실패"); // 백업 변경 후 활성 파일 교체 실패 확인
        }
        Require(File.ReadAllText(store.ActivePath) == before && File.ReadAllText(backup) == previous && Directory.GetFiles(blocked).Length == 2, "교체 실패 후 활성 기록과 백업 복원"); // 교체 실패 시 원본과 백업 복원 검증
    }
}
