// 같은 영역의 외곽선과 칸 안의 표식. 판석은 비쳐 보이고 광원 밝기는 넘지 않는다.
Shader "MiniChess/CellHighlight"
{
    Properties
    {
        _Color ("Color", Color) = (0.3, 0.95, 0.85, 1)
        _Border ("Border Opacity", Range(0, 1)) = 0.65
        _Fill ("Fill", Range(0, 1)) = 0.08
        _Edges ("Left Right Bottom Top", Vector) = (1, 1, 1, 1)
        _Marker ("Marker", Float) = 0
        _Direction ("Direction", Vector) = (0, 1, 0, 0)
        _Pulse ("Pulse", Range(0, 0.5)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CellHighlight"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Edges;
                float4 _Direction;
                half4 _Color;
                half _Border;
                half _Fill;
                half _Marker;
                half _Pulse;
            CBUFFER_END

            // CellHighlightRenderer.Marker
            #define MC_DOT 1
            #define MC_DIAMOND 2
            #define MC_CORNERS 3
            #define MC_TARGET 4
            #define MC_PATH 5
            #define MC_DESTINATION 6
            #define MC_PUSH 7
            #define MC_BLOCKED 8
            #define MC_FOOTPRINTS 9
            #define MC_DASHED_FRAME 10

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

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // 칸 중심 기준 [-0.5, 0.5]. 표식 내부 음수, 외부 양수.
            float MarkerDistance(float2 p)
            {
                float2 a = abs(p);
                float major = max(a.x, a.y);
                float minor = min(a.x, a.y);
                if (_Marker == MC_DOT)
                    return length(p) - 0.051;
                if (_Marker == MC_DIAMOND)
                    return abs(a.x + a.y - 0.076) * 0.7071 - 0.014;
                if (_Marker == MC_CORNERS || _Marker == MC_DESTINATION)
                {
                    float corners = max(abs(major - 0.401) - 0.026, 0.234 - minor);
                    if (_Marker == MC_DESTINATION)
                        return min(corners, abs(a.x + a.y - 0.160) * 0.7071 - 0.030);
                    return corners;
                }
                if (_Marker == MC_TARGET)
                {
                    // 사방의 조준선과 그 사이의 원호. 중앙은 비워 둔다.
                    float ring = max(abs(length(p) - 0.346) - 0.018, 0.082 - minor);
                    float ticks = max(abs(major - 0.366) - 0.076, minor - 0.026);
                    return min(ring, ticks);
                }
                if (_Marker == MC_PATH || _Marker == MC_PUSH)
                {
                    // 보드 좌표의 진행 방향을 로컬 +Y축으로 맞춘다.
                    float x = abs(dot(p, float2(_Direction.y, -_Direction.x)));
                    float y = dot(p, _Direction.xy);
                    if (_Marker == MC_PATH)
                        return max(abs(y + x - 0.085) * 0.7071 - 0.032, x - 0.170);
                    float head = max(abs(y + x - 0.255) * 0.7071 - 0.039, x - 0.206);
                    float stem = max(x - 0.035, abs(y + 0.026) - 0.248);
                    return min(head, stem);
                }
                if (_Marker == MC_BLOCKED)
                    return max(abs(a.x - a.y) * 0.7071 - 0.036, major - 0.144);
                if (_Marker == MC_FOOTPRINTS)
                {
                    float2 sole = float2(a.x - 0.093, p.y - sign(p.x) * 0.067);
                    sole.x -= 0.15 * sole.y;
                    float toes = length(float2(sole.x, (sole.y - 0.039) * 0.67)) - 0.064;
                    float heel = length(sole + float2(0.0, 0.109)) - 0.046;
                    return min(toes, heel);
                }
                if (_Marker == MC_DASHED_FRAME)
                {
                    // 모서리에서 이어지는 점선 네모와 가운데 점. 변의 길이(0.84)에 점선이 6번 들어간다.
                    float dash = abs(frac(minor / 0.14 + 0.5) - 0.5) * 0.14 - 0.045;
                    float frame = max(abs(major - 0.42) - 0.015, major - minor < 0.03 ? -1.0 : dash);
                    return min(frame, length(p) - 0.051);
                }
                return 1.0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 footprint = fwidth(uv);
                float aa = max(0.002, max(footprint.x, footprint.y) * 0.58);

                // 이웃과 맞닿은 변은 거리 계산에서 제외한다.
                float4 edges = float4(uv.x, 1.0 - uv.x, uv.y, 1.0 - uv.y) + (1.0 - _Edges);
                float d = min(min(edges.x, edges.y), min(edges.z, edges.w));
                half stroke = 1.0 - smoothstep(0.011 - aa, 0.011 + aa, abs(d - 0.029));
                half feather = 1.0 - smoothstep(0.028, 0.154, d);
                half alpha = saturate(_Fill + _Border * (0.15 * feather + 0.82 * stroke));
                half3 tint = _Color.rgb;
                half3 rgb = lerp(tint, half3(1, 1, 1), stroke * 0.12);

                // 얇은 어두운 키라인으로 그림자와 햇빛에 걸친 기호도 읽히게 한다.
                float sd = MarkerDistance(uv - 0.5);
                half rim = 1.0 - smoothstep(0.014 - aa, 0.014 + aa, sd);
                half symbol = 1.0 - smoothstep(-aa, aa, sd);
                half accent = _Marker == MC_DOT || _Marker == MC_DIAMOND ? 0.68 : 1.0;
                half pulse = 1.0 - _Pulse * (0.5 + 0.5 * sin(_Time.y * 3.5));
                rgb = lerp(rgb, half3(0.018, 0.012, 0.035), rim);
                rgb = lerp(rgb, lerp(tint, half3(1, 1, 1), 0.16), symbol);
                alpha = max(alpha, accent * max(rim * 0.54, symbol * pulse));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
