using FrontierBastion.Core;
using FrontierBastion.Simulation;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// UnifiedSpatialGrid 编辑器调试与热力图实时预览面板。
    /// 无需美术模型或地形材质，即可在 Inspector 中直接预览 128x128 热力图并测试圆形影响扩散。
    /// </summary>
    [CustomEditor(typeof(UnifiedSpatialGrid))]
    public class UnifiedSpatialGridEditor : UnityEditor.Editor
    {
        private Vector3 _probeWorldPos = new Vector3(128f, 0f, 128f);
        private float _testRadius = 24f;
        private float _testDelta = 50f;
        private RadialFalloffMode _testFalloff = RadialFalloffMode.Linear;
        private bool _probeInitialized;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            UnifiedSpatialGrid grid = (UnifiedSpatialGrid)target;
            grid.EnsureInitialized();

            if (!_probeInitialized)
            {
                float halfExtent = grid.WorldExtent * 0.5f;
                _probeWorldPos = grid.GridOrigin + new Vector3(halfExtent, 0f, halfExtent);
                _probeInitialized = true;
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("128x128 统一空间影响场 · 实时热力图调试", EditorStyles.boldLabel);

            GridLayerType selectedLayer = (GridLayerType)EditorGUILayout.EnumPopup("预览图层", grid.ActivePreviewLayer);
            if (selectedLayer != grid.ActivePreviewLayer || grid.HeatmapTexture == null)
            {
                grid.UpdateAndGetHeatmapTexture(selectedLayer);
            }

            // 统计信息
            SpatialLayerStats stats = grid.ComputeLayerStats(grid.ActivePreviewLayer);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"当前图层：{WorldTimeDisplayHelper.GetGridLayerName(stats.Layer)}");
                EditorGUILayout.LabelField($"网格尺寸：{grid.GridSize} x {grid.GridSize}（覆盖 {grid.WorldExtent:F0}m x {grid.WorldExtent:F0}m）");
                EditorGUILayout.LabelField($"数值范围：Min={stats.Min:F1} | Avg={stats.Average:F1} | Max={stats.Max:F1}");
                EditorGUILayout.LabelField($"超阈值格数 (>= {stats.AlertThreshold:F0})：{stats.CellsExceedingThreshold} / {stats.TotalCells}");
            }

            // 实时 Texture2D 预览
            if (grid.HeatmapTexture != null)
            {
                Rect previewRect = GUILayoutUtility.GetRect(220f, 220f, GUILayout.ExpandWidth(false));
                previewRect.x += (EditorGUIUtility.currentViewWidth - 220f - 40f) * 0.5f;
                EditorGUI.DrawPreviewTexture(previewRect, grid.HeatmapTexture, null, ScaleMode.ScaleToFit);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("坐标探针与圆形扩散测试", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _probeWorldPos = EditorGUILayout.Vector3Field("探针/扩散中心 (World)", _probeWorldPos);
                _testRadius = EditorGUILayout.Slider("扩散半径 (米)", _testRadius, 2f, 80f);
                _testDelta = EditorGUILayout.Slider("中心增量 (Delta)", _testDelta, -100f, 100f);
                _testFalloff = (RadialFalloffMode)EditorGUILayout.EnumPopup("衰减曲线", _testFalloff);

                Vector2Int cell = grid.WorldToGrid(_probeWorldPos);
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField(
                    $"格点 [{cell.x}, {cell.y}] 四层读数：水脉={grid.GetValue(GridLayerType.WaterVein, cell.x, cell.y):F1} | " +
                    $"火险={grid.GetValue(GridLayerType.FireHazard, cell.x, cell.y):F1} | " +
                    $"肥力={grid.GetValue(GridLayerType.SoilFertility, cell.x, cell.y):F1} | " +
                    $"取暖={grid.GetValue(GridLayerType.WarmthCoverage, cell.x, cell.y):+0.0;-0.0;0.0}°C",
                    EditorStyles.wordWrappedMiniLabel);
            }

            if (GUILayout.Button("施加自定义圆形影响（当前预览图层）"))
            {
                grid.ApplyRadialInfluence(grid.ActivePreviewLayer, _probeWorldPos, _testRadius, _testDelta, _testFalloff);
                grid.UpdateAndGetHeatmapTexture(grid.ActivePreviewLayer);
                Repaint();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("模拟火源 (+65火险)"))
                {
                    ApplyAndPreview(grid, GridLayerType.FireHazard, _probeWorldPos, _testRadius, 65f);
                }
                if (GUILayout.Button("模拟水井灭火 (-50火险)"))
                {
                    ApplyAndPreview(grid, GridLayerType.FireHazard, _probeWorldPos, _testRadius, -50f);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("模拟火盆取暖 (+25°C)"))
                {
                    ApplyAndPreview(grid, GridLayerType.WarmthCoverage, _probeWorldPos, _testRadius, 25f);
                }
                if (GUILayout.Button("模拟耕作耗肥 (-35肥力)"))
                {
                    ApplyAndPreview(grid, GridLayerType.SoilFertility, _probeWorldPos, _testRadius, -35f);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重新生成四层网格"))
                {
                    grid.InitializeLayers(grid.Config.generationSeed);
                    grid.UpdateAndGetHeatmapTexture(grid.ActivePreviewLayer);
                    Repaint();
                }
                if (GUILayout.Button("刷新热力图纹理"))
                {
                    grid.UpdateAndGetHeatmapTexture(grid.ActivePreviewLayer);
                    Repaint();
                }
            }
        }

        private void ApplyAndPreview(UnifiedSpatialGrid grid, GridLayerType layer, Vector3 center, float radius, float delta)
        {
            if (Application.isPlaying)
            {
                // 运行时走 EventBus 验证跨模块零单例解耦链路
                EventBus.Publish(new ApplySpatialInfluenceEvent(layer, center, radius, delta, _testFalloff));
            }
            else
            {
                grid.ApplyRadialInfluence(layer, center, radius, delta, _testFalloff);
            }

            grid.UpdateAndGetHeatmapTexture(layer);
            Repaint();
        }
    }
}
