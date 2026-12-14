using System;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 128x128 统一二维空间影响场配置（数据驱动）。
    /// </summary>
    [Serializable]
    public struct SpatialGridConfig
    {
        [Tooltip("网格边长（GDD 规范：128 x 128）")]
        public int gridSize;

        [Tooltip("单个网格的世界尺寸（米）")]
        public float cellSize;

        [Tooltip("网格左下角（最小 X/Z）世界坐标原点")]
        public Vector3 gridOrigin;

        [Tooltip("程序化水脉与肥力初值生成的随机种子")]
        public int generationSeed;

        [Tooltip("地下水脉与土壤肥力的 Perlin 噪声频率")]
        public float noiseFrequency;

        [Tooltip("是否在接收到 OnHourTick 时响应四季气候（夏季火险漂移、寒冬取暖衰减、休耕肥力微弱恢复）")]
        public bool enableHourlyClimateResponse;

        [Tooltip("是否同步写入全局 Shader 属性（供地形热力图叠加 Shader 采样）")]
        public bool pushToGlobalShaderProperties;

        public static SpatialGridConfig CreateDefault()
        {
            return new SpatialGridConfig
            {
                gridSize = 128,
                cellSize = 2.0f,
                gridOrigin = Vector3.zero,
                generationSeed = 2026,
                noiseFrequency = 0.08f,
                enableHourlyClimateResponse = true,
                pushToGlobalShaderProperties = true
            };
        }
    }

    /// <summary>
    /// 128x128 统一二维空间影响场（UnifiedSpatialGrid）。
    /// 承载水脉（WaterVein）、火险（FireHazard）、土壤肥力（SoilFertility）、寒冬取暖（WarmthCoverage）四层数据，
    /// 支持圆形半径影响扩散、动态 Texture2D 热力图生成，并通过 EventBus 与时空/建筑模块完全解耦。
    /// </summary>
    public class UnifiedSpatialGrid : MonoBehaviour, ISpatialGrid
    {
        public const float FireAutoIgniteThreshold = 70f;

        private static readonly int GlobalHeatmapTexId = Shader.PropertyToID("_FrontierHeatmapTex");
        private static readonly int GlobalGridBoundsId = Shader.PropertyToID("_FrontierGridBounds");

        [Header("统一空间场配置")]
        [SerializeField] private SpatialGridConfig config = new SpatialGridConfig
        {
            gridSize = 128,
            cellSize = 2.0f,
            gridOrigin = Vector3.zero,
            generationSeed = 2026,
            noiseFrequency = 0.08f,
            enableHourlyClimateResponse = true,
            pushToGlobalShaderProperties = true
        };

        [Header("调试与预览")]
        [SerializeField] private GridLayerType activePreviewLayer = GridLayerType.WaterVein;
        [SerializeField] private bool drawBoundsGizmo = true;

        // 使用一维连续数组（128*128 = 16,384）提升 CPU 缓存命中率，并为未来 Burst/Jobs 预留零拷贝结构
        private float[] _waterVeinLayer;
        private float[] _fireHazardLayer;
        private float[] _soilFertilityLayer;
        private float[] _warmthLayer;

        private Texture2D _heatmapTexture;
        private Color32[] _pixelBuffer;
        private bool _isInitialized;
        private int _allocatedGridSize;

        public int GridSize => Mathf.Max(8, config.gridSize);
        public float CellSize => Mathf.Max(0.1f, config.cellSize);
        public Vector3 GridOrigin => config.gridOrigin;
        public float WorldExtent => GridSize * CellSize;
        public SpatialGridConfig Config => config;
        public GridLayerType ActivePreviewLayer
        {
            get => activePreviewLayer;
            set => activePreviewLayer = value;
        }
        public Texture2D HeatmapTexture => _heatmapTexture;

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
        /// 显式注册 EventBus 订阅（PlayMode 由 OnEnable 自动调用；EditMode 单元测试可主动调用验证跨模块解耦通信）。
        /// </summary>
        public void RegisterEventSubscriptions()
        {
            EventBus.Subscribe<ApplySpatialInfluenceEvent>(HandleApplySpatialInfluence);
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
        }

        /// <summary>
        /// 显式注销 EventBus 订阅。
        /// </summary>
        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<ApplySpatialInfluenceEvent>(HandleApplySpatialInfluence);
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
        }

        private void OnDestroy()
        {
            ReleaseHeatmapTexture();
        }

        /// <summary>
        /// 确保在 PlayMode、EditMode 调试按钮及单元测试中均安全完成四层数组与热力图纹理初始化。
        /// </summary>
        public void EnsureInitialized()
        {
            int targetSize = GridSize;
            if (_isInitialized && _allocatedGridSize == targetSize && _waterVeinLayer != null && _heatmapTexture != null)
            {
                return;
            }

            InitializeLayers(config.generationSeed);
        }

        /// <summary>
        /// 使用自定义配置重新初始化（便于关卡数据驱动加载或单元测试）。
        /// </summary>
        public void Configure(SpatialGridConfig customConfig)
        {
            config = customConfig;
            InitializeLayers(config.generationSeed);
        }

        /// <summary>
        /// 初始化四层空间场并生成初始水脉与黑土肥力分布。
        /// </summary>
        public void InitializeLayers(int seed)
        {
            config.generationSeed = seed;
            int size = GridSize;
            int totalCells = size * size;
            _allocatedGridSize = size;

            _waterVeinLayer = new float[totalCells];
            _fireHazardLayer = new float[totalCells];
            _soilFertilityLayer = new float[totalCells];
            _warmthLayer = new float[totalCells];

            if (_heatmapTexture == null || _heatmapTexture.width != size || _heatmapTexture.height != size)
            {
                ReleaseHeatmapTexture();
                _heatmapTexture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "FrontierBastion_SpatialHeatmap",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            if (_pixelBuffer == null || _pixelBuffer.Length != totalCells)
            {
                _pixelBuffer = new Color32[totalCells];
            }

            float freq = Mathf.Max(0.005f, config.noiseFrequency);
            // 确定性种子偏移
            float seedOffsetX = (seed & 0x3FF) * 0.731f;
            float seedOffsetZ = ((seed >> 10) & 0x3FF) * 0.917f + 37.2f;

            for (int z = 0; z < size; z++)
            {
                int rowOffset = z * size;
                for (int x = 0; x < size; x++)
                {
                    float noise = Mathf.PerlinNoise(seedOffsetX + x * freq, seedOffsetZ + z * freq);
                    float fertilityNoise = Mathf.PerlinNoise(seedOffsetX * 0.5f + x * freq * 1.15f + 19.4f, seedOffsetZ * 0.5f + z * freq * 1.15f);

                    int index = rowOffset + x;
                    _waterVeinLayer[index] = Mathf.Clamp(noise * 100f, 5f, 100f);
                    _soilFertilityLayer[index] = Mathf.Clamp(((1f - noise * 0.35f) * 0.65f + fertilityNoise * 0.35f) * 95f, 20f, 100f);
                    _fireHazardLayer[index] = 10f;
                    _warmthLayer[index] = 0f;
                }
            }

            _isInitialized = true;
            UpdateAndGetHeatmapTexture(activePreviewLayer);
        }

        public bool IsInBounds(int x, int z)
        {
            return x >= 0 && x < _allocatedGridSize && z >= 0 && z < _allocatedGridSize;
        }

        public Vector2Int WorldToGrid(Vector3 worldPos)
        {
            EnsureInitialized();
            int x = Mathf.FloorToInt((worldPos.x - config.gridOrigin.x) / CellSize);
            int z = Mathf.FloorToInt((worldPos.z - config.gridOrigin.z) / CellSize);
            return new Vector2Int(
                Mathf.Clamp(x, 0, _allocatedGridSize - 1),
                Mathf.Clamp(z, 0, _allocatedGridSize - 1));
        }

        public Vector3 GridToWorldCenter(int x, int z)
        {
            EnsureInitialized();
            int cx = Mathf.Clamp(x, 0, _allocatedGridSize - 1);
            int cz = Mathf.Clamp(z, 0, _allocatedGridSize - 1);
            float half = CellSize * 0.5f;
            return new Vector3(
                config.gridOrigin.x + cx * CellSize + half,
                config.gridOrigin.y,
                config.gridOrigin.z + cz * CellSize + half);
        }

        public float GetValue(GridLayerType layer, Vector3 worldPos)
        {
            Vector2Int coord = WorldToGrid(worldPos);
            return GetValue(layer, coord.x, coord.y);
        }

        public float GetValue(GridLayerType layer, int x, int z)
        {
            EnsureInitialized();
            int cx = Mathf.Clamp(x, 0, _allocatedGridSize - 1);
            int cz = Mathf.Clamp(z, 0, _allocatedGridSize - 1);
            return GetLayerArray(layer)[cz * _allocatedGridSize + cx];
        }

        public void SetValue(GridLayerType layer, Vector3 worldPos, float value)
        {
            Vector2Int coord = WorldToGrid(worldPos);
            SetValue(layer, coord.x, coord.y, value);
        }

        public void SetValue(GridLayerType layer, int x, int z, float value)
        {
            EnsureInitialized();
            if (!IsInBounds(x, z))
            {
                return;
            }

            GetLayerRange(layer, out float minVal, out float maxVal);
            GetLayerArray(layer)[z * _allocatedGridSize + x] = Mathf.Clamp(value, minVal, maxVal);
        }

        public void AddValue(GridLayerType layer, int x, int z, float delta)
        {
            EnsureInitialized();
            if (!IsInBounds(x, z))
            {
                return;
            }

            GetLayerRange(layer, out float minVal, out float maxVal);
            float[] data = GetLayerArray(layer);
            int index = z * _allocatedGridSize + x;
            data[index] = Mathf.Clamp(data[index] + delta, minVal, maxVal);
        }

        /// <summary>
        /// 在指定世界坐标施加圆形半径影响扩散（如水井灭火半径、火盆取暖半径、冶铁炉火星外溢、农田耕作消耗）。
        /// </summary>
        public void ApplyRadialInfluence(
            GridLayerType layer,
            Vector3 worldCenter,
            float worldRadius,
            float deltaCenterValue,
            RadialFalloffMode falloffMode = RadialFalloffMode.Linear)
        {
            EnsureInitialized();

            float[] targetLayer = GetLayerArray(layer);
            GetLayerRange(layer, out float minVal, out float maxVal);
            Vector2Int center = WorldToGrid(worldCenter);

            if (worldRadius <= 0f)
            {
                int centerIdx = center.y * _allocatedGridSize + center.x;
                targetLayer[centerIdx] = Mathf.Clamp(targetLayer[centerIdx] + deltaCenterValue, minVal, maxVal);
                BroadcastUpdated(layer, heatmapRefreshed: false);
                return;
            }

            float cellSize = CellSize;
            int cellRadius = Mathf.CeilToInt(worldRadius / cellSize);
            int minX = Mathf.Max(0, center.x - cellRadius);
            int maxX = Mathf.Min(_allocatedGridSize - 1, center.x + cellRadius);
            int minZ = Mathf.Max(0, center.y - cellRadius);
            int maxZ = Mathf.Min(_allocatedGridSize - 1, center.y + cellRadius);

            float radiusSq = worldRadius * worldRadius;

            for (int gz = minZ; gz <= maxZ; gz++)
            {
                float dzWorld = (gz - center.y) * cellSize;
                float dzSq = dzWorld * dzWorld;
                int rowOffset = gz * _allocatedGridSize;

                for (int gx = minX; gx <= maxX; gx++)
                {
                    float dxWorld = (gx - center.x) * cellSize;
                    float distSq = dxWorld * dxWorld + dzSq;
                    if (distSq > radiusSq)
                    {
                        continue;
                    }

                    float falloff;
                    if (falloffMode == RadialFalloffMode.Constant)
                    {
                        falloff = 1f;
                    }
                    else
                    {
                        float t = Mathf.Sqrt(distSq) / worldRadius;
                        falloff = falloffMode == RadialFalloffMode.SmoothStep
                            ? 1f - (t * t * (3f - 2f * t))
                            : 1f - t;
                    }

                    int index = rowOffset + gx;
                    targetLayer[index] = Mathf.Clamp(targetLayer[index] + deltaCenterValue * falloff, minVal, maxVal);
                }
            }

            bool refreshed = false;
            if (layer == activePreviewLayer && config.pushToGlobalShaderProperties)
            {
                UpdateAndGetHeatmapTexture(layer);
                refreshed = true;
            }

            BroadcastUpdated(layer, refreshed);
        }

        /// <summary>
        /// 将指定数据层渲染写入动态 Texture2D 热力图，供地形 Shader 叠加或编辑器面板实时预览。
        /// </summary>
        public Texture2D UpdateAndGetHeatmapTexture(GridLayerType layer)
        {
            EnsureInitialized();
            activePreviewLayer = layer;

            float[] data = GetLayerArray(layer);
            GetLayerRange(layer, out float minVal, out float maxVal);
            float invRange = 1f / Mathf.Max(0.0001f, maxVal - minVal);
            int totalCells = _allocatedGridSize * _allocatedGridSize;

            for (int i = 0; i < totalCells; i++)
            {
                float normalized = Mathf.Clamp01((data[i] - minVal) * invRange);
                _pixelBuffer[i] = EvaluateLayerColor32(layer, normalized);
            }

            _heatmapTexture.SetPixels32(_pixelBuffer);
            _heatmapTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            if (config.pushToGlobalShaderProperties)
            {
                PushHeatmapToGlobalShader();
            }

            return _heatmapTexture;
        }

        /// <summary>
        /// 将当前热力图与世界空间边界绑定到指定材质（便于地形 Shader 直接采样叠加）。
        /// _FrontierGridBounds = (originX, originZ, worldExtent, 1 / worldExtent)
        /// </summary>
        public void BindHeatmapToMaterial(
            Material targetMaterial,
            GridLayerType layer,
            string textureProperty = "_FrontierHeatmapTex",
            string boundsProperty = "_FrontierGridBounds")
        {
            if (targetMaterial == null)
            {
                return;
            }

            Texture2D tex = UpdateAndGetHeatmapTexture(layer);
            targetMaterial.SetTexture(textureProperty, tex);
            targetMaterial.SetVector(boundsProperty, GetShaderGridBoundsVector());
        }

        /// <summary>
        /// 计算指定空间层的全局统计数据（最小/最大/均值及超警戒阈值格数）。
        /// </summary>
        public SpatialLayerStats ComputeLayerStats(GridLayerType layer)
        {
            EnsureInitialized();

            float[] data = GetLayerArray(layer);
            int totalCells = data.Length;
            float min = float.MaxValue;
            float max = float.MinValue;
            double sum = 0d;

            float alertThreshold = layer switch
            {
                GridLayerType.WaterVein => 70f,
                GridLayerType.FireHazard => FireAutoIgniteThreshold,
                GridLayerType.SoilFertility => 70f,
                GridLayerType.WarmthCoverage => 0f,
                _ => 50f
            };

            int alertCount = 0;
            for (int i = 0; i < totalCells; i++)
            {
                float v = data[i];
                if (v < min) min = v;
                if (v > max) max = v;
                sum += v;
                if (v >= alertThreshold)
                {
                    alertCount++;
                }
            }

            return new SpatialLayerStats(
                layer,
                min,
                max,
                totalCells > 0 ? (float)(sum / totalCells) : 0f,
                alertThreshold,
                alertCount,
                totalCells);
        }

        /// <summary>
        /// 获取指定层对应的数值上下界（严格匹配 GDD 定义）。
        /// </summary>
        public static void GetLayerRange(GridLayerType layer, out float minVal, out float maxVal)
        {
            switch (layer)
            {
                case GridLayerType.WarmthCoverage:
                    minVal = -30f;
                    maxVal = 30f;
                    break;
                case GridLayerType.WaterVein:
                case GridLayerType.FireHazard:
                case GridLayerType.SoilFertility:
                default:
                    minVal = 0f;
                    maxVal = 100f;
                    break;
            }
        }

        public Vector4 GetShaderGridBoundsVector()
        {
            float extent = WorldExtent;
            return new Vector4(config.gridOrigin.x, config.gridOrigin.z, extent, 1f / Mathf.Max(0.0001f, extent));
        }

        private void PushHeatmapToGlobalShader()
        {
            if (_heatmapTexture == null)
            {
                return;
            }

            Shader.SetGlobalTexture(GlobalHeatmapTexId, _heatmapTexture);
            Shader.SetGlobalVector(GlobalGridBoundsId, GetShaderGridBoundsVector());
        }

        private void HandleApplySpatialInfluence(ApplySpatialInfluenceEvent evt)
        {
            ApplyRadialInfluence(evt.Layer, evt.WorldCenter, evt.WorldRadius, evt.DeltaCenterValue, evt.FalloffMode);
        }

        /// <summary>
        /// 通过 EventBus 监听每时辰气候变化，实现无单例耦合的生态环境动态演化。
        /// </summary>
        private void HandleHourTick(OnHourTick tick)
        {
            if (!config.enableHourlyClimateResponse)
            {
                return;
            }

            EnsureInitialized();
            int totalCells = _allocatedGridSize * _allocatedGridSize;

            // 1. 火险随高温干燥上升、随严寒或潮湿缓慢回落
            float fireDelta = tick.Season == SeasonType.Summer
                ? (tick.AmbientTemperatureCelsius > 25f ? 0.6f : 0.25f) * (0.7f + tick.WindStrength * 0.6f)
                : (tick.AmbientTemperatureCelsius < 0f ? -0.35f : -0.1f);

            // 2. 寒冬取暖场随环境温度向环境基准靠拢（极寒夜加速散失余热）
            float ambientWarmthTarget = Mathf.Clamp(tick.AmbientTemperatureCelsius, -30f, 30f);
            float warmthBlendRate = tick.IsSevereCold ? 0.12f : 0.06f;

            // 3. 土壤肥力缓慢自然休耕恢复（冬季冻土停滞）
            float fertilityRecovery = tick.Season == SeasonType.Winter ? 0f : 0.08f;

            for (int i = 0; i < totalCells; i++)
            {
                // 地下水脉越充沛的地块火险自然增长越缓
                float moistureDamping = 1f - (_waterVeinLayer[i] / 100f) * 0.35f;
                float effectiveFireDelta = fireDelta > 0f ? fireDelta * moistureDamping : fireDelta;
                _fireHazardLayer[i] = Mathf.Clamp(_fireHazardLayer[i] + effectiveFireDelta, 0f, 100f);

                _warmthLayer[i] = Mathf.Clamp(Mathf.Lerp(_warmthLayer[i], ambientWarmthTarget, warmthBlendRate), -30f, 30f);

                if (fertilityRecovery > 0f && _soilFertilityLayer[i] < 85f)
                {
                    _soilFertilityLayer[i] = Mathf.Min(85f, _soilFertilityLayer[i] + fertilityRecovery);
                }
            }

            if (config.pushToGlobalShaderProperties)
            {
                UpdateAndGetHeatmapTexture(activePreviewLayer);
            }

            BroadcastUpdated(activePreviewLayer, config.pushToGlobalShaderProperties);
        }

        private float[] GetLayerArray(GridLayerType layer)
        {
            return layer switch
            {
                GridLayerType.WaterVein => _waterVeinLayer,
                GridLayerType.FireHazard => _fireHazardLayer,
                GridLayerType.SoilFertility => _soilFertilityLayer,
                GridLayerType.WarmthCoverage => _warmthLayer,
                _ => _waterVeinLayer
            };
        }

        private static Color32 EvaluateLayerColor32(GridLayerType layer, float t)
        {
            Color color = layer switch
            {
                GridLayerType.WaterVein => Color.Lerp(
                    new Color(0.55f, 0.25f, 0.14f, 0.38f),
                    new Color(0.08f, 0.68f, 0.98f, 0.72f),
                    t),
                GridLayerType.FireHazard => t < 0.7f
                    ? Color.Lerp(new Color(0.18f, 0.65f, 0.32f, 0.30f), new Color(0.95f, 0.68f, 0.10f, 0.58f), t / 0.7f)
                    : Color.Lerp(new Color(0.95f, 0.68f, 0.10f, 0.58f), new Color(1.00f, 0.12f, 0.04f, 0.85f), (t - 0.7f) / 0.3f),
                GridLayerType.SoilFertility => Color.Lerp(
                    new Color(0.56f, 0.45f, 0.24f, 0.35f),
                    new Color(0.22f, 0.82f, 0.25f, 0.70f),
                    t),
                GridLayerType.WarmthCoverage => t < 0.5f
                    ? Color.Lerp(new Color(0.08f, 0.32f, 0.92f, 0.75f), new Color(0.68f, 0.85f, 0.95f, 0.35f), t * 2f)
                    : Color.Lerp(new Color(0.68f, 0.85f, 0.95f, 0.35f), new Color(1.00f, 0.46f, 0.08f, 0.78f), (t - 0.5f) * 2f),
                _ => Color.clear
            };

            return (Color32)color;
        }

        private void BroadcastUpdated(GridLayerType layer, bool heatmapRefreshed)
        {
            EventBus.Publish(new OnSpatialGridUpdated(layer, heatmapRefreshed));
        }

        private void ReleaseHeatmapTexture()
        {
            if (_heatmapTexture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_heatmapTexture);
            }
            else
            {
                DestroyImmediate(_heatmapTexture);
            }

            _heatmapTexture = null;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawBoundsGizmo)
            {
                return;
            }

            float extent = WorldExtent;
            Vector3 center = config.gridOrigin + new Vector3(extent * 0.5f, 0f, extent * 0.5f);
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.6f);
            Gizmos.DrawWireCube(center, new Vector3(extent, 0.5f, extent));
        }
    }
}
