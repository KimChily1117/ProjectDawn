using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v190: presentation of Eldir phase 1's source normal attacks 14 / 17 (group D_M; server RaidSimulation.EldirDroneMissile.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-dronemissile-20261114/stages.json; the drone's appear,
    //  up / down ANIs come from the attack 8 / 13 imports):
    //   body    14: Normal_Casting_0 | Hook_Air_Start / Move / End | Normal_Casting_0 (D_M_1, D_M_2) with NormalCasting effects;
    //           17: Normal_Casting_0 frames 0-6 repeated until 8400 ms, then the rest, with ExCasting effects
    //   drone   Appear/Drone1Appear_Drone + _Bottom (BOTTOM), height 50 -> Drone_Rotate_0 / _1 ([SET FRAME] 8 / 4) | Drone_Direction_Right /
    //           Up / Down
    //   missile PulseBullet_02 (Start_DM) -> PulseBullet_00_Loop -> End/PulseBullet_02 (AirExp) -> Exp/PulseExpSphere_00 [SCALE PERCENT] 50
    //   warnings  D_M_1 / D_M_2 CIRCLE 200 (2000 + 200 ms); target set CIRCLE 200 (1000 + 2200 ms); missile CIRCLE 60 NO GAUGE following;
    //             explosion CIRCLE 200 (700 + 200 ms) following
    // Not drawn: the missiles' tails ([draw tail]), Drone_Out_M's destroy animation, the TARGET CASTING gauge, sounds.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            bool DrawEldirDroneMissileBody(Vector2 at)
            {
                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirDmClock)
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
                float t = age, lift = 0, h = EldirMissileRules.HookHeight;
                bool normal = false, ex = false;

                switch (phase)
                {
                    case 1:
                        clip = "eldir_body_normal_casting_0";
                        normal = true;
                        break;
                    case 2:
                        clip = "eldir_body_hook_air_start";
                        lift = h * Mathf.Clamp01((age - .69f) / .24f);
                        break;
                    case 3:
                        clip = "eldir_body_hook_air_move";
                        t = Mathf.Repeat(age, 1.44f);
                        lift = h;
                        break;
                    case 4:
                        clip = "eldir_body_hook_air_end";
                        lift = h * (1 - Mathf.Clamp01(age / .36f));
                        break;
                    case 5:
                    case 6:
                        clip = "eldir_body_normal_casting_0";
                        normal = true;
                        break;
                    case 10:
                        clip = "eldir_body_normal_casting_0";
                        t = age < 8.4f ? Mathf.Repeat(age, .84f) : .84f + (age - 8.4f);
                        ex = true;
                        break;
                    default:
                        return false;
                }

                string b = ex ? "eldir_cast_ex_" : "eldir_cast_";

                if (normal || ex)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip(b + "start_b", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip(b + "loop_b", age - .8f, at, face, 1);
                    }
                }

                bool drawn = A.AnimaClip(clip, t, at - new Vector2(0, lift * EldirFitY), 1.05f * face, 1.05f);

                if (normal || ex)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip(b + "start_n", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip(b + "loop_n", age - .8f, at, face, 1);
                    }
                }

                return drawn;
            }

            // floor: appear rings and warnings
            void DrawEldirMissileGround()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    var z = zones[i];

                    if (z.Tag != RaidSimulation.EldirDmClock || (z.SourceAction != 5 && z.SourceAction != 6))
                    {
                        continue;
                    }

                    float age = z.Age + A.PresentationExtrapolation();
                    var c = A.ScreenPoint(RaidSimulation.EldirMap(
                        RaidSimulation.EldirCentreX + (z.SourceAction == 5 ? -1 : 1) * EldirMissileRules.SetOffsetX,
                        EldirMissileRules.SetY));
                    A.DrawSimpleWarningCircle(c, EbWarnPx(EldirMissileRules.WarnSize), age, 2f, .2f, 0);
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    float age = EbAge(o);

                    if (o.Kind == NabelObjectiveKind.EldirMissileDrone)
                    {
                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_ld_appear_b", age, A.ScreenPoint(o.Position));
                        }

                        if (o.Variant == 1)
                        {
                            float life = o.State == 0 ? age : age + EldirMissileRules.AppearTicks / 60f;

                            if (life < 3.2f)
                            {
                                A.DrawSimpleWarningCircle(A.ScreenPoint(o.Anchor), EbWarnPx(EldirMissileRules.WarnSize), life, 1f, 2.2f, 0);
                            }
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirDroneMissile)
                    {
                        var at = A.ScreenPoint(o.Position);

                        if (o.State == 1)
                        {
                            A.DrawSimpleWarningCircleAt(at, EbWarnPx(EldirMissileRules.FollowSize), 0, 1, 1, 0); // NO GAUGE
                        }
                        else if (o.State == 2)
                        {
                            A.DrawSimpleWarningCircle(at, EbWarnPx(EldirMissileRules.WarnSize), age, .7f, .2f, 0);
                        }
                    }
                }
            }

            // drones and missiles (over the actors)
            void DrawEldirMissileCover()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    float age = EbAge(o);

                    if (o.Kind == NabelObjectiveKind.EldirMissileDrone)
                    {
                        var at = A.ScreenPoint(o.Position) - new Vector2(0, EldirMissileRules.DroneZ * EldirFitY);
                        float face = o.Direction < 0 ? -1f : 1f;

                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_ld_appear", age, at, face, 1);
                            continue;
                        }

                        if (o.Variant <= 1)
                        {
                            A.AnimaClip(
                                o.Variant == 0 ? "eldir_dm_rotate0" : "eldir_dm_rotate1",
                                (o.Variant == 0 ? 8 : 4) * .12f + age,
                                at,
                                face,
                                1);
                        }
                        else if (o.Variant == 2)
                        {
                            A.AnimaClip("eldir_dm_right", Mathf.Repeat(age, .24f), at, face, 1);
                        }
                        else
                        {
                            A.AnimaClip(o.Variant == 3 ? "eldir_sp_up" : "eldir_sp_down", Mathf.Repeat(age, .2f), at, face, 1);
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.EldirDroneMissile)
                    {
                        var at = A.ScreenPoint(o.Position) - new Vector2(0, o.StartHeight * EldirFitY);
                        float face = o.Direction < 0 ? -1f : 1f;

                        if (o.State == 0)
                        {
                            A.AnimaClip("eldir_dm_bullet_start", age, at, face, 1);
                        }
                        else if (o.State == 1)
                        {
                            A.AnimaClip("eldir_dm_bullet", Mathf.Repeat(age, .72f), at, face, 1);
                        }
                        else if (o.State == 2)
                        {
                            A.AnimaClip("eldir_dm_bullet_end", age, at, face, 1);
                        }
                        else
                        {
                            A.AnimaClip("eldir_dm_exp", age, at, .5f * face, .5f);
                        }
                    }
                }
            }

            bool EldirMissileZone(AttackZone z)
            {
                var t = z.Tag;
                return t != null && (t == RaidSimulation.EldirDmClock || t == RaidSimulation.EldirDroneMissileHit);
            }
        }
    }
}
