// 기울어진 둥근 사각형 UI(SlantedGraphic). 모양을 거리 함수로 그려 크기와 해상도가 달라도 가장자리가 깨지지 않는다.
// 모양 값은 정점에 실려 오므로 같은 그림을 쓰는 도형끼리 한 번에 그려진다.
Shader "MiniChess/UI/SlantedShape"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;     // 그림 좌표(xy), 채움 투명도(z). 정점 색의 투명도는 도형 전체(테두리 포함)에 걸린다
                float4 place : TEXCOORD1;  // 가운데 기준 위치(xy), 절반 크기(zw)
                float4 shape : TEXCOORD2;  // 기울기(위 끝이 오른쪽으로 밀린 거리의 절반), 모서리 반지름, 테두리 두께, 아래 어둠 높이(0~1)
                float4 border : TEXCOORD3; // 테두리 색
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float3 uv : TEXCOORD0;
                float4 place : TEXCOORD1;
                float4 shape : TEXCOORD2;
                float4 border : TEXCOORD3;
                float4 world : TEXCOORD4;
            };

            sampler2D _MainTex;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv.xyz;
                o.place = v.place;
                o.shape = v.shape;
                o.border = v.border;
                return o;
            }

            // 평행사변형까지의 거리(안쪽이 음수). half.x 는 가운데 높이에서의 절반 폭, skew 는 위 끝이 밀린 거리.
            float slantedDistance(float2 p, float2 halfSize, float skew)
            {
                float2 e = float2(skew, halfSize.y);
                p = (p.y < 0.0) ? -p : p;
                float2 w = p - e;
                w.x -= clamp(w.x, -halfSize.x, halfSize.x);
                float2 d = float2(dot(w, w), -w.y);
                float s = p.x * e.y - p.y * e.x;
                p = (s < 0.0) ? -p : p;
                float2 v = p - float2(halfSize.x, 0.0);
                v -= e * clamp(dot(v, e) / dot(e, e), -1.0, 1.0);
                d = min(d, float2(dot(v, v), halfSize.x * halfSize.y - abs(s)));
                return sqrt(d.x) * sign(-d.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float skew = i.shape.x;
                float radius = i.shape.y;
                float2 halfSize = float2(i.place.z - abs(skew), i.place.w);

                // 둥글게 깎을 만큼 안으로 줄인 평행사변형을 반지름만큼 부풀린다.
                float side = length(float2(skew, halfSize.y)) / halfSize.y;
                float2 inner = halfSize - float2(radius * side, radius);
                float distance = slantedDistance(i.place.xy, inner, skew * inner.y / halfSize.y) - radius;

                float edge = max(fwidth(i.place.y), 1e-4);
                float shape = saturate(0.5 - distance / edge);

                fixed4 fill = tex2D(_MainTex, i.uv.xy) * fixed4(i.color.rgb, i.uv.z);
                float height = i.place.y / (2.0 * i.place.w) + 0.5;
                float bright = saturate(height / max(i.shape.w, 1e-4));
                float dark = i.shape.w > 0.0 ? 1.0 - bright * bright : 0.0; // 바닥에서 짙게 머물다 위에서 풀린다
                fill.rgb = lerp(fill.rgb, fixed3(0.006, 0.005, 0.009), dark * 0.97);

                float width = i.shape.z;
                float line_ = width > 0.0 ? saturate(0.5 + (distance + width) / edge) * i.border.a : 0.0;
                fixed4 color;
                color.a = lerp(fill.a, 1.0, line_);
                color.rgb = lerp(fill.rgb, i.border.rgb, color.a > 0.0 ? line_ / max(color.a, 1e-4) : 0.0);
                color.a *= shape * i.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
