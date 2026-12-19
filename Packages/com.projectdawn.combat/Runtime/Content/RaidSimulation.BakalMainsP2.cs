#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL rebuild, stage 3: phase-2 main patterns (MAIN-PATTERNS-INVENTORY.md 2.1 / 3b; dump/p2-actions-full.txt,
    //  p2-objects-full.txt). Ids: attack slot = 200 + slot, etc action = 2100 + etc index.
    //  BUILT: Colosseum (atk 8), MainPattern_2 (atk 9, emblems + super meteor), PumpPattern (atk 11), WildCannonMap (atk 16).
    //  (2026-12-01 stage 4: FarBreath / FeverTime / the WCM room jump are now built in RaidSimulation.BakalMainsP2Rooms.cs; the note below is history)
    //  NOT BUILT (skipped by the scheduler as before, BakalMainRules.Built): FarBreath (atk 10: Bakal + every player in the extra room (2,3)) and
    //   FeverTime (atk 12: Bakal off the map 50 s, the 7-room one-way ring, summoned monsters 109015423 / 109015361 whose .mob is not cached) --
    //   both need Bakal outside room (1,5), which the project's fixed boss room (RaidSimulation.BossRoom const) cannot express yet.
    //  WildCannonMap's room jump (_1_3: Bakal + the target to a random other room) needs the same: PROJECT READING (marked) -- Bakal and the
    //   target stay in Bakal's room; grab, 15 s cast, damage goal, explosion and _1_8 are as the data.
    //  SOLO RULES (user 2026-11-30, alive party == 1, PROJECT RULES): WildCannonMap -> a dummy with the player's look (WcmDummy, the client draws
    //   the owner's avatar) is grabbed instead of the player, the player frees it by damage (to the dummy and to Bakal, the original
    //   PLAYER DAMAGE RECORD rule); PumpPattern -> each note's time limit 4000 -> 8000 ms (BakalMainRules.SoloPumpNoteMs), nothing else.
    //  Readings (marked): map emblem rooms use the room centre (B10..B18 fixed positions not read); the colosseum ring's Loop_Attack
    //   (panalty.atk, no damage bonus) is not applied; Colosseum_1_4's 60 s buff only when the starter (the carrier) still exists; the pump
    //   fatality has no attack info -> no damage; pump clones / traps' 109105659 grid as fire puddles; seat order = the party list order.
    public partial class RaidSimulation
    {
        static readonly short[] BmColosseumBox = BmShorts(-765, -664, -929, 1531, 1262, 2068);

        public static void AddBakalStage3DefsP2(System.Collections.Generic.List<BakalActDef> l)
        {
            BakalActDef A(int slot, int id, string name, string clip, string art, bool loop = false)
            {
                var d = new BakalActDef
                {
                    Phase = 2,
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

            A(8, 0, "Attack_Colosseum_1", "bakal2/attack_colosseum_1/attack_colosseum_1", "p2_col1");
            A(-1, 2110, "Attack_Colosseum_1_1", "bakal2/attack_colosseum_1_1/attack_colosseum_1_1", "p2_col11", true);
            A(-1, 2111, "Attack_Colosseum_1_2", "bakal2/attack_colosseum_1_2/attack_colosseum_1_2", "p2_col12");
            var d = A(-1, 2112, "Attack_Colosseum_1_3", "bakal2/attack_colosseum_1_3/attack_colosseum_1_3", "p2_col13");
            d.Bonus = 400;
            d.ResetMs = 240;
            d.BoxFrames = new[] { 23, 24, 25, 26, 27, 28 };
            d.Boxes = new[] { BmColosseumBox, BmColosseumBox, BmColosseumBox, BmColosseumBox, BmColosseumBox, BmColosseumBox };
            A(-1, 2113, "Attack_Colosseum_1_4", "bakal2/etc_incoming_2/etc_incoming_2", "p2_col14");
            A(9, 0, "Attack_MainPattern_2", "bakal2/attack_mainpattern_2/attack_mainpattern_2", "p2_mp2");
            A(-1, 2114, "Attack_MainPattern_2_1", "bakal2/attack_mainpattern_2_1/attack_mainpattern_2_1", "p2_mp21", true);
            A(-1, 2115, "Attack_MainPattern_2_2", "bakal2/attack_mainpattern_2_2/attack_mainpattern_2_2", "p2_mp22");
            A(11, 0, "Attack_PumpPattern_1", "bakal2/attack_pumppattern_1/bakalpumproar_28", "p2_pump1");
            A(-1, 2118, "Attack_PumpPattern_2", "bakal2/attack_pumppattern_2/attack_pumppattern_2", "p2_pump2", true);
            A(-1, 2119, "Attack_PumpPattern_3", "bakal2/attack_pumppattern_3/attack_pumppattern_3", "p2_pump3", true);
            A(-1, 2120, "Attack_PumpPattern_4", "bakal2/attack_pumppattern_4/attack_pumppattern_4", "p2_pump4");
            A(-1, 2121, "Attack_PumpPattern_5", "bakal2/attack_pumppattern_5/attack_pumppattern_5", "p2_pump5");
            A(-1, 2128, "Etc_Groggy_1", "bakal2/etc_groggy_1/groggy_body", "p2_groggy", true);
            AddBakalStage4DefsP2(l); // 2026-12-01 stage 4 FarBreath / FeverTime (BakalMainsP2Rooms.cs)
            A(16, 0, "Attack_WildCannonMap_1", "bakal2/attack_wildcannonmap_1/effect/bakalstompfoot_body", "p2_wcm1");
            A(-1, 2131, "Attack_WildCannonMap_1_1", "bakal2/attack_wildcannonmap_1_1/effect/wildcannonstart_body", "p2_wcm11");
            A(-1, 2132, "Attack_WildCannonMap_1_2", "bakal2/attack_wildcannonmap_1_2/attack_merciless_1_1", "p2_wcm12");
            A(-1, 2133, "Attack_WildCannonMap_1_3", "bakal2/attack_wildcannonmap_1_3/effect/bakalbreathtacklejumpattack_54", "p2_wcm13");
            A(-1, 2134, "Attack_WildCannonMap_1_4", "bakal2/attack_merciless_1_1/attack_merciless_1_1", "p2_wcm14");
            A(-1, 2135, "Attack_WildCannonMap_1_5", "bakal2/attack_merciless_1_2/effect/wildcannonloopa_body", "p2_wcm15");
            A(-1, 2136, "Attack_WildCannonMap_1_6", "bakal2/attack_merciless_1_3/wildcannonloopb_body", "p2_wcm16", true);
            A(-1, 2137, "Attack_WildCannonMap_1_7", "bakal2/attack_merciless_1_4/wildcannonloopc_body", "p2_wcm17");
            A(-1, 2146, "Attack_WildCannonMap_1_7_Fail", "bakal2/attack_merciless_1_4/wildcannonloopfail_body", "p2_wcm17f");
            A(-1, 2145, "Attack_WildCannonMap_1_8", "bakal2/attack_wildcannonmap_1_8/wildcannonmap_1_8_body", "p2_wcm18");
        }

        // pump / Bakal hidden (PumpPattern_2: Bakal at MAP 5000 5000 = off the map)
        public bool BakalMainHidden => !IsNabel
            && BakalBossHere
            && (BkM(BakalMainRules.MActive) == 11 && Boss.Phase == 2 && Bm(BmC0 + 10) == 1 || BakalFeverHidden); // stage 4: FeverTime_1_5_Wait off the map
                                                                                                                 // the damage record (PLAYER DAMAGE RECORD create ... getPlayerRecordDamage) while WildCannonMap_1_6 runs
        void BakalMainRecordDamage(float amount, PlayerState owner = null)
        {
            if (Boss.Phase == 2 && BkM(BakalMainRules.MActive) == 16 && Bm(BmC0 + 11) == 1)
            {
                BmSet(BmC0 + 12, Bm(BmC0 + 12) + (int)Math.Round(amount));
            }

            BmFeverRecord(owner, amount);
        }
        int BmWcmGoal => Math.Max(1, (int)Math.Round(Boss.MaxHp * .003f));

        // centre: PumpPattern_4 / _5 MOVE MAP to o:map_center exactly; the others use randomRange(centre -+300, -+100)
        void BmPullAllP2(bool centre = false)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Departed || p.RoomId == BossRoomId)
                {
                    continue;
                }

                BmMoveMap(p, BossRoomId, centre ? 0 : BkLr(-300, 300), centre ? 0 : BkLr(-100, 100), 2000);
            }
        }

        bool BmP2Done(BakalActDef d, float cms) => cms >= MonsterPoseClips.TotalMs(d.Handle);

        bool BakalMainScriptP2(BakalActDef d, float ms, float prev, float cms, float cprev)
        {
            if (d.Id == 210 || d.Id == 2116 || d.Id == 2117)
            {
                return BmScriptFarBreath(d, ms, cms); // stage 4 (BakalMainsP2Rooms.cs)
            }

            if (d.Id == 212 || d.Id >= 2122 && d.Id <= 2127 || d.Id >= 217 && d.Id <= 219 || d.Id == 2141 || d.Id == 2142)
            {
                return BmScriptFever(d, ms, cms);
            }

            switch (d.Id)
            {
                // ---------------- Colosseum ----------------
                case 208:
                    if (BmF(d, 1, cms))
                    {
                        BmPullAllP2(); // 2026-12-10 fix: original Colosseum_1 MOVE MAP at frame 1 (was frame 0)
                    }

                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmPathGate(BakalMainRules2.PgRed);
                        BmPgStrip();
                    } // Colosseum_1 ON SET ACTION RED, f0 REMOVE APPENDAGE (p2-actions-full.txt 298 / 359)
                    if (BmF(d, 11, cms))
                    {
                        BkMove(BakalWorld(-200, 0), 0, ms, ms + 300, 1);
                    }

                    if (BmF(d, 28, cms))
                    {
                        BakalObjSpawn(BakalMainRules3.Colosseum2, BossRoomId, 0, 0, 0, 1);
                        BakalObjSpawn(BakalMainRules3.ColStarter, BossRoomId, 200, 0, 0, 1);
                        BmNotice(26);
                    }
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2110);
                    }

                    break;
                case 2110:
                    {
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] == BakalMainRules3.ColStarter && BakalObj[b + BakalObjRules.OAct] == 4)
                            {
                                return BmChainIdle(2111);
                            }
                        }

                        break;
                    }
                case 2111:
                    if (BmF(d, 5, cms))
                    {
                        var c = BkPlayer(Bm(BakalMainRules2.Target));

                        if (c != null)
                        {
                            BmFinalDamage(c, 50000);
                            Emit("BakalMoment", c.Position, 135, c.Id);
                        }
                    }
                    if (BmF(d, 24, cms))
                    {
                        int seat = -1;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            if (Players[i].Id == Bm(BakalMainRules2.Target))
                            {
                                seat = i;
                            }
                        }

                        BmCast(50000, 27, seat, BakalMainRules2.CastScreen);
                        BmSet(BmC0, 8);
                        BmSet(BmC0 + 1, TickIndex);
                    }
                    break;
                case 2112:
                    if (BmF(d, 0, cms))
                    {
                        bool alive = false;

                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] == BakalMainRules3.ColStarter)
                            {
                                alive = true;
                                BakalObjAct(b, 6);
                            }

                            if (BakalObj[b] == BakalMainRules3.Colosseum2)
                            {
                                BakalObjAct(b, 3);
                            }
                        }

                        BmNotice(alive ? 28 : 29);
                        BmResult(alive ? 1 : 2);
                        BmSet(BmC0 + 2, alive ? 1 : 0);
                    }
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2113);
                    }

                    break;
                case 2113:
                    if (BmF(d, 0, cms))
                    {
                        if (Bm(BmC0 + 2) == 1)
                        {
                            for (int i = 0; i < Players.Count; i++)
                            {
                                var p = Players[i];

                                if (p.Hp > 0 && !p.Departed)
                                {
                                    BmFinalDamage(p, 60000);
                                }
                            }
                        }

                        BmKillKinds(BakalMainRules3.Colosseum2, BakalMainRules3.ColStarter);
                    }
                    if (BmF(d, 19, cms))
                    {
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmEnd();
                    } // Colosseum_1_4 f19 YELLOW (p2-actions-full.txt 982)
                    break;
                // ---------------- MainPattern_2 (emblems + super meteor) ----------------
                case 209:
                    if (BmF(d, 1, cms))
                    {
                        BmPullAllP2(); // 2026-12-10 fix: original MainPattern_2 MOVE MAP at frame 1 (was frame 0)
                    }

                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmNotice(30);
                        BmPgStrip();
                        BkMove(Vector2.zero, 0, ms, ms + 400, 1);
                    } // f0 REMOVE APPENDAGE (p2-actions-full.txt 5618)
                    if (BmF(d, 12, cms))
                    {
                        BmPathGate(BakalMainRules2.PgGreen); // f12 GREEN (p2-actions-full.txt 5275)
                        BmPortal(0, 570, 300, 8, 1250, 450);
                        BmPortal(8, 1250, 450, 0, 570, 300);
                        BmPortal(2, 1240, 300, 6, 300, 450);
                        BmPortal(6, 300, 450, 2, 1240, 300);
                    }
                    if (BmF(d, 27, cms))
                    {
                        BakalObjSpawn(BakalMainRules3.SuperMeteor, BossRoomId, 0, 0, 900, 1);
                        int n = BmRandomSideRooms(4, bmRooms);
                        int c0 = Bm(BakalMainRules2.Color2);

                        for (int i = 0; i < n; i++)
                        {
                            BakalObjSpawn(BakalMainRules3.MapEmblem, bmRooms[i], 0, 0, 50, 1, ((c0 + i) % 4 + 4) % 4, 2);
                        }

                        BmSet(BakalMainRules2.Color2, c0 + 3);
                    }
                    if (BmF(d, 29, cms))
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

                            int s = BakalObjSpawn(BakalMainRules3.UserEmblem, p.RoomId, 0, 0, 0, 1, perm[i], 2);

                            if (s >= 0)
                            {
                                BakalObj[s * BakalObjRules.Stride + BakalObjRules.OOwner] = p.Id;
                                BkObjSetPx(s * BakalObjRules.Stride, BakalPx(p.Position));
                            }

                            BmSet(BakalMainRules2.PEmblem + i, perm[i] + 1);
                        }
                    }
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2114);
                    }

                    break;
                case 2114:
                    if (BmF(d, 0, cms))
                    {
                        BmCast(40000, 9);
                        BmSet(BmC0, 9);
                        BmSet(BmC0 + 1, TickIndex);
                        BmSet(BmC0 + 3, 0);
                    }
                    if (Bm(BmC0 + 3) < 2 && TickIndex >= Bm(BmC0 + 1) + BakalMsTicks(15000) * Bm(BmC0 + 3))
                    {
                        BmSet(BmC0 + 3, Bm(BmC0 + 3) + 1);
                        BmMarks(2, 60000, 12000, true);
                    } // CHECK TIME EX 15000 REPEAT 2 IMMEDIATE
                    if (BmCastDone)
                    {
                        BmCastCancel();
                        return BmChainIdle(2115);
                    }
                    break;
                case 2115:
                    if (BmF(d, 1, cms))
                    {
                        BmPullAllP2(); // 2026-12-10 fix: original MainPattern_2_2 MOVE MAP at frame 1 (was frame 0)
                    }

                    if (BmF(d, 0, cms))
                    {
                        BmSet(BmC0, 0);
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmPgStrip(); // MainPattern_2_2 f0 YELLOW + REMOVE APPENDAGE (p2-actions-full.txt 5864 / 5912)
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;
                            int k = BakalObj[b];

                            if (k == BakalMainRules3.MapEmblem || k == BakalMainRules3.UserEmblem || k == BakalMainRules3.BottomEmblem)
                            {
                                BakalObjKill(b);
                            }
                        }

                        BmPortalsEnd();

                        for (int k = 0; k < 4; k++)
                        {
                            BmSet(BakalMainRules2.PEmblem + k, 0);
                        }
                    }
                    if (BmF(d, 10, cms))
                    {
                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] == BakalMainRules3.SuperMeteor)
                            {
                                BakalObjAct(b, 1);
                            }
                        }
                    }

                    if (BmF(d, 16, cms))
                    {
                        int prot = 0, alive = 0;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp <= 0 || p.Departed)
                            {
                                continue;
                            }

                            alive++;

                            if (BakalBarrierProtects(p))
                            {
                                prot++;
                                BmFinalDamage(p, 60000);
                            }
                        }

                        BmResult(prot >= alive && alive > 0 ? 1 : 2);
                        BmNotice(31);
                        BmEnd();
                    }
                    if (BmF(d, 17, cms))
                    {
                        BmKillKinds(BakalMainRules3.EmblemBarrier, BakalMainRules3.EmblemBarrier);
                    }

                    break;
                // ---------------- PumpPattern ----------------
                case 211:
                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmNotice(36);
                        BmPathGate(BakalMainRules2.PgGreen, true);
                    } // PumpPattern_1 (2026-12-10: no MOVE MAP in the original PumpPattern_1 -- the pull at f0 was removed; PumpPattern_4 / _5 pull at f1) f0 GREEN DUNGEON MODE (p2-actions-full.txt 7032)
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2118);
                    }

                    break;
                case 2118:
                    if (BmF(d, 0, cms))
                    {
                        BmSet(BmC0 + 10, 1);
                        BmPumpStart();
                    }
                    break;
                case 2119:
                    if (BmF(d, 0, cms))
                    {
                        BmSet(BmC0 + 10, 0);
                    }

                    if (Bm(BmC0 + 6) == 1)
                    {
                        return BmChainIdle(2121);
                    }

                    if (Bm(BmC0 + 6) == -1)
                    {
                        return BmChainIdle(2120);
                    }

                    break;
                case 2120:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(37);
                        BmResult(2);
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmPgStrip();
                    } // PumpPattern_4 ON SET ACTION YELLOW, f0 REMOVE APPENDAGE (p2-actions-full.txt 7499 / 7537)
                    if (BmF(d, 1, cms))
                    {
                        BmPullAllP2(true); // 2026-12-10 fix: original PumpPattern_4 MOVE MAP to the map centre at frame 1 was missing
                    }

                    if (BmF(d, 31, cms))
                    {
                        BmEnd();
                    }

                    break;
                case 2121:
                    if (BmF(d, 0, cms))
                    {
                        BmNotice(38);
                        BmResult(1);
                        BmPathGate(BakalMainRules2.PgYellow);
                        BmPgStrip();
                    } // PumpPattern_5 ON SET ACTION YELLOW, f0 REMOVE APPENDAGE (p2-actions-full.txt 7763 / 7781)
                    if (BmF(d, 1, cms))
                    {
                        BmPullAllP2(true); // 2026-12-10 fix: original PumpPattern_5 MOVE MAP to the map centre at frame 1 was missing
                    }

                    if (BmP2Done(d, cms))
                    {
                        BmGroggy();
                        return true;
                    }
                    break;
                // ---------------- WildCannonMap ----------------
                case 216:
                    if (BmF(d, 0, cms))
                    {
                        BmEndMeteors();
                        BmNotice(45);
                        var t = BmRandomAlive(true);

                        if (t == null)
                        {
                            EndBakalAct();
                            BmEnd();
                            return true;
                        }                        // B6: no player in the room
                        BmSet(BakalMainRules2.Target, t.Id);

                        if (BakalSoloRule)
                        { // SOLO RULE: the dummy with the player's look is the target
                            var q = BakalPx(t.Position);
                            int s = BakalObjSpawn(BakalMainRules3.WcmDummy, BossRoomId, q.x, q.y, 0, t.Facing < 0 ? -1 : 1);

                            if (s >= 0)
                            {
                                BakalObj[s * BakalObjRules.Stride + BakalObjRules.OOwner] = t.Id;
                            }

                            BmSet(BakalMainRules2.DummyOwner, t.Id);
                            BmSet(BakalMainRules2.Target, -2);
                        }
                    }
                    if (BmF(d, 5, cms))
                    {
                        BmSet(BmC0 + 13, 1);
                    } // BEGIN GRAB + beadprison (invincible while held)
                    BmWcmHold(150);
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2131);
                    }

                    break;
                case 2131:
                case 2132:
                case 2133:
                case 2134:
                    BmWcmHold(150);
                    if (d.Id == 2132 && BmF(d, 10, cms) && !BmWcmTargetAlive())
                    {
                        BmSet(BmC0 + 13, 0);
                        BmPathGate(BakalMainRules2.PgYellow);
                        EndBakalAct();
                        BmEnd();
                        return true;
                    } // _1_2 f10 target gone: YELLOW (p2-actions-full.txt 9473)
                    if (d.Id == 2132 && BmF(d, 11, cms))
                    {
                        BmPathGate(BakalMainRules2.PgGreen); // _1_2 f11 GREEN (p2-actions-full.txt 9457)
                    }

                    if (d.Id == 2133 && BmF(d, 6, cms))
                    {
                        BmPathGate(BakalMainRules2.PgYellow); // _1_3 f6 YELLOW (p2-actions-full.txt 9584)
                    }

                    if (d.Id == 2133 && BmF(d, 3, cms))
                    {
                        BmWcmJump(); // stage 4: _1_3 frame 3 MOVE MAP OBJECT POS -> a random other room (BakalMainsP2Rooms.cs)
                    }

                    if (d.Id == 2134 && BmP2Done(d, cms))
                    {
                        return BmChainIdle(BmWcmTargetAlive() ? 2135 : 2146);
                    }

                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(d.Id + 1);
                    }

                    break;
                case 2135:
                    BmWcmHold(150);
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2136);
                    }

                    break;
                case 2136:
                    {
                        BmWcmHold(150);

                        if (BmF(d, 0, cms))
                        {
                            int seat = -1;
                            var tp = BkPlayer(Bm(BakalMainRules2.Target) >= 0
                                ? Bm(BakalMainRules2.Target)
                                : Bm(BakalMainRules2.DummyOwner));

                            for (int i = 0; i < Players.Count; i++)
                            {
                                if (Players[i] == tp)
                                {
                                    seat = i;
                                }
                            }

                            BmCast(15000, 46, seat, BakalMainRules2.CastReverse);
                            BmSet(BmC0 + 11, 1);
                            BmSet(BmC0 + 12, 0);
                            BmNum(BakalMainRules2.NumCounter, 0);
                        }

                        int goal = BmWcmGoal, cur = Bm(BmC0 + 12);
                        BmNum(BakalMainRules2.NumCounter, (int)Math.Round(Math.Max(0, goal - cur) * 100.0 / goal));

                        if (cur >= goal || !BmWcmTargetAlive())
                        {
                            BmSet(BmC0 + 11, 0);
                            BmSet(BmC0 + 13, 0);
                            BmCastCancel();
                            BmNumEnd();
                            BmResult(1);
                            return BmChainIdle(2146);
                        }

                        if (BmCastDone)
                        {
                            BmSet(BmC0 + 11, 0);
                            BmCastCancel();
                            BmNumEnd();
                            float range = 1f + (0.3f - 1f) * Math.Min(1f, cur / (float)goal); // getUniformVelocity(1, 0.3, current, goal)
                            BmSet(BmC0 + 14, (int)Math.Round(range * 300));
                            BmResult(2);
                            return BmChainIdle(2137);
                        }

                        break;
                    }
                case 2137:
                    BmWcmHold(150);
                    if (BmF(d, 9, cms))
                    {
                        BmSet(BmC0 + 13, 0);
                        var at = BmWcmTargetPx();
                        int r = Bm(BmC0 + 14);

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp <= 0 || p.Departed || p.RoomId != BossRoomId)
                            {
                                continue;
                            }

                            if (BkDist(BakalPx(p.Position), at) <= r)
                            {
                                BmHitPlayer(p, 3000, "BakalGrabExplosion", 9046);
                            }
                        }

                        Emit("BakalGrabExplosion", BakalWorld(at.x, at.y), r, -1);
                    }
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2145);
                    }

                    break;
                case 2146:
                    if (BmF(d, 0, cms))
                    {
                        BmSet(BmC0 + 13, 0);
                        BmKillKinds(BakalMainRules3.WcmDummy, BakalMainRules3.WcmDummy);
                    }
                    if (BmP2Done(d, cms))
                    {
                        return BmChainIdle(2145);
                    }

                    break;
                case 2145:
                    if (BmF(d, 0, cms))
                    {
                        BmKillKinds(BakalMainRules3.WcmDummy, BakalMainRules3.WcmDummy);
                    }

                    if (BmF(d, 18, cms))
                    {
                        int a0 = BkRr(30, 120);
                        BkCircle(BakalObjRules.Pillar2, 8, 450, 0, 0, a0, 0, 0, true, 1400, 2500);
                        BkCircle(BakalObjRules.Pillar2, 10, 600, 0, 0, a0, 0, 0, true, 1400, 2500);
                        BkCircle(BakalObjRules.Pillar2, 12, 750, 0, 0, a0, 0, 0, true, 1400, 2500);
                    }
                    if (BmF(d, 23, cms))
                    {
                        BmEnd();
                    }

                    break;
            }

            return false;
        }

        // the held target (player or the solo dummy) in front of Bakal
        bool BmWcmTargetAlive()
        {
            int t = Bm(BakalMainRules2.Target);

            if (t == -2)
            {
                return BmCountKind(BakalMainRules3.WcmDummy) > 0;
            }

            var p = BkPlayer(t);
            return p != null && p.Hp > 0 && !p.Departed;
        }

        Vector2 BmWcmTargetPx()
        {
            int t = Bm(BakalMainRules2.Target);

            if (t == -2)
            {
                for (int i = 0; i < BakalObjRules.Cap; i++)
                {
                    int b = i * BakalObjRules.Stride;

                    if (BakalObj[b] == BakalMainRules3.WcmDummy)
                    {
                        return BkObjPx(b);
                    }
                }

                return BkBossPx;
            }

            var p = BkPlayer(t);
            return p != null ? BakalPx(p.Position) : BkBossPx;
        }

        void BmWcmHold(int ahead)
        {
            if (Bm(BmC0 + 13) != 1)
            {
                return;
            }

            var at = BkBossPx + new Vector2(BkDir * ahead, 0);
            int t = Bm(BakalMainRules2.Target);

            if (t == -2)
            {
                for (int i = 0; i < BakalObjRules.Cap; i++)
                {
                    int b = i * BakalObjRules.Stride;

                    if (BakalObj[b] == BakalMainRules3.WcmDummy)
                    {
                        BkObjSetPx(b, at);
                    }
                }

                return;
            }

            var p = BkPlayer(t);

            if (p == null || p.Hp <= 0)
            {
                return;
            }

            p.Position = ArenaMoveFor(p, p.Position, BakalWorld(at.x, at.y));
            p.StunTime = Math.Max(p.StunTime, FixedStep * 2);

            if ((TickIndex - Bm(BakalMainRules2.StepTick)) % BakalMsTicks(800) == 0)
            {
                p.Invulnerable = Math.Max(p.Invulnerable, 1f);
            }
        } // beadprison: IMPROVED INVINCIBLE 1000 every 800 ms

        // ---- pump (pumpnotecheckermanager / pumpnotechecker / pumppatterntimer / pumppatterntrap) ----
        // BmS0.. layout: BmS0+0..8 grid order (grid_8 = Bakal's room), BmC0+4 check_count, BmC0+5 seat index, BmC0+6 clear (1 / -1), BmC0+7 timer start tick,
        //  BmC0+8 note cast start tick, BmC0+9 clones returned
        int BmPumpNoteMs => BakalSoloRule ? BakalMainRules.SoloPumpNoteMs : BakalMainRules.PumpNoteMs;

        void BmPumpStart()
        {
            int[] rooms = new int[8];
            BmRandomSideRooms(8, rooms);

            for (int i = 0; i < 8; i++)
            {
                BmSet(BmS0 + i, rooms[i]);
            }

            BmSet(BmS0 + 8, BossRoomId);
            BmSet(BmC0 + 4, 0);
            BmSet(BmC0 + 5, 0);
            BmSet(BmC0 + 6, 0);
            BmSet(BmC0 + 7, TickIndex);
            BmSet(BmC0 + 9, 0);
            BmSet(BmC0, 11);

            for (int g = 0; g < 9; g++)
            {
                BakalObjSpawn(BakalMainRules3.PumpChecker, Bm(BmS0 + g), 0, 0, 0, 1, g, g % 4);
            }

            // traps: 6 x 109105659 (ARG 60000) on a 5 x 3 grid without the middle cell, per room
            for (int r = 0; r < 9; r++)
            {
                int n = 0;

                for (int gy = 0; gy < 3 && n < 6; gy++)
                {
                    for (int gx = 0; gx < 5 && n < 6; gx++)
                    {
                        if (gx == 2 && gy == 1)
                        {
                            continue;
                        }

                        if (((gx * 3 + gy) * 7 + r) % 3 != 0)
                        {
                            continue;
                        }

                        BakalObjSpawn(BakalObjRules.FireSmall, r, -400 + gx * 200, -60 + gy * 60, 0, 1, 60000);
                        n++;
                    }
                }
            }

            BmPumpNote();
        }

        void BmPumpNote()
        {
            int seat = BmPumpSeat();
            BmCast(BmPumpNoteMs, 39, seat, BakalMainRules2.CastReverse);
            BmSet(BmC0 + 8, TickIndex);
            Emit("BakalPumpNote", Vector2.zero, Bm(BmS0 + Bm(BmC0 + 4)), seat);
        }

        // firstSeatIndex / nextSeatIndex over the living party (reading: the party list order; solo = the same seat)
        int BmPumpSeat()
        {
            int n = Players.Count;

            if (n == 0)
            {
                return 0;
            }

            int k = Bm(BmC0 + 5) % n;

            for (int i = 0; i < n; i++)
            {
                int s = (k + i) % n;

                if (Players[s].Hp > 0 && !Players[s].Departed)
                {
                    return s;
                }
            }

            return k;
        }
        public int BakalPumpRoom => Bm(BmC0) == 11 && Bm(BmC0 + 4) < 9 ? Bm(BmS0 + Bm(BmC0 + 4)) : -1;
        public int BakalPumpSeat => Bm(BmC0) == 11 ? BmPumpSeat() : -1;

        void UpdateBmPump()
        {
            if (Bm(BmC0) != 11)
            {
                return;
            }

            float t = (TickIndex - Bm(BmC0 + 7)) * 1000f / 60f;
            BmNum(BakalMainRules2.NumPump, (int)Math.Ceiling(Math.Max(0, 60000 - t) / 1000f));

            // random small meteors in every room (pumppatterntrap: 109105650 every rr(1000, 3000) at +-500 / +-100)
            if (TickIndex >= Bm(BmC0 + 15))
            {
                BmSet(BmC0 + 15, TickIndex + BakalMsTicks(BkRr(1000, 3000)));

                for (int r = 0; r < 9; r++)
                {
                    BmSmallMeteor(r, BkLr(-500, 500), BkLr(-100, 100), 1, 0);
                }
            }

            if (Bm(BmC0 + 6) == 0)
            {
                if (Bm(BmC0 + 4) >= 8)
                {
                    BmPumpClear(1);
                    return;
                }

                if (Bm(BmC0 + 4) >= 7 && Bm(BmC0 + 9) == 0)
                {
                    BmSet(BmC0 + 9, 1);
                    BmSet(BmC0 + 10, 0);
                    EndBakalAct();
                    BakalChain(2119);
                }

                if (t >= 50000 && Bm(BmC0 + 9) == 0)
                {
                    BmSet(BmC0 + 9, 1);
                    BmSet(BmC0 + 10, 0);
                    EndBakalAct();
                    BakalChain(2119);
                }

                if (t >= 60000)
                {
                    BmPumpClear(Bm(BmC0 + 4) >= 8 ? 1 : -1);
                    return;
                }

                if (BmCastDone)
                { // Fail: the sequence restarts from note 0 and the first seat
                    BmSet(BmC0 + 4, 0);
                    BmSet(BmC0 + 5, 0);
                    Emit("BakalPumpMiss", Vector2.zero, 0, -1);
                    BmPumpNote();
                }
            }
        }

        void BmPumpClear(int r)
        {
            BmSet(BmC0 + 6, r);
            BmCastCancel();
            BmNumEnd();
            BmSet(BmC0, 0);

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules3.PumpChecker || BakalObj[b] == BakalObjRules.FireSmall)
                {
                    BakalObjKill(b);
                }
            }

            if (Bm(BmC0 + 9) == 0)
            {
                BmSet(BmC0 + 9, 1);
                BmSet(BmC0 + 10, 0);
                EndBakalAct();
                BakalChain(2119);
            }
        }

        void UpdateBakalMainP2(int atk)
        {
            switch (atk)
            {
                case 8:
                    if (Bm(BmC0) == 8)
                    {
                        // Follow_Loop: every 7000 ms 2 random players without one get 109105660 (arg 50000)
                        if (TickIndex >= Bm(BmC0 + 1) + BakalMsTicks(7000))
                        {
                            BmSet(BmC0 + 1, TickIndex);
                            int got = 0;

                            for (int tries = 0; tries < 8 && got < 2; tries++)
                            {
                                var p = BmRandomAlive(false);

                                if (p == null)
                                {
                                    break;
                                }

                                bool has = false;

                                for (int i = 0; i < BakalObjRules.Cap; i++)
                                {
                                    int b = i * BakalObjRules.Stride;

                                    if (BakalObj[b] == BakalMainRules3.MeteorFollow
                                        && BakalObj[b + BakalObjRules.OOwner] == p.Id
                                        && BakalObj[b + BakalObjRules.OP2] == 0)
                                    {
                                        has = true;
                                    }
                                }

                                if (has)
                                {
                                    continue;
                                }

                                int f = BakalObjSpawn(BakalMainRules3.MeteorFollow, p.RoomId, 0, 0, 0, 1, 50000, 50000);

                                if (f >= 0)
                                {
                                    BakalObj[f * BakalObjRules.Stride + BakalObjRules.OOwner] = p.Id;
                                }

                                got++;
                            }
                        }

                        bool starter = BmCountKind(BakalMainRules3.ColStarter) > 0;

                        if (!starter || BmCastDone)
                        {
                            BmSet(BmC0, 0);
                            BmCastCancel();
                            BmSet(BmC0 + 5, 1);
                        } // P-T19 / B3 -> P-T14 (waits for idle)
                    }
                    break;
                case 9:
                    if (Bm(BmC0) == 9)
                    { // useremblem carriers: small meteors every 350 ms (random map pos) / 1500 ms (at the player, arg 10000)
                        int el = TickIndex - Bm(BmC0 + 1);

                        for (int i = 0; i < BakalObjRules.Cap; i++)
                        {
                            int b = i * BakalObjRules.Stride;

                            if (BakalObj[b] != BakalMainRules3.UserEmblem || BakalObj[b + BakalObjRules.OAct] >= 2)
                            {
                                continue;
                            }

                            int room = BakalObj[b + BakalObjRules.ORoom];

                            if (el % BakalMsTicks(350) == 0)
                            {
                                BmSmallMeteorAtMapRandom(room, 2, 10000);
                            }

                            if (el % BakalMsTicks(1500) == 0)
                            {
                                var q = BkObjPx(b);
                                BmSmallMeteor(room, q.x + BkLr(-100, 100), q.y + BkLr(-30, 30), 2, 10000);
                            }
                        }

                        BmEmblemCheckP2();
                    }
                    break;
                case 11:
                    UpdateBmPump();
                    break;
                case 12:
                    UpdateBmFever();
                    break; // stage 4
            }
        }

        bool UpdateBakalMainIdleP2(int atk)
        {
            if (atk == 8 && Bm(BmC0 + 5) == 1)
            {
                BmSet(BmC0 + 5, 0);
                BakalChain(2112);
                return true;
            }

            if (atk == 12)
            {
                return UpdateBmFeverIdle(); // stage 4
            }

            return false;
        }

        // mapemblem (every 100 ms): a useremblem of its colour within 80 px in the same room -> both complete; the mapemblem End creates the
        //  bottomemblem 109105729 next to Bakal (TARGET -200 / -70); the completed useremblem within 80 px of it -> emblembarrier 109105733 on the player
        void BmEmblemCheckP2()
        {
            var o = BakalObj;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (o[b] != BakalMainRules3.UserEmblem)
                {
                    continue;
                }

                var p = BkPlayer(o[b + BakalObjRules.OOwner]);

                if (p == null || p.Hp <= 0)
                {
                    continue;
                }

                int col = o[b + BakalObjRules.OP0];

                if (o[b + BakalObjRules.OAct] <= 1)
                {
                    for (int j = 0; j < BakalObjRules.Cap; j++)
                    {
                        int m = j * BakalObjRules.Stride;

                        if (o[m] != BakalMainRules3.MapEmblem
                            || o[m + BakalObjRules.OP0] != col
                            || o[m + BakalObjRules.OAct] >= 2
                            || o[m + BakalObjRules.ORoom] != p.RoomId)
                        {
                            continue;
                        }

                        if (BkDist(BakalPx(p.Position), BkObjPx(m)) <= 80)
                        {
                            BakalObjAct(m, 2);
                            o[b + BakalObjRules.OAct] = 3;
                            var s = BkBossPx;
                            int be = BakalObjSpawn(BakalMainRules3.BottomEmblem, BossRoomId, s.x - 200, s.y - 70, 0, 1, col);
                            Emit("BakalEmblemMatch", p.Position, col, p.Id);
                        }
                    }
                }
                else if (o[b + BakalObjRules.OAct] == 3 && p.RoomId == BossRoomId)
                {
                    for (int j = 0; j < BakalObjRules.Cap; j++)
                    {
                        int m = j * BakalObjRules.Stride;

                        if (o[m] != BakalMainRules3.BottomEmblem || o[m + BakalObjRules.OP0] != col || o[m + BakalObjRules.OAct] != 0)
                        {
                            continue;
                        }

                        if (BkDist(BakalPx(p.Position), BkObjPx(m)) <= 80)
                        {
                            BakalObjAct(m, 1);
                            BakalObjAct(b, 2);
                            int s = BakalObjSpawn(BakalMainRules3.EmblemBarrier, p.RoomId, 0, 0, 0, 1, 2);

                            if (s >= 0)
                            {
                                o[s * BakalObjRules.Stride + BakalObjRules.OOwner] = p.Id;
                            }

                            Emit("BakalBarrier", p.Position, col, p.Id);
                        }
                    }
                }
            }
        }

        bool UpdateBakalMainObjectP2(int s, int b, int k, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct], room = o[b + BakalObjRules.ORoom];

            switch (k)
            {
                case BakalMainRules3.MapEmblem:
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
                case BakalMainRules3.BottomEmblem:
                    if (act == 1 && e >= 700)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules3.EmblemBarrier:
                    {
                        var p = BkPlayer(o[b + BakalObjRules.OOwner]);

                        if (p != null)
                        {
                            BkObjSetPx(b, BakalPx(p.Position));
                            o[b + BakalObjRules.ORoom] = p.RoomId;
                        }

                        return true;
                    }
                case BakalMainRules3.SuperMeteor:
                    // supermeteo 109105740: Falling (1500) -> Explosion: APPEND HIT to every damage-enabled player without the following 109105733, bonus 1500
                    if (act == 1 && e >= 1500 && (o[b + BakalObjRules.OCount] & 1) == 0)
                    {
                        o[b + BakalObjRules.OCount] |= 1;

                        for (int i = 0; i < Players.Count; i++)
                        {
                            var p = Players[i];

                            if (p.Hp <= 0 || p.Departed || p.Invulnerable > 0 || BakalBarrierProtects(p))
                            {
                                continue;
                            }

                            BmHitPlayer(p, 1500, "BakalSuperMeteor", 9041);
                        }

                        Emit("BakalSuperMeteor", Boss.Position, 0, -1);
                    }
                    if (act == 1 && e >= 2600)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules3.Colosseum2:
                    if (act == 3 && e >= 600)
                    {
                        BakalObjKill(b);
                    }

                    return true;
                case BakalMainRules3.ColStarter:
                    UpdateBakalColStarter(s, b, age, e);
                    return true;
                case BakalMainRules3.PumpChecker:
                    if (act == 1 && e >= 600)
                    {
                        o[b + BakalObjRules.OAct] = 0; // Activate -> back to idle look
                    }

                    return true;
                case BakalMainRules3.WcmDummy:
                    return true;
            }

            return UpdateBakalMainObjectP2Rooms(s, b, k, age, e); // stage 4 kinds 49.. (BakalMainsP2Rooms.cs)
        }

        // colosseumstarter 109105742: Base (warning circle 220, 1072) -> Loop: the first player within 80 px -> 1000 ms self cast <7::Bakal_select_unit>
        //  -> carrier; nobody within 5000 ms -> a random player; -> Follow (act 4) on the carrier; carrier > 400 px from the colosseum -> panalty
        //  hit (200) every 1000 ms; the carrier dead -> destroyed. Act 6 = Barrior: players within 150 px of it get IMPROVED INVINCIBLE 1000 every 500 ms.
        void UpdateBakalColStarter(int s, int b, float age, float e)
        {
            var o = BakalObj;
            int act = o[b + BakalObjRules.OAct];

            if (act == 0)
            {
                if (age >= 1072)
                {
                    BakalObjAct(b, 1);
                    o[b + BakalObjRules.OOwner] = -1;
                }

                return;
            }

            if (act == 1)
            {
                var me = BkObjPx(b);
                var cur = BkPlayer(o[b + BakalObjRules.OOwner]);

                if (cur == null)
                {
                    var p = BkNearestInRoom(BossRoomId, me);

                    if (p != null && BkDist(BakalPx(p.Position), me) <= 80)
                    {
                        o[b + BakalObjRules.OOwner] = p.Id;
                        o[b + BakalObjRules.ONext2] = TickIndex + BakalMsTicks(1000);
                        BmPCast(p, 1000, 22);
                    }
                    else if (e >= 5000)
                    {
                        var r = BmRandomAlive(false);

                        if (r != null)
                        {
                            o[b + BakalObjRules.OOwner] = r.Id;
                            BmSet(BakalMainRules2.Target, r.Id);
                            BakalObjAct(b, 4);
                        }
                    }
                }
                else if (TickIndex >= o[b + BakalObjRules.ONext2])
                {
                    BmPCastEnd(cur);
                    BmSet(BakalMainRules2.Target, cur.Id);
                    BakalObjAct(b, 4);
                    Emit("BakalCarrier", cur.Position, 0, cur.Id);
                }

                return;
            }

            var c = BkPlayer(o[b + BakalObjRules.OOwner]);

            if (act == 4)
            {
                if (c == null || c.Hp <= 0 || c.Departed || !BakalBossInMap)
                {
                    BakalObjKill(b);
                    return;
                }

                BkObjSetPx(b, BakalPx(c.Position));
                o[b + BakalObjRules.ORoom] = c.RoomId;

                if (e > o[b + BakalObjRules.ONext] + 700)
                {
                    o[b + BakalObjRules.ONext] += 1000;
                    int col = -1;

                    for (int i = 0; i < BakalObjRules.Cap; i++)
                    {
                        if (o[i * BakalObjRules.Stride] == BakalMainRules3.Colosseum2)
                        {
                            col = i;
                        }
                    }

                    if (col >= 0 && (c.RoomId != BossRoomId || BkDist(BakalPx(c.Position), BkObjPx(col * BakalObjRules.Stride)) > 400))
                    {
                        BmHitPlayer(c, 200, "BakalColPenalty", 9044);
                    }
                }

                return;
            }

            if (act == 6)
            {
                if (c != null)
                {
                    BkObjSetPx(b, BakalPx(c.Position));
                    o[b + BakalObjRules.ORoom] = c.RoomId;
                }

                if ((int)(e / 500) != (int)((e - 1000f / 60f) / 500) || e < 20)
                {
                    var me = BkObjPx(b);

                    for (int i = 0; i < Players.Count; i++)
                    {
                        var p = Players[i];

                        if (p.Hp > 0 && p.RoomId == o[b + BakalObjRules.ORoom] && BkDist(BakalPx(p.Position), me) <= 150)
                        {
                            p.Invulnerable = Math.Max(p.Invulnerable, 1f);
                        }
                    }
                }
            }
        }

        void BakalMainObjectHitP2(int s, int b, int k, AttackZone zone, PlayerState owner, float dmg)
        {
            var o = BakalObj;

            switch (k)
            {
                case BakalMainRules3.PumpChecker:
                    {
                        // Activate only ON DAMAGE by the designated seat while it is this checker's turn -> +30 % move speed 5000 ms, manager Success
                        if (Bm(BmC0) != 11 || owner == null || Bm(BmC0 + 6) != 0)
                        {
                            return;
                        }

                        int g = o[b + BakalObjRules.OP0];

                        if (g != Bm(BmC0 + 4))
                        {
                            return;
                        }

                        int seat = BmPumpSeat();

                        if (seat < 0 || seat >= Players.Count || Players[seat].Id != owner.Id)
                        {
                            return;
                        }

                        BakalObjAct(b, 1);
                        BmSet(BakalMainRules2.PSpeedUntil + BmSlotOf(owner), TickIndex + BakalMsTicks(5000));
                        Emit("BakalPumpHit", BakalObjWorld(s), g, owner.Id);
                        BmSet(BmC0 + 4, Bm(BmC0 + 4) + 1);
                        BmSet(BmC0 + 5, seat + 1);

                        if (Bm(BmC0 + 4) < 8)
                        {
                            BmPumpNote();
                        }

                        return;
                    }
                case BakalMainRules3.WcmDummy:
                    // SOLO RULE: damage to the dummy counts toward the release goal
                    if (Bm(BmC0 + 11) == 1)
                    {
                        BmSet(BmC0 + 12, Bm(BmC0 + 12) + (int)Math.Round(dmg));
                    }

                    Emit("BakalDummyHit", BakalObjWorld(s), dmg, zone.OwnerId);
                    return;
            }
        }
    }
}
