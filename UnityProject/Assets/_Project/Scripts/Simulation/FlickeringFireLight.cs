using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 烽火台与取暖火盆摇曳暖光控制器：让火光在雪地、青砖和士兵铠甲上真实跳动呼吸。
    /// </summary>
    public class FlickeringFireLight : MonoBehaviour
    {
        public Light targetLight;
        public float baseIntensity = 2.6f;
        public float flickerAmplitude = 0.55f;
        public float flickerSpeed = 6.5f;

        private float _seed;

        private void Awake()
        {
            if (targetLight == null) targetLight = GetComponent<Light>();
            _seed = (transform.position.x * 0.37f + transform.position.z * 0.73f);
            if (targetLight != null && baseIntensity <= 0.01f)
            {
                baseIntensity = targetLight.intensity;
            }
        }

        private void Update()
        {
            if (targetLight == null) return;
            float t = Time.time * flickerSpeed + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 2f - 1f;
            float pulse = Mathf.Sin(t * 1.7f) * 0.35f + n * 0.65f;
            targetLight.intensity = Mathf.Max(0.4f, baseIntensity + pulse * flickerAmplitude);
        }
    }
}
