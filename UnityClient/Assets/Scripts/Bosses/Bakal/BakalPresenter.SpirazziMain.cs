using ProjectDawn.View;
using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 8 (Research/bakal-dragons-restore-20261209/R8-SPIRAZZI-MAIN.md), client side of
    //  RaidSimulation.SpirazziMain.cs: 사룡 스피라찌 main pattern 11 PoisonFume over the eight neighbouring maps 100007447..455.
    //  Art: Tools/ImportSpirazziMain.py -> Resources/BakalDragons/spirazzimain.json (bodies spm_* / spm2_* (phase 2), zombies spz_*, effects
    //  spm_*). Backdrops of the side maps: BakalRaidMaps/1000074xx_wide (ComposeBakalRoute full canvas, FloorKeys.SpirazziSideWide). The viewed
    //  map is the map of the local player's room (RaidSimulation.SpzMapOfRoom: room 4 = the boss map, 20 + m = the others); the boss is drawn only
    //  in the boss map. Reads only fields DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Events, Boss, Players). No LINQ / no
    //  allocation in the draws.
    //  Not drawn (labelled in the report): the acts' CREATE ANIMATION layers (PoisonFume_*, Glider*, CrackEX, SpawnZombie / ZombieFrenzy layers),
    //  the CountUI background / dodge animations (the count is a plain label), the minimap icons, poison_lighter, the zombie down / last clips
    //  after removal, the bead mark, the frenzy aura, SHAKING, the pull.
    public sealed partial class RaidDemoApp
    {
        int ViewSpzMap => sim != null && sim.SpzRoomActive ? RaidSimulation.SpzMapOfRoom(ViewedRoom) : -1;

        // camera reset key: Skasa's maze map or Spirazzi's side map
        int ViewSideMap => ViewSkasaMap >= 0 ? ViewSkasaMap : ViewSpzMap >= 0 ? 16 + ViewSpzMap : -1;

        internal sealed partial class BakalPresenter
        {
            bool SpzHere => A.sim != null && A.sim.SpzRoomActive;

            // the viewed map is a side map (the boss stays in (1,2))
            bool SpzMainBossHidden() => SpzHere && RaidSimulation.SpzSideRoom(A.ViewedRoom);

            // backdrop of the viewed side map (null = the boss map)
            string SpzMainMapKey()
            {
                if (!SpzHere || !RaidSimulation.SpzSideRoom(A.ViewedRoom))
                {
                    return null;
                }

                return FloorKeys.SpirazziSideWide[RaidSimulation.SpzMapOfRoom(A.ViewedRoom)];
            }

            string SpzBodyId(string k) => (A.sim.DragonPhaseTwo ? "spm2_" : "spm_") + k;

            // ================= body (Spirazzi chain in DrawSpirazziBody; true = drawn) =================
            bool DrawSpzMainBody(int a, Vector2 p, int f, float t, Color tint)
            {
                string k = null;
                bool loop = false;

                switch (a)
                {
                    case RaidSimulation.DragonActSpzFume: k = "fume"; break;           // 00_Raid/poisonFume (5680)
                    case RaidSimulation.DragonActSpzSockStart: k = "sock_s"; break;    // poisonSoak_Start (840)
                    case RaidSimulation.DragonActSpzSockLoop: k = "sock_l"; loop = true; break; // poisonSoak_Loop (640 loop)
                    case RaidSimulation.DragonActSpzSockEnd: k = "sock_e"; break;      // poisonSoak_End (1180)
                    case RaidSimulation.DragonActSpzGlider: k = "glider"; break;       // Glider (6660)
                    case RaidSimulation.DragonActSpzSpawnZombie: k = "spawn"; break;   // SpawnZombie (4560)
                    case RaidSimulation.DragonActSpzFrenzy: k = "frenzy"; break;       // ZombieFrenzy (4680)
                }

                if (k == null)
                {
                    return false;
                }

                string id = SpzBodyId(k);
                A.DrawEffect(id, t, p, A.NfK(id), f, tint, loop);
                return true;
            }

            // ================= under the actors: gates, smokes, energy balls, zombie warnings =================
            void DrawSpzMainGround()
            {
                if (!SpzHere)
                {
                    return;
                }

                int view = A.ViewSpzMap;

                if (view >= 0)
                {
                    var g = SpzMainRules.MapGeo(view);

                    for (int side = 0; side < 4; side++)
                    {
                        if (!SpzMainRules.HasDoor(view, side))
                        {
                            continue;
                        }

                        // [BAKAL PATHGATE] GREEN / RED: the boss map follows GATE ENABLE (-1 -1), the side maps are open (PROJECT RULE)
                        string gate = A.sim.SpzDoorOpen(view, side) ? "bk_gate_gopen" : "bk_gate_gclose";
                        float gx = Mathf.Clamp(SpzMainRules.GateX[view][side], g.MinX, g.MaxX), gy = Mathf.Clamp(SpzMainRules.GateY[view][side], g.MinY, g.MaxY);
                        A.NfDraw(gate, A.PresentationVisualTick / 60f, A.ScreenPoint(DragonRules.World(g, gx, gy)), 1, 1, true);
                    }
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom || !RaidSimulation.SpzMainKind(o.Kind))
                    {
                        continue;
                    }

                    float st = (now - o.StateStartTick) / 60f, age = (now - o.SpawnTick) / 60f;
                    var p = A.ScreenPoint(o.Position);

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.SpzBeadSmoke:
                            // summonbeadsmoke Basic (SpawnSmoke_00, 420) -> Loop
                            A.NfDraw(age < .42f ? "spm_bsmoke_s" : "spm_bsmoke_l", age < .42f ? age : age - .42f, p, 1, 1, age >= .42f);
                            break;
                        case NabelObjectiveKind.SpzWarriorSmoke:
                            A.NfDraw(age < .42f ? "spm_wsmoke_s" : "spm_wsmoke_l", age < .42f ? age : age - .42f, p, 1, 1, age >= .42f);
                            break;
                        case NabelObjectiveKind.SpzBall:
                            {
                                string id = o.State == SpzMainRules.BsFly ? "spm_ball_s"
                                    : o.State == SpzMainRules.BsLoop ? "spm_ball_l"
                                    : o.State == SpzMainRules.BsSock ? "spm_ball_k" : "spm_ball_d";
                                A.NfDraw(id, st, p, 1, 1, o.State != SpzMainRules.BsFly); // the ball's TARGET CASTING 500 bar: not drawn
                                break;
                            }
                        case NabelObjectiveKind.SpzZombie:
                            if (o.State == SpzMainRules.ZsAttack && st < SpzMainRules.ZWarnMs / 1000f)
                            {
                                // SIMPLE WARNING box 120 x 50 TIME 1000 (at the zombie: the box's POS is 미확인)
                                A.DrawSimpleWarningBox(p, SpzMainRules.ZWarnW, SpzMainRules.ZWarnD * A.MapFitY, st, SpzMainRules.ZWarnMs / 1000f, 0f, 0);
                            }

                            break;
                    }
                }
            }

            // ================= over the ground: the zombies of the viewed map =================
            static readonly string[] SpzZombieName = { "spz_bead_", "spz_dagger_", "spz_stick_" };
            readonly System.Collections.Generic.Dictionary<int, Vector2> spzLastAt = new System.Collections.Generic.Dictionary<int, Vector2>();
            readonly System.Collections.Generic.Dictionary<int, float> spzMoveUntil = new System.Collections.Generic.Dictionary<int, float>();
            readonly System.Collections.Generic.Dictionary<string, string> spzIds = new System.Collections.Generic.Dictionary<string, string>();

            string SpzZombieClip(int kind, string clip)
            {
                string key = kind + clip, id;

                if (!spzIds.TryGetValue(key, out id))
                {
                    id = SpzZombieName[Mathf.Clamp(kind, 0, 2)] + clip;
                    spzIds[key] = id;
                }

                return id;
            }

            void DrawSpzMainOver()
            {
                if (!SpzHere)
                {
                    return;
                }

                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick, clock = now / 60f;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.SpzZombie || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    float st = (now - o.StateStartTick) / 60f;
                    var p = A.ScreenPoint(o.Position);
                    int kind = o.Variant;
                    string clip;
                    bool loop = false;
                    float at = st;

                    switch (o.State)
                    {
                        case SpzMainRules.ZsIncoming:
                            clip = "in";
                            break;
                        case SpzMainRules.ZsAttack:
                            clip = kind == SpzMainRules.ZBead && o.Required == 1 ? "a1" : "a0";
                            break;
                        case SpzMainRules.ZsLast:
                        case SpzMainRules.ZsConvert:
                            clip = "down"; // LastAction BASE ANI Down.ani
                            break;
                        default:
                            {
                                // Stay / Move by the confirmed position change
                                Vector2 last;
                                float until;

                                if (spzLastAt.TryGetValue(o.Id, out last) && (last - o.Position).sqrMagnitude > 1e-6f)
                                {
                                    spzMoveUntil[o.Id] = clock + .15f;
                                }

                                spzLastAt[o.Id] = o.Position;
                                bool moving = spzMoveUntil.TryGetValue(o.Id, out until) && clock < until;
                                clip = moving ? "move" : "stay";
                                loop = true;
                                at = clock;
                                break;
                            }
                    }

                    A.OriginalWorld("world_actor_shadow", p, .9f, 0, Color.white);
                    A.NfDraw(SpzZombieClip(kind, clip), at, p, 1, o.Direction, loop);
                }
            }

            // ================= HUD: TARGET CASTING <7::Sparazzi_Raid_Main_Pattern>, the remaining count, NOTICEs, Rosa's hints =================
            // notice.ani (MonsterCutscene #4, TIME 2000, FADE OUT 700) as round 4's shift notice; strings 7.txt / 8.txt (Research/ui-layer-20261206)
            static readonly DgNotice SpzFumeNotice = new DgNotice { Dragon = 2, Frame = 4, At = 0f, Time = 2.0f, Fade = .7f, Speech = "가거라.. 저들의 생명을 앗아오거라!" }; // 7::Sparazzi_Raid_PoisonFume
            static readonly DgNotice SpzSockNotice = new DgNotice { Dragon = 2, Frame = 4, At = 0f, Time = 2.0f, Fade = .7f, Speech = "너희의 최후는 죽음일지니..." }; // 7::Sparazzi_Raid_Sock_1Phase
            static readonly DgNotice SpzGliderNotice0 = new DgNotice { Dragon = 2, Frame = 4, At = .24f, Time = 2.0f, Fade = .7f, Speech = "쓸데없는 발악을 하는군!" }; // 7::Sparazzi_Raid_Glider_0 (frame 2)
            static readonly DgNotice SpzGliderNotice1 = new DgNotice { Dragon = 2, Frame = 4, At = 3.84f, Time = 2.0f, Fade = .7f, Speech = "다 녹아내려라!" }; // 7::Sparazzi_Raid_Glider_1 (frame 25)
            static readonly DgDialog SpzRosaHint3 = new DgDialog
            {
                Dragon = 2,
                Life = 5.5f,
                Title = "로자 유르겐",
                Msg = "사룡이 망자들을 소환했어요.\n그들이 사룡을 지원하기 전에 막아야 해요!"
            }; // 8::Bakal_RosaSparazziHint3 (PoisonFume frame 0, LIFE TIME 5500)
            static readonly DgDialog SpzRosaHint = new DgDialog
            {
                Dragon = 2,
                Life = 5.5f,
                Title = "로자 유르겐",
                Msg = "엄청난 독기군요.. 무리하지 말고\n독기가 짙어지면 빠르게 탈출해야합니다."
            }; // 8::Bakal_RosaSparazziHint (Glider frame 54, once)
            static readonly DgDialog SpzRosaMeet = new DgDialog
            {
                Dragon = 2,
                Life = 5.5f,
                Title = "로자 유르겐",
                Msg = "사룡이 망자들을 일으켰군요. 안타깝지만...\n전황이 기울기 전에 그들을 막아야 합니다."
            }; // 8::Bakal_RosaMeetCombat (SpawnZombie, once)

            int spzCountValue = -1, spzBuffTextValue = -1;
            string spzCountText;

            string SpzCountText(int n)
            {
                if (n != spzCountValue)
                {
                    spzCountValue = n;
                    spzCountText = n.ToString();
                }

                return spzCountText;
            }

            string spzBuffText;

            string SpzBuffText(int buff)
            {
                if (buff != spzBuffTextValue)
                {
                    spzBuffTextValue = buff;
                    spzBuffText = SpzMainRules.BuffTimeS + "초간 파티 데미지 " + buff + "% 증가";
                }

                return spzBuffText;
            }

            internal void DrawSpzMainHud()
            {
                if (!SpzHere || !A.inGame)
                {
                    return;
                }

                int a = A.sim.DragonAction;
                float age = A.SkasaAge;

                if (a == RaidSimulation.DragonActSpzFume)
                {
                    A.DrawDragonNotice(SpzFumeNotice, age);
                    A.DrawDragonDialog(SpzRosaHint3, age);
                }
                else if (a == RaidSimulation.DragonActSpzGlider)
                {
                    A.DrawDragonNotice(SpzGliderNotice0, age - SpzGliderNotice0.At);
                    A.DrawDragonNotice(SpzGliderNotice1, age - SpzGliderNotice1.At);
                }
                else if (a == RaidSimulation.DragonActSpzSpawnZombie && A.sim.DragonVar[SpzMainRules.VSpawnMsg] != 0 && A.sim.DragonVar[SpzMainRules.VMains] == 0)
                {
                    A.DrawDragonDialog(SpzRosaMeet, age - 1.54f);
                }

                var evs = A.sim.Events;

                for (int k = 0; k < evs.Count; k++)
                {
                    var ev = evs[k];

                    if (ev.Kind == "SpzSockNotice")
                    {
                        A.DrawDragonNotice(SpzSockNotice, ev.Age); // T7 / T8 NOTICE <7::Sparazzi_Raid_Sock_1Phase>
                    }
                    else if (ev.Kind == "SpzRosaHint" && (int)ev.Value == 1)
                    {
                        A.DrawDragonDialog(SpzRosaHint, ev.Age);
                    }
                }

                int cast = A.sim.SpzCastStartTick;

                if (cast >= 0)
                {
                    // SCREEN GAUGE MonsterFace 2211 <7::Sparazzi_Raid_Main_Pattern> (독기 방출) COLOR 50 191 50, REVERSE GAUGE
                    float castMs = A.sim.Boss.Phase >= 2 ? SpzMainRules.Phase2Ms : SpzMainRules.Phase1Ms;
                    float frac = Mathf.Clamp01((A.PresentationVisualTick - cast) / 60f * 1000f / castMs);

                    if (frac < 1f)
                    {
                        A.DrawSourceScreenGauge(2211, 1f - frac, new Color32(50, 191, 50, 255), "독기 방출");
                        // NUMBERSET o:att_7_remain_summon at POS 401 460 (800 x 600 UI), FONT COLOR 255 248 172
                        var c = DnfUi(401, 460);
                        A.Label(new Rect(c.x - 60, c.y - 14, 120, 28), SpzCountText(A.sim.DragonVar[SpzMainRules.VRemain]), 20, new Color32(255, 248, 172, 255), true,
                            TextAnchor.MiddleCenter);
                    }
                }

                for (int k = 0; k < evs.Count; k++)
                {
                    var ev = evs[k];

                    if (ev.Kind == "SpzBeadBuff" && ev.Age < 2.5f)
                    {
                        // MOMENT MESSAGE <7::Sparazzi_Raid_Bead_buff> "%d초간 파티 데미지 %d% 증가" (att_7_buff_time 40, calc_buff)
                        var c = DnfUi(400, 120);
                        A.Label(new Rect(c.x - 200, c.y - 12, 400, 24), SpzBuffText((int)ev.Value), 16, new Color32(223, 255, 124, 255), true,
                            TextAnchor.MiddleCenter);
                    }
                }
            }
        }
    }
}
