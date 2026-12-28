using UnityEngine; // 유니티 좌표와 도형 사용

namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public static class CityProps // 도심 시설 모형 제작
    {
        public static Transform Build(District city, Transform parent, string kind, Vector3 center, Vector3Int size) // 지정 구역에 시설 생성
        {
            if (size.x < 1 || size.y < 1 || size.z < 1) throw new System.ArgumentOutOfRangeException(nameof(size)); // 잘못된 시설 크기 차단
            if (kind == "Barrier" && size != Vector3Int.one) throw new System.ArgumentOutOfRangeException(nameof(size), "도로 차단물은 1×1×1 크기만 지원합니다."); // 차단물 한 칸 규격 확인
            var root = city.Group(kind, parent, center); // 바닥 중심에 시설 그룹 생성
            bool turn = kind == "Car" ? size.x > size.z : (kind == "Bench" || kind == "Stop" || kind == "Signal") && size.x < size.z; // 긴 변에 맞춰 회전 여부 결정
            var kit = new Kit(city, root, size, turn); // 타일 크기에 맞춰 조립 준비
            switch (kind) // 시설 종류별 분기
            {
                case "Shop": kit.Building(true, size.y); break; // 상가 조립
                case "Office": kit.Building(false, size.y); break; // 업무동 조립
                case "Tree": kit.Tree(); break; // 가로수와 화단 배치
                case "Stop": kit.Stop(); break; // 버스 정류장 조립
                case "Signal": kit.Signal(); break; // 교차로 신호등 배치
                case "Car": kit.Car(); break; // 주차 차량 조립
                case "Bench": kit.Bench(); break; // 보행자용 벤치 배치
                case "Barrier": kit.Barrier(); break; // 가로 통행용 도로 차단물 배치
                default: throw new System.ArgumentException("알 수 없는 도심 시설입니다.", nameof(kind)); // 미등록 시설 오류 처리
            }
            return root; // 시설 모형 반환
        }

        sealed class Kit // 시설 부품 조립 도구
        {
            const string Iron = "29374A", Stone = "9CA5AD", Steel = "647986", Night = "1B2835"; // 금속과 석재 색상
            const string Amber = "+FFC885", White = "+FFE8BD", Glass = "337988", Blue = "79B6C6"; // 조명과 유리 색상
            readonly District city; // 도심 모형 생성기
            readonly Transform root; // 시설의 기준점
            readonly Vector3Int size; // 시설의 타일 크기
            readonly bool turn; // 직각 회전 여부

            public Kit(District city, Transform root, Vector3Int size, bool turn) // 시설별 조립 정보 초기화
            {
                this.city = city; // 도심 생성기 연결
                this.root = root; // 시설 그룹 지정
                this.size = size; // 타일 크기 저장
                this.turn = turn; // 회전 여부 저장
            }

            Transform Part(string color, float x, float y, float z, float w, float h, float d, PrimitiveType shape = PrimitiveType.Cube) // 상대 좌표로 부품 배치
            {
                if (turn) (x, z, w, d) = (z, -x, d, w); // 부품 중심과 치수 90도 회전
                return city.Part(root, color, x * size.x, y * size.y, z * size.z, w * size.x, h * size.y, d * size.z, shape); // 타일 크기에 맞춘 회전용 부품 반환
            }

            public void Barrier() // 가로 도로를 가로막는 콘크리트 차단물
            {
                const string yellow = "FFBF21", rust = "C94A2E"; // 경고 도색과 녹슨 철판 색상
                Part(Night, 0, .02f, -.014f, .432f, .04f, .944f); // 차단벽 바닥의 검은 받침
                Part(Steel, 0, .069f, -.052f, .414f, .068f, .84f); // 넓은 기초 블록
                Part(Stone, 0, .19f, -.084f, .316f, .212f, .766f); // 세로 방향 콘크리트 본체
                Part(Night, 0, .296f, -.084f, .297f, .024f, .738f); // 상단 검은 경고판
                for (int i = -1; i <= 1; i++) // 노란 경고 사선 세 줄
                {
                    Part(yellow, 0, .313f, -.084f + i * .15f, .276f, .014f, .082f).localRotation = Quaternion.Euler(0, -30, 0); // 상공에서 보이는 사선 도색
                }
                foreach (int s in new[] { -1, 1 }) // 차단벽 양쪽 마감
                {
                    Part(Stone, .164f * s, .143f, -.084f, .059f, .134f, .756f).localRotation = Quaternion.Euler(0, 0, 24 * s); // 기초와 벽체 사이의 경사면
                    float z = -.105f + .253f * s; // 두 경고등의 전후 위치
                    Part(Iron, 0, .329f, z, .136f, .042f, .136f, PrimitiveType.Cylinder); // 경고등 금속 소켓
                    Part("+FF640F", 0, .38f, z, .112f, .095f, .112f, PrimitiveType.Sphere); // 주황색 경고등 렌즈
                    Part(Amber, -.012f, .419f, z, .058f, .018f, .058f, PrimitiveType.Cylinder); // 렌즈 윗면의 밝은 반사광
                }
                Part(rust, 0, .199f, -.47f, .208f, .064f, .014f); // 차단벽 전면의 적색 반사판
                Part(rust, .349f, .15f, -.148f, .234f, .3f, .234f, PrimitiveType.Cylinder); // 차단벽 오른쪽의 철제 드럼통
                foreach (float y in new[] { .08f, .222f }) // 드럼통 보강 띠 두 줄
                {
                    Part(Stone, .349f, y, -.148f, .246f, .032f, .246f, PrimitiveType.Cylinder); // 밝은 금속 보강 띠
                }
                Part(Iron, .349f, .302f, -.148f, .247f, .018f, .247f, PrimitiveType.Cylinder); // 드럼통 상단 테두리
                Part(rust, .349f, .314f, -.148f, .204f, .014f, .204f, PrimitiveType.Cylinder); // 붉은 드럼통 뚜껑
                Part(Steel, .303f, .329f, -.115f, .052f, .018f, .052f, PrimitiveType.Cylinder); // 뚜껑 한쪽의 주입구
                Part(Night, -.348f, .064f, .047f, .256f, .128f, .256f, PrimitiveType.Cylinder); // 왼쪽에 눕힌 폐타이어
                Part(Night, -.339f, .186f, .11f, .257f, .116f, .257f, PrimitiveType.Cylinder); // 앞으로 어긋나게 쌓은 타이어
                Part(Steel, -.339f, .245f, .11f, .161f, .016f, .161f, PrimitiveType.Cylinder); // 노출된 자동차 휠
                Part(Night, -.339f, .255f, .11f, .101f, .009f, .101f, PrimitiveType.Cylinder); // 휠 중앙의 어두운 홈
                Part(Steel, -.344f, .033f, -.266f, .121f, .066f, .307f).localRotation = Quaternion.Euler(0, 19, 0); // 타이어 앞에 떨어진 범퍼 조각
            }

            public void Building(bool shop, int floors) // 층수에 맞춰 건물 조립
            {
                float step = .81f / floors; // 층별 높이 계산
                int bays = Mathf.Clamp(size.x + 2, 4, 10); // 정면 창문 수 계산
                int sides = Mathf.Clamp(size.z + 1, 3, 9); // 측면 창문 수 계산
                Part(shop ? Iron : Night, 0, .43f, .046f, .914f, .86f, .786f); // 건물 몸체 생성
                Part(Steel, 0, .019f, .046f, .936f, .038f, .812f); // 건물 하단 석재 마감
                for (int row = 0; row < floors; row++) // 층별 창문과 띠 배치
                {
                    float y = .04f + (row + .5f) * step; // 현재 층의 중심 높이 계산
                    bool store = shop && row == 0; // 상가 1층 여부 확인
                    float pitch = .88f / bays; // 정면 창문 간격 계산
                    Part(store ? Stone : Steel, 0, y + .435f * step, .046f, .94f, .105f * step, .82f); // 층간 금속 띠 배치
                    for (int i = 0; i < bays; i++) // 정면 창문별 처리
                    {
                        float x = -.44f + (i + .5f) * pitch; // 창문 중심의 가로 위치 계산
                        bool door = row == 0 && i == bays / 2; // 1층 중앙 출입문 판별
                        string pane = store ? (i % 2 == 0 ? "+D89A61" : "+B77D50") : (i + row * 3) % 7 == 1 ? "+EBB776" : (i + row) % 3 == 0 ? Glass : "40576E"; // 실내 조명과 유리 색상 선택
                        Part(door ? Glass : pane, x, y - .034f * step, -.351f, pitch * .91f, .805f * step, .014f); // 정면 유리 배치
                        Part(store ? White : Blue, x, y + .268f * step, -.36f, pitch * .88f, .058f * step, .006f); // 창문 상단 반사광 추가
                        if (door) Part(Stone, x + .27f * pitch, y - .07f * step, -.364f, pitch * .049f, .33f * step, .009f); // 유리문 손잡이 부착
                        else if (store) Part(i % 2 == 1 ? "996D4D" : "C48D64", x, y - .267f * step, -.362f, pitch * .68f, .244f * step, .008f); // 상가 진열대 배치
                    }
                    for (int i = 0; i < sides; i++) // 측면 창문별 처리
                    {
                        float z = -.327f + (i + .5f) * .746f / sides; // 측면 창문의 깊이 좌표 계산
                        foreach (int s in new[] { -1, 1 }) // 좌우 벽면 순회
                        {
                            Part(store ? "+BC8158" : (i + row + s) % 5 == 0 ? "+D3A678" : Glass, .46f * s, y - .02f * step, z, .014f, .78f * step, .668f / sides); // 측면 유리와 조명 배치
                        }
                    }
                }
                foreach (int s in new[] { -1, 1 }) // 양쪽 모서리 순회
                {
                    Part(shop ? Steel : Stone, .451f * s, .425f, -.35f, .035f, .85f, .037f); // 정면 기둥 설치
                    Part(Steel, .453f * s, .425f, .423f, .036f, .85f, .055f); // 후면 기둥 설치
                }
                if (shop) // 상가 외관 선택
                {
                    float y = .04f + .86f * step; // 1층 차양 높이 계산
                    Part(Iron, 0, y, -.4f, .848f, .084f * step, .117f); // 차양 골조 설치
                    for (int i = 0; i < 11; i++) // 차양 줄무늬 11칸 순회
                    {
                        float x = (i - 5) * .076f; // 무늬의 가로 위치 계산
                        string fabric = i % 2 == 0 ? "317274" : "E9CE9F"; // 청록색과 크림색 교차 선택
                        Part(fabric, x, y + .064f * step, -.42f, .075f, .056f * step, .136f); // 차양 윗면 덮기
                        Part(fabric, x, y - .034f * step, -.484f, .075f, .15f * step, .012f); // 차양 앞단 마감
                    }
                    Part(Amber, 0, y - .061f * step, -.453f, .769f, .027f * step, .013f); // 차양 아래 조명 설치
                }
                else // 업무동 외관 선택
                {
                    Part(Steel, 0, .04f + .735f * step, -.41f, .448f, .068f * step, .15f); // 현관 캐노피 설치
                    Part(Blue, 0, .04f + .779f * step, -.411f, .408f, .025f * step, .127f); // 캐노피 유리 덮개 추가
                }
                Roof(shop); // 건물별 옥상 조립
            }

            void Roof(bool shop) // 옥상 난간과 설비 배치
            {
                Part(Iron, 0, .862f, .046f, .958f, .034f, .841f); // 처마 테두리 마감
                Part(shop ? "686F76" : "596979", 0, .884f, .046f, .926f, .016f, .812f); // 옥상 마감판 설치
                foreach (int s in new[] { -1, 1 }) // 양쪽 난간 순회
                {
                    Part(Stone, 0, .899f, .046f + .405f * s, .948f, .043f, .022f); // 앞뒤 난간 배치
                    Part(Stone, .462f * s, .899f, .046f, .025f, .043f, .786f); // 좌우 난간 배치
                }
                Part(Steel, 0, .905f, .116f, .586f, .032f, .039f); // 수평 환기 덕트 설치
                Part(Steel, -.253f, .905f, .205f, .044f, .03f, .206f); // 공조기 연결 덕트 설치
                Part(Stone, -.244f, .936f, .245f, .281f, .095f, .167f); // 공조기 외함 배치
                for (int i = 0; i < 2; i++) // 송풍 팬 두 개 배치
                {
                    float x = -.244f + (i - .5f) * .134f; // 팬의 가로 위치 계산
                    Part(Iron, x, .986f, .245f, .116f, .009f, .116f, PrimitiveType.Cylinder); // 원형 송풍구 배치
                    Part(Steel, x, .992f, .245f, .035f, .006f, .035f, PrimitiveType.Cylinder); // 팬 회전축 설치
                    for (int j = -1; j <= 1; j++) // 보호망 가로대 순회
                    {
                        Part(Steel, x, .996f, .245f + j * .026f, .099f, .004f, .006f); // 상부 보호망 설치
                    }
                }
                Part(Iron, .22f, .925f, .012f, .28f, .078f, .404f); // 채광창 틀 설치
                for (int i = 0; i < 3; i++) // 채광창 세 칸 순회
                {
                    Part(shop ? "887760" : Glass, .22f, .966f, -.109f + i * .122f, .247f, .009f, .11f); // 건물별 채광창 유리 배치
                }
                Part(Steel, .22f, .974f, .012f, .012f, .009f, .382f); // 채광창 중앙 틀 설치
                Part(Iron, -.2f, .91f, -.224f, .33f, .038f, .099f); // 옥상 전면 배기구 배치
                for (int i = -3; i <= 3; i++) // 통풍구 날개 순회
                {
                    Part(Steel, -.2f + .042f * i, .933f, -.224f, .021f, .015f, .085f); // 배기구 윗면에 날개 배치
                }
            }

            public void Tree() // 화단과 가로수 조립
            {
                Part(Stone, 0, .035f, 0, .7f, .07f, .7f); // 사각 화단 생성
                Part(Iron, 0, .075f, 0, .619f, .017f, .619f); // 화단 안쪽 음영 추가
                Part("5A5043", 0, .088f, 0, .551f, .012f, .551f); // 나무 주변 흙 표현
                Part("674837", 0, .356f, 0, .115f, .552f, .115f, PrimitiveType.Cylinder); // 나무줄기 배치
                for (int i = 0; i < 7; i++) // 줄기 둘레 일곱 방향 순회
                {
                    float a = i * Mathf.PI * 2f / 7; // 줄기 기준 각도 계산
                    float x = Mathf.Cos(a), z = Mathf.Sin(a); // 잎의 배치 방향 계산
                    Part(i % 2 == 0 ? "537F45" : "3E7057", x * .196f, .13f, z * .196f, .163f, .094f, .146f, PrimitiveType.Sphere); // 화단 가장자리 잎 배치
                    Part(i % 2 == 0 ? "266958" : "2C7962", x * .229f, .573f + .021f * (i % 3), z * .229f, .494f, .315f, .473f, PrimitiveType.Sphere); // 아래쪽 잎의 그늘 표현
                    Part(i % 3 == 0 ? "ABC851" : "79B24C", x * .233f - .023f, .718f + .029f * (i % 3), z * .21f, .421f, .283f, .406f, PrimitiveType.Sphere); // 위쪽 잎의 햇빛 표현
                }
                Part("519948", 0, .786f, 0, .583f, .337f, .586f, PrimitiveType.Sphere); // 나무 중앙에 잎 추가
                Part("BFDA61", -.106f, .893f, .055f, .349f, .183f, .305f, PrimitiveType.Sphere); // 꼭대기에 밝은 잎 배치
            }

            public void Stop() // 버스 정류장 조립
            {
                foreach (int s in new[] { -1, 1 }) // 정류장 양쪽 지지대 순회
                {
                    Part(Iron, .445f * s, .464f, .324f, .038f, .928f, .074f); // 모서리 금속 기둥 설치
                    Part(Steel, .445f * s, .031f, .324f, .071f, .062f, .152f); // 기둥 받침 고정
                    Part(Iron, .445f * s, .875f, .061f, .038f, .06f, .635f); // 지붕 지지대 설치
                    Part(Glass, .445f * s, .497f, .178f, .022f, .669f, .254f); // 측면 유리벽 설치
                }
                Part(Glass, 0, .499f, .335f, .87f, .717f, .032f); // 후면 유리벽 설치
                Part(Blue, 0, .648f, .308f, .86f, .026f, .019f); // 뒷벽 상단에 반사광 추가
                Part(Iron, -.288f, .489f, .286f, .212f, .62f, .048f); // 안내판 테두리 설치
                Part("+ECB879", -.288f, .49f, .251f, .186f, .568f, .03f); // 조명 광고판 배치
                Part(White, -.288f, .63f, .232f, .127f, .055f, .016f); // 안내판 표시 띠 추가
                Part("D49454", .103f, .233f, .095f, .529f, .06f, .263f); // 지붕 아래 원목 좌석 배치
                foreach (int s in new[] { -1, 1 }) // 좌석 양쪽 다리 순회
                {
                    Part(Iron, .103f + s * .21f, .106f, .095f, .028f, .212f, .204f); // 좌석에 다리 연결
                }
                Part(Iron, 0, .924f, 0, .96f, .062f, .875f); // 지붕 테두리 마감
                for (int i = -1; i <= 1; i++) // 지붕 패널 세 칸 순회
                {
                    Part(i == 0 ? Blue : "548899", .303f * i, .961f, 0, .289f, .027f, .759f); // 패널별 유리 색상 적용
                    Part("A4CDCE", .303f * i - .09f, .977f, 0, .026f, .009f, .734f); // 유리 지붕에 반사광 추가
                }
                Part("+FFD68A", 0, .908f, -.441f, .817f, .027f, .017f); // 정류장 전면 간접등 설치
                Part("1A5869", -.292f, .968f, -.316f, .203f, .026f, .153f); // 지붕에 버스 표지판 설치
                Part(White, -.292f, .985f, -.316f, .136f, .011f, .067f); // 표지판에 흰색 표시 추가
            }

            public void Signal() // 차량용 신호등 조립
            {
                Part(Iron, .36f, .049f, .038f, .212f, .098f, .261f); // 신호등 기초 설치
                Part(Steel, .36f, .528f, .038f, .086f, .915f, .119f, PrimitiveType.Cylinder); // 신호 기둥 설치
                Part("E9A746", .36f, .205f, .038f, .099f, .138f, .135f, PrimitiveType.Cylinder); // 보행자용 노란 띠 추가
                Part(Iron, .36f, .433f, -.057f, .135f, .182f, .128f); // 신호 제어함 부착
                Part("+FF664B", .36f, .471f, -.129f, .066f, .047f, .02f); // 보행자 대기 표시
                Part(Steel, -.01f, .87f, .038f, .818f, .052f, .085f); // 수평 지지대 설치
                Part(Night, -.205f, .867f, -.063f, .529f, .181f, .212f); // 신호등 외함 설치
                for (int i = -1; i <= 1; i++) // 신호등 렌즈 세 개 순회
                {
                    float x = -.205f + i * .165f; // 렌즈의 가로 위치 계산
                    string lens = i == 1 ? "+52F5BE" : i == 0 ? "88663A" : "873F44"; // 녹색 점등과 렌즈 색상 설정
                    Part(Iron, x, .866f, -.165f, .149f, .151f, .122f, PrimitiveType.Sphere); // 렌즈 테두리 배치
                    Part(lens, x, .879f, -.19f, .105f, .108f, .128f, PrimitiveType.Sphere); // 전면 신호 렌즈 부착
                    Part(lens, x, .962f, -.116f, .1f, .018f, .102f, PrimitiveType.Cylinder); // 상단 신호색 표시
                }
            }

            public void Car() // 주차 차량 조립
            {
                Part(Night, 0, .2f, 0, .799f, .262f, .873f); // 차체 하부 배치
                Part("718499", 0, .422f, 0, .852f, .352f, .865f); // 청회색 차체 생성
                Part("8196AB", 0, .437f, 0, .736f, .299f, .935f); // 앞뒤 범퍼 부착
                Part(Iron, 0, .663f, .027f, .708f, .259f, .498f); // 차량 창틀 조립
                Part(Glass, 0, .777f, .028f, .679f, .139f, .523f); // 차량 유리 부착
                Part("A8B7C3", 0, .874f, .051f, .607f, .121f, .279f); // 차량 지붕 설치
                Part("90A6BA", 0, .621f, -.339f, .683f, .07f, .21f); // 보닛 색상 표현
                Part(Blue, 0, .853f, -.183f, .56f, .017f, .042f); // 앞 유리 반사광 추가
                Part(Night, 0, .389f, -.473f, .445f, .118f, .022f); // 전면 흡기구 배치
                foreach (int s in new[] { -1, 1 }) // 차량 좌우 측면 순회
                {
                    Part(White, .298f * s, .487f, -.467f, .133f, .089f, .034f); // 흰색 전조등 배치
                    Part("+EF6256", .293f * s, .484f, .465f, .127f, .082f, .036f); // 붉은 제동등 배치
                    Part(Steel, .415f * s, .69f, -.153f, .128f, .076f, .053f); // 사이드미러 부착
                    for (int t = -1; t <= 1; t += 2) // 앞뒤 바퀴 순회
                    {
                        Part("1A2029", .388f * s, .197f, .281f * t, .142f, .394f, .183f, PrimitiveType.Sphere); // 타이어 배치
                        Part(Stone, .451f * s, .194f, .281f * t, .044f, .205f, .091f, PrimitiveType.Sphere); // 은색 휠 부착
                    }
                }
            }

            public void Bench() // 목재 벤치 조립
            {
                foreach (int s in new[] { -1, 1 }) // 좌우 지지대 순회
                {
                    Part(Iron, .332f * s, .231f, 0, .061f, .462f, .455f); // 좌석 하부 다리 설치
                    Part(Iron, .332f * s, .684f, .267f, .056f, .558f, .069f); // 등받이 지지대 설치
                    Part(Steel, .377f * s, .549f, -.022f, .038f, .283f, .048f); // 팔걸이 기둥 설치
                    Part(Iron, .377f * s, .678f, .071f, .064f, .061f, .434f); // 팔걸이 연결
                }
                for (int i = -1; i <= 1; i++) // 좌판 널빤지 세 장 순회
                {
                    Part(i == 0 ? "C08A53" : "D89F61", 0, .456f, -.031f + i * .168f, .884f, .087f, .148f); // 같은 간격으로 좌판 배치
                }
                Part("B67343", 0, .755f, .225f, .887f, .137f, .061f); // 등받이 하단 목재 배치
                Part("DC9F64", 0, .919f, .225f, .887f, .131f, .061f); // 등받이 상단 목재 배치
            }
        }
    }
}
