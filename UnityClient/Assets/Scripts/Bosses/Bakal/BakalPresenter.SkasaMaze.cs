using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 7 (Research/bakal-dragons-restore-20261209/R7-SKASA-MAZE.md), client side of
    //  RaidSimulation.SkasaMaze.cs: 냉룡 스카사 phase-2 ATTACK 10 2PhaseMain (the ice maze over 100007439 / 100007440 / 100007441).
    //  Art: Tools/ImportSkasaMaze.py -> Resources/BakalDragons/skasamaze.json (bodies skm_* from skasa_p2.img, effects skm_*). Backdrops of the
    //  side maps: BakalRaidMaps/100007439_wide / 100007441_wide (ComposeBakalRoute compose, FloorKeys.SkasaMazeWide). The viewed map is the map
    //  of the local player's room (RaidSimulation.SkasaMapOfRoom: room 4 = the boss's map, 6..8 = the others); the boss is drawn only in its own
    //  map. Reads only fields DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Events, Boss). No LINQ / no allocation in the draws.
    //  Not drawn (labelled in the report): the walls' IceWallBig_BottomGlow / IceWallBig_00 / _12 animation objects, the dive's WaveBig_00 /
    //  Attack12_00, the breath's FLASH SCREEN, MOMENT MESSAGE <7::Skasa_damage_bonus>.
    public sealed partial class RaidDemoApp
    {
        // the geometry of the map the local player looks at (camera clamp / backdrop); the boss's map otherwise
        DragonGeo ViewDragonGeo
        {
            get
            {
                if (sim != null && sim.SkasaRoomActive)
                {
                    int x = sim.SkasaMapOfRoom(ViewedRoom);

                    if (x >= 0)
                    {
                        return SkasaMazeRules.MapGeo(x);
                    }
                }

                if (sim != null && sim.SpzRoomActive && RaidSimulation.SpzSideRoom(ViewedRoom))
                {
                    return SpzMainRules.MapGeo(RaidSimulation.SpzMapOfRoom(ViewedRoom)); // 2026-12-09 restore round 8 (BakalPresenter.SpirazziMain.cs)
                }

                return sim.CurrentDragonGeo;
            }
        }

        int ViewSkasaMap => sim != null && sim.SkasaRoomActive ? sim.SkasaMapOfRoom(ViewedRoom) : -1;

        internal sealed partial class BakalPresenter
        {
            bool SkzHere => A.sim != null && A.sim.SkasaRoomActive;

            // the boss is in another map than the viewed one
            bool SkasaMazeBossHidden() => SkzHere && A.ViewedRoom != RaidSimulation.BossRoom;

            // backdrop of the viewed side map (null = not one)
            string SkasaMazeMapKey()
            {
                int x = A.ViewSkasaMap;
                return x == 0 ? FloorKeys.SkasaMazeWide[0] : x == 2 ? FloorKeys.SkasaMazeWide[1] : null;
            }

            // ================= body (Skasa chain in DrawDragon; true = drawn) =================
            bool DrawSkasaMazeBody(int a, Vector2 p, int f, float t, Color tint)
            {
                string id = null;
                bool loop = false;

                switch (a)
                {
                    case RaidSimulation.DragonActSkasaMazeDive: id = "skm_dive"; break;     // Attack_10_2PhaseMain_00_Dive/Attack12_Body
                    case RaidSimulation.DragonActSkasaMoveMap: id = "skm_move"; break;      // .._01_MoveMap/Attack13_Body
                    case RaidSimulation.DragonActSkasaCasting: id = "skm_cast"; loop = true; break; // .._02_Casting/Attack15Cast_Body (960 loop)
                    case RaidSimulation.DragonActSkasaMazeBreath: id = "skm_breath"; break; // .._03_Breath/Attack16_Body
                    case RaidSimulation.DragonActSkasaGroggy2: id = "sk_groggy"; loop = true; break; // groggy_2.act BASE Groggy.ani
                }

                if (id == null)
                {
                    return false;
                }

                A.DrawEffect(id, t, p, A.NfK(id), f, tint, loop);

                if (a == RaidSimulation.DragonActSkasaMazeBreath)
                {
                    // frames 1 / 9 / 17 / 25 / 33 (120 ms a frame): Breath_00 + Breath_15 animation objects at PARENT (0, 0)
                    for (int k = 0; k < 5; k++)
                    {
                        float at = t - (1 + 8 * k) * .12f;

                        if (at >= 0f && at < 1.2f)
                        {
                            A.NfDraw("skm_breath_a", at, p, 1, f, false);
                            A.NfDraw("skm_breath_b", at, p, 1, f, false);
                        }
                    }
                }
                else if (a == RaidSimulation.DragonActSkasaMoveMap && t < 2.98f)
                {
                    A.NfDraw("skm_move_fx", t, p, 1, f, false); // Attack13_00
                }

                return true;
            }

            // ================= under the actors: warnings, the wall smoke, the gates of the viewed map =================
            void DrawSkasaMazeGround()
            {
                if (!SkzHere)
                {
                    return;
                }

                int view = A.ViewSkasaMap;

                if (view >= 0)
                {
                    var g = SkasaMazeRules.MapGeo(view);

                    for (int side = 0; side < 2; side++)
                    {
                        int k = view * 2 + side;
                        string gate = A.sim.SkasaGateOpen(view, side) ? "bk_gate_gopen" : "bk_gate_gclose"; // the path gates (as Hismar's RoarCenter)
                        A.NfDraw(gate, A.PresentationVisualTick / 60f,
                            A.ScreenPoint(DragonRules.World(g, SkasaMazeRules.GateX[k], SkasaMazeRules.GateY[k])), 1, 1, true);
                    }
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

                    if (o.Kind == NabelObjectiveKind.SkasaMazeWall && o.State == SkasaMazeRules.WStart)
                    {
                        // custom 0 (Start) with SIMPLE WARNING 100 x 100 TIME 700 POST 100
                        A.DrawSimpleWarningCircle(A.ScreenPoint(o.Position), 100, st, .7f, .1f, 0);
                    }
                    else if (o.Kind == NabelObjectiveKind.SkasaMazeCreator && st < 1.5f)
                    {
                        A.NfDraw("skm_mark", st, A.ScreenPoint(o.Position), 1, o.Direction, false); // WarningMark_Bottom_00
                    }
                }

                var evs = A.sim.Events;

                for (int k = 0; k < evs.Count; k++)
                {
                    var ev = evs[k];

                    if (ev.Age < 2.2f && ev.RoomId == A.ViewedRoom && ev.Kind == "SkasaMazeWallSmoke")
                    {
                        A.NfDraw("skm_wall_smoke", ev.Age, A.ScreenPoint(ev.Position), 1, 1, false); // IceWallAttakSmoke_00
                    }
                }
            }

            // ================= over the actors: walls, blizzards, the side-room breath =================
            void DrawSkasaMazeOver()
            {
                if (!SkzHere)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.SkasaMazeKind(o.Kind))
                    {
                        continue;
                    }

                    float st = (now - o.StateStartTick) / 60f;
                    var p = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SkasaMazeWall:
                            {
                                string id = o.State == SkasaMazeRules.WStart ? "skm_wall_s"
                                    : o.State == SkasaMazeRules.WLoop ? "skm_wall_l"
                                    : o.State == SkasaMazeRules.WEnd ? "skm_wall_e"
                                    : o.State == SkasaMazeRules.WEnd2 ? "skm_wall_e2" : null; // Wait = empty

                                if (id != null)
                                {
                                    A.NfDraw(id, st, p, 1, 1, o.State == SkasaMazeRules.WLoop);
                                }

                                break;
                            }
                        case NabelObjectiveKind.SkasaMazeBlizzard:
                            {
                                string id = o.State == SkasaMazeRules.BWait ? "skm_bz_wait"
                                    : o.State == SkasaMazeRules.BReady ? "skm_bz_ready"
                                    : o.State == SkasaMazeRules.BBlizz ? "skm_bz" : "skm_bz_loop";
                                A.NfDraw(id, st, p, 1, o.Direction, o.State == SkasaMazeRules.BBlizz || o.State == SkasaMazeRules.BLoop);
                                break;
                            }
                        case NabelObjectiveKind.SkasaMazeFarBlizzard:
                            A.NfDraw("skm_bz_far", st, p, 1, o.Direction, true); // mazeblizzard_1 Blizzard_Loop
                            break;
                        case NabelObjectiveKind.SkasaMazeBreath:
                            {
                                int f = o.Direction;

                                // BreathSideRoom_00 every 920 ms (count < 5) at MAP z 150
                                for (int k = 0; k < 5; k++)
                                {
                                    float at = st - k * .92f;

                                    if (at >= 0f && at < 3.6f)
                                    {
                                        A.NfDraw("skm_side_breath", at, A.ScreenAt(o.Position, 150f), 1, f, false);
                                    }
                                }

                                // ON SET: windSet_00 at PARENT 0 / 600 / 1200 / 1800 / 2400 after 0 / 200 / 400 / 600 / 800 ms
                                for (int k = 0; k < 5; k++)
                                {
                                    float at = st - k * .2f;

                                    if (at >= 0f && at < 2.9f)
                                    {
                                        var w = o.Position + new Vector2(f * 600f * k / DragonRules.PxX, 0f);
                                        A.NfDraw("skm_wind", at, A.ScreenPoint(w), 1, f, false);
                                    }
                                }

                                break;
                            }
                    }
                }
            }

            // ================= HUD: TARGET CASTING <7::Skasa_breath>, NOTICEs, Sara's hint =================
            static readonly DgNotice SkzDiveNotice = new DgNotice { Dragon = 0, Frame = 2, At = 0f, Time = 2.0f, Fade = .5f, Speech = "죽음보다 더한 고통을 주마!" }; // 7::Skasa_MainNotice_2
            static readonly DgNotice SkzGroggyNotice = new DgNotice { Dragon = 0, Frame = 2, At = 0f, Time = 2.0f, Fade = .5f, Speech = "인간 따위가..감히!" }; // 7::Skasa_Groggy
            static readonly DgDialog SkzSaraHint = new DgDialog
            {
                Dragon = 0,
                Life = 5.5f,
                Title = "사라 웨인",
                Msg = "스카사가 저 멀리서 힘을 모으고 있어요!\n빨리 대피하세요!"
            }; // 8::Bakal_SaraSkasaHint3

            internal void DrawSkasaMazeHud()
            {
                if (!SkzHere || !A.inGame)
                {
                    return;
                }

                int a = A.sim.DragonAction;

                if (a == RaidSimulation.DragonActSkasaMazeDive)
                {
                    A.DrawDragonNotice(SkzDiveNotice, A.SkasaAge);
                }
                else if (a == RaidSimulation.DragonActSkasaGroggy2)
                {
                    A.DrawDragonNotice(SkzGroggyNotice, A.SkasaAge);
                    float g = Mathf.Clamp01(A.SkasaAge * 1000f / SkasaMazeRules.GroggyMs);
                    A.DrawSourceScreenGauge(3197, g, new Color32(255, 255, 255, 255), ""); // TARGET CASTING 5000 (no text)
                }

                int cast = A.sim.SkasaMazeCastStartTick;

                if (cast >= 0)
                {
                    float age = (A.PresentationVisualTick - cast) / 60f;
                    float frac = Mathf.Clamp01(age * 1000f / SkasaMazeRules.CastMs);

                    if (frac < 1f)
                    {
                        A.DrawSourceScreenGauge(3197, frac, new Color32(255, 255, 255, 255), "스카사가 힘을 모으는 중"); // 7::Skasa_breath
                    }

                    A.DrawDragonDialog(SkzSaraHint, age);
                }
            }
        }
    }
}
