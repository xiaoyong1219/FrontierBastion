using System.Collections.Generic;
using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Narrative;
using FrontierBastion.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FrontierBastion.UI
{
    /// <summary>
    /// Steam 商业成品级宋元古风 uGUI Canvas 主界面（完全替代调试文本 IMGUI）：
    /// 1. 顶部古铜暗金资源与十二时辰日晷栏（手绘粮/木/石/炭图标 + 季节日晷徽章 + 一键四季天光切换）
    /// 2. 左下角实时俯视 RenderTexture 羊皮卷金框小地图（点击/拖拽直飞山谷任意点）
    /// 3. 中下兵团将领手绘立绘卡（主将骑战/陌刀甲士/神臂强弩实时兵力与一键切阵/召敌）
    /// 4. 右下角手绘宋式城建大图标快捷格（梯田/石井/望楼/医馆/火盆一键建造）
    /// 5. 典雅水墨宣纸叙事抉择弹窗与结局史书弹框
    /// </summary>
    public class FrontierSteamUICanvas : MonoBehaviour
    {
        [Header("核心系统引用（场景生成器自动注入，零单例）")]
        public WorldTimeManager worldTimeManager;
        public ResourceManager resourceManager;
        public UnifiedSpatialGrid spatialGrid;
        public NarrativeEventEngine narrativeEngine;
        public FrontierBattlefieldController battlefield;
        public FormationDragInputController dragInput;
        public WaveDirector waveDirector;
        public TacticalCameraController cameraController;
        public CivilBuildingPlacer buildingPlacer;
        public HeroMountedController mountedHero;
        public PeasantWorkerSystem peasantWorkers;
        public DynamicAtmosphereController atmosphereController;

        [Header("手绘宋风 UI 贴图与实时小地图纹理")]
        public Texture2D iconBuildFarm;
        public Texture2D iconBuildWell;
        public Texture2D iconBuildWatchtower;
        public Texture2D iconBuildInfirmary;
        public Texture2D iconBuildBrazier;
        public Texture2D iconResStone;
        public Texture2D iconResCharcoal;
        public Texture2D iconSeasonSunDial;
        public Texture2D portraitHeroGeneral;
        public Texture2D portraitUnitModao;
        public Texture2D portraitUnitCrossbow;
        public RenderTexture minimapTexture;

        private Canvas _canvas;
        private GameObject _hudRoot;
        private Font _uiFont;

        // 动态文本引用
        private Text _txtFood;
        private Text _txtWood;
        private Text _txtStone;
        private Text _txtCharcoal;
        private Text _txtMorale;
        private Text _txtSuspicion;
        private Text _txtCores;
        private Text _txtSeasonTime;
        private Text _txtHeroStatus;
        private Text _txtModaoCount;
        private Text _txtCrossbowCount;
        private Text _txtWaveBtn;
        private Text _txtToast;
        private Text _txtBuildHint;
        private Text _txtPhotoHint;
        private GameObject _buildHintBar;
        private GameObject _heroControlBanner;

        // 建筑图标选中高亮框
        private readonly Dictionary<CivilBuildingType, Outline> _buildOutlines = new Dictionary<CivilBuildingType, Outline>();

        // 叙事抉择弹窗
        private GameObject _narrativeModal;
        private Text _narrativeTitle;
        private Text _narrativeBody;
        private Transform _narrativeChoicesRoot;
        private string _renderedNarrativeId;

        // 结局弹窗
        private GameObject _endingModal;
        private Text _endingTitle;
        private Text _endingSummary;
        private bool _endingVisible;

        private bool _photoMode;
        private bool _heatmapVisible;
        private GridLayerType _heatmapLayer = GridLayerType.WaterVein;
        private float _toastTimer;
        private float _refreshTimer;

        // 古典宋韵配色常量
        private static readonly Color PanelInk = new Color(0.095f, 0.082f, 0.068f, 0.90f);
        private static readonly Color PanelDeep = new Color(0.065f, 0.056f, 0.048f, 0.94f);
        private static readonly Color GoldRim = new Color(0.72f, 0.57f, 0.30f, 0.95f);
        private static readonly Color GoldBright = new Color(0.95f, 0.80f, 0.45f, 1f);
        private static readonly Color IvoryText = new Color(0.95f, 0.92f, 0.85f, 1f);
        private static readonly Color MutedText = new Color(0.74f, 0.69f, 0.60f, 1f);
        private static readonly Color CrimsonAccent = new Color(0.62f, 0.16f, 0.13f, 0.96f);
        private static readonly Color JadeAccent = new Color(0.14f, 0.42f, 0.36f, 0.96f);

        private void OnEnable()
        {
            EventBus.Subscribe<OnWaveSpawnedEvent>(HandleWaveSpawned);
            EventBus.Subscribe<OnWaveClearedEvent>(HandleWaveCleared);
            EventBus.Subscribe<OnNarrativeEventTriggered>(HandleNarrativeTriggered);
            EventBus.Subscribe<OnNarrativeChoiceResolved>(HandleNarrativeResolved);
            EventBus.Subscribe<OnEndingEvaluated>(HandleEndingEvaluated);
            EventBus.Subscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnWaveSpawnedEvent>(HandleWaveSpawned);
            EventBus.Unsubscribe<OnWaveClearedEvent>(HandleWaveCleared);
            EventBus.Unsubscribe<OnNarrativeEventTriggered>(HandleNarrativeTriggered);
            EventBus.Unsubscribe<OnNarrativeChoiceResolved>(HandleNarrativeResolved);
            EventBus.Unsubscribe<OnEndingEvaluated>(HandleEndingEvaluated);
            EventBus.Unsubscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
        }

        private void Start()
        {
            EnsureEventSystem();
            LoadCrispChineseFont();
            BuildSteamCanvasHierarchy();
            RefreshHudValues();
            ShowToast("【朔雪孤关】右键拖拽360°旋转视角 · 点击左下小地图直飞 · 点击右下图标建城 · 按 F1 骑马杀敌");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.H))
            {
                _photoMode = !_photoMode;
                if (_hudRoot != null) _hudRoot.SetActive(!_photoMode);
                if (_txtPhotoHint != null) _txtPhotoHint.gameObject.SetActive(_photoMode);
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _txtToast != null && _txtToast.transform.parent != null)
                {
                    _txtToast.transform.parent.gameObject.SetActive(false);
                }
            }

            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.15f)
            {
                _refreshTimer = 0f;
                RefreshHudValues();
            }
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private void LoadCrispChineseFont()
        {
            _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 18);
            if (_uiFont == null)
            {
                _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        private void BuildSteamCanvasHierarchy()
        {
            GameObject canvasGo = new GameObject("Steam_FrontierUICanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            _hudRoot = CreateRect("HudRoot", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildTopImperialBar(_hudRoot.transform);
            BuildBottomLeftMinimap(_hudRoot.transform);
            BuildBottomCenterUnitCards(_hudRoot.transform);
            BuildBottomRightBuildDock(_hudRoot.transform);
            BuildFloatingBanners(_hudRoot.transform);
            BuildNarrativeModal(_hudRoot.transform);
            BuildEndingModal(_hudRoot.transform);

            // 纯净摄影模式恢复提示
            GameObject photoObj = CreateRect("PhotoModeHint", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 16f), new Vector2(280f, 34f));
            AddPanelVisual(photoObj, PanelInk, GoldRim, 1f);
            _txtPhotoHint = CreateLabel(photoObj.transform, "【纯净赏景模式】按 H 恢复界面", 16, GoldBright, TextAnchor.MiddleCenter);
            photoObj.SetActive(false);
        }

        private void BuildTopImperialBar(Transform parent)
        {
            // 对标设计图一：纤细尊贵的宋元暗金顶部资源与季节日晷横条
            GameObject topBar = CreateRect("TopImperialBar", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f), new Vector2(0f, 0f));
            AddPanelVisual(topBar, PanelInk, GoldRim, 1.5f);

            // 左侧：手绘资源图标 + 高亮数值
            GameObject resRow = CreateRect("ResourceGroup", topBar.transform, new Vector2(0f, 0f), new Vector2(0.56f, 1f), new Vector2(18f, 6f), new Vector2(-8f, -6f));
            HorizontalLayoutGroup hlg = resRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            _txtFood = CreateResourceChip(resRow.transform, iconBuildFarm, "粮", "200", new Color(0.98f, 0.84f, 0.42f));
            _txtWood = CreateResourceChip(resRow.transform, iconBuildWatchtower, "木", "140", new Color(0.84f, 0.68f, 0.48f));
            _txtStone = CreateResourceChip(resRow.transform, iconResStone, "石", "90", new Color(0.82f, 0.86f, 0.90f));
            _txtCharcoal = CreateResourceChip(resRow.transform, iconResCharcoal, "炭", "100", new Color(0.98f, 0.62f, 0.34f));
            _txtMorale = CreateStatChip(resRow.transform, "民心", "65%", new Color(0.54f, 0.88f, 0.62f));
            _txtSuspicion = CreateStatChip(resRow.transform, "猜忌", "20", new Color(0.92f, 0.56f, 0.46f));
            _txtCores = CreateStatChip(resRow.transform, "天工", "3/3", GoldBright);

            // 右侧：四季切换 + 时速控制 + 圆形古铜日晷徽章 + 节气温度
            GameObject rightRow = CreateRect("TimeAndSeasonGroup", topBar.transform, new Vector2(0.56f, 0f), new Vector2(1f, 1f), new Vector2(4f, 6f), new Vector2(-16f, -6f));
            HorizontalLayoutGroup rhlg = rightRow.AddComponent<HorizontalLayoutGroup>();
            rhlg.spacing = 6f;
            rhlg.childAlignment = TextAnchor.MiddleRight;
            rhlg.childControlWidth = false;
            rhlg.childControlHeight = true;
            rhlg.childForceExpandWidth = false;

            // 四季光影一键切换
            CreateSmallButton(rightRow.transform, "金秋", 48f, PanelDeep, () => SwitchAtmosphere(AtmospherePreset.Noon, "已切换【金秋正午】清朗谷光"));
            CreateSmallButton(rightRow.transform, "残阳", 48f, PanelDeep, () => SwitchAtmosphere(AtmospherePreset.Sunset, "已切换【塞上残阳】4K 晚霞"));
            CreateSmallButton(rightRow.transform, "寒冬", 48f, PanelDeep, () => SwitchAtmosphere(AtmospherePreset.WinterNight, "已切换【寒冬雪夜】朔风冷月"));

            // 时速控制
            CreateSmallButton(rightRow.transform, "停", 36f, PanelDeep, () => EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Paused)));
            CreateSmallButton(rightRow.transform, "1x", 36f, PanelDeep, () => EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Normal1x)));
            CreateSmallButton(rightRow.transform, "2x", 36f, PanelDeep, () => EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Fast2x)));
            CreateSmallButton(rightRow.transform, "+时", 44f, PanelDeep, () => worldTimeManager?.AdvanceShichen(1));

            // 古铜日晷圆形图标
            GameObject dialBox = CreateFixedBox(rightRow.transform, "SunDialIcon", 44f, 44f);
            RawImage dialImg = dialBox.AddComponent<RawImage>();
            dialImg.texture = iconSeasonSunDial;
            AddOutline(dialBox, GoldBright, 1.5f);

            // 节气与气温大字读数
            GameObject timeBox = CreateFixedBox(rightRow.transform, "SeasonTimeText", 268f, 44f);
            _txtSeasonTime = CreateLabel(timeBox.transform, "第1天 · 金秋 · 辰时 | +14°C", 16, GoldBright, TextAnchor.MiddleLeft);
        }

        private void BuildBottomLeftMinimap(Transform parent)
        {
            // 对标设计图一左下角：华丽鎏金双框实时山谷俯视小地图（点击/拖拽立即跳转镜头！）
            GameObject frame = CreateRect("MinimapFrame", parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(258f, 258f));
            AddPanelVisual(frame, PanelDeep, GoldRim, 2.5f);

            GameObject mapView = CreateRect("MinimapRenderView", frame.transform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            RawImage raw = mapView.AddComponent<RawImage>();
            raw.texture = minimapTexture;
            raw.color = minimapTexture != null ? Color.white : new Color(0.24f, 0.28f, 0.22f, 1f);
            MinimapClickController clicker = mapView.AddComponent<MinimapClickController>();
            clicker.cameraController = cameraController;
            clicker.worldSize = 256f;

            // 北方方位铜徽
            GameObject northTag = CreateRect("NorthCompassBadge", frame.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-24f, -14f), new Vector2(24f, 14f));
            AddPanelVisual(northTag, PanelDeep, GoldBright, 1.5f);
            CreateLabel(northTag.transform, "北", 15, GoldBright, TextAnchor.MiddleCenter);

            // 小地图顶部小标题
            GameObject titleTag = CreateRect("MapTitle", frame.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 8f), new Vector2(-8f, 32f));
            AddPanelVisual(titleTag, new Color(0.06f, 0.05f, 0.04f, 0.78f), new Color(0.6f, 0.48f, 0.24f, 0.5f), 1f);
            CreateLabel(titleTag.transform, "雁门山谷舆图（点击跳转）", 13, IvoryText, TextAnchor.MiddleCenter);

            // 小地图右侧竖排快捷功能按钮（3D热力场 / 破冰绝技 / 摄影模式）
            GameObject sideTools = CreateRect("MinimapSideTools", parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(268f, 18f), new Vector2(368f, 224f));
            VerticalLayoutGroup vlg = sideTools.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.LowerLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;

            CreateActionPill(sideTools.transform, "水脉热力", 34f, PanelInk, () => ToggleHeatmap(GridLayerType.WaterVein));
            CreateActionPill(sideTools.transform, "火险热力", 34f, PanelInk, () => ToggleHeatmap(GridLayerType.FireHazard));
            CreateActionPill(sideTools.transform, "取暖热力", 34f, PanelInk, () => ToggleHeatmap(GridLayerType.WarmthCoverage));
            CreateActionPill(sideTools.transform, "起落铁闸", 34f, PanelInk, () =>
            {
                if (battlefield != null)
                {
                    battlefield.ToggleBarbicanGate();
                    ShowToast(battlefield.IsBarbicanGateClosed ? "千斤铁闸已降下闭关！" : "千斤铁闸已升起通关！");
                }
            });
            CreateActionPill(sideTools.transform, "黄昏抉择", 34f, JadeAccent, () =>
            {
                if (narrativeEngine != null)
                {
                    if (resourceManager != null && resourceManager.GetResource(ResourceType.Food) > 140)
                    {
                        resourceManager.SetResource(ResourceType.Food, 120, "HudTrigger");
                    }
                    narrativeEngine.EvaluateAndTriggerDuskEvent(10);
                }
            });
        }

        private void BuildBottomCenterUnitCards(Transform parent)
        {
            // 对标设计图二中下方：手绘将领/兵团立绘卡牌 + 阵型与开战指挥栏！
            GameObject dock = CreateRect("BottomCenterArmyDock", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-330f, 18f), new Vector2(330f, 152f));
            AddPanelVisual(dock, PanelInk, GoldRim, 2f);

            // 上方一行：阵型与战术命令条
            GameObject stanceRow = CreateRect("StanceCommandRow", dock.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -40f), new Vector2(-10f, -6f));
            HorizontalLayoutGroup shlg = stanceRow.AddComponent<HorizontalLayoutGroup>();
            shlg.spacing = 6f;
            shlg.childAlignment = TextAnchor.MiddleCenter;
            shlg.childControlWidth = false;
            shlg.childControlHeight = true;

            CreateSmallButton(stanceRow.transform, "1 圆盾", 72f, PanelDeep, () => SetSelectedStance(FormationStance.HoldGround, "圆盾固守阵"));
            CreateSmallButton(stanceRow.transform, "2 楔形", 72f, PanelDeep, () => SetSelectedStance(FormationStance.WedgeCharge, "楔形突击阵"));
            CreateSmallButton(stanceRow.transform, "3 齐射", 72f, PanelDeep, () => SetSelectedStance(FormationStance.Volley, "神臂齐射阵"));
            CreateSmallButton(stanceRow.transform, "4 疏散", 72f, PanelDeep, () => SetSelectedStance(FormationStance.Loose, "疏散防炮阵"));
            CreateSmallButton(stanceRow.transform, "烈酒鼓舞", 84f, PanelDeep, () =>
            {
                if (dragInput != null && dragInput.selectedSquad != null)
                {
                    dragInput.selectedSquad.DrinkFieryLiquor();
                    ShowToast($"{dragInput.selectedSquad.squadName} 饮烈酒御寒，士气大振！");
                }
            });

            GameObject waveBtn = CreateSmallButton(stanceRow.transform, "召敌开战(0/5)", 132f, CrimsonAccent, () =>
            {
                if (waveDirector != null)
                {
                    waveDirector.SpawnNextWaveNow(spawnVisualSoldiers: true);
                }
            });
            _txtWaveBtn = waveBtn.GetComponentInChildren<Text>();

            // 下方一行：3 张大尺寸手绘兵种/主将立绘卡！
            GameObject cardsRow = CreateRect("UnitPortraitCardsRow", dock.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(12f, 8f), new Vector2(-12f, -44f));
            HorizontalLayoutGroup chlg = cardsRow.AddComponent<HorizontalLayoutGroup>();
            chlg.spacing = 12f;
            chlg.childAlignment = TextAnchor.MiddleCenter;
            chlg.childControlWidth = false;
            chlg.childControlHeight = true;

            _txtHeroStatus = CreateUnitPortraitCard(cardsRow.transform, portraitHeroGeneral, "主将骑战 [F1]", "点击亲征", () =>
            {
                if (cameraController != null) cameraController.SwitchToHero(HeroId.HERO_MASTER);
                ShowToast("【F1 亲临骑战】WASD 策马 · 左键挥刀 · 空格冲锋 · Esc 返回俯视");
            });

            _txtModaoCount = CreateUnitPortraitCard(cardsRow.transform, portraitUnitModao, "镇北陌刀队", "24/24", () =>
            {
                SelectFriendlySquadByIndex(0);
            });

            _txtCrossbowCount = CreateUnitPortraitCard(cardsRow.transform, portraitUnitCrossbow, "神臂强弩队", "18/18", () =>
            {
                SelectFriendlySquadByIndex(1);
            });
        }

        private void BuildBottomRightBuildDock(Transform parent)
        {
            // 对标设计图一右下角：5 张手绘宋元建筑方框大图标快捷建设栏！
            GameObject dock = CreateRect("BottomRightBuildDock", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-478f, 18f), new Vector2(-18f, 146f));
            AddPanelVisual(dock, PanelInk, GoldRim, 2f);

            GameObject header = CreateRect("BuildHeader", dock.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -28f), new Vector2(-12f, -4f));
            CreateLabel(header.transform, "关厢营建（点击图标后左键落址 · 右键取消）", 14, GoldBright, TextAnchor.MiddleLeft);

            GameObject grid = CreateRect("BuildIconRow", dock.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(10f, 8f), new Vector2(-10f, -30f));
            HorizontalLayoutGroup hlg = grid.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            CreateBuildIconButton(grid.transform, iconBuildFarm, "梯田农垦", "25木", CivilBuildingType.Farmland);
            CreateBuildIconButton(grid.transform, iconBuildWell, "深掘石井", "25石", CivilBuildingType.DeepStoneWell);
            CreateBuildIconButton(grid.transform, iconBuildWatchtower, "望楼箭亭", "30木", CivilBuildingType.FireWatchtower);
            CreateBuildIconButton(grid.transform, iconBuildInfirmary, "济世医馆", "35木", CivilBuildingType.Infirmary);
            CreateBuildIconButton(grid.transform, iconBuildBrazier, "青铜火盆", "20炭", CivilBuildingType.WarmthBrazier);
        }

        private void BuildFloatingBanners(Transform parent)
        {
            // 顶部中下方轻盈军报提示条（Toast）
            GameObject toastBar = CreateRect("ToastBanner", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -104f), new Vector2(360f, -68f));
            AddPanelVisual(toastBar, PanelDeep, GoldRim, 1.5f);
            _txtToast = CreateLabel(toastBar.transform, string.Empty, 15, GoldBright, TextAnchor.MiddleCenter);
            toastBar.SetActive(false);

            // 建造模式提示条
            _buildHintBar = CreateRect("BuildModeBanner", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-240f, 164f), new Vector2(240f, 204f));
            AddPanelVisual(_buildHintBar, JadeAccent, GoldBright, 2f);
            _txtBuildHint = CreateLabel(_buildHintBar.transform, "左键落址建造 · 右键或 Esc 取消", 15, Color.white, TextAnchor.MiddleCenter);
            _buildHintBar.SetActive(false);

            // 主将第三人称骑战控制提示条
            _heroControlBanner = CreateRect("HeroActionBanner", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-320f, -152f), new Vector2(320f, -110f));
            AddPanelVisual(_heroControlBanner, CrimsonAccent, GoldBright, 2f);
            CreateLabel(_heroControlBanner.transform, "【亲临骑战中】WASD 策马 · 左键挥偃月刀 · 空格冲锋 · E 绝技 · Esc 返回总览", 15, Color.white, TextAnchor.MiddleCenter);
            _heroControlBanner.SetActive(false);
        }

        private void BuildNarrativeModal(Transform parent)
        {
            _narrativeModal = CreateRect("NarrativeModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -210f), new Vector2(340f, 210f));
            AddPanelVisual(_narrativeModal, PanelDeep, GoldBright, 2.5f);

            GameObject titleBox = CreateRect("Title", _narrativeModal.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -64f), new Vector2(-24f, -16f));
            _narrativeTitle = CreateLabel(titleBox.transform, "军情急报", 22, GoldBright, TextAnchor.MiddleCenter);

            GameObject bodyBox = CreateRect("Body", _narrativeModal.transform, new Vector2(0f, 0.44f), new Vector2(1f, 1f), new Vector2(28f, 8f), new Vector2(-28f, -72f));
            _narrativeBody = CreateLabel(bodyBox.transform, string.Empty, 16, IvoryText, TextAnchor.UpperLeft);

            GameObject choicesGo = CreateRect("Choices", _narrativeModal.transform, new Vector2(0f, 0f), new Vector2(1f, 0.44f), new Vector2(28f, 20f), new Vector2(-28f, -4f));
            VerticalLayoutGroup vlg = choicesGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            _narrativeChoicesRoot = choicesGo.transform;

            _narrativeModal.SetActive(false);
        }

        private void BuildEndingModal(Transform parent)
        {
            _endingModal = CreateRect("EndingModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, -160f), new Vector2(320f, 160f));
            AddPanelVisual(_endingModal, PanelDeep, GoldBright, 3f);

            GameObject titleBox = CreateRect("Title", _endingModal.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -70f), new Vector2(-24f, -18f));
            _endingTitle = CreateLabel(titleBox.transform, "青史定论", 26, GoldBright, TextAnchor.MiddleCenter);

            GameObject sumBox = CreateRect("Summary", _endingModal.transform, new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(28f, 10f), new Vector2(-28f, -78f));
            _endingSummary = CreateLabel(sumBox.transform, string.Empty, 17, IvoryText, TextAnchor.MiddleCenter);

            GameObject closeRow = CreateRect("CloseRow", _endingModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-90f, 20f), new Vector2(90f, 62f));
            CreateActionPill(closeRow.transform, "继续巡视山谷", 40f, CrimsonAccent, () =>
            {
                _endingVisible = false;
                _endingModal.SetActive(false);
            });

            _endingModal.SetActive(false);
        }

        private void RefreshHudValues()
        {
            if (resourceManager != null)
            {
                if (_txtFood != null) _txtFood.text = resourceManager.GetResource(ResourceType.Food).ToString();
                if (_txtWood != null) _txtWood.text = resourceManager.GetResource(ResourceType.Wood).ToString();
                if (_txtStone != null) _txtStone.text = resourceManager.GetResource(ResourceType.Stone).ToString();
                if (_txtCharcoal != null) _txtCharcoal.text = resourceManager.GetResource(ResourceType.Charcoal).ToString();
                if (_txtMorale != null) _txtMorale.text = $"{resourceManager.GetResource(ResourceType.Morale)}%";
                if (_txtSuspicion != null) _txtSuspicion.text = resourceManager.GetResource(ResourceType.Suspicion).ToString();
                if (_txtCores != null) _txtCores.text = $"{resourceManager.GetResource(ResourceType.CoresLeft)}/3";
            }

            if (worldTimeManager != null && _txtSeasonTime != null)
            {
                string season = WorldTimeDisplayHelper.GetSeasonName(worldTimeManager.CurrentSeason);
                string shichen = WorldTimeDisplayHelper.GetShichenName(worldTimeManager.CurrentShichen);
                string freeze = worldTimeManager.IsRiverFrozen ? " 冰封" : string.Empty;
                _txtSeasonTime.text = $"第{worldTimeManager.TotalDaysElapsed}天 · {season} · {shichen} | {worldTimeManager.AmbientTemperatureCelsius:+0.0;-0.0;0.0}°C{freeze}";
            }

            if (waveDirector != null && _txtWaveBtn != null)
            {
                _txtWaveBtn.text = $"召敌开战({waveDirector.SpawnedWaveCount}/{waveDirector.LoadedWaves.Count})";
            }

            if (mountedHero != null)
            {
                bool heroActive = mountedHero.IsPlayerControlled;
                if (_heroControlBanner != null) _heroControlBanner.SetActive(heroActive);
                if (_txtHeroStatus != null) _txtHeroStatus.text = heroActive ? $"斩敌 {mountedHero.TotalHeroKills}" : "点击亲征";
            }

            // 刷新友军方阵人数
            SquadFormationController[] squads = FindObjectsByType<SquadFormationController>();
            int friendlyIdx = 0;
            for (int i = 0; i < squads.Length; i++)
            {
                if (squads[i] == null || squads[i].faction != SquadFaction.PlayerFrontierArmy) continue;
                string txt = $"{squads[i].AliveSoldierCount}/{squads[i].unitCount}";
                if (friendlyIdx == 0 && _txtModaoCount != null) _txtModaoCount.text = txt;
                else if (friendlyIdx == 1 && _txtCrossbowCount != null) _txtCrossbowCount.text = txt;
                friendlyIdx++;
            }

            // 刷新建造状态与高亮边框
            bool placing = buildingPlacer != null && buildingPlacer.IsBuildModeActive;
            if (_buildHintBar != null) _buildHintBar.SetActive(placing);
            foreach (var kv in _buildOutlines)
            {
                if (kv.Value != null)
                {
                    kv.Value.effectColor = (placing && buildingPlacer.SelectedBuildingType == kv.Key) ? GoldBright : GoldRim;
                }
            }

            // 刷新叙事抉择弹窗
            NarrativeEventData activeEvt = narrativeEngine != null ? narrativeEngine.ActiveEvent : null;
            if (_narrativeModal != null)
            {
                if (activeEvt == null)
                {
                    _narrativeModal.SetActive(false);
                    _renderedNarrativeId = null;
                }
                else if (_renderedNarrativeId != activeEvt.EventId)
                {
                    _renderedNarrativeId = activeEvt.EventId;
                    PopulateNarrativeModal(activeEvt);
                    _narrativeModal.SetActive(true);
                }
            }

            if (_endingModal != null && _endingModal.activeSelf != _endingVisible)
            {
                _endingModal.SetActive(_endingVisible);
            }
        }

        private void PopulateNarrativeModal(NarrativeEventData evt)
        {
            _narrativeTitle.text = $"【{evt.Title}】";
            _narrativeBody.text = evt.Description;

            for (int i = _narrativeChoicesRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_narrativeChoicesRoot.GetChild(i).gameObject);
            }

            if (evt.Choices == null) return;
            for (int i = 0; i < evt.Choices.Count; i++)
            {
                EventChoiceData ch = evt.Choices[i];
                string cid = ch.ChoiceId;
                CreateActionPill(_narrativeChoicesRoot, $"{i + 1}. {ch.Label}", 40f, PanelInk, () =>
                {
                    narrativeEngine?.ResolveActiveChoice(cid);
                    _narrativeModal.SetActive(false);
                    _renderedNarrativeId = null;
                });
            }
        }

        private void SwitchAtmosphere(AtmospherePreset preset, string toast)
        {
            atmosphereController?.SetPreset(preset);
            ShowToast(toast);
        }

        private void ToggleHeatmap(GridLayerType layer)
        {
            if (_heatmapVisible && _heatmapLayer == layer)
            {
                _heatmapVisible = false;
                buildingPlacer?.ShowTerrainHeatmapOverlay(layer, false);
                ShowToast("已关闭地表 3D 热力投影");
                return;
            }
            _heatmapVisible = true;
            _heatmapLayer = layer;
            buildingPlacer?.ShowTerrainHeatmapOverlay(layer, true);
            ShowToast($"已投影【{layer}】3D 地表热力圈");
        }

        private void SetSelectedStance(FormationStance stance, string label)
        {
            if (dragInput != null && dragInput.selectedSquad != null)
            {
                dragInput.selectedSquad.SetStance(stance);
                ShowToast($"{dragInput.selectedSquad.squadName} 变阵为【{label}】！");
            }
        }

        private void SelectFriendlySquadByIndex(int index)
        {
            SquadFormationController[] squads = FindObjectsByType<SquadFormationController>();
            int cur = 0;
            for (int i = 0; i < squads.Length; i++)
            {
                if (squads[i] == null || squads[i].faction != SquadFaction.PlayerFrontierArmy) continue;
                if (cur == index)
                {
                    if (dragInput != null) dragInput.selectedSquad = squads[i];
                    if (cameraController != null) cameraController.SwitchToHero(index == 0 ? HeroId.HERO_GENERAL : HeroId.HERO_ARTIFICER);
                    ShowToast($"已选中【{squads[i].squadName}】· 左键拖拽地面即可调兵布阵！");
                    return;
                }
                cur++;
            }
        }

        private void ShowToast(string msg)
        {
            if (_txtToast == null || _txtToast.transform.parent == null) return;
            _txtToast.text = msg;
            _txtToast.transform.parent.gameObject.SetActive(true);
            _toastTimer = 6.5f;
        }

        // ==================== EventBus 监听 ====================
        private void HandleWaveSpawned(OnWaveSpawnedEvent e) => ShowToast($"【军情急报】{e.Title} 来犯！");
        private void HandleWaveCleared(OnWaveClearedEvent e) => ShowToast($"【大捷】击溃 {e.Title}！");
        private void HandleNarrativeTriggered(OnNarrativeEventTriggered e) => ShowToast($"【军政奏报】{e.Title}");
        private void HandleNarrativeResolved(OnNarrativeChoiceResolved e) => ShowToast($"【敕令已行】{e.ChoiceLabel}");
        private void HandleRiverIceChanged(OnRiverIceStateChanged e) => ShowToast(e.IsFrozen ? "【寒潮冰封】山谷溪河结冰可通行！" : "【春溪解冻】河水重归奔流！");

        private void HandleEndingEvaluated(OnEndingEvaluated e)
        {
            _endingVisible = true;
            if (_endingTitle != null) _endingTitle.text = $"【青史定论】{e.Title}";
            if (_endingSummary != null) _endingSummary.text = e.Summary;
            if (_endingModal != null) _endingModal.SetActive(true);
        }

        // ==================== uGUI 构建辅助工厂 ====================
        private Text CreateResourceChip(Transform parent, Texture2D icon, string shortName, string initialVal, Color valColor)
        {
            GameObject chip = CreateFixedBox(parent, $"Res_{shortName}", 112f, 42f);
            HorizontalLayoutGroup h = chip.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = false;

            GameObject ico = CreateFixedBox(chip.transform, "Icon", 34f, 34f);
            RawImage img = ico.AddComponent<RawImage>();
            img.texture = icon;
            img.color = icon != null ? Color.white : valColor;
            AddOutline(ico, GoldRim, 1.2f);

            GameObject valBox = CreateFixedBox(chip.transform, "Val", 68f, 36f);
            return CreateLabel(valBox.transform, initialVal, 18, valColor, TextAnchor.MiddleLeft);
        }

        private Text CreateStatChip(Transform parent, string label, string initialVal, Color valColor)
        {
            GameObject chip = CreateFixedBox(parent, $"Stat_{label}", 98f, 38f);
            HorizontalLayoutGroup h = chip.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 4f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = true;

            GameObject lblBox = CreateFixedBox(chip.transform, "Lbl", 42f, 34f);
            CreateLabel(lblBox.transform, label, 15, MutedText, TextAnchor.MiddleRight);

            GameObject valBox = CreateFixedBox(chip.transform, "Val", 50f, 34f);
            return CreateLabel(valBox.transform, initialVal, 17, valColor, TextAnchor.MiddleLeft);
        }

        private Text CreateUnitPortraitCard(Transform parent, Texture2D portrait, string title, string subText, UnityEngine.Events.UnityAction onClick)
        {
            GameObject card = CreateFixedBox(parent, $"Card_{title}", 196f, 82f);
            AddPanelVisual(card, PanelDeep, GoldRim, 1.8f);
            Button btn = card.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            GameObject pic = CreateRect("Portrait", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, -35f), new Vector2(76f, 35f));
            RawImage img = pic.AddComponent<RawImage>();
            img.texture = portrait;
            img.color = portrait != null ? Color.white : GoldRim;
            AddOutline(pic, GoldBright, 1.2f);

            GameObject tBox = CreateRect("Name", card.transform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(84f, 0f), new Vector2(-6f, -6f));
            CreateLabel(tBox.transform, title, 15, GoldBright, TextAnchor.MiddleLeft);

            GameObject sBox = CreateRect("Sub", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(84f, 6f), new Vector2(-6f, 0f));
            return CreateLabel(sBox.transform, subText, 16, IvoryText, TextAnchor.MiddleLeft);
        }

        private void CreateBuildIconButton(Transform parent, Texture2D icon, string title, string cost, CivilBuildingType type)
        {
            GameObject tile = CreateFixedBox(parent, $"Build_{type}", 82f, 88f);
            AddPanelVisual(tile, PanelDeep, GoldRim, 1.8f);
            Outline outline = tile.GetComponent<Outline>();
            _buildOutlines[type] = outline;

            Button btn = tile.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (buildingPlacer == null) return;
                if (buildingPlacer.IsBuildModeActive && buildingPlacer.SelectedBuildingType == type)
                {
                    buildingPlacer.CancelBuildMode();
                }
                else
                {
                    buildingPlacer.EnterBuildMode(type);
                    ShowToast($"已选择【{title}】({cost}) · 左键点击山谷空地建造，右键取消");
                }
            });

            GameObject ico = CreateRect("Icon", tile.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-31f, -64f), new Vector2(31f, -2f));
            RawImage img = ico.AddComponent<RawImage>();
            img.texture = icon;
            img.color = icon != null ? Color.white : GoldRim;

            GameObject lbl = CreateRect("Label", tile.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(2f, 2f), new Vector2(-2f, 24f));
            CreateLabel(lbl.transform, title, 13, IvoryText, TextAnchor.MiddleCenter);
        }

        private GameObject CreateSmallButton(Transform parent, string text, float width, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateFixedBox(parent, $"Btn_{text}", width, 32f);
            AddPanelVisual(go, bg, GoldRim, 1.2f);
            Button btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateLabel(go.transform, text, 14, IvoryText, TextAnchor.MiddleCenter);
            return go;
        }

        private GameObject CreateActionPill(Transform parent, string text, float height, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject($"Pill_{text}");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(96f, height);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            AddPanelVisual(go, bg, GoldRim, 1.4f);
            Button btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateLabel(go.transform, text, 14, IvoryText, TextAnchor.MiddleCenter);
            return go;
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return go;
        }

        private static GameObject CreateFixedBox(Transform parent, string name, float w, float h)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;
            return go;
        }

        private static void AddPanelVisual(GameObject go, Color bg, Color rim, float rimPx)
        {
            Image img = go.AddComponent<Image>();
            img.color = bg;
            AddOutline(go, rim, rimPx);
        }

        private static void AddOutline(GameObject go, Color color, float px)
        {
            Outline o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(px, -px);
        }

        private Text CreateLabel(Transform parent, string content, int fontSize, Color color, TextAnchor align)
        {
            GameObject go = CreateRect("Text", parent, Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f));
            Text t = go.AddComponent<Text>();
            t.font = _uiFont;
            t.text = content;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }
}
