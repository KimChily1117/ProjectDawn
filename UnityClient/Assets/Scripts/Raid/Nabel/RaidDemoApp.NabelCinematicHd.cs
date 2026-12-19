using System;
using ProjectDawn.View;
using Unity.Collections;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-07 (user: "나벨 몬스터가 저화질인데, 인커밍 영상도 그렇고 고화질로 바꿔줘"). The phase-2 transition picture 2Scene_Main
    //  (MainScene_06.ani: 91 frames x 50 ms of 2Scene_Main.img, 1134 x 678) at its source size. Until now it was the 640 x 360 thumbnail
    //  atlas NabelCinematic/nabel_phase2_transition (x0.53, drawn x2: about x3 on a 1080p screen). The original stores the frames as BC7
    //  sprite sheets; Tools/ImportNabelCinematicHd.py copies each frame's BC7 blocks unchanged (no re-encode) into
    //  Resources/NabelCinematicHd/fNN.bytes ('BC7F', texWidth, texHeight, width, height, blocks with the top block row first).
    //  Memory: 91 BC7 textures of 1136 x 680 = 70 MB (the old RGBA atlas was 95 MB and stayed resident for the whole raid).
    //  Loading: Resources.LoadAsync from the start of Nabel phase 1 (a few frames ahead of use: 4 reads in flight, uploads of 0.77 MB
    //   capped per frame), released once phase-2 combat starts. A frame that is not resident when drawn is read synchronously (~1 ms).
    //  Fallback: a GPU without BC7 or missing files keeps the old atlas path (RaidDemoApp.NabelPhase2Landing.cs).
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class NabelHdDoc
        {
            public string id, folder;
            public int frameCount, texWidth, texHeight, width, height;
            public float fps;
        }
        static int nabelHdState; // 0 unknown, 1 available, -1 not available
        static NabelHdDoc nabelHdDoc;

        static bool NabelPhase2HdAvailable
        {
            get
            {
                if (nabelHdState == 0)
                {
                    nabelHdState = -1;

                    try
                    {
                        if (SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
                        {
                            var t = Resources.Load<TextAsset>("NabelCinematicHd/manifest");

                            if (t != null)
                            {
                                nabelHdDoc = JsonUtility.FromJson<NabelHdDoc>(t.text);
                                Resources.UnloadAsset(t);

                                if (nabelHdDoc != null && nabelHdDoc.frameCount > 0)
                                {
                                    nabelHdState = 1;
                                }
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[NABEL_HD] " + e.Message);
                    }
                }

                return nabelHdState > 0;
            }
        }
        Texture2D[] nabelHdTex;
        ResourceRequest[] nabelHdReq;
        int nabelHdNext, nabelHdUploads, nabelHdSync;
        long nabelHdBytes;

        // RaidFrameSim, once a frame: read ahead during Nabel phase 1 / the transition, release in phase-2 combat or outside Nabel.
        // 2026-12-10 (user: 나벨 2페이즈 예정된 멸망 X키 안먹음). A real 4-client run (D:/ProjectDawnRuns/nabel-4p-qtekeys-073707, p2) showed the
        //  grabbed client frozen 0.5 + 1.3 + 0.8 s right when the grab began: NabelFire/bigexp + bigexp_b (7631 x 2300 / 7964 x 3750) were first drawn
        //  there and decoded on the main thread (HITCH decodeMs 1101). The 2000 ms timing bar of round 0 ran out during the freeze, so the first X
        //  reached the server after the round had failed (QTE_RECV phase=3). Ask for both on the worker queue as soon as Nabel phase 2 runs -- the priority queue: the
        //  ordinary read-ahead queue was full (inflight 1.5 GB) and a retest still decoded them at the grab (nabel-4p-qtekeys2-074548).
        float nabelDoomArtAt = -10f;

        void PrefetchNabelDoomArt()
        {
            if (sim == null || !sim.IsNabel || !inGame)
            {
                nabelDoomArtUploaded = false;
                return;
            }

            if (sim.NabelStage != 2 || Time.unscaledTime - nabelDoomArtAt < 1f)
            {
                return;
            }

            nabelDoomArtAt = Time.unscaledTime;
            RequestAtlas("NabelFire/bigexp", null, true);
            RequestAtlas("NabelFire/bigexp_b", null, true);

            // retest nabel-4p-qtekeys3-080838: decoded ahead now, but the GPU upload (379 + 513 ms) still waited for the first draw = the grab.
            //  Upload them while the phase-2 transition (or any cinematic) already holds the screen, once per raid.
            if (!nabelDoomArtUploaded && (sim.NabelPhaseTransitionActive || sim.CinematicActive || AnimaPhaseAwaiting))
            {
                nabelDoomArtUploaded = true;

                foreach (var id in NabelDoomArtIds)
                {
                    BkEffect e;

                    if (fx.TryGetValue(id, out e))
                    {
                        GetSheet(e.resource, e.width, e.height, e.frames);
                    }
                }
            }
        }

        bool nabelDoomArtUploaded;
        static readonly string[] NabelDoomArtIds = { "nf_bigexp", "nf_bigexp_b" };

        void PumpNabelPhase2Hd()
        {
            PrefetchNabelDoomArt();
            NabelView.PrepareNabelBody(); // RaidDemoApp.NabelBodyReady.cs
            QaHiRes(); // QA only, default OFF (RaidDemoApp.NabelHiResQa.cs)
            bool want = sim != null
                && sim.IsNabel
                && inGame
                && (sim.NabelPhase1Active || sim.NabelStage == 2 && (sim.NabelPhaseTransitionActive || AnimaPhaseAwaiting));

            if (!want)
            {
                if (nabelHdTex != null
                    && (sim == null || !sim.IsNabel || !inGame || sim.NabelStage == 2 && sim.NabelBossPhase == 2 && !sim.NabelPhaseTransitionActive))
                {
                    ReleaseNabelPhase2Hd();
                }

                return;
            }

            if (!NabelPhase2HdAvailable)
            {
                return;
            }

            int n = nabelHdDoc.frameCount;

            if (nabelHdTex == null)
            {
                nabelHdTex = new Texture2D[n];
                nabelHdReq = new ResourceRequest[n];
                nabelHdNext = 0;
            }

            int inflight = 0;

            for (int i = 0; i < n; i++)
            {
                if (nabelHdReq[i] != null)
                {
                    inflight++;
                }
            }

            while (inflight < 4 && nabelHdNext < n)
            {
                int i = nabelHdNext++;

                if (nabelHdTex[i] == null)
                {
                    nabelHdReq[i] = Resources.LoadAsync<TextAsset>(nabelHdDoc.folder + "/f" + i.ToString("D2"));
                    inflight++;
                }
            }

            int uploads = 0;

            for (int i = 0; i < n && uploads < 2; i++)
            {
                var r = nabelHdReq[i];

                if (r == null || !r.isDone)
                {
                    continue;
                }

                nabelHdReq[i] = null;

                if (nabelHdTex[i] == null)
                {
                    nabelHdTex[i] = NabelHdUpload(r.asset as TextAsset);
                    uploads++;
                }
            }
        }

        Texture2D NabelHdUpload(TextAsset a)
        {
            if (a == null)
            {
                return null;
            }

            Texture2D t = null;

            try
            {
                var all = a.GetData<byte>();

                if (all.Length > 20 && all[0] == (byte)'B' && all[1] == (byte)'C' && all[2] == (byte)'7' && all[3] == (byte)'F')
                {
                    var head = all.GetSubArray(4, 16).Reinterpret<int>(1);
                    int tw = head[0], th = head[1];
                    t = new Texture2D(tw, th, TextureFormat.BC7, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        name = "Nabel phase-2 transition HD"
                    };
                    t.LoadRawTextureData(all.GetSubArray(20, all.Length - 20));
                    t.Apply(false, true);
                    nabelHdUploads++;
                    nabelHdBytes += all.Length - 20;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[NABEL_HD] upload " + a.name + ": " + e.Message);

                if (t != null)
                {
                    Destroy(t);
                }

                t = null;
            }

            Resources.UnloadAsset(a);
            return t;
        }

        void ReleaseNabelPhase2Hd()
        {
            if (nabelHdTex == null)
            {
                return;
            }

            foreach (var t in nabelHdTex)
            {
                if (t != null)
                {
                    Destroy(t);
                }
            }

            Debug.Log("[NABEL_HD] released uploads=" + nabelHdUploads + " sync=" + nabelHdSync + " MB=" + (nabelHdBytes / 1048576f).ToString(
                "F1",
                System.Globalization.CultureInfo.InvariantCulture));
            nabelHdTex = null;
            nabelHdReq = null;
            nabelHdNext = 0;
            nabelHdUploads = nabelHdSync = 0;
            nabelHdBytes = 0;
        }

        // age = seconds since MainScene_06 started. Draws the frame inside the 1280 x 720 band like the old atlas (letterboxed: height 720,
        //  centred, x 37.9 .. 1242.1 -- the old 640 x 360 canvas drawn x2), then CinemaCoverMatrix(40) for wide windows. False = not drawn.
        bool DrawNabelPhase2Hd(float age)
        {
            if (!NabelPhase2HdAvailable)
            {
                return false;
            }

            if (Event.current != null && Event.current.type != EventType.Repaint)
            {
                return true; // the picture is drawn on Repaint only
            }

            var d = nabelHdDoc;
            int i = Mathf.Clamp(Mathf.FloorToInt(age * d.fps), 0, d.frameCount - 1);

            if (nabelHdTex == null)
            {
                nabelHdTex = new Texture2D[d.frameCount];
                nabelHdReq = new ResourceRequest[d.frameCount];
            }

            var t = nabelHdTex[i];

            if (t == null)
            { // not read ahead in time: read this frame now (0.77 MB, no decode)
                t = nabelHdTex[i] = NabelHdUpload(Resources.Load<TextAsset>(d.folder + "/f" + i.ToString("D2")));
                nabelHdSync++;

                if (t == null)
                {
                    return false;
                }
            }

            float k = 720f / d.height, w = d.width * k;
            var screen = new Rect(640f - w * .5f, 40f, w, 720f);
            var cm = GUI.matrix;
            GUI.matrix = cm * CinemaCoverMatrix(40);
            // the BC7 rows are stored top first (DDS order) while Unity's v runs bottom-up: flip the quad vertically about its centre
            GUIUtility.ScaleAroundPivot(new Vector2(1, -1), screen.center);
            GUI.color = Color.white;
            WorldDraw.DrawTextureWithTexCoords(screen, t, new Rect(0, 0, d.width / (float)t.width, d.height / (float)t.height));
            GUI.matrix = cm;
            return true;
        }
    }
}
