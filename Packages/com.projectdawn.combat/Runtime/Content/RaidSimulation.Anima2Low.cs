#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // v212 (2026-11-19): Anima phase 2's first three low groups, server simulation only (the client draws them from the state below).
    //   low 0 = attack 0 Cube_Relive (_0 -> _1 -> _2, attack_0), low 1 = attack 3 Cube_Line (_0 -> _1, attack_1),
    //   low 2 = attack 5 Cube_Survive (_0 -> _1, attack_2). v213: the other four low groups (attack 7 / 15 / 18 / 24) are built in
    //   RaidSimulation.Anima2LowB.cs on this framework (its header lists their contract); this file only gained the hooks (A2OnSetB / A2PassB /
    //   A2UpdateB / A2LenB), REVERSE ACCEL / PARABOLA moves and [IGNORE MOVABLE POS] for objects.
    // Specs: Research/anima-p2-20261119/P2-LOW-A0-CUBE-RELIVE-SPEC.md, P2-LOW-A3-CUBE-LINE-SPEC.md, P2-LOW-A5-CUBE-SURVIVE-SPEC.md (all numbers
    //   below are their tables) + ANIMA-P2-SPEC.md 2-4 (no low action touches a PROC trigger: the group only has to end -> idle -> the next
    //   * ENGINE-Q7-EXPR: rr / randomRange both ends included (the specs' "upper end excluded" CR / CL / CS13 readings are void), rs =
    //     randomSelect uniform, distanceEllipse sqrt(dx^2 + (dy / 0.29)^2) float without truncation, a non-looping ANI's end -> state 0 = idle
    //     (CR1 / CS14), clamp.
    //   * ENGINE-Q7-MOVE: [NEXT BEHAVIOR] n runs at the move's end update (TIME: elapsed >= T; FRAME: frame > b) on the mover itself (CR6 / CL3
    //     / CS5); not when [STOP MOVE UNABLE POS] ends it early; TURNING (CS4): bend point P from [TURNING OFFSET] (PARENT = self + value, x
    //     sign = own facing), x / z through P at T/2 (2u - u^2 then u^2), y at 2T/3; IS IN POINT AREA (CS3): points relative to the executor,
    //     x mirrored when it faces left, y = trunc(0.29 y), foot point even-odd test; SET SPEED Z + = up (CS9: -38 = 38 px/s down).
    //   * ENGINE-Q7-HIT: IS LAST ATTACKSUCCESS 0 filters nobody for APPEND-HIT-only objects (CR11: the ring hits again on every firing);
    //     [DESTROY WHEN ACTION CHANGE] objects go when the boss's action ends (CL10); SET TOP PARENT passives without it survive an action
    //     change; passives update every tick.
    //   * ENGINE-Q6-GEOM 4: after an action change ON SET ACTION runs at once, the action's other triggers ([FRAME], [CHECK TIME]) from the
    //     next update; an object update runs its move first, then its triggers. [CHECK TIME] N = elapsed > N, [CHECK TIME EX] N = >= N,
    //     base = first evaluation, base += N on a fire; [IMMEDIATE] fires at the first evaluation; [REPEAT] counts every fire.
    //   * NOTES: [DISTANCE] / IS IN SIMPLE WARNING CIRCLE AREA = trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)) between foot points, height ignored;
    //     IS IN RECT AREA with [TARGET POS] (rotation = -atan2(refY - y, x - refX), rect x in [0, w], y in [-h/2, h/2] from the reference point
    //     = position + PARENT OFFSET with x mirrored for a left-facing object); INTERPOLATION MOVE TARGET (UNIFORM linear, ACCEL 2u - u^2, per
    //     axis truncated, USE MY DIRECTION BASE flips OFFSET x when facing left, a second move while the action's record runs is ignored).
    // Source data read here (not in the specs): neutralize.act [CHECK TIME] 100 -> WHICH PASSIVE IS INDEX {109129117/118/119, 071..116, ...}
    //   -> DESTROY (every 100 ms while Neutralize.ani plays, until f6 = 1080 ms -> etc 19) and kick.act [CHECK TIME] 100 -> the same kind of
    //   list -> DESTROY: every object of these three groups is on both lists, so a neutralize / the kick removes them ~117 ms later (the
    //   group specs' CR12 / CL11 "objects stay" readings did not see these lists).
    // User decisions (2026-11-19): Cube_Survive hide = IMPROVED INVINCIBLE treated as invincibility (ENGINE-Q7-HIT 1: the engine's damage path
    //   does not show it -- UNCONFIRMED, user decision): exactly one player inside a landed big cube's polygon -> invincible 150 ms, renewed
    //   every 100 ms; two or more -> SUPER DAMAGE push (the v61 kind-2 reading: shoved to 140 + 34 px from the cube centre, away from it) and the
    //   cube's invincibility is removed. seatIndex is not used by these groups. No 12-player data: the only player-count branch is
    //   Cube_Survive_0 f15's own (>= 2 / 1 / 0 living players).
    // Readings that are NOT engine-confirmed (each the most direct reading of the data, marked):
    //   * [arg] n of a passive's [create var] takes the n-th ARG (ENGINE-Q7-HIT 5b unconfirmed; the laser would never fire otherwise);
    //   * a passive created in a tick runs its ON SET ACTION at once and its other triggers from the next tick (as an action change); an object
    //     whose action another object changed this tick also waits for the next tick; objects update in creation order after the boss;
    //   * SET DIRECTION RANDOM = random mod 2 (left / right);
    //   * the boss's frame moves snap to their end on an action change, and stop where they are on a neutralize (as the prototype groups);
    //   * the boss's SET SPEED Z AXIS 1 (Cube_Survive_1 B1) applies while no move record runs, until the action ends;
    //   * CHANGE FLOATING HEIGHT 1 (Cube_Survive _0 f10 / _1) is not modelled (its timing is unknown); TELEPORT's MAP z is;
    //   * bigcube custom_02's [FRAME] 4 never comes (3-frame ANI, CS6): the end cube stays (inert) until the boss dies / a neutralize / the
    //     kick removes it -- so it still cancels antimatter within 300 px in a later Cube_Survive (109129078 is on antimatter basic's list);
    //   * the Anima2 room's movable area = the existing box x 16..1552, y 228..576 (v132 map grid);
    //   * a hit = the project's APPEND HIT zone (a 0.2-unit circle on the target for 3 ticks, TargetId = the player, damage = Bonus(damage
    //     bonus new)); three APPEND HITs in one tick are three zones (the project's 0.55 s hit immunity decides whether 2 and 3 land, CS10);
    //   * WHICH ENEMY / WHICH PLAYER = living, not departed players in the boss room, slot order; IS DAMAGE ENABLE 1 = not invulnerable or able
    //     to guard (as every prototype group); [ZPOS] <= v compares JumpHeight x 65 px;
    //   * SCREEN EFFECT HSBC / FLASH SCREEN / SHAKING / sounds / OBJECT SCALE / CREATE ANIMATION OBJECT are presentation (events only).
    // Client contract:
    //   * clock zone Tag "Anima2Clock" (Anima2ClockTag), SourceAction = 100 + source attack number of the boss's action: 100 Cube_Relive_0
    //     (5070 ms ANI, switches at 4920), 101 Cube_Relive_1 (6490, switch 6340), 102 Cube_Relive_2 (2650), 103 Cube_Line_0 (3300, switch
    //     2550), 104 Cube_Line_1 (4430), 105 Cube_Survive_0 (7530, switch 7410), 106 Cube_Survive_1 (3570); Facing = the boss's facing,
    //     Offset.x = the boss's height (px), zone Age = time in the action. (Opening / groggy / kick clocks keep 1..5.)
    //   * objects: EldirObjects with the Anima2Relive* / Anima2Line* / Anima2Survive* kinds; State = 0 basic, k + 1 = custom_k (etc k);
    //     Position (floor point), StartHeight (z px), Direction (+1 right, -1 left), StateStartTick, SpawnTick; per kind (see Spawn* below):
    //     ReliveCube Variant changetime, Counter floatingheight, Hp scale (= warning / hit diameter px), MaxHp warningtime, Required ring 1..3,
    //       ArcHeight manager mode at custom_01 (1: warning at Position for MaxHp ms; 2: warning at Destination for 2000 ms; both + 200 post);
    //     ReliveManager Variant mode; ReliveRing Hp Current_Size, MaxHp 2500, Counter 1 once expanding (RING 2500 / 500 1500 ms + 200 first);
    //     LineManager Counter distance, Required 1 = row warnings (2200 + 50), 2 = striking; LineCube Variant mode 1 / 2, Required pair;
    //     LineLaser (State 3 = firing); LineWarn (the _1 centre warning, Position / Direction at its creation);
    //     SurviveMask Variant mode 0..3 / 5, OwnerId the followed player (mode 5), Hp scale 0.5 -> 1.0, Counter 1 = released (mode 5);
    //     SurviveCube Counter = its mask's Id, Variant = hidden player + 1 (0 none); SurviveBomb Hp scale (diameter), OwnerId targeted player;
    //     SurviveFloor (bottomsquare), SurviveManager.
    //   * hit zones (TargetId = the player): Anima2ReliveCubeHit / Anima2ReliveRingHit / Anima2LineRowHit / Anima2LineLaserHit /
    //     Anima2SurviveBombHit (150), Anima2SurviveLandHit (300), Anima2SurviveKickHit (300, not guardable: "Kick"); SourceAction = the
    //     object's Id (the kick: 106).
    //   * events (targetId -1 unless noted): Anima2LowStart / Anima2LowEnd / Anima2LowCut (value attack), Anima2LowAction (value 100 + attack),
    //     Anima2ArtifactHide / Anima2ArtifactShow, Anima2LowTeleport, Anima2CastingCube (value castingtime), Anima2LowScreen (value code: 1
    //     HSBC on, 2 HSBC off + shake / blur, 3 flash, 4 kick effect), Anima2ReliveBoom (value cube id), Anima2ReliveLift (value count),
    //     Anima2LineCubeBoom (value chain step 0..3), Anima2LineStrike (value 1..3), Anima2LaserShot, Anima2SurviveLand (value cube id),
    //     Anima2SurviveHide (value cube id, target = the player), Anima2SurvivePush (value cube id, target = the player),
    //     Anima2SurviveBombBoom, Anima2SurviveKick, Anima2LowClear (value objects removed), Anima2LowMoveIgnored; the hit tags above
    //     (value = SourceAction, target = the player).
    public partial class RaidSimulation
    {
        public const int Anima2RunLow = 100, Anima2LowClockBase = 100;
        public const int Anima2Artifact = 1 << 26; // Anima2Proc: artifactcube 109129070 exists (Incoming_0 f12) -- the groups' teleports need it
        public static readonly bool[] Anima2LowBuilt =
        {
            true,
            true,
            true,
            true,
            true,
            true,
            true
        }; // low slot -> built (v212: 0..2, v213: 3..6, RaidSimulation.Anima2LowB.cs)
        public static readonly string[] Anima2LowNames =
        {
            "Cube_Relive",
            "Cube_Line",
            "Cube_Survive",
            "Cube_Normal",
            "Cube_Kick",
            "Cube_Attack",
            "Safe_Zone"
        };
        // the boss's actions (source attack number 0..6): ANI length and the moment of SET ATTACK ACTION (ms)
        public static readonly int[] Anima2LowAniMs =
        {
            5070,
            6490,
            2650,
            3300,
            4430,
            7530,
            3570
        },
            Anima2LowSwitchMs = { 4920, 6340, -1, 2550, -1, 7410, -1 };
        public const float Anima2LowBonus = 150f, Anima2BigCubeBonus = 300f, Anima2KickBonus = 300f; // antimatter.atk / BigCube.atk / ATTACK02 damage bonus new
        public const string Anima2ReliveCubeHit = "Anima2ReliveCubeHit",
            Anima2ReliveRingHit = "Anima2ReliveRingHit",
            Anima2LineRowHit = "Anima2LineRowHit",
            Anima2LineLaserHit = "Anima2LineLaserHit",
         Anima2SurviveLandHit = "Anima2SurviveLandHit",
            Anima2SurviveBombHit = "Anima2SurviveBombHit",
            Anima2SurviveKickHit = "Anima2SurviveKickHit";
        // state (checkpointed, deep-copied in Clone): ints and floats by index
        public const int A2IGroup = 0,
            A2IAct = 1,
            A2IActTick = 2,
            A2IFacing = 3,
            A2IMvOn = 4,
            A2IMvType = 5,
            A2IMvFlags = 6,
            A2IMvStart = 7,
            A2IMvLen = 8,
            A2ISpeedZ = 9,
         A2ITargetX = 10,
            A2ITargetY = 11,
            A2IInv = 12/* 12..15: cube invincibility until (tick) per player slot */,
            A2IStarted = 16,
            A2IEnded = 17,
            A2ICut = 18,
            A2IClearStart = 19,
            A2IClearUntil = 20,
         A2IRep = 21/* v213: the boss action's repeating trigger base tick (-1 off) */,
            A2IV0 = 22,
            A2IV1 = 23,
            A2IV2 = 24/* v213: action variables (seats / angles) */,
            A2ICount = 25;
        public const int A2FBossZ = 0,
            A2FFromX = 1,
            A2FFromY = 2,
            A2FFromZ = 3,
            A2FToX = 4,
            A2FToY = 5,
            A2FToZ = 6,
            A2FPX = 7,
            A2FPY = 8,
            A2FPZ = 9,
            A2FCount = 10;
        public int[] Anima2LowI = NewAnima2LowI();
        public float[] Anima2LowF = new float[A2FCount];

        public static int[] NewAnima2LowI()
        {
            var a = new int[A2ICount];
            a[A2IGroup] = -1;
            a[A2IAct] = -1;
            a[A2IFacing] = 1;
            a[A2IClearStart] = -1;
            a[A2IRep] = -1;
            return a;
        }
        public int Anima2LowGroup => Anima2LowI[A2IGroup];
        public int Anima2LowAction => Anima2LowI[A2IAct];
        public int Anima2LowFacing => Anima2LowI[A2IFacing];
        public float Anima2LowBossZ => Anima2LowF[A2FBossZ];

        public static bool Anima2LowKind(NabelObjectiveKind k) => k >= NabelObjectiveKind.Anima2ReliveManager
            && k <= NabelObjectiveKind.Anima2SafeLaser; // v213: range extended
        void ResetAnima2Low()
        {
            Anima2LowI = NewAnima2LowI();
            Anima2LowF = new float[A2FCount];
            EldirObjects.RemoveAll(o => Anima2LowKind(o.Kind));
        }

        // ---------------- helpers ----------------
        static Vector2 A2W(float x, float y) => AnimaFindPixelToWorld(x, y);

        static bool A2Movable(float x, float y) => x >= Anima2RoomMinX && x <= Anima2RoomMaxX && y >= Anima2RoomMinY && y <= Anima2RoomMaxY;

        int A2Rr(int a, int b)
        {
            int lo = Math.Min(a, b), hi = Math.Max(a, b);
            return lo + (int)(NextRandom() % (uint)(hi - lo + 1));
        } // randomRange, both ends (ENGINE-Q7-EXPR 1-1)
        static float A2Z(PlayerState p) => p.JumpHeight * ProtoSlashRules.HeightPx;

        static int A2Dist(Vector2 aPx, Vector2 bPx) => EldirSprayRules.Distance(aPx, bPx);

        bool A2InMap(PlayerState p) => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom && p.Id >= 0 && p.Id <= 30;

        bool A2DamageEnable(PlayerState p) => A2InMap(p) && (p.Invulnerable <= 0f || NabelGuard.CanBlock(p.Guard, TickIndex, false));

        void A2Hit(PlayerState p, float bonus, string tag, int src)
        {
            float end = 0;
            var z = Circle(p.Position, .2f, 0, FixedStep * 3, 0, Bonus(bonus), tag);
            z.TargetId = p.Id;
            z.SourceAction = src;
            AddEnemy(z, 0, ref end);
            z.RoomId = BossRoom;
            Emit(tag, p.Position, src, p.Id);
        }

        // [FRAME] n / an ANI moment: the first update after the action start S whose ANI time has reached ms
        bool A2At(int S, int ms)
        {
            int T = TickIndex;

            if (T <= S)
            {
                return false;
            }

            long a = (long)(T - S) * 1000, p = (long)(T - 1 - S) * 1000, m = (long)ms * 60;
            return a >= m && (T == S + 1 || p < m);
        }

        // [CHECK TIME] (strict) / [CHECK TIME EX] (ex) first evaluated at tick b: the 0-based index of the fire at this tick, or -1
        int A2Fire(int b, int ms, bool ex, bool imm = false, int repeat = 0)
        {
            int T = TickIndex;

            if (T < b)
            {
                return -1;
            }

            int n = A2FireCount(T - b, ms, ex, imm), pn = T == b ? 0 : A2FireCount(T - 1 - b, ms, ex, imm);

            if (n <= pn || repeat > 0 && n > repeat)
            {
                return -1;
            }

            return n - 1;
        }

        static int A2FireCount(int dt, int ms, bool ex, bool imm)
        {
            long e = (long)dt * 1000, iv = Math.Max(1L, (long)ms * 60);
            long c = ex ? e / iv : (e <= 0 ? 0 : (e - 1) / iv);
            return (int)c + (imm ? 1 : 0);
        }

        // ticks from the base to the first fire of a non-immediate [CHECK TIME (EX)]
        static int A2FirstFire(int ms, bool ex)
        {
            long m = (long)ms * 60;
            return (int)(ex ? (m + 999) / 1000 : m / 1000 + 1);
        }

        static void A2State(NabelObjective o, int s, int tick)
        {
            o.State = s;
            o.StateStartTick = tick;
        }

        void A2Set(NabelObjective o, int s) => A2State(o, s, TickIndex);

        // GET TARGET RANDOM n over the players in slot order (the shuffle itself is unread -- marked)
        PlayerState[] A2RandomPlayers(int n)
        {
            var list = new System.Collections.Generic.List<PlayerState>();

            for (int i = 0; i < Players.Count; i++)
            {
                if (A2InMap(Players[i]))
                {
                    list.Add(Players[i]);
                }
            }

            int k = Math.Min(n, list.Count);
            var r = new PlayerState[k];

            for (int i = 0; i < k; i++)
            {
                int j = (int)(NextRandom() % (uint)list.Count);
                r[i] = list[j];
                list.RemoveAt(j);
            }

            return r;
        }

        int A2AliveCount()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (A2InMap(Players[i]))
                {
                    n++;
                }
            }

            return n;
        }

        PlayerState A2Player(int id)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Id == id)
                {
                    return Players[i];
                }
            }

            return null;
        }

        NabelObjective A2Find(NabelObjectiveKind kind)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == kind)
                {
                    return o;
                }
            }

            return null;
        }

        NabelObjective A2ById(int id)
        {
            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Id == id)
                {
                    return o;
                }
            }

            return null;
        }

        NabelObjective A2Spawn(NabelObjectiveKind kind, float x, float y, float z, int dir, int owner)
        {
            var o = EldirSpawn(kind, A2W(x, y), owner);
            o.StartHeight = z;
            o.Direction = dir;
            o.State = 0;
            o.Counter = 0;
            o.Variant = 0;
            o.Required = 0;
            o.Progress = 0;
            o.Hp = o.MaxHp = 0;
            return o;
        }

        // IS IN RECT AREA with [TARGET POS]: reference point (rx, ry), rect w x h towards the map point (txp, typ); the target's foot point
        static bool A2InRect(float rx, float ry, float txp, float typ, float w, float h, Vector2 p)
        {
            float th = (float)Math.Atan2(ry - typ, txp - rx), R = -th, dx = p.x - rx, dy = ry - p.y;
            float c = (float)Math.Cos(R), s = (float)Math.Sin(R), lx = c * dx - s * dy, ly = c * dy + s * dx;
            return lx >= 0 && lx <= w && ly >= -h * .5f && ly <= h * .5f;
        }
        // ---------------- the boss's INTERPOLATION MOVE TARGET (one record) ----------------
        const int A2MvStop = 1,
            A2MvFrame = 2,
            A2MvNext = 4,
            A2Uniform = 0,
            A2Accel = 1,
            A2RevAccel = 2/* v213 REVERSE ACCEL u^2 */,
            A2Parabola = 3/* v213 */,
            A2Turning = 7;
        Vector2 A2BossPx => Anima2Px(Boss.Position);

        void A2BossTo(float x, float y)
        {
            Boss.Position = A2W(x, y);
        }

        // a move to a map point; [FRAME] moves start at the frame's start (startMs in the action), [TIME] moves now (startMs < 0)
        bool A2BossMove(float toX, float toY, float toZ, int type, int flags, int startMs, int lenMs)
        {
            var I = Anima2LowI;
            var F = Anima2LowF;

            if (I[A2IMvOn] != 0)
            {
                Emit("Anima2LowMoveIgnored", Boss.Position, Anima2LowClockBase + I[A2IAct], -1);
                return false;
            } // ENGINE-Q2-ACTION-HIT 6-1
            var b = A2BossPx;
            I[A2IMvOn] = 1;
            I[A2IMvType] = type;
            I[A2IMvFlags] = flags;
            I[A2IMvStart] = startMs < 0 ? TickIndex * 1000 : I[A2IActTick] * 1000 + startMs * 60;
            I[A2IMvLen] = Math.Max(1, lenMs * 60);
            F[A2FFromX] = b.x;
            F[A2FFromY] = b.y;
            F[A2FFromZ] = F[A2FBossZ];
            F[A2FToX] = toX;
            F[A2FToY] = toY;
            F[A2FToZ] = toZ;
            return true;
        }

        // OFFSET (ox, 0, oz) with the boss itself as the target, [USE MY DIRECTION BASE] (x flipped when facing left)
        void A2BossMoveSelf(float ox, float oz, int type, int flags, int startMs, int lenMs)
        {
            var b = A2BossPx;
            int f = Anima2LowI[A2IFacing];
            A2BossMove(b.x + (f > 0 ? ox : -ox), b.y, Anima2LowF[A2FBossZ] + oz, type, flags, startMs, lenMs);
        }

        static double A2Turn(double a, double p, double b, double t, double h, double T)
        {
            if (t < h)
            {
                double u = t / h;
                return a + Math.Truncate((p - a) * (2 * u - u * u));
            }

            double v = (t - h) / (T - h);
            return p + Math.Truncate((b - p) * v * v);
        }

        void A2BossMoveStep()
        {
            var I = Anima2LowI;
            var F = Anima2LowF;

            if (I[A2IMvOn] == 0)
            {
                return;
            }

            long t = (long)TickIndex * 1000 - I[A2IMvStart];

            if (t < 0)
            {
                return;
            }

            long len = I[A2IMvLen];

            if (t >= len)
            {
                A2BossMoveEnd(true);
                return;
            }

            float x, y, z;

            if (I[A2IMvType] == A2Turning)
            { // ENGINE-Q7-MOVE 1-4
                double h = len * .5, g = len * 2.0 / 3.0;
                x = (float)A2Turn(F[A2FFromX], F[A2FPX], F[A2FToX], t, h, len);
                z = (float)A2Turn(F[A2FFromZ], F[A2FPZ], F[A2FToZ], t, h, len);
                y = (float)A2Turn(F[A2FFromY], F[A2FPY], F[A2FToY], t, g, len);
            }
            else
            {
                double u = (double)t / len, c = I[A2IMvType] == A2Accel ? 2 * u - u * u : I[A2IMvType] == A2RevAccel ? u * u : u;
                x = F[A2FFromX] + (float)Math.Truncate((F[A2FToX] - F[A2FFromX]) * c);
                y = F[A2FFromY] + (float)Math.Truncate((F[A2FToY] - F[A2FFromY]) * c);
                z = F[A2FFromZ] + (float)Math.Truncate((F[A2FToZ] - F[A2FFromZ]) * c);

                if (I[A2IMvType] == A2Parabola)
                {
                    z = A2ParabolaZ(F[A2FFromZ], F[A2FToZ], u); // v213 NOTES PARABOLA: lerp(start z, 0, u) + trunc(sin(pi u) x arrival z)
                }
            }

            F[A2FBossZ] = z;

            if (A2Movable(x, y))
            {
                A2BossTo(x, y);
            }
            else if ((I[A2IMvFlags] & A2MvStop) != 0)
            {
                I[A2IMvOn] = 0; // [STOP MOVE UNABLE POS]: ends where it is (no NEXT BEHAVIOR without its word)
            }
        }

        void A2BossMoveEnd(bool next)
        {
            var I = Anima2LowI;
            var F = Anima2LowF;

            if (A2Movable(F[A2FToX], F[A2FToY]))
            {
                A2BossTo(F[A2FToX], F[A2FToY]);
            }

            F[A2FBossZ] = I[A2IMvType] == A2Parabola ? 0f : F[A2FToZ];
            I[A2IMvOn] = 0; // v213: a PARABOLA ends at z 0
            if (next && (I[A2IMvFlags] & A2MvNext) != 0 && I[A2IAct] == 6)
            {
                I[A2ISpeedZ] = 1; // Cube_Survive_1 DUMBLING [NEXT BEHAVIOR] 1 -> B1 SET SPEED Z AXIS 1
            }
        }
        // ---------------- an object's INTERPOLATION MOVE TARGET ([TIME] moves only) ----------------
        // record: Anchor = from (floor), Destination = to (floor), TrackingOffset = (from z, to z), SlashReadyTick = start tick, NextActionTick =
        //  TIME ms, Progress = 1 on | 2 ACCEL | 4 STOP MOVE UNABLE POS | 8 NEXT BEHAVIOR
        const int A2OOn = 1,
            A2OAccel = 2,
            A2OStop = 4,
            A2ONext = 8,
            A2OParabola = 16/* v213 */,
            A2OIgnore = 32/* v213 [IGNORE MOVABLE POS] */,
            A2OUniform = 0;

        static float A2ParabolaZ(
            float z0,
            float h,
            double u) => z0 + (float)Math.Truncate((0 - z0) * u) + (float)Math.Truncate(Math.Sin(Math.PI * u) * h);

        void A2ObjMove(NabelObjective o, Vector2 to, float toZ, int ms, bool accel, int flags)
        {
            o.Anchor = o.Position;
            o.Destination = to;
            o.TrackingOffset = new Vector2(o.StartHeight, toZ);
            o.SlashReadyTick = TickIndex;
            o.NextActionTick = ms;
            o.Progress = A2OOn | (accel ? A2OAccel : 0) | flags;
        }

        // true: the move reached its end in this update and carries [NEXT BEHAVIOR] (the caller runs it -- a SET CUSTOM ACTION)
        bool A2ObjMoveStep(NabelObjective o)
        {
            if ((o.Progress & A2OOn) == 0)
            {
                return false;
            }

            long t = (long)(TickIndex - o.SlashReadyTick) * 1000, len = Math.Max(1L, (long)o.NextActionTick * 60);

            if (t <= 0)
            {
                return false;
            }

            var to = Anima2Px(o.Destination);

            if (t >= len)
            {
                if ((o.Progress & A2OIgnore) != 0 || A2Movable(to.x, to.y))
                {
                    o.Position = o.Destination;
                }

                o.StartHeight = (o.Progress & A2OParabola) != 0 ? 0f : o.TrackingOffset.y;
                bool nb = (o.Progress & A2ONext) != 0;
                o.Progress = 0;
                return nb;
            }

            var from = Anima2Px(o.Anchor);
            double u = (double)t / len, c = (o.Progress & A2OAccel) != 0 ? 2 * u - u * u : u;
            float x = from.x + (float)Math.Truncate((to.x - from.x) * c), y = from.y + (float)Math.Truncate((to.y - from.y) * c);
            o.StartHeight = (o.Progress & A2OParabola) != 0
                ? A2ParabolaZ(o.TrackingOffset.x, o.TrackingOffset.y, u)
                : o.TrackingOffset.x + (float)Math.Truncate((o.TrackingOffset.y - o.TrackingOffset.x) * c);

            if ((o.Progress & A2OIgnore) != 0 || A2Movable(x, y))
            {
                o.Position = A2W(x, y);
            }
            else if ((o.Progress & A2OStop) != 0)
            {
                o.Progress = 0; // v213: IGNORE MOVABLE POS keeps the computed point (ENGINE-Q7-MOVE 1-5)
            }

            return false;
        }

        // ---------------- the group (the boss's action context) ----------------
        int A2Len(int act) => act >= 0 && act < Anima2LowAniMs.Length
            ? Anima2LowAniMs[act]
            : A2LenB(act); // v213: 7 / 56 / 15 / 18 / 19 / 24 / 25 (Anima2LowB.cs)
        int A2Switch(int act) => act >= 0 && act < Anima2LowSwitchMs.Length ? Anima2LowSwitchMs[act] : A2SwitchB(act);

        void A2Clock(int act)
        {
            Anima2Clock(Anima2LowClockBase + act, A2Len(act));
            A2ClockSync();
        }

        void A2ClockSync()
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                var c = Zones[i];

                if (c.Tag != Anima2ClockTag || c.SourceAction < Anima2LowClockBase)
                {
                    continue;
                }

                c.Facing = Anima2LowI[A2IFacing];
                c.Offset = new Vector2(Anima2LowF[A2FBossZ], 0);
                break;
            }
        }

        // proc B8 SET GROUP ACTION low n picked a built group (RaidSimulation.Anima2Ai.cs Anima2PickLow); ON SET ACTION of its first action runs now
        void Anima2LowBegin(int slot)
        {
            var I = Anima2LowI;
            I[A2IGroup] = slot;
            I[A2IStarted]++;
            Anima2Run = Anima2RunLow + slot;
            Anima2RunTick = TickIndex;
            Anima2RunSeen = 1;
            int attack = Anima2LowAttacks[slot];
            Boss.PatternName = NabelPatternRules.Name(0, 2) + " · " + Anima2LowNames[slot];
            Emit("Anima2LowStart", Boss.Position, attack, -1);
            A2Enter(attack);
        }

        void A2Enter(int act)
        {
            var I = Anima2LowI;

            if (I[A2IMvOn] != 0 && (I[A2IMvFlags] & A2MvFrame) != 0)
            {
                A2BossMoveEnd(false); // the old action's frame move snaps to its end on the change
            }

            I[A2IAct] = act;
            I[A2IActTick] = TickIndex;
            I[A2IRep] = -1; // v213: an action's own repeating trigger goes with it
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = A2Len(act) / 1000f;
            A2Clock(act);
            Emit("Anima2LowAction", Boss.Position, Anima2LowClockBase + act, -1);
            A2OnSet(act);
        }

        void A2EndGroup(bool cut)
        {
            var I = Anima2LowI;
            int slot = I[A2IGroup];

            if (slot < 0)
            {
                return;
            }

            int attack = Anima2LowAttacks[slot];

            if (I[A2IMvOn] != 0)
            {
                if (!cut && (long)TickIndex * 1000 - I[A2IMvStart] >= I[A2IMvLen])
                {
                    A2BossMoveEnd(false);
                }

                I[A2IMvOn] = 0;
            }

            I[A2ISpeedZ] = 0;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var o = EldirObjects[i];

                if (o.Active && o.Kind == NabelObjectiveKind.Anima2LineWarn)
                {
                    o.Active = false;
                }
            } // [DESTROY WHEN ACTION CHANGE] (ENGINE-Q7-HIT 5c)
            I[A2IGroup] = -1;
            I[A2IAct] = -1;
            I[A2IEnded]++;

            if (cut)
            {
                I[A2ICut]++;
            }

            if (Anima2Run >= Anima2RunLow && Anima2Run < Anima2RunMid)
            {
                Anima2Run = -1;
            }

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].Tag == Anima2ClockTag && Zones[i].SourceAction >= Anima2LowClockBase)
                {
                    RemoveZone(Zones[i]);
                }
            }

            if (!cut)
            {
                Boss.PatternName = NabelPatternRules.Name(0, 2);
            }

            Emit(cut ? "Anima2LowCut" : "Anima2LowEnd", Boss.Position, attack, -1);
        }

        // neutralize.act (called from BeginStagger via Anima2Neutralized): the boss's action is cut; f0..f6 [CHECK TIME] 100 destroys the objects
        void Anima2LowNeutralized()
        {
            A2EndGroup(true);
            Anima2LowI[A2IClearStart] = TickIndex;
            Anima2LowI[A2IClearUntil] = TickIndex + MsTicks(1080); // Neutralize.ani f6 (1080 ms) -> etc 19
        }

        // kick.act (UNINTERRUPTIBLE): the same, for the rest of the raid
        void Anima2LowKicked()
        {
            A2EndGroup(true);
            Anima2LowI[A2IClearStart] = TickIndex;
            Anima2LowI[A2IClearUntil] = int.MaxValue;
        }

        // the boss died / the phase or the room ended: every object goes with its top parent
        void Anima2LowGone()
        {
            if (Anima2LowI[A2IGroup] >= 0)
            {
                var I = Anima2LowI;
                I[A2IGroup] = -1;
                I[A2IAct] = -1;
                I[A2IMvOn] = 0;
                I[A2ISpeedZ] = 0;

                if (Anima2Run >= Anima2RunLow && Anima2Run < Anima2RunMid)
                {
                    Anima2Run = -1;
                }
            }

            Anima2LowI[A2IClearStart] = -1;
            bool any = false;

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                if (Anima2LowKind(EldirObjects[i].Kind))
                {
                    any = true;
                    break;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => Anima2LowKind(o.Kind));
            }
        }
        bool A2Artifact => (Anima2Proc & Anima2Artifact) != 0;

        void UpdateAnima2LowBoss()
        {
            var I = Anima2LowI;

            if (I[A2IGroup] < 0)
            {
                return;
            }

            A2BossMoveStep(); // reading: the boss's running move advances before its triggers (as the passives, ENGINE-Q6-GEOM 4)
            if (I[A2ISpeedZ] != 0 && I[A2IMvOn] == 0)
            {
                Anima2LowF[A2FBossZ] += I[A2ISpeedZ] * FixedStep; // SET SPEED Z AXIS v: v px/s, + = up (ENGINE-Q7-MOVE 4)
            }

            int act = I[A2IAct], S = I[A2IActTick];
            int req = A2Pass(act, S);

            if (req >= 0)
            {
                A2Enter(req); // SET ATTACK ACTION: applied after the pass (ENGINE-Q-TRIGGER 2-1), ON SET ACTION at once
            }
            else if (A2Switch(act) < 0 && TickIndex > S && (long)(TickIndex - S) * 1000 >= (long)A2Len(act) * 60)
            {
                A2EndGroup(false); // non-looping ANI end -> state 0 (ENGINE-Q7-EXPR 3)
            }

            A2ClockSync();
        }

        // ON SET ACTION of the boss's actions
        void A2OnSet(int act)
        {
            var I = Anima2LowI;

            switch (act)
            {
                case 1:
                    { // Cube_Relive_1: T0 SET_targetpos rr(380,1150) / rr(330,490) -> faces the map centre; T1 [FRAME] 0 11 DEST POS ACCEL
                        int x = A2Rr(380, 1150), y = A2Rr(330, 490);
                        I[A2ITargetX] = x;
                        I[A2ITargetY] = y;
                        I[A2IFacing] = x >= 760 ? -1 : 1;
                        A2BossMove(x, y, 0, A2Accel, A2MvFrame, 0, 1440); // f0 .. f11 = 12 x 120 ms
                        break;
                    }
                case 2:
                    { // Cube_Relive_2: FLASH SCREEN 1000 500 1000 + spread_circle 109129114 at the boss (z 0), ARG 1500 -1 80 250 2500 500
                        Emit("Anima2LowScreen", Boss.Position, 3, -1);
                        var b = A2BossPx;
                        var r = A2Spawn(NabelObjectiveKind.Anima2ReliveRing, b.x, b.y, 0, I[A2IFacing], -1);
                        r.Hp = 500;
                        r.MaxHp = 2500;
                        r.Variant = 1500;
                        r.Counter = 0; // Current_Size = ArcRing_Min; ArcRing_Max; Warning_Time
                        break;
                    }
                case 4:
                    { // Cube_Line_1: castingtime 1700; DRAW_WARNING BOX POS XY PARENT -300 PARENT 0, 1800 x 135, 3200 + 1500, DESTROY WHEN ACTION CHANGE
                        var b = A2BossPx;
                        var w = A2Spawn(NabelObjectiveKind.Anima2LineWarn, b.x, b.y, 0, I[A2IFacing], -1);
                        w.Hp = 1800;
                        w.MaxHp = 135;
                        w.Variant = 3200;
                        w.Counter = 1500;
                        break;
                    }
                case 6:
                    { // Cube_Survive_1 DUMBLING: [FRAME] 1 5 OFFSET -300 0 100 TURNING, TURNING OFFSET PARENT -150 PARENT 0 150, NEXT BEHAVIOR 1
                        var b = A2BossPx;
                        int f = I[A2IFacing];
                        var F = Anima2LowF;

                        if (A2BossMove(b.x + (f > 0 ? -300 : 300), b.y, F[A2FBossZ] + 100, A2Turning, A2MvFrame | A2MvNext, 180, 470))
                        {
                            F[A2FPX] = b.x + (f > 0 ? -150 : 150);
                            F[A2FPY] = b.y;
                            F[A2FPZ] = F[A2FBossZ] + 150;
                        }

                        break;
                    }
                default:
                    A2OnSetB(act);
                    break; // v213 low 3..6 (Anima2LowB.cs)
            }
        }

        // the boss's [FRAME] triggers between the last update and now; returns the SET ATTACK ACTION request (-1 none)
        int A2Pass(int act, int S)
        {
            var I = Anima2LowI;
            int req = -1;

            bool F(int ms) => A2At(S, ms);

            switch (act)
            {
                case 0: // Cube_Relive_0
                    if (F(700) && A2Artifact)
                    {
                        Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                    }
                    if (F(1300) && A2Artifact)
                    {
                        Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                        A2BossTo(760, 410);
                        Anima2LowF[A2FBossZ] = 0;
                        Emit("Anima2LowTeleport", Boss.Position, 0, -1);
                    } // TELEPORT MAP c:centermapX c:centermapY+20 MAP 0
                    if (F(1500))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 2250, -1);
                        var b = A2BossPx;
                        var m = A2Spawn(NabelObjectiveKind.Anima2ReliveManager, b.x, b.y, 0, I[A2IFacing], -1);
                        m.Variant = 1;
                    } // castingcube ARG 2250; Atk0_Manager POS 0 0 0
                    if (F(1740))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 1, -1); // SCREEN EFFECT HSBC (every player)
                    }

                    if (F(4920))
                    {
                        req = 1;
                    }

                    break;
                case 1: // Cube_Relive_1
                    if (F(2640))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 2100, -1);
                    }

                    if (F(2740))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var m = EldirObjects[i];

                            if (m.Active && m.Kind == NabelObjectiveKind.Anima2ReliveManager)
                            {
                                A2Set(m, 1);
                                m.Variant = 2;
                            }
                        }
                    } // manager custom 0 (ON SET: mode 2)
                    if (F(6340))
                    {
                        req = 2;
                    }

                    break;
                case 2: // Cube_Relive_2
                    if (F(250))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 700, -1);
                    }

                    if (F(1570))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 3, -1);
                        A2BossMoveSelf(-25, 0, A2Accel, A2MvFrame, 1570, 80); // T2: f4 .. f5 back 25
                    }
                    if (F(1650))
                    {
                        A2BossMoveSelf(-15, 0, A2Accel, A2MvFrame, 1650, 950); // T3: f6 .. f7 back 15
                    }

                    if (F(1570))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 2, -1); // T4: HSBC OFF, SHAKING 5 150, radial blur
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var m = EldirObjects[i];

                            if (m.Active && m.Kind == NabelObjectiveKind.Anima2ReliveManager)
                            {
                                A2Set(m, 2);
                            }
                        } // T5: manager custom 1
                    }
                    break;
                case 3: // Cube_Line_0
                    if (F(700) && A2Artifact)
                    {
                        Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                    }

                    if (F(1300))
                    {
                        int x = (NextRandom() % 2u) == 0 ? 1390 : 150;
                        I[A2ITargetX] = x;
                        I[A2ITargetY] = 410; // T1 rs(1390,150)
                        I[A2IFacing] = x >= 760 ? -1 : 1;

                        if (A2Artifact)
                        {
                            Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                            A2BossTo(x, 410);
                            Anima2LowF[A2FBossZ] = 0;
                            Emit("Anima2LowTeleport", Boss.Position, 0, -1);
                        } // T2 TELEPORT MAP x MAP 410 MAP 0
                    }
                    if (F(1500))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 400, -1);
                        var b = A2BossPx;
                        A2LineManagerSpawn(b.x, b.y);
                    }
                    if (F(2550))
                    {
                        req = 4;
                    }

                    break;
                case 4: // Cube_Line_1
                    if (F(280))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 3, -1);
                        var b = A2BossPx;
                        int f = I[A2IFacing];
                        A2LineLaserSpawn(b.x + 90 * f, b.y, f);
                        Emit("Anima2LowScreen", Boss.Position, 1, -1);
                    }
                    if (F(1190))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 1700, -1);
                    }

                    if (F(3290))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 2, -1);
                        A2BossMoveSelf(-25, 0, A2Accel, A2MvFrame, 3290, 40);
                    } // f10 .. f11
                    if (F(3330))
                    {
                        A2BossMoveSelf(-20, 0, A2Uniform, A2MvFrame, 3330, 1100); // f12 .. f14 UNIFORM
                    }

                    break;
                case 5: // Cube_Survive_0
                    if (F(700) && A2Artifact)
                    {
                        Emit("Anima2ArtifactHide", Boss.Position, 0, -1);
                    }

                    if (F(1300) && A2Artifact)
                    {
                        Emit("Anima2ArtifactShow", Boss.Position, 0, -1);
                        A2BossTo(760, 410);
                        Anima2LowF[A2FBossZ] = 20;
                        Emit("Anima2LowTeleport", Boss.Position, 0, -1);
                    } // TELEPORT (760, 410, z 20)
                    if (F(1650))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 4200, -1);
                        Emit("Anima2LowScreen", Boss.Position, 1, -1);
                        A2Spawn(
                            NabelObjectiveKind.Anima2SurviveFloor,
                            760 + 180,
                            390 + 60,
                            0,
                            1,
                            -1).State = 1; // bottomsquare -> Box at once (SET DIRECTION RIGHT)
                        var b = A2BossPx;
                        var m = A2Spawn(NabelObjectiveKind.Anima2SurviveManager, b.x, b.y, 0, I[A2IFacing], -1);
                        m.Variant = 150;
                        m.Counter = 300; // attack_9 manager POS 0 0 0
                    }
                    if (F(1950))
                    {
                        A2SurviveMasks();
                    }

                    if (F(7410))
                    {
                        req = 6;
                    }

                    break;
                case 6: // Cube_Survive_1
                    if (F(1240))
                    {
                        Emit("Anima2CastingCube", Boss.Position, 300, -1);
                        Emit("Anima2LowScreen", Boss.Position, 3, -1);
                    }
                    if (F(2040))
                    {
                        Emit("Anima2LowScreen", Boss.Position, 4, -1);
                        Emit("Anima2SurviveKick", Boss.Position, 0, -1);
                        var list = new System.Collections.Generic.List<PlayerState>();

                        for (int i = 0; i < Players.Count; i++)
                        {
                            if (A2DamageEnable(Players[i]))
                            {
                                list.Add(Players[i]); // WHICH ENEMY + IS DAMAGE ENABLE 1
                            }
                        }

                        for (int r = 0; r < 3; r++)
                        {
                            foreach (var p in list)
                            {
                                A2Hit(p, Anima2KickBonus, Anima2SurviveKickHit, Anima2LowClockBase + 6); // CK ATTACK x 3 (ATTACK02)
                            }
                        }

                        Emit("Anima2LowScreen", Boss.Position, 2, -1);
                    }
                    if (F(2220))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var c = EldirObjects[i];

                            if (c.Active && c.Kind == NabelObjectiveKind.Anima2SurviveCube)
                            {
                                A2Set(c, 3);
                                c.Variant = 0;
                            }
                        }
                    } // T5 f14: big cubes custom 2
                    if (F(2100))
                    {
                        for (int i = 0; i < EldirObjects.Count; i++)
                        {
                            var o = EldirObjects[i];

                            if (o.Active
                                && (o.Kind == NabelObjectiveKind.Anima2SurviveMask || o.Kind == NabelObjectiveKind.Anima2SurviveManager || o.Kind == NabelObjectiveKind.Anima2SurviveBomb || o.Kind == NabelObjectiveKind.Anima2SurviveFloor))
                            {
                                o.Active = false;
                            }
                        }
                    } // T6 f13 DESTROY
                    if (F(2970))
                    {
                        A2BossMoveSelf(30, -120, A2Uniform, A2MvFrame | A2MvStop, 2970, 450); // f18 .. f20
                    }

                    break;
                default:
                    req = A2PassB(act, S);
                    break; // v213 low 3..6 (Anima2LowB.cs)
            }

            return req;
        }

        // ---------------- passive objects ----------------
        void UpdateAnima2LowObjects()
        {
            var I = Anima2LowI;
            int n = EldirObjects.Count;
            bool any = false;

            for (int i = 0; i < n; i++)
            {
                var o = EldirObjects[i];

                if (!Anima2LowKind(o.Kind))
                {
                    continue;
                }

                any = true;

                if (!o.Active)
                {
                    continue;
                }

                switch (o.Kind)
                {
                    case NabelObjectiveKind.Anima2ReliveManager:
                        A2ReliveManager(o);
                        break;
                    case NabelObjectiveKind.Anima2ReliveCube:
                        A2ReliveCube(o);
                        break;
                    case NabelObjectiveKind.Anima2ReliveRing:
                        A2ReliveRing(o);
                        break;
                    case NabelObjectiveKind.Anima2LineManager:
                        A2LineManager(o);
                        break;
                    case NabelObjectiveKind.Anima2LineCube:
                        A2LineCube(o);
                        break;
                    case NabelObjectiveKind.Anima2LineLaser:
                        A2LineLaser(o);
                        break;
                    case NabelObjectiveKind.Anima2SurviveFloor:
                        if (A2At(o.StateStartTick, 8000))
                        {
                            o.Active = false;
                        }

                        break; // Box [FRAME] 4 (8000 ms) -> DESTROY
                    case NabelObjectiveKind.Anima2SurviveManager:
                        A2SurviveManager(o);
                        break;
                    case NabelObjectiveKind.Anima2SurviveMask:
                        A2SurviveMask(o);
                        break;
                    case NabelObjectiveKind.Anima2SurviveCube:
                        A2SurviveCube(o);
                        break;
                    case NabelObjectiveKind.Anima2SurviveBomb:
                        A2SurviveBomb(o);
                        break;
                    default:
                        A2UpdateB(o);
                        break; // v213 low 3..6 (Anima2LowB.cs)
                }
            }

            if (I[A2IClearStart] >= 0)
            { // neutralize.act / kick.act: [CHECK TIME] 100 -> WHICH PASSIVE IS INDEX (every object of these groups) -> DESTROY
                if (TickIndex >= I[A2IClearUntil])
                {
                    I[A2IClearStart] = -1;
                }
                else if (A2Fire(I[A2IClearStart] + 1, 100, false) >= 0)
                {
                    int k = 0;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var o = EldirObjects[i];

                        if (o.Active && Anima2LowKind(o.Kind))
                        {
                            o.Active = false;
                            k++;
                        }
                    }

                    if (k > 0)
                    {
                        Emit("Anima2LowClear", Boss.Position, k, -1);
                    }
                }
            }

            for (int i = 0; i < Players.Count && i < 4; i++)
            {
                int id = Players[i].Id;

                if (id >= 0 && id < 4 && I[A2IInv + id] > 0 && TickIndex >= I[A2IInv + id])
                {
                    I[A2IInv + id] = 0;
                }
            }

            if (any)
            {
                EldirObjects.RemoveAll(o => !o.Active && Anima2LowKind(o.Kind));
            }
        }

        // ---- low 0 Cube_Relive: Atk0_Manager 109129117 ----
        void A2ReliveManager(NabelObjective m)
        {
            int S = m.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1, k;

            if (m.State == 0)
            { // basic: T1 EX 100 x3, T2 CHECK TIME 150 -> T3 EX 100 x8, T4 CHECK TIME 900 -> T5 EX 50 x12
                if ((k = A2Fire(b, 100, true, false, 3)) >= 0)
                {
                    A2ReliveCubeSpawn(m, 1, k);
                }

                int t3 = b + A2FirstFire(150, false), t5 = b + A2FirstFire(900, false);

                if ((k = A2Fire(t3, 100, true, false, 8)) >= 0)
                {
                    A2ReliveCubeSpawn(m, 2, k);
                }

                if ((k = A2Fire(t5, 50, true, false, 12)) >= 0)
                {
                    A2ReliveCubeSpawn(m, 3, k);
                }
            }
            else if (m.State == 1)
            { // custom_00 (mode 2): EX 200 [IMMEDIATE] -> floor cubes (IS ETC ACTION 4) GET TARGET RANDOM 5 -> CHANGE LAYER NORMAL + SET STAND ACTION
                if (A2Fire(b, 200, true, true) >= 0)
                {
                    var floor = new System.Collections.Generic.List<NabelObjective>();

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var c = EldirObjects[i];

                        if (c.Active && c.Kind == NabelObjectiveKind.Anima2ReliveCube && c.State == 5)
                        {
                            floor.Add(c);
                        }
                    }

                    int take = Math.Min(5, floor.Count);

                    for (int i = 0; i < take; i++)
                    {
                        int j = (int)(NextRandom() % (uint)floor.Count);
                        var c = floor[j];
                        floor.RemoveAt(j);
                        A2ReliveCubeBasic(c);
                    }

                    if (take > 0)
                    {
                        Emit("Anima2ReliveLift", m.Position, take, -1);
                    }
                }
            }
            else if (m.State == 2)
            { // custom_01: T0 EX 100 [IMMEDIATE] -> every cube DESTROY; T1 EX 100: no cube -> DESTROY self
                if (A2Fire(b, 100, true, true) >= 0)
                {
                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var c = EldirObjects[i];

                        if (c.Active && c.Kind == NabelObjectiveKind.Anima2ReliveCube)
                        {
                            c.Active = false;
                        }
                    }
                }

                if (A2Fire(b, 100, true) >= 0)
                {
                    bool cube = false;

                    for (int i = 0; i < EldirObjects.Count; i++)
                    {
                        var c = EldirObjects[i];

                        if (c.Active && c.Kind == NabelObjectiveKind.Anima2ReliveCube)
                        {
                            cube = true;
                            break;
                        }
                    }

                    if (!cube)
                    {
                        m.Active = false;
                    }
                }
            }
        }

        // UPDATE_NEXT_ANGLE_FX(n): angle += 360 / n; POS TARGET cos(rad) * distance, TARGET sin(rad) * distance * 0.29 (x mirrored by the new
        //  cube's facing = the manager's); ARG changetime (- 100 for rings 2 / 3), floatingheight, rr(scale), warningtime
        void A2ReliveCubeSpawn(NabelObjective m, int ring, int k)
        {
            int n = ring == 1 ? 3 : ring == 2 ? 8 : 12;
            double start = ring == 1 ? -30 : ring == 2 ? 60 : 100, dist = ring == 1 ? 150 : ring == 2 ? 405 : 700;
            double rad = (start + 360.0 / n * (k + 1)) * Math.PI / 180.0, xPos = Math.Cos(rad) * dist, yPos = Math.Sin(rad) * dist * 0.29;
            var mp = Anima2Px(m.Position);
            int scale = ring == 1 ? A2Rr(350, 370) : ring == 2 ? A2Rr(390, 400) : A2Rr(400, 420);
            var c = A2Spawn(
                NabelObjectiveKind.Anima2ReliveCube,
                mp.x + (float)(m.Direction > 0 ? xPos : -xPos),
                mp.y + (float)yPos,
                m.StartHeight,
                m.Direction,
                -1);
            c.Variant = ring == 1 ? 250 : 150;
            c.Counter = 300;
            c.Hp = scale;
            c.MaxHp = ring == 1 ? 2500 : ring == 2 ? 2650 : 3200;
            c.Required = ring;
            A2ReliveCubeBasic(c);
        }

        // antimatter 109129119 basic ON SET: OBJECT SCALE (drawing), INTERPOLATION [TIME] 420 OFFSET 0 0 floatingheight ACCEL
        void A2ReliveCubeBasic(NabelObjective c)
        {
            A2Set(c, 0);
            c.ArcHeight = 0;
            A2ObjMove(c, c.Position, c.StartHeight + c.Counter, 420, true, 0);
        }

        NabelObjective A2ReliveManagerObj() => A2Find(NabelObjectiveKind.Anima2ReliveManager);

        void A2ReliveCube(NabelObjective c)
        {
            if (A2ObjMoveStep(c))
            {
                A2ReliveCubeBoom(c, c.State == 3 ? 4 : 7);
                return;
            } // custom_02 / custom_05 [NEXT BEHAVIOR] 1 -> custom_03 / custom_06
            int S = c.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            switch (c.State)
            {
                case 0:
                    if (c.Variant > 100 && A2Fire(b, c.Variant, true) >= 0)
                    {
                        A2Set(c, 1);
                    }

                    break; // changetime > 100 && CHECK TIME EX changetime -> custom_00
                case 1:
                    if (A2At(S, 840))
                    {
                        A2ReliveCube01(c);
                    }

                    break; // custom_00 [FRAME] 14 -> custom_01
                case 2:
                    { // custom_01 T1 (reads the manager's mode every evaluation)
                        var m = A2ReliveManagerObj();
                        int mode = m != null ? m.Variant : 0;

                        if (mode == 1 && A2Fire(b, (int)c.MaxHp - 100, true) >= 0)
                        {
                            A2Set(c, 3);
                            A2ObjMove(c, c.Position, 0, 200, true, A2ONext);
                            Emit("Anima2ReliveDrop", c.Position, c.Id, -1);
                        }
                        else if (mode == 2 && A2Fire(b, 1900, true) >= 0)
                        {
                            A2Set(c, 6);
                            A2ObjMove(c, c.Destination, 0, 200, true, A2ONext);
                            Emit("Anima2ReliveDrop", c.Destination, c.Id, -1);
                        }

                        break;
                    }
                case 4:
                    if (A2At(S, 1080))
                    {
                        A2Set(c, 5);
                    }

                    break; // custom_03 [FRAME] 18 -> custom_04 (floor)
                case 7:
                    if (A2Fire(b, 1500, false) >= 0)
                    {
                        c.Active = false;
                    }

                    break; // custom_06 [CHECK TIME] 1500 -> DESTROY
            }
        }

        // custom_01 ON SET ACTION: by the manager's mode -- 1: SIMPLE WARNING CIRCLE at itself (scale, warningtime + 200); 2: UPDATE_random_pos
        //  (clamp(x + rr(-200,200), 0, 1497), clamp(y + rr(-100,100), 240, 520)), [TIME] 1000 DEST POS (rx, ry, floatingheight) ACCEL STOP MOVE
        //  UNABLE POS + the warning at (rx, ry) (2000 + 200)
        void A2ReliveCube01(NabelObjective c)
        {
            A2Set(c, 2);
            var m = A2ReliveManagerObj();
            int mode = m != null ? m.Variant : 0;
            c.ArcHeight = mode;

            if (mode == 2)
            {
                var p = Anima2Px(c.Position);
                float rx = Math.Max(0, Math.Min(1497, p.x + A2Rr(-200, 200))), ry = Math.Max(240, Math.Min(520, p.y + A2Rr(-100, 100)));
                A2ObjMove(c, A2W(rx, ry), c.Counter, 1000, true, A2OStop);
            }
        }

        // custom_03 / custom_06 ON SET ACTION: WHICH ENEMY + IS IN SIMPLE WARNING CIRCLE AREA DIAMETER o:scale + IS DAMAGE ENABLE 1 + ZPOS <= 100
        //  -> APPEND HIT (attack_0 antimatter.atk), once
        void A2ReliveCubeBoom(NabelObjective c, int state)
        {
            A2Set(c, state);
            Emit("Anima2ReliveBoom", c.Position, c.Id, -1);
            var cp = Anima2Px(c.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2DamageEnable(p) || A2Z(p) > 100)
                {
                    continue;
                }

                if (A2Dist(cp, Anima2Px(p.Position)) <= c.Hp * .5f)
                {
                    A2Hit(p, Anima2LowBonus, Anima2ReliveCubeHit, c.Id);
                }
            }
        }

        // spread_circle 109129114 (circle_warning.act): T1 [CHECK TIME] Warning_Time -> T2 (EX 80 x8 [IMMEDIATE]: Current += 250), T3 ([CHECK TIME]
        //  1000 -> DESTROY), T4 ([CHECK TIME] 80: DISTANCE >= 250, <= clamp(Current/2, 250, 1250), DAMAGE ENABLE, ZPOS <= 150, LAST ATTACKSUCCESS 0
        //  (filters nobody, ENGINE-Q7-HIT 5a), distanceEllipse >= Current/2 - 250 -> APPEND HIT x3)
        void A2ReliveRing(NabelObjective r)
        {
            int S = r.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;
            int t1 = b + A2FirstFire(r.Variant, false);

            if (TickIndex < t1)
            {
                return;
            }

            if (A2Fire(b, r.Variant, false) >= 0)
            {
                r.Counter = 1;
            }

            if (A2Fire(t1, 80, true, true, 8) >= 0)
            {
                r.Hp += 250;
            }

            if (A2Fire(t1, 1000, false) >= 0)
            {
                r.Active = false;
                return;
            } // (DESTROY before T4 in the pass -- reading)
            if (A2Fire(t1, 80, false) < 0)
            {
                return;
            }

            var cp = Anima2Px(r.Position);
            float cur = r.Hp, hi = Math.Max(250f, Math.Min(1250f, cur * .5f)), inner = cur * .5f - 250f;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2DamageEnable(p) || A2Z(p) > 150)
                {
                    continue;
                }

                var pp = Anima2Px(p.Position);
                int d = A2Dist(cp, pp);

                if (d < 250 || d > hi)
                {
                    continue;
                }

                float dx = cp.x - pp.x, dy = (cp.y - pp.y) / .29f;

                if ((float)Math.Sqrt(dx * dx + dy * dy) < inner)
                {
                    continue; // distanceEllipse (ENGINE-Q7-EXPR 1-6)
                }

                for (int h = 0; h < 3; h++)
                {
                    A2Hit(p, Anima2LowBonus, Anima2ReliveRingHit, r.Id);
                }
            }
        }

        // ---- low 1 Cube_Line: manager 109129071 ----
        void A2LineManagerSpawn(float x, float y)
        {
            var m = A2Spawn(NabelObjectiveKind.Anima2LineManager, x, y, 0, Anima2LowI[A2IFacing], -1); // USE MY DIRECTION
            m.Counter = 80;
            m.Variant = 400;
            m.Hp = 200; // ON_SET_ACTION_SETTING distance 80; SET_changetime 400 / floatingheight 200
        }

        void A2LineManager(NabelObjective m)
        {
            int S = m.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1, k;

            if ((k = A2Fire(b, 100, true, true, 9)) >= 0)
            { // T1: two antimatter, then distance += 150
                var mp = Anima2Px(m.Position);
                int f = m.Direction;
                A2LineCubeSpawn(mp.x + f * (m.Counter + 75), mp.y + 30, f, 1, k);
                A2LineCubeSpawn(mp.x + f * m.Counter, mp.y - 30, f, 2, k);
                m.Counter += 150;
            }

            if (A2Fire(b, 500, true, false, 1) >= 0)
            {
                m.Required = 1; // T2: the two BOX warnings (y +-220, 1500 x 300, 2200 + 50)
            }

            int t3 = b + A2FirstFire(2700, true);

            if (A2Fire(b, 2700, true, false, 1) >= 0)
            {
                m.Required = 2;
                Emit("Anima2LowScreen", m.Position, 2, -1);
            } // T3: SHAKING 1 700, T4..T7 ON
            if ((k = A2Fire(t3, 200, true, true, 3)) >= 0)
            { // T4..T7: the facing's two rows
                Emit("Anima2LineStrike", m.Position, k + 1, -1);
                var mp = Anima2Px(m.Position);
                int f = m.Direction;

                foreach (int dy in new[] { 220, -220 })
                {
                    float rx = mp.x, ry = mp.y + dy, tx = f < 0 ? -mp.x : mp.x; // PARENT OFFSET 0 +-220; TARGET POS (-x | x, y +-220)
                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (!A2DamageEnable(p) || A2Z(p) > 100)
                        {
                            continue;
                        }

                        if (A2InRect(rx, ry, tx, ry, 1500, 300, Anima2Px(p.Position)))
                        {
                            A2Hit(p, Anima2LowBonus, Anima2LineRowHit, m.Id);
                        }
                    }
                }
            }

            if (A2Fire(b, 4000, true) >= 0)
            {
                m.Active = false; // T8
            }
        }

        void A2LineCubeSpawn(float x, float y, int f, int mode, int pair)
        {
            var c = A2Spawn(NabelObjectiveKind.Anima2LineCube, x, y, 0, f, -1);
            c.Variant = mode;
            c.Counter = mode == 1 ? 200 : 230;
            c.Hp = 400;
            c.Required = pair;
            A2ObjMove(c, c.Position, c.StartHeight + c.Counter, 420, true, 0); // basic ON SET: [TIME] 420 OFFSET 0 0 floatingheight ACCEL
        }

        // antimatter 109129072: basic (EX changetime -> mode 2 custom_00 / mode 1 custom_04) -> [FRAME] 14 -> custom_01 / custom_05 -> EX 1300 ->
        //  custom_02 (DEST (x + 80, y - 60, 0)) / custom_06 (DEST (x - 80, y + 60, 0)) [TIME] 200 ACCEL NEXT BEHAVIOR -> custom_03: boom, EX 150 x3
        //  more booms at (x + target_x, y + target_y), EX 1000 -> DESTROY. No hit (presentation only, spec 4).
        void A2LineCube(NabelObjective c)
        {
            if (A2ObjMoveStep(c))
            {
                A2Set(c, 4);
                Emit("Anima2LineCubeBoom", c.Position, 0, -1);
                return;
            }

            int S = c.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1, k;

            switch (c.State)
            {
                case 0:
                    if (A2Fire(b, (int)c.Hp, true) >= 0)
                    {
                        A2Set(c, c.Variant == 2 ? 1 : 5);
                    }

                    break;
                case 1:
                case 5:
                    if (A2At(S, 840))
                    {
                        A2Set(c, c.State + 1);
                    }

                    break;
                case 2:
                case 6:
                    if (A2Fire(b, 1300, true) >= 0)
                    {
                        var p = Anima2Px(c.Position);
                        bool up = c.State == 2;
                        A2Set(c, up ? 3 : 7);
                        A2ObjMove(c, A2W(p.x + (up ? 80 : -80), p.y + (up ? -60 : 60)), 0, 200, true, A2ONext);
                    }
                    break;
                case 4:
                    if ((k = A2Fire(b, 150, true, false, 3)) >= 0)
                    {
                        var p = Anima2Px(c.Position);
                        int s = k + 1;
                        float tx = 10 + (c.Variant == 2 ? 15 : -15) * s, ty = 25 + (c.Variant == 2 ? -45 : 45) * s;
                        Emit("Anima2LineCubeBoom", A2W(p.x + tx, p.y + ty), s, -1);
                    }
                    if (A2Fire(b, 1000, true) >= 0)
                    {
                        c.Active = false;
                    }

                    break;
            }
        }

        // antimatter_laser 109129073 at the boss + 90 (its facing), ARG 400 110
        void A2LineLaserSpawn(float x, float y, int f)
        {
            var l = A2Spawn(NabelObjectiveKind.Anima2LineLaser, x, y, 0, f, -1);
            l.Hp = 400;
            l.Counter = 110;
            A2ObjMove(l, l.Position, l.StartHeight + 110, 420, true, 0); // INTERPOLATION TIME 420 OFFSET 0 0 110 ACCEL
        }

        void A2LineLaser(NabelObjective l)
        {
            A2ObjMoveStep(l);
            int S = l.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            switch (l.State)
            {
                case 0:
                    if (l.Hp > 100 && A2Fire(b, (int)l.Hp, true) >= 0)
                    {
                        A2Set(l, 1);
                    }

                    break; // changetime > 100 && EX changetime -> custom_00
                case 1:
                    if (A2At(S, 840))
                    {
                        A2Set(l, 2);
                    }

                    break; // [FRAME] 14 -> custom_01
                case 2:
                    if (A2Fire(b, 1700, true) >= 0)
                    {
                        A2Set(l, 3);
                        Emit("Anima2LaserShot", l.Position, 0, -1);
                    }
                    break; // EX 1700 -> custom_02
                case 3:
                    { // custom_02: T1 EX 100 [IMMEDIATE] (repeating): IS IN RECT 1800 x 135, PARENT OFFSET -300 0, TARGET POS (+-x, y); T2 EX 450 -> custom_03
                        if (A2Fire(b, 100, true, true) >= 0)
                        {
                            var lp = Anima2Px(l.Position);
                            int f = l.Direction;
                            float rx = lp.x + (f > 0 ? -300 : 300), tx = f < 0 ? -lp.x : lp.x;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (!A2DamageEnable(p))
                                {
                                    continue;
                                }

                                if (A2InRect(rx, lp.y, tx, lp.y, 1800, 135, Anima2Px(p.Position)))
                                {
                                    A2Hit(p, Anima2LowBonus, Anima2LineLaserHit, l.Id);
                                }
                            }
                        }

                        if (A2Fire(b, 450, true) >= 0)
                        {
                            A2Set(l, 4);
                        }

                        break;
                    }
                case 4:
                    if (A2Fire(b, 1000, true) >= 0)
                    {
                        l.Active = false;
                    }

                    break; // custom_03 EX 1000 -> DESTROY
            }
        }

        // ---- low 2 Cube_Survive ----
        // f15: WHICH PLAYER >= 2 -> GET TARGET RANDOM 2 -> ME CREATE_BIG_CUBE_2 (modes 0, 1), CK CREATE_BIG_CUBE_TARGET (mode 5 on each);
        //  == 1 -> RANDOM 1 -> _3 (modes 0, 1, 2) + mode 5; else _4 (modes 0..3)
        void A2SurviveMasks()
        {
            int alive = A2AliveCount(), f = Anima2LowI[A2IFacing];
            PlayerState[] picked = alive >= 2 ? A2RandomPlayers(2) : alive == 1 ? A2RandomPlayers(1) : new PlayerState[0];
            int fixedCount = alive >= 2 ? 2 : alive == 1 ? 3 : 4;
            float[] fx = { 139, 1375, 139, 1375 }, fy = { 310, 499, 499, 310 };

            for (int m = 0; m < fixedCount; m++)
            {
                var o = A2Spawn(NabelObjectiveKind.Anima2SurviveMask, fx[m], fy[m], 0, f, -1);
                o.Variant = m;
                o.Hp = .5f;
            }

            foreach (var p in picked)
            {
                var pp = Anima2Px(p.Position);
                var o = A2Spawn(NabelObjectiveKind.Anima2SurviveMask, pp.x, pp.y, 0, f, p.Id);
                o.Variant = 5;
                o.Hp = .5f;
            }
        }

        static double A2MaskScale(int n)
        {
            double s = .5;

            for (int i = 0; i < n; i++)
            {
                s += .01;
            }

            return s;
        } // o:scale += 0.01 in doubles (50 steps reach 1.0000000000000004)
        void A2SurviveMask(NabelObjective o)
        {
            if (o.Variant == 5 && o.Counter == 0)
            {
                var p = A2Player(o.OwnerId);

                if (p != null)
                {
                    o.Position = p.Position;
                }
            } // FOLLOWING TARGET 1 1 0 until SET MOVE PARENT
            A2ObjMoveStep(o);
            int S = o.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (o.State == 0)
            { // basic T0 EX 100 [IMMEDIATE]: SET DIRECTION LEFT, OBJECT SCALE UPDATE, SET CUSTOM ACTION 1 (mode 5) / 0
                if (A2Fire(b, 100, true, true) >= 0)
                {
                    o.Direction = -1;
                    A2Set(o, o.Variant == 5 ? 2 : 1);
                    A2SurviveMaskOnSet(o);
                }

                return;
            }

            int n = o.Required % 1000;
            bool t0 = o.Required < 1000;

            if (t0 && A2Fire(b, 50, false) >= 0)
            {
                n++;
                o.Required = n;
                o.Hp = (float)A2MaskScale(n);
            } // T0 [CHECK TIME] 50: SCALE_UP
            if (A2Fire(b, 100, false) >= 0 && A2MaskScale(n) >= 1.0 && o.Required < 1000)
            {
                o.Required = n + 1000; // T1 [CHECK TIME] 100 + scale >= 1.0: T0 OFF, OBJECT SCALE CANCEL
            }

            if (o.State == 2 && o.Counter == 0 && A2Fire(b, 4000, true, false, 1) >= 0)
            {
                o.Counter = 1;
                Emit("Anima2SurviveMaskStop", o.Position, o.Id, -1);
            } // T3 EX 4000: SET MOVE PARENT (released)
        }

        // Circle / Parent ON SET ACTION: SIMPLE WARNING CIRCLE(s) (600 / 4800 + 100; Parent also 498 / 4000 + 100) following the mask, big cube
        //  109129078 POS 0 0 MAP 500 FOLLOWING TARGET 1 1 0; Circle T3: [TIME] 3600 OFFSET (rr, rr, 0) UNIFORM USE MY DIRECTION BASE STOP MOVE UNABLE POS
        void A2SurviveMaskOnSet(NabelObjective o)
        {
            var mp = Anima2Px(o.Position);
            var c = A2Spawn(NabelObjectiveKind.Anima2SurviveCube, mp.x, mp.y, 500, o.Direction, -1);
            c.Counter = o.Id;
            c.Direction = (NextRandom() % 2u) == 0 ? -1 : 1; // basic ON SET: SET DIRECTION RANDOM (then SET SPEED Z AXIS -38)
            if (o.State != 1)
            {
                return;
            }

            int ox, oy;

            if (o.Variant == 0)
            {
                ox = A2Rr(-800, -1400);
                oy = A2Rr(120, 180);
            }
            else if (o.Variant == 1)
            {
                ox = A2Rr(800, 1400);
                oy = A2Rr(-120, -180);
            }
            else if (o.Variant == 2)
            {
                ox = A2Rr(-800, -1400);
                oy = A2Rr(-120, -180);
            }
            else
            {
                ox = A2Rr(800, 1400);
                oy = A2Rr(120, 180);
            }

            A2ObjMove(o, A2W(mp.x + (o.Direction > 0 ? ox : -ox), mp.y + oy), o.StartHeight, 3600, false, A2OStop);
        }

        // bigcube 109129078: basic (SET SPEED Z -38 px/s, EX 4800 -> custom_00) -> custom_00 ([TIME] 80 DEST (x, y, 0) ACCEL NEXT BEHAVIOR) ->
        //  custom_01 (ON SET: CIRCLE AREA DIAMETER 600 -> APPEND HIT (BigCube.atk); EX 100: the hide check) -> custom_02 (boss _1 f14)
        void A2SurviveCube(NabelObjective c)
        {
            int S = c.StateStartTick;

            if (c.State == 0)
            {
                var m = A2ById(c.Counter);

                if (m != null)
                {
                    c.Position = m.Position; // FOLLOWING TARGET 1 1 0
                }

                if (TickIndex <= S)
                {
                    return;
                }

                c.StartHeight = 500f - 38f * (TickIndex - S) / 60f;

                if (A2Fire(S + 1, 4800, true) >= 0)
                {
                    A2Set(c, 1);
                    A2ObjMove(c, c.Position, 0, 80, true, A2ONext);
                }

                return;
            }

            if (c.State == 1)
            {
                if (A2ObjMoveStep(c))
                {
                    A2SurviveLand(c);
                }

                return;
            }

            if (c.State == 2 && TickIndex > S && A2Fire(S + 1, 100, true) >= 0)
            {
                A2SurviveHide(c);
            }
        }

        void A2SurviveLand(NabelObjective c)
        {
            A2Set(c, 2);
            Emit("Anima2SurviveLand", c.Position, c.Id, -1);
            Emit("Anima2LowScreen", c.Position, 2, -1);
            var cp = Anima2Px(c.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2InMap(p))
                {
                    continue;
                }

                if (A2Dist(cp, Anima2Px(p.Position)) <= 300)
                {
                    A2Hit(p, Anima2BigCubeBonus, Anima2SurviveLandHit, c.Id);
                }
            } // WHICH ENEMY + DIAMETER 600
        }
        static readonly int[] A2HidePoly = { 140, 120, -75, 180, -140, -13, 70, -65 };

        // IS IN POINT AREA (ENGINE-Q7-MOVE 3): points relative to the cube, x mirrored when it faces left, y = trunc(0.29 y), even-odd
        static bool A2InHidePoly(Vector2 cubePx, int dir, Vector2 p)
        {
            int n = A2HidePoly.Length / 2;
            bool inside = false;

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float xi = cubePx.x + (dir < 0
                    ? -A2HidePoly[2 * i]
                    : A2HidePoly[2 * i]),
                    yi = cubePx.y - (int)(-.29f * A2HidePoly[2 * i + 1]);
                float xj = cubePx.x + (dir < 0
                    ? -A2HidePoly[2 * j]
                    : A2HidePoly[2 * j]),
                    yj = cubePx.y - (int)(-.29f * A2HidePoly[2 * j + 1]);

                if ((yi > p.y) != (yj > p.y) && p.x < xi + (p.y - yi) * (xj - xi) / (yj - yi))
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        // T4: WHICH PLAYER in the polygon == 1 -> SET ALPHA, IMPROVED INVINCIBLE 150 (user decision: invincible); > 1 -> SUPER DAMAGE push +
        //  IMPROVED INVINCIBLE 0 REMOVE ALL
        void A2SurviveHide(NabelObjective c)
        {
            var cp = Anima2Px(c.Position);
            var I = Anima2LowI;
            var inside = new System.Collections.Generic.List<PlayerState>();

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (A2InMap(p) && A2InHidePoly(cp, c.Direction, Anima2Px(p.Position)))
                {
                    inside.Add(p);
                }
            }

            if (inside.Count == 1)
            {
                var p = inside[0];

                if (c.Variant != p.Id + 1)
                {
                    Emit("Anima2SurviveHide", c.Position, c.Id, p.Id);
                }

                c.Variant = p.Id + 1;
                p.Invulnerable = Math.Max(p.Invulnerable, .15f);

                if (p.Id >= 0 && p.Id < 4)
                {
                    I[A2IInv + p.Id] = TickIndex + MsTicks(150);
                }

                return;
            }

            c.Variant = 0;

            if (inside.Count < 2)
            {
                return;
            }

            foreach (var p in inside)
            {
                var away = p.Position - c.Position;

                if (away.sqrMagnitude < .0001f)
                {
                    away = new Vector2(p.Id % 2 == 0 ? -1 : 1, 0);
                }

                p.Position = ArenaMove(
                    p.Position,
                    c.Position + away.normalized * (AnimaSurviveCubeHalf.x + 34f / Anima2PxX)); // the v61 kind-2 push reading
                if (p.Id >= 0 && p.Id < 4 && I[A2IInv + p.Id] > TickIndex)
                {
                    float left = (I[A2IInv + p.Id] - TickIndex) * FixedStep;

                    if (p.Invulnerable <= left + .0001f)
                    {
                        p.Invulnerable = 0;
                    }

                    I[A2IInv + p.Id] = 0;
                } // REMOVE ALL (the cube's own invincibility)
                Emit("Anima2SurvivePush", p.Position, c.Id, p.Id);
            }
        }

        // attack_9 manager 109129087: EX 400 [IMMEDIATE] x2 (left / right half, z 700), EX 1500 [IMMEDIATE] two random players (POS 0 0 MAP 700)
        void A2SurviveManager(NabelObjective m)
        {
            int S = m.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            if (A2Fire(b, 400, true, true) >= 0)
            {
                int x = A2Rr(100, 646), y = A2Rr(228, 515);
                A2SurviveBombSpawn(m, x, y, -1);
            }

            if (A2Fire(b, 400, true, true) >= 0)
            {
                int x = A2Rr(846, 1493), y = A2Rr(228, 515);
                A2SurviveBombSpawn(m, x, y, -1);
            }

            if (A2Fire(b, 1500, true, true) >= 0)
            {
                foreach (var p in A2RandomPlayers(2))
                {
                    var pp = Anima2Px(p.Position);
                    A2SurviveBombSpawn(m, pp.x, pp.y, p.Id);
                }
            }
        }

        // antimatter 109129088: basic ON SET: a big cube (109129078) within [DISTANCE] < 300 -> DESTROY, else custom_00 (SET MOVE PARENT WITH AXIS:
        //  the player's antimatter stops following at once)
        void A2SurviveBombSpawn(NabelObjective m, float x, float y, int owner)
        {
            var o = A2Spawn(NabelObjectiveKind.Anima2SurviveBomb, x, y, 700, m.Direction, owner);
            o.Hp = A2Rr(220, 300);
            o.Variant = owner >= 0 ? 1 : 0;
            var op = Anima2Px(o.Position);

            for (int i = 0; i < EldirObjects.Count; i++)
            {
                var c = EldirObjects[i];

                if (c.Active && c.Kind == NabelObjectiveKind.Anima2SurviveCube && A2Dist(op, Anima2Px(c.Position)) < 300)
                {
                    o.Active = false;
                    return;
                }
            }

            A2Set(o, 1);
        }

        void A2SurviveBomb(NabelObjective o)
        {
            if (A2ObjMoveStep(o))
            {
                A2SurviveBombBoom(o);
                return;
            } // custom_05 [NEXT BEHAVIOR] 1 -> custom_06
            int S = o.StateStartTick;

            if (TickIndex <= S)
            {
                return;
            }

            int b = S + 1;

            switch (o.State)
            {
                case 1:
                    if (A2At(S, 840))
                    {
                        A2Set(o, 2);
                    }

                    break; // custom_00 [FRAME] 14 -> custom_01 (ON SET: SIMPLE WARNING CIRCLE scale, 1500 + 50, at itself)
                case 2:
                    if (A2Find(NabelObjectiveKind.Anima2SurviveManager) != null && A2Fire(b, 1400, true) >= 0)
                    {
                        A2Set(o, 6);
                        A2ObjMove(o, o.Position, 0, 200, true, A2ONext);
                    }
                    break; // manager + EX 1400 -> custom_05
                case 7:
                    if (A2Fire(b, 1500, false) >= 0)
                    {
                        o.Active = false;
                    }

                    break; // custom_06 [CHECK TIME] 1500 -> DESTROY
            }
        }

        // custom_06 ON SET: CIRCLE AREA DIAMETER o:scale + ZPOS <= 15 + IS DAMAGE ENABLE 1 -> APPEND HIT (attack_9 antimatter.atk)
        void A2SurviveBombBoom(NabelObjective o)
        {
            A2Set(o, 7);
            Emit("Anima2SurviveBombBoom", o.Position, o.Id, -1);
            var op = Anima2Px(o.Position);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!A2DamageEnable(p) || A2Z(p) > 15)
                {
                    continue;
                }

                if (A2Dist(op, Anima2Px(p.Position)) <= o.Hp * .5f)
                {
                    A2Hit(p, Anima2LowBonus, Anima2SurviveBombHit, o.Id);
                }
            }
        }
    }
}
