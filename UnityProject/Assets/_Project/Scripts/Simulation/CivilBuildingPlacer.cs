using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 交互式 3D 城建 + 水脉/肥力地表热力图勘探 + 点击雪松伐木控制器：
    /// 1. 选【打井】自动亮起 3D 地表青蓝地下水脉热力层，鼠标实时显示当前水眼出水量
    /// 2. 选【种田】自动亮起 3D 地表黑土肥力层，点击即可开垦麦田并由活民夫下地耕作收割
    /// 3. 选【伐木】（或任意时刻直接点中雪松树）立即派活民夫挥斧砍倒树木获取木材
    /// </summary>
    public class CivilBuildingPlacer : MonoBehaviour
    {
        public CivilBuildingSimulator simulator;
        public ResourceManager resourceManager;
        public UnifiedSpatialGrid spatialGrid;
        public PeasantWorkerSystem peasantWorkers;
        public VisualAssetCatalog assetCatalog;
        public GameObject terrainHeatmapOverlay;
        public Camera tacticalCamera;
        public Transform buildingsParent;
        public LayerMask groundLayerMask = ~0;

        public bool IsBuildModeActive { get; private set; }
        public bool IsChopModeActive { get; private set; }
        public bool IsInteractiveModeActive => IsBuildModeActive || IsChopModeActive;
        public CivilBuildingType SelectedBuildingType { get; private set; } = CivilBuildingType.WarmthBrazier;

        private GameObject _ghostPreview;
        private string _cursorReadoutText;
        private Font _tooltipFont;
        private GUIStyle _tooltipStyle;
        private Texture2D _tooltipBg;

        private void OnDestroy()
        {
            if (_tooltipFont != null) Destroy(_tooltipFont);
            if (_tooltipBg != null) Destroy(_tooltipBg);
        }

        private void Update()
        {
            if (tacticalCamera == null) tacticalCamera = Camera.main;
            if (tacticalCamera == null) return;

            bool overHud = Input.mousePosition.y < 84f || Input.mousePosition.y > Screen.height - 56f;

            // 任何非建造模式下左键直接点中雪松树也可直接派民夫伐木（增强自由操作感！）
            if (!IsBuildModeActive && !overHud && Input.GetMouseButtonDown(0))
            {
                if (TryClickTreeToChop())
                {
                    return;
                }
            }

            if (!IsBuildModeActive && !IsChopModeActive)
            {
                _cursorReadoutText = null;
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                CancelAllModes();
                return;
            }

            if (overHud)
            {
                _cursorReadoutText = null;
                return;
            }

            if (IsChopModeActive)
            {
                _cursorReadoutText = "左键点击任意雪松树：派民夫挥斧砍树 (+18木材)";
                if (Input.GetMouseButtonDown(0))
                {
                    TryClickTreeToChop();
                }
                return;
            }

            Ray ray = tacticalCamera.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 600f, groundLayerMask))
            {
                EnsureGhostPreview();
                _ghostPreview.SetActive(true);
                _ghostPreview.transform.position = hit.point + Vector3.up * 0.45f;
                UpdateSpatialCursorReadout(hit.point);

                if (Input.GetMouseButtonDown(0))
                {
                    TryConstructAt(SelectedBuildingType, hit.point);
                }
            }
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_cursorReadoutText)) return;

            if (_tooltipStyle == null)
            {
                _tooltipFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 12);
                _tooltipBg = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _tooltipBg.SetPixel(0, 0, new Color(0.05f, 0.08f, 0.12f, 0.90f));
                _tooltipBg.Apply();
                _tooltipStyle = new GUIStyle(GUI.skin.box)
                {
                    font = _tooltipFont,
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    padding = new RectOffset(8, 8, 4, 4)
                };
                _tooltipStyle.normal.background = _tooltipBg;
                _tooltipStyle.normal.textColor = new Color(0.95f, 0.96f, 0.98f);
            }

            Vector2 size = _tooltipStyle.CalcSize(new GUIContent(_cursorReadoutText));
            float mx = Input.mousePosition.x + 16f;
            float my = Screen.height - Input.mousePosition.y - 34f;
            GUI.Box(new Rect(mx, my, size.x + 6f, size.y + 4f), _cursorReadoutText, _tooltipStyle);
        }

        public void EnterBuildMode(CivilBuildingType type)
        {
            IsChopModeActive = false;
            SelectedBuildingType = type;
            IsBuildModeActive = true;
            EnsureGhostPreview();
            _ghostPreview.SetActive(true);

            // 自动在 3D 地形表面亮起对应的空间热力层（挖井看水脉、种田看肥力、火盆看取暖、望楼看火险！）
            GridLayerType layer = GetRecommendedLayer(type);
            ShowTerrainHeatmapOverlay(layer, true);
        }

        public void EnterChopMode()
        {
            CancelBuildMode();
            IsChopModeActive = true;
        }

        public void CancelBuildMode()
        {
            IsBuildModeActive = false;
            _cursorReadoutText = null;
            if (_ghostPreview != null) _ghostPreview.SetActive(false);
            ShowTerrainHeatmapOverlay(GridLayerType.WaterVein, false);
        }

        public void CancelAllModes()
        {
            CancelBuildMode();
            IsChopModeActive = false;
        }

        public void ShowTerrainHeatmapOverlay(GridLayerType layer, bool visible)
        {
            if (spatialGrid != null && visible)
            {
                spatialGrid.UpdateAndGetHeatmapTexture(layer);
            }

            if (terrainHeatmapOverlay != null)
            {
                terrainHeatmapOverlay.SetActive(visible);
            }
        }

        public bool TryConstructAt(CivilBuildingType type, Vector3 worldPos)
        {
            GetBuildCost(type, out int woodCost, out int stoneCost);
            if (resourceManager != null)
            {
                if (resourceManager.GetResource(ResourceType.Wood) < woodCost ||
                    resourceManager.GetResource(ResourceType.Stone) < stoneCost)
                {
                    EventBus.Publish(new OnWorldFloatingTextEvent(
                        worldPos + Vector3.up * 3.5f,
                        $"建材不足（需 {woodCost}木 {stoneCost}石）",
                        new Color(1f, 0.35f, 0.30f)));
                    return false;
                }

                if (woodCost > 0) EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wood, -woodCost, $"Build:{type}"));
                if (stoneCost > 0) EventBus.Publish(new ResourceDeltaCommand(ResourceType.Stone, -stoneCost, $"Build:{type}"));
            }

            simulator?.PlaceBuilding(type, worldPos);
            SpawnBuildingVisual(type, worldPos, buildingsParent != null ? buildingsParent : transform, assetCatalog);

            string qualityNote = string.Empty;
            if (spatialGrid != null)
            {
                if (type == CivilBuildingType.DeepStoneWell || type == CivilBuildingType.WaterWell)
                {
                    float wv = spatialGrid.GetValue(GridLayerType.WaterVein, worldPos);
                    qualityNote = $" · 水脉{wv:F0}%";
                }
                else if (type == CivilBuildingType.Farmland)
                {
                    float sf = spatialGrid.GetValue(GridLayerType.SoilFertility, worldPos);
                    qualityNote = $" · 肥力{sf:F0}%";
                }
            }

            EventBus.Publish(new OnWorldFloatingTextEvent(
                worldPos + Vector3.up * 4.8f,
                $"{GetBuildingChineseName(type)}落成{qualityNote}",
                new Color(0.45f, 0.96f, 0.62f)));
            return true;
        }

        private bool TryClickTreeToChop()
        {
            Ray ray = tacticalCamera.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 600f))
            {
                InteractableTree tree = hit.collider.GetComponentInParent<InteractableTree>();
                if (tree != null && tree.IsAvailableForChopping && peasantWorkers != null)
                {
                    peasantWorkers.QueueTreeForChopping(tree);
                    return true;
                }
            }
            return false;
        }

        private void UpdateSpatialCursorReadout(Vector3 worldPos)
        {
            if (spatialGrid == null)
            {
                _cursorReadoutText = $"左键放置 {GetBuildingChineseName(SelectedBuildingType)}";
                return;
            }

            GridLayerType layer = GetRecommendedLayer(SelectedBuildingType);
            float val = spatialGrid.GetValue(layer, worldPos);
            _cursorReadoutText = layer switch
            {
                GridLayerType.WaterVein => $"地下水脉丰度：{val:F0}%（{(val >= 65f ? "极佳水眼!" : val >= 35f ? "水量适中" : "偏旱")}）",
                GridLayerType.SoilFertility => $"黑土肥力：{val:F0}%（{(val >= 65f ? "上等沃土!" : "可耕地")}）",
                GridLayerType.WarmthCoverage => $"当前局部取暖：{val:+0.0;-0.0;0.0}°C（点击立起火盆 +26°C）",
                GridLayerType.FireHazard => $"当前区域火险：{val:F0}/100（点击建望楼压制火险）",
                _ => GetBuildingChineseName(SelectedBuildingType)
            };
        }

        public static GridLayerType GetRecommendedLayer(CivilBuildingType type)
        {
            return type switch
            {
                CivilBuildingType.WaterWell or CivilBuildingType.DeepStoneWell => GridLayerType.WaterVein,
                CivilBuildingType.Farmland => GridLayerType.SoilFertility,
                CivilBuildingType.WarmthBrazier => GridLayerType.WarmthCoverage,
                _ => GridLayerType.FireHazard
            };
        }

        public static string GetBuildingChineseName(CivilBuildingType type)
        {
            return type switch
            {
                CivilBuildingType.WarmthBrazier => "取暖火盆",
                CivilBuildingType.DeepStoneWell => "深凿石井",
                CivilBuildingType.WaterWell => "土井",
                CivilBuildingType.FireWatchtower => "潜火望楼",
                CivilBuildingType.Farmland => "黑土麦田",
                CivilBuildingType.Infirmary => "医馆",
                _ => type.ToString()
            };
        }

        public static void GetBuildCost(CivilBuildingType type, out int wood, out int stone)
        {
            switch (type)
            {
                case CivilBuildingType.DeepStoneWell: wood = 10; stone = 20; break;
                case CivilBuildingType.FireWatchtower: wood = 20; stone = 15; break;
                case CivilBuildingType.WarmthBrazier: wood = 10; stone = 5; break;
                case CivilBuildingType.Farmland: wood = 12; stone = 0; break;
                case CivilBuildingType.Infirmary: wood = 25; stone = 15; break;
                default: wood = 10; stone = 5; break;
            }
        }

        public static GameObject SpawnBuildingVisual(CivilBuildingType type, Vector3 worldPos, Transform parent, VisualAssetCatalog catalog = null)
        {
            GameObject customPrefab = catalog != null ? catalog.GetBuildingPrefab(type) : null;
            if (customPrefab != null)
            {
                GameObject instance = Object.Instantiate(customPrefab, parent);
                instance.name = $"Building_{type}";
                instance.transform.position = worldPos;
                if (type == CivilBuildingType.WarmthBrazier)
                {
                    AddWarmLight(instance.transform, new Vector3(0f, 3.2f, 0f), new Color(1f, 0.56f, 0.18f), 28f, 4.0f);
                }
                return instance;
            }

            GameObject root = new GameObject($"Building_{type}");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            switch (type)
            {
                case CivilBuildingType.WarmthBrazier:
                    // 宋式石台黑铁火鼎 + 炽红炭床 + 体积跳动火焰 + 摇曳暖光（彻底告别大黄球！）
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(2.8f, 0.22f, 2.8f), new Color(0.38f, 0.40f, 0.44f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.85f, 0f), new Vector3(1.85f, 0.42f, 1.85f), new Color(0.16f, 0.17f, 0.19f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.24f, 0f), new Vector3(2.15f, 0.10f, 2.15f), new Color(0.22f, 0.20f, 0.18f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.28f, 0f), new Vector3(1.55f, 0.08f, 1.55f), new Color(3.6f, 1.15f, 0.18f), true);
                    SpawnRuntimeVolumetricFlame(root.transform, new Vector3(0f, 1.30f, 0f), 0.78f);
                    AddWarmLight(root.transform, new Vector3(0f, 2.8f, 0f), new Color(1f, 0.56f, 0.18f), 26f, 2.8f);
                    break;

                case CivilBuildingType.DeepStoneWell:
                case CivilBuildingType.WaterWell:
                    // 宋式青石深井 + 辘轳木架 + 青瓦井亭
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0f), new Vector3(4.2f, 0.12f, 4.2f), new Color(0.48f, 0.50f, 0.54f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.65f, 0f), new Vector3(2.8f, 0.55f, 2.8f), new Color(0.42f, 0.46f, 0.50f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.02f, 0f), new Vector3(2.05f, 0.12f, 2.05f), new Color(0.08f, 0.36f, 0.54f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(-1.35f, 1.85f, 0f), new Vector3(0.22f, 1.55f, 0.22f), new Color(0.32f, 0.20f, 0.12f), false);
                    CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(1.35f, 1.85f, 0f), new Vector3(0.22f, 1.55f, 0.22f), new Color(0.32f, 0.20f, 0.12f), false);
                    GameObject axle = CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.15f, 0f), new Vector3(0.16f, 1.4f, 0.16f), new Color(0.42f, 0.28f, 0.16f), false);
                    axle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 3.45f, 0f), new Vector3(3.8f, 0.32f, 3.4f), new Color(0.26f, 0.30f, 0.34f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 3.78f, 0f), new Vector3(3.2f, 0.38f, 2.2f), new Color(0.34f, 0.22f, 0.18f), false);
                    break;

                case CivilBuildingType.FireWatchtower:
                    // 宋式木构重檐潜火望楼（石基 + 四柱木构 + 瞭望回廊 + 飞檐瓦顶 + 警灯）
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.9f, 0f), new Vector3(4.2f, 1.8f, 4.2f), new Color(0.46f, 0.48f, 0.52f), false);
                    float[] px = { -1.55f, 1.55f, -1.55f, 1.55f };
                    float[] pz = { -1.55f, -1.55f, 1.55f, 1.55f };
                    for (int c = 0; c < 4; c++)
                    {
                        CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(px[c], 4.4f, pz[c]), new Vector3(0.28f, 3.2f, 0.28f), new Color(0.30f, 0.18f, 0.11f), false);
                    }
                    // 中段横梁 + 瞭望台地板 + 四面木护栏
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 3.8f, 0f), new Vector3(3.4f, 0.22f, 3.4f), new Color(0.36f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 6.0f, 0f), new Vector3(4.8f, 0.34f, 4.8f), new Color(0.34f, 0.22f, 0.13f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 6.75f, -2.25f), new Vector3(4.6f, 0.85f, 0.16f), new Color(0.38f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 6.75f, 2.25f), new Vector3(4.6f, 0.85f, 0.16f), new Color(0.38f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(-2.25f, 6.75f, 0f), new Vector3(0.16f, 0.85f, 4.6f), new Color(0.38f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(2.25f, 6.75f, 0f), new Vector3(0.16f, 0.85f, 4.6f), new Color(0.38f, 0.24f, 0.14f), false);
                    // 顶层亭柱 + 重檐歇山瓦顶 + 暖光望灯
                    for (int c = 0; c < 4; c++)
                    {
                        CreatePart(root.transform, PrimitiveType.Cylinder, new Vector3(px[c] * 1.15f, 7.6f, pz[c] * 1.15f), new Vector3(0.20f, 1.4f, 0.20f), new Color(0.32f, 0.18f, 0.12f), false);
                    }
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 9.05f, 0f), new Vector3(5.8f, 0.38f, 5.8f), new Color(0.28f, 0.30f, 0.34f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 9.55f, 0f), new Vector3(4.2f, 0.55f, 4.2f), new Color(0.46f, 0.20f, 0.16f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 10.0f, 0f), new Vector3(2.4f, 0.45f, 1.4f), new Color(0.26f, 0.28f, 0.32f), false);
                    CreatePart(root.transform, PrimitiveType.Sphere, new Vector3(0f, 7.8f, -2.1f), new Vector3(0.42f, 0.55f, 0.42f), new Color(3.4f, 1.25f, 0.28f), true);
                    AddWarmLight(root.transform, new Vector3(0f, 7.8f, -2.4f), new Color(1f, 0.62f, 0.24f), 16f, 1.4f);
                    break;

                case CivilBuildingType.Farmland:
                    // 边关黑土垄田 + 木栅栏围栏 + 覆雪冬麦垄
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.14f, 0f), new Vector3(11.2f, 0.28f, 9.2f), new Color(0.22f, 0.17f, 0.12f), false);
                    for (int row = -2; row <= 2; row++)
                    {
                        CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.36f, row * 1.55f), new Vector3(9.6f, 0.32f, 0.92f), new Color(0.56f, 0.48f, 0.22f), false);
                    }
                    // 木围栏立柱与横栏
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.72f, -4.5f), new Vector3(11.2f, 0.14f, 0.14f), new Color(0.36f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.72f, 4.5f), new Vector3(11.2f, 0.14f, 0.14f), new Color(0.36f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(-5.5f, 0.72f, 0f), new Vector3(0.14f, 0.14f, 9.2f), new Color(0.36f, 0.24f, 0.14f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(5.5f, 0.72f, 0f), new Vector3(0.14f, 0.14f, 9.2f), new Color(0.36f, 0.24f, 0.14f), false);
                    break;

                case CivilBuildingType.Infirmary:
                    // 宋式青瓦白墙边关医馆（青石台基 + 朱木框架白墙 + 黛瓦飞檐 + 暖光药灯）
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.32f, 0f), new Vector3(7.6f, 0.64f, 6.4f), new Color(0.42f, 0.44f, 0.48f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 2.25f, 0f), new Vector3(6.6f, 3.3f, 5.4f), new Color(0.76f, 0.74f, 0.70f), false);
                    for (int colX = -3; colX <= 3; colX += 3)
                    {
                        CreatePart(root.transform, PrimitiveType.Cube, new Vector3(colX * 1.05f, 2.25f, -2.72f), new Vector3(0.24f, 3.35f, 0.24f), new Color(0.32f, 0.18f, 0.12f), false);
                        CreatePart(root.transform, PrimitiveType.Cube, new Vector3(colX * 1.05f, 2.25f, 2.72f), new Vector3(0.24f, 3.35f, 0.24f), new Color(0.32f, 0.18f, 0.12f), false);
                    }
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 4.12f, 0f), new Vector3(8.2f, 0.48f, 7.0f), new Color(0.18f, 0.34f, 0.32f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 4.65f, 0f), new Vector3(6.4f, 0.65f, 4.8f), new Color(0.20f, 0.38f, 0.35f), false);
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 5.15f, 0f), new Vector3(5.6f, 0.45f, 1.4f), new Color(0.24f, 0.28f, 0.30f), false);
                    CreatePart(root.transform, PrimitiveType.Sphere, new Vector3(-1.4f, 2.8f, -2.95f), new Vector3(0.36f, 0.46f, 0.36f), new Color(3.2f, 1.35f, 0.35f), true);
                    CreatePart(root.transform, PrimitiveType.Sphere, new Vector3(1.4f, 2.8f, -2.95f), new Vector3(0.36f, 0.46f, 0.36f), new Color(3.2f, 1.35f, 0.35f), true);
                    AddWarmLight(root.transform, new Vector3(0f, 2.8f, -3.4f), new Color(1f, 0.68f, 0.32f), 14f, 1.25f);
                    break;

                default:
                    CreatePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.8f, 0f), new Vector3(4.5f, 3.6f, 4.5f), new Color(0.55f, 0.42f, 0.28f), false);
                    break;
            }

            return root;
        }

        private static void SpawnRuntimeVolumetricFlame(Transform parent, Vector3 localPos, float scale)
        {
            Shader flameShader = Shader.Find("FrontierBastion/StylizedBeaconFire");
            if (flameShader == null) return;

            GameObject flameGo = new GameObject("VolumetricFlames");
            flameGo.transform.SetParent(parent, false);
            flameGo.transform.localPosition = localPos;
            flameGo.transform.localScale = Vector3.one * scale;

            Mesh mesh = new Mesh { name = "RuntimeVolumetricFlame" };
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            for (int p = 0; p < 3; p++)
            {
                float angle = (p / 3f) * Mathf.PI;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int b = verts.Count;
                for (int h = 0; h <= 5; h++)
                {
                    float v = h / 5f;
                    float halfW = Mathf.Lerp(1.05f, 0.28f, v * v);
                    verts.Add(-dir * halfW + Vector3.up * (v * 2.4f));
                    uvs.Add(new Vector2(0f, v));
                    verts.Add(dir * halfW + Vector3.up * (v * 2.4f));
                    uvs.Add(new Vector2(1f, v));
                }
                for (int h = 0; h < 5; h++)
                {
                    int bl = b + h * 2;
                    tris.Add(bl); tris.Add(bl + 2); tris.Add(bl + 3);
                    tris.Add(bl); tris.Add(bl + 3); tris.Add(bl + 1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            flameGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = flameGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(flameShader);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void EnsureGhostPreview()
        {
            if (_ghostPreview != null) return;
            _ghostPreview = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _ghostPreview.name = "BuildGhostPreview";
            _ghostPreview.transform.localScale = new Vector3(6.5f, 0.25f, 6.5f);
            Collider col = _ghostPreview.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = _ghostPreview.GetComponent<Renderer>();
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (r != null && shader != null)
            {
                r.sharedMaterial = new Material(shader) { color = new Color(0.2f, 0.95f, 0.55f, 0.55f) };
            }
        }

        private static GameObject CreatePart(Transform parent, PrimitiveType primitive, Vector3 localPos, Vector3 scale, Color color, bool emissive)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            Shader shader = emissive
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"))
                : (Shader.Find("FrontierBastion/SongYuanStylizedLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (r != null && shader != null)
            {
                Material mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                else mat.color = color;
                r.sharedMaterial = mat;
            }
            return go;
        }

        private static void AddWarmLight(Transform parent, Vector3 localPos, Color color, float range, float intensity)
        {
            GameObject lightGo = new GameObject("WarmPointLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = localPos;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            FlickeringFireLight flick = lightGo.AddComponent<FlickeringFireLight>();
            flick.targetLight = l;
            flick.baseIntensity = intensity;
            flick.flickerAmplitude = intensity * 0.22f;
        }
    }
}
