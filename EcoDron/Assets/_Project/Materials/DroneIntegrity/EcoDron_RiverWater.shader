Shader "EcoDron/URP/RiverWater"
{
    Properties
    {
        // Level33CochaFlow scrolls mainTextureOffset on its own copy of the material.
        [MainTexture] _BaseMap ("Current Tint (optional)", 2D) = "white" {}
        _FlowSpeed ("Flow Speed", Float) = 1.25
        _WaveScale ("Wave Scale", Float) = 0.82
        _NormalStrength ("Normal Strength", Range(0, 1)) = 0.19
        _ShallowColor ("Shallow Water", Color) = (0.36, 0.55, 0.31, 1)
        _DeepColor ("Deep Water", Color) = (0.025, 0.17, 0.19, 1)
        _DepthRange ("Depth Range (m)", Float) = 1.55
        _FoamDistance ("Foam Distance (m)", Range(0, 1.5)) = 0.54
        _FoamColor ("Foam Color", Color) = (0.82, 0.94, 0.82, 0.91)
        _FoamNoiseScale ("Foam Noise Scale", Float) = 2.7
        _FresnelPower ("Fresnel Power", Range(0.5, 10)) = 3.2
        _Smoothness ("Smoothness", Range(0, 1)) = 0.83
        _SkyColor ("Night Sky Reflection", Color) = (0.48, 0.74, 0.85, 1)
        _ShoreReflection ("Shore Reflection", Range(0, 1)) = 0.8
        _Refraction ("Refraction", Range(0, 0.05)) = 0.018
    }

    SubShader
    {
        // Draw after URP copies opaque color and depth, before the river mist.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _SkyColor;
                float _FlowSpeed;
                float _WaveScale;
                float _NormalStrength;
                float _DepthRange;
                float _FoamDistance;
                float _FoamNoiseScale;
                float _FresnelPower;
                float _Smoothness;
                float _ShoreReflection;
                float _Refraction;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 riverUV : TEXCOORD2;
                float2 depthAndFog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // U spans both banks even in the bend. The current travels towards +Z.
                output.riverUV.xy = float2(input.uv.x, p.positionWS.z);
                output.riverUV.zw = TRANSFORM_TEX(input.uv, _BaseMap);
                output.depthAndFog = float2(-p.positionVS.z, ComputeFogFactor(p.positionCS.z));
                return output;
            }

            float2 Gradient(float2 cell)
            {
                float3 h = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.xx + h.yz) * h.zy) * 2.0 - 1.0;
            }

            // Simplex noise and its analytic slope in one evaluation per wave layer.
            float3 Wave(float2 p)
            {
                float2 cell = floor(p + (p.x + p.y) * 0.3660254);
                float2 a = p - cell + (cell.x + cell.y) * 0.2113249;
                float2 corner = a.x > a.y ? float2(1, 0) : float2(0, 1);
                float2 b = a - corner + 0.2113249;
                float2 c = a - 0.5773503;
                float2 g0 = Gradient(cell);
                float2 g1 = Gradient(cell + corner);
                float2 g2 = Gradient(cell + 1.0);
                float3 h = float3(dot(g0, a), dot(g1, b), dot(g2, c));
                float3 w = max(0.5 - float3(dot(a, a), dot(b, b), dot(c, c)), 0.0);
                float3 w3 = w * w * w;
                float3 w4 = w3 * w;
                float3 dh = -8.0 * w3 * h;
                float2 slope = a * dh.x + b * dh.y + c * dh.z + g0 * w4.x + g1 * w4.y + g2 * w4.z;
                return 70.0 * float3(dot(w4, h), slope);
            }

            float EyeDepthAt(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                return IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
            }

            // Probe the reflected ray at four increasing distances. Reproject the first
            // crossing and reject foreground objects or a mismatch at the corrected UV.
            half4 ReflectShore(float2 uv, float eyeDepth, float3 ray)
            {
                float3 dir = TransformWorldToViewDir(ray, false);
                if (dir.z > -0.05) return 0;
                float4 clip = mul(GetViewToHClipMatrix(), float4(dir, 0.0));
                float3 stepUV = float3(0.5 * (clip.xy * float2(1.0, _ProjectionParams.x) + clip.w), clip.w);
                float3 start = float3(uv, 1.0) * (IsPerspectiveProjection() ? eyeDepth : 1.0);
                float travel = 0.90;
                UNITY_LOOP for (int i = 0; i < 4; i++)
                {
                    float3 p = start + stepUV * travel;
                    float2 sampleUV = p.xy / p.z;
                    if (any(sampleUV != saturate(sampleUV))) break;
                    float sceneZ = EyeDepthAt(sampleUV);
                    if (sceneZ <= eyeDepth - dir.z * travel)
                    {
                        if (sceneZ < eyeDepth) break;
                        float3 hit = start + stepUV * ((sceneZ - eyeDepth) / -dir.z);
                        float2 hitUV = hit.xy / hit.z;
                        float error = abs(EyeDepthAt(hitUV) - sceneZ);
                        half weight = 1.0 - smoothstep(0.15, 0.55 + travel * 0.11, error);
                        weight *= smoothstep(0.0, 0.35, sceneZ - eyeDepth);
                        // Explicit LOD avoids undefined derivatives at divergent ray hits.
                        hitUV = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(hitUV),
                                                          _CameraOpaqueTexture_TexelSize.xy);
                        half3 reflected = SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, hitUV, 0).rgb;
                        return half4(reflected, weight);
                    }
                    travel *= 2.7;
                }
                return 0;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float eyeDepth = input.depthAndFog.x;
                float3 pos = input.positionWS;
                half3 view = GetWorldSpaceNormalizeViewDir(pos);
                float t = _Time.y * _FlowSpeed;
                // Follow the bend without stretching the wave crests across the wider basin.
                float across = lerp((input.riverUV.x - 0.5) * 24.0, pos.x, 0.55);
                float2 river = float2(across, input.riverUV.y);
                float2 current = river - float2(0.0, t);
                float2 swellUV = current * _WaveScale;
                float2 rippleUV = (river - float2(0.0, t * 0.73)) * _WaveScale;
                float3 swell = Wave(mul(float2x2(0.55, 0.13, -0.1, 0.92), swellUV));
                float3 ripple = Wave(mul(float2x2(1.43, -0.46, 0.57, 2.35), rippleUV) + swell.x * 0.23);
                // Attenuate details smaller than the pixel footprint, particularly on the drop.
                float pixelWidth = max(length(ddx(river)), length(ddy(river)));
                float footprint = pixelWidth * abs(_WaveScale);
                float fineFade = 1.0 - smoothstep(0.025, 0.15, footprint);
                float swellFade = 1.0 - smoothstep(0.12, 0.52, footprint);
                float2 slope = swell.yz * float2(0.27, 0.45) * swellFade + ripple.yz * float2(0.16, 0.24) * fineFade;
                float3 waveNormal = float3(slope.x, 0.0, slope.y) * _NormalStrength;
                half3 N = normalize(input.normalWS + waveNormal);

                // The bed is almost flat. Convert eye depth to metres of water, not distance along the view ray.
                float range = max(_DepthRange, 0.01);
                float bank = saturate(2.0 * min(input.riverUV.x, 1.0 - input.riverUV.x));
                float channel = smoothstep(0.0, 0.52, bank);
                // Approximate the channel and narrow foam line from the mesh when a camera
                // doesn't provide depth. URP binds tiny default textures for missing copies.
                float depth = 1.65 * channel;
                float contact = max(0.0, bank - 0.025) * 6.75;
                bool hasDepth = all(_CameraDepthTexture_TexelSize.zw > 4.0);
                bool hasColor = all(_CameraOpaqueTexture_TexelSize.zw > 4.0);
                UNITY_BRANCH if (hasDepth)
                {
                    float vertical = IsPerspectiveProjection()
                        ? abs(GetCameraPositionWS().y - pos.y) / max(eyeDepth, 0.001) : abs(UNITY_MATRIX_V[2].y);
                    // Vary the waterline by a few centimetres so submerged triangles do
                    // not leave a rigid outline. Ignore foreground objects in the offset.
                    float2 driftUV = float2(ripple.x, swell.x + 0.35 * ripple.y) * (0.07 / max(eyeDepth, 1.0));
                    float sceneDepth = EyeDepthAt(saturate(screenUV + driftUV));
                    if (sceneDepth < eyeDepth - 0.20)
                        sceneDepth = EyeDepthAt(screenUV);
                    float gap = max(0.0, sceneDepth - eyeDepth);
                    depth = gap * max(0.10, vertical);
                    contact = max(depth, gap * 0.72);
                    // Keep a deeper central channel even along the level's flat bed segments.
                    depth *= lerp(0.75, 1.14, channel);
                }

                float variation = 0.16 * swell.x + 0.06 * ripple.x;
                float deep = smoothstep(0.0, range, depth * (1.0 + variation));
                half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep);
                body *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.riverUV.zw).rgb;

                // Reject refracted samples in front of the surface, e.g. the drone and shoreline.
                UNITY_BRANCH if (hasColor)
                {
                    float2 distortion = TransformWorldToViewDir(waveNormal, false).xy;
                    float2 refractedUV = saturate(screenUV + distortion * (_Refraction * saturate(depth)));
                    if (hasDepth && EyeDepthAt(refractedUV) < eyeDepth)
                        refractedUV = screenUV;
                    half3 bed = SampleSceneColor(refractedUV);
                    body = lerp(body, bed * half3(0.62, 0.87, 0.74), 0.32h * (1.0h - deep));
                }

                Light key = GetMainLight(TransformWorldToShadowCoord(pos), pos, unity_ProbesOcclusion);
                half shade = lerp(0.53h, 1.0h, key.shadowAttenuation);
                body *= shade * (0.64h + 0.57h * saturate(dot(N, key.direction)));
                half3 reflected = reflect(-view, N);
                half fresnel = pow(1.0h - saturate(dot(view, N)), _FresnelPower);
                half roughness = 1.0h - _Smoothness + 0.19h * (1.0h - fineFade);
                half3 sky = GlossyEnvironmentReflection(reflected, pos, saturate(roughness), 1.0h, screenUV);
                // Compress bright areas of the HDR sky so the channel stays visible at grazing angles.
                sky *= 0.52h / (1.0h + 2.8h * Luminance(sky));
                // A cool horizon and a narrower pool of moonlight keep the waves legible at night.
                half horizon = 1.0h - saturate(abs(reflected.y));
                sky += _SkyColor.rgb * (0.11h + 0.41h * horizon * horizon);
                half gloss = exp2(3.0h + 7.0h * _Smoothness);
                half spec = pow(saturate(dot(reflected, key.direction)), gloss);
                half moon = pow(saturate(dot(reflected, normalize(half3(-0.28h, 0.53h, 0.80h)))), gloss * 0.32h);
                half shore = 0;
                UNITY_BRANCH if (hasDepth && hasColor && _ShoreReflection > 0)
                {
                    float3 ray = reflect(-view, normalize(input.normalWS + 0.36 * waveNormal));
                    half4 hit = ReflectShore(screenUV, eyeDepth, ray);
                    shore = hit.a * _ShoreReflection;
                    sky = lerp(sky, hit.rgb, shore);
                }
                half3 color = lerp(body, sky, (0.07h + 0.82h * fresnel) * _Smoothness);
                color += shade * _Smoothness * (spec * key.color + moon * _SkyColor.rgb * (1.0h - shore));

                // On a steep section, break up the sheet of water with whitewater moving downstream.
                float rapids = smoothstep(0.02, 0.12, 1.0 - input.normalWS.y);
                UNITY_BRANCH if (_FoamDistance > 0.0 && (contact < _FoamDistance || rapids > 0.0))
                {
                    float edge = saturate(1.0 - contact / max(0.001, _FoamDistance));
                    float2 foamUV = current * _FoamNoiseScale + ripple.x * 0.26;
                    float coverage = pixelWidth * abs(_FoamNoiseScale);
                    float detail = 1.0 - smoothstep(0.05, 0.22, coverage);
                    float bubbles = Wave(foamUV).x;
                    float flecks = 0;
                    UNITY_BRANCH if (detail > 0.0)
                        flecks = Wave(foamUV * 3.47 + swell.y * 0.23).x * detail;
                    float lace = (bubbles * 0.78 + flecks * 0.48 + ripple.x * 0.26) *
                                 (1.0 - smoothstep(0.22, 0.72, coverage));
                    float foam = smoothstep(0.09, 0.66, edge * 0.55 + lace) * edge;
                    UNITY_BRANCH if (rapids > 0.0)
                    {
                        float streak = Wave(foamUV * float2(1.0, 0.21)).x;
                        float whitewater = smoothstep(0.02, 0.82, streak + 0.42 * lace + 0.15);
                        foam = max(foam, rapids * lerp(whitewater, 0.21, smoothstep(0.25, 1.0, coverage)));
                    }
                    color = lerp(color, _FoamColor.rgb * shade, foam * _FoamColor.a);
                }
                half fog = InitializeInputDataFog(float4(pos, 1.0), input.depthAndFog.y);
                return half4(MixFog(color, fog), hasColor ? 1.0h : 0.96h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
