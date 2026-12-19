using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v200: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Laser_Surge group (server RaidSimulation.ProtoLaserSurge.cs; spec
    //  Research/prototype-ai-20261115/LASER-SURGE-SPEC.md 2-5 and 9-6, NORMAL-SLASH-SPEC.md). Draws only what the server syncs: the clock zone
    //  ProtoNsClock (SourceAction 70 + action: 0 Attack_On, 1 / 2 / 3 Laser_Surge_0 / _1 / _3, 5 Attack_Off; Facing; Offset = (boss z px, 0);
    //  InnerRadius = o:Dash_Angle deg during _0; Age) and the EldirObjects kinds ProtoLaserCircle / ProtoLaserNormal / ProtoLaserBottom
    //  (pulse_bullet = ProtoPulseBullet, drawn by the v194 code; ProtoSwordDanceManager has no picture: DUMMY ANI). Clips imported unchanged
    //  (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-lasersurge-20261115/stages.json, 32 stages, ids pls_*; Attack_On / Off and Dash_Effect
    //  placement is the act script's own [CREATE ANIMATION OBJECT] / [SUB ANI] / [ADD CHAIN LINE ANI] / [CREATE SIMPLE WARNING] (action/464622,
    //  464623, 464626, pobj/586322-586331).
    //   body    the actions' BASE ANIs full_circuit_0 / _1 (LOOP) / _3 on the clock's age (original frame order / DELAY / IMAGE POS), at the boss's
    //           floor point lifted by the synced z (Pre's Stay.ani is never a clock action).
    //   _0      f0 Dash_Front_Body (TARGET 0 0 0, follows, deleted at f2 380), Boost_00 (TARGET 0 1 100, ROTATE BY DEGREE o:Dash_Angle = the clock's
    //           InnerRadius, follows), Boost_Dodge (TARGET 0 1 0, follows), BoostStartSmoke_00 (TARGET 0 0 MAP 0, BOTTOM; B0 MY OPPOSITE DIRECTION
    //           while facing right, B1 MY DIRECTION while facing left -- both = left, as the data says); f2 (380) BoostEndSmoke_00 (MAP 0, BOTTOM);
    //           f6 (1640) BoostUpSmoke_00 (MAP 0, BOTTOM); f11 (2820) CastingFront_Start_00 (TARGET 0 1 0) / CastingBack_Start_00 (TARGET 0 -1 0),
    //           NORMAL, not following.
    //   _1      ON SET ACTION CastingFront_Loop_00 / CastingBack_Loop_00 (TARGET 0 +-1 0, NORMAL, DESTROY WHEN ACTION CHANGE).
    //   _3      f0 CastingFront_End_00 / CastingBack_End_00 (same placement, DESTROY WHEN ACTION CHANGE).
    //   laser_circle  Start: LaserCircle_00 (TARGET 0 1 0, follows, CLOSEBACK); Loop ON SET ACTION: LaserCircle_Loop_00 (CLOSEBACK, DESTROY WHEN
    //           PARENT DIE only -- it stays through Ready / NormalLaser_Loop until ScreenLaser_End deletes it); NormalLaser_Ready: LaserCharge_00
    //           (CLOSEBACK, DESTROY WHEN ACTION CHANGE) + the warning BOX from (Start_X, Start_Y) along o:Normal_Laser_Angle, SIZE 2000 x 80, TIME
    //           1500, POST 2000, BG ALPHA 20, GAUGE ALPHA 30, Clositer_Red, from the warning's creation tick (NextActionTick); NormalLaser_Loop:
    //           LaserHit_00 (ME TARGET 0 0 0, NORMAL, DESTROY WHEN ACTION CHANGE) from the chain's moment; ScreenLaser_End: LaserCircle_End_00
    //           (TARGET 0 1 0, NORMAL, no DESTROY WHEN PARENT DIE: it outlives the circle's DESTROY at 720 and plays its 840 ms).
    //   chain   [ADD CHAIN LINE ANI] LaserA_Loop_00 from the circle (start, PARENT OFFSET 0 0 0) to its laser_normal (end, CK target), from the
    //           chain's creation tick (the laser's NextActionTick): [TIME] 3000 2700 = lifetime / end-point tracking (ENGINE-Q2-MOVE-GEOM 10: the
    //           shape freezes at 2700, the chain goes when either end object is gone); [CALCULATE TYPE] 1: both axes x distance / [LENGTH RATE]
    //           1300, [Y SCALE] not read; distance with [USE SCREEN POS] 1 = map x and projected (map y - z) difference (MapLen), turned by the
    //   laser_tracer_bottom  [bottom] layer: Start = Laser_Bottom.ani (no image) + SUB ANI FloorBeamCrack_00-_03 (layers -4..-1) and the animation
    //           object FloorBeamCrack_04 (TARGET 0 1 0, BOTTOM, DESTROY WHEN ACTION CHANGE); Loop = Laser_Bottom_Loop.ani (no image) + SUB
    //           FloorBeamCrack_Loop_00-_03 (layers 1..4); End = FloorBeamCrack_End_00 + SUB _End_01-_03 (layers 1..3) until the f2 DESTROY (720).
    //   laser_normal  DUMMY ANI: no picture of its own (the beam is the circle's chain); its end point leaves the room on every path -- drawn where
    //           it is ([pass all], the server's data).
    // Readings (not engine-confirmed): as v194-v199 (an effect that does not follow is placed where the boss is on the frame this client first sees
    //  its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER boss parts with the body / in the cover pass); the circles' NORMAL
    //  parts and the chain (LAYER NORMAL, owned by the circle at map y -70 / -20, above the map's top edge 200) sort behind every actor -> floor pass
    //  after the CLOSEBACK parts; LaserA_Loop_00.ani has no [LOOP] (1280 ms) and the chain lives up to 3000 ms -- how the engine plays a one-shot ANI
    //  on a chain is unread (spec [미확인 8]); it is repeated, as the Eldir arc chain; one LaserCircle_Loop_00 is drawn per circle although the
    //  data makes another one on every return to Loop (whether a second object with the same [ANIMATION ID] stacks or replaces is unread);
    //  Boost_00 facing left: turned in the boss's mirrored space as Dash_Attack (spec [미확인 9]); the tracked end point between snapshots is
    //  the synced position moved by the synced SET SPEED (TrackingOffset px / s).
    // Not drawn: background_object Attack_Loop / Attack_End (no earlier group draws background_object: kept undrawn); [MAP EDGE CLIPPING Y POS] of
    //  FLASH SCREEN; lasercharge / laserhit _timelineguide layers (no image in the data).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PlsBodyIds = { "pns_body_on", "pls_body_0", "pls_body_1", "pls_body_3", null, "pns_body_off" };
            static readonly string[] PlsCrackStart = { "pls_lb_crack_00", "pls_lb_crack_01", "pls_lb_crack_02", "pls_lb_crack_03" },
             PlsCrackLoop = { "pls_lb_loop_00", "pls_lb_loop_01", "pls_lb_loop_02", "pls_lb_loop_03" },
             PlsCrackEnd = { "pls_lb_end_00", "pls_lb_end_01", "pls_lb_end_02", "pls_lb_end_03" };
            const int ProtoLsGroupClient = RaidSimulation.ProtoLsGroup;
            const float PlsChainRate = 1300f, PlsChainAniSec = 1.28f; // [LENGTH RATE] 1300; LaserA_Loop_00.ani 1280 ms
                                                                      // ---------------- the body (actor pass; called from DrawProtoNsBody for group 7) ----------------
            int plsCapKey = -1, plsCapSlot = -1;

            bool DrawProtoLsBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 5 || PlsBodyIds[a] == null)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                PnsConverterCast(body, face, false);

                if (a == 2)
                {
                    A.AnimaClip(
                        "pls_cast_back_loop",
                        age,
                        body,
                        face,
                        1);      // _1 ON SET ACTION CastingBack_Loop_00 TARGET 0 -1 0 (behind the body)
                }
                else if (a == 3)
                {
                    A.PnsOnce("pls_cast_back_end", age, body, face, 1);    // _3 f0 CastingBack_End_00 TARGET 0 -1 0
                }

                bool drawn = A.AnimaClip(PlsBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a == 1)
                {
                    if (age < .38f)
                    {
                        A.AnimaClip(
                            "pls_dash_front_body",
                            age,
                            body,
                            face,
                            1); // f0 Dash_Body TARGET 0 0 0, follows; DELETE ANIMATION OBJECT at f2 (380)
                    }

                    float deg = clock.InnerRadius;                                   // o:Dash_Angle (Update_Angle_Right, both branches)
                    A.PnsTurned(
                        "pns_dash_boost_00",
                        age,
                        A.ScreenAt(A.sim.Boss.Position, z + 100),
                        face,
                        deg); // Boost_00 TARGET 0 1 100, ROTATE BY DEGREE, follows
                    A.PnsOnce("pns_dash_boost_dodge", age, body, face, 1);               // Boost_Dodge TARGET 0 1 0, follows
                }
                else if (a == 2)
                {
                    A.AnimaClip("pls_cast_front_loop", age, body, face, 1); // CastingFront_Loop_00 TARGET 0 1 0
                }
                else if (a == 3)
                {
                    A.PnsOnce("pls_cast_front_end", age, body, face, 1);     // CastingFront_End_00 TARGET 0 1 0
                }

                PnsConverterCast(body, face, true);

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 128 + phase;

                    if (key != plsCapKey)
                    {
                        plsCapKey = key;
                        plsCapSlot = -1;
                    }

                    if (slot != plsCapSlot)
                    {
                        plsCapSlot = slot;
                        Qa.Capture("proto-ls-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PlsAddFx(AttackZone clock)
            {
                int phase = clock.SourceAction, a = phase - 70;

                if (a != 1)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 57);
                var boss = (Vector2)A.sim.Boss.Position;
                int smokeFace = face > 0 ? -face : face; // B0 (facing right) MY OPPOSITE DIRECTION, B1 (facing left) MY DIRECTION
                if (PdaDue(age, 0, "pns_dash_booststartsmoke_00"))
                {
                    PnsAdd(baseKey + 1, "pns_dash_booststartsmoke_00", boss, 0, startTick, smokeFace, 0);                 // f0 BOTTOM MAP 0
                }

                if (PdaDue(age, 380, "pns_dash_boostendsmoke_00"))
                {
                    PnsAdd(
                        baseKey + 2,
                        "pns_dash_boostendsmoke_00",
                        boss,
                        0,
                        startTick + 380 * .06f,
                        face,
                        0);              // f2 B3 BOTTOM MAP 0
                }

                if (PdaDue(age, 1640, "pns_dash_boostupsmoke_00"))
                {
                    PnsAdd(
                        baseKey + 3,
                        "pns_dash_boostupsmoke_00",
                        boss,
                        0,
                        startTick + 1640 * .06f,
                        face,
                        0);              // f6 B4 BOTTOM MAP 0
                }

                if (PdaDue(age, 2820, "pls_cast_front_start"))
                {
                    PnsAdd(
                        baseKey + 4,
                        "pls_cast_front_start",
                        boss,
                        z,
                        startTick + 2820 * .06f,
                        face,
                        2);                     // f11 B9 TARGET 0 1 0
                }

                if (PdaDue(age, 2820, "pls_cast_back_start"))
                {
                    PnsAdd(
                        baseKey + 5,
                        "pls_cast_back_start",
                        boss,
                        z,
                        startTick + 2820 * .06f,
                        face,
                        1);                       // TARGET 0 -1 0
                }
            }

            // ---------------- per object: effects that outlive their object (called with the other ObjectFx) ----------------
            void PlsObjectFx()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoLaserCircle || o.State != 6)
                    {
                        continue;
                    }

                    PnsAdd(PnsObjKey(o, 6, 0), "pls_lc_end_00", PnsOff(o.Position, 0, 1), 0, o.StateStartTick, o.Direction < 0 ? -1 : 1, 1);
                } // ScreenLaser_End T0 B0 TARGET 0 1 0
            }

            // ---------------- floor pass, before the warnings: cracks, circles, chains (called from DrawProtoNsGround) ----------------
            void DrawProtoLsGroundParts()
            {
                var list = A.sim.EldirObjects;

                // laser_tracer_bottom ([bottom])
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoLaserBottom)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;
                    var at = A.ScreenAt(o.Position, 0);
                    float t = A.PnsAge(o);

                    if (o.State == 0)
                    {
                        for (int k = 0; k < PlsCrackStart.Length; k++)
                        {
                            A.PnsOnce(PlsCrackStart[k], t, at, face, 1);
                        }

                        A.PnsOnce("pls_lb_crack_04", t, A.ScreenAt(PnsOff(o.Position, 0, 1), 0), face, 1);
                    }                     // Start T0 B0 FloorBeamCrack_04, until the action change
                    else if (o.State == 1)
                    {
                        for (int k = 0; k < PlsCrackLoop.Length; k++)
                        {
                            A.AnimaClip(PlsCrackLoop[k], t, at, face, 1); // Loop (LOOP)
                        }
                    }
                    else
                    {
                        for (int k = 0; k < PlsCrackEnd.Length; k++)
                        {
                            A.PnsOnce(PlsCrackEnd[k], t, at, face, 1);                   // End until DESTROY at f2
                        }
                    }
                }

                // laser_circle: CLOSEBACK parts, then its NORMAL parts
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoLaserCircle)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;
                    var at = A.ScreenAt(PnsOff(o.Position, 0, 1), 0);
                    float t = A.PnsAge(o);

                    if (o.State == 0)
                    {
                        A.PnsOnce(
                            "pls_lc_circle_00",
                            t,
                            at,
                            face,
                            1);                                                       // Start ON SET ACTION
                    }
                    else if (o.State != 6)
                    {
                        A.AnimaClip(
                            "pls_lc_loop_00",
                            Mathf.Max(0, A.PnsLife(o) - ProtoLaserRules.CircleStartMs / 1000f),
                            at,
                            face,
                            1); // first Loop entry
                    }

                    if (o.State == 2)
                    {
                        A.PnsOnce(
                            "pls_lc_charge_00",
                            t,
                            at,
                            face,
                            1);                                                       // NormalLaser_Ready B0
                    }
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoLaserCircle || o.State != 3 || o.Progress != 1)
                    {
                        continue;
                    }

                    var l = PlsLaser(o.Counter);

                    if (l == null || l.NextActionTick < 0)
                    {
                        continue;                                          // ME B2 with the chain (T1)
                    }

                    A.PnsOnce(
                        "pls_lc_hit_00",
                        (A.PresentationVisualTick - l.NextActionTick) / 60f,
                        A.ScreenAt(o.Position, 0),
                        o.Direction < 0 ? -1 : 1,
                        1);
                }

                // [ADD CHAIN LINE ANI] circle -> laser_normal
                for (int i = 0; i < list.Count; i++)
                {
                    var l = list[i];

                    if (!l.Active || l.Kind != NabelObjectiveKind.ProtoLaserNormal || l.NextActionTick < 0)
                    {
                        continue;
                    }

                    var c = PlsCircle(l.OwnerId);

                    if (c == null)
                    {
                        continue;                                                              // either end gone -> no chain
                    }

                    float life = (A.PresentationVisualTick - l.NextActionTick) / 60f;

                    if (life < 0 || life > ProtoLaserRules.ChainLifeMs / 1000f)
                    {
                        continue;
                    }

                    // end point: tracked until 2700 ms, then frozen; the synced position is at sim.TickIndex, moved by SET SPEED (px / s) to the shown time
                    float track = Mathf.Min(
                        life,
                        ProtoLaserRules.ChainTrackMs / 1000f),
                        dt = track - (A.sim.TickIndex - l.NextActionTick) / 60f;
                    var end = PnsOff(l.Position, l.TrackingOffset.x * dt, l.TrackingOffset.y * dt);
                    float deg, len = MapLen(c.Position, 0, end, 0, out deg);

                    if (len <= 1)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(c.Position, 0);
                    float k = len / PlsChainRate;
                    var saved = A.MapSpace(at);
                    A.EldirClipTurned("pls_chain", Mathf.Repeat(life, PlsChainAniSec), at, deg, k, k);
                    GUI.matrix = saved;
                }
            }

            NabelObjective PlsLaser(int id)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Id == id && o.Kind == NabelObjectiveKind.ProtoLaserNormal)
                    {
                        return o;
                    }
                }

                return null;
            }

            NabelObjective PlsCircle(int id)
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Id == id && o.Kind == NabelObjectiveKind.ProtoLaserCircle)
                    {
                        return o;
                    }
                }

                return null;
            }

            // ---------------- floor pass, warnings (called at the end of DrawProtoNsGround) ----------------
            void DrawProtoLsGround()
            {
                var list = A.sim.EldirObjects;
                const float post = ProtoLaserRules.WarnPostMs / 1000f, time = ProtoLaserRules.WarnMs / 1000f, len = ProtoLaserRules.WarnLength;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoLaserCircle || o.NextActionTick < 0)
                    {
                        continue;
                    }

                    float life = (A.PresentationVisualTick - o.NextActionTick) / 60f;

                    if (life < 0 || life > time + post)
                    {
                        continue;
                    }

                    // BOX POS XY MAP Start_X MAP Start_Y, SIZE 2000 80, ROTATE ANGLE o:Normal_Laser_Angle (FIX DIRECTION RIGHT), from the start point
                    int dir = o.Direction < 0 ? -1 : 1;
                    float deg = o.ArcHeight, r = deg * Mathf.Deg2Rad;
                    var at = A.ScreenAt(PnsOff(o.Destination, dir * len * .5f * Mathf.Cos(r), -len * .5f * Mathf.Sin(r)), 0);
                    var saved = A.MapSpace(at);
                    RotateLocal(-dir * deg, at);
                    A.DrawSimpleWarningBox(at, len, ProtoLaserRules.WarnWidth, life, time, post, 0, false, .3f, .2f);
                    GUI.matrix = saved;
                }
            }
        }
    }
}
