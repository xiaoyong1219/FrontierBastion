using FrontierBastion.Core;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class ResourceManagerTests
    {
        private GameObject _host;
        private ResourceManager _rm;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _host = new GameObject("Test_ResourceManager");
            _rm = _host.AddComponent<ResourceManager>();
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.RegisterEventSubscriptions();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            EventBus.ClearAll();
        }

        [Test]
        public void InitialProfile_HasThreeNonRenewableAncientCoresAndClampedMeters()
        {
            Assert.AreEqual(3, _rm.GetResource(ResourceType.CoresLeft));
            Assert.AreEqual(65, _rm.GetResource(ResourceType.Morale));
            Assert.AreEqual(20, _rm.GetResource(ResourceType.Suspicion));
            Assert.AreEqual(50, _rm.GetHeroAffinity(HeroId.HERO_GENERAL));
        }

        [Test]
        public void EventBusCommands_ModifyResourcesFlagsTechsAndClampProperly()
        {
            int resourceEventCount = 0;
            EventBus.Subscribe<OnResourceChanged>(_ => resourceEventCount++);

            EventBus.Publish(new ResourceDeltaCommand(ResourceType.CoresLeft, -1, "Overload"));
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Morale, 500, "HeroicSpeech"));
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Food, -9999, "Famine"));
            EventBus.Publish(new HeroAffinityDeltaCommand(HeroId.HERO_SPY, 25));
            EventBus.Publish(new SetWorldFlagCommand("REFUGEES_ACCEPTED", true));
            EventBus.Publish(new UnlockTechCommand("TECH_REPEATING_CROSSBOW"));

            Assert.AreEqual(2, _rm.GetResource(ResourceType.CoresLeft));
            Assert.AreEqual(100, _rm.GetResource(ResourceType.Morale));
            Assert.AreEqual(0, _rm.GetResource(ResourceType.Food));
            Assert.AreEqual(75, _rm.GetHeroAffinity(HeroId.HERO_SPY));
            Assert.IsTrue(_rm.HasFlag("REFUGEES_ACCEPTED"));
            Assert.IsTrue(_rm.HasTech("TECH_REPEATING_CROSSBOW"));
            Assert.AreEqual(3, resourceEventCount);
        }

        [Test]
        public void DailyUpkeep_ConsumesFoodAndPenalizesMoraleOnStarvation()
        {
            _rm.SetResource(ResourceType.Population, 50);
            _rm.SetResource(ResourceType.Food, 5); // 50人日需10粮，不足将触发断粮惩罚
            int moraleBefore = _rm.GetResource(ResourceType.Morale);

            EventBus.Publish(new OnDayChanged(2, 1, 2, 2, SeasonType.Spring, 358));

            Assert.AreEqual(0, _rm.GetResource(ResourceType.Food));
            Assert.AreEqual(moraleBefore - 8, _rm.GetResource(ResourceType.Morale));
        }
    }
}
