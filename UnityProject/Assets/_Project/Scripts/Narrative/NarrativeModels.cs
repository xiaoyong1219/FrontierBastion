using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace FrontierBastion.Narrative
{
    public class NarrativeEventData
    {
        [JsonProperty("event_id")]
        public string EventId;

        [JsonProperty("title")]
        public string Title;

        [JsonProperty("description")]
        public string Description;

        [JsonProperty("trigger_conditions")]
        public EventTriggerConditions TriggerConditions = new EventTriggerConditions();

        [JsonProperty("choices")]
        public List<EventChoiceData> Choices = new List<EventChoiceData>();
    }

    public class EventTriggerConditions
    {
        [JsonProperty("day_range")]
        public int[] DayRange;

        [JsonProperty("min_day")]
        public int? MinDay;

        [JsonProperty("max_food")]
        public int? MaxFood;

        [JsonProperty("min_suspicion")]
        public int? MinSuspicion;

        [JsonProperty("min_wounded")]
        public int? MinWounded;

        [JsonProperty("required_tech")]
        public string RequiredTech;

        [JsonProperty("required_flags")]
        public List<string> RequiredFlags;

        [JsonProperty("forbidden_flags")]
        public List<string> ForbiddenFlags;

        [JsonProperty("post_battle")]
        public bool PostBattle;

        [JsonProperty("delayed_only")]
        public bool DelayedOnly;
    }

    public class EventChoiceData
    {
        [JsonProperty("choice_id")]
        public string ChoiceId;

        [JsonProperty("label")]
        public string Label;

        [JsonProperty("resource_delta")]
        public Dictionary<string, int> ResourceDelta;

        [JsonProperty("hero_affinity_delta")]
        public Dictionary<string, int> HeroAffinityDelta;

        [JsonProperty("set_flags")]
        public List<string> SetFlags;

        [JsonProperty("schedule_delayed_event")]
        public DelayedEventScheduleData ScheduleDelayedEvent;

        [JsonProperty("spatial_influence")]
        public SpatialInfluencePayload SpatialInfluence;
    }

    public class DelayedEventScheduleData
    {
        [JsonProperty("event_id")]
        public string EventId;

        [JsonProperty("delay_days")]
        public int DelayDays;

        [JsonProperty("probability")]
        public float Probability = 1f;
    }

    public class SpatialInfluencePayload
    {
        [JsonProperty("layer")]
        public string Layer;

        [JsonProperty("world_center")]
        public float[] WorldCenter;

        [JsonProperty("world_radius")]
        public float WorldRadius;

        [JsonProperty("delta_center_value")]
        public float DeltaCenterValue;
    }

    /// <summary>
    /// 延时事件队列条目（按目标触发日排队）。
    /// </summary>
    [Serializable]
    public struct ScheduledDelayedEvent
    {
        public string EventId;
        public int TriggerOnDay;

        public ScheduledDelayedEvent(string eventId, int triggerOnDay)
        {
            EventId = eventId;
            TriggerOnDay = triggerOnDay;
        }
    }
}
