#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v195 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) Dash_Attack group -- attack 27 (Dash_Attack_Pre) -> 28 / 29 / 30 / 31
    // (Dash_Attack_0 / 1 / 2 / 3), parry branch attack 1 (Dash_Attack_Parry). Server simulation only. Source: Research/prototype-ai-20261115/
    // DASH-ATTACK-SPEC.md (numbers below are its tables; token offsets there), NORMAL-SLASH-SPEC.md ("NS") for the shared passives, engine rules
    // ([CHECK RAID SYMBOL] 205 != 1).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 3 (ProtoDaGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, parry cooltime PROC 14-16 and Parrying_On / Off.
    // Actions (ProtoNsAction; clock SourceAction = 30 + action): 0 Attack_On (440), 1 Dash_Attack_0, 2 _1, 3 _2 (5690 each, f15 -> next),
    //   6 Dash_Attack_3 (13040 -> Attack_Off), 4 Dash_Attack_Parry (2370 -> Attack_Off), 5 Attack_Off (980). Pre: Att_Mode_Enable 0 -> Attack_On
    //   (f5 SET ATTACK ACTION 28), else _0 at once. Without a parry: 440 + 3 x 5690 + 13040 + 980 = 31530 ms.
    // _0 / _1 / _2 (spec 2; Dash_Distance D = 700 / 800 / 900):
    //   f0 (0): the farthest player (GET TARGET 1 DISTANCE HIGH) -> target_object (109129124) at him (POS TARGET 0 TARGET 1, follows x / y,
    //     ARG 1 id 1500), SET DIRECTION TO CHECKUP, warning BOX D x 100 from the boss (TIME 3000 + 200, angle follows him for 1500 ms -- object
    //     ProtoDashWarning, ENGINE-Q-MOVE-HIT 1); pulse_drone_manager (109130045) at the boss.
    //   f1 (3000): target_object x >= boss x -> RIGHT else LEFT; Dash_Angle = getAngle(boss, target_object, +1 / -1) (NOTES getAngle); move
    //     (D cos A, -D sin A) UNIFORM [FRAME] 1 2 (3000 -> 3370) USE MY DIRECTION BASE USE ZPOS ZERO; target_object -> End; T6 on: every tick
    //     until f3 the Loop pulse_drones at [DISTANCE] <= 150 from the boss -> Pulse_Drone_Destroy.
    //   f3 (3370): T6 off, forward 20 ACCEL [FRAME] 3 6 (-> 3690). f7 (3690): [ATTACKRECT] RESET (client: CIRCLE 600 warning, no gauge, 1000 + 200).
    //   f9 (3890): the 2 Loop drones closest to the boss -> Pulse_Drone_Shot (chain, see the drone). f10 (4490): ring_slash (POS 0 0 60, ARG 80 1000 600).
    //   ANI: f1-f6 (3000-3690) ATTACK CIRCLE -75 -22 3 150 45 150 and _0 f10-f11 (4490-4590) / _1 _2 f10-f12 (4490-4640) ATTACK CIRCLE
    //     -295 -85 2 590 170 250, both Attack_Slash 90, once per target between RESETs (so body once + slash once).
    // _3 (spec 3): ON SET ACTION Init_Dash (seat permutation of 0..3), Parrying_On / Off; f0: slash_line Num 0 (ARG 3360 1000 0 0 5000) at the
    //   player in seat Target_0 (follows his y) or at the map point (785, 380); f1-f4 (1000-1560) faces and dashes to line 0 (ACCEL, ZPOS ZERO);
    //   f6 (1660) a remaining target_object -> End; f8 (1860) lines 1 / 2 / 3 (2900 1900 / 4360 3360 / 5820 4820, Auto 5000; empty seat ->
    //   (rr(385,1185), 460 / 220 / 300)); f9 (3200, parryable only) line 3 -> Slash_Change_Violet; jumps in place (PARABOLA apex 110) f11-f14,
    //   f21-f24, f31-f34, f41-f44; dashes to line 1 / 2 / 3 at f15-f17, f25-f27, f35-f37 (ACCEL); f41 (7560, parryable) line 3 -> Slash_Shot and
    //   f41 / f42 / f43 (7560 / 7620 / 7720) IS IN RECT AREA 3000 x 90, PARENT OFFSET -1500 0 (boss x +-1500, map y +-45, height ignored) ->
    //   APPEND HIT Dash_Slash_Ex 52 on every frame (ENGINE-Q-MOVE-HIT 2: no already-hit record); f52 (9140) T18 / T19 on + pulse_bullet_converter
    //   (ARG 100 2 1620); T18 [CHECK TIME] 30: the 2 Loop slash_line_bottoms closest to the boss -> Bottom_End; T19 [CHECK TIME EX] 30 [REPEAT] 15:
    //   a random Bottom_End bottom -> pulse_bullet POS rr(-60,60) 0 TARGET rr(0,60) ARG rr(-200,200) rr(-60,60) rr(250,300) 4000; f55 (10760)
    //   both off; f60 (13040) Attack_Off.
    // Dash_Attack_Parry (spec 5): f0 NEUTRALIZE SHIELD GAUGE CHANGE % -10 (= Boss.Stagger + 10, as NS), back 200 PARABOLA apex 80 [FRAME] 0 4
    //   STOP MOVE UNABLE POS, every slash_line_disc DESTROY, [CHECK TIME] 200: every slash_line_bottom not in etc 2 -> Bottom_End_Destroy (no
    //   explosion, 720 ms); f5 (650) back 120 ACCEL [FRAME] 5 6 STOP MOVE UNABLE POS; f9 (2370) Attack_Off.
    // Parry (user decision "existing rules", as NS): only _3 is parry type. With Parrying_Attack == 1 the f41-f43 rect hits carry GuardCue 2
    //   (violet, tag ProtoDaRectHit); one parried by the existing guard branch (RaidSimulation.cs) -> Dash_Attack_Parry at once. Without it there is
    //   no rect hit and line 3 is red and fires by itself (1860 + 5820).
    // Engine-confirmed and used here (2026-11-15 files): CREATE PASSIVEOBJECT PATTERN (one cell per CREATE TIME -> one per frame at 60 Hz,
    //   row-major, cell value 0 = INDICES[0], x = MAP x + c GAP x + r LINE OFFSET, y = MAP y + r GAP y, z 0, MOVABLE POS ONLY skips the cell);
    //   the drones' parent = the manager, re-parented to the boss when the manager is removed, [parent dead] looks at the top active parent ->
    //   the drones survive the manager's DESTROY at 3000 ms and go with the boss (and the neutralize list, which holds 109129123/124/109130045);
    //   GET TARGET n DISTANCE LOW / HIGH = sort by the [DISTANCE] metric from the trigger's owner, keep the first n (fewer is fine, none = the
    //   trigger fails), stable for <= 32 candidates; GET TARGET RANDOM; [POS] per axis (x / y unspecified -> TARGET, z TARGET); a created object's
    //   default direction = its target's; TIME FOR BOX ANGLE TO FOLLOW TARGET (origin fixed at the boss, angle = atan2 to the target, frozen
    //   after t, direction forced right); APPEND HIT re-hits every FRAME SET frame; same-tick triggers after an action-change request still run;
    //   ON SET ACTION before FRAME 0; CHECK TIME base = first evaluation after the trigger is switched on, reset by SET TRIGGER ENABLE OFF;
    //   INTERPOLATION end on an unmovable point = stays.
    // Reading (not engine-confirmed) -- the most direct reading of the data, needed for the attack to work at all:
    //     1P / 2P / 3P = seats 1 / 2 / 3, the 4th player has no seat (-1); seat 0 never matches, so the line whose Init_Dash seat
    //     (Dash_Attack_Target_n, a permutation of 0..3 over the four lines) is 0 always takes the empty-seat path (map point, no follow) -- that
    //     is line Num 0 only when Target_0 rolls 0; the 4th player is never a line target. One function: ProtoDashSeat. Which players the
    //     raid branch's slots really hold is still engine-unconfirmed.
    //   * the order of candidates with equal distance (and the input list order) = EldirObjects / Players order (engine: list order unconfirmed);
    //   * the pattern helper is made on the manager's first update and makes its first cell on the next tick (one per tick after that);
    //     the pattern's [DIRECTION] (constant 1 in the packet) is not used -- the drone's Start sets a random direction anyway;
    //   * the drones are [pass all]: their own moves (Start / Destroy / End) skip the movable check;
    //   * the boss's dash in _0-_2 is a ME move (spec 7-5) whose OFFSET is the computed (D cos A, -D sin A); Dash_Distance_X / Y are not truncated;
    //   * target_object keeps its POS offset (0, +1) while it follows; the warning keeps following while its target lives (Hp > 0);
    //   * Init_Dash: rs(0,1,2,3) then randomSelectExcept as one draw over the remaining seats each (the last one without a draw);
    //   * the line search "Num_ID == n" takes the last active slash_line with that Num_ID (Normal_Slash_2_2's lines also have Num_ID 0);
    //   * WHICH PLAYER seat match uses living players in the boss room;
    //   * T19's POS rr are drawn before its ARG rr; the crack's direction is the slash_line_bottom's Direction (NS keeps it 1 -- its Start's
    //     SET DIRECTION RANDOM is not modelled; rr(-60,60) is symmetric);
    //   * Convert_Num 2 picks two distinct Loop bullets with one draw each (the engine's shuffle is unread);
    //   * the parry is decided at the first violet rect hit that the existing guard rules accept (the checker's CHECK FRAME 43 judgement at 7720
    //     is not modelled separately); the remaining rect hits then do not happen because the action changed at the end of that tick (the
    //     parry branch runs after the tick's pass, like every request -- v197). The QA forced parry ('27p') parries at the checker moment 7720
    //     instead, after all three rect hits (7560 / 7620 / 7720);
    //   * the rect edges are included; the rect uses the players' foot points;
    //   * Slash_Change_Violet's warning TIME 4360 / VIOLET / DRAW DEPTH 1 and every other warning, effect, sound, shaking and the background
    //     object are presentation (client from the state below).
    // Unconfirmed, kept as the data says (spec 6): [미확인 1] the missing ANI Dash_Effect/Effect/BoostEndSmoke_00.ani (server-irrelevant; the
    //   client draws nothing); [미확인 8] a violet line whose boss left _3 before f41 stays (no trigger fires or ends it; neutralize / boss death
    //   remove it); [미확인 11] SET USE HOMING 0 (no effect modelled); NS[미확인 7] perfect condition / input window (existing guard rules);
    //   NS[미확인 18] rr bounds (inclusive, as NS; the engine's table-6 function looks top-exclusive but its name is not matched).
    // Not built: hard difficulty (205 = 1 branch: checker f31 CHECK FRAME 41, violet TIME 1400); [CHARACTER PARRYING ADD COUNT] 1 (no player
    //   parry gauge in the project); background_object (109130043) Attack_Loop / Attack_Crash; slash_line_clipping (shader mask); Drill_Term
    //   effects (T10, visual only).
    // Synced state for the client (zones + EldirObjects):
    //   * the clock zone ProtoNsClock: SourceAction 30 + action (above), Facing, Offset = (boss z, Parrying_Attack), TargetId = _0-_2's farthest player.
    //   * hit zones: ProtoNsSlashHit (Attack_Slash 90: dash body + slash), ProtoDaRectHit (Dash_Slash_Ex 52, GuardCue 2), ProtoDaBeamHit (pulsebeam
    //     144), ProtoNsRingLoopHit / ProtoNsRingExpHit, ProtoNsDiscHit (120), ProtoNsBottomHit (62), ProtoNsBulletHit (80).
    //   * events: ProtoDashAttack (start), ProtoNsAction (value 30 + action), ProtoNsParryable, ProtoDashAngle (value = Dash_Angle deg, positive up),
    //     ProtoTargetObject / ProtoTargetObjectStop / ProtoTargetObjectEnd, ProtoDashWarning, ProtoDroneManager, ProtoDroneShot / ProtoDroneDestroy
    //     (value = drone id), ProtoDashLine (value = Num_ID), ProtoSlashLineStop, ProtoSlashLineViolet, ProtoSlashShot, ProtoDashParry,
    //     ProtoDashParryBranch, ProtoNormalSlashEnd (value 3).
    //   * objects: see each kind's comment below (and slash_line / disc / bottom / converter / bullet in ProtoNormalSlash.cs).
    public static class ProtoDashRules
    {
        public const int StepMs = 5690, LastMs = 13040, ParryMs = 2370;
        public static readonly int[] DashDistance = { 700, 800, 900 };
        public static readonly float[] Body = { -75, -22, 3, 150, 45, 150 },
            Slash = { -295, -85, 2, 590, 170, 250 },
            DroneBeam =
        {
            -135,
            -37,
            -250,
            270,
            75,
            250
        };
        public const float RectBonus = 52, BeamBonus = 144, RectHalfX = 1500, RectHalfY = 45;
        // pulse_drone_manager [CREATE PASSIVEOBJECT PATTERN]
        public const float PatternX = -135, PatternY = 200, GapX = 200, GapY = 60, LineOffset = 60;
        public const int PatternCols = 10, PatternRows = 6, ManagerLifeMs = 3000;
        // pulse_drone
        public const int DroneStartMs = 480,
            DroneShotJudgeMs = 80,
            DroneChainMs = 80,
            DroneShotEndMs = 845,
            DroneDestroyMoveMs = 640,
            DroneDestroyMs = 1160,
            DroneEndMoveMs = 570,
            DroneEndMs = 570;
        public const float DroneZ = 150, DroneDestroyRange = 150, DroneLimitLeft = -120, DroneLimitRight = 1690;
        // target_object / warning
        public const int TargetStartMs = 720,
            TargetEndMs = 720,
            TargetFollowMs = 1500,
            TargetCheckMs = 50,
            WarnTimeMs = 3000,
            WarnPostMs = 200,
            WarnFollowMs = 1500;

        // getAngle(x1, y1, x2, y2, k) = atan2f(y1 - y2, (x2 - x1) k) deg (NOTES)
        public static double GetAngle(float x1, float y1, float x2, float y2, int k) => Math.Atan2(y1 - y2, (x2 - x1) * k) * 57.2958;
    }

    public partial class RaidSimulation
    {
        public const int ProtoDaGroup = 3, ProtoDa0 = 1, ProtoDa1 = 2, ProtoDa2 = 3, ProtoDa3 = 6;
        public const string ProtoDaRectHit = "ProtoDaRectHit", ProtoDaBeamHit = "ProtoDaBeamHit";
        // state (checkpointed): Init_Dash's seats (Target_n in bits 4n..4n+3), T19's [CHECK TIME EX] base (1/3 ms in the action) and fire count.
        //  T6 / T18 on = ProtoNsRepOn, T18's / the parry's [CHECK TIME] base = ProtoNsBase (both reset at every action start).
        public int ProtoDaSeats, ProtoDaB19, ProtoDaN19;

        void ResetProtoDa()
        {
            ProtoDaSeats = ProtoDaB19 = ProtoDaN19 = 0;
        }

        int ProtoDaLengthMs(int action) => action == ProtoDa3
            ? ProtoDashRules.LastMs
            : action == ProtoNsParry ? ProtoDashRules.ParryMs : ProtoDashRules.StepMs;

        //  Change only here if the seat mapping is revised.
        public static int ProtoDashSeat(PlayerState p) => p != null && p.Id >= 0 && p.Id <= 2 ? p.Id + 1 : -1;

        // 2026-12-06 user decision (12-player interfere): dash / infinity slash pick the owner party's seats only (the owner sits at slots 0..3, so
        //  ProtoDashSeat already never matches a guest; OwnerPartySeat states it); guests are hit by area only, the action length stays original
        PlayerState ProtoDaSeatPlayer(int seat)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (ProtoNsAlive(p) && OwnerPartySeat(p) && ProtoDashSeat(p) == seat)
                {
                    return p;
                }
            }

            return null;
        }

        int ProtoDaSeat(int n) => (ProtoDaSeats >> (4 * n)) & 15;

        void ProtoDaBegin()
        {
            ProtoNsGroup = ProtoDaGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 대시 어택";
            Emit("ProtoDashAttack", Boss.Position, ProtoDaGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoDa0); // Pre: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 28), else Dash_Attack 1 = _0 at once
        }

        // the group's triggers between (from, now] (1/3 ms); true when the action changed
        bool ProtoDaEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            int a = ProtoNsAction;

            if (a == ProtoNsParry)
            {
                if (F(0))
                {
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f); // [NEUTRALIZE SHIELD GAUGE CHANGE] % -10
                    }

                    Emit("ProtoDashParryBranch", Boss.Position, ProtoDaGroup, -1);
                    ProtoMoveSelf(-200, 80, 2, MvStopUnable | MvFrame, false, 0, 650);

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoSlashDisc)
                        {
                            o.Active = false;
                        }
                    } // T10: every disc DESTROY
                    ProtoNsRepOn = 1;
                    ProtoNsBase = now; // T9 [CHECK TIME] 200: base = its first evaluation
                }

                if (ProtoNsRepOn == 1 && now - ProtoNsBase > 600)
                {
                    ProtoNsBase += 600;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoSlashBottom && o.State != 3)
                        {
                            EldirState(o, 3);
                            o.Counter = 0;
                        }
                    }
                } // -> Bottom_End_Destroy
                if (F(650))
                {
                    ProtoMoveSelf(-120, 0, 1, MvStopUnable | MvFrame, false, 650, 700);
                }

                if (F(ProtoDashRules.ParryMs))
                {
                    ProtoNsRequest(ProtoNsOff); // v197: a request; the rest of the pass still runs (ENGINE-Q-TRIGGER 2-1)
                }

                return false;
            }

            if (a >= ProtoDa0 && a <= ProtoDa2)
            {
                int D = ProtoDashRules.DashDistance[a - ProtoDa0];

                if (F(0))
                {
                    var t = ProtoNsPick(true); // GET TARGET 1 DISTANCE HIGH
                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoDaTargetObject(t);
                        ProtoNsFace(t.Position);
                        ProtoDaWarning(t, D);
                    }

                    ProtoDaManager(); // T5
                }

                if (F(3000))
                {
                    var tobj = ProtoDaLast(NabelObjectiveKind.ProtoTargetObject, -1);

                    if (tobj != null)
                    { // T1 (CHECKED NO > 0)
                        var b = EldirPx(Boss.Position);
                        var p = EldirPx(tobj.Position);
                        int k = p.x >= b.x ? 1 : -1;
                        double A = ProtoDashRules.GetAngle(b.x, b.y, p.x, p.y, k), r = A * Math.PI / 180;
                        float dx = (float)(D * Math.Cos(r)), dy = (float)(-D * Math.Sin(r));
                        ProtoNsFacing = k; // SET DIRECTION RIGHT / LEFT
                        ProtoMoveTo(
                            new Vector2(b.x + (k > 0 ? dx : -dx), b.y + dy),
                            0,
                            0,
                            MvFrame,
                            ProtoNsTick * 50 + 3000 * 3,
                            370 * 3,
                            -1); // [FRAME] 1 2 UNIFORM, USE MY DIRECTION BASE, ZPOS ZERO
                        ProtoNsRepOn = 1; // T6 on (T10 Drill_Term effects: visual)
                        Emit("ProtoDashAngle", Boss.Position, (float)A, -1);
                        ProtoDaTargetEnd(tobj); // T11: SET CUSTOM ACTION 2 after T1 read it
                    }
                }

                if (F(3370))
                {
                    ProtoNsRepOn = 0;
                    ProtoMoveSelf(20, 0, 1, MvFrame, true, 3370, 320);
                } // T2 -> B4: T6 off, [FRAME] 3 6 forward 20 ACCEL
                if (F(3690))
                {
                    ProtoNsHits = 0; // B5 [ATTACKRECT] RESET
                }

                if (F(3890))
                {
                    var b = EldirPx(Boss.Position);

                    foreach (var d in ProtoDaNearest(NabelObjectiveKind.ProtoPulseDrone, 1, b, 2))
                    {
                        ProtoDroneShot(d);
                    }
                } // T9
                if (F(4490))
                {
                    ProtoRing(0, 80); // T4 -> B6 ring_slash POS 0 0 60, ARG 80 1000 600
                }

                if (ProtoNsRepOn == 1)
                { // T6: Loop drones within [DISTANCE] 150 of the boss -> Pulse_Drone_Destroy
                    var b = EldirPx(Boss.Position);

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active
                            && o.Kind == NabelObjectiveKind.ProtoPulseDrone
                            && o.State == 1
                            && EldirSprayRules.Distance(b, EldirPx(o.Position)) <= ProtoDashRules.DroneDestroyRange)
                        {
                            ProtoDroneDestroy(o);
                        }
                    }
                }

                if (F(ProtoDashRules.StepMs))
                {
                    ProtoNsRequest(a == ProtoDa2
                        ? ProtoDa3
                        : a + 1); // SET GROUP ACTION Dash_Attack 2 / 3 / 4 (v197: request, applied after the pass)
                }

                return false;
            }

            if (a == ProtoDa3)
            {
                if (F(0))
                {
                    // Init_Dash: Target_0 = rs(0,1,2,3), Target_1..3 = randomSelectExcept(the others)
                    int left = 0xF, seats = 0;

                    for (int n = 0; n < 4; n++)
                    {
                        int cnt = 4 - n, k = cnt > 1 ? (int)(NextRandom() % (uint)cnt) : 0;
                        int s = 0;

                        for (; s < 4; s++)
                        {
                            if ((left & (1 << s)) != 0 && k-- == 0)
                            {
                                break;
                            }
                        }

                        left &= ~(1 << s);
                        seats |= s << (4 * n);
                    }

                    ProtoDaSeats = seats;
                    ProtoNsParryDecision(); // T23: Parrying_On / Off (T26-T29 on / off)
                    ProtoDaLine(0, 3360, 1000); // T6 (f0)
                }

                if (F(1000))
                {
                    ProtoDaLineDash(0, 1000, 560, true);
                }

                if (F(1660))
                {
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoTargetObject && o.State != 2)
                        {
                            ProtoDaTargetEnd(o);
                        }
                    }
                } // T5
                if (F(1860))
                {
                    ProtoDaLine(1, 2900, 1900);
                    ProtoDaLine(2, 4360, 3360);
                    ProtoDaLine(3, 5820, 4820);
                } // T7 / T8 / T9
                if (F(3200) && ProtoParrying == 1)
                {
                    var l = ProtoDaLineByNum(3);

                    if (l != null && l.State == 0)
                    {
                        EldirState(l, 2);
                        l.NextActionTick = -300;
                        Emit("ProtoSlashLineViolet", l.Position, l.Id, -1);
                    }
                } // T24: CK B32 Slash_Change_Violet
                if (F(3360))
                {
                    ProtoMoveSelf(0, 110, 2, MvFrame, false, 3360, 540);
                }

                if (F(3900))
                {
                    ProtoDaLineDash(1, 3900, 240, false);
                }

                if (F(4760))
                {
                    ProtoMoveSelf(0, 110, 2, MvFrame, false, 4760, 540);
                }

                if (F(5300))
                {
                    ProtoDaLineDash(2, 5300, 240, false);
                }

                if (F(6160))
                {
                    ProtoMoveSelf(0, 110, 2, MvFrame, false, 6160, 540);
                }

                if (F(6700))
                {
                    ProtoDaLineDash(3, 6700, 240, false);
                }

                if (F(7560))
                {
                    ProtoMoveSelf(0, 110, 2, MvFrame, false, 7560, 460);
                }

                if (ProtoParrying == 1)
                {
                    // T28 [FRAME SET] 41 42 43 (v197, ENGINE-Q2-ACTION-HIT 1, engine-confirmed): true once per listed frame -- its first pass, a skipped
                    //  frame's own pass included -- so one call per frame even if a tick covered two of them; APPEND HIT has no already-hit record
                    if (F(7560))
                    {
                        ProtoDaRectHits();
                    }

                    if (F(7620))
                    {
                        ProtoDaRectHits();
                    }

                    if (F(7720))
                    {
                        ProtoDaRectHits();
                    }

                    if (F(7560))
                    {
                        var l = ProtoDaLineByNum(3);

                        if (l != null && l.State != 1)
                        {
                            ProtoSlashLineShot(l);
                        }
                    } // T29: SET CUSTOM ACTION 0 (Slash_Shot)
                }

                if (F(9140))
                {
                    ProtoNsRepOn = 1;
                    ProtoNsBase = now;
                    ProtoDaB19 = now;
                    ProtoDaN19 = 0;
                    ProtoConverter(100, 2, 1620);
                } // T2 -> B3 (T18 / T19 on), T20 -> B25
                if (F(10760))
                {
                    ProtoNsRepOn = 0; // T15 -> B20
                }

                if (ProtoNsRepOn == 1)
                {
                    var b = EldirPx(Boss.Position);

                    if (now - ProtoNsBase > 90)
                    {
                        ProtoNsBase += 90;

                        foreach (var o in ProtoDaNearest(NabelObjectiveKind.ProtoSlashBottom, 1, b, 2))
                        {
                            EldirState(o, 2);
                            o.Counter = 0;
                        }
                    } // T18 -> Bottom_End
                    if (ProtoDaN19 < 15 && now - ProtoDaB19 >= 90)
                    {
                        ProtoDaB19 += 90;
                        ProtoDaN19++; // T19
                        int n = 0;

                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.ProtoSlashBottom && o.State == 2)
                            {
                                n++;
                            }
                        }

                        if (n > 0)
                        {
                            int k = (int)(NextRandom() % (uint)n);

                            for (int i = 0; i < EldirObjects.Count; i++)
                            {
                                var o = EldirObjects[i];

                                if (o.Active && o.Kind == NabelObjectiveKind.ProtoSlashBottom && o.State == 2 && k-- == 0)
                                {
                                    ProtoDaCrackBullet(o);
                                    break;
                                }
                            }
                        }
                    }
                }

                if (F(ProtoDashRules.LastMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T10 -> B15 Attack_Mode_OnOff 1 (v197: request, applied after the pass)
                }

                return false;
            }

            return false;
        }

        void ProtoDaShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            int a = ProtoNsAction;

            if (a < ProtoDa0 || a > ProtoDa2)
            {
                return;
            }

            if (In(3000, 3690))
            {
                ProtoNsBossShape(1, ProtoDashRules.Body, ProtoSlashRules.SlashBonus, ProtoNsSlashHit, 0);
            }

            if (In(4490, a == ProtoDa0 ? 4590 : 4640))
            {
                ProtoNsBossShape(1, ProtoDashRules.Slash, ProtoSlashRules.SlashBonus, ProtoNsSlashHit, 0);
            }
        }

        // T28: [WHICH ENEMY] [IS IN RECT AREA] [RECT INFO] 3000 90 [ANGLE] 0 [PARENT OFFSET] -1500 0 + [IS DAMAGE ENABLE] 1 -> APPEND HIT (Dash_Slash_Ex)
        void ProtoDaRectHits()
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 2))
                {
                    continue;
                }

                var q = EldirPx(p.Position);

                if (Math.Abs(q.x - b.x) <= ProtoDashRules.RectHalfX && Math.Abs(q.y - b.y) <= ProtoDashRules.RectHalfY)
                {
                    ProtoNsHit(p, ProtoDashRules.RectBonus, ProtoDaRectHit, 2);
                }
            }
        }

        // ON CHARACTER PARRYING SUCCESS with a perfect checker (called from DamagePlayer's parry branch): _3 -> Dash_Attack_Parry
        void ProtoDaParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoDaGroup || ProtoNsAction != ProtoDa3 || ProtoParrying != 1)
            {
                return;
            }

            ProtoNsParries++;
            Emit("ProtoDashParry", Boss.Position, ProtoDaGroup, -1);
            ProtoNsEnter(ProtoNsParry); // B33 SET GROUP ACTION Dash_Attack 5
        }

        // ---------------- helpers ----------------
        NabelObjective ProtoDaLast(NabelObjectiveKind kind, int state)
        {
            NabelObjective r = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && (state < 0 || o.State == state))
                {
                    r = o;
                }
            }

            return r;
        }

        NabelObjective ProtoDaLineByNum(int num)
        {
            NabelObjective r = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoSlashLine && o.Progress == num)
                {
                    r = o;
                }
            }

            return r;
        }

        // [GET TARGET] n DISTANCE LOW over the active objects of a kind in a state: ascending [DISTANCE] from (px), stable in list order
        List<NabelObjective> ProtoDaNearest(NabelObjectiveKind kind, int state, Vector2 fromPx, int n)
        {
            var list = new List<NabelObjective>();
            var dist = new List<int>();

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != kind || o.State != state)
                {
                    continue;
                }

                int d = EldirSprayRules.Distance(fromPx, EldirPx(o.Position));
                int at = list.Count;

                while (at > 0 && dist[at - 1] > d)
                {
                    at--;
                }

                list.Insert(at, o);
                dist.Insert(at, d);
            }

            if (list.Count > n)
            {
                list.RemoveRange(n, list.Count - n);
            }

            return list;
        }

        // _3 lines: CK at the seat's player (POS TARGET 0 TARGET 0 MAP 0, FOLLOWING TARGET 0 1 0) or ME at the map point; USE MY DIRECTION
        void ProtoDaLine(int num, int warnMs, int followMs)
        {
            var p = ProtoDaSeatPlayer(ProtoDaSeat(num));
            Vector2 at;

            if (p != null)
            {
                at = p.Position;
            }
            else
            {
                float x = num == 0 ? ProtoSlashRules.CentreX : ProtoNsRr(785 - 400, 785 + 400),
                    y = num == 0
                    ? 380
                    : num == 1 ? 340 + 120 : num == 2 ? 340 - 120 : 340 - 40;
                at = EldirMap(x, y);
            }

            var o = EldirSpawn(NabelObjectiveKind.ProtoSlashLine, at, p != null ? p.Id : -1);
            o.Variant = 0;
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.StartHeight = 0;
            o.Required = warnMs;
            o.Hp = followMs;
            o.MaxHp = 5000;
            o.Progress = num;
            o.NextActionTick = 0;
            Emit("ProtoDashLine", o.Position, num, p != null ? p.Id : -1);
        }

        // faces the Num_ID line and dashes to its position (ACCEL, OFFSET 0); startMs / lenMs = the [FRAME] a b span
        void ProtoDaLineDash(int num, int startMs, int lenMs, bool zeroZ)
        {
            var l = ProtoDaLineByNum(num);

            if (l == null)
            {
                return;
            }

            var b = EldirPx(Boss.Position);
            var p = EldirPx(l.Position);
            int k = p.x >= b.x ? 1 : -1;
            Emit(
                "ProtoDashAngle",
                Boss.Position,
                (float)ProtoDashRules.GetAngle(b.x, b.y, p.x, p.y, k),
                -1); // Update_Angle_Right / Left (Boost rotation)
            ProtoNsFace(l.Position); // SET DIRECTION TO CHECKUP
            ProtoMoveTo(p, zeroZ ? 0 : l.StartHeight, 1, MvFrame, ProtoNsTick * 50 + startMs * 3, lenMs * 3, -1);
        }

        // T19 (CK on the chosen crack): pulse_bullet POS rr(-60,60) 0 TARGET rr(0,60), ARG rr(-200,200) rr(-60,60) rr(250,300) 4000, the crack's direction
        void ProtoDaCrackBullet(NabelObjective crack)
        {
            int rx = ProtoNsRr(-60, 60), rz = ProtoNsRr(0, 60);
            int sx = ProtoNsRr(-200, 200), sy = ProtoNsRr(-60, 60), sz = ProtoNsRr(250, 300);
            var c = EldirPx(crack.Position);
            int dir = crack.Direction >= 0 ? 1 : -1;
            float x = c.x + (dir > 0 ? rx : -rx), y = c.y, z = crack.StartHeight + rz;
            var o = EldirSpawn(NabelObjectiveKind.ProtoPulseBullet, EldirMap(x, y), -1);
            o.StartHeight = z;
            o.Direction = dir;
            o.State = 0;
            o.Counter = 0;
            o.Required = ProtoNsRr(4000 - 1000, 4000 + 1000); // Start ON SET ACTION: Loop_Time = rr(Loop_Time - 1000, Loop_Time + 1000)
            ProtoObjMove(o, EldirMap(x + (dir > 0 ? sx : -sx), y + sy), z + sz, 1, ProtoSlashRules.BulletStartMs); // [FRAME] 0 12 ACCEL
        }

        // ---------------- target_object (Kind ProtoTargetObject) ----------------
        // OwnerId = the followed player (-1 after REMOVE MOVE PARENT); TrackingOffset = the POS offset kept while following (0, +1); Required =
        //  Following_Time_End (ms from the spawn); Hp = Following_Time; State 0 Target_Object_Start (720), 1 Loop, 2 End (720 -> DESTROY)
        void ProtoDaTargetObject(PlayerState t)
        {
            var q = EldirPx(t.Position);
            var o = EldirSpawn(NabelObjectiveKind.ProtoTargetObject, EldirMap(q.x, q.y + 1), t.Id);
            o.TrackingOffset = new Vector2(0, 1);
            o.Hp = ProtoDashRules.TargetFollowMs;
            o.Required = ProtoDashRules.TargetFollowMs;
            o.State = 0;
            o.StartHeight = 0;
            o.Direction = ProtoNsFacing;
            Emit("ProtoTargetObject", o.Position, o.Id, t.Id);
        }

        void ProtoDaTargetEnd(NabelObjective o)
        {
            EldirState(o, 2);
            Emit("ProtoTargetObjectEnd", o.Position, o.Id, -1);
        }

        void UpdateProtoTargetObject(NabelObjective o)
        {
            int a = ProtoObjAge(o), life = (TickIndex - o.SpawnTick) * 50;

            if (o.OwnerId >= 0)
            {
                var p = ProtoNsPlayerById(o.OwnerId);

                if (p != null)
                {
                    var q = EldirPx(p.Position);
                    o.Position = EldirMap(q.x + o.TrackingOffset.x, q.y + o.TrackingOffset.y);
                }
            }

            if (o.State == 0)
            {
                if (a >= ProtoDashRules.TargetStartMs * 3)
                {
                    EldirState(o, 1);
                }

                return;
            }

            if (o.State == 1)
            {
                if (o.OwnerId >= 0 && ProtoCheckTime(a, ProtoDashRules.TargetCheckMs * 3) && life >= o.Required * 3)
                {
                    o.OwnerId = -1;
                    Emit("ProtoTargetObjectStop", o.Position, o.Id, -1);
                }

                return;
            } // T0 [CHECK TIME] 50
            if (a >= ProtoDashRules.TargetEndMs * 3)
            {
                o.Active = false;
            }
        }

        // ---------------- the dash warning (Kind ProtoDashWarning; a SIMPLE WARNING BOX kept as an object because its angle follows a player) ----------------
        // Position = the origin (the boss's floor point at creation, fixed); OwnerId = the followed player; Hp = the angle (deg, positive = screen
        //  up; the box runs from the origin along it, direction forced right); MaxHp = the length (o:Dash_Distance); Variant = the width (100);
        //  Required = TIME (3000); State 0 the angle follows (elapsed <= 1500), 1 frozen. Gone after TIME + POST TIME (200).
        void ProtoDaWarning(PlayerState t, int D)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoDashWarning, Boss.Position, t.Id);
            o.MaxHp = D;
            o.Variant = 100;
            o.Required = ProtoDashRules.WarnTimeMs;
            o.State = 0;
            o.Direction = 1;
            o.StartHeight = 0;
            ProtoDaWarnAngle(o);
            Emit("ProtoDashWarning", o.Position, D, t.Id);
        }

        void ProtoDaWarnAngle(NabelObjective o)
        {
            var p = ProtoNsPlayerById(o.OwnerId);

            if (p == null || p.Hp <= 0)
            {
                return;
            }

            var w = EldirPx(o.Position);
            var q = EldirPx(p.Position);
            o.Hp = (float)(-Math.Atan2(q.y - w.y, q.x - w.x) * 57.29578);
        }

        void UpdateProtoDashWarning(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;

            if (o.State == 0)
            {
                if (life <= ProtoDashRules.WarnFollowMs * 3)
                {
                    ProtoDaWarnAngle(o);
                }
                else
                {
                    o.State = 1;
                }
            }

            if (life > (o.Required + ProtoDashRules.WarnPostMs) * 3)
            {
                o.Active = false;
            }
        }

        // ---------------- pulse_drone_manager (Kind ProtoDroneManager) ----------------
        // Counter = the next pattern cell (0..59); Progress = the pattern helper (0 not yet, 1 making cells, 2 done); DESTROY at [CHECK TIME] 3000
        void ProtoDaManager()
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoDroneManager, Boss.Position, -1);
            o.State = 0;
            o.Counter = 0;
            o.Progress = 0;
            o.Direction = ProtoNsFacing;
            o.StartHeight = 0;
            Emit("ProtoDroneManager", o.Position, o.Id, -1);
        }

        void UpdateProtoDroneManager(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;

            if (o.Progress == 0)
            {
                o.Progress = 1; // [LIMIT] 1: the pattern helper is made; its cells start on the next tick
            }
            else if (o.Progress == 1)
            {
                int i = o.Counter++;
                int c = i % ProtoDashRules.PatternCols, r = i / ProtoDashRules.PatternCols;
                float x = ProtoDashRules.PatternX + c * ProtoDashRules.GapX + r * ProtoDashRules.LineOffset,
                    y = ProtoDashRules.PatternY + r * ProtoDashRules.GapY;

                if (EldirSprayRules.Movable(x, y))
                {
                    ProtoDaDrone(x, y, o.Id); // [PATTERN] cell 0 = INDICES[0] = pulse_drone, [MOVABLE POS ONLY]
                }

                if (o.Counter >= ProtoDashRules.PatternCols * ProtoDashRules.PatternRows)
                {
                    o.Progress = 2;
                }
            }

            if (life > ProtoDashRules.ManagerLifeMs * 3)
            {
                o.Active = false; // the drones stay (re-parented to the boss)
            }
        }

        // ---------------- pulse_drone (Kind ProtoPulseDrone) ----------------
        // OwnerId = its manager; Direction (random at Start); StartHeight = z; the move record: Anchor = start, Destination = end, Hp = start z,
        //  MaxHp = end z (PARABOLA: the apex), Progress = start tick, Variant = length ms (0 = none); Counter = players hit by its beam;
        //  NextActionTick = the Shot chain done (0 / 1); State 0 Pulse_Drone_Start (480), 1 Loop (until the boss changes it), 2 Shot (judges 0-80,
        //  chain at 80, -> End at 845), 3 Destroy (DESTROY 1160), 4 End (DESTROY 570).
        void ProtoDaDrone(float x, float y, int manager)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoPulseDrone, EldirMap(x, y), manager);
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = 0;
            o.Direction = NextRandom() % 2u == 0 ? 1 : -1; // SET DIRECTION RANDOM
            o.StartHeight = ProtoNsRr(300, 400); // TELEPORT POS TARGET 0 TARGET 0 MAP rr(300,400)
            ProtoDroneMove(
                o,
                o.Position,
                ProtoDashRules.DroneZ,
                ProtoDashRules.DroneStartMs); // [OFFSET] 0 0 150 [USE ZPOS OFFSET] ACCEL f0-f4
            if (x <= ProtoDashRules.DroneLimitLeft || x >= ProtoDashRules.DroneLimitRight)
            {
                o.Active = false; // [LIMIT] 1 map-end check
            }
        }

        void ProtoDroneMove(NabelObjective o, Vector2 to, float toZ, int lenMs)
        {
            o.Anchor = o.Position;
            o.Destination = to;
            o.Hp = o.StartHeight;
            o.MaxHp = toZ;
            o.Progress = TickIndex;
            o.Variant = lenMs;
        }

        void ProtoDroneStep(NabelObjective o, int curve)
        { // 1 ACCEL, 3 REVERSE ACCEL, 2 PARABOLA (z = lerp(start, 0) + trunc(sin(pi u) apex))
            if (o.Variant <= 0)
            {
                return;
            }

            int t = (TickIndex - o.Progress) * 50, len = o.Variant * 3;
            double u = Math.Min(1.0, (double)t / len);
            var a = EldirPx(o.Anchor);
            var b = EldirPx(o.Destination);
            double c = ProtoSlashRules.Curve(curve == 2 ? 0 : curve, u);
            o.Position = t >= len
                ? o.Destination
                : EldirMap(a.x + (float)Math.Truncate((b.x - a.x) * c), a.y + (float)Math.Truncate((b.y - a.y) * c));
            o.StartHeight = curve == 2
                ? (t >= len ? 0 : (float)(o.Hp * (1 - u)) + (float)Math.Truncate(Math.Sin(Math.PI * u) * o.MaxHp))
                : o.Hp + (float)((o.MaxHp - o.Hp) * c);

            if (t >= len)
            {
                o.Variant = 0;
            }
        }

        void ProtoDroneShot(NabelObjective o)
        {
            EldirState(o, 2);
            o.Counter = 0;
            o.NextActionTick = 0;
            o.Variant = 0;
            Emit("ProtoDroneShot", o.Position, o.Id, -1);
        }

        void ProtoDroneDestroy(NabelObjective o)
        {
            EldirState(o, 3);
            var p = EldirPx(o.Position);
            int dx = ProtoNsRr(-180, 180);
            ProtoDroneMove(
                o,
                EldirMap(p.x + dx, p.y),
                o.StartHeight + 30,
                ProtoDashRules.DroneDestroyMoveMs); // [FRAME] 0 7 [OFFSET] rr(-180,180) 0 30 PARABOLA
            Emit("ProtoDroneDestroy", o.Position, o.Id, -1);
        }

        void UpdateProtoPulseDrone(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            switch (o.State)
            {
                case 0:
                    ProtoDroneStep(o, 1);
                    if (a >= ProtoDashRules.DroneStartMs * 3)
                    {
                        o.Variant = 0;
                        o.StartHeight = ProtoDashRules.DroneZ;
                        EldirState(o, 1);
                    }
                    return;
                case 1:
                    return; // Loop: waits for the boss (Shot / Destroy)
                case 2:
                    if (a < ProtoDashRules.DroneShotJudgeMs * 3)
                    {
                        ProtoObjShape(
                            o,
                            ProtoDashRules.DroneBeam,
                            ProtoDashRules.BeamBonus,
                            ProtoDaBeamHit); // DronS_Dron f0 ATTACK CIRCLE, PulseBeam.atk
                    }

                    if (o.NextActionTick == 0 && a >= ProtoDashRules.DroneChainMs * 3)
                    {
                        o.NextActionTick = 1; // T2 (f1): the 2 Loop drones closest to this one -> Shot
                        foreach (var d in ProtoDaNearest(NabelObjectiveKind.ProtoPulseDrone, 1, EldirPx(o.Position), 2))
                        {
                            ProtoDroneShot(d);
                        }
                    }
                    if (a >= ProtoDashRules.DroneShotEndMs * 3)
                    {
                        EldirState(o, 4);
                        ProtoDroneMove(o, o.Position, o.StartHeight + 300, ProtoDashRules.DroneEndMoveMs);
                    } // -> End: up 300 REVERSE ACCEL
                    return;
                case 3:
                    ProtoDroneStep(o, 2);
                    if (a >= ProtoDashRules.DroneDestroyMs * 3)
                    {
                        o.Active = false;
                    }

                    return;
                case 4:
                    ProtoDroneStep(o, 3);
                    if (a >= ProtoDashRules.DroneEndMs * 3)
                    {
                        o.Active = false;
                    }

                    return;
            }
        }
    }
}
