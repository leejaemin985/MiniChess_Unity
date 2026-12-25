// 점령지 별 크리스탈. 텍스처에 그려진 밝은 모서리 선을 살려 그 선만 HDR 로 빛나게 한다(모바일: 텍스처 샘플 1번, 그림자 없음).
//   - 몸체: 텍스처 색 × 면 밝기(햇빛 쪽일수록 밝게). 바닥에 눕혀 위에서 보는 물체라, 시선 방향으로 밝히는 Crystal 셰이더를 쓰면 면이 뭉개진다.
//   - 빛남: 텍스처가 _LineStart ~ _LineEnd 보다 밝은 곳(모서리 선)에 _GlowColor × _GlowIntensity 를 더한다 → 이 부분이 Bloom 으로 번진다.
//   - 맥동: GlowHalo 와 같은 식(위치로 정한 위상)이라 바닥 빛과 함께 밝아졌다 어두워진다.
Shader "MiniChess/CaptureCrystal"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Albedo", 2D) = "white" {}
        _BodyColor ("Body Tint", Color) = (0.45, 0.8, 1, 1)
        _BodyBrightness ("Body Brightness", Range(0, 3)) = 1.1
        _FacetContrast ("Facet Contrast", Range(0, 1)) = 0.6

        [Header(Glow)]
        [HDR] _GlowColor ("Glow Color", Color) = (0.2, 0.62, 1, 1)
        _GlowIntensity ("Glow Intensity (HDR, blooms)", Range(0, 10)) = 3
        _LineStart ("Line Start (texture brightness)", Range(0, 1)) = 0.45
        _LineEnd ("Line End", Range(0, 1)) = 0.85
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.2
        _PulseSpeed ("Pulse Speed", Range(0, 5)) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BodyColor;
            half _BodyBrightness;
            half _FacetContrast;
            half4 _GlowColor;
            half _GlowIntensity;
            half _LineStart;
            half _LineEnd;
            half _PulseAmount;
            half _PulseSpeed;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half2 fogAndPulse : TEXCOORD2; // x = 안개, y = 맥동 밝기 배율
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogAndPulse.x = ComputeFogFactor(output.positionCS.z);
                float phase = dot(TransformObjectToWorld(float3(0, 0, 0)), float3(1.7, 0.0, 2.3));
                output.fogAndPulse.y = 1.0 + _PulseAmount * sin(_Time.y * _PulseSpeed + phase);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half brightness = LinearToSRGB(Luminance(albedo)).r;

                half facet = saturate(dot(normalize(input.normalWS), GetMainLight().direction));
                half3 color = albedo * _BodyColor.rgb * (_BodyBrightness * lerp(1.0, facet * 1.5, _FacetContrast));

                half edge = smoothstep(_LineStart, _LineEnd, brightness);
                color += _GlowColor.rgb * (edge * _GlowIntensity * input.fogAndPulse.y);

                return half4(MixFog(color, input.fogAndPulse.x), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
