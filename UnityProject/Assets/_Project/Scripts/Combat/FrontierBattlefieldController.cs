using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 立体雪关战场机关与【上古天工核心】过载控制器。
    /// 负责底层冰河季节性封冻/破冰地形杀、中层瓮城千斤铁闸“关门打狗”、以及消耗 3 枚不可再生天工核心释放逆转绝技。
    /// </summary>
    public class FrontierBattlefieldController : MonoBehaviour
    {
        [Header("战场机关引用（可选，灰盒生成器自动装配）")]
        public Renderer riverSurfaceRenderer;
        public Collider riverIceBridgeCollider;
        public Transform barbicanGateTransform;
        public float gateOpenHeightOffset = 6.5f;

        [Header("只读状态注入（零单例耦合）")]
        [SerializeField] private MonoBehaviour stateReaderComponent;

        private IGameStateReader _stateReader;
        private readonly List<SquadFormationController> _registeredSquads = new List<SquadFormationController>();
        private Vector3 _gateClosedPosition;
        private bool _gatePositionCaptured;

        public bool IsRiverFrozen { get; private set; }
        public bool IsRiverIceShattered { get; private set; }
        public bool IsBarbicanGateClosed { get; private set; } = true;
        public float LastAmbientTemperature { get; private set; }

        private void Awake()
        {
            ResolveDependencies();
            CaptureGatePosition();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            CaptureGatePosition();
            RegisterEventSubscriptions();
        }

        private void OnDisable()
        {
            UnregisterEventSubscriptions();
        }

        public void RegisterEventSubscriptions()
        {
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
            EventBus.Subscribe<TriggerAncientCoreOverloadCommand>(HandleAncientCoreOverloadCommand);
        }

        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
            EventBus.Unsubscribe<TriggerAncientCoreOverloadCommand>(HandleAncientCoreOverloadCommand);
        }

        public void InitializeWith(IGameStateReader stateReader)
        {
            _stateReader = stateReader;
            if (stateReader is MonoBehaviour mb)
            {
                stateReaderComponent = mb;
            }
        }

        public void RegisterSquad(SquadFormationController squad)
        {
            if (squad != null && !_registeredSquads.Contains(squad))
            {
                _registeredSquads.Add(squad);
            }
        }

        public void ClearRegisteredSquads()
        {
            _registeredSquads.Clear();
        }

        /// <summary>
        /// 切换中层瓮城千斤铁闸状态（“关门打狗”：诱敌深入后落闸断其退路）。
        /// </summary>
        public void SetBarbicanGateClosed(bool closed)
        {
            CaptureGatePosition();
            IsBarbicanGateClosed = closed;

            if (barbicanGateTransform != null)
            {
                barbicanGateTransform.localPosition = closed
                    ? _gateClosedPosition
                    : _gateClosedPosition + Vector3.up * gateOpenHeightOffset;
            }

            EventBus.Publish(new OnBarbicanGateStateChanged(IsBarbicanGateClosed));
        }

        public void ToggleBarbicanGate()
        {
            SetBarbicanGateClosed(!IsBarbicanGateClosed);
        }

        /// <summary>
        /// 破冰战术（火油罐/震天雷/冰河暗雷）：炸裂底层冰面，使冰河上的敌军整队沉入冰河！
        /// </summary>
        public int ShatterRiverIce(Vector3 blastCenter, float blastRadius)
        {
            if (!IsRiverFrozen || IsRiverIceShattered)
            {
                return 0;
            }

            IsRiverIceShattered = true;
            IsRiverFrozen = false;
            ApplyRiverVisualsAndCollider();

            int totalSunk = 0;
            float radiusSq = blastRadius * blastRadius;
            IReadOnlyList<SquadFormationController> squads = GetActiveSquadList();

            for (int i = 0; i < squads.Count; i++)
            {
                SquadFormationController squad = squads[i];
                if (squad == null || squad.AliveSoldierCount <= 0) continue;
                if (squad.faction == SquadFaction.PlayerFrontierArmy) continue;

                // 仅对位于底层冰河峡谷层（ElevationTier.BottomRiverValley）且在破冰半径内的敌军生效
                if (squad.CurrentElevationTier != ElevationTier.BottomRiverValley) continue;

                Vector3 delta = squad.transform.position - blastCenter;
                delta.y = 0f;
                if (delta.sqrMagnitude <= radiusSq)
                {
                    totalSunk += squad.EliminateAllSoldiers("RiverIceShattered");
                }
            }

            // 爆炸冲击同步在空间影响场留下一圈短暂热力/火险波纹
            EventBus.Publish(new ApplySpatialInfluenceEvent(
                GridLayerType.FireHazard, blastCenter, blastRadius * 0.8f, 35f, RadialFalloffMode.Linear));

            EventBus.Publish(new OnRiverIceStateChanged(IsRiverFrozen, IsRiverIceShattered, LastAmbientTemperature));
            return totalSunk;
        }

        /// <summary>
        /// 消耗 1 枚不可再生【上古天工核心】，发动毁灭级战场逆转绝技。
        /// </summary>
        public bool TryTriggerAncientCoreOverload(AncientCoreAbilityType ability, Vector3 targetPosition, float effectRadius = 35f)
        {
            ResolveDependencies();
            int cores = _stateReader != null ? _stateReader.GetResource(ResourceType.CoresLeft) : 0;
            if (cores <= 0)
            {
                return false;
            }

            // 永久消耗 1 枚天工核心
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.CoresLeft, -1, $"AncientCoreOverload:{ability}"));
            int remaining = Mathf.Max(0, cores - 1);
            int enemiesAffected = 0;
            string summary;

            if (ability == AncientCoreAbilityType.DetonateRiverIceMines)
            {
                enemiesAffected = ShatterRiverIce(targetPosition, effectRadius);
                summary = $"消耗1枚【天工核心】引爆冰河暗雷！炸裂薄冰沉没敌军 {enemiesAffected} 人（剩余核心：{remaining}）";
            }
            else
            {
                // 全城连弩超载齐射：对目标半径内全部敌方方阵施加高额破甲打击与士气震慑
                float radiusSq = effectRadius * effectRadius;
                IReadOnlyList<SquadFormationController> squads = GetActiveSquadList();
                for (int i = 0; i < squads.Count; i++)
                {
                    SquadFormationController squad = squads[i];
                    if (squad == null || squad.AliveSoldierCount <= 0) continue;
                    if (squad.faction == SquadFaction.PlayerFrontierArmy) continue;

                    Vector3 delta = squad.transform.position - targetPosition;
                    delta.y = 0f;
                    if (delta.sqrMagnitude <= radiusSq)
                    {
                        enemiesAffected += squad.ApplyCombatDamage(1200f, isRangedSplash: true);
                        squad.ApplyMoraleDamage(45f);
                    }
                }

                summary = $"消耗1枚【天工核心】发动【全城连弩超载齐射】！击溃敌军 {enemiesAffected} 人（剩余核心：{remaining}）";
            }

            EventBus.Publish(new OnAncientCoreOverloaded(ability, remaining, enemiesAffected, summary));
            return true;
        }

        private void HandleHourTick(OnHourTick tick)
        {
            LastAmbientTemperature = tick.AmbientTemperatureCelsius;
            bool previousFrozen = IsRiverFrozen;
            bool previousShattered = IsRiverIceShattered;

            // 跌破 -15°C 河道封冻（若先前破冰，极寒持续超过低温后可在后续极寒重结）
            if (tick.IsRiverFrozen)
            {
                IsRiverFrozen = true;
                IsRiverIceShattered = false;
            }
            else if (tick.AmbientTemperatureCelsius > -10f)
            {
                IsRiverFrozen = false;
                IsRiverIceShattered = false;
            }

            if (previousFrozen != IsRiverFrozen || previousShattered != IsRiverIceShattered)
            {
                ApplyRiverVisualsAndCollider();
                EventBus.Publish(new OnRiverIceStateChanged(IsRiverFrozen, IsRiverIceShattered, LastAmbientTemperature));
            }
        }

        private void HandleAncientCoreOverloadCommand(TriggerAncientCoreOverloadCommand cmd)
        {
            TryTriggerAncientCoreOverload(cmd.Ability, cmd.TargetPosition, cmd.EffectRadius);
        }

        private void ApplyRiverVisualsAndCollider()
        {
            if (riverIceBridgeCollider != null)
            {
                riverIceBridgeCollider.enabled = IsRiverFrozen && !IsRiverIceShattered;
            }

            if (riverSurfaceRenderer != null && riverSurfaceRenderer.sharedMaterial != null)
            {
                Material mat = riverSurfaceRenderer.sharedMaterial;
                if (mat.HasProperty("_FreezeAmount"))
                {
                    mat.SetFloat("_FreezeAmount", IsRiverFrozen ? 1f : 0f);
                }
                if (mat.HasProperty("_ShatterAmount"))
                {
                    mat.SetFloat("_ShatterAmount", IsRiverIceShattered ? 1f : 0f);
                }

                Color targetColor = IsRiverFrozen
                    ? new Color(0.75f, 0.90f, 0.98f, 1f)
                    : (IsRiverIceShattered
                        ? new Color(0.08f, 0.16f, 0.28f, 1f)
                        : new Color(0.14f, 0.42f, 0.68f, 1f));

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", targetColor);
                else if (mat.HasProperty("_Color")) mat.color = targetColor;
            }
        }

        private IReadOnlyList<SquadFormationController> GetActiveSquadList()
        {
            if (_registeredSquads.Count > 0)
            {
                return _registeredSquads;
            }

            return FindObjectsByType<SquadFormationController>();
        }

        private void ResolveDependencies()
        {
            if (_stateReader == null && stateReaderComponent is IGameStateReader reader)
            {
                _stateReader = reader;
            }
        }

        private void CaptureGatePosition()
        {
            if (!_gatePositionCaptured && barbicanGateTransform != null)
            {
                _gateClosedPosition = barbicanGateTransform.localPosition;
                _gatePositionCaptured = true;
            }
        }
    }
}
