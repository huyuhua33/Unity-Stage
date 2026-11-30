Shader "OverMyDeadBody/HazardOutline"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Flow ("Phase, sprite crop, flip and speed", Vector) = (0, 1, 0, 1)
        _SourceTint ("Sprite tint", Color) = (1, 1, 1, 1)
        _UvRect ("Sprite UV rectangle", Vector) = (0, 0, 1, 1)
        _Padding ("Quad padding", Vector) = (0, 0, 0, 0)
        _Radius ("Outline radius (UV xy, world z)", Vector) = (0.02, 0.02, 0.053, 0)
        _Brightness ("Alert brightness", Range(0.5, 2)) = 1
        _SolidShape ("Collider fallback", Float) = 0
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
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _SourceTint;
                float4 _UvRect, _Padding, _Radius, _Flow;
                float _SolidShape, _Brightness;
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
            half Coverage(float2 uv)
            {
                float inside = step(0.0, uv.x) * step(0.0, uv.y) * step(uv.x, 1.0) * step(uv.y, 1.0);
                if (_SolidShape > 0.5) return inside;
                float artX = lerp(uv.x, 1.0 - uv.x, _Flow.z);
                half alpha = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, lerp(_UvRect.xy, _UvRect.zw, saturate(uv)), 0).a;
                return inside * step(artX, _Flow.y) * alpha * _SourceTint.a;
            }
            half Dilate(float2 uv, float radius, float swell)
            {
                half coverage = 0;
                [unroll] for (int i = 0; i < 12; i++)
                {
                    float angle = i * (TWO_PI / 12.0);
                    float2 direction = float2(cos(angle), sin(angle));
                    float2 offset = direction * radius;
                    // Keep the underside light, especially where an obstacle sits against the floor.
                    offset.y = min(offset.y, 0.0) + 0.58 * max(offset.y, 0.0);
                    // Sampling below the fragment expands the upper rim from its existing edge.
                    offset.y += min(direction.y, 0.0) * swell * min(radius, 1.0);
                    coverage = max(coverage, Coverage(uv + offset * _Radius.xy));
                }
                return coverage;
            }

            // Travel around the silhouette in order, including the short ends of long cables.
            float PerimeterPhase(float2 uv)
            {
                float2 size = 1.0 / _Radius.xy;
                float2 d = uv - 0.5;
                float2 edge = 0.5 + 0.5 * d / max(0.001, max(abs(d.x), abs(d.y)));
                float arc;
                if (abs(d.x) > abs(d.y))
                    arc = d.x > 0 ? size.x + edge.y * size.y : 2.0 * size.x + (2.0 - edge.y) * size.y;
                else
                    arc = d.y < 0 ? edge.x * size.x : size.x + size.y + (1.0 - edge.x) * size.x;
                float perimeter = 2.0 * (size.x + size.y);
                return arc / perimeter * max(1.0, round(perimeter * _Radius.z / 1.1));
            }

            // A rounded bump deforms both bands together. Its base stays on the rim throughout the cycle.
            float RimSwell(float x, float time)
            {
                float spacing = 1.45 / _Radius.z;
                float column = floor(x / spacing);
                float seed = frac(sin(column * 17.13 + _Flow.x * 11.1) * 4375.3);
                float center = (column + 0.16 + 0.68 * seed) * spacing;
                float age = frac(time * 0.34 + seed);
                float growth = smoothstep(0.0, 0.22, age) * (1.0 - smoothstep(0.22, 0.32, age));
                float lateral = (x - center) / 2.1;
                float dome = saturate(1.0 - lateral * lateral);
                return 1.45 * growth * dome * dome;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half body = smoothstep(0.05, 0.35, Coverage(uv));
                if (body >= 1.0) return 0;
                float time = _Time.y * _Flow.w + 5.0 * _Flow.x;
                float swell = RimSwell(uv.x / _Radius.x, time);
                // Keep the stroke weight attached to the artwork while the colour drifts through it.
                float2 artUV = float2(lerp(uv.x, 1.0 - uv.x, _Flow.z), uv.y);
                float2 local = artUV * _Radius.z / _Radius.xy;
                float bend = sin(dot(local, float2(3.7, -5.1)) + TWO_PI * _Flow.x);
                float stroke = sin(dot(local, float2(9.5, 5.7)) + 1.6 * bend + TWO_PI * _Flow.x);
                float width = lerp(0.62, 1.34, smoothstep(-0.55, 0.92, stroke));
                half core = Dilate(uv, 0.5 * width, swell);
                half red = smoothstep(0.08, 0.35, max(core, Dilate(uv, width, swell)));
                half ring = max(red, smoothstep(0.08, 0.35, Dilate(uv, width + 0.38, swell)));
                half3 crust = half3(0.012, 0.002, 0.004);
                float phase = TWO_PI * (PerimeterPhase(uv) - time * 0.11);
                float current = sin(phase + 0.30 * sin(2.0 * phase) + 0.6 * core);
                half3 lava = lerp(half3(0.52, 0.010, 0.006), half3(0.76, 0.043, 0.009), smoothstep(-0.35, 0.95, current));
                half3 colour = lerp(crust, lava, red);

                return half4(colour * _Brightness, ring * (1.0 - body));
            }
            ENDHLSL
        }
    }
}
