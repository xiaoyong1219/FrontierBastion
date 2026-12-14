using FrontierBastion.Combat;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FrontierBastion.UI
{
    /// <summary>
    /// 可点击/拖拽跳转战术镜头的实时小地图交互组件（将小地图 UV 坐标映射至 256x256 山谷世界坐标）。
    /// </summary>
    public class MinimapClickController : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public TacticalCameraController cameraController;
        public float worldSize = 256f;

        private RectTransform _rectTransform;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            JumpCameraToPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            JumpCameraToPointer(eventData);
        }

        private void JumpCameraToPointer(PointerEventData eventData)
        {
            if (_rectTransform == null || cameraController == null) return;
            Camera uiCam = eventData.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rectTransform, eventData.position, uiCam, out Vector2 localPt))
            {
                return;
            }

            Rect rect = _rectTransform.rect;
            float u = Mathf.Clamp01((localPt.x - rect.xMin) / Mathf.Max(1f, rect.width));
            float v = Mathf.Clamp01((localPt.y - rect.yMin) / Mathf.Max(1f, rect.height));

            float wx = u * worldSize;
            float wz = v * worldSize;
            float wy = 10f;
            if (Terrain.activeTerrain != null)
            {
                wy = Terrain.activeTerrain.SampleHeight(new Vector3(wx, 0f, wz)) + Terrain.activeTerrain.transform.position.y;
            }

            if (cameraController.targetCamera != null)
            {
                cameraController.ReturnToOverview();
                Vector3 camPos = cameraController.targetCamera.transform.position;
                Vector3 fwd = cameraController.targetCamera.transform.forward;
                float dist = Mathf.Clamp((camPos.y - wy) / Mathf.Max(0.25f, -fwd.y), 35f, 110f);
                cameraController.targetCamera.transform.position = new Vector3(wx, wy, wz) - fwd * dist;
            }
        }
    }
}
