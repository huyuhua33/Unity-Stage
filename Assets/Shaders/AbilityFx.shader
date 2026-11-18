Shader "OverMyDeadBody/AbilityFX"
{
    Properties
    {
        _Roundness ("Round particle (0 = ribbon)", Range(0, 1)) = 1
        _Intensity ("Intensity", Range(0, 4)) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Roundness;
                float _Intensity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float radial = 1.0 - smoothstep(0.0, 1.0, length(p));
                float ribbon = 1.0 - smoothstep(0.2, 1.0, abs(p.y));
                float alpha = lerp(ribbon, radial * radial, _Roundness);
                return half4(input.color.rgb * _Intensity, input.color.a * alpha);
            }
            ENDHLSL
        }
    }
}
