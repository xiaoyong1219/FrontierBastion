using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 零外部音频依赖的【朔雪孤关】程序合成边塞声景与战斗音效器（通过 EventBus 完全解耦）：
    /// 实时合成呼啸北境寒风循环环境音、敌军来袭低沉号角、齐射箭雨破空、千斤铁闸轰鸣、天工破冰爆震与城建锤击。
    /// </summary>
    public class FrontierAudioController : MonoBehaviour
    {
        [Range(0f, 1f)] public float masterVolume = 0.55f;
        [Range(0f, 1f)] public float windVolume = 0.24f;

        private AudioSource _windSource;
        private AudioSource _sfxSource;

        private AudioClip _windLoopClip;
        private AudioClip _warHornClip;
        private AudioClip _arrowWhooshClip;
        private AudioClip _gateRumbleClip;
        private AudioClip _iceShatterClip;
        private AudioClip _buildHammerClip;

        private void Awake()
        {
            _windSource = gameObject.AddComponent<AudioSource>();
            _windSource.loop = true;
            _windSource.playOnAwake = false;
            _windSource.spatialBlend = 0f;
            _windSource.volume = windVolume * masterVolume;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = masterVolume;

            SynthesizeAllClips();
        }

        private void Start()
        {
            if (_windLoopClip != null)
            {
                _windSource.clip = _windLoopClip;
                _windSource.Play();
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<OnWaveSpawnedEvent>(HandleWaveSpawned);
            EventBus.Subscribe<OnVolleyFiredEvent>(HandleVolleyFired);
            EventBus.Subscribe<OnBarbicanGateStateChanged>(HandleGateChanged);
            EventBus.Subscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
            EventBus.Subscribe<OnAncientCoreOverloaded>(HandleCoreOverloaded);
            EventBus.Subscribe<OnWorldFloatingTextEvent>(HandleFloatingAction);
            EventBus.Subscribe<OnHourTick>(HandleHourTick);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnWaveSpawnedEvent>(HandleWaveSpawned);
            EventBus.Unsubscribe<OnVolleyFiredEvent>(HandleVolleyFired);
            EventBus.Unsubscribe<OnBarbicanGateStateChanged>(HandleGateChanged);
            EventBus.Unsubscribe<OnRiverIceStateChanged>(HandleRiverIceChanged);
            EventBus.Unsubscribe<OnAncientCoreOverloaded>(HandleCoreOverloaded);
            EventBus.Unsubscribe<OnWorldFloatingTextEvent>(HandleFloatingAction);
            EventBus.Unsubscribe<OnHourTick>(HandleHourTick);
        }

        private void HandleHourTick(OnHourTick tick)
        {
            if (_windSource != null)
            {
                float winterBoost = tick.Season == SeasonType.Winter ? 1.45f : 1.0f;
                _windSource.volume = Mathf.Clamp01(windVolume * masterVolume * (0.7f + tick.WindStrength * 0.6f) * winterBoost);
                _windSource.pitch = 0.88f + tick.WindStrength * 0.25f;
            }
        }

        private void HandleWaveSpawned(OnWaveSpawnedEvent _) => PlaySfx(_warHornClip, 0.72f);
        private void HandleVolleyFired(OnVolleyFiredEvent _) => PlaySfx(_arrowWhooshClip, 0.45f);
        private void HandleGateChanged(OnBarbicanGateStateChanged _) => PlaySfx(_gateRumbleClip, 0.65f);
        private void HandleFloatingAction(OnWorldFloatingTextEvent _) => PlaySfx(_buildHammerClip, 0.42f);

        private void HandleRiverIceChanged(OnRiverIceStateChanged evt)
        {
            if (evt.IsShattered) PlaySfx(_iceShatterClip, 0.85f);
        }

        private void HandleCoreOverloaded(OnAncientCoreOverloaded _) => PlaySfx(_iceShatterClip, 0.90f);

        private void PlaySfx(AudioClip clip, float scale)
        {
            if (_sfxSource != null && clip != null)
            {
                _sfxSource.PlayOneShot(clip, scale * masterVolume);
            }
        }

        private void SynthesizeAllClips()
        {
            const int sr = 22050;
            _windLoopClip = CreateWinterWindLoop(sr, 4.0f);
            _warHornClip = CreateWarHornClip(sr, 1.9f);
            _arrowWhooshClip = CreateNoiseBurstClip(sr, 0.35f, 0.12f, 0.85f);
            _gateRumbleClip = CreateLowRumbleClip(sr, 0.85f, 68f);
            _iceShatterClip = CreateLowRumbleClip(sr, 1.35f, 48f);
            _buildHammerClip = CreateHammerThudClip(sr, 0.25f);
        }

        private static AudioClip CreateWinterWindLoop(int sampleRate, float seconds)
        {
            int len = Mathf.FloorToInt(sampleRate * seconds);
            float[] data = new float[len];
            System.Random rng = new System.Random(1086);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // 随阵风起伏的低通滤波噪声 + 远山风啸泛音
                float gust = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f);
                float cutoff = 0.035f + 0.045f * gust;
                lp1 += (white - lp1) * cutoff;
                lp2 += (lp1 - lp2) * (cutoff * 1.4f);

                float howl = Mathf.Sin(i * (2f * Mathf.PI * (165f + 35f * gust) / sampleRate)) * 0.035f * gust;
                data[i] = Mathf.Clamp((lp2 * 2.6f + howl) * gust, -0.8f, 0.8f);
            }

            // 首尾平滑交叉淡入淡出，无缝循环
            int fade = sampleRate / 10;
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = Mathf.Lerp(data[len - fade + i], data[i], w);
            }

            AudioClip clip = AudioClip.Create("SFX_WinterWindLoop", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWarHornClip(int sampleRate, float seconds)
        {
            int len = Mathf.FloorToInt(sampleRate * seconds);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 5f)) * Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((t - 0.55f) / 0.45f));
                float freq = 110f * (1f + 0.015f * Mathf.Sin(t * 16f)); // A2 苍凉边塞牛角号
                float p = i * 2f * Mathf.PI / sampleRate;
                float s = Mathf.Sin(p * freq) * 0.55f
                        + Mathf.Sin(p * freq * 1.5f) * 0.25f
                        + Mathf.Sin(p * freq * 2.0f) * 0.14f
                        + Mathf.Sin(p * freq * 3.0f) * 0.08f;
                data[i] = s * env * 0.65f;
            }
            AudioClip clip = AudioClip.Create("SFX_WarHorn", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseBurstClip(int sampleRate, float seconds, float lpStart, float lpEnd)
        {
            int len = Mathf.FloorToInt(sampleRate * seconds);
            float[] data = new float[len];
            System.Random rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.Sin(t * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * Mathf.Lerp(lpStart, lpEnd, t);
                data[i] = lp * env * 0.7f;
            }
            AudioClip clip = AudioClip.Create("SFX_ArrowWhoosh", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLowRumbleClip(int sampleRate, float seconds, float baseFreq)
        {
            int len = Mathf.FloorToInt(sampleRate * seconds);
            float[] data = new float[len];
            System.Random rng = new System.Random(99);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.Pow(1f - t, 1.4f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.08f;
                float boom = Mathf.Sin(i * 2f * Mathf.PI * Mathf.Lerp(baseFreq, baseFreq * 0.45f, t) / sampleRate);
                data[i] = Mathf.Clamp((boom * 0.65f + lp * 1.4f) * env, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create("SFX_HeavyImpact", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHammerThudClip(int sampleRate, float seconds)
        {
            int len = Mathf.FloorToInt(sampleRate * seconds);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.Exp(-t * 14f);
                float f = Mathf.Lerp(190f, 65f, t);
                data[i] = Mathf.Sin(i * 2f * Mathf.PI * f / sampleRate) * env * 0.75f;
            }
            AudioClip clip = AudioClip.Create("SFX_BuildThud", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
