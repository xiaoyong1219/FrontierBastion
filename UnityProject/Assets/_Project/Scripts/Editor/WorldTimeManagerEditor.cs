using FrontierBastion.Core;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// WorldTimeManager 编辑器调试面板。
    /// 支持在空场景的 EditMode 与 PlayMode 下直接验证十二时辰推进、变速、四季温差、封河阈值与大劫倒计时。
    /// </summary>
    [CustomEditor(typeof(WorldTimeManager))]
    public class WorldTimeManagerEditor : UnityEditor.Editor
    {
        private int _capturedHourTicks;
        private int _capturedDayChanges;
        private int _capturedSeasonChanges;
        private int _capturedDuskTriggers;
        private bool _capturedCalamity;

        private void OnEnable()
        {
            ResetCapturedCounters();
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
            EventBus.Subscribe<OnDayChanged>(HandleDayChanged);
            EventBus.Subscribe<OnSeasonChanged>(HandleSeasonChanged);
            EventBus.Subscribe<OnDuskTriggered>(HandleDuskTriggered);
            EventBus.Subscribe<OnGreatCalamityReached>(HandleGreatCalamity);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
            EventBus.Unsubscribe<OnDayChanged>(HandleDayChanged);
            EventBus.Unsubscribe<OnSeasonChanged>(HandleSeasonChanged);
            EventBus.Unsubscribe<OnDuskTriggered>(HandleDuskTriggered);
            EventBus.Unsubscribe<OnGreatCalamityReached>(HandleGreatCalamity);
        }

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            WorldTimeManager manager = (WorldTimeManager)target;
            manager.EnsureInitialized();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("时空与物候实时遥测 (空场景调试面板)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string seasonName = WorldTimeDisplayHelper.GetSeasonName(manager.CurrentSeason);
                string shichenName = WorldTimeDisplayHelper.GetShichenName(manager.CurrentShichen);
                string phaseName = WorldTimeDisplayHelper.GetDayPhaseName(manager.CurrentDayPhase);
                string windName = WorldTimeDisplayHelper.GetWindCompassName(manager.WindCompass);

                EditorGUILayout.LabelField(
                    $"纪年进度：第 {manager.Year} 年 · 第 {manager.DayOfYear}/360 天（累计第 {manager.TotalDaysElapsed} 天）",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"四季物候：{seasonName}（季内第 {manager.DayOfSeason}/{WorldTimeManager.DaysPerSeason} 天）",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"当前时辰：{shichenName} · {phaseName}（时辰进度 {manager.CurrentShichenProgress01 * 100f:F0}%）",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"360天大劫倒计时：{(manager.GreatCalamityDaysRemaining > 0 ? $"剩余 {manager.GreatCalamityDaysRemaining} 天" : "【大劫已至！】")}",
                    EditorStyles.wordWrappedLabel);

                EditorGUILayout.Space(4);
                string riverState = manager.IsRiverFrozen ? "【冰封可强渡 (<= -15°C)】" : "河水湍急阻敌";
                string coldState = manager.IsSevereCold ? " · 【极寒失温警告 (<= -18°C)】" : string.Empty;
                EditorGUILayout.LabelField(
                    $"环境温度：{manager.AmbientTemperatureCelsius:+0.0;-0.0;0.0}°C  |  {riverState}{coldState}",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"风向风力：{windName}（来风 {manager.WindFromAngleDegrees:F0}°） | 风力 {manager.WindStrength:F2} | 吹向 ({manager.WindDirection.x:F2}, {manager.WindDirection.y:F2})",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"当前流速：{manager.CurrentSpeedPreset}（{manager.SpeedMultiplier:F2}x，1时辰={manager.SecondsPerShichen:F0}s）",
                    EditorStyles.wordWrappedLabel);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(
                    $"EventBus 捕获统计：HourTick={_capturedHourTicks} | Day={_capturedDayChanges} | Season={_capturedSeasonChanges} | Dusk={_capturedDuskTriggers} | Calamity={_capturedCalamity}",
                    EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("流速控制（支持通过 EventBus 解耦切换）", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("暂停 0x")) RequestSpeed(manager, TimeSpeedPreset.Paused);
                if (GUILayout.Button("1x")) RequestSpeed(manager, TimeSpeedPreset.Normal1x);
                if (GUILayout.Button("2x")) RequestSpeed(manager, TimeSpeedPreset.Fast2x);
                if (GUILayout.Button("3x")) RequestSpeed(manager, TimeSpeedPreset.Ultra3x);
                if (GUILayout.Button("慢放 0.25x")) RequestSpeed(manager, TimeSpeedPreset.TacticalSlowMo);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("快速时间跃迁验证", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+1 时辰"))
                {
                    manager.AdvanceShichen(1);
                    Repaint();
                }
                if (GUILayout.Button("+1 天 (12时辰)"))
                {
                    manager.AdvanceDays(1);
                    Repaint();
                }
                if (GUILayout.Button("+1 季 (90天)"))
                {
                    manager.AdvanceDays(WorldTimeManager.DaysPerSeason);
                    Repaint();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("跳至严冬封河 (第320天·寅时)"))
                {
                    manager.JumpToDay(320, ShichenType.Yin);
                    Repaint();
                }
                if (GUILayout.Button("跳至第360天大劫"))
                {
                    manager.JumpToDay(360, ShichenType.You);
                    Repaint();
                }
            }

            if (GUILayout.Button("重置时间（第1天·卯时）并清空事件计数"))
            {
                ResetCapturedCounters();
                manager.ResetTime(1, ShichenType.Mao, TimeSpeedPreset.Normal1x, broadcastInitialTick: true);
                Repaint();
            }
        }

        private void RequestSpeed(WorldTimeManager manager, TimeSpeedPreset preset)
        {
            if (Application.isPlaying)
            {
                EventBus.Publish(new TimeScaleRequestEvent(preset));
            }
            else
            {
                manager.SetSpeedPreset(preset);
            }
            Repaint();
        }

        private void ResetCapturedCounters()
        {
            _capturedHourTicks = 0;
            _capturedDayChanges = 0;
            _capturedSeasonChanges = 0;
            _capturedDuskTriggers = 0;
            _capturedCalamity = false;
        }

        private void HandleHourTick(OnHourTick _) => _capturedHourTicks++;
        private void HandleDayChanged(OnDayChanged _) => _capturedDayChanges++;
        private void HandleSeasonChanged(OnSeasonChanged _) => _capturedSeasonChanges++;
        private void HandleDuskTriggered(OnDuskTriggered _) => _capturedDuskTriggers++;
        private void HandleGreatCalamity(OnGreatCalamityReached _) => _capturedCalamity = true;
    }
}
