using System.Collections.Generic;
using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FrontierBastion.Tests.Editor
{
    public class CombatFormationTests
    {
        private GameObject _root;
        private SquadFormationController _squad;
        private UnifiedSpatialGrid _grid;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _root = new GameObject("Test_CombatSquadRoot");

            _grid = _root.AddComponent<UnifiedSpatialGrid>();
            SpatialGridConfig cfg = SpatialGridConfig.CreateDefault();
            cfg.pushToGlobalShaderProperties = false;
            cfg.enableHourlyClimateResponse = false;
            _grid.Configure(cfg);
            _grid.RegisterEventSubscriptions();

            GameObject anchor = new GameObject("SquadAnchor");
            anchor.transform.SetParent(_root.transform, false);
            anchor.transform.position = new Vector3(128f, 12f, 128f);

            _squad = anchor.AddComponent<SquadFormationController>();
            _squad.unitCount = 24;
            _squad.columns = 6;
            _squad.unitSpacing = 1.2f;
            _squad.InjectSpatialGrid(_grid);
            _squad.EnsureInitialized();
            _squad.RegisterEventSubscriptions();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            EventBus.ClearAll();
        }

        [Test]
        public void ElevationTactics_TopWallToValleyGrantsExactGddRangeAndArmorPierceBonus()
        {
            Assert.AreEqual(ElevationTier.BottomRiverValley, ElevationTacticsCalculator.ClassifyElevationTier(0f));
            Assert.AreEqual(ElevationTier.MidBarbicanTown, ElevationTacticsCalculator.ClassifyElevationTier(12f));
            Assert.AreEqual(ElevationTier.TopCliffGreatWall, ElevationTacticsCalculator.ClassifyElevationTier(28f));

            HighGroundModifiers mod = ElevationTacticsCalculator.EvaluateHighGround(attackerY: 28f, defenderY: 0f);
            Assert.AreEqual(1.35f, mod.RangeMultiplier, 0.001f);
            Assert.AreEqual(0.25f, mod.ArmorPierceBonus, 0.001f);

            // 下坡楔形冲锋动能应显著高于平地冲锋
            float flatDamage = ElevationTacticsCalculator.CalculateWedgeChargeKineticDamage(20f, 12f, 12f, 100f);
            float downhillDamage = ElevationTacticsCalculator.CalculateWedgeChargeKineticDamage(20f, 24f, 12f, 100f);
            Assert.Greater(downhillDamage, flatDamage * 1.35f);
        }

        [Test]
        public void FourStances_ComputeCorrectSlotGeometryAndDefenseModifiers()
        {
            // 1. 楔形凿阵：中心槽位 Z 应突出于两侧翼槽位 Z
            _squad.SetStance(FormationStance.WedgeCharge);
            float centerZ = _squad.LocalSlotOffsets[2].z;
            float wingZ = _squad.LocalSlotOffsets[0].z;
            Assert.Greater(centerZ, wingZ, "楔形凿阵中锋应突出于两翼");

            // 2. 疏散矢阵：降低 50% 远程溅射伤亡
            StanceCombatModifiers looseSplash = ElevationTacticsCalculator.EvaluateStanceDefense(
                FormationStance.Loose, isRangedSplash: true, isCavalryCharge: false, isFlankOrRear: false);
            Assert.AreEqual(0.50f, looseSplash.IncomingDamageMultiplier, 0.001f);

            // 3. 圆盾拒马阵：正面极强反骑兵，侧后脆弱
            StanceCombatModifiers frontBrace = ElevationTacticsCalculator.EvaluateStanceDefense(
                FormationStance.HoldGround, isRangedSplash: false, isCavalryCharge: true, isFlankOrRear: false);
            StanceCombatModifiers flankHit = ElevationTacticsCalculator.EvaluateStanceDefense(
                FormationStance.HoldGround, isRangedSplash: false, isCavalryCharge: true, isFlankOrRear: true);
            Assert.Less(frontBrace.IncomingDamageMultiplier, 0.5f);
            Assert.Greater(frontBrace.CounterBraceDamageMultiplier, 2.0f);
            Assert.Greater(flankHit.IncomingDamageMultiplier, 1.5f);
        }

        [Test]
        public void WinterHypothermia_BrazierWarmthAndFieryLiquorWorkTogether()
        {
            // -22°C 寒夜且远离火盆：失温累积
            OnHourTick severeColdTick = new OnHourTick(320, 1, 320, 50, SeasonType.Winter, ShichenType.Yin, DayPhaseType.Night,
                40, -22f, true, true, Vector2.down, 0f, WindCompassDirection.North, 0.8f);
            EventBus.Publish(in severeColdTick);
            Assert.Greater(_squad.hypothermia, 10f);

            // 在方阵脚下放置火盆（通过 EventBus 施加 +26°C 取暖场）：次时辰失温快速恢复
            float hypoBeforeWarmth = _squad.hypothermia;
            EventBus.Publish(new ApplySpatialInfluenceEvent(GridLayerType.WarmthCoverage, _squad.transform.position, 20f, 26f));
            EventBus.Publish(in severeColdTick);
            Assert.Less(_squad.hypothermia, hypoBeforeWarmth);

            // 分发烧刀子烈酒：90 秒内士气锁定不溃，严寒不增失温
            _squad.DrinkFieryLiquor();
            Assert.IsTrue(_squad.HasFieryLiquorImmunity);
            _squad.ApplyMoraleDamage(999f);
            Assert.IsFalse(_squad.isRouting);
            Assert.GreaterOrEqual(_squad.morale, 20f);

            // 95 秒后酒醒进入疲惫期，此时士气归零触发溃败广播
            bool routedBroadcast = false;
            EventBus.Subscribe<OnSquadRoutedEvent>(_ => routedBroadcast = true);
            _squad.StepSimulation(95f);
            Assert.IsFalse(_squad.HasFieryLiquorImmunity);
            Assert.IsTrue(_squad.IsFatiguedAfterLiquor);

            _squad.ApplyMoraleDamage(100f);
            Assert.IsTrue(_squad.isRouting);
            Assert.IsTrue(routedBroadcast);
        }

        [Test]
        public void DragFormationOrder_UpdatesColumnsAndSpringSlotsMoveSoldiers()
        {
            List<Transform> soldiers = new List<Transform>();
            for (int i = 0; i < 24; i++)
            {
                GameObject s = new GameObject($"S_{i}");
                s.transform.SetParent(_root.transform, false);
                s.transform.position = _squad.transform.position;
                soldiers.Add(s.transform);
            }
            _squad.RegisterSoldiers(soldiers);

            FormationDragInputController dragCtrl = _root.AddComponent<FormationDragInputController>();
            dragCtrl.selectedSquad = _squad;

            // 拉出一条宽 12 米的阵线（约 10 列）
            dragCtrl.IssueDraggedFormationOrder(new Vector3(122f, 12f, 140f), new Vector3(134f, 12f, 140f));
            Assert.AreEqual(10, _squad.columns);

            // 推演若干帧，验证弹簧槽位驱动士兵跟进阵型锚点
            for (int i = 0; i < 20; i++)
            {
                _squad.StepSimulation(0.25f);
            }

            Assert.Greater(soldiers[0].position.z, 134f);
        }
    }
}
