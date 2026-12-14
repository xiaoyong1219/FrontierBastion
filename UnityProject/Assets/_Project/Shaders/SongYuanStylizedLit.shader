Shader "FrontierBastion/SongYuanStylizedLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.85, 0.88, 0.90, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1.0
        _ShadowTint ("Mineral Shadow Tint", Color) = (0.20, 0.28, 0.40, 1)
        _SnowColor ("Snow Dust Color", Color) = (0.80, 0.86, 0.93, 1)
        _SnowAmount ("Top Snow Coverage", Range(0, 1)) = 0.28
        _RimColor ("Cold Rim Light", Color) = (0.48, 0.68, 0.92, 1)
        _RimPower ("Rim Power", Range(1, 8)) = 4.2
        _Smoothness ("Specular Smoothness", Range(0.05, 0.95)) = 0.28
        _WorldUvScale ("World UV Tile Scale (0=MeshUV)", Float) = 0.18
        _WindSway ("Foliage Wind Sway Strength", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "Queue"="Geometry"
            "RenderPipeline"="UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogCoord : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half4 _ShadowTint;
                half4 _SnowColor;
                half _SnowAmount;
                half4 _RimColor;
                half _RimPower;
                half _Smoothness;
                float _WorldUvScale;
                half _WindSway;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                if (_WindSway > 0.001h)
                {
                    float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
                    float phase = _Time.y * 1.85 + worldOrigin.x * 0.23 + worldOrigin.z * 0.31;
                    float heightFactor = saturate(posOS.y * 0.14);
                    float sway = sin(phase + posOS.y * 0.6) * _WindSway * 0.28 * heightFactor * heightFactor;
                    float flutter = cos(phase * 2.3 + posOS.x * 2.1 + posOS.z * 1.9) * _WindSway * 0.07 * heightFactor;
                    posOS.x += sway + flutter;
                    posOS.z += sway * 0.45 - flutter * 0.5;
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 N = normalize(IN.normalWS);
                float3 absN = abs(N);
                float2 sampleUV = IN.uv;
                if (_WorldUvScale > 0.0001)
                {
                    // 世界坐标三向盒式投影 UV：144m 长城墙与 3m 垛口全部 1:1 真实石砖比例，彻底告别拉伸条纹！
                    if (absN.y >= absN.x && absN.y >= absN.z)
                        sampleUV = IN.positionWS.xz * _WorldUvScale;
                    else if (absN.x >= absN.z)
                        sampleUV = IN.positionWS.zy * _WorldUvScale;
                    else
                        sampleUV = IN.positionWS.xy * _WorldUvScale;
                }

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUV) * _BaseColor;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sampleUV), _BumpScale);

                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                float3x3 tbn = float3x3(T, B, N);
                float3 worldNormal = normalize(mul(normalTS, tbn));

                // 宋元岩彩顶面积雪：朝上法线自动轻覆清透积雪，同时保留砖石凹凸法线
                half snowMask = smoothstep(1.0h - _SnowAmount, 1.0h - _SnowAmount * 0.25h, (half)worldNormal.y);
                half3 albedo = lerp(texCol.rgb, _SnowColor.rgb, snowMask * 0.56h);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half ndotl = saturate(dot(worldNormal, mainLight.direction));
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // SSAO 屏幕空间接触阴影
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);

                half litFactor = smoothstep(0.08h, 0.72h, ndotl * lerp(0.28h, 1.0h, shadowAtten));
                half3 ambient = SampleSH(worldNormal) * aoFactor.indirectAmbientOcclusion;
                half3 directColor = lerp(_ShadowTint.rgb * 0.65h, mainLight.color, litFactor) * aoFactor.directAmbientOcclusion;

                // 柔和 Blinn-Phong 冰雪高光
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                half spec = pow(saturate(dot(worldNormal, halfVec)), lerp(8.0h, 64.0h, _Smoothness)) * _Smoothness * 0.28h * shadowAtten;

                half3 color = albedo * (directColor + ambient * 0.55h) + mainLight.color * spec;

                // 叠加场景暖光烽火与火盆点光源
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < pixelLightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, IN.positionWS);
                    half addNdotL = saturate(dot(worldNormal, addLight.direction));
                    color += albedo * addLight.color * (addNdotL * addLight.distanceAttenuation * addLight.shadowAttenuation);
                }
                #endif

                // 冰雪边缘冷色轮廓光
                half rim = pow(1.0h - saturate(dot(viewDirWS, worldNormal)), _RimPower);
                color += _RimColor.rgb * rim * 0.16h * aoFactor.indirectAmbientOcclusion;

                color = MixFog(color, IN.fogCoord);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
