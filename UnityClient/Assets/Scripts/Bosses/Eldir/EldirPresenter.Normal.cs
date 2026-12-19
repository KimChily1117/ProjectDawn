using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v183: presentation of Eldir phase 1's source normal attack 0 (Missile; server RaidSimulation.EldirNormal.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-normal-20261114/stages.json):
    //   body  eldir_body_normal_casting_0 (attack_0_missile_0, until 1200 ms) -> eldir_body_attack_scanner_0 (_1, until 2650 ms)
    //         -> eldir_body_upattack_scanner_0 (_2, until 5190 ms) -> eldir_body_upattack_scanner_0 (_3, 2690 ms)
    //   missile  PulseBullet_02 (Start, 720 ms) / PulseBullet_00_Loop (flight), explosion PulseExpHalfSphere_06 + _Bottom at OBJECT SCALE 0.5
    //   warnings  [CREATE SIMPLE WARNING] SIZE 200 200, TIME 1000, Clositer_Red; the regular missile's own SIZE 60 VIOLET marker.
    // Not drawn yet: the scanner SUB ANIs (SideScan / VerticalScan), the casting circles under Eldir (NormalCastingBlue), the missile tails,
    //   the spline of the flight (a straight rise-and-fall arc stands in), sounds. The target_set markers have no image in the source (DUMMY ANI).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            float EldirFitX => 56f / RaidSimulation.EldirPxX;
            float EldirFitY => A.WorldScreenY / RaidSimulation.EldirPxY;

            bool DrawEldirNormalZone(AttackZone z)
            {
                if (z.Tag == null || !z.Tag.StartsWith("EldirMs", StringComparison.Ordinal))
                {
                    return false;
                }

                if (z.Tag == RaidSimulation.EldirMsClock || z.Tag == RaidSimulation.EldirMsTarget)
                {
                    return true; // logic only
                }

                var at = A.ScreenPoint(z.Center);
                float age = z.Age + A.PresentationExtrapolation(), tell = z.Telegraph;
                bool regular = z.Tag == RaidSimulation.EldirMsRegular;
                var from = A.ScreenPoint(z.Offset);

                if (age < 0)
                {
                    // regular missile: Start_0 (720 ms) at the marker, then it waits there for 1000 ms with its violet marker
                    if (regular && age >= -1.72f)
                    {
                        float s = age + 1.72f;
                        var hover = from - new Vector2(0, 100 * EldirFitY);

                        if (s < .72f)
                        {
                            A.AnimaClip("eldir_ms_start", s, hover, 1.05f, 1.05f);
                        }
                        else
                        {
                            A.AnimaClip("eldir_ms_bullet", s - .72f, hover, 1.05f, 1.05f);
                        }

                        A.DrawSimpleWarningCircle(from, 60 * EldirFitX, s, .72f, .1f, 1, true, EldirBuildRules.Depth);
                    }

                    return true;
                }

                if (age < tell)
                {
                    A.DrawSimpleWarningCircleAlpha(at, 200 * EldirFitX, age, 1f, .2f, 0, .5f, regular ? .5f : .15f);
                    float t = Mathf.Clamp01(age / tell);
                    float lift = regular ? 100f : 180f; // launch heights: the marker's Z 100 / Eldir's MAP 180
                    var p = Vector2.Lerp(from, at, t) - new Vector2(0, (lift * (1 - t) + 220f * 4 * t * (1 - t)) * EldirFitY);
                    A.AnimaClip("eldir_ms_bullet", age, p, 1.05f, 1.05f);
                    return true;
                }

                float e = age - tell;

                if (e < 1f)
                {
                    A.AnimaClip("eldir_ms_exp_bottom", e, at, .5f * 1.05f, .5f * 1.05f);
                    A.AnimaClip("eldir_ms_exp", e, at, .5f * 1.05f, .5f * 1.05f);
                }

                return true;
            }
            // Eldir's body during the Missile attack: the four actions' own BASE ANIs on the clock zone's age (the same rule as Anima's attack
            //  clips: the start tick comes from the zone, so snapshots and prediction replays never restart it).
            int eldirCapKey = -1, eldirCapSlot = -1;

            bool DrawEldirAttackBody(Vector2 at)
            {
                if (A.sim.NabelStage != 1 || A.sim.NabelBossPhase != 1 || A.sim.Boss.StaggerTime > 0)
                {
                    return false;
                }

                if (A.sim.NabelMechanicVulnerable)
                {
                    return EldirDaGroggyClock()
                        && DrawEldirDroneArcBody(at); // v192c attack 20's Lesser_Groggy runs inside the vulnerable window
                }

                if (DrawEldirDroneLaserBody(at))
                {
                    return true; // v186 attack 8 (EldirPresenter.DroneLaser.cs)
                }

                if (DrawEldirDroneSprayBody(at))
                {
                    return true; // v188 attack 13 (EldirPresenter.DroneSpray.cs)
                }

                if (DrawEldirDroneMissileBody(at))
                {
                    return true; // v190 attacks 14 / 17 (EldirPresenter.DroneMissile.cs)
                }

                if (DrawEldirDroneArcBody(at))
                {
                    return true; // v192 attacks 19 / 20 (EldirPresenter.DroneArc.cs)
                }

                if (DrawEldirPopUpBody(at))
                {
                    return true; // v185 attack 24 (EldirPresenter.PopUp.cs)
                }

                if (DrawEldirBuildUpBody(at))
                {
                    return true; // v184 attack 4 (EldirPresenter.BuildAttack.cs)
                }

                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if ((object)zones[i].Tag == (object)RaidSimulation.EldirMsClock || zones[i].Tag == RaidSimulation.EldirMsClock)
                    {
                        clock = zones[i];
                        break;
                    }
                }

                if (clock == null || clock.Age < 0 || clock.Age >= RaidSimulation.EldirMsSeconds)
                {
                    return false;
                }

                float age = clock.Age + A.PresentationExtrapolation();
                float face = clock.Facing < 0 ? -1f : 1f;
                string clip;
                float t;

                if (age < RaidSimulation.EldirMsAct1)
                {
                    clip = "eldir_body_normal_casting_0";
                    t = age;
                }
                else if (age < RaidSimulation.EldirMsAct2)
                {
                    clip = "eldir_body_attack_scanner_0";
                    t = age - RaidSimulation.EldirMsAct1;
                }
                else if (age < RaidSimulation.EldirMsAct3)
                {
                    clip = "eldir_body_upattack_scanner_0";
                    t = age - RaidSimulation.EldirMsAct2;
                }
                else
                {
                    clip = "eldir_body_upattack_scanner_0";
                    t = age - RaidSimulation.EldirMsAct3;
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = (int)(A.sim.TickIndex - clock.Age * 60f);

                    if (key != eldirCapKey)
                    {
                        eldirCapKey = key;
                        eldirCapSlot = -1;
                    }

                    if (slot != eldirCapSlot)
                    {
                        eldirCapSlot = slot;
                        Qa.Capture("eldir-missile-" + key + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return A.AnimaClip(clip, t, at, 1.05f * face, 1.05f);
            }
        }
    }
}
