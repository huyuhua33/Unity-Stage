Shader "OverMyDeadBody/HazardOutline"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _NeutralColour ("Collider fallback fill", Color) = (1, 0.055, 0.04, 1)
        _LineColour ("Line", Color) = (1, 0.27, 0.33, 1)
        _GlowColour ("Glow", Color) = (1, 0.10, 0.24, 1)
        [PerRendererData] _Urgent ("Urgent (set by script)", Range(0, 1)) = 0
        _SourceTint ("Sprite tint", Color) = (1, 1, 1, 1)
        _UvRect ("Sprite UV rectangle", Vector) = (0, 0, 1, 1)
        _Padding ("Quad padding", Vector) = (0, 0, 0, 0)
        _Radius ("Outline radius", Vector) = (0.02, 0.02, 0, 0)
        _SolidShape ("Collider fallback", Float) = 0
        _Brightness ("Alert brightness", Range(0.5, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _NeutralColour, _SourceTint, _LineColour, _GlowColour;
                float4 _UvRect, _Padding, _Radius;
                float _SolidShape, _Brightness, _Urgent;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * (1.0 + 2.0 * _Padding.xy) - _Padding.xy;
                return output;
            }
            half4 SampleSprite(float2 uv)
            {
                float inside = step(0.0, uv.x) * step(0.0, uv.y) * step(uv.x, 1.0) * step(uv.y, 1.0);
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, lerp(_UvRect.xy, _UvRect.zw, saturate(uv))) * _SourceTint;
                return lerp(colour, half4(_NeutralColour.rgb, 1.0), _SolidShape) * inside;
            }
            // Nearest silhouette edge within 1.5 radii, as 0 (touching) … 1 (out of reach).
            float EdgeDistance(float2 uv)
            {
                float nearest = 1.0;
                [unroll] for (int ring = 1; ring <= 3; ring++)
                {
                    float r = ring * 0.5;
                    [unroll] for (int i = 0; i < 16; i++)
                    {
                        float angle = (i + ring * 0.5) * 0.39269908;
                        half a = SampleSprite(uv + float2(cos(angle), sin(angle)) * _Radius.xy * r).a;
                        // Low threshold: see-through art (metro glass panes) must still get a full-strength line.
                        if (a > 0.08) nearest = min(nearest, r / 1.5 - 0.33 * saturate((a - 0.08) / 0.3) / 1.5);
                    }
                }
                return saturate(nearest);
            }
            // 小仔 2026-12-03: a thin bright line hugging the art with a soft glow behind it, breathing instead of blinking.
            half4 Frag(Varyings input) : SV_Target
            {
                half body = SampleSprite(input.uv).a;
                float d = EdgeDistance(input.uv);
                float outside = 1.0 - smoothstep(0.08, 0.35, body);
                float stroke = 1.0 - smoothstep(0.26, 0.40, d);
                float glow = (1.0 - d) * (1.0 - d);
                float rate = lerp(2.6, 7.5, _Urgent);
                float breath = 0.5 + 0.5 * sin(_Time.y * rate);
                float glowAmount = lerp(lerp(0.30, 0.55, breath), lerp(0.55, 1.0, breath), _Urgent);
                float strokeAmount = lerp(lerp(0.82, 1.0, breath), 1.0, _Urgent);
                half3 hot = lerp(_LineColour.rgb, half3(1.0, 0.86, 0.80), (1.0 - smoothstep(0.0, 0.22, d)) * 0.55);
                half3 colour = lerp(_GlowColour.rgb, hot, stroke);
                float alpha = max(stroke * strokeAmount, glow * glowAmount) * outside * step(d, 0.999);
                return half4(colour * _Brightness, alpha);
            }
            ENDHLSL
        }
    }
}
