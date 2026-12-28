using System; // 저장 시각과 고유 식별자 사용
using System.Collections.Generic; // 저장 기록 목록 사용
using System.IO; // 파일 입출력 기능 사용
using System.Text; // 문자 인코딩 기능 사용
using UnityEngine; // 유니티 JSON 변환 기능 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    [Serializable] // 캠페인 데이터 직렬화
    public sealed class CampaignData // 로비 복귀용 캠페인 기록
    {
        public int version = CampaignStore.CurrentVersion; // 저장 형식 버전
        public string checkpoint = "Lobby"; // 게임 재개 장면
        public int victories; // 누적 승리 횟수
        public int attempts; // 누적 훈련 횟수
        public int bestWave; // 최고 도달 웨이브
        public long savedUtcTicks; // 마지막 저장 시각의 UTC 틱 값

        internal CampaignData Copy() => (CampaignData)MemberwiseClone(); // 저장 전 기록 복사
    }

    public sealed class CampaignStore // 캠페인 원본과 백업 관리
    {
        internal const int CurrentVersion = 1; // 현재 지원 버전
        readonly string[] paths = new string[4]; // 활성 기록과 백업 세 개의 경로
        public string ActivePath => paths[0]; // 활성 파일 경로 조회
        public bool Exists => Array.Exists(paths, File.Exists); // 원본과 백업의 존재 여부 확인
        public string LastError { get; private set; } = ""; // 최근 작업의 오류 메시지

        [Serializable] // 버전 정보 직렬화
        sealed class Header // 저장 형식 확인용 헤더
        {
            public long version = -1; // 누락 판별용 버전 초기값
        }

        public CampaignStore(string directory) // 저장 폴더별 파일 경로 설정
        {
            paths[0] = Path.Combine(directory, "campaign.json"); // 활성 파일 경로 지정
            for (int i = 1; i < paths.Length; i++) // 복구 순서대로 백업 번호 순회
            {
                paths[i] = Path.Combine(directory, $"campaign.{i}.json"); // 번호별 백업 경로 지정
            }
        }

        public bool TryLoad(out CampaignData data, out int backupNumber) // 최신 유효 기록 불러오기
        {
            data = null; // 출력 기록 초기화
            backupNumber = 0; // 복원 번호 초기화
            LastError = ""; // 이전 오류 초기화
            try // 저장 파일 조회 시도
            {
                for (int i = 0; i < paths.Length; i++) // 최신순으로 저장 경로 순회
                {
                    CampaignData candidate = Read(paths[i]); // 후보 기록 읽기와 검증
                    if (candidate == null) continue; // 누락되거나 손상된 기록 제외
                    if (i > 0) Publish(new[] { candidate }, 0); // 백업으로 활성 파일 복원
                    data = candidate; // 검증된 기록 전달
                    backupNumber = i; // 사용한 백업 번호 전달
                    return true; // 불러오기 성공 반환
                }
                LastError = Exists ? "복구 가능한 캠페인이 없습니다." : "캠페인 기록이 없습니다."; // 기록 유무에 따른 오류 안내
                return false; // 복구 가능한 기록 부재 처리
            }
            catch (Exception error) when (IsStorageError(error)) // 저장소 접근 및 형식 오류 처리
            {
                LastError = error.Message; // 불러오기 오류 메시지 저장
                return false; // 불러오기 실패 반환
            }
        }

        public bool TryNew(out CampaignData data) // 새 캠페인 생성
        {
            var fresh = new CampaignData(); // 빈 전적의 로비 기록 생성
            data = Commit(fresh, true) ? fresh : null; // 초기 저장 성공 시 새 기록 전달
            return data != null; // 새 캠페인 생성 결과 반환
        }

        public bool TrySave(CampaignData data) => Commit(data, false); // 기존 기록 백업 후 저장

        bool Commit(CampaignData data, bool reset) // 캠페인 저장과 초기화 처리
        {
            LastError = ""; // 이전 저장 오류 초기화
            try // 기록 검증과 저장 시도
            {
                if (!ValidRecord(data)) throw new InvalidDataException("캠페인의 버전, 장면 또는 전적이 잘못되었습니다."); // 저장 형식과 전적 검증
                var next = data.Copy(); // 저장용 데이터 복사
                next.savedUtcTicks = DateTime.UtcNow.Ticks; // 현재 UTC 시각 기록
                var records = new List<CampaignData> { next }; // 새 기록을 목록 첫 칸에 배치
                for (int i = 0; i < paths.Length; i++) // 교체할 모든 저장 경로 순회
                {
                    CampaignData old = Read(paths[i]); // 기존 파일의 버전과 내용 확인
                    if (reset) continue; // 초기화 시 기존 전적 제외
                    if (i == 0 && old == null && Exists) throw new InvalidDataException("기존 캠페인을 먼저 복구해야 합니다."); // 미복구 기록 덮어쓰기 차단
                    if (old == null || records.Count == paths.Length) continue; // 유효한 백업 세 개로 제한
                    if (records.Count > 1 && JsonUtility.ToJson(records[records.Count - 1]) == JsonUtility.ToJson(old)) continue; // 연속된 동일 기록 제외
                    records.Add(old); // 과거 기록을 최신순으로 추가
                }
                Publish(records, paths.Length - 1); // 백업부터 저장 파일 교체
                data.savedUtcTicks = next.savedUtcTicks; // 저장 성공 시 원본 시각 갱신
                return true; // 저장 성공 반환
            }
            catch (Exception error) when (IsStorageError(error)) // 저장소 오류 처리
            {
                LastError = error.Message; // 저장 오류 메시지 기록
                return false; // 저장 실패 반환
            }
        }

        static bool ValidRecord(CampaignData data) // 캠페인 기록 유효성 검사
        {
            if (data == null || data.version != CurrentVersion || data.checkpoint != "Lobby") return false; // 지원 버전과 로비 위치 확인
            if (data.victories < 0 || data.victories > data.attempts) return false; // 승리 횟수 범위 검사
            return data.attempts == 0 ? data.bestWave == 0 : data.bestWave > 0; // 도전 횟수와 최고 웨이브 대조
        }

        static CampaignData Read(string path) // 저장 파일 읽기와 검증
        {
            string json; // 검증용 JSON 원문
            try // 파일 접근 시도
            {
                json = File.ReadAllText(path); // 저장 파일 원문 읽기
            }
            catch (FileNotFoundException) // 파일 부재 처리
            {
                return null; // 빈 기록 반환
            }
            catch (DirectoryNotFoundException) // 저장 폴더 부재 처리
            {
                return null; // 폴더 생성 없이 빈 기록 반환
            }
            if (string.IsNullOrWhiteSpace(json)) return null; // 빈 파일 제외
            try // JSON 해석 시도
            {
                var header = JsonUtility.FromJson<Header>(json); // 헤더에서 버전 우선 확인
                if (header == null || header.version < CurrentVersion) return null; // 누락된 버전과 구버전 제외
                if (header.version > CurrentVersion) throw new NotSupportedException("더 최신 버전의 캠페인은 변경할 수 없습니다."); // 상위 버전 덮어쓰기 차단
                var data = new CampaignData { checkpoint = "", attempts = -1, victories = -1, bestWave = -1 }; // 필수 항목 누락 판별값 설정
                JsonUtility.FromJsonOverwrite(json, data); // 파일에 있는 값만 반영
                if (data.savedUtcTicks <= 0 || data.savedUtcTicks > DateTime.MaxValue.Ticks) return null; // 저장 시각 범위 검사
                return ValidRecord(data) ? data : null; // 유효한 기록만 반환
            }
            catch (ArgumentException) // JSON 구문 오류 처리
            {
                return null; // 손상된 기록 제외
            }
        }

        void Publish(IReadOnlyList<CampaignData> records, int last) // 임시 파일 검증과 원본 교체
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ActivePath)); // 저장 폴더 준비
            string suffix = "." + Guid.NewGuid().ToString("N"); // 임시 파일용 고유 접미사 생성
            int changed = last + 1; // 교체 범위 초기화
            try // 검증 후 파일 교체 시도
            {
                for (int i = 0; i < records.Count; i++) // 활성 기록과 백업 순회
                {
                    string temp = paths[i] + suffix + ".tmp"; // 임시 저장 경로 지정
                    string json = JsonUtility.ToJson(records[i]); // 기록을 JSON으로 변환
                    byte[] bytes = Encoding.UTF8.GetBytes(json); // UTF-8 바이트로 변환
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) // 쓰기 전용 임시 파일 생성
                    {
                        stream.Write(bytes, 0, bytes.Length); // JSON 바이트 전체 기록
                        stream.Flush(true); // 디스크 쓰기 완료
                    }
                    var verified = Read(temp); // 임시 파일 다시 읽기
                    if (verified == null || JsonUtility.ToJson(verified) != json) throw new InvalidDataException("임시 저장 파일 검증에 실패했습니다."); // 원본과 임시 기록 대조
                }
                for (int i = last; i >= 0; i--) // 오래된 백업부터 역순 교체
                {
                    string path = paths[i]; // 교체 대상 경로 조회
                    string old = path + suffix + ".old"; // 복구용 원본 경로 지정
                    string temp = path + suffix + ".tmp"; // 검증된 임시 파일 선택
                    if (i >= records.Count) // 비울 슬롯 확인
                    {
                        if (File.Exists(path)) File.Move(path, old); // 기존 파일 임시 보관
                    }
                    else if (File.Exists(path)) File.Replace(temp, path, old); // 원본 보존 후 새 파일로 교체
                    else File.Move(temp, path); // 빈 슬롯으로 새 파일 이동
                    changed = i; // 교체 완료 범위 갱신
                }
            }
            catch // 교체 실패 시 복구 처리
            {
                for (int i = changed; i <= last; i++) // 변경한 슬롯 역순 순회
                {
                    string old = paths[i] + suffix + ".old"; // 교체 전 원본 경로 조회
                    if (!File.Exists(old)) File.Delete(paths[i]); // 원래 비어 있던 슬롯 복구
                    else if (File.Exists(paths[i])) File.Replace(old, paths[i], null); // 교체된 파일을 원본으로 복원
                    else File.Move(old, paths[i]); // 빈 슬롯에 원본 반환
                }
                throw; // 호출자에게 예외 전달
            }
            finally // 작업 후 임시 파일 정리
            {
                for (int i = 0; i <= last; i++) // 교체 대상 슬롯 순회
                {
                    RemoveTemp(paths[i] + suffix + ".tmp"); // 남은 임시 파일 삭제
                    if (changed == 0) RemoveTemp(paths[i] + suffix + ".old"); // 전체 교체 성공 시 이전 파일 삭제
                }
            }
        }

        static void RemoveTemp(string path) // 임시 파일 삭제 오류 관리
        {
            try // 임시 파일 삭제 시도
            {
                File.Delete(path); // 지정한 임시 파일 삭제
            }
            catch (Exception error) when (IsStorageError(error)) // 임시 파일 접근 오류 처리
            {
                Debug.LogWarning("캠페인 임시 파일 정리 실패 " + error.GetType().Name); // 경로를 제외한 오류 유형 기록
            }
        }

        static bool IsStorageError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException; // 저장소 관련 오류 판별
    }
}
