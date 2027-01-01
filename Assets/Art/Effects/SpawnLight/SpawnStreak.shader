// 스폰 빛줄기. 쿼드 묶음 하나(SpawnLightEffect 가 만든 메시)를 한 번에 그린다. 줄기마다 멈출 자리(정점 위치)의 바로 위에서
// 꼬리를 끌며 떨어져 그 자리에 탁 멈추고, 살짝 퍼졌다가 몸의 흰 빛에 섞여 사라진다. 움직임은 정점 셰이더가 _Elapsed(초)로 계산한다.
//   position = 멈출 자리(오브젝트 공간), uv0 = (가로 -1~1, 세로 0~1), uv1 = (지연(초), 반지름(m), 떨어지는 시간 배율, 시작 높이 배율)
// 밝은 낮 맵에서도 줄기로 보이도록 가운데는 덮어 칠한다. 텍스처, 조명, 그림자 없음.
Shader "MiniChess/SpawnStreak"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (4.6, 4.8, 5.3, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (1.1, 1.5, 2.3, 1)
        _DropHeight ("Drop Height (m)", Float) = 2.2
        _FallTime ("Fall Time (s)", Float) = 0.15
        _Tail ("Tail Length (m)", Float) = 0.7
        _TailTime ("Tail Shrink Time (s, 멈춘 뒤 꼬리가 줄어드는 시간)", Range(0.01, 1)) = 0.12
        _MeltDelay ("Melt Delay (s)", Float) = 0.05
        _MeltTime ("Melt Time (s)", Float) = 0.14
        _Forward ("Toward Camera (m)", Float) = 0.25
        [HideInInspector] _Elapsed ("Elapsed", Float) = -1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                float _DropHeight;
                float _FallTime;
                float _Tail;
                float _TailTime;
                float _MeltDelay;
                float _MeltTime;
                float _Forward;
                float _Elapsed;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 shape : TEXCOORD0; // x = 가로, y = 머리 중심부터의 높이(반지름 단위), z = 꼬리 끝 높이
                half alpha : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                float time = _Elapsed - input.data.x;
                float fallTime = _FallTime * input.data.z;
                float fall = saturate(time / fallTime);
                float after = max(time - fallTime, 0.0);
                float melt = saturate((after - _MeltDelay) / _MeltTime);

                // 점점 빨라지다 멈출 자리에서 딱 선다. 멈춘 순간 옆으로 눌렸다 돌아온다.
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                positionWS.y += _DropHeight * input.data.w * (1.0 - fall * fall);
                float squash = fall < 1.0 ? 0.0 : exp(-after * 28.0);
                float radius = input.data.y * lerp(0.75, 1.0, fall) * (1.0 + 0.5 * melt);
                float2 size = radius * float2(1.0 + 0.55 * squash, 1.0 - 0.3 * squash);

                // 꼬리는 떨어지는 동안만 길고, 멈추면 _TailTime 동안 머리로 따라붙는다.
                float tail = _Tail * fall * (fall < 1.0 ? 1.0 : exp(-after * 3.0 / _TailTime));
                float top = 1.0 + tail / size.y;
                float y = lerp(-1.0, top, input.uv.y);

                float3 toCamera = normalize(_WorldSpaceCameraPos - positionWS);
                float3 right = normalize(cross(float3(0, 1, 0), toCamera));
                // 꼬리는 세로로, 둥근 머리는 카메라를 보게 세운다(내려다보는 각도에서도 둥글게).
                float3 up = normalize(lerp(cross(toCamera, right), float3(0, 1, 0), saturate((top - 1.0) * 0.5)));
                positionWS += right * input.uv.x * size.x + up * y * size.y + toCamera * _Forward;

                half alpha = smoothstep(0.0, 0.15, fall) * (1.0 - melt);
                if (time <= 0.0 || alpha <= 0.001)
                    positionWS = float3(0, 0, 0);

                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.shape = float3(input.uv.x, y, top);
                output.alpha = alpha;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float y = input.shape.y;
                // 아래는 반원, 위는 둥글게 좁아지며 옅어지는 꼬리.
                float along = y > 0.0 ? saturate(1.0 - y / input.shape.z) : 1.0;
                float taper = sqrt(along);
                float d = y > 0.0 ? abs(input.shape.x) / max(taper, 0.001) : length(input.shape.xy);
                // 꼬리가 없으면(멈춘 뒤) 온전한 원.
                float round = length(input.shape.xy);
                d = lerp(round, d, saturate((input.shape.z - 1.0) * 2.0));

                half body = smoothstep(1.0, 0.55, d) * along;
                half core = smoothstep(0.85, 0.3, d) * along;
                half3 color = lerp(_EdgeColor.rgb, _CoreColor.rgb, core) * body * input.alpha;
                return half4(color, body * input.alpha * 0.95);
            }
            ENDHLSL
        }
    }
}
