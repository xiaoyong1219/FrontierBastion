using System.Collections.Generic;
using FrontierBastion.Core;
using UnityEngine;

namespace FrontierBastion.Simulation
{
    /// <summary>
    /// 3D 世界飘字反馈管理器（伐木 +15木材、种田收获 +6小麦、水井勘探提示等）。
    /// 全程通过 EventBus(OnWorldFloatingTextEvent) 接收，零单例耦合。
    /// </summary>
    public class WorldFloatingTextManager : MonoBehaviour
    {
        private class FloatingEntry
        {
            public Vector3 WorldPos;
            public string Text;
            public Color Color;
            public float Remaining;
            public float Duration;
        }

        private readonly List<FloatingEntry> _entries = new List<FloatingEntry>(24);
        private Font _font;
        private GUIStyle _style;
        private GUIStyle _shadowStyle;

        private void OnEnable()
        {
            EventBus.Subscribe<OnWorldFloatingTextEvent>(HandleFloatingText);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OnWorldFloatingTextEvent>(HandleFloatingText);
        }

        private void OnDestroy()
        {
            if (_font != null) Destroy(_font);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                FloatingEntry e = _entries[i];
                e.Remaining -= dt;
                e.WorldPos += Vector3.up * (2.6f * dt);
                if (e.Remaining <= 0f)
                {
                    _entries.RemoveAt(i);
                }
            }
        }

        private void OnGUI()
        {
            if (_entries.Count == 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            EnsureStyles();

            for (int i = 0; i < _entries.Count; i++)
            {
                FloatingEntry e = _entries[i];
                Vector3 sp = cam.WorldToScreenPoint(e.WorldPos);
                if (sp.z <= 0f) continue;

                float alpha = Mathf.Clamp01(e.Remaining / (e.Duration * 0.45f));
                Vector2 sz = _style.CalcSize(new GUIContent(e.Text));
                Rect r = new Rect(Mathf.Round(sp.x - sz.x * 0.5f), Mathf.Round((Screen.height - sp.y) - sz.y), sz.x + 8f, sz.y + 4f);

                _shadowStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.85f);
                GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), e.Text, _shadowStyle);

                _style.normal.textColor = new Color(e.Color.r, e.Color.g, e.Color.b, alpha);
                GUI.Label(r, e.Text, _style);
            }
        }

        private void HandleFloatingText(OnWorldFloatingTextEvent evt)
        {
            _entries.Add(new FloatingEntry
            {
                WorldPos = evt.WorldPosition,
                Text = evt.Text,
                Color = evt.Color,
                Remaining = 1.65f,
                Duration = 1.65f
            });
        }

        private void EnsureStyles()
        {
            if (_style != null) return;
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 14);
            _style = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _shadowStyle = new GUIStyle(_style);
        }
    }
}
