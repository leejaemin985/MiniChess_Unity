// Fire that cools into smoke on one particle. A smoke flipbook gives the puff shape; its blurred density, pulled
// toward the frame center and broken up by noise, is the "heat field". Custom1.x (heat, 1 -> 0 over lifetime)
// sets a threshold on that field: where the field is above it the puff burns with banded fire colors, the rest is
// smoke. As heat drops the burning region shrinks into the densest core and disappears, leaving smoke that
// Custom1.y (dissolve, 0 -> 1) then erodes away.
// Particle vertex streams: Position, Color, UV, UV2, AnimBlend, Custom1.xyz (z = per-particle noise offset).
Shader "MiniChessFX/FireToSmoke"
{
    Properties
    {
        _MainTex ("Smoke Flipbook (A = density)", 2D) = "white" {}
        _Tiles ("Flipbook Tiles (xy)", Vector) = (8, 8, 0, 0)
        _BlurBias ("Heat Field Blur (mip bias)", Range(0, 6)) = 3
        _RadialWeight ("Heat Field Center Weight", Range(0, 1)) = 0.6
        _NoiseTex ("Noise (R, tileable)", 2D) = "grey" {}
        _NoiseScale ("Noise Tiling", Float) = 1.6
        _NoiseScroll ("Noise Scroll (xy)", Vector) = (0, -0.35, 0, 0)
        _NoiseWeight ("Heat Field Noise Weight", Range(0, 1)) = 0.55

        [HDR] _FireEdge ("Fire Edge", Color) = (0.08, 0.3, 1.4, 1)
        [HDR] _FireMid ("Fire Mid", Color) = (0.3, 1.5, 3.2, 1)
        [HDR] _FireCore ("Fire Core", Color) = (2.6, 3.6, 4.8, 1)
        _FireSoftness ("Fire Edge Softness", Range(0.005, 0.5)) = 0.08
        _BandWidth ("Fire Band Width", Range(0.01, 1)) = 0.35
        _FireOpacity ("Fire Opacity (lower = more additive)", Range(0, 1)) = 0.6

        _SmokeColor ("Smoke Color", Color) = (0.62, 0.62, 0.64, 1)
        _SmokeShading ("Smoke Texture Shading", Range(0, 1)) = 0.5
        [HDR] _SmokeGlow ("Smoke Lit By Fire", Color) = (0.15, 0.45, 1.0, 1)
        _DissolveSoftness ("Dissolve Softness", Range(0.01, 0.5)) = 0.15

        _SoftFade ("Soft Particle Distance", Float) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "FireToSmoke"
            Tags { "LightMode" = "UniversalForward" }
            // Premultiplied alpha: smoke occludes, fire (lower alpha) reads close to additive.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tiles;
                float _BlurBias;
                float _RadialWeight;
                float _NoiseScale;
                float4 _NoiseScroll;
                float _NoiseWeight;
                half4 _FireEdge;
                half4 _FireMid;
                half4 _FireCore;
                float _FireSoftness;
                float _BandWidth;
                float _FireOpacity;
                half4 _SmokeColor;
                float _SmokeShading;
                half4 _SmokeGlow;
                float _DissolveSoftness;
                float _SoftFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy: frame, zw: next frame
                float4 custom : TEXCOORD1;  // x: anim blend, y: heat, z: dissolve, w: noise offset
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 custom : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.custom = input.custom;
                output.color = input.color;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float blend = input.custom.x;
                float heat = input.custom.y;
                float dissolve = input.custom.z;

                // Density (sharp) and heat field source (blurred via mip bias) for both flipbook frames.
                float density = lerp(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy).a,
                                     SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.zw).a, blend);
                float blurred = lerp(SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, input.uv.xy, _BlurBias).a,
                                     SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, input.uv.zw, _BlurBias).a, blend);
                half3 shading = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy).rgb;

                // Position inside the frame (0..1) for the center pull and the noise.
                float2 local = frac(input.uv.xy * _Tiles.xy);
                float radial = saturate(1.0 - dot(local - 0.5, local - 0.5) * 4.0);
                float noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex,
                    local * _NoiseScale + input.custom.w + _Time.y * _NoiseScroll.xy).r;

                float field = blurred * lerp(1.0, radial, _RadialWeight) * lerp(1.0, noise * 1.6, _NoiseWeight);

                // Burning region: field above the cooling threshold. Deeper inside -> hotter band.
                float threshold = 1.0 - heat;
                float fire = smoothstep(threshold, threshold + _FireSoftness, field) * step(0.001, heat);
                float depth = saturate((field - threshold) / _BandWidth);
                half3 fireColor = lerp(_FireEdge.rgb, _FireMid.rgb, smoothstep(0.0, 0.5, depth));
                fireColor = lerp(fireColor, _FireCore.rgb, smoothstep(0.5, 1.0, depth));

                // Smoke: flat color with a bit of the texture's shading, lit by the fire while it is still hot.
                half3 smokeColor = _SmokeColor.rgb * lerp(1.0, shading * 2.0, _SmokeShading) * input.color.rgb;
                smokeColor += _SmokeGlow.rgb * heat * heat * blurred;
                float erode = density * lerp(1.0, noise * 1.4, 0.5);
                float smokeAlpha = smoothstep(dissolve, dissolve + _DissolveSoftness, erode) * density;

                half3 rgb = lerp(smokeColor * smokeAlpha, fireColor * density, fire);
                float alpha = lerp(smokeAlpha, density * _FireOpacity, fire);

                // Soft particles: fade where the puff meets the ground.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fade = saturate((sceneDepth - input.screenPos.w) / _SoftFade);

                float k = input.color.a * fade;
                return half4(rgb * k, alpha * k);
            }
            ENDHLSL
        }
    }
}
