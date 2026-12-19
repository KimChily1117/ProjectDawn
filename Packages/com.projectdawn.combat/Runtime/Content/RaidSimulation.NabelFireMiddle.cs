#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v88 fire middle pattern = group Fire_Middle_0 (ATTACK 4 -> CUSTOM 9..13), from the source ACT / ANI
    // (dumps: Research/nabel-patterns-20261109/fire-middle-dump*.txt). Times in ms from the start of fire_middle_0.
    //  fire_middle_0 (3300): random target. generator mode 17 follows it: commontargetmark (20 s); at 3000 ms two heatarea
    //    objects FOLLOW the target at x -200 (angle 40) and x +200 (angle 220). heatarea start.act 550 ms -> loop.act: every
    //    2000 ms CHECK RECT INTERSECTION TO DAMAGEBOX, RECT 2000 x 3000 at ANGLE angle+90, [damage bonus new] 250 + burn.
    //    Footage (TTS guide 25:14): two fire fields bounded by parallel 40-degree lines on both sides of the target; the band
    //    between them (through the target) is safe and follows the target.
    //  fire_middle_0_0 (12940, from 3300): f11 1060 face the centre and slide (ACCEL, to 1390) to the near edge
    //    (map_start_x+200 or map_end_x-200, centre_y-100); ATTACK_MOVE OFFSET 300 with y -30 / +60 / -30 / +60 at
    //    1990 / 2200 / 2410 / 2620, gravity cores (mode 4, angle rr(0,180), start 1200, line wait 1500) at 2040 / 2280 / 2460 /
    //    2700 on (boss x, centre_y - rr(200,250)) and (boss x, centre_y + rr(0,50)) alternately; f27 2860 reverse; the same four
    //    moves / cores at 6790.. / 6840 7140 7340 7640; f71 8940 TELEPORT centre +- rr(300,400); f72 10940 building
    //    (building.obj mode 0: green safe box 300 x 80) at centre + rr(-100,100).
    //  fire_middle_0_1 (1900, from 16240): heat areas + target mark end; TARGET CASTING 2000 REVERSE, COLOR 255 0 0.
    //  fire_middle_0_2 (5800, from 18140): f15 1500 building -> NotSafe; f28 2800 highlightattack mode 4: VIOLET BOX 2000 x 100
    //    on the boss, 2500 ms, IS IN RECT AREA, [damage bonus new] 200; f30 3000 IMPROVED INVINCIBLE removed from every
    //    player; f53 5300 building destroyed; f55 5500 TELEPORT to the far edge (MAP y = c:map_start_x).
    //    v92 fire rows: f0 / f3 / f6 (0 / 300 / 600 ms) generator mode 21 at Nabel's map edge (map_start_x when Nabel x <=
    //    centre, else map_end_x): after rr(100,200) ms each it starts mode-20 rows on MAP y = mapCenterY() (420) - 45, + 80,
    //    + 205, + 325; a row crosses the map in 3000 ms (to map_end_x + 200 / map_start_x - 200) and drops a FireExpObject
    //    109126779 at rr(-100,100), rr(-10,10) every 200 ms -- 15 times (8 for the + 80 row). FireExpObject exp.act frames 0 1:
    //    DISTANCE < 230 ([damage bonus new] 350 + burn), players with a BuildingSafeDummy 109126796 are skipped. The + 205 and
    //    + 325 rows (y 625 / 745) lie below the walkable floor (y <= 540) and are not simulated.
    //    Shelter: the dummy comes from the building's safe box (300 x 80 behind the building, away from Nabel). At f15 the
    //    building turns NotSafe: no new dummies, the existing ones stay until f30 (IMPROVED INVINCIBLE removed, dummies
    //    destroyed) -- so only players who were in the box before 1500 ms survive the three sweeps.
    //    BlockBuilding 109126773 (GREEN BOX 2000 x 100) is referenced by f53 only; nothing in the data creates it.
    //  fire_middle_0_3 (2380, from 23940): random target: domeattackat (VIOLET, time 1530, size 600); f17 1530 the boss lands
    //    on it and creates generator mode 3 (fire bottom rings).
    //  fire_middle_0_4 (4000, from 26320): f10 1000 domeattackfalling (white parry, 2000 ms); f33 3300 parrying_us_count >= 1
    //    -> attack action 36 (parryingussuccess, 3000 ms).
    public partial class RaidSimulation
    {
        // 0 start tick (-1 idle), 1 step, 2 target id, 3 _3 target x px, 4 _3 target y px, 5 players that kept their
        //  BuildingSafeDummy when the building turned NotSafe (bit per player id)
        public int[] NabelMid = NewMid();

        static int[] NewMid() => new[] { -1, 0, -1, 0, 0, 0 };
        // heat areas: 0 target id (-1 none), 1 start tick (objects appear), 2 end tick
        public int[] NabelHeat = { -1, 0, 0 };
        public const float NabelHeatAngle = 40f;
        static readonly int[] MidStepMs = { 3300, 14240, 16240, 20940, 21140, 23640, 23940, 25470, 27320, 29620, 30320 };

        void ResetNabelFireMiddle()
        {
            NabelMid = NewMid();
            NabelHeat = new[] { -1, 0, 0 };
        }

        int Rr(int lo, int hi) => lo + (int)(NextRandom() % (uint)(hi - lo + 1));

        void BeginNabelMiddle()
        {
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            PlayNabelBody(4);
            ResetNabelFireMiddle();
            Boss.PatternName = NabelModeName(NabelMode) + " 중간 패턴 · 타겟을 따라가는 안전 공간";
            var t = RandomAlive();
            NabelMid[0] = TickIndex;
            NabelMid[2] = t?.Id ?? -1;

            if (t != null)
            {
                NabelHeat = new[] { t.Id, TickIndex + MsTicks(3000), TickIndex + MsTicks(16240) };
            }

            NabelActionEndTick = int.MaxValue;
            Emit("NabelElementMiddle", Boss.Position, NabelMode, t?.Id ?? -1);
        }

        // The two heat rectangles at this moment (centre px, half length along the 40-degree line, half depth), or false.
        public bool NabelHeatRects(out Vector2 left, out Vector2 right)
        {
            left = right = default;

            if (NabelHeat[0] < 0 || NabelHeat[0] >= Players.Count || TickIndex < NabelHeat[1] || TickIndex >= NabelHeat[2])
            {
                return false;
            }

            var p = Players[NabelHeat[0]];
            double a = (NabelHeatAngle + 90) * Math.PI / 180;
            float nx = (float)Math.Cos(a) * 1000f, ny = (float)Math.Sin(a) * 1000f; // RECT INFO 2000 (along) x 3000 (across)
            left = Px(p.Position, -200 + nx, -ny);
            right = Px(p.Position, 200 - nx, ny);
            return true;
        }

        // FireExpObject: [NOT HAVE FOLLOWING OBJECT] PASSIVE 109126796 -- a player in the building's safe box, or one that kept its dummy.
        bool NabelFireRowSkips(
            AttackZone zone,
            PlayerState player) => zone.Tag != null && zone.Tag.EndsWith("FireRow", StringComparison.Ordinal) &&
         ((player.Id < 30 && (NabelMid[5] >> player.Id & 1) != 0) || (player.Id < NabelSafeSince.Length && NabelSafeSince[player.Id] >= 0));

        void UpdateNabelFireMiddle()
        {
            // heatarea loop.act: CHECK TIME EX 2000 after the 550 ms start action
            Vector2 hl, hr;

            if (NabelHeatRects(out hl, out hr))
            {
                int since = TickIndex - (NabelHeat[1] + MsTicks(550));

                if (since > 0 && since % MsTicks(2000) == 0)
                {
                    float end = 0;

                    foreach (var c in new[] { hl, hr })
                    {
                        var z = Box(c, new Vector2(1500f * NabelPx, 1000f * NabelPy), .02f, .05f, .05f, Bonus(250), ElTag("Heat"));
                        z.RotationDegrees = NabelHeatAngle;
                        AddEnemy(z, 0, ref end);
                    }
                }
            }
            else if (NabelHeat[0] >= 0 && TickIndex >= NabelHeat[2])
            {
                NabelHeat[0] = -1;
            }

            if (NabelMid[0] < 0)
            {
                return;
            }

            int age = TickIndex - NabelMid[0];
            { // ---- fire_middle_0_2 (from 18140 ms): fire rows and the shelter that outlives the building's loop action
                int t2 = age - MsTicks(18140);

                for (int w = 0; w < 3; w++)
                {
                    if (t2 == MsTicks(300 * w))
                    {
                        bool fromLeft = BossPx <= NabelArena.CenterX;
                        float x0 = fromLeft ? NabelArena.MapStartX : NabelArena.MapEndX,
                            x1 = fromLeft
                            ? NabelArena.MapEndX + 200f
                            : NabelArena.MapStartX - 200f;

                        for (int row = 0; row < 2; row++)
                        { // MAP y 420 - 45 (15 drops) and 420 + 80 (8 drops)
                            float y = row == 0 ? 375f : 500f, delay = Rr(100, 200);
                            int drops = row == 0 ? 15 : 8;

                            for (int k = 0; k < drops; k++)
                            {
                                float end = 0, x = x0 + (x1 - x0) * (k * 200f / 3000f) + Rr(-100, 100);
                                var z = Circle(Map(x, y + Rr(-10, 10)), NR(460), .02f, .1f, .1f, Bonus(350), ElTag("FireRow"));
                                AddEnemy(z, (delay + 200f * k) / 1000f, ref end);
                            }
                        }

                        Emit("NabelFireRows", Map(x0, NabelArena.CenterY), w, -1);
                    }
                }

                if (t2 == MsTicks(1500))
                { // f15 NotSafe: whoever stands in the box keeps its dummy
                    NabelMid[5] = 0;

                    foreach (var p in Players)
                    {
                        if (p.Id < 30 && p.Id < NabelSafeSince.Length && NabelSafeSince[p.Id] >= 0)
                        {
                            NabelMid[5] |= 1 << p.Id;
                        }
                    }
                }

                if (t2 > MsTicks(1500) && t2 < MsTicks(3000) && (t2 - MsTicks(1500)) % MsTicks(200) == 0)
                {
                    foreach (var p in Players)
                    {
                        if (p.Id < 30 && (NabelMid[5] >> p.Id & 1) != 0)
                        {
                            p.Invulnerable = Math.Max(p.Invulnerable, 1.2f);
                        }
                    }
                }
            }

            while (NabelMid[1] < MidStepMs.Length && age >= MsTicks(MidStepMs[NabelMid[1]]))
            {
                int step = NabelMid[1]++;
                float end = 0;

                switch (step)
                {
                    case 0:
                        { // fire_middle_0_0
                            int dir = BossPx <= NabelArena.CenterX ? 1 : -1;
                            float edgeX = dir > 0 ? NabelArena.MapStartX + 200 : NabelArena.MapEndX - 200, cy = NabelArena.CenterY;
                            NabelMovePlan = Array.Empty<float>();
                            nmStart = -1;
                            PlanAt(1060, 1060, 3, dir, 0, 0, false);
                            PlanAt(1060, 1390, 2, edgeX, cy - 100, 0, true);
                            int[] move = { 1990, 2200, 2410, 2620 }, core = { 2040, 2280, 2460, 2700 }, dy = { -30, 60, -30, 60 };
                            float x = edgeX;

                            for (int set = 0; set < 2; set++)
                            {
                                int shift = set == 0 ? 0 : 4800,
                                    sign = set == 0
                                    ? dir
                                    : -dir; // second set: ATTACK_MOVE_6..9 at 6790.. after SET_DIR_REVERSE
                                for (int k = 0; k < 4; k++)
                                {
                                    int tm = set == 0
                                        ? move[k]
                                        : new[] { 6790, 7040, 7290, 7540 }[k],
                                        tc = set == 0 ? core[k] : new[] { 6840, 7140, 7340, 7640 }[k];
                                    PlanAt(tm, tc, 1, 300, dy[k], 0, false);
                                    x += 300 * sign;
                                    float y = k % 2 == 0 ? cy - Rr(200, 250) : cy + Rr(0, 50);
                                    CoreAt(Map(x, y), 4, Rr(0, 180), 1500, (tc + 1200) / 1000f, ref end);
                                }

                                if (set == 0)
                                {
                                    PlanAt(2860, 2860, 3, -dir, 0, 0, false);
                                }
                            }

                            PlanAt(8940, 8940, 0, NabelArena.CenterX + Rr(300, 400) * (NextRandom() % 2 == 0 ? -1 : 1), cy, 0, false);
                            break;
                        }
                    case 1: // f72 CREATE_BUILDING (value >= 100 marks the middle building: no explosion, NotSafe at _2 f15, destroyed at _2 f53)
                        {
                            float bx = NabelArena.CenterX + Rr(-100, 100);
                            NabelBuildings.AddRange(new[]
                            {
                                bx,
                                NabelArena.CenterY,
                                (float)TickIndex,
                                (float)(NabelMid[0] + MsTicks(18140 + 1500)),
                                bx < BossPx ? 100f : 101f
                            });
                        } // box away from Nabel
                        break;
                    case 2: // fire_middle_0_1
                        NabelCast(2000, 0xFF0000 | 1 << 24, 0);
                        PlanAt(
                            0,
                            0,
                            3,
                            NabelBuildings.Count >= 5 && NabelBuildings[NabelBuildings.Count - 5] > BossPx ? 1 : -1,
                            0,
                            0,
                            false);
                        PlayNabelBody(4);
                        break;
                    case 3:
                        { // fire_middle_0_2 f28: highlightattack mode 4, VIOLET BOX 2000 x 100, 2500 ms
                            var z = Box(
                                Boss.Position,
                                new Vector2(1000f * NabelPx, 50f * NabelPy),
                                2.5f,
                                .05f,
                                .1f,
                                Bonus(200),
                                ElTag("Punch"));
                            z.GuardCue = 2;
                            AddEnemy(z, 0, ref end);
                            break;
                        }
                    case 4: // f30 REMOVE_INVINCIBLE, BuildingSafeDummy destroyed
                        foreach (var p in Players)
                        {
                            p.Invulnerable = 0;
                        }

                        NabelMid[5] = 0;
                        break;
                    case 5: // f55 TELEPORT to the far edge, MAP y = c:map_start_x
                        PlanAt(
                            0,
                            0,
                            0,
                            BossPx <= NabelArena.CenterX ? NabelArena.MapEndX : NabelArena.MapStartX,
                            NabelArena.MapStartX,
                            0,
                            false);
                        break;
                    case 6:
                        { // fire_middle_0_3: domeattackat on a random target (VIOLET, 1530 ms, size 600)
                            var t = RandomAlive();
                            var at = t?.Position ?? Map(NabelArena.CenterX, NabelArena.CenterY);
                            NabelMid[3] = (int)NabelArena.Px(at.x);
                            NabelMid[4] = (int)NabelArena.Py(at.y);
                            DomeAt(at, 600, 1.53f, true, 0, ref end);
                            break;
                        }
                    case 7: // f17: the boss lands on the object, generator mode 3
                        PlanAt(0, 0, 0, NabelMid[3], NabelMid[4], 0, false);
                        FireBottomRingsAt(NabelMid[3], NabelMid[4], 0, ref end);
                        break;
                    case 8:
                        { // fire_middle_0_4 f10: domeattackfalling
                            NabelN3[1] = 0;
                            var f = Circle(Boss.Position, NR(900), 2f, .05f, .1f, Bonus(200), ElTag("DomeWhite"));
                            f.GuardCue = 2;
                            AddEnemy(f, 0, ref end);
                            break;
                        }
                    case 9: // f33: parrying_us_count >= 1 -> attack action 36
                        if (NabelN3[1] >= 1)
                        {
                            NabelParryingUsSuccess();
                            NabelMid[0] = -1;
                            return;
                        }
                        break;
                    case 10:
                        NabelMid[0] = -1;
                        NabelActionEndTick = TickIndex;
                        return;
                }
            }
        }
    }
}
