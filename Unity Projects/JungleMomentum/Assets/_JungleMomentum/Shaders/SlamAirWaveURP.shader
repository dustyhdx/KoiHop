Shader "JungleMomentum/VFX/SlamAirWaveURP"
{
    Properties
    {
        _WaveColor ("Wave Color", Color) = (0.96, 0.94, 0.86, 0.45)
        _AccentColor ("Accent Tint", Color) = (1.0, 0.84, 0.35, 0.35)
        _Progress ("Progress", Range(0, 1)) = 0.0
        _Intensity ("Intensity", Range(0, 2)) = 1.0
        _WaveCount ("Concentric Wave Count", Range(1, 5)) = 3.0
        _Seed ("Angular Seed", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlamAirWaveForward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _WaveColor;
                half4 _AccentColor;
                float _Progress;
                float _Intensity;
                float _WaveCount;
                float _Seed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) discard;

                float angle = atan2(p.y, p.x);

                // Subtle organic angular shimmer modulation so it reads as rippling air pressure, never a flat solid circle
                float angMod =
                    0.55 +
                    0.22 * sin(angle * 7.0 + _Seed * 3.1 + _Progress * 5.0) +
                    0.15 * cos(angle * 13.0 - _Seed * 2.3 - _Progress * 7.5) +
                    0.08 * sin(angle * 19.0 + _Seed * 5.7);

                // Concentric outward-traveling air-pressure wave crests
                float leadR = lerp(0.14, 0.92, pow(_Progress, 0.72));
                float waveAccum = 0.0;

                // Primary leading pressure shimmer
                float d0 = abs(r - leadR);
                float w0 = exp(-pow(d0 / 0.075, 2.0)) * 0.85;

                // Secondary trailing harmonic ripple
                float r1 = max(0.05, leadR - 0.16);
                float d1 = abs(r - r1);
                float w1 = exp(-pow(d1 / 0.065, 2.0)) * 0.55 * smoothstep(0.08, 0.30, _Progress);

                // Faint third inner echo
                float r2 = max(0.04, leadR - 0.31);
                float d2 = abs(r - r2);
                float w2 = exp(-pow(d2 / 0.055, 2.0)) * 0.32 * smoothstep(0.20, 0.48, _Progress);

                waveAccum = (w0 + w1 + w2) * angMod;

                // Soft radial edge feathering (fades cleanly at center and outer quad boundary)
                float edgeMask = smoothstep(0.04, 0.22, r) * (1.0 - smoothstep(0.76, 0.99, r));

                // Smooth temporal fade-in and long restrained fade-out
                float lifeFade = smoothstep(0.0, 0.08, _Progress) * pow(saturate(1.0 - _Progress), 1.45);

                float alpha = saturate(waveAccum * edgeMask * lifeFade * _Intensity * _WaveColor.a);

                // Subtle warm-white air shimmer core with faint character-accent chromatic edge tint
                float tintMix = saturate(w0 * 0.55 + (1.0 - r) * 0.25);
                half3 col = lerp(_WaveColor.rgb, _AccentColor.rgb, tintMix * 0.42);
                col += half3(0.14, 0.15, 0.16) * w0 * lifeFade;

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
