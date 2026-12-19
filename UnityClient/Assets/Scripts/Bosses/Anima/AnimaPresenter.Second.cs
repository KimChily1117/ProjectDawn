using System.Linq;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    // Anima phase 2 first groggy (cube_defense) presentation, v59. Source art imported by
    // Tools/ImportAnimaNeutralizeArt.py (stages a2_*). Server timings stay authoritative.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class AnimaPresenter
        { // phase 5h: moved from RaidDemoApp
            internal bool AnimaSecondCubeActive => A.sim != null
                && A.sim.IsNabel
                && A.sim.NabelStage == 0
                && A.sim.NabelBossPhase == 2
                && A.sim.NabelMechanicKind == 0;

            // SIMPLE WARNING AREA GENERATOR: Boom_05 + Bottom_00 spread along the band (AUTO CREATE
            // DISTANCE 170 px, SCALE .6-.7). Hidden until the band fires; the ARC RING warning carries the charge.
            internal void DrawAnimaArcBand(AttackZone z)
            {
                float age = z.Age + A.PresentationExtrapolation() - z.Telegraph;

                if (age < 0 || age > z.ActiveTime + z.Recovery)
                {
                    return;
                }

                float mid = (z.InnerRadius + z.Radius) * .5f, arcWorld = Mathf.Max(.1f, mid * z.AngleDegrees * Mathf.Deg2Rad);
                int count = Mathf.Clamp(
                    Mathf.CeilToInt(arcWorld / (170f / RaidSimulation.Anima2PxX)),
                    1,
                    12); // AUTO CREATE DISTANCE 170 px
                for (int i = 0; i < count; i++)
                {
                    float a = (z.RotationDegrees - z.AngleDegrees * .5f + z.AngleDegrees * (i + .5f) / count) * Mathf.Deg2Rad;
                    var at = A.ScreenPoint((Vector2)z.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * mid);
                    float s = AnimaSourceVisualRules.SceneFit * (.6f + .1f * ((i * 7 + z.HitIndex * 3) % 10) / 10f);
                    A.AnimaClip("a2_arc_bottom", age, at, s, s);
                    A.AnimaClip("a2_arc_boom", age, at, s, s);
                }
            }

            // antimatter anti_custom_01: AnimaCube02 descends from Z700 to the warned point over warning_time.
            internal void DrawAnimaBombFall(AttackZone z, Vector2 at)
            {
                float p = Mathf.Clamp01((z.Age + A.PresentationExtrapolation()) / Mathf.Max(.01f, z.Telegraph));
                float s = AnimaSourceVisualRules.SceneFit;
                A.AnimaClip("a2_anti_cube", z.Age, at - new Vector2(0, 350 * (1 - p)), s, s);
            }

            internal void DrawAnimaBombImpact(AttackZone z, Vector2 at)
            {
                float age = z.Age + A.PresentationExtrapolation() - z.Telegraph;
                float s = AnimaSourceVisualRules.SceneFit;
                A.AnimaClip("a2_anti_bottom", age, at, s * .8f, s * .8f);
                A.AnimaClip("a2_anti_boom", age, at, s, s);
            }

            // other_cube: EnergeCube02_Loop_00, floating 70 with SET FLOATING WAVE 10/1500ms, GREEN SIZE100 marker.
            internal bool DrawAnimaSecondCube(NabelObjective o, Vector2 at)
            {
                if (!AnimaSecondCubeActive || o.Kind != NabelObjectiveKind.Dice)
                {
                    return false;
                }

                float s = AnimaSourceVisualRules.SceneFit, t = A.PresentationVisualTick / 60f;
                A.DrawSimpleWarningCircleAt(
                    at,
                    100 * s,
                    0,
                    1,
                    1,
                    3); // other_cube [CREATE SIMPLE WARNING] CIRCLE 100 GREEN (was a Dawn disc / ring)
                float wave = Mathf.Sin(t * Mathf.PI * 2 / 1.5f) * 10;
                A.AnimaClip("a2_cube_loop", t, at - new Vector2(0, 70 + wave), s, s);
                DrawAnimaSecondFill(o, at);
                return true;
            }

            // anima_sub at the personal-room centre: Stay.ani, Attack_0_0 + Sword while its ARC RING runs.
            internal void DrawAnimaSecondClone()
            {
                if (!AnimaSecondCubeActive || A.ViewedRoom == RaidSimulation.BossRoom)
                {
                    return;
                }

                if (!A.sim.NabelObjectives.Any(o => o.Active && o.Kind == NabelObjectiveKind.Dice && o.RoomId == A.ViewedRoom))
                {
                    return;
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);
                var at = A.ScreenPoint(Vector2.zero);
                const float s = 1.05f;
                var warn = A.sim.Zones.Where(z => z.Tag == "NabelAnimaArcWarning" && z.RoomId == A.ViewedRoom)
                    .OrderByDescending(z => z.Age)
                    .FirstOrDefault();
                var band = A.sim.Zones.Where(z => z.Tag == "NabelAnimaLure" && z.RoomId == A.ViewedRoom)
                    .OrderByDescending(z => z.Age)
                    .FirstOrDefault();
                float attack = warn != null ? warn.Age : band != null ? band.Age : -1;

                if (attack >= 0)
                {
                    A.AnimaClip("a2_clone_attack", attack, at, s, s);
                    A.AnimaClip("a2_clone_sword", attack, at, s, s);
                }
                else
                {
                    A.AnimaClip("a2_clone_stay", A.PresentationVisualTick / 60f, at, s, s);
                }

                GUI.matrix = view;
            }
            // custom_01: AnimaEnergyCube02RadialBoom_00 at 50% on each fill (detected from confirmed Progress).
            readonly System.Collections.Generic.Dictionary<int, (int progress, float tick)> animaCubeFill = new System.Collections.Generic.Dictionary<int, (int, float)>();

            void DrawAnimaSecondFill(NabelObjective o, Vector2 at)
            {
                if (!animaCubeFill.TryGetValue(o.Id, out var seen) || o.Progress < seen.progress)
                {
                    animaCubeFill[o.Id] = (o.Progress, -999);
                    return;
                }

                if (o.Progress > seen.progress)
                {
                    seen = (o.Progress, A.PresentationVisualTick);
                    animaCubeFill[o.Id] = seen;
                }

                float age = (A.PresentationVisualTick - seen.tick) / 60f;

                if (age < 0 || age > 1.2f)
                {
                    return;
                }

                float s = AnimaSourceVisualRules.SceneFit * .5f;
                A.AnimaClip("a2_cube_fill", age, at - new Vector2(0, 70), s, s);
            }
        }
    }
}
