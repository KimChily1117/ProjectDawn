using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v185: presentation of Eldir phase 1's source normal attack 24 (group Pop_Up; server RaidSimulation.EldirPopUp.cs).
    // Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/eldir-popup-20261114/stages.json):
    //   body   Normal_Casting_0 (Pop_Up_0) | Hook_Air_Start / Move / End | SuperGun_Casting_0 (Pop_Up_1: frames 0-4, then 2-4 again:
    //          [FRAME] 5 -> [SET FRAME] 2) -> SuperGun_Casting_2 -> SuperGun_Aim (loop) -> SuperGun_Shot -> SuperGun_Reload
    //   casting circles  ExCastingBlue Start (0 ms) / Loop (800 ms) with Pop_Up_0; NormalCastingBlue End when Pop_Up_1 starts;
    //          TwoHandCastingBlue Start (0 ms) / Loop (1150 ms) with Pop_Up_1; FrontGunCasting_01 1500 ms into Pop_Up_3
    //   popups ([layer] COVER, [SET ALPHA] 150): Popup1 (blue wide) / Popup2 (red) / Popup3 (blue high) Start, NormalLoop, GlitchLoop, Exp, End
    //   crosshair  CrossHairAtk Start / Loop / Shot / End at z 96; the mark over the target TargetMark_00 / _02 / _04 at z 50
    //   pulses (made at the crosshair with [USE OBJECT ZPOS]): PusleLine_01 -> PusleLine_End_00 (two along x at +-100 px, two turned 90
    //          degrees at z +-100); CirclePulseStart_02 / _00 -> CirclePulseLoop_02 / _00 (from 1000 ms) -> CirclePulseBoom_03 / _00
    // Not drawn: the TARGET CASTING screen gauge with the target's face; layers that need the engine's GRAYCOLOURIZE / DISTORT shaders
    //   (the importer lists them as unsupported); sounds. The ring's random [ROTATE BY DEGREE] is not applied.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class EldirPresenter
        { // phase 5c: moved from RaidDemoApp
            int eldirPuCapKey = -1, eldirPuCapSlot = -1;
            const float EldirPopAlpha = 150f / 255f;

            bool DrawEldirPopUpBody(Vector2 at)
            {
                AttackZone clock = null;
                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i].Tag == RaidSimulation.EldirPuClock)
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
                    case 5:
                        clip = "eldir_body_normal_casting_0";
                        break;
                    case 2:
                        clip = "eldir_body_hook_air_start";
                        lift = EldirPopRules.HookHeight * Mathf.Clamp01((age - .69f) / .24f);
                        break; // [INTERPOLATION MOVE TARGET] [FRAME] 4 7 [OFFSET] 0 0 120
                    case 3:
                        clip = "eldir_body_hook_air_move";
                        t = Mathf.Repeat(age, 1.44f);
                        lift = EldirPopRules.HookHeight;
                        break;
                    case 4:
                        clip = "eldir_body_hook_air_end";
                        lift = EldirPopRules.HookHeight * (1 - Mathf.Clamp01(age / .36f));
                        break; // frame 4: [SET FLYING MARK] 0
                    case 6:
                        clip = "eldir_body_supergun_casting_0";
                        t = age < .75f ? age : .3f + Mathf.Repeat(age - .75f, .45f);
                        break;
                    case 7:
                        clip = "eldir_body_supergun_casting_2";
                        break;
                    case 8:
                        clip = "eldir_body_supergun_aim";
                        t = Mathf.Repeat(age, .45f);
                        break;
                    case 9:
                        clip = "eldir_body_supergun_shot";
                        break;
                    case 10:
                        clip = "eldir_body_supergun_reload";
                        break;
                    default:
                        return false;
                }

                bool cast = phase == 1 || phase == 5, two = phase == 6;

                if (cast)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip("eldir_cast_ex_start_b", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_ex_loop_b", age - .8f, at, face, 1);
                    }
                }
                else if (two)
                {
                    A.AnimaClip("eldir_cast_end_b", age, at, face, 1);

                    if (age < 1.15f)
                    {
                        A.AnimaClip("eldir_cast_th_start_b", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_th_loop_b", age - 1.15f, at, face, 1);
                    }
                }

                var body = at - new Vector2(0, lift * EldirFitY);
                bool drawn = A.AnimaClip(clip, t, body, 1.05f * face, 1.05f);

                if (cast)
                {
                    if (age < .8f)
                    {
                        A.AnimaClip("eldir_cast_ex_start_n", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_ex_loop_n", age - .8f, at, face, 1);
                    }
                }
                else if (two)
                {
                    A.AnimaClip("eldir_cast_end_n", age, at, face, 1);

                    if (age < 1.15f)
                    {
                        A.AnimaClip("eldir_cast_th_start_n", age, at, face, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_cast_th_loop_n", age - 1.15f, at, face, 1);
                    }
                }
                else if (phase == 8 && age >= 1.5f)
                {
                    A.AnimaClip("eldir_frontgun", age - 1.5f, at, face, 1);
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = (int)(A.sim.TickIndex - clock.Age * 60f) * 16 + phase;

                    if (key != eldirPuCapKey)
                    {
                        eldirPuCapKey = key;
                        eldirPuCapSlot = -1;
                    }

                    if (slot != eldirPuCapSlot)
                    {
                        eldirPuCapSlot = slot;
                        Qa.Capture("eldir-popup-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }
            static readonly string[] EldirPopPrefix = { "eldir_pop_red_", "eldir_pop_wide_", "eldir_pop_high_" };

            // COVER pass: popups, the crosshair and its mark, the pulses (called after the actors)
            void DrawEldirPopCover()
            {
                if (A.sim == null || !A.sim.IsNabel || A.sim.NabelStage != 1)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                var keep = A.animaClipTint;
                A.animaClipTint = new Color(EldirPopAlpha, EldirPopAlpha, EldirPopAlpha, EldirPopAlpha);

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.EldirPopScreen || o.State == 0)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(o.Position);

                    if (at.x < -320 || at.x > Screen.width + 320 || at.y < -240 || at.y > Screen.height + 240)
                    {
                        continue;
                    }

                    float age = EbAge(o);
                    string p = EldirPopPrefix[o.Variant < 0 || o.Variant > 2 ? 1 : o.Variant];

                    switch (o.State)
                    {
                        case 1:
                            A.AnimaClip(p + "start", age, at);
                            break;
                        case 2:
                            A.AnimaClip(p + "loop", Mathf.Repeat(age, .42f), at);
                            break;
                        case 3:
                            A.AnimaClip(p + "glitch", Mathf.Repeat(age, .48f), at);
                            break;
                        case 4:
                            A.AnimaClip(p + "exp", age, at);
                            break;
                        default:
                            A.AnimaClip(p + "end", age, at);
                            break;
                    }
                }

                A.animaClipTint = keep;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.EldirPopAim || o.State >= 4)
                    {
                        continue;
                    }

                    var at = A.ScreenPoint(o.Position) - new Vector2(0, EldirPopRules.AimZ * EldirFitY);
                    float age = EbAge(o);

                    if (o.State == 0)
                    {
                        A.AnimaClip("eldir_pop_aim_start", age, at);
                    }
                    else if (o.State == 1)
                    {
                        A.AnimaClip("eldir_pop_aim_loop", Mathf.Repeat(age, .9f), at);
                    }
                    else if (o.State == 2)
                    {
                        A.AnimaClip("eldir_pop_aim_shot", age, at);
                    }
                    else
                    {
                        A.AnimaClip("eldir_pop_aim_end", age, at);
                    }

                    if (o.State <= 1)
                    { // pop_up_target: follows the marked player for 4000 ms, then its End
                        PlayerState target = null;
                        var ps = A.sim.Players;

                        for (int k = 0; k < ps.Count; k++)
                        {
                            if (ps[k].Id == o.OwnerId)
                            {
                                target = ps[k];
                                break;
                            }
                        }

                        float since = (A.PresentationVisualTick - o.SpawnTick) / 60f;

                        if (target != null && target.Hp > 0 && since < 4.46f)
                        {
                            Vector2 shown;
                            var tp = A.ScreenPoint(A.displayPositions.TryGetValue(target.Id, out shown)
                                ? shown
                                : (Vector2)target.Position) - new Vector2(0, 50 * EldirFitY);

                            if (since < .8f)
                            {
                                A.AnimaClip("eldir_pop_mark_start", since, tp);
                            }
                            else if (since < 4f)
                            {
                                A.AnimaClip("eldir_pop_mark_loop", Mathf.Repeat(since - .8f, 1.14f), tp);
                            }
                            else
                            {
                                A.AnimaClip("eldir_pop_mark_end", since - 4f, tp);
                            }
                        }
                    }
                }

                var zones = A.sim.Zones;

                for (int i = 0; i < zones.Count; i++)
                {
                    var z = zones[i];

                    if (z.Tag == null || z.Age < 0)
                    {
                        continue;
                    }

                    bool line = z.Tag == RaidSimulation.EldirPopSlash, ring = z.Tag == RaidSimulation.EldirPopRadial;

                    if (!line && !ring)
                    {
                        continue;
                    }

                    float age = z.Age + A.PresentationExtrapolation(), tell = z.Telegraph;

                    if (ring)
                    {
                        var at = A.ScreenPoint(z.Center) - new Vector2(0, EldirPopRules.AimZ * EldirFitY);

                        if (age < 1f)
                        {
                            A.AnimaClip("eldir_pop_ring_start_b", age, at);
                            A.AnimaClip("eldir_pop_ring_start_c", age, at);
                        }
                        else if (age < tell)
                        {
                            A.AnimaClip("eldir_pop_ring_loop_b", age - 1f, at);
                            A.AnimaClip("eldir_pop_ring_loop_c", age - 1f, at);
                        }
                        else
                        {
                            A.AnimaClip("eldir_pop_ring_boom_b", age - tell, at);
                            A.AnimaClip("eldir_pop_ring_boom_c", age - tell, at);
                        }

                        continue;
                    }

                    bool along = z.SourceAction == 0;
                    float side = z.Facing < 0 ? -1f : 1f;
                    var c = A.ScreenPoint(z.Offset) - new Vector2(0, EldirPopRules.AimZ * EldirFitY);
                    var p = along
                        ? c + new Vector2(side * EldirPopRules.SlashOffset * EldirFitX, 0)
                        : c - new Vector2(0, side * EldirPopRules.SlashOffset * EldirFitY);
                    var saved = GUI.matrix;

                    if (!along)
                    {
                        RotateLocal(side > 0 ? -90f : 90f, p);
                    }

                    if (age < tell)
                    {
                        A.AnimaClip("eldir_pop_line", age, p, along ? side : 1, 1);
                    }
                    else
                    {
                        A.AnimaClip("eldir_pop_line_end", age - tell, p, along ? side : 1, 1);
                    }

                    GUI.matrix = saved;
                }
            }

            // the attack's zones are drawn by the cover pass / the popups' own animations: no generic floor shape
            bool EldirPopZone(AttackZone z)
            {
                var t = z.Tag;

                if (t == null)
                {
                    return false;
                }

                return t == RaidSimulation.EldirPuClock
                    || t == RaidSimulation.EldirPopExp
                    || t == RaidSimulation.EldirPopShot
                    || t == RaidSimulation.EldirPopSlash
                    || t == RaidSimulation.EldirPopRadial;
            }
        }
    }
}
