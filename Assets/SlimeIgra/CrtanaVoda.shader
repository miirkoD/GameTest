Shader "SlimeIgra/CrtanaVoda"
{
    Properties
    {
        [MainColor] _BaseColor("Plitko", Color) = (0.36,0.68,0.68,1)
        _Duboko("Duboko", Color) = (0.10,0.34,0.47,1)
        _Pena("Pena", Color) = (0.93,0.97,0.93,1)
        _Sum("Sum", 2D) = "gray" {}
        _Dubina("Dubina prelaza", Float) = 3.2
        _Tok("Brzina", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" }
        Pass
        {
            Name "Voda"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _Duboko;
                float4 _Pena;
                float4 _Sum_ST;
                float _Dubina;
                float _Tok;
            CBUFFER_END
            TEXTURE2D(_Sum); SAMPLER(sampler_Sum);

            struct Ulaz { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Izlaz { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Izlaz Vert(Ulaz v)
            {
                Izlaz o = (Izlaz)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Izlaz i) : SV_Target
            {
                float3 p = i.positionWS;
                float2 ekran = i.positionCS.xy / _ScaledScreenParams.xy;
                float dno = LinearEyeDepth(SampleSceneDepth(ekran), _ZBufferParams);
                float3 V = normalize(GetCameraPositionWS() - p);
                float d = max(dno - i.positionCS.w, 0.0) * saturate(abs(V.y) + 0.12); // koliko je duboko ispod tačke
                float t = _Time.y * _Tok;

                float s1 = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.xz / 14.0 + float2(t * 0.012, t * 0.007)).g;
                float s2 = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.zx / 9.0 - float2(t * 0.010, t * 0.014)).g;
                float s3 = SAMPLE_TEXTURE2D(_Sum, sampler_Sum, p.xz / 60.0 + t * 0.003).r;
                float m = (s1 + s2) * 0.5;

                float k = saturate(d / _Dubina + (s3 - 0.5) * 0.35);
                float3 boja = lerp(_BaseColor.rgb, _Duboko.rgb, floor(k * 5.0 + m * 0.9) / 5.0);

                // talasići: tanke svetle crte
                float crta = 1.0 - smoothstep(0.0, 0.016, abs(m - 0.5 - (s3 - 0.5) * 0.12));
                boja = lerp(boja, _BaseColor.rgb * 1.35, crta * 0.32);
                float blesak = smoothstep(0.725, 0.74, m);
                boja = lerp(boja, _Pena.rgb, blesak * 0.40);

                // pena uz obalu i kamenje
                float ivica = 1.0 - saturate(d / 0.42);
                float pena = step(0.62 - (s1 - 0.5) * 0.7, ivica);
                float prsten = step(0.90, sin(d * 5.5 - t * 1.1 + (s2 - 0.5) * 5.0)) * step(d, 1.5) * step(0.42, s1);
                pena = max(pena, prsten * 0.75);
                boja = lerp(boja, _Pena.rgb, pena);

                float4 sc = TransformWorldToShadowCoord(p);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    sc = ComputeScreenPos(i.positionCS);
                #endif
                Light l = GetMainLight(sc);
                boja *= (min(l.color, 1.6) * 0.78 + 0.12) * lerp(float3(0.62, 0.68, 0.82), 1.0, saturate(l.shadowAttenuation));
                float al = saturate(lerp(0.50, 0.97, smoothstep(0.0, 1.5, d)) + pena);
                return half4(MixFog(boja, i.fogFactor), al);
            }
            ENDHLSL
        }
    }
}
