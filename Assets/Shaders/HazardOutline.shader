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
            Blend One OneMinusSrcAlpha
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
            // Find the occupied side of the silhouette. Keep a real hit as a fallback at sharp tips.
            float2 EdgeFacing(float2 uv, float radius, out float2 hit, out float mass)
            {
                float2 moment = 0;
                float strongest = 0;
                hit = 0;
                mass = 0;
                [unroll] for (int i = 0; i < 12; i++)
                {
                    float angle = i * (TWO_PI / 12.0);
                    float2 direction = float2(cos(angle), sin(angle));
                    float sampleAlpha = smoothstep(0.08, 0.75, Coverage(uv - direction * radius * _Radius.xy));
                    if (sampleAlpha > strongest) { strongest = sampleAlpha; hit = direction; }
                    moment += direction * sampleAlpha;
                    mass += sampleAlpha;
                }
                return moment / max(mass, 0.001);
            }

            // Measure distance to the first occupied texel, including narrow pieces of line art.
            float EdgeDistance(float2 uv, float2 outward, float reach)
            {
                const int steps = 8;
                float distance = reach;
                [unroll] for (int j = 0; j < steps; j++)
                {
                    float r = (j + 0.5) * reach / steps;
                    float a = smoothstep(0.08, 0.72, Coverage(uv - outward * r * _Radius.xy));
                    if (a >= 0.45) distance = min(distance, r);
                }
                if (distance >= reach) return reach;
                float lo = max(0, distance - reach / steps);
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float mid = (lo + distance) * 0.5;
                    if (Coverage(uv - outward * mid * _Radius.xy) > 0.36) distance = mid;
                    else lo = mid;
                }
                return distance;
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
                float lateral = (x - center) / 1.35;
                float dome = saturate(1.0 - lateral * lateral);
                return 0.70 * growth * dome * dome;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half body = smoothstep(0.05, 0.35, Coverage(uv));
                float time = _Time.y * _Flow.w + 5.0 * _Flow.x;
                // Let the hot seam touch the art itself. An opaque interior needs no outer-stroke work.
                half surfaceTint = 0;
                half3 surface = 0;
                float innerLip = 0;
                if (body > 0.0 && _SolidShape < 0.5)
                {
                    half3 art = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, lerp(_UvRect.xy, _UvRect.zw, saturate(uv)), 0).rgb;
                    // Give cold metal the warm shadow in the reference; retain already-warm paint.
                    half coolMetal = smoothstep(-0.04, 0.09, art.b - art.r);
                    half underside = (1.0 - Coverage(uv - float2(0, 0.90) * _Radius.xy))
                                   * (1.0 - Coverage(uv - float2(0, 2.60) * _Radius.xy));
                    surfaceTint = body * lerp(lerp(0.10, 0.64, coolMetal), 0.78, underside);
                    half3 patina = art.r * half3(0.63, 0.28, 0.12) + half3(0.018, 0.009, 0.006);
                    surface = lerp(patina, half3(0.027, 0.007, 0.006), underside) * surfaceTint;
                    float2 up = float2(-0.12, 0.32) * _Radius.xy;
                    innerLip = body * (1.0 - Coverage(uv + up)) * (1.0 - Coverage(uv + 7.0 * up));
                }
                if (body >= 1.0)
                    return half4(surface + half3(0.73, 0.20, 0.029) * innerLip * _Brightness, surfaceTint);

                const float reach = 4.30;
                float2 hit, nearHit;
                float mass, nearMass;
                float2 facing = EdgeFacing(uv, reach, hit, mass);
                float2 nearFacing = EdgeFacing(uv, 1.15, nearHit, nearMass);
                if (mass + nearMass < 0.001) return 0;
                float2 direction = mass > 0.001 ? facing : nearFacing;
                float openness = smoothstep(0.13, 0.60, length(direction));
                float2 normal = direction / max(0.001, length(direction));
                float2 outward = normal * _Radius.xy;
                float clearSide = 1.0 - max(Coverage(uv + 1.1 * outward), Coverage(uv + 2.8 * outward));
                float dist = EdgeDistance(uv, normal, reach);
                if (dist > reach - 0.01)
                    dist = EdgeDistance(uv, nearMass > 0.001 ? nearHit : hit, reach);

                float2 edgeUV = uv - normal * dist * _Radius.xy;
                float2 artUV = float2(lerp(edgeUV.x, 1.0 - edgeUV.x, _Flow.z), edgeUV.y);
                float2 local = artUV * _Radius.z / _Radius.xy;
                float slope = dot(normal, float2(-0.32, 0.95));
                float exposed = smoothstep(-0.52, 0.68, slope);
                float brush = sin(dot(local, float2(6.1, 4.3)) + _Flow.x * TWO_PI);
                float facet = smoothstep(-0.45, 0.48, slope + 0.76 * brush);
                float heat = exposed * (0.18 + 0.82 * facet) * clearSide;
                float swell = RimSwell(edgeUV.x / _Radius.x, time) * saturate(normal.y);
                float width = lerp(0.86, 1.35, exposed) + 0.12 * brush * exposed + 0.35 * swell;
                float d = dist / width;
                float core = 1.0 - smoothstep(0.16, 0.58, d);
                float shell = 1.0 - smoothstep(0.35, 1.04, d);
                float alpha = (1.0 - smoothstep(0.86, 1.20, d)) * lerp(0.14, 1.0, openness) * lerp(0.18, 1.0, clearSide);
                float phase = TWO_PI * (PerimeterPhase(edgeUV) - time * 0.065);
                half3 baseMetal = lerp(half3(0.038, 0.003, 0.006), half3(0.32, 0.012, 0.006),
                    (1.0 - exposed) * saturate(1.0 - 2.4 * abs(d - 0.52)));
                half3 metal = lerp(baseMetal, half3(1.12, 0.105, 0.007), heat * shell);
                metal = lerp(metal, half3(2.10, 0.82, 0.19), heat * core * (0.92 + 0.08 * sin(phase)));
                float haloDistance = max(0.0, dist - 0.30 * width);
                float glow = exp2(-0.65 * haloDistance * haloDistance) * heat * openness
                           * (1.0 - smoothstep(reach - 0.7, reach, dist)) * (1.0 - alpha);
                half3 emitted = metal * alpha + half3(0.51, 0.030, 0.003) * glow;
                return half4((emitted * (1.0 - body) + half3(0.73, 0.20, 0.029) * innerLip) * _Brightness + surface,
                             (alpha + min(1.0 - alpha, 1.26 * glow)) * (1.0 - body) + surfaceTint);
            }
            ENDHLSL
        }
    }
}
