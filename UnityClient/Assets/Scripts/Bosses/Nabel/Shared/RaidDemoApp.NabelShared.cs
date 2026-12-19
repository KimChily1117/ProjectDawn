using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
using ProjectDawn.View;
namespace DnfRaidDemo
{
    // Phase 5i: Nabel pieces that stay in RaidDemoApp when the Nabel code moved to Scripts/Bosses/Nabel (NabelPresenter): the Nabel input
    //  latches, the raid art loader and floors (also the cinematics), and the source-effect helpers of the fire import (NfDraw / NfK /
    //  DrawPremulFrame / SheetSoon / LoadNabelFire), which Eldir, Anima, the prototype, Bakal, the jobs and the HUD use too.
    public sealed partial class RaidDemoApp
    {
        // from NabelPresenter.Fire.cs (phase 5i: shared, stays in RaidDemoApp)
        [Serializable]
        class NfClip
        {
            public string name;
            public int[] frames, delays, alpha;
            public float[] px, py;
            public bool loop;
        }

        [Serializable]
        class NfDoc
        {
            public BkEffect[] effects;
            public NfClip[] clips;
        }
        readonly Dictionary<string, NfClip> nfClips = new Dictionary<string, NfClip>();
        bool nfLoaded, nfSharedLoaded;
        // from NabelPresenter.Fire.cs (phase 5i: shared, stays in RaidDemoApp)
        // v89 (user: 색감도 같은 색감으로): effects composed from the whole original .ani.als stack are stored premultiplied
        //  (normal + LINEARDODGE layers in one texture, Tools/AlsCompose.py) and drawn with Blend One OneMinusSrcAlpha.
        Material nfPremul;

        bool DrawPremulFrame(BkEffect effect, Sheet sheet, int row, Vector2 point, float scale, int facing, Color color, float clipRight = float.PositiveInfinity)
        {
            if (Event.current.type != EventType.Repaint)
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

            var saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), point);
            }

            var r = sheet.Rows;
            var screen = new Rect(
                point.x + (r[row + 5] - effect.anchor[0]) * scale,
                point.y + (r[row + 6] - effect.anchor[1]) * scale,
                r[row + 3] * scale,
                r[row + 4] * scale);
            var uv = new Rect(
                r[row + 1] / (float)sheet.Width,
                1f - (r[row + 2] + r[row + 4]) / (float)sheet.Height,
                r[row + 3] / (float)sheet.Width,
                r[row + 4] / (float)sheet.Height);
            // Clip in local image space before rotation. Keep the atlas origin and
            // texel density intact, including frames with negative leading offsets.
            if (clipRight < screen.xMax)
            {
                float width = Mathf.Max(0f, clipRight - screen.xMin);
                uv.width *= width / screen.width;
                screen.width = width;
            }
            if (screen.width > 0f) WorldDraw.DrawTexture(screen, sheet.Texture, uv, 0, 0, 0, 0, color, nfPremul);
            GUI.matrix = saved;
            return true;
        }

        // Draw scale for a source-space scale: the atlas stores the effect at manifest "scale" (0.6 when absent).
        float NfK(string id)
        {
            BkEffect e;
            return fx.TryGetValue(id, out e) && e.scale > 0 ? 1f / e.scale : 1f / .6f;
        }

        bool NfDraw(
            string id,
            float age,
            Vector2 point,
            float sourceScale,
            int facing,
            bool loop,
            float duration = 0f) => DrawEffect(id, age, point, sourceScale * NfK(id), facing, Color.white, loop, duration);

        void LoadNabelFire()
        {
            // Equipment asks for the shared manifest even with no active set object.
            // Keep every binding available, but only warm equipment and status art in
            // the forest. A later Nabel entry must still run its full preload.
            bool sharedOnly = sim != null && sim.IsErgon && !legacyStream;
            if (nfLoaded || (sharedOnly && nfSharedLoaded)) return;
            var doc = Resources.Load<TextAsset>("NabelFire/manifest");

            if (doc == null)
            {
                return;
            }

            var d = JsonUtility.FromJson<NfDoc>(doc.text);
            nfSharedLoaded = true;
            nfLoaded = !sharedOnly;
            foreach (var e in d.effects)
            {
                fx[e.id] = e;
                if (!sharedOnly || e.id.StartsWith("nf_eq_", StringComparison.Ordinal)
                    || e.id.StartsWith("nf_st_", StringComparison.Ordinal)) SheetSoon(e);
            }

            foreach (var c in d.clips)
            {
                nfClips[c.name] = c;
            }
        }

        // 2026-11-20 (raid start freeze -> HostProposalOmissions): the manifest loaders (Nabel fire / field / Eldir2 / phase 1, Anima body /
        //  mechanics, Eldir numbers + scan, Nabel guard HUD / phase-2 extras, corridor) used to decode every atlas of a manifest on the main
        //  thread the first time anything of it was drawn (a QA start straight into Nabel read ~70 atlases in one frame: 4.3 s on the host).
        //  With the atlas pool on they now queue the missing atlases on the worker pool (registered when uploaded); an atlas a frame really
        //  draws is still read at once by DrawEffect -> GetSheet (unchanged), so no effect is skipped. Only once the raid runs (inGame): on the
        //  loading screen the old one-go read is wanted (it finishes there; queued it would crowd the raid preload out -- run dmgC3).
        void SheetSoon(BkEffect e)
        {
            if (atlasPoolOn && inGame && !sheets.ContainsKey(e.resource) && !atlasMissing.Contains(e.resource))
            {
                RequestAtlas(e.resource, _ => GetSheet(e.resource, e.width, e.height, e.frames));
            }
            else
            {
                GetSheet(e.resource, e.width, e.height, e.frames);
            }
        }
        // from NabelPresenter.Raid.cs (phase 5i: shared, stays in RaidDemoApp)
        bool nabelGuardPressed, nabelArtLoaded, nabelSpecialPressed, nabelTimingPressed;
        Texture2D animaSplitWarningRing;
        Texture2D[] nabelFloors = new Texture2D[3];
        Texture2D[] namedPhaseTwoFloors = new Texture2D[2];

        string NabelActor => (sim.NabelStage == 0
            ? "anima"
            : sim.NabelStage == 1 ? "eldir" : "nabel") + (sim.NabelBossPhase == 2 ? "2" : "");

        void LoadNabelArt()
        {
            if (nabelArtLoaded)
            {
                return;
            }

            nabelArtLoaded = true;
            LoadNabelCinematic();
            AnimaView.LoadAnimaSlashArt();
            LoadAnimaMechanicArt();
            SectorMask(RaidSimulation.AnimaLureAngleDegrees);

            if (animaSplitWarningRing == null)
            {
                animaSplitWarningRing = Radial(256, .975f, false);
            }

            var guard = Resources.Load<TextAsset>("NabelGuardHud/manifest");

            if (guard != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(guard.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }

            var patterns = Resources.Load<TextAsset>("BossPatternVfx/manifest");

            if (patterns != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(patterns.text).effects)
                {
                    fx[e.id] = e;
                }
            }

            var detail = Resources.Load<TextAsset>("AnimaMotionDetails/manifest");

            if (detail != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(detail.text).effects)
                {
                    fx[e.id] = e;
                }
            }

            var first = Resources.Load<TextAsset>("AnimaFirstMechanics/manifest");

            if (first != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(first.text).effects)
                {
                    fx[e.id] = e;
                }
            }

            var a = Resources.Load<TextAsset>("NabelExpansion/manifest");

            if (a != null)
            {
                var doc = JsonUtility.FromJson<BkDoc>(a.text);

                foreach (var e in doc.effects)
                {
                    fx[e.id] = e;
                }
            }

            var extra = Resources.Load<TextAsset>("NabelExpansionExtra/manifest");

            if (extra != null)
            {
                var doc = JsonUtility.FromJson<BkDoc>(extra.text);

                foreach (var e in doc.effects)
                {
                    fx[e.id] = e;

                    if (e.id.StartsWith("eldir2_", StringComparison.Ordinal) || e.id.StartsWith("anima2_", StringComparison.Ordinal))
                    {
                        SheetSoon(e); // 2026-11-20 queued on the atlas pool
                    }
                }
            }

            namedPhaseTwoFloors[0] = LoadAtlas("NabelExpansionExtra/anima2_stage");
            namedPhaseTwoFloors[1] = LoadAtlas("NabelExpansionExtra/eldir2_stage");
            string[] names = { "anima_stage", "eldir_stage", "nabel_floor" };

            for (int i = 0; i < 3; i++)
            {
                var data = Resources.Load<TextAsset>("NabelExpansion/" + names[i]);

                if (data != null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    DnfRaidDemo.RaidDemoApp.LoadContentPng(ref tex, data.bytes);
                    nabelFloors[i] = tex;
                }
            }
        }
    }
}
