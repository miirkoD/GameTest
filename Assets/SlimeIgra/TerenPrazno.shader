Shader "Hidden/SlimeIgra/TerenPrazno"
{
    // Unity teren sa više od četiri sloja crta još jednom. Ovde to ne treba, pa se ne crta ništa.
    SubShader
    {
        Tags { "Queue"="Geometry-99" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "TerrainCompatible"="True" }
        Pass
        {
            Tags { "LightMode"="SlimeIgraNista" }
            ColorMask 0
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 p : POSITION) : SV_POSITION { return float4(2, 2, 2, 1); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
