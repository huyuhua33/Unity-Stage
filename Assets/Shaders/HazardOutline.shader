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
        [Header(Look)]
        _StrokeScale ("Stroke width", Range(0.5, 1.8)) = 1
        [HDR] _RimColor ("Rim red", Color) = (1.12, 0.105, 0.007, 1)
        [HDR] _CoreColor ("Hot core", Color) = (2.10, 0.82, 0.19, 1)
        [HDR] _GlowColor ("Halo", Color) = (0.51, 0.030, 0.003, 1)
        _GlowStrength ("Halo strength (idle)", Range(0, 3)) = 0.55
        _UrgentGlow ("Halo boost when urgent", Range(1, 5)) = 3.2
        [HDR] _DarkColor ("Dark rim", Color) = (0.035, 0.006, 0.008, 1)
        _DarkRim ("Dark rim width", Range(0, 1.2)) = 0.45
        [PerRendererData] _ClipTop ("Outline stops above this sprite V (set by script)", Float) = 10
        [PerRendererData] _Urgency ("Urgency (set by script)", Range(0, 1)) = 0
        [HDR] _LipColor ("Inner seam", Color) = (0.73, 0.20, 0.029, 1)
        _FlowRate ("Flow speed", Range(0, 0.3)) = 0.065
        _BubbleSize ("Bubble size (old look)", Range(0, 1)) = 0
        _Sparks ("Sparks rising off the top", Range(0, 2)) = 1
        _BodyTint ("Warm shade on the art", Range(0, 1)) = 0
        _SolidCorner ("Collider fallback roundness", Range(0, 1)) = 0.6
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
                half4 _RimColor, _CoreColor, _GlowColor, _LipColor, _DarkColor;
                float _UrgentGlow, _DarkRim, _Urgency, _ClipTop;
                float _StrokeScale, _GlowStrength, _FlowRate, _BubbleSize, _BodyTint, _SolidCorner, _Sparks;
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
            // Embers lifting off a top edge: x runs along the edge, h is the height above it (both in stroke radii).
            float Sparks(float x, float h, float time)
            {
                const float spacing = 3.2;
                float column = floor(x / spacing);
                float seed = frac(sin(column * 12.9898 + _Flow.x * 7.7) * 43758.5);
                float age = frac(time * (0.45 + 0.35 * seed) + seed * 3.1);
                float2 at = float2((column + 0.2 + 0.6 * seed) * spacing + 0.6 * sin(age * 6.0 + seed * 9.0), -0.2 + 3.9 * age);
                float2 delta = float2(x, h) - at;
                float size = lerp(0.95, 0.40, age);
                // Only about half the columns are lit at once, so the row never reads as a pattern.
                float lit = step(0.45, frac(seed * 7.3 + floor(time * 0.21 + seed)));
                return lit * exp2(-dot(delta, delta) / (size * size)) * smoothstep(0.0, 0.08, age) * (1.0 - age);
            }
            // Quiet halo on idle hazards; a strong one only while it is about to kill (switched on, falling, closing).
            float HaloGain() { return _GlowStrength * lerp(1.0, _UrgentGlow, saturate(_Urgency)); }
            float HaloFalloff() { return 0.65 / (1.0 + 0.9 * saturate(_Urgency)); }
            // Art baked into the room painting: a rounded heat zone from the hitbox, solved analytically.
            half4 SolidZone(float2 uv, float time)
            {
                float2 halfSize = 0.5 / _Radius.xy;
                float2 p = (uv - 0.5) / _Radius.xy;
                float corner = _SolidCorner * min(halfSize.x, halfSize.y);
                float2 q = abs(p) - halfSize + corner;
                float sd = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - corner;
                float2 n = (q.x > 0.0 && q.y > 0.0) ? normalize(q) : (q.x > q.y ? float2(1, 0) : float2(0, 1));
                n *= float2(p.x < 0.0 ? -1.0 : 1.0, p.y < 0.0 ? -1.0 : 1.0);
                float exposed = smoothstep(-0.52, 0.68, dot(n, float2(-0.32, 0.95)));
                float heat = 0.40 + 0.60 * exposed;
                float width = lerp(0.70, 1.10, exposed) * _StrokeScale;
                float d = abs(sd) / width;
                float core = 1.0 - smoothstep(0.10, 0.50, d);
                float shell = 1.0 - smoothstep(0.30, 1.00, d);
                float alpha = 1.0 - smoothstep(0.80, 1.15, d);
                float phase = TWO_PI * (PerimeterPhase(uv) - time * _FlowRate);
                half3 col = lerp(half3(0.038, 0.003, 0.006), _RimColor.rgb, heat * shell);
                col = lerp(col, _CoreColor.rgb, heat * core * (0.88 + 0.12 * sin(phase)));
                float outside = max(0.0, sd - 0.30 * width);
                float glow = sd > 0.0 ? exp2(-HaloFalloff() * outside * outside) * heat * HaloGain() * (1.0 - alpha) : 0.0;
                float ember = sd < 0.0 ? 0.30 * exp2(-0.45 * -sd) * heat * (1.0 - alpha) : 0.0;
                half3 rgb = col * alpha + _GlowColor.rgb * glow + _RimColor.rgb * 0.45 * ember;
                return half4(rgb * _Brightness, alpha + min(1.0 - alpha, 1.26 * glow + ember));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float time = _Time.y * _Flow.w + 5.0 * _Flow.x;
                if (_SolidShape > 0.5) return SolidZone(uv, time);
                half body = smoothstep(0.05, 0.35, Coverage(uv));
                // Let the hot seam touch the art itself. An opaque interior needs no outer-stroke work.
                half surfaceTint = 0;
                half3 surface = 0;
                float innerLip = 0;
                if (body > 0.0)
                {
                    // Optional warm shade over the art itself. Off by default so the painted colours stay.
                    if (_BodyTint > 0.001)
                    {
                        half3 art = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, lerp(_UvRect.xy, _UvRect.zw, saturate(uv)), 0).rgb;
                        half coolMetal = smoothstep(-0.04, 0.09, art.b - art.r);
                        half underside = (1.0 - Coverage(uv - float2(0, 0.90) * _Radius.xy))
                                       * (1.0 - Coverage(uv - float2(0, 2.60) * _Radius.xy));
                        surfaceTint = body * lerp(lerp(0.10, 0.64, coolMetal), 0.78, underside) * _BodyTint;
                        half3 patina = art.r * half3(0.63, 0.28, 0.12) + half3(0.018, 0.009, 0.006);
                        surface = lerp(patina, half3(0.027, 0.007, 0.006), underside) * surfaceTint;
                    }
                    float2 up = float2(-0.12, 0.32) * _Radius.xy;
                    innerLip = body * (1.0 - Coverage(uv + up)) * (1.0 - Coverage(uv + 7.0 * up))
                             * (1.0 - smoothstep(_ClipTop, _ClipTop + 0.6 * _Radius.y, uv.y));
                }
                if (body >= 1.0)
                    return half4(surface + _LipColor.rgb * innerLip * _Brightness, surfaceTint);

                const float reach = 4.30;
                float2 hit, nearHit = 0, nearFacing = 0;
                float mass, nearMass = 0;
                float2 facing = EdgeFacing(uv, reach, hit, mass);
                // The close ring only matters when the wide ring misses thin art; skip its 12 taps otherwise.
                bool nearDone = mass < 0.001;
                if (nearDone)
                {
                    nearFacing = EdgeFacing(uv, 1.15, nearHit, nearMass);
                    if (nearMass < 0.001) return 0;
                }
                float2 direction = mass > 0.001 ? facing : nearFacing;
                float openness = smoothstep(0.13, 0.60, length(direction));
                float2 normal = direction / max(0.001, length(direction));
                float2 outward = normal * _Radius.xy;
                float clearSide = 1.0 - max(Coverage(uv + 1.1 * outward), Coverage(uv + 2.8 * outward));
                float dist = EdgeDistance(uv, normal, reach);
                if (dist > reach - 0.01)
                {
                    if (!nearDone) nearFacing = EdgeFacing(uv, 1.15, nearHit, nearMass);
                    dist = EdgeDistance(uv, nearMass > 0.001 ? nearHit : hit, reach);
                }

                float2 edgeUV = uv - normal * dist * _Radius.xy;
                float2 artUV = float2(lerp(edgeUV.x, 1.0 - edgeUV.x, _Flow.z), edgeUV.y);
                float2 local = artUV * _Radius.z / _Radius.xy;
                float slope = dot(normal, float2(-0.32, 0.95));
                float exposed = smoothstep(-0.52, 0.68, slope);
                float brush = sin(dot(local, float2(6.1, 4.3)) + _Flow.x * TWO_PI);
                float facet = smoothstep(-0.45, 0.48, slope + 0.76 * brush);
                float heat = exposed * (0.18 + 0.82 * facet) * clearSide;
                float swell = RimSwell(edgeUV.x / _Radius.x, time) * saturate(normal.y);
                float width = (lerp(0.86, 1.35, exposed) + 0.12 * brush * exposed + _BubbleSize * swell) * _StrokeScale;
                // A dark contour hugs the art; the hot line starts just outside it. Separates warm art from the glow.
                float lineDist = max(0.0, dist - _DarkRim);
                float d = lineDist / width;
                float core = 1.0 - smoothstep(0.16, 0.58, d);
                float shell = 1.0 - smoothstep(0.35, 1.04, d);
                // Art far taller than its hitbox (a lamp on long rods): outline only the lethal part.
                float lethal = 1.0 - smoothstep(_ClipTop, _ClipTop + 0.6 * _Radius.y, edgeUV.y);
                float alpha = (1.0 - smoothstep(0.86, 1.20, d)) * lerp(0.14, 1.0, openness) * lerp(0.18, 1.0, clearSide) * lethal;
                float phase = TWO_PI * (PerimeterPhase(edgeUV) - time * _FlowRate);
                half3 baseMetal = lerp(half3(0.038, 0.003, 0.006), half3(0.32, 0.012, 0.006),
                    (1.0 - exposed) * saturate(1.0 - 2.4 * abs(d - 0.52)));
                half3 metal = lerp(baseMetal, _RimColor.rgb, heat * shell);
                metal = lerp(metal, _CoreColor.rgb * (1.0 + 0.25 * saturate(_Urgency)), heat * core * (0.92 + 0.08 * sin(phase)));
                metal = lerp(metal, _DarkColor.rgb, 1.0 - smoothstep(0.5 * _DarkRim, _DarkRim + 0.001, dist));
                float haloDistance = max(0.0, lineDist - 0.30 * width);
                float glow = exp2(-HaloFalloff() * haloDistance * haloDistance) * heat * openness * HaloGain()
                           * (1.0 - smoothstep(reach - 0.7, reach, dist)) * (1.0 - alpha) * lethal;
                float spark = _Sparks > 0.001
                    ? _Sparks * (1.0 + 0.8 * saturate(_Urgency)) * Sparks(edgeUV.x / _Radius.x, lineDist, time)
                      * exposed * saturate(normal.y * 1.6 - 0.4) * openness * clearSide * lethal * (1.0 - alpha)
                    : 0.0;
                half3 emitted = metal * alpha + _GlowColor.rgb * glow + _CoreColor.rgb * spark;
                return half4((emitted * (1.0 - body) + _LipColor.rgb * innerLip) * _Brightness + surface,
                             (alpha + min(1.0 - alpha, 1.26 * glow + spark)) * (1.0 - body) + surfaceTint);
            }
            ENDHLSL
        }
    }
}
