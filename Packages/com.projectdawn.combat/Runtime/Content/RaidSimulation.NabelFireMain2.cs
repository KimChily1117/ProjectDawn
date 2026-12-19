#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v90 "재해" = group Fire_Main_2 (ATTACK 43 -> CUSTOM 29..31), the live fire main pattern picked by mainpatternselect.act
    // (random 0 -> ATTACK 6 Fire_Main_0, 1 -> ATTACK 43). Fire_Main_1 (ATTACK 7) is dead data: its object 109126803 is not in
    // passiveobject.lst. Dumps: Research/nabel-patterns-20261109/fire-main-dump.txt, fire-main2-objects-dump.txt,
    // fire-main2-condensed.txt, fire-main2-timeline.txt. All times in ms, positions in map px (centre 784,446).
    //  fire_main_2 (1500): notice, f10 1200 TELEPORT MAP (centre x, 300, z 100), face right -> _2_0 (1290, f6 1140) -> _2_1.
    //  fire_main_2_1: casting effect, FireMain1Manager 109130499; proc.act: while c:fire_main_1_during the boss has DAMAGE REDUCE
    //    RATE c:nabel_phase_2_fire_default_damage (100) - c:fire_main_1_success_count * c:fire_main_1_damage_percent (25):
    //    it takes success x 25 % damage until main_groggy_fire resets the count (0 orbs = 0 %, 7 orbs = 175 %).
    //    during_time >= 81000 -> _2_2 (f7 1050 TELEPORT centre, f16 2000 SET ATTACK ACTION 44 = main_groggy_fire: 15000 ms,
    //    TARGET CASTING 15000 REVERSE COLOR 0 255 0).
    //  FireMain1Manager: sequence_0 / _1 / _2, 27 x 1000 ms each (frame 27 -> next); every sequence:
    //    f0  TARGET CASTING 25000 REVERSE, COLOR 255 0 0
    //    f4 / f10 / f16  FireBlackSpearTarget: random order of the four seats; spears for the 1st + 2nd at once, 3rd + 4th
    //        after 3000 ms. FireBlackSpearEx: red CIRCLE 250 warning (TIME 2720) follows the target for 1920 ms, then stays;
    //        at 2720 ms the spear flies in (speed 3000 from Nabel x, y - 300) and its Exp.act hits DISTANCE < 125
    //        ([damage bonus new] 200 + burn). A FireBlackHole in a move action with the
    //        explosion at DISTANCE < 200 loses one count (each seat once per 3000 ms window).
    //    f25 FireBlackHole still alive -> End.act: explosion that hits every player ([damage bonus new] 200); walls -> End;
    //        carried orbs end.          f27 spears destroyed, next sequence.
    //   sequence_0: f2 FireRange x2 at centre x +-900 (start.act 550 ms, StartMove 250 ms to +-400, MoveWait), f5 Move.act
    //        toward the centre at o:move_speed 25; FireBlackHole x2 at f3 (move_time 25000, 4 legs between y -100 / +100 at
    //        x -100 and x +100); FireMainTarget (blue orb) pairs at f3 f11 and f7 f15 (x +-rr(200,300), speed 30 0).
    //   sequence_1: FireRange above / below (centre y -500 -> -300 -> dest -100, angle 90; +300 -> +100 -> dest -100, angle
    //        -90); FireBlackHole x2 crossing x -600 <-> +600 at y -50 (2 legs); blue orbs at f3 f11 f19 / f7 f15 f23
    //        (x +-rr(400,500), y -rr(90,100) speed 60 20, y +rr(40,50) speed 60 -20).
    //   sequence_2: f0 FireRange2 x4 from centre x -+800 at angles 135 / 45 / -135 / -45, start 550 ms, Move speed 40 toward
    //        (centre, y -100); f0 FireBlackHole x3 on a triangle (3 legs); blue orbs f3 f11 f19: 0 + 1 + one of 2 / 3,
    //        f7 f15 f23: 2 + 3 + one of 0 / 1 (x +-rr(100,120), y +-rr(50,100), speed 30 0).
    //  FireRange / FireRange2: every 250 ms CHECK RECT INTERSECTION 2000 x 3000 at o:angle from the wall line (players with a
    //    carried orb are skipped), [damage bonus new] 250 + burn. A carried orb (FireMainUserGetObject) that touches the
    //    rect (POS OFFSET -20) ends and sends the wall to ReverseMove: 100 px back toward its spawn marker at speed 500
    //    (hits every 1000 ms meanwhile), then Move again. End.act: 15 frames (1389 ms), hits every 250 / 300 ms.
    //  FireMainTarget (blue orb): start 180 ms, loop: GREEN CIRCLE 100 warning with a 3000 ms gauge, drifts toward the centre
    //    at x_speed / y_speed, ends after 3000 ms; a player at DISTANCE < 50 without an orb picks it up.
    //  FireMainUserGetObject (carried): follows the player 20000 ms; on end the player is pushed (200 px/s for 200 ms) and
    //    gets INVINCIBLE 300 ms.
    //  FireBlackHole: [hp max] 4000 with gauge, o:count 4, YELLOW CIRCLE 150 warning (no gauge), floating height 100.
    // 4-player conversion (user 2026-11-09: half of the original numbers, fewer counts): o:count 4 -> NabelM2OrbHits 2.
    // Not implemented: FireMainCore_Hard 109131000 (c:is_hard only), SHAKING, burn status, the direction of the 200 px/s
    // push (applied as 40 px away from the centre), the boss body stack Fire0NabelBody (stay loop is shown instead).
    public partial class RaidSimulation
    {
        public const int NabelM2Rec = 25, NabelM2OrbHits = 2; // [24] = the party of a per-party object (fire orb / spear; 12-player interfere, user decision 2026-12-06)
        public const float NabelM2DamagePercent = .25f;
        // 0 start tick (-1 idle), 1 phase (0 intro, 1 sequences, 2 outro, 3 groggy), 2 phase tick, 3 sequence, 4 sequence tick,
        // 5 success count, 6 next object id, 7..10 seat order of the current spear generator
        public int[] NabelM2 = NewM2();

        static int[] NewM2() => new[] { -1, 0, 0, 0, 0, 0, 1, 0, 1, 2, 3 };
        // records of NabelM2Rec floats: 0 type (1 wall, 2 fire orb, 3 blue orb, 4 spear), 1 id, 2 x, 3 y, 4 state, 5 state tick,
        //  6 spawn tick, then per type:
        //  wall: 7 angle, 8 dir, 9 start x, 10 start y, 11 dest x, 12 dest y, 13 speed, 14 marker x, 15 marker y, 16 kind
        //        (0 FireRange, 1 FireRange2), 17 reverse-to x, 18 reverse-to y; states 0 start, 1 start move, 2 wait, 3 move,
        //        4 end, 5 reverse
        //  fire orb: 7 count, 8 leg ms, 9 legs, 10..17 waypoints, 18 from x, 19 from y, 20..23 last hit window per seat;
        //        states 0 start, 1 moving, 2 destroyed (success), 3 end explosion
        //  blue orb: 7 x speed, 8 y speed; states 0 start, 1 loop, 2 end
        //  spear: 7 target id, 8 arrival tick, 9 origin x, 10 origin y (basic.act TELEPORT: Nabel x, y - 300);
        //        states 0 following, 1 placed, 3 flying (Move.act, speed 3000 px/s from the origin), 2 exploded
        public List<float> NabelM2Obj = new List<float>();
        public int[] NabelM2Carry = new int[0]; // per player: tick the carried orb was picked up, -1 none
        public int NabelReviewForceMain = -1;   // review / test only (never serialized): 2 = always Fire_Main_2, 0 = always Fire_Main_0
        public bool NabelM2Active => NabelM2[0] >= 0;

        // Test / review only: drop whichever main the cycle drew and start the requested one from the same moment.
        public void ResetForMainTest(int main)
        {
            ResetNabelFireMain2();
            ResetNabelFireMain0();
            Zones.RemoveAll(z => !z.FromPlayer
                && z.RoomId == BossRoom
                && z.Tag != null
                && z.Tag.StartsWith("NabelEl", StringComparison.Ordinal));
            NabelModeStage = 3;
            NabelVulnerableUntilTick = 0;
            NabelBossZ = 0;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            Boss.Position = Map(NabelArena.CenterX, NabelArena.CenterY);

            if (main == 0)
            {
                BeginNabelFireMain0();
            }
            else
            {
                BeginNabelFireMain2();
            }
        }

        public bool NabelM2Carrying(int playerId) => playerId >= 0 && playerId < NabelM2Carry.Length && NabelM2Carry[playerId] >= 0;

        void ResetNabelFireMain2()
        {
            NabelM2 = NewM2();
            NabelM2Obj.Clear();
            NabelM2Carry = new int[0];
            ClearGuestM2();
        }

        const float M2Cx = NabelArena.CenterX, M2Cy = NabelArena.CenterY;

        // DNF DISTANCE on the floor: the y axis is the 0.29-deep floor ellipse (same metric as the circle hit tests).
        static float M2Dist(float ax, float ay, float bx, float by)
        {
            float dx = ax - bx, dy = (ay - by) / .29f;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // Outward (fire side) unit vector of a wall in map px (y down): o:angle counter-clockwise on screen, mirrored by dir.
        public static void NabelM2WallForward(float angle, float dir, out float fx, out float fy)
        {
            double a = angle * Math.PI / 180;
            fx = (float)Math.Cos(a) * (dir < 0 ? -1 : 1);
            fy = -(float)Math.Sin(a);
        }

        // Depth of a map point inside a wall's rect ([RECT INFO] 2000 3000 = 2000 px along o:angle, 3000 px across; > 0 = burning
        //  side), float.MinValue outside the 3000 px width.
        public static float NabelM2WallDepth(List<float> o, int b, float px, float py)
        {
            float fx, fy;
            NabelM2WallForward(o[b + 7], o[b + 8], out fx, out fy);
            float dx = px - o[b + 2], dy = py - o[b + 3];
            float lateral = dx * -fy + dy * fx;
            return Math.Abs(lateral) > 1500f ? float.MinValue : dx * fx + dy * fy;
        }

        int M2Add(int type, float x, float y, params float[] extra)
        {
            int b = NabelM2Obj.Count;

            for (int i = 0; i < NabelM2Rec; i++)
            {
                NabelM2Obj.Add(0);
            }

            NabelM2Obj[b] = type;
            NabelM2Obj[b + 1] = NabelM2[6]++;
            NabelM2Obj[b + 2] = x;
            NabelM2Obj[b + 3] = y;
            NabelM2Obj[b + 5] = TickIndex;
            NabelM2Obj[b + 6] = TickIndex;

            for (int i = 0; i < extra.Length; i++)
            {
                NabelM2Obj[b + 7 + i] = extra[i];
            }

            return b;
        }

        void M2State(int b, int state)
        {
            NabelM2Obj[b + 4] = state;
            NabelM2Obj[b + 5] = TickIndex;
        }

        void M2Wall(
            int kind,
            float x,
            float y,
            float angle,
            float dir,
            float sx,
            float sy,
            float dx,
            float dy,
            float speed) => M2Add(1, x, y, angle, dir, sx, sy, dx, dy, speed, x, y, kind, 0, 0);

        // one fire orb per present party (user decision 2026-12-06: each party has its own orbs, spears and success count; the owner's first)
        void M2FireOrb(float x, float y, float moveMs, params float[] wp)
        {
            int legs = wp.Length / 2;
            var extra = new float[17];
            extra[0] = NabelM2OrbHits;
            extra[1] = moveMs / legs;
            extra[2] = legs;

            for (int i = 0; i < wp.Length; i++)
            {
                extra[3 + i] = wp[i];
            }

            extra[11] = x;
            extra[12] = y;

            for (int i = 13; i < 17; i++)
            {
                extra[i] = -1;
            }

            int b = M2Add(2, x, y, extra);
            NabelM2Obj[b + 24] = InterfereOwnerParty;
            int gm = GuestPartyMask;

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((gm >> q & 1) != 0)
                {
                    b = M2Add(2, x, y, extra);
                    NabelM2Obj[b + 24] = q;
                }
            }
        }

        void M2BlueOrb(float x, float y, float xs, float ys) => M2Add(3, x, y, x >= M2Cx ? -xs : xs, ys);

        bool M2At(int ms) => TickIndex == NabelM2[4] + MsTicks(ms);

        void BeginNabelFireMain2()
        {
            ResetNabelFireMain2();
            NabelM2[0] = NabelM2[2] = TickIndex;
            NabelM2Carry = Enumerable.Repeat(-1, Players.Count).ToArray();
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelActionEndTick = int.MaxValue;
            NabelMainStartTick = TickIndex;
            PlanAt(0, 800, 1, -50, 0, 0, false);
            PlanAt(1200, 1200, 0, M2Cx, 300, 100, false);
            PlanAt(1200, 1200, 3, 1, 0, 0, false);
            Boss.PatternName = NabelModeName(NabelMode) + " 메인 패턴 · 재해";
            Emit("NabelElementMain", Boss.Position, NabelMode, -1);
        }

        void M2EndCarry(int id, bool push)
        {
            if (!NabelM2Carrying(id))
            {
                return;
            }

            NabelM2Carry[id] = -1;
            var p = Players[id];
            p.Invulnerable = Math.Max(p.Invulnerable, .3f); // INVINCIBLE APPENDAGE 300
            if (push)
            {
                p.Position = ArenaMove(
                    p.Position,
                    Px(p.Position, NabelArena.Px(p.Position.x) >= M2Cx ? 40 : -40, 0)); // SUPER DAMAGE push 200 px/s x 200 ms
            }

            Emit("NabelM2CarryEnd", p.Position, 0, id);
        }

        void M2SequenceEvents()
        {
            int seq = NabelM2[3];
            float cx = M2Cx, cy = M2Cy;

            if (M2At(0))
            {
                NabelCast(25000, 0xFF0000 | 1 << 24, 2);
            }

            foreach (int g in new[] { 4000, 10000, 16000 })
            { // FireBlackSpearTarget
                if (M2At(g))
                { // the order is drawn when the generator appears
                    var seats = new List<int> { 0, 1, 2, 3 };

                    for (int i = 0; i < 4; i++)
                    {
                        int k = i + (int)(NextRandom() % (uint)(4 - i));
                        int t = seats[i];
                        seats[i] = seats[k];
                        seats[k] = t;
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        NabelM2[7 + i] = seats[i];
                    }

                    int gm = GuestPartyMask; // every other present party draws its own order of its four party seats
                    for (int q = 0; q < InterfereRules.MaxParties; q++)
                    {
                        if ((gm >> q & 1) == 0)
                        {
                            continue;
                        }

                        var gs = new List<int> { 0, 1, 2, 3 };

                        for (int i = 0; i < 4; i++)
                        {
                            int k = i + (int)(NextRandom() % (uint)(4 - i));
                            int t = gs[i];
                            gs[i] = gs[k];
                            gs[k] = t;
                        }

                        for (int i = 0; i < 4; i++)
                        {
                            Interfere[InterfereRules.M2Spears + q * 4 + i] = gs[i];
                        }
                    }
                }

                for (int pair = 0; pair < 2; pair++)
                {
                    if (M2At(g + 3000 * pair))
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            int seat = PartySeatSlot(InterfereOwnerParty, NabelM2[7 + pair * 2 + k]);

                            if (seat < 0 || seat >= Players.Count || Players[seat].Hp <= 0 || Players[seat].Departed)
                            {
                                continue; // basic.act: no such player -> DESTROY (the owner party's seat k; = k without a roster)
                            }

                            var p = Players[seat];
                            int sb = M2Add(4, NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y), seat, 0, BossPx, BossPy - 300f);
                            NabelM2Obj[sb + 24] = InterfereOwnerParty;
                        }
                    }
                }

                if (InterfereRoster)
                {
                    for (int pair = 0; pair < 2; pair++)
                    {
                        if (M2At(g + 3000 * pair))
                        {
                            int gm = GuestPartyMask; // the other parties' spears (their own order)
                            for (int q = 0; q < InterfereRules.MaxParties; q++)
                            {
                                if ((gm >> q & 1) == 0)
                                {
                                    continue;
                                }

                                for (int k = 0; k < 2; k++)
                                {
                                    int seat = PartySeatSlot(q, M2SpearSeat(q, pair * 2 + k));

                                    if (seat < 0 || seat >= Players.Count || Players[seat].Hp <= 0 || Players[seat].Departed)
                                    {
                                        continue;
                                    }

                                    var p = Players[seat];
                                    int sb = M2Add(
                                        4,
                                        NabelArena.Px(p.Position.x),
                                        NabelArena.Py(p.Position.y),
                                        seat,
                                        0,
                                        BossPx,
                                        BossPy - 300f);
                                    NabelM2Obj[sb + 24] = q;
                                }
                            }
                        }
                    }
                }
            }

            if (seq == 0)
            {
                if (M2At(2000))
                {
                    M2Wall(0, cx + 900, cy, 0, 1, cx + 400, cy, cx, cy, 25);
                    M2Wall(0, cx - 900, cy, 0, -1, cx - 400, cy, cx, cy, 25);
                }

                if (M2At(3000))
                {
                    M2FireOrb(cx - 100, cy + 100, 25000, cx - 100, cy - 100, cx - 100, cy + 100, cx - 100, cy - 100, cx - 100, cy + 100);
                    M2FireOrb(cx + 100, cy - 100, 25000, cx + 100, cy + 100, cx + 100, cy - 100, cx + 100, cy + 100, cx + 100, cy - 100);
                }

                if (M2At(3000) || M2At(11000))
                {
                    M2BlueOrb(cx - Rr(200, 300), cy + Rr(50, 100), 30, 0);
                    M2BlueOrb(cx + Rr(200, 300), cy - Rr(50, 100), 30, 0);
                }

                if (M2At(7000) || M2At(15000))
                {
                    M2BlueOrb(cx - Rr(200, 300), cy - Rr(50, 100), 30, 0);
                    M2BlueOrb(cx + Rr(200, 300), cy + Rr(50, 100), 30, 0);
                }
            }
            else if (seq == 1)
            {
                if (M2At(2000))
                {
                    M2Wall(0, cx, cy - 500, 90, 1, cx, cy - 300, cx, cy - 100, 25);
                    M2Wall(0, cx, cy + 300, -90, -1, cx, cy + 100, cx, cy - 100, 25);
                }

                if (M2At(3000))
                {
                    M2FireOrb(cx - 600, cy - 50, 25000, cx + 600, cy - 50, cx - 600, cy - 50);
                    M2FireOrb(cx + 600, cy - 50, 25000, cx - 600, cy - 50, cx + 600, cy - 50);
                }

                if (M2At(3000) || M2At(11000) || M2At(19000))
                {
                    M2BlueOrb(cx - Rr(400, 500), cy - Rr(90, 100), 60, 20);
                    M2BlueOrb(cx + Rr(400, 500), cy - Rr(90, 100), 60, 20);
                }

                if (M2At(7000) || M2At(15000) || M2At(23000))
                {
                    M2BlueOrb(cx - Rr(400, 500), cy + Rr(40, 50), 60, -20);
                    M2BlueOrb(cx + Rr(400, 500), cy + Rr(40, 50), 60, -20);
                }
            }
            else
            {
                if (M2At(0))
                {
                    M2Wall(1, cx - 800, cy, 135, 1, cx - 800, cy, cx, cy - 100, 40);
                    M2Wall(1, cx + 800, cy, 45, 1, cx + 800, cy, cx, cy - 100, 40);
                    M2Wall(1, cx - 800, cy, -135, 1, cx - 800, cy, cx, cy - 100, 40);
                    M2Wall(1, cx + 800, cy, -45, 1, cx + 800, cy, cx, cy - 100, 40);
                    M2FireOrb(cx, cy - 125, 25000, cx + 250, cy, cx - 250, cy, cx, cy - 125);
                    M2FireOrb(cx + 250, cy, 25000, cx - 250, cy, cx, cy - 125, cx + 250, cy);
                    M2FireOrb(cx - 250, cy, 25000, cx, cy - 125, cx + 250, cy, cx - 250, cy);
                }

                bool a = M2At(3000) || M2At(11000) || M2At(19000), b2 = M2At(7000) || M2At(15000) || M2At(23000);

                if (a || b2)
                {
                    int extra = (int)(NextRandom() % 2);
                    bool[] make = { a || (b2 && extra == 0), a || (b2 && extra == 1), b2 || (a && extra == 0), b2 || (a && extra == 1) };

                    if (make[0])
                    {
                        M2BlueOrb(cx - Rr(100, 120), cy + Rr(50, 100), 30, 0);
                    }

                    if (make[1])
                    {
                        M2BlueOrb(cx + Rr(100, 120), cy - Rr(50, 100), 30, 0);
                    }

                    if (make[2])
                    {
                        M2BlueOrb(cx - Rr(100, 120), cy - Rr(50, 100), 30, 0);
                    }

                    if (make[3])
                    {
                        M2BlueOrb(cx + Rr(100, 120), cy + Rr(50, 100), 30, 0);
                    }
                }
            }

            var o = NabelM2Obj;

            if (seq < 2 && M2At(5000))
            {
                for (int b = 0; b < o.Count; b += NabelM2Rec)
                {
                    if (o[b] == 1 && o[b + 16] == 0 && o[b + 4] < 4)
                    {
                        M2State(b, 3);     // SET_TARGET_MOVE_ACTION
                    }
                }
            }

            if (M2At(25000))
            {
                for (int b = 0; b < o.Count; b += NabelM2Rec)
                {
                    if (o[b] == 1 && o[b + 4] != 4)
                    {
                        M2State(b, 4);                                                                           // walls -> End.act
                    }

                    if (o[b] == 2 && o[b + 4] < 2)
                    {
                        M2State(b, 3);
                        float end = 0;
                        var z = PartyZone(
                            Circle(Map(o[b + 2], o[b + 3]), NR(6000), .02f, .25f, .1f, Bonus(200), ElTag("OrbExp")),
                            (int)o[b + 24]);
                        AddEnemy(z, 0, ref end);
                        Emit("NabelM2OrbExplode", Map(o[b + 2], o[b + 3]), 0, -1);
                    }
                }

                if (seq != 1)
                {
                    for (int i = 0; i < NabelM2Carry.Length; i++)
                    {
                        M2EndCarry(i, true);
                    }
                }
            }

            if (M2At(27000))
            {
                for (int b = o.Count - NabelM2Rec; b >= 0; b -= NabelM2Rec)
                {
                    if (o[b] == 4)
                    {
                        o.RemoveRange(b, NabelM2Rec);
                    }
                }

                if (seq < 2)
                {
                    NabelM2[3] = seq + 1;
                    NabelM2[4] = TickIndex;
                    M2SequenceEvents();
                }
            }
        }

        void M2UpdateObjects()
        {
            var o = NabelM2Obj;

            for (int b = o.Count - NabelM2Rec; b >= 0; b -= NabelM2Rec)
            {
                int type = (int)o[b], state = (int)o[b + 4], age = TickIndex - (int)o[b + 5];

                if (type == 1)
                { // ---- wall
                    bool r2 = o[b + 16] == 1;

                    if (state == 0 && age >= MsTicks(550))
                    {
                        M2State(b, r2 ? 3 : 1);
                    }
                    else if (state == 1)
                    {
                        float t = Math.Min(1f, age / (float)MsTicks(250));
                        o[b + 2] = o[b + 14] + (o[b + 9] - o[b + 14]) * t;
                        o[b + 3] = o[b + 15] + (o[b + 10] - o[b + 15]) * t;

                        if (t >= 1)
                        {
                            M2State(b, 2);
                        }
                    }
                    else if (state == 3 || state == 5)
                    {
                        float tx = state == 3
                            ? o[b + 11]
                            : o[b + 17],
                            ty = state == 3 ? o[b + 12] : o[b + 18],
                            speed = state == 3 ? o[b + 13] : 500f,
                            dx = tx - o[b + 2],
                            dy = ty - o[b + 3],
                            d = (float)Math.Sqrt(dx * dx + dy * dy),
                            step = speed * FixedStep;

                        if (d <= step)
                        {
                            o[b + 2] = tx;
                            o[b + 3] = ty;

                            if (state == 5)
                            {
                                M2State(b, 3);
                            }
                        }
                        else
                        {
                            o[b + 2] += dx / d * step;
                            o[b + 3] += dy / d * step;
                        }

                        if (state == 3)
                        {
                            for (int i = 0; i < NabelM2Carry.Length; i++)
                            { // CHECK_TRIGGER: a carried orb inside the rect (POS OFFSET -20)
                                if (!NabelM2Carrying(i) || Players[i].Hp <= 0)
                                {
                                    continue;
                                }

                                var p = Players[i];

                                if (NabelM2WallDepth(o, b, NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y)) <= -20f)
                                {
                                    continue;
                                }

                                M2EndCarry(i, true);
                                float mx = o[b + 14] - o[b + 2],
                                    my = o[b + 15] - o[b + 3],
                                    md = (float)Math.Sqrt(mx * mx + my * my),
                                    back = Math.Min(
                                    100f,
                                    md);
                                o[b + 17] = o[b + 2] + (md > 0 ? mx / md * back : 0);
                                o[b + 18] = o[b + 3] + (md > 0 ? my / md * back : 0);
                                M2State(b, 5);
                                Emit("NabelM2WallPush", Map(o[b + 2], o[b + 3]), 0, i);
                                break;
                            }
                        }
                    }
                    else if (state == 4 && age >= MsTicks(1389))
                    {
                        o.RemoveRange(b, NabelM2Rec);
                        continue;
                    }

                    state = (int)o[b + 4];
                    age = TickIndex - (int)o[b + 5];
                    int every = state == 2 || state == 3 ? 250 : state == 5 ? 1000 : state == 4 ? (r2 ? 300 : 250) : 0;

                    if (every > 0 && age % MsTicks(every) == 0)
                    { // CHECK TIME EX <every> IMMEDIATE
                        float fx, fy;
                        NabelM2WallForward(o[b + 7], o[b + 8], out fx, out fy);
                        float end = 0;
                        var z = Box(
                            Map(o[b + 2] + fx * 1000f, o[b + 3] + fy * 1000f),
                            new Vector2(1500f * NabelPx, 1000f * NabelPy),
                            .02f,
                            .05f,
                            .05f,
                            Bonus(250),
                            ElTag(state == 5 || state == 4 ? "WallAll" : "Wall"));
                        z.RotationDegrees = (float)(Math.Atan2(-fy, fx) * 180 / Math.PI) - 90f;
                        AddEnemy(z, 0, ref end);
                    }
                }
                else if (type == 2)
                { // ---- fire orb (FireBlackHole)
                    if (state == 0 && age >= MsTicks(720))
                    {
                        M2State(b, 1);
                    }
                    else if (state == 1)
                    {
                        float ms = age * FixedStep * 1000f, leg = o[b + 8];
                        int n = (int)o[b + 9], i = Math.Min(n - 1, (int)(ms / leg));
                        float t = Math.Min(1f, (ms - i * leg) / leg);
                        float fx = i == 0 ? o[b + 18] : o[b + 10 + (i - 1) * 2], fy = i == 0 ? o[b + 19] : o[b + 11 + (i - 1) * 2];
                        o[b + 2] = fx + (o[b + 10 + i * 2] - fx) * t;
                        o[b + 3] = fy + (o[b + 11 + i * 2] - fy) * t;
                    }
                    else if (state >= 2 && age >= MsTicks(1500))
                    {
                        o.RemoveRange(b, NabelM2Rec);
                        continue;
                    }
                }
                else if (type == 3)
                { // ---- blue orb (FireMainTarget)
                    if (state == 0 && age >= MsTicks(180))
                    {
                        M2State(b, 1);
                    }
                    else if (state == 1)
                    {
                        o[b + 2] += o[b + 7] * FixedStep;
                        o[b + 3] += o[b + 8] * FixedStep;
                        PlayerState taker = null;

                        foreach (var p in Players)
                        {
                            if (p.Hp > 0
                                && !p.Departed
                                && !NabelM2Carrying(p.Id)
                                && M2Dist(NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y), o[b + 2], o[b + 3]) < 50f)
                            {
                                taker = p;
                                break;
                            }
                        }

                        if (taker != null)
                        {
                            if (NabelM2Carry.Length != Players.Count)
                            {
                                NabelM2Carry = Enumerable.Repeat(-1, Players.Count).ToArray();
                            }

                            NabelM2Carry[taker.Id] = TickIndex;
                            M2State(b, 2);
                            Emit("NabelM2OrbTaken", taker.Position, 0, taker.Id);
                        }
                        else if (age >= MsTicks(3000))
                        {
                            M2State(b, 2);
                        }
                    }
                    else if (state == 2 && age >= MsTicks(640))
                    {
                        o.RemoveRange(b, NabelM2Rec);
                        continue;
                    }
                }
                else if (type == 4)
                { // ---- spear (FireBlackSpearEx + FireBlackSpearDes)
                    int seat = (int)o[b + 7], life = TickIndex - (int)o[b + 6];

                    if (state == 0)
                    {
                        if (seat < Players.Count)
                        {
                            o[b + 2] = NabelArena.Px(Players[seat].Position.x);
                            o[b + 3] = NabelArena.Py(Players[seat].Position.y);
                        }

                        if (life >= MsTicks(1920))
                        {
                            M2State(b, 1); // REMOVE MOVE PARENT after follow_time
                        }
                    }
                    else if (state == 1 && life >= MsTicks(2720))
                    { // start 720 + wait 1200 + movewait 800 -> Move.act: SPEED 3000 to the warning
                        float fdx = o[b + 2] - o[b + 9], fdy = o[b + 3] - o[b + 10];
                        o[b + 8] = TickIndex + MsTicks((float)Math.Sqrt(fdx * fdx + fdy * fdy) / 3000f * 1000f);
                        M2State(b, 3);
                    }
                    else if (state == 3 && TickIndex >= (int)o[b + 8])
                    { // Exp.act frame 0
                        int sparty = (int)o[b + 24],
                            ks = seat >= 0 && seat < Players.Count
                            ? SeatInParty(Players[seat])
                            : seat; // ks = the seat inside its party (= slot for the owner)
                        M2State(b, 2);
                        float end = 0;
                        var z = PartyZone(Circle(Map(o[b + 2], o[b + 3]), NR(250), .02f, .05f, .1f, Bonus(200), ElTag("Spear")), sparty);
                        AddEnemy(z, 0, ref end);
                        Emit("NabelM2Spear", Map(o[b + 2], o[b + 3]), 0, seat);

                        for (int f = 0; f < o.Count; f += NabelM2Rec)
                        { // FireBlackHole move action: TARGET_n trigger, reset every 3000 ms (its own party's orbs only)
                            if (o[f] != 2
                                || o[f + 4] != 1
                                || (int)o[f + 24] != sparty
                                || ks < 0
                                || ks > 3
                                || M2Dist(o[f + 2], o[f + 3], o[b + 2], o[b + 3]) >= 200f)
                            {
                                continue;
                            }

                            int window = (TickIndex - (int)o[f + 5]) / MsTicks(3000);

                            if ((int)o[f + 20 + ks] == window)
                            {
                                continue;
                            }

                            o[f + 20 + ks] = window;
                            o[f + 7] -= 1;
                            Emit("NabelM2OrbHit", Map(o[f + 2], o[f + 3]), o[f + 7], seat);

                            if (o[f + 7] <= 0)
                            {
                                M2State(f, 2);
                                int cnt = M2AddSuccess(sparty);
                                Emit("NabelM2OrbDestroyed", Map(o[f + 2], o[f + 3]), cnt, seat);
                            }
                        }
                    }
                    else if (state == 2 && age >= MsTicks(900))
                    {
                        o.RemoveRange(b, NabelM2Rec);
                        continue;
                    }
                }
            }

            for (int i = 0; i < NabelM2Carry.Length; i++)
            {
                if (NabelM2Carrying(i) && (TickIndex - NabelM2Carry[i] >= MsTicks(20000) || Players[i].Hp <= 0))
                {
                    M2EndCarry(i, Players[i].Hp > 0);
                }
            }
        }

        // Wall rect hits skip players that carry an orb ([NOT HAVE FOLLOWING OBJECT] PASSIVE 109131154).
        bool NabelM2WallSkips(AttackZone zone, PlayerState player) => zone.Tag != null
            && zone.Tag.EndsWith("Wall", StringComparison.Ordinal)
            && NabelM2Carrying(player.Id);

        void UpdateNabelFireMain2()
        {
            if (NabelM2[0] < 0)
            {
                return;
            }

            int phase = NabelM2[1], age = TickIndex - NabelM2[2];

            if (phase == 0)
            {
                if (age >= MsTicks(1200 + 1140))
                {
                    NabelM2[1] = 1;
                    NabelM2[2] = NabelM2[4] = TickIndex;
                    NabelM2[3] = 0;
                    M2SequenceEvents();
                }

                return;
            }

            if (phase == 1)
            {
                if (age > 0)
                {
                    M2SequenceEvents();
                }

                M2UpdateObjects();

                if (age >= MsTicks(81000))
                { // fire_main_2_1: during_time >= 81000 -> the manager's objects are destroyed, fire_main_2_2
                    NabelM2Obj.Clear();

                    for (int i = 0; i < NabelM2Carry.Length; i++)
                    {
                        M2EndCarry(i, false);
                    }

                    Zones.RemoveAll(z => !z.FromPlayer
                        && z.RoomId == BossRoom
                        && z.Tag != null
                        && z.Tag.StartsWith("NabelEl", StringComparison.Ordinal));
                    NabelM2[1] = 2;
                    NabelM2[2] = TickIndex;
                    NabelMovePlan = Array.Empty<float>();
                    nmStart = -1;
                    PlanAt(1050, 1050, 0, M2Cx, M2Cy, 0, false);
                }

                return;
            }

            if (phase == 2)
            {
                if (age >= MsTicks(2000))
                { // SET ATTACK ACTION 44 = main_groggy_fire (15000 ms)
                    NabelM2[1] = 3;
                    NabelM2[2] = TickIndex;
                    NabelModeStage = 4;
                    NabelVulnerableUntilTick = TickIndex + NabelMainGroggyTicks;
                    NabelMainStartTick = -1;
                    PlayNabelBody(7);
                    NabelMovePlan = Array.Empty<float>();
                    nmStart = -1;
                    NabelBossZ = 0;
                    PlanAt(400, 700, 1, -100, 0, 0, true);
                    NabelCast(15000, 0x00FF00 | 1 << 24, 0);
                    Boss.PatternName = NabelModeName(NabelMode) + " 메인 종료 · 그로기 15초 · 받는 피해 " + (int)Math.Round(NabelM2[5] * NabelM2DamagePercent * 100) + "%";
                    Emit("NabelElementMainSuccess", Boss.Position, NabelM2[5], -1);
                }

                return;
            }

            if (age >= NabelMainGroggyTicks - 1)
            {
                ResetNabelFireMain2(); // main_groggy_fire f150: c:fire_main_1_during 0, success_count 0
            }
        }
    }
}
