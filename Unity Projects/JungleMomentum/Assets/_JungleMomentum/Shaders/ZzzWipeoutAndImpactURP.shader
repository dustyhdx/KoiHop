Shader "JungleMomentum/ZzzWipeoutAndImpactURP"
{
    Properties
    {
        _WipeoutWeight ("Wipeout Backdrop Weight", Range(0, 1)) = 0
        _ImpactWeight ("Monochrome Impact Weight", Range(0, 1)) = 0
        _AccentColor ("Character Accent Color", Color) = (1.0, 0.82, 0.0, 1.0)
        _ImpactInvert ("Impact High-Contrast Invert", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ZzzWipeoutAndImpactBlit"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _WipeoutWeight;
            float _ImpactWeight;
            half4 _AccentColor;
            float _ImpactInvert;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                half3 col = src.rgb;

                // -----------------------------------------------------------------
                // 1. ZZZ-STYLE WIPEOUT DESATURATED / GRAPHIC HALFTONE BACKDROP
                // -----------------------------------------------------------------
                if (_WipeoutWeight > 0.001)
                {
                    float luma = dot(col, half3(0.299, 0.587, 0.114));
                    // Punchy graphic contrast curve in deep cool-slate monochrome
                    float graphicLuma = saturate((luma - 0.44) * 1.38 + 0.40);
                    half3 slateMono = lerp(half3(0.06, 0.08, 0.13), half3(0.82, 0.86, 0.92), graphicLuma);
                    // Preserve a whisper of biome tint + subtle diagonal comic halftone dot pattern
                    half3 wipeCol = lerp(slateMono, col * 0.42, 0.16);

                    // Screen-space rotated comic halftone dots (subtle in midtones/shadows)
                    float2 px = uv * _ScreenParams.xy;
                    float ca = 0.8660254;
                    float sa = 0.5;
                    float2 rotPx = float2(px.x * ca - px.y * sa, px.x * sa + px.y * ca);
                    float2 cell = frac(rotPx / 7.5) - 0.5;
                    float dotDist = length(cell);
                    float dotRadius = lerp(0.36, 0.08, graphicLuma);
                    float dotMask = smoothstep(dotRadius + 0.06, dotRadius - 0.06, dotDist);
                    wipeCol = lerp(wipeCol, wipeCol * 0.68, dotMask * 0.42);

                    // Crisp subtle peripheral frame darkening + diagonal corner accent wash
                    float2 centered = uv - 0.5;
                    float rad = length(centered * float2(1.15, 1.0));
                    float vig = smoothstep(0.32, 0.88, rad);
                    wipeCol *= lerp(1.0, 0.54, vig);
                    float cornerAccent = smoothstep(0.55, 1.05, uv.x * 0.65 + (1.0 - uv.y) * 0.55);
                    wipeCol += _AccentColor.rgb * cornerAccent * 0.07;

                    col = lerp(col, wipeCol, saturate(_WipeoutWeight));
                }

                // -----------------------------------------------------------------
                // 2. RESTRAINED 1-2 FRAME PEAK MONOCHROME / RADIAL-FOCUS IMPACT FLASH
                // -----------------------------------------------------------------
                if (_ImpactWeight > 0.001)
                {
                    float luma = dot(col, half3(0.299, 0.587, 0.114));
                    float highContrast = smoothstep(0.22, 0.72, luma);
                    float monoVal = lerp(highContrast, 1.0 - highContrast, _ImpactInvert * 0.65);

                    // Subtle radial-focus contrast burst from screen center (only visible during the 1-2 frame flash!)
                    float2 dir = uv - 0.5;
                    float dist = length(dir);
                    float angle = atan2(dir.y, dir.x);
                    float rayNoise = sin(angle * 26.0) * 0.5 + 0.5;
                    float rayMask = smoothstep(0.22, 0.70, dist) * smoothstep(0.62, 0.92, rayNoise);

                    half3 ink = half3(0.05, 0.06, 0.09);
                    half3 paper = lerp(half3(0.97, 0.98, 1.0), _AccentColor.rgb, 0.22);
                    half3 impactCol = lerp(ink, paper, monoVal);
                    impactCol = lerp(impactCol, paper, rayMask * 0.52);

                    col = lerp(col, impactCol, saturate(_ImpactWeight) * 0.88);
                }

                return half4(col, src.a);
            }
            ENDHLSL
        }
    }
}
