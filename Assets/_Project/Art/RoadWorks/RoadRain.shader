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
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float opacity:TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 seed=TransformObjectToWorld(v.positionOS.xyz);
                float random=frac(sin(dot(seed.xz,float2(12.9898,78.233)))*43758.5453);
                float phase=frac(seed.y/28.0-_Time.y*(.49+random*.12));
                float3 head=float3(seed.x+phase*1.05,phase*28-2,seed.z+phase*.56);
                float dist=distance(head,_WorldSpaceCameraPos);
                float3 right=UNITY_MATRIX_V[0].xyz;
                float width=clamp(dist*.00085,.006,.044);
                float3 world=head+right*(v.uv.x-.5)*width*2+float3(.037,1,.020)*(v.uv.y-.5)*lerp(.18,.43,random);
                o.positionCS=TransformWorldToHClip(world);
                o.opacity=(1-smoothstep(27,65,dist))*smoothstep(.22,1.2,dist)*(.25+.48*random)
                    *saturate((.36+.64*_RoadRainIntensity-random)*12+.22);
                o.uv=v.uv; o.world=world; return o;
            }
            float belowRoof(float3 p,float2 center,float2 halfSize,float eaves)
            {
                return all(abs(p.xz-center)<halfSize) && p.y<eaves;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 p=i.world;
                if(belowRoof(p,float2(47,63.72),float2(3.95,2.70),6.45) ||
                   belowRoof(p,float2(73,68),float2(3.55,2.95),7.45) ||
                   belowRoof(p,float2(62.5,69.3),float2(3.35,1.05),4.65) ||
                   belowRoof(p,float2(88,68),float2(8.30,1.90),4.15) ||
                   belowRoof(p,float2(102,70.5),float2(3.55,3.10),7.60) ||
                   belowRoof(p,float2(133.5,71),float2(4.00,3.45),11.60) ||
                   belowRoof(p,float2(134,82.04),float2(3.05,1.95),12.10) ||
                   belowRoof(p,float2(149,77),float2(4.60,4.60),11.85)) discard;
                float shape=(1-abs(i.uv.x*2-1))*sin(i.uv.y*3.14159);
                return half4(.48,.59,.66,shape*i.opacity*.72);
            }
            ENDHLSL
        }
    }
}
