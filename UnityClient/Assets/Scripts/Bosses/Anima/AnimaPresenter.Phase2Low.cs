using System;
using System.Collections.Generic;
using UnityEngine;
namespace DnfRaidDemo
{
    // v214 (2026-11-19): presentation of Anima phase 2's server behaviour -- the v211 scheduler's opening / groggy / kick clocks and the v212
    //  low groups 0..2 (Cube_Relive / Cube_Line / Cube_Survive). Draws only what a live client has (DawnRaidTransport display state):
    //  the clock zone "Anima2Clock" (SourceAction 1 Incoming_0, 2 Custom_00, 3 Groogy, 4 Groogy_Loop, 5 Kick, 100 + attack for the low actions;
    //  Facing, Offset.x = boss z px, Age), the EldirObjects of the Anima2Relive* / Anima2Line* / Anima2Survive* kinds, the events (artifact
    //  hide / show, kick hits) and Anima2Proc's artifactcube bit (copied by DawnRaidTransport since v214).
    //  Clips: Tools/ImportAnimaNeutralizeArt.py Artifacts/anima2-low-a-20261119/stages.json (97 stages, prefix a2l_); reused stages with the
    //  EnergeCube02_Loop_00), a2_anti_boom / a2_anti_bottom (attack_0 boom EnergeCube02Boom_00 / _Bottom_00), s9_kick_front / s9_kick_back /
    //  s9_kick_hit (attack_2 ScreenKick_Front_00 / _Back_00, AnimaEnergyCube02RadialBoom_00), neutralize_cover / neutralize_back /
    //  groggy_body_loop_n / _b / _bottom (common effect, Groogy.act f1 / Groogy_Loop.act).
    //  Body clips play the original ANI order / DELAY / IMAGE POS on the clock's age (bigcube_loop_front_04 / _bottom_10 inner loop f24..f55
    //  x100 remapped here). Every placement is the act script's own POS / layer (listed at each call).
    // Readings (not engine-confirmed, marked in the report): an effect that does not follow is placed where its parent is on the frame this
    //  client first sees its moment (as v194..v206); layer BOTTOM / CLOSEBACK parts + FLASH SCREEN CLOSEBACK / BOTTOM in the floor pass, NORMAL /
    //  COVER parts and NORMAL flashes after the actors (no per-object depth sort); [SUB ANI] lists drawn base first, then the list order;
    //  [BATCH RELATIVE DELAY] 0.8 = every delay x 0.8; OBJECT SCALE o:scale x 0.003 (antimatter 109129119) / 1.2 (laser) = the clip scale;
    //  bigcube custom_02's 3-frame base ANI holds its last frame (the object stays, server v212); FLASH SCREEN ID 1 = the newest one wins;
    //  spread_circle AREA GENERATOR (CR9): one ring of booms at the band's middle, 150 px apart, 6..24 per step, MOVABLE POS ONLY = the room box.
    // Not drawn: SCREEN EFFECT HSBC / RADIAL BLUR (no engine shader), sounds, [NOTICE] MonsterCutscene_01 (string unreadable), MAP EDGE CLIPPING,
    //  SET ALPHA 100 of a hidden player, artifactcube cube_End (no server signal), kick.act's effects other than its body.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            bool A2Phase => A.sim != null
                && A.sim.IsNabel
                && A.sim.NabelStage == 0
                && A.sim.NabelBossPhase == 2
                && !A.sim.NabelPhaseTransitionActive
                && !A.sim.NabelCorridor;

            // phase 5h: 1 lines moved to RaidDemoApp.AnimaShared.cs (shared with kept code)
            AttackZone A2ClockZone()
            {
                var z = A.sim.Zones;

                for (int i = 0; i < z.Count; i++)
                {
                    if ((object)z[i].Tag == (object)RaidSimulation.Anima2ClockTag || z[i].Tag == RaidSimulation.Anima2ClockTag)
                    {
                        return z[i];
                    }
                }

                return null;
            }

            // a world point moved by (dx, dy) map px of the Anima phase-2 room (RaidSimulation.Anima2Px)
            static Vector2 A2Off(Vector2 world, float dx, float dy)
            {
                var p = RaidSimulation.Anima2Px(world);
                return RaidSimulation.AnimaFindPixelToWorld(p.x + dx, p.y + dy);
            }

            static bool A2Due(float age, float ms, float len)
            {
                float t = age - ms / 1000f;
                return t >= 0 && t < len;
            }

            static int A2Ex(int ms) => (ms * 60 + 999) / 1000; // ticks from a [CHECK TIME EX] base to its first fire (server A2FirstFire)
                                                               // ---------------- effects that stay where they were made (animation objects) ----------------
            struct A2Fx
            {
                public long Key;
                public string Id;
                public Vector2 World;
                public float Z, Start, Scale, Deg, Rate, Dur;
                public int Face, Layer;
            }
            readonly A2Fx[] a2Fx = new A2Fx[768];
            int a2FxN;
            readonly HashSet<long> a2FxKeys = new HashSet<long>();

            // start in sim ticks; dur in s (<= 0: the clip's own length / rate); layer 0 BOTTOM, 1 behind (NORMAL level -1 / TARGET y -1), 2 NORMAL, 3 COVER
            void A2Add(
                long key,
                string id,
                Vector2 world,
                float z,
                float start,
                int face,
                int layer,
                float scale = 1,
                float deg = 0,
                float rate = 1,
                float dur = -1)
            {
                if (a2FxN >= a2Fx.Length || a2FxKeys.Contains(key))
                {
                    return;
                }

                float d = dur > 0 ? dur : A2ObjectLen(id) / rate;

                if (d <= 0 || (A.PresentationVisualTick - start) / 60f >= d)
                {
                    return;
                }

                a2FxKeys.Add(key);
                a2Fx[a2FxN++] = new A2Fx
                {
                    Key = key,
                    Id = id,
                    World = world,
                    Z = z,
                    Start = start,
                    Scale = scale,
                    Deg = deg,
                    Rate = rate,
                    Dur = d,
                    Face = face < 0 ? -1 : 1,
                    Layer = layer
                };
            }
            // v214b (user report: two golden diagonal bands stayed across the screen during a later high pattern): an animation object lives as
            //  long as its own BASE ANI. ScreenKick_Front_00 (1150 ms) has two ALS children with [LOOP] (screenkick_front_34 / _35, glowline01
            //  x5.6 at -153 / -333 deg) and Cube_End_Explosion_Bottom_00 (1450 ms) one; PnsLen counts any looping layer as endless, so those
            //  objects were never removed. Length here = the longest non-looping layer (= the base ANI in these stacks).
            readonly Dictionary<string, float> a2ObjLen = new Dictionary<string, float>();

            float A2ObjectLen(string id)
            {
                float v;

                if (a2ObjLen.TryGetValue(id, out v))
                {
                    return v;
                }

                v = A.PnsLen(id);

                if (v == float.MaxValue)
                {
                    v = 0;
                    AnimaSlashStage s;

                    if (A.animaSourceClips.TryGetValue(id, out s) && s.layers != null)
                    {
                        foreach (var l in s.layers)
                        {
                            if (!l.loop)
                            {
                                v = Mathf.Max(v, (l.delayMs + l.durationMs) / 1000f);
                            }
                        }
                    }
                }

                a2ObjLen[id] = v;
                return v;
            }

            void A2Expire()
            {
                int n = 0;

                for (int i = 0; i < a2FxN; i++)
                {
                    var e = a2Fx[i];

                    if ((A.PresentationVisualTick - e.Start) / 60f >= e.Dur)
                    {
                        a2FxKeys.Remove(e.Key);
                        continue;
                    }

                    a2Fx[n++] = e;
                }

                for (int i = n; i < a2FxN; i++)
                {
                    a2Fx[i] = default(A2Fx);
                }

                a2FxN = n;
            }

            void A2DrawFx(int fromLayer, int toLayer)
            {
                for (int i = 0; i < a2FxN; i++)
                {
                    var e = a2Fx[i];

                    if (e.Layer < fromLayer || e.Layer > toLayer)
                    {
                        continue;
                    }

                    float t = (A.PresentationVisualTick - e.Start) / 60f;

                    if (t < 0 || t >= e.Dur)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(e.World, e.Z);
                    t *= e.Rate;

                    if (e.Deg != 0)
                    {
                        A.PnsTurned(e.Id, t, at, e.Face, e.Deg, e.Scale);
                    }
                    else
                    {
                        A.AnimaClip(e.Id, t, at, e.Face * e.Scale, e.Scale);
                    }
                }
            }

            static long A2ObjKey(
                NabelObjective o,
                int state,
                int idx) => -((((long)o.Id * 16 + state) * 4096 + (o.StateStartTick & 4095)) * 16 + idx) - 1;

            static long A2ClockKey(int startTick, int code, int idx) => (1L << 58) + (((long)startTick * 256 + code) * 64 + idx);
            // ---------------- per-frame state ----------------
            readonly HashSet<long> a2Shook = new HashSet<long>();
            int a2ShookTick;

            void A2Shake(long key, float power, float ms)
            { // [SHAKING] power time (Dawn's screen shake, RaidDemoApp.Dawn.cs)
                if (Event.current.type != EventType.Repaint || a2Shook.Contains(key))
                {
                    return;
                }

                a2Shook.Add(key);
                bool running = Time.unscaledTime < A.dawnShakeUntil;
                float until = Time.unscaledTime + ms / 1000f;
                A.dawnShakePower = running ? Mathf.Max(power, A.dawnShakePower) : power;
                A.dawnShakeUntil = running ? Mathf.Max(until, A.dawnShakeUntil) : until;
            }

            void ResetAnima2Client()
            {
                if (a2FxN > 0 || a2FxKeys.Count > 0)
                {
                    for (int i = 0; i < a2FxN; i++)
                    {
                        a2Fx[i] = default(A2Fx);
                    }

                    a2FxN = 0;
                    a2FxKeys.Clear();
                }

                if (a2Shook.Count > 0)
                {
                    a2Shook.Clear();
                }

                a2RingN = 0;
            }

            // ---------------- clock-driven boss effects (castingcube, teleports, screen kick, flashes) ----------------
            struct A2Cast
            {
                public int Code, Ms, Ct;
                public float X, Z;
            }
            static readonly A2Cast[] A2Casts ={
   new A2Cast{Code=2,Ms=2000,Ct=3700,X=15,Z=80},     // Custom_00 f31: castingcube POS 15 0 80, ARG 3700
   new A2Cast{Code=100,Ms=1500,Ct=2250,X=60,Z=70},   // Cube_Relive_0 f12: POS 60 0 70, ARG 2250
   new A2Cast{Code=101,Ms=2640,Ct=2100,X=70,Z=138},  // Cube_Relive_1 f22: POS 70 0 138, ARG 2100
   new A2Cast{Code=102,Ms=250,Ct=700,X=50,Z=150},    // Cube_Relive_2 f1: POS 50 0 150, ARG 700
   new A2Cast{Code=103,Ms=1500,Ct=400,X=60,Z=70},    // Cube_Line_0 f12: POS 60 0 70, ARG 400
   new A2Cast{Code=104,Ms=1190,Ct=1700,X=50,Z=150},  // Cube_Line_1 f9: POS 50 0 150, ARG 1700
   new A2Cast{Code=105,Ms=1650,Ct=4200,X=50,Z=165},  // Cube_Survive_0 f13: POS TARGET 50 0 165, ARG 4200
   new A2Cast{Code=106,Ms=1240,Ct=300,X=-15,Z=57},   // Cube_Survive_1 f11: POS TARGET -15 0 57, ARG 300
  };

            // castingcube 109129118: Basic F_Start (+ B_Start) -> f12 (600) custom_00 F_Loop + B_Loop -> EX castingtime -> custom_01 F_End + B_End,
            //  Loop deleted, f7 (720) DESTROY. SET TOP PARENT without following: stays where it was made.
            void A2Casting(long key, Vector2 boss, int face, float x, float z, float start, float ct)
            {
                var w = A2Off(boss, face * x, 0);
                float c = ct / 1000f, loop = start + 36f, end = loop + ct * .06f;
                A2Add(key, "a2l_cc_f_start", w, z, start, face, 2, 1, 0, 1, .6f);
                A2Add(key + 1, "a2l_cc_b_start", w, z, start, face, 1);
                A2Add(key + 2, "a2l_cc_f_loop", w, z, loop, face, 2, 1, 0, 1, c);
                A2Add(key + 3, "a2l_cc_b_loop", w, z, loop, face, 1, 1, 0, 1, c);
                A2Add(key + 4, "a2l_cc_f_end", w, z, end, face, 2, 1, 0, 1, .72f);
                A2Add(key + 5, "a2l_cc_b_end", w, z, end, face, 1, 1, 0, 1, .72f);
            }
            bool A2Artifact => (A.sim.Anima2Proc & RaidSimulation.Anima2Artifact) != 0;

            void A2BossFx(AttackZone clock)
            {
                int code = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = code >= 100 ? clock.Offset.x : 0;
                int face = clock.Facing < 0 ? -1 : 1;
                int st = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                var boss = (Vector2)A.sim.Boss.Position;
                A2NormalKickBoss(clock, code, age, z, face, st, boss);
                A2AttackSafeBoss(clock, code, age, z, face, st, boss); // 2026-12-01 low groups 3..6
                for (int i = 0; i < A2Casts.Length; i++)
                {
                    var c = A2Casts[i];

                    if (c.Code == code && A2Due(age, c.Ms, .6f + c.Ct / 1000f + .72f))
                    {
                        A2Casting(A2ClockKey(st, code, 8 + i * 8), boss, face, c.X, z + c.Z, st + c.Ms * .06f, c.Ct);
                    }
                }

                if ((code == 100 || code == 103 || code == 105) && A2Artifact)
                {
                    // f7 (700) CREATE_TELEPORT_EFFECT Start_00_01 POS TARGET 5 0 85 MY DIRECTION; f10 (1300) TELEPORT + End_14_01 POS TARGET 5 0 85 (at the new place)
                    if (A2Due(age, 700, A.PnsLen("a2l_tp_start")))
                    {
                        A2Add(A2ClockKey(st, code, 1), "a2l_tp_start", A2Off(boss, 5 * face, 0), z + 85, st + 42, face, 2);
                    }

                    if (A2Due(age, 1300, A.PnsLen("a2l_tp_end")))
                    {
                        A2Add(A2ClockKey(st, code, 2), "a2l_tp_end", A2Off(boss, 5 * face, 0), z + 85, st + 78, face, 2);
                    }
                }

                if (code == 2 && A2Due(age, 6250, 2f))
                { // Custom_00 f34: ScreenKick_Front_00 (COVER, TARGET 0 0 50, 70 %, ROTATE 120) / _Back_00 (NORMAL, TARGET 0 -1 50, 70 %), BATCH RELATIVE DELAY 0.8; SHAKING 5 500
                    A2Add(A2ClockKey(st, code, 3), "a2l_ck_front", boss, 50, st + 375, face, 3, .7f, 120, 1f / .8f);
                    A2Add(A2ClockKey(st, code, 4), "a2l_ck_back", boss, 50, st + 375, face, 1, .7f, 0, 1f / .8f);

                    if (age >= 6.25f)
                    {
                        A2Shake(A2ClockKey(st, code, 5), 5, 500);
                    }
                }

                if (code == 102 && age >= 1.57f)
                {
                    A2Shake(A2ClockKey(st, code, 5), 5, 150);   // Cube_Relive_2 f4 CK SHAKING 5 150
                }

                if (code == 104 && age >= 3.29f)
                {
                    A2Shake(A2ClockKey(st, code, 5), 15, 300);  // Cube_Line_1 f10 SHAKING 15 300
                }

                if (code == 106 && A2Due(age, 2040, 2f))
                { // Cube_Survive_1 f12: ScreenKick_Front_00 (COVER level 0, TARGET 0 0 50) / _Back_00 (NORMAL level -1, TARGET 0 0 50, ROTATE 30); SHAKING 15 400
                    A2Add(A2ClockKey(st, code, 3), "s9_kick_front", boss, z + 50, st + 122.4f, face, 3);
                    A2Add(A2ClockKey(st, code, 4), "s9_kick_back", boss, z + 50, st + 122.4f, face, 1, 1, 30);

                    if (age >= 2.04f)
                    {
                        A2Shake(A2ClockKey(st, code, 5), 15, 400);
                    }
                }
            }
            // FLASH SCREEN (ID 1 for every one of them: the newest replaces the older): TIME VALUE in / hold / out ms, RGBA 0 0 0 a
            float a2FlashAlpha;
            bool a2FlashBack;

            void A2Flash(float start, float inMs, float holdMs, float outMs, float alpha, bool back, ref float best)
            {
                if (start > A.PresentationVisualTick || start < best)
                {
                    return;
                }

                best = start;
                float t = (A.PresentationVisualTick - start) / .06f,
                    a = t < inMs
                    ? (inMs <= 0 ? 1 : t / inMs)
                    : t < inMs + holdMs ? 1 : t < inMs + holdMs + outMs ? 1 - (t - inMs - holdMs) / Mathf.Max(1, outMs) : 0;
                a2FlashAlpha = alpha / 255f * Mathf.Clamp01(a);
                a2FlashBack = back;
            }

            void A2UpdateFlash(AttackZone clock)
            {
                a2FlashAlpha = 0;
                float best = -1e9f;
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.Anima2SurviveFloor)
                    {
                        A2Flash(o.SpawnTick, 250, 9000, 250, 80, true, ref best);
                    }
                } // bottomsquare Box ON SET: 250 9000 250, 80, LAYER BOTTOM
                if (clock == null)
                {
                    return;
                }

                int code = clock.SourceAction;
                float st = Mathf.Round(A.sim.TickIndex - clock.Age * 60f);

                if (code == 102)
                {
                    A2Flash(st, 1000, 500, 1000, 80, true, ref best);
                    A2Flash(st + 1570 * .06f, 0, 100, 200, 180, false, ref best);
                } // Cube_Relive_2 ON SET (CLOSEBACK) / f4 (NORMAL)
                else if (code == 104)
                {
                    A2Flash(st + 280 * .06f, 910, 2200, 500, 80, true, ref best);  // Cube_Line_1 f2 CREATE_ATTACK_LASER, CLOSEBACK
                }
                else if (code == 106)
                {
                    A2Flash(st + 1240 * .06f, 800, 100, 100, 150, false, ref best); // Cube_Survive_1 f11, NORMAL
                }
                else if (code == 156)
                {
                    A2Flash(
                        st + 1390 * .06f,
                        800,
                        2800,
                        100,
                        150,
                        false,
                        ref best); // 2026-12-01 Cube_Normal_1 f14 CREATE_CASTING_EFFECT: FLASH SCREEN 800 2800 100, RGBA 0 0 0 150, NORMAL
                }
            }
            // ---------------- artifactcube 109129070 (Incoming_0 f12, POS 0 -1 0, FOLLOWING TARGET 1 1 1): behind the boss ----------------
            static readonly int[] A2AcStart =
            {
                14,
                13,
                12,
                11,
                10,
                9,
                8,
                7,
                6,
                5,
                4,
                3,
                2,
                1,
                0,
                15,
                16,
                17,
                18,
                19,
                20,
                21,
                22,
                23,
                24,
                25
            };
            static readonly int[] A2AcLoop = { 16, 19, 20, 23, 24, 10, 9, 5, 4, 1, 0 };
            static readonly string[] A2AcStartIds = A2Ids("a2l_ac_start_", A2AcStart), A2AcLoopIds = A2Ids("a2l_ac_loop_", A2AcLoop);

            static string[] A2Ids(string p, int[] n)
            {
                var r = new string[n.Length];

                for (int i = 0; i < n.Length; i++)
                {
                    r[i] = p + n[i].ToString("00");
                }

                return r;
            }

            void DrawAnima2Artifact(AttackZone clock, Vector2 at)
            {
                if (!A2Artifact)
                {
                    return;
                }

                int code = clock != null && clock.Age >= 0 ? clock.SourceAction : 0;
                float age = clock != null ? clock.Age + A.PresentationExtrapolation() : 0;

                if (code == 1 && age < 3.32f)
                {
                    return; // created at Incoming_0 f12 (3320 ms)
                }

                if (code == 3)
                {
                    if (age >= .15f)
                    {
                        A.PnsOnce("a2l_ac_teleport", age - .15f, at);
                    }

                    return;
                } // Groogy f1: SET CUSTOM ACTION 2 (cube_Disapper: Teleport ANI 300 ms, then DUMMY)
                if (code == 4)
                {
                    return;
                }

                if (A.sim.Boss.StaggerTime > 0)
                {
                    A.AnimaClip("a2l_ac_groggy", A.PresentationVisualTick / 60f, at);
                    return;
                } // neutralize.act: custom 3 (cube_Groggy)
                  // the newest of: created / hide (custom 2) / show (SET STAND ACTION -> basic) / groggy end (SET STAND ACTION)
                float since = -1;
                bool hide = false;
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];
                    bool h = e.Kind == "Anima2ArtifactHide",
                        s = e.Kind == "Anima2ArtifactShow"
                        || e.Kind == "Anima2ArtifactCube"
                        || e.Kind == "Anima2GroggyEnd";

                    if (!h && !s)
                    {
                        continue;
                    }

                    float a = e.Age + A.PresentationExtrapolation();

                    if (since < 0 || a < since)
                    {
                        since = a;
                        hide = h;
                    }
                }

                if (code == 1 && since < 0)
                {
                    since = age - 3.32f;
                }

                if (hide)
                {
                    A.PnsOnce("a2l_ac_teleport", since, at);
                    return;
                }

                if (since >= 0 && since < .669f)
                { // cube_basic: Start_14 + [SUB ANI] 25 -> f15 (669 ms) etc 0
                    for (int i = 0; i < A2AcStartIds.Length; i++)
                    {
                        A.PnsOnce(A2AcStartIds[i], since, at);
                    }

                    return;
                }

                float t = since >= 0
                    ? since - .669f
                    : A.PresentationVisualTick / 60f; // cube_Loop_0: AnimaArtifact2Phase_15 + [SUB ANI] 11 (LOOP)
                A.AnimaClip("a2l_ac_loop", t, at);

                for (int i = 0; i < A2AcLoopIds.Length; i++)
                {
                    A.AnimaClip(A2AcLoopIds[i], t, at);
                }
            }

            // ---------------- the body (actor pass; called from DrawNabelBoss) ----------------
            static string A2BodyId(int code)
            {
                switch (code)
                {
                    case 1:
                        return "anima2_incoming_body";
                    case 2:
                        return "a2l_b_custom00";
                    case 3:
                        return "a2l_b_groogy0";
                    case 4:
                        return "a2l_b_groogy1";
                    case 5:
                        return "a2l_b_kick";
                    case 100:
                        return "a2l_b_a0_0";
                    case 101:
                        return "a2l_b_a0_1";
                    case 102:
                        return "a2l_b_a0_2";
                    case 103:
                        return "a2l_b_a1_0";
                    case 104:
                        return "a2l_b_a1_1";
                    case 105:
                        return "a2l_b_a2_0";
                    case 106:
                        return "a2l_b_a2_1";
                }

                return A2NormalKickBodyId(code)
                    ?? A2AttackSafeBodyId(code); // 2026-12-01 low groups 3..6 (107 / 156 / 115, 118 / 119 / 124 / 125)
            }
            int a2CapKey = -1, a2CapSlot = -1;

            internal bool DrawAnima2Body(Vector2 at)
            {
                if (!A2Phase)
                {
                    return false;
                }

                var clock = A2ClockZone();
                bool body = clock != null && clock.Age >= 0 && A.sim.Boss.StaggerTime <= 0;
                float z = body && clock.SourceAction >= 100 ? clock.Offset.x : 0;
                DrawAnima2Artifact(clock, A.ScreenAt(A.sim.Boss.Position, z));

                if (!body)
                {
                    return false;
                }

                int code = clock.SourceAction;
                string id = A2BodyId(code);

                if (id == null)
                {
                    return false;
                }

                float age = clock.Age + A.PresentationExtrapolation();
                int face = clock.Facing < 0 ? -1 : 1;
                const float s = 1.05f;
                var pos = A.ScreenAt(A.sim.Boss.Position, z);

                if (code == 1 && age >= 2f)
                {
                    A.AnimaClip(
                        "anima2_incoming_back",
                        age - 2f,
                        A.ScreenAt(A2Off(A.sim.Boss.Position, 2 * face, 0), 74),
                        face,
                        1); // Incoming_0 f1: back_00_01 TARGET 2 -1 74
                }

                if (code == 3 || code == 4)
                { // Groogy f1 (150): NeutralizeBack_00 (Y -1, Z 100); Groogy_Loop ON SET: Body_Loop_Bottom_0 (MAP 0) / Body_Loop_B_0 (Y -1)
                    if (code == 3 && age >= .15f)
                    {
                        A.PnsOnce("neutralize_back", age - .15f, A.ScreenAt(A.sim.Boss.Position, 100));
                    }

                    if (code == 4)
                    {
                        A.AnimaClip("groggy_body_loop_bottom", age, A.ScreenAt(A.sim.Boss.Position, 0));
                        A.AnimaClip("groggy_body_loop_b", age, pos);
                    }
                }

                bool drawn = A.AnimaClip(id, age, pos, s * face, s);

                if (code == 102)
                {
                    A.AnimaClip("a2l_b_a0_2s", age, pos, s * face, s); // [SUB ANI] Attack_0_2_sub.ani 0 1
                }
                else if (code == 104)
                {
                    A.AnimaClip("a2l_b_a1_1s", age, pos, s * face, s); // [SUB ANI] Attack_1_1_sub.ani 0 1
                }

                A2NormalKickBodySub(code, age, pos, s, face);
                A2AttackSafeBodySub(code, age, pos, s, face); // 2026-12-01 low groups 3..6
                if (code == 1 && age >= 2f)
                {
                    A.AnimaClip(
                        "anima2_incoming_front",
                        age - 2f,
                        A.ScreenAt(A2Off(A.sim.Boss.Position, 2 * face, 0), 74),
                        face,
                        1); // front_16_01 TARGET 2 1 74
                }

                if (code == 3 && age >= .15f)
                {
                    A.PnsOnce("neutralize_cover", age - .15f, A.ScreenAt(A.sim.Boss.Position, 100)); // NeutralizeCover_00 TARGET Z 100
                }

                if (code == 4)
                {
                    A.AnimaClip("groggy_body_loop_n", age, pos); // Body_Loop_N_0
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 512 + code;

                    if (key != a2CapKey)
                    {
                        a2CapKey = key;
                        a2CapSlot = -1;
                    }

                    if (slot != a2CapSlot)
                    {
                        a2CapSlot = slot;
                        Qa.Capture("anima2-" + A.sim.TickIndex.ToString("000000") + "-c" + code.ToString("000") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- spread_circle records (its AREA GENERATOR booms outlive the object) ----------------
            struct A2Ring
            {
                public int Id, T1;
                public Vector2 Pos;
            }
            readonly A2Ring[] a2Rings = new A2Ring[4];
            int a2RingN;

            void A2NoteRing(NabelObjective r)
            {
                // T1 [CHECK TIME] Warning_Time (strict): first fire Warning_Time x 60 / 1000 + 1 ticks after its base (server A2FirstFire): 91 for Cube_Relive_2's
                //  1500. 2026-12-01: was the constant 91 -- Cube_Attack_1's spread_circle (same object, ARG Warning_Time 2500 = r.Variant) fires at 151, so its
                //  booms were drawn a second before the server's ring hits.
                int t1 = r.StateStartTick + 1 + (r.Variant > 0 ? r.Variant : 1500) * 60 / 1000 + 1;

                for (int i = 0; i < a2RingN; i++)
                {
                    if (a2Rings[i].Id == r.Id)
                    {
                        a2Rings[i].T1 = t1;
                        a2Rings[i].Pos = r.Position;
                        return;
                    }
                }

                if (a2RingN < a2Rings.Length)
                {
                    a2Rings[a2RingN++] = new A2Ring { Id = r.Id, T1 = t1, Pos = r.Position };
                }
            }

            void A2RingBooms(bool bottom)
            {
                int n = 0;

                for (int i = 0; i < a2RingN; i++)
                {
                    var r = a2Rings[i];

                    if (A.PresentationVisualTick > r.T1 + 34 + 3.3f * 60)
                    {
                        continue;
                    }

                    a2Rings[n++] = r;
                    var c = RaidSimulation.Anima2Px(r.Pos);

                    for (int k = 0; k < 8; k++)
                    { // T2 [CHECK TIME EX] 80 [REPEAT] 8 [IMMEDIATE]: Current_Size 750 .. 2500 -> SIMPLE WARNING AREA GENERATOR TYPE Ring (SCALE RANGE 0.8)
                        float t = (A.PresentationVisualTick - (r.T1 + Mathf.Ceil(k * 4.8f))) / 60f;

                        if (t < 0 || t >= 3.3f)
                        {
                            continue;
                        }

                        float rad = (750f + 250f * k - 125f) * .5f;
                        int m = Mathf.Clamp(Mathf.RoundToInt(2 * Mathf.PI * rad / 150f), 6, 24);

                        for (int j = 0; j < m; j++)
                        {
                            float th = 2 * Mathf.PI * (j + .5f * (k & 1)) / m,
                                x = c.x + rad * Mathf.Cos(th),
                                y = c.y + rad * .29f * Mathf.Sin(th);

                            if (x < RaidSimulation.Anima2RoomMinX
                                || x > RaidSimulation.Anima2RoomMaxX
                                || y < RaidSimulation.Anima2RoomMinY
                                || y > RaidSimulation.Anima2RoomMaxY)
                            {
                                continue; // MOVABLE POS ONLY
                            }

                            var at = A.ScreenAt(RaidSimulation.AnimaFindPixelToWorld(x, y), 0);

                            if (bottom)
                            {
                                A.PnsOnce("a2_anti_bottom", t, at, .8f, .8f);
                            }
                            else
                            {
                                A.PnsOnce("a2_anti_boom", t, at, .8f, .8f);
                            }
                        }
                    }
                }

                if (bottom)
                {
                    a2RingN = n;
                }
            }

            // ---------------- floor pass (called after DrawProtoNsGround) ----------------
            void DrawAnima2Ground()
            {
                if (!A2Phase || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    ResetAnima2Client();
                    return;
                }

                A2Expire();

                if (A.sim.TickIndex - a2ShookTick > 600)
                {
                    a2ShookTick = A.sim.TickIndex;

                    if (a2Shook.Count > 256)
                    {
                        a2Shook.Clear();
                    }
                }

                var clock = A2ClockZone();

                if (clock != null && clock.Age < 0)
                {
                    clock = null;
                }

                if (clock != null)
                {
                    A2BossFx(clock);
                }

                A2UpdateFlash(clock);

                if (a2FlashBack && a2FlashAlpha > 0)
                {
                    Fill(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, a2FlashAlpha)); // FLASH SCREEN LAYER CLOSEBACK / BOTTOM
                }

                var list = A.sim.EldirObjects;

                // BOTTOM object parts and their animation objects
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || !RaidSimulation.Anima2LowKind(o.Kind))
                    {
                        continue;
                    }

                    float t = A.PnsAge(o);
                    int face = o.Direction < 0 ? -1 : 1;
                    var floor = A.ScreenAt(o.Position, 0);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2SurviveFloor:
                            A.AnimaClip("a2l_s_square", A.PnsLife(o), floor);
                            break; // bottomsquare Box: BottomSquare.ani (BOTTOM, LOOP)
                        case NabelObjectiveKind.Anima2ReliveCube:
                            {
                                float sc = o.Hp * .003f;

                                if (o.State == 0)
                                {
                                    A2Add(
                                        A2ObjKey(o, 0, 0),
                                        "a2l_r_start_bottom",
                                        o.Position,
                                        0,
                                        o.StateStartTick,
                                        face,
                                        0,
                                        sc); // basic ON SET: AnimaCubeStart02_03 BOTTOM, POS TARGET 0 0 MAP 0, FOLLOW PARENT SCALE
                                }
                                else if (o.State == 4)
                                {
                                    A.AnimaClip(
                                        "a2l_r_floor_start",
                                        t,
                                        floor,
                                        sc * face,
                                        sc);   // custom_03: CHANGE LAYER BOTTOM, 02BoomFloor_Start_00
                                }
                                else if (o.State == 5)
                                {
                                    A.AnimaClip("a2l_r_floor_loop", t, floor, sc * face, sc);    // custom_04: 02BoomFloor_Loop_00 (LOOP)
                                }

                                if (o.State == 4 || o.State == 7)
                                {
                                    A2Add(A2ObjKey(o, o.State, 1), "a2_anti_bottom", o.Position, 0, o.StateStartTick, face, 0, sc);
                                    A2Add(
                                        A2ObjKey(o, o.State, 2),
                                        "a2_anti_boom",
                                        o.Position,
                                        0,
                                        o.StateStartTick,
                                        face,
                                        2,
                                        sc); // EnergeCube02Boom_Bottom_00 (BOTTOM) + _00 (POS TARGET 0 0 MAP 0)
                                    A2Shake(A2ObjKey(o, o.State, 3), 1, 50);
                                }                                   // custom_03 SHAKING 1 50
                                break;
                            }
                        case NabelObjectiveKind.Anima2ReliveRing:
                            A2NoteRing(o);
                            break;
                        case NabelObjectiveKind.Anima2LineCube:
                            {
                                if (o.State == 0)
                                {
                                    A2Add(
                                        A2ObjKey(o, 0, 0),
                                        "a2l_l_start_bottom",
                                        o.Position,
                                        0,
                                        o.SpawnTick,
                                        face,
                                        0); // basic B0 AnimaCubeStart02_03 BOTTOM, MY DIRECTION
                                }

                                if (o.State == 4)
                                {
                                    var p = RaidSimulation.Anima2Px(o.Position);
                                    bool two = o.Variant == 2;

                                    for (int s = 0; s < 4; s++)
                                    { // custom_03: boom at itself, then EX 150 x3 at (x + target_x, y + target_y)
                                        float tx = s == 0
                                            ? 0
                                            : 10 + (two ? 15 : -15) * s,
                                            ty = s == 0 ? 0 : 25 + (two ? -45 : 45) * s,
                                            start = o.StateStartTick + (s == 0 ? 0 : 1 + 9 * s);
                                        var w = RaidSimulation.AnimaFindPixelToWorld(p.x + tx, p.y + ty);
                                        A2Add(A2ObjKey(o, 4, 1 + 2 * s), "a2l_l_boom_bottom", w, 0, start, face, 0);
                                        A2Add(A2ObjKey(o, 4, 2 + 2 * s), "a2l_l_boom", w, 0, start, face, 2);
                                    }
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2LineLaser:
                            if (o.State == 0)
                            {
                                A2Add(
                                    A2ObjKey(o, 0, 0),
                                    "a2l_l_start_bottom",
                                    o.Position,
                                    0,
                                    o.SpawnTick,
                                    face,
                                    0,
                                    1.2f); // FOLLOW PARENT SCALE (OBJECT SCALE 1.2)
                            }

                            break;
                        case NabelObjectiveKind.Anima2SurviveCube:
                            if (o.State == 2)
                            {
                                A.AnimaClip(
                                    "a2l_s_stop_bottom",
                                    A2InnerLoop(t),
                                    floor,
                                    face,
                                    1); // custom_01 B0 BigCube_Loop_Bottom_10 (BOTTOM, DESTROY WHEN ACTION CHANGE)
                            }

                            if (o.State == 2)
                            {
                                A2Shake(A2ObjKey(o, 2, 3), 10, 200); // custom_01 SHAKING 10 200
                            }

                            if (o.State == 3)
                            {
                                A2Add(A2ObjKey(o, 3, 1), "a2l_s_end_boom_bottom", o.Position, 0, o.StateStartTick, face, 0);
                                A2Add(A2ObjKey(o, 3, 2), "a2l_s_end_bottom", o.Position, 0, o.StateStartTick, face, 0);
                            }
                            break;
                        case NabelObjectiveKind.Anima2SurviveBomb:
                            if (o.State == 7)
                            {
                                A2Add(A2ObjKey(o, 7, 1), "a2l_m_boom_bottom", o.Position, 0, o.StateStartTick, face, 0);
                                A2Add(A2ObjKey(o, 7, 2), "a2l_m_boom", o.Position, 0, o.StateStartTick, face, 2); // custom_06
                                A2Shake(A2ObjKey(o, 7, 3), 2, 150);
                            }
                            break;
                    }
                }

                DrawAnima2NormalKickGround();
                DrawAnima2AttackSafeGround(); // 2026-12-01 low groups 3..6: BOTTOM parts (RaidDemoApp.Anima2NormalKick.cs / Anima2AttackSafe.cs)
                A2RingBooms(true);
                A2DrawFx(0, 0);

                // SIMPLE WARNINGs (Clositer_Red; Asrahan_Red of the line manager drawn with the same red tone -- no table for it)
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || !RaidSimulation.Anima2LowKind(o.Kind))
                    {
                        continue;
                    }

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2ReliveCube:
                            {
                                if (o.State < 2 || o.State == 5)
                                {
                                    break;
                                }

                                int mode = Mathf.RoundToInt(o.ArcHeight);

                                if (mode != 1 && mode != 2)
                                {
                                    break;
                                }

                                int s2;
                                Vector2 c;
                                float time;

                                if (mode == 1)
                                {
                                    int s3 = o.State == 2 ? -1 : o.State == 3 ? o.StateStartTick : o.SlashReadyTick;

                                    if (o.State > 4)
                                    {
                                        break;
                                    }

                                    s2 = o.State == 2 ? o.StateStartTick : s3 - 1 - A2Ex((int)o.MaxHp - 100);
                                    c = o.Position;
                                    time = o.MaxHp / 1000f;
                                }
                                else
                                {
                                    int s6 = o.State == 2 ? -1 : o.State == 6 ? o.StateStartTick : o.SlashReadyTick;

                                    if (o.State != 2 && o.State < 6)
                                    {
                                        break;
                                    }

                                    s2 = o.State == 2 ? o.StateStartTick : s6 - 1 - A2Ex(1900);
                                    c = o.Destination;
                                    time = 2f;
                                }

                                A.DrawSimpleWarningCircle(
                                    A.ScreenAt(c, 0),
                                    o.Hp,
                                    (A.PresentationVisualTick - s2) / 60f,
                                    time,
                                    .2f,
                                    0); // custom_01: CIRCLE SIZE o:scale, TIME warningtime (mode 2: 2000 at random_x / y), POST 200
                                break;
                            }
                        case NabelObjectiveKind.Anima2ReliveRing:
                            A.DrawSimpleWarningRing(
                                A.ScreenAt(o.Position, 0),
                                2500,
                                500,
                                A.PnsLife(o),
                                o.Variant > 0 ? o.Variant / 1000f : 1.5f,
                                .2f,
                                0); // ON SET: RING SIZE ArcRing_Max 2500 / ArcRing_Min 500, TIME o:Warning_Time (1500 Cube_Relive_2, 2500 Cube_Attack_1 -- 2026-12-01: was the constant 1500), POST 200
                            break;
                        case NabelObjectiveKind.Anima2LineManager:
                            { // T2 (m 500): BOX POS XY PARENT 0 PARENT +-220, SIZE 1500 300, TIME 2200, POST 50, toward the manager's facing
                                float age = (A.PresentationVisualTick - (o.SpawnTick + 1 + A2Ex(500))) / 60f;

                                if (age < 0)
                                {
                                    break;
                                }

                                int f = o.Direction < 0 ? -1 : 1;

                                for (int r = -1; r <= 1; r += 2)
                                {
                                    var at = A.ScreenAt(A2Off(o.Position, f * 750f, 220f * r), 0);
                                    var saved = A.MapSpace(at);
                                    A.DrawSimpleWarningBox(at, 1500, 300, age, 2.2f, .05f, 0);
                                    GUI.matrix = saved;
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2LineWarn:
                            { // Cube_Line_1 ON SET: BOX POS XY PARENT -300 PARENT 0, SIZE 1800 135, TIME 3200, POST 1500
                                int f = o.Direction < 0 ? -1 : 1;
                                var at = A.ScreenAt(A2Off(o.Position, f * 600f, 0), 0);
                                var saved = A.MapSpace(at);
                                A.DrawSimpleWarningBox(at, 1800, 135, A.PnsLife(o), 3.2f, 1.5f, 0);
                                GUI.matrix = saved;
                                break;
                            }
                        case NabelObjectiveKind.Anima2SurviveMask:
                            { // Circle: CIRCLE 600 / 4800 + 100; Parent: 498 / 4000 + 100 and 600 / 4800 + 100; FOLLOWING, CIRCLE FOLLOW CURRENT PARENT SCALE
                                if (o.State != 1 && o.State != 2)
                                {
                                    break;
                                }

                                float age = A.PnsAge(o), sc = Mathf.Clamp(o.Hp, .5f, 1f);
                                var at = A.ScreenAt(o.Position, 0);
                                A.DrawSimpleWarningCircle(at, 600 * sc, age, 4.8f, .1f, 0);

                                if (o.State == 2)
                                {
                                    A.DrawSimpleWarningCircle(at, 498 * sc, age, 4f, .1f, 0);
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2SurviveBomb:
                            { // custom_01 ON SET: CIRCLE SIZE o:scale, TIME 1500, POST 50, at itself (not following)
                                if (o.State != 2 && o.State < 6)
                                {
                                    break;
                                }

                                int s6 = o.State == 6 ? o.StateStartTick : o.SlashReadyTick;
                                int s2 = o.State == 2 ? o.StateStartTick : s6 - 1 - A2Ex(1400);
                                A.DrawSimpleWarningCircle(
                                    A.ScreenAt(o.Position, 0),
                                    o.Hp,
                                    (A.PresentationVisualTick - s2) / 60f,
                                    1.5f,
                                    .05f,
                                    0);
                                break;
                            }
                    }
                }

                DrawAnima2LowBWarnings(); // 2026-12-01 hit-sync: low groups 3..6 (Cube_Normal / Cube_Kick / Cube_Attack / Safe_Zone) source warnings (RaidDemoApp.Anima2LowB.cs)
                A2DrawFx(1, 1);
            }

            // bigcube_loop_front_04 / _bottom_10: f24 (1440) [LOOP START] .. f55 [LOOP END] 99 -> the 1920 ms section plays 100 times
            static float A2InnerLoop(float t) => t < 1.44f || t >= 1.44f + 100 * 1.92f ? t : 1.44f + Mathf.Repeat(t - 1.44f, 1.92f);

            // ---------------- after the actors (called after DrawProtoNsCover) ----------------
            void DrawAnima2Cover()
            {
                if (!A2Phase || A.ViewedRoom != RaidSimulation.BossRoom)
                {
                    return;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || !RaidSimulation.Anima2LowKind(o.Kind))
                    {
                        continue;
                    }

                    float t = A.PnsAge(o);
                    int face = o.Direction < 0 ? -1 : 1;
                    var at = A.ScreenAt(o.Position, o.StartHeight);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.Anima2ReliveCube:
                            {
                                float sc = o.Hp * .003f; // OBJECT SCALE o:scale x 0.003
                                if (o.State == 0)
                                {
                                    A.AnimaClip("a2l_r_cube", t, at, sc * face, sc);                 // basic: AnimaCube02_00 (LOOP)
                                }
                                else if (o.State == 1)
                                {
                                    A.PnsOnce("a2l_r_e_start", t, at, sc * face, sc);
                                    A2Add(A2ObjKey(o, 1, 0), "a2l_r_change", o.Position, o.StartHeight, o.StateStartTick, face, 2, sc);
                                } // custom_00 + 02Cube_Change_00
                                else if (o.State == 2)
                                {
                                    A.AnimaClip("a2_cube_loop", t, at, sc * face, sc);           // custom_01: basic/EnergeCube02_Loop_00
                                }
                                else if (o.State == 3 || o.State == 6)
                                {
                                    A.AnimaClip("a2l_r_shot", t, at, sc * face, sc);
                                    A2Add(A2ObjKey(o, o.State, 0), "a2l_r_down", o.Position, o.StartHeight, o.StateStartTick, face, 2, sc);
                                } // custom_02 / _05: shot loop + 02Cube_Down_Shoot_00
                                break;
                            }
                        case NabelObjectiveKind.Anima2LineCube:
                            {
                                if (o.State == 0)
                                {
                                    A.AnimaClip("a2l_l_cube", t, at, face, 1);
                                }
                                else if (o.State == 1 || o.State == 5)
                                {
                                    A.PnsOnce(o.State == 1 ? "a2l_l_e2_start" : "a2l_l_e1_start", t, at, face, 1);
                                    A2Add(A2ObjKey(o, o.State, 0), "a2l_l_change", o.Position, o.StartHeight, o.StateStartTick, face, 2);
                                }
                                else if (o.State == 2 || o.State == 3)
                                {
                                    A.AnimaClip("a2l_l_e2_loop", t, at, face, 1);  // custom_01 / custom_02 BASE EnergeCube02_Loop_00
                                }
                                else if (o.State == 6 || o.State == 7)
                                {
                                    A.AnimaClip("a2l_l_e1_loop", t, at, face, 1);  // custom_05 / custom_06 BASE EnergeCube01_Loop_00
                                }

                                if (o.State == 3 || o.State == 7)
                                {
                                    A2Add(
                                        A2ObjKey(o, o.State, 1),
                                        "a2l_l_shoot",
                                        o.Position,
                                        o.StartHeight + 20,
                                        o.StateStartTick,
                                        o.State == 3 ? 1 : -1,
                                        2,
                                        1,
                                        -30); // 02Cube_Shoot_00 POS TARGET 0 0 20, DIRECTION RIGHT / LEFT, ROTATE -30
                                }

                                break;
                            } // custom_03: DUMMY ANI (its booms are drawn by the floor pass)
                        case NabelObjectiveKind.Anima2LineLaser:
                            {
                                const float sc = 1.2f;

                                if (o.State == 0)
                                {
                                    A.AnimaClip("a2l_l_cube", t, at, sc * face, sc);
                                }
                                else if (o.State == 1)
                                {
                                    A.PnsOnce("a2l_l_e2_start", t, at, sc * face, sc);
                                    A2Add(A2ObjKey(o, 1, 0), "a2l_l_change", o.Position, o.StartHeight, o.StateStartTick, face, 2, sc);
                                }
                                else
                                {
                                    A.AnimaClip("a2l_l_e2_loop", t, at, sc * face, sc); // custom_01 / _02 / _03 BASE EnergeCube02_Loop_00
                                }

                                if (o.State == 3)
                                {
                                    A2Add(
                                        A2ObjKey(o, 3, 1),
                                        "a2l_l_laser",
                                        o.Position,
                                        o.StartHeight,
                                        o.StateStartTick,
                                        face,
                                        2,
                                        1,
                                        0,
                                        1f / .8f); // custom_02 ON SET: Laser/AnimaLaser_00 POS TARGET 0 0 0, MY DIRECTION, BATCH RELATIVE DELAY 0.8
                                }

                                break;
                            }
                        case NabelObjectiveKind.Anima2SurviveCube:
                            if (o.State <= 1)
                            {
                                var keep = A.animaClipTint;
                                A.animaClipTint = new Color(
                                    1,
                                    1,
                                    1,
                                    Mathf.Clamp01(A.PnsLife(o) / .8f)); // basic: Anima2PhaseBigCubeLoop_00 (ID loop_cube, FOLLOW AXIS, CREATE FADE IN 800) until custom_01
                                A.AnimaClip("a2l_s_cube_air", A.PnsLife(o), at, face, 1);
                                A.animaClipTint = keep;

                                if (o.State == 1)
                                {
                                    A2Add(A2ObjKey(o, 1, 0), "a2l_s_speedline", o.Position, o.StartHeight, o.StateStartTick, face, 2);
                                }
                            } // custom_00 ON SET: CubExplosion_SpeedLine_00
                            else if (o.State == 2)
                            {
                                A.AnimaClip(
                                    "a2l_s_stop",
                                    A2InnerLoop(t),
                                    A.ScreenAt(o.Position, 0),
                                    face,
                                    1); // custom_01 BASE BigCube_Loop_Front_04
                            }
                            else if (o.State == 3)
                            {
                                float len = A.PnsLen("a2l_s_end");
                                A.AnimaClip(
                                    "a2l_s_end",
                                    Mathf.Min(t, Mathf.Max(0, len - .001f)),
                                    A.ScreenAt(o.Position, 0),
                                    face,
                                    1); // custom_02 BASE Cube_End_Front_00 (3 frames, held)
                                A2Add(A2ObjKey(o, 3, 0), "a2l_s_end_boom", o.Position, 0, o.StateStartTick, face, 2);
                            }                    // Cube_End_Explosion_Front_00
                            break;
                        case NabelObjectiveKind.Anima2SurviveBomb:
                            if (o.State == 1)
                            {
                                A.PnsOnce("a2l_m_start", t, at, face, 1);
                                A2Add(A2ObjKey(o, 1, 0), "a2l_m_change", o.Position, o.StartHeight, o.StateStartTick, face, 2);
                            } // custom_00 + 02Cube_Change_00
                            else if (o.State == 2 || o.State == 6)
                            {
                                A.AnimaClip("a2l_m_loop", t, at, face, 1);    // custom_01 / custom_05 BASE EnergeCube02_Loop_00
                            }

                            if (o.State == 6)
                            {
                                A2Add(
                                    A2ObjKey(o, 6, 0),
                                    "a2l_m_down",
                                    o.Position,
                                    o.StartHeight,
                                    o.StateStartTick,
                                    face,
                                    2); // custom_05 ON SET 02Cube_Down_Shoot_00
                            }

                            break;
                    }
                }

                DrawAnima2NormalKickCover();
                DrawAnima2AttackSafeCover(); // 2026-12-01 low groups 3..6: NORMAL / COVER parts
                A2RingBooms(false);
                A2KickHits();
                A2DrawFx(2, 3);

                if (!a2FlashBack && a2FlashAlpha > 0)
                {
                    Fill(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, a2FlashAlpha)); // FLASH SCREEN LAYER NORMAL
                }

                DrawAnima2NormalKickTop(); // 2026-12-01 COVER-layer objects of Cube_Normal / Cube_Kick (golden lines level -1, ScreenKick_Front level 0, ScreenGuided level 100): above the NORMAL flash
            }

            // Cube_Survive_1 f12 CK ATTACK x 3: AnimaEnergyCube02RadialBoom_00 POS TARGET (rs(-20, 0, 20), 1, height x 0.5 + rr(-50, 50)), FOLLOW AXIS TO TARGET
            //  (the random picks are a fixed hash per hit here)
            void A2KickHits()
            {
                var ev = A.sim.Events;
                int n = 0;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind != RaidSimulation.Anima2SurviveKickHit || e.TargetId < 0 || e.TargetId >= A.sim.Players.Count)
                    {
                        continue;
                    }

                    var p = A.sim.Players[e.TargetId];
                    Vector2 shown;

                    if (!A.displayPositions.TryGetValue(p.Id, out shown))
                    {
                        shown = p.Position;
                    }

                    uint h = unchecked((uint)(e.TargetId * 7 + n++) * 2654435761u);
                    float dx = ((int)((h >> 4) % 3u) - 1) * 20f, dz = PlayerObjectHeightPx * .5f + ((int)((h >> 8) % 101u) - 50);
                    A.PnsOnce("s9_kick_hit", e.Age + A.PresentationExtrapolation(), A.ScreenAt(A2Off(shown, dx, 0), dz), 1, 1);
                }
            }
        }
    }
}
