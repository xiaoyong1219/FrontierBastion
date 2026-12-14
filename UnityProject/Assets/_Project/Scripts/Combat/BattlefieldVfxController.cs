using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 战场程序化特效控制器（零外部贴图依赖）：
    /// 1. 抛物线箭雨光轨（从顶层绝壁俯射谷底）
    /// 2. 天工核心过载冲击波与冰河破冰爆裂光柱
    /// 3. 跟随 EventBus(OnHourTick) 风向与温度实时变化的朔北漫天风雪粒子
    /// </summary>
    public class BattlefieldVfxController : MonoBehaviour
    {
        private class ActiveArcTrail
        {
            public GameObject Go;
            public LineRenderer Line;
            public float RemainingTime;
            public float TotalTime;
        }

        private class ActiveBlastRing
        {
            public GameObject Go;
            public Renderer Renderer;
            public float RemainingTime;
            public float TotalTime;
            public float MaxRadius;
        }

        private readonly List<ActiveArcTrail> _arcs = new List<ActiveArcTrail>();
        private readonly List<ActiveBlastRing> _blasts = new List<ActiveBlastRing>();
        private ParticleSystem _snowParticles;
        private ParticleSystem _groundDriftParticles;
        private Texture2D _softSnowSprite;
        private Material _snowParticleMat;
        private Material _arrowMat;
        private Material _coreGoldMat;
        private Material _iceBlastMat;

        private void Awake()
        {
            InitializeSharedMaterials();
            CreateSnowParticleSystem();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<OnVolleyFiredEvent>(HandleVolleyFired);
            EventBus.Subscribe<OnAncientCoreOverloaded>(HandleCoreOverloaded);
            EventBus.Subscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnVolleyFiredEvent>(HandleVolleyFired);
            EventBus.Unsubscribe<OnAncientCoreOverloaded>(HandleCoreOverloaded);
            EventBus.Unsubscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateArcs(dt);
            UpdateBlasts(dt);

            // 让近景细腻湍流雪花始终紧随主相机，确保任何视角拉近拉远都能看到真实自然飘落的粉雪！
            if (_snowParticles != null && Camera.main != null)
            {
                Vector3 camPos = Camera.main.transform.position;
                _snowParticles.transform.position = new Vector3(camPos.x, camPos.y + 12f, camPos.z);
            }
        }

        private void OnDestroy()
        {
            if (_arrowMat != null) Destroy(_arrowMat);
            if (_coreGoldMat != null) Destroy(_coreGoldMat);
            if (_iceBlastMat != null) Destroy(_iceBlastMat);
            if (_snowParticleMat != null) Destroy(_snowParticleMat);
            if (_softSnowSprite != null) Destroy(_softSnowSprite);
        }

        private void HandleVolleyFired(OnVolleyFiredEvent evt)
        {
            int count = Mathf.Clamp(evt.ArrowCount, 2, 10);
            for (int i = 0; i < count; i++)
            {
                Vector3 jitterStart = new Vector3(Random.Range(-5f, 5f), Random.Range(0.5f, 2f), Random.Range(-2f, 2f));
                Vector3 jitterEnd = new Vector3(Random.Range(-6f, 6f), 0.5f, Random.Range(-6f, 6f));
                SpawnParabolicArc(
                    evt.FromPosition + jitterStart,
                    evt.ToPosition + jitterEnd,
                    evt.IsOverloadCoreShot ? _coreGoldMat : _arrowMat,
                    evt.IsOverloadCoreShot ? 0.55f : 0.28f,
                    evt.IsOverloadCoreShot ? 0.85f : 0.48f);
            }
        }

        private void HandleCoreOverloaded(OnAncientCoreOverloaded evt)
        {
            if (evt.Ability == AncientCoreAbilityType.DetonateRiverIceMines)
            {
                SpawnBlastRing(new Vector3(128f, 1.5f, 60f), 42f, _iceBlastMat, 1.4f);
            }
            else
            {
                SpawnBlastRing(new Vector3(128f, 13f, 120f), 50f, _coreGoldMat, 1.2f);
                // 同步发射一波金色天工超载齐射箭雨
                for (int i = 0; i < 12; i++)
                {
                    Vector3 from = new Vector3(105f + i * 4f, 30f, 228f);
                    Vector3 to = new Vector3(110f + Random.Range(0f, 36f), 1f, 60f + Random.Range(-12f, 65f));
                    SpawnParabolicArc(from, to, _coreGoldMat, 0.5f, 0.9f);
                }
            }
        }

        private void HandleRiverIceChanged(OnRiverIceStateChanged evt)
        {
            if (evt.IsShattered)
            {
                SpawnBlastRing(new Vector3(128f, 1f, 60f), 38f, _iceBlastMat, 1.1f);
            }
        }

        private void HandleHourTick(OnHourTick tick)
        {
            if (_snowParticles == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = _snowParticles.emission;
            ParticleSystem.VelocityOverLifetimeModule vel = _snowParticles.velocityOverLifetime;
            vel.enabled = true;

            // 冬季或零下寒潮降下漫天细腻粉雪，金秋/暖春晴日保持通透清朗山谷视野
            float rate = tick.Season == SeasonType.Winter
                ? 360f
                : (tick.AmbientTemperatureCelsius <= 0f ? 220f : 20f);
            emission.rateOverTime = rate;

            float windScale = 3.2f + tick.WindStrength * 6.5f;
            vel.x = new ParticleSystem.MinMaxCurve(tick.WindDirection.x * windScale);
            vel.z = new ParticleSystem.MinMaxCurve(tick.WindDirection.y * windScale);
            vel.y = new ParticleSystem.MinMaxCurve(-2.8f, -4.8f);
        }

        private void SpawnParabolicArc(Vector3 from, Vector3 to, Material mat, float width, float duration)
        {
            GameObject go = new GameObject("VFX_ArrowArc");
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = mat;
            lr.startWidth = width;
            lr.endWidth = width * 0.25f;
            lr.useWorldSpace = true;

            const int segments = 14;
            lr.positionCount = segments;
            float peakBoost = Mathf.Clamp(Vector3.Distance(from, to) * 0.16f, 6f, 24f);

            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)(segments - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y += Mathf.Sin(t * Mathf.PI) * peakBoost;
                lr.SetPosition(i, p);
            }

            _arcs.Add(new ActiveArcTrail
            {
                Go = go,
                Line = lr,
                RemainingTime = duration,
                TotalTime = duration
            });
        }

        private void SpawnBlastRing(Vector3 center, float maxRadius, Material mat, float duration)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "VFX_CoreBlast";
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(4f, 0.35f, 4f);

            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = mat;

            _blasts.Add(new ActiveBlastRing
            {
                Go = go,
                Renderer = rend,
                RemainingTime = duration,
                TotalTime = duration,
                MaxRadius = maxRadius
            });
        }

        private void UpdateArcs(float dt)
        {
            for (int i = _arcs.Count - 1; i >= 0; i--)
            {
                ActiveArcTrail arc = _arcs[i];
                arc.RemainingTime -= dt;
                if (arc.RemainingTime <= 0f || arc.Go == null)
                {
                    if (arc.Go != null) Destroy(arc.Go);
                    _arcs.RemoveAt(i);
                    continue;
                }

                float ratio = arc.RemainingTime / arc.TotalTime;
                arc.Line.widthMultiplier = ratio;
            }
        }

        private void UpdateBlasts(float dt)
        {
            for (int i = _blasts.Count - 1; i >= 0; i--)
            {
                ActiveBlastRing blast = _blasts[i];
                blast.RemainingTime -= dt;
                if (blast.RemainingTime <= 0f || blast.Go == null)
                {
                    if (blast.Go != null) Destroy(blast.Go);
                    _blasts.RemoveAt(i);
                    continue;
                }

                float progress = 1f - (blast.RemainingTime / blast.TotalTime);
                float diameter = Mathf.Lerp(4f, blast.MaxRadius * 2f, progress);
                blast.Go.transform.localScale = new Vector3(diameter, Mathf.Lerp(1.6f, 0.1f, progress), diameter);
            }
        }

        private void CreateSnowParticleSystem()
        {
            // 使用专用真透明柔羽冰晶 Shader（FrontierBastion/RealisticSnowflake），彻底告别不透明大白点！
            Shader snowShader = Shader.Find("FrontierBastion/RealisticSnowflake")
                ?? Shader.Find("Sprites/Default");
            if (snowShader != null)
            {
                _snowParticleMat = new Material(snowShader);
            }

            // 第一层：紧随相机的细腻自然湍流粉雪（4.5~11cm 真雪花尺寸 + 3D NoiseModule 涡流旋舞！）
            GameObject snowGo = new GameObject("VFX_FrontierSnow");
            snowGo.transform.SetParent(transform, false);
            snowGo.transform.position = new Vector3(128f, 34f, 148f);

            _snowParticles = snowGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _snowParticles.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.145f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.97f, 1.0f, 0.42f),
                new Color(1.0f, 0.99f, 0.98f, 0.80f));
            main.maxParticles = 3200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = _snowParticles.emission;
            emission.rateOverTime = 24f;

            ParticleSystem.ShapeModule shape = _snowParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(52f, 16f, 52f);

            ParticleSystem.VelocityOverLifetimeModule vel = _snowParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-2.2f, -4.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-2.6f, -4.6f);
            vel.z = new ParticleSystem.MinMaxCurve(-1.4f, -3.2f);

            // 关键！启用 3D 湍流噪波，让每片雪花随阵风盘旋飞舞而不是笔直下落！
            ParticleSystem.NoiseModule noise = _snowParticles.noise;
            noise.enabled = true;
            noise.strength = 2.1f;
            noise.frequency = 0.55f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.octaveCount = 2;

            var rend = snowGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null && _snowParticleMat != null) rend.sharedMaterial = _snowParticleMat;

            // 第二层：贴地掠过的超柔薄吹雪雾（Spindrift）
            GameObject driftGo = new GameObject("VFX_GroundSnowDrift");
            driftGo.transform.SetParent(transform, false);
            driftGo.transform.position = new Vector3(128f, 15f, 145f);
            _groundDriftParticles = driftGo.AddComponent<ParticleSystem>();
            var dm = _groundDriftParticles.main;
            dm.loop = true;
            dm.prewarm = true;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 10.5f);
            dm.startSize = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            dm.startColor = new Color(0.92f, 0.95f, 0.99f, 0.085f);
            dm.maxParticles = 140;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            var de = _groundDriftParticles.emission;
            de.rateOverTime = 5f;
            var ds = _groundDriftParticles.shape;
            ds.shapeType = ParticleSystemShapeType.Box;
            ds.scale = new Vector3(120f, 10f, 150f);
            driftGo.transform.rotation = Quaternion.Euler(0f, 78f, 0f);
            var dn = _groundDriftParticles.noise;
            dn.enabled = true;
            dn.strength = 1.2f;
            dn.frequency = 0.3f;
            var dr = driftGo.GetComponent<ParticleSystemRenderer>();
            if (dr != null && _snowParticleMat != null) dr.sharedMaterial = _snowParticleMat;
        }

        private static Texture2D CreateSoftCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void InitializeSharedMaterials()
        {
            Shader unlit = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");

            _arrowMat = new Material(unlit) { color = new Color(1f, 0.78f, 0.28f, 0.95f) };
            _coreGoldMat = new Material(unlit) { color = new Color(1f, 0.52f, 0.08f, 0.95f) };
            _iceBlastMat = new Material(unlit) { color = new Color(0.25f, 0.85f, 1f, 0.85f) };
        }
    }
}
