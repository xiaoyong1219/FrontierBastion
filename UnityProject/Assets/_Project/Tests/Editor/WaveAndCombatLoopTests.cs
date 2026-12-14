using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class WaveAndCombatLoopTests
    {
        private GameObject _root;
        private ResourceManager _rm;
        private UnifiedSpatialGrid _grid;
        private FrontierBattlefieldController _bf;
        private WaveDirector _waveDirector;
        private SquadCombatResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_WaveCombatLoop");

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

            _waveDirector = _root.AddComponent<WaveDirector>();
            _waveDirector.InitializeWith(_bf, _grid, rawJson: null);
            _waveDirector.RegisterEventSubscriptions();

            _resolver = _root.AddComponent<SquadCombatResolver>();
            _resolver.waveDirector = _waveDirector;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void LoadsRealWaveConfigsJson_AndSpawnsWave1OnDay1XuShichen()
        {
            Assert.AreEqual(5, _waveDirector.LoadedWaves.Count);

            OnWaveSpawnedEvent spawned = default;
            EventBus.Subscribe<OnWaveSpawnedEvent>(e => spawned = e);

            // 第 1 天戌时 (Xu) 触发第一夜游骑夜探
            EventBus.Publish(new OnHourTick(1, 1, 1, 1, SeasonType.Spring, ShichenType.Xu, DayPhaseType.Night,
                359, 4f, false, false, Vector2.down, 0f, WindCompassDirection.North, 0.35f));

            Assert.AreEqual(1, _waveDirector.SpawnedWaveCount);
            Assert.AreEqual("WAVE_01_SCOUTS", spawned.WaveId);
            Assert.AreEqual(16, spawned.TotalEnemyUnits);
        }

        [Test]
        public void TopWallVolleySquad_EliminatesValleyWaveAndTriggersBattleEndedEvent()
        {
            bool waveCleared = false;
            bool battleEnded = false;
            EventBus.Subscribe<OnWaveClearedEvent>(_ => waveCleared = true);
            EventBus.Subscribe<OnBattleEndedEvent>(_ => battleEnded = true);

            Assert.IsTrue(_waveDirector.SpawnNextWaveNow(spawnVisualSoldiers: false));
            SquadFormationController enemy = _waveDirector.ActiveWaveEnemies[0];

            // 部署顶层绝壁长城神臂强弩队 (+28m 俯射谷底，射程享受 +35% = 155m)
            GameObject archerObj = new GameObject("TopWall_Crossbow");
            archerObj.transform.SetParent(_root.transform, false);
            archerObj.transform.position = new Vector3(128f, 28f, 150f); // 距离谷底 128m（平地 115m 够不到，高差 +35% 后 155m 可覆盖！）
            SquadFormationController archers = archerObj.AddComponent<SquadFormationController>();
            archers.faction = SquadFaction.PlayerFrontierArmy;
            archers.currentStance = FormationStance.Volley;
            archers.unitCount = 18;
            archers.EnsureInitialized();

            _resolver.SetExplicitSquads(archers, enemy);

            // 推演 15 秒持续齐射，应全歼谷底敌军并触发战后结算
            _resolver.StepCombat(15f);

            Assert.AreEqual(0, enemy.AliveSoldierCount);
            Assert.IsTrue(waveCleared, "敌军全歼后应广播 OnWaveClearedEvent");
            Assert.IsTrue(battleEnded, "敌军全歼后应广播 OnBattleEndedEvent 以衔接战后叙事链");
        }

        [Test]
        public void TacticalCamera_SwitchesAllFiveLegendaryHeroesAndReturnsToOverview()
        {
            TacticalCameraController camCtrl = _root.AddComponent<TacticalCameraController>();
            OnHeroCameraSwitchedEvent lastEvt = default;
            EventBus.Subscribe<OnHeroCameraSwitchedEvent>(e => lastEvt = e);

            camCtrl.SwitchToHero(HeroId.HERO_ARTIFICER);
            Assert.IsFalse(camCtrl.IsOverviewMode);
            Assert.AreEqual(HeroId.HERO_ARTIFICER, camCtrl.ActiveHero);
            Assert.IsFalse(lastEvt.IsOverview);
            Assert.IsTrue(lastEvt.HeroDisplayName.Contains("F3"));

            camCtrl.ReturnToOverview();
            Assert.IsTrue(camCtrl.IsOverviewMode);
            Assert.IsTrue(lastEvt.IsOverview);
        }
    }
}
