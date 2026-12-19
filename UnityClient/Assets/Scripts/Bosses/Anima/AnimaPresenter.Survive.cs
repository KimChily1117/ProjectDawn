using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    // Anima phase 2 "내 타겟에 손대지 마" (attack_9 cube_big_survive, NabelMechanicKind 2) presentation, v61.
    // Source stages s9_* (passiveobject/2phase/attack_9/animation + attack_2 ScreenKick). The server owns the
    // cube path/landing, orb pickup, hiding and the kick; this file only draws that state.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            bool AnimaSurviveActive => A.sim != null
                && A.sim.IsNabel
                && A.sim.NabelStage == 0
                && A.sim.NabelBossPhase == 2
                && A.sim.NabelMechanicKind == 2;
            static float SurviveFit => AnimaSourceVisualRules.SceneFit;

            void SurviveEllipse(Vector2 world, float radiusPx, Color fill, Color edge, float innerFill = -1)
            {
                var r = RaidSimulation.AnimaSurviveEllipse(radiusPx);
                var at = A.ScreenPoint(world);
                float w = r.x * 112, h = r.y * A.WorldScreenY * 2;
                // v133c the source [CREATE SIMPLE WARNING] CIRCLE from the original layers (was a Dawn disc / ring): Clositer_Red or GREEN,
                //  the gauge copy at innerFill
                A.DrawSimpleWarningEllipse(at, w, h, innerFill >= 0 ? innerFill : 0, edge.g > edge.r ? 3 : 0);
            }

            internal bool DrawAnimaSurviveObjective(NabelObjective o)
            {
                if (o.Kind != NabelObjectiveKind.AnimaSurviveCube && o.Kind != NabelObjectiveKind.AnimaSurviveOrb)
                {
                    return false;
                }

                float age = (A.PresentationVisualTick - o.SpawnTick) / 60f, s = SurviveFit;

                if (o.Kind == NabelObjectiveKind.AnimaSurviveCube)
                {
                    var pos = o.State == 0
                        ? (Vector2)o.Anchor + ((Vector2)o.Destination - (Vector2)o.Anchor) * Mathf.Clamp01(age * 60f / RaidSimulation.AnimaSurviveMoveTicks)
                        : (Vector2)o.Position;
                    var at = A.ScreenPoint(pos);

                    if (o.State == 0)
                    {
                        // WarningMask circle: Clositer_Red SIZE 450 growing to x1.5 over the fall, then BigCube from Z500.
                        float land = RaidSimulation.AnimaSurviveLandTicks / 60f, k = Mathf.Clamp01(age / land);
                        SurviveEllipse(
                            pos,
                            225f * Mathf.Lerp(1f, 1.5f, k),
                            new Color(1f, .16f, .24f, .22f),
                            new Color(1f, .16f, .24f, 1f),
                            k);
                        A.AnimaClip("s9_cube_fall", age, at - new Vector2(0, 500 * s * (1 - k)), s, s);
                    }
                    else
                    {
                        float landed = (A.PresentationVisualTick - o.StateStartTick) / 60f;
                        A.AnimaClip("s9_cube_stop_bottom", landed, at, s, s);
                        A.AnimaClip("s9_cube_stop", landed, at, s, s);

                        if (landed < .6f)
                        {
                            A.AnimaClip("s9_cube_speedline", landed, at, s, s);
                        }
                    }

                    return true;
                }

                if (o.State == 0)
                {
                    // Safe_Cube orb: GREEN SIZE 110 marker, rise 420 ms to floatingheight 50, then loop.
                    SurviveEllipse(o.Position, 55f, new Color(.2f, 1f, .35f, .18f), new Color(.3f, 1f, .4f, .95f));
                    var at = A.ScreenPoint(o.Position);
                    float lift = 50 * s * Mathf.Clamp01(age / .42f);

                    if (age < .6f)
                    {
                        A.AnimaClip("s9_orb_rise_bottom", age, at, s * 1.2f, s * 1.2f);
                        A.AnimaClip("s9_orb_rise", age, at - new Vector2(0, lift), s * 1.2f, s * 1.2f);
                    }
                    else
                    {
                        A.AnimaClip("s9_orb_loop", age, at - new Vector2(0, lift), s * 1.2f, s * 1.2f);
                    }
                } // State 1: the shield is drawn around the body (DrawAnimaBodyShields)
                return true;
            }

            void DrawAnimaSurviveShield(NabelObjective o, bool front)
            {
                var p = A.sim.Players.FirstOrDefault(x => x.Id == o.OwnerId && x.RoomId == A.ViewedRoom);

                if (p == null)
                {
                    return;
                }

                Vector2 shown;

                if (!A.displayPositions.TryGetValue(p.Id, out shown))
                {
                    shown = p.Position;
                }

                float age = (A.PresentationVisualTick - o.StateStartTick) / 60f, s = SurviveFit * 1.4f;
                var at = A.ScreenAt(shown, 40);
                string id = age < .6f
                    ? (front ? "s9_shield_start_n" : "s9_shield_start_b")
                    : (front ? "s9_shield_loop_n" : "s9_shield_loop_b");
                A.AnimaClip(id, age < .6f ? age : age - .6f, at, s, s);
            }

            internal bool DrawAnimaSurviveZone(AttackZone z)
            {
                if (z.Tag == "NabelAnimaBigCubeLand")
                {
                    return true; // drawn with its cube (WarningMask)
                }

                if (z.Tag == "NabelAnimaKick")
                {
                    return true;        // drawn from the kick event
                }

                return false;
            }

            // Events: kick (ScreenKick front/back on Anima), cube end explosion, shield burst.
            internal void DrawAnimaSurviveEvents(bool front)
            {
                if (!AnimaSurviveActive && !A.sim.Events.Any(e => e.Kind == "NabelAnimaKick" || e.Kind == "NabelAnimaBigCubeEnd"))
                {
                    return;
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);
                float s = SurviveFit, x = A.PresentationExtrapolation();

                foreach (var e in A.sim.Events)
                {
                    if (e.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    float age = e.Age + x;
                    var at = A.ScreenPoint(e.Position);

                    if (e.Kind == "NabelAnimaKick" && age < 1.6f)
                    {
                        A.AnimaClip(front ? "s9_kick_front" : "s9_kick_back", age, A.ScreenAt(A.sim.Boss.Position, 70 * s), s, s);
                    }
                    else if (e.Kind == "NabelAnimaBigCubeEnd" && age < 1.4f)
                    {
                        if (front)
                        {
                            A.AnimaClip("s9_cube_end", age, at, s, s);
                            A.AnimaClip("s9_cube_end_boom", age, at, s, s);
                        }
                        else
                        {
                            A.AnimaClip("s9_cube_end_boom_bottom", age, at, s, s);
                            A.AnimaClip("s9_cube_end_bottom", age, at, s, s);
                        }
                    }
                    else if (e.Kind == "Damage"
                        && front
                        && age < .8f
                        && A.sim.Events.Any(k => k.Kind == "NabelAnimaKick" && Mathf.Abs(k.Age - e.Age) < .05f))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            A.AnimaClip("s9_kick_hit", age - i * .06f, at - new Vector2((i - 1) * 20, 60 + i * 25), s, s);
                        }
                    }
                }

                GUI.matrix = view;
            }

            internal void DrawAnimaSurviveOverlay()
            {
                if (!AnimaSurviveActive && !A.sim.Events.Any(e => e.Kind == "NabelAnimaKick" || e.Kind == "NabelAnimaBigCubeEnd"))
                {
                    return;
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);
                GUI.matrix = view;
                DrawAnimaSurviveEvents(true);
            }
        }
    }
}
