using ProjectDawn.Combat;
using UnityEngine;
using Obj = DnfRaidDemo.ErgonP3Obj;
using Rule = DnfRaidDemo.ErgonP3Rules;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ErgonPresenter
        {
            // EX6 E17 f0 deletes all 109119009 rows. PROJECT RULE: use their last displayed
            // map positions from E16, never guess positions for rows that were not received.
            readonly System.Collections.Generic.List<Vector3> p3RetiringBullets = new System.Collections.Generic.List<Vector3>();

            // EX objects can outlive the boss action. Use the replicated rows even during Stay.
            // All durations are milliseconds except the shared simple-warning API (seconds).
            const string Po = "ergon3_po_", BulletFx = Po + "bullet_orbit_bullet";
            const string Passive = "ergon3_a_passiveobject_";
            const string Ex4Warning = Passive + "attack_ex_4_biglaser_drone_warningbiglaser_00";

            // Direct frame triggers in the project's phase-3 action data. Expanded loops
            // shift E54 and E17 frame indices. The cut-in itself follows the X6CutIn row.
            static readonly P3ActFx[] P3ExActTable =
            {
                Fx(Rule.Ex0A13, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex0A13, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex0E24, 8, 0, "ergon3_a_attack_ex_0_effect_2dlaunchsphereex_05", 0, 1, 0),
                Fx(Rule.Ex0E24, 8, 0, "ergon3_a_attack_ex_0_effect_2dlaunchsphereex_00", 0, 0, 0, true),
                Fx(Rule.Ex0E25, 5, 0, "ergon3_a_attack_ex_0_effect_ex_attack_front_01", 0, 1, 0),
                Fx(Rule.Ex0E25, 7, 0, "ergon3_a_attack_ex_0_effect_ex_attack_back_00", 0, -1, 0),
                Fx(Rule.Ex0E26, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex0E26, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex0E26, 8, 0, "ergon3_a_attack_ex_0_effect_castingauraglow_00", 50, 1, 260),
                Fx(Rule.Ex0E27, 3, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex0E27, 39, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.Ex0E27, 11, 0, "ergon3_a_attack_ex_0_effect_attack_ex_05_00", 0, 1, 0),
                Fx(Rule.Ex0E27, 11, 0, "ergon3_a_attack_ex_0_effect_attack_ex_05_bottom_00", 0, 0, 0, true),
                Fx(Rule.Ex0E27, 6, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex0E27, 0, 0, "ergon3_a_attack_ex_0_effect_castingauraglow_end_00", 50, 1, 260),
                Fx(Rule.Ex1A14, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex1A14, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex1E39, 1, 0, "ergon3_a_attack_ex_1_effect_casting001_03", 0, 1, 0),
                Fx(Rule.Ex1E39, 3, 0, "ergon3_a_attack_ex_1_effect_casting001_06", 0, 1, 0),
                Fx(Rule.Ex1E39, 9, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex1E39, 11, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex1E40, 0, 0, "ergon3_a_attack_ex_1_effect_castingauraglow_00", 45, 1, 260),
                Fx(Rule.Ex1E42, 0, 0, "ergon3_a_attack_ex_1_effect_castingauraglow_00", 45, 1, 260),
                Fx(Rule.Ex1E44, 0, 0, "ergon3_a_attack_ex_1_effect_castingauraglow_00", -90, 1, 130),
                Fx(Rule.Ex5E61, 13, 0, "ergon3_a_attack_ex_5_effect_castingauraout_00", 0, 1, 100),
                Fx(Rule.X6E17, 0, 0, "ergon3_a_attack_ex_6_effect_incomingspatialwave_00", 0, 0, 0),
                Fx(Rule.Ex1E41, 7, 0, "ergon3_a_attack_ex_1_effect_runcirclebig_11", 0, -80, 0),
                Fx(Rule.Ex1E43, 6, 0, "ergon3_a_attack_ex_1_effect_runcirclebig_11", 0, -80, 0),
                Fx(Rule.Ex1E45, 11, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.Ex1E45, 0, 0, "ergon3_a_attack_ex_1_effect_castingauraglowend_00", -90, 1, 130),
                Fx(Rule.X23A15, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.X23A15, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.X23A15, 9, 0, "ergon3_a_attack_ex_2_effect_casting002_05", 0, 1, 0),
                Fx(Rule.X23E49, 12, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.X23E49, 4, 0, "ergon3_a_attack_ex_2_effect_grab_effect", 0, 1, 0),
                Fx(Rule.X23A16, 1, 0, P3TpS, 0, 1, 0),
                Fx(Rule.X23A16, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.X23A16, 23, 0, "ergon3_a_attack_ex_3_effect_attack_ex_3_start_00", 0, 1, 120),
                Fx(Rule.X23A16, 28, 0, "ergon3_a_attack_ex_3_effect_castingshoot_00", 0, 1, 120),
                Fx(Rule.X23E55, 3, 0, P3TpS, 0, 1, 0),
                Fx(Rule.X23E55, 6, 0, P3TpE, 0, 1, 0),
                Fx(Rule.X23E55, 9, 0, "ergon3_a_attack_ex_3_effect_ex3_0_effect_05", 0, 1, 0),
                Fx(Rule.X23E55, 11, 0, "ergon3_a_attack_ex_3_effect_ex3_0_effect_00", 0, 1, 0),
                Fx(Rule.X23E56, 5, 0, P3TpS, 0, 1, 0),
                Fx(Rule.X23E56, 8, 0, P3TpE, 0, 1, 0),
                Fx(Rule.X23E56, 9, 0, "ergon3_a_attack_ex_3_effect_ex3_0_effect_05", 0, 1, 0),
                Fx(Rule.X23E56, 12, 0, "ergon3_a_attack_ex_3_effect_ex3_1_effect_00", 0, 1, 0),
                Fx(Rule.X23E56, 17, 0, "ergon3_a_attack_ex_3_effect_ex3_1_effect_02", 0, 1, 0),
                Fx(Rule.X23E57, 3, 0, P3TpS, 0, 1, 0),
                Fx(Rule.X23E57, 6, 0, P3TpE, 0, 1, 0),
                Fx(Rule.X23E57, 11, 0, "ergon3_a_attack_ex_3_effect_ex3_0_effect_05", 0, 1, 0),
                Fx(Rule.X23E57, 14, 0, "ergon3_a_attack_ex_3_effect_ex3_2_effect_00", 0, 1, 0),
                Fx(Rule.X23E57, 14, 0, "ergon3_a_attack_ex_3_effect_ex3_2_backloop_00", 0, -1, 0),
                Fx(Rule.X23E57, 14, 0, "ergon3_a_attack_ex_3_effect_ex3_2_back_effect_00", 0, -1, 0),
                Fx(Rule.X23E58, 20, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.X23E58, 20, 0, "ergon3_a_attack_pre_effect_castingforceend_bottom", 0, 1, 0, true),
                Fx(Rule.Ex4E52, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex4E52, 5, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex4E53, 8, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex4E53, 15, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex4E54, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.Ex4E54, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex4E54, 6, 0, "ergon3_a_attack_ex_4_effect_castingauraout_00", 0, -200, 0),
                Fx(Rule.Ex4E54, 6, 0, "ergon3_a_attack_ex_4_effect_castingshoot_00", 0, 1, 150),
                Fx(Rule.Ex4E54, 28 + 18, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.Ex4E54, 28 + 18, 0, "ergon3_a_attack_pre_effect_castingforceend_bottom", 0, 1, 0, true),
                Fx(Rule.Ex5A, 1, 0, P3TpS, 0, 1, 0),
                Fx(Rule.Ex5A, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.Ex5E59, 1, 0, "ergon3_a_attack_ex_5_effect_casting_effect_front_19", 0, 1, 0),
                Fx(Rule.Ex5E59, 1, 0, "ergon3_a_attack_ex_5_effect_casting_effect_back_00", 50, -1, 250, true),
                Fx(Rule.Ex5E59, 0, 0, "ergon3_a_attack_ex_5_effect_casting_pre_00", 0, 1, 0),
                Fx(Rule.Ex5E60, 3, 0, "ergon3_a_attack_ex_5_effect_normalatt1st_00", 0, 0, 0),
                Fx(Rule.Ex5E60, 10, 0, "ergon3_a_attack_ex_5_effect_normalatt2st_00", 0, 0, 0),
                Fx(Rule.Ex5E61, 0, 0, "ergon3_a_attack_ex_5_effect_casting001_04", 0, 1, 0),
                Fx(Rule.Ex5E62, 2, 0, P3TpS, 0, 1, 0),
                Fx(Rule.Ex5E62, 5, 0, P3TpE, 0, 1, 0),
                Fx(Rule.Ex5E63, 1, 0, "ergon3_a_attack_ex_5_effect_casting001_04", 0, 1, 0),
                Fx(Rule.Ex5E64, 6, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.Ex5E64, 6, 0, "ergon3_a_attack_pre_effect_castingforceend_bottom", 0, 1, 0, true),
                Fx(Rule.Ex5E64, 0, 0, "ergon3_a_attack_pre_effect_castingforceendinwave_00", 0, 1, 100),
                Fx(Rule.X6A19, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.X6A19, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.X6E9, 0, 0, "ergon3_a_attack_ex_6_effect_preeffect_0_00", 0, 1, 0),
                Fx(Rule.X6E9, 0, 0, "ergon3_a_attack_ex_6_effect_preeffect_1_00", 0, 1, 0),
                Fx(Rule.X6E9, 0, 0, "ergon3_a_attack_ex_6_effect_preeffect_back_0_00", 0, -1, 0),
                Fx(Rule.X6E10, 11, 0, "ergon3_a_attack_ex_6_effect_alteregocreate_02", 0, 1, 80),
                Fx(Rule.X6E11, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.X6E11, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.X6E13, 1, 0, P3TpS, 0, 0, 0),
                Fx(Rule.X6E13, 4, 0, P3TpE, 0, 0, 0),
                Fx(Rule.X6E15, 4, 0, P3TpS, 0, 0, 0),
                Fx(Rule.X6E15, 7, 0, P3TpE, 0, 0, 0),
                Fx(Rule.X6E16, 13, 0, P3TpS, 0, 1, 0),
                Fx(Rule.X6E16, 16, 0, P3TpE, 0, 1, 0),
                Fx(Rule.X6E17, 8, 0, "ergon3_a_attack_ex_6_effect_lasteffect_front_05", 0, 1, 0),
                Fx(Rule.X6E17, 8, 0, "ergon3_a_attack_ex_6_effect_lasteffect_back_08", 0, -1, 0, true),
                Fx(Rule.X6E17, 18 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_attack_ex_6_effect_body", 0, 0, 0),
                Fx(Rule.X6E17, 19 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_effect_hermitergon03_04", 0, 1, 0),
                Fx(Rule.X6E17, 19 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_effect_lasteffect_front_end_00", 0, 1, 0),
                Fx(Rule.X6E17, 19 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_effect_lasteffect_back_end_00", 0, -1, 0, true),
                Fx(Rule.X6E17, 19 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_effect_normal_effect_00", 0, 2, 0),
                // f20 (the burst after the cut-in) at the boss, not part of the cut-in picture
                Fx(Rule.X6E17, 20 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_effect_cutin_normal_00", 0, 1, 0),
                Fx(Rule.X6E17, 20 + Rule.X6E17Loop, 0, "ergon3_a_attack_ex_6_effect_cut_in_bottom_00", 0, 0, 0, true),
                Fx(Rule.X6E18, 2, 0, "ergon3_a_attack_pre_effect_castingforceend_31", 0, 1, 0),
                Fx(Rule.X6E18, 5, 0, "ergon3_a_attack_pre_effect_castingforceendinwave_00", 0, 1, 100),
                Fx(Rule.X6E18, 11, 0, "ergon3_a_attack_pre_effect_castingforceend_03", 0, 1, 0),
                Fx(Rule.ActPre, 5, 0, "ergon3_a_attack_pre_effect_castingforcestart_body", 0, 1, 100),
                Fx(Rule.ActPre, 5, 0, "ergon3_a_attack_pre_effect_castingforcestart_01", 0, 0, 100, true),
            };

            // Boom_Out (109120185) has a one-pixel body. Its frame 1 emits paired
            // ground/cover sprites from ground distance 300 to the edge of the room.
            // Keep the 300 x 150 spacing stable across network snapshots and both passes.
            static readonly string[] P3BurstFloor = {
                Passive+"attack_1_out_groundex001_00", Passive+"attack_1_out_groundex002_00", Passive+"attack_1_out_groundex003_00"
            };
            static readonly string[] P3BurstCover = {
                Passive+"attack_1_out_groundex001_02", Passive+"attack_1_out_groundex002_02", Passive+"attack_1_out_groundex003_02"
            };

            void P3QueueBurstLayer(string id)
            {
                if (A.fx.TryGetValue(id, out var effect))
                    A.RequestAtlas(effect.resource, _ => A.GetSheet(effect.resource, effect.width, effect.height, effect.frames), true);
            }

            int p3BurstBorn = int.MinValue;
            void P3OuterBurst(float x, float y, float age, bool bottom, int born = 0)
            {
                if (age < 1250)
                {
                    // Queue both passes on the first warning frame, not six synchronous
                    // texture decodes on the first damage frame.
                    if (bottom && atlasPoolOn && born != p3BurstBorn)
                    {
                        p3BurstBorn = born;
                        for (int n = 0; n < P3BurstFloor.Length; n++)
                        {
                            P3QueueBurstLayer(P3BurstFloor[n]);
                            P3QueueBurstLayer(P3BurstCover[n]);
                        }
                    }
                    return;
                }
                var room = RaidSimulation.ErgonGeo3;
                var clips = bottom ? P3BurstFloor : P3BurstCover;
                int firstRow = Mathf.CeilToInt((room.MinY - y) / 150f);
                int lastRow = Mathf.FloorToInt((room.MaxY - y) / 150f);
                for (int row = firstRow; row <= lastRow; row++)
                {
                    float py = y + row * 150, stagger = (row & 1) * 150;
                    int firstCol = Mathf.CeilToInt((room.MinX - x - stagger) / 300f);
                    int lastCol = Mathf.FloorToInt((room.MaxX - x - stagger) / 300f);
                    for (int col = firstCol; col <= lastCol; col++)
                    {
                        float dx = col * 300 + stagger, px = x + dx;
                        if (RaidSimulation.ErgonEngineDistance(dx, py - y) < 300) continue;
                        int variant = ((col + 2 * row) % 3 + 3) % 3;
                        P3Nx(clips[variant], age - 1250, P3At(px, py), 1, false, 1 + .05f * variant);
                    }
                }
            }

            void P3RainWaves(float x, float y, float angle, int dir, int state, float ms)
            {
                string clip = state == 0 ? Passive+"attack_ex_1_rainline_water_area_start_00"
                    : state == 1 ? Passive+"attack_ex_1_rainline_water_area_loop_00"
                    : Passive+"attack_ex_1_rainline_water_area_end_00";
                float rad = angle * Mathf.Deg2Rad;
                float dx = dir * 750f * Mathf.Cos(rad), dy = -750f * Mathf.Sin(rad);
                for (int side = -1; side <= 1; ++side)
                    P3Rot(clip, ms, P3At(x + side * dx, y + side * dy), dir, state == 1, angle);
            }

            void P3DeerTrail(Vector2 at, int dir, float heading, float age, float stateMs, bool ending, bool appear)
            {
                if (ending)
                {
                    P3Rot(Passive+"attack_ex_2_deer_0_alteregodisappear_00", stateMs, at, dir, false, heading);
                    return;
                }
                if (appear && stateMs < 1460f)
                    P3Rot(Passive+"attack_ex_2_deer_0_alteregoappear_00", stateMs, at, dir, false, heading);
                if (age >= 500f)
                    P3Rot(Passive+"attack_ex_2_deer_0_deer_bullet_1", (age - 500f) % 500f, at, dir, false, heading);
            }

            // Keep the pulse inside the same rotated rectangle as the floor damage.
            // A bounded number of one-shots avoids filling the safe corridor with overlapping waves.
            void P3FloorPulse(float x, float y, float angle, float length, float width, float ms)
            {
                int pulse = Mathf.FloorToInt(ms / 300f);
                float rad = angle * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
                for (int n = pulse; n > 0 && n > pulse - 3; --n)
                {
                    float along = length * (.2f + .15f * ((n * 3) % 5));
                    float across = width * ((n & 1) == 0 ? .15f : -.15f);
                    var point = P3At(x + along * cs + across * sn, y - along * sn + across * cs);
                    float scale = Mathf.Min(.6f, Mathf.Min(length, width) / 360f);
                    P3Nx(Passive+"attack_ex_5_wave_prohibitedareaupwave_00", ms - n * 300f, point, 1, false, scale);
                }
            }

            void P3ExGround(RaidSimulation s, float ex)
            {
                float clip = GUI.matrix.MultiplyPoint3x4(ErScreen(ErgonRules.MapXCenter, 60f)).y;
                const float open = -1e9f;
                int act = s.ErgonAction;
                if (act == Rule.X23E55 || act == Rule.X23E56)
                    P3SlashWarning(s, act, clip);
                if (act == Rule.X23E57 && ErgonLaneClock.Dash(s, -1, out var dash))
                    DrawP3Lane(dash, ex, clip);

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = s.ErgonObjKind(i);
                    if (k < Obj.Ex0Warn || k > Obj.X6Safe) continue;
                    int c = s.ErgonObjField(i, ErgonObjRules.Cur), d = s.ErgonObjDir(i);
                    float age = s.ErgonObjMs(i) + ex * 1000f, sec = age * .001f, st = P3RowMs(s, i, ex);
                    float x = s.ErgonObjX(i), y = s.ErgonObjY(i), a = s.ErgonObjP(i, 0), b = s.ErgonObjP(i, 1);
                    var at = P3At(x, y);
                    switch (k)
                    {
                        case Obj.Ex0Warn:
                            P3WarnBox(at, 90, 1, Rule.Ex0SlamReach, Rule.Ex0SlamWidth, sec, s.ErgonObjP(i, 2) * .001f, .15f, false, open);
                            break;
                        case Obj.Ex0LineCreator:
                            P3WarnBox(at, a, 1, s.ErgonObjP(i, 7) + 400, 200, sec, b * .001f, 1.5f, false, open);
                            break;
                        case Obj.Ex0Ring:
                        case Obj.X6TbRing:
                            float clock = c == 0 ? st * 1920f / Mathf.Max(1, s.ErgonObjP(i, 2)) : st;
                            P3Nx(c == 0 ? Po+"time_bomb_time_bomb_ring_start" : c == 1 ? Po+"time_bomb_time_bomb_ring_loop" : Po+"time_bomb_time_bomb_ring_boom",
                                clock, at, 1, c == 1, b / 100f);
                            break;
                        case Obj.Ex0Bomb:
                            P3Fx(c == 0 ? Po+"time_bomb_time_bomb_ex_0_start" : c == 1 ? Po+"time_bomb_time_bomb_ex_0_loop" : Po+"time_bomb_time_bomb_ex_0_boom", st, at, 1, c == 1);
                            break;
                        case Obj.Ex0SafeZone:
                        case Obj.X6Safe:
                            if (c == 2 && Event.current.type == EventType.Repaint)
                            {
                                // Each available pad has its own close time. The nearest crystal is picked at the end.
                                PrepareCueStrokes();
                                float left = Mathf.Clamp01((b - st) / 1350f);
                                EntryStroke(at, Rule.SafeCrystalRadius, EntryNext);
                                if (left < 1f)
                                    EntryStroke(at, Rule.SafeCrystalRadius + 64f * left, new Color(1f,.86f,.36f,1f-left));
                            }
                            if (c == 0) P3Fx(Passive+"invincible_object_exp_pre", st, at, 1, true);
                            else P3Nx(c == 1 ? Po+"invincible_object_invincible_crack_start" : c == 2 ? Po+"invincible_object_invincible_crack_loop" : Po+"invincible_object_invincible_crack_end", st, at, 1, c == 2, a * .01f);
                            break;
                        case Obj.Ex1RainLine:
                            P3RainWaves(x, y, a, d, c, st);
                            P3Rot(c == 0 ? Po+"attack_ex_1_water_area_start" : c == 1 ? Po+"attack_ex_1_water_area_loop" : Po+"attack_ex_1_water_area_end", st, at, d, c == 1, ErgonLaneClock.MirroredAngle(a,d));
                            break;
                        case Obj.X23Ring0:
                            if (c == 3) P3Nx(Passive+"attack_ex_2_expring_exeffect_00", st, at, d, false, a * .01f);
                            P3Rot(c == 0 ? Po+"attack_ex_2_exp_ring_0_start" : c == 1 ? Po+"attack_ex_2_exp_ring_0_loop" : c == 2 ? Po+"attack_ex_2_exp_ring_0_activate" : Po+"attack_ex_2_exp_ring_0_last", st, at, d, c == 1, b, a * .01f);
                            break;
                        case Obj.X23Ring1:
                            if (c == 2) P3Nx(Passive+"attack_ex_2_expring_exeffect_00", st, at, d, false, b * .01f);
                            P3Rot(c == 0 ? Po+"attack_ex_2_exp_ring_1_start" : c == 1 ? Po+"attack_ex_2_exp_ring_1_loop" : Po+"attack_ex_2_exp_ring_1_last", st, at, d, c == 1, s.ErgonObjP(i, 2), b * .01f);
                            break;
                        case Obj.X23Deer2Mark:
                            P3Nx(Passive+"attack_ex_2_expring_exp_pre", age, at, 1, true, s.ErgonObjP(i, 2) * .01f);
                            break;
                        case Obj.X23Sword:
                            P3SwordWarning(at, a != 0, sec, clip);
                            break;
                        case Obj.X23Shoot:
                            // Start on the actual projectile row, not its earlier aiming marker.
                            if (c == 0)
                                P3WarnBox(at, a, d, Rule.X23StaffRange + Rule.X23StaffRadius,
                                    2 * Rule.X23StaffRadius, sec, Rule.X23StaffStartMs * .001f, 0, false, open);
                            break;
                        case Obj.X23Thrust:
                            P3ThrustWarning(b, y, d, sec, clip);
                            break;
                        case Obj.Ex4Laser:
                            // The warning clip ends before the end of the hit rectangle.
                            // Use the full 2000 x 100 footprint, including the -50 origin offset.
                            if (c == 0 || (c == 1 && st < 600))
                            {
                                float r = b * Mathf.Deg2Rad;
                                var from = P3At(x - 50 * d * Mathf.Cos(r), y + 50 * Mathf.Sin(r));
                                P3WarnBox(from, b, d, 2000, 100, sec, s.ErgonObjP(i, 2) * .001f + .6f, 0, false, open);
                            }
                            if (c == 0) P3Rot(Ex4Warning, age, at, d, true, b);
                            // The warning switches to its closing clip when the laser enters Start.
                            else if (c == 1 && st < 1540f)
                                P3Rot(Passive+"attack_ex_4_biglaser_drone_warningbiglaser_last_00", st, at, d, false, b);
                            break;
                        case Obj.Ex4Final:
                            if (c == 4) P3WarnCircle(P3At(x, s.Ex4LandingY(i)), Rule.Ex4InnerRadius * 2,
                                st * .001f, Rule.Ex4FallMs * .001f, 0, false, clip);
                            break;
                        case Obj.Ex4Boom:
                            // Anchor the floor to the impact, not the outer ring. Cnt counts hits, so use birth time.
                            P3Fx(ErgonAtlasPlan.BeadImpactFloor, age, at, d);
                            // The four inner pulses continue after the landing object is gone.
                            if (s.ErgonObjField(i, ErgonObjRules.Cnt) < 4)
                            {
                                PrepareCueStrokes();
                                EntryStroke(at, Rule.Ex4InnerRadius, HazardEdge, ErgonRules.Rate);
                            }
                            break;
                        case Obj.Ex4BoomOut:
                            P3WarnRing(at, 3000, 600, sec, 1.25f, .5f, clip);
                            P3OuterBurst(x, y, age, true, s.ErgonObjField(i, ErgonObjRules.Born));
                            break;
                        case Obj.Ex5Meteor:
                            DrawP3MeteorTarget(s, i, at, age, st, c == 2);
                            break;
                        case Obj.Ex5Floor:
                            s.Ex5FloorFootprint(i, out float length, out float width);
                            if (c == 1 && length > 0 && width > 0)
                                P3FloorPulse(x, y, b, length, width, st);
                            if (length > 0 && width > 0)
                                P3WarnBox(at, b, 1, length, width, sec,
                                    (Rule.Ex5FloorIntroMs + Rule.Ex5FloorPulseMs) * .001f,
                                    // SwFade holds for half the post time. Keep all pulses visible until the row expires.
                                    2 * (Rule.Ex5FloorLifeMs - Rule.Ex5FloorPulseMs) * .001f, false, clip);
                            break;
                        case Obj.Ex5FloorFx:
                            P3Rot(c == 0 ? Po+"attack_ex_5_ex_5_effect_start" : c == 1 ? Po+"attack_ex_5_ex_5_effect_loop" : Po+"attack_ex_5_ex_5_effect_end", st, at, 1, c == 1, b);
                            break;
                    }
                }
            }

            // One queue per presentation pass, reused across frames. Draw ongoing
            // flights after explosions regardless of the order in which slots recycle.
            readonly System.Collections.Generic.List<int> meteorFlights = new System.Collections.Generic.List<int>(32);

            void DrawP3MeteorTarget(RaidSimulation s, int i, Vector2 at, float age, float stateMs, bool landed)
            {
                float scale = s.ErgonObjP(i, 0) * .01f;
                if (landed)
                {
                    P3Nx(Passive + "meteor_meteor_meteorwarning_last_00", stateMs, at, 1, false, scale);
                    return;
                }
                // Keep the same landing effect running across slow and release.
                // MeteorClock draws the timing cue separately above the floor effects.
                P3Nx(Passive + "meteor_meteor_meteorwarning_00", P3Wrap(age, 3000, 600), at, 1, false, scale);
            }

            void MeteorClock(RaidSimulation s, int i, bool held, float aheadMs)
            {
                // Remaining travel advances at 1/20 speed during a hold.
                float left = s.ErgonMeteorTravelLeft(i, aheadMs);
                float radius = s.ErgonMeteorRadius(i);
                var at = P3At(s.ErgonObjX(i), s.ErgonObjY(i));
                var cyan = new Color(.22f, .93f, 1f, .85f);
                EntryStroke(at, radius, held ? cyan : HazardEdge, ErgonRules.Rate);
                if (left > 0f)
                    EntryStroke(at, radius * (1f + .45f * left), held ? Alpha(cyan,.42f) : Alpha(HazardClock,.88f), ErgonRules.Rate);
            }

            void DrawP3MeteorFlight(RaidSimulation s, int i, float ex)
            {
                bool special = s.ErgonObjKind(i) == Obj.Ex5Meteor;
                bool slow = special && s.ErgonObjField(i, ErgonObjRules.Cur) == 1;
                float angle = s.ErgonObjP(i, 1), ms = P3RowMs(s, i, ex);
                float ox, oz;
                if (special)
                    s.Ex5MeteorBody(i, out ox, out oz, out _, ex * 1000f);
                else
                {
                    float t = Mathf.Clamp01(ms / 1000f);
                    ox = 2000f * Mathf.Cos(angle * Mathf.Deg2Rad) * (1f - t);
                    oz = Mathf.Lerp(2000f * Mathf.Sin(angle * Mathf.Deg2Rad), 20f, t);
                }

                var body = P3At(s.ErgonObjX(i) + ox, s.ErgonObjY(i), oz);
                // The sprite's tail points up in the atlas, unlike horizontal beam artwork.
                var saved = A.MapSpace(body);
                try
                {
                    P3Rot(slow ? Po + "meteor_meteor_slow" : Po + "meteor_meteor_loop",
                        ms, body, 1, true, angle - 90f, s.ErgonObjP(i, 0) * .01f);
                }
                finally { GUI.matrix = saved; }
            }

            void DrawP3MeteorImpact(RaidSimulation s, int i, Vector2 at, float ms)
            {
                float scale = s.ErgonObjP(i, 0) * .01f;
                // Keep the flash at impact, fade its long debris tail during the 100 ms barrage.
                float opacity = Mathf.Lerp(1f, .25f, Mathf.InverseLerp(80f, 420f, ms));
                if (s.ErgonObjP(i, 2) == 1000f) opacity *= .67f;
                var tint = new Color(1, 1, 1, opacity);
                void Impact(string key) => A.DrawEffect(key, ms * .001f, at, A.NfK(key) * scale, 1, tint, false);
                Impact(Po + "meteor_meteor_boom");
                Impact(Passive + "meteor_meteor_meteorex_00");
            }

            // Both representations use the same two variants. A storm heading is already in world space.
            void P3LineWarning(int variant, float ms, Vector2 at, int facing, float heading)
            {
                P3Rot(variant == 0 ? Po+"moon_0_line_warning_0" : Po+"moon_0_line_warning_1", ms, at, facing, false, heading);
                if (ms >= 540f && ms < 1800f)
                    P3Rot(Passive+"moon_0_bulletwarningstart_00", ms - 540f, at, facing, false, heading);
            }

            void P3LineFire(int variant, float ms, Vector2 at, int facing, float heading)
            {
                if (ms < 720f)
                    P3Rot(variant == 0 ? Po+"moon_0_line_boom_0" : Po+"moon_0_line_boom_1", ms, at, facing, false, heading);
                if (variant == 0 && ms < 840f)
                    P3Fx(Passive+"moon_0_bulletwarningshoot_00", ms, at, facing);
            }

            void P3StormCue(int state, RaidSimulation.StormCue cue, float ex)
            {
                const float tickMs = 1000f / 60f;
                float subTick = Mathf.Clamp(ex * 1000f, 0f, tickMs);
                float warningMs = cue.WarningTicks * tickMs + subTick;
                float fireMs = cue.FireTicks * tickMs + subTick;
                var origin = P3At(cue.OriginX, cue.OriginY);
                if (state == 1)
                {
                    P3LineWarning(cue.Variant, warningMs, origin, 1, cue.Heading);
                    return;
                }

                if (fireMs < 840f) P3LineFire(cue.Variant, fireMs, origin, 1, cue.Heading);
                P3Fx(state == 2 ? BulletFx : state == 3 ? Po+"bullet_bullet_slow" : Po+"bullet_bullet_last",
                    state == 4 ? cue.LastTicks * tickMs + subTick : fireMs, P3At(cue.X, cue.Y), 1, state != 4);
            }

            void P3ExCover(RaidSimulation s, float ex)
            {
                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = s.ErgonObjKind(i);
                    if (k < Obj.PurpleBead || k > Obj.X6CutIn) continue;
                    int d = s.ErgonObjDir(i), c = s.ErgonObjField(i, ErgonObjRules.Cur);
                    float age = s.ErgonObjMs(i) + ex * 1000f, st = P3RowMs(s, i, ex);
                    float x = s.ErgonObjX(i), y = s.ErgonObjY(i), a = s.ErgonObjP(i, 0), b = s.ErgonObjP(i, 1);
                    var at = P3At(x, y);
                    switch (k)
                    {
                        case Obj.Ex0Staff:
                            P3Fx(c == 0 ? Po+"attack_ex_0_attack_ex_0_staff_start" :
                                c == 1 ? Po+"attack_ex_0_attack_ex_0_staff_spin" :
                                Po+"attack_ex_0_attack_ex_0_staff_last", st, at, d, c == 1);
                            break;
                        case Obj.Ex0Avatar:
                            if (c == 2 && st >= 280f && st < 1240f)
                                P3Rot(Passive+"attack_ex_0_avatar_dasheffect_00", st - 280f, at, d, false, d < 0 ? 180f - a : a);
                            P3Fx(c == 0 ? Po+"attack_ex_0_attack_ex_0_avatar_0_start" :
                                c == 1 ? Po+"attack_ex_0_attack_ex_0_avatar_0_loop" :
                                Po+"attack_ex_0_attack_ex_0_avatar_0_attack", st, at, d, c == 1);
                            break;
                        case Obj.Ex0Grab:
                            P3Fx(c == 0 ? Po+"invincible_object_invincible_grab_start" :
                                c == 1 ? Po+"invincible_object_invincible_grab_loop" :
                                Po+"invincible_object_invincible_grab_off", st, at, d, c == 1);
                            break;
                        case Obj.Ex1Animal:
                            if (c == 1 && st >= 500f)
                                P3Rot(Passive+"attack_ex_1_wateranimal_animal_move_0", (st - 500f) % 500f, at, d, false, s.ErgonObjP(i,4));
                            P3Fx(c == 0 ? Po+"attack_ex_1_avatar_animal_start" :
                                c == 1 ? Po+"attack_ex_1_avatar_animal_move" :
                                Po+"attack_ex_1_avatar_animal_end", st, at, d, c == 1);
                            break;
                        case Obj.X23Deer0:
                            P3DeerTrail(at, d, Mathf.Atan2(s.ErgonObjP(i,3) - b, d * (a - s.ErgonObjP(i,2))) * Mathf.Rad2Deg,
                                age, st, c == 1, false);
                            P3Fx(c == 0 ? Po+"attack_ex_2_deer_move" :
                                Po+"attack_ex_2_deer_last", st, at, d, c == 0);
                            break;
                        case Obj.X23Deer1:
                            P3DeerTrail(at, d, s.ErgonObjP(i,10), age, st, c == 3, c < 3);
                            // Routing states 11 and 12 keep moving until the next tick.
                            // Only Last starts a new animation clock.
                            if (c == 3) P3Fx(Po+"attack_ex_2_deer_last_1", st, at, d);
                            else P3Fx(Po+"attack_ex_2_deer_move_createring", age, at, d, true);
                            break;
                        case Obj.X23Deer2:
                            P3DeerTrail(at, d, Mathf.Atan2(s.ErgonObjP(i,4) - s.ErgonObjP(i,6),
                                d * (s.ErgonObjP(i,5) - s.ErgonObjP(i,3))) * Mathf.Rad2Deg, age, st, c == 1, true);
                            P3Fx(c == 0 ? Po+"attack_ex_2_deer_move_createring_2" :
                                Po+"attack_ex_2_deer_last_2", st, at, d, c == 0);
                            break;
                        case Obj.X23Staff2:
                            P3Fx(c == 0 ? Po+"attack_ex_2_staff_loop" :
                                c == 1 ? Po+"attack_ex_2_staff_casting" :
                                c == 2 ? Po+"attack_ex_2_staff_rotate" :
                                Po+"attack_ex_2_staff_rotate_end", st, at, d, c == 0 || c == 2);
                            break;
                        case Obj.X23Staff3:
                            P3Fx(Po+"attack_ex_3_ex3_staff_start", age, at, d, false);
                            break;
                        case Obj.X23StaffFan:
                            P3Fx(c == 0 ? Po+"attack_ex_3_ex3_staffavatar_start" :
                                Po+"attack_ex_3_ex3_staffavatar_end", st, at, d, false);
                            break;
                        case Obj.X23RingStaff:
                            P3Fx(c == 0 ? Po+"attack_ex_3_ex3_staffavatar_0_start" :
                                c == 1 ? Po+"attack_ex_3_ex3_staffavatar_0_shot" :
                                Po+"attack_ex_3_ex3_staffavatar_0_end", st, at, d, c == 0);
                            break;
                        case Obj.X23Thrust:
                            P3Fx(Po+"attack_ex_3_ex3_avatar_thrust", age, at, d, false);
                            break;
                        case Obj.X23LastStaff:
                            if (c == 0 && st >= 100f)
                                P3Rot(Passive+"attack_ex_3_staff_last_last_effect", st - 100f, at, d, false,
                                    (s.ErgonObjField(i, ErgonObjRules.Born) % 360) * 137 % 360);
                            P3Fx(c == 0 ? Po+"attack_ex_3_ex3_laststaff_start" :
                                Po+"attack_ex_3_ex3_laststaff_end", st, at, d, c == 0);
                            break;
                        case Obj.X23LastFan:
                            P3Rot(Passive+"attack_ex_3_staff_last_weaponspin_02", age, at, d, false, s.ErgonObjP(i,4));
                            P3Fx(Po+"attack_ex_3_ex3_laststaff_avatar", age, at, d, false);
                            break;
                        case Obj.Ex4Av0:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_avatar_start" :
                                c == 1 ? Po+"attack_ex_4_attack_ex_4_avatar_loop" :
                                c == 2 ? Po+"attack_ex_4_attack_ex_4_avatar_shot_x" :
                                Po+"attack_ex_4_attack_ex_4_avatar_end", st, at, d, c == 1 || c == 2);
                            break;
                        case Obj.Ex4Av1:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_avatar_start_1" :
                                c == 1 ? Po+"attack_ex_4_attack_ex_4_avatar_loop_1" :
                                c == 2 ? Po+"attack_ex_4_attack_ex_4_avatar_shot_y" :
                                Po+"attack_ex_4_attack_ex_4_avatar_end_1", st, at, d, c == 1);
                            break;
                        case Obj.Ex4Av2:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_avatar_start_2" :
                                c == 1 ? Po+"attack_ex_4_attack_ex_4_avatar_loop_2" :
                                c == 2 ? Po+"attack_ex_4_attack_ex_4_avatar_shot_rotate" :
                                Po+"attack_ex_4_attack_ex_4_avatar_end_2", st, at, d, c == 1 || c == 2);
                            break;
                        case Obj.Ex4Av3:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_avatar_start_3" :
                                c == 1 ? Po+"attack_ex_4_attack_ex_4_avatar_loop_3" :
                                c == 2 ? Po+"attack_ex_4_attack_ex_4_avatar_shot_3_rotate" :
                                Po+"attack_ex_4_attack_ex_4_avatar_end_3", st, at, d, c == 1 || c == 2);
                            break;
                        case Obj.Ex4Bead:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_bead_start" :
                                c == 1 ? Po+"attack_ex_4_attack_ex_4_bead_loop" :
                                c == 2 ? Po+"attack_ex_4_attack_ex_4_bead_shot_0" :
                                c == 3 ? Po+"attack_ex_4_attack_ex_4_bead_shot_1_0" :
                                c == 4 ? Po+"attack_ex_4_attack_ex_4_bead_shot_1_1" :
                                Po+"attack_ex_4_attack_ex_4_bead_union", st, at, d, c == 1);
                            break;
                        case Obj.Ex4BeadAvatar:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_beadavatarloop" :
                                Po+"attack_ex_4_attack_ex_4_beadavatarend", st, at, d, c == 0);
                            break;
                        case Obj.Ex4Final:
                            P3Fx(c == 0 ? Po+"attack_ex_4_attack_ex_4_bead_last" :
                                c == 1 ? Po+"attack_ex_4_attack_ex_4_bead_last_loop" :
                                c == 2 ? Po+"attack_ex_4_attack_ex_4_bead_lastunionstart" :
                                c == 3 ? Po+"attack_ex_4_attack_ex_4_bead_lastunionloop" :
                                Po+"attack_ex_4_attack_ex_4_bead_lastuniondown", st, at, d, c == 1 || c == 3);
                            break;
                        case Obj.Ex5Field:
                            if ((c == 0 || c == 2) && st < 940f)
                                P3Fx(Passive+"attack_ex_5_meteor_field_meteorfield_start_effect_00", st, at, d);
                            P3Fx(c == 0 ? Po+"attack_ex_5_ex_5_meteor_manager_start" :
                                c == 1 ? Po+"attack_ex_5_ex_5_meteor_manager_loop" :
                                c == 2 ? Po+"attack_ex_5_ex_5_meteor_manager_calling" :
                                Po+"attack_ex_5_ex_5_meteor_manager_end", st, at, d, c == 1 || c == 2);
                            break;
                        case Obj.Ex5Avatar:
                            P3Fx(c == 0 ? Po+"attack_ex_5_ex_5_avatar_start" :
                                c == 1 ? Po+"attack_ex_5_ex_5_avatar_loop_0" :
                                c == 2 ? Po+"attack_ex_5_ex_5_avatar_attack_0" :
                                c == 3 ? Po+"attack_ex_5_ex_5_avatar_loop_1" :
                                Po+"attack_ex_5_ex_5_avatar_attack_1", st, at, d, c == 1 || c == 3);
                            break;
                        case Obj.Ex5Staff:
                            P3Fx(c == 0 ? Po+"attack_ex_5_staff_start" :
                                c == 1 ? Po+"attack_ex_5_staff_loop" :
                                Po+"attack_ex_5_staff_end", st, at, d, c == 1);
                            break;
                        case Obj.X6Hole:
                            P3Fx(c == 0 ? Po+"attack_ex_6_blackhole_start" :
                                c == 1 ? Po+"attack_ex_6_blackhole_loop" :
                                c == 2 ? Po+"attack_ex_6_blackhole_move" :
                                c == 3 ? Po+"attack_ex_6_blackhole_pull" :
                                c == 4 ? Po+"attack_ex_6_blackhole_shot" :
                                c == 5 ? Po+"attack_ex_6_blackhole_move_last" :
                                c == 6 ? Po+"attack_ex_6_blackhole_pull_last" :
                                Po+"attack_ex_6_blackhole_end", st, at, d, c == 1 || c == 2 || c == 3 || c == 4 || c == 5 || c == 6);
                            if (c == 4)
                            {
                                // X6HoleShot stops new flashes at 9500 ms. Let the ninth finish.
                                int shot = Mathf.FloorToInt(st / 1000f);
                                float shotMs = st - shot * 1000f;
                                if (shot >= 1 && shot <= 9 && shotMs < 960f)
                                    P3Rot(Passive+"attack_ex_6_blackhole_blackhole_shot_00",
                                        shotMs, P3At(x, y + 1), d, false, shot * 40f);
                            }
                            break;
                        case Obj.X6Pull:
                            P3Fx(c == 0 ? Po+"attack_ex_6_pulling_start" :
                                Po+"attack_ex_6_pulling_pull", st, at, d, c == 1);
                            break;
                        case Obj.X6Avatar2:
                            P3Fx(c == 0 ? Po+"attack_ex_6_avatar_2_0_loop" :
                                c == 1 ? Po+"attack_ex_6_avatar_2_1_loop" :
                                c == 2 ? Po+"attack_ex_6_avatar_2_2_loop" :
                                c == 3 ? Po+"attack_ex_6_avatar_2_attack_0" :
                                c == 4 ? Po+"attack_ex_6_avatar_2_attack_1" :
                                Po+"attack_ex_6_avatar_2_attack_2", st, at, d, c == 0 || c == 1 || c == 2);
                            break;
                        case Obj.X6Staff:
                            P3Fx(c == 0 ? Po+"attack_ex_6_staff_start" :
                                c == 1 ? Po+"attack_ex_6_staff_rotate" :
                                Po+"attack_ex_6_staff_wait", st, at, d, c == 1 || c == 2);
                            break;
                        case Obj.X6Orb:
                            P3Fx(c == 0 ? Po+"attack_ex_6_bead_start" :
                                c == 1 ? Po+"attack_ex_6_bead_loop" :
                                c == 2 ? Po+"attack_ex_6_bead_loop_shot" :
                                Po+"attack_ex_6_bead_last", st, at, d, c == 1 || c == 2);
                            if (c == 2 && a > 300f)
                            {
                                // Hit holds the current burst's first tick. Do not retrigger after shooting stops.
                                float flash = (s.TickIndex - s.ErgonObjField(i, ErgonObjRules.Hit)) * (1000f / 60f) + ex * 1000f;
                                if (flash < 840f) P3Fx(Passive+"attack_ex_6_bead_bulletwarningshoot_00", flash, at, d);
                            }
                            break;
                        case Obj.X6Invincible:
                            // Unlike Ex0Grab, the final shield has no state changes. Its lifetime is authoritative.
                            const float grabIntroMs = 840f;
                            if (age < grabIntroMs)
                                P3Fx(Po+"invincible_object_invincible_grab_start", age, at, d);
                            else
                                P3Fx(Po+"invincible_object_invincible_grab_loop", age - grabIntroMs, at, d, true);
                            break;
                        case Obj.StackSphere:
                            if (c < 2) break;
                            P3Fx(c == 2 ? Po+"stackobject_activate" :
                                c == 3 ? Po+"stackobject_activate_loop" :
                                c == 4 ? Po+"stackobject_activate_shot" :
                                Po+"stackobject_activate_end", st, at, d, c == 3);
                            break;
                        case Obj.VoidAnimal:
                            if (c == 0) break;
                            P3Fx(c == 1 ? Po+"voidobject_animal_start" :
                                c == 2 ? Po+"voidobject_animal_loop" :
                                Po+"voidobject_animal_attack", st, at, d, c == 2);
                            break;
                        case Obj.VoidBullet:
                            P3Fx(c == 0 ? Po+"voidobject_void_start" :
                                c == 1 ? Po+"voidobject_void_loop" :
                                Po+"voidobject_void_end", st, at, d, c == 1);
                            break;
                        case Obj.PurpleBead:
                        case Obj.RestoreBead:
                        {
                            bool heal = k == Obj.RestoreBead;
                            float duration = heal ? ErgonP3SphereRules.RestoreFlyMs : Rule.PurpleFlyMs;
                            float t = Mathf.Clamp01(age / duration), arc = 4 * t * (1 - t);
                            var boss = RaidSimulation.ErgonPx(s.Boss.Position);
                            float gx = heal ? a : s.ErgonObjP(i, 2), gz = heal ? b : s.ErgonObjP(i, 3);
                            var p = P3At(Mathf.Lerp(x, boss.x + (heal ? 0 : a), t) + arc * gx, Mathf.Lerp(y, boss.y, t),
                                Mathf.Lerp(heal ? 0 : 60, heal ? 80 : b, t) + arc * gz);
                            if (age < duration) P3Fx(heal ? Po+"stackobject_restore" : Po+"guageobject_gauge_purple", age, p, 1, true);
                            else P3Fx(heal ? Po+"stackobject_restore_end" : Po+"guageobject_gauge_purple_end", age - duration, p, 1);
                            break;
                        }
                        case Obj.Ex0Storm:
                        {
                            int count = s.ErgonP3StormCount(i);
                            for (int j = 0; j < count; j++)
                            {
                                int state = s.ErgonP3StormBullet(i, j, out var cue);
                                if (state != 0) P3StormCue(state, cue, ex);
                            }
                            break;
                        }
                        case Obj.Ex1Rune:
                            if ((s.ErgonObjField(i, ErgonObjRules.Aux) & 1) != 0)
                                P3Fx(Po+"attack_ex_1_rune_loop", age, at, 1, true);
                            break;
                        case Obj.Ex1Clone75:
                        case Obj.Ex1Clone50:
                            bool end = k == Obj.Ex1Clone50 && c == 2;
                            P3Nx(end ? Po+"attack_ex_1_rune_end" : Po+"attack_ex_1_rune_loop", end ? st : age, at, 1, !end, a);
                            break;
                        case Obj.Ex1Laser:
                            float angle = Mathf.Atan2(s.ErgonObjP(i, 3) - y, x - s.ErgonObjP(i, 2)) * Mathf.Rad2Deg;
                            P3Beam(s, i, st, c != 0, true, angle);
                            break;
                        case Obj.X23Sword:
                            P3Fx(a == 0 ? Po+"attack_ex_3_ex3_avatar_0" : Po+"attack_ex_3_ex3_avatar_1", age, at, d);
                            break;
                        case Obj.X23Shoot:
                            if (c != 0)
                            {
                                PrepareCueStrokes();
                                EntryStroke(at, Rule.X23StaffRadius, HazardEdge);
                            }
                            if (c == 0)
                            {
                                // Visual-only spin. Do not consume combat RNG or change the warning trajectory.
                                float turn = Mathf.Floor(st / 100f);
                                P3Rot(Passive+"attack_ex_3_staff_shoot_shoot_staff_effect", st % 100f, at, d, false, a - 30f * turn);
                            }
                            else
                            {
                                // The staff is vertical in its sheet. The propulsion streak is horizontal.
                                P3Rot(Passive+"attack_ex_3_staff_shoot_speed_effect_00", st % 200f, at, d, false, a);
                                P3Rot(Po+"attack_ex_3_ex3_staff_shoot", st, at, d, true, a + 90f);
                            }
                            break;
                        case Obj.Ex4Laser:
                            if (c < 3 && s.ErgonObjP(i, 3) >= 0)
                            {
                                int parent = s.ErgonObjField(i, ErgonObjRules.Aux) - 1;
                                if (parent >= 0 && parent < ErgonObjRules.Cap &&
                                    s.ErgonObjField(parent, ErgonObjRules.Born) == s.ErgonObjField(i, ErgonObjRules.Aux2))
                                {
                                    bool triple = s.ErgonObjKind(parent) == Obj.Ex4Av3;
                                    string ring = triple ? (c == 0 ? Po+"attack_ex_4_attack_ex_4_ring_3_loop" : Po+"attack_ex_4_attack_ex_4_ring_3_rotate")
                                        : (c == 0 ? Po+"attack_ex_4_attack_ex_4_ring_loop" : Po+"attack_ex_4_attack_ex_4_ring_rotate");
                                    P3Rot(ring, st, at, d, true, b);
                                    if (c == 0 && st < 440f)
                                        P3Rot(Passive+"attack_ex_4_avatar_avatar_loop_02_weapon_0", st, at, d, false, b);
                                }
                            }
                            if (c > 0)
                                P3Rot(c == 1 ? Po+"attack_ex_4_drone_biglaser_start" : c == 2 ? Po+"attack_ex_4_drone_biglaser_loop" : Po+"attack_ex_4_drone_biglaser_last", st, at, d, c == 2, b);
                            break;
                        case Obj.Ex4Boom:
                            P3Fx(ErgonAtlasPlan.Ex4ImpactCover, age, at, d);
                            break;
                        case Obj.Ex4BoomOut:
                            P3OuterBurst(x, y, age, false);
                            break;
                        case Obj.Ex5Meteor:
                            if (c == 2) DrawP3MeteorImpact(s, i, at, st);
                            else meteorFlights.Add(i);
                            break;
                        case Obj.X6Volley:
                        {
                            // Keep the emitter compressed. Pull, delay, and consumed bits come from the hit simulation.
                            int count = RaidSimulation.Ex6VolleyCount(Mathf.RoundToInt(s.ErgonObjP(i, 4)), Mathf.RoundToInt(s.ErgonObjP(i, 3)));
                            for (int j = 0; j < count && j <= 30; j++)
                            {
                                int row = i * ErgonObjRules.Stride;
                                if (!RaidSimulation.Ex6VolleyBullet(s.ErgonObj, row, j, s.TickIndex, out float px, out float py, out int shotTick)) continue;
                                float t = Mathf.Clamp01(ex * 60);
                                if (t > 0 && RaidSimulation.Ex6VolleyBullet(s.ErgonObj, row, j, s.TickIndex + 1, out float nx, out float ny))
                                {
                                    px = Mathf.Lerp(px, nx, t);
                                    py = Mathf.Lerp(py, ny, t);
                                }
                                if (s.ErgonAction == Rule.X6E16) p3RetiringBullets.Add(new Vector3(px, py, 0));
                                float flightMs = (s.TickIndex - shotTick + t) * (1000f / 60f);
                                P3Fx(BulletFx, flightMs, P3At(px, py), 1, true);
                            }
                            break;
                        }
                        case Obj.X6PullBullet:
                            if (s.ErgonAction == Rule.X6E16) p3RetiringBullets.Add(new Vector3(x, y, s.ErgonObjP(i, 4)));
                            P3Fx(c == 2 ? Po+"bullet_bullet_last" : Po+"bullet_bullet_pulling", c == 2 ? st : age, P3At(x, y, s.ErgonObjP(i, 4)), 1, c != 2);
                            break;
                        case Obj.X6Avatar:
                            bool second = s.ErgonObjP(i, 4) != 0;
                            if (second) P3Fx(c == 0 ? Po+"attack_ex_6_avatar_1_start" : c == 1 ? Po+"attack_ex_6_avatar_1_loop" : Po+"attack_ex_6_avatar_1_attack", st, at, d, c == 1);
                            else P3Fx(c == 0 ? Po+"attack_ex_6_avatar_0_start" : c == 1 ? Po+"attack_ex_6_avatar_0_loop" : Po+"attack_ex_6_avatar_0_attack", st, at, d, c == 1);
                            break;
                        case Obj.X6CutIn:
                            break; // P3CutIn: the picture is over the crystal and the cues
                    }
                }

                // The hole can move again while the release effect remains at the end of the pull.
                foreach (var ev in s.Events)
                {
                    if (ev.Kind != "ErgonP3Ex6HolePullEnd" || ev.Age >= 1f) continue;
                    P3Fx(Passive+"attack_ex_6_blackhole_pull_end_effect_00",
                        (ev.Age + ex) * 1000f, A.ScreenAt(ev.Position, 0), 1);
                }
            }

            // Use the current boss clock on late joins. Text keys from p3/tools/c3_strings.txt.
            void P3ExNotice(RaidSimulation s)
            {
                int act = s.ErgonAction;
                float ms = P3ActMs(s, act);
                string text;
                switch (act)
                {
                    case Rule.Ex0A13: text = "이 공간을 빌어 힘을 쏟아내겠네."; break;
                    case Rule.Ex1A14: text = "모든 곳을 아우르는 가장 높은 곳."; break;
                    case Rule.X23A15: ms -= P3Frame(act, 11); text = "난 이곳을 지켜내겠네!"; break;
                    case Rule.X23A16: text = "그들의 의미를 알아주길 바라네."; break;
                    case Rule.Ex4A: text = "오래전, 마이어의 부탁으로 모두가 힘을 모았지."; break;
                    case Rule.Ex5A:
                        text = "천공에서 빗발치는";
                        if (ms >= P3Frame(act, 16)) { ms -= P3Frame(act, 16); text = "유성우들을 보게나!"; }
                        break;
                    case Rule.X6E9:
                        text = "시공의 흐름을...";
                        if (ms >= P3Frame(act, 12)) { ms -= P3Frame(act, 12); text = "원래대로 돌려놓겠네!"; }
                        break;
                    default: return;
                }
                if (ms >= 0 && ms < 3000) A.StampUrNotice(text, null);
            }

            static string P3CastLabel(int key)
            {
                switch (key)
                {
                    case Rule.NaCast0: return "시간 조율";
                    case Rule.NaCast60: return "쇄도하는 물결";
                    case Rule.NaCast61: return "시간 조율";
                    case Rule.CastP3Slot7: return "힘의 파동";
                    case Rule.CastP3Slot9: return "조화의 경계 - 특이점";
                    case Rule.CastEx40: return "첫 번째 흐름";
                    case Rule.CastEx41: return "두 번째 흐름";
                    case Rule.CastEx42: return "마지막 흐름";
                    case Rule.X6CastLast: return "극의 종착점";
                    case Rule.X6CastPull: return "흡수 영역";
                    case Rule.X6CastPullStart: return "방출 영역";
                    default: return null;
                }
            }

            void P3ExHud(RaidSimulation s)
            {
                if (s.ErgonP3BattleTick == 0 || s.ErgonP3Ex6CutIn) return;
                int left = s.ErgonP3BonusEndTick - s.TickIndex;
                int face = 1000 + s.ErgonFaceNow;
                if (s.ErgonAction == Rule.ActNeutralize)
                {
                    A.StampUrGauge(face, 1f - P3ActMs(s, Rule.ActNeutralize) / Rule.NeutralizeMs,
                        new Color32(0, 216, 9, 255), "힘이 부치는군...");
                    return;
                }
                if (s.ErgonP3InLast || s.ErgonAction == Rule.ActEnd00 || s.ErgonAction == Rule.ActEnd01) return;
                P3ExNotice(s);
                string cast = P3CastLabel(s.ErgonCastName);
                if (cast != null && s.ErgonCastTotalMs > 0)
                {
                    // StampUrGauge reads the matrix's screen offset. Keep casting above the EX gauge.
                    var saved = GUI.matrix;
                    var shifted = saved;
                    shifted.m13 -= Screen.height * .065f;
                    GUI.matrix = shifted;
                    A.StampUrGauge(face, s.ErgonCastElapsedMs / (float)s.ErgonCastTotalMs, new Color32(255, 190, 68, 255), cast);
                    GUI.matrix = saved;
                }
                if (left > 0)
                {
                    A.StampUrGauge(2003, left * 1000f / (60 * Rule.BonusWindowMs), Color.white,
                        "기력 회복"); // Ergon_3Phase_DamageBonus_UI, BossPatternGauge #3
                }
                else if (s.ErgonP3GaugeUi || s.ErgonP3ExOn)
                {
                    A.DrawSourceScreenGauge(face, s.ErgonP3ExGauge / (float)Rule.ExGaugeMax,
                        s.ErgonP3ExOn ? new Color32(204, 129, 255, 255) : ErgonCastBlue,
                        s.ErgonP3TakenAppendage > 0 ? $"피해량 {s.ErgonP3TakenAppendage}% 증가" : ""); // Ergon_3Phase_Gauge_Up
                }
            }
        }
    }
}
