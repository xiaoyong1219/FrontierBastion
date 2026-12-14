using FrontierBastion.Core;
using FrontierBastion.Narrative;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class AtmosphereAndNarrativeExpansionTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown() => EventBus.ClearAll();

        [Test]
        public void DynamicAtmosphere_AppliesSunsetAndNightPresetsWithoutErrors()
        {
            GameObject lightGo = new GameObject("TestSun");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;

            GameObject ctrlGo = new GameObject("TestAtmosphere");
            DynamicAtmosphereController ctrl = ctrlGo.AddComponent<DynamicAtmosphereController>();
            ctrl.sunLight = sun;

            ctrl.ApplyPresetImmediate(AtmospherePreset.Sunset);
            Assert.Greater(sun.intensity, 1.0f, "残阳夕照方向光强度应保持清晰明亮");
            Assert.Greater(sun.color.r, sun.color.b, "残阳夕照应偏暖金红色");

            ctrl.ApplyPresetImmediate(AtmospherePreset.WinterNight);
            Assert.Greater(sun.color.b, sun.color.r, "朔雪寒夜月光应偏冷蓝银色");
            Assert.IsTrue(RenderSettings.fog, "北境雪谷远雾应始终启用");

            Object.DestroyImmediate(ctrlGo);
            Object.DestroyImmediate(lightGo);
        }

        [Test]
        public void ExpandedEventsJson_LoadsTwelveRichFrontierEventsAndTriggersSunsetOath()
        {
            GameObject resGo = new GameObject("TestRes");
            ResourceManager res = resGo.AddComponent<ResourceManager>();
            res.ResetToProfile(InitialResourceProfile.CreateDefault());
            res.SetDailyUpkeepEnabled(false);

            GameObject narGo = new GameObject("TestNar");
            NarrativeEventEngine engine = narGo.AddComponent<NarrativeEventEngine>();
            engine.InitializeWith(res, rawJsonContent: null, seed: 42);
            engine.RegisterEventSubscriptions();

            Assert.GreaterOrEqual(engine.LoadedEvents.Count, 12, "长篇边塞事件库应至少包含 12 个深度分支事件");

            EventBus.Publish(new OnDayChanged(2, 1, 2, 2, SeasonType.Spring, 358));
            EventBus.Publish(new OnDuskTriggered(2, SeasonType.Spring, 4f));

            Assert.IsNotNull(engine.ActiveEvent, "开局第 2 天黄昏应触发【残阳祭旗】事件");
            Assert.AreEqual("EVT_006_FIRST_SUNSET_OATH", engine.ActiveEvent.EventId);

            Object.DestroyImmediate(narGo);
            Object.DestroyImmediate(resGo);
        }
    }
}
