using System;
using System.Collections.Generic;
using System.IO;
using FrontierBastion.Core;
using Newtonsoft.Json;
using UnityEngine;

namespace FrontierBastion.Narrative
{
    /// <summary>
    /// JSON 驱动的黄昏网状人性叙事事件引擎。
    /// 订阅 EventBus 的 OnDuskTriggered（每日酉时）、OnBattleEndedEvent、OnGreatCalamityReached，
    /// 解析 Events.json 条件、维护延时事件队列，并将选项后果全部通过 EventBus 派发，严禁直接依赖业务单例。
    /// </summary>
    public class NarrativeEventEngine : MonoBehaviour
    {
        public const string DefaultConfigRelativePath = "_Project/Configs/Events.json";

        [Header("配置与依赖")]
        [SerializeField] private string configRelativePath = DefaultConfigRelativePath;

        [Tooltip("通过 Inspector 或代码注入的只读状态提供者（实现 IGameStateReader，例如 ResourceManager）")]
        [SerializeField] private MonoBehaviour gameStateReaderComponent;

        [Tooltip("确定性随机种子（用于延时事件概率掷骰，便于复现与单元测试）")]
        [SerializeField] private int randomSeed = 1127;

        private IGameStateReader _stateReader;
        private readonly List<NarrativeEventData> _allEvents = new List<NarrativeEventData>();
        private readonly Dictionary<string, NarrativeEventData> _eventById = new Dictionary<string, NarrativeEventData>(StringComparer.Ordinal);
        private readonly List<ScheduledDelayedEvent> _delayedQueue = new List<ScheduledDelayedEvent>();
        private System.Random _rng;
        private bool _initialized;

        public NarrativeEventData ActiveEvent { get; private set; }
        public IReadOnlyList<NarrativeEventData> LoadedEvents => _allEvents;
        public IReadOnlyList<ScheduledDelayedEvent> PendingDelayedEvents => _delayedQueue;
        public EndingEvaluationResult LastEndingResult { get; private set; }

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
            EventBus.Subscribe<OnDuskTriggered>(HandleDuskTriggered);
            EventBus.Subscribe<OnBattleEndedEvent>(HandleBattleEnded);
            EventBus.Subscribe<OnGreatCalamityReached>(HandleGreatCalamityReached);
        }

        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<OnDuskTriggered>(HandleDuskTriggered);
            EventBus.Unsubscribe<OnBattleEndedEvent>(HandleBattleEnded);
            EventBus.Unsubscribe<OnGreatCalamityReached>(HandleGreatCalamityReached);
        }

        public void EnsureInitialized()
        {
            if (_rng == null)
            {
                _rng = new System.Random(randomSeed);
            }

            if (_stateReader == null && gameStateReaderComponent is IGameStateReader reader)
            {
                _stateReader = reader;
            }

            if (_initialized)
            {
                return;
            }

            LoadEventsFromDefaultPath();
            _initialized = true;
        }

        /// <summary>
        /// 代码依赖注入入口（用于单元测试或引导器装配）。
        /// </summary>
        public void InitializeWith(IGameStateReader stateReader, string rawJsonContent = null, int? seed = null)
        {
            _stateReader = stateReader;
            if (stateReader is MonoBehaviour mb)
            {
                gameStateReaderComponent = mb;
            }

            if (seed.HasValue)
            {
                randomSeed = seed.Value;
            }

            _rng = new System.Random(randomSeed);
            _delayedQueue.Clear();
            ActiveEvent = null;
            LastEndingResult = default;

            if (!string.IsNullOrWhiteSpace(rawJsonContent))
            {
                LoadEventsFromJson(rawJsonContent);
            }
            else
            {
                LoadEventsFromDefaultPath();
            }

            _initialized = true;
        }

        public bool LoadEventsFromDefaultPath()
        {
            string fullPath = Path.Combine(Application.dataPath, configRelativePath);
            if (!File.Exists(fullPath))
            {
                Debug.LogWarning($"[NarrativeEventEngine] 未找到事件配置文件：{fullPath}");
                return false;
            }

            string json = File.ReadAllText(fullPath);
            return LoadEventsFromJson(json);
        }

        public bool LoadEventsFromJson(string json)
        {
            _allEvents.Clear();
            _eventById.Clear();

            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            List<NarrativeEventData> parsed = JsonConvert.DeserializeObject<List<NarrativeEventData>>(json);
            if (parsed == null)
            {
                return false;
            }

            for (int i = 0; i < parsed.Count; i++)
            {
                NarrativeEventData item = parsed[i];
                if (item == null || string.IsNullOrEmpty(item.EventId))
                {
                    continue;
                }

                _allEvents.Add(item);
                _eventById[item.EventId] = item;
            }

            return true;
        }

        /// <summary>
        /// 按当前全局指标与天数评估并触发 1 个符合条件的黄昏事件（优先消费到期的延时后续事件）。
        /// </summary>
        public NarrativeEventData EvaluateAndTriggerDuskEvent(int? overrideDay = null)
        {
            EnsureInitialized();
            if (_stateReader == null || ActiveEvent != null)
            {
                return ActiveEvent;
            }

            int day = overrideDay ?? _stateReader.CurrentDay;

            // 1. 优先检查到期延时事件队列
            for (int i = 0; i < _delayedQueue.Count; i++)
            {
                ScheduledDelayedEvent scheduled = _delayedQueue[i];
                if (day < scheduled.TriggerOnDay)
                {
                    continue;
                }

                _delayedQueue.RemoveAt(i);
                if (_eventById.TryGetValue(scheduled.EventId, out NarrativeEventData delayedEvt) &&
                    AreConditionsMet(delayedEvt.TriggerConditions, day, isPostBattle: false, isFromDelayedQueue: true))
                {
                    ActivateEvent(delayedEvt);
                    return delayedEvt;
                }

                i--;
            }

            // 2. 检索常规黄昏事件池
            for (int i = 0; i < _allEvents.Count; i++)
            {
                NarrativeEventData candidate = _allEvents[i];
                if (AreConditionsMet(candidate.TriggerConditions, day, isPostBattle: false, isFromDelayedQueue: false))
                {
                    ActivateEvent(candidate);
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// 评估战后专属事件（如《断臂求生》）。
        /// </summary>
        public NarrativeEventData EvaluatePostBattleEvent(int? overrideDay = null)
        {
            EnsureInitialized();
            if (_stateReader == null || ActiveEvent != null)
            {
                return ActiveEvent;
            }

            int day = overrideDay ?? _stateReader.CurrentDay;
            for (int i = 0; i < _allEvents.Count; i++)
            {
                NarrativeEventData candidate = _allEvents[i];
                if (candidate.TriggerConditions != null &&
                    candidate.TriggerConditions.PostBattle &&
                    AreConditionsMet(candidate.TriggerConditions, day, isPostBattle: true, isFromDelayedQueue: false))
                {
                    ActivateEvent(candidate);
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// 执行当前激活事件的指定选项，并通过 EventBus 原子派发全部资源、好感、标记、延时链与空间影响后果。
        /// </summary>
        public bool ResolveActiveChoice(string choiceId, float? deterministicRollOverride = null)
        {
            EnsureInitialized();
            if (ActiveEvent == null || string.IsNullOrEmpty(choiceId))
            {
                return false;
            }

            EventChoiceData choice = null;
            if (ActiveEvent.Choices != null)
            {
                for (int i = 0; i < ActiveEvent.Choices.Count; i++)
                {
                    if (string.Equals(ActiveEvent.Choices[i].ChoiceId, choiceId, StringComparison.Ordinal))
                    {
                        choice = ActiveEvent.Choices[i];
                        break;
                    }
                }
            }

            if (choice == null)
            {
                return false;
            }

            string resolvedEventId = ActiveEvent.EventId;

            // 1. 资源增减
            if (choice.ResourceDelta != null)
            {
                foreach (KeyValuePair<string, int> kvp in choice.ResourceDelta)
                {
                    if (ResourceManager.TryParseResourceKey(kvp.Key, out ResourceType resType))
                    {
                        EventBus.Publish(new ResourceDeltaCommand(resType, kvp.Value, $"{resolvedEventId}:{choice.ChoiceId}"));
                    }
                }
            }

            // 2. 五将好感度增减
            if (choice.HeroAffinityDelta != null)
            {
                foreach (KeyValuePair<string, int> kvp in choice.HeroAffinityDelta)
                {
                    if (ResourceManager.TryParseHeroKey(kvp.Key, out HeroId hero))
                    {
                        EventBus.Publish(new HeroAffinityDeltaCommand(hero, kvp.Value));
                    }
                }
            }

            // 3. 写入全局状态标记
            if (choice.SetFlags != null)
            {
                for (int i = 0; i < choice.SetFlags.Count; i++)
                {
                    EventBus.Publish(new SetWorldFlagCommand(choice.SetFlags[i], true));
                }
            }

            // 4. 调度延时后续事件（如收容流民 -> 3天后 30% 概率触发细作纵火）
            if (choice.ScheduleDelayedEvent != null && !string.IsNullOrEmpty(choice.ScheduleDelayedEvent.EventId))
            {
                float roll = deterministicRollOverride ?? (float)_rng.NextDouble();
                if (roll <= choice.ScheduleDelayedEvent.Probability)
                {
                    int currentDay = _stateReader != null ? _stateReader.CurrentDay : 1;
                    int triggerDay = currentDay + Mathf.Max(1, choice.ScheduleDelayedEvent.DelayDays);
                    _delayedQueue.Add(new ScheduledDelayedEvent(choice.ScheduleDelayedEvent.EventId, triggerDay));
                }
            }

            // 5. 联动 128x128 空间影响场（如细作纵火/焚城计直接拉高火险层）
            if (choice.SpatialInfluence != null &&
                Enum.TryParse(choice.SpatialInfluence.Layer, ignoreCase: true, out GridLayerType layer))
            {
                Vector3 center = Vector3.zero;
                if (choice.SpatialInfluence.WorldCenter != null && choice.SpatialInfluence.WorldCenter.Length >= 3)
                {
                    center = new Vector3(
                        choice.SpatialInfluence.WorldCenter[0],
                        choice.SpatialInfluence.WorldCenter[1],
                        choice.SpatialInfluence.WorldCenter[2]);
                }

                EventBus.Publish(new ApplySpatialInfluenceEvent(
                    layer,
                    center,
                    choice.SpatialInfluence.WorldRadius,
                    choice.SpatialInfluence.DeltaCenterValue,
                    RadialFalloffMode.Linear));
            }

            ActiveEvent = null;
            EventBus.Publish(new OnNarrativeChoiceResolved(resolvedEventId, choice.ChoiceId, choice.Label));
            return true;
        }

        public EndingEvaluationResult EvaluateAndBroadcastEnding(bool isGateBreached = false)
        {
            EnsureInitialized();
            LastEndingResult = EndingEvaluator.Evaluate(_stateReader, isGateBreached);
            EventBus.Publish(new OnEndingEvaluated(LastEndingResult.Ending, LastEndingResult.Title, LastEndingResult.Summary));
            return LastEndingResult;
        }

        private bool AreConditionsMet(EventTriggerConditions cond, int currentDay, bool isPostBattle, bool isFromDelayedQueue)
        {
            if (cond == null)
            {
                return !isPostBattle;
            }

            if (cond.DelayedOnly && !isFromDelayedQueue)
            {
                return false;
            }

            if (cond.PostBattle != isPostBattle)
            {
                return false;
            }

            if (cond.DayRange != null && cond.DayRange.Length == 2)
            {
                if (currentDay < cond.DayRange[0] || currentDay > cond.DayRange[1])
                {
                    return false;
                }
            }

            if (cond.MinDay.HasValue && currentDay < cond.MinDay.Value)
            {
                return false;
            }

            if (cond.MaxFood.HasValue && _stateReader.GetResource(ResourceType.Food) > cond.MaxFood.Value)
            {
                return false;
            }

            if (cond.MinSuspicion.HasValue && _stateReader.GetResource(ResourceType.Suspicion) < cond.MinSuspicion.Value)
            {
                return false;
            }

            if (cond.MinWounded.HasValue && _stateReader.GetResource(ResourceType.Wounded) < cond.MinWounded.Value)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(cond.RequiredTech) && !_stateReader.HasTech(cond.RequiredTech))
            {
                return false;
            }

            if (cond.RequiredFlags != null)
            {
                for (int i = 0; i < cond.RequiredFlags.Count; i++)
                {
                    if (!_stateReader.HasFlag(cond.RequiredFlags[i]))
                    {
                        return false;
                    }
                }
            }

            if (cond.ForbiddenFlags != null)
            {
                for (int i = 0; i < cond.ForbiddenFlags.Count; i++)
                {
                    if (_stateReader.HasFlag(cond.ForbiddenFlags[i]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void ActivateEvent(NarrativeEventData evt)
        {
            ActiveEvent = evt;
            EventBus.Publish(new OnNarrativeEventTriggered(
                evt.EventId,
                evt.Title,
                evt.Description,
                evt.Choices != null ? evt.Choices.Count : 0));
        }

        private void HandleDuskTriggered(OnDuskTriggered dusk)
        {
            EvaluateAndTriggerDuskEvent(dusk.TotalDaysElapsed);
        }

        private void HandleBattleEnded(OnBattleEndedEvent battle)
        {
            if (battle.GeneralCriticallyInjured)
            {
                EventBus.Publish(new SetWorldFlagCommand("GENERAL_CRITICAL_INJURY", true));
            }

            if (battle.FriendlyCasualties > 0)
            {
                // GDD 3.2：战场倒下士兵约 45% 进入重伤濒死待医馆抢救
                int wounded = Mathf.RoundToInt(battle.FriendlyCasualties * 0.45f);
                if (wounded > 0)
                {
                    EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wounded, wounded, "BattleWounded"));
                }
            }

            EvaluatePostBattleEvent();
        }

        private void HandleGreatCalamityReached(OnGreatCalamityReached _)
        {
            EvaluateAndBroadcastEnding(isGateBreached: false);
        }
    }
}
