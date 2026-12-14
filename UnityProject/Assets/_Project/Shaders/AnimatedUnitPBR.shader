Shader "FrontierBastion/AnimatedUnitPBR"
{
    Properties
    {
        _BaseMap ("Albedo Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.05
        _Metallic ("Metallic", Range(0, 1)) = 0.28
        _Smoothness ("Smoothness", Range(0, 1)) = 0.40

        [Header(Kinematic Procedural Animation)]
        _UnitKind ("Unit Kind (0=FootSoldier, 1=MountedHorse)", Float) = 0.0
        _UnitHeight ("Normalized Unit Height (m)", Float) = 2.0
        _MoveSpeed ("Current Move Speed (0..1)", Range(0, 1.5)) = 0.0
        _AttackPulse ("Attack Swing Pulse (0..1)", Range(0, 1)) = 0.0
        _AnimPhase ("Per-Unit Phase Offset", Float) = 0.0
        _WindIntensity ("Cape & Tail Wind Intensity", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "Queue"="Geometry"
            "RenderPipeline"="UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            float _UnitKind;
            float _UnitHeight;
            float _MoveSpeed;
            float _AttackPulse;
            float _AnimPhase;
            float _WindIntensity;
        CBUFFER_END

        float3 RotateAroundPivotX(float3 p, float3 pivot, float angleRad)
        {
            float3 rel = p - pivot;
            float s = sin(angleRad);
            float c = cos(angleRad);
            float ny = rel.y * c - rel.z * s;
            float nz = rel.y * s + rel.z * c;
            return float3(rel.x, ny, nz) + pivot;
        }

        float3 RotateAroundPivotY(float3 p, float3 pivot, float angleRad)
        {
            float3 rel = p - pivot;
            float s = sin(angleRad);
            float c = cos(angleRad);
            float nx = rel.x * c + rel.z * s;
            float nz = -rel.x * s + rel.z * c;
            return float3(nx, rel.y, nz) + pivot;
        }

        float3 RotateAroundPivotZ(float3 p, float3 pivot, float angleRad)
        {
            float3 rel = p - pivot;
            float s = sin(angleRad);
            float c = cos(angleRad);
            float nx = rel.x * c - rel.y * s;
            float ny = rel.x * s + rel.y * c;
            return float3(nx, ny, rel.z) + pivot;
        }

        /// <summary>
        /// 实时 GPU 运动学骨骼形变：
        /// - 步兵/弩兵：双腿迈步跨幅、双臂/兵器摆动、胸膛呼吸起伏、头部微转警戒、攻击时转身挥斩！
        /// - 骑马主将/铁骑：四条马腿交替奔腾跨步、马颈马头点头、红披风与马尾寒风猎猎翻飞、武将挥刀前倾斩击！
        /// </summary>
        void ApplyKinematicUnitAnimation(inout float3 posOS, inout float3 normalOS)
        {
            float t = _Time.y;
            float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
            float seed = _AnimPhase + (worldOrigin.x * 0.31 + worldOrigin.z * 0.47);
            float hNorm = saturate(posOS.y / max(0.5, _UnitHeight));
            float moveAmt = saturate(_MoveSpeed);

            if (_UnitKind < 0.5)
            {
                // ==================== 人形步兵 / 强弩兵 ====================
                float idleCycle = t * 2.1 + seed;
                float walkCycle = t * 8.5 + seed;

                // 1. 双腿真实跨步（以胯部 Y=0.46*H 为关节枢轴，左右腿反相摆动 + 膝盖微抬）
                float legMask = 1.0 - smoothstep(0.36, 0.48, hNorm);
                if (legMask > 0.001 && moveAmt > 0.01)
                {
                    float sideSign = posOS.x >= 0.0 ? 1.0 : -1.0;
                    float legPhase = walkCycle + (sideSign > 0.0 ? 0.0 : 3.14159);
                    float hipSwing = sin(legPhase) * 0.48 * moveAmt * legMask;
                    float footLift = max(0.0, cos(legPhase)) * 0.14 * moveAmt * (1.0 - smoothstep(0.05, 0.35, hNorm));
                    float3 hipPivot = float3(sideSign * 0.16, _UnitHeight * 0.47, 0.0);
                    posOS = RotateAroundPivotX(posOS, hipPivot, hipSwing);
                    posOS.y += footLift;
                }

                // 2. 胸膛自然呼吸起伏 + 行军重心上下弹跳 + 微前倾
                float upperMask = smoothstep(0.42, 0.62, hNorm);
                float breath = sin(idleCycle) * 0.025 * upperMask;
                float strideBob = abs(sin(walkCycle)) * 0.075 * moveAmt;
                posOS.y += breath + strideBob;
                posOS.z += upperMask * (0.04 * moveAmt + sin(idleCycle * 0.7) * 0.015);

                // 3. 左右臂与手持兵器/盾牌摆动（右臂持陌刀/强弩挥动，左臂盾牌反相稳护）
                float rightArmMask = smoothstep(0.18, 0.42, posOS.x) * smoothstep(0.38, 0.62, hNorm);
                float leftArmMask = smoothstep(-0.18, -0.42, posOS.x) * smoothstep(0.38, 0.62, hNorm);

                float armWalkSwing = sin(walkCycle) * 0.38 * moveAmt;
                float idleWeaponSway = sin(idleCycle * 1.15) * 0.075;

                // 交战挥斩脉冲：右臂大弧度上举下劈 + 躯干发力扭转
                float attackArc = sin(_AttackPulse * 3.14159);
                float attackTwist = sin(_AttackPulse * 3.14159 * 2.0 - 0.5) * 0.42 * _AttackPulse;

                if (rightArmMask > 0.001)
                {
                    float3 rShoulder = float3(0.28, _UnitHeight * 0.74, 0.0);
                    float rPitch = (-armWalkSwing + idleWeaponSway - attackArc * 1.15) * rightArmMask;
                    posOS = RotateAroundPivotX(posOS, rShoulder, rPitch);
                }
                if (leftArmMask > 0.001)
                {
                    float3 lShoulder = float3(-0.28, _UnitHeight * 0.74, 0.0);
                    float lPitch = (armWalkSwing - idleWeaponSway * 0.6 + attackArc * 0.35) * leftArmMask;
                    posOS = RotateAroundPivotX(posOS, lShoulder, lPitch);
                }

                // 躯干行军微扭 + 战斗发力转身
                float torsoYaw = (sin(walkCycle) * 0.11 * moveAmt + sin(idleCycle * 0.6) * 0.045 + attackTwist) * upperMask;
                posOS = RotateAroundPivotY(posOS, float3(0, _UnitHeight * 0.50, 0), torsoYaw);
                normalOS = RotateAroundPivotY(normalOS, float3(0, 0, 0), torsoYaw);

                // 4. 头部待机左右巡视警戒（让列阵士兵像活人一样观察敌情！）
                float headMask = smoothstep(0.76, 0.88, hNorm);
                if (headMask > 0.001)
                {
                    float lookYaw = sin(t * 0.85 + seed * 1.7) * 0.22 * (1.0 - moveAmt * 0.5) * headMask;
                    posOS = RotateAroundPivotY(posOS, float3(0, _UnitHeight * 0.80, 0), lookYaw);
                    normalOS = RotateAroundPivotY(normalOS, float3(0, 0, 0), lookYaw);
                }
            }
            else
            {
                // ==================== 骑马重甲主将 / 北境重甲铁骑 ====================
                float idleCycle = t * 2.0 + seed;
                float gallopCycle = t * 10.5 + seed;

                // 1. 四条战马马腿真实交替奔腾跨步（前腿绕前肩 Z=+0.65，后腿绕后胯 Z=-0.65）
                float horseLegMask = 1.0 - smoothstep(0.26, 0.37, hNorm);
                if (horseLegMask > 0.001)
                {
                    float isFront = step(0.0, posOS.z);
                    float isRight = step(0.0, posOS.x);
                    // 真实战马四拍奔腾相位（左前/右前错开，后腿反相蹬雪！）
                    float phaseOff = isFront * 0.0 + (1.0 - isFront) * 3.05 + isRight * 0.75;
                    float legPhase = gallopCycle + phaseOff;

                    // 待机时偶发轻踏前蹄，疾驰时大幅度前后飞奔抬蹄！
                    float idlePaw = isFront * isRight * max(0.0, sin(t * 1.4 + seed) - 0.78) * 1.4;
                    float swingAngle = (sin(legPhase) * 0.62 * moveAmt + idlePaw) * horseLegMask;
                    float hoofLift = max(0.0, cos(legPhase)) * 0.26 * moveAmt * (1.0 - smoothstep(0.04, 0.24, hNorm));

                    float pivotZ = isFront > 0.5 ? 0.68 : -0.68;
                    float3 legPivot = float3(isRight > 0.5 ? 0.30 : -0.30, _UnitHeight * 0.35, pivotZ);
                    posOS = RotateAroundPivotX(posOS, legPivot, swingAngle);
                    posOS.y += hoofLift;
                }

                // 2. 战马躯干呼吸与奔腾俯仰起伏
                float bodyMask = smoothstep(0.26, 0.42, hNorm);
                float horseBob = (sin(gallopCycle) * 0.14 * moveAmt + sin(idleCycle) * 0.028) * bodyMask;
                posOS.y += horseBob;

                // 3. 马头与马颈奔腾点头 + 待机甩头吐白气动感
                float neckMask = smoothstep(0.65, 1.15, posOS.z) * smoothstep(0.32, 0.58, hNorm);
                if (neckMask > 0.001)
                {
                    float headNod = (sin(gallopCycle - 0.6) * 0.20 * moveAmt + sin(idleCycle * 0.9) * 0.09) * neckMask;
                    float headTurn = sin(t * 0.95 + seed * 2.1) * 0.14 * (1.0 - moveAmt * 0.6) * neckMask;
                    float3 neckPivot = float3(0, _UnitHeight * 0.48, 0.65);
                    posOS = RotateAroundPivotX(posOS, neckPivot, headNod);
                    posOS = RotateAroundPivotY(posOS, neckPivot, headTurn);
                }

                // 4. 仅限中央猩红披风与马尾在寒风中飘动（横向 |x|<0.42 且高度 <0.68，确保侧方长柄大刀/长枪笔直刚性绝不弯曲！）
                float centerStripMask = 1.0 - smoothstep(0.26, 0.44, abs(posOS.x));
                float belowWeaponMask = 1.0 - smoothstep(0.56, 0.68, hNorm);
                float rearClothMask = smoothstep(-0.26, -0.82, posOS.z) * smoothstep(0.18, 0.34, hNorm) * centerStripMask * belowWeaponMask;
                if (rearClothMask > 0.001)
                {
                    float windT = t * (5.2 + moveAmt * 5.5) + seed;
                    float flutterX = sin(windT - posOS.z * 5.0 + posOS.y * 2.5) * (0.11 + 0.10 * moveAmt) * _WindIntensity * rearClothMask;
                    float liftY = (0.06 * moveAmt + cos(windT * 1.3 + posOS.z * 4.0) * 0.04) * _WindIntensity * rearClothMask;
                    posOS.x += flutterX;
                    posOS.y += liftY;
                }

                // 5. 马上武将上半身呼吸、冲锋前倾与挥刀劈砍大弧度转身！
                float riderUpperMask = smoothstep(0.56, 0.72, hNorm);
                if (riderUpperMask > 0.001)
                {
                    float attackSwing = sin(_AttackPulse * 3.14159);
                    float riderYaw = (sin(idleCycle * 0.75) * 0.09 + sin(_AttackPulse * 6.283 - 0.6) * 0.58 * _AttackPulse) * riderUpperMask;
                    float riderLean = (0.16 * moveAmt + attackSwing * 0.28) * riderUpperMask;
                    float3 saddlePivot = float3(0, _UnitHeight * 0.58, -0.05);
                    posOS = RotateAroundPivotX(posOS, saddlePivot, riderLean);
                    posOS = RotateAroundPivotY(posOS, saddlePivot, riderYaw);
                    normalOS = RotateAroundPivotY(normalOS, float3(0, 0, 0), riderYaw);
                }
            }
        }
        ENDHLSL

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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                float3 normOS = IN.normalOS;
                ApplyKinematicUnitAnimation(posOS, normOS);

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(normOS, IN.tangentOS);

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

                half4 albedoAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                float3 worldNormal = normalize(mul(normalTS, float3x3(T, B, N)));
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // URP 标准 PBR 金属/粗糙度光照 + SSAO 接触阴影 + 附加烽火暖光
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);

                BRDFData brdfData;
                half alpha = 1.0h;
                InitializeBRDFData(albedoAlpha.rgb, _Metallic, half3(0, 0, 0), _Smoothness, alpha, brdfData);

                half3 bakedGI = SampleSH(worldNormal) * ao.indirectAmbientOcclusion;
                half3 color = GlobalIllumination(brdfData, bakedGI, ao.indirectAmbientOcclusion, IN.positionWS, worldNormal, viewDirWS);
                color += LightingPhysicallyBased(brdfData, mainLight, worldNormal, viewDirWS) * ao.directAmbientOcclusion;

                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    color += LightingPhysicallyBased(brdfData, addLight, worldNormal, viewDirWS);
                }
                #endif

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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posOS = IN.positionOS.xyz;
                float3 normOS = IN.normalOS;
                ApplyKinematicUnitAnimation(posOS, normOS);

                float3 posWS = TransformObjectToWorld(posOS);
                float3 normWS = TransformObjectToWorldNormal(normOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posOS = IN.positionOS.xyz;
                float3 normOS = IN.normalOS;
                ApplyKinematicUnitAnimation(posOS, normOS);
                OUT.positionCS = TransformObjectToHClip(posOS);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posOS = IN.positionOS.xyz;
                float3 normOS = IN.normalOS;
                ApplyKinematicUnitAnimation(posOS, normOS);
                OUT.positionCS = TransformObjectToHClip(posOS);
                OUT.normalWS = TransformObjectToWorldNormal(normOS);
                return OUT;
            }

            half4 DNFrag(Varyings IN) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
