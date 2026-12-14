using System.Collections.Generic;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// “什/队”弹簧槽位物理方阵核心控制器（升级落地 Master GDD v2.0 第 6.3 节）。
    /// 支持 12~24 名士兵编制、四大物理阵型（圆盾拒马 / 楔形凿阵 / 雁行齐射 / 疏散矢阵）、
    /// 真实高程贴地、严寒失温与取暖场交互、烧刀子烈酒免疫、士气溃败，兼容 NavMesh 与无烘焙灰盒平缓移动。
    /// </summary>
    public class SquadFormationController : MonoBehaviour
    {
        public const float FieryLiquorDurationSeconds = 90f;

        [Header("编制与阵营")]
        public string squadName = "镇北陌刀甲士队";
        public SquadFaction faction = SquadFaction.PlayerFrontierArmy;
        [Range(12, 24)] public int unitCount = 24;
        [Range(3, 12)] public int columns = 6;
        public float unitSpacing = 1.15f;
        public FormationStance currentStance = FormationStance.HoldGround;

        [Header("移动与物理弹簧阻尼")]
        public float baseMoveSpeed = 4.5f;
        public float slotSpringSpeed = 8.0f;
        public float rotationSmoothSpeed = 10.0f;
        public LayerMask groundLayerMask = ~0; // 默认支持全地形/灰盒网格贴地

        [Header("战场士气、严寒失温与战斗状态")]
        [Range(0f, 100f)] public float morale = 100f;
        [Range(0f, 100f)] public float hypothermia = 0f;
        public float healthPerSoldier = 100f;
        public bool isRouting;

        [Header("可选空间场与混元3D资产槽位注入（零单例耦合）")]
        [SerializeField] private MonoBehaviour spatialGridComponent;
        public VisualAssetCatalog assetCatalog;

        private NavMeshAgent _anchorAgent;
        private ISpatialGrid _spatialGrid;
        private readonly List<Transform> _soldierTransforms = new List<Transform>();
        private readonly List<FallenSoldierAnim> _fallenSoldiers = new List<FallenSoldierAnim>();

        private class FallenSoldierAnim
        {
            public Transform Target;
            public Quaternion StartRot;
            public Quaternion EndRot;
            public Vector3 StartPos;
            public float Elapsed;
        }
        private Vector3[] _localSlotOffsets;
        private Vector3 _targetFacingDirection = Vector3.forward;
        private Vector3 _kinematicDestination;
        private bool _hasKinematicDestination;
        private float _liquorImmunityRemaining;
        private float _liquorFatigueRemaining;
        private float _accumulatedDamageBuffer;
        private bool _initialized;

#if UNITY_6000_3_OR_NEWER
        public int SquadId => GetEntityId().GetHashCode();
#else
        public int SquadId => GetInstanceID();
#endif
        public int AliveSoldierCount { get; private set; }
        public ElevationTier CurrentElevationTier => ElevationTacticsCalculator.ClassifyElevationTier(transform.position.y);
        public bool HasFieryLiquorImmunity => _liquorImmunityRemaining > 0f;
        public bool IsFatiguedAfterLiquor => _liquorFatigueRemaining > 0f;
        public IReadOnlyList<Vector3> LocalSlotOffsets => _localSlotOffsets;
        public float CurrentMoveSpeed => ComputeEffectiveMoveSpeed();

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

        public void RegisterEventSubscriptions()
        {
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
        }

        public void UnregisterEventSubscriptions()
        {
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
        }

        public void EnsureInitialized()
        {
            if (_spatialGrid == null && spatialGridComponent is ISpatialGrid grid)
            {
                _spatialGrid = grid;
            }

            if (_anchorAgent == null)
            {
                _anchorAgent = GetComponent<NavMeshAgent>();
            }

            if (_initialized)
            {
                return;
            }

            _targetFacingDirection = transform.forward.sqrMagnitude > 0.01f ? transform.forward : Vector3.forward;
            _kinematicDestination = transform.position;
            _localSlotOffsets = new Vector3[Mathf.Max(1, unitCount)];
            AliveSoldierCount = unitCount;
            RecalculateFormationSlots(columns, GetEffectiveSpacing(currentStance));
            _initialized = true;
        }

        public void InjectSpatialGrid(ISpatialGrid spatialGrid)
        {
            _spatialGrid = spatialGrid;
            if (spatialGrid is MonoBehaviour mb)
            {
                spatialGridComponent = mb;
            }
        }

        public void RegisterSoldiers(List<Transform> soldiers)
        {
            EnsureInitialized();
            _soldierTransforms.Clear();
            if (soldiers != null)
            {
                _soldierTransforms.AddRange(soldiers);
                AliveSoldierCount = _soldierTransforms.Count;
            }
        }

        /// <summary>
        /// 生成具象化古代边军方阵士兵剪影（含战甲躯干、铁盔、盾牌/长戟兵器，及方阵中军战旗），彻底告别单调胶囊块。
        /// </summary>
        public void SpawnGreyboxSoldiers(Color uniformColor)
        {
            EnsureInitialized();
            _soldierTransforms.Clear();

            Shader shader = Shader.Find("FrontierBastion/SongYuanStylizedLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Unlit/Color");

            Material armorMat = CreateSimpleMat(shader, uniformColor);
            Material steelMat = CreateSimpleMat(shader, new Color(0.68f, 0.72f, 0.76f));
            Material darkWoodMat = CreateSimpleMat(shader, new Color(0.32f, 0.22f, 0.14f));
            Material shieldMat = CreateSimpleMat(shader, Color.Lerp(uniformColor, new Color(0.18f, 0.16f, 0.15f), 0.45f));

            // 在方阵中心竖起迎风猎猎招展的宋式布料牙旗（告别静态实心色块！）
            Transform existingBanner = transform.Find("SquadWarBanner");
            if (existingBanner == null)
            {
                GameObject bannerRoot = new GameObject("SquadWarBanner");
                bannerRoot.transform.SetParent(transform, false);
                CreateVisualPart(bannerRoot.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.3f, 0f), new Vector3(0.06f, 2.3f, 0.06f), darkWoodMat);
                CreateVisualPart(bannerRoot.transform, PrimitiveType.Sphere, new Vector3(0f, 4.65f, 0f), new Vector3(0.14f, 0.24f, 0.14f), steelMat);
                CreateWindClothBannerFlag(bannerRoot.transform, new Vector3(0f, 3.85f, 0f), uniformColor);
            }

            GameObject customSoldierPrefab = assetCatalog != null
                ? assetCatalog.GetSoldierPrefab(faction, currentStance)
                : null;

            for (int i = 0; i < unitCount; i++)
            {
                GameObject soldier;
                if (customSoldierPrefab != null)
                {
                    soldier = Instantiate(customSoldierPrefab, transform.parent);
                    soldier.name = $"Soldier_{i:D2}";
                }
                else
                {
                    soldier = new GameObject($"Soldier_{i:D2}");
                    soldier.transform.SetParent(transform.parent, worldPositionStays: true);

                    // 战甲躯干 + 铁盔 + 盾牌 + 长戟/强弩轮廓
                    CreateVisualPart(soldier.transform, PrimitiveType.Capsule, new Vector3(0f, 0.85f, 0f), new Vector3(0.55f, 0.72f, 0.48f), armorMat);
                    CreateVisualPart(soldier.transform, PrimitiveType.Sphere, new Vector3(0f, 1.68f, 0f), new Vector3(0.46f, 0.36f, 0.46f), steelMat);
                    CreateVisualPart(soldier.transform, PrimitiveType.Cube, new Vector3(-0.36f, 0.95f, 0.26f), new Vector3(0.14f, 0.95f, 0.56f), shieldMat);
                    CreateVisualPart(soldier.transform, PrimitiveType.Cylinder, new Vector3(0.34f, 1.45f, 0.18f), new Vector3(0.08f, 1.45f, 0.08f), darkWoodMat);
                }

                Vector3 slotWorld = transform.TransformPoint(_localSlotOffsets[i]);
                soldier.transform.position = SnapToGround(slotWorld);
                soldier.transform.rotation = transform.rotation;
                _soldierTransforms.Add(soldier.transform);
            }

            AliveSoldierCount = _soldierTransforms.Count;
        }

        private static void CreateWindClothBannerFlag(Transform parent, Vector3 localPos, Color factionColor)
        {
            GameObject flag = new GameObject("FlutteringBannerCloth");
            flag.transform.SetParent(parent, false);
            flag.transform.localPosition = localPos;

            Mesh mesh = new Mesh { name = "SquadWindBannerCloth" };
            const int segX = 12;
            const int segY = 5;
            const float width = 1.45f;
            const float height = 0.96f;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                float py = (v - 0.5f) * height;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    float notch = u > 0.84f ? (1f - Mathf.Abs(v - 0.5f) * 2f) * 0.22f * ((u - 0.84f) / 0.16f) : 0f;
                    verts.Add(new Vector3(0f, py, -(u - notch) * width));
                    uvs.Add(new Vector2(u, v));
                }
            }
            int stride = segX + 1;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int bl = y * stride + x;
                    tris.Add(bl); tris.Add(bl + stride); tris.Add(bl + stride + 1);
                    tris.Add(bl); tris.Add(bl + stride + 1); tris.Add(bl + 1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            flag.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = flag.AddComponent<MeshRenderer>();
            Shader clothShader = Shader.Find("FrontierBastion/WindClothBanner")
                ?? Shader.Find("FrontierBastion/SongYuanStylizedLit")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            if (clothShader != null)
            {
                Material m = new Material(clothShader);
                Texture2D emblemTex = CreateRuntimeSongBannerTex(factionColor, new Color(0.90f, 0.74f, 0.30f));
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", emblemTex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                else m.color = factionColor;
                mr.sharedMaterial = m;
            }
        }

        private static Texture2D CreateRuntimeSongBannerTex(Color primary, Color gold)
        {
            const int s = 128;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float weave = Mathf.Sin((x + y) * 1.5f) * 0.03f;
                    Color c = primary + new Color(weave, weave, weave, 0f);
                    bool border = u < 0.06f || u > 0.94f || v < 0.08f || v > 0.92f;
                    bool inner = (Mathf.Abs(u - 0.12f) < 0.02f || Mathf.Abs(u - 0.88f) < 0.02f ||
                                  Mathf.Abs(v - 0.15f) < 0.02f || Mathf.Abs(v - 0.85f) < 0.02f)
                                 && u > 0.10f && u < 0.90f && v > 0.13f && v < 0.87f;
                    float d = Mathf.Abs(u - 0.46f) * 1.45f + Mathf.Abs(v - 0.50f) * 1.15f;
                    if (border) c = Color.Lerp(primary * 0.5f, gold, 0.75f);
                    else if (inner || (d > 0.20f && d < 0.26f) || d < 0.10f) c = gold;
                    c *= Mathf.Lerp(1f, 0.84f, u * u);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Material CreateSimpleMat(Shader shader, Color col)
        {
            if (shader == null) return null;
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else m.color = col;
            return m;
        }

        private static void CreateVisualPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;

            Collider col = part.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            Renderer r = part.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
        }

        /// <summary>
        /// 《全战》式下达移动 + 自由拉宽/加厚阵线 + 指定朝向指令。
        /// </summary>
        public void CommandMoveAndForm(Vector3 targetCenter, Vector3 facingDir, int newColumns)
        {
            EnsureInitialized();
            if (isRouting)
            {
                return;
            }

            columns = Mathf.Clamp(newColumns, 3, 12);
            _targetFacingDirection = facingDir.sqrMagnitude > 0.01f ? facingDir.normalized : transform.forward;
            RecalculateFormationSlots(columns, GetEffectiveSpacing(currentStance));

            if (_anchorAgent != null && _anchorAgent.enabled && _anchorAgent.isOnNavMesh)
            {
                _anchorAgent.speed = CurrentMoveSpeed;
                _anchorAgent.SetDestination(targetCenter);
                _hasKinematicDestination = false;
            }
            else
            {
                _kinematicDestination = targetCenter;
                _hasKinematicDestination = true;
            }
        }

        /// <summary>
        /// 切换四大物理阵型，立即重算全部士兵目标弹簧槽位。
        /// </summary>
        public void SetStance(FormationStance newStance)
        {
            EnsureInitialized();
            currentStance = newStance;
            RecalculateFormationSlots(columns, GetEffectiveSpacing(newStance));

            if (_anchorAgent != null && _anchorAgent.enabled && _anchorAgent.isOnNavMesh)
            {
                _anchorAgent.speed = CurrentMoveSpeed;
            }
        }

        /// <summary>
        /// 分发烧刀子烈酒（GDD 4.1 节：90秒免疫严寒且士气锁定不溃，酒醒后进入疲惫期）。
        /// </summary>
        public void DrinkFieryLiquor()
        {
            EnsureInitialized();
            _liquorImmunityRemaining = FieryLiquorDurationSeconds;
            _liquorFatigueRemaining = 0f;
            hypothermia = Mathf.Max(0f, hypothermia - 25f);
            isRouting = false;
        }

        /// <summary>
        /// 施加战场伤害（结合阵型防御系数），按单兵血量折算减员并施加士气打击。
        /// </summary>
        public int ApplyCombatDamage(
            float rawDamage,
            bool isRangedSplash = false,
            bool isCavalryCharge = false,
            bool isFlankOrRear = false)
        {
            EnsureInitialized();
            if (AliveSoldierCount <= 0 || rawDamage <= 0f)
            {
                return 0;
            }

            StanceCombatModifiers stanceMod = ElevationTacticsCalculator.EvaluateStanceDefense(
                currentStance,
                isRangedSplash,
                isCavalryCharge,
                isFlankOrRear);

            float effectiveDamage = rawDamage * stanceMod.IncomingDamageMultiplier;
            _accumulatedDamageBuffer += effectiveDamage;

            int casualties = 0;
            while (_accumulatedDamageBuffer >= healthPerSoldier && AliveSoldierCount > 0)
            {
                _accumulatedDamageBuffer -= healthPerSoldier;
                AliveSoldierCount--;
                casualties++;

                if (AliveSoldierCount < _soldierTransforms.Count && _soldierTransforms[AliveSoldierCount] != null)
                {
                    Transform fallen = _soldierTransforms[AliveSoldierCount];
                    if (Application.isPlaying)
                    {
                        // 战死倒地动画（向后扑倒在雪地，停留 5 秒后渐退，彻底告别瞬间消失！）
                        _fallenSoldiers.Add(new FallenSoldierAnim
                        {
                            Target = fallen,
                            StartRot = fallen.rotation,
                            EndRot = fallen.rotation * Quaternion.Euler(-84f, Random.Range(-35f, 35f), Random.Range(-18f, 18f)),
                            StartPos = fallen.position,
                            Elapsed = 0f
                        });
                    }
                    else
                    {
                        fallen.gameObject.SetActive(false);
                    }
                }
            }

            if (casualties > 0)
            {
                float moraleShock = casualties * (isFlankOrRear ? 6.5f : 3.5f);
                ApplyMoraleDamage(moraleShock);
            }

            return casualties;
        }

        /// <summary>
        /// 强制全员覆灭（例如底层冰河破冰沉没地形杀）。
        /// </summary>
        public int EliminateAllSoldiers(string reason)
        {
            EnsureInitialized();
            int lost = AliveSoldierCount;
            AliveSoldierCount = 0;

            for (int i = 0; i < _soldierTransforms.Count; i++)
            {
                if (_soldierTransforms[i] != null)
                {
                    _soldierTransforms[i].gameObject.SetActive(false);
                }
            }

            ApplyMoraleDamage(100f);
            return lost;
        }

        public void TriggerSoldiersAttackMotion(float duration = 0.45f)
        {
            int count = Mathf.Min(AliveSoldierCount, _soldierTransforms.Count);
            for (int i = 0; i < count; i++)
            {
                if (_soldierTransforms[i] == null) continue;
                ProceduralUnitAnimator anim = _soldierTransforms[i].GetComponent<ProceduralUnitAnimator>();
                if (anim != null) anim.TriggerAttackSwing(duration);
            }
        }

        public void ApplyMoraleDamage(float amount)
        {
            EnsureInitialized();
            if (isRouting || amount <= 0f)
            {
                return;
            }

            // 烧刀子烈酒生效期间士气锁定不溃
            if (HasFieryLiquorImmunity)
            {
                morale = Mathf.Max(20f, morale - amount * 0.25f);
                return;
            }

            morale = Mathf.Clamp(morale - amount, 0f, 100f);
            if (morale <= 0f)
            {
                isRouting = true;
                if (_anchorAgent != null && _anchorAgent.enabled && _anchorAgent.isOnNavMesh)
                {
                    _anchorAgent.speed = CurrentMoveSpeed;
                }

                EventBus.Publish(new OnSquadRoutedEvent(SquadId, squadName, faction));
            }
        }

        /// <summary>
        /// 供单元测试与 Update 共用的帧推进接口。
        /// </summary>
        public void StepSimulation(float deltaTime)
        {
            EnsureInitialized();
            if (deltaTime <= 0f)
            {
                return;
            }

            UpdateLiquorTimers(deltaTime);
            UpdateKinematicAnchorMovement(deltaTime);
            UpdateAnchorRotation(deltaTime);
            UpdateSoldierSpringPositions(deltaTime);
        }

        private void Update()
        {
            StepSimulation(Time.deltaTime);
        }

        private void RecalculateFormationSlots(int cols, float spacing)
        {
            if (_localSlotOffsets == null || _localSlotOffsets.Length != unitCount)
            {
                _localSlotOffsets = new Vector3[Mathf.Max(1, unitCount)];
            }

            cols = Mathf.Clamp(cols, 1, unitCount);
            int rows = Mathf.CeilToInt((float)unitCount / cols);

            for (int i = 0; i < unitCount; i++)
            {
                int r = i / cols;
                int c = i % cols;
                float offsetX = (c - (cols - 1) * 0.5f) * spacing;
                float offsetZ = ((rows - 1) * 0.5f - r) * spacing;

                if (currentStance == FormationStance.WedgeCharge)
                {
                    // 楔形凿阵：中锋突出、两翼后掠成尖锥
                    offsetZ -= Mathf.Abs(offsetX) * 0.65f;
                }

                _localSlotOffsets[i] = new Vector3(offsetX, 0f, offsetZ);
            }
        }

        private float GetEffectiveSpacing(FormationStance stance)
        {
            return stance switch
            {
                FormationStance.Loose => unitSpacing * 1.6f,
                FormationStance.HoldGround => unitSpacing * 0.9f,
                _ => unitSpacing
            };
        }

        private float ComputeEffectiveMoveSpeed()
        {
            float speed = currentStance switch
            {
                FormationStance.HoldGround => baseMoveSpeed * 0.55f,
                FormationStance.WedgeCharge => baseMoveSpeed * 1.45f,
                FormationStance.Loose => baseMoveSpeed * 1.10f,
                _ => baseMoveSpeed
            };

            if (hypothermia >= 50f) speed *= 0.75f;
            if (IsFatiguedAfterLiquor) speed *= 0.80f;
            if (isRouting) speed *= 1.35f;
            return speed;
        }

        private void UpdateLiquorTimers(float deltaTime)
        {
            if (_liquorImmunityRemaining > 0f)
            {
                _liquorImmunityRemaining -= deltaTime;
                if (_liquorImmunityRemaining <= 0f)
                {
                    _liquorImmunityRemaining = 0f;
                    _liquorFatigueRemaining = 60f; // 酒醒后进入 60 秒疲惫期
                }
            }
            else if (_liquorFatigueRemaining > 0f)
            {
                _liquorFatigueRemaining = Mathf.Max(0f, _liquorFatigueRemaining - deltaTime);
            }
        }

        private void UpdateKinematicAnchorMovement(float deltaTime)
        {
            if (!_hasKinematicDestination)
            {
                return;
            }

            Vector3 currentPos = transform.position;
            Vector3 flatDelta = new Vector3(_kinematicDestination.x - currentPos.x, 0f, _kinematicDestination.z - currentPos.z);
            float dist = flatDelta.magnitude;

            if (dist <= 0.15f)
            {
                _hasKinematicDestination = false;
                return;
            }

            Vector3 step = flatDelta.normalized * Mathf.Min(dist, CurrentMoveSpeed * deltaTime);
            Vector3 nextPos = currentPos + step;
            transform.position = SnapToGround(nextPos);
        }

        private void UpdateAnchorRotation(float deltaTime)
        {
            Vector3 moveDir = Vector3.zero;
            if (_anchorAgent != null && _anchorAgent.enabled && _anchorAgent.isOnNavMesh && _anchorAgent.velocity.sqrMagnitude > 0.2f)
            {
                moveDir = _anchorAgent.velocity;
            }
            else if (_hasKinematicDestination)
            {
                moveDir = _kinematicDestination - transform.position;
            }

            moveDir.y = 0f;
            if (moveDir.sqrMagnitude > 0.04f)
            {
                Quaternion moveRot = Quaternion.LookRotation(moveDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, moveRot, deltaTime * rotationSmoothSpeed);
            }
            else if (_targetFacingDirection.sqrMagnitude > 0.01f)
            {
                Vector3 flatFacing = new Vector3(_targetFacingDirection.x, 0f, _targetFacingDirection.z);
                if (flatFacing.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(flatFacing.normalized);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, deltaTime * rotationSmoothSpeed);
                }
            }
        }

        private void UpdateSoldierSpringPositions(float deltaTime)
        {
            // 仅驱动仍存活的士兵（[0 .. AliveSoldierCount-1]），阵亡士兵交由倒地动画接管
            int count = Mathf.Min(AliveSoldierCount, Mathf.Min(_soldierTransforms.Count, _localSlotOffsets.Length));
            float posLerp = Mathf.Clamp01(deltaTime * slotSpringSpeed);
            float rotLerp = Mathf.Clamp01(deltaTime * rotationSmoothSpeed);

            for (int i = 0; i < count; i++)
            {
                Transform soldier = _soldierTransforms[i];
                if (soldier == null || !soldier.gameObject.activeSelf)
                {
                    continue;
                }

                Vector3 desiredWorldPos = SnapToGround(transform.TransformPoint(_localSlotOffsets[i]));
                float distToSlot = Vector3.Distance(soldier.position, desiredWorldPos);
                Vector3 nextPos = Vector3.Lerp(soldier.position, desiredWorldPos, posLerp);

                // 行军踏步节律起伏 + 阵前待机微呼吸，让方阵更有活人动态感
                float phase = Time.time * (distToSlot > 0.25f ? 9.5f : 2.1f) + i * 0.73f;
                float bobHeight = distToSlot > 0.25f ? Mathf.Abs(Mathf.Sin(phase)) * 0.12f : Mathf.Sin(phase) * 0.015f;
                nextPos.y = desiredWorldPos.y + bobHeight;
                soldier.position = nextPos;

                float leanPitch = distToSlot > 0.25f ? Mathf.Sin(phase) * 4.5f : 0f;
                Quaternion targetRot = transform.rotation * Quaternion.Euler(leanPitch, 0f, 0f);
                soldier.rotation = Quaternion.Slerp(soldier.rotation, targetRot, rotLerp);
            }

            // 更新阵亡士兵倒地动画
            for (int f = _fallenSoldiers.Count - 1; f >= 0; f--)
            {
                FallenSoldierAnim anim = _fallenSoldiers[f];
                if (anim.Target == null)
                {
                    _fallenSoldiers.RemoveAt(f);
                    continue;
                }

                anim.Elapsed += deltaTime;
                float fallT = Mathf.Clamp01(anim.Elapsed / 0.55f);
                float easeOut = 1f - (1f - fallT) * (1f - fallT);
                anim.Target.rotation = Quaternion.Slerp(anim.StartRot, anim.EndRot, easeOut);
                anim.Target.position = anim.StartPos + Vector3.up * (0.22f * easeOut);

                if (anim.Elapsed > 5.5f)
                {
                    anim.Target.gameObject.SetActive(false);
                    _fallenSoldiers.RemoveAt(f);
                }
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

        /// <summary>
        /// 每时辰响应环境严寒与 128x128 取暖热力层（GDD 4.1 节：-18°C 寒夜离火盆过远累积失温）。
        /// </summary>
        private void HandleHourTick(OnHourTick tick)
        {
            if (AliveSoldierCount <= 0)
            {
                return;
            }

            if (HasFieryLiquorImmunity)
            {
                return;
            }

            float localWarmth = _spatialGrid != null
                ? _spatialGrid.GetValue(GridLayerType.WarmthCoverage, transform.position)
                : 0f;

            // 局部体感温度 = 环境温度 + 火盆/建筑取暖层修正
            float effectiveTemp = tick.AmbientTemperatureCelsius + Mathf.Max(0f, localWarmth);

            if (effectiveTemp <= WorldTimeManager.SevereColdTempCelsius)
            {
                hypothermia = Mathf.Clamp(hypothermia + 14f, 0f, 100f);
                if (hypothermia >= 40f)
                {
                    ApplyMoraleDamage(8f);
                }
            }
            else if (effectiveTemp >= 0f || localWarmth >= 12f)
            {
                // 靠近篝火/火盆或回暖时快速恢复失温
                hypothermia = Mathf.Clamp(hypothermia - 18f, 0f, 100f);
            }
        }
    }
}
