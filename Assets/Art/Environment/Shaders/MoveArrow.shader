// 배치 중 옮길 칸을 가리키는 화살표(PlacementArrowView 가 만든 띠와 화살촉). 밝은 심과 둘레의 빛 번짐을 한 번에 그린다(텍스처 0번).
// 캐릭터나 벽에 가려지면 어디로 가는지 읽히지 않으므로 깊이를 보지 않고 위에 그린다.
Shader "MiniChess/MoveArrow"
{
    Properties
    {
        _Color ("Core Color", Color) = (0.94, 1, 1, 1)
        _GlowColor ("Glow Color", Color) = (0.3, 0.85, 1, 1)
        _Core ("Core Width", Range(0.05, 1)) = 0.34
        _Glow ("Glow Strength", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "MoveArrow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _GlowColor;
                half _Core;
                half _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv.xyz;
                return output;
            }

            // 화살촉: 끝 (0, 0.6), 뒤쪽 양 끝 (±0.6, -0.6), 뒤 가운데가 살짝 파인 세모. 내부 음수, 외부 양수.
            float HeadDistance(float2 p)
            {
                float x = abs(p.x);
                float edge = (2.0 * x + p.y - 0.6) * 0.4472;
                float notch = (-p.y - 0.25 - 0.583 * x) * 0.864;
                return max(edge, notch);
            }

            half4 frag(Varyings input) : SV_Target
            {
                bool head = input.uv.z > 0.5;
                // d: 심의 가장자리에서 잰 거리, reach: 번짐이 사라지는 거리
                float d = head ? HeadDistance(input.uv.xy) : abs(input.uv.x) - _Core;
                float reach = head ? 0.3 : 1.0 - _Core;
                float aa = max(fwidth(d), 0.001);
                half core = 1.0 - smoothstep(-aa, aa, d);
                half glow = saturate(1.0 - max(d, 0.0) / reach);
                glow *= glow * _Glow;
                // 출발점은 서서히 나타난다
                half fade = head ? 1.0 : smoothstep(0.0, 0.15, input.uv.y);
                half3 rgb = lerp(_GlowColor.rgb, _Color.rgb, core);
                return half4(rgb, max(core, glow) * fade);
            }
            ENDHLSL
        }
    }
}
