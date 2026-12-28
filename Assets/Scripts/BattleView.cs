using System.Collections.Generic; // 개체별 입체 모형을 관리한다.
using UnityEngine; // 전투 장면의 배치와 효과를 처리한다.
using static ProjectD.District; // 타일의 월드 변환을 공유한다.

namespace ProjectD // 전투 판정과 3D 모형을 분리한다.
{
    public sealed class BattleView : MonoBehaviour // 시설과 이동 개체의 표현을 담당한다.
    {
        class Model // 하나의 전장 개체를 구성하는 모형을 보관한다.
        {
            public Transform body, head, hp; // 몸체와 조준부 및 체력 표시를 구분한다.
        }
        readonly Dictionary<Defense.Actor, Model> models = new(); // 판정 객체에 표시 객체를 대응한다.
        District city; // 공통 재질과 메시를 사용한다.
        Defense game; // 전투 이벤트를 받아 표시한다.
        Transform facilities, soldiers, invaders, cursor, exit, range; // 진영별 계층과 설치 표시를 분리한다.
        const string Navy = "132436", Teal = "+40FFDC", Snow = "B5DAEA", Red = "+FF503B"; // 적과 아군의 표식을 지정한다.
        public void Bind(District board, Defense battle) // 화면 생성과 제거를 판정에 연결한다.
        {
            city = board; // 공통 전장을 가져온다.
            game = battle; // 개체 위치를 읽을 전투를 저장한다.
            facilities = city.Group("FacilityRoot", transform, Vector3.zero); // 시설을 모은다.
            soldiers = city.Group("UnitRoot", transform, Vector3.zero); // 아군 소총수를 모은다.
            invaders = city.Group("EnemyRoot", transform, Vector3.zero); // 적을 모은다.
            cursor = city.Part(city.Grid, Teal, 0, .06f, 0, .88f, .05f, .88f); // 선택된 시설을 강조한다.
            exit = city.Part(city.Grid, "+FFCA50", 0, .09f, 0, .45f, .09f, .45f); // 훈련소 출구를 표시한다.
            range = city.Group("Range", city.Grid, Vector3.zero); // 사거리 경계 표시를 준비한다.
            for (int i = 0; i < 64; i++) // 사거리 원을 점선으로 그린다.
            {
                float a = i * Mathf.PI / 32; // 점선의 각도를 구한다.
                city.Part(range, Teal, Mathf.Cos(a), .1f, Mathf.Sin(a), .011f, .025f, .046f).localRotation = Quaternion.Euler(0, -i * 5.625f, 0); // 원 둘레에 배치한다.
            }
            Show(Vector2Int.zero, -1, Vector2Int.up, false); // 첫 화면에서 선택 표시를 숨긴다.
            game.Born += Create; // 판정과 동시에 모형을 만든다.
            game.Removed += Remove; // 파괴되거나 회수한 모형을 제거한다.
            game.Shot += Shoot; // 조준과 사격을 표시한다.
        }
        public void Show(Vector2Int tile, int kind, Vector2Int dir, bool invalid) // 설치 위치와 범위 또는 훈련소 출구를 표시한다.
        {
            cursor.gameObject.SetActive(kind >= 0); // 선택이 없으면 숨긴다.
            cursor.position = World(tile, .05f); // 타일 중앙에 표시한다.
            cursor.GetComponent<Renderer>().sharedMaterial = city.Surface(invalid ? Red : Teal); // 적합 여부를 색으로 구분한다.
            exit.gameObject.SetActive(kind == 2); // 훈련소를 선택한 경우만 출구를 보여준다.
            exit.position = World(tile + dir, .1f); // 회전에 맞게 출구를 이동한다.
            range.gameObject.SetActive(kind == 0 || kind == 1); // 공격 시설만 사거리가 있다.
            range.position = World(tile); // 중심점을 배치할 타일로 옮긴다.
            if (kind == 0 || kind == 1) range.localScale = new Vector3(game.map.sites[kind].range, 1, game.map.sites[kind].range); // 실제 판정과 같은 반경을 쓴다.
        }
        void Create(Defense.Actor a) // 종류에 맞는 실루엣을 만든다.
        {
            var parent = a.kind < 3 ? facilities : a.kind == 3 ? soldiers : invaders; // 소속 계층을 선택한다.
            var b = city.Group(a.stats?.Name ?? "Invader", parent, World(a.pos)); // 개체 위치를 기준점으로 둔다.
            var h = city.Group("Aim", b, Vector3.zero); // 사격 방향으로 회전할 부분을 분리한다.
            if (a.kind < 3) // 모든 시설에 방어용 기단을 추가한다.
            {
                city.Part(b, Navy, 0, .22f, 0, .82f, .4f, .82f); // 시설의 너비를 한 칸 안에 맞춘다.
                city.Part(b, Teal, 0, .4f, 0, .85f, .066f, .85f); // 청록색 발광 띠를 만든다.
                if (a.kind == 2) // 훈련소의 출구와 지붕을 표현한다.
                {
                    b.forward = World((Vector2)game.map.path[a.entry] - a.pos); // 배치한 방향을 유지한다.
                    city.Part(b, Snow, 0, .53f, 0, .81f, .22f, .81f); // 막사 지붕을 배치한다.
                    city.Part(b, "+FFCA50", 0, .66f, 0, .13f, .05f, .64f); // 출구까지 노란 띠를 잇는다.
                    city.Part(b, Navy, -.3f, .82f, -.3f, .055f, .7f, .055f); // 통신 안테나를 세운다.
                    city.Part(b, Teal, -.3f, 1.16f, -.3f, .1f, .09f, .1f); // 안테나 끝을 밝힌다.
                }
                else // 포대와 초소의 외형을 구분한다.
                {
                    bool heavy = a.kind == 1; // 대포는 굵은 포신을 사용한다.
                    city.Part(h, heavy ? "E3A54F" : Snow, 0, .65f, 0, .63f, .42f, .63f, PrimitiveType.Cylinder); // 회전하는 상부 포탑을 만든다.
                    city.Part(h, Navy, 0, .7f, .45f, heavy ? .23f : .11f, .18f, .82f); // 적을 향하는 총열을 배치한다.
                    city.Part(h, Teal, 0, .88f, 0, .23f, .06f, .23f); // 식별등을 붙인다.
                }
            }
            else if (a.kind == 3) // 아군 보병의 장갑과 소총을 표현한다.
            {
                city.Part(h, "208EAD", 0, .27f, 0, .32f, .49f, .27f); // 몸체를 만든다.
                city.Part(h, Snow, 0, .6f, 0, .39f, .33f, .39f, PrimitiveType.Sphere); // 밝은 헬멧을 씌운다.
                city.Part(h, Teal, 0, .59f, .17f, .28f, .09f, .1f); // 바이저를 표현한다.
                city.Part(h, Navy, .16f, .36f, .22f, .11f, .11f, .6f); // 소총을 오른쪽에 붙인다.
            }
            else // 적의 뾰족한 붉은 외곽을 만든다.
            {
                city.Part(h, "9B2544", 0, .35f, 0, .48f, .54f, .52f).localRotation = Quaternion.Euler(45, 25, 40); // 비틀린 결정체 형상을 만든다.
                city.Part(h, Red, 0, .56f, .16f, .29f, .31f, .29f, PrimitiveType.Sphere); // 붉은 핵을 밝혀 식별한다.
                foreach (int k in new[] { -1, 1 }) city.Part(h, "+FF8643", .26f * k, .42f, -.04f, .11f, .64f, .16f).localRotation = Quaternion.Euler(-27, 0, -30 * k); // 양측에 가시를 배치한다.
            }
            var bar = city.Group("Health", b, Vector3.zero); // 개체와 함께 이동할 막대를 준비한다.
            bar.position = b.position + city.Eye.transform.up * (a.kind < 3 ? .72f : .55f) - city.Eye.transform.forward * 1.4f; // 포신과 헬멧에 가려지지 않도록 화면 위쪽으로 띄운다.
            bar.rotation = city.Eye.transform.rotation; // 카메라와 평행하게 표시한다.
            city.Part(bar, Navy, 0, 0, 0, .76f, .094f, .025f); // 막대 뒤에 검은 배경을 둔다.
            var fill = city.Part(bar, a.kind == 4 ? Red : Teal, 0, 0, -.03f, .7f, .05f, .02f); // 진영에 따라 체력색을 선택한다.
            models[a] = new Model { body = b, head = h, hp = fill }; // 모형 참조를 보관한다.
        }
        void Remove(Defense.Actor a) // 판정에서 제외된 모형을 없앤다.
        {
            Destroy(models[a].body.gameObject); // 자식 표시도 함께 정리한다.
            models.Remove(a); // 다음 갱신에서 제외한다.
        }
        void Shoot(Defense.Actor from, Vector2 aim) // 공격 위치를 따라 포신과 궤적을 돌린다.
        {
            Vector3 delta = World(aim - from.pos); // 지상 발사 벡터를 구한다.
            if (delta.sqrMagnitude < .001f) return; // 같은 칸에서 잘못된 회전을 방지한다.
            models[from].head.forward = delta; // 조준부를 표적으로 향하게 한다.
            Vector3 middle = World(from.pos, .6f) + delta / 2; // 탄도의 중심점을 구한다.
            var ray = city.Part(city.Trace, from.kind == 4 ? Red : "+FFE78C", middle.x, middle.y, middle.z, .045f, .045f, delta.magnitude); // 사선에 짧은 빛을 그린다.
            ray.forward = delta; // 사격 방향에 맞춘다.
            Destroy(ray.gameObject, .095f); // 탄도을 짧게 표시한 뒤 정리한다.
        }
        public void Draw(float delta) // 이동과 피해를 화면에 반영한다.
        {
            city.Gate.Rotate(0, 0, 28 * delta); // 전투 속도에 따라 포탈을 회전한다.
            foreach (var pair in models) // 현재 존재하는 개체만 갱신한다.
            {
                var a = pair.Key; // 현재 체력과 위치를 읽는다.
                var m = pair.Value; // 해당 모형을 찾는다.
                Vector3 next = World(a.pos); // 타일을 월드 위치로 변환한다.
                if ((next - m.body.position).sqrMagnitude > .00001f) m.head.forward = next - m.body.position; // 움직이면 전진 방향을 바라본다.
                m.body.position = next; // 판정 위치와 모형을 일치시킨다.
                float length = .7f * a.hp / a.max; // 남은 체력 비율을 계산한다.
                m.hp.localScale = new Vector3(length, .05f, .02f); // 막대의 너비를 적용한다.
                m.hp.localPosition = new Vector3((length - .7f) / 2, 0, -.03f); // 막대의 왼쪽을 고정한다.
            }
        }
    }
}
