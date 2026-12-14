using System;
using System.Collections.Generic;
using FrontierBastion.Core;
using FrontierBastion.Narrative;
using FrontierBastion.Simulation;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 阶段一空场景一键验证工具菜单。
    /// 无需美术模型或额外插件，即可在空白场景创建验证骨架并一键执行底层自动化自检。
    /// </summary>
    public static class Stage1DebugSceneMenu
    {
        private const string BootstrapRootName = "[Stage1_CoreBootstrap]";

        [MenuItem("FrontierBastion/阶段一/创建空场景核心验证骨架")]
        public static void CreateStage1BootstrapObjects()
        {
            // 防止重复点击导致场景出现多个 WorldTimeManager / UnifiedSpatialGrid 并发广播事件
            GameObject[] existingRoots = UnityEngine.Object.FindObjectsByType<GameObject>();
            for (int i = 0; i < existingRoots.Length; i++)
            {
                if (existingRoots[i] != null && existingRoots[i].name == BootstrapRootName)
                {
                    Undo.DestroyObjectImmediate(existingRoots[i]);
                }
            }

            GameObject root = new GameObject(BootstrapRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Stage1 Core Bootstrap");

            GameObject timeObj = new GameObject("WorldTimeManager");
            timeObj.transform.SetParent(root.transform, false);
            WorldTimeManager timeManager = timeObj.AddComponent<WorldTimeManager>();
            timeManager.EnsureInitialized();

            GameObject gridObj = new GameObject("UnifiedSpatialGrid");
            gridObj.transform.SetParent(root.transform, false);
            UnifiedSpatialGrid spatialGrid = gridObj.AddComponent<UnifiedSpatialGrid>();
            spatialGrid.EnsureInitialized();

            GameObject resourceObj = new GameObject("ResourceManager");
            resourceObj.transform.SetParent(root.transform, false);
            ResourceManager resourceManager = resourceObj.AddComponent<ResourceManager>();
            resourceManager.EnsureInitialized();

            GameObject narrativeObj = new GameObject("NarrativeEventEngine");
            narrativeObj.transform.SetParent(root.transform, false);
            NarrativeEventEngine narrativeEngine = narrativeObj.AddComponent<NarrativeEventEngine>();
            narrativeEngine.InitializeWith(resourceManager);

            GameObject civilObj = new GameObject("CivilBuildingSimulator");
            civilObj.transform.SetParent(root.transform, false);
            CivilBuildingSimulator civilSim = civilObj.AddComponent<CivilBuildingSimulator>();
            civilSim.InitializeWith(resourceManager, spatialGrid);

            // 创建一块与 128x128 空间场等大的平面，直接在 Scene/Game 视图预览动态热力图 Texture2D
            GameObject previewQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            previewQuad.name = "SpatialHeatmap_PreviewQuad";
            previewQuad.transform.SetParent(gridObj.transform, false);
            float extent = spatialGrid.WorldExtent;
            Vector3 center = spatialGrid.GridOrigin + new Vector3(extent * 0.5f, 0.05f, extent * 0.5f);
            previewQuad.transform.position = center;
            previewQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            previewQuad.transform.localScale = new Vector3(extent, extent, 1f);

            MeshRenderer renderer = previewQuad.GetComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Texture")
                ?? Shader.Find("Sprites/Default");

            if (renderer != null && shader != null)
            {
                Material previewMat = new Material(shader) { name = "SpatialHeatmap_PreviewMat" };
                Texture2D heatmap = spatialGrid.UpdateAndGetHeatmapTexture(GridLayerType.WaterVein);
                if (previewMat.HasProperty("_BaseMap"))
                {
                    previewMat.SetTexture("_BaseMap", heatmap);
                }
                else
                {
                    previewMat.mainTexture = heatmap;
                }
                renderer.sharedMaterial = previewMat;
            }

            // 自动调整 Main Camera 俯视完整 256m x 256m 热力图平面
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Undo.RecordObject(mainCam.transform, "Frame Stage1 Heatmap Camera");
                mainCam.transform.position = new Vector3(center.x, extent * 1.15f, center.z);
                mainCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                mainCam.farClipPlane = Mathf.Max(mainCam.farClipPlane, extent * 4f);
            }

            Selection.activeGameObject = gridObj;
            Debug.Log("[FrontierBastion] 已创建干净的阶段一核心验证骨架（已自动清理重复节点并将主相机对准 128x128 热力图俯视角）。");
        }

        [MenuItem("FrontierBastion/阶段一/一键运行底层核心自检 (Console输出)")]
        public static void RunStage1SelfDiagnostics()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[FrontierBastion 自检] 请先退出 PlayMode 再运行自检，以免清空运行中场景的 EventBus 订阅。");
                return;
            }

            List<string> results = new List<string>();
            int passed = 0;
            int failed = 0;

            void RunCase(string name, Action testBody)
            {
                EventBus.ClearAll();
                try
                {
                    testBody();
                    passed++;
                    results.Add($"[PASS] {name}");
                }
                catch (Exception ex)
                {
                    failed++;
                    results.Add($"[FAIL] {name} -> {ex.Message}");
                }
                finally
                {
                    EventBus.ClearAll();
                }
            }

            RunCase("EventBus 强类型发布/退订/防重入", () =>
            {
                int sum = 0;
                Action<OnTimeScaleChanged> selfUnsub = null;
                selfUnsub = evt =>
                {
                    sum += (int)evt.SpeedMultiplier;
                    EventBus.Unsubscribe(selfUnsub);
                };
                EventBus.Subscribe(selfUnsub);
                EventBus.Publish(new OnTimeScaleChanged(TimeSpeedPreset.Fast2x, 2f, false));
                EventBus.Publish(new OnTimeScaleChanged(TimeSpeedPreset.Ultra3x, 3f, false));
                if (sum != 2) throw new Exception($"期望 sum=2，实际={sum}");
            });

            RunCase("WorldTimeManager 12分钟/日 + 暂停/2x/3x变速 + 360天四季大劫 + 温度/风向边界", () =>
            {
                GameObject obj = new GameObject("Diag_WorldTime");
                try
                {
                    WorldTimeManager tm = obj.AddComponent<WorldTimeManager>();
                    tm.Configure(WorldClimateConfig.CreateDefault(), day: 1, shichen: ShichenType.Mao, speed: TimeSpeedPreset.Normal1x);

                    int ticks = 0;
                    int calamityCount = 0;
                    bool frozeInWinter = false;
                    float minT = float.MaxValue;
                    float maxT = float.MinValue;

                    EventBus.Subscribe<OnHourTick>(t =>
                    {
                        ticks++;
                        minT = Mathf.Min(minT, t.AmbientTemperatureCelsius);
                        maxT = Mathf.Max(maxT, t.AmbientTemperatureCelsius);
                        if (t.Season == SeasonType.Winter && t.IsRiverFrozen) frozeInWinter = true;
                        if (Mathf.Abs(t.WindDirection.magnitude - 1f) > 0.01f)
                            throw new Exception($"风向向量未归一化：{t.WindDirection}");
                    });
                    EventBus.Subscribe<OnGreatCalamityReached>(_ => calamityCount++);

                    // 720s @ 1x = 12 时辰 = 1天
                    tm.Tick(720f);
                    if (ticks != 12 || tm.TotalDaysElapsed != 2)
                        throw new Exception($"1x 推进异常：ticks={ticks}, day={tm.TotalDaysElapsed}");

                    // 暂停不推进
                    tm.SetSpeedPreset(TimeSpeedPreset.Paused);
                    tm.Tick(600f);
                    if (ticks != 12) throw new Exception("暂停状态仍推进了时间");

                    // 3x 速度 60s = 3 时辰
                    tm.SetSpeedPreset(TimeSpeedPreset.Ultra3x);
                    tm.Tick(60f);
                    if (ticks != 15) throw new Exception($"3x 推进异常：ticks={ticks}");

                    // 跑满全年至第 360 天
                    tm.AdvanceDays(358);
                    if (tm.TotalDaysElapsed != 360 || tm.GreatCalamityDaysRemaining != 0 || calamityCount != 1)
                        throw new Exception($"360天大劫异常：day={tm.TotalDaysElapsed}, rem={tm.GreatCalamityDaysRemaining}, calamity={calamityCount}");

                    if (minT < -30f || maxT > 32f || !frozeInWinter)
                        throw new Exception($"气候区间异常：min={minT:F1}°C, max={maxT:F1}°C, frozeInWinter={frozeInWinter}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            });

            RunCase("UnifiedSpatialGrid 128x128 四层读写 + 径向衰减 + Texture2D 热力图 + EventBus 零单例联动", () =>
            {
                GameObject gridObj = new GameObject("Diag_Grid");
                GameObject timeObj = new GameObject("Diag_Time");
                try
                {
                    UnifiedSpatialGrid grid = gridObj.AddComponent<UnifiedSpatialGrid>();
                    SpatialGridConfig cfg = SpatialGridConfig.CreateDefault();
                    cfg.pushToGlobalShaderProperties = false;
                    grid.Configure(cfg);
                    grid.RegisterEventSubscriptions();

                    Vector3 center = grid.GridToWorldCenter(64, 64);
                    EventBus.Publish(new ApplySpatialInfluenceEvent(GridLayerType.FireHazard, center, 20f, 60f, RadialFalloffMode.Linear));

                    float cVal = grid.GetValue(GridLayerType.FireHazard, 64, 64);
                    float midVal = grid.GetValue(GridLayerType.FireHazard, 69, 64);
                    if (Mathf.Abs(cVal - 70f) > 0.05f || Mathf.Abs(midVal - 40f) > 0.05f)
                        throw new Exception($"径向线性衰减异常：center={cVal:F2}, mid={midVal:F2}");

                    Texture2D tex = grid.UpdateAndGetHeatmapTexture(GridLayerType.FireHazard);
                    if (tex == null || tex.width != 128 || tex.height != 128)
                        throw new Exception("动态热力图 Texture2D 尺寸异常");

                    // 测试寒冬时辰通过 EventBus 自动影响空间场取暖层
                    grid.SetValue(GridLayerType.WarmthCoverage, 64, 64, 20f);
                    WorldTimeManager tm = timeObj.AddComponent<WorldTimeManager>();
                    tm.Configure(WorldClimateConfig.CreateDefault());
                    tm.JumpToDay(320, ShichenType.Yin);

                    float cooledWarmth = grid.GetValue(GridLayerType.WarmthCoverage, 64, 64);
                    if (cooledWarmth >= 20f)
                        throw new Exception($"严冬时辰未通过 EventBus 冷却空间取暖场：warmth={cooledWarmth:F2}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(gridObj);
                    UnityEngine.Object.DestroyImmediate(timeObj);
                }
            });

            string report = $"[FrontierBastion 阶段一自检完成] 通过 {passed} / {passed + failed}\n" + string.Join("\n", results);
            if (failed == 0)
            {
                Debug.Log(report);
            }
            else
            {
                Debug.LogError(report);
            }
        }
    }
}
