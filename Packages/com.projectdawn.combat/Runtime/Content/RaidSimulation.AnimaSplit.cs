#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // Specification and every source reference: Research/anima-phase1-source-20261107/SPLIT-SPEC-v55.md
    //
    // NabelMechanicKind == 8. NabelMechanicPulse:
    //   -1 attack_8_0 preparation, >= 0 attack_8_1 main (slash count),
    //   -2 groogy_before (success), -3 attack_8_2 / attack_8_fail (failure).
    // NabelMechanicProgress counts cleared roots (source c:att_8_currnet_count = 4 - progress).
    public partial class RaidSimulation
    {
        // ---- source timings (ANI DELAY sums, 60 Hz) ----
        public const int AnimaSplitDepth = 2;
        public const int AnimaSplitPrepSpiralTick = 81;   // attack_8_0 f8 1350ms
        public const int AnimaSplitPrepFloorTick = 90;    // attack_8_0 f9 1500ms
        public const int AnimaSplitPrepFailTicks = 531;   // attack_8_0 f58 8850ms
        public const int AnimaSplitPadStartTicks = 40;    // TargetStartBottom f11 660ms
        public const int AnimaSplitClaimTicks = 30;       // target_floor o:castingtime 500ms
        public const int AnimaSplitMainTicks = 2400;      // o:att_8_time 40000ms
        public const int AnimaSplitSpawnDelayTicks = 6;   // attack_8_1 CHECK TIME 100
        public const int AnimaSplitCheckTicks = 6;        // every source 100ms poll
        public const int AnimaSplitRiseTicks = 36;        // AnimaCube01 f0..9, 10x60ms
        public const int AnimaSplitPulseTicks = 68;       // AnimaEnergeCube01 f0..27, 28x40ms
        public const int AnimaSplitLandingTicks = 3;      // custom_03 f1 40ms
        public const int AnimaSplitSuccessBeforeTicks = 144, AnimaSplitGroggyTicks = NabelGroggyTicks; // groogy_before f12 2400ms, 15000ms
        public const int AnimaSplitFailPulse = -3, AnimaSplitFailBoomTicks = 126, AnimaSplitFailTicks = 310; // attack_8_2 f14 2100ms, 5170ms
                                                                                                             // ---- source geometry (pixels) ----
        public const float AnimaSplitRiseHeight = 250f;
        // TARGET (109128880) sits at objectHeight*0.5 on its player; every flight ends there,
        // so the cube settles at chest height above the floor Boom. 60px is the Dawn estimate.
        public const float AnimaSplitTargetHeight = 60f;
        public const float AnimaSplitParryRadius = 150f / AnimaSlashRules.PixelsPerWorldX;
        public const float AnimaSplitWarningDepthRatio = .3f;
        public static readonly Vector2 AnimaSplitWarningHalfSize = new Vector2(
            150f / AnimaSlashRules.PixelsPerWorldX,
            150f * AnimaSplitWarningDepthRatio / AnimaSlashRules.PixelsPerWorldY);
        // ---- object states ----
        public const int AnimaSplitRise = 0, AnimaSplitBounce = 1, AnimaSplitLanding = 2, AnimaSplitReflected = 3, AnimaSplitHalfStartup = 4;
        public const int AnimaGrabStartTicks = 26, AnimaGrabStart = 0, AnimaGrabLoop = 1, AnimaGrabEnd = 2;
        public const float AnimaSplitFailDamage = 30f, AnimaGrabLiftPixels = 200f;
        public bool AnimaSplitFailing => NabelMechanicKind == 8 && NabelMechanicPulse == AnimaSplitFailPulse;

        public static int AnimaSphereBounceBase(NabelObjective o) => o.Progress == 1 ? 6 : (o.Variant == 0 ? 5 : 6);

        // The colour is chosen at flight frame 0 (bounce_count == base-1) and kept for that landing.
        public static bool AnimaSpherePurple(NabelObjective o) => o.State == AnimaSplitLanding
            ? o.Counter == 0
            : o.Counter == AnimaSphereBounceBase(o) - 1;

        public static float AnimaSphereHeight(NabelObjective o, float tick)
        {
            float duration = Math.Max(1, o.NextActionTick - o.StateStartTick);
            float t = Mathf.Clamp((tick - o.StateStartTick) / duration, 0, 1);

            if (o.State == AnimaSplitRise)
            {
                return AnimaSplitRiseHeight * t;
            }

            if (o.State == AnimaSplitBounce || o.State == AnimaSplitHalfStartup)
            {
                return o.StartHeight * (1 - t) + AnimaSplitTargetHeight * t + 4 * o.ArcHeight * t * (1 - t);
            }

            if (o.State == AnimaSplitReflected)
            {
                return o.StartHeight;
            }

            return AnimaSplitTargetHeight;
        }

        // Line collision uses the visible body: floor point raised by Z, ANI DAMAGE BOX X/Z
        // (66x68) scaled by IMAGE RATE (root 1.3, half 0.9).
        public static Vector2 AnimaSphereBodyCenter(NabelObjective o, float tick) =>
         o.Position + new Vector2(0, AnimaSphereHeight(o, tick) / AnimaSlashRules.PixelsPerWorldY);

        public static Vector2 AnimaSphereBodyHalfSize(NabelObjective o)
        {
            float rate = o.Progress > 1 ? .9f : 1.3f;
            return new Vector2(33f * rate / AnimaSlashRules.PixelsPerWorldX, 34f * rate / AnimaSlashRules.PixelsPerWorldY);
        }

        public static bool AnimaSphereLineHit(AttackZone line, NabelObjective o, float tick) =>
         Intersects(line, AnimaSphereBodyCenter(o, tick), AnimaSphereBodyHalfSize(o));

        static Vector2 AnimaPixels(float x, float y) => new Vector2(
            x / AnimaSlashRules.PixelsPerWorldX,
            y / AnimaSlashRules.PixelsPerWorldY);

        PlayerState AnimaSplitOwner(NabelObjective o) => Players.FirstOrDefault(p => p.Id == o.OwnerId
            && p.Hp > 0
            && !p.Departed
            && p.RoomId == o.RoomId);

        // ================= attack_8_0: preparation =================
        void BeginAnimaSplit()
        {
            ClearNabelMechanic();
            NabelMechanicKind = 8;
            NabelMechanicRequired = 4;
            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + AnimaSplitPrepFailTicks;
            NabelMechanicNextPulse = TickIndex + AnimaSplitPrepFloorTick;
            NabelMechanicPulse = -1;
            NabelMechanicTargetId = 0;
            _patternRemaining = 50;
            AsClearGuests();
            Boss.PatternName = "뜻대로 놔두진 않을 거야 · 두 표적 위에서 0.5초 대기";
            Emit("NabelMechanicStart", Boss.Position, 8, -1);
        }

        void UpdateAnimaSplitPreparation()
        {
            // f8: 34 type-1 lines, 100ms apart, immediate. They hurt players at End f2 only.
            while (NabelMechanicTargetId < 34
                && TickIndex >= NabelMechanicStartTick + AnimaSplitPrepSpiralTick + NabelMechanicTargetId * AnimaSplitCheckTicks)
            {
                int n = NabelMechanicTargetId++;
                int sourceTick = NabelMechanicStartTick + AnimaSplitPrepSpiralTick + n * AnimaSplitCheckTicks;
                float distance = Math.Max(150, 800 - 15 * n);
                double angle = (n + 1) * 36 * Math.PI / 180;
                var at = Boss.Position + AnimaPixels((float)Math.Cos(angle) * distance, (float)Math.Sin(angle) * distance * .7f);
                var line = AnimaSlashRules.Create(at, 16, 90 - (n + 1) * 36, 1f);
                line.SourceAction = 601655;
                line.ActiveTime = FixedStep;
                line.Recovery = AnimaSlashRules.EndDestroy - AnimaSlashRules.EndHitStart - FixedStep;
                float end = 0;
                AddEnemy(
                    line,
                    (sourceTick - TickIndex) * FixedStep + (NetworkPatternGate ? AnimaSlashRules.NetworkAnnouncementSeconds : 0),
                    ref end);
            }

            // f9: two target_floor pads at (+200,-50) / (-200,-50).
            if (TickIndex >= NabelMechanicNextPulse && !NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaSplitPickup))
            {
                // 2026-11-20 user decision A (party-size scaling, no source solo branch): a solo party gets one pad; both spheres of each wave then
                //  fly to that one TARGET so the source count of 4 roots stays.
                //  2026-12-06 user decision (12-player interfere): every present party gets its own pads (Variant = party + 1; 0 = the owner's) and
                //  runs this pattern on its own seats; the pad count follows the party's present seats.
                int own = InterfereOwnerParty, pads = AsPartyCount(own) <= 1 ? 1 : 2;

                for (int i = 0; i < pads; i++)
                {
                    Objective(NabelObjectiveKind.AnimaSplitPickup, Boss.Position + AnimaPixels(i == 0 ? 200 : -200, -50), -1, 1, 0);
                    var pad = NabelObjectives.Last();
                    pad.Direction = i;
                    pad.NextActionTick = TickIndex + AnimaSplitPadStartTicks;
                }

                int gm = GuestPartyMask;

                for (int q = 0; q < InterfereRules.MaxParties; q++)
                {
                    if ((gm >> q & 1) == 0)
                    {
                        continue;
                    }

                    int gp = AsPartyCount(q) <= 1 ? 1 : 2;

                    for (int i = 0; i < gp; i++)
                    {
                        Objective(NabelObjectiveKind.AnimaSplitPickup, Boss.Position + AnimaPixels(i == 0 ? 200 : -200, -50), -1, 1, 0);
                        var pad = NabelObjectives.Last();
                        pad.Direction = i;
                        pad.Variant = q + 1;
                        pad.NextActionTick = TickIndex + AnimaSplitPadStartTicks;
                    }
                }
            }

            // target_floor loop: nearest player within 80px without a TARGET, 500ms cast; leaving cancels.
            foreach (var pad in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSplitPickup))
            {
                if (TickIndex < pad.NextActionTick)
                {
                    continue;
                }

                pad.State = 1;
                int padParty = AsPadParty(pad);
                var owner = Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == pad.RoomId && InParty(p, padParty) &&
                 !NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaSplitPickup && o.State == 2 && o.OwnerId == p.Id))
                 .OrderBy(p => (p.Position - pad.Position).magnitude).ThenBy(p => p.Id).FirstOrDefault();

                if (owner == null || (owner.Position - pad.Position).magnitude > 80 / AnimaSlashRules.PixelsPerWorldX)
                {
                    pad.OwnerId = -1;
                    pad.Counter = 0;
                    continue;
                }

                if (pad.OwnerId != owner.Id || pad.Counter == 0)
                {
                    pad.OwnerId = owner.Id;
                    pad.Counter = TickIndex + AnimaSplitClaimTicks;
                    continue;
                }

                if (TickIndex < pad.Counter)
                {
                    continue;
                }

                pad.State = 2;
                pad.StateStartTick = TickIndex;
                pad.Active = false;
                Emit("AnimaSphereClaim", pad.Position, pad.Direction, owner.Id);
            }

            int padCount = NabelObjectives.Count(o => o.Kind == NabelObjectiveKind.AnimaSplitPickup);

            if (padCount == 0 || NabelObjectives.Count(o => o.Kind == NabelObjectiveKind.AnimaSplitPickup && o.State == 2) != padCount)
            {
                return;
            }

            foreach (var zone in Zones.Where(z => z.Tag == AnimaSlashRules.Tag && z.SourceAction == 601655).ToArray())
            {
                RemoveZone(zone);
            }

            NabelMechanicStartTick = TickIndex;
            NabelMechanicEndTick = TickIndex + AnimaSplitMainTicks;
            NabelMechanicPulse = 0;
            NabelMechanicNextPulse = TickIndex + AnimaSplitSpawnDelayTicks;
            NabelMechanicTargetId = 0;
            _patternRemaining = 41;
            Boss.PatternName = "구체를 세로 공격에 유도 · 보라 착지만 Tab으로 분열";
            Emit("AnimaSplitMainStart", Boss.Position, 4, -1);
        }

        // ================= attack_8_1: main =================
        void UpdateAnimaSplit()
        {
            if (NabelMechanicPulse == -2)
            {
                if (TickIndex < NabelMechanicNextPulse)
                {
                    return;
                }

                CompleteNabelMechanic();
                NabelVulnerableUntilTick = TickIndex + AnimaSplitGroggyTicks;
                _patternRemaining = NabelPatternGap;
                Boss.PatternName = "구체 분열 파훼 · 25초 그로기 (피해 보너스는 Dawn 조정)";
                Emit("AnimaSplitGroggy", Boss.Position, 25, -1);
                return;
            }

            if (NabelMechanicPulse < 0)
            {
                UpdateAnimaSplitPreparation();
                return;
            }

            // TARGET follows its player; losing one leaves <=1 TARGET -> Pattern_fail.
            foreach (var mark in NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaSplitPickup && o.State == 2).ToArray())
            {
                var owner = Players.FirstOrDefault(p => p.Id == mark.OwnerId && p.Hp > 0 && !p.Departed && p.RoomId == mark.RoomId);

                if (owner == null)
                {
                    NabelMechanicEndTick = TickIndex + 1;
                    Emit("AnimaSplitTargetLost", mark.Position, mark.Direction, mark.OwnerId);
                    return;
                }

                mark.Position = owner.Position;
            }

            // CHECK TIME EX att_8_slash_time 3000 IMMEDIATE: two type-0 lines.
            if (TickIndex >= NabelMechanicStartTick + NabelMechanicPulse * AnimaSlashRules.SplitIntervalTicks)
            {
                NabelMechanicPulse++;
                float slashEnd = 0;

                for (int side = 0; side < 2; side++)
                {
                    int pixels = (int)(NextRandom() % 501) + (side == 0 ? -500 : 0);
                    float angle = AnimaSlashRules.SplitMinAngle + (int)(NextRandom() % (AnimaSlashRules.SplitMaxAngle - AnimaSlashRules.SplitMinAngle + 1));
                    var line = AnimaSlashRules.Create(Boss.Position + AnimaPixels(pixels, 0), 16, angle, AnimaSlashRules.SplitLoopSeconds);
                    line.SourceAction = 601656;
                    AddEnemy(line, NetworkPatternGate ? AnimaSlashRules.NetworkAnnouncementSeconds : 0, ref slashEnd);
                }
            }

            // 100ms polls: first pair at +100ms, second pair at count==2, success at count<=0.
            if (TickIndex >= NabelMechanicNextPulse)
            {
                NabelMechanicNextPulse = TickIndex + AnimaSplitCheckTicks;
                int own = InterfereOwnerParty;
                bool any = NabelObjectives.Any(o => o.Active
                    && o.Kind == NabelObjectiveKind.AnimaSphere
                    && (!InterfereRoster || PartyOfSlot(o.OwnerId) == own));
                AsGuestWaves(); // the other parties' waves (their own progress)
                if (NabelMechanicTargetId == 0)
                {
                    SpawnAnimaSplitWave(0);
                    NabelMechanicTargetId = 1;
                }
                else if (NabelMechanicTargetId == 1 && NabelMechanicProgress == 2 && !any)
                {
                    SpawnAnimaSplitWave(1);
                    NabelMechanicTargetId = 2;
                }
                else if (NabelMechanicProgress >= 4 && AsGuestsDone())
                {
                    BeginAnimaSplitSuccess();
                    return;
                } // every party's four roots (the original success over every party)
            }

            foreach (var sphere in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere).ToArray())
            {
                UpdateAnimaSphere(sphere);

                if (NabelMechanicKind != 8 || NabelMechanicPulse < 0)
                {
                    return;
                }
            }

            UpdateAnimaAntiMatter();
        }

        void SpawnAnimaSplitWave(int wave) => SpawnAnimaSplitWave(wave, InterfereOwnerParty);

        void SpawnAnimaSplitWave(int wave, int party)
        {
            var marks = NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaSplitPickup && o.State == 2 && AsPadParty(o) == party)
                .OrderBy(o => o.Direction)
                .ToArray();

            if (marks.Length == 0)
            {
                return;
            }

            int root = party == InterfereOwnerParty ? 0 : 10 * (party + 1); // root ids: the owner 1..4, the others 10 (party + 1) + 1..4
            for (int i = 0; i < 2; i++)
            {
                var mark = marks[Math.Min(i, marks.Length - 1)]; // solo: one TARGET takes both spheres
                double angle = (wave == 0 ? (i == 0 ? 135 : 45) : (i == 0 ? 315 : 225)) * Math.PI / 180;
                Objective(
                    NabelObjectiveKind.AnimaSphere,
                    Boss.Position + AnimaPixels((float)Math.Cos(angle) * 100, (float)Math.Sin(angle) * 30),
                    mark.OwnerId,
                    AnimaSplitDepth,
                    1);
                var sphere = NabelObjectives.Last();
                sphere.Direction = root + wave * 2 + i + 1;
                sphere.Progress = 1;
                sphere.RoomId = mark.RoomId;
                sphere.State = AnimaSplitRise;
                sphere.StateStartTick = TickIndex;
                sphere.NextActionTick = TickIndex + AnimaSplitRiseTicks;
                sphere.StartHeight = 0;
                sphere.SlashReadyTick = TickIndex;
            }
        }

        void BeginAnimaSplitSuccess()
        {
            foreach (var o in NabelObjectives)
            {
                o.Active = false;
            }

            ClearEnemyZones();
            CancelBossProgram();
            PendingPattern = -1;
            PendingPatternTick = 0;
            NabelMechanicPulse = -2;
            NabelMechanicNextPulse = TickIndex + AnimaSplitSuccessBeforeTicks;
            NabelMechanicEndTick = NabelMechanicNextPulse + AnimaSplitGroggyTicks + 1;
            _patternRemaining = 2.4f + NabelPatternGap;
            Boss.PatternName = "구체 분열 파훼 · 그로기 준비";
            Emit("AnimaSplitSuccessBefore", Boss.Position, 2400, -1);
        }

        // ================= player_ball / player_ball_half =================
        void UpdateAnimaSphere(NabelObjective sphere)
        {
            if (sphere.State == AnimaSplitBounce || sphere.State == AnimaSplitHalfStartup)
            {
                // The destination is fixed at flight frame 0 (TARGET + offset) together with the
                // floor warning, so a red landing can be dodged during the 1120ms flight; the next
                // bounce re-aims at the player's new position (juggling follow).
                float t = Mathf.Clamp(
                    (TickIndex - sphere.StateStartTick) / (float)Math.Max(1, sphere.NextActionTick - sphere.StateStartTick),
                    0,
                    1);
                sphere.Position = sphere.Anchor + (sphere.Destination - sphere.Anchor) * t;
            }
            else if (sphere.State == AnimaSplitReflected)
            {
                sphere.Position += sphere.Destination * FixedStep;

                // Parring: CHECK TIME 100, absolute map x<=10 / x>=1530 / y<=-150 (centre 760,390).
                if ((TickIndex - sphere.StateStartTick) % AnimaSplitCheckTicks == 0)
                {
                    float x = (sphere.Position.x - Boss.Position.x) * AnimaSlashRules.PixelsPerWorldX;
                    float y = (sphere.Position.y - Boss.Position.y) * AnimaSlashRules.PixelsPerWorldY;

                    if (x <= -750 || x >= 770 || y <= -540)
                    {
                        BeginAnimaSphereBounce(sphere, sphere.StartHeight, false);
                        return;
                    }
                }
            }

            if (TickIndex < sphere.NextActionTick)
            {
                return;
            }

            if (sphere.State == AnimaSplitRise)
            {
                BeginAnimaSphereBounce(sphere, AnimaSplitRiseHeight, false);
                return;
            }

            if (sphere.State == AnimaSplitBounce)
            {
                LandAnimaSphere(sphere);
                return;
            }

            if (sphere.State == AnimaSplitHalfStartup)
            {
                // half_basic f28: Boom 85%, count+1, straight into custom_00 (no parry check).
                sphere.Position = sphere.Destination;
                sphere.Counter = (sphere.Counter + 1) % 6;
                Emit("AnimaSphereLand", sphere.Position, 0, sphere.OwnerId);
                BeginAnimaSphereBounce(sphere, AnimaSplitTargetHeight, false);
                return;
            }

            if (sphere.State == AnimaSplitLanding)
            {
                BeginAnimaSphereBounce(sphere, AnimaSplitTargetHeight, false);
            }
        }

        void LandAnimaSphere(NabelObjective sphere)
        {
            sphere.Position = sphere.Destination;
            sphere.Counter = (sphere.Counter + 1) % AnimaSphereBounceBase(sphere);
            sphere.State = AnimaSplitLanding;
            sphere.StateStartTick = TickIndex;
            sphere.NextActionTick = TickIndex + AnimaSplitLandingTicks;

            // custom_03 / half_custom_02: Boom always, Anti_Matter for the root or create_floor==1.
            if (sphere.Progress == 1 || sphere.Variant == 1)
            {
                SpawnAnimaAntiMatter(sphere.Position, sphere.RoomId);
            }

            Emit("AnimaSphereLand", sphere.Position, sphere.Counter == 0 ? 1 : 0, sphere.OwnerId);
        }

        void BeginAnimaSphereBounce(NabelObjective sphere, float height, bool firstHalf)
        {
            var owner = AnimaSplitOwner(sphere);

            if (owner == null)
            {
                NabelMechanicEndTick = TickIndex + 1;
                return;
            }

            sphere.Anchor = sphere.Position;
            sphere.StartHeight = height;
            sphere.State = firstHalf ? AnimaSplitHalfStartup : AnimaSplitBounce;
            sphere.StateStartTick = TickIndex;
            sphere.NextActionTick = TickIndex + AnimaSplitPulseTicks;
            int x = firstHalf ? (sphere.Variant == 0 ? -150 : 150) : (int)(NextRandom() % 101) - 50;
            int y = firstHalf ? 0 : (int)(NextRandom() % 41) - 20;
            sphere.TrackingOffset = AnimaPixels(x, y);
            sphere.Destination = owner.Position + sphere.TrackingOffset;
            sphere.ArcHeight = firstHalf && height > 100 ? 50 + (int)(NextRandom() % 51) : 180 + (int)(NextRandom() % 21);
            // Clositer_Red / VIOLET SIMPLE WARNING, TIME = flight, destroyed when the action changes.
            float end = 0;
            var zone = Ellipse(
                sphere.Destination,
                AnimaSplitWarningHalfSize,
                AnimaSplitPulseTicks * FixedStep,
                AnimaSplitLandingTicks * FixedStep,
                .2f,
                12,
                "NabelAnimaSplitLanding");

            if (InterfereRoster)
            {
                PartyZone(zone, PartyOfSlot(sphere.OwnerId)); // the landing hits (and is parried by) the sphere's party only
            }

            zone.GuardCue = firstHalf ? 0 : (AnimaSpherePurple(sphere) ? 2 : 1);
            zone.SourceAction = sphere.Id;
            AddEnemy(zone, 0, ref end);
            zone.RoomId = sphere.RoomId;
        }

        void SplitAnimaSphere(NabelObjective sphere)
        {
            if (sphere == null || !sphere.Active || NabelMechanicKind != 8 || NabelMechanicPulse < 0)
            {
                return;
            }

            float height = AnimaSphereHeight(sphere, TickIndex);
            sphere.Active = false;
            CancelAnimaSphereLanding(sphere);
            Emit("AnimaSphereSplit", sphere.Position, sphere.Progress, sphere.OwnerId);

            if (sphere.Progress < AnimaSplitDepth)
            {
                // custom_02: halves at x rr(-50,50), same Z; first_bounce -150/+150, base 5/6, floor 0/1.
                for (int i = 0; i < 2; i++)
                {
                    var spawn = sphere.Position + AnimaPixels((int)(NextRandom() % 101) - 50, 0);
                    Objective(NabelObjectiveKind.AnimaSphere, spawn, sphere.OwnerId, AnimaSplitDepth, 1);
                    var child = NabelObjectives.Last();
                    child.Direction = sphere.Direction;
                    child.Progress = 2;
                    child.Variant = i;
                    child.RoomId = sphere.RoomId;
                    child.SlashReadyTick = TickIndex + AnimaSlashRules.ChildReadyTicks;
                    BeginAnimaSphereBounce(child, height, true);
                }
            }

            if (NabelObjectives.Any(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere && o.Direction == sphere.Direction))
            {
                return;
            }

            Emit(
                "AnimaSphereRootCleared",
                sphere.Position,
                AsAddProgress(InterfereRoster ? PartyOfSlot(sphere.OwnerId) : InterfereOwnerParty),
                sphere.OwnerId);
        }

        void CancelAnimaSphereLanding(NabelObjective sphere)
        {
            foreach (var z in Zones.Where(z => z.Tag == "NabelAnimaSplitLanding" && z.SourceAction == sphere.Id).ToArray())
            {
                // The active damage loop may still hold z: consume all players before dropping the zone.
                foreach (var p in Players)
                {
                    MarkHit(z, p.Id);
                }

                Zones.Remove(z);
            }
        }

        // Landing frame 0: a parrying player within range -> purple (count 0) splits/destroys,
        // otherwise Parring reflects at 1000 px/s toward the TARGET direction.
        void AnimaSplitGuard(PlayerState player, AttackZone zone, bool success)
        {
            if (NabelMechanicKind != 8 || NabelMechanicPulse < 0 || !success || zone.Tag != "NabelAnimaSplitLanding")
            {
                return;
            }

            var sphere = NabelObjectives.FirstOrDefault(o => o.Id == zone.SourceAction
                && o.Active
                && o.Kind == NabelObjectiveKind.AnimaSphere);

            if (sphere == null || sphere.State == AnimaSplitHalfStartup || sphere.State == AnimaSplitReflected)
            {
                return;
            }

            if (sphere.State == AnimaSplitBounce)
            {
                LandAnimaSphere(sphere);
            }

            // GuardCue is captured when the flight is announced; never derive colour from a later bounce.
            if (zone.GuardCue == 2)
            {
                SplitAnimaSphere(sphere);
                return;
            }

            var owner = Players.FirstOrDefault(p => p.Id == sphere.OwnerId);
            sphere.State = AnimaSplitReflected;
            sphere.StateStartTick = TickIndex;
            sphere.NextActionTick = int.MaxValue;
            sphere.StartHeight = AnimaSplitTargetHeight;
            sphere.Destination = AnimaPixels((owner?.Facing ?? player.Facing) * 1000, -500 - (int)(NextRandom() % 201));
            CancelAnimaSphereLanding(sphere);
            Emit("AnimaSphereReflect", sphere.Position, sphere.Counter, player.Id);
        }

        // cube_slash_end type0, frames 2..4: roots in any non-basic action, halves in ETC0 flight.
        void AnimaSplitLine(AttackZone zone)
        {
            if (NabelMechanicKind != 8
                || NabelMechanicPulse < 0
                || zone.SourceAction == 601655
                || zone.Tag != AnimaSlashRules.Tag
                || zone.Age < zone.Telegraph
                || zone.Age >= zone.Telegraph + zone.ActiveTime)
            {
                return;
            }

            foreach (var sphere in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere).ToArray())
            {
                if (zone.RoomId == sphere.RoomId
                    && (sphere.Progress == 1 || sphere.State == AnimaSplitBounce)
                    && TickIndex >= sphere.SlashReadyTick
                    && !HasHit(zone, -1000 - sphere.Id)
                    && AnimaSphereLineHit(zone, sphere, TickIndex))
                {
                    MarkHit(zone, -1000 - sphere.Id);
                    SplitAnimaSphere(sphere);
                }
            }
        }

        // ================= attack_8_2 / attack_8_fail: failure =================
        void BeginAnimaSplitFailure(bool preparation)
        {
            ResetNabelCoop();
            ClearEnemyZones();
            CancelBossProgram();
            PendingPattern = -1;
            PendingPatternTick = 0;
            NabelObjectives.Clear();
            NabelMechanicPulse = AnimaSplitFailPulse;
            NabelMechanicStartTick = TickIndex;
            NabelMechanicNextPulse = TickIndex + AnimaSplitFailBoomTicks;
            NabelMechanicEndTick = TickIndex + AnimaSplitFailTicks;

            foreach (var p in Players.Where(p => p.Hp > 0 && !p.Departed && p.RoomId == BossRoom))
            {
                p.DashTime = p.LungeTime = 0;
                p.JumpHeight = p.JumpVelocity = 0;
                p.StunTime = Math.Max(p.StunTime, AnimaSplitFailBoomTicks * FixedStep);
                Objective(NabelObjectiveKind.AnimaGrab, p.Position, p.Id, 1, 1);
                // Variant 1: attack_8_fail grab (no SCALE); 0: attack_8_2 grab at SCALE .5.
                var grab = NabelObjectives.Last();
                grab.RoomId = p.RoomId;
                grab.State = AnimaGrabStart;
                grab.Variant = preparation ? 1 : 0;
                grab.NextActionTick = TickIndex + AnimaGrabStartTicks;
                Emit("AnimaSplitGrab", p.Position, 0, p.Id);
            }

            float end = 0;
            AddEnemy(
                Box(
                    AnimaRoomCentre,
                    AnimaRoomHalf,
                    AnimaSplitFailBoomTicks * FixedStep,
                    .12f,
                    .3f,
                    AnimaSplitFailDamage,
                    "NabelAnimaSplitFinal"),
                0,
                ref end);
            _patternRemaining = AnimaSplitFailTicks * FixedStep + .5f;
            Boss.PatternName = preparation ? "표적 미확보 · 전원 포박 후 대폭발" : "구체 분열 실패 · 전원 포박 후 대폭발";
            Emit("NabelMechanicFailed", Boss.Position, 8, -1);
        }

        void UpdateAnimaSplitFailure()
        {
            if (TickIndex >= NabelMechanicEndTick)
            {
                NabelObjectives.Clear();
                NabelMechanicKind = -1;
                _patternRemaining = NabelPatternGap;
                return;
            }

            bool boom = TickIndex >= NabelMechanicNextPulse;

            foreach (var grab in NabelObjectives.Where(o => o.Active && o.Kind == NabelObjectiveKind.AnimaGrab))
            {
                var owner = Players.FirstOrDefault(p => p.Id == grab.OwnerId && !p.Departed && p.RoomId == grab.RoomId);

                if (owner == null)
                {
                    grab.Active = false;
                    continue;
                }

                if (grab.State != AnimaGrabEnd)
                {
                    grab.Position = owner.Position;
                }

                if (grab.State == AnimaGrabStart && TickIndex >= grab.NextActionTick)
                {
                    grab.State = AnimaGrabLoop;
                    grab.StateStartTick = TickIndex;
                }

                if (boom && grab.State != AnimaGrabEnd)
                {
                    grab.State = AnimaGrabEnd;
                    grab.StateStartTick = TickIndex;
                    grab.NextActionTick = NabelMechanicEndTick;
                    Emit("AnimaSplitFailBoom", grab.Position, 0, grab.OwnerId);
                }
            }

            if (TickIndex == NabelMechanicNextPulse)
            {
                Emit("AnimaSplitFailBlast", Boss.Position, 0, -1);
                Events[Events.Count - 1].FeedbackKey = "anima-split-fail/" + NabelMechanicStartTick;
            }
        }

        // ---- 12-player interfere (user decision 2026-12-06): one pad set / sphere set / root count per party ----
        //  Progress: the owner's NabelMechanicProgress, the others' Interfere[AsProgress + party]; waves Interfere[AsWave + party] (0 none, 1 wave 0,
        //  2 wave 1). A party takes part when it claimed pads (its marks exist). Success = every taking party cleared its four roots; a lost
        //  target of any party fails the pattern for everyone (the original conditions over every party -- reading, asked).
        int AsPadParty(NabelObjective pad) => pad.Variant > 0 ? pad.Variant - 1 : InterfereOwnerParty;

        int AsPartyCount(int party)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (!Players[i].Departed && InParty(Players[i], party))
                {
                    n++;
                }
            }

            return n;
        }

        void AsClearGuests()
        {
            if (!InterfereRoster)
            {
                return;
            }

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                Interfere[InterfereRules.AsProgress + q] = 0;
                Interfere[InterfereRules.AsWave + q] = 0;
            }
        }

        int AsAddProgress(int party)
        {
            if (!InterfereRoster || party == InterfereOwnerParty)
            {
                return ++NabelMechanicProgress;
            }

            return ++Interfere[InterfereRules.AsProgress + party];
        }

        int AsGuestTaking()
        {
            if (!InterfereRoster)
            {
                return 0;
            }

            int m = 0, own = InterfereOwnerParty;

            foreach (var o in NabelObjectives)
            {
                if (o.Kind == NabelObjectiveKind.AnimaSplitPickup && o.State == 2)
                {
                    int q = AsPadParty(o);

                    if (q != own)
                    {
                        m |= 1 << q;
                    }
                }
            }

            return m;
        }

        void AsGuestWaves()
        {
            int m = AsGuestTaking();

            if (m == 0)
            {
                return;
            }

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((m >> q & 1) == 0)
                {
                    continue;
                }

                int wv = Interfere[InterfereRules.AsWave + q];

                if (wv == 0)
                {
                    SpawnAnimaSplitWave(0, q);
                    Interfere[InterfereRules.AsWave + q] = 1;
                }
                else if (wv == 1
                    && Interfere[InterfereRules.AsProgress + q] == 2
                    && !NabelObjectives.Any(o => o.Active && o.Kind == NabelObjectiveKind.AnimaSphere && PartyOfSlot(o.OwnerId) == q))
                {
                    SpawnAnimaSplitWave(1, q);
                    Interfere[InterfereRules.AsWave + q] = 2;
                }
            }
        }

        bool AsGuestsDone()
        {
            int m = AsGuestTaking();

            for (int q = 0; q < InterfereRules.MaxParties; q++)
            {
                if ((m >> q & 1) != 0 && Interfere[InterfereRules.AsProgress + q] < 4)
                {
                    return false;
                }
            }

            return true;
        }

        // grab_custom_00: INTERPOLATION TIME2000 Z+200 ACCEL; END GRAB releases at the boom.
        public static float AnimaGrabLift(NabelObjective grab, float tick)
        {
            if (grab.State == AnimaGrabStart)
            {
                return 0;
            }

            if (grab.State == AnimaGrabLoop)
            {
                return AnimaGrabLiftAt((tick - grab.StateStartTick) / 120f);
            }

            float held = AnimaGrabLiftAt((AnimaSplitFailBoomTicks - AnimaGrabStartTicks) / 120f);
            return held * Mathf.Clamp(1 - (tick - grab.StateStartTick) / 12f, 0, 1);
        }

        static float AnimaGrabLiftAt(float t)
        {
            t = Mathf.Clamp(t, 0, 1);
            return AnimaGrabLiftPixels * t * t;
        }
    }
}
