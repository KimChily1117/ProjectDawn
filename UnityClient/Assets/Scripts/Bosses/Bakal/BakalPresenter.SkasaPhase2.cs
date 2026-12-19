using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 5 (Research/bakal-dragons-restore-20261209/R5-SKASA-PHASE2.md), client side of
    //  RaidSimulation.SkasaPhase2.cs: 냉룡 스카사 Change_Phase_Dive / Change_Phase_Jump / Change_Phase, 1PhaseMain (dive / trace / attack /
    //  roar), WeatherChange, Groggy and the objects icefloor / icicle / icepillar / blizzard / snowfall / telephone. Art: Tools/ImportSkasaPhase2.py
    //  -> Resources/BakalDragons/skasaphase2.json (bodies sk2_*, p2 copies sk2x_<id>, effects sk2_*). The phase-2 body image (skasa_p2.img) is
    //  RaidDemoApp.SkasaPhase2Body: DrawEffect swaps a Skasa body clip <id> for sk2x_<id> while Skasa is in phase 2. Reads only fields
    //  DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Boss). No LINQ / no allocation in the draw paths.
    //  Not drawn this round (labelled): the acts' own SUB ANI / animation-object layers, LINK IMAGE INDEX ID 100, changephasecam, NOTICE
    //  texts / cast bars (DragonVar / events only), the icicle's fall height (drawn at its landing point from the spawn).
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            bool Sk2Here => A.sim != null && A.sim.InDragonBossRoom && A.ViewedRoom == RaidSimulation.BossRoom && A.sim.BakalDragon == DragonRules.Skasa;

            // ================= body (Skasa chain in DrawDragon; true = drawn) =================
            bool DrawSkasaPhase2Body(int a, Vector2 p, int f, float t, Color tint)
            {
                string id = null;
                bool loop = false;
                float at = t;

                switch (a)
                {
                    case RaidSimulation.DragonActPhaseShift:
                        {
                            int sub = A.sim.DragonSub;
                            id = sub == SkasaPhase2Rules.SubDive ? "sk2_cdive" : sub == SkasaPhase2Rules.SubJump ? "sk2_jump" : "sk2_change";
                            at = A.DragonSubAge;
                            break;
                        }
                    case RaidSimulation.DragonActSkasaMainDive: id = "sk2_mdive"; break;
                    case RaidSimulation.DragonActSkasaMainTrace: id = "sk2_mtrace"; loop = true; break;
                    case RaidSimulation.DragonActSkasaMainAttack: id = "sk2_mattack"; break;
                    case RaidSimulation.DragonActSkasaMainRoar: id = "sk2_mroar"; break;
                    case RaidSimulation.DragonActSkasaWeather: id = "sk2_weather"; break;
                    case RaidSimulation.DragonActSkasaGroggy: id = "sk_groggy"; loop = true; break; // groggy.act BASE Groggy.ani (700 loop)
                }

                if (id == null)
                {
                    return false;
                }

                A.DrawEffect(id, at, p, A.NfK(id), f, tint, loop);
                return true;
            }

            Vector2 Sk2Map(float x, float y) => A.ScreenPoint(DragonRules.World(A.sim.CurrentDragonGeo, x, y));

            // ================= under the actors: SIMPLE WARNINGs, BOTTOM layers =================
            void DrawSkasaPhase2Ground(int f)
            {
                if (!Sk2Here)
                {
                    return;
                }

                int a = A.sim.DragonAction;
                var bw = A.sim.Boss.Position;
                float t = A.SkasaAge;

                if (a == RaidSimulation.DragonActSkasaMainDive)
                {
                    // frame 16 (1920) SIMPLE WARNING PARENT (415, 0) SIZE 700 TIME 1000 POST 100 (the dive's start point)
                    var from = Sk2Map(A.sim.DragonVar[SkasaPhase2Rules.VFromX] + f * SkasaPhase2Rules.DiveWarnX, A.sim.DragonVar[SkasaPhase2Rules.VFromY]);
                    A.DrawSimpleWarningCircle(from, SkasaPhase2Rules.DiveWarnSize, t - SkasaPhase2Rules.DiveWarnMs / 1000f,
                        SkasaPhase2Rules.DiveWarnTimeMs / 1000f, SkasaPhase2Rules.DiveWarnPostMs / 1000f, 0);
                }
                else if (a == RaidSimulation.DragonActSkasaMainAttack)
                {
                    // ON SET ACTION SIMPLE WARNING PARENT (0, 0) SIZE 650 TIME 950 POST 50
                    A.DrawSimpleWarningCircle(Sk2Map(A.sim.DragonVar[SkasaPhase2Rules.VFromX], A.sim.DragonVar[SkasaPhase2Rules.VFromY]), SkasaPhase2Rules.AttackWarnSize, t,
                        SkasaPhase2Rules.AttackWarnTimeMs / 1000f, SkasaPhase2Rules.AttackWarnPostMs / 1000f, 0);
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    float st = (now - o.StateStartTick) / 60f;
                    var p = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SkasaIceFloor:
                            {
                                string id = o.State == SkasaPhase2Rules.SStart ? "sk2_floor_s" : o.State == SkasaPhase2Rules.SLoop ? "sk2_floor_l" : "sk2_floor_e";
                                A.NfDraw(id, st, p, 1, 1, o.State == SkasaPhase2Rules.SLoop);
                                break;
                            }
                        case NabelObjectiveKind.SkasaIcicle:
                            if (o.State == 0)
                            {
                                // SIMPLE WARNING PARENT (-750, 0) SIZE 140 TIME 850 POST 50 = the landing point
                                A.DrawSimpleWarningCircle(p, SkasaPhase2Rules.IcicleWarnSize, st, SkasaPhase2Rules.IcicleWarnTimeMs / 1000f, SkasaPhase2Rules.IcicleWarnPostMs / 1000f, 0);
                            }
                            else
                            {
                                A.NfDraw("sk2_icicle_b", st, p, 1, 1, false); // IceBulletBoom_Bottom (BOTTOM)
                            }

                            break;
                        case NabelObjectiveKind.SkasaIcePillar:
                            if (o.State == SkasaPhase2Rules.SStart || o.State == SkasaPhase2Rules.SLoop)
                            {
                                // GREEN SIMPLE WARNING 400 x 100 TIME 500 POST 5400 (drawn as the source circle at width 400, depth 100 / 400)
                                float markerAge = (now - o.SpawnTick) / 60f;
                                A.DrawSimpleWarningCircle(p, 400, markerAge, .5f, 5.4f, 3, false, 100f / 400f / .29f);
                            }

                            break;
                    }
                }
            }

            // ================= over the actors: the objects' bodies =================
            void DrawSkasaPhase2Over()
            {
                if (!Sk2Here)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    float st = (now - o.StateStartTick) / 60f;
                    var p = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SkasaIcicle:
                            if (o.State == 0)
                            {
                                // falling from the spawn point (z 1500) to the landing point: X -750 / Z -1500 per second
                                float u = Mathf.Clamp01(st / (SkasaPhase2Rules.IcicleFallMs / 1000f));
                                var at = A.ScreenAt(o.Anchor + (o.Position - o.Anchor) * u, (1f - u) * 1500f);
                                A.NfDraw("sk2_icicle", st, at, 1, 1, true);
                            }
                            else
                            {
                                A.NfDraw("sk2_icicle_x", st, p, 1, 1, false);
                            }

                            break;
                        case NabelObjectiveKind.SkasaIcePillar:
                            {
                                string id = o.State == SkasaPhase2Rules.SStart ? "sk2_pillar_s" : o.State == SkasaPhase2Rules.SLoop ? "sk2_pillar_l" : "sk2_pillar_e";
                                A.NfDraw(id, st, p, 1, 1, o.State == SkasaPhase2Rules.SLoop);
                                break;
                            }
                        case NabelObjectiveKind.SkasaBlizzard:
                            A.NfDraw("sk2_blizzard", st, p, 1, o.Direction, false);
                            break;
                        case NabelObjectiveKind.SkasaSnowfall:
                            {
                                string id = o.State == SkasaPhase2Rules.SStart ? "sk2_snow_s" : o.State == SkasaPhase2Rules.SLoop ? "sk2_snow_l" : "sk2_snow_e";
                                A.NfDraw(id, st, p, 1, 1, o.State == SkasaPhase2Rules.SLoop);
                                break;
                            }
                        case NabelObjectiveKind.SkasaTelephone:
                            if (o.State == 0)
                            {
                                float u = Mathf.Clamp01(st / (SkasaPhase2Rules.PhoneFallMs / 1000f));
                                var at = A.ScreenAt(o.Position, (1f - u) * 500f); // z 500 -> 0 over 5000 ms
                                A.NfDraw("sk2_phone_p", st, at, 1, 1, true);
                                // Parachute: GREEN SIMPLE WARNING 80 TIME 4950
                                A.DrawSimpleWarningCircle(p, 80, st, 4.95f, 0f, 3);
                            }
                            else
                            {
                                A.NfDraw("sk2_phone", st, p, 1, 1, true);
                            }

                            break;
                    }
                }
            }
        }

        // ================= the phase-2 body image: Skasa body clip <id> -> sk2x_<id> (skasa_p2.img) =================
        readonly System.Collections.Generic.Dictionary<string, string> sk2BodyMap = new System.Collections.Generic.Dictionary<string, string>();

        string SkasaPhase2Body(string id)
        {
            if (sim == null || id == null || id.Length < 4 || id[0] != 's' || id[1] != 'k' || !sim.DragonPhaseTwo || sim.BakalDragon != DragonRules.Skasa
                || id.StartsWith("sk2x", System.StringComparison.Ordinal))
            {
                return id;
            }

            // Change_Phase is already split at its frame 4 (sk2_change)
            if (id == "sk2_change")
            {
                return id;
            }

            string to;

            if (!sk2BodyMap.TryGetValue(id, out to))
            {
                string x = "sk2x_" + id; // once per id
                to = fx.ContainsKey(x) ? x : id;

                if (fx.Count > 0)
                {
                    sk2BodyMap[id] = to; // after the manifests are in
                }
            }

            return to;
        }
    }
}
