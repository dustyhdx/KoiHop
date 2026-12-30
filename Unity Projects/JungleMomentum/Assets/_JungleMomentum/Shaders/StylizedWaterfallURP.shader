Shader "JungleMomentum/StylizedWaterfallURP"
{
    Properties
    {
        _WaterColor ("Cascade Core Color", Color) = (0.14, 0.82, 0.88, 0.86)
        _DeepColor ("Cascade Shadow Color", Color) = (0.04, 0.44, 0.66, 0.92)
        _FoamColor ("Foam & Mist Color", Color) = (0.94, 0.99, 1.0, 1.0)
        _ScrollSpeed ("Fall Speed", Range(0.2, 6.0)) = 2.4
        _StreakDensity ("Streak Density", Range(2.0, 24.0)) = 9.0
        _EdgeSoftness ("Edge Softness", Range(0.05, 0.45)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _ScrollSpeed;
                float _StreakDensity;
                float _EdgeSoftness;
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
                float fogFactor   : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                // Gentle billow along the cascading sheet
                posOS.z += sin(_Time.y * 2.8 + IN.uv.y * 8.0 + IN.uv.x * 3.0) * 0.08 * sin(IN.uv.y * 3.14159);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float t = _Time.y * _ScrollSpeed;

                float n1 = Noise(float2(uv.x * _StreakDensity, uv.y * 3.2 + t));
                float n2 = Noise(float2(uv.x * _StreakDensity * 1.9 + 5.2, uv.y * 6.0 + t * 1.45));
                float streak = n1 * 0.65 + n2 * 0.35;

                // Stylized crisp anime water bands + bright foam streaks
                float foamBand = smoothstep(0.58, 0.72, streak);
                float topCrest = smoothstep(0.84, 0.99, uv.y);
                float bottomSplash = smoothstep(0.18, 0.0, uv.y);
                float foamMask = saturate(foamBand * 0.72 + topCrest * 0.92 + bottomSplash * 0.95);

                half3 col = lerp(_DeepColor.rgb, _WaterColor.rgb, smoothstep(0.25, 0.68, streak));
                col = lerp(col, _FoamColor.rgb, foamMask);

                // Soft feathered side/top/bottom alpha so waterfall never shows hard quad edges
                float sideMask = smoothstep(0.0, _EdgeSoftness, uv.x) * smoothstep(1.0, 1.0 - _EdgeSoftness, uv.x);
                float vertMask = smoothstep(0.0, 0.06, uv.y) * smoothstep(1.0, 0.95, uv.y);
                float alpha = saturate((_WaterColor.a * (0.72 + 0.28 * foamMask)) * sideMask * vertMask);

                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
