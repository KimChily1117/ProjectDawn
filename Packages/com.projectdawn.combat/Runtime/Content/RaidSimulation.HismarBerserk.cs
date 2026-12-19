using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-03 Hismar (광룡 히스마) berserk gauge ("광폭" dragon appendage, class BakalHismarBerserkDragonAppendage id 0x737).
    //  * applied per player by hismar proc.act (CHECK TIME EX 100, WHICH ALL MAP PLAYER, player does not yet carry the appendage) with
    //    BASIC DECREASE 0 x5, INFECT 2700, BERSERK DECREASE 600, BURNOUT 10000, ATTACK DAMAGE RATE -50 -25 0 75 125 175, HIT DAMAGE RATE 25 50 75 125 225 250;
    //    state 5 -> 4, state 6 -> 5, state 7 -> 0. The percent scale 0.01 and the ms scale 0.001 are READINGS (미확인, FINDINGS section 3 item 3).
    //  * Combination with other modifiers: MULTIPLY (the code multiplies a protected multiplier field; 미확인 whether the engine adds).
    //  the tag = Research/bakal-original-20261130/cache.pkl scan, dumps under Research/bakal-skasa-impl-20261120/r10 r21 r23):
    //  Per-character timers ([CHECK TIME] n + [WHICH] [CHARACTER] with no [CHECKUP]: every living character of the boss's map -- READING: the other arena map is
    //   a different map, so a player who left through the RoarCenter gate is not fed; 미확인):
    //   * incomming.act (r10/hismar-incoming-last-neut.txt:184-216): frame 17 (4220 ms, Incomming.ani) SET TRIGGER ENABLE 12 ON, CHECK TIME 100 -> +400, until
    //     the action ends (frame 30 = 6040 ms): 18 runs = 7200. proc.act trigger 1 (the appendage) has no [ENABLE] OFF (r10/hismar-proc.txt:66-88), so the
    //     appendage is on from the incoming's start (READING change: it used to be applied when the proc started after the incoming).
    //   * roarcenterloop.act (r21/hismar-roarcenter.txt:536-548): CHECK TIME 100 -> +200 for the whole Loop (2000 per second; the gate-escape is the way out).
    //   * wideexplosionready.act (r21/hismar-wideexplosion.txt:650-664): trigger 2 on at frame 3 (420 ms), off at frame 11 (1540 ms; WideExplosionReady.ani frame
    //     starts 0,140,..), CHECK TIME 100 -> +100: 11 runs = 1100.
    //  On-attack-success objects (one add per hit, the hit rules of the object):
    //   * HismarRoar +1000 (RaidSimulation.HismarRound23.cs R23Hit); HismarRoarGround +350 (r23/hismar-roar.txt:505-527; BlackSmokeWaveBottom_00.ani frames 0..5
    //     [ATTACK BOX]es, CHECK TIME 50 ATTACKRECT RESET; HismarRoarGround.atk is damage-free but ON ATTACK SUCCESS still fires -- READING; 미확인);
    //     HismarRoarShoot +3000 (hismarroarshoot.act, RaidSimulation.BakalVariety.cs).
    //  GaugePlusArea (gaugeplusarea.obj 109109445 / GaugePlus_Area.act, r21/hismar-flycatch.txt:910-964): lives until the base ANI ends (Area_Warning_00.ani 6 frames
    //   = 100+100+1000+100+100+100 = 1500 ms; the act's FRAME 15 destroy is never reached); ON SET ACTION: every character with [DISTANCE] <= 100 -> +75; CHECK TIME
    //   READING: checks at 50 ms .. 1450 ms (29 runs, the 1500 ms one coincides with the destroy). Held in a small array (HismarGp: spawn tick, px x, px y of the
    //   boss's map), not as an EldirObject; since snapshot v93 (2026-12-06) it is sent and drawn (RaidDemoApp.HismarBerserkGauge.cs). Spawners (every one in a pattern that exists in the sim):
    //   * RoarCenterMove frame 5 (1580 ms), RoarShootMoveBack frame 5 (1580 ms), FlyCatchDown frame 9 (520 ms): [CREATE PASSIVEOBJECT CIRCLE] 22 x, DISTANCE 390,
    //     OFFSET 0 0, Y AXIS RATE unset = 0.29 (ENGINE-Q2-MOVE-GEOM section 3: A_i = trunc(i / 22 x 360), x = cx + trunc(cos A x 390), y = cy + trunc(sin A x 390 x 0.29)),
    //     centred on Hismar (Move: the map centre).
    //   * KnockOutMove: CHECK TIME 75 (always on during the move) -> two areas at (boss x, boss y -135) and (boss x, boss y +135).
    //   * WideExplosionDown frame 1 (300 ms): 8 x HismarWideExplosion_Area 109109453 at the explosion + (160 / -160 / 210 / -210, +-80) with ARG 0 / 180 / 90 / 270;
    //     RoarShoot frames 7 / 15 (1860 / 2820 ms): 2 x 109109453 at TARGET 250 +-120 ARG 0. Each lives 800 ms, speed (trunc(2000 cos A), trunc(700 sin A)) px/s
    //     ([SET SPEED] = px/s map axes, x mirrored when the object faces left: ENGINE-Q2-MOVE-GEOM 1-2; the object faces like Hismar), every 40 ms (CHECK TIME 40)
    //     one GaugePlusArea at its position, [MOVABLE POS ONLY]. READING: emissions at 40 .. 760 ms.
    //   * SwingTail frame 3 (1000 ms): HismarSwingTail_Area 109109446 at (-640, 0) behind Hismar, [SET REVOLUTION] around Hismar, radius = the start offset 640,
    //     ELLIPSE_RATE 29, [STARTUP CURRENT POSITION], RPM 125 (Hismar facing left) / -125 (facing right) from swingtail.act, validTime 550 ms, an area every 10 ms
    //     (NOTES [SET REVOLUTION]: angle += RPM x 6 degrees a second, positive = clockwise on screen). READING: emissions at 10 .. 540 ms.
    //   * Chomping: when the small ground explosion (109087026) starts its crash (HismarGroundExplosionSmall.act frame 0): 2 x HismarGroundExplosion_Area 109109449
    //     at +-330 -> HismarExpSmall_Area: [SET REVOLUTION] around the explosion, radius 330, rate .29, RPM o:rpm_area = 80, an area every 30 ms for 400 ms.
    //   * FlyCatch success (flycatchsuccessstart.act frame 0: 3 lines at angle rr(0,120) + 0 / 120 / 240; flycatchsuccessloop.act CHECK TIME EX 800 IMMEDIATE x3: one
    //     line at rr(0,360)): HismarFlyCatch_Area 109109450 at (400, 0) from Hismar: warning 500 ms, then speed (trunc(1500 cos A), trunc(-1500 sin A)) px/s, an area every
    //     40 ms, [MOVABLE POS ONLY], the object ends at 1200 ms. READING: rr(a, b) = a..b inclusive (NextRandom % (b - a + 1)); not the engine's random stream.
    //  2026-12-09 restore round 2 (RaidSimulation.HismarRestore.cs) BUILT: FlyRushReady +200 (frames 5..12, CHECK TIME 100), the GaugePlusArea spawners of Slash
    //   (HismarSlash_Area), JumpAttack (HismarJumpAttack_Area), WhipTail (HismarTailArea_Generator), WingAttack (CIRCLE 22 x 390), Rush (2 per CHECK TIME 100) and
    //   FlyRush (HismarFlyRush_Area_Generator per ground column).
    //  NOT BUILT (their pattern / phase is not in the sim): RoarFront (RoarFrontLoop +50 / old +25, HismarRoarHoleEnd +10000), PhaseShift +450 / +500
    //   and HismarPhaseSecondExplosion +2000 (phase 2), HismarSlash_Bottom_Loop +30 (hismarslash_rush / _bottom are made by no phase-1 act read in restore
    //   round 2), MoveBack (a Rotate.act gacha 10 % branch the sim's turn does not have). FlyCatch's own RESET COUNT 2360 and stone-area resets: not in the
    //   user spec, not built (as before).
    // Resets (RESET COUNT 100): groggy end (neutralize end), RoarCenterLand frame 5 (r21/hismar-roarcenter.txt, Land.ani frame 5 = 915 ms, derived from
    //  the Land INTERPOLATION table: frames 4..7 span 800..1260 ms), player rebirth (ApplyRevives), Hismar death (last.act: appendage removed).
    // 미확인 and left out: HUD gauge image / player-side effect ANI (HUD element id 0x17a), scale constants, boss-side o:berserkDragonGauge.
    public static class HismarBerserkRules
    {
        public const int Max = 60000,
            InfectFrom = 50000,
            Stage = 10000,
            InfectPerSec = 2700,
            BerserkPerSec = 600,
            BurnoutMs = 10000,
            ResetMs = 100,
            RoarHit = 1000,
            LandResetMs = 915;
        // feeders (header)
        public const int CheckMs = 100,
            IncomingAdd = 400,
            IncomingFromMs = 4220,
            LoopAdd = 200,
            WeReadyAdd = 100,
            WeReadyFromMs = 420,
            WeReadyToMs = 1540,
            RoarGroundAdd = 350,
            RoarShootHit = 3000;
        public const int AreaSetAdd = 75, AreaCheckAdd = 25, AreaCheckMs = 50, AreaRange = 100, AreaLifeMs = 1500, AreaMax = 512;
        public const int RingCount = 22,
            RingDist = 390,
            KnockEveryMs = 75,
            WeAreaEveryMs = 40,
            WeAreaLifeMs = 800,
            SwingFrame3Ms = 1000,
            SwingEveryMs = 10,
            SwingLifeMs = 550,
            SmallEveryMs = 30,
            SmallLifeMs = 400;
        public const int FcWarnMs = 500, FcAreaLifeMs = 1200, FcAreaEveryMs = 40, FcLoopStartMs = 440, FcLoopEveryMs = 800, FcLoopCount = 3;
        public const float RingYRate = .29f,
            KnockDy = 135f,
            WeSpeedX = 2000f,
            WeSpeedY = 700f,
            SwingRadius = 640f,
            SwingRpm = 125f,
            SmallRadius = 330f,
            SmallRpm = 80f,
            FcOffsetX = 400f,
            FcSpeed = 1500f;
        public const int RoarGroundResetMs = 50, RoarGroundHitMs = 480;
        public static readonly int[] RoarGroundFrameMs = { 0, 90, 180, 270, 360, 450 };
        // BlackSmokeWaveBottom_00.ani frames 0..5 [ATTACK BOX]es (x y z w h d, z 0..30; Research cache: hismar/passiveobject/roarside/blacksmokewavebottom_00.ani)
        public static readonly short[][] RoarGroundBoxes ={
   new short[]{-250,-70,0,500,140,30},
   new short[]{-240,-135,0,480,270,30, -430,-85,0,860,170,30},
   new short[]{-202,-150,0,400,300,30, -300,-125,0,600,250,30, -500,-85,0,1000,170,30},
   new short[]{-200,-170,0,400,340,30, -400,-135,0,800,270,30, -550,-70,0,1100,140,30},
   new short[]{-200,-200,0,400,400,30, -450,-150,0,900,300,30, -600,-100,0,1200,200,30},
   new short[]{-200,-200,0,400,400,30, -450,-150,0,900,300,30, -600,-100,0,1200,200,30}};
        // WideExplosionDown frame 1: offset x, y, rotate (ARG)
        public static readonly int[] WeDownAreas =
        {
            160,
            80,
            0,
            160,
            -80,
            0,
            -160,
            80,
            180,
            -160,
            -80,
            180,
            210,
            80,
            90,
            -210,
            80,
            90,
            210,
            -80,
            270,
            -210,
            -80,
            270
        };
        public const int StateInfect = 5, StateBerserk = 6, StateBurnout = 7;
        public static readonly float[] AttackRate = { -50f, -25f, 0f, 75f, 125f, 175f };
        public static readonly float[] HitRate = { 25f, 50f, 75f, 125f, 225f, 250f };

        public static int RateIndex(int state) => state <= 4 ? state : state == StateInfect ? 4 : state == StateBerserk ? 5 : 0;
        // 2026-12-03 user guide (not in the data read so far, 미확인 in the engine): while berserk (state 6, the yellow gauge) skill cooldowns x0.7 ("쿨감 30%")
        public const float BerserkCooldownRate = .7f;

        public static float CooldownRate(PlayerState p) => p != null && p.HismarBerserkOn && p.HismarBerserkState == StateBerserk
            ? BerserkCooldownRate
            : 1f;

        public static int StateOf(float gauge) => gauge <= 0f ? 0 : gauge >= InfectFrom ? StateInfect : (int)(gauge / Stage);
    }

    public partial class PlayerState
    {
        // 2026-12-03 Hismar berserk gauge (RaidSimulation.HismarBerserk.cs); scalars only (Clone = MemberwiseClone is enough)
        public bool HismarBerserkOn;
        public float HismarBerserkGauge, HismarBerserkResetFrom;
        public int HismarBerserkState, HismarBerserkBurnoutTick, HismarBerserkResetTick = -1;
    }

    public partial class RaidSimulation
    {
        // stage shown to the player (gauge / 10000, max 4; infect shows 4; berserk 5)
        public int HismarBerserkStageOf(PlayerState p) => p == null || !p.HismarBerserkOn
            ? 0
            : HismarBerserkRules.RateIndex(p.HismarBerserkState);

        bool HismarBerserkLive(PlayerState p) => p != null && p.HismarBerserkOn && HismarRoomActive && !CurrentDragonDead;

        public float HismarBerserkDealt(PlayerState p) => HismarBerserkLive(p)
            ? Math.Max(0f, 1f + HismarBerserkRules.AttackRate[HismarBerserkRules.RateIndex(p.HismarBerserkState)] / 100f)
            : 1f;

        public float HismarBerserkTaken(PlayerState p) => HismarBerserkLive(p)
            ? Math.Max(0f, 1f + HismarBerserkRules.HitRate[HismarBerserkRules.RateIndex(p.HismarBerserkState)] / 100f)
            : 1f;

        public void HismarBerserkAdd(PlayerState p, int n)
        {
            if (p == null || !p.HismarBerserkOn || p.HismarBerserkState >= HismarBerserkRules.StateInfect || p.HismarBerserkResetTick >= 0)
            {
                return;
            }

            p.HismarBerserkGauge = Math.Min(HismarBerserkRules.InfectFrom, p.HismarBerserkGauge + n);
            p.HismarBerserkState = HismarBerserkRules.StateOf(p.HismarBerserkGauge);
        }

        public void HismarBerserkReset(PlayerState p)
        {
            if (p == null || !p.HismarBerserkOn)
            {
                return;
            }

            p.HismarBerserkResetTick = TickIndex;
            p.HismarBerserkResetFrom = p.HismarBerserkGauge;
        }

        void HismarBerserkResetAll()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                HismarBerserkReset(Players[i]);
            }
        }

        // [HISMAR BERSERK DRAGON APPENDAGE OFF] (last.act) / leaving the boss room / encounter reset: the appendage is gone
        void HismarBerserkClearAll()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.HismarBerserkOn = false;
                p.HismarBerserkGauge = p.HismarBerserkResetFrom = 0f;
                p.HismarBerserkState = p.HismarBerserkBurnoutTick = 0;
                p.HismarBerserkResetTick = -1;
            }

            HismarGpN = 0; // the floor areas go with the encounter
        }

        // ---- feeders (header) ----
        // [WHICH] [CHARACTER] timers: every living character of the boss's map (READING, header)
        void HismarFeedAll(int n)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0f && !p.Departed && p.RoomId == BossRoom)
                {
                    HismarBerserkAdd(p, n);
                }
            }
        }

        static int HismarGpTicks(int ms) => (int)Math.Round(ms * 60.0 / 1000.0);
        // GaugePlusArea store: stride 3 = spawn tick, px x, px y (boss map px). A spawn is never earlier than the next tick (the set-action add runs at spawnTick).
        public float[] HismarGp = new float[0];
        public int HismarGpN;

        void HismarGpAt(int tick, float px, float py)
        {
            if (HismarGpN >= HismarBerserkRules.AreaMax)
            {
                return;
            }

            if (tick <= TickIndex)
            {
                tick = TickIndex + 1;
            }

            int need = (HismarGpN + 1) * 3;

            if (HismarGp.Length < need)
            {
                Array.Resize(ref HismarGp, Math.Max(need, Math.Max(48, HismarGp.Length * 2)));
            }

            int b = HismarGpN * 3;
            HismarGp[b] = tick;
            HismarGp[b + 1] = px;
            HismarGp[b + 2] = py;
            HismarGpN++;
        }

        bool HismarGpMovable(float px, float py)
        {
            var g = CurrentDragonGeo;
            return DragonRules.Walkable(g, DragonRules.World(g, px, py));
        }

        // [CREATE PASSIVEOBJECT CIRCLE] 22 x GaugePlusArea, DISTANCE 390, rate 0.29 (header)
        void HismarGpRing(Vector2 cPx)
        {
            int n = HismarBerserkRules.RingCount;

            for (int i = 0; i < n; i++)
            {
                int a = (int)Math.Truncate(i / (double)n * 360.0);
                double r = a * Math.PI / 180.0;
                HismarGpAt(
                    TickIndex,
                    cPx.x + (float)Math.Truncate(Math.Cos(r) * HismarBerserkRules.RingDist),
                    cPx.y + (float)Math.Truncate(Math.Sin(r) * HismarBerserkRules.RingDist * HismarBerserkRules.RingYRate));
            }
        }

        // an object moving at (vx, vy) px/s from p0 that lays an area every periodMs from motionDelayMs on while it lives (< lifeMs); emissions at delay + k x period
        void HismarGpLine(Vector2 p0, float vx, float vy, int startMs, int motionDelayMs, int periodMs, int lifeMs, bool movable)
        {
            for (int k = 1; motionDelayMs + k * periodMs < lifeMs; k++)
            {
                float t = k * periodMs / 1000f;
                float x = p0.x + vx * t, y = p0.y + vy * t;

                if (movable && !HismarGpMovable(x, y))
                {
                    continue;
                }

                HismarGpAt(TickIndex + HismarGpTicks(startMs + motionDelayMs + k * periodMs), x, y);
            }
        }

        // [SET REVOLUTION] emitter (NOTES): centre c, radius r, start angle a0 degrees (y down), rpm (positive = clockwise), ELLIPSE 0.29
        void HismarGpRevolve(Vector2 cPx, float r, float a0, float rpm, int periodMs, int lifeMs)
        {
            for (int k = 1; k * periodMs < lifeMs; k++)
            {
                double a = (a0 + rpm * 6.0 * (k * periodMs / 1000.0)) * Math.PI / 180.0;
                HismarGpAt(
                    TickIndex + HismarGpTicks(k * periodMs),
                    cPx.x + (float)Math.Truncate(Math.Cos(a) * r),
                    cPx.y + (float)Math.Truncate(Math.Sin(a) * r * HismarBerserkRules.RingYRate));
            }
        }

        // HismarWideExplosion_Area 109109453 (ARG rotate): speed (trunc(2000 cos A), trunc(700 sin A)), x mirrored when the object faces left
        void HismarGpWeArea(Vector2 p0, int rot, int dir)
        {
            double r = rot * Math.PI / 180.0;
            float vx = (float)Math.Truncate(HismarBerserkRules.WeSpeedX * Math.Cos(r)),
                vy = (float)Math.Truncate(HismarBerserkRules.WeSpeedY * Math.Sin(r));

            if (dir < 0)
            {
                vx = -vx;
            }

            HismarGpLine(p0, vx, vy, 0, 0, HismarBerserkRules.WeAreaEveryMs, HismarBerserkRules.WeAreaLifeMs, true);
        }

        // WideExplosionDown frame 1 (p0 = the explosion's px)
        void HismarGpWideExplosion(Vector2 p0)
        {
            var a = HismarBerserkRules.WeDownAreas;

            for (int i = 0; i < a.Length; i += 3)
            {
                HismarGpWeArea(new Vector2(p0.x + a[i], p0.y + a[i + 1]), a[i + 2], DragonFacing);
            }
        }

        // RoarShoot frames 7 / 15: TARGET 250 +-120 (x by Hismar's facing), ARG 0
        void HismarGpRoarShoot()
        {
            var b = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            HismarGpWeArea(new Vector2(b.x + DragonFacing * 250f, b.y + 120f), 0, DragonFacing);
            HismarGpWeArea(new Vector2(b.x + DragonFacing * 250f, b.y - 120f), 0, DragonFacing);
        }

        // SwingTail frame 3: the revolving spawner behind Hismar
        void HismarGpSwingTail()
        {
            var b = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            bool facingLeft = DragonFacing < 0;
            HismarGpRevolve(
                b,
                HismarBerserkRules.SwingRadius,
                facingLeft ? 0f : 180f,
                facingLeft ? HismarBerserkRules.SwingRpm : -HismarBerserkRules.SwingRpm,
                HismarBerserkRules.SwingEveryMs,
                HismarBerserkRules.SwingLifeMs);
        }

        // Chomping: the small explosion's crash starts (c = the explosion's px)
        void HismarGpSmallExplosion(Vector2 c)
        {
            HismarGpRevolve(
                c,
                HismarBerserkRules.SmallRadius,
                0f,
                HismarBerserkRules.SmallRpm,
                HismarBerserkRules.SmallEveryMs,
                HismarBerserkRules.SmallLifeMs);
            HismarGpRevolve(
                c,
                HismarBerserkRules.SmallRadius,
                180f,
                HismarBerserkRules.SmallRpm,
                HismarBerserkRules.SmallEveryMs,
                HismarBerserkRules.SmallLifeMs);
        }

        // FlyCatch success: HismarFlyCatch_Area (warning, then a line of areas); fireMs = when the line object is made, relative to now
        void HismarGpFlyCatchLine(Vector2 bossPx, int dir, int angle, int fireMs)
        {
            double r = angle * Math.PI / 180.0;
            float vx = (float)Math.Truncate(HismarBerserkRules.FcSpeed * Math.Cos(r)),
                vy = (float)Math.Truncate(-HismarBerserkRules.FcSpeed * Math.Sin(r));

            if (dir < 0)
            {
                vx = -vx;
            }

            HismarGpLine(
                new Vector2(bossPx.x + dir * HismarBerserkRules.FcOffsetX, bossPx.y),
                vx,
                vy,
                fireMs,
                HismarBerserkRules.FcWarnMs,
                HismarBerserkRules.FcAreaEveryMs,
                HismarBerserkRules.FcAreaLifeMs,
                true);
        }

        void HismarGpFlyCatchSuccess()
        {
            var b = DragonRules.Px(CurrentDragonGeo, Boss.Position);
            int dir = DragonFacing;
            int a0 = (int)(NextRandom() % 121u); // flycatchsuccessstart angleset rr(0, 120)
            HismarGpFlyCatchLine(b, dir, a0, 0);
            HismarGpFlyCatchLine(b, dir, a0 + 120, 0);
            HismarGpFlyCatchLine(b, dir, a0 + 240, 0);

            for (int k = 0; k < HismarBerserkRules.FcLoopCount; k++) // flycatchsuccessloop CHECK TIME EX 800 IMMEDIATE, 2000 ms: runs at 0 / 800 / 1600 of the loop (it starts at 440 ms)
            {
                HismarGpFlyCatchLine(
                    b,
                    dir,
                    (int)(NextRandom() % 361u),
                    HismarBerserkRules.FcLoopStartMs + k * HismarBerserkRules.FcLoopEveryMs);
            }
        }

        // every tick: set-action add (+75) on the spawn tick, +25 every 50 ms until the base ANI ends; DISTANCE <= 100 (trunc(sqrt(dx^2 + trunc(dy / 0.29)^2)))
        void UpdateHismarGaugeAreas()
        {
            int n = HismarGpN;

            if (n == 0)
            {
                return;
            }

            var g = CurrentDragonGeo;
            int life = DragonRules.Ticks(HismarBerserkRules.AreaLifeMs), every = DragonRules.Ticks(HismarBerserkRules.AreaCheckMs), w = 0;

            for (int i = 0; i < n; i++)
            {
                int b = i * 3;
                int age = TickIndex - (int)HismarGp[b];

                if (age >= life)
                {
                    continue;
                }

                if (w != i)
                {
                    int d = w * 3;
                    HismarGp[d] = HismarGp[b];
                    HismarGp[d + 1] = HismarGp[b + 1];
                    HismarGp[d + 2] = HismarGp[b + 2];
                }

                w++;
                bool set = age == 0, check = age > 0 && age % every == 0;

                if (!set && !check)
                {
                    continue;
                }

                var at = new Vector2(HismarGp[b + 1], HismarGp[b + 2]);

                for (int k = 0; k < Players.Count; k++)
                {
                    var p = Players[k];

                    if (p.Hp <= 0f || p.Departed || p.RoomId != BossRoom)
                    {
                        continue;
                    }

                    if (SkasaRules.Distance(DragonRules.Px(g, p.Position), at) <= HismarBerserkRules.AreaRange)
                    {
                        HismarBerserkAdd(p, set ? HismarBerserkRules.AreaSetAdd : HismarBerserkRules.AreaCheckAdd);
                    }
                }
            }

            HismarGpN = w;
        }

        // every tick in the Hismar boss room (UpdateDragon). Apply: proc.act CHECK TIME EX 100 grid is not modelled (applied the tick the proc started; READING)
        void UpdateHismarBerserk()
        {
            if (!HismarRoomActive || CurrentDragonDead || DragonAction == DragonActLast)
            {
                return;
            }

            // proc.act trigger 1 has no [ENABLE] OFF (header): the appendage is applied from the incoming's start (READING change 2026-12-03 round 2)
            bool procOn = (HismarRcProc & HismarRcRules.PStarted) != 0 || DragonAction == DragonActIncoming;

            if (DragonAction == DragonActIncoming)
            { // incomming.act frame 17: trigger 12 on, CHECK TIME 100 -> +400 until frame 30 (6040 ms)
                int e = TickIndex - DragonActionTick - DragonRules.Ticks(HismarBerserkRules.IncomingFromMs);

                if (e > 0
                    && e % DragonRules.Ticks(HismarBerserkRules.CheckMs) == 0
                    && DragonRules.Ms(TickIndex - DragonActionTick) < DragonRules.IncomingMs[DragonRules.Hismar])
                {
                    HismarFeedAll(HismarBerserkRules.IncomingAdd);
                }
            }

            UpdateHismarGaugeAreas();
            float perTick = 1f / 60f; // dt in seconds per tick (DragonRules.Ms: 1000 / 60)
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (!p.HismarBerserkOn)
                {
                    if (procOn && !p.Departed && p.Hp > 0 && (p.RoomId == BossRoom || p.RoomId == HismarSideRoom))
                    {
                        p.HismarBerserkOn = true;
                        p.HismarBerserkGauge = 0f;
                        p.HismarBerserkState = 0;
                        p.HismarBerserkResetTick = -1;
                    }

                    continue;
                }

                if (p.HismarBerserkResetTick >= 0)
                {
                    int dt = TickIndex - p.HismarBerserkResetTick, total = DragonRules.Ticks(HismarBerserkRules.ResetMs);

                    if (dt >= total)
                    {
                        p.HismarBerserkGauge = 0f;
                        p.HismarBerserkState = 0;
                        p.HismarBerserkResetTick = -1;
                    }
                    else
                    {
                        p.HismarBerserkGauge = p.HismarBerserkResetFrom * (1f - dt / (float)total);

                        if (p.HismarBerserkState < HismarBerserkRules.StateInfect)
                        {
                            p.HismarBerserkState = HismarBerserkRules.StateOf(p.HismarBerserkGauge);
                        }
                    }

                    continue;
                }

                switch (p.HismarBerserkState)
                {
                    case HismarBerserkRules.StateInfect: // +2700 / s up to 60000 -> berserk
                        p.HismarBerserkGauge += HismarBerserkRules.InfectPerSec * perTick;
                        if (p.HismarBerserkGauge >= HismarBerserkRules.Max)
                        {
                            p.HismarBerserkGauge = HismarBerserkRules.Max;
                            p.HismarBerserkState = HismarBerserkRules.StateBerserk;
                        }
                        break;
                    case HismarBerserkRules.StateBerserk: // -600 / s down to 50000 -> gauge 0, burnout
                        p.HismarBerserkGauge -= HismarBerserkRules.BerserkPerSec * perTick;
                        if (p.HismarBerserkGauge <= HismarBerserkRules.InfectFrom)
                        {
                            p.HismarBerserkGauge = 0f;
                            p.HismarBerserkState = HismarBerserkRules.StateBurnout;
                            p.HismarBerserkBurnoutTick = TickIndex;
                        }
                        break;
                    case HismarBerserkRules.StateBurnout: // 10 s, then state 0
                        if (TickIndex - p.HismarBerserkBurnoutTick >= DragonRules.Ticks(HismarBerserkRules.BurnoutMs))
                        {
                            p.HismarBerserkState = 0;
                        }

                        break;
                }
            }
        }
    }
}
