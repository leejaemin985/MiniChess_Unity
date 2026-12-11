// 재봉사의 마법 실(MagicThread) 셰이더. LineRenderer(textureMode Stretch, 카메라를 보는 띠)에 쓴다. 실 관문 테두리(PortalRim)도 이 셰이더를 쓴다.
//   궁수 저격 조준선(T_Snipe_Tracer)의 밝기 분포를 식으로 옮기고 번짐을 얹었다. 무늬나 움직이는 빛 없이 한 가지 색으로만 빛난다.
//   UV: y = 띠를 가로질러 0 ~ 1. 정점 색 = LineRenderer 색(알파 = 세기, 실 끝을 흐리게 할 때 색 그라디언트 알파로).
//   - 몸통: 가운데 _CoreWidth 안쪽만 고르게 밝고 가장자리에서 날카롭게 떨어지는 가는 줄(조준선의 날카로운 가운데).
//     _Color × _CoreIntensity. 1 을 넘는 채널은 잘려서 가운데가 하얗게 바랜다(블룸 없이 빛나 보이게).
//   - 번짐: 가운데에서 바깥으로 지수로 옅어지는 같은 색 빛(조준선의 긴 꼬리). 띠 가장자리에서 0 이 되게 한다.
//   기본값(몸통 폭 0.2, 번짐 줄어듦 4.8, 번짐 밝기 0.9)이 조준선 텍스처와 거의 같은 분포다.
//   블렌드는 One / OneMinusSrcAlpha(미리 곱한 알파): 색은 빛처럼 더해지고, 알파(_Cover × 번짐)만큼만 뒤를 덮는다.
//   _Cover 0 이면 조준선처럼 빛만 더하고, 올리면 밝은 바닥에서도 실이 묻히지 않는다. 깊이는 정상으로 처리해 몸 뒤로 가는 실은 가려진다.
//   평면 자르기(_PLANE_CLIP 키워드, 포탈 통과용, 공용 코드 PlaneClip.hlsl): 실을 든 유닛이 관문을 지날 때 평면 너머의 실을 지우고,
//   평면을 꿰뚫는 자리를 _ClipGlowColor(HDR)로 실 모양 그대로 더 밝힌다.
Shader "MiniChess/MagicThread"
{
    Properties
    {
        [HDR] _Color ("Color (실 색)", Color) = (0.3, 0.6, 1, 1)
        _CoreIntensity ("Core Intensity (몸통 밝기, 1 을 넘으면 가운데가 하얗게 바램)", Float) = 1.5
        _CoreWidth ("Core Width (띠 폭 대비 밝은 줄 폭)", Range(0.02, 1)) = 0.2
        _GlowIntensity ("Glow Intensity (번짐 밝기)", Float) = 0.9
        _GlowFalloff ("Glow Falloff (클수록 번짐이 빨리 옅어진다)", Range(0.5, 20)) = 4.8
        _Cover ("Cover (번짐이 뒤를 덮는 정도, 0 = 빛만 더함)", Range(0, 1)) = 0.35

        [Header(Plane Clip)]
        _ClipPlane ("Clip Plane (xyz 법선 = 지우는 쪽, w = -dot(법선, 평면 위 점))", Vector) = (0, 1, 0, -1000)
        [HDR] _ClipGlowColor ("Clip Glow Color (평면에 닿는 자리 발광)", Color) = (0.45, 0.9, 1.5, 1)
        _ClipGlowWidth ("Clip Glow Width (발광 폭, m)", Range(0, 0.3)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "MagicThread"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _PLANE_CLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _CoreIntensity;
                float _CoreWidth;
                float _GlowIntensity;
                float _GlowFalloff;
                float _Cover;
                float4 _ClipPlane;
                half4 _ClipGlowColor;
                float _ClipGlowWidth;
            CBUFFER_END

            #include "Assets/Art/Shared/Shaders/PlaneClip.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                #if _PLANE_CLIP
                    float3 positionWS : TEXCOORD1;
                #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                #if _PLANE_CLIP
                    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half clipGlow = 0;
                #if _PLANE_CLIP
                    clipGlow = PlaneClipGlow(input.positionWS);
                #endif
                float a = abs(input.uv.y * 2.0 - 1.0);
                float c = a / _CoreWidth;
                half core = exp(-c * c * c * c);
                half glow = exp(-_GlowFalloff * a) * saturate((1.0 - a) * 4.0);

                half fade = input.color.a;
                half3 rgb = _Color.rgb * (core * _CoreIntensity + glow * _GlowIntensity) * input.color.rgb;
                rgb += _ClipGlowColor.rgb * (core + glow) * clipGlow;
                half alpha = saturate(core + glow * _Cover);
                return half4(rgb * fade, alpha * fade);
            }
            ENDHLSL
        }
    }
}
