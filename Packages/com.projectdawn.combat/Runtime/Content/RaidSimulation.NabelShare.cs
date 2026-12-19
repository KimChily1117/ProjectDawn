#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-06 12-player Nabel, 꿈의 간섭 ORIGINAL MODE (user correction 2026-12-06: "패턴 진행중인 파티에 진입시에는 패턴을 같이 수행하진 않아.
    //  독립적으로 패턴 진행하고 피통만 공유해서 죽이면 끝남." -- design Docs/architecture/alliance-12p-20261206.md section 3-2).
    // ORIGINAL DATA: every Nabel raid boss .mob (nabel_1phase, engravedanima_1phase / _2phase, engravedeldirh, theprototype) has
    //  [hp share monster group] 5 (Research/nabel-ai-20261111/anima-eldir-mob-dump.txt, nabel-p1-20261121/p1-core-dump.txt); the raid
    //  dungeons have [limit party count] 4 (nabel-source-20261109/raid-dgn-dump.txt). The Bakal shared dungeons carry the same tag (3) and
    //  are built as separate party instances sharing HP (RaidSimulation.AllianceShare.cs). Field mobs carry no share tag.
    // PROJECT MAPPING: each party keeps its own room / simulation with its own pattern timeline, seats and objects. One boss form = one
    //  shared monster m = stage * 2 + (form - 1) (0/1 Anima 1/2, 2/3 Eldir / prototype, 4/5 Nabel 1/2). Each party's OWN damage on m is
    //  counted here in ppm of its own max HP (so the per-party HP tables stay as calibrated: the boss HP is the party's own, no multiplier);
    //  the server alliance sums the other parties' ppm (RaidAllianceSession.NabelShareReport) and schedules it into this simulation's
    //  replay timeline (EncounterEngine.ScheduleNabelShare): a finalized tick is never rewritten.
    //  * in m's boss room the not yet applied part comes off the boss here; 0 = the form dies here through the normal flow (form 1 ->
    //    the party's own transition, form 2 -> stage clear / Nabel victory);
    //  * the stage's LAST form at 0 ("죽이면 끝남"): a party still in the first form ends the stage at once; a party not in that boss room
    //    gets the battlefield cleared (Nabel: victory) -- the boss is dead for everyone;
    //  * a form met again (retreat, late entry) starts at the shared HP left.
    //  RaidObjectGate (etcpassiveobject/raidobjectgate/raidobjectgate.obj, [contents hard code gate] ARTIFICIAL_GOD_DUNGEON_GATE with the confirm
    //  strings ArtificialGod_DungeonGate_Confirm / ArtificialGod_Interfere_Confirm); with the interfere buff and another party in that
    //  dungeon the map plays Glitch_Bg_00.ani (map_action_0.act) and the boss skips its long incoming (isMyPartyDungeonEnterWithInterfere).
    //  Here (user 2026-12-07: "잡몹은 존재하지않고 ... 포탈 ... 간섭 공격대 스킬을 쓰면 입장 가능"): during 꿈의 간섭 the board sends the party
    //  to a boss battlefield another party holds as an APPROACH room -- no mobs, the gate open (NabelInterfereApproach); the gate there only
    //  answers the interfere confirm (server: RequestInterfere -> confirm window -> EncounterEngine.ScheduleInterfereEntry -> ApplyInterfereEntry):
    //  straight into this party's OWN boss room, own pattern timeline from the start, boss HP shared. No mob-room branch.
    // NabelShare layout (snapshot v96; v97 adds [20] / [21]): [0] on, [1..6] others' ppm, [7..12] others' ppm applied here, [13..18] own ppm,
    //  [19] joined field + 1, [20] nabel_2phase incoming_second start tick + 1 (0 = none), [21] its notice pick rr(1,2)
    //  (RaidSimulation.NabelIncomingSecond.cs).
    // 1..4 players / joint mode: [0] stays 0 and nothing here runs.
    public partial class RaidSimulation
    {
        public const int NabelShareLen = 22,
            NabelShareLenV96 = 20,
            NabelShareMonsters = 6,
            NabelShareJoined = 19,
            NabelShareInc2Tick = 20,
            NabelShareInc2Pick = 21;
        public int[] NabelShare = new int[NabelShareLen];
        public bool NabelShareOn => IsNabel && NabelShare != null && NabelShare.Length == NabelShareLen && NabelShare[0] != 0;

        public static int NabelShareMonster(int stage, int form) => stage < 0 || stage > 2 ? -1 : stage * 2 + (form >= 2 ? 1 : 0);

        public int NabelOthersPpm(int m) => NabelShareOn && m >= 0 && m < NabelShareMonsters ? NabelShare[1 + m] : 0;

        public int NabelAppliedPpm(int m) => NabelShareOn && m >= 0 && m < NabelShareMonsters ? NabelShare[7 + m] : 0;

        public int NabelOwnPpm(int m) => NabelShareOn && m >= 0 && m < NabelShareMonsters ? NabelShare[13 + m] : 0;

        public int NabelSharedLeftPpm(int m) => Math.Max(0, AlliancePpm - NabelOwnPpm(m) - NabelOthersPpm(m));
        public int NabelJoinedField => NabelShareOn ? NabelShare[NabelShareJoined] - 1 : -1;

        public void EnableNabelShare()
        {
            if (NabelShare == null || NabelShare.Length != NabelShareLen)
            {
                NabelShare = new int[NabelShareLen];
            }

            if (IsNabel)
            {
                NabelShare[0] = 1;
            }
        }

        // engine-scheduled (replay timeline): the other parties' ppm per monster, monotone
        public void SetNabelShare(int[] othersPpm)
        {
            if (!NabelShareOn || othersPpm == null)
            {
                return;
            }

            for (int m = 0; m < NabelShareMonsters && m < othersPpm.Length; m++)
            {
                NabelShare[1 + m] = Math.Max(NabelShare[1 + m], Math.Max(0, Math.Min(AlliancePpm, othersPpm[m])));
            }
        }

        public int[] NabelOwnShare
        {
            get
            {
                var r = new int[NabelShareMonsters];

                for (int m = 0; m < r.Length; m++)
                {
                    r[m] = NabelOwnPpm(m);
                }

                return r;
            }
        }

        // the boss form this party fights now (-1: none)
        public int NabelShareMonsterHere
        {
            get
            {
                if (!IsNabel
                    || NabelCorridor
                    || NabelInCamp
                    || NabelLocation < 0
                    || !NabelFieldIsBoss(NabelLocation)
                    || NabelFieldBossStage(NabelLocation) != NabelStage)
                {
                    return -1;
                }

                return NabelShareMonster(NabelStage, NabelBossPhase);
            }
        }

        bool NabelStageKilled(int stage)
        {
            int last = NabelShareMonster(stage, 2);
            return NabelOwnPpm(last) + NabelOthersPpm(last) >= AlliancePpm;
        }

        int NabelBossHpPpm() => Boss.MaxHp <= 0f
            ? 0
            : RaidHp.CeilPpm(Boss.Hp, Boss.MaxHp, AlliancePpm); // 2026-12-11 exact integer ppm (integer HP)

        void SetNabelBossPpm(int ppm)
        {
            Boss.Hp = Math.Max(0L, RaidHp.ShareFloor(Boss.MaxHp, ppm, AlliancePpm)); // 2026-12-11 integer HP: the floor share, so NabelBossHpPpm reads ppm back exactly
        }

        // one tick, before the step's own logic (RaidSimulation.Step)
        void UpdateNabelShare()
        {
            if (!NabelShareOn || Mode != EncounterMode.Fighting)
            {
                return;
            }

            if (NabelJoinedField >= 0 && NabelLocation != NabelJoinedField)
            {
                NabelShare[NabelShareJoined] = 0; // the joined battlefield was left
            }

            UpdateInterfereApproach();

            // the boss of a stage died in another party's dungeon: the battlefield is cleared here too (the party is not in that boss room)
            for (int s = 0; s < 3; s++)
            {
                int f = NabelBossField(s);

                if (f < 0 || NabelFieldCleared(f) || !NabelStageKilled(s))
                {
                    continue;
                }

                if (NabelShareMonsterHere >= 0 && NabelStage == s)
                {
                    continue; // handled below in the room
                }

                if (s == 2)
                {
                    Emit("NabelSharedKill", Vector2.zero, NabelShareMonster(s, 2), -1);
                    End(EncounterMode.Victory);
                    return;
                }

                NabelFieldClearedMask |= 1 << f;
                Emit("NabelSharedKill", Vector2.zero, NabelShareMonster(s, 2), -1);
            }

            int m = NabelShareMonsterHere;

            if (m < 0)
            {
                return;
            }

            int own = NabelShare[13 + m], applied = NabelShare[7 + m];
            int expected = Math.Max(0, AlliancePpm - own - applied), hp = NabelBossHpPpm();

            if (hp < expected && !NabelStageKilled(NabelStage))
            {
                NabelShare[13 + m] = own = Math.Min(
                    AlliancePpm,
                    own + expected - hp); // this party's own hits (the killing hit too: counted before CheckEnd)
            }

            if (NabelPhaseTransitionActive || NabelPhaseTransitionStartTick >= 0 && NabelBossPhase == 1 || Boss.Hp <= 0f)
            {
                return;
            }

            if (NabelBossPhase == 1 && NabelStageKilled(NabelStage))
            { // the last form already died elsewhere: the stage ends here at once
                NabelBossPhase = 2;
                Boss.Hp = 0;
                Emit("NabelSharedKill", Boss.Position, NabelShareMonster(NabelStage, 2), -1);
                return; // CheckEnd: stage clear / victory
            }

            if (hp > expected + 2)
            {
                SetNabelBossPpm(expected);
                hp = expected;
            } // a form met again (refilled): it starts at the shared HP left
            int pending = NabelShare[1 + m] - applied;

            if (pending <= 0)
            {
                return;
            }

            NabelShare[7 + m] = applied + pending;
            int left = Math.Max(0, AlliancePpm - own - applied - pending);
            SetNabelBossPpm(left);

            if (left <= 0)
            {
                Boss.Hp = 0;
                Emit("NabelSharedKill", Boss.Position, m, -1);
            } // CheckEnd: the form's normal death (transition / clear / victory)
        }

        // 꿈의 간섭 approach: board travel during 꿈의 간섭 to a BOSS battlefield another party holds -> its field room without mobs, gate open
        public bool NabelInterfereApproach(int field)
        {
            if (!NabelShareOn
                || !RaidBuffInterfereActive
                || field < 0
                || field >= NabelFieldCount
                || !NabelFieldIsBoss(field)
                || !NabelFieldOpen(field))
            {
                return false;
            }

            NabelShare[NabelShareJoined] = field + 1;
            BeginNabelFieldRoom(field);
            Emit("InterfereApproach", NabelGatePoint, field, -1);
            Emit("NabelTravel", Vector2.zero, field, -1);
            return true;
        }

        // this party's boss room was entered through 꿈의 간섭 (isMyPartyDungeonEnterWithInterfere() of the original scripts)
        public bool NabelEnteredWithInterfere => NabelShareOn
            && NabelJoinedField >= 0
            && NabelLocation == NabelJoinedField
            && !NabelCorridor;

        public bool NabelInInterfereApproach => NabelShareOn
            && NabelJoinedField >= 0
            && NabelLocation == NabelJoinedField
            && NabelCorridor
            && !NabelBossRoomCleared;

        // the interfere confirm at the gate (server-scheduled after the window): a seat in the gate circle -> this party's own boss room
        public bool ApplyInterfereEntry(int field)
        {
            bool near = false;

            foreach (var p in Players)
            {
                if (NabelNearGate(p))
                {
                    near = true;
                    break;
                }
            }

            if (!NabelInInterfereApproach
                || field != NabelJoinedField
                || Mode != EncounterMode.Fighting
                || !RaidBuffInterfereActive
                || NabelTransition
                || NabelPhaseTransitionActive
                || !near)
            {
                Emit("InterfereEntryRefused", Vector2.zero, field, -1);
                return false;
            }

            NabelCorridorNext = NabelFieldBossStage(field);
            EnterNextNabelEncounter(new Vector2(1, 0));
            Emit("InterfereEntry", NabelGatePoint, field, NabelStage);
            return true;
        }

        // 꿈의 간섭 ran out before the confirm: the approach room closes, back to the base camp (no retreat penalty)
        void UpdateInterfereApproach()
        {
            if (!NabelInInterfereApproach || RaidBuffInterfereActive || NabelTransition)
            {
                return;
            }

            NabelShare[NabelShareJoined] = 0;
            BeginNabelCamp();
            Emit("InterfereApproachExpired", Vector2.zero, NabelLocation, -1);
        }
    }
}
