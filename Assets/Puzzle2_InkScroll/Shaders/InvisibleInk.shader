// Custom URP shader for the invisible-ink scroll.
// The parchment is dim until a flame comes close; near the flame it brightens with a warm,
// flickering glow, and the hidden ink (alpha of _InkMap) shows through only inside that glow.
// InkScroll.cs feeds the flame's world position into _RevealPos every frame, and fades
// _Permanent to 1 once the word has been revealed so it stays readable.
Shader "Custom/InvisibleInk"
{
    Properties
    {
        _BaseMap ("Parchment", 2D) = "white" {}
        _InkMap ("Hidden Ink (alpha = ink)", 2D) = "black" {}
        _InkColor ("Ink Color", Color) = (0.55, 0.12, 0.02, 1)
        _GlowColor ("Candle Glow Color", Color) = (1, 0.7, 0.35, 1)
        _BaseBrightness ("Brightness Away From Flame", Range(0, 1)) = 0.35
        _RevealRadius ("Reveal Radius (meters)", Float) = 0.12
        _RevealSoftness ("Reveal Edge Softness (meters)", Float) = 0.08
        _Flicker ("Flicker Amount", Range(0, 0.5)) = 0.15
        [HideInInspector] _RevealPos ("Reveal Position", Vector) = (0, -1000, 0, 0)
        [HideInInspector] _Permanent ("Permanent Reveal", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "InvisibleInk"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_InkMap);  SAMPLER(sampler_InkMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _InkMap_ST;
                half4 _InkColor;
                half4 _GlowColor;
                half _BaseBrightness;
                float _RevealRadius;
                float _RevealSoftness;
                half _Flicker;
                float4 _RevealPos;
                half _Permanent;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output); // needed so it renders in both eyes on Quest

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Flickering radius, like a real candle flame.
                float t = _Time.y;
                float flicker = 1.0 + _Flicker * (0.6 * sin(t * 17.0) + 0.4 * sin(t * 31.0 + 1.7));
                float radius = _RevealRadius * flicker;

                // 1 right next to the flame, fading to 0 at radius + softness.
                float dist = distance(input.positionWS, _RevealPos.xyz);
                half nearFlame = 1.0 - smoothstep(radius, radius + _RevealSoftness, dist);

                half3 paper = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap)).rgb;
                half ink = SAMPLE_TEXTURE2D(_InkMap, sampler_InkMap, TRANSFORM_TEX(input.uv, _InkMap)).a;

                // Dim parchment, warmed and brightened by the flame.
                half3 color = paper * lerp(_BaseBrightness, 1.0, nearFlame);
                color *= lerp(half3(1, 1, 1), _GlowColor.rgb, nearFlame * 0.6);

                // Ink shows inside the glow (or everywhere once permanently revealed),
                // and glows a little hotter right by the flame.
                half reveal = max(nearFlame, _Permanent);
                half3 inkColor = _InkColor.rgb * (1.0 + 1.5 * nearFlame);
                color = lerp(color, inkColor, ink * reveal);

                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
