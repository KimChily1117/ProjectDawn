#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v87 fire_normal_3 (13000 ms) from the source ACT / ANI (dump: Research/nabel-patterns-20261109/fire-normal3-dump.txt).
    //  f7   560 ms  TELEPORT MAP (mapCenterX-100, centre_y)            f8-18 760-1660 ms MOVE DEST centre, ACCEL
    //  f8   760 ms  generator mode 41: six buildings (building.obj mode 0) at +1 / 200 / 400 / 600 / 800 / 1000 ms on
    //               MAP (565,365) (992,529) (268,450) (1321,450) (513,529) (1095,365), value 0..5; each drops from z 700 in 150 ms,
    //               then loop.act: GREEN BOX warning 300 x 80 (TIME 20000, NO GAUGE) on the side away from Nabel (v92, see
    //               NabelBuildingSafeDir); a player inside the rect gets
    //               buildingsafedummy: IMPROVED INVINCIBLE 1200 ms at once and every 200 ms while it stays inside.
    //  f19 1660 ms  SIMPLE WARNING CIRCLE 1800 VIOLET TIME 4000 on the boss
    //  f59 5660 ms  every non-monster with DISTANCE < 900 is hit (attack info FIRE_NORMAL_3, [damage bonus new] 500); parryable
    //  f71-76 7060 + 200 n ms  building n -> exp.act: moves 200 px away from the map centre in 1000 ms (ACCEL), frame 2 of
    //               DefenceMinExFire_12.ani (3240 ms) hits DISTANCE < 350 (Building.atk 350 + burn), destroyed at 7740 ms
    //  f77 8660 ms  SET DIRECTION REVERSE, MOVE DEST centre
    //  f91 10000 ms domeattackfalling: Asrahan_White CIRCLE 900, warning 2000 ms, CHARACTER PARRYING CHECKER; Basic.ani frame 1
    //               (2000 ms) hits DISTANCE < 450 ([damage bonus new] 200); every parry success counts parrying_us_count
    //  f112 12100 ms parrying_us_count >= 1 -> attack action 36 = parryingussuccess.act (3000 ms): OFFSET -100 (f0-3), -30 (f4-7),
    //               APPENDAGE 3000 ms damage reduce rate c:nabel_phase_2_groggy_damage (-75 => the boss takes 175 %),
    //               TARGET CASTING 3000 REVERSE, COLOR 0 255 0.
    //  Not implemented: fallingobject_2 (the players hit by the falling attack are sent to another space), CUSTOM TIME CONTROL 50 %.
    public partial class RaidSimulation
    {
        public static readonly float[] NabelBuildingSpots = { 565, 365, 992, 529, 268, 450, 1321, 450, 513, 529, 1095, 365 };
        public const float NabelGroggyDamageRate = 1.75f;
        // five floats per building: x px, y px, spawn tick, exp-action tick, value
        public List<float> NabelBuildings = new List<float>();
        // 0 start tick (-1 idle), 1 parrying_us_count, 2 success handled
        public int[] NabelN3 = { -1, 0, 0 };
        public int[] NabelSafeSince = new int[0];
        public int NabelBossWeakUntilTick;

        static int MsTicks(float ms) => (int)Math.Round(ms / 1000f / FixedStep);
        // v90: Fire_Main_2 owns the rate from its first frame to the end of main_groggy_fire (proc.act appendage); DamageBoss
        //  multiplies the groggy by 1.5, which is divided out so the result is exactly success x 25 %.
        //  v91: MainPatternSuccess after Fire_Main_0 = 175 % for its 15 s when a pillar survived, else normal damage.
        public float NabelBossDamageTakenRate => NabelBossDamageTakenRateFor(null);

        // 2026-12-06 Fire_Main_2: the success count of the attacker's own party (12-player interfere, user decision; null = the owner party)
        public float NabelBossDamageTakenRateFor(PlayerState attacker) => NabelM0Active && NabelM0[1] == 11
            ? (NabelM0[7] == 1 ? NabelGroggyDamageRate : 1f) / (NabelMechanicVulnerable ? 1.5f : 1f)
            : NabelM2Active
                ? NabelM2DamageRateFor(attacker) / (NabelMechanicVulnerable ? 1.5f : 1f)
                : TickIndex < NabelBossWeakUntilTick
                    ? NabelGroggyDamageRate
                    : EldirNumbersLoop ? .5f : 1f; // v133 Scan_Survival_2 APPENDAGE: Eldir takes 50 % less damage
                                                   // Building position after exp.act's 200 px move away from the centre (1000 ms, ACCEL).
                                                   // v92 building loop.act: ON SET ACTION compares the building with Nabel -- left of Nabel -> SET DIRECTION LEFT and the GREEN
                                                   //  BOX 300 x 80 ([DIRECTION] LEFT), else RIGHT; players are tested with [IS IN RECT AREA] [RECT INFO] 300 80 [ANGLE] 0.
                                                   //  RECT INFO = length along the angle x width across it (the pillar shelter 100 x 240 at -90 matches its 240-wide floor
                                                   //  marker), measured from the object. So the shelter is the 300 px strip BEHIND the building as seen from Nabel, 80 px deep.
                                                   //  fire_normal_3: Nabel stands at centre x 684..784 while the buildings land, so the side is the building's side of the
                                                   //  centre. Middle building: value 100 = box to the left, 101 = box to the right (Nabel on the other side).
        public static int NabelBuildingSafeDir(float x, float value) => value >= 100
            ? (value >= 101 ? 1 : -1)
            : x < NabelArena.CenterX ? -1 : 1;
        // Length (v92b, user review "안전지대는 한쪽으로 길고 벽 뒤에 숨어야 해"): the data says SIZE / RECT INFO 300 80, but the
        //  reference footage (TTS guide 25:25, 1280 px frame = 1067 source px) shows the two green lines 82 source px apart running
        //  from the building past the screen edge (>= 554 source px). 300 therefore cannot be the drawn length. The only long green
        //  lane in the data is BlockBuilding's GREEN BOX 2000 x 100 (same pattern, no longer created), so the lane uses that
        //  length with the building's own 80 px depth: from the building to the map edge on the side away from Nabel.
        public const float NabelBuildingSafeLength = 2000f;

        public static bool NabelBuildingSafeHolds(float bx, float by, float value, float px, float py)
        {
            float d = (px - bx) * NabelBuildingSafeDir(bx, value);
            return d >= 0f && d <= NabelBuildingSafeLength && Math.Abs(py - by) <= 40f;
        }

        public static float NabelBuildingExpX(float x, float t01)
        {
            float t = Math.Max(0, Math.Min(1, t01));
            return x + (x <= NabelArena.CenterX ? -200f : 200f) * t * t;
        }

        void ResetNabelFireNormal3()
        {
            NabelBuildings.Clear();
            NabelN3 = new[] { -1, 0, 0 };
            NabelSafeSince = new int[0];
            NabelBossWeakUntilTick = 0;
        }

        float BeginFireNormal3()
        {
            float end = 0;
            ResetNabelFireNormal3();
            NabelN3[0] = TickIndex;
            PlanAt(560, 560, 0, NabelArena.CenterX - 100, NabelArena.CenterY, 0, false);
            PlanAt(760, 1660, 2, NabelArena.CenterX, NabelArena.CenterY, 0, true);
            var centre = Map(NabelArena.CenterX, NabelArena.CenterY);

            for (int i = 0; i < 6; i++)
            {
                float x = NabelBuildingSpots[i * 2], y = NabelBuildingSpots[i * 2 + 1];
                int exp = TickIndex + MsTicks(7060 + 200 * i);
                NabelBuildings.AddRange(new[] { x, y, (float)(TickIndex + MsTicks(760 + (i == 0 ? 1 : 200 * i))), (float)exp, i });
                var boom = Circle(Map(NabelBuildingExpX(x, 1), y), NR(700), 3.24f, .05f, .1f, Bonus(350), ElTag("Building"));
                AddEnemy(boom, (7060 + 200 * i) / 1000f, ref end);
            }

            DomeAt(centre, 1800, 4f, true, 1.66f, ref end, 500);
            PlanAt(8660, 8660, 3, -NabelBossFacing, 0, 0, false);
            var fall = Circle(centre, NR(900), 2f, .05f, .1f, Bonus(200), ElTag("DomeWhite"));
            fall.GuardCue = 2;
            AddEnemy(fall, 10f, ref end);
            return end;
        }

        // parryingussuccess.act (attack action 36, 3000 ms)
        void NabelParryingUsSuccess()
        {
            // v92 parryingussuccess.act (ParryingUsSuccess.ani 30 x 100 ms): f0 FLASH SCREEN 200 / 2000 / 100 ms RGBA 0 0 0 200 (CLOSEBACK),
            //  CUSTOM TIME CONTROL 50 % for 500 ms (not reproduced), Common/ParryingSuccess_00.ani at z 100 (COVER), MOVE_DOWN OFFSET -100
            //  over f0-3 with z -> 0, f4-7 OFFSET -30 ACCEL, APPENDAGE 3000 ms damage reduce rate -75 (the boss takes 175 %),
            //  TARGET CASTING 3000 REVERSE COLOR 0 255 0.
            NabelBossWeakUntilTick = TickIndex + MsTicks(3000);
            NabelCast(3000, 0x00FF00 | 1 << 24, 0);
            NabelActionEndTick = TickIndex + MsTicks(3000);
            PlayNabelBody(8);
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelBossZ = 0;
            PlanAt(0, 300, 1, -100, 0, 0, false);
            PlanAt(400, 700, 1, -30, 0, 0, true);
            Boss.PatternName = NabelModeName(NabelMode) + " · 방패 공격 가드 성공 · 짧은 그로기";
            Emit("NabelParryingUsSuccess", Boss.Position, NabelN3[1], -1);
        }

        void UpdateNabelFireNormal3()
        {
            if (NabelBuildings.Count > 0)
            {
                if (NabelSafeSince.Length != Players.Count)
                {
                    NabelSafeSince = new int[Players.Count];

                    for (int i = 0; i < NabelSafeSince.Length; i++)
                    {
                        NabelSafeSince[i] = -1;
                    }
                }

                foreach (var p in Players)
                {
                    bool inside = false;
                    float px = NabelArena.Px(p.Position.x), py = NabelArena.Py(p.Position.y);

                    if (p.Hp > 0 && !p.Departed)
                    {
                        for (int b = 0; b + 4 < NabelBuildings.Count && !inside; b += 5)
                        {
                            inside = TickIndex >= (int)NabelBuildings[b + 2] + MsTicks(150)
                                && TickIndex < (int)NabelBuildings[b + 3]
                                && NabelBuildingSafeHolds(NabelBuildings[b], NabelBuildings[b + 1], NabelBuildings[b + 4], px, py);
                        }
                    }

                    if (!inside)
                    {
                        NabelSafeSince[p.Id] = -1;
                        continue;
                    }

                    if (NabelSafeSince[p.Id] < 0)
                    {
                        NabelSafeSince[p.Id] = TickIndex;
                    }

                    if ((TickIndex - NabelSafeSince[p.Id]) % MsTicks(200) == 0)
                    {
                        p.Invulnerable = Math.Max(p.Invulnerable, 1.2f); // IMPROVED INVINCIBLE 1200
                    }
                }

                for (int b = NabelBuildings.Count - 5; b >= 0; b -= 5)
                {
                    if (TickIndex >= (int)NabelBuildings[b + 3] + MsTicks(NabelBuildings[b + 4] >= 100 ? 3800 : 7740))
                    {
                        if (NabelBuildings[b + 4] >= 100)
                        {
                            Emit(
                                "NabelBuildingEnd",
                                Map(NabelBuildings[b], NabelBuildings[b + 1]),
                                0,
                                -1); // end.act: Effect/PillarExFire_08 at 80 %
                        }

                        NabelBuildings.RemoveRange(b, 5);
                    } // middle building: _2 f15 -> f53
                }
            }

            if (NabelN3[0] < 0)
            {
                return;
            }

            int age = TickIndex - NabelN3[0];

            if (NabelN3[2] == 0 && age >= MsTicks(12100))
            {
                NabelN3[2] = 1;

                if (NabelN3[1] >= 1)
                {
                    NabelParryingUsSuccess(); // SET ATTACK ACTION 36
                }
            }

            if (age >= MsTicks(13000) && TickIndex >= NabelBossWeakUntilTick)
            {
                NabelN3[0] = -1;
            }
        }
    }
}
