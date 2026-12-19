#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v196 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) Spinning group -- attack 32 (Spinning_Pre) -> 33 / 34 / 35 / 36
    // (Spinning_0 / 1 / 2 / 3), parry branch attack 94 (Spinning_Parry). Server simulation only. Source: Research/prototype-ai-20261115/
    // SPINNING-SPEC.md (numbers below are its tables; token offsets there), NORMAL-SLASH-SPEC.md ("NS") for ring_slash / the framework,
    // difficulty ([CHECK RAID SYMBOL] 205 != 1).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 4 (ProtoSpGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, parry cooltime PROC 14-16 and Parrying_On / Off.
    // Actions (ProtoNsAction; clock SourceAction = 40 + action): 0 Attack_On (440), 1 Spinning_0 (f16 4080 -> next), 2 Spinning_1 ([CHECK TIME]
    //   15000 -> next), 3 Spinning_2 (f14 1260 -> next), 6 Spinning_3 (f11 4650 -> Attack_Off), 4 Spinning_Parry (f9 2060 -> Attack_Off),
    //   5 Attack_Off (980). Pre: Att_Mode_Enable 0 -> Attack_On (f5 SET ATTACK ACTION 33), else Spinning_0 at once.
    //   Without a parry: 440 + 4080 + 15000 (+ one tick, CHECK TIME is "past") + 1260 + 4650 + 980 = 26410 ms.
    // Spinning_0 (spec 3-1): f0 target_object (109129124) at MAP (785, 340), z 80, no follow (display only); f1 (60) back 350 UNIFORM [FRAME] 1 2
    //   (-> 320, USE MY DIRECTION BASE, ZPOS ZERO, no STOP MOVE UNABLE POS); f4 (420) every target_object -> Target_Object_End, Dash_Angle_Second
    //   (event ProtoDashAngle, effect rotation only), move to the (last) target_object + (-60 x facing, 0) UNIFORM [FRAME] 4 5 (-> 720, ZPOS ZERO);
    //   f6 (720) forward 60 ACCEL [FRAME] 6 9 (-> 1320) -> (785, 340); f16 (4080) -> Spinning_1. No judgement.
    // Spinning_1 (spec 3-2): ON SET ACTION: the closest living player -> SAVE TARGET OBJECT 0, HOMING TO CHECKUP OBJECT 60 30 (below), T1 / T2 /
    //   T6 / T8 on. T2 [CHECK TIME EX] 5000 [REPEAT] 3 [IMMEDIATE] (0 / 5000 / 10000): screen_slash_ex_manager (ARG rs(0,1) 2000 2000) and
    //   ring_slash (ARG 70 1000 600, FOLLOWING TARGET 1 1 0 = follows the boss's x / y until its expansion). T4 [CHECK TIME] 500: Spin_Case
    //   flips (crack A / B, event ProtoSpinCrack). T5 [CHECK TIME] 1000: [ATTACKRECT] RESET. ANI: every frame ATTACK CIRCLE -180 -50 0 360 100 200,
    //   Spinning 45 (tag ProtoSpBodyHit), once per target between RESETs. T6 [CHECK TIME] 100 (saved target at [DISTANCE] <= 50 -> T6 off, T7
    //   on, T8 off, SET USE HOMING 0), T7 [CHECK TIME] 100 (the FARTHEST player with [IS DAMAGE ENABLE] 1 -> SAVE TARGET OBJECT 0, HOMING 100 50,
    //   T6 on, T7 off, T8 on), T8 [CHECK TIME] 100 (saved target gone -> T6 off, T7 on, T8 off, SET USE HOMING 0). T1 [CHECK TIME] 15000: SET USE
    //   HOMING 0, -> Spinning_2.
    // Spinning_2 (spec 3-3): f0 LOAD TARGET 0 (the boss's saved target, ENGINE-Q-PASSIVE-TARGET 6: kept on the object across actions) -> MOVE TO
    //   TARGET ACTION XY SPEED 100 50 (ENGINE-Q-MOVE-HIT 4-1: once, v = (cos t x 100, sin t x 50), t = atan2(dy, dx) without depth
    //   correction) and T1 on; T1 [CHECK TIME] 200: SET SPEED MULTIPLE CONTROL 0.8 0.8 (4-2: one multiply per call -> 200 / 400 / 600);
    //   f6 (700) SET SPEED 0 0, T1 off; f7 (800) ring_slash (ARG 58 1000 600, no follow); f14 (1260) -> Spinning_3.
    // Spinning_3 (spec 3-4): ON SET ACTION: T1 off, Parrying_On / Off (ENGINE-Q-TRIGGER 3: ON SET ACTION before [FRAME] 0); f0 Spinning_In_Circle
    //   = rr(800, 1100), Out = In + 250, SET SPEED 0 0 (warnings: client); f4 (2300) normal_slash_ring_effecter (display) and T1 on: [CHECK TIME EX]
    //   60 [REPEAT] 4 [IMMEDIATE] (2300 / 2360 / 2420 / 2480): every player with In/2 <= d <= Out/2 -> APPEND HIT Spinning_Last 80 (tag
    //   ProtoSpRingHit, GuardCue 2 while Parrying_Attack == 1, re-checked every time); [FRAME SET] 4 5 6 7 (2300 / 2400 / 2470 / 2530): T8
    //   250 <= d <= In/2 and T9 Out/2 <= d <= 1250 -> spinning_hit (109130385) on each found player -> spinning_hit.atk 70 (tag ProtoSpObjHit);
    //   f8 (2590) T1 off; f11 (4650) -> Attack_Off. d = the [DISTANCE] metric from the boss's foot (height ignored, edges included).
    // Spinning_Parry (spec 3-5): f0 NEUTRALIZE SHIELD GAUGE CHANGE % -10 (= Boss.Stagger + 10, as NS), back 100 ACCEL [FRAME] 0 5 (-> 540, STOP
    //   MOVE UNABLE POS, no ZPOS ZERO); T5 [CHECK TIME EX] 100 [IMMEDIATE] (no REPEAT): every ring_slash not in Ring_End -> Ring_End; f9 (2060)
    //   -> Attack_Off.
    // Parry (user decision "existing rules", as NS / v195): only Spinning_3 is parry type. With Parrying_Attack == 1 its ring hits (zone A) are
    //   violet; one parried by the existing guard branch (RaidSimulation.cs) -> Spinning_Parry at once. The checker's own CHECK FRAME 7 moment
    //   (2530, after the ring hits 2300-2480 -- the data's order) is not modelled separately (NS[미확인 7]); v197: the QA forced parry ('32p')
    //   uses it -- after the four ring hits and the f7 (2530) spinning_hit pass.
    // Engine-confirmed and used here (2026-11-15 files):
    //     move component; speed = VELOCITY 1st, accel = 2nd; start: heading INIT ROTATION (0, + 180 when facing left), one velocity set with dt 0;
    //     every tick: TIME > 0 and elapsed > TIME -> off (speed kept); when now > next check: next = now + CHECK GAP (100), the target's (x, y)
    //     sampled only then, h = atan2((ty - sy) x 100 / 29, tx - sx) in [0, 360), d2 = dx^2 + (int((ty - sy) x 100) / 29)^2; MAX ROTATION 0 ->
    //     the heading snaps to h; velocity vx = cos(int h) x speed, vy = 0.29 x sin(int h) x speed (Z AXIS 0), where STOP ON THRU TARGET makes
    //     only that call's speed 0 when d2 < 1 and sqrt(d2) when d2 < (dt speed)^2 x 1e-6 (the speed field itself is not changed); then speed +=
    //     dt x accel x 0.001 (>= 0); SYNC ANIMATION ROTATION 0 + HOMING DIRECTION -1 -> the boss faces the target (target x > boss x -> right,
    //     else left), also at the start; between checks nothing is done (velocity kept); target lost + STOP IF LOST TARGET -> off, x / y
    //     velocity 0. SET USE HOMING 0 -> off and x / y velocity 0 (the server is the authority).
    //   * MOVE TO TARGET ACTION XY SPEED / SET SPEED MULTIPLE CONTROL (4-1, 4-2) as above.
    //   * SAVE TARGET OBJECT n persists on the boss across actions (ENGINE-Q-PASSIVE-TARGET 6) -> spec [미확인 5] settled.
    //   * [CHECK TIME] base = first evaluation after the trigger is switched on, reset by SET TRIGGER ENABLE OFF and the action start; a disabled
    //     trigger has no clock; a trigger switched on by a lower-numbered one is evaluated in the same pass, by a higher-numbered one on the next
    //     (ENGINE-Q-TRIGGER 3, 4) -> spec [미확인 3] settled: T7 first fires > 100 ms after T6 switched it on (same pass), T6 > 100 ms after the
    //     tick following T7's.
    //   * ON SET ACTION before FRAME 0 (ENGINE-Q-TRIGGER 3) -> the parry decision decides the warning colour (spec E7 / NS[미확인 1] settled).
    //   * SET TOP PARENT = the creator's top parent; DESTROY WHEN PARENT DIE fires when that object is removed from the list; [parent dead] looks
    //     at the end of the parent chain (ENGINE-Q-PASSIVE-TARGET 5, 7) -> screen_slash_ex's parent is the boss, it outlives its manager's
    //     DESTROY at 1000 ms (spec [미확인 9] settled); boss death / neutralize remove it (neutralize.act list holds 109129122 / 124 / 126 / 132,
    //     109130385 / 386).
    //   * CHECK RECT INTERSECTION TO DAMAGEBOX (ENGINE-Q-MOVE-HIT 3): centre = object + R(a)(w/2 + POS OFFSET x, y) = the object itself for
    //     2000 60 / POS OFFSET -1000 0, a = -(rotation) - 90 -> a screen-vertical band 2000 x 60 centred on the line (target box projected,
    //     height included).
    //   * APPEND HIT has no already-hit record (ENGINE-Q-MOVE-HIT 2): the ring A hits re-hit 4 times, screen_slash_ex every 100 ms.
    //   * [REPEAT] / interval expressions are converted with cvttsd2si (ENGINE-Q-TRIGGER 8): the effecter's bottom REPEAT 2.5 -> 2 (spec
    //     [미확인 11]; visual only).
    // Reading (not engine-confirmed) -- the most direct reading of the data, needed for the attack to work at all:
    //   * units: HOMING VELOCITY / MOVE TO TARGET ACTION XY SPEED are px / s and dt is the tick's elapsed whole ms (16 / 17 at 60 Hz): the THRU
    //     position += v x dt / 1000 every tick, a step onto an unmovable point is not taken (velocity kept), no friction;
    //     by name); MOVE TO TARGET ACTION XY SPEED's angle is used unrounded;
    //   * the homing tick advances (and moves) before this frame's triggers (as the INTERPOLATION record in NS); the first check tick is the first
    //     homing tick after the start (the stale next-check time is behind); the stale d2 at the start = the last homing's (0 before the first one,
    //     MH-HomingReset) -- it only decides the one-tick start velocity;
    //   * a saved / homing target is "gone" when he is not alive in the boss room (the weak reference empties); GET TARGET DISTANCE LOW / HIGH:
    //     ties keep the Players order; [IS DAMAGE ENABLE] 1 / 3 = ProtoNsCanTouch (as NS / v195);
    //   * v197: an action change is a request applied after the whole pass (ENGINE-Q-TRIGGER 2-1, engine-confirmed): at Spinning_1's 15000
    //     switch T4 / T5 / T6 / T7 / T8 of that tick run too (ProtoSpLeave1); whether a homing that T7 restarts there survives the action
    //     change is engine-unconfirmed -> kept as before (Spinning_2 starts without homing); a group end (Attack_Off's end, neutralize, a main)
    //     also clears the boss's velocity and homing;
    //   * the homing check is "now > next" with next = check + 100 ms, so on the 60 Hz tick grid (100 ms = 6 ticks exactly) a check comes every
    //     7th tick (116.7 ms) -- a consequence of the engine rule on this tick, not a separate value;
    //   * no living player in the boss room at Spinning_1's start: T0 fails, so (as the data says) T1 / T2 / T6 / T8 never switch on and the
    //     boss keeps spinning until a neutralize or a main cuts the group (only possible after a wipe);
    //   * Spinning_0 f4: the move / Dash_Angle use the last found target_object (list order = spawn order); one already in End restarts End;
    //   * screen_slash_ex's 21st judgement (spec [미확인 10]): its T2 judge (>= 100, earlier number) runs before T3's > 2000 switch in the same
    //     pass, so at 60 Hz (2000 ms = 120 ticks exactly) it judges at 0, 100, ..., 2000 = 21 times; the original's tick boundary is unconfirmed;
    //     its Slash_Warning / Slash_Loop "dungeonIndex() != 100004107 -> DESTROY" is false inside the raid (the Eldir boss dungeon) and not modelled;
    //   * normal_slash_ring_effecter: randomSelectExcept over one remaining value draws nothing (the bottom crack type just alternates);
    //   * rr(a, b) inclusive (NS[미확인 18], as NS).
    // Unconfirmed, kept as the data says (spec 6): [미확인 1] Spinning_0 f1 BoostBack_00 ROTATE -o:Dash_Angle (the value left by earlier attacks;
    //   the client keeps the last ProtoDashAngle); [미확인 6] same-tick order at Spinning_3 f7 (2530: 4th B / C hits vs the checker -- the checker
    //   is not modelled); [미확인 7] the [CHECKER ANI] file; [미확인 8] Spinning_Parry's [UNINTERRUPTIBLE] (state flag 22, ENGINE-Q-MOVE-HIT 7)
    //   / [IGNORE HIT STUN] -- no effect modelled (a neutralize still cuts the action as everywhere in the framework); E10 [matching attack info]
    //   (the .atk values are used as they are); NS[미확인 6] (.mob attack info -> boss action); NS[미확인 10] Attack_Off end; NS[미확인 11] / [12]
    //   ring_slash S 70 / 58 evaluated as real numbers; NS[미확인 16] the boss keeps its facing into Spinning_0.
    // Not built: hard difficulty (205 = 1: DELAY DO BEHAVIOR 1100 + CHECK FRAME 4); [CHARACTER PARRYING ADD COUNT] 1 (no player parry gauge);
    //   background_object (109130043) Attack_Loop; sounds, shaking, flashes, casting / dust / crack / smoke effects, SIMPLE WARNINGs (the client
    //   draws them from the state below).
    // Synced state for the client (zones + EldirObjects):
    //   * the clock zone ProtoNsClock: SourceAction 40 + action (above), Facing, Offset = (boss z, Parrying_Attack), TargetId = Spinning_1 / 2's
    //     saved target (SAVE TARGET OBJECT 0), InnerRadius = Spinning_In_Circle (px; Out = In + 250; 0 before Spinning_3's f0).
    //   * hit zones: ProtoSpBodyHit (Spinning 45), ProtoSpRingHit (Spinning_Last 80, GuardCue 2 when violet), ProtoSpObjHit (spinning_hit 70),
    //     ProtoSpLaserHit (laser 45, [damage] reaction), ProtoNsRingLoopHit / ProtoNsRingExpHit (ring_slash). Zone SourceAction = 40 + action.
    //   * events: ProtoSpinning (start, value 4), ProtoNsAction (value 40 + action), ProtoNsParryable, ProtoTargetObject / ProtoTargetObjectEnd,
    //     ProtoDashAngle (Dash_Angle_Second deg), ProtoSpinTarget (value = the new saved target id), ProtoSpinHoming (value = VELOCITY 1st,
    //     0 = SET USE HOMING 0), ProtoSpinCrack (0 = SpinCrackA, 1 = SpinCrackB), ProtoSpinCircle (value = In), ProtoSpinSlide (Spinning_2's
    //     slide start), ProtoSlashExManager (value = Case), ProtoSlashEx (value = object id), ProtoRingEffecter, ProtoSpinningHit (target = id),
    //     ProtoSpinParry, ProtoSpinParryBranch, ProtoRingSlash (value = S), ProtoNormalSlashEnd (value 4).
    //   * objects: see each kind's comment below (ring_slash in ProtoNormalSlash.cs; v196 ArcHeight = 1 while it follows the boss).
    public static class ProtoSpinRules
    {
        public const int Step0Ms = 4080, Step1Ms = 15000, Step2Ms = 1260, LastMs = 4650, ParryMs = 2060;
        public static readonly float[] Body = { -180, -50, 0, 360, 100, 200 }; // spinning_1.ani f0-f5 ATTACK CIRCLE
        public const float BodyBonus = 45, RingBonus = 80, HitObjBonus = 70, LaserBonus = 45;
        public const float MapCentreX = 785, MapCentreY = 340, TargetObjectZ = 80, LineGap = 250;
        public const int HomingGapMs = 100, HomingTimeMs = 15000, TrigMs = 100, CloseRange = 50, CrackMs = 500, ResetMs = 1000, ManagerEveryMs = 5000;
        public const float HomingV1 = 60, HomingA1 = 30, HomingV2 = 100, HomingA2 = 50, SlideX = 100, SlideY = 50, SlideMul = .8f;
        public const int SlideEveryMs = 200, SlideStopMs = 700;
        public const int CircleLo = 800, CircleHi = 1100, CircleBand = 250, SafeInner = 500, SafeOuter = 2500;
        // screen_slash_ex_manager / screen_slash_ex
        public const int ManagerLineMs = 50,
            ManagerLines = 5,
            ManagerLifeMs = 1000,
            LaserTimeMs = 2000,
            WarningTimeMs = 2000,
            LaserEveryMs = 100,
            SlashEndMs = 1000;
        public const float LaserLength = 2000, LaserWidth = 60;
        // normal_slash_ring_effecter (ARG 600 2500 500 5), spinning_hit
        public const int EffecterTimeMs = 500, EffecterNum = 5, EffecterBottomRepeat = 2, HitObjLifeMs = 100;
    }

    public partial class RaidSimulation
    {
        public const int ProtoSpGroup = 4, ProtoSp0 = 1, ProtoSp1 = 2, ProtoSp2 = 3, ProtoSp3 = 6;
        public const string ProtoSpBodyHit = "ProtoSpBodyHit",
            ProtoSpRingHit = "ProtoSpRingHit",
            ProtoSpObjHit = "ProtoSpObjHit",
            ProtoSpLaserHit = "ProtoSpLaserHit";
        const int SpT1 = 1, SpT2 = 2, SpT6 = 8, SpT7 = 16, SpT8 = 32;
        // state (checkpointed): the boss's SAVE TARGET OBJECT 0 (player id, -1 none; kept across actions), the .mob var Spin_Case (starts 1),
        //  Spinning_In_Circle, Spinning_1's switched-on triggers (SpT* bits) and the three [CHECK TIME] 100 bases (1/3 ms in the action, -1 = not
        //  evaluated yet); the homing record (on, target id, start / next check in absolute 1/3 ms, speed / accel px/s, the last d2) and the boss's
        //  velocity (px/s, map axes, y down).
        public int ProtoSpSaved = -1, ProtoSpCase = 1, ProtoSpIn, ProtoSpTrig, ProtoSpB6 = -1, ProtoSpB7 = -1, ProtoSpB8 = -1;
        public int ProtoSpHomOn, ProtoSpHomTarget = -1, ProtoSpHomStart, ProtoSpHomNext;
        public float ProtoSpHomSpeed, ProtoSpHomAccel, ProtoSpHomD2, ProtoSpVx, ProtoSpVy;

        void ResetProtoSp()
        {
            ProtoSpSaved = -1;
            ProtoSpCase = 1;
            ProtoSpIn = ProtoSpTrig = 0;
            ProtoSpB6 = ProtoSpB7 = ProtoSpB8 = -1;
            ProtoSpHomOn = 0;
            ProtoSpHomTarget = -1;
            ProtoSpHomStart = ProtoSpHomNext = 0;
            ProtoSpHomSpeed = ProtoSpHomAccel = ProtoSpHomD2 = ProtoSpVx = ProtoSpVy = 0;
        }

        // the group's end / cut: the boss's own movement stops (reading, see the header)
        void ProtoSpStop()
        {
            ProtoSpHomOn = 0;
            ProtoSpVx = ProtoSpVy = 0;
            ProtoSpTrig = 0;
        }

        int ProtoSpLengthMs(int action) => action == ProtoSp0
            ? ProtoSpinRules.Step0Ms
            : action == ProtoSp1
                ? ProtoSpinRules.Step1Ms
                : action == ProtoSp2 ? ProtoSpinRules.Step2Ms : action == ProtoSp3 ? ProtoSpinRules.LastMs : ProtoSpinRules.ParryMs;

        void ProtoSpBegin()
        {
            ProtoNsGroup = ProtoSpGroup;
            ProtoNsTarget = -1;
            ProtoSpIn = 0;
            ProtoSpTrig = 0;
            Boss.PatternName = "선각자 엘디르 · 스피닝";
            Emit("ProtoSpinning", Boss.Position, ProtoSpGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoSp0); // Pre: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 33), else Spinning 1 = Spinning_0 at once
        }

        // CHECK TIME P (strictly past) from base 0: the first tick past each k P (k >= 1); CHECK TIME EX P [IMMEDIATE]: 0 and each k P reached
        static bool SpPast(int from, int now, int stepU)
        {
            if (now <= 0)
            {
                return false;
            }

            int k = (now - 1) / stepU;
            return k >= 1 && k * stepU >= from;
        }

        static bool SpReach(int from, int now, int stepU)
        {
            if (now < 0)
            {
                return false;
            }

            int k = now / stepU;
            return k * stepU > from;
        }

        // the group's triggers between (from, now] (1/3 ms); true when the action changed
        bool ProtoSpEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            int a = ProtoNsAction;

            if (a == ProtoSp0)
            {
                if (F(0))
                {
                    ProtoSpTargetObject(); // T0 Init_Move -> target_object MAP 785 MAP 340 MAP 80
                }

                if (F(60))
                {
                    ProtoMoveSelf(-350, 0, 0, MvFrame, true, 60, 260); // T1 [FRAME] 1 2 OFFSET -350 UNIFORM
                }

                if (F(420))
                { // T2 [WHICH PASSIVE] [IS INDEX] 109129124
                    NabelObjective last = null;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoTargetObject)
                        {
                            last = o;
                        }
                    }

                    if (last != null)
                    {
                        var b = EldirPx(Boss.Position);
                        var p = EldirPx(last.Position);
                        Emit(
                            "ProtoDashAngle",
                            Boss.Position,
                            (float)ProtoDashRules.GetAngle(b.x, b.y, p.x + (-1 * ProtoNsFacing * 350), p.y, ProtoNsFacing),
                            -1); // Dash_Angle_Second
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.ProtoTargetObject)
                            {
                                ProtoDaTargetEnd(o);
                            }
                        } // CK B3 SET CUSTOM ACTION 2
                        ProtoMoveTo(
                            new Vector2(p.x + (ProtoNsFacing > 0 ? -60 : 60), p.y),
                            0,
                            0,
                            MvFrame,
                            ProtoNsTick * 50 + 420 * 3,
                            300 * 3,
                            -1); // [FRAME] 4 5 OFFSET -60 UNIFORM, ZPOS ZERO
                    }
                }

                if (F(720))
                {
                    ProtoMoveSelf(60, 0, 1, MvFrame, true, 720, 600); // T4 [FRAME] 6 9 OFFSET 60 ACCEL
                }

                if (F(ProtoSpinRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoSp1); // T7 f16 SET GROUP ACTION Spinning 2 (v197: request, applied after the pass)
                }

                return false;
            }

            if (a == ProtoSp1)
            {
                if (F(0))
                { // T0 ON SET ACTION: GET TARGET 1 DISTANCE LOW -> SAVE TARGET OBJECT 0 -> CK B0
                    var t = ProtoNsPick(false);

                    if (t != null)
                    {
                        ProtoSpSave(t);
                        ProtoSpHomingStart(t, ProtoSpinRules.HomingV1, ProtoSpinRules.HomingA1);
                        ProtoSpTrig = SpT1 | SpT2 | SpT6 | SpT8;
                        ProtoSpB6 = ProtoSpB8 = -1;
                    }
                }

                if ((ProtoSpTrig & SpT1) != 0 && from <= ProtoSpinRules.Step1Ms * 3 && ProtoSpinRules.Step1Ms * 3 < now)
                { // T1 [CHECK TIME] 15000 -> B1
                    ProtoSpHomingOff();
                    ProtoNsRequest(ProtoSp2); // v197: SET USE HOMING 0 + SET GROUP ACTION request; T2-T8 of this pass still run (ENGINE-Q-TRIGGER 2-1)
                }

                if ((ProtoSpTrig & SpT2) != 0 && (F(0) || F(5000) || F(10000)))
                { // T2 [CHECK TIME EX] 5000 [REPEAT] 3 [IMMEDIATE] -> B2
                    ProtoSlashExManager((int)(NextRandom() % 2u)); // ARG rs(0, 1) 2000 2000
                    var r = ProtoRingAt(70);
                    r.ArcHeight = 1; // ring_slash POS 0 0 60, FOLLOWING TARGET 1 1 0, ARG 70 1000 600
                }

                if (SpPast(from, now, ProtoSpinRules.CrackMs * 3))
                { // T4 [CHECK TIME] 500: FrontDust + Spin_Case flip -> SpinCrackA (was -1) / B (was 1)
                    int was = ProtoSpCase;
                    ProtoSpCase = -ProtoSpCase;
                    Emit("ProtoSpinCrack", Boss.Position, was == -1 ? 0 : 1, -1);
                }

                if (SpPast(from, now, ProtoSpinRules.ResetMs * 3))
                {
                    ProtoNsHits = 0; // T5 [CHECK TIME] 1000 -> [ATTACKRECT] RESET
                }

                int gap = ProtoSpinRules.TrigMs * 3;

                if ((ProtoSpTrig & SpT6) != 0)
                { // T6: LOAD TARGET 0, [DISTANCE] <= 50 -> B8
                    if (ProtoSpB6 < 0)
                    {
                        ProtoSpB6 = now;
                    }
                    else if (now - ProtoSpB6 > gap)
                    {
                        ProtoSpB6 += gap;
                        var s = ProtoSpSavedPlayer();

                        if (s != null && EldirSprayRules.Distance(EldirPx(Boss.Position), EldirPx(s.Position)) <= ProtoSpinRules.CloseRange)
                        {
                            ProtoSpTrigOff(SpT6);
                            ProtoSpTrigOn(SpT7);
                            ProtoSpTrigOff(SpT8);
                            ProtoSpHomingOff();
                        }
                    }
                }

                if ((ProtoSpTrig & SpT7) != 0)
                { // T7: [IS DAMAGE ENABLE] 1, GET TARGET 1 DISTANCE HIGH -> SAVE TARGET OBJECT 0 -> CK B9
                    if (ProtoSpB7 < 0)
                    {
                        ProtoSpB7 = now;
                    }
                    else if (now - ProtoSpB7 > gap)
                    {
                        ProtoSpB7 += gap;
                        var f = ProtoSpPickFar();

                        if (f != null)
                        {
                            ProtoSpSave(f);
                            ProtoSpHomingStart(f, ProtoSpinRules.HomingV2, ProtoSpinRules.HomingA2);
                            ProtoSpTrigOn(SpT6);
                            ProtoSpTrigOff(SpT7);
                            ProtoSpTrigOn(SpT8);
                        }
                    }
                }

                if ((ProtoSpTrig & SpT8) != 0)
                { // T8: LOAD TARGET 0, CHECKED NO < 1 -> B10
                    if (ProtoSpB8 < 0)
                    {
                        ProtoSpB8 = now;
                    }
                    else if (now - ProtoSpB8 > gap)
                    {
                        ProtoSpB8 += gap;

                        if (ProtoSpSavedPlayer() == null)
                        {
                            ProtoSpTrigOff(SpT6);
                            ProtoSpTrigOn(SpT7);
                            ProtoSpTrigOff(SpT8);
                            ProtoSpHomingOff();
                        }
                    }
                }

                return false;
            }

            if (a == ProtoSp2)
            {
                if (F(0))
                {
                    var t = ProtoSpSavedPlayer(); // T0 LOAD TARGET 0 -> CK B0 (no target: nothing, T1 stays off)
                    if (t != null)
                    {
                        var b = EldirPx(Boss.Position);
                        var q = EldirPx(t.Position);
                        double th = Math.Atan2(q.y - b.y, q.x - b.x);
                        ProtoSpVx = (float)(Math.Cos(th) * ProtoSpinRules.SlideX);
                        ProtoSpVy = (float)(Math.Sin(th) * ProtoSpinRules.SlideY);
                        ProtoNsRepOn = 1;
                        Emit("ProtoSpinSlide", Boss.Position, t.Id, t.Id);
                    }
                }

                if (ProtoNsRepOn == 1 && now <= ProtoSpinRules.SlideStopMs * 3 && SpPast(from, now, ProtoSpinRules.SlideEveryMs * 3))
                {
                    ProtoSpVx *= ProtoSpinRules.SlideMul;
                    ProtoSpVy *= ProtoSpinRules.SlideMul;
                } // T1 [CHECK TIME] 200
                if (F(ProtoSpinRules.SlideStopMs))
                {
                    ProtoSpVx = ProtoSpVy = 0;
                    ProtoNsRepOn = 0;
                } // T5 f6: SET SPEED X 0 Y 0, T1 off
                if (F(800))
                {
                    ProtoRingAt(58); // T3 f7: ring_slash POS 0 0 60, ARG 58 1000 600 (no follow)
                }

                if (F(ProtoSpinRules.Step2Ms))
                {
                    ProtoNsRequest(ProtoSp3); // T2 f14 SET GROUP ACTION Spinning 4 (v197: request, applied after the pass)
                }

                return false;
            }

            if (a == ProtoSp3)
            {
                if (F(0))
                {
                    ProtoNsRepOn = 0; // ON SET ACTION B3: T1 off
                    ProtoNsParryDecision(); // T11: Parrying_On / Off (T6 / T7 on with the checker -- the checker itself: existing guard rules)
                    ProtoSpIn = ProtoNsRr(ProtoSpinRules.CircleLo, ProtoSpinRules.CircleHi); // T5 f0 Init_Spinning_Circle (Out = In + 250)
                    ProtoSpVx = ProtoSpVy = 0; // B5 SET SPEED X 0 Y 0
                    Emit("ProtoSpinCircle", Boss.Position, ProtoSpIn, -1);
                }

                if (F(2300))
                { // T0 f4 -> B0: normal_slash_ring_effecter, T1 on
                    ProtoRingEffecter();
                    ProtoNsRepOn = 1;
                    ProtoNsCount = 0;
                    ProtoNsBase = now - 60 * 3; // [CHECK TIME EX] 60 [REPEAT] 4 [IMMEDIATE]
                }

                if (ProtoNsRepOn == 1 && ProtoNsCount < 4 && now - ProtoNsBase >= 60 * 3)
                {
                    ProtoNsBase += 60 * 3;
                    ProtoNsCount++;
                    ProtoSpRingHits();
                } // T1 -> CK B1 APPEND HIT (Spinning_Last)
                  // T8 / T9 [FRAME SET] 4 5 6 7 (v197, ENGINE-Q2-ACTION-HIT 1, engine-confirmed): true once per listed frame (its first pass; a skipped
                  //  frame has its own pass) -> one judgement per frame even if a tick covered two of them
                foreach (int f in SpFrameSet7)
                {
                    if (F(f))
                    {
                        ProtoSpZoneHits(ProtoSpinRules.SafeInner, true);
                        ProtoSpZoneHits(ProtoSpinRules.SafeOuter, false);
                    }
                }

                if (F(2590))
                {
                    ProtoNsRepOn = 0; // T2 f8 -> B2: T1 off
                }

                if (F(ProtoSpinRules.LastMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T4 f11 Attack_Mode_OnOff 1 (v197: request, applied after the pass)
                }

                return false;
            }

            if (a == ProtoNsParry)
            {
                if (F(0))
                {
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f); // [NEUTRALIZE SHIELD GAUGE CHANGE] % -10
                    }

                    Emit("ProtoSpinParryBranch", Boss.Position, ProtoSpGroup, -1);
                    ProtoMoveSelf(
                        -100,
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        false,
                        0,
                        540); // T0 [FRAME] 0 5 OFFSET -100 ACCEL STOP MOVE UNABLE POS
                }

                if (SpReach(from, now, 100 * 3))
                { // T5 [CHECK TIME EX] 100 [IMMEDIATE]: ring_slash not in Ring_End (etc 2) -> SET CUSTOM ACTION 2
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoRingSlash && o.State != 3)
                        {
                            EldirState(o, 3);
                            o.ArcHeight = 0;
                        }
                    }
                }

                if (F(ProtoSpinRules.ParryMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T1 f9 Attack_Mode_OnOff 1 (v197: request, applied after the pass)
                }

                return false;
            }

            return false;
        }
        static readonly int[] SpFrameSet7 = { 2300, 2400, 2470, 2530 }; // Spinning_3 f4 / f5 / f6 / f7 starts
                                                                        // v197: Spinning_1 -> Spinning_2 is applied after the whole pass (ENGINE-Q-TRIGGER 2-1), so T4 / T5 / T6 / T7 / T8 of the 15000 tick run
                                                                        //  too (T4's 30th Spin_Case flip; T7 can save the farthest player, which Spinning_2's LOAD TARGET 0 then uses -- SAVE TARGET OBJECT
                                                                        //  persists on the boss, ENGINE-Q-PASSIVE-TARGET 6). Not engine-confirmed: whether a homing that T7 restarts after T1's SET USE HOMING 0
                                                                        //  survives the action change -- kept as before: the boss enters Spinning_2 without homing / velocity (Spinning_2 f0 sets its own).
                                                                        //  Spinning_1's switched-on triggers end with it.
        void ProtoSpLeave1()
        {
            if (ProtoSpHomOn != 0)
            {
                ProtoSpHomingOff();
            }

            ProtoSpTrig = 0;
        }

        void ProtoSpShapes(int now)
        {
            if (ProtoNsAction == ProtoSp1)
            {
                ProtoNsBossShape(1, ProtoSpinRules.Body, ProtoSpinRules.BodyBonus, ProtoSpBodyHit, 0); // every frame f0-f5 (LOOP)
            }
        }

        // ON CHARACTER PARRYING SUCCESS with a perfect checker (called from DamagePlayer's parry branch): Spinning_3 -> Spinning_Parry
        void ProtoSpParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoSpGroup || ProtoNsAction != ProtoSp3 || ProtoParrying != 1)
            {
                return;
            }

            ProtoNsParries++;
            Emit("ProtoSpinParry", Boss.Position, ProtoSpGroup, -1);
            ProtoNsEnter(ProtoNsParry); // T6 -> B6: T1 off + SET GROUP ACTION Spinning 5
        }

        // ---------------- helpers ----------------
        void ProtoSpTrigOn(int bit)
        {
            ProtoSpTrig |= bit;

            if (bit == SpT6)
            {
                ProtoSpB6 = -1;
            }
            else if (bit == SpT7)
            {
                ProtoSpB7 = -1;
            }
            else if (bit == SpT8)
            {
                ProtoSpB8 = -1;
            }
        }

        void ProtoSpTrigOff(int bit)
        {
            ProtoSpTrig &= ~bit;

            if (bit == SpT6)
            {
                ProtoSpB6 = -1;
            }
            else if (bit == SpT7)
            {
                ProtoSpB7 = -1;
            }
            else if (bit == SpT8)
            {
                ProtoSpB8 = -1;
            }
        } // SET TRIGGER ENABLE OFF resets the base
        void ProtoSpSave(PlayerState t)
        {
            ProtoSpSaved = t.Id;
            ProtoNsTarget = t.Id;
            Emit("ProtoSpinTarget", Boss.Position, t.Id, t.Id);
        }

        PlayerState ProtoSpSavedPlayer()
        {
            if (ProtoSpSaved < 0)
            {
                return null;
            }

            var p = ProtoNsPlayerById(ProtoSpSaved);
            return p != null && ProtoNsAlive(p) ? p : null;
        }

        // [WHICH PLAYER] [IS DAMAGE ENABLE] 1 + GET TARGET 1 DISTANCE HIGH (stable: the first of equal distances)
        PlayerState ProtoSpPickFar()
        {
            PlayerState best = null;
            int bd = -1;
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                int d = EldirSprayRules.Distance(b, EldirPx(p.Position));

                if (d > bd)
                {
                    best = p;
                    bd = d;
                }
            }

            return best;
        }

        // ring_slash at the boss (POS 0 0 60) with ARG S 1000 600
        NabelObjective ProtoRingAt(int scale)
        {
            ProtoRing(0, scale);
            NabelObjective r = null;

            for (int i = EldirObjects.Count - 1; i >= 0; i--)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoRingSlash)
                {
                    r = o;
                    break;
                }
            }

            return r;
        }

        // ---------------- the boss's homing / velocity (spec 3-2, 3-3; ENGINE-Q-MOVE-HIT 4) ----------------
        static int SpTickMs(int tick) => tick * 50 / 3 - (tick - 1) * 50 / 3; // the tick's whole ms (16 / 17)
        void ProtoSpHomingStart(PlayerState t, float v1, float v2)
        {
            ProtoSpHomOn = 1;
            ProtoSpHomTarget = t.Id;
            ProtoSpHomSpeed = v1;
            ProtoSpHomAccel = v2;
            ProtoSpHomStart = TickIndex * 50;
            ProtoSpHomNext = int.MinValue;
            ProtoSpHeading(ProtoNsFacing > 0 ? 0 : 180, 0, t);
            Emit("ProtoSpinHoming", Boss.Position, v1, t.Id);
        }

        void ProtoSpHomingOff()
        {
            if (ProtoSpHomOn != 0 || ProtoSpVx != 0 || ProtoSpVy != 0)
            {
                Emit("ProtoSpinHoming", Boss.Position, 0, -1);
            }

            ProtoSpHomOn = 0;
            ProtoSpVx = ProtoSpVy = 0;
        } // [SET USE HOMING] 0
        void ProtoSpHeading(double deg, int dt, PlayerState t)
        {
            while (deg > 360)
            {
                deg -= 360;
            }

            while (deg < 0)
            {
                deg += 360;
            }

            int di = (int)deg;
            float spd = ProtoSpHomSpeed, d2 = ProtoSpHomD2; // [STOP ON THRU TARGET] 1
            if (d2 < 1f)
            {
                spd = 0f;
            }
            else if (d2 < (float)dt * spd * (float)dt * spd * 1.0000001e-06f)
            {
                spd = (float)Math.Sqrt(d2);
            }

            ProtoSpVx = (float)(EldirMissileRules.Cos(di) * spd);
            ProtoSpVy = (float)(29 * EldirMissileRules.Sin(di) * spd * 0.01);
            ProtoSpHomSpeed = Math.Max(0f, dt * ProtoSpHomAccel * 0.001f + ProtoSpHomSpeed);

            if (t != null)
            {
                int tx = (int)EldirPx(t.Position).x, bx = (int)EldirPx(Boss.Position).x;
                ProtoNsFacing = bx < tx ? 1 : -1;
            } // SYNC ANIMATION ROTATION 0, HOMING DIRECTION -1
        }

        void ProtoSpMove()
        {
            int nowU = TickIndex * 50, dt = SpTickMs(TickIndex);

            if (ProtoSpHomOn == 1)
            {
                var t = ProtoNsPlayerById(ProtoSpHomTarget);

                if (t == null || !ProtoNsAlive(t))
                {
                    ProtoSpHomOn = 0;
                    ProtoSpVx = ProtoSpVy = 0;
                } // [STOP IF LOST TARGET] 1
                else
                {
                    if (nowU - ProtoSpHomStart > ProtoSpinRules.HomingTimeMs * 3)
                    {
                        ProtoSpHomOn = 0; // [HOMING TIME]: off, velocity kept (this tick still checks)
                    }

                    if (nowU > ProtoSpHomNext)
                    {
                        ProtoSpHomNext = nowU + ProtoSpinRules.HomingGapMs * 3; // [HOMING CHECK GAP]
                        var b = EldirPx(Boss.Position);
                        var q = EldirPx(t.Position);
                        int sx = (int)b.x, sy = (int)b.y, tx = (int)q.x, ty = (int)q.y;
                        double h = Math.Atan2((ty - sy) * 100.0 / 29.0, tx - sx) * 180 / Math.PI;

                        if (h < 0)
                        {
                            h += 360;
                        }

                        int dyS = ((ty - sy) * 100) / 29;
                        ProtoSpHomD2 = (float)dyS * dyS + (float)(tx - sx) * (tx - sx);
                        ProtoSpHeading(h, dt, t); // MAX ROTATION 0: the heading snaps to h
                    }
                }
            }

            if (ProtoSpVx != 0 || ProtoSpVy != 0)
            {
                var b = EldirPx(Boss.Position);
                float x = b.x + ProtoVelStep(
                    ProtoSpVx,
                    dt), y = b.y + ProtoVelStep(ProtoSpVy, dt); // v197: px / s x real ms, +-2000 px a tick (ENGINE-Q2-MOVE-GEOM 1-1)
                if (EldirSprayRules.Movable(x, y))
                {
                    Boss.Position = EldirMap(x, y);
                }
            }
        }

        // Spinning_3 ring A: [WHICH ENEMY] [IS IN SIMPLE WARNING CIRCLE AREA] POS PARENT 0 0, DIAMETER Out, INNER In, [IS DAMAGE ENABLE] 3
        void ProtoSpRingHits()
        {
            var b = EldirPx(Boss.Position);
            int cue = ProtoParrying == 1 ? 2 : 0;
            float inner = ProtoSpIn, outer = ProtoSpIn + ProtoSpinRules.CircleBand;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, cue))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(EldirSprayRules.Distance(b, EldirPx(p.Position)), outer, inner))
                {
                    ProtoNsHit(p, ProtoSpinRules.RingBonus, ProtoSpRingHit, cue);
                }
            }
        }

        // Spinning_3 T8 (DIAMETER In, INNER 500) / T9 (DIAMETER 2500, INNER Out) -> CK B8: spinning_hit on every found player
        void ProtoSpZoneHits(int fixedD, bool inside)
        {
            var b = EldirPx(Boss.Position);
            float diameter = inside ? ProtoSpIn : fixedD, inner = inside ? fixedD : ProtoSpIn + ProtoSpinRules.CircleBand;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(EldirSprayRules.Distance(b, EldirPx(p.Position)), diameter, inner))
                {
                    ProtoSpinningHit(p);
                }
            }
        }

        // ---------------- target_object (Kind ProtoTargetObject, RaidSimulation.ProtoDashAttack.cs) at the map centre ----------------
        // Spinning_0: POS MAP 785 MAP 340 MAP 80, ARG 0 (Chase_On 0, no Target_ID -> no follow), Following_Time 1500
        void ProtoSpTargetObject()
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoTargetObject, EldirMap(ProtoSpinRules.MapCentreX, ProtoSpinRules.MapCentreY), -1);
            o.TrackingOffset = new Vector2(0, 0);
            o.Hp = ProtoDashRules.TargetFollowMs;
            o.Required = ProtoDashRules.TargetFollowMs;
            o.State = 0;
            o.StartHeight = ProtoSpinRules.TargetObjectZ;
            o.Direction = ProtoNsFacing;
            Emit("ProtoTargetObject", o.Position, o.Id, -1);
        }

        // ---------------- screen_slash_ex_manager (Kind ProtoScreenSlashExManager) ----------------
        // Variant = Case (0 / 1); Counter = side line pairs made (0..5, Create_Line_X = 250 Counter); NextActionTick = T1's [CHECK TIME EX] 50
        //  base (1/3 ms in the state); Progress = the LIMIT 1 work done; Position = after its TELEPORT (Center_X 785 or 785 + 125, 340). DESTROY > 1000.
        void ProtoSlashExManager(int c)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlashExManager, Boss.Position, -1);
            o.Variant = c;
            o.State = 0;
            o.Counter = 0;
            o.Progress = 0;
            o.NextActionTick = 0;
            o.Direction = ProtoNsFacing;
            o.StartHeight = 0;
            Emit("ProtoSlashExManager", o.Position, c, -1);
        }

        void UpdateProtoSlashExManager(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.Progress == 0)
            {
                o.Progress = 1; // Case_0 / Case_1 [LIMIT] 1: Init_Line, TELEPORT (MOVE ME), the centre line, T1 on
                o.Position = EldirMap(
                    ProtoSpinRules.MapCentreX + (o.Variant == 1 ? ProtoSpinRules.LineGap * .5f : 0),
                    ProtoSpinRules.MapCentreY);
                ProtoScreenSlashEx(EldirPx(o.Position).x);
                o.NextActionTick = a;
            }
            else if (o.Counter < ProtoSpinRules.ManagerLines && a - o.NextActionTick >= ProtoSpinRules.ManagerLineMs * 3)
            {
                o.NextActionTick += ProtoSpinRules.ManagerLineMs * 3;
                o.Counter++; // T1 [CHECK TIME EX] 50 [REPEAT] 5
                float x = EldirPx(o.Position).x, dx = ProtoSpinRules.LineGap * o.Counter;
                ProtoScreenSlashEx(x + dx);
                ProtoScreenSlashEx(x - dx);
            }

            if (a > ProtoSpinRules.ManagerLifeMs * 3)
            {
                o.Active = false; // T2 [CHECK TIME] 1000 -> DESTROY (the lines stay: their parent is the boss)
            }
        }

        // ---------------- screen_slash_ex (Kind ProtoScreenSlashEx) ----------------
        // Variant = Rotate (90); Required = Laser_Time (2000); Hp = Warning_Time (2000); Progress = Follow_Time (0); NextActionTick = Slash_Loop's
        //  judge base (1/3 ms in the state); Counter = judgements made; State 0 Slash_Warning, 1 Slash_Loop (judges), 2 Slash_End (DESTROY 1000).
        //  POS TARGET 0, MAP 340, MAP 0 -> (line x, 340), z 0.
        void ProtoScreenSlashEx(float x)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlashEx, EldirMap(x, ProtoSpinRules.MapCentreY), -1);
            o.Variant = 90;
            o.Required = ProtoSpinRules.LaserTimeMs;
            o.Hp = ProtoSpinRules.WarningTimeMs;
            o.Progress = 0;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = 0;
            o.Direction = ProtoNsFacing;
            o.StartHeight = 0;
            Emit("ProtoSlashEx", o.Position, o.Id, -1);
        }

        void UpdateProtoScreenSlashEx(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a > (int)o.Hp * 3)
                {
                    EldirState(o, 1);
                    o.NextActionTick = -ProtoSpinRules.LaserEveryMs * 3;
                    a = 0;
                }
                else
                {
                    return;
                }
            } // T2 [CHECK TIME] Warning_Time -> Slash_Loop
            if (o.State == 1)
            {
                if (a - o.NextActionTick >= ProtoSpinRules.LaserEveryMs * 3)
                {
                    o.NextActionTick += ProtoSpinRules.LaserEveryMs * 3;
                    o.Counter++;
                    ProtoScreenSlashExJudge(o);
                } // T2 [CHECK TIME EX] 100 [IMMEDIATE]
                if (a > o.Required * 3)
                {
                    EldirState(o, 2); // T3 [CHECK TIME] Laser_Time -> Slash_End
                }

                return;
            }

            if (a >= ProtoSpinRules.SlashEndMs * 3)
            {
                o.Active = false; // Slash_End [FRAME] 1 -> DESTROY
            }
        }

        // [WHICH] [ALL ENEMY] [CHECK RECT INTERSECTION TO DAMAGEBOX] [RECT INFO] 2000 60 [ANGLE] 90 [POS OFFSET] -1000 0 + [IS DAMAGE ENABLE] 3
        //  -> APPEND HIT (laser.atk): a screen-vertical band 2000 x 60 centred on the object
        void ProtoScreenSlashExJudge(NabelObjective o)
        {
            var c = EldirPx(o.Position);
            float oy = c.y - o.StartHeight, half = ProtoSpinRules.LaserLength * .5f;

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
                        c.x,
                        oy + half,
                        90,
                        1,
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

        // ---------------- normal_slash_ring_effecter (Kind ProtoRingEffecter; display only, no attack info) ----------------
        // ARG 600 2500 500 5 (TrackingOffset = (Inner_Distance, Outer_Distance), Required = Effecter_Time); Hp = the current Effect_Type; Variant =
        //  the Effect_Type used by step i in bits 2i..2i+1 (Hit_Object_0/1/2_00, SCALE PERCENT 163 / 227 / 290 / 353 / 417 for the double
        //  division); Counter = steps made (0..5, every 100 ms from 0); Progress = Effect_Type_Bottom at the start (SpinCrackA 0 / B 1, then
        //  alternating, steps at 0 / 200 -- REPEAT trunc(2.5) = 2); NextActionTick = T1's base. DESTROY > 500.
        // v201: the ARG is a parameter (Infinity_Slash_2 f10: ARG 200 900 500 2 -> Time_Interval = Effecter_Time / Effecter_Num = 250, REPEAT 2;
        //  Spinning_3 keeps 600 2500 500 5 -> 100, REPEAT 5 -- the same numbers as before, so Spinning is unchanged)
        void ProtoRingEffecter(
            int inner = 600,
            int outer = 2500,
            int timeMs = ProtoSpinRules.EffecterTimeMs,
            int num = ProtoSpinRules.EffecterNum)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoRingEffecter, Boss.Position, -1);
            o.StartHeight = ProtoNsZ;
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.TrackingOffset = new Vector2(inner, outer);
            o.Required = timeMs;
            o.MaxHp = num;
            o.Hp = (int)(NextRandom() % 3u);
            o.Progress = (int)(NextRandom() % 2u); // Init: Effect_Type rs(0,1,2), Effect_Type_Bottom rs(0,1)
            o.Counter = 0;
            o.Variant = 0;
            o.NextActionTick = -ProtoEffecterStepU(o); // T1 [CHECK TIME EX] Time_Interval [IMMEDIATE]
            Emit("ProtoRingEffecter", o.Position, o.Id, -1);
        }

        static int ProtoEffecterStepU(NabelObjective o) => o.MaxHp > 0
            ? (int)(o.Required / o.MaxHp) * 3
            : 100 * 3; // Time_Interval = Effecter_Time / Effecter_Num (1/3 ms)
        void UpdateProtoRingEffecter(NabelObjective o)
        {
            int a = ProtoObjAge(o), step = ProtoEffecterStepU(o);

            if (o.Counter < (int)o.MaxHp && a - o.NextActionTick >= step)
            {
                o.NextActionTick += step; // [REPEAT] Effecter_Num
                int used = (int)o.Hp;
                o.Variant |= used << (2 * o.Counter);
                o.Counter++;
                int k = (int)(NextRandom() % 2u), first = used == 0 ? 1 : 0, second = used == 2 ? 1 : 2;
                o.Hp = k == 0 ? first : second;
            } // Update_Num: randomSelectExcept(0, 1, 2 except it)
            if (a > o.Required * 3)
            {
                o.Active = false; // T6 [CHECK TIME] Effecter_Time -> T1 / T2 off, DESTROY
            }
        }

        // ---------------- spinning_hit (Kind ProtoSpinningHit) ----------------
        // OwnerId = the player it follows (FOLLOWING TARGET 1 1 1); age 0 ([LIMIT] 1): APPEND HIT on its move parent (spinning_hit.atk 70);
        //  [FRAME] 1 (100) -> DESTROY.
        void ProtoSpinningHit(PlayerState t)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoSpinningHit, t.Position, t.Id);
            o.State = 0;
            o.Counter = 0;
            o.Direction = ProtoNsFacing;
            o.StartHeight = t.JumpHeight * ProtoSlashRules.HeightPx;
            Emit("ProtoSpinningHit", o.Position, o.Id, t.Id);
        }

        void UpdateProtoSpinningHit(NabelObjective o)
        {
            int a = ProtoObjAge(o);
            var p = ProtoNsPlayerById(o.OwnerId);

            if (p != null)
            {
                o.Position = p.Position;
                o.StartHeight = p.JumpHeight * ProtoSlashRules.HeightPx;
            }

            if (o.Counter == 0)
            {
                o.Counter = 1;

                if (p != null && ProtoNsCanTouch(p, 0))
                {
                    ProtoNsHit(p, ProtoSpinRules.HitObjBonus, ProtoSpObjHit, 0);
                }
            }

            if (a >= ProtoSpinRules.HitObjLifeMs * 3)
            {
                o.Active = false;
            }
        }
    }
}
