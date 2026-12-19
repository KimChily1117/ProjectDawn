#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 2페이즈 stage 3 -- the main patterns, sim side (Research/ergon-extreme-20261211/p2/sec-C2-mains-energy.md;
    //  boss acts p2/dump/boss-acts-annotated.txt, objects p2/dump/objects-annotated.txt, .mob c:map_x_i / c:map_y_i p2-raw-nonani.txt).
    //  Built:
    //   - Proc T10 -> E133 -> SET ATTACK ACTION by c:main_pattern_value_0/1 (P2-SPEC §2): the moon main 0 (A0) runs; the other three picks
    //     (A1 moon main 1, A26 sun main 0, A28 sun main 1) keep the stage-1 skip (ErgonP2Skip 2xx + Proc T11 ON) -- not built yet.
    //   - Proc T12 (the main's *_start signal): timer, c:mainduring = 1, the current energy floored at 50, the TARGET CASTING gauge (B14 moon 0:
    //     60000 ms, Monster/MonsterFace.img 2416, <7::Ergon_Phase_2_Extreme_MainPattern_0>), the judge ON.
    //   - Proc T13 (moon 0): no 109119107 left outside End -> INIT_GIANT_TIMER / giant start / c:main_success / main_0_end -> E151; elapsed
    //     > 60000 -> INIT_MAIN_DURING / main_0_end -> E152. T32 (every 500 ms): main_success == 1 and not in E151 -> E151.
    //   - E151 (success groggy, 7000 ms reverse green gauge <7::Ergon_Phase_2_Extreme_Groggy>, boss APPENDAGE damage reduce -40 = taken +40 %
    //     until the 7000 DELETE APPENDAGE, 109123157 cleaner, current energy -50) and E152 (fail: cleaner, jump to the map centre, f20 .. f44
    //     every 4 frames APPEND HIT on every damageable player, PATTERN_FAIL .atk bonus 2000 = 7 hits), both -> Proc T11 RESET + ON.
    //   - the moon main 0 boss chain A0 -> E47 .. E54 -> [E56 .. E65 -> E50] and its objects (kinds 52-62 below).
    //  Not built here: the energy hit check (109123155: +5 / +20 per hit per second) and its punishment (E32 -> E33 / E34 -> E154) -- the
    //   energy only moves by the T12 floor and E151 (as stage 1-2); the giant (Proc T11 keeps the stage-1 skip); the E142 branch (sun main 1).
    //  PROJECT RULEs (data not conclusive; each marked at its place): boss z of the jumps is not simulated (map x / y only, as phase 1);
    //   109119108 re-receiving the custom it is in restarts it; 109119111's [OFFSET] 1000 past the door + STOP MOVE UNABLE POS ends at the
    //   target door; [POS] of a passive created by the boss is the phase-1 ErRel convention (x mirrored by the boss direction).
    //  Kinds (ErgonObj rows, ErgonP2ObjRules.First .. Last):
    //   52 MoonSphere  atk_0_moonsphere 109119104: Start 1500 -> Loop 200 -> End (f1 150: the big 109119107s, f3 340 destroy); Basic creates
    //                  the fox generator 109119108
    //   53 MoonBall    atk0_moonball 109119107 (split 0 big / 1 small, ARG 2 = the split side): Start 1500 -> Loop; Split 600 ms move ->
    //                  Loop; Exp (big absorbed: two small at +-rr(200, 250), rr(-60, 60)) / End (small absorbed), destroyed at f23 1170
    //   54 FoxGen      atk_0_foxgenerator 109119108: Attack_k (custom k + 1) -> at term x n (n 1..5) the doors 109119109 pos_value make a
    //                  moon fox (109123119) or a sun fox (109119111)
    //   55 MoonFox     sunphasemoonfox 109123119 (y_pos): teleport to map_x_0 / map_x_10, Incoming 1680 -> Dash 800 px/s to the far side
    //                  (y + y_pos); a player D < 100, ZPOS < 10 -> attack.atk bonus 400 + 109123107, destroyed
    //   56 FoxPath     foxwarninggenerator 109123120 / atk_0_foxwarninggenerator 109119195 (speed, 0 purple / 1 yellow, to x, to y): moves to
    //                  the target at speed, every 100 ms (50 x, IMMEDIATE) a FOX_WARNING mark (2050 ms); display only
    //   57 MoonFloor   moonfloor 109123107: FloorStart 470, FloorLoop 5062 (D < 100, LAST ATTACKSUCCESSES RESET every 1000 = 1 hit / s,
    //                  atk1_moonfox.atk bonus 20), FloorEnd 930
    //   58 SunFox      atk_0_sunfox 109119111 (target door): Incoming f8 1110 -> MoveReady (path 1800 px/s yellow) + wait_time 1000 -> Move
    //                  800 px/s; each seat once D <= 110, ZPOS < 50, no 109122710 -> 109122710 on that player; no damage
    //   59 SunAura     atk0_aura 109122710 (seat): Start 1050 -> Loop (no limit); the holder taking a monster-team hit -> Destroy; a moon ball
    //                  absorbing it -> End (SUPER DAMAGE PUSH 1000 / 150 ms)
    //   60 Stamp       etc61_attackobject 109122700: CIRCLE 900 TIME 1800 POST 200, at 1800 D < 450 -> etc61_attackobject.atk bonus 20
    //   61 MainFx      a [CREATE ANIMATION OBJECT] of the mains (clip, scale, z, life ms), display only (ErgonP2MainFx)
    //   62 CrossBoom   E57 / E59 SIMPLE WARNING AREA GENERATOR ArcRing at 2740 / 3840 (layout 57 / 59, phase 0 / 1), display only
    public static partial class ErgonP2Rules
    {
        // stage 3 action ids (1100 + attack slot, 1200 + etc index; the field names give the sound cue act, ErgonPresenter.Sound.cs ErActFile)
        public const int ActA0 = 1100, ActE47 = 1247, ActE48 = 1248, ActE49 = 1249, ActE50 = 1250, ActE51 = 1251, ActE52 = 1252, ActE53 = 1253,
            ActE54 = 1254, ActE56 = 1256, ActE57 = 1257, ActE58 = 1258, ActE59 = 1259, ActE60 = 1260, ActE61 = 1261, ActE62 = 1262, ActE63 = 1263,
            ActE64 = 1264, ActE65 = 1265, ActE133 = 1333, ActE151 = 1351, ActE152 = 1352;

        // BASE ANI [DELAY]s (p2/dump/boss-acts-all-anis.txt). Every one of these acts carries [UNINTERRUPTIBLE] (hold).
        public static readonly ErgonRules.Act[] MainActs =
        {
            ErgonRules.NewAct(ActE133, "ergon2_etc_133", "은자 에르곤", "80x8", true, true), // etc/etc_133.ani 640 loop
            ErgonRules.NewAct(ActA0, "ergon2_attack_0", "은자 에르곤 · 어둠의 의지", "80x12", hold: true), // attack/attack_0.ani 960
            ErgonRules.NewAct(ActE47, "ergon2_etc_47", "은자 에르곤 · 어둠의 의지", "50 200x2 100 40 500 100 70x2 100", hold: true), // 1430
            ErgonRules.NewAct(ActE48, "ergon2_etc_48", "은자 에르곤 · 어둠의 의지", "100x3 120x2", hold: true), // 540
            ErgonRules.NewAct(ActE49, "ergon2_etc_49", "은자 에르곤 · 어둠의 의지", "100x4", true, true), // 400 loop
            ErgonRules.NewAct(ActE50, "ergon2_etc_50", "은자 에르곤 · 어둠의 의지", "120x4", true, true), // 480 loop
            ErgonRules.NewAct(ActE51, "ergon2_etc_51", "은자 에르곤 · 어둠의 의지", "100x9", hold: true), // 900
            ErgonRules.NewAct(ActE52, "ergon2_etc_52", "은자 에르곤 · 어둠의 의지", "100 500x2 60x2 80 100x2", hold: true), // 1500
            ErgonRules.NewAct(ActE53, "ergon2_etc_53", "은자 에르곤 · 어둠의 의지", "160 40 38 64 100x3", hold: true), // 602
            ErgonRules.NewAct(ActE54, "ergon2_etc_54", "은자 에르곤 · 어둠의 의지", "120x2 100 60x5 100x3 120", hold: true), // 1060
            ErgonRules.NewAct(ActE56, "ergon2_etc_56", "은자 에르곤 · 어둠의 의지", "100x8", hold: true), // 800
            ErgonRules.NewAct(ActE57, "ergon2_etc_57", "은자 에르곤 · 어둠의 의지", "100x24 120x2 100 60x5 100x4 120x2 100 60x5 100x3", hold: true), // 4380
            ErgonRules.NewAct(ActE58, "ergon2_etc_58", "은자 에르곤 · 어둠의 의지", "100x8", hold: true),
            ErgonRules.NewAct(ActE59, "ergon2_etc_59", "은자 에르곤 · 어둠의 의지", "100x24 120x2 100 60x5 100x4 120x2 100 60x5 100x3", hold: true),
            ErgonRules.NewAct(ActE60, "ergon2_etc_60", "은자 에르곤 · 어둠의 의지", "100x8", hold: true),
            ErgonRules.NewAct(ActE61, "ergon2_etc_61", "은자 에르곤 · 어둠의 의지", "160 500 160x4", true, true), // 1300 loop
            ErgonRules.NewAct(ActE62, "ergon2_etc_62", "은자 에르곤 · 어둠의 의지", "100x3 360 60x3 120x2", hold: true), // 1080
            ErgonRules.NewAct(ActE63, "ergon2_etc_63", "은자 에르곤 · 어둠의 의지", "100x8", hold: true),
            ErgonRules.NewAct(ActE64, "ergon2_etc_64", "은자 에르곤 · 어둠의 의지", "160 500 160x4", true, true),
            ErgonRules.NewAct(ActE65, "ergon2_etc_65", "은자 에르곤 · 어둠의 의지", "100x3 360 60x3 120x15", hold: true), // 2640
            ErgonRules.NewAct(ActE151, "ergon2_etc_151", "은자 에르곤 · 무력화", "200x2", true, true), // 400 loop (leaves at 7000)
            ErgonRules.NewAct(ActE152, "ergon2_etc_152", "은자 에르곤", "100x17 120x28", hold: true), // 5060
        };

        // stage 3 ErgonP2Var slots (VLen 64 -> 128, snapshot v123)
        public const int PMainKind = 64, // 0 none, 1 moon 0, 2 moon 1, 3 sun 0, 4 sun 1 (the running main; its judge is on while PJudgeOn)
            PMainTimer = 65, // T12 c:*_timer (tick)
            PMainStartSig = 66, // c:*_start = 1 written by the main (1..4 = which), consumed by T12
            PMainSuccess = 67, PMain0End = 68,
            PMainVulnUntil = 69, // E151 APPENDAGE damage reduce -40 until (tick)
            PFailPunish = 70, // main_fail_punishing
            PJudgeOn = 71,
            PHurt = 72, // ..79: tick of the last monster-team hit on player id & 7 (atk0_aura Destroy)
            PMainStarts = 80, PMainWins = 81, PMainFails = 82, PMainPick = 83, PAbsorbs = 84, PMoonFoxHits = 85, PAuras = 86;

        public const int MainMoon0 = 1, MainMoon1 = 2, MainSun0 = 3, MainSun1 = 4;
        public const int Moon0TotalMs = 60000, GroggyMs = 7000, FailHitBonus = 2000;
        public const float MainTakenRate = 1.4f; // E151 APPENDAGE DAMAGE REDUCE PERCENT RATE -40 read as taken +40 % (the phase-2 Neutralize reading)
        public const int CastMoon0 = 20, CastGroggy2 = 21; // ErgonCastName ids (client ErgonPresenter.Mains.cs text)
        public static readonly int[] MapX = { 116, 237, 358, 479, 600, 721, 842, 963, 1084, 1205, 1430 }; // .mob c:map_x_0 .. 10
        public static readonly int[] MapY = { 149, 184, 219, 254, 289, 324, 359, 394, 429, 464, 499 }; // .mob c:map_y_0 .. 10
    }

    public static partial class ErgonP2ObjRules
    {
        public const int MoonSphere = 52, MoonBall = 53, FoxGen = 54, MoonFox = 55, FoxPath = 56, MoonFloor = 57, SunFox = 58, SunAura = 59,
            Stamp = 60, MainFx = 61, CrossBoom = 62;
        public const float BonusMoonFox = 400, BonusFloor = 20, BonusStamp = 20, BonusAttack0 = 600;
        // ball / fox / floor timing (object BASE ANIs, p2/dump/objects-annotated.txt)
        public const int SphereLoopMs = 1500, SphereEndMs = 1700, SphereBallsMs = 1850, SphereGoneMs = 2040;
        public const int BallStartMs = 1500, BallSplitMs = 600, BallGoneMs = 1170, BallBigR = 75, BallSmallR = 50;
        public const int BallStart = 0, BallLoop = 1, BallSplit = 2, BallExp = 3, BallEnd = 4;
        public const int MoonFoxDashMs = 1680, FoxSpeed = 800, SunFoxReadyMs = 1110, SunFoxWaitMs = 1000, SunPathSpeed = 1800;
        public const int FloorLoopMs = 470, FloorEndMs = 5532, FloorGoneMs = 6462;
        public const int AuraLoopMs = 1050, StampMs = 1800, PathMarkMs = 100, PathMarks = 50, PathMarkLife = 2050, PathLimitMs = 5000;
        public const int DoorLeftX = -134, DoorRightX = 1680; // c:map_x_0 - 250 / c:map_x_10 + 250
        public const int CrossBoomShowMs = 1260; // the CrossBoom display row lives as long as ergon2_moonboom_back (21 frames, 1260 ms)
    }

    // MainFx clips (kind 61 P0) = [CREATE ANIMATION OBJECT] .anis of the mains (Tools/ImportErgonP2Art.py ergon2_<name>); LifeMs = the .ani
    //  length (Resources/Ergon/manifest_p2.json frame sums)
    public static class ErgonP2MainFx
    {
        public const int TailBody = 0, TailBack = 1, TailBottom = 2, SphereExp = 3, SunChange = 4, MoonChange = 5, Stamp01 = 6, Stamp33 = 7,
            MoonHowl = 8, SunHowl = 9, Neutralize = 10;
        public static readonly string[] Clip =
        {
            "ergon2_tailswingmoon_body", "ergon2_tailswingmoon_back", "ergon2_tailswingmoon_bottom", "ergon2_moonsphereexp_00",
            "ergon2_astralbodychangesun_00", "ergon2_astralbodychangemoon_04", "ergon2_stampbomb01moon_01", "ergon2_stampbomb01moon_33",
            "ergon2_moonattackhowlingloop_00", "ergon2_sunattackhowlingloop_00", "ergon2_neutralizeergon2p_00"
        };
        public static readonly bool[] Loop = { false, false, false, false, false, false, false, false, true, true, true };
        // the BASE ANI lengths (ImportErgonP2Art.py output); the two HOWLING loops live for the rest of E152 (f17 1700 .. 5060 = 3360 ms,
        //  PROJECT RULE: the act creates them with [ANIMATION ID] HOWLING and nothing deletes them before the action ends)
        //  E151's NeutralizeErgon2P_00 (loop) stays for the 7000 ms groggy (PROJECT RULE: nothing deletes it before the action ends)
        public static readonly float[] LifeMs = { 1810, 1510, 2250, 1200, 940, 1200, 1000, 1040, 3360, 3360, 7000 };
    }

    public partial class RaidSimulation
    {
        // ---------------- client / test hooks ----------------
        public int ErgonP2MainKind => ErgonP2Var[ErgonP2Rules.PMainKind];
        public bool ErgonP2Judging => ErgonP2Var[ErgonP2Rules.PJudgeOn] != 0;
        public float ErgonP2MainTakenRate => ErgonGiant ? 1f + ErgonGiantBonus : IsErgon && TickIndex < ErgonP2Var[ErgonP2Rules.PMainVulnUntil] ? ErgonP2Rules.MainTakenRate : 1f; // 2026-12-12 p2 giant: E22 APPENDAGE -c:bonus_damage_value % (ErgonGiantBonus)

        // the moon balls not yet End (T13's count; also the HUD's NUMBERSET-less moon 0 has none -- for tests / QA)
        public int ErgonP2BallsLeft
        {
            get
            {
                int n = 0;

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonP2ObjRules.MoonBall && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] != ErgonP2ObjRules.BallEnd)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        // the main pick of Proc T10 that is built (stage 3 moon main 0; 2026-12-12 stage 4 moon main 1 + sun mains 0 / 1, RaidSimulation.ErgonP2Mains2.cs)
        static bool ErgonP2MainBuilt(int slot) => slot == 0 || slot == 1 || slot == 26 || slot == 28;

        // PROJECT_DAWN_QA_ERGON_MAIN = slot[:seconds] in phase 2 (default off): 0 / 1 = the moon mains, 26 / 28 = the sun mains -> T10 picks it
        //  when its phase is current; seconds = the T10 flow time instead of 40 s (>= the 10 s middle). The phase-1 values 13 / 19 / 20 are
        //  ignored here (ErgonQaMainPick).
        int ErgonP2QaMain(int cur, int pick, out int mainMs)
        {
            mainMs = ErgonP2Rules.MainMs;

            if (!ErgonQaParse("PROJECT_DAWN_QA_ERGON_MAIN", out int slot, out int ms))
            {
                return pick;
            }

            if (ms >= ErgonP2Rules.MiddleMs)
            {
                mainMs = ms;
            }

            bool moon = slot == 0 || slot == 1, sun = slot == 26 || slot == 28;
            return cur == 0 && moon || cur == 1 && sun ? slot : pick;
        }

        // Proc T10 (UpdateErgonP2Proc): true = the main started (E133), false = skipped (not built)
        bool ErgonP2MainBegin(int slot)
        {
            if (!ErgonP2MainBuilt(slot))
            {
                return false;
            }

            var q = ErgonP2Var;
            q[ErgonP2Rules.PMainPick] = slot;
            q[ErgonP2Rules.PMainStarts]++;
            BeginErgonAct(ErgonP2Rules.ActE133, false);
            return true;
        }

        // DamagePlayer: a monster-team hit on a player (atk0_aura Destroy reads it)
        void ErgonP2PlayerHurt(PlayerState p)
        {
            if (IsErgon && ErgonPhase2)
            {
                ErgonP2Var[ErgonP2Rules.PHurt + (p.Id & 7)] = TickIndex;
                ErgonP2EnergyHit(p); // 2026-12-12 stage 4: 109123155 HitCheckObject (RaidSimulation.ErgonP2Mains2.cs)
            }
        }

        int ErgonPartyCount()
        {
            int n = 0;

            foreach (var p in Players)
            {
                if (!p.Departed)
                {
                    n++;
                }
            }

            return n;
        }

        // ---------------- Proc T12 / T13 / T32 (every tick from UpdateErgonP2Proc) ----------------
        void UpdateErgonP2Mains()
        {
            var q = ErgonP2Var;
            int sig = q[ErgonP2Rules.PMainStartSig];

            UpdateErgonP2Energy(); // 2026-12-12 stage 4: Proc T0 (RaidSimulation.ErgonP2Mains2.cs)

            if (sig != 0 && q[ErgonP2Rules.PPunishing] == 0)
            {
                // T12 (c:punishing == 0; stage 4 sets it from the energy, RaidSimulation.ErgonP2Mains2.cs)
                q[ErgonP2Rules.PMainStartSig] = 0;
                q[ErgonP2Rules.PMainTimer] = TickIndex;
                q[ErgonP2Rules.PMainDuring] = 1;
                q[ErgonP2Rules.PMainKind] = sig;
                q[ErgonP2Rules.PJudgeOn] = 1;
                int e = q[ErgonP2Rules.PCur] == 0 ? ErgonP2Rules.PEnergyMoon : ErgonP2Rules.PEnergySun;
                q[e] = Math.Max(q[e], 50);

                if (sig == ErgonP2Rules.MainMoon0)
                {
                    ErgonCastStart(ErgonP2Rules.CastMoon0, ErgonP2Rules.Moon0TotalMs); // B14 SCREEN GAUGE 1, 60000
                }

                ErgonP2Main2Start(sig); // B15 / B16 / B17 (RaidSimulation.ErgonP2Mains2.cs)

                Emit("ErgonP2Main", Boss.Position, sig, -1);
            }

            ErgonP2Main2Judge(); // T14 / T15 / T16 / T29 (RaidSimulation.ErgonP2Mains2.cs)

            if (q[ErgonP2Rules.PJudgeOn] != 0 && q[ErgonP2Rules.PPunishing] == 0 && q[ErgonP2Rules.PMainKind] == ErgonP2Rules.MainMoon0)
            {
                int elapsed = (int)((TickIndex - q[ErgonP2Rules.PMainTimer]) * 1000L / 60);

                if (elapsed > ErgonP2Rules.Moon0TotalMs)
                {
                    q[ErgonP2Rules.PJudgeOn] = 0;
                    q[ErgonP2Rules.PMainDuring] = 0;
                    q[ErgonP2Rules.PMain0End] = 1;
                    ErgonCastCancel();
                    BeginErgonAct(ErgonP2Rules.ActE152, false); // B18
                    return;
                }

                if (ErgonP2BallsLeft == 0)
                {
                    q[ErgonP2Rules.PJudgeOn] = 0;
                    q[ErgonP2Rules.PMainDuring] = 0;
                    q[ErgonP2Rules.PGiantStart] = TickIndex; // INIT_GIANT_TIMER + UPDATE_GIANT_TIME_START
                    q[ErgonP2Rules.PMainSuccess] = 1;
                    q[ErgonP2Rules.PMain0End] = 1;
                    ErgonCastCancel();
                    BeginErgonAct(ErgonP2Rules.ActE151, false); // B19
                    return;
                }
            }

            // QA only (default off): PROJECT_DAWN_QA_ERGON_P2SOLVE=1 -> every 4 s of the moon main 0 judge one ball in Loop is absorbed as if a
            //  sun aura had reached it (no player moved), so a real run reaches E151 without scripted input
            if (q[ErgonP2Rules.PJudgeOn] != 0 && q[ErgonP2Rules.PMainKind] == ErgonP2Rules.MainMoon0 && (TickIndex - q[ErgonP2Rules.PMainTimer]) % 240 == 239
                && ErgonQaEnv("PROJECT_DAWN_QA_ERGON_P2SOLVE") == "1")
            {
                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonP2ObjRules.MoonBall && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == ErgonP2ObjRules.BallLoop)
                    {
                        ErgonP2BallAbsorbed(i, i * ErgonObjRules.Stride, ErgonObjX(i), ErgonObjY(i));
                        break;
                    }
                }
            }

            // T32 CHECK TIME EX 500: a success the boss did not take yet
            if (q[ErgonP2Rules.PMainSuccess] == 1 && ErgonAiVar[ErgonRules.VAct] != ErgonP2Rules.ActE151 && TickIndex % 30 == 0)
            {
                BeginErgonAct(ErgonP2Rules.ActE151, false);
            }
        }

        // 109123157 PassiveCleaner (E151 / E152 ON SET): the main / middle objects and the WARNING / FOX_WARNING animation ids
        void ErgonP2CleanMains()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int k = ErgonObjKind(i);

                if (k >= ErgonP2ObjRules.MoonSphere && k <= ErgonP2ObjRules.CrossBoom && k != ErgonP2ObjRules.MainFx
                    || k == ErgonP2ObjRules.WarnBox || k == ErgonP2ObjRules.WarnArc || k == ErgonObjRules.Warn || k == ErgonObjRules.WarnRing)
                {
                    ErgonKill(i);
                }
            }

            ErgonP2CleanMains2(); // the stage-4 kinds (RaidSimulation.ErgonP2Mains2.cs)
        }

        // ---------------- acts ----------------
        // ON SET ACTION + frame 0 (ErgonP2ActEnter, the MainActs ids)
        void ErgonP2MainEnter(int id)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var s = ErgonBossPx;

            switch (id)
            {
                case ErgonP2Rules.ActE133:
                    return;
                case ErgonP2Rules.ActA0:
                {
                    // ON SET: boss x <= mapCenterX -> 109119101 MAP (940, 300), else (630, 300); f0 INTERPOLATION MOVE speed 1300 UNIFORM
                    float tx = s.x <= ErgonP2Rules.MapCenterX ? 940 : 630;
                    v[ErgonRules.VFacing] = tx >= s.x ? 1 : -1;
                    ErgonMoveSpeed(new Vector2(tx, 300), 1300, ErgonRules.Get(id).TotalMs);
                    q[ErgonP2Rules.PMain0End] = 0;
                    q[ErgonP2Rules.PMainSuccess] = 0;
                    Emit("ErgonNotice", Boss.Position, 205, -1); // NOTICE <7::Ergon_Phase_2_Extreme_Voice_5>
                    return;
                }
                case ErgonP2Rules.ActE47:
                    ErgonMoveTo(ErgonRules.Get(id), 0, 3, ErRel(200, 0), 0); // f0 OFFSET (200, 0, 250) (z not simulated)
                    return;
                case ErgonP2Rules.ActE49:
                {
                    // ON SET 109119104 (moon sphere) at (100, 0, 450); its Basic makes 109119108 (the fox generator)
                    var at = ErRel(100, 0);
                    ErgonKillKind(ErgonP2ObjRules.FoxGen);
                    ErgonSpawn(ErgonP2ObjRules.MoonSphere, at.x, at.y, ErDir, 450);
                    ErgonSpawn(ErgonP2ObjRules.FoxGen, at.x, at.y, ErDir);
                    return;
                }
                case ErgonP2Rules.ActE50:
                    ErgonP2FoxCustom(1); // ON SET 109119108 -> custom 1
                    return;
                case ErgonP2Rules.ActE52:
                    ErgonP2WarnBox(s.x, s.y - 75, 2000, 100, 0, 1160, 200, false); // f0 BOX PARENT (0, -75) 2000 x 100 TIME 1160 POST 200
                    return;
                case ErgonP2Rules.ActE56:
                case ErgonP2Rules.ActE58:
                {
                    // ON SET 109119144 at the far side: x < mapCenterX -> rr(map_x_8, map_x_9) else rr(map_x_1, map_x_2), y rr(map_y_6, map_y_8)
                    //  T1 f0 SET DIRECTION TO CHECKUP + INTERPOLATION MOVE TARGET [FRAME] 1 6 PARABOLA (z not simulated)
                    float tx = s.x < ErgonP2Rules.MapCenterX ? ErRr(1084, 1205) : ErRr(237, 358), ty = ErRr(359, 429);

                    if (Math.Abs(tx - s.x) > .5f)
                    {
                        v[ErgonRules.VFacing] = tx > s.x ? 1 : -1;
                    }

                    ErgonMoveTo(ErgonRules.Get(id), 1, 6, new Vector2(tx, ty), 0);

                    if (id == ErgonP2Rules.ActE56)
                    {
                        ErgonP2FoxCustom(2);
                    }

                    return;
                }
                case ErgonP2Rules.ActE57:
                case ErgonP2Rules.ActE59:
                    ErgonP2CrossWarnings(id == ErgonP2Rules.ActE57);
                    return;
                case ErgonP2Rules.ActE60:
                case ErgonP2Rules.ActE63:
                {
                    // f0 109119107 GET TARGET DISTANCE HIGH: x > mapCenterX -> 109119108 custom 7, else custom 4
                    int b = ErgonP2Ball(true);

                    if (b >= 0)
                    {
                        ErgonP2FoxCustom(ErgonObjX(b) > ErgonP2Rules.MapCenterX ? 7 : 4);
                    }

                    return;
                }
                case ErgonP2Rules.ActE61:
                case ErgonP2Rules.ActE64:
                {
                    // f0 nearest 109119107: SET DIRECTION TO CHECKUP, MOVE f0 .. f1 OFFSET (50, -20) ACCEL USE MY DIRECTION BASE; 109122700 at
                    //  POS -100 (dir -1) / 100 (dir 1)
                    int b = ErgonP2Ball(false);

                    if (b >= 0)
                    {
                        float bx = ErgonObjX(b), by = ErgonObjY(b);

                        if (Math.Abs(bx - s.x) > .5f)
                        {
                            v[ErgonRules.VFacing] = bx > s.x ? 1 : -1;
                        }

                        ErgonMoveTo(ErgonRules.Get(id), 0, 1, new Vector2(bx + 50 * ErDir, by - 20), 1);
                    }

                    var at = ErRel(ErDir < 0 ? -100 : 100, 0);
                    ErgonSpawn(ErgonP2ObjRules.Stamp, at.x, at.y, ErDir);
                    return;
                }
                case ErgonP2Rules.ActE151:
                    q[ErgonP2Rules.PMainWins]++;
                    q[ErgonP2Rules.PMainVulnUntil] = TickIndex + ErgonMsTicks(ErgonP2Rules.GroggyMs); // APPENDAGE 15000, DELETE APPENDAGE at 7000
                    ErgonCastStart(ErgonP2Rules.CastGroggy2, ErgonP2Rules.GroggyMs);
                    ErgonP2CleanMains();
                    ErgonP2MainFxAt(ErgonP2MainFx.Neutralize, s.x, s.y, 0, 1f); // [CREATE ANIMATION OBJECT] NeutralizeErgon2P_00
                    ErgonP2EnergyAdd(-50);
                    ErgonP2Main2Success(); // 109122716 / 109123103 -> End (RaidSimulation.ErgonP2Mains2.cs)
                    return;
                case ErgonP2Rules.ActE152:
                    q[ErgonP2Rules.PMainFails]++;
                    q[ErgonP2Rules.PFailPunish] = 1;
                    ErgonCastCancel();
                    ErgonP2CleanMains();
                    Emit("ErgonNotice", Boss.Position, 201, -1); // NOTICE <7::Ergon_Phase_2_Energy_End_1>
                    ErgonP2Main2Fail(); // PunishingWait + 109122716 -> Exp (RaidSimulation.ErgonP2Mains2.cs)
                    return;
                default:
                    ErgonP2Main2Enter(id); // 2026-12-12 stage 4 (RaidSimulation.ErgonP2Mains2.cs)
                    return;
            }

        }

        void ErgonP2EnergyAdd(int d)
        {
            var q = ErgonP2Var;
            int e = q[ErgonP2Rules.PCur] == 0 ? ErgonP2Rules.PEnergyMoon : ErgonP2Rules.PEnergySun;
            q[e] = Math.Max(0, Math.Min(100, q[e] + d)); // Proc T1 clamps [0, total 100]
        }

        // [INTERPOLATION MOVE TARGET] [SPEED] n UNIFORM: from now at n px/s (at most maxMs)
        void ErgonMoveSpeed(Vector2 toPx, float speed, double maxMs)
        {
            var v = ErgonAiVar;
            var from = ErgonBossPx;
            var g = ErgonRoomGeo;
            float tx = Math.Max(g.MinX, Math.Min(g.MaxX, toPx.x)), ty = Math.Max(g.MinY, Math.Min(g.MaxY, toPx.y));
            double dist = Math.Sqrt((tx - from.x) * (tx - from.x) + (ty - from.y) * (ty - from.y));
            double ms = Math.Max(1, dist / speed * 1000.0);
            double e = ErgonActMs;
            double u = Math.Min(1, maxMs / ms); // cut by the action's end (STOP WHEN ACTION CHANGE)
            v[ErgonRules.VMoveOn] = 1;
            v[ErgonRules.VMoveA] = (int)e;
            v[ErgonRules.VMoveB] = (int)(e + Math.Min(ms, maxMs));
            v[ErgonRules.VFromX] = (int)Math.Round(from.x * 16);
            v[ErgonRules.VFromY] = (int)Math.Round(from.y * 16);
            v[ErgonRules.VToX] = (int)Math.Round((from.x + (tx - from.x) * u) * 16);
            v[ErgonRules.VToY] = (int)Math.Round((from.y + (ty - from.y) * u) * 16);
            v[ErgonRules.VMoveType] = 0;
        }

        // the 109119107 rows not in End: farthest / nearest from the boss (engine distance); -1 = none
        int ErgonP2Ball(bool farthest)
        {
            var s = ErgonBossPx;
            int best = -1, bd = farthest ? -1 : int.MaxValue;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) != ErgonP2ObjRules.MoonBall || ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == ErgonP2ObjRules.BallEnd)
                {
                    continue;
                }

                int d = ErgonEngineDistance(ErgonObjX(i) - s.x, ErgonObjY(i) - s.y);

                if (farthest ? d > bd : d < bd)
                {
                    bd = d;
                    best = i;
                }
            }

            return best;
        }

        // true = the action chained / ended inside
        bool ErgonP2MainStep(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var s = ErgonBossPx;

            switch (id)
            {
                case ErgonP2Rules.ActE133:
                    // ON SET SET ATTACK ACTION (main_pattern_value): the pick Proc T10 made
                    int pick = q[ErgonP2Rules.PMainPick];
                    ErgonChain(pick == 0 ? ErgonP2Rules.ActA0 : pick == 1 ? ErgonP2Rules.ActA1 : pick == 26 ? ErgonP2Rules.ActA26 : pick == 28 ? ErgonP2Rules.ActA28 : -1);
                    return true;
                case ErgonP2Rules.ActA0:
                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE47);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE47:
                    if (ErFrame(d, 5, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // f5 SET DIRECTION REVERSE
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE48);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE48:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE49);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE49:
                    if (pe < 3000 && e >= 3000)
                    {
                        q[ErgonP2Rules.PMainStartSig] = ErgonP2Rules.MainMoon0; // c:moon_main_pattern_0_start = 1 (109119102 destroyed)
                        ErgonChain(ErgonP2Rules.ActE50);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE50:
                    if (pe < 2500 && e >= 2500)
                    {
                        // 109122701 slash_targetdummy on a random player (follows it 800 ms)
                        var p = ErgonRandomPlayer();
                        v[ErgonRules.VE] = p != null ? p.Id + 1 : 0;
                        var at = p != null ? ErgonPx(p.Position) : s;
                        v[ErgonRules.VC] = (int)at.x;
                        v[ErgonRules.VD] = (int)at.y;
                    }

                    if (pe < 3000 && e >= 3000)
                    {
                        ErgonChain(q[ErgonP2Rules.PMain0End] == 0 ? ErgonP2Rules.ActE51 : ErgonP2Rules.ActE151);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE51:
                    if (ErFrame(d, 1, e, pe))
                    {
                        // f1 .. f5 PARABOLA to 109122701 OFFSET (0, -20, 300): the dummy still follows its player (800 ms from E50 2500)
                        var at = new Vector2(v[ErgonRules.VC], v[ErgonRules.VD]);

                        foreach (var p in Players)
                        {
                            if (p.Id + 1 == v[ErgonRules.VE] && ErgonCanHit(p))
                            {
                                at = ErgonPx(p.Position);
                            }
                        }

                        v[ErgonRules.VF] = Math.Sign(at.x - s.x); // 109122702 at (2500, 0, 0) of the dummy = the dash's direction
                        ErgonMoveTo(d, 1, 5, new Vector2(at.x, at.y - 20), 0);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        if (v[ErgonRules.VF] != 0)
                        {
                            v[ErgonRules.VFacing] = v[ErgonRules.VF];
                        }

                        ErgonChain(ErgonP2Rules.ActE52);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE52:
                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonP2WarnBox(s.x, s.y + 75, 2000, 100, 0, 1000, 200, false); // f2 BOX PARENT (0, 75) 2000 x 100 TIME 1000 POST 200
                    }

                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonP2Slash(-40, -55, -1, .6f); // ARG 1: MoveDummy (no hit)
                        ErgonP2Slash(0, -75, 100, 1f);
                        ErgonP2Slash(-40, -95, -1, .6f);
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE53);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE53:
                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonP2Slash(0, 75, 100, 1f); // ARG `0 100`
                        ErgonP2Slash(-40, 95, -1, .6f);
                        ErgonP2Slash(-40, 55, -1, .6f);
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE54);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE54:
                    if (ErFrame(d, 3, e, pe))
                    {
                        float dx = s.x < ErgonP2Rules.MapCenterX ? 400 : -400; // f3 .. f4 toward the map centre x +-400, USE ZPOS ZERO
                        ErgonMoveTo(d, 3, 4, new Vector2(s.x + dx, s.y), 0);
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE56);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE56:
                case ErgonP2Rules.ActE58:
                    if (ErFrame(d, 7, e, pe))
                    {
                        ErgonChain(id == ErgonP2Rules.ActE56 ? ErgonP2Rules.ActE57 : ErgonP2Rules.ActE59);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE57:
                case ErgonP2Rules.ActE59:
                {
                    bool first = id == ErgonP2Rules.ActE57;

                    if (pe < 2740 && e >= 2740)
                    {
                        if (first)
                        {
                            ErgonP2FoxCustom(2); // T9 CHECK TIME EX 2740 109119108 -> custom 2
                        }

                        ErgonP2CrossHits(first, 0);
                        ErgonSpawn(ErgonP2ObjRules.CrossBoom, s.x, s.y, ErDir, first ? 57 : 59, 0);
                    }

                    if (pe < 3840 && e >= 3840)
                    {
                        ErgonP2CrossHits(first, 1);
                        ErgonSpawn(ErgonP2ObjRules.CrossBoom, s.x, s.y, ErDir, first ? 57 : 59, 1);
                    }

                    if (ErFrame(d, 28, e, pe) || ErFrame(d, 40, e, pe))
                    {
                        // TailSwingMoon_Body (TARGET 0, 1, 0) / _Back (0, -1, 0) / _Bottom (BOTTOM) SCALE PERCENT 80
                        ErgonP2MainFxAt(ErgonP2MainFx.TailBody, s.x, s.y + 1, 0, .8f);
                        ErgonP2MainFxAt(ErgonP2MainFx.TailBack, s.x, s.y - 1, 0, .8f);
                        ErgonP2MainFxAt(ErgonP2MainFx.TailBottom, s.x, s.y, 0, .8f);
                    }

                    if (ErFrame(d, 46, e, pe))
                    {
                        ErgonChain(first ? ErgonP2Rules.ActE58 : ErgonP2Rules.ActE60);
                        return true;
                    }

                    return false;
                }
                case ErgonP2Rules.ActE60:
                case ErgonP2Rules.ActE63:
                    if (ErFrame(d, 1, e, pe))
                    {
                        // T0 f1: GET TARGET DISTANCE HIGH, SET DIRECTION TO CHECKUP, f1 .. f6 OFFSET (-300, 0, 300) PARABOLA USE MY DIRECTION BASE
                        int b = ErgonP2Ball(true);

                        if (b >= 0)
                        {
                            float bx = ErgonObjX(b);

                            if (Math.Abs(bx - s.x) > .5f)
                            {
                                v[ErgonRules.VFacing] = bx > s.x ? 1 : -1;
                            }

                            ErgonMoveTo(d, 1, 6, new Vector2(bx - 300 * ErDir, ErgonObjY(b)), 0);
                        }
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        ErgonChain(id == ErgonP2Rules.ActE60 ? ErgonP2Rules.ActE61 : ErgonP2Rules.ActE64);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE61:
                case ErgonP2Rules.ActE64:
                    if (ErFrame(d, 4, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // f4 SET DIRECTION REVERSE
                    }

                    if (ErFrame(d, 5, e, pe))
                    {
                        ErgonChain(id == ErgonP2Rules.ActE61 ? ErgonP2Rules.ActE62 : ErgonP2Rules.ActE65);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE62:
                case ErgonP2Rules.ActE65:
                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonChain(id == ErgonP2Rules.ActE62 ? ErgonP2Rules.ActE63 : ErgonP2Rules.ActE50);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE151:
                    if (pe < ErgonP2Rules.GroggyMs && e >= ErgonP2Rules.GroggyMs)
                    {
                        q[ErgonP2Rules.PMainSuccess] = 0; // INIT_MAIN_SUCCESS, DELETE APPENDAGE, SET STAND ACTION, Proc T11 RESET + ON
                        q[ErgonP2Rules.PMainVulnUntil] = 0;
                        q[ErgonP2Rules.PMainKind] = 0;
                        q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B11;
                        EndErgonAct();
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE152:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonMoveTo(d, 1, 16, new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY), 0); // PARABOLA to 109119119, height 350
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        ErgonP2MainFxAt(q[ErgonP2Rules.PCur] == 0 ? ErgonP2MainFx.MoonHowl : ErgonP2MainFx.SunHowl, s.x, s.y, 0, 1f);
                    }

                    for (int f = 20; f <= 44; f += 4)
                    {
                        if (ErFrame(d, f, e, pe))
                        {
                            foreach (var p in Players)
                            {
                                if (ErgonCanHit(p))
                                {
                                    DragonHit(p, ErgonP2Rules.FailHitBonus, "ErgonP2Fail", id); // FRAME SET APPEND HIT, PATTERN_FAIL
                                }
                            }
                        }
                    }

                    if (e >= d.Start[17] && TickIndex % 6 == 0)
                    {
                        // T10 CHECK TIME EX 100 (from f17): every 109123103 not in EndExp -> custom 5 (RaidSimulation.ErgonP2Mains2.cs)
                        ErgonP2BallsTo(ErgonP2ObjRules.M1Ball, ErgonP2ObjRules.M1EndExp, ErgonP2ObjRules.M1EndExp, false);
                    }

                    if (ErFrame(d, 44, e, pe))
                    {
                        q[ErgonP2Rules.PFailPunish] = 0;
                        q[ErgonP2Rules.PHitWait] = 0; // 109123155 PunishingWait ends with E152 f44
                    }

                    if (e >= d.TotalMs)
                    {
                        q[ErgonP2Rules.PMainKind] = 0;
                        q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B11; // end: Proc T11 RESET + ON
                        EndErgonAct();
                        return true;
                    }

                    return false;
            }

            return ErgonP2Main2Step(id, d, e, pe); // 2026-12-12 stage 4 (RaidSimulation.ErgonP2Mains2.cs)
        }

        public static bool ErgonP2IsMainAct(int id)
        {
            if (ErgonP2IsMain2Act(id))
            {
                return true;
            }

            foreach (var a in ErgonP2Rules.MainActs)
            {
                if (a.Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        // E57 / E59 f0 warnings (all PARENT (0, 0), FOA_RED, DESTROY WHEN ACTION CHANGE): CIRCLE 700 TIME 3840 POST 200, ARC RINGs
        //  (outer, 90 / inner) without POST, RING 4000 / 1900 TIME 3840
        void ErgonP2CrossWarnings(bool first)
        {
            var s = ErgonBossPx;
            ErgonWarn(s.x, s.y, 700, 3840, 200, true, false);
            float[] outer = { 1100, 1500, 1900 }, inner = { 700, 1100, 1500 };

            for (int b = 0; b < 3; b++)
            {
                bool horizontalFirst = (b % 2 == 0) == first; // E57: bands 0 / 2 burst at 2740 on 0 / 180, band 1 on 90 / 270
                float tH = horizontalFirst ? 2740 : 3840, tV = horizontalFirst ? 3840 : 2740;
                ErgonP2WarnArc(s.x, s.y, outer[b], 90, inner[b], tH, 0, 0, false);
                ErgonP2WarnArc(s.x, s.y, outer[b], 90, inner[b], tH, 0, 180, false);
                ErgonP2WarnArc(s.x, s.y, outer[b], 90, inner[b], tV, 0, 90, false);
                ErgonP2WarnArc(s.x, s.y, outer[b], 90, inner[b], tV, 0, -90, false);
            }

            int r = ErgonSpawn(ErgonObjRules.WarnRing, s.x, s.y, ErDir, 4000, 1900, 3840, 0);

            if (r >= 0)
            {
                ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Flags] = ErgonObjRules.FlagActionBound;
            }
        }

        // E57 / E59 B10 APPEND HIT AT DAMAGER POS (ATTACK_0 600): CHECK TIME EX 2740 / 3840 REPEAT 1, ZPOS < 170, CHECK ANGLE c 90 0.29
        //  phase 0 = 2740, 1 = 3840. E57 2740: 350-550 @0/180, 550-750 @90/270, 750-950 @0/180; 3840: the other angles + D < 350 + D > 950.
        void ErgonP2CrossHits(bool first, int phase)
        {
            var s = ErgonBossPx;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 170)
                {
                    continue;
                }

                var pp = ErgonPx(p.Position);
                int dist = ErgonEngineDistance(pp.x - s.x, pp.y - s.y);
                float ang = ErgonEngineAngle(pp.x - s.x, pp.y - s.y);
                bool hit;

                if (dist < 350 || dist > 950)
                {
                    hit = phase == 1;
                }
                else
                {
                    int band = dist < 550 ? 0 : dist < 750 ? 1 : 2;
                    bool horizontal = ErgonAngleIn(ang, 0, 90) || ErgonAngleIn(ang, 180, 90);
                    bool horizontalFirst = (band % 2 == 0) == first;
                    hit = horizontal == horizontalFirst ? phase == 0 : phase == 1;

                    if (dist == 350 || dist == 550 && band == 1 || dist == 750 && band == 2 || dist == 950)
                    {
                        hit = false; // the strict < / > band edges of the data
                    }
                }

                if (hit)
                {
                    DragonHit(p, ErgonP2ObjRules.BonusAttack0, "ErgonP2Body", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        void ErgonP2MainFxAt(int clip, float x, float y, float z, float scale)
        {
            ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, ErDir, clip, scale, z, ErgonP2MainFx.LifeMs[clip]);
        }

        // 109119108 SET CUSTOM ACTION n (PROJECT RULE: a repeated custom restarts it)
        void ErgonP2FoxCustom(int custom)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP2ObjRules.FoxGen)
                {
                    int b = i * ErgonObjRules.Stride;
                    ErgonObj[b + ErgonObjRules.Cur] = custom;
                    ErgonObj[b + ErgonObjRules.Born] = TickIndex;
                }
            }
        }

        // ---------------- objects (kinds 52-62) ----------------
        // atk_0_foxgenerator Attack_k (custom k + 1): term, moon doors, sun doors (-1 = none) for n = 1..5 (sec-C2 §5-4 table)
        static readonly int[] FoxTerm = { 0, 700, 300, 300, 150, 150, 150, 150 };
        static readonly int[,] FoxMoon =
        {
            { -1, -1, -1, -1, -1 }, { 13, 15, 17, -1, -1 }, { -1, 14, -1, 19, -1 }, { 1, -1, 7, -1, -1 }, { 1, 9, 5, 7, 3 }, { 1, 13, 5, 17, 9 },
            { -1, -1, -1, -1, -1 }, { 11, 19, 15, 17, 13 }
        };
        static readonly int[,] FoxSun =
        {
            { -1, -1, -1, -1, -1 }, { -1, -1, -1, 5, -1 }, { 1, -1, 17, -1, -1 }, { -1, 14, -1, 19, -1 }, { -1, -1, -1, -1, -1 },
            { -1, -1, -1, -1, -1 }, { 11, 3, 15, 7, 19 }, { -1, -1, -1, -1, -1 }
        };

        static float DoorX(int door) => door < 10 ? ErgonP2ObjRules.DoorLeftX : ErgonP2ObjRules.DoorRightX;

        static float DoorY(int door) => ErgonP2Rules.MapY[door % 10];

        bool ErgonP2MainObjStep(int i, int k, double ms, double pms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;

            switch (k)
            {
                case ErgonP2ObjRules.MoonSphere:
                    if (pms < ErgonP2ObjRules.SphereEndMs && ms >= ErgonP2ObjRules.SphereEndMs)
                    {
                        Emit("ErgonP2Snd", ErgonAt(x, y), 1, -1); // End ON SET MoonSphereExp + R_ERGON_2ND_MOON_SPHERE_EXP
                        ErgonP2MainFxAt(ErgonP2MainFx.SphereExp, x, y, ErgonObjP(i, 0), 1f);
                    }

                    if (pms < ErgonP2ObjRules.SphereBallsMs && ms >= ErgonP2ObjRules.SphereBallsMs)
                    {
                        // End f1: 109119107 scale 2 ARG 0 -- solo 2, party 4 (partyMemberCount() == 1)
                        int[,] at = ErgonPartyCount() <= 1
                            ? new[,] { { 358, 394 }, { 1205, 219 } }
                            : new[,] { { 358, 184 }, { 963, 219 }, { 479, 464 }, { 1205, 429 } };

                        for (int n = 0; n < at.GetLength(0); n++)
                        {
                            ErgonSpawn(ErgonP2ObjRules.MoonBall, at[n, 0], at[n, 1], 1, 0, 0, at[n, 0], at[n, 1]);
                        }
                    }

                    if (ms >= ErgonP2ObjRules.SphereGoneMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
                case ErgonP2ObjRules.MoonBall:
                    ErgonP2BallStep(i, b, ms, x, y);
                    return true;
                case ErgonP2ObjRules.FoxGen:
                {
                    int c = ErgonObj[b + ErgonObjRules.Cur];

                    if (c <= 0 || c >= FoxTerm.Length)
                    {
                        return true;
                    }

                    for (int n = 1; n <= 5; n++)
                    {
                        double at = FoxTerm[c] * n;

                        if (!(pms < at && ms >= at))
                        {
                            continue;
                        }

                        int moon = FoxMoon[c, n - 1], sun = FoxSun[c, n - 1];

                        if (moon >= 0)
                        {
                            ErgonP2MakeMoonFox(DoorX(moon), DoorY(moon), ErRr(-50, 50));
                        }

                        if (sun >= 0)
                        {
                            ErgonP2MakeSunFox(sun);
                        }
                    }

                    if (ms >= FoxTerm[c] * 5)
                    {
                        ErgonObj[b + ErgonObjRules.Cur] = 0; // back to Wait
                    }

                    return true;
                }
                case ErgonP2ObjRules.MoonFox:
                    ErgonP2MoonFoxStep(i, b, ms, pms);
                    return true;
                case ErgonP2ObjRules.FoxPath:
                {
                    float speed = ErgonObjP(i, 0), tx = ErgonObjP(i, 2), ty = ErgonObjP(i, 3);
                    double arrive = Math.Min(ErgonP2ObjRules.PathLimitMs, Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y)) / Math.Max(1, speed) * 1000);

                    if (ms >= arrive + ErgonP2ObjRules.PathMarkLife)
                    {
                        ErgonKill(i);
                    }

                    return true;
                }
                case ErgonP2ObjRules.MoonFloor:
                {
                    // FloorLoop f0 .. f79: D < 100, LAST ATTACKSUCCESSES RESET every 1000 ms
                    if (ms >= ErgonP2ObjRules.FloorLoopMs && ms < ErgonP2ObjRules.FloorEndMs - 62)
                    {
                        int window = (int)((ms - ErgonP2ObjRules.FloorLoopMs) / 1000);

                        if (ErgonObj[b + ErgonObjRules.Cnt] != window + 1)
                        {
                            ErgonObj[b + ErgonObjRules.Cnt] = window + 1;
                            ErgonObj[b + ErgonObjRules.Hit] = 0;
                        }

                        foreach (var p in Players)
                        {
                            if (!ErgonCanHit(p))
                            {
                                continue;
                            }

                            var q = ErgonPx(p.Position);

                            if (ErgonEngineDistance(q.x - x, q.y - y) < 100)
                            {
                                ErgonObjHit(i, p, ErgonP2ObjRules.BonusFloor, "ErgonP2Floor");
                            }
                        }
                    }

                    if (ms >= ErgonP2ObjRules.FloorGoneMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
                }
                case ErgonP2ObjRules.SunFox:
                    ErgonP2SunFoxStep(i, b, ms, pms);
                    return true;
                case ErgonP2ObjRules.SunAura:
                    ErgonP2AuraStep(i, b, ms, pms);
                    return true;
                case ErgonP2ObjRules.Stamp:
                    if (pms < ErgonP2ObjRules.StampMs && ms >= ErgonP2ObjRules.StampMs)
                    {
                        // 1800 REPEAT 1: D < 450 (no height test), StampBomb01Moon_01 (BOTTOM, 150 %) + _33 (150 %)
                        foreach (var p in Players)
                        {
                            if (!ErgonCanHit(p))
                            {
                                continue;
                            }

                            var q = ErgonPx(p.Position);

                            if (ErgonEngineDistance(q.x - x, q.y - y) < 450)
                            {
                                ErgonObjHit(i, p, ErgonP2ObjRules.BonusStamp, "ErgonP2Stamp");
                            }
                        }

                        ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, ErgonObjDir(i), ErgonP2MainFx.Stamp01, 1.5f, 0, ErgonP2MainFx.LifeMs[ErgonP2MainFx.Stamp01]);
                        ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, ErgonObjDir(i), ErgonP2MainFx.Stamp33, 1.5f, 0, ErgonP2MainFx.LifeMs[ErgonP2MainFx.Stamp33]);
                        ErgonKill(i);
                    }

                    return true;
                case ErgonP2ObjRules.MainFx:
                    if (ms >= ErgonObjP(i, 3))
                    {
                        ErgonKill(i);
                    }

                    return true;
                case ErgonP2ObjRules.CrossBoom:
                    if (ms >= ErgonP2ObjRules.CrossBoomShowMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
            }

            return false;
        }

        void ErgonP2BallStep(int i, int b, double ms, float x, float y)
        {
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = (TickIndex - ErgonObj[b + ErgonObjRules.Aux]) * 1000.0 / 60.0; // ms in the current state
            bool small = ErgonObjP(i, 0) >= 1;

            switch (st)
            {
                case ErgonP2ObjRules.BallStart:
                    if (ms >= ErgonP2ObjRules.BallStartMs)
                    {
                        ErgonP2BallState(b, ErgonP2ObjRules.BallLoop);
                    }

                    return;
                case ErgonP2ObjRules.BallSplit:
                {
                    // x +-rr(200, 250), y rr(-60, 60) over 600 ms from the big ball (P2 / P3 = origin, P4 / P5 = target)
                    float u = (float)Math.Min(1, sms / ErgonP2ObjRules.BallSplitMs);
                    float ox = ErgonObjP(i, 2), oy = ErgonObjP(i, 3), tx = ErgonObjP(i, 4), ty = ErgonObjP(i, 5);
                    ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round((ox + (tx - ox) * u) * 8);
                    ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round((oy + (ty - oy) * u) * 8);

                    if (u >= 1)
                    {
                        ErgonP2BallState(b, ErgonP2ObjRules.BallLoop);
                    }

                    return;
                }
                case ErgonP2ObjRules.BallExp:
                case ErgonP2ObjRules.BallEnd:
                    if (sms >= ErgonP2ObjRules.BallGoneMs)
                    {
                        ErgonKill(i); // f23 DESTROY
                    }

                    return;
            }

            // Loop T1 / T2: a player D < 75 (big) / 50 (small), ZPOS < 150, carrying a 109122710 in Start / Loop -> the aura is used (AuraEnd)
            float r = small ? ErgonP2ObjRules.BallSmallR : ErgonP2ObjRules.BallBigR;

            foreach (var p in Players)
            {
                if (p.Hp <= 0 || p.Departed || ErgonPz(p) >= 150)
                {
                    continue;
                }

                int aura = ErgonP2AuraOf(p.Id);

                if (aura < 0)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - x, q.y - y) >= r)
                {
                    continue;
                }

                ErgonP2AuraEnd(aura, p, x, y);
                ErgonP2BallAbsorbed(i, b, x, y);
                return;
            }
        }

        // a ball took a sun aura: small -> End, big -> Exp + two small balls (Split to +-rr(200, 250), rr(-60, 60))
        void ErgonP2BallAbsorbed(int i, int b, float x, float y)
        {
            ErgonP2Var[ErgonP2Rules.PAbsorbs]++;

            if (ErgonObjP(i, 0) >= 1)
            {
                ErgonP2BallState(b, ErgonP2ObjRules.BallEnd);
                Emit("ErgonP2Snd", ErgonAt(x, y), 2, -1); // End: ERGON_2ND_MOON_SPHERE_EXP (미확인 tag) -> the R_ one
                return;
            }

            ErgonP2BallState(b, ErgonP2ObjRules.BallExp);
            Emit("ErgonP2Snd", ErgonAt(x, y), 2, -1);

            for (int side = 1; side <= 2; side++)
            {
                float tx = x + (side == 1 ? -1 : 1) * ErRr(200, 250), ty = y + ErRr(-60, 60);
                int c = ErgonSpawn(ErgonP2ObjRules.MoonBall, x, y, 1, 1, side, x, y, tx, ty);

                if (c >= 0)
                {
                    ErgonP2BallState(c * ErgonObjRules.Stride, ErgonP2ObjRules.BallSplit);
                }
            }
        }

        void ErgonP2BallState(int b, int st)
        {
            ErgonObj[b + ErgonObjRules.Cur] = st;
            ErgonObj[b + ErgonObjRules.Aux] = TickIndex;
        }

        // the 109122710 row on player id (Start / Loop), -1 = none
        int ErgonP2AuraOf(int id)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP2ObjRules.SunAura && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] == id)
                {
                    return i;
                }
            }

            return -1;
        }

        // AuraEnd: SUPER DAMAGE PUSH 1000 for 150 ms away from the ball, AstralBodyChangeSun_00 (z 50), R_ERGON_2ND_MOON_SPHERE_EXP_S
        void ErgonP2AuraEnd(int aura, PlayerState p, float bx, float by)
        {
            var q = ErgonPx(p.Position);
            float dx = q.x - bx, dy = q.y - by, len = (float)Math.Sqrt(dx * dx + dy * dy);

            if (len < .5f)
            {
                dx = 1;
                dy = 0;
                len = 1;
            }

            var to = ErgonAt(q.x + dx / len * 150, q.y + dy / len * 150);
            p.Position = ArenaMoveFor(p, p.Position, to);
            ErgonP2MainFxAt(ErgonP2MainFx.SunChange, q.x, q.y, 50, 1f);
            Emit("ErgonP2Snd", p.Position, 3, p.Id);
            ErgonKill(aura);
        }

        void ErgonP2MakeMoonFox(float doorX, float doorY, int yPos)
        {
            // basic: X >= mapCenterX -> TELEPORT map_x_10 LEFT, else map_x_0 RIGHT
            bool right = doorX >= ErgonP2Rules.MapCenterX;
            float x = right ? ErgonP2Rules.MapX[10] : ErgonP2Rules.MapX[0], tx = right ? ErgonP2Rules.MapX[0] : ErgonP2Rules.MapX[10];
            int dir = right ? -1 : 1;
            int f = ErgonSpawn(ErgonP2ObjRules.MoonFox, x, doorY, dir, yPos, x, doorY, tx, doorY + yPos);

            if (f >= 0)
            {
                ErgonSpawn(ErgonP2ObjRules.FoxPath, x, doorY, dir, ErgonP2ObjRules.FoxSpeed, 0, tx, doorY + yPos); // Incoming f0 109123120 purple
                Emit("ErgonP2Snd", ErgonAt(x, doorY), 4, -1); // R_ERGON_2ND_MOON_WOLF_APPEAR
            }
        }

        void ErgonP2MoonFoxStep(int i, int b, double ms, double pms)
        {
            if (ms < ErgonP2ObjRules.MoonFoxDashMs)
            {
                return;
            }

            if (pms < ErgonP2ObjRules.MoonFoxDashMs)
            {
                Emit("ErgonP2Snd", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 5, -1); // Dash R_ERGON_2ND_WOLF_RUN
            }

            float sx = ErgonObjP(i, 1), sy = ErgonObjP(i, 2), tx = ErgonObjP(i, 3), ty = ErgonObjP(i, 4);
            float len = (float)Math.Sqrt((tx - sx) * (tx - sx) + (ty - sy) * (ty - sy));
            float u = (float)Math.Min(1, (ms - ErgonP2ObjRules.MoonFoxDashMs) * ErgonP2ObjRules.FoxSpeed / 1000.0 / Math.Max(1, len));
            float x = sx + (tx - sx) * u, y = sy + (ty - sy) * u;
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(x * 8);
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(y * 8);

            // T1 LIMIT 1: a damageable player D < 100, ZPOS < 10 -> APPEND HIT (attack.atk 400) + SHAKING + 109123107 + destroy
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 10)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - x, q.y - y) < 100)
                {
                    ErgonObjHit(i, p, ErgonP2ObjRules.BonusMoonFox, "ErgonP2MoonFox");
                    ErgonP2Var[ErgonP2Rules.PMoonFoxHits]++;
                    ErgonSpawn(ErgonP2ObjRules.MoonFloor, x, y, ErgonObjDir(i));
                    ErgonP2MainFxAt(ErgonP2MainFx.MoonChange, x, y, 0, 1f);
                    Emit("ErgonP2Snd", ErgonAt(x, y), 6, -1);
                    ErgonKill(i);
                    return;
                }
            }

            if (u >= 1)
            {
                ErgonP2MainFxAt(ErgonP2MainFx.MoonChange, x, y, 0, 1f); // arrival: R_ERGON_2ND_MOON_WOLF_DISAPPEAR + AstralBodyChangeMoon_04
                Emit("ErgonP2Snd", ErgonAt(x, y), 6, -1);
                ErgonKill(i);
            }
        }

        // 109119109 MakeSunFox: o:rand_value = the opposite door of the same row +-1 (the end rows only inward) -> 109119111 ARG rand_value
        void ErgonP2MakeSunFox(int door)
        {
            int row = door % 10, side = door / 10;
            int r = row == 0 ? row + ErRr(0, 1) : row == 9 ? row + ErRr(-1, 0) : row + ErRr(-1, 1);
            int target = (1 - side) * 10 + r;
            float x = DoorX(door), y = DoorY(door);
            int f = ErgonSpawn(ErgonP2ObjRules.SunFox, x, y, side == 0 ? 1 : -1, target, x, y);

            if (f >= 0)
            {
                Emit("ErgonP2Snd", ErgonAt(x, y), 7, -1); // Incoming R_ERGON_2ND_SUN_WOLF_APPEAR
            }
        }

        void ErgonP2SunFoxStep(int i, int b, double ms, double pms)
        {
            int target = (int)Math.Round(ErgonObjP(i, 0));
            float sx = ErgonObjP(i, 1), sy = ErgonObjP(i, 2), tx = DoorX(target), ty = DoorY(target);

            if (pms < ErgonP2ObjRules.SunFoxReadyMs && ms >= ErgonP2ObjRules.SunFoxReadyMs)
            {
                ErgonSpawn(ErgonP2ObjRules.FoxPath, sx, sy, ErgonObjDir(i), ErgonP2ObjRules.SunPathSpeed, 1, tx, ty); // MoveReady 109119195 yellow
            }

            double go = ErgonP2ObjRules.SunFoxReadyMs + ErgonP2ObjRules.SunFoxWaitMs;

            if (ms < go)
            {
                return;
            }

            float len = (float)Math.Sqrt((tx - sx) * (tx - sx) + (ty - sy) * (ty - sy));
            float u = (float)Math.Min(1, (ms - go) * ErgonP2ObjRules.FoxSpeed / 1000.0 / Math.Max(1, len));
            float x = sx + (tx - sx) * u, y = sy + (ty - sy) * u;
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(x * 8);
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(y * 8);

            // Move T1 .. T4: each seat once (LIMIT 1), D <= 110, ZPOS < 50, no 109122710 yet -> 109122710 (POS 0 1 30, FOLLOWING) on it
            foreach (var p in Players)
            {
                int bit = 1 << (p.Id & 31);

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || ErgonPz(p) >= 50 || (ErgonObj[b + ErgonObjRules.Cnt] & bit) != 0
                    || ErgonP2AuraOf(p.Id) >= 0)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - x, q.y - y) <= 110)
                {
                    ErgonObj[b + ErgonObjRules.Cnt] |= bit;
                    int a = ErgonSpawn(ErgonP2ObjRules.SunAura, q.x, q.y, 1, p.Id);

                    if (a >= 0)
                    {
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id;
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Cur] = 1; // AuraStart
                        ErgonP2Var[ErgonP2Rules.PAuras]++;
                        Emit("ErgonP2Snd", p.Position, 8, p.Id); // R_ERGON_2ND_SUN_WOLF_IMPACT + the absorb sounds + MOMENT MESSAGE Aura2
                    }
                }
            }

            if (u >= 1)
            {
                // End: SHAKING 6 700, ERGON_2ND_SUN_WOLF_DISAPPEAR (미확인 tag), AstralBodyChangeSun_00, destroy (PROJECT RULE: at the door)
                ErgonP2MainFxAt(ErgonP2MainFx.SunChange, x, y, 0, 1f);
                Emit("ErgonP2Snd", ErgonAt(x, y), 10, -1);
                ErgonKill(i);
            }
        }

        void ErgonP2AuraStep(int i, int b, double ms, double pms)
        {
            int id = ErgonObj[b + ErgonObjRules.Aux];
            PlayerState holder = null;

            foreach (var p in Players)
            {
                if (p.Id == id)
                {
                    holder = p;
                }
            }

            if (holder == null || holder.Hp <= 0 || holder.Departed)
            {
                ErgonKill(i); // the target gone -> End
                return;
            }

            // 2026-12-12 stage 4: the atk1 aura 109123110 (P1 = life ms, moon main 1) ends by itself -> AuraDestroy (Aura4)
            if (ErgonObjP(i, 1) > 0 && ms >= ErgonObjP(i, 1))
            {
                ErgonP2MainFxAt(ErgonP2MainFx.SunChange, ErgonObjX(i), ErgonObjY(i), 50, 1f);
                Emit("ErgonP2Snd", holder.Position, 9, id);
                ErgonKill(i);
                return;
            }

            var q = ErgonPx(holder.Position);
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(q.x * 8); // FOLLOWING 1 1 1
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(q.y * 8);

            if (pms < ErgonP2ObjRules.AuraLoopMs && ms >= ErgonP2ObjRules.AuraLoopMs)
            {
                ErgonObj[b + ErgonObjRules.Cur] = 2; // f20 -> AuraLoop
            }

            // Start / Loop: the holder took a monster-team non-status hit after the aura came -> AuraDestroy (MOMENT MESSAGE Aura4)
            if (ErgonP2Var[ErgonP2Rules.PHurt + (id & 7)] > ErgonObj[b + ErgonObjRules.Born])
            {
                ErgonP2MainFxAt(ErgonP2MainFx.SunChange, q.x, q.y, 50, 1f);
                Emit("ErgonP2Snd", holder.Position, 9, id);
                ErgonKill(i);
            }
        }

        // ---------------- tests / QA ----------------
        // tests: start the moon main 0 now (skips the 40 s flow wait)
        public void ForceErgonP2Main(int slot)
        {
            ErgonP2Var[ErgonP2Rules.PMain] = 1;
            ErgonP2MainBegin(slot);
        }

        // tests: one monster-team hit on player id (bonus 0, the boss body tag)
        public void ForceErgonP2HitPlayer(int id)
        {
            foreach (var p in Players)
            {
                if (p.Id == id && ErgonCanHit(p))
                {
                    DragonHit(p, 0, "ErgonP2Body", -1);
                }
            }
        }

        // tests: player id gets a sun aura now
        public void ForceErgonP2Aura(int id)
        {
            foreach (var p in Players)
            {
                if (p.Id == id && ErgonP2AuraOf(id) < 0)
                {
                    var q = ErgonPx(p.Position);
                    int a = ErgonSpawn(ErgonP2ObjRules.SunAura, q.x, q.y, 1, id);

                    if (a >= 0)
                    {
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Aux] = id;
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Cur] = 1;
                    }
                }
            }
        }
    }
}
