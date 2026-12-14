using System;
using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 单个民生防灾建筑的运行时实例状态。
    /// </summary>
    [Serializable]
    public class CivilBuildingInstance
    {
        public int InstanceId;
        public CivilBuildingType BuildingType;
        public Vector3 WorldPosition;
        public bool IsFrozenOrInactive;

        public CivilBuildingInstance(int instanceId, CivilBuildingType buildingType, Vector3 worldPosition)
        {
            InstanceId = instanceId;
            BuildingType = buildingType;
            WorldPosition = worldPosition;
            IsFrozenOrInactive = false;
        }
    }

    /// <summary>
    /// 民生与防灾四支柱核心模拟器（水井/深凿石井、防火望楼、木炭窑/火盆、黑土农田、大伙房、医馆）。
    /// 严禁静态单例；所有空间影响通过 EventBus(ApplySpatialInfluenceEvent) 写入，所有物资增减通过 EventBus(ResourceDeltaCommand) 派发。
    /// </summary>
    public class CivilBuildingSimulator : MonoBehaviour
    {
        [Header("可选只读依赖（通过 Inspector 或代码注入）")]
        [SerializeField] private MonoBehaviour stateReaderComponent;
        [SerializeField] private MonoBehaviour spatialGridComponent;

        private IGameStateReader _stateReader;
        private ISpatialGrid _spatialGrid;
        private readonly List<CivilBuildingInstance> _buildings = new List<CivilBuildingInstance>();
        private int _nextInstanceId = 1;

        public IReadOnlyList<CivilBuildingInstance> Buildings => _buildings;

        private void Awake()
        {
            ResolveDependencies();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            RegisterEventSubscriptions();
        }

        private void OnDisable()
        {
            UnregisterEventSubscriptions();
        }

        public void RegisterEventSubscriptions()
        {
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
        }

        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
        }

        public void InitializeWith(IGameStateReader stateReader, ISpatialGrid spatialGrid = null)
        {
            _stateReader = stateReader;
            _spatialGrid = spatialGrid;
            if (stateReader is MonoBehaviour sMb) stateReaderComponent = sMb;
            if (spatialGrid is MonoBehaviour gMb) spatialGridComponent = gMb;
        }

        public void ClearBuildings()
        {
            _buildings.Clear();
            _nextInstanceId = 1;
        }

        /// <summary>
        /// 在指定世界坐标落地一座民生/防灾建筑，并立即向 128x128 空间影响场施加其初始环境光环。
        /// </summary>
        public CivilBuildingInstance PlaceBuilding(CivilBuildingType type, Vector3 worldPosition)
        {
            ResolveDependencies();
            CivilBuildingInstance instance = new CivilBuildingInstance(_nextInstanceId++, type, worldPosition);
            _buildings.Add(instance);

            ApplyPlacementSpatialFootprint(instance);
            return instance;
        }

        private void ResolveDependencies()
        {
            if (_stateReader == null && stateReaderComponent is IGameStateReader reader)
            {
                _stateReader = reader;
            }

            if (_spatialGrid == null && spatialGridComponent is ISpatialGrid grid)
            {
                _spatialGrid = grid;
            }
        }

        private void ApplyPlacementSpatialFootprint(CivilBuildingInstance building)
        {
            switch (building.BuildingType)
            {
                case CivilBuildingType.WaterWell:
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.FireHazard, building.WorldPosition, 18f, -25f, RadialFalloffMode.Linear));
                    break;

                case CivilBuildingType.DeepStoneWell:
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.FireHazard, building.WorldPosition, 22f, -32f, RadialFalloffMode.Linear));
                    break;

                case CivilBuildingType.FireWatchtower:
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.FireHazard, building.WorldPosition, 28f, -45f, RadialFalloffMode.SmoothStep));
                    break;

                case CivilBuildingType.CharcoalKiln:
                    // 木炭窑自带火星外溢火险半径（GDD 3.2 节）
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.FireHazard, building.WorldPosition, 14f, 20f, RadialFalloffMode.Linear));
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.WarmthCoverage, building.WorldPosition, 12f, 12f, RadialFalloffMode.Linear));
                    break;

                case CivilBuildingType.WarmthBrazier:
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.WarmthCoverage, building.WorldPosition, 22f, 26f, RadialFalloffMode.Linear));
                    break;

                case CivilBuildingType.MessHall:
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.FireHazard, building.WorldPosition, 10f, 10f, RadialFalloffMode.Linear));
                    EventBus.Publish(new ApplySpatialInfluenceEvent(
                        GridLayerType.WarmthCoverage, building.WorldPosition, 14f, 10f, RadialFalloffMode.Linear));
                    break;
            }
        }

        private void HandleHourTick(OnHourTick tick)
        {
            ResolveDependencies();
            if (_buildings.Count == 0)
            {
                return;
            }

            bool isDaytime = tick.DayPhase == DayPhaseType.Daytime;
            bool isWorkHours = tick.DayPhase == DayPhaseType.Dawn || tick.DayPhase == DayPhaseType.Daytime;

            for (int i = 0; i < _buildings.Count; i++)
            {
                CivilBuildingInstance b = _buildings[i];
                switch (b.BuildingType)
                {
                    case CivilBuildingType.WaterWell:
                        // 普通土井在跌破 -15°C 严寒时结冰停水（需升级深凿石井）
                        b.IsFrozenOrInactive = tick.IsRiverFrozen;
                        if (!b.IsFrozenOrInactive)
                        {
                            EventBus.Publish(new ApplySpatialInfluenceEvent(
                                GridLayerType.FireHazard, b.WorldPosition, 18f, -2f, RadialFalloffMode.Linear));
                        }
                        break;

                    case CivilBuildingType.DeepStoneWell:
                        b.IsFrozenOrInactive = false;
                        EventBus.Publish(new ApplySpatialInfluenceEvent(
                            GridLayerType.FireHazard, b.WorldPosition, 22f, -3f, RadialFalloffMode.Linear));
                        break;

                    case CivilBuildingType.FireWatchtower:
                        b.IsFrozenOrInactive = false;
                        EventBus.Publish(new ApplySpatialInfluenceEvent(
                            GridLayerType.FireHazard, b.WorldPosition, 28f, -5f, RadialFalloffMode.Linear));
                        break;

                    case CivilBuildingType.WarmthBrazier:
                        ProcessWarmthBrazier(b, tick);
                        break;

                    case CivilBuildingType.CharcoalKiln:
                        if (isWorkHours)
                        {
                            ProcessCharcoalKiln(b, tick, isDaytime);
                        }
                        break;

                    case CivilBuildingType.Farmland:
                        ProcessFarmland(b, tick, isWorkHours);
                        break;

                    case CivilBuildingType.MessHall:
                        if (tick.DayPhase == DayPhaseType.Dawn || tick.DayPhase == DayPhaseType.Dusk)
                        {
                            ProcessMessHall(b);
                        }
                        break;

                    case CivilBuildingType.Infirmary:
                        ProcessInfirmary(b);
                        break;
                }
            }
        }

        private void ProcessWarmthBrazier(CivilBuildingInstance b, OnHourTick tick)
        {
            // 环境温度低于 5°C 时启动烧炭供暖
            if (tick.AmbientTemperatureCelsius >= 5f)
            {
                b.IsFrozenOrInactive = false;
                return;
            }

            int charcoal = _stateReader != null ? _stateReader.GetResource(ResourceType.Charcoal) : 1;
            if (charcoal >= 1)
            {
                b.IsFrozenOrInactive = false;
                EventBus.Publish(new ResourceDeltaCommand(ResourceType.Charcoal, -1, "BrazierHeating"));
                float heatBoost = tick.IsSevereCold ? 18f : 12f;
                EventBus.Publish(new ApplySpatialInfluenceEvent(
                    GridLayerType.WarmthCoverage, b.WorldPosition, 22f, heatBoost, RadialFalloffMode.Linear));
            }
            else
            {
                // 断炭熄火
                b.IsFrozenOrInactive = true;
            }
        }

        private void ProcessCharcoalKiln(CivilBuildingInstance b, OnHourTick tick, bool isDaytime)
        {
            int wood = _stateReader != null ? _stateReader.GetResource(ResourceType.Wood) : 2;
            if (wood < 2)
            {
                b.IsFrozenOrInactive = true;
                return;
            }

            b.IsFrozenOrInactive = false;
            int yield = isDaytime || tick.Season == SeasonType.Summer ? 4 : 3;
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wood, -2, "CharcoalKilnInput"));
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Charcoal, yield, "CharcoalKilnOutput"));
            EventBus.Publish(new ApplySpatialInfluenceEvent(
                GridLayerType.FireHazard, b.WorldPosition, 14f, 1.5f, RadialFalloffMode.Linear));
        }

        private void ProcessFarmland(CivilBuildingInstance b, OnHourTick tick, bool isWorkHours)
        {
            // GDD 3.1：冬季农田冰封停产
            if (tick.Season == SeasonType.Winter)
            {
                b.IsFrozenOrInactive = true;
                return;
            }

            b.IsFrozenOrInactive = false;
            if (!isWorkHours)
            {
                return;
            }

            float fertility = _spatialGrid != null
                ? _spatialGrid.GetValue(GridLayerType.SoilFertility, b.WorldPosition)
                : 70f;

            // 秋季抢收产量更高，地力越低产量越低
            float seasonMultiplier = tick.Season == SeasonType.Autumn ? 1.4f : (tick.Season == SeasonType.Summer ? 1.15f : 1.0f);
            int wheatOutput = Mathf.Max(1, Mathf.RoundToInt((fertility / 100f) * 5f * seasonMultiplier));

            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wheat, wheatOutput, "FarmlandHarvest"));
            EventBus.Publish(new ApplySpatialInfluenceEvent(
                GridLayerType.SoilFertility, b.WorldPosition, 10f, -1.5f, RadialFalloffMode.Linear));
        }

        private void ProcessMessHall(CivilBuildingInstance b)
        {
            int wheat = _stateReader != null ? _stateReader.GetResource(ResourceType.Wheat) : 3;
            if (wheat < 3)
            {
                b.IsFrozenOrInactive = true;
                return;
            }

            b.IsFrozenOrInactive = false;
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wheat, -3, "MessHallCooking"));
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Food, 6, "MessHallHotMeal"));
        }

        private void ProcessInfirmary(CivilBuildingInstance b)
        {
            if (_stateReader == null)
            {
                return;
            }

            int wounded = _stateReader.GetResource(ResourceType.Wounded);
            int medicine = _stateReader.GetResource(ResourceType.Medicine);
            if (wounded <= 0 || medicine <= 0)
            {
                b.IsFrozenOrInactive = wounded > 0 && medicine <= 0;
                return;
            }

            b.IsFrozenOrInactive = false;
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Medicine, -1, "InfirmaryTreatment"));
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wounded, -1, "InfirmaryRecovered"));
            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Population, 1, "VeteranReturned"));
        }
    }
}
