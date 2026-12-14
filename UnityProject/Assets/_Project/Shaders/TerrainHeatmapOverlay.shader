Shader "FrontierBastion/TerrainHeatmapOverlay"
{
    Properties
    {
        _Opacity ("Overlay Opacity", Range(0, 1)) = 0.68
        _PulseSpeed ("Pulse Speed", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent+10"
            "RenderPipeline"="UniversalPipeline"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -2, -2

        Pass
        {
            Name "HeatmapOverlay"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            TEXTURE2D(_FrontierHeatmapTex);
            SAMPLER(sampler_FrontierHeatmapTex);
            float4 _FrontierGridBounds;

            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
                float _PulseSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float invExtent = max(0.0001, _FrontierGridBounds.w);
                float2 gridUV = (IN.positionWS.xz - _FrontierGridBounds.xy) * invExtent;

                if (gridUV.x < 0.0 || gridUV.x > 1.0 || gridUV.y < 0.0 || gridUV.y > 1.0)
                {
                    discard;
                }

                half4 heat = SAMPLE_TEXTURE2D(_FrontierHeatmapTex, sampler_FrontierHeatmapTex, gridUV);
                float2 cellFrac = frac(gridUV * 64.0);
                half gridLine = step(0.95, max(cellFrac.x, cellFrac.y)) * 0.14h;
                half pulse = (half)(0.90 + 0.10 * sin(_Time.y * _PulseSpeed));

                half3 col = heat.rgb * pulse + gridLine;
                return half4(col, saturate(heat.a * (half)_Opacity));
            }
            ENDHLSL
        }
    }
}
