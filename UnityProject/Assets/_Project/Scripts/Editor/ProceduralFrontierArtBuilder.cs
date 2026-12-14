using System.IO;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 程序化宋元边塞美术资产生成器（零外部素材依赖）：
    /// 1. 雕塑 257x257 真实 Unity Terrain 三层立体雪关峡谷地貌 + 坡度/海拔三层地表混合贴图（朔雪/绝壁花岗岩/夯土关道）
    /// 2. 程序化生成青砖城墙贴图、暗红宋式琉璃瓦贴图与多节圆锥雪松网格（彻底消除积木块感）
    /// 3. 搭建 10 段弧形半圆瓮城、真铁栅千斤闸、重檐飞檐主城楼与火焰粒子烽火台
    /// </summary>
    public static class ProceduralFrontierArtBuilder
    {
        public const string GeneratedArtFolder = "Assets/_Project/GeneratedArt";
        private const float TerrainWorldSize = 256f;
        private const float TerrainMaxHeight = 112f;
        private const float TerrainBaseYOffset = -10f; // 地形 Y=-10，故地形局部高度 10m = 世界 0m

        public struct GeneratedArtPack
        {
            public TerrainData TerrainData;
            public Material SkyboxMat;
            public Material BlueBrickWallMat;
            public Material DarkCliffStoneMat;
            public Material SongRoofMat;
            public Material TimberWoodMat;
            public Material IronGateMat;
            public Material RiverWaterMat;
            public Material PineCanopyMat;
            public Material PineTrunkMat;
            public Material FireGlowMat;
            public Material FlameVolumetricMat;
            public Material BannerBlueMat;
            public Material BannerCrimsonMat;
            public Material BannerTealMat;
            public Material LanternGlowMat;
            public Material PlasterWallMat;
            public Mesh ConeMesh;
            public Mesh PineTrunkMesh;
            public Mesh PineFoliageMesh;
            public Mesh BannerClothMesh;
            public Mesh FlameMesh;
            public Mesh BoulderMesh;
            public Mesh SongCurvedRoofMesh;
            public Mesh SongLanternMesh;
            public Mesh BronzeCauldronMesh;
            public Mesh StoneArchMesh;
        }

        public static GeneratedArtPack EnsureArtPack()
        {
            EnsureFolder(GeneratedArtFolder);

            // 优先加载 2K CC0 写实 PBR 贴图（雪地/崖石/古城石砖/庭院石板/松树皮/宋式青瓦/古木）
            Texture2D snowTex = LoadSharpPbrTexture("PBR/Snow_Albedo.jpg", false) ?? EnsureProceduralTexture("Tex_SnowGround.png", 256, GenerateSnowPixel);
            Texture2D snowNorm = LoadSharpPbrTexture("PBR/Snow_Normal.jpg", true);
            Texture2D rockTex = LoadSharpPbrTexture("PBR/CliffRock_Albedo.jpg", false) ?? EnsureProceduralTexture("Tex_GraniteCliff.png", 256, GenerateRockPixel);
            Texture2D rockNorm = LoadSharpPbrTexture("PBR/CliffRock_Normal.jpg", true);
            Texture2D roadTex = LoadSharpPbrTexture("PBR/CourtyardStone_Albedo.jpg", false) ?? EnsureProceduralTexture("Tex_PackedRoad.png", 256, GenerateRoadPixel);
            Texture2D roadNorm = LoadSharpPbrTexture("PBR/CourtyardStone_Normal.jpg", true);
            Texture2D brickTex = LoadSharpPbrTexture("PBR/FortressBrick_Albedo.jpg", false) ?? EnsureProceduralTexture("Tex_BlueBrick.png", 256, GenerateBlueBrickPixel);
            Texture2D brickNorm = LoadSharpPbrTexture("PBR/FortressBrick_Normal.jpg", true);
            Texture2D barkTex = LoadSharpPbrTexture("PBR/PineBark_Albedo.jpg", false) ?? rockTex;
            Texture2D barkNorm = LoadSharpPbrTexture("PBR/PineBark_Normal.jpg", true) ?? rockNorm;
            Texture2D roofTex = LoadSharpPbrTexture("PBR/SongRoofTile_Albedo.jpg", false) ?? EnsureProceduralTexture("Tex_SongTileRoof.png", 256, GenerateRoofTilePixel);
            Texture2D roofNorm = LoadSharpPbrTexture("PBR/SongRoofTile_Normal.jpg", true);
            Texture2D woodTex = LoadSharpPbrTexture("PBR/TimberWood_Albedo.jpg", false);
            Texture2D woodNorm = LoadSharpPbrTexture("PBR/TimberWood_Normal.jpg", true);

            // 干爽哑光高山粉雪（高海拔雪峰与远山顶冠）
            TerrainLayer snowLayer = EnsureTerrainLayer("Layer_Snow.terrainlayer", snowTex, snowNorm, 20f, 0.0f, 0.03f, 0.42f, new Color(0.92f, 0.95f, 0.99f, 1f));
            // 宋元青黛花岗岩（断崖绝壁与山石）
            TerrainLayer rockLayer = EnsureTerrainLayer("Layer_GraniteRock.terrainlayer", rockTex, rockNorm, 22f, 0.01f, 0.03f, 1.35f, new Color(0.56f, 0.58f, 0.62f, 1f));
            // 温润乡间青石与夯土村道
            TerrainLayer roadLayer = EnsureTerrainLayer("Layer_PackedRoad.terrainlayer", roadTex, roadNorm, 8f, 0.01f, 0.08f, 1.15f, new Color(0.84f, 0.78f, 0.68f, 1f));
            // 金秋山谷草甸土坡（精准对标设计图一：暖橄榄金秋山谷草地，衬托梯田麦浪与古建灰瓦！）
            Texture2D autumnMeadowTex = EnsureProceduralTexture("Tex_AutumnMeadow.png", 256, GenerateAutumnMeadowPixel);
            TerrainLayer meadowLayer = EnsureTerrainLayer("Layer_AutumnMeadow.terrainlayer", autumnMeadowTex, snowNorm, 16f, 0.0f, 0.04f, 0.65f, new Color(0.95f, 0.93f, 0.86f, 1f));

            TerrainData terrainData = BuildThreeTierTerrainData(snowLayer, rockLayer, roadLayer, meadowLayer);
            Mesh coneMesh = EnsureConeMesh("Mesh_PineCone.asset");
            Mesh pineTrunkMesh = ProceduralPineMeshBuilder.EnsureOrganicPineTrunkMesh();
            Mesh pineFoliageMesh = ProceduralPineMeshBuilder.EnsureLayeredSnowPineFoliageMesh();
            Mesh bannerClothMesh = ProceduralPineMeshBuilder.EnsureSubdividedBannerClothMesh();
            Mesh flameMesh = ProceduralPineMeshBuilder.EnsureVolumetricFlameMesh();
            Mesh boulderMesh = ProceduralPineMeshBuilder.EnsureBoulderMesh();
            Mesh songRoofMesh = SongArchitectureMeshBuilder.EnsureSongCurvedRoofMesh();
            Mesh songLanternMesh = SongArchitectureMeshBuilder.EnsureSongLanternMesh();
            Mesh bronzeCauldronMesh = SongArchitectureMeshBuilder.EnsureBronzeCauldronMesh();
            Mesh stoneArchMesh = SongArchitectureMeshBuilder.EnsureStoneArchwayMesh();

            Material pineCanopy = EnsureStylizedMaterial("Mat_SnowPineCanopy.mat", new Color(0.10f, 0.22f, 0.16f), snowTex, snowNorm, new Vector2(1.5f, 1.5f), 0.44f);
            if (pineCanopy.HasProperty("_WindSway")) pineCanopy.SetFloat("_WindSway", 0.68f);
            if (pineCanopy.HasProperty("_WorldUvScale")) pineCanopy.SetFloat("_WorldUvScale", 0f);
            EditorUtility.SetDirty(pineCanopy);

            Material pineTrunk = EnsureStylizedMaterial("Mat_PineTrunk.mat", new Color(0.58f, 0.48f, 0.40f), barkTex, barkNorm, new Vector2(1.5f, 2.5f), 0.12f);
            if (pineTrunk.HasProperty("_WorldUvScale")) pineTrunk.SetFloat("_WorldUvScale", 0f);
            EditorUtility.SetDirty(pineTrunk);

            Texture2D bannerBlueTex = ProceduralPineMeshBuilder.EnsureSongBannerTexture("Tex_Banner_FrontierBlue.png", new Color(0.12f, 0.26f, 0.54f), new Color(0.88f, 0.72f, 0.28f));
            Texture2D bannerRedTex = ProceduralPineMeshBuilder.EnsureSongBannerTexture("Tex_Banner_HordeCrimson.png", new Color(0.56f, 0.10f, 0.09f), new Color(0.84f, 0.68f, 0.30f));
            Texture2D bannerTealTex = ProceduralPineMeshBuilder.EnsureSongBannerTexture("Tex_Banner_CrossbowTeal.png", new Color(0.09f, 0.38f, 0.36f), new Color(0.90f, 0.76f, 0.32f));

            return new GeneratedArtPack
            {
                TerrainData = terrainData,
                SkyboxMat = EnsureCustomShaderMaterial("Mat_NorthernFrontierSky.mat", "FrontierBastion/NorthernFrontierSky"),
                BlueBrickWallMat = EnsureStylizedMaterial("Mat_BlueBrickWall.mat", new Color(0.76f, 0.78f, 0.80f), brickTex, brickNorm, new Vector2(2.5f, 1.8f), 0.08f),
                DarkCliffStoneMat = EnsureStylizedMaterial("Mat_DarkCliffStone.mat", new Color(0.66f, 0.68f, 0.70f), rockTex, rockNorm, new Vector2(3.5f, 2f), 0.18f),
                SongRoofMat = EnsureStylizedMaterial("Mat_SongRoof.mat", new Color(0.46f, 0.50f, 0.54f), roofTex, roofNorm, new Vector2(3f, 2f), 0.05f),
                TimberWoodMat = EnsureStylizedMaterial("Mat_SongTimberWood.mat", new Color(0.50f, 0.34f, 0.22f), woodTex ?? barkTex, woodNorm ?? barkNorm, new Vector2(2f, 2f), 0.03f),
                IronGateMat = EnsureMaterial("Mat_IronPortcullis.mat", new Color(0.16f, 0.17f, 0.20f), null, Vector2.one, 0.65f),
                RiverWaterMat = EnsureRiverIceMaterial("Mat_FrozenRiverWater.mat"),
                PineCanopyMat = pineCanopy,
                PineTrunkMat = pineTrunk,
                FireGlowMat = EnsureUnlitMaterial("Mat_BeaconFireGlow.mat", new Color(4.6f, 1.55f, 0.22f)),
                FlameVolumetricMat = EnsureCustomShaderMaterial("Mat_StylizedBeaconFire.mat", "FrontierBastion/StylizedBeaconFire"),
                BannerBlueMat = EnsureWindBannerMaterial("Mat_Banner_FrontierBlue.mat", bannerBlueTex),
                BannerCrimsonMat = EnsureWindBannerMaterial("Mat_Banner_HordeCrimson.mat", bannerRedTex),
                BannerTealMat = EnsureWindBannerMaterial("Mat_Banner_CrossbowTeal.mat", bannerTealTex),
                LanternGlowMat = EnsureUnlitMaterial("Mat_SongLanternGlow.mat", new Color(3.6f, 0.95f, 0.26f)),
                PlasterWallMat = EnsureStylizedMaterial("Mat_SongPlasterWall.mat", new Color(0.82f, 0.80f, 0.76f), snowTex, snowNorm, new Vector2(2f, 2f), 0.06f),
                ConeMesh = coneMesh,
                PineTrunkMesh = pineTrunkMesh,
                PineFoliageMesh = pineFoliageMesh,
                BannerClothMesh = bannerClothMesh,
                FlameMesh = flameMesh,
                BoulderMesh = boulderMesh,
                SongCurvedRoofMesh = songRoofMesh,
                SongLanternMesh = songLanternMesh,
                BronzeCauldronMesh = bronzeCauldronMesh,
                StoneArchMesh = stoneArchMesh
            };
        }

        private static Texture2D LoadSharpPbrTexture(string relativePath, bool isNormalMap)
        {
            string assetPath = $"{GeneratedArtFolder}/{relativePath}";
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return null;

            bool dirty = false;
            TextureImporterType desiredType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != desiredType) { ti.textureType = desiredType; dirty = true; }
            if (ti.anisoLevel < 16) { ti.anisoLevel = 16; dirty = true; }
            if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (!isNormalMap && Mathf.Abs(ti.mipMapBias - (-0.3f)) > 0.05f) { ti.mipMapBias = -0.3f; dirty = true; }

            if (dirty)
            {
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        public static Terrain CreateSculptedTerrainObject(Transform parent, TerrainData data)
        {
            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "YanmenPass_SculptedTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(0f, TerrainBaseYOffset, 0f);

            Terrain terrain = terrainGo.GetComponent<Terrain>();
            terrain.heightmapPixelError = 3f;
            terrain.drawTreesAndFoliage = false;
            return terrain;
        }

        /// <summary>
        /// S 形蜿蜒山谷溪流中心线（由东北雪山雾谷蜿蜒穿过水车磨坊、宋式石拱桥，流向西南前景）。
        /// </summary>
        public static float EvaluateRiverCenterX(float z)
        {
            float t = Mathf.Clamp01(z / TerrainWorldSize);
            float baseCurve = Mathf.Lerp(116f, 184f, t);
            float meander = Mathf.Sin(t * Mathf.PI * 2.35f + 0.35f) * 14f
                          + Mathf.Sin(t * Mathf.PI * 4.5f - 0.55f) * 4.2f;
            return baseCurve + meander;
        }

        /// <summary>
        /// S 形蜿蜒溪流水面自然落差高程（含水车磨坊旁的清溪跌水台阶）。
        /// </summary>
        public static float EvaluateRiverWaterY(float z)
        {
            float t = Mathf.Clamp01(z / TerrainWorldSize);
            float cascade = SmoothStep(118f, 125f, z) * 1.45f;
            return Mathf.Lerp(0.35f, 11.8f, t * 0.65f + t * t * 0.35f) + cascade;
        }

        /// <summary>
        /// 北侧山脊蜿蜒长城曲线（随山脊走势自然起伏，不再是死板横条！）。
        /// </summary>
        public static float EvaluateGreatWallZ(float x)
        {
            return 216f + Mathf.Sin((x - 128f) * 0.044f) * 12f + Mathf.Cos((x - 128f) * 0.021f) * 4f;
        }

        /// <summary>
        /// 沿两侧山谷坡地与村落外围自然散布 115 棵多树种混交林（翠绿高山冷杉 + 金黄秋桦 + 丹红霜枫），
        /// 精准还原设计图一中层林尽染的宋代北国秋谷盛景！
        /// </summary>
        public static void PopulateSnowPineForest(Transform parent, Terrain terrain, GeneratedArtPack art, VisualAssetCatalog catalog = null, GameObject scannedBoulderPrefab = null)
        {
            GameObject forestRoot = new GameObject("ValleyAutumnAndPineForest");
            forestRoot.transform.SetParent(parent, false);

            System.Random rng = new System.Random(1086);
            int placed = 0;
            int attempts = 0;

            while (placed < 115 && attempts < 1100)
            {
                attempts++;
                float x = (float)(rng.NextDouble() * 234.0 + 11.0);
                float z = (float)(rng.NextDouble() * 230.0 + 10.0);

                float riverX = EvaluateRiverCenterX(z);
                float wallZ = EvaluateGreatWallZ(x);

                // 避开蜿蜒溪流河道、中心宋代合院村落、梯田麦浪、北侧山脊长城与军阵集结广场
                bool inRiver = Mathf.Abs(x - riverX) < 12.5f;
                bool inVillageCore = x > 86f && x < 146f && z > 88f && z < 152f;
                bool inTerracedFields = x > 106f && x < 154f && z > 146f && z < 188f;
                bool inEastFarm = x > 164f && x < 205f && z > 118f && z < 158f;
                bool inGreatWall = Mathf.Abs(z - wallZ) < 12f && x > 48f && x < 210f;
                bool inSouthCavalryCamp = z < 48f && Mathf.Abs(x - 122f) < 24f;
                if (inRiver || inVillageCore || inTerracedFields || inEastFarm || inGreatWall || inSouthCavalryCamp)
                {
                    continue;
                }

                float worldY = terrain.SampleHeight(new Vector3(x, 0f, z)) + TerrainBaseYOffset;
                if (worldY < 0.8f || worldY > 44f)
                {
                    continue;
                }

                float scale = (float)(0.78 + rng.NextDouble() * 0.85);
                float yaw = (float)(rng.NextDouble() * 360.0);
                SpawnPineTree(forestRoot.transform, new Vector3(x, worldY - 0.35f, z), scale, yaw, art, placed, catalog, rng);
                placed++;
            }

            // 沿 S 形蜿蜒河道两岸与悬崖脚下散布 56 块真实扫描 3D 河岸巨石！
            PopulateRiverbankBoulders(forestRoot.transform, terrain, art, scannedBoulderPrefab);
            // 远山雪谷飘浮薄雾（对应设计图一东北山口的轻柔晨雾纵深感）
            SpawnAlpineValleyMist(forestRoot.transform, art);
            // 梯田金黄麦浪 + 村边菜畦！
            BuildTerracedGoldenWheatFields(forestRoot.transform, terrain, art);
        }

        /// <summary>
        /// 生成紧贴 S 形弯曲河床的高细分蜿蜒溪流水面网格（支持冬季结冰与破冰光效！）。
        /// </summary>
        public static GameObject CreateWindingRiverMeshObject(Transform parent, GeneratedArtPack art)
        {
            const int lengthSegs = 96;
            const int widthSegs = 8;
            Mesh mesh = new Mesh { name = "WindingValleyRiverMesh" };

            Vector3[] verts = new Vector3[(lengthSegs + 1) * (widthSegs + 1)];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[lengthSegs * widthSegs * 6];

            for (int iz = 0; iz <= lengthSegs; iz++)
            {
                float t = iz / (float)lengthSegs;
                float z = Mathf.Lerp(2f, 252f, t);
                float cx = EvaluateRiverCenterX(z);
                float waterY = EvaluateRiverWaterY(z);
                // 切线法向确保宽河带始终垂直河道不扭曲
                float cxNext = EvaluateRiverCenterX(Mathf.Min(254f, z + 2f));
                Vector2 dir = new Vector2(cxNext - cx, 2f).normalized;
                Vector2 perp = new Vector2(dir.y, -dir.x);

                float halfWidth = Mathf.Lerp(10.5f, 6.2f, t) + Mathf.Sin(t * 14f) * 1.1f;

                for (int ix = 0; ix <= widthSegs; ix++)
                {
                    float u = ix / (float)widthSegs; // 0..1 横跨河面，边缘自动触发河岸白沫！
                    float off = (u - 0.5f) * 2f * halfWidth;
                    int idx = iz * (widthSegs + 1) + ix;
                    verts[idx] = new Vector3(cx + perp.x * off, waterY, z + perp.y * off);
                    uvs[idx] = new Vector2(u, t * 6.5f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < lengthSegs; iz++)
            {
                for (int ix = 0; ix < widthSegs; ix++)
                {
                    int a = iz * (widthSegs + 1) + ix;
                    int b = a + 1;
                    int c = a + (widthSegs + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string meshPath = $"{GeneratedArtFolder}/Mesh_WindingRiverRibbon.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                existing.Clear();
                existing.vertices = mesh.vertices;
                existing.uv = mesh.uv;
                existing.triangles = mesh.triangles;
                existing.normals = mesh.normals;
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            GameObject go = new GameObject("Tier0_RiverIceSurface");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = art.RiverWaterMat;
            MeshCollider col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.enabled = false;
            return go;
        }

        /// <summary>
        /// 在朝阳缓坡上构建层层叠叠的宋代【金秋梯田麦浪】与河东农田菜畦（精准呼应设计图一中景核心视觉！）。
        /// </summary>
        private static void BuildTerracedGoldenWheatFields(Transform parent, Terrain terrain, GeneratedArtPack art)
        {
            GameObject fieldsRoot = new GameObject("TerracedGoldenWheatFields");
            fieldsRoot.transform.SetParent(parent, false);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Texture2D wheatTex = EnsureProceduralTexture("Tex_GoldenWheatField.png", 128, (x, y, s) =>
            {
                float row = Mathf.Sin((y / (float)s) * Mathf.PI * 22f) * 0.5f + 0.5f;
                float grain = Mathf.PerlinNoise(x * 0.25f, y * 0.25f);
                float v = Mathf.Lerp(0.76f, 1.0f, row * 0.65f + grain * 0.35f);
                return new Color(0.88f * v, 0.68f * v, 0.24f * v, 1f);
            });
            Material wheatMat = EnsureMaterial("Mat_GoldenWheatTerrace.mat", new Color(0.95f, 0.78f, 0.30f), wheatTex, new Vector2(4f, 4f), 0.08f);
            Material vegMat = EnsureMaterial("Mat_GreenGardenRows.mat", new Color(0.32f, 0.46f, 0.22f), wheatTex, new Vector2(5f, 3f), 0.06f);
            Material earthEdgeMat = art.TimberWoodMat;

            // 中北坡 4 层紧贴山坡的金黄梯田台阶（西移避开河岸陡坡，护坎深扎地面零悬空！）
            Vector3[] terraceCenters =
            {
                new Vector3(116f, 0f, 152f),
                new Vector3(119f, 0f, 161f),
                new Vector3(121f, 0f, 170f),
                new Vector3(119f, 0f, 179f),
                new Vector3(186f, 0f, 146f) // 河东向阳坡麦田！
            };
            Vector2[] terraceSizes =
            {
                new Vector2(20f, 6.6f),
                new Vector2(22f, 6.8f),
                new Vector2(21f, 6.6f),
                new Vector2(18f, 6.2f),
                new Vector2(20f, 11.0f)
            };
            float[] terraceYaws = { -8f, -4f, 3f, 7f, -12f };

            wheatMat.SetColor("_BaseColor", new Color(0.84f, 0.68f, 0.28f));

            for (int i = 0; i < terraceCenters.Length; i++)
            {
                Vector3 c = terraceCenters[i];
                float h = terrain.SampleHeight(c) + TerrainBaseYOffset;
                GameObject pad = new GameObject($"GoldenWheatTerrace_{i:D2}");
                pad.transform.SetParent(fieldsRoot.transform, false);
                pad.transform.position = new Vector3(c.x, h - 0.10f, c.z);
                pad.transform.rotation = Quaternion.Euler(0f, terraceYaws[i], 0f);

                // 石土梯田护坎深扎坡体 -1.35m，彻底消除任何边缘悬空！
                CreateMeshBlock(pad.transform, "TerraceRetainingBank", new Vector3(0f, -1.25f, 0f), new Vector3(terraceSizes[i].x + 0.6f, 2.6f, terraceSizes[i].y + 0.6f), Quaternion.identity, art.DarkCliffStoneMat, removeCollider: true);
                CreateMeshBlock(pad.transform, "WheatCropBed", new Vector3(0f, 0.16f, 0f), new Vector3(terraceSizes[i].x, 0.34f, terraceSizes[i].y), Quaternion.identity, wheatMat, removeCollider: true);

                // 麦穗行垄立体起伏条
                int rows = 5;
                for (int r = 0; r < rows; r++)
                {
                    float lz = Mathf.Lerp(-terraceSizes[i].y * 0.38f, terraceSizes[i].y * 0.38f, r / (float)(rows - 1));
                    CreateMeshBlock(pad.transform, $"WheatRow_{r}", new Vector3(0f, 0.42f, lz), new Vector3(terraceSizes[i].x * 0.94f, 0.24f, 0.72f), Quaternion.identity, wheatMat, removeCollider: true);
                }
            }

            // 河东绿意菜畦（呼应设计图一右侧农田条带！）
            Vector3 vegCenter = new Vector3(190f, 0f, 124f);
            float vy = terrain.SampleHeight(vegCenter) + TerrainBaseYOffset;
            GameObject vegPlot = new GameObject("EastBank_VegetableRows");
            vegPlot.transform.SetParent(fieldsRoot.transform, false);
            vegPlot.transform.position = new Vector3(vegCenter.x, vy + 0.15f, vegCenter.z);
            vegPlot.transform.rotation = Quaternion.Euler(0f, -18f, 0f);
            for (int r = -3; r <= 3; r++)
            {
                CreateMeshBlock(vegPlot.transform, $"GardenRidge_{r + 3}", new Vector3(0f, 0.16f, r * 1.9f), new Vector3(16f, 0.42f, 1.05f), Quaternion.identity, vegMat, removeCollider: true);
            }
        }

        private static void SpawnAlpineValleyMist(Transform parent, GeneratedArtPack art)
        {
            GameObject mistGo = new GameObject("VFX_AlpineValleyMist");
            mistGo.transform.SetParent(parent, false);
            mistGo.transform.position = new Vector3(176f, 22f, 212f);

            ParticleSystem ps = mistGo.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.0f);
            m.startSize = new ParticleSystem.MinMaxCurve(16f, 30f);
            m.startColor = new Color(0.76f, 0.82f, 0.90f, 0.10f);
            m.maxParticles = 45;
            m.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 3.5f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(145f, 6f, 48f);
            mistGo.transform.rotation = Quaternion.Euler(0f, 82f, 0f);

            var r = mistGo.GetComponent<ParticleSystemRenderer>();
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (urpPart != null)
            {
                Texture2D softMist = EnsureProceduralTexture("Tex_SoftValleyMist.png", 64, (x, y, size) =>
                {
                    float dx = (x / (float)size - 0.5f) * 2f;
                    float dy = (y / (float)size - 0.5f) * 2f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    return new Color(0.88f, 0.92f, 0.96f, a * 0.45f);
                });
                Material mistMat = AssetDatabase.LoadAssetAtPath<Material>($"{GeneratedArtFolder}/Mat_ValleyMist.mat");
                if (mistMat == null)
                {
                    mistMat = new Material(urpPart);
                    AssetDatabase.CreateAsset(mistMat, $"{GeneratedArtFolder}/Mat_ValleyMist.mat");
                }
                mistMat.shader = urpPart;
                if (mistMat.HasProperty("_BaseMap")) mistMat.SetTexture("_BaseMap", softMist);
                if (mistMat.HasProperty("_BaseColor")) mistMat.SetColor("_BaseColor", new Color(0.84f, 0.88f, 0.95f, 0.16f));
                if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
                mistMat.renderQueue = 3000;
                EditorUtility.SetDirty(mistMat);
                r.sharedMaterial = mistMat;
            }
        }

        private static void PopulateRiverbankBoulders(Transform parent, Terrain terrain, GeneratedArtPack art, GameObject scannedBoulderPrefab)
        {
            if (scannedBoulderPrefab == null && art.BoulderMesh == null) return;
            GameObject rocksRoot = new GameObject("RiverAndCliffBoulders");
            rocksRoot.transform.SetParent(parent, false);

            System.Random rng = new System.Random(7741);
            for (int i = 0; i < 56; i++)
            {
                float z;
                float x;
                if (i < 44)
                {
                    float t = i / 43f;
                    z = Mathf.Lerp(10f, 224f, t) + (float)(rng.NextDouble() - 0.5) * 4f;
                    float riverX = EvaluateRiverCenterX(z);
                    float halfW = Mathf.Lerp(10.8f, 6.8f, z / TerrainWorldSize);
                    float side = (i % 2 == 0) ? -1f : 1f;
                    x = riverX + side * (halfW + 0.5f + (float)rng.NextDouble() * 3.0f);
                    // 避开前景宋式石拱桥桥头与水车磨坊基座
                    if (Mathf.Abs(z - 96f) < 8f || Mathf.Abs(z - 118f) < 7f) continue;
                }
                else
                {
                    // 西北采石场与山麓裸岩巨石
                    x = (i % 2 == 0) ? (56f + (float)rng.NextDouble() * 30f) : (184f + (float)rng.NextDouble() * 32f);
                    z = 148f + (float)rng.NextDouble() * 54f;
                }

                float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + TerrainBaseYOffset;
                GameObject boulder;
                if (scannedBoulderPrefab != null)
                {
                    boulder = (GameObject)PrefabUtility.InstantiatePrefab(scannedBoulderPrefab, rocksRoot.transform);
                    boulder.name = $"ScannedBoulder_{i:D2}";
                    boulder.transform.position = new Vector3(x, y - 0.35f, z);
                    float uni = 1.4f + (float)rng.NextDouble() * 2.2f;
                    boulder.transform.localScale = new Vector3(uni, uni * (0.68f + (float)rng.NextDouble() * 0.42f), uni);
                }
                else
                {
                    boulder = new GameObject($"AlpineBoulder_{i:D2}");
                    boulder.transform.SetParent(rocksRoot.transform, false);
                    boulder.transform.position = new Vector3(x, y - 0.35f, z);
                    float sx = 1.6f + (float)rng.NextDouble() * 2.4f;
                    float sy = 1.0f + (float)rng.NextDouble() * 1.7f;
                    float sz = 1.5f + (float)rng.NextDouble() * 2.3f;
                    boulder.transform.localScale = new Vector3(sx, sy, sz);
                    boulder.AddComponent<MeshFilter>().sharedMesh = art.BoulderMesh;
                    boulder.AddComponent<MeshRenderer>().sharedMaterial = art.DarkCliffStoneMat;
                }

                boulder.transform.rotation = Quaternion.Euler(
                    (float)(rng.NextDouble() * 14.0 - 7.0),
                    (float)(rng.NextDouble() * 360.0),
                    (float)(rng.NextDouble() * 14.0 - 7.0));
            }
        }

        /// <summary>
        /// 搭建扼守北侧上山关道咽喉的弧形青砖瓮城与千斤铁闸（完美避开中景金秋梯田麦浪与村落广场！）。
        /// </summary>
        public static Transform BuildCurvedBarbicanAndGate(Transform parent, GeneratedArtPack art)
        {
            GameObject barbicanRoot = new GameObject("MidTier_CurvedBarbican");
            barbicanRoot.transform.SetParent(parent, false);

            Vector3 arcCenter = new Vector3(126f, 20.5f, 202f);
            float arcRadius = 15f;

            // 沿着朝南的半圆弧线生成 10 段青砖关墙（中央留出 10m 宽千斤铁闸通道）
            int segments = 10;
            for (int i = 0; i <= segments; i++)
            {
                float angleDeg = Mathf.Lerp(-165f, -15f, i / (float)segments);
                if (angleDeg > -110f && angleDeg < -70f)
                {
                    continue;
                }

                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = arcCenter + new Vector3(Mathf.Cos(rad) * arcRadius, 2.8f, Mathf.Sin(rad) * arcRadius);
                Quaternion rot = Quaternion.Euler(0f, -angleDeg, 0f);

                GameObject seg = CreateMeshBlock(barbicanRoot.transform, $"BarbicanArc_{i:D2}", pos, new Vector3(3.2f, 7.6f, 6.2f), rot, art.BlueBrickWallMat);
                CreateMeshBlock(seg.transform, "Merlon", new Vector3(0f, 0.58f, 0f), new Vector3(0.45f, 0.22f, 0.55f), Quaternion.identity, art.DarkCliffStoneMat, removeCollider: true);
            }

            // 关道石券拱门 + 宋式飞檐门亭 + 宫灯战旗
            float gateZ = arcCenter.z - arcRadius + 0.8f;
            float baseY = arcCenter.y;
            CreateMeshBlock(barbicanRoot.transform, "BarbicanGatePillar_L", new Vector3(119.5f, baseY + 3.8f, gateZ), new Vector3(3.6f, 8.6f, 4.6f), Quaternion.identity, art.BlueBrickWallMat);
            CreateMeshBlock(barbicanRoot.transform, "BarbicanGatePillar_R", new Vector3(132.5f, baseY + 3.8f, gateZ), new Vector3(3.6f, 8.6f, 4.6f), Quaternion.identity, art.BlueBrickWallMat);
            SpawnCustomMesh(barbicanRoot.transform, "BarbicanGateArch", art.StoneArchMesh, art.BlueBrickWallMat, new Vector3(126f, baseY - 0.5f, gateZ), new Vector3(14.5f, 8.8f, 4.8f), Quaternion.identity);
            SpawnCustomMesh(barbicanRoot.transform, "BarbicanGateCurvedRoof", art.SongCurvedRoofMesh, art.SongRoofMat, new Vector3(126f, baseY + 8.0f, gateZ), new Vector3(20.5f, 3.8f, 8.4f), Quaternion.identity);

            SpawnSongLantern(barbicanRoot.transform, "BarbicanLantern_L", new Vector3(120.5f, baseY + 6.4f, gateZ - 2.6f), art, 0.85f, 14f, 1.0f);
            SpawnSongLantern(barbicanRoot.transform, "BarbicanLantern_R", new Vector3(131.5f, baseY + 6.4f, gateZ - 2.6f), art, 0.85f, 14f, 1.0f);
            SpawnMonumentBanner(barbicanRoot.transform, "BarbicanFlag_L", new Vector3(119.2f, baseY + 8.0f, gateZ), art.BannerBlueMat, art, 1.35f);
            SpawnMonumentBanner(barbicanRoot.transform, "BarbicanFlag_R", new Vector3(132.8f, baseY + 8.0f, gateZ), art.BannerBlueMat, art, 1.35f);

            // 真实竖向铁栅栏构成的千斤铁闸
            GameObject gateRoot = new GameObject("BarbicanIronGate");
            gateRoot.transform.SetParent(barbicanRoot.transform, false);
            gateRoot.transform.position = new Vector3(126f, baseY + 3.2f, gateZ);

            // 碰撞阻挡体 + 横梁 + 7 根粗重铁柱
            BoxCollider gateCol = gateRoot.AddComponent<BoxCollider>();
            gateCol.size = new Vector3(11.5f, 7.2f, 1.2f);
            CreateMeshBlock(gateRoot.transform, "CrossBar_Top", new Vector3(0f, 2.8f, 0f), new Vector3(11.4f, 0.65f, 0.7f), Quaternion.identity, art.IronGateMat, removeCollider: true);
            CreateMeshBlock(gateRoot.transform, "CrossBar_Mid", new Vector3(0f, 0f, 0f), new Vector3(11.4f, 0.55f, 0.65f), Quaternion.identity, art.IronGateMat, removeCollider: true);
            CreateMeshBlock(gateRoot.transform, "CrossBar_Bot", new Vector3(0f, -2.8f, 0f), new Vector3(11.4f, 0.65f, 0.7f), Quaternion.identity, art.IronGateMat, removeCollider: true);
            for (int b = -3; b <= 3; b++)
            {
                CreateMeshBlock(gateRoot.transform, $"IronBar_{b + 3}", new Vector3(b * 1.65f, 0f, 0f), new Vector3(0.42f, 7.0f, 0.42f), Quaternion.identity, art.IronGateMat, removeCollider: true);
            }

            return gateRoot.transform;
        }

        /// <summary>
        /// 搭建沿北侧山脊自然蜿蜒起伏的绝壁长城（26 段顺山势曲线城垣 + 宋式重檐主关城楼 + 东西敌台烽火楼）。
        /// </summary>
        public static Transform BuildTopGreatWallAndGatehouse(Transform parent, GeneratedArtPack art, VisualAssetCatalog catalog = null, Terrain terrain = null)
        {
            GameObject wallRoot = new GameObject("TopTier_GreatWallFortress");
            wallRoot.transform.SetParent(parent, false);

            // 沿北侧山脊自然蜿蜒的 26 段青砖长城（每段精准贴合山脊海拔与走向切线！）
            const int segCount = 26;
            float startX = 44f;
            float endX = 218f;
            for (int i = 0; i < segCount; i++)
            {
                float x0 = Mathf.Lerp(startX, endX, i / (float)segCount);
                float x1 = Mathf.Lerp(startX, endX, (i + 1) / (float)segCount);
                float xm = (x0 + x1) * 0.5f;
                float z0 = EvaluateGreatWallZ(x0);
                float z1 = EvaluateGreatWallZ(x1);
                float zm = (z0 + z1) * 0.5f;

                // 避开东北溪流峡谷水面缺口，让雪山河流从长城山口穿流而下！
                float riverXAtWall = EvaluateRiverCenterX(zm);
                if (Mathf.Abs(xm - riverXAtWall) < 10.5f) continue;

                float y0 = terrain != null ? terrain.SampleHeight(new Vector3(x0, 0f, z0)) + TerrainBaseYOffset : 28f;
                float y1 = terrain != null ? terrain.SampleHeight(new Vector3(x1, 0f, z1)) + TerrainBaseYOffset : 28f;
                float ym = (y0 + y1) * 0.5f;

                Vector3 delta = new Vector3(x1 - x0, y1 - y0, z1 - z0);
                float segLen = delta.magnitude + 1.2f;
                Quaternion rot = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z).normalized) * Quaternion.Euler(0f, -90f, 0f);
                float pitch = -Mathf.Atan2(delta.y, Mathf.Max(0.1f, new Vector2(delta.x, delta.z).magnitude)) * Mathf.Rad2Deg;
                rot = rot * Quaternion.Euler(0f, 0f, pitch * 0.65f);

                GameObject wallSeg = CreateMeshBlock(
                    wallRoot.transform,
                    $"GreatWall_RidgeSeg_{i:D2}",
                    new Vector3(xm, ym + 1.2f, zm),
                    new Vector3(segLen, 9.2f, 5.2f),
                    rot,
                    art.BlueBrickWallMat);

                // 垛口女墙（挂在城段子物体下自动跟随倾斜起伏！）
                CreateMeshBlock(wallSeg.transform, "MerlonL", new Vector3(-0.24f, 0.57f, -0.38f), new Vector3(0.32f, 0.20f, 0.22f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
                CreateMeshBlock(wallSeg.transform, "MerlonR", new Vector3(0.24f, 0.57f, -0.38f), new Vector3(0.32f, 0.20f, 0.22f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
            }

            // 中央山脊雄关主城楼（Blender 宋式重檐城楼精模，矗立于主峰垭口！）
            float gateZ = EvaluateGreatWallZ(126f);
            float gateY = terrain != null ? terrain.SampleHeight(new Vector3(126f, 0f, gateZ)) + TerrainBaseYOffset : 28f;
            GameObject towerRoot;
            if (catalog != null && catalog.songGatehousePrefab != null)
            {
                towerRoot = (GameObject)PrefabUtility.InstantiatePrefab(catalog.songGatehousePrefab, wallRoot.transform);
                towerRoot.name = "Tier2_MainGateTower";
                towerRoot.transform.position = new Vector3(126f, gateY - 1.2f, gateZ + 1.5f);
            }
            else
            {
                towerRoot = new GameObject("Tier2_MainGateTower");
                towerRoot.transform.SetParent(wallRoot.transform, false);
                towerRoot.transform.position = new Vector3(126f, gateY - 1.0f, gateZ + 1.5f);
                CreateMeshBlock(towerRoot.transform, "Gatehouse_Base", new Vector3(0f, 3.6f, 0f), new Vector3(26f, 7.6f, 14f), Quaternion.identity, art.BlueBrickWallMat);
                SpawnCustomMesh(towerRoot.transform, "Gatehouse_CurvedRoof1", art.SongCurvedRoofMesh, art.SongRoofMat, new Vector3(0f, 11.5f, 0f), new Vector3(30f, 4.4f, 17f), Quaternion.identity);
            }

            AddWarmLight(towerRoot.transform, new Vector3(0f, 11f, -9f), new Color(1f, 0.62f, 0.24f), 28f, 1.5f);

            // 东西两侧山脊敌楼（使用 Blender 望楼亭或烽火台雄踞山巅，复刻设计图一远景长城双敌楼剪影！）
            float westZ = EvaluateGreatWallZ(78f);
            float westY = terrain != null ? terrain.SampleHeight(new Vector3(78f, 0f, westZ)) + TerrainBaseYOffset : 30f;
            CreateBeaconTower(wallRoot.transform, "BeaconTower_West", new Vector3(78f, westY - 1.2f, westZ), art);

            float eastZ = EvaluateGreatWallZ(154f);
            float eastY = terrain != null ? terrain.SampleHeight(new Vector3(154f, 0f, eastZ)) + TerrainBaseYOffset : 27f;
            CreateBeaconTower(wallRoot.transform, "BeaconTower_MidEast", new Vector3(154f, eastY - 1.5f, eastZ), art);

            float farEastZ = EvaluateGreatWallZ(204f);
            float farEastY = terrain != null ? terrain.SampleHeight(new Vector3(204f, 0f, farEastZ)) + TerrainBaseYOffset : 34f;
            CreateBeaconTower(wallRoot.transform, "BeaconTower_EastRidge", new Vector3(204f, farEastY - 1.5f, farEastZ), art);

            return towerRoot.transform;
        }

        /// <summary>
        /// 在 S 形蜿蜒溪流与宋代村落中落位 Blender 精雕地标：
        /// 1. 宋式石拱桥（横跨前景溪流，自动对齐河道法向）
        /// 2. 河畔旋转水车磨坊（木水车半浸清溪持续转动 + 跌水白沫溅花）
        /// 3. 三座带石砌矮围墙与门楼的宋式合院民居（附炊烟袅袅）
        /// </summary>
        public static void PopulateSongValleyLandmarks(Transform parent, Terrain terrain, GeneratedArtPack art, VisualAssetCatalog catalog)
        {
            if (catalog == null) return;
            GameObject landmarksRoot = new GameObject("SongValley_BlenderLandmarks");
            landmarksRoot.transform.SetParent(parent, false);

            // 1) 宋式石拱桥（横跨前景蜿蜒清溪 z = 96）
            if (catalog.stoneArchBridgePrefab != null)
            {
                float bz = 96f;
                float bx = EvaluateRiverCenterX(bz);
                float waterY = EvaluateRiverWaterY(bz);
                float nextX = EvaluateRiverCenterX(bz + 4f);
                float riverAngle = Mathf.Atan2(nextX - bx, 4f) * Mathf.Rad2Deg;

                GameObject bridge = (GameObject)PrefabUtility.InstantiatePrefab(catalog.stoneArchBridgePrefab, landmarksRoot.transform);
                bridge.name = "Landmark_SongStoneArchBridge";
                bridge.transform.position = new Vector3(bx, waterY + 1.05f, bz);
                bridge.transform.rotation = Quaternion.Euler(0f, riverAngle, 0f);
                bridge.transform.localScale = new Vector3(1.52f, 1.25f, 1.32f);
            }

            // 2) 河畔旋转水车磨坊（坐落于中游溪畔 z = 122 西岸，大木水车面向东侧正对河道激流旋转！）
            if (catalog.waterwheelMillPrefab != null)
            {
                float mz = 122f;
                float riverX = EvaluateRiverCenterX(mz);
                float waterY = EvaluateRiverWaterY(mz);
                float mx = riverX - 8.2f;
                GameObject mill = (GameObject)PrefabUtility.InstantiatePrefab(catalog.waterwheelMillPrefab, landmarksRoot.transform);
                mill.name = "Landmark_SongWaterwheelMill";
                mill.transform.position = new Vector3(mx, waterY - 0.15f, mz);
                // 旋转 172° 让水车从西岸伸入东侧清溪水面，房门面向村心广场！
                mill.transform.rotation = Quaternion.Euler(0f, 172f, 0f);
                mill.transform.localScale = Vector3.one * 1.15f;

                SpawnMillWaterSplash(mill.transform, new Vector3(-4.2f, 1.1f, 0f), art);
                SpawnChimneySmoke(mill.transform, new Vector3(2.1f, 7.6f, -1.6f), art);
            }

            // 3) 四座宋式石墙合院民居（严格直立贴地，还原设计图一错落有致的青瓦石围墙院落群！）
            if (catalog.courtyardHousePrefab != null)
            {
                Vector3[] houseSpots =
                {
                    new Vector3(96f, 0f, 96f),    // 前景西南角石围墙合院（对应设计图一左下角院落！）
                    new Vector3(102f, 0f, 128f),  // 村落中心广场大合院
                    new Vector3(186f, 0f, 102f),  // 河东铁匠/农舍小合院（对应设计图一右下角院落！）
                    new Vector3(106f, 0f, 166f)   // 梯田西侧坡脚农庄
                };
                float[] houseYaws = { 24f, -16f, -35f, 12f };
                float[] houseScales = { 1.24f, 1.20f, 1.12f, 1.04f };

                for (int i = 0; i < houseSpots.Length; i++)
                {
                    Vector3 p = houseSpots[i];
                    float y = terrain.SampleHeight(p) + TerrainBaseYOffset;
                    GameObject house = (GameObject)PrefabUtility.InstantiatePrefab(catalog.courtyardHousePrefab, landmarksRoot.transform);
                    house.name = $"Landmark_SongCourtyardHouse_{i:D2}";
                    house.transform.position = new Vector3(p.x, y + 0.10f, p.z);
                    house.transform.rotation = Quaternion.Euler(0f, houseYaws[i], 0f);
                    house.transform.localScale = Vector3.one * houseScales[i];

                    if (i < 3)
                    {
                        SpawnChimneySmoke(house.transform, new Vector3(-2.6f, 6.0f, -3.2f), art);
                    }
                }
            }

            // 4) 远景雪山雾谷背景三主峰（彻底封闭东北地平线缺口，营造设计图一远山雪峰天际线纵深感！）
            SpawnDistantSnowPeakBackdrop(landmarksRoot.transform, art);
        }

        private static void SpawnDistantSnowPeakBackdrop(Transform parent, GeneratedArtPack art)
        {
            GameObject peaksRoot = new GameObject("DistantAlpineSnowPeaks");
            peaksRoot.transform.SetParent(parent, false);

            // 使用真实凹凸岩体网格 + 青灰远山薄雾材质（告别平滑亮白圆锥！），自然衔接地平线雪峰雾谷
            Material peakMat = EnsureStylizedMaterial("Mat_DistantSnowPeak.mat", new Color(0.50f, 0.56f, 0.64f), art.DarkCliffStoneMat != null ? art.DarkCliffStoneMat.GetTexture("_BaseMap") as Texture2D : null, null, new Vector2(4f, 4f), 0.34f);
            if (peakMat.HasProperty("_WorldUvScale")) peakMat.SetFloat("_WorldUvScale", 0.04f);
            EditorUtility.SetDirty(peakMat);

            Vector3[] positions =
            {
                new Vector3(145f, 18f, 305f),
                new Vector3(205f, 24f, 325f),
                new Vector3(255f, 16f, 300f),
                new Vector3(178f, 14f, 286f)
            };
            Vector3[] scales =
            {
                new Vector3(95f, 68f, 75f),
                new Vector3(120f, 82f, 85f),
                new Vector3(98f, 64f, 74f),
                new Vector3(76f, 48f, 60f)
            };
            float[] yaws = { 22f, -34f, 48f, 15f };

            Mesh rockyMesh = art.BoulderMesh != null ? art.BoulderMesh : art.ConeMesh;
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject peak = new GameObject($"DistantSnowPeak_{i:D2}");
                peak.transform.SetParent(peaksRoot.transform, false);
                peak.transform.position = positions[i];
                peak.transform.rotation = Quaternion.Euler(0f, yaws[i], 0f);
                peak.transform.localScale = scales[i];
                peak.AddComponent<MeshFilter>().sharedMesh = rockyMesh;
                MeshRenderer mr = peak.AddComponent<MeshRenderer>();
                mr.sharedMaterial = peakMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void SpawnChimneySmoke(Transform parent, Vector3 localPos, GeneratedArtPack art)
        {
            GameObject smokeGo = new GameObject("ChimneyCookingSmoke");
            smokeGo.transform.SetParent(parent, false);
            smokeGo.transform.localPosition = localPos;
            smokeGo.transform.localRotation = Quaternion.Euler(-80f, 28f, 0f);
            ParticleSystem ps = smokeGo.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            m.startColor = new Color(0.92f, 0.94f, 0.96f, 0.28f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 28;
            var em = ps.emission;
            em.rateOverTime = 4.5f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 2.6f));
            var r = smokeGo.GetComponent<ParticleSystemRenderer>();
            Material mistMat = AssetDatabase.LoadAssetAtPath<Material>($"{GeneratedArtFolder}/Mat_ValleyMist.mat");
            if (mistMat != null) r.sharedMaterial = mistMat;
        }

        private static void SpawnMillWaterSplash(Transform parent, Vector3 localPos, GeneratedArtPack art)
        {
            GameObject splashGo = new GameObject("WaterwheelSplashFoam");
            splashGo.transform.SetParent(parent, false);
            splashGo.transform.localPosition = localPos;
            ParticleSystem ps = splashGo.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            m.startColor = new Color(0.94f, 0.98f, 1.0f, 0.42f);
            m.gravityModifier = 0.45f;
            m.maxParticles = 32;
            var em = ps.emission;
            em.rateOverTime = 16f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.85f;
            var r = splashGo.GetComponent<ParticleSystemRenderer>();
            Material mistMat = AssetDatabase.LoadAssetAtPath<Material>($"{GeneratedArtFolder}/Mat_ValleyMist.mat");
            if (mistMat != null) r.sharedMaterial = mistMat;
        }

        private static TerrainData BuildThreeTierTerrainData(TerrainLayer snowLayer, TerrainLayer rockLayer, TerrainLayer roadLayer, TerrainLayer meadowLayer)
        {
            string assetPath = $"{GeneratedArtFolder}/YanmenPass_TerrainData.asset";
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            const int res = 513;
            data.heightmapResolution = res;
            data.alphamapResolution = 512;
            data.size = new Vector3(TerrainWorldSize, TerrainMaxHeight, TerrainWorldSize);
            data.terrainLayers = new[] { snowLayer, rockLayer, roadLayer, meadowLayer };

            float[,] heights = new float[res, res];
            for (int iz = 0; iz < res; iz++)
            {
                float worldZ = (iz / (float)(res - 1)) * TerrainWorldSize;
                for (int ix = 0; ix < res; ix++)
                {
                    float worldX = (ix / (float)(res - 1)) * TerrainWorldSize;
                    float worldY = EvaluatePassElevationWorldY(worldX, worldZ);
                    float localH = Mathf.Clamp(worldY - TerrainBaseYOffset, 0f, TerrainMaxHeight);
                    heights[iz, ix] = localH / TerrainMaxHeight;
                }
            }

            data.SetHeights(0, 0, heights);

            // 4 层金秋雪山复合地表混合（高海拔雪峰 / 陡峭青岩 / 蜿蜒石板乡道 / 温暖金秋山谷草甸！）
            int alphaRes = data.alphamapResolution;
            float[,,] alphaMap = new float[alphaRes, alphaRes, 4];
            for (int iz = 0; iz < alphaRes; iz++)
            {
                float normZ = iz / (float)(alphaRes - 1);
                float worldZ = normZ * TerrainWorldSize;
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    float normX = ix / (float)(alphaRes - 1);
                    float worldX = normX * TerrainWorldSize;

                    float steepness = data.GetSteepness(normX, normZ);
                    float worldY = data.GetInterpolatedHeight(normX, normZ) + TerrainBaseYOffset;

                    // 1) 陡峭山壁与溪流河床裸露灰青岩石
                    float riverDist = Mathf.Abs(worldX - EvaluateRiverCenterX(worldZ));
                    float riverBedRock = (1f - SmoothStep(7f, 13f, riverDist)) * 0.72f;
                    float steepRock = Mathf.Clamp01((steepness - 25f) / 18f);
                    float rockWeight = Mathf.Clamp01(Mathf.Max(steepRock, riverBedRock));

                    // 2) 高海拔雪山峰顶（> 36m 渐覆高寒白雪，打造设计图一远山雪峰天际线！）
                    float snowLineNoise = (Mathf.PerlinNoise(worldX * 0.045f, worldZ * 0.045f) - 0.5f) * 8f;
                    float alpineSnow = SmoothStep(34f, 52f, worldY + snowLineNoise) * (1f - SmoothStep(48f, 68f, steepness));
                    float snowWeight = Mathf.Clamp01(alpineSnow);

                    // 3) 蜿蜒穿村的青石板乡道（连接石拱桥 -> 村心水井广场 -> 梯田山路 -> 关口！）
                    float roadNoise = (Mathf.PerlinNoise(worldX * 0.09f + 4.2f, worldZ * 0.09f + 8.1f) - 0.5f) * 5.2f;
                    float laneCenterX = 122f + Mathf.Sin((worldZ - 95f) * 0.045f) * 14f;
                    float laneDist = Mathf.Abs(worldX - laneCenterX) + roadNoise * 0.4f;
                    float laneMask = (1f - SmoothStep(4.2f, 9.0f, laneDist)) * SmoothStep(64f, 82f, worldZ) * (1f - SmoothStep(206f, 224f, worldZ));

                    // 石拱桥引道（东西向跨桥连接村心与河东院落）
                    float bridgeApproach = (1f - SmoothStep(4.5f, 10.5f, Mathf.Abs(worldZ - 96f) + roadNoise * 0.35f))
                                         * SmoothStep(96f, 110f, worldX) * (1f - SmoothStep(176f, 192f, worldX));

                    // 村心古井集市石板小广场
                    float plazaDist = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(122f, 122f)) + roadNoise * 0.6f;
                    float plazaMask = 1f - SmoothStep(11f, 22f, plazaDist);

                    float roadWeight = Mathf.Clamp01(Mathf.Max(Mathf.Max(laneMask, bridgeApproach), plazaMask) * 0.86f * (1f - rockWeight * 0.65f));

                    // 4) 金秋山谷草甸（占据低中海拔缓坡主视觉，让村庄与梯田温暖自然！）
                    float meadowWeight = Mathf.Max(0.05f, 1f - snowWeight - rockWeight - roadWeight);
                    float sum = snowWeight + rockWeight + roadWeight + meadowWeight;

                    alphaMap[iz, ix, 0] = snowWeight / sum;
                    alphaMap[iz, ix, 1] = rockWeight / sum;
                    alphaMap[iz, ix, 2] = roadWeight / sum;
                    alphaMap[iz, ix, 3] = meadowWeight / sum;
                }
            }

            data.SetAlphamaps(0, 0, alphaMap);
            EditorUtility.SetDirty(data);
            return data;
        }

        /// <summary>
        /// 宋元山谷有机地貌高程函数（对标设计图一：S形蜿蜒河谷 + 阶梯金秋村落 + 北坡梯田 + 蜿蜒长城山脊 + 远景巍峨雪峰！）。
        /// </summary>
        private static float EvaluatePassElevationWorldY(float x, float z)
        {
            float tZ = Mathf.Clamp01(z / TerrainWorldSize);

            // 1) 山谷整体由西南低谷向东北山脊自然抬升（保留三层高低差战术优势：前景 4m -> 村落 8~13m -> 北山脊长城 26~34m）
            float valleyRise = Mathf.Lerp(3.2f, 14.5f, SmoothStep(18f, 165f, z));
            float ridgeRise = SmoothStep(178f, 226f, z) * 16.5f;
            float baseY = valleyRise + ridgeRise;

            // 2) 中北朝阳坡【四级柔和梯田台阶】（x: 108..150, z: 146..184）
            if (x > 102f && x < 156f && z > 142f && z < 188f)
            {
                float tx = 1f - SmoothStep(16f, 27f, Mathf.Abs(x - 129f));
                float tz = SmoothStep(142f, 150f, z) * (1f - SmoothStep(180f, 188f, z));
                float stepVal = Mathf.Floor((z - 144f) / 9f) * 1.45f;
                baseY = Mathf.Lerp(baseY, 10.5f + stepVal, tx * tz * 0.72f);
            }

            // 3) 村落中心平缓台地（确保宋式合院、水井与医馆平稳贴地！）
            float villageFlat = (1f - SmoothStep(20f, 34f, Vector2.Distance(new Vector2(x, z), new Vector2(114f, 122f))));
            baseY = Mathf.Lerp(baseY, 8.6f, villageFlat * 0.85f);

            // 4) 两侧巍峨连绵群山与远景刀削雪峰（Ridged Multifractal 尖峭山脊！）
            float westMount = 1f - SmoothStep(12f, 78f, x);
            float eastMount = SmoothStep(192f, 248f, x);
            float northBackPeaks = SmoothStep(224f, 254f, z);

            float n1 = Mathf.PerlinNoise(x * 0.022f + 11.3f, z * 0.022f + 5.7f);
            float n2 = Mathf.PerlinNoise(x * 0.058f + 43.1f, z * 0.058f + 19.2f);
            float n3 = Mathf.PerlinNoise(x * 0.135f + 77.7f, z * 0.135f + 29.4f);
            float r1 = 1f - Mathf.Abs(n1 * 2f - 1f);
            float r2 = 1f - Mathf.Abs(n2 * 2f - 1f);
            float r3 = 1f - Mathf.Abs(n3 * 2f - 1f);
            float ridge = (r1 * r1) * 0.62f + (r2 * r2) * 0.28f + r3 * 0.10f;

            float sideMountainH = Mathf.Max(westMount, eastMount) * (20f + ridge * 58f);
            // 东北远山形成极具纵深感的 V 形雪山雾谷开口（让溪流从远方雪峰之间流出来！）
            float gorgeNotch = 1f - SmoothStep(8f, 36f, Mathf.Abs(x - EvaluateRiverCenterX(244f)));
            float backPeakH = northBackPeaks * (24f + ridge * 64f) * (1f - gorgeNotch * 0.72f);

            float y = baseY + sideMountainH + backPeakH;

            // 5) S 形蜿蜒河床深挖（精准贴合 EvaluateRiverCenterX & EvaluateRiverWaterY，确保溪水嵌于岸坡之中！）
            float riverX = EvaluateRiverCenterX(z);
            float riverDist = Mathf.Abs(x - riverX);
            float halfW = Mathf.Lerp(10.5f, 6.2f, tZ);
            float riverMask = 1f - SmoothStep(halfW * 0.72f, halfW + 9.5f, riverDist);
            float targetBedY = EvaluateRiverWaterY(z) - 2.4f;
            y = Mathf.Lerp(y, targetBedY, riverMask);

            // 6) 自然微起伏
            float micro = (Mathf.PerlinNoise(x * 0.08f, z * 0.08f) - 0.5f) * 1.4f * (1f - villageFlat) * (1f - riverMask);
            return y + micro;
        }

        private static void SpawnPineTree(Transform parent, Vector3 pos, float scale, float yawDeg, GeneratedArtPack art, int idx, VisualAssetCatalog catalog = null, System.Random rng = null)
        {
            GameObject prefabToUse = null;
            if (catalog != null)
            {
                double pick = rng != null ? rng.NextDouble() : ((idx * 37) % 100) / 100.0;
                if (pick < 0.54 || (catalog.autumnGoldenTreePrefab == null && catalog.autumnCrimsonTreePrefab == null))
                    prefabToUse = catalog.snowPineTreePrefab;
                else if (pick < 0.82 && catalog.autumnGoldenTreePrefab != null)
                    prefabToUse = catalog.autumnGoldenTreePrefab;
                else if (catalog.autumnCrimsonTreePrefab != null)
                    prefabToUse = catalog.autumnCrimsonTreePrefab;
                else
                    prefabToUse = catalog.snowPineTreePrefab;
            }

            GameObject tree;
            if (prefabToUse != null)
            {
                tree = (GameObject)PrefabUtility.InstantiatePrefab(prefabToUse, parent);
                tree.name = $"ValleyTree_{idx:D3}";
                tree.transform.position = pos;
                tree.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                tree.transform.localScale = Vector3.one * scale;
                if (tree.GetComponent<InteractableTree>() == null) tree.AddComponent<InteractableTree>();
                if (tree.GetComponent<Collider>() == null)
                {
                    CapsuleCollider customCol = tree.AddComponent<CapsuleCollider>();
                    customCol.center = new Vector3(0f, 4.2f, 0f);
                    customCol.radius = 1.85f;
                    customCol.height = 8.5f;
                }
                return;
            }

            tree = new GameObject($"SnowPine_{idx:D2}");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(
                Mathf.Sin(idx * 1.7f) * 3.5f,
                yawDeg,
                Mathf.Cos(idx * 2.3f) * 3.5f);
            tree.transform.localScale = Vector3.one * scale;

            // 赋予可逐棵砍伐交互组件与拾取碰撞体
            tree.AddComponent<InteractableTree>();
            CapsuleCollider hitCol = tree.AddComponent<CapsuleCollider>();
            hitCol.center = new Vector3(0f, 4.4f, 0f);
            hitCol.radius = 1.9f;
            hitCol.height = 8.8f;

            // 虬曲树皮主干 + 46 簇垂枝覆雪松针（彻底告别几何圆锥树！）
            GameObject trunk = new GameObject("OrganicTrunk");
            trunk.transform.SetParent(tree.transform, false);
            trunk.AddComponent<MeshFilter>().sharedMesh = art.PineTrunkMesh;
            trunk.AddComponent<MeshRenderer>().sharedMaterial = art.PineTrunkMat;

            GameObject foliage = new GameObject("LayeredSnowBoughs");
            foliage.transform.SetParent(tree.transform, false);
            foliage.AddComponent<MeshFilter>().sharedMesh = art.PineFoliageMesh;
            foliage.AddComponent<MeshRenderer>().sharedMaterial = art.PineCanopyMat;
        }

        private static void CreateBeaconTower(Transform parent, string name, Vector3 basePos, GeneratedArtPack art)
        {
            GameObject tower = new GameObject(name);
            tower.transform.SetParent(parent, false);
            tower.transform.position = basePos;

            CreateMeshBlock(tower.transform, "Body", new Vector3(0f, 5f, 0f), new Vector3(11f, 10f, 11f), Quaternion.identity, art.BlueBrickWallMat);
            CreateMeshBlock(tower.transform, "Crown", new Vector3(0f, 10.6f, 0f), new Vector3(12.6f, 1.4f, 12.6f), Quaternion.identity, art.DarkCliffStoneMat, removeCollider: true);
            SpawnCustomMesh(tower.transform, "BronzeFireCauldron", art.BronzeCauldronMesh, art.IronGateMat, new Vector3(0f, 11.3f, 0f), new Vector3(3.4f, 1.65f, 3.4f), Quaternion.identity);

            // 炭火灰烬底床 + 360°体积跳动火焰 + 飞溅火星 + 飘散浓烟 + 摇曳暖光（彻底消灭大黄球！）
            BuildRealFireEffect(tower.transform, new Vector3(0f, 12.75f, 0f), 1.45f, art, 34f, 2.8f);
        }

        /// <summary>
        /// 为中层关厢搭建 2K PBR 精雕宋元民生建筑 Prefab（全套飞檐翘角瓦顶 + 青铜火鼎 + 六角宫灯 + 2K 石砖古木）
        /// 并绑定至 VisualAssetCatalog 中尚未放置混元模型的槽位，让开局建筑和玩家新建建筑都达到 Steam 成品级！
        /// </summary>
        public static void EnsureSongCivilBuildingPrefabs(GeneratedArtPack art, VisualAssetCatalog catalog)
        {
            if (catalog == null) return;
            string dir = $"{GeneratedArtFolder}/SongBuildingPrefabs";
            EnsureFolder(dir);

            if (catalog.warmthBrazierPrefab == null || AssetDatabase.GetAssetPath(catalog.warmthBrazierPrefab).StartsWith(dir))
                catalog.warmthBrazierPrefab = SaveSongBuildingPrefab($"{dir}/Song_WarmthBrazier.prefab", root =>
                {
                    CreateMeshBlock(root.transform, "StonePlinth", new Vector3(0f, 0.25f, 0f), new Vector3(3.2f, 0.5f, 3.2f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
                    SpawnCustomMesh(root.transform, "BronzeCauldron", art.BronzeCauldronMesh, art.IronGateMat, new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 1.25f, 2.2f), Quaternion.identity);
                    BuildRealFireEffect(root.transform, new Vector3(0f, 1.52f, 0f), 0.78f, art, 24f, 2.6f);
                });

            if (catalog.deepStoneWellPrefab == null || AssetDatabase.GetAssetPath(catalog.deepStoneWellPrefab).StartsWith(dir))
                catalog.deepStoneWellPrefab = SaveSongBuildingPrefab($"{dir}/Song_DeepStoneWell.prefab", root =>
                {
                    CreateMeshBlock(root.transform, "StoneApron", new Vector3(0f, 0.14f, 0f), new Vector3(4.6f, 0.28f, 4.6f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
                    GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    curb.name = "StoneCurb";
                    curb.transform.SetParent(root.transform, false);
                    curb.transform.localPosition = new Vector3(0f, 0.68f, 0f);
                    curb.transform.localScale = new Vector3(2.8f, 0.55f, 2.8f);
                    Object.DestroyImmediate(curb.GetComponent<Collider>());
                    curb.GetComponent<Renderer>().sharedMaterial = art.BlueBrickWallMat;

                    GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    water.name = "WellWater";
                    water.transform.SetParent(root.transform, false);
                    water.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                    water.transform.localScale = new Vector3(2.05f, 0.10f, 2.05f);
                    Object.DestroyImmediate(water.GetComponent<Collider>());
                    water.GetComponent<Renderer>().sharedMaterial = art.RiverWaterMat;

                    CreateMeshBlock(root.transform, "PostL", new Vector3(-1.45f, 2.0f, 0f), new Vector3(0.26f, 3.5f, 0.26f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "PostR", new Vector3(1.45f, 2.0f, 0f), new Vector3(0.26f, 3.5f, 0.26f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "WindlassAxle", new Vector3(0f, 2.25f, 0f), new Vector3(2.9f, 0.22f, 0.22f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    SpawnCustomMesh(root.transform, "WellCurvedRoof", art.SongCurvedRoofMesh, art.SongRoofMat, new Vector3(0f, 3.6f, 0f), new Vector3(5.2f, 1.9f, 4.4f), Quaternion.identity);
                });

            if (catalog.fireWatchtowerPrefab == null || AssetDatabase.GetAssetPath(catalog.fireWatchtowerPrefab).StartsWith(dir))
                catalog.fireWatchtowerPrefab = SaveSongBuildingPrefab($"{dir}/Song_FireWatchtower.prefab", root =>
                {
                    CreateMeshBlock(root.transform, "MasonryBase", new Vector3(0f, 1.0f, 0f), new Vector3(4.6f, 2.0f, 4.6f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
                    float[] px = { -1.6f, 1.6f, -1.6f, 1.6f };
                    float[] pz = { -1.6f, -1.6f, 1.6f, 1.6f };
                    for (int c = 0; c < 4; c++)
                    {
                        CreateMeshBlock(root.transform, $"TimberPost_{c}", new Vector3(px[c], 4.6f, pz[c]), new Vector3(0.32f, 5.4f, 0.32f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    }
                    CreateMeshBlock(root.transform, "MidBeam", new Vector3(0f, 4.1f, 0f), new Vector3(3.6f, 0.26f, 3.6f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "LookoutDeck", new Vector3(0f, 6.2f, 0f), new Vector3(5.2f, 0.38f, 5.2f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "RailF", new Vector3(0f, 6.95f, -2.45f), new Vector3(5.0f, 0.9f, 0.18f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "RailB", new Vector3(0f, 6.95f, 2.45f), new Vector3(5.0f, 0.9f, 0.18f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "RailL", new Vector3(-2.45f, 6.95f, 0f), new Vector3(0.18f, 0.9f, 5.0f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "RailR", new Vector3(2.45f, 6.95f, 0f), new Vector3(0.18f, 0.9f, 5.0f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    for (int c = 0; c < 4; c++)
                    {
                        CreateMeshBlock(root.transform, $"UpperPost_{c}", new Vector3(px[c] * 1.25f, 7.8f, pz[c] * 1.25f), new Vector3(0.24f, 2.9f, 0.24f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    }
                    SpawnCustomMesh(root.transform, "WatchtowerCurvedRoof", art.SongCurvedRoofMesh, art.SongRoofMat, new Vector3(0f, 9.0f, 0f), new Vector3(7.4f, 2.9f, 7.4f), Quaternion.identity);
                    SpawnSongLantern(root.transform, "WatchLantern", new Vector3(0f, 8.2f, -2.45f), art, 0.72f, 16f, 1.35f);
                });

            if (catalog.infirmaryPrefab == null || AssetDatabase.GetAssetPath(catalog.infirmaryPrefab).StartsWith(dir))
                catalog.infirmaryPrefab = SaveSongBuildingPrefab($"{dir}/Song_Infirmary.prefab", root =>
                {
                    CreateMeshBlock(root.transform, "StoneFoundation", new Vector3(0f, 0.35f, 0f), new Vector3(8.2f, 0.7f, 6.8f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "PlasterBody", new Vector3(0f, 2.35f, 0f), new Vector3(7.0f, 3.4f, 5.6f), Quaternion.identity, art.PlasterWallMat, removeCollider: true);
                    for (int cx = -3; cx <= 3; cx += 3)
                    {
                        CreateMeshBlock(root.transform, $"ColF_{cx}", new Vector3(cx * 1.12f, 2.35f, -2.85f), new Vector3(0.32f, 3.5f, 0.32f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                        CreateMeshBlock(root.transform, $"ColB_{cx}", new Vector3(cx * 1.12f, 2.35f, 2.85f), new Vector3(0.32f, 3.5f, 0.32f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    }
                    CreateMeshBlock(root.transform, "FrontDoor", new Vector3(0f, 1.85f, -2.84f), new Vector3(1.6f, 2.3f, 0.14f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "WindowL", new Vector3(-2.1f, 2.35f, -2.84f), new Vector3(1.25f, 1.1f, 0.12f), Quaternion.identity, art.LanternGlowMat, removeCollider: true);
                    CreateMeshBlock(root.transform, "WindowR", new Vector3(2.1f, 2.35f, -2.84f), new Vector3(1.25f, 1.1f, 0.12f), Quaternion.identity, art.LanternGlowMat, removeCollider: true);
                    SpawnCustomMesh(root.transform, "InfirmaryCurvedRoof", art.SongCurvedRoofMesh, art.SongRoofMat, new Vector3(0f, 3.9f, 0f), new Vector3(10.2f, 3.4f, 8.6f), Quaternion.identity);
                    SpawnSongLantern(root.transform, "MedLanternL", new Vector3(-1.35f, 3.25f, -3.25f), art, 0.58f, 12f, 0.9f);
                    SpawnSongLantern(root.transform, "MedLanternR", new Vector3(1.35f, 3.25f, -3.25f), art, 0.58f, 12f, 0.9f);
                });

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// 在村心石井集市与石拱桥头贴地布置宋代生活感摆件（沿街灯笼柱、伐木场原木垛与军粮木箱）。
        /// </summary>
        public static void PopulateMedievalTownProps(Transform parent, GeneratedArtPack art)
        {
            GameObject propsRoot = new GameObject("MidTier_SongTownProps");
            propsRoot.transform.SetParent(parent, false);
            Terrain t = Object.FindAnyObjectByType<Terrain>();

            // 沿石拱桥西头与村心古井广场的 5 盏宋式雕木街灯柱（精准避开河道与桥拱！）
            Vector2[] lampCoords =
            {
                new Vector2(128f, 96f),
                new Vector2(114f, 110f),
                new Vector2(126f, 118f),
                new Vector2(114f, 129f),
                new Vector2(118f, 144f)
            };
            for (int i = 0; i < lampCoords.Length; i++)
            {
                float y = t != null ? t.SampleHeight(new Vector3(lampCoords[i].x, 0f, lampCoords[i].y)) + TerrainBaseYOffset : 8.6f;
                GameObject post = new GameObject($"StreetLampPost_{i:D2}");
                post.transform.SetParent(propsRoot.transform, false);
                post.transform.position = new Vector3(lampCoords[i].x, y, lampCoords[i].y);
                float dirX = lampCoords[i].x < 124f ? 1f : -1f;
                CreateMeshBlock(post.transform, "StoneFoot", new Vector3(0f, 0.25f, 0f), new Vector3(0.65f, 0.5f, 0.65f), Quaternion.identity, art.BlueBrickWallMat, removeCollider: true);
                CreateMeshBlock(post.transform, "Pole", new Vector3(0f, 2.3f, 0f), new Vector3(0.22f, 4.2f, 0.22f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                CreateMeshBlock(post.transform, "Arm", new Vector3(dirX * 0.55f, 4.15f, 0f), new Vector3(1.25f, 0.16f, 0.16f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                SpawnSongLantern(post.transform, "StreetLantern", new Vector3(dirX * 1.0f, 3.65f, 0f), art, 0.55f, 14f, 0.85f);
            }

            // 村西伐木场原木垛 + 广场粮草木箱群（还原设计图一左侧伐木堆与村集烟火气！）
            Vector2[] crateCoords =
            {
                new Vector2(84f, 118f),
                new Vector2(88f, 112f),
                new Vector2(115f, 118f),
                new Vector2(131f, 125f)
            };
            for (int i = 0; i < crateCoords.Length; i++)
            {
                float y = t != null ? t.SampleHeight(new Vector3(crateCoords[i].x, 0f, crateCoords[i].y)) + TerrainBaseYOffset : 8.6f;
                GameObject pile = new GameObject($"SupplyCrateCluster_{i:D2}");
                pile.transform.SetParent(propsRoot.transform, false);
                pile.transform.position = new Vector3(crateCoords[i].x, y, crateCoords[i].y);
                pile.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
                CreateMeshBlock(pile.transform, "CrateA", new Vector3(0f, 0.55f, 0f), new Vector3(1.35f, 1.1f, 1.35f), Quaternion.identity, art.TimberWoodMat, removeCollider: true);
                CreateMeshBlock(pile.transform, "CrateB", new Vector3(1.15f, 0.45f, 0.35f), new Vector3(1.0f, 0.9f, 1.0f), Quaternion.Euler(0f, 22f, 0f), art.TimberWoodMat, removeCollider: true);
                CreateMeshBlock(pile.transform, "CrateTop", new Vector3(0.35f, 1.45f, 0.15f), new Vector3(0.88f, 0.8f, 0.88f), Quaternion.Euler(0f, -15f, 0f), art.TimberWoodMat, removeCollider: true);
            }
        }

        private static GameObject SaveSongBuildingPrefab(string prefabPath, System.Action<GameObject> buildAction)
        {
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            buildAction(root);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void SpawnCustomMesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot)
        {
            if (mesh == null) return;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (mat != null) go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void SpawnSongLantern(Transform parent, string name, Vector3 localPos, GeneratedArtPack art, float scale, float lightRange, float lightIntensity)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            if (art.SongLanternMesh != null)
            {
                GameObject body = new GameObject("LanternBody");
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = Vector3.one * scale;
                body.AddComponent<MeshFilter>().sharedMesh = art.SongLanternMesh;
                body.AddComponent<MeshRenderer>().sharedMaterial = art.LanternGlowMat;
            }
            if (lightIntensity > 0.05f)
            {
                AddWarmLight(root.transform, new Vector3(0f, -0.15f, 0f), new Color(1f, 0.56f, 0.20f), lightRange, lightIntensity);
            }
        }

        public static void BuildRealFireEffect(Transform parent, Vector3 localPos, float scale, GeneratedArtPack art, float lightRange, float lightIntensity)
        {
            GameObject fireRoot = new GameObject("VolumetricBeaconFire");
            fireRoot.transform.SetParent(parent, false);
            fireRoot.transform.localPosition = localPos;

            // 炽热红炭底盘
            GameObject coals = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            coals.name = "GlowingEmberBed";
            coals.transform.SetParent(fireRoot.transform, false);
            coals.transform.localScale = new Vector3(2.2f * scale, 0.16f * scale, 2.2f * scale);
            Object.DestroyImmediate(coals.GetComponent<Collider>());
            coals.GetComponent<Renderer>().sharedMaterial = art.FireGlowMat;

            // 3 片立体交叉动态火舌（StylizedBeaconFire.shader）
            if (art.FlameMesh != null && art.FlameVolumetricMat != null)
            {
                GameObject flame = new GameObject("AnimatedFlames");
                flame.transform.SetParent(fireRoot.transform, false);
                flame.transform.localScale = Vector3.one * scale;
                flame.AddComponent<MeshFilter>().sharedMesh = art.FlameMesh;
                MeshRenderer fmr = flame.AddComponent<MeshRenderer>();
                fmr.sharedMaterial = art.FlameVolumetricMat;
                fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 飞溅升腾火星粒子（Embers）
            GameObject sparksGo = new GameObject("RisingEmbersVfx");
            sparksGo.transform.SetParent(fireRoot.transform, false);
            ParticleSystem sparks = sparksGo.AddComponent<ParticleSystem>();
            var sm = sparks.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * scale, 4.2f * scale);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.20f * scale);
            sm.startColor = new Color(1.0f, 0.58f, 0.14f, 1.0f);
            sm.gravityModifier = -0.15f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.maxParticles = 60;
            var se = sparks.emission;
            se.rateOverTime = 18f;
            var ss = sparks.shape;
            ss.shapeType = ParticleSystemShapeType.Cone;
            ss.radius = 0.65f * scale;
            ss.angle = 20f;
            sparksGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var sr = sparksGo.GetComponent<ParticleSystemRenderer>();
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (urpPart != null)
            {
                sr.sharedMaterial = art.FireGlowMat;
            }

            // 寒风吹散的烽火黑烟柱（Smoke Plume）
            GameObject smokeGo = new GameObject("DriftingSmokePlume");
            smokeGo.transform.SetParent(fireRoot.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 1.8f * scale, 0f);
            smokeGo.transform.localRotation = Quaternion.Euler(-78f, 35f, 0f);
            ParticleSystem smoke = smokeGo.AddComponent<ParticleSystem>();
            var km = smoke.main;
            km.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            km.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * scale, 3.8f * scale);
            km.startSize = new ParticleSystem.MinMaxCurve(1.1f * scale, 2.4f * scale);
            km.startColor = new Color(0.16f, 0.16f, 0.18f, 0.42f);
            km.simulationSpace = ParticleSystemSimulationSpace.World;
            km.maxParticles = 32;
            var ke = smoke.emission;
            ke.rateOverTime = 6f;
            var ks = smoke.shape;
            ks.shapeType = ParticleSystemShapeType.Cone;
            ks.radius = 0.7f * scale;
            ks.angle = 16f;
            var kSize = smoke.sizeOverLifetime;
            kSize.enabled = true;
            kSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 2.1f));
            var kr = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (urpPart != null)
            {
                Texture2D softSmokeTex = EnsureProceduralTexture("Tex_SoftSmokeCircle.png", 64, (x, y, size) =>
                {
                    float dx = (x / (float)size - 0.5f) * 2f;
                    float dy = (y / (float)size - 0.5f) * 2f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    return new Color(0.22f, 0.23f, 0.26f, a * 0.65f);
                });
                Material smokeMat = AssetDatabase.LoadAssetAtPath<Material>($"{GeneratedArtFolder}/Mat_BeaconSmoke.mat");
                if (smokeMat == null)
                {
                    smokeMat = new Material(urpPart);
                    AssetDatabase.CreateAsset(smokeMat, $"{GeneratedArtFolder}/Mat_BeaconSmoke.mat");
                }
                smokeMat.shader = urpPart;
                if (smokeMat.HasProperty("_BaseMap")) smokeMat.SetTexture("_BaseMap", softSmokeTex);
                else smokeMat.mainTexture = softSmokeTex;
                if (smokeMat.HasProperty("_BaseColor")) smokeMat.SetColor("_BaseColor", new Color(0.22f, 0.22f, 0.26f, 0.45f));
                if (smokeMat.HasProperty("_Surface")) smokeMat.SetFloat("_Surface", 1f);
                smokeMat.renderQueue = 3000;
                EditorUtility.SetDirty(smokeMat);
                kr.sharedMaterial = smokeMat;
            }

            // 摇曳暖色点光源
            AddWarmLight(fireRoot.transform, new Vector3(0f, 1.9f * scale, 0f), new Color(1f, 0.54f, 0.16f), lightRange, lightIntensity);
        }

        private static void SpawnMonumentBanner(Transform parent, string name, Vector3 localPos, Material bannerMat, GeneratedArtPack art, float scale)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localScale = Vector3.one * scale;

            // 细长黑木旗杆 + 鎏金矛尖
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            pole.transform.localScale = new Vector3(0.08f, 2.6f, 0.08f);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.GetComponent<Renderer>().sharedMaterial = art.TimberWoodMat;

            GameObject finial = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            finial.transform.SetParent(root.transform, false);
            finial.transform.localPosition = new Vector3(0f, 5.25f, 0f);
            finial.transform.localScale = new Vector3(0.18f, 0.32f, 0.18f);
            Object.DestroyImmediate(finial.GetComponent<Collider>());
            finial.GetComponent<Renderer>().sharedMaterial = art.FireGlowMat;

            if (art.BannerClothMesh != null && bannerMat != null)
            {
                GameObject cloth = new GameObject("FlutteringCloth");
                cloth.transform.SetParent(root.transform, false);
                cloth.transform.localPosition = new Vector3(0f, 4.35f, 0f);
                cloth.AddComponent<MeshFilter>().sharedMesh = art.BannerClothMesh;
                cloth.AddComponent<MeshRenderer>().sharedMaterial = bannerMat;
            }
        }

        private static GameObject CreateMeshBlock(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 scale,
            Quaternion rot,
            Material mat,
            bool removeCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (removeCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            if (mat != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return go;
        }

        private static void AddWarmLight(Transform parent, Vector3 localPos, Color color, float range, float intensity)
        {
            GameObject go = new GameObject("WarmBeaconLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            FlickeringFireLight flick = go.AddComponent<FlickeringFireLight>();
            flick.targetLight = l;
            flick.baseIntensity = intensity;
            flick.flickerAmplitude = intensity * 0.22f;
        }

        private static Material EnsureCustomShaderMaterial(string fileName, string shaderName)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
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
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureWindBannerMaterial(string fileName, Texture2D bannerTex)
        {
            Material mat = EnsureCustomShaderMaterial(fileName, "FrontierBastion/WindClothBanner");
            if (bannerTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", bannerTex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Mesh EnsureConeMesh(string fileName)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            const int sides = 8;
            Mesh mesh = new Mesh { name = "ProceduralPineCone" };
            Vector3[] verts = new Vector3[sides + 2];
            Vector2[] uvs = new Vector2[sides + 2];
            verts[0] = new Vector3(0f, 0.5f, 0f); // 锥顶
            uvs[0] = new Vector2(0.5f, 1f);
            verts[sides + 1] = new Vector3(0f, -0.5f, 0f); // 底心
            uvs[sides + 1] = new Vector2(0.5f, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f);
                uvs[i + 1] = new Vector2(i / (float)sides, 0f);
            }

            int[] tris = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides + 1;
                int cur = i + 1;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = cur;

                int baseOffset = sides * 3 + i * 3;
                tris[baseOffset] = sides + 1;
                tris[baseOffset + 1] = cur;
                tris[baseOffset + 2] = next;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Texture2D EnsureProceduralTexture(string fileName, int size, System.Func<int, int, int, Color> pixelGen)
        {
            string assetPath = $"{GeneratedArtFolder}/{fileName}";
            string fullPath = Path.Combine(Application.dataPath, "_Project/GeneratedArt", fileName);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    cols[y * size + x] = pixelGen(x, y, size);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();

            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static TerrainLayer EnsureTerrainLayer(string fileName, Texture2D diffuse, Texture2D normalMap, float tileSize, float metallic, float smoothness, float normalScale, Color diffuseRemapMax)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }

            layer.diffuseTexture = diffuse;
            layer.normalMapTexture = normalMap;
            layer.normalScale = normalScale;
            layer.tileSize = new Vector2(tileSize, tileSize);
            layer.metallic = metallic;
            layer.smoothness = smoothness;
            layer.diffuseRemapMax = diffuseRemapMax;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static Material EnsureStylizedMaterial(string fileName, Color tint, Texture2D mainTex, Texture2D normalMap, Vector2 tiling, float snowAmount)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            Shader shader = Shader.Find("FrontierBastion/SongYuanStylizedLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_SnowAmount")) mat.SetFloat("_SnowAmount", snowAmount);
            if (mainTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalMap);
                if (normalMap != null) mat.SetTextureScale("_BumpMap", tiling);
            }
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", normalMap != null ? 1.15f : 0f);
            mat.enableInstancing = true;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureRiverIceMaterial(string fileName)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            Shader shader = Shader.Find("FrontierBastion/FrozenRiverIce")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_FreezeAmount")) mat.SetFloat("_FreezeAmount", 0f);
            if (mat.HasProperty("_ShatterAmount")) mat.SetFloat("_ShatterAmount", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureMaterial(string fileName, Color tint, Texture2D mainTex, Vector2 tiling, float smoothness)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            else mat.color = tint;

            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                else
                {
                    mat.mainTexture = mainTex;
                    mat.mainTextureScale = tiling;
                }
            }

            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureUnlitMaterial(string fileName, Color tint)
        {
            string path = $"{GeneratedArtFolder}/{fileName}";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            else mat.color = tint;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Color GenerateSnowPixel(int x, int y, int size)
        {
            float u = x / (float)size;
            float v = y / (float)size;
            float n = Mathf.PerlinNoise(u * 10f + 1.2f, v * 10f + 3.4f) * 0.65f
                    + Mathf.PerlinNoise(u * 28f, v * 28f) * 0.35f;
            float tone = Mathf.Lerp(0.76f, 0.94f, n);
            return new Color(tone * 0.94f, tone * 0.97f, tone, 1f);
        }

        private static Color GenerateAutumnMeadowPixel(int x, int y, int size)
        {
            float u = x / (float)size;
            float v = y / (float)size;
            float macro = Mathf.PerlinNoise(u * 6f + 2.3f, v * 6f + 7.1f);
            float detail = Mathf.PerlinNoise(u * 26f + 1.1f, v * 26f + 4.9f);
            float fine = Mathf.PerlinNoise(u * 58f, v * 58f);
            // 沉稳写实的北国金秋橄榄草甸与暖褐泥土（告别亮黄荧光绿！）
            Color oliveGrass = new Color(0.28f, 0.34f, 0.19f, 1f);
            Color goldenGrass = new Color(0.45f, 0.40f, 0.23f, 1f);
            Color warmSoil = new Color(0.36f, 0.31f, 0.22f, 1f);
            Color c = Color.Lerp(oliveGrass, goldenGrass, macro * 0.72f + detail * 0.28f);
            c = Color.Lerp(c, warmSoil, Mathf.Clamp01((fine - 0.56f) * 1.4f));
            return c;
        }

        private static Color GenerateRockPixel(int x, int y, int size)
        {
            float u = x / (float)size;
            float v = y / (float)size;
            float strata = Mathf.PerlinNoise(u * 6f, v * 22f);
            float grain = Mathf.PerlinNoise(u * 26f + 7f, v * 26f + 2f);
            float vShade = Mathf.Lerp(0.20f, 0.44f, strata * 0.7f + grain * 0.3f);
            // 岩缝夹杂些许积雪纹路
            if (strata > 0.74f) return new Color(0.72f, 0.77f, 0.82f, 1f);
            return new Color(vShade * 0.92f, vShade * 0.96f, vShade * 1.04f, 1f);
        }

        private static Color GenerateRoadPixel(int x, int y, int size)
        {
            float u = x / (float)size;
            float v = y / (float)size;
            float n = Mathf.PerlinNoise(u * 16f + 5f, v * 16f + 9f);
            float c = Mathf.Lerp(0.34f, 0.50f, n);
            return new Color(c * 1.05f, c * 0.98f, c * 0.88f, 1f);
        }

        private static Color GenerateBlueBrickPixel(int x, int y, int size)
        {
            int brickH = 16;
            int brickW = 32;
            int row = y / brickH;
            int offsetX = (row % 2 == 0) ? 0 : brickW / 2;
            int bx = (x + offsetX) % brickW;
            int by = y % brickH;

            if (bx <= 1 || by <= 1)
            {
                return new Color(0.18f, 0.21f, 0.25f, 1f); // 灰浆砖缝
            }

            float variation = Mathf.PerlinNoise((x + offsetX) / (float)brickW * 1.7f, row * 1.3f);
            float tone = Mathf.Lerp(0.32f, 0.48f, variation);
            return new Color(tone * 0.90f, tone * 0.96f, tone * 1.06f, 1f);
        }

        private static Color GenerateRoofTilePixel(int x, int y, int size)
        {
            int rib = x % 12;
            float shade = rib < 2 ? 0.65f : (rib > 9 ? 0.82f : 1.0f);
            float rowShade = (y % 20 < 2) ? 0.72f : 1.0f;
            return new Color(0.46f * shade * rowShade, 0.17f * shade * rowShade, 0.15f * shade * rowShade, 1f);
        }

        private static void EnsureFolder(string assetPath)
        {
            string full = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
            if (!Directory.Exists(full))
            {
                Directory.CreateDirectory(full);
            }
        }
    }
}
