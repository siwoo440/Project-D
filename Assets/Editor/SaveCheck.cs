using System; // 각 검사에 고유한 폴더를 지정하고 실패 원인을 전한다.
using System.IO; // 검사용 파일에만 손상과 재실행 상황을 재현한다.
using ProjectD; // 게임에서 사용하는 캠페인 저장 경로를 그대로 검사한다.
using UnityEditor; // 에디터 메뉴에서도 저장 검사를 실행한다.
using UnityEngine; // 저장된 JSON을 확인하고 통과한 항목을 기록한다.

public static class SaveCheck // 실제 플레이 기록과 분리해 저장 동작을 검증한다.
{
    static void Require(bool pass, string label) // 실패한 단계에서 배치 실행을 중단한다.
    {
        if (!pass) throw new InvalidOperationException(label); // 검증을 통과하지 못한 항목을 보고한다.
        Debug.Log("SAVE_OK " + label); // 실행 로그에서 항목별 결과를 확인할 수 있게 한다.
    }

    [MenuItem("Project D/캠페인 저장 검증")] // 명령줄과 에디터에서 같은 검사를 호출한다.
    public static void Run() // 매 실행마다 독립된 저장소를 준비한다.
    {
        string root = Path.Combine(Path.GetTempPath(), "ProjectD-" + Guid.NewGuid().ToString("N")); // 다른 실행과 겹치지 않는 임시 경로를 만든다.
        Directory.CreateDirectory(root); // 이번 검사에 사용할 폴더만 만든다.
        try // 검사 중 예외가 발생해도 임시 데이터를 정리한다.
        {
            CheckCampaign(root); // 생성과 전투 결과 저장 및 복구를 시험한다.
            CheckFailure(root); // 쓰기 불가 상태가 해소된 후 다시 저장할 수 있는지 확인한다.
        }
        finally // 성공 여부에 관계없이 시험용 기록을 제거한다.
        {
            Directory.Delete(root, true); // 직접 만든 임시 폴더만 정리한다.
        }
        Debug.Log("SAVE_CHECK_PASS"); // 모든 검사와 임시 파일 정리가 완료됐음을 표시한다.
    }

    static void CheckCampaign(string root) // 훈련을 여러 차례 마친 캠페인을 재현한다.
    {
        var store = new CampaignStore(root); // 실제 사용자 저장소 대신 검사 폴더를 지정한다.
        string active = Path.Combine(root, "campaign.json"); // 활성 파일명을 독립적으로 확인한다.
        string first = Path.Combine(root, "campaign.1.json"); // 가장 최근 백업을 찾는다.
        string second = Path.Combine(root, "campaign.2.json"); // 두 번째 복구 후보를 지정한다.
        string third = Path.Combine(root, "campaign.3.json"); // 마지막 복구 후보를 지정한다.
        string settings = Path.Combine(root, "settings.json"); // 초기화 대상에서 제외할 설정 파일을 준비한다.
        File.WriteAllText(settings, "{\"language\":\"en\"}"); // 언어 선택을 보존하는지 확인할 값을 넣는다.
        Require(!store.Exists && !store.TryLoad(out _, out _) && !store.Exists, "저장 기록이 없으면 자동 생성하지 않음"); // 조회만으로 캠페인이 생기지 않게 한다.
        Require(store.TryNew(out var data) && store.ActivePath == active && store.Exists, "첫 캠페인 생성"); // 저장 파일 생성과 경로를 검증한다.
        Require(data.version == 1 && data.checkpoint == "Lobby" && data.savedUtcTicks > 0 && data.attempts == 0 && data.bestWave == 0 && data.victories == 0, "로비 초기 기록"); // 새 캠페인의 필수 값을 확인한다.
        data.attempts = 1; // 첫 패배를 기록한다.
        data.bestWave = 2; // 패배 직전의 도달 웨이브를 지정한다.
        Require(store.TrySave(data), "패배 결과 저장"); // 승리하지 않은 결과도 저장한다.
        string original = File.ReadAllText(active); // 잘못된 저장 요청 전의 원본을 보관한다.
        long saved = data.savedUtcTicks; // 실패한 요청에서 시각이 변경되는지 확인한다.
        data.checkpoint = "Battle"; // 전투 중간 지점의 저장을 시도한다.
        Require(!store.TrySave(data) && data.savedUtcTicks == saved, "전투 중간 저장 차단"); // 실패할 때 마지막 정상 저장 시각을 유지한다.
        data.checkpoint = "Lobby"; // 유효한 로비로 돌린다.
        data.victories = 2; // 전체 시도보다 많은 승리 기록을 만든다.
        Require(!store.TrySave(data) && File.ReadAllText(active) == original && !File.Exists(second), "잘못된 기록 거부 및 원본과 백업 유지"); // 잘못된 요청이 파일을 회전시키지 않도록 한다.
        store = new CampaignStore(root); // 메모리 상태를 버리고 재실행한 상황을 만든다.
        Require(store.TryLoad(out data, out int source) && source == 0 && data.attempts == 1 && data.victories == 0 && data.bestWave == 2 && data.savedUtcTicks == saved, "재실행 후 패배 기록 복원"); // 디스크에 남은 정상값만 확인한다.
        data.victories = 1; // 재도전에서 첫 승리를 얻는다.
        data.bestWave = 8; // 훈련 웨이브 수가 늘어난 기록도 허용하는지 확인한다.
        for (int attempt = 2; attempt <= 4; attempt++) // 네 번째 결과까지 저장해 초기 기록을 밀어낸다.
        {
            data.attempts = attempt; // 재도전 횟수를 하나씩 추가한다.
            Require(store.TrySave(data), "재도전 결과 저장 " + attempt); // 연속 저장에서 실패 여부를 검사한다.
        }
        Require(Directory.GetFiles(root, "campaign*").Length == 4 && Attempts(first) == 3 && Attempts(second) == 2 && Attempts(third) == 1, "활성 한 개와 최신순 정상 백업 세 개"); // 순서와 보관 상한을 독립적으로 확인한다.
        string current = File.ReadAllText(active); // 미래 버전 검사 후 복원할 정상 기록을 보관한다.
        string future = "{\"version\":99}"; // 내용 구조가 달라진 새 버전을 흉내 낸다.
        File.WriteAllText(active, future); // 현재 실행 파일에서 이해할 수 없는 형식을 둔다.
        Require(!store.TryLoad(out _, out _) && !store.TrySave(data) && !store.TryNew(out _) && File.ReadAllText(active) == future && Attempts(first) == 3, "미래 버전의 복구 덮어쓰기와 초기화 차단"); // 구버전이 새 파일을 훼손하지 않는지 검사한다.
        File.WriteAllText(active, current); // 정상 활성 파일로 되돌린다.
        File.WriteAllText(first, future); // 미래 버전의 백업이 있는 경우도 재현한다.
        Require(!store.TrySave(data) && !store.TryNew(out _) && File.ReadAllText(active) == current && File.ReadAllText(first) == future, "미래 버전 백업 보호"); // 백업 회전으로 새 버전이 삭제되는 일을 차단한다.
        File.WriteAllText(first, "{\"version\":1,\"checkpoint\":\"Lobby\",\"savedUtcTicks\":1}"); // 전적이 누락된 파일을 만든다.
        File.WriteAllText(active, "{"); // 저장이 중단된 상황을 재현한다.
        Require(store.Exists && store.TryLoad(out data, out source) && source == 2 && data.attempts == 2 && data.victories == 1 && data.bestWave == 8, "손상 및 필수값 누락 시 두 번째 백업 복구"); // 불완전한 최신 백업을 건너뛰는지 확인한다.
        Require(new CampaignStore(root).TryLoad(out data, out source) && source == 0 && data.attempts == 2, "복구한 활성 파일 재사용"); // 다음 실행에 복구 메시지가 반복되지 않게 한다.
        data.attempts++; // 복구된 상태에서 한 번 더 도전한다.
        Require(store.TrySave(data) && Attempts(first) == 2 && Attempts(second) == 1 && !File.Exists(third), "복구 후 재저장 및 중복과 손상 백업 제외"); // 유효한 과거 기록만 남긴다.
        File.Delete(active); // 활성 파일이 사라진 상태를 만든다.
        Require(store.Exists && store.TryLoad(out data, out source) && source == 1 && data.attempts == 2, "활성 파일 누락 시 첫 백업 복구"); // 백업만 있는 경우에도 기존 캠페인을 인식한다.
        File.Move(second, third); // 마지막 위치에만 정상 기록을 남길 준비를 한다.
        File.WriteAllText(first, "{\"version\":0}"); // 지원하지 않는 과거 버전을 재현한다.
        File.WriteAllText(active, "{}"); // 필수 값이 하나도 없는 파일을 둔다.
        Require(store.TryLoad(out data, out source) && source == 3 && data.attempts == 1, "잘못된 버전과 빈 슬롯을 건너뛰고 세 번째 백업 복구"); // 세 번째 후보까지 순서대로 탐색하는지 확인한다.
        File.WriteAllText(active, "{}"); // 복구한 활성 파일을 다시 손상시킨다.
        File.WriteAllText(third, ""); // 마지막 백업마저 사용할 수 없게 한다.
        Require(store.Exists && !store.TryLoad(out data, out _) && data == null && !string.IsNullOrEmpty(store.LastError) && File.ReadAllText(active) == "{}", "모든 기록 손상 시 자동 초기화 금지"); // 확인 전까지 기존 파일을 보존한다.
        Require(store.TryNew(out data) && data.attempts == 0 && !File.Exists(first) && !File.Exists(second) && !File.Exists(third) && File.ReadAllText(settings) == "{\"language\":\"en\"}", "새 게임 확인 후 캠페인만 초기화"); // 백업을 지우고 설정은 유지한다.
    }

    static int Attempts(string path) => JsonUtility.FromJson<CampaignData>(File.ReadAllText(path)).attempts; // 저장소 로직과 별개로 파일별 시도 횟수를 읽는다.

    static void CheckFailure(string root) // 저장 경로를 사용할 수 없을 때의 처리를 검증한다.
    {
        string blocked = Path.Combine(root, "blocked"); // 임시 폴더 아래에만 장애를 만든다.
        File.WriteAllText(blocked, "keep"); // 폴더가 필요한 곳에 파일을 둔다.
        var store = new CampaignStore(blocked); // 실제 폴더 생성 실패를 유도한다.
        Require(!store.TryNew(out var data) && data == null && !string.IsNullOrEmpty(store.LastError) && File.ReadAllText(blocked) == "keep", "쓰기 실패 보고 및 기존 파일 유지"); // 저장 실패를 성공으로 처리하지 않는다.
        File.Delete(blocked); // 검사에서 만든 장애물을 해제한다.
        Require(store.TryNew(out data) && string.IsNullOrEmpty(store.LastError), "저장 경로 복구 후 재시도"); // 실패 상태가 다음 호출에 남지 않는지 확인한다.
        string before = File.ReadAllText(store.ActivePath); // 실패 이전의 정상 파일 내용을 기록한다.
        using (File.Open(store.ActivePath, FileMode.Open, FileAccess.Read, FileShare.None)) // 활성 파일의 읽기와 교체를 막는다.
        {
            Require(!store.TrySave(data) && !store.TryNew(out _), "잠긴 캠페인 보호"); // 접근 불가 상태를 손상으로 오인하지 않도록 한다.
        }
        Require(File.ReadAllText(store.ActivePath) == before && store.TrySave(data), "잠금 해제 후 기존 파일 확인 및 재저장"); // 잠금이 풀리면 정상 저장으로 돌아간다.
        if (Path.DirectorySeparatorChar != '\\') return; // Windows의 삭제 공유 제한을 사용하는 교체 실패만 별도로 검사한다.
        string backup = Path.Combine(blocked, "campaign.1.json"); // 재저장 시 생성된 첫 백업을 찾는다.
        string previous = File.ReadAllText(backup); // 실패 전 백업 내용을 보관한다.
        before = File.ReadAllText(store.ActivePath); // 마지막 정상 캠페인을 보관한다.
        data.attempts = 1; // 실제 전적이 달라지는 요청을 준비한다.
        data.bestWave = 1; // 첫 도전의 도달 웨이브를 지정한다.
        using (File.Open(store.ActivePath, FileMode.Open, FileAccess.Read, FileShare.Read)) // 읽기와 임시 파일 검증은 허용하고 마지막 활성 파일 교체만 막는다.
        {
            Require(!store.TrySave(data) && !store.TryNew(out _), "백업 변경 후 활성 파일 교체 실패"); // 저장과 초기화 양쪽의 실패 경로를 실행한다.
        }
        Require(File.ReadAllText(store.ActivePath) == before && File.ReadAllText(backup) == previous && Directory.GetFiles(blocked).Length == 2, "교체 실패 후 활성 기록과 백업 복원"); // 변경 전 파일 두 개 외에 추가 백업이나 임시본이 남지 않는지 검사한다.
    }
}
