#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v205 (2026-11-16): the prototype's (선각자 엘디르, Eldir phase 2) main pattern Tower_Calling "보안 시스템 구축" -- actions 72 Tower_Attack_Pre
    // .. 87 Tower_Attack_Last_2, 84 Tower_Attack_4_Parry, 105 Tower_Attack_Last_Groggy, the proc parts (T7-T13, T20, T21), the tower monster
    // theprototype_tower (109017265 in normal difficulty) with its AI and every tower_attack / tower passive of normal difficulty, and Map_Out
    // (custom action 5, proc T19). Server simulation only; it replaces the Dawn stand-in (mechanic kind 4) for Main_Pattern_Num 1
    // (RaidSimulation.ProtoAi.cs). Source: Research/prototype-ai-20261115/TOWER-CALLING-SPEC.md (+ the dumps it cites, re-read for every trigger
    // the 2026-11-16 main-pattern section), ENGINE-Q6-MAP / ENGINE-Q6-EFFECT / ENGINE-Q6-GEOM-20261116.md and the earlier ENGINE-Q* files.
    //
    // Runs inside the Normal_Slash state machine (RaidSimulation.ProtoNormalSlash.cs) as group 12 (ProtoTcGroup). Actions (ProtoNsAction) and the
    // clock / hit-zone SourceAction = 140 + action (ProtoTowerRules.SrcBase; 0..137 are taken by the other groups):
    //   0 Attack_On (shared, 440)   1 _0 (73, f15 2360)          2 _1 (74, > 4000)            3 _2 (75, f18 3120)          4 _2_Loop (76, no end)
    //   5 Attack_Off (shared, 980)  6 _2_0 (77, f30 7100)        7 _2_1 (78, f40 7200)        8 _2_2 (79, f34 7100)        9 _3_0 (80, f21 8610)
    //   10 _3_1 (81, f44 7760)      11 _3_2 (82, f45 7800)       12 _4 (83, f23 8620)         13 _4_Parry (84, f8 1620)    14 Last_0 (85, f20 3020)
    //   15 Last_1 (86, > 1000)      16 Last_2 (87, f45 4650)     17 Last_Groggy (105, f22 16880)   18 Map_Out (etc 5, ANI end 6200)
    //   SourceAction: 140 Attack_On, 141..144, 145 Attack_Off (of this group), 146..158.
    //
    // Rooms (eldirh_1.dgn 4 x 3, boss (2,1); script grid = dgn grid, ENGINE-Q6-MAP 1): project room = y x 3 + (x - 1) (row-major 0 1 2 / 3 4 5 /
    //   6 7 8, BossRoom 4): towers (1,0) (3,0) (1,2) (3,2) = rooms 0 / 2 / 6 / 8, send rooms seat 0 / 1 / 2 / 3 = (2,0) (1,1) (2,2) (3,1) = rooms
    //   1 / 3 / 7 / 5. Out-of-grid CREATE OTHER MAP (des_boom (-1,0) / (x,-1) ...) is skipped (engine); the x = 0 column (no project room; only
    //   (0,1) = Eldir phase 1 exists, (0,0) / (0,2) have no map -- unconfirmed) is skipped too (des_boom T3 would destroy itself there anyway).
    // Doors ([GATE ENABLE], engine: per room and direction, default open; closing = cannot walk through -- the blocking path itself partly
    //   unconfirmed): the boss room is closed in all four directions for the whole phase (proc B0 / B16); each towerattack_manager opens its room
    //   (B0-B4: (1,1) RIGHT off, (2,0) DOWN off, (2,2) UP off, (3,1) LEFT off, corners all on) and closes all four at TowerAttack_Close (Last_0 ON
    //   SET). The project's room travel (RaidSimulation.Rooms.cs UpdateRoomTravel) asks CanNabelTravel: while a manager exists the departure
    //   room's door in that direction decides (ProtoTcDoorOpen); no manager = closed.
    // Monster: the tower is an EldirObjects entry (Kind ProtoTcTower) in its room with Hp / MaxHp. USER DECISION (2026-11-16): MaxHp = boss max
    //   HP x 110 / 7500 (theprototype_tower.mob [HP MAX] * 110 vs theprototype.mob * 7500). Player attacks hit it in RaidSimulation.cs UpdateZones
    //   (DamageProtoTowers: its ANI [DAMAGE BOX] -150 -75 0 300 150 250 in map px -- read from stay.ani / attack*.ani / incomming_core.ani f2-f7;
    //   attack_1/towerend_tower.ani, destroy and end have none = not hittable there). [HP LIMIT ON] 1 (engine: the HP floor is 1) -> proc T1
    //   (HP <= 1) -> Tower_Attack_Destroy.
    //
    // What runs (spec sections 1-8; numbers are the data's):
    //   Pre    Att_Mode_Enable 0 -> Attack_On (440) -> _0, else _0 at once (NS 0-3).
    //   _0     f0 Init_Penalty, faces the centre side, SET NEUTRALIZE LIMIT 1, [FRAME] 0 3 DEST (785, 270) ACCEL ZPOS ZERO; f5 z +30 UNIFORM to f8;
    //          f8 z +120 UNIFORM to f12; f13 (2180) start_teleporter (785, 340); f15 (2360) -> _1.
    //   _1     TARGET CASTING 4000 (red); [CHECK TIME] 4000 -> _2.
    //   _2     f0: teleporter custom 0 (Teleporter_Grab), z +30 ACCEL to f13, c:Tower_Num = 4, Timer_End = now + 45000, PROC T7 / T9 on,
    //          towerattack_manager_penalty in (2,1), 8 towerattack_managers (ARG 1 in the corners); f9 (700) targetobject -> Move, nontargets ->
    //          Move_Out; f16 (1960) land ([FRAME] 16 17 ACCEL ZPOS ZERO STOP MOVE UNABLE POS); f17 (2960) PROC T20 / T21 on; f18 (3120) Next = rs(5,6,7)
    //          -> _2_Loop.
    //   _2_Loop ON SET: boss-room players with seatIndex != c:Tower_TargetSeat -> nontarget (re-send); [CHECK TIME] 500 repeating: a living
    //          boss-room player -> SET GROUP ACTION Next.
    //   _2_0 / _2_1 / _2_2 / _3_0 / _3_1 / _3_2 / _4 / _4_Parry: spec 4-1 .. 4-8 (each trigger is commented at its line below).
    //   Last_0 ON SET / f0: managers Close, fail notice, last_teleporter for every player outside (2,1) (INCLUDE DEAD), towers DESTROY (or
    //          Tower_Num = 0 when none is left and it is > 0), cast paused grey, PROC 7 / 8 / 11 / 12 / 13 / 20 / 21 off, the T20 / T21 appendages
    //          deleted, boss-room passives on the T15 list destroyed; f8 DEST (785, 340); f12 z +10; f15 (2460) towerattack_lastboom, z +200; f20 -> Last_1.
    //   Last_1 ON SET forced MOVE MAP (2,1) (785, 340) of every player outside (INCLUDE DEAD); [CHECK TIME] 1000 -> Last_2.
    //   Last_2 ON SET the same MOVE MAP; f0 Main_Pattern_Num -> the other one (randomSelectExcept), z +15; f4 land; f6 (1180) cast cancel + NUMBERSET
    //          end; f18 (2140) c:Tower_Num <= 0 -> Last_Groggy; f45 (4650) NEUTRALIZE LIMIT 0, PROC 5 on (45 s), Attack_Off.
    //   Last_Groggy f13 (680) TARGET CASTING 15000 (green) + APPENDAGE 15000 DAMAGE REDUCE RATE clamp(-75 + c:Tower_Attack_Penalty_Damage, -75, 0)
    //          -> the project's vulnerable window with the v192e reading rate % = 100 - RATE (175 % without a penalty, 145 / 115 / 100 with 1 / 2 /
    //          3 penalties) -- ENGINE FORMULA OF RATE UNCONFIRMED (SD E3 / ENGINE-Q5 1-2); f22 (16880) NEUTRALIZE LIMIT 0, PROC 5 on, Attack_Off.
    //   proc   T7 ([CHECK TIME] 500) towers > 0 -> T8; T8 ([CHECK TIME] 100) towers < 1 -> Tower_Num = 0; T9 (at once) -> B12: TARGET CASTING 45000
    //          (red, NEXT BEHAVIOR -1) + NUMBERSET clamp(Tower_Num, 0, 8), T10 / T12 on; T10 Tower_Num <= 0 -> cast paused grey, T11 on; T11
    //          ([CHECK TIME] 100) boss in attack 76 (_2_Loop) -> Last_0; T12 (every pass) now >= Timer_End -> T11 + T13 on; T13 towers -> Tower_End;
    //          T20 (once) exactly one living player in (2,1) -> APPENDAGE 50000 EQUIPMENT PHYSICAL / MAGICAL ATTACK RATE 30 (read as +30 %, the
    //          spec's reading -- applied to that player's attack zones, ProtoTcAttackRate); T21 (once) each living player outside (2,1) ->
    //          APPENDAGE 50000 X / Y AXIS MOVE SPEED RATE 75 / 50 (kept as synced state only, NOT applied: the meaning / sign of RATE 75 / 50 is not
    //          stated by the spec or the engine notes, and a server-only speed change would fight the client's movement prediction).
    //   penalty (towerattack_manager_penalty, (2,1)) every [CHECK TIME] 100: a boss-room player (INCLUDE DEAD) with getPlayerDieState(seat) 2
    //          (dead) or 3 -> Penalty_On: c:Tower_Attack_Penalty_Damage = clamp(+30, 0, 75); next pass TARGET CASTING 7000 (NEXT BEHAVIOR 3); [ON
    //          REBIRTH] -> cancel + stand; the cast end -> the boss SET ATTACK ACTION 85 (Last_0 at once); boss in 85 / 86 / 87 -> cancel + DESTROY.
    //   tower  (theprototype_tower) proc T0 (first pass): HP LIMIT 1, T1 on, custom 0 Incomming; T3 Destory_ID by grid; T1 HP <= 1 -> Destroy.
    //          Incomming f7 (1490) -> stand. AI (Action.lua, think 500): a living player in the room (isTargetAttackArea 3000 = the room) ->
    //          getrandomIsPercent(50) ? attack 0 (if off cooltime) : attack 3 (if off cooltime); cooltimes 2000 / 4000 (init / after an attack).
    //          Attack 0: f0 Attack_0_Num = 0, f7 (700) -> attack 1; attack 1: f0 Num + 1, f5 (1900) ringwave, f10 (2400) Num >= 3 -> attack 2 else
    //          attack 1 again; attack 2 f9 (1800) -> Att_Wait. Attack 3: f0 / f4 Attack_1_Num = 0, f5 (660) -> attack 4; attack 4 [CHECK TIME EX] 250
    //          [IMMEDIATE]: Num + 1, pulse_bullet POS rr(-60,60) 0 200 ARG rr(-300,300) rr(-120,120) rr(80,120) 2000; Num >= 20 -> attack 5; attack 5
    //          f4 (720) -> Att_Wait. Att_Wait [CHECK TIME] 3000 -> stand. Destroy first pass: c:Tower_Num <= 1 -> Num - 1 + DESTROY at once (no
    //          blast), else Num - 1 and T0 on: [CHECK TIME] 100 -> des_boom in TARGET 0 0 / -1 0 / 1 0 / 0 -1 / 0 1; f65 (6570) DESTROY. Tower_End
    //          (proc T13): icon off, proc T1 off (stays until Last_0).
    //   ringwave TARGET EXTEND CIRCLE (engine-confirmed): radius r = int lerp(150, 1500, t / 2000), hit when r - 66 < d <= r (d = the 0.29 depth
    //          distance), target z < 5, once per target, target list copied at ON SET ([WHICH ENEMY] = living players of the room); ring_wave.atk 40
    //          (the shock appendage is not modelled -- no status effects in the project); f1 (2050) DESTROY.
    //   des_boom T2 (first pass) in (2,1) -> DESTROY; else warning 5000 -> Des_Boom: [CHECK TIME EX] 200 [REPEAT] 4 [IMMEDIATE] every enemy of the
    //          room -> des_boom.atk 500 (0 / 200 / 400 / 600); T5 (first pass) the room's tower RESTORE HP -51 % 500 0; > 1200 DESTROY.
    //   RESTORE HP v % a b (engine-confirmed): max HP x v / 100 spread linearly over a ms (0 = at once), never below the HP LIMIT 1 (ProtoTcRestore).
    //   start_teleporter ON SET: [SUPER DAMAGE] on every boss-room player (direction / speed unit unconfirmed -> event only, no push) + [DISTANCE]
    //          <= 400 -> start_boom.atk 300. Teleporter_Grab ON SET: the closest player at [DISTANCE] <= 100 -> c:Tower_TargetSeat = his seat,
    //          tower_targetobject on him; none -> next pass the closest player with HP > 0; then (T3) a tower_nontargetobject on every boss-room
    //          player whose seat != Tower_TargetSeat, DESTROY.
    //   GRAB (ENGINE-Q6-EFFECT 1, engine-confirmed): released when the grabber's action changes (no USE NEXT ACTION), the grabber is destroyed,
    //          MAXTIME passes or (without DELAYED DIE) the target dies. So the targetobject holds its player only during Grab_In (until the boss's
    //          f9 sets Move -- the remaining player is NOT carried to the centre), the nontarget during Grab (350 ms, or until f9), last_teleporter
    //          during Grab_Last (350 ms). A held player: StunTime every tick (no move / jump / dash / skill / attack -- engine state 9), stays where
    //          he is (the grab places him at the grabber + its current ANI attack-shape offset; Dummy.ani has no shape -> the initial offset is
    //          unconfirmed -> 0). ProtoTcHeld = the held players' bits.
    //   tower_nontargetobject: Move_Out by Target_Seat (0 -> (2,0) (400, 300), 1 -> (1,1) (500, 300), 2 -> (2,2) (600, 300), 3 -> (3,1) (700, 300);
    //          other seats keep Out = (0, 0)); GrabOff_Out first pass: MOVE MAP (Out) -- engine: the request is sent only when that cell has a map,
    //          so Out (0, 0) does nothing; [follow move map] 1; [CHECK TIME EX] 400: in the Out map -> TELEPORT itself (785, 340, 700), fall 500,
    //          T2 [CHECK TIME] 500 -> SKILL COOLTIME REDUCE 100 % (all the player's cooldowns -> 0) + END GRAB, DESTROY. Not in the Out map -> it
    //          never fires (the object stays, inert, until the boss leaves the simulation).
    //   last_teleporter: Grab_Last (350) -> Move_In (250) -> GrabOff_In: MOVE MAP (2,1) (785, 340); [CHECK TIME EX] 500 [IMMEDIATE] the player in
    //          (2,1) -> TELEPORT itself (785, 785 -> map-clamped, unconfirmed 13), fall, [CHECK TIME] 500 -> END GRAB, DESTROY.
    //   mega_warning (_4): > 1000 every pass Target_Angle = cycle(getAngle(o, the first-slot boss-room player, 1), 0, 360); > 4320 DESTROY.
    //   towerattack_lastboom (Last_0 f15): c:Tower_Num > 0 -> warning 2300 / 2720 -> Last_Attack: [CHECK TIME EX] 150 [IMMEDIATE] [DISTANCE] <=
    //          2300 x 0.5 -> last_boom.atk 600 (tag ProtoTcFailBoomHit: a failed pattern's punishing blow, not guardable -- the v123 rule);
    //          [CHECK TIME] 1800 DESTROY. Tower_Num <= 0 -> > 2720 DESTROY.
    //   Map_Out (proc T19, kick time <= 6 s; replaces any action): f0 notices + every living player outside (2,1) -> MOVE MAP (2,1) (785, 340);
    //          f4 DEST (775, 240) ACCEL ZPOS ZERO STOP WHEN ACTION CHANGE; f7 mapout_camera; f8 z +60 UNIFORM; f11 z +100 ACCEL; f16 (3540) casting
    //          effects + GLITCH; f26 (4500) the screen warning (WARNING_ALERT, ScreenWarningPopup_00, FLASH). The ANI ends at 6200 with no next
    //          action ([미확인 16]): reading -- the group ends and the boss stands (as Attack_Off's end); the mains are already stopped by PROC 18, the
    //          raid's end at 0 s is the project's own timer rule (Elapsed >= TimeLimit), not this action.
    // SET NEUTRALIZE LIMIT 1 / 0 (engine: the gauge cannot drop below v): the boss's one value, shared with Frenzy (ProtoFzNeutLimit, clamped in
    //   ProtoFzClampGauge: Boss.Stagger <= 100 - limit), set at _0 f0, cleared at Last_2 f45 / Last_Groggy f22.
    // seatIndex() -- USER DECISION 2026-11-15 (engine raid branch, ProtoDashSeat): slots 1P / 2P / 3P = seats 1 / 2 / 3, the 4th player has no
    //   seat (-1). Consequences kept as the data says: seat 0's send room (2,0) is never used; a 4th player who is not the remaining one gets
    //   Out (0, 0) -> his MOVE MAP is not sent (he stays in (2,1), re-grabbed at every _2_Loop start); getPlayerDieState(-1) is read as 0 (no
    //   seat -> never a penalty; the engine's value for an out-of-range seat is unconfirmed).
    // UNCONFIRMED, kept as marked readings: MOVE MAP arrival / delay / z 700 landing -> the project's room move (instant, NabelMoveRoom) at the
    //   (x, y) given; MOVE MAP of a dead player -> applied (the engine sends it, server acceptance unknown); SUPER DAMAGE push (event only);
    //   getPlayerDieState 3 (never produced here); [ON REBIRTH] = any player of the raid revives (dead -> alive since the last tick); the kick-time
    //   object n = 2 (the project's remaining raid time, as v193); [CHARACTER REVIVE POS IN EACH MAP] (the project revives in place); the
    //   raid apply tick of a SET GROUP ACTION (framework: end of the same tick; one set by the proc / a passive starts its frame 0 next tick);
    //   cleared" (the same frame's explicit ATTACKRECT RESET clears it anyway); [IS IN FRAME] 5 + [CHECK TIME EX] base = the first f5 pass;
    //   [SIMPLE WARNING AREA GENERATOR] placement (display only); the missing mega_warning BASE ANI / Map_Out casting_loop_back_00.ani ([미확인 12]:
    //   the objects run their triggers).
    // Not built (presentation / hard only): hard difficulty (205 = 1: 8 towers, towerassist, assist_slasher, RATE 65 / -120); background_object;
    //   mapout_camera / startcamera (display); minimap icons, NUMBERSET / TARGET CASTING drawing, notices, sounds, SHAKING, FLASH, GLITCH,
    //   des_background / outline (the client draws them from the state below); bleeding / shock / push / lift reactions (damage only).
    // Synced state for the client (zones + EldirObjects + events; RaidSimulation scalars below are NOT on live clients unless DawnRaidTransport
    //   copies them -- see the v205 report):
    //   * clock zone ProtoNsClock: SourceAction 140 + action, Facing, Offset = (boss z px, NUMBERSET on 1 / off 0), InnerRadius = NUMBERSET value
    //     clamp(c:Tower_Num, 0, 8), RotationDegrees = the boss TARGET CASTING's remaining ms (-1 none; paused: the frozen remainder), AngleDegrees =
    //     its state (0 none, 1 red 45000 timer, 2 paused grey, 3 green 15000 "groggy", 4 red 4000 _1's cast), HalfSize = (the penalty cast's
    //     remaining ms or -1, c:Tower_Attack_Penalty_Damage), TargetId = the action's saved player (-1). The _4 checker exists from 3200 ms of
    //     action 12 (always created): the client derives it from the action time.
    //   * hit zones (SourceAction 140 + the boss action at that moment): ProtoTcStartHit (start_boom 300), ProtoNsSlashHit (Attack_Slash 90),
    //     ProtoTcExHit (Attack_Slash_Ex 160), ProtoTcDrillHit (Drill_Last 108), ProtoTcTowerExHit (Attack_Tower_Ex 108, GuardCue 2), ProtoTcRingHit
    //     (ring_wave 40, tower room), ProtoTcBoomHit (des_boom 500, room), ProtoTcFailBoomHit (last_boom 600, not guardable); shared NS / CF / SP /
    //     OL tags of the reused objects (ProtoNsBulletHit also in the tower rooms: zone.RoomId = the room).
    //   * objects (EldirObjects; Kind / RoomId / State / StateStartTick / SpawnTick / Position / Direction / StartHeight always):
    //     ProtoTcTower: State -1 summoned (before its first proc pass), 0 Incomming, 1 stand, 2 attack 0 (TowerStart), 3 attack 1 (TowerLoop),
    //       4 attack 2 (TowerEnd), 5 attack 3, 6 attack 4 (bullets), 7 attack 5, 8 Att_Wait, 9 Destroy, 10 Tower_End; Hp / MaxHp; Variant =
    //       Destory_ID (1..8); Counter = Attack_0_Num / Attack_1_Num; Required / NextActionTick = attack 0 / 3 ready ticks; Progress bit 1 =
    //       proc T1 on, 2 = Destroy's T0 on.
    //     ProtoTcManager: Variant = Tower_Create (ARG); Progress 1 = its first pass done (doors / tower made); doors from ProtoTowerRules.Doors.
    //     ProtoTcPenalty: State 0 watching, 1 Penalty_On; NextActionTick = the 7000 cast's end tick (-1 none); Progress bits 1 T1 / 2 T2 / 4 T3 / 8 T5.
    //     ProtoTcTeleporter: State 0 Teleporter_Start, 1 Teleporter_Grab; Progress bits 2 T2 / 4 T3.
    //     ProtoTcTarget / ProtoTcNonTarget / ProtoTcLastTele: OwnerId = the player; Required = Target_Seat; State 0 basic, 1 grab (held), 2 move
    //       (Move / Move_Out / Move_In), 3 grab-off; Counter = the Out room (nontarget; -1 = Out (0, 0), no map); SlashReadyTick bit 64 = its grab
    //       holds, 1 / 2 = T1 / T2 on, NextActionTick = their base tick; Anchor / Destination / Hp / MaxHp / Progress / Variant = the display move
    //       record of pulse_bullet (ProtoObjMove: x / y / z StartHeight; Variant -1 = none).
    //     ProtoTcMega: ArcHeight = Target_Angle (deg); Progress 1 = T4 on.   ProtoTcAssist (display only): Variant = Assist ANI 0..3, ArcHeight = angle.
    //     ProtoTcAttacker (one pass).   ProtoTcRing: OwnerId = the tower's Id; Progress = target bits, Counter = hit bits; Hp = current radius.
    //     ProtoTcDesBoom: OwnerId = the tower's Id; Variant = Destory_ID; State 0 Des_Warning, 1 Des_Boom; Counter = blasts made.
    //     ProtoTcRestore: OwnerId = the tower's Id; Hp = the total HP change, MaxHp = applied so far, Required = a ms, Variant = b (Heal.ani).
    //     ProtoTcLastBoom: State 0 Warning_Last, 1 Last_Attack; Variant 1 = fail (Tower_Num > 0), Hp = Distnace.
    //     The tower's bullets are ProtoPulseBullet (NS) with RoomId = the tower room and SlashReadyTick = the tower's Id.
    //   * events (TargetId always -1 or a player slot; RoomId = the room for room events): ProtoTowerCalling (start, value 12), ProtoNsAction (140 +
    //     action), ProtoTcNotice (0 _0 f5 voice, 1 fail notice Last_0, 2 Last_2 notice, 3 groggy notice, 4 penalty notice, 5 Map_Out notice, 6
    //     Map_Out warning f26), ProtoTcTeleporter, ProtoTcPush (target the player), ProtoTcSeat (value seat, target the remaining player),
    //     ProtoTcGrab (value 0 target / 1 nontarget / 2 last, target the player), ProtoTcSend (value room, target the player), ProtoTcMoveMap
    //     (value room, target the player), ProtoTcCoolReset (target), ProtoTcProcStart (value Tower_Num), ProtoTcTowerSpawn (value room),
    //     ProtoTcTowerHit (value damage, target the attacker), ProtoTcTowerAttack (value room x 10 + attack 0 / 3), ProtoTcRing (value room),
    //     ProtoTcTowerBroken (value Tower_Num after, room), ProtoTcDesBoom (value room), ProtoTcRestore (value pct, room), ProtoTcAllBroken,
    //     ProtoTcTimeUp, ProtoTcBuff (value 0 attack / 1 move, target), ProtoTcPenalty (value c:Tower_Attack_Penalty_Damage), ProtoTcPenaltyCast
    //     (value 7000), ProtoTcPenaltyEnd (value 0 rebirth / 1 Last_0 forced / 2 destroyed), ProtoTcChecker (value 4320), ProtoTcParry (value 13,
    //     target the parrying player or -1 for the QA parry), ProtoTcBranch (1 Last_Groggy / 0 fail), ProtoTcGroggy (value rate %), ProtoMainEnd,
    //     ProtoMainRearm, ProtoTcMapOut (start), ProtoTcMapOutEnd, ProtoNormalSlashEnd (value 12), hit tags as events (value GuardCue, target).
    public static class ProtoTowerRules
    {
        public const int NoRemainingSeat = -99; // solo option A: no seat matches (ProtoDashSeat gives -1..3)
        public const int SrcBase = 140;
        public const int TowerNumNormal = 4,
            TowerNumMax = 8,
            PatternTimerMs = 45000,
            Cast1Ms = 4000,
            GroggyCastMs = 15000,
            PenaltyCastMs = 7000,
            PenaltyStep = 30,
            PenaltyMax = 75;
        public const int TowerHpNumerator = 110, BossHpDenominator = 7500; // user decision 2026-11-16: theprototype_tower [HP MAX] * 110 vs theprototype * 7500
        public const float CentreX = 785, CentreY = 340, MapEndRX = 1570, MapEndUY = 200, MapEndDY = 480;
        // the moments each action requests the next one (ms; [CHECK TIME] n = the first tick past n)
        public const int End0 = 2360,
            End1 = 4000,
            End2 = 3120,
            LoopCheckMs = 500,
            End20 = 7100,
            End21 = 7200,
            End22 = 7100,
            End30 = 8610,
            End31 = 7760,
            End32 = 7800,
            End4 = 8620,
            End4P = 1620,
         EndL0 = 3020,
            EndL1 = 1000,
            EndL2 = 4650,
            EndGroggy = 16880,
            EndMapOut = 6200,
            BranchMs = 2140,
            GroggyAtMs = 680,
            CheckerSetMs = 3200,
            CheckerMs = 4320,
            LoopLenMs = 600000;

        // grid (ENGINE-Q6-MAP 1): project room of an eldirh_1 cell; -1 outside x 1..3 / y 0..2
        public static int Room(int gx, int gy) => gx >= 1 && gx <= 3 && gy >= 0 && gy <= 2 ? gy * 3 + gx - 1 : -1;

        public static int GridX(int room) => room % 3 + 1;

        public static int GridY(int room) => room / 3;
        public static readonly int[] ManagerGX =
        {
            1,
            1,
            1,
            2,
            2,
            3,
            3,
            3
        },
            ManagerGY = { 0, 1, 2, 0, 2, 0, 1, 2 },
            ManagerArg = { 1, 0, 1, 0, 0, 1, 0, 1 }; // _2 B3 order
        public static readonly int[] OutGX = { 2, 1, 2, 3 },
            OutGY = { 0, 1, 2, 1 },
            OutPosX =
        {
            400,
            500,
            600,
            700
        };
        public const int OutPosY = 300, OutZ = 700;

        // the manager's doors (bit 1 LEFT, 2 RIGHT, 4 UP, 8 DOWN; 1 = open): B0 (1,1), B1 (2,0), B2 (2,2), B3 (3,1), B4 the corners
        public static int Doors(int room) => room == 3
            ? 1 | 4 | 8
            : room == 1
                ? 1 | 2 | 4
                : room == 7 ? 1 | 2 | 8 : room == 5 ? 2 | 4 | 8 : room == 0 || room == 2 || room == 6 || room == 8 ? 15 : 0;

        public static int DestroyId(int room)
        {
            int gx = GridX(room), gy = GridY(room);
            return gx == 1 ? gy + 1 : gx == 2 ? (gy == 0 ? 4 : gy == 2 ? 5 : 0) : gy + 6;
        } // tower proc T3
          // tower
        public const int AiThinkTicks = 30, InitCoolMs = 2000, CoolMs = 4000, Att0Max = 3, Att1Max = 20;
        public const int IncomStandMs = 1490,
            IncomHitFromMs = 610,
            Att0NextMs = 700,
            Att0RingMs = 1900,
            Att0LoopMs = 2400,
            Att0EndMs = 1800,
            Att1ResetMs = 540,
            Att1NextMs = 660,
            Att1EveryMs = 250,
            Att1EndMs = 720,
            WaitMs = 3000,
            DestroyBoomMs = 100,
            DestroyEndMs = 6570;
        public static readonly float[] TowerBox = { -150, -75, 0, 300, 150, 250 }; // stay / attack ANIs [DAMAGE BOX] (map px)
        public const int BulletZ = 200, BulletLoopMs = 2000;
        // ringwave (init_Ring: Ring_Distance 150 x 10 = 1500 out, 2000 ms, interval 2000 / 30 = 66.7 -> THICKNESS int 66)
        public const int RingMin = 150, RingMax = 1500, RingTimeMs = 2000, RingThick = 66, RingMaxZ = 5, RingEndMs = 2050;
        public const float RingBonus = 40;
        // des_boom
        public const int DesWarnMs = 5000, DesEveryMs = 200, DesHits = 4, DesEndMs = 1200, DesRestorePct = -51, DesRestoreMs = 500;
        public const float DesBonus = 500;
        public const int AttackerPct = -10, AttackerMs = 100; // towerattacker RESTORE HP -1 x o:HP_Less(10) % 100 1
                                                              // lastboom
        public const int LastWarnMs = 2720, LastEveryMs = 150, LastLoopMs = 1800;
        public const float LastDistance = 2300, LastBonus = 600;
        public const float StartBonus = 300, StartRadius = 400, GrabRadius = 100, SlashBonus = 90, ExBonus = 160, DrillBonus = 108, TowerExBonus = 108;
        // passives
        public const int TargetGrabMoveMs = 500,
            TargetMoveMs = 600,
            NonGrabMoveMs = 300,
            NonGrabMs = 350,
            MoveOutMoveMs = 500,
            MoveOutMs = 550,
            GrabOffCheckMs = 400,
            FallMs = 500,
            GrabOffEndMs = 500,
         LastGrabMs = 350,
            LastMoveMs = 200,
            LastMoveInMs = 250,
            LastCheckMs = 500,
            MegaTrackMs = 1000,
            MegaEndMs = 4320,
            AssistEndMs = 670,
            PenaltyCheckMs = 100,
            ManagerTowerX = 785,
            ManagerTowerY = 340;
        // ANI attack shapes (x y z w d h)
        public static readonly float[] Circle20 = { -295, -100, 0, 690, 200, 250 },
            Circle21 = { -345, -95, 0, 690, 190, 200 },
            Box32 =
        {
            -175,
            -20,
            -115,
            350,
            40,
            350
        },
            Circle32 = { -395, -112, 0, 790, 225, 300 },
            Circle4 = { -400, -110, 0, 800, 220, 300 };

        // Last_Groggy APPENDAGE RATE clamp(-75 + penalty, -75, 0) -> the v192e reading: damage taken % = 100 - RATE (ENGINE FORMULA UNCONFIRMED)
        public static int GroggyRatePct(int penalty) => 100 - Math.Max(-75, Math.Min(0, -75 + penalty));

        public static float TowerMaxHp(float bossMaxHp) => bossMaxHp * TowerHpNumerator / BossHpDenominator;

        public static int RingRadius(int ms) => ms <= 0
            ? RingMin
            : ms >= RingTimeMs ? RingMax : RingMin + (RingMax - RingMin) * ms / RingTimeMs;
    }

    public partial class RaidSimulation
    {
        public const int ProtoTcGroup = 12,
            ProtoTc0 = 1,
            ProtoTc1 = 2,
            ProtoTc2 = 3,
            ProtoTcLoop = 4,
            ProtoTc20 = 6,
            ProtoTc21 = 7,
            ProtoTc22 = 8,
            ProtoTc30 = 9,
            ProtoTc31 = 10,
            ProtoTc32 = 11,
         ProtoTc4 = 12,
            ProtoTc4P = 13,
            ProtoTcL0 = 14,
            ProtoTcL1 = 15,
            ProtoTcL2 = 16,
            ProtoTcGroggy = 17,
            ProtoTcMapOut = 18;
        public const string ProtoTcStartHit = "ProtoTcStartHit",
            ProtoTcExHit = "ProtoTcExHit",
            ProtoTcDrillHit = "ProtoTcDrillHit",
            ProtoTcTowerExHit = "ProtoTcTowerExHit",
         ProtoTcRingHit = "ProtoTcRingHit",
            ProtoTcBoomHit = "ProtoTcBoomHit",
            ProtoTcFailBoomHit = "ProtoTcFailBoomHit";
        const int TcT7 = 1, TcT8 = 2, TcT9 = 4, TcT10 = 8, TcT11 = 16, TcT12 = 32, TcT13 = 64, TcT20 = 128, TcT21 = 256; // proc trigger bits
        const int TcR1 = 1, TcR2 = 2, TcR3 = 4; // the action's repeating triggers (ProtoTcRep)
                                                // state (checkpointed; scalars only -- Clone() needs no deep copy, the rooms live in EldirObjects): c:Tower_Num, c:Tower_TargetSeat (.mob 0),
                                                //  o:Tower_Pattern_Next_Action, Tower_Pattern_Timer_End (tick), the proc's trigger bits and [CHECK TIME] bases (ticks, -1 = not evaluated),
                                                //  the boss TARGET CASTING (state, end tick, paused remainder ms), NUMBERSET on, c:Tower_Attack_Penalty_Damage, _3_2's Random, _2_2's Dir,
                                                //  o:Tower_Slash_Angle (deg), o:Tower_Attack_LaserAngle, the action's repeating triggers (bits, two bases in 1/3 ms + counts), the T20 / T21
                                                //  appendages (player bits + end tick), the alive bits of the last tick ([ON REBIRTH]), the held players (bits), counters for tests / logs.
        public int ProtoTcNum,
            ProtoTcSeat,
            ProtoTcNext,
            ProtoTcTimerEnd = -1,
            ProtoTcProc,
            ProtoTcB7 = -1,
            ProtoTcB8 = -1,
            ProtoTcB11 = -1,
            ProtoTcCastState,
            ProtoTcCastEnd = -1,
            ProtoTcCastLeft,
            ProtoTcUi,
            ProtoTcPenalty;
        public int ProtoTcRandom,
            ProtoTcDir = 1,
            ProtoTcLaserAngle,
            ProtoTcRep,
            ProtoTcB1,
            ProtoTcN1,
            ProtoTcB2,
            ProtoTcN2,
            ProtoTcAtkMask,
            ProtoTcAtkEnd = -1,
            ProtoTcMoveMask,
            ProtoTcMoveEnd = -1,
            ProtoTcAlive,
            ProtoTcHeld;
        public float ProtoTcAngle;
        public int ProtoTcSuccesses, ProtoTcFails, ProtoTcBroken, ProtoTcParries, ProtoTcPenaltyFires, ProtoTcMapOuts;
        int tcRebirth; // transient: players revived since the last tick (recomputed every tick before the passives)
        void ResetProtoTc()
        {
            ProtoTcNum = ProtoTcSeat = ProtoTcNext = ProtoTcProc = ProtoTcCastState = ProtoTcCastLeft = ProtoTcUi = ProtoTcPenalty = ProtoTcRandom = ProtoTcLaserAngle = ProtoTcRep = ProtoTcB1 = ProtoTcN1 = ProtoTcB2 = ProtoTcN2 = 0;
            ProtoTcAtkMask = ProtoTcMoveMask = ProtoTcAlive = ProtoTcHeld = 0;
            ProtoTcDir = 1;
            ProtoTcAngle = 0;
            ProtoTcTimerEnd = ProtoTcB7 = ProtoTcB8 = ProtoTcB11 = ProtoTcCastEnd = ProtoTcAtkEnd = ProtoTcMoveEnd = -1;
            ProtoTcSuccesses = ProtoTcFails = ProtoTcBroken = ProtoTcParries = ProtoTcPenaltyFires = ProtoTcMapOuts = 0;

            if (InterfereRoster)
            {
                for (int q = 0; q < InterfereRules.MaxParties; q++)
                {
                    Interfere[InterfereRules.TcSeat + q] = 0;
                }
            }
        }

        static bool TcKind(NabelObjectiveKind k) => k >= NabelObjectiveKind.ProtoTcTower && k <= NabelObjectiveKind.ProtoTcLastBoom;
        bool ProtoTcOwnGroggy => ProtoNsGroup == ProtoTcGroup && (ProtoNsAction == ProtoTcGroggy || ProtoNsAction == ProtoTcMapOut);

        // T20's appendage (EQUIPMENT PHYSICAL / MAGICAL ATTACK RATE 30, read as +30 %); applied in NabelClashDamageMultiplier (both attack paths)
        public float ProtoTcAttackRate(PlayerState p) => p != null
            && p.Id >= 0
            && p.Id < 31
            && (ProtoTcAtkMask & (1 << p.Id)) != 0
            && ProtoTcAtkEnd >= 0
            && TickIndex < ProtoTcAtkEnd
            ? 1.3f
            : 1f;

        int ProtoTcLengthMs(int a) => a == ProtoTc0 ? ProtoTowerRules.End0 : a == ProtoTc1 ? ProtoTowerRules.End1 : a == ProtoTc2 ? ProtoTowerRules.End2 : a == ProtoTcLoop ? ProtoTowerRules.LoopLenMs
         : a == ProtoTc20 ? ProtoTowerRules.End20 : a == ProtoTc21 ? ProtoTowerRules.End21 : a == ProtoTc22 ? ProtoTowerRules.End22 : a == ProtoTc30 ? ProtoTowerRules.End30 : a == ProtoTc31 ? ProtoTowerRules.End31
         : a == ProtoTc32 ? ProtoTowerRules.End32 : a == ProtoTc4 ? ProtoTowerRules.End4 : a == ProtoTc4P ? ProtoTowerRules.End4P : a == ProtoTcL0 ? ProtoTowerRules.EndL0 : a == ProtoTcL1 ? ProtoTowerRules.EndL1
         : a == ProtoTcL2 ? ProtoTowerRules.EndL2 : a == ProtoTcGroggy ? ProtoTowerRules.EndGroggy : ProtoTowerRules.EndMapOut;

        void ProtoTcClock(AttackZone c)
        {
            c.Offset = new Vector2(ProtoNsZ, ProtoTcUi);
            c.InnerRadius = Math.Max(0, Math.Min(ProtoTcNum, ProtoTowerRules.TowerNumMax));
            c.TargetId = ProtoNsTarget;
            c.RotationDegrees = ProtoTcCastState == 2
                ? ProtoTcCastLeft
                : ProtoTcCastEnd >= 0 && ProtoTcCastState != 0 ? Math.Max(0, (ProtoTcCastEnd - TickIndex) * 1000 / 60) : -1;
            c.AngleDegrees = ProtoTcCastState;
            var pen = TcFind(NabelObjectiveKind.ProtoTcPenalty, -1);
            c.HalfSize = new Vector2(
                pen != null && pen.State == 1 && pen.NextActionTick >= 0 ? Math.Max(0, (pen.NextActionTick - TickIndex) * 1000 / 60) : -1,
                ProtoTcPenalty);
        }

        // PROC 6 -> B8 SET GROUP ACTION Tower_Calling 0 (Pre; called from UpdateProtoAi)
        void ProtoTcBegin()
        {
            ProtoNsGroup = ProtoTcGroup;
            ProtoNsTarget = -1;
            Boss.PatternName = "선각자 엘디르 · 보안 시스템 구축";
            Emit("ProtoTowerCalling", Boss.Position, ProtoTcGroup, -1);
            ProtoNsEnter(ProtoAttMode == 0
                ? ProtoNsOn
                : ProtoTc0); // Pre: Att_Mode_Enable 0 -> Attack_Save (73) + Attack_On, else Tower_Calling 1 = _0
        }

        // proc T19: SET CUSTOM ACTION 5 = Map_Out, whatever the boss does (called from UpdateProtoAi)
        void ProtoTcMapOutBegin()
        {
            if (ProtoNsGroup >= 0 && ProtoNsGroup != ProtoTcGroup)
            {
                ProtoSpStop();
            }

            ProtoNsGroup = ProtoTcGroup;
            ProtoNsTarget = -1;
            ProtoTcMapOuts++;
            Boss.PatternName = "선각자 엘디르 · 퇴장";
            Emit("ProtoTcMapOut", Boss.Position, ProtoTcMapOut, -1);
            ProtoNsEnter(ProtoTcMapOut);
        }

        // [CHECK TIME] n as a count of passed periods over the action time (1/3 ms): fires when (from, now] crosses k x n (k >= 1)
        static int TcC(int t, int stepU) => t <= 0 ? 0 : (t - 1) / stepU;

        static bool TcCt(int from, int now, int ms) => TcC(now, ms * 3) > TcC(from, ms * 3);

        // a repeating [CHECK TIME EX] trigger of the action (on at base b, n fires so far)
        bool TcRep(int bit, ref int b, ref int n, int now, int ms, bool immediate, int max)
        {
            if ((ProtoTcRep & bit) == 0 || n >= max)
            {
                return false;
            }

            if (now - b >= (immediate ? n : n + 1) * ms * 3)
            {
                n++;
                return true;
            }

            return false;
        }

        void TcRepOn(int bit, ref int b, ref int n, int now)
        {
            ProtoTcRep |= bit;
            b = now;
            n = 0;
        }

        // ---------------- the boss's actions (between (from, now], 1/3 ms) ----------------
        bool ProtoTcEvents(int from, int now)
        {
            bool F(int ms) => from < ms * 3 && ms * 3 <= now;

            bool G(int ms) => from <= ms * 3 && ms * 3 < now; // [CHECK TIME] (strictly more), once
            int a = ProtoNsAction;
            var b = EldirPx(Boss.Position);

            if (F(0))
            {
                ProtoTcRep = 0; // an action start switches the old action's repeating triggers off
            }

            if (a == ProtoTc0)
            {
                if (F(0))
                {
                    ProtoTcPenalty = 0; // Init_Penalty
                    ProtoNsFacing = b.x < ProtoTowerRules.CentreX
                        ? 1
                        : -1; // B0 / B1 SET DIRECTION RIGHT / LEFT (+ jump sound, Boost effects)
                    ProtoFzNeutLimit = 1; // B2 [SET NEUTRALIZE LIMIT] 1 (+ warning CIRCLE 800 at (785, 340), 2180 + 200)
                    ProtoMoveTo(new Vector2(ProtoTowerRules.CentreX, 270), 0, 1, MvFrame, ProtoNsTick * 50, 580 * 3, -1);
                } // [FRAME] 0 3 DEST POS 785 270 0 ACCEL USE ZPOS ZERO
                if (F(1380))
                {
                    ProtoMoveSelf(0, 30, 0, MvFrame, false, 1380, 300);
                    Emit("ProtoTcNotice", Boss.Position, 0, -1);
                } // T2 f5 FLASH, floating, [FRAME] 5 7 z +30 UNIFORM; T6 voice
                if (F(1680))
                {
                    ProtoMoveSelf(0, 120, 0, MvFrame, false, 1680, 300); // T3 f8 [FRAME] 8 11 z +120 UNIFORM
                }

                if (F(2180))
                {
                    TcTeleporter(); // T4 / T7 f13: SHAKING, casting effects, start_teleporter MAP 785 MAP 340 MAP 0
                }

                if (F(ProtoTowerRules.End0))
                {
                    ProtoNsRequest(ProtoTc1); // T5 f15 Tower_Calling 2
                }

                return false;
            }

            if (a == ProtoTc1)
            {
                if (F(0))
                {
                    ProtoTcCastState = 4;
                    ProtoTcCastEnd = TickIndex + MsTicks(ProtoTowerRules.Cast1Ms);
                } // ON SET: TARGET CASTING 4000 (red), T1 on
                if (G(ProtoTowerRules.End1))
                {
                    if (ProtoTcCastState == 4)
                    {
                        ProtoTcCastState = 0;
                        ProtoTcCastEnd = -1;
                    }

                    ProtoNsRequest(ProtoTc2);
                } // T1 [CHECK TIME] 4000 -> Tower_Calling 3
                return false;
            }

            if (a == ProtoTc2)
            {
                if (F(0))
                {
                    var tp = TcFind(NabelObjectiveKind.ProtoTcTeleporter, BossRoom);

                    if (tp != null)
                    {
                        TcTeleporterGrab(tp); // T0 f0 CK SET CUSTOM ACTION 0 (ON SET at once)
                    }

                    ProtoMoveSelf(0, 30, 1, MvStopUnable | MvFrame, false, 0, 1360); // T1 [FRAME] 0 13 z +30 ACCEL STOP MOVE UNABLE POS
                    ProtoTcNum = ProtoTowerRules.TowerNumNormal;
                    ProtoTcTimerEnd = TickIndex + MsTicks(ProtoTowerRules.PatternTimerMs); // T3 (205 != 1)
                    ProtoTcProc |= TcT7 | TcT9;
                    ProtoTcB7 = -1; // B3 SET TRIGGER ENABLE EX PROC 7 / 9 ON (they run in this tick's proc pass)
                    TcSpawn(
                        NabelObjectiveKind.ProtoTcPenalty,
                        BossRoom,
                        EldirMap(
                            ProtoTowerRules.CentreX,
                            ProtoTowerRules.CentreY)).NextActionTick = -1; // towerattack_manager_penalty CREATE OTHER MAP MAP 2 1
                    for (int k = 0; k < 8; k++)
                    {
                        int room = ProtoTowerRules.Room(
                            ProtoTowerRules.ManagerGX[k],
                            ProtoTowerRules.ManagerGY[k]); // towerattack_manager x 8, ARG VAR Tower_Create
                        var m = TcSpawn(
                            NabelObjectiveKind.ProtoTcManager,
                            room,
                            EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY));
                        m.Variant = ProtoTowerRules.ManagerArg[k];
                    }

                    Emit("ProtoTcProcStart", Boss.Position, ProtoTcNum, -1);
                }

                if (F(700))
                { // T5 f9 targetobject -> custom 1 (Move); T10 nontargets -> custom 1 (Move_Out); T8 casting effects
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (!o.Active)
                        {
                            continue;
                        }

                        if (o.Kind == NabelObjectiveKind.ProtoTcTarget)
                        {
                            TcSet(o, 2);
                        }
                        else if (o.Kind == NabelObjectiveKind.ProtoTcNonTarget)
                        {
                            TcSet(o, 2);
                        }
                    }
                }

                if (F(1960))
                {
                    ProtoMoveSelf(
                        0,
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        true,
                        1960,
                        1160); // T7 f16 floating 0, [FRAME] 16 17 OFFSET 0 0 0 ACCEL USE ZPOS ZERO
                }

                if (F(2960))
                {
                    ProtoTcProc |= TcT20 | TcT21;
                } // T11 f17 B12 PROC 20 / 21 ON
                if (F(ProtoTowerRules.End2))
                {
                    ProtoTcNext = 5 + FzRs(3);
                    ProtoNsRequest(ProtoTcLoop);
                } // T2 f18 Next = rs(5, 6, 7) -> Tower_Calling 4
                return false;
            }

            if (a == ProtoTcLoop)
            {
                if (F(0))
                { // T0 ON SET -> T1 on; T2 background_object (not built); T3 boss-room players with seatIndex != c:Tower_TargetSeat -> nontarget
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (TcAlive(p, BossRoom) && TcNonTargetSeat(p))
                        {
                            TcNonTarget(p);
                        }
                    }
                }

                if (TcCt(from, now, ProtoTowerRules.LoopCheckMs) && TcAnyAlive(BossRoom))
                {
                    ProtoNsRequest(TcAction(ProtoTcNext)); // T1 [CHECK TIME] 500: t:isDead() != 1 > 0
                }

                return false;
            }

            if (a == ProtoTc20)
            {
                if (F(0))
                {
                    var t = ProtoNsPick(false);

                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        ProtoNsFace(t.Position);
                    }
                } // T0 GET TARGET 1 DISTANCE LOW, SAVE TARGET 0, SET DIRECTION TO CHECKUP, T1 on
                if (now < 1440 * 3 && TcCt(from, now, 100))
                {
                    var t = ProtoNsPlayerById(ProtoNsTarget);

                    if (t != null)
                    {
                        ProtoNsFace(t.Position);
                    }
                } // T1 [CHECK TIME] 100: face it
                if (F(1440))
                {
                    var t = ProtoNsPlayerById(ProtoNsTarget);

                    if (t != null)
                    {
                        ProtoNsFace(t.Position); // T2 f3 CK B2: [FRAME] 3 4 OFFSET 0 0 0 ACCEL USE ZPOS ZERO STOP MOVE UNABLE POS
                        ProtoMoveTo(EldirPx(t.Position), 0, 1, MvStopUnable | MvFrame, ProtoNsTick * 50 + 1440 * 3, 340 * 3, -1);
                    }
                }

                if (F(3680))
                {
                    ProtoNsHits = 0;
                    ProtoRing(0, 80);
                    TcRepOn(TcR1, ref ProtoTcB1, ref ProtoTcN1, now);
                } // T5 f12: ATTACKRECT RESET, ring_slash POS 0 0 60 ARG 80 1000 600, T8 on
                if (F(3680) || F(3720) || F(3760))
                {
                    TcAreaHit(
                        1100,
                        600,
                        ProtoTowerRules.SlashBonus,
                        ProtoNsSlashHit); // T6 [FRAME SET] 12 13 14: IS IN SIMPLE WARNING CIRCLE AREA 1100 / 600
                }

                while (TcRep(
                    TcR1,
                    ref ProtoTcB1,
                    ref ProtoTcN1,
                    now,
                    60,
                    true,
                    12)) // T8 [CHECK TIME EX] 60 [REPEAT] 12 [IMMEDIATE]: pulse_bullet
                {
                    ProtoBullet(
                        ProtoNsRr(-60, 60),
                        ProtoNsRr(80, 120),
                        ProtoNsRr(-200, 200),
                        ProtoNsRr(-60, 60),
                        ProtoNsRr(120, 150),
                        5000);
                }

                if (F(4160))
                {
                    ProtoTcRep &= ~TcR1; // T9 f21 T8 off (after T8 of the same pass)
                }

                if (F(4760))
                {
                    ProtoConverter(100, 1, 1100); // T10 f22 pulse_bullet_converter ARG 100 1 1100
                }

                if (F(ProtoTowerRules.End20))
                {
                    ProtoTcNext = 8 + FzRs(3);
                    ProtoNsRequest(ProtoTcLoop);
                } // T7 f30 Next = rs(8, 9, 10)
                return false;
            }

            if (a == ProtoTc21)
            {
                if (F(0))
                {
                    var t = TcFirst(BossRoom);

                    if (t != null)
                    {
                        ProtoNsTarget = t.Id;
                        var q = EldirPx(t.Position); // T0 Update_Angle (t = the smallest slot) -> CK B0 [TIME] 600 OFFSET -120 USE MY DIRECTION BASE
                        ProtoMoveTo(
                            new Vector2(q.x + (ProtoNsFacing > 0 ? -120 : 120), q.y),
                            t.JumpHeight * ProtoSlashRules.HeightPx,
                            1,
                            MvStopUnable,
                            TickIndex * 50,
                            600 * 3,
                            -1);
                    }
                }

                if (F(1440))
                {
                    TcRepOn(TcR1, ref ProtoTcB1, ref ProtoTcN1, now); // T1 f3: T2 on
                }

                while (TcRep(TcR1, ref ProtoTcB1, ref ProtoTcN1, now, 100, true, 4))
                { // T2 [CHECK TIME EX] 100 [REPEAT] 4 [IMMEDIATE]: 2 pulse_bullets
                    for (int k = 0; k < 2; k++)
                    {
                        ProtoBullet(
                            ProtoNsRr(50, 80),
                            ProtoNsRr(60, 100),
                            ProtoNsRr(100, 200),
                            ProtoNsRr(-30, 30),
                            ProtoNsRr(100, 200),
                            5000);
                    }
                }

                if (F(1920))
                {
                    ProtoConverter(100, 1, 1060); // T4 f7
                }

                if (F(3460))
                {
                    ProtoMoveSelf(
                        -100,
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        true,
                        3460,
                        280); // T5 f14 [FRAME] 14 16 OFFSET -100 ACCEL USE MY DIRECTION BASE USE ZPOS ZERO
                }

                if (F(4280) || F(5160))
                {
                    TcAimPair(500); // T6 f19 / f29: random player -> 2 scrren_slash_thin MAP rr(0,785) / rr(785,1570) MAP 500, ARG 0 1 1000 ID
                }

                if (F(4720) || F(5660))
                {
                    TcAimPair(-200); // T7 f24 / f35: the same at MAP y -200
                }

                if (F(ProtoTowerRules.End21))
                {
                    ProtoTcNext = 8 + FzRs(3);
                    ProtoNsRequest(ProtoTcLoop);
                } // T8 f40
                return false;
            }

            if (a == ProtoTc22)
            {
                if (F(0) && TcAnyAlive(BossRoom))
                {
                    ProtoNsPick(false); // T0 GET TARGET 1 DISTANCE LOW (no use)
                    bool right = b.x < ProtoTowerRules.CentreX;
                    ProtoTcDir = right ? 1 : -1;
                    ProtoNsFacing = ProtoTcDir; // Update_Angle_Right / _Left: Dash_X 50 / 1520, Dash_Y 340, Dir +-1
                    ProtoMoveTo(
                        new Vector2(right ? 50 : ProtoTowerRules.MapEndRX - 50, ProtoTowerRules.CentreY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50,
                        540 * 3,
                        -1);
                } // [FRAME] 0 3 DEST POS ACCEL USE ZPOS ZERO
                if (F(540))
                {
                    var t = ProtoNsPick(false);
                    ProtoNsTarget = t != null ? t.Id : -1;
                } // T2 f4 SAVE TARGET OBJECT 0 (+ box warning 1600 x 80, angle follows 1200)
                if (F(1740) || F(2580) || F(3420))
                {
                    var t = ProtoNsPlayerById(ProtoNsTarget);

                    if (t != null)
                    { // T3 f5 / T11 f10 / T13 f15: LOAD TARGET 0, Angle_Check, slash_line_disc ARG 800 A 1500
                        var q = EldirPx(t.Position);
                        ProtoTcAngle = (float)ProtoDashRules.GetAngle(b.x, b.y, q.x, q.y, ProtoTcDir);
                        ProtoDiscMove(b, ProtoNsZ, (int)ProtoTcAngle, ProtoNsFacing, 1500, 800);
                    }
                }

                if (F(4060))
                {
                    var t = ProtoNsPlayerById(ProtoNsTarget);

                    if (t != null)
                    {
                        ProtoNsFace(t.Position); // T4 f20 CK B5 SET DIRECTION TO CHECKUP + [FRAME] 20 21 OFFSET 0 ACCEL USE ZPOS ZERO STOP WHEN ACTION CHANGE
                        ProtoMoveTo(EldirPx(t.Position), 0, 1, MvStopChange | MvFrame, ProtoNsTick * 50 + 4060 * 3, 290 * 3, -1);
                    }
                }

                if (F(5350))
                {
                    ProtoMoveSelf(0, 100, 2, MvFrame, false, 5350, 600);
                    ProtoDiscMove(b, 0, 0, ProtoNsFacing, 1500, 800);
                    ProtoDiscMove(b, 0, 0, -ProtoNsFacing, 1500, 800);
                } // T6 f28 PARABOLA 100 + discs 800 0 (MY / REVERSE)
                if (F(5430))
                {
                    ProtoDiscMove(b, 0, -20, ProtoNsFacing, 1500, 800);
                    ProtoDiscMove(b, 0, 20, -ProtoNsFacing, 1500, 800);
                } // T7 f29
                if (F(5550))
                {
                    ProtoDiscMove(b, 0, 20, ProtoNsFacing, 1500, 800);
                    ProtoDiscMove(b, 0, -20, -ProtoNsFacing, 1500, 800);
                } // T8 f30
                if (F(ProtoTowerRules.End22))
                {
                    ProtoTcNext = 8 + FzRs(3);
                    ProtoNsRequest(ProtoTcLoop);
                } // T9 f34
                return false;
            }

            if (a == ProtoTc30)
            {
                if (F(0))
                {
                    ProtoTcLaserAngle = ProtoNsRr(0, 180);
                    ProtoNsFacing = b.x < ProtoTowerRules.CentreX ? 1 : -1; // T0 LaserAngle = rr(0, 180); RIGHT / LEFT
                    ProtoMoveTo(
                        new Vector2(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50,
                        550 * 3,
                        -1);
                } // [FRAME] 0 2 DEST 785 340 ACCEL USE ZPOS ZERO
                if (F(1370))
                {
                    TcRepOn(TcR1, ref ProtoTcB1, ref ProtoTcN1, now);
                    TcRepOn(TcR2, ref ProtoTcB2, ref ProtoTcN2, now);
                } // T3 f8: T4 / T5 on
                while (TcRep(TcR1, ref ProtoTcB1, ref ProtoTcN1, now, 1500, true, int.MaxValue))
                {
                    var t = ProtoNsRandomPlayer();

                    if (t != null)
                    {
                        ProtoTcLaserAngle += 30;
                        TcSlashEx(t, ProtoTcLaserAngle);
                    }
                } // T4 [CHECK TIME EX] 1500 [IMMEDIATE]
                while (TcRep(TcR2, ref ProtoTcB2, ref ProtoTcN2, now, 300, false, int.MaxValue))
                {
                    var t = ProtoNsRandomPlayer();

                    if (t != null)
                    { // T5 [CHECK TIME EX] 300: overload_attack POS rr(-120,120) rr(-60,60) MAP 0, ARG 1000 0
                        var q = EldirPx(t.Position);
                        int rx = ProtoNsRr(-120, 120), ry = ProtoNsRr(-60, 60);
                        int dir = t.Facing < 0 ? -1 : 1;
                        ProtoOlAttackSpawn(EldirMap(q.x + (dir > 0 ? rx : -rx), q.y + ry), -1, 1000, 0, dir);
                    }
                }

                if (F(7190))
                {
                    ProtoTcRep &= ~(TcR1 | TcR2); // T6 f13 T4 / T5 off
                }

                if (F(ProtoTowerRules.End30))
                {
                    ProtoTcNext = 11;
                    ProtoNsRequest(ProtoTcLoop);
                } // T7 f21 Next = 11
                return false;
            }

            if (a == ProtoTc31)
            {
                if (F(0))
                {
                    TcSlashTargets(); // T0: Dash_Point permutation + 3 normal_slash_targets
                    ProtoNsFacing = b.x <= ProtoTowerRules.CentreX ? 1 : -1;
                    ProtoMoveTo(
                        new Vector2(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50,
                        440 * 3,
                        -1);
                } // T10 [FRAME] 0 2 DEST ACCEL
                int[] dashAt = { 1740, 2800, 3860 }, ringAt = { 2040, 3100, 4160 };

                for (int k = 0; k < 3; k++)
                {
                    if (F(dashAt[k]))
                    {
                        var m = ProtoNsSlashTarget(k);

                        if (m != null)
                        {
                            ProtoNsFace(m.Position);
                            ProtoMoveTo(EldirPx(m.Position), 0, 1, MvFrame, ProtoNsTick * 50 + dashAt[k] * 3, 300 * 3, -1);
                        }
                    } // T1..T3 CK: Target_Num == k
                    if (F(ringAt[k]))
                    {
                        ProtoRing(0, 80);
                    }
                } // T4 f9 / f18 / f27 ring_slash ARG 80 1000 600
                if (F(6380))
                {
                    TcAreaHit(1400, 600, ProtoTowerRules.ExBonus, ProtoTcExHit); // T7 f38 ring 1400 / 600, Attack_Slash_Ex once
                }

                if (F(ProtoTowerRules.End31))
                {
                    ProtoTcNext = 11;
                    ProtoNsRequest(ProtoTcLoop);
                } // T8 f44
                return false;
            }

            if (a == ProtoTc32)
            {
                if (F(0))
                {
                    ProtoTcRandom = FzRs(2);
                    float ty = ProtoTcRandom == 0
                        ? 210
                        : 450,
                        tx = b.x + (ProtoNsFacing > 0 ? -250 : 250); // ON SET Random = rs(0,1), X = x -+ 250
                    ProtoMoveTo(new Vector2(tx, ty), 0, 1, MvStopUnable | MvFrame, ProtoNsTick * 50, 340 * 3, -1);
                } // B2: CHANGE ATTACKINFO Attack_Slash_Ex, [FRAME] 0 1 DEST ACCEL STOP MOVE UNABLE POS
                if (F(1820))
                {
                    ProtoMoveTo(
                        new Vector2(b.x + (ProtoNsFacing > 0 ? 300 : -300), b.y + (ProtoTcRandom == 0 ? 150 : -150)),
                        0,
                        2,
                        MvFrame,
                        ProtoNsTick * 50 + 1820 * 3,
                        840 * 3,
                        -1,
                        180 + ProtoNsZ); // T3 f8 [FRAME] 8 14 PARABOLA
                    TcRepOn(TcR1, ref ProtoTcB1, ref ProtoTcN1, now);
                } // T4 on
                while (TcRep(TcR1, ref ProtoTcB1, ref ProtoTcN1, now, 240, true, 5))
                {
                    var c = EldirPx(Boss.Position); // T4 [CHECK TIME EX] 240 [REPEAT] 5 [IMMEDIATE]: 2 discs ARG 1000 0 1000 + slash_line_bottom ARG 1000
                    ProtoDiscMove(c, 0, 0, ProtoNsFacing, 1000, 1000);
                    ProtoDiscMove(c, 0, 0, -ProtoNsFacing, 1000, 1000);

                    if (EldirSprayRules.Movable(c.x, c.y))
                    {
                        ProtoBottom(c, 1000);
                    }
                }

                if (F(2740))
                {
                    ProtoTcRep &= ~TcR1;
                    ProtoNsHits = 0; // T5 f16: T4 off, CHANGE ATTACKINFO Drill_Last, ATTACKRECT RESET
                    ProtoMoveTo(
                        new Vector2(b.x + (ProtoNsFacing > 0 ? 30 : -30), b.y + (ProtoTcRandom == 0 ? 15 : -15)),
                        0,
                        1,
                        MvStopUnable | MvFrame,
                        ProtoNsTick * 50 + 2740 * 3,
                        400 * 3,
                        -1); // [FRAME] 16 17 OFFSET 30 +-15 0 ACCEL USE ZPOS ZERO STOP MOVE UNABLE POS
                    var t = ProtoNsRandomPlayer();

                    if (t != null)
                    {
                        TcDrillCircle(t);
                    }
                } // CK B10 drill_circle FOLLOWING TARGET 1 1 0 ARG 2780 1780
                if (F(4740))
                {
                    ProtoMoveSelf(-120, 360, 1, MvFrame, false, 4740, 360); // T6 f19 floating, [FRAME] 19 21 OFFSET -120 0 360 ACCEL
                }

                if (F(5100))
                {
                    ProtoMoveSelf(0, 10, 0, MvFrame, false, 5100, 120); // T7 f22 z +10 UNIFORM
                }

                if (F(5220))
                {
                    NabelObjective dc = null;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoDrillCircle)
                        {
                            dc = o;
                        }
                    } // T8 f24 CK drill_circle
                    if (dc != null)
                    {
                        ProtoNsFace(dc.Position);
                        ProtoMoveTo(EldirPx(dc.Position), 0, 3, MvFrame, ProtoNsTick * 50 + 5220 * 3, 240 * 3, -1);
                    }
                } // REVERSE ACCEL USE ZPOS ZERO
                if (F(5460))
                {
                    TcRepOn(TcR2, ref ProtoTcB2, ref ProtoTcN2, now); // T9 f28 T10 on
                }

                while (TcRep(TcR2, ref ProtoTcB2, ref ProtoTcN2, now, 100, false, 2))
                {
                    ProtoNsHits = 0; // T10 [CHECK TIME EX] 100 [REPEAT] 2: ATTACKRECT RESET
                }

                if (F(5820))
                {
                    ProtoTcRep &= ~TcR2; // f34 T10 off
                }

                if (F(ProtoTowerRules.End32))
                {
                    ProtoTcNext = 11;
                    ProtoNsRequest(ProtoTcLoop);
                } // T14 f45
                return false;
            }

            if (a == ProtoTc4)
            {
                if (F(0))
                {
                    var t = ProtoNsRandomPlayer();
                    var mega = TcSpawn(
                        NabelObjectiveKind.ProtoTcMega,
                        BossRoom,
                        EldirMap(ProtoTowerRules.CentreX, t != null ? ProtoTowerRules.CentreY : 280)); // T0 B0 / B24 mega_warning
                    mega.Direction = 1;
                    mega.ArcHeight = 0;
                    mega.Progress = 0;
                }

                if (F(760))
                {
                    ProtoMoveSelf(
                        600,
                        0,
                        0,
                        MvStopUnable | MvFrame,
                        false,
                        760,
                        180); // T1 f3 NAME HIDE ON, [FRAME] 3 4 OFFSET 600 UNIFORM USE MY DIRECTION BASE
                }

                if (F(940))
                {
                    TcRepOn(TcR1, ref ProtoTcB1, ref ProtoTcN1, now);
                    TcRepOn(TcR2, ref ProtoTcB2, ref ProtoTcN2, now);
                } // T2 / T17 [IS IN FRAME] 5: first f5 pass = base
                while (now < 2940 * 3 && TcRep(TcR1, ref ProtoTcB1, ref ProtoTcN1, now, 100, true, 18))
                {
                    TcMegaLines(ProtoTcN1); // T2 [CHECK TIME EX] 100 [REPEAT] 18 [IMMEDIATE] (f5 = 940..2940)
                }

                while (now < 2940 * 3 && TcRep(TcR2, ref ProtoTcB2, ref ProtoTcN2, now, 150, true, 10))
                {
                    TcAssist(); // T17 [CHECK TIME EX] 150 [REPEAT] 10 [IMMEDIATE]
                }

                if (F(2940))
                {
                    var mega = TcFind(NabelObjectiveKind.ProtoTcMega, BossRoom);

                    if (mega != null)
                    {
                        Boss.Position = mega.Position;
                    }
                } // T3 f6 CK TELEPORT POS TARGET 0 TARGET 0 MAP 0 MOVE ME, NAME HIDE OFF
                if (F(ProtoTowerRules.CheckerSetMs))
                {
                    Emit("ProtoTcChecker", Boss.Position, ProtoTowerRules.CheckerMs, -1); // T5 f8 B10 parry checker CHECK FRAME 13 (always)
                }

                if (F(4200))
                {
                    var mega = TcFind(NabelObjectiveKind.ProtoTcMega, BossRoom);

                    if (mega != null)
                    {
                        ProtoTcAngle = mega.ArcHeight; // T4 f11 Tower_Slash_Angle = t:Target_Angle
                    }

                    double cs = Math.Cos(ProtoTcAngle);

                    if (cs > 0)
                    {
                        ProtoNsFacing = 1;
                    }
                    else if (cs < 0)
                    {
                        ProtoNsFacing = -1; // cos() of the degree value in radians (engine: cos = radians, data as written)
                    }

                    TcArea(EldirPx(Boss.Position), (int)ProtoTcAngle, 3000);
                } // B9 scrren_slash_area POS 0 0 60 FIX RIGHT ARG A 1.2 3000
                if (F(4260) || F(4320))
                {
                    ProtoNsHits = 0; // T15 [FRAME SET] 12 13 -> ATTACKRECT RESET
                }

                if (F(4620))
                {
                    ProtoMoveSelf(-120, 0, 1, 0, false, -1, 200); // T8 f16 FLASH, [TIME] 200 OFFSET -120 ACCEL
                }

                if (F(6220))
                {
                    double A = ProtoTcAngle;
                    var c = EldirPx(Boss.Position); // T9 f18 Update_Last -> B23: 2 areas at (100 cos(A +- 120), -100 sin(A +- 120), 60), ARG A +- 120 1.2 2000
                    for (int s = 1; s >= -1; s -= 2)
                    {
                        double r = A + 120 * s;
                        float ox = (float)(100 * Math.Cos(r)), oy = (float)(-100 * Math.Sin(r));
                        TcArea(new Vector2(c.x + (ProtoNsFacing > 0 ? ox : -ox), c.y + oy), (int)(A + 120 * s), 2000);
                    }

                    TcRepOn(TcR3, ref ProtoTcB1, ref ProtoTcN1, now);
                } // T14 + T18 on (T2 is over: its base slot is reused)
                while (TcRep(TcR3, ref ProtoTcB1, ref ProtoTcN1, now, 150, true, 5))
                {
                    var t = ProtoNsRandomPlayer();

                    if (t != null)
                    {
                        bool right = FzRs(2) == 0; // T18 [CHECK TIME EX] 150 [REPEAT] 5: rs(29, 30)
                        TcAimThin(right ? ProtoTowerRules.MapEndRX : 0, ProtoNsRr(200, 480), t, 3500);
                    }
                } // MAP 1570 / 0, MAP rr(200, 480), ARG 0 1 3500 ID
                if (F(ProtoTowerRules.End4))
                {
                    ProtoTcRep &= ~TcR3;
                    ProtoTcNext = 5 + FzRs(3);
                    ProtoNsRequest(ProtoTcLoop);
                } // T10 f23 Next = rs(5, 6, 7), T18 off
                return false;
            }

            if (a == ProtoTc4P)
            {
                if (F(0))
                {
                    ProtoMoveSelf(-250, 0, 1, MvFrame, false, 0, 820); // T1 [FRAME] 0 4 OFFSET -250 ACCEL USE MY DIRECTION BASE
                    if (Boss.StaggerTime <= 0f)
                    {
                        Boss.Stagger = Math.Min(100f, Boss.Stagger + 10f);
                        ProtoSdClampGauge();
                    } // T2 [NEUTRALIZE SHIELD GAUGE CHANGE] % -10 (held by NEUTRALIZE LIMIT 1)
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active
                            && o.Kind == NabelObjectiveKind.ProtoTcTower) // T5 ALL MAP MONSTER -> towerattacker CREATE OTHER MAP TARGET 0 0
                        {
                            TcSpawn(NabelObjectiveKind.ProtoTcAttacker, o.RoomId, o.Position);
                        }
                    }
                } // (the one in the boss's own room finds no tower: not made)
                if (F(ProtoTowerRules.End4P))
                {
                    ProtoTcNext = 5 + FzRs(3);
                    ProtoNsRequest(ProtoTcLoop);
                } // T0 f8 Next = rs(5, 6, 7)
                return false;
            }

            if (a == ProtoTcL0)
            {
                if (F(0))
                {
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcManager)
                        {
                            o.Active = false;
                        }
                    } // T5 ON SET managers -> TowerAttack_Close (doors off, DESTROY)
                    if (ProtoTcNum > 0)
                    {
                        Emit("ProtoTcNotice", Boss.Position, 1, -1); // T12 fail notice (TARGET ONLY to everybody)
                    }

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!p.Departed && p.RoomId != BossRoom)
                        {
                            TcLastTele(p);
                        }
                    } // T0 ALL MAP PLAYER INCLUDE DEAD, IS SAME MAP 0 -> last_teleporter
                    bool any = false;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcTower)
                        {
                            any = true;
                            TcKillTower(o);
                        }
                    } // T6 CK DESTROY (the towers)
                    if (!any && ProtoTcNum > 0)
                    {
                        ProtoTcNum = 0; // B20 with Update_Zero
                    }

                    TcCastPause(); // T9 B10 TARGET CASTING STATE PAUSE + grey
                    ProtoTcProc &= ~(TcT7 | TcT8 | TcT11 | TcT12 | TcT13 | TcT20 | TcT21); // PROC 11 / 12 / 13 / 17 / 8 / 7, 20 / 21 OFF
                    ProtoTcAtkMask = ProtoTcMoveMask = 0;
                    ProtoTcAtkEnd = ProtoTcMoveEnd = -1; // T11 DELETE APPENDAGE (+65 / +30 %, move speed)
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (!o.Active || o.RoomId != BossRoom)
                        {
                            continue; // T15 WHICH PASSIVE (this room) IS INDEX list -> DESTROY
                        }

                        var k = o.Kind;

                        if (k == NabelObjectiveKind.ProtoScreenSlashExManager || k == NabelObjectiveKind.ProtoScreenSlashEx || k == NabelObjectiveKind.ProtoSlashLine || k == NabelObjectiveKind.ProtoPulseBullet
                               || k == NabelObjectiveKind.ProtoScreenSlash || k == NabelObjectiveKind.ProtoRingSlash || k == NabelObjectiveKind.ProtoOlAttack || k == NabelObjectiveKind.ProtoSlashBottom || k == NabelObjectiveKind.ProtoScreenSlashArea
                               || k == NabelObjectiveKind.ProtoTcMega)
                        {
                            o.Active = false;
                        }
                        else if (k == NabelObjectiveKind.ProtoTcPenalty)
                        {
                            o.Active = false;
                            Emit("ProtoTcPenaltyEnd", o.Position, 2, -1);
                        }
                    }
                }

                if (F(1160))
                {
                    ProtoNsFacing = b.x < ProtoTowerRules.CentreX ? 1 : -1;
                    ProtoMoveTo(
                        new Vector2(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY),
                        0,
                        1,
                        MvFrame,
                        ProtoNsTick * 50 + 1160 * 3,
                        440 * 3,
                        -1);
                } // T7 f8 [FRAME] 8 10 DEST ACCEL ZPOS ZERO
                if (F(2000))
                {
                    ProtoMoveSelf(0, 10, 0, MvFrame, false, 2000, 460); // T3 f12 floating 1, [FRAME] 12 14 z +10 UNIFORM
                }

                if (F(2460))
                {
                    var lb = TcSpawn(
                        NabelObjectiveKind.ProtoTcLastBoom,
                        BossRoom,
                        EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY));
                    lb.Variant = -1; // T2 f15 towerattack_lastboom
                    ProtoMoveSelf(0, 200, 1, MvFrame, false, 2460, 560);
                } // T4 [FRAME] 15 19 z +200 ACCEL
                if (F(ProtoTowerRules.EndL0))
                {
                    ProtoNsRequest(ProtoTcL1); // T1 f20
                }

                return false;
            }

            if (a == ProtoTcL1)
            {
                if (F(0))
                {
                    TcGatherAll(true); // ON SET ALL MAP PLAYER INCLUDE DEAD, IS SAME MAP 0 -> MOVE MAP 2 1 785 340 0 [IS IGNORE STATE CHECK] [IS FORCE]
                }

                if (G(ProtoTowerRules.EndL1))
                {
                    ProtoNsRequest(ProtoTcL2); // [CHECK TIME] 1000
                }

                return false;
            }

            if (a == ProtoTcL2)
            {
                if (F(0))
                {
                    TcGatherAll(true); // T6 ON SET
                    ProtoFzMainSwitch(); // T0 f0 Main_Pattern_Num = randomSelectExcept(0, 1 except the current)
                    Emit("ProtoTcNotice", Boss.Position, 2, -1);
                    ProtoMoveSelf(0, 15, 0, MvFrame, false, 0, 1060);
                } // NOTICE, [FRAME] 0 3 z +15 UNIFORM
                if (F(1060))
                {
                    ProtoMoveSelf(0, 0, 0, MvStopUnable | MvFrame, true, 1060, 120); // T1 f4 floating 0, [FRAME] 4 5 USE ZPOS ZERO
                }

                if (F(1180))
                {
                    ProtoTcCastState = 0;
                    ProtoTcCastEnd = -1;
                    ProtoTcCastLeft = 0;
                    ProtoTcUi = 0;
                } // T2 f6 TARGET CASTING CANCEL, NUMBERSET IMAGE DRAW END
                if (F(ProtoTowerRules.BranchMs))
                {
                    bool ok = ProtoTcNum <= 0;
                    Emit("ProtoTcBranch", Boss.Position, ok ? 1 : 0, -1); // T3 f18 c:Tower_Num <= 0 -> Tower_Calling 16
                    if (ok)
                    {
                        ProtoTcSuccesses++;
                        ProtoNsRequest(ProtoTcGroggy);
                    }
                    else
                    {
                        ProtoTcFails++;
                    }
                }

                if (F(ProtoTowerRules.EndL2))
                {
                    ProtoFzNeutLimit = 0;
                    ProtoFzRearm();
                    ProtoNsRequest(ProtoNsOff);
                } // T4 f45 B4 NEUTRALIZE LIMIT 0, PROC 5 on, Attack_Off
                return false;
            }

            if (a == ProtoTcGroggy)
            {
                if (F(ProtoTowerRules.GroggyAtMs))
                { // T1 f13 / T7 B8: TARGET CASTING 15000 green + APPENDAGE 15000 RATE clamp(-75 + penalty, -75, 0)
                    ProtoTcCastState = 3;
                    ProtoTcCastEnd = TickIndex + MsTicks(ProtoTowerRules.GroggyCastMs);
                    Emit("ProtoTcNotice", Boss.Position, 3, -1);
                    NabelVulnerableUntilTick = TickIndex + MsTicks(ProtoTowerRules.GroggyCastMs);
                    EldirGroggyUntil = NabelVulnerableUntilTick;
                    EldirGroggyRatePct = ProtoTowerRules.GroggyRatePct(ProtoTcPenalty);
                    Boss.PatternName = "보안 시스템 구축 파훼 · 그로기 (받는 피해 " + EldirGroggyRatePct + "%)";
                    Emit("ProtoTcGroggy", Boss.Position, EldirGroggyRatePct, -1);
                }

                if (F(ProtoTowerRules.EndGroggy))
                {
                    ProtoFzNeutLimit = 0;
                    ProtoFzRearm();
                    ProtoNsRequest(ProtoNsOff);
                } // T3 f22 B3
                return false;
            }

            if (a == ProtoTcMapOut)
            {
                if (F(0))
                {
                    Emit("ProtoTcNotice", Boss.Position, 5, -1);
                    TcGatherAll(false);
                } // T0 / T6 voice + NOTICE; T13 ALL MAP PLAYER IS SAME MAP 0 -> MOVE MAP 2 1 785 340 0
                if (F(1000))
                {
                    ProtoNsFacing = b.x <= ProtoTowerRules.CentreX ? 1 : -1;
                    ProtoMoveTo(
                        new Vector2(ProtoTowerRules.CentreX - 10, ProtoTowerRules.MapEndUY + 40),
                        0,
                        1,
                        MvStopChange | MvFrame,
                        ProtoNsTick * 50 + 1000 * 3,
                        440 * 3,
                        -1);
                } // T1 f4 DEST 775 240
                if (F(2440))
                {
                    ProtoMoveSelf(0, 60, 0, MvStopUnable | MvFrame, false, 2440, 300); // T3 f8 z +60 UNIFORM STOP MOVE UNABLE POS
                }

                if (F(2740))
                {
                    ProtoMoveSelf(0, 100, 1, MvFrame, false, 2740, 800); // T4 f11 z +100 ACCEL
                }

                if (F(4500))
                {
                    Emit("ProtoTcNotice", Boss.Position, 6, -1); // T10 / T12 f26 screen warning, STOP SOUND
                }

                if (F(ProtoTowerRules.EndMapOut))
                {
                    ProtoNsEnd();
                    Emit("ProtoTcMapOutEnd", Boss.Position, 0, -1);
                    Emit("ProtoNormalSlashEnd", Boss.Position, ProtoTcGroup, -1);
                    return true;
                } // ANI end, no next action ([미확인 16])
                return false;
            }

            return false;
        }

        static int TcAction(int next) => next == 5
            ? ProtoTc20
            : next == 6
                ? ProtoTc21
                : next == 7
                    ? ProtoTc22
                    : next == 8
                        ? ProtoTc30
                        : next == 9
                            ? ProtoTc31
                            : next == 10 ? ProtoTc32 : next == 11 ? ProtoTc4 : ProtoTc20; // group action index -> ProtoNsAction
                                                                                          // the ANI attack shapes of the current frame
        void ProtoTcShapes(int now)
        {
            bool In(int s, int e) => now >= s * 3 && now < e * 3;

            int a = ProtoNsAction;

            if (a == ProtoTc20 && In(2480, 2540))
            {
                ProtoNsBossShape(1, ProtoTowerRules.Circle20, ProtoTowerRules.SlashBonus, ProtoNsSlashHit, 0);
            }
            else if (a == ProtoTc21 && In(1440, 1540))
            {
                ProtoNsBossShape(1, ProtoTowerRules.Circle21, ProtoTowerRules.SlashBonus, ProtoNsSlashHit, 0);
            }
            else if (a == ProtoTc32 && In(1820, 2660))
            {
                ProtoNsBossShape(0, ProtoTowerRules.Box32, ProtoTowerRules.ExBonus, ProtoTcExHit, 0);
            }
            else if (a == ProtoTc32 && In(5520, 5820))
            {
                ProtoNsBossShape(1, ProtoTowerRules.Circle32, ProtoTowerRules.DrillBonus, ProtoTcDrillHit, 0);
            }
            else if (a == ProtoTc4 && In(4200, 4400))
            {
                ProtoNsBossShape(
                    1,
                    ProtoTowerRules.Circle4,
                    ProtoTowerRules.TowerExBonus,
                    ProtoTcTowerExHit,
                    2); // the checker exists from 3200: violet
            }
        }

        // ON CHARACTER PARRYING SUCCESS with the perfect checker (DamagePlayer's parry branch): _4 -> B11 SET GROUP ACTION Tower_Calling 12
        void ProtoTcParried(AttackZone z)
        {
            if (z.GuardCue != 2 || ProtoNsGroup != ProtoTcGroup || ProtoNsAction != ProtoTc4)
            {
                return;
            }

            ProtoTcParries++;
            ProtoNsParries++;
            Emit("ProtoTcParry", Boss.Position, ProtoTc4P, z.TargetId >= 0 && z.TargetId < Players.Count ? z.TargetId : -1);
            ProtoNsEnter(ProtoTc4P);
        }

        void ProtoTcQaParry()
        {
            if (ProtoNsAction != ProtoTc4)
            {
                return;
            }

            ProtoTcParries++;
            ProtoNsParries++;
            Emit("ProtoTcParry", Boss.Position, ProtoTc4P, -1);
            ProtoNsEnter(ProtoTc4P);
        }

        // ---------------- boss helpers ----------------
        void TcAreaHit(float diameter, float inner, float bonus, string tag)
        {
            var c = EldirPx(Boss.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!ProtoNsCanTouch(p, 0))
                {
                    continue;
                }

                if (ProtoSlashRules.InRing(EldirSprayRules.Distance(c, EldirPx(p.Position)), diameter, inner))
                {
                    ProtoNsHit(p, bonus, tag, 0);
                }
            }
        }

        PlayerState TcFirst(int room)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (TcAlive(Players[i], room))
                {
                    return Players[i];
                }
            }

            return null;
        }

        static bool TcAlive(PlayerState p, int room) => p != null && !p.Departed && p.Hp > 0 && p.RoomId == room;

        bool TcAnyAlive(int room)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (TcAlive(Players[i], room))
                {
                    return true;
                }
            }

            return false;
        }

        // scrren_slash_thin, Target_ID mode (IS 5-1): direction = the aimed player's, Rotate = getAngle(o x, o y, t x, t y - t z - 60, dir) at creation
        void TcAimThin(float x, float y, PlayerState t, int loopMs)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlash, EldirMap(x, y), t.Id);
            o.Progress = 1;
            o.Required = loopMs;
            o.State = 0;
            o.StartHeight = 0;
            o.Direction = t.Facing < 0 ? -1 : 1;
            var q = EldirPx(t.Position);
            int tz = (int)(t.JumpHeight * ProtoSlashRules.HeightPx);
            double ang = ProtoDrilRules.GetAngle((int)x, (int)y, (int)q.x, (int)q.y - tz - (int)ProtoInfinityRules.LineAimZ, o.Direction);
            o.ArcHeight = (float)ang;
            o.Variant = (int)ang;
            Emit("ProtoTcAimLine", o.Position, o.ArcHeight, t.Id);
        }

        void TcAimPair(float y)
        {
            var t = ProtoNsRandomPlayer();

            if (t == null)
            {
                return; // GET TARGET RANDOM 1 -> CK: two lines (rr drawn in data order)
            }

            int x0 = ProtoNsRr(0, (int)ProtoTowerRules.CentreX);
            TcAimThin(x0, y, t, 1000);
            int x1 = ProtoNsRr((int)ProtoTowerRules.CentreX, (int)ProtoTowerRules.MapEndRX);
            TcAimThin(x1, y, t, 1000);
        }

        // _4 T2 Update_Angle_Loop k (1..18): Distance 900 - 40k, Angle 30k, Angle_Line 30k + 90, X = D cos(30k), Y = -D sin(30k), X_0 = 750 cos(Angle_Line),
        //  Y_0 = -750 sin(Angle_Line) (cos / sin of the degree values in radians -- engine-confirmed, data as written), Timer 3500 - 100k; two lines
        //  at mega_warning + (X - X_0, Y - Y_0) / (-1 * X - X_0, -1 * Y - Y_0), z MAP 60, ARG Angle_Line 1 Timer 0, direction = mega_warning's (RIGHT)
        void TcMegaLines(int k)
        {
            var mega = TcFind(NabelObjectiveKind.ProtoTcMega, BossRoom);

            if (mega == null)
            {
                return;
            }

            var m = EldirPx(mega.Position);
            double D = 900 - 40 * k, ang = 30 * k, line = 30 * k + 90;
            double X = D * Math.Cos(ang), Y = -D * Math.Sin(ang), X0 = 750 * Math.Cos(line), Y0 = -750 * Math.Sin(line);
            int timer = 3500 - 100 * k;
            TcThin((float)(m.x + (X - X0)), (float)(m.y + (Y - Y0)), (int)line, timer, 60);
            TcThin((float)(m.x + (-1 * X - X0)), (float)(m.y + (-1 * Y - Y0)), (int)line, timer, 60);
        }

        void TcThin(float x, float y, int rotate, int loopMs, float z)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlash, EldirMap(x, y), -1);
            o.Variant = rotate;
            o.Required = loopMs;
            o.Direction = 1;
            o.State = 0;
            o.StartHeight = z;
            o.Progress = 0;
            Emit("ProtoScreenSlash", o.Position, rotate, -1);
        }

        // scrren_slash_area POS (x, y) z 60, FIX DIRECTION RIGHT, ARG Rotate 1.2 Loop_Time (CF 5-2: 4000 x 2000 x Scale)
        void TcArea(Vector2 px, int rotate, int loopMs)
        {
            ProtoCfArea(px.x, px.y, 1, rotate, 1.2, loopMs);
            var o = EldirObjects[EldirObjects.Count - 1];
            o.StartHeight = 60;
        }

        // towerattack_attack_4_assist (display only): rs(19, 20, 21) -> MAP rs(285, 1285) MAP 480 / MAP 0 MAP rs(190, 490) / MAP 1570 MAP rs(190, 490)
        void TcAssist()
        {
            int w = FzRs(3);
            float x, y;

            if (w == 0)
            {
                x = FzRs(2) == 0 ? 285 : 1285;
                y = 480;
            }
            else
            {
                x = w == 1 ? 0 : ProtoTowerRules.MapEndRX;
                y = FzRs(2) == 0 ? 190 : 490;
            }

            var o = TcSpawn(NabelObjectiveKind.ProtoTcAssist, BossRoom, EldirMap(x, y));
            o.Variant = FzRs(4); // Assist_Dummy rs(0, 1, 2, 3)
            var c = EldirPx(o.Position);
            o.ArcHeight = (float)ProtoDashRules.GetAngle(
                c.x,
                c.y,
                ProtoTowerRules.CentreX,
                ProtoTowerRules.CentreY,
                1) + ProtoNsRr(-10, 10);
            o.Direction = c.x <= ProtoTowerRules.CentreX ? 1 : -1;
        }

        // screen_slash_ex (_3_0 T4 CK B5): POS 0 1 60 on the player, FIX DIRECTION RIGHT, FOLLOWING TARGET 1 1 1, ARG Rotate 2000 2000 3500
        void TcSlashEx(PlayerState p, int rot)
        {
            var q = EldirPx(p.Position);
            float pz = p.JumpHeight * ProtoSlashRules.HeightPx;
            var o = EldirSpawn(NabelObjectiveKind.ProtoScreenSlashEx, EldirMap(q.x, q.y + 1), p.Id);
            o.Direction = 1;
            o.StartHeight = 60 + pz;
            o.TrackingOffset = new Vector2(0, 1);
            o.ArcHeight = 60;
            o.Variant = rot;
            o.Required = 2000;
            o.Hp = 3500;
            o.Progress = 2000;
            o.State = 0;
            o.Counter = 0;
            o.NextActionTick = 0;
            Emit("ProtoTcLaser", o.Position, rot, p.Id);
        }

        // drill_circle (_3_2 CK B10): POS 0 0 MAP 0, FOLLOWING TARGET 1 1 0, ARG 2780 1780 (DD 6-2: CIRCLE 800)
        void TcDrillCircle(PlayerState t)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoDrillCircle, t.Position, t.Id);
            o.Required = 2780;
            o.Progress = 1780;
            o.MaxHp = ProtoDrilRules.CircleDistance;
            o.Hp = (float)(ProtoDrilRules.CircleDistance * (1780.0 / 2780.0));
            o.Variant = 0;
            o.Direction = t.Facing < 0 ? -1 : 1;
            o.State = 0;
            o.StartHeight = 0;
            Emit("ProtoDrillCircle", o.Position, 0, t.Id);
        }
        // _3_1 T0: Dash_Point permutation + normal_slash_target MAP rr(100,500) / rr(550,950) / rr(1000,1400), MAP rr(250,400), ARG k k x 500
        static readonly int[] TcTargetLo = { 100, 550, 1000 }, TcTargetHi = { 500, 950, 1400 };

        void TcSlashTargets()
        {
            int d0 = (int)(NextRandom() % 3u), r1 = (int)(NextRandom() % 2u);
            int d1 = r1 == 0 ? (d0 == 0 ? 1 : 0) : (d0 == 2 ? 1 : 2), d2 = 3 - d0 - d1;

            for (int k = 0; k < 3; k++)
            {
                int point = k == 0 ? d0 : k == 1 ? d1 : d2;
                float x = ProtoNsRr(TcTargetLo[k], TcTargetHi[k]), y = ProtoNsRr(250, 400);
                var o = EldirSpawn(NabelObjectiveKind.ProtoSlashTarget, EldirMap(x, y), -1);
                o.Variant = point;
                o.Progress = point * 500;
                o.State = 0;
                o.Direction = ProtoNsFacing;
                PlayerState best = null;
                int bd = 151;
                var c = EldirPx(o.Position); // [LIMIT] 1: a player at [DISTANCE] <= 150 -> TELEPORT to the closest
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

        // ---------------- the proc (after the boss pass) ----------------
        void UpdateProtoTcProc()
        {
            int alive = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id >= 0 && p.Id < 31 && !p.Departed && p.Hp > 0)
                {
                    alive |= 1 << p.Id;
                }
            }

            tcRebirth = alive & ~ProtoTcAlive;
            ProtoTcAlive = alive; // [ON REBIRTH] reading: a player revived since the last tick
            if (ProtoTcAtkEnd >= 0 && TickIndex >= ProtoTcAtkEnd)
            {
                ProtoTcAtkMask = 0;
                ProtoTcAtkEnd = -1;
            }

            if (ProtoTcMoveEnd >= 0 && TickIndex >= ProtoTcMoveEnd)
            {
                ProtoTcMoveMask = 0;
                ProtoTcMoveEnd = -1;
            }

            if ((ProtoTcCastState == 1 || ProtoTcCastState == 3 || ProtoTcCastState == 4)
                && ProtoTcCastEnd >= 0
                && TickIndex >= ProtoTcCastEnd)
            {
                ProtoTcCastState = 0;
                ProtoTcCastEnd = -1;
            } // NEXT BEHAVIOR -1: the gauge just ends
            if (ProtoTcProc == 0)
            {
                return;
            }

            if ((ProtoTcProc & TcT7) != 0 && TcCtBase(ref ProtoTcB7, MsTicks(500)) && TcTowerCount() > 0)
            {
                ProtoTcProc &= ~TcT7;
                ProtoTcProc |= TcT8;
                ProtoTcB8 = -1;
            } // T7 -> B9
            if ((ProtoTcProc & TcT8) != 0 && TcCtBase(ref ProtoTcB8, MsTicks(100)) && TcTowerCount() < 1)
            {
                ProtoTcNum = 0;
                ProtoTcProc &= ~TcT8;
            } // T8 -> B11 c:Tower_Num = 0
            if ((ProtoTcProc & TcT9) != 0)
            {
                ProtoTcProc &= ~(TcT9 | TcT11);
                ProtoTcProc |= TcT10 | TcT12; // T9 -> B12 at once: T10 / T12 on, T11 off
                ProtoTcCastState = 1;
                ProtoTcCastEnd = TickIndex + MsTicks(ProtoTowerRules.PatternTimerMs);
                ProtoTcUi = 1;
            } // TARGET CASTING 45000 + NUMBERSET IMAGE DRAW START clamp(Tower_Num, 0, 8)
            if ((ProtoTcProc & TcT10) != 0 && ProtoTcNum <= 0)
            {
                ProtoTcProc &= ~TcT10;
                ProtoTcProc |= TcT11;
                ProtoTcB11 = -1;
                TcCastPause();
                Emit("ProtoTcAllBroken", Boss.Position, 0, -1);
            } // T10 -> B22
            if ((ProtoTcProc & TcT11) != 0
                && TcCtBase(ref ProtoTcB11, MsTicks(100))
                && ProtoNsGroup == ProtoTcGroup
                && ProtoNsAction == ProtoTcLoop)
            { // T11 -> B13: boss in attack 76
                ProtoTcProc &= ~(TcT11 | TcT12);
                ProtoNsEnter(ProtoTcL0);
            } // SET GROUP ACTION Tower_Calling 13 (frame 0 runs next tick)
            if ((ProtoTcProc & TcT12) != 0 && ProtoTcTimerEnd >= 0 && TickIndex >= ProtoTcTimerEnd)
            {
                ProtoTcProc &= ~(TcT7 | TcT8 | TcT12);
                ProtoTcProc |= TcT11 | TcT13;
                ProtoTcB11 = -1;
                Emit("ProtoTcTimeUp", Boss.Position, 0, -1);
            } // T12 -> B14
            if ((ProtoTcProc & TcT13) != 0)
            {
                ProtoTcProc &= ~TcT13; // T13 -> CK B17 towers SET CUSTOM ACTION 2 (Tower_End) / B18
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcTower && o.State >= 0)
                    {
                        TcTowerSet(o, 10);
                    }
                }
            }

            if ((ProtoTcProc & TcT20) != 0)
            {
                int n = 0;
                PlayerState only = null;

                for (int i = 0; i < Players.Count; i++)
                {
                    if (TcAlive(Players[i], BossRoom))
                    {
                        n++;
                        only = Players[i];
                    } // T20 ALL MAP PLAYER, IS SAME MAP 1 == 1
                }

                if (n == 1)
                {
                    ProtoTcProc &= ~TcT20;

                    if (only.Id >= 0 && only.Id < 31)
                    {
                        ProtoTcAtkMask |= 1 << only.Id;
                        ProtoTcAtkEnd = TickIndex + MsTicks(50000);
                    }

                    Emit("ProtoTcBuff", only.Position, 0, only.Id);
                }
            }

            if ((ProtoTcProc & TcT21) != 0)
            {
                bool any = false;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!p.Departed && p.Hp > 0 && p.RoomId != BossRoom)
                    {
                        any = true;
                    }
                } // T21 IS SAME MAP 0 > 0
                if (any)
                {
                    ProtoTcProc &= ~TcT21;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (p.Departed || p.Hp <= 0 || p.RoomId == BossRoom || p.Id < 0 || p.Id > 30)
                        {
                            continue;
                        }

                        ProtoTcMoveMask |= 1 << p.Id;
                        Emit("ProtoTcBuff", p.Position, 1, p.Id);
                    }

                    ProtoTcMoveEnd = TickIndex + MsTicks(50000);
                }
            }
        }

        bool TcCtBase(ref int b, int n)
        {
            if (b < 0)
            {
                b = TickIndex;
                return false;
            }

            if (TickIndex - b > n)
            {
                b += n;
                return true;
            }

            return false;
        } // [CHECK TIME] n (ticks), base = first evaluation
        void TcCastPause()
        {
            if (ProtoTcCastState == 1)
            {
                ProtoTcCastLeft = Math.Max(0, (ProtoTcCastEnd - TickIndex) * 1000 / 60);
                ProtoTcCastState = 2;
                ProtoTcCastEnd = -1;
            }
        }

        int TcTowerCount()
        {
            int n = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcTower)
                {
                    n++;
                }
            }

            return n;
        }

        NabelObjective TcFind(NabelObjectiveKind kind, int room)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind && (room < 0 || o.RoomId == room))
                {
                    return o;
                }
            }

            return null;
        }

        NabelObjective TcSpawn(NabelObjectiveKind kind, int room, Vector2 at)
        {
            var o = EldirSpawn(kind, at, -1);
            o.RoomId = room;
            o.Direction = 1;
            o.State = 0;
            return o;
        }

        void TcEv(string kind, Vector2 at, float value, int target, int room)
        {
            Emit(kind, at, value, target);
            Events[Events.Count - 1].RoomId = room;
        }

        // the departure room's door towards the destination (the manager's GATE ENABLE); no manager = closed (the boss room for the whole phase)
        public bool ProtoTcDoorsActive
        {
            get
            {
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var o = EldirObjects[i];

                    if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcManager)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool ProtoTcDoorOpen(int from, int to)
        {
            bool m = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.ProtoTcManager && o.RoomId == from)
                {
                    m = true;
                    break;
                }
            }

            if (!m)
            {
                return false;
            }

            int doors = ProtoTowerRules.Doors(from);
            int bit = to == NeighborRoom(from, -1, 0)
                ? 1
                : to == NeighborRoom(from, 1, 0) ? 2 : to == NeighborRoom(from, 0, -1) ? 4 : to == NeighborRoom(from, 0, 1) ? 8 : 0;
            return bit != 0 && (doors & bit) != 0;
        }

        // [MOVE MAP] (the project's room move; arrival delay / z unconfirmed) + the objects following that player ([follow move map] 1)
        void TcMoveMap(PlayerState p, int room, float x, float y)
        {
            NabelMoveRoom(p, room);
            p.Position = EldirMap(x, y);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active
                    && o.OwnerId == p.Id
                    && (o.Kind == NabelObjectiveKind.ProtoTcNonTarget || o.Kind == NabelObjectiveKind.ProtoTcLastTele))
                {
                    o.RoomId = room;
                    o.Position = p.Position;
                }
            }

            TcEv("ProtoTcMoveMap", p.Position, room, p.Id, room);
        }

        void TcGatherAll(bool includeDead)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Departed || p.RoomId == BossRoom || !includeDead && p.Hp <= 0)
                {
                    continue;
                }

                TcMoveMap(p, BossRoom, ProtoTowerRules.CentreX, ProtoTowerRules.CentreY);
            }
        }

        // ---------------- passive objects ----------------
        void UpdateProtoTcObjects()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (TcKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (!any)
            {
                ProtoTcHeld = 0;
                return;
            }

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !TcKind(o.Kind))
                {
                    continue;
                }

                switch (o.Kind)
                {
                    case NabelObjectiveKind.ProtoTcTower:
                        TcTower(o);
                        break;
                    case NabelObjectiveKind.ProtoTcManager:
                        TcManager(o);
                        break;
                    case NabelObjectiveKind.ProtoTcPenalty:
                        TcPenalty(o);
                        break;
                    case NabelObjectiveKind.ProtoTcTeleporter:
                        TcTeleporterPass(o);
                        break;
                    case NabelObjectiveKind.ProtoTcTarget:
                        TcTarget(o);
                        break;
                    case NabelObjectiveKind.ProtoTcNonTarget:
                        TcNonTargetPass(o);
                        break;
                    case NabelObjectiveKind.ProtoTcLastTele:
                        TcLastTelePass(o);
                        break;
                    case NabelObjectiveKind.ProtoTcMega:
                        TcMega(o);
                        break;
                    case NabelObjectiveKind.ProtoTcAssist:
                        if (TickIndex > o.StateStartTick && FzFrame(o, ProtoTowerRules.AssistEndMs))
                        {
                            o.Active = false;
                        }

                        break; // f9 (670) DESTROY
                    case NabelObjectiveKind.ProtoTcAttacker:
                        TcAttacker(o);
                        break;
                    case NabelObjectiveKind.ProtoTcRing:
                        TcRing(o);
                        break;
                    case NabelObjectiveKind.ProtoTcDesBoom:
                        TcDesBoom(o);
                        break;
                    case NabelObjectiveKind.ProtoTcRestore:
                        TcRestoreStep(o);
                        break;
                    case NabelObjectiveKind.ProtoTcLastBoom:
                        TcLastBoom(o);
                        break;
                }
            }

            TcHold();
            EldirObjects.RemoveAll(o => !o.Active && TcKind(o.Kind));
        }

        void ProtoTcRemoveAll()
        {
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (TcKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => TcKind(o.Kind) || o.Kind == NabelObjectiveKind.ProtoPulseBullet && o.RoomId != BossRoom);

                // project safety (not source data, as Frenzy): nobody stays in another room when the boss leaves the simulation (phase end / wipe)
                foreach (var p in Players)
                {
                    if (p.RoomId != BossRoom && p.RoomId >= 0 && p.RoomId < 9)
                    {
                        NabelMoveRoom(p, BossRoom);
                    }
                }
            }

            ProtoTcProc = ProtoTcUi = ProtoTcCastState = ProtoTcHeld = ProtoTcAtkMask = ProtoTcMoveMask = 0;
            ProtoTcCastEnd = ProtoTcAtkEnd = ProtoTcMoveEnd = ProtoTcTimerEnd = -1;
        }

        // the grabs (ENGINE-Q6-EFFECT 1): targetobject Grab_In (10000, DELAYED DIE), nontarget Grab (no DELAYED DIE), last_teleporter Grab_Last (DELAYED DIE)
        void TcHold()
        {
            int mask = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.State != 1 || o.OwnerId < 0 || o.OwnerId > 30)
                {
                    continue;
                }

                if (o.Kind != NabelObjectiveKind.ProtoTcTarget
                    && o.Kind != NabelObjectiveKind.ProtoTcNonTarget
                    && o.Kind != NabelObjectiveKind.ProtoTcLastTele)
                {
                    continue;
                }

                if ((o.SlashReadyTick & 64) == 0)
                {
                    continue; // the BEGIN GRAB of its first pass happened
                }

                var p = ProtoNsPlayerById(o.OwnerId);

                if (p == null || p.Departed)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.ProtoTcNonTarget && p.Hp <= 0)
                {
                    o.SlashReadyTick &= ~64;
                    continue;
                } // no DELAYED DIE: released on death
                if (TickIndex - o.StateStartTick > MsTicks(10000))
                {
                    o.SlashReadyTick &= ~64;
                    continue;
                } // MAXTIME 10000
                mask |= 1 << o.OwnerId;
            }

            ProtoTcHeld = mask;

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

        void TcSet(NabelObjective o, int state)
        {
            o.State = state;
            o.StateStartTick = TickIndex;
            o.SlashReadyTick &= ~(1 | 2 | 4 | 64);
        }

        int TcAgeU(NabelObjective o) => (TickIndex - o.StateStartTick - 1) * 50; // 1/3 ms since the action's first frame pass
                                                                                 // ---- start_teleporter (109130380)
        void TcTeleporter()
        {
            var o = TcSpawn(NabelObjectiveKind.ProtoTcTeleporter, BossRoom, EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY));
            Emit("ProtoTcTeleporter", o.Position, 0, -1);
            var c = EldirPx(o.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!TcAlive(p, BossRoom))
                {
                    continue;
                }

                Emit("ProtoTcPush", p.Position, 0, p.Id);
            } // ON SET [SUPER DAMAGE] (no push modelled: unconfirmed)
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!TcCanTouch(p, BossRoom))
                {
                    continue; // ON SET WHICH ENEMY [DISTANCE] <= 400 [IS DAMAGE ENABLE] 3 -> APPEND HIT start_boom
                }

                if (EldirSprayRules.Distance(c, EldirPx(p.Position)) <= ProtoTowerRules.StartRadius)
                {
                    TcHit(p, ProtoTowerRules.StartBonus, ProtoTcStartHit, BossRoom);
                }
            }
        }

        // Teleporter_Grab ON SET: the closest player within 100 -> the remaining one; none -> T2 next pass
        void TcTeleporterGrab(NabelObjective o)
        {
            TcSet(o, 1);
            // 2026-11-20 user decision A (option A, party-size scaling; the source has no solo branch): a solo party leaves nobody behind -- no
            //  remaining player is picked, the solo player is sent out like a non-target (seat 1 -> (1,1)) and walks the tower ring; the boss
            //  stays idle while the boss room is empty (_2_Loop's "living boss-room player" check).
            //  2026-12-06 user decision (12-player interfere): one remaining player PER PARTY (up to 3) -- every present party runs this grab on its own
            //  seats (party seat = PartyDashSeat); the owner party is the original path below, the other parties follow it (TcGrabGuests), each
            //  party's remaining seat in TcSeatOf(party). Pending guest parties (T2) are bits of o.Counter.
            int own = InterfereOwnerParty;

            if (TcPartyCount(own) <= 1)
            {
                SetTcSeat(own, ProtoTowerRules.NoRemainingSeat);
                o.Progress = 4;
                Emit("ProtoTcSeat", o.Position, ProtoTowerRules.NoRemainingSeat, -1);
                TcGrabGuests(o);
                return;
            }

            var c = EldirPx(o.Position);
            PlayerState best = null;
            int bd = int.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!TcAlive(p, BossRoom) || !InParty(p, own))
                {
                    continue;
                }

                int d = EldirSprayRules.Distance(c, EldirPx(p.Position));

                if (d <= ProtoTowerRules.GrabRadius && d < bd)
                {
                    bd = d;
                    best = p;
                }
            }

            if (best != null)
            {
                TcPickRemaining(best);
                o.Progress = 4;
            }
            else
            {
                o.Progress = 2; // B1: T3 on / B2: T2 on
            }

            TcGrabGuests(o);
        }

        // present (not departed) seats of a party; ActivePartyCount without a roster
        int TcPartyCount(int party)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (!Players[i].Departed && InParty(Players[i], party))
                {
                    n++;
                }
            }

            return n;
        }

        bool TcNonTargetSeat(PlayerState p) => PartyDashSeat(p) != TcSeatOf(PartyOf(p)); // T3 FILTER seatIndex != c:Tower_TargetSeat (the player's own party)
        void TcGrabGuests(NabelObjective o)
        {
            int gm = GuestPartyMask;
            o.Counter = 0;

            if (gm == 0)
            {
                return;
            }

            var c = EldirPx(o.Position);

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((gm >> q & 1) == 0)
                {
                    continue;
                }

                if (TcPartyCount(q) <= 1)
                {
                    SetTcSeat(q, ProtoTowerRules.NoRemainingSeat);
                    Emit("ProtoTcSeat", o.Position, ProtoTowerRules.NoRemainingSeat, -1);
                    continue;
                }

                PlayerState best = null;
                int bd = int.MaxValue;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!TcAlive(p, BossRoom) || !InParty(p, q))
                    {
                        continue;
                    }

                    int d = EldirSprayRules.Distance(c, EldirPx(p.Position));

                    if (d <= ProtoTowerRules.GrabRadius && d < bd)
                    {
                        bd = d;
                        best = p;
                    }
                }

                if (best != null)
                {
                    TcPickRemaining(best);
                }
                else
                {
                    o.Counter |= 1 << q;
                }
            }
        }

        void TcPickRemaining(PlayerState p)
        {
            int seat = PartyDashSeat(p);
            SetTcSeat(PartyOf(p), seat);
            var t = EldirSpawn(NabelObjectiveKind.ProtoTcTarget, p.Position, p.Id);
            t.RoomId = p.RoomId;
            t.Required = seat;
            t.State = 0;
            t.Direction = 1;
            t.Variant = -1;
            Emit("ProtoTcSeat", p.Position, seat, p.Id);
        }

        void TcTeleporterPass(NabelObjective o)
        {
            if (o.State != 1 || TickIndex <= o.StateStartTick)
            {
                return;
            }

            if ((o.Progress & 2) != 0)
            {
                PlayerState best = null;
                int bd = int.MaxValue;
                var c = EldirPx(o.Position);
                int own = InterfereOwnerParty; // T2 WHICH PLAYER [HP] > 0 GET TARGET 1 DISTANCE LOW
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!TcAlive(p, BossRoom) || !InParty(p, own))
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
                    TcPickRemaining(best);
                    o.Progress = 4;
                }
            }

            if (o.Counter != 0)
            {
                var c = EldirPx(o.Position); // the pending guest parties' T2 (user decision 2026-12-06)
                for (int q = 0; q < InterfereRules.MaxParties; q++)
                {
                    if ((o.Counter >> q & 1) == 0)
                    {
                        continue;
                    }

                    PlayerState best = null;
                    int bd = int.MaxValue;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!TcAlive(p, BossRoom) || !InParty(p, q))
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
                        TcPickRemaining(best);
                        o.Counter &= ~(1 << q);
                    }
                }
            }

            if ((o.Progress & 4) != 0 && o.Counter == 0)
            { // T3 WHICH PLAYER FILTER seatIndex != c:Tower_TargetSeat -> nontarget each, DESTROY
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (TcAlive(p, BossRoom) && TcNonTargetSeat(p))
                    {
                        TcNonTarget(p);
                    }
                }

                o.Active = false;
            }
        }

        // ---- tower_targetobject (109129163): FOLLOWING TARGET 1 0 1 (x / z of the player)
        void TcTarget(NabelObjective o)
        {
            var p = ProtoNsPlayerById(o.OwnerId);

            if (o.State <= 1 && p != null)
            {
                o.Position = EldirMap(EldirPx(p.Position).x, EldirPx(o.Position).y);
            }

            if (o.State == 2 && o.Variant > 0)
            {
                ProtoObjStep(o);
            }

            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            int a = TcAgeU(o);

            if (o.State == 0)
            {
                if (p != null)
                {
                    TcSet(o, 1);
                }

                return;
            } // Target_Passive LIMIT 1: move parent -> Init seat, custom 0
            if (o.State == 1)
            {
                if (a == 0 && p != null)
                {
                    o.SlashReadyTick |= 64;
                    TcGrabStart(p);
                    Emit("ProtoTcGrab", p.Position, 0, p.Id);
                    o.StartHeight = 0;
                }

                return;
            } // Grab_In: BEGIN GRAB 10000 DELAYED DIE (+ z 80)
            if (o.State == 2)
            {
                if (a == 0)
                {
                    ProtoObjMove(o, EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY), 50, 1, ProtoTowerRules.TargetMoveMs);
                } // Move: [TIME] 600 DEST 785 340 50 ACCEL (the grab ended at the change)
                if (a >= ProtoTowerRules.TargetMoveMs * 3)
                {
                    TcSet(o, 3);
                }

                return;
            } // DELAY DO BEHAVIOR 600 -> custom 2
            if (o.State == 3)
            {
                if (p != null)
                {
                    TcCoolReset(p);
                }

                o.Active = false;
            } // GrabOff: END GRAB STATE 4 + SKILL COOLTIME REDUCE 100 %, DESTROY
        }

        // ---- tower_nontargetobject (109129164): FOLLOWING TARGET 1 1 1
        void TcNonTarget(PlayerState p)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoTcNonTarget, p.Position, p.Id);
            o.RoomId = p.RoomId;
            o.Required = PartyDashSeat(p);
            o.State = 0;
            o.Direction = 1;
            o.Variant = -1;
        }

        void TcNonTargetPass(NabelObjective o)
        {
            var p = ProtoNsPlayerById(o.OwnerId);

            if (o.State <= 1 && p != null && p.RoomId == o.RoomId)
            {
                o.Position = p.Position;
            }

            if ((o.State == 2 || o.State == 3) && o.Variant > 0)
            {
                ProtoObjStep(o);
            }

            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            int a = TcAgeU(o);

            if (o.State == 0)
            {
                if (p != null)
                {
                    o.Required = PartyDashSeat(p);
                    TcSet(o, 1);
                }

                return;
            } // NonTarget_Passive LIMIT 1: Target_Seat = seatIndex, custom 0
            if (o.State == 1)
            {
                if (a == 0 && p != null)
                {
                    o.SlashReadyTick |= 64;
                    TcGrabStart(p);
                    Emit("ProtoTcGrab", p.Position, 1, p.Id);
                } // Grab: BEGIN GRAB (+ z 120 in 300)
                if (a >= ProtoTowerRules.NonGrabMs * 3)
                {
                    TcSet(o, 2);
                }

                return;
            } // DELAY DO BEHAVIOR 350 -> custom 1
            if (o.State == 2)
            {
                if (a == 0)
                {
                    int s = o.Required;
                    o.Counter = s >= 0 && s <= 3
                        ? ProtoTowerRules.Room(ProtoTowerRules.OutGX[s], ProtoTowerRules.OutGY[s])
                        : -1; // Move_Out: Update_Seat_k (else Out (0, 0) = no room)
                    o.StartHeight = 0;
                    ProtoObjMove(o, o.Position, ProtoTowerRules.OutZ, 1, ProtoTowerRules.MoveOutMoveMs);
                    Emit("ProtoTcSend", o.Position, o.Counter, p != null ? p.Id : -1);
                }

                if (a >= ProtoTowerRules.MoveOutMs * 3)
                {
                    TcSet(o, 3);
                }

                return;
            } // DELAY 550 -> custom 2
            if (o.State == 3)
            {
                if (a == 0)
                {
                    if (p != null && o.Counter >= 0)
                    {
                        int s = o.Required;
                        TcMoveMap(p, o.Counter, ProtoTowerRules.OutPosX[s], ProtoTowerRules.OutPosY);
                        o.Position = p.Position;
                        o.RoomId = o.Counter;
                    } // MOVE MAP Out_X Out_Y Move_Pos 700
                    o.SlashReadyTick |= 1;
                    o.NextActionTick = TickIndex;
                } // T1 on ([CHECK TIME EX] 400 from here)
                if ((o.SlashReadyTick & 1) != 0 && (TickIndex - o.NextActionTick) * 50 >= ProtoTowerRules.GrabOffCheckMs * 3)
                { // T1: in the Out map
                    if (o.Counter >= 0 && o.RoomId == o.Counter)
                    {
                        o.SlashReadyTick &= ~1;
                        o.SlashReadyTick |= 2;
                        o.NextActionTick = TickIndex;
                        o.Position = EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.CentreY); // TELEPORT (785, 340, 700) MOVE ME
                        o.StartHeight = ProtoTowerRules.OutZ;
                        ProtoObjMove(o, o.Position, 0, 1, ProtoTowerRules.FallMs);
                    }
                }

                if ((o.SlashReadyTick & 2) != 0 && TickIndex - o.NextActionTick > MsTicks(ProtoTowerRules.GrabOffEndMs))
                {
                    if (p != null)
                    {
                        TcCoolReset(p);
                    }

                    o.Active = false;
                } // T2 [CHECK TIME] 500 -> B4 (cooltimes, END GRAB 0) + B3 DESTROY
            }
        }

        // ---- tower_attack/last_teleporter (109130039): FOLLOWING TARGET 1 1 0
        void TcLastTele(PlayerState p)
        {
            var o = EldirSpawn(NabelObjectiveKind.ProtoTcLastTele, p.Position, p.Id);
            o.RoomId = p.RoomId;
            o.Required = PartyDashSeat(p);
            o.State = 0;
            o.Direction = 1;
            o.Variant = -1;
        }

        void TcLastTelePass(NabelObjective o)
        {
            var p = ProtoNsPlayerById(o.OwnerId);

            if (o.State == 0 && p != null && p.RoomId == o.RoomId)
            {
                o.Position = p.Position;
            }

            if (o.State >= 1 && o.Variant > 0)
            {
                ProtoObjStep(o);
            }

            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            int a = TcAgeU(o);

            if (o.State == 0)
            {
                if (p != null)
                {
                    TcSet(o, 1);
                }

                return;
            }

            if (o.State == 1)
            {
                if (a == 0 && p != null)
                {
                    o.SlashReadyTick |= 64;
                    TcGrabStart(p);
                    Emit("ProtoTcGrab", p.Position, 2, p.Id);
                    ProtoObjMove(o, o.Position, 120, 1, 300);
                } // Grab_Last: BEGIN GRAB DELAYED DIE, z +120 in 300
                if (a >= ProtoTowerRules.LastGrabMs * 3)
                {
                    TcSet(o, 2);
                }

                return;
            } // DELAY 350
            if (o.State == 2)
            {
                if (a == 0)
                {
                    ProtoObjMove(
                        o,
                        o.Position,
                        o.StartHeight + 500,
                        3,
                        ProtoTowerRules.LastMoveMs); // Move_In: [TIME] 200 z +500 REVERSE ACCEL
                }

                if (a >= ProtoTowerRules.LastMoveInMs * 3)
                {
                    TcSet(o, 3);
                }

                return;
            } // DELAY 250
            if (o.State == 3)
            {
                if (a == 0)
                {
                    if (p != null && !p.Departed)
                    {
                        TcMoveMap(p, BossRoom, ProtoTowerRules.CentreX, ProtoTowerRules.CentreY);
                        Emit("ProtoTcReturn", p.Position, BossRoom, p.Id);
                    }

                    o.SlashReadyTick |= 1;
                    o.NextActionTick = TickIndex - MsTicks(ProtoTowerRules.LastCheckMs);
                } // MOVE MAP 2 1 785 340 0
                if ((o.SlashReadyTick & 1) != 0 && TickIndex - o.NextActionTick >= MsTicks(ProtoTowerRules.LastCheckMs))
                {
                    o.NextActionTick += MsTicks(ProtoTowerRules.LastCheckMs); // T1 [CHECK TIME EX] 500 [IMMEDIATE]
                    if (p != null && p.RoomId == BossRoom)
                    {
                        o.SlashReadyTick &= ~1;
                        o.SlashReadyTick |= 2;
                        o.NextActionTick = TickIndex;
                        o.RoomId = BossRoom; // TELEPORT MAP 785 MAP 785 MAP 500 (y map-clamped, unconfirmed 13)
                        o.Position = EldirMap(ProtoTowerRules.CentreX, ProtoTowerRules.MapEndDY);
                        o.StartHeight = 500;
                        ProtoObjMove(o, o.Position, 0, 1, ProtoTowerRules.FallMs);
                    }
                }

                if ((o.SlashReadyTick & 2) != 0 && TickIndex - o.NextActionTick > MsTicks(ProtoTowerRules.GrabOffEndMs))
                {
                    o.Active = false; // T2 [CHECK TIME] 500 -> END GRAB 0 + DESTROY
                }
            }
        }

        void TcGrabStart(PlayerState p)
        {
            CancelPlayerAction(p);
            p.DashTime = p.LungeTime = 0;
        } // BEGIN GRAB: the held player's action stops (state 9)
        void TcCoolReset(PlayerState p)
        {
            if (p == null || p.Departed)
            {
                return;
            }

            for (int i = 0; i < p.Cooldowns.Length; i++)
            {
                p.Cooldowns[i] = 0f;
            }

            Emit("ProtoTcCoolReset", p.Position, 0, p.Id);
        } // SKILL COOLTIME REDUCE TIME PERCENT 100
          // ---- mega_warning (109129169)
        void TcMega(NabelObjective o)
        {
            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            int a = TcAgeU(o);

            if ((o.Progress & 1) == 0 && a > ProtoTowerRules.MegaTrackMs * 3 && a <= ProtoTowerRules.MegaEndMs * 3)
            {
                o.Progress |= 1; // > 1000: T4 on
            }

            if (a > ProtoTowerRules.MegaEndMs * 3)
            {
                o.Progress &= ~1;
                o.Active = false;
                return;
            } // > 4320: T4 off, DESTROY
            if ((o.Progress & 1) != 0)
            {
                var t = TcFirst(o.RoomId);

                if (t != null)
                {
                    var c = EldirPx(o.Position);
                    var q = EldirPx(t.Position); // T4 every pass: Target_Angle = cycle(getAngle(o, t, 1), 0, 360)
                    double g = ProtoDrilRules.GetAngle((int)c.x, (int)c.y, (int)q.x, (int)q.y, 1);
                    g %= 360;

                    if (g < 0)
                    {
                        g += 360;
                    }

                    o.ArcHeight = (float)g;
                }
            }
        }

        // ---- towerattacker (109130382): LIMIT 1 the room's towers -> RESTORE HP -1 x HP_Less(10) % 100 1, DESTROY
        void TcAttacker(NabelObjective o)
        {
            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var t = EldirObjects[i];

                if (t.Active && t.Kind == NabelObjectiveKind.ProtoTcTower && t.RoomId == o.RoomId)
                {
                    TcRestore(t, ProtoTowerRules.AttackerPct, ProtoTowerRules.AttackerMs, 1);
                }
            }

            o.Active = false;
        }

        void TcRestore(NabelObjective t, int pct, int ms, int heal)
        {
            var r = EldirSpawn(NabelObjectiveKind.ProtoTcRestore, t.Position, t.Id);
            r.RoomId = t.RoomId;
            r.Hp = RaidHp.PercentOf((long)t.MaxHp, pct); // 2026-12-11 whole-number heal total
            r.MaxHp = 0;
            r.Required = ms;
            r.Variant = heal;
            TcEv("ProtoTcRestore", t.Position, pct, -1, t.RoomId);
            TcRestoreStep(r);
        }

        void TcRestoreStep(NabelObjective r)
        { // RESTORE HP: linear over a ms from the execution (0 = at once), HP LIMIT 1
            NabelObjective t = null;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Id == r.OwnerId)
                {
                    t = o;
                    break;
                }
            }

            if (t == null)
            {
                r.Active = false;
                return;
            }

            double frac = r.Required <= 0 ? 1 : Math.Min(1.0, (TickIndex - r.SpawnTick) * 1000.0 / 60 / r.Required);
            float target = (float)Math.Floor(r.Hp * frac); // 2026-12-11 whole numbers: the tower HP stays an integer
            t.Hp = Math.Max(1f, Math.Min(t.MaxHp, t.Hp + (target - r.MaxHp)));
            r.MaxHp = target;

            if (frac >= 1)
            {
                r.Active = false;
            }
        }

        // ---- towerattack_manager (109130036)
        void TcManager(NabelObjective m)
        {
            if (TickIndex <= m.StateStartTick || (m.Progress & 1) != 0)
            {
                return;
            }

            m.Progress |= 1; // Init_Manager LIMIT 1: doors (B0-B4, ProtoTowerRules.Doors), direction (x 1 RIGHT, 2 RANDOM, 3 LEFT)
            int gx = ProtoTowerRules.GridX(m.RoomId);
            m.Direction = gx == 1 ? 1 : gx == 3 ? -1 : (NextRandom() % 2u == 0 ? 1 : -1);

            if (m.Variant == 1)
            { // T LIMIT 1 Tower_Create == 1 (205 != 1) -> B8 SUMMON MONSTER 109017265 MAP 785 MAP 340 MAP 0 [CREATE OTHER MAP] TARGET 0 0
                var t = TcSpawn(
                    NabelObjectiveKind.ProtoTcTower,
                    m.RoomId,
                    EldirMap(ProtoTowerRules.ManagerTowerX, ProtoTowerRules.ManagerTowerY));
                t.State = -1;
                t.Direction = m.Direction;
                t.MaxHp = t.Hp = RaidHp.Round(ProtoTowerRules.TowerMaxHp(Boss.MaxHp)); // 2026-12-11 whole-number tower HP
                t.Required = t.NextActionTick = TickIndex + MsTicks(ProtoTowerRules.InitCoolMs);
                t.Counter = 0;
                t.Progress = 0;
                TcEv("ProtoTcTowerSpawn", t.Position, m.RoomId, -1, m.RoomId);
            }
        }

        // ---- towerattack_manager_penalty (109131041)
        void TcPenalty(NabelObjective o)
        {
            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            if (o.State == 0)
            { // [CHECK TIME] 100: boss-room players (INCLUDE DEAD) with getPlayerDieState(seatIndex) 2 or 3 -> custom 0
                if (!FzCt(o, ProtoTowerRules.PenaltyCheckMs))
                {
                    return;
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Departed || p.RoomId != BossRoom)
                    {
                        continue;
                    }

                    if (TcDieState(p) == 2 || TcDieState(p) == 3)
                    {
                        TcPenaltyOn(o);
                        break;
                    }
                }

                return;
            }

            if ((o.Progress & 1) != 0)
            {
                o.Progress &= ~1;
                o.Progress |= 2 | 8;
                o.NextActionTick = TickIndex + MsTicks(ProtoTowerRules.PenaltyCastMs);
                Emit("ProtoTcPenaltyCast", o.Position, ProtoTowerRules.PenaltyCastMs, -1);
            } // T1 B1 TARGET CASTING 7000, T2 / T5 on
            if ((o.Progress & 2) != 0 && tcRebirth != 0)
            {
                o.Progress &= ~(2 | 8);
                o.NextActionTick = -1;
                Emit("ProtoTcPenaltyEnd", o.Position, 0, -1);
                EldirState(o, 0);
                return;
            } // T2 [ON REBIRTH] -> cancel, SET STAND ACTION
            if (o.NextActionTick >= 0 && TickIndex >= o.NextActionTick)
            {
                o.NextActionTick = -1;
                o.Progress |= 4;
            } // the cast's end: NEXT BEHAVIOR 3 -> T3 on
            if ((o.Progress & 4) != 0)
            {
                o.Progress &= ~4;
                ProtoTcPenaltyFires++;
                Emit("ProtoTcPenaltyEnd", o.Position, 1, -1); // T3 boss -> CK B4 SET ATTACK ACTION 85
                if (ProtoNsGroup == ProtoTcGroup)
                {
                    ProtoNsEnter(ProtoTcL0);
                }
            }

            if ((o.Progress & 8) != 0
                && ProtoNsGroup == ProtoTcGroup
                && (ProtoNsAction == ProtoTcL0 || ProtoNsAction == ProtoTcL1 || ProtoNsAction == ProtoTcL2))
            {
                o.NextActionTick = -1;
                o.Active = false;
                Emit("ProtoTcPenaltyEnd", o.Position, 2, -1);
            } // T5 -> B6
        }

        void TcPenaltyOn(NabelObjective o)
        {
            EldirState(o, 1);
            o.Progress = 1;
            o.NextActionTick = -1; // Penalty_On ON SET: Update_Penalty_Normal, NOTICE, T1 on
            ProtoTcPenalty = Math.Max(0, Math.Min(ProtoTowerRules.PenaltyMax, ProtoTcPenalty + ProtoTowerRules.PenaltyStep));
            Emit("ProtoTcPenalty", o.Position, ProtoTcPenalty, -1);
            Emit("ProtoTcNotice", o.Position, 4, -1);
        }

        // getPlayerDieState(seat): 1 alive / 2 dead / 0 empty seat (3 never produced here); seatIndex() = ProtoDashSeat (-1 for the 4th player -> 0, unconfirmed)
        int TcDieState(PlayerState p)
        {
            int seat = PartyDashSeat(p);

            if (seat < 0)
            {
                return 0;
            }

            return p.Hp > 0 ? 1 : 2;
        }

        // ---- theprototype_tower (109017263 / 109017265)
        void TcTowerSet(NabelObjective t, int state)
        {
            t.State = state;
            t.StateStartTick = TickIndex;

            if (state == 10)
            {
                t.Progress &= ~1;
            }
        } // Tower_End ON SET: icon off, proc T1 off
        bool TcTowerHittable(NabelObjective t) => t.Active
            && t.State >= 0
            && t.State != 7
            && t.State != 9
            && t.State != 10
            && !(t.State == 0 && (TickIndex - t.StateStartTick) * 50 < ProtoTowerRules.IncomHitFromMs * 3);

        void TcTower(NabelObjective t)
        {
            if (t.State < 0)
            {
                if (TickIndex > t.SpawnTick)
                {
                    t.Progress |= 1;
                    t.Variant = ProtoTowerRules.DestroyId(t.RoomId);
                    TcTowerSet(t, 0);
                }

                return;
            } // proc T0 / T3 LIMIT 1 -> custom 0 Incomming
            if (TickIndex > t.StateStartTick)
            { // the action ctx (frame triggers from the tick after the entry)
                switch (t.State)
                {
                    case 0:
                        if (FzFrame(t, ProtoTowerRules.IncomStandMs))
                        {
                            TcTowerSet(t, 1);
                        }

                        break; // Incomming f7: CHANGE ACTION FILE STAY Tower_Stay.act, SET STAND ACTION
                    case 1:
                        if (TickIndex % ProtoTowerRules.AiThinkTicks == 0 && TcAnyAlive(t.RoomId))
                        { // Action.lua think 500: isTargetAttackArea (the room)
                            if (NextRandom() % 2u == 0)
                            {
                                if (TickIndex >= t.Required)
                                {
                                    t.Required = TickIndex + MsTicks(ProtoTowerRules.CoolMs);
                                    TcTowerSet(t, 2);
                                    TcEv("ProtoTcTowerAttack", t.Position, t.RoomId * 10, -1, t.RoomId);
                                }
                            }
                            else if (TickIndex >= t.NextActionTick)
                            {
                                t.NextActionTick = TickIndex + MsTicks(ProtoTowerRules.CoolMs);
                                TcTowerSet(t, 5);
                                TcEv("ProtoTcTowerAttack", t.Position, t.RoomId * 10 + 3, -1, t.RoomId);
                            }
                        }
                        break;
                    case 2:
                        if (FzFrame(t, 0))
                        {
                            t.Counter = 0;
                        }

                        if (FzFrame(t, ProtoTowerRules.Att0NextMs))
                        {
                            TcTowerSet(t, 3);
                        }

                        break; // Tower_Attack_0: Init_Num_0; f7 SET ATTACK ACTION 1
                    case 3:
                        if (FzFrame(t, 0))
                        {
                            t.Counter++; // Tower_Attack_0_1 f0 Update_Num_0 (+ warning CIRCLE 2000 1900 + 600, TARGET CASTING 1900)
                        }

                        if (FzFrame(t, ProtoTowerRules.Att0RingMs))
                        {
                            TcRingSpawn(t); // f5 ringwave
                        }

                        if (FzFrame(t, ProtoTowerRules.Att0LoopMs))
                        {
                            TcTowerSet(t, t.Counter >= ProtoTowerRules.Att0Max ? 4 : 3);
                        }

                        break; // f10 Num >= 3 -> attack 2 else attack 1 again
                    case 4:
                        if (FzFrame(t, ProtoTowerRules.Att0EndMs))
                        {
                            TcTowerSet(t, 8);
                        }

                        break; // Tower_Attack_0_2 f9 -> custom 3
                    case 5:
                        if (FzFrame(t, 0) || FzFrame(t, ProtoTowerRules.Att1ResetMs))
                        {
                            t.Counter = 0;
                        }

                        if (FzFrame(t, ProtoTowerRules.Att1NextMs))
                        {
                            TcTowerSet(t, 6);
                        }

                        break; // Tower_Attack_1 f0 / f4 Init_Num_1, f5 -> attack 4
                    case 6:
                        if (FzCtx(t, ProtoTowerRules.Att1EveryMs))
                        {
                            t.Counter++;
                            TcTowerBullet(t);
                        } // Tower_Attack_1_1 T1 [CHECK TIME EX] 250 [IMMEDIATE]
                        if (t.Counter >= ProtoTowerRules.Att1Max)
                        {
                            TcTowerSet(t, 7);
                        }

                        break; // T2 Num >= 20 -> attack 5
                    case 7:
                        if (FzFrame(t, ProtoTowerRules.Att1EndMs))
                        {
                            TcTowerSet(t, 8);
                        }

                        break; // Tower_Attack_1_2 f4 -> custom 3
                    case 8:
                        if (FzCt(t, ProtoTowerRules.WaitMs))
                        {
                            TcTowerSet(t, 1);
                        }

                        break; // Tower_Att_Wait [CHECK TIME] 3000 -> SET STAND ACTION
                    case 9: // Tower_Attack_Destroy
                        if (FzFrame(t, 0))
                        {
                            bool last = ProtoTcNum <= 1;
                            ProtoTcNum = Math.Max(0, Math.Min(ProtoTowerRules.TowerNumMax, ProtoTcNum - 1));
                            ProtoTcBroken++;
                            TcEv("ProtoTcTowerBroken", t.Position, ProtoTcNum, -1, t.RoomId);

                            if (last)
                            {
                                TcKillTower(t);
                                return;
                            } // B2: the last tower -> DESTROY at once (no blast)
                            t.Progress |= 2;
                        } // B3: T0 on
                        if ((t.Progress & 2) != 0 && FzCt(t, ProtoTowerRules.DestroyBoomMs))
                        {
                            t.Progress &= ~2;
                            int gx = ProtoTowerRules.GridX(t.RoomId), gy = ProtoTowerRules.GridY(t.RoomId); // T0 [CHECK TIME] 100 LIMIT 1
                            int[] dx = { 0, -1, 1, 0, 0 }, dy = { 0, 0, 0, -1, 1 };

                            for (int k = 0; k < 5; k++)
                            {
                                int room = ProtoTowerRules.Room(gx + dx[k], gy + dy[k]);

                                if (room < 0)
                                {
                                    continue; // CREATE OTHER MAP TARGET dx dy (out of grid / x 0: skipped)
                                }

                                var d = TcSpawn(NabelObjectiveKind.ProtoTcDesBoom, room, t.Position);
                                d.OwnerId = t.Id;
                                d.Variant = t.Variant;
                                d.Counter = 0;
                            }
                        }
                        if (FzFrame(t, ProtoTowerRules.DestroyEndMs))
                        {
                            TcKillTower(t);
                            return;
                        } // f65 DESTROY
                        break;
                }
            }

            if ((t.Progress & 1) != 0 && t.Hp <= 1f)
            {
                t.Progress &= ~1;
                TcTowerSet(t, 9);
            } // proc T1: o:getHP() <= 1 -> custom 1 (after the action ctx)
        }

        void TcKillTower(NabelObjective t)
        {
            t.Active = false; // DESTROY: DESTROY WHEN PARENT DIE children go with it
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active)
                {
                    continue;
                }

                if ((o.Kind == NabelObjectiveKind.ProtoTcRing || o.Kind == NabelObjectiveKind.ProtoTcDesBoom || o.Kind == NabelObjectiveKind.ProtoTcRestore)
                    && o.OwnerId == t.Id)
                {
                    o.Active = false;
                }
                else if (o.Kind == NabelObjectiveKind.ProtoPulseBullet && o.SlashReadyTick == t.Id)
                {
                    o.Active = false;
                }
            }
        }

        void TcTowerBullet(NabelObjective t)
        { // pulse_bullet POS rr(-60,60) 0 200, ARG rr(-300,300) rr(-120,120) rr(80,120) 2000 (NS 4-2; Loop_Time -> rr(1000, 3000))
            int rx = ProtoNsRr(-60, 60), sx = ProtoNsRr(-300, 300), sy = ProtoNsRr(-120, 120), sz = ProtoNsRr(80, 120);
            var c = EldirPx(t.Position);
            var o = EldirSpawn(NabelObjectiveKind.ProtoPulseBullet, EldirMap(c.x + (t.Direction > 0 ? rx : -rx), c.y), -1);
            o.RoomId = t.RoomId;
            o.StartHeight = ProtoTowerRules.BulletZ;
            o.Direction = t.Direction;
            o.State = 0;
            o.Counter = 0;
            o.SlashReadyTick = t.Id;
            o.TrackingOffset = new Vector2(sx, sy);
            o.ArcHeight = sz;
            o.Required = ProtoNsRr(ProtoTowerRules.BulletLoopMs - 1000, ProtoTowerRules.BulletLoopMs + 1000);
            var p = EldirPx(o.Position);
            ProtoObjMove(o, EldirMap(p.x + (o.Direction > 0 ? sx : -sx), p.y + sy), o.StartHeight + sz, 1, ProtoSlashRules.BulletStartMs);
        }

        // ---- ringwave (109130381)
        void TcRingSpawn(NabelObjective t)
        {
            var o = TcSpawn(NabelObjectiveKind.ProtoTcRing, t.RoomId, t.Position);
            o.OwnerId = t.Id;
            o.Direction = t.Direction;
            o.Counter = 0;
            o.Hp = ProtoTowerRules.RingMin;
            int mask = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (TcAlive(p, t.RoomId) && p.Id >= 0 && p.Id < 31)
                {
                    mask |= 1 << p.Id;
                }
            }

            o.Progress = mask; // ON SET [WHICH ENEMY]: the target list is copied now
            TcEv("ProtoTcRing", o.Position, t.RoomId, -1, t.RoomId);
        }

        void TcRing(NabelObjective o)
        {
            int ms = (TickIndex - o.SpawnTick) * 50 / 3;
            int r = ProtoTowerRules.RingRadius(ms);
            o.Hp = r;

            if (ms > 0)
            {
                var c = EldirPx(o.Position); // TARGET EXTEND CIRCLE every tick (r stays at MAX after TIME until the object goes at 2050): r - 66 < d <= r, z < 5, once per target
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Id < 0
                        || p.Id > 30
                        || (o.Progress & (1 << p.Id)) == 0
                        || (o.Counter & (1 << p.Id)) != 0
                        || !TcCanTouch(p, o.RoomId))
                    {
                        continue;
                    }

                    if (p.JumpHeight * ProtoSlashRules.HeightPx >= ProtoTowerRules.RingMaxZ)
                    {
                        continue;
                    }

                    int d = EldirSprayRules.Distance(c, EldirPx(p.Position));

                    if (d > r - ProtoTowerRules.RingThick && d <= r)
                    {
                        o.Counter |= 1 << p.Id;
                        TcHit(p, ProtoTowerRules.RingBonus, ProtoTcRingHit, o.RoomId);
                    }
                }
            }

            if (TickIndex > o.StateStartTick && FzFrame(o, ProtoTowerRules.RingEndMs))
            {
                o.Active = false; // f1 (2050) DESTROY
            }
        }

        // ---- des_boom (109130054)
        void TcDesBoom(NabelObjective d)
        {
            if (TickIndex <= d.StateStartTick)
            {
                return;
            }

            if (d.State == 0)
            {
                if (FzFrame(d, 0))
                {
                    if (d.RoomId == BossRoom)
                    {
                        d.Active = false;
                        return;
                    }

                    TcEv("ProtoTcDesBoom", d.Position, d.RoomId, -1, d.RoomId);
                } // T2 LIMIT 1: (2,1) -> DESTROY, else T0 warning 3000 / 5000
                if (FzCt(d, ProtoTowerRules.DesWarnMs))
                {
                    TcSet(d, 1); // T1 [CHECK TIME] Warning_Time -> custom 0 Des_Boom
                }

                return;
            }

            if (FzCtx(d, ProtoTowerRules.DesEveryMs) && d.Counter < ProtoTowerRules.DesHits)
            {
                d.Counter++; // T1 [CHECK TIME EX] 200 [REPEAT] 4 [IMMEDIATE]: every enemy of the map
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (TcCanTouch(p, d.RoomId))
                    {
                        TcHit(p, ProtoTowerRules.DesBonus, ProtoTcBoomHit, d.RoomId);
                    }
                }
            }

            if (FzFrame(d, 0))
            {
                for (int i = 0; i < EldirObjects.Count; i++)
                {
                    var t = EldirObjects[i];

                    if (t.Active && t.Kind == NabelObjectiveKind.ProtoTcTower && t.RoomId == d.RoomId)
                    {
                        TcRestore(t, ProtoTowerRules.DesRestorePct, ProtoTowerRules.DesRestoreMs, 0);
                    }
                } // T5 LIMIT 1 RESTORE HP -51 % 500 0
            }

            if (FzCt(d, ProtoTowerRules.DesEndMs))
            {
                d.Active = false; // > 1200 DESTROY
            }
        }

        // ---- towerattack_lastboom (109130040)
        void TcLastBoom(NabelObjective o)
        {
            if (TickIndex <= o.StateStartTick)
            {
                return;
            }

            if (o.State == 0)
            {
                if (FzFrame(o, 0))
                {
                    bool fail = ProtoTcNum > 0;
                    o.Variant = fail ? 1 : 0;
                    o.Hp = fail ? ProtoTowerRules.LastDistance : 0;
                } // LIMIT 1: Init_Fail (2300, 6) / Init_0
                if (FzCt(o, ProtoTowerRules.LastWarnMs))
                {
                    if (o.Variant == 1)
                    {
                        TcSet(o, 1);
                    }
                    else
                    {
                        o.Active = false;
                    }
                } // T1 -> custom 0 / T2 -> DESTROY
                return;
            }

            if (FzCtx(o, ProtoTowerRules.LastEveryMs))
            {
                var c = EldirPx(o.Position); // T1 [CHECK TIME EX] 150 [IMMEDIATE]: [DISTANCE] <= Distnace x 0.5, IS DAMAGE ENABLE 1
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!TcCanTouch(p, o.RoomId))
                    {
                        continue;
                    }

                    if (EldirSprayRules.Distance(c, EldirPx(p.Position)) <= o.Hp * .5f)
                    {
                        TcHit(p, ProtoTowerRules.LastBonus, ProtoTcFailBoomHit, o.RoomId);
                    }
                }
            }

            if (FzCt(o, ProtoTowerRules.LastLoopMs))
            {
                o.Active = false; // T2 [CHECK TIME] Loop_Time -> DESTROY
            }
        }

        // ---------------- hits / damage ----------------
        bool TcCanTouch(PlayerState p, int room) => TcAlive(p, room)
            && p.Id >= 0
            && p.Id <= 30
            && (p.Invulnerable <= 0f || NabelGuard.CanBlock(p.Guard, TickIndex, false));

        void TcHit(PlayerState p, float bonus, string tag, int room)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus), tag);
            z.TargetId = p.Id;
            z.SourceAction = ProtoNsGroup == ProtoTcGroup ? ProtoTowerRules.SrcBase + ProtoNsAction : ProtoTowerRules.SrcBase;
            AddEnemy(z, 0, ref end);
            z.RoomId = room;
            Emit(tag, p.Position, 0, p.Id);
        }
        static readonly Vector2 TcTowerHalf = new Vector2(
            ProtoTowerRules.TowerBox[3] * .5f / EldirPxX,
            ProtoTowerRules.TowerBox[4] * .5f / EldirPxY);

        // a player's attack zone against the towers of its room (RaidSimulation.cs UpdateZones); [HP LIMIT ON] 1
        void DamageProtoTowers(AttackZone zone)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var t = EldirObjects[i];

                if (t.Kind != NabelObjectiveKind.ProtoTcTower || t.RoomId != zone.RoomId || !TcTowerHittable(t))
                {
                    continue;
                }

                if (HasHit(zone, -2000 - t.Id) || !PlayerZoneHitsObjective(zone, t, TcTowerHalf))
                {
                    continue;
                }

                MarkHit(zone, -2000 - t.Id);
                var owner = Players.Find(p => p.Id == zone.OwnerId);
                float dealt = RaidHp.Hit(PartyAdjustedDamage(zone.Damage, owner, zone)); // 2026-12-11 one rounded hit

                if (dealt <= 0)
                {
                    continue;
                }

                t.Hp = Math.Max(1f, t.Hp - dealt);
                RecoverMuseResource(owner, zone);
                TcEv(
                    "ProtoTcTowerHit",
                    t.Position,
                    dealt,
                    owner != null && owner.Id >= 0 && owner.Id < Players.Count ? owner.Id : -1,
                    t.RoomId);
                var e = Events[Events.Count - 1];
                e.SourceId = zone.OwnerId;
                e.FeedbackKey = "tower/" + zone.OwnerId + "/" + zone.SourceAction + "/" + zone.HitIndex;
                e.Skill = zone.Skill;
                e.SourceAction = zone.SourceAction;
                e.HitIndex = zone.HitIndex;
                e.Facing = zone.Facing;
            }
        }

        bool ProtoTcGateReached(AttackZone box)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var t = EldirObjects[i];

                if (t.Kind == NabelObjectiveKind.ProtoTcTower
                    && t.RoomId == box.RoomId
                    && TcTowerHittable(t)
                    && PlayerZoneHitsObjective(box, t, TcTowerHalf))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
