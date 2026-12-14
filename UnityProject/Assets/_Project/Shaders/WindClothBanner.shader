Shader "FrontierBastion/WindClothBanner"
{
    Properties
    {
        _BaseMap ("Banner Texture", 2D) = "white" {}
        _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _WindSpeed ("Wind Speed", Float) = 4.2
        _WindStrength ("Wave Amplitude", Float) = 0.22
        _WindFreq ("Wave Frequency", Float) = 6.5
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "Queue"="Geometry"
            "RenderPipeline"="UniversalPipeline"
        }
        Cull Off

        Pass
        {
            Name "ForwardBanner"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _WindSpeed;
                float _WindStrength;
                float _WindFreq;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                float3 worldRoot = TransformObjectToWorld(float3(0, 0, 0));
                float phaseOffset = (worldRoot.x + worldRoot.z) * 0.37;

                // uv.x == 0 固定在旗杆上，越往旗尾 (uv.x -> 1) 迎风猎猎招展越剧烈
                float pinMask = saturate(IN.uv.x);
                float pinCurve = pinMask * pinMask;
                float t = _Time.y * _WindSpeed + phaseOffset;

                float wavePrimary = sin(IN.uv.x * _WindFreq - t) * _WindStrength * pinCurve;
                float waveRipple = cos(IN.uv.y * 5.2 + IN.uv.x * 9.0 - t * 1.45) * (_WindStrength * 0.35) * pinCurve;
                float droop = -pinCurve * 0.08 + sin(t * 0.7) * 0.04 * pinCurve;

                posOS.x += wavePrimary + waveRipple;
                posOS.y += droop;

                // 同步微调法线，让布料波纹呈现丝绸明暗褶皱
                float slope = cos(IN.uv.x * _WindFreq - t) * _WindStrength * _WindFreq * pinCurve;
                float3 animNormal = normalize(IN.normalOS + float3(0.0, 0.0, -slope * 0.65));

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(animNormal);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                float3 N = normalize(IN.normalWS) * (facing > 0 ? 1.0 : -1.0);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half ndotl = dot(N, mainLight.direction) * 0.5h + 0.5h;
                // 丝绸战旗迎光微透光（Subsurface Backlight）
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half trans = pow(saturate(dot(-mainLight.direction, V)), 3.0h) * 0.38h;

                half3 ambient = SampleSH(N) * 0.55h;
                half3 lit = mainLight.color * (ndotl * lerp(0.45h, 1.0h, mainLight.shadowAttenuation) + trans);
                half3 col = texCol.rgb * (lit + ambient);

                col = MixFog(col, IN.fogCoord);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
