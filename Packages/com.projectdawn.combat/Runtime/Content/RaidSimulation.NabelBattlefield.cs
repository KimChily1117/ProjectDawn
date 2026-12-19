#nullable disable
using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v71 (user, source raid layout): the Nabel raid is played from a base camp and a battlefield situation board.
    // The party opens the board (Insert/N), right-clicks a battlefield and confirms to teleport there; a cleared
    // battlefield lets the party pick the next one on the board, and retreating returns everyone to the base camp.
    // The board is the source's 7x7 isometric grid (rows A..G, columns 1..7). Battlefield cells follow the source
    // screenshot; which named boss sits where and the clear rewards are Dawn assignments.
    public partial class RaidSimulation
    {
        public const int NabelCampField = -1;
        public static readonly string[] NabelFieldCell = { "B1", "B5", "B7", "D4", "F1", "E6", "F3", "F5", "F7" };
        // >=100: named boss stage (100+stage); otherwise a mob battlefield (the number was the v66 roster index; its mobs are NabelFieldMobs since v97).
        public static readonly int[] NabelFieldKind = { 100, 0, 2, 102, 1, 101, 2, 0, 1 };
        public const int NabelRewardDamage = 0, NabelRewardHeal = 1, NabelRewardBossHp = 2, NabelRewardRevive = 3, NabelRewardNone = -1;
        public static readonly int[] NabelFieldReward =
        {
            NabelRewardNone,
            NabelRewardDamage,
            NabelRewardDamage,
            NabelRewardNone,
            NabelRewardHeal,
            NabelRewardNone,
            NabelRewardBossHp,
            NabelRewardRevive,
            NabelRewardHeal
        };
        public static int NabelFieldCount => NabelFieldCell.Length;

        public static int NabelFieldColumn(int f) => NabelFieldCell[f][1] - '1';

        public static int NabelFieldRow(int f) => NabelFieldCell[f][0] - 'A';

        public static bool NabelFieldIsBoss(int f) => NabelFieldKind[f] >= 100;

        public static int NabelFieldBossStage(int f) => NabelFieldKind[f] - 100;

        public static int NabelBossField(int stage) => Array.IndexOf(NabelFieldKind, 100 + stage);

        public static string NabelRewardText(int r) => r == NabelRewardDamage
            ? "처치 시 공격대 강화 (피해 +25%, 최대 2)"
            : r == NabelRewardHeal
                ? "처치 시 파티 회복"
                : r == NabelRewardBossHp ? "처치 시 네임드 체력 -5%" : r == NabelRewardRevive ? "처치 시 부활 횟수 +1" : "";
        public int NabelLocation = NabelCampField, NabelFieldClearedMask, NabelRaidDamageStacks, NabelBossWeakenStacks;
        public bool NabelInCamp => IsNabel && NabelLocation == NabelCampField;

        public bool NabelFieldCleared(int f) => (NabelFieldClearedMask & (1 << f)) != 0;

        // Nabel's own battlefield opens once Anima and Eldir are both down (Dawn rule).
        public bool NabelFieldOpen(int f)
        {
            if (f < 0 || f >= NabelFieldCount || NabelFieldCleared(f))
            {
                return false;
            }

            if (NabelFieldIsBoss(f) && NabelFieldBossStage(f) == 2)
            {
                return NabelFieldCleared(NabelBossField(0)) && NabelFieldCleared(NabelBossField(1));
            }

            return true;
        }

        // Travel is allowed from the camp or from a battlefield that is already cleared (never mid-fight).
        public bool NabelCanTravel => IsNabel && Mode == EncounterMode.Fighting && !NabelTransition && !NabelPhaseTransitionActive &&
         !NabelReturning && (NabelInCamp || NabelGateOpen || (NabelLocation >= 0 && NabelFieldCleared(NabelLocation)) || (NabelLocation == NabelPlainCell && NabelCorridorClearTick >= 0));

        // v118 (user 2026-11-11: "한번 입장하면 다시는 클릭으로 입장불가능. 그래야 잡몹이 이유가 있음"): the board's click travel only
        //  works from the base camp. Inside the field the party walks from room to room through the portals.
        public bool NabelBoardTravelOpen => NabelCanTravel
            && (NabelInCamp || RaidBuffInterfereActive)
            && !NabelRetreatLocked; // 2026-11-20: 꿈의 간섭 opens the board from the field (RaidSimulation.RaidBuffs.cs)
                                    // v119 (user 2026-11-11: "후퇴에 대한 패널티가 존재해야함 10초 행동 불가같은. 반복되면 가중치 부여"): a retreat locks the
                                    //  whole party's actions. User 2026-11-11 (later): "후퇴 후 10초 35초 45초 같이 횟수에 따른 패널티 부여" -> 1st 10 s, 2nd 35 s,
                                    //  3rd 45 s. Not given by the user: the 4th retreat onwards, taken here as +10 s each (55, 65 ...).
        public static readonly int[] NabelRetreatPenaltySeconds = { 10, 35, 45 };

        public static int NabelRetreatPenaltyFor(int count)
        {
            var t = NabelRetreatPenaltySeconds;
            return count <= 0 ? 0 : count <= t.Length ? t[count - 1] : t[t.Length - 1] + 10 * (count - t.Length);
        }
        public int NabelRetreatCount, NabelRetreatLockUntil;
        public bool NabelRetreatLocked => IsNabel && TickIndex < NabelRetreatLockUntil;
        public float NabelRetreatLockSeconds => NabelRetreatLocked ? (NabelRetreatLockUntil - TickIndex) * FixedStep : 0;
        // 2026-11-20 USER DECISION ("하나당 25프로 그리고 2마리까지만 제한"): 공격대 강화 = +25 % per cleared elite battlefield, at most 2 stacks
        //  (project values; was +10 % unlimited). It is a separate factor of the hit (NabelRaidDamageMultiplier x NabelClashDamageMultiplier), so it
        //  MULTIPLIES with the attack-rate buffs (drone +65 % / T20 +30 % / 수호자의 염원 +20 %, of which only the largest counts): 1.5 x 1.65 = 2.475.
        public const float NabelRaidDamageStep = .25f;
        public const int NabelRaidDamageMaxStacks = 2;

        public float NabelRaidDamageMultiplier => IsNabel
            ? 1f + NabelRaidDamageStep * Math.Min(NabelRaidDamageStacks, NabelRaidDamageMaxStacks)
            : 1f;

        void BeginNabelCamp()
        {
            ClearNabelMechanic();
            Zones.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1e6f;
            AnimaScreenOpenerTick = -1;
            NabelCorridor = true;
            NabelBossRoomCleared = false;
            NabelLocation = NabelCampField;
            NabelCorridorClearTick = TickIndex;
            NabelCorridorStartTick = TickIndex;
            Boss.Position = new Vector2(40, 0);
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0;

            foreach (var p in Players)
            {
                p.Position = new Vector2(-3 + p.Id * 1.6f, -.6f);
                p.RoomId = BossRoom;
                p.JumpHeight = p.JumpVelocity = 0;
                Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
            }

            Boss.PatternName = "베이스 캠프 · Insert/N 전장 상황판에서 전장을 선택";
            Emit("NabelCamp", Vector2.zero, 0, -1);
        }

        public bool NabelTravel(int field)
        {
            if (!NabelCanTravel || !NabelFieldOpen(field) || field == NabelLocation)
            {
                return false;
            }

            if (NabelFieldHeldByOther(field))
            {
                if (NabelInterfereApproach(field))
                {
                    return true; // 2026-12-06 original 꿈의 간섭: to the held boss field's gate, no mobs (RaidSimulation.NabelShare.cs)
                }

                Emit("NabelFieldHeldByOther", Vector2.zero, field, 0);
                return false;
            } // 2026-12-06 another party's dungeon (RaidSimulation.Interfere.cs)
            BeginNabelFieldRoom(field); // v97: every battlefield is a field room first; a boss waits behind its gate
            Emit("NabelTravel", Vector2.zero, field, -1);
            return true;
        }

        public bool NabelRetreat()
        {
            if (!IsNabel
                || Mode != EncounterMode.Fighting
                || NabelInCamp
                || NabelInNightmare
                || NabelTransition
                || NabelPhaseTransitionActive)
            {
                return false;
            }

            BeginNabelCamp();
            NabelRetreatCount++;
            NabelRetreatLockUntil = TickIndex + NabelRetreatPenaltyFor(NabelRetreatCount) * 60;
            BeginNabelNightmareRoom(); // 2026-11-20 round 2: the stay is its own room (original nightmare.dgn); the camp comes when the count ends (RaidSimulation.RaidBuffs.cs)
            Emit("NabelRetreat", Vector2.zero, NabelRetreatCount, -1);
            return true;
        }

        void CompleteNabelField()
        {
            if (NabelLocation < 0 || NabelFieldCleared(NabelLocation))
            {
                return;
            }

            NabelFieldClearedMask |= 1 << NabelLocation;
            int reward = NabelFieldReward[NabelLocation];

            if (reward == NabelRewardDamage)
            {
                NabelRaidDamageStacks = Math.Min(NabelRaidDamageMaxStacks, NabelRaidDamageStacks + 1);
            }
            else if (reward == NabelRewardBossHp)
            {
                NabelBossWeakenStacks++;
            }
            else if (reward == NabelRewardRevive)
            {
                ReviveCharges++;
            }
            else if (reward == NabelRewardHeal)
            {
                foreach (var p in Players)
                {
                    if (p.Hp > 0)
                    {
                        p.Hp = p.MaxHp;
                        p.Mp = p.MaxMp;
                    }
                }
            }

            Emit(
                "NabelFieldClear",
                Vector2.zero,
                NabelLocation,
                -1); // the reward follows from the battlefield (NabelFieldReward); it is not a player slot
        }

        void ApplyNabelTravelCommands(System.Collections.Generic.IReadOnlyList<PlayerCommand> commands)
        {
            if (!IsNabel)
            {
                return;
            }

            UpdateNabelNightmareRoom(); // 2026-11-20 the count is over: to the base camp before any board input
            NabelLeaveFieldHeldByOther(); // 2026-12-06 12p: two parties entered one battlefield within one alliance report -- the later one goes back
            if (commands == null)
            {
                return;
            }

            foreach (var c in commands.OrderBy(c => c.PlayerId))
            {
                if (c.NabelRetreat && NabelRetreat())
                {
                    return;
                }

                // v97: "travel" to the battlefield the party stands on = confirming its open gate
                if (c.NabelTravel >= 0 && c.NabelTravel == NabelLocation && NabelGateOpen)
                {
                    if (NabelEnterGate(c.PlayerId))
                    {
                        return;
                    }

                    continue;
                }

                if (c.NabelTravel >= 0 && NabelBoardTravelOpen && NabelTravel(c.NabelTravel))
                {
                    return;
                }
            }
        }
    }
}
