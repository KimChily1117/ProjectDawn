#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v200 (2026-11-15): the prototype's (선각자 엘디르, Eldir phase 2) Laser_Surge group -- attack 13 (Laser_Surge_Pre) -> 14 (Laser_Surge_0)
    // -> 15 (Laser_Surge_1) -> 17 (Laser_Surge_3, normal difficulty: group 4) -> Attack_Off. Server simulation only. Source:
    // Research/prototype-ai-20261115/LASER-SURGE-SPEC.md (all numbers below are its tables; act dumps action/464622, 464623, 464626, 464658,
    // pobj/586322-586331, 586333, 595260, objects/5282196, 5282199, 5282204, 5282541, 4925872, 4925873), NORMAL-SLASH-SPEC.md ("NS") for the
    // NOT built (spec 6 / 7): Laser_Surge_2 (16, only on [CHECK RAID SYMBOL] 205 == 1), Bolt_Surge_0..4 (18-22) and Laser_Surge_1_0 (no path
    // reaches them), laser_circle's ScreenLaser_Ready / _Loop and laser_screen (205 == 1 only).
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 7 (ProtoLsGroup): shared Attack_On / Attack_Off,
    // clock zone, boss facing / z, INTERPOLATION MOVE record, neutralize / main cut, request-at-end-of-pass action changes (v197).
    // Actions (ProtoNsAction; clock SourceAction = 70 + action): 0 Attack_On (440), 1 Laser_Surge_0 (f13 2960 -> _1), 2 Laser_Surge_1
    //   ([CHECK TIME] 15000 passed -> _3: the first tick past 15000 ms = 15016.7), 3 Laser_Surge_3 (f11 2320 -> Attack_Off), 5 Attack_Off (980).
    //   (4 is not used: this group has no parry action.) Pre (13): Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 14, f5 SET ATTACK ACTION),
    //   else Laser_Surge 1 = _0 at once. No background_object / voice in the Pre. Without a cut: 440 + 2960 + 15016.7 + 2320 + 980 = 21716.7 ms.
    // _0 (spec 2): f0 boss x < 785 -> SET DIRECTION RIGHT, else LEFT; both branches run Update_Angle_Right: o:Dash_Angle = getAngle(x, y, 785, 220, 1)
    //   (display: Boost_00's ROTATE BY DEGREE); dash INTERPOLATION [FRAME] 0 3 [DEST POS] 785 220 0 ACCEL USE MY DIRECTION BASE USE ZPOS ZERO (map
    //   point (785, 220), z 0, 0 -> 540). f6 (1640): CHANGE FLOATING HEIGHT 1 + [FRAME] 6 9 OFFSET 0 0 15 UNIFORM (ME: own z + 15, 1640 -> 2720);
    //   background CK B8 (an empty behaviour); sworddance_manager (109131040) at the boss (POS 0 0 0, USE OBJECT ZPOS). f10 (2720): 4 laser_circles
    //   (109130051) at the map points (685, -70) (885, -70) (565, -20) (1005, -20), FIX DIRECTION RIGHT; background Attack_Loop. f13 (2960) -> _1.
    // _1 (spec 3): T0 [CHECK TIME EX] 1500 [IMMEDIATE] (unlimited): a random laser_circle in etc action 0 (LaserCircle_Loop) -> SET CUSTOM ACTION 1
    //   (NormalLaser_Ready); none -> GET TARGET RANDOM false, the trigger stops (EQ-P 2) -- at 0 ms every circle is still in Start. T3 [CHECK TIME
    //   EX] 2500 (no IMMEDIATE): 3 pulse_bullets (spec 3-3). T2 [CHECK TIME] 15000 (205 != 1) -> T2 / T3 off, SET GROUP ACTION Laser_Surge 4 = _3.
    //   On the 60 Hz grid 15000 ms is tick 900 exactly: T0 (>=) picks a 10th circle and T3 (>=) fires a 6th volley on it; T2 (>) on tick 901
    //   (spec [미확인 10] -- the tick boundary -- is decided by the grid, the comparison operators are the data's). The 10th pick never fires: _3 f10
    //   ends the circle 1320 ms later, before its 1500 ms Ready is over. So 9 lasers and 18 pulse_bullets per group.
    // _3 (spec 4): f10 (1320): background Attack_End; every laser_circle (any state) -> SET CUSTOM ACTION 5 (ScreenLaser_End -> DESTROY past 720).
    //   f11 (2320) -> Attack_Off. Lasers / cracks / bullets already made stay and end by their own lifetimes (their top parent is the boss).
    // Engine-confirmed and used here (the readings the spec asked for):
    //   L1 `t:` after [WHICH PLAYER] = the FIRST element = the lowest party slot alive and in the circle's room (ENGINE-Q2-TARGET-SCRIPT 1) ->
    //      NormalLaser_Ready aims at the lowest-id living player in the boss room (ProtoLsFirstPlayer); no player -> Init_Normal_Random.
    //   L2 CHECKUP OBJECT -> SET TRIGGER ENABLE switches the EXECUTOR's own triggers (same doc 3): NormalLaser_Loop's B1 turns the circle's T1 off
    //      (its 100 ms search stops after the chain is made); B5 turns the circle's T4 off (no other effect).
    //   L3 ADD CHAIN LINE ANI [TIME] 3000 2700: first = lifetime, second = end-point tracking time (then the shape is frozen); the chain vanishes
    //      the tick either end object (the circle / the laser_normal) is gone; an owner's action change alone does not cut it
    //      (ENGINE-Q2-MOVE-GEOM 10). Display only: the server records the chain's creation tick on the laser_normal (NextActionTick).
    //   L4 SET SPEED = px / s on the map axes, values truncated to int, x flipped when the moving object faces left unless NOT USE DIRECTION;
    //      real elapsed ms per tick, float position, step clamped to +-2000 px (ENGINE-Q2-MOVE-GEOM 1). The laser_normal faces its creator (the
    //      circle, FIX RIGHT) -> no flip (ENGINE-Q-PASSIVE-TARGET 4).
    //   L6 a passive's SET CUSTOM ACTION does not clear its hit record by itself (ENGINE-Q2-ACTION-HIT 6-2, partial: the clearing flags'
    //      tags are unread) -> laser_tracer_bottom keeps its record from Start into Loop: a target standing on one crack is hit 4 + 3 = 7 times.
    //   L7 CHANGE FLOATING HEIGHT v = target height px (1 = 1 px), then hovering with no gravity (ENGINE-Q2-MOVE-GEOM 2). The f6-f9 interpolation
    //      places z every tick (z 15 at 2720) and nothing in the normal flow sets z again, so the boss keeps z 15 through _1 / _3 / Attack_Off
    //      (pulse_bullets are created at boss z 15 + 100..180). Not modelled beyond that: the floating state itself. The group's end keeps the
    //      framework rule (ProtoNsEnd: z 0, the boss stands) -- whether a later action change restores the monster's gravity is UNCONFIRMED
    //      (same doc 2 / "남은 일" 5).
    //   Also: ON SET ACTION before the frame pass (NS[1]); [CHECK TIME] (> N, base = first evaluation), [CHECK TIME EX] (>= N, IMMEDIATE, no REPEAT =
    //   unlimited); [IS ETC ACTION] 0 = etc action 0 only (ENGINE-Q-TRIGGER 7); a trigger switched on by an earlier-numbered one is evaluated in the
    //   same pass; expressions are doubles (ENGINE-Q-TRIGGER 8); getAngle = atan2f x 57.2958f (ProtoDrilRules.GetAngle); [DISTANCE] metric
    //   trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) (height ignored); APPEND HIT skips the "already hit" record (EQ-M 2) -> the laser end point re-hits
    //   every 200 ms; [DO BEHAVIOR] ME INTERPOLATION target = the boss itself (EQ-T 6); CREATE PASSIVEOBJECT [POS] TARGET x mirrored by the created
    //   object's direction (= the creator's), TARGET z added (EQ-P 3); [IS ATTACK ACTION OR] n = the 0-based .mob attack index (Q2-TARGET-SCRIPT 6c).
    // UNCONFIRMED, chosen by nothing beyond the data (marked):
    //   L5 [create var] Loop_Time 2000 [arg] 0 while laser_normal passes no [ARG VAR]: the definition stores the default (ENGINE-Q2-TARGET-SCRIPT 4);
    //      the override path was not found -> the data's default 2000 is used (Required).
    //   L8 [CREATE SIMPLE WARNING] ... [DESTROY WHEN PARENT DIE]: the engine's handling is unread (ENGINE-Q2-TARGET-SCRIPT 5). The warning is display
    //      only (no judgement); its data sits on the circle that made it (fields below), so it is gone from the state when the circle is DESTROYed
    //      -- the tag's own wording; whether the engine really removes it (the 10th pick's warning, spec [미확인 11]) is not confirmed.
    //   rr with non-integer ends (Init_Normal_Random rr(A - 20, A + 20)): ENGINE-Q-TRIGGER 8's partly confirmed form lo + (rand mod trunc(max(hi - lo,
    //      1))) (upper end excluded); rr with integer ends keeps the framework's rule (ProtoNsRr, NS[미확인 18]) like every other group.
    //   [WHICH PASSIVE] 109130043 (background_object) at _0 f10 has no CHECKED NO: with no background the circles would not be made (EQ-P 7-7).
    //      background_object is not modelled (NS: a screen backdrop); phase 2 always has the one Incomming made (NS 5) -> the circles are made.
    //   laser_normal moves with no movable-position check ([pass all]; the slash_line_disc precedent) -- whether a passive's integer-step movable
    //      test (ENGINE-Q2-MOVE-GEOM 1-1) applies to it is unread. Consequence: every path (150-400 px/s for 3 s from y 200) leaves the
    //      1570 x 280 room before the laser's DESTROY (its last cracks / judgements fall outside the room); with such a check it would stop at the edge. GET TARGET RANDOM 1: one NextRandom() draw over the candidates in list order (the
    //      engine's shuffle is not read; as the converter). degreeToRadian / cos / sin / abs / clamp = Math.* (the script functions are not identified).
    //   sworddance_manager: v203 its [ON REBIRTH] (revived player -> laser_sworddance_target) is built (RaidSimulation.ProtoSwordDance.cs); its [CHECK TIME] 100
    //      check runs: the boss is never in attacks 89-102 during Laser_Surge -> DESTROY on the first tick past 100 ms. neutralize.act's
    //      list does not hold 109131040, so a neutralize leaves it (it destroys itself on that check); [parent dead] -> with the boss.
    //   [COUNTER DAMAGE] 1 / the missing DAMAGE TYPE of full_circuit_3 (EQ-M 7), bleeding / light / push / lift and the [none] reaction (the framework
    //      carries the damage bonus per hit tag), sounds, SHAKING, flashes, animation objects: not modelled.
    // Synced state for the client (zones + EldirObjects):
    //   * clock zone ProtoNsClock: SourceAction 70 + action, Facing, Offset = (boss z px, 0), TargetId -1, InnerRadius = o:Dash_Angle (deg) during
    //     _0 (from f0; 0 in the other actions). The background_object's display follows the clock: Attack_Loop from _0 age 2720, Attack_End from
    //     _3 age 1320 (stand again 700 ms later).
    //   * hit zones: ProtoLsLaserHit (Laser_Normal.atk 50), ProtoLsBottomHit (Laser_Bottom.atk 15), ProtoNsBulletHit (pulse_bullet 80). GuardCue 0
    //     (ordinary guardable attacks, no parry anywhere in the group). Zone SourceAction = 70 + action while the group runs.
    //   * events: ProtoLaserSurge (start, value 7), ProtoNsAction (70 + action), ProtoLaserDash (value Dash_Angle), ProtoSwordDanceManager (value
    //     the object id), ProtoLaserCircles (value 4), ProtoLaserBackground (value 1 Attack_Loop / 2 Attack_End), ProtoLaserPick (value the circle
    //     id; none in Loop -> not emitted), ProtoLaserWarn (at the start point, value Normal_Laser_Angle, target = the aimed player or -1),
    //     ProtoLaserShot (at the start point, value the angle, target -1), ProtoLaserChain (value the laser_normal id),
    //     ProtoLaserCircleEnd (value the circle id), ProtoNormalSlashEnd (value 7).
    //   * objects (fields at each spawn function): ProtoLaserCircle, ProtoLaserNormal, ProtoLaserBottom, ProtoSwordDanceManager; pulse_bullet =
    //     ProtoPulseBullet (NS).
    public static class ProtoLaserRules
    {
        public const int Step0Ms = 2960, Step1CheckMs = 15000, Step1Ms = 15017, Step3Ms = 2320; // Step1Ms: the [CHECK TIME] 15000 switch tick (15016.7 ms)
        public const float DashX = 785, DashY = 220; // [DEST POS] c:Map_Center_X, c:Map_Center_Y - 120
        public const int DashMs = 540, RiseAtMs = 1640, RiseMs = 1080, CirclesAtMs = 2720, EndAtMs = 1320;
        public const float RiseZ = 15;
        public static readonly float[] CircleX =
        {
            685,
            885,
            565,
            1005
        },
            CircleY = { -70, -70, -20, -20 }; // c:Map_Center_X -/+ 100 (y -70), -/+ 220 (y -20)
        public const int PickEveryMs = 1500, VolleyEveryMs = 2500, BulletLoopMs = 2000;
        // laser_circle: Start [CHECK TIME] 720, NormalLaser_Ready [CHECK TIME] 1500, NormalLaser_Loop [CHECK TIME] 100 (chain) / [CHECK TIME EX] 2600,
        //  ScreenLaser_End [CHECK TIME] 720 -> DESTROY
        public const int CircleStartMs = 720, ReadyMs = 1500, ChainCheckMs = 100, NormalLoopMs = 2600, CircleEndMs = 720;
        public const int MapL = 0, MapR = 1570, MapU = 200, CentreX = 785, CentreY = 340, AimSpread = 100, RandomSpread = 20;
        // the warning BOX (display): SIZE 2000 x 80, TIME 1500, POST 2000, BG ALPHA 20, GAUGE ALPHA 30, Clositer_Red, MAP EDGE CLIPPING Y 200
        public const int WarnLength = 2000, WarnWidth = 80, WarnMs = 1500, WarnPostMs = 2000;
        public const int ChainLifeMs = 3000, ChainTrackMs = 2700; // [ADD CHAIN LINE ANI] [TIME] 3000 2700 (display)
                                                                  // laser_normal: Speed_Base 450 -> clamp(450 |cos A|, 150, 400); life [CHECK TIME] 3000; cracks [CHECK TIME EX] 150; hits [CHECK TIME EX] 200
        public const double SpeedBase = 450, SpeedMin = 150, SpeedMax = 400;
        public const int LaserLifeMs = 3000, CrackEveryMs = 150, HitEveryMs = 200, HitDistance = 80;
        public const float LaserBonus = 50, BottomBonus = 15; // Laser_Normal.atk / Laser_Bottom.atk damage bonus new
                                                              // laser_tracer_bottom: Laser_Bottom.ani f1 420 (ATTACK CIRCLE -60 -20 0 120 40 12 in f1 / f2 and Laser_Bottom_Loop.ani), f2 1200 -> Loop;
                                                              //  Start RESET [CHECK TIME] 200 (from f1's first evaluation), Loop RESET [CHECK TIME] 500, Loop_Time 2000 (create var default, L5), End f2 720
        public static readonly float[] Bottom = { -60, -20, 0, 120, 40, 12 };
        public const int BottomF1Ms = 420,
            BottomLoopAtMs = 1200,
            BottomStartResetMs = 200,
            BottomLoopResetMs = 500,
            BottomLoopTimeMs = 2000,
            BottomEndMs = 720;
        public const int ManagerCheckMs = 100;

        // laser_normal Init_Const + SET SPEED: Speed_Base = clamp(450 |cos A|, 150, 400), Speed_X = Speed_Base cos A, Speed_Y = Speed_Base x -1 x sin A
        //  (doubles), then SET SPEED truncates each to int (vx flipped when the object faces left)
        public static void Speed(double angleDeg, int dir, out double speedBase, out int vx, out int vy)
        {
            double r = angleDeg * Math.PI / 180; // degreeToRadian (script function not identified)
            speedBase = ProtoDrilRules.Clamp(SpeedBase * Math.Abs(Math.Cos(r)), SpeedMin, SpeedMax);
            vx = ProtoDrilRules.Trunc(speedBase * Math.Cos(r));
            vy = ProtoDrilRules.Trunc(speedBase * -1 * Math.Sin(r));

            if (dir <= 0)
            {
                vx = -vx;
            }
        }
    }

    public partial class RaidSimulation
    {
        public const int ProtoLsGroup = 7, ProtoLs0 = 1, ProtoLs1 = 2, ProtoLs3 = 3;
        public const string ProtoLsLaserHit = "ProtoLsLaserHit", ProtoLsBottomHit = "ProtoLsBottomHit";

        // no RaidSimulation state of its own: the triggers of _1 fire on fixed multiples of the action's age (their bases are the action's start),
        //  Dash_Angle lives on the clock zone, everything else on the objects
        int ProtoLsLengthMs(int action) => action == ProtoLs0
            ? ProtoLaserRules.Step0Ms
            : action == ProtoLs1 ? ProtoLaserRules.Step1Ms : ProtoLaserRules.Step3Ms;

        void ProtoLsBegin()
        {
            ProtoNsGroup = ProtoLsGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 레이저 서지";
            Emit("ProtoLaserSurge", Boss.Position, ProtoLsGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoLs0); // Pre T0: Att_Mode_Enable 0 -> Attack_On (Att_SaveAction 14), else Laser_Surge 1 = _0
        }

        // how many multiples k x step (k >= 0 with IMMEDIATE, else k >= 1) lie in (from, now] (1/3 ms; from -1 = the action's first pass)
        static int ProtoLsMultiples(int from, int now, int stepMs, bool immediate)
        {
            int s = stepMs * 3;

            if (now < 0)
            {
                return 0;
            }

            if (from < 0)
            {
                return now / s + (immediate ? 1 : 0);
            }

            return now / s - from / s;
        }

        // the group's triggers between (from, now] (1/3 ms), in trigger order; action changes are requests applied after the pass (v197)
        bool ProtoLsEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now; // [FRAME] n: the first tick whose ANI time reaches the frame's start
            bool Past(int ms) => from <= ms * 3
                && ms * 3 < now; // [CHECK TIME] N with the base at the action's start: the first tick past N
            int a = ProtoNsAction;

            if (a == ProtoLs0)
            {
                if (F(0))
                { // T0 f0
                    var b = EldirPx(Boss.Position);
                    ProtoNsFacing = b.x < ProtoLaserRules.CentreX ? 1 : -1; // B0 SET DIRECTION RIGHT / B1 LEFT
                    float ang = (float)ProtoDrilRules.GetAngle(
                        (int)b.x,
                        (int)b.y,
                        (int)ProtoLaserRules.DashX,
                        (int)ProtoLaserRules.DashY,
                        1); // Update_Angle_Right (both branches)
                    for (int i = 0; i < Zones.Count; i++)
                    {
                        if (Zones[i].Tag == ProtoNsClock)
                        {
                            Zones[i].InnerRadius = ang;
                            break;
                        }
                    }

                    Emit("ProtoLaserDash", Boss.Position, ang, -1);
                    ProtoMoveTo(
                        new Vector2(ProtoLaserRules.DashX, ProtoLaserRules.DashY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50,
                        ProtoLaserRules.DashMs * 3,
                        -1); // B2 [FRAME] 0 3 DEST POS ACCEL ZPOS ZERO
                }

                if (F(ProtoLaserRules.RiseAtMs))
                {
                    ProtoMoveSelf(
                        0,
                        ProtoLaserRules.RiseZ,
                        0,
                        MvFrame,
                        false,
                        ProtoLaserRules.RiseAtMs,
                        ProtoLaserRules.RiseMs); // T2 B4 (+ CHANGE FLOATING HEIGHT 1, L7) [FRAME] 6 9 UNIFORM
                                                 // T5 -> background CK B8: an empty behaviour
                    ProtoLsManager(); // T7 -> B10 sworddance_manager
                }

                if (F(ProtoLaserRules.CirclesAtMs))
                {
                    ProtoLsCircles();
                    Emit("ProtoLaserBackground", Boss.Position, 1, -1);
                } // T3 -> ME B5 (4 laser_circles) + CK B6 Attack_Loop
                if (F(ProtoLaserRules.Step0Ms))
                {
                    ProtoNsRequest(ProtoLs1); // T4 f13 SET GROUP ACTION Laser_Surge 2
                }

                return false;
            }

            if (a == ProtoLs1)
            {
                for (int n = ProtoLsMultiples(from, now, ProtoLaserRules.PickEveryMs, true); n > 0; n--)
                {
                    ProtoLsPick(); // T0
                }

                // T1 ON SET ACTION: casting effects, T2 / T3 on (on from the action's start: their bases are its first pass)
                bool t2 = Past(ProtoLaserRules.Step1CheckMs);

                if (t2)
                {
                    ProtoNsRequest(ProtoLs3); // T2 [CHECK TIME] 15000, 205 != 1 -> B4: T2 / T3 off, SET GROUP ACTION Laser_Surge 4
                }
                else
                {
                    for (int n = ProtoLsMultiples(from, now, ProtoLaserRules.VolleyEveryMs, false); n > 0; n--)
                    {
                        ProtoLsVolley(); // T3 (off once T2 fired)
                    }
                }

                return false;
            }

            if (a == ProtoLs3)
            {
                if (F(ProtoLaserRules.Step3Ms))
                {
                    ProtoNsRequest(ProtoNsOff); // T0 f11 SET GROUP ACTION Attack_Mode_OnOff 1
                }

                if (F(ProtoLaserRules.EndAtMs))
                {
                    Emit("ProtoLaserBackground", Boss.Position, 2, -1); // T1 -> background CK B1 SET CUSTOM ACTION 2 (Attack_End)
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoLaserCircle)
                        {
                            ProtoLsCircleSet(o, 6);
                        }
                    } // T2 -> CK B2 SET CUSTOM ACTION 5
                }

                return false; // T3 f0: casting end effects
            }

            return false;
        }

        // _1 T0: [WHICH PASSIVE] IS INDEX 109130051 [IS ETC ACTION] 0 [GET TARGET RANDOM] 1 -> CK B0 SET CUSTOM ACTION 1
        void ProtoLsPick()
        {
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoLaserCircle && o.State == 1)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return; // GET TARGET RANDOM false: the trigger stops
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoLaserCircle && o.State == 1 && k-- == 0)
                {
                    Emit("ProtoLaserPick", o.Position, o.Id, -1);
                    ProtoLsCircleSet(o, 2);
                    return;
                }
            }
        }

        // _1 T3 B3: three pulse_bullets (POS TARGET x / y 0 / TARGET z, ARG FirstSpeed_X _Y _Z Loop_Time 2000; NS 4-2 behaviour)
        void ProtoLsVolley()
        {
            ProtoBullet(
                ProtoNsRr(50, 100),
                ProtoNsRr(100, 130),
                ProtoNsRr(150, 300),
                ProtoNsRr(0, 0),
                ProtoNsRr(120, 160),
                ProtoLaserRules.BulletLoopMs);
            ProtoBullet(
                ProtoNsRr(-100, -50),
                ProtoNsRr(100, 130),
                ProtoNsRr(-300, -150),
                ProtoNsRr(0, 0),
                ProtoNsRr(120, 160),
                ProtoLaserRules.BulletLoopMs);
            ProtoBullet(
                ProtoNsRr(-30, 30),
                ProtoNsRr(150, 180),
                ProtoNsRr(-60, 60),
                ProtoNsRr(0, 0),
                ProtoNsRr(120, 160),
                ProtoLaserRules.BulletLoopMs);
        }

        // rr with non-integer ends: lo + (rand mod trunc(max(hi - lo, 1))) (ENGINE-Q-TRIGGER 8, partly confirmed)
        double ProtoLsRrD(double a, double b)
        {
            double lo = Math.Min(a, b), hi = Math.Max(a, b);
            int m = ProtoDrilRules.Trunc(Math.Max(hi - lo, 1));

            if (m <= 0)
            {
                m = 1;
            }

            return lo + NextRandom() % (uint)m;
        }

        // [WHICH PLAYER] (no INCLUDE DEAD): alive, in the room, party-slot order -> t: = the first (L1)
        PlayerState ProtoLsFirstPlayer()
        {
            PlayerState best = null;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (ProtoNsAlive(p) && (best == null || p.Id < best.Id))
                {
                    best = p;
                }
            }

            return best;
        }

        // ---------------- sworddance_manager (Kind ProtoSwordDanceManager, 109131040) ----------------
        // State 0; at the boss (POS 0 0 0, USE OBJECT ZPOS: boss z); DESTROY on the first [CHECK TIME] 100 tick while the boss is in none of attacks
        //  89-102 (always, here)
        void ProtoLsManager()
        {
            var o = ProtoNsSpawn(NabelObjectiveKind.ProtoSwordDanceManager, 0, 0, 0);
            o.State = 0;
            Emit("ProtoSwordDanceManager", o.Position, o.Id, -1);
        }

        bool ProtoLsBossInSwordDance() => ProtoSdInAttackList; // [IS ATTACK ACTION OR] 89 90 91 92 93 95 .. 102 -- v203: the Sword_Dance group (RaidSimulation.ProtoSwordDance.cs)
                                                               // v203: T0 [ON REBIRTH] (ProtoSdManagerRebirth) before T1 [CHECK TIME] 100
        void UpdateProtoSdManager(NabelObjective o)
        {
            ProtoSdManagerRebirth(o);
            int a = ProtoObjAge(o);

            if (ProtoCheckTime(a, ProtoLaserRules.ManagerCheckMs * 3) && !ProtoLsBossInSwordDance())
            {
                o.Active = false;
            }
        }

        // ---------------- laser_circle (Kind ProtoLaserCircle, 109130051; no judgement) ----------------
        // State = etc action + 1: 0 LaserCircle_Start, 1 LaserCircle_Loop, 2 NormalLaser_Ready, 3 NormalLaser_Loop, 6 ScreenLaser_End; StateStartTick.
        //  Position = the map point (fixed, y above the map); Direction 1 (FIX RIGHT); StartHeight 0; Variant = 0..3 (creation order); Required = its
        //  map x (o:getX(), int); Destination = (Normal_Laser_Start_X, Normal_Laser_Start_Y = 200) (world); ArcHeight = o:Normal_Laser_Angle (deg,
        //  positive = screen up); NextActionTick = the tick its last warning was made (= its last Ready start, -1 none); OwnerId = the aimed player
        //  (-1 = Init_Normal_Random); Counter = the last laser_normal it made (-1 none); Progress = NormalLaser_Loop's T1 done (chain made).
        //  The warning (display): BOX from Destination along ArcHeight, 2000 x 80, gauge 1500 from NextActionTick (= the laser's creation), POST 2000.
        void ProtoLsCircles()
        {
            for (int k = 0; k < ProtoLaserRules.CircleX.Length; k++)
            {
                var o = EldirSpawn(
                    NabelObjectiveKind.ProtoLaserCircle,
                    EldirMap(ProtoLaserRules.CircleX[k], ProtoLaserRules.CircleY[k]),
                    -1); // [USE MAP POS], z 0
                o.Direction = 1;
                o.State = 0;
                o.StartHeight = 0;
                o.Variant = k;
                o.Required = (int)ProtoLaserRules.CircleX[k];
                o.NextActionTick = -1;
                o.Counter = -1;
                o.Progress = 0;
                o.ArcHeight = 0;
            }

            Emit("ProtoLaserCircles", Boss.Position, ProtoLaserRules.CircleX.Length, -1);
        }

        // SET CUSTOM ACTION (applied at once) + the new action's ON SET ACTION
        void ProtoLsCircleSet(NabelObjective o, int state)
        {
            EldirState(o, state);
            o.Progress = 0;

            if (state == 2)
            { // NormalLaser_Ready T0: [WHICH PLAYER] BEGIN IF CHECKED NO > 0 -> Init_Normal_Target, ELSE IF < 1 -> Init_Normal_Random; B0
                var t = ProtoLsFirstPlayer();
                int dir = o.Direction > 0 ? 1 : -1; // o:getDir()
                double sx = ProtoDrilRules.Clamp(
                    ProtoNsRr(o.Required - ProtoLaserRules.AimSpread, o.Required + ProtoLaserRules.AimSpread),
                    ProtoLaserRules.MapL,
                    ProtoLaserRules.MapR);
                double ang;

                if (t != null)
                {
                    var q = EldirPx(t.Position);
                    ang = ProtoDrilRules.GetAngle((int)sx, ProtoLaserRules.MapU, (int)q.x, (int)q.y, dir);
                    o.OwnerId = t.Id;
                }
                else
                {
                    double a0 = ProtoDrilRules.GetAngle(
                        (int)sx,
                        ProtoLaserRules.MapU,
                        ProtoLaserRules.CentreX,
                        ProtoLaserRules.CentreY,
                        dir);
                    ang = ProtoLsRrD(a0 - ProtoLaserRules.RandomSpread, a0 + ProtoLaserRules.RandomSpread);
                    o.OwnerId = -1;
                }

                o.Destination = EldirMap((float)sx, ProtoLaserRules.MapU);
                o.ArcHeight = (float)ang;
                o.NextActionTick = TickIndex;
                Emit("ProtoLaserWarn", o.Destination, o.ArcHeight, o.OwnerId); // + TOWER_READY sound, LaserCharge effect, the warning BOX
            }
            else if (state == 3)
            { // NormalLaser_Loop T0 B0: laser_normal at (Start_X, Start_Y, MAP 0), ARG o:getObjectID() o:Normal_Laser_Angle; T1 / T3 / T4 on
                var l = ProtoLsLaser(o);
                o.Counter = l.Id;
                Emit(
                    "ProtoLaserShot",
                    o.Destination,
                    o.ArcHeight,
                    -1); // v200b: target must be a player slot or -1 (an object id crashed RaidContentState); the laser id is on ProtoLaserChain // + SHAKING 4 200, LASER_SHOT / LASER_LOOP sounds
            }
            else if (state == 6)
            {
                Emit("ProtoLaserCircleEnd", o.Position, o.Id, -1); // ScreenLaser_End T0: LaserCircle_End effect
            }
        }

        void UpdateProtoLaserCircle(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            switch (o.State)
            {
                case 0:
                    if (a > ProtoLaserRules.CircleStartMs * 3)
                    {
                        ProtoLsCircleSet(o, 1);
                    }

                    return; // Start T1 [CHECK TIME] 720 -> SET CUSTOM ACTION 0
                case 2:
                    if (a > ProtoLaserRules.ReadyMs * 3)
                    {
                        ProtoLsCircleSet(o, 3);
                    }

                    return; // Ready T1 [CHECK TIME] 1500 -> SET CUSTOM ACTION 2
                case 3:
                    if (o.Progress == 0 && ProtoCheckTime(a, ProtoLaserRules.ChainCheckMs * 3))
                    { // T1 [CHECK TIME] 100 + laser_normal [FILTER VAR] t:Circle_ID == o:getObjectID()
                        int n = 0;

                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var l = EldirObjects[i];

                            if (l.Active && l.Kind == NabelObjectiveKind.ProtoLaserNormal && l.OwnerId == o.Id)
                            {
                                l.NextActionTick = TickIndex;
                                n++;
                                Emit("ProtoLaserChain", l.Position, l.Id, -1);
                            }
                        } // CK B1 chain per target
                        if (n > 0)
                        {
                            o.Progress = 1; // CK B1: T1 off (the executor's own trigger, L2), T2 on (empty); ME B2 LaserHit effect
                        }
                    }
                    if (a >= ProtoLaserRules.NormalLoopMs * 3)
                    {
                        ProtoLsCircleSet(o, 1); // T3 [CHECK TIME EX] 2600 -> B4 SET CUSTOM ACTION 0 (T4 2500: turns itself off only)
                    }

                    return;
                case 6:
                    if (a > ProtoLaserRules.CircleEndMs * 3)
                    {
                        o.Active = false;
                    }

                    return; // ScreenLaser_End T1 [CHECK TIME] 720 [LIMIT] 1 -> DESTROY
            }
        }

        // ---------------- laser_normal (Kind ProtoLaserNormal, 109130052; the beam's end point) ----------------
        // Position (moves); Anchor = its start point; Direction = the circle's (1); StartHeight 0; OwnerId = Circle_ID (the circle that made it); Hp =
        //  o:Angle (deg); MaxHp = Speed_Base; TrackingOffset = (vx, vy) px / s after SET SPEED; NextActionTick = the chain's creation tick (-1 none;
        //  [TIME] 3000 2700 from it); Progress = cracks made (T1 fires), Variant = hit checks made (T2 fires). DESTROY past 3000 ms.
        NabelObjective ProtoLsLaser(NabelObjective c)
        {
            var o = EldirSpawn(
                NabelObjectiveKind.ProtoLaserNormal,
                c.Destination,
                -1); // POS MAP Start_X MAP Start_Y MAP 0, SET TOP PARENT (-> the boss)
            o.OwnerId = c.Id;
            o.Hp = c.ArcHeight;
            o.Direction = c.Direction;
            o.StartHeight = 0;
            o.State = 0;
            o.Progress = 0;
            o.Variant = 0;
            o.NextActionTick = -1;
            o.Anchor = o.Position;
            ProtoLaserRules.Speed(
                o.Hp,
                o.Direction,
                out double sb,
                out int vx,
                out int vy); // T0 [LIMIT] 1: Init_Const + B0 SET SPEED (T1 / T2 / T3 on)
            o.MaxHp = (float)sb;
            o.TrackingOffset = new Vector2(vx, vy);
            return o;
        }

        void UpdateProtoLaserNormal(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (a > 0)
            {
                int dt = SpTickMs(TickIndex);
                var p = EldirPx(o.Position);
                o.Position = EldirMap(p.x + ProtoVelStep(o.TrackingOffset.x, dt), p.y + ProtoVelStep(o.TrackingOffset.y, dt));
            } // the move component (no movable check, see the header)
            if (o.Progress * ProtoLaserRules.CrackEveryMs * 3 <= a)
            {
                o.Progress++;
                ProtoLsBottom(o);
            } // T1 [CHECK TIME EX] 150 [IMMEDIATE] -> laser_tracer_bottom (+ SHAKING 1 100)
            if (o.Variant * ProtoLaserRules.HitEveryMs * 3 <= a)
            {
                o.Variant++; // T2 [CHECK TIME EX] 200 [IMMEDIATE]: [WHICH ENEMY] [DISTANCE] <= 80 [IS DAMAGE ENABLE] 1 -> APPEND HIT
                var c = EldirPx(o.Position);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!ProtoNsCanTouch(p, 0))
                    {
                        continue;
                    }

                    if (EldirSprayRules.Distance(c, EldirPx(p.Position)) <= ProtoLaserRules.HitDistance)
                    {
                        ProtoNsHit(p, ProtoLaserRules.LaserBonus, ProtoLsLaserHit, 0);
                    }
                }
            }

            if (a > ProtoLaserRules.LaserLifeMs * 3)
            {
                o.Active = false; // T4 [CHECK TIME] 3000 [LIMIT] 1 -> DESTROY
            }
        }

        // ---------------- laser_tracer_bottom (Kind ProtoLaserBottom, 109129153; the floor crack) ----------------
        // State 0 Laser_Bottom_Start, 1 Laser_Bottom_Loop, 2 Laser_Bottom_End; Position = the laser_normal's at creation (POS 0 0 MAP 0), fixed;
        //  StartHeight 0; Direction = the laser's; OwnerId = the laser_normal that made it; Required = Loop_Time (2000, L5); Counter = players hit since
        //  the last [ATTACKRECT] RESET (kept across Start -> Loop, L6); NextActionTick = Start's T1 [CHECK TIME] base (1/3 ms of state age, -1 = not
        //  evaluated yet). Judges with the ANI circle in Start f1 / f2 (420-1200) and the whole Loop (Laser_Bottom.atk 15).
        void ProtoLsBottom(NabelObjective l)
        {
            var o = EldirSpawn(
                NabelObjectiveKind.ProtoLaserBottom,
                l.Position,
                -1); // SET TOP PARENT, DESTROY WHEN PARENT DIE, [parent dead]
            o.Direction = l.Direction;
            o.StartHeight = 0;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = -1;
            o.Required = ProtoLaserRules.BottomLoopTimeMs;
            o.OwnerId = l.Id;
        }

        void UpdateProtoLaserBottom(NabelObjective o)
        {
            int a = ProtoObjAge(o);

            if (o.State == 0)
            {
                if (a >= ProtoLaserRules.BottomF1Ms * 3 && a < ProtoLaserRules.BottomLoopAtMs * 3)
                { // T1 [IS IN FRAME] 1 + [CHECK TIME] 200 -> [ATTACKRECT] RESET
                    if (o.NextActionTick < 0)
                    {
                        o.NextActionTick = a;
                    }
                    else if (a - o.NextActionTick > ProtoLaserRules.BottomStartResetMs * 3)
                    {
                        o.NextActionTick += ProtoLaserRules.BottomStartResetMs * 3;
                        o.Counter = 0;
                    }
                }

                if (a >= ProtoLaserRules.BottomLoopAtMs * 3)
                {
                    EldirState(o, 1);
                    o.NextActionTick = -1;
                    a = 0;
                } // T2 [FRAME] 2 -> SET CUSTOM ACTION 0 (record kept, L6)
                else
                {
                    if (a >= ProtoLaserRules.BottomF1Ms * 3)
                    {
                        ProtoObjShape(o, ProtoLaserRules.Bottom, ProtoLaserRules.BottomBonus, ProtoLsBottomHit);
                    }

                    return;
                }
            }

            if (o.State == 1)
            {
                if (ProtoCheckTime(a, ProtoLaserRules.BottomLoopResetMs * 3))
                {
                    o.Counter = 0; // T1 [CHECK TIME] 500 -> [ATTACKRECT] RESET
                }

                if (a > o.Required * 3)
                {
                    EldirState(o, 2);
                    return;
                } // T2 [CHECK TIME] o:Loop_Time -> SET CUSTOM ACTION 1 (End: no attack info)
                ProtoObjShape(o, ProtoLaserRules.Bottom, ProtoLaserRules.BottomBonus, ProtoLsBottomHit);
                return;
            }

            if (a >= ProtoLaserRules.BottomEndMs * 3)
            {
                o.Active = false; // End [FRAME] 2 -> DESTROY
            }
        }
    }
}
