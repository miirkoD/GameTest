Shader "SlimeIgra/CrtaniSluz"
{
    // Telo je neprozirno, a kristal, mehurići i sjaj se računaju "unutra" za svaki pravac pogleda.
    Properties
    {
        [MainTexture] _BaseMap("Lice (alfa = maska)", 2D) = "black" {}
        [MainColor] _BaseColor("Med gore", Color) = (0.86,0.50,0.16,1)
        _Sredina("Med sredina", Color) = (0.93,0.61,0.20,1)
        _Dole("Med dole", Color) = (1.0,0.72,0.22,1)
        _Ivica("Svetla ivica", Color) = (1.0,0.84,0.38,1)
        _Linija("Linija", Color) = (0.50,0.14,0.05,1)
        _Kristal("Kristal i mehurići", Float) = 1
        _Visina("Visina tela", Float) = 0.616
        _Kontura("Debljina konture", Range(0,0.03)) = 0.008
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
            float4 _Sredina;
            float4 _Dole;
            float4 _Ivica;
            float4 _Linija;
            float4 _BaseMap_ST;
            float _Kristal;
            float _Visina;
            float _Kontura;
            float _Providi;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        struct Ulaz
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Izlaz
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float fogFactor : TEXCOORD2;
            float2 uv : TEXCOORD3;
            float3 positionOS : TEXCOORD4;
            float3 kameraOS : TEXCOORD5;
        };

        Izlaz Vert(Ulaz v)
        {
            Izlaz o = (Izlaz)0;
            UNITY_SETUP_INSTANCE_ID(v);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = v.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            o.positionOS = v.positionOS.xyz;
            o.kameraOS = TransformWorldToObject(GetCameraPositionWS());
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.fogFactor = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Sluz"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            // Kristal: osam ravni oko sredine. Vraća true ako ga zrak pogađa.
            bool Kristal(float3 o, float3 d, float3 pola, out float3 n, out float ivica)
            {
                float blize = -1e5, dalje = 1e5;
                n = float3(0, 1, 0);
                ivica = 1.0;
                for (int i = 0; i < 8; i++)
                {
                    float3 r = float3((i & 1) ? 1.0 : -1.0, (i & 2) ? 1.0 : -1.0, (i & 4) ? 1.0 : -1.0) / pola;
                    float im = dot(r, d), t = (1.0 - dot(r, o)) / (abs(im) < 1e-5 ? 1e-5 : im);
                    if (im < 0.0) { if (t > blize) { blize = t; n = r; } }
                    else dalje = min(dalje, t);
                }
                if (blize > dalje || dalje < 0.0) return false;
                float3 p = abs((o + d * blize) / pola);
                ivica = min(min(p.x, p.z), (dalje - blize) / pola.y);
                n = normalize(n);
                return true;
            }

            float Mrlja(float2 p, float2 c, float2 r, float ugao)
            {
                float s = sin(ugao), k = cos(ugao);
                p -= c;
                p = float2(p.x * k + p.y * s, -p.x * s + p.y * k) / r;
                float q = length(p);
                return 1.0 - smoothstep(1.0 - fwidth(q) - 0.06, 1.0 + 0.06, q);
            }

            half4 Frag(Izlaz i) : SV_Target
            {
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    sc = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #endif
                Light l = GetMainLight(sc);
                float3 N = normalize(i.normalWS), V = normalize(GetCameraPositionWS() - i.positionWS);
                float nv = saturate(dot(N, V)), h = saturate(i.positionOS.y / _Visina);

                float3 boja = h < 0.45 ? lerp(_Dole.rgb, _Sredina.rgb, smoothstep(0.0, 0.45, h)) : lerp(_Sredina.rgb, _BaseColor.rgb, smoothstep(0.45, 0.95, h));

                // meke crtane senke
                float s = dot(N, l.direction) * 0.5 + 0.5;
                s *= lerp(0.7, 1.0, saturate(l.shadowAttenuation));
                float ton = lerp(0.84, 1.0, smoothstep(0.36, 0.42, s));

                if (_Kristal > 0.5)
                {
                    float3 d = normalize(i.positionOS - i.kameraOS), o = i.positionOS;

                    // svetla mrlja na dnu, vidi se kroz med
                    float td = (0.015 - o.y) / (abs(d.y) < 1e-4 ? -1e-4 : d.y);
                    if (td > 0.0)
                    {
                        float q = length((o + d * td).xz) / 0.30;
                        boja = lerp(boja, float3(1.0, 0.80, 0.30), 0.55 * (1.0 - smoothstep(0.55, 0.85, q)));
                        boja = lerp(boja, float3(1.0, 0.92, 0.50), 0.55 * smoothstep(0.80, 0.86, q) * (1.0 - smoothstep(0.90, 0.96, q)));
                    }

                    // sjaj oko kristala
                    float3 c = float3(0.0, 0.19 + 0.008 * sin(_Time.y * 1.7), 0.02), oc = c - o;
                    float dd = length(oc - d * dot(oc, d));
                    boja = lerp(boja, float3(1.0, 0.86, 0.30), 0.75 * exp(-dd * dd / 0.011));

                    // mehurići
                    for (int m = 0; m < 9; m++)
                    {
                        float a = m * 2.4 + 0.6, dt = frac(m * 0.37 + _Time.y * (0.035 + 0.01 * (m % 3)));
                        float3 mc = float3(cos(a) * (0.15 + 0.012 * (m % 4)), 0.05 + dt * 0.30, sin(a) * 0.15) - o;
                        float r = (0.011 + 0.0045 * (m % 4)) * smoothstep(0.0, 0.12, dt) * smoothstep(1.0, 0.85, dt);
                        float3 od = mc - d * dot(mc, d);
                        float q = length(od) / max(r, 1e-4), w = fwidth(q) + 0.05;
                        float krug = 1.0 - smoothstep(1.0 - w, 1.0, q);
                        boja = lerp(boja, float3(1.0, 0.80, 0.36), krug * 0.45);
                        boja = lerp(boja, float3(0.86, 0.42, 0.08), krug * smoothstep(0.72, 0.84, q) * 0.75);
                        boja = lerp(boja, float3(1.0, 0.97, 0.80), 1.0 - smoothstep(0.24, 0.32, length(od / max(r, 1e-4) - float3(0.3, -0.35, 0.0))));
                    }

                    // kristal se polako okreće
                    float u = _Time.y * 0.5, su = sin(u), cu = cos(u);
                    float3 ko = o - c, kd = d;
                    ko.xz = float2(ko.x * cu - ko.z * su, ko.x * su + ko.z * cu);
                    kd.xz = float2(kd.x * cu - kd.z * su, kd.x * su + kd.z * cu);
                    float3 n;
                    float iv;
                    if (Kristal(ko, kd, float3(0.062, 0.098, 0.062), n, iv))
                    {
                        float sv = dot(n, normalize(float3(-0.45, 0.75, -0.5)));
                        float3 k = sv > 0.35 ? float3(1.0, 0.99, 0.72) : sv > -0.25 ? float3(1.0, 0.92, 0.30) : float3(1.0, 0.76, 0.14);
                        boja = lerp(float3(0.88, 0.50, 0.08), k, smoothstep(0.03, 0.07, iv));
                        ton = 1.0;
                    }
                }

                // lice
                float4 lice = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                boja = lerp(boja, lice.rgb, lice.a * _Kristal);

                // svetla ivica i crtani odsjaji
                float rub = smoothstep(0.52, 0.42, nv);
                boja = lerp(boja, _Ivica.rgb, rub * 0.75 * (1.0 - lice.a * _Kristal));
                float2 e = TransformWorldToViewDir(N).xy;
                float sjaj = Mrlja(e, float2(-0.50, 0.56), float2(0.15, 0.085), 0.75);
                sjaj = max(sjaj, Mrlja(e, float2(-0.68, 0.32), float2(0.075, 0.035), 1.2));
                sjaj = max(sjaj, Mrlja(e, float2(0.56, 0.50), float2(0.13, 0.07), -0.75));
                boja = lerp(boja, float3(1.0, 0.95, 0.78), sjaj * 0.9 * (1.0 - lice.a * _Kristal));

                float3 sv2 = min(l.color, 1.6) * 0.62 + 0.40;
                boja *= sv2 * lerp(float3(1.0, 0.86, 0.80), 1.0, step(0.95, ton)) * ton;
                return half4(MixFog(boja, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Kontura"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex VertKontura
            #pragma fragment FragKontura
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            Izlaz VertKontura(Ulaz v)
            {
                Izlaz o = Vert(v);
                float daljina = distance(_WorldSpaceCameraPos, o.positionWS);
                o.positionWS += normalize(o.normalWS) * (_Kontura * clamp(daljina * 0.12, 0.6, 3.0));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 FragKontura(Izlaz i) : SV_Target { return half4(MixFog(_Linija.rgb, i.fogFactor), 1); }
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
            half4 FragDubina(Izlaz i) : SV_Target { return i.positionCS.z; }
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
            half4 FragNormale(Izlaz i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
