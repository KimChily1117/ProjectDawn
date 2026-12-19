using ProjectDawn.View;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v91 "죽음의 안식" (Fire_Main_0) presentation: every picture is the object's own original stack (Tools/AlsCompose.py).
    //   Nabel_Clone        Start / Incoming / CreateBuilding / Loop / RapidFire / ThrowBigMeteor / EraseAll / BackIn motions at
    //                      MAP (770, 200), z 500 -> 100 ([CHANGE LAYER] CLOSEBACK: behind the actors)
    //   FireMainBuilding   Start (MainDefenceFalling) -> Loop.ani + SafeZoneLoop_00 floor marker (its shelter rect) ->
    //                      SafeZoneLoop during the meteor -> End / MeteorExp1; status gauge HpBar/GaugeFrame + Gauge at
    //                      OFFSET (-90,-300) for keys 0 2 and (60,-300) for keys 1 3, fill = c:fire_main_building / max
    //   FireBullet         Start/EjectLine_Far rotated by o:far_line_angle from the clone (y - 50), BottomExp / BuildingExp
    //   BulletTarget / MeteorTarget   Effect/TargetMark_00 (z 50) + WarningBox_LineUp2 on the player
    //   BigMeteor          Start -> AttributeFire loop (OBJECT SCALE 3.0 in 1800 ms) -> CenterExp/FinishExFire_Back00
    //   RepairKit          Wait/FixFragA|B|C, RepairMode/PlayerFix on the carrier, Repair/FixDefenceBig, End/FixObjectEnd
    //   FireMain0FinishProduction   Effect/FireRelease_14 during EraseAll
    //  Not shown: the 2000 / 3000 ms cast gauge over a targeted player, FLASH SCREEN, SHAKING, the ReflectExp ricochets.
    //  The meteor and kit SPLINE / PARABOLA paths are drawn as straight lines (the engine's spline is not reproduced).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            internal const int M0R = RaidSimulation.NabelM0Rec;
            bool M0Any => A.sim != null && A.sim.IsNabel && A.sim.NabelM0 != null && A.sim.NabelM0Active;
            internal float M0PhaseAge => (A.sim.TickIndex - A.sim.NabelM0[2]) / 60f;

            Vector2 M0Pillar(int k) => A.ScreenPoint(NabelArena.ToWorld(
                RaidSimulation.NabelM0PillarPos[k * 2],
                RaidSimulation.NabelM0PillarPos[k * 2 + 1]));

            Vector2 M0ClonePoint()
            {
                int ph = A.sim.NabelM0[1];
                float z = ph <= 1
                    ? 500
                    : ph == 2 ? 500 - 400 * Mathf.Pow(Mathf.Clamp01(M0PhaseAge / 1.2f), 2) : 100; // Incoming: z -400, ACCEL, 1200 ms
                return A.ScreenPoint(NabelArena.ToWorld(770, 200)) - new Vector2(0, z);
            }

            void NfDrawFrac(string id, Vector2 point, float frac, float sourceScale = 1f)
            {
                BkEffect e;

                if (!A.fx.TryGetValue(id, out e) || Event.current.type != EventType.Repaint || A.nfPremul == null)
                {
                    return;
                }

                var sh = A.GetSheet(e.resource, e.width, e.height, e.frames);
                int row;

                if (sh.Texture == null || !sh.ByFrame.TryGetValue(0, out row))
                {
                    return;
                }

                var r = sh.Rows;
                float k = A.NfK(id) * sourceScale, w = r[row + 3] * Mathf.Clamp01(frac);
                WorldDraw.DrawTexture(new Rect(point.x + r[row + 5] * k, point.y + r[row + 6] * k, w * k, r[row + 4] * k), sh.Texture,
                 new Rect(
                     r[row + 1] / (float)sh.Width,
                     1f - (r[row + 2] + r[row + 4]) / (float)sh.Height,
                     w / sh.Width,
                     r[row + 4] / (float)sh.Height), 0, 0, 0, 0, Color.white, A.nfPremul);
            }
            static readonly string[] M0CloneFx =
            {
                null,
                "nf_m0_clone_start",
                "nf_m0_clone_in",
                "nf_m0_clone_build",
                "nf_m0_clone_loop",
                "nf_m0_clone_fire",
                "nf_m0_clone_meteor",
                "nf_m0_clone_meteor",
                "nf_m0_clone_erase",
                "nf_m0_clone_back"
            };

            // Behind the actors: the clone, pillars with their shelter marker and gauge, waiting kits, target lines.
            void DrawNabelFireMain0Floor()
            {
                if (!M0Any)
                {
                    return;
                }

                A.LoadNabelFire();
                int ph = A.sim.NabelM0[1];
                float age = M0PhaseAge;
                var o = A.sim.NabelM0Obj;

                if (ph >= 1 && ph <= 9)
                {
                    var c = M0ClonePoint();
                    bool loop = ph == 4 || ph == 5 || ph == 6 || ph == 7;
                    A.NfDraw(M0CloneFx[ph], age, c, 1, 1, loop);
                }

                for (int k = 0; k < 4; k++)
                {
                    int value = A.sim.NabelM0Pillar[k * 3], state = A.sim.NabelM0Pillar[k * 3 + 1];

                    if (state == 0)
                    {
                        continue;
                    }

                    var at = M0Pillar(k);
                    float sa = (A.sim.TickIndex - A.sim.NabelM0Pillar[k * 3 + 2]) / 60f;
                    int facing = k % 2 == 0 ? -1 : 1; // keys 0 2 LEFT, 1 3 RIGHT
                    if (state == 1)
                    {
                        A.NfDraw("nf_m0_pillar_fall", sa, at, 1, facing, false);
                        continue;
                    }

                    if (state == 3)
                    {
                        A.NfDraw("nf_m0_pillar_end", sa, at, 1, facing, false);
                        continue;
                    }

                    bool meteor = ph == 6;

                    if (meteor)
                    {
                        if (age < .3f)
                        {
                            A.NfDraw("nf_m0_safe_start", age, at, 1, 1, false);
                        }

                        A.NfDraw("nf_m0_pillar_safe", age, at, 1, facing, true);
                    }
                    else
                    {
                        A.NfDraw("nf_m0_pillar_loop", sa, at, 1, facing, true);
                    }

                    A.NfDraw("nf_m0_safe_loop", sa, at, 1, 1, true);
                    // DRAW STATUS GAUGE: the frame / fill images at their own size ([GAUGE ANI OFFSET] 2 2 = the unscaled inset between
                    //  GaugeFrame POS -30,-4 and Gauge POS -28,-2); the ANI's IMAGE RATE 3 is not applied (reference footage: ~60 px bars).
                    var g = at + new Vector2(k % 2 == 0 ? -90 : 60, -300);
                    A.NfDraw("nf_m0_gauge_frame", 0, g, 1f / 3f, 1, true);
                    NfDrawFrac("nf_m0_gauge", g, value / 100f, 1f / 3f);
                }

                for (int b = 0; b + M0R <= o.Count; b += M0R)
                {
                    if ((int)o[b] != 2)
                    {
                        continue;
                    }

                    int state = (int)o[b + 4];
                    float sa = (A.sim.TickIndex - (int)o[b + 5]) / 60f;
                    string look = (int)o[b + 10] == 0 ? "nf_m0_kit_a" : (int)o[b + 10] == 1 ? "nf_m0_kit_b" : "nf_m0_kit_c";
                    var to = A.ScreenPoint(NabelArena.ToWorld(o[b + 2], o[b + 3]));

                    if (state == 0)
                    {
                        var from = A.ScreenPoint(NabelArena.ToWorld(o[b + 8], o[b + 9]));
                        float t = Mathf.Clamp01(sa / .5f);
                        A.NfDraw(look, sa, Vector2.Lerp(from, to, t) - new Vector2(0, Mathf.Sin(t * Mathf.PI) * 150), 1, 1, true);
                    }
                    else if (state == 1)
                    {
                        A.NfDraw(look, sa, to, 1, 1, true);
                    }
                    else if (state == 4)
                    {
                        A.NfDraw("nf_m0_kit_end", sa, to, 1, 1, false);
                    }
                }

                for (int m = 0; m < 3; m++)
                { // WarningBox_LineUp2 under a targeted player
                    bool on = m < 2 ? (A.sim.NabelM0[12] & 1) != 0 : (A.sim.NabelM0[12] & 2) != 0;
                    int id = A.sim.NabelM0[4 + m];

                    if (!on || id < 0 || id >= A.sim.Players.Count || (m == 1 && id == A.sim.NabelM0[4]))
                    {
                        continue;
                    }

                    A.NfDraw(
                        "nf_m0_mark_line",
                        (A.sim.TickIndex - A.sim.NabelM0[13]) / 60f,
                        A.ScreenPoint(A.sim.Players[id].Position),
                        1,
                        1,
                        true);
                }
            }

            // Above the actors: bullets, explosions, target marks, the meteor, carried kits, the erase production.
            void DrawNabelFireMain0Over()
            {
                if (A.sim == null || !A.sim.IsNabel || NabelBanViewing)
                {
                    return;
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelM0BulletFloor")
                    {
                        A.LoadNabelFire();
                        A.NfDraw("nf_m0_bullet_floor", e.Age, A.ScreenPoint(e.Position), 1, 1, false);
                    }
                    else if (e.Kind == "NabelM0BulletPillar")
                    {
                        A.LoadNabelFire();
                        A.NfDraw("nf_m0_bullet_pillar", e.Age, A.ScreenAt(e.Position, 140), 1, 1, false);
                    } // wait.act TELEPORT z rr(80,200)
                    else if (e.Kind == "NabelM0MeteorCentre")
                    {
                        A.LoadNabelFire();
                        A.NfDraw("nf_m0_meteor_exp", e.Age, A.ScreenAt(e.Position, 100), 1, 1, false);
                    }
                    else if (e.Kind == "NabelM0MeteorPillar")
                    {
                        A.LoadNabelFire();
                        A.NfDraw("nf_m0_pillar_meteor", e.Age, A.ScreenPoint(e.Position), 1, 1, false);
                    }
                    else if (e.Kind == "NabelM0Repair")
                    {
                        A.LoadNabelFire();
                        A.NfDraw("nf_m0_kit_repair", e.Age, A.ScreenPoint(e.Position), 1, 1, false);
                    }
                }

                if (!M0Any)
                {
                    return;
                }

                A.LoadNabelFire();
                int ph = A.sim.NabelM0[1];
                float age = M0PhaseAge;
                var o = A.sim.NabelM0Obj;
                var clone = M0ClonePoint();

                for (int b = 0; b + M0R <= o.Count; b += M0R)
                {
                    int type = (int)o[b];

                    if (type == 1)
                    { // FireBullet start.act: EjectLine_Far, SET ROTATE o:far_line_angle, 950 ms
                        float sa = (A.sim.TickIndex - (int)o[b + 6]) / 60f;

                        if (sa < 0)
                        {
                            continue;
                        }

                        var from = clone + new Vector2(0, 50);
                        var saved = GUI.matrix;

                        if (o[b + 8] < 0)
                        {
                            GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), from);
                        }

                        RotateLocal(-o[b + 7], from);
                        A.NfDraw("nf_m0_bullet_far", sa, from, 1, 1, false);
                        GUI.matrix = saved;
                    }
                    else if (type == 2)
                    {
                        int state = (int)o[b + 4];
                        float sa = (A.sim.TickIndex - (int)o[b + 5]) / 60f;

                        if (state == 2)
                        {
                            int id = (int)o[b + 6];

                            if (id >= 0 && id < A.sim.Players.Count)
                            {
                                A.NfDraw("nf_m0_kit_carry", sa, A.ScreenPoint(A.sim.Players[id].Position), 1, 1, true);
                            }
                        }
                        else if (state == 3)
                        {
                            int k = (int)o[b + 7];
                            var from = A.ScreenPoint(NabelArena.ToWorld(o[b + 8], o[b + 9]));
                            string look = (int)o[b + 10] == 0 ? "nf_m0_kit_a" : (int)o[b + 10] == 1 ? "nf_m0_kit_b" : "nf_m0_kit_c";
                            float t = Mathf.Clamp01(sa);
                            A.NfDraw(
                                look,
                                sa,
                                Vector2.Lerp(from, M0Pillar(k) - new Vector2(0, 125), t) - new Vector2(0, Mathf.Sin(t * Mathf.PI) * 120),
                                1,
                                1,
                                true);
                        }
                    }
                }

                for (int m = 0; m < 3; m++)
                { // TargetMark_00 at z 50
                    bool on = m < 2 ? (A.sim.NabelM0[12] & 1) != 0 : (A.sim.NabelM0[12] & 2) != 0;
                    int id = A.sim.NabelM0[4 + m];

                    if (!on || id < 0 || id >= A.sim.Players.Count || (m == 1 && id == A.sim.NabelM0[4]))
                    {
                        continue;
                    }

                    A.NfDraw(
                        "nf_m0_mark",
                        (A.sim.TickIndex - A.sim.NabelM0[13]) / 60f,
                        A.ScreenAt(A.sim.Players[id].Position, 50),
                        1,
                        1,
                        true);
                }

                if (ph == 6)
                { // BigMeteor: created at 3000 ms (clone y - 150), start.act 100 ms, then 2000 ms to the pillar or the centre (z 100)
                    int ms = A.sim.NabelM0[9];
                    var from = clone - new Vector2(0, 150 * .29f);

                    if (ms == 0 && age >= 3f)
                    {
                        A.NfDraw("nf_m0_meteor_start", age - 3f, from, 1, 1, false);
                    }
                    else if (ms == 1 || ms == 2)
                    {
                        float t = Mathf.Clamp01((A.sim.TickIndex - A.sim.NabelM0[10]) / 120f);
                        var dest = (ms == 1
                            ? M0Pillar(A.sim.NabelM0[11])
                            : A.ScreenPoint(NabelArena.ToWorld(NabelArena.CenterX, NabelArena.CenterY))) - new Vector2(0, 100);
                        A.NfDraw(
                            "nf_m0_meteor_fly",
                            t * 2f,
                            Vector2.Lerp(from, dest, t),
                            Mathf.Lerp(1, 3, Mathf.Clamp01(t * 2f / 1.8f)),
                            1,
                            true);
                    }
                }

                if (ph == 8)
                {
                    A.NfDraw("nf_m0_erase", age, clone + new Vector2(0, 50), 1, 1, false);
                }
            }
            // phase 5i: 14 lines moved to RaidDemoApp.NabelBots.cs
        }
    }
}
