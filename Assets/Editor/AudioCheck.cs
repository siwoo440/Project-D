using System; // 독립 검사 이름과 오류 보고
using System.IO; // 임시 설정 파일 검증
using System.Reflection; // 에디터 전용 믹서의 읽기 속성
using ProjectD; // 실제 게임의 채널과 음량 처리
using UnityEditor; // 에디터 검사 메뉴
using UnityEngine; // 수치 비교와 검사 결과 기록
using UnityEngine.Audio; // 실제 믹서의 경로와 노출값 확인

public static class AudioCheck // 음원 없이 실행 가능한 오디오 설정 검사
{
    static void Require(bool pass, string label) // 실패 지점과 성공 기록 구분
    {
        if (!pass) throw new InvalidOperationException("AUDIO_FAIL " + label); // 첫 실패에서 배치 검사 중단
        Debug.Log("AUDIO_OK " + label); // 통과 항목 출력
    }

    static void CheckBindings(AudioMixer mixer, AudioLevels defaults) // 편집 중인 스냅샷의 원본 연결 검사
    {
        const BindingFlags read = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; // 편집기 내부 형식의 읽기 범위
        var type = mixer.GetType(); // 실제로 로드한 믹서 컨트롤러
        var editing = type.GetMethod("EditingTargetSnapshot", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, null); // 편집 중인 스냅샷 유무
        Debug.Log($"AUDIO_EDITOR batch={Application.isBatchMode} editing={editing} sampleRate={AudioSettings.outputSampleRate}"); // 배치 모드와 오디오 장치 상태
        var parameters = (Array)type.GetProperty("exposedParameters", read).GetValue(mixer); // 임포트된 노출 이름과 식별자
        var snapshot = type.GetProperty("startSnapshot", read).GetValue(mixer); // 게임 진입 시 초기 음량 원본
        Require(parameters.Length == 6 && snapshot != null, "노출 음량 6개와 초기 스냅샷"); // 빠진 노출 항목 확인
        var groups = mixer.FindMatchingGroups("Master"); // 전체와 하위 다섯 채널
        foreach (var channel in AudioLevels.Channels) // 각 그룹의 실제 음량 속성 연결 확인
        {
            var group = Array.Find(groups, item => item.name == channel.ToString()); // 이름이 정확히 일치하는 그룹
            Require(group, channel + " 그룹"); // 그룹 누락 검사
            var groupType = group.GetType(); // 편집기 전용 그룹 컨트롤러
            var volumeId = groupType.GetMethod("GetGUIDForVolume", read).Invoke(group, null); // 해당 그룹의 실제 음량 식별자
            string parameter = channel + "Volume"; // 런타임과 동일한 노출 이름
            int matches = 0; // 일치하는 노출 항목 수
            foreach (var item in parameters) // 믹서에 직접 등록된 여섯 항목 비교
            {
                string name = (string)item.GetType().GetField("name", read).GetValue(item); // Unity가 읽은 노출 이름
                object guid = item.GetType().GetField("guid", read).GetValue(item); // Unity가 읽은 노출 대상
                if (name == parameter && volumeId.Equals(guid)) matches++; // 피치나 다른 그룹 음량 오연결 검출
            }
            Require(matches == 1, parameter + " 음량 연결"); // 실제 음량에 대한 일대일 대응
            var initial = (float)groupType.GetMethod("GetValueForVolume", read).Invoke(group, new object[] { mixer, snapshot }); // 스냅샷을 수정하지 않고 그룹별 감쇠 조회
            Require(Mathf.Abs(initial - defaults.Decibels(channel)) < .001f, parameter + " 초기 감쇠"); // 초기 음량과 권장값 일치 확인
        }
    }

    [MenuItem("Project D/오디오 설정 검증")] // 메뉴와 배치 명령 공통 진입점
    public static void Run() // 실제 사용자 설정을 건드리지 않는 편집 모드 검사
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("편집 모드에서 검사하세요."); // 실행 중인 오디오 보호
        var mixer = Resources.Load<AudioMixer>("Audio/ProjectD"); // 실행 파일과 같은 리소스 경로 사용
        Require(mixer && mixer.FindMatchingGroups("Master").Length == 6 && AudioLevels.Channels.Count == 6, "전체와 하위 다섯 그룹"); // 그룹 수와 전체 출력 계층 확인
        var path = Path.Combine(Path.GetTempPath(), "ProjectD-Audio-" + Guid.NewGuid().ToString("N") + ".json"); // 사용자 설정과 분리된 시험 전용 파일
        try // 실패 시에도 검사 파일 정리
        {
            var levels = AudioLevels.Load(path); // 저장 전 기본 상태
            CheckBindings(mixer, levels); // 실제 노출 속성과 기본 스냅샷 검사
            int[] expected = { 80, 100, 100, 100, 100, 100 }; // 기획서 권장 음량
            foreach (var channel in AudioLevels.Channels) // 전체와 개별 음량의 독립 설정
            {
                Require(levels[channel] == expected[(int)channel], channel + " 기본값"); // 첫 실행의 추천값 확인
                if (channel != AudioChannel.Master) // 하위 그룹의 상위 경로 확인
                {
                    var groups = mixer.FindMatchingGroups("Master/" + channel); // 실제 재생에 쓰는 경로
                    Require(groups.Length == 1 && groups[0].name == channel.ToString(), channel + " 출력 경로"); // 누락과 중복 우회 출력 차단
                }
            }
            levels[AudioChannel.Master] = -1; // 최솟값 미만 시험
            levels[AudioChannel.UI] = 101; // 최댓값 초과 시험
            Require(levels[AudioChannel.Master] == 0 && levels[AudioChannel.UI] == 100, "음량 범위 제한"); // 양쪽 경계값 보정
            int[] saved = { 70, 50, 0, 33, 85, 100 }; // 채널 뒤바뀜과 무음 검출용 고유값
            foreach (var channel in AudioLevels.Channels) levels[channel] = saved[(int)channel]; // 채널마다 다른 백분율
            Require(levels.TrySave(path), "첫 설정 저장"); // 신규 설정 파일 기록
            var loaded = AudioLevels.Load(path); // 새 인스턴스에서 재실행 상태 복원
            foreach (var channel in AudioLevels.Channels) // 마지막 채널 변경 후 모든 값 재확인
            {
                int percent = saved[(int)channel]; // 해당 채널의 예상 백분율
                Require(loaded[channel] == percent, channel + " 음량 복원"); // 다른 채널과 독립된 저장
                float db = percent == 0 ? -80f : (float)(20 * Math.Log10(percent / 100.0)); // 예상 믹서 감쇠량
                Require(Mathf.Abs(loaded.Decibels(channel) - db) < .001f, channel + " 독립 감쇠"); // 런타임 변환식과 저장값 대조
            }
            loaded[AudioChannel.Master] = 0; // 전체 음소거
            Require(loaded.TrySave(path), "기존 설정 교체"); // 활성 파일 갱신
            var muted = AudioLevels.Load(path); // 전체 음소거 후 복원
            Require(muted[AudioChannel.Master] == 0 && muted[AudioChannel.Music] == 50, "개별 음량 유지"); // 전체 음량 변경 시 하위 값 보존
            File.WriteAllText(path, "{\"version\":2}"); // 상위 버전 설정 파일 재현
            Require(!loaded.TrySave(path) && File.ReadAllText(path) == "{\"version\":2}", "상위 버전 보존"); // 이전 빌드에서 설정 덮어쓰기 금지
        }
        finally // 검사 전용 파일 정리
        {
            if (File.Exists(path)) File.Delete(path); // 이번 시험 파일만 제거
        }
        Debug.Log("AUDIO_CHECK_PASS"); // 저장과 출력 경로 검사 완료
    }
}
