#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 8 (user: "2페 맵전환같은거있지않나?" -> "넣기시작하자"): 사룡 스피라찌 main pattern 11 PoisonFume
    //  (독기 / 구슬 수집) across the eight neighbouring maps + PoisonSock / Glider / SpawnZombie / ZombieFrenzy + the zombies. Report:
    //  Research/bakal-dragons-restore-20261209/R8-SPIRAZZI-MAIN.md; dumps r8/acts.txt (proc, poisonfume, poisonsock_*, glider, spawnzombie,
    //  zombiefrenzy), r8/objs.txt + objs2.txt (smokes, energy balls, managers), r8/zombies.txt (bead / dagger / stick zombies), r8/maps.txt
    //  (100003151_poisondragon.dgn + maps 446..455), r4/mob.txt (sparazzi.mob vars), r4/acts.txt (shiftto2phase.act, the poison appendage).
    //  Server-authoritative, 60 Hz, deterministic (server RNG only). State: DragonVar slots 192..255 (BakalVarietyRules.VLen 192 -> 256) +
    //  EldirObjects kinds SpzBall .. SpzSpawnSmoke (RaidSnapshotCodec v107).
    // ---- maps (poisondragon.dgn [maze info] 3 x 4, greed BBAAAA / JJNNMM / LLPPOO / DDHHGG) ----
    //  cells (0,1) 100007447, (1,1) 448, (2,1) 449, (0,2) 450, (1,2) 451 = the boss map, (2,2) 452, (0,3) 453, (1,3) 454, (2,3) 455. Map
    //  index m = x + (y - 1) * 3 (m 4 = the boss map = room 4); the others are rooms SideRoomBase + m. Greed letter - 'A' = door bits
    //  right 1 / up 2 / left 4 / down 8 (P = 15 for the boss map; J 9, N 13, M 12, L 11, O 14, D 3, H 7, G 6) -- the eight maps are one 3 x 3
    //  grid. [pathgate pos] / [pathgate recognize range] in the order left, right, up, down (GateX / GateY / GateRx / GateRy below).
    //  Side maps: 6 tiles = 1344 px, walkable y 12..456 (DragonGrids.Spirazzi447 .., same generator), [dungeon start area] 187 289.
    // ---- the proc (raid/proc.act; sparazzi.mob [create var]) ----
    //  * T0 init: symbols 0; [BAKAL PATHGATE] RED + [GATE ENABLE] POS -1 -1 (the boss map) all OFF.
    //  * T2 (ON) CHECK TIME o:att_7_cooltime (20000 at first, poisonfume frame 0 sets 60000): sparazzi_main_pattern == 0 -> rotate trigger
    //    OFF, T2 OFF, T3 ON. T3 CHECK TIME 100: IS TARGET STATE 0, not in neutralize -> SET NEUTRALIZE LIMIT 1, SET ATTACK ACTION 11 (PoisonFume),
    //    T6 RESET + ON.
    //  * T4 CHECK TIME 300 (always on): main 1, cur_phase 1 and att_7_summon_count < 25 (phase 2: < 30) -> count + 1, remain + 1, gacha(10 LT,
    //    10 RT, 10 RB, 10 LB, 20 bead_R): that symbol + 1 and symbol 9 + 1; else main 1 and poison_sock 0 -> remain_calc = energy balls
    //    109085195 + bead zombies 109015049 of all maps; below symbol 9 -> symbol 9 = remain.
    //  * T5 CHECK TIME 120 (poisonfume frame 0 ON): main 0 -> B12. T6 CHECK TIME att_7_2phase + 30000 -> B12. B12: T5 / T6 OFF, main 0, T2
    //    RESET + ON.
    //  * T7 (phase 1) / T8 (phase 2) CHECK TIME att_7_1phase / 2phase (30000): calc_buff = clamp(25 (30) - symbol 9, 0, 25 (30)) x 4, then
    //    energy_ball_erasable 0 + NOTICE <7::Sparazzi_Raid_Sock_1Phase>.
    //  * T9 CHECK TIME att_7_lrbreath_time 10000 -> T10 ON; T10 CHECK TIME 100: stand, not neutralized -> SET ATTACK ACTION LBBreath_Start (18).
    //  * T11 (HP <= 50 %) TARGET CASTING CANCEL + NUMBERSET END: the main's cast bar is cancelled (the main then ends by T6 or the shift).
    //  * T12 (the shift) needs sparazzi_poison_sock == 0 (RaidSimulation.DragonPhase.cs reads SpzSock).
    // ---- PoisonFume (raid/poisonfume.act, 00_Raid/PoisonFume.ani 34 frames 5680 ms, IGNORE HIT STUN, UNINTERRUPTIBLE) ----
    //  frame 0: att_7_cooltime 60000, T2 / T3 OFF, T5 ON, main 1, energy_ball_erasable 1, summon symbols + 9 reset, NOTICE
    //    <7::Sparazzi_Raid_PoisonFume>, [BAKAL PATHGATE] GREEN + GATE ENABLE (-1 -1) LEFT / RIGHT / UP / DOWN ON, two poison_lighter 109107671 ARG 1,
    //    Rosa <8::Bakal_RosaSparazziHint3>. frame 2 (240): zombies 109015051 / 052 RESTORE HP -110 %, swamps 109085183..185 -> End. frame 11
    //    (2120): 109085228 / 206 / 195 DESTROY. frame 12 (2280): reset_att_7 (summon_count 0, remain 0, buff 0); phase 1: T7 + T9 RESET / ON,
    //    symbol 9 0, TARGET CASTING att_7_1phase (NEXT BEHAVIOR 5: SET ATTACK ACTION PoisonSock_Start + NUMBERSET END), screen gauge MonsterFace 2211
    //    <7::Sparazzi_Raid_Main_Pattern> reverse, NUMBERSET att_7_remain_summon, CHANGE AI Sparazzi_1Phase_main.lua, minimap icons, summonbeadsmoke
    //    109085170 dir 4 in (1,2) at the centre +-500 / +-200 and dir 0 / 1 / 2 / 3 in (0,1) (250,250) / (2,1) (1050,250) / (2,3) (1050,350) /
    //    (0,3) (250,350) (life att_7_1phase), summonwarriorsmoke 109085199 in the eight maps at the centre +-200 / +-100 (life, warrior max),
    //    dropswampmaker 109085206 in the eight maps; phase 2: T8, Sparazzi_2Phase_main.lua. SHAKING frames 12 / 15 / 18.
    // ---- the summons (r8/objs.txt) ----
    //  * summonbeadsmoke: CHECK TIME 100 -- dir 0..3: symbol LT / RT / RB / LB > 0 -> that symbol - 1 + a bead zombie 109015049 in its corner map
    //    at (650 +- 400, 220 +- 200); dir 4: summon_bead_R > 0 -> - 1 + an energy ball 109085195 ARG (0, dir 5..8) in (1,1) / (2,2) / (1,3) /
    //    (0,2) (rs) at (650 +- 400, 220 +- 100). Life: End at life - 2000.
    //  * summonwarriorsmoke: CHECK TIME 1000 -- warrior count >= max -> End; else gacha 20 summon 109015051 + random(2) at the map centre
    //    (650 +- 400, 220 +- 200) ARG (0, 0, 1) / 80 End. ARG 1 = is_pattern: the zombie is IMPROVED INVINCIBLE while main == 1, and when main
    //    turns 0 outside (1,2) it dies (proc trigger 8).
    //  * energy ball (energyball.obj [width] 50): Basic = parabola frames 1..10 (200..800 ms) to dest clamp(x +- 400, 300, 1000), clamp(y +- 100,
    //    170, 270); frame 11 (800) -> Loop. Loop: CHECK TIME 100 a player at [DISTANCE] < 150 -> TARGET CASTING destory_time 500 -> End (gone);
    //    nobody within 150 -> cancel. erasable 0 / main 0 -> loop_disable; poison_sock 1 -> loop_sock (flies to the boss).
    //  * bead zombie (bead_zombie.mob HP * 60, move 300, think 400; ai area 100 100 20 20 -> attack 0 / 1, cooltime 5000 / 8000, each a
    //    SIMPLE WARNING box 120 x 50 TIME 1000; bead_zombie.atk bonus 0): HP LIMIT ON 1 %; at <= 1 % (CHECK TIME 100) LastAction: an energy ball
    //    at once, DESTROY at frame 9 (1080). poison_sock 1 or main 0 (CHECK TIME 300) -> a ball ARG 1 after 600 ms (the sock ball) + DESTROY.
    // ---- PoisonSock (poisonsock_start / _loop / _end.act, all UNINTERRUPTIBLE) ----
    //  * Start (840): frames 4..5 (520 / 680) zombies 051 / 052 -110 %, smokes 109085170 / 199 -> End, 228 / 206 DESTROY; frame 5 energyballtarget
    //    + SET CUSTOM ACTION PoisonSock_Loop.
    //  * Loop (640 loop) ON SET: poison_sock 1, T4 ON, CHANGE AI back to Sparazzi_1Phase.lua (2Phase.lua), [BAKAL PATHGATE] RED + gates OFF,
    //    every player PULL APPENDAGE SPEED 3 2 for 1500 ms; T4 CHECK TIME 2000: every player not in this map (dead included) -> teleport loop,
    //    DELAY 1000 -> MOVE MAP (1,2) at (885 +- 500, 230 +- 100) IS FORCE + PULL; CHECK TIME att_8_sock_time 1500 -> T3 ON; T3 CHECK TIME 120:
    //    symbol 9 > 0 -> cur_poison_rate = clamp(cur + 20, 0, 100), att_7_remain_summon = symbol 9, symbol 9 - 1, (cur >= 100 -> cur 0,
    //    display_poison_stack + 1); symbol 9 == 0 -> T3 / T4 OFF, TARGET CASTING CANCEL, NUMBERSET END, SET CUSTOM ACTION PoisonSock_End.
    //  * End (00_Raid/poisonSoak_End.ani 1180 ms; frames 0 / 520 / 680 / 1020): frame 0 rotate trigger ON, main 0, poison_sock 0, symbol 9 0,
    //    zombie_warrior_count 0, REMOVE FIXTURE, two poison_lighter ARG 0; frame 2 (680): display == apply and calc_buff > 0 -> the boss's
    //    APPENDAGE att_7_buff_time (40) s PHYSICAL / MAGICAL DAMAGE REDUCE PERCENT RATE -calc_buff (x (1 + buff / 100) damage taken), pattern UI
    //    <7::Sparazzi_Raid_Bead_bufftxt>, MOMENT MESSAGE <7::Sparazzi_Raid_Bead_buff>; frame 3 (1020): display != apply -> Glider (etc 0), else
    //    SET NEUTRALIZE LIMIT 0, RESTART COOLTIME PoisonRain (22), SpawnZombie (etc 36).
    // ---- Glider (raid/glider.act, 00_Raid/Glider.ani 55 frames 6660) ----
    //  frame 2 (240) glidercam 109085221 + NOTICE <7::Sparazzi_Raid_Glider_0>; frame 7 (1320) .. 25 (3840) interpolation to the map centre, NAME
    //  HIDE; frame 25 reset_cur_poison (att_7_remain_summon 0) + NOTICE Glider_1; frame 47 (4320) every player: sparazzimainpoision 109085200
    //  (GliderPoisonBody, .atk [damage] push 100 lift 300, no bonus line = 0); frame 51 (5660) land; frame 52 (5820) players PULL -50 200 ms (+
    //  Rosa Hint2 when HintMsg 1); frame 53 (5980) NEUTRALIZE LIMIT 0, RESTART COOLTIME PoisonRain, DUNGEON SYMBOL COPY apply_poison_stack =
    //  display_poison_stack, calc_buff > 0 -> the boss buff as above; frame 54 (6500) SpawnZombie (etc 36) + once Rosa <8::Bakal_RosaSparazziHint>.
    // ---- the poison appendage (raid/incomming.act + shiftto2phase.act: SPARAZZI POISION APPENDAGE on every player) ----
    //  DAMAGE PER TICK 10, TICK TIME 1000, WEIGHT PER ADD STACK 30, MAX STACK COUNT 100, PERCENT DAMAGE, IS NOT REVIVE RESET, STACK SYNC
    //  DUNGEON SYMBOL apply_poison_stack (+ IMMORTAL APPENDAGE, SET SKILL HEAL REDUCE PERCENT 60).
    // ---- SpawnZombie (25 / etc 36, raid/spawnzombie.act 00_Raid/SpawnZombie.ani 4560, UNINTERRUPTIBLE) ----
    //  frame 0: zombie_warrior_count >= zombie_warrior_max (5) -> SET ATTACK ACTION NearAttBreath_Start (27); frame 9 (1540): spawnzombiesmoke
    //  109085198 at PARENT (250, 0) ARG warrior max; Rosa <8::Bakal_RosaMeetCombat> once. spawnzombiesmoke: setting = randomRange(4, max), CHECK
    //  TIME 250: count > setting - 4 and warriors < max -> dagger 109015051, count > 0 and <= setting - 4 and warriors < max -> stick 109015052, at
    //  (-150 + random(300), 20 + random(30)) from the smoke; else DESTROY. Each zombie's proc adds 1 to zombie_warrior_count (LIMIT 1).
    // ---- ZombieFrenzy (26, raid/zombiefrenzy.act 4680) ----
    //  ON SET: a zombiefrenzymanager 109085216 exists -> SET ATTACK ACTION randomSelect(1, 3, 5) (Normal_Att_0 / Normal_Att_1 / Normal_Att_2);
    //  else warriors < 3 -> SpawnZombie_Start; frame 5 (1120): the manager ARG att_17_frenzy_time 15000 -> every zombie 051 / 052: APPENDAGE
    //  15000 MOVE SPEED RATE 200 INCREASE DAMAGE RATE 50.
    // ---- the zombies (r8/zombies.txt) ----
    //  dagger_zombie.mob: HP * 380, move 400, think 400, ai area 180 50 15 15 -> attack 0 (cooltime 5000) = Attack.ani 2000 ms, SIMPLE WARNING box
    //  120 x 50 TIME 1000, ATTACK BOX frames 2..5 (1150 / 1300 / 1450 / 1550), Dagger_Zombie.atk bonus 50 (push 300 lift 200), incomming 960 ms.
    //  stick_zombie.mob: HP * 400, move 400, think 400, ai area 100 100 20 20 -> attack 0 (cooltime 3000) attack_0_0.ani 1600, ATTACK BOX frame 3
    //  (840), Stick_Zombie.atk bonus 50. Both: proc CHECK TIME 1000 Spirazzi gone -> SET HP 0.
    // PROJECT RULES (labelled; 미확인 in the engine or not in the data):
    //  * rooms / gates as round 7 (Skasa maze): the boss map's gates follow GATE ENABLE (-1 -1); the side maps' doors are always open (they have no
    //    gate action; [open door even enemy] 1). A player within |dx| <= recognize x and |dy| <= recognize y / 2 of an open door crosses and arrives
    //    100 px inside the opposite door of the next map. [warp map condition] (any side map -> (1,2)) is a client UI warp: not built.
    //  * HP: every zombie = RaidSimulation.RoomMobHp (room-mob rule, user 2026-11-20 "주력 스킬 1~2개로 죽게"); the .mob '*' multipliers 60 / 380 /
    //    400 are kept for the report only. The bead's HP LIMIT 1 % holds (it cannot die, it turns into a ball).
    //  * zombie movement: [move speed] = map px / s (frenzy x 3); the AI walks straight to the nearest living player of its map until the
    //    attack area holds, every think term (400 ms). Zombie hits use the dragon's attack scale with the .atk bonus (frenzy: (100 + bonus) x 1.5).
    //  * the poison tick: (DAMAGE PER TICK 10 / 1000) of max HP x (1 + 0.30 x (stack - 1)) every 1000 ms; IMMORTAL APPENDAGE = the tick cannot
    //    take the last HP point. (PERCENT DAMAGE's unit and the stack weight formula are 미확인.)
    //  * PULL APPENDAGE SPEED 3 2 = 3 / 2 map px per frame (60 fps) toward the boss; the teleport's PULL (o:att_8_sock_time - 2500 = -1000 ms) and the
    //    landing PULL -50 are not applied. SET NEUTRALIZE LIMIT, the minimap icons, poison_lighter, glidercam, energyballtarget, mark objects,
    //    the IMMORTAL / lifepowermanager life system, dropswampmaker swamps, the dagger's deadswamp revive and poison drop, the stick's bomb are
    //    not built (labelled in the report).
    //  * TARGET CASTING's NEXT BEHAVIOR (PoisonSock_Start) runs at once unless the boss is in its neutralize / shift / death act; then at its next
    //    stand. The main lua runs only while some player stands in the boss map (DragonTarget). A dead zombie / collected ball leaves at once.
    //  * QA only (default OFF): PROJECT_DAWN_QA_DRAGON=2:...:poison -> the first PoisonFume 3 s after entry and 5 s after each main ends.
    public static class SpzMainRules
    {
        // DragonVar slots (BakalVarietyRules.VLen 192 -> 256)
        public const int VMain = 192, VSock = 193, VErasable = 194, VSym9 = 195, VLT = 196, VRT = 197, VRB = 198, VLB = 199, VBeadR = 200,
            VSummonCount = 201, VRemain = 202, VCurPoison = 203, VDisplay = 204, VApply = 205, VBuff = 206, VBuffUntil = 207, VCool = 208,
            VProc = 209, VT2From = 210, VT3From = 211, VT4From = 212, VT5From = 213, VT6From = 214, VT7From = 215, VCastTick = 216, VGates = 217,
            VOnce = 218, VWarrior = 219, VZombieReady = 220, VFrenzyReady = 221, VFrenzyUntil = 222, VLoopTick = 223, VT10From = 224,
            VMains = 225, VCollected = 226, VGliders = 227, VZombies = 228, VPoisonFrom = 229, VMoveAt = 230, VSpawnSetting = 231, VQa = 232,
            VHint = 233, VSpawnMsg = 234, VCrossings = 235, VBuffs = 236, VFromX = 237, VFromY = 238, VSocks = 239, VPoisonTicks = 240,
            VManager = 241, VFrenzies = 242, VMoved = 243, VBeads = 244, VBalls = 245, VZombieHits = 246, VSpawnSmoke = 247, VPendSock = 248;
        public const int VFirst = 192, VLast = 255;
        // VProc bits
        public const int P2 = 1, P3 = 2, P5 = 4, P6 = 8, P7 = 16, PMainAi = 32, PRotOff = 64, P9 = 128, P10 = 256, PSockT3 = 512, PSockT4 = 1024,
            PCast = 2048;
        // dragon actions
        public const int ActFume = 60, ActSockStart = 61, ActSockLoop = 62, ActSockEnd = 63, ActGlider = 64, ActSpawnZombie = 65, ActFrenzy = 66;
        public const int SideRoomBase = 20, BossMap = 4, Maps = 9;
        // ---- sparazzi.mob [create var] ----
        public const int CoolInitMs = 20000, CoolAfterMs = 60000, Phase1Ms = 30000, Phase2Ms = 30000, SummonTermMs = 300, Max1 = 25, Max2 = 30,
            RatePerCount = 20, MaxPoison = 100, BuffPerBead = 4, BuffTimeS = 40, LrBreathMs = 10000, WarriorMax = 5, SockTimeMs = 1500,
            FrenzyMs = 15000;
        public const int T3EveryMs = 100, T5EveryMs = 120, T6Ms = Phase2Ms + 30000, T10EveryMs = 100;
        // ---- acts ----
        public const int FumeMs = 5680, FumeZombieMs = 240, FumeDestroyMs = 2120, FumeMainMs = 2280;
        public const int SockStartMs = 840, SockStartKillMs = 520, SockStartLoopMs = 680, SockLoopMs = 640;
        public const int SockPullMs = 1500, SockMoveCheckMs = 2000, SockMoveDelayMs = 1000, SockT3EveryMs = 120;
        public const float PullPxX = 3f, PullPxY = 2f;
        public const int SockEndMs = 1180, SockEndBuffMs = 680, SockEndNextMs = 1020;
        public const int GliderMs = 6660, GliderCamMs = 240, GliderMove0 = 1320, GliderMove1 = 3840, GliderResetMs = 3840, GliderPoisonMs = 4320,
            GliderLandMs = 5660, GliderHintMs = 5820, GliderApplyMs = 5980, GliderNextMs = 6500;
        public const float GliderBonus = 0f;
        public const int SpawnZombieMs = 4560, SpawnZombieSmokeMs = 1540, SpawnEveryMs = 250, DaggerCount = 4;
        public const float SpawnSmokeX = 250f;
        public const int FrenzyActMs = 4680, FrenzyAtMs = 1120, FrenzyNeed = 3;
        public const float FrenzySpeedRate = 3f, FrenzyDamageRate = 1.5f;
        public const int ZombieCoolMs = 75000, ZombieInitMs = 4500, FrenzyCoolMs = 60000, FrenzyInitMs = 6000; // [cooltime] / [init cooltime] 25 / 26
        // ---- poison appendage ----
        public const int PoisonTickMs = 1000, PoisonMaxStack = 100;
        public const float PoisonPerTick = 10f / 1000f, PoisonWeight = .30f;
        // ---- objects ----
        public const float CentreX = 885f, CentreY = 230f; // o:map_center of the boss map
        public const float OtherCx = 650f, OtherCy = 220f; // the smokes' / balls' o:map_center (side maps)
        public const float BeadSpreadX = 400f, BeadSpreadY = 200f, BallSpreadY = 100f, WarriorSpreadX = 400f, WarriorSpreadY = 200f;
        public const float SmokeBossSpreadX = 500f, SmokeBossSpreadY = 200f, SmokeSideSpreadX = 200f, SmokeSideSpreadY = 100f;
        public static readonly float[] CornerSmokeX = { 250f, 1050f, 1050f, 250f }, CornerSmokeY = { 250f, 250f, 350f, 350f };
        public static readonly int[] CornerMap = { 0, 2, 8, 6 }; // dir 0 (0,1), 1 (2,1), 2 (2,3), 3 (0,3)
        public static readonly int[] EdgeMap = { 1, 5, 7, 3 }; // dir 5..8: (1,1), (2,2), (1,3), (0,2)
        public const int BallFly0 = 200, BallFly1 = 800, BallCheckMs = 100, BallCastMs = 500, BeadCheckMs = 100, BeadConvertCheckMs = 300,
            BeadConvertMs = 600, BeadLastMs = 1080, WarriorCheckMs = 1000, WarriorGacha = 20;
        public const float BallRange = 150f, BallDestMinX = 300f, BallDestMaxX = 1000f, BallDestMinY = 170f, BallDestMaxY = 270f, BeadLimit = .01f;
        public const float MoveMapSpreadX = 500f, MoveMapSpreadY = 100f;
        // zombies: kind (Variant) 0 bead, 1 dagger, 2 stick
        public const int ZBead = 0, ZDagger = 1, ZStick = 2;
        public static readonly float[] ZMove = { 300f, 400f, 400f };
        public static readonly float[] ZFront = { 100f, 180f, 100f }, ZBack = { 100f, 50f, 100f }, ZUp = { 20f, 15f, 20f };
        public static readonly float[] ZBonus = { 0f, 50f, 50f };
        public const int ZThinkMs = 400, ZIncomingMs = 960, ZDeadMs = 1200, ZWarnMs = 1000;
        public const int ZWarnW = 120, ZWarnD = 50;
        public static readonly int[] ZAttackMs = { 1460, 2000, 1600 }, ZAttack2Ms = { 1320, 0, 0 };
        public static readonly int[] ZCool0 = { 5000, 5000, 3000 }, ZCool1 = { 8000, 0, 0 };
        // ATTACK BOX frames (start ms; x y z w d h)
        public static readonly int[] BeadA1At = { 1000, 1100 }, BeadA2At = { 1080, 1160 }, DaggerAt = { 1150, 1300, 1450, 1550 }, StickAt = { 840 };
        public static readonly short[][] BeadA1Box = { new short[] { 24, -10, 41, 40, 30, 40 }, new short[] { 28, -10, 36, 80, 30, 86 } };
        public static readonly short[][] BeadA2Box = { new short[] { -2, -22, 8, 101, 26, 92 }, new short[] { 10, -6, 6, 83, 21, 53 } };
        public static readonly short[][] DaggerBox = { new short[] { -85, -10, 33, 47, 20, 71 }, new short[] { -76, -10, 97, 96, 20, 64 },
            new short[] { -22, -10, 44, 97, 20, 98 }, new short[] { 70, -10, -9, 69, 20, 53 } };
        public static readonly short[][] DaggerBox2 = { null, new short[] { -81, -10, 64, 45, 20, 54 }, new short[] { 67, -10, -12, 83, 20, 109 }, null };
        public static readonly short[][] DaggerBox3 = { null, null, new short[] { 66, -10, 86, 48, 20, 54 }, null };
        public static readonly short[][] StickBox = { new short[] { 12, -14, 31, 67, 32, 62 } };
        // zombie states
        public const int ZsIncoming = 0, ZsStay = 1, ZsAttack = 2, ZsLast = 3, ZsConvert = 4;
        // ball states
        public const int BsFly = 0, BsLoop = 1, BsSock = 2, BsDisabled = 3;
        // ---- maps ----
        public static readonly int[] MapIds = { 100007447, 100007448, 100007449, 100007450, 100007451, 100007452, 100007453, 100007454, 100007455 };
        public static readonly int[] Doors = { 9, 13, 12, 11, 15, 14, 3, 7, 6 }; // greed letter - 'A': right 1, up 2, left 4, down 8
        // [pathgate pos] left, right, up, down (x, y) per map
        public static readonly float[][] GateX =
        {
            new[] { -216f, 1345f, 749f, 684f }, new[] { -5f, 1347f, 634f, 697f }, new[] { -3f, 1473f, 1548f, 634f },
            new[] { -196f, 1346f, 644f, 641f }, new[] { -7f, 1795f, 683f, 858f }, new[] { 0f, 1554f, 630f, 656f },
            new[] { -294f, 1347f, 712f, 610f }, new[] { -1f, 1347f, 632f, 822f }, new[] { 0f, 1713f, 691f, 677f }
        };
        public static readonly float[][] GateY =
        {
            new[] { 35f, 252f, -379f, 446f }, new[] { 277f, 194f, -350f, 441f }, new[] { 239f, 276f, 282f, 448f },
            new[] { -65f, 245f, 21f, 448f }, new[] { 262f, 160f, 19f, 451f }, new[] { 254f, 269f, 21f, 447f },
            new[] { 213f, 206f, 14f, 644f }, new[] { 213f, 238f, 16f, 625f }, new[] { 252f, 280f, 26f, 645f }
        };
        public static readonly float[][] GateRx =
        {
            new[] { 50f, 50f, 0f, 300f }, new[] { 50f, 50f, 0f, 300f }, new[] { 50f, 30f, 0f, 300f }, new[] { 30f, 50f, 300f, 300f },
            new[] { 50f, 50f, 300f, 300f }, new[] { 50f, 30f, 300f, 300f }, new[] { 50f, 50f, 300f, 0f }, new[] { 50f, 50f, 300f, 0f },
            new[] { 50f, 30f, 300f, 0f }
        };
        public static readonly float[][] GateRy =
        {
            new[] { 300f, 300f, 0f, 50f }, new[] { 300f, 300f, 0f, 50f }, new[] { 300f, 200f, 0f, 50f }, new[] { 200f, 300f, 50f, 50f },
            new[] { 300f, 300f, 50f, 50f }, new[] { 300f, 200f, 50f, 50f }, new[] { 300f, 300f, 50f, 0f }, new[] { 300f, 300f, 50f, 0f },
            new[] { 300f, 200f, 50f, 0f }
        };
        public const int SideLeft = 0, SideRight = 1, SideUp = 2, SideDown = 3;
        public static readonly int[] SideBit = { 4, 1, 2, 8 };
        public const float ArriveInPx = 100f;
        // QA (server only, default OFF)
        public const int QaFirstMs = 3000, QaAfterMs = 5000;
        public const string FumeNotice = "<7::Sparazzi_Raid_PoisonFume>";

        public static int MapX(int m) => m % 3;

        public static int MapY(int m) => 1 + m / 3;

        public static int MapAt(int x, int y) => x < 0 || x > 2 || y < 1 || y > 3 ? -1 : x + (y - 1) * 3;

        public static bool HasDoor(int m, int side) => m >= 0 && m < Maps && (Doors[m] & SideBit[side]) != 0;

        public static int Neighbor(int m, int side) => MapAt(MapX(m) + (side == SideLeft ? -1 : side == SideRight ? 1 : 0),
            MapY(m) + (side == SideUp ? -1 : side == SideDown ? 1 : 0));

        static readonly DragonGeo[] geos = BuildGeos();

        static DragonGeo[] BuildGeos()
        {
            var g = new DragonGeo[Maps];
            g[0] = SideGeo(DragonGrids.Spirazzi447, DragonGrids.Spirazzi447Cols, DragonGrids.Spirazzi447Rows);
            g[1] = SideGeo(DragonGrids.Spirazzi448, DragonGrids.Spirazzi448Cols, DragonGrids.Spirazzi448Rows);
            g[2] = SideGeo(DragonGrids.Spirazzi449, DragonGrids.Spirazzi449Cols, DragonGrids.Spirazzi449Rows);
            g[3] = SideGeo(DragonGrids.Spirazzi450, DragonGrids.Spirazzi450Cols, DragonGrids.Spirazzi450Rows);
            g[5] = SideGeo(DragonGrids.Spirazzi452, DragonGrids.Spirazzi452Cols, DragonGrids.Spirazzi452Rows);
            g[6] = SideGeo(DragonGrids.Spirazzi453, DragonGrids.Spirazzi453Cols, DragonGrids.Spirazzi453Rows);
            g[7] = SideGeo(DragonGrids.Spirazzi454, DragonGrids.Spirazzi454Cols, DragonGrids.Spirazzi454Rows);
            g[8] = SideGeo(DragonGrids.Spirazzi455, DragonGrids.Spirazzi455Cols, DragonGrids.Spirazzi455Rows);
            return g;
        }

        static DragonGeo SideGeo(string[] grid, int cols, int rows) => new DragonGeo
        {
            MapW = 1344f,
            CentreX = 672f,
            CentreY = 328f,
            MinX = 0f,
            MaxX = 1344f,
            MinY = 12f,
            MaxY = 456f,
            SpawnX = 672f,
            SpawnY = 289f,
            StartX = 187f,
            StartY = 289f, // [dungeon start area] 187 289
            HurtX = -235f,
            HurtY = -110f,
            HurtW = 700f,
            HurtD = 172f,
            Grid = grid,
            Cols = cols,
            Rows = rows
        };

        public static DragonGeo MapGeo(int m) => m == BossMap || m < 0 || m >= Maps ? DragonRules.Geo[DragonRules.Spirazzi] : geos[m];
    }

    public partial class RaidSimulation
    {
        public const int DragonActSpzFume = SpzMainRules.ActFume,
            DragonActSpzSockStart = SpzMainRules.ActSockStart,
            DragonActSpzSockLoop = SpzMainRules.ActSockLoop,
            DragonActSpzSockEnd = SpzMainRules.ActSockEnd,
            DragonActSpzGlider = SpzMainRules.ActGlider,
            DragonActSpzSpawnZombie = SpzMainRules.ActSpawnZombie,
            DragonActSpzFrenzy = SpzMainRules.ActFrenzy;
        public const string SpzHitZombie = "SpirazziZombieHit", SpzHitGlider = "SpirazziGliderPoisonHit";
        public static readonly bool QaSpzPoison = (Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_DRAGON") ?? "").Contains(":poison");

        // Sparazzi_1Phase_main.lua / Sparazzi_2Phase_main.lua (no area check): (percent, attack) in order
        public static readonly int[] SpzMain1Lines = { 20, 25, 25, 27, 30, 20, 20, 22, 20, 12, 30, 5, 30, 1, 30, 3 };
        public static readonly int[] SpzMain2Lines = { 20, 25, 25, 27, 30, 20, 25, 16, 20, 22, 20, 12, 30, 4, 30, 2, 30, 0 };

        public static bool SpzMainKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SpzBall || k == NabelObjectiveKind.SpzZombie
            || k == NabelObjectiveKind.SpzBeadSmoke || k == NabelObjectiveKind.SpzWarriorSmoke || k == NabelObjectiveKind.SpzSpawnSmoke;

        public bool SpzRoomActive => InDragonBossRoom && BakalDragon == DragonRules.Spirazzi;

        bool SpzMainUninterruptible => DragonAction == DragonActSpzFume || DragonAction == DragonActSpzSockStart || DragonAction == DragonActSpzSockLoop
            || DragonAction == DragonActSpzSockEnd || DragonAction == DragonActSpzGlider || DragonAction == DragonActSpzSpawnZombie
            || DragonAction == DragonActSpzFrenzy;

        int SpzV(int slot) => DragonVar != null && DragonVar.Length > slot ? DragonVar[slot] : 0;

        /// <summary>sparazzi_main_pattern (1 from PoisonFume frame 0 to PoisonSock_End frame 0).</summary>
        public bool SpzMainOn => BakalDragon == DragonRules.Spirazzi && SpzV(SpzMainRules.VMain) != 0;

        /// <summary>sparazzi_poison_sock (proc T12 waits while it is 1).</summary>
        public bool SpzSock => BakalDragon == DragonRules.Spirazzi && SpzV(SpzMainRules.VSock) != 0;

        public int SpzPoisonStack => BakalDragon == DragonRules.Spirazzi ? SpzV(SpzMainRules.VApply) : 0;

        public int SpzCastStartTick => SpzV(SpzMainRules.VCastTick) - 1;

        public bool SpzRotateOff => BakalDragon == DragonRules.Spirazzi && (SpzV(SpzMainRules.VProc) & SpzMainRules.PRotOff) != 0;

        bool SpzMainAi => BakalDragon == DragonRules.Spirazzi && (SpzV(SpzMainRules.VProc) & SpzMainRules.PMainAi) != 0;

        /// <summary>The boss buff of PoisonSock_End / Glider (x (1 + calc_buff / 100) damage taken for 40 s).</summary>
        public float SpzMainTaken => InDragonBossRoom && BakalDragon == DragonRules.Spirazzi && TickIndex < SpzV(SpzMainRules.VBuffUntil)
            ? 1f + SpzV(SpzMainRules.VBuff) / 100f
            : 1f;

        public static bool SpzSideRoom(int room) => room >= SpzMainRules.SideRoomBase && room < SpzMainRules.SideRoomBase + SpzMainRules.Maps
            && room != SpzMainRules.SideRoomBase + SpzMainRules.BossMap;

        /// <summary>The map index (0..8, 4 = the boss map) a room id stands for in Spirazzi's room (-1 = none).</summary>
        public static int SpzMapOfRoom(int room) => room == BossRoom ? SpzMainRules.BossMap : SpzSideRoom(room) ? room - SpzMainRules.SideRoomBase : -1;

        public static int SpzRoomOfMap(int m) => m == SpzMainRules.BossMap ? BossRoom : SpzMainRules.SideRoomBase + m;

        public bool SpzGatesOpen => SpzV(SpzMainRules.VGates) != 0;

        bool SpzSideMove(PlayerState p) => p != null && SpzRoomActive && SpzSideRoom(p.RoomId);

        Vector2 SpzMove(PlayerState p, Vector2 from, Vector2 to) => DragonRules.Move(SpzMainRules.MapGeo(SpzMapOfRoom(p.RoomId)), from, to);

        bool SpzOnce(int bit)
        {
            if ((DragonVar[SpzMainRules.VOnce] & bit) != 0)
            {
                return false;
            }

            DragonVar[SpzMainRules.VOnce] |= bit;
            return true;
        }

        void SpzAct(int act)
        {
            SetDragonAction(act);
            DragonVar[SpzMainRules.VOnce] = 0;
        }

        bool SpzProc(int bit) => (DragonVar[SpzMainRules.VProc] & bit) != 0;

        void SpzProcSet(int bit, bool on)
        {
            DragonVar[SpzMainRules.VProc] = on ? DragonVar[SpzMainRules.VProc] | bit : DragonVar[SpzMainRules.VProc] & ~bit;
        }

        int SpzRand(int n) => n <= 0 ? 0 : (int)(NextRandom() % (uint)n);

        float SpzRange(float lo, float hi) => lo + SpzRand((int)(hi - lo) + 1); // randomRange(a, b): ends included

        // ============================== rooms ==============================
        void ClearSpzMain(bool keepStats)
        {
            for (int s = SpzMainRules.VFirst; s <= SpzMainRules.VLast; s++)
            {
                bool stat = s == SpzMainRules.VMains || s == SpzMainRules.VCollected || s == SpzMainRules.VGliders || s == SpzMainRules.VZombies
                    || s == SpzMainRules.VCrossings || s == SpzMainRules.VBuffs || s == SpzMainRules.VSocks || s == SpzMainRules.VPoisonTicks
                    || s == SpzMainRules.VFrenzies || s == SpzMainRules.VMoved || s == SpzMainRules.VBeads || s == SpzMainRules.VBalls
                    || s == SpzMainRules.VZombieHits || s == SpzMainRules.VQa;

                if (!keepStats || !stat)
                {
                    DragonVar[s] = 0;
                }
            }

            EldirObjects.RemoveAll(o => SpzMainKind(o.Kind));
        }

        // BeginDragonRoom (every entry): proc T0 + T2 ON (att_7_cooltime_init), T4 from now; the zombies' init cooltimes
        void SpzMainEnterRoom()
        {
            if (BakalDragon != DragonRules.Spirazzi)
            {
                return;
            }

            ClearSpzMain(true);
            int now = TickIndex;
            DragonVar[SpzMainRules.VCool] = QaSpzPoison ? SpzMainRules.QaFirstMs : SpzMainRules.CoolInitMs;
            DragonVar[SpzMainRules.VT2From] = now;
            DragonVar[SpzMainRules.VT4From] = now;
            DragonVar[SpzMainRules.VProc] = SpzMainRules.P2;
            DvCool(SpzMainRules.VZombieReady, SpzMainRules.ZombieInitMs);
            DvCool(SpzMainRules.VFrenzyReady, SpzMainRules.FrenzyInitMs);
        }

        // LeaveCurrentBoss: the side-map players back to room 4, the main cut
        void SpzMainLeave()
        {
            if (BakalDragon != DragonRules.Spirazzi)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (SpzSideRoom(Players[i].RoomId))
                {
                    Players[i].RoomId = BossRoom;
                }
            }

            int apply = DragonVar[SpzMainRules.VApply], display = DragonVar[SpzMainRules.VDisplay];
            ClearSpzMain(true);
            DragonVar[SpzMainRules.VApply] = apply; // the poison appendage outlives the room (IS NOT REVIVE RESET; the symbols are the dungeon's)
            DragonVar[SpzMainRules.VDisplay] = display;
        }

        // BeginDragonDeath: the side-map players join the boss map (safemove_sparazzi.act moves them 5000 ms later -- PROJECT RULE: at once)
        void SpzMainOnDeath()
        {
            if (BakalDragon != DragonRules.Spirazzi)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (SpzSideRoom(p.RoomId))
                {
                    SpzMoveToBossMap(p);
                }
            }

            ClearSpzMain(true);
        }

        void SpzMoveToBossMap(PlayerState p)
        {
            var g = SpzMainRules.MapGeo(SpzMainRules.BossMap);
            float x = SpzRange(SpzMainRules.CentreX - SpzMainRules.MoveMapSpreadX, SpzMainRules.CentreX + SpzMainRules.MoveMapSpreadX);
            float y = SpzRange(SpzMainRules.CentreY - SpzMainRules.MoveMapSpreadY, SpzMainRules.CentreY + SpzMainRules.MoveMapSpreadY);
            p.RoomId = BossRoom;
            p.RoomChangedTick = TickIndex;
            p.Position = SnapWalkable(g, DragonRules.World(g, x, y));
            p.JumpHeight = p.JumpVelocity = 0;
            p.Running = false;

            if (p.Hp > 0)
            {
                CancelPlayerAction(p);
            }

            DragonVar[SpzMainRules.VMoved]++;
            Emit("SpzMoveMap", p.Position, SpzMainRules.BossMap, p.Id);
        }

        // a player walks through the door into map m: 100 px inside the opposite door
        void MoveSpzMap(PlayerState p, int m, int arriveSide)
        {
            var g = SpzMainRules.MapGeo(m);
            float gx = SpzMainRules.GateX[m][arriveSide], gy = SpzMainRules.GateY[m][arriveSide], x = gx, y = gy;

            switch (arriveSide)
            {
                case SpzMainRules.SideLeft:
                    x = Math.Max(0f, gx) + SpzMainRules.ArriveInPx;
                    break;
                case SpzMainRules.SideRight:
                    x = Math.Min(g.MapW, gx) - SpzMainRules.ArriveInPx;
                    break;
                case SpzMainRules.SideUp:
                    y = Math.Max(g.MinY, gy) + SpzMainRules.ArriveInPx;
                    break;
                default:
                    y = Math.Min(g.MaxY, gy) - SpzMainRules.ArriveInPx;
                    break;
            }

            p.RoomId = SpzRoomOfMap(m);
            p.RoomChangedTick = TickIndex;
            p.Position = SnapWalkable(g, DragonRules.World(g, x, y));
            p.Facing = arriveSide == SpzMainRules.SideLeft ? 1 : arriveSide == SpzMainRules.SideRight ? -1 : p.Facing;
            p.AttackTime = p.LungeTime = p.DashTime = 0;
            p.JumpHeight = p.JumpVelocity = 0;
            p.Running = false;
            CancelPlayerAction(p);
            DragonVar[SpzMainRules.VCrossings]++;
            Emit("SpzGateEnter", p.Position, m, p.Id);
        }

        /// <summary>True when door `side` of map m is open now (the boss map follows GATE ENABLE, the side maps are always open).</summary>
        public bool SpzDoorOpen(int m, int side) => SpzMainRules.HasDoor(m, side) && SpzMainRules.Neighbor(m, side) >= 0
            && (m != SpzMainRules.BossMap || SpzGatesOpen);

        void UpdateSpzGates()
        {
            if (BakalTravelBusy)
            {
                return;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.Disconnected || DragonHeld(p.Id))
                {
                    continue;
                }

                int m = SpzMapOfRoom(p.RoomId);

                if (m < 0 || m == SpzMainRules.BossMap && !SpzGatesOpen)
                {
                    continue;
                }

                var q = DragonRules.Px(SpzMainRules.MapGeo(m), p.Position);

                for (int side = 0; side < 4; side++)
                {
                    if (!SpzDoorOpen(m, side))
                    {
                        continue;
                    }

                    if (Math.Abs(q.x - SpzMainRules.GateX[m][side]) > SpzMainRules.GateRx[m][side]
                        || Math.Abs(q.y - SpzMainRules.GateY[m][side]) > SpzMainRules.GateRy[m][side] * .5f)
                    {
                        continue;
                    }

                    int arrive = side == SpzMainRules.SideLeft ? SpzMainRules.SideRight : side == SpzMainRules.SideRight
                        ? SpzMainRules.SideLeft
                        : side == SpzMainRules.SideUp ? SpzMainRules.SideDown : SpzMainRules.SideUp;
                    MoveSpzMap(p, SpzMainRules.Neighbor(m, side), arrive);
                    break;
                }
            }
        }

        void SetSpzGates(bool open)
        {
            DragonVar[SpzMainRules.VGates] = open ? 1 : 0;
            Emit("SpzGates", Boss.Position, open ? 1 : 0, -1); // [BAKAL PATHGATE] GREEN / RED + GATE ENABLE (-1 -1)
        }

        // ============================== the proc ==============================
        void UpdateSpzMain()
        {
            if (!SpzRoomActive || CurrentDragonDead || DragonAction == DragonActNone)
            {
                return;
            }

            UpdateSpzGates();

            if (DragonVar[SpzMainRules.VMoveAt] > 0 && TickIndex >= DragonVar[SpzMainRules.VMoveAt])
            {
                DragonVar[SpzMainRules.VMoveAt] = 0; // PoisonSock_Loop T4 + DELAY 1000: MOVE MAP (1,2) IS FORCE

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!p.Departed && SpzSideRoom(p.RoomId))
                    {
                        SpzMoveToBossMap(p);
                    }
                }
            }

            UpdateSpzObjects();
            UpdateSpzPoison();

            if (DragonAction == DragonActLast || Boss.Hp <= 0f)
            {
                return;
            }

            int now = TickIndex;

            // T2 CHECK TIME o:att_7_cooltime
            if (SpzProc(SpzMainRules.P2) && DragonRules.Ms(now - DragonVar[SpzMainRules.VT2From]) > DragonVar[SpzMainRules.VCool])
            {
                if (DragonVar[SpzMainRules.VMain] == 0)
                {
                    SpzProcSet(SpzMainRules.P2, false);
                    SpzProcSet(SpzMainRules.PRotOff, true);
                    SpzProcSet(SpzMainRules.P3, true);
                    DragonVar[SpzMainRules.VT3From] = now;
                }
                else
                {
                    DragonVar[SpzMainRules.VT2From] = now; // CHECK TIME: the next window
                }
            }

            // T3 CHECK TIME 100: stand, not neutralized -> PoisonFume (+ T6 RESET / ON)
            if (SpzProc(SpzMainRules.P3) && DragonWindowCrossed(DragonVar[SpzMainRules.VT3From], SpzMainRules.T3EveryMs)
                && DragonAction == DragonActStay)
            {
                SpzProcSet(SpzMainRules.P6, true);
                DragonVar[SpzMainRules.VT6From] = now;
                StartSpzFume();
            }

            // T4 CHECK TIME 300 (always on)
            if (DragonWindowCrossed(DragonVar[SpzMainRules.VT4From], SpzMainRules.SummonTermMs))
            {
                SpzT4();
            }

            // T5 CHECK TIME 120 / T6 CHECK TIME att_7_2phase + 30000 -> B12
            if (SpzProc(SpzMainRules.P5) && DragonWindowCrossed(DragonVar[SpzMainRules.VT5From], SpzMainRules.T5EveryMs)
                && DragonVar[SpzMainRules.VMain] == 0
                || SpzProc(SpzMainRules.P6) && DragonRules.Ms(now - DragonVar[SpzMainRules.VT6From]) > SpzMainRules.T6Ms)
            {
                SpzB12();
            }

            // T7 / T8 CHECK TIME att_7_1phase / 2phase from frame 12
            if (SpzProc(SpzMainRules.P7)
                && DragonRules.Ms(now - DragonVar[SpzMainRules.VT7From]) >= (Boss.Phase >= 2 ? SpzMainRules.Phase2Ms : SpzMainRules.Phase1Ms))
            {
                SpzProcSet(SpzMainRules.P7, false);
                int max = Boss.Phase >= 2 ? SpzMainRules.Max2 : SpzMainRules.Max1;
                DragonVar[SpzMainRules.VBuff] = Math.Max(0, Math.Min(max, max - DragonVar[SpzMainRules.VSym9])) * SpzMainRules.BuffPerBead;
                DragonVar[SpzMainRules.VErasable] = 0;
                Emit("SpzSockNotice", Boss.Position, DragonVar[SpzMainRules.VBuff], -1); // NOTICE <7::Sparazzi_Raid_Sock_1Phase>
            }

            // T9 CHECK TIME att_7_lrbreath_time -> T10 ON; T10 CHECK TIME 100: stand -> LBBreath_Start (18)
            if (SpzProc(SpzMainRules.P9) && DragonRules.Ms(now - DragonVar[SpzMainRules.VT7From]) > SpzMainRules.LrBreathMs)
            {
                SpzProcSet(SpzMainRules.P9, false);
                SpzProcSet(SpzMainRules.P10, true);
                DragonVar[SpzMainRules.VT10From] = now;
            }

            if (SpzProc(SpzMainRules.P10) && DragonWindowCrossed(DragonVar[SpzMainRules.VT10From], SpzMainRules.T10EveryMs)
                && DragonAction == DragonActStay)
            {
                SpzProcSet(SpzMainRules.P10, false);
                SpzLrReady = TickIndex; // SET ATTACK ACTION: no cooltime check
                TryStartSpirazziLR();
            }

            // TARGET CASTING att_7_1phase -> NEXT BEHAVIOR 5: SET ATTACK ACTION PoisonSock_Start + NUMBERSET END
            if (SpzProc(SpzMainRules.PCast) && DragonVar[SpzMainRules.VCastTick] > 0
                && DragonRules.Ms(now - SpzCastStartTick) >= (Boss.Phase >= 2 ? SpzMainRules.Phase2Ms : SpzMainRules.Phase1Ms))
            {
                SpzProcSet(SpzMainRules.PCast, false);
                DragonVar[SpzMainRules.VCastTick] = 0;
                DragonVar[SpzMainRules.VPendSock] = 1;
                Emit("SpzMainCastEnd", Boss.Position, 0, -1);
            }

            if (DragonVar[SpzMainRules.VPendSock] != 0 && DragonAction != DragonActNeutralize && DragonAction != DragonActPhaseShift
                && DragonAction != DragonActLast && !SpzMainUninterruptible && DragonAction != DragonActIncoming)
            {
                DragonVar[SpzMainRules.VPendSock] = 0;
                StartSpzSockStart();
            }

            if (QaSpzPoison && DragonVar[SpzMainRules.VMain] == 0 && SpzProc(SpzMainRules.P2)
                && DragonVar[SpzMainRules.VCool] > SpzMainRules.QaAfterMs)
            {
                DragonVar[SpzMainRules.VCool] = SpzMainRules.QaAfterMs; // QA: the next main soon
                DragonVar[SpzMainRules.VQa]++;
            }
        }

        void SpzB12()
        {
            SpzProcSet(SpzMainRules.P5 | SpzMainRules.P6, false);
            DragonVar[SpzMainRules.VMain] = 0;
            SpzProcSet(SpzMainRules.P2, true);
            DragonVar[SpzMainRules.VT2From] = TickIndex;
        }

        void SpzT4()
        {
            if (DragonVar[SpzMainRules.VMain] != 1)
            {
                return;
            }

            int max = Boss.Phase >= 2 ? SpzMainRules.Max2 : SpzMainRules.Max1;

            if (DragonVar[SpzMainRules.VSummonCount] < max)
            {
                DragonVar[SpzMainRules.VSummonCount]++;
                DragonVar[SpzMainRules.VRemain]++;
                uint r = NextRandom() % 60; // gacha(6, 10, 7, 10, 8, 10, 9, 10, 10, 20)
                int slot = r < 10 ? SpzMainRules.VLT : r < 20 ? SpzMainRules.VRT : r < 30 ? SpzMainRules.VRB : r < 40 ? SpzMainRules.VLB : SpzMainRules.VBeadR;
                DragonVar[slot]++;
                DragonVar[SpzMainRules.VSym9]++;
                return;
            }

            if (DragonVar[SpzMainRules.VSock] != 0)
            {
                return;
            }

            int remain = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && (o.Kind == NabelObjectiveKind.SpzBall && o.State != SpzMainRules.BsSock
                    || o.Kind == NabelObjectiveKind.SpzZombie && o.Variant == SpzMainRules.ZBead && o.State != SpzMainRules.ZsConvert))
                {
                    remain++;
                }
            }

            if (remain < DragonVar[SpzMainRules.VSym9])
            {
                DragonVar[SpzMainRules.VRemain] = remain;
                DragonVar[SpzMainRules.VSym9] = remain;
            }
        }

        // T11 (HP <= 50 %): TARGET CASTING CANCEL + NUMBERSET IMAGE DRAW END
        void SpzMainCastCancel()
        {
            if (BakalDragon != DragonRules.Spirazzi || DragonVar[SpzMainRules.VCastTick] == 0)
            {
                return;
            }

            DragonVar[SpzMainRules.VCastTick] = 0;
            SpzProcSet(SpzMainRules.PCast, false);
            Emit("SpzMainCastCancel", Boss.Position, 0, -1);
        }

        // ============================== the boss's acts ==============================
        void StartSpzFume()
        {
            SpzAct(DragonActSpzFume);
            DragonVar[SpzMainRules.VCool] = QaSpzPoison ? SpzMainRules.QaAfterMs : SpzMainRules.CoolAfterMs;
            SpzProcSet(SpzMainRules.P2 | SpzMainRules.P3, false);
            SpzProcSet(SpzMainRules.P5, true);
            DragonVar[SpzMainRules.VT5From] = TickIndex;
            DragonVar[SpzMainRules.VMain] = 1;
            DragonVar[SpzMainRules.VErasable] = 1;

            for (int s = SpzMainRules.VSym9; s <= SpzMainRules.VBeadR; s++)
            {
                DragonVar[s] = 0;
            }

            DragonVar[SpzMainRules.VMains]++;
            SetSpzGates(true);
            Boss.PatternName = "메인 패턴 · 독기";
            Emit("SpzFume", Boss.Position, Boss.Phase, -1); // NOTICE <7::Sparazzi_Raid_PoisonFume> + Rosa <8::Bakal_RosaSparazziHint3>
        }

        void StepSpzFume()
        {
            int t = DragonSubMs;

            if (t >= SpzMainRules.FumeZombieMs && SpzOnce(1))
            {
                SpzKillZombies(false); // frame 2: 109015051 / 052 RESTORE HP -110 %
            }

            if (t >= SpzMainRules.FumeDestroyMs && SpzOnce(2))
            {
                EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.SpzBall || o.Kind == NabelObjectiveKind.SpzSpawnSmoke); // frame 11
            }

            if (t >= SpzMainRules.FumeMainMs && SpzOnce(4))
            {
                SpzFumeMain();
            }

            if (t >= SpzMainRules.FumeMs)
            {
                HrEnd();
            }
        }

        // poisonfume frame 12: reset_att_7, T7 (T8) + T9, the cast bar, the main AI, the smokes
        void SpzFumeMain()
        {
            int now = TickIndex;
            DragonVar[SpzMainRules.VSummonCount] = 0;
            DragonVar[SpzMainRules.VRemain] = 0;
            DragonVar[SpzMainRules.VBuff] = 0;
            DragonVar[SpzMainRules.VSym9] = 0;
            DragonVar[SpzMainRules.VT7From] = now;
            DragonVar[SpzMainRules.VCastTick] = now + 1;
            SpzProcSet(SpzMainRules.P7 | SpzMainRules.P9 | SpzMainRules.PMainAi | SpzMainRules.PCast, true);
            SpzProcSet(SpzMainRules.P10, false);
            int life = Boss.Phase >= 2 ? SpzMainRules.Phase2Ms : SpzMainRules.Phase1Ms;
            Emit("SpzMainCast", Boss.Position, life, -1); // TARGET CASTING + SCREEN GAUGE MonsterFace 2211 <7::Sparazzi_Raid_Main_Pattern>
            // summonbeadsmoke: dir 4 in the boss map, dir 0..3 in the corner maps
            var bs = SpawnSpzObject(
                NabelObjectiveKind.SpzBeadSmoke,
                SpzMainRules.BossMap,
                new Vector2(
                    SpzRange(SpzMainRules.CentreX - SpzMainRules.SmokeBossSpreadX, SpzMainRules.CentreX + SpzMainRules.SmokeBossSpreadX),
                    SpzRange(SpzMainRules.CentreY - SpzMainRules.SmokeBossSpreadY, SpzMainRules.CentreY + SpzMainRules.SmokeBossSpreadY)),
                1);
            bs.Variant = 4;
            bs.Required = life;

            for (int k = 0; k < 4; k++)
            {
                var c = SpawnSpzObject(
                    NabelObjectiveKind.SpzBeadSmoke,
                    SpzMainRules.CornerMap[k],
                    new Vector2(SpzMainRules.CornerSmokeX[k], SpzMainRules.CornerSmokeY[k]),
                    1);
                c.Variant = k;
                c.Required = life;
            }

            // summonwarriorsmoke in the eight maps
            for (int m = 0; m < SpzMainRules.Maps; m++)
            {
                if (m == SpzMainRules.BossMap)
                {
                    continue;
                }

                var w = SpawnSpzObject(
                    NabelObjectiveKind.SpzWarriorSmoke,
                    m,
                    new Vector2(
                        SpzRange(SpzMainRules.OtherCx - SpzMainRules.SmokeSideSpreadX, SpzMainRules.OtherCx + SpzMainRules.SmokeSideSpreadX),
                        SpzRange(SpzMainRules.OtherCy - SpzMainRules.SmokeSideSpreadY, SpzMainRules.OtherCy + SpzMainRules.SmokeSideSpreadY)),
                    1);
                w.Required = life;
            }
        }

        void StartSpzSockStart()
        {
            SpzAct(DragonActSpzSockStart);
            DragonVar[SpzMainRules.VSocks]++;
            Boss.PatternName = "메인 패턴 · 독기 흡수";
            Emit("SpzSockStart", Boss.Position, 0, -1);
        }

        void StepSpzSockStart()
        {
            int t = DragonSubMs;

            if (t >= SpzMainRules.SockStartKillMs && SpzOnce(1))
            {
                SpzKillZombies(false); // frames 4..5: zombies -110 %, smokes -> End, 228 / 206 DESTROY
                EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.SpzBeadSmoke || o.Kind == NabelObjectiveKind.SpzWarriorSmoke);
            }

            if (t >= SpzMainRules.SockStartLoopMs)
            {
                StartSpzSockLoop();
            }
        }

        void StartSpzSockLoop()
        {
            SpzAct(DragonActSpzSockLoop);
            DragonVar[SpzMainRules.VSock] = 1;
            DragonVar[SpzMainRules.VLoopTick] = TickIndex;
            SpzProcSet(SpzMainRules.PMainAi, false); // CHANGE AI back to Sparazzi_1Phase.lua / 2Phase.lua
            SpzProcSet(SpzMainRules.PSockT4, true);
            SpzProcSet(SpzMainRules.PSockT3, false);
            SetSpzGates(false);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.SpzBall && o.State != SpzMainRules.BsSock)
                {
                    SpzState(o, SpzMainRules.BsSock); // loop_sock: the balls fly to the boss
                }
            }

            Emit("SpzSockLoop", Boss.Position, DragonVar[SpzMainRules.VSym9], -1);
        }

        void StepSpzSockLoop()
        {
            int t = DragonRules.Ms(TickIndex - DragonVar[SpzMainRules.VLoopTick]);

            // PULL APPENDAGE SPEED 3 2 VALIDTIME 1500 on the players of this map
            if (t < SpzMainRules.SockPullMs)
            {
                SpzPull();
            }

            // T4 CHECK TIME 2000: the players of the other maps (dead included) -> DELAY 1000 -> MOVE MAP (1,2)
            //  (the teleport loop object on each player runs its DELAY 1000 on its own: UpdateSpzMain moves them even after the loop ended)
            if (SpzProc(SpzMainRules.PSockT4) && t > SpzMainRules.SockMoveCheckMs)
            {
                SpzProcSet(SpzMainRules.PSockT4, false);
                DragonVar[SpzMainRules.VMoveAt] = TickIndex + DragonRules.Ticks(SpzMainRules.SockMoveDelayMs);
                Emit("SpzTeleportLoop", Boss.Position, 0, -1);
            }

            // CHECK TIME att_8_sock_time -> T3 ON; T3 CHECK TIME 120
            if (t > SpzMainRules.SockTimeMs && !SpzProc(SpzMainRules.PSockT3) && SpzOnce(1))
            {
                SpzProcSet(SpzMainRules.PSockT3, true);
                DragonVar[SpzMainRules.VT3From] = TickIndex;
            }

            if (SpzProc(SpzMainRules.PSockT3) && DragonWindowCrossed(DragonVar[SpzMainRules.VT3From], SpzMainRules.SockT3EveryMs))
            {
                if (DragonVar[SpzMainRules.VSym9] > 0)
                {
                    DragonVar[SpzMainRules.VCurPoison] = Math.Max(0, Math.Min(SpzMainRules.MaxPoison, DragonVar[SpzMainRules.VCurPoison] + SpzMainRules.RatePerCount));
                    DragonVar[SpzMainRules.VRemain] = DragonVar[SpzMainRules.VSym9];
                    DragonVar[SpzMainRules.VSym9]--;
                    SpzDropSockBall();

                    if (DragonVar[SpzMainRules.VCurPoison] >= SpzMainRules.MaxPoison)
                    {
                        DragonVar[SpzMainRules.VCurPoison] = 0;
                        DragonVar[SpzMainRules.VDisplay] = Math.Min(SpzMainRules.PoisonMaxStack, DragonVar[SpzMainRules.VDisplay] + 1);
                        Emit("SpzPoisonStackUp", Boss.Position, DragonVar[SpzMainRules.VDisplay], -1);
                    }
                }
                else
                {
                    SpzProcSet(SpzMainRules.PSockT3 | SpzMainRules.PSockT4 | SpzMainRules.PCast, false);
                    DragonVar[SpzMainRules.VSym9] = 0;
                    DragonVar[SpzMainRules.VCastTick] = 0;
                    StartSpzSockEnd();
                }
            }
        }

        void SpzPull()
        {
            var g = CurrentDragonGeo;
            var b = HrPx();

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || DragonHeld(p.Id))
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);
                float dx = b.x - q.x, dy = b.y - q.y;
                float sx = Math.Abs(dx) < SpzMainRules.PullPxX ? dx : Math.Sign(dx) * SpzMainRules.PullPxX;
                float sy = Math.Abs(dy) < SpzMainRules.PullPxY ? dy : Math.Sign(dy) * SpzMainRules.PullPxY;
                p.Position = DragonRules.Move(g, p.Position, DragonRules.World(g, q.x + sx, q.y + sy));
            }
        }

        // one sock ball reaches the boss per symbol-9 step
        void SpzDropSockBall()
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.SpzBall && o.State == SpzMainRules.BsSock)
                {
                    o.Active = false;
                    EldirObjects.RemoveAt(i);
                    return;
                }
            }
        }

        void StartSpzSockEnd()
        {
            SpzAct(DragonActSpzSockEnd);
            SpzProcSet(SpzMainRules.PRotOff, false); // rotate trigger ON
            DragonVar[SpzMainRules.VMain] = 0;
            DragonVar[SpzMainRules.VSock] = 0;
            DragonVar[SpzMainRules.VSym9] = 0;
            DragonVar[SpzMainRules.VWarrior] = 0;
            EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.SpzBall || o.Kind == NabelObjectiveKind.SpzZombie && o.Variant == SpzMainRules.ZBead);
            Emit("SpzSockEnd", Boss.Position, DragonVar[SpzMainRules.VDisplay] * 1000 + DragonVar[SpzMainRules.VApply], -1);
        }

        void StepSpzSockEnd()
        {
            int t = DragonSubMs;
            bool same = DragonVar[SpzMainRules.VDisplay] == DragonVar[SpzMainRules.VApply];

            if (t >= SpzMainRules.SockEndBuffMs && SpzOnce(1) && same && DragonVar[SpzMainRules.VBuff] > 0)
            {
                SpzBuff();
            }

            if (t >= SpzMainRules.SockEndNextMs && SpzOnce(2))
            {
                if (!same)
                {
                    StartSpzGlider();
                }
                else
                {
                    DvCool(SpirazziRestoreRules.VRainReady, SpirazziRestoreRules.RainCoolMs); // RESTART COOLTIME o:Poison_Rain_Start
                    StartSpzSpawnZombie(true);
                }
            }

            if (t >= SpzMainRules.SockEndMs && DragonAction == DragonActSpzSockEnd)
            {
                HrEnd();
            }
        }

        void SpzBuff()
        {
            DragonVar[SpzMainRules.VBuffUntil] = TickIndex + DragonRules.Ticks(SpzMainRules.BuffTimeS * 1000);
            DragonVar[SpzMainRules.VBuffs]++;
            Emit("SpzBeadBuff", Boss.Position, DragonVar[SpzMainRules.VBuff], -1); // <7::Sparazzi_Raid_Bead_buff> %d s %d %
        }

        void StartSpzGlider()
        {
            SpzAct(DragonActSpzGlider);
            DragonVar[SpzMainRules.VGliders]++;
            var b = HrPx();
            DragonVar[SpzMainRules.VFromX] = (int)Math.Round(b.x);
            DragonVar[SpzMainRules.VFromY] = (int)Math.Round(b.y);
            Boss.PatternName = "메인 패턴 · 활공";
            Emit("SpzGlider", Boss.Position, DragonVar[SpzMainRules.VDisplay], -1);
        }

        void StepSpzGlider()
        {
            int t = DragonSubMs;

            if (t >= SpzMainRules.GliderCamMs && SpzOnce(1))
            {
                Emit("SpzGliderNotice", Boss.Position, 0, -1); // NOTICE <7::Sparazzi_Raid_Glider_0>
            }

            if (t >= SpzMainRules.GliderMove0 && t <= SpzMainRules.GliderMove1 + 20)
            {
                float u = SrFrac(t, SpzMainRules.GliderMove0, SpzMainRules.GliderMove1);
                float x0 = DragonVar[SpzMainRules.VFromX], y0 = DragonVar[SpzMainRules.VFromY];
                HrSetPx(x0 + (SpzMainRules.CentreX - x0) * u, y0 + (SpzMainRules.CentreY - y0) * u, true);
            }

            if (t >= SpzMainRules.GliderResetMs && SpzOnce(2))
            {
                DragonVar[SpzMainRules.VRemain] = 0; // reset_cur_poison
                Emit("SpzGliderNotice", Boss.Position, 1, -1);
            }

            if (t >= SpzMainRules.GliderPoisonMs && SpzOnce(4))
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp > 0 && !p.Departed && p.Invulnerable <= 0f && !DragonHeld(p.Id) && SpzMapOfRoom(p.RoomId) >= 0)
                    {
                        SpzHitPlayer(p, SpzMainRules.GliderBonus, SpzHitGlider, -1); // sparazzimainpoision on every player
                    }
                }
            }

            if (t >= SpzMainRules.GliderHintMs && SpzOnce(8) && DragonVar[SpzMainRules.VHint] == 1)
            {
                Emit("SpzRosaHint", Boss.Position, 2, -1); // <8::Bakal_RosaSparazziHint2>
            }

            if (t >= SpzMainRules.GliderApplyMs && SpzOnce(16))
            {
                DvCool(SpirazziRestoreRules.VRainReady, SpirazziRestoreRules.RainCoolMs);
                DragonVar[SpzMainRules.VApply] = DragonVar[SpzMainRules.VDisplay]; // DUNGEON SYMBOL COPY apply_poison_stack
                DragonVar[SpzMainRules.VPoisonFrom] = TickIndex;
                Emit("SpzPoisonApply", Boss.Position, DragonVar[SpzMainRules.VApply], -1);

                if (DragonVar[SpzMainRules.VBuff] > 0)
                {
                    SpzBuff();
                }
            }

            if (t >= SpzMainRules.GliderNextMs && SpzOnce(32))
            {
                if (DragonVar[SpzMainRules.VHint] == 0)
                {
                    DragonVar[SpzMainRules.VHint] = 1;
                    Emit("SpzRosaHint", Boss.Position, 1, -1); // <8::Bakal_RosaSparazziHint>
                }

                StartSpzSpawnZombie(true);
            }
        }

        // SpawnZombie: attack 25 (AI, cooltime) or etc 36 (forced)
        bool TryStartSpzSpawnZombie()
        {
            if (!DvReady(SpzMainRules.VZombieReady))
            {
                return false;
            }

            DvCool(SpzMainRules.VZombieReady, SpzMainRules.ZombieCoolMs);
            StartSpzSpawnZombie(false);
            return true;
        }

        void StartSpzSpawnZombie(bool etc)
        {
            if (DragonVar[SpzMainRules.VWarrior] >= SpzMainRules.WarriorMax)
            {
                SpirazziBreathReady = TickIndex; // frame 0: SET ATTACK ACTION NearAttBreath_Start (27)
                if (TryStartSpirazziBreath())
                {
                    return;
                }
            }

            SpzAct(DragonActSpzSpawnZombie);
            Emit("SpzSpawnZombie", Boss.Position, etc ? 1 : 0, -1);
        }

        void StepSpzSpawnZombie()
        {
            int t = DragonSubMs;

            if (t >= SpzMainRules.SpawnZombieSmokeMs && SpzOnce(1))
            {
                var b = HrPx();
                var s = SpawnSpzObject(
                    NabelObjectiveKind.SpzSpawnSmoke,
                    SpzMainRules.BossMap,
                    new Vector2(b.x + DragonFacing * SpzMainRules.SpawnSmokeX, b.y),
                    DragonFacing);
                int setting = SpzMainRules.DaggerCount + SpzRand(SpzMainRules.WarriorMax - SpzMainRules.DaggerCount + 1); // randomRange(4, 5)
                s.Required = setting;
                s.Counter = setting; // spawn_count
                s.Progress = 0;

                if (DragonVar[SpzMainRules.VSpawnMsg] == 0)
                {
                    DragonVar[SpzMainRules.VSpawnMsg] = 1;
                    Emit("SpzRosaHint", Boss.Position, 0, -1); // <8::Bakal_RosaMeetCombat>
                }
            }

            if (t >= SpzMainRules.SpawnZombieMs)
            {
                HrEnd();
            }
        }

        bool TryStartSpzFrenzy()
        {
            if (!DvReady(SpzMainRules.VFrenzyReady))
            {
                return false;
            }

            DvCool(SpzMainRules.VFrenzyReady, SpzMainRules.FrenzyCoolMs);

            if (DragonVar[SpzMainRules.VManager] != 0)
            {
                int r = SpzRand(3); // randomSelect(1, 3, 5)
                if (r == 0)
                {
                    StartDragonAttack(0, SpirazziRules.Cool0Ms);
                }
                else if (r == 1)
                {
                    StartSpzAtt1();
                }
                else
                {
                    StartDragonAttack(1, SpirazziRules.Cool1Ms);
                }

                return true;
            }

            if (DragonVar[SpzMainRules.VWarrior] < SpzMainRules.FrenzyNeed)
            {
                StartSpzSpawnZombie(false);
                return true;
            }

            SpzAct(DragonActSpzFrenzy);
            Emit("SpzFrenzy", Boss.Position, 0, -1);
            return true;
        }

        void StepSpzFrenzy()
        {
            int t = DragonSubMs;

            if (t >= SpzMainRules.FrenzyAtMs && SpzOnce(1))
            {
                DragonVar[SpzMainRules.VManager] = 1;
                DragonVar[SpzMainRules.VFrenzyUntil] = TickIndex + DragonRules.Ticks(SpzMainRules.FrenzyMs);
                DragonVar[SpzMainRules.VFrenzies]++;
                Emit("SpzFrenzyOn", Boss.Position, SpzMainRules.FrenzyMs, -1);
            }

            if (t >= SpzMainRules.FrenzyActMs)
            {
                HrEnd();
            }
        }

        bool StepSpzMain()
        {
            switch (DragonAction)
            {
                case DragonActSpzFume:
                    StepSpzFume();
                    return true;
                case DragonActSpzSockStart:
                    StepSpzSockStart();
                    return true;
                case DragonActSpzSockLoop:
                    StepSpzSockLoop();
                    return true;
                case DragonActSpzSockEnd:
                    StepSpzSockEnd();
                    return true;
                case DragonActSpzGlider:
                    StepSpzGlider();
                    return true;
                case DragonActSpzSpawnZombie:
                    StepSpzSpawnZombie();
                    return true;
                case DragonActSpzFrenzy:
                    StepSpzFrenzy();
                    return true;
            }

            return false;
        }

        // ThinkSpirazzi: the main lua while PMainAi (true = it handled this think)
        bool ThinkSpzMain()
        {
            if (!SpzMainAi)
            {
                return false;
            }

            if (DragonTarget() != null)
            {
                SpirazziLines(Boss.Phase >= 2 ? SpzMain2Lines : SpzMain1Lines);
            }

            return true;
        }

        // ShiftTo2Phase (raid/shiftto2phase.act, BeginSpzShift / StepSpzShift): frame 0 resets the main, frame 7 (1010) MOVE MAP (1,2), frame 13 (3360) every zombie -110 %,
        //  frame 21 (4600) zombie_warrior_count 0, frame 45 (8760) energy balls DESTROY
        void SpzMainShiftBegin()
        {
            DragonVar[SpzMainRules.VOnce] = 0;
            DragonVar[SpzMainRules.VMain] = 0;
            DragonVar[SpzMainRules.VSock] = 0;
            DragonVar[SpzMainRules.VErasable] = 0;

            for (int s = SpzMainRules.VSym9; s <= SpzMainRules.VBeadR; s++)
            {
                DragonVar[s] = 0;
            }

            DragonVar[SpzMainRules.VCastTick] = 0;
            DragonVar[SpzMainRules.VPendSock] = 0;
            DragonVar[SpzMainRules.VCool] = QaSpzPoison ? SpzMainRules.QaFirstMs : SpzMainRules.CoolInitMs; // shift_2phase: att_7_cooltime_init
            DragonVar[SpzMainRules.VSummonCount] = 10000;
            DragonVar[SpzMainRules.VProc] = SpzMainRules.P2; // T1 / T2 RESET + ON; T3 / T5 / T6 / T7 / T8 / T11 OFF (rotate back on)
            DragonVar[SpzMainRules.VT2From] = TickIndex;
            SetSpzGates(false);
            EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.SpzBeadSmoke || o.Kind == NabelObjectiveKind.SpzWarriorSmoke); // custom 1 (End)
        }

        void SpzMainShift(int ms)
        {
            if (ms >= 1010 && SpzOnce(1))
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!p.Departed && SpzSideRoom(p.RoomId))
                    {
                        SpzMoveToBossMap(p);
                    }
                }
            }

            if (ms >= 3360 && SpzOnce(2))
            {
                SpzKillZombies(true);
            }

            if (ms >= 4600 && SpzOnce(4))
            {
                DragonVar[SpzMainRules.VWarrior] = 0;
            }

            if (ms >= 8760 && SpzOnce(8))
            {
                EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.SpzBall);
            }
        }

        // RESTORE HP -110 %: daggers / sticks (+ beads when `beads`)
        void SpzKillZombies(bool beads)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.SpzZombie && (beads || o.Variant != SpzMainRules.ZBead))
                {
                    o.Active = false;
                    o.Hp = 0;
                    Emit("SpzZombieDown", o.Position, o.Id, -1);
                }
            }

            EldirObjects.RemoveAll(o => o.Kind == NabelObjectiveKind.SpzZombie && !o.Active);
        }

        // ============================== the poison appendage ==============================
        void UpdateSpzPoison()
        {
            int stack = DragonVar[SpzMainRules.VApply];

            if (stack <= 0 || !DragonWindowCrossed(DragonVar[SpzMainRules.VPoisonFrom], SpzMainRules.PoisonTickMs))
            {
                return;
            }

            float rate = SpzMainRules.PoisonPerTick * (1f + SpzMainRules.PoisonWeight * (Math.Min(SpzMainRules.PoisonMaxStack, stack) - 1));

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 1f || p.Departed || SpzMapOfRoom(p.RoomId) < 0)
                {
                    continue;
                }

                float dmg = p.MaxHp * rate;
                p.Hp = Math.Max(1f, p.Hp - dmg); // IMMORTAL APPENDAGE (PROJECT RULE)
                DragonVar[SpzMainRules.VPoisonTicks]++;
                Emit("SpzPoisonTick", p.Position, dmg, p.Id);
            }
        }

        // ============================== objects ==============================
        NabelObjective SpawnSpzObject(NabelObjectiveKind kind, int m, Vector2 px, int dir)
        {
            var g = SpzMainRules.MapGeo(m);
            var o = SpawnDragonObject(kind, DragonRules.World(g, px.x, px.y), dir);
            o.Anchor = px;
            o.RoomId = SpzRoomOfMap(m);
            return o;
        }

        void SpzState(NabelObjective o, int s)
        {
            o.State = s;
            o.StateStartTick = TickIndex;
        }

        void SpzSetPx(NabelObjective o, float x, float y)
        {
            var g = SpzMainRules.MapGeo(SpzMapOfRoom(o.RoomId));
            o.Anchor = new Vector2(x, y);
            o.Position = DragonRules.World(g, x, y);
        }

        NabelObjective SpawnSpzBall(int m, Vector2 px, int dir)
        {
            var o = SpawnSpzObject(NabelObjectiveKind.SpzBall, m, px, 1);
            o.Variant = dir;
            o.Destination = new Vector2(
                Math.Max(SpzMainRules.BallDestMinX, Math.Min(SpzMainRules.BallDestMaxX, px.x + SpzRange(-400f, 400f))),
                Math.Max(SpzMainRules.BallDestMinY, Math.Min(SpzMainRules.BallDestMaxY, px.y + SpzRange(-100f, 100f))));
            SpzState(o, SpzMainRules.BsFly);
            DragonVar[SpzMainRules.VBalls]++;
            return o;
        }

        NabelObjective SpawnSpzZombie(int kind, int m, Vector2 px, int dir, bool pattern)
        {
            var o = SpawnSpzObject(NabelObjectiveKind.SpzZombie, m, px, dir);
            o.Variant = kind;
            o.Hp = o.MaxHp = RoomMobHp;
            o.Counter = pattern ? 1 : 0; // is_pattern
            o.NextActionTick = TickIndex;
            o.SlashReadyTick = TickIndex; // attack 0 ready
            o.FrozenUntilTick = TickIndex; // attack 1 ready (bead)
            SpzState(o, SpzMainRules.ZsIncoming);

            if (kind == SpzMainRules.ZBead)
            {
                DragonVar[SpzMainRules.VBeads]++;
            }
            else
            {
                DragonVar[SpzMainRules.VWarrior]++; // proc LIMIT 1: zombie_warrior_count + 1
                DragonVar[SpzMainRules.VZombies]++;
            }

            Emit("SpzZombieSpawn", o.Position, kind, -1);
            return o;
        }

        bool SpirazziGone => CurrentDragonDead || Boss.Hp <= 0f;

        void UpdateSpzObjects()
        {
            bool removed = false;
            int main = DragonVar[SpzMainRules.VMain], sock = DragonVar[SpzMainRules.VSock], erasable = DragonVar[SpzMainRules.VErasable];

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SpzMainKind(o.Kind))
                {
                    continue;
                }

                int ms = DragonRules.Ms(TickIndex - o.StateStartTick), age = DragonRules.Ms(TickIndex - o.SpawnTick);

                switch (o.Kind)
                {
                    case NabelObjectiveKind.SpzBeadSmoke:
                        if (age >= o.Required - 2000 || main == 0)
                        {
                            o.Active = false; // End at life - 2000
                            break;
                        }

                        if (DragonWindowCrossed(o.SpawnTick, SpzMainRules.BeadCheckMs) && !SpirazziGone)
                        {
                            SpzBeadSmokeCheck(o);
                        }

                        break;
                    case NabelObjectiveKind.SpzWarriorSmoke:
                        if (age >= o.Required - 2000 || main == 0)
                        {
                            o.Active = false;
                            break;
                        }

                        if (DragonWindowCrossed(o.SpawnTick, SpzMainRules.WarriorCheckMs))
                        {
                            if (DragonVar[SpzMainRules.VWarrior] >= SpzMainRules.WarriorMax || SpzRand(100) >= SpzMainRules.WarriorGacha)
                            {
                                o.Active = false; // End
                            }
                            else
                            {
                                var p = new Vector2(
                                    SpzRange(SpzMainRules.OtherCx - SpzMainRules.WarriorSpreadX, SpzMainRules.OtherCx + SpzMainRules.WarriorSpreadX),
                                    SpzRange(SpzMainRules.OtherCy - SpzMainRules.WarriorSpreadY, SpzMainRules.OtherCy + SpzMainRules.WarriorSpreadY));
                                int kind = SpzMainRules.ZDagger + SpzRand(2); // 109015051 + random(2)
                                SpawnSpzZombie(kind, SpzMapOfRoom(o.RoomId), SnapPx(SpzMapOfRoom(o.RoomId), p), 1, true);
                            }
                        }

                        break;
                    case NabelObjectiveKind.SpzSpawnSmoke:
                        if (DragonWindowCrossed(o.SpawnTick, SpzMainRules.SpawnEveryMs))
                        {
                            int setting = o.Required, count = o.Counter;
                            bool room = DragonVar[SpzMainRules.VWarrior] < SpzMainRules.WarriorMax;

                            if (count > 0 && room)
                            {
                                int kind = count > setting - SpzMainRules.DaggerCount ? SpzMainRules.ZDagger : SpzMainRules.ZStick;
                                o.Counter = Math.Max(0, count - 1);
                                var p = new Vector2(o.Anchor.x - 150f + SpzRand(300), o.Anchor.y + 20f + SpzRand(30));
                                SpawnSpzZombie(kind, SpzMainRules.BossMap, SnapPx(SpzMainRules.BossMap, p), o.Direction, false);
                            }
                            else
                            {
                                o.Active = false; // DESTROY
                            }
                        }

                        break;
                    case NabelObjectiveKind.SpzBall:
                        StepSpzBall(o, ms, main, erasable);
                        break;
                    case NabelObjectiveKind.SpzZombie:
                        StepSpzZombie(o, ms, main, sock);
                        break;
                }

                if (!o.Active)
                {
                    removed = true;
                }
            }

            if (removed)
            {
                EldirObjects.RemoveAll(o => !o.Active && SpzMainKind(o.Kind));
            }
        }

        Vector2 SnapPx(int m, Vector2 px)
        {
            var g = SpzMainRules.MapGeo(m);
            return DragonRules.Px(g, SnapWalkable(g, DragonRules.World(g, px.x, px.y)));
        }

        void SpzBeadSmokeCheck(NabelObjective o)
        {
            int dir = o.Variant;

            if (dir < 4)
            {
                int slot = SpzMainRules.VLT + dir;

                if (DragonVar[slot] > 0)
                {
                    DragonVar[slot]--;
                    int m = SpzMainRules.CornerMap[dir];
                    var p = new Vector2(
                        SpzRange(SpzMainRules.OtherCx - SpzMainRules.BeadSpreadX, SpzMainRules.OtherCx + SpzMainRules.BeadSpreadX),
                        SpzRange(SpzMainRules.OtherCy - SpzMainRules.BeadSpreadY, SpzMainRules.OtherCy + SpzMainRules.BeadSpreadY));
                    var z = SpawnSpzZombie(SpzMainRules.ZBead, m, SnapPx(m, p), 1, false);
                    z.Direction = 1;
                    z.Progress = dir; // o:dir
                }

                return;
            }

            if (DragonVar[SpzMainRules.VBeadR] > 0)
            {
                DragonVar[SpzMainRules.VBeadR]--;
                int k = SpzRand(4), m = SpzMainRules.EdgeMap[k]; // rs(16, 17, 18, 19)
                var p = new Vector2(
                    SpzRange(SpzMainRules.OtherCx - SpzMainRules.BeadSpreadX, SpzMainRules.OtherCx + SpzMainRules.BeadSpreadX),
                    SpzRange(SpzMainRules.OtherCy - SpzMainRules.BallSpreadY, SpzMainRules.OtherCy + SpzMainRules.BallSpreadY));
                SpawnSpzBall(m, p, 5 + k);
            }
        }

        void StepSpzBall(NabelObjective o, int ms, int main, int erasable)
        {
            switch (o.State)
            {
                case SpzMainRules.BsFly:
                {
                    float u = SrFrac(ms, SpzMainRules.BallFly0, SpzMainRules.BallFly1);

                    if (ms >= SpzMainRules.BallFly0 && o.Progress == 0)
                    {
                        o.Progress = 1;
                        o.TrackingOffset = o.Anchor; // the parabola's start point (map px)
                    }

                    if (o.Progress == 1)
                    {
                        var a = o.TrackingOffset;
                        SpzSetPx(o, a.x + (o.Destination.x - a.x) * u, a.y + (o.Destination.y - a.y) * u);
                    }

                    if (ms >= SpzMainRules.BallFly1)
                    {
                        SpzSetPx(o, o.Destination.x, o.Destination.y);
                        SpzState(o, main == 0 || erasable == 0 ? SpzMainRules.BsDisabled : SpzMainRules.BsLoop);
                        o.OwnerId = -1;
                    }

                    break;
                }
                case SpzMainRules.BsLoop:
                    if (erasable == 0 || main == 0)
                    {
                        if (DragonWindowCrossed(o.StateStartTick, SpzMainRules.BallCheckMs))
                        {
                            o.OwnerId = -1;
                            SpzState(o, SpzMainRules.BsDisabled); // TARGET CASTING CANCEL, loop_disable
                        }

                        break;
                    }

                    if (!DragonWindowCrossed(o.StateStartTick, SpzMainRules.BallCheckMs))
                    {
                        if (o.OwnerId >= 0 && TickIndex >= o.NextActionTick)
                        {
                            SpzCollectBall(o);
                        }

                        break;
                    }

                    bool near = SpzBallNear(o);

                    if (o.OwnerId < 0 && near)
                    {
                        o.OwnerId = SpzBallNearest(o);
                        o.NextActionTick = TickIndex + DragonRules.Ticks(SpzMainRules.BallCastMs); // TARGET CASTING destory_time 500
                        Emit("SpzBallCast", o.Position, o.Id, o.OwnerId);
                    }
                    else if (o.OwnerId >= 0 && !near)
                    {
                        o.OwnerId = -1; // TARGET CASTING CANCEL
                    }

                    if (o.OwnerId >= 0 && TickIndex >= o.NextActionTick)
                    {
                        SpzCollectBall(o);
                    }

                    break;
            }
        }

        bool SpzBallNear(NabelObjective o) => SpzBallNearest(o) >= 0;

        int SpzBallNearest(NabelObjective o)
        {
            int best = -1, bd = int.MaxValue;
            var g = SpzMainRules.MapGeo(SpzMapOfRoom(o.RoomId));

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                {
                    continue;
                }

                int d = SkasaRules.Distance(DragonRules.Px(g, p.Position), o.Anchor);

                if (d < SpzMainRules.BallRange && d < bd)
                {
                    bd = d;
                    best = p.Id;
                }
            }

            return best;
        }

        void SpzCollectBall(NabelObjective o)
        {
            o.Active = false;
            DragonVar[SpzMainRules.VCollected]++;
            Emit("SpzBallCollect", o.Position, o.Id, o.OwnerId);
        }

        // ---------------- zombies ----------------
        PlayerState SpzZombieTarget(NabelObjective o, Vector2 at, DragonGeo g)
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                {
                    continue;
                }

                var q = DragonRules.Px(g, p.Position);
                float d = (q.x - at.x) * (q.x - at.x) + (q.y - at.y) * (q.y - at.y);

                if (d < bd)
                {
                    bd = d;
                    best = p;
                }
            }

            return best;
        }

        bool SpzZombieInvincible(NabelObjective o) => o.Counter == 1 && DragonVar[SpzMainRules.VMain] == 1;

        bool SpzFrenzyOn => TickIndex < DragonVar[SpzMainRules.VFrenzyUntil];

        void StepSpzZombie(NabelObjective o, int ms, int main, int sock)
        {
            int kind = o.Variant, m = SpzMapOfRoom(o.RoomId);
            var g = SpzMainRules.MapGeo(m);
            bool frenzy = kind != SpzMainRules.ZBead && SpzFrenzyOn;

            // Spirazzi gone (CHECK TIME 1000) -> SET HP 0; a pattern zombie outside (1,2) when main turns 0 (CHECK TIME 500)
            if (SpirazziGone || o.Counter == 1 && main == 0 && m != SpzMainRules.BossMap)
            {
                o.Active = false;
                Emit("SpzZombieDown", o.Position, o.Id, -1);
                return;
            }

            if (kind == SpzMainRules.ZBead)
            {
                if (o.State == SpzMainRules.ZsLast)
                {
                    if (ms >= SpzMainRules.BeadLastMs)
                    {
                        o.Active = false; // frame 9 HP LIMIT OFF + DESTROY
                    }

                    return;
                }

                if (o.State == SpzMainRules.ZsConvert)
                {
                    if (ms >= SpzMainRules.BeadConvertMs)
                    {
                        o.Active = false; // the sock ball (ARG 1) flies to the boss: not counted again
                    }

                    return;
                }

                if (DragonWindowCrossed(o.SpawnTick, SpzMainRules.BeadConvertCheckMs) && (sock == 1 || main == 0))
                {
                    SpzState(o, SpzMainRules.ZsConvert);
                    return;
                }

                if (o.Hp <= o.MaxHp * SpzMainRules.BeadLimit + .001f)
                {
                    SpzState(o, SpzMainRules.ZsLast); // LastAction: an energy ball at once
                    SpawnSpzBall(m, o.Anchor, o.Progress & 15);
                    Emit("SpzZombieDown", o.Position, o.Id, -1);
                    return;
                }
            }

            switch (o.State)
            {
                case SpzMainRules.ZsIncoming:
                    if (ms >= SpzMainRules.ZIncomingMs)
                    {
                        SpzState(o, SpzMainRules.ZsStay);
                    }

                    return;
                case SpzMainRules.ZsAttack:
                    StepSpzZombieAttack(o, ms, g, frenzy);
                    return;
            }

            // stay / move: every think term pick, then walk
            var at = o.Anchor;
            var t = SpzZombieTarget(o, at, g);

            if (t == null)
            {
                return;
            }

            var q = DragonRules.Px(g, t.Position);
            o.Direction = q.x >= at.x ? 1 : -1;
            float dx = (q.x - at.x) * o.Direction, dy = q.y - at.y;
            bool inArea = dx <= SpzMainRules.ZFront[kind] && dx >= -SpzMainRules.ZBack[kind] && Math.Abs(dy) <= SpzMainRules.ZUp[kind];

            if (DragonWindowCrossed(o.SpawnTick, SpzMainRules.ZThinkMs) && inArea)
            {
                if (TickIndex >= o.SlashReadyTick)
                {
                    o.SlashReadyTick = TickIndex + DragonRules.Ticks(SpzMainRules.ZCool0[kind]);
                    o.Required = 0;
                    SpzZombieStartAttack(o);
                    return;
                }

                if (kind == SpzMainRules.ZBead && TickIndex >= o.FrozenUntilTick)
                {
                    o.FrozenUntilTick = TickIndex + DragonRules.Ticks(SpzMainRules.ZCool1[kind]);
                    o.Required = 1;
                    SpzZombieStartAttack(o);
                    return;
                }
            }

            if (inArea)
            {
                return;
            }

            float speed = SpzMainRules.ZMove[kind] * (frenzy ? SpzMainRules.FrenzySpeedRate : 1f) / 60f;
            float tx = q.x - o.Direction * Math.Min(SpzMainRules.ZFront[kind] * .5f, Math.Abs(q.x - at.x)), ty = q.y;
            float ddx = tx - at.x, ddy = ty - at.y, len = (float)Math.Sqrt(ddx * ddx + ddy * ddy);

            if (len < .01f)
            {
                return;
            }

            float s = Math.Min(len, speed);
            var w = DragonRules.Move(g, o.Position, DragonRules.World(g, at.x + ddx / len * s, at.y + ddy / len * s));
            o.Position = w;
            o.Anchor = DragonRules.Px(g, w);
        }

        void SpzZombieStartAttack(NabelObjective o)
        {
            SpzState(o, SpzMainRules.ZsAttack);
            o.Progress &= 15; // bits 0..3: the bead's o:dir; bits 4..: the ATTACK BOX frames done
            o.AuraTicks = 0; // hit mask of this attack (player bits)
            Emit("SpzZombieWarn", o.Position, SpzMainRules.ZWarnW * 1000 + SpzMainRules.ZWarnD, -1); // 2026-12-09 fix: was o.Id as the event target (a zombie id, not a player slot) -> RaidContentStep IndexOutOfRange crashed the live server. SIMPLE WARNING box 120 x 50 TIME 1000
        }

        void StepSpzZombieAttack(NabelObjective o, int ms, DragonGeo g, bool frenzy)
        {
            int kind = o.Variant;
            int[] at;
            short[][] b1, b2 = null, b3 = null;

            if (kind == SpzMainRules.ZBead)
            {
                at = o.Required == 0 ? SpzMainRules.BeadA1At : SpzMainRules.BeadA2At;
                b1 = o.Required == 0 ? SpzMainRules.BeadA1Box : SpzMainRules.BeadA2Box;
            }
            else if (kind == SpzMainRules.ZDagger)
            {
                at = SpzMainRules.DaggerAt;
                b1 = SpzMainRules.DaggerBox;
                b2 = SpzMainRules.DaggerBox2;
                b3 = SpzMainRules.DaggerBox3;
            }
            else
            {
                at = SpzMainRules.StickAt;
                b1 = SpzMainRules.StickBox;
            }

            for (int f = 0; f < at.Length; f++)
            {
                if (ms < at[f] || (o.Progress & (16 << f)) != 0)
                {
                    continue;
                }

                o.Progress |= 16 << f;
                float bonus = SpzMainRules.ZBonus[kind];

                if (frenzy)
                {
                    bonus = (100f + bonus) * SpzMainRules.FrenzyDamageRate - 100f; // INCREASE DAMAGE RATE 50
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if ((o.AuraTicks & (1 << p.Id)) != 0 || p.Hp <= 0 || p.Departed || p.Invulnerable > 0f || DragonHeld(p.Id) || p.RoomId != o.RoomId)
                    {
                        continue;
                    }

                    if (SkzBoxTouches(p, g, o.Anchor, o.Direction, b1[f]) || b2 != null && b2[f] != null && SkzBoxTouches(p, g, o.Anchor, o.Direction, b2[f])
                        || b3 != null && b3[f] != null && SkzBoxTouches(p, g, o.Anchor, o.Direction, b3[f]))
                    {
                        o.AuraTicks |= 1 << p.Id;
                        DragonVar[SpzMainRules.VZombieHits]++;
                        SpzHitPlayer(p, bonus, SpzHitZombie, o.Id);
                    }
                }
            }

            int len = kind == SpzMainRules.ZBead && o.Required == 1 ? SpzMainRules.ZAttack2Ms[kind] : SpzMainRules.ZAttackMs[kind];

            if (ms >= len)
            {
                o.Progress &= 15;
                SpzState(o, SpzMainRules.ZsStay);
            }
        }

        void SpzHitPlayer(PlayerState p, float bonus, string tag, int src)
        {
            if (p.RoomId == BossRoom)
            {
                DragonHit(p, bonus, tag, src);
                return;
            }

            HismarRcHitRoom(p, bonus, tag, src);
        }

        // player attacks on the zombies (RaidSimulation.cs, beside DamageBakalMainTargets)
        void DamageSpzZombies(AttackZone zone)
        {
            if (!zone.FromPlayer || BakalDragon != DragonRules.Spirazzi || !InDragonBossRoom)
            {
                return;
            }

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || o.Kind != NabelObjectiveKind.SpzZombie || o.RoomId != zone.RoomId || o.Hp <= 0f
                    || o.State == SpzMainRules.ZsLast || o.State == SpzMainRules.ZsConvert)
                {
                    continue;
                }

                int hid = -30000000 - o.Id;

                if (HasHit(zone, hid) || !PlayerZoneHits(zone, hid, o.Position, NabelCorridorMobHalf))
                {
                    continue;
                }

                MarkHit(zone, hid);

                if (SpzZombieInvincible(o))
                {
                    continue; // IMPROVED INVINCIBLE (is_pattern while main == 1)
                }

                var owner = Players.Find(p => p.Id == zone.OwnerId);
                float dmg = RaidHp.Hit(PartyAdjustedDamage(zone.Damage, owner, zone)); // 2026-12-11 one rounded hit
                float floor = o.Variant == SpzMainRules.ZBead ? RaidHp.Round(o.MaxHp * SpzMainRules.BeadLimit) : 0f; // HP LIMIT ON 1.0 PERCENT (whole number)
                float before = o.Hp;
                o.Hp = Math.Max(floor, o.Hp - dmg);
                SetOnDamageDealt(zone, before - o.Hp);
                Emit("NabelMobHit", o.Position, dmg, zone.OwnerId);

                if (o.Hp <= 0f)
                {
                    o.Active = false;
                    Emit("SpzZombieDown", o.Position, o.Id, zone.OwnerId);
                }
            }
        }
    }
}
