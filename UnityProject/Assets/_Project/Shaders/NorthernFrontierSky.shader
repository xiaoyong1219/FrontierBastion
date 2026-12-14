Shader "FrontierBastion/NorthernFrontierSky"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (-0.58, 0.24, -0.78, 0)
        _ZenithColor ("Zenith Color", Color) = (0.10, 0.20, 0.38, 1)
        _HorizonColor ("Horizon Color", Color) = (0.86, 0.48, 0.28, 1)
        _GroundColor ("Ground Haze Color", Color) = (0.24, 0.28, 0.36, 1)
        _SunColor ("Sun Disc Color", Color) = (2.8, 1.45, 0.65, 1)
        _SunGlowColor ("Sunset Halo Color", Color) = (1.15, 0.45, 0.18, 1)
        _CloudLightColor ("Cloud Lit Color", Color) = (1.10, 0.72, 0.46, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.20, 0.24, 0.36, 1)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.56
        _CloudSpeed ("Cloud Wind Speed", Float) = 0.014
        _StarIntensity ("Night Star Intensity", Range(0, 1)) = 0.08
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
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
                float3 viewDir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _SunDir;
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunGlowColor;
                half4 _CloudLightColor;
                half4 _CloudShadowColor;
                half _CloudCoverage;
                float _CloudSpeed;
                half _StarIntensity;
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
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbmClouds(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 5; i++)
                {
                    v += amp * noise2D(p);
                    p = mul(rot, p) * 2.08 + float2(11.3, 7.1);
                    amp *= 0.50;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDir);
                float3 sunDir = normalize(_SunDir.xyz);
                float up = dir.y;

                // 1. 瑞利天空渐变（天顶 -> 夕阳地平线 -> 远山雪雾）
                float horizonPow = pow(1.0 - saturate(up), 2.8);
                half3 skyCol = lerp(_ZenithColor.rgb, _HorizonColor.rgb, (half)horizonPow);

                // 地平线以下融合雪谷雾色
                if (up < 0.0)
                {
                    skyCol = lerp(_HorizonColor.rgb, _GroundColor.rgb, (half)saturate(-up * 5.0));
                }

                // 2. Mie 夕阳大气散射 + 炫目落日圆盘（高 HDR 触发 URP Bloom）
                float sunDot = saturate(dot(dir, sunDir));
                float wideScatter = pow(sunDot, 5.0) * 0.55;
                float tightHalo = pow(sunDot, 36.0) * 0.95;
                float sunDisc = smoothstep(0.9982, 0.9994, sunDot);
                float horizonMask = smoothstep(-0.08, 0.04, up);

                skyCol += _SunGlowColor.rgb * (half)(wideScatter + tightHalo) * (half)horizonMask;
                skyCol += _SunColor.rgb * (half)sunDisc * (half)horizonMask;

                // 3. 寒夜星辰（仅在夜幕真正降临时以球面坐标绘制锐利星点，绝不拉成竖线！）
                if (_StarIntensity > 0.35h && up > 0.10)
                {
                    float azimuth = atan2(dir.z, dir.x);
                    float altitude = asin(clamp(up, -1.0, 1.0));
                    float2 starGrid = floor(float2(azimuth * 120.0, altitude * 120.0));
                    float starSeed = hash21(starGrid);
                    float starMask = step(0.995, starSeed) * smoothstep(0.10, 0.28, up);
                    float twinkle = 0.65 + 0.35 * sin(_Time.y * (2.0 + starSeed * 5.0) + starSeed * 31.4);
                    skyCol += half3(0.88h, 0.94h, 1.0h) * (half)(starMask * twinkle) * saturate((_StarIntensity - 0.35h) * 1.6h);
                }

                // 4. 多层自阴影动态火烧云海（低仰角城楼背后即清晰可见壮丽层云与金红晚霞！）
                if (up > -0.02)
                {
                    float2 cloudUV = dir.xz / (max(0.05, up) + 0.22);
                    float2 windOffset = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.42);

                    float baseDensity = fbmClouds(cloudUV * 0.95 + windOffset);
                    float detailDensity = fbmClouds(cloudUV * 2.45 - windOffset * 1.45);
                    float combined = baseDensity * 0.68 + detailDensity * 0.32;

                    float threshold = lerp(0.62, 0.32, (float)_CloudCoverage);
                    float cloudAlpha = smoothstep(threshold, threshold + 0.20, combined);

                    // 沿太阳方向偏移采样，呈现厚重云底阴影与熔金火烧云亮边
                    float2 sunStep = sunDir.xz * 0.16;
                    float lightSample = fbmClouds((cloudUV + sunStep) * 0.95 + windOffset);
                    float selfLit = saturate((combined - lightSample) * 4.2 + 0.45);

                    float forwardSilver = pow(sunDot, 5.0) * (1.0 - cloudAlpha * 0.45) * 1.35;
                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, (half)selfLit);
                    cloudCol += _SunGlowColor.rgb * (half)forwardSilver;

                    float horizonFade = smoothstep(-0.02, 0.08, up);
                    skyCol = lerp(skyCol, cloudCol, (half)(cloudAlpha * horizonFade * 0.92));
                }

                return half4(skyCol, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
