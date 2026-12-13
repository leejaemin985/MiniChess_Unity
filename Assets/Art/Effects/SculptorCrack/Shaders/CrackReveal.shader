// 조각가 평타의 공간 균열(CrackReveal) 셰이더. 금 무늬 텍스처를 판(쿼드)에 입혀 허공에 금이 가는 모습을 그린다.
//   무늬 세기 = 텍스처 알파 × 가장 밝은 채널(알파에 금이 있는 텍스처, 검은 바탕에 흰 금인 텍스처 둘 다 쓰게).
//   _Reveal(0 ~ 1)만큼 금이 드러난다. _Mode 0 = 판 가운데에서 바깥으로(방사형 금), 1 = UV x 0 에서 1 로(한쪽 끝에서 뻗어 가는 금).
//   드러나는 앞쪽 가장자리(_Edge 폭)는 _EdgeGlow 만큼 더 밝다. _Fade 로 전체를 흐린다(사라질 때).
//   블렌드는 One / OneMinusSrcAlpha(미리 곱한 알파): 색은 빛처럼 더해지고, 알파(_Cover × 무늬)만큼만 뒤를 덮는다.
//   _Reveal, _Fade 는 스크립트(ChiselCrack)가 MaterialPropertyBlock 으로 매 프레임 넣는다.
Shader "MiniChess/CrackReveal"
{
    Properties
    {
        _MainTex ("Crack Texture (금 무늬)", 2D) = "white" {}
        [HDR] _Color ("Color (금 색)", Color) = (0.9, 1.8, 3, 1)
        [Enum(Radial, 0, Linear, 1)] _Mode ("Mode (0 = 가운데에서 바깥, 1 = UV x 방향)", Float) = 0
        _Reveal ("Reveal (드러난 정도)", Range(0, 1)) = 1
        _Edge ("Edge (드러나는 앞쪽 가장자리 폭)", Range(0.01, 0.5)) = 0.12
        _EdgeGlow ("Edge Glow (앞쪽 가장자리 추가 밝기)", Float) = 1.5
        _Fade ("Fade (전체 세기)", Range(0, 1)) = 1
        _Cover ("Cover (무늬가 뒤를 덮는 정도, 0 = 빛만 더함)", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CrackReveal"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Mode;
                float _Reveal;
                float _Edge;
                float _EdgeGlow;
                float _Fade;
                float _Cover;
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
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(input.uv, _MainTex));
                half crack = tex.a * max(tex.r, max(tex.g, tex.b));

                // 드러나는 기준 거리: 방사형은 가운데에서 모서리(0 ~ 1), 선형은 UV x
                float d = _Mode < 0.5 ? length(input.uv - 0.5) * 2.0 : input.uv.x;
                float front = _Reveal * (1.0 + _Edge);
                float shown = saturate((front - d) / _Edge);
                float edge = saturate(1.0 - abs(front - _Edge * 0.5 - d) / _Edge);

                half a = crack * shown * _Fade;
                half3 rgb = _Color.rgb * (1.0 + _EdgeGlow * edge) * a;
                return half4(rgb, a * _Cover);
            }
            ENDHLSL
        }
    }
}
