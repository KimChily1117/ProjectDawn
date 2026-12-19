using System.Collections.Generic;
using System.Linq;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // PROJECT RULE: an Ergon party wipe with no coins gets a new attempt at the current
        // opponent. Keep the encounter, server clock and consumable ledger. WipeDeadlineTick
        // and the revive edge already travel through snapshots, rollback and replay.
        public const int ErgonRetryTicks = 30 * 60;
        public bool ErgonRetryPending => IsErgon && Mode == EncounterMode.Fighting &&
            ReviveCharges == 0 && WipeDeadlineTick > 0;

        void StepErgonRetry(IReadOnlyList<PlayerCommand> commands)
        {
            Elapsed += FixedStep;
            if (TickIndex >= WipeDeadlineTick || Elapsed >= TimeLimit ||
                !Players.Any(p => !p.Departed && !p.Disconnected))
            {
                WipeDeadlineTick = 0;
                End(EncounterMode.Defeat);
                return;
            }

            // A late input for the previous coin must not automatically accept a retry.
            if (TickIndex < WipeDeadlineTick - ErgonRetryTicks + 30 || commands == null) return;
            foreach (var cmd in commands)
            {
                if (cmd == null || !cmd.Revive || (uint)cmd.PlayerId >= (uint)Players.Count) continue;
                var seat = Players[cmd.PlayerId];
                if (seat.Departed || seat.Disconnected || seat.Hp > 0) continue;
                RestartErgonPhase();
                return;
            }
        }

        void RestartErgonPhase()
        {
            int phase = ErgonPhaseNow;
            WipeDeadlineTick = 0;
            ReviveCharges = 3;
            Zones.Clear();
            Events.Clear();
            _hitTargets.Clear();
            CancelBossProgram();
            CancelBossAction();
            Boss.Stagger = Boss.StaggerTime = Boss.AttackTime = Boss.TransitionTime = 0;
            PendingPattern = -1;
            PendingPatternTick = 0;
            _patternRemaining = 1.1f;

            for (int i = 0; i < Players.Count; i++)
            {
                var old = Players[i];
                if (old.Departed) continue;
                var p = new PlayerState
                {
                    Id = old.Id, Job = old.Job, Name = old.Name, Look = old.Look,
                    Disconnected = old.Disconnected, RoomId = old.RoomId,
                    PhysicalAttack = old.PhysicalAttack, EquipmentDefence = old.EquipmentDefence,
                    MoveSpeedScale = old.MoveSpeedScale, AttackSpeedScale = old.AttackSpeedScale,
                    CastSpeedScale = old.CastSpeedScale, FarmGear = old.FarmGear,
                    PcSetId = old.PcSetId, PcWeaponId = old.PcWeaponId, ElEnchant = old.ElEnchant,
                    SkillVp = old.SkillVp, VpLoaded = old.VpLoaded, ActionSequence = old.ActionSequence,
                    Cubes = old.Cubes, PotionCharges = old.PotionCharges, NextPotionTick = old.NextPotionTick,
                    MaxHp = old.MaxHp, MaxMp = old.MaxMp
                };
                if (PcLoadout) RaidPcLoadout.Apply(p);
                p.Hp = p.MaxHp;
                p.Mp = p.MaxMp;
                if (AutoBuffs && p.Job == CharacterJob.Berserker)
                {
                    p.FrenzyTime = SkillBook.Get(SkillId.Frenzy).BuffSeconds;
                    p.BerserkTime = SkillBook.Get(SkillId.Berserk).BuffSeconds;
                }
                Players[i] = p;
                System.Array.Clear(_inputBuffers[i], 0, _inputBuffers[i].Length);
                _lastBasicTimes[i] = float.NegativeInfinity;
                _lastBasicFrenzy[i] = _runBlocked[i] = false;
            }
            if (phase == 3) PlaceErgonPhase3();
            else if (phase == 2)
            {
                PlaceErgonPhase2Direct();
            }
            else
            {
                System.Array.Clear(ErgonP2Var, 0, ErgonP2Var.Length);
                float limit = TimeLimit;
                PlaceErgonRoom();
                TimeLimit = limit;
                Boss.MaxHp = Boss.Hp = ErgonBossHp();
            }
            Emit("ErgonRetry", Boss.Position, phase, -1);
        }

        // Phase 2 without the room before it (a retry, a continued run): no dungeon transfer, no 10.2 s still.
        void PlaceErgonPhase2Direct()
        {
            PlaceErgonPhase2();
            ErgonP2Var[ErgonP2Rules.PArrive] = 0;
            ErgonAiVar[ErgonRules.VInit] = 1;
            ErgonP2ProcStart();
            ErgonP2Var[ErgonP2Rules.PIncoming] = 1;
            ErgonChain(ErgonP2Rules.ActE121);
        }

        // A run continued after a retreat starts in the dungeon of its phase (legionsystem.cos: each phase is its own dungeon). Call it
        // before the first tick, after the loadouts: the boss HP depends on the party.
        public void StartErgonAt(int phase)
        {
            if (!IsErgon || TickIndex != 0) return;
            if (phase == 2) PlaceErgonPhase2Direct();
            else if (phase == 3) PlaceErgonPhase3();
        }

        void ApplyRevives(IReadOnlyList<PlayerCommand> commands)
        {
            // These are server-admitted inputs with a validated host proposal. Slot order
            // deterministically arbitrates simultaneous requests for the last charge.
            if (Mode != EncounterMode.Fighting || Elapsed >= TimeLimit || (Boss.Hp <= 0 && !(IsNabel && NabelCorridor)))
            {
                return; // v68: the mob room has no boss HP
            }

            if (WipeDeadlineTick > 0 && TickIndex >= WipeDeadlineTick)
            {
                return;
            }

            foreach (var p in Players.OrderBy(p => p.Id))
            {
                if (ReviveCharges <= 0)
                {
                    break;
                }

                if (p.Hp > 0 || p.Departed || p.Disconnected || !commands.Any(c => c.PlayerId == p.Id && c.Revive))
                {
                    continue;
                }

                ReviveCharges--;
                p.Hp = p.MaxHp * .5f;
                p.Invulnerable = 3f;
                p.StunTime = p.AttackTime = p.DashTime = p.LungeTime = p.LungeDelay = 0;
                p.JumpHeight = p.JumpVelocity = 0;
                p.SkillLeapAge = -1;
                p.Running = false;
                p.ActionDuration = p.ActionElapsed = 0;
                p.ActiveSkill = SkillId.Basic;
                p.MotionSkill = SkillId.Basic;
                System.Array.Clear(_inputBuffers[p.Id], 0, _inputBuffers[p.Id].Length);
                _runBlocked[p.Id] = false;
                WipeDeadlineTick = 0;
                Emit("Revive", p.Position, p.Hp, p.Id);
                HismarBerserkReset(p); // 2026-12-03 ON REBIRTH: RESET COUNT 100 (RaidSimulation.HismarBerserk.cs)
                SkasaMazeRevived(p); // 2026-12-09 restore round 7: Skasa breath CHARACTER REVIVE POS IN EACH MAP (RaidSimulation.SkasaMaze.cs)
                HismarRcRevived(p); // round 22: Hismar's CHARACTER REVIVE POS IN EACH MAP (RaidSimulation.HismarRoarCenter.cs)
            }
        }
    }
}
