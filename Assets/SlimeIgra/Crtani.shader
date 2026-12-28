Shader "SlimeIgra/Crtani"
{
    Properties
    {
        [MainColor] _BaseColor("Boja", Color) = (1,1,1,1)
        _Sija("Sija", Range(0,1)) = 0
        _Providi("Providi se ispred lika", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Sija;
            float _Providi;
        CBUFFER_END

        float4 _IgraRupa; // x = udaljenost lika od kamere, y = precnik rupe na ekranu

        struct Ulaz
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Izlaz
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float fogFactor : TEXCOORD2;
        };

        Izlaz Vert(Ulaz v)
        {
            Izlaz o = (Izlaz)0;
            UNITY_SETUP_INSTANCE_ID(v);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.fogFactor = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        // Drvece i zgrade izmedju kamere i lika postaju tackasto providni.
        void Rupa(float4 p)
        {
            if (_Providi < 0.5 || _IgraRupa.y <= 0.0 || p.w > _IgraRupa.x - 1.5) return;
            float2 d = p.xy - _ScreenParams.xy * 0.5;
            float q = length(d) / (_ScreenParams.y * _IgraRupa.y);
            float2 c = floor(fmod(p.xy, 2.0));
            float prag = (c.x * 2.0 + c.y * 3.0 - c.x * c.y * 4.0 + 0.5) * 0.25;
            clip(q * 1.25 - 0.25 - prag);
        }
        ENDHLSL

        Pass
        {
            Name "Crtani"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            half4 Frag(Izlaz i) : SV_Target
            {
                Rupa(i.positionCS);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    sc = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #endif
                Light l = GetMainLight(sc);
                float s = dot(normalize(i.normalWS), l.direction) * 0.5 + 0.5;
                s *= lerp(0.55, 1.0, saturate(l.shadowAttenuation));
                float ton = s < 0.38 ? 0.45 : (s < 0.68 ? 0.74 : 1.0);
                float3 boja = _BaseColor.rgb * (min(l.color, 1.6) * ton * 0.82 + 0.2);
                boja = lerp(boja, _BaseColor.rgb * 1.6, _Sija);
                return half4(MixFog(boja, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertSenka
            #pragma fragment FragSenka
            #pragma multi_compile_instancing
            float3 _LightDirection;

            float4 VertSenka(Ulaz v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 FragSenka() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDubina
            #pragma multi_compile_instancing
            half4 FragDubina(Izlaz i) : SV_Target { Rupa(i.positionCS); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormale
            #pragma multi_compile_instancing
            half4 FragNormale(Izlaz i) : SV_Target { Rupa(i.positionCS); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
