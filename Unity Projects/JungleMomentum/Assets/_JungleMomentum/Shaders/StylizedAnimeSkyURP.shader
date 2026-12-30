Shader "JungleMomentum/StylizedAnimeSkyURP"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.12, 0.46, 0.92, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.36, 0.76, 0.98, 1)
        _HorizonColor ("Horizon Glow Color", Color) = (0.98, 0.90, 0.72, 1)
        _GroundColor ("Lower Horizon / Mist Color", Color) = (0.16, 0.34, 0.42, 1)
        _SunColor ("Sun Core Color", Color) = (1.0, 0.96, 0.82, 1)
        _SunHaloColor ("Sun Halo Color", Color) = (1.0, 0.78, 0.42, 1)
        _SunSize ("Sun Disc Size", Range(0.01, 0.15)) = 0.042
        _CloudColor ("Stylized Cloud Tint", Color) = (1.0, 0.98, 0.95, 1)
        _CloudOpacity ("Cloud Visibility", Range(0, 1)) = 0.55
        _CloudSpeed ("Cloud Drift Speed", Float) = 0.012
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunHaloColor;
                float _SunSize;
                half4 _CloudColor;
                float _CloudOpacity;
                float _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                for (int i = 0; i < 3; i++)
                {
                    v += a * Noise(p);
                    p = p * 2.05 + float2(17.1, 31.7);
                    a *= 0.45;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float h = d.y;

                // Clean anime 3-band vertical gradient
                half3 skyUpper = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0, 0.24, h));
                skyUpper = lerp(skyUpper, _ZenithColor.rgb, smoothstep(0.22, 0.78, h));
                half3 col = lerp(_GroundColor.rgb, skyUpper, smoothstep(-0.18, 0.02, h));

                // Sun disc & stylized warm halo aligned with Main Directional Light
                Light mainLight = GetMainLight();
                float3 sunDir = normalize(mainLight.direction);
                float sunDot = saturate(dot(d, sunDir));
                float sunDisc = smoothstep(1.0 - _SunSize * 0.04, 1.0 - _SunSize * 0.015, sunDot);
                float sunHalo = pow(sunDot, 10.0) * 0.45 + pow(sunDot, 64.0) * 0.55;
                col += _SunHaloColor.rgb * sunHalo + _SunColor.rgb * sunDisc * 1.4;

                // Crisp anime painted cumulus cloud bands above horizon
                if (h > 0.02 && _CloudOpacity > 0.001)
                {
                    float2 cloudUV = d.xz / (h + 0.22) * 1.35 + float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);
                    float c = Fbm(cloudUV);
                    float cloudStep = smoothstep(0.56, 0.64, c);
                    float cloudHighlight = smoothstep(0.66, 0.74, c);
                    float heightFade = smoothstep(0.02, 0.16, h) * smoothstep(0.85, 0.35, h);
                    half3 cCol = lerp(_MidSkyColor.rgb * 0.95 + _CloudColor.rgb * 0.35, _CloudColor.rgb * 1.08, cloudHighlight);
                    col = lerp(col, cCol, cloudStep * heightFade * _CloudOpacity);
                }

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
