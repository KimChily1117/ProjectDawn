#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v95 예정된 멸망 전조: the clear spheres, the small guard circles and Nabel's shield -- from the source data
    //  (dump: Research/nabel-patterns-20261109/clear-sphere-dump.txt, proc-pretty.txt).
    //  proc.act: c:is_clear_time = 1 from the mode start until proc_during_time >= 50000. One ClearSphereManager (109126820)
    //   follows every player. wait.act [ON DAMAGE MOVE PARENT] while is_clear_time: a hit from the monster team (no status damage)
    //   -> create.act: clear_energy_count <= clear_energy_max_count (20) and the player is not in the character-parrying state
    //   -> ClearSphere (109126819) at the player, dir = -1 / +1; the manager waits create_wait_term 1000 ms.
    //  ClearSphere: basic.act clear_energy_count + 1 (never reset: it counts for the whole fight) -> start.act PARABOLA 500 ms to
    //   OFFSET rr(60,80) * dir, rr(-12,12), z 130 -> wait.act.
    //  50 s: ATTACK 33 clearstart.act (ClearStart.ani 10700 ms to f88): f7 700 ms TELEPORT centre, f12 2100 ms
    //   ClearBallActiveManager (max_time 4000): every 4000 / clear_energy_count ms (IMMEDIATE) the waiting sphere farthest from it
    //   -> activatewait.act: VIOLET warning CIRCLE 200 TIME 1500; f15 1500 ms BoomDome063, hit DISTANCE < 100 ([damage bonus new] 200);
    //   a character parry -> stopexp.act (BoomRadial016, the sphere is gone); else f17 1700 ms -> activate.act (+70 z, 1000 ms)
    //   -> absorb.act: to Nabel (OFFSET -20 1 150) in 300 ms, f3 MONSTER SHIELD APPENDAGE c:nabel_barrier_value = maxHP * 0.002
    //   [IS INCREASE TYPE], current_clear_energy + 1. f14 2300 ms CastingEffectObject (6700 ms). f88 10700 ms -> Fire_Clear (ATTACK 8).
    //  fire_clear_4.act f98 (9800 ms): [IS IN MONSTER SHIELD] ON -> ATTACK 38 clearend.act (5100 ms): MOVE centre z 60 over f0-8,
    //   frames 10 15 ... 45 hit every player (default attack info, [damage bonus new] 150) with FinishExGravity_Back04.
    //  Four-player rule (user: half the counts, double the value): at most 10 spheres (source 20), each 0.4 % of max HP (source 0.2 %).
    //  Assumptions: [TIME] 500 of the increase-type shield is its fill time (other uses of the tag give lifetimes in ms; 0 = no end),
    //   so the shield stays until it is broken; the PARABOLA path is drawn as a straight move with an eased rise.
    //  Not reproduced: a sphere made for a banished player (side map), SHAKING.
    public partial class RaidSimulation
    {
        public const int NabelSphereMax = 10, SphereN = 12;
        public const float NabelSphereShieldRate = .004f;
        // records: 0 id, 1 state (0 start, 1 wait, 2 activatewait, 3 activate, 4 absorb), 2 state tick, 3 x, 4 y, 5 z (px),
        //  6 from x, 7 from y, 8 to x, 9 to y, 10 warning zone id, 11 from z
        public List<float> NabelSpheres = new List<float>();
        // 0 clear_energy_count, 1 next id, 2 clearstart tick (-1 none), 3 activations done, 4 current_clear_energy,
        //  5 clearend start tick (-1 none), 6 clearend hits done, 7 fire_clear_4 shield check done
        public int[] NabelSphereQ = NewSphereQ();
        public int[] NabelSphereNext = new int[0]; // per player: the tick its manager is back in wait.act
        static int[] NewSphereQ() => new[] { 0, 1, -1, 0, 0, -1, 0, 0 };

        public bool NabelClearTime => NabelElementCycleActive
            && NabelModeStartTick >= 0
            && NabelModeStage < 2
            && TickIndex >= NabelModeChangeUntil;
        public float NabelShield => NabelElementCycleActive ? NabelCoop.Shield : 0f;

        // Share of the shield that is left, of everything the spheres gave (for the gauge).
        public float NabelShieldShare
        {
            get
            {
                double given = NabelSphereQ[4] * (double)RaidHp.Round((double)Boss.MaxHp * NabelSphereShieldRate); // 2026-12-11 integer shield (one rounded grant per sphere)
                return given <= 0 ? 0f : (float)Math.Max(0d, Math.Min(1d, NabelCoop.Shield / given));
            }
        }
        public bool NabelClearStartActive => NabelSphereQ[2] >= 0;
        public bool NabelClearEndActive => NabelSphereQ[5] >= 0;

        void ResetNabelClearSphere()
        {
            NabelSpheres.Clear();
            NabelSphereQ = NewSphereQ();
            NabelSphereNext = new int[0];

            if (IsNabel)
            {
                NabelCoop.Shield = 0;
            }
        }

        // wait.act [ON DAMAGE MOVE PARENT]
        void NabelSphereOnDamage(PlayerState p, AttackZone zone)
        {
            if (!NabelClearTime || zone.FromPlayer || p.RoomId != BossRoom || p.Hp <= 0)
            {
                return;
            }

            if (NabelSphereNext.Length != Players.Count)
            {
                var a = new int[Players.Count];
                Array.Copy(NabelSphereNext, a, Math.Min(a.Length, NabelSphereNext.Length));
                NabelSphereNext = a;
            }

            if (TickIndex < NabelSphereNext[p.Id])
            {
                return;
            }

            NabelSphereNext[p.Id] = TickIndex + MsTicks(1000); // create.act holds the manager for create_wait_term
            if (NabelSphereQ[0] > NabelSphereMax || NabelGuard.IsActive(p.Guard, TickIndex))
            {
                return;
            }

            SpawnNabelSphere(PxOf(p), PyOf(p), NextRandom() % 2 == 0 ? -1 : 1);
        }

        void SpawnNabelSphere(float x, float y, int dir)
        {
            int id = NabelSphereQ[1]++;
            NabelSphereQ[0]++;
            NabelSpheres.AddRange(new[] { (float)id, 0, TickIndex, x, y, 0, x, y, x + Rr(60, 80) * dir, y + Rr(-12, 12), -1, 0 });
            Emit("NabelSphereSpawn", Map(x, y), id, -1);
        }

        // Test / review only: spheres as if players had been hit there.
        public void ResetForSphereTest(params float[] xy)
        {
            for (int i = 0; i + 1 < xy.Length; i += 2)
            {
                SpawnNabelSphere(xy[i], xy[i + 1], i % 4 == 0 ? 1 : -1);
            }
        }

        void SphereState(int b, int state)
        {
            NabelSpheres[b + 1] = state;
            NabelSpheres[b + 2] = TickIndex;
            NabelSpheres[b + 6] = NabelSpheres[b + 3];
            NabelSpheres[b + 7] = NabelSpheres[b + 4];
            NabelSpheres[b + 11] = NabelSpheres[b + 5];
        }

        // A character parried the explosion of a sphere: stopexp.act.
        void NabelSphereParried(AttackZone zone)
        {
            for (int b = 0; b + SphereN <= NabelSpheres.Count; b += SphereN)
            {
                if ((int)NabelSpheres[b + 10] == zone.Id && (int)NabelSpheres[b + 1] == 2)
                {
                    Emit("NabelSphereStop", Map(NabelSpheres[b + 3], NabelSpheres[b + 4]), NabelSpheres[b + 5], -1);
                    NabelSpheres.RemoveRange(b, SphereN);
                    return;
                }
            }
        }

        // ATTACK 33 clearstart.act
        void BeginNabelClearStart()
        {
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            PlayNabelBody(9);
            NabelSphereQ[2] = TickIndex;
            NabelSphereQ[3] = 0;
            NabelSphereQ[7] = 0;
            PlanAt(0, 0, 3, -1, 0, 0, false);
            PlanAt(700, 700, 0, NabelArena.CenterX, NabelArena.CenterY, 0, false); // SET DIRECTION LEFT, f7 TELEPORT centre
            NabelActionEndTick = int.MaxValue;
            Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 전조 · 작은 보라 원 Tab 가드";
            Emit("NabelClearStart", Boss.Position, NabelSphereQ[0], -1);
        }

        void UpdateNabelClearSphere()
        {
            // spheres
            for (int b = NabelSpheres.Count - SphereN; b >= 0; b -= SphereN)
            {
                int state = (int)NabelSpheres[b + 1];
                float ms = (TickIndex - (int)NabelSpheres[b + 2]) * 1000f * FixedStep;

                if (state == 0)
                { // start.act: 500 ms to the offset, z 130
                    float u = Math.Min(1f, ms / 500f);
                    NabelSpheres[b + 3] = NabelSpheres[b + 6] + (NabelSpheres[b + 8] - NabelSpheres[b + 6]) * u;
                    NabelSpheres[b + 4] = NabelSpheres[b + 7] + (NabelSpheres[b + 9] - NabelSpheres[b + 7]) * u;
                    NabelSpheres[b + 5] = 130f * (1f - (1f - u) * (1f - u));

                    if (ms >= 500)
                    {
                        SphereState(b, 1);
                    }
                }
                else if (state == 2)
                { // activatewait.act: f17 -> activate.act unless a parry stopped it
                    if (ms >= 1700)
                    {
                        SphereState(b, 3);
                    }
                }
                else if (state == 3)
                { // activate.act: OFFSET 0 0 70 in frame 0, f10 -> absorb.act
                    float u = Math.Min(1f, ms / 100f);
                    NabelSpheres[b + 5] = NabelSpheres[b + 11] + 70f * u * u;

                    if (ms >= 1000)
                    {
                        SphereState(b, 4);
                        NabelSpheres[b + 8] = BossPx - 20 * NabelBossFacing;
                        NabelSpheres[b + 9] = BossPy + 1;
                    }
                }
                else if (state == 4)
                { // absorb.act: f0-2 to Nabel (OFFSET -20 1 150), f3 shield, f4 destroy
                    float u = Math.Min(1f, ms / 300f), e = u * u;
                    NabelSpheres[b + 3] = NabelSpheres[b + 6] + (NabelSpheres[b + 8] - NabelSpheres[b + 6]) * e;
                    NabelSpheres[b + 4] = NabelSpheres[b + 7] + (NabelSpheres[b + 9] - NabelSpheres[b + 7]) * e;
                    NabelSpheres[b + 5] = NabelSpheres[b + 11] + (150f - NabelSpheres[b + 11]) * e;

                    if (ms >= 300)
                    {
                        NabelSphereQ[4]++;
                        NabelCoop.Shield += RaidHp.Round((double)Boss.MaxHp * NabelSphereShieldRate); // 2026-12-11 integer shield
                        Emit("NabelSphereAbsorb", Map(NabelSpheres[b + 3], NabelSpheres[b + 4]), NabelCoop.Shield, -1);
                        NabelSpheres.RemoveRange(b, SphereN);
                    }
                }
            }

            // clearstart.act
            if (NabelSphereQ[2] >= 0)
            {
                float ms = (TickIndex - NabelSphereQ[2]) * 1000f * FixedStep;
                int count = NabelSphereQ[0];

                if (count > 0)
                { // ClearBallActiveManager from f12 (2100 ms): term = max_time 4000 / clear_energy_count, IMMEDIATE, REPEAT count
                    float term = 4000f / count;

                    while (NabelSphereQ[3] < count && ms >= 2100f + NabelSphereQ[3] * term)
                    {
                        NabelSphereQ[3]++;
                        int far = -1;
                        float best = -1;

                        for (int b = 0; b + SphereN <= NabelSpheres.Count; b += SphereN)
                        {
                            if ((int)NabelSpheres[b + 1] == 1)
                            {
                                float d = M2Dist(NabelSpheres[b + 3], NabelSpheres[b + 4], BossPx, BossPy);

                                if (d > best)
                                {
                                    best = d;
                                    far = b;
                                }
                            }
                        }

                        if (far < 0)
                        {
                            continue;
                        }

                        SphereState(far, 2);
                        float end = 0;
                        var z = Circle(
                            Map(NabelSpheres[far + 3], NabelSpheres[far + 4]),
                            NR(200),
                            1.5f,
                            .05f,
                            .1f,
                            Bonus(200),
                            ElTag("Sphere"));
                        z.GuardCue = 2;
                        AddEnemy(z, 0, ref end);
                        NabelSpheres[far + 10] = z.Id;
                    }
                }

                if (ms >= 10700)
                {
                    NabelSphereQ[2] = -1;
                    BeginNabelClear();
                } // f88 -> Fire_Clear (ATTACK 8)
            }

            // clearend.act
            if (NabelSphereQ[5] >= 0)
            {
                float ms = (TickIndex - NabelSphereQ[5]) * 1000f * FixedStep;

                while (NabelSphereQ[6] < 8 && ms >= 1000 + 500 * NabelSphereQ[6])
                {
                    NabelSphereQ[6]++;
                    float end = 0;
                    var all = Box(
                        Map(NabelArena.CenterX, NabelArena.CenterY),
                        new Vector2(20f, 12f),
                        .02f,
                        .05f,
                        .1f,
                        Bonus(150),
                        ElTag("ClearEndAll"));
                    AddEnemy(all, 0, ref end);
                    Emit("NabelClearEndHit", Map(NabelArena.CenterX, NabelArena.CenterY), NabelSphereQ[6], -1);
                }

                if (ms >= 5100)
                {
                    NabelSphereQ[5] = -1;
                    NabelClearQ[7] = 0;
                    NabelActionEndTick = TickIndex;
                    NabelBossZ = 0;
                }
            }
        }

        // fire_clear_4.act f98: the shield is still there -> ATTACK 38 clearend.act
        bool NabelClearShieldCheck()
        {
            if (NabelSphereQ[7] != 0)
            {
                return false;
            }

            NabelSphereQ[7] = 1;

            if (NabelCoop.Shield <= 0)
            {
                return false;
            }

            NabelSphereQ[5] = TickIndex;
            NabelSphereQ[6] = 0;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            PlayNabelBody(10);
            PlanAt(0, 900, 2, NabelArena.CenterX, NabelArena.CenterY, 60, true); // MOVE_CENTER f0-8, z 60, ACCEL
            NabelCastStartTick = -1;
            NabelActionEndTick = int.MaxValue;
            Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 · 보호막이 남아 전체 공격 8회";
            Emit("NabelClearEnd", Boss.Position, NabelCoop.Shield, -1);
            return true;
        }
    }
}
