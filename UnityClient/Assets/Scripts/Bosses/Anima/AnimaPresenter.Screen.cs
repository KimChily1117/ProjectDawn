using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    // Anima phase 2 opener "절반으로 갈라진 타겟 공격" (attack_7 screen_quadra, NabelMechanicKind 11) presentation, v62.
    // Source stages s7_*: ScreenAttack line = BASE ANI + SUB ANI segments (start 0..45, loop 0..36, end 0..90 in front,
    // *_back_0..8 behind), rotated as a whole by o:angle (CCW). ScreenGuided cube (scale 0.7): start -> target loop (own
    // seat, with GREEN SIZE 200 warning and chain line) / loop (others) -> change start/loop when fixed -> end burst.
    // The server owns the follow/fix/half-plane strike; this file only draws that state.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            internal bool AnimaScreenActive => A.sim != null
                && A.sim.IsNabel
                && A.sim.NabelStage == 0
                && A.sim.NabelBossPhase == 2
                && (A.sim.NabelMechanicKind == RaidSimulation.AnimaScreenKind || Anima2OpenLines);

            // v214: the v211 opening (Custom_00, clock SourceAction 2) draws the same ScreenAttack / ScreenGuided objects -- their front layer too
            bool Anima2OpenLines
            {
                get
                {
                    var c = A2ClockZone();
                    return c != null && c.SourceAction == RaidSimulation.Anima2ClockCustom00;
                }
            }
            static readonly int[] AnimaScreenFrontCount = { 46, 37, 91 };
            static float AnimaScreenFit => AnimaSourceVisualRules.SceneFit * RaidSimulation.AnimaScreenVisualScale;

            Vector2 AnimaScreenLinePoint(NabelObjective line)
            {
                Vector2 pos = line.Position;

                if (line.Progress == 0 && line.State < 2 && A.displayPositions.TryGetValue(line.OwnerId, out var shown))
                {
                    pos = shown;
                }

                return A.ScreenAt(pos, 55 * AnimaSourceVisualRules.SceneFit);
            }

            void DrawAnimaScreenLine(NabelObjective line, bool front)
            {
                float age = (A.PresentationVisualTick - line.StateStartTick) / 60f, s = AnimaScreenFit;
                string phase = line.State == 0 ? "start" : line.State == 1 ? "loop" : "end";
                var at = AnimaScreenLinePoint(line);
                var saved = GUI.matrix;
                RotateLocal(-line.Direction, at);
                // Four overlapping source glows washed out the safe square; keep the outer purple, let the arena show through.
                var tint = A.animaClipTint;
                A.animaClipTint = new Color(1, 1, 1, line.State == 2 ? .95f : front ? .8f : .5f);

                if (front)
                {
                    int n = AnimaScreenFrontCount[Mathf.Clamp(line.State, 0, 2)];

                    for (int i = 0; i < n; i++)
                    {
                        string id = "s7_" + phase + "_" + i.ToString("00");
                        // base_boxglow half-glow (start_45 / loop_36 / end_84): under Dawn's negative-scale handling it faced the safe
                        // square; the guide shades the struck (outer) side, so turn just the glow around. end_85 is the x160 screen flash.
                        bool glow = (phase == "start" && i == 45) || (phase == "loop" && i == 36) || (phase == "end" && i == 84);

                        if (phase == "end" && i == 85)
                        {
                            var keep = A.animaClipTint;
                            A.animaClipTint = new Color(1, 1, 1, .3f);
                            A.AnimaClip(id, age, at, s, s);
                            A.animaClipTint = keep;
                            continue;
                        }

                        if (glow)
                        {
                            var g = GUI.matrix;
                            RotateLocal(180, at);
                            A.AnimaClip(id, age, at, s, s);
                            GUI.matrix = g;
                        }
                        else
                        {
                            A.AnimaClip(id, age, at, s, s);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < 9; i++)
                    {
                        A.AnimaClip("s7_" + phase + "_back_" + i.ToString("00"), age, at, s, s);
                    }
                }

                A.animaClipTint = tint;
                GUI.matrix = saved;
            }

            void DrawAnimaScreenCube(NabelObjective cube)
            {
                float age = (A.PresentationVisualTick - cube.SpawnTick) / 60f, s = AnimaScreenFit * .7f;
                float move = Mathf.Clamp01((A.PresentationVisualTick - cube.SpawnTick) / (float)RaidSimulation.AnimaScreenGuidedReadyTicks);
                Vector2 world = cube.State == 0 && move < 1
                    ? (Vector2)cube.Anchor + ((Vector2)cube.Destination - (Vector2)cube.Anchor) * move
                    : (Vector2)cube.Position;
                var at = A.ScreenPoint(world);
                bool mine = cube.OwnerId == A.net.LocalPlayerId;

                if (cube.State == 0)
                {
                    if (age < .24f)
                    {
                        A.AnimaClip("s7_g_start", age, at, s, s);
                        return;
                    }

                    if (mine)
                    {
                        SurviveEllipse(
                            world,
                            RaidSimulation.AnimaScreenFixPx,
                            new Color(.2f, 1f, .35f, .16f),
                            new Color(.3f, 1f, .4f, .95f));
                        var p = A.sim.Players.FirstOrDefault(x => x.Id == cube.OwnerId);

                        if (p != null && p.Hp > 0)
                        {
                            Vector2 shown;

                            if (!A.displayPositions.TryGetValue(p.Id, out shown))
                            {
                                shown = p.Position;
                            }

                            // v133c screenguided custom_00 [ADD CHAIN LINE ANI] AnimaGimmickChainline_00.ani [LENGTH RATE] 500 1.0 [Y SCALE] 1.0
                            //  [APPLY ANI ANGLE] [PARENT OFFSET] 0 0 0 [TARGET OFFSET] 0 0 0: cube to the player's feet, x scale = length / 500
                            //  (was length / 1200 from 40 px above the feet)
                            //  v192h length and angle in map px (MapLen), drawn in map space and projected once (MapSpace)
                            var from = A.ScreenPoint(shown);
                            float deg, len = MapLen(shown, 0, world, 0, out deg);

                            if (len > 8)
                            {
                                var mid = (from + at) * .5f;
                                var saved = A.MapSpace(mid);
                                RotateLocal(deg, mid);
                                A.AnimaClip("s7_g_chain", age, mid, len / 500f, 1f);
                                GUI.matrix = saved;
                            }
                        }

                        A.AnimaClip("s7_g_target", age, at, s, s);
                    }
                    else
                    {
                        A.AnimaClip("s7_g_loop", age, at, s, s);
                    }
                }
                else if (cube.State == 1)
                {
                    float c = (A.PresentationVisualTick - cube.StateStartTick) / 60f;
                    A.AnimaClip(c < .66f ? "s7_g_change" : "s7_g_change_loop", c < .66f ? c : c - .66f, at, s, s);
                }
                else
                {
                    A.AnimaClip("s7_g_end", (A.PresentationVisualTick - cube.StateStartTick) / 60f, at, s, s);
                }
            }

            internal bool DrawAnimaScreenObjective(NabelObjective o)
            {
                if (o.Kind == NabelObjectiveKind.AnimaScreenCube)
                {
                    DrawAnimaScreenCube(o);
                    return true;
                }

                if (o.Kind == NabelObjectiveKind.AnimaScreenLine)
                {
                    DrawAnimaScreenLine(o, false);
                    return true;
                }

                return false;
            }

            internal bool DrawAnimaScreenZone(AttackZone z) => z.Tag == RaidSimulation.AnimaScreenLineTag; // drawn as the gold end line
            internal void DrawAnimaScreenOverlay()
            {
                if (!AnimaScreenActive)
                {
                    return;
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);

                foreach (var o in A.sim.NabelObjectives)
                {
                    if (o.Active && o.RoomId == A.ViewedRoom && o.Kind == NabelObjectiveKind.AnimaScreenLine)
                    {
                        DrawAnimaScreenLine(o, true);
                    }
                }

                GUI.matrix = view;
            }
        }
    }
}
