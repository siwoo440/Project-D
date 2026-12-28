#if PROJECT_D_QA // 시험 빌드 전용
using System.Collections; // 화면 갱신 대기
using System.Linq; // 채널별 항목 조회
using UnityEngine; // 장면 유지 객체 검사
using UnityEngine.UI; // 실제 슬라이더 조절

namespace ProjectD // 훈련 실행 검증
{
    public sealed partial class TrainingJourney // 장면 전환 중 음량 검사
    {
        AudioSource music; // 배경음 재생기 참조
        IEnumerator SoundSettings() // 저장과 재실행 후 값 대조
        {
            var sound = SingleActive<AudioManager>(); // 단일 관리자 확인
            music = sound.GetComponents<AudioSource>().Single(s => s.outputAudioMixerGroup.name == "Music"); // 실제 음악 채널 조회
            Require(music.loop, "음악 반복 설정 누락"); // 배경음 유지 조건
            Click(L("소리 설정", "Audio settings")); // 설정 창 열기
            yield return null; // 슬라이더 초기화 대기
            scope = scope.Find("Audio Settings"); // 팝업 내부 조작
            var sliders = scope.GetComponentsInChildren<Slider>(); // 6채널 조절기 조회
            Require(sliders.Length == 6, "음량 조절기 개수 불일치"); // 누락 채널 확인
            foreach (var channel in AudioLevels.Channels) // 전체 및 개별 음량
            {
                int test = 69 + 4 * (int)channel; // 채널별 고유 시험값
                var slider = sliders.Single(v => v.name == channel.ToString()); // 설정 항목 대응
                if (journey != "intro") Require(sound.Volume(channel) == test && slider.value == test, "음량 복원 실패 " + channel); // 재실행 후 설정 복원
                slider.value = journey == "intro" ? test : 0; // 첫 실행에서 설정하고 재실행에서 음소거 시험
                Require(sound.Volume(channel) == (int)slider.value, "음량 반영 실패 " + channel); // 저장 전 미리 듣기 확인
            }
            yield return null; // 막대와 수치 갱신
            Capture("audio", scope.GetComponentInParent<Canvas>()); // 설정 화면 보존
            yield return null; // 원래 캔버스 복귀
            Click(journey == "intro" ? L("적용", "Apply") : Words.Cancel); // 적용과 취소 경로 분리
            yield return WaitForScreen("MainMenu"); // 팝업 종료 확인
            foreach (var channel in AudioLevels.Channels) Require(sound.Volume(channel) == 69 + 4 * (int)channel, "음량 취소 실패 " + channel); // 임시값 복원 확인
            Debug.Log("JOURNEY_AUDIO_OK " + journey); // 실기기 설정 검사 통과
        }
    }
}
#endif // 검증 코드 분리
