Shader "OverMyDeadBody/BeerRefill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Can sprite", 2D) = "white" {}
        [PerRendererData] _Fill ("Liquid height", Range(0,1)) = 0
        [PerRendererData] _Glint ("Ready glint", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float _Fill, _Glint;
            CBUFFER_END

            struct Attributes { float3 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.vertex);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                half4 art = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                clip(art.a - 0.015);
                if (_Glint > 0)
                {
                    float band = 1.0 - smoothstep(0.02, 0.16, abs(uv.x + uv.y * 0.34 - lerp(1.25, 0.12, _Glint)));
                    return half4(1.0, 0.90, 0.58, art.a * band * 0.94);
                }

                float2 dx = float2(_MainTex_TexelSize.x * 1.5, 0);
                float2 dy = float2(0, _MainTex_TexelSize.y * 1.5);
                float inside = min(min(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+dx).a,
                                       SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-dx).a),
                                   min(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+dy).a,
                                       SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-dy).a));
                float ink = dot(art.rgb, float3(0.25,0.55,0.20));
                half3 glass = lerp(half3(0.29,0.40,0.62), half3(0.82,0.90,1.0), saturate(ink + 1.0 - inside));
                // The 64px Beer sprite has transparent margins and a metal lid.
                float y = (uv.y - 0.08) / 0.71;
                float wave = (sin(uv.x * 20 + _Time.y * 5) + 0.5*sin(uv.x * 37 - _Time.y * 4)) * 0.012;
                float depth = _Fill + wave - y;
                float wet = step(0.001, _Fill) * smoothstep(-0.012, 0.012, depth);
                float foam = 1.0 - smoothstep(0.012, 0.066, depth);
                half3 beer = lerp(half3(0.83,0.32,0.015), half3(1.0,0.72,0.12), saturate(0.42 + ink * 0.55 + y * 0.23));
                beer = lerp(beer, half3(1.0,0.92,0.68), foam);
                return half4(lerp(glass, beer, wet), art.a * lerp(0.32 + 0.46*(1.0-inside) + 0.14*ink, 0.91, wet));
            }
            ENDHLSL
        }
    }
}
