using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 战略 RTS 自由镜头（支持鼠标右键/中键拖拽自由旋转水平与俯仰视角 + WASD平移 + 滚轮缩放）
    /// + F1-F5 五位传奇将领亲临骑马砍杀第三人称过肩跟拍相机（对齐 GDD 4.3 节）。
    /// </summary>
    public class TacticalCameraController : MonoBehaviour
    {
        [Header("战略视角参数")]
        public Camera targetCamera;
        public float panSpeed = 58f;
        public float zoomSpeed = 48f;
        public float keyRotateSpeed = 70f;
        public float mouseOrbitSensitivity = 0.28f;
        public float minHeight = 16f;
        public float maxHeight = 135f;
        public Vector2 worldBoundsMin = new Vector2(18f, 0f);
        public Vector2 worldBoundsMax = new Vector2(238f, 256f);

        [Header("可操控骑马主将引用（F1-F5 自动切入第三人称骑马砍杀）")]
        public HeroMountedController mountedHero;

        [Header("F1-F5 传奇将领亲临锚点")]
        public Transform masterAnchor;
        public Transform generalAnchor;
        public Transform artificerAnchor;
        public Transform doctorAnchor;
        public Transform spyAnchor;

        [Header("第三人称骑马跟拍参数")]
        public float followSmoothSpeed = 10f;
        public float heroOrbitDistance = 15f;
        public float heroOrbitYaw;
        public float heroOrbitPitch = 20f;

        private bool _isOverviewMode = true;
        private HeroId _activeHero = HeroId.HERO_GENERAL;

        private float _overviewYaw;
        private float _overviewPitch = 34f;
        private float _targetYaw;
        private float _targetPitch = 34f;
        private Vector3 _targetOverviewPos;
        private bool _overviewPosInitialized;
        private float _shakeIntensity;
        private bool _isMouseRotating;
        private Vector3 _lastMousePos;
        private Vector3 _rightDownMousePos;

        public bool IsOverviewMode => _isOverviewMode;
        public HeroId ActiveHero => _activeHero;

        private void OnEnable()
        {
            EventBus.Subscribe<OnAncientCoreOverloaded>(HandleCoreShake);
            EventBus.Subscribe<OnRiverIceStateChanged>(HandleIceShake);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnAncientCoreOverloaded>(HandleCoreShake);
            EventBus.Unsubscribe<OnRiverIceStateChanged>(HandleIceShake);
        }

        public void TriggerCameraShake(float intensity)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
        }

        private void HandleCoreShake(OnAncientCoreOverloaded _) => TriggerCameraShake(1.1f);
        private void HandleIceShake(OnRiverIceStateChanged evt) { if (evt.IsShattered) TriggerCameraShake(1.25f); }

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            SyncAnglesFromCamera();
        }

        private void Update()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
                SyncAnglesFromCamera();
            }

            HandleHeroHotkeys();

            if (_isOverviewMode)
            {
                UpdateStrategicOverview(Time.unscaledDeltaTime);
            }
            else
            {
                UpdateHeroFollowCamera(Time.unscaledDeltaTime);
            }
        }

        public void SwitchToHero(HeroId hero)
        {
            _isOverviewMode = false;
            _activeHero = hero;

            if (mountedHero != null)
            {
                Transform anchor = ResolveHeroAnchor(hero);
                if (anchor != null)
                {
                    Vector3 spawnPos = anchor.position;
                    // 若在主城楼屋顶则将战马安全落在城墙走道或前坪地面，确保骑马立刻畅行无阻
                    if (hero == HeroId.HERO_MASTER) spawnPos = new Vector3(128f, 29.75f, 224.8f);
                    else if (hero == HeroId.HERO_GENERAL) spawnPos = new Vector3(128f, 12.1f, 152f);
                    else if (hero == HeroId.HERO_ARTIFICER) spawnPos = new Vector3(124f, 29.75f, 224.8f);
                    else if (hero == HeroId.HERO_DOCTOR) spawnPos = new Vector3(112f, 12.1f, 168f);
                    else if (hero == HeroId.HERO_SPY) spawnPos = new Vector3(128f, 0.2f, 76f);

                    mountedHero.transform.position = spawnPos;
                    mountedHero.transform.rotation = Quaternion.LookRotation(Vector3.back);
                }

                heroOrbitYaw = mountedHero.transform.eulerAngles.y;
                heroOrbitPitch = 19f;
                mountedHero.SetControlActive(true, hero, targetCamera);
            }

            GetHeroMeta(hero, out string displayName, out string skillName);
            EventBus.Publish(new OnHeroCameraSwitchedEvent(false, hero, displayName, skillName));
        }

        public void ReturnToOverview()
        {
            _isOverviewMode = true;
            if (mountedHero != null)
            {
                mountedHero.SetControlActive(false, _activeHero, targetCamera);
            }

            if (targetCamera != null)
            {
                targetCamera.transform.position = new Vector3(88f, 58f, 74f);
                targetCamera.transform.LookAt(new Vector3(128f, 14f, 168f));
                SyncAnglesFromCamera();
            }

            EventBus.Publish(new OnHeroCameraSwitchedEvent(true, _activeHero, "三层雁门雪关 · 战略俯瞰", "右键拖拽旋转视角 / WASD平移 / Shift+右键拉阵"));
        }

        public static void GetHeroMeta(HeroId hero, out string displayName, out string activeSkillName)
        {
            switch (hero)
            {
                case HeroId.HERO_MASTER:
                    displayName = "F1 主将（墨家传人）";
                    activeSkillName = "【天工过载】E键释放范围爆裂齐射";
                    break;
                case HeroId.HERO_GENERAL:
                    displayName = "F2 重甲陌刀将";
                    activeSkillName = "【不动如山】E键气浪横扫击溃敌骑";
                    break;
                case HeroId.HERO_ARTIFICER:
                    displayName = "F3 神机火器娘";
                    activeSkillName = "【暴雨梨花】E键多管连弩毁灭箭雨";
                    break;
                case HeroId.HERO_DOCTOR:
                    displayName = "F4 鬼谷毒医";
                    activeSkillName = "【五毒瘴雾】E键大范围毒烟破甲";
                    break;
                case HeroId.HERO_SPY:
                    displayName = "F5 暗夜密探";
                    activeSkillName = "【飞檐绝杀】E键突进斩首敌军";
                    break;
                default:
                    displayName = "战略总览";
                    activeSkillName = string.Empty;
                    break;
            }
        }

        private void SyncAnglesFromCamera()
        {
            if (targetCamera == null) return;
            Vector3 euler = targetCamera.transform.eulerAngles;
            _overviewYaw = euler.y;
            _overviewPitch = euler.x > 180f ? euler.x - 360f : euler.x;
            _overviewPitch = Mathf.Clamp(_overviewPitch, 10f, 80f);
            _targetYaw = _overviewYaw;
            _targetPitch = _overviewPitch;
            _targetOverviewPos = targetCamera.transform.position;
            _overviewPosInitialized = true;
        }

        private void HandleHeroHotkeys()
        {
            if (Input.GetKeyDown(KeyCode.F1)) SwitchToHero(HeroId.HERO_MASTER);
            else if (Input.GetKeyDown(KeyCode.F2)) SwitchToHero(HeroId.HERO_GENERAL);
            else if (Input.GetKeyDown(KeyCode.F3)) SwitchToHero(HeroId.HERO_ARTIFICER);
            else if (Input.GetKeyDown(KeyCode.F4)) SwitchToHero(HeroId.HERO_DOCTOR);
            else if (Input.GetKeyDown(KeyCode.F5)) SwitchToHero(HeroId.HERO_SPY);
            else if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F6)) ReturnToOverview();
        }

        private void UpdateStrategicOverview(float dt)
        {
            Transform camT = targetCamera.transform;
            if (!_overviewPosInitialized) SyncAnglesFromCamera();

            // 支持鼠标右键拖拽（不按 Shift 时）或中键拖拽自由 360° 丝滑惯性旋转视角！
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if ((Input.GetMouseButtonDown(1) && !shiftHeld) || Input.GetMouseButtonDown(2))
            {
                _isMouseRotating = true;
                _rightDownMousePos = Input.mousePosition;
                _lastMousePos = Input.mousePosition;
            }

            if (_isMouseRotating && ((Input.GetMouseButton(1) && !shiftHeld) || Input.GetMouseButton(2)))
            {
                Vector3 delta = Input.mousePosition - _lastMousePos;
                _lastMousePos = Input.mousePosition;

                if ((Input.mousePosition - _rightDownMousePos).sqrMagnitude > 16f || Input.GetMouseButton(2))
                {
                    _targetYaw += delta.x * mouseOrbitSensitivity;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * mouseOrbitSensitivity, 8f, 78f);
                }
            }
            else if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                _isMouseRotating = false;
            }

            if (Input.GetKey(KeyCode.Q)) _targetYaw -= keyRotateSpeed * dt;
            if (Input.GetKey(KeyCode.E)) _targetYaw += keyRotateSpeed * dt;

            float rotLerp = Mathf.Clamp01(dt * 12f);
            _overviewYaw = Mathf.Lerp(_overviewYaw, _targetYaw, rotLerp);
            _overviewPitch = Mathf.Lerp(_overviewPitch, _targetPitch, rotLerp);

            Quaternion rot = Quaternion.Euler(_overviewPitch, _overviewYaw, 0f);
            camT.rotation = rot;

            float moveH = Input.GetAxisRaw("Horizontal");
            float moveV = Input.GetAxisRaw("Vertical");

            Vector3 forwardFlat = rot * Vector3.forward;
            forwardFlat.y = 0f;
            if (forwardFlat.sqrMagnitude < 0.001f) forwardFlat = Vector3.forward;
            forwardFlat.Normalize();

            Vector3 rightFlat = rot * Vector3.right;
            rightFlat.y = 0f;
            rightFlat.Normalize();

            _targetOverviewPos += (forwardFlat * moveV + rightFlat * moveH) * (panSpeed * dt);

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _targetOverviewPos += (rot * Vector3.forward) * (scroll * zoomSpeed * 12f);
            }

            _targetOverviewPos.x = Mathf.Clamp(_targetOverviewPos.x, worldBoundsMin.x, worldBoundsMax.x);
            _targetOverviewPos.z = Mathf.Clamp(_targetOverviewPos.z, worldBoundsMin.y, worldBoundsMax.y);
            float groundFloor = SampleTerrainSafeFloor(_targetOverviewPos) + 5.5f;
            _targetOverviewPos.y = Mathf.Clamp(_targetOverviewPos.y, Mathf.Max(minHeight, groundFloor), maxHeight);

            Vector3 smoothPos = Vector3.Lerp(camT.position, _targetOverviewPos, Mathf.Clamp01(dt * 10f));
            camT.position = smoothPos + EvaluateCameraShakeOffset(dt);
        }

        private void UpdateHeroFollowCamera(float dt)
        {
            Transform camT = targetCamera.transform;

            // 第三人称骑马亲临模式：按住鼠标右键或中键自由环绕战马旋转视角，滚轮拉近拉远，自动防穿地！
            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                _isMouseRotating = true;
                _lastMousePos = Input.mousePosition;
            }

            if (_isMouseRotating && (Input.GetMouseButton(1) || Input.GetMouseButton(2)))
            {
                Vector3 delta = Input.mousePosition - _lastMousePos;
                _lastMousePos = Input.mousePosition;
                heroOrbitYaw += delta.x * mouseOrbitSensitivity * 1.15f;
                heroOrbitPitch = Mathf.Clamp(heroOrbitPitch - delta.y * mouseOrbitSensitivity, 4f, 55f);
            }
            else if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                _isMouseRotating = false;
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                heroOrbitDistance = Mathf.Clamp(heroOrbitDistance - scroll * 14f, 6.5f, 30f);
            }

            Vector3 pivot = mountedHero != null
                ? mountedHero.transform.position + Vector3.up * 2.8f
                : new Vector3(128f, 15f, 150f);

            Quaternion orbitRot = Quaternion.Euler(heroOrbitPitch, heroOrbitYaw, 0f);
            Vector3 desiredPos = pivot - (orbitRot * Vector3.forward) * heroOrbitDistance;

            // 防穿地保护：确保相机始终高于地形表面至少 1.8m
            float terrainMinY = SampleTerrainSafeFloor(desiredPos) + 1.8f;
            if (desiredPos.y < terrainMinY) desiredPos.y = terrainMinY;

            camT.position = Vector3.Lerp(camT.position, desiredPos, Mathf.Clamp01(dt * followSmoothSpeed)) + EvaluateCameraShakeOffset(dt);
            camT.LookAt(pivot);
        }

        private Vector3 EvaluateCameraShakeOffset(float dt)
        {
            if (_shakeIntensity <= 0.001f) return Vector3.zero;
            Vector3 offset = Random.insideUnitSphere * _shakeIntensity;
            _shakeIntensity = Mathf.Max(0f, _shakeIntensity - dt * 2.6f);
            return offset;
        }

        private static float SampleTerrainSafeFloor(Vector3 worldPos)
        {
            Terrain t = Terrain.activeTerrain;
            if (t == null) return 0f;
            return t.SampleHeight(worldPos) + t.transform.position.y;
        }

        private Transform ResolveHeroAnchor(HeroId hero)
        {
            return hero switch
            {
                HeroId.HERO_MASTER => masterAnchor,
                HeroId.HERO_GENERAL => generalAnchor,
                HeroId.HERO_ARTIFICER => artificerAnchor,
                HeroId.HERO_DOCTOR => doctorAnchor,
                HeroId.HERO_SPY => spyAnchor,
                _ => null
            };
        }
    }
}
