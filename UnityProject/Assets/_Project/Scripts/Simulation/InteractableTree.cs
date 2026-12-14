using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 真实可逐棵砍伐的雪松树木组件（严格对齐 GDD 2.2 节：真实树木逐棵砍倒获取木材）。
    /// 支持斧击晃动、倾倒动画、被标记伐木高亮以及倒下后通过 EventBus 发放木材与飘字。
    /// </summary>
    public class InteractableTree : MonoBehaviour
    {
        public int maxHits = 3;
        public int woodYield = 18;

        private int _currentHits;
        private bool _isMarkedForFelling;
        private bool _isFalling;
        private bool _isFelled;
        private float _shakeTimer;
        private float _fallProgress;
        private Vector3 _baseLocalPos;
        private Quaternion _baseRotation;
        private Vector3 _fallAxis = Vector3.right;

        public bool IsAvailableForChopping => !_isFelled && !_isFalling;
        public bool IsMarkedForFelling => _isMarkedForFelling;
        public bool IsFelled => _isFelled;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _baseRotation = transform.rotation;
        }

        public void MarkForFelling()
        {
            if (!IsAvailableForChopping) return;
            _isMarkedForFelling = true;
            EventBus.Publish(new OnWorldFloatingTextEvent(
                transform.position + Vector3.up * 6.5f,
                "已派民夫伐木",
                new Color(1f, 0.85f, 0.35f)));
        }

        /// <summary>
        /// 民夫挥斧砍击一次；满 maxHits 后树木倾倒并产出木材。返回 true 表示本次砍倒。
        /// </summary>
        public bool ApplyAxeHit()
        {
            if (!IsAvailableForChopping) return false;

            _currentHits++;
            _shakeTimer = 0.28f;

            if (_currentHits >= maxHits)
            {
                _isFalling = true;
                _fallProgress = 0f;
                _fallAxis = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.right;

                EventBus.Publish(new ResourceDeltaCommand(ResourceType.Wood, woodYield, "TreeChopped"));
                EventBus.Publish(new OnWorldFloatingTextEvent(
                    transform.position + Vector3.up * 5.5f,
                    $"+{woodYield} 木材",
                    new Color(0.98f, 0.82f, 0.36f)));
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (_isFelled) return;

            if (_isFalling)
            {
                _fallProgress += Time.deltaTime * 1.45f;
                float angle = Mathf.SmoothStep(0f, 84f, Mathf.Clamp01(_fallProgress));
                transform.rotation = _baseRotation * Quaternion.AngleAxis(angle, _fallAxis);

                if (_fallProgress >= 1.35f)
                {
                    _isFelled = true;
                    gameObject.SetActive(false);
                }
                return;
            }

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float sway = Mathf.Sin(_shakeTimer * 48f) * 0.22f;
                transform.localPosition = _baseLocalPos + new Vector3(sway, 0f, sway * 0.6f);
            }
            else
            {
                transform.localPosition = _baseLocalPos;
            }
        }
    }
}
