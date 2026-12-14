using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 驱动河畔水车磨坊的大木水车顺水流匀速旋转（随四季冰封状态自动减速/结冰停转）。
    /// </summary>
    public class WaterwheelRotator : MonoBehaviour
    {
        public Vector3 localAxis = Vector3.right;
        public float degreesPerSecond = 26f;

        private bool _riverFrozen;

        private void OnEnable()
        {
            Core.EventBus.Subscribe<Core.OnRiverIceStateChanged>(HandleRiverIceChanged);
        }

        private void OnDisable()
        {
            Core.EventBus.Unsubscribe<Core.OnRiverIceStateChanged>(HandleRiverIceChanged);
        }

        private void HandleRiverIceChanged(Core.OnRiverIceStateChanged evt)
        {
            _riverFrozen = evt.IsFrozen;
        }

        private void Update()
        {
            float speed = _riverFrozen ? degreesPerSecond * 0.08f : degreesPerSecond;
            transform.Rotate(localAxis, speed * Time.deltaTime, Space.Self);
        }
    }
}
