using System;
using System.Collections.Generic;

namespace DnfRaidDemo
{
    // PROJECT RULE: read-ahead windows only, derived from the 2026-12-12 raid4 hitch log.
    // Nothing here controls combat, damage, animation times or which effects are drawn.
    internal static class ErgonAtlasPlan
    {
        internal enum Window { None, Opening, Arrival, Main, GiantIntro, GiantEarly, GiantLate, Final, Ex, Wipe, FinalArrival }

        internal enum Segment { Outside, Opening, Main, Giant, Final }

        // PROJECT RULE: only this encounter's sheets are candidates for eviction
        // when its phase changes. Warnings, cut-ins, healing and damage text are shared.
        internal static bool SharedAcrossPhases(string key) => !key.StartsWith("Ergon/", StringComparison.Ordinal);

        // PROJECT RULE: retirement follows the actual encounter, not the next prefetch window.
        // The two transition scenes can still draw the previous segment's sprites.
        internal static bool Retired(string key, Segment active, int ex)
        {
            if (!key.StartsWith("Ergon/", StringComparison.Ordinal)) return false;
            if (active == Segment.Outside) return true;
            int i = key.StartsWith("Ergon/full/", StringComparison.Ordinal) ? 11 : 6;
            bool Is(string prefix) => string.CompareOrdinal(key, i, prefix, 0, prefix.Length) == 0;
            if (Is("ergon_")) return active != Segment.Opening;
            if (Is("ergon2_"))
                return active == Segment.Final || (active == Segment.Giant && !Is("ergon2_g_")
                    && !Is("ergon2_giantscratch_") && !Is("ergon2_etc_20_") && !Is("ergon2_etc_155") && !Is("ergon2_etc_21"));
            if (active != Segment.Final || ex < 0) return false;
            foreach (var prefix in ExPrefixes)
            {
                int n = i + prefix.Length;
                if (Is(prefix) && key.Length > n + 1 && key[n + 1] == '_')
                    return key[n] - '0' != ex;
            }
            return false;
        }

        static readonly string[] ExPrefixes = { "ergon3_attack_ex_", "ergon3_a_attack_ex_", "ergon3_po_attack_ex_" };

        // PROJECT RULE: share only byte-identical images with identical sprite rows.
        // Individual effects keep their own clocks, anchors and blend modes.
        static readonly Dictionary<string, string> SharedPages = BuildSharedPages();
        static Dictionary<string, string> BuildSharedPages()
        {
            var pages = new Dictionary<string, string>(StringComparer.Ordinal);
            const string root = "Ergon/full/ergon3_a_";
            void Share(string name, string canonical) => pages[root + name] = root + canonical;

            foreach (var slot in new[] { 0, 2, 3, 4, 6, 9 })
            {
                string prefix = "attack_" + slot + "_effect_timebulletcasting_";
                Share(prefix + "back", "casting_effect_timebulletcasting_back");
                if (slot != 4) Share(prefix + "26", "casting_effect_timebulletcasting_26");
                if (slot == 2 || slot == 6 || slot == 9) Share(prefix + "03", "attack_0_effect_timebulletcasting_03");
            }
            foreach (var slot in new[] { 6, 9 })
            {
                Share("attack_" + slot + "_effect_castingauraglow_00", "attack_1_effect_castingauraglow_00");
                Share("attack_" + slot + "_effect_castingauraglowend_00", "attack_1_effect_castingauraglowend_00");
            }
            Share("attack_12_effect_castingauraglow_end_00", "attack_1_effect_castingauraglowend_00");
            return pages;
        }

        internal static string SharedResource(string key) =>
            key != null && SharedPages.TryGetValue(key, out var common) ? common : key;

        // Queue during matchmaking. Keep late skill pages outside the required opening set.
        internal static IEnumerable<string> EntryResources(bool berserker)
        {
            foreach (string id in Clips(Window.Opening, false)) yield return "Ergon/full/" + id;
            yield return "NabelField/cinemascope";
            yield return "DamageFont/font";
            yield return "DamageFont/max";
            if (berserker)
                foreach (string key in BerserkerCombatResources()) yield return key;
        }

        // Common attack sheets that were decoded synchronously on the first
        // VP cast. Only schedule these for a party that actually uses the job.
        internal static IEnumerable<string> BerserkerCombatResources()
        {
            for (int i = 1; i <= 4; i++) yield return "BerserkerPc/bp_frenzytrail" + i;
            yield return "BerserkerPc/bp_gorecross_0_b";
            yield return "BerserkerPc/bp_gorecross_0_f";
            yield return "BerserkerPc/bp_bloodlust_s0";
            yield return "BerserkerPc/bp_frenzy_s0";
            for (int i = 0; i < 4; i++) yield return "BerserkerPc/bp_ragingfury_s" + i;
            yield return "BerserkerPc/bp_brutal_vp1_0_b";
            yield return "BerserkerPc/bp_brutal_vp1_0_f";
            for (int i = 0; i < 7; i++) yield return "BerserkerPc/bp_bloodyrave_vp1_s" + i;
            for (int i = 0; i < 4; i++) yield return "BerserkerPc/bp_fatalblood_vp2_s" + i;
            for (int i = 0; i < 8; i++) yield return "BerserkerPc/bp_brutal_vp1_s" + i;
        }

        internal static Window Select(bool final, bool shifting, bool phase2, int flowMs, int giantMs, int ex)
        {
            if (final) return ex >= 0 ? Window.Ex : Window.Final;
            if (giantMs >= 12000) return Window.GiantLate;
            if (giantMs >= 0) return Window.GiantEarly;
            if (phase2 && flowMs >= 54000) return Window.GiantIntro;
            if (phase2 && flowMs >= 12000) return Window.Main;
            return phase2 || shifting ? Window.Arrival : Window.Opening;
        }

        // PROJECT RULE: both sky overlays can still be drawn after GiantIntro starts.
        // Protect their warm pages across AtlasMakeRoom to avoid a synchronous decode.
        const string MiddleAuras = "aura_start aura_loop sunaura_bottom_loop moonaura_start moonaura_loop moonaura_bottom_loop ";

        internal const string GiantTransition =
            "etc_57_full aura_start etc_58_full etc_59_full aura_loop etc_32_full jump_01 jump_04 etc_33_full " +
            "astralbodychangemoon_04 astralbodychangesun_00";

        // Shared IDs lie outside the numbered EX prefixes. The first EX5 volley
        // needs the warning and the falling body together, then the line and impact.
        internal const string MeteorClips =
            "po_meteor_meteor_loop a_passiveobject_meteor_meteor_meteorwarning_00 " +
            "po_meteor_meteor_boom a_passiveobject_meteor_meteor_meteorwarning_last_00 " +
            "a_passiveobject_meteor_meteor_meteorex_00 po_meteor_meteor_slow";
        internal const string NormalFx =
            "po_target_box_targetbox_hit_bullet a_passiveobject_target_box_target_box_target_off_back_00 " +
            "a_passiveobject_bullet_boom_exp_bullet_bullet_end_warning a_passiveobject_bullet_boom_exp_bullet_explosionbulletend_09 " +
            "a_passiveobject_water_laser_drone_drone_laser_start_effect_00 a_passiveobject_water_laser_drone_2dbulletdrawtail_00 " +
            "a_passiveobject_attack_8_staff_ex3_2_backloop_00 a_passiveobject_attack_8_staff_ex3_2_effect_00 a_passiveobject_attack_8_avatar_alteregocreate_02";

        // PNext is a prediction only during Pre. Direct entry sets PExSlot without
        // PNext, and after a completed EX the prediction can still name the old slot.
        internal static int ExIndex(int current, int planned, bool pre, int first, int last)
        {
            int slot = current >= first && current <= last ? current : pre ? planned : -1;
            return slot >= first && slot <= last ? slot - first : -1;
        }

        internal const string PreClips =
            "po_target_box_targetbox_loop a_attack_pre_effect_castingforcestart_01 a_attack_pre_effect_castingforcestart_body attack_ex_pre_full";

        // First-use order. Shared target, laser and circle layers don't match the EX prefix.
        internal const string Ex1Clips =
            "po_attack_ex_1_rune_loop a_dash_effect_teleportstart_00 a_dash_effect_dash_effect_body " +
            "po_target_box_targetbox_loop a_dash_effect_teleportend_00 po_target_box_targetbox_start " +
            "attack_ex_1_00_full attack_ex_1_01_full a_attack_ex_1_effect_casting001_03 a_attack_ex_1_effect_casting001_06 " +
            "po_attack_ex_1_water_area_start po_attack_ex_1_water_area_loop attack_ex_1_02_full " +
            "a_attack_ex_1_effect_castingauraglow_00 po_water_laser_rune_laser po_time_bomb_time_bomb_area_start " +
            "a_passiveobject_time_bomb_circle_timebulletcircle_start_01 a_passiveobject_time_bomb_circle_circle_start_effect_01 " +
            "po_attack_ex_1_avatar_animal_start po_time_bomb_time_bomb_area_loop a_passiveobject_time_bomb_circle_timebulletcircle_loop_b_00 " +
            "po_attack_ex_1_avatar_animal_move po_water_laser_laser_spark a_passiveobject_water_laser_laser_laser_change " +
            "po_moon_0_line_warning_1 po_moon_0_line_warning_0 po_water_laser_rune_laser_end po_time_bomb_time_bomb_area_boom " +
            "a_passiveobject_time_bomb_circle_timebulletcircle_loop_r_09 a_passiveobject_time_bomb_circle_timebulletcircle_last_01 " +
            "po_moon_0_shot po_attack_ex_1_rune_end";

        // These large pages are mutually exclusive at cast selection. Retain common
        // bodies and warm only the selected follow-ups during their lead-in.
        const string Ring = "po_attack_9_exp_ring_start po_attack_9_exp_ring_loop po_attack_9_exp_ring_last";
        const string Area4 = "a_attack_4_effect_timebulletcasting_26 po_attack_4_dummy_area_start po_attack_4_dummy_area_loop po_attack_4_dummy_area_end";
        // EX4 references a missing Bead path. Its Boom floor stack (00, ALS, 01, Bottom)
        // matches the existing attack_1 sheet. The blast above it has distinct particles.
        internal const string BeadImpactFloor = "ergon3_a_passiveobject_attack_1_bead_2dlaunchsphereex_00";

        internal const string Ex4ImpactCover = "ergon3_po_attack_ex_4_attack_ex_4_bead_boom";

        // A cold EX4 entry must not queue the entire normal-attack window ahead of the lasers.
        // Feed shared pages and detached layers in order of use before the general EX prefix scan.
        internal static IEnumerable<string> Ex4Priority()
        {
            const string first =
                "attack_ex_4_00_full po_target_box_targetbox_start po_target_box_targetbox_loop " +
                "po_attack_ex_4_attack_ex_4_avatar_start a_passiveobject_attack_ex_4_avatar_alteregoappear_00 " +
                "po_attack_ex_4_attack_ex_4_avatar_start_1 po_attack_ex_4_attack_ex_4_avatar_start_2 po_attack_ex_4_attack_ex_4_avatar_start_3 " +
                "a_passiveobject_attack_ex_4_biglaser_drone_warningbiglaser_00 a_passiveobject_attack_ex_4_avatar_castingshoot_00 " +
                "a_passiveobject_attack_ex_4_avatar_avatar_loop_02_weapon_0 a_passiveobject_attack_ex_4_avatar_avatar_effect " +
                "a_dash_effect_teleportstart_00 a_dash_effect_dash_effect_body a_dash_effect_teleportend_00 attack_ex_4_01_full " +
                "a_passiveobject_attack_ex_4_biglaser_drone_warningbiglaser_last_00 po_attack_ex_4_drone_biglaser_start " +
                "po_attack_ex_4_attack_ex_4_bead_start po_attack_ex_4_drone_biglaser_loop po_bullet_bullet_pulling po_bullet_bullet_last " +
                "po_attack_ex_4_drone_biglaser_last a_passiveobject_attack_ex_4_avatar_alteregodisappear_00 " +
                "po_attack_ex_4_attack_ex_4_avatar_end po_attack_ex_4_attack_ex_4_avatar_end_1 " +
                "po_attack_ex_4_attack_ex_4_avatar_end_2 po_attack_ex_4_attack_ex_4_avatar_end_3 " +
                "attack_ex_4_02_full a_passiveobject_attack_ex_4_avatar_alteregocreate_02 attack_ex_4_03_full " +
                "a_attack_ex_4_effect_castingauraout_00 a_attack_ex_4_effect_castingshoot_00 " +
                "po_attack_ex_4_attack_ex_4_bead_last po_attack_ex_4_attack_ex_4_bead_union po_attack_ex_4_attack_ex_4_beadavatarend " +
                "a_passiveobject_target_box_target_box_target_off_back_00 po_attack_ex_4_attack_ex_4_bead_lastuniondown";
            foreach (var name in first.Split(' ')) yield return "ergon3_" + name;
            yield return BeadImpactFloor;
            yield return Ex4ImpactCover;
            for (int n = 1; n <= 3; n++)
            {
                string wave = "ergon3_a_passiveobject_attack_1_out_groundex00" + n;
                yield return wave + "_00";
                yield return wave + "_02";
            }
            yield return "ergon3_a_attack_pre_effect_castingforceend_bottom";
            yield return "ergon3_a_attack_pre_effect_castingforceend_03";
            yield return "ergon3_po_guageobject_gauge_purple";
        }

        internal static IEnumerable<string> NormalExtras(int group)
        {
            string names;
            switch (group)
            {
                case 1:
                    yield return "ergon3_a_passiveobject_attack_1_bead_2dlaunchsphereatt_start_effect_00";
                    yield return BeadImpactFloor;
                    yield break;
                case 2:
                case 3:
                    names = "a_passiveobject_time_bomb_line_start_cover_effect_00 po_time_bomb_time_bomb_line_start " +
                        "po_time_bomb_time_bomb_line_loop " + LineLoops;
                    break;
                case 20:
                    names = "po_time_bomb_time_bomb_line_boom " +
                        "a_passiveobject_time_bomb_line_timebulletlineup_end_00 a_passiveobject_time_bomb_line_timebulletlinedown_end_00";
                    break;
                case 4: names = "a_attack_4_effect_area_start_00 " + Area4; break;
                case 5: names = "a_attack_5_effect_casting002_05 " + Ring; break;
                case 7:
                    names = "po_attack_7_big_laser_warning a_passiveobject_attack_7_biglaser_warningbiglaser_00 " +
                        "po_attack_7_big_laser_start po_attack_7_big_laser_loop po_attack_7_big_laser_end a_passiveobject_attack_7_biglaser_warningbiglaser_last_00";
                    break;
                case 8:
                    names = "po_attack_8_attack_8_meteor_manager_start po_attack_8_attack_8_meteor_manager_loop po_attack_8_attack_8_meteor_manager_end";
                    break;
                case 9: names = Ring; break;
                case FinalPoseGroup: names = FinalPoseClips; break;
                case Ex6FinishGroup: names = Ex6FinishClips; break;
                case 11: names = "a_attack_11_effect_attack_11_effect_00"; break;
                default: yield break;
            }
            foreach (string name in names.Split(' ')) yield return "ergon3_" + name;
        }

        const string LineLoops =
            "a_passiveobject_time_bomb_line_timebulletlineup_loop_00 a_passiveobject_time_bomb_line_timebulletlinedown_loop_00 " +
            "a_passiveobject_time_bomb_line_timebulletlineup_loop_r_00 a_passiveobject_time_bomb_line_timebulletlinedown_loop_r_00";
        internal const string Ex5Clips = LineLoops + " " +
            "a_passiveobject_attack_ex_5_avatar_alteregocreate_02 a_passiveobject_attack_ex_5_avatar_normalatt1st_00";
        internal const string MarkClips = "stampbomb01sun_25 stampbomb01sun_01 stampbomb01moon_33 stampbomb01moon_01";
        internal const string Ex6Priority =
            "po_attack_ex_6_blackhole_start po_attack_ex_6_pulling_start po_attack_ex_6_pulling_pull po_attack_ex_6_blackhole_pull " +
            "a_passiveobject_attack_ex_6_avatar_turn_effect_00 po_attack_ex_6_blackhole_move";
        // E16 has a long pull. Decode the E17 and E18 layers during that pull,
        // before the cut-in, including shared effects outside the EX6 prefix.
        internal const int Ex6FinishGroup = 60;
        const string Ex6FinishClips =
            "po_attack_ex_6_blackhole_loop attack_ex_6_09_full a_attack_ex_6_effect_incomingspatialwave_00 po_attack_ex_6_blackhole_move " +
            "a_attack_ex_6_effect_lasteffect_back_08 a_attack_ex_6_effect_lasteffect_front_05 " +
            "a_passiveobject_invincible_object_exp_pre po_invincible_object_invincible_crack_start " +
            "po_invincible_object_invincible_crack_loop po_invincible_object_invincible_crack_end " +
            "po_invincible_object_invincible_grab_start po_invincible_object_invincible_grab_loop " +
            "a_attack_ex_6_attack_ex_6_effect_body po_attack_ex_6_cutin_base " +
            "a_attack_ex_6_effect_cut_in_bottom_00 a_attack_ex_6_effect_cutin_normal_00 " +
            "a_attack_ex_6_effect_lasteffect_back_end_00 a_attack_ex_6_effect_hermitergon03_04 " +
            "a_attack_ex_6_effect_lasteffect_front_end_00 a_attack_ex_6_effect_normal_effect_00 po_attack_ex_6_blackhole_end " +
            "attack_ex_6_10_full a_attack_pre_effect_castingforceend_31 a_attack_pre_effect_castingforceendinwave_00 " +
            "a_attack_pre_effect_castingforceend_03 ui_parts " + FinalPoseClips;
        internal const int FinalPoseGroup = 30;
        internal const string FinalPoseClips = "last_full a_last_effect_castingforceendinwave_00";
        internal const string FinalHitClips =
            "a_neutralize_effect_neutralizeergon3p_00 a_neutralize_effect_groggy_05 a_neutralize_effect_groggy_00 " +
            "a_neutralize_effect_groggy_end_05 a_neutralize_effect_groggy_end_00";

        // The order matters: the first few pages are the ones needed together on a cut.
        // Keep the two skies separate, including their different crack and production pages.
        internal static IEnumerable<string> Clips(Window window, bool sun, bool legacy = false)
        {
            string prefix = "ergon2_";
            string names;
            switch (window)
            {
                case Window.Opening:
                    prefix = "ergon_";
                    foreach (var pattern in new[] { "windpattern", "leafpattern", "ergonpattern" })
                    {
                        const string pillar = "ergon_a_emblempillar_pattern_";
                        yield return pillar + "start_" + pattern + "_05_full";
                        yield return pillar + "loop_" + pattern + "_03_full";
                        yield return pillar + "loop_dimmed_" + pattern + "_03_full";
                        yield return pillar + "end_" + pattern + "_00_full";
                    }
                    names = "wildcannon_loop_full wildcannon_throw_full energy_warn_full finder_start_full pillar_hit_full hidden_last_full " +
                        "pillar_dimmed_full a_quakeoccupation_warningareaend_00_full quakeocc_end_full pillar_waitend_full crashrock_throw_full " +
                        "hidden_stay_full quakeocc_disable_full attack_mainpattern_4_5_full quakeocc_enable_full attack_mainpattern_4_6_full aircrash_loop_full " +
                        "incoming_full a_x_animation_incoming_extreme_hermitergon01_04_full " +
                        "a_x_animation_incoming_extreme_extreamphasechangebottom_00_full a_x_animation_incoming_extreme_extreamphasechangeback_00_full " +
                        "a_x_animation_incoming_extreme_extreamphasechangefront_00_full a_x_animation_incoming_extreme_extreamphasechangecover_00_full " +
                        "rest_full crashrock_explosion_full pillar_start_full pillar_loop_full finder_loop_full " +
                        "hidden_incoming_full finder_end_full pillar_end_full hidden_lastexp_full energy_expl_full crashrock_basic_full " +
                        "aircrash_basic_full attack_mainpattern_4_7_groggy_full aircrash_end_full " +
                        "attack_normal_4_full clone_onepiece_under_full clone_sting_full attack_mainpattern_1_full attack_mainpattern_1_4_full stay_full attack_normal_8_full attack_normal_3_full neutralize_full last_phaseshift_full attack_crush_bigrock_1_2_full attack_normal_6_full attack_normal_6_2_full attack_normal_6_3_full " +
                        "attack_mainpattern_4_full attack_mainpattern_4_3_full attack_mainpattern_4_4_full wildcannon_basicstraight_full " +
                        "quakeocc_basic_full quakeocc_start_full quakeocc_loop_full quakeexpl_basic_full quakedelete_basic_full falling_basic_full";
                    break;
                case Window.Arrival:
                    names = MiddleAuras + "etc_121_full stay move neutralize jump_04 jump_01 bottomexp bottomexp_bottom " + (sun
                        ? "attack_16_full attack_18_full attack_19_full attack_20_full attack_21_full attack_23_full sunexp_ready sunexp_basic sunexp_exp sunexp_exp_bottom"
                        : "attack_11 attack_12_full attack_9 attack_10 attack_13_full moonslash moonexp_start moonexp_loop moonexp_bottom moonexp moonboom_bottom moonboom_back");
                    break;
                case Window.Main:
                    names = MiddleAuras + (sun ? "" : "attack_13_full ") + (sun
                        ? "mark_01 sunslash sunslash_crack sunexp_exp sunexp_exp_bottom attack_26_full attack_28_full sunscenehowlingloop_00 sunscenehowlingend_00 sunfox_incoming sunfox_moveready sunfox_move " +
                          "tailswingsun_front tailswingsun_back tailswingsun_bottom breathcastsunstart_12 breathcastsun_15 breathcastsunend_10 breathsun_26 breathsunfloor_02 breathsunbody_02 sunattackhowlingloop_00 "
                        // The moon sequence also shows the sun fox. Load the follow-up
                        // during Main, before the earlier giant look-ahead window opens.
                        : "etc_47_full etc_48_full etc_49_full moonsphere_start moonsphere_loop moonsphere_end moonsphereexp_00 " +
                          "moonball_start moonball_loop moonball_exp moonball_split etc_50_full etc_51_full etc_52_full " +
                          "etc_53_full etc_54_full etc_56_full sunfox_incoming sunfox_moveready sunfox_move " +
                          "etc_133_full attack_1_full attack_0_full etc_134_full etc_134_effect m1ball_start etc_135_full moonscenehowlingloop_00 " +
                          "m1ball_loop m1ball_exp m1ball_split etc_136_full moonscenehowlingend_00 m1mark moonfox_incoming etc_137_full moonfox_dash " +
                          "tailswingmoon_body tailswingmoon_back tailswingmoon_bottom moontailswingbodyfx_04 moontailswingbodyfx_01 etc_138_full " +
                          "breathcastmoonstart_12 breathcastmoon_17 breathmoon_22 attackcast01moonend_03 breathmoonfloor_00 moonattackhowlingloop_00 ") +
                        GiantTransition + " " +
                        MarkClips + " " +
                        "etc_149_full etc_151_full etc_152_full neutralizeergon2p_00 atk1aura_start atk1aura_loop m1sunfox_incoming m1sunfox_dash warningyellow_00 warningpurple_00 floor_start floor_loop floor_end";
                    break;
                case Window.GiantIntro:
                    names = (sun ? "" : "etc_138_full attack_13_full breathcastmoonstart_12 breathmoon_22 attackcast01moonend_03 breathmoonfloor_00 moonattackhowlingloop_00 ") + "hermitergonbig_bodyfront giantscratch_a1 giantscratch_a2 giantscratch_a3 theendofthetimecover_74 " +
                        (sun ? "" : "moonsphereexp_14 ") + "giantscratch_b1 giantscratch_b2 giantscratch_b3 giantscratch_b4 " +
                        "etc_20_full " + (sun ? "g_sunboom_00 g_prod_startsun " : "g_moonboom_00 g_prod_start ") +
                        "g_giant01back_06 g_giant01screen_06 g_giant01floor_02 g_body_basic g_prod_loop g_wallside_00 g_body_stay g_mist_start g_magatamafog_00 " +
                        (sun ? "g_prod_endsun g_magatama_rstart g_magatama_rloop g_screen_sunstart g_screen_playersunstart "
                             : "g_prod_end g_magatama_start g_magatama_loop g_screen_moonstart g_screen_playermoonstart ") +
                        "g_magatama_shadow g_magatama_shadow_first g_magatama_end g_body_attack_00 g_body_attack_01 g_giantattack01_03 g_giantattack01_04";
                    break;
                case Window.GiantEarly:
                    names = (sun ? "g_suncrackstart_00 g_suncrackchange_00 g_sunscreencrackloop_00 g_sunscreenloop_01 g_screen_sunend g_wolfsuncirclestart_00 g_suncircle_loop g_suncircle_end "
                                 : "g_mooncrackstart_00 g_mooncrackchange_00 g_moonscreencrackloop_00 g_moonscreenloop_01 g_screen_moonend g_wolfmoonlinestart_00 g_moonline_loop g_moonline_end ") +
                        "g_gogoksmoke01_01 g_gogoksmoke01sign giantscratch_a1 giantscratch_a2 giantscratch_a3 g_giantbomb01_06 " +
                        "g_body_attack_02 g_giantattack03_03 g_giantattack03_04 g_scratch_rb1 g_scratch_rb2 g_scratch_rb3 g_scratch_rb4";
                    break;
                case Window.GiantLate:
                    names = "g_body_hide g_ergonfalling g_giantcrack01_00 g_giantcrack01_18 g_giantcrack01_06 g_giantcrack01_05 g_body_return " +
                        "g_body_attack_06 g_body_attack_07 g_giantattack02_03 g_giantattack02_04 giantscratch_b1 giantscratch_b2 giantscratch_b3 giantscratch_b4 " +
                        "g_body_attack_08 g_body_attack_t g_body_end etc_21_full";
                    break;
                case Window.Wipe:
                    prefix = "ergon3_";
                    // PROJECT RULE: End_00 shows these three large sheets together
                    // after the first cue. Give them the intervening frames.
                    names = "a_end_effect_diregieeye_00 a_end_effect_castingauraout_00 a_end_effect_aura " +
                        "a_end_effect_delezie01_01 a_end_effect_incoming_11 a_end_effect_deepenend_11 a_end_effect_castingauraout_end_00 end_01_full";
                    break;
                // PROJECT RULE: the transition is long enough to stage the wave and bomb
                // before their simultaneous first draw. Do not queue the entire combat set yet.
                case Window.FinalArrival:
                    prefix = "ergon3_";
                    names = "2phaseshift_52 change_background teleportverticle_00 incomming_1_00_full teleportend_00 " +
                        "incomingstart_03 crack_start crack_loop incomming_1_01_full incoming_11 incoming_bottom smoke_start smoke_loop " +
                        "incomingspatialwave_00 staff_effect staff_start staff_loop staff_rotate timebomb_start attack_0_effect_02 " +
                        "timebulletwave_00 incoming_grab_effect timebomb_loop timebomb_boom finishwave_00 bomb_delete_00 " +
                        "po_target_box_targetbox_start po_target_box_targetbox_loop stay_full " +
                        // This cast has the same dimensions as the shared variant but different
                        // bytes. Stage it in the spare arrival budget, retain across the boundary.
                        "a_attack_3_effect_timebulletcasting_03";
                    break;
                case Window.Final:
                    prefix = "ergon3_";
                    if (!legacy)
                        foreach (var name in NormalFx.Split(' ')) yield return prefix + name;
                    // Four local clients each missed the same 17 resources during the first
                    // staff attack. Stage these before the lower priority speculative casts.
                    names = (legacy ? "" :
                        "attack_12_00_full a_attack_12_effect_castingauraglow_00 po_attack_12_attack_12_staff_rotate " +
                        "a_passiveobject_attack_12_staff_alteregocreate_02 po_attack_12_attack_12_splitstaff_start " +
                        "po_attack_12_attack_12_staff_return po_attack_12_attack_12_splitstaff_rotate " +
                        "po_bullet_boom_bullet_boom_loop a_passiveobject_bullet_boom_exp_bullet_explosionbulletstart_00 " +
                        "po_bullet_boom_bullet_boom_end attack_12_01_full attack_12_02_full a_dash_effect_attack_12_dash_effect_body " +
                        "a_attack_12_effect_magicsword_pre_0 a_attack_12_effect_magicsword_back " +
                        "a_attack_12_effect_magicsword_bottom_00 a_attack_12_effect_magicsword_front_00 ") +
                        (legacy ?
                            "change_background 2phaseshift_52 stay_full incomming_1_00_full incomming_1_01_full incoming_11 " +
                            "incoming_bottom smoke_start smoke_loop incomingspatialwave_00 staff_start staff_loop staff_effect teleportverticle_00 " :
                            // Reuse the arrival budget for the common first attacks. The next normal
                            // slot is randomized, so do not assume the staff is selected every time.
                            "stay_full a_dash_effect_teleportstart_00 a_dash_effect_teleportend_00 a_dash_effect_dash_effect_body " +
                            "a_dash_effect_backdash_effect_body a_dash_effect_attack_11_dash_effect_body " +
                            "attack_0_00_full attack_0_01_full attack_0_02_full attack_0_03_full a_attack_0_effect_timebulletcasting_03 " +
                            "attack_2_00_full attack_2_01_full a_attack_2_effect_start_effect_00 a_attack_2_effect_normalatt1st_00 " +
                            "po_bullet_bullet_pulling po_bullet_bullet_last po_bullet_bullet_slow po_bullet_bullet_pulling_phase_2 " +
                            "po_attack_2_attack_2_bead_loop po_attack_2_attack_2_bead_start po_attack_2_attack_2_bead_last " +
                            "attack_3_00_full attack_3_01_full attack_3_02_full a_attack_3_effect_casting001_04 " +
                            "a_passiveobject_time_bomb_line_timebulletlineup_start_10 " +
                            "a_passiveobject_time_bomb_line_timebulletlinedown_start_10 " +
                            "attack_5_00_full attack_5_01_full a_attack_5_effect_casting001_03 a_attack_5_effect_casting001_04 " +
                            "attack_6_00_full attack_6_01_full attack_6_02_full a_attack_6_effect_normalatt1st_00 a_attack_6_effect_normalatt2st_00 " +
                            "attack_7_00_full attack_7_01_full attack_7_02_full a_attack_7_effect_start_effect_00 " +
                            "po_moon_0_line_warning_0 po_moon_0_line_warning_1 po_moon_0_line_boom_0 po_moon_0_line_boom_1 po_moon_0_shot " +
                            "attack_11_00_full attack_11_01_full a_attack_11_effect_start_effect_00 po_attack_11_attack_11_staff_rotate po_attack_11_attack_11_staff_start ") +
                        "move_full dash_front_full dash_back_full neutralize_full " +
                        "po_water_laser_laser_spark po_water_laser_chase_laser po_water_laser_laser_end po_water_laser_rune_laser po_water_laser_rune_laser_end " +
                        "po_water_laser_chasedrone_start po_water_laser_chasedrone_loop po_water_laser_chasedrone_end " +
                        "po_time_bomb_time_bomb_area_start po_time_bomb_time_bomb_area_loop po_time_bomb_time_bomb_area_boom " +
                        "a_passiveobject_time_bomb_circle_timebulletcircle_loop_b_00 " +
                        // PROJECT RULE: common casts, restore, time circles and first normal volleys.
                        // Keep the entire window smaller than the normal pool, even on a cold account.
                        "po_target_box_targetbox_start a_casting_effect_casting_pre_00 a_casting_effect_timebulletcasting_back " +
                        "a_casting_effect_timebulletcasting_26 a_attack_1_effect_castingauraglow_00 a_attack_1_effect_castingauraglowend_00 " +
                        "a_attack_pre_effect_castingforcestart_body attack_ex_pre_full po_stackobject_activate po_stackobject_activate_loop po_stackobject_activate_shot po_stackobject_restore po_stackobject_restore_end " +
                        "a_passiveobject_time_bomb_circle_timebulletcircle_start_01 a_passiveobject_time_bomb_circle_circle_start_effect_01 " +
                        "a_passiveobject_time_bomb_circle_timebulletcircle_loop_r_09 a_passiveobject_time_bomb_circle_timebulletcircle_last_01 " +
                        "a_passiveobject_time_bomb_bigcircle_timebulletbigcircle_start_00 a_passiveobject_time_bomb_bigcircle_timebulletbigcircle_loop_b_00 " +
                        "a_passiveobject_time_bomb_bigcircle_timebulletbigcircle_loop_r_00 " +
                        "attack_10_00_full attack_10_01_full attack_10_02_full po_attack_10_deer_bullet po_attack_10_deer_bullet_last " +
                        "a_passiveobject_attack_10_deer_alteregoappear_00 a_passiveobject_attack_10_deer_alteregodisappear_00 a_attack_10_effect_normalatt2st_00 " +
                        (legacy ? Ring + " " : "") +
                        // PROJECT RULE: the follow-up frame and both sphere layers were
                        // cold together on the 60 fps route (174 ms combined in OnGUI).
                        "attack_4_00_full attack_4_01_full attack_4_02_full a_attack_4_effect_2dlaunchsphereex_00 " +
                        "a_attack_4_effect_2dlaunchsphereex_05 " + (legacy ? "a_attack_4_effect_area_start_00 " : "") +
                        "a_attack_4_effect_casting001_06 a_attack_4_effect_casting002_05" + (legacy ? " " + Area4 : "");
                    break;
                default: yield break;
            }
            if (!legacy && window == Window.Final)
                foreach (var name in MeteorClips.Split(' ')) yield return prefix + name;
            foreach (var name in names.Split(' ')) yield return prefix + name;
            if (!legacy && window == Window.Final)
                foreach (var name in FinalHitClips.Split(' ')) yield return prefix + name;
        }
    }
}
