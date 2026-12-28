using System; // 전투 이벤트 형식 사용
using System.Collections.Generic; // 진영별 개체 목록 사용
using UnityEngine; // 타일 좌표와 거리 계산 기능 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public sealed class Defense // 훈련 전투 상태와 판정 관리
    {
        public enum Phase { Ready, Fighting, Victory, Defeat } // 전투 단계 구분
        public sealed class Actor // 개별 전투 개체 정보
        {
            public Vector2 pos; // 전장 평면 좌표
            public int kind, hp, max, armor, level = 1, entry = -1; // 종류와 전투 능력치 및 출현 칸
            public float road, cooldown; // 경로 진행도와 공격 대기 시간
            public TrainingMap.Stats stats; // 아군 능력치 설정
            public Actor(int type, Vector2 position, int health, int defense) // 개체 상태 초기화
            {
                kind = type; // 시설과 유닛 종류 지정
                pos = position; // 초기 위치 지정
                max = hp = health; // 현재 체력과 최대 체력 설정
                armor = defense; // 피해 감소용 방어력 설정
            }
        }
        public readonly List<Actor> allies = new(), enemies = new(); // 아군과 적군 개체 목록
        public readonly TrainingMap map; // 훈련 전장 설정
        public Phase State { get; private set; } // 현재 전투 단계
        public int Number { get; private set; } // 현재 웨이브 인덱스
        public int HQ { get; private set; } // 남은 지휘소 내구도
        public int Portal { get; private set; } // 현재 포탈 체력
        public float People { get; private set; } // 유닛 생산용 인력
        public float Energy { get; private set; } // 시설 설치용 에너지
        public float Timer { get; private set; } // 준비 잔여 시간 또는 전투 경과 시간
        public int Kills { get; private set; } // 누적 처치 수
        public int Rifts { get; private set; } // 파괴한 포탈 수
        public int Remaining => Mathf.Max(0, Wave.count - spawned) + enemies.Count; // 출현 예정 적과 생존한 적 합산
        public TrainingMap.Wave Wave => map.waves[Number]; // 현재 웨이브 설정 조회
        public event Action<Actor, Vector2> Shot; // 발사 위치 전달 이벤트
        public event Action<Actor> Born, Removed; // 개체 생성과 제거 이벤트
        int spawned; // 현재 웨이브의 누적 출현 수

        public Defense(TrainingMap data) // 훈련 전투 초기화
        {
            map = data; // 전장 데이터 연결
            HQ = data.hq; // 지휘소 내구도 설정
            People = data.people; // 초기 인력 지급
            Energy = data.energy; // 초기 에너지 지급
            Prepare(); // 첫 웨이브 준비
        }
        void Prepare() // 웨이브별 준비 상태 설정
        {
            State = Phase.Ready; // 준비 단계 전환
            Portal = Wave.portal; // 포탈 체력 초기화
            Timer = map.prepareSeconds; // 준비 시간 설정
            spawned = 0; // 적 출현 수 초기화
        }
        public bool BeginWave() // 웨이브 개시 처리
        {
            if (State != Phase.Ready) return false; // 준비 단계 외 중복 요청 차단
            State = Phase.Fighting; // 교전 단계 전환
            Timer = 0; // 전투 경과 시간 초기화
            return true; // 웨이브 개시 성공 반환
        }
        public Actor Site(Vector2Int p) => allies.Find(a => a.kind < 3 && a.pos == (Vector2)p); // 타일의 아군 시설 조회
        public string Denied(int kind, Vector2Int p, Vector2Int dir) // 시설 설치 불가 사유 확인
        {
            if (State == Phase.Defeat || State == Phase.Victory || !map.Inside(p)) return PanelUI.L("전장 밖","Out of bounds"); // 전투 종료와 전장 이탈 검사
            if (map.plan.At(p) != null) return PanelUI.L("건물이나 소품이 있는 칸입니다","Blocked by a street object"); // 건물과 소품 점유 칸 제외
            if (map.plan.Reserved(p)) return PanelUI.L("거점에 시설을 겹쳐 놓을 수 없습니다","Keep the objective clear"); // 포탈과 지휘소 보호
            if (map.plan.OnLane(p)) return PanelUI.L("이동 경로에는 설치할 수 없습니다","Keep the road clear"); // 이동 경로 위 설치 차단
            if (Site(p) != null) return PanelUI.L("이미 사용 중인 칸입니다","Occupied tile"); // 기존 시설과의 중복 검사
            if (Energy < map.sites[kind].cost) return PanelUI.L("에너지가 부족합니다","Insufficient energy"); // 설치 에너지 확인
            if (kind != 2) return null; // 공격 시설의 출구 검사 생략
            int index = map.path.IndexOf(p + dir); // 훈련소 앞 경로 번호 조회
            if (index <= 0 || index >= map.path.Count - 1) return PanelUI.L("도로 옆에서 R로 출구를 도로 쪽으로 돌리세요","Face the road with R on a roadside tile"); // 출구의 도로 연결 위치 검사
            if (allies.Exists(a => a.entry == index && a.kind == 2)) return PanelUI.L("다른 훈련소의 출구입니다","Exit already reserved"); // 훈련소 출구 중복 차단
            return null; // 설치 허용
        }
        public Actor Place(int kind, Vector2Int p, Vector2Int dir) // 선택한 시설 설치
        {
            if (Denied(kind, p, dir) != null) return null; // 설치 불가 시 비용 차감 방지
            var s = map.sites[kind]; // 선택한 시설 능력치 조회
            var a = new Actor(kind, p, s.hp, s.armor) { stats = s }; // 시설 개체 생성
            if (kind == 2) a.entry = map.path.IndexOf(p + dir); // 훈련소 출현 칸 예약
            Energy -= s.cost; // 시설 설치 비용 차감
            allies.Add(a); // 아군 시설 등록
            Born?.Invoke(a); // 시설 생성 이벤트 전달
            return a; // 설치한 시설 반환
        }
        public bool Train(Actor site) // 훈련소 소총수 출격
        {
            if (State != Phase.Fighting || site == null || site.kind != 2 || !allies.Contains(site) || People < map.rifle.cost) return false; // 전투 상태와 훈련소 및 인력 확인
            var s = map.rifle; // 소총수 능력치 조회
            var unit = new Actor(3, map.path[site.entry], s.hp, s.armor) { stats = s, road = site.entry }; // 훈련소 출구에 소총수 생성
            People -= s.cost; // 소총수 생산 인력 차감
            allies.Add(unit); // 아군 소총수 등록
            Born?.Invoke(unit); // 소총수 생성 이벤트 전달
            return true; // 출격 성공 반환
        }
        public bool Upgrade(Actor site) // 공격 시설 강화
        {
            if (!allies.Contains(site) || site.kind >= 2 || site.level >= map.levelMax || Energy < map.upgradeCost) return false; // 강화 대상과 단계 및 비용 확인
            Energy -= map.upgradeCost; // 강화 에너지 차감
            site.level++; // 시설 강화 단계 증가
            return true; // 강화 성공 반환
        }
        public void Recall(Actor site) // 비용 환급 없이 시설 회수
        {
            if (site != null && site.kind < 3 && allies.Remove(site)) Removed?.Invoke(site); // 시설 제거와 회수 이벤트 전달
        }
        public void Tick(float dt) // 경과 시간에 따른 전투 갱신
        {
            if (State == Phase.Ready) // 준비 단계 확인
            {
                Timer = Mathf.Max(0, Timer - dt); // 남은 준비 시간 차감
                if (Timer <= 0) BeginWave(); // 준비 시간 만료 시 자동 개전
                return; // 다음 갱신까지 전투 처리 보류
            }
            if (State != Phase.Fighting) return; // 교전 외 단계의 전투 처리 중지
            People = Mathf.Min(map.peopleMax, People + map.peopleRate * dt); // 상한 내 인력 회복
            Energy = Mathf.Min(map.energyMax, Energy + map.energyRate * dt); // 상한 내 에너지 회복
            while (spawned < Wave.count && Timer >= spawned * Wave.interval) // 출현 시각이 된 적 순회
            {
                var enemy = new Actor(4, map.path[0], Wave.hp, Wave.armor); // 포탈에서 적 생성
                enemies.Add(enemy); // 적군 목록 등록
                spawned++; // 누적 출현 수 증가
                Born?.Invoke(enemy); // 적 생성 이벤트 전달
            }
            Timer += dt; // 전투 경과 시간 갱신
            foreach (var a in allies) // 아군 개체 순회
            {
                if (a.kind != 2) Act(a, dt); // 훈련소를 제외한 아군 행동 처리
                if (Portal <= 0) break; // 포탈 파괴 시 아군 공격 중지
            }
            if (Portal > 0) foreach (var e in enemies) // 포탈 생존 시 적군 순회
            {
                if (e.hp > 0) Act(e, dt); // 생존한 적의 행동 처리
                if (HQ <= 0) break; // 지휘소 파괴 시 적군 공격 중지
            }
            Purge(allies, false); // 파괴된 아군 개체 정리
            Purge(enemies, false); // 처치되거나 도착한 적 정리
            if (HQ <= 0) State = Phase.Defeat; // 지휘소 파괴 시 패배 판정
            else if (Portal <= 0 || (spawned == Wave.count && enemies.Count == 0)) FinishWave(); // 포탈 파괴 또는 적 전멸 시 웨이브 종료
        }
        void Act(Actor a, float dt) // 개체별 표적 탐색과 공격 및 이동
        {
            bool hostile = a.kind == 4; // 적군 여부 판별
            float reach = hostile ? map.enemyRange : a.stats.range; // 개체별 사거리 조회
            Actor target = null; // 공격 표적 초기화
            float best = float.MaxValue; // 표적 우선순위 초기화
            foreach (var b in hostile ? allies : enemies) // 상대 진영 개체 순회
            {
                float sq = (b.pos - a.pos).sqrMagnitude; // 표적까지의 거리 제곱 계산
                float priority = hostile || a.kind == 3 ? sq : -b.road; // 거리 또는 경로 진행도로 우선순위 계산
                if (b.hp <= 0 || sq > reach * reach || priority >= best) continue; // 무효 표적과 낮은 우선순위 제외
                target = b; // 공격 표적 갱신
                best = priority; // 최우선 표적의 기준값 저장
            }
            a.cooldown -= dt; // 공격 대기 시간 차감
            Vector2 gate = map.path[0]; // 포탈 위치 조회
            bool attackGate = a.kind == 3 && (a.pos - gate).sqrMagnitude <= reach * reach; // 소총수의 포탈 공격 가능 여부 확인
            if (target != null || attackGate) // 일반 표적 또는 포탈 공격 조건 확인
            {
                if (a.cooldown > 0) return; // 공격 대기 중 발사 보류
                a.cooldown = hostile ? map.enemyInterval : a.stats.interval; // 다음 공격 대기 시간 설정
                int damage = hostile ? map.enemyDamage : Mathf.RoundToInt(a.stats.damage * Mathf.Pow(map.upgradeRatio, a.level - 1)); // 강화 배율을 반영한 공격력 계산
                if (target == null) Portal = Mathf.Max(0, Portal - damage); // 일반 표적이 없으면 포탈 체력 차감
                else // 일반 표적 피해 처리
                {
                    target.hp -= Mathf.Max(1, damage - target.armor); // 방어력 반영 후 최소 피해 1 적용
                    if (!hostile && target.hp <= 0) Kills++; // 아군의 처치 수 증가
                }
                Shot?.Invoke(a, target?.pos ?? gate); // 사격 목표 좌표 전달
                return; // 공격 직후 이동 방지
            }
            if (a.kind < 3) return; // 고정 시설의 이동 제외
            a.road += (hostile ? Wave.speed : -map.rifleSpeed) * dt; // 진영별 진행 방향과 속도 적용
            a.pos = map.At(a.road); // 경로상 위치 갱신
            if (hostile && a.road >= map.path.Count - 1) // 적의 지휘소 도착 확인
            {
                HQ--; // 지휘소 내구도 1 차감
                a.hp = 0; // 도착한 적을 제거 대상으로 지정
            }
        }
        void Purge(List<Actor> team, bool mobiles) // 제거 대상 개체 정리
        {
            for (int i = team.Count - 1; i >= 0; i--) // 개체 목록 역순 순회
            {
                var a = team[i]; // 제거 후보 조회
                if (a.hp > 0 && !(mobiles && a.kind >= 3)) continue; // 제거 조건에 해당하지 않는 생존자 유지
                team.RemoveAt(i); // 진영 목록에서 개체 삭제
                Removed?.Invoke(a); // 개체 제거 이벤트 전달
            }
        }
        void FinishWave() // 웨이브 종료 처리
        {
            if (Portal <= 0) // 포탈 파괴 보상 조건 확인
            {
                Rifts++; // 포탈 파괴 횟수 증가
                Kills += enemies.Count; // 남은 적을 처치 수에 합산
                float ratio = map.rewardTime > 0 ? Mathf.Clamp01(1 - Timer / map.rewardTime) : 0; // 경과 시간에 따른 보상 비율 계산
                Energy = Mathf.Min(map.energyMax, Energy + Mathf.Floor(map.rewardEnergy * ratio)); // 상한 내 에너지 보상 지급
                People = Mathf.Min(map.peopleMax, People + Mathf.Floor(map.rewardPeople * ratio)); // 상한 내 인력 보상 지급
            }
            Purge(allies, true); // 생존 소총수 철수
            Purge(enemies, true); // 남은 적 제거
            foreach (var site in allies) site.cooldown = 0; // 시설 공격 대기 시간 초기화
            if (Number == map.waves.Length - 1) State = Phase.Victory; // 마지막 웨이브 방어 시 승리 판정
            else { Number++; Prepare(); } // 다음 웨이브 준비 단계 전환
        }
    }
}
