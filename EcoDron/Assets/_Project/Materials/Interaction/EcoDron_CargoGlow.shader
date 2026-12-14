// Brillo de los objetos recogibles: un borde (fresnel) aditivo que late, sobre una copia algo inflada de la malla.
// Pasada 1 (SRPDefaultUnlit): silueta tenue cuando el objeto queda tapado (detrás de rocas, plantas…).
// Pasada 2 (UniversalForward): borde brillante cuando se ve directamente.
Shader "EcoDron/URP/CargoGlow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.25, 1.6, 1.1, 1)
        _Inflate ("Inflate (m)", Range(0, 0.1)) = 0.018
        _RimPower ("Rim Power", Range(0.5, 6)) = 2.2
        _Fill ("Inner Fill", Range(0, 1)) = 0.12
        _PulseSpeed ("Pulse Speed", Float) = 3.2
        _PulseMin ("Pulse Min", Range(0, 1)) = 0.45
        _Intensity ("Intensity", Range(0, 4)) = 1
        _OccludedAlpha ("Occluded Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GlowColor;
            float _Inflate;
            half _RimPower;
            half _Fill;
            float _PulseSpeed;
            half _PulseMin;
            half _Intensity;
            half _OccludedAlpha;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 n = TransformObjectToWorldNormal(v.normalOS);
            float3 p = TransformObjectToWorld(v.positionOS.xyz) + n * _Inflate;
            o.positionCS = TransformWorldToHClip(p);
            o.normalWS = n;
            o.viewWS = GetWorldSpaceViewDir(p);
            return o;
        }

        half Pulse()
        {
            return lerp(_PulseMin, 1.0h, 0.5h + 0.5h * sin(_Time.y * _PulseSpeed));
        }

        half3 Glow(Varyings i)
        {
            half ndv = saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS))));
            half rim = pow(1.0h - ndv, _RimPower);
            return _GlowColor.rgb * (rim + _Fill) * Pulse() * _Intensity;
        }
        ENDHLSL

        Pass
        {
            Name "Occluded"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest Greater
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i) : SV_Target { return half4(Glow(i) * _OccludedAlpha, 1); }
            ENDHLSL
        }

        Pass
        {
            Name "Visible"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i) : SV_Target { return half4(Glow(i), 1); }
            ENDHLSL
        }
    }
    FallBack Off
}
