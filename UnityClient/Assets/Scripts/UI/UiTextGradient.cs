using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // 2026-12-11 (Ergon fix 1): the engine's [FONT INFO] [FONT COLOR] -> [GRADATION COLOR] text (NUMBERSET IMAGE DRAW): the glyph vertices
    //  are tinted from Top at the text's highest vertex to Bottom at its lowest one. Add it before Outline / Shadow on the same object so
    //  their copies keep their own effect colour (uGUI runs mesh effects in component order).
    // KeepFont: DnfRaidDemo.DnfUiFont swaps every Text to the client font every 0.5 s; a Text with this component keeps its own font
    //  (an original font named by the data, e.g. [FONT TYPE] freesize gasinamu -> Gasinamu.ttf).
    [RequireComponent(typeof(Text))]
    public sealed class UiTextGradient : BaseMeshEffect
    {
        public Color32 Top = Color.white, Bottom = Color.white;
        public bool KeepFont = true;
        static readonly List<UIVertex> verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
            {
                return;
            }

            verts.Clear();
            vh.GetUIVertexStream(verts);
            float lo = float.MaxValue, hi = float.MinValue;

            for (int i = 0; i < verts.Count; i++)
            {
                float y = verts[i].position.y;
                lo = Mathf.Min(lo, y);
                hi = Mathf.Max(hi, y);
            }

            float span = Mathf.Max(.001f, hi - lo);

            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                var c = Color32.Lerp(Bottom, Top, (v.position.y - lo) / span);
                c.a = (byte)(c.a * v.color.a / 255);
                v.color = c;
                verts[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }
    }
}
