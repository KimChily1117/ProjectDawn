using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v184: presentation of Eldir phase 1's source normal attack 4 (group Build_Up; server RaidSimulation.EldirBuildAttack.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-buildup-20261114/stages.json):
    //   body   Normal_Casting_0 (Start) -> Attack_Scanner_0 (Shot)  |  Hook_Air_Start -> Hook_Air_Move (loop) -> Air_Scanner_0 -> Air_Scanner_2
    //          -> Hook_Air_End; the casting circles under Eldir: NormalCastingBlue Start (0 ms) / Loop (from 800 ms) / End (when the casting ends)
    //   pulse bomb   Ark_Start/StartSphere_00 -> Ark_Loop/LoopSphere_00 (Ready: [OBJECT SCALE] 1.2 over 100 ms) -> Ark_End/EndSphere_00
    //   sphere       Normal/PulseBullet_02 -> PulseBullet_01_Loop (revolving: RPM 40, RADIUS 30, ELLIPSE_RATE 29) -> Start/PulseSphere_00 ->
    //                Normal/PulseSphere_00 (bomb Ready) -> PulseSphere_00 (thrown) -> End/PulseBullet_02; landing: Bounce_Bottom/PulseSphereBounce_00
    //   explosion    pulse_exp PulseExpHalfSphere_06 (scale x 1.1) + PulseExpHalfSphere_Bottom at B_Pulse_Exp_Scale (1.5 / 1.2)
    //   warnings     [CREATE SIMPLE WARNING] CIRCLE: bomb GREEN 180 [NO GAUGE]; Set Clositer_Red 300 / 600 ms; fall VIOLET or Clositer_Red 300
    //                (last fall 400) / 1000 ms; pulse_bottom_exp radius x 2.
    // Not drawn yet: the TARGET CASTING gauges (Eldir's red screen gauge, the bomb's own gauge), the scanner SUB ANIs (SideScan / AirScan /
    //   Drone_Move / DroneLine), BounceSpeedLine, the [MOMENT MESSAGE]s, sounds. Two images the stacks name are not in the installed NPKs
    //   (commoneffect2/wave/wave056.img, hermitergon_02/effect/shine01.img): those layers stay empty.
    // Readings: the spheres start their revolution 120 degrees apart (source: a random axis angle each); Eldir's height in the air
    //   (120 after Hook_Air_Start, 150 while moving / building, down during Hook_Air_End's first four frames).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            int eldirBuCapKey = -1, eldirBuCapSlot = -1, eldirPulseCapSlot = -1;

            bool DrawEldirBuildUpBody(Vector2 at)
            {
                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirBuClock)
                    {
                        clock = zones[i];
                        break;
                    }
                }

                if (clock == null || clock.Age < 0)
                {
                    return false;
                }

                float age = clock.Age + A.PresentationExtrapolation();
                float face = clock.Facing < 0 ? -1f : 1f;
                int phase = clock.SourceAction;
                string clip;
                float t = age, lift = 0;

                switch (phase)
                {
                    case 1:
                        clip = "eldir_body_normal_casting_0";
                        break;
                    case 2:
                        clip = "eldir_body_attack_scanner_0";
                        break;
                    case 3:
                        clip = "eldir_body_hook_air_start";
                        lift = EldirPulseRules.HookHeight * Mathf.Clamp01((age - .69f) / .24f);
                        break; // [INTERPOLATION MOVE TARGET] [FRAME] 4 7 [OFFSET] 0 0 120
                    case 4:
                        clip = "eldir_body_hook_air_move";
                        t = Mathf.Repeat(age, 1.44f);
                        lift = Mathf.Lerp(EldirPulseRules.HookHeight, EldirPulseRules.AirHeight, Mathf.Clamp01(age / .5f));
                        break;
                    case 5:
                        clip = "eldir_body_air_scanner_0";
                        lift = EldirPulseRules.AirHeight;
                        break;
                    case 6:
                        clip = "eldir_body_air_scanner_2";
                        lift = EldirPulseRules.AirHeight;
                        break;
                    case 7:
                        clip = "eldir_body_hook_air_end";
                        lift = EldirPulseRules.AirHeight * (1 - Mathf.Clamp01(age / .36f));
                        break; // frame 4: [SET FLYING MARK] 0
                    default:
                        return false;
                }

                // NormalCastingBlue under and over Eldir: N_Casting_Start at 0, N_Casting_Loop from 800 ms, the End pair when the casting ends
                bool cast = phase == 1, castEnd = phase == 2 || phase == 3;

                if (cast)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip("eldir_cast_start_b", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_loop_b", age - .8f, at, face, 1);
                    }
                }
                else if (castEnd)
                {
                    A.AnimaClip("eldir_cast_end_b", age, at, face, 1);
                }

                var body = at - new Vector2(0, lift * EldirFitY);
                bool drawn = A.AnimaClip(clip, t, body, 1.05f * face, 1.05f);

                if (cast)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip("eldir_cast_start_n", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_loop_n", age - .8f, at, face, 1);
                    }
                }
                else if (castEnd)
                {
                    A.AnimaClip("eldir_cast_end_n", age, at, face, 1);
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = (int)(A.sim.TickIndex - clock.Age * 60f) * 8 + phase;

                    if (key != eldirBuCapKey)
                    {
                        eldirBuCapKey = key;
                        eldirBuCapSlot = -1;
                    }

                    if (slot != eldirBuCapSlot)
                    {
                        eldirBuCapSlot = slot;
                        Qa.Capture("eldir-buildup-" + A.sim.TickIndex.ToString("000000") + "-p" + phase + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // floor warnings of the bomb (called from DrawEldirBuildGround)
            void DrawEldirPulseGround(NabelObjective o, Vector2 at, float age)
            {
                if (o.Kind != NabelObjectiveKind.EldirPulseBomb)
                {
                    return;
                }

                if (o.State == 1)
                {
                    A.DrawSimpleWarningCircleAt(
                        at,
                        EbWarnPx(EldirPulseRules.BombWarnSize),
                        0,
                        Mathf.Clamp01(age / SwAppear),
                        1,
                        3); // GREEN [NO GAUGE]
                }
                else if (o.State == 3)
                {
                    A.DrawSimpleWarningCircle(at, EbWarnPx(EldirPulseRules.SetWarnSize), age, .6f, .2f, 0);
                }

                if (Qa.StateCaptures)
                {
                    int slot = A.sim.TickIndex / 60;

                    if (slot != eldirPulseCapSlot)
                    {
                        eldirPulseCapSlot = slot;
                        Qa.Capture("eldir-pulse-" + A.sim.TickIndex.ToString("000000") + ".png");
                    }
                }
            }

            void DrawEldirPulseBody(NabelObjective o)
            {
                var at = A.ScreenPoint(o.Position);
                float age = EbAge(o);

                if (o.Kind == NabelObjectiveKind.EldirPulseBomb)
                {
                    var c = at - new Vector2(0, 70 * EldirFitY); // [POS] .. 70
                    if (o.State == 0)
                    {
                        A.AnimaClip("eldir_pb_start", age, c);
                    }
                    else if (o.State == 1)
                    {
                        A.AnimaClip("eldir_pb_loop", Mathf.Repeat(age, 1.44f), c);
                    }
                    else if (o.State == 2)
                    {
                        float s = Mathf.Lerp(1f, 1.2f, Mathf.Clamp01(age / .1f));
                        A.AnimaClip("eldir_pb_loop", Mathf.Repeat(age, 1.44f), c, s, s);
                    }
                    else
                    {
                        float s = o.State == 3 ? 1.2f : 1f;
                        A.AnimaClip("eldir_pb_end", age, c, s, s);
                    }

                    return;
                }

                if (o.Kind != NabelObjectiveKind.EldirHep)
                {
                    return;
                }

                float life = (A.PresentationVisualTick - o.SpawnTick) / 60f;

                switch (o.State)
                {
                    case 0:
                        {
                            float ang = (life * 40f / 60f * 360f + o.Direction * 120f) * Mathf.Deg2Rad;
                            var p = at + new Vector2(
                                Mathf.Cos(ang) * 30f * EldirFitX,
                                (Mathf.Sin(ang) * 30f * .29f - EldirPulseRules.HepOrbitZ) * EldirFitY);

                            if (o.Progress == 1)
                            {
                                if (age < .66f)
                                {
                                    A.AnimaClip("eldir_hep_sphere_start", age, p);
                                }
                                else
                                {
                                    A.AnimaClip("eldir_hep_ready", Mathf.Repeat(age - .66f, .72f), p);
                                }
                            }
                            else
                            {
                                if (life < .72f)
                                {
                                    A.AnimaClip("eldir_hep_bullet_start", life, p);
                                }
                                else
                                {
                                    A.AnimaClip("eldir_hep_bullet_loop", Mathf.Repeat(life - .72f, .72f), p);
                                }
                            }

                            break;
                        }
                    case 1:
                    case 2:
                        {
                            float k = Mathf.Clamp01(age / (EldirPulseRules.HepFlightTicks / 60f));
                            float h = o.State == 1
                                ? Mathf.Lerp(o.Counter <= 1 ? EldirPulseRules.HepOrbitZ : 0f, EldirPulseRules.HepApexZ, k)
                                : Mathf.Lerp(EldirPulseRules.HepApexZ, 0f, k);
                            A.AnimaClip("eldir_hep_sphere", Mathf.Repeat(life, .72f), at - new Vector2(0, h * EldirFitY));
                            break;
                        }
                    default:
                        A.AnimaClip("eldir_hep_end", age, at - new Vector2(0, 50 * EldirFitY));
                        break; // Hep_End: [TELEPORT] .. MAP 50
                }
            }

            // the falls' and the explosions' warnings and effects (zones EldirHepFall / EldirPulseExp); the clock zone is logic only
            bool DrawEldirPulseZone(AttackZone z)
            {
                if (z.Tag == null)
                {
                    return false;
                }

                if ((object)z.Tag == (object)RaidSimulation.EldirBuClock || z.Tag == RaidSimulation.EldirBuClock)
                {
                    return true;
                }

                bool fall = z.Tag == RaidSimulation.EldirHepFall, exp = z.Tag == RaidSimulation.EldirPulseExp;

                if (!fall && !exp)
                {
                    return false;
                }

                var at = A.ScreenPoint(z.Center);
                float age = z.Age + A.PresentationExtrapolation(), tell = z.Telegraph;

                if (age < 0)
                {
                    return true;
                }

                float r = z.HalfSize.x * RaidSimulation.EldirPxX;
                int tone = z.GuardCue > 0 ? 1 : 0;
                A.DrawSimpleWarningCircle(at, EbWarnPx(2 * r), age, Mathf.Max(.02f, tell), fall ? .5f : .2f, tone);

                if (age >= tell)
                {
                    float e = age - tell;

                    if (fall)
                    {
                        A.AnimaClip("eldir_hep_bounce", e, at);
                    }
                    else
                    {
                        float s = r >= 250f ? 1.5f : r >= 180f ? 1.2f : 1f;
                        A.AnimaClip("eldir_pulse_exp_bottom", e, at, s, s);
                        A.AnimaClip("eldir_pulse_exp", e, at, s * 1.1f, s * 1.1f);
                    }
                }

                return true;
            }
        }
    }
}
