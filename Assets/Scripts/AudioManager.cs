using System; // 검증 프로필과 오류 유형
using System.IO; // 운영체제별 저장 경로 조합
using UnityEngine; // 장면 전환에 유지되는 소리 재생 객체
using UnityEngine.Audio; // 전체와 하위 채널의 믹서 연결

namespace ProjectD // 게임의 공통 오디오 관리
{
    public sealed class AudioManager : MonoBehaviour // 모든 장면이 공유하는 재생기와 음량 설정
    {
        public static AudioManager Instance { get; private set; } // 현재 실행에서 활성화된 관리자
        readonly AudioSource[] sources = new AudioSource[AudioLevels.Channels.Count]; // 전체를 제외한 다섯 채널의 재생기
        AudioMixer mixer; // 전체 출력 아래로 묶인 채널별 믹서
        AudioLevels levels; // 미리 듣기를 포함한 현재 음량
        string settingsPath; // 캠페인 진행과 분리된 로컬 설정 경로

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 장면의 재생 요청에 앞선 초기화
        static void Boot() // 실행당 관리자 한 개 생성
        {
            if (!Instance) new GameObject("AudioManager").AddComponent<AudioManager>(); // 중복 진입 방지
        }

        void Awake() // 재생기와 출력 경로 준비
        {
            if (Instance && Instance != this) // 장면에 관리자를 추가 배치한 경우
            {
                Destroy(this); // 기존 재생을 유지하고 중복 컴포넌트만 제거
                return; // 중복 음원 생성 차단
            }
            Instance = this; // 장면 사이에 사용할 공통 참조
            DontDestroyOnLoad(gameObject); // 장면을 바꿔도 재생 위치와 반복 상태 유지
            string folder = Path.Combine(Application.persistentDataPath, "Training"); // 실제 사용자의 설정 폴더
#if PROJECT_D_QA // 검증 프로필 전용 경로
            folder = Path.Combine(Application.persistentDataPath, "QA", Environment.GetEnvironmentVariable("PROJECT_D_PROFILE") ?? "default"); // 시험과 일반 플레이 분리
#endif // 선택한 프로필 경로 사용
            settingsPath = Path.Combine(folder, "settings.json"); // 새 게임에도 유지할 설정 파일
            levels = AudioLevels.Load(settingsPath); // 이전 실행의 확정값 복원
            mixer = Resources.Load<AudioMixer>("Audio/ProjectD"); // 빌드에 포함된 실제 믹서 로드
            if (!mixer) throw new InvalidOperationException("ProjectD 오디오 믹서 누락"); // 잘못된 리소스 경로 안내
            foreach (var channel in AudioLevels.Channels) // 하위 그룹마다 재생기 한 개 배치
            {
                if (channel == AudioChannel.Master) continue; // 하위 음량을 거치지 않는 직접 출력 차단
                var groups = mixer.FindMatchingGroups("Master/" + channel); // 전체 출력 아래의 대상 그룹 탐색
                if (groups.Length != 1) throw new InvalidOperationException($"오디오 그룹 연결 오류 {channel}"); // 누락과 중복 검사
                var source = gameObject.AddComponent<AudioSource>(); // 관리자와 수명이 같은 재생기
                source.playOnAwake = false; // 명시적인 요청만 재생
                source.outputAudioMixerGroup = groups[0]; // 채널별 감쇠와 전체 감쇠 연결
                source.loop = channel is AudioChannel.Music or AudioChannel.Ambient; // 음악과 환경음의 반복 재생
                sources[(int)channel] = source; // 재생 요청에서 재사용할 참조
            }
            UpdateMute(); // 첫 재생 전 음소거 적용
        }

        void Start() // 믹서 초기화 이후 저장 음량 반영
        {
            foreach (var channel in AudioLevels.Channels) levels.ApplyTo(mixer, channel); // 전체와 하위 채널의 노출값 설정
        }

        public int Volume(AudioChannel channel) => levels[channel]; // 현재 채널의 백분율

        public void SetVolume(AudioChannel channel, int value) // 선택한 항목만 즉시 미리 듣기
        {
            levels[channel] = value; // 정수 범위 제한
            levels.ApplyTo(mixer, channel); // 지정 그룹의 감쇠만 갱신
            UpdateMute(); // 전체와 개별 음소거 조건 재계산
        }

        void UpdateMute() // 감쇠 최솟값에서도 잔여 소리 차단
        {
            foreach (var channel in AudioLevels.Channels) // 개별 음소거 상태 보존
            {
                if (channel == AudioChannel.Master) continue; // 공통 출력을 각 재생기에 적용
                sources[(int)channel].mute = levels[AudioChannel.Master] == 0 || levels[channel] == 0; // 재생 위치를 유지하며 무음 전환
            }
        }

        public bool SaveVolumes() => levels.TrySave(settingsPath); // 사용자가 확정한 여섯 항목만 저장

        public bool Play(AudioChannel channel, AudioClip clip) // 호출자가 공급한 클립만 재생
        {
            if (!clip || channel == AudioChannel.Master) return false; // 빈 음원과 전체 채널 직접 재생 거부
            var source = sources[(int)channel]; // 지정한 채널의 기존 재생기
            if (source.loop) // 음악과 환경음의 재진입 처리
            {
                if (source.clip == clip && source.isPlaying) return true; // 같은 곡 재요청 시 재생 위치 유지
                source.clip = clip; // 새 반복 음원 지정
                source.Play(); // 변경된 음원 재생
            }
            else source.PlayOneShot(clip); // 동시 발생한 효과음과 음성 재생
            return true; // 재생 요청 수락
        }

        public void Stop(AudioChannel channel) // 지정한 소리 또는 전체 재생 중지
        {
            foreach (var item in AudioLevels.Channels) // 다섯 재생기 순회
            {
                if (item == AudioChannel.Master || channel != AudioChannel.Master && item != channel) continue; // 요청 외 채널 유지
                sources[(int)item].Stop(); // 해당 채널의 반복 및 단발 재생 중지
            }
        }
    }
}
