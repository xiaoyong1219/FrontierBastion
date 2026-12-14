using FrontierBastion.Combat;
using FrontierBastion.Core;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// FrontierBattlefieldController 编辑器战场机关调试台：一键测试瓮城铁闸、冰河封冻破冰与天工核心过载。
    /// </summary>
    [CustomEditor(typeof(FrontierBattlefieldController))]
    public class FrontierBattlefieldEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            FrontierBattlefieldController bf = (FrontierBattlefieldController)target;

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("三层立体雪关战场机关 · 实时调试台", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"中层瓮城千斤铁闸：{(bf.IsBarbicanGateClosed ? "【已落闸封闭】" : "开启状态")}");
                EditorGUILayout.LabelField($"底层冰河状态：{(bf.IsRiverFrozen ? "【冰封可渡】" : (bf.IsRiverIceShattered ? "【薄冰已炸裂】" : "春水急流不可渡"))}（上次环境温度 {bf.LastAmbientTemperature:F1}°C）");
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("切换瓮城千斤铁闸"))
                {
                    bf.ToggleBarbicanGate();
                    Repaint();
                }
                if (GUILayout.Button("引爆冰河破冰 (消耗1天工核心)"))
                {
                    bf.TryTriggerAncientCoreOverload(AncientCoreAbilityType.DetonateRiverIceMines, new Vector3(128f, 0f, 60f), 40f);
                    Repaint();
                }
            }

            if (GUILayout.Button("全城连弩超载齐射 (消耗1天工核心)"))
            {
                bf.TryTriggerAncientCoreOverload(AncientCoreAbilityType.OverloadRepeatingVolley, new Vector3(128f, 0f, 60f), 60f);
                Repaint();
            }
        }
    }
}
