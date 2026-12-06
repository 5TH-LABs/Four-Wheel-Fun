Shader "Skybox/Road Back Overcast"
{
    Properties { _Tex("Cloud panorama", Cube)="grey" {} _NightExposure("Sky exposure",Range(.02,1))=.17 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _Tex;
            float4 _Tex_HDR;
            half _NightExposure;
            struct Varyings { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            Varyings vert(float4 vertex:POSITION)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(vertex);
                o.ray=vertex.xyz;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 ray=normalize(i.ray);
                float3 cloud=DecodeHDR(texCUBE(_Tex,float3(-ray.z,ray.y,ray.x)),_Tex_HDR);
                float value=saturate(log2(1+dot(cloud,float3(.2126,.7152,.0722)))*.7);
                float3 high=lerp(float3(.115,.132,.145),float3(.52,.54,.53),value);
                float3 horizon=unity_FogColor.rgb;
                return half4(lerp(horizon,high*_NightExposure,smoothstep(-.02,.52,ray.y)),1);
            }
            ENDCG
        }
    }
}
