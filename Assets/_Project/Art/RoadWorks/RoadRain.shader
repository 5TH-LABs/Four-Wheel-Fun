Shader "Universal Render Pipeline/Road Back/World Rain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _RoadRainIntensity;
            float _RoadRainDensityScale;
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half opacity:TEXCOORD1; };

            bool belowRoof(float3 p, float2 center, float2 halfSize, float eaves)
            {
                return all(abs(p.xz - center) < halfSize) && p.y < eaves;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 seed = TransformObjectToWorld(v.positionOS.xyz);
                float random = frac(sin(dot(seed.xz, float2(12.9898, 78.233))) * 43758.5453);
                float density = _RoadRainDensityScale > 0.001 ? _RoadRainDensityScale : 1.0;

                float phase = frac(seed.y / 28.0 - _Time.y * (0.49 + random * 0.12));
                float3 head = float3(seed.x + phase * 1.05, phase * 28.0 - 2.0, seed.z + phase * 0.56);
                float dist = distance(head, _WorldSpaceCameraPos);

                float opacity = (1.0 - smoothstep(24.0, 50.0, dist))
                    * smoothstep(0.22, 1.2, dist)
                    * (0.25 + 0.48 * random)
                    * saturate((0.36 + 0.64 * _RoadRainIntensity - random) * 12.0 + 0.22);

                // Cull drops in vertex stage (zero fragment work / Early-Z preserved) if beyond range,
                // dropped by quality density, invisible, or sheltered under any of the 8 roofs.
                bool culled = (random > density) || (dist > 50.5) || (opacity < 0.008)
                    || belowRoof(head, float2(47.0, 63.72), float2(3.95, 2.70), 6.45)
                    || belowRoof(head, float2(73.0, 68.0), float2(3.55, 2.95), 7.45)
                    || belowRoof(head, float2(62.5, 69.3), float2(3.35, 1.05), 4.65)
                    || belowRoof(head, float2(88.0, 68.0), float2(8.30, 1.90), 4.15)
                    || belowRoof(head, float2(102.0, 70.5), float2(3.55, 3.10), 7.60)
                    || belowRoof(head, float2(133.5, 71.0), float2(4.00, 3.45), 11.60)
                    || belowRoof(head, float2(134.0, 82.04), float2(3.05, 1.95), 12.10)
                    || belowRoof(head, float2(149.0, 77.0), float2(4.60, 4.60), 11.85);

                if (culled)
                {
                    o.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                    o.uv = 0.0;
                    o.opacity = 0.0;
                    return o;
                }

                float3 right = UNITY_MATRIX_V[0].xyz;
                float width = clamp(dist * 0.00085, 0.006, 0.044);
                float3 world = head + right * (v.uv.x - 0.5) * width * 2.0 + float3(0.037, 1.0, 0.020) * (v.uv.y - 0.5) * lerp(0.18, 0.43, random);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.opacity = (half)(opacity * 0.72);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half shape = (1.0h - abs(i.uv.x * 2.0h - 1.0h)) * sin(i.uv.y * 3.14159h);
                return half4(0.48h, 0.59h, 0.66h, shape * i.opacity);
            }
            ENDHLSL
        }
    }
}
