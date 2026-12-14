Shader "FrontierBastion/RealisticSnowflake"
{
    Properties
    {
        _BaseColor ("Snowflake Color", Color) = (0.96, 0.98, 1.0, 0.72)
        _Softness ("Edge Feathering", Range(0.5, 4.0)) = 2.2
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent+2"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardSnowflake"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float camDist : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.color = IN.color * _BaseColor;
                OUT.camDist = length(_WorldSpaceCameraPos - posInputs.positionWS);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 真实柔羽冰晶径向渐变（中心微亮，边缘丝滑透明融入空气，绝不出现硬圆点或白方块！）
                float2 centered = (IN.uv - 0.5) * 2.0;
                float r2 = dot(centered, centered);
                if (r2 >= 1.0) discard;

                half radial = pow(saturate(1.0h - (half)sqrt(r2)), _Softness);
                // 距离相机过近（< 1.2m）柔和淡出，避免雪片糊脸
                half nearFade = smoothstep(0.8h, 2.6h, (half)IN.camDist);
                half farFade = 1.0h - smoothstep(42.0h, 85.0h, (half)IN.camDist);

                // 雪花吸收主光夕阳/月光色温，残阳时微染金粉、寒夜时微带冷蓝
                Light mainLight = GetMainLight();
                half3 lightTint = lerp(half3(0.82h, 0.88h, 0.96h), saturate(mainLight.color * 0.92h + 0.22h), 0.55h);
                half3 col = IN.color.rgb * lightTint;
                col = MixFog(col, IN.fogCoord);

                half alpha = radial * IN.color.a * nearFade * farFade;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
