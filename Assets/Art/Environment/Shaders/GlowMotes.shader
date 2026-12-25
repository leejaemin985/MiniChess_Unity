// 점령지 위에 떠 있는 빛(조각마다의 빛 번짐 + 작은 빛 알갱이 + 바닥/공중에 퍼진 푸른 빛). 메시 하나에 판을 모아 한 번에 그린다(모바일: 텍스처 0번).
//   - 판마다 중심(UV1.xyz)에서 카메라를 향해 펼친다. UV1.w = 위상, Crystal 셰이더의 _FLOATING 과 같은 식으로 흔들려 조각과 같이 움직인다.
//   - UV2 = (지름 m, 밝기, 감쇠, 흔들림 배율). 지름이 음수면 카메라를 향하지 않고 바닥에 눕힌다.
//   - _Absorb: 빛을 더하기 전에 뒤 색을 그만큼 덜어 낸다. 밝은 바닥 위에서 더하기만 하면 하얗게 뜨는데, 덜어 내면 푸른색이 남는다.
Shader "MiniChess/GlowMotes"
{
    Properties
    {
        _Color ("Color", Color) = (0.1, 0.42, 1, 1)
        _HotColor ("Hot Center Color", Color) = (0.45, 0.8, 1, 1)
        _Intensity ("Intensity (HDR)", Range(0, 8)) = 1
        _Absorb ("Absorb Background", Range(0, 1)) = 0.7
        _BobHeight ("Bob Height (same as shards)", Range(0, 0.5)) = 0.025
        _BobSpeed ("Bob Speed (same as shards)", Range(0, 5)) = 1.1
        _PulseAmount ("Twinkle Amount", Range(0, 1)) = 0.3
        _PulseSpeed ("Twinkle Speed", Range(0, 5)) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _HotColor;
                half _Intensity;
                half _Absorb;
                half _BobHeight;
                half _BobSpeed;
                half _PulseAmount;
                half _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float2 uv : TEXCOORD0;
                float4 piece : TEXCOORD1; // xyz = 중심, w = 위상
                float4 look : TEXCOORD2;  // x = 지름, y = 밝기, z = 감쇠, w = 흔들림 배율
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 look : TEXCOORD1; // x = 밝기, y = 감쇠, z = 안개
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float phase = input.piece.w;
                float3 center = input.piece.xyz;
                center.y += sin(_Time.y * _BobSpeed + phase * 1.7) * _BobHeight * input.look.w;

                float3 positionWS = TransformObjectToWorld(center);
                float2 corner = (input.uv - 0.5) * abs(input.look.x);
                positionWS += input.look.x < 0
                    ? float3(corner.x, 0, corner.y)
                    : UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;

                // 카메라를 향한 판은 조금 뒤로 물려, 같은 자리의 조각을 덮지 않고 뒤에서 번지게 한다
                if (input.look.x > 0)
                    positionWS -= normalize(GetCameraPositionWS() - positionWS) * (input.look.x * 0.35);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.look.x = input.look.y * (1.0 + _PulseAmount * sin(_Time.y * _PulseSpeed + phase * 3.1));
                output.look.y = input.look.z;
                output.look.z = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half glow = pow(saturate(1.0 - length(input.uv - 0.5) * 2.0), input.look.y) * input.look.x;
                half3 color = lerp(_Color.rgb, _HotColor.rgb, saturate(glow - 0.5)) * (glow * _Intensity);
                // 안개 속에서는 더하는 빛이 옅어진다
                color = MixFogColor(color, half3(0, 0, 0), input.look.z);
                return half4(color, saturate(glow) * _Absorb);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
