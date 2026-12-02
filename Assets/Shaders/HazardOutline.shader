Shader "OverMyDeadBody/HazardOutline"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _NeutralColour ("Neutral sprite outline", Color) = (0.6, 0.7, 1, 1)
        _SourceTint ("Sprite tint", Color) = (1, 1, 1, 1)
        _UvRect ("Sprite UV rectangle", Vector) = (0, 0, 1, 1)
        _Padding ("Quad padding", Vector) = (0, 0, 0, 0)
        _Radius ("Outline radius", Vector) = (0.02, 0.02, 0, 0)
        _SolidShape ("Collider fallback", Float) = 0
        [PerRendererData] _ClipTop ("Top edge of the warning", Float) = 10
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
                half4 _NeutralColour, _SourceTint;
                float4 _UvRect, _Padding, _Radius;
                float _SolidShape, _Brightness, _ClipTop;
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
            half4 Dilate(float2 uv, float radius)
            {
                half4 nearest = 0;
                [unroll] for (int i = 0; i < 16; i++)
                {
                    float angle = i * 0.39269908;
                    half4 sample = SampleSprite(uv + float2(cos(angle), sin(angle)) * _Radius.xy * radius);
                    nearest = sample.a > nearest.a ? sample : nearest;
                }
                return nearest;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 body = SampleSprite(input.uv);
                half4 inner = Dilate(input.uv, 1.0);
                half4 near = Dilate(input.uv, 0.5);
                inner = near.a > inner.a ? near : inner;
                half4 outer = Dilate(input.uv, 1.5);
                float ring = smoothstep(0.08, 0.35, max(outer.a, inner.a)) * (1.0 - smoothstep(0.05, 0.35, body.a));
                ring *= step(input.uv.y, _ClipTop);
                // One consistent family colour makes fragmented artwork read as a single danger.
                half3 family = _NeutralColour.rgb;
                half3 bright = lerp(family, half3(1, 1, 1), 0.25);
                half3 colour = lerp(half3(0.045, 0.035, 0.10), bright, smoothstep(0.08, 0.35, inner.a));
                return half4(colour * _Brightness, ring);
            }
            ENDHLSL
        }
    }
}
