using System; // 채널 목록과 임시 파일 이름
using System.Collections.Generic; // 읽기 전용 채널 목록
using System.IO; // 로컬 설정 파일 입출력
using UnityEngine; // 범위 제한과 JSON 변환
using UnityEngine.Audio; // 믹서 음량 제어

namespace ProjectD // 게임 공통 소리 설정
{
    public enum AudioChannel // 파일과 화면에 공통인 채널 순서
    {
        Master = 0, // 모든 채널의 최종 출력
        Music = 1, // 메뉴와 전투 배경음악
        SFX = 2, // 공격과 피격 등의 효과음
        Voice = 3, // 대사와 전투 음성
        UI = 4, // 버튼과 메뉴 알림
        Ambient = 5 // 전장 환경음
    }

    [Serializable] // 설정 데이터 직렬화
    public sealed class AudioLevels // 진행 기록과 분리된 음량 설정
    {
        public static readonly IReadOnlyList<AudioChannel> Channels = Array.AsReadOnly((AudioChannel[])Enum.GetValues(typeof(AudioChannel))); // 표시와 적용에 공통인 순서
        [SerializeField] int version = 1; // 설정 형식 버전
        [SerializeField] int[] audio = { 80, 100, 100, 100, 100, 100 }; // 전체와 하위 채널의 추천 음량

        public int this[AudioChannel channel] // 정수 백분율로 음량 관리
        {
            get => audio[(int)channel]; // 현재 채널의 백분율
            set => audio[(int)channel] = Mathf.Clamp(value, 0, 100); // 허용 범위 제한
        }

        public float Decibels(AudioChannel channel) // 저장 음량을 믹서 단위로 변환
        {
            int percent = this[channel]; // 선택한 채널의 음량
            return percent == 0 ? -80f : 20f * Mathf.Log10(percent / 100f); // 음소거에서 로그 계산 제외
        }

        public void ApplyTo(AudioMixer mixer, AudioChannel channel) // 플레이 중 믹서 감쇠 적용
        {
            string parameter = channel + "Volume"; // 노출된 음량 이름
            float db = Decibels(channel); // 채널별 감쇠량
            if (!mixer.SetFloat(parameter, db)) throw new InvalidOperationException($"믹서 음량 적용 실패 {parameter}"); // 노출 누락 또는 스냅샷 편집 충돌
#if PROJECT_D_QA // 플레이어의 실제 오디오 출력 경로 검사
            if (!mixer.GetFloat(parameter, out float actual) || Mathf.Abs(actual - db) >= .001f) throw new InvalidOperationException($"믹서 음량 불일치 {parameter}"); // 런타임 쓰기와 읽기 대조
            Debug.Log($"AUDIO_RUNTIME_OK {parameter} {this[channel]}% {actual} dB"); // 장면 진입과 조절 시 실제 반영 수치
#endif // 일반 실행의 검사 비용 제외
        }

        public static AudioLevels Load(string path) // 마지막으로 확정한 음량 복원
        {
            if (!File.Exists(path)) return new AudioLevels(); // 첫 실행 시 추천값 사용
            try // 설정 오류 시에도 게임 진입 허용
            {
                var saved = JsonUtility.FromJson<AudioLevels>(File.ReadAllText(path)); // 검증 대상인 활성 파일 로드
                if (saved == null || saved.version != 1 || saved.audio?.Length != Channels.Count) throw new InvalidDataException(); // 형식 및 채널 수 검사
                for (int i = 0; i < saved.audio.Length; i++) saved.audio[i] = Mathf.Clamp(saved.audio[i], 0, 100); // 채널별 범위 보정
                return saved; // 검증한 음량 반환
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) // 파일과 JSON 오류 처리
            {
                Debug.LogWarning("소리 설정 불러오기 실패 " + error.GetType().Name); // 개인 경로를 제외한 오류 기록
                return new AudioLevels(); // 원본 변경 없이 기본값 사용
            }
        }

        public bool TrySave(string path) // 검증된 파일로 설정 교체
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp"; // 저장 시마다 고유한 임시 이름
            try // 교체 실패 시 이전 설정 보존
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)); // 첫 저장 시 설정 폴더 생성
                if (File.Exists(path) && HasNewerVersion(path)) return false; // 최신 빌드의 다른 설정 보호
                string json = JsonUtility.ToJson(this); // 여섯 음량의 일괄 변환
                File.WriteAllText(temp, json); // 기존 파일과 분리된 임시 기록
                if (File.ReadAllText(temp) != json) return false; // 쓰기 결과 대조
                if (File.Exists(path)) File.Replace(temp, path, null); // 같은 디스크 안에서 기존 설정 교체
                else File.Move(temp, path); // 첫 저장본 활성화
                return true; // 설정 반영 성공
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) // 읽기 전용 폴더 등 저장 실패 처리
            {
                Debug.LogWarning("소리 설정 저장 실패 " + error.GetType().Name); // 경로를 제외한 원인 기록
                return false; // 재시도와 취소 허용
            }
            finally // 이번 저장의 임시본 정리
            {
                try // 임시본 삭제 오류와 저장 결과 분리
                {
                    if (File.Exists(temp)) File.Delete(temp); // 미반영 파일 제거
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) // 잠긴 임시 파일 정리 예외
                {
                    Debug.LogWarning("소리 설정 임시 파일 정리 실패 " + error.GetType().Name); // 정리 실패 이유 기록
                }
            }
        }

        static bool HasNewerVersion(string path) // 상위 버전과 손상된 파일 구분
        {
            try // 현재 파일의 형식 확인
            {
                return JsonUtility.FromJson<AudioLevels>(File.ReadAllText(path))?.version > 1; // 새 버전 덮어쓰기 차단
            }
            catch (ArgumentException) // 잘못된 JSON 처리
            {
                return false; // 손상된 설정 교체 허용
            }
        }
    }
}
