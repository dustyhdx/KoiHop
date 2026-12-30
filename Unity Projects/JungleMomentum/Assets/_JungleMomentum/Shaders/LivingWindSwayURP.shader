Shader "JungleMomentum/LivingWindSwayURP"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.95, 0.78, 0.28, 1.0)
        _TrimColor ("Accent / Trim Color", Color) = (0.16, 0.18, 0.24, 1.0)
        _ShadowTint ("Cel Shadow Tint", Color) = (0.48, 0.54, 0.72, 1.0)
        _WindSpeed ("Wind Speed", Range(0.2, 6.0)) = 2.1
        _WindStrength ("Wind Sway Amplitude", Range(0.0, 1.5)) = 0.28
        _WindFreq ("Spatial Wave Frequency", Range(0.2, 5.0)) = 1.6
        _PinTop ("Pin Top Edge (1=Banner/Vine, 0=Tree/Bush)", Range(0, 1)) = 1.0
        _StripeTrim ("Banner Trim Pattern (0=Solid/Foliage, 1=Banner)", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TrimColor;
                half4 _ShadowTint;
                float _WindSpeed;
                float _WindStrength;
                float _WindFreq;
                float _PinTop;
                float _StripeTrim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float fogFactor   : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
                float phase = (worldOrigin.x * 0.17 + worldOrigin.z * 0.13 + worldOrigin.y * 0.09);

                // Weight: if _PinTop == 1, top (y = +0.5 or uv.y = 1) is pinned and bottom flutters;
                // if _PinTop == 0, bottom (y = -0.5 or uv.y = 0) is rooted and crown sways.
                float hangW = saturate(1.0 - IN.uv.y);
                float treeW = saturate(IN.uv.y);
                float swayMask = lerp(treeW * treeW, hangW * hangW, _PinTop);

                float t = _Time.y * _WindSpeed + phase;
                float wave1 = sin(t + posOS.y * _WindFreq * 3.1 + posOS.x * 1.4);
                float wave2 = cos(t * 1.65 + posOS.y * _WindFreq * 5.2) * 0.35;

                posOS.z += (wave1 + wave2) * _WindStrength * swayMask;
                posOS.x += sin(t * 0.85 + posOS.y * 2.1) * _WindStrength * 0.45 * swayMask;

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS) * (isFrontFace ? 1.0 : -1.0);
                half3 albedo = _BaseColor.rgb;

                // Clean stylized banner border / emblem stripe
                if (_StripeTrim > 0.5)
                {
                    float edgeBorder = step(IN.uv.x, 0.11) + step(0.89, IN.uv.x) + step(IN.uv.y, 0.08) + step(0.92, IN.uv.y);
                    float chevron = step(abs((IN.uv.y - 0.24) - abs(IN.uv.x - 0.5) * 0.32), 0.032);
                    float trimMask = saturate(edgeBorder + chevron);
                    albedo = lerp(albedo, _TrimColor.rgb, trimMask * 0.88);
                }
                else
                {
                    // Gentle foliage height gradient for lush anime readability
                    albedo = lerp(albedo * 0.78, albedo * 1.12, saturate(IN.uv.y));
                }

                Light mainLight = GetMainLight();
                float ndl = dot(normalWS, mainLight.direction);
                float celBand = smoothstep(-0.08, 0.24, ndl);
                half3 amb = SampleSH(normalWS) * 0.65;
                half3 shadowCol = albedo * (_ShadowTint.rgb * 0.78 + amb * 0.45);
                half3 litCol = albedo * (mainLight.color * 0.92 + amb * 0.38);
                half3 col = lerp(shadowCol, litCol, celBand);

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
