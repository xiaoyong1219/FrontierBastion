using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class UnifiedSpatialGridTests
    {
        private GameObject _hostObject;
        private UnifiedSpatialGrid _grid;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _hostObject = new GameObject("Test_UnifiedSpatialGrid");
            _grid = _hostObject.AddComponent<UnifiedSpatialGrid>();

            SpatialGridConfig cfg = SpatialGridConfig.CreateDefault();
            cfg.pushToGlobalShaderProperties = false;
            _grid.Configure(cfg);
        }

        [TearDown]
        public void TearDown()
        {
            if (_hostObject != null)
            {
                Object.DestroyImmediate(_hostObject);
            }
            EventBus.ClearAll();
        }

        [Test]
        public void Initialization_Creates128x128LayersWithinGddBounds()
        {
            Assert.AreEqual(128, _grid.GridSize);
            Assert.AreEqual(256f, _grid.WorldExtent, 0.001f);

            SpatialLayerStats waterStats = _grid.ComputeLayerStats(GridLayerType.WaterVein);
            SpatialLayerStats fireStats = _grid.ComputeLayerStats(GridLayerType.FireHazard);
            SpatialLayerStats soilStats = _grid.ComputeLayerStats(GridLayerType.SoilFertility);
            SpatialLayerStats warmthStats = _grid.ComputeLayerStats(GridLayerType.WarmthCoverage);

            Assert.AreEqual(128 * 128, waterStats.TotalCells);
            Assert.GreaterOrEqual(waterStats.Min, 5f);
            Assert.LessOrEqual(waterStats.Max, 100f);

            Assert.AreEqual(10f, fireStats.Average, 0.001f);
            Assert.GreaterOrEqual(soilStats.Min, 20f);
            Assert.LessOrEqual(soilStats.Max, 100f);
            Assert.AreEqual(0f, warmthStats.Average, 0.001f);
        }

        [Test]
        public void ApplyRadialInfluence_AppliesLinearFalloffAndClampsProperly()
        {
            Vector3 center = _grid.GridToWorldCenter(64, 64);
            float beforeCenter = _grid.GetValue(GridLayerType.FireHazard, 64, 64);
            float beforeMid = _grid.GetValue(GridLayerType.FireHazard, 69, 64);   // 距离 5 格 = 10m
            float beforeOutside = _grid.GetValue(GridLayerType.FireHazard, 80, 64); // 距离 16 格 = 32m

            _grid.ApplyRadialInfluence(GridLayerType.FireHazard, center, worldRadius: 20f, deltaCenterValue: 60f, RadialFalloffMode.Linear);

            float afterCenter = _grid.GetValue(GridLayerType.FireHazard, 64, 64);
            float afterMid = _grid.GetValue(GridLayerType.FireHazard, 69, 64);
            float afterOutside = _grid.GetValue(GridLayerType.FireHazard, 80, 64);

            Assert.AreEqual(beforeCenter + 60f, afterCenter, 0.01f);
            Assert.AreEqual(beforeMid + 30f, afterMid, 0.01f);
            Assert.AreEqual(beforeOutside, afterOutside, 0.001f);

            // 验证寒冬取暖层独立范围 [-30, +30]
            _grid.ApplyRadialInfluence(GridLayerType.WarmthCoverage, center, worldRadius: 10f, deltaCenterValue: -100f);
            Assert.AreEqual(-30f, _grid.GetValue(GridLayerType.WarmthCoverage, 64, 64), 0.001f);

            _grid.ApplyRadialInfluence(GridLayerType.WarmthCoverage, center, worldRadius: 10f, deltaCenterValue: 120f);
            Assert.AreEqual(30f, _grid.GetValue(GridLayerType.WarmthCoverage, 64, 64), 0.001f);
        }

        [Test]
        public void UpdateAndGetHeatmapTexture_ReturnsValid128x128TextureReflectingChanges()
        {
            Texture2D beforeTex = _grid.UpdateAndGetHeatmapTexture(GridLayerType.FireHazard);
            Assert.IsNotNull(beforeTex);
            Assert.AreEqual(128, beforeTex.width);
            Assert.AreEqual(128, beforeTex.height);
            Color beforePixel = beforeTex.GetPixel(64, 64);

            Vector3 center = _grid.GridToWorldCenter(64, 64);
            _grid.ApplyRadialInfluence(GridLayerType.FireHazard, center, worldRadius: 12f, deltaCenterValue: 85f);
            Texture2D afterTex = _grid.UpdateAndGetHeatmapTexture(GridLayerType.FireHazard);
            Color afterPixel = afterTex.GetPixel(64, 64);

            // 高火险区域红色通道应显著升高
            Assert.Greater(afterPixel.r, beforePixel.r + 0.3f);
        }

        [Test]
        public void EventBusDecoupledIntegration_InfluenceAndHourTickUpdateGridWithoutSingleton()
        {
            _grid.RegisterEventSubscriptions();

            int updatedEventCount = 0;
            EventBus.Subscribe<OnSpatialGridUpdated>(_ => updatedEventCount++);

            Vector3 center = _grid.GridToWorldCenter(32, 32);
            EventBus.Publish(new ApplySpatialInfluenceEvent(
                GridLayerType.WarmthCoverage,
                center,
                worldRadius: 14f,
                deltaCenterValue: 22f));

            Assert.AreEqual(22f, _grid.GetValue(GridLayerType.WarmthCoverage, 32, 32), 0.01f);
            Assert.GreaterOrEqual(updatedEventCount, 1);

            // 验证 WorldTimeManager 与 UnifiedSpatialGrid 仅通过 EventBus 联动，零单例引用
            GameObject timeObj = new GameObject("Test_TimeLink");
            try
            {
                WorldTimeManager timeManager = timeObj.AddComponent<WorldTimeManager>();
                timeManager.Configure(WorldClimateConfig.CreateDefault(), day: 1, shichen: ShichenType.Mao);

                float warmthBeforeWinter = _grid.GetValue(GridLayerType.WarmthCoverage, 32, 32);
                timeManager.JumpToDay(320, ShichenType.Yin); // 严冬深夜，环境温度低于 -15°C
                float warmthAfterWinterTick = _grid.GetValue(GridLayerType.WarmthCoverage, 32, 32);

                Assert.Less(warmthAfterWinterTick, warmthBeforeWinter, "寒冬时辰脉冲应通过 EventBus 降低空间场取暖余温");
            }
            finally
            {
                _grid.UnregisterEventSubscriptions();
                Object.DestroyImmediate(timeObj);
            }
        }
    }
}
