using System;
using FrontierBastion.Core;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// ResourceManager 编辑器调试面板：实时查看粮草/精钢/天工核心/民心/朝廷猜忌/五将好感与 Flags。
    /// </summary>
    [CustomEditor(typeof(ResourceManager))]
    public class ResourceManagerEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            ResourceManager rm = (ResourceManager)target;
            rm.EnsureInitialized();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("关隘民生与朝堂账本 (实时监控)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"当前第 {rm.CurrentDay} 天 | 上古天工核心：{rm.GetResource(ResourceType.CoresLeft)} / {ResourceManager.MaxAncientCores}",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    $"民心：{rm.GetResource(ResourceType.Morale)}/100 | 朝廷猜忌：{rm.GetResource(ResourceType.Suspicion)}/100 | 人口：{rm.GetResource(ResourceType.Population)} | 重伤：{rm.GetResource(ResourceType.Wounded)}",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"粮草：{rm.GetResource(ResourceType.Food)} | 小麦：{rm.GetResource(ResourceType.Wheat)} | 木材：{rm.GetResource(ResourceType.Wood)} | 青石：{rm.GetResource(ResourceType.Stone)} | 木炭：{rm.GetResource(ResourceType.Charcoal)}",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    $"生铁：{rm.GetResource(ResourceType.Iron)} | 精钢：{rm.GetResource(ResourceType.RefinedSteel)} | 银两：{rm.GetResource(ResourceType.Silver)} | 金创药：{rm.GetResource(ResourceType.Medicine)}",
                    EditorStyles.wordWrappedLabel);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(
                    $"五将好感：主将={rm.GetHeroAffinity(HeroId.HERO_MASTER)} | 陌刀将={rm.GetHeroAffinity(HeroId.HERO_GENERAL)} | 火器娘={rm.GetHeroAffinity(HeroId.HERO_ARTIFICER)} | 毒医={rm.GetHeroAffinity(HeroId.HERO_DOCTOR)} | 密探={rm.GetHeroAffinity(HeroId.HERO_SPY)}",
                    EditorStyles.wordWrappedMiniLabel);

                string flags = rm.ActiveFlags.Count > 0 ? string.Join(", ", rm.ActiveFlags) : "(无)";
                string techs = rm.UnlockedTechs.Count > 0 ? string.Join(", ", rm.UnlockedTechs) : "(无)";
                EditorGUILayout.LabelField($"已激活 Flags：{flags}", EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField($"已破译科技：{techs}", EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("快捷调试操作", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("消耗 1 枚天工核心")) rm.ModifyResource(ResourceType.CoresLeft, -1, "EditorTest");
                if (GUILayout.Button("粮草 -60")) rm.ModifyResource(ResourceType.Food, -60, "EditorTest");
                if (GUILayout.Button("伤兵 +10")) rm.ModifyResource(ResourceType.Wounded, 10, "EditorTest");
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("猜忌 +25")) rm.ModifyResource(ResourceType.Suspicion, 25, "EditorTest");
                if (GUILayout.Button("解锁连发神臂弩")) rm.UnlockTech("TECH_REPEATING_CROSSBOW");
                if (GUILayout.Button("重置开局账本")) rm.ResetToProfile(InitialResourceProfile.CreateDefault());
            }
        }
    }
}
