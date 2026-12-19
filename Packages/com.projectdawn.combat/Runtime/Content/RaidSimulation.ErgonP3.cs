#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    // 2026-12-12 p3 -- 은자 에르곤 극 3페이즈 ("조화를 이룬 자", ergon_phase_3.mob 109016920, Hermitage_Extreme_3.dgn 100003877, map 100011752).
    //  Spec: Research/ergon-extreme-20261211/p3/P3-SPEC.md (§2 arrival timetable), p3/sec-C3-flow-map-resources.md §1 (D2D, E21 / E22).
    //  Rebuilt from the Codex prototype in stages; this file = stage B1: the 2 -> 3 handover, the room, the arrival (3pchangecamera2 /
    //  3pchangeobject), the reveal (E21 Incomming_1_00, E22 Incomming_1_01) and the battle start. AI / normals / EX / end are later stages.
    //  State: ErgonP2Var (cleared on arrival, the P3 slots below), ErgonAiVar (VAct = the phase-3 .act id 3000+), ErgonObj rows (cracks) --
    //  all three are copied by DawnRaidTransport already, so no new wire fields.
    //  Action ids: 3000 + common, 3100 + [attack action definition] slot, 3200 + [etc action definition] index (E21 = 3221, E22 = 3222).
    //  Proven (sec-C3 §1-5): arrival 0 = the D2D arrival tick (Proc T16); 550 scope + arrow keys only (3pchangeobject f0); 5890 seats 0..3
    //   TELEPORT MAP (400 / 700 / 1000 / 1300 + rr(-50, 50), 386 + rr(-20, 20)), seat 0 TeleportVerticle_00, scope end + keys released
    //   (f49 = 5340 + the 550 CameraOn delay); 6000 E21 (Proc T17 CHECK TIME EX 6000); E21 f1 10000 SET BGM + incomming_camera custom_00 =
    //   scope + arrow keys again; f2 11000 TELEPORT MAP (773, 379, z 200), INTERPOLATION f2..f6 z -> 0 ACCEL, direction LEFT, NAME HIDE OFF;
    //   f3 11100 the body's DAMAGE BOX; f12 12000 crack_manager 109119012 (0, -100) + scope end + keys released; f15 17180 E22; E22 f31
    //   21820 CHANGE ACTION FILE STAY, Proc T3 / T6 / T11, SET NEUTRALIZE LIMIT 0; f32 21900 Gauge_Start + appendage 0 (taken +15 %).
    //   Last / E153 f14 2100 ms, E155 f16 2580 ms (its boss move CHECK TIME EX 450 = 27 ticks).
    //  PROJECT RULES (P3-SPEC §4): C3-1 the two lock windows; C3-2 seat = SeatInParty (party slot order, user decision 1), TeleportVerticle on
    //   seat 0 only; C3-3/4 the boss is hittable from E21 f3 (its DAMAGE BOX) although the neutralize gauge stays off until E22 f31 (VInit);
    //   C3-6 legion_retry_count = 0 (First notices); B3-1 taken-damage appendages add up: x (1 + sum / 100). The arrival spot inside the
    //   [dungeon start area] keeps the phase-1 / phase-2 rule (start + 10 px per id). Crack ring: cycle(v, a, b) = v wrapped into [a, b)
    //   (the ProtoTower reading); [SET CUSTOM ROTATE RANGE] 0 180 = a random draw angle 0..180 (reading).
    public static partial class ErgonP3Rules
    {
        public const int MobId = 109016920, DungeonId = 100003877, MapId = 100011752, FaceIndex = 2417;
        public const int ActStay = 3000, ActMove = 3001, ActNeutralize = 3002, ActLast = 3003, ActStayDummy = 3004, ActDashFront = 3005,
            ActDashBack = 3006, ActE21 = 3221, ActE22 = 3222;
        public const int RevealX = 773, RevealY = 379, RevealZ = 200; // E21 f2 TELEPORT MAP
        public const int SeatY = 386; // 3pchangeobject f49 B0..B3
        public static readonly int[] SeatX = { 400, 700, 1000, 1300 };
        // P3 slots in ErgonP2Var (the array is cleared on arrival)
        public const int PBattle = 30, PGauge = 31, PSeat0 = 32, PSeatTick = 33, PCrackOn = 34, PCrackNum = 35, PCrackTimer = 36, PCrackEnd = 37,
            PCrackBefore = 38, PCrackDist = 39, PCrackScale = 40, PCrackTick = 41, PCrackX = 42, PCrackY = 43, PHoldTick = 44;
        public const int HoldDelayTicks = 3, HoldMs = 1500; // target_box_holding HoldObject.act T2 CHECK TIME 50 -> BEGIN GRAB MAXTIME 1500
        public const int CrackGoneMs = 400; // time_bomb_incomming_boom T3 Delete_Effect_00.ani (4 fr 400 ms) at each 109119010, DESTROY
        public const int CrackNumMax = 20; // incomming_crack_manager.obj o:Crack_Num_Max
        public const int AppendageTaken0 = 15; // .mob c:Attack_Ex_Appendage_0 (E22 f32 DAMAGE REDUCE PERCENT -15)
        public const int NeutralizeTaken = 20; // Neutralize.act DAMAGE REDUCE PERCENT -20
        public const int NeutralizeMs = 15000; // Neutralize.act (neutralize_body.ani 200 x 75)

        public static readonly ErgonRules.Act[] Acts =
        {
            ErgonRules.NewAct(ActStayDummy, "ergon3_stay_dummy", "조화를 이룬 자", "120", true), // normal/stay_dummy.ani (RGBA a 0, no DAMAGE BOX)
            ErgonRules.NewAct(ActStay, "ergon3_stay", "조화를 이룬 자", "120x8", true), // normal/stay.ani 960
            ErgonRules.NewAct(ActMove, "ergon3_stay", "조화를 이룬 자", "120x8", true), // Move.act draws normal/stay.ani
            ErgonRules.NewAct(ActDashFront, "ergon3_dash_front", "조화를 이룬 자", "80x4", true), // normal/dash.ani 320
            ErgonRules.NewAct(ActDashBack, "ergon3_dash_back", "조화를 이룬 자", "80x4", true), // normal/dash_back.ani 320
            ErgonRules.NewAct(ActE21, "ergon3_incomming_1_00", "조화를 이룬 자 · 등장", "4000 1000 100x11 5000 80x2", hold: true), // 11260
            ErgonRules.NewAct(ActE22, "ergon3_incomming_1_01", "조화를 이룬 자 · 등장",
                "80x3 200 100x2 600 400 100 150 80x3 130 80x3 100 180 120 80x2 120 100x5 80 800 80x3 1000 80 120x16", hold: true), // 7800
            ErgonRules.NewAct(ActNeutralize, "ergon3_neutralize", "조화를 이룬 자 · 무력화", "200x75", hold: true), // 15000
            ErgonRules.NewAct(ActLast, "ergon3_last", "조화를 이룬 자", "100x3 200x16", hold: true), // last/last_body.ani 3500
        };

        // B2: the normal slots' tables live in RaidSimulation.ErgonP3NormalsA.cs (A0-A6 chains) / ErgonP3NormalsB.cs (A7-A12 chains),
        //  B3: ErgonP3Ex.cs. Ids: A n = 3100 + n, E n = 3200 + n (the .mob [attack / etc action definition] index).
        static ErgonRules.Act[][] tables;

        public static ErgonRules.Act Get(int id)
        {
            var all = tables ?? (tables = new[] { Acts, ActsNormalA, ActsNormalB, ActsEx, ActsEx01, ActsEx23, ActsEx45, ActsEx6, ActsEnd }); // 2026-12-12 p3 B3 / B4 (ActsEnd: ErgonP3End.cs)

            for (int t = 0; t < all.Length; t++)
            {
                var a = all[t];

                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i].Id == id)
                    {
                        return a[i];
                    }
                }
            }

            return null;
        }
    }

    // phase-3 ErgonObj row kinds (display rows that need the server RNG; RaidSimulation.ErgonObjects.cs routes them here)
    public static partial class ErgonP3Obj
    {
        // ranges: 200-219 intro + shared objects (ErgonP3Common.cs), 220-259 slots 0-6, 260-299 slots 7-12, 300-479 EX (ErgonP3Ex.cs header), 480-499 spare
        public const int First = 200, Crack = 200, CrackGone = 201, Last = 499; // 2026-12-12 p3 B3: 349 -> 499
    }

    public partial class RaidSimulation
    {
        const int ToFinal = 3, FinalPhase = 4;
        // arrival timetable (ms after the D2D arrival, P3-SPEC §2)
        public const int ErgonFinalWalkMs = 550, ErgonFinalSeatsMs = 5890, ErgonFinalE21Ms = 6000, ErgonFinalLock2From = 10000,
            ErgonFinalRevealMs = 11000, ErgonFinalHurtMs = 11100, ErgonFinalLock2To = 12000, ErgonFinalE22Ms = 17180, ErgonFinalBattleMs = 21820,
            ErgonFinalGaugeMs = 21900;
        public bool ErgonToFinal => IsErgon && ErgonP2Var[ErgonP2Rules.PPhase] == ToFinal;
        public bool ErgonPhase3 => IsErgon && ErgonP2Var[ErgonP2Rules.PPhase] == FinalPhase;
        public int ErgonFinalMs => ErgonPhase3 ? (int)((TickIndex - ErgonP2Var[ErgonP2Rules.PArrive]) * 1000L / 60) : -1;
        // the reveal / incoming before E22 f31 (no AI, no neutralize gauge)
        public bool ErgonFinalIntro => ErgonPhase3 && ErgonP2Var[ErgonP3Rules.PBattle] == 0;
        // the body has no DAMAGE BOX before E21 f3 (Stay_Dummy, E21 f0..f2)
        public bool ErgonFinalNoBody => ErgonPhase3 && ErgonFinalMs < ErgonFinalHurtMs;
        // the two arrow-keys-only windows (3pchangeobject f0 .. f49, incomming_camera custom_00 .. E21 f12)
        public bool ErgonFinalLocked => ErgonPhase3 && ((ErgonFinalMs >= ErgonFinalWalkMs && ErgonFinalMs < ErgonFinalSeatsMs)
            || (ErgonFinalMs >= ErgonFinalLock2From && ErgonFinalMs < ErgonFinalLock2To));
        public int ErgonFinalSeat0 => ErgonPhase3 ? ErgonP2Var[ErgonP3Rules.PSeat0] - 1 : -1; // player id of seat 0 (TeleportVerticle), -1 none
        public int ErgonFinalSeatTick => ErgonP2Var[ErgonP3Rules.PSeatTick];
        // the attack slot running (3100 + slot), -1 otherwise (stage B2)
        public int ErgonFinalSlot => ErgonPhase3 && ErgonAiVar[ErgonRules.VAct] >= 3100 && ErgonAiVar[ErgonRules.VAct] < 3200 ? ErgonAiVar[ErgonRules.VAct] - 3100 : -1;
        // c:Attack_Ex_Gauge 0..100 (stage B3)
        public int ErgonExGauge => 0;
        public int ErgonFinalAction => ErgonAiVar[ErgonRules.VAct] >= 0 ? ErgonAiVar[ErgonRules.VAct]
            : ErgonAiVar[ErgonRules.VWalking] != 0 ? ErgonP3Rules.ActMove : ErgonP3Rules.ActStay;
        public float ErgonFinalSeconds => ErgonAiVar[ErgonRules.VAct] >= 0 ? (TickIndex - ErgonAiVar[ErgonRules.VTick]) * FixedStep : TickIndex * FixedStep;
        // taken-damage multiplier: appendage 0 (+15 % from E22 f32) + Neutralize.act (+20 %), added (PROJECT RULE B3-1)
        public float ErgonFinalTakenRate => 1f + (ErgonP3TakenAppendage /* 2026-12-12 p3 B3: appendages 0..3 (15 / 25 / 40 / 60), ErgonP3Ex.cs */
            + (ErgonAiVar[ErgonRules.VAct] == ErgonP3Rules.ActNeutralize ? ErgonP3Rules.NeutralizeTaken : 0)) / 100f;

        // ---------------- 2 -> 3 handover ----------------
        bool ErgonBeginFinalShift()
        {
            if (!ErgonPhase2 || Boss.Hp > 0) return false;
            ErgonP2Var[ErgonField.GiantDeath] = ErgonGiant && ErgonGiantMs < 89580 ? 1 : 0;
            ErgonPhaseTwoDefeated();
            ErgonP2Var[ErgonP2Rules.PPhase] = ToFinal;
            ErgonP2Var[ErgonP2Rules.PShiftTick] = TickIndex;
            Zones.Clear();
            _hitTargets.Clear();
            ClearErgonObjects();
            Boss.Stagger = 0f;
            ErgonAiVar = NewErgonAiVar();
            BeginErgonAct(ErgonP2Rules.ActLast, false);
            Emit("ErgonPhaseShift", Boss.Position, 3, -1);
            return true;
        }

        // Last / E153 f14 (2100 ms = 126 ticks) or E155 f16 (2580 ms = 155 ticks): FOREST OF AWAKENING HARD DIRECT MOVE NEXT PHASE
        bool StepErgonFinalShift()
        {
            var q = ErgonP2Var;
            int elapsed = TickIndex - q[ErgonP2Rules.PShiftTick];
            if (elapsed * 1000 >= 640 * 60 && ErgonP2Light) // Last f4: sun -> moon behind the fade
            {
                q[ErgonP2Rules.PLight] = 0;
                Emit("ErgonPhaseShiftMap", Boss.Position, ErgonP2Rules.MapId, -1);
            }
            if (ErgonGiantLast && elapsed == 27) Boss.Position = ErgonAt(784, 184); // E155 CHECK TIME EX 450 -> MOVE (784, 184)
            if (elapsed < (ErgonGiantLast ? 155 : 126)) return false;
            Elapsed += FixedStep;
            PlaceErgonPhase3();
            return true;
        }

        void PlaceErgonPhase3()
        {
            var q = ErgonP2Var;
            Array.Clear(q, 0, q.Length);
            q[ErgonP2Rules.PPhase] = FinalPhase;
            q[ErgonP2Rules.PArrive] = TickIndex;
            ErgonAiVar = NewErgonAiVar();
            ClearErgonObjects();
            Zones.Clear();
            _hitTargets.Clear();
            Boss.MaxHp = Boss.Hp = ErgonBossHp(); // RaidBalance.ErgonBossHp(phase 3) = the 55400 share
            Boss.Stagger = 0f;
            Boss.Position = ErgonAt(ErgonGeo3.SpawnX, ErgonGeo3.SpawnY); // [monster] 109016920 944 353 [fixed] [boss]
            ErgonAiVar[ErgonRules.VFacing] = -1;
            BeginErgonAct(ErgonP3Rules.ActStayDummy, false); // [waiting action] Stay_Dummy (invisible) + Proc T0 NAME HIDE ON
            Boss.PatternName = ErgonP3Name;

            foreach (var p in Players)
            {
                p.Position = ErgonAt(ErgonGeo3.StartX + 10f * p.Id, ErgonGeo3.StartY);
                p.Facing = 1;

                if (p.Hp > 0f && !p.Departed)
                {
                    p.Hp = p.MaxHp; // [direct move keep state] HP / MP 0 (the phase-2 reading)
                    p.Mp = p.MaxMp;
                }
            }

            Emit("ErgonPhase3Start", Boss.Position, ErgonP3Rules.DungeonId, -1);
        }

        const string ErgonP3Name = "조화를 이룬 자"; // <7::Ergon_phase_3_Name_109016920>

        // ---------------- per tick (UpdateErgonAi when ErgonPhase3) ----------------
        void UpdateErgonFinalAi()
        {
            var q = ErgonP2Var;
            int ms = ErgonFinalMs;
            int prev = (int)((TickIndex - q[ErgonP2Rules.PArrive] - 1) * 1000L / 60);

            if (prev < ErgonFinalSeatsMs && ms >= ErgonFinalSeatsMs)
            {
                ErgonFinalSeats();
            }

            if (prev < ErgonFinalE21Ms && ms >= ErgonFinalE21Ms && ErgonAiVar[ErgonRules.VAct] == ErgonP3Rules.ActStayDummy)
            {
                BeginErgonAct(ErgonP3Rules.ActE21, false); // Proc T17 CHECK TIME EX 6000 -> SET CUSTOM ACTION 21
            }

            if (q[ErgonP3Rules.PBattle] != 0) ErgonHeldBreak();
            StepErgonP3Proc(); // 2026-12-12 p3 B3: Proc EX scheduler (ErgonP3Ex.cs), before the lua
            StepErgonP3Wipe(); // 2026-12-12 p3 B4: Proc T14 -> End_00 (ErgonP3End.cs)
            StepErgonFinalThink(); // B2: action.lua (ErgonP3Common.cs)
            StepErgonP3Act();
            StepErgonMove(ErgonActMs); // the INTERPOLATION moves of the phase-3 chains (ErgonMoveTo)
            StepErgonCracks();
            StepErgonP3Players(); // B2: stack gauge decay / slow (ErgonP3Common.cs)
            StepErgonP3Sphere(); // 2026-12-12 p3 B3: stack-full sphere / void bullets (ErgonP3Sphere.cs)

            if (q[ErgonP3Rules.PHoldTick] != 0 && TickIndex == q[ErgonP3Rules.PHoldTick])
            {
                ErgonFinalHold();
            }
            UpdateErgonObjects();
        }

        // 3pchangeobject f49: WHICH PLAYER (alive) seat 0..3 TELEPORT MAP; TeleportVerticle_00 in the seat-0 branch only
        void ErgonFinalSeats()
        {
            var q = ErgonP2Var;

            foreach (var p in Players)
            {
                if (p.Departed || p.Hp <= 0f)
                {
                    continue;
                }

                int seat = SeatInParty(p);

                if (seat < 0 || seat >= ErgonP3Rules.SeatX.Length)
                {
                    continue;
                }

                p.Position = ErgonAt(ErgonP3Rules.SeatX[seat] + ErRr(-50, 50), ErgonP3Rules.SeatY + ErRr(-20, 20));

                if (seat == 0)
                {
                    q[ErgonP3Rules.PSeat0] = p.Id + 1;
                    q[ErgonP3Rules.PSeatTick] = TickIndex;
                }

                Emit("ErgonFinalSeat", p.Position, seat, p.Id);
            }
        }

        void StepErgonP3Act()
        {
            var v = ErgonAiVar;
            int id = v[ErgonRules.VAct];
            var d = ErgonP3Rules.Get(id);

            if (d == null)
            {
                return;
            }

            double e = ErgonActMs, pe = ErgonPreviousActMs;

            switch (id)
            {
                case ErgonP3Rules.ActE21:
                    if (ErFrame(d, 2, e, pe))
                    {
                        Boss.Position = ErgonAt(ErgonP3Rules.RevealX, ErgonP3Rules.RevealY); // TELEPORT MAP (773, 379, 200), z -> 0 over f2..f6
                        v[ErgonRules.VFacing] = -1; // SET DIRECTION LEFT
                        Emit("ErgonFinalReveal", Boss.Position, 3, -1);
                    }

                    if (ErFrame(d, 12, e, pe))
                    {
                        ErgonCrackManagerStart(); // T3 B3 109119012 (0, -100)
                    }

                    if (ErFrame(d, 15, e, pe))
                    {
                        BeginErgonAct(ErgonP3Rules.ActE22, false); // T2 SET CUSTOM ACTION 22
                    }

                    break;
                case ErgonP3Rules.ActE22:
                    if (ErFrame(d, 31, e, pe))
                    {
                        // T12 B13: CHANGE ACTION FILE STAY, PATTERN UI x 2, Proc T3 / T6 / T11 on, SET NEUTRALIZE LIMIT 0
                        ErgonP2Var[ErgonP3Rules.PBattle] = TickIndex;
                        v[ErgonRules.VInit] = 1;
                        // T6 B7 timebomb_incomming -> custom 1 (Boom): f0 T3 every 109119009 / 109119301 / 109119010 -> Delete_Effect_00 + DESTROY,
                        //  T0 109119015 target_box_holding on every character (its grab 50 ms later)
                        ErgonCracksGone();
                        ErgonP2Var[ErgonP3Rules.PHoldTick] = TickIndex + ErgonP3Rules.HoldDelayTicks;
                        Emit("ErgonFinalFight", Boss.Position, 3, -1);
                        ErgonP3ProcStart(); // 2026-12-12 p3 B3: Proc T3 / T6 / T11 on (ErgonP3Ex.cs)
                    }

                    if (ErFrame(d, 32, e, pe))
                    {
                        ErgonP2Var[ErgonP3Rules.PGauge] = TickIndex; // Gauge_Start + appendage 0 (taken +15 %)
                        ErgonP3GaugeStart(); // 2026-12-12 p3 B3: grade 1, Saved_Num 1, appendage mask bit 0 (ErgonP3Ex.cs)
                    }

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct(); // -> [waiting action] STAY = Stay.act
                        Boss.PatternName = ErgonP3Name;
                    }

                    break;
                case ErgonP3Rules.ActNeutralize:
                    ErgonP3NeutralizeStep(d, e, pe); // 2026-12-12 p3 B4: f2 groggy, f74 Last_Neutralize (ErgonP3End.cs)

                    if (e >= d.TotalMs)
                    {
                        EndErgonAct();
                        Boss.PatternName = ErgonP3Name;
                    }

                    break;
                default:
                    // B2 / B3: the normal chains and the EX (ErgonP3NormalsA.cs / ErgonP3NormalsB.cs / ErgonP3Ex.cs)
                    if (!ErgonP3NormalAStep(id, d, e, pe) && !ErgonP3NormalBStep(id, d, e, pe) && !ErgonP3ExStep(id, d, e, pe) && e >= d.TotalMs && !d.Loop)
                    {
                        EndErgonAct(); // an act with no own step: its BASE ANI end -> [waiting action]
                    }

                    break;
            }
        }

        // ---- incomming_crack_manager 109119012 (Crack_Manager.act): CHECK TIME 50, first at Timer_Base 500 ms, then x 0.9 each ----
        void ErgonCrackManagerStart()
        {
            var q = ErgonP2Var;
            var b = ErgonBossPx;
            q[ErgonP3Rules.PCrackOn] = 1;
            q[ErgonP3Rules.PCrackTick] = TickIndex;
            q[ErgonP3Rules.PCrackNum] = 0;
            q[ErgonP3Rules.PCrackTimer] = 500000; // o:Timer_Base x 1000
            q[ErgonP3Rules.PCrackEnd] = TickIndex * 1000 / 60 + 500; // o:Time_End = Timer_Base + dungeonTime() (ms)
            q[ErgonP3Rules.PCrackScale] = 100;
            q[ErgonP3Rules.PCrackBefore] = 0;
            q[ErgonP3Rules.PCrackDist] = 400;
            q[ErgonP3Rules.PCrackX] = (int)Math.Round(b.x); // [POS] 0 -100 0 (x 0 needs no mirror)
            q[ErgonP3Rules.PCrackY] = (int)Math.Round(b.y) - 100;
        }

        void StepErgonCracks()
        {
            var q = ErgonP2Var;

            if (q[ErgonP3Rules.PCrackOn] == 0)
            {
                return;
            }

            int since = TickIndex - q[ErgonP3Rules.PCrackTick];

            if (since <= 0 || since % 3 != 0) // CHECK TIME 50 (3 ticks at 60 Hz)
            {
                return;
            }

            int now = TickIndex * 1000 / 60;

            if (now >= q[ErgonP3Rules.PCrackEnd])
            {
                // Crack_Update: Timer_Base x 0.9, Time_End, Crack_Num + 1, Scale + 5, Angle_Base = cycle(rr(before, before + 90), -30, 210),
                //  before = angle + 60, distance + 20, Crack_X / Y = distance (cos a, -sin a)
                int timer = (int)(q[ErgonP3Rules.PCrackTimer] * 9L / 10);
                q[ErgonP3Rules.PCrackTimer] = timer;
                q[ErgonP3Rules.PCrackEnd] = timer / 1000 + now;
                q[ErgonP3Rules.PCrackNum]++;
                q[ErgonP3Rules.PCrackScale] += 5;
                int before = q[ErgonP3Rules.PCrackBefore];
                int angle = ErRr(before, before + 90);
                angle = ((angle + 30) % 240 + 240) % 240 - 30;
                q[ErgonP3Rules.PCrackBefore] = angle + 60;
                q[ErgonP3Rules.PCrackDist] += 20;
                double rad = angle * Math.PI / 180.0;
                float cx = (float)(q[ErgonP3Rules.PCrackDist] * Math.Cos(rad)), cy = (float)(q[ErgonP3Rules.PCrackDist] * -Math.Sin(rad));
                int dir = ErgonAiVar[ErgonRules.VFacing] < 0 ? -1 : 1; // the manager faces the boss direction; children mirror x
                ErgonSpawn(ErgonP3Obj.Crack, q[ErgonP3Rules.PCrackX] + dir * cx, q[ErgonP3Rules.PCrackY] + cy, dir,
                    q[ErgonP3Rules.PCrackScale], ErRr(0, 180));
            }

            if (q[ErgonP3Rules.PCrackNum] > ErgonP3Rules.CrackNumMax)
            {
                q[ErgonP3Rules.PCrackOn] = 0; // T2 B2 DESTROY (the cracks stay: SET TOP PARENT = the boss)
            }
        }

        void ErgonCracksGone()
        {
            for (int i = 0; i < ErgonObjRules.Cap; i++)
            {
                if (ErgonObjKind(i) == ErgonP3Obj.Crack)
                {
                    ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.K] = ErgonP3Obj.CrackGone;
                    ErgonObj[i * ErgonObjRules.Stride + ErgonObjRules.Born] = TickIndex;
                }
            }
        }

        // HoldObject.act T2 (LIMIT 1, CHECK TIME 50, IS DAMAGE ENABLE): BEGIN GRAB MAXTIME 1500 USE ORI POS on each character
        //  (the darkening COLOR CHANGE EFFECT is drawn by the client; its T1 109119017 target box is stage B2)
        void ErgonFinalHold()
        {
            foreach (var p in Players)
            {
                if (!ErgonCanHit(p))
                {
                    continue;
                }

                p.StunTime = Math.Max(p.StunTime, ErgonP3Rules.HoldMs / 1000f);
                Emit("ErgonFinalHold", p.Position, ErgonP3Rules.HoldMs, p.Id);
            }
        }

        // phase-3 rows: true = keep (RaidSimulation.ErgonObjects.cs)
        bool ErgonP3ObjStep(int i, int k)
        {
            switch (k)
            {
                case ErgonP3Obj.Crack:
                    return true; // crack_start 1480 -> crack_loop until the E22 f31 boom
                case ErgonP3Obj.CrackGone:
                    return ErgonObjMs(i) < ErgonP3Rules.CrackGoneMs;
            }

            // B2: shared objects (ErgonP3Common.cs), then the slot files; B3: EX
            int r = ErgonP3CommonObjStep(i, k);

            if (r < 0) r = ErgonP3NormalAObjStep(i, k);
            if (r < 0) r = ErgonP3NormalBObjStep(i, k);
            if (r < 0) r = ErgonP3ExObjStep(i, k);
            return r > 0;
        }

        // ON SET ACTION of the phase-3 actions (ErgonActEnter)
        void ErgonP3ActEnter(int id)
        {
            if (id == ErgonP3Rules.ActE21)
            {
                Boss.PatternName = ErgonP3Name;
            }

            ErgonP3NormalAEnter(id);
            ErgonP3NormalBEnter(id);
            ErgonP3ExEnter(id);
        }

        // the neutralize break (ErgonBreak)
        void FinalNeutralize()
        {
            BeginErgonAct(ErgonP3Rules.ActNeutralize, false);
        }

        public static readonly DragonGeo ErgonGeo3 = new DragonGeo
        {
            MapW = 1568f, CentreX = 784f, CentreY = 365f, // the project's world anchor of all Ergon maps (same as ErgonGeo / ErgonGeo2)
            MinX = DungeonRooms.ErgonPhase3.MinX, MaxX = DungeonRooms.ErgonPhase3.MaxX,
            MinY = DungeonRooms.ErgonPhase3.MinY, MaxY = DungeonRooms.ErgonPhase3.MaxY,
            StartX = DungeonRooms.ErgonPhase3.PointX("start"), StartY = DungeonRooms.ErgonPhase3.PointY("start"),
            SpawnX = DungeonRooms.ErgonPhase3.PointX("boss"), SpawnY = DungeonRooms.ErgonPhase3.PointY("boss"),
            Room = DungeonRooms.ErgonPhase3
        };
    }
}
