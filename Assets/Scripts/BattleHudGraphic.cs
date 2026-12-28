using UnityEngine; // 화면 좌표와 색상 참조
using UnityEngine.UI; // 캔버스 메시 구성

namespace ProjectD // 전투 화면 그래픽 구분
{
    public sealed class BattleHudGraphic : MaskableGraphic // 패널과 조작 기호 표시
    {
        public enum Mark { Panel, Crew, Energy, Focus, Fast, Pause, Play, Menu, Upgrade, Aim } // 기호 유형 목록
        Mark mark; // 표시할 기호
        Color edge; // 패널 테두리 색
        float line, cut; // 선 두께와 모따기 길이

        public void Style(Mark symbol, Color fill, Color stroke = default, float width = 1.5f, float corner = 7) // 패널 외형 변경
        {
            if (mark == symbol && color == fill && edge == stroke && line == width && cut == corner) return; // 같은 스타일 갱신 생략
            mark = symbol; // 기호 선택
            color = fill; // 바탕색 적용
            edge = stroke; // 테두리 색 적용
            line = width; // 선 두께 설정
            cut = corner; // 모서리 길이 설정
            SetVerticesDirty(); // 정점 갱신 요청
        }

        protected override void OnPopulateMesh(VertexHelper mesh) // 패널과 기호 메시 생성
        {
            mesh.Clear(); // 이전 메시 제거
            Rect r = rectTransform.rect; // 실제 표시 영역
            if (mark == Mark.Panel) // 패널 바탕과 테두리 분리
            {
                for (int inset = 0; inset < 2; inset++) // 내부와 외부 윤곽 순회
                {
                    float d = line * inset; // 선 두께에 따른 안쪽 여백
                    float x = r.xMin + d, y = r.yMin + d, w = r.width - 2*d, h = r.height - 2*d; // 테두리 안쪽 좌표와 크기
                    float c = Mathf.Min(cut - d * .55f, Mathf.Min(w, h) * .35f); // 모서리 겹침 방지
                    Vector2[] corners = { new(c, h), new(w-c, h), new(w, h-c), new(w, c), new(w-c, 0), new(c, 0), new(0, c), new(0, h-c) }; // 깎은 모서리 좌표
                    foreach (var p in corners) mesh.AddVert(new Vector3(x+p.x, y+p.y), edge, Vector2.zero); // 테두리 정점 추가
                    if (inset == 0) continue; // 외부 윤곽의 채움 생략
                    foreach (var p in corners) // 세로 방향 명도 변화
                    {
                        float shade = .72f + .28f * p.y / h; // 높이별 밝기 계산
                        mesh.AddVert(new Vector3(x+p.x, y+p.y), new Color(color.r*shade, color.g*shade, color.b*shade, color.a), Vector2.zero); // 동일한 투명도의 정점 추가
                    }
                }
                for (int i = 0; i < 8; i++) // 테두리 여덟 변 연결
                {
                    int j = (i + 1) % 8; // 마지막 변과 첫 변 연결
                    mesh.AddTriangle(i, j, i+8); // 바깥쪽 삼각형 추가
                    mesh.AddTriangle(j, j+8, i+8); // 안쪽 삼각형 추가
                }
                for (int i = 1; i < 7; i++) mesh.AddTriangle(16, 16+i, 17+i); // 패널 내부 채우기
                return; // 추가 기호 그리기 생략
            }
            void Shape(params float[] xy) // 24단위 기호 좌표 변환
            {
                int index = mesh.currentVertCount; // 도형 첫 정점 번호
                for (int i = 0; i < xy.Length; i += 2) // 가로와 세로 좌표 순회
                {
                    mesh.AddVert(new Vector3(r.xMin + xy[i] * r.width / 24, r.yMax - xy[i+1] * r.height / 24), color, Vector2.zero); // 화면 기준 정점 추가
                }
                for (int i = 1; i < xy.Length/2 - 1; i++) mesh.AddTriangle(index, index+i, index+i+1); // 볼록 다각형 삼각 분할
            }
            void Block(float x, float y, float w, float h) => Shape(x,y, x+w,y, x+w,y+h, x,y+h); // 공통 직사각형 막대
            switch (mark) // 유형별 기호 구성
            {
                case Mark.Crew: // 인력 표시
                    Shape(5,4, 7,2, 11,2, 13,4, 13,8, 11,10, 7,10, 5,8); // 앞사람 머리
                    Shape(1,21, 2,15, 6,12, 12,12, 16,15, 17,21); // 앞사람 어깨
                    Shape(15,5, 19,5, 21,7, 21,10, 19,12, 15,12); // 뒷사람 머리
                    Shape(17,14, 20,14, 23,16, 23,21, 19,21); // 뒷사람 어깨
                    break; // 인력 기호 확정
                case Mark.Energy: // 에너지 표시
                    Shape(12,1, 20,1, 12,14, 3,14); // 번개 윗부분
                    Shape(11,10, 21,10, 7,24); // 번개 아랫부분
                    break; // 번개 기호 확정
                case Mark.Focus: // 기력 표시
                    Block(0,11,6,3); // 왼쪽 기준선
                    Shape(5,11, 9,2, 11,5, 7,14, 5,14); // 첫 상승 구간
                    Shape(9,2, 11,2, 16,21, 13,21); // 파형 하강 구간
                    Shape(13,21, 18,10, 20,12, 16,21); // 두 번째 상승 구간
                    Block(18,10,6,3); // 오른쪽 기준선
                    break; // 기력 기호 확정
                case Mark.Fast: // 배속 표시
                    Shape(1,4, 11,12, 1,20); // 첫 삼각형
                    Shape(12,4, 22,12, 12,20); // 두 번째 삼각형
                    break; // 배속 기호 확정
                case Mark.Pause: // 일시정지 표시
                    Block(5,4,5,16); // 왼쪽 막대
                    Block(14,4,5,16); // 오른쪽 막대
                    break; // 정지 기호 확정
                case Mark.Play: // 전투 재개 표시
                    Shape(5,3, 21,12, 5,21); // 오른쪽 진행 방향
                    break; // 재개 기호 확정
                case Mark.Menu: // 메뉴 표시
                    for (int i = 0; i < 3; i++) Block(2,4+i*7,20,2.5f); // 가로 막대 세 줄
                    break; // 메뉴 기호 확정
                case Mark.Upgrade: // 강화 표시
                    for (int i = 3; i <= 12; i += 9) // 두 화살표 간격
                    {
                        Shape(2,i+6, 12,i, 12,i+4, 2,i+10); // 왼쪽 대각선
                        Shape(12,i, 22,i+6, 22,i+10, 12,i+4); // 오른쪽 대각선
                    }
                    break; // 강화 기호 확정
                case Mark.Aim: // 지휘소 초점 표시
                    Block(10,0,4,7); // 위 눈금
                    Block(10,17,4,7); // 아래 눈금
                    Block(0,10,7,4); // 왼쪽 눈금
                    Block(17,10,7,4); // 오른쪽 눈금
                    Block(10,10,4,4); // 추적 중심점
                    break; // 초점 기호 확정
            }
        }
    }
}
