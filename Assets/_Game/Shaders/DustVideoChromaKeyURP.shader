Shader "Survival2D/DustVideoChromaKeyURP"
{
    Properties
    {
        _BaseMap ("Video Frame", 2D) = "black" {}
        _Opacity ("Opacity", Range(0.0, 2.0)) = 1.0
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

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "UnlitChromaKey"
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
                half4 bg  = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(0.03, 0.03));

                // Key out dark navy video background smoothly while keeping grey/silver dust swirls
                half diff   = length(col.rgb - bg.rgb);
                half luma   = dot(col.rgb, half3(0.299, 0.587, 0.114));
                half bgLuma = dot(bg.rgb,  half3(0.299, 0.587, 0.114));

                half alpha = smoothstep(0.05, 0.22, diff) * smoothstep(bgLuma + 0.02, bgLuma + 0.12, luma);

                // Soft circular falloff near quad border to hide any edge compression pixels
                float2 centered = input.uv * 2.0 - 1.0;
                half edgeMask = 1.0 - smoothstep(0.84, 0.99, length(centered));

                alpha *= edgeMask * col.a * _Opacity;
                clip(alpha - 0.01);

                // Brighten dust slightly so swirls read crisply over the stone dungeon floor
                half3 dustColor = saturate(col.rgb * 1.45 + 0.08);
                return half4(dustColor, alpha);
            }
            ENDHLSL
        }
    }
}
