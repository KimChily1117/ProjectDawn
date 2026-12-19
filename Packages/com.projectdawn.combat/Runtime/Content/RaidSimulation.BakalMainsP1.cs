#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL rebuild, stage 3: phase-1 main patterns MainPattern1..5 (attack 9 / 10 / 14 / 15 / 16) and their helpers
    //  SummonSoldier (11) / SummonSoulMaker (12) / Groggy (etc 13 / 14). Source: MAIN-PATTERNS-INVENTORY.md 1.3-1.7 and 3a; acts in
    //  dump/p1-actions-full.txt, objects in dump/p1-objects-full.txt. Ids: attack slot = 100 + slot, etc action = 1100 + etc index.
    //  Bodies = the acts' BASE ANIs (generated pose clips); the fail blasts are the ANIs' [ATTACK BOX]es (MP1_6 / MP3_4 / MP5_6 2000 x 2000 x
    //  1000 at frames 16-19 / 28-31, MP2_6 / MP4_4 body_15 6000^3 at frame 8) with bonus 350 and the acts' CHECK TIME 300 [ATTACKRECT] RESET.
    //  SOLO RULES (user 2026-11-30, alive party == 1, PROJECT RULES): MainPattern2 -> nobody is the champion: the solo player is sent out like
    //   the other players and does the outside role for the original 60 s (counter < 100 = success); MainPattern4 -> the carrier is never
    //   imprisoned: at 3 beads the carrier's count resets and collecting continues (the release step is skipped).
    //  Readings (marked): MP1_2_2 kills every remaining soldier at once and then every 3000 ms (FRAME SET loop of 1200 ms -> 3000 ms timer in
    //   the data); MP1_4 lasts one loop (1320 ms) after the souls fly off; the 109105649 flying soul is drawn only; SummonSoulMaker /
    //   SummonSoldier place their objects at frame 7 (MainPattern01Casting body, as CastMeteo); the user emblem / map emblem colour counter
    //   o:pattern3_emblem_color is taken mod 4 on repeat runs (미확인); the bead carrier's new carrier excludes the prisoner ("state 9").
    public partial class RaidSimulation
    {
        static short[] BmShorts(params short[] v) => v;
        static readonly short[] BmWhole = BmShorts(-1000, -1000, 0, 2000, 2000, 1000),
            BmHuge = BmShorts(
            -3000,
            -3000,
            -3000,
            6000,
            6000,
            6000);

        public static void AddBakalStage3Defs(System.Collections.Generic.List<BakalActDef> l)
        {
            BakalActDef A(int ph, int slot, int id, string name, string clip, string art, bool loop = false)
            {
                var d = new BakalActDef
                {
                    Phase = ph,
                    Slot = slot,
                    Cool = -1,
                    Id = id,
                    Name = name,
                    Clip = clip,
                    Art = art,
                    Face = false,
                    Uninterruptible = true,
                    Loop = loop
                };
                l.Add(d);
                return d;
            }

            // ---- phase 1 ----
            A(1, 9, 0, "Attack_MainPattern1_1", "bakal1/attack_mainpattern1_1/mainpattern01casting_body", "p1_mp1_1");
            A(1, 10, 0, "Attack_MainPattern2_1", "bakal1/attack_mainpattern2_1/mainpattern01casting_body", "p1_mp2_1");
            A(1, 11, 0, "Attack_SummonSoldier_1", "bakal1/attack_summonsoldier_1/mainpattern01casting_body", "p1_summonsoldier");
            A(1, 12, 0, "Attack_SummonSoulMaker_1", "bakal1/attack_summonsoulmaker_1/mainpattern01casting_body", "p1_summonsoulmaker");
            A(1, 14, 0, "Attack_MainPattern3_1", "bakal1/attack_mainpattern3_1/mainpattern01casting_body", "p1_mp3_1");
            A(1, 15, 0, "Attack_MainPattern4_1", "bakal1/attack_mainpattern4_1/mainpattern01casting_body", "p1_mp4_1");
            A(1, 16, 0, "Attack_MainPattern5_1", "bakal1/attack_mainpattern5_1/bakal5casting_body", "p1_mp5_1", true);
            var d = A(1, -1, 1103, "Attack_MainPattern1_2_1", "bakal1/attack_mainpattern1_2_1/attack_mainpattern1_2_1", "p1_mp1_21");
            d.NextId = 1128;
            d.NextAtMs = 3540;
            A(1, -1, 1128, "Attack_MainPattern1_2_2", "bakal1/attack_mainpattern1_2_2/attack_mainpattern1_2_2", "p1_mp1_22", true);
            d = A(1, -1, 1104, "Attack_MainPattern1_3", "bakal1/attack_mainpattern1_3/attack_mainpattern1_3", "p1_mp1_3");
            d.NextId = 1105;
            d.NextAtMs = 1280;
            A(1, -1, 1105, "Attack_MainPattern1_4", "bakal1/attack_mainpattern1_4/attack_mainpattern1_4", "p1_mp1_4", true);
            A(1, -1, 1106, "Attack_MainPattern1_5", "bakal1/attack_mainpattern1_5/attack_mainpattern1_5", "p1_mp1_5");
            d = A(1, -1, 1107, "Attack_MainPattern1_6", "bakal1/attack_mainpattern1_6/attack_mainpattern1_6", "p1_mp1_6");
            d.Bonus = 350;
            d.ResetMs = 300;
            d.BoxFrames = new[] { 16, 17, 18, 19 };
            d.Boxes = new[] { BmWhole, BmWhole, BmWhole, BmWhole };
            A(1, -1, 1108, "Attack_MainPattern2_2", "bakal1/attack_mainpattern2_2/attack_mainpattern2_2", "p1_mp2_2", true);
            A(1, -1, 1109, "Attack_MainPattern2_3", "bakal1/attack_mainpattern2_3/attack_mainpattern1_6", "p1_mp2_3");
            A(1, -1, 1110, "Attack_MainPattern2_4", "bakal1/attack_mainpattern2_4/mainpattern02_body", "p1_mp2_4");
            A(1, -1, 1111, "Attack_MainPattern2_5", "bakal1/attack_mainpattern2_5/mainpattern02_body", "p1_mp2_5");
            d = A(1, -1, 1112, "Attack_MainPattern2_6", "bakal1/attack_mainpattern2_6/body_15", "p1_mp2_6");
            d.Bonus = 350;
            d.ResetMs = 300;
            d.BoxFrames = new[] { 8 };
            d.Boxes = new[] { BmHuge };
            d = A(1, -1, 1113, "Etc_Groggy_1", "bakal1/etc_groggy_1/groggy_03", "p1_groggy1");
            d.NextId = 1114;
            d.NextAtMs = 740;
            A(1, -1, 1114, "Etc_Groggy_1_2", "bakal1/etc_groggy_1_2/groggy_03", "p1_groggy12", true);
            A(1, -1, 1117, "Attack_MainPattern3_2", "bakal1/attack_mainpattern3_2/mainpattern01casting_body", "p1_mp3_2");
            A(1, -1, 1118, "Attack_MainPattern3_3", "bakal1/attack_mainpattern3_3/attack_mainpattern1_2_1", "p1_mp3_3");
            d = A(1, -1, 1119, "Attack_MainPattern3_4", "bakal1/attack_mainpattern3_4/attack_mainpattern3_4", "p1_mp3_4");
            d.Bonus = 350;
            d.ResetMs = 300;
            d.BoxFrames = new[] { 28, 29, 30, 31 };
            d.Boxes = new[] { BmWhole, BmWhole, BmWhole, BmWhole };
            A(1, -1, 1120, "Attack_MainPattern4_2", "bakal1/attack_mainpattern4_2/attack_mainpattern1_2_1", "p1_mp4_2");
            A(1, -1, 1121, "Attack_MainPattern4_3", "bakal1/attack_mainpattern4_3/mainpattern02_body", "p1_mp4_3");
            d = A(1, -1, 1122, "Attack_MainPattern4_4", "bakal1/attack_mainpattern4_4/body_15", "p1_mp4_4");
            d.Bonus = 350;
            d.ResetMs = 300;
            d.BoxFrames = new[] { 8 };
            d.Boxes = new[] { BmHuge };
            A(1, -1, 1123, "Attack_MainPattern5_2", "bakal1/attack_mainpattern5_2/bakal5casting_body", "p1_mp5_2");
            A(1, -1, 1124, "Attack_MainPattern5_3", "bakal1/attack_mainpattern5_3/bakal5casting_body", "p1_mp5_3");
            A(1, -1, 1125, "Attack_MainPattern5_4", "bakal1/attack_mainpattern5_4/mainpattern01casting_body", "p1_mp5_4");
            A(1, -1, 1126, "Attack_MainPattern5_5", "bakal1/attack_mainpattern5_5/attack_mainpattern1_5", "p1_mp5_5");
            d = A(1, -1, 1127, "Attack_MainPattern5_6", "bakal1/attack_mainpattern5_6/attack_mainpattern1_6", "p1_mp5_6");
            d.Bonus = 350;
            d.ResetMs = 300;
            d.BoxFrames = new[] { 16, 17, 18, 19 };
            d.Boxes = new[] { BmWhole, BmWhole, BmWhole, BmWhole };
            AddBakalStage3DefsP2(l);
        }
        const int BmS0 = BakalMainRules2.BmS0, BmC0 = BakalMainRules2.BmC0;

        // the centre dummy 109105712 = the room origin (map_center 670 / 310)
        void BmMoveToCentre(BakalActDef d, float ms, float cms)
        {
            int a = MonsterPoseClips.MsBeforeFrame(d.Handle, 1), b = MonsterPoseClips.MsBeforeFrame(d.Handle, 16);
            BkMove(Vector2.zero, BakalAiVar[BakalAiRules.VBossZ], ms + Math.Max(0, a - cms), ms + Math.Max(1, b - cms), 0);
        }

        void BmBuffRoom()
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Hp > 0 && !p.Departed && p.RoomId == BossRoomId)
                {
                    BmFinalDamage(p, BakalMainRules2.BuffMs);
                }
            }
        }

        bool BmChainIdle(int id)
        {
            EndBakalAct();
            BakalChain(id);
            return true;
        }

        bool BakalMainScriptP1(BakalActDef d, float ms, float prev, float cms, float cprev)
        {
            switch (d.Id)
            {
                // ---------------- MainPattern1 (souls) ----------------
                case 109:
                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmSet(BakalMainRules2.MeteoCount, 0);
                    }
                    if (BmF(d, 7, cms))
                    {
                        BmPullAll(false);
                        int n = BmRandomSideRooms(3, bmRooms);

                        for (int i = 0; i < n; i++)
                        {
                            var q = BmDummyPx(bmRooms[i]);
                            BakalObjSpawn(BakalMainRules3.SoldierMaker, bmRooms[i], q.x, q.y, 0, 1, 1);
                        }

                        for (int r = 0; r < 9; r++)
                        {
                            if (r != BossRoomId)
                            {
                                var q = BmDummyPx(r);
                                BakalObjSpawn(BakalMainRules3.ShowerWide, r, q.x, q.y, 0, 1);
                            }
                        }

                        BmMarks(2, 60000, 10000, false);
                    }
                    if (BmF(d, 10, cms))
                    {
                        BmDialog(49);
                    }

                    if (BmF(d, 11, cms))
                    {
                        BmSet(BakalMainRules2.MeteoCount, Bm(BakalMainRules2.MeteoCount) + 1);
                        BmSet(BmC0, 1);
                        BmSet(BmS0, 18);
                        BmSet(BakalMainRules2.MeteoTimer, TickIndex);
                        BmCast(60000, 1);
                        BmNum(BakalMainRules2.NumSouls, 18);
                        BmNotice(2);
                        BmPathGate(BakalMainRules2.PgGreen);
                    } // proc B1 (T1 ON at MP1_1 f11): PATHGATE GREEN MAP MODE (bakal_action_proc.act.txt 561)
                    break;
                case 1103:
                    if (BmF(d, 0, cms))
                    {
                        BmMoveToCentre(d, ms, cms);
                        BmSet(BmC0, 0);
                        BmPathGate(BakalMainRules2.PgYellow);
                    } // MP1_2_1 ON SET ACTION: YELLOW (p1-actions-full.txt 1215)
                    if (BmF(d, 24, cms))
                    {
                        BmPullAll(false); // 2026-12-10 fix: original moves other-map players at frame 24 (p1-actions-full.txt attack_mainpattern1_2_1 MOVE MAP behavior); frame 17 was only the pre-move animation
                    }

                    if (BmF(d, 24, cms))
                    {
                        BmPgStrip(); // f24 REMOVE APPENDAGE on every player (p1-actions-full.txt 1169)
                    }

                    break;
                case 1128:
                    { // forced Last every 3000 ms; no soldier left -> the souls lock -> MP1_3
                        if (BmF(d, 0, cms))
                        {
                            BmSet(BmC0 + 1, TickIndex);
                        }

                        if (TickIndex >= Bm(BmC0 + 1))
                        {
                            BmSet(BmC0 + 1, TickIndex + BakalMsTicks(3000));

                            for (int i = 0; i < BakalObjRules.Cap; i++)
                            {
                                int b = i * BakalObjRules.Stride;

                                if (BakalObj[b] == BakalMainRules3.Soldier && BakalObj[b + BakalObjRules.OAct] != 9)
                                {
                                    BakalObjAct(b, 9);
                                }
                            }
                        }

                        if (BmCountKind(BakalMainRules3.Soldier) == 0 && ms >= 500)
                        {
                            for (int i = 0; i < BakalObjRules.Cap; i++)
                            {
                                int b = i * BakalObjRules.Stride;

                                if (BakalObj[b] == BakalMainRules3.Soul && BakalObj[b + BakalObjRules.OAct] <= 1)
                                {
                                    var p = BkPlayer(BakalObj[b + BakalObjRules.OOwner]);

                                    if (p != null)
                                    {
                                        BmPCastEnd(p);
                                    }

                                    BakalObjAct(b, 2);
                                }
                            }

                            return BmChainIdle(1104);
                        }

                        break;
                    }
                case 1105:
                    if (BmF(d, 0, cms))
                    {
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] == BakalMainRules3.Soul && BakalObj[b + BakalObjRules.OAct] != 3)
                            {
                                if (BakalObj[b + BakalObjRules.ORoom] == BossRoomId)
                                {
                                    BakalObjSpawn(
                                        BakalMainRules3.FlyingSoul,
                                        BossRoomId,
                                        BkPx(b, BakalObjRules.OX),
                                        BkPx(b, BakalObjRules.OY),
                                        0,
                                        1);
                                }

                                BakalObjAct(b, 4);
                            }
                        }
                    }
                    if (ms >= 1320 && BmCountKind(BakalMainRules3.Soul) == 0)
                    {
                        return BmChainIdle(Bm(BmS0) <= 0 ? 1106 : 1107);
                    }

                    break;
                case 1106:
                case 1126:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(d.Id == 1106 ? 3 : 18);
                        BmResult(1);
                    }
                    if (BmF(d, 9, cms))
                    {
                        BmBuffRoom();
                    }

                    if (BmF(d, 22, cms))
                    {
                        BmEnd();
                    }

                    break;
                case 1107:
                case 1127:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(d.Id == 1107 ? 4 : 19);
                        BmResult(2);
                    }
                    if (BmF(d, 19, cms))
                    {
                        BmEnd();
                    }

                    break;
                // ---------------- MainPattern2 (colosseum duel) ----------------
                case 110:
                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BakalObjSpawn(BakalMainRules3.SwordSelect, BossRoomId, 0, 0, 0, 1);
                        BmSet(BakalMainRules2.Target, -1);
                    }
                    if (BmF(d, 7, cms))
                    {
                        BmPullAll(false);
                    }

                    if (BmF(d, 10, cms))
                    {
                        BmDialog(50);
                    }

                    if (!d.Loop && cms >= MonsterPoseClips.TotalMs(d.Handle))
                    {
                        return BmChainIdle(1108);
                    }

                    break;
                case 1108:
                    if (BmCountKind(BakalMainRules3.SwordSelect) == 0 && ms >= 400)
                    {
                        return BmChainIdle(1109);
                    }

                    break;
                case 1109:
                    if (BmF(d, 0, cms))
                    {
                        BmPathGate(BakalMainRules2.PgRed); // MP2_3 ON SET ACTION: RED MAP MODE (p1-actions-full.txt 1931)
                    }

                    if (BmF(d, 5, cms))
                    {
                        bool solo = BakalSoloRule;
                        int tid = solo ? -1 : Bm(BakalMainRules2.Target);
                        BmSet(BakalMainRules2.Target, tid);
                        BmCloseSideDoors(false);

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Departed)
                            {
                                continue;
                            }

                            if (p.Id == tid)
                            {
                                BmFinalDamage(p, 60000);
                                Emit("BakalMoment", p.Position, 135, p.Id);
                                continue;
                            }

                            int c = (int)(NextRandom() % 4u);
                            int room = c == 0 ? 0 : c == 1 ? 2 : c == 2 ? 6 : 8;
                            BmMoveMap(p, room, BkLr(0, 100) - 50, 60 + BkLr(0, 50) - 25, 2000);
                        }

                        BakalObjSpawn(BakalMainRules3.Colosseum1, BossRoomId, 0, 0, 0, 1);

                        for (int r = 0; r < 9; r++)
                        {
                            if (r != BossRoomId)
                            {
                                var q = BmDummyPx(r);
                                BakalObjSpawn(BakalMainRules3.ShowerWide, r, q.x, q.y, 0, 1);
                            }
                        }

                        BmSet(BmS0, 0);
                        BmSet(BakalMainRules2.SummonTimer, TickIndex);
                        BmSet(BakalMainRules2.IncTimer, TickIndex);
                        BmCast(60000, 5);
                        BmNum(BakalMainRules2.NumCounter, 0);
                        BmNotice(6);
                        BmSet(BmC0, 2);
                    }
                    if (BmF(d, 8, cms))
                    {
                        BmSet(BmC0 + 3, TickIndex);
                        BmSet(BmC0 + 4, TickIndex + BakalMsTicks(3500));
                    } // T26 on, T27 (dialog after 3.5 s)
                    if (cms >= 2850)
                    {
                        EndBakalAct();
                        BeginBakalAct(BakalAiRules.SlotDef(1, 11), BakalTarget());
                        return true;
                    }
                    break;
                case 111:
                    if (BmF(d, 7, cms))
                    {
                        int n = BmRandomSideRooms(3, bmRooms);

                        for (int i = 0; i < n; i++)
                        {
                            var q = BmDummyPx(bmRooms[i]);
                            BakalObjSpawn(BakalMainRules3.SoldierMaker, bmRooms[i], q.x, q.y, 0, 1, 2);
                        }
                    }
                    break;
                case 112:
                    if (BmF(d, 7, cms))
                    {
                        int n = BmRandomSideRooms(2, bmRooms);

                        for (int i = 0; i < n; i++)
                        {
                            var q = BmDummyPx(bmRooms[i]);
                            BakalObjSpawn(BakalMainRules3.SoulMaker, bmRooms[i], q.x, q.y, 0, 1);
                        }
                    }
                    break;
                case 1110:
                    if (BmF(d, 1, cms))
                    {
                        BmPullAll(false); // 2026-12-10 fix: original MP2_4 MOVE MAP at frame 1 (was frame 0)
                    }

                    if (BmF(d, 0, cms))
                    {
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmPgStrip(); // MP2_4 ON SET ACTION YELLOW, f0 REMOVE APPENDAGE (p1-actions-full.txt 2260 / 2229)
                        BmCloseSideDoors(true);
                        BmKillKinds(BakalMainRules3.Soldier, BakalMainRules3.Colosseum1);

                        for (int k = 0; k < 4; k++)
                        {
                            BmSet(BakalMainRules2.PCastLen + k, 0);
                        }

                        BmSet(BmC0 + 3, 0);
                        BmSet(BmC0 + 4, 0);
                    }
                    if (BmF(d, 4, cms))
                    {
                        return BmChainIdle(Bm(BmS0) < 100 ? 1111 : 1112);
                    }

                    break;
                case 1111:
                case 1121:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(d.Id == 1111 ? 7 : 14);
                        BmResult(1);
                    }
                    if (cms >= 2440)
                    {
                        BmGroggy();
                        return true;
                    }
                    break;
                case 1112:
                case 1122:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(d.Id == 1112 ? 8 : 15);
                        BmResult(2);

                        if (d.Id == 1112)
                        {
                            BmFinalDamageOff(BkPlayer(Bm(BakalMainRules2.Target)));
                        }
                    }
                    if (BmF(d, 9, cms))
                    {
                        BmEnd();
                    }

                    break;
                // ---------------- MainPattern3 (emblem colours) ----------------
                case 114:
                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmSet(BmC0 + 1, 1);
                        BmSet(BmC0 + 2, TickIndex);
                    } // T18 ON
                    if (BmF(d, 7, cms))
                    {
                        BmPullAll(false);
                        BmPortal(0, 100, 300, 8, 1200, 300);
                        BmPortal(8, 1200, 300, 0, 100, 300);
                        BmPortal(6, 100, 300, 2, 1200, 300);
                        BmPortal(2, 1200, 300, 6, 100, 300);
                        int n = BmRandomSideRooms(4, bmRooms);
                        int c0 = Bm(BakalMainRules2.Color1);

                        for (int i = 0; i < n; i++)
                        {
                            BakalObjSpawn(BakalMainRules3.MapEmblem, bmRooms[i], 0, 0, 50, 1, ((c0 + i) % 4 + 4) % 4);
                        }

                        BmSet(
                            BakalMainRules2.Color1,
                            c0 + 3); // 'o:pattern3_emblem_color' counts up and is never reset (next run starts at c0 + 3)
                        BmMarks(2, 60000, 7000, false);
                        BmSet(BmC0, 3);
                        BmCast(30000, 9);
                        BmNotice(10);
                        BmSet(BmC0 + 5, TickIndex + BakalMsTicks(10000));
                    } // B5: T4 at pattern3_time + 10000
                    if (BmF(d, 10, cms))
                    {
                        BmDialog(51);
                    }

                    break;
                case 1117:
                    if (BmF(d, 7, cms))
                    {
                        int[] perm = { 0, 1, 2, 3 };

                        for (int i = 3; i > 0; i--)
                        {
                            int j = (int)(NextRandom() % (uint)(i + 1));
                            int t = perm[i];
                            perm[i] = perm[j];
                            perm[j] = t;
                        }

                        for (int i = 0; i < Players.Count && i < 4; i++)
                        {
                            var p = Players[i];

                            if (p.Departed)
                            {
                                continue;
                            }

                            int s = BakalObjSpawn(BakalMainRules3.UserEmblem, p.RoomId, 0, 0, 0, 1, perm[i]);

                            if (s >= 0)
                            {
                                BakalObj[s * BakalObjRules.Stride + BakalObjRules.OOwner] = p.Id;
                                BkObjSetPx(s * BakalObjRules.Stride, BakalPx(p.Position));
                            }

                            BmSet(BakalMainRules2.PEmblem + i, perm[i] + 1);
                        }

                        BmMarks(2, 60000, 7000, true);
                        BmPathGate(BakalMainRules2.PgGreen);
                    } // MP3_2 f7: GREEN MAP MODE (p1-actions-full.txt 3024)
                    break;
                case 1118:
                    if (BmF(d, 0, cms))
                    {
                        BmMoveToCentre(d, ms, cms);
                        BmSet(BmC0 + 1, 0);
                        BmSet(BmC0 + 6, 1);
                    } // T18 OFF, pattern3_state 1
                    // 2026-12-10 fix: the frame-17 pull is gone -- original MP3_3 frame 17 = behavior 5 (move animation only), the MOVE MAP is
                    //  behavior 6 at frame 24. Pulling at 17 put everyone in Bakal's room before the frame-20 emblem check, so no emblem could match.
                    if (BmF(d, 20, cms))
                    {
                        BmSet(BmC0 + 6, 2);
                        BmEmblemCheckP1();
                    }
                    if (BmF(d, 24, cms))
                    {
                        BmPullAll(false);
                    }

                    if (BmF(d, 27, cms))
                    {
                        BmPortalsEnd();
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmPgStrip();
                    } // MP3_3 f27: YELLOW + REMOVE APPENDAGE (p1-actions-full.txt 3080 / 3093)
                    if (BmF(d, 32, cms))
                    {
                        return BmChainIdle(1119);
                    }

                    break;
                case 1119:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(11);
                        BmPortalsEnd();
                    }
                    if (BmF(d, 28, cms))
                    {
                        int prot = 0, alive = 0;

                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] != BakalMainRules3.EmblemBarrier)
                            {
                                continue;
                            }

                            var p = BkPlayer(BakalObj[b + BakalObjRules.OOwner]);

                            if (p != null && p.Hp > 0)
                            {
                                BmFinalDamage(p, 60000);
                                prot++;
                            }

                            BakalObjAct(b, 1);
                        }

                        for (int i = 0; i < Players.Count; i++)
                        {
                            if (Players[i].Hp > 0 && !Players[i].Departed)
                            {
                                alive++;
                            }
                        }

                        BmResult(prot >= alive && alive > 0 ? 1 : 2);
                    }
                    if (BmF(d, 32, cms))
                    {
                        BmSet(BmC0 + 6, 0);
                        BmEnd();
                        BmKillKinds(BakalMainRules3.MapEmblem, BakalMainRules3.EmblemBarrier);

                        for (int k = 0; k < 4; k++)
                        {
                            BmSet(BakalMainRules2.PEmblem + k, 0);
                        }
                    }
                    break;
                // ---------------- MainPattern4 (fire beads) ----------------
                case 115:
                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                    }

                    if (BmF(d, 7, cms))
                    {
                        BmPullAll(false);
                        BmSet(BmS0, 12);
                        BmSet(BmC0 + 2, 0);
                        BmCast(90000, 12);
                        BmNum(BakalMainRules2.NumBeads, 12);
                        BmNotice(13);
                        BmBeadLayout();
                        var c = BmRandomAlive(false);
                        BmBeadMarkTo(c, -1);
                        BmSet(BmC0, 4);
                    }
                    if (BmF(d, 10, cms))
                    {
                        BmDialog(52);
                    }

                    break;
                case 1120:
                    if (BmF(d, 0, cms))
                    {
                        BmMoveToCentre(d, ms, cms);
                        BmBeadCleanup();
                    }
                    if (BmF(d, 24, cms))
                    {
                        BmPullAll(false); // 2026-12-10 fix: original moves other-map players at frame 24 (p1-actions-full.txt attack_mainpattern4_2 MOVE MAP behavior); frame 17 was only the pre-move animation
                    }

                    if (BmF(d, 19, cms))
                    {
                        BmPgStrip(); // MP4_2 f19 REMOVE APPENDAGE on every player (p1-actions-full.txt 3480)
                    }

                    if (BmF(d, 33, cms))
                    {
                        return BmChainIdle(Bm(BmC0 + 2) == 1 ? 1121 : 1122);
                    }

                    break;
                // ---------------- MainPattern5 (big fireball) ----------------
                case 116:
                    if (BmF(d, 1, cms))
                    {
                        BmPullAll(false); // 2026-12-10 fix: original MP5_1 MOVE MAP at frame 1 was missing
                    }

                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmCloseSideDoors(false);
                        int n = BmRandomSideRooms(2, bmRooms);

                        for (int i = 0; i < n; i++)
                        {
                            var q = BmDummyPx(bmRooms[i]);
                            BakalObjSpawn(BakalMainRules3.FireballTarget, bmRooms[i], q.x, q.y, 0, 1);
                        }
                    }
                    if (ms >= 240 && BmCountKind(BakalMainRules3.FireballTarget) >= 2)
                    {
                        return BmChainIdle(1123);
                    }

                    break;
                case 1123:
                case 1124:
                    if (BmF(d, 5, cms) && d.Id == 1124)
                    {
                        BmPullAll(false); // 2026-12-10 fix: original MP5_3 MOVE MAP at frame 5 (was frame 0)
                    }

                    if (BmF(d, 6, cms))
                    {
                        if (d.Id == 1123)
                        {
                            BmSet(BmS0, 2);
                            BmSet(BmC0 + 1, 0);
                            BmCast(80000, 16);
                            BmNum(BakalMainRules2.NumTargets, 2);
                            BmNotice(17);
                            BmMarks(2, 20000, 8000, false);
                            BmSet(BmC0, 5);
                        }
                        else
                        {
                            BmSet(BmC0 + 1, 0);
                            BmMarks(2, 20000, 8000, false);
                        }

                        int pick = -1, n = 0;

                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] == BakalMainRules3.FireballTarget && BakalObj[b + BakalObjRules.OAct] == 0)
                            {
                                n++;
                            }
                        }

                        if (n > 0)
                        {
                            int k = (int)(NextRandom() % (uint)n);

                            for (int i = 0; i < BakalObjRules.Cap && pick < 0; i++)
                            {
                                int b = i * BakalObjRules.Stride;

                                if (BakalObj[b] == BakalMainRules3.FireballTarget && BakalObj[b + BakalObjRules.OAct] == 0)
                                {
                                    if (k == 0)
                                    {
                                        pick = i;
                                    }

                                    k--;
                                }
                            }
                        }

                        if (pick >= 0)
                        {
                            BmFireballTargetStart(pick);
                        }
                    }
                    if (BmF(d, 10, cms) && d.Id == 1123)
                    {
                        BmDialog(53);
                    }

                    break;
                case 1125:
                    if (BmF(d, 0, cms))
                    {
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmPgStrip();
                    } // MP5_4 ON SET ACTION YELLOW, f0 REMOVE APPENDAGE (p1-actions-full.txt 4389 / 4398)
                    if (BmF(d, 7, cms))
                    {
                        BmPgStrip();                                         // f7 REMOVE APPENDAGE again (p1-actions-full.txt 4373)
                        BmPullAll(false); // 2026-12-10 fix: original MP5_4 MOVE MAP at frame 7 was missing
                    }

                    if (BmF(d, 12, cms))
                    {
                        BmCloseSideDoors(true);
                    }

                    if (cms >= 1380)
                    {
                        return BmChainIdle(Bm(BmS0) <= 0 ? 1126 : 1127);
                    }

                    break;
            }

            return false;
        }

        // the per-tick proc triggers of the running phase-1 main (no idle requirement)
        void UpdateBakalMainP1(int atk)
        {
            switch (atk)
            {
                case 9:
                    if (Bm(BmC0) == 1)
                    {
                        BmNum(BakalMainRules2.NumSouls, Math.Max(0, Bm(BmS0)));

                        if (BmCastDone)
                        {
                            BmCastCancel();
                            BmNumEnd();
                            BmSet(BmC0, 0);
                            EndBakalAct();
                            BakalChain(1103);
                        }
                    } // B2 (cast 60 s)
                    break;
                case 10:
                    if (Bm(BmC0) == 2)
                    {
                        // fail counter Pattern2_SoulCount: every living soldier +1 per 5000 ms (its proc.act T3) and every soul in its Loop +1 per 4000 ms (soul
                        //  loop T4). Reading (미확인): dimValue(`Pattern2_Inc_SoulTimer`) is per object -- with one shared timer the counter could not pass ~15 in
                        //  the 60 s window and the outside role would never matter (inventory 3a P2: 12 soldiers alone reach 100 in ~42 s).
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;
                            int k = BakalObj[b];
                            int every = k == BakalMainRules3.Soldier && BakalObj[b + BakalObjRules.OAct] != 9
                                ? 5000
                                : k == BakalMainRules3.Soul && BakalObj[b + BakalObjRules.OAct] == 1 ? 4000 : 0;

                            if (every == 0)
                            {
                                continue;
                            }

                            if (BakalObj[b + BakalObjRules.OP4] == 0)
                            {
                                BakalObj[b + BakalObjRules.OP4] = TickIndex + BakalMsTicks(every);
                            }
                            else if (TickIndex >= BakalObj[b + BakalObjRules.OP4])
                            {
                                BakalObj[b + BakalObjRules.OP4] = TickIndex + BakalMsTicks(every);

                                if (Bm(BmS0) < 100)
                                {
                                    BmSet(BmS0, Bm(BmS0) + 1);
                                }
                            }
                        }

                        BmNum(BakalMainRules2.NumCounter, Math.Min(100, Bm(BmS0)));
                        // T12: the champion died -> count 100 (forced fail)
                        int tid = Bm(BakalMainRules2.Target);

                        if (tid >= 0)
                        {
                            var tp = BkPlayer(tid);

                            if (tp == null || tp.Hp <= 0)
                            {
                                BmSet(BmS0, 100);
                            }
                        }

                        // T26: every 200 ms players other than the champion in (1,1) -> room (0,0) centre, invincible 2000 (when > 1 player is there; the
                        //  solo rule: nobody duels, so the solo player is kept out too)
                        if (Bm(BmC0 + 3) > 0 && (TickIndex - Bm(BmC0 + 3)) % BakalMsTicks(200) == 0)
                        {
                            int here = 0;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                if (Players[i].RoomId == BossRoomId && !Players[i].Departed)
                                {
                                    here++;
                                }
                            }

                            if (here > 1 || tid < 0 && here > 0)
                            {
                                for (int i = 0; i < Players.Count; i++)
                                {
                                    var p = Players[i];

                                    if (p.RoomId == BossRoomId && p.Id != tid && !p.Departed)
                                    {
                                        BmMoveMap(p, 0, 0, 60, 2000);
                                    }
                                }
                            }
                        }

                        if (Bm(BmC0 + 4) > 0 && TickIndex >= Bm(BmC0 + 4))
                        {
                            BmSet(BmC0 + 4, 0);
                            BmDialog(54);
                        }

                        // Colosseum ring: every 1000 ms players of its room >= 420 px from it get bigfireball_reflect
                        if ((TickIndex - Bm(BakalMainRules2.StepTick)) % 60 == 0)
                        {
                            for (int i = 0; i < BakalObjRules.Cap; i++)
                            {
                                int b = i * BakalObjRules.Stride;

                                if (BakalObj[b] != BakalMainRules3.Colosseum1)
                                {
                                    continue;
                                }

                                for (int j = 0; j < Players.Count; j++)
                                {
                                    var p = Players[j];

                                    if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoomId)
                                    {
                                        continue;
                                    }

                                    if (BkDist(BakalPx(p.Position), BkObjPx(b)) >= 420)
                                    {
                                        int r = BakalObjSpawn(
                                            BakalMainRules3.Reflect,
                                            BossRoomId,
                                            BakalPx(p.Position).x,
                                            BakalPx(p.Position).y,
                                            0,
                                            1);

                                        if (r >= 0)
                                        {
                                            BakalObj[r * BakalObjRules.Stride + BakalObjRules.OOwner] = p.Id;
                                        }
                                    }
                                }
                            }
                        }

                        if (BmCastDone)
                        {
                            BmP2End();
                        }
                    }
                    break;
                case 14:
                    if (Bm(BmC0 + 1) == 1 && TickIndex >= Bm(BmC0 + 2) + BakalMsTicks(3000))
                    {
                        BmSet(BmC0 + 2, TickIndex); // T18 CHECK TIME 3000: B26 on every side dummy
                        for (int r = 0; r < 9; r++)
                        {
                            if (r != BossRoomId)
                            {
                                BmSmallMeteor(r, BkLr(150, 1200) - 670, BkLr(220, 400) - 310, 2, 10000);
                            }
                        }
                    }
                    if (Bm(BmC0) == 3)
                    {
                        if (Bm(BmC0 + 5) > 0 && TickIndex >= Bm(BmC0 + 5))
                        {
                            BmSet(BmC0 + 5, 0);
                            EndBakalAct();
                            BeginBakalAct(BakalAiRules.Def(1117), BakalTarget());
                        } // T4 -> B7 -> MP3_2
                        if (BmCastDone)
                        {
                            BmCastCancel();
                            BmSet(BmC0, 0);
                            BmSet(BmC0 + 5, 0);
                            EndBakalAct();
                            BakalChain(1118);
                        } // B6
                    }
                    break;
                case 15:
                    if (Bm(BmC0) == 4)
                    {
                        UpdateBmBeads();
                        BmNum(BakalMainRules2.NumBeads, Math.Max(0, Bm(BmS0)));

                        if (Bm(BmS0) <= 0 && Bm(BmC0 + 2) == 0)
                        {
                            BmSet(BmC0 + 2, 1);
                        }

                        if (BmCastDone && Bm(BmC0 + 2) == 0)
                        {
                            BmSet(BmC0 + 2, 2); // B9
                        }

                        if (Bm(BmC0 + 2) != 0)
                        {
                            BmCastCancel();
                            BmNumEnd();
                            BmSet(BmC0, 0);
                            EndBakalAct();
                            BakalChain(1120);
                        } // T6 -> B10 / B9
                    }
                    break;
                case 16:
                    if (Bm(BmC0) == 5)
                    {
                        BmNum(BakalMainRules2.NumTargets, Math.Max(0, Bm(BmS0)));

                        if (BmCastDone)
                        {
                            BmCastCancel();
                            BmNumEnd();
                            BmSet(BmC0, 0);
                            BmFireballCleanup();
                            EndBakalAct();
                            BakalChain(1125);
                        } // B12 (cast 80 s)
                    }
                    break;
            }
        }

        // B4: T10 / T11 / T12 OFF, cast cancel, numberset end -> MP2_4
        void BmP2End()
        {
            BmCastCancel();
            BmNumEnd();
            BmSet(BmC0, 0);
            EndBakalAct();
            BakalChain(1110);
        }

        // state-0 triggers
        bool UpdateBakalMainIdleP1(int atk)
        {
            switch (atk)
            {
                case 9:
                    if (Bm(BmC0) != 1)
                    {
                        return false;
                    }

                    if (Bm(BmS0) <= 0)
                    {
                        BmCastCancel();
                        BmNumEnd();
                        BmSet(BmC0, 0);
                        BakalChain(1103);
                        return true;
                    } // T25 -> B2
                    if (Bm(BakalMainRules2.MeteoCount) < 4 && TickIndex >= Bm(BakalMainRules2.MeteoTimer) + BakalMsTicks(12000))
                    { // T9 -> B14
                        BmSet(BakalMainRules2.MeteoCount, Bm(BakalMainRules2.MeteoCount) + 1);
                        BmSet(BakalMainRules2.MeteoTimer, TickIndex);
                        BeginBakalAct(BakalAiRules.SlotDef(1, 5), BakalTarget());
                        return true;
                    }
                    return false;
                case 10:
                    if (Bm(BmC0) != 2)
                    {
                        return false;
                    }

                    if (Bm(BmS0) >= 100)
                    {
                        BmP2End();
                        return true;
                    } // T11 / T12
                    if (TickIndex >= Bm(BakalMainRules2.SummonTimer) + BakalMsTicks(30000))
                    {
                        BmSet(BakalMainRules2.SummonTimer, TickIndex);
                        BeginBakalAct(BakalAiRules.SlotDef(1, 12), BakalTarget());
                        return true;
                    } // T10
                    return false;
                case 16:
                    if (Bm(BmC0) != 5)
                    {
                        return false;
                    }

                    if (Bm(BmC0 + 1) == 1)
                    {
                        BmSet(BmC0 + 1, 0);
                        BakalChain(1124);
                        return true;
                    }           // T8 -> B13
                    if (Bm(BmC0 + 1) == 2)
                    {
                        BmSet(BmC0 + 1, 0);
                        BmCastCancel();
                        BmNumEnd();
                        BmSet(BmC0, 0);
                        BmFireballCleanup();
                        BakalChain(1125);
                        return true;
                    } // T8 -> B12
                    return false;
            }

            return false;
        }

        // ---- pattern 3: frame 20 of MP3_3 -> each user emblem within 250 px of the map emblem of its colour (same room) -> emblembarrier ----
        void BmEmblemCheckP1()
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] != BakalMainRules3.UserEmblem)
                {
                    continue;
                }

                var p = BkPlayer(BakalObj[b + BakalObjRules.OOwner]);

                if (p == null || p.Hp <= 0)
                {
                    continue;
                }

                int col = BakalObj[b + BakalObjRules.OP0];

                for (int j = 0; j < BakalObjRules.Cap; j++)
                {
                    int m = j * BakalObjRules.Stride;

                    if (BakalObj[m] != BakalMainRules3.MapEmblem
                        || BakalObj[m + BakalObjRules.OP0] != col
                        || BakalObj[m + BakalObjRules.ORoom] != p.RoomId)
                    {
                        continue;
                    }

                    if (BkDist(BakalPx(p.Position), BkObjPx(m)) <= 250)
                    {
                        int s = BakalObjSpawn(BakalMainRules3.EmblemBarrier, p.RoomId, 0, 0, 0, 1);

                        if (s >= 0)
                        {
                            BakalObj[s * BakalObjRules.Stride + BakalObjRules.OOwner] = p.Id;
                        }

                        Emit("BakalBarrier", p.Position, col, p.Id);
                    }
                }

                BakalObjAct(b, 2);
            }

            for (int j = 0; j < BakalObjRules.Cap; j++)
            {
                int m = j * BakalObjRules.Stride;

                if (BakalObj[m] == BakalMainRules3.MapEmblem && BakalObj[m + BakalObjRules.OAct] < 2)
                {
                    BakalObjAct(m, 2);
                }
            }
        }

        // MP3_4 / MainPattern_2_2: a player carrying an emblem barrier is not hit by the blast (ADD HIT CHECK APPENDAGE 2 0 vs Bakal's 1 1, reading)
        bool BakalBarrierProtects(PlayerState p)
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules3.EmblemBarrier && BakalObj[b + BakalObjRules.OOwner] == p.Id)
                {
                    return true;
                }
            }

            return false;
        }

        // ---- pattern 4 beads (beadmanager / bead / beadmark / beadprison) ----
        static readonly int[][] BeadLayouts =
        {
            new[] { 3, 3, 2 },
            new[] { 3, 3, 1, 1 },
            new[] { 3, 2, 2, 1 },
            new[] { 3, 2, 1, 1, 1 },
            new[] { 3, 1, 1, 1, 1, 1 },
            new[] { 2, 2, 2, 2 },
            new[] { 2, 2, 2, 1, 1 },
            new[] { 2, 2, 1, 1, 1, 1 },
            new[] { 2, 1, 1, 1, 1, 1, 1 }
        };

        void BmBeadLayout()
        {
            int[] rooms = new int[8];
            BmRandomSideRooms(8, rooms);
            BmBeadsIn(rooms[0], 4);
            var lay = BeadLayouts[(int)(NextRandom() % 9u)];

            for (int i = 0; i < lay.Length && i + 1 < 8; i++)
            {
                BmBeadsIn(rooms[i + 1], lay[i]);
            }
        }

        // init_xpos_N: 1 bead 250..1050, 2 = 250 + 400 bands, 3 = 266 bands, 4 = 200 bands; y legacyRandom(250, 400), z 30 (map px)
        void BmBeadsIn(int room, int n)
        {
            int x = 250, w = n == 1 ? 800 : n == 2 ? 400 : n == 3 ? 266 : 200;

            for (int i = 0; i < n; i++)
            {
                int mx = BkLr(x, x + w), my = BkLr(250, 400);
                BakalObjSpawn(BakalMainRules3.Bead, room, mx - 670, my - 310, 30, 1);
                x += w;
            }
        }

        void BmBeadMarkTo(PlayerState p, int keepSlot)
        {
            if (p == null)
            {
                return;
            }

            BmSet(BakalMainRules2.Target, p.Id);
            int s = keepSlot >= 0 ? keepSlot : BakalObjSpawn(BakalMainRules3.BeadMark, p.RoomId, 0, 0, 0, 1);

            if (s < 0)
            {
                return;
            }

            int b = s * BakalObjRules.Stride;
            BakalObj[b + BakalObjRules.OOwner] = p.Id;
            BakalObj[b + BakalObjRules.OCount] = 0;
            BakalObj[b + BakalObjRules.ONext2] = TickIndex + BakalMsTicks(4000);
            BkObjSetPx(b, BakalPx(p.Position));
            BakalObj[b + BakalObjRules.ORoom] = p.RoomId;
            BmPgGive(p.Id); // beadmanager B9 / beadmark_waitend: [BAKAL PATHGATE APPENDAGE] 0 1 on the carrier (p1-objects-full.txt 447 / 953)
            Emit("BakalBeadCarrier", p.Position, 0, p.Id);
        }

        void UpdateBmBeads()
        {
            var o = BakalObj;
            int markSlot = -1;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                if (o[i * BakalObjRules.Stride] == BakalMainRules3.BeadMark)
                {
                    markSlot = i;
                    break;
                }
            }

            if (markSlot < 0)
            {
                return;
            }

            int mb = markSlot * BakalObjRules.Stride;
            var c = BkPlayer(o[mb + BakalObjRules.OOwner]);

            if (c == null || c.Hp <= 0 || c.Departed)
            {
                var n = BmBeadNewCarrier(-1);

                if (n != null)
                {
                    BmBeadMarkTo(n, markSlot);
                }

                return;
            }

            BkObjSetPx(mb, BakalPx(c.Position));
            o[mb + BakalObjRules.ORoom] = c.RoomId;

            // every 4000 ms smallmeteoshower2_target (ARG 60000) on the carrier
            if (TickIndex >= o[mb + BakalObjRules.ONext2])
            {
                o[mb + BakalObjRules.ONext2] = TickIndex + BakalMsTicks(4000);
                int f = BakalObjSpawn(BakalMainRules3.MeteorFollow, c.RoomId, 0, 0, 0, 1, 60000, 60000);

                if (f >= 0)
                {
                    o[f * BakalObjRules.Stride + BakalObjRules.OOwner] = c.Id;
                }
            }

            // eat the nearest idle bead within 50 px
            int best = -1, bd = 51;
            var cq = BakalPx(c.Position);

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (o[b] != BakalMainRules3.Bead || o[b + BakalObjRules.OAct] != 0 || o[b + BakalObjRules.ORoom] != c.RoomId)
                {
                    continue;
                }

                int d = BkDist(cq, BkObjPx(b));

                if (d < bd)
                {
                    bd = d;
                    best = i;
                }
            }

            if (best >= 0)
            {
                BakalObjAct(best * BakalObjRules.Stride, 1);
                BmSet(BmS0, Bm(BmS0) - 1);
                o[mb + BakalObjRules.OCount]++;
                Emit("BakalBeadEaten", c.Position, Bm(BmS0), c.Id);

                if (o[mb + BakalObjRules.OCount] >= 3 && Bm(BmS0) > 0)
                {
                    if (BakalSoloRule)
                    {
                        o[mb + BakalObjRules.OCount] = 0;
                        Emit("BakalBeadSoloReset", c.Position, 0, c.Id);
                    } // SOLO RULE: no prison
                    else
                    {
                        int pr = BakalObjSpawn(BakalMainRules3.BeadPrison, c.RoomId, cq.x, cq.y, 0, 1);

                        if (pr >= 0)
                        {
                            o[pr * BakalObjRules.Stride + BakalObjRules.OOwner] = c.Id;
                        }

                        var n = BmBeadNewCarrier(c.Id);

                        if (n != null)
                        {
                            BmBeadMarkTo(n, markSlot);
                        }
                    }
                }
            }

            // beads / prisons
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;
                int k = o[b];

                if (k == BakalMainRules3.Bead)
                {
                    float e = BakalObjActMs(i, TickIndex);

                    if (o[b + BakalObjRules.OAct] >= 1 && e >= 600)
                    {
                        BakalObjKill(b);
                    }
                }
                else if (k == BakalMainRules3.BeadPrison)
                {
                    var pr = BkPlayer(o[b + BakalObjRules.OOwner]);
                    float e = BakalObjActMs(i, TickIndex);

                    if (o[b + BakalObjRules.OAct] == 0)
                    {
                        if (pr != null)
                        {
                            pr.StunTime = Math.Max(pr.StunTime, FixedStep * 2);
                            pr.Position = BakalWorld(BkPx(b, BakalObjRules.OX), BkPx(b, BakalObjRules.OY));
                        }

                        // Start frame 3: un-eaten beads in the prison's room -> they explode, result 2
                        if ((o[b + BakalObjRules.OCount] & 1) == 0 && e >= 150)
                        {
                            o[b + BakalObjRules.OCount] |= 1;
                            bool left = false;

                            for (int j = 0; j < BakalObjRules.Cap; j++)
                            {
                                int bb = j * BakalObjRules.Stride;

                                if (o[bb] == BakalMainRules3.Bead
                                    && o[bb + BakalObjRules.OAct] == 0
                                    && o[bb + BakalObjRules.ORoom] == o[b + BakalObjRules.ORoom])
                                {
                                    left = true;
                                    BakalObjAct(bb, 2);
                                }
                            }

                            if (left && Bm(BmC0 + 2) == 0)
                            {
                                BmSet(BmC0 + 2, 2);
                                Emit("BakalBeadExplode", BakalObjWorld(i), o[b + BakalObjRules.ORoom], -1);
                            }
                        }

                        if (pr == null || pr.Hp <= 0)
                        {
                            BakalObjAct(b, 1);
                        }
                    }
                    else if (e >= 500)
                    {
                        BakalObjKill(b);
                    }
                }
            }
        }

        PlayerState BmBeadNewCarrier(int exceptId)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.Id != exceptId && !BmImprisoned(q.Id))
                {
                    n++;
                }
            }

            if (n == 0)
            {
                return null;
            }

            int k = (int)(NextRandom() % (uint)n);

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.Id != exceptId && !BmImprisoned(q.Id))
                {
                    if (k == 0)
                    {
                        return q;
                    }

                    k--;
                }
            }

            return null;
        }

        bool BmImprisoned(int id)
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules3.BeadPrison
                    && BakalObj[b + BakalObjRules.OOwner] == id
                    && BakalObj[b + BakalObjRules.OAct] == 0)
                {
                    return true;
                }
            }

            return false;
        }

        void BmBeadCleanup()
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;
                int k = BakalObj[b];

                if (k == BakalMainRules3.Bead
                    || k == BakalMainRules3.BeadMark
                    || k == BakalMainRules3.BeadPrison
                    || k == BakalMainRules3.MeteorFollow)
                {
                    BakalObjKill(b);
                }
            }
        }

        // ---- pattern 5 fireball (bigfireball_target 109105657 / bigfireball 109105656) ----
        void BmFireballTargetStart(int slot)
        {
            int b = slot * BakalObjRules.Stride;
            BakalObjAct(b, 1);
            var at = BkObjPx(b);
            BmPathGate(BakalMainRules2.PgYellow); // bigfireball_target start.act ON SET ACTION: YELLOW MAP MODE (p1-objects-full.txt 1878)
            float fx = Mathf.Clamp(
                at.x + BkLr(-600, 600),
                -BakalObjRules.RoomHalfXPx + 60,
                BakalObjRules.RoomHalfXPx - 60),
                fy = Mathf.Clamp(at.y + BkLr(-100, 100), -BakalObjRules.RoomHalfYPx + 10, BakalObjRules.RoomHalfYPx - 10);
            int f = BakalObjSpawn(BakalMainRules3.BigFireball, BakalObj[b + BakalObjRules.ORoom], fx, fy, 0, 1);

            if (f >= 0)
            {
                int fb = f * BakalObjRules.Stride;
                BakalObj[fb + BakalObjRules.OOwner] = slot;
                BakalObj[fb + BakalObjRules.OCX] = BakalObj[fb + BakalObjRules.OX];
                BakalObj[fb + BakalObjRules.OCY] = BakalObj[fb + BakalObjRules.OY];
                BakalObj[fb + BakalObjRules.OP4] = -1;
            }

            Emit("BakalFireballTarget", BakalObjWorld(slot), BakalObj[b + BakalObjRules.ORoom], -1);
        }

        void BmFireballCleanup()
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;
                int k = BakalObj[b];

                if (k == BakalMainRules3.BigFireball
                    || k == BakalMainRules3.FireballTarget
                    || k == BakalMainRules3.MeteorFollow && BakalObj[b + BakalObjRules.OP2] == 1)
                {
                    BakalObjKill(b);
                }
            }
        }

        public bool BakalFireballCast(out int room, out float frac)
        {
            room = -1;
            frac = 0;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules3.FireballTarget && BakalObj[b + BakalObjRules.OAct] == 2)
                {
                    room = BakalObj[b + BakalObjRules.ORoom];
                    frac = Mathf.Clamp(BakalObjActMs(i, TickIndex) / 45000f, 0, 1);
                    return true;
                }
            }

            return false;
        }

        // phase-1 object kinds
        bool UpdateBakalMainObjectP1(int s, int b, int k, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct], room = o[b + BakalObjRules.ORoom];

            switch (k)
            {
                case BakalMainRules3.SwordSelect:
                    // pattern2_trigger 109105653: Base (1000 + 72; warning circle 220) -> Start (f1 200 box bonus 150, 320) -> Loop: 3000 ms <7::Bakal_select_unit>
                    //  then the first player within 80 px is the champion, else a random living player (SOLO RULE: nobody) -> End (destroyed)
                    if (act == 0)
                    {
                        if (age >= 1072)
                        {
                            BakalObjAct(b, 1);
                        }

                        return true;
                    }
                    if (act == 1)
                    {
                        if (e >= 200 && e < 280)
                        {
                            BakalObjHitBoxes(b, BakalMainRules3.SelectStart, 0, 150);
                        }

                        if (e >= 320)
                        {
                            BakalObjAct(b, 2);
                            BmCast(3000, 22);
                        }

                        return true;
                    }
                    if (act == 2)
                    {
                        if (e >= 3000)
                        {
                            BmCastCancel();
                            PlayerState t = null;

                            if (!BakalSoloRule)
                            {
                                var me = BkObjPx(b);

                                for (int i = 0; i < Players.Count && t == null; i++)
                                {
                                    var q = Players[i];

                                    if (q.Hp > 0 && !q.Departed && q.RoomId == room && BkDist(BakalPx(q.Position), me) <= 80)
                                    {
                                        t = q;
                                    }
                                }

                                if (t == null)
                                {
                                    t = BmRandomAlive(false);
                                }
                            }

                            BmSet(BakalMainRules2.Target, t != null ? t.Id : -1);
                            Emit("BakalChampion", t != null ? t.Position : Vector2.zero, 0, t != null ? t.Id : -1);
                            BakalObjAct(b, 3);
                        }

                        return true;
                    }
                    if (e >= 400)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules3.Colosseum1:
                    return true; // ring visual; the 1000 ms reflect check is UpdateBakalMainP1 case 10
                case BakalMainRules3.MapEmblem:
                    // Start -> <colour>_Start (FRAME 1) -> Loop; pattern3_state 1 -> 500 px warning 1500 + 150; state 2 -> End (FRAME 27 DESTROY)
                    if (act == 0 && age >= 400)
                    {
                        BakalObjAct(b, 1);
                    }

                    if (act == 2 && e >= 1800)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules3.UserEmblem:
                    {
                        var p = BkPlayer(o[b + BakalObjRules.OOwner]);

                        if (p != null)
                        {
                            BkObjSetPx(b, BakalPx(p.Position));
                            o[b + BakalObjRules.ORoom] = p.RoomId;
                        }

                        if (act == 2 && e >= 700)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules3.EmblemBarrier:
                    {
                        var p = BkPlayer(o[b + BakalObjRules.OOwner]);

                        if (p != null)
                        {
                            BkObjSetPx(b, BakalPx(p.Position));
                            o[b + BakalObjRules.ORoom] = p.RoomId;
                        }

                        // Loop lives at most 10000 ms -> End; End FRAME 16 (15 x 50 + 3000 = 3750 ms) REMOVE HIT CHECK APPENDAGE + DESTROY (protects until then)
                        if (act == 0 && age >= 10000)
                        {
                            BakalObjAct(b, 1);
                        }

                        if (act == 1 && e >= 3750)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules3.Bead:
                case BakalMainRules3.BeadMark:
                case BakalMainRules3.BeadPrison:
                    return true; // UpdateBmBeads
                case BakalMainRules3.FireballTarget:
                    {
                        // Base (inactive) -> Start (FRAME 5) -> Loop: 45000 ms <7::Bakal_BigFireCasting>, 5 x 109105658 around it (ARG 45000); the fireball
                        //  within 100 px -> End: Pattern5_SoulCount -1, Is_Pattern5_next 1 (another target left) / 2; the cast runs out -> End_Fail: next 2
                        if (act == 1)
                        {
                            if (e >= 420)
                            {
                                BakalObjAct(b, 2);
                                var at = BkObjPx(b);

                                for (int i = 0; i < 5; i++)
                                {
                                    BmSmallMeteor(room, at.x + BkLr(-400, 400), at.y + BkLr(-90, 90), 2, 45000);
                                }
                            }

                            return true;
                        }

                        if (act == 2)
                        {
                            for (int i = 0; i < BakalObjRules.Cap; i++)
                            {
                                int fb = i * BakalObjRules.Stride;

                                if (o[fb] != BakalMainRules3.BigFireball || o[fb + BakalObjRules.OOwner] != s)
                                {
                                    continue;
                                }

                                if (BkDist(BkObjPx(fb), BkObjPx(b)) <= 100)
                                {
                                    BakalObjKill(fb);
                                    BmSet(BmS0, Bm(BmS0) - 1);
                                    bool other = false;

                                    for (int j = 0; j < BakalObjRules.Cap; j++)
                                    {
                                        int tb = j * BakalObjRules.Stride;

                                        if (o[tb] == BakalMainRules3.FireballTarget && o[tb + BakalObjRules.OAct] == 0)
                                        {
                                            other = true;
                                        }
                                    }

                                    BmSet(BmC0 + 1, other ? 1 : 2);
                                    BakalObjAct(b, 3);
                                    BmPathGate(BakalMainRules2.PgGreen);
                                    Emit("BakalFireballIn", BakalObjWorld(s), room, -1);
                                    return true;
                                }
                            }

                            // End / End_Fail f5: GREEN MAP MODE (p1-objects-full.txt 1626 / 1722); set at the change to End -- the End ANIs' frame-5 time is 미확인
                            if (e >= 45000)
                            {
                                BmSet(BmC0 + 1, 2);
                                BakalObjAct(b, 4);
                                BmPathGate(BakalMainRules2.PgGreen);

                                for (int i = 0; i < BakalObjRules.Cap; i++)
                                {
                                    int fb = i * BakalObjRules.Stride;

                                    if (o[fb] == BakalMainRules3.BigFireball && o[fb + BakalObjRules.OOwner] == s)
                                    {
                                        BakalObjKill(fb);
                                    }
                                }
                            }

                            return true;
                        }

                        if (act >= 3 && e >= 600)
                        {
                            BakalObjKill(b);
                        }

                        return true;
                    }
                case BakalMainRules3.BigFireball:
                    UpdateBakalBigFireball(s, b, age, e);
                    return true;
            }

            return false;
        }

        // bigfireball: Base FRAME 12 -> Loop (start pos recorded); ON DAMAGE by a character -> MOVE TO TARGET ACTION 60 toward that attacker
        //  within 120 px of a 109105659 fire puddle -> back to the start position; follows-meteor 109105667 (ARG 20000) at the first hit.
        void UpdateBakalBigFireball(int s, int b, float age, float e)
        {
            var o = BakalObj;

            if (o[b + BakalObjRules.OAct] == 0)
            {
                if (age >= 600)
                {
                    BakalObjAct(b, 1);
                }

                return;
            }

            if (o[b + BakalObjRules.OVX] != 0 || o[b + BakalObjRules.OVY] != 0)
            {
                if (TickIndex >= o[b + BakalObjRules.ONext2])
                {
                    o[b + BakalObjRules.OVX] = 0;
                    o[b + BakalObjRules.OVY] = 0;
                }
                else
                {
                    var q = BkObjPx(b);
                    q.x = Mathf.Clamp(q.x + o[b + BakalObjRules.OVX] / 1000f / 60f, -BakalObjRules.RoomHalfXPx, BakalObjRules.RoomHalfXPx);
                    q.y = Mathf.Clamp(q.y + o[b + BakalObjRules.OVY] / 1000f / 60f, -BakalObjRules.RoomHalfYPx, BakalObjRules.RoomHalfYPx);
                    BkObjSetPx(b, q);
                }
            }

            // fire puddle within 120 px -> teleport to the start
            var me = BkObjPx(b);

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int pb = i * BakalObjRules.Stride;

                if (o[pb] != BakalObjRules.FireSmall || o[pb + BakalObjRules.ORoom] != o[b + BakalObjRules.ORoom])
                {
                    continue;
                }

                if (BkDist(me, BkObjPx(pb)) <= 120)
                {
                    o[b + BakalObjRules.OX] = o[b + BakalObjRules.OCX];
                    o[b + BakalObjRules.OY] = o[b + BakalObjRules.OCY];
                    o[b + BakalObjRules.OVX] = 0;
                    o[b + BakalObjRules.OVY] = 0;
                    Emit("BakalFireballReset", BakalObjWorld(s), 0, -1);
                    break;
                }
            }
        }

        void BakalMainObjectHit(int s, int b, int k, AttackZone zone, PlayerState owner, float dmg)
        {
            var o = BakalObj;

            switch (k)
            {
                case BakalMainRules3.Soldier:
                    {
                        if (o[b + BakalObjRules.OAct] == 9 || o[b + BakalObjRules.OAct] == 8)
                        {
                            return;
                        }

                        int hp = o[b + BakalObjRules.OP0] - (int)Math.Ceiling(dmg);
                        o[b + BakalObjRules.OP0] = hp;
                        SetOnDamageDealt(zone, Math.Min(dmg, hp + dmg));

                        if (zone.FromPlayer)
                        {
                            VpOnContact(zone, -2000 - s);
                            SetOnAttackSuccess(zone, BakalObjWorld(s));
                        }

                        Emit("NabelMobHit", BakalObjWorld(s), dmg, zone.OwnerId);

                        if (hp <= 0)
                        {
                            BakalObjAct(b, 9);
                            Emit("BakalSoldierDown", BakalObjWorld(s), s, zone.OwnerId);
                        }

                        return;
                    }
                case BakalMainRules3.BeadPrison:
                    {
                        // released when the current carrier (seat == c:mark_player_index, not the prisoner) hits it
                        if (o[b + BakalObjRules.OAct] != 0 || owner == null)
                        {
                            return;
                        }

                        if (owner.Id == o[b + BakalObjRules.OOwner] || owner.Id != Bm(BakalMainRules2.Target))
                        {
                            return;
                        }

                        BakalObjAct(b, 1);
                        Emit("BakalPrisonFree", BakalObjWorld(s), 0, o[b + BakalObjRules.OOwner]);
                        return;
                    }
                case BakalMainRules3.BigFireball:
                    {
                        if (o[b + BakalObjRules.OAct] != 1 || owner == null)
                        {
                            return;
                        }

                        var me = BkObjPx(b);
                        var q = BakalPx(owner.Position);
                        double a = Math.Atan2((q.y - me.y) * 100.0 / 29.0, q.x - me.x);
                        o[b + BakalObjRules.OVX] = (int)Math.Round(Math.Cos(a) * 60 * 1000);
                        o[b + BakalObjRules.OVY] = (int)Math.Round(Math.Sin(a) * 60 * .7 * 1000);
                        o[b + BakalObjRules.ONext2] = TickIndex + BakalMsTicks(3000);

                        if (o[b + BakalObjRules.OP4] < 0)
                        {
                            o[b + BakalObjRules.OP4] = 1;
                            int f = BakalObjSpawn(
                                BakalMainRules3.MeteorFollow,
                                o[b + BakalObjRules.ORoom],
                                me.x,
                                me.y,
                                0,
                                1,
                                20000,
                                60000,
                                1);

                            if (f >= 0)
                            {
                                o[f * BakalObjRules.Stride + BakalObjRules.OOwner] = s;
                            }
                        }

                        Emit("BakalFireballHit", BakalObjWorld(s), 0, owner.Id);
                        return;
                    }
            }

            BakalMainObjectHitP2(s, b, k, zone, owner, dmg);
        }
    }
}
