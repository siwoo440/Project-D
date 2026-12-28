Shader "ProjectD/CitySurface" // 셀 채색과 노면 표시
{
    Properties // 모형과 도로 구분
    {
        _BaseColor("도색", Color) = (1,1,1,1) // 기본 도색
        _Mode("모형 또는 노면", Float) = 0 // 모형 0·도로 1
    }
    SubShader // URP 렌더링
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" } // 불투명 표면
        Pass // 기본 조명
        {
            Tags { "LightMode"="UniversalForward" } // 셀 채색 패스
            HLSLPROGRAM // 정점과 픽셀 처리
            #pragma vertex Vert // 월드와 타일 좌표
            #pragma fragment Frag // 화면 색 계산
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE // 주광 그림자
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl" // 좌표 변환
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl" // 광원 정보
            CBUFFER_START(UnityPerMaterial) // 재질 매개변수
                float4 _BaseColor; // 모형 표면색
                float _Mode; // 도로 표시 설정
            CBUFFER_END // 버퍼 경계
            struct Varying // 정점 전달 정보
            {
                float4 position : SV_POSITION; // 클립 공간 위치
                float3 world : TEXCOORD0; // 월드 좌표 고정
                float3 normal : TEXCOORD1; // 면 방향
                float3 tile : TEXCOORD2; // 도안 위치와 종류
            };
            Varying Vert(float3 p : POSITION, float3 normal : NORMAL, float3 uv : TEXCOORD0) // 정점 변환
            {
                Varying o; // 정점 출력 정보
                o.world = TransformObjectToWorld(p); // 월드 위치 계산
                o.position = TransformWorldToHClip(o.world); // 카메라 투영
                o.normal = TransformObjectToWorldNormal(normal); // 법선 변환
                o.tile = uv; // 타일 좌표 유지
                return o; // 투영 결과
            }
            float Hash(float2 p) // 타일별 색 변화
            {
                float3 v = frac(float3(p.xyx) * .1031); // 좌표 범위 축소
                v += dot(v, v.yzx + 33.33); // 두 축 혼합
                return frac((v.x + v.y) * v.z); // 난수 범위 조정
            }
            float stripe(float d, float w) // 선 경계 완화
            {
                float edge = max(.004, fwidth(d)*.55); // 한 화소 폭
                return 1-smoothstep(w-edge,w+edge,abs(d)); // 선의 가장자리 처리
            }
            float3 Pavement(float3 tile, float2 world) // 종류별 노면
            {
                float2 p = tile.xy - .5; // 타일 중심 원점
                int id = (int)round(tile.z); // 도안 번호 복원
                float variation = Hash(floor(world+.5)); // 칸별 색상 차이
                float grain = Hash(floor(world*47)); // 표면 입자
                float3 c = lerp(float3(.112,.133,.192),float3(.147,.161,.224),variation); // 보랏빛 아스팔트
                float3 white = float3(.75,.80,.82); // 흰색 도료
                float mark = 0; // 표시 없는 도로
                if (id == 1) c = lerp(c,float3(.99,.54,.088),stripe(abs(p.y)-.058,.024)); // 이중 황색선
                if (id == 2) mark = stripe(p.y,.028)*stripe(p.x,.29); // 차선 점선
                if (id == 3) mark = stripe(p.x,.36)*stripe(abs(p.y)-.25,.146); // 횡단보도 줄무늬
                if (id == 9) mark = stripe(p.x,.054); // 진입 정지선
                if (id >= 5 && id <= 8) // 보도 구역
                {
                    float2 grid = frac((p+.5)*float2(3,3)); // 작은 판석 무늬
                    float gap = min(min(grid.x,1-grid.x),min(grid.y,1-grid.y)); // 줄눈과 거리
                    c = lerp(float3(.30,.325,.435),float3(.475,.427,.45),.33+.38*variation); // 보도 색상
                    c *= .69+.31*smoothstep(0,.057,gap); // 판석 사이 틈
                    if (id == 7) c *= float3(.85,.94,1.08); // 광장 블록
                    if (id == 6 || id == 8) // 보도 경계 처리
                    {
                        c = lerp(c,float3(.135,.15,.205),stripe(p.y+.45,.05)); // 배수 홈
                        c = lerp(c,float3(.65,.62,.58),stripe(p.y+.346,.061)); // 경계석 반사광
                        c = lerp(c,float3(.92,.56,.10),stripe(p.y+.19,.057)*stripe(p.x,.37)); // 노란 점자 블록
                        if (id == 8 && abs(p.x)<.245 && p.y<-.235) c = lerp(float3(.03,.042,.065),float3(.26,.31,.38),stripe(frac(p.x*14)-.5,.14)); // 금속 배수구
                    }
                }
                c = lerp(c,white,mark*(.82+.18*grain)); // 도료와 노면 혼합
                c *= .93+.12*grain+.065*Hash(floor(world*7)); // 잔입자 색 변화
                float seam = max(abs(p.x),abs(p.y)); // 타일 경계 계산
                return c*(1-.23*smoothstep(.486,.505,seam)); // 외곽선 명암
            }
            half4 Frag(Varying i) : SV_Target // 조명과 셀 음영
            {
                float3 n = normalize(i.normal); // 법선 정규화
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world)); // 방향 광원 조회
                float shadow = sun.shadowAttenuation; // 가림 정도
                float3 light = lerp(float3(.50,.62,.86),float3(1.08,1.015,.99),shadow); // 햇빛과 그늘 색상
                if (_Mode>.5) return half4(Pavement(i.tile,i.world.xz)*light,1); // 노면 최종 출력
                float nl = dot(n,sun.direction); // 주광과 면의 각도
                float band = .48+.33*smoothstep(-.14,-.10,nl)+.38*smoothstep(.45,.49,nl); // 3단계 셀 명암
                float facing = saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world))); // 카메라 방향 비교
                float3 c = _BaseColor.rgb*band*light + float3(.009,.012,.025); // 푸른 반사광
                c *= lerp(.48,1,smoothstep(.04,.18,facing)); // 윤곽 먹선
                return half4(c,1); // 모형 표면색 출력
            }
            ENDHLSL // 표면 계산 경계
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster" // 지면 그림자 투사
    }
}
