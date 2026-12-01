Shader "Survival2D/CharacterOcclusionSilhouetteURP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BorderColor ("Occluded Border Color", Color) = (0.0, 0.95, 1.0, 1.0)
        _BorderThreshold ("Border Rim Threshold", Range(0.2, 0.95)) = 0.52
        _BorderSmooth ("Border Smoothness", Range(0.01, 0.25)) = 0.05
        _BorderStrength ("Border Strength", Range(0.0, 1.0)) = 0.98
        _BorderExpand ("Mesh Border Extrusion", Range(0.0, 0.08)) = 0.022
        _OccludedAlpha ("Occluded Alpha", Range(0.2, 1.0)) = 0.94
        _OccludedBrightness ("Occluded Brightness", Range(0.5, 2.5)) = 1.30
        _InnerGlowColor ("Inner Glow Color", Color) = (0.1, 0.85, 1.0, 1.0)
        _InnerGlowStrength ("Inner Glow Strength", Range(0.0, 1.0)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+150"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _BorderColor;
            half _BorderThreshold;
            half _BorderSmooth;
            half _BorderStrength;
            float _BorderExpand;
            half _OccludedAlpha;
            half _OccludedBrightness;
            half4 _InnerGlowColor;
            half _InnerGlowStrength;
        CBUFFER_END
        ENDHLSL

        // ====================================================================
        // OCCLUDED SILHOUETTE PASS
        // Only executes where geometry fails standard depth (i.e. behind obstacles)
        // Preserves full character texture and model with vivid comic border
        // ====================================================================
        Pass
        {
            Name "OccludedSilhouette"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZTest Greater
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                float3 positionWS = posInputs.positionWS;
                float3 normalWS = normalize(normInputs.normalWS);

                // Subtle vertex expansion so border reaches outside the original silhouette
                positionWS += normalWS * _BorderExpand;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // 1. Base cartoon albedo with brightness boost so she's sharp and vibrant behind dark geometry
                half3 characterAlbedo = texColor.rgb * _BaseColor.rgb * _OccludedBrightness;

                // 2. View-dependent rim / silhouette factor
                half ndv = saturate(dot(normalWS, viewDirWS));
                half rim = 1.0 - ndv;

                // 3. Crisp comic border band around the outer contour of the character
                half borderFactor = smoothstep(_BorderThreshold - _BorderSmooth, _BorderThreshold + _BorderSmooth, rim);

                // 4. Subtle inner glow to maintain depth and shape inside the character body
                half innerGlow = pow(rim, 2.0) * _InnerGlowStrength;
                half3 bodyWithGlow = characterAlbedo + (_InnerGlowColor.rgb * innerGlow);

                // 5. Composite border on top of the character body
                half3 finalRgb = lerp(bodyWithGlow, _BorderColor.rgb, borderFactor * _BorderStrength);

                // 6. Alpha
                half finalAlpha = _OccludedAlpha * _BaseColor.a * texColor.a;

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
