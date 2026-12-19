#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v201 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) Infinity_Slash group -- attack 23 (Inifinity_Slash_Pre) -> 24 (_0) -> 25 (_1)
    // -> 26 (_2) -> Attack_Off, parry branch attack 11 (Inifinity_Slash_Parry). Server simulation only. Source:
    // Research/prototype-ai-20261115/INFINITY-SLASH-SPEC.md (all numbers below are its tables; act dumps action/464653-464657, pobj/586309,
    // 592680 / 592681, 593314 / 593315 / 593325, 589206, objects/5282174), NORMAL-SLASH-SPEC.md ("NS") / SPINNING-SPEC.md ("SP") /
    // ENGINE-Q2-* / ENGINE-Q3-INTERP-ORDER-20261115.md. Normal difficulty ([CHECK RAID SYMBOL] 205 != 1).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 8 (ProtoIsGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, parry cooltime PROC 14-16 and Parrying_On / Off,
    // request-at-end-of-pass action changes (v197).
    // Actions (ProtoNsAction; clock SourceAction = 80 + action): 0 Attack_On (440), 1 Inifinity_Slash_0 (f4 820 -> _1), 2 _1 ([CHECK TIME] 5000
    //   passed -> _2: the first tick past 5000 ms = 5016.7), 3 _2 (f15 7280 -> Attack_Off), 4 Inifinity_Slash_Parry (f8 2100 -> Attack_Off),
    //   5 Attack_Off (980). Pre (23): Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 24, f5 SET ATTACK ACTION), else Infinity_Slash 1 = _0 at
    //   once. Without a parry: 440 + 820 + 5016.7 + 7280 + 980 = 14536.7 ms; with the parry at 5080: 440 + 820 + 5016.7 + 5080 + 2100 + 980.
    // _0 (spec 2): f1 (200) Init_InfSlash: o:InfSlash_Target_0 = rs(0,1,2,3), _1 / _2 / _3 = randomSelectExcept (a permutation of the seats 0..3,
    //   ProtoIsSeats); back 240 ACCEL [FRAME] 1 2 (200 -> 580) USE MY DIRECTION BASE USE ZPOS ZERO (no STOP MOVE UNABLE POS); f4 (820) -> _1.
    // _1 (spec 3): T0 [CHECK TIME EX] 420 [IMMEDIATE] (no REPEAT: unlimited) + [WHICH] [PLAYER] [GET TARGET RANDOM] 1 -> scrren_slash_thin
    //   (109129131) at MAP (rr(0, 1570), Map_End_D_Y + 20 = 500, 0), ARG 0 1 1000 t:getObjectID() (Target_ID mode, below); 0, 420, .., 4620 =
    //   12 lines (the 13th, 5040, is after the 5016.7 switch); no living player -> GET TARGET RANDOM false, no line. T1 [CHECK TIME] 5000 -> _2.
    //   The slash effects of f0 / f7 / f12 / f18 (15 times over the looping ANI, spec [미확인 7]) are presentation (client from the clock age).
    // _2 (spec 4): ON SET ACTION Parrying_On / Off (the checker CHECK FRAME 12 = 5080, OFFSET POS 0 0 60 when on). f0 (in trigger order):
    //   T0 / T1 / T2 three screen_slash_ex (109129122) -- seat o:InfSlash_Target_0 / _1 / _2: a player in that seat -> CK at him (POS 0 1 60,
    //   FOLLOWING TARGET 1 1 1, his direction), else ME at the map point (600, 200) / (1116, 246) / (485, 414) z 0 (the boss's direction, no
    //   follow); ARG Rotate rr(-20,20) / rr(110,150) / rr(260,300), Follow_Time 2500, Laser_Time 2000, Warning_Time 3500. T6 last_attack_warning
    //   (109129159) -- seat o:InfSlash_Target_3: a player -> CK at him (POS TARGET 0 TARGET 0 MAP 0, FOLLOWING TARGET 1 1 0), else ME at
    //   (785, 340, 0); ARG 4880 3380 Parrying_Attack. f9 (4580): the (last) last_attack_warning -> SET DIRECTION TO CHECKUP + INTERPOLATION MOVE
    //   TARGET [TIME] 300 OFFSET 0 0 0 ACCEL USE ZPOS ZERO (the mark is fixed since 3380). f10 (4880): normal_slash_ring_effecter (109130386) ARG
    //   200 900 500 2 at the boss (display only). [FRAME SET] 10 11 12 (4880 / 4980 / 5080): T12 ring A -- every enemy with 600/2 <= d <= 900/2 ->
    //   APPEND HIT Attack_Slash 90 (tag ProtoIsRingHit; GuardCue 2 while Parrying_Attack == 1); T13 disc B -- d <= 600/2 -> spinning_hit
    //   (109130385) on each found enemy -> spinning_hit.atk 70 (tag ProtoSpObjHit). f15 (7280) -> Attack_Off.
    // Inifinity_Slash_Parry (spec 6): f0 NEUTRALIZE SHIELD GAUGE CHANGE % -10 (= Boss.Stagger + 10, as NS), back 250 ACCEL [FRAME] 0 4 (0 -> 580)
    //   STOP MOVE UNABLE POS, no ZPOS ZERO; f8 (2100) -> Attack_Off. Lines / lasers / the mark / spinning_hits are not cleaned up.
    // Parry (user decision "existing guard / parry rules", as NS / v195-v199): only _2 is parry type. With Parrying_Attack == 1 the ring A hits
    //   are violet; one parried by the existing guard branch (RaidSimulation.cs DamagePlayer -> ProtoIsParried) -> Inifinity_Slash_Parry at once
    //   (SET GROUP ACTION Infinity_Slash 4). Engine (ENGINE-Q2-ACTION-HIT, partial): the checker judges locally for 1000 ms from its CHECK FRAME
    //   start -- the framework models the checker moment only in the QA forced parry ('23p': at CHECK FRAME 12 = 5080, after that tick's pass,
    //   i.e. after all three A / B frames; ProtoQaCheckerMs). Parry_Enable is spent at _2's start whether or not anyone parries.
    // Engine-confirmed and used here (answers given with the task, 2026-11-15):
    //   I1 [FRAME SET] = once per listed frame (ENGINE-Q2-ACTION-HIT 1) -> A and B are 3 judgements each per target; APPEND HIT keeps no
    //      already-hit record (EQ-M 2), spinning_hit is a new object every frame.
    //   I2 (partial, ENGINE-Q2-MOVE-GEOM 7) FOLLOWING TARGET keeps the creation offset per enabled axis: screen_slash_ex (1 1 1) x = player x + 0,
    //      y = player y + 1, z = player z + (60 - player z at creation); last_attack_warning (1 1 0) x / y = the player's, z stays 0. The
    //      receiving side's registration of the relative values is unread (doc 7 "미확인").
    //   I3 t:seatIndex() -- 사용자 결정 2026-11-15 "엔진 레이드 분기대로": seats 1 / 2 / 3 = 1P / 2P / 3P, seat 0 is never filled (its line / mark
    //      takes the data's empty-seat path), the 4th participant has no seat -- ProtoDashSeat (v195) is the one function.
    //   Also: ON SET ACTION before [FRAME] 0 (the mark's colour = this attack's Parrying_Attack); [CHECK TIME] (> N, base = the action's first
    //   pass), [CHECK TIME EX] (>= N, IMMEDIATE, no REPEAT = unlimited); [DISTANCE] metric trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)), height
    //   ignored, edges included; getAngle = atan2f x 57.2958f (ProtoDrilRules.GetAngle); a created object's direction = its CK target's
    //   (EQ-P 4); CHECK RECT INTERSECTION TO DAMAGEBOX rotates about the object, the POS OFFSET with it (EQ-M 3); INTERPOLATION end on an
    //   unmovable point = stays; a passive's parent = the boss (SET TOP PARENT): its objects outlive the actions, go with the boss / neutralize
    //   (neutralize.act's [IS INDEX] list holds 109129122 / 131 / 159, 109130385 / 386).
    // UNCONFIRMED (kept marked; nothing here is a chosen value):
    //   I4 the raid apply tick of an action request -- kept at the end of the same tick (framework convention); spec [미확인 4]: a delay > 23 ms
    //      past 5016.7 would make a 13th screen line.
    //   I5 checker result visibility at 5080 (spec [미확인 5]) / the 1000 ms window -- existing guard rules (user), QA forced parry at 5080.
    //   I6 [DAMAGE TYPE] missing on slash_start / slash_loop / slash_end (spec [미확인 6]): the engine default is unconfirmed; the framework does
    //      not model the boss's hit reaction in any group, so nothing is built for it.
    //      line runs from the object to (t x, t y - t z - 60) in the same space the rect is judged in).
    //   spec [미확인 9] drawing rotation of a left-facing object (presentation). NS[미확인 3] / [6] / [7] / [9] / [10] / [16] / [18] as in NS;
    //   SP[미확인 10] the laser's last judgement (21 at 60 Hz, as SP); getX / getY / getZ read as ints (as v200's getAngle callers).
    //   Reading: the framework applies the boss's running move before the frame pass (NS reading); ENGINE-Q3-INTERP-ORDER 3 puts the interpolation
    //   update after the pass -- at 4880 the dash (4583.3 + 300) ends on that very tick either way only in the framework order; the spec's own
    //   estimate (ACCEL remainder < 0.3 % of the distance) makes the judgement centre the mark in both orders. Not changed here (shared code).
    // Not built: hard difficulty (205 = 1: DELAY DO BEHAVIOR 3980 + CHECK FRAME 10); [CHARACTER PARRYING ADD COUNT] 1 (no player parry gauge);
    //   background_object (109130043) Attack_Loop / Attack_Crash; voices / sounds (the Pre's rs(2,3), the parry's rs(5,6)), SHAKING, FLASH
    //   SCREEN, casting / dash / boost / counter effects, SIMPLE WARNINGs (the client draws them from the state below); bleeding / push / lift.
    // Synced state for the client (zones + EldirObjects):
    //   * clock zone ProtoNsClock: SourceAction 80 + action, Facing, Offset = (boss z px, Parrying_Attack), TargetId -1, InnerRadius 0.
    //   * hit zones: ProtoNsScreenHit (scrren_slash_thin 108), ProtoSpLaserHit (screen_slash_ex laser 45), ProtoIsRingHit (Attack_Slash 90,
    //     GuardCue 2 when violet), ProtoSpObjHit (spinning_hit 70). Zone SourceAction = 80 + action while the group runs.
    //   * events: ProtoInfinitySlash (start, value 8), ProtoNsAction (80 + action), ProtoInfSeats (value = InfSlash_Target_n in bits 4n..4n+3),
    //     ProtoInfLine (at the line, value = its angle, target = the aimed player), ProtoNsParryable, ProtoInfLaser (value = Rotate, target =
    //     the followed player or -1), ProtoInfLaserStop (value = object id), ProtoInfMark (value = Parring_Object, target = the followed player
    //     or -1), ProtoInfMarkStop (value = object id), ProtoInfDash (at the mark, value = mark id), ProtoRingEffecter, ProtoSpinningHit (target =
    //     the player), ProtoInfParry, ProtoInfParryBranch, ProtoNormalSlashEnd (value 8). Every event target is -1 or a player slot.
    //   * objects: scrren_slash_thin = ProtoScreenSlash with Progress 1 (Target_ID mode, ArcHeight = the exact angle, Variant = its integer part
    //     for drawing), screen_slash_ex = ProtoScreenSlashEx with Progress = Follow_Time 2500, last_attack_warning = ProtoLastAttackWarning,
    //     normal_slash_ring_effecter = ProtoRingEffecter (TrackingOffset 200 / 900, Required 500, MaxHp 2), spinning_hit = ProtoSpinningHit.
    public static class ProtoInfinityRules
    {
        public const int Step0Ms = 820, Step1CheckMs = 5000, Step1Ms = 5017, Step2Ms = 7280, ParryMs = 2100; // Step1Ms: the [CHECK TIME] 5000 switch tick (5016.7 ms)
        public const int InitAtMs = 200, BackMs = 380;
        public const float Back = -240, ParryBack = -250;
        public const int ParryBackMs = 580;
        public const int LineEveryMs = 420, LineLoopMs = 1000, LineEndY = 20; // _1 T0, scrren_slash_thin Loop_Time, Map_End_D_Y + 20
        public const float LineAimZ = 60;
        // _2
        public const int LaserFollowMs = 2500, LaserTimeMs = 2000, LaserWarnMs = 3500, LaserEveryMs = 100, LaserEndMs = 1000;
        public const float LaserZ = 60, LaserOffY = 1;
        public static readonly int[] RotLo = { -20, 110, 260 }, RotHi = { 20, 150, 300 };
        public static readonly float[] LaserMapX = { 600, 1116, 485 }, LaserMapY = { 200, 246, 414 };
        public const int MarkWarnMs = 4880, MarkFollowMs = 3380;
        public const float MarkMapX = 785, MarkMapY = 340;
        public const int DashAtMs = 4580, DashMs = 300, EffecterAtMs = 4880;
        public static readonly int[] FrameSetMs = { 4880, 4980, 5080 }; // [FRAME SET] 10 11 12 starts
        public const float RingDiameter = 900, RingInner = 600, DiscDiameter = 600, RingBonus = 90;
        public const int CheckerMs = 5080; // _2 CHARACTER PARRYING CHECKER CHECK FRAME 12 start
        public const int EffInner = 200, EffOuter = 900, EffTimeMs = 500, EffNum = 2;
    }

    public partial class RaidSimulation
    {
        public const int ProtoIsGroup = 8, ProtoIs0 = 1, ProtoIs1 = 2, ProtoIs2 = 3;
        public const string ProtoIsRingHit = "ProtoIsRingHit";
        // state (checkpointed): o:InfSlash_Target_0..3 (seat n in bits 4n..4n+3; .mob create var 0 at start, kept across groups)
        public int ProtoIsSeats;

        void ResetProtoIs()
        {
            ProtoIsSeats = 0;
        }

        int ProtoIsSeat(int n) => (ProtoIsSeats >> (4 * n)) & 15;

        int ProtoIsLengthMs(int action) => action == ProtoIs0
            ? ProtoInfinityRules.Step0Ms
            : action == ProtoIs1
                ? ProtoInfinityRules.Step1Ms
                : action == ProtoIs2 ? ProtoInfinityRules.Step2Ms : ProtoInfinityRules.ParryMs;

        void ProtoIsBegin()
        {
            ProtoNsGroup = ProtoIsGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 인피니티 슬래시";
            Emit("ProtoInfinitySlash", Boss.Position, ProtoIsGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoIs0); // Pre T0: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 24), else Infinity_Slash 1 = _0
        }

        // the group's triggers between (from, now] (1/3 ms), in trigger order; action changes are requests applied after the pass (v197)
        bool ProtoIsEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now; // [FRAME] n: the first tick whose ANI time reaches the frame's start
            bool Past(int ms) => from <= ms * 3
                && ms * 3 < now; // [CHECK TIME] N with the base at the action's start: the first tick past N
            int a = ProtoNsAction;

            if (a == ProtoNsParry)
            {
                if (F(0))
                {
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f); // B2 [NEUTRALIZE SHIELD GAUGE CHANGE] % -10
                    }

                    Emit("ProtoInfParryBranch", Boss.Position, ProtoIsGroup, -1);
                    ProtoMoveSelf(
                        ProtoInfinityRules.ParryBack,
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        false,
                        0,
                        ProtoInfinityRules.ParryBackMs); // T0 [FRAME] 0 4 OFFSET -250 ACCEL STOP MOVE UNABLE POS
                }

                if (F(ProtoInfinityRules.ParryMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T1 f8 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                return false;
            }

            if (a == ProtoIs0)
            {
                if (F(ProtoInfinityRules.InitAtMs))
                {
                    // T0 f1 UPDATE VAR Init_InfSlash: Target_0 = rs(0,1,2,3), Target_1..3 = randomSelectExcept(the earlier ones) -- one draw over the remaining
                    //  seats each, the last one without a draw (as Init_Dash, DA)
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

                    ProtoIsSeats = seats;
                    Emit("ProtoInfSeats", Boss.Position, seats, -1);
                    ProtoMoveSelf(
                        ProtoInfinityRules.Back,
                        0,
                        1,
                        MvFrame,
                        true,
                        ProtoInfinityRules.InitAtMs,
                        ProtoInfinityRules.BackMs); // B0 [FRAME] 1 2 OFFSET -240 ACCEL ZPOS ZERO
                }

                if (F(ProtoInfinityRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoIs1); // T1 f4 SET GROUP ACTION Infinity_Slash 2
                }

                return false;
            }

            if (a == ProtoIs1)
            {
                for (int n = ProtoLsMultiples(from, now, ProtoInfinityRules.LineEveryMs, true); n > 0; n--)
                {
                    ProtoIsLine(); // T0 [CHECK TIME EX] 420 [IMMEDIATE]
                }

                if (Past(ProtoInfinityRules.Step1CheckMs))
                {
                    ProtoNsRequest(ProtoIs2); // T1 [CHECK TIME] 5000 -> SET GROUP ACTION Infinity_Slash 3
                }

                return false; // T2-T5: slash effects (presentation)
            }

            if (a == ProtoIs2)
            {
                if (F(0))
                {
                    ProtoNsParryDecision(); // T11 ON SET ACTION: Parrying_On (T9 / T10 + the checker) / Parrying_Off
                    for (int n = 0; n < 3; n++)
                    {
                        ProtoIsLaser(n); // T0 / T1 / T2
                    }

                    ProtoIsMark(); // T6
                }

                if (F(ProtoInfinityRules.DashAtMs))
                { // T7 f9: [WHICH PASSIVE] [IS INDEX] 109129159 -> CK B13 (the list's last element, EQ-T 6)
                    NabelObjective w = null;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoLastAttackWarning)
                        {
                            w = o;
                        }
                    }

                    if (w != null)
                    {
                        ProtoNsFace(w.Position);
                        ProtoMoveTo(EldirPx(w.Position), 0, 1, 0, TickIndex * 50, ProtoInfinityRules.DashMs * 3, -1);
                        Emit("ProtoInfDash", w.Position, w.Id, -1);
                    } // SET DIRECTION TO CHECKUP + [TIME] 300 ACCEL ZPOS ZERO
                }

                if (F(ProtoInfinityRules.EffecterAtMs))
                {
                    ProtoRingEffecter(
                        ProtoInfinityRules.EffInner,
                        ProtoInfinityRules.EffOuter,
                        ProtoInfinityRules.EffTimeMs,
                        ProtoInfinityRules.EffNum); // T4 f10 -> B7
                }

                if (F(ProtoInfinityRules.Step2Ms))
                {
                    ProtoNsRequest(ProtoNsOff); // T5 f15 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                foreach (int f in ProtoInfinityRules.FrameSetMs)
                {
                    if (F(f))
                    {
                        ProtoIsRingHits();
                        ProtoIsDiscHits();
                    } // T12 / T13 [FRAME SET] 10 11 12 (I1: once per listed frame)
                }

                return false; // T3 f5 -> CK B6: an empty behaviour; T8 / T14 / T15: sounds / effects
            }

            return false;
        }

        // T12: [WHICH] [ALL ENEMY] [IS IN SIMPLE WARNING CIRCLE AREA] POS PARENT 0 0 0 DIAMETER 900 INNER 600 [IS DAMAGE ENABLE] 3 -> APPEND HIT
        //  AT DAMAGER POS (Attack_Slash 90)
        void ProtoIsRingHits()
        {
            var b = EldirPx(Boss.Position);
            int cue = ProtoParrying == 1 ? 2 : 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, cue))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(
                    EldirSprayRules.Distance(b, EldirPx(p.Position)),
                    ProtoInfinityRules.RingDiameter,
                    ProtoInfinityRules.RingInner))
                {
                    ProtoNsHit(p, ProtoInfinityRules.RingBonus, ProtoIsRingHit, cue);
                }
            }
        }

        // T13: same area, DIAMETER 600 (no INNER) [IS DAMAGE ENABLE] 3 -> CK B22 spinning_hit on each found enemy (USE MY DIRECTION = the boss's)
        void ProtoIsDiscHits()
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(EldirSprayRules.Distance(b, EldirPx(p.Position)), ProtoInfinityRules.DiscDiameter, 0))
                {
                    ProtoSpinningHit(p);
                }
            }
        }

        // ON CHARACTER PARRYING SUCCESS with a perfect checker (called from DamagePlayer's parry branch): _2 -> Inifinity_Slash_Parry
        void ProtoIsParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoIsGroup || ProtoNsAction != ProtoIs2 || ProtoParrying != 1)
            {
                return;
            }

            ProtoNsParries++;
            Emit("ProtoInfParry", Boss.Position, ProtoIsGroup, -1);
            ProtoNsEnter(ProtoNsParry); // T9 -> B16 SET GROUP ACTION Infinity_Slash 4
        }

        // ---------------- scrren_slash_thin, Target_ID mode (Kind ProtoScreenSlash, Progress 1) ----------------
        // _1 T0: GET TARGET RANDOM 1 over the living players in the room (one draw, list order -- as the converter / v200), then the CK behaviour's
        //  POS rr. The object: direction = the aimed player's (no FIX DIRECTION / USE MY DIRECTION, EQ-P 4); its LIMIT 1 trigger (first pass, the
        //  creation tick) finds the player (FILTER VAR t:getObjectID() == o:Target_ID) and sets Rotate = getAngle(o x, o y, t x, t y - t z - 60,
        //  o:getDir()). Fields: ArcHeight = Rotate (deg, exact), Variant = its integer part (drawing only), OwnerId = Target_ID's player, Required =
        //  Loop_Time 1000, StartHeight 0, State 0 Start / 1 End (judges on entry, DESTROY at 80 -- NS).
        void ProtoIsLine()
        {
            var t = ProtoNsRandomPlayer();

            if (t == null)
            {
                return; // GET TARGET RANDOM false: the trigger fails
            }

            int x = ProtoNsRr((int)EldirRoomMinX, (int)EldirRoomMaxX);
            float y = EldirRoomMaxY + ProtoInfinityRules.LineEndY;
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlash, EldirMap(x, y), t.Id);
            o.Progress = 1;
            o.Required = ProtoInfinityRules.LineLoopMs;
            o.State = 0;
            o.StartHeight = 0;
            o.Direction = t.Facing < 0 ? -1 : 1;
            var q = EldirPx(t.Position);
            int tz = (int)(t.JumpHeight * ProtoSlashRules.HeightPx);
            double ang = ProtoDrilRules.GetAngle(
                x,
                (int)y,
                (int)q.x,
                (int)q.y - tz - (int)ProtoInfinityRules.LineAimZ,
                o.Direction); // Target_Angle_Init_Player
            o.ArcHeight = (float)ang;
            o.Variant = (int)ang;
            Emit("ProtoInfLine", o.Position, o.ArcHeight, t.Id);
        }

        void UpdateProtoIsScreenSlash(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a > o.Required * 3)
                {
                    EldirState(o, 1);
                    ProtoIsScreenJudge(o);
                }

                return;
            } // T1 [CHECK TIME] Loop_Time -> End (f0 judges)
            if (a >= ProtoSlashRules.ScreenEndMs * 3)
            {
                o.Active = false; // End f1 (80) DESTROY
            }
        }

        // End f0: [WHICH] [ALL ENEMY] [CHECK RECT INTERSECTION TO DAMAGEBOX] [RECT INFO] 1600 20 [ANGLE] o:Rotate [POS OFFSET] 0 0 [IS DAMAGE ENABLE] 1
        //  -> APPEND HIT slash.atk (108), once
        void ProtoIsScreenJudge(NabelObjective o)
        {
            var c = EldirPx(o.Position);
            float oy = c.y - o.StartHeight;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                var q = EldirPx(p.Position);
                float pz = p.JumpHeight * ProtoSlashRules.HeightPx;

                if (nsBoxes == null)
                {
                    nsBoxes = new RaidDamageBoxes.Box[8];
                }

                int n = PlayerDamageBoxes(p, nsBoxes);

                for (int k = 0; k < n; k++)
                {
                    var b = nsBoxes[k];

                    if (!ProtoSlashRules.ScreenRectHits(
                        c.x,
                        oy,
                        o.ArcHeight,
                        o.Direction,
                        ProtoSlashRules.ScreenLength,
                        ProtoSlashRules.ScreenWidth,
                        q.x + b.X + b.W * .5f,
                        q.y - pz - b.Z - b.H * .5f,
                        b.W * .5f,
                        b.H * .5f))
                    {
                        continue;
                    }

                    ProtoNsHit(p, ProtoSlashRules.ScreenBonus, ProtoNsScreenHit, 0);
                    break;
                }
            }
        }

        // ---------------- screen_slash_ex, Follow_Time mode (Kind ProtoScreenSlashEx, Progress = Follow_Time > 0) ----------------
        // Variant = Rotate (deg); Required = Laser_Time 2000; Hp = Warning_Time 3500; Progress = Follow_Time 2500; Direction (CK: the player's,
        //  ME: the boss's); OwnerId = the followed player (-1 = none / REMOVE MOVE PARENT); TrackingOffset = the kept x / y offset (0, +1); ArcHeight
        //  = the kept z offset (60 - his z at creation, I2); StartHeight = z; NextActionTick = Slash_Loop's [CHECK TIME EX] 100 base; Counter =
        //  judgements made; State 0 Slash_Warning, 1 Slash_Loop (judges), 2 Slash_End (DESTROY at 1000).
        void ProtoIsLaser(int n)
        {
            var p = ProtoDaSeatPlayer(ProtoIsSeat(n)); // [WHICH PLAYER] t:seatIndex() == o:InfSlash_Target_n (I3, ProtoDashSeat)
            int rot = ProtoNsRr(ProtoInfinityRules.RotLo[n], ProtoInfinityRules.RotHi[n]);
            NabelObjective o;

            if (p != null)
            { // CK B0 / B2 / B4: POS 0 1 60, FOLLOWING TARGET 1 1 1
                var q = EldirPx(p.Position);
                float pz = p.JumpHeight * ProtoSlashRules.HeightPx;
                o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlashEx, EldirMap(q.x, q.y + ProtoInfinityRules.LaserOffY), p.Id);
                o.Direction = p.Facing < 0 ? -1 : 1;
                o.StartHeight = ProtoInfinityRules.LaserZ;
                o.TrackingOffset = new Vector2(0, ProtoInfinityRules.LaserOffY);
                o.ArcHeight = ProtoInfinityRules.LaserZ - pz;
            }
            else
            { // ME B1 / B3 / B5: POS MAP x MAP y MAP 0, no follow
                o = EldirSpawn(
                    NabelObjectiveKind.ProtoScreenSlashEx,
                    EldirMap(ProtoInfinityRules.LaserMapX[n], ProtoInfinityRules.LaserMapY[n]),
                    -1);
                o.Direction = ProtoNsFacing;
                o.StartHeight = 0;
                o.TrackingOffset = Vector2.zero;
                o.ArcHeight = 0;
            }

            o.Variant = rot;
            o.Required = ProtoInfinityRules.LaserTimeMs;
            o.Hp = ProtoInfinityRules.LaserWarnMs;
            o.Progress = ProtoInfinityRules.LaserFollowMs;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = 0;
            Emit("ProtoInfLaser", o.Position, rot, p != null ? p.Id : -1);
        }

        void UpdateProtoIsSlashEx(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (o.OwnerId >= 0)
                {
                    var p = ProtoNsPlayerById(o.OwnerId);

                    if (p != null)
                    {
                        var q = EldirPx(p.Position);
                        o.Position = EldirMap(q.x + o.TrackingOffset.x, q.y + o.TrackingOffset.y);
                        o.StartHeight = p.JumpHeight * ProtoSlashRules.HeightPx + o.ArcHeight;
                    }
                }

                if (o.OwnerId >= 0 && ProtoCheckTime(a, o.Progress * 3))
                {
                    o.OwnerId = -1;
                    Emit("ProtoInfLaserStop", o.Position, o.Id, -1);
                } // T1 [CHECK TIME] Follow_Time -> REMOVE MOVE PARENT
                if (a > (int)o.Hp * 3)
                {
                    EldirState(o, 1);
                    o.OwnerId = -1;
                    o.NextActionTick = -ProtoInfinityRules.LaserEveryMs * 3;
                    a = 0;
                }
                else
                {
                    return; // [CHECK TIME] Warning_Time -> Slash_Loop (REMOVE MOVE PARENT)
                }
            }

            if (o.State == 1)
            {
                if (a - o.NextActionTick >= ProtoInfinityRules.LaserEveryMs * 3)
                {
                    o.NextActionTick += ProtoInfinityRules.LaserEveryMs * 3;
                    o.Counter++;
                    ProtoIsSlashExJudge(o);
                } // T2 [CHECK TIME EX] 100 [IMMEDIATE]
                if (a > o.Required * 3)
                {
                    EldirState(o, 2); // T3 [CHECK TIME] Laser_Time -> Slash_End
                }

                return;
            }

            if (a >= ProtoInfinityRules.LaserEndMs * 3)
            {
                o.Active = false; // Slash_End -> DESTROY
            }
        }

        // [CHECK RECT INTERSECTION TO DAMAGEBOX] [RECT INFO] 2000 60 [ANGLE] o:Rotate [POS OFFSET] -0.5 x 2000 0 [IS DAMAGE ENABLE] 3 -> APPEND HIT
        //  (laser.atk 45): a 2000 x 60 screen band centred on the object (EQ-M 3), axis (dir cos A, -sin A) -- right-facing slope A, left 180 - A
        void ProtoIsSlashExJudge(NabelObjective o)
        {
            var c = EldirPx(o.Position);
            double r = o.Variant * Math.PI / 180;
            float half = ProtoSpinRules.LaserLength * .5f;
            float ux = (float)(o.Direction * Math.Cos(r)), uy = (float)(-Math.Sin(r));
            float ox = c.x - ux * half, oy = c.y - o.StartHeight - uy * half;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                var q = EldirPx(p.Position);
                float pz = p.JumpHeight * ProtoSlashRules.HeightPx;

                if (nsBoxes == null)
                {
                    nsBoxes = new RaidDamageBoxes.Box[8];
                }

                int n = PlayerDamageBoxes(p, nsBoxes);

                for (int k = 0; k < n; k++)
                {
                    var bx = nsBoxes[k];

                    if (!ProtoSlashRules.ScreenRectHits(
                        ox,
                        oy,
                        o.Variant,
                        o.Direction,
                        ProtoSpinRules.LaserLength,
                        ProtoSpinRules.LaserWidth,
                        q.x + bx.X + bx.W * .5f,
                        q.y - pz - bx.Z - bx.H * .5f,
                        bx.W * .5f,
                        bx.H * .5f))
                    {
                        continue;
                    }

                    ProtoNsHit(p, ProtoSpinRules.LaserBonus, ProtoSpLaserHit, 0);
                    break;
                }
            }
        }

        // ---------------- last_attack_warning (Kind ProtoLastAttackWarning, 109129159; no attack info -- the dash target and its warnings) ----------------
        // OwnerId = the followed player (-1 = none / released); Required = Warning_Time 4880; Hp = Follow_Time 3380; Progress = Parring_Object
        //  (0 red: CIRCLE 900 gauge 4880 + POST 200, CIRCLE 630 no gauge BG ALPHA 0 3380; 1 violet: CIRCLE 600 gauge 3380 + POST 1700, RING 900 / 600
        //  VIOLET BG ALPHA 150 no gauge 4880 -- all following this object); StartHeight 0; State 0. T1 [CHECK TIME] Follow_Time -> REMOVE MOVE PARENT,
        //  T2 [CHECK TIME] Warning_Time -> DESTROY.
        void ProtoIsMark()
        {
            var p = ProtoDaSeatPlayer(ProtoIsSeat(3));
            NabelObjective o;

            if (p != null)
            {
                var q = EldirPx(p.Position);
                o = EldirSpawn(NabelObjectiveKind.ProtoLastAttackWarning, EldirMap(q.x, q.y), p.Id);
                o.Direction = p.Facing < 0 ? -1 : 1;
            } // CK B9 / B10: POS TARGET 0 TARGET 0 MAP 0, FOLLOWING TARGET 1 1 0
            else
            {
                o = EldirSpawn(
                    NabelObjectiveKind.ProtoLastAttackWarning,
                    EldirMap(ProtoInfinityRules.MarkMapX, ProtoInfinityRules.MarkMapY),
                    -1);
                o.Direction = ProtoNsFacing;
            } // ME B11 / B12: c:Map_Center_X / _Y
            o.StartHeight = 0;
            o.State = 0;
            o.Required = ProtoInfinityRules.MarkWarnMs;
            o.Hp = ProtoInfinityRules.MarkFollowMs;
            o.Progress = ProtoParrying;
            Emit("ProtoInfMark", o.Position, o.Progress, p != null ? p.Id : -1);
        }

        void UpdateProtoLastWarning(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.OwnerId >= 0)
            {
                var p = ProtoNsPlayerById(o.OwnerId);

                if (p != null)
                {
                    var q = EldirPx(p.Position);
                    o.Position = EldirMap(q.x, q.y);
                }
            } // x / y of the player, z stays
            if (o.OwnerId >= 0 && ProtoCheckTime(a, (int)o.Hp * 3))
            {
                o.OwnerId = -1;
                Emit("ProtoInfMarkStop", o.Position, o.Id, -1);
            } // T1
            if (ProtoCheckTime(a, o.Required * 3))
            {
                o.Active = false; // T2
            }
        }
    }
}
