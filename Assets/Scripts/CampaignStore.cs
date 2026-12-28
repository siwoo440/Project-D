using System; // 기록 시각과 파일별 임시 이름을 만든다.
using System.Collections.Generic; // 최신순으로 정상 기록을 모은다.
using System.IO; // 캠페인 파일을 읽고 같은 폴더 안에서 교체한다.
using System.Text; // 저장 파일을 UTF-8로 기록한다.
using UnityEngine; // 훈련 데이터와 같은 JSON 직렬화 방식을 사용한다.

namespace ProjectD // 훈련 캠페인 저장 코드를 구분한다.
{
    [Serializable] // 로비로 돌아올 때 필요한 값만 JSON에 포함한다.
    public sealed class CampaignData // 전투 중인 개체와 설정은 캠페인에 보관하지 않는다.
    {
        public int version = CampaignStore.CurrentVersion; // 이 기록에 적용할 형식 버전을 구분한다.
        public string checkpoint = "Lobby"; // 재실행 시 진입할 장면을 기록한다.
        public int victories; // 훈련 승리 횟수를 누적한다.
        public int attempts; // 승패가 정해진 훈련 횟수를 누적한다.
        public int bestWave; // 지금까지 도달한 가장 높은 웨이브 번호를 보관한다.
        public long savedUtcTicks; // 마지막으로 저장에 성공한 UTC 시각을 기록한다.

        internal CampaignData Copy() => (CampaignData)MemberwiseClone(); // 기록 시각을 갱신하기 전에 값만 독립적으로 복사한다.
    }

    public sealed class CampaignStore // 로컬 캠페인 하나와 이전 정상 기록 세 개를 관리한다.
    {
        internal const int CurrentVersion = 1; // 훈련 시제품에서 해석할 수 있는 저장 형식을 지정한다.
        readonly string[] paths = new string[4]; // 0번 활성 파일 뒤에 최신순 백업을 배치한다.
        public string ActivePath => paths[0]; // 현재 캠페인 파일의 위치를 제공한다.
        public bool Exists => Array.Exists(paths, File.Exists); // 손상된 파일과 단독 백업도 기존 캠페인으로 인식한다.
        public string LastError { get; private set; } = ""; // 가장 최근 작업의 실패 원인을 진단용으로 제공한다.

        [Serializable] // 더 새 형식의 필드가 바뀌어도 버전만 먼저 읽는다.
        sealed class Header // 알 수 없는 버전을 일반 손상과 구별한다.
        {
            public long version = -1; // 버전 필드가 빠진 경우를 구분한다.
        }

        public CampaignStore(string directory) // 게임과 검사 도구가 서로 다른 저장 폴더를 지정할 수 있게 한다.
        {
            paths[0] = Path.Combine(directory, "campaign.json"); // 활성 파일의 이름을 고정한다.
            for (int i = 1; i < paths.Length; i++) // 복구 우선순위와 백업 번호를 일치시킨다.
            {
                paths[i] = Path.Combine(directory, $"campaign.{i}.json"); // 이전 기록을 별도 파일로 관리한다.
            }
        }

        public bool TryLoad(out CampaignData data, out int backupNumber) // 활성 기록부터 순서대로 검사하고 필요한 경우에만 복구한다.
        {
            data = null; // 실패한 호출에서 사용할 수 없는 기록이 전달되지 않게 한다.
            backupNumber = 0; // 정상 조회에는 복구 표시가 필요하지 않다.
            LastError = ""; // 이전 요청의 오류를 지운다.
            try // 파일 접근 실패와 기록 손상을 구별한다.
            {
                for (int i = 0; i < paths.Length; i++) // 최신 파일부터 과거 기록까지 살핀다.
                {
                    CampaignData candidate = Read(paths[i]); // 지원하는 버전과 필수 기록을 검사한다.
                    if (candidate == null) continue; // 없거나 손상된 기록만 건너뛴다.
                    if (i > 0) Publish(new[] { candidate }, 0); // 유효한 백업은 그대로 두고 활성 파일만 복원한다.
                    data = candidate; // 복원까지 성공한 기록을 전달한다.
                    backupNumber = i; // 어느 백업을 사용했는지 화면에 알린다.
                    return true; // 더 오래된 백업의 검사는 생략한다.
                }
                LastError = Exists ? "복구 가능한 캠페인이 없습니다." : "캠페인 기록이 없습니다."; // 신규 사용자와 전체 손상을 구분한다.
                return false; // 사용자 확인 없이 새 기록을 만들지 않는다.
            }
            catch (Exception error) when (IsStorageError(error)) // 접근 불가나 새 버전은 복구 대상으로 건너뛰지 않는다.
            {
                LastError = error.Message; // 호출자가 실패 원인을 확인할 수 있게 한다.
                return false; // 이번에는 캠페인 진입을 보류한다.
            }
        }

        public bool TryNew(out CampaignData data) // 기존 기록이 있으면 화면에서 새 게임을 확인한 뒤에만 호출한다.
        {
            var fresh = new CampaignData(); // 초기 로비와 비어 있는 전적을 준비한다.
            data = Commit(fresh, true) ? fresh : null; // 디스크 초기화가 성공한 경우에만 새 기록을 넘긴다.
            return data != null; // 호출자가 로비 진입 여부를 결정할 수 있게 한다.
        }

        public bool TrySave(CampaignData data) => Commit(data, false); // 기존 정상 기록을 백업한 뒤 로비 상태를 저장한다.

        bool Commit(CampaignData data, bool reset) // 새 게임과 일반 저장에 같은 검증 절차를 적용한다.
        {
            LastError = ""; // 이전 오류가 이번 결과에 남지 않게 한다.
            try // 파일을 쓰기 전에 모든 교체 대상의 버전부터 확인한다.
            {
                if (!ValidRecord(data)) throw new InvalidDataException("캠페인의 버전, 장면 또는 전적이 잘못되었습니다."); // 불가능한 전적과 전투 중간 저장을 차단한다.
                var next = data.Copy(); // 저장에 실패해도 전달받은 객체의 시각을 보존한다.
                next.savedUtcTicks = DateTime.UtcNow.Ticks; // 검증용 파일에 기록할 시각을 정한다.
                var records = new List<CampaignData> { next }; // 첫 번째 위치에 새 활성 기록을 둔다.
                for (int i = 0; i < paths.Length; i++) // 초기화나 백업 밀어내기로 사라질 파일도 검사한다.
                {
                    CampaignData old = Read(paths[i]); // 해석할 수 없는 미래 버전이면 모든 변경을 취소한다.
                    if (reset) continue; // 새 게임에서는 기존 기록을 이어받지 않는다.
                    if (i == 0 && old == null && Exists) throw new InvalidDataException("기존 캠페인을 먼저 복구해야 합니다."); // 손상된 기록 위에 일반 저장하지 않는다.
                    if (old == null || records.Count == paths.Length) continue; // 정상 파일 중 최근 세 개만 남긴다.
                    if (records.Count > 1 && JsonUtility.ToJson(records[records.Count - 1]) == JsonUtility.ToJson(old)) continue; // 시각이 같아도 전적이 다른 경우를 제외하고 복구한 기록의 중복만 제거한다.
                    records.Add(old); // 검증을 통과한 과거 기록을 최신순으로 보관한다.
                }
                Publish(records, paths.Length - 1); // 검증된 임시 파일로 백업부터 교체한다.
                data.savedUtcTicks = next.savedUtcTicks; // 저장 완료 후에만 호출자의 시각을 갱신한다.
                return true; // 로비 기록과 백업이 모두 반영됐음을 알린다.
            }
            catch (Exception error) when (IsStorageError(error)) // 저장 불가 상태를 호출자에게 전달한다.
            {
                LastError = error.Message; // 재시도나 장애 진단에 필요한 정보를 남긴다.
                return false; // 저장 성공 안내를 표시하지 않게 한다.
            }
        }

        static bool ValidRecord(CampaignData data) // 웨이브 수가 변경되어도 과거의 정상 전적을 인정한다.
        {
            if (data == null || data.version != CurrentVersion || data.checkpoint != "Lobby") return false; // 지원 형식과 재개 위치를 확인한다.
            if (data.victories < 0 || data.victories > data.attempts) return false; // 음수 시도와 승리 횟수 역전을 거부한다.
            return data.attempts == 0 ? data.bestWave == 0 : data.bestWave > 0; // 미도전과 도전 후의 최고 웨이브를 구별한다.
        }

        static CampaignData Read(string path) // 없는 파일과 손상은 건너뛰고 접근 오류와 미래 버전은 보존한다.
        {
            string json; // 실제로 읽은 원본을 두 단계 검사에 공유한다.
            try // 접근 권한이 없는 파일을 빈 슬롯으로 처리하지 않는다.
            {
                json = File.ReadAllText(path); // 디스크의 원본을 변경 없이 읽는다.
            }
            catch (FileNotFoundException) // 아직 채워지지 않은 파일을 구분한다.
            {
                return null; // 다음 후보를 확인한다.
            }
            catch (DirectoryNotFoundException) // 처음 실행한 캠페인 폴더를 허용한다.
            {
                return null; // 읽기만으로 폴더를 만들지 않는다.
            }
            if (string.IsNullOrWhiteSpace(json)) return null; // 비어 있는 파일은 복구 대상으로 분류한다.
            try // JSON 구문 오류만 데이터 손상으로 분류한다.
            {
                var header = JsonUtility.FromJson<Header>(json); // 나머지 필드가 변경됐더라도 버전을 우선 확인한다.
                if (header == null || header.version < CurrentVersion) return null; // 버전 누락과 지원하지 않는 과거 기록을 제외한다.
                if (header.version > CurrentVersion) throw new NotSupportedException("더 최신 버전의 캠페인은 변경할 수 없습니다."); // 구버전이 새 형식의 데이터를 덮어쓰지 않게 한다.
                var data = new CampaignData { checkpoint = "", attempts = -1, victories = -1, bestWave = -1 }; // 필수 항목의 누락을 정상적인 0회 기록과 구별한다.
                JsonUtility.FromJsonOverwrite(json, data); // 실제 파일에 있는 값만 검사 객체에 반영한다.
                if (data.savedUtcTicks <= 0 || data.savedUtcTicks > DateTime.MaxValue.Ticks) return null; // 시각 누락과 표현 범위를 벗어난 값을 거부한다.
                return ValidRecord(data) ? data : null; // 로비로 안전하게 돌아갈 수 있는 기록만 제공한다.
            }
            catch (ArgumentException) // 구문이 잘못됐거나 쓰다 만 JSON을 처리한다.
            {
                return null; // 호출자가 다음 백업을 찾을 수 있게 한다.
            }
        }

        void Publish(IReadOnlyList<CampaignData> records, int last) // 같은 폴더에서 임시본을 검증한 뒤 활성 파일을 마지막에 교체한다.
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ActivePath)); // 첫 저장에서만 필요한 폴더를 준비한다.
            string suffix = "." + Guid.NewGuid().ToString("N"); // 이전 실행의 임시 파일과 이름이 겹치지 않게 한다.
            int changed = last + 1; // 교체를 마친 슬롯만 되돌리도록 위치를 기록한다.
            try // 기존 파일을 변경하기 전에 새 파일을 모두 검사한다.
            {
                for (int i = 0; i < records.Count; i++) // 활성 기록과 유지할 백업을 준비한다.
                {
                    string temp = paths[i] + suffix + ".tmp"; // 같은 디스크에서 교체할 임시 경로를 정한다.
                    string json = JsonUtility.ToJson(records[i]); // 전투 개체를 제외한 저장 형식으로 변환한다.
                    byte[] bytes = Encoding.UTF8.GetBytes(json); // UTF-8 바이트로 기록한다.
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) // 기존 파일과 겹치면 쓰지 않는다.
                    {
                        stream.Write(bytes, 0, bytes.Length); // 완성된 JSON을 한 번에 기록한다.
                        stream.Flush(true); // 디스크에 쓰기가 끝난 뒤 검증한다.
                    }
                    var verified = Read(temp); // 불러오기와 동일한 방식으로 다시 읽는다.
                    if (verified == null || JsonUtility.ToJson(verified) != json) throw new InvalidDataException("임시 저장 파일 검증에 실패했습니다."); // 값이 하나라도 다르면 교체를 중단한다.
                }
                for (int i = last; i >= 0; i--) // 오래된 백업부터 교체하고 활성 기록은 가장 나중에 반영한다.
                {
                    string path = paths[i]; // 실제로 변경할 캠페인 경로를 가져온다.
                    string old = path + suffix + ".old"; // 교체 실패 시 원래 파일을 되돌릴 위치를 지정한다.
                    string temp = path + suffix + ".tmp"; // 검증을 마친 새 파일을 선택한다.
                    if (i >= records.Count) // 초기화하거나 정상 백업이 부족한 경우를 처리한다.
                    {
                        if (File.Exists(path)) File.Move(path, old); // 교체가 확정될 때까지 사라질 기록을 보존한다.
                    }
                    else if (File.Exists(path)) File.Replace(temp, path, old); // 원본을 잘라 쓰지 않고 검증한 파일과 교체한다.
                    else File.Move(temp, path); // 빈 슬롯은 같은 폴더 안에서 이름만 바꾼다.
                    changed = i; // 교체가 완료된 범위를 갱신한다.
                }
            }
            catch // 활성 파일을 반영하지 못하면 이전 백업 순서도 복원한다.
            {
                for (int i = changed; i <= last; i++) // 반영된 슬롯을 역순으로 되돌린다.
                {
                    string old = paths[i] + suffix + ".old"; // 해당 슬롯의 교체 전 기록을 찾는다.
                    if (!File.Exists(old)) File.Delete(paths[i]); // 원래 비어 있던 슬롯을 비운다.
                    else if (File.Exists(paths[i])) File.Replace(old, paths[i], null); // 이미 바뀐 파일을 이전 상태로 교체한다.
                    else File.Move(old, paths[i]); // 비워 둔 슬롯에는 원래 파일을 가져온다.
                }
                throw; // 실패 원인을 저장 또는 불러오기 호출자에게 전달한다.
            }
            finally // 이번 실행에서 만든 임시본만 정리한다.
            {
                for (int i = 0; i <= last; i++) // 다른 폴더와 사용자 설정 파일은 건드리지 않는다.
                {
                    RemoveTemp(paths[i] + suffix + ".tmp"); // 교체되지 않은 임시본을 정리한다.
                    if (changed == 0) RemoveTemp(paths[i] + suffix + ".old"); // 전체 교체가 성공한 경우에만 이전 파일을 버린다.
                }
            }
        }

        static void RemoveTemp(string path) // 임시 파일 정리 실패가 이미 확정된 저장 결과를 바꾸지 않도록 한다.
        {
            try // 이번 작업의 임시 파일 하나만 삭제한다.
            {
                File.Delete(path); // 교체 후 남은 임시 파일을 제거한다.
            }
            catch (Exception error) when (IsStorageError(error)) // 접근이 막힌 임시 파일은 다음 저장 후보에서 제외된다.
            {
                Debug.LogWarning("캠페인 임시 파일 정리 실패 " + error.GetType().Name); // 개인 경로를 제외한 오류 종류만 기록한다.
            }
        }

        static bool IsStorageError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException; // 파일과 기록 형식의 오류만 사용자에게 반환한다.
    }
}
