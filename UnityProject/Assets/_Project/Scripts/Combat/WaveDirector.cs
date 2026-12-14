using System;
using System.Collections.Generic;
using System.IO;
using FrontierBastion.Core;
using FrontierBastion.Simulation;
using Newtonsoft.Json;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// JSON 波次配置条目 DTO（由 WaveConfigs.json 反序列化，遵循数据驱动原则）。
    /// </summary>
    public class WaveConfigData
    {
        [JsonProperty("wave_id")] public string WaveId;
        [JsonProperty("trigger_day")] public int TriggerDay;
        [JsonProperty("trigger_shichen")] public string TriggerShichen;
        [JsonProperty("title")] public string Title;
        [JsonProperty("squad_count")] public int SquadCount = 1;
        [JsonProperty("units_per_squad")] public int UnitsPerSquad = 16;
        [JsonProperty("stance")] public string Stance = "WedgeCharge";
        [JsonProperty("spawn_position")] public float[] SpawnPosition;
        [JsonProperty("target_position")] public float[] TargetPosition;
        [JsonProperty("move_speed")] public float MoveSpeed = 5.2f;
        [JsonProperty("attack_power")] public float AttackPower = 20f;
    }

    /// <summary>
    /// JSON 驱动攻城波次导演器。
    /// 监听 EventBus(OnHourTick) 在指定天数与时辰自动刷新北境铁骑波次，也支持手动召唤波次加速试玩，
    /// 并在全歼波次时广播 OnWaveClearedEvent 与 OnBattleEndedEvent（自动衔接战后叙事事件链）。
    /// </summary>
    public class WaveDirector : MonoBehaviour
    {
        public const string DefaultConfigRelativePath = "_Project/Configs/WaveConfigs.json";

        [Header("配置与引用")]
        [SerializeField] private string configRelativePath = DefaultConfigRelativePath;
        public FrontierBattlefieldController battlefieldController;
        public Transform spawnedSquadsParent;
        public VisualAssetCatalog assetCatalog;
        [SerializeField] private MonoBehaviour spatialGridComponent;

        private ISpatialGrid _spatialGrid;
        private readonly List<WaveConfigData> _waves = new List<WaveConfigData>();
        private readonly HashSet<string> _triggeredWaveIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<SquadFormationController> _activeWaveEnemies = new List<SquadFormationController>();
        private WaveConfigData _currentWave;
        private int _currentWaveInitialUnits;
        private int _spawnedWaveCount;
        private bool _initialized;

        public IReadOnlyList<WaveConfigData> LoadedWaves => _waves;
        public IReadOnlyList<SquadFormationController> ActiveWaveEnemies => _activeWaveEnemies;
        public int SpawnedWaveCount => _spawnedWaveCount;
        public string ActiveWaveTitle => _currentWave != null ? _currentWave.Title : "暂无来犯敌军";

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

        private void Update()
        {
            CheckActiveWaveCleared();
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

            if (_initialized)
            {
                return;
            }

            LoadWavesFromDefaultPath();
            _initialized = true;
        }

        public void InitializeWith(
            FrontierBattlefieldController battlefield,
            ISpatialGrid spatialGrid = null,
            string rawJson = null)
        {
            battlefieldController = battlefield;
            _spatialGrid = spatialGrid;
            if (spatialGrid is MonoBehaviour mb) spatialGridComponent = mb;

            _triggeredWaveIds.Clear();
            _activeWaveEnemies.Clear();
            _currentWave = null;
            _spawnedWaveCount = 0;

            if (!string.IsNullOrWhiteSpace(rawJson))
            {
                LoadWavesFromJson(rawJson);
            }
            else
            {
                LoadWavesFromDefaultPath();
            }

            _initialized = true;
        }

        public bool LoadWavesFromDefaultPath()
        {
            string fullPath = Path.Combine(Application.dataPath, configRelativePath);
            if (!File.Exists(fullPath))
            {
                Debug.LogWarning($"[WaveDirector] 未找到波次配置文件：{fullPath}");
                return false;
            }

            return LoadWavesFromJson(File.ReadAllText(fullPath));
        }

        public bool LoadWavesFromJson(string json)
        {
            _waves.Clear();
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            List<WaveConfigData> parsed = JsonConvert.DeserializeObject<List<WaveConfigData>>(json);
            if (parsed == null)
            {
                return false;
            }

            for (int i = 0; i < parsed.Count; i++)
            {
                if (parsed[i] != null && !string.IsNullOrEmpty(parsed[i].WaveId))
                {
                    _waves.Add(parsed[i]);
                }
            }

            return true;
        }

        /// <summary>
        /// 立即召唤下一支尚未触发的攻城波次（供 HUD 按钮或单元测试快速验证攻防闭环）。
        /// </summary>
        public bool SpawnNextWaveNow(bool spawnVisualSoldiers = true)
        {
            EnsureInitialized();
            for (int i = 0; i < _waves.Count; i++)
            {
                if (!_triggeredWaveIds.Contains(_waves[i].WaveId))
                {
                    SpawnWave(_waves[i], spawnVisualSoldiers);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 结算当前波次是否已被全歼；如已清空则广播波次清场与战后结算事件。
        /// </summary>
        public bool CheckActiveWaveCleared()
        {
            if (_currentWave == null || _activeWaveEnemies.Count == 0)
            {
                return false;
            }

            int aliveTotal = 0;
            for (int i = 0; i < _activeWaveEnemies.Count; i++)
            {
                SquadFormationController s = _activeWaveEnemies[i];
                if (s != null && s.AliveSoldierCount > 0)
                {
                    aliveTotal += s.AliveSoldierCount;
                }
            }

            if (aliveTotal > 0)
            {
                return false;
            }

            WaveConfigData cleared = _currentWave;
            int defeated = _currentWaveInitialUnits;
            _currentWave = null;
            _activeWaveEnemies.Clear();

            EventBus.Publish(new OnWaveClearedEvent(cleared.WaveId, cleared.Title, defeated));
            EventBus.Publish(new OnBattleEndedEvent(
                isVictory: true,
                friendlyCasualties: Mathf.Max(2, defeated / 10),
                enemyCasualties: defeated,
                generalCriticallyInjured: _spawnedWaveCount == 3));
            return true;
        }

        private void HandleHourTick(OnHourTick tick)
        {
            EnsureInitialized();
            for (int i = 0; i < _waves.Count; i++)
            {
                WaveConfigData wave = _waves[i];
                if (_triggeredWaveIds.Contains(wave.WaveId))
                {
                    continue;
                }

                if (tick.TotalDaysElapsed != wave.TriggerDay)
                {
                    continue;
                }

                if (Enum.TryParse(wave.TriggerShichen, ignoreCase: true, out ShichenType targetShichen) &&
                    tick.Shichen == targetShichen)
                {
                    SpawnWave(wave, spawnVisualSoldiers: Application.isPlaying);
                    break;
                }
            }
        }

        private void SpawnWave(WaveConfigData wave, bool spawnVisualSoldiers)
        {
            _triggeredWaveIds.Add(wave.WaveId);
            _currentWave = wave;
            _spawnedWaveCount++;
            _activeWaveEnemies.Clear();

            Vector3 baseSpawn = ToVector3(wave.SpawnPosition, new Vector3(128f, 0.85f, 22f));
            Vector3 targetPos = ToVector3(wave.TargetPosition, new Vector3(128f, 12.85f, 148f));
            if (!Enum.TryParse(wave.Stance, ignoreCase: true, out FormationStance stance))
            {
                stance = FormationStance.WedgeCharge;
            }

            int totalUnits = 0;
            Transform parent = spawnedSquadsParent != null ? spawnedSquadsParent : transform;

            for (int i = 0; i < Mathf.Max(1, wave.SquadCount); i++)
            {
                float lateralOffset = (i - (wave.SquadCount - 1) * 0.5f) * 14f;
                Vector3 spawnPos = baseSpawn + new Vector3(lateralOffset, 0f, 0f);

                GameObject holder = new GameObject($"EnemyWave_{wave.WaveId}_{i + 1}");
                holder.transform.SetParent(parent, false);

                GameObject anchor = new GameObject("FormationAnchor");
                anchor.transform.SetParent(holder.transform, false);
                anchor.transform.position = spawnPos;
                anchor.transform.rotation = Quaternion.LookRotation(Vector3.forward);

                SquadFormationController squad = anchor.AddComponent<SquadFormationController>();
                squad.squadName = $"{wave.Title} #{i + 1}";
                squad.faction = SquadFaction.NorthernHorde;
                squad.unitCount = Mathf.Clamp(wave.UnitsPerSquad, 12, 24);
                squad.columns = 5;
                squad.baseMoveSpeed = wave.MoveSpeed;
                squad.currentStance = stance;
                squad.assetCatalog = assetCatalog;
                squad.InjectSpatialGrid(_spatialGrid);
                squad.EnsureInitialized();

                if (spawnVisualSoldiers)
                {
                    squad.SpawnGreyboxSoldiers(new Color(0.82f, 0.18f, 0.15f));
                }

                // 若中层瓮城千斤铁闸封闭且目标在顶层，则先冲向瓮城广场受阻
                Vector3 effectiveTarget = targetPos;
                if (battlefieldController != null && battlefieldController.IsBarbicanGateClosed && targetPos.z > 148f)
                {
                    effectiveTarget = new Vector3(targetPos.x + lateralOffset * 0.5f, 12.85f, 144f);
                }

                Vector3 facing = (effectiveTarget - spawnPos);
                facing.y = 0f;
                squad.CommandMoveAndForm(effectiveTarget, facing, 5);

                _activeWaveEnemies.Add(squad);
                battlefieldController?.RegisterSquad(squad);
                totalUnits += squad.AliveSoldierCount;
            }

            _currentWaveInitialUnits = totalUnits;
            EventBus.Publish(new OnWaveSpawnedEvent(wave.WaveId, wave.Title, _spawnedWaveCount, totalUnits));
        }

        private static Vector3 ToVector3(float[] arr, Vector3 fallback)
        {
            if (arr != null && arr.Length >= 3)
            {
                return new Vector3(arr[0], arr[1], arr[2]);
            }

            return fallback;
        }
    }
}
