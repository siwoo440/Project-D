using System; // 판정과 표시 사이에 이벤트를 전달한다.
using System.Collections.Generic; // 시설과 이동 개체를 진영별로 관리한다.
using UnityEngine; // 타일 좌표와 거리 계산을 처리한다.

namespace ProjectD // 훈련 전장의 전투 판정을 관리한다.
{
    public sealed class Defense // 프레임률과 독립된 한 전투의 상태를 보관한다.
    {
        public enum Phase { Ready, Fighting, Victory, Defeat } // 가능한 전투 국면을 구분한다.
        public sealed class Actor // 한 개체의 현재 상태를 보관한다.
        {
            public Vector2 pos; // XZ 평면의 현재 좌표를 기록한다.
            public int kind, hp, max, armor, level = 1, entry = -1; // 종류와 체력, 방어력, 강화 단계와 출현 칸을 지정한다.
            public float road, cooldown; // 경로 진도와 다음 공격까지 남은 시간을 관리한다.
            public TrainingMap.Stats stats; // 아군 능력치는 외부 설정을 참조한다.
            public Actor(int type, Vector2 position, int health, int defense) // 생성 때 필요한 상태를 설정한다.
            {
                kind = type; // 0~2는 시설, 3은 소총수, 4는 적이다.
                pos = position; // 초기 위치를 지정한다.
                max = hp = health; // 최대 체력으로 배치한다.
                armor = defense; // 피해 감소에 사용할 방어력을 기록한다.
            }
        }
        public readonly List<Actor> allies = new(), enemies = new(); // 두 진영의 활성 개체 목록을 분리한다.
        public readonly TrainingMap map; // 같은 전장 데이터로 전투와 배치를 검증한다.
        public Phase State { get; private set; } // 화면에서 읽을 수 있는 현재 국면이다.
        public int Number { get; private set; } // 현재 웨이브의 배열 인덱스를 기록한다.
        public int HQ { get; private set; } // 남은 지휘소 내구도를 관리한다.
        public int Portal { get; private set; } // 현재 포탈 체력을 표시한다.
        public float People { get; private set; } // 유닛을 생산할 인력을 보관한다.
        public float Energy { get; private set; } // 시설을 설치할 에너지를 보관한다.
        public float Timer { get; private set; } // 준비 시 남은 시간 또는 전투 경과시간을 기록한다.
        public int Kills { get; private set; } // 처치한 적을 집계한다.
        public int Rifts { get; private set; } // 파괴한 포탈을 집계한다.
        public TrainingMap.Wave Wave => map.waves[Number]; // 현재 웨이브 설정을 불러온다.
        public event Action<Actor, Vector2> Shot; // 발사 순간을 전장에 알린다.
        public event Action<Actor> Born, Removed; // 전장 모형의 생성과 정리 시점을 알린다.
        int spawned; // 이번 웨이브에서 출현한 적 수를 추적한다.

        public Defense(TrainingMap data) // 새 전투와 재도전 모두 같은 기준으로 초기화한다.
        {
            map = data; // 지정된 훈련 자료를 사용한다.
            HQ = data.hq; // 지휘소를 복구한다.
            People = data.people; // 시작 인력을 지급한다.
            Energy = data.energy; // 시작 에너지를 지급한다.
            Prepare(); // 첫 준비 시간으로 진입한다.
        }
        void Prepare() // 첫 준비와 다음 웨이브의 점검을 설정한다.
        {
            State = Phase.Ready; // 전투 시설과 자동 회복을 멈춘다.
            Portal = Wave.portal; // 다음 포탈 체력을 초기화한다.
            Timer = map.prepareSeconds; // 준비시간을 설정한다.
            spawned = 0; // 출현 수를 초기화한다.
        }
        public bool BeginWave() // 조기 시작과 시간 만료를 한 번만 처리한다.
        {
            if (State != Phase.Ready) return false; // 중복 시작을 거부한다.
            State = Phase.Fighting; // 유닛 생산과 자원 회복을 활성화한다.
            Timer = 0; // 출현 시간을 0초로 맞춘다.
            return true; // 시작이 승인됐음을 알린다.
        }
        public Actor Site(Vector2Int p) => allies.Find(a => a.kind < 3 && a.pos == (Vector2)p); // 해당 칸에 있는 시설을 조회한다.
        public string Denied(int kind, Vector2Int p, Vector2Int dir) // 미리보기와 실제 설치에 같은 검사를 적용한다.
        {
            if (State == Phase.Defeat || State == Phase.Victory || !map.Inside(p)) return PanelUI.L("전장 밖","Out of bounds"); // 유효한 전장만 허용한다.
            if (map.path.Contains(p)) return PanelUI.L("이동 경로에는 설치할 수 없습니다","Keep the road clear"); // 도로와 목표 칸을 비워 둔다.
            if (Site(p) != null) return PanelUI.L("이미 사용 중인 칸입니다","Occupied tile"); // 겹치는 시설을 금지한다.
            if (Energy < map.sites[kind].cost) return PanelUI.L("에너지가 부족합니다","Insufficient energy"); // 비용을 지불할 수 있는지 확인한다.
            if (kind != 2) return null; // 공격 시설은 전방 칸이 필요 없다.
            int index = map.path.IndexOf(p + dir); // 훈련소 앞 칸의 경로 번호를 구한다.
            if (index <= 0 || index >= map.path.Count - 1) return PanelUI.L("도로 옆에서 R로 출구를 도로 쪽으로 돌리세요","Face the road with R on a roadside tile"); // 경로 중간에만 연결한다.
            if (allies.Exists(a => a.entry == index && a.kind == 2)) return PanelUI.L("다른 훈련소의 출구입니다","Exit already reserved"); // 중복 출구를 막는다.
            return null; // 배치할 수 있는 칸이다.
        }
        public Actor Place(int kind, Vector2Int p, Vector2Int dir) // 시설 한 동을 설치한다.
        {
            if (Denied(kind, p, dir) != null) return null; // 실패한 명령은 무료로 취소한다.
            var s = map.sites[kind]; // 해당 편성 슬롯의 정보를 조회한다.
            var a = new Actor(kind, p, s.hp, s.armor) { stats = s }; // 시설 상태를 생성한다.
            if (kind == 2) a.entry = map.path.IndexOf(p + dir); // 훈련소의 전방 출현 칸을 예약한다.
            Energy -= s.cost; // 설치 성공 시 비용을 한 번 지불한다.
            allies.Add(a); // 아군 목록에 등록한다.
            Born?.Invoke(a); // 시각 모형을 요청한다.
            return a; // 방금 설치한 시설을 선택할 수 있게 한다.
        }
        public bool Train(Actor site) // 전투 중에만 소총수를 즉시 배치한다.
        {
            if (State != Phase.Fighting || site == null || site.kind != 2 || !allies.Contains(site) || People < map.rifle.cost) return false; // 훈련소와 인력을 다시 확인한다.
            var s = map.rifle; // 소총수 능력치를 확인한다.
            var unit = new Actor(3, map.path[site.entry], s.hp, s.armor) { stats = s, road = site.entry }; // 출구의 도로 타일에 소총수를 생성한다.
            People -= s.cost; // 생산했을 때만 인력을 사용한다.
            allies.Add(unit); // 아군으로 등록한다.
            Born?.Invoke(unit); // 출현을 표시한다.
            return true; // 출격 성공을 알린다.
        }
        public bool Upgrade(Actor site) // 공격 시설의 강화 요청을 처리한다.
        {
            if (!allies.Contains(site) || site.kind >= 2 || site.level >= map.levelMax || Energy < map.upgradeCost) return false; // 강화 단계와 자원을 확인한다.
            Energy -= map.upgradeCost; // 강화 비용을 차감한다.
            site.level++; // 다음 단계부터 공격 배율을 반영한다.
            return true; // 강화 성공을 알린다.
        }
        public void Recall(Actor site) // 회수한 시설을 반환 없이 제거한다.
        {
            if (site != null && site.kind < 3 && allies.Remove(site)) Removed?.Invoke(site); // 배치 칸과 출구를 해제한다.
        }
        public void Tick(float dt) // 일정한 시간 간격으로 진행한다.
        {
            if (State == Phase.Ready) // 준비 중에는 자원과 공격을 갱신하지 않는다.
            {
                Timer = Mathf.Max(0, Timer - dt); // 준비 시간을 줄인다.
                if (Timer <= 0) BeginWave(); // 제한 시간이 끝나면 자동으로 출현을 허용한다.
                return; // 전투 처리는 다음 틱에 진행한다.
            }
            if (State != Phase.Fighting) return; // 결과가 확정되면 판정을 중단한다.
            People = Mathf.Min(map.peopleMax, People + map.peopleRate * dt); // 전투 중 인력을 회복한다.
            Energy = Mathf.Min(map.energyMax, Energy + map.energyRate * dt); // 전투 중 에너지를 회복한다.
            while (spawned < Wave.count && Timer >= spawned * Wave.interval) // 도래한 출현 일정만 실행한다.
            {
                var enemy = new Actor(4, map.path[0], Wave.hp, Wave.armor); // 적을 포탈에서 생성한다.
                enemies.Add(enemy); // 경로 추적 목록에 넣는다.
                spawned++; // 출현 횟수를 기록한다.
                Born?.Invoke(enemy); // 전장에 표시한다.
            }
            Timer += dt; // 다음 출현 기준을 갱신한다.
            foreach (var a in allies) // 아군이 경로를 지키거나 전진한다.
            {
                if (a.kind != 2) Act(a, dt); // 훈련소 자체에는 공격 기능이 없다.
                if (Portal <= 0) break; // 포탈을 파괴하면 추가 공격을 멈춘다.
            }
            if (Portal > 0) foreach (var e in enemies) // 포탈이 유효할 때만 적이 반격한다.
            {
                if (e.hp > 0) Act(e, dt); // 처치된 적은 행동할 수 없다.
                if (HQ <= 0) break; // 지휘소가 무너지면 즉시 멈춘다.
            }
            Purge(allies, false); // 파괴된 시설과 유닛을 정리한다.
            Purge(enemies, false); // 처치하거나 도달한 적을 정리한다.
            if (HQ <= 0) State = Phase.Defeat; // 지휘소 파괴를 패배로 처리한다.
            else if (Portal <= 0 || (spawned == Wave.count && enemies.Count == 0)) FinishWave(); // 모든 적이 해결되거나 포탈을 파괴하면 종료한다.
        }
        void Act(Actor a, float dt) // 가까운 사거리 내 적을 찾아 교전하고 없으면 이동한다.
        {
            bool hostile = a.kind == 4; // 전진 방향과 공격 규칙을 구분한다.
            float reach = hostile ? map.enemyRange : a.stats.range; // 평면 사거리를 적용한다.
            Actor target = null; // 이번 틱의 대상을 찾는다.
            float best = float.MaxValue; // 가장 우선하는 표적을 추적한다.
            foreach (var b in hostile ? allies : enemies) // 반대 진영만 검사한다.
            {
                float sq = (b.pos - a.pos).sqrMagnitude; // 제곱 거리로 사거리를 검사한다.
                float priority = hostile || a.kind == 3 ? sq : -b.road; // 시설은 지휘소에 가까운 적을 우선한다.
                if (b.hp <= 0 || sq > reach * reach || priority >= best) continue; // 사거리 밖이나 무효인 대상을 건너뛴다.
                target = b; // 표적을 갱신한다.
                best = priority; // 동점이면 먼저 생성된 대상을 유지한다.
            }
            a.cooldown -= dt; // 다음 발사까지 남은 시간을 줄인다.
            Vector2 gate = map.path[0]; // 포탈 위치를 조회한다.
            bool attackGate = a.kind == 3 && (a.pos - gate).sqrMagnitude <= reach * reach; // 소총수만 포탈을 공격한다.
            if (target != null || attackGate) // 사거리에 대상이 있으면 정지한다.
            {
                if (a.cooldown > 0) return; // 연사 간격을 지킨다.
                a.cooldown = hostile ? map.enemyInterval : a.stats.interval; // 다음 발사 시점을 설정한다.
                int damage = hostile ? map.enemyDamage : Mathf.RoundToInt(a.stats.damage * Mathf.Pow(map.upgradeRatio, a.level - 1)); // 강화 배율을 계산한다.
                if (target == null) Portal = Mathf.Max(0, Portal - damage); // 포탈은 방어력 없이 피해를 받는다.
                else // 일반 표적에 방어력을 적용한다.
                {
                    target.hp -= Mathf.Max(1, damage - target.armor); // 최소 피해를 보장한다.
                    if (!hostile && target.hp <= 0) Kills++; // 처치를 한 번만 집계한다.
                }
                Shot?.Invoke(a, target?.pos ?? gate); // 탄도가 향할 좌표를 전달한다.
                return; // 공격 중 이동을 막는다.
            }
            if (a.kind < 3) return; // 고정 시설은 이동하지 않는다.
            a.road += (hostile ? Wave.speed : -map.rifleSpeed) * dt; // 양측이 같은 경로를 반대 방향으로 이동한다.
            a.pos = map.At(a.road); // 타일 사이의 현재 위치를 계산한다.
            if (hostile && a.road >= map.path.Count - 1) // 일반 적이 지휘소에 닿았는지 확인한다.
            {
                HQ--; // 일반 적 한 명당 고정 피해 1을 준다.
                a.hp = 0; // 도달한 개체를 제거 대상으로 표시한다.
            }
        }
        void Purge(List<Actor> team, bool mobiles) // 개체와 화면 표시를 함께 제거한다.
        {
            for (int i = team.Count - 1; i >= 0; i--) // 삭제 과정에서 인덱스가 바뀌지 않도록 역순으로 처리한다.
            {
                var a = team[i]; // 정리할 후보를 확인한다.
                if (a.hp > 0 && !(mobiles && a.kind >= 3)) continue; // 살아 있는 시설은 다음 웨이브에도 남긴다.
                team.RemoveAt(i); // 전투 대상에서 제외한다.
                Removed?.Invoke(a); // 남은 모형을 제거한다.
            }
        }
        void FinishWave() // 남은 적과 일시 개체를 정리한다.
        {
            if (Portal <= 0) // 활성 포탈을 모두 제거했을 때만 추가 보상을 지급한다.
            {
                Rifts++; // 파괴 횟수를 집계한다.
                Kills += enemies.Count; // 남은 적도 처치된 것으로 처리한다.
                float ratio = map.rewardTime > 0 ? Mathf.Clamp01(1 - Timer / map.rewardTime) : 0; // 보상 비율을 유효 범위로 제한한다.
                Energy = Mathf.Min(map.energyMax, Energy + Mathf.Floor(map.rewardEnergy * ratio)); // 에너지 상한을 적용한다.
                People = Mathf.Min(map.peopleMax, People + Mathf.Floor(map.rewardPeople * ratio)); // 인력 상한을 적용한다.
            }
            Purge(allies, true); // 살아남은 소총수를 재화 반환 없이 철수시킨다.
            Purge(enemies, true); // 남아 있는 적을 제거한다.
            foreach (var site in allies) site.cooldown = 0; // 시설을 다음 웨이브에 대비시킨다.
            if (Number == map.waves.Length - 1) State = Phase.Victory; // 마지막 방어에 성공하면 승리한다.
            else { Number++; Prepare(); } // 다음 웨이브를 건너뛰지 않고 점검으로 이동한다.
        }
    }
}
