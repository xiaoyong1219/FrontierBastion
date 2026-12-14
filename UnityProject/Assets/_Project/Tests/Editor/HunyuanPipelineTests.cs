using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class HunyuanPipelineTests
    {
        private GameObject _root;
        private VisualAssetCatalog _catalog;
        private GameObject _dummySoldierPrefab;
        private GameObject _dummyBuildingPrefab;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_HunyuanSwapRoot");
            _catalog = ScriptableObject.CreateInstance<VisualAssetCatalog>();

            _dummySoldierPrefab = new GameObject("Hunyuan_Modao_Mock");
            _dummySoldierPrefab.AddComponent<MeshFilter>();
            _dummyBuildingPrefab = new GameObject("Hunyuan_Well_Mock");
            _dummyBuildingPrefab.AddComponent<MeshFilter>();

            _catalog.frontierModaoSoldierPrefab = _dummySoldierPrefab;
            _catalog.deepStoneWellPrefab = _dummyBuildingPrefab;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_dummySoldierPrefab != null) Object.DestroyImmediate(_dummySoldierPrefab);
            if (_dummyBuildingPrefab != null) Object.DestroyImmediate(_dummyBuildingPrefab);
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            EventBus.ClearAll();
        }

        [Test]
        public void VisualAssetCatalog_ResolvesSoldierAndBuildingSlotsCorrectly()
        {
            Assert.AreSame(_dummySoldierPrefab, _catalog.GetSoldierPrefab(SquadFaction.PlayerFrontierArmy, FormationStance.HoldGround));
            Assert.IsNull(_catalog.GetSoldierPrefab(SquadFaction.PlayerFrontierArmy, FormationStance.Volley));
            Assert.AreSame(_dummyBuildingPrefab, _catalog.GetBuildingPrefab(CivilBuildingType.DeepStoneWell));
        }

        [Test]
        public void SquadFormationController_HotSwapsToHunyuanPrefabWhenAssigned()
        {
            GameObject anchor = new GameObject("SquadAnchor");
            anchor.transform.SetParent(_root.transform, false);
            SquadFormationController sq = anchor.AddComponent<SquadFormationController>();
            sq.faction = SquadFaction.PlayerFrontierArmy;
            sq.currentStance = FormationStance.HoldGround;
            sq.unitCount = 12;
            sq.assetCatalog = _catalog;
            sq.EnsureInitialized();
            sq.SpawnGreyboxSoldiers(Color.blue);

            Assert.AreEqual(12, sq.AliveSoldierCount);
            Transform firstSoldier = _root.transform.Find("Soldier_00");
            Assert.IsNotNull(firstSoldier);
            Assert.IsNotNull(firstSoldier.GetComponent<MeshFilter>(), "接入混元3D槽位后应直接实例化自定义模型 Prefab");
        }

        [Test]
        public void CivilBuildingPlacer_HotSwapsToHunyuanBuildingPrefabWhenAssigned()
        {
            GameObject placed = CivilBuildingPlacer.SpawnBuildingVisual(
                CivilBuildingType.DeepStoneWell,
                new Vector3(100f, 12f, 170f),
                _root.transform,
                _catalog);

            Assert.IsNotNull(placed);
            Assert.IsNotNull(placed.GetComponent<MeshFilter>(), "接入混元3D建筑槽位后应直接实例化自定义建筑 Prefab");
        }
    }
}
