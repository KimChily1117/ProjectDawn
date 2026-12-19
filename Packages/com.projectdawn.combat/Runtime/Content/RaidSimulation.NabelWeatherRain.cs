#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 3 (user: 비 단계 효과·얼음 좀비는 영상 기준으로 지금 만들고, 영상 해석 부분은 표시).
    //  Source data: Research/nabel-p1-20261121/p1-weather-objs-dump.txt (waterpattern/*), p1-thunder-dump.txt, p1-attack-dump.txt (attack_0),
    //  p1-core-dump.txt (ridablesnowman), atk.atk. Reference video: y5wM7MB6TSA (Nabel phase 1 about 25:00 - 34:30; rain caption
    //  "물이 있는 발판에 번개를 떨어뜨리면 나머지 모든 물 발판에 번개가 흐릅니다").
    //
    // RAIN (weather 0)
    //  waterfloormaker (etc_44 f10; base: teleport MAP -130, 240): 5 x 3 waterfloor tiles at maker + (265 + 270 x + 118 y, 90 + 100 y)
    //   = map (135 + 270 x + 118 y, 330 + 100 y). etc_44 f21 PickPanel -> Pick -> Make: frame 0 pattern by c:current_lv
    //   (LV_1 rs(0,1,2) / LV_2 rs(3,4,5) / LV_3 rs(6,7,8) over the lv_n_m arrays), frame 1 (100 ms) creates / changes the tiles:
    //   wet -> WetStart (1800 ms) -> WetLoop (etc action 2, the conductive state), dry -> DryStart -> DryLoop.
    //   ChangeRainLv (proc) -> maker custom 1 = Pick again (new pattern of the new level).
    //  attack_0 (GiveThunder, every 12 s from attack_1; 13 x 120 ms): frame 0 random_target = getRandomExceptAliveMemberSeatIndex(last, last2),
    //   random_target_2 = (... except random_target, last, last2); frame 1 / frame 2 a thunder.obj (type 0) FOLLOWING each target.
    //  thunder Warning (30 x 500 ms): yellow SIMPLE WARNING circle 300 (+ 250), follows the target; frame 10 (5000 ms) stops following
    //   (teleport to the target's floor point); frame 12 (6000 ms) Attack = WaterAreaThunderStroke_06 (frame 4 at 280 ms):
    //   wet tiles in WetLoop with DISTANCE X <= 160, DISTANCE Y <= 60 -> GET TARGET 4 DISTANCE LOW -> ConductCheck: a tile whose point
    //   area holds the thunder -> Me; Me / Conduct (11 x 200 ms): FRAME SET 0..10 -> every ENEMY inside the tile's point area
    //   (lt -190, rt 77, rb 187, lb -82, half height 180) with ZPOS <= 70, once per target ([IS LAST ATTACKSUCCESS] 0) -> APPEND HIT;
    //   Me frame 2 (400 ms) passes it to the 4 neighbours in WetLoop (Conduct), Conduct frame 0 passes it on at once.
    //  PROJECT INTERPRETATIONS (video-based, not readable from data -- user decision 2026-11-21):
    //   * damage source: waterfloor.obj has no attack info and the hit also makes hitactionobj (109128506); the plates hit with the
    //     thunder's own attack info "Thunder" ([damage bonus new] 150, down, push 150, lift 100, lightning 3000 ms -- status not built).
    //   * target self-hit: the stroke ANI has no attack box; the thunder also hits whoever stands inside its 300 warning circle at
    //     stroke frame 4 (distance metric 0.29, d <= 150) -- the video shows the marked player being struck.
    //   * the point area's half height 180 is taken in the 0.29 depth metric (180 x 0.29 = 52 px, half the 100 px row pitch).
    //   * restrictarea (6 objects at the left / right ends of the grid): role unknown -> not built.
    //
    // ICE ZOMBIE (snow, weather 1)
    //  Data (ridablesnowman.mob / proc.act): o:dead_time 10000; INIT_HP: the time already used = dead_time - hp% x dead_time (death after
    //   dead_time x current HP ratio); CheckTimeForFriendCheckInit 2500 -> FriendCheck every 40 ms: another player within DISTANCE 80,
    //   not riding, standing (getState 0) -> help (+1, the helper is pushed 500, FriendCheck off, back on 200 ms later); help_count_max 2
    //   -> Release + escape HP loss max(-hp + 1 % max, -max x damage_percent / 100) and 2000 ms invincibility; TimeCheck -> KillPlayer;
    //   WeatherCheck every 2000 ms: weather is not snow -> Release.
    //  PROJECT INTERPRETATIONS (the NABEL SNOWMAN APPENDAGE is engine code): each snow hit adds [custom damage] [nabel snow] 25 to a
    //   gauge of [HP] 100; at 100 the player becomes the zombie; [INVINSIBLE TIME] 1000 = no gauge gain within 1 s of the last gain;
    //   [RECOVER TIME] 5000 = the gauge empties 5 s after the last gain; while a zombie the player cannot act (held as stunned).
    //   The helper's push (SUPER DAMAGE 500) is not reproduced.
    //  Bleed (snow atk.atk [bleeding] 100 % 3000 ms) and lightning / burn statuses: hook here when the element / status system lands --
    //   NabelP1SnowHitPlayer (snow), NabelP1RainHit (lightning), RaidSimulation.NabelWeatherAi UpdateNabelP1Heat (burn).
    public partial class RaidSimulation
    {
        public const int WxRainMake = 34,
            WxRainWet = 35,
            WxRainOn = 36,
            WxLastT1 = 37,
            WxLastT2 = 38,
            WxThunder0 = 39 /* 2 x (target, start, x, y) */,
         WxTileE0 = 47 /* 15 electrified-from ticks */,
            WxTileHit0 = 62 /* 15 hit bit sets */,
            WxZomb0 = 77 /* 4 x (gauge, lastGain, zombieTick, helps, nextHelp) */;
        public const int RainCols = 5,
            RainRows = 3,
            RainTileStartMs = 1800,
            RainMakeFrameMs = 100,
            ThunderFollowMs = 5000,
            ThunderStrikeMs = 6000,
            ThunderJudgeMs = 280,
         TileMeMs = 2200,
            TileFrameMs = 200,
            TileMeSpreadMs = 400,
            Attack0Ms = 1560;
        public const float NabelP1ThunderBonus = 150f;
        public const string NabelP1RainTag = "NabelP1Rain", NabelP1ThunderTag = "NabelP1Thunder";
        static readonly int[][] RainPatterns ={
   new[]{0,0,1,0,0,1,1,1,1,1,0,0,1,0,0},new[]{1,0,1,0,1,1,0,1,0,1,1,0,1,0,1},new[]{1,1,1,1,1,0,0,1,0,0,0,0,1,0,0},
   new[]{0,0,1,1,1,0,1,1,1,0,1,1,1,0,0},new[]{1,1,1,0,1,1,0,1,0,1,1,0,1,1,1},new[]{1,1,1,0,0,1,1,1,0,0,1,1,1,0,0},
   new[]{1,1,1,1,1,0,1,1,1,0,1,1,1,1,1},new[]{1,1,1,1,1,1,1,1,1,1,1,0,1,0,1},new[]{1,1,1,1,1,1,1,0,1,1,1,1,1,1,1}};

        public static Vector2 RainTilePx(int i)
        {
            int x = i % RainCols, y = i / RainCols;
            return new Vector2(135 + 270 * x + 118 * y, 330 + 100 * y);
        }

        // waterfloor point area: quad (-190, -180) (77, -180) (187, 180) (-82, 180), depth in the 0.29 metric (interpretation)
        public static bool InRainTile(int i, float px, float py)
        {
            var c = RainTilePx(i);
            float dx = px - c.x, dy = (py - c.y) / .29f;

            if (dy < -180 || dy > 180)
            {
                return false;
            }

            float t = (dy + 180) / 360f, left = -190 + (-82 + 190) * t, right = 77 + (187 - 77) * t;
            return dx >= left && dx <= right;
        }

        public bool RainTileWet(int i) => (NabelP1Wx[WxRainWet] & (1 << i)) != 0;

        public bool RainTileConductive(int i) => RainTileWet(i) && NabelP1Wx[WxRainMake] >= 0 && TickIndex >= NabelP1Wx[WxRainMake] + MsTicksI(RainTileStartMs)
         && !(NabelP1Wx[WxTileE0 + i] >= 0 && TickIndex < NabelP1Wx[WxTileE0 + i] + MsTicksI(TileMeMs));

        // etc_44 f21 PickPanel / ChangeRainLv -> Pick -> Make (frame 1 = 100 ms later the tiles take the pattern)
        void NabelP1RainPick()
        {
            var w = NabelP1Wx;
            int lv = Math.Max(1, Math.Min(3, w[WxLv]));
            var pat = RainPatterns[(lv - 1) * 3 + (int)(NextRandom() % 3)];
            int bits = 0;

            for (int i = 0; i < 15; i++)
            {
                if (pat[i] != 0)
                {
                    bits |= 1 << i;
                }
            }

            w[WxRainWet] = bits;
            w[WxRainMake] = TickIndex + MsTicksI(RainMakeFrameMs);

            for (int i = 0; i < 15; i++)
            {
                w[WxTileE0 + i] = -1;
                w[WxTileHit0 + i] = 0;
            }

            Emit("NabelP1RainPanel", Map(NabelP1MapCenterX, NabelP1CenterY), bits, -1);
        }

        void NabelP1RainErase()
        {
            var w = NabelP1Wx;
            w[WxRainOn] = 0;
            w[WxRainWet] = 0;
            w[WxRainMake] = -1;

            for (int t = 0; t < 2; t++)
            {
                w[WxThunder0 + t * 4] = -1;
            }

            for (int i = 0; i < 15; i++)
            {
                w[WxTileE0 + i] = -1;
            }
        }

        // attack_0
        void BeginNabelP1Thunder()
        {
            var w = NabelP1Wx;
            int t1 = RandomAliveSeatExcept(w[WxLastT1], w[WxLastT2], -1), t2 = RandomAliveSeatExcept(t1, w[WxLastT1], w[WxLastT2]);
            w[WxLastT1] = t1;
            w[WxLastT2] = t2;
            Boss.PatternName = "만들어진 신 나벨 · 번개 부여";
            PlayNabelP1Body(P1BodyAttack + 0); // round 6 body
            NabelP1GiveThunder(0, t1, MsTicksI(120));
            NabelP1GiveThunder(1, t2, MsTicksI(240));
            Emit("NabelP1Attack", Boss.Position, 0, -1);
        }

        int RandomAliveSeatExcept(int a, int b, int c)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.Id != a && p.Id != b && p.Id != c)
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return -1;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.Id != a && p.Id != b && p.Id != c)
                {
                    if (k == 0)
                    {
                        return p.Id;
                    }

                    k--;
                }
            }

            return -1;
        }

        void NabelP1GiveThunder(int slot, int target, int delay)
        {
            var w = NabelP1Wx;
            int o = WxThunder0 + slot * 4;

            if (target < 0)
            {
                w[o] = -1;
                return;
            }

            for (int t = 0; t < 2; t++)
            {
                if (t != slot && w[WxThunder0 + t * 4] == target && w[WxThunder0 + t * 4 + 1] >= 0)
                {
                    w[o] = -1;
                    return;
                } // NOT HAVE FOLLOWING OBJECT 109121919
            }

            w[o] = target;
            w[o + 1] = TickIndex + delay;
            w[o + 2] = w[o + 3] = int.MinValue;
        }

        public bool NabelP1ThunderAt(int slot, float tick, out Vector2 px, out float age)
        {
            var w = NabelP1Wx;
            int o = WxThunder0 + slot * 4;
            px = default;
            age = -1;

            if (w[o] < 0 || tick < w[o + 1])
            {
                return false;
            }

            age = (tick - w[o + 1]) * FixedStep;

            if (age > ThunderStrikeMs / 1000f + 1.2f)
            {
                return false;
            }

            if (w[o + 2] != int.MinValue)
            {
                px = new Vector2(w[o + 2], w[o + 3]);
            }
            else
            {
                var p = P1PlayerById(w[o]);

                if (p == null)
                {
                    return false;
                }

                px = new Vector2(NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y));
            }

            return true;
        }

        void UpdateNabelP1Rain()
        {
            var w = NabelP1Wx;

            if (w[WxRainOn] == 0)
            {
                return;
            }

            for (int t = 0; t < 2; t++)
            {
                int o = WxThunder0 + t * 4;

                if (w[o] < 0)
                {
                    continue;
                }

                int age = TickIndex - w[o + 1];

                if (age < 0)
                {
                    continue;
                }

                var p = P1PlayerById(w[o]);

                if (age == MsTicksI(ThunderFollowMs))
                {
                    if (p != null)
                    {
                        w[o + 2] = (int)Math.Round(NabelArena.Px(p.Position.x));
                        w[o + 3] = (int)Math.Round(NabelArena.Py(p.Position.y));
                    }
                    else
                    {
                        w[o] = -1;
                    }
                }

                if (age == MsTicksI(ThunderStrikeMs + ThunderJudgeMs) && w[o + 2] != int.MinValue)
                {
                    NabelP1ThunderStrike(w[o + 2], w[o + 3]);
                }

                if (age > MsTicksI(ThunderStrikeMs + 1120))
                {
                    w[o] = -1;
                }
            }

            // electrified tiles: FRAME SET 0..10 judgements, once per target
            for (int i = 0; i < 15; i++)
            {
                int e = w[WxTileE0 + i];

                if (e < 0 || TickIndex < e || TickIndex >= e + MsTicksI(TileMeMs))
                {
                    continue;
                }

                if ((TickIndex - e) % MsTicksI(TileFrameMs) != 0)
                {
                    continue;
                }

                for (int k = 0; k < Players.Count; k++)
                {
                    var p = Players[k];

                    if (p.Id < 0 || p.Id > 3 || (w[WxTileHit0 + i] & (1 << p.Id)) != 0)
                    {
                        continue;
                    }

                    if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom || p.JumpHeight * ProtoSlashRules.HeightPx > 70)
                    {
                        continue;
                    }

                    if (!InRainTile(i, NabelArena.Px(p.Position.x), NabelArena.Py(p.Position.y)))
                    {
                        continue;
                    }

                    w[WxTileHit0 + i] |= 1 << p.Id;
                    NabelP1RainHit(p, NabelP1RainTag);
                }
            }
        }

        void NabelP1RainHit(PlayerState p, string tag)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(NabelP1ThunderBonus), tag);
            z.TargetId = p.Id;
            AddEnemy(z, 0, ref end);
            Emit(tag, p.Position, 0, p.Id);
            // status hook (lightning 3000 ms) when the element / status system lands
        }

        void NabelP1ThunderStrike(float x, float y)
        {
            var w = NabelP1Wx;

            // interpretation: whoever stands in the 300 warning circle is struck
            for (int k = 0; k < Players.Count; k++)
            {
                var p = Players[k];

                if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoom)
                {
                    continue;
                }

                float dx = NabelArena.Px(p.Position.x) - x, dy = (float)Math.Truncate((NabelArena.Py(p.Position.y) - y) / .29);

                if ((int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy)) <= 150)
                {
                    NabelP1RainHit(p, NabelP1ThunderTag);
                }
            }

            // conduction: up to 4 nearest WetLoop tiles within DISTANCE X 160 / Y 60; the ones whose area holds the thunder start Me
            Span4 near = default;
            int n = 0;

            for (int i = 0; i < 15; i++)
            {
                if (!RainTileConductive(i))
                {
                    continue;
                }

                var c = RainTilePx(i);

                if (Math.Abs(c.x - x) > 160 || Math.Abs(c.y - y) > 60)
                {
                    continue;
                }

                near.Add(i, (c.x - x) * (c.x - x) + (c.y - y) * (c.y - y), ref n);
            }

            int start = TickIndex, origins = 0;

            for (int k = 0; k < n; k++)
            {
                int i = near.Get(k);

                if (!InRainTile(i, x, y))
                {
                    continue;
                }

                Electrify(i, start);
                origins++;
            }

            if (origins == 0)
            {
                return;
            }

            // Me frame 2 (400 ms) -> neighbours, Conduct frame 0 passes on at once: the whole connected wet group at +400 ms
            int spread = start + MsTicksI(TileMeSpreadMs);
            bool grew = true;

            while (grew)
            {
                grew = false;

                for (int i = 0; i < 15; i++)
                {
                    if (w[WxTileE0 + i] < 0 || w[WxTileE0 + i] < start)
                    {
                        continue;
                    }

                    int x0 = i % RainCols, y0 = i / RainCols;

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x0 + (d == 0 ? -1 : d == 1 ? 1 : 0), ny = y0 + (d == 2 ? -1 : d == 3 ? 1 : 0);

                        if (nx < 0 || nx >= RainCols || ny < 0 || ny >= RainRows)
                        {
                            continue;
                        }

                        int j = nx + ny * RainCols;

                        if (w[WxTileE0 + j] >= start || !RainTileConductive(j))
                        {
                            continue;
                        }

                        Electrify(j, spread);
                        grew = true;
                    }
                }
            }

            Emit("NabelP1Conduct", Map(x, y), origins, -1);
        }

        PlayerState P1PlayerById(int id)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    return Players[i];
                }
            }

            return null;
        } // no lambda: the client calls NabelP1ThunderAt every drawn frame
        void Electrify(int i, int tick)
        {
            NabelP1Wx[WxTileE0 + i] = tick;
            NabelP1Wx[WxTileHit0 + i] = 0;
        }

        struct Span4
        {
            int a, b, c, d;
            float da, db, dc, dd;

            public void Add(int i, float dist, ref int n)
            { // keep the 4 nearest (GET TARGET 4 DISTANCE LOW)
                if (n < 4)
                {
                    Set(n, i, dist);
                    n++;
                    return;
                }

                int worst = 0;
                float wd = D(0);

                for (int k = 1; k < 4; k++)
                {
                    if (D(k) > wd)
                    {
                        wd = D(k);
                        worst = k;
                    }
                }

                if (dist < wd)
                {
                    Set(worst, i, dist);
                }
            }

            void Set(int k, int i, float dist)
            {
                if (k == 0)
                {
                    a = i;
                    da = dist;
                }
                else if (k == 1)
                {
                    b = i;
                    db = dist;
                }
                else if (k == 2)
                {
                    c = i;
                    dc = dist;
                }
                else
                {
                    d = i;
                    dd = dist;
                }
            }

            float D(int k) => k == 0
                ? da
                : k == 1 ? db : k == 2 ? dc : dd;

            public int Get(int k) => k == 0 ? a : k == 1 ? b : k == 2 ? c : d;
        }
        // ---- ice zombie ----
        public const int ZombDeadMs = 10000,
            ZombHelpInitMs = 2500,
            ZombHelpMs = 40,
            ZombHelpRearmMs = 200,
            ZombHelpMax = 2,
            ZombEscapeInvMs = 2000,
            ZombWeatherMs = 2000,
         SnowGaugeMax = 100,
            SnowGaugeHit = 25,
            SnowGaugeInvMs = 1000,
            SnowGaugeRecoverMs = 5000,
            ZombHelpDistance = 80;

        public int NabelP1ZombieOf(int id) => id < 0 || id > 3 ? -1 : NabelP1Wx[WxZomb0 + id * 5 + 2];

        public int NabelP1SnowGauge(int id) => id < 0 || id > 3 ? 0 : NabelP1Wx[WxZomb0 + id * 5];

        // called for every snow hit (UpdateNabelP1Snow); the bleed status would be applied here
        void NabelP1SnowHitPlayer(PlayerState p, int amount = SnowGaugeHit)
        { // round 6: amount ([custom damage] [nabel snow] n: 25 snow area, 10 tornado)
            if (p.Id < 0 || p.Id > 3)
            {
                return;
            }

            var w = NabelP1Wx;
            int o = WxZomb0 + p.Id * 5;

            if (w[o + 2] >= 0)
            {
                return;
            }

            if (w[o + 1] > 0 && TickIndex < w[o + 1] + MsTicksI(SnowGaugeInvMs))
            {
                return;
            }

            w[o] += amount;
            w[o + 1] = TickIndex;

            if (w[o] >= SnowGaugeMax)
            {
                w[o] = 0;
                w[o + 2] = TickIndex;
                w[o + 3] = 0;
                w[o + 4] = TickIndex + MsTicksI(ZombHelpInitMs);
                Emit("NabelP1Zombie", p.Position, (int)Math.Round(100 * p.Hp / Math.Max(1f, p.MaxHp)), p.Id);
            }
        }

        void UpdateNabelP1Zombies()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < Players.Count; k++)
            {
                var p = Players[k];

                if (p.Id < 0 || p.Id > 3)
                {
                    continue;
                }

                int o = WxZomb0 + p.Id * 5;

                if (w[o + 2] < 0)
                {
                    if (w[o] > 0 && TickIndex >= w[o + 1] + MsTicksI(SnowGaugeRecoverMs))
                    {
                        w[o] = 0;
                    }

                    continue;
                }

                if (p.Hp <= 0 || p.Departed)
                {
                    w[o + 2] = -1;
                    continue;
                }

                int mount = w[o + 2];
                p.StunTime = Mathf.Max(p.StunTime, FixedStep * 2); // interpretation: the zombie cannot act
                                                                   // death time: dead_time x HP ratio at the mount (stored once in the helps slot's high part)
                int remain = NabelP1ZombieRemainTicks(p, o);

                if (TickIndex >= mount + remain)
                {
                    w[o + 2] = -1;
                    w[o + 3] = 0;
                    p.Hp = 0;
                    Emit("NabelP1ZombieDead", p.Position, 0, p.Id);
                    continue;
                }

                if (w[WxWeather] != NabelWeatherSnow && (TickIndex - mount) % MsTicksI(ZombWeatherMs) == 0 && TickIndex > mount)
                {
                    NabelP1ZombieRelease(p, o, false);
                    continue;
                }

                if (TickIndex < w[o + 4])
                {
                    continue;
                }

                w[o + 4] = TickIndex + MsTicksI(ZombHelpMs);

                for (int j = 0; j < Players.Count; j++)
                {
                    var h = Players[j];

                    if (h == p || h.Hp <= 0 || h.Departed || h.RoomId != p.RoomId || h.JumpHeight > 0 || h.StunTime > 0)
                    {
                        continue;
                    }

                    if (h.Id >= 0 && h.Id <= 3 && w[WxZomb0 + h.Id * 5 + 2] >= 0)
                    {
                        continue;
                    }

                    float dx = NabelArena.Px(h.Position.x) - NabelArena.Px(p.Position.x),
                        dy = (float)Math.Truncate((NabelArena.Py(h.Position.y) - NabelArena.Py(p.Position.y)) / .29);

                    if ((int)Math.Truncate(Math.Sqrt(dx * dx + dy * dy)) > ZombHelpDistance)
                    {
                        continue;
                    }

                    w[o + 3] = (w[o + 3] & ~0xff) | ((w[o + 3] & 0xff) + 1);
                    w[o + 4] = TickIndex + MsTicksI(ZombHelpRearmMs);
                    Emit("NabelP1ZombieHelp", p.Position, w[o + 3] & 0xff, h.Id);

                    if ((w[o + 3] & 0xff) >= ZombHelpMax)
                    {
                        NabelP1ZombieRelease(p, o, true);
                    }

                    break;
                }
            }
        }

        // INIT_HP: time used = dead_time - hp% x dead_time -> remaining = dead_time x hp% (the HP ratio is kept in the helps slot, bits 8+)
        int NabelP1ZombieRemainTicks(PlayerState p, int o)
        {
            var w = NabelP1Wx;

            if ((w[o + 3] >> 8) == 0)
            {
                int pct = Math.Max(1, (int)Math.Round(1000f * p.Hp / Math.Max(1f, p.MaxHp)));
                w[o + 3] |= pct << 8;
            }

            return MsTicksI(ZombDeadMs * ((w[o + 3] >> 8)) / 1000);
        }

        void NabelP1ZombieRelease(PlayerState p, int o, bool helped)
        {
            var w = NabelP1Wx;
            int mount = w[o + 2];
            int remain = NabelP1ZombieRemainTicks(p, o);
            int used = MsTicksI(ZombDeadMs) - remain;
            w[o + 2] = -1;
            w[o + 3] = 0;
            p.StunTime = 0;

            if (helped)
            {
                float dp = Mathf.Min(100f, 100f * (TickIndex - mount + used) / Math.Max(1, MsTicksI(ZombDeadMs)));
                float loss = Mathf.Min(p.Hp - p.MaxHp * .01f, p.MaxHp * dp / 100f);

                if (loss > 0)
                {
                    p.Hp -= loss; // ESCAPE_HP via IMPROVE RESTORE
                }

                p.Invulnerable = Mathf.Max(p.Invulnerable, ZombEscapeInvMs / 1000f);
            }

            Emit("NabelP1ZombieFree", p.Position, helped ? 1 : 0, p.Id);
        }
    }
}
