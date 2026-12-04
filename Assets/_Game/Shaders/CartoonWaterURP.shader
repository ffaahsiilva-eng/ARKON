Shader "Survival2D/CartoonWaterURP"
{
    Properties
    {
        _ShallowColor ("Shallow Water Color", Color) = (0.14, 0.78, 0.94, 0.88)
        _DeepColor ("Deep Water Color", Color) = (0.04, 0.34, 0.68, 0.96)
        _FresnelColor ("Fresnel Sky Reflection", Color) = (0.55, 0.92, 1.0, 1.0)
        _CausticColor ("Caustic Shimmer Color", Color) = (0.65, 0.96, 1.0, 0.65)
        _FoamColor ("Foam Color", Color) = (0.95, 0.99, 1.0, 0.95)
        _SpecularColor ("Sun Specular Color", Color) = (1.0, 0.97, 0.88, 1.0)
        _RippleScale ("Ripple Scale (World)", Float) = 0.55
        _WaveSpeed ("Wave Speed", Float) = 1.05
        _WaveHeight ("Vertex Wave Height", Range(0.0, 0.08)) = 0.022
        _EdgeFoamWidth ("Edge Foam Width (UV)", Range(0.0, 0.25)) = 0.055
        _SparkleThreshold ("Foam Sparkle Threshold", Range(0.5, 0.98)) = 0.80
        _SpecPower ("Specular Sharpness", Range(8.0, 256.0)) = 96.0
        _SpecStrength ("Specular Strength", Range(0.0, 2.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "CartoonWater"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FresnelColor;
                half4 _CausticColor;
                half4 _FoamColor;
                half4 _SpecularColor;
                float _RippleScale;
                float _WaveSpeed;
                float _WaveHeight;
                float _EdgeFoamWidth;
                half _SparkleThreshold;
                float _SpecPower;
                float _SpecStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453123);
            }

            float VoronoiCaustic(float2 uv, float time)
            {
                float2 i = floor(uv);
                float2 f = frac(uv);
                float minDist = 1.0;

                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 neighbor = float2((float)x, (float)y);
                        float2 pt = Hash22(i + neighbor);
                        pt = 0.5 + 0.5 * sin(time + 6.2831 * pt);
                        float2 diff = neighbor + pt - f;
                        float d = length(diff);
                        minDist = min(minDist, d);
                    }
                }
                return minDist;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float wave1 = sin(posWS.x * 1.15 + posWS.z * 0.65 + t * 1.6);
                float wave2 = cos(posWS.z * 1.35 - posWS.x * 0.55 + t * 1.25);
                posWS.y += (wave1 + wave2) * 0.5 * _WaveHeight;

                output.positionCS = TransformWorldToHClip(posWS);
                output.positionWS = posWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float t = _Time.y * _WaveSpeed;
                float2 p = input.positionWS.xz * _RippleScale;

                // Multi-octave wave height & analytical normal for crisp reflections
                float w1 = sin(p.x * 2.3 + p.y * 1.5 + t * 1.45);
                float w2 = cos(p.x * 1.7 - p.y * 2.4 - t * 1.15);
                float w3 = sin((p.x + p.y) * 3.8 + t * 2.1) * 0.45;
                half wave = saturate((w1 + w2 + w3) * 0.25 + 0.5);

                float dHx = 2.3 * cos(p.x * 2.3 + p.y * 1.5 + t * 1.45)
                          - 1.7 * sin(p.x * 1.7 - p.y * 2.4 - t * 1.15)
                          + 1.7 * cos((p.x + p.y) * 3.8 + t * 2.1);
                float dHz = 1.5 * cos(p.x * 2.3 + p.y * 1.5 + t * 1.45)
                          + 2.4 * sin(p.x * 1.7 - p.y * 2.4 - t * 1.15)
                          + 1.7 * cos((p.x + p.y) * 3.8 + t * 2.1);
                float3 normalWS = normalize(float3(-dHx * 0.08, 1.0, -dHz * 0.08));

                // Depth + Fresnel sky reflection
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fresnel = pow(saturate(1.0 - dot(normalWS, viewDirWS)), 2.8);
                half waterBand = smoothstep(0.32, 0.62, wave);
                half4 baseWater = lerp(_DeepColor, _ShallowColor, waterBand);
                baseWater.rgb = lerp(baseWater.rgb, _FresnelColor.rgb, fresnel * 0.52);

                // Dual-layer Voronoi underwater caustics
                float c1 = VoronoiCaustic(p * 1.35 + float2(t * 0.14, -t * 0.09), t * 0.9);
                float c2 = VoronoiCaustic(p * 1.85 - float2(t * 0.11, t * 0.13), t * 1.1);
                half causticNet = pow(saturate(min(c1, c2) * 1.18), 3.2);
                baseWater.rgb += _CausticColor.rgb * (causticNet * _CausticColor.a * 0.72);

                // Sun specular highlights
                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                float ndh = saturate(dot(normalWS, halfVec));
                half spec = pow(ndh, _SpecPower) * _SpecStrength;
                half crispSpec = smoothstep(0.18, 0.30, spec) * 0.65 + spec * 0.35;
                baseWater.rgb += _SpecularColor.rgb * mainLight.color * crispSpec;

                // Wave crests + animated shoreline foam
                half crest = smoothstep(_SparkleThreshold, _SparkleThreshold + 0.05, wave);
                float edgeDist = min(min(input.uv.x, 1.0 - input.uv.x), min(input.uv.y, 1.0 - input.uv.y));
                float foamWave = _EdgeFoamWidth + sin(p.x * 3.2 + p.y * 3.2 + t * 2.2) * (_EdgeFoamWidth * 0.28);
                half edgeFoam = 1.0 - smoothstep(foamWave * 0.62, foamWave, edgeDist);

                half foamMask = saturate(max(crest * 0.72, edgeFoam * 0.92));
                half3 finalRgb = lerp(baseWater.rgb, _FoamColor.rgb, foamMask);
                half finalAlpha = lerp(baseWater.a, _FoamColor.a, foamMask);

                finalRgb = MixFog(finalRgb, input.fogFactor);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
