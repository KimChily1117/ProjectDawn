#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v202 (2026-11-16): the prototype's (선각자 엘디르, Eldir phase 2) Overload group -- attack 52 (OverLoad_Pre) -> 53 (_0) -> 54 (_1) -> 55 (_2)
    // -> 56 (Overload_Loop) <-> 57 / 58 / 59 (Overload_2_1 / 2_2 / 2_3) -> 61 (Overload_2_End) -> Attack_Off, parry branch attack 88
    // (Overload_Parry). Attack 60 (Overload_2_4) is never called by any trigger (spec 0-1 / 9) and is not built. Server simulation only.
    // Source: Research/prototype-ai-20261115/OVERLOAD-SPEC.md (all numbers below are its tables; act dumps action/464672-464682, 464591 proc,
    // 464595 neutralize, pobj/589440-589460, 592681, objects/4927380 / 49259xx / 52823xx), NORMAL-SLASH-SPEC.md ("NS") / SPINNING-SPEC.md ("SP")
    // ENGINE-Q3-INTERP-ORDER-20261115.md. Normal difficulty ([CHECK RAID SYMBOL] 205 != 1).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 9 (ProtoOlGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, parry cooltime PROC 14-16 and Parrying_On / Off,
    // request-at-end-of-pass action changes (v197).
    // Actions (ProtoNsAction) and the clock SourceAction = 90 + action (group 9 needs 11 actions, so 90..100 -- 100 is Overload_2_End; a client
    //   reading group = SourceAction / 10 must treat 100 as group 9):
    //   0 Attack_On (440)            1 OverLoad_0 (53, f10 1660 -> _1)        2 OverLoad_1 (54, manager left Manager_Start -> _2: 4516.7, below)
    //   3 OverLoad_2 (55, f9 3260)   4 Overload_Parry (88, f9 2060 -> Off)    5 Attack_Off (980)
    //   6 Overload_Loop (56, [CHECK TIME] 1000: first tick past = 1016.7)     7 Overload_2_1 (57, f25 4920)   8 Overload_2_2 (58, f33 5120)
    //   9 Overload_2_3 (59, f54 5420)  10 Overload_2_End (61, f19 5540 -> Off)
    //   Pre (52): Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 53), else Overload 1 = _0 at once. Loop: rs(1,2,3) -> 2_1 / 2_2 / 2_3. Exactly
    //   two 2_x fit in the 12000 ms cast; End = the first boss pass after the cast end that sees an action other than 57-60 (spec 1 / 5-2).
    // _0 (spec 2): ON SET ACTION PROC T1 off; f0 faces the map centre side (x < 785 -> RIGHT) and moves to (785, 340, z 0) ([FRAME] 0 3, ACCEL,
    //   ZPOS ZERO: 0 -> 680); f6 (1240) CIRCLE 900 warning (5000 + 200, client); f10 (1660) -> _1.
    // _1 (spec 3): ON SET ACTION overload_arcmanager at (785, 340, 0); T1 [CHECK TIME] 500: a manager out of Manager_Start -> overload_electricshock
    //   at the boss's feet (z 0) + -> _2. The manager leaves Manager_Start past 4000 (its T2) -- Q13 (same-tick object order) is unconfirmed: the
    //   framework updates the boss before its passives (UpdateProtoNormalSlash), so the boss's 4016.7 check still sees Manager_Start and the
    //   switch comes at the 4516.7 check (spec [미확인 1]: 4000 or 4500).
    // _2 (spec 4): f0 CREATE PASSIVEOBJECT CIRCLE 15 x overload_arcsphere (Q3 engine formula: A_i = trunc(i / 15 x 360) + 0, x = cx + trunc(490 cos A),
    //   y = cy + trunc(490 x 0.29 x sin A), z 50, centre = the boss) and overload_shockfield at the boss; f9 (3260) TARGET CASTING 12000 (on the
    //   boss; not started when a cast already runs) + -> Loop. The cast survives every action change (Q1); when 12000 ms have passed its NEXT
    //   BEHAVIOR 2 runs from the stored OverLoad_2 context = B2 SET TRIGGER ENABLE EX PROC 1 ON (Q2: written at once). The engine only sends a
    //   request packet (0x2e/2) whose RECEIVER IS UNCONFIRMED -- modelled as running B2 on the tick the time is reached, before the boss's pass.
    //   neutralize.act f0 B0 [TARGET CASTING CANCEL] cancels the cast (source data); boss death / leaving the simulation too.
    // PROC T1 (spec 5-2, proc.act 000275): while on, every pass: [WHICH ME] [NOT] [IS ATTACK ACTION OR] 57 58 59 60 (Q12: .mob 0-based attack
    //   index = 2_1 / 2_2 / 2_3 / 2_4) -> SET TRIGGER ENABLE 1 OFF + SET GROUP ACTION Overload 9 (End). PROC cadence is unconfirmed (Q2): it runs
    //   in the existing proc framework, every tick before the boss's pass (as PROC 14-16), so the End request is applied before that pass
    //   (the End starts its frame 0 on that tick). The project's neutralize / main are not source actions: the check waits while they run.
    //   Reading (data consequence, spec 5-2 참고 / [미확인 18]): if T1 is on while no Overload action runs (only possible when a neutralize cut
    //   the group after the cast ended), the End is started from whatever runs (any other group is cut).
    // Loop (spec 5-1): ON SET ACTION T1 on (its base = the action's first pass); past 1000 -> rs(1,2,3).
    // 2_1 (spec 6): f0 GET TARGET RANDOM 1 (living players) -> SAVE TARGET, o:Overload_TargetAngle A = getAngle(boss, t, 1), SET DIRECTION TO
    //   CHECKUP (+ three ARC warnings, client); no living player: the trigger fails, A keeps its value (.mob create var 0). f3 (700) / f10 (2240)
    //   / f15 (3200): three overload_electricwave each, ARG (A, A+120, A+240) / (A+60, A+180, A+300) / (A, A+120, A+240) 60 100 200 1500, FIX
    //   DIRECTION RIGHT. f21 (4240): rs(6,7) -> two scrren_slash_thin (Target_ID = the boss: Rotate = getAngle(o, boss x, boss y - 60, 1)) at
    //   (0, 580) / (1570, 580) or (0, boss y) / (785, 480), Loop_Time 1500. f25 (4920) -> Loop.
    // 2_2 (spec 7): f3-f22 (1200-2740) ANI ATTACK CIRCLE -245 -72 0 490 145 200, [ATTACKRECT] RESET at 1200 / 1700 / 2200 / 2700 -- its .mob attack
    //   info is EMPTY (Q7 -> default attack info, ENGINE-Q4): the shape and timing are built, contacts only (event ProtoOlSpinTouch), NO DAMAGE
    //   behind ProtoOlEmptyInfoHitsDamage.
    //   [FRAME SET] 6 9 12 15 18 21 (Q6: once per listed frame): pulse_bullet POS rr(-60,60) 0 rr(80,120) ARG rr(-200,200) rr(-60,60) rr(150,200)
    //   3000 -> 6 bullets; f23 (2740) ring_slash S 60 at the boss (POS 0 0 60); f27 (2980) pulse_bullet_converter ARG 100 1 1000; f33 -> Loop.
    // 2_3 (spec 8): f5 (540) T1 on: [CHECK TIME EX] 1000 [REPEAT] 3 [IMMEDIATE] + [WHICH PLAYER] INCLUDE DEAD (Q11: dead players are candidates)
    //   + GET TARGET RANDOM 2 -> tracking overload_attack at each (FOLLOWING TARGET 1 1 0, ARG 1500 1000); then T4 screen_slash_ex at the boss
    //   (POS 0 1 30, ARG rr(0,360) 0 3000 1500, the boss's direction); f46 (3800) T1 off; f54 (5420) -> Loop.
    // End (spec 10): f0 shockfield -> ShockField_End; Parrying_On / Off; f1 (1000) arc_manager -> Manager_ArcLast (every sphere -> ArcSphere_End);
    //   f4 (1340) checker when Parrying_Attack == 1 (CHECK FRAME 8 = 3520); f5 (3340) normal_slash_ring_effecter ARG 300 1200 500 3;
    //   f6 (3400) ring_slash S 140; [FRAME SET] 5 6 7 8 9 (3340 / 3400 / 3460 / 3520 / 3580): [ATTACKRECT] RESET and the outer ring
    //   (IS IN SIMPLE WARNING CIRCLE AREA 1200 / 600) -> overload_endattack on each found enemy = an immediate APPEND HIT (overload_end 120);
    //   ANI f5-f8 ATTACK CIRCLE -295 -85 0 590 170 300 (Overload_End 108, GuardCue 2 while Parrying_Attack == 1) -> up to 4 inner hits, 5 ring
    //   hits; f19 (5540) -> Attack_Off.
    // Overload_Parry (spec 11): the boss faces the parrying player (End CK B14); f0 back 250 ACCEL [FRAME] 0 5 STOP MOVE UNABLE POS (no ZPOS
    //   ZERO) and NEUTRALIZE SHIELD GAUGE CHANGE % -10 (= Boss.Stagger + 10, as NS); T5 [CHECK TIME EX] 100 [IMMEDIATE] every ring_slash not in
    //   Ring_End -> Ring_End; f9 (2060) -> Attack_Off.
    // Parry (user decision "existing guard / parry rules", as NS / v195-v201): only End is parry type; with Parrying_Attack == 1 the inner ANI
    //   hits are violet, one parried by the existing guard branch (RaidSimulation.cs DamagePlayer -> ProtoOlParried) -> Overload_Parry at once.
    //   The ring endattack hits are passive-object hits (red, as Infinity_Slash's spinning_hit). QA forced parry '52p' at CHECK FRAME 8 (3520).
    // Passive objects (EldirObjects, kinds ProtoOl*, all on neutralize.act's [IS INDEX] list -> the neutralize destroys them):
    //   overload_arcmanager (ProtoOlManager), overload_attack (ProtoOlAttack: fixed from the manager / tracking from 2_3), overload_electricshock
    //   (ProtoOlShock), overload_arcsphere (ProtoOlSphere), overload_shockfield (ProtoOlField), overload_electricwave (ProtoOlWave); existing:
    //   scrren_slash_thin (ProtoScreenSlash Progress 1, OwnerId -1 = the boss), screen_slash_ex (ProtoScreenSlashEx, Progress 0, rotated ->
    //   UpdateProtoIsSlashEx), ring_slash, pulse_bullet, pulse_bullet_converter, normal_slash_ring_effecter. Display-only and NOT made as
    //   objects (the client draws them from their owner): overload_tracker (the sphere's drone, 8-direction ANI towards the boss),
    //   overload_fieldmask (the field's shader ring), overload_endattack (DESTROYed on its first pass after its one APPEND HIT -- the hit is
    //   applied directly, it never shows in a snapshot).
    // Engine-confirmed and used (answers given with the task): Q1 TARGET CASTING (above), Q2 SET TRIGGER ENABLE EX PROC, Q3 CIRCLE placement,
    //   Q4 IS IN SIMPLE WARNING ARC AREA (ProtoOverloadRules.InArc), Q5 [ZPOS] <= n = the candidate's own height, Q6 [FRAME SET] once per listed
    //   frame, Q9 revolution (ELLIPSE_RATE x 0.01 = 0.29, ZERO TO RPM 1000 = linear 0 -> RPM, CHANGE REVOLUTION RPM = immediate on the action's
    //   owner, CHANGE RADIUS 1 b c d = linear after d), Q10 (partial) IS SAME SUMMON MASTER -- read as true for the boss's manager and spheres
    //   (both SET TOP PARENT children of the boss), Q11 INCLUDE DEAD, Q12 IS ATTACK ACTION OR n = .mob index; neutralize.act f0 TARGET CASTING
    //   CANCEL (data); ENGINE-Q2-ACTION-HIT 6-2: a passive's SET CUSTOM ACTION does not clear its hit record (the spheres' End keeps the Loop's).
    //      attack info in that attack's slot (not the previous action's); a passive whose attack-info file is missing (Q8, electricshock's
    //      `Attackinfo/Exp.atk`) keeps a default attack info too (no substitution -- overload_shock.atk is NOT used). The hit check and the hit
    //      ProtoOlSpinTouch / ProtoOlShockTouch, the per-target record kept as for a hit) with NO damage zone.
    // OPEN / UNCONFIRMED (kept marked; nothing here is a chosen value):
    //   Q7 / Q8 the numbers / reaction such a default-info hit produces are unconfirmed -> ProtoOlEmptyInfoHitsDamage = false and
    //      ProtoOlShockDamage = false (keep OFF; ProtoOlEmptyInfoBonus / ProtoOlShockBonus stay NaN until a result names real values).
    //   Q13 same-tick boss / passive order (framework order, above: _1 = 4516.7 ms); the TARGET CASTING packet receiver (above); PROC cadence.
    //   spec [미확인 14] the boss's direction rules for created objects (framework: a passive faces its creator unless FIX DIRECTION / a CK
    //   target); [미확인 16] the spheres' End re-hit (kept record, ENGINE-Q2-ACTION-HIT 6-2 partial); [미확인 17] down targets and IS DAMAGE
    //   ENABLE 3 (framework: ProtoNsCanTouch); [미확인 19] rs = uniform pick; rr(a, b) inclusive (framework convention, NS[미확인 18] --
    //   ENGINE-Q-TRIGGER 8 hints an exclusive upper end, not applied framework-wide); a POS / ARG value is used as computed (no truncation);
    //   the revolution starts moving on the tick after its registration; the orbit z (60 + centre z) is set from that tick.
    // Not built: hard difficulty; Overload_2_4 (60); Manager_ArcActive / ArcSphere_Active / Active_End (never called); sounds, voices, SHAKING,
    //   FLASH SCREEN, ANI effects, SIMPLE WARNINGs, SIMPLE WARNING AREA GENERATOR, the casting bar drawing (the client draws them from the state
    //   below); bleeding / push / lift / down reactions (the framework models damage only); [CHARACTER PARRYING ADD COUNT].
    // Synced state for the client (zones + EldirObjects; RaidSimulation fields are not on live clients):
    //   * clock zone ProtoNsClock: SourceAction 90 + action, Facing, Offset = (boss z px, Parrying_Attack), TargetId = 2_1's saved target (else
    //     the last one, -1 at the group start), InnerRadius = the TARGET CASTING time left in ms (0 = none), RotationDegrees =
    //     o:Overload_TargetAngle (deg, 2_1's A).
    //   * hit zones (Zone SourceAction = 90 + action while the group runs): ProtoOlAttackHit (overload_attack 180), ProtoOlSphereHit (electric 30,
    //     [none]), ProtoOlFieldHit (electricfield 60, [none]), ProtoOlWaveHit (wave 108), ProtoOlEndHit (Overload_End 108, GuardCue 2 when violet),
    //     ProtoOlEndRingHit (overload_end 120), ProtoOlShockHit / ProtoOlSpinHit (only when their switch is on); shared ProtoNsScreenHit (108),
    //     ProtoSpLaserHit (45), ProtoNsRingLoopHit (25) / ProtoNsRingExpHit (150), ProtoNsBulletHit (80).
    //   * events: see ProtoOl* Emit calls (value / target documented at each; every target is -1 or a player slot).
    public static class ProtoOverloadRules
    {
        public const int Step0Ms = 1660,
            Step1Ms = 4517,
            Step2Ms = 3260,
            LoopMs = 1017,
            Step21Ms = 4920,
            Step22Ms = 5120,
            Step23Ms = 5420,
            EndMs = 5540,
            ParryMs = 2060;
        public const int Step1CheckMs = 500, LoopCheckMs = 1000; // _1 T1 / Loop T1 [CHECK TIME]
        public const float CentreX = 785, CentreY = 340;
        public const int DashMs = 680, WarnAtMs = 1240, WarnSize = 900; // _0
        public const int CastAtMs = 3260, CastMs = 12000; // _2 f9 TARGET CASTING
                                                          // overload_arcsphere
        public const int SphereCount = 15, SphereDistance = 490, SphereStartZ = 50, SphereStartMs = 720, SphereResetMs = 500, SphereEndMs = 2300;
        public const float SphereYRate = 0.28999999165534973f, SphereEllipse = 0.29f, SphereOrbitZ = 60, SphereBonus = 30;
        public const int SphereRpm = -2, SphereEndRpm = -20, SphereZeroToRpmMs = 1000, SphereRadiusDelayMs = 300, SphereRadiusMs = 2000;
        public const float SphereEndRadius = 50;
        public static readonly float[] Sphere = { -30, -10, -30, 60, 20, 60 }; // ArcSphere_Loop_00 [ATTACK SPHERE] every frame
                                                                               // overload_arcmanager
        public const int ManagerEveryMs = 100, ManagerStartMs = 4000, ManagerArcs = 6, ManagerDistLo = 540, ManagerDistHi = 740;
        public const double ManagerEllipticity = 0.25;
        // overload_attack
        public const int AttackWarnMs = 2000, AttackFollowMs = 1000, TrackWarnMs = 1500, TrackFollowMs = 1000, AttackJudgeMs = 126, AttackEndMs = 702;
        public const float AttackBonus = 180;
        public static readonly float[] AttackCircle = { -145, -40, 0, 290, 80, 350 };
        // overload_electricshock
        public const int ShockJudgeMs = 280, ShockEndMs = 1730;
        public static readonly float[] ShockCircle =
        {
            -390,
            -110,
            0,
            780,
            220,
            500
        };
        // overload_shockfield
        public const int FieldWarnMs = 1200, FieldStartMs = 420, FieldEveryMs = 100, FieldEndMs = 480, FieldSafe = 500, FieldMaxZ = 30;
        public const float FieldBonus = 60;
        // overload_electricwave (2_1 ARG: Range 60, Speed_Interval 100, Size_Interval 200, ArcRing_Max 1500; Move_Time 1000)
        public const int WaveRange = 60, WaveEveryMs = 100, WaveSizeStep = 200, WaveMax = 1500, WaveLifeMs = 1000, WaveMaxZ = 50;
        public const float WaveBonus = 108;
        public static readonly int[] WaveAtMs = { 700, 2240, 3200 }, WaveAdd = { 0, 60, 0 }, ArcWarnAtMs = { 0, 1540, 2500 };
        public const int LineAtMs = 4240, LineLoopMs = 1500, LineAimY = 60;
        public const float LineLowY = 580, LineMidX = 785, LineMidY = 480, LineRightX = 1570;
        // 2_2
        public static readonly float[] SpinCircle = { -245, -72, 0, 490, 145, 200 };
        public const int SpinFromMs = 1200,
            SpinToMs = 2740,
            Ring22Ms = 2740,
            Ring22Scale = 60,
            ConverterAtMs = 2980,
            ConverterEveryMs = 100,
            ConverterNum = 1,
            ConverterCastMs = 1000;
        public static readonly int[] SpinResetMs = { 1200, 1700, 2200, 2700 }, BulletAtMs = { 1380, 1620, 1860, 2100, 2340, 2580 };
        // 2_3
        public const int TrackOnMs = 540,
            TrackEveryMs = 1000,
            TrackRepeat = 3,
            TrackPick = 2,
            TrackOffMs = 3800,
            LaserAtMs = 540,
            LaserTimeMs = 3000,
            LaserWarnMs = 1500;
        public const float LaserZ = 30, LaserOffY = 1;
        // End
        public const int EndWarnAtMs = 1000,
            ArcLastAtMs = 1000,
            CheckerSetMs = 1340,
            CheckerMs = 3520,
            EffecterAtMs = 3340,
            EndRingAtMs = 3400,
            EndRingScale = 140,
            EndShapeFromMs = 3340,
            EndShapeToMs = 3580;
        public static readonly int[] EndFrameSetMs = { 3340, 3400, 3460, 3520, 3580 }; // [FRAME SET] 5 6 7 8 9 starts
        public static readonly float[] EndCircle = { -295, -85, 0, 590, 170, 300 };
        public const float EndBonus = 108, RingDiameter = 1200, RingInner = 600, RingBonus = 120;
        public const int EffInner = 300, EffOuter = 1200, EffTimeMs = 500, EffNum = 3;
        // Overload_Parry
        public const float ParryBack = -250;
        public const int ParryBackMs = 540, ParryRingEveryMs = 100;

        // [IS IN SIMPLE WARNING ARC AREA] (ENGINE-Q2-MOVE-GEOM 4, engine-confirmed): centre (cx, cy), d = the [DISTANCE] metric, phi = the
        //  depth-corrected angle -atan2((ty - cy) x 3.448276, tx - cx) x 57.2958 (screen up +); S = ARC ANGLE mod 360, Q = ROTATE ANGLE mod 360,
        //  theta = right ? Q : 180 - Q, start = theta - S / 2; kept when INNER / 2 <= d <= DIAMETER / 2 and 0 <= fmod(phi - start, 360) (+360) <= S.
        public static bool InArc(int cx, int cy, int tx, int ty, float diameter, float inner, double arcAngle, double rotate, bool right)
        {
            int d = EldirSprayRules.Distance(new Vector2(cx, cy), new Vector2(tx, ty));

            if (d < inner * .5f || d > diameter * .5f)
            {
                return false;
            }

            double S = arcAngle % 360;

            if (S < 0)
            {
                S += 360;
            }

            double Q = rotate % 360;

            if (Q < 0)
            {
                Q += 360;
            }

            double theta = right ? Q : 180 - Q, start = theta - S / 2;
            double phi = -Math.Atan2((ty - cy) * 3.448276, tx - cx) * 57.2958;
            double rel = (phi - start) % 360;

            if (rel < 0)
            {
                rel += 360;
            }

            return rel >= 0 && rel <= S;
        }
    }

    public partial class RaidSimulation
    {
        public const int ProtoOlGroup = 9,
            ProtoOl0 = 1,
            ProtoOl1 = 2,
            ProtoOl2 = 3,
            ProtoOlLoop = 6,
            ProtoOl21 = 7,
            ProtoOl22 = 8,
            ProtoOl23 = 9,
            ProtoOlEnd = 10;
        public const string ProtoOlAttackHit = "ProtoOlAttackHit",
            ProtoOlSphereHit = "ProtoOlSphereHit",
            ProtoOlFieldHit = "ProtoOlFieldHit",
            ProtoOlWaveHit = "ProtoOlWaveHit",
         ProtoOlEndHit = "ProtoOlEndHit",
            ProtoOlEndRingHit = "ProtoOlEndRingHit",
            ProtoOlShockHit = "ProtoOlShockHit",
            ProtoOlSpinHit = "ProtoOlSpinHit";
        // ---- the two default-attack-info hits (ENGINE-Q4-ATTACKINFO-20261115.md: contact yes, "has damage" false; keep OFF -- see the header) ----
        // Q7: Overload_2_2's ANI [ATTACK CIRCLE] f3-f22 -- .mob attack 58 has an empty attack info name and no default [attack info].
        public static readonly bool ProtoOlEmptyInfoHitsDamage = false;
        public static readonly float ProtoOlEmptyInfoBonus = float.NaN;
        public static readonly bool ProtoOlShockDamage = false;
        public static readonly float ProtoOlShockBonus = float.NaN;
        // state (checkpointed): the TARGET CASTING end (absolute 1/3 ms = tick x 50, -1 = none), proc PROC T1 (0 / 1), o:Overload_TargetAngle (deg)
        public int ProtoOlCastEnd = -1, ProtoOlProcT1;
        public float ProtoOlAngle;

        void ResetProtoOl()
        {
            ProtoOlCastEnd = -1;
            ProtoOlProcT1 = 0;
            ProtoOlAngle = 0;
        }
        float ProtoOlCastLeftMs => ProtoOlCastEnd >= 0 ? Math.Max(0, ProtoOlCastEnd - TickIndex * 50) / 3f : 0f;

        int ProtoOlLengthMs(int action) => action == ProtoOl0 ? ProtoOverloadRules.Step0Ms : action == ProtoOl1 ? ProtoOverloadRules.Step1Ms : action == ProtoOl2 ? ProtoOverloadRules.Step2Ms
         : action == ProtoOlLoop ? ProtoOverloadRules.LoopMs : action == ProtoOl21 ? ProtoOverloadRules.Step21Ms : action == ProtoOl22 ? ProtoOverloadRules.Step22Ms
         : action == ProtoOl23 ? ProtoOverloadRules.Step23Ms : action == ProtoOlEnd ? ProtoOverloadRules.EndMs : ProtoOverloadRules.ParryMs;

        void ProtoOlBegin()
        {
            ProtoNsGroup = ProtoOlGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 오버로드";
            Emit("ProtoOverload", Boss.Position, ProtoOlGroup, -1); // value 9
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoOl0); // Pre T0: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 53), else Overload 1 = _0
        }

        void ProtoOlSetProcT1(int on)
        {
            if (ProtoOlProcT1 != on)
            {
                ProtoOlProcT1 = on;
                Emit("ProtoOlProc", Boss.Position, on, -1);
            }
        } // value 1 on / 0 off
          // the clock's group-9 values (called from ProtoNsRun's clock update)
        void ProtoOlClock(AttackZone c)
        {
            c.InnerRadius = ProtoOlCastLeftMs;
            c.RotationDegrees = ProtoOlAngle;
        }

        // TARGET CASTING end + proc PROC T1, every tick before the boss's pass (see the header)
        void UpdateProtoOlProc()
        {
            if (ProtoOlCastEnd >= 0 && TickIndex * 50 >= ProtoOlCastEnd)
            {
                ProtoOlCastEnd = -1;
                Emit("ProtoOlCastEnd", Boss.Position, 0, -1);
                ProtoOlSetProcT1(1);
            } // NEXT BEHAVIOR 2 -> B2
            if (ProtoOlProcT1 != 1 || Boss.StaggerTime > 0 || NabelMechanicKind >= 0 || NabelMechanicVulnerable)
            {
                return;
            }

            if (ProtoNsGroup == ProtoOlGroup && ProtoNsAction >= ProtoOl21 && ProtoNsAction <= ProtoOl23)
            {
                return; // IS ATTACK ACTION OR 57 58 59 60 (60 never runs)
            }

            ProtoOlSetProcT1(0); // B1: SET TRIGGER ENABLE 1 OFF
            if (ProtoNsGroup != ProtoOlGroup)
            { // reading (header): the End replaces whatever runs
                if (ProtoNsGroup >= 0)
                {
                    ProtoNsEnd();
                }

                ProtoNsGroup = ProtoOlGroup;
                Boss.PatternName = "선각자 엘디르 · 오버로드";
                Emit("ProtoOverload", Boss.Position, ProtoOlGroup, -1);
            }

            ProtoNsEnter(ProtoOlEnd); // SET GROUP ACTION Overload 9
        }

        // the group's triggers between (from, now] (1/3 ms), in trigger order; action changes are requests applied after the pass (v197)
        bool ProtoOlEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now; // [FRAME] n: the first tick whose ANI time reaches the frame's start
            bool Past(int ms) => from <= ms * 3
                && ms * 3 < now; // [CHECK TIME] N with the base at the action's start: the first tick past N
            int a = ProtoNsAction;

            if (a == ProtoNsParry)
            {
                if (F(0))
                {
                    ProtoMoveSelf(
                        ProtoOverloadRules.ParryBack,
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        false,
                        0,
                        ProtoOverloadRules.ParryBackMs); // T0 B0 [FRAME] 0 5 OFFSET -250 ACCEL STOP MOVE UNABLE POS
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f); // T2 B2 [NEUTRALIZE SHIELD GAUGE CHANGE] % -10
                    }

                    Emit("ProtoOlParryBranch", Boss.Position, ProtoOlGroup, -1);
                }

                if (SpReach(
                    from,
                    now,
                    ProtoOverloadRules.ParryRingEveryMs * 3)) // T5 [CHECK TIME EX] 100 [IMMEDIATE]: ring_slash not in Ring_End (etc 2) -> SET CUSTOM ACTION 2
                {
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

                if (F(ProtoOverloadRules.ParryMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T1 f9 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                return false;
            }

            if (a == ProtoOl0)
            {
                if (F(0))
                {
                    ProtoOlSetProcT1(0); // T5 ON SET ACTION B8: SET TRIGGER ENABLE EX [ACTION] PROC [INDEX] 1 [STATE] OFF
                    var b = EldirPx(Boss.Position);
                    ProtoNsFacing = b.x < ProtoOverloadRules.CentreX
                        ? 1
                        : -1; // T0 f0: Update_Angle_Right + SET DIRECTION RIGHT / _Left + LEFT
                    double dash = ProtoDrilRules.GetAngle(
                        (int)b.x,
                        (int)b.y,
                        (int)ProtoOverloadRules.CentreX,
                        (int)ProtoOverloadRules.CentreY,
                        ProtoNsFacing); // Dash_Angle (Boost_00 ROTATE)
                    ProtoMoveTo(
                        new Vector2(ProtoOverloadRules.CentreX, ProtoOverloadRules.CentreY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50,
                        ProtoOverloadRules.DashMs * 3,
                        -1); // B2 [FRAME] 0 3 DEST POS ACCEL ZPOS ZERO
                    Emit("ProtoOlDash", Boss.Position, (float)dash, -1); // value = Dash_Angle (deg)
                }

                if (F(ProtoOverloadRules.WarnAtMs))
                {
                    Emit("ProtoOlWarn", Boss.Position, ProtoOverloadRules.WarnSize, -1); // T3 f6 CIRCLE 900, 5000 + 200 (client)
                }

                if (F(ProtoOverloadRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoOl1); // T4 f10 SET GROUP ACTION Overload 2
                }

                return false;
            }

            if (a == ProtoOl1)
            {
                if (F(0))
                {
                    ProtoOlManagerSpawn(); // T0 ON SET ACTION B0
                }

                if (SpPast(from, now, ProtoOverloadRules.Step1CheckMs * 3))
                { // T1 [CHECK TIME] 500 + [WHICH PASSIVE] IS INDEX 109129134 [NOT] IS BASIC ACTION -> ME B1
                    bool left = false;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoOlManager && o.State != 0)
                        {
                            left = true;
                            break;
                        }
                    }

                    if (left)
                    {
                        ProtoOlShockSpawn();
                        ProtoNsRequest(ProtoOl2);
                    } // overload_electricshock + SET GROUP ACTION Overload 3
                }

                return false;
            }

            if (a == ProtoOl2)
            {
                if (F(0))
                {
                    ProtoOlSpheres();
                    ProtoOlFieldSpawn();
                } // T0 f0 B0
                if (F(ProtoOverloadRules.CastAtMs))
                { // T1 f9 B1: TARGET CASTING 12000 NEXT BEHAVIOR 2, then SET GROUP ACTION Overload 4
                    if (ProtoOlCastEnd < 0)
                    {
                        ProtoOlCastEnd = TickIndex * 50 + ProtoOverloadRules.CastMs * 3;
                        Emit("ProtoOlCast", Boss.Position, ProtoOverloadRules.CastMs, -1);
                    } // value = TIME ms
                    ProtoNsRequest(ProtoOlLoop);
                }

                return false; // T2 f1: Overload_Loop effects off, Overload_End effects on (client)
            }

            if (a == ProtoOlLoop)
            {
                if (Past(ProtoOverloadRules.LoopCheckMs))
                {
                    int r = (int)(NextRandom() % 3u);
                    ProtoNsRequest(ProtoOl21 + r);
                } // T1 [CHECK TIME] 1000 -> rs(1, 2, 3) -> Overload 5 / 6 / 7
                return false; // T0 ON SET ACTION: T1 on (its base = this action's first pass)
            }

            if (a == ProtoOl21)
            {
                if (F(0))
                { // T0 f0: GET TARGET RANDOM 1 -> SAVE TARGET OBJECT 0, Init_Angle, CK B0 SET DIRECTION TO CHECKUP + ARC warnings
                    var t = ProtoNsRandomPlayer();

                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        var b = EldirPx(Boss.Position);
                        var q = EldirPx(t.Position);
                        ProtoOlAngle = (float)ProtoDrilRules.GetAngle((int)b.x, (int)b.y, (int)q.x, (int)q.y, 1);
                        ProtoNsFace(t.Position);
                    }
                }

                for (int k = 0; k < 3; k++)
                {
                    if (F(ProtoOverloadRules.ArcWarnAtMs[k]) && (k > 0 || ProtoNsTarget >= 0))
                    {
                        Emit(
                            "ProtoOlArcWarn",
                            Boss.Position,
                            ProtoOlAngle + (k == 1 ? 60 : 0),
                            -1); // value = the first ARC's ROTATE (the other two +120 / +240)
                    }

                    if (F(ProtoOverloadRules.WaveAtMs[k]))
                    {
                        for (int w = 0; w < 3; w++)
                        {
                            ProtoOlWaveSpawn(ProtoOlAngle + ProtoOverloadRules.WaveAdd[k] + 120 * w); // T1 / T3 / T5
                        }
                    }
                }

                if (F(ProtoOverloadRules.LineAtMs))
                { // T7 f21 rs(6, 7) -> B6 / B7
                    var b = EldirPx(Boss.Position);

                    if (NextRandom() % 2u == 0)
                    {
                        ProtoOlLine(0, ProtoOverloadRules.LineLowY);
                        ProtoOlLine(ProtoOverloadRules.LineRightX, ProtoOverloadRules.LineLowY);
                    }
                    else
                    {
                        ProtoOlLine(0, (int)b.y);
                        ProtoOlLine(ProtoOverloadRules.LineMidX, ProtoOverloadRules.LineMidY);
                    }
                }

                if (F(ProtoOverloadRules.Step21Ms))
                {
                    ProtoNsRequest(ProtoOlLoop); // T12 f25 SET GROUP ACTION Overload 4
                }

                return false;
            }

            if (a == ProtoOl22)
            {
                if (F(0))
                {
                    Emit("ProtoOlSpinWarn", Boss.Position, 500, -1); // B0 CIRCLE 500, 1200 + 1540 (client)
                }

                foreach (int ms in ProtoOverloadRules.SpinResetMs)
                {
                    if (F(ms))
                    {
                        ProtoNsHits = 0; // T1 turns T2 on at f3; T2 [CHECK TIME EX] 500 [IMMEDIATE] -> [ATTACKRECT] RESET
                    }
                }

                if (F(ProtoOverloadRules.Ring22Ms))
                {
                    ProtoRing(0, ProtoOverloadRules.Ring22Scale); // T3 f23 B3 (T2 off)
                }

                if (F(ProtoOverloadRules.ConverterAtMs))
                {
                    ProtoConverter(
                        ProtoOverloadRules.ConverterEveryMs,
                        ProtoOverloadRules.ConverterNum,
                        ProtoOverloadRules.ConverterCastMs); // T5 f27
                }

                foreach (int ms in ProtoOverloadRules.BulletAtMs)
                {
                    if (F(ms))
                    {
                        ProtoBullet(
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            ProtoNsRr(-200, 200),
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(150, 200),
                            3000); // T6 [FRAME SET]
                    }
                }

                if (F(ProtoOverloadRules.Step22Ms))
                {
                    ProtoNsRequest(ProtoOlLoop); // T4 f33
                }

                return false;
            }

            if (a == ProtoOl23)
            {
                if (F(ProtoOverloadRules.TrackOnMs))
                {
                    ProtoNsRepOn = 1;
                    ProtoNsCount = 0;
                    ProtoNsBase = now - ProtoOverloadRules.TrackEveryMs * 3;
                } // T0 f5 B0: T1 on
                if (ProtoNsRepOn == 1
                    && ProtoNsCount < ProtoOverloadRules.TrackRepeat
                    && now - ProtoNsBase >= ProtoOverloadRules.TrackEveryMs * 3)
                {
                    ProtoNsBase += ProtoOverloadRules.TrackEveryMs * 3;
                    ProtoNsCount++;
                    ProtoOlTrackStrikes();
                } // T1
                if (F(ProtoOverloadRules.LaserAtMs))
                {
                    ProtoOlLaser(); // T4 f5
                }

                if (F(ProtoOverloadRules.TrackOffMs))
                {
                    ProtoNsRepOn = 0; // T2 f46: T1 off
                }

                if (F(ProtoOverloadRules.Step23Ms))
                {
                    ProtoNsRequest(ProtoOlLoop); // T3 f54
                }

                return false;
            }

            if (a == ProtoOlEnd)
            {
                if (F(0))
                {
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoOlField && o.State != 3)
                        {
                            EldirState(o, 3);
                            Emit("ProtoOlFieldEnd", o.Position, o.Id, -1);
                        }
                    } // T5 -> CK B6 SET CUSTOM ACTION 2
                    ProtoNsParryDecision(); // T13: Parrying_On / Off
                }

                if (F(ProtoOverloadRules.EndWarnAtMs))
                {
                    Emit(
                        "ProtoOlEndWarn",
                        Boss.Position,
                        ProtoParrying,
                        -1); // T0: RING 1200/600 + violet CIRCLE 600 (1) / CIRCLE 1200 (0), 2340 + 200 (client)
                }

                if (F(ProtoOverloadRules.ArcLastAtMs)) // T6 -> CK B7 SET CUSTOM ACTION 2 = Manager_ArcLast
                {
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoOlManager && o.State != 2)
                        {
                            EldirState(o, 2);
                            o.Progress = 0;
                            Emit("ProtoOlArcLast", o.Position, o.Id, -1);
                        }
                    }
                }

                if (F(ProtoOverloadRules.CheckerSetMs) && ProtoParrying == 1)
                {
                    Emit("ProtoOlChecker", Boss.Position, ProtoOverloadRules.CheckerMs, -1); // T9 B10 (checker: existing guard rules)
                }

                if (F(ProtoOverloadRules.EffecterAtMs))
                {
                    ProtoRingEffecter(
                        ProtoOverloadRules.EffInner,
                        ProtoOverloadRules.EffOuter,
                        ProtoOverloadRules.EffTimeMs,
                        ProtoOverloadRules.EffNum); // T1 f5 B2
                }

                if (F(ProtoOverloadRules.EndRingAtMs))
                {
                    ProtoRing(0, ProtoOverloadRules.EndRingScale); // T2 f6 B3
                }

                foreach (int ms in ProtoOverloadRules.EndFrameSetMs)
                {
                    if (F(ms))
                    {
                        ProtoNsHits = 0; // T8 [FRAME SET] 5 6 7 8 9 -> [ATTACKRECT] RESET
                    }
                }

                if (F(ProtoOverloadRules.EndMs))
                {
                    ProtoNsRequest(ProtoNsOff); // T7 f19
                }

                foreach (int ms in ProtoOverloadRules.EndFrameSetMs)
                {
                    if (F(ms))
                    {
                        ProtoOlEndRing(); // T12 [FRAME SET] 5 6 7 8 9 -> CK B13 overload_endattack
                    }
                }

                return false;
            }

            return false;
        }

        // the ANI attack shapes of the current frame (after the pass)
        void ProtoOlShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            if (ProtoNsAction == ProtoOl22 && In(ProtoOverloadRules.SpinFromMs, ProtoOverloadRules.SpinToMs))
            {
                ProtoOlSpinShape();
            }
            else if (ProtoNsAction == ProtoOlEnd && In(ProtoOverloadRules.EndShapeFromMs, ProtoOverloadRules.EndShapeToMs))
            {
                ProtoNsBossShape(1, ProtoOverloadRules.EndCircle, ProtoOverloadRules.EndBonus, ProtoOlEndHit, ProtoParrying == 1 ? 2 : 0);
            }
        }

        // 2_2's spin (Q7, ENGINE-Q4: default attack info -- contact, "has damage" false): touched players are recorded per RESET window; damage only with ProtoOlEmptyInfoHitsDamage (event ProtoOlSpinTouch,
        //  target = the player, otherwise)
        void ProtoOlSpinShape()
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0) || (ProtoNsHits & (1 << p.Id)) != 0)
                {
                    continue;
                }

                if (!ProtoNsTouch(p, 1, ProtoOverloadRules.SpinCircle, b.x, b.y, ProtoNsZ, ProtoNsFacing))
                {
                    continue;
                }

                ProtoNsHits |= 1 << p.Id;

                if (ProtoOlEmptyInfoHitsDamage && !float.IsNaN(ProtoOlEmptyInfoBonus))
                {
                    ProtoNsHit(p, ProtoOlEmptyInfoBonus, ProtoOlSpinHit, 0);
                }
                else
                {
                    Emit("ProtoOlSpinTouch", p.Position, 0, p.Id);
                }
            }
        }

        // End T12: [WHICH ENEMY] [IS IN SIMPLE WARNING CIRCLE AREA] POS PARENT 0 0 0 DIAMETER 1200 INNER 600 [IS DAMAGE ENABLE] 3 -> overload_endattack
        //  (FOLLOWING TARGET 1 1 1) on each: its LIMIT 1 APPEND HIT AT DAMAGER POS (overload_end 120) + DESTROY on its first pass
        void ProtoOlEndRing()
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(
                    EldirSprayRules.Distance(b, EldirPx(p.Position)),
                    ProtoOverloadRules.RingDiameter,
                    ProtoOverloadRules.RingInner))
                {
                    ProtoNsHit(p, ProtoOverloadRules.RingBonus, ProtoOlEndRingHit, 0);
                }
            }
        }

        // ON CHARACTER PARRYING SUCCESS with a perfect checker (called from DamagePlayer's parry branch): End -> Overload_Parry; CK B14 SET DIRECTION
        //  TO CHECKUP (the parrying character) first
        void ProtoOlParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoOlGroup || ProtoNsAction != ProtoOlEnd || ProtoParrying != 1)
            {
                return;
            }

            var p = ProtoNsPlayerById(z.TargetId);

            if (p != null)
            {
                ProtoNsFace(p.Position);
            }

            ProtoNsParries++;
            Emit("ProtoOlParry", Boss.Position, ProtoOlGroup, p != null ? p.Id : -1); // target = the parrying player
            ProtoNsEnter(ProtoNsParry); // ME B11 SET GROUP ACTION Overload 10
        }

        // ---------------- overload_arcmanager (Kind ProtoOlManager, 109129134) ----------------
        // Variant = o:Start_Angle (deg); Counter = o:Arc_Num_Create (0..6); Required = arcs made; Progress = the action's LIMIT 1 / ON SET ACTION done;
        //  Direction = the boss's at creation (no direction tag -> its target's = the boss's, EQ-P 4); State 0 Manager_Start, 1 Manager_Loop (waits),
        //  2 Manager_ArcLast. Position (785, 340), z 0.
        void ProtoOlManagerSpawn()
        {
            var o = EldirSpawn(
                NabelObjectiveKind.ProtoOlManager,
                EldirMap(ProtoOverloadRules.CentreX, ProtoOverloadRules.CentreY),
                -1); // POS MAP c:Map_Center_X MAP c:Map_Center_Y 0
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.StartHeight = 0;
            o.Progress = 0;
            o.Counter = 0;
            o.Required = 0;
            Emit("ProtoOlManager", o.Position, o.Id, -1); // value = object id
        }

        void UpdateProtoOlManager(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (o.Progress == 0)
                {
                    o.Progress = 1;
                    o.Variant = (NextRandom() % 2u == 0 ? 0 : 30) + 20;
                    o.Counter = 0;
                } // T0 LIMIT 1: Init (Start_Angle = rs(0, 30)) + Arc_Cycle_Reset (+20), B0 T1 / T2 on
                if (ProtoCheckTime(a, ProtoOverloadRules.ManagerEveryMs * 3))
                { // T1 [CHECK TIME] 100
                    if (o.Counter < ProtoOverloadRules.ManagerArcs)
                    {
                        ProtoOlArc(o, o.Counter);
                        o.Counter++;
                    } // Arc_0_Create_k + Arc_Cycle_On + B1
                    else
                    {
                        o.Counter = 0;
                        o.Variant += 20;
                    } // Arc_Cycle_Reset + B2 (empty)
                }

                if (a > ProtoOverloadRules.ManagerStartMs * 3)
                {
                    EldirState(o, 1);
                    o.Progress = 0;
                } // T2 [CHECK TIME] 4000: T1 / T2 off, SET CUSTOM ACTION 0
                return;
            }

            if (o.State == 1)
            {
                return; // Manager_Loop: T1 [CHECK TIME] 5000 has no DO BEHAVIOR
            }

            if (o.Progress == 0)
            {
                o.Progress = 1; // Manager_ArcLast ON SET ACTION: every arcsphere -> SET CUSTOM ACTION 2 (ArcSphere_End)
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var s = EldirObjects[i];

                    if (s.Active && s.Kind == NabelObjectiveKind.ProtoOlSphere && s.State != 2)
                    {
                        EldirState(s, 2);
                        s.Progress = 0;
                    }
                }
            }

            if (ProtoCheckTime(a, ProtoOverloadRules.ManagerEveryMs * 3))
            { // T1 [CHECK TIME] 100: no arcsphere left -> DESTROY
                bool any = false;

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var s = EldirObjects[i];

                    if (s.Active && s.Kind == NabelObjectiveKind.ProtoOlSphere)
                    {
                        any = true;
                        break;
                    }
                }

                if (!any)
                {
                    o.Active = false;
                }
            }
        }

        // Arc_0_Create_k: D = rr(540, 740), X = D cos(rad(60k + Start)), Y = -D x 0.25 x sin(..); B1 overload_attack POS o:Arc_0_X o:Arc_0_Y 0
        //  (TARGET = the manager; x sign = the new object's direction = the manager's), z 0, no ARG (Warning_Time 2000, Following_Time 1000)
        void ProtoOlArc(NabelObjective m, int k)
        {
            int D = ProtoNsRr(ProtoOverloadRules.ManagerDistLo, ProtoOverloadRules.ManagerDistHi);
            double r = (60 * k + m.Variant) * Math.PI / 180;
            double X = D * Math.Cos(r), Y = D * -1 * ProtoOverloadRules.ManagerEllipticity * Math.Sin(r);
            var c = EldirPx(m.Position);
            ProtoOlAttackSpawn(
                EldirMap(c.x + (float)(m.Direction > 0 ? X : -X), c.y + (float)Y),
                -1,
                ProtoOverloadRules.AttackWarnMs,
                ProtoOverloadRules.AttackFollowMs,
                m.Direction);
            m.Required++;
        }

        // ---------------- overload_attack (Kind ProtoOlAttack, 109129133) ----------------
        // Variant = 0 fixed (manager) / 1 tracking (2_3); OwnerId = the followed player (-1 none / released: REMOVE MOVE PARENT); Required =
        //  Warning_Time; Hp = Following_Time; TrackingOffset = the kept x / y offset to the player (0, 0); Progress = Warning's LIMIT 1 done;
        //  Counter = players hit; Direction (SET DIRECTION RANDOM at Warning's start); State 0 Overload_Warning, 1 Overload_Attack (judges f0-f2,
        //  DESTROY at f7 702). z 0.
        void ProtoOlAttackSpawn(Vector2 world, int follow, int warnMs, int followMs, int dir)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoOlAttack, world, follow);
            o.Variant = follow >= 0 ? 1 : 0;
            o.Required = warnMs;
            o.Hp = followMs;
            o.TrackingOffset = Vector2.zero;
            o.Progress = 0;
            o.Counter = 0;
            o.Direction = dir;
            o.State = 0;
            o.StartHeight = 0;

            if (follow >= 0)
            {
                Emit("ProtoOlTrack", o.Position, o.Id, follow); // value = object id, target = the followed player
            }
        }

        void UpdateProtoOlAttack(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (o.Progress == 0)
                {
                    o.Progress = 1;
                    o.Direction = NextRandom() % 2u == 0 ? 1 : -1;
                } // T0 LIMIT 1: SET DIRECTION RANDOM + warnings (client: CIRCLE 300 / 200)
                if (o.OwnerId >= 0)
                {
                    var p = ProtoNsPlayerById(o.OwnerId);

                    if (p != null)
                    {
                        var q = EldirPx(p.Position);
                        o.Position = EldirMap(q.x + o.TrackingOffset.x, q.y + o.TrackingOffset.y);
                    } // FOLLOWING TARGET 1 1 0
                    if (a > (int)o.Hp * 3)
                    {
                        o.OwnerId = -1;
                        Emit("ProtoOlTrackStop", o.Position, o.Id, -1);
                    }
                } // T1 [CHECK TIME] Following_Time [LIMIT] 1 -> REMOVE MOVE PARENT
                if (a > o.Required * 3)
                {
                    EldirState(o, 1);
                    o.Counter = 0;
                    o.OwnerId = -1;
                    a = 0;
                    Emit("ProtoOlStrike", o.Position, o.Id, -1);
                }
                else
                {
                    return; // T2 [CHECK TIME] Warning_Time -> SET CUSTOM ACTION 0
                }
            }

            if (a < ProtoOverloadRules.AttackJudgeMs * 3)
            {
                ProtoObjShape(
                    o,
                    ProtoOverloadRules.AttackCircle,
                    ProtoOverloadRules.AttackBonus,
                    ProtoOlAttackHit); // ANI f0-f2 ATTACK CIRCLE, once per target
            }

            if (a >= ProtoOverloadRules.AttackEndMs * 3)
            {
                o.Active = false; // T2 f7 DESTROY
            }
        }

        // 2_3 T1: [WHICH PLAYER] INCLUDE DEAD (the room's players, dead or alive) + CHECKED NO > 0 + GET TARGET RANDOM 2 -> CK B1 for each
        void ProtoOlTrackStrikes()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!p.Departed && p.RoomId == BossRoom)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return;
            }

            int mask = 0;

            for (int pick = 0; pick < ProtoOverloadRules.TrackPick && pick < n; pick++)
            {
                int k = (int)(NextRandom() % (uint)(n - pick));

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Departed || p.RoomId != BossRoom || (mask & (1 << i)) != 0)
                    {
                        continue;
                    }

                    if (k-- == 0)
                    {
                        mask |= 1 << i;
                        ProtoOlAttackSpawn(
                            p.Position,
                            p.Id,
                            ProtoOverloadRules.TrackWarnMs,
                            ProtoOverloadRules.TrackFollowMs,
                            p.Facing < 0 ? -1 : 1);
                        break;
                    }
                } // POS 0 0 MAP 0, its direction = the player's (EQ-P 4)
            }
        }

        // ---------------- overload_electricshock (Kind ProtoOlShock, 109129139) ----------------
        // Counter = players touched; at the boss's feet (POS 0 0 MAP 0), z 0; ANI f0-f2 (0-280) ATTACK CIRCLE -390 -110 0 780 220 500 once per target,
        //  f15 (1730) DESTROY. Q8 (ENGINE-Q4: default attack info, contact without damage): damage only with ProtoOlShockDamage (event ProtoOlShockTouch, target = the player, otherwise).
        void ProtoOlShockSpawn()
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoOlShock, Boss.Position, -1);
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.Counter = 0;
            o.StartHeight = 0;
            Emit("ProtoOlShock", o.Position, o.Id, -1); // value = object id
        }

        void UpdateProtoOlShock(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (a < ProtoOverloadRules.ShockJudgeMs * 3)
            {
                var c = EldirPx(o.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!ProtoNsCanTouch(p, 0) || (o.Counter & (1 << p.Id)) != 0)
                    {
                        continue;
                    }

                    if (!ProtoNsTouch(p, 1, ProtoOverloadRules.ShockCircle, c.x, c.y, o.StartHeight, o.Direction))
                    {
                        continue;
                    }

                    o.Counter |= 1 << p.Id;

                    if (ProtoOlShockDamage && !float.IsNaN(ProtoOlShockBonus))
                    {
                        ProtoNsHit(p, ProtoOlShockBonus, ProtoOlShockHit, 0);
                    }
                    else
                    {
                        Emit("ProtoOlShockTouch", p.Position, 0, p.Id);
                    }
                }
            }

            if (a >= ProtoOverloadRules.ShockEndMs * 3)
            {
                o.Active = false;
            }
        }

        // ---------------- overload_arcsphere (Kind ProtoOlSphere, 109129135) ----------------
        // State 0 ArcSphere_Start (f12 720 -> Loop), 1 ArcSphere_Loop (revolution; [ATTACK SPHERE] every frame; [ATTACKRECT] RESET every 500),
        //  2 ArcSphere_End (CHANGE REVOLUTION RPM -20 + CHANGE RADIUS 1 50 2000 300; DESTROY past 2300). The revolution record (Q9): OwnerId = the
        //  centre object (the manager; -1 = none), ArcHeight = angle (rad, y down = clockwise on screen), Hp = radius, Variant = RPM, Required =
        //  ZERO TO RPM time left (ms), TrackingOffset = (radius at CHANGE RADIUS, 1 when CHANGE RADIUS runs); Progress = the action's LIMIT 1 done;
        //  Counter = players hit since the last RESET; StartHeight = z (50 at the start, 60 + the centre's z on the orbit).
        void ProtoOlSpheres()
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < ProtoOverloadRules.SphereCount; i++)
            {
                float q = (float)i / ProtoOverloadRules.SphereCount;
                float v = q * 360f;
                int A = (int)v; // A_i = trunc(i / COUNT x ANGLE RANGE 360) + START ANGLE 0
                                //  -0.49999999999999978), the product float, then truncated
                float x = b.x + (float)Math.Truncate((float)EldirMissileRules.Cos(A) * (float)ProtoOverloadRules.SphereDistance);
                float y = b.y + (float)Math.Truncate((float)EldirMissileRules.Sin(A) * (float)ProtoOverloadRules.SphereDistance * ProtoOverloadRules.SphereYRate);
                var o = EldirSpawn(NabelObjectiveKind.ProtoOlSphere, EldirMap(x, y), -1);
                o.StartHeight = ProtoOverloadRules.SphereStartZ;
                o.Direction = ProtoNsFacing;
                o.State = 0;
                o.Progress = 0;
                o.Counter = 0;
                o.OwnerId = -1;
                o.Variant = 0;
                o.Required = 0;
                o.Hp = 0;
                o.ArcHeight = 0;
                o.TrackingOffset = Vector2.zero;
            }

            Emit("ProtoOlSpheres", Boss.Position, ProtoOverloadRules.SphereCount, -1); // value 15
        }

        NabelObjective ProtoOlManagerObj()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoOlManager)
                {
                    return o;
                }
            }

            return null;
        }

        void UpdateProtoOlSphere(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a >= ProtoOverloadRules.SphereStartMs * 3)
                {
                    EldirState(o, 1);
                    o.Progress = 0;
                    a = 0;
                }
                else
                {
                    return;
                }
            } // T0 [FRAME] 12 -> SET CUSTOM ACTION 0
            if (o.State == 1)
            {
                if (o.Progress == 0)
                {
                    o.Progress = 1; // T0 LIMIT 1: arc_manager [IS SAME SUMMON MASTER] -> CK B0 SET REVOLUTION (POS 0 0 60, RPM -2, ELLIPSE_RATE 29, STARTUP CURRENT POSITION, ZERO TO RPM 1000)
                    var m = ProtoOlManagerObj();

                    if (m != null)
                    {
                        var c = EldirPx(m.Position);
                        var p = EldirPx(o.Position);
                        double dx = p.x - c.x, dy = (p.y - c.y) / ProtoOverloadRules.SphereEllipse;
                        o.OwnerId = m.Id;
                        o.ArcHeight = (float)Math.Atan2(dy, dx);
                        o.Hp = (float)Math.Sqrt(dx * dx + dy * dy);
                        o.Variant = ProtoOverloadRules.SphereRpm;
                        o.Required = ProtoOverloadRules.SphereZeroToRpmMs;
                    }
                }
                else
                {
                    ProtoOlOrbit(o);
                }

                if (ProtoCheckTime(a, ProtoOverloadRules.SphereResetMs * 3))
                {
                    o.Counter = 0; // T1 [CHECK TIME] 500 -> [ATTACKRECT] RESET
                }

                ProtoOlSphereShape(o);
                return;
            }

            if (o.Progress == 0)
            {
                o.Progress = 1; // End T0 LIMIT 1: arc_manager found -> CK B0 CHANGE REVOLUTION (the sphere's own record)
                if (ProtoOlManagerObj() != null)
                {
                    o.Variant = ProtoOverloadRules.SphereEndRpm;
                    o.TrackingOffset = new Vector2(o.Hp, 1);
                }
            }

            ProtoOlOrbit(o);
            ProtoOlSphereShape(o); // no RESET in End: the Loop's record stays (ENGINE-Q2-ACTION-HIT 6-2)
            if (a > ProtoOverloadRules.SphereEndMs * 3)
            {
                o.Active = false;
                Emit("ProtoOlSphereEnd", o.Position, o.Id, -1);
            } // T1 [CHECK TIME] 2300 -> ArcSphere_00, DESTROY
        }

        // the revolution step (NOTES SET REVOLUTION + ENGINE-Q2-MOVE-GEOM 6): ZERO TO RPM left -= dt (>= 0), RPM_eff = RPM - left x RPM / 1000,
        //  angle += RPM_eff x dt x 2 pi / 60000 (dt = the tick's whole ms), CHANGE RADIUS 1: radius -> 50 linearly over 2000 ms after 300 ms;
        //  x = cx + trunc(cos a R), y = cy + trunc(sin a R 0.29), z = 60 + the centre's z
        void ProtoOlOrbit(NabelObjective o)
        {
            if (o.OwnerId < 0)
            {
                return;
            }

            var m = ProtoNsObject(o.OwnerId);

            if (m == null)
            {
                return; // the centre is gone: no revolution update (reading)
            }

            int dt = SpTickMs(TickIndex);
            o.Required = Math.Max(0, o.Required - dt);
            double rpm = o.Variant - (double)o.Required * o.Variant / ProtoOverloadRules.SphereZeroToRpmMs;
            o.ArcHeight = (float)(o.ArcHeight + rpm * dt * 2 * Math.PI / 60000.0);

            if (o.State == 2 && o.TrackingOffset.y == 1)
            {
                double t = ProtoObjAge(o) / 3.0, u = (t - ProtoOverloadRules.SphereRadiusDelayMs) / ProtoOverloadRules.SphereRadiusMs;
                u = u < 0 ? 0 : u > 1 ? 1 : u;
                o.Hp = (float)(o.TrackingOffset.x + (ProtoOverloadRules.SphereEndRadius - o.TrackingOffset.x) * u);
            }

            var c = EldirPx(m.Position);
            float x = c.x + (float)Math.Truncate(Math.Cos(o.ArcHeight) * o.Hp),
                y = c.y + (float)Math.Truncate(Math.Sin(o.ArcHeight) * o.Hp * ProtoOverloadRules.SphereEllipse);
            o.Position = EldirMap(x, y);
            o.StartHeight = ProtoOverloadRules.SphereOrbitZ + m.StartHeight;
        }

        // [ATTACK SPHERE] -30 -10 -30 60 20 60 on the sphere against the players' damage boxes (overload_electric 30, [none])
        void ProtoOlSphereShape(NabelObjective o)
        {
            var c = EldirPx(o.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0) || (o.Counter & (1 << p.Id)) != 0)
                {
                    continue;
                }

                if (!ProtoNsTouch(p, 2, ProtoOverloadRules.Sphere, c.x, c.y, o.StartHeight, o.Direction))
                {
                    continue;
                }

                o.Counter |= 1 << p.Id;
                ProtoNsHit(p, ProtoOverloadRules.SphereBonus, ProtoOlSphereHit, 0);
            }
        }

        // ---------------- overload_shockfield (Kind ProtoOlField, 109129142) ----------------
        // State 0 ShockField_Warning (RING 3000 / 1000, past 1200 -> Start), 1 ShockField_Start (TELEPORT to (785, 340, 0), fieldmask; f2 420 ->
        //  ShockField), 2 ShockField ([CHECK TIME EX] 100 [IMMEDIATE]: [DISTANCE] >= 500, [ZPOS] <= 30, [IS DAMAGE ENABLE] 1 -> APPEND HIT 60),
        //  3 ShockField_End (set by the boss's End f0; fieldmask off at 420, DESTROY at f2 480). Progress = Start's LIMIT 1 done; NextActionTick =
        //  ShockField's [CHECK TIME EX] base (1/3 ms in the state).
        void ProtoOlFieldSpawn()
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoOlField, Boss.Position, -1);
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.Progress = 0;
            o.StartHeight = 0;
            o.NextActionTick = 0; // POS 0 0 0
            Emit("ProtoOlField", o.Position, o.Id, -1); // value = object id
        }

        void UpdateProtoOlField(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a > ProtoOverloadRules.FieldWarnMs * 3)
                {
                    EldirState(o, 1);
                    o.Progress = 0;
                    a = 0;
                }
                else
                {
                    return;
                }
            } // T1 [CHECK TIME] 1200 -> SET CUSTOM ACTION 0
            if (o.State == 1)
            {
                if (o.Progress == 0)
                {
                    o.Progress = 1;
                    o.Position = EldirMap(ProtoOverloadRules.CentreX, ProtoOverloadRules.CentreY);
                    o.StartHeight = 0;
                } // T0 LIMIT 1 TELEPORT MAP 785 MAP 340 MAP 0 [MOVE ME]
                if (a >= ProtoOverloadRules.FieldStartMs * 3)
                {
                    EldirState(o, 2);
                    o.NextActionTick = -ProtoOverloadRules.FieldEveryMs * 3;
                    a = 0;
                }
                else
                {
                    return; // T2 [FRAME] 2 -> SET CUSTOM ACTION 1
                }
            }

            if (o.State == 2)
            {
                if (a - o.NextActionTick >= ProtoOverloadRules.FieldEveryMs * 3)
                {
                    o.NextActionTick += ProtoOverloadRules.FieldEveryMs * 3;
                    var c = EldirPx(o.Position);

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!ProtoNsCanTouch(p, 0))
                        {
                            continue;
                        }

                        if (p.JumpHeight * ProtoSlashRules.HeightPx > ProtoOverloadRules.FieldMaxZ)
                        {
                            continue; // [ZPOS] <= 30 (Q5: the candidate's own height)
                        }

                        if (EldirSprayRules.Distance(c, EldirPx(p.Position)) >= ProtoOverloadRules.FieldSafe)
                        {
                            ProtoNsHit(p, ProtoOverloadRules.FieldBonus, ProtoOlFieldHit, 0);
                        }
                    }
                }

                return;
            }

            if (a >= ProtoOverloadRules.FieldEndMs * 3)
            {
                o.Active = false; // ShockField_End T1 [FRAME] 2 -> DESTROY
            }
        }

        // ---------------- overload_electricwave (Kind ProtoOlWave, 109129140) ----------------
        // ArcHeight = o:Angle (deg); Hp = Current_Size; Counter = T1 firings; NextActionTick = T1's base (1/3 ms); Progress = T0's LIMIT 1 done;
        //  Direction 1 (FIX DIRECTION RIGHT). T1 [CHECK TIME EX] 100 (no IMMEDIATE): Current_Size += 200 -> [IS IN SIMPLE WARNING ARC AREA]
        //  DIAMETER clamp(Current, 0, 1500) INNER clamp(Current - 200, 0, 1500) ARC ANGLE 60 ROTATE ANGLE Angle + [ZPOS] <= 50 + DAMAGE ENABLE 1 ->
        //  APPEND HIT (wave 108); T2 [CHECK TIME] 1000 -> DESTROY.
        void ProtoOlWaveSpawn(float angle)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoOlWave, Boss.Position, -1); // POS 0 0 0
            o.ArcHeight = angle;
            o.Direction = 1;
            o.Hp = 0;
            o.Counter = 0;
            o.Progress = 0;
            o.NextActionTick = 0;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoOlWave", o.Position, angle, -1); // value = Angle (deg)
        }

        void UpdateProtoOlWave(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.Progress == 0)
            {
                o.Progress = 1;
                o.NextActionTick = a;
            } // T0 LIMIT 1: T1 / T2 on (their base = this pass)
            if (a - o.NextActionTick >= ProtoOverloadRules.WaveEveryMs * 3)
            {
                o.NextActionTick += ProtoOverloadRules.WaveEveryMs * 3;
                o.Counter++;
                o.Hp += ProtoOverloadRules.WaveSizeStep;
                float dia = Math.Min(Math.Max(o.Hp, 0), ProtoOverloadRules.WaveMax),
                    inner = Math.Min(
                    Math.Max(o.Hp - ProtoOverloadRules.WaveSizeStep, 0),
                    ProtoOverloadRules.WaveMax);
                var c = EldirPx(o.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!ProtoNsCanTouch(p, 0))
                    {
                        continue;
                    }

                    if (p.JumpHeight * ProtoSlashRules.HeightPx > ProtoOverloadRules.WaveMaxZ)
                    {
                        continue; // [ZPOS] <= 50
                    }

                    var q = EldirPx(p.Position);

                    if (ProtoOverloadRules.InArc(
                        (int)c.x,
                        (int)c.y,
                        (int)q.x,
                        (int)q.y,
                        dia,
                        inner,
                        ProtoOverloadRules.WaveRange,
                        o.ArcHeight,
                        o.Direction > 0))
                    {
                        ProtoNsHit(p, ProtoOverloadRules.WaveBonus, ProtoOlWaveHit, 0);
                    }
                }
            }

            if (a > ProtoOverloadRules.WaveLifeMs * 3)
            {
                o.Active = false;
            }
        }

        // ---------------- scrren_slash_thin, Target_ID = the boss (Kind ProtoScreenSlash, Progress 1, OwnerId -1) ----------------
        // ARG 0 1 1500 o:getObjectID(): Start LIMIT 1 finds the monster -> Target_Angle_Init_Monster: Rotate = getAngle(o x, o y, t x, t y - 60,
        //  o:getDir()) (FIX DIRECTION RIGHT -> +1); z = the boss's (TARGET 0). Then as NS 4-6 (UpdateProtoIsScreenSlash: past 1500 -> End judges).
        void ProtoOlLine(float x, float y)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlash, EldirMap(x, y), -1);
            o.Progress = 1;
            o.Required = ProtoOverloadRules.LineLoopMs;
            o.State = 0;
            o.StartHeight = ProtoNsZ;
            o.Direction = 1;
            var b = EldirPx(Boss.Position);
            double ang = ProtoDrilRules.GetAngle((int)x, (int)y, (int)b.x, (int)b.y - ProtoOverloadRules.LineAimY, 1);
            o.ArcHeight = (float)ang;
            o.Variant = (int)ang;
            Emit("ProtoOlLine", o.Position, o.ArcHeight, -1); // value = Rotate (deg)
        }

        // ---------------- screen_slash_ex (Kind ProtoScreenSlashEx, Progress 0, rotated -> UpdateProtoIsSlashEx) ----------------
        // POS 0 1 30 at the boss (z = the boss's + 30, USE OBJECT ZPOS), the boss's direction; ARG rr(0,360) 0 3000 1500: Variant = Rotate, Required
        //  = Laser_Time 3000, Hp = Warning_Time 1500, Progress = Follow_Time 0.
        void ProtoOlLaser()
        {
            var b = EldirPx(Boss.Position);
            int rot = ProtoNsRr(0, 360);
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlashEx, EldirMap(b.x, b.y + ProtoOverloadRules.LaserOffY), -1);
            o.Direction = ProtoNsFacing;
            o.StartHeight = ProtoNsZ + ProtoOverloadRules.LaserZ;
            o.TrackingOffset = Vector2.zero;
            o.ArcHeight = 0;
            o.Variant = rot;
            o.Required = ProtoOverloadRules.LaserTimeMs;
            o.Hp = ProtoOverloadRules.LaserWarnMs;
            o.Progress = 0;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = 0;
            Emit("ProtoOlLaser", o.Position, rot, -1); // value = Rotate (deg)
        }
    }
}
