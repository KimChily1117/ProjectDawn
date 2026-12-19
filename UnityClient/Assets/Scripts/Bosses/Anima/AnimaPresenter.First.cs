using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
          // phase 5h: 26 lines moved to RaidDemoApp.AnimaShared.cs (shared with kept code)
          // v133c (user: "쉴드도 몸을 감싸야 ... 몸보다 쉴드가 작더라"): every Anima shield is created at the player's half height --
          //  attack_12 playerfloor_custom_02 109128869 [POS] 0 0 TARGET o:height (t:objectHeight() x 0.5) [SCALE] 0.7, attack_11 the same
          //  shield ANIs at 0.7, phase-2 attack_10 / attack_9 shield custom_00 / 01 TELEPORT TARGET o:target_height x 0.5 (scale 1) -- and
          //  follows the player (FOLLOWING TARGET 1 1 1). Its back layer (DRAW LAYER LEVEL -1 / TARGET Y -1) is behind the body, the front
          // (PlayerObjectHeightPx stays in RaidDemoApp.AnimaShared.cs: the prototype dash attack uses it too)
            void DrawAnimaBodyShields(PlayerState p, bool front)
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 0 || p.Hp <= 0)
                {
                    return;
                }

                Vector2 shown;

                if (!A.displayPositions.TryGetValue(p.Id, out shown))
                {
                    shown = p.Position;
                }

                float height;

                if (!A.displayHeights.TryGetValue(p.Id, out height))
                {
                    height = p.JumpHeight;
                }

                var mid = A.ScreenPoint(shown) + A.PartyHurtOffset(p.Id) - new Vector2(
                    0,
                    Mathf.Max(
                        height,
                        RaidSimulation.SkillElevation(
                            p,
                            A.PresentationExtrapolation() + p.ActionPresentationLead)) * 65 + A.AnimaGrabLiftPixels(p.Id) + PlayerObjectHeightPx * .5f);
                string l = front ? "_n" : "_b";

                foreach (var o in A.sim.NabelObjectives)
                {
                    if (o.OwnerId != p.Id)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.AnimaPathShield && o.Active)
                    {
                        float age = AnimaStateAge(o);
                        A.AnimaClip((o.State == 1 ? "path_shield_start" : "path_shield_loop") + l, age, mid, .7f, .7f);
                    }
                    else if (o.Kind == NabelObjectiveKind.AnimaFindCube && !o.Active && AnimaFindActive)
                    {
                        float age = 9f;

                        foreach (var e in A.sim.Events)
                        {
                            if (e.Kind == "NabelAnimaFindShield" && e.TargetId == p.Id)
                            {
                                age = e.Age + A.PresentationExtrapolation();
                            }
                        }

                        A.AnimaClip((age < .7f ? "f1_shield_start" : "f1_shield_loop") + l, age < .7f ? age : age - .7f, mid, 1f, 1f);
                    }
                    else if (o.Kind == NabelObjectiveKind.AnimaSurviveOrb && o.Active && o.State == 1)
                    {
                        float age = (A.PresentationVisualTick - o.StateStartTick) / 60f;
                        A.AnimaClip((age < .6f ? "s9_shield_start" : "s9_shield_loop") + l, age < .6f ? age : age - .6f, mid, 1f, 1f);
                    }
                }

                foreach (var z in A.sim.Zones)
                {
                    if (z.Tag == RaidSimulation.AnimaA11Safe && z.TargetId == p.Id && z.Age >= 0)
                    {
                        A.AnimaClip("path_shield_loop" + l, z.Age, mid, .7f, .7f); // attack_11 shield_loop
                    }
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelAnimaSurviveShieldEnd" && e.TargetId == p.Id && e.Age < .9f)
                    {
                        A.AnimaClip("s9_shield_end" + l, e.Age + A.PresentationExtrapolation(), mid, 1f, 1f);
                    }
                }
            }

            // Presentation lift of a player held by a confirmed Player_Grab (source Z+200 ACCEL).
            // phase 5h: 7 lines moved to RaidDemoApp.AnimaShared.cs (shared with kept code)
            internal float AnimaStateAge(NabelObjective o) => AnimaSourceVisualRules.StateAge(o, A.PresentationVisualTick);

            float AnimaStateProgress(NabelObjective o) => AnimaSourceVisualRules.StateProgress(o, A.PresentationVisualTick);

            // A remote owner's position only advances when a snapshot arrives, so the
            // ball tracking that owner (and its landing ellipse) jumped on each update.
            // Ease only the displayed destination of remote-owned balls; the local ball
            // uses its predicted destination exactly. Ball and ellipse share this value,
            // so they still meet at contact. Server hit tests never read it.
            // v56: the landing point is fixed when the flight starts (character position at that
            // moment + offset), so ball and warning share the confirmed destination without easing.
            internal Vector2 AnimaShownDestination(NabelObjective o) => o.Destination;

            Vector2 AnimaSphereGround(NabelObjective o)
            {
                var destination = AnimaShownDestination(o);

                if (o.State == RaidSimulation.AnimaSplitLanding)
                {
                    return destination;
                }

                return Vector2.Lerp(o.Anchor, destination, AnimaSourceVisualRules.SphereLandingFill(o, A.PresentationVisualTick));
            }

            Vector2 AnimaCommittedPosition(NabelObjective o)
            {
                if (o.Kind == NabelObjectiveKind.AnimaSphere
                    && (o.State == RaidSimulation.AnimaSplitBounce || o.State == RaidSimulation.AnimaSplitHalfStartup || o.State == RaidSimulation.AnimaSplitLanding))
                {
                    return AnimaSphereGround(o);
                }

                // Project only a destination already present in the server-confirmed state.
                bool flight = o.Kind == NabelObjectiveKind.AnimaSphere && (o.State == RaidSimulation.AnimaSplitBounce || o.State == RaidSimulation.AnimaSplitHalfStartup) ||
                 o.Kind == NabelObjectiveKind.AnimaTracker && o.State == 1 || o.Kind == NabelObjectiveKind.AnimaPickup && o.State == 0;

                if (flight)
                {
                    return Vector2.Lerp(o.Anchor, o.Destination, AnimaStateProgress(o));
                }

                if (o.Kind == NabelObjectiveKind.AnimaSphere && o.State == RaidSimulation.AnimaSplitReflected)
                {
                    return AnimaSourceVisualRules.ReflectedPosition(o, A.PresentationVisualTick, A.sim.TickIndex);
                }

                return o.Position;
            }

            void RecordAnimaSourceArt(NabelObjective o, string stage)
            {
                if (!A.AnimaFirstQa || A.offlineDealerBot || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                string key = o.Kind + "-" + stage;

                if (A.animaSourceSeen.Contains(key) || A.animaSourceCaptureFrame == Time.frameCount)
                {
                    return;
                }

                A.animaSourceSeen.Add(key);
                Debug.Log("[ANIMA_SOURCE_ART] kind=" + o.Kind + " state=" + o.State + " stage=" + stage + " object=" + o.Id + " tick=" + A.sim.TickIndex + " clock=" + o.StateStartTick + " next=" + o.NextActionTick + " snapshot=27");

                // The continuous recorder already captures this state. A second synchronous PNG
                // capture on all four clients can stall input delivery during the parry window.
                if (!A.recordFour && A.animaSourceCaptureCount < 28 && o.Kind != NabelObjectiveKind.AnimaPathTile)
                {
                    A.animaSourceCaptureFrame = Time.frameCount;
                    A.animaSourceCaptureCount++;
                    Qa.Capture("anima-original-" + key + ".png");
                }
            }

            internal void DrawAnimaPathFloor()
            {
                if (A.sim.NabelMechanicKind != 9)
                {
                    return;
                }

                foreach (var tile in A.sim.NabelObjectives)
                {
                    if (tile.Kind != NabelObjectiveKind.AnimaPathTile || !tile.Active)
                    {
                        continue;
                    }

                    string clip = tile.State == 2
                        ? "path_tile_yellow_start"
                        : tile.State == 3
                            ? "path_tile_yellow_loop"
                            : tile.State == 4 ? "path_tile_violet_start" : tile.State == 5 ? "path_tile_violet_loop" : "path_tile_empty";
                    var at = A.ScreenPoint(tile.Position);
                    A.AnimaClip(
                        clip,
                        AnimaStateAge(tile),
                        at,
                        56 / RaidSimulation.AnimaPathPixelsPerWorldX,
                        A.WorldScreenY / RaidSimulation.AnimaPathPixelsPerWorldY);
                    RecordAnimaSourceArt(tile, clip);
                }
            }

            internal bool DrawAnimaFirstObjective(NabelObjective o)
            {
                if (o.Kind == NabelObjectiveKind.AnimaPathTile)
                {
                    return true;
                }

                if (A.sim.TickIndex < o.SpawnTick)
                {
                    return true;
                }

                float age = AnimaStateAge(o), t = AnimaStateProgress(o);
                var at = A.ScreenPoint(AnimaCommittedPosition(o));
                string clip;

                if (o.Kind == NabelObjectiveKind.AnimaPathMarker)
                {
                    string color = o.Direction == 0 ? "red" : "yellow";
                    float sx = 56 / RaidSimulation.AnimaPathPixelsPerWorldX, sy = A.WorldScreenY / RaidSimulation.AnimaPathPixelsPerWorldY;
                    float progress = AnimaSourceVisualRules.PathMarkerFollowProgress(o, A.PresentationVisualTick);
                    var owner = A.sim.Players.FirstOrDefault(p => p.Id == o.OwnerId && p.RoomId == o.RoomId);

                    if (o.State == 0)
                    {
                        // Follow the confirmed owner's displayed feet until the lock state is
                        // received. Once locked, use the server-assigned marker position.
                        Vector2 position = owner == null ? (Vector2)o.Position : (Vector2)owner.Position;
                        at = A.ScreenPoint(position);
                    }
                    else
                    {
                        at = A.ScreenPoint(o.Position);
                    }

                    // animafloor_custom_00 / 01 (v133c, all from the source; the Dawn disc / ring overlay and head line are gone):
                    //  [CREATE SIMPLE WARNING] CIRCLE SIZE 200 (gauge) + CIRCLE SIZE 150 [NO GAUGE], [TIME] o:following, [POST TIME] 200,
                    //  [COLOR] Clositer_Red / YELLOW, following the player until o:following x 0.75 (the lock); WARNING_PIN LineUp2 (red / yellow).
                    float follow = RaidSimulation.AnimaMarkFollowTicks / 60f / .75f,
                        since = Mathf.Max(
                        0,
                        (A.PresentationVisualTick - o.SpawnTick) / 60f);
                    int tone = o.Direction == 0 ? 0 : 4;
                    A.DrawSimpleWarningCircle(at, 200, since, follow, .2f, tone);
                    A.DrawSimpleWarningCircle(at, 150, since, follow, .2f, tone, true);
                    A.AnimaClip(o.Direction == 0 ? "ani_2398955" : "ani_2398962", since, at, sx, sy);
                    clip = "path_marker_" + color;

                    // Anima_Floor_Ball (109128865) is created at the marker at the lock: animaball_custom_00/01 rise [INTERPOLATION MOVE TARGET]
                    //  frames 0-8 OFFSET 0 0 400 REVERSE ACCEL (AnimaCubeStart0N_03 stays on the ground), then custom_02/03 fall UNIFORM 500 ms to
                    //  (xpos, ypos, 0) -- the same point -- with the change flash left where the fall starts.
                    if (o.State >= 1)
                    {
                        float lockedAge = (A.PresentationVisualTick - o.Progress) / 60f,
                            rise = RaidSimulation.AnimaPathRiseTicks / 60f,
                            fall = RaidSimulation.AnimaPathFallTicks / 60f;
                        var ground = A.ScreenPoint(o.Destination);
                        float top = 400 * sy;

                        if (lockedAge < rise + fall)
                        {
                            A.AnimaClip("path_cube_" + color + "_risebase", lockedAge, ground, sx, sy);
                        }

                        if (lockedAge < rise)
                        {
                            float t2 = Mathf.Clamp01(lockedAge / rise);
                            t2 = 1 - (1 - t2) * (1 - t2);
                            clip = "path_cube_" + color + "_rise";
                            A.AnimaClip(clip, lockedAge, ground - new Vector2(0, top * t2), sx, sy);
                        }
                        else if (lockedAge < rise + fall)
                        {
                            float travel = lockedAge - rise;
                            clip = "path_cube_" + color + "_fall";
                            A.AnimaClip(clip, travel, ground - new Vector2(0, top * (1 - travel / fall)), sx, sy);
                            A.AnimaClip("path_cube_" + color + "_change", travel, ground - new Vector2(0, top), sx, sy);
                        }
                        else if (lockedAge < rise + fall + .5f)
                        {
                            A.AnimaClip("path_cube_" + color + "_change", lockedAge - rise, ground - new Vector2(0, top), sx, sy);
                        }
                    }

                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaGrab)
                {
                    // OBJ109128862 Player_Grab at SCALE .5: body ANI follows the lifted TARGET,
                    // bottom ANI stays at MAP Z0 (grab_basic / custom_00 / custom_01).
                    var owner = A.sim.Players.FirstOrDefault(p => p.Id == o.OwnerId);
                    Vector2 foot = owner != null && A.displayPositions.TryGetValue(owner.Id, out var shown)
                        ? A.ScreenPoint(shown)
                        : A.ScreenPoint(o.Position);

                    if (o.State == RaidSimulation.AnimaGrabEnd)
                    {
                        foot = A.ScreenPoint(o.Position);
                    }

                    float grabFit = AnimaSourceVisualRules.SceneFit * (o.Variant == 1 ? 1f : .5f),
                        lift = RaidSimulation.AnimaGrabLift(
                        o,
                        A.PresentationVisualTick);
                    var lifted = foot - new Vector2(0, lift * AnimaSourceVisualRules.SphereHeightFit);
                    float since = Mathf.Max(0, (A.PresentationVisualTick - o.StateStartTick) / 60f);

                    if (o.State == RaidSimulation.AnimaGrabStart)
                    {
                        clip = "ani_2444504";
                        A.AnimaClip(clip, since, lifted, grabFit, grabFit);

                        if (since >= 1 / 60f)
                        {
                            A.AnimaClip("ani_2444518", since - 1 / 60f, foot, grabFit, grabFit);
                        }
                    }
                    else if (o.State == RaidSimulation.AnimaGrabLoop)
                    {
                        clip = "ani_2442048";
                        A.AnimaClip(clip, since, lifted, grabFit, grabFit);
                        A.AnimaClip("ani_2442046", since, foot, grabFit, grabFit);
                    }
                    else
                    {
                        clip = "ani_2441381";
                        A.AnimaClip(clip, since, lifted, grabFit, grabFit);
                        A.AnimaClip("ani_2441394", since, foot, grabFit, grabFit);
                        // ACT620640 frame0 creates the radial cube boom at TARGET (the held player).
                        A.AnimaClip("ani_2375060", since, lifted, AnimaSourceVisualRules.SceneFit, AnimaSourceVisualRules.SceneFit);
                    }

                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaPathShield)
                {
                    return true; // drawn around the body (DrawAnimaBodyShields)
                }

                if (o.Kind == NabelObjectiveKind.AnimaSplitPickup)
                {
                    clip = o.State == 0 ? "split_pickup_start" : "split_pickup_loop";
                    A.AnimaClip(clip, age, at, .8f, .8f);
                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaSphere)
                {
                    bool half = o.Progress > 1;
                    clip = o.State == RaidSimulation.AnimaSplitRise ? "split_root_rise" : o.State == RaidSimulation.AnimaSplitHalfStartup ? "split_half_startup" :
                     o.State == RaidSimulation.AnimaSplitReflected ? (half
                         ? "split_half_normal_parry_reflection"
                         : "split_root_normal_parry_reflection") :
                     o.State == RaidSimulation.AnimaSplitLanding
                         ? (half ? "split_half_land" : "split_root_land")
                         : (half ? "split_half_bounce" : "split_root_bounce");
                    float sphereFit = AnimaSourceVisualRules.SceneFit;
                    float height = RaidSimulation.AnimaSphereHeight(o, A.PresentationVisualTick);
                    var body = at - new Vector2(0, height * AnimaSourceVisualRules.SphereHeightFit);
                    var matrix = GUI.matrix;
                    // ACT620649 creates the start column at MAP Z=0 while the cube rises to Z250.
                    // It has its own .75s ANI/ALS lifetime, so its tail survives the .6s rise state.
                    float spawnedAge = (A.PresentationVisualTick - o.SpawnTick) / 60f;

                    if (!half && spawnedAge < AnimaSourceVisualRules.RiseStartSeconds)
                    {
                        A.AnimaClip("ani_2440081", spawnedAge, A.ScreenPoint(o.Anchor), sphereFit, sphereFit);
                    }

                    if (o.State == RaidSimulation.AnimaSplitBounce || o.State == RaidSimulation.AnimaSplitHalfStartup)
                    {
                        RotateLocal(t * 360, body);
                    }

                    // Reference frames show the flying body at roughly 1.3–1.7x its old
                    // screen-width ratio. This presentation fit leaves trajectory/height and
                    // the server's collision box unchanged; it is not a recovered native rate.
                    A.AnimaClip(clip, age, body, sphereFit * 1.45f, sphereFit * 1.45f);
                    GUI.matrix = matrix;

                    // ACT620650 creates a separate animation object at the departure XYZ; it
                    // does not follow the moving cube. half_custom_00 has no such creation.
                    if (!half && o.State == RaidSimulation.AnimaSplitBounce && age < AnimaSourceVisualRules.ChangeSeconds)
                    {
                        A.AnimaClip(
                            "ani_2445398",
                            age,
                            A.ScreenAt(o.Anchor, o.StartHeight * AnimaSourceVisualRules.SphereHeightFit),
                            sphereFit * 1.3f,
                            sphereFit * 1.3f);
                    }

                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaAntiMatter)
                {
                    clip = o.State == 0 ? "split_anti_rise" : o.State == 1 ? "split_anti_charge" : "split_anti_flight";
                    var pos = (Vector2)o.Position;

                    if (o.State == RaidSimulation.AnimaAntiFlight)
                    {
                        pos = Vector2.Lerp(
                            o.Anchor,
                            o.Destination,
                            Mathf.Clamp01((A.PresentationVisualTick - o.StateStartTick) / (float)RaidSimulation.AnimaAntiMoveTicks));
                    }

                    var body = A.ScreenAt(pos, RaidSimulation.AnimaAntiHeight(o, A.PresentationVisualTick) * .7f);
                    A.AnimaClip(clip, age, body, .7f, .7f);
                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                float fit = 56 / RaidSimulation.AnimaTrackerPixelsX;

                if (o.Kind == NabelObjectiveKind.AnimaPickup)
                {
                    clip = o.State == 0 ? "tracker_pickup_spawn" : "tracker_pickup";
                    float z = o.State == 0 ? 4 * o.ArcHeight * t * (1 - t) : 0;
                    A.AnimaClip(clip, age, at - new Vector2(0, z * fit), fit, fit);
                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaTracker)
                {
                    clip = o.State == 0 ? "tracker_rise" : o.State == 1 ? "tracker_leap" : "tracker_impact";
                    float z = o.State == 0 ? 350 * t : o.State == 1 ? o.StartHeight * (1 - t) + 4 * o.ArcHeight * t * (1 - t) : 0;
                    var body = at - new Vector2(0, z * fit);
                    var matrix = GUI.matrix;

                    if (o.State == 1)
                    {
                        RotateLocal(t * 360, body);
                    }

                    A.AnimaClip(clip, age, body, fit, fit);
                    GUI.matrix = matrix;

                    if (o.State == 1 && age < .3f)
                    {
                        A.AnimaClip("ani_2434865", age, body, fit, fit);
                    }

                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaTarget)
                {
                    clip = o.State == 0
                        ? "tracker_target_rise"
                        : o.State == 1
                            ? "tracker_target_drop"
                            : o.State == 2
                                ? "tracker_target_idle"
                                : o.State == 3 ? "tracker_target_break" : o.State == 4 ? "tracker_target_timeout" : "tracker_target_fail";
                    float z = o.State == 0 ? 700 * t : o.State == 1 ? 700 * (1 - t) : 0;
                    A.AnimaClip(clip, age, at - new Vector2(0, z * fit), fit, fit);

                    if (o.State == 2)
                    {
                        A.AnimaClip("ani_2427938", age, at, fit * .9f, fit * .9f);
                    }

                    if (o.State == 3 && age >= .95f)
                    {
                        A.AnimaClip("ani_2427938", age - .95f, at, fit * .5f, fit * .5f);
                    }

                    RecordAnimaSourceArt(o, clip);
                    return true;
                }

                return false;
            }
            // attack_8_1 [TARGET CASTING] TIME att_8_time (40s), REVERSE GAUGE red, SCREEN GAUGE,
            // plus NUMBERSET c:att_8_currnet_count (4 -> 0) on CountUI/background.ani above it,
            // font colour 255,81,77. Reference video 08:15: bottom-centre, just above the skill bar.
            // The native casting-gauge frame is not extracted; its panel here is a Dawn redraw.
            // ---- groggy / neutralize presentation (Anima phase 1) ----
            // groogy_before: Casting_Loop (TARGET 5,0,110), f8 1600ms CastEnd front + 2 back (TARGET 5,0,120),
            // f12 2400ms FLASH SCREEN 10/50/1500ms white. Groogy.act f1: NeutralizeCover_00 (Z100, front) and
            // NeutralizeBack_00 (Y-1, back); f4 600ms -> Groogy_Loop: Body_Loop_N/B/Bottom_0. Neutralize_Groogy
            // (stagger break): the same loop set, then Body_End_N/B/Bottom_0. Common effects imported by
            // Tools/ImportAnimaNeutralizeArt.py. The trigger moments come from confirmed state, not a local timer.
            // v174: the effect layers run on the same server-derived start tick as the body (until v173 they started when this client first
            //  saw the state: about 180 ms after the body's clock, and again from zero whenever the state flickered), and follow the source:
            //   neutralize.act  ON SET ACTION: NeutralizeCover_00 / NeutralizeBack_00 at 0 ms; FRAME 6 (1080 ms) -> Neutralize_Groogy.act
            //                   ON SET ACTION: Body_Loop_N / B / Bottom_0  (until v173: no cover, the loop set from 0 ms)
            //   Groogy.act / Att_2_Groogy.act  FRAME 1 (150 ms): the cover pair; FRAME 4 (600 ms) -> the loop action's Body_Loop set
            //   [FLASH SCREEN] exists only in attack_8 groogy_before.act f12 (the split's success) -- not on the other groggies.
            //  --anima-fx-local-clock keeps the v173 behaviour (comparison runs only).
            float animaFxRate = 1f;
            bool animaFxTracker;
            float animaGroggyStart = -1, animaGroggyEnd = -1, animaGroggyLocalStart = -1;
            bool animaGroggyOn, animaGroggyCover, animaGroggyFlash;
            int animaGroggyFrame = -1, animaFxStarts;
            float animaSplitBeforeTick = -100000;
            static readonly bool animaFxLocalClock = Array.IndexOf(Environment.GetCommandLineArgs(), "--anima-fx-local-clock") >= 0;

            // The tracker gimmick's groggy body: all three targets broken; its Groogy_0 starts at the last break (the body branch of DrawAnimaSourceBoss).
            bool AnimaTrackerGroggyBody(out float start)
            {
                start = 0;

                if (A.sim.NabelMechanicProgress != 3)
                {
                    return false;
                }

                bool any = false;
                var list = A.sim.NabelObjectives;

                for (int k = 0; k < list.Count; k++)
                {
                    if (list[k].Kind == NabelObjectiveKind.AnimaTarget)
                    {
                        any = true;

                        if (list[k].StateStartTick > start)
                        {
                            start = list[k].StateStartTick;
                        }
                    }
                }

                // v175 (live run v175-4p-off80: a parry groggy 37 s after the tracker was drawn on the tracker's old clock): the broken targets
                //  stay in the list, so this groggy is only the one that began 36 ticks after the last break and lasts NabelGroggyTicks.
                return any && A.PresentationVisualTick < start + 36f + RaidSimulation.NabelGroggyTicks + 12f;
            }

            void UpdateAnimaGroggyClock()
            {
                if (animaGroggyFrame == Time.frameCount)
                {
                    return;
                }

                animaGroggyFrame = Time.frameCount;
                bool anima = A.sim != null && A.sim.IsNabel && A.sim.NabelStage == 0 && A.sim.NabelBossPhase == 1;
                bool vulnerable = anima && A.sim.NabelMechanicVulnerable, stagger = anima && A.sim.Boss.StaggerTime > 0;
                float tStart = 0;
                bool tracker = anima
                    && !animaFxLocalClock
                    && A.sim.NabelMechanicKind < 0
                    && !A.sim.AnimaSplitFailing
                    && AnimaTrackerGroggyBody(out tStart)
                    && (vulnerable || A.PresentationVisualTick - tStart < 72f);
                bool on = vulnerable || stagger || tracker;
                float server = !on ? -1 : tracker ? tStart : vulnerable ? AnimaGroggyStartTick() : AnimaNeutralizeStartTick();

                if (on && !animaGroggyOn)
                {
                    animaGroggyLocalStart = A.PresentationVisualTick;
                    animaGroggyEnd = -1;
                    animaGroggyFlash = A.PresentationVisualTick - animaSplitBeforeTick < 30f;
                    animaFxStarts++;

                    if (abTrace)
                    {
                        Debug.Log("[ANIMA_FX] start kind=" + (tracker
                            ? "groggy_tracker"
                            : vulnerable
                                ? "groggy"
                                : "neutralize") + " localStart=" + animaGroggyLocalStart.ToString("0.00") + " serverStart=" + server.ToString("0.00") + " lagMs=" + ((animaGroggyLocalStart - server) * 1000f / 60f).ToString("0") + " flash=" + animaGroggyFlash + " clock=" + (animaFxLocalClock
                                ? "local"
                                : "server") + " n=" + animaFxStarts + " simTick=" + A.sim.TickIndex);
                    }
                }

                if (on)
                {
                    animaFxTracker = tracker;
                    animaGroggyCover = vulnerable || tracker;
                    animaGroggyStart = animaFxLocalClock ? animaGroggyLocalStart : server;
                }

                if (!on && animaGroggyOn)
                {
                    animaGroggyEnd = A.PresentationVisualTick;

                    if (abTrace)
                    {
                        Debug.Log("[ANIMA_FX] end localEnd=" + animaGroggyEnd.ToString("0.00") + " age=" + ((animaGroggyEnd - animaGroggyStart) / 60f).ToString("0.000") + " vulnerableUntil=" + (A.sim != null
                            ? A.sim.NabelVulnerableUntilTick
                            : 0) + " simTick=" + (A.sim != null ? A.sim.TickIndex : 0));
                    }
                }

                animaGroggyOn = on;

                if (anima && A.sim.NabelMechanicKind == 8 && A.sim.NabelMechanicPulse == -2)
                {
                    animaSplitBeforeTick = A.PresentationVisualTick;
                }

                AbCaptureAfter();
            }

            internal void DrawAnimaGroggyFx(bool back)
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 0 || A.sim.NabelBossPhase != 1)
                {
                    return;
                }

                UpdateAnimaGroggyClock();
                var b = A.ScreenPoint(A.sim.Boss.Position);
                const float s = 1.05f;

                if (A.sim.NabelMechanicKind == 8 && A.sim.NabelMechanicPulse == -2)
                {
                    float sb = Mathf.Max(
                        0,
                        (A.PresentationVisualTick - (A.sim.NabelMechanicNextPulse - AnimaSourceVisualRules.SplitSuccessBeforeTicks)) / 60f);

                    if (!back)
                    {
                        A.AnimaClip("ani_2267706", sb, b + new Vector2(5, -110), s, s);
                    }

                    if (sb >= 1.6f)
                    {
                        if (back)
                        {
                            A.AnimaClip("ani_2257785", sb - 1.6f, b + new Vector2(5, -120), s, s);
                            A.AnimaClip("ani_2257784", sb - 1.6f, b + new Vector2(5, -120), s, s);
                        }
                        else
                        {
                            A.AnimaClip("ani_2257786", sb - 1.6f, b + new Vector2(5, -120), s, s);
                        }
                    }
                }

                if (animaGroggyOn)
                {
                    float age = Mathf.Max(0, (A.PresentationVisualTick - animaGroggyStart) / 60f);
                    animaFxRate = animaFxLocalClock
                        ? 1f
                        : !animaGroggyCover ? AnimaNeutralizeRate : animaFxTracker ? 1f : abGroggyAtt2 ? AnimaAtt2GroggyRate : 1f;
                    age *= animaFxRate; // v182: the effect layers at the body's rate
                    float coverAt = animaGroggyCover ? .15f : animaFxLocalClock ? -1f : 0f;
                    float loopAge = animaGroggyCover ? age - .6f : animaFxLocalClock ? age : age - AnimaNeutralizeToLoop;

                    if (coverAt >= 0 && age >= coverAt && age < coverAt + 2.55f)
                    {
                        A.AnimaClip(back ? "neutralize_back" : "neutralize_cover", age - coverAt, b - new Vector2(0, 100), s, s);
                    }

                    if (loopAge >= 0)
                    {
                        if (back)
                        {
                            A.AnimaClip("groggy_body_loop_bottom", loopAge, b, s, s);
                            A.AnimaClip("groggy_body_loop_b", loopAge, b, s, s);
                        }
                        else
                        {
                            A.AnimaClip("groggy_body_loop_n", loopAge, b, s, s);
                        }
                    }
                }
                else if (animaGroggyEnd >= 0)
                {
                    float end = (A.PresentationVisualTick - animaGroggyEnd) / 60f * animaFxRate; // v182: the end burst at the rate of the state that ended
                    if (end >= 0 && end < 1.25f)
                    {
                        if (back)
                        {
                            A.AnimaClip("groggy_body_end_bottom", end, b, s, s);
                            A.AnimaClip("groggy_body_end_b", end, b, s, s);
                        }
                        else
                        {
                            A.AnimaClip("groggy_body_end_n", end, b, s, s);
                        }
                    }
                }
            }

            // groogy_before f12 [FLASH SCREEN] TIME VALUE 10 50 1500, RGBA 255,255,255,255 (screen space).
            internal void DrawAnimaGroggyFlash()
            {
                if (A.sim == null || !animaGroggyOn || !animaGroggyCover || (!animaFxLocalClock && !animaGroggyFlash))
                {
                    return;
                }

                float t = (A.PresentationVisualTick - animaGroggyStart) / 60f;

                if (t < 0 || t > 1.56f)
                {
                    return;
                }

                float a = t < .01f ? t / .01f : t < .06f ? 1f : 1f - (t - .06f) / 1.5f;
                Fill(new Rect(0, 0, 1280, 800), new Color(1, 1, 1, Mathf.Clamp01(a)));
            }
            Texture2D animaGaugePortrait;

            internal void DrawAnimaSplitCount()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelMechanicKind != 8 || A.sim.NabelMechanicPulse < 0)
                {
                    return;
                }

                int remaining = Mathf.Max(0, 4 - A.sim.NabelMechanicProgress);
                float left = Mathf.Clamp01((A.sim.NabelMechanicEndTick - A.PresentationVisualTick) / (float)RaidSimulation.AnimaSplitMainTicks);
                // v116: attack_8_1 [TARGET CASTING] [SCREEN GAUGE] 1 [EX GAUGE MODE] [IMG] Monster/MonsterFace.img 2539 [REVERSE GAUGE]
                //  [COLOR] 255 0 0 -- the same original gauge parts as Nabel's (was a self-drawn panel with a cropped body picture).
                //  [NAME] (type-8 id 0x59f32b1) is not readable: caption wording by the user's fallback rule.
                // [DRAW BEFORE CASTING UI]: the CountUI plate (131x42, circle centre ~59,16) is drawn first, the gauge over its bar.
                //  Not from data: where the plate sits relative to the gauge (kept from the earlier layout, moved with the gauge).
                const float gk = 1280f / 1067f;
                var anchor = new Vector2(640 - 60, 620 - 21 * gk + 12);
                A.AnimaClip("ani_2264458", (A.PresentationVisualTick - A.sim.NabelMechanicStartTick) / 60f, anchor, 1f, 1f);
                A.DrawSourceScreenGauge(3539, left, new Color32(255, 0, 0, 255), "뜻대로 놔두진 않을 거야");
                var circle = anchor + new Vector2(1 + 59, -43 + 16);
                A.Label(
                    new Rect(circle.x - 20, circle.y - 13, 40, 26),
                    remaining.ToString(),
                    20,
                    new Color(1f, 81 / 255f, 77 / 255f),
                    true,
                    TextAnchor.MiddleCenter);
            }

            internal bool DrawAnimaSourceBoss()
            {
                if (A.sim.NabelStage != 0 || A.sim.NabelBossPhase != 1)
                {
                    AbStateEnd("phase");
                    return false;
                }

                string clip;
                float age, start;
                float face = 1; // v173: every branch keeps its start tick (trace, and the groggy's entry clip)
                if (A.sim.NabelMechanicKind == 7)
                {
                    bool intro = A.PresentationVisualTick < A.sim.NabelMechanicStartTick + RaidSimulation.AnimaTrackerIntroTicks;
                    clip = intro ? "tracker_boss_intro" : "tracker_boss_cast";
                    start = A.sim.NabelMechanicStartTick + (intro ? 0 : RaidSimulation.AnimaTrackerIntroTicks);
                    age = (A.PresentationVisualTick - start) / 60f;
                }
                else if (A.sim.AnimaSplitFailing)
                {
                    clip = "split_boss_timeout";
                    start = A.sim.NabelMechanicStartTick;
                    age = (A.PresentationVisualTick - start) / 60f;
                }
                else if (A.sim.NabelMechanicKind == 8)
                {
                    clip = A.sim.NabelMechanicPulse == -2
                        ? "split_boss_success_before"
                        : A.sim.NabelMechanicPulse < 0 ? "split_boss_preparation" : "split_boss_main";
                    start = A.sim.NabelMechanicPulse == -2
                        ? A.sim.NabelMechanicNextPulse - AnimaSourceVisualRules.SplitSuccessBeforeTicks
                        : A.sim.NabelMechanicStartTick;
                    age = (A.PresentationVisualTick - start) / 60f;
                }
                else if (A.sim.NabelMechanicKind == 9)
                {
                    clip = A.sim.NabelMechanicPulse == 0
                        ? "path_build"
                        : A.sim.NabelMechanicPulse == 1
                            ? "path_travel_transition"
                            : A.sim.NabelMechanicPulse == 2 ? "path_travel" : "path_final";
                    start = A.sim.NabelMechanicStartTick + (A.sim.NabelMechanicPulse > 0
                        ? RaidSimulation.AnimaPathBuildTicks
                        : 0) + (A.sim.NabelMechanicPulse > 1
                        ? RaidSimulation.AnimaPathTransitionTicks
                        : 0) + (A.sim.NabelMechanicPulse > 2 ? RaidSimulation.AnimaPathTravelTicks : 0);
                    age = (A.PresentationVisualTick - start) / 60f;
                }
                else if (AnimaTrackerGroggyBody(out start))
                {
                    age = (A.PresentationVisualTick - start) / 60f;
                    clip = age < .6f ? "tracker_boss_groggy" : "tracker_boss_groggy_loop";

                    if (!A.sim.NabelMechanicVulnerable && age >= 1.2f)
                    {
                        return false; // unchanged rule: 0.6 s into the loop
                    }

                    AbState("groggy_tracker", start, age);

                    if (age >= .6f)
                    {
                        age -= .6f;
                    }

                    return A.AnimaClip(clip, Mathf.Max(0, age), A.ScreenPoint(A.sim.Boss.Position), 1.05f, 1.05f);
                }
                else if (A.sim.NabelMechanicVulnerable)
                {
                    // v173 groggy entry: Groogy.act / Att_2_Groogy.act play groogy_0.ani until frame 4 (600 ms: [SET CUSTOM ACTION] 8 / 20), then
                    //  the groogy_1.ani loop. Until v172 this branch showed the loop only, on a clock 900 ticks before the end -- for a 1500-tick
                    //  groggy the clip time was negative (held on its first frame) for the first ten seconds.
                    start = AnimaGroggyStartTick();
                    age = (A.PresentationVisualTick - start) / 60f;

                    if (abGroggyAtt2)
                    {
                        face = abFacing; // the parry groggy keeps the attack's facing; after a gimmick the gimmick clips' side stays
                    }

                    AbState(abGroggyAtt2 ? "groggy_att2" : "groggy", start, age);
                    age *= abGroggyAtt2 ? AnimaAtt2GroggyRate : 1f; // v182: the sequence at source length / server length
                    clip = age < .6f
                        ? "tracker_boss_groggy"
                        : A.sim.NabelObjectives.Any(o => o.Kind == NabelObjectiveKind.AnimaPathTile)
                            ? "path_groggy_loop"
                            : "split_boss_groggy";

                    if (age >= .6f)
                    {
                        age -= .6f;
                    }

                    return A.AnimaClip(clip, Mathf.Max(0, age), A.ScreenPoint(A.sim.Boss.Position), 1.05f * face, 1.05f);
                }
                else
                {
                    return false; // the state trace ends where the next body is drawn (idle pose / attack clip / another state)
                }

                AbState(clip, start, age);
                return A.AnimaClip(clip, Mathf.Max(0, age), A.ScreenPoint(A.sim.Boss.Position), 1.05f, 1.05f);
            }

            internal bool DrawAnimaOriginalEvent(CombatEvent e)
            {
                var at = A.ScreenPoint(e.Position);

                if (e.Kind == "AnimaA11Block" || e.Kind == "AnimaA11Parry")
                {
                    LoadAnimaLowArt();
                    AlBoom(at - new Vector2(0, 70 * AlFitY), e.Age, .8f);

                    if (e.Kind == "AnimaA11Block")
                    {
                        AlFlash(
                            "al_change",
                            e.Age,
                            at - new Vector2(0, 60 * AlFitY),
                            1.5f); // v131 attack_11 anti_custom_04: change 150 % at +60 on the shield
                    }

                    return true;
                } // v129 a stopped anti cube (shield / parry)
                if (e.Kind == "AnimaSphereLand")
                {
                    float age = e.Age + A.PresentationExtrapolation();
                    float scale = AnimaSourceVisualRules.LandingScale(A.sim.NabelObjectives, e, A.AnimaSourceSnapshotTick - e.Age * 60f);
                    // OBJ109122191 -> ACT613033: independent ground flash then the impact body.
                    // FRAME12 destroys the body at600ms; the created bottom ANI keeps its tail.
                    A.AnimaClip("ani_2467894", age, at, scale, scale);

                    if (age < AnimaSourceVisualRules.LandingBodySeconds)
                    {
                        A.AnimaClip("split_landing_impact", age, at, scale, scale);
                    }

                    return true;
                }

                if (e.Kind == "AnimaSphereSplit")
                {
                    var sphere = AnimaSourceVisualRules.FindSplitObject(A.sim.NabelObjectives, e);
                    float eventTick = AnimaSourceVisualRules.SplitEventTick(e, A.AnimaSourceSnapshotTick, A.sim.TickIndex);
                    float height = AnimaSourceVisualRules.SplitHeight(sphere, eventTick);
                    float scale = AnimaSourceVisualRules.SplitExplosionScale((int)e.Value);
                    // The original 23-layer radial breakup happens at TARGET XYZ, not on the
                    // floor. The child spheres retain this same Z in their confirmed StartHeight.
                    A.AnimaClip(
                        "ani_2445400",
                        e.Age + A.PresentationExtrapolation(),
                        at - new Vector2(0, height * AnimaSourceVisualRules.SphereHeightFit),
                        scale,
                        scale);
                    return true;
                }

                if (e.Kind == "AnimaSplitFailBlast")
                {
                    // ACT601657 frame14: Boom_back (layer -1) and Boom_front at boss TARGET Z120.
                    var boss = A.ScreenAt(
                        A.sim.Boss.Position,
                        120 * AnimaSourceVisualRules.SphereHeightFit) - new Vector2(5, 0); // v192h height in map px (ScreenAt)
                    float age = e.Age + A.PresentationExtrapolation();
                    A.AnimaClip("ani_2250628", age, boss, AnimaSourceVisualRules.SceneFit, AnimaSourceVisualRules.SceneFit);
                    A.AnimaClip("ani_2250629", age, boss, AnimaSourceVisualRules.SceneFit, AnimaSourceVisualRules.SceneFit);
                    return true;
                }

                if (e.Kind == "AnimaSplitGrab" || e.Kind == "AnimaSplitFailBoom")
                {
                    return true; // drawn from AnimaGrab state
                }

                if (e.Kind == "AnimaTrackerWaveWarning")
                {
                    A.AnimaClip("tracker_wave_black", e.Age, at, .66f, .66f);
                    return true;
                }

                if (e.Kind == "AnimaPathDrop")
                {
                    A.AnimaClip(e.Value == 0 ? "path_impact_red" : "path_impact_yellow", e.Age, at, 1f, 1f);
                    return true;
                } // boom_basic / change_boom_basic (SCALE PERCENT 80 baked in)
                if (e.Kind == "AnimaPathPunishGrab")
                {
                    A.AnimaClip(e.Age < .4f ? "path_final_grab_start" : "path_final_grab_loop", e.Age, at, .7f, .7f);
                    return true;
                }

                return false;
            }
        }
    }
}
