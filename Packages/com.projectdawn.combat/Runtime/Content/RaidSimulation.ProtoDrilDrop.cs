#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v199 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) Dril_Drop group -- attack 6 (Dril_Drop_Pre) -> 7 (Dril_Drop_0) -> 8
    // (Dril_Drop_1, re-entered while Dril_Attack_Count <= Dril_Attack_Count_Max 2) -> 9 (Dril_Drop_2, Drill_Last, parry type) / 10
    // (Drill_Drop_Parry). Server simulation only. Source: Research/prototype-ai-20261115/DRIL-DROP-SPEC.md (all numbers below are its tables;
    // act dumps action/464613-464615, 464646, 464647, pobj/580428-580432, objects/5282037-5282039, 4925864, 4927380), NORMAL-SLASH-SPEC.md
    // Normal difficulty ([CHECK RAID SYMBOL] 205 != 1). dril_drop_3 / _4 / _5 / _6 are unreachable (spec 0-2) and NOT built.
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 6 (ProtoDdGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, request-at-end-of-pass action changes (v197).
    // Actions (ProtoNsAction; clock SourceAction = 60 + action): 0 Attack_On (440), 1 Dril_Drop_0 (f34 3890 -> _1), 2 Dril_Drop_1 (f30 2300 ->
    //   _1 again / _2), 3 Dril_Drop_2 (f37 5260 -> Attack_Off), 4 Drill_Drop_Parry (f9 2300 -> Attack_Off), 5 Attack_Off (980).
    //   Pre: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 7, f5 SET ATTACK ACTION), else Dril_Drop 1 = _0 at once.
    //   Without a parry: 440 + 3890 + 3 x 2300 + 5260 + 980 = 17470 ms (spec 1).
    // _0 (spec 2): f0 GET TARGET 1 DISTANCE Y LOW -> drill_line (ARG 2000 1500) at the boss, faces the player; Init_Dril (Count 0, Dash_Distance
    //   1500); f3 (1700) back 60 / up 100 ACCEL [FRAME] 3 5; f6 (2000) back 40 / up 50 (own z + 50) ACCEL [FRAME] 6 9; f11 (2470) Update_Line from
    //   the drill_line (Dash_Angle = Line_Angle, X = 1500 cos A, Y = -1500 sin A, Drill_Term = clamp(70 X / Y, 40, 100)), SET DIRECTION RIGHT
    //   (|A| < 90) / LEFT (|A| > 90), then SET DIRECTION TO CHECKUP (the line) and descent to the line UNIFORM [FRAME] 11 14 z 0; f15 (2690)
    //   drill_crack + T5 on + dash (X, Y) map-absolute UNIFORM [FRAME] 15 31 z 0 STOP WHEN ACTION CHANGE; T5 [CHECK TIME] Drill_Term -> drill_crack;
    //   f31 (3650) T5 off + drill_crack; f34 (3890) -> _1. ANI f12-f34 ATTACK CIRCLE -75 -20 0 150 40 150 (Drill_Loop 65), once per target.
    // _1 (spec 3): f1 (100) GET TARGET 1 DISTANCE Y LOW -> faces him; up 120 in place ACCEL [FRAME] 1 6 STOP MOVE UNABLE POS; drill_line (ARG 1020 0);
    //   [FRAME SET] 1..6 two pulse_bullets each (POS 0 0 60, ARG rr(-80,80) rr(-30,30) rr(-80,80) 2000); f7 (820) Update_Line + RIGHT / LEFT,
    //   descent to the line UNIFORM [FRAME] 7 10 z 0; f11 (1100) Update_Count (+1), T3 on, drill_crack, dash [FRAME] 11 27; T3 [CHECK TIME]
    //   Drill_Term -> drill_crack; f27 (2060) T3 off + drill_crack; f30 (2300) Count > 2 -> _2, else _1 again. ANI f8-f30 the same circle (65).
    // _2 (spec 4): ON SET ACTION parry decision (Parry_Enable 1 -> Parrying_Attack 1, checker CHECK FRAME 19); f0 drill_circle on the CLOSEST
    //   player (ARG 2700 1720, violet when Parrying_Attack != 0); f1 (1000) faces the circle and traces it to z 350 ACCEL [FRAME] 1 9 TRACE MOVING
    //   TARGET; f10 (1720) own z + 10 ACCEL [FRAME] 10 11; f12 (2580) z 0 UNIFORM [FRAME] 12 14; f15 (2700) T10 on, the 3 drill_cracks closest
    //   to the boss -> Crack_Boom (chain); ANI f15-f23 (2700-3120) ATTACK CIRCLE -395 -112 0 790 225 300 (Drill_Last 108, violet while
    //   Parrying_Attack == 1); T10 [CHECK TIME EX] 100 [REPEAT] 2 -> [ATTACKRECT] RESET (up to 3 hits a target); f31 (3780) T10 off; f37 (5260)
    //   -> Attack_Off. A perfect parry of a violet hit -> Drill_Drop_Parry.
    // Parry (spec 5): f0 back 150 PARABOLA (apex own z + 80) [FRAME] 0 3 STOP MOVE UNABLE POS, [NEUTRALIZE SHIELD GAUGE CHANGE] % -10 (Boss.Stagger
    //   + 10, NS reading); f4 (480) back 100 UNIFORM [FRAME] 4 5; f6 (1080) back 40 ACCEL z 0 [FRAME] 6 7; f9 (2300) -> Attack_Off.
    // Engine-confirmed and used here -- these settle spec [미확인 1, 2, 3, 4, 5, 7, 10, 12] and part of 8:
    //   [1] `[DO BEHAVIOR] ME n` -> INTERPOLATION MOVE TARGET: the target is the boss itself (ENGINE-Q-TRIGGER 6, PASSIVE-TARGET 7-7) -> _0 f6
    //       arrives at own z + 50 (150), _2 f10 at own z + 10 (360), _2 f12 / Parry relative to the boss.
    //   [2] ops of one trigger run in order (ENGINE-Q-TRIGGER 1): _0 f11 RIGHT / LEFT first, then CK B4's SET DIRECTION TO CHECKUP (towards the
    //       drill_line) -> the final facing is towards the line. When neither |A| < 90 nor |A| > 90 holds, [END IF] returns false and the trigger
    //       stops (no descent, no ME 5; no one-shot flag, so it is tried again every tick of that frame) -- built (ProtoDdUpdateLine). With
    //   [3] CHANGE FLOATING HEIGHT v = target height px (1 = 1 px), ballistic -/+1000 px/s^2 then hovering with no gravity; 0 = vz 0 + default
    //       gravity (ENGINE-Q2-MOVE-GEOM 2). In this group every height is set by the INTERPOLATION records (which place z every tick), and the
    //       hover keeps z between _0's f9 end (2390) and f11 (2470) -- the framework already keeps z where the last move left it. Not modelled
    //       separately; the gravity value after `0` and its interplay with the f11-f14 USE ZPOS ZERO record (both act on z in 2470-2690; the
    //       per-tick order of the move component vs the interpolation update is unread) stay unconfirmed -- z follows the record here.
    //   [4] drill_line's warning (ENGINE-Q-MOVE-HIT 1): origin = the drill_line's position (= the boss's floor point at creation, fixed),
    //       direction forced right, angle = -atan2f(target - origin) x 57.29578 (positive up, no depth correction) every update while its age <=
    //       Follow_Time, then frozen. Display only (ArcHeight below); the boss reads Line_Angle (Hp) set by Update_Angle at T0 and at T1.
    //   [5] GET TARGET n DISTANCE Y LOW = |y - y_owner| ascending (map px, no 0.29), owner = the trigger's object (the boss / the drill_line),
    //       stable, WHICH PLAYER in slot order (ENGINE-Q-PASSIVE-TARGET 2, Q2-TARGET-SCRIPT 1). UPDATE VAR t: = the first of the list.
    //   [7] re-entering _1 by SET GROUP ACTION Dril_Drop 2: dril_drop_1.act has no [FORCE PLAY] -> a restart request; the restart resets the
    //       [FRAME] one-shot flags, the [CHECK TIME] bases and the ANI (ENGINE-Q-TRIGGER 2-2) -- the framework's ProtoNsEnter (the same action
    //       again) does exactly that. Trigger enable states and LIMIT counters are not reset: _1's only ENABLE OFF trigger (T3) is switched off by
    //       its own f27, and _1 has no LIMIT -- no effect. Drill_Term is evaluated once, when T3/T5's base is taken (truncated toward 0, max 1).
    //   [10] CREATE PASSIVEOBJECT [POS] z without an axis word and without USE OBJECT ZPOS = MAP (ENGINE-Q-PASSIVE-TARGET 3) -> _1's pulse_bullets
    //       start at z 60 absolute, whatever the boss's height (ProtoDdBullet; the older groups' ProtoNsSpawn adds the boss z -- not changed).
    //   [12] an INTERPOLATION end on an unmovable point keeps x / y where the mover is (ENGINE-Q-MOVE-HIT 6) -- the framework's ProtoNsMoveEnd.
    //   Also: ON SET ACTION before [FRAME] 0 (NS[1]); [CHECK TIME] (> N, base = first evaluation, reset by SET TRIGGER ENABLE OFF / action start);
    //   [CHECK TIME EX] (>= N, [REPEAT]); a trigger switched on by an earlier-numbered one is evaluated in the same pass; [FRAME SET] once per
    //   listed frame; [IS ETC ACTION] 0 = only cracks in Crack_Loop (ENGINE-Q-TRIGGER 7); expressions are doubles, '/' has no zero check
    //   (ENGINE-Q-TRIGGER 8); SET GROUP ACTION applies after the pass (framework v197); `[parent dead]` / DESTROY WHEN PARENT DIE = with the boss.
    // Unconfirmed, kept as marked:
    //   [6] `[WHICH] [SUMMON OBJECT]` set (ENGINE-Q-PASSIVE-TARGET 6: not found). Reading: the boss's live drill_lines; t: = the first one in the
    //       object list. In this flow only one exists at a time (_0's line dies at 3000 < 3890, each _1 line at 100 + 2020 < 2300).
    //   [8] Drill_Term when Dash_Distance_Y is 0: A = 0 gives Y = -1500 x 0 = -0.0 (if UPDATE VAR keeps the sign -- unconfirmed) and X / Y = -inf;
    //       clamp's treatment of +-inf is unconfirmed (its implementation was not identified). Built: IEEE doubles (ProtoDdUpdateLine) and the
    //       ordinary clamp max(40, min(100, v)) -> -inf gives 40, +inf 100 -- MARKED, not engine-read. The script functions cos / sin /
    //       degreeToRadian were not identified either: Math.Cos / Math.Sin of A x pi / 180 are used (A = 180.00002 then gives a tiny non-zero Y and
    //       a finite huge ratio). If the clamp let inf through, cvttsd2si would make the interval 0x80000000 -> max(1, .) = 1 ms (not built).
    //   [9] two Crack_Boom chains picking the same Loop crack on one tick: the objects are processed one after another here, so a crack already
    //       switched to Crack_Boom is no longer a Crack_Loop candidate for a later chain (reading); the boss's f15 detonation (no IS ETC ACTION
    //       filter) restarts Crack_Boom on whatever crack it picks (reading).
    //   [11] [COUNTER DAMAGE] 1 (ANI tag 3000, effect unread), [UNINTERRUPTIBLE] (state flag 22; which neutralize request kind it drops is
    //       unconfirmed, ENGINE-Q2-ACTION-HIT 5-2) and [IGNORE HIT STUN] (unread): not modelled; a neutralize cuts the group as in every group.
    //       action entry (NS reading "the attack record belongs to the action") -> each _1 round can hit a target once (spec 10's reading).
    //   The getX / getY of the angle and DISTANCE Y inputs are taken as integer px (truncated, as the framework's [DISTANCE]); whether the dash
    //       OFFSET expressions are stored as integers is unread (float offsets used). Dash_Distance_X / _Y / Drill_Term are boss variables that
    //       Dash_Attack / SwordDance / Tower_Attack also write in the source; those built groups do not keep them, so this group keeps its own copy
    //       (.mob initial 0 / 0 / 60) -- it only matters when no drill_line is found at f11 / f7 (no living player).
    //   NS[1] ON SET ACTION / f0 order (settled, engine), NS[6] (.mob attack info -> boss ANI hit: Drill_Loop 65 / Drill_Last 108 used), NS[7]
    //   (parry window / perfect = the project's guard rules, user decision), NS[9] getCurrentActionIndex (Att_SaveAction 7), NS[10] Attack_Off end,
    //   NS[22] same-tick boss vs passive order (the framework: boss pass, then the objects), NS[24] background Attack_Loop / Attack_Crash not built.
    // Not built: dril_drop_3..6 (unreachable); background_object (109130043); bleeding / light / push / lift and the [down] / [damage] reactions
    //   as statuses (the framework carries the damage bonus per hit tag, as NS); [CHARACTER PARRYING ADD COUNT] 1 (no player parry gauge, NS);
    //   sounds, SHAKING, flashes, animation objects (BoostUp / Drop / Drill / Dust / LastHit / Counter effects) and the SIMPLE WARNINGs (the
    //   client draws them from the state below); Crack_Loop's LIMIT 1 [DISTANCE] <= 80 trigger (an empty behaviour).
    // Synced state for the client (zones + EldirObjects):
    //   * the clock zone ProtoNsClock: SourceAction 60 + action, Facing, Offset = (boss z px, Parrying_Attack), TargetId = the action's player,
    //     InnerRadius = Dril_Attack_Count (0 in _0, 1 / 2 / 3 from each _1's f11). A _1 restart makes a new clock zone (and a ProtoNsAction event).
    //   * hit zones: ProtoDdLoopHit (Drill_Loop 65, boss circle in _0 / _1), ProtoDdLastHit (Drill_Last 108, _2; GuardCue 2 when violet),
    //     ProtoDdCrackHit (crack_boom.atk 70), ProtoNsBulletHit (pulse_bullet 80, NS). Zone SourceAction = 60 + action as every group.
    //   * events: ProtoDrilDrop (start, value 6), ProtoNsAction (60 + action), ProtoDrillLine (value Warning_Time), ProtoDrillLineWarn (value
    //     Line_Angle, target = the player), ProtoDrillAngle (value Dash_Angle at Update_Line), ProtoDrillDash (value Dash_Angle; dash start),
    //     ProtoDrillCircle (value Violet_On, target = the player), ProtoDrillDetonate (value = cracks set off at _2 f15), ProtoNsParryable,
    //     ProtoDrillParry, ProtoDrillParryBranch, ProtoNormalSlashEnd (value 6).
    //   * objects: ProtoDrillLine / ProtoDrillCircle / ProtoDrillCrack (fields at each spawn function), pulse_bullet = ProtoPulseBullet (NS).
    public static class ProtoDrilRules
    {
        public const int Step0Ms = 3890, Step1Ms = 2300, Step2Ms = 5260, ParryMs = 2300;
        public static readonly float[] Body = { -75, -20, 0, 150, 40, 150 },
            Last =
        {
            -395,
            -112,
            0,
            790,
            225,
            300
        },
            CrackBoom = { -90, -25, 0, 180, 50, 180 };
        public const float LoopBonus = 65, LastBonus = 108, CrackBonus = 70;
        public const double DashDistance = 1500; // Init_Dril o:Dash_Distance
        public const int CountMax = 2; // .mob o:Dril_Attack_Count_Max
        public const double InitX = 0, InitY = 0, InitTerm = 60; // .mob create var o:Dash_Distance_X / _Y / o:Drill_Term
                                                                 // drill_line ARGs (Warning_Time, Follow_Time), Line_Distance, POST
        public const int Line0WarnMs = 2000, Line0FollowMs = 1500, Line1WarnMs = 1020, Line1FollowMs = 0, LinePostMs = 1000;
        public const float LineLength = 1500, LineWidth = 100;
        // drill_circle ARG 2700 1720 (800), POST 1000
        public const int CircleWarnMs = 2700, CircleFollowMs = 1720, CirclePostMs = 1000;
        public const float CircleDistance = 800;
        // drill_crack: Crack_Start f2 780, Loop_Time 20000, Crack_Boom judge f0 (0-60), chain f1 60, DESTROY f4 480; Crack_Start dedupe [DISTANCE] <= 20
        public const int CrackLoopAtMs = 780,
            CrackLoopTimeMs = 20000,
            CrackJudgeMs = 60,
            CrackChainMs = 60,
            CrackEndMs = 480,
            CrackDedupe = 20,
            CrackDetonate = 3;
        public const int CheckerMs = 2860; // _2 CHARACTER PARRYING CHECKER CHECK FRAME 19 start
                                           // _1 [FRAME SET] 1 2 3 4 5 6 starts
        public static readonly int[] BulletFrameMs = { 100, 220, 340, 460, 580, 700 };

        public static double GetAngle(int x1, int y1, int x2, int y2, int k)
        {
            float y = (float)(double)(y1 - y2), x = (float)(double)(x2 - x1) * (float)k;
            float r = (float)Math.Atan2(y, x);
            float d = r * 57.2958f;
            return (double)d;
        }

        public static int Trunc(double v) => double.IsNaN(v) || v >= 2147483648.0 || v <= -2147483649.0
            ? int.MinValue
            : (int)Math.Truncate(v);

        // [미확인 8] the ordinary clamp (+-inf -> the bounds); clamp's inf handling in the engine is unconfirmed
        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }

    public partial class RaidSimulation
    {
        public const int ProtoDdGroup = 6, ProtoDd0 = 1, ProtoDd1 = 2, ProtoDd2 = 3;
        public const string ProtoDdLoopHit = "ProtoDdLoopHit", ProtoDdLastHit = "ProtoDdLastHit", ProtoDdCrackHit = "ProtoDdCrackHit";
        // state (checkpointed): o:Dril_Attack_Count; the one-shot flag of _1's f7 trigger (bit 0) / _0's f11 trigger (bit 1) while it can retry;
        //  the running [CHECK TIME] interval (ms) of T5 (_0) / T3 (_1), taken when its base is taken; o:Dash_Angle; o:Dash_Distance_X / _Y /
        //  o:Drill_Term as double bits (the codec has no double). T5 / T3 / T10 on = ProtoNsRepOn, base = ProtoNsBase, ProtoNsCount = -1 before the
        //  base is taken, then T10's repeats (all reset at every action start by ProtoNsEnter).
        public int ProtoDdCount, ProtoDdOnce, ProtoDdInterval;
        public float ProtoDdAngle;
        public long ProtoDdX = BitConverter.DoubleToInt64Bits(ProtoDrilRules.InitX),
            ProtoDdY = BitConverter.DoubleToInt64Bits(ProtoDrilRules.InitY),
            ProtoDdTerm = BitConverter.DoubleToInt64Bits(ProtoDrilRules.InitTerm);

        void ResetProtoDd()
        {
            ProtoDdCount = ProtoDdOnce = ProtoDdInterval = 0;
            ProtoDdAngle = 0;
            ProtoDdX = BitConverter.DoubleToInt64Bits(ProtoDrilRules.InitX);
            ProtoDdY = BitConverter.DoubleToInt64Bits(ProtoDrilRules.InitY);
            ProtoDdTerm = BitConverter.DoubleToInt64Bits(ProtoDrilRules.InitTerm);
        }

        int ProtoDdLengthMs(int action) => action == ProtoDd0
            ? ProtoDrilRules.Step0Ms
            : action == ProtoDd1 ? ProtoDrilRules.Step1Ms : action == ProtoDd2 ? ProtoDrilRules.Step2Ms : ProtoDrilRules.ParryMs;
        public double ProtoDdDashX => BitConverter.Int64BitsToDouble(ProtoDdX);
        public double ProtoDdDashY => BitConverter.Int64BitsToDouble(ProtoDdY);
        public double ProtoDdDrillTerm => BitConverter.Int64BitsToDouble(ProtoDdTerm);

        void ProtoDdBegin()
        {
            ProtoNsGroup = ProtoDdGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 드릴 드롭";
            Emit("ProtoDrilDrop", Boss.Position, ProtoDdGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoDd0); // Pre T0: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 7), else Dril_Drop 1 = _0
        }

        // the group's triggers between (from, now] (1/3 ms), in trigger order; action changes are requests applied after the pass (v197)
        bool ProtoDdEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            bool InFrame(int s, int e) => F(s)
                || now >= s * 3 && now < e * 3; // a [FRAME] n trigger without its one-shot flag: every pass while frame n is current
            int a = ProtoNsAction;

            if (a == ProtoNsParry)
            {
                if (F(0))
                {
                    ProtoMoveSelf(-150, 80, 2, MvStopUnable | MvFrame, false, 0, 480); // T0 -> B0 [FRAME] 0 3 PARABOLA
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f); // T3 -> B3 [NEUTRALIZE SHIELD GAUGE CHANGE] % -10 (NS reading)
                    }

                    Emit("ProtoDrillParryBranch", Boss.Position, ProtoDdGroup, -1); // + T7 voice, T8 background Attack_Crash (not built)
                }

                if (F(480))
                {
                    ProtoMoveSelf(
                        -100,
                        0,
                        0,
                        MvStopUnable | MvFrame,
                        false,
                        480,
                        600); // T1 -> B1 (T4 BoostEndSmoke on: effect) [FRAME] 4 5 UNIFORM
                }

                if (F(ProtoDrilRules.ParryMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T2 f9 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                if (F(1080))
                {
                    ProtoMoveSelf(-40, 0, 1, MvStopUnable | MvFrame, true, 1080, 220); // T5 -> B5 [FRAME] 6 7 ACCEL USE ZPOS ZERO
                }

                return false;
            }

            if (a == ProtoDd0)
            {
                if (F(0))
                {
                    ProtoDdOnce = 0;
                    var t = ProtoDdPickY(EldirPx(Boss.Position)); // T0: WHICH PLAYER + GET TARGET 1 DISTANCE Y LOW
                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoDdLine(ProtoDrilRules.Line0WarnMs, ProtoDrilRules.Line0FollowMs);
                        ProtoNsFace(t.Position);
                    } // ME B0 drill_line, CK B1
                }

                if (F(1700))
                {
                    ProtoMoveSelf(
                        -60,
                        100,
                        1,
                        MvFrame,
                        false,
                        1700,
                        300); // T1 -> B2: CHANGE FLOATING HEIGHT 1 (see [3]) + [FRAME] 3 5 ACCEL
                }

                if (F(2000))
                {
                    ProtoMoveSelf(-40, 50, 1, MvFrame, false, 2000, 390); // T2 -> B3 [FRAME] 6 9 ACCEL (own z + 50)
                }

                if (InFrame(2470, 2510) && (ProtoDdOnce & 2) == 0 && ProtoDdUpdateLine(true))
                {
                    ProtoDdOnce |= 2; // T3 f11
                }

                if (F(2690))
                {
                    ProtoNsRepOn = 1;
                    ProtoNsCount = -1;
                    ProtoDdCrack();
                    ProtoDdDash(2690);
                } // T4 -> B6: T5 on, drill_crack, dash [FRAME] 15 31
                if (ProtoNsRepOn == 1)
                {
                    ProtoDdCrackTimer(now); // T5 [CHECK TIME] o:Drill_Term
                }

                if (F(3650))
                {
                    ProtoNsRepOn = 0;
                    ProtoDdCrack();
                } // T6 f31 -> B8: T5 off, drill_crack
                if (F(ProtoDrilRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoDd1); // T7 f34 SET GROUP ACTION Dril_Drop 2
                }

                if (F(0))
                {
                    ProtoDdCount = 0; // T8 f0 Init_Dril (Dash_Distance = 1500: ProtoDrilRules.DashDistance)
                }

                return false;
            }

            if (a == ProtoDd1)
            {
                if (F(0))
                {
                    ProtoDdOnce = 0;
                }

                if (F(100))
                {
                    var t = ProtoDdPickY(EldirPx(Boss.Position)); // T0 f1: WHICH PLAYER + GET TARGET 1 DISTANCE Y LOW
                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoNsFace(t.Position); // CK B1 SET DIRECTION TO CHECKUP
                        ProtoMoveSelf(0, 120, 1, MvStopUnable | MvFrame, false, 100, 720); // ME B0 [FRAME] 1 6 OFFSET 0 0 120 ACCEL
                        ProtoDdLine(ProtoDrilRules.Line1WarnMs, ProtoDrilRules.Line1FollowMs);
                    }
                } // + drill_line ARG 1020 0
                if (InFrame(820, 920) && (ProtoDdOnce & 1) == 0 && ProtoDdUpdateLine(false))
                {
                    ProtoDdOnce |= 1; // T1 f7
                }

                if (F(1100))
                {
                    ProtoDdCount++;
                    ProtoNsRepOn = 1;
                    ProtoNsCount = -1;
                    ProtoDdCrack();
                    ProtoDdDash(1100);
                } // T2 f11: Update_Count -> B3 (T3 on, crack, dash)
                if (ProtoNsRepOn == 1)
                {
                    ProtoDdCrackTimer(now); // T3 [CHECK TIME] o:Drill_Term
                }

                if (F(2060))
                {
                    ProtoNsRepOn = 0;
                    ProtoDdCrack();
                } // T4 f27 -> B5
                if (F(ProtoDrilRules.Step1Ms))
                {
                    ProtoNsRequest(ProtoDdCount > ProtoDrilRules.CountMax ? ProtoDd2 : ProtoDd1); // T5 f30: B6 Dril_Drop 3 / B7 Dril_Drop 2
                }

                for (int k = 0; k < ProtoDrilRules.BulletFrameMs.Length; k++)
                {
                    if (F(ProtoDrilRules.BulletFrameMs[k]))
                    {
                        ProtoDdBullet();
                        ProtoDdBullet();
                    } // T6 [FRAME SET] 1..6 -> B8
                }

                return false;
            }

            if (a == ProtoDd2)
            {
                if (F(0))
                {
                    ProtoNsParryDecision(); // T13 ON SET ACTION (runs before the frame-0 trigger, engine): Parrying_On + checker CHECK FRAME 19 / Parrying_Off
                    var t = ProtoNsPick(false); // T0: WHICH PLAYER, CHECKED NO > 0, GET TARGET 1 DISTANCE LOW
                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoDdCircle(t, ProtoParrying != 0 ? 1 : 0);
                    } // CK B0 (red) / B1 (violet); both T10 off (already off)
                }

                if (F(1000))
                {
                    var c = ProtoDdFirst(NabelObjectiveKind.ProtoDrillCircle); // T1: WHICH PASSIVE IS INDEX 109129138 -> CK B2 (+ ME B12 sound)
                    if (c != null)
                    {
                        ProtoNsFace(c.Position);
                        ProtoMoveTo(EldirPx(c.Position), c.StartHeight + 350, 1, MvFrame, ProtoNsTick * 50 + 1000 * 3, 720 * 3, c.Id);
                    }
                } // [FRAME] 1 9 ACCEL TRACE
                if (F(1720))
                {
                    ProtoMoveSelf(0, 10, 1, MvFrame, false, 1720, 860); // T2 -> B3 [FRAME] 10 11 own z + 10
                }

                if (F(2580))
                {
                    ProtoMoveSelf(0, 0, 0, MvFrame, true, 2580, 120); // T3 -> B4 [FRAME] 12 14 UNIFORM USE ZPOS ZERO
                }

                if (F(2700))
                {
                    ProtoNsRepOn = 1;
                    ProtoNsCount = -1;
                } // T4 -> B5: T10 on (+ effects)
                if (F(ProtoDrilRules.Step2Ms))
                {
                    ProtoNsRequest(ProtoNsOff); // T5 f37 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                if (F(2700))
                {
                    ProtoDdDetonate(); // T6 f15: 3 closest drill_cracks -> SET CUSTOM ACTION 1
                }

                if (F(3780))
                {
                    ProtoNsRepOn = 0; // T9 f31 -> B10: T10 off
                }

                if (ProtoNsRepOn == 1)
                { // T10 [CHECK TIME EX] 100 [REPEAT] 2 -> B11 [ATTACKRECT] RESET
                    if (ProtoNsCount < 0)
                    {
                        ProtoNsCount = 0;
                        ProtoNsBase = now;
                    }
                    else if (ProtoNsCount < 2 && now - ProtoNsBase >= 300)
                    {
                        ProtoNsBase += 300;
                        ProtoNsCount++;
                        ProtoNsHits = 0;
                    }
                }

                return false; // T11 perfect parry -> ProtoDdParried; T12 ADD COUNT (not built)
            }

            return false;
        }

        // [CHECK TIME] o:Drill_Term (T5 / T3): base and interval at the first evaluation after SET TRIGGER ENABLE ON, then > interval
        void ProtoDdCrackTimer(int now)
        {
            if (ProtoNsCount < 0)
            {
                ProtoNsCount = 0;
                ProtoNsBase = now;
                ProtoDdInterval = Math.Max(1, ProtoDrilRules.Trunc(ProtoDdDrillTerm));
                return;
            }

            if (now - ProtoNsBase > ProtoDdInterval * 3)
            {
                ProtoNsBase += ProtoDdInterval * 3;
                ProtoDdCrack();
            } // -> B7 / B4: DriilMoveDust (effect) + drill_crack
        }

        // Update_Line (+ the IF of _0 f11 / _1 f7); false when the trigger stops before any DO BEHAVIOR (no line, or |A| == 90 -> END IF false)
        bool ProtoDdUpdateLine(bool first)
        {
            var line = ProtoDdFirst(NabelObjectiveKind.ProtoDrillLine); // [WHICH] [SUMMON OBJECT] + IS INDEX 109129136, CHECKED NO > 0 ([미확인 6] reading)
            if (line == null)
            {
                return false;
            }

            double A = line.Hp; // o:Dash_Angle = t:Line_Angle
            double rad = A * Math.PI / 180; // degreeToRadian ([미확인 8]: script function not identified)
            double X = ProtoDrilRules.DashDistance * Math.Cos(rad), Y = ProtoDrilRules.DashDistance * -1 * Math.Sin(rad);
            double term = ProtoDrilRules.Clamp(
                70 * (X / Y),
                40,
                100); // IEEE division (ENGINE-Q-TRIGGER 8); clamp of +-inf unconfirmed ([미확인 8])
            ProtoDdAngle = (float)A;
            ProtoDdX = BitConverter.DoubleToInt64Bits(X);
            ProtoDdY = BitConverter.DoubleToInt64Bits(Y);
            ProtoDdTerm = BitConverter.DoubleToInt64Bits(term);
            Emit("ProtoDrillAngle", Boss.Position, (float)A, -1);
            double abs = Math.Abs(A);

            if (abs < 90)
            {
                ProtoNsFacing = 1; // ME 13 / 12 SET DIRECTION RIGHT
            }
            else if (abs > 90)
            {
                ProtoNsFacing = -1; // ME 14 / 13 SET DIRECTION LEFT
            }
            else
            {
                return false; // [END IF] with no branch taken: the trigger stops (ENGINE-Q-TRIGGER 1)
            }

            if (first)
            {
                ProtoNsFace(line.Position);
                ProtoMoveTo(EldirPx(line.Position), 0, 0, MvFrame, ProtoNsTick * 50 + 2470 * 3, 220 * 3, -1);
            } // _0 CK B4: SET DIRECTION TO CHECKUP + [FRAME] 11 14 UNIFORM ZPOS ZERO; ME B5 (floating 0 + effect)
            else
            {
                ProtoMoveTo(
                    EldirPx(line.Position),
                    0,
                    0,
                    MvFrame,
                    ProtoNsTick * 50 + 820 * 3,
                    280 * 3,
                    -1); // _1 CK B2: [FRAME] 7 10 UNIFORM ZPOS ZERO; ME B9 effect
            }

            return true;
        }

        // the dash: INTERPOLATION MOVE TARGET (ME) [FRAME] 15 31 / 11 27, OFFSET Dash_Distance_X Dash_Distance_Y 0 (no USE MY DIRECTION BASE: map
        //  axes), UNIFORM, USE ZPOS ZERO, STOP WHEN ACTION CHANGE -- 1040 ms
        void ProtoDdDash(int startMs)
        {
            var b = EldirPx(Boss.Position);
            ProtoMoveTo(
                new Vector2(b.x + (float)ProtoDdDashX, b.y + (float)ProtoDdDashY),
                0,
                0,
                MvFrame | MvStopChange,
                ProtoNsTick * 50 + startMs * 3,
                1040 * 3,
                -1);
            Emit("ProtoDrillDash", Boss.Position, ProtoDdAngle, -1);
        }

        void ProtoDdShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            int a = ProtoNsAction;

            if (a == ProtoDd0 && In(2510, 3970) || a == ProtoDd1 && In(920, 2380))
            {
                ProtoNsBossShape(1, ProtoDrilRules.Body, ProtoDrilRules.LoopBonus, ProtoDdLoopHit, 0);
            }
            else if (a == ProtoDd2 && In(2700, 3120))
            {
                ProtoNsBossShape(1, ProtoDrilRules.Last, ProtoDrilRules.LastBonus, ProtoDdLastHit, ProtoParrying == 1 ? 2 : 0);
            }
        }

        // T11 [WHICH] [CHARACTER PARRYING CHECKER SUCCESSES] [IS PARRYING CHECKER PERFECT CHARACTER] (called from DamagePlayer's parry branch)
        void ProtoDdParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoDdGroup || ProtoNsAction != ProtoDd2 || ProtoParrying != 1)
            {
                return;
            }

            ProtoNsParries++;
            Emit("ProtoDrillParry", Boss.Position, ProtoDdGroup, -1);
            ProtoNsEnter(ProtoNsParry); // B13 SET GROUP ACTION Dril_Drop 4
        }

        // ---------------- helpers ----------------
        // GET TARGET 1 DISTANCE Y LOW over WHICH PLAYER (slot order, stable): |y - y_owner| on integer px
        PlayerState ProtoDdPickY(Vector2 fromPx)
        {
            PlayerState best = null;
            int bd = int.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsAlive(p))
                {
                    continue;
                }

                int d = Math.Abs((int)EldirPx(p.Position).y - (int)fromPx.y);

                if (d < bd)
                {
                    best = p;
                    bd = d;
                }
            }

            return best;
        }

        NabelObjective ProtoDdFirst(NabelObjectiveKind kind)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind)
                {
                    return o;
                }
            }

            return null;
        }

        // _1 B8 pulse_bullet: POS 0 0 60 (z MAP 60 absolute, [10]), SET TOP PARENT, ARG rr(-80,80) rr(-30,30) rr(-80,80) 2000 (NS 4-2 behaviour)
        void ProtoDdBullet()
        {
            int sx = ProtoNsRr(-80, 80), sy = ProtoNsRr(-30, 30), sz = ProtoNsRr(-80, 80);
            var o = ProtoNsSpawn(NabelObjectiveKind.ProtoPulseBullet, 0, 0, 0);
            o.StartHeight = 60;
            o.TrackingOffset = new Vector2(sx, sy);
            o.ArcHeight = sz;
            o.Required = ProtoNsRr(2000 - 1000, 2000 + 1000); // Start ON SET ACTION: Loop_Time = rr(Loop_Time - 1000, Loop_Time + 1000)
            var p = EldirPx(o.Position);
            ProtoObjMove(
                o,
                EldirMap(p.x + (o.Direction > 0 ? sx : -sx), p.y + sy),
                o.StartHeight + sz,
                1,
                ProtoSlashRules.BulletStartMs); // [FRAME] 0 12 ACCEL
        }

        // ---------------- drill_line (Kind ProtoDrillLine, 109129136; no judgement) ----------------
        // Position = the box origin (the boss's floor point at creation, fixed); Direction 1 (FIX DIRECTION RIGHT); Required = Warning_Time;
        //  Progress = Follow_Time; Hp = o:Line_Angle (deg, positive = screen up; the value the boss reads); ArcHeight = the warning box's drawn angle
        //  (follows the player while the warning's age <= Follow_Time, then frozen); OwnerId = the saved player (SAVE TARGET OBJECT 0, -1 none);
        //  NextActionTick = the warning's creation tick (-1 none yet); Counter = T1's base (1/3 ms of life); State 0 before T0 (no player yet),
        //  1 following (T0 done, T1 on), 2 angle fixed (T1 done). Box: LineLength x LineWidth from Position along ArcHeight, gauge Warning_Time,
        //  POST 1000, Clositer_Red, MAP EDGE CLIPPING Y 200. DESTROY past Warning_Time + 1000.
        void ProtoDdLine(int warnMs, int followMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoDrillLine, Boss.Position, -1); // POS 0 0 0 (x / y the boss's, z MAP 0)
            o.Direction = 1;
            o.State = 0;
            o.StartHeight = 0;
            o.Required = warnMs;
            o.Progress = followMs;
            o.Hp = 0;
            o.ArcHeight = 0;
            o.NextActionTick = -1;
            o.Counter = 0;
            Emit("ProtoDrillLine", o.Position, warnMs, -1);
        }

        void UpdateProtoDrillLine(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;
            var c = EldirPx(o.Position);

            if (o.State == 0)
            { // T0 [LIMIT] 1: WHICH PLAYER + GET TARGET 1 DISTANCE Y LOW, SAVE TARGET OBJECT 0, Update_Angle, CK B0 warning, T1 on
                var t = ProtoDdPickY(c);

                if (t != null)
                {
                    var q = EldirPx(t.Position);
                    o.OwnerId = t.Id;
                    o.Hp = (float)ProtoDrilRules.GetAngle((int)c.x, (int)c.y, (int)q.x, (int)q.y, 1);
                    o.ArcHeight = o.Hp;
                    o.NextActionTick = TickIndex;
                    o.Counter = life;
                    o.State = 1;
                    Emit("ProtoDrillLineWarn", o.Position, o.Hp, t.Id);
                }
            }

            if (o.State == 1)
            {
                var p = ProtoNsPlayerById(o.OwnerId);

                if (p != null && p.Hp > 0 && (TickIndex - o.NextActionTick) * 50 <= o.Progress * 3)
                {
                    var q = EldirPx(p.Position);
                    o.ArcHeight = -(float)Math.Atan2(q.y - c.y, q.x - c.x) * 57.29578f;
                } // [TIME FOR BOX ANGLE TO FOLLOW TARGET]
                if (life - o.Counter >= Math.Max(1, o.Progress) * 3)
                { // T1 [CHECK TIME EX] o:Follow_Time [REPEAT] 1: LOAD TARGET 0 + Update_Angle, T1 off
                    if (p != null)
                    {
                        var q = EldirPx(p.Position);
                        o.Hp = (float)ProtoDrilRules.GetAngle((int)c.x, (int)c.y, (int)q.x, (int)q.y, 1);
                    }

                    o.State = 2;
                }
            }

            if (life > (o.Required + ProtoDrilRules.LinePostMs) * 3)
            {
                o.Active = false; // T2 [CHECK TIME] Warning_Time + 1000 -> DESTROY
            }
        }

        // ---------------- drill_circle (Kind ProtoDrillCircle, 109129138; no judgement) ----------------
        // OwnerId = the player it follows (FOLLOWING TARGET 1 1 0); Required = Warning_Time (2700); Progress = Follow_Time (1720); MaxHp = Distance
        //  (outer circle diameter 800); Hp = Distance_In = 800 x (1720 / 2700) (inner circle, double -- ENGINE-Q-TRIGGER 8); Variant = Violet_On
        //  (1 violet = parryable); Direction = the player's facing (display); State 0 following, 1 stopped (REMOVE MOVE PARENT). DESTROY past 3700.
        //  Outer CIRCLE gauge 2700 + POST 1000, inner CIRCLE 1720 + POST 100 with BG ALPHA 0; Clositer_Red / VIOLET.
        void ProtoDdCircle(PlayerState t, int violet)
        {
            var o = EldirSpawn(
                NabelObjectiveKind.ProtoDrillCircle,
                t.Position,
                t.Id); // POS 0 0 MAP 0 on the CK target: the player's x / y, z 0
            o.Required = ProtoDrilRules.CircleWarnMs;
            o.Progress = ProtoDrilRules.CircleFollowMs;
            o.MaxHp = ProtoDrilRules.CircleDistance;
            o.Hp = (float)(ProtoDrilRules.CircleDistance * ((double)ProtoDrilRules.CircleFollowMs / ProtoDrilRules.CircleWarnMs));
            o.Variant = violet;
            o.Direction = t.Facing < 0 ? -1 : 1;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoDrillCircle", o.Position, violet, t.Id);
        }

        void UpdateProtoDrillCircle(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;

            if (o.State == 0)
            {
                var p = ProtoNsPlayerById(o.OwnerId);

                if (p != null)
                {
                    o.Position = p.Position; // FOLLOWING TARGET 1 1 0
                }

                if (life >= o.Progress * 3)
                {
                    EldirState(o, 1);
                }
            } // T1 [CHECK TIME EX] o:Follow_Time -> REMOVE MOVE PARENT (base = its spawn, T0 turns it on at once)
            if (life > (o.Required + ProtoDrilRules.CirclePostMs) * 3)
            {
                o.Active = false; // T2 [CHECK TIME] Warning_Time + 1000 -> DESTROY
            }
        }

        // ---------------- drill_crack (Kind ProtoDrillCrack, 109129137) ----------------
        // State 0 Crack_Start (780 ms), 1 Crack_Loop ([CHECK TIME] Loop_Time -> Boom), 2 Crack_Boom (judges f0 0-60, chain at f1 60, DESTROY at f4 480);
        //  Required = Loop_Time (20000, the create var default -- no ARG is passed); Counter = players hit (once a crack); Progress = the chain done
        //  (Crack_Boom f1 trigger, 1); Direction = the boss's facing (its target's); StartHeight 0. Made at the boss's floor point.
        void ProtoDdCrack()
        {
            var b = EldirPx(Boss.Position);

            // Crack_Start ON SET ACTION: another drill_crack at [DISTANCE] <= 20 -> DESTROY (the new one is gone at once: not added)
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active
                    && o.Kind == NabelObjectiveKind.ProtoDrillCrack
                    && EldirSprayRules.Distance(b, EldirPx(o.Position)) <= ProtoDrilRules.CrackDedupe)
                {
                    return;
                }
            }

            var c = EldirSpawn(
                NabelObjectiveKind.ProtoDrillCrack,
                Boss.Position,
                -1); // POS 0 0 0 (z MAP 0), SET TOP PARENT, DESTROY WHEN PARENT DIE
            c.Direction = ProtoNsFacing;
            c.State = 0;
            c.StartHeight = 0;
            c.Required = ProtoDrilRules.CrackLoopTimeMs;
            c.Counter = 0;
            c.Progress = 0;
        }

        void ProtoDdBoom(NabelObjective o)
        {
            EldirState(o, 2);
            o.Counter = 0;
            o.Progress = 0;
        } // SET CUSTOM ACTION 1
          // _2 T6: WHICH PASSIVE IS INDEX 109129137 GET TARGET 3 DISTANCE LOW (from the boss, any state, stable) -> CK B7 SET CUSTOM ACTION 1
        void ProtoDdDetonate()
        {
            var list = ProtoDdNearestCracks(EldirPx(Boss.Position), null, false, ProtoDrilRules.CrackDetonate);

            foreach (var o in list)
            {
                ProtoDdBoom(o);
            }

            if (list.Count > 0)
            {
                Emit("ProtoDrillDetonate", Boss.Position, list.Count, -1);
            }
        }

        List<NabelObjective> ProtoDdNearestCracks(Vector2 fromPx, NabelObjective self, bool loopOnly, int n)
        {
            var list = new List<NabelObjective>();
            var dist = new List<int>();

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.ProtoDrillCrack || o == self || loopOnly && o.State != 1)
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

        void UpdateProtoDrillCrack(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a >= ProtoDrilRules.CrackLoopAtMs * 3)
                {
                    EldirState(o, 1);
                }

                return;
            } // Crack_Start [FRAME] 2 -> SET CUSTOM ACTION 0
            if (o.State == 1)
            {
                if (a > o.Required * 3)
                {
                    ProtoDdBoom(o);
                    a = 0;
                }
                else
                {
                    return;
                }
            } // Crack_Loop [CHECK TIME] o:Loop_Time -> SET CUSTOM ACTION 1
            if (a < ProtoDrilRules.CrackJudgeMs * 3)
            {
                ProtoObjShape(
                    o,
                    ProtoDrilRules.CrackBoom,
                    ProtoDrilRules.CrackBonus,
                    ProtoDdCrackHit); // drillcrack_00.ani f0 ATTACK CIRCLE
            }

            if (o.Progress == 0 && a >= ProtoDrilRules.CrackChainMs * 3)
            {
                o.Progress = 1; // [FRAME] 1: IS ETC ACTION 0, not self, GET TARGET 1 DISTANCE LOW -> SET CUSTOM ACTION 1
                var next = ProtoDdNearestCracks(EldirPx(o.Position), o, true, 1);

                if (next.Count > 0)
                {
                    ProtoDdBoom(next[0]);
                }
            }

            if (a >= ProtoDrilRules.CrackEndMs * 3)
            {
                o.Active = false; // [FRAME] 4 -> DESTROY
            }
        }
    }
}
