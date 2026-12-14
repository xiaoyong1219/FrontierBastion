using FrontierBastion.Core;
using FrontierBastion.Simulation;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 《全面战争》式右键拖拽拉宽/加厚阵线与朝向控制器（支持 Game 视图实时高亮 LineRenderer 阵线预览）+ 阵型快捷键 (1/2/3/4) + Space 战术慢动作。
    /// </summary>
    public class FormationDragInputController : MonoBehaviour
    {
        [Header("交互配置")]
        public Camera tacticalCamera;
        public LayerMask groundRaycastMask = ~0;
        public SquadFormationController selectedSquad;
        public CivilBuildingPlacer buildingPlacer;
        public HeroMountedController mountedHero;

        [Header("阵线拖拽预览")]
        [SerializeField] private float minDragDistance = 1.2f;

        private bool _isDraggingFormation;
        private Vector3 _dragStartWorld;
        private Vector3 _dragCurrentWorld;
        private Vector3 _rightClickScreenPos;
        private bool _tacticalSlowMoActive;
        private LineRenderer _previewLine;
        private LineRenderer _facingArrowLine;
        private LineRenderer _selectionRing;

        private void Awake()
        {
            if (tacticalCamera == null)
            {
                tacticalCamera = Camera.main;
            }

            CreateRuntimePreviewLines();
        }

        private void Update()
        {
            if (tacticalCamera == null)
            {
                tacticalCamera = Camera.main;
                if (tacticalCamera == null) return;
            }

            HandleHotkeys();
            HandleSquadSelection();
            HandleRightClickFormationDrag();
            UpdatePreviewLines();
            UpdateSelectionRing();
        }

        private void HandleHotkeys()
        {
            if (Input.GetKeyDown(KeyCode.Space) && (mountedHero == null || !mountedHero.IsPlayerControlled))
            {
                _tacticalSlowMoActive = !_tacticalSlowMoActive;
                EventBus.Publish(new TimeScaleRequestEvent(
                    _tacticalSlowMoActive ? TimeSpeedPreset.TacticalSlowMo : TimeSpeedPreset.Normal1x));
            }

            if (selectedSquad == null)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1)) selectedSquad.SetStance(FormationStance.HoldGround);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) selectedSquad.SetStance(FormationStance.WedgeCharge);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) selectedSquad.SetStance(FormationStance.Volley);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) selectedSquad.SetStance(FormationStance.Loose);
            else if (Input.GetKeyDown(KeyCode.L)) selectedSquad.DrinkFieryLiquor();
        }

        private void HandleSquadSelection()
        {
            if (mountedHero != null && mountedHero.IsPlayerControlled)
            {
                return;
            }

            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            if (buildingPlacer != null && buildingPlacer.IsInteractiveModeActive)
            {
                return;
            }

            // 鼠标在顶部或底部紧凑 HUD 区域内时不误选战场方阵
            if (Input.mousePosition.y < 105f || Input.mousePosition.y > Screen.height - 58f)
            {
                return;
            }

            if (!TryRaycastGround(out Vector3 clickPoint))
            {
                return;
            }

            SquadFormationController[] squads = FindObjectsByType<SquadFormationController>();
            SquadFormationController best = null;
            float bestDistSq = 180f;

            for (int i = 0; i < squads.Length; i++)
            {
                SquadFormationController s = squads[i];
                if (s == null || s.faction != SquadFaction.PlayerFrontierArmy) continue;
                float dSq = (s.transform.position - clickPoint).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = s;
                }
            }

            if (best != null)
            {
                selectedSquad = best;
                EventBus.Publish(new OnSquadSelectedEvent(
                    best.SquadId,
                    best.squadName,
                    best.currentStance,
                    best.AliveSoldierCount,
                    best.morale,
                    best.hypothermia));
            }
        }

        private void HandleRightClickFormationDrag()
        {
            if (selectedSquad == null)
            {
                return;
            }

            if ((buildingPlacer != null && buildingPlacer.IsBuildModeActive) ||
                (mountedHero != null && mountedHero.IsPlayerControlled))
            {
                _isDraggingFormation = false;
                return;
            }

            // 按住 Shift + 右键拖拽 = 自由拉宽/加厚阵线；不按 Shift 短按右键 = 直接行军；按住右键拖拽 = 旋转视角
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (Input.GetMouseButtonDown(1) && TryRaycastGround(out Vector3 startPos))
            {
                _rightClickScreenPos = Input.mousePosition;
                _dragStartWorld = startPos;
                _dragCurrentWorld = startPos;
                _isDraggingFormation = shiftHeld;
            }

            if (_isDraggingFormation && Input.GetMouseButton(1) && TryRaycastGround(out Vector3 curPos))
            {
                _dragCurrentWorld = curPos;
            }

            if (Input.GetMouseButtonUp(1))
            {
                if (_isDraggingFormation)
                {
                    _isDraggingFormation = false;
                    IssueDraggedFormationOrder(_dragStartWorld, _dragCurrentWorld);
                }
                else if ((Input.mousePosition - _rightClickScreenPos).sqrMagnitude <= 36f)
                {
                    // 短按右键单击地面：直接行军至目标点（不与右键拖拽旋转视角冲突）
                    IssueDraggedFormationOrder(_dragStartWorld, _dragStartWorld);
                }
            }
        }

        private void CreateRuntimePreviewLines()
        {
            Shader unlit = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            if (unlit == null) return;

            GameObject lineObj = new GameObject("FormationDragLine");
            lineObj.transform.SetParent(transform, false);
            _previewLine = lineObj.AddComponent<LineRenderer>();
            _previewLine.material = new Material(unlit) { color = new Color(0.18f, 0.92f, 1f, 0.95f) };
            _previewLine.startWidth = 0.65f;
            _previewLine.endWidth = 0.65f;
            _previewLine.positionCount = 2;
            _previewLine.enabled = false;

            GameObject arrowObj = new GameObject("FormationFacingArrow");
            arrowObj.transform.SetParent(transform, false);
            _facingArrowLine = arrowObj.AddComponent<LineRenderer>();
            _facingArrowLine.material = new Material(unlit) { color = new Color(1f, 0.85f, 0.2f, 0.95f) };
            _facingArrowLine.startWidth = 0.7f;
            _facingArrowLine.endWidth = 0.15f;
            _facingArrowLine.positionCount = 2;
            _facingArrowLine.enabled = false;

            GameObject ringObj = new GameObject("SquadSelectionGoldRing");
            ringObj.transform.SetParent(transform, false);
            _selectionRing = ringObj.AddComponent<LineRenderer>();
            _selectionRing.material = new Material(unlit) { color = new Color(1f, 0.84f, 0.28f, 0.90f) };
            _selectionRing.startWidth = 0.24f;
            _selectionRing.endWidth = 0.24f;
            _selectionRing.loop = true;
            _selectionRing.positionCount = 32;
            _selectionRing.enabled = false;
        }

        private void UpdateSelectionRing()
        {
            if (_selectionRing == null) return;
            bool show = selectedSquad != null
                && selectedSquad.AliveSoldierCount > 0
                && (mountedHero == null || !mountedHero.IsPlayerControlled);
            _selectionRing.enabled = show;
            if (!show) return;

            Vector3 center = selectedSquad.transform.position;
            float radius = Mathf.Clamp(selectedSquad.columns * 0.95f + 2.2f, 4.2f, 11.5f);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3.5f) * 0.03f;
            const int segs = 32;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius * pulse, 0.32f, Mathf.Sin(a) * radius * pulse);
                _selectionRing.SetPosition(i, p);
            }
        }

        private void UpdatePreviewLines()
        {
            if (_previewLine == null || _facingArrowLine == null) return;

            if (!_isDraggingFormation)
            {
                _previewLine.enabled = false;
                _facingArrowLine.enabled = false;
                return;
            }

            _previewLine.enabled = true;
            Vector3 p0 = _dragStartWorld + Vector3.up * 0.8f;
            Vector3 p1 = _dragCurrentWorld + Vector3.up * 0.8f;
            _previewLine.SetPosition(0, p0);
            _previewLine.SetPosition(1, p1);

            Vector3 line = _dragCurrentWorld - _dragStartWorld;
            line.y = 0f;
            if (line.sqrMagnitude > 0.3f)
            {
                _facingArrowLine.enabled = true;
                Vector3 center = (p0 + p1) * 0.5f;
                Vector3 facing = Vector3.Cross(Vector3.up, line.normalized).normalized;
                _facingArrowLine.SetPosition(0, center);
                _facingArrowLine.SetPosition(1, center + facing * 6.5f);
            }
            else
            {
                _facingArrowLine.enabled = false;
            }
        }

        /// <summary>
        /// 将拖拽起点与终点转化为方阵中心、垂直朝向向量与列宽（3~12列），可供测试直接调用。
        /// </summary>
        public void IssueDraggedFormationOrder(Vector3 dragStart, Vector3 dragEnd)
        {
            if (selectedSquad == null)
            {
                return;
            }

            Vector3 line = dragEnd - dragStart;
            line.y = 0f;
            float dragWidth = line.magnitude;

            if (dragWidth < minDragDistance)
            {
                // 短按右键直接行军至目标点，朝向行军方向
                Vector3 marchDir = dragStart - selectedSquad.transform.position;
                marchDir.y = 0f;
                selectedSquad.CommandMoveAndForm(dragStart, marchDir, selectedSquad.columns);
                return;
            }

            Vector3 center = (dragStart + dragEnd) * 0.5f;
            // 右键从左向右拉线时，方阵面朝前方（线段的左手法线 Vector3.Cross(Vector3.up, line)）
            Vector3 facing = Vector3.Cross(Vector3.up, line.normalized).normalized;
            int computedColumns = Mathf.Clamp(Mathf.RoundToInt(dragWidth / Mathf.Max(0.5f, selectedSquad.unitSpacing)), 3, 12);
            selectedSquad.CommandMoveAndForm(center, facing, computedColumns);
        }

        private bool TryRaycastGround(out Vector3 hitPoint)
        {
            Ray ray = tacticalCamera.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 500f, groundRaycastMask))
            {
                hitPoint = hit.point;
                return true;
            }

            hitPoint = Vector3.zero;
            return false;
        }

        private void OnDrawGizmos()
        {
            if (!_isDraggingFormation)
            {
                return;
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(_dragStartWorld + Vector3.up * 0.5f, _dragCurrentWorld + Vector3.up * 0.5f);
            Vector3 center = (_dragStartWorld + _dragCurrentWorld) * 0.5f + Vector3.up * 0.5f;
            Vector3 line = _dragCurrentWorld - _dragStartWorld;
            line.y = 0f;
            if (line.sqrMagnitude > 0.25f)
            {
                Vector3 facing = Vector3.Cross(Vector3.up, line.normalized).normalized;
                Gizmos.color = Color.yellow;
                Gizmos.DrawRay(center, facing * 4f);
            }
        }
    }
}
