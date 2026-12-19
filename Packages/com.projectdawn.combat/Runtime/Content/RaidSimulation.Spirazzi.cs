#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-20 round 10: 사룡 스피라찌 (Sparazzi, 109014470) -- minimal original version, the scope of Skasa (user decisions 2026-11-20:
    //  body ANIs from animation/00_raid + Normal_Att_0 + Normal_Att_2; Research/BAKAL-SKASA-IMPL-20261120.md "10라운드").
    //  * sparazzi.mob: [attack action] 1 = Raid/Normal_Att_0.act, 5 = Raid/Normal_Att_2.act; [cooltime] 5000 / 7000, [init cooltime]
    //    2500 / 3500; [ai pattern] Ai/Raid/Sparazzi_1Phase.lua; [init visible hide]; [allow damage state info] 0 20000; no [think term] line.
    //  * Sparazzi_1Phase.lua: target in area 600 500 200 200 -> in order getrandomIsPercent 20 -> 25, 20 -> 9, 25 -> 12, 25 -> 27, 20 -> 28,
    //    25 -> 17, 25 -> 22, 30 -> 5 (Normal_Att_2), 30 -> 1 (Normal_Att_0), 30 -> 3; a skill in cooltime falls through to the next line.
    //    The second area (1000 1000 100 100) only names skills that are not built. Built here: 5 and 1; the others count as in cooltime.
    //    (2026-12-09 restore round 3: 17 / 21 / 22 / 28 built in RaidSimulation.SpirazziRestore.cs; 13 / 25 / 26 still count as in cooltime.)
    //  * Raid/Normal_Att_0.act + 00_Raid/Normal_Att_0.ani (2760 ms): frame 1 SIMPLE WARNING (750, 120) 600 / 1340 ms; frame 4 (1360) SET SPEED
    //    X 1000, frame 6 (1520) SET SPEED X 0 + normalatt_0.obj (109085225) at (600, 120) with hit_dist 300: NormalAtt_0_Basic.act CHECK TIME EX
    //    80 IMMEDIATE, players at [DISTANCE] <= 300 and z < 150 -> all of them hit (NormalAtt_0.atk bonus 200), then the trigger is off;
    //    dummy_loop.ani frame 2 (200 ms) destroys it. Frame 11 (2600 ms): gacha 10 Normal_Att_1 / 10 Normal_Att_2 / 10 Bite_Start / 70 none.
    //  * Raid/Normal_Att_2.act + Normal_Att_2.ani (2860 ms): frame 1 SIMPLE WARNING (750, 0) 600 / 1340; frame 3 (1300) SET SPEED X 1000,
    //    frame 5 (1460) SET SPEED X 0 + normalatt_2.obj (109085223) at (580, 0) hit_dist 300 (NormalAtt_2.atk bonus 300); frame 11 (2700)
    //    gacha 10 Normal_Att_0 / 10 Normal_Att_1 / 10 Bite_Start / 70 none.
    //    Not applied (labelled): frame 5's four small/bigdroppoison objects (they make the poison swamps of the 독기 / 늪 system, scope §10),
    //    damage_pos.obj (size 0 = no hit; its stone particles are not drawn), the poison status of NormalAtt_2.atk.
    //  * Raid/Proc.act trigger 3: CHECK TIME 1500, standing, more than partyMemberCount() * 0.5 players [IS FRONTPOS] -> gacha 70 Spin
    //    (Raid/Rotate.act, frame 4 = 640 ms MY OPPOSITE DIRECTION + stand) / 30 BackJump (not built). IS FRONTPOS read as "not in front"
    //    (as for Hismar; 미확인).
    //  * Raid/Incomming.act (00_Raid/Incomming.ani; TELEPORT MAP o:incomming_x 1355 MAP o:map_top_y 0, frame 35 TELEPORT (1355, o:map_center_y 230);
    //    frame 35 also turns on [HP LIMIT ON] 50 % (the phase-2 gate, not applied as for Skasa / Hismar); frame 45 = 5460 ms SET DIRECTION LEFT +
    //    SET ATTACK ACTION SpawnZombie (not built -> stand)); Raid/Last.act (Last_1phase.ani 2420 ms); Raid/Neutralize.act (Groggy_Loop.ani).
    //    ThinkMs below = 500, the Skasa / Eldir value, until the user decides.
    public static class SpirazziRules
    {
        public const int ThinkMs = 500; // 미확인 (see above)
        public const int IncomingTeleportMs = 4080; // raid/incomming.act frame 35: TELEPORT MAP o:incomming_x MAP o:map_center_y
        public const int Cool0Ms = 5000, Cool1Ms = 7000, InitCool0Ms = 2500, InitCool1Ms = 3500;
        public const float AFront = 600, ABack = 500, AUp = 200, ADown = 200;
        // (percent, attack action) lines of Sparazzi_1Phase.lua area A; built: 5 (Normal_Att_2) and 1 (Normal_Att_0)
        public static readonly int[] AreaALines = { 20, 25, 20, 9, 25, 12, 25, 27, 20, 28, 25, 17, 25, 22, 30, 5, 30, 1, 30, 3 };
        public const float BFront = 1000, BBack = 1000, BUp = 100, BDown = 100; // round 20: the lua's far block
        public static readonly int[] AreaBLines = { 20, 25, 20, 26, 25, 27, 20, 28, 25, 20, 25, 18, 25, 16, 30, 21, 30, 23 };
        public const int TurnCheckMs = 1500, TurnFlipMs = 640, TurnSpinPercent = 70;
        public const int Att0Ms = 2760, Att0LungeStart = 1360, Att0LungeEnd = 1520, Att0HitMs = 1520, Att0ChainMs = 2600;
        public const float Att0HitX = 600f, Att0HitY = 120f, Att0Bonus = 200f;
        public const int Att2Ms = 2860, Att2LungeStart = 1300, Att2LungeEnd = 1460, Att2HitMs = 1460, Att2ChainMs = 2700;
        public const float Att2HitX = 580f, Att2HitY = 0f, Att2Bonus = 300f;
        public const float LungePxPerMs = 1f, HitDist = 300f, HitZ = 150f;
        public const int HitCheckMs = 80, HitLifeMs = 200, WarnSize = 600, WarnMs = 1340;
    }

    public partial class RaidSimulation
    {
        public const string SpirazziHitAtt0 = "SpirazziAtt0Hit", SpirazziHitAtt2 = "SpirazziAtt2Hit";

        public static bool SpirazziObjectKind(NabelObjectiveKind k) => k == NabelObjectiveKind.SpirazziHit0
            || k == NabelObjectiveKind.SpirazziHit2;

        void ThinkSpirazzi()
        {
            if (TickIndex >= DragonTurnReady && !DragonTurnProcOff && !SpzRotateOff) // round 8: proc T2 turns the rotate trigger OFF until PoisonSock_End // 2026-12-09 restore round 4: proc T1 OFF between T11 and ShiftTo2Phase
            {
                DragonTurnReady = TickIndex + DragonRules.Ticks(SpirazziRules.TurnCheckMs);
                int party = 0, behind = 0;

                for (int i = 0; i < Players.Count; i++)
                {
                    var p = Players[i];

                    if (p.Departed)
                    {
                        continue;
                    }

                    party++;

                    if (p.Hp > 0 && p.RoomId == BossRoom && !DragonInFront(p))
                    {
                        behind++;
                    }
                }

                if (behind > party * .5f && NextRandom() % 100 < SpirazziRules.TurnSpinPercent)
                {
                    BeginDragonTurn();
                    return;
                } // else BackJump: not built
            }

            if (TickIndex < DragonNextThink)
            {
                return;
            }

            DragonNextThink = TickIndex + DragonRules.Ticks(SpirazziRules.ThinkMs);
            DragonThinks++;

            if (ThinkSpzMain())
            {
                return; // 2026-12-09 restore round 8: Sparazzi_1Phase_main.lua / 2Phase_main.lua during PoisonFume (RaidSimulation.SpirazziMain.cs)
            }

            var t = DragonTarget();

            if (t == null)
            {
                return;
            }

            // Sparazzi_1Phase.lua: the near block (600 500 200 200), then -- when nothing was set -- the far block (1000 1000 100 100) (round 20: the far
            //  block and line 27 NearAttBreath, RaidSimulation.DragonGimmicks.cs)
            // 2026-12-09 restore round 4: phase 2 = Sparazzi_2Phase.lua (near block 400 200 200 200, its own lines; the far block is the same)
            if (Boss.Phase >= 2)
            {
                if (DragonInArea(t, SpirazziPhase2Rules.AFront, SpirazziPhase2Rules.ABack, SpirazziPhase2Rules.AUp, SpirazziPhase2Rules.ADown)
                    && SpirazziLines(SpirazziPhase2Rules.AreaALines))
                {
                    return;
                }
            }
            else if (DragonInArea(t, SpirazziRules.AFront, SpirazziRules.ABack, SpirazziRules.AUp, SpirazziRules.ADown)
                && SpirazziLines(SpirazziRules.AreaALines))
            {
                return;
            }

            if (DragonInArea(t, SpirazziRules.BFront, SpirazziRules.BBack, SpirazziRules.BUp, SpirazziRules.BDown))
            {
                SpirazziLines(SpirazziRules.AreaBLines);
            }
        }

        bool SpirazziLines(int[] lines)
        {
            for (int i = 0; i < lines.Length; i += 2)
            {
                if (NextRandom() % 100 >= (uint)lines[i])
                {
                    continue;
                }

                int a = lines[i + 1];

                if (a == 5 && TickIndex >= DragonReady1)
                {
                    StartDragonAttack(1, SpirazziRules.Cool1Ms);
                    return true;
                }

                if (a == 1 && TickIndex >= DragonReady0)
                {
                    StartDragonAttack(0, SpirazziRules.Cool0Ms);
                    return true;
                }

                if (a == 27 && TryStartSpirazziBreath())
                {
                    return true;
                }

                if (a == 18 && TryStartSpirazziLR())
                {
                    return true;   // round 21 LRBreath / BottomBreath (RaidSimulation.DragonGimmicks21.cs)
                }

                if (a == 16 && TryStartSpirazziBB())
                {
                    return true;
                }

                if (a == 20 && TryStartSpirazziFB())
                {
                    return true;   // round 22 FBreath (body sweep) / SwampSock (no pull), RaidSimulation.DragonGimmicks22.cs
                }

                if (a == 23 && TryStartSpirazziSS())
                {
                    return true;
                }

                if (a == 3 && TryStartSpzAtt1())
                {
                    return true;      // 2026-11-22 BAKAL-VARIETY round 1: Normal_Att_1 / Bite_Start / Pressure (RaidSimulation.BakalVariety.cs)
                }

                if (a == 12 && TryStartSpzBite())
                {
                    return true;
                }

                if (a == 9 && TryStartSpzPressure())
                {
                    return true;
                }

                if ((a == 0 || a == 2 || a == 4 || a == 8 || a == 14) && Boss.Phase >= 2 && TryStartSpirazziPhase2(a))
                {
                    return true; // 2026-12-09 restore round 4: 0_Left / 1_Right / 2_Double / 4_Pressure / TailPut (RaidSimulation.SpirazziPhase2.cs)
                }

                if (a == 25 && TryStartSpzSpawnZombie())
                {
                    return true; // 2026-12-09 restore round 8: SpawnZombie / ZombieFrenzy (RaidSimulation.SpirazziMain.cs)
                }

                if (a == 26 && TryStartSpzFrenzy())
                {
                    return true;
                }

                if ((a == 17 || a == 21 || a == 22 || a == 28) && TryStartSpirazziRestore(a))
                {
                    return true; // 2026-12-09 restore round 3: PoisonBreath / ChaseDrop / PoisonRain / JumpDown (RaidSimulation.SpirazziRestore.cs)
                }
                // any other line: not built = in cooltime -> the next line
            }

            return false;
        }

        void SpirazziLunge(int ms, int start, int end)
        {
            if (ms < start)
            {
                return;
            }

            float px = Math.Min(ms, end) - start;
            var g = CurrentDragonGeo;
            var p = DragonRules.Px(g, new Vector2(DragonLungeFromX, Boss.Position.y));
            float x = Math.Max(g.MinX, Math.Min(g.MaxX, p.x + DragonFacing * px * SpirazziRules.LungePxPerMs));
            Boss.Position = new Vector2((x - g.CentreX) / DragonRules.PxX, Boss.Position.y);
        }

        void StepSpirazziAtt0(int ms)
        {
            SpirazziLunge(ms, SpirazziRules.Att0LungeStart, SpirazziRules.Att0LungeEnd);

            if (DragonSub == 0 && ms >= SpirazziRules.Att0HitMs)
            {
                DragonSub = 1;
                SpawnDragonObject(
                    NabelObjectiveKind.SpirazziHit0,
                    DragonPoint(SpirazziRules.Att0HitX, SpirazziRules.Att0HitY),
                    DragonFacing);
                Emit("SpirazziHit", Boss.Position, 0, -1);
            }

            if (DragonSub == 1 && ms >= SpirazziRules.Att0ChainMs)
            {
                DragonSub = 2;
                uint r = NextRandom() % 100; // gacha(5,10, 6,10, 7,10, 8,70): 5 Normal_Att_1, 6 Normal_Att_2, 7 Bite_Start (2026-11-22: 5 / 7 built)
                if (r < 10)
                {
                    StartSpzAtt1();
                    return;
                }

                if (r < 20)
                {
                    StartDragonAttack(1, SpirazziRules.Cool1Ms);
                    return;
                }

                if (r < 30)
                {
                    StartSpzBite();
                    return;
                }
            }

            if (ms >= SpirazziRules.Att0Ms)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        void StepSpirazziAtt2(int ms)
        {
            SpirazziLunge(ms, SpirazziRules.Att2LungeStart, SpirazziRules.Att2LungeEnd);

            if (DragonSub == 0 && ms >= SpirazziRules.Att2HitMs)
            {
                DragonSub = 1;
                SpawnDragonObject(
                    NabelObjectiveKind.SpirazziHit2,
                    DragonPoint(SpirazziRules.Att2HitX, SpirazziRules.Att2HitY),
                    DragonFacing);
                Emit("SpirazziHit", Boss.Position, 2, -1);
                SpirazziAtt2Drops();
            } // round 21: frame 5's four poison drops -> swamps (RaidSimulation.DragonGimmicks21.cs)
            if (DragonSub == 1 && ms >= SpirazziRules.Att2ChainMs)
            {
                DragonSub = 2;
                uint r = NextRandom() % 100; // gacha(8,10, 9,10, 10,10, 11,70): 8 Normal_Att_0, 9 Normal_Att_1, 10 Bite_Start (2026-11-22: 9 / 10 built)
                if (r < 10)
                {
                    StartDragonAttack(0, SpirazziRules.Cool0Ms);
                    return;
                }

                if (r < 20)
                {
                    StartSpzAtt1();
                    return;
                }

                if (r < 30)
                {
                    StartSpzBite();
                    return;
                }
            }

            if (ms >= SpirazziRules.Att2Ms)
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
            }
        }

        void UpdateSpirazziObjects()
        {
            if (BakalDragon != DragonRules.Spirazzi)
            {
                return;
            }

            bool dead = false;
            var g = CurrentDragonGeo;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (!o.Active || !SpirazziObjectKind(o.Kind))
                {
                    continue;
                }

                int age = TickIndex - o.SpawnTick, ms = DragonRules.Ms(age);

                if (ms >= SpirazziRules.HitLifeMs || CurrentDragonDead)
                {
                    o.Active = false;
                    dead = true;
                    continue;
                }

                int idx = ms / SpirazziRules.HitCheckMs;

                if (o.State != 0 || o.Progress > idx)
                {
                    continue;
                }

                o.Progress = idx + 1; // CHECK TIME EX 80 IMMEDIATE (0, 80, 160 ms)
                var c = DragonRules.Px(g, o.Position);
                int hit = 0;

                for (int k = 0; k < Players.Count; k++)
                {
                    var p = Players[k];

                    if (p.Hp <= 0 || p.Departed || p.RoomId != o.RoomId)
                    {
                        continue;
                    }

                    if (p.JumpHeight * DragonRules.HeightPx < SpirazziRules.HitZ
                        && SkasaRules.Distance(DragonRules.Px(g, p.Position), c) <= (o.Variant == 1
                            ? BakalVarietyRules.Att1HitDist
                            : SpirazziRules.HitDist))
                    {
                        hit++; /* 2026-11-22: Variant 1 = Normal_Att_1's object (ARG hit_dist 200) */
                        bool two = o.Kind == NabelObjectiveKind.SpirazziHit2;
                        DragonHit(
                            p,
                            two ? SpirazziRules.Att2Bonus : SpirazziRules.Att0Bonus,
                            two ? SpirazziHitAtt2 : SpirazziHitAtt0,
                            o.Id);
                    }
                }

                if (hit > 0)
                {
                    o.State = 1; // [SET TRIGGER ENABLE] 0 OFF after the first check that finds a player
                }
            }

            if (dead)
            {
                EldirObjects.RemoveAll(o => !o.Active && SpirazziObjectKind(o.Kind));
            }
        }
    }
}
