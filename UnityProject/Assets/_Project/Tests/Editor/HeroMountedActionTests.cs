using FrontierBastion.Combat;
using FrontierBastion.Core;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class HeroMountedActionTests
    {
        private GameObject _root;
        private HeroMountedController _hero;
        private SquadFormationController _enemySquad;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_MountedHeroRoot");

            GameObject heroGo = new GameObject("Hero");
            heroGo.transform.SetParent(_root.transform, false);
            heroGo.transform.position = new Vector3(128f, 0f, 50f);
            heroGo.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            _hero = heroGo.AddComponent<HeroMountedController>();
            _hero.SetControlActive(true, HeroId.HERO_GENERAL, null);

            GameObject enemyGo = new GameObject("Enemy");
            enemyGo.transform.SetParent(_root.transform, false);
            enemyGo.transform.position = new Vector3(128f, 0f, 56f); // 位于主将前方 6m 劈砍范围内
            _enemySquad = enemyGo.AddComponent<SquadFormationController>();
            _enemySquad.faction = SquadFaction.NorthernHorde;
            _enemySquad.unitCount = 20;
            _enemySquad.EnsureInitialized();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void MountedSlash_KillsNearbyHostileSoldiersAndTracksHeroKills()
        {
            int kills = _hero.PerformMountedSlash(new[] { _enemySquad });
            Assert.Greater(kills, 0, "骑马横扫劈砍应击杀前方敌军");
            Assert.AreEqual(kills, _hero.TotalHeroKills);
            Assert.AreEqual(20 - kills, _enemySquad.AliveSoldierCount);
        }

        [Test]
        public void HeroUltimate_DealsHeavyAreaDamageAndSetsCooldown()
        {
            int before = _enemySquad.AliveSoldierCount;
            int kills = _hero.PerformHeroUltimate(new[] { _enemySquad });

            Assert.GreaterOrEqual(kills, 4, "F2 重甲陌刀将【不动如山】绝技应造成高额范围斩杀");
            Assert.Less(_enemySquad.AliveSoldierCount, before);
            Assert.Greater(_hero.UltimateCooldownRemaining, 4f);
        }

        [Test]
        public void VisualAssetCatalog_ReturnsNullSafelyWhenUnassignedForProceduralFallback()
        {
            VisualAssetCatalog catalog = ScriptableObject.CreateInstance<VisualAssetCatalog>();
            try
            {
                Assert.IsNull(catalog.mountedHeroPrefab);
                Assert.IsNull(catalog.GetBuildingPrefab(CivilBuildingType.WarmthBrazier));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }
    }
}
