using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrontierBastion.Core
{
    /// <summary>
    /// 开局初始物资与政治指标配置（数据驱动）。
    /// </summary>
    [Serializable]
    public struct InitialResourceProfile
    {
        public int food;
        public int wheat;
        public int wood;
        public int stone;
        public int charcoal;
        public int iron;
        public int refinedSteel;
        public int silver;
        public int medicine;
        public int population;
        public int wounded;
        [Range(0, 100)] public int morale;
        [Range(0, 100)] public int suspicion;
        [Range(0, 3)] public int coresLeft;

        public static InitialResourceProfile CreateDefault()
        {
            return new InitialResourceProfile
            {
                food = 180,
                wheat = 80,
                wood = 140,
                stone = 90,
                charcoal = 110,
                iron = 40,
                refinedSteel = 60,
                silver = 500,
                medicine = 25,
                population = 60,
                wounded = 0,
                morale = 65,
                suspicion = 20,
                coresLeft = 3 // GDD 核心底牌：开局仅 3 枚不可再生【上古天工核心】
            };
        }
    }

    /// <summary>
    /// 全局资源、民心/猜忌政治指标、五将好感度、科技与状态标记账本管理器。
    /// 严禁静态单例；所有跨模块变更统一经由 EventBus 收发。
    /// </summary>
    public class ResourceManager : MonoBehaviour, IGameStateReader
    {
        public const int MaxAncientCores = 3;

        [Header("开局资源与指标配置")]
        [SerializeField] private InitialResourceProfile initialProfile = new InitialResourceProfile
        {
            food = 180,
            wheat = 80,
            wood = 140,
            stone = 90,
            charcoal = 110,
            iron = 40,
            refinedSteel = 60,
            silver = 500,
            medicine = 25,
            population = 60,
            wounded = 0,
            morale = 65,
            suspicion = 20,
            coresLeft = 3
        };

        [Header("每日民生消耗")]
        [Tooltip("是否监听每日跨日事件自动扣除军民基础口粮消耗")]
        [SerializeField] private bool enableDailyUpkeep = true;

        private readonly Dictionary<ResourceType, int> _resources = new Dictionary<ResourceType, int>(16);
        private readonly Dictionary<HeroId, int> _heroAffinities = new Dictionary<HeroId, int>(6);
        private readonly HashSet<string> _flags = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _unlockedTechs = new HashSet<string>(StringComparer.Ordinal);
        private bool _initialized;

        public int CurrentDay { get; private set; } = 1;
        public IReadOnlyCollection<string> ActiveFlags => _flags;
        public IReadOnlyCollection<string> UnlockedTechs => _unlockedTechs;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            RegisterEventSubscriptions();
        }

        private void OnDisable()
        {
            UnregisterEventSubscriptions();
        }

        public void RegisterEventSubscriptions()
        {
            EventBus.Subscribe<ResourceDeltaCommand>(HandleResourceDelta);
            EventBus.Subscribe<HeroAffinityDeltaCommand>(HandleHeroAffinityDelta);
            EventBus.Subscribe<SetWorldFlagCommand>(HandleSetFlag);
            EventBus.Subscribe<UnlockTechCommand>(HandleUnlockTech);
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
            EventBus.Subscribe<OnDayChanged>(HandleDayChanged);
        }

        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<ResourceDeltaCommand>(HandleResourceDelta);
            EventBus.Unsubscribe<HeroAffinityDeltaCommand>(HandleHeroAffinityDelta);
            EventBus.Unsubscribe<SetWorldFlagCommand>(HandleSetFlag);
            EventBus.Unsubscribe<UnlockTechCommand>(HandleUnlockTech);
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
            EventBus.Unsubscribe<OnDayChanged>(HandleDayChanged);
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            ResetToProfile(initialProfile);
        }

        public void ResetToProfile(InitialResourceProfile profile, int startDay = 1)
        {
            initialProfile = profile;
            CurrentDay = Mathf.Max(1, startDay);
            _resources.Clear();
            _heroAffinities.Clear();
            _flags.Clear();
            _unlockedTechs.Clear();

            _resources[ResourceType.Food] = Mathf.Max(0, profile.food);
            _resources[ResourceType.Wheat] = Mathf.Max(0, profile.wheat);
            _resources[ResourceType.Wood] = Mathf.Max(0, profile.wood);
            _resources[ResourceType.Stone] = Mathf.Max(0, profile.stone);
            _resources[ResourceType.Charcoal] = Mathf.Max(0, profile.charcoal);
            _resources[ResourceType.Iron] = Mathf.Max(0, profile.iron);
            _resources[ResourceType.RefinedSteel] = Mathf.Max(0, profile.refinedSteel);
            _resources[ResourceType.Silver] = Mathf.Max(0, profile.silver);
            _resources[ResourceType.Medicine] = Mathf.Max(0, profile.medicine);
            _resources[ResourceType.Population] = Mathf.Max(0, profile.population);
            _resources[ResourceType.Wounded] = Mathf.Max(0, profile.wounded);
            _resources[ResourceType.Morale] = Mathf.Clamp(profile.morale, 0, 100);
            _resources[ResourceType.Suspicion] = Mathf.Clamp(profile.suspicion, 0, 100);
            _resources[ResourceType.CoresLeft] = Mathf.Clamp(profile.coresLeft, 0, MaxAncientCores);

            foreach (HeroId hero in Enum.GetValues(typeof(HeroId)))
            {
                _heroAffinities[hero] = 50; // 五将初始基础好感 50 (0 ~ 100)
            }

            _initialized = true;
        }

        public void SetDailyUpkeepEnabled(bool enabled)
        {
            enableDailyUpkeep = enabled;
        }

        public int GetResource(ResourceType type)
        {
            EnsureInitialized();
            return _resources.TryGetValue(type, out int value) ? value : 0;
        }

        public bool TryGetResourceByKey(string jsonKey, out int value)
        {
            if (TryParseResourceKey(jsonKey, out ResourceType type))
            {
                value = GetResource(type);
                return true;
            }

            value = 0;
            return false;
        }

        public int GetHeroAffinity(HeroId hero)
        {
            EnsureInitialized();
            return _heroAffinities.TryGetValue(hero, out int value) ? value : 50;
        }

        public bool HasFlag(string flag)
        {
            EnsureInitialized();
            return !string.IsNullOrEmpty(flag) && _flags.Contains(flag);
        }

        public bool HasTech(string techId)
        {
            EnsureInitialized();
            return !string.IsNullOrEmpty(techId) && _unlockedTechs.Contains(techId);
        }

        public int ModifyResource(ResourceType type, int delta, string reason = null)
        {
            EnsureInitialized();
            int oldValue = GetResource(type);
            int target = oldValue + delta;

            // 上古天工核心为不可再生底牌，仅允许消耗或夹逼于 [0, 3]
            int clamped = type switch
            {
                ResourceType.Morale => Mathf.Clamp(target, 0, 100),
                ResourceType.Suspicion => Mathf.Clamp(target, 0, 100),
                ResourceType.CoresLeft => Mathf.Clamp(target, 0, MaxAncientCores),
                _ => Mathf.Max(0, target)
            };

            _resources[type] = clamped;
            int actualDelta = clamped - oldValue;
            if (actualDelta != 0)
            {
                EventBus.Publish(new OnResourceChanged(type, oldValue, clamped, actualDelta, reason));
            }

            return clamped;
        }

        public void SetResource(ResourceType type, int value, string reason = "DirectSet")
        {
            EnsureInitialized();
            int current = GetResource(type);
            ModifyResource(type, value - current, reason);
        }

        public int ModifyHeroAffinity(HeroId hero, int delta)
        {
            EnsureInitialized();
            int oldVal = GetHeroAffinity(hero);
            int newVal = Mathf.Clamp(oldVal + delta, 0, 100);
            _heroAffinities[hero] = newVal;

            int actualDelta = newVal - oldVal;
            if (actualDelta != 0)
            {
                EventBus.Publish(new OnHeroAffinityChanged(hero, oldVal, newVal, actualDelta));
            }

            return newVal;
        }

        public void SetFlag(string flag, bool isSet = true)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(flag))
            {
                return;
            }

            bool changed = isSet ? _flags.Add(flag) : _flags.Remove(flag);
            if (changed)
            {
                EventBus.Publish(new OnWorldFlagChanged(flag, isSet));
            }
        }

        public void UnlockTech(string techId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(techId))
            {
                return;
            }

            if (_unlockedTechs.Add(techId))
            {
                EventBus.Publish(new OnTechUnlocked(techId));
            }
        }

        public static bool TryParseResourceKey(string jsonKey, out ResourceType type)
        {
            if (string.IsNullOrWhiteSpace(jsonKey))
            {
                type = default;
                return false;
            }

            switch (jsonKey.Trim().ToLowerInvariant())
            {
                case "food": type = ResourceType.Food; return true;
                case "wheat": type = ResourceType.Wheat; return true;
                case "wood": type = ResourceType.Wood; return true;
                case "stone": type = ResourceType.Stone; return true;
                case "charcoal": type = ResourceType.Charcoal; return true;
                case "iron": type = ResourceType.Iron; return true;
                case "refined_steel": type = ResourceType.RefinedSteel; return true;
                case "silver": type = ResourceType.Silver; return true;
                case "medicine": type = ResourceType.Medicine; return true;
                case "population": type = ResourceType.Population; return true;
                case "wounded": type = ResourceType.Wounded; return true;
                case "morale": type = ResourceType.Morale; return true;
                case "suspicion": type = ResourceType.Suspicion; return true;
                case "cores_left": type = ResourceType.CoresLeft; return true;
                default:
                    type = default;
                    return false;
            }
        }

        public static bool TryParseHeroKey(string jsonKey, out HeroId hero)
        {
            if (string.IsNullOrWhiteSpace(jsonKey))
            {
                hero = default;
                return false;
            }

            return Enum.TryParse(jsonKey.Trim(), ignoreCase: true, out hero);
        }

        private void HandleResourceDelta(ResourceDeltaCommand cmd)
        {
            ModifyResource(cmd.Type, cmd.Delta, cmd.SourceReason);
        }

        private void HandleHeroAffinityDelta(HeroAffinityDeltaCommand cmd)
        {
            ModifyHeroAffinity(cmd.Hero, cmd.Delta);
        }

        private void HandleSetFlag(SetWorldFlagCommand cmd)
        {
            SetFlag(cmd.Flag, cmd.IsSet);
        }

        private void HandleUnlockTech(UnlockTechCommand cmd)
        {
            UnlockTech(cmd.TechId);
        }

        private void HandleHourTick(OnHourTick tick)
        {
            CurrentDay = tick.TotalDaysElapsed;
        }

        private void HandleDayChanged(OnDayChanged evt)
        {
            CurrentDay = evt.TotalDaysElapsed;
            if (!enableDailyUpkeep)
            {
                return;
            }

            // 每日基础军民口粮消耗（每 5 人每日消耗约 1 份军粮，缺粮直接打击民心）
            int pop = GetResource(ResourceType.Population);
            int dailyFoodNeed = Mathf.Max(1, Mathf.CeilToInt(pop * 0.2f));
            int currentFood = GetResource(ResourceType.Food);

            if (currentFood >= dailyFoodNeed)
            {
                ModifyResource(ResourceType.Food, -dailyFoodNeed, "DailyRations");
            }
            else
            {
                ModifyResource(ResourceType.Food, -currentFood, "DailyRations_Starvation");
                ModifyResource(ResourceType.Morale, -8, "StarvationPenalty");
            }
        }
    }
}
