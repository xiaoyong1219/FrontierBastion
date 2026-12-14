using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// Unity 6 URP 17.7 电影级冰雪渲染管线一键装配器：
    /// 自动创建并绑定 URP Pipeline + UniversalRenderer + SSAO 接触阴影 + 4x MSAA + 4K 级联软阴影 +
    /// Global Volume（ACES 电影色调 / 烽火 Bloom / 冷峻北境校色 / 暗角）+ 相机 SMAA 与 3D 地表热力投影网格。
    /// </summary>
    public static class UrpStylizedPipelineSetup
    {
        private const string PipelineFolder = "Assets/_Project/GeneratedArt/URP";
        private const string RendererPath = PipelineFolder + "/URP_FrontierBastion_Renderer.asset";
        private const string PipelineAssetPath = PipelineFolder + "/URP_FrontierBastion_Pipeline.asset";
        private const string VolumeProfilePath = PipelineFolder + "/VolumeProfile_YanmenWinter.asset";

        public static void EnsureUrpPipelineActive()
        {
            EnsureFolder(PipelineFolder);

            // 1. 创建或加载 UniversalRendererData 并挂载 SSAO（屏幕空间接触阴影，彻底消灭人物飘浮感）
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }

            EnsureSsaoRendererFeature(rendererData);
            EditorUtility.SetDirty(rendererData);

            // 2. 创建或加载 UniversalRenderPipelineAsset 并拉满 Steam 级画质参数
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, PipelineAssetPath);
            }

            ConfigureUrpAssetQuality(urpAsset, rendererData);
            EditorUtility.SetDirty(urpAsset);
            AssetDatabase.SaveAssets();

            // 3. 绑定到 GraphicsSettings 与所有 QualitySettings 档位
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.VeryHigh;
        }

        private static void ConfigureUrpAssetQuality(UniversalRenderPipelineAsset urpAsset, UniversalRendererData rendererData)
        {
            urpAsset.supportsHDR = true;
            urpAsset.msaaSampleCount = 4;
            urpAsset.renderScale = 1.0f;
            urpAsset.shadowDistance = 240f;
            urpAsset.shadowCascadeCount = 4;
            urpAsset.cascade2Split = 0.25f;
            urpAsset.cascade4Split = new Vector3(0.08f, 0.22f, 0.48f);
            urpAsset.supportsCameraDepthTexture = true;
            urpAsset.supportsCameraOpaqueTexture = true;

            // 通过 SerializedObject 精确设置 4K 主光软阴影、每像素附加光与默认 Renderer 引用
            SerializedObject so = new SerializedObject(urpAsset);
            SetIntProp(so, "m_MainLightShadowmapResolution", 4096);
            SetIntProp(so, "m_AdditionalLightsShadowmapResolution", 1024);
            SetIntProp(so, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.PerPixel);
            SetIntProp(so, "m_AdditionalLightsPerObjectLimit", 8);
            SetBoolProp(so, "m_MainLightShadowsSupported", true);
            SetBoolProp(so, "m_SoftShadowsSupported", true);
            SetBoolProp(so, "m_AdditionalLightShadowsSupported", true);
            SetFloatProp(so, "m_ShadowDepthBias", 1.15f);
            SetFloatProp(so, "m_ShadowNormalBias", 1.25f);

            SerializedProperty rendererList = so.FindProperty("m_RendererDataList");
            if (rendererList != null && rendererList.arraySize > 0)
            {
                rendererList.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureSsaoRendererFeature(UniversalRendererData rendererData)
        {
            Type ssaoType = Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
            if (ssaoType == null) return;

            ScriptableRendererFeature existingSsao = null;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                if (rendererData.rendererFeatures[i] != null && rendererData.rendererFeatures[i].GetType() == ssaoType)
                {
                    existingSsao = rendererData.rendererFeatures[i];
                    break;
                }
            }

            if (existingSsao == null)
            {
                existingSsao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(ssaoType);
                existingSsao.name = "SSAO_FrontierContactShadows";
                AssetDatabase.AddObjectToAsset(existingSsao, rendererData);

                SerializedObject rso = new SerializedObject(rendererData);
                SerializedProperty features = rso.FindProperty("m_RendererFeatures");
                SerializedProperty map = rso.FindProperty("m_RendererFeatureMap");
                if (features != null)
                {
                    int idx = features.arraySize;
                    features.InsertArrayElementAtIndex(idx);
                    features.GetArrayElementAtIndex(idx).objectReferenceValue = existingSsao;
                    if (map != null)
                    {
                        map.InsertArrayElementAtIndex(idx);
                        map.GetArrayElementAtIndex(idx).longValue = existingSsao.GetEntityId().GetHashCode();
                    }
                    rso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 调校 SSAO 接触阴影：让马蹄、靴底、城砖墙角、铠甲褶皱拥有电影级扎实咬合感
            SerializedObject sso = new SerializedObject(existingSsao);
            SerializedProperty settings = sso.FindProperty("m_Settings");
            if (settings != null)
            {
                SetFloatProp(settings, "Intensity", 1.35f);
                SetFloatProp(settings, "DirectLightingStrength", 0.30f);
                SetFloatProp(settings, "Radius", 0.42f);
                SetFloatProp(settings, "Falloff", 120f);
                SetIntProp(settings, "Source", 1); // DepthNormals
                SetIntProp(settings, "Samples", 1); // Medium (8 samples)
                SetBoolProp(settings, "AfterOpaque", false);
                SetBoolProp(settings, "Downsample", false);
            }
            sso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existingSsao);
            rendererData.SetDirty();
        }

        public static void SetupScenePostProcessingAndUrpCamera(Transform parent, Camera mainCam)
        {
            EnsureFolder(PipelineFolder);

            // 1. 电影级全局后期 VolumeProfile（ACES Filmic + 暖光烽火 Bloom + 北境冷峻校色 + 电影暗角）
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.08f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.66f);

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.Override(0.15f);
            colorAdj.contrast.Override(16f);
            colorAdj.saturation.Override(10f);

            if (!profile.TryGet(out WhiteBalance wb)) wb = profile.Add<WhiteBalance>(true);
            wb.active = true;
            wb.temperature.Override(-5f);
            wb.tint.Override(2f);

            if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.46f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volGo = new GameObject("GlobalPostProcessVolume");
            volGo.transform.SetParent(parent, false);
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;

            // 2. 配置主相机开启 HDR + MSAA + URP PostProcessing + SMAA 高品质抗锯齿
            if (mainCam != null)
            {
                mainCam.allowHDR = true;
                mainCam.allowMSAA = true;
                UniversalAdditionalCameraData ucd = mainCam.GetUniversalAdditionalCameraData();
                if (ucd != null)
                {
                    ucd.renderPostProcessing = true;
                    ucd.renderShadows = true;
                    ucd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    ucd.antialiasingQuality = AntialiasingQuality.High;
                    ucd.requiresDepthOption = CameraOverrideOption.On;
                    ucd.requiresColorOption = CameraOverrideOption.On;
                }
            }
        }

        /// <summary>
        /// 生成紧贴 257x257 雕塑地形表面的 3D 地表热力图投影网格（供挖井勘探水脉 / 种田看肥力 / 建火盆看取暖直接叠加显示）。
        /// </summary>
        public static GameObject CreateTerrainHeatmapDrapeOverlay(Transform parent, Terrain terrain)
        {
            const int gridRes = 65;
            Mesh mesh = new Mesh { name = "TerrainHeatmapDrapeMesh" };
            Vector3[] verts = new Vector3[gridRes * gridRes];
            int[] tris = new int[(gridRes - 1) * (gridRes - 1) * 6];
            Vector3 terrainPos = terrain.transform.position;

            for (int iz = 0; iz < gridRes; iz++)
            {
                float z = (iz / (float)(gridRes - 1)) * 256f;
                for (int ix = 0; ix < gridRes; ix++)
                {
                    float x = (ix / (float)(gridRes - 1)) * 256f;
                    float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + terrainPos.y + 0.35f;
                    verts[iz * gridRes + ix] = new Vector3(x, y, z);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < gridRes - 1; iz++)
            {
                for (int ix = 0; ix < gridRes - 1; ix++)
                {
                    int bl = iz * gridRes + ix;
                    int br = bl + 1;
                    int tl = bl + gridRes;
                    int tr = tl + 1;
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();

            GameObject overlayGo = new GameObject("TerrainHeatmap_3DOverlay");
            overlayGo.transform.SetParent(parent, false);
            overlayGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = overlayGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Shader overlayShader = Shader.Find("FrontierBastion/TerrainHeatmapOverlay")
                ?? Shader.Find("Sprites/Default");
            if (overlayShader != null)
            {
                mr.sharedMaterial = new Material(overlayShader) { name = "Mat_TerrainHeatmapOverlay" };
            }

            overlayGo.SetActive(false);
            return overlayGo;
        }

        private static void SetIntProp(SerializedObject so, string name, int val)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.intValue = val;
        }

        private static void SetIntProp(SerializedProperty parent, string name, int val)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.intValue = val;
        }

        private static void SetFloatProp(SerializedObject so, string name, float val)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.floatValue = val;
        }

        private static void SetFloatProp(SerializedProperty parent, string name, float val)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.floatValue = val;
        }

        private static void SetBoolProp(SerializedObject so, string name, bool val)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.boolValue = val;
        }

        private static void SetBoolProp(SerializedProperty parent, string name, bool val)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.boolValue = val;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
