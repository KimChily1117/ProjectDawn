using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    // Anima phase 2 second groggy "진정한 의미" (find_cube, NabelMechanicKind 1) presentation, v60.
    // Source art: stages f1_* imported from passiveobject/2phase/attack_10/animation. Server state is
    // authoritative (cells, finds, hint pillar, shield); this file only draws it.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            internal bool AnimaFindActive => A.sim != null && A.sim.IsNabel && A.sim.NabelStage == 0 && A.sim.NabelBossPhase == 2 && A.sim.NabelMechanicKind == 1 &&
             (A.ViewedRoom == RaidSimulation.AnimaFindRooms[0] || A.ViewedRoom == RaidSimulation.AnimaFindRooms[1]);
            static float FindFit => AnimaSourceVisualRules.SceneFit;

            // phase 5h: 1 lines moved to RaidDemoApp.AnimaShared.cs (shared with kept code)
            // find_cube_0 SCREEN_EFFECT: BackGround_Black + black BOTTOM flash; floor/manager tile grid.
            internal void DrawAnimaFindFloor()
            {
                if (!AnimaFindActive)
                {
                    return;
                }

                // v133c find_cube_0 frame 1 creates BackGround_Black.ani ([DELETE FADE] 1000 ms) for the opening action only -- it is not a
                //  pattern-long darkness (reference 27:12 shows the arena). Not from data: the opening's end is taken as the first finder
                //  (AnimaFindFirstPulseTicks); the black image itself is drawn as a black fill at the old .86.
                float since = (A.PresentationVisualTick - A.sim.NabelMechanicStartTick) / 60f,
                    open = RaidSimulation.AnimaFindFirstPulseTicks / 60f;
                float dark = since < open ? 1f : 1f - Mathf.Clamp01((since - open) / 1f);

                if (dark > 0)
                {
                    Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, .86f * dark));
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);

                // floor_custom_*: ordinary cells are DUMMY ANI (nothing drawn; the old grid of grey tiles is gone). A found cell shows the violet
                //  Off/Loop_00_03 tile and, when found, the gold On/Loop_bottom_00_02 (CREATE FADE IN 400, deleted after 1000 ms, FADE OUT 500).
                foreach (var o in A.sim.NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaFindCube && o.RoomId == A.ViewedRoom))
                {
                    for (int k = 0; k < o.Progress; k++)
                    {
                        var at = A.ScreenPoint(RaidSimulation.AnimaFindCubePosition(o, k));
                        float age = AnimaFindFoundAge(o, k);
                        A.AnimaClip("f1_tile_found", age, at, FindFit, FindFit);

                        if (age < 1.5f)
                        {
                            float a = age < .4f ? age / .4f : age < 1f ? 1f : 1f - (age - 1f) / .5f;
                            A.DrawEffect(
                                "ac_f1_tile_flash",
                                age,
                                at,
                                FindFit / Mathf.Max(.01f, EsKAnima("ac_f1_tile_flash")),
                                1,
                                new Color(1, 1, 1, Mathf.Clamp01(a)),
                                true);
                        }
                    }
                }

                GUI.matrix = view;
            }

            float EsKAnima(string id)
            {
                BkEffect e;
                return A.fx.TryGetValue(id, out e) && e.scale > 0 ? e.scale : 1f;
            }

            float AnimaFindFoundAge(NabelObjective o, int index)
            {
                foreach (var e in A.sim.Events)
                {
                    if (e.Kind == "NabelAnimaFindCube" && e.TargetId == o.OwnerId && Mathf.RoundToInt(e.Value) == index)
                    {
                        return e.Age + A.PresentationExtrapolation();
                    }
                }

                return 9f;
            }

            // engravedanima_sub at the map centre (find_cube_0 POS centermapX, 390): Proc idle, Attack_0_2 per finder.
            internal void DrawAnimaFindSub()
            {
                if (!AnimaFindActive)
                {
                    return;
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);
                var at = A.ScreenPoint(RaidSimulation.AnimaFindPixelToWorld(778, 390));
                var boom = A.sim.Zones.Where(z => z.Tag == "NabelAnimaFindBoom" && z.RoomId == A.ViewedRoom)
                    .OrderBy(z => z.Age)
                    .FirstOrDefault();
                float age = boom != null ? boom.Age + A.PresentationExtrapolation() : -1;

                if (age >= 0 && age < 2f)
                {
                    A.AnimaClip("f1_sub_attack", age, at, 1.05f, 1.05f);
                    A.AnimaClip("f1_sub_attack_sub", age, at, 1.05f, 1.05f);
                }
                else
                {
                    A.AnimaClip("f1_sub_attack", 1.95f, at, 1.05f, 1.05f); // Proc is a dummy ANI: hold the attack end pose between finders.
                }

                GUI.matrix = view; // v133c the shields are drawn around each body (DrawAnimaBodyShields)
            }

            internal bool DrawAnimaFindObjective(NabelObjective o)
            {
                if (o.Kind != NabelObjectiveKind.AnimaFindCube)
                {
                    return false;
                }

                if (!AnimaFindActive)
                {
                    return true;
                }

                // Found safe cubes: custom_00 rise to floatingheight 50 at scale 1.2, then the custom_01 loop.
                for (int k = 0; k < o.Progress; k++)
                {
                    var at = A.ScreenPoint(RaidSimulation.AnimaFindCubePosition(o, k));
                    float age = AnimaFindFoundAge(o, k), s = FindFit * 1.2f;

                    if (age < .6f)
                    {
                        A.AnimaClip("f1_safe_start_bottom", age, at, s, s);
                        A.AnimaClip("f1_safe_start", age, at - new Vector2(0, 50 * FindFit * Mathf.Clamp01(age / .42f)), s, s);
                    }
                    else
                    {
                        A.AnimaClip("f1_safe_loop", age, at - new Vector2(0, 50 * FindFit), s, s);
                    }
                }

                // safe_cube DISTANCE CHECK: WarningBox_LineUp2 pillar on the hidden cell while the owner stands near.
                if (o.State == 2)
                {
                    A.AnimaClip(
                        "f1_safe_pin",
                        (A.PresentationVisualTick - o.StateStartTick) / 60f,
                        A.ScreenPoint(o.Position),
                        FindFit,
                        FindFit);
                }

                DrawAnimaFindArrow(o);
                return true;
            }

            // find_manager INDICATE_WARNING: YELLOW ARC RING, SIZE 250 / 20 deg, ARC RING SIZE 150, 1900 ms,
            // following the player and aimed at the player's hidden safe cube. Finder cube rises over the sub-Anima.
            void DrawAnimaFindArrow(NabelObjective o)
            {
                var boom = A.sim.Zones.Where(z => z.Tag == "NabelAnimaFindBoom" && z.TargetId == o.OwnerId && z.RoomId == o.RoomId)
                    .OrderBy(z => z.Age)
                    .FirstOrDefault();

                if (boom == null)
                {
                    return;
                }

                float age = boom.Age + A.PresentationExtrapolation();

                if (age < 0 || age > 2.2f)
                {
                    return;
                }

                var owner = A.sim.Players.FirstOrDefault(p => p.Id == o.OwnerId);

                if (owner != null && age < 1.9f)
                {
                    // v133c the engine ARC RING from the original warning layers (was a Dawn dot wedge); aimed in world space at the safe cube
                    Vector2 d = (Vector2)o.Position - (Vector2)owner.Position;
                    float heading = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, k = 56f / RaidSimulation.Anima2PxX;
                    A.DrawSimpleWarningArc(A.ScreenPoint(owner.Position), 250 * k * 2, 150 * k * 2, heading, 20, age, 1.9f, .2f, 4);
                }

                // find_antimatter: Basic rise (220 ms) -> custom_00 change -> custom_01 loop -> custom_02 shoot at 1900 ms.
                var sub = A.ScreenPoint(RaidSimulation.AnimaFindPixelToWorld(778, 390)) - new Vector2(
                    0,
                    300 * FindFit * Mathf.Clamp01(age / .22f));
                float s = FindFit;

                if (age < .22f)
                {
                    A.AnimaClip("f1_find_rise", age, sub, s, s);
                }
                else if (age < .7f)
                {
                    A.AnimaClip("f1_find_change", age - .22f, sub, s, s);
                    A.AnimaClip("f1_find_start", age - .22f, sub, s, s);
                }
                else if (age < 1.9f)
                {
                    A.AnimaClip("f1_find_loop", age - .7f, sub, s, s);
                }
                else
                {
                    var hit = A.ScreenPoint(boom.Center);
                    A.AnimaClip("f1_find_shoot", age - 1.9f, Vector2.Lerp(sub, hit, Mathf.Clamp01((age - 1.9f) / .1f)), s, s);
                }
            }

            // target_warning: Clositer_Red SIZE200 (2000 ms) + SIZE130 (1300 ms) circles and the line pin; Boom on burst.
            internal bool DrawAnimaFindBoom(AttackZone z)
            {
                if (z.Tag != "NabelAnimaFindBoom")
                {
                    return false;
                }

                float age = z.Age + A.PresentationExtrapolation();

                if (age < 0)
                {
                    return true;
                }

                var at = A.ScreenPoint(z.Center);

                if (age >= z.Telegraph)
                {
                    float a = age - z.Telegraph;

                    if (a < 1.2f)
                    {
                        A.AnimaClip("f1_boom_bottom", a, at, FindFit, FindFit);
                        A.AnimaClip("f1_boom", a, at, FindFit, FindFit);
                    }

                    return true;
                }

                // v133c the two source CIRCLE warnings from the original layers (was a Dawn disc / ring): SIZE 200 over 2000 ms, SIZE 130 over 1300 ms
                A.DrawSimpleWarningCircle(at, 200 * FindFit, age, 2f, .2f, 0);
                A.DrawSimpleWarningCircle(at, 130 * FindFit, age, 1.3f, .2f, 0);
                A.AnimaClip("f1_pin", age, at, FindFit, FindFit);
                return true;
            }

            // checker custom_02: Shield passive on each successful player (start, then loop; back layer behind).
            void DrawAnimaFindShields(bool front)
            {
                if (!AnimaFindActive)
                {
                    return;
                }

                foreach (var o in A.sim.NabelObjectives.Where(o => o.Kind == NabelObjectiveKind.AnimaFindCube && !o.Active))
                {
                    var p = A.sim.Players.FirstOrDefault(x => x.Id == o.OwnerId && x.RoomId == A.ViewedRoom);

                    if (p == null)
                    {
                        continue;
                    }

                    float age = 9f;

                    foreach (var e in A.sim.Events)
                    {
                        if (e.Kind == "NabelAnimaFindShield" && e.TargetId == o.OwnerId)
                        {
                            age = e.Age + A.PresentationExtrapolation();
                        }
                    }

                    var at = A.ScreenAt(p.Position, 40);
                    float s = FindFit * 1.4f;
                    string id = age < .7f
                        ? (front ? "f1_shield_start_n" : "f1_shield_start_b")
                        : (front ? "f1_shield_loop_n" : "f1_shield_loop_b");
                    A.AnimaClip(id, age < .7f ? age : age - .7f, at, s, s);
                }
            }

            internal void DrawAnimaFindOverlay()
            {
                if (!AnimaFindActive)
                {
                    return;
                }
                // v133c the shields are drawn around each body (DrawAnimaBodyShields)
            }
        }
    }
}
