Shader "SlimeIgra/CrtaniTeren"
{
    // Ceo teren u jednom prolazu: osam slojeva, slikane ivice, crtane senke.
    Properties
    {
        _Kontrola0("Slojevi 1-4", 2D) = "red" {}
        _Kontrola1("Slojevi 5-8", 2D) = "black" {}
        _S0("Trava", 2D) = "gray" {}
        _S1("Suma", 2D) = "gray" {}
        _S2("Kamen", 2D) = "gray" {}
        _S3("Sneg", 2D) = "gray" {}
        _S4("Pesak", 2D) = "gray" {}
        _S5("Polje", 2D) = "gray" {}
        _S6("Put", 2D) = "gray" {}
        _S7("Vulkan", 2D) = "gray" {}
        _Sum("Sum", 2D) = "gray" {}
        _VelicinaMape("Velicina terena", Vector) = (6405,5831,0,0)
        [HideInInspector] _MainTex("BaseMap", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Main Color", Color) = (1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("Holes", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Geometry-100" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="False" "TerrainCompatible"="True" }

        Pass
        {
            Name "Teren"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Kontrola0); TEXTURE2D(_Kontrola1); SAMPLER(sampler_Kontrola0);
            TEXTURE2D(_S0); TEXTURE2D(_S1); TEXTURE2D(_S2); TEXTURE2D(_S3);
            TEXTURE2D(_S4); TEXTURE2D(_S5); TEXTURE2D(_S6); TEXTURE2D(_S7);
            SAMPLER(sampler_S0);
            TEXTURE2D(_Sum); SAMPLER(sampler_Sum);
            float4 _VelicinaMape;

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
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Izlaz Vert(Ulaz v)
            {
                Izlaz o = (Izlaz)0;
                UNITY_SETUP_INSTANCE_ID(v);
                TerrainInstancing(v.positionOS, v.normalOS, v.uv);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            #define SLOJ(t, uvw) SAMPLE_TEXTURE2D(t, sampler_S0, uvw)

            half4 Frag(Izlaz i) : SV_Target
            {
                float3 p = i.positionWS;
                float4 veliki = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.xz / 230.0);
                float4 srednji = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.zx / 41.0);
                float4 sitan = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.xz / 9.0);

                float3 N = normalize(i.normalWS);
                #if defined(UNITY_INSTANCING_ENABLED)
                    float2 nk = (i.uv / _TerrainHeightmapRecipSize.zw + 0.5) * _TerrainHeightmapRecipSize.xy;
                    N = TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nk).rgb * 2 - 1));
                #endif

                // ivice slojeva su nepravilne, kao potez četkice
                float2 uvk = i.uv + ((float2(srednji.g, srednji.a) - 0.5) * 7.0 + (float2(sitan.a, sitan.g) - 0.5) * 2.4) / _VelicinaMape.xy;
                float4 a = SAMPLE_TEXTURE2D(_Kontrola0, sampler_Kontrola0, uvk);
                float4 b = SAMPLE_TEXTURE2D(_Kontrola1, sampler_Kontrola0, uvk);

                float2 u1 = p.xz / 7.5;
                float2 u2 = float2(p.x * 0.8 + p.z * 0.6, p.z * 0.8 - p.x * 0.6) / 11.3;
                float mes = smoothstep(0.42, 0.58, srednji.r);
                float4 t0 = lerp(SLOJ(_S0, u1), SLOJ(_S0, u2), mes);
                float4 t1 = lerp(SLOJ(_S1, u1), SLOJ(_S1, u2), mes);
                float3 na = pow(abs(N), 6.0);
                na /= na.x + na.y + na.z;
                float4 t2 = SLOJ(_S2, u1) * na.y + SLOJ(_S2, p.zy / 7.5) * na.x + SLOJ(_S2, p.xy / 7.5) * na.z;
                float4 t3 = SLOJ(_S3, u2);
                float4 t4 = SLOJ(_S4, u2);
                float4 t5 = SLOJ(_S5, u1);
                float4 t6 = lerp(SLOJ(_S6, u1), SLOJ(_S6, u2), mes);
                float4 t7 = SLOJ(_S7, u2);

                float4 va = a + float4(t0.a, t1.a, t2.a, t3.a) * 0.55 * saturate(a * 5.0);
                float4 vb = b + float4(t4.a, t5.a, t6.a, t7.a) * 0.55 * saturate(b * 5.0);
                float vrh = max(max(max(va.x, va.y), max(va.z, va.w)), max(max(vb.x, vb.y), max(vb.z, vb.w))) - 0.13;
                va = max(va - vrh, 0.0);
                vb = max(vb - vrh, 0.0);
                float zbir = dot(va, 1.0) + dot(vb, 1.0);
                va /= zbir;
                vb /= zbir;

                float3 zeleno = lerp(float3(0.74, 0.93, 0.86), float3(1.02, 1.03, 0.90), smoothstep(0.30, 0.70, veliki.g));
                float3 boja = (t0.rgb * va.x + t1.rgb * va.y) * zeleno + t2.rgb * va.z + t3.rgb * va.w + t4.rgb * vb.x + t5.rgb * vb.y + t6.rgb * vb.z + t7.rgb * vb.w;
                boja *= lerp(0.93, 1.06, srednji.g);

                // senka ima mekane, lisnate ivice
                float3 ps = p + float3(sitan.a - 0.5, 0.0, sitan.g - 0.5) * 0.45;
                float4 sc = TransformWorldToShadowCoord(ps);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    sc = ComputeScreenPos(TransformWorldToHClip(p));
                #endif
                Light l = GetMainLight(sc);
                float s = dot(N, l.direction) * 0.5 + 0.5 + (sitan.a - 0.5) * 0.05;
                float ton = lerp(lerp(0.62, 0.84, smoothstep(0.42, 0.48, s)), 1.0, smoothstep(0.64, 0.70, s));
                ton = min(ton, lerp(0.56, 1.0, saturate(l.shadowAttenuation)));

                // svetlo koje se probija kroz krošnje
                float krosnja = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.xz / 13.0 + _Time.y * 0.0012).b;
                ton *= lerp(1.0, 0.80, smoothstep(0.35, 0.6, krosnja) * saturate(va.y * 1.5) * step(0.7, ton));

                float3 senka = lerp(float3(0.66, 0.78, 1.02), 1.0, smoothstep(0.5, 1.0, ton));
                boja = boja * senka * (min(l.color, 1.6) * ton * 0.80 + 0.10);
                return half4(MixFog(boja, i.fogFactor), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Terrain/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Terrain/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Terrain/Lit/DEPTHNORMALS"
    }
    Dependency "AddPassShader" = "Hidden/SlimeIgra/TerenPrazno"
    Dependency "BaseMapShader" = "SlimeIgra/CrtaniTeren"
}
