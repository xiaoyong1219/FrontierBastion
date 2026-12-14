using System;
using System.Collections.Generic;
using System.IO;
using FrontierBastion.Combat;
using FrontierBastion.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 混元3D（Hunyuan3D）资产一键自动化导入、尺寸归一化、脚底对齐与全场景热换装流水线。
    /// 用法：将混元3D导出的 .fbx / .obj 模型放入仓库根目录 ArtRaw/Hunyuan3D/，
    /// 点击菜单【FrontierBastion/混元3D/一键同步导入并热换装全场景】即可自动拆贴图、对齐地面、绑定目录并刷新三层雪关！
    /// </summary>
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class Hunyuan3DAutoImportPipeline
    {
        public const string ModelsAssetDir = "Assets/_Project/Models/Hunyuan3D";
        public const string TexturesAssetDir = "Assets/_Project/Models/Hunyuan3D/Textures";
        public const string PrefabsAssetDir = "Assets/_Project/Prefabs/Hunyuan3D";
        public const string CatalogAssetPath = "Assets/_Project/Configs/VisualAssetCatalog.asset";

        private struct SlotRule
        {
            public string FilePrefix;
            public float TargetHeightMeters;
            public int DecimateGridRes;
            public string DisplayName;
            public Action<VisualAssetCatalog, GameObject> AssignAction;
        }

        private static readonly SlotRule[] Rules =
        {
            new SlotRule { FilePrefix = "Hero_MountedGeneral", TargetHeightMeters = 3.8f, DecimateGridRes = 110, DisplayName = "骑马重甲主将", AssignAction = (c, p) => c.mountedHeroPrefab = p },
            new SlotRule { FilePrefix = "Soldier_Modao", TargetHeightMeters = 2.0f, DecimateGridRes = 56, DisplayName = "镇北重甲陌刀兵", AssignAction = (c, p) => c.frontierModaoSoldierPrefab = p },
            new SlotRule { FilePrefix = "Soldier_Crossbow", TargetHeightMeters = 1.95f, DecimateGridRes = 56, DisplayName = "神臂强弩守城兵", AssignAction = (c, p) => c.frontierCrossbowSoldierPrefab = p },
            new SlotRule { FilePrefix = "Enemy_NorthernCavalry", TargetHeightMeters = 3.3f, DecimateGridRes = 64, DisplayName = "北境重甲铁骑", AssignAction = (c, p) => c.northernCavalrySoldierPrefab = p },
            new SlotRule { FilePrefix = "Peasant_Worker", TargetHeightMeters = 1.75f, DecimateGridRes = 44, DisplayName = "关内民夫", AssignAction = (c, p) => c.peasantWorkerPrefab = p },
            new SlotRule { FilePrefix = "Building_SongGatehouse", TargetHeightMeters = 20.0f, DecimateGridRes = 90, DisplayName = "宋式重檐主城楼", AssignAction = (c, p) => c.songGatehousePrefab = p },
            new SlotRule { FilePrefix = "Building_StoneWell", TargetHeightMeters = 3.6f, DecimateGridRes = 56, DisplayName = "深凿石井", AssignAction = (c, p) => c.deepStoneWellPrefab = p },
            new SlotRule { FilePrefix = "Building_WarmthBrazier", TargetHeightMeters = 2.4f, DecimateGridRes = 48, DisplayName = "寒冬取暖火盆", AssignAction = (c, p) => c.warmthBrazierPrefab = p },
            new SlotRule { FilePrefix = "Building_Watchtower", TargetHeightMeters = 8.5f, DecimateGridRes = 64, DisplayName = "潜火望楼", AssignAction = (c, p) => c.fireWatchtowerPrefab = p },
            new SlotRule { FilePrefix = "Building_Infirmary", TargetHeightMeters = 5.2f, DecimateGridRes = 64, DisplayName = "边关医馆", AssignAction = (c, p) => c.infirmaryPrefab = p },
            new SlotRule { FilePrefix = "Building_Farmland", TargetHeightMeters = 1.6f, DecimateGridRes = 48, DisplayName = "黑土麦田", AssignAction = (c, p) => c.farmlandPrefab = p },
            new SlotRule { FilePrefix = "Env_SnowPine", TargetHeightMeters = 8.5f, DecimateGridRes = 40, DisplayName = "覆雪雪松", AssignAction = (c, p) => c.snowPineTreePrefab = p }
        };

        public static string GetArtRawHunyuanDir()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            string repoRoot = Directory.GetParent(projectRoot)?.FullName ?? projectRoot;
            return Path.Combine(repoRoot, "ArtRaw", "Hunyuan3D");
        }

        [MenuItem("FrontierBastion/混元3D/打开模型投放文件夹 (ArtRaw/Hunyuan3D)")]
        public static void OpenHunyuanDropFolder()
        {
            string dir = GetArtRawHunyuanDir();
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        [MenuItem("FrontierBastion/混元3D/一键同步导入并热换装全场景")]
        public static void SyncImportAndHotSwapScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[混元3D流水线] 当前处于播放模式（PlayMode），请先点击顶部停止按钮退出 PlayMode 后再执行一键热换装！");
                return;
            }

            string rawDir = GetArtRawHunyuanDir();
            Directory.CreateDirectory(rawDir);
            EnsureUnityFolder(ModelsAssetDir);
            EnsureUnityFolder(TexturesAssetDir);
            EnsureUnityFolder(PrefabsAssetDir);

            // 检查是否误放了未转格式的 .glb 文件
            string[] glbFiles = Directory.GetFiles(rawDir, "*.glb", SearchOption.AllDirectories);
            if (glbFiles.Length > 0)
            {
                Debug.LogWarning($"[混元3D流水线] 检测到 {glbFiles.Length} 个 .glb 文件。Unity 原生推荐直接从混元3D网页点击【导出 FBX】（含内嵌贴图，零插件稳定兼容），或用 Blender 转为 .fbx 后放入 {rawDir}。");
            }

            List<string> modelFiles = new List<string>();
            modelFiles.AddRange(Directory.GetFiles(rawDir, "*.fbx", SearchOption.AllDirectories));
            modelFiles.AddRange(Directory.GetFiles(rawDir, "*.obj", SearchOption.AllDirectories));

            if (modelFiles.Count == 0)
            {
                Debug.LogWarning($"[混元3D流水线] 目录 {rawDir} 暂无 .fbx/.obj 模型。请参考该目录下的 README_混元3D导出规范.txt 导出首批精模放入后再点一次一键同步！");
                return;
            }

            // 1. 同步模型与同级贴图到 Unity Assets/_Project/Models/Hunyuan3D/
            List<string> importedAssetPaths = new List<string>();
            string destFullDir = Path.Combine(Application.dataPath, "_Project/Models/Hunyuan3D");

            for (int i = 0; i < modelFiles.Count; i++)
            {
                string srcPath = modelFiles[i];
                string fileName = Path.GetFileName(srcPath);
                string dstFullPath = Path.Combine(destFullDir, fileName);
                File.Copy(srcPath, dstFullPath, overwrite: true);
                importedAssetPaths.Add($"{ModelsAssetDir}/{fileName}");

                // 若同级目录有散装 .png/.jpg/.tga 贴图一并复制
                string srcDir = Path.GetDirectoryName(srcPath);
                if (!string.IsNullOrEmpty(srcDir))
                {
                    CopySidecarTextures(srcDir, Path.Combine(Application.dataPath, "_Project/Models/Hunyuan3D/Textures"));
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. 配置 ModelImporter、提取内嵌贴图并启用 GPU Instancing
            VisualAssetCatalog catalog = EnsureCatalog();
            int boundCount = 0;

            for (int i = 0; i < importedAssetPaths.Count; i++)
            {
                string assetPath = importedAssetPaths[i];
                string baseName = Path.GetFileNameWithoutExtension(assetPath);
                ConfigureModelImporterAndExtractTextures(assetPath, baseName);

                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (modelAsset == null) continue;

                if (TryMatchRule(baseName, out SlotRule rule))
                {
                    GameObject normalizedPrefab = BuildNormalizedGroundedPrefab(modelAsset, baseName, rule.TargetHeightMeters, rule.DecimateGridRes);
                    if (normalizedPrefab != null)
                    {
                        rule.AssignAction(catalog, normalizedPrefab);
                        boundCount++;
                        Debug.Log($"[混元3D流水线] 已自动减面+归一化({rule.TargetHeightMeters:F1}m)并绑定【{rule.DisplayName}】<- {baseName}");
                    }
                }
                else
                {
                    BuildNormalizedGroundedPrefab(modelAsset, baseName, 2.5f, 48);
                    Debug.Log($"[混元3D流水线] 已生成通用贴地 Prefab：{PrefabsAssetDir}/{baseName}.prefab（可手动拖入 VisualAssetCatalog 槽位）");
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            // 3. 自动刷新三层立体雁门雪关场景，立刻看到精模热换装效果
            if (boundCount > 0)
            {
                ThreeTierPassGeneratorMenu.GenerateThreeTierYanmenPass();
                Debug.Log($"[混元3D流水线] 全部完成！成功热换装 {boundCount} 个混元3D精模槽位并已刷新【雁门雪关】场景！");
            }
        }

        private static void ConfigureModelImporterAndExtractTextures(string modelAssetPath, string modelName)
        {
            ModelImporter importer = AssetImporter.GetAtPath(modelAssetPath) as ModelImporter;
            if (importer == null) return;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.importNormals = ModelImporterNormals.Import;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.SaveAndReimport();

            // 为每个模型分配独立贴图与材质目录（防止混元3D内嵌同名 texture_pbr_*.png 互相覆盖！）
            string perModelTexDir = $"{TexturesAssetDir}/{modelName}";
            string perModelMatDir = $"{ModelsAssetDir}/Materials/{modelName}";
            EnsureUnityFolder(perModelTexDir);
            EnsureUnityFolder(perModelMatDir);

            Texture2D albedoTex = null;
            Texture2D normalTex = null;

            try
            {
                importer.ExtractTextures(perModelTexDir);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                string fullTexDir = Path.Combine(Application.dataPath, perModelTexDir.Substring("Assets/".Length));
                if (Directory.Exists(fullTexDir))
                {
                    string[] pngs = Directory.GetFiles(fullTexDir, "*.png");
                    for (int n = 0; n < pngs.Length; n++)
                    {
                        string fileName = Path.GetFileName(pngs[n]);
                        string lower = fileName.ToLowerInvariant();
                        string texAssetPath = $"{perModelTexDir}/{fileName}";

                        if (lower.Contains("normal"))
                        {
                            TextureImporter ti = AssetImporter.GetAtPath(texAssetPath) as TextureImporter;
                            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                            {
                                ti.textureType = TextureImporterType.NormalMap;
                                ti.SaveAndReimport();
                            }
                            normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                        }
                        else if (!lower.Contains("metallic") && !lower.Contains("roughness") && !lower.Contains("ao"))
                        {
                            albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                        }
                    }
                }
            }
            catch
            {
                // 部分 OBJ 模型不含内嵌贴图，安全忽略
            }

            // 创建/更新独立 URP 电影级 PBR 材质并拉满 16x 各向异性清晰度与 GPU Instancing
            if (albedoTex != null)
            {
                string matPath = $"{perModelMatDir}/{modelName}_PBR.mat";
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material pbrMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (pbrMat == null)
                {
                    pbrMat = new Material(urpLit);
                    AssetDatabase.CreateAsset(pbrMat, matPath);
                }
                else
                {
                    pbrMat.shader = urpLit;
                }

                ApplyPbrPropertiesToMaterial(pbrMat, albedoTex, normalTex);

                // 把 FBX 内部默认材质重映射到独立 GPU-Instanced URP PBR 材质
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(modelAssetPath);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Material embeddedMat)
                    {
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embeddedMat), pbrMat);
                    }
                }
                importer.SaveAndReimport();
            }
        }

        [MenuItem("FrontierBastion/混元3D/一键升级全场景URP电影级材质与画质")]
        public static void UpgradeAllHunyuanMaterialsToUrpAndRebuild()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[混元3D升级] 请先退出 PlayMode 再执行 URP 材质升级！");
                return;
            }

            Shader animatedUnitShader = Shader.Find("FrontierBastion/AnimatedUnitPBR")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            for (int r = 0; r < Rules.Length; r++)
            {
                SlotRule rule = Rules[r];
                string modelName = rule.FilePrefix;
                string matPath = $"{ModelsAssetDir}/Materials/{modelName}/{modelName}_PBR.mat";
                string prefabPath = $"{PrefabsAssetDir}/{modelName}.prefab";
                string lodMeshPath = $"{PrefabsAssetDir}/{modelName}_LOD_0.asset";

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) continue;

                bool isCharacterUnit = modelName.StartsWith("Hero_") || modelName.StartsWith("Soldier_") || modelName.StartsWith("Enemy_") || modelName.StartsWith("Peasant_");
                bool isMounted = modelName.Contains("Mounted") || modelName.Contains("Cavalry");

                string perModelTexDir = $"{TexturesAssetDir}/{modelName}";
                string fullTexDir = Path.Combine(Application.dataPath, perModelTexDir.Substring("Assets/".Length));
                Texture2D albedoTex = null;
                Texture2D normalTex = null;

                if (Directory.Exists(fullTexDir))
                {
                    string[] pngs = Directory.GetFiles(fullTexDir, "*.png");
                    for (int n = 0; n < pngs.Length; n++)
                    {
                        string fileName = Path.GetFileName(pngs[n]);
                        string lower = fileName.ToLowerInvariant();
                        string texAssetPath = $"{perModelTexDir}/{fileName}";
                        ConfigureSharpHunyuanTexture(texAssetPath, lower.Contains("normal"));

                        if (lower.Contains("normal"))
                            normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                        else if (!lower.Contains("metallic") && !lower.Contains("roughness") && !lower.Contains("ao"))
                            albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                    }
                }

                // 角色/骑兵一律切换至 GPU 运动学骨骼动画 PBR Shader（四蹄奔腾/步兵迈步/红披风飘动/挥刀斩击！）
                mat.shader = isCharacterUnit ? animatedUnitShader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                ApplyPbrPropertiesToMaterial(mat, albedoTex, normalTex);
                if (isCharacterUnit)
                {
                    if (mat.HasProperty("_UnitKind")) mat.SetFloat("_UnitKind", isMounted ? 1f : 0f);
                    if (mat.HasProperty("_UnitHeight")) mat.SetFloat("_UnitHeight", rule.TargetHeightMeters);
                    if (mat.HasProperty("_WindIntensity")) mat.SetFloat("_WindIntensity", 1.15f);
                    EditorUtility.SetDirty(mat);
                }

                // 将真实米制身高与脚底 Y=0 原地烘焙进 LOD 网格顶点（确保 Shader 骨骼枢轴毫米级精准！）
                Mesh lodMesh = AssetDatabase.LoadAssetAtPath<Mesh>(lodMeshPath);
                if (lodMesh != null && isCharacterUnit)
                {
                    BakeNormalizedMetricSpaceIntoMesh(lodMesh, rule.TargetHeightMeters);
                }

                // 重构干净的 1:1 米制 Prefab 并挂载 ProceduralUnitAnimator 实时动作驱动器
                GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (existingPrefab != null && lodMesh != null && isCharacterUnit)
                {
                    GameObject tempRoot = new GameObject(modelName);
                    ProceduralUnitAnimator anim = tempRoot.AddComponent<ProceduralUnitAnimator>();
                    anim.isMounted = isMounted;
                    anim.unitHeight = rule.TargetHeightMeters;
                    anim.maxRunSpeed = isMounted ? 14f : 5.5f;

                    GameObject part = new GameObject($"{modelName}_Mesh");
                    part.transform.SetParent(tempRoot.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = lodMesh;
                    part.AddComponent<MeshRenderer>().sharedMaterial = mat;

                    PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
                    UnityEngine.Object.DestroyImmediate(tempRoot);
                    Debug.Log($"[混元3D动作烘焙] {modelName} 已烘焙米制顶点({rule.TargetHeightMeters:F1}m)并绑定 GPU 运动学动画材质 (Mounted={isMounted})");
                }
            }

            AssetDatabase.SaveAssets();
            ThreeTierPassGeneratorMenu.GenerateThreeTierYanmenPass();
            Debug.Log("[混元3D升级] 全场景已升级 GPU 运动学角色动作（四蹄奔腾/步兵迈步/披风飘动/挥刀斩击）与真实湍流飘雪！");
        }

        private static void BakeNormalizedMetricSpaceIntoMesh(Mesh mesh, float targetHeightMeters)
        {
            Vector3[] verts = mesh.vertices;
            if (verts == null || verts.Length == 0) return;

            Bounds b = mesh.bounds;
            float rawHeight = Mathf.Max(0.0001f, b.size.y);
            // 幂等保护：如果高度已对齐 targetHeightMeters 且脚底已在 Y=0 附近则无需重复缩放
            if (Mathf.Abs(rawHeight - targetHeightMeters) < 0.05f && Mathf.Abs(b.min.y) < 0.05f)
            {
                return;
            }

            float scale = targetHeightMeters / rawHeight;
            Vector3 center = b.center;
            float minY = b.min.y;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                verts[i] = new Vector3(
                    (v.x - center.x) * scale,
                    (v.y - minY) * scale,
                    (v.z - center.z) * scale);
            }

            mesh.vertices = verts;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        private static void ConfigureSharpHunyuanTexture(string texAssetPath, bool isNormal)
        {
            TextureImporter ti = AssetImporter.GetAtPath(texAssetPath) as TextureImporter;
            if (ti == null) return;

            bool dirty = false;
            TextureImporterType desiredType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != desiredType) { ti.textureType = desiredType; dirty = true; }
            if (ti.anisoLevel < 16) { ti.anisoLevel = 16; dirty = true; }
            if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (!isNormal && Mathf.Abs(ti.mipMapBias - (-0.35f)) > 0.05f) { ti.mipMapBias = -0.35f; dirty = true; }

            if (dirty) ti.SaveAndReimport();
        }

        private static void ApplyPbrPropertiesToMaterial(Material mat, Texture2D albedoTex, Texture2D normalTex)
        {
            if (albedoTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedoTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedoTex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.26f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.38f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.38f);

            if (normalTex != null)
            {
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", normalTex);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.05f);
                mat.EnableKeyword("_NORMALMAP");
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// 构建完全独立的贴地归一化 Prefab（不嵌套 FBX PrefabInstance，直接强绑定持久化 LOD Mesh 与 PBR Material，彻底杜绝 mesh=NULL）。
        /// </summary>
        private static GameObject BuildNormalizedGroundedPrefab(GameObject sourceModel, string prefabName, float targetHeightMeters, int decimateGridRes)
        {
            GameObject wrapper = new GameObject(prefabName);
            GameObject meshHolder = new GameObject($"{prefabName}_Mesh");
            meshHolder.transform.SetParent(wrapper.transform, false);

            Material pbrMat = AssetDatabase.LoadAssetAtPath<Material>($"{ModelsAssetDir}/Materials/{prefabName}/{prefabName}_PBR.mat");

            MeshFilter[] srcFilters = sourceModel.GetComponentsInChildren<MeshFilter>(true);
            MeshRenderer[] srcRenderers = sourceModel.GetComponentsInChildren<MeshRenderer>(true);

            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;

            for (int f = 0; f < srcFilters.Length; f++)
            {
                Mesh srcMesh = srcFilters[f].sharedMesh;
                if (srcMesh == null) continue;

                Mesh finalMesh = srcMesh;
                if (srcMesh.triangles.Length / 3 > 12000)
                {
                    string lodMeshPath = $"{PrefabsAssetDir}/{prefabName}_LOD_{f}.asset";
                    finalMesh = MeshDecimatorUtility.DecimateAndSaveAsset(srcMesh, decimateGridRes, lodMeshPath);
                }

                GameObject part = new GameObject($"Part_{f}");
                part.transform.SetParent(meshHolder.transform, false);
                part.transform.localPosition = srcFilters[f].transform.localPosition;
                part.transform.localRotation = srcFilters[f].transform.localRotation;
                part.transform.localScale = srcFilters[f].transform.localScale;

                MeshFilter mf = part.AddComponent<MeshFilter>();
                mf.sharedMesh = finalMesh;

                MeshRenderer mr = part.AddComponent<MeshRenderer>();
                Material chosenMat = pbrMat != null
                    ? pbrMat
                    : (f < srcRenderers.Length ? srcRenderers[f].sharedMaterial : null);
                if (chosenMat != null)
                {
                    mr.sharedMaterial = chosenMat;
                }

                if (!hasBounds)
                {
                    combined = mr.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(mr.bounds);
                }
            }

            if (hasBounds)
            {
                float rawHeight = Mathf.Max(0.0001f, combined.size.y);
                float scaleFactor = targetHeightMeters / rawHeight;
                meshHolder.transform.localScale = Vector3.one * scaleFactor;

                Vector3 centerOffset = combined.center * scaleFactor;
                float minY = combined.min.y * scaleFactor;
                meshHolder.transform.localPosition = new Vector3(-centerOffset.x, -minY, -centerOffset.z);
            }

            string prefabPath = $"{PrefabsAssetDir}/{prefabName}.prefab";
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            return savedPrefab;
        }

        private static bool TryMatchRule(string fileNameWithoutExt, out SlotRule matched)
        {
            for (int i = 0; i < Rules.Length; i++)
            {
                if (fileNameWithoutExt.StartsWith(Rules[i].FilePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    matched = Rules[i];
                    return true;
                }
            }

            matched = default;
            return false;
        }

        private static VisualAssetCatalog EnsureCatalog()
        {
            VisualAssetCatalog catalog = AssetDatabase.LoadAssetAtPath<VisualAssetCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<VisualAssetCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }
            return catalog;
        }

        private static void CopySidecarTextures(string srcDir, string dstDir)
        {
            Directory.CreateDirectory(dstDir);
            string[] exts = { "*.png", "*.jpg", "*.jpeg", "*.tga" };
            for (int e = 0; e < exts.Length; e++)
            {
                string[] files = Directory.GetFiles(srcDir, exts[e], SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    string dst = Path.Combine(dstDir, Path.GetFileName(files[i]));
                    File.Copy(files[i], dst, overwrite: true);
                }
            }
        }

        [MenuItem("FrontierBastion/混元3D/渲染混元精模实机验收图")]
        public static void CaptureVerificationSnapshots()
        {
            string outDir = Path.Combine(
                Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName,
                "ArtRaw",
                "Hunyuan3D",
                "_VerifySnapshots");
            Directory.CreateDirectory(outDir);

            // 诊断日志：打印场景中 Hero_MountedGeneral 的实际 Mesh/Material/Bounds
            GameObject heroGo = GameObject.Find("Hero_MountedGeneral");
            if (heroGo != null)
            {
                MeshRenderer[] mrs = heroGo.GetComponentsInChildren<MeshRenderer>(true);
                MeshFilter[] mfs = heroGo.GetComponentsInChildren<MeshFilter>(true);
                Debug.Log($"[混元3D诊断] Hero pos={heroGo.transform.position}, active={heroGo.activeInHierarchy}, MR count={mrs.Length}, MF count={mfs.Length}");
                for (int i = 0; i < mrs.Length; i++)
                {
                    Material m = mrs[i].sharedMaterial;
                    Mesh mesh = i < mfs.Length ? mfs[i].sharedMesh : null;
                    Debug.Log($"[混元3D诊断] MR[{i}] obj={mrs[i].name}, enabled={mrs[i].enabled}, bounds={mrs[i].bounds}, scale={mrs[i].transform.lossyScale}, mesh={(mesh != null ? $"{mesh.name}(v={mesh.vertexCount},t={mesh.triangles.Length / 3},b={mesh.bounds})" : "NULL")}, mat={(m != null ? $"{m.name}(shader={m.shader.name},inst={m.enableInstancing})" : "NULL")}");
                }
            }

            // 4 合 1 对比诊断：排除 Instancing / Standard Shader / Decimator 问题
            GameObject diagRoot = new GameObject("_TempDiagStage");
            diagRoot.transform.position = new Vector3(128f, 60f, 128f);

            Mesh lodMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{PrefabsAssetDir}/Hero_MountedGeneral_LOD_0.asset");
            GameObject rawFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsAssetDir}/Hero_MountedGeneral.fbx");
            Material pbrMat = AssetDatabase.LoadAssetAtPath<Material>($"{ModelsAssetDir}/Materials/Hero_MountedGeneral/Hero_MountedGeneral_PBR.mat");
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesAssetDir}/Hero_MountedGeneral/texture_pbr_20250901.png");

            Material matNoInst = new Material(Shader.Find("Standard")) { mainTexture = albedo, color = Color.white, enableInstancing = false };
            Material matStylized = new Material(Shader.Find("FrontierBastion/SongYuanStylizedLit")) { enableInstancing = false };
            if (matStylized.HasProperty("_BaseMap")) matStylized.SetTexture("_BaseMap", albedo);
            if (matStylized.HasProperty("_BaseColor")) matStylized.SetColor("_BaseColor", Color.white);
            if (matStylized.HasProperty("_SnowAmount")) matStylized.SetFloat("_SnowAmount", 0.08f);

            SpawnDiagModel(diagRoot.transform, "A_LOD_PBR_Inst", lodMesh, pbrMat, new Vector3(-4.5f, 0f, 0f), 448f);
            SpawnDiagModel(diagRoot.transform, "B_LOD_Std_NoInst", lodMesh, matNoInst, new Vector3(-1.5f, 0f, 0f), 448f);
            SpawnDiagModel(diagRoot.transform, "C_LOD_SongYuan", lodMesh, matStylized, new Vector3(1.5f, 0f, 0f), 448f);
            if (rawFbx != null)
            {
                Mesh rawMesh = rawFbx.GetComponentInChildren<MeshFilter>()?.sharedMesh;
                SpawnDiagModel(diagRoot.transform, "D_RawFBX_SongYuan", rawMesh, matStylized, new Vector3(4.5f, 0f, 0f), 448f);
            }

            RenderCameraToPng(
                new Vector3(128f, 62.5f, 118f),
                new Vector3(128f, 62.0f, 128f),
                Path.Combine(outDir, "verify_diag_4way.png"));

            UnityEngine.Object.DestroyImmediate(matNoInst);
            UnityEngine.Object.DestroyImmediate(matStylized);
            UnityEngine.Object.DestroyImmediate(diagRoot);

            // 1. 骑马主将 + 陌刀方阵近景
            RenderCameraToPng(
                new Vector3(122.5f, 15.2f, 146.5f),
                new Vector3(128.0f, 13.8f, 154.0f),
                Path.Combine(outDir, "verify_hero_and_modao.png"));

            // 2. 北境重甲铁骑近景
            RenderCameraToPng(
                new Vector3(121.0f, 4.2f, 51.0f),
                new Vector3(128.0f, 1.8f, 44.0f),
                Path.Combine(outDir, "verify_cavalry.png"));

            // 3. 顶层城头神臂强弩队近景
            RenderCameraToPng(
                new Vector3(120.5f, 32.5f, 218.0f),
                new Vector3(128.0f, 30.8f, 224.8f),
                Path.Combine(outDir, "verify_crossbow.png"));

            // 4. 对标设计图一：宋代 S 形金秋雪山山谷黄金 3/4 全景（检验石拱桥、旋转水车磨坊、宋式石墙合院、梯田麦浪、蜿蜒长城与雪峰雾谷！）
            RenderCameraToPng(
                new Vector3(114f, 46f, 42f),
                new Vector3(136f, 14f, 144f),
                Path.Combine(outDir, "verify_valley_concept_match.png"));

            // 5. 近景特写：Blender 宋式石拱桥 + 河畔旋转水车磨坊 + 蜿蜒溪流与河岸扫描巨石
            RenderCameraToPng(
                new Vector3(122f, 20f, 74f),
                new Vector3(150f, 7.5f, 114f),
                Path.Combine(outDir, "verify_bridge_and_mill.png"));

            // 6. 中景特写：宋式石墙合院 + 村心石井广场 + 金秋梯田麦浪 + 混交秋林
            RenderCameraToPng(
                new Vector3(92f, 26f, 88f),
                new Vector3(126f, 11f, 138f),
                Path.Combine(outDir, "verify_courtyard_and_terraces.png"));

            Debug.Log($"[混元3D验收] 已输出宋代山谷对标实机高清截图至 {outDir}");
        }

        [MenuItem("FrontierBastion/混元3D/截取PlayMode成品UI实机图")]
        public static void CapturePlayModeSteamUiScreenshot()
        {
            string outDir = Path.Combine(
                Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName,
                "ArtRaw",
                "Hunyuan3D",
                "_VerifySnapshots");
            Directory.CreateDirectory(outDir);
            string path = Path.Combine(outDir, "verify_playmode_steam_ui.png");
            ScreenCapture.CaptureScreenshot(path, 1);
            Debug.Log($"[Steam UI 验收] 已触发 Game View 完整截图 -> {path}");
        }

        private static void SpawnDiagModel(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, float scale)
        {
            if (mesh == null) return;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void RenderCameraToPng(Vector3 camPos, Vector3 lookTarget, string pngPath)
        {
            const int width = 1280;
            const int height = 720;
            GameObject camGo = new GameObject("_TempVerifyCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 600f;
            UniversalAdditionalCameraData ucd = cam.GetUniversalAdditionalCameraData();
            if (ucd != null)
            {
                ucd.renderPostProcessing = true;
                ucd.renderShadows = true;
                ucd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                ucd.antialiasingQuality = AntialiasingQuality.High;
            }
            cam.transform.position = camPos;
            cam.transform.LookAt(lookTarget);

            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            cam.Render();

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            File.WriteAllBytes(pngPath, tex.EncodeToPNG());

            cam.targetTexture = null;
            RenderTexture.active = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        private static void EnsureUnityFolder(string assetPath)
        {
            string full = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
            Directory.CreateDirectory(full);
        }
    }
}
