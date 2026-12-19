using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // Phase 4.9: builds uGUI objects the way the original engine places .xui controls: top-left origin, y down, frames at
    // (control pos + frame canvas offset) x image scale, every graphic on the UI layer material (UiManager.GraphicMaterial).
    public sealed class UiFactory
    {
        public readonly UiManager Ui;
        public readonly UiAtlas Atlas;

        public UiFactory(UiManager ui, UiAtlas atlas)
        {
            Ui = ui;
            Atlas = atlas;
        }

        public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(string.IsNullOrEmpty(name) ? "node" : name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            TopLeft(rt, x, y, w, h);
            return rt;
        }

        // One original frame at (x, y) + its canvas offset, natural size x scale. additive = LINEARDODGE frames.
        public Image Frame(Transform parent, string name, string piece, float x, float y, float sx = 1, float sy = 1, bool additive = false)
        {
            var p = Atlas.Piece(piece);
            var rt = Node(
                parent,
                name,
                x + (p != null ? p.ox * sx : 0),
                y + (p != null ? p.oy * sy : 0),
                p != null ? p.w * sx : 0,
                p != null ? p.h * sy : 0);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Atlas.Sprite(piece);
            img.raycastTarget = false;
            img.material = additive ? Ui.AdditiveMaterial : Ui.GraphicMaterial;
            img.enabled = img.sprite != null;
            return img;
        }

        // A frame stretched to an explicit rect (offset ignored), optional nine-slice border.
        public Image Stretch(
            Transform parent,
            string name,
            string piece,
            float x,
            float y,
            float w,
            float h,
            Vector4 border = default(Vector4))
        {
            var rt = Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Atlas.Sprite(piece, border);
            img.raycastTarget = false;
            img.material = Ui.GraphicMaterial;

            if (border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 100;
            } // atlas sprites are 1 px per unit, the canvas reference is 100
            img.enabled = img.sprite != null;
            return img;
        }

        // A filled gauge (CNGauge Over image): horizontal from the left, or vertical from the bottom.
        public Image Gauge(Transform parent, string name, string piece, float x, float y, float w, float h, bool vertical = false)
        {
            var img = Stretch(parent, name, piece, x, y, w, h);
            img.type = Image.Type.Filled;
            img.fillMethod = vertical ? Image.FillMethod.Vertical : Image.FillMethod.Horizontal;
            img.fillOrigin = vertical ? (int)Image.OriginVertical.Bottom : (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1;
            return img;
        }

        // xui CNUIControlText: font size px in the 600 px UI space, isOutLine = 1 px black outline, sortType 0 / 1 / 2 = left / centre / right.
        public Text Text(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            int size,
            Color color,
            bool outline,
            int sortType,
            bool bold = false)
        {
            var rt = Node(parent, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Ui.Font;
            t.fontSize = size;
            t.color = color;
            t.material = Ui.GraphicMaterial;
            t.raycastTarget = false;
            t.alignment = sortType == 1 ? TextAnchor.UpperCenter : sortType == 2 ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;

            if (bold)
            {
                t.fontStyle = FontStyle.Bold;
            }

            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 1);
                o.effectDistance = new Vector2(1, -1);
            }

            return t;
        }

        public UiNumberSet Numbers(
            Transform parent,
            string name,
            string img,
            float x,
            float y,
            float w,
            float h,
            int sortType,
            float widthGap,
            float scale = 1)
        {
            var rt = Node(parent, name, x, y, w, h);
            var n = rt.gameObject.AddComponent<UiNumberSet>();
            n.Atlas = Atlas;
            n.Img = img;
            n.SortType = sortType;
            n.WidthGap = widthGap;
            n.Scale = scale;
            n.Material = Ui.GraphicMaterial;
            return n;
        }

        // An original button from explicit pieces (or from an xui CNButton node through XuiView).
        public UiButton Button(Transform parent, string name, float x, float y, float w, float h, string up, string over, string down, string disable,
            Vector2 downOffset, string addOver = null, string addDown = null, Vector2 addOffset = default(Vector2), bool addAdditive = true)
        {
            var rt = Node(parent, name, x, y, w, h);
            return XuiBuilder.ButtonOn(this, rt, up, over, down, disable, downOffset, addOver, addDown, addOffset, addAdditive);
        }
    }

    // A built .xui: one RectTransform per node (same index as XuiLayout.Nodes), plus the graphic made for it.
    public sealed class XuiView
    {
        public readonly XuiLayout Layout;
        public readonly RectTransform[] Rects;
        public readonly Image[] Images;
        public readonly Text[] Texts;
        public readonly UiButton[] Buttons;
        public readonly Image[] Gauges;

        public XuiView(XuiLayout layout)
        {
            Layout = layout;
            int n = layout.Nodes.Length;
            Rects = new RectTransform[n];
            Images = new Image[n];
            Texts = new Text[n];
            Buttons = new UiButton[n];
            Gauges = new Image[n];
        }

        public RectTransform Rect(string path)
        {
            int i = Layout.FindPath(path);
            return i >= 0 ? Rects[i] : null;
        }

        public Text Text(string path)
        {
            int i = Layout.FindPath(path);
            return i >= 0 ? Texts[i] : null;
        }

        public Image Image(string path)
        {
            int i = Layout.FindPath(path);
            return i >= 0 ? Images[i] : null;
        }

        public Image Gauge(string path)
        {
            int i = Layout.FindPath(path);
            return i >= 0 ? Gauges[i] : null;
        }

        public UiButton Button(string path)
        {
            int i = Layout.FindPath(path);
            return i >= 0 ? Buttons[i] : null;
        }

        public void Show(string path, bool on)
        {
            var r = Rect(path);

            if (r != null && r.gameObject.activeSelf != on)
            {
                r.gameObject.SetActive(on);
            }
        }
    }

    // Phase 4.9 xui -> uGUI: builds every node under `root` (-1 = the whole layout) with the original placement rules.
    //  CNUIControlImage: imageIndex frame at Pos + frame offset x ImageXScale / ImageYScale, Alpha (0..255).
    //  CNButton: UpImg / OverImg / DownImg / DisableImg, DownImgOffset, addImage* overlay (EffectType 2 = additive).
    //  CNGauge: OverImgIndex filled over BaseImgIndex, horizontal (GaugeDirection 1) from the left.
    //  CNUIControlText: textSize (default 11), TextColor, isOutLine, sortType, textWeight >= 700 bold, string (resolved).
    //  IsVisible false -> inactive. Other classes (IControl, UIContainer, animation, number sets, tabs ...) become empty RectTransforms that
    //  views fill in code.
    public static class XuiBuilder
    {
        public static XuiView Build(UiFactory f, XuiLayout layout, RectTransform parent, int root = -1, ICollection<string> skipIds = null)
        {
            var view = new XuiView(layout);
            var nodes = layout.Nodes;

            for (int i = 0; i < nodes.Length; i++)
            {
                var n = nodes[i];

                if (root >= 0 && i != root && !layout.IsUnder(i, root))
                {
                    continue;
                }

                if (skipIds != null && skipIds.Contains(n.id))
                {
                    continue;
                }

                RectTransform host;

                if (i == root || n.parent < 0)
                {
                    host = parent;
                }
                else
                {
                    host = view.Rects[n.parent];

                    if (host == null)
                    {
                        continue;
                    }
                } // parent skipped
                var rt = f.Node(host, string.IsNullOrEmpty(n.id) ? n.cls : n.id, i == root ? 0 : n.x, i == root ? 0 : n.y, n.w, n.h);
                view.Rects[i] = rt;

                if (!layout.AttrBool(i, "IsVisible", true))
                {
                    rt.gameObject.SetActive(false);
                }

                switch (n.cls)
                {
                    case "CNUIControlImage":
                    case "CNBoardImage":
                        {
                            var piece = layout.Img(i, "imageIndex");

                            if (piece == null)
                            {
                                break;
                            }

                            var nine = NineBorder(f, layout, i, piece);

                            if (nine != Vector4.zero)
                            {
                                view.Images[i] = f.Stretch(rt, "img", piece, 0, 0, n.w, n.h, nine);
                                break;
                            } // IsNinePatch: stretched to the control size
                            float sx = layout.AttrFloat(i, "ImageXScale", 1), sy = layout.AttrFloat(i, "ImageYScale", 1);
                            var img = f.Frame(
                                rt,
                                "img",
                                piece,
                                0,
                                0,
                                sx,
                                sy,
                                layout.Attr(i, "drawEffectTypeStr") == "2"
                                    || layout.Attr(
                                        i,
                                        "effectType") == "LINEARDODGE"); // 2026-12-06: HUD accelEdge effectType LINEARDODGE (was drawn opaque: a black box)
                            float alpha = layout.AttrFloat(i, "Alpha", 255);
                            var c = layout.AttrColor(i, "drawColor", Color.white);
                            c.a = alpha / 255f;
                            img.color = c;
                            view.Images[i] = img;
                            break;
                        }
                    case "CNButton":
                    case "InfomationButtonFolderBox":
                        {
                            string up = layout.Img(i, "UpImg");

                            if (up == null)
                            {
                                break;
                            }

                            var off = Vec(layout.Attr(i, "DownImgOffset"));
                            bool eachAdd = layout.AttrBool(i, "addImageUse", false);
                            // 2026-12-06: addImageIndex is the button's own icon (HUD main_menu grid #65 on the round #92 button): drawn in every
                            //  state, the over / down indices replace it on hover / press, disableAddImageIndex while disabled
                            string addUp = eachAdd ? layout.Img(i, "addImageIndex") : null;
                            string addOver = eachAdd ? layout.Img(i, "addImageOverIndex") ?? addUp : null;
                            string addDown = eachAdd ? layout.Img(i, "addImageDownIndex") : null;
                            bool additive = layout.Attr(i, "addImageOverEffectTypeStr") == "2"
                                || layout.Attr(i, "addImageDownEffectTypeStr") == "2";
                            var b = ButtonOn(
                                f,
                                rt,
                                up,
                                layout.Img(i, "OverImg"),
                                layout.Img(i, "DownImg"),
                                layout.Img(i, "DisableImg"),
                                off,
                                addOver,
                                addDown,
                                Vec(layout.Attr(i, "addImageOffset")),
                                additive && addUp == null);
                            var nineB = NineBorder(f, layout, i, up);

                            if (nineB != Vector4.zero)
                            {
                                b.SlicedTo(
                                    f.Atlas,
                                    n.w,
                                    n.h,
                                    up,
                                    layout.Img(i, "OverImg"),
                                    layout.Img(i, "DownImg"),
                                    layout.Img(i, "DisableImg"),
                                    nineB);
                            }

                            if (addUp != null)
                            {
                                b.AddUp = f.Atlas.Sprite(addUp);
                                b.AddDisable = f.Atlas.Sprite(eachAdd ? layout.Img(i, "disableAddImageIndex") : null);
                            }

                            // ButtonName (resolved string): font size textSize (default 11), Up / Over / Down / DisableColor, isOutLine,
                            //  centred in the button then moved by ButtonFontOffset (TextSortVerticalType 1 = vertically centred as well)
                            var name = layout.Attr(i, "ButtonName");

                            if (!string.IsNullOrEmpty(name))
                            {
                                var fo = Vec(layout.Attr(i, "ButtonFontOffset"));
                                var t = f.Text(
                                    rt,
                                    "name",
                                    fo.x,
                                    fo.y,
                                    n.w,
                                    n.h,
                                    Mathf.RoundToInt(layout.AttrFloat(i, "textSize", 11)),
                                    Color.white,
                                    layout.AttrBool(i, "isOutLine", false),
                                    1);
                                t.alignment = TextAnchor.MiddleCenter;
                                t.text = name;
                                b.Label = t;
                                b.LabelUp = layout.AttrColor(i, "UpColor", Color.white);
                                b.LabelOver = layout.AttrColor(i, "OverColor", b.LabelUp);
                                b.LabelDown = layout.AttrColor(i, "DownColor", b.LabelOver);
                                b.LabelDisable = layout.AttrColor(i, "DisableColor", new Color(.5f, .5f, .5f));
                            }

                            b.Refresh();
                            view.Buttons[i] = b;
                            break;
                        }
                    case "CNCheckBox":
                        {
                            // 2026-12-06 follow-up 3: UncheckImgIndex (up), OverImgIndex (hover), CheckImgIndex (checked / pressed), DisableImgIndex;
                            //  IsCheck = the starting state. Captions (ButtonName, CaptionType Right) are not drawn here.
                            string up = layout.Img(i, "UncheckImgIndex");

                            if (up == null)
                            {
                                break;
                            }

                            var b = ButtonOn(
                                f,
                                rt,
                                up,
                                layout.Img(i, "OverImgIndex"),
                                layout.Img(i, "CheckImgIndex"),
                                layout.Img(i, "DisableImgIndex"),
                                Vector2.zero,
                                null,
                                null,
                                Vector2.zero,
                                false);
                            b.Check = f.Atlas.Sprite(layout.Img(i, "CheckImgIndex"));
                            b.Checked = layout.AttrBool(i, "IsCheck", false);
                            b.Refresh();
                            view.Buttons[i] = b;
                            break;
                        }
                    case "CNGauge":
                        {
                            var basePiece = layout.Img(i, "BaseImgIndex");

                            if (basePiece != null)
                            {
                                view.Images[i] = f.Stretch(rt, "base", basePiece, 0, 0, n.w, n.h);
                            }

                            var over = layout.Img(i, "OverImgIndex");

                            if (over != null)
                            {
                                view.Gauges[i] = f.Gauge(rt, "gauge", over, 0, 0, n.w, n.h);
                            }

                            break;
                        }
                    case "CNUIControlText":
                        {
                            int size = Mathf.RoundToInt(layout.AttrFloat(i, "textSize", 11));
                            var color = layout.AttrColor(i, "TextColor", Color.white);
                            var t = f.Text(rt, "text", 0, 0, n.w, n.h, size, color, layout.AttrBool(i, "isOutLine", false),
                                Mathf.RoundToInt(layout.AttrFloat(i, "sortType", 0)), layout.AttrFloat(i, "textWeight", 400) >= 700);
                            var s = layout.Attr(i, "string");
                            t.text = s == null || s == "Static Text" ? "" : s;
                            view.Texts[i] = t;
                            break;
                        }
                }
            }

            return view;
        }

        internal static UiButton ButtonOn(UiFactory f, RectTransform rt, string up, string over, string down, string disable, Vector2 downOffset,
            string addOver, string addDown, Vector2 addOffset, bool additive)
        {
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.material = f.Ui.GraphicMaterial;
            var b = rt.gameObject.AddComponent<UiButton>();
            var p = f.Atlas.Piece(up);
            b.Face = f.Frame(rt, "face", up, 0, 0);
            b.FaceOffset = p != null ? new Vector2(p.ox, p.oy) : Vector2.zero;
            b.Up = f.Atlas.Sprite(up);
            b.Over = f.Atlas.Sprite(over);
            b.Down = f.Atlas.Sprite(down);
            b.Disable = f.Atlas.Sprite(disable);
            b.DownOffset = downOffset;

            if (addOver != null || addDown != null)
            {
                b.Add = f.Frame(rt, "add", addOver ?? addDown, addOffset.x, addOffset.y, 1, 1, additive);
                b.Add.enabled = false;
                b.AddOver = f.Atlas.Sprite(addOver);
                b.AddDown = f.Atlas.Sprite(addDown ?? addOver);
            }

            b.Refresh();
            return b;
        }

        // IsNinePatch controls: NinePatchAreaX_0 / NinePatchAreaY_0 = the stretched middle (from, to) in the frame -> uGUI border (l, b, r, t)
        public static Vector4 NineBorder(UiFactory f, XuiLayout layout, int i, string piece)
        {
            if (piece == null || !layout.AttrBool(i, "IsNinePatch", false))
            {
                return Vector4.zero;
            }

            var p = f.Atlas.Piece(piece);

            if (p == null)
            {
                return Vector4.zero;
            }

            var ax = Vec(layout.Attr(i, "NinePatchAreaX_0"));
            var ay = Vec(layout.Attr(i, "NinePatchAreaY_0"));

            if (ax == Vector2.zero && ay == Vector2.zero)
            {
                return Vector4.zero;
            }

            return new Vector4(ax.x, Mathf.Max(0, p.h - ay.y), Mathf.Max(0, p.w - ax.y), ay.x);
        }

        public static Vector2 Vec(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return Vector2.zero;
            }

            var parts = s.Split(',');
            float x, y;

            if (parts.Length < 2 || !float.TryParse(
                parts[0].Trim(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out x)
                || !float.TryParse(
                    parts[1].Trim(),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out y))
            {
                return Vector2.zero;
            }

            return new Vector2(x, y);
        }
    }
}
