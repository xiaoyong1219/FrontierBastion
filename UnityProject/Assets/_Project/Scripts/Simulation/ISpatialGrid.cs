using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 单层空间影响场的统计快照（用于编辑器面板诊断、UI 概览与单元测试断言）。
    /// </summary>
    public readonly struct SpatialLayerStats
    {
        public readonly GridLayerType Layer;
        public readonly float Min;
        public readonly float Max;
        public readonly float Average;
        public readonly float AlertThreshold;
        public readonly int CellsExceedingThreshold;
        public readonly int TotalCells;

        public SpatialLayerStats(
            GridLayerType layer,
            float min,
            float max,
            float average,
            float alertThreshold,
            int cellsExceedingThreshold,
            int totalCells)
        {
            Layer = layer;
            Min = min;
            Max = max;
            Average = average;
            AlertThreshold = alertThreshold;
            CellsExceedingThreshold = cellsExceedingThreshold;
            TotalCells = totalCells;
        }
    }

    /// <summary>
    /// 统一空间影响场解耦读写接口（支持依赖注入与 Mock 测试，避免业务层直接耦合具体组件）。
    /// </summary>
    public interface ISpatialGrid
    {
        int GridSize { get; }
        float CellSize { get; }
        Vector3 GridOrigin { get; }
        float WorldExtent { get; }

        bool IsInBounds(int x, int z);
        Vector2Int WorldToGrid(Vector3 worldPos);
        Vector3 GridToWorldCenter(int x, int z);

        float GetValue(GridLayerType layer, Vector3 worldPos);
        float GetValue(GridLayerType layer, int x, int z);
        void SetValue(GridLayerType layer, Vector3 worldPos, float value);
        void SetValue(GridLayerType layer, int x, int z, float value);
        void AddValue(GridLayerType layer, int x, int z, float delta);

        void ApplyRadialInfluence(
            GridLayerType layer,
            Vector3 worldCenter,
            float worldRadius,
            float deltaCenterValue,
            RadialFalloffMode falloffMode = RadialFalloffMode.Linear);

        Texture2D UpdateAndGetHeatmapTexture(GridLayerType layer);
        SpatialLayerStats ComputeLayerStats(GridLayerType layer);
    }
}
