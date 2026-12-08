// Water sheeting across the eye: soft, irregular splashes that refract, blur and smear the scene.
// Everything is procedural. Drawn by WateryEyeRendererFeature as a full-screen pass over _BlitTexture.
Shader "Hidden/FWF/WateryEyeRain"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "WateryEyeRain"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define SPLASH_COUNT 8
            #define BLUR_TAPS 12

            float4 _Splashes[SPLASH_COUNT];     // xy = screen position (0..1, y up), z = radius (screen heights), w = opacity
            float4 _SplashShapes[SPLASH_COUNT]; // x = downward smear, y = noise seed, z = distortion scale
            float _GlobalWetness;
            float _DistortionStrength;
            float _BlurRadius;                  // pixels at 1080p
            float _ChromaticAberration;
            float _WateryTime;
            float _WateryFlipY;                 // 1 when v = 0 is the top of the screen
            float4 _Wipe;                       // x = front height, y = 1 while wiping, z = water carried by the front

            static const float2 PoissonDisk[BLUR_TAPS] =
            {
                float2(-0.326, -0.406), float2(-0.840, -0.074), float2(-0.696,  0.457), float2(-0.203,  0.621),
                float2( 0.962, -0.195), float2( 0.473, -0.480), float2( 0.519,  0.767), float2( 0.185, -0.893),
                float2( 0.507,  0.064), float2( 0.896,  0.412), float2(-0.322, -0.933), float2(-0.792, -0.598)
            };

            float3 Mod289(float3 x) { return x - floor(x / 289.0) * 289.0; }
            float2 Mod289(float2 x) { return x - floor(x / 289.0) * 289.0; }
            float3 Permute(float3 x) { return Mod289((x * 34.0 + 1.0) * x); }

            // 2D simplex noise, about -1..1 (Ashima Arts / Stefan Gustavson, MIT).
            float SimplexNoise(float2 v)
            {
                const float4 C = float4(0.211324865405187, 0.366025403784439, -0.577350269189626, 0.024390243902439);
                float2 i = floor(v + dot(v, C.yy));
                float2 x0 = v - i + dot(i, C.xx);
                float2 i1 = x0.x > x0.y ? float2(1.0, 0.0) : float2(0.0, 1.0);
                float4 x12 = x0.xyxy + C.xxzz;
                x12.xy -= i1;
                i = Mod289(i);
                float3 p = Permute(Permute(i.y + float3(0.0, i1.y, 1.0)) + i.x + float3(0.0, i1.x, 1.0));
                float3 m = max(0.5 - float3(dot(x0, x0), dot(x12.xy, x12.xy), dot(x12.zw, x12.zw)), 0.0);
                m *= m;
                m *= m;
                float3 x = 2.0 * frac(p * C.www) - 1.0;
                float3 h = abs(x) - 0.5;
                float3 a0 = x - floor(x + 0.5);
                m *= 1.79284291400159 - 0.85373472095314 * (a0 * a0 + h * h);
                float3 g;
                g.x = a0.x * x0.x + h.x * x0.y;
                g.yz = a0.yz * x12.xz + h.yz * x12.yw;
                return 130.0 * dot(m, g);
            }

            // Two soft octaves only: fine detail turns the surface into crinkled plastic instead of liquid.
            float SoftNoise(float2 p)
            {
                return SimplexNoise(p) * 0.8 + SimplexNoise(p * 2.03 + 17.1) * 0.2;
            }

            half3 SampleScene(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float2 screen = float2(uv.x, _WateryFlipY > 0.5 ? 1.0 - uv.y : uv.y);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = float2(screen.x * aspect, screen.y);
                float t = _WateryTime;

                // Domain warp shared by every layer, so edges are ragged and never circular. It creeps downwards.
                float2 warp = float2(SoftNoise(p * 2.6 + float2(0.0, t * 0.35)), SoftNoise(p * 2.6 + float2(5.2, t * 0.35 + 1.3)));
                // Tall, thin variation: the streaks inside running water.
                float streak = SimplexNoise((p + warp * 0.08) * float2(6.0, 1.8) + float2(0.0, t * 0.9));

                float water = 0.0;
                float bend = 0.0;
                [loop] for (int i = 0; i < SPLASH_COUNT; i++)
                {
                    float4 splash = _Splashes[i];
                    if (splash.w <= 0.001) continue;

                    float4 shape = _SplashShapes[i];
                    float radius = max(splash.z, 0.001);
                    float2 d = p - float2(splash.x * aspect, splash.y);
                    if (d.y < 0.0) d.y /= 1.0 + shape.x; // gravity: the lower half trails downwards
                    if (dot(d, d) > radius * radius * 5.5) continue;

                    d += warp * radius * 0.75;
                    d += SimplexNoise(d / radius * 1.6 + shape.y) * radius * 0.28;

                    float body = 1.0 - smoothstep(0.1, 1.0, length(d) / radius);
                    body *= saturate(0.9 + streak * 0.35);

                    float amount = saturate(body * splash.w);
                    water += amount * (1.0 - water); // overlapping splashes merge
                    bend = max(bend, amount * shape.z);
                }

                // Peripheral tear film, strongest at the edges of the view.
                float edge = smoothstep(0.30, 0.72, length(screen - 0.5));
                float film = edge * _GlobalWetness;
                float undulation = SimplexNoise(p * float2(2.4, 1.6) + warp * 0.25 + float2(t * 0.13, t * 0.27));

                // Blink / wipe: a wavy front travels down, clearing everything above it.
                float keep = 1.0;
                float bulge = 0.0;
                if (_Wipe.y > 0.5)
                {
                    float front = _Wipe.x + warp.x * 0.035;
                    keep = 1.0 - smoothstep(front - 0.07, front + 0.07, screen.y);
                    float k = (screen.y - front) / 0.06;
                    bulge = exp(-k * k) * _Wipe.z;
                }
                water *= keep;
                film *= keep;

                // Heightfield of the water surface; its slope bends the light.
                float height = water * (1.0 + streak * 0.15) * max(bend / max(water, 0.001), 0.5)
                             + film * undulation * 0.16 + bulge * 0.45;
                float2 slope = float2(ddx(height) / ddx(screen.x), ddy(height) / ddy(screen.y));

                float wet = saturate(water * 1.5 + film * 0.8 + bulge * 0.7);
                float2 offset = -slope * _DistortionStrength;
                offset *= min(1.0, 0.05 / max(length(offset), 0.0001));
                if (_WateryFlipY > 0.5) offset.y = -offset.y;

                if (wet < 0.003 && dot(offset, offset) < 1e-7)
                    return half4(SampleScene(uv), 1.0);

                float2 bent = uv + offset;
                float2 blur = float2(1.0 / aspect, 1.0) * (_BlurRadius / 1080.0) * wet;
                half3 colour = 0.0;
                [unroll] for (int tap = 0; tap < BLUR_TAPS; tap++)
                    colour += SampleScene(bent + PoissonDisk[tap] * blur);
                colour /= BLUR_TAPS;

                // Colour fringes where the surface is steep.
                float steep = saturate(length(slope) * 0.18) * wet;
                float2 fringe = offset / max(length(offset), 0.0001) * _ChromaticAberration * steep;
                half3 centre = SampleScene(bent);
                colour.r += SampleScene(bent + fringe).r - centre.r;
                colour.b += SampleScene(bent - fringe).b - centre.b;

                // A faint cool sheen so water still reads against a dark night sky.
                colour *= 1.0 + water * 0.18;
                colour += half3(0.010, 0.013, 0.017) * saturate(slope.y * 0.12) * wet;

                return half4(max(colour, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
