#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // Nabel phase 1 (만들어진 신 나벨), source monster nabel_1phase on map 100012634.
    //  User scope 2026-11-10: one or two source patterns only; the weather system is not built
    //  (c:current_weather stays -1: spears use the "wind" art, bottom explosions the "thunder" art, as their own scripts say).
    //
    // Arena (v109): map 100012634 = 1568 x 840 px, [map tile] grid 98 x 70 cells of 16 x 12 px; value 0 on rows 24..47 and
    //  columns 1..96 -> walkable x 16..1552, y 288..576. Same tiles and map objects as the banish maps 100012635 / 36.
    //  World = source px around (784, 446) like phase 2 (NabelArena.ToWorld), so both forms share one px mapping.
    //  [monster] 109017232 at 780 426, [dungeon start area] 94 442 0 0; nabel_1phase.mob c:nabel_map_center_y 420,
    //  o:const_nabel_height 50.
    //
    // Incoming (v110): proc.act ReadyIncoming ([NAME HIDE ON], [HIDE HP GAUGE] 1, [SET DIRECTION] RIGHT, [CHANGE LAYER] COVER,
    //  [USABLE KEY] locked) -> etc_90.act (39 frames x 70 ms; frame 34 = 2380 ms -> etc_91): black [FLASH SCREEN] 0 / 5000 / 150
    //  (COVER, id 500), cut scene Etc_90_01.ani at the UI centre (2680 ms), camera object incomingfocuscamera.
    //  etc_91.act (IncomingIngame_57.ani + 61 sub layers, 6560 ms): frame 0 flash off + cut scene deleted + camera action 1
    //  (camera at the boss - 200 px, zoom 1.2); frame 9 (620 ms) action 2 (camera slides back down over frames 0-1 of its
    //  160 ms dummy clip, zoom 1.0 in 100 ms from its frame 1); frame 24 (1450) zoom 0.9 / 100 ms; frame 25 (1550) keys released,
    //  layer NORMAL; frame 37 (3030) zoom 0.8 / 150 ms ACCEL; frame 45 (4230) wind BottomWaveFire_08 / _07; frame 46 (4310)
    //  zoom 1.0 / 100 ms + INOUT RADIAL BLUR 560 ms; frame 47 (4470) name and HP gauge shown; frame 52 (5110) camera destroyed
    //  (o:restore_time 500); frame 56 (6510) -> weather change (not built).
    //  The start tick is not stored: it is NabelTransitionUntil - NabelP1IncomingLockTicks (the transition ends at the key release).
    //
    // proc.act SELECT_NORMAL_PATTERN: attack 14 / 18 / 27 / 28 / 36, never the previous one. Built here: 28 and 36.
    //
    // attack_28.act (Attack_28.ani 24 frames x 120 ms) -- falling spears (v107):
    //  - one play throws 4 spears, at frame 0 and at getCurrentBaseAniFrameDelay(0, 2 / 4 / 6); each goes to the party seat
    //    drawn from a fresh random order of the seats 0..3 (o:playerNumArr, dead players included); a seat with nobody in it
    //    throws at c:mapCenterX + rr(-300,300), c:mapCenterY + rr(-50,50) instead (mapCenterX() 784, mapCenterY() 420).
    //  - frame 15 (1800 ms) rewinds the action; o:att_28_repeat_max 3 -> three plays, and the last play sets
    //    o:att_28_is_parrying (violet = parry) for its spears.
    //  - dropspear.obj: hovers at the target + rr(-100,100) px, rr(300,350) px up. Its marker (dropspearchaser) follows the
    //    target's floor position for chase_time (1800 ms; 2500 for the seatless spear, which does not follow), shows a
    //    SIMPLE WARNING circle of hit_dist*2 = 300 px for warning_time 2500 ms (plus a gauge-less copy of 300 * chase / warning),
    //    then the spear flies to the marker during Shoot frame 0 (120 ms) and Destroy.act hits everyone with
    //    distanceEllipse <= 150 and z < 30 for its first two frames (200 ms). attackobject/attackinfo/atk.atk NabelSpear_*:
    //    [damage bonus new] 130, [damage reaction] damage, push 350, lift 150.
    //
    // attack_36.act (Attack_36.ani: frames 0-2 120 ms, then 80 ms) -- bottom explosion grid (v109):
    //  - frame 0: [SET DIRECTION] TO MAP XPOS 760, move frames 0-2 (360 ms, ACCEL) to 780, c:nabel_map_center_y, height 50.
    //  - frame 6 (600 ms): four attackobjectmaker (start_index 5 = MakeVerticalLine.act) at 500 px ahead, y -150 / -50 / 50 / 150.
    //    Each makes a bottomexp.obj (scale 0.7, uid -1, is_long 1) at its own place and 200 / 400 / 600 px back, 100 ms apart
    //    -> a 4 x 4 grid, columns appearing front to back.
    //  - bottomexp: Start ani 300 ms -> LongLoop ani 2400 ms -> Exp ani (PillarExThunder_12, 16 frames x 60 ms + 180):
    //    [ATTACK CIRCLE] -210 -58 -50 408 107 397 on frames 2..5 (120..360 ms), [OBJECT SCALE] 0.7; Exp frame 0 [SHAKING] 8 500.
    //    No SIMPLE WARNING: the object's own animation is the cue. passiveobject/attackinfo/atk.atk BottomExp_*:
    //    [damage bonus new] 140, [damage reaction] down, push 100, lift 100. Not a parry attack (is_purple 0).
    //  - frame 35 (2920 ms): back step 50 px.
    //
    // Assumptions (not readable from the data): getCurrentBaseAniFrameDelay(0, n) = time at which frame n starts;
    //  distanceEllipse = the same floor metric as the phase-2 domes (y-axis rate 0.29); z < 30 = the sim's jump-dodge height;
    //  [ATTACK CIRCLE] x y z w h d = an ellipse inscribed in the w x h floor box (height 397 * 0.7 px: a jump does not clear it);
    //  the four players do not stand on one point at the start (28 px apart; the source start area is a single point).
    public partial class RaidSimulation
    {
        public const int NabelP1SpearRounds = 3, NabelP1SpearsPerRound = 4;
        public const float NabelP1SpearRoundSeconds = 1.8f,
            NabelP1SpearStepSeconds = .24f,
            NabelP1SpearWarnSeconds = 2.5f,
            NabelP1SpearFlySeconds = .12f,
         NabelP1SpearChaseSeconds = 1.8f,
            NabelP1SpearHitPx = 150f,
            NabelP1SpearHitSeconds = .2f,
            NabelP1SpearBonus = 130f;
        public const string NabelP1SpearTag = "NabelElP1Spear", NabelP1SpearParryTag = "NabelElP1SpearParry", NabelP1GridTag = "NabelP1Grid";

        public static bool NabelP1SpearZone(AttackZone z) => z != null
            && !z.FromPlayer
            && z.Tag != null
            && z.Tag.StartsWith(NabelP1SpearTag, StringComparison.Ordinal);

        public static bool NabelP1GridZone(AttackZone z) => z != null && !z.FromPlayer && z.Tag == NabelP1GridTag;
        public bool NabelPhase1Active => IsNabel && NabelStage == 2 && NabelBossPhase == 1 && !NabelCorridor;
        // ---- incoming ----
        public const float NabelP1IncomingCutSeconds = 2.38f, NabelP1IncomingReleaseSeconds = 1.55f, NabelP1IncomingBodySeconds = 6.56f;
        public const int NabelP1IncomingLockTicks = 236; // (2380 + 1550) ms
                                                         // Seconds since the incoming started, or -1 when it is not this fight's incoming (fixtures that jump straight into phase 1).
        public float NabelP1IncomingAge(float tick)
        {
            if (!NabelPhase1Active || NabelTransitionUntil < NabelP1IncomingLockTicks)
            {
                return -1;
            }

            float age = (tick - (NabelTransitionUntil - NabelP1IncomingLockTicks)) * FixedStep;
            return age < 0 || age > NabelP1IncomingCutSeconds + NabelP1IncomingBodySeconds + .6f ? -1 : age;
        }
        // ---- arena: map 100012634 ----
        // 2026-12-08: movable area / points from DungeonRooms (Tools/GenerateDungeonRooms.py; original values unchanged, edits in Data/DungeonOverrides).
        public static readonly float NabelP1MinX = DungeonRooms.NabelPhase1.MinX, NabelP1MaxX = DungeonRooms.NabelPhase1.MaxX,
            NabelP1MinY = DungeonRooms.NabelPhase1.MinY, NabelP1MaxY = DungeonRooms.NabelPhase1.MaxY,
            NabelP1CenterX = DungeonRooms.NabelPhase1.PointX("center"), NabelP1CenterY = DungeonRooms.NabelPhase1.PointY("center");
        public static readonly float NabelP1BossX = DungeonRooms.NabelPhase1.PointX("boss"), NabelP1BossY = DungeonRooms.NabelPhase1.PointY("boss"),
            NabelP1StartX = DungeonRooms.NabelPhase1.PointX("start"), NabelP1StartY = DungeonRooms.NabelPhase1.PointY("start");
        public const float NabelP1BossHeight = 50f;

        public static Vector2 NabelP1Clamp(Vector2 w)
        {
            if (DungeonRooms.NabelPhase1.Multi)
            {
                DungeonRooms.NabelPhase1.Nearest(NabelArena.Px(w.x), NabelArena.Py(w.y), out float mx, out float my);
                return NabelArena.ToWorld(mx, my);
            }

            float x = Math.Max(
                NabelP1MinX,
                Math.Min(NabelP1MaxX, NabelArena.Px(w.x))),
                y = Math.Max(NabelP1MinY, Math.Min(NabelP1MaxY, NabelArena.Py(w.y)));
            return NabelArena.ToWorld(x, y);
        }

        void PlaceNabelPhase1()
        {
            Boss.Position = Map(NabelP1BossX, NabelP1BossY);
            NabelBossZ = NabelP1BossHeight;
            NabelBossFacing = -1;
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            NabelBodyClip = -1;
            NabelBodyClipTick = TickIndex;

            foreach (var p in Players)
            {
                p.Position = Map(NabelP1StartX + 28f * p.Id, NabelP1StartY);
            }

            ResetNabelP1Weather(); // 2026-11-21 weather system (RaidSimulation.NabelWeather.cs)
        }

        // ---- attack_28: falling spears ----
        // Zone fields used by the spear (a Circle, so HalfSize / Offset / SourceAction are free):
        //  TargetId = followed player (-1: seatless), Offset.x = hover offset px, Offset.y = hover height px,
        //  HalfSize = hover floor point (world), SourceAction = 1 once the spear exists.
        //  Recovery .76 s keeps the zone until the hit burst (SpearHitWind 960 ms) has played; it deals nothing after the 200 ms window.
        float BeginNabelP1Spears()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 1;
            Boss.PatternName = "만들어진 신 나벨 · 낙하하는 창 (마지막 보라 창은 Tab 패링)";
            PlayNabelP1Body(P1BodyAttack + 28); // round 6 body
            for (int r = 0; r < NabelP1SpearRounds; r++)
            {
                int[] seat = { 0, 1, 2, 3 };

                for (int i = 3; i > 0; i--)
                {
                    int j = (int)(NextRandom() % (uint)(i + 1));
                    int t = seat[i];
                    seat[i] = seat[j];
                    seat[j] = t;
                }

                for (int k = 0; k < NabelP1SpearsPerRound; k++)
                {
                    bool parry = r == NabelP1SpearRounds - 1;
                    float delay = r * NabelP1SpearRoundSeconds + k * NabelP1SpearStepSeconds;
                    var target = Players.Find(p => p.Id == seat[k] && !p.Departed);
                    var z = Circle(
                        Vector2.zero,
                        NabelP1SpearHitPx * NabelPx,
                        NabelP1SpearWarnSeconds + NabelP1SpearFlySeconds,
                        NabelP1SpearHitSeconds,
                        .76f,
                        Bonus(NabelP1SpearBonus),
                        parry ? NabelP1SpearParryTag : NabelP1SpearTag);
                    z.GroundOnly = true;

                    if (parry)
                    {
                        z.GuardCue = 2;
                    }

                    float height = 300 + (int)(NextRandom() % 51);

                    if (target != null)
                    {
                        z.TargetId = target.Id;
                        z.Center = target.Position;
                        z.Offset = new Vector2((int)(NextRandom() % 201) - 100, height);
                    }
                    else
                    {
                        // CREATE_DROP_SPEAR_RANDOM_POS, then Create_Target_Ramdom: marker at the spear + rr(-100,100), rr(-30,30)
                        var spear = Map(NabelP1CenterX + (int)(NextRandom() % 601) - 300, NabelP1CenterY + (int)(NextRandom() % 101) - 50);
                        z.TargetId = -1;
                        z.HalfSize = spear;
                        z.Offset = new Vector2(0, height);
                        z.SourceAction = 1;
                        z.Center = Px(spear, (int)(NextRandom() % 201) - 100, (int)(NextRandom() % 61) - 30);
                    }

                    AddEnemy(z, delay, ref end);
                }
            }

            Emit("NabelP1Spears", Boss.Position, NabelP1SpearRounds, -1);
            return end;
        }
        // ---- attack_36: bottom explosion grid ----
        public const float NabelP1GridStartSeconds = .3f,
            NabelP1GridLoopSeconds = 2.4f,
            NabelP1GridHitDelaySeconds = .12f,
            NabelP1GridHitSeconds = .24f,
            NabelP1GridExpSeconds = 1.08f,
         NabelP1GridScale = .7f,
            NabelP1GridBonus = 140f;
        public static readonly int[] NabelP1GridRowsPx = { -150, -50, 50, 150 };

        float BeginNabelP1Grid()
        {
            float end = 0;
            Boss.ActionSequence++;
            Boss.ActionElapsed = 0;
            Boss.ActionDuration = 1;
            Boss.PatternName = "만들어진 신 나벨 · 바닥 폭발 격자 (줄 사이로 회피)";
            PlayNabelP1Body(P1BodyAttack + 36); // round 6 body
            NabelMovePlan = Array.Empty<float>();
            nmStart = -1;
            int dir = BossPx < 760f ? 1 : -1; // SET DIRECTION TO MAP XPOS 760
            PlanAt(0, 0, 3, dir, 0, 0, false);
            PlanAt(0, 360, 2, 780, NabelP1CenterY, NabelP1BossHeight, true);
            PlanAt(2920, 3000, 1, -50, 0, 0, true); // ToCenter f0-2, BackStep f35
                                                    // ATTACK CIRCLE -210 -58 -50 408 107 397 at OBJECT SCALE 0.7: floor box centre (-6, -4.5) px, half 204 x 53.5 px
            float hx = 204f * NabelP1GridScale, hy = 53.5f * NabelP1GridScale, cx = -6f * NabelP1GridScale, cy = -4.5f * NabelP1GridScale;

            for (int row = 0; row < 4; row++)
            {
                for (int k = 0; k < 4; k++)
                {
                    float x = 780 + dir * (500 - 200 * k), y = NabelP1CenterY + NabelP1GridRowsPx[row];
                    var z = Ellipse(Map(x + dir * cx, y + cy), new Vector2(
                        hx * NabelPx,
                        hy * NabelPy), NabelP1GridStartSeconds + NabelP1GridLoopSeconds + NabelP1GridHitDelaySeconds, NabelP1GridHitSeconds,
                     NabelP1GridExpSeconds - NabelP1GridHitDelaySeconds - NabelP1GridHitSeconds, Bonus(NabelP1GridBonus), NabelP1GridTag);
                    z.Offset = new Vector2(
                        dir * cx * NabelPx,
                        -cy * NabelPy); // object origin = Center - Offset (the art is drawn at the origin)
                    z.Facing = dir;
                    AddEnemy(z, .6f + .1f * k, ref end);
                }
            }

            Emit("NabelP1Grid", Boss.Position, dir, -1);
            return end;
        }

        // Every combat tick of phase 1: the boss follows its move plan; spear markers follow their players until chase_time and
        // each spear takes its hover point when it appears.
        void UpdateNabelP1Spears()
        {
            if (!NabelPhase1Active)
            {
                return;
            }

            UpdateNabelDashPlan();
            UpdateNabelP1Weather(); // 2026-11-21 weather pick / change / HP 70-30 levels / snow area (RaidSimulation.NabelWeather.cs)
            foreach (var z in Zones)
            {
                if (!NabelP1SpearZone(z) || z.TargetId < 0)
                {
                    continue;
                }

                var p = Players.Find(q => q.Id == z.TargetId);

                if (p == null)
                {
                    continue;
                }

                if (z.Age < NabelP1SpearChaseSeconds && p.RoomId == z.RoomId)
                {
                    z.Center = p.Position;
                }

                if (z.SourceAction == 0 && z.Age >= 0)
                {
                    z.SourceAction = 1;
                    z.HalfSize = Px(z.Center, z.Offset.x, 0);
                }
            }
        }
    }
}
