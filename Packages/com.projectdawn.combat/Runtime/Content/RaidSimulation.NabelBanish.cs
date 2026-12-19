#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // v94 banish space ("기시감") of Nabel phase 2, from the source data
    //  (Research/nabel-patterns-20261109/banish-space-analysis.md, falling-outmap-condensed.txt, falling-map-dump.txt).
    //  domeattackfalling warning.act, ON FINISH CHARACTER PARRYING CHECKER: every player that did not parry, was hit and stands
    //   inside the ellipse gets FallingObject_2 (109129191), push_dir -1 when its x <= the dome x, else +1.
    //  FallingObject_2: start.act BEGIN GRAB (50 ms poll) -> loop.act SPEED 3000 ACCEL to map_start_x - 200 / map_end_x + 200,
    //   100 ms poll x <= 10 / x >= 1520 -> MOVE MAP (0,1) / (2,1) = Dawn rooms 3 / 5 -> end.act TELEPORT (mapCenterX, 350, z 1000),
    //   Move_Eff.ani at (mapCenterX, 580), 50 ms + 760 ms later DOWN_MOVE SPEED 4000 to z 0 -> END GRAB.
    //  UpBarrier (109130372): TARGET CASTING c:nabel_phase_2_falling_basic_time 50000 ms (reverse, red, name 57333013 "기시감").
    //   Every character parry of an EnergyAttack / TargetWarningObject in that map: [TARGET CASTING TIME]
    //   c:nabel_phase_2_falling_parry_time 10000 -- measured on the guide footage as minus 10 s (150 px gauge, -30 px per guard).
    //   Gauge end -> active.act (INVINCIBLE 2000, grab, +100 z in 2000 ms ACCEL) -> up.act (MOVE MAP (1,1); TELEPORT centre
    //   + rr(-300,300), centre y + rr(-100,60), z rr(300,350); 1700 ms) -> down.act (END GRAB THROWING 100 -600, INVINCIBLE 2000).
    //   proc.act: every 5000 ms a player in another map without an UpBarrier (dead) is moved back to the centre.
    //  Side maps 100012635 / 100012636: walkable x 16..1552, y 192..588 (map grid rows 8..48 minus the 8 blocked tile rows).
    //  FallingMapNabel_0 (109130370), one per side map: stay -> (a player is there) move 2100 ms -> [select 1100 ms -> sequence] x 3
    //   in random order -> select -> sequenceend 9900 ms -> stay. Frame times from the ANI delays.
    //  Assumptions (not in the data): a grabbed character is not hit; the END GRAB throw is reduced to the vertical fall;
    //   the 1 s / 5 s polls are aligned to the action start / the shared tick; a zero-length [FRAME] n n move takes that frame.
    //  Not reproduced: GLITCH shader of the side-map Nabel, SHAKING, bleeding / lightning status of the attack infos.
    public partial class RaidSimulation
    {
        public const int NabelBanRoomLeft = 3, NabelBanRoomRight = 5, NabelBanBasicMs = 50000, NabelBanParryMs = 10000;
        // 2026-12-08: movable area / points from DungeonRooms (Tools/GenerateDungeonRooms.py; original values unchanged, edits in Data/DungeonOverrides).
        public static readonly float NabelBanMinX = DungeonRooms.NabelBanish.MinX, NabelBanMaxX = DungeonRooms.NabelBanish.MaxX,
            NabelBanMinY = DungeonRooms.NabelBanish.MinY, NabelBanMaxY = DungeonRooms.NabelBanish.MaxY;
        public const int BanN = 6, BanBossN = 10, BanBossFN = 12;
        public const int BanPush = 1, BanFall = 2, BanWait = 3, BanRise = 4, BanUp = 5, BanDown = 6;
        // per player: 0 stage, 1 stage start tick, 2 gauge end tick, 3 push dir, 4 gauge start tick, 5 counted guards
        public int[] NabelBan = new int[0];
        // per player: 0 push start x px, 1 push y px, 2 height z px, 3 push destination x px
        public float[] NabelBanF = new float[0];
        // per side room (0 = left room 3, 1 = right room 5): 0 action (0 stay 1 move 2 select 3-5 sequence 0-2, 6 end), 1 action start tick,
        //  2 select count, 3 sequence order (s0 + 3 s1 + 9 s2), 4 pattern_count, 5 facing, 6 next step, 7 flash start tick (-1 none),
        //  8 spear angle, 9 target warning zone id
        public int[] NabelBanBoss = NewBanBoss();
        // per side room: 0-2 position x y z px, 3-5 move from, 6-8 move to, 9 move start tick (-1 none), 10 move end tick, 11 accel
        public float[] NabelBanBossF = NewBanBossF();

        static int[] NewBanBoss()
        {
            var a = new int[2 * BanBossN];

            for (int r = 0; r < 2; r++)
            {
                a[r * BanBossN + 5] = 1;
                a[r * BanBossN + 7] = -1;
                a[r * BanBossN + 9] = -1;
            }

            return a;
        }

        static float[] NewBanBossF()
        {
            var a = new float[2 * BanBossFN];

            for (int r = 0; r < 2; r++)
            {
                a[r * BanBossFN] = 400;
                a[r * BanBossFN + 1] = 430;
                a[r * BanBossFN + 9] = -1;
            }

            return a;
        }

        public static int NabelBanRoomOf(int index) => index == 0 ? NabelBanRoomLeft : NabelBanRoomRight;

        public static int NabelBanIndexOf(int room) => room == NabelBanRoomLeft ? 0 : room == NabelBanRoomRight ? 1 : -1;

        public int NabelBanStage(int id) => id >= 0 && id * BanN < NabelBan.Length ? NabelBan[id * BanN] : 0;

        public float NabelBanHeight(int id) => id >= 0 && id * 4 + 2 < NabelBanF.Length ? NabelBanF[id * 4 + 2] : 0f;

        // Remaining share of the 50 s gauge (1 = full); 0 when the player is not in a side room with the gauge running.
        public float NabelBanGauge(int id)
        {
            int s = NabelBanStage(id);

            if (s != BanFall && s != BanWait)
            {
                return 0f;
            }

            return Math.Max(0f, Math.Min(1f, (NabelBan[id * BanN + 2] - TickIndex) / (float)MsTicks(NabelBanBasicMs)));
        }

        // Grabbed stages: the character cannot act.
        public bool NabelBanHeld(int id)
        {
            int s = NabelBanStage(id);
            return s == BanPush || s == BanFall || s == BanRise || s == BanUp || s == BanDown;
        }

        public bool NabelBanSideRoom(int room) => NabelArenaActive && (room == NabelBanRoomLeft || room == NabelBanRoomRight);

        public static Vector2 NabelBanClamp(Vector2 w)
        {
            if (DungeonRooms.NabelBanish.Multi)
            {
                DungeonRooms.NabelBanish.Nearest(NabelArena.Px(w.x), NabelArena.Py(w.y), out float mx, out float my);
                return NabelArena.ToWorld(mx, my);
            }

            float x = Math.Max(
                NabelBanMinX,
                Math.Min(NabelBanMaxX, NabelArena.Px(w.x))),
                y = Math.Max(NabelBanMinY, Math.Min(NabelBanMaxY, NabelArena.Py(w.y)));
            return NabelArena.ToWorld(x, y);
        }

        // Side-map Nabel for the client: position (map px), height, facing, action, action age in ms.
        public void NabelBanBossPose(int index, out float x, out float y, out float z, out int facing, out int action, out float ageMs)
        {
            int b = index * BanBossN, f = index * BanBossFN;
            x = NabelBanBossF[f];
            y = NabelBanBossF[f + 1];
            z = NabelBanBossF[f + 2];
            facing = NabelBanBoss[b + 5];
            action = NabelBanBoss[b];
            ageMs = (TickIndex - NabelBanBoss[b + 1]) * 1000f * FixedStep;
        }

        public int NabelBanFlashTick(int index) => NabelBanBoss[index * BanBossN + 7];

        void ResetNabelBanish()
        {
            if (IsNabel)
            {
                foreach (var p in Players)
                {
                    if (NabelBanStage(p.Id) != 0 && p.RoomId != BossRoom)
                    {
                        NabelMoveRoom(p, BossRoom);
                        p.Position = Map(NabelArena.CenterX, NabelArena.CenterY);
                    }
                }
            }

            NabelBan = new int[0];
            NabelBanF = new float[0];
            NabelBanBoss = NewBanBoss();
            NabelBanBossF = NewBanBossF();
            Zones.RemoveAll(z => !z.FromPlayer && z.Tag != null && z.Tag.StartsWith("NabelElBan", StringComparison.Ordinal));
        }

        void EnsureBan()
        {
            if (NabelBan.Length == Players.Count * BanN)
            {
                return;
            }

            var a = new int[Players.Count * BanN];
            Array.Copy(NabelBan, a, Math.Min(a.Length, NabelBan.Length));
            NabelBan = a;
            var f = new float[Players.Count * 4];
            Array.Copy(NabelBanF, f, Math.Min(f.Length, NabelBanF.Length));
            NabelBanF = f;
        }

        void BanStage(PlayerState p, int stage)
        {
            NabelBan[p.Id * BanN] = stage;
            NabelBan[p.Id * BanN + 1] = TickIndex;
        }

        void BanEvent(string kind, Vector2 at, float value, int target, int room)
        {
            Emit(kind, at, value, target);
            Events[Events.Count - 1].RoomId = room;
        }

        // The white falling attack hit a player that did not parry it.
        void BeginNabelBanish(PlayerState p, AttackZone zone)
        {
            if (!NabelArenaActive || p.RoomId != BossRoom)
            {
                return;
            }

            EnsureBan();

            if (NabelBanStage(p.Id) != 0)
            {
                return;
            }

            BanStage(p, BanPush);
            NabelBan[p.Id * BanN + 3] = PxOf(p) <= NabelArena.Px(zone.Center.x) ? -1 : 1;
            Emit("NabelBanStart", p.Position, NabelBan[p.Id * BanN + 3], p.Id);
        }

        // Test / review only: send a player through the banish without the falling attack.
        public void ResetForBanishTest(int playerId, int dir)
        {
            EnsureBan();
            var p = Players[playerId];

            if (NabelBanStage(playerId) != 0 || p.RoomId != BossRoom)
            {
                return;
            }

            BanStage(p, BanPush);
            NabelBan[playerId * BanN + 3] = dir < 0 ? -1 : 1;
            Emit("NabelBanStart", p.Position, dir < 0 ? -1 : 1, p.Id);
        }

        void NabelBanParry(PlayerState p, AttackZone zone)
        {
            if (NabelBanStage(p.Id) != BanWait)
            {
                return;
            }

            int o = p.Id * BanN;
            NabelBan[o + 2] = Math.Max(TickIndex, NabelBan[o + 2] - MsTicks(NabelBanParryMs));
            NabelBan[o + 5]++;
            Emit("NabelBanParry", p.Position, NabelBan[o + 5], p.Id);
        }

        void UpdateNabelBanish()
        {
            if (!NabelArenaActive)
            {
                return;
            }

            EnsureBan();

            foreach (var p in Players)
            {
                int o = p.Id * BanN, f = p.Id * 4, stage = NabelBan[o];

                if (stage == 0)
                {
                    continue;
                }

                int t = TickIndex - NabelBan[o + 1];
                float ms = t * 1000f * FixedStep;

                if (p.Departed)
                {
                    if (p.RoomId != BossRoom)
                    {
                        NabelMoveRoom(p, BossRoom);
                    }

                    NabelBan[o] = 0;
                    NabelBanF[f + 2] = 0;
                    continue;
                }

                if (NabelBanHeld(p.Id))
                {
                    p.Invulnerable = Math.Max(p.Invulnerable, FixedStep * 2);
                    p.StunTime = 0;
                }

                if (stage == BanPush)
                {
                    if (p.Hp <= 0)
                    {
                        NabelBan[o] = 0;
                        continue;
                    }

                    int loop = MsTicks(50);
                    p.Facing = -NabelBan[o + 3]; // start.act: the character looks back at the dome
                    if (t < loop)
                    {
                        continue;
                    }

                    if (t == loop)
                    {
                        NabelBanF[f] = PxOf(p);
                        NabelBanF[f + 1] = PyOf(p);
                        NabelBanF[f + 3] = NabelBan[o + 3] < 0 ? NabelArena.MapStartX - 200 : NabelArena.MapEndX + 200;
                    }

                    float x0 = NabelBanF[f],
                        dest = NabelBanF[f + 3],
                        T = Math.Max(
                        .001f,
                        Math.Abs(dest - x0) / 3000f),
                        u = Math.Min(1f, (t - loop) * FixedStep / T),
                        x = x0 + (dest - x0) * u * u;
                    p.Position = Map(x, NabelBanF[f + 1]);
                    bool poll = (t - loop) % MsTicks(100) == 0 && t > loop;

                    if ((poll && (NabelBan[o + 3] < 0 ? x <= 10 : x >= 1520)) || u >= 1f)
                    {
                        int room = NabelBan[o + 3] < 0 ? NabelBanRoomLeft : NabelBanRoomRight;
                        NabelMoveRoom(p, room);
                        p.Position = Map(NabelArena.CenterX, 350);
                        NabelBanF[f + 2] = 1000;
                        BanStage(p, BanFall);
                        NabelBan[o + 4] = TickIndex;
                        NabelBan[o + 2] = TickIndex + MsTicks(NabelBanBasicMs);
                        NabelBan[o + 5] = 0;
                        Emit("NabelBanEnter", Map(NabelArena.CenterX, 580), room, p.Id); // Move_Eff.ani at (mapCenterX, 580)
                    }
                }
                else if (stage == BanFall)
                {
                    NabelBanF[f + 2] = ms < 810 ? 1000f : Math.Max(0f, 1000f - 4000f * (ms - 810f) / 1000f);

                    if (ms >= 1060)
                    {
                        NabelBanF[f + 2] = 0;
                        BanStage(p, BanWait);
                        Emit("NabelBanLand", p.Position, 0, p.Id);
                    }
                }
                else if (stage == BanWait)
                {
                    if (p.Hp <= 0)
                    { // proc.act 5000 ms poll: a dead player without the barrier goes back to the centre
                        if (TickIndex % MsTicks(5000) == 0)
                        {
                            NabelMoveRoom(p, BossRoom);
                            p.Position = Map(NabelArena.CenterX, NabelArena.CenterY);
                            NabelBan[o] = 0;
                        }

                        continue;
                    }

                    if (TickIndex >= NabelBan[o + 2])
                    {
                        BanStage(p, BanRise);
                        p.Invulnerable = Math.Max(p.Invulnerable, 2f);
                        p.AttackTime = p.DashTime = p.LungeTime = 0;
                        CancelPlayerAction(p);
                        Emit("NabelBanRise", p.Position, 0, p.Id);
                    }
                }
                else if (stage == BanRise)
                {
                    float u = Math.Min(1f, ms / 2000f);
                    NabelBanF[f + 2] = 100f * u * u;

                    if (ms >= 2000)
                    {
                        NabelMoveRoom(p, BossRoom);
                        float x = NabelArena.CenterX + Rr(-300, 300), y = NabelArena.CenterY + Rr(-100, 60);
                        p.Position = Map(x, y);
                        NabelBanF[f + 2] = Rr(300, 350);
                        p.Invulnerable = Math.Max(p.Invulnerable, 2f);
                        BanStage(p, BanUp);
                        Emit("NabelBanReturn", Map(783, 600), NabelBanF[f + 2], p.Id); // Move_Eff.ani at (783, 600)
                    }
                }
                else if (stage == BanUp)
                {
                    if (ms >= 1700)
                    {
                        BanStage(p, BanDown);
                        p.Invulnerable = Math.Max(p.Invulnerable, 2f);
                        Emit("NabelBanDown", p.Position, NabelBanF[f + 2], p.Id);
                    }
                }
                else if (stage == BanDown)
                {
                    NabelBanF[f + 2] = Math.Max(0f, NabelBanF[f + 2] - 600f * FixedStep);

                    if (NabelBanF[f + 2] <= 0)
                    {
                        NabelBan[o] = 0;
                        p.Invulnerable = Math.Max(p.Invulnerable, 2f - ms / 1000f);
                    }
                }
            }

            // targetwarningobject warning.act: the circles follow the target for follow_time (775 ms), then REMOVE MOVE PARENT
            foreach (var z in Zones)
            {
                if (z.Tag == "NabelElBanTarget" && z.Age >= 0 && z.Age < .775f)
                {
                    var p = Players.FirstOrDefault(q => q.Id == z.TargetId && q.Hp > 0 && !q.Departed && q.RoomId == z.RoomId);

                    if (p != null)
                    {
                        z.Center = p.Position;
                    }
                }
            }

            UpdateBanBoss(0);
            UpdateBanBoss(1);
        }

        // ---------------- FallingMapNabel_0 ----------------
        static readonly float[][] BanStepMs ={
   new float[0],
   new float[]{1680,2100},
   new float[]{100,1100},
   new float[]{0,1750,2150,3350,3700,3850,3950,4350,5450,6050,6250,8550,9350},
   new float[]{0,2650,4050,4850,5650,6250,8250,8950,10050,10100,10450,11550,11650,12650},
   new float[]{0,2700,3700,4700,5700,6700,7700,8700,9300,10000},
   Enumerable.Range(0,30).Select(i=>i*100f).Concat(new[]{9300f,9900f}).ToArray()};

        PlayerState[] BanPlayers(int room, bool includeDead = false) => Players.Where(p => !p.Departed
            && p.RoomId == room
            && (includeDead || p.Hp > 0)
            && NabelBanStage(p.Id) != 0)
            .ToArray();

        PlayerState BanTarget(int room)
        {
            var l = BanPlayers(room);
            return l.Length == 0 ? null : l[(int)(NextRandom() % (uint)l.Length)];
        }

        void BanSet(int r, int action)
        {
            int b = r * BanBossN;
            NabelBanBoss[b] = action;
            NabelBanBoss[b + 1] = TickIndex;
            NabelBanBoss[b + 6] = 0;
        }

        void BanTeleport(int r, float x, float y, float z)
        {
            int f = r * BanBossFN;
            NabelBanBossF[f] = x;
            NabelBanBossF[f + 1] = y;
            NabelBanBossF[f + 2] = z;
            NabelBanBossF[f + 9] = -1;
        }

        // INTERPOLATION MOVE TARGET from now until endMs of the current action; offset = facing-relative (x forward), else absolute.
        void BanMove(int r, float endMs, bool offset, float x, float y, float z, bool accel)
        {
            int b = r * BanBossN, f = r * BanBossFN;
            float cx = NabelBanBossF[f], cy = NabelBanBossF[f + 1], cz = NabelBanBossF[f + 2];
            NabelBanBossF[f + 3] = cx;
            NabelBanBossF[f + 4] = cy;
            NabelBanBossF[f + 5] = cz;
            NabelBanBossF[f + 6] = offset ? cx + x * NabelBanBoss[b + 5] : x;
            NabelBanBossF[f + 7] = offset ? cy + y : y;
            NabelBanBossF[f + 8] = offset ? cz + z : z;
            NabelBanBossF[f + 9] = TickIndex;
            NabelBanBossF[f + 10] = Math.Max(TickIndex + 1, NabelBanBoss[b + 1] + MsTicks(endMs));
            NabelBanBossF[f + 11] = accel ? 1 : 0;
        }

        AttackZone BanAdd(AttackZone z, int room, bool parry)
        {
            float end = 0;

            if (parry)
            {
                z.GuardCue = 2;
            }

            AddEnemy(z, 0, ref end);
            z.RoomId = room;
            return z;
        }

        AttackZone BanCircle(int room, float x, float y, float sizePx, float tell, float bonus, bool parry, string kind)
         => BanAdd(Circle(Map(x, y), NR(sizePx), tell, .05f, .1f, Bonus(bonus), "NabelElBan" + kind), room, parry);

        // A rect measured from the object: length along the angle (counter-clockwise on screen, mirrored when the object faces left).
        AttackZone BanRay(
            int room,
            float x,
            float y,
            float angle,
            int dir,
            float length,
            float width,
            float tell,
            float bonus,
            bool parry,
            string kind)
        {
            float a = dir >= 0 ? angle : 180f - angle;
            a = (a % 360f + 360f) % 360f;

            if (a == 0f)
            {
                a = 360f;
            }

            double rad = a * Math.PI / 180;
            var z = Box(
                Map(x + (float)Math.Cos(rad) * length * .5f, y - (float)Math.Sin(rad) * length * .5f),
                new Vector2(length * .5f * NabelPx, width * .5f * NabelPy),
                tell,
                .05f,
                .1f,
                Bonus(bonus),
                "NabelElBan" + kind);
            z.RotationDegrees = a;
            z.Facing = dir >= 0 ? 1 : -1;
            return BanAdd(z, room, parry);
        }

        // gravitycoreat (attribute 3, wait 600, mode 11): corelinegenerator mode 11 = one gravitycorelineat (3, 600, 0.7, start angle):
        //  start 1000 ms -> loop 600 ms -> endwait 1440 ms -> end frames 0 1 2 (260 ms each): RECT 1800 x 40 from the core.
        void BanCoreLine(int room, float x, float y, float angle, int dir)
        {
            for (int k = 0; k < 3; k++)
            {
                BanRay(
                    room,
                    x,
                    y,
                    angle,
                    dir,
                    NabelLineLengthPx,
                    NabelLineWidthPx,
                    3.04f + .26f * k,
                    200,
                    false,
                    k == 0 ? "Line" : "LineHit");
            }
        }

        void BanGlitch(int r)
        {
            int f = r * BanBossFN;
            BanEvent("NabelBanGlitch", Map(NabelBanBossF[f], NabelBanBossF[f + 1]), NabelBanBossF[f + 2], -1, NabelBanRoomOf(r));
        }

        void UpdateBanBoss(int r)
        {
            int b = r * BanBossN, f = r * BanBossFN, room = NabelBanRoomOf(r);

            if (NabelBanBossF[f + 9] >= 0)
            { // movement segment
                float s = NabelBanBossF[f + 9], e = NabelBanBossF[f + 10], u = Math.Min(1f, (TickIndex - s) / Math.Max(1f, e - s));

                if (NabelBanBossF[f + 11] > 0)
                {
                    u *= u;
                }

                for (int k = 0; k < 3; k++)
                {
                    NabelBanBossF[f + k] = NabelBanBossF[f + 3 + k] + (NabelBanBossF[f + 6 + k] - NabelBanBossF[f + 3 + k]) * u;
                }

                if (TickIndex >= e)
                {
                    NabelBanBossF[f + 9] = -1;
                }
            }

            int action = NabelBanBoss[b], t = TickIndex - NabelBanBoss[b + 1];

            if (action == 0)
            { // stay.act: 1000 ms poll (IMMEDIATE) for a player in this map
                if (t % MsTicks(1000) == 0 && BanPlayers(room).Length > 0)
                {
                    BanSet(r, 1); // move.act f0: sequence order, MOVE_FRONT offset 100 over f0-14, FLASH SCREEN 2000 / 120000 / 1000
                    int s0 = Rr(0, 2), s1 = (s0 + 1 + Rr(0, 1)) % 3, s2 = 3 - s0 - s1;
                    NabelBanBoss[b + 3] = s0 + 3 * s1 + 9 * s2;
                    NabelBanBoss[b + 7] = TickIndex;
                    BanMove(r, 2100, true, 100, 0, 0, false);
                }

                return;
            }

            var steps = BanStepMs[action];

            while (NabelBanBoss[b] == action
                && NabelBanBoss[b + 1] == TickIndex - t
                && NabelBanBoss[b + 6] < steps.Length
                && t >= MsTicks(steps[NabelBanBoss[b + 6]]))
            {
                int step = NabelBanBoss[b + 6]++;
                BanStep(r, action, step);
            }
        }

        int BanSequenceAt(int r, int count)
        {
            int o = NabelBanBoss[r * BanBossN + 3];
            return count == 1 ? o % 3 : count == 2 ? o / 3 % 3 : o / 9 % 3;
        }

        void BanSelect(int r)
        { // select.act f0: count + 1, teleport to the place of the next sequence
            int b = r * BanBossN;
            BanSet(r, 2);
            int count = ++NabelBanBoss[b + 2];
            int seq = count <= 3 ? BanSequenceAt(r, count) : 3;

            if (seq == 0)
            {
                NabelBanBoss[b + 5] = -1;
                BanTeleport(r, 1300, 380, 0);
            }
            else if (seq == 1)
            {
                NabelBanBoss[b + 5] = 1;
                BanTeleport(r, 400, 420, 0);
            }
            else if (seq == 2)
            {
                NabelBanBoss[b + 5] = -1;
                BanTeleport(r, 800, 400, 100);
            }
            else
            {
                BanTeleport(r, 800, 400, 100);
            }
        }

        void BanStep(int r, int action, int step)
        {
            int b = r * BanBossN, f = r * BanBossFN, room = NabelBanRoomOf(r);
            float x = NabelBanBossF[f], y = NabelBanBossF[f + 1];
            int face = NabelBanBoss[b + 5];

            if (action == 1)
            {
                if (step == 0)
                {
                    BanGlitch(r);
                }
                else
                {
                    BanSelect(r);
                }
            }
            else if (action == 2)
            {
                if (step == 0)
                {
                    BanGlitch(r);
                    return;
                }

                int count = NabelBanBoss[b + 2];

                if (count >= 4)
                {
                    NabelBanBoss[b + 2] = 0;
                    BanSet(r, 6);
                }
                else
                {
                    BanSet(r, 3 + BanSequenceAt(r, count));
                }
            }
            else if (action == 3)
            { // ---- sequence_0 (9450 ms), from (1300, 380) facing left
                switch (step)
                {
                    case 0: // four GravityCircleAT (attribute 3: no warning, no damage), POS 200 / 400 / 600 / 800, z 100 / 125 / 150 / 200
                        BanGlitch(r);
                        for (int i = 0; i < 4; i++)
                        {
                            var c = Circle(
                                Map(x + 200 * (i + 1) * face, y),
                                250f * (.6f + .05f * i) * NabelPx,
                                (450 + 1300 + 100 * i) / 1000f,
                                .05f,
                                .5f,
                                0,
                                "NabelElBanGravityWarn");
                            c.Offset = new Vector2(.6f + .05f * i, i == 3 ? 200 : 100 + 25 * i);
                            BanAdd(c, room, false);
                        }
                        break;
                    case 1:
                        BanMove(r, 2150, true, 800, 0, 200, false);
                        break;                         // f17-20 MOVE_FRONT
                    case 2:
                        {                                                                  // f21 SET_DIR_REVERSE, MOVE_UP f21-32, target warning
                            NabelBanBoss[b + 5] = -face;
                            BanMove(r, 3350, true, 200, 0, 100, true);
                            NabelBanBoss[b + 9] = -1;
                            var t = BanTarget(room);

                            if (t == null)
                            {
                                break;
                            }

                            var z = BanCircle(room, PxOf(t), PyOf(t), 600, 1.55f, 100, true, "Target");
                            z.TargetId = t.Id;
                            NabelBanBoss[b + 9] = z.Id; // (1550, 775), size 600
                            break;
                        }
                    case 3:
                        BanMove(r, 3700, true, 50, 0, 20, false);
                        break;                           // f33 MOVE_SMALL
                    case 4:
                        {                                                                  // f34-35 MOVE_TO_TARGET (the warning object)
                            int id = NabelBanBoss[b + 9];
                            var z = id < 0 ? null : Zones.FirstOrDefault(q => q.Id == id);

                            if (z != null)
                            {
                                BanMove(r, 3800, false, NabelArena.Px(z.Center.x), NabelArena.Py(z.Center.y), 0, false);
                            }

                            break;
                        }
                    case 5:
                        NabelBanBoss[b + 5] = -face;
                        break;                                      // f37 SET_DIR_REVERSE
                    case 6:
                        BanMove(r, 4250, true, -100, 0, 0, true);
                        break;                           // f38-40 MOVE_BACK
                    case 7:                                                                   // f42 punch (mode 2, 1250 ms) + MOVE_BACK_PUNCH f42-43
                        BanRay(room, x, y, 0, face, 2000, 250, 1.25f, 200, true, "PunchRect");
                        BanMove(r, 5450, true, -100, 0, 0, false);
                        break;
                    case 8:
                        BanMove(r, 5550, true, 50, 0, 0, false);
                        break;                            // f44 MOVE_FRONT_PUNCH
                    case 9:
                        NabelBanBoss[b + 5] = -face;
                        BanMove(r, 6350, false, 1000, 400, 0, true);
                        break; // f46 SET_DIR_REVERSE, MOVE_SLIDE f46-48
                    case 10:
                        BanCircle(room, x + 200 * face, y, 600, 2f, 200, true, "Dome");
                        break;         // f48 energy attack (0, 2000, 600) at POS 200
                    case 11:
                        BanGlitch(r);
                        break;
                    default:
                        BanSelect(r);
                        break;
                }
            }
            else if (action == 4)
            { // ---- sequence_1 (12950 ms), from (400, 420) facing right
                switch (step)
                {
                    case 0:
                        {                                                                  // six GravityCoreAT (3, 600, 11, 0, 0)
                            BanGlitch(r);
                            float[] dx = { -100, -200, -300, -300, -200, -100 }, dy = { -350, -300, -250, 50, 100, 150 };

                            for (int i = 0; i < 6; i++)
                            {
                                BanCoreLine(room, x + dx[i] * face, y + dy[i], 0, face);
                            }

                            break;
                        }
                    case 1:
                        BanRay(room, 0, y, Rr(-1, 1), 1, 2000, 125, 1.4f, 200, false, "DashRect");
                        break; // f25 (4, 1400, 125, 1, rr(-1,1), 0): SET_DIR_RIGHT -> MAP 0
                    case 2:
                    case 4:                                                            // f39 / f41: teleport (1500, 400), red dash from the right per player
                        BanTeleport(r, 1500, 400, 0);
                        BanGlitch(r);
                        foreach (var p in BanPlayers(room))
                        {
                            BanRay(room, 1500, PyOf(p) + Rr(-10, 10), Rr(2, 3), -1, 2000, 125, 1.4f, 200, false, "DashRect");
                        }

                        break;
                    case 3:
                    case 5:                                                            // f40 / f42: teleport (0, 400) facing right, violet dash from the left
                        BanTeleport(r, 0, 400, 0);
                        NabelBanBoss[b + 5] = 1;
                        BanGlitch(r);
                        foreach (var p in BanPlayers(room, step == 5))
                        {
                            BanRay(room, 0, PyOf(p) + Rr(-10, 10), Rr(2, 3), 1, 2000, 125, 1.4f, 200, true, "DashRect");
                        }

                        if (step == 5)
                        {
                            BanTeleport(r, 700, 447, 0);                                      // f42 TELEPORT MAP 700 447
                        }

                        break;
                    case 6:
                        NabelBanBoss[b + 5] = 1;
                        BanMove(r, 8850, false, 300, 447, 0, true);
                        break;     // f43-48 MOVE_SLIDE
                    case 7:
                        NabelBanBoss[b + 5] = 1;
                        BanRay(room, x, y, 0, 1, 2000, 250, 1.2f, 200, true, "PunchRect");
                        break; // f50 SET_DIR_RIGHT, punch (2, 1200)
                    case 8:
                        BanMove(r, 10100, true, -100, 0, 0, true);
                        break;                          // MOVE_BACK_0 f52
                    case 9:
                        BanMove(r, 10150, true, 100, 0, 0, false);
                        break;                          // MOVE_FRONT_0 f52-53
                    case 10:
                        BanRay(room, x + 150 * face, y, 0, face, 2000, 250, 1.2f, 200, true, "PunchRect");
                        BanMove(r, 11450, true, -50, 0, 0, true);
                        break; // f55 punch at POS 150, MOVE_BACK_1
                    case 11:
                        BanMove(r, 11600, true, 200, 0, 0, false);
                        break;                         // f57 MOVE_FRONT_1
                    case 12:
                        BanGlitch(r);
                        break;
                    default:
                        BanSelect(r);
                        break;
                }
            }
            else if (action == 5)
            { // ---- sequence_2 (10100 ms), from (800, 400, z 100)
                if (step == 0)
                {                                                               // six cores at POS 0 -350, FIX DIRECTION right / left
                    BanGlitch(r);

                    foreach (int a in new[] { -60, -40, -20 })
                    {
                        BanCoreLine(room, x, y - 350, a, 1);
                        BanCoreLine(room, x, y - 350, a, -1);
                    }
                }
                else if (step <= 7)
                {                                                         // SPEAR_TRIGGER every 1000 ms: angle -= 25, one spear
                    NabelBanBoss[b + 8] -= 25;
                    double a = NabelBanBoss[b + 8] * Math.PI / 180;
                    bool parry = Rr(0, 1) == 1;
                    var t = BanTarget(room);

                    if (t == null)
                    {
                        return;            // spear warning.act: GET TARGET RANDOM 1
                    }

                    var z = BanCircle(
                        room,
                        PxOf(t),
                        PyOf(t),
                        300,
                        2.64f,
                        200,
                        parry,
                        "Spear");         // warning 2520 ms, exp frame 2 (120 ms): DISTANCE < 150
                    z.Offset = Map(x + 250 * (float)Math.Cos(a), y - 250 * (float)Math.Sin(a) - 300);
                    z.Facing = 1; // CIRCLE distance 250, then TELEPORT TARGET 0 -300
                }
                else if (step == 8)
                {
                    BanGlitch(r);
                }
                else
                {
                    BanSelect(r);
                }
            }
            else if (action == 6)
            { // ---- sequenceend (10000 ms)
                if (step == 0)
                {
                    BanGlitch(r);
                }

                if (step < 30)
                {                                                               // CHECK TIME EX 100 IMMEDIATE REPEAT 30
                    int n = ++NabelBanBoss[b + 4];
                    double a = n * 40 * Math.PI / 180;
                    float d = 100 + n * 15;
                    var z = BanCircle(
                        room,
                        x + d * (float)Math.Cos(a),
                        y - d * .29f * (float)Math.Sin(a),
                        300,
                        2.64f,
                        200,
                        true,
                        "Spear"); // (8, 2520, 300, 1, 0, 1)
                    z.Offset = z.Center;
                    z.Facing = 2;
                }
                else if (step == 30)
                {
                    BanGlitch(r);
                }
                else
                {
                    BanSet(r, 0);
                    NabelBanBoss[b + 2] = 0;
                    NabelBanBoss[b + 5] = 1;
                    BanTeleport(r, 400, 430, 0);
                } // stay.act: TELEPORT MAP 400 430, RIGHT
            }
        }
    }
}
