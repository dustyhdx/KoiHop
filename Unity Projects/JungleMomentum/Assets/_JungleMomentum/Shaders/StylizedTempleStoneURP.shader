Shader "JungleMomentum/StylizedTempleStoneURP"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (0.86, 0.84, 0.78, 1.0)
        _ShadowTint ("Anime Shadow Tint", Color) = (0.48, 0.54, 0.64, 1.0)
        _BaseMap ("Albedo (Seamless)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map (Tangent)", 2D) = "bump" {}
        _BumpScale ("Normal Depth Scale", Range(0.0, 2.5)) = 1.25
        _TileScale ("World Meters Per Tile", Range(0.5, 16.0)) = 2.6
        _Smoothness ("Smoothness", Range(0.0, 0.95)) = 0.24
        _TriplanarSharpness ("Triplanar Blend Sharpness", Range(1.0, 12.0)) = 5.0
        _TopMossColor ("Top Crevice Moss Tint", Color) = (0.28, 0.52, 0.28, 1.0)
        _TopMossStrength ("Top Moss Accent", Range(0.0, 0.6)) = 0.12
        _RimColor ("Warm Rim Color", Color) = (1.0, 0.93, 0.78, 1.0)
        _RimStrength ("Subtle Rim Strength", Range(0.0, 0.5)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowTint;
                half4 _TopMossColor;
                half4 _RimColor;
                float _BumpScale;
                float _TileScale;
                float _Smoothness;
                float _TriplanarSharpness;
                float _TopMossStrength;
                float _RimStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float fogFactor   : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 geoN = normalize(IN.normalWS);
                float invTile = 1.0 / max(_TileScale, 0.25);

                // World-space triplanar weights -> 100% uniform brick/cobble scale on every box, dais, ramp & wall!
                float3 w = pow(abs(geoN), _TriplanarSharpness);
                w /= max(w.x + w.y + w.z, 1e-5);

                float2 uvX = IN.positionWS.zy * invTile;
                float2 uvY = IN.positionWS.xz * invTile;
                float2 uvZ = IN.positionWS.xy * invTile;

                half4 colX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX);
                half4 colY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY);
                half4 colZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ);
                half3 albedo = (colX.rgb * w.x + colY.rgb * w.y + colZ.rgb * w.z) * _BaseColor.rgb;

                // Triplanar UDN normal blending for crisp directional sunlight relief
                float3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                float3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                float3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);

                // Swizzle tangent normals into world axes with sign preservation
                float3 nX = float3(tX.z * sign(geoN.x), tX.y, tX.x);
                float3 nY = float3(tY.x, tY.z * sign(geoN.y), tY.y);
                float3 nZ = float3(tZ.x, tZ.y, tZ.z * sign(geoN.z));
                float3 normalWS = normalize(nX * w.x + nY * w.y + nZ * w.z);

                // Subtle organic macro stone weathering & moss patches across large courtyards (breaks grid repetition!)
                float macroWave = sin(IN.positionWS.x * 0.23 + IN.positionWS.z * 0.17) * cos(IN.positionWS.z * 0.21 - IN.positionWS.x * 0.14);
                float macroDetail = sin(IN.positionWS.x * 0.61 - IN.positionWS.z * 0.47) * 0.5 + 0.5;
                albedo *= (0.94 + macroWave * 0.07 + (macroDetail - 0.5) * 0.06);

                // Subtle moss tint tucked into recessed crevices on upward-facing surfaces
                float mortarMask = saturate((0.52 - dot(albedo, half3(0.333, 0.333, 0.333))) * 3.5);
                float upMask = saturate(geoN.y * 1.4 - 0.35);
                float mossPatch = saturate(0.55 + macroWave * 0.45);
                albedo = lerp(albedo, _TopMossColor.rgb, mortarMask * upMask * _TopMossStrength * (0.65 + 0.70 * mossPatch));

                // Main directional light + shadows with crisp stylized anime lighting
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndl = dot(normalWS, mainLight.direction);
                float litRamp = smoothstep(-0.08, 0.32, ndl);
                float shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float directFactor = litRamp * shadowAtten;

                // Stylized diffuse with warm-lit face and rich cool-tinted shadow (never muddy grey!)
                half3 ambient = SampleSH(normalWS) * 0.72;
                half3 shadowCol = albedo * (_ShadowTint.rgb * 0.72 + ambient * 0.55);
                half3 litCol = albedo * (mainLight.color * (0.82 + 0.32 * saturate(ndl)) + ambient * 0.42);
                half3 color = lerp(shadowCol, litCol, directFactor);

                // Crisp stone edge specular highlight catching directional sun
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float specPow = lerp(12.0, 96.0, _Smoothness);
                float spec = pow(saturate(dot(normalWS, halfVec)), specPow) * _Smoothness * directFactor;
                color += mainLight.color * spec * 0.65;

                // Subtle warm rim catch on stone bevels
                float rim = pow(1.0 - saturate(dot(normalWS, viewDir)), 3.5) * saturate(ndl + 0.35);
                color += _RimColor.rgb * rim * _RimStrength;

                // Additional point/spot focal lights (Hub portal & runestone lights!)
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, IN.positionWS);
                    float addNdl = saturate(dot(normalWS, addLight.direction));
                    color += albedo * addLight.color * (addNdl * addLight.distanceAttenuation * addLight.shadowAttenuation);
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttribs
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttribs IN)
            {
                ShadowVaryings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_TARGET { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttribs { float4 positionOS : POSITION; };
            struct DepthVaryings { float4 positionCS : SV_POSITION; };

            DepthVaryings DepthVert(DepthAttribs IN)
            {
                DepthVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_TARGET { return IN.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DNAttribs
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };
            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            DNVaryings DNVert(DNAttribs IN)
            {
                DNVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DNFrag(DNVaryings IN) : SV_TARGET
            {
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
