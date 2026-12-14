using UnityEngine;

namespace FrontierBastion.Core
{
    /// <summary>
    /// 四季物候枚举（90天/季，360天/年）。
    /// </summary>
    public enum SeasonType
    {
        Spring = 0, // 春·解冻春耕 (+2°C ~ +12°C)
        Summer = 1, // 夏·兴工防火 (+18°C ~ +32°C)
        Autumn = 2, // 秋·红枫抢收 (+6°C ~ +16°C)
        Winter = 3  // 冬·朔雪封河 (-8°C ~ -30°C)
    }

    /// <summary>
    /// 中国传统十二时辰（1游戏日 = 12时辰 = 现实12分钟 @ 1x）。
    /// </summary>
    public enum ShichenType
    {
        Zi = 0,    // 子时 23:00-01:00 (深夜)
        Chou = 1,  // 丑时 01:00-03:00 (深夜)
        Yin = 2,   // 寅时 03:00-05:00 (深夜)
        Mao = 3,   // 卯时 05:00-07:00 (清晨)
        Chen = 4,  // 辰时 07:00-09:00 (清晨)
        Si = 5,    // 巳时 09:00-11:00 (白昼)
        Wu = 6,    // 午时 11:00-13:00 (白昼)
        Wei = 7,   // 未时 13:00-15:00 (白昼)
        Shen = 8,  // 申时 15:00-17:00 (白昼)
        You = 9,   // 酉时 17:00-19:00 (黄昏)
        Xu = 10,   // 戌时 19:00-21:00 (深夜)
        Hai = 11   // 亥时 21:00-23:00 (深夜)
    }

    /// <summary>
    /// 昼夜四大节律阶段。
    /// </summary>
    public enum DayPhaseType
    {
        Dawn = 0,    // 清晨：卯时-辰时（晨雾降命中20%）
        Daytime = 1, // 白昼：巳时-申时（建造采集效率+15%）
        Dusk = 2,    // 黄昏：酉时（触发1~2个黄昏网状人性事件卡）
        Night = 3    // 深夜：戌时-寅时（灯火视野生效，易遭夜袭）
    }

    /// <summary>
    /// 游戏时间流速档位。
    /// </summary>
    public enum TimeSpeedPreset
    {
        Paused = 0,
        Normal1x = 1,
        Fast2x = 2,
        Ultra3x = 3,
        TacticalSlowMo = 4
    }

    /// <summary>
    /// 八方位风向（来风方向，例如 North = 北风，风向南吹）。
    /// </summary>
    public enum WindCompassDirection
    {
        North = 0,
        NorthEast = 1,
        East = 2,
        SouthEast = 3,
        South = 4,
        SouthWest = 5,
        West = 6,
        NorthWest = 7
    }

    /// <summary>
    /// 128x128 统一空间影响场的四层数据类型。
    /// 放置于 Core 命名空间以便 Combat / Narrative / UI 通过 EventBus 跨模块解耦通信。
    /// </summary>
    public enum GridLayerType
    {
        WaterVein = 0,      // 地下水脉层 (0 ~ 100)
        FireHazard = 1,     // 火险与温度热力层 (0 ~ 100, >70 易自燃)
        SoilFertility = 2,  // 土壤肥力层 (0 ~ 100, 耕作消耗/休耕恢复)
        WarmthCoverage = 3  // 寒冬火盆/建筑取暖覆盖层 (-30°C ~ +30°C)
    }

    /// <summary>
    /// 圆形半径影响扩散的衰减模式。
    /// </summary>
    public enum RadialFalloffMode
    {
        Linear = 0,     // 线性衰减：1 - d/R
        SmoothStep = 1, // 平滑曲线衰减
        Constant = 2    // 半径内恒定影响
    }

    /// <summary>
    /// 全局核心资源、民生与朝堂政治指标类型（严格对齐 Master GDD v2.0 与 Events.json 键名）。
    /// </summary>
    public enum ResourceType
    {
        Food = 0,          // 粮草/热食 (food)
        Wheat = 1,         // 原粮小麦 (wheat)
        Wood = 2,          // 木材 (wood)
        Stone = 3,         // 青石条砖 (stone)
        Charcoal = 4,      // 木炭/石炭 (charcoal)
        Iron = 5,          // 生铁 (iron)
        RefinedSteel = 6,  // 精钢 (refined_steel)
        Silver = 7,        // 银两 (silver)
        Medicine = 8,      // 金创药/草药 (medicine)
        Population = 9,    // 关内可用军民人口 (population)
        Wounded = 10,      // 重伤濒死待救人数 (wounded)
        Morale = 11,       // 民心与军心 (0 ~ 100, morale)
        Suspicion = 12,    // 南朝朝廷猜忌值 (0 ~ 100, suspicion)
        CoresLeft = 13     // 不可再生【上古天工核心】剩余数 (0 ~ 3, cores_left)
    }

    /// <summary>
    /// 五位传奇将领标识（对应 F1-F5 亲临体系与 Events.json 门客好感键名）。
    /// </summary>
    public enum HeroId
    {
        HERO_MASTER = 0,    // F1 主将（墨家传人）
        HERO_GENERAL = 1,   // F2 重甲陌刀将
        HERO_ARTIFICER = 2, // F3 神机火器娘
        HERO_DOCTOR = 3,    // F4 鬼谷毒医
        HERO_SPY = 4        // F5 暗夜密探
    }

    /// <summary>
    /// 第 360 天五大终局通关路线（GDD 5.1 节）。
    /// </summary>
    public enum EndingType
    {
        None = 0,
        LoyalPillar = 1,           // 【孤忠擎天】忠臣救国线
        NewDynasty = 2,            // 【另立新朝】铁血割据线
        MechanicalEternalNight = 3,// 【机关永夜】极端机械线
        WestwardExodus = 4,        // 【火种西迁】隐世传承线
        FallenIntoDust = 5         // 【身死道消】历史尘埃线
    }

    /// <summary>
    /// 民生防灾四支柱核心建筑类型（GDD 3.2 节）。
    /// </summary>
    public enum CivilBuildingType
    {
        WaterWell = 0,      // 普通土井（寒潮 <= -15°C 结冰停水）
        DeepStoneWell = 1,  // 深凿石井（带保温木棚，寒冬正常出水）
        CharcoalKiln = 2,   // 木炭窑（木材 -> 木炭，自带火星外溢）
        WarmthBrazier = 3,  // 寒冬火盆/炭炉（烧炭提供取暖半径）
        FireWatchtower = 4, // 潜火望楼（古代消防队，大幅压制周边火险）
        Farmland = 5,       // 肥沃黑土农田（春夏秋产麦并耗肥，冬季冰封）
        MessHall = 6,       // 大伙房（小麦 -> 炊饼热汤，提振健康与军心）
        Infirmary = 7       // 医馆（消耗金创药抢救重伤老兵）
    }

    /// <summary>
    /// 三层立体战场高程层级（GDD 2.1 节）。
    /// </summary>
    public enum ElevationTier
    {
        BottomRiverValley = 0, // 底层：峡谷与河床层 (0m)
        MidBarbicanTown = 1,   // 中层：背风缓坡与瓮城层 (+8m ~ +15m)
        TopCliffGreatWall = 2  // 顶层：绝壁山脊长城层 (+22m ~ +35m)
    }

    /// <summary>
    /// “什/队”物理编制四大阵型（GDD 4.1 节）。
    /// </summary>
    public enum FormationStance
    {
        HoldGround = 0,  // 圆盾拒马阵：高反冲锋，侧后脆，移速慢
        WedgeCharge = 1, // 楔形凿阵：尖锥冲锋，结合助跑与下坡计算动能
        Volley = 2,      // 雁行齐射阵：三段轮射覆盖
        Loose = 3        // 疏散矢阵：拉大间距，降低 50% 远程溅射伤亡
    }

    /// <summary>
    /// 战场阵营标识。
    /// </summary>
    public enum SquadFaction
    {
        PlayerFrontierArmy = 0, // 镇北守备军
        NorthernHorde = 1,      // 北境铁骑
        ImperialRebels = 2      // 南朝平叛禁军
    }

    /// <summary>
    /// 不可再生【上古天工核心】过载主动绝技（GDD 4.2 节）。
    /// </summary>
    public enum AncientCoreAbilityType
    {
        OverloadRepeatingVolley = 0, // 全城连弩超载齐射
        DetonateRiverIceMines = 1    // 引爆冰河暗雷破冰沉敌
    }

    /// <summary>
    /// 每经过 1 个游戏时辰由 WorldTimeManager 广播的核心时空与气候脉冲事件。
    /// </summary>
    public readonly struct OnHourTick : IGameEvent
    {
        public readonly int TotalDaysElapsed;
        public readonly int Year;
        public readonly int DayOfYear;
        public readonly int DayOfSeason;
        public readonly SeasonType Season;
        public readonly ShichenType Shichen;
        public readonly DayPhaseType DayPhase;
        public readonly int GreatCalamityDaysRemaining;
        public readonly float AmbientTemperatureCelsius;
        public readonly bool IsRiverFrozen;
        public readonly bool IsSevereCold;
        /// <summary>
        /// XZ 平面风吹向单位向量（例如北风向南吹为 (0, -1)），可直接用于火焰蔓延与风雪粒子方向。
        /// </summary>
        public readonly Vector2 WindDirection;
        /// <summary>
        /// 气象来风方位角（0° = 正北风，顺时针递增至 360°）。
        /// </summary>
        public readonly float WindFromAngleDegrees;
        public readonly WindCompassDirection WindCompass;
        /// <summary>
        /// 归一化风力强度（0 ~ 1）。
        /// </summary>
        public readonly float WindStrength;

        public OnHourTick(
            int totalDaysElapsed,
            int year,
            int dayOfYear,
            int dayOfSeason,
            SeasonType season,
            ShichenType shichen,
            DayPhaseType dayPhase,
            int greatCalamityDaysRemaining,
            float ambientTemperatureCelsius,
            bool isRiverFrozen,
            bool isSevereCold,
            Vector2 windDirection,
            float windFromAngleDegrees,
            WindCompassDirection windCompass,
            float windStrength)
        {
            TotalDaysElapsed = totalDaysElapsed;
            Year = year;
            DayOfYear = dayOfYear;
            DayOfSeason = dayOfSeason;
            Season = season;
            Shichen = shichen;
            DayPhase = dayPhase;
            GreatCalamityDaysRemaining = greatCalamityDaysRemaining;
            AmbientTemperatureCelsius = ambientTemperatureCelsius;
            IsRiverFrozen = isRiverFrozen;
            IsSevereCold = isSevereCold;
            WindDirection = windDirection;
            WindFromAngleDegrees = windFromAngleDegrees;
            WindCompass = windCompass;
            WindStrength = windStrength;
        }
    }

    /// <summary>
    /// 跨日事件（亥时进入子时广播）。
    /// </summary>
    public readonly struct OnDayChanged : IGameEvent
    {
        public readonly int TotalDaysElapsed;
        public readonly int Year;
        public readonly int DayOfYear;
        public readonly int DayOfSeason;
        public readonly SeasonType Season;
        public readonly int GreatCalamityDaysRemaining;

        public OnDayChanged(
            int totalDaysElapsed,
            int year,
            int dayOfYear,
            int dayOfSeason,
            SeasonType season,
            int greatCalamityDaysRemaining)
        {
            TotalDaysElapsed = totalDaysElapsed;
            Year = year;
            DayOfYear = dayOfYear;
            DayOfSeason = dayOfSeason;
            Season = season;
            GreatCalamityDaysRemaining = greatCalamityDaysRemaining;
        }
    }

    /// <summary>
    /// 四季更迭事件（每 90 天切换季节时广播）。
    /// </summary>
    public readonly struct OnSeasonChanged : IGameEvent
    {
        public readonly SeasonType PreviousSeason;
        public readonly SeasonType CurrentSeason;
        public readonly int TotalDaysElapsed;
        public readonly int Year;

        public OnSeasonChanged(SeasonType previousSeason, SeasonType currentSeason, int totalDaysElapsed, int year)
        {
            PreviousSeason = previousSeason;
            CurrentSeason = currentSeason;
            TotalDaysElapsed = totalDaysElapsed;
            Year = year;
        }
    }

    /// <summary>
    /// 时间流速变更事件。
    /// </summary>
    public readonly struct OnTimeScaleChanged : IGameEvent
    {
        public readonly TimeSpeedPreset Preset;
        public readonly float SpeedMultiplier;
        public readonly bool IsPaused;

        public OnTimeScaleChanged(TimeSpeedPreset preset, float speedMultiplier, bool isPaused)
        {
            Preset = preset;
            SpeedMultiplier = speedMultiplier;
            IsPaused = isPaused;
        }
    }

    /// <summary>
    /// 每日酉时（黄昏）触发事件，供叙事引擎弹出黄昏人性事件卡。
    /// </summary>
    public readonly struct OnDuskTriggered : IGameEvent
    {
        public readonly int TotalDaysElapsed;
        public readonly SeasonType Season;
        public readonly float AmbientTemperatureCelsius;

        public OnDuskTriggered(int totalDaysElapsed, SeasonType season, float ambientTemperatureCelsius)
        {
            TotalDaysElapsed = totalDaysElapsed;
            Season = season;
            AmbientTemperatureCelsius = ambientTemperatureCelsius;
        }
    }

    /// <summary>
    /// 第 360 天北境大劫倒计时归零事件。
    /// </summary>
    public readonly struct OnGreatCalamityReached : IGameEvent
    {
        public readonly int TotalDaysElapsed;
        public readonly float AmbientTemperatureCelsius;

        public OnGreatCalamityReached(int totalDaysElapsed, float ambientTemperatureCelsius)
        {
            TotalDaysElapsed = totalDaysElapsed;
            AmbientTemperatureCelsius = ambientTemperatureCelsius;
        }
    }

    /// <summary>
    /// 解耦调速请求事件（例如 UI 按钮或战斗子弹时间快捷键通过 EventBus 请求变速）。
    /// </summary>
    public readonly struct TimeScaleRequestEvent : IGameEvent
    {
        public readonly TimeSpeedPreset RequestedPreset;

        public TimeScaleRequestEvent(TimeSpeedPreset requestedPreset)
        {
            RequestedPreset = requestedPreset;
        }
    }

    /// <summary>
    /// 解耦空间影响场写入请求事件（建筑、火势、火盆、水井等模块通过 EventBus 施加圆形扩散影响）。
    /// </summary>
    public readonly struct ApplySpatialInfluenceEvent : IGameEvent
    {
        public readonly GridLayerType Layer;
        public readonly Vector3 WorldCenter;
        public readonly float WorldRadius;
        public readonly float DeltaCenterValue;
        public readonly RadialFalloffMode FalloffMode;

        public ApplySpatialInfluenceEvent(
            GridLayerType layer,
            Vector3 worldCenter,
            float worldRadius,
            float deltaCenterValue,
            RadialFalloffMode falloffMode = RadialFalloffMode.Linear)
        {
            Layer = layer;
            WorldCenter = worldCenter;
            WorldRadius = worldRadius;
            DeltaCenterValue = deltaCenterValue;
            FalloffMode = falloffMode;
        }
    }

    /// <summary>
    /// 空间影响场数据更新通知事件（供地形 Shader 叠加层与 UI 视图刷新）。
    /// </summary>
    public readonly struct OnSpatialGridUpdated : IGameEvent
    {
        public readonly GridLayerType Layer;
        public readonly bool HeatmapRefreshed;

        public OnSpatialGridUpdated(GridLayerType layer, bool heatmapRefreshed)
        {
            Layer = layer;
            HeatmapRefreshed = heatmapRefreshed;
        }
    }

    /// <summary>
    /// 解耦资源增减指令（由叙事引擎、民生建筑、战斗消耗等模块通过 EventBus 发布）。
    /// </summary>
    public readonly struct ResourceDeltaCommand : IGameEvent
    {
        public readonly ResourceType Type;
        public readonly int Delta;
        public readonly string SourceReason;

        public ResourceDeltaCommand(ResourceType type, int delta, string sourceReason = null)
        {
            Type = type;
            Delta = delta;
            SourceReason = sourceReason;
        }
    }

    /// <summary>
    /// 资源数值变更广播事件（供 UI HUD 与结局判定订阅）。
    /// </summary>
    public readonly struct OnResourceChanged : IGameEvent
    {
        public readonly ResourceType Type;
        public readonly int OldValue;
        public readonly int NewValue;
        public readonly int Delta;
        public readonly string SourceReason;

        public OnResourceChanged(ResourceType type, int oldValue, int newValue, int delta, string sourceReason)
        {
            Type = type;
            OldValue = oldValue;
            NewValue = newValue;
            Delta = delta;
            SourceReason = sourceReason;
        }
    }

    /// <summary>
    /// 解耦传奇将领好感度增减指令。
    /// </summary>
    public readonly struct HeroAffinityDeltaCommand : IGameEvent
    {
        public readonly HeroId Hero;
        public readonly int Delta;

        public HeroAffinityDeltaCommand(HeroId hero, int delta)
        {
            Hero = hero;
            Delta = delta;
        }
    }

    /// <summary>
    /// 传奇将领好感度变更广播事件。
    /// </summary>
    public readonly struct OnHeroAffinityChanged : IGameEvent
    {
        public readonly HeroId Hero;
        public readonly int OldValue;
        public readonly int NewValue;
        public readonly int Delta;

        public OnHeroAffinityChanged(HeroId hero, int oldValue, int newValue, int delta)
        {
            Hero = hero;
            OldValue = oldValue;
            NewValue = newValue;
            Delta = delta;
        }
    }

    /// <summary>
    /// 设置或清除全局剧情标记（Flag）指令。
    /// </summary>
    public readonly struct SetWorldFlagCommand : IGameEvent
    {
        public readonly string Flag;
        public readonly bool IsSet;

        public SetWorldFlagCommand(string flag, bool isSet = true)
        {
            Flag = flag;
            IsSet = isSet;
        }
    }

    /// <summary>
    /// 全局剧情标记变更广播。
    /// </summary>
    public readonly struct OnWorldFlagChanged : IGameEvent
    {
        public readonly string Flag;
        public readonly bool IsSet;

        public OnWorldFlagChanged(string flag, bool isSet)
        {
            Flag = flag;
            IsSet = isSet;
        }
    }

    /// <summary>
    /// 解锁《天工残卷》科技蓝图指令。
    /// </summary>
    public readonly struct UnlockTechCommand : IGameEvent
    {
        public readonly string TechId;

        public UnlockTechCommand(string techId)
        {
            TechId = techId;
        }
    }

    /// <summary>
    /// 科技解锁完成广播。
    /// </summary>
    public readonly struct OnTechUnlocked : IGameEvent
    {
        public readonly string TechId;

        public OnTechUnlocked(string techId)
        {
            TechId = techId;
        }
    }

    /// <summary>
    /// 战后结算事件（供叙事引擎触发 post_battle 专属剧情如《断臂求生》）。
    /// </summary>
    public readonly struct OnBattleEndedEvent : IGameEvent
    {
        public readonly bool IsVictory;
        public readonly int FriendlyCasualties;
        public readonly int EnemyCasualties;
        public readonly bool GeneralCriticallyInjured;

        public OnBattleEndedEvent(bool isVictory, int friendlyCasualties, int enemyCasualties, bool generalCriticallyInjured = false)
        {
            IsVictory = isVictory;
            FriendlyCasualties = friendlyCasualties;
            EnemyCasualties = enemyCasualties;
            GeneralCriticallyInjured = generalCriticallyInjured;
        }
    }

    /// <summary>
    /// 黄昏/战后叙事事件卡触发通知（UI 订阅此事件弹出人性博弈决策面板）。
    /// </summary>
    public readonly struct OnNarrativeEventTriggered : IGameEvent
    {
        public readonly string EventId;
        public readonly string Title;
        public readonly string Description;
        public readonly int ChoiceCount;

        public OnNarrativeEventTriggered(string eventId, string title, string description, int choiceCount)
        {
            EventId = eventId;
            Title = title;
            Description = description;
            ChoiceCount = choiceCount;
        }
    }

    /// <summary>
    /// 叙事事件抉择完成广播。
    /// </summary>
    public readonly struct OnNarrativeChoiceResolved : IGameEvent
    {
        public readonly string EventId;
        public readonly string ChoiceId;
        public readonly string ChoiceLabel;

        public OnNarrativeChoiceResolved(string eventId, string choiceId, string choiceLabel)
        {
            EventId = eventId;
            ChoiceId = choiceId;
            ChoiceLabel = choiceLabel;
        }
    }

    /// <summary>
    /// 五大终局结局达成广播。
    /// </summary>
    public readonly struct OnEndingEvaluated : IGameEvent
    {
        public readonly EndingType Ending;
        public readonly string Title;
        public readonly string Summary;

        public OnEndingEvaluated(EndingType ending, string title, string summary)
        {
            Ending = ending;
            Title = title;
            Summary = summary;
        }
    }

    /// <summary>
    /// 玩家选中某支物理方阵广播（供 HUD 刷新阵型按钮与士气/失温条）。
    /// </summary>
    public readonly struct OnSquadSelectedEvent : IGameEvent
    {
        public readonly int SquadId;
        public readonly string SquadName;
        public readonly FormationStance Stance;
        public readonly int AliveUnits;
        public readonly float Morale;
        public readonly float Hypothermia;

        public OnSquadSelectedEvent(int squadId, string squadName, FormationStance stance, int aliveUnits, float morale, float hypothermia)
        {
            SquadId = squadId;
            SquadName = squadName;
            Stance = stance;
            AliveUnits = aliveUnits;
            Morale = morale;
            Hypothermia = hypothermia;
        }
    }

    /// <summary>
    /// 方阵士气崩溃逃命事件。
    /// </summary>
    public readonly struct OnSquadRoutedEvent : IGameEvent
    {
        public readonly int SquadId;
        public readonly string SquadName;
        public readonly SquadFaction Faction;

        public OnSquadRoutedEvent(int squadId, string squadName, SquadFaction faction)
        {
            SquadId = squadId;
            SquadName = squadName;
            Faction = faction;
        }
    }

    /// <summary>
    /// 底层冰河封冻/解冻/破冰状态变更事件。
    /// </summary>
    public readonly struct OnRiverIceStateChanged : IGameEvent
    {
        public readonly bool IsFrozen;
        public readonly bool IsShattered;
        public readonly float AmbientTemperatureCelsius;

        public OnRiverIceStateChanged(bool isFrozen, bool isShattered, float ambientTemperatureCelsius)
        {
            IsFrozen = isFrozen;
            IsShattered = isShattered;
            AmbientTemperatureCelsius = ambientTemperatureCelsius;
        }
    }

    /// <summary>
    /// 中层瓮城千斤铁闸开合状态事件（“关门打狗”）。
    /// </summary>
    public readonly struct OnBarbicanGateStateChanged : IGameEvent
    {
        public readonly bool IsClosed;

        public OnBarbicanGateStateChanged(bool isClosed)
        {
            IsClosed = isClosed;
        }
    }

    /// <summary>
    /// 激活不可再生【上古天工核心】过载绝技指令。
    /// </summary>
    public readonly struct TriggerAncientCoreOverloadCommand : IGameEvent
    {
        public readonly AncientCoreAbilityType Ability;
        public readonly Vector3 TargetPosition;
        public readonly float EffectRadius;

        public TriggerAncientCoreOverloadCommand(AncientCoreAbilityType ability, Vector3 targetPosition, float effectRadius = 35f)
        {
            Ability = ability;
            TargetPosition = targetPosition;
            EffectRadius = effectRadius;
        }
    }

    /// <summary>
    /// 【上古天工核心】过载释放完成广播。
    /// </summary>
    public readonly struct OnAncientCoreOverloaded : IGameEvent
    {
        public readonly AncientCoreAbilityType Ability;
        public readonly int CoresRemaining;
        public readonly int EnemiesAffected;
        public readonly string Summary;

        public OnAncientCoreOverloaded(AncientCoreAbilityType ability, int coresRemaining, int enemiesAffected, string summary)
        {
            Ability = ability;
            CoresRemaining = coresRemaining;
            EnemiesAffected = enemiesAffected;
            Summary = summary;
        }
    }

    /// <summary>
    /// 敌军攻城波次刷新广播。
    /// </summary>
    public readonly struct OnWaveSpawnedEvent : IGameEvent
    {
        public readonly string WaveId;
        public readonly string Title;
        public readonly int WaveIndex;
        public readonly int TotalEnemyUnits;

        public OnWaveSpawnedEvent(string waveId, string title, int waveIndex, int totalEnemyUnits)
        {
            WaveId = waveId;
            Title = title;
            WaveIndex = waveIndex;
            TotalEnemyUnits = totalEnemyUnits;
        }
    }

    /// <summary>
    /// 敌军攻城波次全歼广播。
    /// </summary>
    public readonly struct OnWaveClearedEvent : IGameEvent
    {
        public readonly string WaveId;
        public readonly string Title;
        public readonly int EnemiesDefeated;

        public OnWaveClearedEvent(string waveId, string title, int enemiesDefeated)
        {
            WaveId = waveId;
            Title = title;
            EnemiesDefeated = enemiesDefeated;
        }
    }

    /// <summary>
    /// F1-F5 传奇将领亲临视角切换广播（IsOverview = true 表示切回战略俯瞰视角）。
    /// </summary>
    public readonly struct OnHeroCameraSwitchedEvent : IGameEvent
    {
        public readonly bool IsOverview;
        public readonly HeroId ActiveHero;
        public readonly string HeroDisplayName;
        public readonly string ActiveSkillName;

        public OnHeroCameraSwitchedEvent(bool isOverview, HeroId activeHero, string heroDisplayName, string activeSkillName)
        {
            IsOverview = isOverview;
            ActiveHero = activeHero;
            HeroDisplayName = heroDisplayName;
            ActiveSkillName = activeSkillName;
        }
    }

    /// <summary>
    /// 远程齐射抛物线特效事件（供 BattlefieldVfxController 绘制高差抛物线箭雨）。
    /// </summary>
    public readonly struct OnVolleyFiredEvent : IGameEvent
    {
        public readonly Vector3 FromPosition;
        public readonly Vector3 ToPosition;
        public readonly int ArrowCount;
        public readonly bool IsOverloadCoreShot;

        public OnVolleyFiredEvent(Vector3 fromPosition, Vector3 toPosition, int arrowCount, bool isOverloadCoreShot = false)
        {
            FromPosition = fromPosition;
            ToPosition = toPosition;
            ArrowCount = arrowCount;
            IsOverloadCoreShot = isOverloadCoreShot;
        }
    }

    /// <summary>
    /// 3D 世界飘字提示事件（如 +15 木材、+8 小麦、极佳水眼、战时警钟集结）。
    /// </summary>
    public readonly struct OnWorldFloatingTextEvent : IGameEvent
    {
        public readonly Vector3 WorldPosition;
        public readonly string Text;
        public readonly Color Color;

        public OnWorldFloatingTextEvent(Vector3 worldPosition, string text, Color color)
        {
            WorldPosition = worldPosition;
            Text = text;
            Color = color;
        }
    }

    /// <summary>
    /// 中文展示名称与节律映射辅助工具。
    /// </summary>
    public static class WorldTimeDisplayHelper
    {
        public static DayPhaseType GetDayPhase(ShichenType shichen)
        {
            return shichen switch
            {
                ShichenType.Mao or ShichenType.Chen => DayPhaseType.Dawn,
                ShichenType.Si or ShichenType.Wu or ShichenType.Wei or ShichenType.Shen => DayPhaseType.Daytime,
                ShichenType.You => DayPhaseType.Dusk,
                _ => DayPhaseType.Night
            };
        }

        public static string GetShichenName(ShichenType shichen)
        {
            return shichen switch
            {
                ShichenType.Zi => "子时",
                ShichenType.Chou => "丑时",
                ShichenType.Yin => "寅时",
                ShichenType.Mao => "卯时",
                ShichenType.Chen => "辰时",
                ShichenType.Si => "巳时",
                ShichenType.Wu => "午时",
                ShichenType.Wei => "未时",
                ShichenType.Shen => "申时",
                ShichenType.You => "酉时",
                ShichenType.Xu => "戌时",
                ShichenType.Hai => "亥时",
                _ => "未知"
            };
        }

        public static string GetDayPhaseName(DayPhaseType phase)
        {
            return phase switch
            {
                DayPhaseType.Dawn => "清晨",
                DayPhaseType.Daytime => "白昼",
                DayPhaseType.Dusk => "黄昏",
                DayPhaseType.Night => "深夜",
                _ => "未知"
            };
        }

        public static string GetSeasonName(SeasonType season)
        {
            return season switch
            {
                SeasonType.Spring => "春·解冻春耕",
                SeasonType.Summer => "夏·兴工防火",
                SeasonType.Autumn => "秋·红枫抢收",
                SeasonType.Winter => "冬·朔雪封河",
                _ => "未知"
            };
        }

        public static string GetWindCompassName(WindCompassDirection compass)
        {
            return compass switch
            {
                WindCompassDirection.North => "北风",
                WindCompassDirection.NorthEast => "东北风",
                WindCompassDirection.East => "东风",
                WindCompassDirection.SouthEast => "东南风",
                WindCompassDirection.South => "南风",
                WindCompassDirection.SouthWest => "西南风",
                WindCompassDirection.West => "西风",
                WindCompassDirection.NorthWest => "西北风",
                _ => "未知"
            };
        }

        public static string GetGridLayerName(GridLayerType layer)
        {
            return layer switch
            {
                GridLayerType.WaterVein => "地下水脉 (WaterVein)",
                GridLayerType.FireHazard => "火险热力 (FireHazard)",
                GridLayerType.SoilFertility => "土壤肥力 (SoilFertility)",
                GridLayerType.WarmthCoverage => "寒冬取暖 (WarmthCoverage)",
                _ => layer.ToString()
            };
        }
    }
}
