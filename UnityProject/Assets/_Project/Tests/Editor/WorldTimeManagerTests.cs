using System.Collections.Generic;
using FrontierBastion.Core;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class WorldTimeManagerTests
    {
        private GameObject _hostObject;
        private WorldTimeManager _timeManager;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _hostObject = new GameObject("Test_WorldTimeManager");
            _timeManager = _hostObject.AddComponent<WorldTimeManager>();
            _timeManager.Configure(WorldClimateConfig.CreateDefault(), day: 1, shichen: ShichenType.Mao, speed: TimeSpeedPreset.Normal1x);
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
        public void TwelveMinutesAt1x_AdvancesExactlyTwelveShichenAndOneDay()
        {
            int hourTicks = 0;
            int dayChanges = 0;
            EventBus.Subscribe<OnHourTick>(_ => hourTicks++);
            EventBus.Subscribe<OnDayChanged>(_ => dayChanges++);

            // 12 分钟 = 720 秒 = 1 游戏日 = 12 时辰
            _timeManager.Tick(720f);

            Assert.AreEqual(12, hourTicks);
            Assert.AreEqual(1, dayChanges);
            Assert.AreEqual(2, _timeManager.TotalDaysElapsed);
            Assert.AreEqual(ShichenType.Mao, _timeManager.CurrentShichen);
            Assert.AreEqual(358, _timeManager.GreatCalamityDaysRemaining);
        }

        [Test]
        public void SpeedPresets_Pause1x2x3x_ScaleTimeAccurately()
        {
            int hourTicks = 0;
            EventBus.Subscribe<OnHourTick>(_ => hourTicks++);

            // 暂停不推进
            _timeManager.SetSpeedPreset(TimeSpeedPreset.Paused);
            _timeManager.Tick(300f);
            Assert.AreEqual(0, hourTicks);

            // 2x 速度：30 秒真实时间 = 1 时辰
            _timeManager.SetSpeedPreset(TimeSpeedPreset.Fast2x);
            _timeManager.Tick(30f);
            Assert.AreEqual(1, hourTicks);

            // 3x 速度：60 秒真实时间 = 3 时辰
            _timeManager.SetSpeedPreset(TimeSpeedPreset.Ultra3x);
            _timeManager.Tick(60f);
            Assert.AreEqual(4, hourTicks);
        }

        [Test]
        public void FullYearCycle_TransitionsAllFourSeasonsAndTriggersDay360Calamity()
        {
            List<SeasonType> seasonsEntered = new List<SeasonType>();
            int duskCount = 0;
            int calamityTriggeredCount = 0;

            EventBus.Subscribe<OnSeasonChanged>(evt => seasonsEntered.Add(evt.CurrentSeason));
            EventBus.Subscribe<OnDuskTriggered>(_ => duskCount++);
            EventBus.Subscribe<OnGreatCalamityReached>(_ => calamityTriggeredCount++);

            Assert.AreEqual(SeasonType.Spring, _timeManager.CurrentSeason);
            Assert.AreEqual(359, _timeManager.GreatCalamityDaysRemaining);

            // 推进 359 天到达第 360 天
            _timeManager.AdvanceDays(359);

            Assert.AreEqual(360, _timeManager.TotalDaysElapsed);
            Assert.AreEqual(SeasonType.Winter, _timeManager.CurrentSeason);
            Assert.AreEqual(0, _timeManager.GreatCalamityDaysRemaining);
            Assert.AreEqual(1, calamityTriggeredCount);
            Assert.AreEqual(359, duskCount);
            CollectionAssert.AreEqual(
                new[] { SeasonType.Summer, SeasonType.Autumn, SeasonType.Winter },
                seasonsEntered);
        }

        [Test]
        public void FullYearClimate_RespectsTemperatureBoundsRiverFreezeAndValidWind()
        {
            float globalMin = float.MaxValue;
            float globalMax = float.MinValue;
            bool sawFrozenRiverInWinter = false;

            EventBus.Subscribe<OnHourTick>(tick =>
            {
                if (tick.AmbientTemperatureCelsius < globalMin) globalMin = tick.AmbientTemperatureCelsius;
                if (tick.AmbientTemperatureCelsius > globalMax) globalMax = tick.AmbientTemperatureCelsius;

                Assert.GreaterOrEqual(tick.AmbientTemperatureCelsius, WorldTimeManager.MinAmbientTempCelsius);
                Assert.LessOrEqual(tick.AmbientTemperatureCelsius, WorldTimeManager.MaxAmbientTempCelsius);

                Assert.AreEqual(1f, tick.WindDirection.magnitude, 0.001f);
                Assert.GreaterOrEqual(tick.WindStrength, 0f);
                Assert.LessOrEqual(tick.WindStrength, 1f);

                if (tick.Season == SeasonType.Winter && tick.IsRiverFrozen)
                {
                    sawFrozenRiverInWinter = true;
                }
            });

            _timeManager.AdvanceDays(360);

            Assert.GreaterOrEqual(globalMin, -30f);
            Assert.LessOrEqual(globalMax, 32f);
            Assert.Less(globalMin, -15f, "冬季应跌破 -15°C 河道封冻线");
            Assert.Greater(globalMax, 24f, "夏季应达到炎热高温区间");
            Assert.IsTrue(sawFrozenRiverInWinter, "冬季必须触发 IsRiverFrozen = true 状态");
        }
    }
}
