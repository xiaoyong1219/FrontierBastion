using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 高差战术物理修正结果（严格对齐 Master GDD v2.0 第 2.1 节：居高临下射程 +35%、破甲 +25%）。
    /// </summary>
    public readonly struct HighGroundModifiers
    {
        public readonly float ElevationDeltaMeters;
        public readonly float RangeMultiplier;
        public readonly float ArmorPierceBonus;
        public readonly float DamageMultiplier;

        public HighGroundModifiers(float elevationDeltaMeters, float rangeMultiplier, float armorPierceBonus, float damageMultiplier)
        {
            ElevationDeltaMeters = elevationDeltaMeters;
            RangeMultiplier = rangeMultiplier;
            ArmorPierceBonus = armorPierceBonus;
            DamageMultiplier = damageMultiplier;
        }
    }

    /// <summary>
    /// 阵型攻防物理结算修正。
    /// </summary>
    public readonly struct StanceCombatModifiers
    {
        public readonly float IncomingDamageMultiplier;
        public readonly float CounterBraceDamageMultiplier;

        public StanceCombatModifiers(float incomingDamageMultiplier, float counterBraceDamageMultiplier)
        {
            IncomingDamageMultiplier = incomingDamageMultiplier;
            CounterBraceDamageMultiplier = counterBraceDamageMultiplier;
        }
    }

    /// <summary>
    /// 三层立体高差地形与四大阵型的纯物理/数值战术结算器（无状态、100% 可单测）。
    /// </summary>
    public static class ElevationTacticsCalculator
    {
        public const float MidTierMinElevation = 6f;
        public const float TopTierMinElevation = 20f;
        public const float FullHighGroundDeltaMeters = 12f;
        public const float MaxHighGroundRangeBonus = 0.35f;      // +35% 射程
        public const float MaxHighGroundArmorPierce = 0.25f;     // +25% 破甲

        public static ElevationTier ClassifyElevationTier(float worldY)
        {
            if (worldY >= TopTierMinElevation) return ElevationTier.TopCliffGreatWall;
            if (worldY >= MidTierMinElevation) return ElevationTier.MidBarbicanTown;
            return ElevationTier.BottomRiverValley;
        }

        /// <summary>
        /// 计算真实海拔高差带来的弓弩抛物线射程与破甲加成。
        /// </summary>
        public static HighGroundModifiers EvaluateHighGround(float attackerY, float defenderY)
        {
            float delta = attackerY - defenderY;
            if (delta >= 0f)
            {
                float ratio = Mathf.Clamp01(delta / FullHighGroundDeltaMeters);
                return new HighGroundModifiers(
                    delta,
                    1f + MaxHighGroundRangeBonus * ratio,
                    MaxHighGroundArmorPierce * ratio,
                    1f + 0.20f * ratio);
            }

            // 仰射惩罚（从谷底仰射绝壁城墙射程与威力受重力衰减）
            float uphillRatio = Mathf.Clamp01((-delta) / FullHighGroundDeltaMeters);
            return new HighGroundModifiers(
                delta,
                1f - 0.15f * uphillRatio,
                0f,
                1f - 0.15f * uphillRatio);
        }

        /// <summary>
        /// 楔形凿阵（WedgeCharge）冲锋动能伤害计算：结合助跑距离与下坡势能。
        /// </summary>
        public static float CalculateWedgeChargeKineticDamage(
            float runUpDistanceMeters,
            float startY,
            float impactY,
            float baseDamage)
        {
            float runFactor = Mathf.Clamp01(runUpDistanceMeters / 25f);
            float downhillDrop = Mathf.Max(0f, startY - impactY);
            float uphillClimb = Mathf.Max(0f, impactY - startY);

            // 下坡加速增益最高 +60%，上坡冲锋动能衰减最多 -30%
            float slopeMultiplier = 1f + Mathf.Clamp(downhillDrop / 15f, 0f, 0.6f) - Mathf.Clamp(uphillClimb / 20f, 0f, 0.3f);
            float momentumMultiplier = (1f + runFactor * 0.85f) * slopeMultiplier;
            return Mathf.Max(1f, baseDamage * momentumMultiplier);
        }

        /// <summary>
        /// 计算四大物理阵型的受击与反冲锋穿刺系数（GDD 4.1 节）。
        /// </summary>
        public static StanceCombatModifiers EvaluateStanceDefense(
            FormationStance defenderStance,
            bool isRangedSplash,
            bool isCavalryCharge,
            bool isFlankOrRear)
        {
            switch (defenderStance)
            {
                case FormationStance.HoldGround:
                    // 圆盾拒马阵：正面极强反骑兵冲锋，侧后极为脆弱
                    if (isFlankOrRear)
                    {
                        return new StanceCombatModifiers(incomingDamageMultiplier: 1.75f, counterBraceDamageMultiplier: 0f);
                    }
                    if (isCavalryCharge)
                    {
                        return new StanceCombatModifiers(incomingDamageMultiplier: 0.35f, counterBraceDamageMultiplier: 2.25f);
                    }
                    return new StanceCombatModifiers(incomingDamageMultiplier: 0.70f, counterBraceDamageMultiplier: 0.3f);

                case FormationStance.Loose:
                    // 疏散矢阵：降低 50% 投石机与箭雨溅射伤亡，但近战冲锋抗性偏弱
                    if (isRangedSplash)
                    {
                        return new StanceCombatModifiers(incomingDamageMultiplier: 0.50f, counterBraceDamageMultiplier: 0f);
                    }
                    return new StanceCombatModifiers(incomingDamageMultiplier: isCavalryCharge ? 1.35f : 1.0f, counterBraceDamageMultiplier: 0f);

                case FormationStance.WedgeCharge:
                    return new StanceCombatModifiers(incomingDamageMultiplier: isFlankOrRear ? 1.4f : 0.95f, counterBraceDamageMultiplier: 0f);

                case FormationStance.Volley:
                default:
                    return new StanceCombatModifiers(incomingDamageMultiplier: isCavalryCharge ? 1.30f : 1.0f, counterBraceDamageMultiplier: 0f);
            }
        }
    }
}
