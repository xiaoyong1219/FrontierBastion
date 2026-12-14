using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 轻量级方阵自动交火结算器：
    /// 驱动顶层神臂强弩（高差射程 +35% / 破甲 +25%）远程齐射压制，以及近战方阵接敌肉搏与反骑兵穿刺。
    /// </summary>
    public class SquadCombatResolver : MonoBehaviour
    {
        [Header("交火参数")]
        public float combatTickInterval = 0.5f;
        public float baseVolleyRange = 115f;
        public float meleeEngagementRange = 14f;
        public float baseVolleyDpsPerSoldier = 14f;
        public float baseMeleeDpsPerSoldier = 18f;

        [Header("可选波次导演引用")]
        public WaveDirector waveDirector;

        private readonly List<SquadFormationController> _explicitSquads = new List<SquadFormationController>();
        private float _tickAccumulator;

        public void SetExplicitSquads(params SquadFormationController[] squads)
        {
            _explicitSquads.Clear();
            if (squads != null)
            {
                _explicitSquads.AddRange(squads);
            }
        }

        private void Update()
        {
            StepCombat(Time.deltaTime);
        }

        /// <summary>
        /// 确定性推进交火结算（供 Update 与单元测试共用）。
        /// </summary>
        public int StepCombat(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return 0;
            }

            _tickAccumulator += deltaTime;
            int totalCasualties = 0;

            while (_tickAccumulator >= combatTickInterval)
            {
                _tickAccumulator -= combatTickInterval;
                totalCasualties += ResolveCombatPulse(combatTickInterval);
            }

            waveDirector?.CheckActiveWaveCleared();
            return totalCasualties;
        }

        private int ResolveCombatPulse(float pulseSeconds)
        {
            IReadOnlyList<SquadFormationController> squads = _explicitSquads.Count > 0
                ? _explicitSquads
                : (IReadOnlyList<SquadFormationController>)FindObjectsByType<SquadFormationController>();

            int totalCasualties = 0;

            for (int i = 0; i < squads.Count; i++)
            {
                SquadFormationController attacker = squads[i];
                if (attacker == null || attacker.AliveSoldierCount <= 0 || attacker.isRouting)
                {
                    continue;
                }

                SquadFormationController target = FindClosestHostile(attacker, squads, out float horizontalDist);
                if (target == null)
                {
                    continue;
                }

                HighGroundModifiers highGround = ElevationTacticsCalculator.EvaluateHighGround(
                    attacker.transform.position.y,
                    target.transform.position.y);

                // 1. 雁行齐射阵：利用真实高差射程加成 (+35%) 与破甲 (+25%) 远程压制
                if (attacker.currentStance == FormationStance.Volley)
                {
                    float effectiveRange = baseVolleyRange * highGround.RangeMultiplier;
                    if (horizontalDist <= effectiveRange)
                    {
                        float rawDmg = attacker.AliveSoldierCount * baseVolleyDpsPerSoldier * pulseSeconds
                            * highGround.DamageMultiplier * (1f + highGround.ArmorPierceBonus);
                        totalCasualties += target.ApplyCombatDamage(rawDmg, isRangedSplash: true);
                        attacker.TriggerSoldiersAttackMotion(0.38f);

                        EventBus.Publish(new OnVolleyFiredEvent(
                            attacker.transform.position + Vector3.up * 1.5f,
                            target.transform.position + Vector3.up * 0.8f,
                            Mathf.Clamp(attacker.AliveSoldierCount / 3, 2, 7)));
                    }
                    continue;
                }

                // 2. 近战接敌肉搏与反冲锋穿刺
                if (horizontalDist <= meleeEngagementRange)
                {
                    bool isCharge = attacker.currentStance == FormationStance.WedgeCharge;
                    float rawDmg = attacker.AliveSoldierCount * baseMeleeDpsPerSoldier * pulseSeconds * highGround.DamageMultiplier;
                    if (isCharge)
                    {
                        rawDmg = ElevationTacticsCalculator.CalculateWedgeChargeKineticDamage(
                            18f,
                            attacker.transform.position.y + 4f,
                            target.transform.position.y,
                            rawDmg);
                    }

                    totalCasualties += target.ApplyCombatDamage(rawDmg, isRangedSplash: false, isCavalryCharge: isCharge);
                    attacker.TriggerSoldiersAttackMotion(0.45f);
                    target.TriggerSoldiersAttackMotion(0.40f);

                    // 若防守方列圆盾拒马阵，反弹高额反冲锋穿刺伤害
                    if (isCharge && target.currentStance == FormationStance.HoldGround)
                    {
                        StanceCombatModifiers brace = ElevationTacticsCalculator.EvaluateStanceDefense(
                            FormationStance.HoldGround, isRangedSplash: false, isCavalryCharge: true, isFlankOrRear: false);
                        float braceDmg = target.AliveSoldierCount * 12f * pulseSeconds * brace.CounterBraceDamageMultiplier;
                        totalCasualties += attacker.ApplyCombatDamage(braceDmg);
                    }
                }
            }

            return totalCasualties;
        }

        private static SquadFormationController FindClosestHostile(
            SquadFormationController attacker,
            IReadOnlyList<SquadFormationController> allSquads,
            out float bestDistance)
        {
            SquadFormationController best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < allSquads.Count; i++)
            {
                SquadFormationController candidate = allSquads[i];
                if (candidate == null || candidate == attacker || candidate.AliveSoldierCount <= 0)
                {
                    continue;
                }

                bool hostile = (attacker.faction == SquadFaction.PlayerFrontierArmy) !=
                               (candidate.faction == SquadFaction.PlayerFrontierArmy);
                if (!hostile)
                {
                    continue;
                }

                Vector3 delta = candidate.transform.position - attacker.transform.position;
                delta.y = 0f;
                float dSq = delta.sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = candidate;
                }
            }

            bestDistance = best != null ? Mathf.Sqrt(bestDistSq) : float.MaxValue;
            return best;
        }
    }
}
