using FrontierBastion.Core;
using FrontierBastion.Narrative;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class NarrativeEventEngineTests
    {
        private GameObject _root;
        private ResourceManager _rm;
        private NarrativeEventEngine _engine;
        private UnifiedSpatialGrid _grid;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_NarrativeRoot");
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

            _engine = _root.AddComponent<NarrativeEventEngine>();
            _engine.InitializeWith(_rm, rawJsonContent: null, seed: 42);
            _engine.RegisterEventSubscriptions();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void LoadsRealEventsJson_WithAllSixGddNarrativeEvents()
        {
            Assert.GreaterOrEqual(_engine.LoadedEvents.Count, 6);
        }

        [Test]
        public void SnowKnockEvent_TriggersOnDuskAndChainsDelayedArsonOntoSpatialGrid()
        {
            // 满足 EVT_001_SNOW_KNOCK 条件：第 8~25 天 且 粮草 <= 150
            _rm.SetResource(ResourceType.Food, 120);
            EventBus.Publish(new OnDayChanged(10, 1, 10, 10, SeasonType.Spring, 350));

            int triggeredCount = 0;
            EventBus.Subscribe<OnNarrativeEventTriggered>(_ => triggeredCount++);

            EventBus.Publish(new OnDuskTriggered(10, SeasonType.Spring, 5f));

            Assert.AreEqual(1, triggeredCount);
            Assert.IsNotNull(_engine.ActiveEvent);
            Assert.AreEqual("EVT_001_SNOW_KNOCK", _engine.ActiveEvent.EventId);

            // 选择 C1_OPEN_GATE 并传入 deterministicRollOverride = 0.1f（<= 0.3 必然调度 3 天后细作纵火）
            bool resolved = _engine.ResolveActiveChoice("C1_OPEN_GATE", deterministicRollOverride: 0.1f);
            Assert.IsTrue(resolved);
            Assert.AreEqual(40, _rm.GetResource(ResourceType.Food)); // 120 - 80
            Assert.AreEqual(83, _rm.GetResource(ResourceType.Morale)); // 65 + 18
            Assert.AreEqual(75, _rm.GetResource(ResourceType.Population)); // 60 + 15
            Assert.AreEqual(60, _rm.GetHeroAffinity(HeroId.HERO_GENERAL));
            Assert.AreEqual(45, _rm.GetHeroAffinity(HeroId.HERO_SPY));
            Assert.IsTrue(_rm.HasFlag("REFUGEES_ACCEPTED"));
            Assert.AreEqual(1, _engine.PendingDelayedEvents.Count);
            Assert.AreEqual(13, _engine.PendingDelayedEvents[0].TriggerOnDay);

            // 推进到第 13 天黄昏，延时细作纵火事件应优先触发并点燃空间影响场火险层
            EventBus.Publish(new OnDayChanged(13, 1, 13, 13, SeasonType.Spring, 347));
            EventBus.Publish(new OnDuskTriggered(13, SeasonType.Spring, 8f));
            Assert.IsNotNull(_engine.ActiveEvent);
            Assert.AreEqual("EVT_001B_SPY_ARSON", _engine.ActiveEvent.EventId);

            float fireBefore = _grid.GetValue(GridLayerType.FireHazard, new Vector3(128f, 0f, 128f));
            Assert.IsTrue(_engine.ResolveActiveChoice("C1_DEPLOY_FIREWATCH"));
            float fireAfter = _grid.GetValue(GridLayerType.FireHazard, new Vector3(128f, 0f, 128f));

            Assert.Greater(fireAfter, fireBefore + 50f, "细作纵火事件必须通过 EventBus 在 UnifiedSpatialGrid 点燃火险");
        }

        [Test]
        public void PostBattleAmputationEvent_ConsumesAncientCoreAndSetsMechanicalArmFlag()
        {
            EventBus.Publish(new OnBattleEndedEvent(isVictory: true, friendlyCasualties: 20, enemyCasualties: 120, generalCriticallyInjured: true));

            Assert.IsNotNull(_engine.ActiveEvent);
            Assert.AreEqual("EVT_004_AMP_SURGERY", _engine.ActiveEvent.EventId);
            Assert.AreEqual(9, _rm.GetResource(ResourceType.Wounded)); // 20 * 0.45 = 9

            Assert.IsTrue(_engine.ResolveActiveChoice("C1_USE_CORE_PROSTHETIC"));
            Assert.AreEqual(2, _rm.GetResource(ResourceType.CoresLeft));
            Assert.AreEqual(80, _rm.GetHeroAffinity(HeroId.HERO_GENERAL));
            Assert.IsTrue(_rm.HasFlag("GENERAL_MECHANICAL_ARM"));
        }

        [Test]
        public void EndingEvaluator_EvaluatesAllFiveGddEndingsAccurately()
        {
            // 1. 孤忠擎天
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.SetResource(ResourceType.Morale, 85);
            _rm.SetResource(ResourceType.Suspicion, 30);
            Assert.AreEqual(EndingType.LoyalPillar, EndingEvaluator.Evaluate(_rm).Ending);

            // 2. 另立新朝
            _rm.SetResource(ResourceType.Suspicion, 85);
            Assert.AreEqual(EndingType.NewDynasty, EndingEvaluator.Evaluate(_rm).Ending);

            // 3. 机关永夜
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.SetResource(ResourceType.Morale, 20);
            _rm.SetResource(ResourceType.CoresLeft, 0);
            Assert.AreEqual(EndingType.MechanicalEternalNight, EndingEvaluator.Evaluate(_rm).Ending);

            // 4. 火种西迁
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.SetFlag("EXODUS_ROUTE_ACTIVE", true);
            Assert.AreEqual(EndingType.WestwardExodus, EndingEvaluator.Evaluate(_rm).Ending);

            // 5. 身死道消
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.SetResource(ResourceType.Morale, 0);
            Assert.AreEqual(EndingType.FallenIntoDust, EndingEvaluator.Evaluate(_rm).Ending);
        }
    }
}
