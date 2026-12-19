#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 2페이즈 stage 4 -- the other three main patterns + the energy punishment, sim side
    //  (Research/ergon-extreme-20261211/p2/sec-C2-mains-energy.md appendices C2-a / C2-b / C2-c, §2-§4; boss acts p2/dump/boss-acts-annotated.txt,
    //  objects p2/dump/objects-annotated.txt). Built (each on the stage-3 frame: Proc T10 -> E133 -> SET ATTACK ACTION by the pick):
    //   - moon main 1 (A1 -> E134 -> E135 -> [E136 -> E137 -> E149 -> E147 | E148 -> E138] ...): the atk1 moon balls (109123103), the moon /
    //     sun marks (109123105), the moon foxes (109123119 = stage 3's MoonFox), the sun foxes (109123113) giving the atk1 sun aura
    //     (109123110 = stage 3's SunAura with a 10000 ms life), Proc T14 (42500 ms; > 21250 -> stop_create) + T29 (the NUMBERSET count).
    //   - sun main 0 (A26 -> A27 -> E93 .. E104 x 2): the sun balls (109122716: 3rd AddCount = Exp = fail + 3000 on everyone), the target
    //     dummy (109122717), the attack foxes (109122719 -> sunslash 0.6), the breath target (109122720), the tail-exp rings (109122721,
    //     display), Proc T15 (value 4 -> 0 = success, fail = E152, no time limit).
    //   - sun main 1 (A28 -> E142 <-> A17 / A18 / A19 (rr) x 2 -> E143 ...): the sun sphere (109123160, party 10 / solo 4 moon auras), the
    //     pattern manager (109123118, MT0 / MT1 / MT2 every 18 s), the tornadoes (109123125, grab 600 ms, no damage), the moon foxes
    //     (109123159, speed 1200) giving the moon aura (109123158), the dummy ergon (109123161: one exp_target tornado -> End), Proc T16
    //     (90000 ms). A19 f20 / E82 f16 / E78 f19 return to E142 while atk_28_pattern_state == 1 && mainduring == 1 (RaidSimulation.ErgonP2Sun.cs).
    //   - the energy (§4): 109123155 HitCheckObject = a monster-team hit on a player adds +5 (party) / +20 (solo) to the current phase's
    //     energy, at most once per second per player, not while PunishingWait (E152 / E33 / E34 .. E154 f19). Proc T0: energy 100 ->
    //     punishing -> E32 -> E33 (moon) / E34 (sun) -> E154 (FailGrabObject 109123156 per seat: hold + 8 x bonus 300; E154 460 ms everyone
    //     PATTERN_FAIL 2000, f1 energy -30, f18 Proc T10 / T11 by middle / main, f19 stand).
    //  PROJECT RULEs (data not conclusive; each marked at its place): the boss z of the jumps is not simulated (stage 1-3); a [CHECKUP]
    //   "one other ball" without an order picks the first row; the tornado / failgrab THROWING is not simulated (the hold ends in place);
    //   drop_object custom 5 (a moon-aura holder grabbed) is the plain grab (its end is 미확인).
    //  Kinds (ErgonObj rows, ErgonP2ObjRules.First .. Last = 40 .. 78):
    //   63 M1Ball      atk1_moonball 109123103 (P0 split arg 0 / 3 / 1 / 2 / 5 / 6; P1..P4 split from / to): Cur 0 Start 1500 -> 1 Loop;
    //                  2 Split 600 -> Loop; 3 Exp (two split balls) / 4 End / 5 EndExp (everyone bonus 100, chains one other) destroyed at 1080
    //   64 M1Mark      atk1_targeting 109123105 (P0 wait 3840, P1 0 moon / 1 sun; Aux = the player): follows to 1920, explodes at 3380
    //   65 M1SunFox    moonphasesunfox 109123113 (P0 y_pos, P1/P2 from, P3/P4 to): Incoming 1500 -> Dash 800 px/s; seats D <= 110 -> sun aura
    //   66 SunBall0    atk27_sunball 109122716 (Cur 0 Start, 1..4 Loop0..3, 5 Exp, 7 End; Cnt = current_count)
    //   67 TargetDummy atk_27_targetdummy 109122717 (Aux = the player): follows to 2100, at 4160 the sun balls 400 < D < 750 -> AddCount
    //   68 AtkFox      atk_27_attackfox_0 109122719: Incoming 700 -> Attack_0 (BOX at 700, sunslash 0.6 at 2560) -> End 2820
    //   69 BreathDes   atk_27_breath_des 109122720 (Aux = the player): follows y to 2000, fox pairs at +500 / 700 / 900 / 1100
    //   70 TailExp     atk_27_tailexpgenerator 109122721 (P0 angle, P1 range): ArcRing booms 0 .. 500 ms, display only
    //   71 SunSphere1  atk28_sunball 109123160: Start 1500 -> Loop0 (a moon-aura holder D < 100 -> value - 1), End at value 0
    //   72 PatMgr      atk28_patternmanager 109123118 (Cur 1 / 2 / 3 = MT0 / MT1 / MT2)
    //   73 Tornado     atk28_tornado 109123125 (P0 x_axis, P1 y_axis, P2 wait, P3 dir, P4 exp_target; Cur 0 wait-in / 1 Start / 2 Loop / 3 End)
    //   74 MoonFox28   atk28_moonfox 109123159 (P0 y_pos, P1..P4): Incoming 1760 -> Dash 1200 px/s; seats D <= 110, z < 50 -> moon aura
    //   75 MoonAura28  atk28_aura 109123158 (Aux = the player; Cur 2 Start 1000 / 3 Loop / 4 End 500)
    //   76 FailGrab    failgrabobject 109123156 (P0 o:time; Aux = the player): hold to o:time, hits 1980 / 2250 / 2350 / 2640 x 5, gone +300
    //   77 Scratch     giantscratch 109123138 (P0 value 0 L / 1 T / 2 R, P1 o:time): display only, fires at 1 + o:time, 600 ms
    //   78 Grab        drop_object 109123128 (Aux = the player): BEGIN GRAB, 300 + 300 ms SPLINE, then END GRAB (no damage)
    public static partial class ErgonP2Rules
    {
        public const int ActA1 = 1101, ActE134 = 1334, ActE135 = 1335, ActE136 = 1336, ActE137 = 1337, ActE138 = 1338, ActE147 = 1347,
            ActE148 = 1348, ActE149 = 1349,
            ActA26 = 1126, ActA27 = 1127, ActE93 = 1293, ActE94 = 1294, ActE95 = 1295, ActE96 = 1296, ActE97 = 1297, ActE98 = 1298, ActE99 = 1299,
            ActE100 = 1300, ActE101 = 1301, ActE102 = 1302, ActE103 = 1303, ActE104 = 1304,
            ActA28 = 1128, ActE142 = 1342, ActE143 = 1343,
            ActE32 = 1232, ActE33 = 1233, ActE34 = 1234, ActE154 = 1354;

        // BASE ANI [DELAY]s (p2/dump/boss-acts-annotated.txt). E98 / E102 draw etc_95.ani, E103 etc_96.ani, E104 etc_97.ani, E147
        //  breathmoonbody_body (= Attack_13), E148 attack_9.ani, E34 etc_33.ani, E154 etc_121.ani.
        public static readonly ErgonRules.Act[] MainActs2 =
        {
            ErgonRules.NewAct(ActA1, "ergon2_attack_1", "은자 에르곤 · 무리 분열", "100x10", hold: true), // 1000
            ErgonRules.NewAct(ActE134, "ergon2_etc_134", "은자 에르곤 · 무리 분열", "140 1000x3 2000", hold: true), // 5140 (leaves at 1140)
            ErgonRules.NewAct(ActE135, "ergon2_etc_135", "은자 에르곤 · 무리 분열", "120x4", true, true), // 480 loop (leaves at 3200)
            ErgonRules.NewAct(ActE136, "ergon2_etc_136", "은자 에르곤 · 무리 분열", "120x4", true, true), // 480 loop (leaves at 2000)
            ErgonRules.NewAct(ActE137, "ergon2_etc_137", "은자 에르곤 · 무리 분열", "100x11 300 60x2 100 120 100x2", hold: true), // 1940
            ErgonRules.NewAct(ActE138, "ergon2_etc_138", "은자 에르곤 · 무리 분열", "100x15", hold: true), // 1500
            ErgonRules.NewAct(ActE147, "ergon2_attack_13", "은자 에르곤 · 무리 분열", "100x12 50x2 100x3 600 50", hold: true), // 2250
            ErgonRules.NewAct(ActE148, "ergon2_attack_9", "은자 에르곤 · 무리 분열", "100 60x4 120x7 100 60x4 80 100x4 60x4 120x4 60x5 100x3", hold: true), // 3320
            ErgonRules.NewAct(ActE149, "ergon2_etc_149", "은자 에르곤 · 무리 분열", "120x2 100 60x5 100x4", hold: true), // 1040
            ErgonRules.NewAct(ActA26, "ergon2_attack_26", "은자 에르곤 · 빛의 의지", "80x12", hold: true), // 960
            ErgonRules.NewAct(ActA27, "ergon2_attack_27", "은자 에르곤 · 빛의 의지", "50 200x2 100 40 500 100 70x2 100x3 120x24", hold: true), // 4510
            ErgonRules.NewAct(ActE93, "ergon2_etc_93", "은자 에르곤 · 빛의 의지", "120x4", true, true), // 480 loop (leaves at 3000)
            ErgonRules.NewAct(ActE94, "ergon2_etc_94", "은자 에르곤 · 빛의 의지", "80 56x2 70x2 80x2 60 80 50x3", hold: true), // 782
            ErgonRules.NewAct(ActE95, "ergon2_etc_95", "은자 에르곤 · 빛의 의지", "100x9", hold: true), // 900
            ErgonRules.NewAct(ActE96, "ergon2_etc_96", "은자 에르곤 · 빛의 의지", "120x4", true, true), // 480 loop (leaves at 2240)
            ErgonRules.NewAct(ActE97, "ergon2_etc_97", "은자 에르곤 · 빛의 의지", "80x3 60 100x2 120x2", hold: true), // 740
            ErgonRules.NewAct(ActE98, "ergon2_etc_95", "은자 에르곤 · 빛의 의지", "100x9", hold: true),
            ErgonRules.NewAct(ActE99, "ergon2_etc_99", "은자 에르곤 · 빛의 의지", "120x2 100 60x5 100x4", hold: true), // 1040
            ErgonRules.NewAct(ActE100, "ergon2_etc_100", "은자 에르곤 · 빛의 의지",
                "100 120x2 100 60x5 100x5 500 100 60 120x2 100x3 300 60x2 100 120 100 60x5 100x3", hold: true), // 3780
            ErgonRules.NewAct(ActE101, "ergon2_etc_101", "은자 에르곤 · 빛의 의지", "100x7 50x2 100x3 50 100 200x2", hold: true), // 1650
            ErgonRules.NewAct(ActE102, "ergon2_etc_95", "은자 에르곤 · 빛의 의지", "100x9", hold: true),
            ErgonRules.NewAct(ActE103, "ergon2_etc_96", "은자 에르곤 · 빛의 의지", "120x4", true, true),
            ErgonRules.NewAct(ActE104, "ergon2_etc_97", "은자 에르곤 · 빛의 의지", "80x3 60 100x2 120x2", hold: true),
            ErgonRules.NewAct(ActA28, "ergon2_attack_28", "은자 에르곤 · 빛의 의지", "100x11 120x12", hold: true), // 2540
            ErgonRules.NewAct(ActE142, "ergon2_etc_142", "은자 에르곤 · 빛의 의지", "120x9", true, true), // 1080 loop
            ErgonRules.NewAct(ActE143, "ergon2_etc_143", "은자 에르곤 · 빛의 의지", "100 500 120x27", hold: true), // 3840
            ErgonRules.NewAct(ActE32, "ergon2_etc_32", "은자 에르곤", "100x11", hold: true), // 1100
            ErgonRules.NewAct(ActE33, "ergon2_etc_33", "은자 에르곤", "78x19 680 1000x2", hold: true), // 4162 (leaves at 2162)
            ErgonRules.NewAct(ActE34, "ergon2_etc_33", "은자 에르곤", "78x19 680 1000x2", hold: true),
            ErgonRules.NewAct(ActE154, "ergon2_etc_121", "은자 에르곤", "3550 140x15 90x2 100x16 120x24", hold: true), // 10310 (leaves at 5920)
        };

        // stage 4 ErgonP2Var slots (87 .. 127 were free; VLen stays 128, snapshot v124 = the new semantics + kinds 63-78)
        public const int PAtk1Count = 87, // o:atk_1_pattern_count
            PAtk1Stop = 88, // c:atk_1_stop_create
            PSun0Value = 89, PSun0Fail = 90, // c:sun_main_pattern_0_value / c:sun_main_pattern_fail
            PSun1Value = 91, // c:sun_main_pattern_1_value
            PAtk28State = 92, PAtk28Normal = 93, // o:atk_28_pattern_state / o:atk_28_pattern_normal
            PPunishing = 94, // c:punishing
            PHitWait = 95, // 109123155 in PunishingWait (E152 ON SET .. f44, E33 / E34 .. E154 f19)
            PEnergyTick = 96, // ..103: tick of the last energy add per player id & 7 (Increase -> Wait 1000 ms)
            PSun0Target = 104, // the E93 / E96 random player id + 1
            PSun0Angle = 105, // o:atk_27_angle x 10
            PPunishes = 106, PEnergyAdds = 107, PSun0Adds = 108, PSun1Absorbs = 109, PTornadoGrabs = 110, PMoon1Count = 111,
            PCamAct = 112, PCamTick = 113, // the camera object (stage 4 item 7: 1 A1 atk1_camera, 2 E135 ZoomOut)
            PE152Balls = 114;
        public const int CastMoon1 = 22, CastSun0 = 23, CastSun1 = 24; // ErgonCastName ids (client ErgonPresenter.Mains.cs text)
        public const int Moon1TotalMs = 42500, Moon1StopMs = 21250, Sun1TotalMs = 90000, Sun0CastMs = 34244;
        public const float PatternFailBonus = 2000, Attack1Bonus = 600, Attack27Bonus = 600, FailGrabBonus = 300, SunBallBonus = 3000,
            MoonSlashBonus = 100, TargetingBonus = 100;
    }

    public static partial class ErgonP2ObjRules
    {
        public const int M1Ball = 63, M1Mark = 64, M1SunFox = 65, SunBall0 = 66, TargetDummy = 67, AtkFox = 68, BreathDes = 69, TailExp = 70,
            SunSphere1 = 71, PatMgr = 72, Tornado = 73, MoonFox28 = 74, MoonAura28 = 75, FailGrab = 76, Scratch = 77, Grab = 78;
        // atk1_moonball etc order (Cur): 0 Start, 1 Loop, 2 Split, 3 Exp, 4 End, 5 EndExp, 6 EndWait
        public const int M1Start = 0, M1Loop = 1, M1Split = 2, M1Exp = 3, M1End = 4, M1EndExp = 5, M1EndWait = 6;
        public const int M1StartMs = 1500, M1SplitMs = 600, M1GoneMs = 1080, M1BallR = 50, M1Float = 80;
        public const int MarkFollowMs = 1920, MarkExpMs = 3380, MarkMoonGoneMs = 2000, MarkSunGoneMs = 80, MarkR = 350;
        public const int M1FoxIncomingMs = 1500, M1FoxSpeed = 800, AuraLifeMs = 10000;
        // atk27_sunball etc order: 0 Start, 1..4 Loop0..3, 5 Exp, 6 AddCount, 7 End
        public const int SbStart = 0, SbLoop0 = 1, SbLoop1 = 2, SbLoop2 = 3, SbLoop3 = 4, SbExp = 5, SbAdd = 6, SbEnd = 7;
        public const int SbStartMs = 1500, SbExpHitMs = 1300, SbEndMs = 550, SbFloat = 150;
        public const int DummyFollowMs = 2100, DummyCheckMs = 4160, FoxLoopMs = 700, FoxSlashMs = 1860, FoxEndMs = 2120, FoxGoneMs = 2920;
        public const int DesFollowMs = 2000;
        public const int S1StartMs = 1500, S1EndMs = 550, S1Float = 200, S1R = 100;
        public const int MtMs = 18000, TornadoStartMs = 1140, TornadoEndMs = 1110, TornadoGrabR = 140, TornadoGrabEvery = 200, TornadoRegrabMs = 3000;
        public const int MoonFox28IncomingMs = 1760, MoonFox28Speed = 1200, MoonAuraStartMs = 1000, MoonAuraEndMs = 500;
        public const int GrabMs = 600;
        public const int ScratchShowMs = 600;
        public const int TailExpMs = 600;
    }

    // [CREATE ANIMATION OBJECT]s of the stage-4 acts (MainFx kind 61, P0 = 100 + index; Tools/ImportErgonP2Art.py ergon2_<name>, the
    //  BASE ANI lengths from p2/dump/boss-acts-all-anis.txt / objects-annotated.txt)
    public static class ErgonP2Main2Fx
    {
        public const int Etc134 = 0, MoonHowlLoop = 1, MoonHowlEnd = 2, BreathCastMoonStart = 3, BreathCastMoon = 4, BreathMoon = 5,
            Cast01MoonEnd = 6, BreathMoonFloor = 7, MoonTailFx04 = 8, MoonTailFx01 = 9, Jump01 = 10, Jump04 = 11, SunHowlLoop = 12, SunHowlEnd = 13,
            TailSunBody = 14, TailSunBack = 15, TailSunBottom = 16, TailStompSun = 17, BreathSunBody = 18, BreathCastSunStart = 19,
            BreathCastSun = 20, BreathCastSunEnd = 21, BreathSun = 22, BreathSunFloor = 23, HermitBig = 24, EndOfTime = 25, MoonSphereExp14 = 26,
            SunSphereExp = 27, SunSphereExpFront = 28, M1BallExp = 29, StampMoon33 = 30, StampMoon01 = 31, StampSun25 = 32, StampSun01 = 33,
            MoonChange = 34, SunChange = 35, TailMoonBody = 36, TailMoonBack = 37, TailMoonBottom = 38, Cast01SunLoop = 39;
        public static readonly string[] Clip =
        {
            "ergon2_etc_134_effect", "ergon2_moonscenehowlingloop_00", "ergon2_moonscenehowlingend_00", "ergon2_breathcastmoonstart_12",
            "ergon2_breathcastmoon_17", "ergon2_breathmoon_22", "ergon2_attackcast01moonend_03", "ergon2_breathmoonfloor_00",
            "ergon2_moontailswingbodyfx_04", "ergon2_moontailswingbodyfx_01", "ergon2_jump_01", "ergon2_jump_04", "ergon2_sunscenehowlingloop_00",
            "ergon2_sunscenehowlingend_00", "ergon2_tailswingsun_body", "ergon2_tailswingsun_back", "ergon2_tailswingsun_bottom",
            "ergon2_tailstompsun_08", "ergon2_breathsunbody_02", "ergon2_breathcastsunstart_12", "ergon2_breathcastsun_15",
            "ergon2_breathcastsunend_10", "ergon2_breathsun_26", "ergon2_breathsunfloor_02", "ergon2_hermitergonbig_bodyfront",
            "ergon2_theendofthetimecover_74", "ergon2_moonsphereexp_14", "ergon2_sunsphereexp_00", "ergon2_sunsphereexp_front",
            "ergon2_m1ball_exp", "ergon2_stampbomb01moon_33", "ergon2_stampbomb01moon_01", "ergon2_stampbomb01sun_25", "ergon2_stampbomb01sun_01",
            "ergon2_astralbodychangemoon_04", "ergon2_astralbodychangesun_00", "ergon2_tailswingmoon_body", "ergon2_tailswingmoon_back",
            "ergon2_tailswingmoon_bottom", "ergon2_attackcast01sunloop_00"
        };
        public static readonly bool[] Loop =
        {
            false, true, false, false, true, false, false, false, false, false, false, false, true, false, false, false, false, false, false, false,
            true, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, true
        };
        // display-only rows: true = drawn on the floor (DRAW LAYER BOTTOM)
        public static readonly bool[] Bottom =
        {
            false, false, false, false, false, false, false, true, false, false, false, false, false, false, false, false, true, false, false, false,
            false, false, false, true, false, false, false, true, false, false, true, true, false, true, false, false, false, false, true, false
        };
        public static readonly float[] LifeMs =
        {
            1620, 3200, 380, 430, 1100, 2670, 388, 1990, 480, 480, 720, 1000, 2760, 310, 1810, 1810, 1860, 1650, 1450, 430, 550, 470, 2050, 1003,
            1100, 1547, 2360, 1160, 1160, 1110, 1040, 900, 1500, 900, 1200, 940, 1810, 1510, 2250, 600
        };
    }

    public partial class RaidSimulation
    {
        // ---------------- client / test hooks ----------------
        // T29 / T14: the atk1 balls not in Exp / End / EndExp / EndWait (Start / Loop / Split)
        public int ErgonP2M1BallsLeft
        {
            get
            {
                int n = 0;

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    if (ErgonObjKind(i) == ErgonP2ObjRules.M1Ball && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] <= ErgonP2ObjRules.M1Split)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        // the phase-2 NUMBERSET (POS 334 459): moon 1 c:moon_main_pattern_1_count (T29, kept while > 0), sun 0 / sun 1 the value; -1 hidden
        public int ErgonP2CountShown
        {
            get
            {
                var q = ErgonP2Var;

                if (q[ErgonP2Rules.PJudgeOn] == 0)
                {
                    return -1;
                }

                switch (q[ErgonP2Rules.PMainKind])
                {
                    case ErgonP2Rules.MainMoon1:
                        return q[ErgonP2Rules.PMoon1Count];
                    case ErgonP2Rules.MainSun0:
                        return ErgonAiVar[ErgonRules.VCastName] == ErgonP2Rules.CastSun0 ? q[ErgonP2Rules.PSun0Value] : -1; // shown from A27 f35
                    case ErgonP2Rules.MainSun1:
                        return q[ErgonP2Rules.PSun1Value];
                }

                return -1;
            }
        }

        public int ErgonP2Energy => ErgonP2Var[ErgonP2Var[ErgonP2Rules.PCur] == 1 ? ErgonP2Rules.PEnergySun : ErgonP2Rules.PEnergyMoon];

        static bool ErgonP2IsMain2Act(int id)
        {
            foreach (var a in ErgonP2Rules.MainActs2)
            {
                if (a.Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        // ---------------- Proc T12 (the three new signals) / T14 / T15 / T16 / T29 / T0 ----------------
        void ErgonP2Main2Start(int sig)
        {
            var q = ErgonP2Var;

            switch (sig)
            {
                case ErgonP2Rules.MainMoon1:
                    ErgonCastStart(ErgonP2Rules.CastMoon1, ErgonP2Rules.Moon1TotalMs); // B15 SCREEN GAUGE 3, 42500, MainPattern_1_0
                    q[ErgonP2Rules.PMoon1Count] = ErgonP2M1BallsLeft;
                    break;
                case ErgonP2Rules.MainSun0:
                    q[ErgonP2Rules.PSun0Value] = 4; // UPDATE_26_PATTERN_VALUE; B16 has no gauge (A27 f35 casts 34244)
                    break;
                case ErgonP2Rules.MainSun1:
                    q[ErgonP2Rules.PAtk28State] = 1;
                    ErgonCastStart(ErgonP2Rules.CastSun1, ErgonP2Rules.Sun1TotalMs); // B17 90000, MainPattern_3
                    break;
            }

            // QA only (default off): PROJECT_DAWN_QA_ERGON_ENERGY=n -> the main starts with the current energy at n (not 50), to reach E32
            if (ErgonQaParse("PROJECT_DAWN_QA_ERGON_ENERGY", out int qe, out _) && qe > 0)
            {
                int e = q[ErgonP2Rules.PCur] == 0 ? ErgonP2Rules.PEnergyMoon : ErgonP2Rules.PEnergySun;
                q[e] = Math.Min(100, qe);
            }
        }

        void ErgonP2Main2Judge()
        {
            var q = ErgonP2Var;
            int kind = q[ErgonP2Rules.PMainKind];

            if (q[ErgonP2Rules.PJudgeOn] == 0 || q[ErgonP2Rules.PPunishing] != 0)
            {
                return;
            }

            int elapsed = (int)((TickIndex - q[ErgonP2Rules.PMainTimer]) * 1000L / 60);
            bool solve = ErgonQaEnv("PROJECT_DAWN_QA_ERGON_P2SOLVE") == "1" && (TickIndex - q[ErgonP2Rules.PMainTimer]) % 240 == 239;

            switch (kind)
            {
                case ErgonP2Rules.MainMoon1:
                {
                    int left = ErgonP2M1BallsLeft;

                    if (left > 0 && TickIndex % 6 == 0)
                    {
                        q[ErgonP2Rules.PMoon1Count] = left; // T29 CHECK TIME 100: only while > 0
                    }

                    if (elapsed > ErgonP2Rules.Moon1TotalMs)
                    {
                        ErgonP2MainOver(false); // B20
                        return;
                    }

                    if (left == 0)
                    {
                        q[ErgonP2Rules.PGiantStart] = TickIndex;
                        q[ErgonP2Rules.PMainSuccess] = 1;
                        ErgonP2MainOver(true); // B21
                        return;
                    }

                    if (elapsed > ErgonP2Rules.Moon1StopMs)
                    {
                        q[ErgonP2Rules.PAtk1Stop] = 1; // B22 (T14 RESET)
                    }

                    if (solve)
                    {
                        for (int i = 0; i < ErgonObjRules.Cap; i++)
                        {
                            if (ErgonObjKind(i) == ErgonP2ObjRules.M1Ball && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == ErgonP2ObjRules.M1Loop)
                            {
                                ErgonP2M1State(i * ErgonObjRules.Stride, ErgonP2ObjRules.M1End);
                                break;
                            }
                        }
                    }

                    return;
                }
                case ErgonP2Rules.MainSun0:
                    if (q[ErgonP2Rules.PSun0Value] == 0 && q[ErgonP2Rules.PSun0Fail] == 0)
                    {
                        q[ErgonP2Rules.PGiantStart] = TickIndex;
                        q[ErgonP2Rules.PMainSuccess] = 1;
                        ErgonP2MainOver(true); // B23
                    }
                    else if (q[ErgonP2Rules.PSun0Fail] == 1 || q[ErgonP2Rules.PSun0Value] < 0)
                    {
                        ErgonP2MainOver(false); // B24
                    }

                    return;
                case ErgonP2Rules.MainSun1:
                    if (elapsed > ErgonP2Rules.Sun1TotalMs)
                    {
                        q[ErgonP2Rules.PAtk28State] = 0;
                        ErgonP2MainOver(false); // B25
                        return;
                    }

                    if (q[ErgonP2Rules.PSun1Value] == 0)
                    {
                        q[ErgonP2Rules.PAtk28State] = 0;
                        q[ErgonP2Rules.PGiantStart] = TickIndex;
                        q[ErgonP2Rules.PMainSuccess] = 1;
                        ErgonP2MainOver(true); // B26
                        return;
                    }

                    if (solve && q[ErgonP2Rules.PSun1Value] > 0)
                    {
                        q[ErgonP2Rules.PSun1Value]--;
                    }

                    return;
            }
        }

        // INIT_MAIN_DURING + TARGET CASTING CANCEL + the judge OFF + custom 151 / 152
        void ErgonP2MainOver(bool success)
        {
            var q = ErgonP2Var;
            q[ErgonP2Rules.PJudgeOn] = 0;
            q[ErgonP2Rules.PMainDuring] = 0;
            ErgonCastCancel();
            BeginErgonAct(success ? ErgonP2Rules.ActE151 : ErgonP2Rules.ActE152, false);
        }

        // Proc T0 (CHECK TIME EX 100): the current phase's energy == total 100 -> punishing; not in E32 / E33 / E34 / E154 -> T13-T16 OFF, E32
        void UpdateErgonP2Energy()
        {
            var q = ErgonP2Var;
            int cur = q[ErgonP2Rules.PCur];

            if (!ErgonPhase2 || (cur != 0 && cur != 1) || TickIndex % 6 != 0)
            {
                return;
            }

            if (q[cur == 0 ? ErgonP2Rules.PEnergyMoon : ErgonP2Rules.PEnergySun] < 100)
            {
                return;
            }

            q[ErgonP2Rules.PPunishing] = 1;
            int act = ErgonAiVar[ErgonRules.VAct];

            if (act != ErgonP2Rules.ActE32 && act != ErgonP2Rules.ActE33 && act != ErgonP2Rules.ActE34 && act != ErgonP2Rules.ActE154)
            {
                q[ErgonP2Rules.PJudgeOn] = 0;
                q[ErgonP2Rules.PPunishes]++;
                BeginErgonAct(ErgonP2Rules.ActE32, false);
            }
        }

        // 109123155 HitCheckObject Increase: a monster-team non-status hit on p -> +increase_energy / 4 (party) / +20 (solo), once per 1000 ms
        void ErgonP2EnergyHit(PlayerState p)
        {
            var q = ErgonP2Var;
            int cur = q[ErgonP2Rules.PCur];

            // QA only (default off): PROJECT_DAWN_QA_ERGON_NOENERGY=1 -> no HitCheck energy (live runs that must see a main to its end solo)
            if ((cur != 0 && cur != 1) || q[ErgonP2Rules.PHitWait] != 0 || q[ErgonP2Rules.PFailPunish] != 0 || ErgonP2EnergyHold
                || ErgonQaEnv("PROJECT_DAWN_QA_ERGON_NOENERGY") == "1")
            {
                return;
            }

            int slot = ErgonP2Rules.PEnergyTick + (p.Id & 7);

            if (q[slot] != 0 && TickIndex - q[slot] < 60)
            {
                return;
            }

            q[slot] = TickIndex;
            q[ErgonP2Rules.PEnergyAdds]++;
            ErgonP2EnergyAdd(ErgonPartyCount() <= 1 ? 20 : 5);
        }

        // ---------------- the cleaner's stage-4 kinds (109123157: 109123105 / 113 / 109122717-721 / 109123118 / 158 / 159 / 160 / 128;
        //  109123125 -> custom 2; not 109123103 / 109122716 / 109123156) ----------------
        void ErgonP2CleanMains2()
        {
            var cq = ErgonP2Var;

            if (cq[ErgonP2Rules.PCamAct] == 1 || cq[ErgonP2Rules.PCamAct] == 2 && TickIndex - cq[ErgonP2Rules.PCamTick] < ErgonMsTicks(3000))
            {
                cq[ErgonP2Rules.PCamAct] = 3; // the cleaner's IS INDEX list has 109123102 atk1_camera -> DESTROY (restore 500 ms, client)
                cq[ErgonP2Rules.PCamTick] = TickIndex;
            }

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                int k = ErgonObjKind(i);

                switch (k)
                {
                    case ErgonP2ObjRules.M1Mark:
                    case ErgonP2ObjRules.M1SunFox:
                    case ErgonP2ObjRules.TargetDummy:
                    case ErgonP2ObjRules.AtkFox:
                    case ErgonP2ObjRules.BreathDes:
                    case ErgonP2ObjRules.TailExp:
                    case ErgonP2ObjRules.SunSphere1:
                    case ErgonP2ObjRules.PatMgr:
                    case ErgonP2ObjRules.MoonFox28:
                    case ErgonP2ObjRules.MoonAura28:
                    case ErgonP2ObjRules.Grab:
                        ErgonKill(i);
                        break;
                    case ErgonP2ObjRules.Tornado:
                        ErgonP2ObjState(i, 3);
                        break;
                }
            }
        }

        void ErgonP2ObjState(int i, int st)
        {
            int b = i * ErgonObjRules.Stride;

            if (ErgonObj[b + ErgonObjRules.Cur] != st)
            {
                ErgonObj[b + ErgonObjRules.Cur] = st;
                ErgonObj[b + ErgonObjRules.Aux2] = TickIndex;
            }
        }

        // the ms in the row's current state (Aux2 = the state's tick)
        double ErgonP2StateMs(int i) => (TickIndex - ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2]) * 1000.0 / 60.0;

        // E151 ON SET / E152 / E33 / E34: the balls the cleaner does not take
        void ErgonP2BallsTo(int kind, int notState, int st, bool kill)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) != kind || notState >= 0 && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == notState)
                {
                    continue;
                }

                if (kill)
                {
                    ErgonKill(i);
                }
                else if (kind == ErgonP2ObjRules.M1Ball)
                {
                    ErgonP2M1State(i * ErgonObjRules.Stride, st);
                }
                else
                {
                    ErgonP2SbState(i, st);
                }
            }
        }

        // E151 / E152 additions for the stage-4 mains (called from the stage-3 enter)
        void ErgonP2Main2Success()
        {
            ErgonP2BallsTo(ErgonP2ObjRules.SunBall0, ErgonP2ObjRules.SbExp, ErgonP2ObjRules.SbEnd, false); // 109122716 not etc 5 -> custom 7
            ErgonP2BallsTo(ErgonP2ObjRules.M1Ball, ErgonP2ObjRules.M1EndExp, ErgonP2ObjRules.M1End, false); // 109123103 not etc 5 -> custom 4
            ErgonP2CleanMains2();
        }

        void ErgonP2Main2Fail()
        {
            ErgonP2Var[ErgonP2Rules.PHitWait] = 1; // 109123155 -> custom 2 (PunishingWait)
            ErgonP2BallsTo(ErgonP2ObjRules.SunBall0, -1, ErgonP2ObjRules.SbExp, false); // 109122716 -> custom 5
            ErgonP2CleanMains2();
        }

        // ---------------- acts ----------------
        void ErgonP2Main2Enter(int id)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var s = ErgonBossPx;
            var d = ErgonRules.Get(id);

            switch (id)
            {
                // ---- moon main 1 ----
                case ErgonP2Rules.ActA1:
                    q[ErgonP2Rules.PAtk1Count] = 0;
                    q[ErgonP2Rules.PAtk1Stop] = 0;
                    q[ErgonP2Rules.PMainSuccess] = 0;
                    Emit("ErgonNotice", Boss.Position, 205, -1); // NOTICE <7::Ergon_Phase_2_Extreme_Voice_5> 2000
                    ErgonMoveTo(d, 1, 5, new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY), 0); // PARABOLA to 109119119, height 350
                    ErgonP2Fx2(ErgonP2Main2Fx.Jump01, s.x, s.y, 0, 1f);
                    return;
                case ErgonP2Rules.ActE134:
                    // ON SET FLASH SCREEN / RADIAL BLUR / SHAKING (client); 109123101 at 0 (and 150, the step); f0 two balls ARG 3
                    ErgonP2Fx2(ErgonP2Main2Fx.Etc134, s.x, s.y - 1, 0, 1f);
                    ErgonP2MakeM1Ball(ErgonP2Rules.MapCenterX + 300, ErgonP2Rules.MapCenterY - 100, 3);
                    ErgonP2MakeM1Ball(ErgonP2Rules.MapCenterX - 300, ErgonP2Rules.MapCenterY + 100, 3);
                    return;
                case ErgonP2Rules.ActE135:
                    q[ErgonP2Rules.PMainStartSig] = ErgonP2Rules.MainMoon1; // c:moon_main_pattern_1_start = 1
                    q[ErgonP2Rules.PCamAct] = 2; // 109123102 -> custom 1 (ZoomOut)
                    q[ErgonP2Rules.PCamTick] = TickIndex;
                    ErgonP2Fx2(ErgonP2Main2Fx.MoonHowlLoop, s.x, s.y, 0, 1f);
                    return;
                case ErgonP2Rules.ActE136:
                    if (q[ErgonP2Rules.PAtk1Count] < 5)
                    {
                        var p = ErgonRandomPlayer();

                        if (p != null)
                        {
                            var at = ErgonPx(p.Position);
                            int m = ErgonSpawn(ErgonP2ObjRules.M1Mark, at.x, at.y, 1, 3840, q[ErgonP2Rules.PAtk1Count] % 2 == 0 ? 1 : 0);

                            if (m >= 0)
                            {
                                ErgonObj[m * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id;
                            }
                        }
                    }

                    return;
                case ErgonP2Rules.ActE137:
                    return;
                case ErgonP2Rules.ActE138:
                    if (q[ErgonP2Rules.PAtk1Stop] == 0)
                    {
                        var at = ErRel(150, 0); // f0 109123103 ARG 5 at (150, 0, 60)
                        ErgonP2MakeM1Ball(at.x, at.y, 5);
                    }

                    return;
                case ErgonP2Rules.ActE147:
                {
                    // f0 SIMPLE WARNING BOX (-50, 0) 5000 x 100 TIME 1300 POST 1100 FOA_RED; BreathCastMoonStart_12 (200, -75)
                    var w = ErRel(-50, 0);
                    ErgonP2WarnBox(w.x, w.y, 5000, 100, 0, 1300, 1100, false);
                    var c = ErRel(200, -75);
                    ErgonP2Fx2(ErgonP2Main2Fx.BreathCastMoonStart, c.x, c.y, 0, 1f);
                    return;
                }
                case ErgonP2Rules.ActE148:
                    return;
                case ErgonP2Rules.ActE149:
                    q[ErgonP2Rules.PAtk1Count]++; // UPDATE_PATTERN_COUNT
                    ErgonP2M1Foxes(0);
                    return;
                // ---- sun main 0 ----
                case ErgonP2Rules.ActA26:
                {
                    // ON SET start = 1 (Proc T12), fail = 0; NOTICE Voice_7; 109119101 at (940 | 630, 300); f0 SPEED 1300 UNIFORM
                    q[ErgonP2Rules.PMainStartSig] = ErgonP2Rules.MainSun0;
                    q[ErgonP2Rules.PSun0Fail] = 0;
                    q[ErgonP2Rules.PMainSuccess] = 0;
                    Emit("ErgonNotice", Boss.Position, 207, -1);
                    float tx = s.x <= ErgonP2Rules.MapCenterX ? 940 : 630;
                    v[ErgonRules.VFacing] = tx >= s.x ? 1 : -1;
                    ErgonMoveSpeed(new Vector2(tx, 300), 1300, d.TotalMs);
                    return;
                }
                case ErgonP2Rules.ActA27:
                    ErgonMoveTo(d, 0, 3, ErRel(200, 0), 0); // f0 OFFSET (200, 0, 250) UNIFORM
                    return;
                case ErgonP2Rules.ActE93:
                {
                    // ON SET a random player -> 109122717 on it (FOLLOWING TARGET 1 1 1)
                    var p = ErgonRandomPlayer();
                    q[ErgonP2Rules.PSun0Target] = p != null ? p.Id + 1 : 0;
                    var at = p != null ? ErgonPx(p.Position) : s;
                    int t = ErgonSpawn(ErgonP2ObjRules.TargetDummy, at.x, at.y, 1);

                    if (t >= 0)
                    {
                        ErgonObj[t * ErgonObjRules.Stride + ErgonObjRules.Aux] = p != null ? p.Id : -1;
                    }

                    return;
                }
                case ErgonP2Rules.ActE94:
                {
                    // f1 .. f3 SET DIRECTION TO 109122717, PARABOLA to it (OFFSET z 5)
                    int t = ErgonP2First(ErgonP2ObjRules.TargetDummy);

                    if (t >= 0)
                    {
                        float tx = ErgonObjX(t);
                        v[ErgonRules.VFacing] = tx >= s.x ? 1 : -1;
                        ErgonMoveTo(d, 1, 3, new Vector2(tx, ErgonObjY(t)), 0);
                    }

                    return;
                }
                case ErgonP2Rules.ActE95:
                case ErgonP2Rules.ActE102:
                    ErgonMoveTo(d, 1, 6, new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY), 0); // f1 .. f6 PARABOLA z 350 to 109119119
                    return;
                case ErgonP2Rules.ActE98:
                    return;
                case ErgonP2Rules.ActE96:
                case ErgonP2Rules.ActE103:
                {
                    // ON SET random player; ARC RING at the boss SIZE 2400 160 / 650 TIME 2240 YELLOW following the target's angle; Mark_01 on it
                    var p = ErgonRandomPlayer();
                    q[ErgonP2Rules.PSun0Target] = p != null ? p.Id + 1 : 0;
                    ErgonP2Sun0Aim();
                    ErgonP2WarnArc(s.x, s.y, 2400, 160, 650, 2240, 0, q[ErgonP2Rules.PSun0Angle] / 10f, true);
                    int r = ErgonP2LastOfKind(ErgonP2ObjRules.WarnArc);

                    if (r >= 0)
                    {
                        ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] = 1; // FOA_YELLOW (client)
                    }

                    return;
                }
                case ErgonP2Rules.ActE97:
                case ErgonP2Rules.ActE104:
                    ErgonP2Fx2(ErgonP2Main2Fx.TailStompSun, s.x, s.y + 10, 0, 1f);
                    return;
                case ErgonP2Rules.ActE99:
                    return;
                case ErgonP2Rules.ActE100:
                {
                    // ON SET 109122720 at map_x_0 (boss x < centre) / map_x_10, a random player's y (FOLLOWING TARGET 0 1 0)
                    var p = ErgonRandomPlayer();
                    float dx = s.x < ErgonP2Rules.MapCenterX ? ErgonP2Rules.MapX[0] : ErgonP2Rules.MapX[10];
                    float dy = p != null ? ErgonPx(p.Position).y : s.y;
                    int t = ErgonSpawn(ErgonP2ObjRules.BreathDes, dx, dy, dx <= ErgonP2Rules.MapCenterX ? 1 : -1);

                    if (t >= 0)
                    {
                        ErgonObj[t * ErgonObjRules.Stride + ErgonObjRules.Aux] = p != null ? p.Id : -1;
                    }

                    return;
                }
                case ErgonP2Rules.ActE101:
                    ErgonP2Fx2(ErgonP2Main2Fx.BreathSunBody, s.x, s.y, 0, 1f);
                    return;
                // ---- sun main 1 ----
                case ErgonP2Rules.ActA28:
                    v[ErgonRules.VFacing] = s.x <= ErgonP2Rules.MapCenterX ? 1 : -1;
                    q[ErgonP2Rules.PMainSuccess] = 0;
                    Emit("ErgonNotice", Boss.Position, 207, -1); // NOTICE Voice_7
                    return;
                case ErgonP2Rules.ActE142:
                    return;
                case ErgonP2Rules.ActE143:
                    q[ErgonP2Rules.PAtk28Normal] = 0;
                    return;
                // ---- the energy punishment ----
                case ErgonP2Rules.ActE32:
                    ErgonCastCancel();
                    ErgonP2Fx2(ErgonP2Main2Fx.Jump01, s.x, s.y, 0, 1f);
                    ErgonMoveTo(d, 0, 9, new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY), 0); // to 109119119 (z 300)
                    return;
                case ErgonP2Rules.ActE33:
                case ErgonP2Rules.ActE34:
                {
                    if (id == ErgonP2Rules.ActE33)
                    {
                        q[ErgonP2Rules.PPunishing] = 0; // E33 only (E34's INIT_PUNISHING is on f35 of a 22-frame act)
                    }

                    q[ErgonP2Rules.PMainDuring] = 0;
                    q[ErgonP2Rules.PAtk28State] = 0;
                    q[ErgonP2Rules.PJudgeOn] = 0;
                    q[ErgonP2Rules.PHitWait] = 1;
                    ErgonCastCancel();
                    ErgonP2CleanMains();
                    ErgonP2BallsTo(ErgonP2ObjRules.M1Ball, ErgonP2ObjRules.M1EndExp, ErgonP2ObjRules.M1EndExp, false); // not etc 5 -> custom 5
                    ErgonP2BallsTo(ErgonP2ObjRules.SunBall0, -1, 0, true); // 109122716 destroyed
                    int pick = ErRr(2, 3); // rr(2, 3): 2 = VO_SKILL_19_1 + Energy_End_2, 3 = VO_SKILL_19_2 + Energy_End_1
                    Emit("ErgonNotice", Boss.Position, pick == 2 ? 202 : 201, -1);
                    Emit("ErgonP2Snd", Boss.Position, pick == 2 ? 30 : 31, -1);
                    // f0: 109123127 FailManageCamera (client) + 109123156 per seat ARG (seat, 3200 / 2700)
                    foreach (var p in Players)
                    {
                        if (ErgonCanHit(p))
                        {
                            var at = ErgonPx(p.Position);
                            int g = ErgonSpawn(ErgonP2ObjRules.FailGrab, at.x, at.y, 1, id == ErgonP2Rules.ActE33 ? 3200 : 2700);

                            if (g >= 0)
                            {
                                ErgonObj[g * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id;
                            }
                        }
                    }

                    return;
                }
                case ErgonP2Rules.ActE154:
                    return;
            }
        }

        // the first row of kind (-1 = none)
        int ErgonP2First(int kind)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind)
                {
                    return i;
                }
            }

            return -1;
        }

        PlayerState ErgonP2PlayerById(int id)
        {
            foreach (var p in Players)
            {
                if (p.Id == id)
                {
                    return p;
                }
            }

            return null;
        }

        void ErgonP2Fx2(int clip, float x, float y, float z, float scale) =>
            ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, ErDir, 100 + clip, scale, z, ErgonP2Main2Fx.LifeMs[clip]);

        void ErgonP2Fx2Life(int clip, float x, float y, float z, float scale, float life) =>
            ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, ErDir, 100 + clip, scale, z, life);

        // E96 / E103 f0..f3 (every loop): o:atk_27_angle = ellipseToCircleAngle(getAngle(boss -> the seat), 0.3) and SET DIRECTION to it
        //  (PROJECT RULE: the engine angle of the phase-1 CHECK ANGLE, dy / 0.29)
        void ErgonP2Sun0Aim()
        {
            var q = ErgonP2Var;
            var p = ErgonP2PlayerById(q[ErgonP2Rules.PSun0Target] - 1);

            if (p == null || !ErgonCanHit(p))
            {
                return;
            }

            var s = ErgonBossPx;
            var at = ErgonPx(p.Position);
            q[ErgonP2Rules.PSun0Angle] = (int)Math.Round(ErgonEngineAngle(at.x - s.x, at.y - s.y) * 10);

            if (Math.Abs(at.x - s.x) > .5f)
            {
                ErgonAiVar[ErgonRules.VFacing] = at.x > s.x ? 1 : -1;
            }
        }

        // E149 f0 .. f3 fox spawns (ARG rr(-40, 40)); f = the frame
        void ErgonP2M1Foxes(int f)
        {
            int c = ErgonP2Var[ErgonP2Rules.PAtk1Count];
            var y = ErgonP2Rules.MapY;
            bool branch = c % 2 + ErRr(0, 1) == 0;

            switch (f)
            {
                case 0:
                    if (c < 5)
                    {
                        ErgonP2MakeMoonFox(ErgonP2Rules.MapX[10], y[1], ErRr(-40, 40));
                    }

                    break;
                case 1:
                    if (c < 5)
                    {
                        ErgonP2MakeM1SunFox(ErgonP2Rules.MapX[0], y[4], ErRr(-40, 40));
                    }

                    break;
                case 2:
                    if (c < 5)
                    {
                        ErgonP2MakeMoonFox(ErgonP2Rules.MapX[10], y[7], ErRr(-40, 40));
                    }

                    break;
                case 3:
                    // T7: (count % 2 + rr(0, 1) == 0 && count < 5) -> B11 109123113 at (map_x_0, map_y_10); else B10 109123119 (no count test)
                    if (branch && c < 5)
                    {
                        ErgonP2MakeM1SunFox(ErgonP2Rules.MapX[0], y[10], ErRr(-40, 40));
                    }
                    else
                    {
                        ErgonP2MakeMoonFox(ErgonP2Rules.MapX[0], y[10], ErRr(-40, 40));
                    }

                    break;
            }
        }

        bool ErgonP2Main2Step(int id, ErgonRules.Act d, double e, double pe)
        {
            var v = ErgonAiVar;
            var q = ErgonP2Var;
            var s = ErgonBossPx;

            switch (id)
            {
                // ---------------- moon main 1 ----------------
                case ErgonP2Rules.ActA1:
                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f);
                        q[ErgonP2Rules.PCamAct] = 1; // f6 109123102 ARG 15 1000 (ZoomIn x 1.5 in 1000 ms)
                        q[ErgonP2Rules.PCamTick] = TickIndex;
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE134);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE134:
                    if (pe < 150 && e >= 150)
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Etc134, s.x, s.y - 1, 0, 1f); // CHECK TIME EX 150 REPEAT 2 IMMEDIATE: the second 109123101
                    }

                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonP2MakeM1Ball(ErgonP2Rules.MapCenterX + 300, ErgonP2Rules.MapCenterY + 100, 3);
                        ErgonP2MakeM1Ball(ErgonP2Rules.MapCenterX - 300, ErgonP2Rules.MapCenterY - 100, 3);
                        ErgonChain(ErgonP2Rules.ActE135);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE135:
                {
                    // T0 CHECK TIME EX 200: the basic 109123103 nearest in X -> custom 0 (Start) -- the balls start in Start already (basic ->
                    //  Start at once), so the trigger changes nothing here. 3200: MoonSceneHowlingEnd_00 -> E136
                    if (pe < 3200 && e >= 3200)
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.MoonHowlEnd, s.x, s.y, 0, 1f);
                        ErgonChain(ErgonP2Rules.ActE136);
                        return true;
                    }

                    return false;
                }
                case ErgonP2Rules.ActE136:
                    if (pe < 1000 && e >= 1000 && q[ErgonP2Rules.PAtk1Count] < 5)
                    {
                        ErgonP2MakeMoonFox(ErgonP2Rules.MapX[0], ErRr(ErgonP2Rules.MapY[6], ErgonP2Rules.MapY[9]), ErRr(-70, 70));
                        ErgonP2MakeMoonFox(ErgonP2Rules.MapX[10], ErRr(ErgonP2Rules.MapY[1], ErgonP2Rules.MapY[4]), ErRr(-70, 70));
                    }

                    if (pe < 2000 && e >= 2000)
                    {
                        if (q[ErgonP2Rules.PAtk1Count] < 5)
                        {
                            ErgonP2MakeMoonFox(ErgonP2Rules.MapX[10], ErRr(ErgonP2Rules.MapY[1], ErgonP2Rules.MapY[4]), ErRr(-70, 70));
                            ErgonP2MakeMoonFox(ErgonP2Rules.MapX[0], ErRr(ErgonP2Rules.MapY[6], ErgonP2Rules.MapY[9]), ErRr(-70, 70));
                        }

                        ErgonChain(ErgonP2Rules.ActE137);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE137:
                    if (ErFrame(d, 1, e, pe))
                    {
                        // f1 .. f5 PARABOLA to 109123105 OFFSET (-200, 0, 350) FIND MOVABLE POS (no mark: no move)
                        int m = ErgonP2First(ErgonP2ObjRules.M1Mark);
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump01, s.x, s.y, 0, 1f);

                        if (m >= 0)
                        {
                            float mx = ErgonObjX(m);

                            if (Math.Abs(mx - s.x) > .5f)
                            {
                                v[ErgonRules.VFacing] = mx > s.x ? 1 : -1;
                            }

                            ErgonMoveTo(d, 1, 5, new Vector2(mx - 200 * ErDir, ErgonObjY(m)), 0);
                        }
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE149);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE149:
                    for (int f = 1; f <= 3; f++)
                    {
                        if (ErFrame(d, f, e, pe))
                        {
                            ErgonP2M1Foxes(f);
                        }
                    }

                    if (ErFrame(d, 2, e, pe))
                    {
                        // T0 f2: 109119119 -> SET DIRECTION TO CHECKUP, INTERPOLATION f4 .. f6 OFFSET rr(-200, 200) rr(-70, 70) ACCEL
                        float cx = ErgonP2Rules.MapCenterX, cy = ErgonP2Rules.MapCenterY;

                        if (Math.Abs(cx - s.x) > .5f)
                        {
                            v[ErgonRules.VFacing] = cx > s.x ? 1 : -1;
                        }

                        ErgonMoveTo(d, 4, 6, new Vector2(cx + ErRr(-200, 200) * ErDir, cy + ErRr(-70, 70)), 1);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonChain(ErRr(147, 148) == 147 ? ErgonP2Rules.ActE147 : ErgonP2Rules.ActE148);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE147:
                    if (ErFrame(d, 1, e, pe))
                    {
                        var c = ErRel(200, -75);
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathCastMoon, c.x, c.y, 0, 1f); // CAST_LOOP (removed at f12)
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        var b = ErRel(270, -80);
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathMoon, b.x, b.y, 0, 1f);
                        ErgonP2Fx2(ErgonP2Main2Fx.Cast01MoonEnd, s.x, s.y, 0, 1f);
                        var f = ErRel(280, 1);
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathMoonFloor, f.x, f.y, 0, 1f);
                        ErgonMoveTo(d, 12, 15, ErRel(-25, 0), 1); // INTERPOLATION f12 .. f15 OFFSET -25 ACCEL
                    }

                    if (e >= d.Start[12] && e < d.Start[16])
                    {
                        // T3 f12 .. f15: RECT 3000 x 100 (parent offset 100, 0), IS LAST ATTACKSUCCESS 0 -> ATTACK_1 (600, down), once each
                        ErgonP2BodyRect(100, 3100, 100, -1, ErgonP2Rules.Attack1Bonus, true);
                    }

                    if (ErFrame(d, 18, e, pe))
                    {
                        ErgonChain(q[ErgonP2Rules.PAtk1Stop] == 0 ? ErgonP2Rules.ActE138 : ErgonP2Rules.ActE136);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE148:
                    if (ErFrame(d, 1, e, pe))
                    {
                        if (q[ErgonP2Rules.PAtk1Count] < 5)
                        {
                            ErgonP2Tails(s.x, s.y, 1240); // 109119125 ARG 1240
                        }

                        ErgonP2Fx2(ErgonP2Main2Fx.Jump01, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 1, e, pe) || ErFrame(d, 22, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.MoonTailFx04, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 5, e, pe) || ErFrame(d, 26, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.MoonTailFx01, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir; // SET DIRECTION REVERSE
                        ErgonMoveTo(d, 14, 16, ErRel(-500, 0), 1); // INTERPOLATION f14 .. f16 OFFSET -500 ACCEL
                    }

                    if (ErFrame(d, 14, e, pe) || ErFrame(d, 31, e, pe))
                    {
                        // TailSwingMoon Body (0, 1) / Back (0, -1) / Bottom (0, -10, BOTTOM) 90 %
                        ErgonP2Fx2(ErgonP2Main2Fx.TailMoonBody, s.x, s.y + 1, 0, .9f);
                        ErgonP2Fx2(ErgonP2Main2Fx.TailMoonBack, s.x, s.y - 1, 0, .9f);
                        ErgonP2Fx2(ErgonP2Main2Fx.TailMoonBottom, s.x, s.y - 10, 0, .9f);
                    }

                    if (ErFrame(d, 17, e, pe) && q[ErgonP2Rules.PAtk1Count] < 5)
                    {
                        ErgonP2Tails(s.x, s.y, 1260); // 109119125 ARG 1260
                    }

                    if (ErFrame(d, 33, e, pe))
                    {
                        ErgonChain(q[ErgonP2Rules.PAtk1Stop] == 0 ? ErgonP2Rules.ActE138 : ErgonP2Rules.ActE136);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE138:
                    if (ErFrame(d, 9, e, pe) && q[ErgonP2Rules.PAtk1Stop] == 0)
                    {
                        var at = ErRel(150, 0);
                        ErgonP2MakeM1Ball(at.x, at.y, 6);
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE136);
                        return true;
                    }

                    return false;
                // ---------------- sun main 0 ----------------
                case ErgonP2Rules.ActA26:
                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActA27);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActA27:
                    if (ErFrame(d, 4, e, pe))
                    {
                        ErgonMoveTo(d, 4, 7, new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY), 0); // f4 to 109119119 (z 800, then down)
                    }

                    if (ErFrame(d, 5, e, pe))
                    {
                        v[ErgonRules.VFacing] = 1; // f5 SET DIRECTION REVERSE + RIGHT
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonP2MakeSunBall(ErgonP2Rules.MapX[5], ErgonP2Rules.MapY[0]);
                        ErgonP2Fx2Life(ErgonP2Main2Fx.SunHowlLoop, s.x, s.y, 0, 1f, d.Start[35] - d.Start[12]);
                    }

                    if (ErFrame(d, 17, e, pe))
                    {
                        ErgonP2MakeSunBall(ErgonP2Rules.MapX[1], ErgonP2Rules.MapY[6]);
                    }

                    if (ErFrame(d, 22, e, pe))
                    {
                        ErgonP2MakeSunBall(ErgonP2Rules.MapX[9], ErgonP2Rules.MapY[8]);
                    }

                    if (ErFrame(d, 35, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.SunHowlEnd, s.x, s.y, 0, 1f);
                        ErgonCastStart(ErgonP2Rules.CastSun0, ErgonP2Rules.Sun0CastMs); // TARGET CASTING 34244 MainPattern_3 + NUMBERSET value
                        ErgonChain(ErgonP2Rules.ActE93);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE93:
                {
                    // every tick: SET DIRECTION TO 109122717; foxes at 100 / 700 / 1300 / 1900 / 2500 / 3000
                    int t = ErgonP2First(ErgonP2ObjRules.TargetDummy);

                    if (t >= 0 && Math.Abs(ErgonObjX(t) - s.x) > .5f)
                    {
                        v[ErgonRules.VFacing] = ErgonObjX(t) > s.x ? 1 : -1;
                    }

                    var y = ErgonP2Rules.MapY;
                    float[,] fox = { { 100, 0, 1 }, { 700, 10, 3 }, { 1300, 0, 5 }, { 1900, 10, 7 }, { 2500, 0, 9 } };

                    for (int n = 0; n < 5; n++)
                    {
                        if (pe < fox[n, 0] && e >= fox[n, 0])
                        {
                            ErgonP2MakeAtkFox(ErgonP2Rules.MapX[(int)fox[n, 1]], y[(int)fox[n, 2]]);
                        }
                    }

                    if (pe < 3000 && e >= 3000)
                    {
                        ErgonP2MakeAtkFox(ErgonP2Rules.MapX[0], 534);
                        ErgonChain(ErgonP2Rules.ActE94);
                        return true;
                    }

                    return false;
                }
                case ErgonP2Rules.ActE94:
                    if (ErFrame(d, 10, e, pe))
                    {
                        v[ErgonRules.VFacing] = -ErDir;
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE99);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE99:
                    if (ErFrame(d, 3, e, pe))
                    {
                        // f3: 400 < DISTANCE < 850, ZPOS < 280 -> ATTACK_27; TailSwingSun Body / Back / Bottom 130 % z -65
                        ErgonP2Ring(400, 850, 280, ErgonP2Rules.Attack27Bonus, -1);
                        ErgonP2Fx2(ErgonP2Main2Fx.TailSunBody, s.x, s.y + 1, -65, 1.3f);
                        ErgonP2Fx2(ErgonP2Main2Fx.TailSunBack, s.x, s.y - 1, -65, 1.3f);
                        ErgonP2Fx2(ErgonP2Main2Fx.TailSunBottom, s.x, s.y, -65, 1.3f);
                    }

                    if (ErFrame(d, 11, e, pe))
                    {
                        ErgonKillKind(ErgonP2ObjRules.TargetDummy);
                        ErgonChain(ErgonP2Rules.ActE95);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE95:
                case ErgonP2Rules.ActE102:
                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump01, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f); // f6 109119178 (none in this chain)
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonChain(id == ErgonP2Rules.ActE95 ? ErgonP2Rules.ActE96 : ErgonP2Rules.ActE103);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE96:
                case ErgonP2Rules.ActE103:
                {
                    ErgonP2Sun0Aim();

                    for (int r = 0; r < ErgonObjRules.Cap; r++)
                    {
                        if (ErgonObjKind(r) == ErgonP2ObjRules.WarnArc && ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.Aux] == 1)
                        {
                            ErgonObj[r * ErgonObjRules.Stride + ErgonObjRules.P0 + 5] = q[ErgonP2Rules.PSun0Angle] * 10; // follow the angle
                        }
                    }

                    if (pe < 2240 && e >= 2240)
                    {
                        ErgonChain(id == ErgonP2Rules.ActE96 ? ErgonP2Rules.ActE97 : ErgonP2Rules.ActE104);
                        return true;
                    }

                    return false;
                }
                case ErgonP2Rules.ActE97:
                case ErgonP2Rules.ActE104:
                    if (ErFrame(d, 3, e, pe))
                    {
                        // f3: 325 < DIST < 1200, CHECK ANGLE (atk_27_angle, 160, 0.29), ZPOS < 280 -> ATTACK_27; the sun balls in it -> AddCount
                        float ang = q[ErgonP2Rules.PSun0Angle] / 10f;
                        ErgonP2Ring(325, 1200, 280, ErgonP2Rules.Attack27Bonus, ang);

                        for (int i = 0; i < ErgonObjRules.Cap; i++)
                        {
                            if (ErgonObjKind(i) != ErgonP2ObjRules.SunBall0 || !ErgonP2SbLooping(i))
                            {
                                continue;
                            }

                            int dist = ErgonEngineDistance(ErgonObjX(i) - s.x, ErgonObjY(i) - s.y);

                            if (dist > 325 && dist < 1200 && ErgonAngleIn(ErgonEngineAngle(ErgonObjX(i) - s.x, ErgonObjY(i) - s.y), ang, 160))
                            {
                                ErgonP2SbAddCount(i);
                            }
                        }

                        ErgonSpawn(ErgonP2ObjRules.TailExp, s.x, s.y, 1, ang, 160);
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        q[ErgonP2Rules.PSun0Value]--; // UPDATE_PATTERN_VALUE

                        if (q[ErgonP2Rules.PSun0Value] != 0)
                        {
                            ErgonChain(id == ErgonP2Rules.ActE97 ? ErgonP2Rules.ActE98 : ErgonP2Rules.ActE93);
                            return true;
                        }
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct(); // value 0: no next action -> stand (Proc T15 takes it to E151)
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE98:
                    ErgonChain(ErgonP2Rules.ActE100); // f0 -> E100 at once
                    return true;
                case ErgonP2Rules.ActE100:
                {
                    int t = ErgonP2First(ErgonP2ObjRules.BreathDes);
                    v[ErgonRules.VFacing] = s.x <= ErgonP2Rules.MapCenterX ? 1 : -1; // every tick

                    if (t >= 0 && ErFrame(d, 5, e, pe))
                    {
                        ErgonMoveTo(d, 5, 7, new Vector2(ErgonObjX(t) + 200 * ErgonObjDir(t), ErgonObjY(t)), 0); // to breath_des + 200 x
                    }

                    if (ErFrame(d, 9, e, pe))
                    {
                        ErgonP2WarnBox(s.x, s.y + 150, 2000, 120, 0, 1100, 200, false);
                    }

                    if (ErFrame(d, 14, e, pe))
                    {
                        ErgonP2WarnBox(s.x, s.y - 150, 2000, 120, 0, 1500, 200, false);
                        ErgonP2Fx2Life(ErgonP2Main2Fx.Cast01SunLoop, s.x, s.y, 0, 1f, d.Start[16] - d.Start[14]); // ID CASTING, removed at f16
                    }

                    if (ErFrame(d, 16, e, pe) || ErFrame(d, 23, e, pe))
                    {
                        int sign = ErFrame(d, 16, e, pe) ? 1 : -1;
                        ErgonP2SunSlashAt(-50, 115 * sign, -1, .7f);
                        ErgonP2SunSlashAt(0, 150 * sign, 210, 1f);
                        ErgonP2SunSlashAt(-50, 185 * sign, -1, .7f);
                    }

                    if (t >= 0 && ErFrame(d, 29, e, pe))
                    {
                        ErgonMoveTo(d, 29, 31, new Vector2(ErgonObjX(t), ErgonObjY(t)), 0);
                    }

                    if (ErFrame(d, 35, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE101);
                        return true;
                    }

                    return false;
                }
                case ErgonP2Rules.ActE101:
                {
                    var c = ErRel(220, 0);

                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathCastSunStart, c.x, c.y, 60, 1f);
                    }

                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathCastSun, c.x, c.y, 60, 1f);
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        // f6: the sun balls in RECT 3000 x 100 not in AddCount -> AddCount
                        for (int i = 0; i < ErgonObjRules.Cap; i++)
                        {
                            if (ErgonObjKind(i) != ErgonP2ObjRules.SunBall0 || ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == ErgonP2ObjRules.SbAdd)
                            {
                                continue;
                            }

                            float fx = (ErgonObjX(i) - s.x) * ErDir, dy = ErgonObjY(i) - s.y;

                            if (fx >= 0 && fx <= 3000 && Math.Abs(dy) <= 50)
                            {
                                ErgonP2SbAddCount(i);
                            }
                        }
                    }

                    for (int f = 6; f <= 9; f++)
                    {
                        if (ErFrame(d, f, e, pe))
                        {
                            ErgonP2BodyRect(0, 3000, 120, 220, ErgonP2Rules.Attack27Bonus, false); // APPEND HIT every frame f6 .. f9
                        }
                    }

                    if (ErFrame(d, 7, e, pe))
                    {
                        var b = ErRel(265, 0);
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathSun, b.x, b.y, 85, 1.2f);
                        var f = ErRel(250, 0);
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathSunFloor, f.x, f.y, 0, 1.5f);
                    }

                    if (ErFrame(d, 8, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.BreathCastSunEnd, c.x, c.y, 60, 1f);
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE102);
                        return true;
                    }

                    return false;
                }
                // ---------------- sun main 1 ----------------
                case ErgonP2Rules.ActA28:
                    if (ErFrame(d, 1, e, pe))
                    {
                        q[ErgonP2Rules.PAtk1Count] = 0;
                        ErgonMoveTo(d, 1, 5, new Vector2(ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY), 0);
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump01, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 22, e, pe))
                    {
                        q[ErgonP2Rules.PMainStartSig] = ErgonP2Rules.MainSun1;
                        q[ErgonP2Rules.PSun1Value] = ErgonPartyCount() <= 1 ? 4 : 10;
                        ErgonSpawn(ErgonP2ObjRules.SunSphere1, ErgonP2Rules.MapCenterX, ErgonP2Rules.MapCenterY, 1);
                        int m = ErgonSpawn(ErgonP2ObjRules.PatMgr, s.x, s.y, 1);

                        if (m >= 0)
                        {
                            ErgonP2ObjState(m, 1);
                        }

                        ErgonChain(ErgonP2Rules.ActE142);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE142:
                    if (ErFrame(d, 3, e, pe))
                    {
                        if (++q[ErgonP2Rules.PAtk28Normal] < 2)
                        {
                            int pick = ErRr(17, 19);
                            ErgonChain(pick == 17 ? ErgonP2Rules.ActA17 : pick == 18 ? ErgonP2Rules.ActA18 : ErgonP2Rules.ActA19);
                        }
                        else
                        {
                            ErgonChain(ErgonP2Rules.ActE143);
                        }

                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE143:
                    if (ErFrame(d, 2, e, pe))
                    {
                        ErgonP2Fx2Life(ErgonP2Main2Fx.SunHowlLoop, s.x, s.y, 0, 1f, d.Start[18] - d.Start[2]);
                    }

                    if (ErFrame(d, 18, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.SunHowlEnd, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 20, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE142);
                        return true;
                    }

                    return false;
                // ---------------- the energy punishment ----------------
                case ErgonP2Rules.ActE32:
                    if (ErFrame(d, 6, e, pe))
                    {
                        ErgonP2Fx2(ErgonP2Main2Fx.Jump04, s.x, s.y, 0, 1f);
                    }

                    if (ErFrame(d, 10, e, pe))
                    {
                        ErgonChain(q[ErgonP2Rules.PCur] == 0 ? ErgonP2Rules.ActE33 : ErgonP2Rules.ActE34);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE33:
                case ErgonP2Rules.ActE34:
                    if (ErFrame(d, 19, e, pe))
                    {
                        // HermitErgonBig_BodyFront MAP (centre + 200, map_y_0) COVER 4 + GIANT_CLAW_ST; 109123138 GiantScratch (display)
                        ErgonP2Fx2(ErgonP2Main2Fx.HermitBig, ErgonP2Rules.MapCenterX + 200, ErgonP2Rules.MapY[0], 0, 1f);
                        float[,] sc = { { 844, 120, -1, 0, 500 }, { 844, 120, 1, 0, 750 }, { 800, -100, -1, 0, 900 }, { 1100, -70, 1, 0, 700 }, { 400, 0, 1, 1, 1700 } }; // FAILSCREEN-SPEC 6-3 #1-#5

                        for (int n = 0; n < sc.GetLength(0); n++)
                        {
                            ErgonSpawn(ErgonP2ObjRules.Scratch, sc[n, 0], sc[n, 1], (int)sc[n, 2], sc[n, 3], sc[n, 4]);
                        }

                    }

                    if (ErFrame(d, 20, e, pe))
                    {
                        ErgonChain(ErgonP2Rules.ActE154);
                        return true;
                    }

                    return false;
                case ErgonP2Rules.ActE154:
                    if (pe < 460 && e >= 460)
                    {
                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p))
                            {
                                DragonHit(p, ErgonP2Rules.PatternFailBonus, "ErgonP2Fail", id); // CHECK TIME EX 460 APPEND HIT (PATTERN_FAIL)
                            }
                        }
                    }

                    if (pe < 1000 && e >= 1000)
                    {
                        for (int n = -2; n <= 2; n++)
                        {
                            ErgonP2Fx2(ErgonP2Main2Fx.EndOfTime, ErgonP2Rules.MapCenterX + 300 * n, ErgonP2Rules.MapCenterY, 0, 1f);
                        }

                        ErgonP2Fx2(ErgonP2Main2Fx.MoonSphereExp14, ErgonP2Rules.MapCenterX, 100, 0, 1f);
                    }

                    if (ErFrame(d, 1, e, pe))
                    {
                        ErgonP2EnergyAdd(-30);
                    }

                    if (ErFrame(d, 18, e, pe))
                    {
                        q[ErgonP2Rules.PMainDuring] = 0; // INIT_MAIN_DURING
                        q[ErgonP2Rules.PMainKind] = 0;

                        if (q[ErgonP2Rules.PMiddle] == 1 && q[ErgonP2Rules.PMain] == 0)
                        {
                            q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B10;
                        }
                        else if (!(q[ErgonP2Rules.PMiddle] == 0 && q[ErgonP2Rules.PMain] == 0))
                        {
                            q[ErgonP2Rules.PProcOn] |= ErgonP2Rules.B11;
                        }
                    }

                    if (ErFrame(d, 19, e, pe))
                    {
                        q[ErgonP2Rules.PPunishing] = 0;
                        q[ErgonP2Rules.PHitWait] = 0;
                        EndErgonAct();
                        return true;
                    }

                    return false;
            }

            return false;
        }

        // boss-centred ring APPEND HIT: lo < DISTANCE < hi, ZPOS < zMax, (angle >= -900 -> CHECK ANGLE (angle, 160)); once per player per call
        void ErgonP2Ring(float lo, float hi, float zMax, float bonus, float angle)
        {
            var s = ErgonBossPx;

            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= zMax)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                int dist = ErgonEngineDistance(q.x - s.x, q.y - s.y);

                if (dist > lo && dist < hi && (angle < -900 || ErgonAngleIn(ErgonEngineAngle(q.x - s.x, q.y - s.y), angle, 160)))
                {
                    DragonHit(p, bonus, "ErgonP2Body", ErgonAiVar[ErgonRules.VAct]);
                }
            }
        }

        // sunslash 109122722 at the boss offset (ox forward, oy) with o:attack_range range (< 0 = animation_dummy 1) and object scale
        void ErgonP2SunSlashAt(float ox, float oy, float range, float scale)
        {
            var at = ErRel(ox, oy);
            ErgonSpawn(ErgonP2ObjRules.SunSlash, at.x, at.y, ErDir, range, scale);
        }

        // ---------------- object creation ----------------
        void ErgonP2MakeM1Ball(float x, float y, int arg)
        {
            int i = ErgonSpawn(ErgonP2ObjRules.M1Ball, x, y, 1, arg, x, y, x, y);

            if (i < 0)
            {
                return;
            }

            int b = i * ErgonObjRules.Stride;

            if (arg == 0 || arg == 3)
            {
                ErgonP2M1State(b, ErgonP2ObjRules.M1Start);
                Emit("ErgonP2Snd", ErgonAt(x, y), 11, -1); // Start R_ERGON_2ND_MOON_SPHERE_LOOP_START
                return;
            }

            // Split: ARG 1 +rr(100, 150), rr(-60, 60); 2 -rr(100, 150), rr(-60, 60); 5 +rr(100, 150), -60; 6 -rr(100, 150), +60
            float tx = x + (arg == 1 || arg == 5 ? 1 : -1) * ErRr(100, 150);
            float ty = arg == 5 ? y - 60 : arg == 6 ? y + 60 : y + ErRr(-60, 60);
            tx = Math.Max(ErgonP2Rules.MapX[0], Math.Min(ErgonP2Rules.MapX[10], tx)); // basic T1: outside the map -> map_x_0 / x_10 / y_0 / y_10
            ty = Math.Max(ErgonP2Rules.MapY[0], Math.Min(ErgonP2Rules.MapY[10], ty));
            ErgonObj[b + ErgonObjRules.P0 + 3] = (int)Math.Round(tx * 100);
            ErgonObj[b + ErgonObjRules.P0 + 4] = (int)Math.Round(ty * 100);
            ErgonP2M1State(b, ErgonP2ObjRules.M1Split);

            if (arg == 1)
            {
                Emit("ErgonP2Snd", ErgonAt(x, y), 1, -1); // R_ERGON_2ND_MOON_SPHERE_EXP
            }
        }

        void ErgonP2M1State(int b, int st)
        {
            ErgonObj[b + ErgonObjRules.Cur] = st;
            ErgonObj[b + ErgonObjRules.Aux] = TickIndex;
            ErgonObj[b + ErgonObjRules.Aux2] = 0;

            if (st == ErgonP2ObjRules.M1Exp || st == ErgonP2ObjRules.M1End || st == ErgonP2ObjRules.M1EndExp)
            {
                ErgonObj[b + ErgonObjRules.Cnt] = 0; // the per-state actions run on the next step
            }
        }

        void ErgonP2MakeM1SunFox(float doorX, float doorY, int yPos)
        {
            bool right = doorX >= ErgonP2Rules.MapCenterX;
            float x = right ? ErgonP2Rules.MapX[10] : ErgonP2Rules.MapX[0], tx = right ? ErgonP2Rules.MapX[0] : ErgonP2Rules.MapX[10];
            int dir = right ? -1 : 1;
            int f = ErgonSpawn(ErgonP2ObjRules.M1SunFox, x, doorY, dir, yPos, x, doorY, tx, doorY + yPos);

            if (f >= 0)
            {
                ErgonSpawn(ErgonP2ObjRules.FoxPath, x, doorY, dir, ErgonP2ObjRules.M1FoxSpeed, 1, tx, doorY + yPos); // 109123120 yellow
                Emit("ErgonP2Snd", ErgonAt(x, doorY), 7, -1); // R_ERGON_2ND_SUN_WOLF_APPEAR
            }
        }

        void ErgonP2MakeSunBall(float x, float y)
        {
            int i = ErgonSpawn(ErgonP2ObjRules.SunBall0, x, y, 1);

            if (i >= 0)
            {
                ErgonP2ObjState(i, ErgonP2ObjRules.SbStart);
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] = TickIndex;
                Emit("ErgonP2Snd", ErgonAt(x, y), 12, -1); // ERGON_2ND_SUN_SPHERE_LOOP_START
            }
        }

        void ErgonP2MakeAtkFox(float x, float y)
        {
            int dir = x > ErgonP2Rules.MapCenterX ? -1 : 1; // Basic: x > centre -> LEFT
            ErgonSpawn(ErgonP2ObjRules.AtkFox, x, y, dir);
        }

        bool ErgonP2SbLooping(int i)
        {
            int st = ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur];
            return st >= ErgonP2ObjRules.SbLoop0 && st <= ErgonP2ObjRules.SbLoop3;
        }

        void ErgonP2SbState(int i, int st)
        {
            ErgonP2ObjState(i, st);
            ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux2] = TickIndex;

            if (st == ErgonP2ObjRules.SbExp)
            {
                ErgonP2Var[ErgonP2Rules.PSun0Fail] = 1; // Exp ON SET UPDATE_FAIL
                ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Hit] = 0;
            }
        }

        // AddCount: current_count + 1 -> 1 Loop1, 2 Loop2, 3 Exp, else Loop2 (QA P2SOLVE: no count)
        void ErgonP2SbAddCount(int i)
        {
            if (ErgonQaEnv("PROJECT_DAWN_QA_ERGON_P2SOLVE") == "1")
            {
                return;
            }

            int b = i * ErgonObjRules.Stride;
            int c = ++ErgonObj[b + ErgonObjRules.Cnt];
            ErgonP2Var[ErgonP2Rules.PSun0Adds]++;
            ErgonP2SbState(i, c == 1 ? ErgonP2ObjRules.SbLoop1 : c == 3 ? ErgonP2ObjRules.SbExp : ErgonP2ObjRules.SbLoop2);
            Emit("ErgonP2Snd", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 13, -1); // SPHERE_LOOP
        }

        // ---------------- objects (kinds 63-78) ----------------
        bool ErgonP2Main2ObjStep(int i, int k, double ms, double pms, float x, float y)
        {
            int b = i * ErgonObjRules.Stride;
            var q = ErgonP2Var;

            switch (k)
            {
                case ErgonP2ObjRules.M1Ball:
                    ErgonP2M1BallStep(i, b, ms, x, y);
                    return true;
                case ErgonP2ObjRules.M1Mark:
                    ErgonP2M1MarkStep(i, b, ms, pms, x, y);
                    return true;
                case ErgonP2ObjRules.M1SunFox:
                    ErgonP2FoxRun(i, b, ms, pms, ErgonP2ObjRules.M1FoxIncomingMs, ErgonP2ObjRules.M1FoxSpeed, true);
                    return true;
                case ErgonP2ObjRules.MoonFox28:
                    ErgonP2FoxRun(i, b, ms, pms, ErgonP2ObjRules.MoonFox28IncomingMs, ErgonP2ObjRules.MoonFox28Speed, false);
                    return true;
                case ErgonP2ObjRules.SunBall0:
                    ErgonP2SunBallStep(i, b, ms, x, y);
                    return true;
                case ErgonP2ObjRules.TargetDummy:
                {
                    var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);

                    if (ms < ErgonP2ObjRules.DummyFollowMs && p != null && ErgonCanHit(p))
                    {
                        var at = ErgonPx(p.Position);
                        ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(at.x * 8);
                        ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(at.y * 8);
                    }

                    if (pms < ErgonP2ObjRules.DummyCheckMs && ms >= ErgonP2ObjRules.DummyCheckMs)
                    {
                        // StopFollowing 2060 (4160 after creation): sun balls 400 < DIST < 750 in Loop0 .. 3 -> AddCount
                        for (int n = 0; n < ErgonObjRules.Cap; n++)
                        {
                            if (ErgonObjKind(n) != ErgonP2ObjRules.SunBall0 || !ErgonP2SbLooping(n))
                            {
                                continue;
                            }

                            int dist = ErgonEngineDistance(ErgonObjX(n) - x, ErgonObjY(n) - y);

                            if (dist > 400 && dist < 750)
                            {
                                ErgonP2SbAddCount(n);
                            }
                        }
                    }

                    return true;
                }
                case ErgonP2ObjRules.AtkFox:
                {
                    if (pms < ErgonP2ObjRules.FoxLoopMs && ms >= ErgonP2ObjRules.FoxLoopMs)
                    {
                        ErgonP2WarnBox(x, y, 2000, 60, 0, 1800, 200, false); // Attack_0 f0 BOX 2000 x 60 TIME 1800 POST 200 (the fox's direction)
                        int w = ErgonP2LastOfKind(ErgonP2ObjRules.WarnBox);

                        if (w >= 0)
                        {
                            ErgonObj[w * ErgonObjRules.Stride + ErgonObjRules.Dir] = ErgonObjDir(i);
                        }
                    }

                    double at = ErgonP2ObjRules.FoxLoopMs + ErgonP2ObjRules.FoxSlashMs;

                    if (pms < at && ms >= at)
                    {
                        // f4: SHAKING 4 600, R_ERGON_2ND_SUN_CLAW_S, sunslash 0.6 (no ARG: attack_range 100)
                        ErgonSpawn(ErgonP2ObjRules.SunSlash, x, y, ErgonObjDir(i), 100, .6f);
                        Emit("ErgonP2Snd", ErgonAt(x, y), 23, -1);
                    }

                    double end = ErgonP2ObjRules.FoxLoopMs + ErgonP2ObjRules.FoxEndMs;

                    if (pms < end && ms >= end)
                    {
                        ErgonSpawn(ErgonP2ObjRules.MainFx, x, y - 30, ErgonObjDir(i), 100 + ErgonP2Main2Fx.SunChange, 1, 0,
                            ErgonP2Main2Fx.LifeMs[ErgonP2Main2Fx.SunChange]);
                        Emit("ErgonP2Snd", ErgonAt(x, y), 10, -1); // End: ERGON_2ND_SUN_WOLF_DISAPPEAR (its R_ twin), f0 DESTROY
                        ErgonKill(i);
                    }

                    return true;
                }
                case ErgonP2ObjRules.BreathDes:
                {
                    var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);

                    if (pms < 0 || ms < 1)
                    {
                        // Basic: BOX 3000 x 125 TIME 4500 POST 200 YELLOW (y follows) + BOX 3000 x 50 NO GAUGE (display rows of the client)
                    }

                    if (ms < ErgonP2ObjRules.DesFollowMs && p != null && ErgonCanHit(p))
                    {
                        ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(ErgonPx(p.Position).y * 8);
                    }

                    for (int n = 0; n < 4; n++)
                    {
                        double at = ErgonP2ObjRules.DesFollowMs + 500 + 200 * n;

                        if (pms < at && ms >= at)
                        {
                            float[] dy = { 290, 225, 160, 95 };
                            ErgonP2MakeAtkFox(ErgonP2Rules.MapX[0], y + dy[n]);
                            ErgonP2MakeAtkFox(ErgonP2Rules.MapX[10], y - dy[n]);
                        }
                    }

                    if (ms >= 4700)
                    {
                        ErgonKill(i); // PROJECT RULE: the row ends after its warning (4500 + 200); the original keeps it until the cleaner
                    }

                    return true;
                }
                case ErgonP2ObjRules.TailExp:
                    if (ms >= ErgonP2ObjRules.TailExpMs + 1500)
                    {
                        ErgonKill(i); // display only: the last ring (500 ms) + its boom
                    }

                    return true;
                case ErgonP2ObjRules.SunSphere1:
                    ErgonP2SphereStep(i, b, ms, x, y);
                    return true;
                case ErgonP2ObjRules.PatMgr:
                    ErgonP2PatMgrStep(i, b, x, y);
                    return true;
                case ErgonP2ObjRules.Tornado:
                    ErgonP2TornadoStep(i, b, ms, pms, x, y);
                    return true;
                case ErgonP2ObjRules.MoonAura28:
                    ErgonP2MoonAuraStep(i, b, ms);
                    return true;
                case ErgonP2ObjRules.FailGrab:
                {
                    var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);
                    float time = ErgonObjP(i, 0);

                    if (p != null && ms < time && p.Hp > 0)
                    {
                        p.StunTime = Math.Max(p.StunTime, FixedStep * 2); // BEGIN GRAB MAXTIME o:time
                    }

                    float[] hits = { 1980, 2250, 2350, 2640 };

                    for (int n = 0; n < hits.Length; n++)
                    {
                        if (pms < hits[n] && ms >= hits[n] && p != null && ErgonCanHit(p))
                        {
                            for (int r = 0; r < (n == 3 ? 5 : 1); r++)
                            {
                                DragonHit(p, ErgonP2Rules.FailGrabBonus, "ErgonP2FailGrab", ErgonObj[b + ErgonObjRules.Act]);
                            }
                        }
                    }

                    if (ms >= time + 300)
                    {
                        ErgonKill(i);
                    }

                    return true;
                }
                case ErgonP2ObjRules.Scratch:
                    if (ms >= 1 + ErgonObjP(i, 1) + ErgonP2ObjRules.ScratchShowMs)
                    {
                        ErgonKill(i);
                    }

                    return true;
                case ErgonP2ObjRules.Grab:
                {
                    var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);

                    if (p != null && p.Hp > 0 && ms < ErgonP2ObjRules.GrabMs)
                    {
                        p.StunTime = Math.Max(p.StunTime, FixedStep * 2);
                    }

                    if (ms >= ErgonP2ObjRules.GrabMs + ErgonP2ObjRules.TornadoRegrabMs)
                    {
                        ErgonKill(i); // 109123129 drop_object_dummy (3000 ms: no re-grab) ends with it
                    }

                    return true;
                }
            }

            return false;
        }

        int ErgonP2LastOfKind(int kind)
        {
            int best = -1, born = int.MinValue;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == kind && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Born] >= born)
                {
                    born = ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Born];
                    best = i;
                }
            }

            return best;
        }

        void ErgonP2M1BallStep(int i, int b, double ms, float x, float y)
        {
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = (TickIndex - ErgonObj[b + ErgonObjRules.Aux]) * 1000.0 / 60.0;
            int arg = (int)Math.Round(ErgonObjP(i, 0));

            switch (st)
            {
                case ErgonP2ObjRules.M1Start:
                    if (sms >= ErgonP2ObjRules.M1StartMs)
                    {
                        ErgonP2M1State(b, ErgonP2ObjRules.M1Loop); // f9 1500 -> Loop
                    }

                    return;
                case ErgonP2ObjRules.M1Split:
                {
                    float u = (float)Math.Min(1, sms / ErgonP2ObjRules.M1SplitMs);
                    float a = u * u; // ACCEL (PROJECT RULE: t^2, the stage-3 ball reading)
                    float ox = ErgonObjP(i, 1), oy = ErgonObjP(i, 2), tx = ErgonObjP(i, 3), ty = ErgonObjP(i, 4);
                    ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round((ox + (tx - ox) * a) * 8);
                    ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round((oy + (ty - oy) * a) * 8);

                    if (u >= 1)
                    {
                        ErgonP2M1State(b, ErgonP2ObjRules.M1Loop);
                    }

                    return;
                }
                case ErgonP2ObjRules.M1Exp:
                    if (ErgonObj[b + ErgonObjRules.Cnt] == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Cnt] = 1; // ON SET: ERGON_2ND_MOON_SPHERE_EXP, 109123103 ARG 1 + ARG 2
                        Emit("ErgonP2Snd", ErgonAt(x, y), 2, -1);
                        ErgonP2MakeM1Ball(x, y, 1);
                        ErgonP2MakeM1Ball(x, y, 2);
                    }

                    if (sms >= ErgonP2ObjRules.M1GoneMs)
                    {
                        ErgonKill(i);
                    }

                    return;
                case ErgonP2ObjRules.M1End:
                    if (ErgonObj[b + ErgonObjRules.Cnt] == 0)
                    {
                        ErgonObj[b + ErgonObjRules.Cnt] = 1;
                        Emit("ErgonP2Snd", ErgonAt(x, y), 2, -1);
                    }

                    if (sms >= ErgonP2ObjRules.M1GoneMs)
                    {
                        ErgonKill(i);
                    }

                    return;
                case ErgonP2ObjRules.M1EndExp:
                {
                    if (ErgonObj[b + ErgonObjRules.Cnt] == 0)
                    {
                        // ON SET: every damageable player -> 109119140 (MoonSlashAttackObject, bonus 100) = one hit each
                        ErgonObj[b + ErgonObjRules.Cnt] = 1;
                        Emit("ErgonP2Snd", ErgonAt(x, y), 2, -1);
                        ErgonP2Var[ErgonP2Rules.PE152Balls]++;

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p))
                            {
                                DragonHit(p, ErgonP2Rules.MoonSlashBonus, "ErgonP2M1EndExp", ErgonObj[b + ErgonObjRules.Act]);
                            }
                        }
                    }

                    if (ErgonObj[b + ErgonObjRules.Cnt] == 1 && sms >= 50)
                    {
                        // f1: one other 109123103 not in EndExp -> custom 5 (the chain; PROJECT RULE: the first row)
                        ErgonObj[b + ErgonObjRules.Cnt] = 2;

                        for (int n = 0; n < ErgonObjRules.Cap; n++)
                        {
                            if (n != i && ErgonObjKind(n) == ErgonP2ObjRules.M1Ball
                                && ErgonObj[n * ErgonObjRules.Stride + ErgonObjRules.Cur] != ErgonP2ObjRules.M1EndExp)
                            {
                                ErgonP2M1State(n * ErgonObjRules.Stride, ErgonP2ObjRules.M1EndExp);
                                break;
                            }
                        }
                    }

                    if (sms >= ErgonP2ObjRules.M1GoneMs)
                    {
                        ErgonKill(i);
                    }

                    return;
                }
                case ErgonP2ObjRules.M1EndWait:
                    return;
            }

            // Loop: T2 split_ball == 3 -> after rr(100, 300) ms Exp
            if (arg == 3)
            {
                if (ErgonObj[b + ErgonObjRules.Aux2] == 0)
                {
                    ErgonObj[b + ErgonObjRules.Aux2] = TickIndex + ErgonMsTicks(ErRr(100, 300));
                }
                else if (TickIndex >= ErgonObj[b + ErgonObjRules.Aux2])
                {
                    ErgonP2M1State(b, ErgonP2ObjRules.M1Exp);
                    return;
                }
            }

            // T0 / T1: a player D < 50, ZPOS < 150 carrying a 109123110 (Start / Loop) -> the aura AuraEnd + the ball End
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

                var pp = ErgonPx(p.Position);

                if (ErgonEngineDistance(pp.x - x, pp.y - y) >= ErgonP2ObjRules.M1BallR)
                {
                    continue;
                }

                ErgonP2AuraEnd(aura, p, x, y);
                ErgonP2Var[ErgonP2Rules.PAbsorbs]++;
                ErgonP2M1State(b, ErgonP2ObjRules.M1End);
                return;
            }
        }

        void ErgonP2M1MarkStep(int i, int b, double ms, double pms, float x, float y)
        {
            bool sun = ErgonObjP(i, 1) >= 1;
            var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);

            if (ms < ErgonP2ObjRules.MarkFollowMs && p != null && ErgonCanHit(p))
            {
                var at = ErgonPx(p.Position);
                ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(at.x * 8);
                ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(at.y * 8);
            }

            double exp = ErgonP2ObjRules.MarkExpMs;

            if (pms < exp && ms >= exp)
            {
                // MoonExp / SunExp ON SET: the balls within 350 (not EndWait) -> Exp (moon) / End (sun); f0 hit D < 350
                for (int n = 0; n < ErgonObjRules.Cap; n++)
                {
                    if (ErgonObjKind(n) != ErgonP2ObjRules.M1Ball || ErgonObj[n * ErgonObjRules.Stride + ErgonObjRules.Cur] == ErgonP2ObjRules.M1EndWait)
                    {
                        continue;
                    }

                    if (ErgonEngineDistance(ErgonObjX(n) - x, ErgonObjY(n) - y) < ErgonP2ObjRules.MarkR)
                    {
                        ErgonP2M1State(n * ErgonObjRules.Stride, sun ? ErgonP2ObjRules.M1End : ErgonP2ObjRules.M1Exp);
                    }
                }

                ErgonP2MarkHits(i, x, y, 0, ErgonP2ObjRules.MarkR, !sun);
                Emit("ErgonP2Snd", ErgonAt(x, y), 14, -1); // ERGON_2ND_GROUND_IMPACT_S
                ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, 1, 100 + (sun ? ErgonP2Main2Fx.StampSun25 : ErgonP2Main2Fx.StampMoon33), 1, 0,
                    ErgonP2Main2Fx.LifeMs[sun ? ErgonP2Main2Fx.StampSun25 : ErgonP2Main2Fx.StampMoon33]);
                ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, 1, 100 + (sun ? ErgonP2Main2Fx.StampSun01 : ErgonP2Main2Fx.StampMoon01), 1, 0,
                    ErgonP2Main2Fx.LifeMs[sun ? ErgonP2Main2Fx.StampSun01 : ErgonP2Main2Fx.StampMoon01]);
            }

            if (!sun)
            {
                // MoonExp f2 (500): 300 < D < 450; f6 (1500): 650 < D < 850 (+ SHAKING 3 400, MOON_EXP_S_ST / M_ST, ArcRing MoonBoom)
                if (pms < exp + 500 && ms >= exp + 500)
                {
                    ErgonP2MarkHits(i, x, y, 300, 450, true);
                    Emit("ErgonP2Snd", ErgonAt(x, y), 15, -1);
                }

                if (pms < exp + 1500 && ms >= exp + 1500)
                {
                    ErgonP2MarkHits(i, x, y, 650, 850, true);
                    Emit("ErgonP2Snd", ErgonAt(x, y), 16, -1);
                }
            }

            if (ms >= exp + (sun ? ErgonP2ObjRules.MarkSunGoneMs : ErgonP2ObjRules.MarkMoonGoneMs))
            {
                ErgonKill(i);
            }
        }

        // MoonExp / SunExp APPEND HIT: lo < D < hi (lo 0 = D < hi), ZPOS < 180, LAST ATTACKSUCCESS 0 (one hit per player per mark)
        void ErgonP2MarkHits(int i, float x, float y, float lo, float hi, bool moon)
        {
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p) || ErgonPz(p) >= 180)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);
                int d = ErgonEngineDistance(q.x - x, q.y - y);

                if ((lo <= 0 || d > lo) && d < hi)
                {
                    ErgonObjHit(i, p, ErgonP2Rules.TargetingBonus, moon ? "ErgonP2MoonMark" : "ErgonP2SunMark");
                }
            }
        }

        // the moonphasesunfox (sun = true: gives 109123110) / atk28_moonfox (gives 109123158): Incoming -> Dash to the far side
        void ErgonP2FoxRun(int i, int b, double ms, double pms, int incomingMs, int speed, bool sun)
        {
            if (ms < incomingMs)
            {
                return;
            }

            if (pms < incomingMs)
            {
                Emit("ErgonP2Snd", ErgonAt(ErgonObjX(i), ErgonObjY(i)), 5, -1); // Dash R_ERGON_2ND_WOLF_RUN
            }

            float sx = ErgonObjP(i, 1), sy = ErgonObjP(i, 2), tx = ErgonObjP(i, 3), ty = ErgonObjP(i, 4);
            float len = (float)Math.Sqrt((tx - sx) * (tx - sx) + (ty - sy) * (ty - sy));
            float u = (float)Math.Min(1, (ms - incomingMs) * speed / 1000.0 / Math.Max(1, len));
            float x = sx + (tx - sx) * u, y = sy + (ty - sy) * u;
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(x * 8);
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(y * 8);

            // T1 .. T4: each seat once (LIMIT 1), D <= 110, ZPOS < 50, no aura of that kind yet -> the aura on it
            foreach (var p in Players)
            {
                int bit = 1 << (p.Id & 31);

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || ErgonPz(p) >= 50 || (ErgonObj[b + ErgonObjRules.Cnt] & bit) != 0)
                {
                    continue;
                }

                if (sun ? ErgonP2AuraOf(p.Id) >= 0 : ErgonP2MoonAuraOf(p.Id) >= 0)
                {
                    continue;
                }

                var q = ErgonPx(p.Position);

                if (ErgonEngineDistance(q.x - x, q.y - y) > 110)
                {
                    continue;
                }

                ErgonObj[b + ErgonObjRules.Cnt] |= bit;

                if (sun)
                {
                    int a = ErgonSpawn(ErgonP2ObjRules.SunAura, q.x, q.y, 1, p.Id, ErgonP2ObjRules.AuraLifeMs, 1);

                    if (a >= 0)
                    {
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id;
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Cur] = 1;
                        ErgonP2Var[ErgonP2Rules.PAuras]++;
                        Emit("ErgonP2Snd", p.Position, 8, p.Id); // R_ERGON_2ND_SUN_WOLF_IMPACT + ABSORB + MOMENT MESSAGE Aura2
                    }
                }
                else
                {
                    int a = ErgonSpawn(ErgonP2ObjRules.MoonAura28, q.x, q.y, 1, p.Id);

                    if (a >= 0)
                    {
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id;
                        ErgonP2ObjState(a, 2); // basic -> MoonAuraStart
                        ErgonP2Var[ErgonP2Rules.PAuras]++;
                        Emit("ErgonP2Snd", p.Position, 17, p.Id); // R_ERGON_2ND_MOON_SPHERE_ABSORB + MOMENT MESSAGE Aura3
                    }
                }
            }

            if (u >= 1)
            {
                // arrival: SHAKING 6 500 + End (R_ERGON_2ND_MOON_WOLF_DISAPPEAR + AstralBodyChangeSun_00 / Moon_04), destroyed
                ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, ErgonObjDir(i), 100 + (sun ? ErgonP2Main2Fx.SunChange : ErgonP2Main2Fx.MoonChange), 1, 0,
                    ErgonP2Main2Fx.LifeMs[sun ? ErgonP2Main2Fx.SunChange : ErgonP2Main2Fx.MoonChange]);
                Emit("ErgonP2Snd", ErgonAt(x, y), 6, -1);
                ErgonKill(i);
            }
        }

        int ErgonP2MoonAuraOf(int id)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP2ObjRules.MoonAura28 && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] == id)
                {
                    return i;
                }
            }

            return -1;
        }

        void ErgonP2SunBallStep(int i, int b, double ms, float x, float y)
        {
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = ErgonP2StateMs(i);

            switch (st)
            {
                case ErgonP2ObjRules.SbStart:
                    if (sms >= ErgonP2ObjRules.SbStartMs)
                    {
                        ErgonP2SbState(i, ErgonP2ObjRules.SbLoop0);
                    }

                    return;
                case ErgonP2ObjRules.SbExp:
                    if (sms >= ErgonP2ObjRules.SbExpHitMs && ErgonObj[b + ErgonObjRules.Hit] == 0)
                    {
                        // z +200 ACCEL 1000 -> 100 REVERSE 300 -> R_ERGON_2ND_SUN_SPHERE_EXP, SunSphereExp_00 (BOTTOM) + _Front; T1 everyone, T2 destroy
                        ErgonObj[b + ErgonObjRules.Hit] = 1;
                        Emit("ErgonP2Snd", ErgonAt(x, y), 18, -1);
                        ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, 1, 100 + ErgonP2Main2Fx.SunSphereExp, 1, 0, ErgonP2Main2Fx.LifeMs[ErgonP2Main2Fx.SunSphereExp]);
                        ErgonSpawn(ErgonP2ObjRules.MainFx, x, y, 1, 100 + ErgonP2Main2Fx.SunSphereExpFront, 1, 0,
                            ErgonP2Main2Fx.LifeMs[ErgonP2Main2Fx.SunSphereExpFront]);

                        foreach (var p in Players)
                        {
                            if (ErgonCanHit(p))
                            {
                                DragonHit(p, ErgonP2Rules.SunBallBonus, "ErgonP2SunBall", ErgonObj[b + ErgonObjRules.Act]);
                            }
                        }

                        ErgonKill(i);
                    }

                    return;
                case ErgonP2ObjRules.SbEnd:
                    if (sms >= ErgonP2ObjRules.SbEndMs)
                    {
                        ErgonKill(i);
                    }

                    return;
            }
        }

        void ErgonP2SphereStep(int i, int b, double ms, float x, float y)
        {
            var q = ErgonP2Var;
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = ErgonP2StateMs(i);

            if (st == 0 && ms >= ErgonP2ObjRules.S1StartMs)
            {
                ErgonP2ObjState(i, 1); // f9 -> Loop0
                return;
            }

            if (st == 3)
            {
                if (sms >= ErgonP2ObjRules.S1EndMs)
                {
                    ErgonKill(i);
                }

                return;
            }

            if (st != 1)
            {
                return;
            }

            // T0: a player with a 109123158 in MoonAuraLoop (3) D < 100 -> value - 1, OBJECT SCALE -0.05, the aura MoonAuraEnd
            foreach (var p in Players)
            {
                if (p.Hp <= 0 || p.Departed || q[ErgonP2Rules.PSun1Value] <= 0)
                {
                    continue;
                }

                int a = ErgonP2MoonAuraOf(p.Id);

                if (a < 0 || ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Cur] != 3)
                {
                    continue;
                }

                var pp = ErgonPx(p.Position);

                if (ErgonEngineDistance(pp.x - x, pp.y - y) >= ErgonP2ObjRules.S1R)
                {
                    continue;
                }

                q[ErgonP2Rules.PSun1Value]--;
                q[ErgonP2Rules.PSun1Absorbs]++;
                ErgonObj[b + ErgonObjRules.Cnt]++; // OBJECT SCALE -0.05 each (client)
                Emit("ErgonP2Snd", ErgonAt(x, y), 19, -1); // ERGON_2ND_SUN_SPHERE_EXP (its R_ twin)
                // MoonAuraEnd: SUPER DAMAGE push +-1000 for 150 ms away from the sphere (left / right), AstralBodyChangeMoon_04, Aura00
                float dx = pp.x >= x ? 1 : -1;
                p.Position = ArenaMoveFor(p, p.Position, ErgonAt(pp.x + dx * 150, pp.y));
                ErgonP2ObjState(a, 4);
                ErgonSpawn(ErgonP2ObjRules.MainFx, pp.x, pp.y, 1, 100 + ErgonP2Main2Fx.MoonChange, 1, 0, ErgonP2Main2Fx.LifeMs[ErgonP2Main2Fx.MoonChange]);
                Emit("ErgonP2Snd", p.Position, 24, p.Id);
            }

            if (q[ErgonP2Rules.PSun1Value] == 0)
            {
                ErgonP2ObjState(i, 3); // T1 LIMIT 1 -> End
            }
        }

        void ErgonP2PatMgrStep(int i, int b, float x, float y)
        {
            var q = ErgonP2Var;
            int mt = ErgonObj[b + ErgonObjRules.Cur];
            double ms = ErgonP2StateMs(i), pms = ms - 1000.0 / 60.0;
            var mx = ErgonP2Rules.MapX;
            var my = ErgonP2Rules.MapY;

            switch (mt)
            {
                case 1:
                {
                    // MakeTornado0: 6 at 20 .. 100 ms (ARG 0, 100, 8000, 0 [, 1]); moon foxes at 0; dummy ergon at 5000
                    float[,] t = { { mx[0], my[0] + 20, 0 }, { mx[2], my[0] + 40, 1 }, { mx[4], my[0] + 20, 1 }, { mx[6], my[0] + 40, 1 },
                        { mx[8], my[0] + 20, 1 }, { mx[8] + 242, my[0] + 40, 0 } };

                    if (pms < 0 && ms >= 0)
                    {
                        ErgonP2MakeMoonFox28(mx[0], ErRr(my[6], my[7]), ErRr(-50, 50));
                        ErgonP2MakeMoonFox28(mx[10], ErRr(my[9], my[10]), ErRr(-50, 50));
                    }

                    for (int n = 0; n < 6; n++)
                    {
                        double at = n == 0 ? 20 : 20 * n;

                        if (pms < at && ms >= at)
                        {
                            ErgonSpawn(ErgonP2ObjRules.Tornado, t[n, 0], t[n, 1], 1, 0, 100, 8000, 0, t[n, 2]);
                        }
                    }

                    if (pms < 5000 && ms >= 5000)
                    {
                        ErgonP2DummyErgon();
                    }

                    break;
                }
                case 2:
                case 3:
                {
                    // MakeTornado1 / 2: 11 on a diagonal at 20 .. 200 ms (ARG 100, 100, 500, dir [, 1]); foxes at 3000; dummy ergon at 7000
                    bool second = mt == 3;
                    float[] ox = { -540, -360, -180, 0, 180, 360, 540, 720, 900, 1080, 1260 };
                    float[] oy = { 180, 120, 70, 0, -70, -120, -180, -240, -300, -360, -420 };

                    for (int n = 0; n < 11; n++)
                    {
                        double at = n == 0 ? 20 : 20 * n;

                        if (pms < at && ms >= at)
                        {
                            float tx = second ? mx[10] - ox[n] : mx[0] + ox[n];
                            ErgonSpawn(ErgonP2ObjRules.Tornado, tx, my[0] + oy[n], second ? -1 : 1, 100, 100, 500, second ? 1 : 0, n >= 1 && n <= 3 ? 1 : 0);
                        }
                    }

                    if (pms < 3000 && ms >= 3000)
                    {
                        if (second)
                        {
                            ErgonP2MakeMoonFox28(mx[6], my[0], ErRr(280, 320));
                            ErgonP2MakeMoonFox28(mx[10], my[6], ErRr(280, 320));
                        }
                        else
                        {
                            ErgonP2MakeMoonFox28(mx[0], my[4], 300);
                            ErgonP2MakeMoonFox28(mx[4], my[0], 300);
                        }
                    }

                    if (pms < 7000 && ms >= 7000)
                    {
                        ErgonP2DummyErgon();
                    }

                    break;
                }
            }

            if (ms >= ErgonP2ObjRules.MtMs)
            {
                if (q[ErgonP2Rules.PMainDuring] == 1)
                {
                    ErgonP2ObjState(i, mt == 1 ? 2 : mt == 2 ? 3 : 1); // MT0 -> MT1 -> MT2 -> MT0
                }
                else
                {
                    ErgonKill(i);
                }
            }
        }

        // 109123161: one tornado in Loop with exp_target == 1 (random) -> custom 2 (End)
        void ErgonP2DummyErgon()
        {
            int n = 0;

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP2ObjRules.Tornado && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == 2 && ErgonObjP(i, 4) >= 1)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return;
            }

            int pick = ErLr(0, n);

            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP2ObjRules.Tornado && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Cur] == 2 && ErgonObjP(i, 4) >= 1
                    && pick-- == 0)
                {
                    ErgonP2ObjState(i, 3);
                    return;
                }
            }
        }

        void ErgonP2MakeMoonFox28(float doorX, float doorY, int yPos)
        {
            bool right = doorX >= ErgonP2Rules.MapCenterX;
            float x = right ? ErgonP2Rules.MapX[10] : ErgonP2Rules.MapX[0], tx = right ? ErgonP2Rules.MapX[0] : ErgonP2Rules.MapX[10];
            int dir = right ? -1 : 1;
            int f = ErgonSpawn(ErgonP2ObjRules.MoonFox28, x, doorY, dir, yPos, x, doorY, tx, doorY + yPos);

            if (f >= 0)
            {
                ErgonSpawn(ErgonP2ObjRules.FoxPath, x, doorY, dir, ErgonP2ObjRules.MoonFox28Speed, 0, tx, doorY + yPos); // 109123120 purple
                Emit("ErgonP2Snd", ErgonAt(x, doorY), 4, -1); // R_ERGON_2ND_MOON_WOLF_APPEAR
            }
        }

        // atk28_tornado: Cur 0 = basic (SET SPEED until inside map_y_0), 1 Start 1140, 2 Loop (wait_time then SET SPEED; grab every 200 ms),
        //  3 End 1110. SET SPEED (x_axis, y_axis x 0.29) px/s, dir 1 = LEFT (x negative) -- units / sign 미확인 (sec-C2-c 6-4)
        void ErgonP2TornadoStep(int i, int b, double ms, double pms, float x, float y)
        {
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = ErgonP2StateMs(i);
            float vx = ErgonObjP(i, 0) * (ErgonObjP(i, 3) >= 1 ? -1 : 1), vy = ErgonObjP(i, 1) * .29f;
            float step = 1f / 60f;

            switch (st)
            {
                case 0:
                    if (y > ErgonP2Rules.MapY[0])
                    {
                        ErgonP2ObjState(i, 1); // T1: inside -> speed 0, custom 0 (Start)
                        Emit("ErgonP2Snd", ErgonAt(x, y), 25, -1); // R_ERGON_2ND_TORNADO_LOOP_START
                        return;
                    }

                    ErgonP2MoveRow(b, x + vx * step, y + vy * step);
                    return;
                case 1:
                    if (sms >= ErgonP2ObjRules.TornadoStartMs)
                    {
                        ErgonP2ObjState(i, 2);
                    }

                    return;
                case 3:
                    if (sms >= ErgonP2ObjRules.TornadoEndMs)
                    {
                        ErgonKill(i);
                    }

                    return;
            }

            // Loop: T3 CHECK TIME EX wait_time -> SET SPEED; T1 getY > map_y_10 + 100 -> End
            if (sms >= ErgonObjP(i, 2))
            {
                ErgonP2MoveRow(b, x + vx * step, y + vy * step);
            }

            if (y > ErgonP2Rules.MapY[10] + 100)
            {
                ErgonP2ObjState(i, 3);
                Emit("ErgonP2Snd", ErgonAt(x, y), 26, -1); // ERGON_2ND_TORNADO_LOOP_END
                return;
            }

            // T4 every 200 ms: a damageable player D < 140 without a 109123129 -> drop_object (grab 600 ms, then thrown) + 109123129 (3000 ms)
            if (Math.Floor(sms / ErgonP2ObjRules.TornadoGrabEvery) > Math.Floor(Math.Max(0, sms - 1000.0 / 60.0) / ErgonP2ObjRules.TornadoGrabEvery))
            {
                foreach (var p in Players)
                {
                    if (!ErgonCanHit(p) || ErgonP2GrabOf(p.Id) >= 0)
                    {
                        continue;
                    }

                    var q = ErgonPx(p.Position);

                    if (ErgonEngineDistance(q.x - x, q.y - y) < ErgonP2ObjRules.TornadoGrabR)
                    {
                        int g = ErgonSpawn(ErgonP2ObjRules.Grab, q.x, q.y, 1);

                        if (g >= 0)
                        {
                            ErgonObj[g * ErgonObjRules.Stride + ErgonObjRules.Aux] = p.Id;
                            ErgonP2Var[ErgonP2Rules.PTornadoGrabs]++;
                            Emit("ErgonP2Snd", p.Position, 27, p.Id); // ERGON_2ND_TORNADO_IMPACT + R_ERGON_2ND_TORNADO_WHIRL
                        }
                    }
                }
            }
        }

        void ErgonP2MoveRow(int b, float x, float y)
        {
            ErgonObj[b + ErgonObjRules.X8] = (int)Math.Round(x * 8);
            ErgonObj[b + ErgonObjRules.Y8] = (int)Math.Round(y * 8);
        }

        int ErgonP2GrabOf(int id)
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP2ObjRules.Grab && ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Aux] == id)
                {
                    return i;
                }
            }

            return -1;
        }

        void ErgonP2MoonAuraStep(int i, int b, double ms)
        {
            int st = ErgonObj[b + ErgonObjRules.Cur];
            double sms = ErgonP2StateMs(i);
            var p = ErgonP2PlayerById(ErgonObj[b + ErgonObjRules.Aux]);

            if (st == 4)
            {
                if (sms >= ErgonP2ObjRules.MoonAuraEndMs)
                {
                    ErgonKill(i);
                }

                return;
            }

            if (p == null || p.Hp <= 0 || p.Departed)
            {
                ErgonKill(i); // no player -> custom 0 (Wait); PROJECT RULE: the row ends (Wait only re-attaches to the same seat)
                return;
            }

            var q = ErgonPx(p.Position);
            ErgonP2MoveRow(b, q.x, q.y); // FOLLOWING

            if (st == 2 && sms >= ErgonP2ObjRules.MoonAuraStartMs)
            {
                ErgonP2ObjState(i, 3); // f19 -> MoonAuraLoop
            }

            // Start / Loop: a monster-team hit (not a status) -> MoonAuraDestroy
            if (ErgonP2Var[ErgonP2Rules.PHurt + (p.Id & 7)] > ErgonObj[b + ErgonObjRules.Born])
            {
                ErgonSpawn(ErgonP2ObjRules.MainFx, q.x, q.y, 1, 100 + ErgonP2Main2Fx.MoonChange, 1, 0, ErgonP2Main2Fx.LifeMs[ErgonP2Main2Fx.MoonChange]);
                ErgonKill(i);
            }
        }

        // ---------------- tests / QA ----------------
        // tests only (not in the snapshot, like ErgonAiHold): no HitCheck energy, so a pattern test is not cut by the punishment
        public bool ErgonP2EnergyHold;

        public void ForceErgonP2Energy(int value)
        {
            int e = ErgonP2Var[ErgonP2Rules.PCur] == 0 ? ErgonP2Rules.PEnergyMoon : ErgonP2Rules.PEnergySun;
            ErgonP2Var[e] = Math.Max(0, Math.Min(100, value));
        }

        public void ForceErgonP2Cur(int cur) => ErgonP2Var[ErgonP2Rules.PCur] = cur;

        public void ForceErgonP2SunBallAdd(int i) => ErgonP2SbAddCount(i);

        public void ForceErgonP2MoonAura(int id)
        {
            foreach (var p in Players)
            {
                if (p.Id == id && ErgonP2MoonAuraOf(id) < 0)
                {
                    var q = ErgonPx(p.Position);
                    int a = ErgonSpawn(ErgonP2ObjRules.MoonAura28, q.x, q.y, 1, id);

                    if (a >= 0)
                    {
                        ErgonObj[a * ErgonObjRules.Stride + ErgonObjRules.Aux] = id;
                        ErgonP2ObjState(a, 2);
                    }
                }
            }
        }
    }
}
