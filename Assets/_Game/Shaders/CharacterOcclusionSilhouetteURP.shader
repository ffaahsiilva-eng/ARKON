Shader "Survival2D/CharacterOcclusionSilhouetteURP"
{
    Properties
    {
        _BorderColor ("Occluded Border Color", Color) = (0.0, 0.95, 1.0, 1.0)
        _BorderWidth ("Border Width (World)", Range(0.005, 0.12)) = 0.038
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BorderColor;
            float _BorderWidth;
        CBUFFER_END
        ENDHLSL

        // ====================================================================
        // PASS 0: MarkOccluded (Sets Stencil Bit 1 = 2 on occluded character pixels)
        // Requires visible characters to have written Stencil Bit 0 = 1.
        // ====================================================================
        Pass
        {
            Name "MarkOccluded"
            Cull Back
            ZTest Greater
            ZWrite Off
            ColorMask 0

            Stencil
            {
                Ref 3
                ReadMask 1
                WriteMask 2
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertMark
            #pragma fragment FragMark
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings VertMark(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 FragMark(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ====================================================================
        // PASS 1: DepthReset (Resets depth to Far ONLY where Stencil Bit 1 == 2)
        // Enables occluded characters to render with normal ZTest LEqual + ZWrite On!
        // ====================================================================
        Pass
        {
            Name "DepthReset"
            Cull Off
            ZTest Always
            ZWrite On
            ColorMask 0

            Stencil
            {
                Ref 2
                ReadMask 2
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertDepthReset
            #pragma fragment FragDepthReset

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings VertDepthReset(uint vertexID : SV_VertexID)
            {
                Varyings output;
                float2 uv = float2((vertexID << 1) & 2, vertexID & 2);
                float2 ndc = uv * 2.0 - 1.0;
                output.positionCS = float4(ndc.x, ndc.y, UNITY_RAW_FAR_CLIP_VALUE, 1.0);
                return output;
            }

            half4 FragDepthReset(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ====================================================================
        // PASS 2: OccludedBorder (Crisp outer border ONLY around occluded silhouette)
        // Masked out of both visible (Bit 0) and occluded (Bit 1) character interiors!
        // ====================================================================
        Pass
        {
            Name "OccludedBorder"
            Cull Off
            ZTest Greater
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref 0
                ReadMask 3
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertBorder
            #pragma fragment FragBorder
            #pragma multi_compile_instancing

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

            Varyings VertBorder(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));

                // Never expand downward into the ground plane at Y = 0 so boots never bleed in open streets
                float3 expandDir = normalWS;
                if (positionWS.y < 0.18)
                {
                    expandDir.y = max(expandDir.y, 0.0);
                    float groundFade = smoothstep(0.02, 0.16, positionWS.y);
                    expandDir *= groundFade;
                }

                positionWS += expandDir * _BorderWidth;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 FragBorder(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return _BorderColor;
            }
            ENDHLSL
        }
    }
}
