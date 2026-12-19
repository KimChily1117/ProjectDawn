using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v107 Nabel phase 1 source pattern attack_28 -- falling spears (server: RaidSimulation.NabelPhase1.cs).
    //  Art: the original dropspear stacks of the "wind" set (weather -1), Resources/NabelPhase1 (Tools/ImportNabelFireArt.py
    //  p1spear_* + Tools/SplitNabelFieldArt.py p1). The spear hovers 300-350 px above its hover point, turned toward its
    //  floor marker ([SET CUSTOM ROTATE] o:angle, refreshed every 100 ms -- drawn every frame here); Ready 720 ms -> Loop;
    //  at warning_time 2500 ms Shoot: the flight is the clip's frame 0 (120 ms, REVERSE ACCEL), then SpearHitWind at the
    //  marker and [SHAKING] 4 300.
    // v109 attack_36 -- bottom explosion grid, and the phase-1 arena (source map 100012634, the same picture as the banish
    //  maps: Resources/NabelArena/100012635). bottomexp.obj is a [layer] [bottom] object: Start 300 ms -> LongLoop 2400 ms on
    //  the floor, then Exp ([CHANGE LAYER] NORMAL, PillarExThunder_12) over the actors with its BOTTOM copy PillarExThunder_01,
    //  [OBJECT SCALE] 0.7 and [SHAKING] 8 500 on the first Exp frame.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            readonly HashSet<int> p1GridBurst = new HashSet<int>();

            // Phase 4.5: the black base and the arena picture are GameObjects (dungeon map "nabel-side"); this draws the weather and grid effects above them.
            void DrawNabelPhase1FloorOver()
            {
                LoadNabelPhase1();
                using (A.FxSlow())
                {
                    DrawNabelWeatherFloor(); // 2026-11-21 snow area + etc_44 body effect (RaidDemoApp.NabelWeather.cs); 2026-12-03 effect playback rate (EffectPlayback.cs)
                }

                using var fxScope = A.FxSlow(); // the grid pillar effects below
                float s = RaidSimulation.NabelP1GridScale,
                    start = RaidSimulation.NabelP1GridStartSeconds,
                    loop = RaidSimulation.NabelP1GridLoopSeconds;

                foreach (var z in A.sim.Zones)
                {
                    if (!RaidSimulation.NabelP1GridZone(z) || z.RoomId != A.ViewedRoom || z.Age < 0)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint((Vector2)z.Center - (Vector2)z.Offset);
                    {
                        string sc = "grid" + z.Id;
                        A.NabelCue(sc, "R_NABEL_GRAVITY_CIRCLE_APPEAR_S", z.Age, 0, .15f);
                        A.NabelCue(sc, "R_NABEL_PILLAR_EXP_LIGHTNING_S", z.Age, start + loop, .2f);
                    }

                    if (z.Age < start)
                    {
                        A.NfDraw("nf_p1grid_start", z.Age, at, s, z.Facing, false);
                    }
                    else if (z.Age < start + loop)
                    {
                        A.NfDraw("nf_p1grid_loop", z.Age - start, at, s, z.Facing, false);
                    }
                    else
                    {
                        A.NfDraw("nf_p1grid_expfloor", z.Age - start - loop, at, s, z.Facing, false);
                    }
                }
            }

            void DrawNabelP1GridOver()
            {
                float s = RaidSimulation.NabelP1GridScale,
                    exp = RaidSimulation.NabelP1GridStartSeconds + RaidSimulation.NabelP1GridLoopSeconds;

                foreach (var z in A.sim.Zones)
                {
                    if (!RaidSimulation.NabelP1GridZone(z) || z.RoomId != A.ViewedRoom || z.Age < exp)
                    {
                        continue;
                    }

                    if (p1GridBurst.Add(z.Id) && z.Age < exp + .3f)
                    {
                        A.dawnShakeUntil = Time.unscaledTime + .5f;
                        A.dawnShakePower = 8;
                    }

                    A.NfDraw("nf_p1grid_exp", z.Age - exp, A.ScreenPoint((Vector2)z.Center - (Vector2)z.Offset), s, z.Facing, false);
                }

                if (p1GridBurst.Count > 512)
                {
                    p1GridBurst.Clear();
                }
            }
            // ---- v110 incoming (server timeline: RaidSimulation.NabelPhase1.cs "Incoming") ----
            //  0 .. 2.38 s (etc_90): black FLASH SCREEN + the cut scene Etc_90_01 at the screen centre (IC.img 1280 x 740, drawn 1:1).
            //  then etc_91 for 6.56 s: the appearance stack at the boss instead of its body, the incomingfocuscamera schedule
            //  (camera on the boss: 200 px above it and zoom 1.2, down again from 620 ms, zoom 1.0 / 0.9 / 0.8 / 1.0, released at
            //  5110 ms over 500 ms) and the wind wave at 4230 ms.
            //  Not drawn: INOUT RADIAL BLUR (560 ms from 4310 ms), the sounds, the hidden name / HP gauge before 4470 ms.
            internal float P1IncAge => A.sim == null ? -1 : A.sim.NabelP1IncomingAge(A.PresentationVisualTick);

            static float P1Step(float from, float to, float t, float at, float len, bool accel)
            {
                if (t < at)
                {
                    return from;
                }

                float k = Mathf.Clamp01((t - at) / len);

                if (accel)
                {
                    k *= k;
                }

                return Mathf.Lerp(from, to, k);
            }

            internal float NabelP1IncomingZoom
            {
                get
                {
                    float a = P1IncAge;

                    if (a < 0)
                    {
                        return 1;
                    }

                    float t = a - RaidSimulation.NabelP1IncomingCutSeconds;
                    float z = 1.2f;
                    z = P1Step(z, 1f, t, .78f, .1f, false);
                    z = P1Step(z, .9f, t, 1.45f, .1f, false);
                    z = P1Step(z, .8f, t, 3.03f, .15f, true);
                    z = P1Step(z, 1f, t, 4.31f, .1f, false);
                    return z;
                }
            }

            internal bool NabelP1IncomingFocus(out Vector2 focus, out float weight)
            {
                focus = Vector2.zero;
                weight = 0;
                float a = P1IncAge;

                if (a < 0)
                {
                    return false;
                }

                float t = a - RaidSimulation.NabelP1IncomingCutSeconds;
                float up = P1Step(
                    -200f,
                    0f,
                    t,
                    .62f,
                    .32f,
                    true); // etc_1: OFFSET 0 -200; etc_2 SlideDown: FRAME 0 1 of a 160 ms clip, ACCEL
                focus = A.ScreenPoint(A.sim.Boss.Position) + new Vector2(0, up);
                weight = t < 5.11f ? 1 : Mathf.Clamp01(1 - (t - 5.11f) / .5f); // frame 52: camera destroyed, o:restore_time 500
                return weight > 0;
            }

            bool DrawNabelP1IncomingBoss(Vector2 at)
            {
                float a = P1IncAge;

                if (a < 0)
                {
                    return false;
                }

                float t = a - RaidSimulation.NabelP1IncomingCutSeconds;

                if (t >= RaidSimulation.NabelP1IncomingBodySeconds)
                {
                    return false;
                }

                LoadNabelPhase1();
                {
                    string sc = "p1inc" + A.sim.NabelTransitionUntil;
                    float c = RaidSimulation.NabelP1IncomingCutSeconds; // etc_90 / etc_91 sound cues
                    A.NabelCue(sc, "NABEL_1PHASE_INCOMING_ST_01", a, 0);
                    A.NabelCue(sc, "NABEL_1PHASE_INCOMING_ST_02", a, c + .18f);
                    A.NabelCue(sc, "NABEL_1ST_VO_MEET_01", a, c + 1.55f, .8f);
                    A.NabelCue(sc, "NABEL_1PHASE_INCOMING_ST_03", a, c + 3.19f);
                    A.NabelCue(sc, "R_NABEL_FLOOR_WAVE_WIND_ST", a, c + 4.23f);
                    A.NabelCue(sc, "NABEL_1PHASE_INCOMING_ST_04", a, c + 4.31f);
                }

                if (t < 0)
                {
                    return true; // etc_90: nothing of the boss behind the black screen
                }

                A.NfDraw(
                    "nf_p1inc_body_b",
                    t,
                    at - new Vector2(0, A.sim.NabelBossZ),
                    1f,
                    1,
                    false); // 2026-12-07: etc_91 split by layer depth (Tools/ImportNabelHiRes.py): map-size layers under (0.5), body layers at source size, side glows over (0.5)
                A.NfDraw(
                    "nf_p1inc_body",
                    t,
                    at - new Vector2(0, A.sim.NabelBossZ),
                    1f,
                    1,
                    false); // round 7 (user): the body stack at the mob's floating height (o:const_nabel_height 50 = NabelBossZ) like the body clips, so it does not jump at the end // ReadyIncoming: [SET DIRECTION] RIGHT
                A.NfDraw("nf_p1inc_body_f", t, at - new Vector2(0, A.sim.NabelBossZ), 1f, 1, false);

                if (t >= 4.23f)
                {
                    A.NfDraw("nf_p1inc_wind", t - 4.23f, at, 1f, 1, false);
                }

                A.NabelRadialBlur(
                    t,
                    4.31f,
                    .56f,
                    12f,
                    12f,
                    at - new Vector2(0, 50),
                    1f); // etc_91 frame 46 ShowBlur: 560 ms, PARAM 12 12 x y z+50 1.0
                return true;
            }

            internal void DrawNabelP1IncomingScreen()
            {
                float a = P1IncAge;

                if (a < 0 || a >= RaidSimulation.NabelP1IncomingCutSeconds)
                {
                    return;
                }

                LoadNabelPhase1();
                Fill(
                    new Rect(-400, -300, 2080, 1400),
                    Color.black); // FLASH SCREEN 0 / 5000 / 150 RGBA 0 0 0 255, switched off at etc_91 frame 0
                                  // 2026-12-06 16:9 round 2: the cut is the original 1067 x 600 screen (the whole screen in the original 16:9 mode); a 16:9 window shows it
                                  //  over the whole window like the ultimate cut-ins (RaidDemoApp.UltimateCutscene.cs), 16:10 and narrower keep the old x 1 size
                var view = GUI.matrix;

                if (WindowViewW > 1280.5f)
                {
                    float k = Mathf.Min(WindowViewW / 1067f, 800f / 600f);
                    var pv = new Vector3(640f, 400f, 0);
                    GUI.matrix = view * Matrix4x4.TRS(pv, Quaternion.identity, new Vector3(k, k, 1)) * Matrix4x4.Translate(-pv);
                    A.cinemaCoverFrame = Time.frameCount;
                }

                A.NfDraw("nf_p1inc_cut", a, new Vector2(640, 400), 1f, 1, false);
                GUI.matrix = view;
            }
            // v110 preload: the Nabel atlases (field, phase 1, phase 2: about 1.5 GB decoded) used to be read in one go the first
            //  time Nabel's room was drawn -- a 7-9 s freeze that would now swallow the incoming. They are read one atlas per frame
            //  from the start of the raid instead (back to back in the base camp, where a progress line is shown; one every half
            //  second anywhere else; never during the incoming or a phase change). The on-demand loaders stay as a fallback and only read what is still missing.
            List<BkEffect> nabelPreload;
            int nabelPreloadIndex;
            float nabelPreloadNext;

            internal void UpdateNabelPreload()
            {
                if (QaHeadlessDummy || A.sim == null || !A.sim.IsNabel || !A.inGame || A.net == null || !A.net.IsDawn)
                {
                    return;
                }

                if (nabelPreload == null)
                {
                    nabelPreload = new List<BkEffect>();

                    foreach (var name in new[]
                    {
                        "NabelField/manifest",
                        "NabelEldir2/manifest",
                        "NabelPhase1/manifest",
                        "NabelFire/manifest",
                        "NabelP1Body/manifest"
                    })
                    { // 2026-11-21 + phase-1 body atlas
                        var doc = Resources.Load<TextAsset>(name);

                        if (doc == null)
                        {
                            continue;
                        }

                        var d = JsonUtility.FromJson<NfDoc>(doc.text);

                        if (d.effects != null)
                        {
                            nabelPreload.AddRange(d.effects);
                        }

                        if (name == "NabelFire/manifest" && d.clips != null)
                        {
                            foreach (var c in d.clips)
                            {
                                A.nfClips[c.name] = c;
                            }
                        }
                    }
                }

                if (nabelPreloadIndex >= nabelPreload.Count)
                {
                    return;
                }

                if (A.sim.NabelP1IncomingAge(A.sim.TickIndex) >= 0 || A.sim.NabelPhaseTransitionActive)
                {
                    return;
                }

                bool quiet = A.sim.NabelInCamp; // the base camp has nothing to fight: read back to back there, slowly anywhere else
                if (!quiet && Time.unscaledTime < nabelPreloadNext)
                {
                    return;
                }

                nabelPreloadNext = Time.unscaledTime + .5f;
                var e = nabelPreload[nabelPreloadIndex++];
                A.fx[e.id] = e;

                // v162: the decode runs on a worker thread; the sheet is registered when its pixels are uploaded (no stalled frame)
                if (atlasPoolOn && !A.sheets.ContainsKey(e.resource) && !atlasMissing.Contains(e.resource))
                {
                    A.RequestAtlas(e.resource, _ => A.GetSheet(e.resource, e.width, e.height, e.frames));
                    nabelPreloadNext = Time.unscaledTime + (A.AtlasPending > 6 ? .5f : 0f);
                }
                else
                {
                    A.GetSheet(e.resource, e.width, e.height, e.frames);
                }

                if (nabelPreloadIndex >= nabelPreload.Count)
                {
                    A.nabelFieldArtLoaded = nabelPhase1ArtLoaded = A.nabelEldir2Loaded = A.nfLoaded = true;
                    Debug.Log("[NABEL_PRELOAD] atlases=" + nabelPreload.Count);
                }
            }
            // 2026-12-06: the self-made "전투 리소스 준비 중 n / m" camp label is removed (no original string; the 4.9 loading map already covers the preload)
            bool nabelPhase1ArtLoaded;
            readonly HashSet<int> p1SpearLanded = new HashSet<int>();

            void LoadNabelPhase1()
            {
                if (nabelPhase1ArtLoaded)
                {
                    return;
                }

                nabelPhase1ArtLoaded = true;
                var doc = Resources.Load<TextAsset>("NabelPhase1/manifest");

                if (doc == null)
                {
                    return;
                }

                foreach (var e in JsonUtility.FromJson<NfDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                } // 2026-11-20 queued, not decoded in one frame
            }

            // Floor warnings of the marker: CIRCLE hit_dist*2 (300 px) for warning_time, and a gauge-less copy of 300 * chase / warning.
            bool DrawNabelP1SpearWarning(AttackZone z, Vector2 at)
            {
                if (!RaidSimulation.NabelP1SpearZone(z))
                {
                    return false;
                }

                int tone = z.GuardCue == 2 ? 1 : 0;
                float d = z.Radius * 112,
                    chase = z.TargetId < 0
                    ? RaidSimulation.NabelP1SpearWarnSeconds
                    : RaidSimulation.NabelP1SpearChaseSeconds;
                A.DrawSimpleWarningCircle(at, d, A.WarningFrameAge(z), RaidSimulation.NabelP1SpearWarnSeconds, .2f, tone);
                A.DrawSimpleWarningCircle(
                    at,
                    d * chase / RaidSimulation.NabelP1SpearWarnSeconds,
                    A.WarningFrameAge(z),
                    RaidSimulation.NabelP1SpearWarnSeconds,
                    .2f,
                    tone,
                    true);
                return true;
            }

            void DrawNabelP1Spears()
            {
                if (A.sim == null || !A.sim.NabelPhase1Active)
                {
                    return;
                }

                using var fxScope = A.FxSlow(); // 2026-12-03 effect playback rate: grid pillar exp, weather front, spears' effects (EffectPlayback.cs)
                LoadNabelPhase1();
                DrawNabelP1GridOver();
                DrawNabelWeatherFront(); // 2026-11-21 etc_44 ready / active effects
                float warn = RaidSimulation.NabelP1SpearWarnSeconds, fly = RaidSimulation.NabelP1SpearFlySeconds;

                foreach (var z in A.sim.Zones)
                {
                    if (!RaidSimulation.NabelP1SpearZone(z) || z.RoomId != A.ViewedRoom || z.SourceAction != 1 || z.Age < 0)
                    {
                        continue;
                    }

                    var floor = A.ScreenPoint(z.Center);
                    var hover = A.ScreenAt(z.HalfSize, z.Offset.y);
                    {
                        string sc = "spear" + z.Id;
                        A.NabelCue(sc, "R_NABEL_SPEAR_APPEAR_S", z.Age, 0, .3f);
                        A.NabelCue(sc, "R_NABEL_SPEAR_FLYBY_S", z.Age, warn, .35f);
                        A.NabelCue(sc, "R_NABEL_SPEAR_WIND_EXP", z.Age, warn + fly, .4f);
                    }
                    float deg;
                    MapLen(z.HalfSize, z.Offset.y, z.Center, 0, out deg); // v192h hover -> floor angle in map px
                    if (z.Age < warn + fly)
                    {
                        Vector2 at = hover;
                        string id;
                        float clip;
                        bool loop = false;

                        if (z.Age < .72f)
                        {
                            id = "nf_p1spear_ready";
                            clip = z.Age;
                        }
                        else if (z.Age < warn)
                        {
                            id = "nf_p1spear_loop";
                            clip = z.Age - .72f;
                            loop = true;
                        }
                        else
                        {
                            id = "nf_p1spear_shoot";
                            clip = z.Age - warn;
                            float t = Mathf.Clamp01(clip / fly);
                            t = 1 - (1 - t) * (1 - t);
                            at = Vector2.Lerp(hover, floor, t);
                        } // REVERSE ACCEL
                        var saved = GUI.matrix;
                        RotateLocal(deg, at);
                        A.NfDraw(id, clip, at, 1f, 1, loop);
                        GUI.matrix = saved; // v128: camera-safe pivot
                        continue;
                    }

                    float hit = z.Age - warn - fly;

                    if (p1SpearLanded.Add(z.Id) && hit < .3f)
                    {
                        A.dawnShakeUntil = Time.unscaledTime + .3f;
                        A.dawnShakePower = 4;
                    } // ToDestroy: [SHAKING] 4 300
                    if (hit < .96f)
                    {
                        A.NfDraw("nf_p1spear_hit", hit, floor, 1f, 1, false);
                    }
                }

                if (p1SpearLanded.Count > 512)
                {
                    p1SpearLanded.Clear();
                }
            }
        }
    }
}
