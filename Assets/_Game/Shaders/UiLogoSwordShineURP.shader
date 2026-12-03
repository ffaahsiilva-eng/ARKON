Shader "Survival2D/UiLogoSwordShineURP"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _ShineColor ("Shine Color", Color) = (1.0, 0.98, 0.92, 1.0)
        _ShineIntensity ("Shine Intensity", Range(0.0, 4.0)) = 2.1
        _ShineWidth ("Shine Width", Range(0.02, 0.45)) = 0.11
        _ShineTilt ("Shine Tilt", Range(-1.5, 1.5)) = 0.48
        _CycleDuration ("Cycle Duration", Range(1.0, 10.0)) = 3.4
        _SweepDuration ("Sweep Duration", Range(0.2, 2.0)) = 0.68

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                half4  color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _ShineColor;
                float _ShineIntensity;
                float _ShineWidth;
                float _ShineTilt;
                float _CycleDuration;
                float _SweepDuration;
            CBUFFER_END

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoord) * i.color;

                // Periodic diagonal sword-slash gleam across the metallic logo
                float cycleT = fmod(_Time.y, _CycleDuration);
                float sweepProgress = saturate(cycleT / max(0.05, _SweepDuration));
                float isSweeping = step(cycleT, _SweepDuration);

                // Sweep from -0.55 to 1.55 along tilted UV axis
                float slashCoord = i.texcoord.x + (i.texcoord.y - 0.5) * _ShineTilt;
                float sweepPos = lerp(-0.55, 1.55, sweepProgress);
                float dist = abs(slashCoord - sweepPos);

                float core = smoothstep(_ShineWidth * 0.45, 0.0, dist);
                float halo = smoothstep(_ShineWidth * 1.4, 0.0, dist) * 0.45;
                float gleam = (core + halo) * isSweeping * tex.a;

                half3 finalRgb = tex.rgb + _ShineColor.rgb * (gleam * _ShineIntensity);
                return half4(finalRgb, tex.a);
            }
            ENDHLSL
        }
    }
}
