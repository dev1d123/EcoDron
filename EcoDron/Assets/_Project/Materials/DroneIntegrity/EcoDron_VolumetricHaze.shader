Shader "EcoDron/URP/VolumetricHaze"
{
    Properties
    {
        _TintColor ("Tint Color", Color) = (0.74, 0.86, 0.88, 1)
        _Density ("Density", Range(0, 1)) = 0.16
        _ScrollSpeed ("Scroll Speed", Float) = 0.32
        _NoiseScale ("Noise Scale", Float) = 0.22
        _SoftFadeDistance ("Soft Fade Distance (0 = Off)", Range(0, 5)) = 1.1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RiverHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HazeVertex
            #pragma fragment HazeFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float _Density;
                float _ScrollSpeed;
                float _NoiseScale;
                float _SoftFadeDistance;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 noiseUV : TEXCOORD0;
                float4 profile : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings HazeVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS);
                output.positionCS = p.positionCS;
                float2 drift = _Time.y * _ScrollSpeed * float2(0.32, 1.0);
                output.noiseUV.xy = (p.positionWS.xz - drift) * _NoiseScale;
                output.noiseUV.zw = (p.positionWS.xz * float2(2.1, 3.8) - drift * 1.7) * _NoiseScale;

                // A ray's chord through the unscaled sphere tapers to zero at the silhouette.
                // Compute this separately from Fresnel so flattening the mesh leaves no hard rim.
                float3 view = GetWorldSpaceNormalizeViewDir(p.positionWS);
                half grazing = 1.0h - saturate(dot(TransformObjectToWorldNormal(input.normalOS), view));
                output.profile.x = input.positionOS.y * 0.5 + 0.5;
                output.profile.y = -p.positionVS.z;
                output.profile.z = dot(input.normalOS, TransformWorldToObjectDir(view));
                output.profile.w = 1.0h - grazing * grazing * grazing;
                return output;
            }

            float Noise2D(float2 p)
            {
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 h = dot(floor(p), float2(1, 57)) + float4(0, 1, 57, 58);
                h = frac(h * 0.1031);
                h *= h + 33.33;
                h = frac(h * (h + h));
                float2 row = lerp(h.xy, h.zw, f.y);
                return lerp(row.x, row.y, f.x);
            }

            half4 HazeFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float height = input.profile.x;
                float eyeDepth = input.profile.y;
                float thickness = smoothstep(0.05, 0.80, input.profile.z);
                float fresnelFade = input.profile.w;
                float vertical = smoothstep(0.32, 0.68, height) * (1.0 - 0.23 * smoothstep(0.7, 1.0, height));
                // Keep the near field, including the drone and claw, clear.
                float fade = smoothstep(8.5, 13.0, eyeDepth);
                // Skip Unity's small fallback textures if this camera has no depth copy.
                UNITY_BRANCH if (_SoftFadeDistance > 0.0 && _CameraDepthTexture_TexelSize.z > 4.0)
                {
                    float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                    float sceneDepth = IsPerspectiveProjection()
                        ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
                    fade *= smoothstep(0.0, _SoftFadeDistance, sceneDepth - eyeDepth);
                }

                float wisps = Noise2D(input.noiseUV.xy);
                float detail = Noise2D(input.noiseUV.zw);
                float mist = smoothstep(0.12, 0.90, lerp(wisps, detail, 0.35));
                half opacity = _Density * _TintColor.a * fresnelFade * thickness * vertical * fade * mist;
                return half4(_TintColor.rgb, saturate(opacity));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
