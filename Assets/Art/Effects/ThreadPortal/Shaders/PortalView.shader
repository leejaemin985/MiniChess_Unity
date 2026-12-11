// 포탈 창(실 관문): 반대쪽 관문 너머를 찍은 렌더텍스처(_PortalTex, 렌더러별 프로퍼티)를 물결처럼 일렁이게 그린다. 조명, 그림자 없음.
//   두 관문이 머티리얼 하나를 같이 쓰고, 그림만 렌더러별 프로퍼티(ThreadPortalEffect 가 넣음)로 다르게 넘긴다.
//   물결: 읽는 자리(UV)를 네모 중앙에서 바깥 방향으로 사인 물결만큼 밀어, 중앙에서 가장자리로 원형 물결이 퍼진다(텍스처 없음).
//   타원 마스크: 네모에 꽉 차는 타원(_MaskRadius 배) 밖은 그리지 않는다. 네모를 세로로 늘려 두면 세로 타원이 된다. 경계는 실 테두리(PortalRim)가 덮는다.
Shader "MiniChess/PortalView"
{
    Properties
    {
        _PortalTex ("Portal Tex (도착 자리 렌더텍스처)", 2D) = "black" {}
        _WaveAmplitude ("Wave Amplitude (물결 세기, UV)", Range(0, 0.1)) = 0.02
        _WaveFrequency ("Wave Frequency (중앙에서 가장자리까지 물결 수)", Float) = 3
        _WaveSpeed ("Wave Speed (물결 흐르는 속도, 번/초)", Float) = 1.5
        _MaskRadius ("Mask Radius (네모에 꽉 차는 타원 대비)", Range(0.5, 1)) = 0.96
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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 중앙에서 r 만큼 떨어진 자리를 바깥 방향으로 민다. 위상이 r * 2F - t 라 시간이 갈수록 물결 마루가 바깥으로 나간다.
                // 중앙 바로 근처는 방향이 정해지지 않아 한 점으로 오그라들어 보이므로 세기를 줄인다.
                float2 d = input.uv - 0.5;
                float r = length(d);
                clip(_MaskRadius * 0.5 - r);
                float wave = sin((r * 2.0 * _WaveFrequency - _Time.y * _WaveSpeed) * 2.0 * PI);
                float2 uv = saturate(input.uv + d / max(r, 1e-4) * wave * _WaveAmplitude * saturate(r * 8.0));
                return half4(SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, uv).rgb, 1);
            }
            ENDHLSL
        }
    }
}
