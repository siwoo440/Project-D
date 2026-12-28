using UnityEngine; // 음량 막대의 크기와 색상
using UnityEngine.UI; // 정수 슬라이더와 실시간 수치 표시

namespace ProjectD // 게임 공통 화면
{
    public partial class PanelUI // 공통 팝업의 단축키와 입력 차단을 공유하는 소리 설정
    {
        protected void OpenAudioSettings() // 현재 화면 위에 소리 설정 표시
        {
            if (popup || SceneFlow.Instance.Busy) return; // 전환 중이거나 다른 창이 열린 경우 중복 방지
            var manager = AudioManager.Instance; // 장면 간에 공유되는 재생 관리자
            var original = new AudioLevels(); // 취소 시 복구할 이전 음량
            var sliders = new Slider[AudioLevels.Channels.Count]; // 기본값 복원에 사용할 조절 막대
            openedFrame = Time.frameCount; // 창을 연 입력의 재사용 방지
            controls.Popup = true; // 배경의 전투 명령 차단
            var shade = Box(-2000, -2000, 5600, 4900, Hex("050B14D9")); // 초광폭 화면까지 덮는 반투명 배경
            shade.raycastTarget = true; // 뒤쪽 메뉴로 전달되는 클릭 차단
            popup = shade.gameObject; // 공통 확인·취소 처리에 연결
            popup.name = "Audio Settings"; // 팝업 식별 이름
            Transform parent = popup.transform; // 공통 버튼의 입력 허용 범위
            var panel = Box(2340, 2080, 920, 740, Ink, parent).transform; // 가상 해상도 중앙의 설정 본문
            Box(0, 0, 920, 5, Mint, panel); // 상단 강조선
            Label(L("소리 설정", "Audio settings"), 44, 21, 460, 56, 34, Light, true, parent: panel); // 선택 언어의 제목
            Label(L("음량은 즉시 바뀝니다. 적용을 눌러 저장하세요.", "Volume changes instantly. Select Apply to save."), 428, 25, 448, 50, 18, Dim, align: TextAnchor.MiddleRight, parent: panel); // 변경과 저장 방법 안내

            void AddRow(AudioChannel channel, string name, string description) // 설명과 현재 수치를 갖춘 채널 한 줄
            {
                float y = 94 + 88 * (int)channel; // 채널별 행 간격
                original[channel] = manager.Volume(channel); // 창을 열기 직전 값 보관
                Box(44, y - 4, 832, 1, Slate, panel); // 항목 사이 구분선
                Label(name, 44, y + 5, 324, 36, 23, channel == AudioChannel.Master ? Mint : Light, true, parent: panel); // 채널 이름과 전체 음량 강조
                Label(description, 44, y + 40, 324, 30, 17, Dim, parent: panel); // 채널이 담당하는 소리 설명
                var value = Label(original[channel] + "%", 794, y + 10, 82, 56, 22, Light, true, TextAnchor.MiddleRight, panel); // 현재 음량 백분율
                var area = Box(370, y + 10, 414, 56, Color.clear, panel); // 막대 바깥까지 넓힌 터치 영역
                area.name = channel.ToString(); // 자동 검사와 계층에서 채널 구분
                area.raycastTarget = true; // 클릭과 드래그 입력 허용
                var track = Box(12, 24, 390, 8, Slate, area.transform); // 음량의 전체 범위
                var fill = Box(0, 0, 0, 0, Mint, track.transform); // 선택한 비율까지 채울 강조색
                var handle = Box(0, 0, 16, 20, Light, track.transform); // 눈금 위치의 손잡이
                handle.rectTransform.pivot = new Vector2(.5f, .5f); // 양쪽 경계의 손잡이 중심 정렬
                var slider = area.gameObject.AddComponent<Slider>(); // Unity의 포인터와 방향키 지원
                slider.maxValue = 100; // 최소 0에서 최대 100까지 조절
                slider.wholeNumbers = true; // 1퍼센트 단위 조절
                slider.fillRect = fill.rectTransform; // 값에 따른 채움 폭 갱신
                slider.handleRect = handle.rectTransform; // 값에 따른 손잡이 위치 이동
                slider.targetGraphic = handle; // 조작 상태의 시각 피드백
                slider.SetValueWithoutNotify(original[channel]); // 미리 듣기 호출 없이 초기 위치 지정
                slider.onValueChanged.AddListener(number => // 변경한 항목만 수치와 믹서에 반영
                {
                    manager.SetVolume(channel, (int)number); // 저장 전 즉시 반영
                    value.text = manager.Volume(channel) + "%"; // 수치와 실제 설정 동기화
                });
                sliders[(int)channel] = slider; // 기본값 복원 버튼과 연결
            }

            AddRow(AudioChannel.Master, L("전체 음량", "Master"), L("모든 채널의 최종 음량", "Overall volume of all channels")); // 전체 출력
            AddRow(AudioChannel.Music, L("배경음악", "Music"), L("메뉴와 전투 음악", "Menu and battle music")); // 음악 출력
            AddRow(AudioChannel.SFX, L("효과음", "Sound effects"), L("공격, 피격 및 전투 행동", "Attacks, hits and combat actions")); // 전투 효과음
            AddRow(AudioChannel.Voice, L("캐릭터 음성", "Voice"), L("캐릭터 대사와 전투 음성", "Dialogue and battle voices")); // 캐릭터 음성
            AddRow(AudioChannel.UI, L("UI 효과음", "UI sounds"), L("메뉴, 버튼 및 알림", "Menus, buttons and alerts")); // 메뉴 피드백
            AddRow(AudioChannel.Ambient, L("환경음", "Ambience"), L("전장과 주변 환경의 소리", "Battlefield and ambient sounds")); // 배경 환경음

            void ResetLevels() // 소리 설정만 기본값으로 복원
            {
                var defaults = new AudioLevels(); // 기획 기준의 추천값
                foreach (var channel in AudioLevels.Channels) sliders[(int)channel].value = defaults[channel]; // 막대와 미리 듣기 동시 갱신
            }

            void Revert() // 취소 시 직전 음량 복원
            {
                foreach (var channel in AudioLevels.Channels) manager.SetVolume(channel, original[channel]); // 저장 파일 변경 없이 복구
            }

            void Apply() // 설정 확정과 저장 실패 처리
            {
                if (manager.SaveVolumes()) return; // 정상 저장 후 기존 메뉴 유지
                Confirm(L("음량을 저장할 수 없습니다. 저장 공간과 게임 버전을 확인하세요.", "Cannot save audio settings. Check disk space and game version."), L("다시 시도", "Retry"), Apply, Words.Cancel, Revert); // 실패 시 재시도 또는 이전 값 복원
            }

            accept = Apply; // 확인 키와 적용 버튼 연결
            reject = Revert; // 취소 키와 취소 버튼 연결
            Btn(L("기본값 복원", "Restore defaults"), 2384, 2728, 260, 60, ResetLevels, false, parent); // 현재 분류의 추천값 복구
            Btn(Words.Cancel, 2784, 2728, 208, 60, () => Close(false), false, parent); // 변경 취소
            Btn(L("적용", "Apply"), 3008, 2728, 208, 60, () => Close(true), true, parent); // 변경 확정
        }
    }
}
