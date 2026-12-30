Shader "JungleMomentum/StylizedTropicalWaterURP"
{
    Properties
    {
        _ShallowColor ("Shallow Turquoise", Color) = (0.14, 0.88, 0.86, 0.72)
        _DeepColor ("Deep Emerald Teal", Color) = (0.02, 0.30, 0.48, 0.96)
        _FoamColor ("Shore & Crest Foam Color", Color) = (0.95, 1.0, 0.99, 1.0)
        _CausticsColor ("Caustics Tint", Color) = (0.72, 1.0, 0.96, 1.0)
        _SpecularColor ("Sun Glint Color", Color) = (1.0, 0.97, 0.84, 1.0)
        _DepthMaxDistance ("Depth Gradient Distance", Range(0.15, 12.0)) = 1.8
        _FoamDistance ("Shoreline Foam Distance", Range(0.05, 3.0)) = 0.42
        _FoamCutoff ("Shoreline Foam Cutoff", Range(0.1, 0.9)) = 0.48
        _RefractionStrength ("Refraction Strength", Range(0.0, 0.08)) = 0.022
        _WaveScale ("Wave Tiling", Float) = 0.55
        _WaveSpeed ("Wave Speed", Float) = 0.55
        _WaveAmplitude ("Vertex Wave Height", Range(0.0, 0.35)) = 0.035
        _CausticsScale ("Caustics Scale", Float) = 1.15
        _CausticsStrength ("Caustics Strength", Range(0.0, 1.5)) = 0.48
        _FoamThreshold ("Crest Foam Threshold", Range(0.45, 0.98)) = 0.82
        _SpecSharpness ("Sun Glint Sharpness", Range(0.75, 0.998)) = 0.955
        _NormalStrength ("Ripple Normal Strength", Range(0.05, 1.5)) = 0.42
        _EmissionBoost ("Stylized Luminance Boost", Range(0.0, 0.6)) = 0.10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _CausticsColor;
                half4 _SpecularColor;
                float _DepthMaxDistance;
                float _FoamDistance;
                float _FoamCutoff;
                float _RefractionStrength;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveAmplitude;
                float _CausticsScale;
                float _CausticsStrength;
                float _FoamThreshold;
                float _SpecSharpness;
                float _NormalStrength;
                float _EmissionBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float fogFactor   : TEXCOORD3;
            };

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Smooth cellular Voronoi distance for crisp tropical caustics & shoreline foam bubbles
            float Voronoi(float2 p, float timeOffset)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float minDist = 1.0;
                float secondDist = 1.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        o = 0.5 + 0.42 * sin(timeOffset + 6.2831 * o);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < minDist)
                        {
                            secondDist = minDist;
                            minDist = d;
                        }
                        else if (d < secondDist)
                        {
                            secondDist = d;
                        }
                    }
                }
                return sqrt(secondDist) - sqrt(minDist);
            }

            // Analytic multi-wave height for crisp animated surface ripples
            float WaveHeight(float2 xz, float t)
            {
                float2 p1 = xz * _WaveScale + float2(t * 0.65, t * 0.42);
                float2 p2 = xz * (_WaveScale * 1.75) + float2(-t * 0.48, t * 0.61);
                float2 p3 = xz * (_WaveScale * 3.1) + float2(t * 0.32, -t * 0.72);
                float w1 = sin(p1.x * 2.2 + p1.y * 1.5) * 0.35 + ValueNoise(p1 * 1.4) * 0.65;
                float w2 = cos(p2.x * 1.9 - p2.y * 2.4) * 0.35 + ValueNoise(p2 * 1.4) * 0.65;
                float w3 = ValueNoise(p3);
                return w1 * 0.48 + w2 * 0.36 + w3 * 0.16;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float wave = sin(posWS.x * 1.35 + t * 2.3) * cos(posWS.z * 1.20 - t * 1.85)
                           + 0.45 * sin((posWS.x + posWS.z) * 2.1 - t * 2.9);
                posWS.y += wave * _WaveAmplitude;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);

                // 1. Animated ripple surface normal via finite differences in world XZ
                float eps = 0.08;
                float hC = WaveHeight(IN.positionWS.xz, t);
                float hX = WaveHeight(IN.positionWS.xz + float2(eps, 0.0), t);
                float hZ = WaveHeight(IN.positionWS.xz + float2(0.0, eps), t);
                float3 normalWS = normalize(float3((hC - hX) * _NormalStrength * 6.5, 1.0, (hC - hZ) * _NormalStrength * 6.5));

                // 2. Real URP Scene Depth -> physical water depth below surface
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float surfaceEyeDepth = IN.screenPos.w;
                float eyeDepthDiff = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                // Estimate vertical depth so grazing viewing angles don't over-darken shallow pools
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float verticalDepth = eyeDepthDiff * max(0.28, abs(viewDir.y));
                float depthFactor = saturate(verticalDepth / max(_DepthMaxDistance, 0.05));
                // Stylized anime 3-step soft depth ramp
                float stylizedDepth = lerp(depthFactor, smoothstep(0.08, 0.88, depthFactor), 0.55);

                // 3. Refracted underwater scene color (URP Opaque Texture)
                float2 refractOffset = normalWS.xz * _RefractionStrength * saturate(eyeDepthDiff * 1.8);
                float2 refractUV = clamp(screenUV + refractOffset, 0.002, 0.998);
                float refractedDepth = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);
                // Prevent refracting foreground objects that are in front of the water surface
                if (refractedDepth < surfaceEyeDepth)
                {
                    refractUV = screenUV;
                }
                half3 underwaterCol = SampleSceneColor(refractUV);

                // 4. Dual-layer Voronoi caustics projected onto shallow submerged bed
                float2 causticsUV1 = IN.positionWS.xz * _CausticsScale + normalWS.xz * 0.45 + float2(t * 0.28, t * 0.19);
                float2 causticsUV2 = IN.positionWS.xz * (_CausticsScale * 1.38) - normalWS.xz * 0.35 + float2(-t * 0.21, t * 0.31);
                float v1 = Voronoi(causticsUV1, t * 1.4);
                float v2 = Voronoi(causticsUV2, t * 1.1 + 1.7);
                float causticLines = saturate(smoothstep(0.22, 0.03, min(v1, v2)));
                float shallowMask = 1.0 - smoothstep(0.15, 0.95, depthFactor);
                underwaterCol += _CausticsColor.rgb * causticLines * _CausticsStrength * shallowMask;

                // 5. Depth-tinted water volume & refracted bed blend
                half3 waterTint = lerp(_ShallowColor.rgb, _DeepColor.rgb, stylizedDepth);
                float waterOpacity = lerp(_ShallowColor.a, _DeepColor.a, pow(max(stylizedDepth, 0.0), 0.72));
                half3 baseCol = lerp(underwaterCol * lerp(half3(1,1,1), _ShallowColor.rgb * 1.18, 0.45), waterTint, waterOpacity);

                // Subtle ripple shading bands under directional sunlight
                Light mainLight = GetMainLight();
                float ndl = saturate(dot(normalWS, mainLight.direction));
                float celDiffuse = lerp(0.84, 1.12, smoothstep(0.42, 0.65, ndl));
                baseCol *= celDiffuse;

                // 6. Fresnel sky shimmer & crisp stylized sun glints
                float fresnel = pow(max(1.0 - saturate(dot(normalWS, viewDir)), 0.0), 3.2);
                half3 skyReflect = lerp(_ShallowColor.rgb * 1.28, half3(0.75, 0.96, 1.0), 0.45);
                baseCol = lerp(baseCol, skyReflect, fresnel * 0.42);

                float3 halfVec = normalize(mainLight.direction + viewDir);
                float specNdh = saturate(dot(normalWS, halfVec));
                float sparkleMask = smoothstep(0.56, 0.80, ValueNoise(IN.positionWS.xz * 3.8 + float2(t * 1.4, -t * 1.1)));
                float specCel = smoothstep(_SpecSharpness - 0.005, _SpecSharpness + 0.003, specNdh) * (0.35 + 0.65 * sparkleMask);
                float specSparkle = smoothstep(0.72, 0.88, ValueNoise(IN.positionWS.xz * 6.5 + float2(-t * 1.8, t * 1.5))) * smoothstep(_SpecSharpness - 0.035, _SpecSharpness, specNdh);
                baseCol += _SpecularColor.rgb * (specCel * 0.65 + specSparkle * 0.55) * mainLight.color;

                // 7. Real depth-driven shoreline foam hugging curbs, rocks & cliffs + subtle animated crest glints
                float foamNoise = ValueNoise(IN.positionWS.xz * 2.6 + float2(t * 0.55, -t * 0.42)) * 0.65
                                + ValueNoise(IN.positionWS.xz * 5.6 + float2(-t * 0.4, t * 0.6)) * 0.35;
                // Crisp shore contact foam strictly confined near geometry edges (leaves center water crystal-clear!)
                float shoreDistNorm = saturate(verticalDepth / max(_FoamDistance, 0.03));
                float shoreBand = pow(max(1.0 - shoreDistNorm, 0.0), 1.85);
                float rippleRing = sin(shoreDistNorm * 12.0 - t * 3.6) * 0.5 + 0.5;
                float shoreFoam = smoothstep(_FoamCutoff - 0.06, _FoamCutoff + 0.06, shoreBand * 1.15 + (foamNoise - 0.52) * 0.36 * shoreBand + rippleRing * shoreBand * 0.22);
                // Thin crisp white contact rim where curbs or rocks pierce the water surface
                float innerContact = 1.0 - smoothstep(0.0, 0.045, verticalDepth);
                float crestFoam = smoothstep(_FoamThreshold, _FoamThreshold + 0.05, hC) * 0.32;
                float totalFoam = saturate(max(max(shoreFoam * 0.90, innerContact * 0.95), crestFoam));

                half3 finalCol = lerp(baseCol, _FoamColor.rgb, totalFoam * 0.92);
                finalCol += waterTint * _EmissionBoost * (1.0 - totalFoam * 0.5);
                finalCol = MixFog(finalCol, IN.fogFactor);

                // Smooth edge fade right at shallowest contact (no harsh clipping seam)
                half alpha = saturate(lerp(0.76, 1.0, totalFoam + stylizedDepth * 0.45 + fresnel * 0.3));
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
}
