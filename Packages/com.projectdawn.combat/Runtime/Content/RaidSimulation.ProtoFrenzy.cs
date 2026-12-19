#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v204 (2026-11-16): the prototype's (선각자 엘디르, Eldir phase 2) main pattern Frenzy "[3]. 최종 전투 모드, 가동 (악몽 구현화)" -- actions
    // 62 Frenzy_Start_Pre -> 63 Frenzy_Start_1 -> 64 Frenzy_Loop -> 66 Frenzy_Last_Fail_0 (the shared closing cast) -> 65 Frenzy_Last_Success /
    // 67 Frenzy_Last_Fail_1 -> Attack_Off, the proc parts (T2 / B2 / B3 / T3 / B4 / T4 / B5 / B29) and every frenzy_* passive of normal
    // difficulty. Server simulation only; it replaces the Dawn stand-in (mechanic kind 3) for Main_Pattern_Num 0 (RaidSimulation.ProtoAi.cs).
    // Source: Research/prototype-ai-20261115/FRENZY-SPEC.md (tables + token offsets; act dumps action/464648-464651 / 464620 / 464621,
    // 464591-proc.act, pobj/468426-468481, objects/5282064-5282079) re-read against the dumps where this file differs from the spec (marked
    // ENGINE-Q6-EFFECT / ENGINE-Q6-GEOM-20261116.md and the earlier ENGINE-Q* files.
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 11 (ProtoFzGroup): clock zone, boss facing / z,
    // INTERPOLATION MOVE record, request-at-end-of-pass action changes (v197), the shared Attack_Off (Success f11 / Fail_1 f8 SET GROUP ACTION
    // Attack_Mode_OnOff 1). Actions (ProtoNsAction) and the clock SourceAction = 130 + action (ProtoFrenzyRules.SrcBase; 0..125 are taken):
    //   1 Pre (62, > 1500 -> Start_1)      2 Start_1 (63, f34 4560 -> Loop)     3 Loop (64, ended only by the proc)     4 Success (65, f11 16340)
    //   5 Attack_Off (shared, 980)         6 Fail_0 (66, f50 4560 = 1680 + 3 x the inner loop f29-f49 -> 65 / 67)     7 Fail_1 (67, f8 1840)
    //   Clock / hit SourceAction: 131 Pre, 132 Start_1, 133 Loop, 134 Success, 135 Attack_Off (of this group), 136 Fail_0, 137 Fail_1.
    //
    // Rooms: the prototype's grid is eldirh_1.dgn, 4 x 3, boss (2,1); script map coordinates = dgn coordinates as they are (engine,
    //   ENGINE-Q6-MAP 1). Project room = y x 3 + (x - 1) (row-major 0 1 2 / 3 4 5 / 6 7 8, BossRoom 4; the same mapping as TOWER-CALLING-SPEC
    //   629): Start_1 f32 seat 0 -> (1,0) = room 0, seat 1 -> (3,0) = room 2, seat 2 -> (1,2) = room 6, seat 3 -> (3,2) = room 8; proc B2 makes
    //   frenzy_manager in (1,0) / (1,2) / (3,0) / (3,2) = rooms 0 / 6 / 2 / 8 (creation order kept). Seat = the player slot id (framework reading).
    //   Fail_0 brings everybody back to (2,1) = room 4 at x = 400 / 600 / 800 / 1000 (seat 0..3), y 340.
    //
    // What runs (spec sections 2-4; numbers are the data's):
    //   proc   T2 (on at Start_1 f32, runs in the proc pass of the same tick -- the engine ticks the action ctx, then the proc ctx, ENGINE-Q6-GEOM 4):
    //          c:Frenzy_Count = Frenzy_Count_Max 20, B2: 4 managers, NUMBERSET (count) + TARGET CASTING 45000 (red, NEXT BEHAVIOR 3), T3 on,
    //          DELAY DO BEHAVIOR 29 at +7000 (T4 on). T3 every tick: count <= 0 -> B4 (T3 / T4 off, cast paused grey, Frenzy 4). T4 CHECK TIME
    //          1000: no frenzy_userstack in its basic action (all maps) -> B5 (NUMBERSET end, T3 / T4 off, cast cancel, Frenzy 4). Cast end -> B3
    //          (Frenzy 4 only -- DUMP 001375: B3 does not turn T3 / T4 off, so on the time-out path T4 re-sets Fail_0 within 1 s of Fail_0's f0;
    //          re-setting the running action restarts it, the framework's existing reading -- Dril_Drop v199).
    //   Pre    f0: SET NEUTRALIZE LIMIT 1, INTERPOLATION [TIME] 1500 DEST POS (785, 340) ACCEL STOP MOVE UNABLE POS; ON SET ACTION: leftover
    //          manager_grab / stayobject_grab destroyed; > 1500 -> Start_1.
    //   Start_1 f32 (4040): every boss-room player incl. dead of seat k -> frenzy_movemap -> MOVE MAP to his room's (785, 340); PROC 2 on;
    //          f34 (4560) -> Loop.
    //   Loop   every 100 ms ([CHECK TIME EX] 100 [IMMEDIATE], alive players only -- no INCLUDE DEAD in 464649): a seat-k player in the boss room
    //          is sent back to his room.
    //   Fail_0 f0: every userstack (all maps) -> User_Grab_Last; nightmares / manager_grab / stayobject_grab destroyed; every > 200 ms:
    //          managers, creaters, usersights destroyed; f1 (400) TELEPORT the boss to (785, 340); f49 (2600) NUMBERSET end + cast cancel;
    //          f50 (4560) c:Frenzy_Count <= 0 -> Success, else Fail_1.
    //   Success f0: Main_Pattern_Num -> the other one; back 100 ([FRAME] 0 1 = 0..700, ACCEL, ZPOS ZERO, STOP MOVE UNABLE POS); userstacks
    //          destroyed (their grabs end); every player's skills on. f2 (700): TARGET CASTING 15000 (green) + APPENDAGE 15000 RATE -75 -> the
    //          project's vulnerable window with the v192e reading 100 - (-75) = 175 % (EldirGroggyRatePct; ENGINE FORMULA UNCONFIRMED, as
    //          ENGINE-Q5 1-2). f11 (16340): NEUTRALIZE LIMIT 0, PROC 5 on (45 s main timer), Attack_Off.
    //   Fail_1 f0: Main_Pattern_Num -> the other one; skills on; [FRAME SET] 0 1 2 3 4 (0 / 80 / 160 / 240 / 320): every damage-enabled enemy of
    //          the boss room -> APPEND HIT Pattern_Fail (700) -- up to 5 hits, no already-hit check; f6 (480) userstacks destroyed; f8 (1840)
    //          NEUTRALIZE LIMIT 0, PROC 5 on, Attack_Off.
    //   Rooms  manager basic T0 (a player incl. dead in the room): userstack + usersight per player, SET ALL SKILL ENABLE TARGET OFF; B0: TELEPORT
    //          (800, 350), creater, -> Manager_Loop. Loop: T0 (nightmare exists) T1 / T2 / T4 on; T2 every tick Time_End = now + 5000 until no
    //          catchtarget -> T3 (CHECK TIME 200, now >= Time_End -> catchtarget on each player without one, T5 on); T5 ([CHECK TIME EX] 100
    //          IMMEDIATE) catchtarget in Catch_Attack -> T6; T6 the catchtarget gone -> Reset_Num_Success < 3: + 1 and Manager_Reset, else
    //          Manager_End. DUMP 468462: T5 does NOT call Update_Success (the 001090 [UPDATE VAR] is an action-level definition, never auto-run --
    //          ENGINE-Q6-GEOM 3); only T6 adds 1 -> Manager_End at the end of the 4th catch circle of a room (the spec's "+2 per circle, 2 circles"
    //          reading is not what the dump says). T1 no nightmare -> Manager_Reset. T4 (CHECK TIME 100) no living player -> DESTROY. T7 (CHECK
    //          TIME 200) re-creates a missing usersight. Reset: ON SET ACTION grabs (800, USE ORI POS, DELAYED DIE) and teleports the player to the
    //          centre when an active userstack exists, else DESTROY; destroys catchtarget / usersight, RESETs Loop's T0 LIMIT, creater -> Stay;
    //          T1 CHECK TIME 100: TransAction_TimeEnd is never set (Init_Time is a definition no trigger calls, ENGINE-Q6-GEOM 3; create var 0) ->
    //          the first check -> creater Restart; T3 destroys the remaining Chase / Stay nightmares. End: active userstacks -> User_Grab,
    //          catchtarget / usersight destroyed.
    //          creater: Dummy f0 Pattern_Num = randomSelectExcept(0..9, Prev), teleport to the centre -> Pattern_k: T1 4 nightmares (table, Normal
    //          15 / Fast 40 / pattern 9 30 px / s), T2 manager in Reset -> Manager_Loop, T3 no DO BEHAVIOR (no refill), T4 a nightmare in Attack_0 ->
    //          Stay; Restart -> Dummy; Stay destroys Chase / Stay nightmares every 100 ms.
    //          nightmare: Start -> Chase (T1 Init_Chase, T2 CHECK TIME 250 x 1.15 + MOVE TO TARGET ACTION XY SPEED v, v x 0.25 on a random room player,
    //          T3 [DISTANCE] <= 60 -> Attack_0, T4 face, T5 footprint counter (+100 per 100 ms, reset at >= FootPrint_Time which falls 20 per 250 ms to
    //          100), T6 / T7 no manager -> DESTROY / a closing catchtarget -> stop); Stay (250 px near / far poses, face, no manager -> DESTROY);
    //          Attack_0 (ON SET ACTION the other nightmares -> Attack_Fail, catchtarget DESTROY; f0 grab the closest player 1000 ms; f1-f3 dash to
    //          60 px past him (ACCEL); f2 (580) slash.atk 120 + frenzy_hitstack; f7 (1300) DESTROY); Attack_Fail (f1 400 DESTROY); Catch (f0
    //          c:Frenzy_Count - 1, f1 400 DESTROY).
    //          usersight: every 100 ms ([IMMEDIATE]) Chase nightmares inside IS IN SIMPLE WARNING ARC AREA (diameter 1050, arc 120, centred on the
    //          player, facing = the player's facing every tick -- FOLLOWING TARGET FLIP 1, ENGINE-Q6-GEOM 2) -> Stay; Stay ones outside -> Chase.
    //          catchtarget: follows the player (z + 60) until > 2860 (REMOVE MOVE PARENT), > 4000 Catch_Attack: f0 CHECK CIRCLE INTERSECTION TO
    //          DAMAGEBOX R 150 (screen space (x, y - z), the target's DAMAGE BOX screen rects, ENGINE-Q6-GEOM 1-1): players -> catchatk.atk 110,
    //          nightmares (Dummy.ani -40 -5 0 80 10 120) -> Catch; f2 (600) DESTROY.
    //          userstack: basic T0 Last_X by seat, skills off; T1 (every 100 ms IMMEDIATE) a hitstack on the same player -> StackCount + 1 (+ an
    //          APPEND HIT without attack info -- READING: the default attack info has no damage, EQ-Q4, so it is an event only); T2 StackCount >= 3
    //          or T5 (CHECK TIME 100) HP <= 0 -> User_Grab (T0 LIMIT 1: teleport to the centre, BEGIN GRAB 60000 USE ORI POS, manager_grab;
    //          ON SET ACTION the room's manager DESTROY). User_Grab_Last (Fail_0): T0 LIMIT 1 skills on + MOVE MAP (2,1) (Last_X, 340), T1 in (2,1)
    //          -> User_Grab + TELEPORT (Last_X, 340). DUMP / engine (EQ-T 3-4): LIMIT counters are not reset by an action start, so a userstack
    //          that already was in User_Grab does not run User_Grab's T0 again after the return (no new grab, stays at its seat position); one
    //          that never was grabbed is teleported to the centre and grabbed again (the spec's [미확인 16] case; ENGINE-Q6-GEOM 4).
    //          manager_grab / stayobject_grab (finished room decoration): 5 researchers + 1 per 1000 ms x 5 (rs(1, 2) left / right); destroyed in
    //          the boss room. No gameplay.
    // GRAB (ENGINE-Q6-EFFECT 1, engine-confirmed): an appendage that follows the grabber; released when the grabber's action changes (none of
    //   these has USE NEXT ACTION), the grabber is destroyed, MAXTIME passes, or (without DELAYED DIE) the target dies. USE ORI POS: the target
    //   keeps its own position. Here: a held player gets StunTime (no move / jump / dash / skill / attack -- the engine's state 9 excludes him from
    //   "can act") every tick and keeps his place; ProtoFzHeld = the held players' bit mask.
    // SET NEUTRALIZE LIMIT 1 (engine: the gauge cannot drop below v) + every Frenzy action is [UNINTERRUPTIBLE] (ENGINE-Q5 2): the project's
    //   Boss.Stagger counts UP to 100 (= the gauge emptied), so it is held at 100 - 1 = 99 while the limit is 1 (ProtoFzClampGauge). READING: 1
    //   gauge unit = 1 of the 100.0 scale (the engine's gauge maximum is not confirmed), as Sword_Dance's 0.1 -> 99.9.
    // UNCONFIRMED, kept as readings (marked):
    //   * whether a grabbed player takes Pattern_Fail (the grab code has no invulnerability; the character's damage-enable check in state 9 was not
    //     found) -> the hit is applied;
    //     basic attack and the dodge); moving, jumping, the dodge and the basic attack stay (ProtoFzSkillOff, RaidSimulation.cs UpdatePlayer);
    //   * MOVE MAP's arrival delay / landing (receiver not found) -> the project's existing room move (NabelMoveRoom: instant, position 0 = the
    //     room's (785, 340), action cancelled) at the moment the movemap / userstack runs it; the movemap object itself is not kept (it would
    //     destroy itself 100 ms after the move);
    //   * the raid apply tick of a SET GROUP ACTION (framework: the end of the same tick); an action set by the proc (after the boss pass) starts
    //     its frame-0 work on the next tick (the framework's rule for actions set outside the pass, as the parry branch);
    //   * WHICH PASSIVE without [IS SAME MAP] / ALL MAP = the same room (the data has a separate ALL MAP PASSIVE keyword); WHICH PLAYER / WHICH
    //     ENEMY = the same room (engine-confirmed for players);
    //   * B1 / B6 / B10's SET TRIGGER ENABLE after their SET CUSTOM ACTION switch off the old action's (Manager_Loop's) triggers, as the data
    //     plainly intends (the ctx they hit after a local action change was not traced);
    //   * every remaining trigger of the pass still runs after a passive's action change (ENGINE-Q-TRIGGER 2-1 / ENGINE-Q6-GEOM 4: the running
    //     tick finishes with the old ctx); the new action's frame triggers start on the next tick, ON SET ACTION at once (engine-confirmed);
    //   * rr / rs / GET TARGET RANDOM as the framework (inclusive rr, one NextRandom() draw per pick); seatIndex() = the player slot id.
    // Not built (presentation / hard only): hard difficulty (Frenzy_Count_Max_Hard 25, fake nightmares, slowobject); background_object;
    //   cameras (startcamera / targetcamera / lastcamera -- display only); usersight_shader (the client draws the mask from the usersight);
    //   frenzy_hitstack's "../Animation" ([미확인 14]); [ON REBIRTH] LAST REBIRTH PLAYER of User_Grab ([미확인 15]: no rebirth event in the
    //   project's revive); GATE ENABLE (the project's room travel is already off in Eldir phase 2 -- NabelCoopRooms is false); sounds, SHAKING,
    //   FLASH SCREEN, GLITCH, notices, footprint sound gacha (the client draws them from the state below).
    // Synced state for the client (zones + EldirObjects + events):
    //   * clock zone ProtoNsClock: SourceAction 130 + action, Facing, Offset = (boss z px, NUMBERSET on 1 / off 0), InnerRadius = NUMBERSET value
    //     clamp(c:Frenzy_Count, 0, 20), RotationDegrees = the TARGET CASTING's remaining ms (-1 none), AngleDegrees = its state (0 none, 1 red
    //     45000 "악몽 구현화", 2 paused grey (count 0), 3 green 15000 "오류 복구").
    //   * hit zones: ProtoFzSlashHit (slash.atk 120, room), ProtoFzCatchHit (catchatk.atk 110, room), ProtoFzFailHit (Pattern_Fail 700, boss room;
    //     "Fail" in the tag -> not guardable, NabelAttackGuardable). SourceAction 130 + the boss action at that moment.
    //   * objects (EldirObjects; Kind / RoomId / State / StateStartTick / SpawnTick / Position / Direction always):
    //     ProtoFzManager: State 0 basic, 1 Manager_Loop, 2 Manager_Reset, 3 Manager_End; Variant = seat; Counter = Reset_Num_Success;
    //       NextActionTick = Time_End (tick); Direction = grabbed players' bits (Reset), SlashReadyTick = that grab's end tick; Progress = trigger bits.
    //     ProtoFzCreater: State 0 Dummy, 1 Pattern (Variant = Pattern_Num 0..9), 2 Restart, 3 Stay; Counter = Pattern_Num_Prev; Required = Speed_Random_Num.
    //     ProtoFzNightmare: State 0 Start, 1 Chase, 2 Stay, 3 Attack_0, 4 Attack_Fail, 5 Catch; Hp = Chase_Speed, MaxHp = Chase_Speed_Base (px / s);
    //       Required = FootPrint_Time, Counter = FootPrint_Time_Current (a reset to 0 = a footprint ScanFootPrint_00 at Position); Variant = Stay_Type;
    //       NextActionTick = the Stay pose (0 none, 4 / 5 / 6 = Stay_0_00 / _02 / _04, 7 / 8 / 9 = Stay_1_00 / _02 / _04, 10 = Frenzy_Stay_0 near);
    //       TrackingOffset = velocity (map px / s); OwnerId = Attack_0's saved target (-1); SlashReadyTick = Attack_0's grab end tick;
    //       Anchor / Destination = Attack_0's dash from / to.
    //     ProtoFzSight: OwnerId = the player; Direction = his facing (every tick); Position = his position.
    //     ProtoFzCatch: OwnerId = the followed player; State 0 Catch_Loop, 1 Catch_Attack; Progress 1 = still following; StartHeight = z px;
    //       Variant = Scale (100); Counter = nightmares caught at the close, Required = players hit.
    //     ProtoFzUserStack: OwnerId = Target_ID player; State 0 basic, 1 User_Grab, 2 User_Grab_Last; Counter = StackCount (3 = max); Required =
    //       Last_X; Direction = 1 while its User_Grab grab holds, SlashReadyTick = that grab's end tick.
    //     ProtoFzHitStack: OwnerId = the player (500 ms). ProtoFzManagerGrab: Counter = extra researchers made (<= 5). ProtoFzStayGrab: Variant =
    //       Stay_Type, NextActionTick = the pose (1..3 Stay_0_D_00 / _02 / _04, 4..6 Stay_1_D_00 / _02 / _04).
    //   * events (TargetId always -1 or a player slot): ProtoFrenzy (start, value 11), ProtoNsAction (130 + action), ProtoFzNotice (0 Pre, 1 Start_1
    //     f10, 2 Fail_0 f25, 3 Success f0), ProtoFzMoveMap (value room, target the player), ProtoFzProcStart (value 20), ProtoFzRoomStart (value
    //     room), ProtoFzPattern (value room x 10 + Pattern_Num), ProtoFzCatchTarget (value room, target the player), ProtoFzCatchClose (value
    //     nightmares caught, target the followed player), ProtoFzCaught (value c:Frenzy_Count after the decrement), ProtoFzAttack (value room,
    //     target the grabbed player or -1), ProtoFzStack (value StackCount, target the player), ProtoFzRoomEnd (value 0 strikes / end, 1 dead,
    //     target the player), ProtoFzGrab (value 0 Reset 800, 1 Attack_0 1000, 2 User_Grab 60000, target the player), ProtoFzReturn (value seat,
    //     target the player), ProtoFzCountZero / ProtoFzAllDone / ProtoFzTimeout (the three ends), ProtoFzUiEnd (value 0 Fail_0 f49, 1 B5),
    //     ProtoFzBranch (1 Success, 0 Fail_1), ProtoFzGroggy (value 175), ProtoMainEnd (value the new Main_Pattern_Num, f0 of Success / Fail_1),
    //     ProtoMainRearm (f11 / f8), hit tags as events (value GuardCue 0, target the player), ProtoNormalSlashEnd (value 11, Attack_Off end).
    public static class ProtoFrenzyRules
    {
        // 2026-11-20 user decision A (party-size scaling, the source has no party branch): Frenzy_Count = 20 x N / 4 (N = players in the raid,
        //  solo 5). Each room's manager allows 4 catch circles of up to 4 nightmares (16 per room), so the solo 5 is reachable in one room.
        public static int CountFor(int partySize) => CountMax * Math.Max(1, Math.Min(4, partySize)) / 4;
        public const int SrcBase = 130, CountMax = 20, PatternTimerMs = 45000, DelayT4Ms = 7000, T4CheckMs = 1000;
        public const int PreMoveMs = 1500,
            MoveMapMs = 4040,
            StartEndMs = 4560,
            LoopCheckMs = 100,
            Fail0DestroyMs = 200,
            Fail0TeleportMs = 400,
            Fail0UiEndMs = 2600,
            Fail0BranchMs = 4560;
        public const int SuccessGroggyAtMs = 700,
            SuccessGroggyMs = 15000,
            SuccessEndMs = 16340,
            Fail1StackDestroyMs = 480,
            Fail1EndMs = 1840,
            GroggyRatePct = 100 - (-75);
        public static readonly int[] Fail1HitMs = { 0, 80, 160, 240, 320 };
        public const float PatternFailBonus = 700,
            SlashBonus = 120,
            CatchBonus = 110,
            CentreX = 785,
            CentreY = 340,
            MapEndRX = 1570,
            MapEndUY = 200,
            MapEndDY = 480,
            ManagerX = 800,
            ManagerY = 350;
        public static readonly int[] Rooms = { 0, 2, 6, 8 },
            LastX =
        {
            400,
            600,
            800,
            1000
        },
            ManagerRooms = { 0, 6, 2, 8 }; // seat -> room; proc B2 order (1,0) (1,2) (3,0) (3,2)
                                           // rooms
        public const int TimeMaxMs = 5000, CatchCheckMs = 200, ResetLimit = 3, StackMax = 3, ResetGrabMs = 800, UserGrabMs = 60000;
        // nightmare
        public const float SpeedNormal = 15, SpeedFast = 40, SpeedUp = 1.15f, SpeedYRate = .25f, StayNear = 250, TouchDistance = 60;
        public const int FootPrintStart = 800,
            FootPrintMin = 100,
            FootPrintStep = 20,
            ChaseUpdateMs = 250,
            AttackGrabMs = 1000,
            AttackDashFromMs = 500,
            AttackDashToMs = 740,
            AttackHitMs = 580,
            AttackEndMs = 1300,
            FailEndMs = 400;
        public const float DashOffset = 60;
        public static readonly float[] NightmareBox = { -40, -5, 0, 80, 10, 120 };
        // usersight / catchtarget
        public const float SightDiameter = 1050, SightArc = 120, CatchRadius = 150, CatchZ = 60;
        public const int CatchChaseMs = 2860, CatchWarningMs = 4000, CatchEndMs = 600, HitStackMs = 500;
        // creater patterns: positions (map px) of nightmares 0..3; Fast pick: 0..4 rs(0,1,2,3), 7 / 8 rs(0,1), 5 / 6 none, 9 all Normal + 15
        public static readonly float[][] PatternX ={new float[]
        {
            150,
            150,
            1420,
            1420
        },new float[]{420,150,1420,1150},new float[]{420,220,1020,1320},new float[]{150,150,150,1100},new float[]
        {
            400,
            1350,
            1350,
            1250
        },
   new float[]{605,605,965,965},new float[]{455,785,785,1065},new float[]{120,1450,785,785},new float[]{120,1450,785,785},new float[]
   {
       150,
       150,
       1420,
       1420
   }};
        public static readonly float[][] PatternY ={new float[]
        {
            240,
            420,
            420,
            240
        },new float[]{240,420,240,420},new float[]{420,240,240,420},new float[]{330,420,240,330},new float[]{330,420,240,330},
   new float[]
   {
       240,
       420,
       240,
       420
   },new float[]{340,220,440,340},new float[]{420,240,220,440},new float[]{240,420,220,440},new float[]{240,420,420,240}};

        public static int FastPicks(int k) => k <= 4 ? 4 : k == 7 || k == 8 ? 2 : 0;

        // the dump of pattern 6 passes Stay_Speed_1 to its third nightmare (all values are Normal there)
        public static float Speed(int k, int fast, int i) => k == 9
            ? SpeedNormal + 15
            : FastPicks(k) > 0 && i == fast ? SpeedFast : SpeedNormal;

        // IS IN SIMPLE WARNING ARC AREA (ENGINE-Q2-MOVE-GEOM 4): d = trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) <= diameter / 2, phi = -atan2(dy x
        //  3.448276, dx) in theta +- arc / 2 (theta 0 facing right, 180 left; ROTATE ANGLE 0), both ends included
        public static bool InArc(int cx, int cy, bool right, int tx, int ty, float diameter, float arc)
        {
            int dx = tx - cx, dy = (int)((ty - cy) / .29f);
            int d = (int)Math.Sqrt((double)dx * dx + (double)dy * dy);

            if (d > diameter * .5f)
            {
                return false;
            }

            double phi = -Math.Atan2((ty - cy) * 3.448276, tx - cx) * 57.2958, start = (right ? 0 : 180) - arc * .5;
            double rel = (phi - start) % 360;

            if (rel < 0)
            {
                rel += 360;
            }

            return rel >= 0 && rel <= arc % 360;
        }

        // CHECK CIRCLE INTERSECTION TO DAMAGEBOX (ENGINE-Q6-GEOM 1-1): the circle centre inside the screen rect, or the clamped point within R
        public static bool CircleHitsRect(float cx, float cy, float r, float left, float top, float right, float bottom)
        {
            float px = cx < left ? left : cx > right ? right : cx, py = cy < top ? top : cy > bottom ? bottom : cy;
            float dx = cx - px, dy = cy - py;
            return Math.Sqrt(dx * dx + dy * dy) <= r;
        }
    }

    public partial class RaidSimulation
    {
        public const int ProtoFzGroup = 11, ProtoFzPre = 1, ProtoFzStart = 2, ProtoFzLoop = 3, ProtoFzSuccess = 4, ProtoFzFail0 = 6, ProtoFzFail1 = 7;
        public const string ProtoFzSlashHit = "ProtoFzSlashHit", ProtoFzCatchHit = "ProtoFzCatchHit", ProtoFzFailHit = "ProtoFzFailHit";
        const int FzT2 = 1, FzT3 = 2, FzT4 = 4; // proc trigger bits
                                                // state (checkpointed; scalars only -- Clone() needs no deep copy): c:Frenzy_Count (.mob 0), the proc's trigger bits / T4 base tick / the
                                                //  B29 delay tick, the TARGET CASTING (end tick, state 0 none 1 red 2 paused 3 green, paused remaining ms), NUMBERSET on, SET NEUTRALIZE
                                                //  LIMIT, the players whose skills are off (bits), the held players (bits), counters for tests / logs
        public int ProtoFzCount,
            ProtoFzProc,
            ProtoFzT4Base = -1,
            ProtoFzDelay29 = -1,
            ProtoFzCastEnd = -1,
            ProtoFzCastState,
            ProtoFzCastLeft,
            ProtoFzUi,
            ProtoFzNeutLimit,
            ProtoFzSkillOff,
            ProtoFzHeld;
        public int ProtoFzSuccesses, ProtoFzFails, ProtoFzCaught, ProtoFzStrikes;

        void ResetProtoFz()
        {
            ProtoFzCount = ProtoFzProc = ProtoFzCastState = ProtoFzCastLeft = ProtoFzUi = ProtoFzNeutLimit = ProtoFzSkillOff = ProtoFzHeld = 0;
            ProtoFzT4Base = ProtoFzDelay29 = ProtoFzCastEnd = -1;
            ProtoFzSuccesses = ProtoFzFails = ProtoFzCaught = ProtoFzStrikes = 0;
        }

        public bool ProtoFzSkillBlocked(int id) => id >= 0 && id < 31 && (ProtoFzSkillOff & (1 << id)) != 0;
        bool ProtoFzOwnGroggy => ProtoNsGroup == ProtoFzGroup && ProtoNsAction == ProtoFzSuccess;

        void ProtoFzClampGauge()
        {
            if (ProtoFzNeutLimit > 0 && Boss.Stagger > 100f - ProtoFzNeutLimit)
            {
                Boss.Stagger = 100f - ProtoFzNeutLimit;
            }
        }

        static bool FzKind(NabelObjectiveKind k) => k >= NabelObjectiveKind.ProtoFzManager && k <= NabelObjectiveKind.ProtoFzStayGrab;

        int ProtoFzLengthMs(int a) => a == ProtoFzPre ? ProtoFrenzyRules.PreMoveMs : a == ProtoFzStart ? ProtoFrenzyRules.StartEndMs : a == ProtoFzLoop ? ProtoFrenzyRules.PatternTimerMs
         : a == ProtoFzSuccess
             ? ProtoFrenzyRules.SuccessEndMs
             : a == ProtoFzFail0 ? ProtoFrenzyRules.Fail0BranchMs : ProtoFrenzyRules.Fail1EndMs;

        void ProtoFzClock(AttackZone c)
        {
            c.Offset = new Vector2(ProtoNsZ, ProtoFzUi);
            c.InnerRadius = Math.Max(0, Math.Min(ProtoFzCount, ProtoFrenzyRules.CountMax));
            c.TargetId = -1;
            c.RotationDegrees = ProtoFzCastState == 2
                ? ProtoFzCastLeft
                : ProtoFzCastEnd >= 0 ? Math.Max(0, (ProtoFzCastEnd - TickIndex) * 1000 / 60) : -1;
            c.AngleDegrees = ProtoFzCastState;
        }

        // PROC 6 -> B7 SET GROUP ACTION Frenzy 0 (called from UpdateProtoAi)
        void ProtoFzBegin()
        {
            ProtoNsGroup = ProtoFzGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 악몽 구현화";
            Emit("ProtoFrenzy", Boss.Position, ProtoFzGroup, -1);
            ProtoNsEnter(ProtoFzPre);
        }

        // a SET GROUP ACTION Frenzy n from the proc (after the boss pass): only while the boss runs the group
        void ProtoFzSetGroup(int action)
        {
            if (ProtoNsGroup == ProtoFzGroup)
            {
                ProtoNsEnter(action);
            }
        }

        // ---------------- the boss's actions (between (from, now], 1/3 ms) ----------------
        bool ProtoFzEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            bool G(int ms) => from <= ms * 3 && ms * 3 < now; // [CHECK TIME] (strictly more)
            int a = ProtoNsAction;

            if (a == ProtoFzPre)
            {
                if (F(0))
                {
                    FzDestroy(NabelObjectiveKind.ProtoFzManagerGrab, -1);
                    FzDestroy(NabelObjectiveKind.ProtoFzStayGrab, -1); // T2 ON SET ACTION -> CK B2
                    ProtoFzNeutLimit = 1;
                    Emit("ProtoFzNotice", Boss.Position, 0, -1); // T0 B0: SET NEUTRALIZE LIMIT 1, NOTICE, voice
                    ProtoMoveTo(
                        new Vector2(ProtoFrenzyRules.CentreX, ProtoFrenzyRules.CentreY),
                        0,
                        1,
                        MvStopUnable,
                        ProtoNsTick * 50,
                        ProtoFrenzyRules.PreMoveMs * 3,
                        -1);
                } // [TIME] 1500 DEST POS ACCEL
                if (G(ProtoFrenzyRules.PreMoveMs))
                {
                    ProtoNsRequest(ProtoFzStart); // T1 > 1500 -> Frenzy 1
                }

                return false;
            }

            if (a == ProtoFzStart)
            {
                if (F(2160))
                {
                    Emit(
                        "ProtoFzNotice",
                        Boss.Position,
                        1,
                        -1); // T10 f10 (red notice + voice); f0 startcamera / flash / glitch, f5 / f10 effects, T9 waves: client
                }

                if (F(ProtoFrenzyRules.MoveMapMs))
                { // T3..T6 f32: WHICH PLAYER INCLUDE DEAD, FILTER seatIndex() == k -> frenzy_movemap ARG (1,0) (3,0) (1,2) (3,2)
                    for (int k = 0; k < 4; k++)
                    {
                        var p = ProtoNsPlayerById(k);

                        if (p != null && !p.Departed && p.RoomId == BossRoom)
                        {
                            FzMoveMap(p, ProtoFrenzyRules.Rooms[k]);
                        }
                    }

                    ProtoFzProc |= FzT2; // T7 B7: SET BGM, SET TRIGGER ENABLE EX PROC 2 ON (runs in this tick's proc pass)
                }

                if (F(ProtoFrenzyRules.StartEndMs))
                {
                    ProtoNsRequest(ProtoFzLoop); // T8 f34 Frenzy 2
                }

                return false;
            }

            if (a == ProtoFzLoop)
            {
                if (SpExPast(
                    from,
                    now,
                    ProtoFrenzyRules.LoopCheckMs * 3)) // T0..T3 [CHECK TIME EX] 100 [IMMEDIATE] (ON SET ACTION T4: FLASH 40 s, client)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        var p = ProtoNsPlayerById(k);

                        if (p != null && !p.Departed && p.Hp > 0 && p.RoomId == BossRoom)
                        {
                            FzMoveMap(p, ProtoFrenzyRules.Rooms[k]);
                        }
                    }
                }

                return false; // no ending trigger: proc B3 / B4 / B5 end it
            }

            if (a == ProtoFzFail0)
            {
                if (F(0))
                { // T8 ON SET ACTION FLASH OFF 2 (client); T2 f0 CK B3 ALL MAP userstacks -> custom 1; T3 f0 CK B4 ALL MAP DESTROY
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzUserStack)
                        {
                            FzSet(o, 2);
                        }
                    }

                    FzDestroy(NabelObjectiveKind.ProtoFzNightmare, -1);
                    FzDestroy(NabelObjectiveKind.ProtoFzManagerGrab, -1);
                    FzDestroy(NabelObjectiveKind.ProtoFzStayGrab, -1);
                }

                if (SpPast(from, now, ProtoFrenzyRules.Fail0DestroyMs * 3))
                { // T4 / T5 [CHECK TIME] 200: ALL MAP managers, creaters / usersights (shaders)
                    FzDestroy(NabelObjectiveKind.ProtoFzManager, -1);
                    FzDestroy(NabelObjectiveKind.ProtoFzCreater, -1);
                    FzDestroy(NabelObjectiveKind.ProtoFzSight, -1);
                }

                if (F(ProtoFrenzyRules.Fail0TeleportMs))
                {
                    Boss.Position = EldirMap(
                        ProtoFrenzyRules.CentreX,
                        ProtoFrenzyRules.CentreY); // T0 f1 TELEPORT [MOVE ME] (+ BGM, flash, lastcamera)
                }

                if (F(1360))
                {
                    Emit("ProtoFzNotice", Boss.Position, 2, -1); // T6 f25
                }

                if (F(ProtoFrenzyRules.Fail0UiEndMs))
                {
                    ProtoFzUi = 0;
                    ProtoFzCastEnd = -1;
                    ProtoFzCastState = 0;
                    Emit("ProtoFzUiEnd", Boss.Position, 0, -1);
                } // T7 f49 (first pass)
                if (F(ProtoFrenzyRules.Fail0BranchMs))
                {
                    bool ok = ProtoFzCount <= 0;
                    Emit("ProtoFzBranch", Boss.Position, ok ? 1 : 0, -1);
                    ProtoNsRequest(ok ? ProtoFzSuccess : ProtoFzFail1);
                } // T1 f50
                return false;
            }

            if (a == ProtoFzSuccess)
            {
                if (F(0))
                {
                    ProtoFzMainSwitch(); // T1 Update_Num
                    ProtoMoveSelf(
                        -100,
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        true,
                        0,
                        ProtoFrenzyRules.SuccessGroggyAtMs); // B1 [FRAME] 0 1 OFFSET -100 ACCEL USE MY DIRECTION BASE ZPOS ZERO
                    Emit("ProtoFzNotice", Boss.Position, 3, -1);
                    FzDestroy(NabelObjectiveKind.ProtoFzUserStack, -1); // T6 CK B6 userstack DESTROY (their grabs end)
                    ProtoFzSkillOff = 0;
                    ProtoFzSuccesses++; // T9 CK B9 every player SET ALL SKILL ENABLE TARGET ON RESET
                }

                if (F(ProtoFrenzyRules.SuccessGroggyAtMs))
                { // T2 f2 TARGET CASTING 15000 green; T10 -> B11 APPENDAGE 15000 RATE -75 (205 != 1)
                    ProtoFzCastState = 3;
                    ProtoFzCastEnd = TickIndex + MsTicks(ProtoFrenzyRules.SuccessGroggyMs);
                    NabelVulnerableUntilTick = TickIndex + MsTicks(ProtoFrenzyRules.SuccessGroggyMs);
                    EldirGroggyUntil = NabelVulnerableUntilTick;
                    EldirGroggyRatePct = ProtoFrenzyRules.GroggyRatePct;
                    Boss.PatternName = "악몽 구현화 파훼 · 오류 복구 (받는 피해 " + EldirGroggyRatePct + "%)";
                    Emit("ProtoFzGroggy", Boss.Position, EldirGroggyRatePct, -1);
                }

                if (ProtoFzCastState == 3 && TickIndex >= ProtoFzCastEnd)
                {
                    ProtoFzCastState = 0;
                    ProtoFzCastEnd = -1;
                } // NEXT BEHAVIOR -1: the gauge just ends
                if (F(ProtoFrenzyRules.SuccessEndMs))
                {
                    ProtoFzNeutLimit = 0;
                    ProtoFzRearm();
                    ProtoNsRequest(ProtoNsOff);
                } // T0 f11 B0
                return false;
            }

            if (a == ProtoFzFail1)
            {
                foreach (int ms in ProtoFrenzyRules.Fail1HitMs)
                {
                    if (F(ms))
                    {
                        FzFailHits(); // T0 [FRAME SET] 0 1 2 3 4 -> CK B0 APPEND HIT (Pattern_Fail)
                    }
                }

                if (F(0))
                {
                    ProtoFzMainSwitch();
                    ProtoFzSkillOff = 0;
                    ProtoFzFails++;
                } // T1 Update_Num; T5 CK B5 skills on
                if (F(ProtoFrenzyRules.Fail1StackDestroyMs))
                {
                    FzDestroy(NabelObjectiveKind.ProtoFzUserStack, -1); // T2 f6
                }

                if (F(ProtoFrenzyRules.Fail1EndMs))
                {
                    ProtoFzNeutLimit = 0;
                    ProtoFzRearm();
                    ProtoNsRequest(ProtoNsOff);
                } // T4 f8 B4
                return false;
            }

            return false;
        }

        static bool SpExPast(int from, int now, int stepU) => now >= 0
            && (from < 0 || now / stepU > from / stepU); // [CHECK TIME EX] n [IMMEDIATE] from the action start
                                                         // Success / Fail_1 f0 Update_Num: Main_Pattern_Num = randomSelectExcept(0, 1 except the current) = the other one
        void ProtoFzMainSwitch()
        {
            ProtoMain = 1 - ProtoMain;
            Emit("ProtoMainEnd", Boss.Position, ProtoMain, -1);
        }

        // Success f11 / Fail_1 f8: SET TRIGGER ENABLE EX PROC 5 ON (45 s); PROC 18 (kick time <= 60 s) switches it off again every 500 ms
        //  (proc 004495: [CHECK TIME EX] 500 [IMMEDIATE], no self-off), so once PROC 18 holds no main is re-armed
        void ProtoFzRearm()
        {
            ProtoMainRunning = 0;

            if (ProtoMainStopTick < 0)
            {
                ProtoMainReadyTick = TickIndex + ProtoMainTimerTicks;
            }

            Emit("ProtoMainRearm", Boss.Position, ProtoMain, -1);
        }

        void FzFailHits()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!FzCanTouch(p, BossRoom))
                {
                    continue; // WHICH ENEMY + IS DAMAGE ENABLE 1 (grabbed players included -- unconfirmed)
                }

                FzHit(p, ProtoFrenzyRules.PatternFailBonus, ProtoFzFailHit, BossRoom);
            }
        }

        // ---------------- the proc (after the boss pass) ----------------
        void UpdateProtoFzProc()
        {
            if (ProtoFzCastState == 1 && TickIndex >= ProtoFzCastEnd)
            {
                ProtoFzCastState = 0;
                ProtoFzCastEnd = -1;
                Emit("ProtoFzTimeout", Boss.Position, 0, -1);
                ProtoFzSetGroup(ProtoFzFail0);
            } // B3 (NEXT BEHAVIOR 3)
            if (ProtoFzDelay29 >= 0 && TickIndex >= ProtoFzDelay29)
            {
                ProtoFzDelay29 = -1;
                ProtoFzProc |= FzT4;
                ProtoFzT4Base = -1;
            } // B29: T4 on
            if ((ProtoFzProc & FzT2) != 0)
            { // T2 -> Init_Frenzy, B2, DELAY 29 7000
                ProtoFzProc &= ~FzT2;
                ProtoFzCount = 0;

                foreach (int n in PresentPerParty())
                {
                    ProtoFzCount += ProtoFrenzyRules.CountFor(n); // 2026-12-06 per party (user decision 1); one party = CountFor(ActivePartyCount)
                }

                foreach (int r in ProtoFrenzyRules.ManagerRooms)
                {
                    var m = FzSpawn(NabelObjectiveKind.ProtoFzManager, r, Boss.Position, -1);
                    m.Variant = Array.IndexOf(ProtoFrenzyRules.Rooms, r);
                    m.Direction = 0;
                    m.Required = -1;
                    m.Hp = m.MaxHp = m.ArcHeight = -1;
                }

                ProtoFzUi = 1;
                ProtoFzCastState = 1;
                ProtoFzCastEnd = TickIndex + MsTicks(ProtoFrenzyRules.PatternTimerMs);
                ProtoFzProc |= FzT3;
                ProtoFzDelay29 = TickIndex + MsTicks(ProtoFrenzyRules.DelayT4Ms);
                Emit("ProtoFzProcStart", Boss.Position, ProtoFzCount, -1);
            }

            if ((ProtoFzProc & FzT3) != 0 && ProtoFzCount <= 0)
            { // T3 -> B4
                ProtoFzProc &= ~(FzT3 | FzT4);

                if (ProtoFzCastState == 1)
                {
                    ProtoFzCastLeft = Math.Max(0, (ProtoFzCastEnd - TickIndex) * 1000 / 60);
                    ProtoFzCastState = 2;
                    ProtoFzCastEnd = -1;
                }

                Emit("ProtoFzCountZero", Boss.Position, 0, -1);
                ProtoFzSetGroup(ProtoFzFail0);
            }

            if ((ProtoFzProc & FzT4) != 0)
            {
                float b = ProtoFzT4Base;
                bool fire = FzCtBase(ref b, MsTicks(ProtoFrenzyRules.T4CheckMs));
                ProtoFzT4Base = (int)b; // T4 [CHECK TIME] 1000
                if (fire && FzCount(NabelObjectiveKind.ProtoFzUserStack, -1, 0) < 1)
                { // ALL MAP userstacks IS BASIC ACTION < 1 -> B5
                    ProtoFzUi = 0;
                    ProtoFzProc &= ~(FzT3 | FzT4);
                    ProtoFzCastState = 0;
                    ProtoFzCastEnd = -1;
                    Emit("ProtoFzAllDone", Boss.Position, 0, -1);
                    Emit("ProtoFzUiEnd", Boss.Position, 1, -1);
                    ProtoFzSetGroup(ProtoFzFail0);
                }
            }
        }

        // ---------------- helpers ----------------
        NabelObjective FzSpawn(NabelObjectiveKind kind, int room, Vector2 at, int owner)
        {
            var o = EldirSpawn(kind, at, owner);
            o.RoomId = room;
            o.Direction = 1;
            return o;
        }

        void FzDestroy(NabelObjectiveKind kind, int room)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && (room < 0 || o.RoomId == room))
                {
                    o.Active = false;
                }
            }
        }

        int FzCount(NabelObjectiveKind kind, int room, int state)
        {
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && (room < 0 || o.RoomId == room) && (state < 0 || o.State == state))
                {
                    n++;
                }
            }

            return n;
        }

        NabelObjective FzFind(NabelObjectiveKind kind, int room, int owner)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && (room < 0 || o.RoomId == room) && (owner < 0 || o.OwnerId == owner))
                {
                    return o;
                }
            }

            return null;
        }

        static bool FzIn(PlayerState p, int room, bool dead) => p != null && !p.Departed && p.RoomId == room && (dead || p.Hp > 0);

        bool FzCanTouch(PlayerState p, int room) => FzIn(p, room, false)
            && p.Id >= 0
            && p.Id <= 30
            && (p.Invulnerable <= 0f || NabelGuard.CanBlock(p.Guard, TickIndex, false));

        void FzHit(PlayerState p, float bonus, string tag, int room)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus), tag);
            z.TargetId = p.Id;
            z.SourceAction = ProtoNsGroup == ProtoFzGroup ? ProtoFrenzyRules.SrcBase + ProtoNsAction : ProtoFrenzyRules.SrcBase;
            AddEnemy(z, 0, ref end);
            z.RoomId = room;
            Emit(tag, p.Position, 0, p.Id);
        }

        // [MOVE MAP] (movemap / User_Grab_Last): the project's room move (MOVE MAP's arrival delay is unconfirmed)
        void FzMoveMap(PlayerState p, int room)
        {
            NabelMoveRoom(p, room);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzUserStack && o.OwnerId == p.Id)
                {
                    o.RoomId = room;
                    o.Position = p.Position;
                }
            } // follow move map 1
            Emit("ProtoFzMoveMap", p.Position, room, p.Id);
        }

        // object time: frame triggers run from the tick after the action's entry (ENGINE-Q6-GEOM 4); 1/3 ms since the entry
        int FzU(NabelObjective o) => (TickIndex - o.StateStartTick) * 50;

        bool FzFrame(NabelObjective o, int ms)
        {
            int u = FzU(o), p = TickIndex - o.StateStartTick == 1 ? -1 : u - 50;
            return p < ms * 3 && ms * 3 <= u;
        }

        // [CHECK TIME] n / [CHECK TIME EX] n [IMMEDIATE] of a trigger on since the action's start (base = the first frame pass); n in ticks
        //  (every period used here -- 100 / 200 / 250 / 500 / 1000 ms -- is a whole number of 60 Hz ticks)
        bool FzCt(NabelObjective o, int ms)
        {
            int a = TickIndex - o.StateStartTick - 1, n = MsTicks(ms);
            return a > n && (a - 1) % n == 0;
        }

        bool FzCtx(NabelObjective o, int ms)
        {
            int a = TickIndex - o.StateStartTick - 1, n = MsTicks(ms);
            return a >= 0 && a % n == 0;
        }

        // the same with a stored base tick (a trigger switched on mid-action; -1 = not evaluated yet: this evaluation sets it)
        bool FzCtBase(ref float baseTick, int n)
        {
            if (baseTick < 0)
            {
                baseTick = TickIndex;
                return false;
            }

            if (TickIndex - baseTick > n)
            {
                baseTick += n;
                return true;
            }

            return false;
        }

        bool FzCtxBase(ref float baseTick, int n)
        {
            if (baseTick < 0)
            {
                baseTick = TickIndex;
                return true;
            }

            if (TickIndex - baseTick >= n)
            {
                baseTick += n;
                return true;
            }

            return false;
        }

        int FzRs(int n) => n <= 1 ? 0 : (int)(NextRandom() % (uint)n);

        PlayerState FzClosest(NabelObjective o, bool dead)
        {
            PlayerState best = null;
            int bd = int.MaxValue;
            var q = EldirPx(o.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!FzIn(p, o.RoomId, dead))
                {
                    continue;
                }

                int d = EldirSprayRules.Distance(q, EldirPx(p.Position));

                if (d < bd)
                {
                    bd = d;
                    best = p;
                }
            }

            return best;
        }

        PlayerState FzFirst(int room, bool dead)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (FzIn(Players[i], room, dead))
                {
                    return Players[i];
                }
            }

            return null;
        }

        void FzFace(NabelObjective o, PlayerState p)
        {
            if (p != null)
            {
                o.Direction = EldirPx(p.Position).x >= EldirPx(o.Position).x ? 1 : -1;
            }
        } // SET DIRECTION TO CHECKUP
        void FzSkills(PlayerState p, bool on)
        {
            if (p == null || p.Id < 0 || p.Id > 30)
            {
                return;
            }

            if (on)
            {
                ProtoFzSkillOff &= ~(1 << p.Id);
            }
            else
            {
                ProtoFzSkillOff |= 1 << p.Id;
            }
        }

        // an action change of a passive: ON SET ACTION at once; a grab this object holds ends (no USE NEXT ACTION)
        void FzSet(NabelObjective o, int state)
        {
            if (o.Kind == NabelObjectiveKind.ProtoFzManager || o.Kind == NabelObjectiveKind.ProtoFzUserStack)
            {
                o.Direction = 0;
                o.SlashReadyTick = 0;
            }

            o.State = state;
            o.StateStartTick = TickIndex;

            switch (o.Kind)
            {
                case NabelObjectiveKind.ProtoFzManager:
                    FzManagerOnSet(o);
                    break;
                case NabelObjectiveKind.ProtoFzCreater:
                    FzCreaterOnSet(o);
                    break;
                case NabelObjectiveKind.ProtoFzNightmare:
                    FzNightmareOnSet(o);
                    break;
                case NabelObjectiveKind.ProtoFzUserStack:
                    if (state == 1)
                    {
                        FzDestroy(NabelObjectiveKind.ProtoFzManager, o.RoomId);
                    }

                    break; // User_Grab T3 ON SET ACTION
            }
        }

        // ---------------- passive objects ----------------
        void UpdateProtoFzObjects()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (FzKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (!any)
            {
                ProtoFzHeld = 0;
                return;
            }

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !FzKind(o.Kind))
                {
                    continue;
                }

                switch (o.Kind)
                {
                    case NabelObjectiveKind.ProtoFzManager:
                        FzManager(o);
                        break;
                    case NabelObjectiveKind.ProtoFzCreater:
                        FzCreater(o);
                        break;
                    case NabelObjectiveKind.ProtoFzNightmare:
                        FzNightmare(o);
                        break;
                    case NabelObjectiveKind.ProtoFzSight:
                        FzSight(o);
                        break;
                    case NabelObjectiveKind.ProtoFzCatch:
                        FzCatch(o);
                        break;
                    case NabelObjectiveKind.ProtoFzUserStack:
                        FzUserStack(o);
                        break;
                    case NabelObjectiveKind.ProtoFzHitStack:
                        if (TickIndex - o.SpawnTick >= MsTicks(ProtoFrenzyRules.HitStackMs))
                        {
                            o.Active = false;
                        }

                        break; // [time limite] 500
                    case NabelObjectiveKind.ProtoFzManagerGrab:
                        FzManagerGrab(o);
                        break;
                    case NabelObjectiveKind.ProtoFzStayGrab:
                        FzStayGrab(o);
                        break;
                }
            }

            FzHold();
            EldirObjects.RemoveAll(o => !o.Active && FzKind(o.Kind));
        }

        void ProtoFzRemoveAll()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (FzKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => FzKind(o.Kind));

                // project safety (not source data -- the boss cannot be hit while the party is in the rooms): nobody stays in a Frenzy room when the
                //  boss leaves the simulation (phase end / wipe)
                foreach (var p in Players)
                {
                    if (p.RoomId != BossRoom && Array.IndexOf(ProtoFrenzyRules.Rooms, p.RoomId) >= 0)
                    {
                        NabelMoveRoom(p, BossRoom);
                    }
                }
            }

            ProtoFzProc = ProtoFzUi = ProtoFzCastState = ProtoFzNeutLimit = ProtoFzSkillOff = ProtoFzHeld = 0;
            ProtoFzCastEnd = ProtoFzDelay29 = ProtoFzT4Base = -1;
        }

        // the grabs (ENGINE-Q6-EFFECT 1): Manager_Reset 800 (DELAYED DIE), Attack_0 1000 (DELAYED DIE), User_Grab 60000 (released on death)
        void FzHold()
        {
            int mask = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.ProtoFzManager && o.Direction != 0 && TickIndex < o.SlashReadyTick)
                {
                    mask |= o.Direction;
                }
                else if (o.Kind == NabelObjectiveKind.ProtoFzNightmare
                    && o.State == 3
                    && o.OwnerId >= 0
                    && o.OwnerId <= 30
                    && TickIndex < o.SlashReadyTick)
                {
                    mask |= 1 << o.OwnerId;
                }
                else if (o.Kind == NabelObjectiveKind.ProtoFzUserStack && o.State == 1 && o.Direction == 1 && TickIndex < o.SlashReadyTick)
                {
                    var p = ProtoNsPlayerById(o.OwnerId);

                    if (p != null && p.Hp > 0)
                    {
                        mask |= 1 << o.OwnerId;
                    }
                    else
                    {
                        o.Direction = 0;
                    }
                }
            }

            ProtoFzHeld = mask;

            if (mask == 0)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id > 30 || (mask & (1 << p.Id)) == 0)
                {
                    continue;
                }

                p.StunTime = Math.Max(p.StunTime, FixedStep * 2);
                p.DashTime = p.LungeTime = 0;
                p.JumpVelocity = 0;
            }
        }

        void FzGrab(PlayerState p, int kind)
        {
            if (p == null)
            {
                return;
            }

            CancelPlayerAction(p);
            p.DashTime = p.LungeTime = 0;
            Emit("ProtoFzGrab", p.Position, kind, p.Id);
        }

        // ---- frenzy_manager (109129128)
        void FzManager(NabelObjective m)
        {
            if (TickIndex <= m.StateStartTick)
            {
                return;
            }

            int room = m.RoomId;

            if (m.State == 0)
            { // Frenzy_Manager T0 [LIMIT] 1: a player (INCLUDE DEAD) in this map
                if ((m.Progress & 1) == 0 && FzFirst(room, true) != null)
                {
                    m.Progress |= 1;
                    m.Counter = 0; // Init_Reset
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!FzIn(p, room, true))
                        {
                            continue; // CK B1
                        }

                        var us = FzSpawn(NabelObjectiveKind.ProtoFzUserStack, room, p.Position, p.Id);
                        us.Required = ProtoFrenzyRules.LastX[Math.Max(0, Math.Min(3, p.Id))]; // ARG t:getObjectID(), FOLLOWING TARGET 1 1 1
                        FzSpawnSight(p);
                        FzSkills(p, false);
                    } // usersight (FOLLOWING TARGET 1 1 0, FLIP 1); SET ALL SKILL ENABLE TARGET OFF RESET
                    m.Position = EldirMap(
                        ProtoFrenzyRules.ManagerX,
                        ProtoFrenzyRules.ManagerY); // ME B0: GATE ENABLE OFF (see header), BG_Red, TELEPORT (800, 350)
                    var c = FzSpawn(NabelObjectiveKind.ProtoFzCreater, room, EldirMap(0, 0), -1);
                    c.Counter = 10; // creater (Pattern_Num_Prev 10)
                    Emit("ProtoFzRoomStart", m.Position, room, -1);
                    FzSet(m, 1); // SET CUSTOM ACTION 0 (Manager_Loop)
                }

                return;
            }

            if (m.State == 1)
            {
                FzManagerLoop(m);
                return;
            }

            if (m.State == 2)
            {
                FzManagerReset(m);
                return;
            }
            // Manager_End: no frame trigger runs (T2 starts off and nothing turns it on; T4 dungeon check)
        }
        const int MlT0 = 2, MlT1 = 4, MlT2 = 8, MlT3 = 16, MlT4 = 32, MlT5 = 64, MlT6 = 128, MrT1 = 256, MrT3 = 512;

        void FzManagerLoop(NabelObjective m)
        {
            int room = m.RoomId;
            bool t7 = FzCt(m, ProtoFrenzyRules.CatchCheckMs); // T7's moment (always on; base = the Loop's first pass)
            if ((m.Progress & MlT0) == 0 && FzCount(NabelObjectiveKind.ProtoFzNightmare, room, -1) > 0)
            {
                m.Progress |= MlT0; // T0 [LIMIT] 1 -> B0
                m.Progress |= MlT1 | MlT2;

                if ((m.Progress & MlT4) == 0)
                {
                    m.Progress |= MlT4;
                    m.Hp = -1;
                }
            }

            if ((m.Progress & MlT1) != 0 && FzCount(NabelObjectiveKind.ProtoFzNightmare, room, -1) < 1)
            { // T1 -> B1: Manager_Reset, T1 T2 T3 T5 T6 off
                m.Progress &= ~(MlT1 | MlT2 | MlT3 | MlT5 | MlT6);
                FzSet(m, 2);

                if (!m.Active)
                {
                    return;
                }
            }

            if ((m.Progress & MlT2) != 0)
            {
                m.NextActionTick = TickIndex + MsTicks(ProtoFrenzyRules.TimeMaxMs); // T2: Init_Camera every pass
                if (FzFind(NabelObjectiveKind.ProtoFzCatch, room, -1) == null)
                {
                    m.Progress &= ~MlT2;
                    m.Progress |= MlT3;
                    m.Required = -1;
                }
            } // B2: T2 off, T3 on
            if ((m.Progress & MlT3) != 0)
            {
                float b = m.Required;
                bool fire = FzCtBase(ref b, MsTicks(ProtoFrenzyRules.CatchCheckMs));
                m.Required = (int)b; // T3 [CHECK TIME] 200
                if (fire && TickIndex >= m.NextActionTick)
                {
                    bool made = false;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!FzIn(p, room, false))
                        {
                            continue;
                        }

                        var f = FzFind(NabelObjectiveKind.ProtoFzCatch, room, p.Id);

                        if (f != null && (f.Progress & 1) != 0)
                        {
                            continue; // NOT HAVE FOLLOWING OBJECT
                        }

                        var c = FzSpawn(NabelObjectiveKind.ProtoFzCatch, room, p.Position, p.Id);
                        c.Progress = 1;
                        c.Variant = 100;
                        float pz = p.JumpHeight * ProtoSlashRules.HeightPx;
                        c.StartHeight = ProtoFrenzyRules.CatchZ;
                        c.ArcHeight = ProtoFrenzyRules.CatchZ - pz; // POS 0 0 60, FOLLOWING TARGET 1 1 1, ARG 100
                        Emit("ProtoFzCatchTarget", p.Position, room, p.Id);
                        made = true;
                    }

                    if (made)
                    {
                        m.Progress &= ~MlT3;
                        m.Progress |= MlT2 | MlT5;
                        m.MaxHp = -1;
                    }
                }
            } // B3: T3 off, T2 on, T5 on
            if ((m.Progress & MlT4) != 0)
            {
                float b = m.Hp;
                bool fire = FzCtBase(ref b, MsTicks(100));
                m.Hp = b; // T4 [CHECK TIME] 100: no player -> DESTROY
                if (fire && FzFirst(room, false) == null)
                {
                    m.Active = false;
                    return;
                }
            }

            if ((m.Progress & MlT5) != 0)
            {
                float b = m.MaxHp;
                bool fire = FzCtxBase(ref b, MsTicks(100));
                m.MaxHp = b; // T5 [CHECK TIME EX] 100 [IMMEDIATE]
                if (fire && FzCatchClosing(room))
                {
                    m.Progress &= ~MlT5;
                    m.Progress |= MlT6;
                }
            } // B5: T5 off, T6 on (no Update_Success here -- DUMP 001050)
            if ((m.Progress & MlT6) != 0 && !FzCatchClosing(room))
            { // T6: the closing catchtarget is gone
                m.Progress &= ~(MlT6 | MlT1 | MlT2 | MlT3);

                if (m.Counter < ProtoFrenzyRules.ResetLimit)
                {
                    m.Counter++;
                    FzSet(m, 2);
                } // Update_Success + B6 Manager_Reset
                else
                {
                    FzSet(m, 3);
                }

                if (!m.Active)
                {
                    return;
                }
            } // B10 Manager_End
            if (t7)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (FzIn(p, room, false) && FzFind(NabelObjectiveKind.ProtoFzSight, room, p.Id) == null)
                    {
                        FzSpawnSight(p);
                    }
                } // T7 CK B7
            }
        }

        bool FzCatchClosing(int room)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzCatch && o.RoomId == room && o.State == 1)
                {
                    return true;
                }
            }

            return false;
        }

        void FzSpawnSight(PlayerState p)
        {
            var s = FzSpawn(NabelObjectiveKind.ProtoFzSight, p.RoomId, p.Position, p.Id);
            s.Direction = p.Facing < 0 ? -1 : 1;
        }

        void FzManagerOnSet(NabelObjective m)
        {
            int room = m.RoomId;

            if (m.State == 2)
            { // Manager_Reset ON SET ACTION T0 / T2 / T4 / T5 / T6
                if (FzCount(NabelObjectiveKind.ProtoFzUserStack, room, 0) > 0)
                { // active userstacks -> B0 on every player
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!FzIn(p, room, false))
                        {
                            continue;
                        }

                        m.Direction |= 1 << p.Id;
                        m.SlashReadyTick = TickIndex + MsTicks(ProtoFrenzyRules.ResetGrabMs);
                        FzGrab(p, 0); // BEGIN GRAB 800 USE ORI POS DELAYED DIE
                        p.Position = EldirMap(ProtoFrenzyRules.CentreX, ProtoFrenzyRules.CentreY);
                    } // TELEPORT [MOVE TARGET] (+ warning, flash, glitch)
                    m.Progress |= MrT1 | MrT3;
                    m.ArcHeight = -1;
                }
                else
                {
                    m.Active = false; // B1 (a grab of the destroyed grabber ends at once) + ME B2 DESTROY
                }

                FzDestroy(NabelObjectiveKind.ProtoFzCatch, room);
                FzDestroy(NabelObjectiveKind.ProtoFzSight, room); // T2 / T4
                m.Progress &= ~MlT0; // T5 SET TRIGGER ENABLE EX CUSTOM 0 INDEX 0 RESET (Manager_Loop T0's LIMIT)
                var c = FzFind(NabelObjectiveKind.ProtoFzCreater, room, -1);

                if (c != null)
                {
                    FzSet(c, 3); // T6 creater SET CUSTOM ACTION 8 (Pattern_Stay)
                }
            }
            else if (m.State == 3)
            { // Manager_End ON SET ACTION T0 / T1 / T3
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzUserStack && o.RoomId == room && o.State == 0)
                    {
                        FzSet(o, 1);
                    }
                }

                FzDestroy(NabelObjectiveKind.ProtoFzCatch, room);
                FzDestroy(NabelObjectiveKind.ProtoFzSight, room);
            }
            else if (m.State == 1)
            {
                m.Required = -1;

                if ((m.Progress & MlT4) != 0)
                {
                    m.Hp = -1;
                }

                if ((m.Progress & MlT5) != 0)
                {
                    m.MaxHp = -1;
                }
            } // the action start resets the CHECK TIME bases
        }

        void FzManagerReset(NabelObjective m)
        {
            int room = m.RoomId;

            if ((m.Progress & MrT1) != 0)
            {
                float b = m.ArcHeight;
                bool fire = FzCtBase(ref b, MsTicks(100));
                m.ArcHeight = b; // T1 [CHECK TIME] 100: TimeCurrent >= TimeEnd (0)
                if (fire)
                {
                    m.Progress &= ~MrT1;
                    var c = FzFind(NabelObjectiveKind.ProtoFzCreater, room, -1);

                    if (c != null)
                    {
                        FzSet(c, 2);
                    }
                }
            } // B3 creater SET CUSTOM ACTION 7
            if ((m.Progress & MrT3) != 0)
            {
                m.Progress &= ~MrT3; // T3: Chase / Stay nightmares -> CK B5 (T3 off + DESTROY them); none -> B10 (T3 off)
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzNightmare && o.RoomId == room && o.State <= 2)
                    {
                        o.Active = false;
                    }
                }
            }
        }

        // ---- frenzy_stayobject_creater (109129148)
        void FzCreater(NabelObjective c)
        {
            if (TickIndex <= c.StateStartTick)
            {
                return;
            }

            int room = c.RoomId;

            if (c.State == 0)
            { // Creater_Dummy f0: Init_Pattern -> B_k: TELEPORT centre + SET CUSTOM ACTION
                if (FzFrame(c, 0))
                {
                    int k; // randomSelectExcept(0..9, Pattern_Num_Prev): Prev 0..9 -> one of the other nine; Prev 10 (the first) -> one of ten
                    if (c.Counter >= 0 && c.Counter <= 9)
                    {
                        k = FzRs(9);

                        if (k >= c.Counter)
                        {
                            k++;
                        }
                    }
                    else
                    {
                        k = FzRs(10);
                    }

                    c.Variant = k;
                    c.Counter = k;
                    c.Position = EldirMap(ProtoFrenzyRules.CentreX, ProtoFrenzyRules.CentreY);
                    FzSet(c, 1);
                }

                return;
            }

            if (c.State == 1)
            {
                if ((c.Progress & 1) != 0)
                {
                    c.Progress &= ~1; // T1 -> B1: 4 nightmares, T2 / T3 on
                    int k = c.Variant;

                    for (int i = 0; i < 4; i++)
                    {
                        var n = FzSpawn(
                            NabelObjectiveKind.ProtoFzNightmare,
                            room,
                            EldirMap(ProtoFrenzyRules.PatternX[k][i], ProtoFrenzyRules.PatternY[k][i]),
                            -1);
                        n.MaxHp = ProtoFrenzyRules.Speed(k, c.Required, i);
                        n.Required = ProtoFrenzyRules.FootPrintStart;
                        n.OwnerId = -1;
                        n.SlashReadyTick = 0;
                    }

                    c.Progress |= 2;
                    Emit("ProtoFzPattern", c.Position, room * 10 + k, -1);
                }

                if ((c.Progress & 2) != 0)
                {
                    var m = FzFind(NabelObjectiveKind.ProtoFzManager, room, -1);

                    if (m != null && m.State == 2)
                    {
                        c.Progress &= ~2;
                        FzSet(m, 1);
                    }
                } // T2: manager in Reset -> SET CUSTOM ACTION 0
                if (FzCtx(c, 100) && FzAttackIn(room))
                {
                    FzSet(c, 3); // T4 [CHECK TIME EX] 100 [IMMEDIATE] (T3 has no DO BEHAVIOR)
                }

                return;
            }

            if (c.State == 2)
            {
                if (FzCtx(c, 100))
                {
                    FzSet(c, 0);
                }

                return;
            } // Pattern_Restart: SET STAND ACTION
            if (c.State == 3 && FzCtx(c, 100))
            {
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzNightmare && o.RoomId == room && o.State <= 2)
                    {
                        o.Active = false;
                    }
                } // Pattern_Stay
            }
        }

        bool FzAttackIn(int room)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzNightmare && o.RoomId == room && o.State == 3)
                {
                    return true;
                }
            }

            return false;
        }

        void FzCreaterOnSet(NabelObjective c)
        {
            if (c.State == 1)
            {
                int k = c.Variant;
                int f = ProtoFrenzyRules.FastPicks(k);
                c.Required = f > 0 ? FzRs(f) : 0;
                c.Progress |= 1;
            } // Init (Frenzy_Num 4, Speed_Random_Num) -> T1 on
        }

        // ---- frenzy_stayobject (109129127), the nightmare
        void FzNightmare(NabelObjective n)
        {
            if (TickIndex <= n.StateStartTick)
            {
                return;
            }

            int room = n.RoomId;

            // the move first (ENGINE-Q6-GEOM 4: movement, then the action ctx): MOVE TO TARGET velocity (px / s, float) / Attack_0's interpolation
            if (n.State == 3)
            {
                int u = FzU(n);

                if ((n.Progress & 4) != 0 && u > ProtoFrenzyRules.AttackDashFromMs * 3)
                {
                    double t = Math.Min(
                        1.0,
                        (u - ProtoFrenzyRules.AttackDashFromMs * 3) / (double)((ProtoFrenzyRules.AttackDashToMs - ProtoFrenzyRules.AttackDashFromMs) * 3));
                    var from = EldirPx(n.Anchor);
                    var to = EldirPx(n.Destination);
                    double k = ProtoSlashRules.Curve(1, t);
                    n.Position = EldirMap((float)(from.x + (to.x - from.x) * k), (float)(from.y + (to.y - from.y) * k));
                }
            }
            else if (n.TrackingOffset.x != 0 || n.TrackingOffset.y != 0)
            {
                var q = EldirPx(n.Position);
                n.Position = EldirMap(q.x + n.TrackingOffset.x * FixedStep, q.y + n.TrackingOffset.y * FixedStep);
            }

            if (n.State == 0)
            {
                if ((n.Progress & 1) == 0)
                {
                    n.Progress |= 1;
                    n.Variant = FzRs(2);
                    FzSet(n, 1);
                }

                return;
            } // Frenzy_Start T0 [LIMIT] 1: Stay_Type rs(0,1) -> custom 3
            if (n.State == 1)
            { // Chase (bits: 2 T1, 4 T2, 8 T3, 16 T5)
                if ((n.Progress & 2) != 0)
                {
                    n.Progress &= ~2;
                    n.Hp = n.MaxHp;
                    n.Required = ProtoFrenzyRules.FootPrintStart;
                    n.Progress |= 4 | 8 | 16;
                } // T1 Init_Chase -> B1
                if ((n.Progress & 4) != 0 && FzCt(n, ProtoFrenzyRules.ChaseUpdateMs))
                { // T2 [CHECK TIME] 250: GET TARGET RANDOM 1, Update_Chase, CK MOVE TO TARGET ACTION XY SPEED
                    n.Hp *= ProtoFrenzyRules.SpeedUp;
                    n.Required = Math.Max(
                        ProtoFrenzyRules.FootPrintMin,
                        Math.Min(ProtoFrenzyRules.FootPrintStart, n.Required - ProtoFrenzyRules.FootPrintStep));
                    var t = FzRandomPlayer(room);

                    if (t != null)
                    {
                        var a = EldirPx(n.Position);
                        var b = EldirPx(t.Position);
                        double ang = Math.Atan2(b.y - a.y, b.x - a.x);
                        n.TrackingOffset = new Vector2(
                            (float)(Math.Cos(ang) * n.Hp),
                            (float)(Math.Sin(ang) * n.Hp * ProtoFrenzyRules.SpeedYRate));
                    }
                }

                if ((n.Progress & 8) != 0)
                {
                    var q = EldirPx(n.Position); // T3 [DISTANCE] <= 60 -> B3: T2 T3 off, SET SPEED 0 0, Attack_0
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (FzIn(p, room, false) && EldirSprayRules.Distance(q, EldirPx(p.Position)) <= ProtoFrenzyRules.TouchDistance)
                        {
                            n.Progress &= ~(4 | 8);
                            n.TrackingOffset = Vector2.zero;
                            FzSet(n, 3);
                            break;
                        }
                    }
                }

                if (n.State != 1)
                {
                    return; // (the rest of Chase's pass: T4 face / T5 footprints / T6 / T7 -- harmless after Attack_0, skipped)
                }

                if (FzCt(n, 100))
                {
                    FzFace(n, FzFirst(room, false)); // T4 [CHECK TIME] 100 SET DIRECTION TO CHECKUP
                }

                if ((n.Progress & 16) != 0 && FzCt(n, 100))
                {
                    n.Counter += 100;

                    if (n.Counter >= n.Required)
                    {
                        n.Counter = 0;
                    }
                } // T5 footprints (Update_Time, Reset + ScanFootPrint_00)
                if (FzCt(n, 500) && FzCount(NabelObjectiveKind.ProtoFzManager, room, -1) < 1)
                {
                    n.Active = false;
                    return;
                } // T6
                if (FzCtx(n, 100) && FzCatchClosing(room))
                {
                    n.Progress &= ~(4 | 8);
                    n.TrackingOffset = Vector2.zero;
                } // T7: stop when the circle closes
                return;
            }

            if (n.State == 2)
            { // Stay (bits: 32 T1 far, 64 T2 near)
                if ((n.Progress & 32) != 0 && !FzNear(n))
                {
                    n.Progress &= ~32;
                    n.Progress |= 64;
                    n.NextActionTick = n.Variant == 0 ? 4 + FzRs(3) : 7 + FzRs(3);
                } // T1 -> B3 + rs(4,5,6) / rs(7,8,9)
                if ((n.Progress & 64) != 0 && FzNear(n))
                {
                    n.Progress &= ~64;
                    n.Progress |= 32;
                    n.NextActionTick = 10;
                } // T2 -> B10 Frenzy_Stay_0
                if (FzCt(n, 100))
                {
                    FzFace(n, FzFirst(room, false)); // T3
                }

                if (FzCt(n, 500) && FzCount(NabelObjectiveKind.ProtoFzManager, room, -1) < 1)
                {
                    n.Active = false; // T4
                }

                return;
            }

            if (n.State == 3)
            { // Attack_0 (ANI f0 0, f1 500, f2 580, f3 660, f4 740, f5 1140, f6 1220, f7 1300)
                if (FzFrame(n, 0))
                {
                    var t = FzClosest(n, false); // T0 f0: GET TARGET 1 DISTANCE LOW, SAVE TARGET 0 -> CK B0
                    if (t != null)
                    {
                        n.OwnerId = t.Id;
                        FzFace(n, t);
                        n.SlashReadyTick = TickIndex + MsTicks(ProtoFrenzyRules.AttackGrabMs);
                        FzGrab(t, 1);
                        Emit("ProtoFzAttack", n.Position, room, t.Id);
                    }
                    else
                    {
                        Emit("ProtoFzAttack", n.Position, room, -1);
                    }
                }

                if (FzFrame(n, ProtoFrenzyRules.AttackDashFromMs))
                {
                    var t = ProtoNsPlayerById(n.OwnerId); // T2 f1: LOAD TARGET 0 -> [FRAME] 1 3 OFFSET 60 ACCEL USE MY DIRECTION BASE ZPOS ZERO
                    if (t != null)
                    {
                        var b = EldirPx(t.Position);
                        n.Anchor = n.Position;
                        n.Destination = EldirMap(b.x + (n.Direction > 0 ? ProtoFrenzyRules.DashOffset : -ProtoFrenzyRules.DashOffset), b.y);
                        n.Progress |= 4;
                    }
                }

                if (FzFrame(n, ProtoFrenzyRules.AttackHitMs))
                {
                    var t = ProtoNsPlayerById(n.OwnerId); // T3 f2: CK B4 APPEND HIT (slash.atk) + frenzy_hitstack following him
                    if (t != null && !t.Departed)
                    {
                        if (FzCanTouch(t, room))
                        {
                            FzHit(t, ProtoFrenzyRules.SlashBonus, ProtoFzSlashHit, room);
                        }

                        FzSpawn(NabelObjectiveKind.ProtoFzHitStack, t.RoomId, t.Position, t.Id);
                        ProtoFzStrikes++;
                    }
                }

                if (FzFrame(n, ProtoFrenzyRules.AttackEndMs))
                {
                    n.Active = false;
                    return;
                } // T4 f7 DESTROY (T6 targetcamera return)
                return;
            }

            if (n.State == 4 || n.State == 5)
            { // Attack_Fail / Catch (Dummy_Fail.ani f0 0, f1 400)
                if (n.State == 5 && FzFrame(n, 0))
                {
                    ProtoFzCount--;
                    ProtoFzCaught++;
                    Emit("ProtoFzCaught", n.Position, ProtoFzCount, -1);
                } // Update_Frenzy c:Frenzy_Count - 1
                if (FzFrame(n, ProtoFrenzyRules.FailEndMs))
                {
                    n.Active = false;
                }
            }
        }

        bool FzNear(NabelObjective n)
        {
            var q = EldirPx(n.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (FzIn(p, n.RoomId, false) && EldirSprayRules.Distance(q, EldirPx(p.Position)) <= ProtoFrenzyRules.StayNear)
                {
                    return true;
                }
            }

            return false;
        }

        PlayerState FzRandomPlayer(int room)
        {
            int c = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (FzIn(Players[i], room, false))
                {
                    c++;
                }
            }

            if (c == 0)
            {
                return null;
            }

            int k = FzRs(c);

            for (int i = 0; i < Players.Count; i++)
            {
                if (FzIn(Players[i], room, false) && k-- == 0)
                {
                    return Players[i];
                }
            }

            return null;
        }

        void FzNightmareOnSet(NabelObjective n)
        {
            int room = n.RoomId;

            if (n.State == 1)
            {
                n.Progress |= 2;
                n.NextActionTick = 0;
            } // Chase ON SET ACTION: Loop_Effect off, T1 on
            else if (n.State == 2)
            {
                n.TrackingOffset = Vector2.zero;
                n.Progress &= ~(32 | 64);
                n.Progress |= FzNear(n) ? 64 : 32;
            } // Stay ON SET ACTION: B0 + B1 / B2
            else if (n.State == 3)
            { // Attack_0 ON SET ACTION T5: the other nightmares -> Attack_Fail; T8: catchtarget DESTROY
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o != n && o.Active && o.Kind == NabelObjectiveKind.ProtoFzNightmare && o.RoomId == room)
                    {
                        FzSet(o, 4);
                    }
                }

                FzDestroy(NabelObjectiveKind.ProtoFzCatch, room);
                n.Progress &= ~4;
            }
            else if (n.State == 4 || n.State == 5)
            {
                n.TrackingOffset = Vector2.zero;
                n.NextActionTick = 0;
            }
        }

        // ---- frenzy_usersight (109130037)
        void FzSight(NabelObjective s)
        {
            var p = ProtoNsPlayerById(s.OwnerId);

            if (p != null && p.RoomId == s.RoomId)
            {
                s.Position = p.Position;
                s.Direction = p.Facing < 0 ? -1 : 1;
            } // FOLLOWING TARGET 1 1 0 + FLIP 1 (every tick)
            if (TickIndex <= s.StateStartTick)
            {
                return;
            }

            if (FzCt(s, 100) && (p == null || p.Departed || p.RoomId != s.RoomId))
            {
                s.Active = false;
                return;
            } // T3 / T7: no move parent here, map changed
            if (!FzCtx(s, 100))
            {
                return; // T0 / T1 [CHECK TIME EX] 100 [IMMEDIATE]
            }

            var c = EldirPx(s.Position);
            int cx = (int)c.x, cy = (int)c.y;
            bool right = s.Direction > 0;

            for (int k = 0; k < 2; k++)
            {
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var n = EldirObjects[i];

                    if (!n.Active || n.Kind != NabelObjectiveKind.ProtoFzNightmare || n.RoomId != s.RoomId)
                    {
                        continue;
                    }

                    var q = EldirPx(n.Position);
                    bool inArc = ProtoFrenzyRules.InArc(
                        cx,
                        cy,
                        right,
                        (int)q.x,
                        (int)q.y,
                        ProtoFrenzyRules.SightDiameter,
                        ProtoFrenzyRules.SightArc);

                    if (k == 0 && n.State == 1 && inArc)
                    {
                        FzSet(n, 2);
                    }
                    else if (k == 1 && n.State == 2 && !inArc)
                    {
                        FzSet(n, 1);
                    }
                }
            }
        }

        // ---- frenzy_catchtarget (109129147)
        void FzCatch(NabelObjective c)
        {
            var p = ProtoNsPlayerById(c.OwnerId);

            if ((c.Progress & 1) != 0 && p != null && p.RoomId == c.RoomId)
            {
                c.Position = p.Position;
                c.StartHeight = p.JumpHeight * ProtoSlashRules.HeightPx + c.ArcHeight;
            } // FOLLOWING TARGET 1 1 1
            if (TickIndex <= c.StateStartTick)
            {
                return;
            }

            int a = TickIndex - c.StateStartTick - 1;

            if (c.State == 0)
            {
                if (c.RoomId == BossRoom && FzCt(c, 100))
                {
                    c.Active = false;
                    return;
                } // T4 in (2,1) -> DESTROY
                if ((c.Progress & 1) != 0 && a * 50 > ProtoFrenzyRules.CatchChaseMs * 3)
                {
                    c.Progress &= ~1; // T1 > 2860: REMOVE MOVE PARENT
                }

                if (a * 50 > ProtoFrenzyRules.CatchWarningMs * 3)
                {
                    FzSet(c, 1); // T2 > 4000: Catch_Attack
                }

                return;
            }

            if (FzFrame(c, 0))
            { // Catch_Attack f0: T2 players (WHICH ENEMY, IS DAMAGE ENABLE 1) / T3 nightmares, CHECK CIRCLE INTERSECTION TO DAMAGEBOX
                var o = EldirPx(c.Position);
                float cx = o.x, cy = o.y - c.StartHeight, r = ProtoFrenzyRules.CatchRadius * c.Variant * .01f;

                if (fzBoxes == null)
                {
                    fzBoxes = new RaidDamageBoxes.Box[8];
                }

                int hit = 0, caught = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    var t = Players[i];

                    if (!FzCanTouch(t, c.RoomId))
                    {
                        continue;
                    }

                    var q = EldirPx(t.Position);
                    float pz = t.JumpHeight * ProtoSlashRules.HeightPx;
                    int nb = PlayerDamageBoxes(t, fzBoxes);

                    for (int k = 0; k < nb; k++)
                    {
                        var b = fzBoxes[k];
                        float l = q.x + b.X, top = q.y - pz - b.Z - b.H, bot = q.y - pz - b.Z;

                        if (ProtoFrenzyRules.CircleHitsRect(cx, cy, r, l, top, l + b.W, bot))
                        {
                            FzHit(t, ProtoFrenzyRules.CatchBonus, ProtoFzCatchHit, c.RoomId);
                            hit++;
                            break;
                        }
                    }
                }

                var bx = ProtoFrenzyRules.NightmareBox;

                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var n = EldirObjects[i];

                    if (!n.Active || n.Kind != NabelObjectiveKind.ProtoFzNightmare || n.RoomId != c.RoomId)
                    {
                        continue;
                    }

                    var q = EldirPx(n.Position);
                    float l = n.Direction < 0 ? q.x - bx[0] - bx[3] : q.x + bx[0];

                    if (ProtoFrenzyRules.CircleHitsRect(
                        cx,
                        cy,
                        r,
                        l,
                        q.y - n.StartHeight - bx[2] - bx[5],
                        l + bx[3],
                        q.y - n.StartHeight - bx[2]))
                    {
                        FzSet(n, 5);
                        caught++;
                    }
                }

                c.Counter = caught;
                c.Required = hit;
                Emit("ProtoFzCatchClose", c.Position, caught, c.OwnerId >= 0 && c.OwnerId < Players.Count ? c.OwnerId : -1);
            }

            if (FzFrame(c, ProtoFrenzyRules.CatchEndMs))
            {
                c.Active = false; // f2 DESTROY
            }
        }
        [ThreadStatic] static RaidDamageBoxes.Box[] fzBoxes;

        // ---- frenzy_userstack (109129145)
        void FzUserStack(NabelObjective u)
        {
            var p = ProtoNsPlayerById(u.OwnerId);

            if (p != null && !p.Departed)
            {
                u.Position = p.Position;
                u.RoomId = p.RoomId;
            } // SET MOVE PARENT WITH AXIS / follow move map 1
            if (TickIndex <= u.StateStartTick)
            {
                return;
            }

            if (u.State == 0)
            { // User_Stack_Basic (bits: 1 T0 used)
                if ((u.Progress & 1) == 0)
                {
                    if (p != null && p.RoomId == u.RoomId)
                    {
                        u.Progress |= 1;
                        u.Required = ProtoFrenzyRules.LastX[Math.Max(0, Math.Min(3, p.Id))];
                        FzSkills(p, false);
                    }
                    else
                    {
                        return;
                    }
                } // T0 -> CK B0
                if (FzCtx(u, 100))
                {
                    var h = FzFind(
                        NabelObjectiveKind.ProtoFzHitStack,
                        -1,
                        u.OwnerId); // T1 [CHECK TIME EX] 100 [IMMEDIATE]: a hitstack with the same move parent
                    if (h != null)
                    {
                        u.Counter++;

                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active && o.Kind == NabelObjectiveKind.ProtoFzHitStack && o.OwnerId == u.OwnerId)
                            {
                                o.Active = false;
                            }
                        }

                        Emit("ProtoFzStack", u.Position, u.Counter, p != null ? p.Id : -1);
                    }
                } // Stack_Update, CK B2 DESTROY, Hit_Stack.ani, APPEND HIT (no attack info: event only, see header)
                if (u.Counter >= ProtoFrenzyRules.StackMax)
                {
                    FzRoomEnd(u, p, 0);
                    return;
                } // T2 -> User_Grab
                if (FzCt(u, 100) && (p == null || p.Hp <= 0))
                {
                    FzRoomEnd(u, p, 1);
                    return;
                } // T5 HP <= 0 (INCLUDE DEAD) -> User_Grab
                return;
            }

            if (u.State == 1)
            { // User_Grab (bits: 2 T0 used -- never reset by an action start)
                if ((u.Progress & 2) == 0 && p != null && p.RoomId == u.RoomId)
                {
                    u.Progress |= 2; // T0 [LIMIT] 1 -> CK B0 + ME B1
                    p.Position = EldirMap(ProtoFrenzyRules.CentreX, ProtoFrenzyRules.CentreY);
                    u.Position = p.Position; // TELEPORT MAP centre
                    u.Direction = 1;
                    u.SlashReadyTick = TickIndex + MsTicks(ProtoFrenzyRules.UserGrabMs);
                    FzGrab(p, 2); // BEGIN GRAB 60000 USE ORI POS (+ ArcSphere)
                    FzSpawn(NabelObjectiveKind.ProtoFzManagerGrab, u.RoomId, u.Position, -1);
                } // frenzy_manager_grab
                if (FzCt(u, 1000) && !(ProtoNsGroup == ProtoFzGroup && ProtoNsAction != ProtoNsOff))
                {
                    u.Active = false; // T5 the boss is not in attacks 62..67 -> DESTROY
                }

                return;
            }

            if (u.State == 2)
            { // User_Grab_Last (bits: 4 T0 used, 8 T1 on)
                if ((u.Progress & 4) == 0 && p != null && !p.Departed && p.RoomId == u.RoomId)
                {
                    u.Progress |= 4; // T0 [LIMIT] 1 (INCLUDE DEAD) -> CK B0: skills on, MOVE MAP (2,1) Last_X Last_Y
                    FzSkills(p, true);
                    FzMoveMap(p, BossRoom);
                    p.Position = EldirMap(u.Required, ProtoFrenzyRules.CentreY);
                    u.Position = p.Position;
                    u.Progress |= 8;
                }

                if ((u.Progress & 8) != 0 && p != null && p.RoomId == BossRoom)
                {
                    u.Progress &= ~8; // T1 in (2,1) -> ME B1 (T0 T1 off, custom 0) + CK B2 TELEPORT (Last_X, Last_Y)
                    FzSet(u, 1);
                    p.Position = EldirMap(u.Required, ProtoFrenzyRules.CentreY);
                    u.Position = p.Position;
                    Emit("ProtoFzReturn", p.Position, Math.Max(0, Math.Min(3, p.Id)), p.Id);
                }
            }
        }

        void FzRoomEnd(NabelObjective u, PlayerState p, int why)
        {
            Emit("ProtoFzRoomEnd", u.Position, why, p != null && !p.Departed ? p.Id : -1);
            FzSet(u, 1);
        }

        // ---- frenzy_manager_grab (109130394) / frenzy_stayobject_grab (109130395): the finished room's decoration
        void FzManagerGrab(NabelObjective g)
        {
            if (TickIndex <= g.StateStartTick)
            {
                return;
            }

            float cx = ProtoFrenzyRules.CentreX, cy = ProtoFrenzyRules.CentreY;

            if ((g.Progress & 1) == 0)
            {
                g.Progress |= 1;
                g.Position = EldirMap(ProtoFrenzyRules.ManagerX, ProtoFrenzyRules.ManagerY); // T0 [LIMIT] 1 -> B0
                FzStay(g, EldirRrF((int)cx - 280, (int)cx - 200), cy + 30);
                FzStay(g, EldirRrF((int)cx + 240, (int)cx + 380), cy - 30);
                FzStay(g, EldirRrF((int)cx - 340, (int)cx - 240), cy - 60);
                FzStay(g, EldirRrF((int)cx + 280, (int)cx + 380), cy + 70);
                FzStay(g, EldirRrF((int)cx - 100, (int)cx + 100), cy - 120);
            }

            int a = TickIndex - g.StateStartTick - 1, n = MsTicks(1000);

            if (a > 0 && a % n == 0 && g.Counter < 5)
            {
                g.Counter++; // T1 [CHECK TIME EX] 1000 [REPEAT] 5 -> rs(1, 2)
                if (FzRs(2) == 0)
                {
                    FzStay(
                        g,
                        EldirRrF((int)cx - 600, (int)cx - 350),
                        EldirRrF((int)ProtoFrenzyRules.MapEndUY, (int)ProtoFrenzyRules.MapEndDY));
                }
                else
                {
                    FzStay(
                        g,
                        EldirRrF((int)cx + 300, (int)cx + 600),
                        EldirRrF((int)ProtoFrenzyRules.MapEndUY, (int)ProtoFrenzyRules.MapEndDY));
                }
            }

            if (g.RoomId == BossRoom && FzCtx(g, 500))
            {
                g.Active = false; // T2 [LIMIT] 1 [CHECK TIME EX] 500 [IMMEDIATE] in (2,1) -> DESTROY
            }
        }

        void FzStay(NabelObjective g, float x, float y)
        {
            FzSpawn(NabelObjectiveKind.ProtoFzStayGrab, g.RoomId, EldirMap(x, y), -1);
        }

        void FzStayGrab(NabelObjective s)
        {
            if (TickIndex <= s.StateStartTick)
            {
                return;
            }

            if (s.State == 0)
            {
                s.Variant = FzRs(2);
                s.State = 1;
                s.StateStartTick = TickIndex; // Frenzy_Start_Grab [LIMIT] 1 -> custom 0; ON SET ACTION: pose, face a player
                s.NextActionTick = (s.Variant == 0 ? 1 : 4) + FzRs(3);
                FzFace(s, FzFirst(s.RoomId, false));
                return;
            }

            if (FzCt(s, 500) && FzCount(NabelObjectiveKind.ProtoFzManagerGrab, s.RoomId, -1) < 1)
            {
                s.Active = false;
                return;
            }

            if (s.RoomId == BossRoom && FzCtx(s, 500))
            {
                s.Active = false;
            }
        }
    }
}
