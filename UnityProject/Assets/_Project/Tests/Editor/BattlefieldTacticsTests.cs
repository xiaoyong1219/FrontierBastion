using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class BattlefieldTacticsTests
    {
        private GameObject _root;
        private ResourceManager _rm;
        private UnifiedSpatialGrid _grid;
        private FrontierBattlefieldController _bf;
        private SquadFormationController _enemyValleyCavalry;
        private SquadFormationController _friendlyWallCrossbow;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_BattlefieldRoot");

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

            _bf = _root.AddComponent<FrontierBattlefieldController>();
            _bf.InitializeWith(_rm);
            _bf.RegisterEventSubscriptions();

            GameObject enemyObj = new GameObject("Enemy_RiverCavalry");
            enemyObj.transform.SetParent(_root.transform, false);
            enemyObj.transform.position = new Vector3(128f, 0.5f, 60f); // 底层冰河层
            _enemyValleyCavalry = enemyObj.AddComponent<SquadFormationController>();
            _enemyValleyCavalry.faction = SquadFaction.NorthernHorde;
            _enemyValleyCavalry.unitCount = 20;
            _enemyValleyCavalry.EnsureInitialized();
            _bf.RegisterSquad(_enemyValleyCavalry);

            GameObject friendlyObj = new GameObject("Friendly_TopWall");
            friendlyObj.transform.SetParent(_root.transform, false);
            friendlyObj.transform.position = new Vector3(128f, 28f, 60f); // 顶层绝壁长城
            _friendlyWallCrossbow = friendlyObj.AddComponent<SquadFormationController>();
            _friendlyWallCrossbow.faction = SquadFaction.PlayerFrontierArmy;
            _friendlyWallCrossbow.unitCount = 18;
            _friendlyWallCrossbow.EnsureInitialized();
            _bf.RegisterSquad(_friendlyWallCrossbow);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void WinterFreezeAndAncientCoreIceMineDetonation_SinksValleyCavalryAndConsumesOneCore()
        {
            // 1. 严冬 -20°C 触发冰河封冻
            EventBus.Publish(new OnHourTick(315, 1, 315, 45, SeasonType.Winter, ShichenType.Yin, DayPhaseType.Night,
                45, -20f, true, true, Vector2.down, 0f, WindCompassDirection.North, 0.7f));
            Assert.IsTrue(_bf.IsRiverFrozen);

            // 2. 通过 EventBus 激活【引爆冰河暗雷】消耗 1 枚不可再生天工核心
            OnAncientCoreOverloaded captured = default;
            EventBus.Subscribe<OnAncientCoreOverloaded>(evt => captured = evt);

            EventBus.Publish(new TriggerAncientCoreOverloadCommand(
                AncientCoreAbilityType.DetonateRiverIceMines,
                new Vector3(128f, 0f, 60f),
                effectRadius: 30f));

            Assert.AreEqual(2, _rm.GetResource(ResourceType.CoresLeft));
            Assert.AreEqual(2, captured.CoresRemaining);
            Assert.AreEqual(20, captured.EnemiesAffected);
            Assert.AreEqual(0, _enemyValleyCavalry.AliveSoldierCount, "踏冰敌骑应整队沉入冰河");
            Assert.AreEqual(18, _friendlyWallCrossbow.AliveSoldierCount, "顶层长城我军应毫发无伤");
            Assert.IsTrue(_bf.IsRiverIceShattered);
            Assert.IsFalse(_bf.IsRiverFrozen);
        }

        [Test]
        public void BarbicanIronGateToggle_BroadcastsStateChange()
        {
            bool? lastClosed = null;
            EventBus.Subscribe<OnBarbicanGateStateChanged>(e => lastClosed = e.IsClosed);

            Assert.IsTrue(_bf.IsBarbicanGateClosed);
            _bf.ToggleBarbicanGate();
            Assert.IsFalse(_bf.IsBarbicanGateClosed);
            Assert.AreEqual(false, lastClosed);

            _bf.ToggleBarbicanGate();
            Assert.IsTrue(_bf.IsBarbicanGateClosed);
            Assert.AreEqual(true, lastClosed);
        }
    }
}
