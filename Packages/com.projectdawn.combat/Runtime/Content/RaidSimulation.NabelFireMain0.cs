#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v91 "죽음의 안식" = group Fire_Main_0 (ATTACK 6 -> CUSTOM 1, 2), picked by mainpatternselect.act (random value 0).
    // Dumps: Research/nabel-patterns-20261109/fire-main-dump.txt, fire-main0-condensed.txt, fire-main0-condensed2.txt.
    // Times in ms, positions in map px (centre 784,446).
    //  fire_main_0 (f10 1000 ms) -> fire_main_0_0: Nabel_Clone 109126757, TARGET CASTING 57840 REVERSE COLOR 255 0 0; the boss
    //    is hidden until c:nabel_clone_exist == 0 (or 80000 ms) -> fire_main_0_1 (1000 ms) -> ATTACK 42 MainPatternSuccess
    //    (15000 ms green reverse gauge; c:fire_main_0_success == 1 -> DAMAGE REDUCE RATE c:nabel_phase_2_groggy_damage -75
    //    for 15000 ms = the boss takes 175 %; otherwise it takes normal damage).
    //  Nabel_Clone: Start (800, MAP 770 200 z 500) -> Incoming (1200, z -400) -> CreateBuilding (1140: FireMainBuilding
    //    109126728 keys 0..3 at f2..f5 = 540 / 690 / 840 / 990 ms on centre (-150,-121) (+150,-120) (-400,+9) (+400,+10),
    //    c:fire_main_building_N = 100; each falls from z 1000, standing after 1130 ms) -> Loop (2000: pattern_count + 1, two
    //    different random players get a BulletTarget with a 2000 ms cast gauge) -> RapidFire (7000) -> ThrowBigMeteor (7000)
    //    -> Loop ... until pattern_count == 3 -> RapidFire_Last (6000) -> EraseAll (7000) -> BackIn (700).
    //  RapidFire: one BulletGenerator per target: 50 frames x 50 ms, a FireBullet 109126726 every frame (frames 8 16 24 32 40
    //    48 carry a repair kit). A bullet lands 950 ms later: if its target stands in a pillar's rect ([IS IN RECT AREA] 100 x
    //    240 at -90 degrees = 100 px toward the screen bottom, 240 px wide) the pillar loses 1 (repair bullets drop a RepairKit 109130369),
    //    else BottomExp at the target +-(60, 20): DISTANCE < 160, [damage bonus new] 75 + burn. Targets are released at 4000 ms.
    //  ThrowBigMeteor: one random player gets a MeteorTarget (3000 ms gauge); at 3000 ms BigMeteor 109130367 (2000 ms flight):
    //    target in pillar N's rect -> that pillar's MeteorExp (value 0, destroyed); else CenterExp -> End: hits every player
    //    ([damage bonus new] 400 + burn) and every pillar loses 50.
    //  RapidFire_Last: two targets on set, at 2000 ms generators with 21 bullets (frames 0 2 .. 40).
    //  EraseAll (10000 ms ani): frames 25..44 hit every character without SafeDummy2 ([damage bonus new] 400 + bleeding);
    //    f37 the surviving pillars end and c:fire_main_0_success = 1; f70 BackIn.
    //  FireMainBuilding: value <= 0 -> End (destroyed). A player in its rect gets SafeDummy2: after 500 ms INVINCIBLE 2000 ms,
    //    renewed every 500 ms. RepairKit: hops 500 ms to (+-rr(100,120), rr(35,55)) beside its pillar, waits; a player at
    //    DISTANCE < 50 carries it; within DISTANCE < 130 of a pillar below 100 it flies 1000 ms and adds o:repair_value 5.
    //    Waiting kits end on a meteor explosion.
    // 4-player conversion (user 2026-11-09: half of the original numbers, fewer counts): generator frames 50 -> 25 (repair
    //  bullets 6 -> 3), last generator 21 -> 11 bullets. Everything else is the source value.
    // Not implemented: FireMain0Warning 109131003 (c:is_hard only), ReflectExp ricochet ([damage bonus new] 2), SHAKING /
    //  FLASH SCREEN / camera, burn and bleeding statuses, the BuildingDummy monster (only its status gauge value is shown).
    public partial class RaidSimulation
    {
        public const int NabelM0Rec = 12, NabelM0BulletFrames = 25, NabelM0LastBullets = 11, NabelM0RepairValue = 5;
        public static readonly float[] NabelM0PillarPos =
        {
            784 - 150,
            446 - 121,
            784 + 150,
            446 - 120,
            784 - 400,
            446 + 9,
            784 + 400,
            446 + 10
        };
        // 0 start tick (-1 idle), 1 phase, 2 phase tick, 3 pattern_count, 4 target 0, 5 target 1, 6 meteor target, 7 success,
        // 8 next object id, 9 meteor state (0 none, 1 to a pillar, 2 to the centre, 3 exploded), 10 meteor tick, 11 meteor pillar,
        // 12 marks (bit 0 bullet targets, bit 1 meteor target), 13 mark tick
        // phases: 0 fire_main_0, 1 Start, 2 Incoming, 3 CreateBuilding, 4 Loop, 5 RapidFire, 6 ThrowBigMeteor, 7 RapidFire_Last,
        //         8 EraseAll, 9 BackIn, 10 fire_main_0_1, 11 MainPatternSuccess
        public int[] NabelM0 = NewM0();

        static int[] NewM0() => new[] { -1, 0, 0, 0, -1, -1, -1, 0, 1, 0, 0, -1, 0, 0 };
        static readonly int[] M0PhaseMs = { 1000, 800, 1200, 1140, 2000, 7000, 7000, 6000, 7000, 700, 1000, 15000 };
        // per pillar: value (0..100), state (0 none, 1 falling, 2 standing, 3 gone), state tick
        public int[] NabelM0Pillar = new int[12];
        // records of NabelM0Rec floats: 0 type, 1 id, then
        //  1 bullet: 2 target, 3 landing tick, 4 repair flag, 5 kit position value, 6 spawn tick, 7 far line angle, 8 direction
        //  2 repair kit: 2 x, 3 y, 4 state (0 hop, 1 wait, 2 carried, 3 flying to a pillar, 4 end), 5 state tick, 6 carrier,
        //                7 pillar, 8 from x, 9 from y, 10 look (0..2)
        public List<float> NabelM0Obj = new List<float>();
        public int[] NabelM0Safe = new int[0]; // per player: tick it entered a pillar rect, -1 outside
        public bool NabelM0Active => NabelM0[0] >= 0;
        public bool NabelM0Hidden => NabelM0Active && NabelM0[1] >= 1 && NabelM0[1] <= 9;

        void ResetNabelFireMain0()
        {
            NabelM0 = NewM0();
            NabelM0Pillar = new int[12];
            NabelM0Obj.Clear();
            NabelM0Safe = new int[0];
        }

        // Pillar whose rect holds this map point, -1 if none. [RECT INFO] 100 240 [ANGLE] -90 = 100 px along -90 degrees (toward the
        //  screen bottom) x 240 px across: the 240-wide, 100-deep floor marker MainDefenceSafeZoneLoop_00 in front of the pillar.
        public int NabelM0PillarAt(float px, float py)
        {
            for (int k = 0; k < 4; k++)
            {
                if (NabelM0Pillar[k * 3 + 1] != 2)
                {
                    continue;
                }

                float x = NabelM0PillarPos[k * 2], y = NabelM0PillarPos[k * 2 + 1];

                if (Math.Abs(px - x) <= 120f && py >= y && py <= y + 100f)
                {
                    return k;
                }
            }

            return -1;
        }

        int M0PillarOf(PlayerState p) => p == null || p.Hp <= 0 || p.Departed
            ? -1
            : NabelM0PillarAt(NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y));

        bool NabelM0Skips(AttackZone zone, PlayerState player) => zone.Tag != null
            && zone.Tag.EndsWith("EraseAll", StringComparison.Ordinal)
            && M0PillarOf(player) >= 0; // SafeDummy2
        void M0PillarDamage(int k, int amount)
        {
            if (NabelM0Pillar[k * 3 + 1] != 2)
            {
                return;
            }

            NabelM0Pillar[k * 3] = Math.Max(0, NabelM0Pillar[k * 3] - amount);

            if (NabelM0Pillar[k * 3] <= 0)
            {
                NabelM0Pillar[k * 3 + 1] = 3;
                NabelM0Pillar[k * 3 + 2] = TickIndex;
                Emit("NabelM0PillarDown", Map(NabelM0PillarPos[k * 2], NabelM0PillarPos[k * 2 + 1]), k, -1);
            }
        }

        PlayerState M0Player(int id) => id >= 0 && id < Players.Count ? Players[id] : null;

        void M0Enter(int phase)
        {
            NabelM0[1] = phase;
            NabelM0[2] = TickIndex;

            if (phase == 1)
            {
                NabelCast(57840, 0xFF0000 | 1 << 24, 3);
                Emit("NabelM0Clone", Map(770, 200), 0, -1);
            }
            else if (phase == 4 || phase == 7)
            { // two different random players (the same one when alone)
                if (phase == 4)
                {
                    NabelM0[3]++;
                }

                var alive = Players.Where(p => p.Hp > 0 && !p.Departed).ToList();

                if (alive.Count == 0)
                {
                    NabelM0[4] = NabelM0[5] = -1;
                    return;
                }

                var a = alive[(int)(NextRandom() % (uint)alive.Count)];
                alive.Remove(a);
                var b = alive.Count > 0 ? alive[(int)(NextRandom() % (uint)alive.Count)] : a;
                NabelM0[4] = a.Id;
                NabelM0[5] = b.Id;
                NabelM0[12] |= 1;
                NabelM0[13] = TickIndex;
            }
            else if (phase == 5)
            {
                M0Generators(0, NabelM0BulletFrames, 1);
            }
            else if (phase == 6)
            {
                var t = RandomAlive();
                NabelM0[6] = t?.Id ?? -1;
                NabelM0[9] = 0;
                NabelM0[12] |= 2;
                NabelM0[13] = TickIndex;
            }
            else if (phase == 11)
            { // MainPatternSuccess
                NabelModeStage = 4;
                NabelVulnerableUntilTick = TickIndex + NabelMainGroggyTicks;
                NabelMainStartTick = -1;
                PlayNabelBody(7);
                NabelMovePlan = Array.Empty<float>();
                nmStart = -1;
                NabelBossZ = 0;
                PlanAt(0, 300, 1, -100, 0, 0, false);
                PlanAt(400, 700, 1, -30, 0, 0, true);
                NabelCast(15000, 0x00FF00 | 1 << 24, 0);
                Boss.PatternName = NabelModeName(NabelMode) + (NabelM0[7] == 1 ? " 메인 파훼 · 그로기 15초 · 받는 피해 175%" : " 메인 종료 · 그로기 15초");
                Emit(NabelM0[7] == 1 ? "NabelElementMainSuccess" : "NabelElementMainFail", Boss.Position, NabelM0[7], -1);
            }
        }

        // BulletGenerator for both targets: 'frames' bullets every 'step' frames of 50 ms, starting 'delayMs' from now.
        void M0Generators(int delayMs, int count, int step)
        {
            for (int g = 0; g < 2; g++)
            {
                int target = NabelM0[4 + g];

                if (M0Player(target) == null)
                {
                    continue;
                }

                var kitPos = new List<int> { 0, 1, 2, 3, 4, 5 };

                for (int i = 0; i < 6; i++)
                {
                    int k = i + (int)(NextRandom() % (uint)(6 - i));
                    int t = kitPos[i];
                    kitPos[i] = kitPos[k];
                    kitPos[k] = t;
                }

                for (int n = 0; n < count; n++)
                {
                    int f = n * step;
                    bool repair = step == 1 && f > 0 && f % 8 == 0;
                    int b = NabelM0Obj.Count;

                    for (int i = 0; i < NabelM0Rec; i++)
                    {
                        NabelM0Obj.Add(0);
                    }

                    NabelM0Obj[b] = 1;
                    NabelM0Obj[b + 1] = NabelM0[8]++;
                    NabelM0Obj[b + 2] = target;
                    NabelM0Obj[b + 3] = TickIndex + MsTicks(delayMs + 50 * f + 950);
                    NabelM0Obj[b + 4] = repair ? 1 : 0;
                    NabelM0Obj[b + 5] = repair ? kitPos[(f / 8 - 1) % 6] : 0;
                    NabelM0Obj[b + 6] = TickIndex + MsTicks(delayMs + 50 * f);
                    NabelM0Obj[b + 7] = Rr(20, 60) - 10;
                    NabelM0Obj[b + 8] = g == 0 ? 1 : -1; // o:far_line_angle rr(20,60) - 10, generator direction
                }
            }
        }

        void M0AddKit(int pillar, int posValue)
        {
            float x = NabelM0PillarPos[pillar * 2], y = NabelM0PillarPos[pillar * 2 + 1];
            int b = NabelM0Obj.Count;

            for (int i = 0; i < NabelM0Rec; i++)
            {
                NabelM0Obj.Add(0);
            }

            float ox = (posValue % 2 == 0 ? -1 : 1) * Rr(100, 120), oy = Rr(35, 55);
            NabelM0Obj[b] = 2;
            NabelM0Obj[b + 1] = NabelM0[8]++;
            NabelM0Obj[b + 2] = x + ox;
            NabelM0Obj[b + 3] = y + oy;
            NabelM0Obj[b + 5] = TickIndex;
            NabelM0Obj[b + 6] = -1;
            NabelM0Obj[b + 7] = -1;
            NabelM0Obj[b + 8] = x;
            NabelM0Obj[b + 9] = y;
            NabelM0Obj[b + 10] = Rr(0, 2);
        }

        void M0UpdateObjects()
        {
            var o = NabelM0Obj;

            for (int b = o.Count - NabelM0Rec; b >= 0; b -= NabelM0Rec)
            {
                if (o[b] == 1)
                { // FireBullet lands
                    if (TickIndex < (int)o[b + 3])
                    {
                        continue;
                    }

                    var p = M0Player((int)o[b + 2]);
                    bool marked = (NabelM0[12] & 1) != 0 && p != null && p.Hp > 0 && !p.Departed;
                    int pillar = marked ? M0PillarOf(p) : -1;

                    if (pillar >= 0)
                    { // BuildingExp: c:fire_main_building_N - 1
                        Emit("NabelM0BulletPillar", Map(NabelM0PillarPos[pillar * 2], NabelM0PillarPos[pillar * 2 + 1]), pillar, p.Id);
                        bool repair = o[b + 4] == 1;
                        int posValue = (int)o[b + 5];
                        o.RemoveRange(b, NabelM0Rec);
                        M0PillarDamage(pillar, 1);

                        if (repair)
                        {
                            M0AddKit(pillar, posValue);
                        }

                        continue;
                    }

                    Vector2 at = marked
                        ? Px(p.Position, Rr(-60, 60), Rr(-20, 20))
                        : Map(NabelArena.CenterX + Rr(-300, 300), NabelArena.CenterY + Rr(-60, 60));
                    float end = 0;
                    var z = Circle(at, NR(320), .02f, .05f, .1f, Bonus(75), ElTag("Bullet"));
                    AddEnemy(z, 0, ref end);
                    Emit("NabelM0BulletFloor", at, 0, -1);
                    o.RemoveRange(b, NabelM0Rec);
                }
                else if (o[b] == 2)
                { // RepairKit
                    int state = (int)o[b + 4], age = TickIndex - (int)o[b + 5];

                    if (state == 0 && age >= MsTicks(500))
                    {
                        o[b + 4] = 1;
                        o[b + 5] = TickIndex;
                    }
                    else if (state == 1)
                    {
                        foreach (var p in Players)
                        {
                            if (p.Hp <= 0
                                || p.Departed
                                || M2Dist(NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y), o[b + 2], o[b + 3]) >= 50f)
                            {
                                continue;
                            }

                            bool carrying = false;

                            for (int q = 0; q < o.Count; q += NabelM0Rec)
                            {
                                if (o[q] == 2 && o[q + 4] == 2 && (int)o[q + 6] == p.Id)
                                {
                                    carrying = true;
                                }
                            }

                            if (carrying)
                            {
                                continue;
                            }

                            o[b + 4] = 2;
                            o[b + 5] = TickIndex;
                            o[b + 6] = p.Id;
                            Emit("NabelM0KitTaken", p.Position, 0, p.Id);
                            break;
                        }
                    }
                    else if (state == 2)
                    {
                        var p = M0Player((int)o[b + 6]);

                        if (p == null || p.Hp <= 0 || p.Departed)
                        {
                            o[b + 4] = 4;
                            o[b + 5] = TickIndex;
                            continue;
                        }

                        o[b + 2] = NabelArena.Px(p.Position.x);
                        o[b + 3] = NabelArena.Py(p.Position.y);

                        for (int k = 0; k < 4; k++)
                        {
                            if (NabelM0Pillar[k * 3 + 1] == 2
                                && NabelM0Pillar[k * 3] < 100
                                && M2Dist(o[b + 2], o[b + 3], NabelM0PillarPos[k * 2], NabelM0PillarPos[k * 2 + 1]) < 130f)
                            {
                                o[b + 4] = 3;
                                o[b + 5] = TickIndex;
                                o[b + 7] = k;
                                o[b + 8] = o[b + 2];
                                o[b + 9] = o[b + 3];
                                break;
                            }
                        }
                    }
                    else if (state == 3 && age >= MsTicks(1000))
                    {
                        int k = (int)o[b + 7];

                        if (NabelM0Pillar[k * 3 + 1] == 2)
                        {
                            NabelM0Pillar[k * 3] = Math.Min(100, NabelM0Pillar[k * 3] + NabelM0RepairValue);
                            Emit("NabelM0Repair", Map(NabelM0PillarPos[k * 2], NabelM0PillarPos[k * 2 + 1]), NabelM0Pillar[k * 3], -1);
                        }

                        o.RemoveRange(b, NabelM0Rec);
                    }
                    else if (state == 4 && age >= MsTicks(550))
                    {
                        o.RemoveRange(b, NabelM0Rec);
                    }
                }
            }

            for (int k = 0; k < 4; k++)
            {
                if (NabelM0Pillar[k * 3 + 1] == 1 && TickIndex - NabelM0Pillar[k * 3 + 2] >= MsTicks(1130))
                {
                    NabelM0Pillar[k * 3 + 1] = 2;
                    NabelM0Pillar[k * 3 + 2] = TickIndex;
                }
            }

            // SafeDummy2: 500 ms inside a pillar rect -> INVINCIBLE 2000 ms, renewed every 500 ms
            if (NabelM0Safe.Length != Players.Count)
            {
                NabelM0Safe = Enumerable.Repeat(-1, Players.Count).ToArray();
            }

            foreach (var p in Players)
            {
                if (M0PillarOf(p) < 0)
                {
                    NabelM0Safe[p.Id] = -1;
                    continue;
                }

                if (NabelM0Safe[p.Id] < 0)
                {
                    NabelM0Safe[p.Id] = TickIndex;
                }

                int inside = TickIndex - NabelM0Safe[p.Id];

                if (inside > 0 && inside % MsTicks(500) == 0)
                {
                    p.Invulnerable = Math.Max(p.Invulnerable, 2f);
                }
            }
        }

        void M0EndKits(bool carriedToo)
        {
            var o = NabelM0Obj;

            for (int b = 0; b < o.Count; b += NabelM0Rec)
            {
                if (o[b] == 2 && (o[b + 4] == 1 || (carriedToo && o[b + 4] == 2)))
                {
                    o[b + 4] = 4;
                    o[b + 5] = TickIndex;
                }
            }
        }

        void BeginNabelFireMain0()
        {
            ResetNabelFireMain0();
            NabelM0[0] = NabelM0[2] = TickIndex;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelActionEndTick = int.MaxValue;
            NabelMainStartTick = TickIndex;
            Boss.PatternName = NabelModeName(NabelMode) + " 메인 패턴 · 죽음의 안식";
            Emit("NabelElementMain", Boss.Position, NabelMode, -1);
        }

        void UpdateNabelFireMain0()
        {
            if (NabelM0[0] < 0)
            {
                return;
            }

            int phase = NabelM0[1], age = TickIndex - NabelM0[2];

            bool At(int ms) => age == MsTicks(ms);

            if (phase >= 3 && phase <= 9)
            {
                M0UpdateObjects();
            }

            if (phase == 3)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (At(540 + 150 * k))
                    {
                        NabelM0Pillar[k * 3] = 100;
                        NabelM0Pillar[k * 3 + 1] = 1;
                        NabelM0Pillar[k * 3 + 2] = TickIndex;
                    }
                }
            }

            if (phase == 5 && At(4000))
            {
                NabelM0[12] &= ~1; // BULLET_TRIGGER: BulletTarget destroyed
            }

            if (phase == 7)
            {
                if (At(2000))
                {
                    M0Generators(0, NabelM0LastBullets, 2);
                }

                if (At(4000))
                {
                    NabelM0[12] &= ~1;
                }
            }

            if (phase == 6)
            {
                if (At(3100))
                { // BigMeteor start.act frame 1: building or centre
                    int pillar = M0PillarOf(M0Player(NabelM0[6]));
                    NabelM0[9] = pillar >= 0 ? 1 : 2;
                    NabelM0[10] = TickIndex;
                    NabelM0[11] = pillar;
                    NabelM0[12] &= ~2;
                }

                if (NabelM0[9] == 1 && TickIndex == NabelM0[10] + MsTicks(2000))
                { // BuildingExpEnd -> the pillar's MeteorExp: value 0
                    int k = NabelM0[11];
                    NabelM0[9] = 3;
                    NabelM0[10] = TickIndex;
                    M0EndKits(true);
                    M0PillarDamage(k, 100);
                    Emit("NabelM0MeteorPillar", Map(NabelM0PillarPos[k * 2], NabelM0PillarPos[k * 2 + 1]), k, -1);
                }

                if (NabelM0[9] == 2 && TickIndex == NabelM0[10] + MsTicks(2000))
                { // CenterExp -> End: everyone is hit, every pillar - 50
                    NabelM0[9] = 3;
                    NabelM0[10] = TickIndex;
                    M0EndKits(false);
                    float end = 0;
                    var z = Circle(Map(NabelArena.CenterX, NabelArena.CenterY), NR(6000), .02f, .3f, .1f, Bonus(400), ElTag("MeteorAll"));
                    AddEnemy(z, 0, ref end);

                    for (int k = 0; k < 4; k++)
                    {
                        M0PillarDamage(k, 50);
                    }

                    Emit("NabelM0MeteorCentre", Map(NabelArena.CenterX, NabelArena.CenterY), 0, -1);
                }
            }

            if (phase == 8)
            {
                if (age >= MsTicks(2500) && age <= MsTicks(4400) && (age - MsTicks(2500)) % MsTicks(100) == 0)
                { // frames 25..44
                    float end = 0;
                    var z = Circle(Map(NabelArena.CenterX, NabelArena.CenterY), NR(6000), .02f, .05f, .05f, Bonus(400), ElTag("EraseAll"));
                    AddEnemy(z, 0, ref end);
                }

                if (At(3700))
                { // f37: surviving pillars end, c:fire_main_0_success 1
                    for (int k = 0; k < 4; k++)
                    {
                        if (NabelM0Pillar[k * 3 + 1] == 2)
                        {
                            NabelM0[7] = 1;
                            NabelM0Pillar[k * 3 + 1] = 3;
                            NabelM0Pillar[k * 3 + 2] = TickIndex;
                        }
                    }
                }
            }

            if (phase == 11)
            {
                if (age >= NabelMainGroggyTicks - 1)
                {
                    ResetNabelFireMain0();
                }

                return;
            }

            if (age < MsTicks(M0PhaseMs[phase]))
            {
                return;
            }

            if (phase == 6)
            {
                M0Enter(NabelM0[3] >= 3 ? 7 : 4);                    // pattern_count == 3 -> RapidFire_Last
            }
            else if (phase == 9)
            {
                NabelM0Obj.Clear();
                M0Enter(10);
            }          // clone gone: c:nabel_clone_exist 0
            else
            {
                M0Enter(phase + 1);
            }
        }
    }
}
