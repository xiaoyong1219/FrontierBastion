using FrontierBastion.Core;
using FrontierBastion.Narrative;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// NarrativeEventEngine 编辑器调试面板：无需 UI 预制体即可在 Inspector 直接试玩黄昏人性事件卡与五大结局判定。
    /// </summary>
    [CustomEditor(typeof(NarrativeEventEngine))]
    public class NarrativeEventEngineEditor : UnityEditor.Editor
    {
        private int _simulateDay = 10;

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            NarrativeEventEngine engine = (NarrativeEventEngine)target;
            engine.EnsureInitialized();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("黄昏网状人性叙事引擎 (JSON 驱动调试台)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"已加载事件总数：{engine.LoadedEvents.Count}  |  延时队列待触发：{engine.PendingDelayedEvents.Count}");
                if (engine.LastEndingResult.Ending != EndingType.None)
                {
                    EditorGUILayout.LabelField($"终局判定：{engine.LastEndingResult.Title} — {engine.LastEndingResult.Summary}", EditorStyles.wordWrappedLabel);
                }
            }

            if (engine.ActiveEvent != null)
            {
                EditorGUILayout.Space(4);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"【当前黄昏事件】{engine.ActiveEvent.Title} ({engine.ActiveEvent.EventId})", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(engine.ActiveEvent.Description, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.Space(4);

                    if (engine.ActiveEvent.Choices != null)
                    {
                        for (int i = 0; i < engine.ActiveEvent.Choices.Count; i++)
                        {
                            EventChoiceData choice = engine.ActiveEvent.Choices[i];
                            if (GUILayout.Button($"[{i + 1}] {choice.Label}"))
                            {
                                engine.ResolveActiveChoice(choice.ChoiceId);
                                Repaint();
                            }
                        }
                    }
                }
            }
            else
            {
                EditorGUILayout.Space(4);
                _simulateDay = EditorGUILayout.IntField("模拟评估天数", _simulateDay);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("评估并触发黄昏事件"))
                    {
                        engine.EvaluateAndTriggerDuskEvent(_simulateDay);
                        Repaint();
                    }
                    if (GUILayout.Button("模拟战后重伤事件"))
                    {
                        EventBus.Publish(new OnBattleEndedEvent(true, 20, 80, generalCriticallyInjured: true));
                        engine.EvaluatePostBattleEvent(_simulateDay);
                        Repaint();
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("重新读取 Events.json"))
                    {
                        engine.LoadEventsFromDefaultPath();
                        Repaint();
                    }
                    if (GUILayout.Button("立即试算五大结局"))
                    {
                        engine.EvaluateAndBroadcastEnding(isGateBreached: false);
                        Repaint();
                    }
                }
            }
        }
    }
}
