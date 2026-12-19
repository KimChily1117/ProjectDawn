#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v80 예정된 멸망 success branch (fire_clear_1 -> fire_clear_3 -> fire_clear_4), source + original footage.
    //  fire_clear_1.act (10800 ms): the boss TELEPORTs to the parrying object (TARGET -150, 0, z60) and follows it; the object
    //   goes to customparryingobject activate.act: MOVE_BACK OFFSET 100*move_dir 500 ms ACCEL (move_dir 1, dir RIGHT).
    //   Basic.ani delays 4000/1000/4000/1000/50/50: CUSTOM PARRYING APPENDAGE at frame 0 (0 ms) and frame 2 (5000 ms),
    //   frame 4 (10000 ms) END GRAB, frame 5 (10050 ms) SUPER DAMAGE PUSH VELOCITY 500*move_dir for 500 ms,
    //   end.act: custom_parrying_success_count >= 2 -> damagebuffobject 30000 ms, final damage +20 %.
    //   fire_clear_1 f200 (10000 ms): success_count >= 1 -> fire_clear_3, else fire_clear_2.
    //  APPENDAGE: PLAY TIME 2000, CHANCE 4, SUCCESS START OFF SET rr(30,60), SUCCESS RATE 30,
    //   INPUT PLAY TIME 2500, INPUT MAX COUNT 1000, INPUT INCREASE COUNT 150, INPUT DECREASE COUNT 20.
    //   Original footage (nabel.mp4 6:01, 30 fps): the cursor sweeps the 202 px bar left->right in 500 ms and back in 500 ms
    //   (= PLAY TIME / CHANCE per pass), the green zone sits at 39 % with 30 % width; the X press ends the timing bar and the
    //   Space gauge starts at once; the gauge rises ~30 px (150/1000) per press and falls ~594/1000 per second (20 per 33 ms).
    //  A press outside the green zone may be retried: CHANCE 4 = presses per round (user confirmation 2026-11-09).
    //  Not implemented (no source yet): SET X SPEED 20 drift (unit unknown), fire_clear_2 punches, the fire_clear_4 shield check.
    public partial class RaidSimulation
    {
        // NabelClearQ: 0 activate tick, 1 phase (0 idle, 1 timing, 2 input, 3 done), 2 phase tick, 3 window %, 4 gauge,
        //  5 round, 6 success count, 7 step (0 none, 1 fire_clear_1, 3 fire_clear_3, 4 fire_clear_4), 8 step tick, 9 push-until tick, 10 grabbed id, 11 X presses used,
        //  12 next fire_clear_2 event. Steps also: 2 fire_clear_2, 6 fire_clear_0 (fail branch) running.
        public int[] NabelClearQ = NewClearQ();

        static int[] NewClearQ() => new[] { -1, 0, 0, 0, 0, 0, 0, 0, 0, -1, -1, 0, 0 };
        public const int NabelClearChances = 4,
            NabelClearPassMs = 500,
            NabelClearTimingMs = 2000,
            NabelClearInputMs = 2500,
            NabelClearGaugeMax = 1000,
            NabelClearGaugeUp = 150,
            NabelClearGaugeDown = 20,
            NabelClearWindowWidth = 30;
        public int NabelClearGrabbed => NabelClearQ[7] == 1 ? NabelClearQ[10] : -1;
        public int NabelClearQtePhase => NabelClearQ[7] == 1 ? NabelClearQ[1] : 0;
        public int NabelClearQteRound => NabelClearQ[5];
        public int NabelClearQteWindow => NabelClearQ[3];
        public int NabelClearQteGauge => NabelClearQ[4];
        public int NabelClearSuccessCount => NabelClearQ[6];
        public int NabelClearChancesLeft => NabelClearChances - NabelClearQ[11];

        int ClearMs(int fromTick) => (int)Math.Round((TickIndex - fromTick) * FixedStep * 1000f);

        // 0..1 along the bar: pass k (500 ms) runs left->right when k is even, right->left when odd.
        public float NabelClearCursor
        {
            get
            {
                int t = Math.Max(0, ClearMs(NabelClearQ[2]));
                int pass = t / NabelClearPassMs;
                float f = (t % NabelClearPassMs) / (float)NabelClearPassMs;
                return pass % 2 == 0 ? f : 1f - f;
            }
        }

        Vector2 NabelClearObjectPos
        {
            get
            {
                float t = NabelClearQ[0] < 0 ? 0 : Math.Min(1f, ClearMs(NabelClearQ[0]) / 500f);
                return Map(784 + 100 * t * t, 446);
            }
        } // MOVE_BACK ACCEL

        void BeginNabelClearSuccess(int grabbed)
        {
            NabelClearQ = NewClearQ();
            NabelClearQ[0] = TickIndex;
            NabelClearQ[7] = 1;
            NabelClearQ[8] = TickIndex;
            NabelClearQ[10] = grabbed;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 · 대상자 X 타이밍 → Space 연타";
            StartNabelClearRound(0);
            NabelActionEndTick = int.MaxValue;
            Emit("NabelElementClearSuccess", Boss.Position, grabbed, -1);
        }

        void StartNabelClearRound(int round)
        {
            NabelClearQ[5] = round;
            NabelClearQ[1] = 1;
            NabelClearQ[2] = TickIndex;
            NabelClearQ[4] = 0;
            NabelClearQ[11] = 0;
            NabelClearQ[3] = 30 + (int)(NextRandom() % 31u); // SUCCESS START OFF SET rr(30,60)
            Emit("NabelClearQteStart", Boss.Position, round, NabelClearQ[10]);
        }

        void EndNabelClearRound(bool success)
        {
            NabelClearQ[1] = 3;
            NabelClearQ[2] = TickIndex;

            if (success)
            {
                NabelClearQ[6]++;
            }

            var p = Players.ElementAtOrDefault(NabelClearQ[10]);
            Emit(success ? "NabelClearQteSuccess" : "NabelClearQteFail", p?.Position ?? Boss.Position, NabelClearQ[5], NabelClearQ[10]);
        }

        // Grabbed player's input (X = TimingTap, Space = SpecialTap); the grab blocks every other action.
        bool ConsumeNabelClearQte(PlayerState p, PlayerCommand input)
        {
            if (NabelClearGrabbed != p.Id)
            {
                return false;
            }

            p.AttackTime = p.DashTime = p.LungeTime = 0;
            CancelPlayerAction(p);
            p.Position = NabelClearObjectPos;

            if (input == null || p.Hp <= 0 || p.Departed || p.Disconnected)
            {
                return true;
            }

            // 2026-11-21 [QTE_RECV] diagnostics: the server logs this event (GameRoom_Raid.cs); value = phase*10 + 1 X + 2 Space
            if (input.TimingTap || input.SpecialTap)
            {
                Emit("NabelClearQteInput", p.Position, NabelClearQ[1] * 10 + (input.TimingTap ? 1 : 0) + (input.SpecialTap ? 2 : 0), p.Id);
            }

            if (NabelClearQ[1] == 1 && input.TimingTap)
            {
                float c = NabelClearCursor * 100f;
                bool hit = c >= NabelClearQ[3] && c <= NabelClearQ[3] + NabelClearWindowWidth;

                if (hit)
                {
                    NabelClearQ[1] = 2;
                    NabelClearQ[2] = TickIndex;
                    NabelClearQ[4] = 0;
                    Emit("NabelClearQteTiming", p.Position, NabelClearQ[5], p.Id);
                }
                else
                { // user (2026-11-09): a miss may be retried, CHANCE 4 presses per round
                    NabelClearQ[11]++;
                    Emit("NabelClearQteMiss", p.Position, NabelClearQ[5], p.Id);

                    if (NabelClearQ[11] >= NabelClearChances)
                    {
                        EndNabelClearRound(false);
                    }
                }
            }
            else if (NabelClearQ[1] == 2 && input.SpecialTap)
            {
                NabelClearQ[4] = Math.Min(NabelClearGaugeMax, NabelClearQ[4] + NabelClearGaugeUp);

                if (NabelClearQ[4] >= NabelClearGaugeMax)
                {
                    EndNabelClearRound(true);
                }
            }

            return true;
        }

        void UpdateNabelClearSuccess()
        {
            int step = NabelClearQ[7];

            if (step == 0)
            {
                return;
            }

            if (NabelClearQ[9] >= 0)
            { // SUPER DAMAGE PUSH VELOCITY 500*move_dir, PUSH TIME 500
                var p = Players.ElementAtOrDefault(NabelClearQ[10]);

                if (p != null && p.Hp > 0)
                {
                    p.Position = ArenaMove(p.Position, p.Position + new Vector2(500f * NabelPx * FixedStep, 0));
                }

                if (TickIndex >= NabelClearQ[9])
                {
                    NabelClearQ[9] = -1;
                }
            }

            if (step == 1)
            {
                var obj = NabelClearObjectPos;
                Boss.Position = Px(obj, -150, 0);
                NabelBossZ = 60;
                NabelBossFacing = 1; // TARGET -150 0 60, follows the object
                var grabbed = Players.ElementAtOrDefault(NabelClearQ[10]);

                if (grabbed != null && grabbed.Hp > 0)
                {
                    grabbed.Position = obj;
                }

                int ms = ClearMs(NabelClearQ[0]);

                if (NabelClearQ[1] == 1 && ClearMs(NabelClearQ[2]) >= NabelClearTimingMs)
                {
                    EndNabelClearRound(false);
                }

                if (NabelClearQ[1] == 2)
                {
                    if ((TickIndex - NabelClearQ[2]) % 2 == 0 && TickIndex > NabelClearQ[2])
                    {
                        NabelClearQ[4] = Math.Max(0, NabelClearQ[4] - NabelClearGaugeDown); // 20 per 33 ms
                    }

                    if (ClearMs(NabelClearQ[2]) >= NabelClearInputMs)
                    {
                        EndNabelClearRound(false);
                    }
                }

                if (NabelClearQ[5] == 0 && ms >= 5000)
                {
                    if (NabelClearQ[1] == 1 || NabelClearQ[1] == 2)
                    {
                        EndNabelClearRound(false);
                    }

                    StartNabelClearRound(1);
                }

                if (ms >= 10000)
                {
                    if (NabelClearQ[1] == 1 || NabelClearQ[1] == 2)
                    {
                        EndNabelClearRound(false);
                    }

                    NabelClearQ[1] = 0;
                    NabelClearQ[9] = MsTick(50 + 500); // f5 10050 ms push for 500 ms
                    if (grabbed != null && NabelClearQ[6] >= 2)
                    {
                        grabbed.NabelClashDamageUntilTick = MsTick(50 + 30000);
                        Emit("NabelClashBuff", grabbed.Position, 20, grabbed.Id);
                    }

                    if (NabelClearQ[6] >= 1)
                    {
                        // fire_clear_3.act frames (ms): 0-1 0-200 OFFSET 300 UNIFORM; 2 200-700 OFFSET 100 ACCEL; 3 @700 TELEPORT MAP 1000 400 0, dir LEFT;
                        //  4 1900-8900 OFFSET 100 UNIFORM; 5 8900-9000 OFFSET 300 UNIFORM; 7-15 9100-10000 OFFSET 100 ACCEL; 16 @10000 -> fire_clear_4.
                        NabelClearQ[7] = 3;
                        NabelClearQ[8] = TickIndex;
                        NabelBossZ = 0;
                        PlanAt(0, 200, 1, 300, 0, 0, false);
                        PlanAt(200, 700, 1, 100, 0, 0, true);
                        PlanAt(700, 700, 3, -1, 0, 0, false);
                        PlanAt(700, 700, 0, 1000, 400, 0, false);
                        PlanAt(1900, 8900, 1, 100, 0, 0, false);
                        PlanAt(8900, 9000, 1, 300, 0, 0, false);
                        PlanAt(9100, 10000, 1, 100, 0, 0, true);
                        Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 성공";
                        Emit("NabelElementClearWin", Boss.Position, NabelClearQ[6], -1);
                    }
                    else
                    {
                        BeginNabelClearPunch(); // fire_clear_1 f200: success_count < 1 -> Fire_Clear 3 (fire_clear_2)
                    }
                }
            }
            else if (step == 6 && ClearMs(NabelClearQ[8]) >= 10000)
            {
                BeginNabelClearPunch(); // fire_clear_0 f101 -> Fire_Clear 3
            }
            else if (step == 2)
            {
                UpdateNabelClearPunch();
            }
            else if (step == 3 && ClearMs(NabelClearQ[8]) >= 10000)
            {
                BeginNabelClearEnd();
            }
            else if (step == 4 && ClearMs(NabelClearQ[8]) >= 9800 && NabelClearShieldCheck())
            {
                NabelClearQ[7] = 5; // v95 f98: shield left -> clearend.act (step 5, RaidSimulation.NabelClearSphere.cs)
            }
            else if (step == 4 && ClearMs(NabelClearQ[8]) >= 10100)
            {
                NabelClearQ[7] = 0;
                NabelActionEndTick = TickIndex;
            }
        }
        // fire_clear_2.act (Fire_Clear_2.ani 45 frames, 10100 ms; frame starts in ms below). Each punch: GET TARGET RANDOM, target_pos =
        //  (t:getX(), t:getY() + rr(-50,50)); TELEPORT MAP target_x -/+ 250, target_y; punchattackat 109126815 there, ARG 0 0 1200 0 175
        //  (fire, is_return_attack 0 = red/not parryable, warning BOX 2000 x 175 for 1200 ms, exp IS IN RECT AREA 2000 x 175,
        //  PunchAttackAT.atk [damage bonus new] 250). f0: LEFT + punch only; f7/21/35 RIGHT and f14/28 LEFT add gravitycoreat
        //  109126790 at POS 0 -150 with ARG 0 700 0 rr(0,180) 400 (mode 0, angle rr(0,180), line wait 400 ms).
        //  SET DIRECTION RIGHT f4/18/32, LEFT f11/25/39; MOVE_SLIDE OFFSET 50, TIME 300, ACCEL at f1/8/15/22/29/36; f44 -> Fire_Clear 5.
        static readonly int[] ClearPunchMs = { 0, 1600, 3180, 4740, 6280, 7800 }, ClearPunchSide = { -1, 1, -1, 1, -1, 1 };
        static readonly int[] ClearFaceMs = { 1100, 2700, 4280, 5840, 7380, 8900 }, ClearSlideMs = { 800, 2400, 3980, 5540, 7080, 8600 };

        void BeginNabelClearPunch()
        {
            NabelClearQ[7] = 2;
            NabelClearQ[8] = TickIndex;
            NabelClearQ[12] = 0;
            NabelActionEndTick = int.MaxValue;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelBossZ = 0;

            for (int i = 0; i < 6; i++)
            {
                PlanAt(ClearFaceMs[i], ClearFaceMs[i], 3, i % 2 == 0 ? 1 : -1, 0, 0, false);
                PlanAt(ClearSlideMs[i], ClearSlideMs[i] + 300, 1, 50, 0, 0, true);
            }

            Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 실패 · 무작위 6연타";
            Emit("NabelElementClearPunch", Boss.Position, NabelMode, -1);
            UpdateNabelClearPunch();
        }

        void UpdateNabelClearPunch()
        {
            int ms = ClearMs(NabelClearQ[8]);

            while (NabelClearQ[12] < 6 && ms >= ClearPunchMs[NabelClearQ[12]])
            {
                int i = NabelClearQ[12]++;
                var t = RandomAlive();

                if (t == null)
                {
                    continue;
                }

                float tx = PxOf(t) + 250 * ClearPunchSide[i], ty = PyOf(t) + ((int)(NextRandom() % 101u) - 50);
                PlanAt(0, 0, 0, tx, ty, 0, false); // TELEPORT_LEFT / TELEPORT_RIGHT
                float end = 0;
                var punch = Box(Map(tx, ty), new Vector2(1000f * NabelPx, 87.5f * NabelPy), 1.2f, .05f, .1f, Bonus(250), ElTag("Punch"));
                AddEnemy(punch, 0, ref end);

                if (i > 0)
                {
                    CoreAt(Map(tx, ty - 150), 0, NextRandom() % 181, 400, 0, ref end);
                }
            }

            if (ms >= 10000)
            {
                BeginNabelClearEnd();
            }
        }

        // fire_clear_4.act (10100 ms): TELEPORT MAP centre, dir LEFT, 10000 ms green remain-time gauge. (Shield check at 10000 ms: source of the shield not extracted.)
        void BeginNabelClearEnd()
        {
            NabelClearQ[7] = 4;
            NabelClearQ[8] = TickIndex;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelCast(10000, 0x00FF00, 1); // CREATE_REMAIN_TIME: TARGET CASTING TIME 10000, COLOR 0 255 0, same name string
            PlanAt(0, 0, 3, -1, 0, 0, false);
            PlanAt(0, 0, 0, 784, 446, 0, false);
        }
    }
}
