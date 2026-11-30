// 이단심판관 평타 피격: 갑옷에서 튀는 금속 파편(파티클 Mesh). KriptoFX RFX4_CutoutBorder 를 참고했다.
//   어두운 쇠 바탕에 메인 라이트 확산광과 금속 반짝임을 얹는다(RFX4 전용 조명 스크립트 없이 URP 메인 라이트만 쓴다).
//   파티클 알파(Color over Lifetime)가 줄면 텍스처 알파가 낮은 곳부터 깎여 사라지고, 깎이는 테두리가 달군 쇠처럼 빛난다(_BorderColor).
Shader "MiniChess/InquisitorHitShard"
{
    Properties
    {
        _Color ("Color (쇠 바탕)", Color) = (0.35, 0.35, 0.38, 1)
        _MainTex ("Albedo (RGB) Cutout (A)", 2D) = "white" {}
        _Ambient ("Ambient", Range(0, 1)) = 0.35
        [HDR] _GlintColor ("Glint Color (금속 반짝임)", Color) = (1.5, 1.3, 1, 1)
        _GlintPower ("Glint Sharpness", Range(2, 64)) = 16
        [HDR] _BorderColor ("Border Color (깎이는 테두리)", Color) = (3, 1.6, 0.25, 1)
        _CutoutThickness ("Border Thickness", Range(0, 0.3)) = 0.06
        _Cutoff ("Cutoff", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HitShard"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _MainTex_ST;
                half _Ambient;
                half4 _GlintColor;
                half _GlintPower;
                half4 _BorderColor;
                half _CutoutThickness;
                half _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color;

                // 파티클 알파가 줄수록 기준이 올라가 알파가 낮은 곳부터 깎인다.
                half cutoff = _Cutoff + (1.0 - input.color.a);
                clip(tex.a - cutoff);

                Light light = GetMainLight();
                float3 normal = normalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half diffuse = saturate(dot(normal, light.direction));
                half glint = pow(saturate(dot(normal, normalize(light.direction + view))), _GlintPower);

                half3 color = tex.rgb * input.color.rgb * (_Ambient + diffuse * light.color) + glint * _GlintColor.rgb * light.color;
                // 깎이는 경계 바로 안쪽은 달군 쇠처럼 빛난다.
                color += _BorderColor.rgb * step(tex.a, cutoff + _CutoutThickness);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
