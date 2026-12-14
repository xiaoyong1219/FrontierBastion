using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class PeasantAndTreeTests
    {
        private GameObject _root;
        private ResourceManager _rm;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_PeasantAndTree");
            _rm = _root.AddComponent<ResourceManager>();
            _rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            _rm.SetDailyUpkeepEnabled(false);
            _rm.RegisterEventSubscriptions();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void ChoppableTree_RequiresThreeHitsAndGrantsWoodViaEventBus()
        {
            int woodBefore = _rm.GetResource(ResourceType.Wood);
            GameObject treeGo = new GameObject("SnowPine");
            treeGo.transform.SetParent(_root.transform, false);
            InteractableTree tree = treeGo.AddComponent<InteractableTree>();
            tree.maxHits = 3;
            tree.woodYield = 18;

            Assert.IsFalse(tree.ApplyAxeHit());
            Assert.IsFalse(tree.ApplyAxeHit());
            Assert.IsTrue(tree.ApplyAxeHit());

            Assert.AreEqual(woodBefore + 18, _rm.GetResource(ResourceType.Wood));
            Assert.IsFalse(tree.IsAvailableForChopping);
        }

        [Test]
        public void WarBellToggle_RalliesPeasantsAndBoostsMorale()
        {
            PeasantWorkerSystem workers = _root.AddComponent<PeasantWorkerSystem>();
            workers.workerCount = 6;
            workers.SpawnInitialWorkers();
            Assert.AreEqual(6, workers.ActiveWorkerCount);

            int moraleBefore = _rm.GetResource(ResourceType.Morale);
            workers.ToggleWarBell();
            Assert.IsTrue(workers.IsWarBellActive);
            Assert.AreEqual(moraleBefore + 5, _rm.GetResource(ResourceType.Morale));

            workers.ToggleWarBell();
            Assert.IsFalse(workers.IsWarBellActive);
        }
    }
}
