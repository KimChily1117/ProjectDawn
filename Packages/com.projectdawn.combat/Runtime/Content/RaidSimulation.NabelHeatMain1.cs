#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 10 (user order: 작열 1 -> 작열 2 -> 전류 폭우 / 내려치는 빛 -> 2페이즈 얼음 모드). Nabel phase-1 heat main "작열 1"
    //  = data group HEAT_PATTERN_2 (attack_11 -> etc_0 -> etc_38 / 39 / 84 / 85 ... -> etc_81 success | etc_36 failure).
    //  Spec: Research/nabel-p1-20261121/SPEC-HEAT-1.md (sections 1..6 + round-10 section 7); dumps p1-attack-dump.txt (attack_11), p1-etc-dump.txt
    //  (etc_0 / 2 / 36 / 38 / 39 / 81 / 84 / 85), p1-core-dump.txt (boss PROC 127..130, orbdummy orb/proc + orb/last), p1-heat1-dump.txt
    //  (heatarea / heatareacustomcontroller / reinforceheatarea / fakeredorb / fakeredorbbead / postarget), p1-heat1-dump3.txt (expeffectmaker,
    //  attack infos), p1-weather-objs-dump.txt (heatarea move_frame / attach). ANI frame starts: p1-body-provenance.json + Tools/Research/ani_starts.py.
    //  Entry: attack_1 picks main ATTACK 11 in heat (INIT_HEAT old main == 4 ? 11 : rs(11, 19)).
    //  attack_11 (8740 ms): f0 random_value = random(2), postarget at (784 -/+ 300, mapCenterY 420 + 125); f1 the weather heat walls End;
    //   f2 (240) heatareacustomcontroller ARG (random_value, 2) -> Custom_02: f0 top heatarea (784, 420 - 1000) angle 90, f1 reinforceheatarea
    //   at x -150 facing LEFT (random 0) or 1750 facing RIGHT (random 1) + the opposite normal heatarea (784 -/+ 1000, 420) angle 180 / 0,
    //   f2 bottom heatarea (784, 420 + 1000) angle 270; dests move_x = postarget x -/+ 80, move_y = postarget y - 50: top (move_x, move_y - 230),
    //   side (move_x -/+ 200, move_y), bottom (move_x, move_y + 200); f19 Custom_03 -> every heatarea not in End -> Move_Frame (3000 ms UNIFORM)
    //   -> Attach (follows postarget, which follows the orb from attack_11 f20). f19 (5740) orbdummy 109017249 at postarget (HP copied) ->
    //   its proc creates fakeredorb ARG (0, x < 784 ? 800 : -800). End: NextAction HEAT_PATTERN_2 1 (etc_0) + boss non-targeted.
    //  etc_0 f0: heat_main_frame_playing 1, rand = randomSelectExcept(38, 39, 84, 85 EXCEPT last, last_2) -> that action (the same tick).
    //  Sub-actions create one fakeredorbbead each (etc_38 f1, etc_39 f1, etc_84 f7, etc_85 f9) at x = clamp((wallX + orbX) / 2 + rs(-200,
    //   -150, -100, 100, 150, 200), min, max), y = clamp((wallY + orbY) / 2 + rs(-200, -180, -160, 160, 180, 200), 310, 500), wallX = reinforce
    //   x - 50 x its dir.
    //  Bead: Base 180 ms (hover to z 50) -> RootWait (green circle 120; the nearest player within distanceEllipse 60 -> Root; 3000 ms -> gone)
    //   -> Root: flies onto the player (frames 0..3), frame 4 (240 ms) attached at z 60; a monster hit on the carrier that is not parried and not
    //   from a heat wall (109121937 / 109121945) or the carrier's death -> DestroySelf (750 ms). Orb BEAD_ROOT_CHECK every 100 ms: the nearest
    //   rooted bead within distanceEllipse 100 -> CollisionOrb (carrier: SUPER DAMAGE PUSH VELOCITY 800 for 150 ms, SIT 100 ms) and the orb
    //   cur_bead + 1, Move SPEED 100 ACCEL to init_x + (dest_x - init_x) x cur / max; the check reopens 300 ms later. cur >= max -> START_LAST
    //   (SPEED 200 ACCEL to dest_x) + reinforce Finish_Stop.
    //  Reinforce: Start 550 ms -> Move UNIFORM SPEED 15 OFFSET -2000 (own direction: toward the orb); every 150 ms RECT 1000 x 2000 at angle 0
    //   (behind its front) hits enemies ("heat", reaction none) and -> Fail when it meets the orb or orbdummy damage box (-48 -25 0 100 50 100).
    //  Boss PROC (CHECK TIME EX 200 while heat_main_frame_playing): orb x == dest_x -> etc_81; reinforce in Fail -> etc_36.
    //  etc_81 (4000): f0 boss to (orb x + 400 x orb dir, orb y, 50) frames 0..5 ACCEL, non-target off; f7 (600) reinforce Finish_Pull (orb to
    //   784 + 300 x orb dir in 1300 ms EXPO OUT); f9 (1400) Finish_Start (wall to the orb x at SPEED 700 EXPO IN, crush: orb Last, wall 400 ms
    //   REVERSE ACCEL to (x < 784 ? 1530 : 0) -> End); f20 (3880) etc_2: walls / controller / orb removed -> GROGGY 0 (15 s, as 서리 태풍).
    //  etc_36 (11960): f0 reinforce End, orb Last, heatareas End, non-target off; f8 (440) teleport (754, 420, 100); f31 (5160) expeffectmaker
    //   ARG 1 = MassDomeExp: frames 3..29 (80 ms) hit every player ("Mass": bonus 300, down), RestoreAI; f33 heatarea + normal controller
    //   destroyed; f39 (8960) down to 50; ends 11960.
    //  Sub-action attacks built from data: etc_39 donut (f20, 162.5 < distanceEllipse <= 375 around boss + 100 dir at f6, z < 50) and the punch
    //   rect (f24, 1500 x 120 from boss + 100 dir), attack info Etc_39 (bonus 210, down); etc_85 smallscreencircle on a random player (follows
    //   2100 ms, explodes at 2500 + End frame 1 900 ms, radius 130, ScreenCircle_heat bonus 200).
    //  Round 11: etc_84 linemaker built (UpdateH1Lines). NOT built (counted WxUnbuilt + event NabelH1Unbuilt): etc_38 single laser 109120799 +
    //   firedroplight 109129270 (warning count / laser rows from o:common_3, not specified yet), attack_11 bigfirepillar (no attack box found in its anis -- drawn only), the burn status.
    //  PROJECT INTERPRETATION (프로젝트 해석, marked in the code): (a) max_bead 10 -> 5 for 4 players (scope rule "4p = half", as the eat target
    //   14 -> 7 of 혹한의 회랑); (b) attack_11 f10 Down OFFSET 0 0 0 = the descent from z 1000 to the floor over frame 10; (c) the orbdummy is the
    //   boss's hit target while the boss is non-targeted: a hit on the orb's damage box is a boss hit (the source copies the boss HP into the
    //   orb and restores the difference at orb/last), the neutralize gauge is not filled; (d) EASING EXPO IN / OUT = 2^(10(u-1)) / 1 - 2^(-10u);
    //   (e) the carrier push goes away from the orb; (f) getPlayerDieState check = the carrier is dead / gone; (g) mapCenterY() = 420 (as
    //   혹한의 회랑); (h) the smallscreencircle CIRCLE INTERSECTION TO DAMAGEBOX 130 = distanceEllipse <= 130 from the player position.
    public partial class RaidSimulation
    {
        public const int H1 = 321;
        public const int H1Act = H1 + 0,
            H1ActTick = H1 + 1,
            H1Sub = H1 + 2,
            H1Last = H1 + 3,
            H1Last2 = H1 + 4,
            H1Rand = H1 + 5,
            H1Playing = H1 + 6,
            H1ProcNext = H1 + 7,
            H1Result = H1 + 8,
            H1Runs = H1 + 9,
         H1Success = H1 + 10,
            H1NonTarget = H1 + 11,
            H1Bmv = H1 + 12 /* fromX fromY fromZ toX toY toZ t0 t1 curve */,
            H1PostX = H1 + 21,
            H1PostY = H1 + 22,
         H1Wall = H1 + 23 /* 3 x (state, tick, angle, destX, destY, startX, startY, nextHit) */,
         H1Rf = H1 + 47 /* state, tick, x100, dir, nextHit, finFrom100, finTo100, finT0, finT1, finCurve */,
         H1Orb = H1 + 57 /* state, tick, x100, y, initX, destX, cur, mvFrom100, mvTo100, mvT0, mvT1, mvCurve, rootOn, reopenAt, progress, inited, dir, nextCheck */,
         H1Bead = H1 + 75 /* 6 x (state, tick, x, y, z, seat, fromX, fromY) */,
            H1Push = H1 + 123 /* 4 x (dir, until) */,
         H1Circle = H1 + 131 /* state, tick, seat, x, y */,
            H1Mass = H1 + 136,
            H1Beads = H1 + 137,
            H1Picks = H1 + 138,
            H1Delivered = H1 + 139,
            H1Hx = H1 + 140,
            H1Hy = H1 + 141,
            H1Ln = H1 + 142 /* round 11: etc_84 linemaker x, facing, tick, hit, y */,
            H1Len = 150;
        public const int H1WallN = 3, H1WallW = 8, H1BeadN = 6, H1BeadW = 8;
        public const int H1ActA11 = 1, H1ActSub = 2, H1ActE81 = 3, H1ActE36 = 4;
        public const int H1WallStart = 1, H1WallLoop = 2, H1WallMove = 3, H1WallAttach = 4, H1WallEnd = 5;
        public const int H1RfStart = 1, H1RfMove = 2, H1RfFail = 3, H1RfEnd = 4, H1RfStop = 5, H1RfPull = 6, H1RfFinish = 7, H1RfSweep = 8;
        public const int H1OrbBase = 1, H1OrbLoop = 2, H1OrbLast = 3;
        public const int H1BeadBase = 1, H1BeadWait = 2, H1BeadRoot = 3, H1BeadGone = 4;
        public const int H1A11Ms = 8740,
            H1E81Ms = 4000,
            H1E36Ms = 11960,
            H1CtrlMs = 240,
            H1MoveFrameMs = 1900,
            H1WallMoveMs = 3000,
            H1WallHitMs = 200,
            H1HeatStartLoopMs = 1070,
         H1RfStartMs = 550,
            H1RfHitMs = 150,
            H1RfSpeed = 15,
            H1OrbBaseMs = 900,
            H1OrbLastMs = 560,
            H1BeadBaseMs = 180,
            H1BeadWaitMs = 3000,
            H1BeadRootMs = 240,
            H1BeadGoneMs = 750,
         H1BeadRootR = 60,
            H1BeadOrbR = 100,
            H1OrbDest = 800,
            H1MaxBeadSource = 10,
            H1MaxBead = 5 /* 프로젝트 해석 (a) */,
            H1GroggyMs = 15000,
            H1MassHitMs = 80,
            H1RfEndMs = 1690,
         H1CircleRelease = 2100,
            H1CircleExp = 2500,
            H1CircleEndHit = 900,
            H1CircleR = 130;
        public const float H1HeatBonus = 50f, H1MassBonus = 300f, H1Etc39Bonus = 210f, H1CircleBonus = 200f;
        public const string NabelH1WallTag = "NabelH1Wall",
            NabelH1MassTag = "NabelH1Mass",
            NabelH1Etc39Tag = "NabelH1Etc39",
            NabelH1CircleTag = "NabelH1Circle",
            NabelH1LineTag = "NabelH1Line";
        static readonly int[] H1SubPool = { 38, 39, 84, 85 };
        static readonly int[] H1SubMs = { 4830, 5431, 5470, 4920 };
        public static readonly int[] H1BeadAtMs = { 40, 56, 810, 960 }; // etc_38 f1, etc_39 f1, etc_84 f7, etc_85 f9
        static readonly int[] H1BeadDx = { -200, -150, -100, 100, 150, 200 }, H1BeadDy = { -200, -180, -160, 160, 180, 200 };
        public bool NabelH1Running => NabelP1Wx.Length > H1Act && NabelP1Wx[H1Act] >= 0;
        public bool NabelH1BossNonTarget => NabelPhase1Active && NabelH1Running && NabelP1Wx[H1NonTarget] != 0;

        public static void InitH1Slots(int[] a)
        {
            a[H1Act] = -1;
            a[H1Bmv + 7] = -1;
            a[H1Circle] = 0;
            a[H1Mass] = -1;
            a[H1Ln + 2] = -1;

            for (int k = 0; k < 4; k++)
            {
                a[H1Push + k * 2 + 1] = -1;
            }

            for (int b = 0; b < H1BeadN; b++)
            {
                a[H1Bead + b * H1BeadW + 5] = -1;
            }
        }

        int H1T(int ms) => NabelP1Wx[H1ActTick] + MsTicksI(ms);

        bool H1At(int ms) => TickIndex == H1T(ms);

        public int H1ActMs(float tick) => (int)Math.Round((tick - NabelP1Wx[H1ActTick]) * 1000f / 60f);

        int H1Ms(int fromTick) => (int)Math.Round((TickIndex - fromTick) * 1000f / 60f);

        public int H1SubMsOf(int sub)
        {
            int i = Array.IndexOf(H1SubPool, sub);
            return i < 0 ? 0 : H1SubMs[i];
        }

        // ---- entry / exit ----
        void BeginNabelH1()
        {
            var w = NabelP1Wx;
            w[H1Runs]++;
            w[H1Result] = 0;
            w[H1Success] = 0;
            w[H1Playing] = 0;
            w[H1NonTarget] = 0;
            w[H1Mass] = -1;
            w[H1Circle] = 0;

            for (int k = 0; k < H1WallN; k++)
            {
                w[H1Wall + k * H1WallW] = 0;
            }

            w[H1Rf] = 0;
            w[H1Orb] = 0;

            for (int b = 0; b < H1BeadN; b++)
            {
                w[H1Bead + b * H1BeadW] = 0;
            }

            Boss.PatternName = "만들어진 신 나벨 · 작열";
            Emit("NabelH1Start", Boss.Position, w[H1Runs], -1);
            H1Set(H1ActA11, 0);
            StepH1A11(); // the scheduler runs after UpdateNabelH1 in the tick: frame 0 now
        }

        void H1Set(int act, int sub)
        {
            var w = NabelP1Wx;
            w[H1Act] = act;
            w[H1Sub] = sub;
            w[H1ActTick] = TickIndex;
            w[H1Bmv + 7] = -1;

            if (act == H1ActA11)
            {
                PlayNabelP1Body(P1BodyAttack + 11);
            }
            else if (act == H1ActSub)
            {
                PlayNabelP1Body(P1BodyEtc + sub);
            }
            else if (act == H1ActE81)
            {
                PlayNabelP1Body(P1BodyEtc + 81);
            }
            else if (act == H1ActE36)
            {
                PlayNabelP1Body(P1BodyEtc + 36);
            }

            Emit("NabelH1Act", Boss.Position, act == H1ActSub ? sub : act, -1);
        }

        void EndNabelH1(int result)
        {
            var w = NabelP1Wx;
            w[H1Result] = result;
            w[H1Act] = -1;
            w[H1NonTarget] = 0;
            w[H1Playing] = 0;
            w[H1Bmv + 7] = -1;
            w[WxBusy] = TickIndex;
            Emit("NabelH1End", Boss.Position, result, -1);
        }

        // etc_0: randomSelectExcept(38, 39, 84, 85 EXCEPT last, last_2), last_2 = last, last = pick -> the same tick
        void H1Etc0()
        {
            var w = NabelP1Wx;
            w[H1Playing] = 1;

            if (w[H1ProcNext] <= 0 || w[H1ProcNext] < TickIndex)
            {
                w[H1ProcNext] = TickIndex + MsTicksI(200);
            }

            int n = 0;

            for (int i = 0; i < 4; i++)
            {
                if (H1SubPool[i] != w[H1Last] && H1SubPool[i] != w[H1Last2])
                {
                    n++;
                }
            }

            int k = (int)(NextRandom() % (uint)Math.Max(1, n)), pick = H1SubPool[0];

            for (int i = 0; i < 4; i++)
            {
                if (H1SubPool[i] != w[H1Last] && H1SubPool[i] != w[H1Last2])
                {
                    if (k == 0)
                    {
                        pick = H1SubPool[i];
                        break;
                    }

                    k--;
                }
            }

            w[H1Last2] = w[H1Last];
            w[H1Last] = pick;
            H1Set(H1ActSub, pick);
        }

        // ---- boss motion (as 서리 태풍) ----
        void H1Move(int t0, int t1, float x, float y, float z, int curve)
        {
            var w = NabelP1Wx;
            w[H1Bmv] = (int)Math.Round(BossPx);
            w[H1Bmv + 1] = (int)Math.Round(BossPy);
            w[H1Bmv + 2] = (int)Math.Round(NabelBossZ);
            w[H1Bmv + 3] = (int)Math.Round(x);
            w[H1Bmv + 4] = (int)Math.Round(y);
            w[H1Bmv + 5] = (int)Math.Round(z);
            w[H1Bmv + 6] = H1T(t0);
            w[H1Bmv + 7] = Math.Max(H1T(t0), H1T(t1));
            w[H1Bmv + 8] = curve;
        }

        void H1MoveBy(int t0, int t1, float dx, float dz, int curve) => H1Move(
            t0,
            t1,
            BossPx + dx * NabelBossFacing,
            BossPy,
            NabelBossZ + dz,
            curve); // OFFSET, USE MY DIRECTION BASE
        public static float H1Ease(int c, float u) => c == 3
            ? (u >= 1 ? 1f : (float)Math.Pow(2, 10 * (u - 1)))
            : c == 4 ? (u >= 1 ? 1f : 1f - (float)Math.Pow(2, -10 * u)) : Curve(c, u); // 3 EXPO IN, 4 EXPO OUT (프로젝트 해석 d)
        void UpdateH1Move()
        {
            var w = NabelP1Wx;

            if (w[H1Bmv + 7] < 0 || TickIndex < w[H1Bmv + 6])
            {
                return;
            }

            float u = w[H1Bmv + 7] <= w[H1Bmv + 6] ? 1f : Math.Min(1f, (TickIndex - w[H1Bmv + 6]) / (float)(w[H1Bmv + 7] - w[H1Bmv + 6]));
            float k = H1Ease(w[H1Bmv + 8], u);
            Boss.Position = NabelP1Clamp(Map(w[H1Bmv] + (w[H1Bmv + 3] - w[H1Bmv]) * k, w[H1Bmv + 1] + (w[H1Bmv + 4] - w[H1Bmv + 1]) * k));
            NabelBossZ = w[H1Bmv + 2] + (w[H1Bmv + 5] - w[H1Bmv + 2]) * k;

            if (u >= 1)
            {
                w[H1Bmv + 7] = -1;
            }
        }

        // ---- per tick (from UpdateNabelP1Weather) ----
        void UpdateNabelH1()
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen)
            {
                return;
            }

            if (w[H1Act] >= 0)
            {
                for (int guard = 0; guard < 4; guard++)
                {
                    int a = w[H1Act], t = w[H1ActTick];
                    H1Step();

                    if (w[H1Act] < 0 || w[H1Act] == a && w[H1ActTick] == t)
                    {
                        break;
                    }
                } // a new action's frame 0 runs in the same tick
                if (w[H1Act] >= 0)
                {
                    UpdateH1Move();
                }
            }

            UpdateH1Walls();
            UpdateH1Reinforce();
            UpdateH1Orb();
            UpdateH1Beads();
            UpdateH1Push();
            UpdateH1Circle();
            UpdateH1Mass();
            UpdateH1Lines();
        }

        void H1Step()
        {
            var w = NabelP1Wx;
            int act = w[H1Act];

            if (act == H1ActA11)
            {
                StepH1A11();
            }
            else if (act == H1ActSub)
            {
                StepH1Sub(w[H1Sub]);
            }
            else if (act == H1ActE81)
            {
                StepH1E81();
            }
            else if (act == H1ActE36)
            {
                StepH1E36();
            }

            if (w[H1Act] < 0)
            {
                return;
            }

            // boss PROC 127..130: CHECK TIME EX 200 while heat_main_frame_playing == 1
            if (w[H1Playing] != 0 && TickIndex >= w[H1ProcNext])
            {
                w[H1ProcNext] += MsTicksI(200);

                if (w[H1Orb] == H1OrbLoop && w[H1Orb + 15] != 0 && H1OrbX == w[H1Orb + 5])
                {
                    w[H1Playing] = 0;
                    w[H1Success] = 1;
                    Emit("NabelH1Verdict", Boss.Position, 1, -1);
                    H1Set(H1ActE81, 0);
                    return;
                } // HeatPatternSuccess
                if (w[H1Rf] == H1RfFail)
                {
                    w[H1Playing] = 0;
                    w[H1Success] = 0;
                    Emit("NabelH1Verdict", Boss.Position, 0, -1);
                    H1Set(H1ActE36, 0);
                    return;
                } // HeatPatternFail
            }
        }

        void StepH1A11()
        {
            var w = NabelP1Wx;

            if (H1At(0))
            {
                w[H1Rand] = (int)(NextRandom() % 2); // RAND_LR random(2)
                w[H1PostX] = (int)(w[H1Rand] == 0 ? NabelP1MapCenterX - 300 : NabelP1MapCenterX + 300);
                w[H1PostY] = (int)NabelP1CenterY + 125; // mapCenterY() 420 (프로젝트 해석 g)
                H1MoveBy(0, 300, 100, 0, 1); // Move FRAME 0 3 OFFSET 100 ACCEL
                Emit("NabelH1PosTarget", Map(w[H1PostX], w[H1PostY]), w[H1Rand], -1);
            }

            if (H1At(120) && w[WxHeatTick] >= 0)
            {
                w[WxHeatTick] = -1;
                w[WxHeatMove] = -1;
                Emit("NabelH1HeatAreaEnd", Boss.Position, 0, -1);
            } // f1 HitAreaEnd: the weather walls End
            if (H1At(H1CtrlMs))
            {
                H1CtrlWall(0);                       // controller Custom_02 f0 CreateTop
            }

            if (H1At(H1CtrlMs + 100))
            {
                H1CtrlWall(1);
                H1CreateReinforce();
            } // f1 Create<Side> + Create<Side>Reinforce
            if (H1At(H1CtrlMs + 200))
            {
                H1CtrlWall(2);                   // f2 CreateBottom
            }

            if (H1At(H1CtrlMs + H1MoveFrameMs))
            {
                for (int k = 0; k < H1WallN; k++)
                {
                    int o = H1Wall + k * H1WallW;

                    if (w[o] > 0 && w[o] != H1WallEnd)
                    {
                        H1WallState(k, H1WallMove);
                    }
                } // Custom_03 -> custom 9 Move_Frame
            }

            if (H1At(860))
            {
                H1MoveBy(860, 1100, -100, 70, 1);            // f6 BackMove TIME 240
            }

            if (H1At(980))
            {
                H1MoveBy(980, 1480, 1700, 2000, 1);
                H1Unbuilt(776);
            } // f7 UpMove TIME 500 + bigfirepillar 109120776 (no attack box found: drawn only)
            if (H1At(1900))
            {
                w[H1Bmv + 7] = -1;
                Boss.Position = NabelP1Clamp(Map(w[H1PostX], w[H1PostY]));
                NabelBossZ = 1000;
            } // f9 Teleport to postarget z 1000
            if (H1At(2400))
            {
                H1Move(2400, 4100, w[H1PostX], w[H1PostY], 0, 1);  // f10 Down (프로젝트 해석 b)
            }

            if (H1At(4100))
            {
                Emit("NabelH1Land", Map(w[H1PostX], w[H1PostY]), 0, -1); // f11 LandEff
            }

            if (H1At(4720))
            {
                H1Move(
                    4720,
                    4840,
                    BossPx - 50 * NabelBossFacing,
                    BossPy,
                    NabelP1BossHeight,
                    1); // f15 Up DEST (x - 50, y, const_nabel_height)
            }

            if (H1At(4840))
            {
                H1MoveBy(4840, 5340, -10, 20, 1);          // f16 Back
            }

            if (H1At(5540))
            {
                H1MoveBy(5540, 5740, 1000, 1000, 1);       // f18 ReUP
            }

            if (H1At(5740))
            {
                H1CreateOrb();                         // f19 orbdummy -> fakeredorb
            }

            if (H1At(H1A11Ms))
            {
                w[H1NonTarget] = 1;
                H1Etc0();
            }         // NextAction HEAT_PATTERN_2 1 + NonTarget
        }

        void StepH1Sub(int sub)
        {
            var w = NabelP1Wx;
            int i = Array.IndexOf(H1SubPool, sub);

            if (i < 0)
            {
                H1Etc0();
                return;
            }

            float ox = H1OrbX, oy = w[H1Orb + 3];
            bool orb = w[H1Orb] > 0;

            if (sub == 38)
            {
                if (H1At(0) && orb)
                {
                    bool r = w[H1Orb + 5] >= NabelP1MapCenterX;
                    NabelBossFacing = r ? 1 : -1;
                    H1Move(0, 160, ox + (r ? 300 : -300), oy, 50, 1);
                } // MOVE_R / MOVE_L FRAME 0 4
                if (H1At(240))
                {
                    NabelBossFacing = -NabelBossFacing;
                    H1MoveBy(240, 970, -40, 15, 0);
                    H1Unbuilt(270);
                } // f5 Wait (REVERSE) + warnings / firedroplight
                if (H1At(970))
                {
                    H1MoveBy(970, 1230, -10, 6, 0);              // f6 Wait2
                }

                if (H1At(1610))
                {
                    H1Unbuilt(799);                         // f10 CRATE_SINGLE_LASER (109120799)
                }
            }
            else if (sub == 39)
            {
                if (H1At(0) && orb)
                {
                    bool l = w[H1Orb + 5] >= NabelP1MapCenterX;
                    NabelBossFacing = l ? -1 : 1;
                    float bx = BossPx;
                    H1Move(0, l ? 511 : 301, bx + (l ? -400 : 400), BossPy, 50, 1);
                } // MOVE_L FRAME 0 5 / MOVE_R 0 4 (temp = the boss)
                if (H1At(301))
                {
                    NabelBossFacing = -NabelBossFacing;         // f4 Turn
                }

                if (H1At(631))
                {
                    w[H1Hx] = (int)Math.Round(BossPx + 100 * NabelBossFacing);
                    w[H1Hy] = (int)Math.Round(BossPy);
                    Emit("NabelH1Blackhole", Map(w[H1Hx], w[H1Hy]), 0, -1);
                } // f6 HIT_POS + blackhole
                if (H1At(2071))
                {
                    H1MoveBy(2071, 2471, -70, 0, 1);            // f18 MoveBack FRAME 18 19
                }

                if (H1At(2471))
                {
                    H1MoveBy(2471, 2871, 120, 0, 1);
                    H1Donut();
                } // f20 MoveFront + Create + donut hit
                if (H1At(3231))
                {
                    H1PunchRect();                          // f24 rect 1500 x common_5
                }
            }
            else if (sub == 84)
            {
                if (H1At(0) && orb)
                {
                    bool r = ox < NabelP1MapCenterX;
                    int d = 300 + (int)(NextRandom() % 201);
                    H1Move(0, 240, ox + (r ? d : -d), oy, NabelP1BossHeight - 5, 1);
                } // ToRight / ToLeft FRAME 0 2
                if (H1At(360) && orb)
                {
                    NabelBossFacing = ox < BossPx ? -1 : 1;    // f3 Dir (to the orb)
                }

                if (H1At(410))
                {
                    H1MoveBy(410, 510, -5, 3, 1);                // f4 Back
                }

                if (H1At(510))
                {
                    H1MoveBy(510, 810, -5, 0, 1);                // f5 Back2
                }

                if (H1At(810))
                {
                    H1MoveBy(810, 1810, 30, 0, 4);
                    w[H1Ln] = (int)Math.Round(BossPx + 180 * NabelBossFacing);
                    w[H1Ln + 1] = NabelBossFacing;
                    w[H1Ln + 2] = TickIndex;
                    w[H1Ln + 3] = 0;
                    w[H1Ln + 4] = (int)Math.Round(BossPy);
                } // f7 Front EXPO OUT + LineMaker (round 11)
                if (H1At(1810))
                {
                    H1MoveBy(1810, 1890, 50, 0, 0);             // f8 Front2
                }

                if (H1At(1970))
                {
                    H1MoveBy(1970, 3070, -20, 0, 1);            // f10 Back3 FRAME 10 12
                }
            }
            else if (sub == 85)
            {
                if (H1At(0))
                {
                    H1MoveBy(0, 960, -80, 0, 1);                   // f0 Back FRAME 0 7
                }

                if (H1At(960))
                {
                    H1CircleStart();                         // f9 CreateCircle on a random player
                }

                if (H1At(1960))
                {
                    H1MoveBy(1960, 4800, 80, 0, 1);             // f11 Front FRAME 11 16
                }
            }

            if (H1At(H1BeadAtMs[i]))
            {
                H1CreateBead();
            }

            if (H1At(H1SubMs[i]))
            {
                H1Etc0();                          // ON END ANIMATION -> HEAT_PATTERN_2 1
            }
        }

        void StepH1E81()
        {
            var w = NabelP1Wx;

            if (H1At(0))
            {
                w[H1NonTarget] = 0;
                Boss.PatternName = "패턴 파훼";

                if (w[H1Orb] > 0)
                {
                    int d = w[H1Orb + 16];
                    H1Move(0, 400, H1OrbX + 400 * d, w[H1Orb + 3], NabelP1BossHeight, 1);
                }
            } // MOVE_START_POS FRAME 0 5 (ARRIVE: face the orb's old x)
            if (H1At(400))
            {
                NabelBossFacing = w[H1Orb + 16] > 0 ? -1 : 1;
            }

            if (H1At(600))
            {
                H1MoveBy(600, 1400, -30, 0, 1);

                if (w[H1Rf] > 0)
                {
                    H1RfState(H1RfPull);
                }
            }   // f7 BackMove + REINFORCE_PULL
            if (H1At(1400))
            {
                H1MoveBy(1400, 2600, 30, 0, 1);

                if (w[H1Rf] > 0)
                {
                    H1RfState(H1RfFinish);
                }
            } // f9 FrontMove + REINFORCE_START_FINISH
            if (H1At(3880))
            { // f20 etc_2: Remove walls / controller / orb -> GROGGY 0
                for (int k = 0; k < H1WallN; k++)
                {
                    w[H1Wall + k * H1WallW] = 0;
                }

                if (w[H1Orb] > 0 && w[H1Orb] != H1OrbLast)
                {
                    w[H1Orb] = 0;
                }

                NabelVulnerableUntilTick = TickIndex + MsTicksI(H1GroggyMs);
                Boss.PatternName = "패턴 파훼 · 받는 피해 증가";
                EndNabelH1(1);
                w[WxBusy] = TickIndex + MsTicksI(H1GroggyMs);
                PlayNabelP1Body(P1BodyGroggy);
            }
        }

        void StepH1E36()
        {
            var w = NabelP1Wx;

            if (H1At(0))
            {
                w[H1NonTarget] = 0;

                if (w[H1Rf] > 0 && w[H1Rf] != H1RfEnd)
                {
                    H1RfState(H1RfEnd);
                }

                if (w[H1Orb] > 0 && w[H1Orb] != H1OrbLast)
                {
                    H1OrbState(H1OrbLast);
                }

                for (int k = 0; k < H1WallN; k++)
                {
                    int o = H1Wall + k * H1WallW;

                    if (w[o] > 0 && w[o] != H1WallEnd)
                    {
                        H1WallState(k, H1WallEnd);
                    }
                }

                NabelBossFacing = 1;
                H1Move(0, 440, BossPx - 40, BossPy, NabelBossZ, 1);
            } // Move1 RIGHT, FRAME 0 7 OFFSET -40 (not direction based)
            if (H1At(440))
            {
                w[H1Bmv + 7] = -1;
                Boss.Position = NabelP1Clamp(Map(NabelP1MapCenterX - 30, NabelP1CenterY));
                NabelBossZ = NabelP1BossHeight + 50;
            } // f8 Teleport
            if (H1At(1440))
            {
                H1Move(1440, 1760, BossPx + 30, BossPy, NabelBossZ, 1); // f9 Move2 FRAME 9 13
            }

            if (H1At(5160))
            {
                w[H1Mass] = TickIndex;
                Emit("NabelH1Mass", Boss.Position, 0, -1);
            } // f31 Exp: expeffectmaker ARG 1 (MassDomeExp) + RestoreAI
            if (H1At(5320))
            {
                for (int k = 0; k < H1WallN; k++)
                {
                    w[H1Wall + k * H1WallW] = 0; // f33 Clean
                }
            }

            if (H1At(8960))
            {
                H1Move(8960, H1E36Ms, BossPx, BossPy, NabelP1BossHeight, 1); // f39 Down
            }

            if (H1At(H1E36Ms))
            {
                Boss.PatternName = "만들어진 신 나벨 · " + NabelWeatherName(w[WxWeather]) + " " + w[WxLv] + "단계";
                EndNabelH1(2);
            }
        }

        void H1Unbuilt(int objectTail)
        {
            var w = NabelP1Wx;
            w[WxUnbuilt]++;
            Emit("NabelH1Unbuilt", Boss.Position, objectTail, -1);
        }

        // ---- heat walls of the custom controller ----
        // k = 0 top (angle 90), 1 side (angle 180 on the left when the reinforce is on the right, else 0), 2 bottom (angle 270)
        void H1CtrlWall(int k)
        {
            var w = NabelP1Wx;
            int o = H1Wall + k * H1WallW;
            bool left = w[H1PostX] < NabelP1MapCenterX;
            int mx = w[H1PostX] + (left ? -80 : 80), my = w[H1PostY] - 50;
            float cx = NabelP1MapCenterX, cy = NabelP1CenterY;

            if (k == 0)
            {
                w[o + 2] = 90;
                w[o + 3] = mx;
                w[o + 4] = my - 230;
                w[o + 5] = (int)cx;
                w[o + 6] = (int)cy - 1000;
            }
            else if (k == 1)
            {
                bool sideLeft = w[H1Rand] != 0;
                w[o + 2] = sideLeft ? 180 : 0;
                w[o + 3] = mx + (sideLeft ? -200 : 200);
                w[o + 4] = my;
                w[o + 5] = (int)cx + (sideLeft ? -1000 : 1000);
                w[o + 6] = (int)cy;
            }
            else
            {
                w[o + 2] = 270;
                w[o + 3] = mx;
                w[o + 4] = my + 200;
                w[o + 5] = (int)cx;
                w[o + 6] = (int)cy + 1000;
            }

            H1WallState(k, H1WallStart);
        }

        void H1WallState(int k, int st)
        {
            var w = NabelP1Wx;
            int o = H1Wall + k * H1WallW;
            w[o] = st;
            w[o + 1] = TickIndex;
            w[o + 7] = st == H1WallLoop || st == H1WallMove || st == H1WallAttach ? TickIndex + MsTicksI(H1WallHitMs) : int.MaxValue;
            Emit("NabelH1Wall", Map(w[o + 5], w[o + 6]), k * 10 + st, -1);
        }

        public Vector2 H1WallPx(int k, float tick)
        {
            var w = NabelP1Wx;
            int o = H1Wall + k * H1WallW, st = w[o];

            if (st == H1WallMove)
            {
                float u = Math.Max(0f, Math.Min(1f, (tick - w[o + 1]) / MsTicksI(H1WallMoveMs)));
                return new Vector2(w[o + 5] + (w[o + 3] - w[o + 5]) * u, w[o + 6] + (w[o + 4] - w[o + 6]) * u);
            }

            if (st == H1WallAttach || st == H1WallEnd && w[o + 3] != 0)
            {
                return new Vector2(w[o + 3] + H1OrbFollowDx, w[o + 4]);
            }

            return new Vector2(w[o + 5], w[o + 6]);
        }

        // postarget follows the orb from attack_11 f20; the attached walls keep their offset to postarget (SET MOVE PARENT WITH AXIS 1 1 0)
        float H1OrbFollowDx
        {
            get
            {
                var w = NabelP1Wx;
                return w[H1Orb] > 0 ? H1OrbXf - w[H1PostX] : 0f;
            }
        }

        void UpdateH1Walls()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < H1WallN; k++)
            {
                int o = H1Wall + k * H1WallW, st = w[o];

                if (st <= 0)
                {
                    continue;
                }

                int age = H1Ms(w[o + 1]);

                if (st == H1WallStart && age >= H1HeatStartLoopMs)
                {
                    H1WallState(k, H1WallLoop);
                    continue;
                } // Start.act frame 20 -> Loop
                if (st == H1WallMove && age >= H1WallMoveMs)
                {
                    H1WallState(k, H1WallAttach);
                    continue;
                }     // ToAttachAction
                if (st == H1WallEnd)
                {
                    if (age >= 2000)
                    {
                        w[o] = 0;
                    }

                    continue;
                }                                   // End.ani (36 frames) then Destroy
                if (TickIndex < w[o + 7])
                {
                    continue;
                }

                w[o + 7] += MsTicksI(H1WallHitMs);
                var at = H1WallPx(k, TickIndex);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p))
                    {
                        continue;
                    }

                    if (H1RectTouches(p, at.x, at.y, w[o + 2], 1))
                    {
                        SmHit(p, H1HeatBonus, NabelH1WallTag, true, 0);
                    }
                }
            }
        }
        RaidDamageBoxes.Box[] h1Boxes;

        // 2026-11-21 불 벽 판정 재확인 (사용자: "그림이 없는 곳에서 맞고 점프 중에도 맞는다"): 원작 [CHECK RECT INTERSECTION TO DAMAGEBOX]는 화면 좌표 판정이다.
        //  212-301행 대상 피격 상자: 중심 y = 화면y(= 맵 y - 높이, ScreenY-140b93250) - z - h/2, 깊이 d 미사용), NOTES.md 50-55 / 76-81행.
        //  바닥 사각형 + z 범위 판정이 아니므로 점프한 몸·위쪽 벽 바로 아래에 선 몸(머리 부분)이 화면에서 벽 사각형과 겹치면 원작도 맞는다.
        //  그래서 바꾸지 않는다. 테스트용으로 public (NabelContentTests NabelHeatRectChecks).
        public bool H1RectTouches(PlayerState p, float x, float y, double angle, int dir)
        {
            float qx = NabelArena.Px(p.Position.x), qy = NabelArena.Py(p.Position.y), pz = p.JumpHeight * ProtoSlashRules.HeightPx;

            if (h1Boxes == null)
            {
                h1Boxes = new RaidDamageBoxes.Box[8];
            }

            int n = PlayerDamageBoxes(p, h1Boxes);

            for (int k = 0; k < n; k++)
            {
                var b = h1Boxes[k];

                if (ProtoSlashRules.ScreenRectHits(
                    x,
                    y,
                    angle,
                    dir,
                    HeatRectLen,
                    HeatRectWid,
                    qx + b.X + b.W * .5f,
                    qy - pz - b.Z - b.H * .5f,
                    b.W * .5f,
                    b.H * .5f))
                {
                    return true;
                }
            }

            return false;
        }

        // ---- reinforce wall ----
        void H1CreateReinforce()
        {
            var w = NabelP1Wx;
            bool left = w[H1Rand] == 0; // var_0 == 0 -> CreateLeftReinforce (MAP -150, FIX DIRECTION LEFT); else MAP 1750 RIGHT
            w[H1Rf + 2] = (left ? -150 : 1750) * 100;
            w[H1Rf + 3] = left ? -1 : 1;
            H1RfState(H1RfStart);
        }
        public float H1RfX => NabelP1Wx[H1Rf + 2] / 100f;

        void H1RfState(int st)
        {
            var w = NabelP1Wx;
            w[H1Rf] = st;
            w[H1Rf + 1] = TickIndex;
            w[H1Rf + 4] = st == H1RfMove || st == H1RfStop || st == H1RfPull ? TickIndex + MsTicksI(H1RfHitMs) : int.MaxValue;

            if (st == H1RfPull)
            {
                H1OrbMoveTo(NabelP1MapCenterX + 300 * w[H1Orb + 16], 1300, 4);
            } // PullBack: orb to mapCenterX + 300 x getDir() in 1300 ms EXPO OUT
            if (st == H1RfFinish)
            {
                float dest = H1OrbXf, dist = Math.Abs(dest - H1RfX);
                w[H1Rf + 5] = w[H1Rf + 2];
                w[H1Rf + 6] = (int)Math.Round(dest * 100);
                w[H1Rf + 7] = TickIndex;
                w[H1Rf + 8] = TickIndex + Math.Max(1, MsTicksI((int)Math.Round(dist / 700f * 1000)));
                w[H1Rf + 9] = 3;
            } // START_MOVE SPEED 700 EXPO IN -> CRUSH_START
            if (st == H1RfSweep)
            {
                float x = H1RfX;
                w[H1Rf + 5] = w[H1Rf + 2];
                w[H1Rf + 6] = (x < NabelP1MapCenterX ? 1530 : 0) * 100;
                w[H1Rf + 7] = TickIndex;
                w[H1Rf + 8] = TickIndex + MsTicksI(400);
                w[H1Rf + 9] = 2;
            } // PULL_START 400 REVERSE ACCEL
            Emit("NabelH1Reinforce", Map(H1RfX, NabelP1CenterY), st, -1);
        }

        void UpdateH1Reinforce()
        {
            var w = NabelP1Wx;
            int st = w[H1Rf];

            if (st <= 0)
            {
                return;
            }

            int age = H1Ms(w[H1Rf + 1]);

            if (st == H1RfStart && age >= H1RfStartMs)
            {
                H1RfState(H1RfMove);
                return;
            } // frame 5 ToMove
            if (st == H1RfEnd)
            {
                if (age >= H1RfEndMs)
                {
                    w[H1Rf] = 0;
                }

                return;
            }

            if (st == H1RfMove)
            {
                int limit = w[H1Rf + 3] < 0 ? (-150 + 2000) * 100 : (1750 - 2000) * 100;
                int step = -w[H1Rf + 3] * H1RfSpeed * 100 / 60; // UNIFORM SPEED 15 OFFSET -2000 (own direction)
                w[H1Rf + 2] = w[H1Rf + 3] < 0 ? Math.Min(limit, w[H1Rf + 2] + step) : Math.Max(limit, w[H1Rf + 2] + step);
            }

            if (st == H1RfFinish || st == H1RfSweep)
            {
                float u = Math.Min(1f, (TickIndex - w[H1Rf + 7]) / (float)Math.Max(1, w[H1Rf + 8] - w[H1Rf + 7]));
                w[H1Rf + 2] = (int)Math.Round(w[H1Rf + 5] + (w[H1Rf + 6] - w[H1Rf + 5]) * H1Ease(w[H1Rf + 9], u));

                if (u >= 1)
                {
                    if (st == H1RfFinish)
                    {
                        if (w[H1Orb] > 0)
                        {
                            H1OrbState(H1OrbLast);
                        }

                        Emit("NabelH1Crush", Map(H1RfX, NabelP1CenterY), 0, -1);
                        H1RfState(H1RfSweep);
                    } // CRUSH_START: orb custom 2 + effect
                    else
                    {
                        H1RfState(H1RfEnd);
                    }
                }                                                                                                              // FINISH -> End
                return;
            }

            if (st == H1RfFail)
            {
                return;
            }

            if (TickIndex < w[H1Rf + 4])
            {
                return;
            }

            w[H1Rf + 4] += MsTicksI(H1RfHitMs);
            float x = H1RfX;
            int dir = w[H1Rf + 3];

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (SmAlive(p) && H1RectTouches(p, x, NabelP1CenterY, 0, dir))
                {
                    SmHit(p, H1HeatBonus, NabelH1WallTag, true, 0);
                }
            }

            // fakeredorb / orbdummy damage box (-48 -25 0 100 50 100) -> Fail (Move only)
            if (st == H1RfMove && w[H1Orb] > 0 && w[H1Orb] != H1OrbLast)
            {
                float ox = H1OrbXf, oy = w[H1Orb + 3];

                if (ProtoSlashRules.ScreenRectHits(x, NabelP1CenterY, 0, dir, HeatRectLen, HeatRectWid, ox + 2, oy - 50, 50, 50))
                {
                    H1RfState(H1RfFail);
                    Emit("NabelH1Fail", Map(ox, oy), 0, -1);
                }
            }
        }
        // ---- orb (fakeredorb + orbdummy) ----
        public int H1OrbX => (int)Math.Round(NabelP1Wx[H1Orb + 2] / 100f);
        public float H1OrbXf => NabelP1Wx[H1Orb + 2] / 100f;

        void H1CreateOrb()
        {
            var w = NabelP1Wx;
            w[H1Orb + 2] = w[H1PostX] * 100;
            w[H1Orb + 3] = w[H1PostY];
            w[H1Orb + 4] = w[H1PostX];
            w[H1Orb + 5] = w[H1PostX] + (w[H1PostX] < NabelP1MapCenterX ? H1OrbDest : -H1OrbDest);
            w[H1Orb + 6] = 0;
            w[H1Orb + 10] = -1;
            w[H1Orb + 12] = 0;
            w[H1Orb + 13] = -1;
            w[H1Orb + 14] = 1;
            w[H1Orb + 15] = 0;
            w[H1Orb + 16] = w[H1PostX] < NabelP1MapCenterX ? -1 : 1;
            H1OrbState(H1OrbBase);
            Emit("NabelH1Orb", Map(w[H1PostX], w[H1PostY]), w[H1Orb + 5], -1);
        }

        void H1OrbState(int st)
        {
            var w = NabelP1Wx;
            w[H1Orb] = st;
            w[H1Orb + 1] = TickIndex;

            if (st == H1OrbLoop)
            {
                w[H1Orb + 12] = 1;
                w[H1Orb + 17] = TickIndex + MsTicksI(100);
            }

            if (st == H1OrbLast)
            {
                w[H1Orb + 14] = 0;
                w[H1Orb + 12] = 0;
                w[H1Orb + 10] = -1;

                for (int b = 0; b < H1BeadN; b++)
                {
                    int o = H1Bead + b * H1BeadW;

                    if (w[o] > 0 && w[o] != H1BeadGone)
                    {
                        H1BeadState(b, H1BeadGone);
                    }
                }
            }

            Emit("NabelH1OrbState", Map(H1OrbXf, w[H1Orb + 3]), st, -1);
        }

        void H1OrbMoveTo(float x, int ms, int curve)
        {
            var w = NabelP1Wx;
            w[H1Orb + 7] = w[H1Orb + 2];
            w[H1Orb + 8] = (int)Math.Round(x * 100);
            w[H1Orb + 9] = TickIndex;
            w[H1Orb + 10] = TickIndex + Math.Max(1, MsTicksI(ms));
            w[H1Orb + 11] = curve;
        }

        void H1OrbMoveSpeed(float x, float speed)
        {
            float d = Math.Abs(x - H1OrbXf);
            H1OrbMoveTo(x, (int)Math.Round(d / speed * 1000), 1);
        } // [SPEED] px / s, ACCEL
        public int H1MaxBeads => H1MaxBead;

        void UpdateH1Orb()
        {
            var w = NabelP1Wx;
            int st = w[H1Orb];

            if (st <= 0)
            {
                return;
            }

            int age = H1Ms(w[H1Orb + 1]);

            if (w[H1Orb + 10] >= 0)
            {
                float u = Math.Min(1f, (TickIndex - w[H1Orb + 9]) / (float)Math.Max(1, w[H1Orb + 10] - w[H1Orb + 9]));
                w[H1Orb + 2] = (int)Math.Round(w[H1Orb + 7] + (w[H1Orb + 8] - w[H1Orb + 7]) * H1Ease(w[H1Orb + 11], u));

                if (u >= 1)
                {
                    w[H1Orb + 2] = w[H1Orb + 8];
                    w[H1Orb + 10] = -1;
                }
            }

            if (st == H1OrbBase)
            {
                if (age >= H1OrbBaseMs)
                {
                    H1OrbState(H1OrbLoop);
                }

                return;
            }

            if (st == H1OrbLast)
            {
                if (age >= H1OrbLastMs)
                {
                    w[H1Orb] = 0;
                }

                return;
            }

            if (TickIndex < w[H1Orb + 17])
            {
                return;
            }

            w[H1Orb + 17] += MsTicksI(100); // the custom_0 CHECK TIME 100 triggers
            if (w[H1Orb + 15] == 0)
            {
                w[H1Orb + 15] = 1;
                w[H1Orb + 4] = H1OrbX;
                w[H1Orb + 5] = H1OrbX + (w[H1Orb + 16] < 0 ? H1OrbDest : -H1OrbDest);
                Emit("NabelH1OrbInit", Map(H1OrbXf, w[H1Orb + 3]), w[H1Orb + 5], -1);
                return;
            } // START_ACTION_TRIGGER: INIT
            if (w[H1Rf] == H1RfFail && w[H1Orb + 14] != 0)
            {
                H1OrbState(H1OrbLast);
                return;
            } // FAIL_CHECK_TRIGGER -> SET_LAST_ACTION
            if (w[H1Orb + 13] >= 0 && TickIndex >= w[H1Orb + 13])
            {
                w[H1Orb + 13] = -1;
                w[H1Orb + 12] = 1;
            } // BEAD_CHECK_REOPEN (CHECK TIME EX 300)
            if (w[H1Orb + 14] != 0 && w[H1Orb + 6] >= H1MaxBead)
            { // END_CHECK_TRIGGER: START_LAST + StopWall
                w[H1Orb + 14] = 0;
                w[H1Orb + 12] = 0;
                H1OrbMoveSpeed(w[H1Orb + 5], 200);

                if (w[H1Rf] == H1RfMove)
                {
                    H1RfState(H1RfStop);
                }

                Emit("NabelH1OrbLast", Map(H1OrbXf, w[H1Orb + 3]), 0, -1);
                return;
            }

            if (w[H1Orb + 12] != 0)
            { // BEAD_ROOT_CHECK: the nearest rooted bead within distanceEllipse 100
                int best = -1, bd = int.MaxValue;

                for (int b = 0; b < H1BeadN; b++)
                {
                    int o = H1Bead + b * H1BeadW;

                    if (w[o] != H1BeadRoot)
                    {
                        continue;
                    }

                    int d = H1Ellipse(w[o + 2], w[o + 3], H1OrbXf, w[H1Orb + 3]);

                    if (d <= H1BeadOrbR && d < bd)
                    {
                        bd = d;
                        best = b;
                    }
                }

                if (best >= 0)
                {
                    int o = H1Bead + best * H1BeadW;
                    var carrier = S2Player(w[o + 5]);
                    H1BeadState(best, H1BeadGone);
                    w[H1Delivered]++;

                    if (carrier != null && carrier.Id >= 0 && carrier.Id < 4 && carrier.Hp > 0)
                    {
                        int po = H1Push + carrier.Id * 2;
                        w[po] = NabelArena.Px(carrier.Position.x) >= H1OrbXf ? 1 : -1;
                        w[po + 1] = TickIndex + MsTicksI(150);
                        carrier.StunTime = Mathf.Max(carrier.StunTime, .25f);
                    } // CollisionOrb PULL (프로젝트 해석 e)
                    w[H1Orb + 6] = Math.Min(w[H1Orb + 6] + 1, H1MaxBead);
                    float to = w[H1Orb + 4] + (w[H1Orb + 5] - w[H1Orb + 4]) * (w[H1Orb + 6] / (float)H1MaxBead);
                    H1OrbMoveSpeed(to, 100);
                    w[H1Orb + 12] = 0;
                    w[H1Orb + 13] = TickIndex + MsTicksI(300); // Move SPEED 100 ACCEL, DisableRootCheck
                    Emit("NabelH1OrbPush", Map(H1OrbXf, w[H1Orb + 3]), w[H1Orb + 6], carrier != null ? carrier.Id : -1);
                }
            }
        }

        static int H1Ellipse(float x0, float y0, float x1, float y1)
        {
            float dx = x1 - x0;
            double dy = Math.Truncate((y1 - y0) / .29);
            return (int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy));
        } // distanceEllipse
          // the orb as the boss's hit target while the boss is non-targeted (RaidSimulation.cs player-zone loop; 프로젝트 해석 c).
          //  Returns true when the boss itself must be skipped.
        bool DamageNabelH1Orb(AttackZone zone)
        {
            var w = NabelP1Wx;

            if (!NabelPhase1Active || w.Length < WxLen || w[H1Act] < 0)
            {
                return false;
            }

            if (w[H1Orb] > 0 && w[H1Orb] != H1OrbLast && zone.RoomId == BossRoom && Boss.Hp > 0f && !HasHit(zone, -1))
            {
                var c = Map(H1OrbXf + 2, w[H1Orb + 3]);
                var half = Map(NabelP1MapCenterX + 50, NabelP1CenterY + 25) - Map(NabelP1MapCenterX, NabelP1CenterY);

                if (Intersects(zone, c, new Vector2(Math.Abs(half.x), Math.Abs(half.y))))
                {
                    float st = Boss.Stagger;
                    DamageBoss(zone);
                    Boss.Stagger = st;
                    Emit("NabelH1OrbHit", c, zone.OwnerId, zone.OwnerId);
                }
            }

            return w[H1NonTarget] != 0;
        }

        // ---- beads (fakeredorbbead) ----
        void H1CreateBead()
        {
            var w = NabelP1Wx;

            if (w[H1Orb] <= 0 || w[H1Orb] == H1OrbLast)
            {
                return; // WHICH PASSIVE fakeredorb CHECKED NO > 0
            }

            int slot = -1;

            for (int b = 0; b < H1BeadN; b++)
            {
                if (w[H1Bead + b * H1BeadW] <= 0)
                {
                    slot = b;
                    break;
                }
            }

            if (slot < 0)
            {
                return;
            }

            float ox = H1OrbXf, oy = w[H1Orb + 3], tx = ox, ty = oy;

            if (w[H1Rf] > 0)
            {
                tx = H1RfX + w[H1Rf + 3] * -50;
                ty = NabelP1CenterY;
            } // SET_WALL_POS: t:getX() + dir x -50
            float mx = Math.Max(ox, tx), nx = Math.Min(ox, tx);
            float bx = Math.Max(nx, Math.Min(mx, (tx + ox) / 2 + H1BeadDx[NextRandom() % 6])),
                by = Math.Max(
                310,
                Math.Min(500, (ty + oy) / 2 + H1BeadDy[NextRandom() % 6]));
            int o = H1Bead + slot * H1BeadW;
            w[o + 2] = (int)Math.Round(bx);
            w[o + 3] = (int)Math.Round(by);
            w[o + 4] = 0;
            w[o + 5] = -1;
            w[H1Beads]++;
            H1BeadState(slot, H1BeadBase);
        }

        void H1BeadState(int b, int st)
        {
            var w = NabelP1Wx;
            int o = H1Bead + b * H1BeadW;
            w[o] = st;
            w[o + 1] = TickIndex;

            if (st == H1BeadRoot)
            {
                w[o + 6] = w[o + 2];
                w[o + 7] = w[o + 3];
                w[H1Picks]++;
            }

            Emit("NabelH1Bead", Map(w[o + 2], w[o + 3]), b * 10 + st, w[o + 5]);
        }

        void UpdateH1Beads()
        {
            var w = NabelP1Wx;

            for (int b = 0; b < H1BeadN; b++)
            {
                int o = H1Bead + b * H1BeadW, st = w[o];

                if (st <= 0)
                {
                    continue;
                }

                int age = H1Ms(w[o + 1]);

                if (st == H1BeadGone)
                {
                    if (age >= H1BeadGoneMs)
                    {
                        w[o] = 0;
                        w[o + 5] = -1;
                    }

                    continue;
                }

                if (st == H1BeadBase)
                {
                    w[o + 4] = (int)Math.Round(50 * Math.Min(1f, age / 120f));

                    if (age >= H1BeadBaseMs)
                    {
                        H1BeadState(b, H1BeadWait);
                    }

                    continue;
                } // MOVE_HOVER FRAME 0 2 to z float_height 50
                if (st == H1BeadWait)
                {
                    if (w[H1Orb] <= 0 || w[H1Orb + 14] == 0 && age >= 300 || age >= H1BeadWaitMs)
                    {
                        H1BeadState(b, H1BeadGone);
                        continue;
                    } // isProgress 0 (CHECK TIME 300) / destroy_time 3000
                    int best = -1, bd = int.MaxValue;

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                        {
                            continue;
                        }

                        int d = H1Ellipse(w[o + 2], w[o + 3], NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y));

                        if (d <= H1BeadRootR && d < bd)
                        {
                            bd = d;
                            best = p.Id;
                        }
                    }

                    if (best >= 0)
                    {
                        w[o + 5] = best;
                        H1BeadState(b, H1BeadRoot);
                    }

                    continue;
                }

                // Root: frames 0..3 fly to the carrier (TRACE MOVING TARGET), frame 4 (240 ms) attached at z 60
                var c = S2Player(w[o + 5]);

                if (c == null || c.Hp <= 0 || c.Departed || c.Disconnected || c.RoomId != BossRoom)
                {
                    H1BeadState(b, H1BeadGone);
                    continue;
                } // 프로젝트 해석 f
                float cx = NabelArena.Px(c.Position.x),
                    cy = NabelArena.Py(c.Position.y),
                    u = Math.Min(
                    1f,
                    age / (float)H1BeadRootMs),
                    k = Curve(1, Math.Min(1f, age / 180f));

                if (u >= 1)
                {
                    w[o + 2] = (int)Math.Round(cx);
                    w[o + 3] = (int)Math.Round(cy);
                    w[o + 4] = 60;
                }
                else
                {
                    w[o + 2] = (int)Math.Round(w[o + 6] + (cx - w[o + 6]) * k);
                    w[o + 3] = (int)Math.Round(w[o + 7] + (cy - w[o + 7]) * k);
                    w[o + 4] = 50 + (int)Math.Round(10 * k);
                }
            }
        }

        // a monster hit on a carrier (NabelSm2PlayerDamaged, RaidSimulation.cs damage path; parried hits never get there): not from the heat walls -> DestroySelf
        void NabelH1PlayerDamaged(PlayerState p, AttackZone zone)
        {
            NabelH2PlayerDamaged(p, zone); // round 11: 작열 2 barrier stacks (RaidSimulation.NabelHeatMain2.cs)
            var w = NabelP1Wx;

            if (p == null || zone == null || zone.FromPlayer || w.Length < WxLen)
            {
                return;
            }

            if (zone.Tag == NabelH1WallTag || zone.Tag == NabelP1HeatTag)
            {
                return; // LAST ATTACKER IS INDEX 109121937 109121945 -> kept
            }

            for (int b = 0; b < H1BeadN; b++)
            {
                int o = H1Bead + b * H1BeadW;

                if (w[o] == H1BeadRoot && w[o + 5] == p.Id)
                {
                    H1BeadState(b, H1BeadGone);
                    Emit("NabelH1BeadLost", p.Position, b, p.Id);
                }
            }
        }

        void UpdateH1Push()
        {
            var w = NabelP1Wx;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Id < 0 || p.Id > 3)
                {
                    continue;
                }

                int o = H1Push + p.Id * 2;

                if (w[o + 1] < 0)
                {
                    continue;
                }

                if (TickIndex > w[o + 1] || p.Hp <= 0)
                {
                    w[o + 1] = -1;
                    continue;
                }

                p.Position = NabelP1Clamp(Map(NabelArena.Px(p.Position.x) + w[o] * 800f * FixedStep, NabelArena.Py(p.Position.y)));
            } // PUSH VELOCITY 800, PUSH TIME 150
        }

        // ---- etc_39 donut + punch rect, etc_85 smallscreencircle, etc_36 MassDomeExp ----
        void H1Donut()
        {
            var w = NabelP1Wx;
            Emit("NabelH1Donut", Map(w[H1Hx], w[H1Hy]), 0, -1);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || p.JumpHeight * ProtoSlashRules.HeightPx >= 50)
                {
                    continue;
                }

                int d = H1Ellipse(w[H1Hx], w[H1Hy], NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y));

                if (d <= 750 / 2 && d * 2 > 325)
                {
                    SmHit(p, H1Etc39Bonus, NabelH1Etc39Tag, false, 0);
                }
            }
        }

        void H1PunchRect()
        {
            var w = NabelP1Wx;
            float x0 = BossPx + 100 * NabelBossFacing, y0 = BossPy;
            Emit("NabelH1Punch", Map(x0, y0), NabelBossFacing, -1);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p))
                {
                    continue;
                }

                float dx = (NabelArena.Px(p.Position.x) - x0) * NabelBossFacing, dy = NabelArena.Py(p.Position.y) - y0;

                if (dx >= 0 && dx <= 1500 && Math.Abs(dy) <= 60)
                {
                    SmHit(p, H1Etc39Bonus, NabelH1Etc39Tag, false, 0);
                }
            } // IS IN RECT AREA RECT 1500 x common_5 120, PARENT OFFSET 100 0
        }

        void H1CircleStart()
        {
            var w = NabelP1Wx;
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (SmAlive(Players[i]) && Players[i].Id >= 0 && Players[i].Id < 4)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                {
                    continue;
                }

                if (k-- == 0)
                {
                    w[H1Circle + 2] = p.Id;
                    break;
                }
            }

            w[H1Circle] = 1;
            w[H1Circle + 1] = TickIndex;
            Emit("NabelH1Circle", Boss.Position, w[H1Circle + 2], w[H1Circle + 2]);
        }

        void UpdateH1Circle()
        {
            var w = NabelP1Wx;
            int st = w[H1Circle];

            if (st <= 0)
            {
                return;
            }

            int age = H1Ms(w[H1Circle + 1]);

            if (st == 1)
            {
                var p = S2Player(w[H1Circle + 2]);

                if (p != null)
                {
                    w[H1Circle + 3] = (int)Math.Round(NabelArena.Px(p.Position.x));
                    w[H1Circle + 4] = (int)Math.Round(NabelArena.Py(p.Position.y));
                }

                if (age > H1CircleRelease)
                {
                    w[H1Circle] = 2;
                }
            } // Release (SET MOVE PARENT 0)
            if (age > H1CircleExp + H1CircleEndHit && w[H1Circle] != 3)
            {
                w[H1Circle] = 3; // End frame 1: CIRCLE 130 hit
                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (SmAlive(p)
                        && H1Ellipse(
                            w[H1Circle + 3],
                            w[H1Circle + 4],
                            NabelArena.Px(p.Position.x),
                            NabelArena.Py(p.Position.y)) <= H1CircleR)
                    {
                        SmHit(p, H1CircleBonus, NabelH1CircleTag, false, 0);
                    }
                }

                Emit("NabelH1CircleExp", Map(w[H1Circle + 3], w[H1Circle + 4]), 0, -1);
            }

            if (age > H1CircleExp + 1860)
            {
                w[H1Circle] = 0;
            }
        }

        void UpdateH1Mass()
        {
            var w = NabelP1Wx;

            if (w[H1Mass] < 0)
            {
                return;
            }

            int age = H1Ms(w[H1Mass]);

            if (age >= 30 * H1MassHitMs)
            {
                w[H1Mass] = -1;
                return;
            }

            for (int f = 3; f < 30; f++)
            {
                if (TickIndex == w[H1Mass] + MsTicksI(f * H1MassHitMs))
                { // FRAME SET 3..29: every player, LAST ATTACKSUCCESSES RESET
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (SmAlive(p))
                        {
                            SmHit(p, H1MassBonus, NabelH1MassTag, false, 0);
                        }
                    }

                    break;
                }
            }
        }

        // ---- round 11: etc_84 linemaker 109128484 POS 180 ARG (6 = VerticalLine_2, 0, 0, 180, -500, 1, 4): 5 maplineattack lines (ARG 0 -1 0 0 1 -90,
        //  RECT 1500 x 45 at angle -90 from y - 500) at x = maker + 180 k x facing, 250 k ms apart; Ready 1140 -> Attack frame 1 (+1008, 330 ms) hits
        //  once per player, Line_heat 200 (as 혹한의 회랑's lines). LineMaker2 (POS -360, ARG 7 ...) is hard difficulty only (raidDifficulty() == 1).
        public bool H1LineAt(int k, float tick, out float x, out float age)
        {
            var w = NabelP1Wx;
            x = 0;
            age = -1;

            if (w[H1Ln + 2] < 0)
            {
                return false;
            }

            float t0 = w[H1Ln + 2] + MsTicksI(250 * k);

            if (tick < t0)
            {
                return false;
            }

            age = (tick - t0) / 60f;

            if (age > (1140 + 2328) / 1000f)
            {
                return false;
            }

            x = w[H1Ln] + 180 * k * w[H1Ln + 1];
            return true;
        }

        void UpdateH1Lines()
        {
            var w = NabelP1Wx;

            if (w[H1Ln + 2] < 0)
            {
                return;
            }

            bool any = false;

            for (int k = 0; k < 5; k++)
            {
                float x, age;

                if (!H1LineAt(k, TickIndex, out x, out age))
                {
                    if (age < 0)
                    {
                        any = true;
                    }

                    continue;
                }

                any = true;
                float ms = age * 1000f;

                if (ms < H2LineHitMs || ms > H2LineHitMs + H2LineHitLenMs)
                {
                    continue;
                }

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (!SmAlive(p) || p.Id < 0 || p.Id > 3)
                    {
                        continue;
                    }

                    int bit = k * 4 + p.Id;

                    if ((w[H1Ln + 3] & (1 << bit)) != 0)
                    {
                        continue;
                    }

                    if (Math.Abs(NabelArena.Px(p.Position.x) - x) > 22.5f)
                    {
                        continue;
                    }

                    w[H1Ln + 3] |= 1 << bit;
                    SmHit(p, H2LineBonus, NabelH1LineTag, true, 0);
                }
            }

            if (!any)
            {
                w[H1Ln + 2] = -1;
            }
        }

        // display helpers
        public Vector2 H1BeadPx(int b)
        {
            var w = NabelP1Wx;
            int o = H1Bead + b * H1BeadW;
            return new Vector2(w[o + 2], w[o + 3]);
        }
    }
}
