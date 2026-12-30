Shader "SlimeIgra/CrtaniList"
{
    // Lišće, trava i cveće. Boje temena: R = svetlije gore i spolja, G = koliko vetar pomera, B = slučajna nijansa.
    Properties
    {
        [MainTexture] _BaseMap("Slika (alfa = oblik)", 2D) = "white" {}
        [MainColor] _BaseColor("Svetla boja", Color) = (0.55,0.6,0.28,1)
        _Sredina("Srednja boja", Color) = (0.38,0.46,0.22,1)
        _Tamna("Tamna boja", Color) = (0.15,0.23,0.16,1)
        _Slika("Boja iz slike", Range(0,1)) = 0
        _Rez("Rez alfe", Range(0,1)) = 0.4
        _Vetar("Vetar", Float) = 0.12
        _Biljka("Biljka na zemlji (nestaje u daljini, sklanja se liku)", Float) = 0
        _Sija("Sija", Range(0,1)) = 0
        _Providi("Providi se ispred lika", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _Sredina;
            float4 _Tamna;
            float4 _BaseMap_ST;
            float _Slika;
            float _Rez;
            float _Vetar;
            float _Biljka;
            float _Sija;
            float _Providi;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        float4 _IgraRupa;   // x = udaljenost lika od kamere, y = prečnik rupe na ekranu
        float4 _IgraLik;    // xyz = mesto lika, w = dokle se vide biljke

        struct Ulaz
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 boja : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Izlaz
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 uvf : TEXCOORD2; // uv, magla, nijansa celog drveta
            float4 boja : TEXCOORD3;
        };

        float3 Pomeri(Ulaz v, out float nijansa)
        {
            float3 koren = TransformObjectToWorld(float3(0, 0, 0));
            nijansa = frac(sin(dot(floor(koren.xz * 4.0), float2(12.9898, 78.233))) * 43758.5453);
            float3 p = TransformObjectToWorld(v.positionOS.xyz);
            if (_Biljka > 0.5 && _IgraLik.w > 1.0)
            {
                float d = distance(koren.xz, _IgraLik.xz);
                p = lerp(koren, p, saturate((_IgraLik.w - d) / 6.0));
                float2 od = p.xz - _IgraLik.xz;
                float bl = length(od);
                float k = saturate(1.0 - bl / 0.95) * v.boja.g * step(abs(koren.y - _IgraLik.y), 1.5);
                p.xz += od / max(bl, 0.05) * k * 0.45;
                p.y -= k * 0.25;
            }
            float t = _Time.y;
            float talas = sin(t * 1.3 + koren.x * 0.35 + koren.z * 0.27) + 0.5 * sin(t * 2.9 + p.x * 0.9 + p.z * 0.7);
            float treperi = sin(t * 5.0 + v.boja.b * 40.0 + p.y * 2.0) * 0.25;
            p.xz += float2(1.0, 0.6) * (talas * 0.6 + treperi) * _Vetar * v.boja.g;
            return p;
        }

        Izlaz Vert(Ulaz v)
        {
            Izlaz o = (Izlaz)0;
            UNITY_SETUP_INSTANCE_ID(v);
            o.positionWS = Pomeri(v, o.uvf.w);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uvf.xy = v.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            o.uvf.z = ComputeFogFactor(o.positionCS.z);
            o.boja = v.boja;
            return o;
        }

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
            Name "List"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            half4 Frag(Izlaz i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvf.xy);
                clip(t.a - _Rez);
                Rupa(i.positionCS);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    sc = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #endif
                Light l = GetMainLight(sc);
                float osv = dot(normalize(i.normalWS), l.direction) * 0.5 + 0.5;
                float v = i.boja.r * 0.52 + osv * 0.52 + (i.boja.b - 0.5) * 0.16 - (1.0 - saturate(l.shadowAttenuation)) * 0.20;
                float3 svetla = min(_BaseColor.rgb * 1.22, 1.0);
                float3 boja = lerp(_Tamna.rgb, _Sredina.rgb, smoothstep(0.40, 0.46, v));
                boja = lerp(boja, _BaseColor.rgb, smoothstep(0.60, 0.66, v));
                boja = lerp(boja, svetla, smoothstep(0.84, 0.88, v));
                boja *= lerp(float3(0.88, 0.98, 1.02), float3(1.12, 1.02, 0.86), i.uvf.w);
                float ton = lerp(lerp(0.56, 0.80, smoothstep(0.38, 0.44, v)), 1.05, smoothstep(0.56, 0.62, v));
                boja = lerp(boja, t.rgb * ton, _Slika);
                boja *= min(l.color, 1.6) * 0.80 + 0.14;
                boja = lerp(boja, max(boja, _BaseColor.rgb * 1.25), _Sija);
                return half4(MixFog(boja, i.uvf.z), 1);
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

            Izlaz VertSenka(Ulaz v)
            {
                Izlaz o = (Izlaz)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float n;
                float3 p = Pomeri(v, n);
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, _LightDirection, _LightDirection));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = c;
                o.uvf.xy = v.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }
            half4 FragSenka(Izlaz i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvf.xy).a - _Rez);
                return 0;
            }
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
            half4 FragDubina(Izlaz i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvf.xy).a - _Rez);
                Rupa(i.positionCS);
                return i.positionCS.z;
            }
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
            half4 FragNormale(Izlaz i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvf.xy).a - _Rez);
                Rupa(i.positionCS);
                return half4(normalize(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
