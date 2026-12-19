using System.Collections.Generic;
using UnityEngine;

namespace ProjectDawn.View
{
    // Phase 4.7e: shared atlas pages for the actor pass (DNF Mobile: SpriteAtlasManager / DNFSprite on atlas pages).
    //
    // WHY. The raid's pictures come from many small atlases -- one per avatar layer (Resources Art/avatar, AvatarPc, PlayableJobs packs: median
    // 55k-470k px), one per effect / body ANI -- decoded at runtime by the atlas pool (RaidDemoApp.AtlasPool.cs), so an editor-built Unity SpriteAtlas
    // cannot hold them. A character is ~12 such atlases, and two sprites only draw together when they sample the same texture, so without pages every
    // part is its own draw call. Here each small atlas the actor pass draws is copied ONCE (GPU to GPU, Graphics.CopyTexture) into a shared 4096 x 2048
    // page; the part's sprite is then made on the page, so the parts of a character (and of the characters next to it) sit on one texture and batch.
    //
    // RULES. RGBA32 / ARGB32 or block-aligned BC7 Texture2Ds without mips, at most 2 Mpx and 4094 x 2046 (bigger atlases, e.g. boss bodies, and the DXT5 job effect pages stay as they are). A page takes 32 MiB (8 MiB for BC7), at most 8 pages total.
    // Pages are kept per format / filter mode / colour space. Each uncompressed copy is surrounded by a 1 px
    // border (its own edge for clamp, the opposite edge for repeat: what a sample just outside read on the original) and 1 px of gap, so bilinear sampling at a sprite edge reads what it read on the original. A texture that is updated
    // after the copy (Texture.updateCount changed) is copied again. When the pages are full the page used longest ago is emptied; nothing is evicted that
    // the current frame already drew from (the part then uses its original texture this frame). Copies per frame are capped.
    public sealed class SpritePages
    {
        public const int PageWidth = 4096,
            PageHeight = 2048,
            MaxSourceWidth = 4094,
            MaxSourceHeight = 2046,
            MaxSourcePixels = 2 << 20,
            MaxPages = 8,
            CopiesPerFrame = 48;

        struct Span
        {
            public int x, y, w;
        } // one step of the skyline: [x, x + w) is free from height y up
        sealed class Page
        {
            public Texture2D texture;
            public FilterMode filter;
            public bool srgb;
            public TextureFormat format;
            public TextureWrapMode wrap;
            public int lastFrame = -1, entries;
            public readonly List<Span> sky = new List<Span>();
            public readonly List<int> sources = new List<int>(); // instance ids of the textures on this page
        }

        sealed class Entry
        {
            public Texture2D source;
            public Page page;
            public int x, y, w, h;
            public uint updates;
        }

        readonly List<Page> pages = new List<Page>();
        readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        readonly HashSet<int> refused = new HashSet<int>(); // textures that can never go on a page (by format / size)
        int frame = -1, copiesThisFrame;
        public int Copies, Evictions, PagesMade, RefusedCount;
        public int Bc7Copies { get; private set; }
        public int Bc7EdgeSkips { get; private set; }
        public readonly bool Bc7Enabled = Supported && SystemInfo.SupportsTextureFormat(TextureFormat.BC7)
            && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--no-bc7-batching") < 0;
        public long RefusedSizePx, PlacedPixels; // totals (the [ACTOR_BATCH] line)
        public readonly List<string> RefusedNotes = new List<string>();

        public int PageCount
        {
            get
            {
                return pages.Count;
            }
        }

        public static bool Supported
        {
            get
            {
                return (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) != 0;
            }
        }

        // f = Time.frameCount (phase 4.8: the actor pass and the cover pass share the pages; the copy budget is per frame, not per pass)
        public void BeginFrame(int f)
        {
            if (f == frame)
            {
                return;
            }

            frame = f;
            copiesThisFrame = 0;
        }

        // LoadImage gives ARGB32 atlases, the atlas pool RGBA32 ones: when a GPU copy from ARGB32 onto an RGBA32 page keeps the colours (probed once,
        // outside OnGUI: ActorPass.Start), both share pages, so a Berserker's Art/avatar layers and AvatarPc weapons batch together.
        static int mixed = -1;

        public static bool MixedProbed
        {
            get
            {
                return mixed >= 0;
            }
        }

        static TextureFormat PageFormat(TextureFormat f)
        {
            return f == TextureFormat.ARGB32 && mixed == 1 ? TextureFormat.RGBA32 : f;
        }

        public static void Probe()
        {
            if (mixed >= 0)
            {
                return;
            }

            mixed = 0;
            Texture2D src = null, dst = null, read = null;
            RenderTexture rt = null;
            var prev = RenderTexture.active;

            try
            {
                src = new Texture2D(4, 4, TextureFormat.ARGB32, false);
                dst = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var a = new Color32[16];
                var b = new Color32[16];

                for (int i = 0; i < 16; i++)
                {
                    a[i] = new Color32(250, 10, 60, 200);
                    b[i] = new Color32(0, 0, 0, 0);
                }

                src.SetPixels32(a);
                src.Apply();
                dst.SetPixels32(b);
                dst.Apply();
                Graphics.CopyTexture(src, 0, 0, 0, 0, 4, 4, dst, 0, 0, 0, 0);
                rt = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(dst, rt);
                RenderTexture.active = rt;
                read = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                read.Apply();
                var c = read.GetPixel(1, 1);
                mixed = Mathf.Abs(c.r - 250f / 255f) < .03f && Mathf.Abs(c.g - 10f / 255f) < .03f && Mathf.Abs(c.b - 60f / 255f) < .03f
                    ? 1
                    : 0;
                Debug.Log("[ACTOR_PAGES] ARGB32 -> RGBA32 page copy: read " + c + " -> " + (mixed == 1
                    ? "shared pages"
                    : "separate pages"));
            }
            catch (System.Exception e)
            {
                mixed = 0;
                Debug.LogWarning("[ACTOR_PAGES] ARGB32 probe failed: " + e.Message);
            }
            finally
            {
                RenderTexture.active = prev;

                if (rt != null)
                {
                    RenderTexture.ReleaseTemporary(rt);
                }

                if (src != null)
                {
                    Object.Destroy(src);
                }

                if (dst != null)
                {
                    Object.Destroy(dst);
                }

                if (read != null)
                {
                    Object.Destroy(read);
                }
            }
        }

        // The part rect is in source pixels, normalized to positive dimensions by ActorPass.
        public bool TryMap(Texture2D t, float x, float y, float w, float h, bool clampInShader, out Texture2D page, out int ox, out int oy)
        {
            page = null;
            ox = oy = 0;
            if (t == null) return false;

            // PROJECT RULE: BC7 copies use whole 4x4 blocks. A 1px clamp/repeat gutter cannot
            // be copied. Only the clamped batch shader can safely sample edge rects on the page.
            bool bc7 = t.format == TextureFormat.BC7;
            if (bc7 && Bc7Enabled && !clampInShader && (x < .5f || y < .5f || x + w > t.width - .5f || y + h > t.height - .5f))
            {
                Bc7EdgeSkips++;
                return false;
            }

            int id = t.GetInstanceID();
            Entry e;

            if (entries.TryGetValue(id, out e))
            {
                if (e.source == null)
                {
                    Forget(id, e);
                    e = null;
                } // destroyed (instance ids are not reused)
                else if (e.source.updateCount != e.updates)
                {
                    if (copiesThisFrame >= CopiesPerFrame)
                    {
                        return false;
                    }

                    CopyInto(e); // updated in place after the copy: copy again into the same place
                }
            }

            if (e == null)
            {
                if (refused.Contains(id))
                {
                    return false;
                }

                string why = t.format != TextureFormat.RGBA32 && t.format != TextureFormat.ARGB32
                                    && !(bc7 && Bc7Enabled) ? "format " + t.format
                                    : bc7 && ((t.width | t.height) & 3) != 0 ? "BC7 alignment"
                                    : t.mipmapCount != 1 ? "mips" : t.width > MaxSourceWidth
                                        || t.height > MaxSourceHeight
                                        || (long)t.width * t.height > MaxSourcePixels
                                        || t.width < 1
                                        || t.height < 1 ? "size"
                                    : t.wrapMode != TextureWrapMode.Clamp && t.wrapMode != TextureWrapMode.Repeat
                                        ? "wrap " + t.wrapMode
                                        : null;

                if (why != null)
                {
                    refused.Add(id);
                    RefusedCount++;

                    if (RefusedNotes.Count < 12 && !RefusedNotes.Contains(why))
                    {
                        RefusedNotes.Add(why);
                    }

                    if (why == "size")
                    {
                        RefusedSizePx += (long)t.width * t.height;
                    }

                    return false;
                }

                if (copiesThisFrame >= CopiesPerFrame)
                {
                    return false;
                }

                e = Place(t);

                if (e == null)
                {
                    return false;
                }

                entries[id] = e;
                CopyInto(e);
            }

            e.page.lastFrame = frame;
            page = e.page.texture;
            ox = e.x;
            oy = e.y;
            return true;
        }

        Entry Place(Texture2D t)
        {
            // Separate format skylines keep every BC7 destination aligned without rounding UVs.
            bool bc7 = t.format == TextureFormat.BC7;
            int border = bc7 ? 0 : 1;
            int padding = bc7 ? 0 : 3; // two edge texels and the existing one-pixel gap
            int w = t.width + padding, h = t.height + padding;
            bool srgb = t.isDataSRGB;
            var pf = PageFormat(t.format);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < pages.Count; i++)
                {
                    var p = pages[i];

                    if (p.filter != t.filterMode || p.srgb != srgb || p.format != pf)
                    {
                        continue;
                    }

                    int x, y;

                    if (Fit(p, w, h, out x, out y))
                    {
                        return NewEntry(t, p, x + border, y + border);
                    }
                }

                if (pass == 1)
                {
                    break;
                }

                Page fresh = null;

                if (pages.Count < MaxPages)
                {
                    fresh = MakePage(t.filterMode, srgb, pf, t.wrapMode);
                }
                else
                {
                    // empty the page used longest ago (never one the current frame drew from)
                    Page oldest = null;

                    for (int i = 0; i < pages.Count; i++)
                    {
                        if (pages[i].lastFrame != frame && (oldest == null || pages[i].lastFrame < oldest.lastFrame))
                        {
                            oldest = pages[i];
                        }
                    }

                    if (oldest == null)
                    {
                        return null;
                    }

                    Evict(oldest);

                    // a page is re-typed when it is emptied (a new texture when the format / colour space differ)
                    if (oldest.srgb != srgb || oldest.format != pf)
                    {
                        pages.Remove(oldest);
                        Object.Destroy(oldest.texture);
                        fresh = MakePage(t.filterMode, srgb, pf, t.wrapMode);
                    }
                    else
                    {
                        oldest.filter = t.filterMode;
                        oldest.wrap = t.wrapMode;
                        oldest.texture.filterMode = t.filterMode;
                        fresh = oldest;
                    }
                }

                if (fresh == null)
                {
                    return null;
                }
            }

            return null;
        }

        Entry NewEntry(Texture2D t, Page p, int x, int y)
        {
            p.entries++;
            p.sources.Add(t.GetInstanceID());
            PlacedPixels += (long)t.width * t.height;
            return new Entry { source = t, page = p, x = x, y = y, w = t.width, h = t.height };
        }

        // skyline packing (bottom-left): the lowest place the item fits, then the leftmost
        static bool Fit(Page p, int w, int h, out int x, out int y)
        {
            var sky = p.sky;

            if (sky.Count == 0)
            {
                sky.Add(new Span { x = 0, y = 0, w = PageWidth });
            }

            int bestI = -1, bestY = int.MaxValue, bestX = 0;

            for (int i = 0; i < sky.Count; i++)
            {
                int sx = sky[i].x;

                if (sx + w > PageWidth)
                {
                    break;
                }

                int top = 0, covered = 0;

                for (int k = i; k < sky.Count && covered < w; k++)
                {
                    if (sky[k].y > top)
                    {
                        top = sky[k].y;
                    }

                    covered = sky[k].x + sky[k].w - sx;
                }

                if (top + h <= PageHeight && top < bestY)
                {
                    bestY = top;
                    bestI = i;
                    bestX = sx;
                }
            }

            x = y = 0;

            if (bestI < 0)
            {
                return false;
            }

            x = bestX;
            y = bestY;
            // raise the skyline over [x, x + w)
            int end = x + w, at = bestI;

            while (at < sky.Count && sky[at].x < end)
            {
                var sp = sky[at];

                if (sp.x + sp.w <= end)
                {
                    sky.RemoveAt(at);
                    continue;
                }

                sky[at] = new Span { x = end, y = sp.y, w = sp.x + sp.w - end };
                break;
            }

            sky.Insert(bestI, new Span { x = x, y = y + h, w = w });

            // merge equal neighbours
            for (int k = sky.Count - 1; k > 0; k--)
            {
                if (sky[k].y == sky[k - 1].y)
                {
                    var a = sky[k - 1];
                    a.w += sky[k].w;
                    sky[k - 1] = a;
                    sky.RemoveAt(k);
                }
            }

            return true;
        }

        Page MakePage(FilterMode filter, bool srgb, TextureFormat format, TextureWrapMode wrap)
        {
            // GPU-only: the CPU copy is dropped at once (Apply makeNoLongerReadable). The content outside the copies is never sampled.
            var tex = new Texture2D(PageWidth, PageHeight, format, 1, !srgb, true)
            {
                name = "Actor atlas page " + pages.Count,
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.Apply(false, true);
            var p = new Page { texture = tex, filter = filter, srgb = srgb, format = format, wrap = wrap };
            pages.Add(p);
            PagesMade++;
            return p;
        }

        void CopyInto(Entry e)
        {
            var s = e.source;
            var d = e.page.texture;
            int x = e.x, y = e.y, w = e.w, h = e.h;
            Graphics.CopyTexture(s, 0, 0, 0, 0, w, h, d, 0, 0, x, y);
            e.updates = s.updateCount;
            copiesThisFrame++;
            Copies++;
            if (e.page.format == TextureFormat.BC7)
            {
                Bc7Copies++;
                return;
            }

            // the border a sample just outside the picture reads on the original: clamp = the picture's own edge, repeat = the opposite edge
            bool rep = s.wrapMode == TextureWrapMode.Repeat;
            int l = rep ? w - 1 : 0, r = rep ? 0 : w - 1, b = rep ? h - 1 : 0, t = rep ? 0 : h - 1;
            Graphics.CopyTexture(s, 0, 0, l, 0, 1, h, d, 0, 0, x - 1, y);
            Graphics.CopyTexture(s, 0, 0, r, 0, 1, h, d, 0, 0, x + w, y);
            Graphics.CopyTexture(s, 0, 0, 0, b, w, 1, d, 0, 0, x, y - 1);
            Graphics.CopyTexture(s, 0, 0, 0, t, w, 1, d, 0, 0, x, y + h);
            Graphics.CopyTexture(s, 0, 0, l, b, 1, 1, d, 0, 0, x - 1, y - 1);
            Graphics.CopyTexture(s, 0, 0, r, b, 1, 1, d, 0, 0, x + w, y - 1);
            Graphics.CopyTexture(s, 0, 0, l, t, 1, 1, d, 0, 0, x - 1, y + h);
            Graphics.CopyTexture(s, 0, 0, r, t, 1, 1, d, 0, 0, x + w, y + h);
        }

        void Evict(Page p)
        {
            for (int i = 0; i < p.sources.Count; i++)
            {
                entries.Remove(p.sources[i]);
            }

            p.sources.Clear();
            p.sky.Clear();
            p.entries = 0;
            SpriteCache.ForgetTexture(p.texture); // the sprites made on the page show other pictures from now on
            Evictions++;
        }

        void Forget(int id, Entry e)
        {
            entries.Remove(id);
            e.page.sources.Remove(id);
        }

        public void Dispose()
        {
            for (int i = 0; i < pages.Count; i++)
            {
                SpriteCache.ForgetTexture(pages[i].texture);

                if (pages[i].texture != null)
                {
                    Object.Destroy(pages[i].texture);
                }
            }

            pages.Clear();
            entries.Clear();
            refused.Clear();
        }
    }

    // Phase 4.7e: the sprites of the actor pass and the character previews -- one Sprite per (texture, pixel rect), pivot top-left, 1 px = 1 unit,
    // FullRect mesh (a quad: the IMGUI rect, nothing trimmed). Sprites of destroyed textures and long-unused ones are released now and then.
    public static class SpriteCache
    {
        struct Key : System.IEquatable<Key>
        {
            public int texture;
            public float x, y, w, h;

            public bool Equals(Key o)
            {
                return texture == o.texture && x == o.x && y == o.y && w == o.w && h == o.h;
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int k = texture;
                    k = k * 31 + x.GetHashCode();
                    k = k * 31 + y.GetHashCode();
                    k = k * 31 + w.GetHashCode();
                    return k * 31 + h.GetHashCode();
                }
            }
        }

        sealed class Item
        {
            public Sprite sprite;
            public Texture texture;
            public int lastFrame;
        }
        static readonly Dictionary<Key, Item> sprites = new Dictionary<Key, Item>();
        static readonly List<Key> scratch = new List<Key>();
        static int lastSweep;

        public static int Count
        {
            get
            {
                return sprites.Count;
            }
        }
        public static int Created;

        // rect = pixels of tex (x, y from the bottom-left, as Sprite.Create takes them); null when the rect does not fit the texture
        public static Sprite Get(Texture2D tex, float x, float y, float w, float h, int frame)
        {
            var key = new Key { texture = tex.GetInstanceID(), x = x, y = y, w = w, h = h };
            Item item;

            if (sprites.TryGetValue(key, out item) && item.sprite != null)
            {
                item.lastFrame = frame;
                return item.sprite;
            }

            if (w <= 0f || h <= 0f || x < -.001f || y < -.001f || x + w > tex.width + .001f || y + h > tex.height + .001f)
            {
                return null;
            }

            x = Mathf.Max(0f, x);
            y = Mathf.Max(0f, y);
            w = Mathf.Min(w, tex.width - x);
            h = Mathf.Min(h, tex.height - y);
            var sprite = Sprite.Create(tex, new Rect(x, y, w, h), new Vector2(0f, 1f), 1f, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            sprite.name = tex.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            sprites[key] = new Item { sprite = sprite, texture = tex, lastFrame = frame };
            Created++;
            return sprite;
        }

        // every few seconds: sprites whose texture is gone, and (past 6000 sprites) those unused for 30 s worth of frames
        public static void Sweep(int frame)
        {
            if (frame - lastSweep < 600)
            {
                return;
            }

            lastSweep = frame;
            scratch.Clear();
            bool crowded = sprites.Count > 6000;

            foreach (var pair in sprites)
            {
                if (pair.Value.texture == null || pair.Value.sprite == null || crowded && frame - pair.Value.lastFrame > 1800)
                {
                    scratch.Add(pair.Key);
                }
            }

            for (int i = 0; i < scratch.Count; i++)
            {
                Release(scratch[i]);
            }

            scratch.Clear();
        }

        public static void ForgetTexture(Texture tex)
        {
            if (tex == null)
            {
                return;
            }

            int id = tex.GetInstanceID();
            scratch.Clear();

            foreach (var pair in sprites)
            {
                if (pair.Key.texture == id)
                {
                    scratch.Add(pair.Key);
                }
            }

            for (int i = 0; i < scratch.Count; i++)
            {
                Release(scratch[i]);
            }

            scratch.Clear();
        }

        static void Release(Key key)
        {
            Item item;

            if (!sprites.TryGetValue(key, out item))
            {
                return;
            }

            sprites.Remove(key);

            if (item.sprite != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(item.sprite);
                }
                else
                {
                    Object.DestroyImmediate(item.sprite);
                }
            }
        }

        public static void Clear()
        {
            foreach (var item in sprites.Values)
            {
                if (item.sprite != null)
                {
                    if (Application.isPlaying)
                    {
                        Object.Destroy(item.sprite);
                    }
                    else
                    {
                        Object.DestroyImmediate(item.sprite);
                    }
                }
            }

            sprites.Clear();
        }
    }
}
