using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 6 (Research/bakal-dragons-restore-20261209/R6-HISMAR-PHASE2.md), client side of
    //  RaidSimulation.HismarPhase2.cs: 광룡 히스마 PhaseShiftRoarCenter / PhaseShiftReady / PhaseShift, RoarFront (Ready .. Finish), Groggy and
    //  the objects safeplacedropstone / roar blasts (ring / straight / curve generators) / blastpit. Art: Tools/ImportHismarPhase2.py ->
    //  Resources/BakalDragons/hismarphase2.json (bodies hm2_*, 2p copies hm2x_<id>, effects hm2_*). The phase-2 body image (hismar_2p.img) is
    //  RaidDemoApp.HismarPhase2Body: DrawEffect swaps a Hismar body clip <id> for hm2x_<id> once the sim says the body changed (PhaseShift
    //  frame 30). The floor 100007458 is BakalPresenter.DragonBossMapKey (FloorKeys.HismarPhaseWide). Hidden players (pit) are left out of the
    //  actor band (RaidDemoApp.cs, SET VISIBILITY 0). Reads only fields DawnRaidTransport copies (Dragon*, DragonVar, EldirObjects, Boss).
    //  No LINQ / no allocation in the draw paths.
    //  Not drawn this round (labelled): the boss acts' SUB ANI / CREATE ANIMATION layers (FlyRushRoar_00, Drop, WideExplosionDown,
    //  RoarFrontCoverSecond_00, SceneChange_Stone), NOTICE texts / Juvenil dialogue / cinema scope, the blast's random facing (drawn facing right),
    //  the pit's StartDustFront_15 at a hide.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class BakalPresenter
        {
            bool Hm2Here => A.sim != null && A.sim.InDragonBossRoom && A.ViewedRoom == RaidSimulation.BossRoom && A.sim.BakalDragon == DragonRules.Hismar;

            // ================= body (first in DrawHismarBody; true = drawn) =================
            bool DrawHismarPhase2Body(int a, Vector2 p, int f, float t, Color tint)
            {
                string id = null;
                bool loop = false;
                float at = A.DragonSubAge;
                int sub = A.sim.DragonSub;

                if (a == RaidSimulation.DragonActPhaseShift)
                {
                    id = sub == HismarP2Rules.SubRc ? "hm2_psrc" : sub == HismarP2Rules.SubReady ? "hm2_psready" : "hm2_ps";
                }
                else if (a == RaidSimulation.DragonActHismarRoarFront)
                {
                    switch (sub)
                    {
                        case HismarP2Rules.RfReady: id = "hm2_rf_ready"; break;
                        case HismarP2Rules.RfMove: id = "hm2_rf_move"; break;
                        case HismarP2Rules.RfLanding: id = "hm2_rf_land"; break;
                        case HismarP2Rules.RfStart: id = "hm2_rf_start"; break;
                        case HismarP2Rules.RfLoop: id = "hm2_rf_loop"; loop = true; break;
                        case HismarP2Rules.RfEnd: id = "hm2_rf_end"; break;
                        case HismarP2Rules.RfEndBack: id = "hm2_rf_back"; break;
                        default: id = "hm2_rf_finish"; break;
                    }
                }
                else if (a == RaidSimulation.DragonActHismarGroggy)
                {
                    id = "hm_neutralize"; // groggy.act BASE Groggy.ani = the neutralize clip (2p through HismarPhase2Body)
                    loop = true;
                    at = t;
                }

                if (id == null)
                {
                    return false;
                }

                float z = A.sim.HismarP2BossZ;
                A.DrawEffect(id, at, z > 0f ? A.ScreenAt(A.sim.Boss.Position, z) : p, A.NfK(id), f, tint, loop);
                return true;
            }

            Vector2 Hm2Map(float x, float y) => A.ScreenPoint(DragonRules.World(A.sim.CurrentDragonGeo, x, y));

            // stones that landed (the sim removes them on the landing tick): their landing art (Stone_00 / StoneSafe_00) from the last positions seen
            readonly int[] hm2StoneId = new int[8], hm2StoneLand = new int[8], hm2StoneSafe = new int[8];
            readonly Vector2[] hm2StoneAt = new Vector2[8];
            int hm2StoneSeenTick = -1;

            void Hm2TrackStones()
            {
                int now = A.sim.TickIndex;

                if (now == hm2StoneSeenTick)
                {
                    return;
                }

                hm2StoneSeenTick = now;
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.HismarRfStone)
                    {
                        continue;
                    }

                    int slot = -1, free = -1, oldest = 0;

                    for (int s = 0; s < hm2StoneId.Length; s++)
                    {
                        if (hm2StoneId[s] == o.Id + 1)
                        {
                            slot = s;
                        }
                        else if (free < 0 && (hm2StoneId[s] == 0 || now - hm2StoneLand[s] > 120))
                        {
                            free = s;
                        }

                        if (hm2StoneLand[s] < hm2StoneLand[oldest])
                        {
                            oldest = s;
                        }
                    }

                    if (slot < 0)
                    {
                        slot = free >= 0 ? free : oldest;
                    }

                    hm2StoneId[slot] = o.Id + 1;
                    hm2StoneAt[slot] = o.Position;
                    hm2StoneSafe[slot] = o.Variant;
                    hm2StoneLand[slot] = o.SpawnTick + HismarRcRules.StoneKillTicks[0];
                }
            }

            // ================= under the actors: blast warnings / BOTTOM layers, pits =================
            void DrawHismarPhase2Ground(int f)
            {
                if (!Hm2Here)
                {
                    return;
                }

                var g = A.sim.CurrentDragonGeo;
                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (o.Kind == NabelObjectiveKind.HismarRfPit)
                    {
                        float st = (now - o.StateStartTick) / 60f;
                        string id = o.State == HismarP2Rules.PitStart ? "hm2_pit_s" : o.State == HismarP2Rules.PitStuck ? "hm2_pit_k" : o.State == HismarP2Rules.PitSafe ? "hm2_pit_l" : "hm2_pit_e";
                        A.NfDraw(id, st, A.ScreenPoint(o.Position), 1, 1, o.State == HismarP2Rules.PitStuck || o.State == HismarP2Rules.PitSafe);
                    }
                    else if (o.Kind == NabelObjectiveKind.HismarRfGen)
                    {
                        int n = HismarP2Rules.PointCount(o);

                        for (int k = 0; k < n; k++)
                        {
                            float age = (now - o.SpawnTick - HismarP2Rules.PointTicks(o, k)) / 60f;

                            if (age < 0f || age >= HismarP2Rules.BlastWarnMs / 1000f + .1f)
                            {
                                continue;
                            }

                            float x, y;

                            if (!A.sim.HismarRfPointMade(o, k, g, out x, out y))
                            {
                                continue;
                            }

                            var c = Hm2Map(x, y);
                            // SoundBlast frame 0: SIMPLE WARNING 170 TIME 850 POST 100 ALPHA 70; RoarSoundBlast_00 (BOTTOM)
                            A.DrawSimpleWarningCircle(c, 170f, age, HismarP2Rules.BlastWarnMs / 1000f, .1f, 0);

                            if (age < HismarP2Rules.BlastWarnMs / 1000f)
                            {
                                A.NfDraw("hm2_sblast", age, c, 1, 1, false);
                            }
                        }
                    }
                }
            }

            // ================= over the actors: falling stones, landings, stone blasts, pit end front =================
            void DrawHismarPhase2Over()
            {
                if (!Hm2Here)
                {
                    return;
                }

                Hm2TrackStones();
                var g = A.sim.CurrentDragonGeo;
                var list = A.sim.EldirObjects;
                float now = A.PresentationVisualTick;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    switch (o.Kind)
                    {
                        case NabelObjectiveKind.HismarRfStone:
                            {
                                // DropStone_5.ani INTERPOLATION z 600 -> 20 (the round-22 kill stone A curve)
                                int fall = Mathf.Max(0, (int)(now - o.SpawnTick));
                                A.NfDraw("hm2_stone", fall / 60f, A.ScreenAt(o.Position, HismarRcRules.StoneZ(fall)), 1, 1, true);
                                break;
                            }
                        case NabelObjectiveKind.HismarRfGen:
                            {
                                int n = HismarP2Rules.PointCount(o);

                                for (int k = 0; k < n; k++)
                                {
                                    float age = (now - o.SpawnTick - HismarP2Rules.PointTicks(o, k)) / 60f - HismarP2Rules.BlastWarnMs / 1000f;

                                    if (age < 0f || age >= (HismarP2Rules.BlastLifeMs - HismarP2Rules.BlastWarnMs) / 1000f)
                                    {
                                        continue;
                                    }

                                    float x, y;

                                    if (A.sim.HismarRfPointMade(o, k, g, out x, out y))
                                    {
                                        A.NfDraw("hm2_blast", age, Hm2Map(x, y), 1, 1, false); // StoneBlast (RoarStoneBlast_00 stack)
                                    }
                                }

                                break;
                            }
                        case NabelObjectiveKind.HismarRfPit:
                            if (o.State == HismarP2Rules.PitEnd)
                            {
                                A.NfDraw("hm2_pit_ef", (now - o.StateStartTick) / 60f, A.ScreenPoint(o.Position), 1, 1, false); // SafeZoneEndFront_00
                            }

                            break;
                    }
                }

                for (int s = 0; s < hm2StoneId.Length; s++)
                {
                    if (hm2StoneId[s] == 0)
                    {
                        continue;
                    }

                    float age = (now - hm2StoneLand[s]) / 60f;

                    if (age < 0f || age > 1.2f)
                    {
                        continue;
                    }

                    A.NfDraw(hm2StoneSafe[s] == 1 ? "hm2_stone_safe" : "hm2_stone_x", age, A.ScreenPoint(hm2StoneAt[s]), 1, 1, false);
                }
            }
        }

        // ================= the phase-2 body image: Hismar body clip <id> -> hm2x_<id> (hismar_2p.img) =================
        readonly System.Collections.Generic.Dictionary<string, string> hm2BodyMap = new System.Collections.Generic.Dictionary<string, string>();

        string HismarPhase2Body(string id)
        {
            if (sim == null || id == null || id.Length < 4 || id[0] != 'h' || !sim.HismarBody2 || id.StartsWith("hm2", System.StringComparison.Ordinal))
            {
                return id;
            }

            string to;

            if (!hm2BodyMap.TryGetValue(id, out to))
            {
                string x = "hm2x_" + id; // once per id
                to = fx.ContainsKey(x) ? x : id;

                if (fx.Count > 0)
                {
                    hm2BodyMap[id] = to; // after the manifests are in
                }
            }

            return to;
        }
    }
}
