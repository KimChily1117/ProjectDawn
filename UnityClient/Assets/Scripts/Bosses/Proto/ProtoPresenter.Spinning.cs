using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v196: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Spinning group (server RaidSimulation.ProtoSpinning.cs; spec
    //  Research/prototype-ai-20261115/SPINNING-SPEC.md, NORMAL-SLASH-SPEC.md). Draws only what the server syncs: the clock zone ProtoNsClock
    //  (SourceAction 40 + action: 0 Attack_On, 1 / 2 / 3 Spinning_0 / 1 / 2, 6 Spinning_3, 4 Spinning_Parry, 5 Attack_Off; Facing; Offset = (boss z
    //  px, Parrying_Attack); InnerRadius = Spinning_In_Circle; Age), the events ProtoSpinCrack (Spin_Case A / B) and ProtoDashAngle, and the
    //  EldirObjects kinds ProtoScreenSlashEx / ProtoRingEffecter (ProtoScreenSlashExManager and ProtoSpinningHit have no picture: their BASE ANIs
    //  are dummies; target_object and ring_slash are drawn by the v195 / v194 code). Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py
    //  Artifacts/proto-spinning-20261115/stages.json, 29 stages, ids psp_*; Attack_On / Off, Dash_Effect, JustFrameEffect and Normal_Slash
    //  [CREATE SIMPLE WARNING] (action/464683-464687, pobj/589206, 593314 / 593315 / 593325).
    //   body    the actions' BASE ANIs on the clock's age (original frame order / DELAY / IMAGE POS), at the boss's floor point lifted by the z.
    //   _0      f1 (60) BoostBack_00 (TARGET 0 1 100, MY OPPOSITE DIRECTION, ROTATE -o:Dash_Angle, follows), BoostBack_Dodge (follows),
    //           BoostStartSmoke_00 (TARGET 0 0 MAP 0, opposite, BOTTOM); f3 (320) BoostEndSmoke_00 (opposite, BOTTOM); f4 (420) Boost_00 (TARGET 0 1
    //           100, follows), Boost_Dodge (follows), BoostStartSmoke_00 (BOTTOM); f6 (720) and f10 (1320) BoostEndSmoke_00 (BOTTOM); f10 Casting_02
    //           (TARGET 0 1 0) / Casting_00 (TARGET 0 -1 0), both follow, deleted at f13 (3720); f13 Casting_End_01 (y 1) / Casting_End_00 (y -1).
    //   _1      Spin_Loop_Effect_00 (TARGET 0 1 0, follows, deleted at the action change); every ProtoSpinCrack ([CHECK TIME] 500) FrontDust_00 and
    //           SpinCrackA_00 / B_00 (TARGET 0 1 0, NORMAL, where the boss was).
    //   _2      f7 (800) Normal_Slash/Effect/Slash_2_00 (TARGET 0 1 0).
    //   _3      f0 RING 2500 / 500 TIME 2300 POST 200 Clositer_Red where the boss is (DRAW DEPTH LEVEL -1: drawn first) and, while Parrying_Attack
    //           == 1, RING Out / In (In = the synced Spinning_In_Circle, Out = In + 250) NO GAUGE VIOLET; f4 (2300) CloakSpinA_11 (TARGET 0 1 0) +
    //           CloakSpinA_00 (TARGET 0 0 0, BOTTOM).
    //   Parry   f0 Counter_Effect_00 / _Cover_00 (TARGET 30 1 70); T3 [CHECK TIME] 150 on at f0, off at f6 (540): JustFrameEffect BoostEndSmoke_00
    //           (BOTTOM) at 150 / 300 / 450.
    //   screen_slash_ex  Slash_Warning: PusleLine_Front00 (ROTATE o:Rotate), PusleLine_01 (Warning_Loop, ROTATE, SCALE 1.3 1, CREATE FADE IN 200),
    //           Popup1Start_00 (y 1), Popup1NormalLoop_00 from 600 (deleted at Slash_Loop); Slash_Loop: ArcLightningLine_00 (Electric_Loop, ROTATE,
    //           SCALE 1.3 1, FADE IN 200), Popup1GlitchLoop_00; Slash_End: Popup1Exp_00, PusleLine_End_00 / ArcLightningLine_End_00 (SCALE 1.3 1,
    //           ROTATE; level 0 first). All COVER, all follow the (static) line.
    //   normal_slash_ring_effecter  every step i (100 i ms, the synced Variant bits 2i) Ring_Slash_Effect/Hit_Object_k_00 (TARGET 0 1 0, SCALE
    //           PERCENT Size_Init = 100 + 63.33 (i + 1)); bottom SpinCrackA_00 / B_00 (TARGET 0 1 MAP 0, BOTTOM) at 0 and 200 ms starting from the
    //           synced Effect_Type_Bottom (Progress), alternating, at that moment's Size_Init (163 / 290).
    // Readings (not engine-confirmed): as v194 / v195 (an effect that does not follow is placed where its object is on the frame this client first
    //  sees its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER parts in the cover pass); Spinning_0's BoostBack_00 uses
    //  the last ProtoDashAngle this client saw before the action's f1 (spec [미확인 1]: o:Dash_Angle is the value earlier attacks left; with none
    //  seen it is not drawn); a looping effect of screen_slash_ex's Slash_End ends with its object (DESTROY at 1000 ms); [DIRECTION TYPE] RANDOM of
    //  the effecter's parts is not synced -- drawn facing right (as v194's slash_line_bottom).
    // Not drawn: the violet ring's [BG ALPHA] 200 fill (the warning sheets' fill is a whole ellipse; only the two edges are drawn), [MAP EDGE
    //  CLIPPING Y]; the parry checker ANI ([CHECKER ANI] has no file, spec [미확인 7]); background_object; sounds, SHAKING, FLASH SCREEN.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PspBodyIds =
            {
                "pns_body_on",
                "psp_body_0",
                "psp_body_1",
                "psp_body_2",
                "psp_body_p",
                "pns_body_off",
                "psp_body_3"
            };
            static readonly string[] PspHitObject = { "psp_re_hit_object_0_00", "psp_re_hit_object_1_00", "psp_re_hit_object_2_00" };
            static readonly int[] PspParrySmoke = { 150, 300, 450 };
            const int ProtoSpGroupClient = RaidSimulation.ProtoSpGroup;
            // ---------------- the last Dash_Angle (event ProtoDashAngle) by sim tick ----------------
            readonly int[] pspDashTick =
            {
                int.MinValue,
                int.MinValue,
                int.MinValue,
                int.MinValue
            };
            readonly float[] pspDashDeg = new float[4];
            int pspDashN;

            void PspTrackDashAngle()
            {
                var ev = A.sim.Events;

                for (int i = 0; i < ev.Count; i++)
                {
                    var e = ev[i];

                    if (e.Kind != "ProtoDashAngle")
                    {
                        continue;
                    }

                    int tick = Mathf.RoundToInt(A.sim.TickIndex - e.Age * 60f);
                    bool seen = false;

                    for (int k = 0; k < 4; k++)
                    {
                        if (pspDashTick[k] == tick)
                        {
                            seen = true;
                            break;
                        }
                    }

                    if (!seen)
                    {
                        int slot = pspDashN++ & 3;
                        pspDashTick[slot] = tick;
                        pspDashDeg[slot] = e.Value;
                    }
                }
            }

            // the latest Dash_Angle set at or before the given sim tick; NaN when none was seen
            float PspDashAngleAt(int tick)
            {
                int best = int.MinValue;
                float v = float.NaN;

                for (int k = 0; k < 4; k++)
                {
                    if (pspDashTick[k] != int.MinValue && pspDashTick[k] <= tick && pspDashTick[k] > best)
                    {
                        best = pspDashTick[k];
                        v = pspDashDeg[k];
                    }
                }

                return v;
            }
            int pspBackKey = int.MinValue;
            float pspBackDeg = float.NaN;
            // ---------------- the body (actor pass; called from DrawProtoNsBody for group 4) ----------------
            int pspCapKey = -1, pspCapSlot = -1;

            bool DrawProtoSpBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 6)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);

                if (a == 1)
                {
                    PspWindow(
                        "psp_fx_casting00",
                        age,
                        1.32f,
                        3.72f,
                        body,
                        face); // f10 Casting_Loop_Back TARGET 0 -1 0 (behind the body), deleted at f13
                }

                bool drawn = A.AnimaClip(PspBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a == 1)
                {
                    // f1 B2: BoostBack_00 TARGET 0 1 100, MY OPPOSITE DIRECTION, ROTATE -o:Dash_Angle (the value left before this action), follows
                    if (pspBackKey != startTick)
                    {
                        pspBackKey = startTick;
                        pspBackDeg = PspDashAngleAt(startTick + 4);
                    }

                    if (!float.IsNaN(pspBackDeg))
                    {
                        A.PnsTurned("pns_dash_boostback_00", age - .06f, A.ScreenAt(A.sim.Boss.Position, z + 100), -face, -pspBackDeg);
                    }

                    A.PnsOnce(
                        "pns_dash_boostback_dodge",
                        age - .06f,
                        body,
                        face,
                        1);                                   // f1 BoostBack_Dodge TARGET 0 1 0, MY DIRECTION
                    A.PnsOnce(
                        "pns_dash_boost_00",
                        age - .42f,
                        A.ScreenAt(A.sim.Boss.Position, z + 100),
                        face,
                        1);              // f4 Boost_00 TARGET 0 1 100 (no ROTATE)
                    A.PnsOnce("pns_dash_boost_dodge", age - .42f, body, face, 1);                                        // f4 Boost_Dodge
                    PspWindow(
                        "psp_fx_casting02",
                        age,
                        1.32f,
                        3.72f,
                        body,
                        face);                                    // f10 Casting_Loop_Front TARGET 0 1 0
                }
                else if (a == 2)
                {
                    A.AnimaClip(
                        "psp_fx_spinloop",
                        age,
                        body,
                        face,
                        1);                                  // Spin_Loop_Effect_00, deleted at the action change
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = startTick * 32 + phase;

                    if (key != pspCapKey)
                    {
                        pspCapKey = key;
                        pspCapSlot = -1;
                    }

                    if (slot != pspCapSlot)
                    {
                        pspCapSlot = slot;
                        Qa.Capture("proto-sp-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // an animation object made at 'from' and deleted at 'until' (s, the action's clock), also ending with its own ANI
            void PspWindow(string id, float age, float from, float until, Vector2 at, int face)
            {
                if (age < from || age >= until)
                {
                    return;
                }

                A.PnsOnce(id, age - from, at, face, 1);
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PspAddFx(AttackZone clock)
            {
                PspTrackDashAngle();
                int phase = clock.SourceAction, a = phase - 40;

                if (a < 0 || a > 6)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 53);
                var boss = (Vector2)A.sim.Boss.Position;
                const string start = "pns_dash_booststartsmoke_00", end = "pns_dash_boostendsmoke_00";

                if (a == 1)
                {
                    if (PdaDue(age, 60, start))
                    {
                        PnsAdd(
                            baseKey + 1,
                            start,
                            boss,
                            0,
                            startTick + 60 * .06f,
                            -face,
                            0);            // f1 TARGET 0 0 MAP 0, MY OPPOSITE DIRECTION, BOTTOM
                    }

                    if (PdaDue(age, 320, end))
                    {
                        PnsAdd(baseKey + 2, end, boss, 0, startTick + 320 * .06f, -face, 0);              // f3 opposite, BOTTOM
                    }

                    if (PdaDue(age, 420, start))
                    {
                        PnsAdd(baseKey + 3, start, boss, 0, startTick + 420 * .06f, face, 0);           // f4 BOTTOM
                    }

                    if (PdaDue(age, 720, end))
                    {
                        PnsAdd(baseKey + 4, end, boss, 0, startTick + 720 * .06f, face, 0);               // f6 BOTTOM
                    }

                    if (PdaDue(age, 1320, end))
                    {
                        PnsAdd(baseKey + 5, end, boss, 0, startTick + 1320 * .06f, face, 0);             // f10 BOTTOM
                    }

                    if (PdaDue(age, 3720, "psp_fx_castingend01"))
                    {
                        PnsAdd(baseKey + 6, "psp_fx_castingend01", boss, z, startTick + 3720 * .06f, face, 2); // f13 TARGET 0 1 0
                    }

                    if (PdaDue(age, 3720, "psp_fx_castingend00"))
                    {
                        PnsAdd(baseKey + 7, "psp_fx_castingend00", boss, z, startTick + 3720 * .06f, face, 1); // f13 TARGET 0 -1 0
                    }
                }
                else if (a == 2)
                {
                    // T4 [CHECK TIME] 500 -> B4 FrontDust_00 + B5 SpinCrackA_00 / B6 SpinCrackB_00 (TARGET 0 1 0, NORMAL, MY DIRECTION) where the boss was
                    var ev = A.sim.Events;

                    for (int i = 0; i < ev.Count; i++)
                    {
                        var e = ev[i];

                        if (e.Kind != "ProtoSpinCrack")
                        {
                            continue;
                        }

                        float tick = A.sim.TickIndex - e.Age * 60f;
                        int t = Mathf.RoundToInt(tick);

                        if (t < startTick)
                        {
                            continue;
                        }

                        long k = (1L << 54) + (long)t * 4;
                        PnsAdd(k, "psp_fx_frontdust", e.Position, z, t, face, 2);
                        PnsAdd(k + 1, e.Value < .5f ? "psp_fx_spincracka" : "psp_fx_spincrackb", e.Position, z, t, face, 2);
                    }
                }
                else if (a == 3)
                {
                    if (PdaDue(age, 800, "pns_fx_slash2"))
                    {
                        PnsAdd(
                            baseKey + 10,
                            "pns_fx_slash2",
                            boss,
                            z,
                            startTick + 800 * .06f,
                            face,
                            2); // f7 Normal_Slash/Effect/Slash_2_00 TARGET 0 1 0
                    }
                }
                else if (a == 6)
                {
                    if (PdaDue(age, 2300, "psp_fx_cloakspina11"))
                    {
                        PnsAdd(baseKey + 20, "psp_fx_cloakspina11", boss, z, startTick + 2300 * .06f, face, 2); // f4 B0 TARGET 0 1 0
                    }

                    if (PdaDue(age, 2300, "psp_fx_cloakspina00"))
                    {
                        PnsAdd(baseKey + 21, "psp_fx_cloakspina00", boss, z, startTick + 2300 * .06f, face, 0); // TARGET 0 0 0, BOTTOM
                    }
                }
                else if (a == 4)
                {
                    if (PdaDue(age, 0, "pns_jf_counter_effect_00"))
                    {
                        var w = PnsOff(boss, face * 30f, 0); // B2 TARGET 30 1 70
                        PnsAdd(baseKey + 30, "pns_jf_counter_effect_00", w, z + 70, startTick, face, 2);
                        PnsAdd(baseKey + 31, "pns_jf_counter_effect_cover_00", w, z + 70, startTick, face, 3);
                    }

                    for (int k = 0; k < PspParrySmoke.Length; k++)
                    {
                        if (PdaDue(age, PspParrySmoke[k], "pns_jf_boostendsmoke_00"))
                        {
                            PnsAdd(
                                baseKey + 40 + k,
                                "pns_jf_boostendsmoke_00",
                                boss,
                                z,
                                startTick + PspParrySmoke[k] * .06f,
                                face,
                                0); // T3 TARGET 0 1 0 BOTTOM
                        }
                    }
                }
            }

            // ---------------- per object: the ring effecter's parts (they outlive its DESTROY at 500 ms) ----------------
            void PspObjectFx()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoRingEffecter)
                    {
                        continue;
                    }

                    float life = A.PnsLife(o);
                    // v201: the synced ARG (server ProtoRingEffecter): TrackingOffset = (Inner_Distance, Outer_Distance), Required = Effecter_Time, MaxHp =
                    //  Effecter_Num; Time_Interval = Effecter_Time / Effecter_Num (Spinning_3 600 2500 500 5 -> 100 ms, Infinity_Slash_2 200 900 500 2 -> 250)
                    int num = o.MaxHp > 0 ? (int)o.MaxHp : ProtoSpinRules.EffecterNum;
                    float inner = o.MaxHp > 0 ? o.TrackingOffset.x : 600f, outer = o.MaxHp > 0 ? o.TrackingOffset.y : 2500f;
                    int stepMs = o.MaxHp > 0 ? (int)(o.Required / o.MaxHp) : 100;
                    float step = stepMs / 1000f;

                    for (int k = 0; k < o.Counter && k < num; k++)
                    { // T1 [CHECK TIME EX] Time_Interval [REPEAT] Effecter_Num [IMMEDIATE]: Size_Init += Size_Interval, Hit_Object_k_00
                        if (life < k * step)
                        {
                            break;
                        }

                        int type = (o.Variant >> (2 * k)) & 3;

                        if (type > 2)
                        {
                            continue;
                        }

                        float s = PspEffecterSize(k + 1, inner, outer, num);
                        PnsAdd(PnsObjKey(o, 0, k), PspHitObject[type], o.Position, o.StartHeight, o.SpawnTick + k * stepMs * .06f, 1, 2, s);
                    }

                    for (int k = 0; k < num / 2; k++)
                    { // T2 [CHECK TIME EX] 2 x Time_Interval [REPEAT] trunc(Effecter_Num / 2) [IMMEDIATE] (200 / 2; 500 / 1): SpinCrackA / B alternating, BOTTOM, MAP 0
                        if (life < k * 2 * step)
                        {
                            break;
                        }

                        int bottom = (o.Progress + k) & 1;
                        float s = PspEffecterSize(
                            2 * k + 1,
                            inner,
                            outer,
                            num); // after T1's step at the same moment (0 -> 1st, 200 -> 3rd)
                        PnsAdd(
                            PnsObjKey(o, 1, k),
                            bottom == 0 ? "psp_re_spincracka_00" : "psp_re_spincrackb_00",
                            o.Position,
                            0,
                            o.SpawnTick + k * 2 * stepMs * .06f,
                            1,
                            0,
                            s);
                    }
                }
            }

            // Size_Init after n steps of Init (ARG Inner Outer Time Num): 100 x Inner / 600 + n x (100 x Outer / 600 - 100 x Inner / 600) / Num, SCALE PERCENT
            //  (Spinning 600 2500 5: 163 / 227 / ..; Infinity_Slash 200 900 2: 91.7 / 150 -- spec INFINITY-SLASH 5-4)
            static float PspEffecterSize(int n, float inner, float outer, int num)
            {
                float init = 100f * inner / 600f, max = 100f * outer / 600f;
                return (init + n * (max - init) / Mathf.Max(1, num)) / 100f;
            }
            // ---------------- floor pass: Spinning_3's SIMPLE WARNINGs (called at the end of DrawProtoNsGround) ----------------
            int pspWarnKey = int.MinValue;
            Vector2 pspWarnPos;

            void DrawProtoSpGround(AttackZone clock)
            {
                if (clock == null || clock.Age < 0 || clock.SourceAction != 40 + RaidSimulation.ProtoSp3)
                {
                    return;
                }

                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);

                if (pspWarnKey != startTick)
                {
                    pspWarnKey = startTick;
                    pspWarnPos = A.sim.Boss.Position;
                } // POS XY PARENT 0 PARENT 0, not following
                float age = clock.Age + A.PresentationExtrapolation();
                var c = A.ScreenAt(pspWarnPos, 0);
                A.DrawSimpleWarningRing(
                    c,
                    ProtoSpinRules.SafeOuter,
                    ProtoSpinRules.SafeInner,
                    age,
                    2.3f,
                    .2f,
                    0); // B13 / B14 RING 2500 / 500 TIME 2300 POST 200 Clositer_Red
                float inner = clock.InnerRadius;

                if (clock.Offset.y >= 1 && inner > 0)
                {
                    float outer = inner + ProtoSpinRules.CircleBand; // B14 RING SIZE Out In, NO GAUGE, VIOLET
                    A.DrawSimpleWarningCircle(c, outer, age, 2.3f, .2f, 1, true);
                    A.DrawSimpleWarningCircle(c, inner, age, 2.3f, .2f, 1, true);
                }
            }

            // ---------------- cover pass: screen_slash_ex (COVER) ----------------
            void DrawProtoSpCover()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoScreenSlashEx)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;
                    float age = A.PnsAge(o), life = A.PnsLife(o), deg = o.Variant;
                    var at = A.ScreenAt(o.Position, o.StartHeight);

                    if (o.State <= 1)
                    { // Warning_Loop lives until Slash_End deletes it
                        var keep = A.animaClipTint;
                        A.animaClipTint = new Color(1, 1, 1, Mathf.Clamp01(life / .2f));
                        PspTurned("psp_sx_pusleline_01", life, at, face, deg, 1.3f, 1f);
                        A.animaClipTint = keep;
                    }

                    if (o.State == 0)
                    {
                        PspTurned("psp_sx_pusleline_front00", life, at, face, deg, 1f, 1f);
                        A.PnsOnce("psp_sx_popup1start_00", life, at, face, 1);

                        if (life >= .6f)
                        {
                            A.AnimaClip("psp_sx_popup1normalloop_00", life - .6f, at, face, 1); // DELAY DO BEHAVIOR ME 1 600
                        }
                    }
                    else if (o.State == 1)
                    {
                        var keep = A.animaClipTint;
                        A.animaClipTint = new Color(1, 1, 1, Mathf.Clamp01(age / .2f));
                        PspTurned("psp_sx_arclightningline_00", age, at, face, deg, 1.3f, 1f);
                        A.animaClipTint = keep;
                        A.AnimaClip("psp_sx_popup1glitchloop_00", age, at, face, 1);
                    }
                    else
                    {
                        PspTurned("psp_sx_arclightningline_end_00", age, at, face, deg, 1.3f, 1f); // DRAW LAYER LEVEL 0
                        A.PnsOnce("psp_sx_popup1exp_00", age, at, face, 1);
                        PspTurned("psp_sx_pusleline_end_00", age, at, face, deg, 1.3f, 1f);
                    }
                }
            }

            // a clip with [SCALE] sx sy then [ROTATE BY DEGREE] deg (positive = up on screen) in map space, mirrored for a left-facing object
            void PspTurned(string id, float t, Vector2 at, int face, float deg, float sx, float sy)
            {
                if (t < 0 || t >= A.PnsLen(id))
                {
                    return;
                }

                var saved = A.MapSpace(at);

                if (face < 0)
                {
                    GUI.matrix = GUI.matrix * Matrix4x4.TRS(
                        at,
                        Quaternion.identity,
                        Vector3.one) * Matrix4x4.Scale(new Vector3(-1, 1, 1)) * Matrix4x4.TRS(
                        -(Vector3)at,
                        Quaternion.identity,
                        Vector3.one);
                }

                if (deg != 0)
                {
                    RotateLocal(-deg, at);
                }

                A.AnimaClip(id, t, at, sx, sy);
                GUI.matrix = saved;
            }
        }
    }
}
