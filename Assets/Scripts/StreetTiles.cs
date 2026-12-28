using System; // 타일 이름
using System.Collections.Generic; // 메시 구성 목록
using UnityEngine; // 정점과 회전
using UnityEngine.Rendering; // 그림자와 인덱스

namespace ProjectD // 바닥 표시
{
    public static class StreetTiles // 한 칸과 전장 조립
    {
        static readonly Vector3[] corners = { new(-.5f,0,-.5f), new(-.5f,0,.5f), new(.5f,0,.5f), new(.5f,0,-.5f) }; // 1×1 모서리
        public static Mesh Single(StreetPlan.Tile kind) => Build(kind.ToString(), 0, 0, kind); // 개별 타일
        public static Mesh Board(TrainingMap map) => Build("Streets", map.halfWidth, map.halfDepth, null); // 전장 전체
        static Mesh Build(string label, int halfWidth, int halfDepth, StreetPlan.Tile? single) // 정점과 종류 배치
        {
            int count = (2 * halfWidth + 1) * (2 * halfDepth + 1); // 전체 칸 수
            var vertices = new Vector3[count * 4]; // 네 꼭짓점
            var tex = new List<Vector3>(count * 4); // 무늬 좌표와 종류
            var triangles = new int[count * 6]; // 삼각형 두 개
            int tile = 0; // 현재 칸 번호
            for (int z = -halfDepth; z <= halfDepth; z++) // 세로 순회
            {
                for (int x = -halfWidth; x <= halfWidth; x++) // 가로 순회
                {
                    int turn = 0; // 기본 방향
                    var kind = single ?? StreetPlan.Ground(new Vector2Int(x,z), out turn); // 노면과 회전
                    int v = tile * 4, t = tile * 6; // 버퍼 위치
                    for (int j = 0; j < 4; j++) // 타일의 각 모서리
                    {
                        vertices[v + j] = new Vector3(x,0,z) + corners[j]; // 경계가 맞닿는 정점
                        var local = corners[(j + 4 - turn) % 4]; // 직각 회전 좌표
                        tex.Add(new Vector3(.5f + local.x, .5f + local.z, (float)kind)); // 도안 번호
                    }
                    triangles[t] = triangles[t + 3] = v; // 공유 모서리
                    triangles[t + 1] = v + 1; // 좌측 상단
                    triangles[t + 2] = triangles[t + 4] = v + 2; // 대각선 꼭짓점
                    triangles[t + 5] = v + 3; // 우측 하단
                    tile++; // 다음 칸
                }
            }
            var mesh = new Mesh { name = label, indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; // 크기별 인덱스 형식
            mesh.vertices = vertices; // 지표 정점
            mesh.SetUVs(0, tex); // 타일 정보
            mesh.triangles = triangles; // 면 순서
            mesh.RecalculateNormals(); // 법선 계산
            mesh.RecalculateBounds(); // 표시 범위 갱신
            return mesh; // 생성한 메시 반환
        }
        public static Material RoadMaterial() // 도로 전용 재질
        {
            var mat = new Material(Resources.Load<Shader>("CitySurface")) { name = "Street" }; // 공통 셀 채색
            mat.SetFloat("_Mode", 1); // 도로 표시 모드
            return mat; // 재질 반환
        }
    }
}
