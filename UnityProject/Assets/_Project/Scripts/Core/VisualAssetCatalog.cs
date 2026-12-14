using UnityEngine;

namespace FrontierBastion.Core
{
    /// <summary>
    /// 3D 美术资产热插拔目录（专为无缝接入 混元3D / Tripo / FBX 精模设计）。
    /// 槽位留空时自动回退至程序化占位模型；放入混元3D Prefab 后全场景自动一键换装，零代码修改。
    /// </summary>
    [CreateAssetMenu(fileName = "VisualAssetCatalog", menuName = "FrontierBastion/Visual Asset Catalog")]
    public class VisualAssetCatalog : ScriptableObject
    {
        [Header("传奇将领与战马模型槽位")]
        public GameObject mountedHeroPrefab;

        [Header("兵种方阵与民夫单兵模型槽位")]
        public GameObject frontierModaoSoldierPrefab;
        public GameObject frontierCrossbowSoldierPrefab;
        public GameObject northernCavalrySoldierPrefab;
        public GameObject peasantWorkerPrefab;

        [Header("核心关隘与民生建筑模型槽位")]
        public GameObject songGatehousePrefab;
        public GameObject warmthBrazierPrefab;
        public GameObject deepStoneWellPrefab;
        public GameObject fireWatchtowerPrefab;
        public GameObject farmlandPrefab;
        public GameObject infirmaryPrefab;

        [Header("关隘环境装饰与山谷地标模型槽位")]
        public GameObject snowPineTreePrefab;
        public GameObject autumnGoldenTreePrefab;
        public GameObject autumnCrimsonTreePrefab;
        public GameObject stoneArchBridgePrefab;
        public GameObject waterwheelMillPrefab;
        public GameObject courtyardHousePrefab;

        public GameObject GetBuildingPrefab(CivilBuildingType type)
        {
            return type switch
            {
                CivilBuildingType.WarmthBrazier => warmthBrazierPrefab,
                CivilBuildingType.DeepStoneWell or CivilBuildingType.WaterWell => deepStoneWellPrefab,
                CivilBuildingType.FireWatchtower => fireWatchtowerPrefab,
                CivilBuildingType.Farmland => farmlandPrefab,
                CivilBuildingType.Infirmary => infirmaryPrefab,
                _ => null
            };
        }

        public GameObject GetSoldierPrefab(SquadFaction faction, FormationStance stance)
        {
            if (faction != SquadFaction.PlayerFrontierArmy)
            {
                return northernCavalrySoldierPrefab;
            }

            return stance == FormationStance.Volley
                ? frontierCrossbowSoldierPrefab
                : frontierModaoSoldierPrefab;
        }
    }
}
