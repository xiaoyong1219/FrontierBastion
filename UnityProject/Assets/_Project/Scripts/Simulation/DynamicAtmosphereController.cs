using FrontierBastion.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace FrontierBastion.Simulation
{
    public enum AtmospherePreset
    {
        DynamicFromWorldTime = 0,
        Dawn = 1,
        Noon = 2,
        Sunset = 3,
        WinterNight = 4
    }

    /// <summary>
    /// 十二时辰实拍 4K HDRI 全景天空盒与环境反射控制器（零单例，通过 EventBus 订阅 OnHourTick）：
    /// 优先使用 4 张 PolyHaven CC0 实拍纯净天空 HDRI（黎明/正午/残阳/寒夜）渲染真云彩真夕阳，
    /// 并同步刷新 DynamicGI 环境反射贴图，让河水与士兵盔甲实时倒映真实天光云影！
    /// </summary>
    public class DynamicAtmosphereController : MonoBehaviour
    {
        public Light sunLight;
        public Material skyboxMaterial;

        [Header("实拍 4K/2K PureSky HDRI 天空贴图（优先于程序天空）")]
        public Texture2D hdriDawn;
        public Texture2D hdriNoon;
        public Texture2D hdriSunset;
        public Texture2D hdriNight;

        public AtmospherePreset activePreset = AtmospherePreset.Noon;
        public float transitionSpeed = 2.4f;

        private float _targetTimeOfDay01 = 0.48f;
        private float _currentTimeOfDay01 = 0.48f;
        private Texture2D _activeHdriTex;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropExposure = Shader.PropertyToID("_Exposure");
        private static readonly int PropRotation = Shader.PropertyToID("_Rotation");
        private static readonly int PropTint = Shader.PropertyToID("_Tint");

        private void OnEnable()
        {
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
        }

        private void Start()
        {
            if (sunLight == null)
            {
                Light[] lights = FindObjectsByType<Light>();
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        sunLight = lights[i];
                        break;
                    }
                }
            }

            if (skyboxMaterial != null)
            {
                RenderSettings.skybox = skyboxMaterial;
            }

            ApplyPresetImmediate(activePreset);
        }

        private void Update()
        {
            if (Mathf.Abs(_currentTimeOfDay01 - _targetTimeOfDay01) > 0.0005f)
            {
                _currentTimeOfDay01 = Mathf.Lerp(_currentTimeOfDay01, _targetTimeOfDay01, Time.unscaledDeltaTime * transitionSpeed);
                ApplyAtmosphereAtTime(_currentTimeOfDay01);
            }
        }

        public void SetPreset(AtmospherePreset preset)
        {
            activePreset = preset;
            _targetTimeOfDay01 = PresetToNormalizedTime(preset);
            ApplyAtmosphereAtTime(_targetTimeOfDay01);
            _currentTimeOfDay01 = _targetTimeOfDay01;
        }

        public void ApplyPresetImmediate(AtmospherePreset preset)
        {
            activePreset = preset;
            _targetTimeOfDay01 = PresetToNormalizedTime(preset);
            _currentTimeOfDay01 = _targetTimeOfDay01;
            ApplyAtmosphereAtTime(_currentTimeOfDay01);
        }

        private void HandleHourTick(OnHourTick tick)
        {
            if (activePreset != AtmospherePreset.DynamicFromWorldTime)
            {
                return;
            }

            _targetTimeOfDay01 = ((int)tick.Shichen + 0.5f) / 12f;
        }

        private static float PresetToNormalizedTime(AtmospherePreset preset)
        {
            return preset switch
            {
                AtmospherePreset.Dawn => 0.27f,
                AtmospherePreset.Noon => 0.50f,
                AtmospherePreset.Sunset => 0.74f,
                AtmospherePreset.WinterNight => 0.06f,
                _ => 0.74f
            };
        }

        public void ApplyAtmosphereAtTime(float t01)
        {
            t01 = Mathf.Repeat(t01, 1f);

            float sunAngleRad = (t01 - 0.25f) * Mathf.PI * 2f;
            float elevationDeg = Mathf.Sin(sunAngleRad) * 46f;
            float azimuthDeg = Mathf.Lerp(115f, -32f, Mathf.Clamp01((t01 - 0.20f) / 0.58f));

            bool isNight = elevationDeg < 2f;
            bool isDawn = !isNight && t01 < 0.36f;
            bool isSunset = !isNight && t01 > 0.64f;

            float lightPitch = isNight ? 28f : Mathf.Max(14f, elevationDeg);
            float lightYaw = isNight ? -55f : azimuthDeg;

            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(lightPitch, lightYaw, 0f);
                if (isNight)
                {
                    sunLight.color = new Color(0.48f, 0.65f, 0.95f);
                    sunLight.intensity = 0.72f;
                    sunLight.shadowStrength = 0.68f;
                }
                else if (isSunset)
                {
                    sunLight.color = new Color(1.0f, 0.72f, 0.44f);
                    sunLight.intensity = 1.75f;
                    sunLight.shadowStrength = 0.88f;
                }
                else if (isDawn)
                {
                    sunLight.color = new Color(0.98f, 0.82f, 0.70f);
                    sunLight.intensity = 1.45f;
                    sunLight.shadowStrength = 0.84f;
                }
                else
                {
                    // 金秋正午晴朗山谷暖阳（精准对标设计图一：通透暖白日光 + 清新远山薄雾！）
                    sunLight.color = new Color(1.0f, 0.95f, 0.86f);
                    sunLight.intensity = 1.72f;
                    sunLight.shadowStrength = 0.82f;
                }
            }

            // 驱动 4K/2K 实拍 PureSky 全景 HDRI 天空盒与真实环境反射
            Material sky = skyboxMaterial != null ? skyboxMaterial : RenderSettings.skybox;
            Texture2D targetHdri = isNight ? hdriNight : (isSunset ? hdriSunset : (isDawn ? hdriDawn : hdriNoon));
            if (sky != null && targetHdri != null && sky.HasProperty(PropMainTex))
            {
                sky.SetTexture(PropMainTex, targetHdri);
                if (sky.HasProperty(PropExposure)) sky.SetFloat(PropExposure, isNight ? 0.48f : (isSunset ? 0.66f : 0.88f));
                if (sky.HasProperty(PropRotation)) sky.SetFloat(PropRotation, isSunset ? 315f : (isDawn ? 120f : 195f));
                if (sky.HasProperty(PropTint)) sky.SetColor(PropTint, isNight ? new Color(0.45f, 0.50f, 0.58f, 1f) : new Color(0.54f, 0.56f, 0.58f, 1f));

                if (_activeHdriTex != targetHdri)
                {
                    _activeHdriTex = targetHdri;
                    RenderSettings.skybox = sky;
                    RenderSettings.ambientMode = AmbientMode.Skybox;
                    RenderSettings.ambientIntensity = isNight ? 0.50f : (isSunset ? 0.68f : 0.82f);
                    RenderSettings.reflectionIntensity = isNight ? 0.65f : 0.95f;
                    DynamicGI.UpdateEnvironment();
                }
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = isNight ? new Color(0.14f, 0.20f, 0.34f) : new Color(0.56f, 0.68f, 0.82f);
                RenderSettings.ambientEquatorColor = isNight ? new Color(0.10f, 0.14f, 0.22f) : new Color(0.62f, 0.58f, 0.50f);
                RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.18f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isNight
                ? new Color(0.08f, 0.12f, 0.20f)
                : (isSunset ? new Color(0.54f, 0.42f, 0.40f) : new Color(0.68f, 0.74f, 0.80f));
            RenderSettings.fogDensity = isNight ? 0.0020f : (isSunset ? 0.0014f : 0.0011f);
        }
    }
}
