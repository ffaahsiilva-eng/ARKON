Shader "Survival2D/ComicToonLiteURP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (0.95, 0.95, 0.95, 1)
        _ShadowColor ("Shadow Tint", Color) = (0.42, 0.46, 0.60, 1)
        _RampThreshold ("Cel Threshold", Range(0.0, 1.0)) = 0.36
        _RampSmooth ("Cel Smoothness", Range(0.01, 0.5)) = 0.08
        _Saturation ("Cartoon Saturation", Range(0.5, 2.5)) = 1.28
        _ColorLift ("Subtle Color Lift", Range(0.0, 0.5)) = 0.0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Single Pass Silhouette Outline)]
        _OutlineThreshold ("Outline Rim Threshold", Range(0.4, 0.98)) = 0.68
        _OutlineSmooth ("Outline Smoothness", Range(0.005, 0.2)) = 0.05
        _OutlineStrength ("Outline Strength", Range(0.0, 1.0)) = 0.92
        _OutlineColor ("Outline Color", Color) = (0.04, 0.03, 0.06, 1)

        [Header(Procedural Run Vertex Animation)]
        _AnimParams ("Run Params (Phase, Weight, MinY, Height)", Vector) = (0, 0, -0.5, 1.0)

        [HideInInspector] _FadeAlpha ("Fade Alpha", Range(0.0, 1.0)) = 1.0
        [HideInInspector] _StencilRef ("Stencil Reference", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 0
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _StencilPass ("Stencil Pass Op", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadowColor;
            half _RampThreshold;
            half _RampSmooth;
            half _Saturation;
            half _ColorLift;
            half4 _EmissionColor;
            half _OutlineThreshold;
            half _OutlineSmooth;
            half _OutlineStrength;
            half4 _OutlineColor;
            float4 _AnimParams;
            half _FadeAlpha;
        CBUFFER_END

        inline void ApplyFadeDither(float2 posCS, half fadeAlpha)
        {
            if (fadeAlpha < 0.999)
            {
                half dither = frac(52.9829189 * frac(dot(floor(posCS), float2(0.06711056, 0.00583715))));
                clip(fadeAlpha - dither - 0.001);
            }
        }

        float3 ApplyRunDeformation(float3 posOS)
        {
            float runWeight = _AnimParams.y;
            if (runWeight <= 0.001) return posOS;

            float phase  = _AnimParams.x;
            float minY   = _AnimParams.z;
            float height = max(_AnimParams.w, 0.001);

            float h = saturate((posOS.y - minY) / height);

            // Smooth left/right factor across X center so torso/pelvis stays seamless
            float side = smoothstep(0.015, 0.065, abs(posOS.x)) * (posOS.x >= 0.0 ? 1.0 : -1.0);
            float legPhase = phase + (posOS.x < 0.0 ? 3.14159265 : 0.0);
            float armPhase = phase + (posOS.x >= 0.0 ? 3.14159265 : 0.0);

            // 1. Leg swing (bottom 42% of height)
            float legMask = smoothstep(0.43, 0.16, h);
            float strideZ = sin(legPhase) * (0.14 * height) * legMask * abs(side) * runWeight;
            float liftY   = max(0.0, cos(legPhase)) * (0.09 * height) * legMask * abs(side) * runWeight;

            // 2. Counter-swinging arms (48%..78% height, outer shoulders)
            float armMask = smoothstep(0.45, 0.56, h) * smoothstep(0.80, 0.68, h) * smoothstep(0.08 * height, 0.16 * height, abs(posOS.x));
            float armZ    = sin(armPhase) * (0.09 * height) * armMask * runWeight;

            // 3. Subtle upper torso forward lean during sprint
            float leanZ   = smoothstep(0.35, 0.85, h) * (0.06 * height) * runWeight;

            posOS.z += strideZ + armZ + leanZ;
            posOS.y += liftY;
            return posOS;
        }
        ENDHLSL

        // ====================================================================
        // SINGLE-PASS VIVID CARTOON CEL SHADING + FRESNEL COMIC OUTLINE
        // ====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            Stencil
            {
                Ref [_StencilRef]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 animPosOS = ApplyRunDeformation(input.positionOS.xyz);
                VertexPositionInputs posInputs = GetVertexPositionInputs(animPosOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ApplyFadeDither(input.positionCS.xy, _FadeAlpha);

                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                // Boost cartoon vibrance while keeping dark inks and creases deep
                half luma = dot(texColor.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 vividTex = max(lerp(half3(luma, luma, luma), texColor.rgb, _Saturation), 0.0);
                half3 albedo = lerp(vividTex, half3(1.0, 1.0, 1.0), _ColorLift * 0.25) * _BaseColor.rgb;

                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);

                half4 shadowMask = half4(1, 1, 1, 1);

                // Main Directional Light (crisp 2-band cel shading matching dark dungeon look)
                Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, shadowMask);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half mainRaw = ndl * mainLight.shadowAttenuation;
                half mainBand = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, mainRaw);

                // Grounded cool dungeon ambient matching ComicToonURP
                half3 ambient = SampleSH(normalWS);
                half3 shadedAmbient = max(ambient, _ShadowColor.rgb * 0.42);
                half3 directLighting = lerp(_ShadowColor.rgb * mainLight.color, mainLight.color, mainBand);

                // Additional Lights (Warm streetlamps and torches without expensive shadow evaluation)
                half3 extraLights = half3(0, 0, 0);
                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                    half addNdl = saturate(dot(normalWS, light.direction));
                    half atten = light.distanceAttenuation;
                    half band = smoothstep(0.06, 0.24, addNdl * atten) * smoothstep(0.02, 0.22, atten);
                    extraLights += light.color * (band * 0.85 + atten * addNdl * 0.35);
                }
                #endif

                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                    half addNdl = saturate(dot(normalWS, light.direction));
                    half atten = light.distanceAttenuation;
                    half band = smoothstep(0.06, 0.24, addNdl * atten) * smoothstep(0.02, 0.22, atten);
                    extraLights += light.color * (band * 0.85 + atten * addNdl * 0.35);
                LIGHT_LOOP_END
                #endif

                half rim = 1.0 - saturate(dot(normalWS, viewDirWS));
                half rimHighlight = smoothstep(0.60, 0.72, rim) * mainBand * 0.16;

                half3 litColor = albedo * (shadedAmbient + directLighting * 0.72 + extraLights * 0.90) + mainLight.color * rimHighlight * albedo + _EmissionColor.rgb;

                // Single-pass comic silhouette ink outline
                half outlineFactor = smoothstep(_OutlineThreshold - _OutlineSmooth, _OutlineThreshold + _OutlineSmooth, rim);
                half3 color = lerp(litColor, _OutlineColor.rgb, outlineFactor * _OutlineStrength);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ====================================================================
        // OCCLUDED BODY PASS (Triggered only by CharacterOcclusionFeature)
        // Renders where Stencil Bit 0 == 0 and depth is occluded (ZTest Greater)
        // ====================================================================
        Pass
        {
            Name "OccludedBody"
            Tags { "LightMode" = "OccludedBody" }

            Cull Back
            ZTest Greater
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref 0
                ReadMask 1
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OcclVert
            #pragma fragment OcclFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings OcclVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 animPosOS = ApplyRunDeformation(input.positionOS.xyz);
                VertexPositionInputs posInputs = GetVertexPositionInputs(animPosOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 OcclFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ApplyFadeDither(input.positionCS.xy, _FadeAlpha);

                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half luma = dot(texColor.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 vividTex = max(lerp(half3(luma, luma, luma), texColor.rgb, _Saturation), 0.0);
                half3 albedo = lerp(vividTex, half3(1.0, 1.0, 1.0), _ColorLift * 0.25) * _BaseColor.rgb;

                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Ignore building cast shadows so occluded character remains bright and crisp behind roofs
                Light mainLight = GetMainLight();
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half mainBand = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, ndl);

                half3 ambient = max(SampleSH(normalWS), _ShadowColor.rgb * 0.62);
                half3 directLighting = lerp(_ShadowColor.rgb * mainLight.color, mainLight.color, mainBand);

                half rim = 1.0 - saturate(dot(normalWS, viewDirWS));
                half3 litColor = albedo * (ambient + directLighting * 0.78) * 1.12 + _EmissionColor.rgb;

                half outlineFactor = smoothstep(_OutlineThreshold - _OutlineSmooth, _OutlineThreshold + _OutlineSmooth, rim);
                half3 color = lerp(litColor, _OutlineColor.rgb, outlineFactor * _OutlineStrength);

                return half4(color, 0.88);
            }
            ENDHLSL
        }

        // ====================================================================
        // SHADOW CASTER (WITH RUN DEFORMATION)
        // ====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 animPosOS = ApplyRunDeformation(input.positionOS.xyz);
                float3 positionWS = TransformObjectToWorld(animPosOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ApplyFadeDither(input.positionCS.xy, _FadeAlpha);
                return 0;
            }
            ENDHLSL
        }
    }
}
