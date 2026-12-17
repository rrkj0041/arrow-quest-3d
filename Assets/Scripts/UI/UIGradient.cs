using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Vertical two-color gradient for any UI Graphic (works with sliced sprites).</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class UIGradient : BaseMeshEffect
    {
        public Color Top = Color.white;
        public Color Bottom = Color.gray;

        private readonly List<UIVertex> _verts = new List<UIVertex>();

        public void Set(Color top, Color bottom)
        {
            Top = top;
            Bottom = bottom;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            _verts.Clear();
            vh.GetUIVertexStream(_verts);
            float min = float.MaxValue, max = float.MinValue;
            foreach (UIVertex v in _verts)
            {
                min = Mathf.Min(min, v.position.y);
                max = Mathf.Max(max, v.position.y);
            }
            float h = Mathf.Max(0.0001f, max - min);
            for (int i = 0; i < _verts.Count; i++)
            {
                UIVertex v = _verts[i];
                Color g = Color.Lerp(Bottom, Top, (v.position.y - min) / h);
                Color baseColor = v.color;
                v.color = baseColor * g;
                _verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(_verts);
        }
    }
}
