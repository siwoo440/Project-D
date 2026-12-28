using System.Collections.Generic; // 개체별 모형 사전 사용
using UnityEngine; // 유니티 장면과 효과 기능 사용
using static ProjectD.District; // 타일 좌표 변환 함수 공유

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public sealed class BattleView : MonoBehaviour // 전투 개체와 효과 표시
    {
        class Model // 개별 전투 모형 정보
        {
            public Transform body, head, hp; // 몸체와 조준부 및 체력 막대
        }
        readonly Dictionary<Defense.Actor, Model> models = new(); // 전투 개체별 모형 연결
        District city; // 전장 모형과 공통 재질
        Defense game; // 전투 상태와 이벤트
        Transform facilities, soldiers, invaders, cursor, exit, range; // 진영별 그룹과 배치 표시
        const string Navy = "132436", Teal = "+40FFDC", Red = "+FF503B"; // 진영과 체력 막대 색상
        public void Bind(District board, Defense battle) // 전장 화면과 전투 이벤트 연결
        {
            city = board; // 전장 참조 저장
            game = battle; // 전투 상태 연결
            facilities = city.Group("FacilityRoot", transform, Vector3.zero); // 시설 그룹 생성
            soldiers = city.Group("UnitRoot", transform, Vector3.zero); // 아군 소총수 그룹 생성
            invaders = city.Group("EnemyRoot", transform, Vector3.zero); // 침입자 그룹 생성
            cursor = city.Part(city.Grid, Teal, 0, .018f, 0, .943f, .012f, .943f); // 선택 타일 강조 표시 생성
            exit = city.Group("Exit", city.Grid, Vector3.zero); // 훈련소 출구 방향
            foreach (int side in new[] { -1, 1 }) city.Part(exit, "+FFCA50", .09f*side, 0, 0, .065f, .015f, .26f).localRotation = Quaternion.Euler(0, -45*side, 0); // 출구 화살표
            range = city.Group("Range", city.Grid, Vector3.zero); // 사거리 표시 그룹 생성
            for (int i = 0; i < 64; i++) // 사거리 점선 64개 순회
            {
                float a = i * Mathf.PI / 32; // 원 둘레의 각도 계산
                city.Part(range, Teal, Mathf.Cos(a), .1f, Mathf.Sin(a), .011f, .025f, .046f).localRotation = Quaternion.Euler(0, -i * 5.625f, 0); // 원 둘레에 점선 배치
            }
            Show(Vector2Int.zero, -1, Vector2Int.up, false); // 초기 선택 표시 숨김
            game.Born += Create; // 생성 이벤트에 모형 제작 연결
            game.Removed += Remove; // 제거 이벤트에 모형 정리 연결
            game.Shot += Shoot; // 사격 이벤트에 발사 효과 연결
        }
        public void Show(Vector2Int tile, int kind, Vector2Int dir, bool invalid) // 시설 배치와 사거리 표시
        {
            cursor.gameObject.SetActive(kind >= 0); // 선택 여부에 따라 커서 표시
            cursor.position = World(tile, .018f); // 타일 중앙으로 커서 이동
            cursor.GetComponent<Renderer>().sharedMaterial = city.Surface(invalid ? Red : Teal); // 설치 가능 여부에 따른 색상 지정
            exit.gameObject.SetActive(kind == 2); // 훈련소 선택 시 출구 표시
            if (kind == 2) exit.forward = World(dir); // 출구 회전
            exit.position = World((Vector2)tile + (Vector2)dir * .66f, .045f); // 회전 방향에 맞춰 출구 이동
            range.gameObject.SetActive(kind == 0 || kind == 1); // 공격 시설만 사거리 표시
            range.position = World(tile); // 사거리 중심을 타일로 이동
            if (kind == 0 || kind == 1) range.localScale = new Vector3(game.map.sites[kind].range, 1, game.map.sites[kind].range); // 실제 공격 반경 적용
        }
        void Create(Defense.Actor a) // 개체별 전투 모형 생성
        {
            var parent = a.kind < 3 ? facilities : a.kind == 3 ? soldiers : invaders; // 시설과 진영별 상위 그룹 선택
            var b = city.Group(a.stats?.Name ?? "Invader", parent, World(a.pos)); // 개체 위치에 모형 그룹 생성
            string id = a.kind switch // 개체 종류별 모형 선택
            {
                0 => TrainingModels.Outpost, // 기관총 초소 모형 선택
                1 => TrainingModels.Cannon, // 대포 모형 선택
                2 => TrainingModels.Barracks, // 훈련소 모형 선택
                3 => TrainingModels.Rifleman, // 아군 소총수 모형 선택
                _ => TrainingModels.Invader // 적 침입자 모형 선택
            };
            float width = a.kind switch { 0 => .91f, 1 => .90f, 2 => .88f, 3 => .76f, _ => .94f }; // 개체별 모형 너비 지정
            var visual = TrainingModels.Spawn(city, b, id, width); // 타일 중앙에 모형 생성
            var h = a.kind < 2 ? visual.Find("Aim") : visual; // 시설과 유닛의 조준부 구분
            if (a.kind < 2) h.forward = World((Vector2)game.map.path[0] - a.pos); // 포탈 방향으로 초기 조준
            if (a.kind == 2) visual.forward = World((Vector2)game.map.path[a.entry] - a.pos); // 훈련소 출구를 지정 도로로 정렬
            else if (a.kind == 3) visual.forward = World(game.map.At(Mathf.Max(0, a.road - 1)) - a.pos); // 보병을 포탈 방향으로 정렬
            else if (a.kind == 4) visual.forward = World(game.map.At(1) - a.pos); // 침입자를 진입 방향으로 정렬
            float pad = a.kind == 1 ? .58f : a.kind < 3 ? .9f : .55f; // 개체별 바닥 음영 폭 지정
            var shadow = city.Part(b, "293344", 0, .029f, 0, width * pad, .008f, width * .64f, PrimitiveType.Cylinder); // 타원형 바닥 음영 배치
            shadow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 그림자 중복 투사 방지
            visual.localPosition = Vector3.up * .033f; // 모형 바닥 높이 보정
            var bar = city.Group("Health", b, Vector3.zero); // 체력 막대 그룹 생성
            bar.position = b.position + city.Eye.transform.up * (a.kind < 3 ? .69f : .53f) - city.Eye.transform.forward * 1.4f; // 모형 위로 체력 막대 이동
            bar.rotation = city.Eye.transform.rotation; // 카메라에 맞춰 막대 회전
            city.Part(bar, Navy, 0, 0, 0, .76f, .094f, .025f); // 체력 막대 배경 배치
            var fill = city.Part(bar, a.kind == 4 ? Red : Teal, 0, 0, -.03f, .7f, .05f, .02f); // 진영별 체력 막대 색상 적용
            models[a] = new Model { body = b, head = h, hp = fill }; // 개체별 모형 참조 저장
        }
        void Remove(Defense.Actor a) // 전투에서 제외된 모형 정리
        {
            Destroy(models[a].body.gameObject); // 몸체와 하위 표시 제거
            models.Remove(a); // 모형 사전에서 개체 제거
        }
        void Shoot(Defense.Actor from, Vector2 aim) // 표적 조준과 사격 효과 표시
        {
            Vector3 delta = World(aim - from.pos); // 발사 방향 벡터 계산
            if (delta.sqrMagnitude < .001f) return; // 근거리 회전 오류 방지
            models[from].head.forward = delta; // 조준부를 표적 방향으로 회전
            Vector3 middle = World(from.pos, .6f) + delta / 2; // 탄도 중심점 계산
            var ray = city.Part(city.Trace, from.kind == 4 ? Red : "+FFE78C", middle.x, middle.y, middle.z, .045f, .045f, delta.magnitude); // 진영별 탄도 효과 생성
            ray.forward = delta; // 사격 방향으로 탄도 정렬
            Destroy(ray.gameObject, .095f); // 표시 시간 경과 후 탄도 제거
        }
        public void Draw(float delta) // 개체 이동과 피해 표시 갱신
        {
            city.Gate.Rotate(0, 0, 28 * delta); // 전투 속도에 따라 포탈 회전
            foreach (var pair in models) // 현재 전투 모형 순회
            {
                var a = pair.Key; // 전투 개체 조회
                var m = pair.Value; // 연결된 모형 조회
                Vector3 next = World(a.pos); // 타일 좌표를 월드 좌표로 변환
                if (a.kind >= 3 && (next - m.body.position).sqrMagnitude > .00001f) m.head.forward = next - m.body.position; // 이동 방향으로 유닛 회전
                m.body.position = next; // 판정 위치에 맞춰 모형 이동
                float length = .7f * a.hp / a.max; // 남은 체력에 따른 막대 길이 계산
                m.hp.localScale = new Vector3(length, .05f, .02f); // 체력 막대 너비 적용
                m.hp.localPosition = new Vector3((length - .7f) / 2, 0, -.03f); // 체력 막대 왼쪽 고정
            }
        }
    }
}
