using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // Phase 4.9: an original sprite number font (xui CNUIControlNumberSet: ImagePack digits 0..9 = frames 0..9, sortType 0 left / 1 centre /
    // 2 right, widthGap px between glyphs, optional scale). Characters other than digits map through Glyph (e.g. '%' -> 11, '.' -> 12).
    // Updates only when the text changes (callers pass cached strings), no per-frame allocation.
    public sealed class UiNumberSet : MonoBehaviour
    {
        public UiAtlas Atlas;
        public string Img;           // image pack path (lower case, '/'), pieces "<Img>#<frame>"
        public int SortType;         // 0 left, 1 centre, 2 right (in this RectTransform)
        public float WidthGap;       // added after every glyph (negative = overlap)
        public float Scale = 1;
        public Color Tint = Color.white;
        public System.Func<char, int> Glyph; // char -> frame (-1 = skip, advance by SpaceWidth)
        public float SpaceWidth = 4;
        public Material Material;
        readonly List<Image> glyphs = new List<Image>();
        string shown;

        public void Set(string text)
        {
            if (text == shown)
            {
                return;
            }

            shown = text;
            int n = text == null ? 0 : text.Length;

            while (glyphs.Count < n)
            {
                var go = new GameObject("g", typeof(RectTransform), typeof(Image));
                go.layer = gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                var img = go.GetComponent<Image>();
                img.raycastTarget = false;
                img.material = Material;
                glyphs.Add(img);
            }

            float total = 0;

            for (int i = 0; i < n; i++)
            {
                var p = Atlas.Piece(PieceName(FrameOf(text[i])));
                total += (p != null ? p.w + p.ox : SpaceWidth) * Scale + (i < n - 1 ? WidthGap * Scale : 0);
            }

            var size = ((RectTransform)transform).rect.size;
            float x = SortType == 2 ? size.x - total : SortType == 1 ? (size.x - total) * .5f : 0;

            for (int i = 0; i < glyphs.Count; i++)
            {
                var img = glyphs[i];

                if (i >= n)
                {
                    img.enabled = false;
                    continue;
                }

                int frame = FrameOf(text[i]);
                var piece = PieceName(frame);
                var p = Atlas.Piece(piece);

                if (p == null)
                {
                    img.enabled = false;
                    x += SpaceWidth * Scale + WidthGap * Scale;
                    continue;
                }

                img.enabled = true;
                img.sprite = Atlas.Sprite(piece);
                img.color = Tint;
                img.rectTransform.sizeDelta = new Vector2(p.w * Scale, p.h * Scale);
                img.rectTransform.anchoredPosition = new Vector2(x + p.ox * Scale, -p.oy * Scale);
                x += (p.w + p.ox) * Scale + WidthGap * Scale;
            }
        }

        public void SetTint(Color c)
        {
            if (c == Tint)
            {
                return;
            }

            Tint = c;

            foreach (var g in glyphs)
            {
                g.color = c;
            }
        }

        string[] names;

        string PieceName(int frame)
        {
            if (frame < 0)
            {
                return null;
            }

            if (names == null)
            {
                names = new string[128];
            }

            if (frame >= names.Length)
            {
                return Img + "#" + frame;
            }

            return names[frame] ?? (names[frame] = Img + "#" + frame);
        }

        int FrameOf(char c)
        {
            if (Glyph != null)
            {
                return Glyph(c);
            }

            return c >= '0' && c <= '9' ? c - '0' : -1;
        }
    }
}
