using System.Collections.Generic;
using FrontierBastion.Combat;
using FrontierBastion.Core;
using FrontierBastion.Narrative;
using FrontierBastion.Simulation;
using UnityEngine;

namespace FrontierBastion.UI
{
    /// <summary>
    /// 1:1 原生像素高清 MVP HUD（严禁使用非整数 GUI.matrix 缩放，彻底消除中文模糊；
    /// 自动加载系统微软雅黑清晰字体，方阵悬浮铭牌按文字宽度自适应零截断）。
    /// </summary>
    public class FrontierHudController : MonoBehaviour
    {
        private enum BottomDockTab
        {
            Command = 0,
            Build = 1,
            Tactics = 2
        }

        [Header("视图绑定组件（场景生成器自动装配，零单例）")]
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

        [Header("启用 Steam 成品级 uGUI Canvas 时自动隐藏旧版文本 IMGUI 栏")]
        public bool useSteamUGuiCanvas = true;

        private readonly List<string> _toastFeed = new List<string>(4);
        private BottomDockTab _activeTab = BottomDockTab.Command;
        private bool _showHeatmapDrawer;
        private bool _showPrologueScroll = true;
        private bool _photoModeHideHud;
        private bool _audioMuted;
        private GridLayerType _heatmapLayer = GridLayerType.WaterVein;
        private bool _endingBannerVisible;
        private EndingEvaluationResult _endingResult;

        private Font _crispFont;
        private GUIStyle _barStyle;
        private GUIStyle _modalStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _miniStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _btnActiveStyle;
        private GUIStyle _friendlyTagStyle;
        private GUIStyle _enemyTagStyle;

        private Texture2D _barBgTex;
        private Texture2D _modalBgTex;
        private Texture2D _btnActiveTex;
        private Texture2D _friendlyBgTex;
        private Texture2D _enemyBgTex;
        private bool _stylesReady;

        private void OnEnable()
        {
            EventBus.Subscribe<OnWaveSpawnedEvent>(HandleWaveSpawned);
            EventBus.Subscribe<OnWaveClearedEvent>(HandleWaveCleared);
            EventBus.Subscribe<OnAncientCoreOverloaded>(HandleAncientCoreOverloaded);
            EventBus.Subscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
            EventBus.Subscribe<OnBarbicanGateStateChanged>(HandleBarbicanGateChanged);
            EventBus.Subscribe<OnNarrativeEventTriggered>(HandleNarrativeTriggered);
            EventBus.Subscribe<OnNarrativeChoiceResolved>(HandleNarrativeResolved);
            EventBus.Subscribe<OnEndingEvaluated>(HandleEndingEvaluated);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnWaveSpawnedEvent>(HandleWaveSpawned);
            EventBus.Unsubscribe<OnWaveClearedEvent>(HandleWaveCleared);
            EventBus.Unsubscribe<OnAncientCoreOverloaded>(HandleAncientCoreOverloaded);
            EventBus.Unsubscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
            EventBus.Unsubscribe<OnBarbicanGateStateChanged>(HandleBarbicanGateChanged);
            EventBus.Unsubscribe<OnNarrativeEventTriggered>(HandleNarrativeTriggered);
            EventBus.Unsubscribe<OnNarrativeChoiceResolved>(HandleNarrativeResolved);
            EventBus.Unsubscribe<OnEndingEvaluated>(HandleEndingEvaluated);
        }

        private void OnDestroy()
        {
            if (_barBgTex != null) Destroy(_barBgTex);
            if (_modalBgTex != null) Destroy(_modalBgTex);
            if (_btnActiveTex != null) Destroy(_btnActiveTex);
            if (_friendlyBgTex != null) Destroy(_friendlyBgTex);
            if (_enemyBgTex != null) Destroy(_enemyBgTex);
            if (_crispFont != null) Destroy(_crispFont);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.H))
            {
                _photoModeHideHud = !_photoModeHideHud;
            }
            if (Input.GetKeyDown(KeyCode.M))
            {
                _audioMuted = !_audioMuted;
                AudioListener.volume = _audioMuted ? 0f : 1f;
                PushToast(_audioMuted ? "已静音边塞音效 (按M恢复)" : "已开启边塞声景音效");
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            if (_photoModeHideHud)
            {
                if (!useSteamUGuiCanvas)
                {
                    GUI.Label(new Rect(10f, Screen.height - 28f, 240f, 22f), "【纯净摄影模式】按 H 恢复界面", _miniStyle);
                }
                return;
            }

            // Steam 成品级 uGUI Canvas 激活时，旧版调试 IMGUI 仅保留 3D 兵团头顶精炼铭牌
            if (useSteamUGuiCanvas)
            {
                DrawWorldSquadBanners();
                return;
            }

            // 全程使用 1:1 物理屏幕像素绘制，绝对不使用缩放矩阵，确保中文笔画锐利清晰
            DrawWorldSquadBanners();
            DrawSlimTopBar();
            DrawObjectiveTrackerCard();
            DrawToastStrip();
            DrawMountedHeroBanner();
            DrawBuildModeHintBanner();
            DrawCompactBottomDock();
            if (_showHeatmapDrawer)
            {
                DrawHeatmapDrawer();
            }
            DrawActiveNarrativeModal();
            DrawPrologueScrollModal();
            DrawEndingModal();
        }

        private void DrawObjectiveTrackerCard()
        {
            if ((mountedHero != null && mountedHero.IsPlayerControlled) || _showPrologueScroll) return;

            float topY = Screen.width < 920 ? 64f : 46f;
            float w = 236f;
            float h = 76f;
            GUILayout.BeginArea(new Rect(8f, topY, w, h), _barStyle);
            GUILayout.Label("【当前军令】坚守雁门雪关", _titleStyle);
            int spawned = waveDirector != null ? waveDirector.SpawnedWaveCount : 0;
            int total = waveDirector != null ? waveDirector.LoadedWaves.Count : 5;
            GUILayout.Label($"• 迎击北境攻城波次：{spawned}/{total}", _miniStyle);
            GUILayout.Label($"• 按 H 纯净赏景 | 按 M {(_audioMuted ? "取消静音" : "静音")}", _miniStyle);
            GUILayout.EndArea();
        }

        private void DrawWorldSquadBanners()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            SquadFormationController[] squads = FindObjectsByType<SquadFormationController>();
            for (int i = 0; i < squads.Length; i++)
            {
                SquadFormationController sq = squads[i];
                if (sq == null || sq.AliveSoldierCount <= 0) continue;

                Vector3 worldTop = sq.transform.position + Vector3.up * 5.2f;
                Vector3 screenPos = cam.WorldToScreenPoint(worldTop);
                if (screenPos.z <= 0f) continue;

                bool isFriendly = sq.faction == SquadFaction.PlayerFrontierArmy;
                bool isSelected = dragInput != null && dragInput.selectedSquad == sq;
                string prefix = isSelected ? "★" : string.Empty;
                string shortName = sq.squadName.Length > 8 ? sq.squadName.Substring(0, 8) : sq.squadName;
                string label = $"{prefix}{shortName} {sq.AliveSoldierCount}/{sq.unitCount}";

                GUIStyle tagStyle = isFriendly ? _friendlyTagStyle : _enemyTagStyle;
                Vector2 size = tagStyle.CalcSize(new GUIContent(label));
                float boxW = Mathf.Ceil(size.x) + 14f;
                float boxH = Mathf.Ceil(size.y) + 4f;

                float guiX = Mathf.Round(screenPos.x - boxW * 0.5f);
                float guiY = Mathf.Round((Screen.height - screenPos.y) - boxH);
                if (guiY < 52f || guiY > Screen.height - 96f) continue;

                GUI.Box(new Rect(guiX, guiY, boxW, boxH), label, tagStyle);
            }
        }

        private void DrawSlimTopBar()
        {
            float w = Screen.width - 16f;
            float h = Screen.width < 920 ? 54f : 36f;
            GUILayout.BeginArea(new Rect(8f, 6f, w, h), _barStyle);

            if (Screen.width < 920)
            {
                GUILayout.BeginHorizontal();
                DrawTimeSummaryLabel();
                GUILayout.FlexibleSpace();
                DrawSpeedButtons();
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                DrawResourceSummaryLabel();
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                DrawTimeSummaryLabel();
                GUILayout.Space(12f);
                DrawResourceSummaryLabel();
                GUILayout.FlexibleSpace();
                DrawSpeedButtons();
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();
        }

        private void DrawTimeSummaryLabel()
        {
            if (worldTimeManager == null) return;
            string season = WorldTimeDisplayHelper.GetSeasonName(worldTimeManager.CurrentSeason);
            string shichen = WorldTimeDisplayHelper.GetShichenName(worldTimeManager.CurrentShichen);
            string freeze = worldTimeManager.IsRiverFrozen ? " [冰封]" : string.Empty;
            GUILayout.Label(
                $"第{worldTimeManager.TotalDaysElapsed}天 · {season} · {shichen} | {worldTimeManager.AmbientTemperatureCelsius:+0.0;-0.0;0.0}°C{freeze} | 倒计时{worldTimeManager.GreatCalamityDaysRemaining}天",
                _titleStyle);
        }

        private void DrawResourceSummaryLabel()
        {
            if (resourceManager == null) return;
            GUILayout.Label(
                $"粮{resourceManager.GetResource(ResourceType.Food)} 木{resourceManager.GetResource(ResourceType.Wood)} 石{resourceManager.GetResource(ResourceType.Stone)} 炭{resourceManager.GetResource(ResourceType.Charcoal)} | 民心{resourceManager.GetResource(ResourceType.Morale)} 猜忌{resourceManager.GetResource(ResourceType.Suspicion)} | 天工核心 {resourceManager.GetResource(ResourceType.CoresLeft)}/3",
                _bodyStyle);
        }

        private void DrawSpeedButtons()
        {
            if (atmosphereController != null)
            {
                if (GUILayout.Button("黎明", atmosphereController.activePreset == AtmospherePreset.Dawn ? _btnActiveStyle : _btnStyle, GUILayout.Width(38f)))
                    atmosphereController.SetPreset(AtmospherePreset.Dawn);
                if (GUILayout.Button("正午", atmosphereController.activePreset == AtmospherePreset.Noon ? _btnActiveStyle : _btnStyle, GUILayout.Width(38f)))
                    atmosphereController.SetPreset(AtmospherePreset.Noon);
                if (GUILayout.Button("残阳", atmosphereController.activePreset == AtmospherePreset.Sunset ? _btnActiveStyle : _btnStyle, GUILayout.Width(38f)))
                    atmosphereController.SetPreset(AtmospherePreset.Sunset);
                if (GUILayout.Button("寒夜", atmosphereController.activePreset == AtmospherePreset.WinterNight ? _btnActiveStyle : _btnStyle, GUILayout.Width(38f)))
                    atmosphereController.SetPreset(AtmospherePreset.WinterNight);
                GUILayout.Space(6f);
            }

            if (GUILayout.Button("停", _btnStyle, GUILayout.Width(28f))) EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Paused));
            if (GUILayout.Button("1x", _btnStyle, GUILayout.Width(28f))) EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Normal1x));
            if (GUILayout.Button("2x", _btnStyle, GUILayout.Width(28f))) EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Fast2x));
            if (GUILayout.Button("3x", _btnStyle, GUILayout.Width(28f))) EventBus.Publish(new TimeScaleRequestEvent(TimeSpeedPreset.Ultra3x));
            if (worldTimeManager != null && GUILayout.Button("+时辰", _btnStyle, GUILayout.Width(48f))) worldTimeManager.AdvanceShichen(1);
        }

        private void DrawPrologueScrollModal()
        {
            if (!_showPrologueScroll || _endingBannerVisible || (narrativeEngine != null && narrativeEngine.ActiveEvent != null))
            {
                return;
            }

            float w = Mathf.Min(560f, Screen.width - 40f);
            float h = 236f;
            GUILayout.BeginArea(new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.42f), w, h), _modalStyle);
            GUILayout.Label("《朔雪孤关》 · 雁门守关军令", _titleStyle);
            GUILayout.Space(6f);
            GUILayout.Label(
                "大劫倒计时三百六十日。北境十万铁骑虎视黑水河，冬寒封河之日便是决死破关之时。\n" +
                "你执掌三层雁门雪关与三枚不可再生的【上古天工核心】：内修石井麦田、砍松囤炭、安抚民心，外布陌刀强弩、亲率铁骑冲阵，并在朝廷猜忌与残酷抉择间守住最后的火种。",
                _bodyStyle);
            GUILayout.Space(6f);
            GUILayout.Label("操作提示：右键拖拽360°环绕 | F1-F5亲临骑马砍杀 | 左键点雪松伐木 | 关厢城建种田打井", _miniStyle);
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("执印登城，开始守关", _btnActiveStyle, GUILayout.Width(190f), GUILayout.Height(30f)))
            {
                _showPrologueScroll = false;
                PushToast("残阳映雪，雁门关三军已听候调遣！");
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawToastStrip()
        {
            if (_toastFeed.Count == 0) return;

            float w = Mathf.Min(330f, Screen.width * 0.36f);
            float h = 20f * _toastFeed.Count + 10f;
            float topY = Screen.width < 920 ? 64f : 46f;
            GUILayout.BeginArea(new Rect(Screen.width - w - 8f, topY, w, h), _barStyle);
            for (int i = _toastFeed.Count - 1; i >= 0; i--)
            {
                GUILayout.Label("• " + _toastFeed[i], _miniStyle);
            }
            GUILayout.EndArea();
        }

        private void DrawMountedHeroBanner()
        {
            if (mountedHero == null || !mountedHero.IsPlayerControlled) return;

            TacticalCameraController.GetHeroMeta(mountedHero.ActiveHero, out string heroName, out string skillName);
            float w = Mathf.Min(560f, Screen.width - 24f);
            float topY = Screen.width < 920 ? 64f : 46f;
            GUILayout.BeginArea(new Rect(8f, topY, w, 46f), _barStyle);
            GUILayout.BeginHorizontal();
            string cdText = mountedHero.UltimateCooldownRemaining > 0.05f
                ? $"绝技冷却:{mountedHero.UltimateCooldownRemaining:F1}s"
                : "绝技就绪 [按E]";
            GUILayout.Label($"【亲临骑战】{heroName} | 斩敌:{mountedHero.TotalHeroKills} | {cdText}", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("返回总览(Esc)", _btnActiveStyle, GUILayout.Width(96f)))
            {
                cameraController?.ReturnToOverview();
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"WASD策马 | Shift疾驰 | 空格战马突刺 | 左键挥刀 | 右键环绕 | E{skillName}", _miniStyle);
            GUILayout.EndArea();
        }

        private void DrawBuildModeHintBanner()
        {
            if (buildingPlacer == null || !buildingPlacer.IsBuildModeActive) return;

            float w = Mathf.Min(420f, Screen.width - 20f);
            float topY = Screen.width < 920 ? 64f : 46f;
            GUILayout.BeginArea(new Rect(Mathf.Round((Screen.width - w) * 0.5f), topY, w, 28f), _barStyle);
            GUILayout.Label($"【建造中】左键点关厢地面放置 {buildingPlacer.SelectedBuildingType}（右键取消）", _titleStyle);
            GUILayout.EndArea();
        }

        private void DrawCompactBottomDock()
        {
            float dockW = Mathf.Min(820f, Screen.width - 16f);
            float dockH = 68f;
            float x = Mathf.Round((Screen.width - dockW) * 0.5f);
            float y = Screen.height - dockH - 6f;

            GUILayout.BeginArea(new Rect(x, y, dockW, dockH), _barStyle);

            // 第一行：页签 + 核心动作
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("军阵/视角", _activeTab == BottomDockTab.Command ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
            {
                _activeTab = BottomDockTab.Command;
                buildingPlacer?.CancelBuildMode();
            }
            if (GUILayout.Button("关厢城建", _activeTab == BottomDockTab.Build ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
            {
                _activeTab = BottomDockTab.Build;
            }
            if (GUILayout.Button("机关/天工", _activeTab == BottomDockTab.Tactics ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
            {
                _activeTab = BottomDockTab.Tactics;
                buildingPlacer?.CancelBuildMode();
            }

            GUILayout.Space(8f);
            if (waveDirector != null && GUILayout.Button($"召敌开战({waveDirector.SpawnedWaveCount}/{waveDirector.LoadedWaves.Count})", _btnActiveStyle, GUILayout.Height(24f)))
            {
                waveDirector.SpawnNextWaveNow(spawnVisualSoldiers: true);
            }
            if (narrativeEngine != null && GUILayout.Button("黄昏抉择", _btnStyle, GUILayout.Height(24f)))
            {
                if (resourceManager != null && resourceManager.GetResource(ResourceType.Food) > 140)
                {
                    resourceManager.SetResource(ResourceType.Food, 120, "HudTrigger");
                }
                narrativeEngine.EvaluateAndTriggerDuskEvent(10);
            }
            if (GUILayout.Button(_showHeatmapDrawer ? "关热力图" : "3D热力图", _showHeatmapDrawer ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
            {
                _showHeatmapDrawer = !_showHeatmapDrawer;
                buildingPlacer?.ShowTerrainHeatmapOverlay(_heatmapLayer, _showHeatmapDrawer);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);

            // 第二行：紧凑子指令
            GUILayout.BeginHorizontal();
            if (_activeTab == BottomDockTab.Command)
            {
                SquadFormationController sq = dragInput != null ? dragInput.selectedSquad : null;
                if (sq != null)
                {
                    if (GUILayout.Button("1圆盾", sq.currentStance == FormationStance.HoldGround ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f))) sq.SetStance(FormationStance.HoldGround);
                    if (GUILayout.Button("2楔形", sq.currentStance == FormationStance.WedgeCharge ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f))) sq.SetStance(FormationStance.WedgeCharge);
                    if (GUILayout.Button("3齐射", sq.currentStance == FormationStance.Volley ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f))) sq.SetStance(FormationStance.Volley);
                    if (GUILayout.Button("4疏散", sq.currentStance == FormationStance.Loose ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f))) sq.SetStance(FormationStance.Loose);
                    if (GUILayout.Button("L烈酒", _btnStyle, GUILayout.Height(24f))) sq.DrinkFieryLiquor();
                }

                GUILayout.Space(6f);
                if (cameraController != null)
                {
                    if (GUILayout.Button("F1主将", _btnStyle, GUILayout.Height(24f))) cameraController.SwitchToHero(HeroId.HERO_MASTER);
                    if (GUILayout.Button("F2陌刀", _btnStyle, GUILayout.Height(24f))) cameraController.SwitchToHero(HeroId.HERO_GENERAL);
                    if (GUILayout.Button("F3火器", _btnStyle, GUILayout.Height(24f))) cameraController.SwitchToHero(HeroId.HERO_ARTIFICER);
                    if (GUILayout.Button("F4毒医", _btnStyle, GUILayout.Height(24f))) cameraController.SwitchToHero(HeroId.HERO_DOCTOR);
                    if (GUILayout.Button("F5密探", _btnStyle, GUILayout.Height(24f))) cameraController.SwitchToHero(HeroId.HERO_SPY);
                    if (GUILayout.Button("总览", _btnStyle, GUILayout.Height(24f))) cameraController.ReturnToOverview();
                }
            }
            else if (_activeTab == BottomDockTab.Build)
            {
                if (buildingPlacer != null)
                {
                    if (GUILayout.Button("伐木采林", buildingPlacer.IsChopModeActive ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f))) buildingPlacer.EnterChopMode();
                    if (GUILayout.Button("打井·看水脉", _btnStyle, GUILayout.Height(24f))) buildingPlacer.EnterBuildMode(CivilBuildingType.DeepStoneWell);
                    if (GUILayout.Button("种田·看肥力", _btnStyle, GUILayout.Height(24f))) buildingPlacer.EnterBuildMode(CivilBuildingType.Farmland);
                    if (GUILayout.Button("火盆·看取暖", _btnStyle, GUILayout.Height(24f))) buildingPlacer.EnterBuildMode(CivilBuildingType.WarmthBrazier);
                    if (GUILayout.Button("望楼·防火", _btnStyle, GUILayout.Height(24f))) buildingPlacer.EnterBuildMode(CivilBuildingType.FireWatchtower);
                    if (GUILayout.Button("建医馆", _btnStyle, GUILayout.Height(24f))) buildingPlacer.EnterBuildMode(CivilBuildingType.Infirmary);
                    if (peasantWorkers != null)
                    {
                        string bellTxt = peasantWorkers.IsWarBellActive ? "警钟:集结中(B)" : "敲警钟(B)";
                        if (GUILayout.Button(bellTxt, peasantWorkers.IsWarBellActive ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f))) peasantWorkers.ToggleWarBell();
                    }
                    if (buildingPlacer.IsInteractiveModeActive && GUILayout.Button("退出", _btnActiveStyle, GUILayout.Height(24f))) buildingPlacer.CancelAllModes();
                }
            }
            else
            {
                if (battlefield != null)
                {
                    string gateText = battlefield.IsBarbicanGateClosed ? "瓮城铁闸:已落" : "瓮城铁闸:已开";
                    if (GUILayout.Button(gateText, _btnStyle, GUILayout.Height(24f))) battlefield.ToggleBarbicanGate();
                }
                if (worldTimeManager != null && GUILayout.Button("严冬封河(-22°C)", _btnStyle, GUILayout.Height(24f)))
                {
                    worldTimeManager.JumpToDay(320, ShichenType.Yin);
                }
                if (GUILayout.Button("天工核心·破冰沉敌", _btnActiveStyle, GUILayout.Height(24f)))
                {
                    EventBus.Publish(new TriggerAncientCoreOverloadCommand(
                        AncientCoreAbilityType.DetonateRiverIceMines,
                        new Vector3(128f, 0f, 60f),
                        45f));
                }
                if (GUILayout.Button("天工核心·连弩超载", _btnActiveStyle, GUILayout.Height(24f)))
                {
                    EventBus.Publish(new TriggerAncientCoreOverloadCommand(
                        AncientCoreAbilityType.OverloadRepeatingVolley,
                        new Vector3(128f, 12f, 120f),
                        115f));
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawHeatmapDrawer()
        {
            float w = 186f;
            float h = 212f;
            GUILayout.BeginArea(new Rect(Screen.width - w - 8f, Screen.height - h - 80f, w, h), _barStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("水脉", _heatmapLayer == GridLayerType.WaterVein ? _btnActiveStyle : _btnStyle)) SetHeatmapLayer(GridLayerType.WaterVein);
            if (GUILayout.Button("火险", _heatmapLayer == GridLayerType.FireHazard ? _btnActiveStyle : _btnStyle)) SetHeatmapLayer(GridLayerType.FireHazard);
            if (GUILayout.Button("肥力", _heatmapLayer == GridLayerType.SoilFertility ? _btnActiveStyle : _btnStyle)) SetHeatmapLayer(GridLayerType.SoilFertility);
            if (GUILayout.Button("取暖", _heatmapLayer == GridLayerType.WarmthCoverage ? _btnActiveStyle : _btnStyle)) SetHeatmapLayer(GridLayerType.WarmthCoverage);
            GUILayout.EndHorizontal();

            if (spatialGrid != null)
            {
                Texture2D tex = spatialGrid.HeatmapTexture ?? spatialGrid.UpdateAndGetHeatmapTexture(_heatmapLayer);
                if (tex != null)
                {
                    Rect r = GUILayoutUtility.GetRect(164f, 164f, GUILayout.ExpandWidth(false));
                    r.x += 4f;
                    GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                }
            }
            GUILayout.EndArea();
        }

        private void DrawActiveNarrativeModal()
        {
            if (narrativeEngine == null || narrativeEngine.ActiveEvent == null) return;

            NarrativeEventData evt = narrativeEngine.ActiveEvent;
            float w = Mathf.Min(480f, Screen.width - 40f);
            float h = Mathf.Min(260f, Screen.height - 120f);
            GUILayout.BeginArea(new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f), w, h), _modalStyle);
            GUILayout.Label($"【黄昏人性抉择】{evt.Title}", _titleStyle);
            GUILayout.Space(6f);
            GUILayout.Label(evt.Description, _bodyStyle);
            GUILayout.FlexibleSpace();

            if (evt.Choices != null)
            {
                for (int i = 0; i < evt.Choices.Count; i++)
                {
                    EventChoiceData choice = evt.Choices[i];
                    if (GUILayout.Button($"[{i + 1}] {choice.Label}", _btnStyle, GUILayout.Height(28f)))
                    {
                        narrativeEngine.ResolveActiveChoice(choice.ChoiceId);
                    }
                }
            }
            GUILayout.EndArea();
        }

        private void DrawEndingModal()
        {
            if (!_endingBannerVisible || _endingResult.Ending == EndingType.None) return;

            float w = Mathf.Min(440f, Screen.width - 40f);
            float h = 175f;
            GUILayout.BeginArea(new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f), w, h), _modalStyle);
            GUILayout.Label($"第 360 天终局 · {_endingResult.Title}", _titleStyle);
            GUILayout.Space(8f);
            GUILayout.Label(_endingResult.Summary, _bodyStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭", _btnStyle, GUILayout.Height(26f))) _endingBannerVisible = false;
            GUILayout.EndArea();
        }

        private void SetHeatmapLayer(GridLayerType layer)
        {
            _heatmapLayer = layer;
            spatialGrid?.UpdateAndGetHeatmapTexture(layer);
            if (_showHeatmapDrawer)
            {
                buildingPlacer?.ShowTerrainHeatmapOverlay(layer, true);
            }
        }

        private void PushToast(string message)
        {
            _toastFeed.Add(message);
            if (_toastFeed.Count > 3) _toastFeed.RemoveAt(0);
        }

        private void HandleWaveSpawned(OnWaveSpawnedEvent evt) => PushToast($"敌军来犯：{evt.Title}");
        private void HandleWaveCleared(OnWaveClearedEvent evt) => PushToast($"捷报：全歼【{evt.Title}】");
        private void HandleAncientCoreOverloaded(OnAncientCoreOverloaded evt) => PushToast(evt.Summary);
        private void HandleRiverIceChanged(OnRiverIceStateChanged evt) => PushToast(evt.IsFrozen ? "严冬寒潮！底层冰河彻底封冻" : (evt.IsShattered ? "冰面炸裂！踏冰敌骑坠河" : "冰河解冻"));
        private void HandleBarbicanGateChanged(OnBarbicanGateStateChanged evt) => PushToast(evt.IsClosed ? "瓮城千斤铁闸落下" : "瓮城千斤铁闸升起");
        private void HandleNarrativeTriggered(OnNarrativeEventTriggered evt) => PushToast($"黄昏急报：{evt.Title}");
        private void HandleNarrativeResolved(OnNarrativeChoiceResolved evt) => PushToast($"已决断：{evt.ChoiceLabel}");

        private void HandleEndingEvaluated(OnEndingEvaluated evt)
        {
            _endingResult = new EndingEvaluationResult(evt.Ending, evt.Title, evt.Summary);
            _endingBannerVisible = true;
            PushToast($"终局达成：{evt.Title}");
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;

            // 加载 Windows 系统清晰中文字体（微软雅黑 / 黑体），彻底告别默认模糊点阵字
            _crispFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Arial" }, 13);

            // 宋元墨金描边质感面板（1px 古铜金边框 + 顶部暖金微高光 + 墨色半透底，彻底告别 Unity 默认灰框）
            Color antiqueGold = new Color(0.74f, 0.58f, 0.30f, 0.85f);
            Color warmAmberBorder = new Color(0.95f, 0.76f, 0.38f, 0.95f);

            _barBgTex = CreateFramedTex(new Color(0.06f, 0.08f, 0.11f, 0.88f), antiqueGold);
            _modalBgTex = CreateFramedTex(new Color(0.09f, 0.08f, 0.07f, 0.95f), warmAmberBorder);
            _btnActiveTex = CreateFramedTex(new Color(0.58f, 0.34f, 0.11f, 0.96f), warmAmberBorder);
            _friendlyBgTex = CreateFramedTex(new Color(0.10f, 0.30f, 0.56f, 0.90f), new Color(0.56f, 0.78f, 0.98f, 0.85f));
            _enemyBgTex = CreateFramedTex(new Color(0.56f, 0.12f, 0.12f, 0.92f), new Color(0.96f, 0.52f, 0.38f, 0.85f));

            _barStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 5, 5), border = new RectOffset(2, 2, 2, 2) };
            _barStyle.normal.background = _barBgTex;

            _modalStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(16, 16, 14, 14), border = new RectOffset(2, 2, 2, 2) };
            _modalStyle.normal.background = _modalBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label) { font = _crispFont, fontStyle = FontStyle.Bold, fontSize = 13, wordWrap = false };
            _titleStyle.normal.textColor = new Color(0.98f, 0.86f, 0.56f);

            _bodyStyle = new GUIStyle(GUI.skin.label) { font = _crispFont, fontSize = 12, wordWrap = true };
            _bodyStyle.normal.textColor = new Color(0.95f, 0.97f, 1.0f);

            _miniStyle = new GUIStyle(GUI.skin.label) { font = _crispFont, fontSize = 11, wordWrap = false };
            _miniStyle.normal.textColor = new Color(0.84f, 0.90f, 0.96f);

            _btnStyle = new GUIStyle(GUI.skin.button) { font = _crispFont, fontSize = 12, padding = new RectOffset(6, 6, 2, 2) };
            _btnStyle.normal.textColor = new Color(0.95f, 0.96f, 0.98f);

            _btnActiveStyle = new GUIStyle(GUI.skin.button) { font = _crispFont, fontSize = 12, fontStyle = FontStyle.Bold, padding = new RectOffset(6, 6, 2, 2) };
            _btnActiveStyle.normal.background = _btnActiveTex;
            _btnActiveStyle.normal.textColor = Color.white;

            _friendlyTagStyle = new GUIStyle(GUI.skin.box) { font = _crispFont, fontSize = 12, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, padding = new RectOffset(6, 6, 2, 2) };
            _friendlyTagStyle.normal.background = _friendlyBgTex;
            _friendlyTagStyle.normal.textColor = Color.white;

            _enemyTagStyle = new GUIStyle(GUI.skin.box) { font = _crispFont, fontSize = 12, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, padding = new RectOffset(6, 6, 2, 2) };
            _enemyTagStyle.normal.background = _enemyBgTex;
            _enemyTagStyle.normal.textColor = Color.white;

            _stylesReady = true;
        }

        private static Texture2D CreateFramedTex(Color fill, Color border)
        {
            const int s = 16;
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool isBorder = x == 0 || y == 0 || x == s - 1 || y == s - 1;
                    bool isTopGloss = y == s - 2 && x > 0 && x < s - 1;
                    Color c = isBorder
                        ? border
                        : (isTopGloss ? Color.Lerp(fill, border, 0.20f) : fill * Mathf.Lerp(0.92f, 1.06f, y / (float)s));
                    c.a = isBorder ? border.a : fill.a;
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }
    }
}
