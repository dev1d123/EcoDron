// Campo de fuerza de los límites del nivel: invisible de lejos; cuando el dron se acerca aparece sobre la pared una
// malla de hexágonos brillante alrededor del punto más cercano, con ondas que se alejan del dron.
// La posición del dron llega en la variable global _EcoDronDronePos (xyz; w = 1 activo), que pone BoundaryWallFx.
Shader "EcoDron/URP/BoundaryField"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.30, 0.85, 1.80, 1)
        [HDR] _CoreColor ("Color muy cerca", Color) = (1.4, 1.9, 2.4, 1)
        _RevealRadius ("Radio de aparición (m)", Float) = 5.5
        _HexSize ("Tamaño del hexágono (m)", Float) = 0.9
        _LineWidth ("Grosor de línea", Range(0.005, 0.2)) = 0.05
        _FillAlpha ("Relleno", Range(0, 0.5)) = 0.07
        _RippleSpeed ("Velocidad de ondas", Float) = 5
        _RippleDensity ("Ondas por metro", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BoundaryField"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _RevealRadius;
                float _HexSize;
                half _LineWidth;
                half _FillAlpha;
                float _RippleSpeed;
                float _RippleDensity;
            CBUFFER_END

            float4 _EcoDronDronePos;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            // Distancia al borde de la celda hexagonal (0 en la línea) e id de la celda.
            float HexEdge(float2 p, out float2 id)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 c = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - c.xy * s, p - (c.zw + 0.5) * s);
                bool first = dot(h.xy, h.xy) < dot(h.zw, h.zw);
                float2 cell = first ? h.xy : h.zw;
                id = first ? c.xy : c.zw + 0.5;
                float2 a = abs(cell);
                return 0.5 - max(dot(a, s * 0.5), a.x);
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_EcoDronDronePos.w < 0.5) return 0;
                float3 p = i.positionWS;
                float d = distance(p, _EcoDronDronePos.xyz);
                float reveal = saturate(1.0 - d / _RevealRadius);
                if (reveal <= 0.0) return 0;
                reveal = reveal * reveal * (3.0 - 2.0 * reveal);

                // Coordenadas sobre la cara de la pared según su orientación.
                float3 n = abs(normalize(i.normalWS));
                float2 uv = n.x > 0.5 ? p.zy : (n.y > 0.5 ? p.xz : p.xy);
                float2 id;
                float edge = HexEdge(uv / _HexSize, id);
                float hexLine = 1.0 - smoothstep(0.0, _LineWidth, edge);

                // Celdas que titilan y ondas que salen del punto más cercano al dron.
                float flicker = 0.65 + 0.35 * sin(_Time.y * 3.0 + Hash(id) * 6.2831);
                float ripple = 0.5 + 0.5 * sin(d * _RippleDensity * 6.2831 - _Time.y * _RippleSpeed);
                float close = saturate(1.0 - d / (_RevealRadius * 0.35));

                float alpha = reveal * (hexLine * (0.55 + 0.45 * flicker) + _FillAlpha + ripple * 0.10 * reveal);
                alpha += close * close * 0.25 * hexLine;
                half3 col = lerp(_Color.rgb, _CoreColor.rgb, close);
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
