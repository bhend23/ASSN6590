// Night sky for the greenhouse (Room4) only: an inside-out sphere that samples a cubemap
// by view direction. Ignores fog and lighting so the stars stay visible through the glass,
// without changing the scene-wide skybox (which would alter reflections in every room).
Shader "Custom/StarDome"
{
    Properties
    {
        _Cube ("Sky Cubemap", Cube) = "" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Front
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            samplerCUBE _Cube;
            half4 _Tint;
            half _Exposure;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half4 c = texCUBE(_Cube, normalize(i.dir));
                return half4(c.rgb * _Tint.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
}
