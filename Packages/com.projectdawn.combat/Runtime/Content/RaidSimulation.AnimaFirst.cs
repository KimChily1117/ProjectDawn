#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // See Research/anima-phase1-source-20261107. Map fit, damage and circular wave remain Dawn tuning.
        public const float AnimaPickupRadius = .65f, AnimaTargetRadius = 112.5f / 85f;
        public const float AnimaTrackerPixelsX = AnimaLowPxX, AnimaTrackerPixelsY = AnimaLowPxY; // v128: the room is map 100012613 at 1:1
        public const int AnimaTrackerLimitTicks = 900, AnimaTrackerIntroTicks = 269;
        public const int AnimaTrackerRiseTicks = 36, AnimaTrackerLeapTicks = 84, AnimaTrackerImpactTicks = 3;
        public const int AnimaTrackerBreakWaveTicks = 57, AnimaTrackerWaveTicks = 120;

        static Vector2 TrackerMap(float x, float y) => new Vector2((x - 760) / AnimaTrackerPixelsX, (390 - y) / AnimaTrackerPixelsY);

        static float TrackerPixelDistance(Vector2 a, Vector2 b)
        {
            var d = a - b;
            return new Vector2(d.x * AnimaTrackerPixelsX, d.y * AnimaTrackerPixelsY).magnitude;
        }

        float TrackerRandom(float low, float high)
        {
            if (high < low)
            {
                float swap = low;
                low = high;
                high = swap;
            }

            return low + (NextRandom() % 10001) / 10000f * (high - low);
        }

        static void TrackerState(NabelObjective o, int state, int tick, int next)
        {
            o.State = state;
            o.StateStartTick = tick;
            o.NextActionTick = next;
        }

        void BeginAnimaFirstTracker()
        {
            ClearNabelMechanic();
            NabelMechanicKind = 7;
            NabelMechanicStartTick = TickIndex;
            // Timeout tail permits the recovered1300ms wait+1000ms failure burst to finish.
            NabelMechanicEndTick = TickIndex + AnimaTrackerIntroTicks + AnimaTrackerLimitTicks + 180;
            NabelMechanicNextPulse = TickIndex + AnimaTrackerIntroTicks;
            NabelMechanicRequired = 3;
            _patternRemaining = (NabelMechanicEndTick - TickIndex) * FixedStep + 1.5f;
            Boss.PatternName = "곧 소멸이라도 될 것처럼 · 연결된 구체에 추적탄 유도";
            var sequence = new[] { 0, 1, 2 };

            for (int i = 2; i > 0; i--)
            {
                int j = (int)(NextRandom() % (uint)(i + 1));
                int s = sequence[i];
                sequence[i] = sequence[j];
                sequence[j] = s;
            }

            var targets = new[] { TrackerMap(790, 280), TrackerMap(240, 490), TrackerMap(1300, 490) };

            for (int i = 0; i < 3; i++)
            {
                int slot = sequence[i];
                Objective(NabelObjectiveKind.AnimaTarget, targets[slot], -1, 1, 1);
                var target = NabelObjectives.Last();
                target.Variant = slot;
                target.Direction = i;
                target.SpawnTick = TickIndex + 54;
                TrackerState(target, 0, target.SpawnTick, target.SpawnTick + 36);
                target.ArcHeight = 700;
                Objective(NabelObjectiveKind.AnimaPickup, target.Position, -1, 1, 1);
                var pickup = NabelObjectives.Last();
                pickup.Direction = target.Id;
                pickup.Active = false;
                pickup.State = -1;
                Objective(NabelObjectiveKind.AnimaTracker, Boss.Position, -1, 1, 1);
                var tracker = NabelObjectives.Last();
                tracker.Direction = target.Id;
                tracker.Active = false;
                tracker.State = -1;
            }

            Emit("NabelMechanicStart", Boss.Position, 7, -1);
        }

        void SpawnTrackerPickup(NabelObjective target, NabelObjective pickup)
        {
            float distance, angle;

            if (target.Variant == 0)
            {
                distance = TrackerRandom(250, 280);
                angle = TrackerRandom(250, 290);
            }
            else if (target.Variant == 1)
            {
                distance = TrackerRandom(600, 650);
                angle = TrackerRandom(-20, -50);
            }
            else
            {
                distance = TrackerRandom(250, 300);
                angle = TrackerRandom(-170, -180);
            }

            // Source Y is literally sin(degreeToRadian(angle)*0.3), not sin(angle)*0.3.
            var offset = new Vector2(
                distance * (float)Math.Cos(angle * Math.PI / 180) / AnimaTrackerPixelsX,
                -distance * (float)Math.Sin(angle * Math.PI / 180 * .3) / AnimaTrackerPixelsY);
            pickup.Active = true;
            pickup.OwnerId = -1;
            pickup.SpawnTick = TickIndex;
            pickup.Anchor = target.Position;
            pickup.Position = target.Position;
            pickup.Destination = AnimaRoomClamp(target.Position + offset);
            pickup.ArcHeight = TrackerRandom(150, 200);
            pickup.StartHeight = 0;
            TrackerState(pickup, 0, TickIndex, TickIndex + 33); // frame9 *60ms=540ms rounded upward.
        }

        void BeginTrackerLeap(NabelObjective tracker, PlayerState owner)
        {
            tracker.Anchor = tracker.Position;
            tracker.Destination = owner.Position;
            tracker.ArcHeight = TrackerRandom(180, 200);
            TrackerState(tracker, 1, TickIndex, TickIndex + AnimaTrackerLeapTicks);
            float end = 0;
            var hit = Ellipse(
                tracker.Destination,
                new Vector2(112.5f / AnimaTrackerPixelsX, 112.5f / AnimaTrackerPixelsY),
                1.4f,
                .05f,
                .2f,
                16,
                "NabelAnimaTrackerLanding");
            hit.SourceAction = tracker.Id;
            hit.TargetId = owner.Id;
            hit.RoomId = tracker.RoomId;
            AddEnemy(hit, 0, ref end);
            Emit("AnimaTrackerLeap", tracker.Destination, tracker.Id, owner.Id);
        }

        void UpdateAnimaFirstTracker()
        {
            int castStart = NabelMechanicStartTick + AnimaTrackerIntroTicks, deadline = castStart + AnimaTrackerLimitTicks;
            bool timeout = TickIndex >= deadline;

            foreach (var target in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaTarget).ToArray())
            {
                var pickup = NabelObjectives.First(o => o.Kind == NabelObjectiveKind.AnimaPickup && o.Direction == target.Id);
                var tracker = NabelObjectives.First(o => o.Kind == NabelObjectiveKind.AnimaTracker && o.Direction == target.Id);

                if (timeout && target.Progress == 0 && target.State < 4)
                {
                    TrackerState(target, 4, TickIndex, TickIndex + 78);
                    pickup.Active = false;
                    tracker.Active = false;

                    foreach (var z in Zones.Where(z => z.Tag == "NabelAnimaTrackerLanding" && z.SourceAction == tracker.Id).ToArray())
                    {
                        RemoveZone(z);
                    }
                }

                if (target.State == 0 && TickIndex >= target.NextActionTick)
                {
                    int dropTicks = 60 + target.Direction * 6;
                    TrackerState(target, 1, TickIndex, TickIndex + dropTicks);
                    target.StartHeight = 700;
                    // BigSphere_custom_0 (v57): CREATE SIMPLE WARNING CIRCLE SIZE700 Clositer_Red, TIME o:drop_time,
                    // shown while the sphere falls from Z700; BigSphere_custom_1 hits on landing (distance<=350).
                    // Floor-ellipse depth 0.3 as for the split warning; damage 18 is Dawn tuning.
                    float end = 0;
                    var drop = Ellipse(
                        target.Position,
                        new Vector2(350 / AnimaTrackerPixelsX, 350 * AnimaSplitWarningDepthRatio / AnimaTrackerPixelsY),
                        dropTicks * FixedStep,
                        .05f,
                        .2f,
                        18,
                        "NabelAnimaTargetDrop");
                    drop.SourceAction = target.Id;
                    AddEnemy(drop, 0, ref end);
                    drop.RoomId = target.RoomId;
                }
                else if (target.State == 1 && TickIndex >= target.NextActionTick)
                {
                    TrackerState(target, 2, TickIndex, 0);
                    target.StartHeight = 0;
                    SpawnTrackerPickup(target, pickup);
                }
                else if (target.State == 4 && TickIndex >= target.NextActionTick)
                {
                    TrackerState(target, 5, TickIndex, TickIndex + 60);
                    target.Counter = 0;
                    Emit("AnimaTrackerFailedBurst", target.Position, target.Id, -1);
                }
                else if (target.State == 5)
                {
                    // Source fail: CHECK TIME EX200ms,REPEAT5,IMMEDIATE. Original damage formula unresolved.
                    if (target.Counter < 5 && TickIndex >= target.StateStartTick + target.Counter * 12)
                    {
                        target.Counter++;
                        float end = 0;
                        AddEnemy(Box(AnimaRoomCentre, AnimaRoomHalf, 0, .05f, .1f, 10, "NabelAnimaTrackerFailure"), 0, ref end);
                    }

                    if (TickIndex >= target.NextActionTick)
                    {
                        target.Active = false;
                        target.State = 6;
                    }
                }

                if (target.State != 2 || target.Progress > 0)
                {
                    continue;
                }

                var owner = Players.FirstOrDefault(p => p.Id == tracker.OwnerId && p.Hp > 0 && !p.Departed && p.RoomId == tracker.RoomId);

                if (tracker.Active && owner == null)
                {
                    tracker.Active = false;
                    tracker.OwnerId = -1;
                    pickup.Active = false;

                    foreach (var z in Zones.Where(z => z.Tag == "NabelAnimaTrackerLanding" && z.SourceAction == tracker.Id).ToArray())
                    {
                        RemoveZone(z);
                    }

                    // safe_custom_01 removes both; target100ms check recreates the pickup.
                    pickup.NextActionTick = TickIndex + 6;
                    pickup.State = -1;
                }

                if (!pickup.Active && !tracker.Active && pickup.State == -1 && TickIndex >= pickup.NextActionTick)
                {
                    SpawnTrackerPickup(target, pickup);
                }

                if (pickup.Active && pickup.State == 0)
                {
                    float t = Mathf.Clamp(
                        (TickIndex - pickup.StateStartTick) / (float)(pickup.NextActionTick - pickup.StateStartTick),
                        0,
                        1);
                    pickup.Position = pickup.Anchor + (pickup.Destination - pickup.Anchor) * t;

                    if (TickIndex >= pickup.NextActionTick)
                    {
                        pickup.Position = pickup.Destination;
                        TrackerState(pickup, 1, TickIndex, 0);
                    }
                }

                if (pickup.Active && pickup.State == 1)
                {
                    owner = Players.Where(p => p.Hp > 0
                        && !p.Departed
                        && p.RoomId == pickup.RoomId
                        && TrackerPixelDistance(p.Position, pickup.Position) <= 50
                        && !NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaTracker && o.Active && o.OwnerId == p.Id))
                     .OrderBy(p => TrackerPixelDistance(p.Position, pickup.Position)).ThenBy(p => p.Id).FirstOrDefault();

                    if (owner != null)
                    {
                        pickup.Active = false;
                        pickup.OwnerId = owner.Id;
                        TrackerState(pickup, 2, TickIndex, 0);
                        tracker.Active = true;
                        tracker.OwnerId = owner.Id;
                        target.OwnerId = owner.Id;
                        tracker.Position = Boss.Position;
                        tracker.Anchor = Boss.Position;
                        tracker.SpawnTick = TickIndex;
                        tracker.StartHeight = 0;
                        tracker.ArcHeight = 350;
                        TrackerState(tracker, 0, TickIndex, TickIndex + AnimaTrackerRiseTicks);
                        Emit("NabelTrackerClaim", pickup.Position, target.Id, owner.Id);
                    }
                }

                if (!tracker.Active || owner == null)
                {
                    continue;
                }

                if (tracker.State == 0 && TickIndex >= tracker.NextActionTick)
                {
                    tracker.StartHeight = 350;
                    BeginTrackerLeap(tracker, owner);
                }
                else if (tracker.State == 1)
                {
                    float t = Mathf.Clamp((TickIndex - tracker.StateStartTick) / (float)AnimaTrackerLeapTicks, 0, 1);
                    tracker.Position = tracker.Anchor + (tracker.Destination - tracker.Anchor) * t;

                    if (TickIndex >= tracker.NextActionTick)
                    {
                        tracker.Position = tracker.Destination;
                        tracker.StartHeight = 0;
                        TrackerState(tracker, 2, TickIndex, TickIndex + AnimaTrackerImpactTicks);

                        if (TrackerPixelDistance(tracker.Position, target.Position) <= 112.5f)
                        {
                            tracker.Active = false;
                            pickup.Active = false;
                            target.Progress = 1;
                            target.Hp = 0;
                            target.Counter = 0;
                            NabelMechanicProgress++;
                            TrackerState(target, 3, TickIndex, TickIndex + AnimaTrackerBreakWaveTicks + AnimaTrackerWaveTicks);
                            Emit("NabelMechanicProgress", target.Position, NabelMechanicProgress, -1);
                            Emit("NabelObjectiveBroken", target.Position, target.Id, -1);
                        }
                    }
                }
                else if (tracker.State == 2 && TickIndex >= tracker.NextActionTick)
                {
                    BeginTrackerLeap(tracker, owner);
                }
            }

            if (NabelMechanicProgress == 3)
            {
                // Source success: no target remainsETC1. Its break animations and waves continue during groggy.
                ResetNabelCoop();
                NabelMechanicKind = -1;
                NabelVulnerableUntilTick = 0;

                foreach (var z in Zones.Where(z => !z.FromPlayer && z.Tag != "NabelAnimaTrackerWave").ToArray())
                {
                    RemoveZone(z);
                }

                CancelBossProgram();
                PendingPattern = -1;
                PendingPatternTick = 0;
                Boss.Stagger = 0;
                _patternRemaining = .6f + NabelPatternGap;
                Boss.PatternName = "패턴 파훼 · 균열이 열립니다";
                Emit("NabelMechanicSuccess", Boss.Position, 7, -1);
                return;
            }

            if (timeout)
            {
                if (NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaTarget).All(o => o.State >= 6 || o.Progress > 0))
                {
                    NabelMechanicKind = -1;
                    _patternRemaining = NabelPatternGap;
                    Emit("NabelMechanicFailed", Boss.Position, 0, -1);
                }

                return;
            }

            if (TickIndex >= NabelMechanicNextPulse)
            {
                if (NabelMechanicPulse == 0)
                {
                    Boss.Position = Vector2.zero;
                }

                NabelMechanicNextPulse = TickIndex + 120;
                NabelMechanicPulse++;
                float end = 0;

                // attack_6_1: immediatepair/2000ms; X[-600,0]/[0,600],angle60..120,loop1000ms.
                for (int side = 0; side < 2; side++)
                {
                    int pixels = (int)(NextRandom() % 601) + (side == 0 ? -600 : 0);
                    float angle = 60 + NextRandom() % 61;
                    var line = AnimaSlashRules.Create(
                        Boss.Position + new Vector2(pixels / AnimaSlashRules.PixelsPerWorldX, 0),
                        16,
                        angle,
                        1f);
                    AddEnemy(line, NetworkPatternGate ? AnimaSlashRules.NetworkAnnouncementSeconds : 0, ref end);
                }
            }
        }

        // Run once per tick even after success: target child waves outlive the casting action.
        void UpdateAnimaTrackerWaves()
        {
            var targets = NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaTarget).ToArray();

            // 603097 Groogy_0 FRAME4=600ms, then603098 applies the7000ms appendage.
            // Counter bit4 records the transition so replay and reconnect cannot grant it twice.
            if (NabelMechanicKind == -1
                && targets.Length == 3
                && targets.All(o => o.Progress > 0)
                && targets.All(o => (o.Counter & 4) == 0)
                && TickIndex >= targets.Max(o => o.StateStartTick) + 36)
            {
                foreach (var target in targets)
                {
                    target.Counter |= 4;
                }

                NabelVulnerableUntilTick = TickIndex + NabelGroggyTicks;
                Boss.PatternName = "패턴 파훼 · 받는 피해 증가";
            }

            foreach (var target in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaTarget && o.State == 3))
            {
                int age = TickIndex - target.StateStartTick;

                if ((target.Counter & 1) == 0 && age >= 15)
                {
                    target.Counter |= 1;
                    Emit("AnimaTrackerWaveWarning", target.Position, target.Id, -1);
                }

                if ((target.Counter & 2) == 0 && age >= AnimaTrackerBreakWaveTicks)
                {
                    target.Counter |= 2;
                    target.Active = false;
                    float end = 0;
                    var wave = new AttackZone
                    {
                        Center = target.Position,
                        Shape = ZoneShape.Donut,
                        Radius = .01f,
                        InnerRadius = 0,
                        Telegraph = 0,
                        ActiveTime = 2f,
                        Recovery = .05f,
                        Damage = 22,
                        GroundOnly = true,
                        GuardCue = 2,
                        Tag = "NabelAnimaTrackerWave",
                        SourceAction = target.Id,
                        RoomId = target.RoomId
                    };
                    AddEnemy(wave, 0, ref end);
                    Emit("AnimaTrackerWave", target.Position, target.Id, -1);
                }

                if (age >= AnimaTrackerBreakWaveTicks + AnimaTrackerWaveTicks)
                {
                    target.State = 6;
                }
            }

            foreach (var wave in Zones.Where(z => z.Tag == "NabelAnimaTrackerWave"))
            {
                // Recovered20ms increment14.7px. Native distanceEllipse/OBJECT SCALE remains unverified.
                float pixels = 735f * Mathf.Clamp(wave.Age, 0, 2);
                wave.Radius = (pixels + 30) / AnimaTrackerPixelsX;
                wave.InnerRadius = Mathf.Max(0, (pixels - 30) / AnimaTrackerPixelsX);
            }
        }
    }
}
