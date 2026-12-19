#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL rebuild, stage 3: the pattern objects of the main patterns (BakalObj kinds 22..; the slot layout and the hit test
    //  are BakalObjects.cs). Every timing / range / bonus below is from the dumps (Research/bakal-patterns-20261130/dump/p1-objects-full.txt,
    //  p2-objects-full.txt, cache.pkl bakal_summonsoldier/*) unless marked.
    //  Readings (marked): [DISTANCE] n = trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) < = n (the stage-2 targetmeteor reading); a summoned soldier's HP
    //   is the project's flat room-mob HP RoomMobHp (memory room-mob-tuning: mobs die to 1-2 skills; the source is HP MAX x380 of the revision
    //   table); its walk is the project's boss walk 4.2 u/s ([move speed] 450 = Bakal's); its AI picks attack 0 / 1 / 2 by the .ai coin flips
    //   (the .ai's skill 5 does not exist -> that branch is read as attack 2); soldier hits use DragonEngineBonus(.atk bonus) like Bakal's.
    public static class BakalMainRules3
    {
        public const int Soldier = 22,
            Soul = 23,
            SoldierMaker = 24,
            SoulMaker = 25,
            SwordSelect = 26,
            Colosseum1 = 27,
            SmallMeteor = 28,
            ShowerWide = 29,
            MeteorFollow = 30,
         MapEmblem = 31,
            UserEmblem = 32,
            EmblemBarrier = 33,
            MapPortal = 34,
            Bead = 35,
            BeadMark = 36,
            BeadPrison = 37,
            BigFireball = 38,
            FireballTarget = 39,
            FlyingSoul = 40,
         SuperMeteor = 41,
            BottomEmblem = 42,
            Colosseum2 = 43,
            ColStarter = 44,
            PumpChecker = 45,
            GrabTimer = 46,
            WcmDummy = 47,
            Reflect = 48;

        public static bool Hittable(int k) => k == Soldier || k == BeadPrison || k == BigFireball || k == PumpChecker || k == WcmDummy;

        public static Vector2 Half(int k) => k == Soldier
            ? new Vector2(.45f, .35f)
            : k == BeadPrison
                ? new Vector2(.6f, .4f)
                : k == BigFireball ? new Vector2(1.2f, .6f) : k == PumpChecker ? new Vector2(.9f, .5f) : new Vector2(.5f, .35f);
        // ANI boxes (x y z w d h)
        public static readonly short[] MiniMeteor =
        {
            -106,
            -15,
            0,
            211,
            30,
            220,
            -67,
            -25,
            0,
            141,
            50,
            242
        };               // MiniMeteor_34 f1-f2 (280-400 ms of Exp)
        public static readonly short[] SoldierA1 =
        {
            18,
            -15,
            -8,
            171,
            30,
            152
        },
            SoldierA2 = { 54, -15, -8, 132, 30, 123 };    // bakal_summonsoldier attack_1 f3 850 / attack_2 f3 830
        public static readonly short[] SwordStart =
        {
            -233,
            -30,
            0,
            468,
            60,
            134,
            -181,
            -60,
            0,
            360,
            120,
            160,
            -103,
            -80,
            0,
            215,
            160,
            184
        }; // summonsoulmaker Start f1 200
        public static readonly short[] SelectStart =
        {
            -95,
            -15,
            0,
            192,
            30,
            164
        };                                    // pattern2_trigger Start f1 200
        public const int SoulLootMs = 1000, SoulRange = 80, SoulStartMs = 800;
    }

    public partial class RaidSimulation
    {
        static int BkDist(Vector2 a, Vector2 b)
        {
            double dx = a.x - b.x, dy = Math.Truncate((a.y - b.y) / .29);
            return (int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy));
        }

        Vector2 BkObjPx(int b) => new Vector2(
            BakalObj[b + BakalObjRules.OX] / (float)BakalObjRules.Fx,
            BakalObj[b + BakalObjRules.OY] / (float)BakalObjRules.Fx);

        void BkObjSetPx(int b, Vector2 q)
        {
            BakalObj[b + BakalObjRules.OX] = (int)Math.Round(q.x * BakalObjRules.Fx);
            BakalObj[b + BakalObjRules.OY] = (int)Math.Round(q.y * BakalObjRules.Fx);
        }

        PlayerState BkNearestInRoom(int room, Vector2 px, int exceptId = -1)
        {
            PlayerState best = null;
            int bd = int.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp <= 0 || q.Departed || q.RoomId != room || q.Id == exceptId)
                {
                    continue;
                }

                int d = BkDist(BakalPx(q.Position), px);

                if (d < bd)
                {
                    bd = d;
                    best = q;
                }
            }

            return best;
        }

        PlayerState BkRandomInRoom(int room)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.RoomId == room)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.RoomId == room)
                {
                    if (k == 0)
                    {
                        return q;
                    }

                    k--;
                }
            }

            return null;
        }

        // small meteors: 109105650 smallmeteoshower (v1) / 109105658 smallmeteoshower2 (v2: Exp f1 creates 109105659 FireBottomSmall, ARG bottom_time)
        int BmSmallMeteor(int room, float px, float py, int variant, int bottomMs)
        {
            px = Mathf.Clamp(px, -BakalObjRules.RoomHalfXPx, BakalObjRules.RoomHalfXPx);
            py = Mathf.Clamp(py, -BakalObjRules.RoomHalfYPx, BakalObjRules.RoomHalfYPx);
            return BakalObjSpawn(BakalMainRules3.SmallMeteor, room, px, py, 0, 1, variant, bottomMs);
        }

        int BmSmallMeteorAtMapRandom(int room, int variant, int bottomMs)
        {
            int ph = Boss.Phase == 2 ? 2 : 1;
            return BmSmallMeteor(
                room,
                BkLr(150, 1200) - BakalObjRules.OriginX(ph),
                BkLr(250, 380) - BakalObjRules.OriginY(ph),
                variant,
                bottomMs);
        }
        int BmSoldierHp => Math.Max(1, (int)Math.Round(RoomMobHp));

        // the stage-2 switch hands every kind it does not know to this (false = unknown -> destroyed)
        bool UpdateBakalMainObject(int s, int b, int k, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct], room = o[b + BakalObjRules.ORoom];

            switch (k)
            {
                case BakalMainRules3.SmallMeteor:
                    // Base: warning 250 x 100 (v1) / 200 x 100 (v2) 1200 + 200, frame 1 (1200 ms) -> Exp: f1-f2 (280-400) boxes bonus 100, FRAME 21 DESTROY (1560)
                    if (act == 0)
                    {
                        if (age >= 1200)
                        {
                            BakalObjAct(b, 1);

                            if (o[b + BakalObjRules.OP0] == 2 && o[b + BakalObjRules.OP1] > 0)
                            {
                                BakalObjSpawn(
                                    BakalObjRules.FireSmall,
                                    room,
                                    BkPx(b, BakalObjRules.OX),
                                    BkPx(b, BakalObjRules.OY),
                                    0,
                                    1,
                                    o[b + BakalObjRules.OP1]);
                            }
                        }

                        return true;
                    }
                    if (e >= 280 && e < 400)
                    {
                        BakalObjHitBoxes(b, BakalMainRules3.MiniMeteor, 0, 100);
                    }

                    if (e >= 1560)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules3.ShowerWide:
                    // smallmeteoshower2_wide Base (2000 + 80): CHECK TIME 500 -> 109105658 at MAP random (150..1200, 250..380), ARG 60000; then Loop (nothing)
                    if (act == 0)
                    {
                        if (age > o[b + BakalObjRules.ONext] + 500 && age < 2080)
                        {
                            o[b + BakalObjRules.ONext] += 500;
                            BmSmallMeteorAtMapRandom(room, 2, 60000);
                        }

                        if (age >= 2080)
                        {
                            BakalObjAct(b, 1);
                        }
                    }
                    return true;
                case BakalMainRules3.MeteorFollow:
                    {
                        // smallmeteoshower2_target 109105660 (follows a player) / smallmeteoshower2_meteo 109105667 (follows the big fireball, OP2 = 1):
                        //  Base 800 -> Loop: warning circle 190 3000 + 200 following, CHECK TIME 3000 -> 109105658 at the target (ARG bottom_time = OP0), again;
                        //  the target dead / Bakal gone -> End (720)
                        bool ball = o[b + BakalObjRules.OP2] == 1;
                        Vector2 at;
                        bool gone = false;

                        if (ball)
                        {
                            int fb = o[b + BakalObjRules.OOwner];

                            if (fb < 0 || o[fb * BakalObjRules.Stride] != BakalMainRules3.BigFireball)
                            {
                                gone = true;
                            }
                            else
                            {
                                at = BkObjPx(fb * BakalObjRules.Stride);
                                BkObjSetPx(b, at);
                            }
                        }
                        else
                        {
                            var p = BkPlayer(o[b + BakalObjRules.OOwner]);

                            if (p == null || p.Hp <= 0 || p.Departed)
                            {
                                gone = true;
                            }
                            else
                            {
                                BkObjSetPx(b, BakalPx(p.Position));
                                o[b + BakalObjRules.ORoom] = p.RoomId;
                            }
                        }

                        if (act == 2)
                        {
                            if (e >= 720)
                            {
                                BakalObjKill(b);
                            }

                            return true;
                        }

                        if (gone || !BakalBossInMap || age > o[b + BakalObjRules.OP1])
                        {
                            BakalObjAct(b, 2);
                            return true;
                        }

                        if (act == 0)
                        {
                            if (age >= 800)
                            {
                                BakalObjAct(b, 1);
                                o[b + BakalObjRules.ONext] = ball ? 5000 : 3000;
                            }

                            return true;
                        }

                        if (e > o[b + BakalObjRules.ONext])
                        {
                            o[b + BakalObjRules.ONext] += 3000;
                            BmSmallMeteor(
                                o[b + BakalObjRules.ORoom],
                                BkPx(b, BakalObjRules.OX),
                                BkPx(b, BakalObjRules.OY),
                                2,
                                o[b + BakalObjRules.OP0]);
                        }

                        return true;
                    }
                case BakalMainRules3.Soldier:
                    UpdateBakalSoldier(s, b, age, e);
                    return true;
                case BakalMainRules3.Soul:
                    UpdateBakalSoul(s, b, age, e);
                    return true;
                case BakalMainRules3.SoldierMaker:
                    {
                        // summonsoldiermaker (v1: FRAME SET 0 2 4 6 8 10 of Base 250 ms frames = 6 soldiers) / summonsoldiermaker2 (v2: frames 0 4 8 10 = 4);
                        //  soldiers at PARENT +-400 / +-100; Base frame 12 (3000) -> Loop (12000 + 15 x 200): small meteors 109105650 at loop frames 1 3 .. 15
                        //  (+-600 / +-200 around the maker) and frames 1 5 10 15 on a random player of the room; End when no soldier and no soul is left
                        int v = o[b + BakalObjRules.OP0];

                        if (act == 0)
                        {
                            int[] at = v == 2 ? new[] { 0, 1000, 2000, 2500 } : new[] { 0, 500, 1000, 1500, 2000, 2500 };

                            for (int i = 0; i < at.Length; i++)
                            {
                                if ((o[b + BakalObjRules.OCount] & (1 << i)) == 0 && age >= at[i])
                                {
                                    o[b + BakalObjRules.OCount] |= 1 << i;
                                    float sx = BkPx(
                                        b,
                                        BakalObjRules.OX) + BkLr(-400, 400),
                                        sy = BkPx(b, BakalObjRules.OY) + BkLr(-100, 100);
                                    sx = Mathf.Clamp(sx, -BakalObjRules.RoomHalfXPx + 30, BakalObjRules.RoomHalfXPx - 30);
                                    sy = Mathf.Clamp(sy, -BakalObjRules.RoomHalfYPx + 5, BakalObjRules.RoomHalfYPx - 5);
                                    int m = BakalObjSpawn(
                                        BakalMainRules3.Soldier,
                                        room,
                                        sx,
                                        sy,
                                        0,
                                        BkLr(0, 2) == 0 ? -1 : 1,
                                        BmSoldierHp,
                                        0,
                                        0,
                                        0,
                                        0);

                                    if (m >= 0)
                                    {
                                        Emit("BakalSoldier", BakalObjWorld(m), room, -1);
                                    }
                                }
                            }

                            if (age >= 3000)
                            {
                                BakalObjAct(b, 1);
                            }

                            return true;
                        }

                        if (act == 1)
                        {
                            float lt = e % 15000f, lp = (e - 1000f / 60f) % 15000f;

                            if (lp < 0)
                            {
                                lp += 15000f;
                            }

                            for (int f = 1; f <= 15; f++)
                            {
                                float t = 12000 + 200 * (f - 1);
                                bool cross = lt >= t && (lp < t || lp > lt);

                                if (!cross)
                                {
                                    continue;
                                }

                                if ((f & 1) == 1)
                                {
                                    BmSmallMeteor(
                                        room,
                                        BkPx(b, BakalObjRules.OX) + BkLr(-600, 600),
                                        BkPx(b, BakalObjRules.OY) + BkLr(-200, 200),
                                        1,
                                        0);
                                }

                                if (f == 1 || f == 5 || f == 10 || f == 15)
                                {
                                    var p = BkRandomInRoom(room);

                                    if (p != null)
                                    {
                                        var q = BakalPx(p.Position);
                                        BmSmallMeteor(room, q.x, q.y, 1, 0);
                                    }
                                }
                            }

                            bool anySoldier = false, anySoul = false;

                            for (int i = 0; i < BakalObjRules.Cap; i++)
                            {
                                int bb = i * BakalObjRules.Stride;

                                if (o[bb + BakalObjRules.ORoom] != room)
                                {
                                    continue;
                                }

                                if (o[bb] == BakalMainRules3.Soldier)
                                {
                                    anySoldier = true;
                                }
                                else if (o[bb] == BakalMainRules3.Soul)
                                {
                                    anySoul = true;
                                }
                            }

                            if (!anySoldier && !anySoul || !BakalBossInMap)
                            {
                                BakalObjAct(b, 2);
                            }

                            return true;
                        }

                        if (e >= 80)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules3.SoulMaker:
                    {
                        // summonsoulmaker 109105652: Base f2 (160) warning circle 500 1000, f3 (1160) -> Start: f1 (200) boxes bonus 150, f2 (240) -> Loop:
                        //  createTimer + 2000 -> soul at +-240 / +-60 (max_summon_count 7), CHECK TIME 1250 -> 109105650 at MAP random, 5000 -> on a random
                        //  player of the room; all 7 made and none of them left -> End (FRAME 6 DESTROY)
                        if (act == 0)
                        {
                            if (age >= 1160)
                            {
                                BakalObjAct(b, 1);
                            }

                            return true;
                        }

                        if (act == 1)
                        {
                            if (e >= 200 && e < 280)
                            {
                                BakalObjHitBoxes(b, BakalMainRules3.SwordStart, 0, 150);
                            }

                            if (e >= 240)
                            {
                                BakalObjAct(b, 2);
                                o[b + BakalObjRules.ONext] = 2000;
                                o[b + BakalObjRules.ONext2] = 1250;
                                o[b + BakalObjRules.OSpare] = 5000;
                            }

                            return true;
                        }

                        if (act == 2)
                        {
                            if (e > o[b + BakalObjRules.ONext] && o[b + BakalObjRules.OCount] < 7)
                            {
                                o[b + BakalObjRules.ONext] = (int)e + 2000;
                                o[b + BakalObjRules.OCount]++;
                                int sl = BakalObjSpawn(
                                    BakalMainRules3.Soul,
                                    room,
                                    BkPx(b, BakalObjRules.OX) + BkLr(-240, 240),
                                    BkPx(b, BakalObjRules.OY) + BkLr(-60, 60),
                                    0,
                                    1);

                                if (sl >= 0)
                                {
                                    BakalObj[sl * BakalObjRules.Stride + BakalObjRules.OP3] = s + 1;
                                }
                            }

                            if (e > o[b + BakalObjRules.ONext2])
                            {
                                o[b + BakalObjRules.ONext2] += 1250;
                                BmSmallMeteorAtMapRandom(room, 1, 0);
                            }

                            if (e > o[b + BakalObjRules.OSpare])
                            {
                                o[b + BakalObjRules.OSpare] += 5000;
                                var p = BkRandomInRoom(room);

                                if (p != null)
                                {
                                    var q = BakalPx(p.Position);
                                    BmSmallMeteor(room, q.x, q.y, 1, 0);
                                }
                            }

                            bool mine = false;

                            for (int i = 0; i < BakalObjRules.Cap; i++)
                            {
                                int bb = i * BakalObjRules.Stride;

                                if (o[bb] == BakalMainRules3.Soul && o[bb + BakalObjRules.OP3] == s + 1)
                                {
                                    mine = true;
                                }
                            }

                            if (!BakalBossInMap || o[b + BakalObjRules.OCount] >= 7 && !mine)
                            {
                                BakalObjAct(b, 3);
                            }

                            return true;
                        }

                        if (e >= 360)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules3.FlyingSoul:
                    // summonsoldiersoul 109105649: flies to Bakal (visual), destroyed at its End
                    {
                        var t = BakalPx(Boss.Position);
                        var q = BkObjPx(b);
                        var d = t - q;
                        float len = d.magnitude;

                        if (len > 1f)
                        {
                            BkObjSetPx(b, q + d * (Math.Min(len, 900f / 60f) / len));
                        }

                        if (age >= 1300 || len < 20)
                        {
                            BakalObjKill(b);
                        }
                    }
                    return true;
                case BakalMainRules3.MapPortal:
                    UpdateBakalPortal(b, age, e);
                    return true;
                case BakalMainRules3.Reflect:
                    // bigfireball_reflect 109105661 on a player (APPEND-type hit at creation, bonus 50; its HitEffect_00 frame 10 -> DESTROY)
                    if (age < 20)
                    {
                        var p = BkPlayer(o[b + BakalObjRules.OOwner]);

                        if (p != null && p.Hp > 0 && (o[b + BakalObjRules.OHits] & 1) == 0)
                        {
                            o[b + BakalObjRules.OHits] |= 1;
                            BmHitPlayer(p, 50, "BakalReflect", 9000 + k);
                        }
                    }
                    if (age >= 500)
                    {
                        BakalObjKill(b);
                    }

                    return true;
            }

            return Boss.Phase == 2 ? UpdateBakalMainObjectP2(s, b, k, age, e) : UpdateBakalMainObjectP1(s, b, k, age, e);
        }

        // a targeted hit with an .atk damage bonus (APPEND HIT / object hits without boxes)
        void BmHitPlayer(PlayerState p, float bonus, string tag, int src)
        {
            if (p == null || p.Hp <= 0)
            {
                return;
            }

            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, DragonEngineBonus(bonus) * BakalSoloHazardScale(src), tag);
            z.TargetId = p.Id;
            z.SourceAction = src;
            AddEnemy(z, 0, ref end);
            z.RoomId = p.RoomId;
            Emit("BakalHit", p.Position, src, p.Id);
        }

        // ---- summoned soldier 109014484 (bakal_summonsoldier.mob / .ai / .atk; header readings) ----
        void UpdateBakalSoldier(int s, int b, float age, float e)
        {
            var o = BakalObj;
            int room = o[b + BakalObjRules.ORoom], act = o[b + BakalObjRules.OAct];

            if (!BakalBossInMap)
            {
                BakalObjKill(b);
                return;
            }

            int v2 = o[b + BakalObjRules.OP2]; // 2026-12-01 stage 4: 0 = phase-1 soldier, 1 / 2 = FeverTime bakal_summonsoldier_2phase normal / special (BakalMainsP2Rooms.cs)
            if (act == 9)
            { // Last (die.ani 4 x 120): FRAME 3 (360) soul 109105648 at its feet (phase 1) / Last_Special f3 DamageSoul 109107294 (special) / nothing (normal), DESTROY
                if (e >= 360)
                {
                    if (v2 == 0)
                    {
                        BakalObjSpawn(BakalMainRules3.Soul, room, BkPx(b, BakalObjRules.OX), BkPx(b, BakalObjRules.OY), 0, 1);
                    }
                    else if (v2 == 2)
                    {
                        BakalObjSpawn(BakalMainRules4.FvSoul, room, BkPx(b, BakalObjRules.OX), BkPx(b, BakalObjRules.OY), 0, 1);
                    }

                    BakalObjKill(b);
                }

                return;
            }

            if (act == 8)
            { // 2phase Etc_InComing_1 (meteor drop-in, f2 1300) -> InComing_1_2 (1250); init cooltime 2500 after it
                if (e >= 2550)
                {
                    BakalObjAct(b, 0);
                    o[b + BakalObjRules.OSpare] = TickIndex + BakalMsTicks(2500);
                }

                return;
            }

            var me = BkObjPx(b);

            if (act == 1 || act == 2 || act == 3)
            { // attack_0 1830 (move 100 px f2..f3, no box) / attack_1 1330 (f3 850 box 150) / attack_2 1280 (f3 830 box 200)
                int dir = o[b + BakalObjRules.ODir];

                if (act == 1 && e >= 900 && e < 1000)
                {
                    me.x += dir * 100f / 6f;
                    me.x = Mathf.Clamp(me.x, -BakalObjRules.RoomHalfXPx, BakalObjRules.RoomHalfXPx);
                    BkObjSetPx(b, me);
                }

                if (act == 2 && e >= 850 && e < 880)
                {
                    BakalObjHitBoxes(b, BakalMainRules3.SoldierA1, 0, 150);
                }

                if (act == 3 && e >= 830 && e < 860)
                {
                    BakalObjHitBoxes(b, BakalMainRules3.SoldierA2, 0, 200);
                }

                if (e >= (act == 1 ? 1830 : act == 2 ? 1330 : 1280))
                {
                    BakalObjAct(b, 0);
                }

                return;
            }

            var t = BkNearestInRoom(room, me);

            if (t == null)
            {
                return;
            }

            var q = BakalPx(t.Position);
            o[b + BakalObjRules.ODir] = q.x >= me.x ? 1 : -1;
            int fdir = o[b + BakalObjRules.ODir];
            float dx = (q.x - me.x) * fdir, dy = q.y - me.y;
            bool inArea = dx <= 150 && dx >= -80 && dy >= -50 && dy <= 50; // 'is target in attack area()' 150 80 50 50
            if (inArea)
            {
                if (TickIndex < o[b + BakalObjRules.OSpare])
                {
                    return; // cooltime 5000 (bakal_summonsoldier.mob)
                }

                int r = (int)(NextRandom() % 4u);
                int a = r == 0 ? 1 : r == 1 ? 2 : 3;

                if (v2 != 0)
                {
                    a = (r & 1) == 0 ? 1 : 3; /* 2phase .ai: slot 0 or 2 (50 / 50), slot 1 never */
                }

                o[b + BakalObjRules.OP1] = a;
                BakalObjAct(b, a);
                o[b + BakalObjRules.OSpare] = TickIndex + BakalMsTicks(5000);
                return;
            }

            // walk (header reading): toward the target's side 100 px ([keep range distance with target] 100)
            var goal = new Vector2(q.x - fdir * 100, q.y);
            var d = goal - me;
            float len = d.magnitude;

            if (len < 2f)
            {
                return;
            }

            float step = BakalAiRules.WalkSpeed * BakalAiRules.PxX / 60f;
            BkObjSetPx(b, me + d * (Math.Min(len, step) / len));
        }

        // ---- soul 109105648 (bakal_summonsoldier/passiveobject/soul): Start (FRAME 16 = 800) -> Loop: a player within 80 px starts a personal
        //  casting of o:destroy_time 1000 ms (<7::Bakal_SoulLooting>); nobody within 80 -> cancelled; complete -> End (FRAME 2: Pattern1_SoulCount
        //  -1; FRAME 22 DESTROY). Lock (MP1_2_2) / End_Fail (MP1_4: flies to Bakal, no count). OOwner = the looting player.
        void UpdateBakalSoul(int s, int b, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct], room = o[b + BakalObjRules.ORoom];

            if (act == 0)
            {
                if (age >= BakalMainRules3.SoulStartMs)
                {
                    BakalObjAct(b, 1);
                    o[b + BakalObjRules.OOwner] = -1;
                }

                return;
            }

            if (act == 1)
            {
                var me = BkObjPx(b);
                var cur = BkPlayer(o[b + BakalObjRules.OOwner]);
                bool curIn = cur != null
                    && cur.Hp > 0
                    && !cur.Departed
                    && cur.RoomId == room
                    && BkDist(BakalPx(cur.Position), me) <= BakalMainRules3.SoulRange;

                if (cur != null && !curIn)
                {
                    // T2: nobody within 80 -> T1 ON again (cancel); another player within 80 keeps the casting running (the cast is the soul's own)
                    var other = BkNearestInRoom(room, me);

                    if (other == null || BkDist(BakalPx(other.Position), me) > BakalMainRules3.SoulRange)
                    {
                        BmPCastEnd(cur);
                        o[b + BakalObjRules.OOwner] = -1;
                        cur = null;
                    }
                }

                if (cur == null)
                {
                    var p = BkNearestInRoom(room, me);

                    if (p != null && BkDist(BakalPx(p.Position), me) <= BakalMainRules3.SoulRange)
                    {
                        o[b + BakalObjRules.OOwner] = p.Id;
                        o[b + BakalObjRules.ONext] = TickIndex + BakalMsTicks(BakalMainRules3.SoulLootMs);
                        BmPCast(p, BakalMainRules3.SoulLootMs, 23);
                    }
                }
                else if (TickIndex >= o[b + BakalObjRules.ONext])
                {
                    BmPCastEnd(cur);
                    BakalObjAct(b, 3);
                    Emit("BakalSoulLooted", BakalObjWorld(s), room, cur.Id);
                }

                return;
            }

            if (act == 2)
            {
                return; // Lock
            }

            if (act == 3)
            {
                if ((o[b + BakalObjRules.OCount] & 1) == 0 && e >= 120)
                {
                    o[b + BakalObjRules.OCount] |= 1;

                    if (BkM(BakalMainRules.MActive) == 9 && Boss.Phase != 2)
                    {
                        BmSet(BakalMainRules2.BmS0, Bm(BakalMainRules2.BmS0) - 1);
                    }
                }

                if (e >= 1100)
                {
                    BakalObjKill(b);
                }

                return;
            }

            if (act == 4)
            {
                if (e >= 1100)
                {
                    BakalObjKill(b);
                }

                return;
            }
        }

        // ---- diagonal map portals (mapportal_*.obj, [warp object] int data 1 100 dx dy x y 0 1000): Start (FRAME 10) -> Loop; a player within
        //  100 px (reading of the 2nd int) is moved to map (dx, dy) at (x, y) (the dungeon map px of that room); End (FRAME 5 DESTROY).
        //  OP0 = destination room, OP1 / OP2 = destination room-local px, OP3 = per-player re-entry tick guard (1000 = the last int, reading: ms).
        void UpdateBakalPortal(int b, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct];

            if (act == 0)
            {
                if (age >= 500)
                {
                    BakalObjAct(b, 1);
                }

                return;
            }

            if (act == 2)
            {
                if (e >= 300)
                {
                    BakalObjKill(b);
                }

                return;
            }

            var me = BkObjPx(b);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp <= 0 || p.Departed || p.RoomId != o[b + BakalObjRules.ORoom])
                {
                    continue;
                }

                if (TickIndex - p.RoomChangedTick < BakalMsTicks(1000))
                {
                    continue;
                }

                if (BkDist(BakalPx(p.Position), me) > 100)
                {
                    continue;
                }

                BmMoveMap(p, o[b + BakalObjRules.OP0], o[b + BakalObjRules.OP1], o[b + BakalObjRules.OP2], 0);
                Emit("BakalPortal", p.Position, o[b + BakalObjRules.OP0], p.Id);
            }
        }

        // a portal in room `room` at dungeon-map px (mx, my) to room `to` at (tx, ty) (PROJECT RULE: positions outside the project room box
        //  are clamped into it, the original maps are wider than the Dawn room)
        void BmPortal(int room, int mx, int my, int to, int tx, int ty)
        {
            int ph = Boss.Phase == 2 ? 2 : 1;
            int ox = BakalObjRules.OriginX(ph), oy = BakalObjRules.OriginY(ph);
            float x = Mathf.Clamp(
                mx - ox,
                -BakalObjRules.RoomHalfXPx + 40,
                BakalObjRules.RoomHalfXPx - 40),
                y = Mathf.Clamp(my - oy, -BakalObjRules.RoomHalfYPx + 10, BakalObjRules.RoomHalfYPx - 10);
            float dx = Mathf.Clamp(
                tx - ox,
                -BakalObjRules.RoomHalfXPx + 40,
                BakalObjRules.RoomHalfXPx - 40),
                dy = Mathf.Clamp(ty - oy, -BakalObjRules.RoomHalfYPx + 10, BakalObjRules.RoomHalfYPx - 10);
            // a little in from the destination portal so the arrival does not re-enter it at once
            dx += dx > 0 ? -130 : 130;
            BakalObjSpawn(BakalMainRules3.MapPortal, room, x, y, 0, 1, to, (int)dx, (int)dy);
        }

        void BmPortalsEnd()
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules3.MapPortal && BakalObj[b + BakalObjRules.OAct] != 2)
                {
                    BakalObjAct(b, 2);
                }
            }
        }
    }
}
