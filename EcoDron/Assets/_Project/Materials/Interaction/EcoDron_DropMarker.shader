// Marcador de caída: anillo en el suelo y línea punteada desde el objeto. Se dibuja siempre encima (ZTest Always)
// para leerse aunque el suelo sea irregular o haya pasto. El color/alpha viene del vértice y de _Color.
Shader "EcoDron/URP/DropMarker"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _Dash ("Dash (repeticiones por metro, 0 = sólido)", Float) = 0
        _PulseSpeed ("Pulse Speed", Float) = 4
        _PulseMin ("Pulse Min", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DropMarker"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Dash;
                float _PulseSpeed;
                half _PulseMin;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = _Color * i.color;
                if (_Dash > 0)
                {
                    // LineRenderer en modo Tile: uv.x avanza en metros; trazos que bajan hacia el suelo.
                    half d = frac(i.uv.x * _Dash - _Time.y * 1.5);
                    c.a *= step(0.45h, d);
                }
                c.a *= lerp(_PulseMin, 1.0h, 0.5h + 0.5h * sin(_Time.y * _PulseSpeed));
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
