#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v194 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) normal attack groups Normal_Slash_0 / 1 / 2 (attacks 37 / 42 / 47),
    // server simulation only. Source: Research/prototype-ai-20261115/NORMAL-SLASH-SPEC.md (all numbers below are its tables; token offsets
    //
    //   ENGINE-Q2-MOVE-GEOM-20261115.md, NOTES INTERPOLATION corrected): an action-change request no longer cuts the pass (ProtoNsRequest);
    //   [FRAME SET] once per listed frame; SET SPEED px / s, truncated, x by the object's own facing, real ms, +-2000 px (disc, pulse_bullet
    //   Loop drift, Spinning slide); a second INTERPOLATION MOVE TARGET while the action's record runs is ignored; the QA forced parry ('<n>p')
    //   at every built group's checker moment (ProtoQaForcedParry). [LIMIT] (DO BEHAVIOR count) and [CHANGE FLOATING HEIGHT] audited: no
    //   change needed in these groups (see the v197 report).
    // v198 (2026-11-15): Crack_Field runs in this state machine as group 5 (RaidSimulation.ProtoCrackField.cs); its [DELAY DO BEHAVIOR] timers
    //   are processed after the boss's pass every tick (also outside the group) and cleared when the boss leaves the simulation.
    // v199 (2026-11-15): Dril_Drop runs in this state machine as group 6 (RaidSimulation.ProtoDrilDrop.cs); its _1 re-enters itself through
    //   ProtoNsRequest / ProtoNsEnter (a restart: one-shot flags, [CHECK TIME] bases, hit record, clock zone renewed); clock InnerRadius =
    //   Dril_Attack_Count; QA forced parry at Dril_Drop_2's CHECK FRAME 19 (2860).
    // v200 (2026-11-15): Laser_Surge runs in this state machine as group 7 (RaidSimulation.ProtoLaserSurge.cs); no boss attack shapes, no parry
    //   checker (the QA forced parry does nothing in it); clock InnerRadius = o:Dash_Angle during Laser_Surge_0; neutralize keeps
    //   sworddance_manager (not on neutralize.act's list -- ProtoNsNeutralizeObjects).
    // v201 (2026-11-15): Infinity_Slash runs in this state machine as group 8 (RaidSimulation.ProtoInfinitySlash.cs); parry type _2 (CHECK FRAME 12
    //   = 5080, QA forced parry there); scrren_slash_thin's Target_ID mode (Progress 1) and screen_slash_ex's Follow_Time mode (Progress > 0) are
    //   updated by that file; last_attack_warning (ProtoLastAttackWarning) joins the ProtoNs kinds (109129159 is on neutralize.act's list).
    // v202 (2026-11-16): Overload runs in this state machine as group 9 (RaidSimulation.ProtoOverload.cs; actions up to 10, clock SourceAction
    //   90..100); its TARGET CASTING end and proc PROC T1 run before the boss's pass (UpdateProtoOlProc); the neutralize cancels the cast
    //   (neutralize.act f0 [TARGET CASTING CANCEL]); a rotated screen_slash_ex with Follow_Time 0 uses UpdateProtoIsSlashEx; ring_slash's
    //   drawing scale step uses clamp(S x 6, 0, 400); QA forced parry at Overload_2_End's CHECK FRAME 8 (3520).
    // v203 (2026-11-16): Sword_Dance runs in this state machine as group 10 (RaidSimulation.ProtoSwordDance.cs; actions up to 15). Its clock /
    //   hit-zone SourceAction is 110 + action (ProtoNsSrc; 90..100 are Overload's); its SwordDance_Groggy is not cut by its own vulnerable
    //   window; QA forced parry at each of its four checkers without Parrying_Attack (its checkers are always created).
    //
    // Flow (every group): Pre (instant) -> Attack_On (440 ms, only when Att_Mode_Enable == 0) -> _k_0 -> _k_1 (parry type) -> _k_2 ->
    //   Attack_Off (980 ms). A parry of a violet _k_1 hit -> _k_Parry -> Attack_Off. Attack_On sets Att_Mode_Enable 1 at f0, Attack_Off 0.
    //   Switch moments (ms from the action's start): _0: 3380 / 3130 / 4680 / parry 2280; _1: 5240 / 2281 / 3580 / parry 2370;
    //   _2: 2000 / 5940 / 5660 / parry 2030. Whole length without a parry: 12610 / 12521 / 15020 ms.
    // What each action does here (spec sections 1-3):
    //   _0_0  f6 (820, 920, 1020): 2 pulse_bullets x 3; f7 (2720): ring_slash (80) at 100 px in front; ANI f7-f8 ATTACK CIRCLE -200 -85 0 600 170 200
    //         (Attack_Slash 90, once).
    //   _0_1  ON SET ACTION: parry decision; f0: target_warning (ID 1, 1850 / 1200 / 600) on the closest player; f3 (1600): faces it and dashes
    //         to it ([FRAME] 3 5, ACCEL, TRACE, ZPOS ZERO, STOP WHEN ACTION CHANGE); ANI f6-f8 ATTACK CIRCLE -295 -85 0 590 170 250
    //         (Attack_Slash_Counter 45), [ATTACKRECT] RESET at f7 / f8 (up to 3 hits).
    //   _0_2  f0 back 350 (UNIFORM), f2 back 50 (ACCEL); f4 (1420): SIMPLE WARNING CIRCLE AREA 1000 / 500 hit (90), ring_slash (100) at the boss,
    //         10 pulse_bullets every 50 ms; f11 (1980): pulse_bullet_converter (100 / 1 / 1100) following the boss.
    //   _1_0  f0: Dash_Point permutation and three normal_slash_targets (x rr(200,500) / rr(600,900) / rr(1000,1300), y rr(250,400));
    //         f3 / f10 / f17: faces target 0 / 1 / 2 and dashes to 100 px short of it (ACCEL); f5 / f12 / f19: the target ends, ANI ATTACK CIRCLE
    //         -200 -85 0 600 170 200 (90; RESET before slashes 2 and 3); f19 (4000): ring_slash (80) in front, pulse_bullets every 120 ms until f23.
    //   _1_1  ON SET ACTION: parry decision; f0: target_warning (ID 2, 1720 / 1120 / 500) on the FARTHEST player; f2 (1120): faces it and leaps
    //         to it ([FRAME] 2 5, PARABOLA, apex 250); f6 (1841): back 80 (PARABOLA, apex 80); ANI f6-f8 ATTACK SPHERE -250 -75 -200 500 150 500 (45),
    //         RESET at f7 / f8.
    //   _1_2  f0 back 350, f2 back 50; f4 (1420): CIRCLE AREA 1400 / 500 hit (90), ring_slash (100), 8 pulse_bullets every 60 ms (Loop_Time 2000).
    //   _2_0  f0: faces AWAY from the closest player and moves to 250 px past him (UNIFORM, STOP MOVE UNABLE POS); f2 back 50 (ACCEL);
    //         f5 (1360): CIRCLE AREA 1400 / 500 hit (90), ring_slash (100).
    //   _2_1  f0: faces the closest player and dashes to him (ACCEL); f4 (1460): 3 horizontal scrren_slash_thin (x 0, y rr(150,250) / rr(250,350) /
    //         rr(350,450), FIX RIGHT, angle rr(-20,20), loop 2360); f9 (1860): 4 vertical (x rr(0,360) .. rr(1080,1420), y 480, angle rr(70,110),
    //         loop 1960); f16 (2420): parry decision, faces the closest player, [TIME] 450 to 250 px short of him; f19 (3820): forward 400
    //         ([TIME] 400); ANI f19-f21 ATTACK BOX 26 -25 2 290 50 180 (45), RESET at f20 / f21; f23 (4620): SET DIRECTION REVERSE.
    //   _2_2  f0: faces the centre side and moves to (785, 340) (UNIFORM); f7 (940): two slash_lines (785, boss y) at rr(-16,-12) / rr(12,16);
    //         f12 (2800): jump in place (PARABOLA, apex 40); f20 (4160): every 150 ms x 4, [DISTANCE] > 300 -> hit (90).
    //   _k_Parry  f0: [NEUTRALIZE SHIELD GAUGE CHANGE] % -10 (= +10 on Boss.Stagger, see readings) and the moves of spec 1-5 / 2-5 / 3-5.
    // Passive objects (EldirObjects, NabelObjectiveKind Proto*; the fields each uses are listed at its update): ring_slash (Slash_Loop 25 in
    //   Start / Loop, Slash 150 in the expansion), pulse_bullet (+ Changing / Arrow after the converter; Pulse_Bullet 80), pulse_bullet_converter,
    //   target_warning, normal_slash_target, scrren_slash_thin (screen_slash/slash.atk 108), slash_line, slash_line_disc (disc.atk 120),
    //   slash_line_bottom (bottom_boom.atk 62). The neutralize removes them all (neutralize.act frame-0 [IS INDEX] list holds every one).
    // Parry (user decision: the project's existing guard / parry rules): a _k_1 attack started with Parry_Enable == 1 (proc PROC 14-16, 25 s,
    //   ProtoParry*) carries GuardCue 2 (violet) on its hits; a violet hit parried by the existing branch (RaidSimulation.cs, ProtoNsParried) is
    //   the "perfect" success -> _k_Parry. Parry_Enable is spent at the attack's start whether or not anyone parries. Red hits (GuardCue 0) are
    //   ordinary guardable attacks.
    // Engine rules used (NOTES 2026-11-15): INTERPOLATION MOVE TARGET ([FRAME] a b = a start .. b end; UNIFORM linear, ACCEL 2u - u^2,
    //   REVERSE ACCEL u^2, PARABOLA x / y linear and z = lerp(start z, 0) + trunc(sin(pi u) (OFFSET z + target z)); USE MY DIRECTION BASE flips
    //   x when facing left; USE ZPOS ZERO; TRACE MOVING TARGET; STOP MOVE UNABLE POS; STOP WHEN ACTION CHANGE; a frame move whose frame is passed
    //   (or goes back) snaps to its end; v197: a second move while the action's record is still there is IGNORED, ENGINE-Q2-ACTION-HIT 6-1);
    //   ATTACK CIRCLE = elliptic column after the 3-axis box overlap;
    //   ATTACK SPHERE ellipsoid; ATTACK BOX 3-axis overlap; IS IN SIMPLE WARNING CIRCLE AREA trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)), height
    //   ignored, inner/2 <= d <= diameter/2; [DISTANCE] the same metric; [CHECK TIME] (> N, base += N, base kept while off), [CHECK TIME EX]
    //   (>= N, [IMMEDIATE], [REPEAT] N in all); [CHECK FRAME] / [IS END MAP RANGE] / [MOVABLE POS ONLY] as in the Eldir phase-1 files;
    //   CHECK RECT INTERSECTION TO DAMAGEBOX in screen space (rect w x h, angle -(object rotation) - ANGLE, x mirrored for a left-facing object,
    //   the target's boxes projected: centre (x + w/2, screen y - z - h/2)).
    // Reading (not engine-confirmed) -- each is the most direct reading of the data, needed for the attack to work at all:
    //   * the boss's facing at a group's start is the facing it already had (spec [미확인 16]); its first value when the prototype AI arms is
    //     towards the closest player (the same reading as the Eldir phase-1 attacks without SET DIRECTION);
    //   * a [FRAME] trigger fires on the first tick whose ANI time has reached the frame's start; an action set by a trigger starts on that tick
    //     -- v197: only after every other trigger of that pass has run (engine-confirmed, ENGINE-Q-TRIGGER 2-1; the raid apply tick itself is
    //     unconfirmed and kept at the end of the same tick) -- and its ON SET ACTION / frame-0 work runs at once (an action set from the parry branch, which runs after this update, starts its
    //     frame-0 work on the next tick); a trigger switched on by another one is evaluated on the same tick (in trigger order); on each
    //     tick the boss's running move advances first (a frame move whose last frame has passed snaps to its end), then the triggers run
    //     (a move they set is applied from the next tick), then the ANI attack shapes are checked;
    //   * ON SET ACTION runs before the frame-0 trigger (spec [미확인 1]): the parry decision decides the warning's colour;
    //   * movable = the Eldir map's pass grid (EldirSprayRules.Movable, read off the phase-1 map 100012615; checked 2026-11-15: the phase-2 map 100012620 lays
    //     out Tile/2Phase/tile00..06 whose [pass type] data is identical to Tile/1Phase/tile00..06, so the grid is the same -- source, not a reading);
    //     a move without STOP MOVE UNABLE POS stays put on an unmovable step and retries; its end point is set only if movable;
    //   * every hit of a parry-type action carries the violet cue while Parrying_Attack == 1 (the checker's CHECK FRAME n -- judgement at that
    //     frame's start -- is not modelled separately: the input window and "perfect" are the existing guard rules, as decided by the user);
    //   * NEUTRALIZE SHIELD GAUGE CHANGE % -10 = 10 % of the maximum (engine) -> Boss.Stagger + 10: the project's neutralize gauge counts UP to
    //     100 (= the original shield emptied); it is clamped at 100 (the existing parry rule's own +18 in the same branch stays as it is);
    //   * IS LAST ATTACKSUCCESS 0 in the ring expansion: a target joins the set when the expansion hits it (the set is the expansion action's own);
    //   * [ZPOS] <= v compares the target's height (JumpHeight x 65 px, the project's drawing scale) with v;
    //   * [DISTANCE] > 300 of _2_2 is the Trigger::Distance metric (spec [미확인 17]);
    //   * rr(a, b) is an integer in [a, b] (spec [미확인 18]); GET TARGET DISTANCE LOW / HIGH uses the [DISTANCE] metric, ties -> lower id;
    //   * Attack_Off ends when its 980 ms ANI ends (its [FRAME] 13 never comes, spec [미확인 10]) and the boss stands;
    //   * a passive object faces its creator unless FIX DIRECTION (the vertical screen slashes follow the boss, spec [미확인 15]); a created
    //     object's POS x is mirrored with its creator's facing; POS z adds to the creator's z;
    //   * (v197: SET SPEED is now engine-confirmed, ENGINE-Q2-MOVE-GEOM 1 -- px / s, map axes, int-truncated values, x flipped for a left-facing
    //     object, real elapsed ms; see ProtoDisc / ProtoBulletSetDrift) the disc keeps flying past the map edge until its 100 ms
    //     [IS END MAP RANGE] 0 0 check (as the Eldir missile);
    //     from the object along its angle, as drawn;
    //   * the boss's "idle" for proc PROC 16 (states -1 / 0 / 1) = no normal slash, no main, no groggy, no neutralize (as PROC 6 in v193);
    //   * the proc's parry cooltime system starts when the prototype AI arms (incomming.act turns PROC 14 on; same moment as v193's PROC 5);
    //   * a target player who is gone when a bullet needs his position: the bullet uses his last position (the player object stays).
    // Not built: hard difficulty; background_object (109130043: the Pre's Attack_Loop, the parry's Attack_Crash -- a screen backdrop, no
    //   gameplay); (v197: the pulse_bullets' Loop drift, SET SPEED x 0.1, is built -- ProtoBulletSetDrift);
    //   [CHARACTER PARRYING ADD COUNT] 1 (the project has no player parry gauge; the existing guard's SuccessCount counts a violet parry);
    //   _2_1's target_object (109129124) clean-up (made by other groups); ring_slash's [ACTIVE STATUS] BURST (hard only); sounds, shaking, flashes,
    //   screen effects, warnings and TARGET CASTING bars (presentation: the client draws them from the state below).
    // Synced state for the client (zones + EldirObjects; RaidSimulation fields are not on live clients):
    //   * the clock zone (Tag ProtoNsClock) per action: SourceAction = group x 10 + action (0 Attack_On, 1 _k_0, 2 _k_1, 3 _k_2, 4 _k_Parry,
    //     5 Attack_Off), Facing = the boss's facing, Offset = (boss z px, Parrying_Attack), TargetId = the action's target player, zone Age =
    //     time in the action. Boss.Position is the boss's floor point.
    //   * hit zones: ProtoNsSlashHit (90), ProtoNsCounterHit (45; GuardCue 2 when violet), ProtoNsRingLoopHit (25), ProtoNsRingExpHit (150),
    //     ProtoNsBulletHit (80), ProtoNsScreenHit (108), ProtoNsDiscHit (120), ProtoNsBottomHit (62).
    //   * objects: Kind, State, StateStartTick, SpawnTick, Position, StartHeight (z), Direction and the fields listed per kind below.
    // Source clips for the client (contents/2025/artificialgodraid/monster/named/theprototype/ ; boss ANIs under animation/):
    //   boss body: Stay/Stay.ani (Pre), Attack_OnOff/Attack_On.ani, Attack_OnOff/Attack_Off.ani, Normal_Slash/Normal_Slash_0_00.ani, _0_01,
    //     _0_02_NonParry, _0_02_Parry, _1_00, _1_01, _1_02_NonParry, _1_02_Parry, _2_00, _2_01, _2_02_NonParry, _2_02_Parry (.ani);
    //   boss effects: Normal_Slash/Effect/Slash_0_00 / Slash_0_Bottom_00 / Slash_1_00 / Slash_1_Bottom_00 / Slash_2_00 / Slash_2_Bottom_00 /
    //     Slash_3_00 / Slash_3_Bottom_00 / Slash_Last_0_00 / Ring_Slash_Effect_02 / SpinCrackA_00 / CloakSpinBHit_Slash / CloakSpinA_00 /
    //     CloakSpinA_11 / Jump_Slash_0_00, Normal_Slash/Normal_Slash_illustion (afterimages of _1_1), Dash_Effect/Boost_00 / Boost_Dodge /
    //     BoostStartSmoke_00 / BoostStartSmoke_End_00 / BoostEndSmoke_00 / BoostBack_00 / BoostBack_Dodge / BoostUpSmoke_00, Slash/Effect/
    //     PileBunkerStart_00 / _03 / _06, PileBunkerEnd_00 / _03, JustFrameEffect/Counter_Effect_00 / Counter_Effect_Cover_00 / BoostEndSmoke_00;
    //   passiveobject/ring_slash/animation/: Dummy_Start, Dummy, Dummy_End, Bottom_RingAttack_Shadow, Up_Scar_Loop, Up_Scar, Last_Warning, Glow;
    //     ring_slash_effect (109130050): RingAttack_Up/Down_Start/Loop/End_00;
    //   passiveobject/pulse_bullet/animation/: PulseBullet_00 / _02, BulletStart_Effect_00, PulseBullet_Loop_00 / _01, Target_CrssHair_00 /
    //     Target_CrssHair_Bottom_00, PulseBullet_Boom_Dummy, PulseExpSphere_00, PulseExpHalfSphere_00 / _Front, ArchArrowStart_Dummy /
    //     ArchArrowStart_00, PulseBullet_Change_00, ArchArrowLoop_Dummy / ArchArrowLoopA_00, ArchArrowEnd_Dummy / ArchArrowEnd_00 /
    //     ArchArrowCrack_00 / _04; converter: BulletChanger/Dummy, Casting_Front_00, Casting_Back, Change_Effect_00, DownAttack_00 / _10, PulseHit_00;
    //   target_warning: DUMMY ANI (22 x 80 ms) + SIMPLE WARNING circles (Warning_Distance / In_Warning_Distance, violet or Clositer_Red);
    //   passiveobject/normal_slash/animation/: Dummy, Target_Range/ScanField_00, ScanField_End_00;
    //   passiveobject/screen_slash/animation/: Dummy, PusleLine_01, PusleLine_Front00, Dummy_End, PusleLine_End_00;
    //   passiveobject/slash_line/animation/: Dummy_Warning, CloakSpinBHit_Slash (+ SlashD), CloakSpinBHit_00 / _15, Disk/DiscDummy, DiscUp_00 /
    //     DiscDown_00 / DiscSide_00, DiscCast_00, DiscCrackUp / Down / Side_00, DiscUp_Last_00, BottomCrack/HitCrack_Start_00 / _01,
    //     HitCrack_Loop_00 / _01, HitCrack_00 / _01 / _06; slash_line_clipping (109129156, shader mask only).
    //   SIMPLE WARNINGs (client from state): _0_0 f5 CIRCLE 600 at 100 px in front, 2000 + 200 ms; _0_2 / _1_2 f2 RING 1000 / 500 (1400 / 500),
    //     1120 + 200 ms, following the boss; _2_0 f2 RING 1400 / 500, 960 + 200; _2_1 f17 BOX 600 x 100, 200 + 200, no gauge (violet when
    //     Parrying_Attack == 1); _2_2 f15 RING 2000 / 600, 1120 + 1000; pulse_bullet CIRCLE 300 1500 + 200 (Loop) / 1150 + 200 no gauge
    //     (Changing); normal_slash_target CIRCLE 600 200 + 200 no gauge; slash_line BOX 3000 x 80 1860 + 100 at angle A.
    public static class ProtoSlashRules
    {
        public const int OnMs = 440, OffMs = 980;
        // [group, action 1..4] -> the ms at which the next action is set (spec 1-1, 2-1, 3-1)
        public static readonly int[] EndMs = { 3380, 3130, 4680, 2280, 5240, 2281, 3580, 2370, 2000, 5940, 5660, 2030 };
        public const float SlashBonus = 90,
            CounterBonus = 45,
            RingLoopBonus = 25,
            RingExpBonus = 150,
            BulletBonus = 80,
            ScreenBonus = 108,
            DiscBonus = 120,
            BottomBonus = 62;
        public const float HeightPx = 65f, CentreX = 785f, CentreY = 340f;
        // ANI attack shapes (x y z w d h)
        public static readonly float[] CircleSlash = { -200, -85, 0, 600, 170, 200 },
            CircleCounter = { -295, -85, 0, 590, 170, 250 },
            SphereCounter =
        {
            -250,
            -75,
            -200,
            500,
            150,
            500
        },
            BoxCounter = { 26, -25, 2, 290, 50, 180 };
        public static readonly float[] BulletBoom =
        {
            -140,
            -37,
            -30,
            280,
            75,
            220
        },
            ArrowEnd = { -140, -40, -30, 280, 80, 280 },
            Disc = { -90, -25, 0, 180, 50, 150 },
            Bottom = { -120, -35, 0, 240, 70, 150 };
        // ring_slash
        public const int RingStartMs = 580,
            RingFirstMs = 250,
            RingEveryMs = 150,
            RingLoopMs = 1000,
            RingExpUnitMs = 30,
            RingExpMs = 600,
            RingEndMs = 1350,
            RingStartZ = 70;
        // pulse_bullet
        public const int BulletStartMs = 720,
            BulletWarnMs = 1000,
            BulletChaseMs = 500,
            BulletBoomJudgeMs = 200,
            BulletBoomEndMs = 200,
            ChangeMs = 540,
            ArrowMs = 400,
            ArrowJudgeMs = 180,
            ArrowEndMs = 240;
        public const int ConverterCastMs = 1100, ConverterEveryMs = 100;
        // slash_line family
        public const int LineWarnMs = 1860,
            LineShotEndMs = 660,
            DiscMoveMs = 700,
            DiscCheckMs = 100,
            DiscBottomMs = 50,
            BottomStartMs = 780,
            BottomAutoMs = 1200,
            BottomJudgeMs = 360,
            BottomEndMs = 720;
        public const float DiscSpeed = 1800f, DiscTravelMs = 700f;
        public const int ScreenEndMs = 80;
        public const float ScreenLength = 1600f, ScreenWidth = 20f;

        // INTERPOLATION MOVE curves (0 UNIFORM, 1 ACCEL, 2 PARABOLA, 3 REVERSE ACCEL)
        public static double Curve(int type, double u) => type == 1 ? 2 * u - u * u : type == 3 ? u * u : u;

        public static bool BoxHitsBox(
            float ax,
            float ay,
            float az,
            float aw,
            float ad,
            float ah,
            float bx,
            float by,
            float bz,
            float bw,
            float bd,
            float bh)
        {
            if (aw == 0 || ad == 0 || ah == 0 || bw == 0 || bd == 0 || bh == 0)
            {
                return false;
            }

            return ax + aw >= bx && bx + bw >= ax && ay + ad >= by && by + bd >= ay && az + ah >= bz && bz + bh >= az;
        }

        public static bool CircleHitsBox(
            float sx,
            float sy,
            float sz,
            float sw,
            float sd,
            float sh,
            float bx,
            float by,
            float bz,
            float bw,
            float bd,
            float bh)
        {
            if (!BoxHitsBox(sx, sy, sz, sw, sd, sh, bx, by, bz, bw, bd, bh))
            {
                return false;
            }

            float cx = sx + sw * .5f, cy = sy + sd * .5f;
            float px = cx < bx ? bx : cx > bx + bw ? bx + bw : cx, py = cy < by ? by : cy > by + bd ? by + bd : cy;
            return 4f * (px - cx) * (px - cx) / (sw * sw) + 4f * (py - cy) * (py - cy) / (sd * sd) <= 1f;
        }

        // IS IN SIMPLE WARNING CIRCLE AREA: inner/2 <= d <= diameter/2 (d = the [DISTANCE] metric)
        public static bool InRing(int d, float diameter, float inner) => d >= inner * .5f && d <= diameter * .5f;

        // CHECK RECT INTERSECTION TO DAMAGEBOX: a rect len x wid from (ox, oy) along (dir cos A, -sin A) (screen, y down) against an axis-aligned
        //  box (centre bx, by, half hw, hh); separating axes, edges included
        public static bool ScreenRectHits(
            float ox,
            float oy,
            double angleDeg,
            int dir,
            float len,
            float wid,
            float bx,
            float by,
            float hw,
            float hh)
        {
            double a = angleDeg * Math.PI / 180;
            float ux = (float)(dir * Math.Cos(a)), uy = (float)(-Math.Sin(a)), vx = -uy, vy = ux;
            float cx = ox + ux * len * .5f, cy = oy + uy * len * .5f, dx = bx - cx, dy = by - cy, L = len * .5f, W = wid * .5f;

            if (Math.Abs(dx) > hw + L * Math.Abs(ux) + W * Math.Abs(vx))
            {
                return false;
            }

            if (Math.Abs(dy) > hh + L * Math.Abs(uy) + W * Math.Abs(vy))
            {
                return false;
            }

            if (Math.Abs(dx * ux + dy * uy) > L + hw * Math.Abs(ux) + hh * Math.Abs(uy))
            {
                return false;
            }

            return Math.Abs(dx * vx + dy * vy) <= W + hw * Math.Abs(vx) + hh * Math.Abs(vy);
        }
    }

    public partial class RaidSimulation
    {
        public const string ProtoNsClock = "ProtoNsClock",
            ProtoNsSlashHit = "ProtoNsSlashHit",
            ProtoNsCounterHit = "ProtoNsCounterHit",
            ProtoNsRingLoopHit = "ProtoNsRingLoopHit",
         ProtoNsRingExpHit = "ProtoNsRingExpHit",
            ProtoNsBulletHit = "ProtoNsBulletHit",
            ProtoNsScreenHit = "ProtoNsScreenHit",
            ProtoNsDiscHit = "ProtoNsDiscHit",
            ProtoNsBottomHit = "ProtoNsBottomHit";
        public const int ProtoNsOn = 0, ProtoNsK0 = 1, ProtoNsK1 = 2, ProtoNsK2 = 3, ProtoNsParry = 4, ProtoNsOff = 5;
        // state (checkpointed): the running group (-1 none) and action, its first tick, the last processed time (1/3 ms in the action, -1 = none
        //  yet), the boss's facing and z (px), Att_Mode_Enable, players hit since the last [ATTACKRECT] RESET (bit per id), the action's one repeating
        //  trigger (on, fires, base), its target player, the parries; proc PROC 14-16 (Parry_Enable, Parry_Cool_End in 1/3 ms, which trigger is on,
        //  the two [CHECK TIME] bases, -1 = not evaluated yet) and Parrying_Attack; the boss's INTERPOLATION MOVE record.
        public int ProtoNsGroup = -1,
            ProtoNsAction,
            ProtoNsTick,
            ProtoNsDone = -1,
            ProtoNsFacing = 1,
            ProtoAttMode,
            ProtoNsHits,
            ProtoNsRepOn,
            ProtoNsCount,
            ProtoNsBase,
            ProtoNsTarget = -1,
            ProtoNsParries;
        public float ProtoNsZ;
        public int ProtoParryEnable, ProtoParryCoolEnd, ProtoParryProc, ProtoParryBase14 = -1, ProtoParryBase15 = -1, ProtoParrying;
        public int ProtoMvOn, ProtoMvType, ProtoMvFlags, ProtoMvStart, ProtoMvLen, ProtoMvTrace = -1;
        public float ProtoMvFromZ, ProtoMvToZ, ProtoMvPeak;
        public Vector2 ProtoMvFrom, ProtoMvTo;
        const int MvStopUnable = 1, MvStopChange = 2, MvFrame = 4, MvHere = 8;
        static readonly int[] NsDashMs = { 1640, 2660, 3660 },
            NsHitMs = { 1980, 3000, 4000 },
            NsVertLo =
        {
            0,
            360,
            720,
            1080,
            1420
        },
            NsTargetLo = { 200, 600, 1000 },
            NsTargetHi = { 500, 900, 1300 };
        [ThreadStatic] static RaidDamageBoxes.Box[] nsBoxes;

        void ResetProtoNs()
        {
            ProtoNsGroup = -1;
            ProtoNsAction = ProtoNsTick = 0;
            ProtoNsDone = -1;
            ProtoNsFacing = 1;
            ProtoAttMode = ProtoNsHits = ProtoNsRepOn = ProtoNsCount = ProtoNsBase = ProtoNsParries = 0;
            ProtoNsTarget = -1;
            ProtoNsZ = 0;
            ProtoParryEnable = ProtoParryCoolEnd = ProtoParryProc = ProtoParrying = 0;
            ProtoParryBase14 = ProtoParryBase15 = -1;
            ProtoMvOn = 0;
            ProtoMvTrace = -1;
            ResetProtoDa(); // v195 Dash_Attack (RaidSimulation.ProtoDashAttack.cs)
            ResetProtoSp(); // v196 Spinning (RaidSimulation.ProtoSpinning.cs)
            ResetProtoCf(); // v198 Crack_Field (RaidSimulation.ProtoCrackField.cs)
            ResetProtoDd(); // v199 Dril_Drop (RaidSimulation.ProtoDrilDrop.cs)
            ResetProtoIs(); // v201 Infinity_Slash (RaidSimulation.ProtoInfinitySlash.cs)
            ResetProtoOl(); // v202 Overload (RaidSimulation.ProtoOverload.cs): TARGET CASTING, PROC T1, o:Overload_TargetAngle
            ResetProtoSd(); // v203 Sword_Dance (RaidSimulation.ProtoSwordDance.cs): c:SwordDance_JustParry_Num, Targetseat, _2 Dir / distances
            ResetProtoFz(); // v204 Frenzy (RaidSimulation.ProtoFrenzy.cs): c:Frenzy_Count, proc T2 / T3 / T4, casts, skill / grab masks
            ResetProtoTc(); // v205 Tower_Calling (RaidSimulation.ProtoTowerCalling.cs): c:Tower_Num, c:Tower_TargetSeat, proc T7-T21, casts, appendages
        }

        // incomming.act: PROC 14 on (called when the prototype AI arms); the boss's first facing (reading: towards the closest player)
        void ArmProtoNs()
        {
            ProtoParryProc = 14;
            ProtoParryBase14 = ProtoParryBase15 = -1;
            var t = ProtoNsPick(false);
            ProtoNsFacing = t != null && EldirPx(t.Position).x < EldirPx(Boss.Position).x ? -1 : 1;
        }

        static bool ProtoNsKind(NabelObjectiveKind k) => k >= NabelObjectiveKind.ProtoRingSlash
            && k <= NabelObjectiveKind.ProtoSdPull; // v203: + the Sword_Dance kinds (109130387-109130391 are on neutralize.act's list; ProtoSdPull is a character appendage -- ProtoNsNeutralizeObjects) // v202: + the Overload kinds (109129133-109129142 are on neutralize.act's list)
                                                    // // v201: + last_attack_warning (109129159, on neutralize.act's list) // v200: + the Laser_Surge kinds (109130051 / 109130052 / 109129153 are on neutralize.act's list; 109131040 is not -- ProtoNsNeutralizeObjects) // v195: + the Dash_Attack kinds; v196: + the Spinning kinds; v198: + the Crack_Field kinds (both on neutralize.act's list); v199: + the Dril_Drop kinds (109129136-109129138, on the list too)
        bool ProtoNsIdle => ProtoNsGroup < 0 && NabelMechanicKind < 0 && !NabelMechanicVulnerable && Boss.StaggerTime <= 0;

        // ---------------- the group ----------------
        void ProtoNsBegin(int group)
        {
            ProtoNsGroup = group;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 일반 베기 " + group;
            Emit("ProtoNormalSlash", Boss.Position, group, -1);
            ProtoNsEnter(ProtoAttMode == 0 ? ProtoNsOn : ProtoNsK0); // Pre: Att_Mode_Enable 0 -> Attack_On, else _k_0 at once
        }

        int ProtoNsLengthMs(int action) => ProtoNsGroup == ProtoTcGroup && action != ProtoNsOn && action != ProtoNsOff
            ? ProtoTcLengthMs(action)
            : ProtoNsGroup == ProtoFzGroup && action != ProtoNsOff
                ? ProtoFzLengthMs(action)
                : ProtoNsGroup == ProtoSdGroup && action != ProtoNsOn && action != ProtoNsOff
                    ? ProtoSdLengthMs(action)
                    : ProtoNsGroup == ProtoOlGroup && action != ProtoNsOn && action != ProtoNsOff
                        ? ProtoOlLengthMs(action)
                        : ProtoNsGroup == ProtoIsGroup && action != ProtoNsOn && action != ProtoNsOff
                            ? ProtoIsLengthMs(action)
                            : ProtoNsGroup == ProtoLsGroup && action != ProtoNsOn && action != ProtoNsOff
                                ? ProtoLsLengthMs(action)
                                : ProtoNsGroup == ProtoDdGroup && action != ProtoNsOn && action != ProtoNsOff
                                    ? ProtoDdLengthMs(action)
                                    : ProtoNsGroup == ProtoCfGroup && action != ProtoNsOn && action != ProtoNsOff
                                        ? ProtoCfLengthMs(action)
                                        : ProtoNsGroup == ProtoDaGroup && action != ProtoNsOn && action != ProtoNsOff
                                            ? ProtoDaLengthMs(action)
                                            : ProtoNsGroup == ProtoSpGroup && action != ProtoNsOn && action != ProtoNsOff
                                                ? ProtoSpLengthMs(action)
                                                : action == ProtoNsOn
                                                    ? ProtoSlashRules.OnMs
                                                    : action == ProtoNsOff
                                                        ? ProtoSlashRules.OffMs
                                                        : ProtoSlashRules.EndMs[ProtoNsGroup * 4 + action - 1];

        void ProtoNsEnter(int action)
        {
            if (ProtoMvOn != 0)
            { // the old action's move on an action change
                if ((ProtoMvFlags & MvStopChange) != 0)
                {
                    ProtoMvOn = 0;
                }
                else if ((ProtoMvFlags & MvFrame) != 0)
                {
                    ProtoNsMoveEnd();
                }

                ProtoMvFlags &= ~MvHere; // a record that survives the change belongs to the old action's ctx (v197, see ProtoMoveTo)
            }

            ProtoNsAction = action;
            ProtoNsTick = TickIndex;
            ProtoNsDone = -1;
            ProtoNsHits = 0;
            ProtoNsRepOn = ProtoNsCount = 0;
            int len = ProtoNsLengthMs(action);
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = len / 1000f;

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == ProtoNsClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            float end = 0;
            var clock = Circle(new Vector2(100, 100), 0, len / 1000f + FixedStep, .02f, .02f, 0, ProtoNsClock);
            clock.SourceAction = ProtoNsSrc;
            clock.Facing = ProtoNsFacing; // v203 ProtoNsSrc: group x 10 + action, Sword_Dance 110 + action
            clock.Offset = new Vector2(ProtoNsZ, ProtoParrying);
            clock.TargetId = ProtoNsTarget;
            AddEnemy(clock, 0, ref end);
            clock.RoomId = BossRoom;

            if (ProtoNsGroup == ProtoSdGroup)
            {
                ProtoSdClock(clock); // v203
            }

            if (ProtoNsGroup == ProtoFzGroup)
            {
                ProtoFzClock(clock); // v204
            }

            if (ProtoNsGroup == ProtoTcGroup)
            {
                ProtoTcClock(clock); // v205
            }

            Emit("ProtoNsAction", Boss.Position, ProtoNsSrc, -1);
        }

        void ProtoNsEnd()
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == ProtoNsClock)
                {
                    RemoveZone(Zones[i]);
                }
            }

            ProtoNsGroup = -1;
            ProtoNsDone = -1;
            ProtoMvOn = 0;
            ProtoNsRepOn = 0;
            ProtoNsZ = 0;
            ProtoSpStop(); // v196: the boss's homing / velocity (Spinning) end with the group
        }

        void UpdateProtoNormalSlash()
        {
            if (!IsNabel)
            {
                return;
            }

            bool here = ProtoAiActive && Boss.Hp > 0;

            if (!here)
            {
                if (ProtoNsGroup >= 0)
                {
                    ProtoNsEnd();
                }

                ProtoNsRemoveObjects();
                ProtoFzRemoveAll(); /* v204: the Frenzy passives go with their top parent ([parent dead]) */
                ProtoTcRemoveAll(); /* v205: the Tower_Calling passives / towers too */
                ProtoOlCastEnd = -1;
                ProtoOlProcT1 = 0; /* v202: the boss's cast / proc go with it */
                ProtoCfDelay0 = ProtoCfDelay2 = -1;
                ProtoCfDelayDone = 0;
                return;
            } // v198: the delay timers go with their owner (ENGINE-Q-TRIGGER 5)
            if (Boss.StaggerTime > 0)
            {
                if (ProtoNsGroup >= 0 && !(ProtoNsGroup == ProtoTcGroup && ProtoNsAction == ProtoTcMapOut))
                {
                    ProtoNsEnd();
                }

                ProtoNsNeutralizeObjects();

                if (ProtoOlCastEnd >= 0)
                {
                    ProtoOlCastEnd = -1;
                    Emit("ProtoOlCastCancel", Boss.Position, 0, -1);
                }
            } // v202: neutralize.act f0 B0 [TARGET CASTING CANCEL] // neutralize.act frame 0: the passives on its list are destroyed (v200: all ProtoNs kinds but sworddance_manager) // v205: Map_Out (SET CUSTOM ACTION 5) is not cut by a neutralize (reading)
            else if (ProtoNsGroup >= 0
                && (NabelMechanicKind >= 0 || NabelMechanicVulnerable && !ProtoSdOwnGroggy && !ProtoFzOwnGroggy && !ProtoTcOwnGroggy))
            {
                ProtoNsEnd(); // v204: nor Frenzy_Last_Success's own groggy window; v205: nor Tower_Attack_Last_Groggy's / Map_Out
            }

            // a main / groggy cuts the action; its objects stay (v203: not SwordDance_Groggy's own vulnerable window)
            UpdateProtoParryProc();
            UpdateProtoOlProc(); // v202 Overload: TARGET CASTING end + proc PROC T1 (RaidSimulation.ProtoOverload.cs)
            if (ProtoNsGroup >= 0)
            {
                ProtoNsRun();
            }

            UpdateProtoFzProc(); // v204 Frenzy: the proc ctx after the action ctx (ENGINE-Q6-GEOM 4), then its passives (RaidSimulation.ProtoFrenzy.cs)
            UpdateProtoFzObjects();
            UpdateProtoTcProc(); // v205 Tower_Calling: the proc ctx (T7-T21), then the towers / passives of every room (RaidSimulation.ProtoTowerCalling.cs)
            UpdateProtoTcObjects();

            if (ProtoCfDelay0 >= 0 || ProtoCfDelay2 >= 0)
            {
                ProtoCfDelays(); // v198 Crack_Field [DELAY DO BEHAVIOR]: not cancelled by an action change (engine)
            }

            UpdateProtoNsObjects();
        }

        // proc.act PROC 14 ([CHECK TIME] 100, Parry_Enable == 0 -> Parry_Cool_End = now + 25000, 14 off 15 on), PROC 15 ([CHECK TIME] 1000, now >=
        //  Parry_Cool_End -> Parry_Enable 1, 15 off 16 on), PROC 16 (boss idle -> 16 off, 14 on)
        void UpdateProtoParryProc()
        {
            if (ProtoParryProc == 0)
            {
                return;
            }

            int now = TickIndex * 50;

            if (ProtoParryProc == 14)
            {
                if (ProtoParryBase14 < 0)
                {
                    ProtoParryBase14 = now;
                }
                else if (now - ProtoParryBase14 > 300)
                {
                    ProtoParryBase14 += 300;

                    if (ProtoParryEnable == 0)
                    {
                        ProtoParryCoolEnd = now + 25000 * 3;
                        ProtoParryProc = 15;
                    }
                }
            }

            if (ProtoParryProc == 15)
            {
                if (ProtoParryBase15 < 0)
                {
                    ProtoParryBase15 = now;
                }
                else if (now - ProtoParryBase15 > 3000)
                {
                    ProtoParryBase15 += 3000;

                    if (now >= ProtoParryCoolEnd)
                    {
                        ProtoParryEnable = 1;
                        ProtoParryProc = 16;
                    }
                }
            }

            if (ProtoParryProc == 16 && ProtoNsIdle)
            {
                ProtoParryProc = 14; // 14 is looked at again from the next tick
            }
        }

        // Parrying_On / Parrying_Off of the parry-type actions
        void ProtoNsParryDecision()
        {
            if (ProtoParryEnable == 1)
            {
                ProtoParryEnable = 0;
                ProtoParrying = 1;
            }
            else
            {
                ProtoParrying = 0;
            }

            Emit("ProtoNsParryable", Boss.Position, ProtoParrying, -1);
        }

        void ProtoNsRun()
        {
            ProtoNsApplyMove(); // reading: the running move advances (and a passed frame move snaps to its end) before this frame's triggers
            if (ProtoSpHomOn != 0 || ProtoSpVx != 0 || ProtoSpVy != 0)
            {
                ProtoSpMove(); // v196 Spinning: the boss's homing / velocity, same reading
            }

            int act0 = ProtoNsAction, from0 = ProtoNsDone;
            bool changed = false;

            for (int guard = 0; guard < 6 && ProtoNsGroup >= 0; guard++)
            {
                int now = (TickIndex - ProtoNsTick) * 50, from = ProtoNsDone;

                if (!ProtoNsEvents(from, now))
                {
                    ProtoNsDone = now;
                    break;
                }

                changed = true;
            }

            if (ProtoNsGroup < 0)
            {
                return;
            }

            ProtoNsShapes(ProtoNsDone);

            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].Tag == ProtoNsClock)
                {
                    var c = Zones[i];
                    c.Facing = ProtoNsFacing;
                    c.Offset = new Vector2(ProtoNsZ, ProtoParrying);
                    c.TargetId = ProtoNsTarget;
                    c.InnerRadius = ProtoNsGroup == ProtoSpGroup
                        ? ProtoSpIn
                        : ProtoNsGroup == ProtoDdGroup
                            ? ProtoDdCount
                            : ProtoNsGroup == ProtoLsGroup && ProtoNsAction == ProtoLs0 ? c.InnerRadius : 0;

                    if (ProtoNsGroup == ProtoOlGroup)
                    {
                        ProtoOlClock(c);
                    }

                    if (ProtoNsGroup == ProtoSdGroup)
                    {
                        ProtoSdClock(c);
                    }

                    if (ProtoNsGroup == ProtoFzGroup)
                    {
                        ProtoFzClock(c);
                    }

                    if (ProtoNsGroup == ProtoTcGroup)
                    {
                        ProtoTcClock(c);
                    }

                    break;
                } // v199: Dril_Attack_Count; v200: Laser_Surge_0 keeps o:Dash_Angle (set at its f0)
            }

            if ((ProtoQaParry || ProtoQaMainParry && ProtoNsGroup == ProtoTcGroup) && !changed && ProtoNsAction == act0)
            {
                ProtoQaForcedParry(
                    from0,
                    ProtoNsDone); // v197 QA only (default OFF); v205: PROJECT_DAWN_QA_PROTO_MAIN "1p" -> Tower_Attack_4's checker only
            }
        }

        // v197 QA (PROJECT_DAWN_QA_PROTO_ATTACK "<n>p", default OFF): a player is taken to parry the violet hit at the source's parrying
        //  checker moment = the start of the boss ANI's CHECK FRAME n (engine-confirmed, NOTES "패링 체커"): Normal_Slash_0_1 / 1_1 CHECK FRAME 8
        //  (1970 / 1961), Normal_Slash_2_1 CHECK FRAME 21 (3940), Dash_Attack_3 CHECK FRAME 43 (7720), Spinning_3 CHECK FRAME 7 (2530). It runs
        //  where the existing guard branch's parry runs -- after this tick's boss update (all triggers of the pass and the ANI shapes of that frame
        //  have happened) -- so every earlier violet / red hit of the data's order still happens before it. Only when the checker exists
        //  (Parrying_Attack == 1). The existing parry branch's own +18 (DamagePlayer) is not added: no hit was parried.
        public static int ProtoQaCheckerMs(int group, int action) => group >= 0
            && group <= 2
            && action == ProtoNsK1 ? (group == 0 ? 1970 : group == 1 ? 1961 : 3940)
         : group == ProtoDaGroup
             && action == ProtoDa3 ? 7720 : group == ProtoSpGroup
                 && action == ProtoSp3 ? 2530 : group == ProtoDdGroup && action == ProtoDd2 ? ProtoDrilRules.CheckerMs
         : group == ProtoIsGroup && action == ProtoIs2 ? ProtoInfinityRules.CheckerMs : group == ProtoOlGroup
             && action == ProtoOlEnd ? ProtoOverloadRules.CheckerMs
         : group == ProtoSdGroup
             ? ProtoSdCheckerMs(action)
             : group == ProtoTcGroup && action == ProtoTc4
                 ? ProtoTowerRules.CheckerMs
                 : -1; // v205 Tower_Attack_4 CHECK FRAME 13 (4320); v202 Overload_2_End CHECK FRAME 8 (3520); v203 Sword_Dance _1_1 / _2_1 / _3_1 / _4 CHECK FRAME 6 / 17 / 7 / 34 (1300 / 2150 / 1120 / 4620)
                       // // v199 Dril_Drop_2 CHECK FRAME 19 (2860); v201 Inifinity_Slash_2 CHECK FRAME 12 (5080)
        void ProtoQaForcedParry(int from, int now)
        {
            int ms = ProtoQaCheckerMs(ProtoNsGroup, ProtoNsAction);

            if (ms < 0
                || ProtoParrying != 1 && ProtoNsGroup != ProtoSdGroup && ProtoNsGroup != ProtoTcGroup
                || !(from < ms * 3 && ms * 3 <= now))
            {
                return;
            }

            if (ProtoNsGroup == ProtoSdGroup)
            {
                ProtoSdQaParry();
                return;
            } // v203: Sword_Dance's checkers are always created (no Parry_Enable / Parrying_Attack)
            if (ProtoNsGroup == ProtoTcGroup)
            {
                ProtoTcQaParry();
                return;
            } // v205: Tower_Attack_4's checker is always created (B10 without Parry_Enable)
            ProtoNsParries++;
            Emit(
                ProtoNsGroup == ProtoDaGroup
                    ? "ProtoDashParry"
                    : ProtoNsGroup == ProtoSpGroup
                        ? "ProtoSpinParry"
                        : ProtoNsGroup == ProtoDdGroup
                            ? "ProtoDrillParry"
                            : ProtoNsGroup == ProtoIsGroup
                                ? "ProtoInfParry"
                                : ProtoNsGroup == ProtoOlGroup ? "ProtoOlParry" : "ProtoNsParry",
                Boss.Position,
                ProtoNsGroup,
                -1);
            ProtoNsEnter(ProtoNsParry);
        }
        // v197 (ENGINE-Q-TRIGGER 2-1, engine-confirmed): [SET GROUP ACTION] / [SET ATTACK ACTION] / SET CUSTOM ACTION do not stop the trigger
        //  (packet 5). So a trigger that changes the action only records the request here; every other trigger of the same pass (all of
        //  (from, now] of the old action) still runs, and the request is applied when the pass is over. The tick the request really applies in
        //  a raid is engine-unconfirmed (the packet-5 reply was not found): it is kept at the end of the same tick, as before. Two requests in one
        //  Transient: -1 outside a pass (never carried between ticks, so it is not checkpointed).
        int protoNsReq = -1;

        void ProtoNsRequest(int action) => protoNsReq = action;

        // the action's triggers between (from, now] (1/3 ms); true when the action changed (the caller runs the new one from its frame 0)
        bool ProtoNsEvents(int from, int now)
        {
            protoNsReq = -1;
            int was = ProtoNsAction;
            bool ended = ProtoNsPass(from, now);
            int req = protoNsReq;
            protoNsReq = -1;

            if (ProtoNsGroup < 0)
            {
                return true; // Attack_Off's end (the group is over)
            }

            if (req < 0)
            {
                return ended;
            }

            if (ProtoNsGroup == ProtoSpGroup && was == ProtoSp1)
            {
                ProtoSpLeave1(); // v197 Spinning_1 -> 2 (RaidSimulation.ProtoSpinning.cs)
            }

            ProtoNsEnter(req);
            return true;
        }

        bool ProtoNsPass(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            int g = ProtoNsGroup, a = ProtoNsAction;

            if (a == ProtoNsOn)
            {
                if (F(0))
                {
                    ProtoAttMode = 1;
                }

                if (F(ProtoSlashRules.OnMs))
                {
                    ProtoNsRequest(ProtoNsK0); // f5: SET ATTACK ACTION o:Att_SaveAction
                }

                return false;
            }

            if (a == ProtoNsOff)
            {
                if (F(0))
                {
                    ProtoAttMode = 0;
                }

                if (F(ProtoSlashRules.OffMs))
                {
                    ProtoNsEnd();
                    Emit("ProtoNormalSlashEnd", Boss.Position, g, -1);
                    return true;
                }

                return false;
            }

            if (g == ProtoDaGroup)
            {
                return ProtoDaEvents(from, now); // v195 Dash_Attack (group 3)
            }

            if (g == ProtoSpGroup)
            {
                return ProtoSpEvents(from, now); // v196 Spinning (group 4)
            }

            if (g == ProtoCfGroup)
            {
                return ProtoCfEvents(from, now); // v198 Crack_Field (group 5)
            }

            if (g == ProtoDdGroup)
            {
                return ProtoDdEvents(from, now); // v199 Dril_Drop (group 6)
            }

            if (g == ProtoLsGroup)
            {
                return ProtoLsEvents(from, now); // v200 Laser_Surge (group 7)
            }

            if (g == ProtoIsGroup)
            {
                return ProtoIsEvents(from, now); // v201 Infinity_Slash (group 8)
            }

            if (g == ProtoOlGroup)
            {
                return ProtoOlEvents(from, now); // v202 Overload (group 9)
            }

            if (g == ProtoSdGroup)
            {
                return ProtoSdEvents(from, now); // v203 Sword_Dance (group 10)
            }

            if (g == ProtoFzGroup)
            {
                return ProtoFzEvents(from, now); // v204 Frenzy (group 11, a main pattern)
            }

            if (g == ProtoTcGroup)
            {
                return ProtoTcEvents(from, now); // v205 Tower_Calling (group 12, a main pattern; + Map_Out)
            }

            int end = ProtoSlashRules.EndMs[g * 4 + a - 1];

            if (a == ProtoNsParry)
            {
                if (F(0))
                {
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f); // [NEUTRALIZE SHIELD GAUGE CHANGE] % -10
                    }

                    Emit("ProtoNsParryBranch", Boss.Position, g, -1);

                    if (g == 0)
                    {
                        ProtoMoveSelf(-10, 0, 0, MvStopUnable | MvFrame, true, 0, 260);
                    }
                    else if (g == 1)
                    {
                        ProtoMoveSelf(-150, 80, 2, MvStopUnable | MvFrame, false, 0, 550);
                    }
                    else
                    {
                        ProtoMoveSelf(-250, 0, 1, MvStopUnable | MvFrame, false, 0, 520);
                    }
                }

                if (g == 0)
                {
                    if (F(260))
                    {
                        ProtoMoveSelf(-200, 0, 1, MvStopUnable | MvFrame, true, 260, 500);
                    }

                    if (F(760))
                    {
                        ProtoMoveSelf(-60, 0, 0, MvStopUnable | MvFrame, true, 760, 520);
                    }
                }
                else if (g == 1)
                {
                    if (F(550))
                    {
                        ProtoMoveSelf(-150, 0, 0, MvStopUnable | MvFrame, false, 550, 600);
                    }

                    if (F(1150))
                    {
                        ProtoMoveSelf(-40, 0, 1, MvStopUnable | MvFrame, true, 1150, 220);
                    }
                }
                else
                {
                    if (F(520))
                    {
                        ProtoMoveSelf(-80, 0, 0, MvStopUnable | MvFrame, true, 520, 510);
                    }
                }

                if (F(end))
                {
                    ProtoNsRequest(ProtoNsOff);
                }

                return false;
            }

            if (g == 0)
            {
                if (a == ProtoNsK0)
                {
                    if (F(820))
                    {
                        ProtoNsRepOn = 1;
                        ProtoNsCount = 0;
                        ProtoNsBase = now - 300;
                    } // [IS IN FRAME] 6 + [CHECK TIME EX] 100 [REPEAT] 3 [IMMEDIATE]
                    if (ProtoNsRepOn == 1 && now < 2720 * 3 && ProtoNsCount < 3 && now - ProtoNsBase >= 300)
                    {
                        ProtoNsBase += 300;
                        ProtoNsCount++;
                        ProtoBullet(
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            ProtoNsRr(50, 200),
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            3000);
                        ProtoBullet(
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            ProtoNsRr(-200, -50),
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            3000);
                    }

                    if (F(2720))
                    {
                        ProtoRing(100, 80);
                    }
                }
                else if (a == ProtoNsK1)
                {
                    if (F(0))
                    {
                        ProtoNsParryDecision();
                        var t = ProtoNsPick(false);

                        if (t != null)
                        {
                            ProtoNsTarget = t.Id;
                            ProtoWarning(t, 1, 1850, 1200, 600);
                        }
                    }

                    if (F(1600))
                    {
                        var w = ProtoNsWarning(1);

                        if (w != null)
                        {
                            ProtoNsFace(w.Position);
                            ProtoMoveTo(EldirPx(w.Position), 0, 1, MvStopChange | MvFrame, ProtoNsTick * 50 + 1600 * 3, 250 * 3, w.Id);
                        }
                    }

                    if (F(1910) || F(1970))
                    {
                        ProtoNsHits = 0; // [FRAME SET] 7 8 -> [ATTACKRECT] RESET
                    }
                }
                else
                {
                    if (F(0))
                    {
                        ProtoMoveSelf(-350, 0, 0, MvStopUnable | MvFrame, true, 0, 300);
                    }

                    if (F(300))
                    {
                        ProtoMoveSelf(-50, 0, 1, MvStopUnable | MvFrame, true, 300, 1120);
                    }

                    if (F(1420))
                    {
                        ProtoRing(0, 100);
                        ProtoNsRepOn = 1;
                        ProtoNsCount = 0;
                        ProtoNsBase = now - 150;
                        ProtoNsAreaHit(1000, 500);
                    }

                    if (ProtoNsRepOn == 1 && ProtoNsCount < 10 && now - ProtoNsBase >= 150)
                    {
                        ProtoNsBase += 150;
                        ProtoNsCount++;
                        ProtoBullet(
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            ProtoNsRr(150, 250),
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            3000);
                    }

                    if (F(1980))
                    {
                        ProtoConverter();
                    }
                }
            }
            else if (g == 1)
            {
                if (a == ProtoNsK0)
                {
                    if (F(0))
                    {
                        ProtoSlashTargets();
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        if (F(NsDashMs[k]))
                        {
                            if (k > 0)
                            {
                                ProtoNsHits = 0; // B6 / B10: [ATTACKRECT] RESET
                            }

                            var m = ProtoNsSlashTarget(k);

                            if (m != null)
                            {
                                ProtoNsFace(m.Position);
                                var p = EldirPx(m.Position);
                                ProtoMoveTo(
                                    new Vector2(p.x + (ProtoNsFacing > 0 ? -100 : 100), p.y),
                                    0,
                                    1,
                                    MvFrame,
                                    ProtoNsTick * 50 + NsDashMs[k] * 3,
                                    340 * 3,
                                    -1);
                            }
                        }

                        if (F(NsHitMs[k]))
                        {
                            if (k == 2)
                            {
                                ProtoRing(100, 80);
                                ProtoNsRepOn = 1;
                                ProtoNsCount = 0;
                                ProtoNsBase = now - 360;
                            }

                            var m = ProtoNsSlashTarget(k);

                            if (m != null)
                            {
                                m.Active = false;
                                Emit("ProtoSlashTargetEnd", m.Position, k, -1);
                            } // SET CUSTOM ACTION 0 -> End
                        }
                    }

                    if (ProtoNsRepOn == 1 && ProtoNsCount < 4 && now - ProtoNsBase >= 360)
                    {
                        ProtoNsBase += 360;
                        ProtoNsCount++;
                        ProtoBullet(
                            ProtoNsRr(-60, 60),
                            ProtoNsRr(80, 120),
                            ProtoNsRr(-100, 100),
                            ProtoNsRr(-40, 40),
                            ProtoNsRr(80, 150),
                            3000);
                    }

                    if (F(4240))
                    {
                        ProtoNsRepOn = 0; // T10 after T9 on the same tick
                    }
                }
                else if (a == ProtoNsK1)
                {
                    if (F(0))
                    {
                        ProtoNsParryDecision();
                        var t = ProtoNsPick(true);

                        if (t != null)
                        {
                            ProtoNsTarget = t.Id;
                            ProtoWarning(t, 2, 1720, 1120, 500);
                        }
                    }

                    if (F(1120))
                    {
                        var w = ProtoNsWarning(2);

                        if (w != null)
                        {
                            ProtoNsFace(w.Position);
                            ProtoMoveTo(
                                EldirPx(w.Position),
                                0,
                                2,
                                MvStopChange | MvFrame,
                                ProtoNsTick * 50 + 1120 * 3,
                                721 * 3,
                                -1,
                                250f + w.StartHeight);
                        }
                    }

                    if (F(1841))
                    {
                        ProtoMoveSelf(-80, 80, 2, MvStopChange | MvFrame, false, 1841, 320); // SET SPEED Z 0 + back 80
                    }

                    if (F(1901) || F(1961))
                    {
                        ProtoNsHits = 0;
                    }
                }
                else
                {
                    if (F(0))
                    {
                        ProtoMoveSelf(-350, 0, 0, MvStopUnable | MvFrame, true, 0, 300);
                    }

                    if (F(300))
                    {
                        ProtoMoveSelf(-50, 0, 1, MvStopUnable | MvFrame, true, 300, 1120);
                    }

                    if (F(1420))
                    {
                        ProtoRing(0, 100);
                        ProtoNsRepOn = 1;
                        ProtoNsCount = 0;
                        ProtoNsBase = now - 180;
                        ProtoNsAreaHit(1400, 500);
                    }

                    if (ProtoNsRepOn == 1 && ProtoNsCount < 8 && now - ProtoNsBase >= 180)
                    {
                        ProtoNsBase += 180;
                        ProtoNsCount++;
                        ProtoBullet(60, ProtoNsRr(100, 150), ProtoNsRr(100, 300), ProtoNsRr(-60, 60), ProtoNsRr(120, 160), 2000);
                    }
                }
            }
            else
            {
                if (a == ProtoNsK0)
                {
                    if (F(0))
                    {
                        var t = ProtoNsPick(false);

                        if (t != null)
                        {
                            ProtoNsTarget = t.Id;
                            var p = EldirPx(t.Position);
                            ProtoNsFacing = p.x >= EldirPx(Boss.Position).x ? -1 : 1; // SET DIRECTION LEFT / RIGHT
                            ProtoMoveTo(
                                new Vector2(p.x + (ProtoNsFacing > 0 ? -250 : 250), p.y),
                                0,
                                0,
                                MvStopUnable | MvFrame,
                                ProtoNsTick * 50,
                                400 * 3,
                                -1);
                        }
                    }

                    if (F(400))
                    {
                        ProtoMoveSelf(-50, 0, 1, MvStopUnable | MvFrame, true, 400, 960);
                    }

                    if (F(1360))
                    {
                        ProtoRing(0, 100);
                        ProtoNsAreaHit(1400, 500);
                    }
                }
                else if (a == ProtoNsK1)
                {
                    if (F(0))
                    {
                        var t = ProtoNsPick(false);

                        if (t != null)
                        {
                            ProtoNsTarget = t.Id;
                            ProtoNsFace(t.Position);
                            ProtoMoveTo(EldirPx(t.Position), 0, 1, MvFrame, ProtoNsTick * 50, 400 * 3, -1);
                        }
                    }

                    if (F(1460))
                    {
                        ProtoScreenSlash(0, ProtoNsRr(150, 250), true, ProtoNsRr(-20, 20), 2360);
                        ProtoScreenSlash(0, ProtoNsRr(250, 350), true, ProtoNsRr(-20, 20), 2360);
                        ProtoScreenSlash(0, ProtoNsRr(350, 450), true, ProtoNsRr(-20, 20), 2360);
                    }

                    if (F(1860))
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            ProtoScreenSlash(
                                ProtoNsRr(NsVertLo[k], NsVertLo[k + 1]),
                                EldirRoomMaxY,
                                false,
                                ProtoNsRr(70, 110),
                                1960); // x rr(0,360) / rr(360,720) / rr(720,1080) / rr(1080,1420), y c:Map_End_D_Y
                        }
                    }

                    if (F(2420))
                    {
                        ProtoNsParryDecision();
                        var t = ProtoNsPick(false);

                        if (t != null)
                        {
                            ProtoNsTarget = t.Id;
                            ProtoNsFace(t.Position);
                            var p = EldirPx(t.Position);
                            ProtoMoveTo(new Vector2(p.x + (ProtoNsFacing > 0 ? -250 : 250), p.y), 0, 1, 0, TickIndex * 50, 450 * 3, -1);
                        }
                    } // [TIME] 450
                    if (F(3820))
                    {
                        ProtoMoveSelf(400, 0, 1, 0, true, -1, 400); // [TIME] 400 forward
                    }

                    if (F(3880) || F(3940))
                    {
                        ProtoNsHits = 0;
                    }

                    if (F(4620))
                    {
                        ProtoNsFacing = -ProtoNsFacing; // SET DIRECTION REVERSE
                    }
                }
                else
                {
                    if (F(0))
                    {
                        ProtoNsFacing = EldirPx(Boss.Position).x < ProtoSlashRules.CentreX ? 1 : -1;
                        ProtoMoveTo(
                            new Vector2(ProtoSlashRules.CentreX, ProtoSlashRules.CentreY),
                            0,
                            0,
                            MvFrame,
                            ProtoNsTick * 50,
                            400 * 3,
                            -1);
                    }

                    if (F(940))
                    {
                        float y = EldirPx(Boss.Position).y;
                        ProtoSlashLine(y, ProtoNsRr(-16, -12));
                        ProtoSlashLine(y, ProtoNsRr(12, 16));
                    }

                    if (F(2800))
                    {
                        ProtoMoveSelf(0, 40, 2, MvStopUnable | MvFrame, false, 2800, 560);
                    }

                    if (F(4160))
                    {
                        ProtoNsRepOn = 1;
                        ProtoNsCount = 0;
                        ProtoNsBase = now - 450;
                    }

                    if (ProtoNsRepOn == 1 && ProtoNsCount < 4 && now - ProtoNsBase >= 450)
                    {
                        ProtoNsBase += 450;
                        ProtoNsCount++;
                        ProtoNsFarHit(300);
                    }
                }
            }

            if (F(end))
            {
                ProtoNsRequest(a == ProtoNsK2 ? ProtoNsOff : a + 1);
            }

            return false;
        }

        // the ANI attack shapes of the current frame against every player's [DAMAGE BOX]es
        void ProtoNsShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            int g = ProtoNsGroup, a = ProtoNsAction;

            if (g == ProtoDaGroup)
            {
                ProtoDaShapes(now);
                return;
            } // v195
            if (g == ProtoSpGroup)
            {
                ProtoSpShapes(now);
                return;
            } // v196
            if (g == ProtoCfGroup)
            {
                ProtoCfShapes(now);
                return;
            } // v198
            if (g == ProtoDdGroup)
            {
                ProtoDdShapes(now);
                return;
            } // v199
            if (g == ProtoLsGroup)
            {
                return; // v200: full_circuit_0 / 1 / 3 have no attack shapes (every Laser_Surge hit comes from its passives)
            }

            if (g == ProtoOlGroup)
            {
                ProtoOlShapes(now);
                return;
            } // v202
            if (g == ProtoSdGroup)
            {
                ProtoSdShapes(now);
                return;
            } // v203
            if (g == ProtoFzGroup)
            {
                return; // v204: no Frenzy body ANI has an attack shape (spec 0-5)
            }

            if (g == ProtoTcGroup)
            {
                ProtoTcShapes(now);
                return;
            } // v205
            if (g == ProtoIsGroup)
            {
                return; // v201: slash_start / slash_loop / slash_end / infslash_parry have no attack shapes (spec 0-4)
            }

            if (a == ProtoNsK0)
            {
                if (g == 0 && In(2720, 2880) || g == 1 && (In(1980, 2120) || In(3000, 3140) || In(4000, 4120)))
                {
                    ProtoNsBossShape(1, ProtoSlashRules.CircleSlash, ProtoSlashRules.SlashBonus, ProtoNsSlashHit, 0);
                }
            }
            else if (a == ProtoNsK1)
            {
                int cue = ProtoParrying == 1 ? 2 : 0;

                if (g == 0 && In(1850, 2050))
                {
                    ProtoNsBossShape(1, ProtoSlashRules.CircleCounter, ProtoSlashRules.CounterBonus, ProtoNsCounterHit, cue);
                }
                else if (g == 1 && In(1841, 2021))
                {
                    ProtoNsBossShape(2, ProtoSlashRules.SphereCounter, ProtoSlashRules.CounterBonus, ProtoNsCounterHit, cue);
                }
                else if (g == 2 && In(3820, 4540))
                {
                    ProtoNsBossShape(0, ProtoSlashRules.BoxCounter, ProtoSlashRules.CounterBonus, ProtoNsCounterHit, cue);
                }
            }
        }

        void ProtoNsBossShape(int kind, float[] s, float bonus, string tag, int cue)
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, cue) || (ProtoNsHits & (1 << p.Id)) != 0)
                {
                    continue;
                }

                if (!ProtoNsTouch(p, kind, s, b.x, b.y, ProtoNsZ, ProtoNsFacing))
                {
                    continue;
                }

                ProtoNsHits |= 1 << p.Id;
                ProtoNsHit(p, bonus, tag, cue);
            }
        }

        // ON CHARACTER PARRYING SUCCESS with a perfect checker (called from DamagePlayer's parry branch): _k_1 -> _k_Parry
        void ProtoNsParried(AttackZone z)
        {
            if (z.GuardCue != 2
                || ProtoNsGroup < 0
                || ProtoNsGroup == ProtoFzGroup
                || ProtoNsGroup == ProtoTcGroup
                || ProtoNsAction != ProtoNsK1
                || ProtoParrying != 1)
            {
                return; // v204: Frenzy has no checker (its action 2 is Start_1)
            }

            ProtoNsParries++;
            Emit("ProtoNsParry", Boss.Position, ProtoNsGroup, -1);
            ProtoNsEnter(ProtoNsParry); // SET GROUP ACTION Normal_Slash_k 4
        }

        // ---------------- helpers ----------------
        int ProtoNsRr(int a, int b) => EldirRrF(a, b);
        // v205: protoNsRoom = the room of the passive being updated (UpdateProtoNsObjects; the tower rooms' pulse_bullets of Tower_Calling) -- BossRoom
        //  everywhere else (transient, never carried between ticks: not checkpointed); every boss-made object has RoomId BossRoom, so nothing changes for them
        int protoNsRoom = BossRoom;

        bool ProtoNsAlive(PlayerState p) => p.Hp > 0 && !p.Departed && p.RoomId == protoNsRoom;

        PlayerState ProtoNsPick(bool far)
        {
            PlayerState best = null;
            int bd = far ? -1 : int.MaxValue;
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsAlive(p))
                {
                    continue;
                }

                int d = EldirSprayRules.Distance(b, EldirPx(p.Position));

                if (far ? d > bd : d < bd)
                {
                    best = p;
                    bd = d;
                }
            }

            return best;
        }

        PlayerState ProtoNsRandomPlayer()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (ProtoNsAlive(Players[i]))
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
                if (ProtoNsAlive(Players[i]) && k-- == 0)
                {
                    return Players[i];
                }
            }

            return null;
        }

        void ProtoNsFace(Vector2 world)
        {
            ProtoNsFacing = EldirPx(world).x >= EldirPx(Boss.Position).x ? 1 : -1;
        } // SET DIRECTION TO CHECKUP
        NabelObjective ProtoNsWarning(int id)
        {
            NabelObjective w = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoTargetWarning && o.Variant == id)
                {
                    w = o;
                }
            }

            return w;
        }

        NabelObjective ProtoNsSlashTarget(int n)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoSlashTarget && o.Variant == n)
                {
                    return o;
                }
            }

            return null;
        }

        bool ProtoNsCanTouch(PlayerState p, int cue) => ProtoNsAlive(p)
            && p.Id >= 0
            && p.Id <= 30
            && (p.Invulnerable <= 0f || NabelGuard.CanBlock(p.Guard, TickIndex, cue > 0));

        void ProtoNsHit(PlayerState p, float bonus, string tag, int cue)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus), tag);
            z.TargetId = p.Id;
            z.GuardCue = cue;
            z.SourceAction = ProtoNsSrc;
            AddEnemy(z, 0, ref end);
            z.RoomId = protoNsRoom; // v205: the passive's room (BossRoom but for the tower rooms' bullets)
            Emit(tag, p.Position, cue, p.Id);
        }

        // a shape (x y z w d h) on an object at (ox, oy, oz) facing dir, against the player's boxes: 0 ATTACK BOX, 1 ATTACK CIRCLE, 2 ATTACK SPHERE
        bool ProtoNsTouch(PlayerState p, int kind, float[] s, float ox, float oy, float oz, int dir)
        {
            float sx = ox + (dir < 0 ? -(s[0] + s[3]) : s[0]), sy = oy + s[1], sz = oz + s[2];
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
                float bx = q.x + b.X, by = q.y + b.Y, bz = pz + b.Z;
                bool hit = kind == 0 ? ProtoSlashRules.BoxHitsBox(sx, sy, sz, s[3], s[4], s[5], bx, by, bz, b.W, b.D, b.H)
                 : kind == 1 ? ProtoSlashRules.CircleHitsBox(sx, sy, sz, s[3], s[4], s[5], bx, by, bz, b.W, b.D, b.H)
                 : EldirArcRules.SphereHitsBox(sx, sy, sz, s[3], s[4], s[5], bx, by, bz, b.W, b.D, b.H);

                if (hit)
                {
                    return true;
                }
            }

            return false;
        }

        // [WHICH ENEMY] [IS IN SIMPLE WARNING CIRCLE AREA] POS PARENT 0 0 -> APPEND HIT AT DAMAGER POS (Attack_Slash), once
        void ProtoNsAreaHit(float diameter, float inner)
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(EldirSprayRules.Distance(b, EldirPx(p.Position)), diameter, inner))
                {
                    ProtoNsHit(p, ProtoSlashRules.SlashBonus, ProtoNsSlashHit, 0);
                }
            }
        }

        // _2_2: [WHICH ENEMY] [DISTANCE] > r [IS DAMAGE ENABLE] 1 -> APPEND HIT
        void ProtoNsFarHit(int r)
        {
            var b = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                if (EldirSprayRules.Distance(b, EldirPx(p.Position)) > r)
                {
                    ProtoNsHit(p, ProtoSlashRules.SlashBonus, ProtoNsSlashHit, 0);
                }
            }
        }

        // ---------------- the boss's INTERPOLATION MOVE TARGET ----------------
        // a move to a map point (px) from the boss's current position; type 0 UNIFORM / 1 ACCEL / 2 PARABOLA (peak = OFFSET z + target z) /
        //  3 REVERSE ACCEL; startU / lenU absolute 1/3 ms; trace = an object to trace (TRACE MOVING TARGET, offset 0)
        //  still there is IGNORED (not a replacement). No move of the built groups is STOP. The record is per action ctx, so a record left by the
        //  previous action (no STOP WHEN ACTION CHANGE, [TIME] move) does not block the new action's move; this single record then takes the new
        //  move as before (the engine would run both -- two records cannot be held here; no data case reaches it).
        bool ProtoMoveTo(Vector2 toPx, float toZ, int type, int flags, int startU, int lenU, int trace, float peak = 0)
        {
            if (ProtoMvOn != 0 && (ProtoMvFlags & MvHere) != 0)
            {
                Emit("ProtoMoveIgnored", Boss.Position, ProtoNsSrc, -1);
                return false;
            }

            flags |= MvHere;
            ProtoMvOn = 1;
            ProtoMvType = type;
            ProtoMvFlags = flags;
            ProtoMvStart = startU;
            ProtoMvLen = Math.Max(1, lenU);
            ProtoMvTrace = trace;
            ProtoMvFrom = EldirPx(Boss.Position);
            ProtoMvFromZ = ProtoNsZ;
            ProtoMvTo = toPx;
            ProtoMvToZ = toZ;
            ProtoMvPeak = peak;
            return true;
        }

        // a move with the boss itself as the target: OFFSET (ox * facing, 0, oz); [FRAME] moves start at the frame's start (ms), [TIME] moves
        //  (startMs < 0) now; zeroZ = USE ZPOS ZERO
        void ProtoMoveSelf(float ox, float oz, int type, int flags, bool zeroZ, int startMs, int lenMs)
        {
            var b = EldirPx(Boss.Position);
            var to = new Vector2(b.x + (ProtoNsFacing > 0 ? ox : -ox), b.y);
            int start = startMs < 0 ? TickIndex * 50 : ProtoNsTick * 50 + startMs * 3;

            if (type == 2)
            {
                ProtoMoveTo(to, 0, 2, flags, start, lenMs * 3, -1, oz + ProtoNsZ);
            }
            else
            {
                ProtoMoveTo(to, zeroZ ? 0 : ProtoNsZ + oz, type, flags, start, lenMs * 3, -1);
            }
        }

        void ProtoNsMoveEnd()
        { // the end point (PARABOLA: z 0), then the record is deleted
            var to = ProtoMvTo;

            if (ProtoMvTrace >= 0)
            {
                var o = ProtoNsObject(ProtoMvTrace);

                if (o != null)
                {
                    to = EldirPx(o.Position);
                }
            }

            if (EldirSprayRules.Movable(to.x, to.y))
            {
                Boss.Position = EldirMap(to.x, to.y);
            }

            ProtoNsZ = ProtoMvType == 2 ? 0 : ProtoMvToZ;
            ProtoMvOn = 0;
        }

        NabelObjective ProtoNsObject(int id)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (EldirObjects[i].Active && EldirObjects[i].Id == id)
                {
                    return EldirObjects[i];
                }
            }

            return null;
        }

        void ProtoNsApplyMove()
        {
            if (ProtoMvOn == 0)
            {
                return;
            }

            int t = TickIndex * 50 - ProtoMvStart;

            if (t < 0)
            {
                return;
            }

            if (t >= ProtoMvLen)
            {
                ProtoNsMoveEnd();
                return;
            }

            var to = ProtoMvTo;

            if (ProtoMvTrace >= 0)
            {
                var o = ProtoNsObject(ProtoMvTrace);

                if (o != null)
                {
                    to = EldirPx(o.Position);
                }
            }

            double u = (double)t / ProtoMvLen, c = ProtoSlashRules.Curve(ProtoMvType == 2 ? 0 : ProtoMvType, u);
            float x = ProtoMvFrom.x + (float)Math.Truncate((to.x - ProtoMvFrom.x) * c),
                y = ProtoMvFrom.y + (float)Math.Truncate((to.y - ProtoMvFrom.y) * c);
            float z = ProtoMvType == 2
                ? (float)(ProtoMvFromZ * (1 - u)) + (float)Math.Truncate(Math.Sin(Math.PI * u) * ProtoMvPeak)
                : ProtoMvFromZ + (float)((ProtoMvToZ - ProtoMvFromZ) * c);
            ProtoNsZ = z;

            if (EldirSprayRules.Movable(x, y))
            {
                Boss.Position = EldirMap(x, y);
            }
            else if ((ProtoMvFlags & MvStopUnable) != 0)
            {
                ProtoMvOn = 0; // [STOP MOVE UNABLE POS]: the move ends where it is
            }
        }

        // ---------------- passive objects ----------------
        int ProtoObjAge(NabelObjective o) => (TickIndex - o.StateStartTick) * 50; // 1/3 ms in the object's action
                                                                                  // created relative to the boss: POS (x mirrored with the boss's facing, y, z added to the boss's z)
        NabelObjective ProtoNsSpawn(NabelObjectiveKind kind, float relX, float relY, float relZ)
        {
            var b = EldirPx(Boss.Position);
            var o = EldirSpawn(kind, EldirMap(b.x + (ProtoNsFacing > 0 ? relX : -relX), b.y + relY), -1);
            o.StartHeight = ProtoNsZ + relZ;
            o.Direction = ProtoNsFacing;
            o.State = 0;
            o.Counter = 0;
            return o;
        }

        // ring_slash (Kind ProtoRingSlash): Variant = Ring_Scale arg (80 / 100); TrackingOffset = (Ring_Distance D, Ring_Distance_Interval);
        //  Hp = Ring_Distance_Current; MaxHp = Ring_Scale (drawing); Progress = Start's T4 on; NextActionTick = the [CHECK TIME EX] base (1/3 ms in
        //  the state); Counter = the expansion's hit set; State 0 Ring_Start, 1 Ring_Loop, 2 Ring_Expension, 3 Ring_End.
        void ProtoRing(float relX, int scale)
        {
            var o = ProtoNsSpawn(NabelObjectiveKind.ProtoRingSlash, relX, 0, 60);
            o.Variant = scale;
            float D = 420f * scale * .01f, outD = D * 6f;
            o.TrackingOffset = new Vector2(D, (outD - D) / ProtoSlashRules.RingExpUnitMs);
            o.Hp = D;
            o.MaxHp = scale;
            o.Progress = 0;
            o.NextActionTick = 0;
            Emit("ProtoRingSlash", o.Position, scale, -1);
        }

        void UpdateProtoRing(NabelObjective o)
        {
            int a = ProtoObjAge(o);
            float D = o.TrackingOffset.x, step = o.TrackingOffset.y, S = o.Variant;

            if (o.ArcHeight == 1f && o.State < 2)
            {
                o.Position = Boss.Position; // v196 Spinning_1: FOLLOWING TARGET 1 1 0 (x / y of the boss; z stays)
            }

            if (o.State == 0)
            {
                if (a >= ProtoSlashRules.RingStartMs * 3)
                {
                    EldirState(o, 1);
                    o.NextActionTick = -ProtoSlashRules.RingEveryMs * 3;
                    a = 0;
                }
                else
                {
                    if (o.Progress == 0 && a > ProtoSlashRules.RingFirstMs * 3)
                    {
                        o.Progress = 1;
                        o.NextActionTick = a - ProtoSlashRules.RingEveryMs * 3;
                    } // T3 [CHECK TIME] 250 [LIMIT] 1 -> T4 on
                    if (o.Progress == 1 && a - o.NextActionTick >= ProtoSlashRules.RingEveryMs * 3)
                    {
                        o.NextActionTick += ProtoSlashRules.RingEveryMs * 3;
                        ProtoRingBand(
                            o,
                            2 * D + 50 * S * .01f,
                            2 * D - 50 * S * .01f,
                            ProtoSlashRules.RingStartZ,
                            ProtoSlashRules.RingLoopBonus,
                            ProtoNsRingLoopHit,
                            false);
                    }

                    return;
                }
            }

            if (o.State == 1)
            {
                if (a - o.NextActionTick >= ProtoSlashRules.RingEveryMs * 3)
                {
                    o.NextActionTick += ProtoSlashRules.RingEveryMs * 3;
                    ProtoRingBand(
                        o,
                        2 * D + 50 * S * .01f,
                        2 * D - 50 * S * .01f,
                        o.StartHeight,
                        ProtoSlashRules.RingLoopBonus,
                        ProtoNsRingLoopHit,
                        false);
                }

                if (a > ProtoSlashRules.RingLoopMs * 3)
                {
                    EldirState(o, 2);
                    o.Counter = 0;
                    o.ArcHeight = 0; /* v196: Ring_Expension removes the move parent */
                    o.NextActionTick = -ProtoSlashRules.RingExpUnitMs * 3;
                    a = 0;
                }
                else
                {
                    return;
                }
            }

            if (o.State == 2)
            {
                ProtoRingBand(
                    o,
                    2 * o.Hp + step,
                    2 * o.Hp - step,
                    o.StartHeight,
                    ProtoSlashRules.RingExpBonus,
                    ProtoNsRingExpHit,
                    true); // T0 every frame
                if (a - o.NextActionTick >= ProtoSlashRules.RingExpUnitMs * 3)
                {
                    o.NextActionTick += ProtoSlashRules.RingExpUnitMs * 3;
                    o.Hp += step;
                    o.MaxHp += (Math.Min(S * 6f, 400f) - S) / ProtoSlashRules.RingExpUnitMs;
                } // v202: Ring_Scale_Max = clamp(S x 6, 0, 400) (drawing only; S 80 / 100 / 140 unchanged, S 60 -> 360) // Update_Ring
                if (a > ProtoSlashRules.RingExpMs * 3)
                {
                    EldirState(o, 3);
                }

                return;
            }

            if (a >= ProtoSlashRules.RingEndMs * 3)
            {
                o.Active = false;
            }
        }

        void ProtoRingBand(NabelObjective o, float diameter, float inner, float maxZ, float bonus, string tag, bool once)
        {
            var c = EldirPx(o.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0) || once && (o.Counter & (1 << p.Id)) != 0)
                {
                    continue;
                }

                if (p.JumpHeight * ProtoSlashRules.HeightPx > maxZ)
                {
                    continue; // [ZPOS] <=
                }

                if (!ProtoSlashRules.InRing(EldirSprayRules.Distance(c, EldirPx(p.Position)), diameter, inner))
                {
                    continue;
                }

                if (once)
                {
                    o.Counter |= 1 << p.Id;
                }

                ProtoNsHit(p, bonus, tag, 0);
            }
        }

        // pulse_bullet (Kind ProtoPulseBullet): Required = Loop_Time (ms, after its rr); OwnerId = the saved target; Destination = Dest (the
        //  warned burst / arrow point, world) and the move's end; the move record: Anchor = start (world), Hp = start z, MaxHp = end z, Progress =
        //  start tick, Variant = length ms x 4 + curve; Counter = players hit; State 0 Start, 1 Loop, 2 Loop (Dest warned at StateStartTick),
        //  3 Chase, 4 Boom, 5 Changing (warned at StateStartTick), 6 Arrow_Chase_0, 7 Arrow_End.
        //  v197: TrackingOffset / ArcHeight = FirstSpeed_X / _Y (px) and FirstSpeed_Z until Loop's T0, then the Loop drift velocity (px / s, map
        //  axes, see ProtoBulletDrift).
        void ProtoBullet(int relX, int relZ, int sx, int sy, int sz, int loopMs)
        {
            var o = ProtoNsSpawn(NabelObjectiveKind.ProtoPulseBullet, relX, 0, relZ);
            o.TrackingOffset = new Vector2(sx, sy);
            o.ArcHeight = sz; // ARG FirstSpeed_X / _Y / _Z (kept for Loop's SET SPEED)
            o.Required = ProtoNsRr(loopMs - 1000, loopMs + 1000); // Start ON SET ACTION: Loop_Time = rr(Loop_Time - 1000, Loop_Time + 1000)
            var p = EldirPx(o.Position);
            ProtoObjMove(
                o,
                EldirMap(p.x + (o.Direction > 0 ? sx : -sx), p.y + sy),
                o.StartHeight + sz,
                1,
                ProtoSlashRules.BulletStartMs); // [FRAME] 0 12 ACCEL
        }

        void ProtoObjMove(NabelObjective o, Vector2 toWorld, float toZ, int curve, int lenMs)
        {
            o.Anchor = o.Position;
            o.Destination = toWorld;
            o.Hp = o.StartHeight;
            o.MaxHp = toZ;
            o.Progress = TickIndex;
            o.Variant = lenMs * 4 + curve;
        }

        void ProtoObjStep(NabelObjective o)
        {
            int len = o.Variant / 4 * 3, curve = o.Variant % 4, t = (TickIndex - o.Progress) * 50;

            if (len <= 0)
            {
                return;
            }

            double u = Math.Min(1.0, (double)t / len), c = ProtoSlashRules.Curve(curve, u);
            var a = EldirPx(o.Anchor);
            var b = EldirPx(o.Destination);
            float x = a.x + (float)Math.Truncate((b.x - a.x) * c), y = a.y + (float)Math.Truncate((b.y - a.y) * c);

            if (t >= len)
            {
                x = b.x;
                y = b.y;
            }

            if (EldirSprayRules.Movable(x, y))
            {
                o.Position = EldirMap(x, y); // an unmovable step: stays and retries (no STOP flag)
            }

            o.StartHeight = o.Hp + (float)((o.MaxHp - o.Hp) * c);
        }

        void UpdateProtoBullet(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            switch (o.State)
            {
                case 0:
                    ProtoObjStep(o);
                    if (a >= ProtoSlashRules.BulletStartMs * 3)
                    {
                        EldirState(o, 1);
                        a = 0;
                        goto case 1;
                    }
                    return;
                case 1:
                    if (a == 0)
                    {
                        var t = ProtoNsRandomPlayer();

                        if (t == null)
                        {
                            o.TrackingOffset = Vector2.zero;
                            o.ArcHeight = 0;
                            ProtoBulletBoom(o);
                            return;
                        }

                        o.OwnerId = t.Id;
                        ProtoBulletSetDrift(o);
                    } // [LIMIT] 1: SAVE TARGET OBJECT 0 + SET SPEED
                    else
                    {
                        ProtoBulletDrift(o);
                    }

                    if (a > o.Required * 3)
                    { // [CHECK TIME] Loop_Time: Dest by the saved target, warning CIRCLE 300
                        var t = ProtoNsPlayerById(o.OwnerId);
                        var q = t != null ? EldirPx(t.Position) : EldirPx(o.Position);
                        o.Destination = EldirMap(q.x + ProtoNsRr(-250, 250), q.y + ProtoNsRr(-100, 100));
                        EldirState(o, 2);
                        Emit("ProtoBulletWarn", o.Destination, o.Id, -1);
                        return;
                    }
                    if (ProtoCheckTime(a, 300) && !ProtoNsAnyPlayer())
                    {
                        ProtoBulletBoom(o);
                    }

                    return;
                case 2:
                    ProtoBulletDrift(o); // still the Loop action (T2 / T3 on)
                    if (a > ProtoSlashRules.BulletWarnMs * 3)
                    {
                        EldirState(o, 3);
                        ProtoObjMove(o, o.Destination, 30, 3, ProtoSlashRules.BulletChaseMs);
                        return;
                    } // Chase: [TIME] 500 REVERSE ACCEL, Dest z 30
                    if (ProtoCheckTime(a, 300) && !ProtoNsAnyPlayer())
                    {
                        ProtoBulletBoom(o);
                    }

                    return;
                case 3:
                    ProtoObjStep(o);
                    if (a > ProtoSlashRules.BulletChaseMs * 3)
                    {
                        ProtoBulletBoom(o);
                    }

                    return;
                case 4:
                    if (a < ProtoSlashRules.BulletBoomJudgeMs * 3)
                    {
                        ProtoObjShape(o, ProtoSlashRules.BulletBoom, ProtoSlashRules.BulletBonus, ProtoNsBulletHit);
                    }

                    if (a >= ProtoSlashRules.BulletBoomEndMs * 3)
                    {
                        o.Active = false;
                    }

                    return;
                case 5:
                    if (a >= ProtoSlashRules.ChangeMs * 3)
                    {
                        EldirState(o, 6);
                        ProtoObjMove(o, o.Destination, 30, 0, ProtoSlashRules.ArrowMs);
                    } // Arrow_Chase_0: [TIME] 400 UNIFORM
                    return;
                case 6:
                    ProtoObjStep(o);
                    if (a > ProtoSlashRules.ArrowMs * 3)
                    {
                        EldirState(o, 7);
                        o.Counter = 0;
                        a = 0;
                        goto case 7;
                    }
                    return;
                case 7:
                    if (a < ProtoSlashRules.ArrowJudgeMs * 3)
                    {
                        ProtoObjShape(o, ProtoSlashRules.ArrowEnd, ProtoSlashRules.BulletBonus, ProtoNsBulletHit);
                    }

                    if (a >= ProtoSlashRules.ArrowEndMs * 3)
                    {
                        o.Active = false;
                    }

                    return;
            }
        }

        // v197 Loop T0 B0 `[SET SPEED] [X AXIS] o:FirstSpeed_X * 0.1 [Y AXIS] o:FirstSpeed_Y * 0.1 [Z AXIS] o:FirstSpeed_Z * 0.1` (ME, no flags) --
        //  own direction = its target's = the creator's facing, ENGINE-Q-PASSIVE-TARGET 4), vy / vz map axes (y down, z up), px / s, recorded
        //  once. Integrated every later tick with the tick's real whole ms (16 / 17), the step clamped to +-2000 px, float position.
        //  Not engine-confirmed, kept as before: whether a passive's move-component velocity survives its SET CUSTOM ACTION -- the drift is
        //  modelled only while the bullet stays in Loop (states 1 / 2); Chase / Changing / Boom / Arrow do not drift.
        void ProtoBulletSetDrift(NabelObjective o)
        {
            int vx = (int)(o.TrackingOffset.x * 0.1), vy = (int)(o.TrackingOffset.y * 0.1), vz = (int)(o.ArcHeight * 0.1);
            o.TrackingOffset = new Vector2(o.Direction > 0 ? vx : -vx, vy);
            o.ArcHeight = vz;
        }

        void ProtoBulletDrift(NabelObjective o)
        {
            int dt = SpTickMs(TickIndex);

            if (o.TrackingOffset.x == 0 && o.TrackingOffset.y == 0 && o.ArcHeight == 0)
            {
                return;
            }

            var p = EldirPx(o.Position);
            float x = p.x + ProtoVelStep(o.TrackingOffset.x, dt), y = p.y + ProtoVelStep(o.TrackingOffset.y, dt);

            if (EldirSprayRules.Movable(x, y))
            {
                o.Position = EldirMap(x, y); // an unmovable step is not taken (reading, as the other object moves)
            }

            o.StartHeight += ProtoVelStep(o.ArcHeight, dt);
        }

        static float ProtoVelStep(float v, int dtMs)
        {
            float d = v * dtMs / 1000f;
            return d > 2000f ? 2000f : d < -2000f ? -2000f : d;
        }

        void ProtoBulletBoom(NabelObjective o)
        {
            EldirState(o, 4);
            o.Counter = 0;

            if (o.StartHeight <= 50)
            {
                o.StartHeight = 0;
            }

            Emit("ProtoBulletBoom", o.Position, o.Id, -1);
            ProtoObjShape(o, ProtoSlashRules.BulletBoom, ProtoSlashRules.BulletBonus, ProtoNsBulletHit);
        } // z <= 50: TELEPORT to the floor; frame 0 judges at once
        bool ProtoNsAnyPlayer()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (ProtoNsAlive(Players[i]))
                {
                    return true;
                }
            }

            return false;
        }

        PlayerState ProtoNsPlayerById(int id)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    return Players[i];
                }
            }

            return null;
        }

        static bool ProtoCheckTime(int a, int stepU) => a > 0
            && (a - 1) / stepU > (a - 51) / stepU; // [CHECK TIME] N from the state's start: the first frame past each N
        void ProtoObjShape(NabelObjective o, float[] s, float bonus, string tag)
        {
            var c = EldirPx(o.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0) || (o.Counter & (1 << p.Id)) != 0)
                {
                    continue;
                }

                if (!ProtoNsTouch(p, 1, s, c.x, c.y, o.StartHeight, o.Direction))
                {
                    continue;
                }

                o.Counter |= 1 << p.Id;
                ProtoNsHit(p, bonus, tag, 0);
            }
        }

        // the converter turns a Loop bullet into Changing: Dest by a random player, then the arrow
        void ProtoBulletChange(NabelObjective o)
        {
            EldirState(o, 5);
            o.Counter = 0;
            var t = ProtoNsRandomPlayer();
            var q = t != null ? EldirPx(t.Position) : EldirPx(o.Position);
            o.Destination = EldirMap(q.x + ProtoNsRr(-150, 150), q.y + ProtoNsRr(-80, 80));
            Emit("ProtoBulletChange", o.Destination, o.Id, -1);
        }

        // pulse_bullet_converter (Kind ProtoBulletConverter): follows the boss; State 0 Pulse_Bullet_Casting (1100 ms), 1 Pulse_Bullet_Converter
        // v195: Required = Casting_Time, Variant = Convert_Num, Progress = Time_Interval (ms); Normal_Slash_0_2's ARG 100 1 1100 by default
        void ProtoConverter(
            int intervalMs = ProtoSlashRules.ConverterEveryMs,
            int convertNum = 1,
            int castMs = ProtoSlashRules.ConverterCastMs)
        {
            var o = ProtoNsSpawn(NabelObjectiveKind.ProtoBulletConverter, 0, 0, 0);
            o.Required = castMs;
            o.Variant = convertNum;
            o.Progress = intervalMs;
            Emit("ProtoBulletConverter", o.Position, o.Id, -1);
        }

        void UpdateProtoConverter(NabelObjective o)
        {
            o.Position = Boss.Position;
            o.StartHeight = ProtoNsZ; // FOLLOWING TARGET 1 1 1
            int a = ProtoObjAge(o);
            int cast = o.Required > 0 ? o.Required : ProtoSlashRules.ConverterCastMs,
                every = o.Progress > 0
                ? o.Progress
                : ProtoSlashRules.ConverterEveryMs,
                num = o.Variant > 0 ? o.Variant : 1;

            if (o.State == 0)
            {
                if (a > cast * 3)
                {
                    EldirState(o, 1);
                }

                return;
            }

            if (!ProtoCheckTime(a, every * 3))
            {
                return;
            }

            // v205: [WHICH PASSIVE] = this room's bullets (the tower rooms' bullets of Tower_Calling are elsewhere; every earlier bullet is in the boss room)
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var b = EldirObjects[i];

                if (b.Active && b.Kind == NabelObjectiveKind.ProtoPulseBullet && b.RoomId == o.RoomId && (b.State == 1 || b.State == 2))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                o.Active = false;
                return;
            } // none left: DESTROY
            for (int pick = 0; pick < num && n > 0; pick++, n--)
            {
                int k = (int)(NextRandom() % (uint)n);

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var b = EldirObjects[i];

                    if (b.Active
                        && b.Kind == NabelObjectiveKind.ProtoPulseBullet
                        && b.RoomId == o.RoomId
                        && (b.State == 1 || b.State == 2)
                        && k-- == 0)
                    {
                        ProtoBulletChange(b);
                        break;
                    }
                }
            }
        }

        // target_warning (Kind ProtoTargetWarning): OwnerId = the player; Variant = Warning_ID; Progress = Parrying_Object (1 violet); Required =
        //  Warning_Time; Hp = Follow_Time; MaxHp = Warning_Distance; State 0 following, 1 stopped (REMOVE MOVE PARENT)
        void ProtoWarning(PlayerState t, int id, int warnMs, int followMs, int size)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoTargetWarning, t.Position, t.Id);
            o.Variant = id;
            o.Progress = ProtoParrying;
            o.Required = warnMs;
            o.Hp = followMs;
            o.MaxHp = size;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoTargetWarning", o.Position, id, t.Id);
        }

        void UpdateProtoWarning(NabelObjective o)
        {
            int life = (TickIndex - o.SpawnTick) * 50;

            if (o.State == 0)
            {
                var p = ProtoNsPlayerById(o.OwnerId);

                if (p != null)
                {
                    o.Position = p.Position; // FOLLOWING TARGET 1 1 0
                }

                if (life > (int)o.Hp * 3)
                {
                    EldirState(o, 1);
                }
            }

            if (life > (o.Required + 200) * 3)
            {
                o.Active = false;
            }
        }

        // normal_slash_target (Kind ProtoSlashTarget): Variant = Target_Num; Progress = Wait_Time; State 0 waiting, 1 ScanField (warning)
        void ProtoSlashTargets()
        {
            // Dash_Init: Dash_Point_0 = rs(0,1,2), _1 = randomSelectExcept(the other two), _2 = the last one
            int d0 = (int)(NextRandom() % 3u), r1 = (int)(NextRandom() % 2u);
            int d1 = r1 == 0 ? (d0 == 0 ? 1 : 0) : (d0 == 2 ? 1 : 2), d2 = 3 - d0 - d1;

            for (int k = 0; k < 3; k++)
            {
                int point = k == 0 ? d0 : k == 1 ? d1 : d2;
                float x = ProtoNsRr(NsTargetLo[k], NsTargetHi[k]), y = ProtoNsRr(250, 400);
                var o = EldirSpawn(NabelObjectiveKind.ProtoSlashTarget, EldirMap(x, y), -1);
                o.Variant = point;
                o.Progress = point * 500;
                o.State = 0;
                o.Direction = ProtoNsFacing;
                // [LIMIT] 1: a player at [DISTANCE] <= 150 -> TELEPORT to the closest one
                PlayerState best = null;
                int bd = 151;
                var c = EldirPx(o.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!ProtoNsAlive(p))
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
                    o.Position = best.Position;
                }

                Emit("ProtoSlashTarget", o.Position, point, -1);
            }
        }

        void UpdateProtoSlashTarget(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a > Math.Max(1, o.Progress) * 3)
                {
                    EldirState(o, 1);
                }

                return;
            } // [CHECK TIME] Wait_Time -> warning, ScanField
            if (a > (2000 + o.Variant * 1000 + 1000) * 3)
            {
                o.Active = false; // [CHECK TIME] Warning_Time + 1000 -> ScanField_End, DESTROY
            }
        }

        // scrren_slash_thin (Kind ProtoScreenSlash): Variant = Rotate (deg); Required = Loop_Time; Direction; State 0 Start, 1 End (judges on entry)
        void ProtoScreenSlash(float x, float y, bool fixRight, int rotate, int loopMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlash, EldirMap(x, y), -1);
            o.Variant = rotate;
            o.Required = loopMs;
            o.Direction = fixRight ? 1 : ProtoNsFacing;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoScreenSlash", o.Position, rotate, -1);
        }

        void UpdateProtoScreenSlash(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a > o.Required * 3)
                {
                    EldirState(o, 1);
                    ProtoScreenJudge(o);
                }

                return;
            }

            if (a >= ProtoSlashRules.ScreenEndMs * 3)
            {
                o.Active = false;
            }
        }

        void ProtoScreenJudge(NabelObjective o)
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
                        o.Variant,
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

        // slash_line (Kind ProtoSlashLine): Variant = Angle; Required = Warning_Time (ms); Hp = Follow_Time (ms); MaxHp = Auto_Time (ms); Progress =
        //  Num_ID; OwnerId = the player it follows in y (FOLLOWING TARGET 0 1 0; -1 none / released); NextActionTick = Slash_Change_Violet's
        //  [CHECK TIME EX] 100 base (1/3 ms in the state); State 0 Slash_Warning, 1 Slash_Shot (makes 2 discs + 1 bottom), 2 Slash_Change_Violet
        //  (v195 Dash_Attack_3: violet warning, no shot trigger -- only the boss's SET CUSTOM ACTION 0 fires it). Normal_Slash_2_2: ARG 1860 600 A 0
        //  1200, FIX DIRECTION RIGHT, no follow.
        void ProtoSlashLine(float y, int angle)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoSlashLine, EldirMap(ProtoSlashRules.CentreX, y), -1);
            o.Variant = angle;
            o.Direction = 1;
            o.State = 0;
            o.StartHeight = 0;
            o.Required = ProtoSlashRules.LineWarnMs;
            o.Hp = 600;
            o.MaxHp = ProtoSlashRules.BottomAutoMs;
            o.Progress = 0;
            Emit("ProtoSlashLine", o.Position, angle, -1);
        }

        void UpdateProtoSlashLine(NabelObjective o)
        {
            int a = ProtoObjAge(o), life = (TickIndex - o.SpawnTick) * 50;

            if (o.State == 0 || o.State == 2)
            {
                if (o.OwnerId >= 0)
                {
                    var p = ProtoNsPlayerById(o.OwnerId);

                    if (p != null)
                    {
                        var q = EldirPx(o.Position);
                        o.Position = EldirMap(q.x, EldirPx(p.Position).y);
                    }
                } // y only
                  // Slash_Warning T2 [CHECK TIME] 100 / Slash_Change_Violet T1 [CHECK TIME EX] 100 [IMMEDIATE]: Follow_Time_End reached -> REMOVE MOVE PARENT
                bool check = o.State == 0 ? ProtoCheckTime(a, 300) : a - o.NextActionTick >= 300;

                if (o.State == 2 && check)
                {
                    o.NextActionTick += 300;
                }

                if (check && o.OwnerId >= 0 && life >= (int)o.Hp * 3)
                {
                    o.OwnerId = -1;
                    Emit("ProtoSlashLineStop", o.Position, o.Id, -1);
                }

                if (o.State == 0 && a > (o.Required > 0 ? o.Required : ProtoSlashRules.LineWarnMs) * 3)
                {
                    ProtoSlashLineShot(o); // [CHECK TIME] Warning_Time
                }

                return;
            }

            if (a >= ProtoSlashRules.LineShotEndMs * 3)
            {
                o.Active = false;
            }
        }

        // Slash_Shot f0: at the boss (109017236) two discs (USE MY DIRECTION / USE MY REVERSE DIRECTION = the line's), and a bottom where the line is
        void ProtoSlashLineShot(NabelObjective o)
        {
            EldirState(o, 1);
            o.OwnerId = -1;
            int auto = o.MaxHp > 0 ? (int)o.MaxHp : ProtoSlashRules.BottomAutoMs;
            var b = EldirPx(Boss.Position);
            ProtoDisc(b, ProtoNsZ, o.Variant, o.Direction, auto);
            ProtoDisc(b, ProtoNsZ, -o.Variant, -o.Direction, auto);
            ProtoBottom(EldirPx(o.Position), auto);
            Emit("ProtoSlashShot", Boss.Position, o.Id, -1);
        }

        // slash_line_disc (Kind ProtoSlashDisc): Variant = Move_Angle; Direction; TrackingOffset = speed (px / tick); NextActionTick = the bottom
        //  [CHECK TIME EX] 50 base (1/3 ms); Counter = players hit
        //  v195: Required = Auto_Time (ms) handed to its bottoms
        //  v205: Progress = Move_Time ms from the ARG (ProtoDiscMove: Tower_Calling 800 / 1000; 0 = DiscMoveMs 700 as before -- ProtoDisc keeps 0)
        void ProtoDiscMove(Vector2 atPx, float z, int angle, int dir, int autoMs, int moveMs)
        {
            ProtoDisc(atPx, z, angle, dir, autoMs);
            EldirObjects[EldirObjects.Count - 1].Progress = moveMs;
        }

        void ProtoDisc(Vector2 atPx, float z, int angle, int dir, int autoMs = ProtoSlashRules.BottomAutoMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoSlashDisc, EldirMap(atPx.x, atPx.y), -1);
            o.Variant = angle;
            o.Direction = dir;
            o.StartHeight = z;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = 0;
            o.Required = autoMs;
            // v197 T0 Init_Speed + B3 SET SPEED (ENGINE-Q2-MOVE-GEOM 1, engine-confirmed): Move_Speed_X = 1800 cos A, _Y = -1800 sin A are truncated
            //  to int by SET SPEED, px / s on the map axes; x is flipped when the disc itself faces left (USE MY DIRECTION / USE MY REVERSE DIRECTION
            //  = the line's / its reverse, ENGINE-Q-PASSIVE-TARGET 4). Hp / MaxHp = (vx, vy) px / s; TrackingOffset keeps the px-per-tick value
            //  the client draws the afterimages with (and the [IS END MAP RANGE] side test reads its signs).
            int vx = (int)(ProtoSlashRules.DiscSpeed * EldirMissileRules.Cos(angle)),
                vy = (int)(-ProtoSlashRules.DiscSpeed * EldirMissileRules.Sin(angle));

            if (dir <= 0)
            {
                vx = -vx;
            }

            o.Hp = vx;
            o.MaxHp = vy;
            o.TrackingOffset = new Vector2(vx * FixedStep, vy * FixedStep);
        }

        void UpdateProtoDisc(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (a > 0)
            {
                int dt = SpTickMs(TickIndex);
                var p = EldirPx(o.Position);
                o.Position = EldirMap(p.x + ProtoVelStep(o.Hp, dt), p.y + ProtoVelStep(o.MaxHp, dt));
            } // real elapsed ms (16 / 17), no movable check (as before)
            ProtoObjShape(
                o,
                ProtoSlashRules.Disc,
                ProtoSlashRules.DiscBonus,
                ProtoNsDiscHit); // DiscDummy [ATTACK CIRCLE] on every frame, no RESET
            var c = EldirPx(o.Position);

            if (ProtoCheckTime(a, ProtoSlashRules.DiscCheckMs * 3)
                && EldirMissileRules.AtEnd(c.x, c.y, o.TrackingOffset.x, o.TrackingOffset.y, 0, 0))
            {
                o.Active = false;
                return;
            } // [IS END MAP RANGE] 0 0
            if (a - o.NextActionTick >= ProtoSlashRules.DiscBottomMs * 3)
            {
                o.NextActionTick += ProtoSlashRules.DiscBottomMs * 3;

                if (EldirSprayRules.Movable(c.x, c.y))
                {
                    ProtoBottom(c, o.Required > 0 ? o.Required : ProtoSlashRules.BottomAutoMs);
                }
            } // [MOVABLE POS ONLY]
            if (a > (o.Progress > 0 ? o.Progress : ProtoSlashRules.DiscMoveMs) * 3)
            {
                o.Active = false; // [CHECK TIME] Move_Time (v205: the ARG's when given)
            }
        }

        // slash_line_bottom (Kind ProtoSlashBottom): Required = Auto_BoomTime (ms; v195); State 0 Bottom_Start (780 ms), 1 Bottom_Loop ([CHECK TIME]
        //  Auto_BoomTime), 2 Bottom_End (judges 0-360), 3 Bottom_End_Destroy (v195, Dash_Attack_Parry: no attack info, DESTROY at 720)
        void ProtoBottom(Vector2 atPx, int autoMs = ProtoSlashRules.BottomAutoMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoSlashBottom, EldirMap(atPx.x, atPx.y), -1);
            o.State = 0;
            o.Counter = 0;
            o.Direction = 1;
            o.StartHeight = 0;
            o.Required = autoMs;
        }

        void UpdateProtoBottom(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 3)
            {
                if (a >= ProtoSlashRules.BottomEndMs * 3)
                {
                    o.Active = false;
                }

                return;
            }

            if (o.State == 0)
            {
                if (a >= ProtoSlashRules.BottomStartMs * 3)
                {
                    EldirState(o, 1);
                }

                return;
            }

            if (o.State == 1)
            {
                if (a > (o.Required > 0 ? o.Required : ProtoSlashRules.BottomAutoMs) * 3)
                {
                    EldirState(o, 2);
                    a = 0;
                }
                else
                {
                    return;
                }
            }

            if (a < ProtoSlashRules.BottomJudgeMs * 3)
            {
                ProtoObjShape(o, ProtoSlashRules.Bottom, ProtoSlashRules.BottomBonus, ProtoNsBottomHit);
            }

            if (a >= ProtoSlashRules.BottomEndMs * 3)
            {
                o.Active = false;
            }
        }

        void UpdateProtoNsObjects()
        {
            bool dead = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                protoNsRoom = o.RoomId >= 0 && o.RoomId < RoomCount
                    ? o.RoomId
                    : BossRoom; // v205: the object's room for its player picks / hits (BossRoom for every boss-made one)
                switch (o.Kind)
                {
                    case NabelObjectiveKind.ProtoRingSlash:
                        UpdateProtoRing(o);
                        break;
                    case NabelObjectiveKind.ProtoPulseBullet:
                        UpdateProtoBullet(o);
                        break;
                    case NabelObjectiveKind.ProtoBulletConverter:
                        UpdateProtoConverter(o);
                        break;
                    case NabelObjectiveKind.ProtoTargetWarning:
                        UpdateProtoWarning(o);
                        break;
                    case NabelObjectiveKind.ProtoSlashTarget:
                        UpdateProtoSlashTarget(o);
                        break;
                    case NabelObjectiveKind.ProtoScreenSlash:
                        if (o.Progress == 1)
                        {
                            UpdateProtoIsScreenSlash(o);
                        }
                        else
                        {
                            UpdateProtoScreenSlash(o);
                        }

                        break; // v201 Progress 1: Infinity_Slash_1's Target_ID mode
                    case NabelObjectiveKind.ProtoSlashLine:
                        UpdateProtoSlashLine(o);
                        break;
                    case NabelObjectiveKind.ProtoSlashDisc:
                        UpdateProtoDisc(o);
                        break;
                    case NabelObjectiveKind.ProtoSlashBottom:
                        UpdateProtoBottom(o);
                        break;
                    case NabelObjectiveKind.ProtoTargetObject:
                        UpdateProtoTargetObject(o);
                        break; // v195 Dash_Attack
                    case NabelObjectiveKind.ProtoDashWarning:
                        UpdateProtoDashWarning(o);
                        break;
                    case NabelObjectiveKind.ProtoDroneManager:
                        UpdateProtoDroneManager(o);
                        break;
                    case NabelObjectiveKind.ProtoPulseDrone:
                        UpdateProtoPulseDrone(o);
                        break;
                    case NabelObjectiveKind.ProtoScreenSlashExManager:
                        UpdateProtoSlashExManager(o);
                        break; // v196 Spinning
                    case NabelObjectiveKind.ProtoScreenSlashEx:
                        if (o.Progress > 0 || o.Variant != 90)
                        {
                            UpdateProtoIsSlashEx(o); /* v202: Overload_2_3's rotated laser (Follow_Time 0) uses the general rotated judge */
                        }
                        else
                        {
                            UpdateProtoScreenSlashEx(o);
                        }

                        break; // v201 Progress = Follow_Time > 0: Infinity_Slash_2's lasers
                    case NabelObjectiveKind.ProtoRingEffecter:
                        UpdateProtoRingEffecter(o);
                        break;
                    case NabelObjectiveKind.ProtoSpinningHit:
                        UpdateProtoSpinningHit(o);
                        break;
                    case NabelObjectiveKind.ProtoCrackWarning:
                        UpdateProtoCrackWarning(o);
                        break; // v198 Crack_Field
                    case NabelObjectiveKind.ProtoScreenSlashArea:
                        UpdateProtoScreenSlashArea(o);
                        break;
                    case NabelObjectiveKind.ProtoDrillLine:
                        UpdateProtoDrillLine(o);
                        break; // v199 Dril_Drop
                    case NabelObjectiveKind.ProtoDrillCircle:
                        UpdateProtoDrillCircle(o);
                        break;
                    case NabelObjectiveKind.ProtoDrillCrack:
                        UpdateProtoDrillCrack(o);
                        break;
                    case NabelObjectiveKind.ProtoLaserCircle:
                        UpdateProtoLaserCircle(o);
                        break; // v200 Laser_Surge
                    case NabelObjectiveKind.ProtoLaserNormal:
                        UpdateProtoLaserNormal(o);
                        break;
                    case NabelObjectiveKind.ProtoLaserBottom:
                        UpdateProtoLaserBottom(o);
                        break;
                    case NabelObjectiveKind.ProtoSwordDanceManager:
                        UpdateProtoSdManager(o);
                        break;
                    case NabelObjectiveKind.ProtoLastAttackWarning:
                        UpdateProtoLastWarning(o);
                        break; // v201 Infinity_Slash
                    case NabelObjectiveKind.ProtoOlManager:
                        UpdateProtoOlManager(o);
                        break; // v202 Overload
                    case NabelObjectiveKind.ProtoOlAttack:
                        UpdateProtoOlAttack(o);
                        break;
                    case NabelObjectiveKind.ProtoOlShock:
                        UpdateProtoOlShock(o);
                        break;
                    case NabelObjectiveKind.ProtoOlSphere:
                        UpdateProtoOlSphere(o);
                        break;
                    case NabelObjectiveKind.ProtoOlField:
                        UpdateProtoOlField(o);
                        break;
                    case NabelObjectiveKind.ProtoOlWave:
                        UpdateProtoOlWave(o);
                        break;
                    case NabelObjectiveKind.ProtoSdTarget:
                        UpdateProtoSdTarget(o);
                        break; // v203 Sword_Dance
                    case NabelObjectiveKind.ProtoSdLaserTarget:
                        UpdateProtoSdLaserTarget(o);
                        break;
                    case NabelObjectiveKind.ProtoSdDrone:
                        UpdateProtoSdDrone(o);
                        break;
                    case NabelObjectiveKind.ProtoSdWarnCircle:
                        UpdateProtoSdWarnCircle(o);
                        break;
                    case NabelObjectiveKind.ProtoSdWarnLine:
                        UpdateProtoSdWarnLine(o);
                        break;
                    case NabelObjectiveKind.ProtoSdPull:
                        UpdateProtoSdPull(o);
                        break;
                    default:
                        continue;
                }

                if (!o.Active)
                {
                    dead = true;
                }
            }

            protoNsRoom = BossRoom;
            bool ended = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (!EldirObjects[i].Active && ProtoNsKind(EldirObjects[i].Kind))
                {
                    ended = true;
                    break;
                }
            }

            if (dead || ended)
            {
                EldirObjects.RemoveAll(o => !o.Active && ProtoNsKind(o.Kind));
            }
        }

        void ProtoNsRemoveObjects()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (ProtoNsKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => ProtoNsKind(o.Kind));
            }
        }

        // v200 neutralize.act frame 0 ([WHICH PASSIVE] IS INDEX list -> DESTROY): every ProtoNs kind is on the list except sworddance_manager
        //  (109131040), which stays (it destroys itself on its own 100 ms check)
        void ProtoNsNeutralizeObjects()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var k = EldirObjects[i].Kind;

                if (ProtoNsKind(k) && k != NabelObjectiveKind.ProtoSwordDanceManager && k != NabelObjectiveKind.ProtoSdPull)
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => ProtoNsKind(o.Kind)
                    && o.Kind != NabelObjectiveKind.ProtoSwordDanceManager
                    && o.Kind != NabelObjectiveKind.ProtoSdPull); // v203: the pull is a character appendage, not a passive
            }
        }
    }
}
