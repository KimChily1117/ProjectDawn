#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 19: 냉룡 스카사's jump -> dive into the ground -> emerge pattern (user: "오른쪽 맨끝에 있다가. 점프해서 바닥으로 들어가고
    //  나오는 패턴을 분석하고 그걸 통상패턴으로 계속 반복"). Report: Research/BAKAL-SKASA-IMPL-20261120.md "19라운드".
    //  Research/bakal-skasa-impl-20261120/r19/skasa-ai-move-dive.txt, skasa-dive-objects-anis.txt, skasa-warning7.txt):
    //  * skasa.mob [attack action] index 6 = Action/Attack_06_DiveAttack_00_Dive.act ([attack info ex] Default.atk Attack_06), [etc action]
    //    index 7 = Attack_06_DiveAttack_01_Attack.act ([etc attack info ex] Attack_06); SET CUSTOM ACTION 7 hands the dive to the emerge.
    //    Default.atk Attack_06: [damage bonus] 250, down, hit lift up. [cooltime] 30000 / [init cooltime] 15000 (not used: PROJECT RULE in ThinkSkasa).
    //  * DIVE = SkasaP2DiveDown_Body.ani (15 frames, DELAY 120 120 120 620 120 120 120 120 420 120 100 100 100 1500 2000 = 5800 ms; frames 12..14
    //    carry no [DAMAGE BOX] = underground, untargetable from 2200 ms):
    //      f0  Circle/Bottom_00.ani (BOTTOM) at PARENT 200 0 (client)
    //      f4  (980 ms) Attack06_24.ani at the feet; INTERPOLATION MOVE TARGET frames 4..9 OFFSET 200 0 400 PARABOLA (x forward, z only drawn)
    //      f10 (2000 ms) SkasaP2DiveDown_Bottom00 / Front00 / Back01 (client); IS IN FRAME 10 enemies [DISTANCE] < 460, not hit yet -> hit (Attack_06)
    //      CHECK TIME EX 3200: LAST ATTACKSUCCESSES RESET, passive 109086923 (wingslashexpcircle_fx: three rings of ice flowers 600 / 800 / 950 px,
    //        visual only), SHAKING; 3400 trigger 10 ON .. 3500 OFF: enemies 450 <= [DISTANCE] <= 1050 not hit yet -> hit (Attack_06)
    //      f14 (3800 ms) SET CUSTOM ACTION 7 -> EMERGE
    //  * EMERGE = Attack23_Body.ani (27 frames; f0 = no image 1500 ms, then 120 90 90 90 90 250 250 250 250 120 x9 1000 120 120 600 140 x4 = 6460 ms):
    //      ON SET ACTION: [SET FIX DIRECTION] RIGHT when my x < mapCenterX() else LEFT; GET TARGET RANDOM 1 player -> passive 109086924
    //        (warningpassive/skasawarningpassive_7.obj) at the target, [FOLLOWING TARGET] 1 1 0 (follows x and y)
    //      f1  (1500 ms) [TELEPORT] to that passive (MOVE ME); Attack06_24 (x1.1) + Attack06_07 (BOTTOM)
    //      f2  enemies [DISTANCE] < 295 -> an empty behaviour (no hit)
    //      f6  (1980 ms) INTERPOLATION MOVE TARGET frames 6..9 OFFSET 200 0 250 PARABOLA; Circle3/Bottom_00 (BOTTOM) at PARENT 200
    //      f10 (2980 ms) landing SkasaP2JumpLanding_Front00 / Back00 / Bottom00, passive 109086922 (wingslashexpcircle: 12 ice flowers on a
    //        440 px ring, visual only), Circle2/Bottom_01 (BOTTOM)
    //      IS IN FRAME 11 (3100..3220 ms) enemies [DISTANCE] <= 450 not hit yet -> hit (Attack_06)
    //      f21 (5180 ms) Exp_Howling (TARGET 370 0 390), LAST ATTACKSUCCESSES RESET, passive 109086923 (rings, visual)
    //      IS IN FRAME 22 (5300..5900 ms) enemies 450 <= [DISTANCE] <= 1050 not hit yet -> hit (Attack_06)
    //  * the mark (skasa_warning_passive_7.act, Skasa_Warning_Passive_7.ani 34 x 100 ms): frame 0 WarningMark/Circle/Bottom_00.ani (BOTTOM,
    //    WarningFloor_Circle1000 at 60 %, BATCH RELATIVE DELAY 1.5, follows the mark); CHECK TIME EX 10: SET MOVE PARENT + Dive/Attack06_00.ani
    //    (Ice005, BOTTOM); IS IN FRAME 16 (1600..1700 ms) enemies [DISTANCE] < 295 -> hit (Skasa_Warning_Passive_7.atk [damage bonus] 200, down);
    //    CHECK TIME 2350 -> DESTROY.
    // READINGS (round 19, superseded): [FOLLOWING TARGET] 1 1 0 = the mark follows the target's x / y for its whole life (Hismar
    //  flyrushstart's "0 1 0" with POS MAP mapCenterX() TARGET 0 reads the same way: y only); [SET MOVE PARENT] = Skasa (underground) rides with the
    //  mark -- drawn nowhere, the f1 teleport puts it there. So the 1600 ms strike lands on the marked player unless they are invulnerable then
    //  (Tab emergency dodge / i-frames). The z offsets (400 / 250) of the two jumps are drawn by the client only (the sim has no boss z).
    // Damage = DragonEngineBonus(bonus) (round 24: engine (100 + bonus) % x 21/150; was bonus x NabelDamagePerBonus), through DragonHit (zones: invulnerable players are skipped).
    // Round 19 PROJECT RULE (공략 가속, RaidSimulation.BakalRoute.cs): the marked player alive in the room and not hit by the mark's strike
    //  because they were invulnerable from their own dodge (not the commander buff 천계의 염원) is a gimmick success.
    public static class SkasaDiveRules
    {
        public const float JumpPx = 200f, DiveJumpZ = 400f, EmergeJumpZ = 250f, Bonus = 250f, MarkBonus = 200f;
        public const int DiveJump0 = 980,
            DiveJump1 = 2000,
            DiveHit0 = 2000,
            DiveHit1 = 2100,
            DiveHiddenMs = 2200,
            DiveResetMs = 3200,
            DiveRing0 = 3400,
            DiveRing1 = 3500,
            DiveMs = 3800;
        public const float DiveRange = 460f, RingMin = 450f, RingMax = 1050f, LandRange = 450f, MarkRange = 295f;
        public const int EmergeShowMs = 1500,
            EmergeJump0 = 1980,
            EmergeJump1 = 2980,
            LandHit0 = 3100,
            LandHit1 = 3220,
            RoarResetMs = 5180,
            RoarHit0 = 5300,
            RoarHit1 = 5900,
            EmergeMs = 6460;
        public const int MarkHit0 = 1600, MarkHit1 = 1700, MarkLifeMs = 2350;
        //  mark's CHECK TIME EX 10 -> [SET MOVE PARENT] on itself clears it -> the mark follows its target for its first 10 ms only, then stays
        public const int MarkFollowMs = 10;
        // round 20 (user Q-C "after emerging Skasa stays on the ground doing Normal / Tail before diving again"): the ORIGINAL [cooltime] of attack 6
        //  (skasa.mob 30000 ms, counted from the dive's start) is the gap; the first dive still comes at the first think (PROJECT RULE: the
        //  original [init cooltime] 15000 would leave Skasa standing at the far right, round 19 user request)
        public const int DiveCoolMs = 30000;
        // SkasaP2DiveDown_Body.ani / Attack23_Body.ani frame start times (ms) for the client's layered effects
        public static readonly int[] DiveFrameMs = { 0, 120, 240, 360, 980, 1100, 1220, 1340, 1460, 1880, 2000, 2100, 2200, 2300, 3800 };
        public static readonly int[] EmergeFrameMs =
        {
            0,
            1500,
            1620,
            1710,
            1800,
            1890,
            1980,
            2230,
            2480,
            2730,
            2980,
            3100,
            3220,
            3340,
            3460,
            3580,
            3700,
            3820,
            3940,
            4060,
            5060,
            5180,
            5300,
            5900,
            6040,
            6180,
            6320
        };
    }

    public partial class RaidSimulation
    {
        public const string SkasaHitDive = "SkasaDiveHit", SkasaHitMark = "SkasaMarkHit";
        // ---- state (scalars: Clone() copies them; checkpointed; DawnRaidTransport display whitelist) ----
        public int SkasaDives, SkasaMarkTarget = -1, SkasaMarkEvades, SkasaMarkHits;
        public float SkasaMarkX, SkasaMarkY, SkasaDiveFromX, SkasaDiveFromY;

        void ResetSkasaDive()
        {
            SkasaDiveReady = 0;
            SkasaDives = SkasaMarkEvades = SkasaMarkHits = 0;
            SkasaMarkTarget = -1;
            SkasaMarkX = SkasaMarkY = SkasaDiveFromX = SkasaDiveFromY = 0;
        }

        // underground (no [DAMAGE BOX]): dive frames 12..14 and the emerge's empty frame 0 -> untargetable (BossUntargetable)
        public bool SkasaUnderground => InDragonBossRoom && BakalDragon == DragonRules.Skasa && (DragonAction == DragonActDive && DragonRules.Ms(TickIndex - DragonActionTick) >= SkasaDiveRules.DiveHiddenMs
         || DragonAction == DragonActEmerge && DragonRules.Ms(TickIndex - DragonActionTick) < SkasaDiveRules.EmergeShowMs)
         || DragonGmUntargetable /* round 21: Hismar WideExplosion in the air (z 900+, shadow object off) -- also hides the shadow */
         || HismarRcUntargetable /* round 22: Hismar's RoarCenterFly / Land in the air or behind the back wall */
         || HismarP2Untargetable /* 2026-12-09 restore round 6: PhaseShift / RoarFront in the air (RaidSimulation.HismarPhase2.cs) */;
        public Vector2 SkasaMarkPosition => new Vector2(SkasaMarkX, SkasaMarkY);
        public int SkasaDiveReady; // round 20: attack 6's cooltime end (tick)
        bool TryStartSkasaDive()
        {
            if (TickIndex < SkasaDiveReady)
            {
                return false;
            }

            StartSkasaDive();
            return true;
        }

        void StartSkasaDive()
        {
            SetDragonAction(DragonActDive);
            SkasaDives++;
            SkasaDiveReady = TickIndex + DragonRules.Ticks(SkasaDiveRules.DiveCoolMs);
            SkasaDiveFromX = Boss.Position.x;
            SkasaDiveFromY = Boss.Position.y;
            Emit("SkasaDive", Boss.Position, DragonFacing, -1);
        }

        // a parabola in x (map px forward by facing); the z arc is the client's
        void SkasaJumpStep(int ms, int t0, int t1)
        {
            float f = Math.Max(0f, Math.Min(1f, (ms - t0) / (float)(t1 - t0)));
            Boss.Position = DragonRules.Clamp(
                CurrentDragonGeo,
                new Vector2(SkasaDiveFromX + DragonFacing * f * SkasaDiveRules.JumpPx / DragonRules.PxX, SkasaDiveFromY));
        }

        // [DISTANCE] checks of one hit segment (enemies alive in the room; one hit per player per segment through DragonBodyHits)
        void SkasaDistanceHits(Vector2 centre, float min, float max, bool inclusiveMax, int segment, float bonus, string tag)
        {
            var c = DragonRules.Px(CurrentDragonGeo, centre);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                int bit = 1 << (segment * 4 + p.Id);

                if ((DragonBodyHits & bit) != 0 || p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                int d = SkasaRules.Distance(DragonRules.Px(CurrentDragonGeo, p.Position), c);

                if (d < min || (inclusiveMax ? d > max : d >= max))
                {
                    continue;
                }

                DragonBodyHits |= bit;
                DragonHit(p, bonus, tag, segment);
            }
        }

        void StepSkasaDive(int ms)
        {
            if (ms >= SkasaDiveRules.DiveJump0)
            {
                SkasaJumpStep(ms, SkasaDiveRules.DiveJump0, SkasaDiveRules.DiveJump1);
            }

            if (ms >= SkasaDiveRules.DiveHit0 && ms < SkasaDiveRules.DiveHit1)
            {
                SkasaDistanceHits(Boss.Position, 0f, SkasaDiveRules.DiveRange, false, 0, SkasaDiveRules.Bonus, SkasaHitDive);
            }

            // 3200 LAST ATTACKSUCCESSES RESET: the ring segment (1) has its own bits
            if (ms >= SkasaDiveRules.DiveRing0 && ms < SkasaDiveRules.DiveRing1)
            {
                SkasaDistanceHits(
                    Boss.Position,
                    SkasaDiveRules.RingMin,
                    SkasaDiveRules.RingMax,
                    true,
                    1,
                    SkasaDiveRules.Bonus,
                    SkasaHitDive);
            }

            if (ms >= SkasaDiveRules.DiveMs)
            {
                StartSkasaEmerge();
            }
        }

        void StartSkasaEmerge()
        {
            SetDragonAction(DragonActEmerge);
            var g = CurrentDragonGeo;
            DragonFacing = DragonRules.Px(g, Boss.Position).x < g.CentreX ? 1 : -1; // [SET FIX DIRECTION] by mapCenterX()
                                                                                    // GET TARGET RANDOM 1 (players alive in the room; server RNG)
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoom)
                {
                    n++;
                }
            }

            SkasaMarkTarget = -1;

            if (n > 0)
            {
                int pick = (int)(NextRandom() % (uint)n);

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                    {
                        continue;
                    }

                    if (pick-- == 0)
                    {
                        SkasaMarkTarget = p.Id;
                        SkasaMarkX = p.Position.x;
                        SkasaMarkY = p.Position.y;
                        break;
                    }
                }
            }

            if (SkasaMarkTarget < 0)
            {
                SkasaMarkX = Boss.Position.x;
                SkasaMarkY = Boss.Position.y;
            }

            Emit("SkasaDiveMark", SkasaMarkPosition, 0, SkasaMarkTarget);
        }

        PlayerState SkasaMarkPlayer()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == SkasaMarkTarget)
                {
                    return Players[i];
                }
            }

            return null;
        }

        void StepSkasaEmerge(int ms)
        {
            if (SkasaMarkTarget >= 0 && ms < SkasaDiveRules.MarkFollowMs)
            {
                var t = SkasaMarkPlayer();

                if (t != null && t.Hp > 0 && !t.Departed && t.RoomId == BossRoom)
                {
                    SkasaMarkX = t.Position.x;
                    SkasaMarkY = t.Position.y;
                }
            }

            if (ms < SkasaDiveRules.EmergeShowMs)
            {
                return;
            }

            if (DragonSub == 0)
            {
                DragonSub = 1;
                DragonSubTick = TickIndex; // f1: [TELEPORT] to the mark
                Boss.Position = DragonRules.Clamp(CurrentDragonGeo, SkasaMarkPosition);
                SkasaDiveFromX = Boss.Position.x;
                SkasaDiveFromY = Boss.Position.y;
                Emit("SkasaEmerge", Boss.Position, DragonFacing, -1);
            }

            if (ms >= SkasaDiveRules.MarkHit0 && ms < SkasaDiveRules.MarkHit1 && SkasaMarkTarget >= 0)
            {
                if (DragonSub == 1)
                {
                    DragonSub = 2;
                    SkasaMarkVerdict();
                }

                SkasaDistanceHits(SkasaMarkPosition, 0f, SkasaDiveRules.MarkRange, false, 0, SkasaDiveRules.MarkBonus, SkasaHitMark);
            }

            if (ms >= SkasaDiveRules.EmergeJump0)
            {
                SkasaJumpStep(ms, SkasaDiveRules.EmergeJump0, SkasaDiveRules.EmergeJump1);
            }

            if (ms >= SkasaDiveRules.LandHit0 && ms < SkasaDiveRules.LandHit1)
            {
                SkasaDistanceHits(Boss.Position, 0f, SkasaDiveRules.LandRange, true, 1, SkasaDiveRules.Bonus, SkasaHitDive);
            }

            if (ms >= SkasaDiveRules.RoarHit0 && ms < SkasaDiveRules.RoarHit1)
            {
                SkasaDistanceHits(
                    Boss.Position,
                    SkasaDiveRules.RingMin,
                    SkasaDiveRules.RingMax,
                    true,
                    2,
                    SkasaDiveRules.Bonus,
                    SkasaHitDive);
            }

            if (ms >= SkasaDiveRules.EmergeMs)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        // the gimmick check at the mark's first strike tick: in range and invulnerable from the player's own dodge = evaded (공략 가속)
        void SkasaMarkVerdict()
        {
            var t = SkasaMarkPlayer();

            if (t == null || t.Hp <= 0 || t.Departed || t.RoomId != BossRoom)
            {
                return;
            }

            int d = SkasaRules.Distance(DragonRules.Px(CurrentDragonGeo, t.Position), DragonRules.Px(CurrentDragonGeo, SkasaMarkPosition));
            // own dodge = the Tab emergency dodge's .32 s i-frames (RaidSimulation.cs: Invulnerable .32, Cooldowns[Dash] 1.6) started within them;
            //  hit-reaction / parry-grace / commander-buff invulnerability does not count
            bool dodging = t.Invulnerable > 0f && t.Cooldowns[(int)SkillId.Dash] >= 1.6f - .34f && !BakalInvincibleActive;
            bool evaded = d >= SkasaDiveRules.MarkRange || dodging;

            if (evaded)
            {
                SkasaMarkEvades++;
                Emit("SkasaMarkEvade", t.Position, 0, t.Id);
                GrantBakalAccel(BakalAccelRules.KindDiveMark);
            }
            else
            {
                SkasaMarkHits++;
            }
        }
    }
}
