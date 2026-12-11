// 포탈 창(실 관문): 반대쪽 관문 너머를 찍은 렌더텍스처(_PortalTex, 렌더러별 프로퍼티)를 물결처럼 일렁이게 그린다. 조명, 그림자 없음.
//   두 관문이 머티리얼 하나를 같이 쓰고, 그림만 렌더러별 프로퍼티(ThreadPortalEffect 가 넣음)로 다르게 넘긴다.
//   물결: 읽는 자리(UV)를 네모 중앙에서 바깥 방향으로 사인 물결만큼 밀어, 중앙에서 가장자리로 원형 물결이 퍼진다(텍스처 없음).
//   타원 마스크: 네모에 꽉 차는 타원(_MaskRadius 배) 밖은 그리지 않는다. 네모를 세로로 늘려 두면 세로 타원이 된다. 경계는 실 테두리(PortalRim)가 덮는다.
//   열림(PortalOpening 이 _PortalTex 처럼 렌더러별 프로퍼티로 움직인다. 기본값은 다 열린 모습):
//     - _SeamLength(0 ~ 1): 타원 위 끝에서 아래로 이만큼만 보인다. 솔기가 위에서 아래로 그어진다.
//     - _OpenWidth(0 ~ 1): 타원 가로 반지름 비율. 가는 솔기에서 좌우로 벌어져 타원이 된다.
//     - 보이는 자리의 경계에서 _EdgeWidth(m) 안쪽은 _EdgeColor 로 빛난다(세기 _EdgeGlow). 솔기가 가늘 땐 전체가 빛나 빛줄기로 보인다.
//   경계 거리는 m 단위다. 네모 메시가 1 x 1 이라고 보고(내장 Quad, 1 유닛 스프라이트) 오브젝트 크기를 월드 행렬의 축 길이에서 얻는다.
Shader "MiniChess/PortalView"
{
    Properties
    {
        _PortalTex ("Portal Tex (도착 자리 렌더텍스처)", 2D) = "black" {}
        _WaveAmplitude ("Wave Amplitude (물결 세기, UV)", Range(0, 0.1)) = 0.02
        _WaveFrequency ("Wave Frequency (중앙에서 가장자리까지 물결 수)", Float) = 3
        _WaveSpeed ("Wave Speed (물결 흐르는 속도, 번/초)", Float) = 1.5
        _MaskRadius ("Mask Radius (네모에 꽉 차는 타원 대비)", Range(0.5, 1)) = 0.96

        [Header(Opening)]
        _SeamLength ("Seam Length (위에서 아래로 보이는 비율)", Range(0, 1)) = 1
        _OpenWidth ("Open Width (가로 반지름 비율)", Range(0, 1.5)) = 1
        [HDR] _EdgeColor ("Edge Color (경계 발광 색)", Color) = (1.1235, 2.2471, 3.7451, 1)
        _EdgeWidth ("Edge Width (경계 발광 폭, m)", Range(0.001, 0.2)) = 0.04
        _EdgeGlow ("Edge Glow (경계 발광 세기)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PortalView"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_PortalTex);
            SAMPLER(sampler_PortalTex);

            CBUFFER_START(UnityPerMaterial)
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaveSpeed;
                float _MaskRadius;
                float _SeamLength;
                float _OpenWidth;
                half4 _EdgeColor;
                float _EdgeWidth;
                float _EdgeGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 size : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                float4x4 world = GetObjectToWorldMatrix();
                output.size = float2(length(world._m00_m10_m20), length(world._m01_m11_m21));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 보이는 자리: 가로 반지름을 _OpenWidth 배로 줄인 타원 중, 솔기 끝(cut) 위쪽. edge = 그 경계까지 거리(m, 안쪽 +).
                // 가로 경계는 같은 높이에서 타원 가장자리까지 가로 거리로 잰다(솔기가 좌우로 벌어지므로 가로가 주 경계다).
                float2 d = input.uv - 0.5;
                float2 p = d * input.size;
                float2 radius = 0.5 * _MaskRadius * input.size * float2(_OpenWidth, 1.0);
                float row = p.y / radius.y;
                float halfWidth = radius.x * sqrt(saturate(1.0 - row * row));
                float cut = radius.y * (1.0 - 2.0 * _SeamLength);
                float edge = min(halfWidth - abs(p.x), p.y - cut);
                clip(abs(row) < 1.0 ? edge : -1.0);

                // 중앙에서 r 만큼 떨어진 자리를 바깥 방향으로 민다. 위상이 r * 2F - t 라 시간이 갈수록 물결 마루가 바깥으로 나간다.
                // 중앙 바로 근처는 방향이 정해지지 않아 한 점으로 오그라들어 보이므로 세기를 줄인다.
                float r = length(d);
                float wave = sin((r * 2.0 * _WaveFrequency - _Time.y * _WaveSpeed) * 2.0 * PI);
                float2 uv = saturate(input.uv + d / max(r, 1e-4) * wave * _WaveAmplitude * saturate(r * 8.0));
                half3 rgb = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, uv).rgb;

                half glow = saturate(1.0 - edge / _EdgeWidth);
                glow *= glow * _EdgeGlow;
                rgb = rgb * saturate(1.0 - glow) + _EdgeColor.rgb * glow;
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
