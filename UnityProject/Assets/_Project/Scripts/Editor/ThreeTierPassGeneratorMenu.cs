using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Narrative;
using FrontierBastion.Simulation;
using FrontierBastion.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 真实雕塑地形版三层立体【雁门雪关】生成器：
    /// 使用 257x257 Unity Terrain 连续峡谷雪山 + 75 棵雪松林 + 弧形半圆青砖瓮城 + 重檐宋式主城楼 + 暖光烽火台 + 具象化方阵士兵 + 1:1 微软雅黑高清 HUD。
    /// </summary>
    public static class ThreeTierPassGeneratorMenu
    {
        private const string PassRootName = "[YanmenPass_ThreeTierGreybox]";

        [MenuItem("FrontierBastion/阶段三/生成三层立体雁门雪关灰盒场景")]
        public static void GenerateThreeTierYanmenPass()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[FrontierBastion] 请先停止 PlayMode（退出播放模式）再重建场景，避免播放状态覆盖热换装资产！");
                return;
            }

            GameObject[] existing = UnityEngine.Object.FindObjectsByType<GameObject>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null &&
                    (existing[i].name == PassRootName || existing[i].name == "[Stage1_CoreBootstrap]"))
                {
                    Undo.DestroyObjectImmediate(existing[i]);
                }
            }

            // 先激活 URP 电影级管线，确保后续创建的地形、材质、后处理与相机全部运行在 URP 17.7 下
            UrpStylizedPipelineSetup.EnsureUrpPipelineActive();

            // 朔北冬日斜阳 + 三段天光（配合 URP SSAO + ACES 电影色调呈现高对比雪关质感）
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.36f, 0.46f, 0.58f, 1f);
            RenderSettings.fogDensity = 0.0016f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.58f, 0.74f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.36f, 0.44f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.16f, 0.22f, 1f);

            Light dirLight = UnityEngine.Object.FindAnyObjectByType<Light>();
            if (dirLight != null && dirLight.type == LightType.Directional)
            {
                dirLight.transform.rotation = Quaternion.Euler(30f, -38f, 0f);
                dirLight.color = new Color(1.0f, 0.92f, 0.80f);
                dirLight.intensity = 1.55f;
                dirLight.shadows = LightShadows.Soft;
                dirLight.shadowStrength = 0.88f;
            }

            // 确保混元3D热插拔资产目录 Asset 存在（Assets/_Project/Configs/VisualAssetCatalog.asset）
            const string catalogPath = "Assets/_Project/Configs/VisualAssetCatalog.asset";
            VisualAssetCatalog assetCatalog = AssetDatabase.LoadAssetAtPath<VisualAssetCatalog>(catalogPath);
            if (assetCatalog == null)
            {
                assetCatalog = ScriptableObject.CreateInstance<VisualAssetCatalog>();
                AssetDatabase.CreateAsset(assetCatalog, catalogPath);
            }

            // 生成并持久化程序化地形数据、2K PBR 材质、4K 实拍全景天空、Blender 精雕古建与真实扫描冷杉巨石！
            ProceduralFrontierArtBuilder.GeneratedArtPack art = ProceduralFrontierArtBuilder.EnsureArtPack();
            ProceduralFrontierArtBuilder.EnsureSongCivilBuildingPrefabs(art, assetCatalog);
            BlenderAndNatureAssetPipeline.HdriSkyPack hdriSky = BlenderAndNatureAssetPipeline.EnsurePhotographedHdriSkyPack();
            GameObject scannedBoulderPrefab = BlenderAndNatureAssetPipeline.EnsureAllBlenderAndNatureAssets(art, assetCatalog);

            GameObject root = new GameObject(PassRootName);
            Undo.RegisterCreatedObjectUndo(root, "Generate Yanmen Pass Sculpted Terrain Scene");

            // ========== 1. 挂载全套核心系统（零单例依赖注入） ==========
            GameObject systemsRoot = CreateEmptyChild(root.transform, "CoreSystems");

            WorldTimeManager timeManager = CreateEmptyChild(systemsRoot.transform, "WorldTimeManager").AddComponent<WorldTimeManager>();
            timeManager.EnsureInitialized();

            UnifiedSpatialGrid spatialGrid = CreateEmptyChild(systemsRoot.transform, "UnifiedSpatialGrid").AddComponent<UnifiedSpatialGrid>();
            spatialGrid.EnsureInitialized();

            ResourceManager resourceManager = CreateEmptyChild(systemsRoot.transform, "ResourceManager").AddComponent<ResourceManager>();
            resourceManager.EnsureInitialized();

            NarrativeEventEngine narrativeEngine = CreateEmptyChild(systemsRoot.transform, "NarrativeEventEngine").AddComponent<NarrativeEventEngine>();
            narrativeEngine.InitializeWith(resourceManager);

            CivilBuildingSimulator civilSim = CreateEmptyChild(systemsRoot.transform, "CivilBuildingSimulator").AddComponent<CivilBuildingSimulator>();
            civilSim.InitializeWith(resourceManager, spatialGrid);

            GameObject buildingsRoot = CreateEmptyChild(root.transform, "CivilBuildings");
            PeasantWorkerSystem peasantWorkers = CreateEmptyChild(systemsRoot.transform, "PeasantWorkerSystem").AddComponent<PeasantWorkerSystem>();
            peasantWorkers.civilSimulator = civilSim;
            peasantWorkers.assetCatalog = assetCatalog;

            CreateEmptyChild(systemsRoot.transform, "WorldFloatingTextManager").AddComponent<WorldFloatingTextManager>();

            CivilBuildingPlacer buildingPlacer = CreateEmptyChild(systemsRoot.transform, "CivilBuildingPlacer").AddComponent<CivilBuildingPlacer>();
            buildingPlacer.simulator = civilSim;
            buildingPlacer.resourceManager = resourceManager;
            buildingPlacer.spatialGrid = spatialGrid;
            buildingPlacer.peasantWorkers = peasantWorkers;
            buildingPlacer.assetCatalog = assetCatalog;
            buildingPlacer.buildingsParent = buildingsRoot.transform;

            FrontierBattlefieldController battlefield = CreateEmptyChild(systemsRoot.transform, "FrontierBattlefieldController").AddComponent<FrontierBattlefieldController>();
            battlefield.InitializeWith(resourceManager);

            FormationDragInputController dragInput = CreateEmptyChild(systemsRoot.transform, "FormationDragInputController").AddComponent<FormationDragInputController>();
            dragInput.buildingPlacer = buildingPlacer;

            WaveDirector waveDirector = CreateEmptyChild(systemsRoot.transform, "WaveDirector").AddComponent<WaveDirector>();
            waveDirector.assetCatalog = assetCatalog;
            waveDirector.InitializeWith(battlefield, spatialGrid);

            SquadCombatResolver combatResolver = CreateEmptyChild(systemsRoot.transform, "SquadCombatResolver").AddComponent<SquadCombatResolver>();
            combatResolver.waveDirector = waveDirector;

            TacticalCameraController camController = CreateEmptyChild(systemsRoot.transform, "TacticalCameraController").AddComponent<TacticalCameraController>();
            CreateEmptyChild(systemsRoot.transform, "BattlefieldVfxController").AddComponent<BattlefieldVfxController>();
            CreateEmptyChild(systemsRoot.transform, "FrontierAudioController").AddComponent<FrontierAudioController>();

            // 挂载十二时辰实拍 4K/2K PureSky HDRI 大气控制器（默认金秋晴朗谷光，支持一键切换残阳/寒冬！）
            DynamicAtmosphereController atmosphereCtrl = CreateEmptyChild(systemsRoot.transform, "DynamicAtmosphereController").AddComponent<DynamicAtmosphereController>();
            atmosphereCtrl.sunLight = dirLight;
            atmosphereCtrl.skyboxMaterial = hdriSky.Noon != null ? hdriSky.PanoramicSkyMat : art.SkyboxMat;
            atmosphereCtrl.hdriDawn = hdriSky.Dawn;
            atmosphereCtrl.hdriNoon = hdriSky.Noon;
            atmosphereCtrl.hdriSunset = hdriSky.Sunset;
            atmosphereCtrl.hdriNight = hdriSky.Night;
            if (atmosphereCtrl.skyboxMaterial != null) RenderSettings.skybox = atmosphereCtrl.skyboxMaterial;
            atmosphereCtrl.ApplyPresetImmediate(AtmospherePreset.Noon);

            // 创建可亲自骑马挥刀杀敌的传奇主将（F1-F5 一键切入第三人称骑战）
            GameObject heroObj = CreateEmptyChild(root.transform, "Hero_MountedGeneral");
            heroObj.SetActive(false);
            heroObj.transform.position = new Vector3(124f, 9.2f, 114f);
            heroObj.transform.rotation = Quaternion.LookRotation(Vector3.back);
            HeroMountedController mountedHero = heroObj.AddComponent<HeroMountedController>();
            mountedHero.assetCatalog = assetCatalog;
            heroObj.SetActive(true);
            mountedHero.EnsureMountedHeroVisual();

            camController.mountedHero = mountedHero;
            dragInput.mountedHero = mountedHero;

            FrontierHudController hud = CreateEmptyChild(systemsRoot.transform, "FrontierHudController").AddComponent<FrontierHudController>();
            hud.worldTimeManager = timeManager;
            hud.resourceManager = resourceManager;
            hud.spatialGrid = spatialGrid;
            hud.narrativeEngine = narrativeEngine;
            hud.battlefield = battlefield;
            hud.dragInput = dragInput;
            hud.waveDirector = waveDirector;
            hud.cameraController = camController;
            hud.buildingPlacer = buildingPlacer;
            hud.mountedHero = mountedHero;
            hud.peasantWorkers = peasantWorkers;
            hud.atmosphereController = atmosphereCtrl;
            hud.useSteamUGuiCanvas = true;

            // 装配 Steam 成品级手绘图标 uGUI Canvas + 实时山谷俯视小地图！
            RenderTexture minimapRt = EnsureMinimapRenderTexture();
            CreateMinimapCamera(systemsRoot.transform, minimapRt);
            FrontierSteamUICanvas steamUi = CreateEmptyChild(systemsRoot.transform, "FrontierSteamUICanvas").AddComponent<FrontierSteamUICanvas>();
            steamUi.worldTimeManager = timeManager;
            steamUi.resourceManager = resourceManager;
            steamUi.spatialGrid = spatialGrid;
            steamUi.narrativeEngine = narrativeEngine;
            steamUi.battlefield = battlefield;
            steamUi.dragInput = dragInput;
            steamUi.waveDirector = waveDirector;
            steamUi.cameraController = camController;
            steamUi.buildingPlacer = buildingPlacer;
            steamUi.mountedHero = mountedHero;
            steamUi.peasantWorkers = peasantWorkers;
            steamUi.atmosphereController = atmosphereCtrl;
            steamUi.minimapTexture = minimapRt;
            AssignHandPaintedUiIcons(steamUi);

            // ========== 2. 生成 S 形宋代山谷雕塑地形 + 115 棵秋色冷杉混交林 + 蜿蜒溪流 + 梯田麦浪 + 蜿蜒长城 ==========
            GameObject environmentRoot = CreateEmptyChild(root.transform, "Environment");

            Terrain terrain = ProceduralFrontierArtBuilder.CreateSculptedTerrainObject(environmentRoot.transform, art.TerrainData);
            Shader urpTerrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (urpTerrainShader != null)
            {
                string terrainMatPath = $"{ProceduralFrontierArtBuilder.GeneratedArtFolder}/Mat_URP_Terrain.mat";
                Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>(terrainMatPath);
                if (terrainMat == null)
                {
                    terrainMat = new Material(urpTerrainShader);
                    AssetDatabase.CreateAsset(terrainMat, terrainMatPath);
                }
                terrain.materialTemplate = terrainMat;
            }

            buildingPlacer.terrainHeatmapOverlay = UrpStylizedPipelineSetup.CreateTerrainHeatmapDrapeOverlay(environmentRoot.transform, terrain);
            ProceduralFrontierArtBuilder.PopulateSnowPineForest(environmentRoot.transform, terrain, art, assetCatalog, scannedBoulderPrefab);

            // S 形蜿蜒溪流水面网格（自动顺河床贴合落差，带岸边白沫与冬季结冰/破冰特效！）
            GameObject riverSurface = ProceduralFrontierArtBuilder.CreateWindingRiverMeshObject(environmentRoot.transform, art);
            battlefield.riverSurfaceRenderer = riverSurface.GetComponent<Renderer>();
            battlefield.riverIceBridgeCollider = riverSurface.GetComponent<Collider>();
            if (battlefield.riverIceBridgeCollider != null) battlefield.riverIceBridgeCollider.enabled = false;

            // Blender 精雕山谷地标群：宋式石拱桥 + 河畔旋转水车磨坊 + 4 座石墙宋式合院民居！
            ProceduralFrontierArtBuilder.PopulateSongValleyLandmarks(environmentRoot.transform, terrain, art, assetCatalog);

            // 弧形关口瓮城铁闸（移至北坡关道咽喉，守卫上山主道）
            battlefield.barbicanGateTransform = ProceduralFrontierArtBuilder.BuildCurvedBarbicanAndGate(environmentRoot.transform, art);

            // 沿北侧山脊自然蜿蜒的绝壁长城 + 宋式重檐主城楼 + 三座山脊敌楼烽火台
            Transform mainGateTower = ProceduralFrontierArtBuilder.BuildTopGreatWallAndGatehouse(environmentRoot.transform, art, assetCatalog, terrain);

            // ========== 3. 实体 3D Blender 宋式民生建筑贴地落位山谷村心 ==========
            PlacePresetBuildingOnTerrain(civilSim, buildingsRoot.transform, terrain, CivilBuildingType.DeepStoneWell, 121f, 122f, assetCatalog);
            PlacePresetBuildingOnTerrain(civilSim, buildingsRoot.transform, terrain, CivilBuildingType.WarmthBrazier, 126f, 113f, assetCatalog);
            PlacePresetBuildingOnTerrain(civilSim, buildingsRoot.transform, terrain, CivilBuildingType.FireWatchtower, 92f, 142f, assetCatalog);
            PlacePresetBuildingOnTerrain(civilSim, buildingsRoot.transform, terrain, CivilBuildingType.Infirmary, 134f, 135f, assetCatalog);
            PlacePresetBuildingOnTerrain(civilSim, buildingsRoot.transform, terrain, CivilBuildingType.Farmland, 116f, 152f, assetCatalog);
            ProceduralFrontierArtBuilder.PopulateMedievalTownProps(buildingsRoot.transform, art);

            // 精准贴地摆放主将与三支物理编制方阵
            float heroY = SampleWorldY(terrain, 124f, 108f);
            heroObj.transform.position = new Vector3(124f, heroY, 108f);

            // ========== 4. 部署三支带盔甲盾戟与中军战旗的物理编制方阵 ==========
            GameObject squadsRoot = CreateEmptyChild(root.transform, "BattleSquads");
            waveDirector.spawnedSquadsParent = squadsRoot.transform;

            SquadFormationController playerInfantry = SpawnSquad(
                squadsRoot.transform,
                "Squad_Frontier_Modao",
                "镇北陌刀甲士队",
                SquadFaction.PlayerFrontierArmy,
                FormationStance.HoldGround,
                new Vector3(128f, SampleWorldY(terrain, 128f, 100f), 100f),
                Vector3.back,
                24,
                6,
                new Color(0.16f, 0.44f, 0.82f),
                spatialGrid,
                assetCatalog);
            battlefield.RegisterSquad(playerInfantry);
            dragInput.selectedSquad = playerInfantry;

            float wallCrossbowZ = ProceduralFrontierArtBuilder.EvaluateGreatWallZ(126f) - 4f;
            SquadFormationController playerCrossbow = SpawnSquad(
                squadsRoot.transform,
                "Squad_Frontier_Crossbow",
                "神臂强弩守城队",
                SquadFaction.PlayerFrontierArmy,
                FormationStance.Volley,
                new Vector3(126f, SampleWorldY(terrain, 126f, wallCrossbowZ) + 2.5f, wallCrossbowZ),
                Vector3.back,
                18,
                9,
                new Color(0.12f, 0.68f, 0.56f),
                spatialGrid,
                assetCatalog);
            battlefield.RegisterSquad(playerCrossbow);

            SquadFormationController enemyCavalry = SpawnSquad(
                squadsRoot.transform,
                "Squad_NorthernHorde_Cavalry",
                "北境重甲铁骑先锋",
                SquadFaction.NorthernHorde,
                FormationStance.WedgeCharge,
                new Vector3(114f, SampleWorldY(terrain, 114f, 44f), 44f),
                Vector3.forward,
                20,
                5,
                new Color(0.80f, 0.16f, 0.14f),
                spatialGrid,
                assetCatalog);
            battlefield.RegisterSquad(enemyCavalry);

            // ========== 5. 装配 F1-F5 锚点与精准对标设计图一的 3/4 宋代山谷黄金鸟瞰主相机 ==========
            camController.masterAnchor = mainGateTower;
            camController.generalAnchor = playerInfantry.transform;
            camController.artificerAnchor = playerCrossbow.transform;

            GameObject doctorAnchor = CreateEmptyChild(root.transform, "HeroAnchor_F4_DoctorInfirmary");
            doctorAnchor.transform.position = new Vector3(134f, SampleWorldY(terrain, 134f, 135f) + 0.8f, 135f);
            camController.doctorAnchor = doctorAnchor.transform;

            GameObject spyAnchor = CreateEmptyChild(root.transform, "HeroAnchor_F5_SpyOutpost");
            spyAnchor.transform.position = new Vector3(148f, SampleWorldY(terrain, 148f, 96f) + 2.2f, 96f);
            camController.spyAnchor = spyAnchor.transform;

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Undo.RecordObject(mainCam.transform, "Frame Song Valley Concept Camera");
                mainCam.clearFlags = CameraClearFlags.Skybox;
                mainCam.fieldOfView = 46f;
                // 黄金 3/4 山谷俯瞰机位：前景石拱桥与宋式合院 -> 中景古井广场、旋转水车磨坊与梯田麦浪 -> 远景山脊长城与雪峰雾谷！
                mainCam.transform.position = new Vector3(114f, 46f, 42f);
                mainCam.transform.LookAt(new Vector3(136f, 14f, 144f));
                mainCam.farClipPlane = 950f;
                dragInput.tacticalCamera = mainCam;
                camController.targetCamera = mainCam;
                buildingPlacer.tacticalCamera = mainCam;
                UrpStylizedPipelineSetup.SetupScenePostProcessingAndUrpCamera(systemsRoot.transform, mainCam);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Selection.activeGameObject = battlefield.gameObject;
            Debug.Log("[FrontierBastion] 真实雕塑地形版【雁门雪关】已生成！含 257x257 雪山峡谷 Terrain、75 棵锥形雪松林、青砖半圆瓮城、真铁栅千斤闸、宋式重檐主城楼与 1:1 高清微软雅黑 HUD。");
        }

        private static float SampleWorldY(Terrain terrain, float x, float z)
        {
            if (terrain == null) return 0f;
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        private static void PlacePresetBuildingOnTerrain(CivilBuildingSimulator sim, Transform parent, Terrain terrain, CivilBuildingType type, float x, float z, VisualAssetCatalog catalog)
        {
            Vector3 pos = new Vector3(x, SampleWorldY(terrain, x, z), z);
            sim.PlaceBuilding(type, pos);
            CivilBuildingPlacer.SpawnBuildingVisual(type, pos, parent, catalog);
        }

        private static RenderTexture EnsureMinimapRenderTexture()
        {
            string rtPath = $"{ProceduralFrontierArtBuilder.GeneratedArtFolder}/RT_ValleyMinimap.renderTexture";
            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
            if (rt == null)
            {
                rt = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
                {
                    name = "RT_ValleyMinimap",
                    filterMode = FilterMode.Bilinear
                };
                AssetDatabase.CreateAsset(rt, rtPath);
            }
            return rt;
        }

        private static void CreateMinimapCamera(Transform parent, RenderTexture targetRt)
        {
            GameObject camGo = CreateEmptyChild(parent, "Minimap_OrthoCamera");
            camGo.transform.position = new Vector3(128f, 195f, 128f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 112f;
            cam.nearClipPlane = 10f;
            cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.22f, 0.25f, 0.20f, 1f);
            cam.targetTexture = targetRt;
            cam.depth = -10f;
        }

        private static void AssignHandPaintedUiIcons(FrontierSteamUICanvas ui)
        {
            const string uiDir = "Assets/_Project/GeneratedArt/UI";
            ui.iconBuildFarm = LoadUiTex($"{uiDir}/Icon_Build_Farm.jpg");
            ui.iconBuildWell = LoadUiTex($"{uiDir}/Icon_Build_Well.jpg");
            ui.iconBuildWatchtower = LoadUiTex($"{uiDir}/Icon_Build_Watchtower.jpg");
            ui.iconBuildInfirmary = LoadUiTex($"{uiDir}/Icon_Build_Infirmary.jpg");
            ui.iconBuildBrazier = LoadUiTex($"{uiDir}/Icon_Build_Brazier.jpg");
            ui.iconResStone = LoadUiTex($"{uiDir}/Icon_Res_Stone.jpg");
            ui.iconResCharcoal = LoadUiTex($"{uiDir}/Icon_Res_Charcoal.jpg");
            ui.iconSeasonSunDial = LoadUiTex($"{uiDir}/Icon_Season_SunDial.jpg");
            ui.portraitHeroGeneral = LoadUiTex($"{uiDir}/Portrait_Hero_General.jpg");
            ui.portraitUnitModao = LoadUiTex($"{uiDir}/Portrait_Unit_Modao.jpg");
            ui.portraitUnitCrossbow = LoadUiTex($"{uiDir}/Portrait_Unit_Crossbow.jpg");
        }

        private static Texture2D LoadUiTex(string assetPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.maxTextureSize != 512) { ti.maxTextureSize = 512; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static SquadFormationController SpawnSquad(
            Transform parent,
            string objName,
            string displayName,
            SquadFaction faction,
            FormationStance stance,
            Vector3 position,
            Vector3 facing,
            int count,
            int cols,
            Color uniformColor,
            UnifiedSpatialGrid spatialGrid,
            VisualAssetCatalog catalog)
        {
            GameObject holder = CreateEmptyChild(parent, objName);
            GameObject anchor = CreateEmptyChild(holder.transform, "FormationAnchor");
            anchor.SetActive(false);
            anchor.transform.position = position;
            anchor.transform.rotation = Quaternion.LookRotation(facing);

            SquadFormationController ctrl = anchor.AddComponent<SquadFormationController>();
            ctrl.squadName = displayName;
            ctrl.faction = faction;
            ctrl.unitCount = count;
            ctrl.columns = cols;
            ctrl.currentStance = stance;
            ctrl.assetCatalog = catalog;
            anchor.SetActive(true);
            ctrl.InjectSpatialGrid(spatialGrid);
            ctrl.EnsureInitialized();
            ctrl.SpawnGreyboxSoldiers(uniformColor);
            return ctrl;
        }

        private static GameObject CreateEmptyChild(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
