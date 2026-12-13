Shader "EcoDron/URP/EnvPBR"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Normal] [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        [NoScaleOffset] _RoughnessMap ("Roughness", 2D) = "white" {}
        [NoScaleOffset] _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        [ToggleUI] _PackedSmoothness ("Use Packed Smoothness", Float) = 0
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.82
        _DrySmoothness ("Dry Smoothness Multiplier", Range(0, 1)) = 0.75
        [ToggleUI] _GroundProjection ("Continuous Ground Projection", Float) = 0

        [Header(Stone)]
        [ToggleUI] _StoneOnFlatProps ("Use Stone on Flattened Props", Float) = 0
        _StoneMap ("Stone Albedo", 2D) = "white" {}
        _StoneColor ("Stone Color", Color) = (0.79, 0.92, 1, 1)
        [Normal] [NoScaleOffset] _StoneNormal ("Stone Normal", 2D) = "bump" {}
        [NoScaleOffset] _StoneGloss ("Stone Metallic (R) Smoothness (A)", 2D) = "black" {}

        [Header(Waterline)]
        _WaterLevelY ("Upstream Water Level", Float) = 1.6
        _WetHeight ("Wet Height (m)", Range(0.01, 3)) = 0.95
        _WetDarken ("Wet Darkening", Range(0, 1)) = 0.50
        _WetSmoothness ("Wet Smoothness", Range(0, 1)) = 0.80
        _Rapids ("Rapids (start Z, end Z, drop)", Vector) = (0, 1, 0, 0)
        _Falls ("Falls (start Z, end Z, drop)", Vector) = (0, 1, 0, 0)
        _MossColor ("Moss Color", Color) = (0.35, 0.50, 0.16, 1)
        _MossAmount ("Moss Amount", Range(0, 1)) = 0.48
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _StoneMap_ST;
            float4 _BaseColor;
            float4 _StoneColor;
            float4 _MossColor;
            float4 _Rapids;
            float4 _Falls;
            float _PackedSmoothness;
            float _NormalStrength;
            float _DrySmoothness;
            float _GroundProjection;
            float _StoneOnFlatProps;
            float _WaterLevelY;
            float _WetHeight;
            float _WetDarken;
            float _WetSmoothness;
            float _MossAmount;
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
            #pragma vertex EnvVertex
            #pragma fragment EnvFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_RoughnessMap);     SAMPLER(sampler_RoughnessMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_StoneMap);         SAMPLER(sampler_StoneMap);
            TEXTURE2D(_StoneNormal);      SAMPLER(sampler_StoneNormal);
            TEXTURE2D(_StoneGloss);       SAMPLER(sampler_StoneGloss);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float3 uvAndStone : TEXCOORD3;
                half4 fogAndLight : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings EnvVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS);
                float3 N = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = p.positionWS;
                output.positionCS = p.positionCS;
                output.normalWS = N;
                output.fogAndLight = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, N));

                // The banks and islands have smooth normals across the submesh boundaries.
                if (_GroundProjection > 0.5)
                {
                    float2 groundUV = p.positionWS.xz * float2(1, -1);
                    output.uvAndStone = float3(TRANSFORM_TEX(groundUV, _BaseMap), 0);
                    float3 tangent = float3(N.y, -N.x, 0);
                    output.tangentWS = half4(abs(N.z) < 0.999 ? normalize(tangent) : float3(1, 0, 0), 1);
                    return output;
                }

                // The flat-shaded logs have no UVs or tangents. Project each face in local metres
                // so the grain stays attached to floating logs and follows the trunk axis.
                float4x4 model = GetObjectToWorldMatrix();
                float3 scale = float3(length(model._m00_m10_m20), length(model._m01_m11_m21), length(model._m02_m12_m22));
                float3 local = input.positionOS * scale;
                float3 weights = abs(input.normalOS) / max(scale, 0.0001);
                float3 tangentOS = float3(1, 0, 0);
                float3 upOS = float3(0, 1, 0);
                if (weights.y > max(weights.x, weights.z))
                    upOS = float3(0, 0, -sign(input.normalOS.y));
                else if (weights.x > weights.z)
                    tangentOS = float3(0, 0, -sign(input.normalOS.x));
                else
                    tangentOS.x = sign(input.normalOS.z);
                float3 T = TransformObjectToWorldDir(tangentOS);
                output.tangentWS = half4(normalize(T - N * dot(T, N)), GetOddNegativeScale());

                // Only the river stones are compressed along local Y in this set of meshes.
                float stone = _StoneOnFlatProps * step(scale.y, 0.92 * min(scale.x, scale.z));
                float4 st = lerp(_BaseMap_ST, _StoneMap_ST, stone);
                float2 uv = float2(dot(local, tangentOS), dot(local, upOS));
                output.uvAndStone = float3(uv * st.xy + st.zw, stone);
                return output;
            }

            half4 EnvFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uvAndStone.xy;
                half3 albedo;
                half4 packed, normalMap;
                half smoothness;
                UNITY_BRANCH if (input.uvAndStone.z > 0.5)
                {
                    albedo = SAMPLE_TEXTURE2D(_StoneMap, sampler_StoneMap, uv).rgb * _StoneColor.rgb;
                    normalMap = SAMPLE_TEXTURE2D(_StoneNormal, sampler_StoneNormal, uv);
                    packed = SAMPLE_TEXTURE2D(_StoneGloss, sampler_StoneGloss, uv);
                    smoothness = packed.a;
                }
                else
                {
                    albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                    normalMap = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv);
                    packed = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
                    half roughness = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, uv).r;
                    smoothness = lerp(1.0h - roughness, packed.a, _PackedSmoothness);
                }

                // Match Level33CochaFlow.GetWaterY through both changes in elevation.
                float z = input.positionWS.z;
                float water = _WaterLevelY - _Rapids.z * smoothstep(_Rapids.x, _Rapids.y, z)
                                           - _Falls.z * smoothstep(_Falls.x, _Falls.y, z);
                half grain = saturate(albedo.g * 2.2h + (1.0h - smoothness) * 0.35h);
                float height = input.positionWS.y - water + (grain - 0.5) * 0.17;
                half wet = 1.0h - smoothstep(0.38 * _WetHeight, _WetHeight, height);
                half3 normal = normalize(input.normalWS);
                half up = saturate(dot(normal, half3(0, 1, 0)));
                half moss = _MossAmount * smoothstep(0.36h, 0.92h, up) * smoothstep(0.24h, 0.76h, grain);
                albedo = lerp(albedo, _MossColor.rgb * (0.52h + grain), moss);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * (1.0h - wet * _WetDarken);
                surface.normalTS = UnpackNormalScale(normalMap, _NormalStrength * (1.0h - 0.32h * wet));
                surface.metallic = packed.r;
                surface.smoothness = lerp(smoothness * _DrySmoothness, _WetSmoothness * (0.92h + grain * 0.08h), wet);
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;

                InputData lighting = (InputData)0;
                half3 bitangent = input.tangentWS.w * cross(normal, input.tangentWS.xyz);
                lighting.tangentToWorld = half3x3(input.tangentWS.xyz, bitangent, normal);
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
                // Cool grazing reflection on the wet film under the dark forest canopy.
                half rim = 1.0h - saturate(dot(lighting.normalWS, lighting.viewDirectionWS));
                color.rgb += half3(0.036h, 0.082h, 0.090h) * wet * _WetSmoothness * Pow4(rim);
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

        // The level's SSAO renderer builds camera depth from the normals prepass.
        // Include these surfaces so river foam can follow the actual logs and rocks.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
