using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v73 (user: 나벨 2페이즈 넘어가는 연출). Source timeline, seconds from the phase-1 kill (server tick clock):
    //  nabel_1phase last.act on Last.ani (100ms x10, 300,100,300,100,500,4550,...):
    //   0.0 last motion | 1.0 Glitch_1 teleport out (14 x 50ms) + move to the map's right | 1.4 Glitch_1 again (arrival)
    //   1.7 MainScene_00 (1SceneBG, 12 x 50ms, screen) | 2.3 MainScene_06 (2Scene_Main, 91 frames) | 6.85 [FLASH SCREEN]
    //   black 1000ms + MOVE MAP to the phase-2 map
    //  nabel_2phase incoming.act on Landing_07.ani from 7.85: flash off (150ms), +0.5 FallBodyFrame 0-1 then Nabel2_Phase
    //   37,36,35,34 x6 -> 33; +0.5 Smoke010 / NabelTextureLine / NabelParticle / 2PhaseLandWave; players held.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            readonly Dictionary<string, Sheet> n2l = new Dictionary<string, Sheet>();
            bool n2lLoaded;
            readonly Dictionary<string, BkEffect> n2lLater = new Dictionary<string, BkEffect>();

            // 2026-11-20: soon = the arena's look-ahead call (not the cinematic itself): queue the atlases on the worker pool instead of decoding
            //  them in one frame (the 7950 x 1358 scene background alone took 0.5-1.3 s at a QA start into phase 2)
            void LoadNabelPhase2Landing(bool soon = false)
            {
                if (n2lLoaded)
                {
                    return;
                }

                n2lLoaded = true;
                var doc = Resources.Load<TextAsset>("NabelPhase2Landing/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    string key = e.id.Substring(4);
                    var c = e;

                    if (soon && atlasPoolOn && A.inGame && !A.sheets.ContainsKey(c.resource) && !atlasMissing.Contains(c.resource))
                    {
                        n2lLater[key] = c;
                        A.RequestAtlas(
                            c.resource,
                            _ =>
                        {
                            n2l[key] = A.GetSheet(c.resource, c.width, c.height, c.frames);
                            n2lLater.Remove(key);
                        });
                    }
                    else
                    {
                        n2l[key] = A.GetSheet(e.resource, e.width, e.height, e.frames);
                    }
                }
            }

            void N2lFrame(string key, int frame, Vector2 at, Vector2 pos, float scale = 1, float alpha = 1)
            {
                Sheet s;
                int row;

                if (!n2l.TryGetValue(key, out s))
                {
                    BkEffect e;

                    if (!n2lLater.TryGetValue(key, out e) || atlasJobs.ContainsKey(e.resource))
                    {
                        return; // still on the worker pool
                    }

                    s = n2l[key] = A.GetSheet(e.resource, e.width, e.height, e.frames);
                    n2lLater.Remove(key);
                } // its job had been queued by the preload: take it now
                if (s.Texture == null || !s.ByFrame.TryGetValue(frame, out row))
                {
                    return;
                }

                DrawRow(s, row, at + pos * scale, 0, 0, scale, new Color(1, 1, 1, alpha));
            }

            // Index of the n-th frame of a 50 ms clip (count frames), or -1 once it has ended.
            static int Clip50(float age, int count) => age < 0 ? -1 : Mathf.FloorToInt(age * 20) < count ? Mathf.FloorToInt(age * 20) : -1;

            internal void DrawNabelPhase2Source(float t)
            {
                LoadNabelPhase2Landing();
                A.LoadNabelCinematic();
                var nabel = A.ScreenPoint(A.sim.Boss.Position);
                var arrival = A.ScreenPoint(new ProjectDawn.Combat.RaidVector(3.2f, .6f));

                if (t < 1.7f)
                {
                    A.TransitionFloor(A.nabelFloors[2]);
                    A.TransitionParty();

                    if (t < 1f)
                    {
                        A.DrawEffect("nabel_cast", t, nabel, 1.25f, -1, Color.white, true);
                    }

                    int g = Clip50(t - 1f, 14);

                    if (g >= 0)
                    {
                        N2lFrame("glitch1", g, nabel, new Vector2(-133, -170));
                    }

                    int g2 = Clip50(t - 1.4f, 14);

                    if (g2 >= 0)
                    {
                        N2lFrame("glitch1", g2, arrival, new Vector2(-133, -170));
                    }

                    A.DrawHud();
                    return;
                }

                if (t < 2.3f)
                { // MainScene_00: 1SceneBG over the whole screen
                    Sheet s;
                    int row;
                    int f = Mathf.Clamp(Mathf.FloorToInt((t - 1.7f) * 20), 0, 11);

                    if (n2l.TryGetValue("scenebg", out s) && s.Texture != null && s.ByFrame.TryGetValue(f, out row))
                    {
                        var cm = GUI.matrix;
                        GUI.matrix = cm * A.CinemaCoverMatrix(0);
                        float w = s.Rows[row + 3], h = s.Rows[row + 4], k = Mathf.Max(1280f / w, 720f / h);
                        DrawRow(
                            s,
                            row,
                            new Vector2(640 - w * k * .5f - s.Rows[row + 5] * k, 360 - h * k * .5f - s.Rows[row + 6] * k),
                            0,
                            0,
                            k,
                            Color.white);
                        GUI.matrix = cm; // 16:9 round 2: the cover of the 1280 x 720 band, then scaled to cover a wider window
                    }

                    return;
                }

                if (t < 6.85f)
                { // MainScene_06: 2Scene_Main (existing atlas, authored 20 fps)
                    if (A.DrawNabelPhase2Hd(t - 2.3f))
                    {
                        return; // 2026-12-07: source-size BC7 frames (RaidDemoApp.NabelCinematicHd.cs); the atlas below is the fallback
                    }

                    BkEffect effect;

                    if (A.fx.TryGetValue("nabel_phase2_transition", out effect))
                    {
                        var sheet = A.GetSheet(effect.resource, effect.width, effect.height, effect.frames);
                        int frame = Mathf.Clamp(Mathf.FloorToInt((t - 2.3f) * effect.fps), 0, effect.frameCount - 1), row;

                        if (sheet.Texture != null && sheet.ByFrame.TryGetValue(frame, out row))
                        {
                            var cm = GUI.matrix;
                            GUI.matrix = cm * A.CinemaCoverMatrix(40);
                            DrawRow(sheet, row, new Vector2(0, 40), 0, 0, 2, Color.white);
                            GUI.matrix = cm;
                        } // 16:9 round 2: the 1280 x 720 sheet covers a wider window (RaidDemoApp.ViewFrame.cs)
                    }

                    return;
                }

                if (t < 7.85f)
                {
                    Fill(new Rect(0, 0, 1280, 800), Color.black);
                    return;
                } // [FLASH SCREEN] black 1000 ms, MOVE MAP
                float l = t - 7.85f;
                A.TransitionFloor(A.nabelPhaseTwoFloor);
                // v114 playerhold.obj: each player hangs 1000 px above its drop point and falls after 1800 / 2000 / 2200 / 2400 ms
                //  (250 ms at 4000 px/s), with the BoomDome067 burst (scale 0.5) and [SHAKING] 7 300 on landing.
                LoadNabelPhase1();
                A.NabelCue(
                    "n2inc" + A.sim.NabelPhaseTransitionStartTick,
                    "NABEL_2ND_VO_MEET_01_2",
                    l,
                    0,
                    .8f); // incoming.act CREATE_SOUND_1
                foreach (var p in A.sim.Players)
                {
                    if (p.Departed)
                    {
                        continue;
                    }

                    float wait = RaidSimulation.NabelHoldWaitSeconds[((p.Id % 4) + 4) % 4],
                        landed = l - wait - RaidSimulation.NabelHoldFallSeconds;
                    float h = RaidSimulation.NabelHoldHeight(p.Id, l);
                    var foot = A.ScreenPoint(RaidSimulation.NabelHoldPoint(p.Id));

                    if (h < 900f)
                    {
                        var m = GUI.matrix;
                        GUI.matrix = m * Matrix4x4.Translate(new Vector3(0, -h, 0));
                        A.DrawPlayer(p);
                        GUI.matrix = m;
                    }

                    if (landed >= 0 && landed < 1.53f)
                    {
                        A.NfDraw("nf_p1x_holdland", landed, foot, .5f, 1, false);
                    }

                    if (landed >= 0 && landed < .3f)
                    {
                        A.dawnShakeUntil = Mathf.Max(A.dawnShakeUntil, Time.unscaledTime + .05f);
                        A.dawnShakePower = 7;
                    }
                }

                if (l >= .5f)
                {
                    int w = Clip50(l - .5f, 6);

                    if (w >= 0)
                    {
                        N2lFrame("wave", w, nabel, new Vector2(-765, -498), .7f, .85f);
                    }

                    int ln = Clip50(l - .5f, 12);

                    if (ln >= 0)
                    {
                        N2lFrame("line", ln, nabel, new Vector2(-825, -579), .7f);
                    }

                    float b = l - .5f;

                    if (b < .2f)
                    {
                        N2lFrame("fallbody", b < .1f ? 0 : 1, nabel, new Vector2(-350, -545), .8f);
                    }
                    else
                    {
                        int loop = Mathf.FloorToInt((b - .2f) * 10);
                        int[] seq = { 37, 36, 35, 34 };
                        N2lFrame("body", loop >= 24 ? 33 : seq[loop % 4], nabel, new Vector2(-350, -450), .8f);
                    }

                    int sm = Clip50(l - .5f, 10);

                    if (sm >= 0)
                    {
                        N2lFrame("smoke", sm, nabel, new Vector2(-322, -142), .9f);
                    }

                    int pa = Clip50(l - .5f, 15);

                    if (pa >= 0)
                    {
                        N2lFrame("particle", pa, nabel, new Vector2(-827, -608), .7f);
                    }
                }

                A.DrawHud();

                if (l < .15f)
                {
                    Fill(new Rect(0, 0, 1280, 800), new Color(0, 0, 0, 1 - l / .15f));
                }
            }
        }
    }
}
