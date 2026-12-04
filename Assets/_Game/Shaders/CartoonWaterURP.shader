Shader "Survival2D/CartoonWaterURP"
{
    Properties
    {
        _ShallowColor ("Shallow Water Color", Color) = (0.08, 0.56, 0.66, 0.94)
        _DeepColor ("Deep Water Color", Color) = (0.02, 0.16, 0.32, 0.94)
        _FoamColor ("Shore Foam Color", Color) = (0.92, 0.97, 1.0, 0.85)
        _SpecularColor ("Sun Specular Color", Color) = (1.0, 0.96, 0.88, 1.0)
        _RippleScale ("Ripple Scale (World)", Float) = 1.65
        _WaveSpeed ("Wave Speed", Float) = 0.65
        _WaveHeight ("Vertex Wave Height", Range(0.0, 0.06)) = 0.014
        _NormalStrength ("Ripple Normal Strength", Range(0.05, 1.0)) = 0.34
        _RefractionStrength ("Underwater Refraction", Range(0.0, 0.08)) = 0.025
        _DepthFade ("Water Depth Absorption", Range(0.2, 6.0)) = 1.85
        _ShoreFoamDepth ("Shoreline Foam Depth", Range(0.02, 1.5)) = 0.32
        _SpecPower ("Specular Sharpness", Range(32.0, 512.0)) = 220.0
        _SpecStrength ("Specular Strength", Range(0.0, 3.0)) = 1.55
        _Smoothness ("Surface Smoothness", Range(0.5, 1.0)) = 0.93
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
            Name "RealisticURPWater"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _SpecularColor;
                float _RippleScale;
                float _WaveSpeed;
                float _WaveHeight;
                float _NormalStrength;
                float _RefractionStrength;
                float _DepthFade;
                float _ShoreFoamDepth;
                float _SpecPower;
                float _SpecStrength;
                half _Smoothness;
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
                float4 screenPos  : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float WaterFBM(float2 p, float t)
            {
                float v = 0.0;
                float amp = 0.50;
                float2 shift1 = float2(t * 0.42, t * 0.28);
                float2 shift2 = float2(-t * 0.35, t * 0.48);

                v += amp * ValueNoise(p + shift1);
                p = p * 2.07 + float2(13.1, 7.7); amp *= 0.5;
                v += amp * ValueNoise(p + shift2);
                p = p * 2.03 + float2(5.3, 19.4); amp *= 0.5;
                v += amp * ValueNoise(p - shift1 * 0.8);
                p = p * 2.05 + float2(11.7, 3.2); amp *= 0.5;
                v += amp * ValueNoise(p + shift2 * 1.15);
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float w1 = sin(posWS.x * 1.4 + posWS.z * 0.8 + t * 1.8);
                float w2 = cos(posWS.z * 1.6 - posWS.x * 0.7 + t * 1.4);
                posWS.y += (w1 + w2) * 0.5 * _WaveHeight;

                output.positionCS = TransformWorldToHClip(posWS);
                output.positionWS = posWS;
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float t = _Time.y * _WaveSpeed;
                float2 wp = input.positionWS.xz * _RippleScale;

                // Fine multi-octave FBM finite-difference normal for realistic water ripples
                const float eps = 0.06;
                float hC = WaterFBM(wp, t);
                float hX = WaterFBM(wp + float2(eps, 0.0), t);
                float hZ = WaterFBM(wp + float2(0.0, eps), t);
                float3 normalWS = normalize(float3((hC - hX) / eps * _NormalStrength, 1.0, (hC - hZ) / eps * _NormalStrength));

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 screenUV = input.screenPos.xy / max(0.0001, input.screenPos.w);

                // Scene depth & underwater refraction
                float2 refractedUV = saturate(screenUV + normalWS.xz * _RefractionStrength);
                float rawSceneDepth = SampleSceneDepth(refractedUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float surfaceEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                // Fallback depth if depth texture is unavailable or flat
                if (rawSceneDepth <= 0.00001 || waterDepth > 25.0)
                {
                    waterDepth = 1.4;
                }

                float depthFactor = 1.0 - exp(-waterDepth / max(0.1, _DepthFade));
                half3 waterTint = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depthFactor));

                // Sample refracted underwater scene color and apply Beer-Lambert absorption.
                // A cor da água domina mesmo em pouca profundidade (0.70): o corpo
                // submerso (da cintura para baixo) não aparece através da superfície.
                half3 sceneColor = SampleSceneColor(refractedUV);
                half3 underwater = lerp(sceneColor * _ShallowColor.rgb * 1.15, waterTint, saturate(depthFactor * 0.85 + 0.70));

                // Physical Schlick Fresnel & URP environment skybox reflection
                half NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);
                float3 reflectDir = reflect(-viewDirWS, normalWS);
                half3 envReflect = GlossyEnvironmentReflection(reflectDir, 1.0h - _Smoothness, 1.0h);
                half3 color = lerp(underwater, envReflect, saturate(fresnel * 0.92 + 0.12));

                // Crisp sun specular glints on micro-ripples
                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfVec));
                half spec = pow(NdotH, _SpecPower) * _SpecStrength;
                color += _SpecularColor.rgb * mainLight.color * spec;

                // Subtle fine shoreline foam (only near walls/edges, never big blobs)
                float edgeUV = min(min(input.uv.x, 1.0 - input.uv.x), min(input.uv.y, 1.0 - input.uv.y));
                float shoreMask = 1.0 - smoothstep(0.0, _ShoreFoamDepth, waterDepth);
                float uvEdgeMask = 1.0 - smoothstep(0.0, 0.035, edgeUV);
                float shoreNoise = WaterFBM(wp * 3.2, t * 1.4);
                half foam = saturate((max(shoreMask, uvEdgeMask * 0.7) - (1.0 - shoreNoise) * 0.45) * 1.8);
                color = lerp(color, _FoamColor.rgb, foam * _FoamColor.a * 0.65);

                half alpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, depthFactor) + fresnel * 0.25 + foam * 0.3);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
