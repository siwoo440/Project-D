using System; // 시각 변환과 수학 함수 사용
using System.IO; // 저장 경로 결합 기능 사용
using UnityEngine; // 유니티 저장 경로와 종료 이벤트 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public static class Campaign // 화면 간 캠페인 상태 유지
    {
        static CampaignStore store; // 백업을 포함한 캠페인 저장소
        static CampaignData data; // 현재 캠페인 기록
        static bool dirty; // 미저장 변경 여부
        static int recovered; // 복원된 백업 번호
        public static bool Exists => dirty || store.Exists; // 이어하기 기록 유무 확인

        public static void Initialize() // 캠페인 저장 환경 초기화
        {
            string folder = Path.Combine(Application.persistentDataPath, "Training"); // 일반 플레이 저장 경로 지정
#if PROJECT_D_QA // 자동 시험 환경 구분
            folder = Path.Combine(Application.persistentDataPath, "QA", Environment.GetEnvironmentVariable("PROJECT_D_PROFILE") ?? "default"); // 시험 프로필별 저장 경로 지정
#endif // 환경별 저장 경로 확정
            store = new CampaignStore(folder); // 캠페인 저장소 생성
            data = null; // 이전 실행 기록 초기화
            dirty = false; // 미저장 표시 해제
            recovered = 0; // 복원 번호 초기화
            Application.quitting -= OnQuit; // 중복 종료 이벤트 해제
            Application.quitting += OnQuit; // 종료 전 저장 이벤트 등록
        }
        public static bool NewGame() // 새 캠페인으로 전환
        {
            if (!store.TryNew(out var fresh)) return false; // 초기 저장 실패 시 기존 기록 유지
            data = fresh; // 새 로비 기록 적용
            recovered = 0; // 이전 복원 안내 초기화
            dirty = false; // 저장 완료 상태 반영
            return true; // 새 게임 생성 성공 반환
        }
        public static bool Resume() // 기존 캠페인 이어하기
        {
            if (dirty) return Flush(); // 미저장 결과 우선 반영
            if (!store.TryLoad(out var saved, out recovered)) return false; // 불러오기 실패 시 진입 보류
            data = saved; // 저장된 로비 기록 복원
            return true; // 복원 성공 반환
        }
        public static bool Record(bool won, int wave) // 전투 결과 누적과 저장
        {
            if (data == null) return false; // 캠페인 없는 단독 전투 제외
            data.attempts++; // 훈련 횟수 증가
            if (won) data.victories++; // 승리 횟수 증가
            data.bestWave = Math.Max(data.bestWave, wave); // 최고 도달 웨이브 갱신
            dirty = true; // 저장 필요 상태 표시
            return Flush(); // 판정 직후 전적 저장
        }
        static void OnQuit() => Flush(); // 종료 전 미저장 기록 반영
        static bool Flush() // 미저장 전적 저장 시도
        {
            if (dirty && store.TrySave(data)) dirty = false; // 저장 성공 시 재시도 표시 해제
            return !dirty; // 저장 완료 여부 반환
        }
#if PROJECT_D_QA // 검증용 프로필만 재조회
        internal static bool MatchesDisk() // 활성 기록과 로비 상태 비교
        {
            if (data == null || dirty || !File.Exists(store.ActivePath)) return false; // 미저장 상태 제외
            string expected = JsonUtility.ToJson(data); // 현재 지휘부 정보
            return data.checkpoint == "Lobby" && expected == File.ReadAllText(store.ActivePath); // 전적과 저장 시각까지 일치
        }
#endif // 일반 실행 파일에서 시험 코드 제외
        public static string Summary() // 캠페인 요약 문구 생성
        {
            if (data == null) return ""; // 기록이 없으면 빈 문구 반환
            if (!Flush()) return PanelUI.L("저장 실패 · 저장 공간을 확인해 주세요.", "Save failed. Check available disk space."); // 저장 실패 안내
            var stamp = new DateTime(data.savedUtcTicks, DateTimeKind.Utc).ToLocalTime(); // 저장 시각을 현지 시각으로 변환
            var note = recovered == 0 ? "" : PanelUI.L($"백업 {recovered} 복원   ", $"Backup {recovered} restored   "); // 백업 복원 안내 구성
            return PanelUI.L($"{data.attempts}전 {data.victories}승   ·   최고 웨이브 {data.bestWave}", $"{data.victories} wins / {data.attempts} battles   ·   Best wave {data.bestWave}") + $"\n{note}{stamp:yyyy.MM.dd   HH:mm}"; // 전적과 저장 시각 표시
        }
    }
}
