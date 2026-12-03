Shader "Survival2D/WindSlashVideoURP"
{
    Properties
    {
        _BaseMap ("Video Frame", 2D) = "black" {}
        _Opacity ("Opacity", Range(0.0, 3.0)) = 1.4
        _Brightness ("Brightness", Range(0.5, 3.0)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "WindSlashAdditive"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Opacity;
                half _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 bg  = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(0.04, 0.04));

                half diff   = length(col.rgb - bg.rgb);
                half luma   = dot(col.rgb, half3(0.299, 0.587, 0.114));
                half bgLuma = dot(bg.rgb,  half3(0.299, 0.587, 0.114));

                half alpha = smoothstep(0.08, 0.26, diff) * smoothstep(bgLuma + 0.05, bgLuma + 0.24, luma);

                float2 centered = input.uv * 2.0 - 1.0;
                half edgeMask = 1.0 - smoothstep(0.78, 0.98, length(centered));

                alpha *= edgeMask * col.a * _Opacity;
                clip(alpha - 0.01);

                return half4(col.rgb * _Brightness, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
