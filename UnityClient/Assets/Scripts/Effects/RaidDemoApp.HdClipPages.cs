using System;
using System.Collections.Generic;
using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-12 transition (user: "페이즈 전환 화질 나벨때 처럼 저화질인데.. 이것도 수정해줘"). Shared presentation component: source-size copies
    //  of composed clips, drawn by DrawEffect instead of the small single-atlas copy.
    //  Cause of the low quality: the composed atlases (Tools/ImportErgonLayers.py) are ONE texture <= 4096 x 4096 per clip, so the screen-sized
    //   phase-change pictures were stored at 0.25-0.5 (ergon3_change_background 0.3: 3P_Change.img 1568 x 840 kept as 470 x 252) and drawn back
    //   x3.3 -- x6.7 on a 1080p screen with the Ergon 4/3 camera. Same fault as the Nabel phase-2 picture before 2026-12-07 (640 x 360 atlas,
    //   RaidDemoApp.NabelCinematicHd.cs).
    //  Data: Tools/ImportErgonHd.py -> Resources/Ergon/manifest_hd.json + Resources/Ergon/hd/<id>_p<N>.bytes: the same composition at stored scale
    //   1.0 over several pages <= 4096 x 4096, each a DXT5 file (b"DXT5", w, h, blocks; first block row = Unity's bottom row; premultiplied).
    //  Runtime: WantHdClip(id) streams its pages (Resources.LoadAsync, at most one 16 MB upload a frame); a page not drawn or wanted for
    //   HdKeepSeconds is destroyed. DrawEffect asks TryDrawHdClip first; when the page of the current frame is not resident it returns false and
    //   the small atlas is drawn (no hitch, never a missing picture). Timing = the HD entry's own sequence / durations (no time thinning).
    //  Switch: PROJECT_DAWN_HD_CLIPS=0 or --no-hd-clips keeps the small atlases (A/B check).
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class HdClipEntry
        {
            public string id;
            public float scale;
            public float[] anchor;
            public int[] pages, frames, sequence;
            public float[] durations;
            public bool loop, once;
        }

        [Serializable]
        class HdClipDoc
        {
            public HdClipEntry[] clips;
        }

        sealed class HdClip
        {
            public HdClipEntry E;
            public BkEffect Timing; // sequence / durations / once in the shape EffectFrameAt reads
            public Texture2D[] Tex;
            public ResourceRequest[] Req;
            public System.Threading.Tasks.Task<byte[]>[] Bc7Reads;
            public bool[] Bc7Tried;
            public AtlasJob[] Transfers;
            public float[] Used;
            public int MissLogged, DrawLogged;
            public readonly Dictionary<int, int> ByFrame = new Dictionary<int, int>();
        }

        const float HdKeepSeconds = 3f;
        Dictionary<string, HdClip> hdClips;
        readonly List<HdClip> hdLoading = new List<HdClip>();
        int hdUploads, hdSyncMisses;
        long hdBytes;

        static readonly bool HdClipsOn = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-hd-clips") < 0
            && Environment.GetEnvironmentVariable("PROJECT_DAWN_HD_CLIPS") != "0";

        void LoadHdClipDoc()
        {
            if (hdClips != null)
            {
                return;
            }

            hdClips = new Dictionary<string, HdClip>();

            if (!HdClipsOn || !SystemInfo.SupportsTextureFormat(TextureFormat.DXT5))
            {
                return;
            }

            foreach (var path in HdClipManifests)
            {
                var doc = Resources.Load<TextAsset>(path);

                if (doc == null)
                {
                    continue;
                }

                var d = JsonUtility.FromJson<HdClipDoc>(doc.text);
                Resources.UnloadAsset(doc);

                if (d == null || d.clips == null)
                {
                    continue;
                }

                string folder = path.Substring(0, path.LastIndexOf('/') + 1) + "hd/";

                foreach (var e in d.clips)
                {
                    if (e == null || e.pages == null || e.pages.Length < 2 || e.frames == null)
                    {
                        continue;
                    }

                    int n = e.pages.Length / 2;
                    var c = new HdClip
                    {
                        E = e,
                        Timing = new BkEffect { id = e.id, sequence = e.sequence, durations = e.durations, once = e.once, loop = e.loop, frameCount = e.frames.Length / 8 },
                        Tex = new Texture2D[n],
                        Req = new ResourceRequest[n],
                        Bc7Reads = new System.Threading.Tasks.Task<byte[]>[n],
                        Bc7Tried = new bool[n],
                        Transfers = new AtlasJob[n],
                        Used = new float[n]
                    };

                    for (int r = 0; r + 7 < e.frames.Length; r += 8)
                    {
                        c.ByFrame[e.frames[r]] = r;
                    }

                    e.id = folder + e.id; // resource prefix kept in the entry (id lookup goes through the dictionary key)
                    hdClips[e.id.Substring(folder.Length)] = c;
                }
            }

            Debug.Log("[HD_CLIP] manifest clips=" + hdClips.Count);
        }

        static readonly string[] HdClipManifests = { "Ergon/manifest_hd" };

        // Start streaming every page of the clip (called ahead of use by the presenters' look-ahead and by a draw).
        internal void WantHdClip(string id)
        {
            LoadHdClipDoc();
            HdClip c;

            if (!hdClips.TryGetValue(id, out c))
            {
                return;
            }

            float now = Time.unscaledTime;

            for (int p = 0; p < c.Tex.Length; p++)
            {
                c.Used[p] = now;
            }

            if (!hdLoading.Contains(c))
            {
                hdLoading.Add(c);
            }
        }

        // Once a frame (RaidFrameSim): keep up to 2 page reads in flight, upload at most one page, destroy pages unused for HdKeepSeconds.
        // PROJECT RULE: an HD page can span four BC7 tiles. Retain the validated
        // worker result and publish only the complete texture, one tile per frame.
        static bool TransferHdTile(HdClip c, int p, byte[] bytes, float now)
        {
            var job = c.Transfers[p];
            if (now - c.Used[p] > HdKeepSeconds)
            {
                if (job != null) DiscardTiles(job);
                c.Transfers[p] = null;
                c.Bc7Reads[p] = null;
                return true;
            }
            if (job == null)
            {
                int w = (BitConverter.ToInt32(bytes, 4) + 3) & ~3;
                int h = (BitConverter.ToInt32(bytes, 8) + 3) & ~3;
                if (w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize) return true;
                job = c.Transfers[p] = new AtlasJob { Resource = c.E.id, Width = w, Height = h,
                    Bytes = 4L * w * h, Pixels = bytes, TileOffset = TileHeader };
            }
            if (!PumpAtlasTile(job)) return false;
            c.Transfers[p] = null;
            if (job.Pixels != null) c.Tex[p] = TakeAtlasTiles(job);
            return true;
        }

        void PumpHdClips()
        {
            if (hdClips == null || hdClips.Count == 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            int inflight = 0;
            bool uploaded = false;

            for (int i = hdLoading.Count - 1; i >= 0; i--)
            {
                var c = hdLoading[i];
                bool pending = false;

                for (int p = 0; p < c.Tex.Length; p++)
                {
                    if (c.Tex[p] != null)
                    {
                        continue;
                    }

                    // The original HD files are bottom-up DXT5 pages. Read their
                    // BC7 counterparts on a worker and retain the normal path on a miss.
                    if (bc7 && c.Bc7Reads[p] != null)
                    {
                        inflight++;
                        var task = c.Bc7Reads[p];
                        if (task.IsCompleted && !uploaded)
                        {
                            if (!task.IsFaulted && !task.IsCanceled && task.Result != null)
                            {
                                if (c.Transfers[p] != null || (StagedFinal && c.E.id.StartsWith("Ergon/hd/ergon3_", StringComparison.Ordinal)))
                                {
                                    uploaded = true;
                                    if (!TransferHdTile(c, p, task.Result, now))
                                    {
                                        pending = true;
                                        continue;
                                    }
                                    if (c.Bc7Reads[p] == null) continue; // expired
                                }
                                else c.Tex[p] = UploadBC7(task.Result, true);
                            }
                            c.Bc7Reads[p] = null;
                            if (c.Tex[p] != null)
                            {
                                var tex = c.Tex[p];
                                hdBytes += (long)tex.width * tex.height;
                                hdUploads++;
                                bc7Hd++;
                                uploaded = true;
                            }
                            else c.Bc7Tried[p] = true;
                        }
                        pending |= c.Tex[p] == null;
                        continue;
                    }
                    if (c.Req[p] == null)
                    {
                        if (inflight < 2 && now - c.Used[p] < HdKeepSeconds)
                        {
                            string key = "R/" + HdPagePath(c, p) + ".bytes";
                            if (bc7 && !c.Bc7Tried[p] && bc7Index.ContainsKey(key))
                                c.Bc7Reads[p] = System.Threading.Tasks.Task.Run(() => IndexedBC7(key));
                            else c.Req[p] = Resources.LoadAsync<TextAsset>(HdPagePath(c, p));
                            inflight++;
                        }

                        pending = true;
                        continue;
                    }

                    inflight++;

                    if (c.Req[p].isDone && !uploaded)
                    {
                        c.Tex[p] = HdUpload(c.Req[p].asset as TextAsset);
                        c.Req[p] = null;
                        uploaded = true;
                    }

                    pending |= c.Tex[p] == null;
                }

                if (!pending)
                {
                    hdLoading.RemoveAt(i);
                }
            }

            foreach (var c in hdClips.Values)
            {
                for (int p = 0; p < c.Tex.Length; p++)
                {
                    if (c.Tex[p] != null && now - c.Used[p] > HdKeepSeconds)
                    {
                        hdBytes -= (long)c.Tex[p].width * c.Tex[p].height;
                        Destroy(c.Tex[p]);
                        c.Tex[p] = null;
                        c.DrawLogged = c.MissLogged = 0;
                        Debug.Log("[HD_CLIP] released " + c.E.id + " p" + p + " residentMB=" + (hdBytes / 1048576f).ToString("F0"));
                    }
                }
            }
        }

        static string HdPagePath(HdClip c, int p) => c.E.id + "_p" + p;

        Texture2D HdUpload(TextAsset a)
        {
            if (a == null)
            {
                return null;
            }

            Texture2D t = null;

            try
            {
                var all = a.GetData<byte>();

                if (all.Length > 12 && all[0] == (byte)'D' && all[1] == (byte)'X' && all[2] == (byte)'T' && all[3] == (byte)'5')
                {
                    var head = all.GetSubArray(4, 8).Reinterpret<int>(1);
                    int w = head[0], h = head[1];
                    t = new Texture2D(w, h, TextureFormat.DXT5, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        name = "HD clip " + a.name
                    };
                    t.LoadRawTextureData(all.GetSubArray(12, all.Length - 12));
                    t.Apply(false, true);
                    hdUploads++;
                    hdBytes += (long)w * h;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HD_CLIP] upload " + a.name + ": " + e.Message);

                if (t != null)
                {
                    Destroy(t);
                }

                t = null;
            }

            Resources.UnloadAsset(a);
            return t;
        }

        // DrawEffect hook. `scale` is the caller's scale for the small atlas (presenter scale / entry.scale); the HD copy is stored at E.scale.
        bool TryDrawHdClip(string id, BkEffect small, float time, Vector2 point, float scale, int facing, Color color, bool loop, float duration)
        {
            if (hdClips == null)
            {
                LoadHdClipDoc();
            }

            HdClip c;

            if (hdClips.Count == 0 || !hdClips.TryGetValue(id, out c))
            {
                return false;
            }

            int count = c.Timing.frameCount;
            int frame = EffectFrameAt(c.Timing, count, time, loop, duration);
            int row;

            if (frame < 0 || !c.ByFrame.TryGetValue(frame, out row))
            {
                return false;
            }

            var f = c.E.frames;
            int page = f[row + 1];
            WantHdClip(id);

            // all pages or none: a clip half resident would switch between the two copies frame by frame
            for (int p = 0; p < c.Tex.Length; p++)
            {
                if (c.Tex[p] == null)
                {
                    if (c.MissLogged == 0)
                    {
                        c.MissLogged = 1;
                        Debug.Log("[HD_CLIP] not resident at first draw " + id + " page " + p + "/" + c.Tex.Length + " (small atlas drawn)");
                    }

                    hdSyncMisses++;
                    return false; // still streaming: the small atlas this frame
                }
            }

            if (c.DrawLogged == 0)
            {
                c.DrawLogged = 1;
                Debug.Log("[HD_CLIP] drawing " + id + " pages=" + c.Tex.Length + " residentMB=" + (hdBytes / 1048576f).ToString("F0") + " uploads=" + hdUploads);
            }

            if (page < 0 || page >= c.Tex.Length)
            {
                return false;
            }

            if (Event.current != null && Event.current.type != EventType.Repaint)
            {
                return true;
            }

            if (nfPremul == null)
            {
                var sh = Resources.Load<Shader>("Shaders/Premultiplied");

                if (sh != null)
                {
                    nfPremul = new Material(sh);
                }
            }

            if (nfPremul == null)
            {
                return false;
            }

            float s = scale * (small.scale > 0 ? small.scale : 1f) / (c.E.scale > 0 ? c.E.scale : 1f);
            var tex = c.Tex[page];
            var saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), point);
            }

            float ax = c.E.anchor != null && c.E.anchor.Length > 1 ? c.E.anchor[0] : 0f, ay = c.E.anchor != null && c.E.anchor.Length > 1 ? c.E.anchor[1] : 0f;
            var screen = new Rect(point.x + (f[row + 6] - ax) * s, point.y + (f[row + 7] - ay) * s, f[row + 4] * s, f[row + 5] * s);
            // DXT5 pages are flipped (first block row = Unity's bottom row) and padded at the bottom: v = 1 - (y + h) / H
            var uv = new Rect(f[row + 2] / (float)tex.width, 1f - (f[row + 3] + f[row + 5]) / (float)tex.height, f[row + 4] / (float)tex.width, f[row + 5] / (float)tex.height);
            WorldDraw.DrawTexture(screen, tex, uv, 0, 0, 0, 0, color, nfPremul);
            GUI.matrix = saved;
            return true;
        }
    }
}
