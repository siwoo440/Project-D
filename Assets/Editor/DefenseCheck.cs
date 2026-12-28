using System; // 실패한 시험을 명확히 보고한다.
using UnityEditor; // 에디터 메뉴와 배치 실행에서 같은 검사를 제공한다.
using UnityEngine; // 실제 게임의 타일 좌표를 이용한다.
using ProjectD; // 훈련 전투와 같은 코드를 실행한다.

public static class DefenseCheck // 저장 데이터에 영향을 주지 않고 훈련 판정을 재현한다.
{
    static void Require(bool pass, string label) // 규칙을 위반한 단계에서 즉시 멈춘다.
    {
        if (!pass) throw new InvalidOperationException(label); // 실패 사유를 명시한다.
        Debug.Log("CHECK_OK " + label); // 통과한 항목을 기록한다.
    }
    static void Simulate(Defense d) // 실제 전투 간격으로 한 웨이브를 처리한다.
    {
        for (int i = 0; i < 6000 && d.State == Defense.Phase.Fighting; i++) d.Tick(.02f); // 120초 안에 종료되는지 살핀다.
        Require(d.State != Defense.Phase.Fighting, "웨이브 종료"); // 출현이나 이동이 막혔는지 확인한다.
    }
    [MenuItem("Project D/훈련 전투 검증")] // 플레이 모드 밖에서도 테스트를 다시 실행할 수 있게 한다.
    public static void Run() // 기획서의 주요 방어 상황을 점검한다.
    {
        var m = TrainingMap.Read(); // 실제 훈련 데이터를 읽는다.
        var d = new Defense(m); // 첫 전투를 초기화한다.
        var up = Vector2Int.up; // 설치 방향을 통일한다.
        Require(d.Place(0, m.path[0], up) == null && d.Place(0, m.path[2], up) == null && d.Energy == m.energy, "도로와 포탈 설치 거부 및 비용 보존"); // 금지 칸 설치를 시도한다.
        d.Tick(m.prepareSeconds); // 첫 준비를 자동 종료시킨다.
        Require(d.State == Defense.Phase.Fighting && !d.BeginWave(), "시간 만료와 중복 시작 차단"); // 시작이 한 번만 적용되는지 검사한다.
        Simulate(d); // 방어 시설 없이 적을 통과시킨다.
        Require(d.HQ == 0 && d.State == Defense.Phase.Defeat, "지휘소 파괴 패배"); // 패배를 확인한다.
        d = new Defense(m); // 새 훈련의 초기화를 검사한다.
        var camp = d.Place(2, new Vector2Int(-5, 0), up); // 포탈에 가까운 훈련소를 설치한다.
        Require(camp != null && !d.Train(camp) && d.People == m.people, "준비 중 소총수 금지"); // 웨이브 전에는 출격하지 못한다.
        float energy = d.Energy; // 지불 후 자원을 기록한다.
        d.Tick(10); // 준비 구간을 일부 진행한다.
        Require(d.Place(1, new Vector2Int(-5, 0), up) == null && d.Energy == energy, "중복 배치 차단 및 준비 중 회복 정지"); // 점유 판정과 자원을 확인한다.
        d.BeginWave(); // 실제 교전으로 전환한다.
        for (int i = 0; i < 6; i++) Require(d.Train(camp), "훈련소에서 즉시 출격"); // 포탈을 공략할 소총수를 생산한다.
        Simulate(d); // 첫 포탈을 제거한다.
        Require(d.Rifts == 1 && d.Number == 1 && d.State == Defense.Phase.Ready && d.enemies.Count == 0 && d.allies.Count == 1, "포탈 파괴 후 다음 웨이브와 시설 유지"); // 잔존 개체와 다음 점검 상태를 검사한다.
        energy = d.Energy; // 조기 보상 지급 후 수량을 저장한다.
        d.Recall(camp); // 설치 시설을 회수한다.
        Require(d.Energy == energy && d.allies.Count == 0, "회수 비용 미반환"); // 회수해도 에너지는 돌려받지 않는다.
        d = new Defense(m); // 독립된 방어 시나리오를 만든다.
        var cannon = d.Place(1, new Vector2Int(-2, 0), up); // 도로가 꺾이는 지점을 방어한다.
        var east = d.Place(1, new Vector2Int(2, 0), up); // 오른쪽 도로를 방어한다.
        d.Place(0, new Vector2Int(-2, 1), up); // 첫 구간의 보조 화력을 추가한다.
        Require(d.Upgrade(cannon) && d.Place(0, new Vector2Int(2, -1), up) == null, "강화 적용 및 에너지 부족 시 설치 거부"); // 잔액 검사를 확인한다.
        for (int i = 0; i < m.waves.Length; i++) // 마지막 웨이브까지 실제 밸런스를 시험한다.
        {
            Require(d.BeginWave(), "방어선 유지 " + (i + 1)); // 다음 점검에 도달했는지 확인한다.
            Simulate(d); // 시설의 자동 공격을 시뮬레이션한다.
            Debug.Log($"CHECK_WAVE {i + 1} HQ={d.HQ} energy={d.Energy} kills={d.Kills}"); // 웨이브별 위험 구간과 자원 잔량을 기록한다.
            if (d.State != Defense.Phase.Ready) break; // 승패가 결정되면 추가 건설을 멈춘다.
            d.Upgrade(cannon); // 누적 재화로 추가 강화한다.
            d.Upgrade(east); // 두 번째 포대도 강화해 돌파에 대비한다.
            d.Place(1, new Vector2Int(2, -1), up); // 후반에 대포를 더한다.
            d.Place(1, new Vector2Int(-2, -1), up); // 첫 경로의 방어를 강화한다.
        }
        Require(d.State == Defense.Phase.Victory && d.HQ > 0, "전체 웨이브 방어 승리"); // 지휘소 생존과 최종 승리를 확인한다.
    }
}
