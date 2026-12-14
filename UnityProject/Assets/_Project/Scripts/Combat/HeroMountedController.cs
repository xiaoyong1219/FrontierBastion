using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// F1-F5 传奇将领亲临骑马砍杀控制器（对齐 Master GDD v2.0 第 4.3 节）。
    /// 切入将领亲临视角后：WASD 策马奔腾、Shift 战马冲锋踏敌、鼠标左键挥刀劈阵、E 键释放五大将领专属绝技！
    /// </summary>
    public class HeroMountedController : MonoBehaviour
    {
        [Header("战马机动参数")]
        public float walkSpeed = 11f;
        public float gallopSpeed = 20f;
        public float turnSmoothSpeed = 12f;
        public LayerMask groundLayerMask = ~0;

        [Header("挥刀劈砍与主动绝技")]
        public float slashRange = 9.5f;
        public float slashArcHalfAngle = 75f;
        public float slashDamage = 260f;
        public float slashCooldown = 0.55f;
        public float ultimateCooldown = 6.0f;

        [Header("可选混元3D资产替换槽")]
        public VisualAssetCatalog assetCatalog;

        private bool _isPlayerControlled;
        private HeroId _activeHero = HeroId.HERO_GENERAL;
        private Camera _controlCamera;
        private Transform _weaponPivot;
        private Transform _horseVisualRoot;
        private float _slashCooldownTimer;
        private float _ultimateCooldownTimer;
        private float _dashCooldownTimer;
        private float _swingAnimTimer;
        private float _gallopCycle;
        private float _trampleTimer;
        private ParticleSystem _hoofSnowDust;

        private readonly List<SlashVfx> _activeSlashes = new List<SlashVfx>();
        private Material _slashMat;
        private Material _ultMat;

        private class SlashVfx
        {
            public GameObject Go;
            public LineRenderer Line;
            public float Remaining;
            public float Duration;
        }

        public bool IsPlayerControlled => _isPlayerControlled;
        public HeroId ActiveHero => _activeHero;
        public int TotalHeroKills { get; private set; }
        public float UltimateCooldownRemaining => Mathf.Max(0f, _ultimateCooldownTimer);
        public bool IsGalloping { get; private set; }

        private void Awake()
        {
            EnsureMaterials();
            EnsureMountedHeroVisual();
            EnsureHoofSnowDust();
        }

        private void OnDestroy()
        {
            if (_slashMat != null) Destroy(_slashMat);
            if (_ultMat != null) Destroy(_ultMat);
        }

        public void SetControlActive(bool active, HeroId hero, Camera followCam)
        {
            _isPlayerControlled = active;
            _activeHero = hero;
            _controlCamera = followCam;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_slashCooldownTimer > 0f) _slashCooldownTimer -= dt;
            if (_ultimateCooldownTimer > 0f) _ultimateCooldownTimer -= dt;
            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_trampleTimer > 0f) _trampleTimer -= dt;

            UpdateWeaponSwingAnimation(dt);
            UpdateSlashVfx(dt);

            if (!_isPlayerControlled)
            {
                return;
            }

            HandleMountedMovement(dt);
            HandleCombatInput();
        }

        /// <summary>
        /// 执行一次挥刀横扫劈砍（可供玩家左键点击或单元测试直接调用）。
        /// </summary>
        public int PerformMountedSlash(IReadOnlyList<SquadFormationController> explicitTargets = null)
        {
            if (_slashCooldownTimer > 0f)
            {
                return 0;
            }

            _slashCooldownTimer = slashCooldown;
            _swingAnimTimer = 0.34f;
            TriggerUnitAnimatorSwing(0.42f);
            SpawnSlashArcVfx(transform.position + Vector3.up * 2.2f, transform.forward, slashRange, _slashMat, 0.32f);

            IReadOnlyList<SquadFormationController> targets = explicitTargets ?? FindObjectsByType<SquadFormationController>();
            int kills = 0;

            for (int i = 0; i < targets.Count; i++)
            {
                SquadFormationController sq = targets[i];
                if (sq == null || sq.AliveSoldierCount <= 0 || sq.faction == SquadFaction.PlayerFrontierArmy) continue;

                Vector3 toEnemy = sq.transform.position - transform.position;
                toEnemy.y = 0f;
                float dist = toEnemy.magnitude;
                if (dist > slashRange + 5f) continue;

                float angle = dist > 0.1f ? Vector3.Angle(transform.forward, toEnemy.normalized) : 0f;
                if (angle <= slashArcHalfAngle || dist <= 5.5f)
                {
                    float dmg = IsGalloping ? slashDamage * 1.45f : slashDamage;
                    kills += sq.ApplyCombatDamage(dmg, isRangedSplash: false, isCavalryCharge: IsGalloping);
                    sq.ApplyMoraleDamage(14f);
                }
            }

            TotalHeroKills += kills;
            return kills;
        }

        /// <summary>
        /// 释放当前亲临将领的专属主动绝技（E 键，严格对应 GDD 4.3 节 F1-F5 五大绝技）。
        /// </summary>
        public int PerformHeroUltimate(IReadOnlyList<SquadFormationController> explicitTargets = null)
        {
            if (_ultimateCooldownTimer > 0f)
            {
                return 0;
            }

            _ultimateCooldownTimer = ultimateCooldown;
            _swingAnimTimer = 0.48f;
            TriggerUnitAnimatorSwing(0.55f);

            float radius = _activeHero switch
            {
                HeroId.HERO_MASTER => 42f,    // 天工过载：大范围爆裂齐射
                HeroId.HERO_GENERAL => 20f,   // 不动如山：扇形气浪横扫
                HeroId.HERO_ARTIFICER => 34f, // 暴雨梨花：连弩箭雨压制
                HeroId.HERO_DOCTOR => 28f,    // 五毒瘴雾：毒烟破甲削弱
                HeroId.HERO_SPY => 24f,       // 飞檐绝杀：钩索突进斩首
                _ => 22f
            };

            float dmg = _activeHero switch
            {
                HeroId.HERO_MASTER => 780f,
                HeroId.HERO_GENERAL => 680f,
                HeroId.HERO_ARTIFICER => 720f,
                HeroId.HERO_DOCTOR => 580f,
                HeroId.HERO_SPY => 820f,
                _ => 650f
            };

            // 飞檐绝杀或不动如山附带向前突进气势
            if (_activeHero == HeroId.HERO_SPY)
            {
                transform.position = SnapToGround(transform.position + transform.forward * 14f);
            }

            SpawnShockwaveRingVfx(transform.position + Vector3.up * 1.4f, radius, _ultMat, 0.7f);

            IReadOnlyList<SquadFormationController> targets = explicitTargets ?? FindObjectsByType<SquadFormationController>();
            int kills = 0;
            float radiusSq = radius * radius;

            for (int i = 0; i < targets.Count; i++)
            {
                SquadFormationController sq = targets[i];
                if (sq == null || sq.AliveSoldierCount <= 0 || sq.faction == SquadFaction.PlayerFrontierArmy) continue;

                Vector3 delta = sq.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= radiusSq)
                {
                    kills += sq.ApplyCombatDamage(dmg, isRangedSplash: _activeHero == HeroId.HERO_ARTIFICER);
                    sq.ApplyMoraleDamage(32f);
                }
            }

            TotalHeroKills += kills;
            return kills;
        }

        public void EnsureMountedHeroVisual()
        {
            Transform existing = transform.Find("MountedHeroVisual");
            bool wantsCustom = assetCatalog != null && assetCatalog.mountedHeroPrefab != null;

            if (existing != null)
            {
                bool isProceduralFallback = existing.Find("WeaponPivot") != null;
                if (wantsCustom && isProceduralFallback)
                {
                    if (Application.isPlaying) Destroy(existing.gameObject);
                    else DestroyImmediate(existing.gameObject);
                    _horseVisualRoot = null;
                    _weaponPivot = null;
                }
                else
                {
                    _horseVisualRoot = existing;
                    _weaponPivot = existing.Find("WeaponPivot");
                    return;
                }
            }

            // 优先使用混元3D / FBX 替换槽位
            if (wantsCustom)
            {
                GameObject custom = Instantiate(assetCatalog.mountedHeroPrefab, transform);
                custom.name = "MountedHeroVisual";
                custom.transform.localPosition = Vector3.zero;
                custom.transform.localRotation = Quaternion.identity;
                custom.transform.localScale = Vector3.one;
                _horseVisualRoot = custom.transform;
                _weaponPivot = null;
                return;
            }

            // 程序化战马 + 重甲将领 + 鎏金陌刀 + 披风战旗
            GameObject visual = new GameObject("MountedHeroVisual");
            visual.transform.SetParent(transform, false);
            _horseVisualRoot = visual.transform;

            Shader shader = Shader.Find("FrontierBastion/SongYuanStylizedLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material horseCoatMat = MakeMat(shader, new Color(0.24f, 0.14f, 0.09f));
            Material horseBardingMat = MakeMat(shader, new Color(0.18f, 0.22f, 0.28f));
            Material goldArmorMat = MakeMat(shader, new Color(0.84f, 0.66f, 0.24f));
            Material crimsonCloakMat = MakeMat(shader, new Color(0.76f, 0.14f, 0.12f));
            Material steelBladeMat = MakeMat(shader, new Color(0.86f, 0.90f, 0.94f));

            // 战马躯干、马铠、脖颈、马头与四蹄
            AddPart(visual.transform, PrimitiveType.Capsule, new Vector3(0f, 1.45f, 0f), new Vector3(1.1f, 1.55f, 1.1f), Quaternion.Euler(90f, 0f, 0f), horseCoatMat);
            AddPart(visual.transform, PrimitiveType.Cube, new Vector3(0f, 1.55f, 0.15f), new Vector3(1.18f, 0.72f, 1.75f), Quaternion.identity, horseBardingMat);
            AddPart(visual.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.2f, 1.15f), new Vector3(0.46f, 0.8f, 0.56f), Quaternion.Euler(30f, 0f, 0f), horseCoatMat);
            AddPart(visual.transform, PrimitiveType.Cube, new Vector3(0f, 2.68f, 1.58f), new Vector3(0.44f, 0.48f, 0.88f), Quaternion.Euler(22f, 0f, 0f), horseBardingMat);

            float[] legX = { -0.42f, 0.42f, -0.42f, 0.42f };
            float[] legZ = { 0.85f, 0.85f, -0.85f, -0.85f };
            for (int i = 0; i < 4; i++)
            {
                AddPart(visual.transform, PrimitiveType.Cylinder, new Vector3(legX[i], 0.72f, legZ[i]), new Vector3(0.22f, 0.72f, 0.22f), Quaternion.identity, horseCoatMat);
            }

            // 骑马重甲主将躯干、明光金盔、猩红大氅披风
            AddPart(visual.transform, PrimitiveType.Capsule, new Vector3(0f, 2.55f, -0.1f), new Vector3(0.72f, 0.78f, 0.60f), Quaternion.identity, goldArmorMat);
            AddPart(visual.transform, PrimitiveType.Sphere, new Vector3(0f, 3.45f, -0.08f), new Vector3(0.55f, 0.55f, 0.55f), Quaternion.identity, goldArmorMat);
            AddPart(visual.transform, PrimitiveType.Cube, new Vector3(0f, 2.45f, -0.58f), new Vector3(0.82f, 1.45f, 0.12f), Quaternion.Euler(16f, 0f, 0f), crimsonCloakMat);

            // 可挥舞的长柄陌刀节点
            GameObject weaponPivot = new GameObject("WeaponPivot");
            weaponPivot.transform.SetParent(visual.transform, false);
            weaponPivot.transform.localPosition = new Vector3(0.62f, 2.55f, 0.1f);
            _weaponPivot = weaponPivot.transform;

            AddPart(weaponPivot.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 1.1f), new Vector3(0.09f, 1.5f, 0.09f), Quaternion.Euler(78f, 0f, 0f), horseCoatMat);
            AddPart(weaponPivot.transform, PrimitiveType.Cube, new Vector3(0f, 0.65f, 2.75f), new Vector3(0.08f, 0.32f, 1.75f), Quaternion.Euler(-12f, 0f, 0f), steelBladeMat);
        }

        private void HandleMountedMovement(float dt)
        {
            float moveH = Input.GetAxisRaw("Horizontal");
            float moveV = Input.GetAxisRaw("Vertical");
            IsGalloping = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            Vector3 camForward = _controlCamera != null ? _controlCamera.transform.forward : transform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude < 0.001f) camForward = Vector3.forward;
            camForward.Normalize();

            Vector3 camRight = _controlCamera != null ? _controlCamera.transform.right : transform.right;
            camRight.y = 0f;
            camRight.Normalize();

            Vector3 inputDir = camForward * moveV + camRight * moveH;
            if (inputDir.sqrMagnitude > 0.01f)
            {
                inputDir.Normalize();
                float speed = IsGalloping ? gallopSpeed : walkSpeed;
                Vector3 nextPos = transform.position + inputDir * (speed * dt);
                nextPos.x = Mathf.Clamp(nextPos.x, 22f, 234f);
                nextPos.z = Mathf.Clamp(nextPos.z, 10f, 248f);
                transform.position = SnapToGround(nextPos);

                Quaternion targetRot = Quaternion.LookRotation(inputDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * turnSmoothSpeed));

                // 战马疾驰起伏节奏动画
                _gallopCycle += dt * (IsGalloping ? 16f : 10f);
                if (_horseVisualRoot != null)
                {
                    _horseVisualRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_gallopCycle)) * (IsGalloping ? 0.38f : 0.16f), 0f);
                }

                // 战马高速冲刺时具备真实铁骑践踏伤害
                if (IsGalloping && _trampleTimer <= 0f)
                {
                    _trampleTimer = 0.45f;
                    ApplyHorseTrampleDamage();
                }
            }
            else if (_horseVisualRoot != null)
            {
                _horseVisualRoot.localPosition = Vector3.Lerp(_horseVisualRoot.localPosition, Vector3.zero, dt * 8f);
            }
        }

        private void HandleCombatInput()
        {
            // 鼠标位于底部或顶部 HUD 区域时不误触发挥刀
            bool overHud = Input.mousePosition.y < 84f || Input.mousePosition.y > Screen.height - 56f;
            if (!overHud && Input.GetMouseButtonDown(0))
            {
                PerformMountedSlash();
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                PerformHeroUltimate();
            }

            if (Input.GetKeyDown(KeyCode.Space) && _dashCooldownTimer <= 0f)
            {
                PerformCavalryChargeSurge();
            }

            // 策马奔腾时开启马蹄雪尘喷射特效
            if (_hoofSnowDust != null)
            {
                var em = _hoofSnowDust.emission;
                em.rateOverTime = IsGalloping ? 42f : 0f;
            }
        }

        public void PerformCavalryChargeSurge()
        {
            _dashCooldownTimer = 3.2f;
            _swingAnimTimer = 0.36f;
            TriggerUnitAnimatorSwing(0.45f);
            Vector3 target = SnapToGround(transform.position + transform.forward * 10f);
            transform.position = target;
            SpawnShockwaveRingVfx(target + Vector3.up * 0.6f, 8.5f, _slashMat, 0.45f);
            ApplyHorseTrampleDamage();
            TacticalCameraController camCtrl = FindAnyObjectByType<TacticalCameraController>();
            camCtrl?.TriggerCameraShake(0.45f);
        }

        private void TriggerUnitAnimatorSwing(float duration)
        {
            ProceduralUnitAnimator anim = GetComponentInChildren<ProceduralUnitAnimator>(true);
            anim?.TriggerAttackSwing(duration);
        }

        private void EnsureHoofSnowDust()
        {
            if (_hoofSnowDust != null || !Application.isPlaying) return;
            GameObject dustGo = new GameObject("HoofSnowDustVfx");
            dustGo.transform.SetParent(transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.35f, -1.2f);
            _hoofSnowDust = dustGo.AddComponent<ParticleSystem>();
            var m = _hoofSnowDust.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            m.startColor = new Color(0.90f, 0.94f, 0.98f, 0.55f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 80;
            var em = _hoofSnowDust.emission;
            em.rateOverTime = 0f;
            var sh = _hoofSnowDust.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 32f;
            sh.radius = 0.65f;
            dustGo.transform.localRotation = Quaternion.Euler(-45f, 180f, 0f);
            var r = dustGo.GetComponent<ParticleSystemRenderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (r != null && s != null)
            {
                Material dm = new Material(s);
                if (dm.HasProperty("_BaseColor")) dm.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1f, 0.48f));
                if (dm.HasProperty("_Surface")) dm.SetFloat("_Surface", 1f);
                dm.renderQueue = 3000;
                r.sharedMaterial = dm;
            }
        }

        private void ApplyHorseTrampleDamage()
        {
            SquadFormationController[] squads = FindObjectsByType<SquadFormationController>();
            for (int i = 0; i < squads.Length; i++)
            {
                SquadFormationController sq = squads[i];
                if (sq == null || sq.AliveSoldierCount <= 0 || sq.faction == SquadFaction.PlayerFrontierArmy) continue;
                Vector3 d = sq.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude <= 30f)
                {
                    TotalHeroKills += sq.ApplyCombatDamage(140f, isCavalryCharge: true);
                    sq.ApplyMoraleDamage(8f);
                }
            }
        }

        private void UpdateWeaponSwingAnimation(float dt)
        {
            if (_swingAnimTimer > 0f)
            {
                _swingAnimTimer -= dt;
            }

            if (_horseVisualRoot != null)
            {
                if (_swingAnimTimer > 0f)
                {
                    // 挥刀劈砍/绝技释放时：战马微微人立前倾 + 武将侧身挥斩动势
                    float slashT = Mathf.Clamp01(_swingAnimTimer / 0.35f);
                    float lungePitch = -Mathf.Sin(slashT * Mathf.PI) * 10f;
                    float slashYaw = Mathf.Sin(slashT * Mathf.PI * 2f) * 16f;
                    _horseVisualRoot.localRotation = Quaternion.Slerp(_horseVisualRoot.localRotation, Quaternion.Euler(lungePitch, slashYaw, 0f), dt * 18f);
                }
                else
                {
                    // 策马奔腾颠簸俯仰 + 驻马微呼吸
                    float pitch = IsGalloping ? Mathf.Sin(_gallopCycle) * 5.2f : Mathf.Sin(Time.time * 2.2f) * 0.7f;
                    float roll = IsGalloping ? Mathf.Cos(_gallopCycle * 0.5f) * 2.8f : 0f;
                    _horseVisualRoot.localRotation = Quaternion.Slerp(_horseVisualRoot.localRotation, Quaternion.Euler(pitch, 0f, roll), dt * 10f);
                }
            }

            if (_weaponPivot == null) return;
            if (_swingAnimTimer > 0f)
            {
                float t = 1f - Mathf.Clamp01(_swingAnimTimer / 0.28f);
                float yaw = Mathf.Lerp(65f, -95f, t);
                _weaponPivot.localRotation = Quaternion.Euler(15f, yaw, -25f);
            }
            else
            {
                _weaponPivot.localRotation = Quaternion.Slerp(_weaponPivot.localRotation, Quaternion.identity, dt * 10f);
            }
        }

        private void SpawnSlashArcVfx(Vector3 origin, Vector3 forward, float radius, Material mat, float duration)
        {
            if (mat == null) return;
            GameObject go = new GameObject("HeroSlashArc");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = mat;
            lr.startWidth = 1.2f;
            lr.endWidth = 0.2f;
            lr.useWorldSpace = true;

            const int segs = 12;
            lr.positionCount = segs;
            Quaternion baseRot = Quaternion.LookRotation(forward);
            for (int i = 0; i < segs; i++)
            {
                float angle = Mathf.Lerp(-75f, 75f, i / (float)(segs - 1));
                Vector3 dir = baseRot * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                lr.SetPosition(i, origin + dir * (radius * 0.72f));
            }

            _activeSlashes.Add(new SlashVfx { Go = go, Line = lr, Remaining = duration, Duration = duration });
        }

        private void SpawnShockwaveRingVfx(Vector3 center, float radius, Material mat, float duration)
        {
            if (mat == null) return;
            GameObject go = new GameObject("HeroUltimateRing");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = mat;
            lr.startWidth = 1.8f;
            lr.endWidth = 1.8f;
            lr.loop = true;
            lr.useWorldSpace = true;

            const int segs = 28;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }

            _activeSlashes.Add(new SlashVfx { Go = go, Line = lr, Remaining = duration, Duration = duration });
        }

        private void UpdateSlashVfx(float dt)
        {
            for (int i = _activeSlashes.Count - 1; i >= 0; i--)
            {
                SlashVfx v = _activeSlashes[i];
                v.Remaining -= dt;
                if (v.Remaining <= 0f || v.Go == null)
                {
                    if (v.Go != null) Destroy(v.Go);
                    _activeSlashes.RemoveAt(i);
                    continue;
                }
                v.Line.widthMultiplier = v.Remaining / v.Duration;
            }
        }

        private Vector3 SnapToGround(Vector3 worldPos)
        {
            if (Physics.Raycast(worldPos + Vector3.up * 4.0f, Vector3.down, out RaycastHit hit, 14f, groundLayerMask))
            {
                worldPos.y = hit.point.y;
            }
            return worldPos;
        }

        private void EnsureMaterials()
        {
            Shader unlit = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            if (unlit != null)
            {
                _slashMat = new Material(unlit) { color = new Color(1f, 0.82f, 0.24f, 0.95f) };
                _ultMat = new Material(unlit) { color = new Color(1f, 0.36f, 0.08f, 0.92f) };
            }
        }

        private static Material MakeMat(Shader shader, Color color)
        {
            if (shader == null) return null;
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else m.color = color;
            return m;
        }

        private static void AddPart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
