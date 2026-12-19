#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-01 Bakal ORIGINAL rebuild, stage 3: the shared machinery of the 11 original main patterns (the per-pattern code is in
    //  RaidSimulation.BakalMainsP1.cs / BakalMainsP2.cs, the pattern objects in BakalMainObjects.cs).
    //  Source: Research/bakal-patterns-20261130/MAIN-PATTERNS-INVENTORY.md (proc.act triggers / behaviours, 3a / 3b), the dumps under
    //  Research/bakal-patterns-20261130/dump/, String 7 / 8 texts Research/bakal-patterns-20261130/strings/bakal-strings.txt
    //  State: int[] BakalMainVar (snapshot v84, Clone deep copy, DawnRaidTransport copy) + BakalObj kinds 22.. (BakalMainObjects.cs).
    //  What the client reads (UI, original resources): the screen TARGET CASTING gauge (CastStart / CastLen / CastText / CastFace / CastKind),
    //   the NUMBERSET value (NumOn / NumVal), the NOTICE (MonsterCutscene banner + String 7 text, NoticeText / NoticeTick), the operator
    //   dialog (String 8, DialogText / DialogTick), each player's own casting gauge (soul looting / fireball target, P*Cast*), the buffs.
    //  Readings (marked in the code, listed in the handoff):
    //   * FINAL DAMAGE APPENDAGE [SET BUFF VALUE] 135 -> the player's damage x 1.35 (user decision 2026-12-01; was x2.35 from the text below)
    //     <7::Bakal_damage_bonus> "데미지 135% 증가" (engine unit 미확인; the text is what the player is told).
    //   * Bakal APPENDAGE DAMAGE REDUCE -90 % (groggy) for 60000 ms -> Bakal takes x1.9 damage for 60 s (nothing removes it; literal).
    //   * TARGET CASTING (the boss's screen gauge) runs beside the boss's actions (Bakal keeps fighting under Action_Pattern_n = the same tree
    //     as Action_Normal); its expiry runs its NEXT BEHAVIOR at once (interrupting the running action); state-0 triggers wait for idle.
    //   * WHICH PLAYER = Bakal's room only (inventory 0.1); MOVE MAP pulls = room (1,1) centre +-50 / 60 +- 25 px, IMPROVED INVINCIBLE 2000.
    //   * GATE ENABLE OFF closes that door of that room only (travel from that room through that side is refused).
    public static class BakalMainRules2
    {
        public const int VarLen = 176;
        // common slots
        public const int Step = 0,
            StepTick = 1,
            CastStart = 2,
            CastLen = 3,
            CastText = 4,
            CastFace = 5,
            CastKind = 6,
            NumOn = 7,
            NumVal = 8,
            NumKind = 9,
            NoticeText = 10,
            NoticeTick = 11,
         DialogText = 12,
            DialogTick = 13,
            Gates = 14,
            Result = 15,
            BmC0 = 16 /* ..31 scratch counters */,
            GroggyUntil = 32,
            Color1 = 33,
            Color2 = 34,
            Target = 37,
            Atk = 39,
         PCastStart = 40,
            PCastLen = 44,
            PCastText = 48,
            PDmgUntil = 52,
            PDmgRate = 56,
            PFeverUntil = 60,
            PSpeedUntil = 64,
            PEmblem = 68,
            PFlag = 72,
         BmS0 = 80 /* ..127 pattern scratch */,
            Started = 128,
            Succeeded = 129,
            Failed = 130,
            PerAtkResult = 131 /* ..150: (phase-1)*10 + slot index -> 1 success / 2 fail */,
         CastNext = 151,
            IncTimer = 152,
            MeteoCount = 153,
            MeteoTimer = 154,
            SummonTimer = 155,
            DummyHp = 156,
            DummyMax = 157,
            DummyX = 158,
            DummyY = 159,
            DummyRoom = 160,
         DummyOwner = 161,
            CloneLook = 162,
            LastNoticeAtk = 163,
         // 2026-12-07 the original [BAKAL PATHGATE] colour / mode and the per-player 'BAKAL PATHGATE APPENDAGE' (bit = player id); they outlive
         //  the mains (BmStart keeps them). Slot 164 = BakalMainRules4.FbSelect. Same int[176] array -> no snapshot change (v84 layout).
         PathGate = 165,
            PathGateMode = 166,
            PgAppend = 167;
        public const int PgRed = 1, PgYellow = 2, PgGreen = 3;   // 0 = not set yet (read as closed, as RED / YELLOW)
        public const int PgMapMode = 1, PgDungeonMode = 2;
        public const int CastScreen = 1, CastReverse = 2;
        public const int NumSouls = 1, NumBeads = 2, NumTargets = 3, NumCounter = 4, NumPump = 5;
        public const float FinalDamageRate = 1.35f; // 135 -> x1.35 (user 2026-12-01: "×1.35로")
        public const float GroggyTakenRate = 1.9f;  // DAMAGE REDUCE -90 % (header reading)
        public const int GroggyMs = 15000, GroggyAppendMs = 60000, BuffMs = 60000;
        public static readonly string[] Texts ={
   "",                                         // 0
   "용의 영혼","얼마나 버틸지 두고보지.","그래, 이 정도도 해주지 못하면 안 되지.","상대할 가치조차 없구나!",            // 1 Pattern_1_Name, 2 Pattern_1, 3 1Success, 4 1Fail
   "용의 투기장","나약한 놈들은 필요없다.","흠.. 제법이구나!","네놈도 보잘 것 없구나 크하하하!",                  // 5..8 Pattern_2*
   "용의 낙인","약한 자들은 뭉치려 드는 법.","봐줄 만하구나!",                                                 // 9 Pattern_3_Name, 10 Pattern_3, 11 3Finish
   "업화의 불꽃","업화를 피해 달아나 보아라.","흠, 예상밖이군.","너희에게 업화를 하사하마!",                      // 12..15 Pattern_4*
   "화마의 불꽃","너희들을 시험해보겠다!","호오, 제법이군!","하하하! 어리석은 녀석들!",                         // 16..19 Pattern_5*
   "크크.. 예상밖이군.","데미지 135% 증가","누가 나를 상대하겠는가?","영혼 회수 중..","화마의 불길",             // 20 Groggy, 21 damage_bonus, 22 select_unit, 23 SoulLooting, 24 BigFireCasting
   "데미지 %d%증가",                                                                                           // 25 Hard_Success_Moment (shown with 135)
   "폭룡왕의 규율에 따라라!","폭룡왕의 규율","재밌군, 재미있어!","크하하하! 폭룡왕 앞에 무릎 꿇어라!",           // 26 2Phase_Colosseum, 27 _Casting, 28 ColosseumSuccess, 29 ColosseumFail
   "자, 종말의 시작이다!","먼지로 돌아가라!",                                                                   // 30 2Phase_Find_Pattern, 31 _Find_PatternFinish
   "불길 속에서 폭룡왕을 맞이해라!","아직 천 년은 이르구나!!","불의 숨결","%d초간 데미지 %d% 증가",               // 32 FarBreath, 33 FarBreath_end, 34 Farbreath_count, 35 FarBreath_buff
   "경배하라, 폭룡왕의 힘을!","한 줌의 재가 되어라!","크하하핫! 날카롭구나.","제한 시간","이동속도 30% 증가",       // 36 Pump_Start, 37 Fatality, 38 Pump_Success, 39 DDR_1, 40 SpeedUp
   "그래, 더욱 더 날카로워져라!","연단된 칼날","데미지 %d% 증가","각성기 제외 쿨타임 초기화",                     // 41 FeverPattern, 42 Fever_Duration, 43 FeverTime_02, 44 FeverTime_03
   "쓸어주마!","잿더미가 되어라!","남은 체력",                                                                 // 45 MapWildCannon, 46 WCM_Casting, 47 WCM_HP
   "크하하! 날카롭군!",                                                                                        // 48 2PhaseGroggy
   // String 8 operator hints (Bakal_OperatorName is not in the Bakal* key range -> drawn without a title)
   "바칼의 제물이 되려는 자들이 몰려왔군요.\n바칼의 힘이 되기 전에 모두 처치해야 합니다.",                     // 49 HintPattern1
   "젠장,\n중앙의 동료를 도울 방법을 찾아야 합니다!",                                                          // 50 HintPattern2
   "상공에서 고온의 물질이 접근중입니다.\n이건... 운석...!? 피할 방법을 찾아야 해요!",                         // 51 HintPattern3
   "외곽에서 알 수 없는 불씨를 감지했습니다.\n쉽게 넘어가선 안될 것 같습니다.",                                // 52 HintPattern4
   "외곽에 불꽃이 다수 생성되었습니다.\n탐색이 필요합니다!",                                                   // 53 HintPattern5
   "바칼의 수하들이 몰려들고 있습니다.\n방해하기 전에 저지해야 합니다!",                                       // 54 HintPattern2_2
   "나의 불꽃을 파괴할 수 없다!"                                                                               // 55 Pattern_5_Fire_Ball
  };

        public static string Text(int i) => i > 0 && i < Texts.Length ? Texts[i] : "";
    }

    public partial class RaidSimulation
    {
        public int[] BakalMainVar = new int[BakalMainRules2.VarLen];

        int Bm(int k) => BakalMainVar[k];

        void BmSet(int k, int v) => BakalMainVar[k] = v;
        public int BakalMainActive => BkM(BakalMainRules.MActive);

        public int BakalMainStat(int k) => BakalMainVar[k];
        public bool BakalMainRunning => BakalAiActive && BkM(BakalMainRules.MActive) >= 0;

        void ClearBakalMainVar()
        {
            Array.Clear(BakalMainVar, 0, BakalMainVar.Length);
            BakalMainVar[BakalMainRules2.Target] = -1;
            BakalMainVar[BakalMainRules2.DummyOwner] = -1;
        }

        int BmSlotOf(PlayerState p)
        {
            int i = Players.IndexOf(p);
            return i < 0 ? 0 : Math.Min(3, i);
        }

        // ---- UI state ----
        void BmCast(int ms, int text, int face = -1, int kind = BakalMainRules2.CastScreen)
        {
            BmSet(BakalMainRules2.CastStart, TickIndex);
            BmSet(BakalMainRules2.CastLen, ms);
            BmSet(BakalMainRules2.CastText, text);
            BmSet(BakalMainRules2.CastFace, face);
            BmSet(BakalMainRules2.CastKind, kind);
        }

        void BmCastCancel()
        {
            BmSet(BakalMainRules2.CastKind, 0);
            BmSet(BakalMainRules2.CastLen, 0);
        }

        bool BmCastDone => Bm(BakalMainRules2.CastKind) != 0
            && TickIndex >= Bm(BakalMainRules2.CastStart) + BakalMsTicks(Bm(BakalMainRules2.CastLen));

        void BmNum(int kind, int value)
        {
            BmSet(BakalMainRules2.NumOn, 1);
            BmSet(BakalMainRules2.NumKind, kind);
            BmSet(BakalMainRules2.NumVal, value);
        }

        void BmNumEnd()
        {
            BmSet(BakalMainRules2.NumOn, 0);
        }

        void BmNotice(int text)
        {
            BmSet(BakalMainRules2.NoticeText, text);
            BmSet(BakalMainRules2.NoticeTick, TickIndex);
            Emit("BakalNotice", Boss.Position, text, -1);
        }

        void BmDialog(int text)
        {
            BmSet(BakalMainRules2.DialogText, text);
            BmSet(BakalMainRules2.DialogTick, TickIndex);
        }

        void BmPCast(PlayerState p, int ms, int text)
        {
            int k = BmSlotOf(p);
            BmSet(BakalMainRules2.PCastStart + k, TickIndex);
            BmSet(BakalMainRules2.PCastLen + k, ms);
            BmSet(BakalMainRules2.PCastText + k, text);
        }

        void BmPCastEnd(PlayerState p)
        {
            int k = BmSlotOf(p);
            BmSet(BakalMainRules2.PCastLen + k, 0);
        }

        public bool BakalPersonalCast(int seat, out float frac, out int text)
        {
            frac = 0;
            text = 0;

            if (seat < 0 || seat > 3)
            {
                return false;
            }

            int len = Bm(BakalMainRules2.PCastLen + seat);

            if (len <= 0)
            {
                return false;
            }

            frac = Mathf.Clamp((TickIndex - Bm(BakalMainRules2.PCastStart + seat)) * 1000f / 60f / len, 0f, 1f);
            text = Bm(BakalMainRules2.PCastText + seat);
            return true;
        }

        // ---- player effects ----
        // FINAL DAMAGE APPENDAGE 135 / 60000 ms (header reading); the larger factor of the Bakal buffs counts (one appendage type)
        void BmFinalDamage(PlayerState p, int ms)
        {
            if (p == null)
            {
                return;
            }

            int k = BmSlotOf(p);
            BmSet(BakalMainRules2.PDmgUntil + k, TickIndex + BakalMsTicks(ms));
            BmSet(BakalMainRules2.PDmgRate + k, 0);
            Emit("BakalDamageBuff", p.Position, ms, p.Id);
        }

        void BmFinalDamageOff(PlayerState p)
        {
            if (p == null)
            {
                return;
            }

            BmSet(BakalMainRules2.PDmgUntil + BmSlotOf(p), 0);
        }

        // Fever 'INCREASE DAMAGE' RATE 60 (BakalMainsP2.cs) multiplies on top (another appendage type)
        public float BakalMainDamage(PlayerState p)
        {
            if (p == null || IsNabel)
            {
                return 1f;
            }

            int k = BmSlotOf(p);
            float r = 1f;

            if (TickIndex < Bm(BakalMainRules2.PDmgUntil + k))
            {
                int rate = Bm(BakalMainRules2.PDmgRate + k);
                r *= rate > 0 ? rate / 100f : BakalMainRules2.FinalDamageRate;
            } // PDmgRate 0 = the mains' 135 (x1.35); 165 = fever DamageSoul (BakalMainsP2Rooms.cs)
            if (TickIndex < Bm(BakalMainRules2.PFeverUntil + k))
            {
                r *= 1.6f;
            }

            return r;
        }

        public bool BakalFinalDamageOn(int seat) => seat >= 0 && seat < 4 && TickIndex < Bm(BakalMainRules2.PDmgUntil + seat);

        // Pump checker hit: +30 % move speed 5000 ms
        float BakalMainSpeed(PlayerState p) => p != null && !IsNabel && TickIndex < Bm(BakalMainRules2.PSpeedUntil + BmSlotOf(p))
            ? 1.3f
            : 1f;
        // groggy appendage: Bakal takes x1.9 for 60 s
        // 2026-12-03 project rule (RaidBalance.BakalBreakRule): break window = dragon neutralize or Bakal groggy appendage
        public bool BakalBreakWindow => !IsNabel && (DragonVulnerable || !InDragonBossRoom && TickIndex < Bm(BakalMainRules2.GroggyUntil));

        float BakalBreakRate => !RaidBalance.BakalBreakRule || !IsBakalContent // 수련의 방: the sandbag takes 100 %; 2026-12-11 Ergon too (no break rule)
            ? 1f
            : BakalBreakWindow ? RaidBalance.BakalBreakBonusRate : RaidBalance.BakalOutsideBreakRate;

        float BakalMainTakenRate => BakalBreakRate * (!IsNabel && !InDragonBossRoom && TickIndex < Bm(BakalMainRules2.GroggyUntil)
            ? BakalMainRules2.GroggyTakenRate
            : 1f) * BmFeverTaken; // stage 4: fever -30 % (BakalMainsP2Rooms.cs)
        /// <summary>2026-12-03 HUD (user: "옆에 저 수치가 받는 피해 퍼센테이지"): the boss's damage-taken multiplier from the boss-side terms of DamageBoss
        ///  (Nabel neutralize / stagger 1.3, Nabel boss rate, dragon vulnerable, 공략 가속, Bakal break / groggy / fever); per-player (Hismar berserk) and element terms excluded.
        ///  2026-12-05: the Nabel terms were added so it is the same product as the damage line in RaidSimulation.cs (DamageBoss).</summary>
        public float BossTakenRateHud => (NabelMechanicVulnerable
            ? NabelVulnerableRate
            : Boss.StaggerTime > 0f ? 1.3f : 1f) * NabelBossDamageTakenRate * (DragonVulnerable
                ? DragonRules.VulnRate
                : 1f) * BakalAccelRate * BakalMainTakenRate * SkasaMazeTaken * SpzMainTaken * ErgonTakenRate; // 2026-12-09 restore round 7; 2026-12-11 Ergon neutralize

        // ---- rooms ----
        // gates: bit room*4 + dir (0 up, 1 down, 2 left, 3 right)
        static int BmGateBit(int room, int dx, int dy) => room * 4 + (dy < 0 ? 0 : dy > 0 ? 1 : dx < 0 ? 2 : 3);

        void BmGate(int room, int dx, int dy, bool open)
        {
            int b = BmGateBit(room, dx, dy);
            int m = Bm(BakalMainRules2.Gates);
            m = open ? m & ~(1 << b) : m | (1 << b);
            BmSet(BakalMainRules2.Gates, m);
        }

        public bool BakalGateClosed(int room, int dx, int dy) => !IsNabel
            && room >= 0
            && room < 9
            && (Bm(BakalMainRules2.Gates) & (1 << BmGateBit(room, dx, dy))) != 0;
        // ---- 2026-12-07 [BAKAL PATHGATE] colour + 'BAKAL PATHGATE APPENDAGE' (user decision 2026-12-07 "Leaving only needs a mark") ----
        //  Source (Research/bakal-patterns-20261130/dump, every [BAKAL PATHGATE] / APPENDAGE line is set at its own place in the mains):
        //  * summonmeteotarget 109105641 base.act f0 gives its move parent [BAKAL PATHGATE APPENDAGE] 0 1, end.act f0 removes it
        //    (p1-objects-full.txt 7052 / 7095); beadmanager / beadmark_waitend give it to the bead carrier, beadmark_end removes it (447 / 953 / 586);
        //    the pulls of the mains REMOVE APPENDAGE 'BAKAL PATHGATE APPENDAGE' on every player (BmPgStrip).
        //  * PROJECT RULE (user 2026-12-07, the colours' engine meaning is 미확인 -- inventory 4.3): GREEN = everyone may walk out of Bakal's room;
        //    YELLOW, RED (and 0 = not set) = only a player holding the appendage may walk out of the room Bakal is in. Walking into Bakal's room and
        //    every other door are not limited by this (the GATE ENABLE bits, BakalGateClosed, stay as they are). MAP / DUNGEON MODE is stored only.
        //  * The appendage is read as "the bit was given AND its giver still exists" (an active mark, OAct < 2, or the bead mark): the givers' end
        //    actions remove it at their frame 0, so the bit is set at the grant and cleared by the strips only.
        public int BakalPathGate => Bm(BakalMainRules2.PathGate);
        public int BakalPathGateMode => Bm(BakalMainRules2.PathGateMode);

        void BmPathGate(int colour, bool dungeonMode = false)
        {
            BmSet(BakalMainRules2.PathGate, colour);
            BmSet(BakalMainRules2.PathGateMode, dungeonMode ? BakalMainRules2.PgDungeonMode : BakalMainRules2.PgMapMode);
        }

        void BmPgGive(int id)
        {
            if (id >= 0 && id < 31)
            {
                BmSet(BakalMainRules2.PgAppend, Bm(BakalMainRules2.PgAppend) | (1 << id));
            }
        }

        void BmPgStrip()
        {
            BmSet(BakalMainRules2.PgAppend, 0);
        } // REMOVE APPENDAGE 'BAKAL PATHGATE APPENDAGE' on every player of the pull
        bool BkHasBeadMark(int id)
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == BakalMainRules3.BeadMark && BakalObj[b + BakalObjRules.OOwner] == id)
                {
                    return true;
                }
            }

            return false;
        }

        public bool BakalHasPathgateAppendage(int id) => id >= 0
            && id < 31
            && (Bm(BakalMainRules2.PgAppend) & (1 << id)) != 0
            && (BkHasMark(id) || BkHasBeadMark(id));
        // the rule is live while the original Bakal AI fights in his room (not the prelude / route / dragons / legacy patterns / a dead Bakal)
        bool BakalLeaveRuleOn => RoomsEnabled && BakalAiActive;
        /// <summary>May this player walk out of room <paramref name="from"/> through side (dx, dy) under the Bakal path gate? Shared by the
        ///  server's room travel (RaidSimulation.Rooms.cs UpdateRoomTravel), the client's door check (RoomTravelFade.DoorOpen) and the squad bots.</summary>
        public bool BakalCanLeave(int playerId, int from, int dx, int dy)
        {
            if (IsNabel || !BakalLeaveRuleOn || from != BossRoomId || NeighborRoom(from, dx, dy) < 0)
            {
                return true;
            }

            if (Bm(BakalMainRules2.PathGate) == BakalMainRules2.PgGreen)
            {
                return true;
            }

            return BakalHasPathgateAppendage(playerId);
        }
        /// <summary>Bakal 3 x 3 doors: the gate of that side is open (GATE ENABLE) and the path gate lets this player out.</summary>
        public bool BakalDoorPassable(int playerId, int from, int dx, int dy) => !BakalGateClosed(from, dx, dy)
            && BakalCanLeave(playerId, from, dx, dy);

        // the 4 doors of the neighbours toward (1,1): (1,0) DOWN, (0,1) RIGHT, (2,1) LEFT, (1,2) UP
        void BmCloseSideDoors(bool open)
        {
            BmGate(1, 0, 1, open);
            BmGate(3, 1, 0, open);
            BmGate(5, -1, 0, open);
            BmGate(7, 0, -1, open);
        }

        // MOVE MAP (IS FORCE) to a room at room-local map px + IMPROVED INVINCIBLE ms
        void BmMoveMap(PlayerState p, int room, float lx, float ly, int invMs)
        {
            if (p == null)
            {
                return;
            }

            p.RoomId = room;
            p.RoomChangedTick = TickIndex;
            lx = Mathf.Clamp(lx, -BakalObjRules.RoomHalfXPx + 20, BakalObjRules.RoomHalfXPx - 20);
            ly = Mathf.Clamp(ly, -BakalObjRules.RoomHalfYPx + 8, BakalObjRules.RoomHalfYPx - 8);
            p.Position = ClampPosition(BakalWorld(lx, ly));
            p.DashTime = 0;

            if (invMs > 0)
            {
                p.Invulnerable = Math.Max(p.Invulnerable, invMs / 1000f);
            }

            Emit("BakalMoveMap", p.Position, room, p.Id);
        }

        // every player outside Bakal's room -> (1,1) centre (MP*_1 frame 7 / MP*_2 pulls): MOVE MAP 1 1 'c_x + (r(100)-50)' 'c_y + 60 + (r(50)-25)', inv 2000
        void BmPullAll(bool alsoSameRoom)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];

                if (p.Departed)
                {
                    continue;
                }

                if (p.RoomId == BossRoomId && !alsoSameRoom)
                {
                    continue;
                }

                BmMoveMap(p, BossRoomId, BkLr(0, 100) - 50, 60 + BkLr(0, 50) - 25, 2000);
            }
        }

        // the 8 side-room dummies 109105647 (BakalAi2.cs SideDummyX / Y)
        Vector2 BmDummyPx(int room) => new Vector2(SideDummyX[room], SideDummyY[room]);

        // n distinct random side rooms (0..8 without 4)
        // n distinct random rooms of the 3 x 3 grid other than Bakal's (2026-12-01 stage 4: Bakal's current room; (1,1) / (1,5) until he moves)
        int BmRandomSideRooms(int n, int[] outRooms)
        {
            int me = BossRoomId < 9 ? BossRoomId : BossRoom, used = 1 << me, k = 0;

            for (; k < n && k < 8; k++)
            {
                int r;

                do
                {
                    r = (int)(NextRandom() % 8u);

                    if (r >= me)
                    {
                        r++;
                    }
                } while ((used & (1 << r)) != 0);

                used |= 1 << r;
                outRooms[k] = r;
            }

            return k;
        }
        readonly int[] bmRooms = new int[8];

        PlayerState BmRandomAlive(bool bossRoomOnly, int exceptId = -1)
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp > 0 && !q.Departed && q.Id != exceptId && (!bossRoomOnly || q.RoomId == BossRoomId))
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

                if (q.Hp > 0 && !q.Departed && q.Id != exceptId && (!bossRoomOnly || q.RoomId == BossRoomId))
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

        int BmAliveCount()
        {
            int n = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Hp > 0 && !Players[i].Departed)
                {
                    n++;
                }
            }

            return n;
        }

        // summonmeteotarget 109105641 on `count` random living players without a mark (ARG bottom delay); anyRoom: candidates from every room
        void BmMarks(int count, int bottomMs, int delayMs, bool anyRoom)
        {
            int n = 0;
            int[] ids = new int[4];

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp <= 0 || q.Departed || (!anyRoom && q.RoomId != BossRoomId) || BkHasMark(q.Id))
                {
                    continue;
                }

                if (n < 4)
                {
                    ids[n++] = q.Id;
                }
            }

            for (int k = 0; k < count && n > 0; k++)
            {
                int j = (int)(NextRandom() % (uint)n);
                int id = ids[j];
                ids[j] = ids[--n];
                var p = BkPlayer(id);
                int s = BakalObjSpawn(BakalObjRules.Mark, p.RoomId, 0, 0, 0, 1, bottomMs, delayMs);

                if (s < 0)
                {
                    continue;
                }

                var q = BakalPx(p.Position);
                int b = s * BakalObjRules.Stride;
                BakalObj[b + BakalObjRules.OOwner] = id;
                BakalObj[b + BakalObjRules.OX] = (int)Math.Round(q.x * BakalObjRules.Fx);
                BakalObj[b + BakalObjRules.OY] = (int)Math.Round(q.y * BakalObjRules.Fx);
                BmPgGive(id); // summonmeteotarget base.act f0: [BAKAL PATHGATE APPENDAGE] 0 1 on the move parent
                Emit("BakalMarked", p.Position, 0, id);
            }
        }

        // existing CastMeteo marks / meteors end (the mains' ON SET ACTION: 641 642 669 670 -> SET CUSTOM ACTION end)
        void BmEndMeteors()
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;
                int k = BakalObj[b];

                if (k == BakalObjRules.Mark && BakalObj[b + BakalObjRules.OAct] < 2)
                {
                    BakalObjAct(b, 2);
                }
                else if (k == BakalObjRules.Meteor)
                {
                    BakalObjKill(b);
                }
            }
        }

        void BmKillKinds(int k0, int k1)
        {
            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;
                int k = BakalObj[b];

                if (k >= k0 && k <= k1)
                {
                    BakalObjKill(b);
                }
            }
        }

        int BmCountKind(int kind, int act = -1)
        {
            int n = 0;

            for (int i = 0; i < BakalObjRules.Cap; i++)
            {
                int b = i * BakalObjRules.Stride;

                if (BakalObj[b] == kind && (act < 0 || BakalObj[b + BakalObjRules.OAct] == act))
                {
                    n++;
                }
            }

            return n;
        }

        // ---- main life cycle ----
        // start a built main (scheduler): its first action = the attack slot's def
        void BmStart(int ph, int atk)
        {
            int keepC1 = Bm(BakalMainRules2.Color1),
                keepC2 = Bm(BakalMainRules2.Color2),
                st = Bm(BakalMainRules2.Started),
                sc = Bm(BakalMainRules2.Succeeded),
                fl = Bm(BakalMainRules2.Failed);
            int[] keepRes = new int[20];
            Array.Copy(BakalMainVar, BakalMainRules2.PerAtkResult, keepRes, 0, 20);
            int[] keepBuff = new int[20];
            Array.Copy(BakalMainVar, BakalMainRules2.PDmgUntil, keepBuff, 0, 20); // buffs outlive the pattern
            int groggy = Bm(BakalMainRules2.GroggyUntil), fbSel = Bm(BakalMainRules4.FbSelect);
            int pg = Bm(BakalMainRules2.PathGate), pgMode = Bm(BakalMainRules2.PathGateMode), pgApp = Bm(BakalMainRules2.PgAppend);
            ClearBakalMainVar();
            BmSet(BakalMainRules4.FbSelect, fbSel); // farbreath_select persists (P2-FARBREATH-SPEC 1.2)
            BmSet(BakalMainRules2.PathGate, pg);
            BmSet(BakalMainRules2.PathGateMode, pgMode);
            BmSet(BakalMainRules2.PgAppend, pgApp); // the path gate is changed only by its own lines
            BmSet(BakalMainRules2.Color1, keepC1);
            BmSet(BakalMainRules2.Color2, keepC2);
            BmSet(BakalMainRules2.Started, st + 1);
            BmSet(BakalMainRules2.Succeeded, sc);
            BmSet(BakalMainRules2.Failed, fl);
            Array.Copy(keepRes, 0, BakalMainVar, BakalMainRules2.PerAtkResult, 20);
            Array.Copy(keepBuff, 0, BakalMainVar, BakalMainRules2.PDmgUntil, 20);
            BmSet(BakalMainRules2.GroggyUntil, groggy);
            BmSet(BakalMainRules2.Atk, atk);
            BmSet(BakalMainRules2.StepTick, TickIndex);
            BkMSet(BakalMainRules.MActive, atk);
            BkMSet(BakalMainRules.MNext, 0);
            var d = BakalAiRules.SlotDef(ph, atk);
            Emit("BakalMainStart", Boss.Position, ph * 100 + atk, -1);
            EndBakalAct();

            if (d != null)
            {
                BeginBakalAct(d, BakalTarget());
            }
        }

        // result: 1 success, 2 fail (counted once per main)
        void BmResult(int r)
        {
            if (Bm(BakalMainRules2.Result) != 0 || BkM(BakalMainRules.MActive) < 0)
            {
                return;
            }

            BmSet(BakalMainRules2.Result, r);

            if (r == 1)
            {
                BmSet(BakalMainRules2.Succeeded, Bm(BakalMainRules2.Succeeded) + 1);
            }
            else
            {
                BmSet(BakalMainRules2.Failed, Bm(BakalMainRules2.Failed) + 1);
            }

            int ph = Boss.Phase == 2 ? 2 : 1,
                atk = Bm(BakalMainRules2.Atk),
                idx = Array.IndexOf(
                ph == 2 ? BakalMainRules.Deck2 : BakalMainRules.Deck1,
                atk);

            if (atk == BakalMainRules.WildCannonMap && ph == 2)
            {
                idx = 5;
            }

            if (idx >= 0)
            {
                BmSet(BakalMainRules2.PerAtkResult + (ph - 1) * 10 + idx, r);
            }

            Emit(r == 1 ? "BakalMainSuccess" : "BakalMainFail", Boss.Position, ph * 100 + atk, -1);
        }

        public int BakalMainResultOf(int phase, int deckIndex) => BakalMainVar[BakalMainRules2.PerAtkResult + (phase - 1) * 10 + deckIndex];

        // T13 / T15 ON (phase 1) / P-T4 / P-T11 ON (phase 2): the 15 s meteor loop restarts and the next main is 65 s (40 s for WildCannonMap) away
        void BmEnd()
        {
            int ph = Boss.Phase == 2 ? 2 : 1;
            BkMSet(BakalMainRules.MActive, -1);
            BmCastCancel();
            BmNumEnd();
            BmSet(BakalMainRules2.Gates, 0);

            for (int k = 0; k < 4; k++)
            {
                BmSet(BakalMainRules2.PCastLen + k, 0);
            }

            bool wcm = ph == 2 && BkM(BakalMainRules.MCount) >= 2;
            BkMSet(BakalMainRules.MNext, TickIndex + BakalMsTicks(wcm ? BakalMainRules.WildCannonMapGapMs : BakalMainRules.MainGapMs));
            BakalAiVar[BakalAiRules.VCastNext] = TickIndex + BakalMsTicks(BakalMainRules.CastMeteoMs);
            Emit("BakalMainEnd", Boss.Position, ph * 100 + Bm(BakalMainRules2.Atk), -1);
        }

        // Groggy_1 -> Groggy_1_2 (phase 1, etc 13 / 14) / Etc_Groggy_1 (phase 2, etc 28): 15 s TARGET CASTING, -90 % for 60 s, then BmEnd
        void BmGroggy()
        {
            int ph = Boss.Phase == 2 ? 2 : 1;
            BmSet(BakalMainRules2.GroggyUntil, TickIndex + BakalMsTicks(BakalMainRules2.GroggyAppendMs));
            BakalChain(ph == 2 ? 2128 : 1113);
        }

        // per tick (after UpdateBakalObjects): the running main's proc triggers that do not need an idle Bakal
        void UpdateBakalMain()
        {
            // PROJECT RULE (the route): leaving Bakal for a dragon room (the HP lock) aborts a running main without a result -- its objects are
            //  cleared with the room (BakalObjects.cs) and the 65 s gap restarts on the return (the original fight never leaves Bakal's dungeon)
            //  2026-12-01 fix: the main's running Bakal action ends with it -- before, an action that only the main's state advances (PumpPattern_2
            //  2118 waits for the pump manager, 2119 for the clear flag) stayed in BakalAiVar, and on the return Bakal stood in it for good
            //  (2p full-run: Hismar killed during PumpPattern -> Bakal phase 2 frozen ~750 s, the raid timed out)
            if (!IsNabel && !BakalBossHere && BkM(BakalMainRules.MActive) >= 0)
            {
                Emit("BakalMainAbort", Boss.Position, BkM(BakalMainRules.MActive), -1);
                BmEnd();
                BmSet(BakalMainRules2.Atk, 0);
                Array.Clear(BakalMainVar, BmC0, 16);
                EndBakalAct();
                return;
            } // scratch counters BmC0..+15 cleared as BmStart does
            if (!BakalAiActive)
            {
                return;
            }

            int atk = BkM(BakalMainRules.MActive);

            if (atk < 0)
            {
                return;
            }

            if (Boss.Phase == 2)
            {
                UpdateBakalMainP2(atk);
            }
            else
            {
                UpdateBakalMainP1(atk);
            }
        }

        // the running main's state-0 triggers (Bakal idle): true = an action started
        bool UpdateBakalMainIdle()
        {
            int atk = BkM(BakalMainRules.MActive);

            if (atk < 0)
            {
                return false;
            }

            return Boss.Phase == 2 ? UpdateBakalMainIdleP2(atk) : UpdateBakalMainIdleP1(atk);
        }

        // per-action scripts of the main actions (called from BakalScript)
        bool BakalMainScript(BakalActDef d, float ms, float prev, float cms, float cprev)
        {
            if (d.Id == 1114 || d.Id == 2128)
            { // groggy hold: TARGET CASTING 15000 -> stand (T13 / T15 or P-T4 / P-T11)
                if (BmF(d, 0, cms))
                {
                    BmCast(BakalMainRules2.GroggyMs, d.Id == 2128 ? 48 : 20, -1, BakalMainRules2.CastScreen);
                }

                if (ms >= BakalMainRules2.GroggyMs)
                {
                    if (d.Id == 2128)
                    {
                        BmPathGate(BakalMainRules2.PgYellow); // p2 etc_groggy_1: endTimer + 15000 <= dungeonTime -> YELLOW (p2-actions-full.txt 11120)
                    }

                    EndBakalAct();
                    BmEnd();
                    return true;
                }

                return false;
            }

            return Boss.Phase == 2 ? BakalMainScriptP2(d, ms, prev, cms, cprev) : BakalMainScriptP1(d, ms, prev, cms, cprev);
        }

        // player attack zones against the pattern objects that take damage (soldiers, prisons, fireballs, pump checkers, the WildCannonMap dummy)
        void DamageBakalMainTargets(AttackZone zone)
        {
            if (!zone.FromPlayer || IsNabel || InDragonBossRoom || !BakalBossHere)
            {
                return;
            }

            var o = BakalObj;

            for (int s = 0; s < BakalObjRules.Cap; s++)
            {
                int b = s * BakalObjRules.Stride;
                int k = o[b];

                if (!BakalMainRules3.Hittable(k))
                {
                    continue;
                }

                if (o[b + BakalObjRules.ORoom] != zone.RoomId)
                {
                    continue;
                }

                int hid = -5000 - s;
                var at = BakalObjWorld(s);

                if (HasHit(zone, hid) || !PlayerZoneHits(zone, hid, at, BakalMainRules3.Half(k)))
                {
                    continue;
                }

                MarkHit(zone, hid);
                var owner = BkPlayer(zone.OwnerId);
                float dmg = PartyAdjustedDamage(zone.Damage, owner, zone);
                BakalMainObjectHit(s, b, k, zone, owner, dmg);
            }
        }
    }
}
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // QA / tests: start a built main of the current phase now (false = not built / no Bakal fight)
        public bool ForceBakalMain(int atk)
        {
            if (!BakalAiActive)
            {
                return false;
            }

            int ph = Boss.Phase == 2 ? 2 : 1;

            if (!BakalMainRules.Built(ph, atk))
            {
                return false;
            }

            if (BakalAiVar[BakalAiRules.VPhaseInit] != Boss.Phase)
            {
                UpdateBakalAi();
            }

            BmStart(ph, atk);
            return true;
        }
    }
}
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // [FRAME] n once per action; frames >= 31 (the VOnce mask is 31 bits) use the custom once-bits 20.. of VOnce2
        bool BmF(BakalActDef d, int f, float cms) => f < 31
            ? BkF(d, f, cms)
            : BkE(20 + Math.Min(10, f - 31), cms >= MonsterPoseClips.MsBeforeFrame(d.Handle, f));
    }
}
