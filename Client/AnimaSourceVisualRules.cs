using System;
using System.Collections.Generic;
using DnfRaidDemo;
using ProjectDawn.Combat;
using CombatEvent = DnfRaidDemo.CombatEvent;

namespace ProjectDawn.Network
{
    // Presentation only. These methods never advance the simulation, make a hit
    // decision, choose a target or create a child object.
    public static class AnimaSourceVisualRules
    {
        // Dawn pixel-to-screen fit (0.7, not a recovered native constant) for rooms squeezed into the +-9 x +-3 box; a room shown on its
        // source map at 1:1 (v128: Anima phase 1, map 100012613) draws the source effects at their own size. Set by the client each frame.
        public static bool SourceMapOneToOne;
        public static float SceneFit => SourceMapOneToOne ? 1f : .7f;
        // Reference GIF (700px wide): apex about120px above the landing plane.
        // Keep Z separate from sprite fitting; .7 suppressed the visible arc.
        // Video-calibrated presentation scale, not a recovered engine constant.
        public const float SphereHeightFit = 1f;
        public const float RiseStartSeconds = .75f; // ANI2440081 and its ALS children.
        public const float ChangeSeconds = .8f; // ANI2445398; no arbitrary .3-second truncation.
        public const float LandingBodySeconds = .6f; // ACT613033 FRAME12 destroys the Boom object.
        public const int SplitSuccessBeforeTicks = 144; // ACT601659 frame12, 2400 ms.
        public const int SplitGroggyTicks = 900;

        // ACT620650 explicitly selects Clositer_Red or VIOLET for the whole
        // announced flight. Do not turn either cue white near contact.
        public static bool SplitLandingIsPurple(int guardCue) => guardCue == 2;

        public static float SplitLandingFill(float age, float telegraph)
            => Clamp01(age / Math.Max(.01f, telegraph));

        public static float SphereLandingFill(NabelObjective sphere, float visualTick)
            => sphere.State == RaidSimulation.AnimaSplitLanding ? 1f : StateProgress(sphere, visualTick);

        public static RaidVector SphereGroundPosition(NabelObjective sphere, float visualTick)
            => sphere.State == RaidSimulation.AnimaSplitLanding ? sphere.Destination
                : sphere.Anchor + (sphere.Destination - sphere.Anchor) * SphereLandingFill(sphere, visualTick);

        // 2026-12-01 hit-sync: a low-attack cube in flight (RaidSimulation.AnimaLowMovingBox: a moving [ATTACK BOX] that covers its line
        //  UNIFORMly in the area's ActiveTime). True while it flies; fraction = how far along the line the cube is drawn, the same
        //  place the server's box is at that age (NabelContentTests AnimaCubeFlightDrawChecks).
        public static bool LowCubeFlight(AttackZone z, float age, out float fraction)
        {
            fraction = 0;

            if (z == null || z.ActiveTime <= 0 || age < z.Telegraph || age >= z.Telegraph + z.ActiveTime)
            {
                return false;
            }

            fraction = (age - z.Telegraph) / z.ActiveTime;
            return true;
        }

        public static float StateAge(NabelObjective o, float visualTick)
            => Math.Max(0, (visualTick - o.StateStartTick) / 60f);

        public static float StateProgress(NabelObjective o, float visualTick)
            => Clamp01((visualTick - o.StateStartTick) / Math.Max(1f, (float)o.NextActionTick - o.StateStartTick));

        // Path-marker Progress is the server-assigned lock tick, retained after
        // state transitions. NextActionTick subsequently changes to fall/impact.
        public static float PathMarkerFollowProgress(NabelObjective o, float visualTick)
            => Clamp01((visualTick - o.SpawnTick) / Math.Max(1f, (float)o.Progress - o.SpawnTick));

        public static float SplitExplosionScale(int depth)
            => SceneFit * (depth > 1 ? .7f : 1f); // ACT620651 default100%; ACT620666 @140 70%.

        // Event age is relative to the confirmed snapshot by default. Only the
        // display projection advances it to the integer presentation tick.
        public static float SplitEventTick(CombatEvent e, int confirmedTick, int displayTick)
            => (e.PresentationClock ? displayTick : confirmedTick) - e.Age * 60f;

        // Recovered IMAGE ROTATE values use radians (e.g. -0.785398 = -pi/4).
        // Unity GUIUtility.RotateAroundPivot expects degrees.
        public static float RotationDegrees(float sourceRadians) => sourceRadians * (180f / (float)Math.PI);

        public static float LandingScale(IEnumerable<NabelObjective> objects, CombatEvent e, float eventTick)
        {
            // half BASIC has SCALE .85 on its first impact. Later half/root
            // landing ACTs omit SCALE, and Boom.obj defaults o:scale to1.0.
            foreach (var o in objects)
            {
                if (o.Kind == NabelObjectiveKind.AnimaSphere && o.Progress > 1 && o.OwnerId == e.TargetId && o.RoomId == e.RoomId &&
                               Math.Abs(eventTick - o.SpawnTick - RaidSimulation.AnimaSplitPulseTicks) < 1.1f &&
                               ((o.Anchor - e.Position).sqrMagnitude < .0001f || (o.Position - e.Position).sqrMagnitude < .0001f))
                {
                    return SceneFit * .85f;
                }
            }

            return SceneFit;
        }

        public static NabelObjective FindSplitObject(IEnumerable<NabelObjective> objects, CombatEvent e)
        {
            NabelObjective result = null;

            foreach (var o in objects)
            {
                if (o.Active || o.Kind != NabelObjectiveKind.AnimaSphere || o.RoomId != e.RoomId ||
                    o.OwnerId != e.TargetId || o.Progress != (int)e.Value || (o.Position - e.Position).sqrMagnitude > .0001f)
                {
                    continue;
                }

                if (result == null || o.StateStartTick > result.StateStartTick)
                {
                    result = o;
                }
            }

            return result;
        }

        public static float SplitHeight(NabelObjective o, float eventTick)
        {
            if (o == null)
            {
                return 0;
            }

            // An inactive sphere retains its exact destruction position. Recover
            // its flight fraction from that position instead of advancing its
            // height while the 23-layer radial destruction animation plays.
            if (o.State == RaidSimulation.AnimaSplitBounce || o.State == RaidSimulation.AnimaSplitHalfStartup)
            {
                var travel = o.Destination - o.Anchor;
                float t = travel.sqrMagnitude > .000001f
                    ? Clamp01(((o.Position.x - o.Anchor.x) * travel.x + (o.Position.y - o.Anchor.y) * travel.y) / travel.sqrMagnitude)
                    : StateProgress(o, eventTick);
                return o.StartHeight * (1 - t) + RaidSimulation.AnimaSplitTargetHeight * t + 4 * o.ArcHeight * t * (1 - t);
            }

            return RaidSimulation.AnimaSphereHeight(o, eventTick);
        }

        public static RaidVector ReflectedPosition(NabelObjective o, float visualTick, float positionTick)
        {
            if (o.State != RaidSimulation.AnimaSplitReflected)
            {
                return o.Position;
            }

            // Destination is the confirmed reflection velocity in this state.
            // Only the sub-tick displacement is cosmetic; the next bounce is
            // supplied by the projected/confirmed state, never selected here.
            return o.Position + o.Destination * (Math.Max(0, Math.Min(1, visualTick - positionTick)) / 60f);
        }

        static float Clamp01(float x) => Math.Max(0, Math.Min(1, x));
    }
}
