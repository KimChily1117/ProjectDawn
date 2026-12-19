using System;
using System.Collections.Generic;
using ProjectDawn.App;
using UnityEngine;

namespace ProjectDawn.UI
{
    // Data written by Tools/ImportXuiUi.py (Resources/Ui<Group>/<key>.json): packed original UI frames + flattened .xui layouts.
    [Serializable]
    public sealed class XuiPiece
    {
        public string name;
        public int page, x, y, w, h, ox, oy, tw, th;
    } // tw / th: texture rect of a "(2x)" twin frame (0 = w / h)
    [Serializable]
    public sealed class XuiNode
    {
        public string id, cls;
        public int parent, x, y, w, h;
        public string[] attrs, imgs;
    }

    [Serializable]
    public sealed class XuiLayoutData
    {
        public string name;
        public XuiNode[] nodes;
    }

    [Serializable]
    public sealed class XuiBigPicture
    {
        public string name, source;
        public int w, h;
    }

    [Serializable]
    sealed class XuiSetData
    {
        public string source;
        public string[] pages;
        public XuiPiece[] pieces;
        public XuiLayoutData[] layouts;
        public XuiBigPicture[] big;
        public string[] missing;
    }

    // Phase 4.9: one original UI group = its atlas pages (one draw-call batch per page) + its .xui layouts. Loaded once through
    // AssetManager, cached per group. Sprites are cut on demand and kept (pivot top-left, as the engine places frames).
    public sealed class UiAtlas
    {
        static readonly Dictionary<string, UiAtlas> loaded = new Dictionary<string, UiAtlas>();
        readonly string folder;
        readonly Texture2D[] pages;
        readonly Dictionary<string, XuiPiece> pieces = new Dictionary<string, XuiPiece>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, XuiLayout> layouts = new Dictionary<string, XuiLayout>();
        readonly Dictionary<string, Texture2D> big = new Dictionary<string, Texture2D>();

        // folderKey: "UiHud/uihud" (Resources folder / json name)
        public static UiAtlas Load(string folderKey)
        {
            UiAtlas atlas;

            if (loaded.TryGetValue(folderKey, out atlas))
            {
                return atlas;
            }

            var text = AssetManager.LoadUiText(folderKey);

            if (text == null)
            {
                Debug.LogError("[UI_LAYER] atlas missing: " + folderKey + " (Tools/ImportXuiUi.py)");
                loaded[folderKey] = null;
                return null;
            }

            var data = JsonUtility.FromJson<XuiSetData>(text.text);
            atlas = new UiAtlas(folderKey.Substring(0, folderKey.IndexOf('/')), data);
            loaded[folderKey] = atlas;
            return atlas;
        }

        UiAtlas(string folder, XuiSetData data)
        {
            this.folder = folder;
            pages = new Texture2D[data.pages.Length];

            for (int i = 0; i < pages.Length; i++)
            {
                pages[i] = AssetManager.LoadUiTexture(data.pages[i]);

                if (pages[i] == null)
                {
                    Debug.LogError("[UI_LAYER] atlas page missing: " + data.pages[i]);
                }
                else
                {
                    pages[i].filterMode = FilterMode.Bilinear;
                    pages[i].wrapMode = TextureWrapMode.Clamp;
                }
            }

            foreach (var p in data.pieces)
            {
                pieces[p.name] = p;
            }

            foreach (var l in data.layouts)
            {
                layouts[l.name] = new XuiLayout(l);
            }
        }

        public bool Has(string piece)
        {
            return piece != null && pieces.ContainsKey(piece);
        }

        public XuiPiece Piece(string piece)
        {
            XuiPiece p;
            return piece != null && pieces.TryGetValue(piece, out p) ? p : null;
        }

        // Sprite of one original frame; border > 0 = nine-slice borders (px).
        public Sprite Sprite(string piece, Vector4 border = default(Vector4))
        {
            if (piece == null)
            {
                return null;
            }

            string key = border == Vector4.zero ? piece : piece + "|" + border;
            Sprite s;

            if (sprites.TryGetValue(key, out s))
            {
                return s;
            }

            XuiPiece p;

            if (!pieces.TryGetValue(piece, out p) || pages[p.page] == null)
            {
                sprites[key] = null;
                return null;
            }

            var page = pages[p.page];
            // "(2x)" twin frames (Tools/ImportXuiUi.py SCALE2X): double-resolution pixels, logical size w x h -> pixelsPerUnit 2 (borders in texture px)
            int tw = p.tw > 0 ? p.tw : p.w, th = p.th > 0 ? p.th : p.h;
            float ppu = p.w > 0 ? (float)tw / p.w : 1;
            s = UnityEngine.Sprite.Create(
                page,
                new Rect(p.x, page.height - p.y - th, tw, th),
                new Vector2(0, 1),
                ppu,
                0,
                SpriteMeshType.FullRect,
                border * ppu);
            s.name = piece;
            sprites[key] = s;
            return s;
        }

        public Sprite Sprite(string img, int frame)
        {
            return Sprite(img + "#" + frame);
        }

        public XuiLayout Layout(string xuiPath)
        {
            XuiLayout l;
            return layouts.TryGetValue(xuiPath, out l) ? l : null;
        }

        // A large original picture written beside the atlas (e.g. UiTown/loading_nabel).
        public Texture2D Big(string name)
        {
            Texture2D t;

            if (big.TryGetValue(name, out t))
            {
                return t;
            }

            t = AssetManager.LoadUiTexture(folder + "/" + name);
            big[name] = t;
            return t;
        }
    }

    // One flattened .xui: nodes in document order, parent index, attributes as written in the xui (type prefixes stripped).
    public sealed class XuiLayout
    {
        public readonly string Name;
        public readonly XuiNode[] Nodes;
        readonly Dictionary<string, string>[] attrs;
        readonly Dictionary<string, string>[] imgs;

        public XuiLayout(XuiLayoutData data)
        {
            Name = data.name;
            Nodes = data.nodes;
            attrs = new Dictionary<string, string>[Nodes.Length];
            imgs = new Dictionary<string, string>[Nodes.Length];
        }

        // First node with this ID under parent (-1 = anywhere, depth-first document order). -1 if none.
        public int Find(string id, int parent = -1)
        {
            for (int i = 0; i < Nodes.Length; i++)
            {
                if (Nodes[i].id == id && (parent < 0 || IsUnder(i, parent)))
                {
                    return i;
                }
            }

            return -1;
        }

        // Path of IDs separated by '/', each looked up under the previous one.
        public int FindPath(string path)
        {
            int at = -1;

            foreach (var part in path.Split('/'))
            {
                at = Find(part, at);

                if (at < 0)
                {
                    return -1;
                }
            }

            return at;
        }

        public bool IsUnder(int node, int ancestor)
        {
            for (int p = Nodes[node].parent; p >= 0; p = Nodes[p].parent)
            {
                if (p == ancestor)
                {
                    return true;
                }
            }

            return false;
        }

        // Position of a node relative to an ancestor (sum of Pos along the chain; -1 = layout root).
        public Vector2 PosIn(int node, int ancestor = -1)
        {
            Vector2 sum = Vector2.zero;

            for (int n = node; n >= 0 && n != ancestor; n = Nodes[n].parent)
            {
                sum += new Vector2(Nodes[n].x, Nodes[n].y);
            }

            return sum;
        }

        public string Attr(int node, string key, string fallback = null)
        {
            if (node < 0)
            {
                return fallback;
            }

            var map = attrs[node];

            if (map == null)
            {
                map = attrs[node] = new Dictionary<string, string>();

                if (Nodes[node].attrs != null)
                {
                    foreach (var a in Nodes[node].attrs)
                    {
                        int eq = a.IndexOf('=');

                        if (eq > 0)
                        {
                            map[a.Substring(0, eq)] = a.Substring(eq + 1).Replace("\\n", "\n");
                        }
                    }
                }
            }

            string v;
            return map.TryGetValue(key, out v) ? v : fallback;
        }

        public float AttrFloat(int node, string key, float fallback)
        {
            var s = Attr(node, key);
            float v;
            return s != null
                && float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)
                ? v
                : fallback;
        }

        public bool AttrBool(int node, string key, bool fallback)
        {
            var s = Attr(node, key);
            return s == null ? fallback : s == "true";
        }

        public Color AttrColor(int node, string key, Color fallback)
        {
            var s = Attr(node, key);

            if (s == null)
            {
                return fallback;
            }

            var parts = s.Split(',');

            if (parts.Length < 3)
            {
                return fallback;
            }

            int r, g, b;

            if (!int.TryParse(parts[0].Trim(), out r) || !int.TryParse(parts[1].Trim(), out g) || !int.TryParse(parts[2].Trim(), out b))
            {
                return fallback;
            }

            return new Color32((byte)r, (byte)g, (byte)b, 255);
        }

        // Piece name of an image role ("imageIndex", "UpImg", "OverImgIndex", ...) or null.
        public string Img(int node, string role)
        {
            if (node < 0)
            {
                return null;
            }

            var map = imgs[node];

            if (map == null)
            {
                map = imgs[node] = new Dictionary<string, string>();

                if (Nodes[node].imgs != null)
                {
                    foreach (var a in Nodes[node].imgs)
                    {
                        int eq = a.IndexOf('=');

                        if (eq > 0)
                        {
                            map[a.Substring(0, eq)] = a.Substring(eq + 1);
                        }
                    }
                }
            }

            string v;
            return map.TryGetValue(role, out v) ? v : null;
        }
    }
}
