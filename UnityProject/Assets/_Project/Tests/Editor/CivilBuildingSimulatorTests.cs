using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class CivilBuildingSimulatorTests
    {
        private GameObject _root;
        private ResourceManager _rm;
        private UnifiedSpatialGrid _grid;
        private CivilBuildingSimulator _sim;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_CivilSim");
            _rm = _root.AddComponent<ResourceManager>();
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.SetDailyUpkeepEnabled(false);
            _rm.RegisterEventSubscriptions();

            _grid = _root.AddComponent<UnifiedSpatialGrid>();
            SpatialGridConfig cfg = SpatialGridConfig.CreateDefault();
            cfg.pushToGlobalShaderProperties = false;
            cfg.enableHourlyClimateResponse = false;
            _grid.Configure(cfg);
            _grid.RegisterEventSubscriptions();

            _sim = _root.AddComponent<CivilBuildingSimulator>();
            _sim.InitializeWith(_rm, _grid);
            _sim.RegisterEventSubscriptions();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void PlacingBuildings_ModifiesSpatialGridViaEventBus()
        {
            Vector3 kilnPos = _grid.GridToWorldCenter(40, 40);
            Vector3 brazierPos = _grid.GridToWorldCenter(80, 80);

            float fireBefore = _grid.GetValue(GridLayerType.FireHazard, kilnPos);
            float warmthBefore = _grid.GetValue(GridLayerType.WarmthCoverage, brazierPos);

            _sim.PlaceBuilding(CivilBuildingType.CharcoalKiln, kilnPos);
            _sim.PlaceBuilding(CivilBuildingType.WarmthBrazier, brazierPos);

            Assert.Greater(_grid.GetValue(GridLayerType.FireHazard, kilnPos), fireBefore + 15f);
            Assert.Greater(_grid.GetValue(GridLayerType.WarmthCoverage, brazierPos), warmthBefore + 20f);
        }

        [Test]
        public void FarmlandAndWells_RespectWinterFreezeAndDeepStoneWellSurvival()
        {
            Vector3 farmPos = _grid.GridToWorldCenter(60, 60);
            CivilBuildingInstance farm = _sim.PlaceBuilding(CivilBuildingType.Farmland, farmPos);
            CivilBuildingInstance shallowWell = _sim.PlaceBuilding(CivilBuildingType.WaterWell, _grid.GridToWorldCenter(64, 64));
            CivilBuildingInstance deepWell = _sim.PlaceBuilding(CivilBuildingType.DeepStoneWell, _grid.GridToWorldCenter(70, 70));

            int wheatStart = _rm.GetResource(ResourceType.Wheat);
            float fertilityStart = _grid.GetValue(GridLayerType.SoilFertility, farmPos);

            // 春季白昼：农田产粮并消耗肥力
            EventBus.Publish(new OnHourTick(10, 1, 10, 10, SeasonType.Spring, ShichenType.Wu, DayPhaseType.Daytime,
                350, 9f, false, false, Vector2.down, 0f, WindCompassDirection.North, 0.3f));

            Assert.Greater(_rm.GetResource(ResourceType.Wheat), wheatStart);
            Assert.Less(_grid.GetValue(GridLayerType.SoilFertility, farmPos), fertilityStart);
            Assert.IsFalse(shallowWell.IsFrozenOrInactive);

            // 寒冬封河 (-22°C)：农田停产、普通土井冻裂停水、深凿石井正常运转
            int wheatBeforeWinter = _rm.GetResource(ResourceType.Wheat);
            EventBus.Publish(new OnHourTick(320, 1, 320, 50, SeasonType.Winter, ShichenType.Wu, DayPhaseType.Daytime,
                40, -22f, true, true, Vector2.down, 0f, WindCompassDirection.North, 0.8f));

            Assert.AreEqual(wheatBeforeWinter, _rm.GetResource(ResourceType.Wheat));
            Assert.IsTrue(farm.IsFrozenOrInactive);
            Assert.IsTrue(shallowWell.IsFrozenOrInactive);
            Assert.IsFalse(deepWell.IsFrozenOrInactive);
        }

        [Test]
        public void InfirmaryAndMessHall_ProcessSupplyChainsCorrectly()
        {
            _rm.SetResource(ResourceType.Wounded, 5);
            _rm.SetResource(ResourceType.Medicine, 10);
            int popStart = _rm.GetResource(ResourceType.Population);
            int foodStart = _rm.GetResource(ResourceType.Food);

            _sim.PlaceBuilding(CivilBuildingType.Infirmary, _grid.GridToWorldCenter(50, 50));
            _sim.PlaceBuilding(CivilBuildingType.MessHall, _grid.GridToWorldCenter(54, 54));

            EventBus.Publish(new OnHourTick(15, 1, 15, 15, SeasonType.Spring, ShichenType.You, DayPhaseType.Dusk,
                345, 7f, false, false, Vector2.down, 0f, WindCompassDirection.North, 0.25f));

            Assert.AreEqual(4, _rm.GetResource(ResourceType.Wounded));
            Assert.AreEqual(9, _rm.GetResource(ResourceType.Medicine));
            Assert.AreEqual(popStart + 1, _rm.GetResource(ResourceType.Population));
            Assert.AreEqual(foodStart + 6, _rm.GetResource(ResourceType.Food));
        }
    }
}
