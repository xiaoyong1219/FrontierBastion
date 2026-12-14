Shader "FrontierBastion/StylizedBeaconFire"
{
    Properties
    {
        _CoreColor ("Core HDR Flame Color", Color) = (4.8, 2.6, 0.75, 1)
        _MidColor ("Mid Flame Orange", Color) = (3.2, 0.92, 0.16, 1)
        _TipColor ("Tip Crimson Ember", Color) = (1.6, 0.18, 0.04, 1)
        _FlameSpeed ("Flame Rise Speed", Float) = 3.2
        _Turbulence ("Turbulence Strength", Float) = 0.24
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent+5"
            "RenderPipeline"="UniversalPipeline"
        }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VolumetricFlame"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogCoord : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _TipColor;
                float _FlameSpeed;
                float _Turbulence;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float h = saturate(IN.uv.y);
                float t = _Time.y * _FlameSpeed;

                // 火焰随风剧烈摇曳上升并收尖
                pos.x += sin(t * 2.2 + h * 5.0) * _Turbulence * h * h;
                pos.z += cos(t * 1.9 + h * 4.5) * _Turbulence * h * h;

                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float t = _Time.y * _FlameSpeed;

                float n1 = noise2D(float2(uv.x * 4.5, uv.y * 3.8 - t));
                float n2 = noise2D(float2(uv.x * 9.0 + 3.1, uv.y * 7.5 - t * 1.65));
                float fireNoise = n1 * 0.65 + n2 * 0.35;

                // 锥形火舌遮罩：底部宽厚、顶部撕裂成跳动火苗
                float radialDist = abs(uv.x - 0.5) * 2.0;
                float taper = lerp(0.95, 0.12, pow(uv.y, 0.85));
                float shape = 1.0 - smoothstep(taper * 0.35, taper, radialDist + (fireNoise - 0.5) * 0.42);
                float bottomFade = smoothstep(0.0, 0.14, uv.y);
                float topFade = 1.0 - smoothstep(0.55, 1.0, uv.y + (0.5 - fireNoise) * 0.35);

                float alpha = saturate(shape * bottomFade * topFade * 1.35);
                if (alpha < 0.02) discard;

                // 内焰白金 -> 中焰橙红 -> 外焰深红
                float coreMask = saturate((1.0 - uv.y * 1.35) * (1.0 - radialDist * 1.25) + fireNoise * 0.25);
                half3 col = lerp(_TipColor.rgb, _MidColor.rgb, (half)saturate(fireNoise * 1.4));
                col = lerp(col, _CoreColor.rgb, (half)smoothstep(0.35, 0.85, coreMask));

                col = MixFog(col, IN.fogCoord);
                return half4(col, (half)alpha);
            }
            ENDHLSL
        }
    }
}
