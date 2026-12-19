#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-11-21 round 14: 내려치는 빛 (WATER_MAIN_2) success path -- water floors main_2, areathundermanager, deployablemark, patternbigthunder,
    //  gravity balls, electric shoots (번개 구슬); 전류 폭우 etc_52 counter hook. Source: Research/nabel-p1-20261121/p1-weather-objs-dump.txt
    //  (waterfloormaker main_2, waterfloor Pattern_Me / Deplolyable / DryLoop, areathundermanager P1..P3, deployablemark, patternbigthunder
    //  Base / Attack, gravityball Start / Set / Follow / Loop / End / Conduct, electricshoot Start / Wait / Shoot), p1-water-dump4.txt
    //  (waterpattern atk.atk GravityBall 150), ANI DELAY: gravityball Start 720 (11), Follow 60 ms frames (f38 2280, f47 2820), End 100 ms dummy
    //  (f19 1900), WaterAreaThunderStroke_06 frame 4 = 900, WaterFloor Me 11 x 200 (2200, frame 2 = 400), electricshoot Start f2 1500.
    //  Keys: electricshoot.obj lists Wait (custom 0) after Start, not Ready.act -> the OPTION KEY 106 grab in Ready.act is unreachable in the
    //  data: the electric shoots wait until etc_57 f36 ElecForceShoot; no key is needed (round 14 finding).
    //  Flow (data): manager P(random 3) frames 0 / 10 / 26 (x 1000 ms): patternbigthunder + deployablemark on tile uids P1 4 0 11 / P2 4 2 13 /
    //   P3 0 14 3. deployablemark f1 (100 ms): the 4 neighbours (x -/+ 1, y -/+ 1) -> Deplolyable (is_deployable 1, then WetLoop).
    //   patternbigthunder f300 (30 000 ms) Attack; Attack frame 4: its own tile when in WetLoop -> Pattern_Me: frame 2 (400) every WetLoop
    //   neighbour without a gravity ball -> FAIL + Conduct (the wet group carries it on); a gravity ball in Loop on a neighbour -> Conduct ball;
    //   frames 0..10 hit players on the tile; on end (2200) no FAIL -> CreateAttackBead = electricshoot (display count + 1).
    //   gravity balls: etc_50 f5 saves tile targets (0: 300 <= distance < 800, not deployable, random 6 -> farthest; 1: distance <= 300, random 6
    //   -> nearest), f10 / f9 create; etc_52 f5 / etc_54 f4 create at the boss. Start (720) -> Set (green 160, 8000 ms -> End; a player inside
    //   160 without a ball -> 800 ms casting, cancelled at distance >= 140) -> Follow (over the player; f38 the nearest tile with DISTANCE X <= 120,
    //   Y <= 40, not DryLoop, is_deployable -> parabola there + the tile DryLoop, is_deploy 1; none -> dropped) -> f47 Loop (deployed: keeps the
    //   tile dry; not deployed -> End) ; End f19 circle 600 x 0.4 (z <= 160 x 0.4) GravityBall 150.
    //  프로젝트 해석: (i) Pattern_Me / conduction damage = the rain plates' Thunder 150 (round 3 decision, NabelP1RainHit); (j) passive DISTANCE
    //   = plain map px; (k) the gravity ball's "following" counts while it is carried (Follow) or deployed on that tile (Loop).
    public partial class RaidSimulation
    {
        public const int W2Mgr = W2 + 46,
            W2MgrP = W2 + 47,
            W2Deploy = W2 + 48,
            W2Big = W2 + 49 /* 3 x (tile, start) */,
            W2Bead = W2 + 55 /* 3 x (tile, start, fail) */,
         W2Gb = W2 + 64 /* 8 x (state, tick, x, y, seat, tile) */,
            W2Tgt = W2 + 112 /* 2 */;
        public const int W2GbN = 8, W2GbW = 6, GbStart = 1, GbSet = 2, GbFollow = 3, GbLoop = 4, GbEnd = 5, GbConduct = 6;
        public const int GbStartMs = 720,
            GbSetMs = 8000,
            GbCastMs = 800,
            GbReleaseMs = 2280,
            GbLoopMs = 2820,
            GbEndHitMs = 1900,
            GbEndMs = 3900,
            GbConductMs = 2880,
         BigWaitMs = 30000,
            BigJudgeMs = 900,
            PatMeFailMs = 400,
            PatMeMs = 2200,
            BeadStartMs = 1500,
            MgrStepMs = 1000;
        public const float GbBonus = 150f;
        static readonly int[][] W2MgrTiles = { new[] { 4, 0, 11 }, new[] { 4, 2, 13 }, new[] { 0, 14, 3 } };
        static readonly int[] W2MgrFrames = { 0, 10, 26 };

        // ---- floors / manager ----
        void W2Fill()
        { // waterfloormaker Main_2: every floor Fill (WetStart -> WetLoop), uid 7 Dry
            var w = NabelP1Wx;
            int bits = (1 << 15) - 1;
            bits &= ~(1 << 7);
            w[WxRainWet] = bits;
            w[WxRainMake] = TickIndex;
            w[W2Deploy] = 0;

            for (int i = 0; i < 15; i++)
            {
                w[WxTileE0 + i] = -1;
                w[WxTileHit0 + i] = 0;
            }

            for (int k = 0; k < 3; k++)
            {
                w[W2Big + k * 2] = -1;
                w[W2Bead + k * 3] = -1;
            }

            for (int g = 0; g < W2GbN; g++)
            {
                w[W2Gb + g * W2GbW] = 0;
            }

            w[W2Tgt] = w[W2Tgt + 1] = -1;
            w[W2Mgr] = -1;
            Emit("NabelP1RainPanel", Map(NabelP1MapCenterX, NabelP1CenterY), bits, -1);
        }

        void W2Manager(int p)
        {
            var w = NabelP1Wx;
            w[W2Mgr] = TickIndex;
            w[W2MgrP] = p;
            Emit("NabelW2Manager", Boss.Position, p, -1);
        }

        void W2Clear()
        {
            var w = NabelP1Wx;
            w[W2Mgr] = -1;
            w[W2Deploy] = 0;
            w[W2Tgt] = w[W2Tgt + 1] = -1;

            for (int k = 0; k < 3; k++)
            {
                w[W2Big + k * 2] = -1;
                w[W2Bead + k * 3] = -1;
            }

            for (int g = 0; g < W2GbN; g++)
            {
                w[W2Gb + g * W2GbW] = 0;
            }

            w[W2Shots] = 0;
            w[WxRainWet] = 0;

            for (int i = 0; i < 15; i++)
            {
                w[WxTileE0 + i] = -1; // etc_57 f115 / etc_58: floors 109128491 destroyed
            }
        }

        public bool W2TileDeployable(int i) => (NabelP1Wx[W2Deploy] & (1 << i)) != 0;

        void UpdateW2Gimmick()
        {
            var w = NabelP1Wx;

            if (w.Length < WxLen)
            {
                return;
            }

            if (w[W2Mgr] >= 0)
            {
                int ms = WMs(w[W2Mgr]);
                var tiles = W2MgrTiles[Math.Max(0, Math.Min(2, w[W2MgrP]))];

                for (int k = 0; k < 3; k++)
                {
                    if (TickIndex == w[W2Mgr] + MsTicksI(W2MgrFrames[k] * MgrStepMs))
                    {
                        w[W2Big + k * 2] = tiles[k];
                        w[W2Big + k * 2 + 1] = TickIndex;
                        Emit("NabelW2BigThunder", Map(RainTilePx(tiles[k]).x, RainTilePx(tiles[k]).y), tiles[k], -1);
                    }

                    if (w[W2Big + k * 2] >= 0 && TickIndex == w[W2Big + k * 2 + 1] + MsTicksI(100))
                    {
                        W2Deployable(w[W2Big + k * 2]);
                    }
                }  // deployablemark f1
                if (ms > 50 * MgrStepMs)
                {
                    w[W2Mgr] = -1;
                }
            }

            for (int k = 0; k < 3; k++)
            {
                int t = w[W2Big + k * 2];

                if (t < 0)
                {
                    continue;
                }

                int at = w[W2Big + k * 2 + 1] + MsTicksI(BigWaitMs + BigJudgeMs);

                if (TickIndex == at)
                {
                    if (RainTileConductive(t))
                    {
                        W2PatternMe(k, t);
                    }
                    else
                    {
                        Emit("NabelW2BigDry", Map(RainTilePx(t).x, RainTilePx(t).y), t, -1);
                    }
                }

                if (TickIndex > at + MsTicksI(900))
                {
                    w[W2Big + k * 2] = -1;
                }
            }

            for (int k = 0; k < 3; k++)
            {
                int o = W2Bead + k * 3;

                if (w[o] < 0 || w[o + 2] >= 0)
                {
                    continue; // Pattern_Me frame 2: FAIL check, then the bead on end
                }

                if (TickIndex == w[o + 1] + MsTicksI(PatMeFailMs))
                {
                    int fail = 0;
                    int t = w[o], x0 = t % RainCols, y0 = t / RainCols;

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x0 + (d == 0 ? -1 : d == 1 ? 1 : 0), ny = y0 + (d == 2 ? -1 : d == 3 ? 1 : 0);

                        if (nx < 0 || nx >= RainCols || ny < 0 || ny >= RainRows)
                        {
                            continue;
                        }

                        int j = nx + ny * RainCols;
                        int ball = W2BallOnTile(j);

                        if (ball >= 0 && w[W2Gb + ball * W2GbW] == GbLoop)
                        {
                            W2BallState(ball, GbConduct);
                            continue;
                        }  // ConductBall
                        if (RainTileWet(j) && w[WxRainMake] >= 0 && TickIndex >= w[WxRainMake] + MsTicksI(RainTileStartMs) && ball < 0)
                        {
                            fail = 1;

                            if (w[WxTileE0 + j] < w[o + 1])
                            {
                                Electrify(j, TickIndex);
                            }
                        }
                    }

                    if (fail != 0)
                    {
                        w[o + 2] = 1;
                        W2SpreadFrom(w[o + 1]);
                        Emit("NabelW2Fail", Map(RainTilePx(t).x, RainTilePx(t).y), t, -1);
                    }
                }

                if (TickIndex == w[o + 1] + MsTicksI(PatMeMs) && w[o + 2] < 0)
                {
                    w[o + 2] = 0;
                    w[o + 1] = TickIndex;
                    w[W2Shots]++;
                    Emit("NabelW2Bead", Map(RainTilePx(w[o]).x, RainTilePx(w[o]).y), w[W2Shots], -1);
                }
            } // CreateAttackBead
            UpdateW2Balls();
        }

        void W2Deployable(int t)
        {
            var w = NabelP1Wx;
            int x0 = t % RainCols, y0 = t / RainCols; // Deplolyable: is_deployable 1 + SetWet (WetLoop)
            for (int d = 0; d < 4; d++)
            {
                int nx = x0 + (d == 0 ? -1 : d == 1 ? 1 : 0), ny = y0 + (d == 2 ? -1 : d == 3 ? 1 : 0);

                if (nx < 0 || nx >= RainCols || ny < 0 || ny >= RainRows)
                {
                    continue;
                }

                int j = nx + ny * RainCols;
                w[W2Deploy] |= 1 << j;
                w[WxRainWet] |= 1 << j;
            }

            Emit("NabelW2Deploy", Map(RainTilePx(t).x, RainTilePx(t).y), w[W2Deploy], -1);
        }

        void W2PatternMe(int k, int t)
        {
            var w = NabelP1Wx;
            int o = W2Bead + k * 3;
            w[o] = t;
            w[o + 1] = TickIndex;
            w[o + 2] = -1;
            Electrify(t, TickIndex);
            Emit("NabelW2PatternMe", Map(RainTilePx(t).x, RainTilePx(t).y), t, -1);
        } // frames 0..10 hit (rain plate rule, 프로젝트 해석 i)
        void W2SpreadFrom(int start)
        { // Conduct frame 0 passes on at once through the WetLoop group (as the rain weather)
            var w = NabelP1Wx;
            bool grew = true;

            while (grew)
            {
                grew = false;

                for (int i = 0; i < 15; i++)
                {
                    if (w[WxTileE0 + i] < start)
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

                        if (w[WxTileE0 + j] >= start || !RainTileConductive(j) || W2BallOnTile(j) >= 0)
                        {
                            continue;
                        }

                        Electrify(j, TickIndex);
                        grew = true;
                    }
                }
            }
        }

        void W2BeadsShot()
        {
            var w = NabelP1Wx;

            for (int k = 0; k < 3; k++)
            {
                w[W2Bead + k * 3] = -1;
            }

            Emit("NabelW2BeadShot", Boss.Position, w[W2Shots], -1);
            w[W2Shots] = 0;
        }

        public bool NabelW2BeadAt(int k, out Vector2 px, out int startTick)
        {
            var w = NabelP1Wx;
            px = default;
            startTick = -1;

            if (w.Length < WxLen)
            {
                return false;
            }

            int o = W2Bead + k * 3;

            if (w[o] < 0 || w[o + 2] != 0)
            {
                return false;
            }

            px = RainTilePx(w[o]);
            startTick = w[o + 1];
            return true;
        }

        public bool NabelW2BigAt(int k, out Vector2 px, out int startTick)
        {
            var w = NabelP1Wx;
            px = default;
            startTick = -1;

            if (w.Length < WxLen)
            {
                return false;
            }

            int t = w[W2Big + k * 2];

            if (t < 0)
            {
                return false;
            }

            px = RainTilePx(t);
            startTick = w[W2Big + k * 2 + 1];
            return true;
        }

        // ---- gravity balls 109129284 ----
        void W2SaveBallTargets()
        { // etc_50 f5 SAVE TARGET OBJECT 0 / 1 (프로젝트 해석 j: plain px distance)
            var w = NabelP1Wx;
            w[W2Tgt] = W2PickTile(300, 800, true);
            w[W2Tgt + 1] = W2PickTile(0, 300, false);
        }

        int W2PickTile(float dMin, float dMax, bool far)
        {
            var w = NabelP1Wx;
            Span6 c = default;
            int n = 0;

            for (int i = 0; i < 15; i++)
            {
                if (W2TileDeployable(i))
                {
                    continue;
                }

                var p = RainTilePx(i);
                float dx = p.x - BossPx, dy = p.y - BossPy, d = (float)Math.Sqrt(dx * dx + dy * dy);

                if (far ? (d < dMin || d >= dMax) : d > dMax)
                {
                    continue;
                }

                c.Push(i, ref n);
            }

            if (n == 0)
            {
                return -1;
            }

            // GET TARGET RANDOM 6 (all when <= 6), then GET TARGET 1 DISTANCE HIGH / LOW
            int keep = Math.Min(6, n);

            for (int k = 0; k < keep; k++)
            {
                int j = k + (int)(NextRandom() % (uint)(n - k));
                c.Swap(k, j);
            }

            int best = -1;
            float bd = far ? -1f : float.MaxValue;

            for (int k = 0; k < keep; k++)
            {
                int i = c.Get(k);
                var p = RainTilePx(i);
                float dx = p.x - BossPx, dy = p.y - BossPy, d = dx * dx + dy * dy;

                if (far ? d > bd : d < bd)
                {
                    bd = d;
                    best = i;
                }
            }

            return best;
        }

        struct Span6
        {
            int a0, a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12, a13, a14;

            public int Get(int k) => k == 0
                ? a0
                : k == 1
                    ? a1
                    : k == 2
                        ? a2
                        : k == 3
                            ? a3
                            : k == 4
                                ? a4
                                : k == 5
                                    ? a5
                                    : k == 6
                                        ? a6
                                        : k == 7
                                            ? a7
                                            : k == 8
                                                ? a8
                                                : k == 9 ? a9 : k == 10 ? a10 : k == 11 ? a11 : k == 12 ? a12 : k == 13 ? a13 : a14;

            void Set(int k, int v)
            {
                switch (k)
                {
                    case 0:
                        a0 = v;
                        break;
                    case 1:
                        a1 = v;
                        break;
                    case 2:
                        a2 = v;
                        break;
                    case 3:
                        a3 = v;
                        break;
                    case 4:
                        a4 = v;
                        break;
                    case 5:
                        a5 = v;
                        break;
                    case 6:
                        a6 = v;
                        break;
                    case 7:
                        a7 = v;
                        break;
                    case 8:
                        a8 = v;
                        break;
                    case 9:
                        a9 = v;
                        break;
                    case 10:
                        a10 = v;
                        break;
                    case 11:
                        a11 = v;
                        break;
                    case 12:
                        a12 = v;
                        break;
                    case 13:
                        a13 = v;
                        break;
                    default:
                        a14 = v;
                        break;
                }
            }

            public void Push(int v, ref int n)
            {
                Set(n, v);
                n++;
            }

            public void Swap(int i, int j)
            {
                int t = Get(i);
                Set(i, Get(j));
                Set(j, t);
            }
        }

        void W2BallAtTarget(int k)
        {
            var w = NabelP1Wx;
            int t = w[W2Tgt + k];

            if (t < 0)
            {
                return;
            }

            var p = RainTilePx(t);
            W2BallCreate(p.x, p.y, 0);
        }

        void W2BallCreate(float x, float y, int uid)
        {
            var w = NabelP1Wx;
            int g = -1;

            for (int i = 0; i < W2GbN; i++)
            {
                if (w[W2Gb + i * W2GbW] == 0)
                {
                    g = i;
                    break;
                }
            }

            if (g < 0)
            {
                WSkip(W2Unbuilt, "NabelW2Unbuilt", 29284);
                return;
            }

            int o = W2Gb + g * W2GbW;
            w[o] = GbStart;
            w[o + 1] = TickIndex;
            w[o + 2] = (int)Math.Round(x);
            w[o + 3] = (int)Math.Round(y);
            w[o + 4] = uid == 100 ? -100 : -1;
            w[o + 5] = -1;
            Emit("NabelW2Ball", Map(x, y), g, -1);
        }

        void W2BallState(int g, int st)
        {
            var w = NabelP1Wx;
            int o = W2Gb + g * W2GbW;
            w[o] = st;
            w[o + 1] = TickIndex;
            Emit("NabelW2BallState", Map(w[o + 2], w[o + 3]), st, -1);
        }

        void W2BallUid100End()
        {
            var w = NabelP1Wx;

            for (int g = 0; g < W2GbN; g++)
            {
                int o = W2Gb + g * W2GbW;

                if (w[o + 4] == -100 && w[o] == GbSet)
                {
                    W2BallState(g, GbEnd);
                }
            }
        }

        int W2BallOnTile(int t)
        {
            var w = NabelP1Wx;

            for (int g = 0; g < W2GbN; g++)
            {
                int o = W2Gb + g * W2GbW;

                if (w[o + 5] == t && w[o] == GbLoop)
                {
                    return g;
                }
            }

            return -1;
        }

        public bool NabelW2BallAt(int g, out Vector2 px, out int state, out int stateTick, out int seat)
        {
            var w = NabelP1Wx;
            px = default;
            state = 0;
            stateTick = -1;
            seat = -1;

            if (w.Length < WxLen)
            {
                return false;
            }

            int o = W2Gb + g * W2GbW;

            if (w[o] == 0)
            {
                return false;
            }

            state = w[o];
            stateTick = w[o + 1];
            seat = w[o + 4];
            px = new Vector2(w[o + 2], w[o + 3]);
            return true;
        }

        bool W2Carrying(int seat)
        {
            var w = NabelP1Wx;

            for (int g = 0; g < W2GbN; g++)
            {
                int o = W2Gb + g * W2GbW;

                if ((w[o] == GbFollow || w[o] == GbSet) && w[o + 4] == seat && seat >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        void UpdateW2Balls()
        {
            var w = NabelP1Wx;

            for (int g = 0; g < W2GbN; g++)
            {
                int o = W2Gb + g * W2GbW, st = w[o];

                if (st == 0)
                {
                    continue;
                }

                int ms = WMs(w[o + 1]);

                switch (st)
                {
                    case GbStart:
                        if (ms >= GbStartMs)
                        {
                            W2BallState(g, GbSet);
                            w[o + 4] = w[o + 4] == -100 ? -100 : -1;
                            w[o + 5] = -1;
                        }
                        break;
                    case GbSet:
                        {
                            if (ms >= GbSetMs)
                            {
                                W2BallState(g, GbEnd);
                                break;
                            }

                            // CHECK TIME EX 60: checked every tick here (60 ms is 3.6 ticks)
                            int seat = w[o + 4] >= 0 ? w[o + 4] : -1;

                            if (seat < 0)
                            { // WaitState: a player in circle 160 without a ball -> casting 800
                                for (int i = 0; i < Players.Count; i++)
                                {
                                    var p = Players[i];

                                    if (!SmAlive(p) || p.Id < 0 || p.Id > 3 || W2Carrying(p.Id))
                                    {
                                        continue;
                                    }

                                    if (SmCircleD(p, w[o + 2], w[o + 3]) > 80)
                                    {
                                        continue;
                                    }

                                    w[o + 4] = p.Id;
                                    w[o + 5] = TickIndex;
                                    Emit("NabelW2BallCast", Map(w[o + 2], w[o + 3]), g, p.Id);
                                    break;
                                }
                            }
                            else
                            {
                                var p = P1PlayerById(seat);
                                float dx = p == null
                                    ? 999
                                    : NabelArena.Px(p.Position.x) - w[o + 2],
                                    dy = p == null ? 999 : NabelArena.Py(p.Position.y) - w[o + 3];

                                if (p == null || !SmAlive(p) || Math.Sqrt(dx * dx + dy * dy) >= 140)
                                {
                                    w[o + 4] = -1;
                                    w[o + 5] = -1;
                                    break;
                                }           // CastingState: DISTANCE >= 140 -> cancel
                                if (TickIndex >= w[o + 5] + MsTicksI(GbCastMs))
                                {
                                    W2BallState(g, GbFollow);
                                    w[o + 4] = seat;
                                    w[o + 5] = -1;
                                }
                            }

                            break;
                        }
                    case GbFollow:
                        {
                            var p = P1PlayerById(w[o + 4]);

                            if (p != null && ms < GbReleaseMs)
                            {
                                w[o + 2] = (int)Math.Round(NabelArena.Px(p.Position.x));
                                w[o + 3] = (int)Math.Round(NabelArena.Py(p.Position.y));
                            }

                            if (ms >= GbReleaseMs && w[o + 5] < 0)
                            { // f38 Release: nearest deployable, not DryLoop tile within X 120 / Y 40 -> parabola + PanelDisable
                                int best = -1;
                                float bd = float.MaxValue;

                                for (int i = 0; i < 15; i++)
                                {
                                    if (!W2TileDeployable(i) || !RainTileWet(i))
                                    {
                                        continue;
                                    }

                                    var c = RainTilePx(i);
                                    float dx = Math.Abs(c.x - w[o + 2]), dy = Math.Abs(c.y - w[o + 3]);

                                    if (dx > 120 || dy > 40)
                                    {
                                        continue;
                                    }

                                    float d = dx * dx + dy * dy;

                                    if (d < bd)
                                    {
                                        bd = d;
                                        best = i;
                                    }
                                }

                                if (best >= 0)
                                {
                                    var c = RainTilePx(best);
                                    w[o + 2] = (int)Math.Round(c.x);
                                    w[o + 3] = (int)Math.Round(c.y);
                                    w[o + 5] = best;
                                    w[WxRainWet] &= ~(1 << best);
                                    Emit("NabelW2Deployed", Map(c.x, c.y), best, w[o + 4]);
                                }
                                else
                                {
                                    w[o + 5] = -2;
                                }
                            }

                            if (ms >= GbLoopMs)
                            {
                                int t = w[o + 5];
                                W2BallState(g, t >= 0 ? GbLoop : GbEnd);
                                w[o + 5] = t >= 0 ? t : -1;
                            }

                            break;
                        }
                    case GbLoop:
                        if (w[o + 5] >= 0)
                        {
                            w[WxRainWet] &= ~(1 << w[o + 5]);
                        }

                        break; // Loop f0 ToDry (the tile stays dry while the ball sits on it)
                    case GbEnd:
                        if (TickIndex == w[o + 1] + MsTicksI(GbEndHitMs))
                        {
                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (!SmAlive(p) || p.JumpHeight * ProtoSlashRules.HeightPx > 160 * .4f)
                                {
                                    continue;
                                }

                                if (SmCircleD(p, w[o + 2], w[o + 3]) <= 120)
                                {
                                    SmHit(p, GbBonus, NabelW2Tag, false, 0);
                                }
                            }
                        } // f19 circle 600 x 0.4, z <= 160 x 0.4, GravityBall 150
                        if (ms >= GbEndMs)
                        {
                            w[o] = 0;
                        }

                        break;
                    case GbConduct:
                        if (ms >= GbConductMs)
                        {
                            if (w[o + 5] >= 0)
                            {
                                int t = w[o + 5];
                                w[o + 5] = -1;
                            }

                            w[o] = 0;
                        }
                        break;
                }
            }
        }

        // ---- etc_51 / etc_56 counter (사용자 2026-11-21, 프로젝트 해석: only the Berserker / Muse X basic attack = SkillId.Basic is a basic attack) ----
        // ON DAMAGE BY CHARACTER BASIC ATTACK WITHOUT ACTIVE STATUS, frames 16..18 (etc_51) / 21..23 (etc_56) -> Counter -> etc_52 (WATER_MAIN_2 4 /
        //  SET CUSTOM ACTION 52); the screen circles go to Destroy (etc_51 ScreenDestroy custom 4 / etc_56 LineForceEnd).
        public void NabelW2BossHitBy(AttackZone zone)
        {
            var w = NabelP1Wx;

            if (zone == null || !zone.FromPlayer || zone.Skill != (int)SkillId.Basic || w.Length < WxLen)
            {
                return;
            }

            int act = w[W2Act];

            if (act != WE51 && act != WE56)
            {
                return;
            }

            int ms = WActMs(W2Act, TickIndex);
            int[] f = act == WE51 ? F51 : F56;
            int a = act == WE51 ? 16 : 21;

            if (ms < f[a] || ms >= f[a + 3])
            {
                return;
            }

            Emit("NabelW2CounterHit", Boss.Position, act, -1);
            w[W2Sc] = -1;
            W2LinesEnd();
            W2Set(WE52);
        }
    }
}
