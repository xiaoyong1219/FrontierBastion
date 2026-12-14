using System;
using System.IO;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// Blender 雕塑古建 FBX + PolyHaven 真实扫描 3D 冷杉/巨石 + 4K 实拍 PureSky HDRI 全景天空一体化导入与绑定管线。
    /// </summary>
    public static class BlenderAndNatureAssetPipeline
    {
        private const string NatureDir = "Assets/_Project/Models/PolyHavenNature";
        private const string BlenderArchDir = "Assets/_Project/Models/BlenderArch";
        private const string HdriDir = "Assets/_Project/GeneratedArt/HDRI";
        private const string PrefabsDir = "Assets/_Project/Prefabs/BlenderAndNature";

        public struct HdriSkyPack
        {
            public Material PanoramicSkyMat;
            public Texture2D Dawn;
            public Texture2D Noon;
            public Texture2D Sunset;
            public Texture2D Night;
        }

        /// <summary>
        /// 配置并加载 4 张真实实拍 4K/2K PureSky 全景 HDRI 天空盒，彻底取代假程序天空！
        /// </summary>
        public static HdriSkyPack EnsurePhotographedHdriSkyPack()
        {
            Texture2D sunset = LoadHdriTexture($"{HdriDir}/Sky_Sunset_4K.hdr", 4096);
            Texture2D dawn = LoadHdriTexture($"{HdriDir}/Sky_Dawn_2K.hdr", 2048);
            Texture2D noon = LoadHdriTexture($"{HdriDir}/Sky_Noon_2K.hdr", 2048);
            Texture2D night = LoadHdriTexture($"{HdriDir}/Sky_Night_2K.hdr", 2048);

            string matPath = $"{ProceduralFrontierArtBuilder.GeneratedArtFolder}/Mat_PureSky_Panoramic.mat";
            Shader panoShader = Shader.Find("Skybox/Panoramic") ?? Shader.Find("FrontierBastion/NorthernFrontierSky");
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (skyMat == null)
            {
                skyMat = new Material(panoShader);
                AssetDatabase.CreateAsset(skyMat, matPath);
            }
            else if (panoShader != null)
            {
                skyMat.shader = panoShader;
            }

            if (sunset != null && skyMat.HasProperty("_MainTex"))
            {
                skyMat.SetTexture("_MainTex", sunset);
            }
            if (skyMat.HasProperty("_Mapping")) skyMat.SetFloat("_Mapping", 1f); // Latitude Longitude Layout
            if (skyMat.HasProperty("_ImageType")) skyMat.SetFloat("_ImageType", 0f); // 360 Degrees
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 0.66f);
            if (skyMat.HasProperty("_Rotation")) skyMat.SetFloat("_Rotation", 315f);
            if (skyMat.HasProperty("_Tint")) skyMat.SetColor("_Tint", new Color(0.50f, 0.50f, 0.52f, 1f));
            EditorUtility.SetDirty(skyMat);

            return new HdriSkyPack
            {
                PanoramicSkyMat = skyMat,
                Dawn = dawn,
                Noon = noon,
                Sunset = sunset,
                Night = night
            };
        }

        /// <summary>
        /// 导入 PolyHaven 真实扫描 3D 冷杉（自动合成 Diff+Alpha 针叶透明贴图！）与 3D 扫描巨石，
        /// 以及 Blender 精雕的宋式石井、望楼亭子、医馆与主城楼 FBX，全部绑定到 VisualAssetCatalog！
        /// </summary>
        public static GameObject EnsureAllBlenderAndNatureAssets(
            ProceduralFrontierArtBuilder.GeneratedArtPack art,
            VisualAssetCatalog catalog)
        {
            EnsureFolder(PrefabsDir);

            // 1. 导入真实扫描 3D 冷杉树（fir_tree_01_2k.fbx）+ 金秋黄叶与霜红枫叶变体！
            GameObject realFirPrefab = BuildRealFirTreePrefab("Real_AlpineFirTree", new Color(0.58f, 0.72f, 0.56f), 10.5f);
            GameObject goldenTreePrefab = BuildRealFirTreePrefab("Real_AutumnGoldenTree", new Color(1.08f, 0.80f, 0.24f), 9.2f);
            GameObject crimsonTreePrefab = BuildRealFirTreePrefab("Real_AutumnCrimsonTree", new Color(0.96f, 0.34f, 0.20f), 8.6f);
            if (catalog != null)
            {
                if (realFirPrefab != null) catalog.snowPineTreePrefab = realFirPrefab;
                if (goldenTreePrefab != null) catalog.autumnGoldenTreePrefab = goldenTreePrefab;
                if (crimsonTreePrefab != null) catalog.autumnCrimsonTreePrefab = crimsonTreePrefab;
            }

            // 2. 导入真实扫描 3D 巨石（boulder_01_2k.fbx）供河岸与崖脚散布
            GameObject realBoulderPrefab = BuildScannedBoulderPrefab(
                $"{NatureDir}/boulder_01/boulder_01_2k.fbx",
                $"{NatureDir}/boulder_01/textures/boulder_01_diff_2k.jpg",
                $"{NatureDir}/boulder_01/textures/boulder_01_nor_gl_2k.exr",
                "Scanned_AlpineBoulder");

            // 3. 导入全部 Blender 雕塑宋式古建 FBX（水井、望楼、医馆、城楼 + 山谷石拱桥、旋转水车磨坊、宋式石墙合院！）
            if (catalog != null)
            {
                GameObject wellPrefab = BuildBlenderArchPrefab("Blender_SongStoneWell", art, 5.0f);
                if (wellPrefab != null) catalog.deepStoneWellPrefab = wellPrefab;

                GameObject watchtowerPrefab = BuildBlenderArchPrefab("Blender_SongWatchtowerPavilion", art, 11.4f);
                if (watchtowerPrefab != null) catalog.fireWatchtowerPrefab = watchtowerPrefab;

                GameObject infirmaryPrefab = BuildBlenderArchPrefab("Blender_SongInfirmary", art, 6.6f);
                if (infirmaryPrefab != null) catalog.infirmaryPrefab = infirmaryPrefab;

                GameObject gatehousePrefab = BuildBlenderArchPrefab("Blender_SongGatehouse", art, 24.0f);
                if (gatehousePrefab != null) catalog.songGatehousePrefab = gatehousePrefab;

                GameObject bridgePrefab = BuildBlenderArchPrefab("Blender_SongStoneArchBridge", art, 5.4f, yawOffsetDeg: 0f, groundToZero: false);
                if (bridgePrefab != null) catalog.stoneArchBridgePrefab = bridgePrefab;

                GameObject millPrefab = BuildBlenderArchPrefab("Blender_SongWaterwheelMill", art, 7.6f, yawOffsetDeg: 0f, groundToZero: false, attachWaterwheel: true);
                if (millPrefab != null) catalog.waterwheelMillPrefab = millPrefab;

                GameObject courtyardPrefab = BuildBlenderArchPrefab("Blender_SongCourtyardHouse", art, 6.2f, yawOffsetDeg: 180f, groundToZero: false);
                if (courtyardPrefab != null) catalog.courtyardHousePrefab = courtyardPrefab;

                EditorUtility.SetDirty(catalog);
            }

            AssetDatabase.SaveAssets();
            return realBoulderPrefab;
        }

        private static GameObject BuildRealFirTreePrefab(string prefabName, Color foliageTint, float targetHeight)
        {
            string fbxPath = $"{NatureDir}/fir_tree_01/fir_tree_01_2k.fbx";
            if (!File.Exists(ToFullPath(fbxPath))) return null;

            ConfigureFbxImporter(fbxPath);

            // 把 PolyHaven 分离的 twig_diff + twig_alpha 合成带透明通道的 RGBA 针叶贴图
            string diffPath = $"{NatureDir}/fir_tree_01/textures/fir_tree_01_twig_diff_2k.png";
            string alphaPath = $"{NatureDir}/fir_tree_01/textures/fir_tree_01_twig_alpha_2k.png";
            string normTwigPath = $"{NatureDir}/fir_tree_01/textures/fir_tree_01_twig_nor_gl_2k.png";
            string barkDiffPath = $"{NatureDir}/fir_tree_01/textures/fir_tree_01_bark_diff_2k.png";
            string barkNormPath = $"{NatureDir}/fir_tree_01/textures/fir_tree_01_bark_nor_gl_2k.png";
            string packedRgbaPath = $"{NatureDir}/fir_tree_01/textures/fir_tree_01_twig_rgba.png";

            Texture2D twigRgba = EnsurePackedAlphaTexture(diffPath, alphaPath, packedRgbaPath);
            Texture2D twigNorm = LoadNormalTex(normTwigPath);
            Texture2D barkDiff = LoadColorTex(barkDiffPath);
            Texture2D barkNorm = LoadNormalTex(barkNormPath);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material barkMat = LoadOrCreateMat($"{PrefabsDir}/Mat_RealFir_Bark.mat", urpLit);
            ApplyUrpLitProps(barkMat, barkDiff, barkNorm, new Color(0.68f, 0.58f, 0.48f), 0.0f, 0.14f, alphaClip: false);

            Material twigMat = LoadOrCreateMat($"{PrefabsDir}/Mat_{prefabName}_Foliage.mat", urpLit);
            ApplyUrpLitProps(twigMat, twigRgba, twigNorm, foliageTint, 0.0f, 0.16f, alphaClip: true);

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) return null;

            GameObject wrapper = new GameObject(prefabName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src, wrapper.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
            Bounds combined = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i < mrs.Length; i++)
            {
                Material[] mats = mrs[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    string mName = mats[m] != null ? mats[m].name.ToLowerInvariant() : string.Empty;
                    mats[m] = (mName.Contains("bark") || mName.Contains("trunk")) ? barkMat : twigMat;
                }
                mrs[i].sharedMaterials = mats;

                if (!hasBounds) { combined = mrs[i].bounds; hasBounds = true; }
                else combined.Encapsulate(mrs[i].bounds);
            }

            if (hasBounds)
            {
                float h = Mathf.Max(0.01f, combined.size.y);
                float scale = targetHeight / h;
                inst.transform.localScale = Vector3.one * scale;
                Vector3 c = combined.center * scale;
                float minY = combined.min.y * scale;
                inst.transform.localPosition = new Vector3(-c.x, -minY, -c.z);
            }

            string prefabPath = $"{PrefabsDir}/{prefabName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        private static GameObject BuildScannedBoulderPrefab(string fbxPath, string diffPath, string normPath, string prefabName)
        {
            if (!File.Exists(ToFullPath(fbxPath))) return null;
            ConfigureFbxImporter(fbxPath);

            Texture2D diff = LoadColorTex(diffPath);
            Texture2D norm = LoadNormalTex(normPath);

            // 使用 SongYuanStylizedLit 让真实扫描巨石顶部自动轻覆白雪，与雪关浑然一体！
            Shader rockShader = Shader.Find("FrontierBastion/SongYuanStylizedLit") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = LoadOrCreateMat($"{PrefabsDir}/Mat_{prefabName}.mat", rockShader);
            if (diff != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diff);
            if (norm != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", norm);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.68f, 0.72f, 0.78f));
            if (mat.HasProperty("_SnowAmount")) mat.SetFloat("_SnowAmount", 0.36f);
            if (mat.HasProperty("_WorldUvScale")) mat.SetFloat("_WorldUvScale", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) return null;

            GameObject wrapper = new GameObject(prefabName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src, wrapper.transform);
            MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                mrs[i].sharedMaterial = mat;
            }

            string prefabPath = $"{PrefabsDir}/{prefabName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        private static GameObject BuildBlenderArchPrefab(
            string baseName,
            ProceduralFrontierArtBuilder.GeneratedArtPack art,
            float targetHeight,
            float yawOffsetDeg = 180f,
            bool groundToZero = true,
            bool attachWaterwheel = false)
        {
            string fbxPath = $"{BlenderArchDir}/{baseName}.fbx";
            if (!File.Exists(ToFullPath(fbxPath))) return null;

            ConfigureFbxImporter(fbxPath);
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) return null;

            GameObject wrapper = new GameObject(baseName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src, wrapper.transform);
            inst.transform.localPosition = Vector3.zero;
            // 保留 FBX 根节点自带的 Blender->Unity 坐标轴校正旋转，只叠加水平偏航角，防止单物体 FBX 侧翻！
            inst.transform.localRotation = Quaternion.Euler(0f, yawOffsetDeg, 0f) * inst.transform.localRotation;
            inst.transform.localScale = Vector3.one;

            MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
            Bounds combined = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i < mrs.Length; i++)
            {
                Material[] mats = mrs[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    string n = mats[m] != null ? mats[m].name : string.Empty;
                    if (n.Contains("SongStone") || n.Contains("SongRoad")) mats[m] = art.BlueBrickWallMat;
                    else if (n.Contains("SongTimber")) mats[m] = art.TimberWoodMat;
                    else if (n.Contains("SongTile") || n.Contains("SongRoofTile")) mats[m] = art.SongRoofMat;
                    else if (n.Contains("SongPlaster")) mats[m] = art.PlasterWallMat;
                    else if (n.Contains("ForgedIron") || n.Contains("SongIron")) mats[m] = art.IronGateMat;
                    else if (n.Contains("Lantern") || n.Contains("WarmWindow") || n.Contains("WindowGlow")) mats[m] = art.LanternGlowMat;
                    else if (n.Contains("WellWater")) mats[m] = art.RiverWaterMat;
                    else if (n.Contains("HempRope")) mats[m] = art.TimberWoodMat;
                }
                mrs[i].sharedMaterials = mats;

                if (attachWaterwheel && mrs[i].gameObject.name.Contains("Waterwheel_Rotor"))
                {
                    WaterwheelRotator rot = mrs[i].gameObject.GetComponent<WaterwheelRotator>() ?? mrs[i].gameObject.AddComponent<WaterwheelRotator>();
                    rot.localAxis = Vector3.right;
                    rot.degreesPerSecond = 28f;
                }

                if (!hasBounds) { combined = mrs[i].bounds; hasBounds = true; }
                else combined.Encapsulate(mrs[i].bounds);
            }

            if (hasBounds)
            {
                float h = Mathf.Max(0.01f, combined.size.y);
                float scale = targetHeight / h;
                inst.transform.localScale = Vector3.one * scale;
                Vector3 c = combined.center * scale;
                float minY = groundToZero ? combined.min.y * scale : 0f;
                inst.transform.localPosition = new Vector3(-c.x, -minY, -c.z);
            }

            string prefabPath = $"{PrefabsDir}/{baseName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            Debug.Log($"[Blender古建管线] 已导入 Blender 精雕 FBX【{baseName}】({targetHeight:F1}m) 并自动绑定 2K PBR 石砖/筒瓦/古木材质！");
            return saved;
        }

        private static Texture2D EnsurePackedAlphaTexture(string diffAssetPath, string alphaAssetPath, string outAssetPath)
        {
            if (File.Exists(ToFullPath(outAssetPath)))
            {
                return LoadColorTex(outAssetPath);
            }

            SetTextureReadable(diffAssetPath, true);
            SetTextureReadable(alphaAssetPath, true);

            Texture2D diffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffAssetPath);
            Texture2D alphaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(alphaAssetPath);
            if (diffTex == null) return null;

            int w = diffTex.width;
            int h = diffTex.height;
            Color32[] rgb = diffTex.GetPixels32();
            Color32[] alp = alphaTex != null && alphaTex.width == w && alphaTex.height == h ? alphaTex.GetPixels32() : null;

            for (int i = 0; i < rgb.Length; i++)
            {
                byte a = alp != null ? alp[i].r : (byte)255;
                // 轻覆一层高寒松针霜白，融入雪山气候
                rgb[i].r = (byte)Mathf.Min(255, rgb[i].r + 14);
                rgb[i].g = (byte)Mathf.Min(255, rgb[i].g + 16);
                rgb[i].b = (byte)Mathf.Min(255, rgb[i].b + 20);
                rgb[i].a = a;
            }

            Texture2D packed = new Texture2D(w, h, TextureFormat.RGBA32, false);
            packed.SetPixels32(rgb);
            packed.Apply();
            File.WriteAllBytes(ToFullPath(outAssetPath), packed.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(packed);

            SetTextureReadable(diffAssetPath, false);
            SetTextureReadable(alphaAssetPath, false);

            AssetDatabase.ImportAsset(outAssetPath, ImportAssetOptions.ForceSynchronousImport);
            return LoadColorTex(outAssetPath);
        }

        private static void SetTextureReadable(string assetPath, bool readable)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null || ti.isReadable == readable) return;
            ti.isReadable = readable;
            ti.textureCompression = readable ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        private static Texture2D LoadHdriTexture(string assetPath, int maxSize)
        {
            if (!File.Exists(ToFullPath(assetPath))) return null;
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureShape != TextureImporterShape.Texture2D) { ti.textureShape = TextureImporterShape.Texture2D; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Texture2D LoadColorTex(string assetPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.anisoLevel < 16) { ti.anisoLevel = 16; dirty = true; }
                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Texture2D LoadNormalTex(string assetPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.anisoLevel < 16) { ti.anisoLevel = 16; dirty = true; }
                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void ConfigureFbxImporter(string fbxPath)
        {
            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) return;
            bool dirty = false;
            if (mi.meshCompression != ModelImporterMeshCompression.Medium) { mi.meshCompression = ModelImporterMeshCompression.Medium; dirty = true; }
            if (mi.importNormals != ModelImporterNormals.Import) { mi.importNormals = ModelImporterNormals.Import; dirty = true; }
            if (dirty) mi.SaveAndReimport();
        }

        private static Material LoadOrCreateMat(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static void ApplyUrpLitProps(Material mat, Texture2D albedo, Texture2D normal, Color tint, float metallic, float smoothness, bool alphaClip)
        {
            if (albedo != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (alphaClip)
            {
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.38f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // 双面松针渲染
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = 2450;
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        private static string ToFullPath(string assetPath)
        {
            return Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
