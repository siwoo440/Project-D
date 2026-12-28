using System; // 저장 시각을 현지 시간으로 변환한다.
using System.IO; // 저장 위치를 운영체제에 맞게 결합한다.
using UnityEngine; // 실행 환경에 맞는 영구 저장 경로를 읽는다.

namespace ProjectD // 훈련 캠페인의 영속 상태를 관리한다.
{
    public static class Campaign // 화면이 바뀌어도 현재 진행 기록을 유지한다.
    {
        static CampaignStore store; // 캠페인 파일을 순환 백업과 함께 관리한다.
        static CampaignData data; // 전장에 종속되지 않는 결과만 남긴다.
        static bool dirty; // 기록에 실패하면 다음 지휘부 복귀 때 다시 시도한다.
        static int recovered; // 복원한 백업 번호를 안내한다.
        public static bool Exists => dirty || store.Exists; // 복구할 수 있는 기록도 이어하기에 포함한다.

        public static void Initialize() // 새 실행에서만 저장 위치와 메모리를 초기화한다.
        {
            string folder = Path.Combine(Application.persistentDataPath, "Training"); // 일반 플레이 기록을 독립 폴더에 둔다.
#if PROJECT_D_QA // 자동 시험 기록을 플레이어의 기록과 분리한다.
            folder = Path.Combine(Application.persistentDataPath, "QA", Environment.GetEnvironmentVariable("PROJECT_D_PROFILE") ?? "default"); // 재실행 검증에 같은 프로필을 사용한다.
#endif // 선택된 저장 경로를 실제 저장소에 전달한다.
            store = new CampaignStore(folder); // 메인 메뉴가 열리기 전에 저장소를 준비한다.
            data = null; // 이전 편집기 실행의 기록을 비운다.
            dirty = false; // 미반영 결과가 없는 상태로 정한다.
            recovered = 0; // 백업 안내를 초기화한다.
            Application.quitting -= OnQuit; // 도메인 유지 실행에서도 중복 등록을 막는다.
            Application.quitting += OnQuit; // 종료 전 미반영 데이터를 한 번 더 저장한다.
        }
        public static bool NewGame() // 최종 확인을 거친 뒤에만 이전 기록을 교체한다.
        {
            if (!store.TryNew(out var fresh)) return false; // 디스크 저장 실패 시 기존 메모리도 보존한다.
            data = fresh; // 첫 지휘부 기록을 사용한다.
            recovered = 0; // 이전 복구 안내를 지운다.
            dirty = false; // 저장이 검증된 상태를 표시한다.
            return true; // 로비 진입을 허용한다.
        }
        public static bool Resume() // 가장 최근에 검증한 지휘부를 연다.
        {
            if (dirty) return Flush(); // 메모리에 남은 결과를 과거 기록으로 덮지 않는다.
            if (!store.TryLoad(out var saved, out recovered)) return false; // 복구할 수 없으면 메뉴를 유지한다.
            data = saved; // 스테이지 중간 상태 없이 지휘부만 복원한다.
            return true; // 복원 성공을 전달한다.
        }
        public static bool Record(bool won, int wave) // 최종 판정 한 번마다 전적을 누적한다.
        {
            if (data == null) return false; // 편집기의 전장 단독 실행으로 저장 기록이 바뀌지 않게 한다.
            data.attempts++; // 승리와 패배를 모두 집계한다.
            if (won) data.victories++; // 승리 횟수를 반영한다.
            data.bestWave = Math.Max(data.bestWave, wave); // 가장 멀리 도달한 웨이브를 보존한다.
            dirty = true; // 갱신이 필요함을 표시한다.
            return Flush(); // 판정 직후 결과를 검증해 저장한다.
        }
        static void OnQuit() => Flush(); // 중복된 백업 없이 변경된 내용만 기록한다.
        static bool Flush() // 아직 쓰지 못한 전적을 다시 저장한다.
        {
            if (dirty && store.TrySave(data)) dirty = false; // 성공할 때만 재시도 표시를 지운다.
            return !dirty; // 저장 가능 여부를 화면에 전달한다.
        }
        public static string Summary() // 재실행한 사용자가 복원 내용을 확인하게 한다.
        {
            if (data == null) return ""; // 편집기의 로비 단독 실행을 지원한다.
            if (!Flush()) return PanelUI.L("저장 실패 · 저장 공간을 확인해 주세요.", "Save failed. Check available disk space."); // 기록이 보류 중이면 알려 준다.
            var stamp = new DateTime(data.savedUtcTicks, DateTimeKind.Utc).ToLocalTime(); // 사용자 지역의 시각을 계산한다.
            var note = recovered == 0 ? "" : PanelUI.L($"백업 {recovered} 복원   ", $"Backup {recovered} restored   "); // 복원 경위를 알린다.
            return PanelUI.L($"{data.attempts}전 {data.victories}승   ·   최고 웨이브 {data.bestWave}", $"{data.victories} wins / {data.attempts} battles   ·   Best wave {data.bestWave}") + $"\n{note}{stamp:yyyy.MM.dd   HH:mm}"; // 전적과 저장 시각을 표시한다.
        }
    }
}
