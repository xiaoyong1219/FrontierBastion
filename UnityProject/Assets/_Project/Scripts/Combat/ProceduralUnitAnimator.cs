using UnityEngine;

namespace FrontierBastion.Combat
{
    /// <summary>
    /// 零 GC 的 GPU 运动学角色动作驱动器（搭配 FrontierBastion/AnimatedUnitPBR.shader）：
    /// 根据单位实际世界位移速度、战斗攻击事件与随机相位，实时通过 MaterialPropertyBlock 驱动：
    /// - 骑兵/主将四条马腿奔腾、马颈点头、红披风与马尾寒风飘动、挥刀转身斩击；
    /// - 步兵/强弩兵双腿迈步、持刀举盾双臂摆动、待机呼吸与转头警戒、交战挥斩！
    /// </summary>
    public class ProceduralUnitAnimator : MonoBehaviour
    {
        public bool isMounted;
        public float unitHeight = 2.0f;
        public float maxRunSpeed = 12.0f;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private Vector3 _lastWorldPos;
        private float _smoothedMove01;
        private float _attackTimer;
        private float _attackDuration = 0.45f;
        private float _phaseSeed;
        private bool _initialized;

        private static readonly int PropUnitKind = Shader.PropertyToID("_UnitKind");
        private static readonly int PropUnitHeight = Shader.PropertyToID("_UnitHeight");
        private static readonly int PropMoveSpeed = Shader.PropertyToID("_MoveSpeed");
        private static readonly int PropAttackPulse = Shader.PropertyToID("_AttackPulse");
        private static readonly int PropAnimPhase = Shader.PropertyToID("_AnimPhase");

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            _lastWorldPos = transform.position;
        }

        private void InitializeIfNeeded()
        {
            if (_initialized) return;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _lastWorldPos = transform.position;
            _phaseSeed = (transform.position.x * 1.37f + transform.position.z * 2.13f) % 62.8f;
            _initialized = true;
            PushProperties(0f, 0f);
        }

        public void TriggerAttackSwing(float duration = 0.45f)
        {
            _attackDuration = Mathf.Max(0.2f, duration);
            _attackTimer = _attackDuration;
        }

        private void Update()
        {
            if (!_initialized) InitializeIfNeeded();
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            Vector3 curPos = transform.position;
            Vector3 delta = curPos - _lastWorldPos;
            delta.y = 0f;
            _lastWorldPos = curPos;

            float speed = delta.magnitude / dt;
            float targetMove01 = Mathf.Clamp(speed / Mathf.Max(1.0f, maxRunSpeed), 0f, 1.35f);
            _smoothedMove01 = Mathf.Lerp(_smoothedMove01, targetMove01, Mathf.Clamp01(dt * 8.5f));

            float attackPulse = 0f;
            if (_attackTimer > 0f)
            {
                _attackTimer = Mathf.Max(0f, _attackTimer - dt);
                attackPulse = 1f - (_attackTimer / _attackDuration);
            }

            PushProperties(_smoothedMove01, attackPulse);
        }

        private void PushProperties(float move01, float attackPulse)
        {
            if (_renderers == null || _mpb == null) return;
            _mpb.SetFloat(PropUnitKind, isMounted ? 1f : 0f);
            _mpb.SetFloat(PropUnitHeight, unitHeight);
            _mpb.SetFloat(PropMoveSpeed, move01);
            _mpb.SetFloat(PropAttackPulse, attackPulse);
            _mpb.SetFloat(PropAnimPhase, _phaseSeed);

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
