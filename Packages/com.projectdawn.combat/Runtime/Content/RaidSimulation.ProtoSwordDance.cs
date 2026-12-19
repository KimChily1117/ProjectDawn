#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v203 (2026-11-16): the prototype's (선각자 엘디르, Eldir phase 2) Sword_Dance group -- attack 89 (SwordDance_Pre, the AI's priority pick)
    // -> 90 (_0) -> 91 (_1) -> 100 (_1_1) -> 92 (_2) -> 101 (_2_1) -> 93 (_3) -> 102 (_3_1) -> 95 (_4) -> 103 (_5) -> Attack_Off; parry actions
    // 96..99 (_1..4_Parry); 104 (SwordDance_Groggy). Server simulation only. Source: Research/prototype-ai-20261115/SWORD-DANCE-SPEC.md (all
    // numbers below are its tables; act dumps action/464689-464703, pobj/469076-469081, 586329-586336, 586349-586351, 595258-595260),
    // NORMAL-SLASH-SPEC.md ("NS") / DRIL-DROP-SPEC.md / SPINNING-SPEC.md / LASER-SURGE-SPEC.md for the shared passives; engine rules
    // difficulty ([CHECK RAID SYMBOL] 205 != 1; the 205 == 1 checker moments are not built).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 10 (ProtoSdGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, request-at-end-of-pass action changes (v197).
    // Actions (ProtoNsAction) and the clock / hit-zone SourceAction = 110 + action (ProtoSwordDanceRules.SrcBase; 90..100 belong to Overload, so
    // group 10 does NOT use group x 10 + action -- a client reading SourceAction must map 110..125 to group 10, action = SourceAction - 110;
    // its present rule "100 -> group 9, else / 10" would read 110..119 as group 11 and 120..125 as group 12):
    //   0 Attack_On (440)           1 _0 (90, f27 3800)        2 _1 (91, f34 5670)       3 _1_1 (100, f10 2320)     4 _1_Parry (96, f6 670)
    //   5 Attack_Off (980)          6 _2 (92, f12 1540)        7 _2_1 (101, f21 3330)    8 _2_Parry (97, f9 1260)   9 _3 (93, f14 1782)
    //   10 _3_1 (102, f10 1760)     11 _3_Parry (98, f9 1320; f5 500 -> Groggy when Num == 0)   12 _4 (95, f37 5280: Num == 0 -> Groggy, else _5)
    //   13 _4_Parry (99, f4 240 Num == 0 -> Groggy; f9 1360 Num > 0 -> _5)   14 _5 (103, f15 3090 -> Attack_Off)   15 Groggy (104, ANI 12800)
    //   (the numbers are the action's length = its switch moment; Groggy's ANI with the inner loop f11-f16 x 12 = 12800 ms.)
    // Pre (89): Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 90, f5 440 -> _0), else Sword_Dance 1 = _0 at once.
    // Without a parry: 440 + 3800 + 5670 + 2320 + 1540 + 3330 + 1782 + 1760 + 5280 + 3090 + 980 (spec 1-2: 29012 ms to Attack_Off).
    // Three perfect parries (_1_1 / _2_1 / _3_1): ... _3_Parry f5 -> Groggy (12800, then the group ends).
    //
    // What each action does here (spec sections 2-6):
    //   _0  ON SET ACTION c:SwordDance_JustParry_Num = Max (3); f3 (560) faces the centre side, Dash_Angle = getAngle(boss, centre, 1), DEST POS
    //       (785, 340) ACCEL ZPOS ZERO 560 -> 1040; f6 (1040) CHANGE FLOATING HEIGHT 1 (E8: target height 1 px -- the interpolation places z
    //       every tick, as Laser_Surge L7) + own z + 30 UNIFORM -> 1500; f9 (1500) + 90 ACCEL -> 2140 (z 120); f14 (2220) [WHICH] [PLAYER] GET
    //       TARGET RANDOM 1 (dead players are candidates, spec 2) -> o:SwordDance_Targetseat, target_sworddance on him; f15 (2300) every living
    //       player whose seat != Targetseat gets a laser_sworddance_target; f24 (3020) CHANGE FLOATING HEIGHT 0 + ZPOS ZERO ACCEL -> 3800 (z 0),
    //       NUMBERSET / TARGET CASTING (event ProtoSdUi); f27 (3800) -> _1.
    //   _1  T1 [CHECK TIME] 100 faces target_sworddance until f3; three dashes to the target (f3 ACCEL -60, f14 UNIFORM -60, f22 UNIFORM 0, USE
    //       MY DIRECTION BASE, ZPOS ZERO, STOP MOVE UNABLE POS; [ATTACKRECT] RESET with each) and forward moves +60 / +60 / +180; f28 RESET +
    //       SET DIRECTION REVERSE; ANI circles f9-10 / f16-17 / f24-25 / f30-31 (Attack_Slash 90, once each); f34 (5670) -> _1_1.
    //   _1_1 checker (CHECK FRAME 6 = 1300); ANI f3-f6 circle 990 x 270 (Attack_Slash_Counter 45, violet), [FRAME SET] 4 5 6 RESET (<= 4 hits);
    //       f3 normal_slash_ring_effecter ARG 100 1000 300 3; f10 (2320) SET ATTACK ACTION 92 (_2); perfect parry -> _1_Parry.
    //   _2  f0 Dir = rs(-1, 1); sworddance_warning_line at (-30 | 1540, rr(290, 390)), FIX RIGHT | LEFT, ARG 1100 500 1200 100 (target id | 0);
    //       f3 (700) faces RIGHT | LEFT, DEST POS (30 | 1540 -- data: no inward offset on the right, line y) ACCEL ZPOS ZERO -> 1100, Init_2:
    //       Dash_Angle = t:Line_Angle, Dash_Distance_X / _Y = 1200 cos A / -1200 sin A (doubles); f7 (1100) OFFSET (X, Y) UNIFORM USE MY DIRECTION
    //       BASE ZPOS ZERO -> 1480 + T9 on ([CHECK TIME EX] 50 [IMMEDIATE] -> slash_line_bottom ARG 1500 at the boss's feet, 8 of them);
    //       f11 (1480) T9 off + (X, Y) x 0.1 ACCEL -> 1600; ANI f7-f10 ATTACK BOX (90, once); f12 (1540) -> _2_1.
    //   _2_1 f0 faces target_sworddance + drill_circle on it (ARG 1910 1310 600 1, violet, follows it until 1310); f4 (680) checker (CHECK FRAME
    //       17 = 2150), CHANGE FLOATING HEIGHT 1 + TRACE ACCEL to the circle at z 350 -> 1070; f8 + 20 UNIFORM -> 1750; f10 (1750) CHANGE FLOATING
    //       HEIGHT 0 + UNIFORM ZPOS ZERO to the circle -> 1910; ANI f14-f17 circle 590 x 160 (45, violet, once); f21 (3330) -> _3.
    //   _3  f0 back 260 ACCEL ZPOS ZERO -> 170, target_warning on target_sworddance (ID 2, 1090 / 590 / 500, violet); f3 (570) faces it,
    //       PARABOLA apex 150 STOP WHEN ACTION CHANGE -> 1132; f8 (1132) back 120 PARABOLA apex 70 -> 1482; ANI f7-f11 ATTACK SPHERE (90, once);
    //       f14 (1782) -> _3_1.
    //   _3_1 checker (CHECK FRAME 7 = 1120); f5 (1000) jump in place PARABOLA apex 100 -> 1360 + 2 slash_line_discs (0 my / 0 reverse direction,
    //       ARG 700 a 1500), f6 2 more (-20 / 20), f7 2 more (20 / -20); ANI f5-f7 circle 490 x 150, z -195..295 (45, violet, once); f10 -> _4.
    //   _4  f0 sworddance_warning_circle on target_sworddance (ARG 1820 1200 700 1), f13 (2200) 960 420 700 1, f25 (3540) 900 360 700 1 + checker
    //       (CHECK FRAME 34 = 4620); dashes f4 / f16 / f27 (ACCEL, TRACE the newest circle, ZPOS ZERO, 540 ms each); f7 faces the target;
    //       ring effecter ARG 100 700 300 3 at f9 / f21 / f32; ANI circles 690 x 200 f9-f11 / f21-f23 / f32-f34 (90), [FRAME SET] 10 11 12 22 23 24
    //       33 34 RESET (<= 3 hits each); f37 (5280) Num == 0 -> Groggy, else _5; perfect parry -> _4_Parry.
    //   _k_Parry (spec 4-5) f0: Update_Parry Num = clamp(Num - 1, 0, 3) + [NEUTRALIZE SHIELD GAUGE CHANGE] % -3 (= Boss.Stagger + 3, as NS's
    //       -10 reading) and the moves of the spec table (a second move while one runs is ignored, E5: _3_Parry's f6 move); _3_Parry f5 / _4_Parry
    //       f4 Num == 0 -> Groggy; _1 -> _2 (670), _2 -> _3 (1260), _3 -> _4 (1320), _4 -> _5 (1360, Num > 0).
    //   _5  f0 every laser_sworddance_target / target_sworddance / laser_tracer_bottom -> SET CUSTOM ACTION 1 (their End), UI end (event
    //       ProtoSdUiEnd), sworddance_manager DESTROY; f5 (1480) ring effecter ARG 600 2000 300 3; ANI f5-f10 circle 2000 x 600 x 600
    //       (Attack_Slash_Ex 160), [FRAME SET] 6 8 10 RESET (<= 4 hits); f15 (3090) -> Attack_Off.
    //   Groggy f0 UI end; f10 (1220) TARGET CASTING 10000 (event ProtoSdGroggy) + APPENDAGE 10000 "PHYSICAL / MAGICAL DAMAGE REDUCE PERCENT"
    //       "RATE" -120 + the same End for the marks / lasers' cracks; f17 (12120) Groggy_End; ANI end 12800 -> the group ends (reading below).
    // Passive objects (EldirObjects, all on neutralize.act's [IS INDEX] list except the pull -- ProtoNsNeutralizeObjects):
    //   target_sworddance (ProtoSdTarget), laser_sworddance_target (ProtoSdLaserTarget), laser_sworddance (ProtoSdDrone), sworddance_warning_circle
    //   (ProtoSdWarnCircle), sworddance_warning_line (ProtoSdWarnLine); reused: laser_tracer_bottom (ProtoLaserBottom, Required = Loop_Time 1500),
    //   drill_circle (ProtoDrillCircle, Counter = the followed target_sworddance id), target_warning (ProtoTargetWarning, Counter = the same),
    //   slash_line_disc / slash_line_bottom, normal_slash_ring_effecter (display only); the PULL APPENDAGE on a parrying character (ProtoSdPull,
    //   not a passive object -- kept as an object so its 250 ms move is checkpointed; display nothing).
    //   sworddance_manager (109131040, Laser_Surge's): its [CHECK TIME] 100 [IS ATTACK ACTION OR] 89..102 now sees this group
    //   (ProtoLsBossInSwordDance) and its [ON REBIRTH] is built (UpdateProtoSdManager).
    // Engine-confirmed and used (answers given with the task):
    //   E1 [ON CHARACTER PARRYING SUCCESS] fires on a character parry success whether or not a checker exists (ENGINE-Q2-ACTION-HIT 3-2) -- the
    //      project's parry success is the existing guard branch's parry (GuardCue > 0); see "Parry" below.
    //   E2 PULL APPENDAGE (ENGINE-Q2-MOVE-GEOM 8): point = the boss (action owner) + OFFSET, fixed at creation; every time the internal timer passes
    //      30 ms: dx = trunc(trunc(+-SPEED) x dt / 30), +SPEED towards the point, -SPEED away (here -10 / -15: away); stop radius MIN DISTANCE (1);
    //      VALIDTIME 250; an unmovable step retries per axis.
    //   E4 [LIMIT] counts executed DO BEHAVIORs only (ENGINE-Q2-ACTION-HIT 5-1): laser_sworddance's T7 (target gone, after 500) and Start's
    //      CHECK TIME triggers fire whenever their condition first holds.
    //   E5 a second INTERPOLATION while this action's record runs is ignored (framework ProtoMoveTo, ENGINE-Q3).
    //   E6 (ENGINE-Q5 2) every sworddance_*.act is [UNINTERRUPTIBLE] (checked in the dumps; attack_on / attack_off are not): while one runs the
    //      neutralize gauge cannot reach 0 -- clamped back to 0.1 -- so no neutralize starts (ProtoSdClampGauge, called from DamageBoss and the
    //      tick's stagger check). Project scale: Boss.Stagger counts UP to 100 (= the gauge emptied; .mob [hp percent gauge] 100.0) -> held at
    //      99.9. READING: 0.1 gauge unit = 0.1 of that 100.0 scale (the engine's gauge maximum value itself is not confirmed). The next gauge
    //      gain after the pattern (or in Attack_On / Attack_Off, which are interruptible) can start the neutralize, as the engine's code shape.
    //   E8 CHANGE FLOATING HEIGHT v = target height px (MOVE-GEOM 2); E9 MOVE TO TARGET ACTION XY SPEED = px / s map axes, vx = cos t x X,
    //      vy = sin t x Y, t = map atan2 without depth correction (ENGINE-Q-MOVE-HIT 4-1), real ms, float position, SET SPEED X 0 Y 0 stops;
    //      SET MOVE PARENT WITH AXIS / TELEPORT [MOVE ME] / IS SAME MOVE PARENT (MOVE-GEOM 9); E11 SET GROUP / SET ATTACK ACTION do not check
    //      cooltimes (ENGINE-Q2-ACTION-HIT 2-2) -- _0 (init 40 s) is entered from Attack_On / the Pre.
    // Parry (user decision: the project's existing guard / parry rules): the four checkers are always created (no Parry_Enable). A hit of a
    //   parry-type action made while its checker exists is violet (GuardCue 2): _1_1 / _3_1 (checker from f0), _2_1 (from f4 680), _4 (from f25
    //   3540 -- only its third slash; slashes 1 and 2 come before the checker and are red). A violet hit parried by the existing branch
    //   (RaidSimulation.cs DamagePlayer -> ProtoSdParried) is the perfect success -> the parry action (one per attack, whoever parried). _1 / _2 /
    //   _3 have no checker: their hits are red, so their [ON CHARACTER PARRYING SUCCESS] handlers (pull + boss pushback) are built but are only
    //   reached by a parry of a violet hit (_4's T10: PULL -15 + boss back 20). QA forced parry ('89p'): at each checker moment (1300 / 2150 /
    //   1120 / 4620) the perfect parry is forced, so three of them reach Groggy at _3_Parry f5.
    // Groggy (spec 6): APPENDAGE "DAMAGE REDUCE PERCENT" "RATE" -120 -> the project's vulnerable window (NabelVulnerableUntilTick / EldirGroggyUntil,
    //   10000 ms from f10) with EldirGroggyRatePct = 100 - (-120) = 220 -> NabelVulnerableRate 2.2 (the boss takes 220 %). SAME READING AS v192e
    //   (the neutralize groggy's -75 -> 175 %: NabelFireNormal3 / NabelGroggyDamageRate, EldirArcRules.GroggyRatePct); ENGINE FORMULA
    //   UNCONFIRMED (ENGINE-Q5 1-2: the stored value -120 is confirmed, the damage formula reading it is not found). The project's vulnerable
    //   window also stops neutralize-gauge gain (DamageBoss) for those 10 s -- the existing groggy rule; the engine would instead hold the gauge
    //   at 0.1 (E6) -- either way no neutralize happens in the Groggy. The Groggy itself is exempt from "a groggy cuts the group".
    // Readings (not engine-confirmed; each is the most direct reading of the data, needed for the attack to work at all):
    //   * spec [미확인 3]: Groggy has no switch / Attack_Off -- the group ends when its 12800 ms ANI ends and the boss stands (the framework's
    //     Attack_Off rule); Att_Mode_Enable stays 1 (the next Pre skips Attack_On, as the data says).
    //   * spec [미확인 15] seatIndex() = the player slot id (o:SwordDance_Targetseat, Target_Seat, the laser filter); isDead() of a character = Hp <= 0
    //   * target_sworddance's T0 [CHECK TIME] 50 / laser target's T1 [CHECK TIME] 100 fire on multiples of their state age (their base kept while
    //     off is approximated by the multiples); T2 [CHECK TIME] 500 counts from its switching on.
    //   * the objects that follow target_sworddance (drill_circle, target_warning, warning_circle -- CK creations with FOLLOWING TARGET) take its
    //     x / y each tick (offset 0); a reassigned target carries them along.
    //   * laser_sworddance moves without a movable check ([pass all], as laser_normal); its MOVE TO TARGET velocity is replaced every 200 ms.
    //   * the pull moves the character with the Eldir map's pass grid (EldirSprayRules.Movable); z untouched.
    //   * rr / rs as the framework (inclusive integer rr, uniform rs); GET TARGET RANDOM = one NextRandom() draw over the candidates in slot order.
    // UNCONFIRMED and kept marked: [COUNTER DAMAGE] 1 frames (no consumer found, ENGINE-Q5 4) -- not modelled; spec [미확인 4]'s floating
    //   state itself beyond the interpolation z; the raid apply tick of a SET GROUP ACTION (framework: end of the same tick); [미확인 12] the
    //   missing warning_dummy.ani (server: the warning objects run their triggers); [미확인 13] (display only).
    // Not built: hard difficulty; background_object (custom actions -- a screen backdrop); [CHARACTER PARRYING ADD COUNT] (no player parry
    //   gauge in the project); the afterimages / effects / sounds / SHAKING / FLASH / warnings / UI drawing (the client draws them from the
    //   state below); bleeding / push / lift / down reactions (the framework models damage only).
    // Synced state for the client (zones + EldirObjects):
    //   * clock zone ProtoNsClock: SourceAction 110 + action, Facing, Offset = (boss z px, 1 while a checker exists else 0), TargetId = the player
    //     target_sworddance follows (-1 none), InnerRadius = c:SwordDance_JustParry_Num (0..3), RotationDegrees = o:Dash_Angle (deg, the last one
    //     computed: Boost rotation).
    //   * hit zones (SourceAction 110 + action): ProtoSdSlashHit (Attack_Slash 90; GuardCue 2 in _4's third slash), ProtoSdCounterHit
    //     (Attack_Slash_Counter 45, GuardCue 2), ProtoSdExHit (Attack_Slash_Ex 160), ProtoSdLaserHit (Laser_Normal 50); shared ProtoLsBottomHit
    //     (Laser_Bottom 15), ProtoNsDiscHit (120), ProtoNsBottomHit (62).
    //   * events (target always -1 or a player slot): ProtoSwordDance (start, value 10), ProtoNsAction (110 + action), ProtoSdInit (value Num),
    //     ProtoSdDash (value Dash_Angle deg), ProtoSdTarget (value object id, target = the player), ProtoSdRetarget (value object id, target = the new
    //     player), ProtoSdNoTarget (value object id), ProtoSdLaserTarget (value object id, target = the player), ProtoSdLaserTargetEnd (value id),
    //     ProtoSdDrone (value id), ProtoSdDroneShot (value id), ProtoSdDroneEnd (value id), ProtoSdUi (value Num, target = Targetseat player or -1),
    //     ProtoSdUiEnd (value 0 at _5 / 1 at Groggy), ProtoSdChecker (value the checker ms), ProtoSdParry (value the parry action, target = the
    //     parrying player or -1 for the QA parry), ProtoSdParryBranch (value Num after Update_Parry), ProtoSdPull (value object id, target = the
    //     player), ProtoSdGroggy (value 220 = the rate %), ProtoSdGroggyEnd (f17), ProtoSdWarnLine (value Line_Angle), ProtoSdWarnCircle (value
    //     Warning_Time), ProtoTargetWarning (NS, value 2), ProtoDrillCircle (value 1), ProtoNormalSlashEnd (value 10).
    public static class ProtoSwordDanceRules
    {
        public const int SrcBase = 110, NumMax = 3, FaceCheckMs = 100; // FaceCheckMs: _1 T1 [CHECK TIME] 100
        public const int Step0Ms = 3800,
            Step1Ms = 5670,
            Step11Ms = 2320,
            Parry1Ms = 670,
            Step2Ms = 1540,
            Step21Ms = 3330,
            Parry2Ms = 1260,
            Step3Ms = 1782,
            Step31Ms = 1760,
         Parry3Ms = 1320,
            Parry3GroggyMs = 500,
            Step4Ms = 5280,
            Parry4Ms = 1360,
            Parry4GroggyMs = 240,
            Step5Ms = 3090,
            GroggyMs = 12800;
        public const float CentreX = 785, CentreY = 340, MapEndRX = 1570;
        // checkers (CHECK FRAME n start) and the moment each exists from
        public const int Checker11Ms = 1300, Checker21Ms = 2150, Checker31Ms = 1120, Checker4Ms = 4620, Checker21SetMs = 680, Checker4SetMs = 3540;
        // ANI attack shapes (x y z w d h)
        public static readonly float[] Slash1a = { -145, -70, 0, 490, 140, 200 },
            Slash1b = { -185, -70, 0, 490, 140, 200 },
            Slash1c = { -245, -70, 0, 490, 140, 200 },
            Big11 =
        {
            -495,
            -135,
            0,
            990,
            270,
            300
        },
         Box2 = { -9, -30, 2, 300, 60, 200 },
            Drop21 = { -295, -80, 0, 590, 160, 300 },
            Sphere3 =
         {
             -245,
             -75,
             -195,
             490,
             150,
             490
         },
            Jump31 = { -245, -75, -195, 490, 150, 490 },
            Spin4 = { -345, -100, 0, 690, 200, 300 },
         Ex5 = { -1000, -300, 0, 2000, 600, 600 };
        public const float SlashBonus = 90, CounterBonus = 45, ExBonus = 160, LaserBonus = 50;
        // laser_sworddance: Waiting_Time 2000 (shot at > 1700), Bottom_Term 300, Trace_Time 30000, hit [DISTANCE] <= 40 every 200, MOVE TO TARGET
        //  100 / 100 every 200, stop at [DISTANCE] <= 20; laser_tracer_bottom ARG 1500
        public const int DroneShotMs = 1700,
            DroneWaitMs = 2000,
            DroneBottomMs = 300,
            DroneTraceMs = 30000,
            DroneHitMs = 200,
            DroneHitDistance = 40,
            DroneMoveMs = 200,
            DroneStop = 20,
            DroneGoneMs = 500,
            DroneBottomLoopMs = 1500;
        public const float DroneSpeedX = 100, DroneSpeedY = 100;
        // target_sworddance: Start 720, End 720; T0 [CHECK TIME] 50; laser target: Start 720, T1 100, T2 500
        public const int TargetStartMs = 720,
            TargetEndMs = 720,
            TargetParentCheckMs = 50,
            LaserTargetStartMs = 720,
            LaserTargetCheckMs = 100,
            LaserTargetSearchMs = 500;
        // warnings: line ARG 1100 500 1200 100, circle ARGs (_4), POST destroy at Warning_Time + 500
        public const int LineWarnMs = 1100, LineFollowMs = 500, LineLength = 1200, LineWidth = 100, WarnDestroyAddMs = 500;
        public static readonly int[] Circle4AtMs = { 0, 2200, 3540 },
            Circle4WarnMs =
        {
            1820,
            960,
            900
        },
            Circle4FollowMs = { 1200, 420, 360 };
        public const int Circle4Distance = 700;
        public static readonly int[] Dash4AtMs = { 1280, 2620, 3900 };
        public const int Dash4Ms = 540;
        // drill_circle ARG 1910 1310 600 1; target_warning ARG 2 1090 590 500 1 1
        public const int DrillWarnMs = 1910, DrillFollowMs = 1310, DrillDistance = 600, TwWarnMs = 1090, TwFollowMs = 590, TwDistance = 500;
        // PULL APPENDAGE
        public const float PullSpeed1 = -10f, PullSpeed4 = -15f;
        public const int PullValidMs = 250, PullStepMs = 30, PullMinDistance = 1;
        // Groggy: APPENDAGE 10000 RATE -120 (reading as v192e: the boss takes 100 - (-120) = 220 %)
        public const int GroggyAtMs = 1220, GroggyAppendageMs = 10000, GroggyRatePct = 100 - (-120), GroggyEndAtMs = 12120;
        public const float GaugeHold = 99.9f; // E6: gauge 0.1 left of the 100.0 scale (Boss.Stagger counts up to 100)
    }

    public partial class RaidSimulation
    {
        public const int ProtoSdGroup = 10,
            ProtoSd0 = 1,
            ProtoSd1 = 2,
            ProtoSd11 = 3,
            ProtoSd1P = 4,
            ProtoSd2 = 6,
            ProtoSd21 = 7,
            ProtoSd2P = 8,
            ProtoSd3 = 9,
            ProtoSd31 = 10,
            ProtoSd3P = 11,
            ProtoSd4 = 12,
            ProtoSd4P = 13,
            ProtoSd5 = 14,
            ProtoSdGroggy = 15;
        public const string ProtoSdSlashHit = "ProtoSdSlashHit",
            ProtoSdCounterHit = "ProtoSdCounterHit",
            ProtoSdExHit = "ProtoSdExHit",
            ProtoSdLaserHit = "ProtoSdLaserHit";
        // state (checkpointed): c:SwordDance_JustParry_Num (.mob default 0), o:SwordDance_Targetseat (the player slot, -1 = not picked yet),
        //  o:SwordDance_2_Dir (+-1), o:Dash_Angle (deg, display), o:Dash_Distance_X / _Y (doubles as bits; the codec has no double)
        public int ProtoSdNum, ProtoSdSeat = -1, ProtoSdDir = 1;
        public float ProtoSdAngle;
        public long ProtoSdDistX, ProtoSdDistY;

        void ResetProtoSd()
        {
            ProtoSdNum = 0;
            ProtoSdSeat = -1;
            ProtoSdDir = 1;
            ProtoSdAngle = 0;
            ProtoSdDistX = ProtoSdDistY = 0;
            ClearGuestSdSeats();
        }
        public double ProtoSdDashX => BitConverter.Int64BitsToDouble(ProtoSdDistX);
        public double ProtoSdDashY => BitConverter.Int64BitsToDouble(ProtoSdDistY);

        int ProtoNsSrc => ProtoNsGroup == ProtoTcGroup
            ? ProtoTowerRules.SrcBase + ProtoNsAction
            : ProtoNsGroup == ProtoFzGroup
                ? ProtoFrenzyRules.SrcBase + ProtoNsAction
                : ProtoNsGroup == ProtoSdGroup
                    ? ProtoSwordDanceRules.SrcBase + ProtoNsAction
                    : ProtoNsGroup * 10 + ProtoNsAction; // v203: the clock / hit-zone SourceAction; v204 Frenzy (group 11): 130 + action; v205 Tower_Calling (group 12): 140 + action
        int ProtoSdLengthMs(int a) => a == ProtoSd0 ? ProtoSwordDanceRules.Step0Ms : a == ProtoSd1 ? ProtoSwordDanceRules.Step1Ms : a == ProtoSd11 ? ProtoSwordDanceRules.Step11Ms : a == ProtoSd1P ? ProtoSwordDanceRules.Parry1Ms
         : a == ProtoSd2 ? ProtoSwordDanceRules.Step2Ms : a == ProtoSd21 ? ProtoSwordDanceRules.Step21Ms : a == ProtoSd2P ? ProtoSwordDanceRules.Parry2Ms : a == ProtoSd3 ? ProtoSwordDanceRules.Step3Ms
         : a == ProtoSd31 ? ProtoSwordDanceRules.Step31Ms : a == ProtoSd3P ? ProtoSwordDanceRules.Parry3Ms : a == ProtoSd4 ? ProtoSwordDanceRules.Step4Ms : a == ProtoSd4P ? ProtoSwordDanceRules.Parry4Ms
         : a == ProtoSd5 ? ProtoSwordDanceRules.Step5Ms : ProtoSwordDanceRules.GroggyMs;
        // E6: every Sword_Dance action is [UNINTERRUPTIBLE] (Attack_On / Attack_Off are shared, not)
        bool ProtoSdUninterruptible => ProtoNsGroup == ProtoSdGroup && ProtoNsAction != ProtoNsOn && ProtoNsAction != ProtoNsOff;

        void ProtoSdClampGauge()
        {
            if (ProtoSdUninterruptible && Boss.Stagger >= 100f)
            {
                Boss.Stagger = ProtoSwordDanceRules.GaugeHold;
            }

            ProtoFzClampGauge();
        } // v204: + Frenzy's SET NEUTRALIZE LIMIT 1 (RaidSimulation.ProtoFrenzy.cs)
        bool ProtoSdOwnGroggy => ProtoNsGroup == ProtoSdGroup && ProtoNsAction == ProtoSdGroggy;

        public static int ProtoSdCheckerMs(int action) => action == ProtoSd11
            ? ProtoSwordDanceRules.Checker11Ms
            : action == ProtoSd21
                ? ProtoSwordDanceRules.Checker21Ms
                : action == ProtoSd31 ? ProtoSwordDanceRules.Checker31Ms : action == ProtoSd4 ? ProtoSwordDanceRules.Checker4Ms : -1;

        // a checker of the current action exists at the action time nowU (1/3 ms)
        bool ProtoSdChecker(int nowU)
        {
            int a = ProtoNsAction;

            if (ProtoNsGroup != ProtoSdGroup)
            {
                return false;
            }

            return a == ProtoSd11
                || a == ProtoSd31
                || a == ProtoSd21 && nowU >= ProtoSwordDanceRules.Checker21SetMs * 3
                || a == ProtoSd4 && nowU >= ProtoSwordDanceRules.Checker4SetMs * 3;
        }

        void ProtoSdBegin()
        {
            ProtoNsGroup = ProtoSdGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 소드 댄스";
            Emit("ProtoSwordDance", Boss.Position, ProtoSdGroup, -1); // value 10
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoSd0); // Pre: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 90), else Sword_Dance 1 = _0
        }

        void ProtoSdClock(AttackZone c)
        {
            c.Offset = new Vector2(ProtoNsZ, ProtoSdChecker(Math.Max(0, ProtoNsDone)) ? 1 : 0);
            c.TargetId = ProtoNsTarget;
            c.InnerRadius = ProtoSdNum;
            c.RotationDegrees = ProtoSdAngle;
        }

        // ---------------- the group's triggers between (from, now] (1/3 ms), in trigger order; action changes are requests (v197) ----------------
        bool ProtoSdEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            int a = ProtoNsAction;

            if (a == ProtoSd0)
            {
                if (F(0))
                {
                    ProtoSdNum = ProtoSwordDanceRules.NumMax;
                    Emit("ProtoSdInit", Boss.Position, ProtoSdNum, -1);
                } // ON SET ACTION Init (Num = Max) + voice; f0 background Attack_Loop (not built)
                if (F(560))
                { // T0 f3: SET DIRECTION RIGHT / LEFT by c:Map_Center_X, Update_Angle_Right (both), B2 DEST POS
                    var b = EldirPx(Boss.Position);
                    ProtoNsFacing = b.x < ProtoSwordDanceRules.CentreX ? 1 : -1;
                    ProtoSdAngle = (float)ProtoDrilRules.GetAngle(
                        (int)b.x,
                        (int)b.y,
                        (int)ProtoSwordDanceRules.CentreX,
                        (int)ProtoSwordDanceRules.CentreY,
                        1);
                    Emit("ProtoSdDash", Boss.Position, ProtoSdAngle, -1);
                    ProtoMoveTo(
                        new Vector2(ProtoSwordDanceRules.CentreX, ProtoSwordDanceRules.CentreY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50 + 560 * 3,
                        480 * 3,
                        -1);
                }

                if (F(1040))
                {
                    ProtoMoveSelf(
                        0,
                        30,
                        0,
                        MvFrame,
                        false,
                        1040,
                        460); // T2 B4: CHANGE FLOATING HEIGHT 1 (E8) + [FRAME] 6 8 OFFSET 0 0 30 UNIFORM
                }

                if (F(1500))
                {
                    ProtoMoveSelf(0, 90, 1, MvFrame, false, 1500, 640); // T3 B5: [FRAME] 9 12 OFFSET 0 0 90 ACCEL
                }

                if (F(2220))
                {
                    ProtoSdPickTarget(); // T4 f14
                }

                if (F(2300))
                {
                    ProtoSdLaserTargets(); // T5 f15
                }

                if (F(3020))
                {
                    ProtoMoveSelf(0, 0, 1, MvFrame, true, 3020, 780); // T7 B9: CHANGE FLOATING HEIGHT 0 + [FRAME] 24 26 ACCEL USE ZPOS ZERO
                    Emit("ProtoSdUi", Boss.Position, Math.Max(0, Math.Min(ProtoSdNum, ProtoSwordDanceRules.NumMax)), ProtoSdSeatSlot);
                } // T9 B12 NUMBERSET + TARGET CASTING 100
                if (F(ProtoSwordDanceRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoSd1); // T6 f27 Sword_Dance 2
                }

                return false;
            }

            if (a == ProtoSd1)
            {
                if (F(0))
                {
                    ProtoNsRepOn = 1; // T0 -> T1 on
                }

                if (ProtoNsRepOn == 1 && SpPast(from, now, ProtoSwordDanceRules.FaceCheckMs * 3))
                {
                    var t = ProtoSdTargetObj();

                    if (t != null)
                    {
                        ProtoNsFace(t.Position);
                    }
                } // T1 [CHECK TIME] 100 -> CK SET DIRECTION TO CHECKUP
                if (F(1160))
                {
                    ProtoNsRepOn = 0;
                    ProtoSdDashToTarget(-60, 1, 1160, 480);
                    ProtoNsHits = 0;
                } // T2 f3: CK B2 (T1 off) + ME B3 RESET
                if (F(2240))
                {
                    ProtoMoveSelf(60, 0, 1, MvStopUnable | MvFrame, false, 2240, 240); // T5 B6 [FRAME] 9 12
                }

                if (F(3080))
                {
                    ProtoSdDashToTarget(-60, 0, 3080, 170);
                    ProtoNsHits = 0;
                } // T6 f14: CK B7 + B3
                if (F(3250))
                {
                    ProtoMoveSelf(60, 0, 1, MvStopUnable | MvFrame, false, 3250, 180); // T8 B9 [FRAME] 16 18
                }

                if (F(4240))
                {
                    ProtoSdDashToTarget(0, 0, 4240, 170);
                    ProtoNsHits = 0;
                } // T9 f22: CK B10 + B3
                if (F(4410))
                {
                    ProtoMoveSelf(180, 0, 1, MvFrame, true, 4410, 240); // T10 B11 [FRAME] 24 27 ZPOS ZERO (no STOP MOVE UNABLE POS)
                }

                if (F(4650))
                {
                    ProtoNsHits = 0;
                    ProtoNsFacing = -ProtoNsFacing;
                } // T12 B13: RESET, SET DIRECTION REVERSE (+ warning)
                if (F(ProtoSwordDanceRules.Step1Ms))
                {
                    ProtoNsRequest(ProtoSd11); // T16 f34 Sword_Dance 10
                }

                return false;
            }

            if (a == ProtoSd11)
            {
                if (F(0))
                {
                    Emit(
                        "ProtoSdChecker",
                        Boss.Position,
                        ProtoSwordDanceRules.Checker11Ms,
                        -1); // T6 B6 CHECKER CHECK FRAME 6 (+ T0 warning CIRCLE 1000)
                }

                if (F(1120))
                {
                    ProtoRingEffecter(100, 1000, 300, 3); // T3 B3
                }

                if (F(1180) || F(1240) || F(1300))
                {
                    ProtoNsHits = 0; // T5 [FRAME SET] 4 5 6 -> [ATTACKRECT] RESET
                }

                if (F(ProtoSwordDanceRules.Step11Ms))
                {
                    ProtoNsRequest(ProtoSd2); // T4 f10 SET ATTACK ACTION 92
                }

                return false;
            }

            if (a == ProtoSd1P || a == ProtoSd2P || a == ProtoSd3P || a == ProtoSd4P)
            {
                if (F(0))
                {
                    ProtoSdParryCommon();
                }

                if (a == ProtoSd1P)
                {
                    if (F(0))
                    {
                        ProtoMoveSelf(-160, 0, 1, MvStopUnable | MvFrame, true, 0, 470); // [FRAME] 0 4 ACCEL ZPOS ZERO
                    }

                    if (F(ProtoSwordDanceRules.Parry1Ms))
                    {
                        ProtoNsRequest(ProtoSd2); // f6 Sword_Dance 3
                    }
                }
                else if (a == ProtoSd2P)
                {
                    if (F(0))
                    {
                        ProtoMoveSelf(-200, 120, 2, MvStopUnable | MvFrame, false, 0, 800); // [FRAME] 0 3 PARABOLA apex 120
                    }

                    if (F(800))
                    {
                        ProtoMoveSelf(-60, 0, 0, MvStopUnable | MvFrame, false, 800, 220); // [FRAME] 4 5 UNIFORM
                    }

                    if (F(1020))
                    {
                        ProtoMoveSelf(-40, 0, 1, MvStopUnable | MvFrame, true, 1020, 120); // [FRAME] 6 7 ACCEL ZPOS ZERO
                    }

                    if (F(ProtoSwordDanceRules.Parry2Ms))
                    {
                        ProtoNsRequest(ProtoSd3); // f9 Sword_Dance 4
                    }
                }
                else if (a == ProtoSd3P)
                {
                    if (F(0))
                    {
                        ProtoMoveSelf(-200, 120, 2, MvStopUnable | MvFrame, false, 0, 400); // [FRAME] 0 3 PARABOLA apex 120
                    }

                    if (F(400))
                    {
                        ProtoMoveSelf(
                            -120,
                            0,
                            0,
                            MvStopUnable | MvStopChange | MvFrame,
                            false,
                            400,
                            620); // [FRAME] 4 7 UNIFORM STOP WHEN ACTION CHANGE
                    }

                    if (F(800))
                    {
                        ProtoMoveSelf(
                            -40,
                            0,
                            1,
                            MvStopUnable | MvStopChange | MvFrame,
                            true,
                            800,
                            220); // [FRAME] 6 7 -- E5: ignored (the f4 move still runs)
                    }

                    if (F(ProtoSwordDanceRules.Parry3GroggyMs) && ProtoSdNum == 0)
                    {
                        ProtoNsRequest(ProtoSdGroggy); // T9 f5: Num == 0 -> Sword_Dance 14
                    }

                    if (F(ProtoSwordDanceRules.Parry3Ms))
                    {
                        ProtoNsRequest(ProtoSd4); // T2 f9 Sword_Dance 5
                    }
                }
                else
                {
                    if (F(0))
                    {
                        ProtoMoveSelf(-150, 80, 2, MvStopUnable | MvFrame, false, 0, 240); // [FRAME] 0 3 PARABOLA apex 80
                    }

                    if (F(240))
                    {
                        ProtoMoveSelf(
                            -150,
                            0,
                            0,
                            MvStopUnable | MvStopChange | MvFrame,
                            false,
                            240,
                            300); // [FRAME] 4 5 UNIFORM STOP WHEN ACTION CHANGE
                    }

                    if (F(ProtoSwordDanceRules.Parry4GroggyMs) && ProtoSdNum == 0)
                    {
                        ProtoNsRequest(ProtoSdGroggy); // T9 f4: Num == 0 -> Sword_Dance 14
                    }

                    if (F(540))
                    {
                        ProtoMoveSelf(-40, 0, 1, MvStopUnable | MvFrame, true, 540, 520); // [FRAME] 6 7 ACCEL ZPOS ZERO
                    }

                    if (F(ProtoSwordDanceRules.Parry4Ms) && ProtoSdNum > 0)
                    {
                        ProtoNsRequest(ProtoSd5); // T2 f9: Num > 0 -> Sword_Dance 13
                    }
                }

                return false;
            }

            if (a == ProtoSd2)
            {
                if (F(0))
                {
                    ProtoSdDir = NextRandom() % 2u == 0 ? -1 : 1;
                    ProtoSdLine(ProtoSdDir, ProtoSdTargetObj());
                } // T0 Init_Sword_2: rs(-1, 1); T1 B1 / B2 / B3 / B4
                if (F(700))
                { // T2 f3: the line -> Update_Angle_Right / _Left + B5 / B6, then Init_2
                    var l = ProtoSdFirst(NabelObjectiveKind.ProtoSdWarnLine);

                    if (l != null)
                    {
                        var b = EldirPx(Boss.Position);
                        float dx = ProtoSdDir == 1
                            ? 30f
                            : ProtoSwordDanceRules.MapEndRX - 30f,
                            dy = EldirPx(l.Position).y; // Dash_X 30 / c:Map_End_R_X - 30, Dash_Y = t:getY()
                        ProtoSdAngle = (float)ProtoDrilRules.GetAngle((int)b.x, (int)b.y, (int)dx, (int)dy, ProtoSdDir == 1 ? 1 : -1);
                        ProtoNsFacing = ProtoSdDir == 1 ? 1 : -1; // SET DIRECTION RIGHT / LEFT
                        ProtoMoveTo(
                            new Vector2(dx, dy),
                            0,
                            1,
                            MvFrame,
                            ProtoNsTick * 50 + 700 * 3,
                            400 * 3,
                            -1); // [FRAME] 3 6 DEST POS ACCEL ZPOS ZERO
                        double A = l.Hp; // Init_2: Dash_Angle = t:Line_Angle, Dash_Distance 1200
                        double r = A * Math.PI / 180;
                        ProtoSdDistX = BitConverter.DoubleToInt64Bits(1200 * Math.Cos(r));
                        ProtoSdDistY = BitConverter.DoubleToInt64Bits(1200 * -1 * Math.Sin(r));
                        ProtoSdAngle = (float)A;
                        Emit("ProtoSdDash", Boss.Position, ProtoSdAngle, -1); // Boost_00 ROTATE Dash_Angle + 180 (client)
                    }
                }

                if (F(1100))
                { // T4 B9: [FRAME] 7 10 OFFSET Dash_Distance_X _Y UNIFORM USE MY DIRECTION BASE ZPOS ZERO, T9 on
                    var b = EldirPx(Boss.Position);
                    double X = ProtoSdDashX, Y = ProtoSdDashY;
                    ProtoMoveTo(
                        new Vector2(b.x + (float)(ProtoNsFacing > 0 ? X : -X), b.y + (float)Y),
                        0,
                        0,
                        MvFrame,
                        ProtoNsTick * 50 + 1100 * 3,
                        380 * 3,
                        -1);
                    ProtoNsRepOn = 1;
                    ProtoNsBase = now - 150; // [CHECK TIME EX] 50 [IMMEDIATE]
                }

                if (F(1480))
                {
                    ProtoNsRepOn = 0; // T5 B10: T9 off + [FRAME] 11 12 OFFSET X x 0.1, Y x 0.1 ACCEL ZPOS ZERO
                    var b = EldirPx(Boss.Position);
                    double X = ProtoSdDashX * 0.1, Y = ProtoSdDashY * 0.1;
                    ProtoMoveTo(
                        new Vector2(b.x + (float)(ProtoNsFacing > 0 ? X : -X), b.y + (float)Y),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50 + 1480 * 3,
                        120 * 3,
                        -1);
                }

                if (F(ProtoSwordDanceRules.Step2Ms))
                {
                    ProtoNsRequest(ProtoSd21); // T7 f12 Sword_Dance 11
                }

                if (ProtoNsRepOn == 1 && now - ProtoNsBase >= 150)
                {
                    ProtoNsBase += 150;
                    ProtoBottom(EldirPx(Boss.Position), ProtoSwordDanceRules.DroneBottomLoopMs);
                } // T9 -> slash_line_bottom POS 0 0 MAP 0 ARG 1500
                return false;
            }

            if (a == ProtoSd21)
            {
                if (F(0))
                {
                    var t = ProtoSdTargetObj();

                    if (t != null)
                    {
                        ProtoNsFace(t.Position);
                        ProtoSdDrillCircle(t);
                    }
                } // T0 CK B0
                if (F(680))
                { // T1 B1 / CK B2 (CHANGE FLOATING HEIGHT 1 + [FRAME] 4 7 OFFSET 0 0 350 ACCEL TRACE) ; T8 B10 checker
                    var c = ProtoSdFirst(NabelObjectiveKind.ProtoDrillCircle);

                    if (c != null)
                    {
                        ProtoMoveTo(EldirPx(c.Position), c.StartHeight + 350, 1, MvFrame, ProtoNsTick * 50 + 680 * 3, 390 * 3, c.Id);
                    }

                    Emit("ProtoSdChecker", Boss.Position, ProtoSwordDanceRules.Checker21Ms, -1);
                }

                if (F(1070))
                {
                    ProtoMoveSelf(0, 20, 0, MvFrame, false, 1070, 680); // T2 B3 [FRAME] 8 9 own z + 20
                }

                if (F(1750))
                {
                    var c = ProtoSdFirst(NabelObjectiveKind.ProtoDrillCircle);

                    if (c != null)
                    {
                        ProtoMoveTo(EldirPx(c.Position), 0, 0, MvFrame, ProtoNsTick * 50 + 1750 * 3, 160 * 3, -1);
                    }
                } // T3 B4 (FLOATING 0) / CK B5 [FRAME] 10 13 ZPOS ZERO
                if (F(ProtoSwordDanceRules.Step21Ms))
                {
                    ProtoNsRequest(ProtoSd3); // T7 f21 Sword_Dance 4
                }

                return false;
            }

            if (a == ProtoSd3)
            {
                if (F(0))
                {
                    ProtoMoveSelf(-260, 0, 1, MvFrame, true, 0, 170);
                    var t = ProtoSdTargetObj();

                    if (t != null)
                    {
                        ProtoSdWarning(t);
                    }
                } // T0 B0; T1 CK B1 target_warning
                if (F(570))
                {
                    var w = ProtoNsWarning(2);

                    if (w != null)
                    {
                        ProtoNsFace(w.Position);
                        ProtoMoveTo(
                            EldirPx(w.Position),
                            0,
                            2,
                            MvFrame | MvStopChange,
                            ProtoNsTick * 50 + 570 * 3,
                            562 * 3,
                            -1,
                            150f + w.StartHeight);
                    }
                } // T2 CK B2 PARABOLA apex 150
                if (F(1132))
                {
                    ProtoMoveSelf(-120, 70, 2, MvFrame, false, 1132, 350); // T6 B8 [FRAME] 8 12 PARABOLA apex 70
                }

                if (F(ProtoSwordDanceRules.Step3Ms))
                {
                    ProtoNsRequest(ProtoSd31); // T7 f14 Sword_Dance 12
                }

                return false;
            }

            if (a == ProtoSd31)
            {
                if (F(0))
                {
                    Emit("ProtoSdChecker", Boss.Position, ProtoSwordDanceRules.Checker31Ms, -1); // T8 B10 (+ T0 B1 warnings)
                }

                if (F(1000))
                {
                    ProtoMoveSelf(0, 100, 2, MvFrame, false, 1000, 360);
                    ProtoSdDiscs(0, 0);
                } // T1 B2 [FRAME] 5 8 PARABOLA apex 100 + 2 discs
                if (F(1060))
                {
                    ProtoSdDiscs(-20, 20); // T2 B3
                }

                if (F(1120))
                {
                    ProtoSdDiscs(20, -20); // T3 B4
                }

                if (F(ProtoSwordDanceRules.Step31Ms))
                {
                    ProtoNsRequest(ProtoSd4); // T4 f10 Sword_Dance 5
                }

                return false;
            }

            if (a == ProtoSd4)
            {
                for (int k = 0; k < 3; k++)
                {
                    if (F(ProtoSwordDanceRules.Circle4AtMs[k]))
                    {
                        var t = ProtoSdTargetObj();

                        if (t != null)
                        {
                            ProtoSdWarnCircle(
                                t,
                                ProtoSwordDanceRules.Circle4WarnMs[k],
                                ProtoSwordDanceRules.Circle4FollowMs[k],
                                ProtoSwordDanceRules.Circle4Distance,
                                1);
                        }
                    } // T0 / T4 / T6
                    if (F(ProtoSwordDanceRules.Dash4AtMs[k]))
                    {
                        var c = ProtoSdNewest(NabelObjectiveKind.ProtoSdWarnCircle); // T1 / T5 / T7: CK B1 / B7 / B9
                        if (c != null)
                        {
                            var b = EldirPx(Boss.Position);
                            var q = EldirPx(c.Position);
                            ProtoSdAngle = (float)ProtoDrilRules.GetAngle((int)b.x, (int)b.y, (int)q.x, (int)q.y, q.x >= b.x ? 1 : -1);
                            Emit("ProtoSdDash", Boss.Position, ProtoSdAngle, -1);
                            ProtoNsFace(c.Position);
                            ProtoMoveTo(
                                q,
                                0,
                                1,
                                MvFrame,
                                ProtoNsTick * 50 + ProtoSwordDanceRules.Dash4AtMs[k] * 3,
                                ProtoSwordDanceRules.Dash4Ms * 3,
                                c.Id);
                        }
                    }
                }

                if (F(1600))
                {
                    var t = ProtoSdTargetObj();

                    if (t != null)
                    {
                        ProtoNsFace(t.Position);
                    }
                } // T2 CK B3
                if (F(1820) || F(3160) || F(4440))
                {
                    ProtoRingEffecter(100, 700, 300, 3); // T3 B5
                }

                if (F(1920) || F(2000) || F(2100) || F(3260) || F(3340) || F(3440) || F(4540) || F(4620))
                {
                    ProtoNsHits = 0; // T11 [FRAME SET] 10 11 12 22 23 24 33 34
                }

                if (F(ProtoSwordDanceRules.Checker4SetMs))
                {
                    Emit("ProtoSdChecker", Boss.Position, ProtoSwordDanceRules.Checker4Ms, -1); // T8 B10
                }

                if (F(ProtoSwordDanceRules.Step4Ms))
                {
                    ProtoNsRequest(ProtoSdNum == 0 ? ProtoSdGroggy : ProtoSd5); // T12 f37 B16 / B17
                }

                return false;
            }

            if (a == ProtoSd5)
            {
                if (F(0))
                {
                    ProtoSdEndMarks();
                    Emit("ProtoSdUiEnd", Boss.Position, 0, -1); // T0 CK B0; T1 B1 UI end + CIRCLE 2000 red + FLASH (client)
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoSwordDanceManager)
                        {
                            o.Active = false;
                        }
                    }
                } // T7 CK B7 DESTROY
                if (F(1480))
                {
                    ProtoRingEffecter(600, 2000, 300, 3); // T4 B4
                }

                if (F(1580) || F(1710) || F(1840))
                {
                    ProtoNsHits = 0; // T2 [FRAME SET] 6 8 10
                }

                if (F(ProtoSwordDanceRules.Step5Ms))
                {
                    ProtoNsRequest(ProtoNsOff); // T6 f15 Attack_Mode_OnOff 1
                }

                return false;
            }

            if (a == ProtoSdGroggy)
            {
                if (F(0))
                {
                    Emit("ProtoSdUiEnd", Boss.Position, 1, -1); // T0 B0: NUMBERSET END, TARGET CASTING CANCEL, REMOVE PATTERN UI, effects
                }

                if (F(ProtoSwordDanceRules.GroggyAtMs))
                { // T1 B1 (TARGET CASTING 10000 + APPENDAGE), T2 CK B2 (End), T4 background (not built)
                    NabelVulnerableUntilTick = TickIndex + MsTicks(ProtoSwordDanceRules.GroggyAppendageMs);
                    EldirGroggyUntil = NabelVulnerableUntilTick;
                    EldirGroggyRatePct = ProtoSwordDanceRules.GroggyRatePct;
                    Boss.PatternName = "소드 댄스 파훼 · 그로기 (받는 피해 " + EldirGroggyRatePct + "%)";
                    Emit("ProtoSdGroggy", Boss.Position, EldirGroggyRatePct, -1);
                    ProtoSdEndMarks();
                }

                if (F(ProtoSwordDanceRules.GroggyEndAtMs))
                {
                    Emit("ProtoSdGroggyEnd", Boss.Position, 0, -1); // T3 f17 Groggy_End; T5 background SET STAND ACTION
                }

                if (F(ProtoSwordDanceRules.GroggyMs))
                {
                    ProtoNsEnd();
                    Emit("ProtoNormalSlashEnd", Boss.Position, ProtoSdGroup, -1);
                    return true;
                } // reading [미확인 3]
                return false;
            }

            return false;
        }

        // the ANI attack shapes of the current frame (after the pass)
        void ProtoSdShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            int a = ProtoNsAction;
            int cue = ProtoSdChecker(now) ? 2 : 0;

            if (a == ProtoSd1)
            {
                if (In(2240, 2360))
                {
                    ProtoNsBossShape(1, ProtoSwordDanceRules.Slash1a, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, 0);
                }
                else if (In(3250, 3370))
                {
                    ProtoNsBossShape(1, ProtoSwordDanceRules.Slash1b, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, 0);
                }
                else if (In(4410, 4530))
                {
                    ProtoNsBossShape(1, ProtoSwordDanceRules.Slash1c, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, 0);
                }
                else if (In(5430, 5550))
                {
                    ProtoNsBossShape(1, ProtoSwordDanceRules.Slash1a, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, 0);
                }
            }
            else if (a == ProtoSd11 && In(1120, 1360))
            {
                ProtoNsBossShape(1, ProtoSwordDanceRules.Big11, ProtoSwordDanceRules.CounterBonus, ProtoSdCounterHit, cue);
            }
            else if (a == ProtoSd2 && In(1100, 1480))
            {
                ProtoNsBossShape(0, ProtoSwordDanceRules.Box2, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, 0);
            }
            else if (a == ProtoSd21 && In(1910, 2230))
            {
                ProtoNsBossShape(1, ProtoSwordDanceRules.Drop21, ProtoSwordDanceRules.CounterBonus, ProtoSdCounterHit, cue);
            }
            else if (a == ProtoSd3 && In(1072, 1412))
            {
                ProtoNsBossShape(2, ProtoSwordDanceRules.Sphere3, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, 0);
            }
            else if (a == ProtoSd31 && In(1000, 1240))
            {
                ProtoNsBossShape(1, ProtoSwordDanceRules.Jump31, ProtoSwordDanceRules.CounterBonus, ProtoSdCounterHit, cue);
            }
            else if (a == ProtoSd4 && (In(1820, 2100) || In(3160, 3440) || In(4440, 4720)))
            {
                ProtoNsBossShape(1, ProtoSwordDanceRules.Spin4, ProtoSwordDanceRules.SlashBonus, ProtoSdSlashHit, cue);
            }
            else if (a == ProtoSd5 && In(1480, 1910))
            {
                ProtoNsBossShape(1, ProtoSwordDanceRules.Ex5, ProtoSwordDanceRules.ExBonus, ProtoSdExHit, 0);
            }
        }

        // a violet Sword_Dance hit parried by the existing guard branch (called from DamagePlayer): [ON CHARACTER PARRYING SUCCESS] handlers (E1) of
        //  the current action, then the perfect checker's branch
        void ProtoSdParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoSdGroup || z.SourceAction != ProtoNsSrc)
            {
                return;
            }

            int a = ProtoNsAction;
            var p = ProtoNsPlayerById(z.TargetId);

            if (p != null)
            {
                if (a == ProtoSd1)
                {
                    ProtoSdPull(p, ProtoSwordDanceRules.PullSpeed1);
                    ProtoMoveSelf(-50, 0, 1, MvStopUnable, true, -1, 100);
                } // T15 CK B16 / ME B17 [TIME] 100
                else if (a == ProtoSd2)
                {
                    ProtoSdPull(p, ProtoSwordDanceRules.PullSpeed1);
                    ProtoMoveSelf(-80, 0, 1, MvStopUnable, true, -1, 100);
                } // T6 CK B11 / ME B12
                else if (a == ProtoSd3)
                {
                    ProtoSdPull(p, ProtoSwordDanceRules.PullSpeed1); // T8 CK B10
                }
                else if (a == ProtoSd4)
                {
                    ProtoSdPull(p, ProtoSwordDanceRules.PullSpeed4);
                    ProtoMoveSelf(-20, 0, 1, MvStopUnable, true, -1, 250);
                } // T10 CK B13 / ME B14 [TIME] 250
                  // _1_1 / _2_1 / _3_1: CHARACTER PARRYING ADD COUNT 1 only (not built)
            }

            int to = ProtoSdParryAction(a, ProtoSdChecker(Math.Max(0, ProtoNsDone)));

            if (to < 0)
            {
                return;
            }

            ProtoNsParries++;
            Emit("ProtoSdParry", Boss.Position, to, p != null ? p.Id : -1); // target = the parrying player
            ProtoNsEnter(to); // SET GROUP ACTION Sword_Dance 6 / 7 / 8 / 9
        }

        static int ProtoSdParryAction(int a, bool checker) => !checker
            ? -1
            : a == ProtoSd11 ? ProtoSd1P : a == ProtoSd21 ? ProtoSd2P : a == ProtoSd31 ? ProtoSd3P : a == ProtoSd4 ? ProtoSd4P : -1;

        // QA (PROJECT_DAWN_QA_PROTO_ATTACK "89p"): the perfect parry at the checker moment (ProtoQaForcedParry)
        void ProtoSdQaParry()
        {
            int to = ProtoSdParryAction(ProtoNsAction, true);

            if (to < 0)
            {
                return;
            }

            ProtoNsParries++;
            Emit("ProtoSdParry", Boss.Position, to, -1);
            ProtoNsEnter(to);
        }

        void ProtoSdParryCommon()
        { // Update_Parry + [NEUTRALIZE SHIELD GAUGE CHANGE] % -3 (+ sounds, FLASH, SHAKING, Counter_Effect: client)
            ProtoSdNum = Math.Max(0, Math.Min(ProtoSdNum - 1, ProtoSwordDanceRules.NumMax));

            if (Boss.StaggerTime <= 0f)
            {
                Boss.Stagger = Math.Min(100f, Boss.Stagger + 3f);
                ProtoSdClampGauge();
            }

            Emit("ProtoSdParryBranch", Boss.Position, ProtoSdNum, -1);
        }
        // ---------------- helpers ----------------
        int ProtoSdSeatSlot => ProtoSdSeat >= 0 && ProtoSdSeat < Players.Count ? ProtoSdSeat : -1;

        bool ProtoSdInRoom(PlayerState p) => p != null && !p.Departed && p.RoomId == BossRoom;

        NabelObjective ProtoSdFirst(NabelObjectiveKind k)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == k)
                {
                    return o;
                }
            }

            return null;
        }

        NabelObjective ProtoSdNewest(NabelObjectiveKind k)
        {
            NabelObjective r = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == k && (r == null || o.Id > r.Id))
                {
                    r = o;
                }
            }

            return r;
        }

        // [WHICH PASSIVE] IS INDEX 109130387 -- the owner party's target_sworddance (12-player interfere: every party has one, user decision
        //  2026-12-06; the boss's dashes / warnings follow the owner party's, guests are hit by area)
        NabelObjective ProtoSdTargetObj()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoSdTarget && ProtoSdOwnerObj(o))
                {
                    return o;
                }
            }

            return null;
        }

        bool ProtoSdOwnerObj(NabelObjective o) => !InterfereRoster
            || PartyOfSlot(o.Variant) == InterfereOwnerParty; // Variant = Target_Seat (a slot of its party)
        int ProtoSdObjParty(NabelObjective o) => InterfereRoster ? PartyOfSlot(o.Variant) : 0;

        NabelObjective ProtoSdTargetOf(int ownerId)
        {
            NabelObjective first = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.ProtoSdTarget)
                {
                    continue;
                }

                if (first == null)
                {
                    first = o;
                }

                if (o.OwnerId == ownerId && ownerId >= 0)
                {
                    return o;
                }
            }

            return first;
        }

        PlayerState ProtoSdRandomIn(int party)
        { // ProtoNsRandomPlayer inside one party
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (ProtoNsAlive(Players[i]) && InParty(Players[i], party))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                if (ProtoNsAlive(Players[i]) && InParty(Players[i], party) && k-- == 0)
                {
                    return Players[i];
                }
            }

            return null;
        }

        // faces target_sworddance and dashes to OFFSET (off, 0) of its position at the start (USE MY DIRECTION BASE, ZPOS ZERO, STOP MOVE UNABLE POS)
        void ProtoSdDashToTarget(float off, int type, int startMs, int lenMs)
        {
            var t = ProtoSdTargetObj();

            if (t == null)
            {
                return;
            }

            var b = EldirPx(Boss.Position);
            var q = EldirPx(t.Position);
            int k = q.x >= b.x ? 1 : -1;
            ProtoSdAngle = (float)ProtoDrilRules.GetAngle((int)b.x, (int)b.y, (int)q.x, (int)q.y, k);
            Emit("ProtoSdDash", Boss.Position, ProtoSdAngle, -1); // Update_Angle_Right / _Left
            ProtoNsFace(t.Position);
            ProtoMoveTo(
                new Vector2(q.x + (ProtoNsFacing > 0 ? off : -off), q.y),
                0,
                type,
                MvStopUnable | MvFrame,
                ProtoNsTick * 50 + startMs * 3,
                lenMs * 3,
                -1);
        }

        // _0 f14: [WHICH] [PLAYER] (dead ones too, spec 2) GET TARGET RANDOM 1 -> Target_Update + CK B6 target_sworddance (POS TARGET 0 TARGET 1 TARGET 0,
        //  FOLLOWING TARGET 1 1 1)
        //  2026-12-06 user decision (12-player interfere): one target PER PARTY (up to 3) -- the owner party's first (the original draw), then every
        //  other present party draws among its own in-room players (extra draws only with guests present)
        void ProtoSdPickTarget()
        {
            int own = InterfereOwnerParty, n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (ProtoSdInRoom(Players[i]) && InParty(Players[i], own))
                {
                    n++;
                }
            }

            if (n > 0)
            {
                int k = (int)(NextRandom() % (uint)n);
                PlayerState t = null;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (ProtoSdInRoom(Players[i]) && InParty(Players[i], own) && k-- == 0)
                    {
                        t = Players[i];
                        break;
                    }
                }

                ProtoSdSeat = t.Id;
                ProtoNsTarget = t.Id;
                ProtoSdSpawnTarget(t, false);
            }

            int gm = GuestPartyMask;

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((gm >> q & 1) == 0)
                {
                    continue;
                }

                int m = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (ProtoSdInRoom(Players[i]) && InParty(Players[i], q))
                    {
                        m++;
                    }
                }

                if (m == 0)
                {
                    continue;
                }

                int k = (int)(NextRandom() % (uint)m);
                PlayerState t = null;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (ProtoSdInRoom(Players[i]) && InParty(Players[i], q) && k-- == 0)
                    {
                        t = Players[i];
                        break;
                    }
                }

                SetSdSeat(q, t.Id);
                ProtoSdSpawnTarget(t, true);
            }
        }

        void ProtoSdSpawnTarget(PlayerState t, bool guest)
        {
            var q = EldirPx(t.Position);
            var o = EldirSpawn(NabelObjectiveKind.ProtoSdTarget, EldirMap(q.x, q.y + 1), t.Id);
            o.TrackingOffset = new Vector2(0, 1);
            o.ArcHeight = 1;
            o.StartHeight = t.JumpHeight * ProtoSlashRules.HeightPx;
            o.State = 0;
            o.Progress = 0;
            o.Variant = guest ? t.Id : 0;
            o.Direction = ProtoNsFacing;
            Emit("ProtoSdTarget", o.Position, o.Id, t.Id);
        }

        bool ProtoSdIsTarget(PlayerState p) => p.Id == SdSeatOf(PartyOf(p)); // seatIndex == its party's Targetseat
                                                                             // _0 f15: [WHICH PLAYER] (alive, in the room) FILTER seatIndex != Targetseat -> laser_sworddance_target each (POS TARGET 0 TARGET 1 MAP 0, FOLLOWING 1 1 0)
        void ProtoSdLaserTargets()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsAlive(p) || ProtoSdIsTarget(p))
                {
                    continue;
                }

                var q = EldirPx(p.Position);
                var o = EldirSpawn(NabelObjectiveKind.ProtoSdLaserTarget, EldirMap(q.x, q.y + 1), p.Id);
                o.TrackingOffset = new Vector2(0, 1);
                o.ArcHeight = 0;
                o.StartHeight = 0;
                o.State = 0;
                o.Progress = 0;
                o.Variant = 0;
                o.Counter = -1;
                o.Required = 0;
                o.Direction = ProtoNsFacing;
                Emit("ProtoSdLaserTarget", o.Position, o.Id, p.Id);
            }
        }

        // SET CUSTOM ACTION 1 on every laser_sworddance_target (End: DESTROY at once), target_sworddance (End) and laser_tracer_bottom (End)
        void ProtoSdEndMarks()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.ProtoSdLaserTarget)
                {
                    o.Active = false;
                    Emit("ProtoSdLaserTargetEnd", o.Position, o.Id, -1);
                }
                else if (o.Kind == NabelObjectiveKind.ProtoSdTarget && o.State != 2)
                {
                    EldirState(o, 2);
                }
                else if (o.Kind == NabelObjectiveKind.ProtoLaserBottom && o.State != 2)
                {
                    EldirState(o, 2);
                }
            }
        }

        // the followed player's position (+ offset; z when the z axis is followed)
        void ProtoSdFollow(NabelObjective o)
        {
            if (o.OwnerId < 0)
            {
                return;
            }

            var p = ProtoNsPlayerById(o.OwnerId);

            if (p == null || p.Departed)
            {
                return;
            }

            var q = EldirPx(p.Position);
            o.Position = EldirMap(q.x + o.TrackingOffset.x, q.y + o.TrackingOffset.y);

            if (o.ArcHeight == 1f)
            {
                o.StartHeight = p.JumpHeight * ProtoSlashRules.HeightPx;
            }
        }

        PlayerState ProtoSdParent(NabelObjective o)
        {
            if (o.OwnerId < 0)
            {
                return null;
            }

            var p = ProtoNsPlayerById(o.OwnerId);
            return ProtoSdInRoom(p) ? p : null;
        } // [WHICH] [MOVE PARENT] (E10)
          // objects created on target_sworddance with FOLLOWING TARGET (Counter = its id) take its x / y while they still follow
        void ProtoSdCarry(NabelObjective t)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Counter != t.Id || o.State != 0)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.ProtoDrillCircle
                    || o.Kind == NabelObjectiveKind.ProtoTargetWarning
                    || o.Kind == NabelObjectiveKind.ProtoSdWarnCircle)
                {
                    var q = EldirPx(t.Position);
                    o.Position = EldirMap(q.x, q.y);
                }
            }
        }

        // ---------------- target_sworddance (Kind ProtoSdTarget, 109130387; no judgement) ----------------
        // OwnerId = the move parent (player, -1 none); TrackingOffset = the kept x / y offset; ArcHeight = 1 while z is followed (Start's FOLLOWING
        //  1 1 1), 0 after a reassignment (WITH AXIS 1 1 0); Variant = o:Target_Seat; State 0 Target_Object_SwordDance_Start (720), 1 _Loop,
        //  2 Target_Object_End (720 -> DESTROY); Progress = Start's f0 done / Loop: 0 = T0 on, 1 = T1 on (looking for the closest player).
        void UpdateProtoSdTarget(NabelObjective o)
        {
            int a = ProtoObjAge(o);
            ProtoSdFollow(o);

            if (o.State == 0)
            {
                if (o.Progress == 0)
                {
                    o.Progress = 1;
                    var p = ProtoSdParent(o);

                    if (p != null)
                    {
                        o.Variant = p.Id;
                    }
                } // T1 [FRAME] 0: Init (Target_Seat) + CK B2 ADD COUNT (not built) / Init_Non; B1 effects
                if (a >= ProtoSwordDanceRules.TargetStartMs * 3)
                {
                    EldirState(o, 1);
                    o.Progress = 0;
                    a = 0;
                }
                else
                {
                    ProtoSdCarry(o);
                    return;
                } // T0 [FRAME] 1 -> Loop
            }

            if (o.State == 1)
            {
                if (o.Progress == 0 && ProtoCheckTime(a, ProtoSwordDanceRules.TargetParentCheckMs * 3) && ProtoSdParent(o) == null)
                {
                    o.Progress = 1;
                    o.OwnerId = -1;
                } // T0: no move parent -> T1 on, REMOVE MOVE PARENT
                if (o.Progress == 1)
                { // T1: [WHICH PLAYER] GET TARGET 1 DISTANCE LOW -> TELEPORT POS TARGET 0 TARGET 1 TARGET 0 [MOVE ME] + SET MOVE PARENT, T0 on
                    var c = EldirPx(o.Position);
                    PlayerState best = null;
                    int bd = int.MaxValue;
                    int party = ProtoSdObjParty(o);

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!ProtoNsAlive(p) || !InParty(p, party))
                        {
                            continue;
                        }

                        int d = EldirSprayRules.Distance(c, EldirPx(p.Position));

                        if (d < bd)
                        {
                            bd = d;
                            best = p;
                        }
                    }

                    if (best != null)
                    {
                        var q = EldirPx(best.Position);
                        o.Position = EldirMap(q.x, q.y + 1);
                        o.StartHeight = best.JumpHeight * ProtoSlashRules.HeightPx;
                        o.OwnerId = best.Id;
                        o.TrackingOffset = new Vector2(0, 1);
                        o.Progress = 0;
                    }
                }

                var mp = ProtoSdParent(o);

                if (mp == null || mp.Hp <= 0)
                { // T3: [WHICH] [MOVE PARENT] FILTER t:isDead() != 1, CHECKED NO < 1 -> T4
                    bool owner = ProtoSdOwnerObj(o);
                    var r = InterfereRoster
                        ? ProtoSdRandomIn(ProtoSdObjParty(o))
                        : ProtoNsRandomPlayer(); // [WHICH PLAYER] FILTER isDead != 1 GET TARGET RANDOM 1 (its party)
                    if (r != null)
                    {
                        var q = EldirPx(r.Position);
                        o.Variant = r.Id;
                        o.Position = EldirMap(q.x, q.y);
                        o.StartHeight = 0;
                        o.OwnerId = r.Id;
                        o.TrackingOffset = Vector2.zero;
                        o.ArcHeight = 0;
                        o.Progress = 0; // CK B4 TELEPORT 0 0 MAP 0 + WITH AXIS 1 1 0
                        if (owner && ProtoNsGroup == ProtoSdGroup)
                        {
                            ProtoNsTarget = r.Id;
                        }

                        Emit("ProtoSdRetarget", o.Position, o.Id, r.Id);
                    } // + boss CK B7: TARGET CASTING again with the new Target_Seat (client)
                    else
                    {
                        o.Active = false;
                        Emit("ProtoSdNoTarget", o.Position, o.Id, -1); // ME B5 DESTROY + boss CK B6 SET ATTACK ACTION 103
                        if (owner && ProtoNsGroup == ProtoSdGroup && ProtoNsAction != ProtoSd5)
                        {
                            ProtoNsEnter(ProtoSd5); // a guest party's mark just ends
                        }

                        return;
                    }
                }

                ProtoSdCarry(o);
                return;
            }

            if (a >= ProtoSwordDanceRules.TargetEndMs * 3)
            {
                o.Active = false; // Target_Object_End: DESTROY at 720
            }
        }

        // ---------------- laser_sworddance_target (Kind ProtoSdLaserTarget, 109130389; no judgement) ----------------
        // OwnerId = the move parent (player, -1 none); TrackingOffset; Variant = o:Target_Seat; Counter = its laser_sworddance (-1 none); State 0
        //  Target_SwordDance_Start, 1 _Loop (End = DESTROY at once); Progress = Start's LIMIT 1 done / Loop 0 = T1 on, 1 = T2 on; Required = T2's base.
        void UpdateProtoSdLaserTarget(NabelObjective o)
        {
            int a = ProtoObjAge(o);
            ProtoSdFollow(o);

            if (o.State == 0)
            {
                if (o.Progress == 0)
                {
                    var p = ProtoSdParent(o);

                    if (p != null)
                    {
                        o.Progress = 1;
                        o.Variant = p.Id; // T0 [LIMIT] 1 + MOVE PARENT -> Init_Target + laser_sworddance (POS 0 0 MAP 0, ARG o:getObjectID())
                        var d = EldirSpawn(NabelObjectiveKind.ProtoSdDrone, o.Position, o.Id);
                        d.StartHeight = 0;
                        d.State = 0;
                        d.Direction = o.Direction;
                        d.Progress = 0;
                        d.Variant = 0;
                        d.NextActionTick = 0;
                        d.Counter = 0;
                        d.Required = 0;
                        d.TrackingOffset = Vector2.zero;
                        o.Counter = d.Id;
                        Emit("ProtoSdDrone", d.Position, d.Id, -1);
                    }
                }

                if (a > ProtoSwordDanceRules.LaserTargetStartMs * 3)
                {
                    EldirState(o, 1);
                    o.Progress = 0;
                    a = 0;
                }
                else
                {
                    return; // T1 [LIMIT] 1 [CHECK TIME] 720 -> Loop
                }
            }

            if (o.Progress == 0 && ProtoCheckTime(a, ProtoSwordDanceRules.LaserTargetCheckMs * 3) && ProtoSdParent(o) == null)
            {
                o.Progress = 1;
                o.OwnerId = -1;
                o.Required = a;
            } // T1 [CHECK TIME] 100: no move parent -> T2 on
            if (o.Progress == 1 && a - o.Required > ProtoSwordDanceRules.LaserTargetSearchMs * 3)
            {
                o.Required += ProtoSwordDanceRules.LaserTargetSearchMs * 3; // T2 [CHECK TIME] 500: seatIndex == Target_Seat
                var p = ProtoNsPlayerById(o.Variant);

                if (ProtoSdInRoom(p))
                {
                    var q = EldirPx(p.Position);
                    o.Position = EldirMap(q.x, q.y);
                    o.OwnerId = p.Id;
                    o.TrackingOffset = Vector2.zero;
                    o.Progress = 0;
                }
            } // TELEPORT 0 0 MAP 0 + WITH AXIS 1 1 0
            var t = ProtoSdTargetOf(o.OwnerId); // T3: target_sworddance with the same move parent -> SET CUSTOM ACTION 1 (End: DESTROY)
            if (t != null && o.OwnerId >= 0 && t.OwnerId == o.OwnerId && ProtoSdParent(o) != null)
            {
                o.Active = false;
                Emit("ProtoSdLaserTargetEnd", o.Position, o.Id, -1);
            }
        }

        // ---------------- laser_sworddance (Kind ProtoSdDrone, 109130388) ----------------
        // OwnerId = Target_ID (its laser_sworddance_target's object id -- not a player); TrackingOffset = the velocity (px / s, map axes); State 0
        //  Laser_SwordDance_Start, 1 _Loop; Required = Start's shot done (1); Loop: NextActionTick = crack firings (T1), Variant = hit firings (T2),
        //  Counter = T3's base (1/3 ms of Loop age), Progress 0 = T3 / T4 on (tracking), 1 = T5 on (stopped).
        void UpdateProtoSdDrone(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (o.Required == 0 && a > ProtoSwordDanceRules.DroneShotMs * 3)
                {
                    o.Required = 1;
                    Emit("ProtoSdDroneShot", o.Position, o.Id, -1);
                } // T1 [LIMIT] 1 [CHECK TIME] Waiting_Time - 300
                if (a > ProtoSwordDanceRules.DroneWaitMs * 3)
                {
                    EldirState(o, 1);
                    o.Progress = 0;
                    o.NextActionTick = 0;
                    o.Variant = 0;
                    o.Counter = 0;
                    a = 0;
                }
                else
                {
                    return; // T2 [CHECK TIME] Waiting_Time -> Loop
                }
            }

            if (a > 0 && (o.TrackingOffset.x != 0 || o.TrackingOffset.y != 0))
            {
                int dt = SpTickMs(TickIndex);
                var p = EldirPx(o.Position);
                o.Position = EldirMap(p.x + ProtoVelStep(o.TrackingOffset.x, dt), p.y + ProtoVelStep(o.TrackingOffset.y, dt));
            } // the move component (E9)
            var tgt = ProtoNsObject(o.OwnerId);
            bool hasT = tgt != null && tgt.Kind == NabelObjectiveKind.ProtoSdLaserTarget;

            if (o.NextActionTick * ProtoSwordDanceRules.DroneBottomMs * 3 <= a)
            {
                o.NextActionTick++;
                ProtoSdBottom(o);
            } // T1 [CHECK TIME EX] Bottom_Term [IMMEDIATE]
            if (o.Variant * ProtoSwordDanceRules.DroneHitMs * 3 <= a)
            {
                o.Variant++; // T2 [CHECK TIME EX] 200 [IMMEDIATE]: [WHICH ENEMY] [DISTANCE] <= 40 [IS DAMAGE ENABLE] 1 -> APPEND HIT
                var c = EldirPx(o.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!ProtoNsCanTouch(p, 0))
                    {
                        continue;
                    }

                    if (EldirSprayRules.Distance(c, EldirPx(p.Position)) <= ProtoSwordDanceRules.DroneHitDistance)
                    {
                        ProtoNsHit(p, ProtoSwordDanceRules.LaserBonus, ProtoSdLaserHit, 0);
                    }
                }
            }

            if (o.Progress == 0 && a - o.Counter >= 0)
            {
                o.Counter += ProtoSwordDanceRules.DroneMoveMs * 3; // T3 [CHECK TIME EX] 200 [IMMEDIATE] -> CK MOVE TO TARGET ACTION XY SPEED 100 100
                if (hasT)
                {
                    var c = EldirPx(o.Position);
                    var q = EldirPx(tgt.Position);
                    double th = Math.Atan2(q.y - c.y, q.x - c.x) * 180 / Math.PI;

                    if (th < 0)
                    {
                        th += 360;
                    }

                    o.TrackingOffset = new Vector2(
                        (float)(EldirMissileRules.Cos(th) * ProtoSwordDanceRules.DroneSpeedX),
                        (float)(EldirMissileRules.Sin(th) * ProtoSwordDanceRules.DroneSpeedY));
                }
            }

            if (o.Progress == 0
                && hasT
                && EldirSprayRules.Distance(EldirPx(o.Position), EldirPx(tgt.Position)) <= ProtoSwordDanceRules.DroneStop)
            {
                o.TrackingOffset = Vector2.zero;
                o.Progress = 1;
            } // T4 -> SET SPEED 0 0, T5 on
            else if (o.Progress == 1
                && hasT
                && EldirSprayRules.Distance(EldirPx(o.Position), EldirPx(tgt.Position)) > ProtoSwordDanceRules.DroneStop)
            {
                o.Progress = 0; // T5 -> T3 / T4 on
            }

            if (a > ProtoSwordDanceRules.DroneTraceMs * 3 || a > ProtoSwordDanceRules.DroneGoneMs * 3 && !hasT)
            {
                o.TrackingOffset = Vector2.zero;
                o.Active = false;
                Emit("ProtoSdDroneEnd", o.Position, o.Id, -1);
            } // T6 / T7 (E4) -> DESTROY
        }

        // laser_tracer_bottom (Laser_Surge's object) from the drone: POS 0 0 MAP 0, ARG 1500 (Loop_Time)
        void ProtoSdBottom(NabelObjective d)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoLaserBottom, d.Position, -1);
            o.Direction = d.Direction;
            o.StartHeight = 0;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = -1;
            o.Required = ProtoSwordDanceRules.DroneBottomLoopMs;
            o.OwnerId = d.Id;
        }

        // ---------------- sworddance_warning_line (Kind ProtoSdWarnLine, 109130391; no judgement) ----------------
        // Position = the box origin (fixed); Direction = FIX DIRECTION; Required = Warning_Time; Progress = Follow_Time; MaxHp = Distance_Height
        //  (length); Variant = Distance_Width; Counter = Target_ID (target_sworddance's id, 0 none); Hp = o:Line_Angle (the value the boss reads);
        //  ArcHeight = the drawn box angle (map atan2 towards the target while age <= Follow_Time, direction forced right); State 0 before T0,
        //  1 T1 on, 2 angle fixed. DESTROY past Warning_Time + 500.
        void ProtoSdLine(int dir, NabelObjective target)
        {
            float x = dir == 1 ? -30f : ProtoSwordDanceRules.MapEndRX - 30f,
                y = ProtoNsRr(
                (int)ProtoSwordDanceRules.CentreY - 50,
                (int)ProtoSwordDanceRules.CentreY + 50);
            var o = EldirSpawn(NabelObjectiveKind.ProtoSdWarnLine, EldirMap(x, y), -1);
            o.Direction = dir == 1 ? 1 : -1;
            o.Required = ProtoSwordDanceRules.LineWarnMs;
            o.Progress = ProtoSwordDanceRules.LineFollowMs;
            o.MaxHp = ProtoSwordDanceRules.LineLength;
            o.Variant = ProtoSwordDanceRules.LineWidth;
            o.Counter = target != null ? target.Id : 0;
            o.State = 0;
            o.StartHeight = 0;
            o.Hp = 0;
            o.ArcHeight = 0;
        }

        void UpdateProtoSdWarnLine(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;
            var c = EldirPx(o.Position);
            var t = o.Counter != 0 ? ProtoNsObject(o.Counter) : null;

            if (o.State == 0)
            { // T0 [LIMIT] 1: Update_Angle + CK B0 (T1 on) / Update_Angle_0 + ME B1
                if (t != null)
                {
                    var q = EldirPx(t.Position);
                    o.Hp = (float)ProtoDrilRules.GetAngle((int)c.x, (int)c.y, (int)q.x, (int)q.y, o.Direction > 0 ? 1 : -1);
                    o.State = 1;
                }
                else
                {
                    o.Hp = 0;
                    o.State = 2;
                }

                Emit("ProtoSdWarnLine", o.Position, o.Hp, -1);
            }

            if (o.State == 1)
            {
                if (t != null && life <= o.Progress * 3)
                {
                    var q = EldirPx(t.Position);
                    o.ArcHeight = -(float)Math.Atan2(q.y - c.y, q.x - c.x) * 57.29578f;
                } // [TIME FOR BOX ANGLE TO FOLLOW TARGET]
                if (life >= o.Progress * 3)
                {
                    if (t != null)
                    {
                        var q = EldirPx(t.Position);
                        o.Hp = (float)ProtoDrilRules.GetAngle((int)c.x, (int)c.y, (int)q.x, (int)q.y, o.Direction > 0 ? 1 : -1);
                    }

                    o.State = 2;
                } // T1 [CHECK TIME EX] Follow_Time [REPEAT] 1
            }

            if (life > (o.Required + ProtoSwordDanceRules.WarnDestroyAddMs) * 3)
            {
                o.Active = false; // T2 [CHECK TIME] Warning_Time + 500 -> DESTROY
            }
        }

        // ---------------- sworddance_warning_circle (Kind ProtoSdWarnCircle, 109130390; no judgement) ----------------
        // Counter = the followed target_sworddance id; Required = Warning_Time; Progress = Follow_Time; MaxHp = Distance; Hp = Distance_In = D x (F / W)
        //  (double); Variant = Parry_On (1 violet); State 0 following, 1 stopped. Outer CIRCLE gauge Warning_Time + POST 1000, inner Follow_Time +
        //  POST 100 BG ALPHA 0. DESTROY past Warning_Time + 500.
        void ProtoSdWarnCircle(NabelObjective t, int warnMs, int followMs, int distance, int parry)
        {
            var q = EldirPx(t.Position);
            var o = EldirSpawn(NabelObjectiveKind.ProtoSdWarnCircle, EldirMap(q.x, q.y), -1);
            o.Counter = t.Id;
            o.Required = warnMs;
            o.Progress = followMs;
            o.MaxHp = distance;
            o.Hp = (float)(distance * ((double)followMs / warnMs));
            o.Variant = parry;
            o.State = 0;
            o.StartHeight = 0;
            o.Direction = ProtoNsFacing;
            Emit("ProtoSdWarnCircle", o.Position, warnMs, -1);
        }

        void UpdateProtoSdWarnCircle(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;

            if (o.State == 0 && life >= o.Progress * 3)
            {
                EldirState(o, 1); // T1 [CHECK TIME EX] Follow_Time -> REMOVE MOVE PARENT
            }

            if (life > (o.Required + ProtoSwordDanceRules.WarnDestroyAddMs) * 3)
            {
                o.Active = false; // T2 [CHECK TIME] Warning_Time + 500 -> DESTROY
            }
        }

        // drill_circle (Dril_Drop's object, UpdateProtoDrillCircle) on target_sworddance: ARG 1910 1310 600 1; it follows target_sworddance (Counter),
        //  not a player (OwnerId -1)
        void ProtoSdDrillCircle(NabelObjective t)
        {
            var q = EldirPx(t.Position);
            var o = EldirSpawn(NabelObjectiveKind.ProtoDrillCircle, EldirMap(q.x, q.y), -1);
            o.Required = ProtoSwordDanceRules.DrillWarnMs;
            o.Progress = ProtoSwordDanceRules.DrillFollowMs;
            o.MaxHp = ProtoSwordDanceRules.DrillDistance;
            o.Hp = (float)(ProtoSwordDanceRules.DrillDistance * ((double)ProtoSwordDanceRules.DrillFollowMs / ProtoSwordDanceRules.DrillWarnMs));
            o.Variant = 1;
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.StartHeight = 0;
            o.Counter = t.Id;
            Emit("ProtoDrillCircle", o.Position, 1, -1);
        }

        // target_warning (NS 4-4) on target_sworddance: ARG 2 1090 590 500 1 1 (Warning_ID 2, violet); follows target_sworddance (Counter)
        void ProtoSdWarning(NabelObjective t)
        {
            var q = EldirPx(t.Position);
            var o = EldirSpawn(NabelObjectiveKind.ProtoTargetWarning, EldirMap(q.x, q.y), -1);
            o.Variant = 2;
            o.Progress = 1;
            o.Required = ProtoSwordDanceRules.TwWarnMs;
            o.Hp = ProtoSwordDanceRules.TwFollowMs;
            o.MaxHp = ProtoSwordDanceRules.TwDistance;
            o.State = 0;
            o.StartHeight = 0;
            o.Counter = t.Id;
            Emit("ProtoTargetWarning", o.Position, 2, -1);
        }

        // _3_1: two slash_line_discs at the boss (POS 0 0 MAP 0), USE MY DIRECTION (angle a) / USE MY REVERSE DIRECTION (angle b), ARG 700 x 1500
        void ProtoSdDiscs(int a, int b)
        {
            var p = EldirPx(Boss.Position);
            ProtoDisc(p, 0, a, ProtoNsFacing, ProtoSwordDanceRules.DroneBottomLoopMs);
            ProtoDisc(p, 0, b, -ProtoNsFacing, ProtoSwordDanceRules.DroneBottomLoopMs);
        }

        // ---------------- PULL APPENDAGE on the parrying character (Kind ProtoSdPull; E2) ----------------
        // OwnerId = the character; Anchor = the pull point (the boss's position + OFFSET 0 0 at creation, world); TrackingOffset = SPEED (x, y);
        //  Required = VALIDTIME (ms); Hp = the stop radius (MIN DISTANCE); Counter = the internal timer's last move (whole ms of life).
        void ProtoSdPull(PlayerState p, float speedX)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoSdPull, p.Position, p.Id);
            o.Anchor = Boss.Position;
            o.TrackingOffset = new Vector2(speedX, 0);
            o.Required = ProtoSwordDanceRules.PullValidMs;
            o.Hp = ProtoSwordDanceRules.PullMinDistance;
            o.Counter = 0;
            o.State = 0;
            o.StartHeight = 0;
            o.Direction = ProtoNsFacing;
            Emit("ProtoSdPull", p.Position, o.Id, p.Id);
        }

        void UpdateProtoSdPull(NabelObjective o)
        {
            int ms = (TickIndex - o.SpawnTick) * 50 / 3;
            var p = ProtoNsPlayerById(o.OwnerId);

            if (ms >= o.Required || p == null || p.Departed || p.Hp <= 0)
            {
                o.Active = false;
                return;
            } // VALIDTIME over
            if (ms - o.Counter <= ProtoSwordDanceRules.PullStepMs)
            {
                return; // the internal timer passes 30 ms
            }

            int dt = ms - o.Counter;
            o.Counter = ms;
            var q = EldirPx(p.Position);
            var pt = EldirPx(o.Anchor);
            float r = o.Hp;

            if (Math.Abs(q.x - pt.x) < r && Math.Abs(q.y - pt.y) < r)
            {
                o.Position = p.Position;
                return;
            }

            float sx = q.x >= pt.x ? -o.TrackingOffset.x : o.TrackingOffset.x, sy = q.y >= pt.y ? -o.TrackingOffset.y : o.TrackingOffset.y;
            float dx = (float)Math.Truncate(Math.Truncate(sx) * dt / 30.0), dy = (float)Math.Truncate(Math.Truncate(sy) * dt / 30.0);

            if (sx > 0 && Math.Abs(dx) > Math.Abs(pt.x - q.x))
            {
                dx = pt.x - q.x;
            }

            if (sy > 0 && Math.Abs(dy) > Math.Abs(pt.y - q.y))
            {
                dy = pt.y - q.y; // a positive speed does not pass the point
            }

            float nx = q.x + dx, ny = q.y + dy;

            if (EldirSprayRules.Movable(nx, ny))
            {
                p.Position = EldirMap(nx, ny);
            }
            else if (EldirSprayRules.Movable(nx, q.y))
            {
                p.Position = EldirMap(nx, q.y); // per axis
            }
            else if (EldirSprayRules.Movable(q.x, ny))
            {
                p.Position = EldirMap(q.x, ny);
            }

            o.Position = p.Position;
        }

        // ---------------- sworddance_manager's [ON REBIRTH] (UpdateProtoSdManager, called for Laser_Surge's object) ----------------
        // [WHICH] [LAST REBIRTH PLAYER] [NOT HAVE FOLLOWING OBJECT] PASSIVE 109130389 -> CK B0 laser_sworddance_target at him (POS TARGET 0 TARGET 0
        //  MAP 0, no FOLLOWING TARGET: no move parent; Target_Seat = its create var default 0)
        void ProtoSdManagerRebirth(NabelObjective m)
        {
            for (int e = 0; e < Events.Count; e++)
            {
                var ev = Events[e];

                if (ev.Age != 0f || ev.Kind != "Revive" || ev.TargetId < 0 || ev.TargetId >= Players.Count)
                {
                    continue;
                }

                var p = ProtoNsPlayerById(ev.TargetId);

                if (p == null)
                {
                    continue;
                }

                bool has = false;

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoSdLaserTarget && o.OwnerId == p.Id)
                    {
                        has = true;
                        break;
                    }
                }

                if (has)
                {
                    continue;
                }

                var t = EldirSpawn(NabelObjectiveKind.ProtoSdLaserTarget, p.Position, -1);
                t.TrackingOffset = Vector2.zero;
                t.ArcHeight = 0;
                t.StartHeight = 0;
                t.State = 0;
                t.Progress = 0;
                t.Variant = 0;
                t.Counter = -1;
                t.Required = 0;
                t.Direction = m.Direction;
                Emit("ProtoSdLaserTarget", t.Position, t.Id, p.Id);
            }
        }

        // [IS ATTACK ACTION OR] 89 90 91 92 93 95 96 97 98 99 100 101 102 (.mob attack index, Q12): _0 .. _4, the parries, _1_1 / _2_1 / _3_1 -- not
        //  Attack_On / Attack_Off (other attacks), _5 (103), Groggy (104)
        bool ProtoSdInAttackList => ProtoNsGroup == ProtoSdGroup
            && ProtoNsAction != ProtoNsOn
            && ProtoNsAction != ProtoNsOff
            && ProtoNsAction != ProtoSd5
            && ProtoNsAction != ProtoSdGroggy;
    }
}
