Shader "EcoDron/URP/RustPBR"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (0.35, 0.38, 0.40, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic", 2D) = "white" {}
        _Metallic ("Metallic Strength", Range(0, 1)) = 1.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.65
        _RustColor ("Rust Color", Color) = (0.43, 0.23, 0.12, 1)
        _RustAmount ("Rust Amount", Range(0, 1)) = 0.0
        _RustNoiseScale ("Rust Noise Scale", Float) = 9.0

        // Per-renderer local bounds keep wear fixed to each part as the drone turns.
        [HideInInspector] _RustBoundsCenter ("Local Center", Vector) = (0, 0, 0, 0)
        [HideInInspector] _RustBoundsExtents ("Local Extents", Vector) = (0.5, 0.5, 0.5, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // The same layout is shared by the forward, shadow and depth passes.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BumpMap_ST;
            float4 _MetallicGlossMap_ST;
            float4 _BaseColor;
            float4 _RustColor;
            float4 _RustBoundsCenter;
            float4 _RustBoundsExtents;
            float _Metallic;
            float _Smoothness;
            float _RustAmount;
            float _RustNoiseScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RustVertex
            #pragma fragment RustFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                float3 noiseCoord : TEXCOORD4;
                float3 boxCoord : TEXCOORD5;
                half4 fogAndLight : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings RustVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = n.normalWS;
                output.tangentWS = half4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.noiseCoord = input.positionOS * _RustNoiseScale;
                output.boxCoord = (input.positionOS - _RustBoundsCenter.xyz) / max(_RustBoundsExtents.xyz, 0.0001);
                output.fogAndLight = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, n.normalWS));
                return output;
            }

            // Four lattice corners at a time, without texture fetches or trigonometry.
            float4 HashCorners(float4 p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                return frac(p * (p + p));
            }

            float Noise3D(float3 p)
            {
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 xy = dot(floor(p), float3(1.0, 37.0, 113.0)) + float4(0, 1, 37, 38);
                float4 z = lerp(HashCorners(xy), HashCorners(xy + 113.0), f.z);
                float2 y = lerp(z.xy, z.zw, f.y);
                return lerp(y.x, y.y, f.x);
            }

            void ApplyCorrosion(float3 noiseCoord, float3 boxCoord, inout SurfaceData surface)
            {
                // The second closest box face distinguishes edges from flat panels.
                float3 b = abs(boxCoord);
                float edge = smoothstep(0.72, 0.98, max(min(b.x, b.y), min(max(b.x, b.y), b.z)));
                float coarse = Noise3D(noiseCoord);
                // Fade fine detail to its mean as the cells become smaller than a pixel.
                float3 grainCoord = noiseCoord.yzx * 11.46 + 17.5;
                float3 footprint = fwidth(grainCoord);
                float pixelSize = max(footprint.x, max(footprint.y, footprint.z));
                float grain = lerp(Noise3D(grainCoord), 0.5, smoothstep(0.6, 1.6, pixelSize));
                float variation = lerp(coarse, grain, 0.38);
                float threshold = saturate(1.28 * variation - 0.05 - 0.36 * edge);
                // Soften sub-pixel spots, keeping the endpoints entirely clean or rusted.
                float width = clamp(fwidth(variation) * 0.45, 0.05, 0.16);
                float onset = lerp(width, 1.0 - width, threshold);
                half rust = smoothstep(onset - width, onset + width, saturate(_RustAmount));

                half shade = saturate(1.45 * lerp(grain, coarse, 0.30) - 0.225);
                half3 oxide = _RustColor.rgb * lerp(half3(0.40, 0.25, 0.20), half3(1.95, 1.98, 1.65), shade);
                surface.albedo = lerp(surface.albedo, oxide, rust);
                surface.metallic *= 1.0h - rust;
                surface.smoothness = lerp(surface.smoothness, 0.12h, rust);
            }

            half4 RustFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surface = (SurfaceData)0;
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap));
                half4 metal = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, TRANSFORM_TEX(input.uv, _MetallicGlossMap));
                surface.normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, TRANSFORM_TEX(input.uv, _BumpMap)));
                surface.albedo = albedo.rgb * _BaseColor.rgb;
                surface.metallic = saturate(_Metallic * metal.r);
                surface.smoothness = saturate(_Smoothness * metal.a);
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;
                UNITY_BRANCH if (_RustAmount > 0.0)
                    ApplyCorrosion(input.noiseCoord, input.boxCoord, surface);

                InputData lighting = (InputData)0;
                half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                lighting.tangentToWorld = half3x3(input.tangentWS.xyz, bitangent, input.normalWS);
                lighting.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(surface.normalTS, lighting.tangentToWorld));
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.vertexLighting = input.fogAndLight.yzw;
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.shadowMask = unity_ProbesOcclusion;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                lighting.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogAndLight.x);
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, lighting.fogCoord);
                return color;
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
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
