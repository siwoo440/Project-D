using System; // 실패 예외
using UnityEditor; // 편집기 메뉴
using UnityEngine; // 전장 좌표
using ProjectD; // 전투 판정

public static class DefenseCheck // 독립 전투 검사
{
    static void Require(bool pass, string label) // 판정 기준
    {
        if (!pass) throw new InvalidOperationException(label); // 실패 사유
        Debug.Log("CHECK_OK " + label); // 통과 기록
    }
    static void Simulate(Defense d) // 실제 전투 간격
    {
        for (int i = 0; i < 6000 && d.State == Defense.Phase.Fighting; i++) d.Tick(.02f); // 120초 상한
        Require(d.State != Defense.Phase.Fighting, "웨이브 종료"); // 웨이브 완료 확인
    }
    [MenuItem("Project D/훈련 전투 검증")] // 편집기 검사 메뉴
    public static void Run() // 방어 시나리오
    {
        var m = TrainingMap.Read(); // 훈련 설정
        var d = new Defense(m); // 초기 전투
        var up = Vector2Int.up; // 기본 설치 방향
        Require(d.Place(0, m.path[0], up) == null && d.Place(0, m.path[2], up) == null && d.Energy == m.energy, "도로와 포탈 설치 거부 및 비용 보존"); // 경로 점유 금지
        d.Tick(m.prepareSeconds); // 준비 시간 만료
        Require(d.State == Defense.Phase.Fighting && !d.BeginWave(), "시간 만료와 중복 시작 차단"); // 중복 진입 방지
        Simulate(d); // 무방비 진행
        Require(d.HQ == 0 && d.State == Defense.Phase.Defeat, "지휘소 파괴 패배"); // 패배 판정
        d = new Defense(m); // 전장 재생성
        var camp = d.Place(2, new Vector2Int(5, 0), up); // 위쪽 차로와 연결한 훈련소 위치
        Require(camp != null && !d.Train(camp) && d.People == m.people, "준비 중 소총수 금지"); // 준비 중 출격 금지
        float energy = d.Energy; // 에너지 잔량
        d.Tick(10); // 준비 시간 진행
        Require(d.Place(1, new Vector2Int(5, 0), up) == null && d.Energy == energy, "중복 배치 차단 및 준비 중 회복 정지"); // 훈련소 중복 설치 차단과 에너지 보존 확인
        d.BeginWave(); // 웨이브 진입
        for (int i = 0; i < 6; i++) Require(d.Train(camp), "훈련소에서 즉시 출격"); // 소총수 출격
        Simulate(d); // 첫 포탈 파괴
        Require(d.Rifts == 1 && d.Number == 1 && d.State == Defense.Phase.Ready && d.enemies.Count == 0 && d.allies.Count == 1, "포탈 파괴 후 다음 웨이브와 시설 유지"); // 시설 유지 확인
        energy = d.Energy; // 보상 기록
        d.Recall(camp); // 시설 회수
        Require(d.Energy == energy && d.allies.Count == 0, "회수 비용 미반환"); // 회수 비용 확인
        d = new Defense(m); // 새 방어 시나리오
        var cannon = d.Place(1, new Vector2Int(3, 0), up); // 포탈 쪽 대포 위치
        var west = d.Place(1, new Vector2Int(-1, 0), up); // 지휘소 쪽 대포 위치
        var outpost = d.Place(0, new Vector2Int(-1, 1), up); // 두 도로 사이 초소 위치
        Require(cannon != null && west != null && outpost != null, "주 경로와 지선을 피한 초기 방어선 배치"); // 초기 방어선 세 시설 확인
        var reserve = new Vector2Int(0, 0); // 추가 대포의 빈 설치 칸
        Require(d.Denied(0, reserve, up) == null && d.Upgrade(cannon) && d.Energy < m.sites[0].cost && d.Place(0, reserve, up) == null, "강화 적용 및 에너지 부족 시 설치 거부"); // 강화 전후 잔액과 설치 가능 여부 대조
        for (int i = 0; i < m.waves.Length; i++) // 전체 웨이브
        {
            Require(d.BeginWave(), "방어선 유지 " + (i + 1)); // 웨이브 전환 검증
            Simulate(d); // 자동 사격
            Debug.Log($"CHECK_WAVE {i + 1} HQ={d.HQ} energy={d.Energy} kills={d.Kills}"); // 잔여 자원과 처치 기록
            if (d.State != Defense.Phase.Ready) break; // 최종 판정 후 중단
            d.Upgrade(cannon); // 추가 강화
            d.Upgrade(west); // 서쪽 포대 강화
            if (d.Site(reserve) == null) d.Place(1, reserve, up); // 중앙 대포 우선 배치
            var east = new Vector2Int(4, 0); // 동쪽 증원 위치
            if (d.Site(reserve) != null && d.Site(east) == null) d.Place(1, east, up); // 중앙 보강 후 동쪽 빈칸에 추가 대포 배치
        }
        Require(d.State == Defense.Phase.Victory && d.HQ > 0, "전체 웨이브 방어 승리"); // 최종 승리 확인
    }
}
