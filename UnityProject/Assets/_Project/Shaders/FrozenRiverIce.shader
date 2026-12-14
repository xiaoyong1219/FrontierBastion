Shader "FrontierBastion/FrozenRiverIce"
{
    Properties
    {
        _WaterDeepColor ("Deep River Color", Color) = (0.03, 0.11, 0.18, 0.96)
        _WaterShallowColor ("Shallow River Color", Color) = (0.14, 0.32, 0.42, 0.82)
        _FoamColor ("Shoreline Foam Color", Color) = (0.90, 0.94, 0.98, 1.0)
        _IceColor ("Frozen Ice Color", Color) = (0.76, 0.88, 0.96, 0.96)
        _CrackColor ("Ice Crack Color", Color) = (0.16, 0.36, 0.56, 1.0)
        _FreezeAmount ("Freeze Amount (0=Water, 1=Ice)", Range(0, 1)) = 0.0
        _ShatterAmount ("Shatter Amount", Range(0, 1)) = 0.0
        _CrackScale ("Crack Scale", Float) = 18.0
        _DepthFade ("Water Depth Optical Fade (m)", Float) = 2.8
        _ReflectionStrength ("HDRI Sky Reflection", Range(0, 1.5)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent"
            "RenderPipeline"="UniversalPipeline"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "ForwardRealisticRiver"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterDeepColor;
                half4 _WaterShallowColor;
                half4 _FoamColor;
                half4 _IceColor;
                half4 _CrackColor;
                float _FreezeAmount;
                float _ShatterAmount;
                float _CrackScale;
                float _DepthFade;
                half _ReflectionStrength;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            float fbmWater(float2 p)
            {
                float v = 0.0;
                v += 0.50 * noise2D(p);
                v += 0.28 * noise2D(p * 2.13 + float2(3.7, 1.9));
                v += 0.14 * noise2D(p * 4.41 - float2(2.1, 5.4));
                return v;
            }

            float voronoiEdge(float2 uv)
            {
                float2 g = floor(uv);
                float2 f = frac(uv);
                float minDist = 8.0;
                float secondDist = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 lattice = float2(x, y);
                        float h = hash21(g + lattice);
                        float2 offset = 0.5 + 0.42 * sin(float2(h * 6.2831, h * 12.13));
                        float d = length(lattice + offset - f);
                        if (d < minDist) { secondDist = minDist; minDist = d; }
                        else if (d < secondDist) { secondDist = d; }
                    }
                }
                return secondDist - minDist;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight();

                // 1. 真实 URP 相机深度光学吸收（浅滩透出河底鹅卵石与岩石，深处呈冷冽冰川深蓝！）
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float surfaceEyeDepth = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);
                half depthFactor = saturate((half)(waterDepth / max(0.25, _DepthFade)));

                // 2. 多频流动水波微法线（模拟高山寒河湍流）
                float2 uvA = IN.positionWS.xz * 0.32 + float2(_Time.y * 0.55, _Time.y * 0.12);
                float2 uvB = IN.positionWS.xz * 0.68 - float2(_Time.y * 0.42, -_Time.y * 0.26);
                float h0 = fbmWater(uvA) + fbmWater(uvB) * 0.55;
                float hx = fbmWater(uvA + float2(0.08, 0)) + fbmWater(uvB + float2(0.08, 0)) * 0.55;
                float hz = fbmWater(uvA + float2(0, 0.08)) + fbmWater(uvB + float2(0, 0.08)) * 0.55;
                float3 waterN = normalize(float3((h0 - hx) * 2.2, 1.0, (h0 - hz) * 2.2));

                // 3. 折射背景采样（岸边浅水处透出扭曲的河底石滩与巨石！）
                float2 refractUV = saturate(screenUV + waterN.xz * (0.014 * (1.0 - _FreezeAmount)));
                half3 sceneUnderWater = SampleSceneColor(refractUV);

                // 4. 真实 4K 实拍 HDRI 天空盒镜面反射（真实夕阳火烧云倒映在潺潺河面！）
                float3 reflDir = reflect(-V, waterN);
                half3 envRefl = GlossyEnvironmentReflection(reflDir, 0.06h, 1.0h) * _ReflectionStrength;

                half fresnel = pow(1.0h - saturate(dot(waterN, V)), 3.5h);
                float3 halfVec = normalize(mainLight.direction + V);
                half sunSparkle = pow(saturate(dot(waterN, halfVec)), 128.0h) * 2.2h;

                // 5. 遇岸与遇石自然蜿蜒白沫（叠加世界坐标噪波，让河水岸线有机贴合雪岸与扫描巨石，绝无生硬直线！）
                float foamNoise = noise2D(IN.positionWS.xz * 0.95 + float2(_Time.y * 0.65, _Time.y * 0.22));
                float organicDepth = waterDepth + (foamNoise - 0.5) * 0.42;
                half contactFoam = (1.0h - smoothstep(0.06h, 0.65h, (half)organicDepth)) * 0.82h;
                half edgeSoftAlpha = smoothstep(0.02h, 0.34h, (half)organicDepth);

                half3 absorbedWater = lerp(sceneUnderWater * _WaterShallowColor.rgb * 1.35h, _WaterDeepColor.rgb, depthFactor);
                half3 liquidCol = lerp(absorbedWater, envRefl, saturate(fresnel * 0.85h + 0.18h));
                liquidCol += mainLight.color * sunSparkle;
                liquidCol = lerp(liquidCol, _FoamColor.rgb * saturate(mainLight.color * 0.65h + 0.45h), contactFoam);

                // 6. 严冬封河冰面（冰裂纹理 + 寒霜镜面反光 + 破冰暗水）
                float edge = voronoiEdge(IN.positionWS.xz * (_CrackScale * 0.01));
                half crackLine = 1.0h - smoothstep(0.018h, (half)(0.075 + _ShatterAmount * 0.16), (half)edge);
                half iceNoise = (half)fbmWater(IN.positionWS.xz * 0.42);
                half3 iceCol = lerp(_IceColor.rgb * (0.86h + iceNoise * 0.18h), _CrackColor.rgb, crackLine * 0.88h);
                iceCol = lerp(iceCol, envRefl, fresnel * 0.38h) + mainLight.color * sunSparkle * 0.28h;
                iceCol = lerp(iceCol, _FoamColor.rgb, contactFoam * 0.45h);

                half3 col = lerp(liquidCol, iceCol, (half)_FreezeAmount);
                col = lerp(col, half3(0.03h, 0.08h, 0.14h), (half)(_ShatterAmount * 0.82));

                col = MixFog(col, IN.fogCoord);
                half finalAlpha = lerp(saturate(edgeSoftAlpha + contactFoam * 0.65h), 0.97h, (half)_FreezeAmount);
                return half4(col, finalAlpha);
            }
            ENDHLSL
        }
    }
}
