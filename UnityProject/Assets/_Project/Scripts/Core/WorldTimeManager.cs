using System;
using UnityEngine;

namespace FrontierBastion.Core
{
    /// <summary>
    /// 四季气候与时间流速的数据驱动配置结构（默认严格对齐 Master GDD v2.0 数值规范）。
    /// </summary>
    [Serializable]
    public struct WorldClimateConfig
    {
        [Tooltip("1x 速度下 1 游戏日对应的现实秒数（GDD 规范：12 分钟 = 720 秒，1 时辰 = 60 秒）")]
        public float realSecondsPerGameDay;

        [Tooltip("战术慢放（Space 子弹时间）倍率")]
        public float tacticalSlowMoMultiplier;

        [Tooltip("气候随机噪声种子（确保同一关隘气候曲线可复现）")]
        public int climateSeed;

        [Tooltip("是否同步修改 Unity 的 Time.timeScale（默认关闭，使用独立仿真时钟更安全）")]
        public bool syncUnityTimeScale;

        [Header("四季温度区间 (°C)")]
        public Vector2 springTempRange;
        public Vector2 summerTempRange;
        public Vector2 autumnTempRange;
        public Vector2 winterTempRange;

        public static WorldClimateConfig CreateDefault()
        {
            return new WorldClimateConfig
            {
                realSecondsPerGameDay = 720f,
                tacticalSlowMoMultiplier = 0.25f,
                climateSeed = 1086,
                syncUnityTimeScale = false,
                springTempRange = new Vector2(2f, 12f),
                summerTempRange = new Vector2(18f, 32f),
                autumnTempRange = new Vector2(6f, 16f),
                winterTempRange = new Vector2(-30f, -8f)
            };
        }
    }

    /// <summary>
    /// 全局时空与物候气候核心管理器。
    /// 负责十二时辰推进、暂停/1x/2x/3x/战术慢放、四季轮回（90天/季）、360天大劫倒计时、环境温度（-30°C ~ +32°C）与风向计算。
    /// 严禁对外暴露静态单例；所有状态变化统一通过 EventBus 强类型事件广播。
    /// </summary>
    public class WorldTimeManager : MonoBehaviour
    {
        public const int ShichenPerDay = 12;
        public const int DaysPerSeason = 90;
        public const int SeasonsPerYear = 4;
        public const int DaysPerYear = DaysPerSeason * SeasonsPerYear; // 360 天年度大劫周期
        public const float MinAmbientTempCelsius = -30f;
        public const float MaxAmbientTempCelsius = 32f;
        public const float RiverFreezeTempCelsius = -15f;
        public const float SevereColdTempCelsius = -18f;

        [Header("时间与气候配置")]
        [SerializeField] private WorldClimateConfig config = new WorldClimateConfig
        {
            realSecondsPerGameDay = 720f,
            tacticalSlowMoMultiplier = 0.25f,
            climateSeed = 1086,
            syncUnityTimeScale = false,
            springTempRange = new Vector2(2f, 12f),
            summerTempRange = new Vector2(18f, 32f),
            autumnTempRange = new Vector2(6f, 16f),
            winterTempRange = new Vector2(-30f, -8f)
        };

        [Header("开局初始状态")]
        [SerializeField] private int startingDay = 1;
        [SerializeField] private ShichenType startingShichen = ShichenType.Mao; // 默认卯时清晨开局
        [SerializeField] private TimeSpeedPreset startingSpeed = TimeSpeedPreset.Normal1x;

        private bool _initialized;
        private float _shichenElapsedSeconds;
        private bool _greatCalamityBroadcasted;

        // 运行时只读状态属性
        public int TotalDaysElapsed { get; private set; } = 1;
        public int Year => ((TotalDaysElapsed - 1) / DaysPerYear) + 1;
        public int DayOfYear => ((TotalDaysElapsed - 1) % DaysPerYear) + 1;
        public SeasonType CurrentSeason => (SeasonType)((DayOfYear - 1) / DaysPerSeason);
        public int DayOfSeason => ((DayOfYear - 1) % DaysPerSeason) + 1;
        public ShichenType CurrentShichen { get; private set; } = ShichenType.Mao;
        public DayPhaseType CurrentDayPhase => WorldTimeDisplayHelper.GetDayPhase(CurrentShichen);
        public int GreatCalamityDaysRemaining => Mathf.Max(0, DaysPerYear - TotalDaysElapsed);

        public TimeSpeedPreset CurrentSpeedPreset { get; private set; } = TimeSpeedPreset.Normal1x;
        public float SpeedMultiplier { get; private set; } = 1f;
        public bool IsPaused => CurrentSpeedPreset == TimeSpeedPreset.Paused || SpeedMultiplier <= 0f;

        public float AmbientTemperatureCelsius { get; private set; }
        public bool IsRiverFrozen => AmbientTemperatureCelsius <= RiverFreezeTempCelsius;
        public bool IsSevereCold => AmbientTemperatureCelsius <= SevereColdTempCelsius;
        public Vector2 WindDirection { get; private set; } = new Vector2(0f, -1f);
        public float WindFromAngleDegrees { get; private set; }
        public WindCompassDirection WindCompass { get; private set; } = WindCompassDirection.North;
        public float WindStrength { get; private set; } = 0.3f;

        public float SecondsPerShichen => Mathf.Max(0.1f, config.realSecondsPerGameDay) / ShichenPerDay;
        public float CurrentShichenProgress01 => Mathf.Clamp01(_shichenElapsedSeconds / SecondsPerShichen);
        public float CurrentDayProgress01 => ((int)CurrentShichen + CurrentShichenProgress01) / ShichenPerDay;
        public WorldClimateConfig Config => config;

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

        /// <summary>
        /// 显式注册 EventBus 订阅（PlayMode 由 OnEnable 自动调用；EditMode 单元测试可主动调用以验证解耦链路）。
        /// </summary>
        public void RegisterEventSubscriptions()
        {
            EventBus.Subscribe<TimeScaleRequestEvent>(HandleTimeScaleRequest);
        }

        /// <summary>
        /// 显式注销 EventBus 订阅。
        /// </summary>
        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<TimeScaleRequestEvent>(HandleTimeScaleRequest);
        }

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// 确保在 PlayMode、EditMode 调试按钮或单元测试中均已完成状态初始化。
        /// </summary>
        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            if (config.realSecondsPerGameDay <= 0f)
            {
                config = WorldClimateConfig.CreateDefault();
            }

            ResetTime(startingDay, startingShichen, startingSpeed, broadcastInitialTick: false);
            _initialized = true;
        }

        /// <summary>
        /// 使用自定义配置初始化（便于数据驱动加载或单元测试）。
        /// </summary>
        public void Configure(WorldClimateConfig customConfig, int day = 1, ShichenType shichen = ShichenType.Mao, TimeSpeedPreset speed = TimeSpeedPreset.Normal1x)
        {
            config = customConfig;
            _initialized = true;
            ResetTime(day, shichen, speed, broadcastInitialTick: false);
        }

        /// <summary>
        /// 重置世界时间至指定天数、时辰与流速。
        /// </summary>
        public void ResetTime(
            int day = 1,
            ShichenType shichen = ShichenType.Mao,
            TimeSpeedPreset speed = TimeSpeedPreset.Normal1x,
            bool broadcastInitialTick = true)
        {
            _initialized = true;
            TotalDaysElapsed = Mathf.Max(1, day);
            CurrentShichen = shichen;
            _shichenElapsedSeconds = 0f;
            _greatCalamityBroadcasted = TotalDaysElapsed >= DaysPerYear;

            ApplySpeedPresetInternal(speed, broadcastEvent: false);
            RecalculateEnvironment();

            if (broadcastInitialTick)
            {
                PublishHourTick();
            }
        }

        /// <summary>
        /// 确定性推进仿真时钟（可由 Update 驱动，也可由单元测试/编辑器按钮直接调用）。
        /// </summary>
        public void Tick(float unscaledDeltaSeconds)
        {
            EnsureInitialized();

            if (IsPaused || unscaledDeltaSeconds <= 0f)
            {
                return;
            }

            _shichenElapsedSeconds += unscaledDeltaSeconds * SpeedMultiplier;
            float shichenDuration = SecondsPerShichen;

            while (_shichenElapsedSeconds >= shichenDuration)
            {
                _shichenElapsedSeconds -= shichenDuration;
                AdvanceSingleShichen();
            }
        }

        /// <summary>
        /// 切换时间流速（暂停 / 1x / 2x / 3x / 战术慢放）。
        /// </summary>
        public void SetSpeedPreset(TimeSpeedPreset preset)
        {
            EnsureInitialized();
            ApplySpeedPresetInternal(preset, broadcastEvent: true);
        }

        /// <summary>
        /// 手动推进指定个数的时辰（用于快进、剧情跳时、编辑器调试及单元测试）。
        /// </summary>
        public void AdvanceShichen(int count = 1)
        {
            EnsureInitialized();
            if (count <= 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                AdvanceSingleShichen();
            }
        }

        /// <summary>
        /// 手动推进指定天数（保持当前时辰，逐时辰触发完整物候与事件链路）。
        /// </summary>
        public void AdvanceDays(int days = 1)
        {
            if (days <= 0)
            {
                return;
            }

            AdvanceShichen(days * ShichenPerDay);
        }

        /// <summary>
        /// 直接跳转至目标天数与时辰（适合编辑器快速验证严冬封河与第 360 天大劫）。
        /// </summary>
        public void JumpToDay(int targetDay, ShichenType targetShichen = ShichenType.Mao)
        {
            EnsureInitialized();

            SeasonType previousSeason = CurrentSeason;
            TotalDaysElapsed = Mathf.Max(1, targetDay);
            CurrentShichen = targetShichen;
            _shichenElapsedSeconds = 0f;

            RecalculateEnvironment();

            if (CurrentSeason != previousSeason)
            {
                EventBus.Publish(new OnSeasonChanged(previousSeason, CurrentSeason, TotalDaysElapsed, Year));
            }

            EventBus.Publish(new OnDayChanged(
                TotalDaysElapsed,
                Year,
                DayOfYear,
                DayOfSeason,
                CurrentSeason,
                GreatCalamityDaysRemaining));

            PublishHourTick();

            if (CurrentShichen == ShichenType.You)
            {
                EventBus.Publish(new OnDuskTriggered(TotalDaysElapsed, CurrentSeason, AmbientTemperatureCelsius));
            }

            CheckAndBroadcastGreatCalamity();
        }

        private void AdvanceSingleShichen()
        {
            int nextShichenIndex = ((int)CurrentShichen + 1) % ShichenPerDay;
            bool dayWrapped = nextShichenIndex == 0;
            SeasonType previousSeason = CurrentSeason;

            CurrentShichen = (ShichenType)nextShichenIndex;

            if (dayWrapped)
            {
                TotalDaysElapsed++;
            }

            RecalculateEnvironment();

            if (dayWrapped)
            {
                if (CurrentSeason != previousSeason)
                {
                    EventBus.Publish(new OnSeasonChanged(previousSeason, CurrentSeason, TotalDaysElapsed, Year));
                }

                EventBus.Publish(new OnDayChanged(
                    TotalDaysElapsed,
                    Year,
                    DayOfYear,
                    DayOfSeason,
                    CurrentSeason,
                    GreatCalamityDaysRemaining));
            }

            PublishHourTick();

            if (CurrentShichen == ShichenType.You)
            {
                EventBus.Publish(new OnDuskTriggered(TotalDaysElapsed, CurrentSeason, AmbientTemperatureCelsius));
            }

            if (dayWrapped)
            {
                CheckAndBroadcastGreatCalamity();
            }
        }

        private void CheckAndBroadcastGreatCalamity()
        {
            if (!_greatCalamityBroadcasted && TotalDaysElapsed >= DaysPerYear)
            {
                _greatCalamityBroadcasted = true;
                EventBus.Publish(new OnGreatCalamityReached(TotalDaysElapsed, AmbientTemperatureCelsius));
            }
        }

        private void PublishHourTick()
        {
            OnHourTick tickEvent = new OnHourTick(
                TotalDaysElapsed,
                Year,
                DayOfYear,
                DayOfSeason,
                CurrentSeason,
                CurrentShichen,
                CurrentDayPhase,
                GreatCalamityDaysRemaining,
                AmbientTemperatureCelsius,
                IsRiverFrozen,
                IsSevereCold,
                WindDirection,
                WindFromAngleDegrees,
                WindCompass,
                WindStrength);

            EventBus.Publish(in tickEvent);
        }

        /// <summary>
        /// 基于当前季节、节气日进度、十二时辰昼夜温差及气候波纹计算环境温度（严格限定在 -30°C ~ +32°C）与风向风力。
        /// </summary>
        private void RecalculateEnvironment()
        {
            AmbientTemperatureCelsius = CalculateAmbientTemperature(
                CurrentSeason,
                DayOfSeason,
                CurrentShichen,
                TotalDaysElapsed);

            CalculateWind(
                CurrentSeason,
                TotalDaysElapsed,
                CurrentShichen,
                out float fromAngleDeg,
                out Vector2 blowDir,
                out WindCompassDirection compass,
                out float strength);

            WindFromAngleDegrees = fromAngleDeg;
            WindDirection = blowDir;
            WindCompass = compass;
            WindStrength = strength;
        }

        public float CalculateAmbientTemperature(SeasonType season, int dayOfSeason, ShichenType shichen, int totalDay)
        {
            Vector2 range = season switch
            {
                SeasonType.Spring => config.springTempRange,
                SeasonType.Summer => config.summerTempRange,
                SeasonType.Autumn => config.autumnTempRange,
                SeasonType.Winter => config.winterTempRange,
                _ => config.springTempRange
            };

            float seasonMin = Mathf.Min(range.x, range.y);
            float seasonMax = Mathf.Max(range.x, range.y);
            float seasonT = Mathf.Clamp01((dayOfSeason - 1f) / (DaysPerSeason - 1f));

            // 季内气候走势曲线：春渐暖、夏中盛、秋转凉、冬深寒（便于隆冬跌破 -15°C 封河线并直抵 -30°C）
            float seasonalProgress = season switch
            {
                SeasonType.Spring => Mathf.Lerp(0.15f, 0.85f, seasonT),
                SeasonType.Summer => 0.30f + Mathf.Sin(seasonT * Mathf.PI) * 0.60f,
                SeasonType.Autumn => Mathf.Lerp(0.85f, 0.15f, seasonT),
                SeasonType.Winter => Mathf.Lerp(0.75f, 0.08f, Mathf.Pow(seasonT, 0.75f)),
                _ => 0.5f
            };

            float baseTemp = Mathf.Lerp(seasonMin, seasonMax, seasonalProgress);
            float halfSpan = (seasonMax - seasonMin) * 0.5f;

            // 十二时辰昼夜温差：未时 (7) 最暖 (+1)，丑时 (1) 最冷 (-1)
            float shichenAngle = (((int)shichen - 7f) / ShichenPerDay) * Mathf.PI * 2f;
            float diurnalWave = Mathf.Cos(shichenAngle);

            // 多日寒潮/热浪确定性噪声波动
            float seedOffset = (config.climateSeed % 1000) * 0.137f;
            float weatherSample = Mathf.PerlinNoise(seedOffset + totalDay * 0.14f, seedOffset * 0.5f + (int)shichen * 0.03f);
            float weatherWave = (weatherSample - 0.5f) * 2f;

            float computed = baseTemp + diurnalWave * (halfSpan * 0.32f) + weatherWave * (halfSpan * 0.35f);
            computed = Mathf.Clamp(computed, seasonMin, seasonMax);
            return Mathf.Clamp(computed, MinAmbientTempCelsius, MaxAmbientTempCelsius);
        }

        private void CalculateWind(
            SeasonType season,
            int totalDay,
            ShichenType shichen,
            out float fromAngleDegrees,
            out Vector2 blowDirection,
            out WindCompassDirection compass,
            out float strength)
        {
            float seedOffset = (config.climateSeed % 1000) * 0.271f;
            float timeline = totalDay + ((int)shichen / (float)ShichenPerDay);

            // 朔北边关季风特征：秋冬多西北朔风，春夏偏东南微风
            float baseAngle = season switch
            {
                SeasonType.Spring => 135f, // 东南风
                SeasonType.Summer => 160f, // 偏南风
                SeasonType.Autumn => 320f, // 西北风
                SeasonType.Winter => 340f, // 北偏西朔风
                _ => 0f
            };

            float angleJitterRange = (season == SeasonType.Winter || season == SeasonType.Autumn) ? 50f : 75f;
            float angleNoise = (Mathf.PerlinNoise(seedOffset + timeline * 0.18f, 1.7f) - 0.5f) * 2f;
            fromAngleDegrees = Mathf.Repeat(baseAngle + angleNoise * angleJitterRange, 360f);

            // 气象来风角转为实际吹向向量（北=+Z，东=+X；北风 0° 向南 (0, -1) 吹）
            float blowRadians = (fromAngleDegrees + 180f) * Mathf.Deg2Rad;
            blowDirection = new Vector2(Mathf.Sin(blowRadians), Mathf.Cos(blowRadians)).normalized;

            int compassIndex = Mathf.FloorToInt(Mathf.Repeat(fromAngleDegrees + 22.5f, 360f) / 45f) % 8;
            compass = (WindCompassDirection)compassIndex;

            float baseStrength = season switch
            {
                SeasonType.Spring => 0.38f,
                SeasonType.Summer => 0.28f,
                SeasonType.Autumn => 0.52f,
                SeasonType.Winter => 0.72f,
                _ => 0.35f
            };
            float strengthNoise = (Mathf.PerlinNoise(seedOffset + timeline * 0.25f, 5.3f) - 0.5f) * 0.45f;
            strength = Mathf.Clamp01(baseStrength + strengthNoise);
        }

        private void HandleTimeScaleRequest(TimeScaleRequestEvent request)
        {
            SetSpeedPreset(request.RequestedPreset);
        }

        private void ApplySpeedPresetInternal(TimeSpeedPreset preset, bool broadcastEvent)
        {
            CurrentSpeedPreset = preset;
            SpeedMultiplier = preset switch
            {
                TimeSpeedPreset.Paused => 0f,
                TimeSpeedPreset.Normal1x => 1f,
                TimeSpeedPreset.Fast2x => 2f,
                TimeSpeedPreset.Ultra3x => 3f,
                TimeSpeedPreset.TacticalSlowMo => Mathf.Clamp(config.tacticalSlowMoMultiplier, 0.05f, 0.9f),
                _ => 1f
            };

            if (config.syncUnityTimeScale && Application.isPlaying)
            {
                Time.timeScale = SpeedMultiplier;
            }

            if (broadcastEvent)
            {
                EventBus.Publish(new OnTimeScaleChanged(CurrentSpeedPreset, SpeedMultiplier, IsPaused));
            }
        }
    }
}
