using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 关内活民夫（Peasant Workers）实体 AI 与【兵农合一】战时警钟调度系统（GDD 1.1 & 3.2）。
    /// 平时可见 12 名活民夫在关厢内自动种田割麦、水井打水、火盆加炭，玩家点击任意雪松即立刻派民夫奔赴挥斧砍树背木回仓；
    /// 敲响战时警钟后立刻弃农披甲奔赴瓮城集结！
    /// </summary>
    public class PeasantWorkerSystem : MonoBehaviour
    {
        private enum WorkerTaskType
        {
            IdlePatrol = 0,
            ChopTree = 1,
            ReturnTimber = 2,
            TendBuilding = 3,
            RallyForWar = 4
        }

        private class PeasantAgent
        {
            public Transform Root;
            public Transform VisualBody;
            public GameObject CarriedLog;
            public WorkerTaskType Task;
            public InteractableTree TargetTree;
            public CivilBuildingInstance TargetBuilding;
            public Vector3 Destination;
            public float WorkTimer;
            public float WalkCycle;
        }

        [Header("民夫调度配置")]
        public int workerCount = 12;
        public float workerSpeed = 7.2f;
        public Vector3 townDepotPosition = new Vector3(128f, 12.1f, 166f);
        public Vector3 warRallyPosition = new Vector3(128f, 12.1f, 146f);
        public LayerMask groundLayerMask = ~0;
        public CivilBuildingSimulator civilSimulator;
        public VisualAssetCatalog assetCatalog;

        private readonly List<PeasantAgent> _workers = new List<PeasantAgent>();
        private readonly Queue<InteractableTree> _pendingTrees = new Queue<InteractableTree>();
        private bool _warBellActive;
        private float _farmHarvestCooldown;

        public bool IsWarBellActive => _warBellActive;
        public int ActiveWorkerCount => _workers.Count;
        public int PendingTreeCount => _pendingTrees.Count;

        private void Start()
        {
            SpawnInitialWorkers();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_farmHarvestCooldown > 0f) _farmHarvestCooldown -= dt;

            if (Input.GetKeyDown(KeyCode.B))
            {
                ToggleWarBell();
            }

            AssignPendingTrees();
            UpdateWorkers(dt);
        }

        public void SpawnInitialWorkers()
        {
            if (_workers.Count > 0) return;

            Shader shader = Shader.Find("FrontierBastion/SongYuanStylizedLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            Material tunicMat = MakeMat(shader, new Color(0.28f, 0.24f, 0.20f));
            Material robeMat = MakeMat(shader, new Color(0.20f, 0.22f, 0.26f));
            Material hatMat = MakeMat(shader, new Color(0.46f, 0.37f, 0.24f));
            Material logMat = MakeMat(shader, new Color(0.30f, 0.20f, 0.12f));

            for (int i = 0; i < workerCount; i++)
            {
                float angle = (i / (float)workerCount) * Mathf.PI * 2f;
                Vector3 spawnPos = SnapToGround(townDepotPosition + new Vector3(Mathf.Cos(angle) * 9f, 0f, Mathf.Sin(angle) * 7f));

                GameObject go = new GameObject($"Peasant_{i + 1:D2}");
                go.transform.SetParent(transform, false);
                go.transform.position = spawnPos;

                GameObject body = new GameObject("Visual");
                body.transform.SetParent(go.transform, false);
                if (assetCatalog != null && assetCatalog.peasantWorkerPrefab != null)
                {
                    GameObject custom = Instantiate(assetCatalog.peasantWorkerPrefab, body.transform);
                    custom.name = "PeasantModel";
                }
                else
                {
                    // 宋元布衣民夫写实比例剪影（粗麻短褐 + 暗灰裤靴 + 低矮斗笠，融入雪关不再像亮黄胶囊）
                    AddPart(body.transform, PrimitiveType.Capsule, new Vector3(0f, 0.45f, 0f), new Vector3(0.34f, 0.44f, 0.30f), robeMat);
                    AddPart(body.transform, PrimitiveType.Capsule, new Vector3(0f, 1.02f, 0f), new Vector3(0.42f, 0.38f, 0.34f), tunicMat);
                    AddPart(body.transform, PrimitiveType.Sphere, new Vector3(0f, 1.48f, 0f), new Vector3(0.26f, 0.28f, 0.26f), hatMat);
                    AddPart(body.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.62f, 0f), new Vector3(0.56f, 0.05f, 0.56f), hatMat);
                }

                GameObject carriedLog = AddPart(body.transform, PrimitiveType.Cylinder, new Vector3(0.38f, 1.05f, 0.12f), new Vector3(0.22f, 0.75f, 0.22f), logMat);
                carriedLog.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                carriedLog.SetActive(false);

                _workers.Add(new PeasantAgent
                {
                    Root = go.transform,
                    VisualBody = body.transform,
                    CarriedLog = carriedLog,
                    Task = WorkerTaskType.IdlePatrol,
                    Destination = spawnPos,
                    WorkTimer = Random.Range(0.5f, 2.5f)
                });
            }
        }

        /// <summary>
        /// 玩家左键点选一棵雪松树时，立即排入伐木队列并调度最近空闲民夫跑去砍伐。
        /// </summary>
        public bool QueueTreeForChopping(InteractableTree tree)
        {
            if (tree == null || !tree.IsAvailableForChopping || tree.IsMarkedForFelling)
            {
                return false;
            }

            tree.MarkForFelling();
            _pendingTrees.Enqueue(tree);
            AssignPendingTrees();
            return true;
        }

        /// <summary>
        /// 兵农合一：敲响/解除战时警钟（全城民夫停止农作与伐木，奔赴瓮城集结协防！）。
        /// </summary>
        public void ToggleWarBell()
        {
            _warBellActive = !_warBellActive;
            if (_warBellActive)
            {
                EventBus.Publish(new ResourceDeltaCommand(ResourceType.Morale, 5, "WarBellRally"));
                EventBus.Publish(new OnWorldFloatingTextEvent(
                    warRallyPosition + Vector3.up * 6f,
                    "战时警钟敲响！民夫披甲奔赴瓮城！",
                    new Color(1f, 0.45f, 0.25f)));

                for (int i = 0; i < _workers.Count; i++)
                {
                    PeasantAgent w = _workers[i];
                    w.Task = WorkerTaskType.RallyForWar;
                    w.TargetTree = null;
                    if (w.CarriedLog != null) w.CarriedLog.SetActive(false);
                    float offsetX = (i - _workers.Count * 0.5f) * 1.6f;
                    w.Destination = SnapToGround(warRallyPosition + new Vector3(offsetX, 0f, Random.Range(-2f, 2f)));
                }
            }
            else
            {
                EventBus.Publish(new OnWorldFloatingTextEvent(
                    townDepotPosition + Vector3.up * 5f,
                    "警报解除，民夫重返耕作伐木",
                    new Color(0.55f, 0.95f, 0.65f)));

                for (int i = 0; i < _workers.Count; i++)
                {
                    _workers[i].Task = WorkerTaskType.IdlePatrol;
                    _workers[i].WorkTimer = 0.2f;
                }
            }
        }

        private void AssignPendingTrees()
        {
            if (_warBellActive || _pendingTrees.Count == 0) return;

            while (_pendingTrees.Count > 0)
            {
                InteractableTree tree = _pendingTrees.Peek();
                if (tree == null || !tree.IsAvailableForChopping)
                {
                    _pendingTrees.Dequeue();
                    continue;
                }

                PeasantAgent best = FindNearestAvailableWorker(tree.transform.position);
                if (best == null) break;

                _pendingTrees.Dequeue();
                best.Task = WorkerTaskType.ChopTree;
                best.TargetTree = tree;
                best.Destination = tree.transform.position;
                best.WorkTimer = 0.65f;
            }
        }

        private PeasantAgent FindNearestAvailableWorker(Vector3 pos)
        {
            PeasantAgent best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _workers.Count; i++)
            {
                PeasantAgent w = _workers[i];
                if (w.Task != WorkerTaskType.IdlePatrol && w.Task != WorkerTaskType.TendBuilding) continue;
                float dSq = (w.Root.position - pos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = w;
                }
            }
            return best;
        }

        private void UpdateWorkers(float dt)
        {
            for (int i = 0; i < _workers.Count; i++)
            {
                PeasantAgent w = _workers[i];
                if (w.Root == null) continue;

                Vector3 delta = w.Destination - w.Root.position;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist > 1.8f)
                {
                    Vector3 moveDir = delta.normalized;
                    Vector3 nextPos = w.Root.position + moveDir * (workerSpeed * dt);
                    w.Root.position = SnapToGround(nextPos);
                    w.Root.rotation = Quaternion.Slerp(w.Root.rotation, Quaternion.LookRotation(moveDir), dt * 10f);

                    w.WalkCycle += dt * 13f;
                    w.VisualBody.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(w.WalkCycle)) * 0.22f, 0f);
                    continue;
                }

                w.VisualBody.localPosition = Vector3.zero;
                ExecuteWorkerArrivalBehavior(w, dt);
            }
        }

        private void ExecuteWorkerArrivalBehavior(PeasantAgent w, float dt)
        {
            switch (w.Task)
            {
                case WorkerTaskType.ChopTree:
                    if (w.TargetTree == null || !w.TargetTree.IsAvailableForChopping)
                    {
                        w.Task = WorkerTaskType.IdlePatrol;
                        w.WorkTimer = 0.4f;
                        return;
                    }

                    w.WorkTimer -= dt;
                    if (w.WorkTimer <= 0f)
                    {
                        w.WorkTimer = 0.7f;
                        bool felled = w.TargetTree.ApplyAxeHit();
                        if (felled)
                        {
                            w.TargetTree = null;
                            w.Task = WorkerTaskType.ReturnTimber;
                            w.Destination = SnapToGround(townDepotPosition);
                            if (w.CarriedLog != null) w.CarriedLog.SetActive(true);
                        }
                    }
                    break;

                case WorkerTaskType.ReturnTimber:
                    if (w.CarriedLog != null) w.CarriedLog.SetActive(false);
                    w.Task = WorkerTaskType.IdlePatrol;
                    w.WorkTimer = 0.5f;
                    break;

                case WorkerTaskType.TendBuilding:
                    w.WorkTimer -= dt;
                    if (w.WorkTimer <= 0f)
                    {
                        if (w.TargetBuilding != null && w.TargetBuilding.BuildingType == CivilBuildingType.Farmland && _farmHarvestCooldown <= 0f)
                        {
                            _farmHarvestCooldown = 5.0f;
                            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wheat, 6, "PeasantHarvest"));
                            EventBus.Publish(new OnWorldFloatingTextEvent(
                                w.TargetBuilding.WorldPosition + Vector3.up * 3.5f,
                                "+6 小麦",
                                new Color(0.95f, 0.88f, 0.32f)));
                        }
                        else if (w.TargetBuilding != null && w.TargetBuilding.BuildingType == CivilBuildingType.DeepStoneWell && _farmHarvestCooldown <= 0f)
                        {
                            _farmHarvestCooldown = 5.0f;
                            EventBus.Publish(new ResourceDeltaCommand(ResourceType.Food, 4, "WellWaterSupply"));
                            EventBus.Publish(new OnWorldFloatingTextEvent(
                                w.TargetBuilding.WorldPosition + Vector3.up * 4f,
                                "汲水补给 +4粮",
                                new Color(0.32f, 0.84f, 1f)));
                        }

                        w.Task = WorkerTaskType.IdlePatrol;
                        w.WorkTimer = Random.Range(1.2f, 2.8f);
                    }
                    break;

                case WorkerTaskType.IdlePatrol:
                    w.WorkTimer -= dt;
                    if (w.WorkTimer <= 0f)
                    {
                        PickNextCivilJob(w);
                    }
                    break;

                case WorkerTaskType.RallyForWar:
                    break;
            }
        }

        private void PickNextCivilJob(PeasantAgent w)
        {
            if (civilSimulator != null && civilSimulator.Buildings.Count > 0 && Random.value < 0.72f)
            {
                CivilBuildingInstance b = civilSimulator.Buildings[Random.Range(0, civilSimulator.Buildings.Count)];
                w.Task = WorkerTaskType.TendBuilding;
                w.TargetBuilding = b;
                w.Destination = SnapToGround(b.WorldPosition + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f)));
                w.WorkTimer = Random.Range(2.5f, 4.5f);
            }
            else
            {
                w.Task = WorkerTaskType.IdlePatrol;
                w.Destination = SnapToGround(townDepotPosition + new Vector3(Random.Range(-22f, 22f), 0f, Random.Range(-10f, 12f)));
                w.WorkTimer = Random.Range(1.5f, 3.5f);
            }
        }

        private Vector3 SnapToGround(Vector3 worldPos)
        {
            if (Physics.Raycast(worldPos + Vector3.up * 25f, Vector3.down, out RaycastHit hit, 80f, groundLayerMask))
            {
                worldPos.y = hit.point.y;
            }
            return worldPos;
        }

        private static Material MakeMat(Shader shader, Color col)
        {
            if (shader == null) return null;
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else m.color = col;
            return m;
        }

        private static GameObject AddPart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
