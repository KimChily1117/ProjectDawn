#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v74 (user: 나벨 2페이즈 속성 사이클). Source nabel_2phase proc.act / *_p_change.act / *pattern*select.act:
    //  normal difficulty picks fire or ice first (rr(1,2)) and plays the other one second; each mode runs
    //  p_change (weather change, move to centre) -> normal patterns -> 25 s middle -> 50 s clear -> 100 s main;
    //  a cleared main -> 15 s groggy (main_groggy_*, TIME 15000) -> mainpatternend -> next mode.
    // Dome warnings follow domeattackat.obj: red = dodge, violet (is_return_attack) = parry (Tab).
    // fire_normal_0 follows its ACT frame timeline (100 ms frames assumed); the other patterns are Dawn
    // approximations built from the source objects (dome, ring, heat area, custom parry) until each is reviewed.
    public partial class RaidSimulation
    {
        public const int NabelFire = 1, NabelIce = 2;
        // Fire_P_Change.ani 5050 ms; fire_normal_N.ani 10000/10000/11000/13000 ms; [cooltime] 40000; [think term] 200.
        public const int NabelThinkTicks = 12, NabelNormalCooltimeTicks = 2400;
        public static readonly int[] NabelNormalActionTicks = { 600, 600, 660, 780 };
        public int[] NabelNormalReadyTick = new int[4];
        public int NabelActionEndTick, NabelNextThinkTick;
        public const int NabelModeChangeTicks = 303,
            NabelMiddleAtTicks = 1500,
            NabelClearAtTicks = 3000,
            NabelMainAtTicks = 6000,
            NabelMainWindowTicks = 1200,
            NabelMainGroggyTicks = 900;
        // Offline review only (never serialized; live and tests keep the source 25/50/100 s): compresses the milestones.
        public float NabelCycleTimeScale = 1f;
        public int NabelReviewForceNormal = -1; // review / test only (never serialized): always pick this normal pattern when it is ready
                                                // 2026-11-20 USER DECISION (round 2, "첫 주기를 줄여 보이게"; project tempo rule): a phase-2 form lasts ~30-35 s and the middle alone
                                                //  runs 15 s+ (BalanceTests full-run), so in the FIRST element mode the clear (정화) starts as soon as the mode starts and the main follows
                                                //  as soon as the boss is idle again (milestones 0); the middle is left to the second mode, which keeps the source 25 / 50 / 100 s.
                                                //  SourceFirstMainWait (tests) keeps the source timing for the first mode too.
        bool NabelShortFirstCycle => NabelModeCount == 0 && !SourceFirstMainWait;
        float CycleScale => NabelCycleTimeScale * (NabelShortFirstCycle ? 0f : 1f);
        int MiddleAt => (int)(NabelMiddleAtTicks * CycleScale);
        int ClearAt => (int)(NabelClearAtTicks * CycleScale);
        int MainAt => (int)(NabelMainAtTicks * CycleScale);
        public const float NabelDomeRadius = 3.2f, NabelRingInner = 4.8f, NabelRingOuter = 9.6f, NabelMainBarrier = .06f;
        public int NabelMode,
            NabelModeCount,
            NabelModeStartTick = -1,
            NabelModeChangeUntil,
            NabelModeStage,
            NabelNextNormalTick,
            NabelMainStartTick = -1,
            NabelLastNormal = -1;
        public long NabelMainStartHp; // 2026-12-11 integer enemy HP
        // Source body action shown by clients: 0-3 fire_normal_N, 4 fire_middle_0, 5 fire_clear, 6 fire_p_change, 7 fire groggy.
        public int NabelBodyClip = -1, NabelBodyClipTick;

        void PlayNabelBody(int clip)
        {
            NabelBodyClip = clip;
            NabelBodyClipTick = TickIndex;
        }

        public bool NabelElementCycleActive => IsNabel
            && NabelStage == 2
            && NabelBossPhase == 2
            && !NabelCorridor
            && Mode == EncounterMode.Fighting
            && !NabelSecondIncomingActive; // 2026-12-07 not during incoming_second (RaidSimulation.NabelIncomingSecond.cs)
        public static string NabelModeName(int mode) => mode == NabelFire ? "불" : mode == NabelIce ? "얼음" : "-";
        public int NabelModeElapsed => NabelModeStartTick < 0 ? 0 : TickIndex - NabelModeStartTick;

        void ResetNabelElementCycle()
        {
            NabelBodyClip = -1;
            NabelBodyClipTick = 0;
            NabelMode = NabelModeCount = NabelModeStage = 0;
            NabelModeStartTick = NabelMainStartTick = NabelLastNormal = -1;
            NabelModeChangeUntil = NabelNextNormalTick = 0;
            NabelMainStartHp = 0;
            NabelActionEndTick = NabelNextThinkTick = 0;
            NabelNormalReadyTick = new int[4];
            NabelClearBranchTick = NabelClearParrier = -1;
            NabelClearQ = NewClearQ();
            NabelCastStartTick = -1;
            NabelCastTicks = NabelCastColor = NabelCastName = 0;
            ResetNabelFireNormal3();
            ResetNabelFireMiddle();
            ResetNabelFireMain2();
            ResetNabelFireMain0();
            ResetNabelBanish();
            ResetNabelClearSphere();
        }

        // Called every combat tick from UpdateNabelMechanics while Nabel's second form fights.
        void UpdateNabelElementCycle()
        {
            _patternRemaining = 1e6f; // the cycle owns Nabel's phase-2 schedule
            UpdateNabelDashPlan();
            UpdatePendingCores();
            UpdateNabelClear();
            UpdateNabelClearSuccess();
            UpdateNabelFireNormal3();
            UpdateNabelFireMiddle();
            UpdateNabelFireMain2();
            UpdateNabelFireMain0();

            if (TickIndex < BossMoveUntil)
            {
                var delta = BossMoveTarget - Boss.Position;

                if (delta.magnitude > .01f)
                {
                    Boss.Position += delta.normalized * Mathf.Min(delta.magnitude, FixedStep * BossMoveSpeed);
                }
            }

            if (NabelMode == 0)
            {
                BeginNabelModeChange(NabelReviewForceMain >= 0 ? NabelFire : (int)(NextRandom() % 2) + 1);
                return;
            }

            if (TickIndex < NabelModeChangeUntil)
            {
                return;
            }

            if (NabelModeStartTick < 0)
            {
                NabelModeStartTick = TickIndex;
                NabelModeStage = 0;
                NabelActionEndTick = TickIndex;
                NabelNextThinkTick = TickIndex;

                for (int i = 0; i < 4; i++)
                {
                    NabelNormalReadyTick[i] = TickIndex; // [init cooltime] 0
                }

                Boss.PatternName = "무지의 악 나벨 · " + NabelModeName(NabelMode) + " 모드";
                Emit("NabelModeStart", Boss.Position, NabelMode, -1);
            }

            if (NabelMechanicVulnerable)
            { // main groggy: the clock resumes after it, then the next element
                if (NabelModeStage == 4 && TickIndex >= NabelVulnerableUntilTick - 1)
                {
                    NextNabelMode();
                }

                return;
            }

            if (NabelModeStage == 3)
            {
                UpdateNabelMain();
                return;
            }

            // Source: the boss acts only when idle (proc triggers check IS TARGET STATE 0); the AI thinks every
            // [think term] 200 ms and picks, with equal weight 100, a fire_normal_N whose 40 s cooltime is over (fireaction.lua).
            if (TickIndex < NabelActionEndTick || TickIndex < NabelNextThinkTick)
            {
                return;
            }

            NabelNextThinkTick = TickIndex + NabelThinkTicks;
            int e = NabelModeElapsed;

            if (NabelReviewForceMain >= 0 && NabelModeStage < 2)
            {
                NabelModeStage = 2; // review / test only: straight to the main pattern
            }

            if (NabelModeStage == 0 && NabelShortFirstCycle)
            {
                NabelModeStage = 1; // 2026-11-20: the first mode skips its middle (see CycleScale)
            }

            if (NabelModeStage == 0 && e >= MiddleAt)
            {
                NabelModeStage = 1;
                BeginNabelMiddle();
                return;
            }

            if (NabelModeStage == 1 && e >= ClearAt)
            {
                NabelModeStage = 2;
                BeginNabelClearStart();
                return;
            } // v95: ATTACK 33 clearstart.act (10700 ms) leads into fire_clear
            if (NabelModeStage == 2 && e >= MainAt)
            {
                NabelModeStage = 3;
                BeginNabelMain();
                return;
            }

            var ready = Enumerable.Range(0, 4).Where(i => TickIndex >= NabelNormalReadyTick[i]).ToArray();

            if (ready.Length == 0)
            {
                return;
            }

            int pick = ready[(int)(NextRandom() % (uint)ready.Length)];

            if (NabelReviewForceNormal >= 0 && TickIndex >= NabelNormalReadyTick[NabelReviewForceNormal])
            {
                pick = NabelReviewForceNormal; // review / test only
            }

            NabelLastNormal = pick;
            NabelNormalReadyTick[pick] = TickIndex + NabelNormalCooltimeTicks;
            BeginNabelNormal(pick);
            NabelActionEndTick = TickIndex + NabelNormalActionTicks[pick];
        }

        void BeginNabelModeChange(int mode)
        {
            NabelMode = mode;
            NabelModeStartTick = -1;
            PlayNabelBody(6);
            NabelModeChangeUntil = TickIndex + NabelModeChangeTicks;
            NabelModeStage = 0;
            NabelMainStartTick = -1;
            Zones.RemoveAll(z => !z.FromPlayer
                && z.RoomId == BossRoom
                && z.Tag != null
                && z.Tag.StartsWith("NabelEl", StringComparison.Ordinal));
            ResetNabelFireNormal3();
            ResetNabelFireMiddle();
            ResetNabelFireMain2();
            ResetNabelFireMain0();
            BossMoveUntil = TickIndex + 60;
            BossMoveTarget = Map(784, 446); // p_change: MOVE_CENTER
            Boss.PatternName = "무지의 악 나벨 · " + NabelModeName(mode) + " 속성 전환";
            Emit("NabelModeChange", Boss.Position, mode, -1);
        }

        void NextNabelMode()
        {
            NabelModeCount++;
            BeginNabelModeChange(NabelMode == NabelFire ? NabelIce : NabelFire);
        }

        string ElTag(string kind) => "NabelEl" + (NabelMode == NabelIce ? "Ice" : "Fire") + kind;
        // Damage: source [damage bonus new] scaled by the user rule 150 -> 21 (dome).
        public const float NabelDamagePerBonus = 21f / 150f;

        static float Bonus(float b) => b * NabelDamagePerBonus;
        float ElDamage => Bonus(150);

        // v94: the boss only sees the players of its own map (WHICH PLAYER); when everybody is banished the old pick stays as a fallback.
        PlayerState RandomAlive()
        {
            var alive = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom).ToArray();

            if (alive.Length == 0)
            {
                alive = Players.Where(p => p.Hp > 0 && !p.Departed).ToArray();
            }

            return alive.Length == 0 ? null : alive[(int)(NextRandom() % (uint)alive.Length)];
        }

        AttackZone Dome(Vector2 at, float tell, bool parry, float delay, ref float end, float radius = NabelDomeRadius)
        {
            var z = Circle(at, radius, tell, .12f, .35f, ElDamage, ElTag(parry ? "DomeParry" : "Dome"));

            if (parry)
            {
                z.GuardCue = 2;
            }

            AddEnemy(z, delay, ref end);
            return z;
        }

        AttackZone Ring(Vector2 at, float tell, float delay, ref float end)
        {
            var z = Circle(at, NabelRingOuter, tell, .15f, .35f, ElDamage, ElTag("Ring"));
            z.Shape = ZoneShape.Donut;
            z.InnerRadius = NabelRingInner;
            AddEnemy(z, delay, ref end);
            return z;
        }
        // ---- source geometry: map px 1:1 -> Dawn world (x 56 px/unit, y 32 px/unit), map 100012638 (user: 원작 크기) ----
        const float NabelPx = 1f / 56f, NabelPy = 1f / 32f;

        static float NR(float diameterPx) => diameterPx * .5f * NabelPx;

        Vector2 Px(Vector2 at, float dx, float dy) => new Vector2(at.x + dx * NabelPx, at.y - dy * NabelPy);

        static Vector2 Map(float px, float py) => NabelArena.ToWorld(px, py);

        Vector2 RandPx(Vector2 at, int rx, int ry) => Px(
            at,
            (int)(NextRandom() % (uint)(2 * rx + 1)) - rx,
            (int)(NextRandom() % (uint)(2 * ry + 1)) - ry);
        // gravitycoreat (start 1000 ms, then CREATE_CORE_LINE_GENERATOR) -> corelinegenerator:
        //  mode 0: CHECK TIME EX 50 x4 IMMEDIATE, angle += 90 before each line; mode 4: angle += 45 on set, then 20 ms x3, angle -= 120.
        // Each gravitycorelineat (scale 0.7): start 1000 ms -> loop line_wait -> endwait 1440 ms -> end: frames 0,1,2 (260 ms)
        //  CHECK RECT INTERSECTION TO DAMAGEBOX 1800 x 40 at o:angle. [damage bonus new] 200.
        public const float NabelLineLengthPx = 1800f, NabelLineWidthPx = 40f;

        // The core a line zone starts from (the zone box is the ray's middle).
        public static Vector2 NabelLineOrigin(AttackZone z)
        {
            double rad = z.RotationDegrees * Math.PI / 180;
            float half = z.HalfSize.x * 56f;
            return new Vector2(z.Center.x - (float)Math.Cos(rad) * half / 56f, z.Center.y - (float)Math.Sin(rad) * half / 32f);
        }

        void CoreAt(Vector2 at, int mode, float angle, float lineWaitMs, float delay, ref float end)
        {
            int lines = mode == 4 ? 3 : 4;

            for (int i = 0; i < lines; i++)
            {
                float a = mode == 4 ? angle + 45 - 120 * (i + 1) : angle + 90 * (i + 1), spawn = delay + (mode == 4 ? .02f * i : .05f * i);
                float hitAt = 1f + lineWaitMs / 1000f + 1.44f;
                // v94: RECT INFO 1800 40 [ANGLE] is measured FROM the core along the angle (a ray), like the building lane
                //  (IS IN RECT AREA 300 80 [ANGLE] 0, one-sided, confirmed on footage) and like the line art, which is drawn from the
                //  origin in one direction only. The generator therefore makes 4 rays 90 deg apart (mode 0) or 3 rays 120 deg apart (mode 4).
                //  Until v93 the box was centred on the core (+-900), which doubled the 3-ray mode into 6 arms.
                a = (a % 360f + 360f) % 360f;

                if (a == 0f)
                {
                    a = 360f;
                }

                double rad = a * Math.PI / 180;
                var mid = new Vector2(
                    at.x + (float)Math.Cos(rad) * NabelLineLengthPx * .5f * NabelPx,
                    at.y + (float)Math.Sin(rad) * NabelLineLengthPx * .5f * NabelPy);

                for (int k = 0; k < 3; k++)
                { // end frames 0,1,2 each test the rect
                    var z = Box(
                        mid,
                        new Vector2(NabelLineLengthPx * .5f * NabelPx, NabelLineWidthPx * .5f * NabelPy),
                        hitAt + .26f * k,
                        .05f,
                        .05f,
                        Bonus(200),
                        ElTag(k == 0 ? "Line" : "LineHit"));
                    z.RotationDegrees = a;
                    AddEnemy(z, spawn, ref end);
                }
            }
        }

        // generator mode 0: ARC RING warnings (40 deg, outer cv2 / inner cv3, TIME 1000) every 100 ms x9, cv0 += 40 first;
        //  from 1000 ms ATTACK_TRIGGER every 100 ms x9: cv3/2 < DISTANCE < cv2/2 and CHECK ANGLE cv4 (+=40) width 40,
        //  y-axis rate 0.29. [damage bonus new] 200.
        void FireGeneratorAt(Vector2 at, float outerPx, float innerPx, float delay, ref float end)
        {
            for (int k = 1; k <= 9; k++)
            {
                var z = Circle(at, NR(outerPx), 1f, .05f, .1f, Bonus(200), ElTag("Arc"));
                z.Shape = ZoneShape.Donut;
                z.InnerRadius = NR(innerPx);
                z.RotationDegrees = 40 * k;
                z.AngleDegrees = 40;
                AddEnemy(z, delay + .1f * k, ref end);
            }
        }
        // ---- boss motion: INTERPOLATION MOVE TARGET / TELEPORT on the shared tick ----
        // Entry (8 floats): start tick, end tick, kind (0 teleport abs, 1 offset in facing dir, 2 dest abs, 3 set facing),
        // x, y (map px; offsets: +x = facing, +y = map down), z (px: teleport/dest absolute, offset relative), accel (0/1).
        public float[] NabelMovePlan = Array.Empty<float>();
        public float BossMoveSpeed = 14f, NabelBossZ;
        public int NabelBossFacing = -1;
        public float nmFromX, nmFromY, nmFromZ, nmToX, nmToY, nmToZ;
        public int nmStart = -1, nmEnd, nmAccel;

        int MsTick(float ms) => TickIndex + (int)Math.Round(ms / 1000f / FixedStep);

        void PlanAt(float startMs, float endMs, int kind, float x, float y, float z, bool accel)
        {
            var l = NabelMovePlan.ToList();
            l.AddRange(new[] { (float)MsTick(startMs), (float)MsTick(endMs), kind, x, y, z, accel ? 1f : 0f, 0f });
            NabelMovePlan = l.ToArray();
        }

        void UpdateNabelDashPlan()
        {
            for (int i = 0; i + 7 < NabelMovePlan.Length; i += 8)
            {
                if (NabelMovePlan[i + 7] > 0 || TickIndex < (int)NabelMovePlan[i])
                {
                    continue;
                }

                NabelMovePlan[i + 7] = 1;
                int kind = (int)NabelMovePlan[i + 2];
                float x = NabelMovePlan[i + 3], y = NabelMovePlan[i + 4], z = NabelMovePlan[i + 5];
                float px = NabelArena.Px(Boss.Position.x), py = NabelArena.Py(Boss.Position.y);

                if (kind == 3)
                {
                    NabelBossFacing = x < 0 ? -1 : 1;
                    continue;
                }

                if (kind == 0)
                {
                    Boss.Position = Map(x, y);
                    NabelBossZ = z;
                    Emit("NabelTeleport", Boss.Position, 0, -1);
                    continue;
                }

                nmFromX = px;
                nmFromY = py;
                nmFromZ = NabelBossZ;
                nmStart = (int)NabelMovePlan[i];
                nmEnd = Math.Max(nmStart + 1, (int)NabelMovePlan[i + 1]);
                nmAccel = (int)NabelMovePlan[i + 6];

                if (kind == 1)
                {
                    nmToX = px + x * NabelBossFacing;
                    nmToY = py + y;
                    nmToZ = NabelBossZ + z;
                }
                else
                {
                    nmToX = x;
                    nmToY = y;
                    nmToZ = z;
                }
            }

            if (nmStart >= 0)
            {
                float t = Math.Min(1f, (TickIndex - nmStart) / (float)(nmEnd - nmStart));

                if (nmAccel == 1)
                {
                    t *= t; // ACCEL: from rest
                }

                Boss.Position = Map(nmFromX + (nmToX - nmFromX) * t, nmFromY + (nmToY - nmFromY) * t);
                NabelBossZ = nmFromZ + (nmToZ - nmFromZ) * t;

                if (TickIndex >= nmEnd)
                {
                    nmStart = -1;
                }
            }

            if (NabelMovePlan.Length > 0 && nmStart < 0)
            {
                bool all = true;

                for (int i = 7; i < NabelMovePlan.Length; i += 8)
                {
                    all &= NabelMovePlan[i] > 0;
                }

                if (all)
                {
                    NabelMovePlan = Array.Empty<float>();
                }
            }
        }
        float BossPx => NabelArena.Px(Boss.Position.x);
        float BossPy => NabelArena.Py(Boss.Position.y);

        static float PxOf(PlayerState p) => NabelArena.Px(p.Position.x);

        static float PyOf(PlayerState p) => NabelArena.Py(p.Position.y);

        AttackZone DomeAt(Vector2 at, float sizePx, float tell, bool parry, float delay, ref float end, float bonus = 150)
        {
            var z = Circle(at, NR(sizePx), tell, .05f, .1f, Bonus(bonus), ElTag(parry ? "DomeParry" : "Dome"));

            if (parry)
            {
                z.GuardCue = 2;
            }

            AddEnemy(z, delay, ref end);
            return z;
        }

        AttackZone RingAt(Vector2 at, float innerPx, float outerPx, float tell, bool parry, float delay, ref float end)
        {
            var z = Circle(at, NR(outerPx), tell, .05f, .1f, Bonus(250), ElTag(parry ? "RingParry" : "Ring"));
            z.Shape = ZoneShape.Donut;
            z.InnerRadius = NR(innerPx);

            if (parry)
            {
                z.GuardCue = 2;
            }

            AddEnemy(z, delay, ref end);
            return z;
        }

        // gravitycircleat: start 450 ms -> loop wait_time (warning ani at wait-1000) -> end frame 0:
        //  CHECK CIRCLE INTERSECTION TO DAMAGEBOX radius 250 * scale. [damage bonus new] 200.
        void GravityCircleAt(Vector2 at, float waitMs, float scale, float delay, ref float end)
        {
            var z = Circle(at, 250f * scale * NabelPx, (450 + waitMs) / 1000f, .05f, .1f, Bonus(200), ElTag("Gravity"));
            AddEnemy(z, delay, ref end);
        }

        // firebottomexp: expwait ani frames 0-7 = 2100 ms, then exp frame 0: DISTANCE < 160. [damage bonus new] 250.
        // generator mode 3: CREATE PASSIVEOBJECT CIRCLE 7 @300 (0 ms, angle 0), 12 @500 (150 ms, 30), 14 @700 (300 ms, 30),
        //  Y AXIS RATE 0.29, MOVABLE POS ONLY.
        void FireBottomRingsAt(float cx, float cy, float delay, ref float end)
        {
            int[] count = { 7, 12, 14 };
            float[] dist = { 300, 500, 700 }, at = { 0, .15f, .3f }, start = { 0, 30, 30 };

            for (int r = 0; r < 3; r++)
            {
                for (int i = 0; i < count[r]; i++)
                {
                    float a = (start[r] + 360f * i / count[r]) * (float)Math.PI / 180f;
                    var pos = Map(cx + dist[r] * (float)Math.Cos(a), cy + dist[r] * .29f * (float)Math.Sin(a));

                    if (!NabelArena.Walkable(pos))
                    {
                        continue;
                    }

                    var z = Circle(pos, NR(320), 2.1f, .05f, .1f, Bonus(250), ElTag("Pillar"));
                    AddEnemy(z, delay + at[r], ref end);
                }
            }
        }

        // ---- fire_normal_0..3: frame timelines from the source ACT + ANI delays (ms) ----
        float BeginNabelNormal(int index)
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 1;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            PlayNabelBody(index);
            string el = NabelModeName(NabelMode);

            if (index == 0)
            {
                Boss.PatternName = el + " 질주 · 보라 돔 Tab 패링, 붉은 고리는 안쪽으로";
                float[] warnAt = { 700, 3120 },
                    warnTime =
                {
                    1600,
                    2600
                },
                    tpAt = { 1200, 4120 },
                    m0 = { 1700, 5120 },
                    m1 = { 2100, 5520 },
                    m2 = { 2300, 5720 },
                    m2e = { 2340, 5820 };

                for (int w = 0; w < 2; w++)
                {
                    var t = RandomAlive();

                    if (t == null)
                    {
                        return 0;
                    }

                    float wx = PxOf(t) + ((int)(NextRandom() % 201) - 100), wy = PyOf(t) + ((int)(NextRandom() % 67) - 33); // POS rr(-100,100) rr(-33,33)
                    DomeAt(Map(wx, wy), 600, warnTime[w] / 1000f, true, warnAt[w] / 1000f, ref end);
                    bool left = wx <= NabelArena.CenterX; // TELEPORT_WARNING_POS_L/R + SET_DIR
                    PlanAt(tpAt[w], tpAt[w], 3, left ? -1 : 1, 0, 0, false);
                    PlanAt(tpAt[w], tpAt[w], 0, wx + (left ? 200 : -200), wy, 100, false);
                    PlanAt(m0[w], m1[w], 1, -150, 0, 100, false);
                    PlanAt(m1[w], m2[w], 1, -100, 0, 110, true);
                    PlanAt(m2[w], m2e[w], 2, wx, wy, 0, false);
                    // f14 / f34: CREATE_FIRE_GENERATOR (mode 0, 1400/650) + CREATE_GRAVITY_GENERATOR (POS 100,-100; 200, mode 0, rr(15,40), 0)
                    FireGeneratorAt(Map(wx, wy), 1400, 650, m2[w] / 1000f, ref end);
                    float face = left ? -1 : 1;
                    CoreAt(Map(wx + 100 * face, wy - 100), 0, 15 + NextRandom() % 26, 0, m2[w] / 1000f, ref end);
                }

                var c = RandomAlive();
                float cx = PxOf(c), cy = PyOf(c);
                PlanAt(6920, 6920, 0, cx, cy, 0, false);
                DomeAt(Map(cx, cy), 600, 2.1f, true, 6.92f, ref end); // f43 TELEPORT_TARGET + CREATE_TARGET_WARNING
                PlanAt(
                    7320,
                    7620,
                    2,
                    cx - 200 * NabelBossFacing,
                    cy,
                    0,
                    true);                              // f44-46 MOVE_ACCEL target_x - 200
                RingAt(
                    Map(cx, cy),
                    900,
                    1800,
                    2.4f,
                    false,
                    7.62f,
                    ref end);                              // f47 ringattackat (0,2400,0,900,1800)
            }
            else if (index == 1)
            {
                Boss.PatternName = el + " 중력 핵 · 레이저 라인과 붉은 돔 회피, 보라 돔 패링";
                bool toRight = BossPx < NabelArena.CenterX;
                PlanAt(0, 0, 3, toRight ? 1 : -1, 0, 0, false);
                PlanAt(0, 340, 1, -200, 0, 0, true); // f0 SET_DIR, MOVE_BACK f0-3
                PlanAt(690, 840, 1, 200, -50, 0, true);
                PlanAt(940, 1040, 1, 200, 50, 0, false);
                PlanAt(1040, 1530, 1, 200, 0, 0, true);         // MOVE_0 / MOVE_1 / MOVE_2
                                                                // f6 / f9 gravity generators at POS 0,-100 (relative): (0,150,0,60,0) and (0,150,0,15,0); position resolved at fire time
                NabelPendingCores.AddRange(new[] { (float)MsTick(690), 0, -100, 60, 0, 0 });
                NabelPendingCores.AddRange(new[] { (float)MsTick(940), 0, -100, 15, 0, 0 });
                var t1 = RandomAlive();

                if (t1 == null)
                {
                    return 0;
                }

                float bx = PxOf(t1) - 100 * t1.Facing, by = PyOf(t1);                  // f18 TELEPORT TARGET -100
                PlanAt(2040, 2040, 3, PxOf(t1) >= bx ? 1 : -1, 0, 0, false);
                PlanAt(2040, 2040, 0, bx, by, 0, false);
                float f1 = PxOf(t1) >= bx ? 1 : -1;
                DomeAt(
                    Map(bx + 200 * f1, by),
                    600,
                    1.8f,
                    false,
                    2.29f,
                    ref end);                       // f19 CIRCLE_WARNING (0,0,1800) at +200
                float r0 = 15 + NextRandom() % 36, r1 = -(15 + NextRandom() % 36);
                CoreAt(Map(bx + 300 * f1, by - (50 + NextRandom() % 151)), 0, r0, 0, 3.99f, ref end);
                CoreAt(Map(bx - 300 * f1, by + (50 + NextRandom() % 101)), 0, r1, 0, 3.99f, ref end);
                var far = Players.Where(p => p.Hp > 0 && !p.Departed)
                    .OrderByDescending(p => (p.Position - Map(bx, by)).sqrMagnitude)
                    .FirstOrDefault(); // f47 GET TARGET DISTANCE HIGH
                float fx = PxOf(far) - 100 * far.Facing, fy = PyOf(far);
                float f2 = PxOf(far) >= fx ? 1 : -1;
                PlanAt(5335, 5335, 3, f2, 0, 0, false);
                PlanAt(5335, 5335, 0, fx, fy, 0, false);
                DomeAt(
                    Map(fx + 200 * f2, fy),
                    600,
                    2.7f,
                    true,
                    5.46f,
                    ref end);                                                      // f48 CIRCLE_WARNING_0 (0,1,2700)
                float q0 = 15 + NextRandom() % 36, q1 = -(15 + NextRandom() % 36);                                                     // f75 CREATE_FIRE_GENERATOR
                CoreAt(Map(fx + 300 * f2, fy - (50 + NextRandom() % 151)), 0, q0, 0, 8.16f, ref end);
                CoreAt(Map(fx - 300 * f2, fy + (50 + NextRandom() % 101)), 0, q1, 0, 8.16f, ref end);
                FireBottomRingsAt(
                    fx + 200 * f2,
                    fy,
                    8.16f,
                    ref end);                                                             // generator (POS 200,0) mode 3
            }
            else if (index == 2)
            {
                Boss.PatternName = el + " 불의 축제 · 퍼지는 불길 사이로, 보라 돔 패링";
                float rand0 = NextRandom() % 181;                                                                               // f5 rr(0,180)
                var t = RandomAlive();

                if (t == null)
                {
                    return 0;
                }

                float tx = PxOf(t), ty = PyOf(t);
                PlanAt(625, 625, 0, tx, ty, 0, false);          // f6 TELEPORT TARGET 0
                PlanAt(
                    750,
                    1450,
                    1,
                    -150,
                    0,
                    0,
                    true);                                                                           // f7-13 MOVE_SLIDE
                float fc = NabelBossFacing;
                float sx = tx - 150 * fc;                                                                // position after the slide
                GravityCircleAt(Map(sx + 200 * fc, ty), 1570, .6f, 2.05f, ref end);
                GravityCircleAt(Map(sx + 500 * fc, ty), 1870, .8f, 2.15f, ref end); // f20/f21 (z 100/275)
                PlanAt(4070, 4170, 1, 100, 0, 50, false);
                PlanAt(4170, 4370, 1, 100, 0, 20, false);
                PlanAt(4370, 4470, 1, 250, 0, 50, false);
                PlanAt(4570, 5210, 1, 100, 0, 50, false);
                var d = RandomAlive();
                float dx = PxOf(d), dy = PyOf(d);
                DomeAt(Map(dx, dy), 600, 1.14f, true, 4.47f, ref end);            // f45 CREATE_WARNING (0,1,1140)
                PlanAt(5210, 5610, 1, 50, 0, 10, true);
                PlanAt(5610, 5710, 2, dx, dy, 0, false);                                          // f54 MOVE_3, f55 MOVE_4 -> warning
                FireGeneratorAt(Map(dx, dy), 1400, 650, 5.71f, ref end);
                FireGeneratorAt(Map(dx, dy), 1800, 1200, 6.91f, ref end);      // festival 0..3
                FireGeneratorAt(Map(dx, dy), 2200, 1600, 8.01f, ref end);
                FireGeneratorAt(Map(dx, dy), 2600, 2000, 9.11f, ref end);
                CoreAt(Map(dx, dy), 4, rand0, 1300, 5.71f, ref end);
                CoreAt(Map(dx, dy), 4, 180 + rand0, 1300, 6.11f, ref end);            // core attacks (0,550,4,..,1300)
                DomeAt(
                    Map(dx, dy),
                    600,
                    2.4f,
                    true,
                    6.71f,
                    ref end);                                                             // f65 DOME_ATTACK (0,1,2400)
            }
            else
            {
                end = BeginFireNormal3(); // RaidSimulation.NabelFireNormal3.cs
            }

            Emit("NabelElementPattern", Boss.Position, NabelMode * 10 + index, -1);
            return end;
        }
        // Cores whose position follows the boss at their creation frame: tick, dx, dy (px, facing-relative), angle, mode, lineWait.
        public System.Collections.Generic.List<float> NabelPendingCores = new System.Collections.Generic.List<float>();

        void UpdatePendingCores()
        {
            for (int i = NabelPendingCores.Count - 6; i >= 0; i -= 6)
            {
                if (TickIndex < (int)NabelPendingCores[i])
                {
                    continue;
                }

                float end = 0;
                CoreAt(
                    Map(BossPx + NabelPendingCores[i + 1] * NabelBossFacing, BossPy + NabelPendingCores[i + 2]),
                    (int)NabelPendingCores[i + 4],
                    NabelPendingCores[i + 3],
                    NabelPendingCores[i + 5],
                    0,
                    ref end);
                NabelPendingCores.RemoveRange(i, 6);
            }
        }
        // ---- 25 s middle: RaidSimulation.NabelFireMiddle.cs ----
        // ---- 50 s clear: fire_clear -- teleport, CENTER WARNING (Clositer_Red, 2000px, 5 s) + custom parrying object (4 s) ----
        //  fire_clear.act (5100 ms): TELEPORT MAP 265 420 150 (dir right), CREATE_CENTER_WARNING CIRCLE 2000 Clositer_Red TIME 5000
        //  (warning only), CREATE_CUSTOM_PARRYING_OBJECT 109126744 at map centre, ARG wait_time 4000.
        //  customparryingobject wait.act: VIOLET warning CIRCLE 280 TIME wait_time; Wait.ani frame 1 (= 4000 ms) hits DISTANCE < 140,
        //  CustomParryingObject.atk [damage bonus new] 200; the first character parrying it is grabbed and sets custom_parrying_ready.
        //  f41 (5000 ms): ready==0 -> group Fire_Clear 1 (fire_clear_0, fail), ready==1 -> Fire_Clear 2 (fire_clear_1, QTE).
        public int NabelClearBranchTick = -1, NabelClearParrier = -1;
        // [TARGET CASTING] [SCREEN GAUGE] 1 [EX GAUGE MODE]: start tick, length, [COLOR] as 0xRRGGBB, name id
        //  (1 = string 9712391, shown as "예정된 멸망" in the footage; 0 = name string not resolved yet).
        public int NabelCastStartTick = -1, NabelCastTicks, NabelCastColor, NabelCastName;

        void NabelCast(float ms, int rgb, int name)
        {
            NabelCastStartTick = TickIndex;
            NabelCastTicks = Math.Max(1, (int)Math.Round(ms / 1000f / FixedStep));
            NabelCastColor = rgb;
            NabelCastName = name;
        }

        void BeginNabelClear()
        {
            float end = 0;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            PlayNabelBody(5);
            Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 · 중앙 보라 원 Tab 패링";
            PlanAt(0, 0, 0, 265, 420, 150, false);
            NabelBossFacing = 1; // TELEPORT MAP 265 420 150, SET DIRECTION RIGHT
            var c = Map(784, 446);
            var warn = Circle(c, NR(2000), 5f, .05f, .2f, 0, ElTag("ClearWarn"));
            AddEnemy(warn, 0, ref end); // CENTER WARNING (no damage)
            var p = Circle(c, NR(280), 4f, .05f, .2f, Bonus(200), ElTag("ClearParry"));
            p.GuardCue = 2;
            AddEnemy(p, 0, ref end);
            NabelClearParrier = -1;
            NabelClearBranchTick = MsTick(5000);
            NabelActionEndTick = int.MaxValue;
            NabelCast(4000, 0xA020F0, 1); // TARGET_CASTING TIME 4000, COLOR 160 32 240
            Emit("NabelElementClear", Boss.Position, NabelMode, -1);
        }

        void UpdateNabelClear()
        {
            if (NabelClearBranchTick < 0 || TickIndex < NabelClearBranchTick)
            {
                return;
            }

            NabelClearBranchTick = -1;
            float end = 0;

            if (NabelClearParrier >= 0)
            {
                BeginNabelClearSuccess(NabelClearParrier);
                return; // fire_clear_1 (RaidSimulation.NabelClearQte.cs)
            }

            // fire_clear_0.act (10100 ms, DEFAULT attack info [damage bonus new] 150):
            //  f2 (100 ms) APPEND_HIT on every non-monster; f0-1 MOVE DEST mapCenterX()-200 centre_y UNIFORM; f2-12 OFFSET 200 ACCEL;
            //  f13 (1200 ms) DomeAttackGenerator mode 0: FireClearExpObject at +0/1800/3400/4800/6000 ms with warning_wait_time
            //  1800/1600/1400/1200/1000 -> VIOLET warning CIRCLE 1700, exp DISTANCE < 850 (parry), [damage bonus new] 250 + burn.
            //  f101 (10000 ms) -> Fire_Clear 3 (fire_clear_2 punches, RaidSimulation.NabelClearQte.cs).
            Boss.PatternName = NabelModeName(NabelMode) + " 예정된 멸망 실패 · 보라 폭발 5연속 패링";
            var all = Box(Map(784, 446), new Vector2(20f, 12f), .1f, .05f, .1f, Bonus(150), ElTag("ClearFailAll"));
            AddEnemy(all, 0, ref end);
            PlanAt(0, 50, 2, 784 - 200, 446, 0, false);
            PlanAt(100, 1200, 1, 200, 0, 0, true);
            int[] at = { 0, 1800, 3400, 4800, 6000 }, wait = { 1800, 1600, 1400, 1200, 1000 };

            for (int i = 0; i < 5; i++)
            {
                DomeAt(Map(784, 446), 1700, wait[i] / 1000f, true, (1200 + at[i]) / 1000f, ref end, 250);
            }

            Emit("NabelElementClearFail", Boss.Position, NabelMode, -1);
            NabelActionEndTick = int.MaxValue;
            NabelClearQ = NewClearQ();
            NabelClearQ[7] = 6;
            NabelClearQ[8] = TickIndex; // f101 (10000 ms) -> fire_clear_2
        }

        // ---- 100 s main: break the barrier (deal NabelMainBarrier of max HP) within 20 s -> 15 s groggy ----
        void BeginNabelMain()
        {
            // v90 / v91: mainpatternselect.act draws o:nabel_phase_2_main_pattern_random_value: 0 -> Fire_Main_0 (ATTACK 6, "죽음의 안식"),
            //  1 -> Fire_Main_2 (ATTACK 43, "재해"). The barrier below remains only for the ice mode.
            if (NabelReviewForceMain == 2)
            {
                BeginNabelFireMain2();
                return;
            }

            if (NabelReviewForceMain == 0)
            {
                BeginNabelFireMain0();
                return;
            }

            if (NabelMode == NabelFire)
            {
                if (NextRandom() % 2 == 0)
                {
                    BeginNabelFireMain0();
                }
                else
                {
                    BeginNabelFireMain2();
                }

                return;
            }

            NabelMainStartTick = TickIndex;
            NabelMainStartHp = Boss.Hp;
            BossMoveUntil = TickIndex + 40;
            BossMoveTarget = new Vector2(0, .3f);
            Boss.PatternName = NabelModeName(NabelMode) + " 메인 패턴 · 20초 안에 결계 파괴";
            Emit("NabelElementMain", Boss.Position, NabelMode, -1);
        }

        public float NabelMainProgress => NabelMainStartTick < 0 || Boss.MaxHp <= 0
            ? 0
            : (float)Math.Max(0d, Math.Min(1d, (double)(NabelMainStartHp - Boss.Hp) / ((double)Boss.MaxHp * NabelMainBarrier))); // 2026-12-11 double (integer HP)

        void UpdateNabelMain()
        {
            if (NabelM2Active || NabelM0Active)
            {
                return;
            }

            if (NabelMainProgress >= 1)
            {
                Zones.RemoveAll(z => !z.FromPlayer
                    && z.RoomId == BossRoom
                    && z.Tag != null
                    && z.Tag.StartsWith("NabelEl", StringComparison.Ordinal));
                NabelModeStage = 4;
                NabelVulnerableUntilTick = TickIndex + NabelMainGroggyTicks;
                NabelMainStartTick = -1;
                PlayNabelBody(7);
                Boss.PatternName = NabelModeName(NabelMode) + " 메인 파훼 · 그로기 15초";
                Emit("NabelElementMainSuccess", Boss.Position, NabelMode, -1);
                return;
            }

            int age = TickIndex - NabelMainStartTick;

            if (age > 0 && age % 240 == 0)
            {
                float end = 0;
                var t = RandomAlive();

                if (t != null)
                {
                    Dome(t.Position, 1.6f, false, 0, ref end, 2.4f);
                }
            }

            if (age >= NabelMainWindowTicks)
            { // failure: whole-arena burst, then the next element anyway
                float end = 0;
                var z = Box(Vector2.zero, new Vector2(9.5f, 3.2f), 1.2f, .2f, .4f, ElDamage * 3, ElTag("MainFail"));
                AddEnemy(z, 0, ref end);
                Boss.PatternName = NabelModeName(NabelMode) + " 메인 실패 · 전체 폭발";
                Emit("NabelElementMainFail", Boss.Position, NabelMode, -1);
                NabelMainStartTick = -1;
                NabelModeStage = 4;
                NabelVulnerableUntilTick = TickIndex + 1;
            }
        }
    }
}
