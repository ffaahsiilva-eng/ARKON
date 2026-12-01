Shader "Survival2D/CartoonWaterURP"
{
    Properties
    {
        _ShallowColor ("Shallow Water Color", Color) = (0.20, 0.80, 0.98, 0.90)
        _DeepColor ("Deep Water Color", Color) = (0.06, 0.46, 0.84, 0.95)
        _FoamColor ("Cartoon Foam Color", Color) = (0.94, 0.98, 1.0, 0.95)
        _RippleScale ("Ripple Scale (World)", Float) = 0.42
        _WaveSpeed ("Wave Speed", Float) = 0.85
        _EdgeFoamWidth ("Edge Foam Width (UV)", Range(0.0, 0.25)) = 0.045
        _SparkleThreshold ("Foam Sparkle Threshold", Range(0.5, 0.98)) = 0.84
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

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _RippleScale;
                float _WaveSpeed;
                float _EdgeFoamWidth;
                half _SparkleThreshold;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS.y += sin(posWS.x * 0.9 + _Time.y * _WaveSpeed * 1.4) * 0.015
                         + cos(posWS.z * 0.8 + _Time.y * _WaveSpeed * 1.1) * 0.015;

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

                // Dual overlapping cartoon wave bands
                float w1 = sin(p.x * 2.1 + p.y * 1.4 + t * 1.3) * 0.5 + 0.5;
                float w2 = cos(p.x * 1.6 - p.y * 2.3 - t * 1.0) * 0.5 + 0.5;
                half wave = (w1 + w2) * 0.5;

                // Crisp 2-tone cel water color
                half waterBand = smoothstep(0.38, 0.52, wave);
                half4 baseWater = lerp(_DeepColor, _ShallowColor, waterBand);

                // Cel-shaded white wave crests / sparkles
                half crest = smoothstep(_SparkleThreshold, _SparkleThreshold + 0.04, wave);

                // Shoreline foam along quad UV borders
                float edgeDist = min(min(input.uv.x, 1.0 - input.uv.x), min(input.uv.y, 1.0 - input.uv.y));
                float foamWave = _EdgeFoamWidth + sin(p.x * 3.0 + p.y * 3.0 + t * 2.0) * (_EdgeFoamWidth * 0.25);
                half edgeFoam = 1.0 - smoothstep(foamWave * 0.7, foamWave, edgeDist);

                half foamMask = saturate(max(crest * 0.75, edgeFoam));
                half3 finalRgb = lerp(baseWater.rgb, _FoamColor.rgb, foamMask);
                half finalAlpha = lerp(baseWater.a, _FoamColor.a, foamMask);

                finalRgb = MixFog(finalRgb, input.fogFactor);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
