#nullable disable
namespace DnfRaidDemo
{
    // 2026-12-12 은자 에르곤 극 -- the start / phase-change cinematics, sim side (user: "페이즈 전환 Incoming 시네마틱 exe분석해서 적용해야한다").
    //  the snapshot and the live display copy), so no new snapshot field (codec version unchanged).
    //
    //  Built here (engine-proven):
    //     guard / potion dropped (ErgonCinemaKeyFilter, the same filter as DragonPhaseKeyFilter). Windows (all players, the act's own frames):
    //       phase 1 Incoming_Extreme   f3 (6020 ms, T4 B4) .. f34 (9760 ms, T5 B6)
    //       phase 2 E121 (etc 121)     f18 (5830 ms, T0)   .. f57 (10190 ms, T1/T2/T4)
    //     The engine key 0x6c that SET ARROW KEY also adds is not mapped (meaning 미확인; spec PROJECT RULE 4: arrows only).
    //     only (no such tag in E121 / Last_PhaseShift). The sim has no one appendage list, so the deadlines of the player-held timed buffs are
    //     pushed one tick per suspended tick (ErgonSuspendAppendages: list there). Skill cool times are not appendages and keep running.
    //   - no invincibility (spec §0: no [SET UNBEATABLE] in the data, no "cinematic" condition in the engine's hit check).
    //  Phase 1 -> 2 (Last_PhaseShift f0 B0 SET ARROW KEY and B15 USABLE KEY RELEASE on the same frame: RELEASE wins, spec §0 / §2):
    //   USER DECISION 2026-12-12 ("원본대로면 잠구지않아도좋아"): the original's free movement -- RaidSimulation.ErgonP2.cs no longer freezes
    //   the players nor skips their tick during the shift.
    //  Not built: the phase-3 arrival (BackGround f49 player teleport 400/700/1000/1300 +- rr(-50,50), 386 +- rr(-20,20)): phase 3 does not
    //   exist in the sim (phase-2 HP 0 -> Victory).
    public static class ErgonCinemaRules
    {
        public const int IncomingLockFrom = 3, IncomingLockTo = 34; // Incoming_Extreme T4 B4 f3 SET ARROW KEY + SUSPEND ON / T5 B6 f34 RELEASE + SUSPEND OFF
        public const int E121LockFrom = 18, E121LockTo = 57; // etc_121 T0 f18 SET ARROW KEY / f57 RELEASE
    }

    public partial class RaidSimulation
    {
        // [ActFrom, ActTo) of the boss's current action on its own clock
        bool ErgonActWindow(int act, int fromFrame, int toFrame)
        {
            if (ErgonAiVar[ErgonRules.VAct] != act)
            {
                return false;
            }

            var d = ErgonRules.Get(act);

            if (d == null)
            {
                return false;
            }

            double e = ErgonActMs;
            return e >= d.Start[fromFrame] && e < d.Start[toFrame];
        }

        // USABLE KEY SET ARROW KEY window (client prediction runs the same code)
        public bool ErgonArrowOnly => IsErgon && Mode == EncounterMode.Fighting && Boss.Hp > 0
            && (ErgonFinalLocked // 2026-12-12 p3: 550 .. 5890 and 10000 .. 12000 (RaidSimulation.ErgonP3.cs)
                || ErgonActWindow(ErgonRules.ActIncoming, ErgonCinemaRules.IncomingLockFrom, ErgonCinemaRules.IncomingLockTo)
                || ErgonActWindow(ErgonP2Rules.ActE121, ErgonCinemaRules.E121LockFrom, ErgonCinemaRules.E121LockTo));

        // SUSPEND APPENDAGE USE TIMER ON window
        public bool ErgonAppendagesSuspended => IsErgon && Mode == EncounterMode.Fighting && Boss.Hp > 0
            && ErgonActWindow(ErgonRules.ActIncoming, ErgonCinemaRules.IncomingLockFrom, ErgonCinemaRules.IncomingLockTo);

        // the player input step: keep only the movement of the command (as DragonPhaseKeyFilter; run = the arrow keys' double tap stays)
        PlayerCommand ErgonCinemaKeyFilter(PlayerCommand c)
        {
            if (c == null || !ErgonArrowOnly)
            {
                return c;
            }

            var k = c.ShallowCopy();
            k.Basic = k.Dash = k.Jump = k.Guard = k.SpecialTap = k.TimingTap = k.Potion = k.SkillHold = k.EquipmentCommand = false;
            k.Skills = 0;
            k.MuseNote = 0;
            return k;
        }

        // Step, before the player loop: while suspended, every running player appendage keeps its remaining time
        void StepErgonCinema()
        {
            if (!ErgonAppendagesSuspended)
            {
                return;
            }

            foreach (var p in Players)
            {
                ErgonSuspendAppendages(p);
            }
        }

        // The player-held timed buffs / debuffs of the sim (tick deadlines are pushed by one tick, the one float countdown gets its step back).
        //  Covered: 점프 강화 JumpPowerUntilTick, Showtime, Muse power / speed, the Muse party buffs (tempo, awakening, rhapsody, speed, range,
        //  shield, heal + its next heal tick, resist, 오늘의 주인공), VP speed, set super armor / set buff / 허리케인 / 이기 open, element water /
        //  spell grants, VP Blood Boom pinch (seconds). Indefinite maintenance buffs (RaidMaintenanceBuffs) are left alone. Not covered (no
        //  player appendage in the sim, or the timers belong to summons / skills): cool times, summons (카잔), skill objects.
        void ErgonSuspendAppendages(PlayerState p)
        {
            int now = TickIndex;
            p.JumpPowerUntilTick = ErHold(p.JumpPowerUntilTick, now);
            p.ShowtimeUntilTick = ErHold(p.ShowtimeUntilTick, now);
            p.MusePowerUntilTick = ErHold(p.MusePowerUntilTick, now);
            p.MuseSpeedUntilTick = ErHold(p.MuseSpeedUntilTick, now);
            p.VpSpeedUntil = ErHold(p.VpSpeedUntil, now);
            p.SetSuperArmorUntil = ErHold(p.SetSuperArmorUntil, now);
            p.SetBuffUntil = ErHold(p.SetBuffUntil, now);
            p.SetHurricaneUntil = ErHold(p.SetHurricaneUntil, now);
            p.IkiOpenUntil = ErHold(p.IkiOpenUntil, now);
            p.ElWaterUntil = ErHold(p.ElWaterUntil, now);
            p.ElSpellUntil = ErHold(p.ElSpellUntil, now);

            var b = p.MuseBuffs;

            if (b != null)
            {
                b.TempoUntil = ErHold(b.TempoUntil, now);
                b.AwakeningUntil = ErHold(b.AwakeningUntil, now);
                b.RhapsodyUntil = ErHold(b.RhapsodyUntil, now);
                b.SpeedUntil = ErHold(b.SpeedUntil, now);
                b.RangeUntil = ErHold(b.RangeUntil, now);
                b.ShieldUntil = ErHold(b.ShieldUntil, now);
                b.HealUntil = ErHold(b.HealUntil, now);
                b.NextHealTick = b.HealUntil > now ? ErHold(b.NextHealTick, now) : b.NextHealTick;
                b.ResistUntil = ErHold(b.ResistUntil, now);
                b.MainStarUntil = ErHold(b.MainStarUntil, now);
            }

            if (p.VpPinchTime > 0f)
            {
                p.VpPinchTime += FixedStep; // the player loop's Down() takes it back this tick
            }
        }

        static int ErHold(int until, int now) => until > now && !RaidMaintenanceBuffs.IsIndefinite(until) && until < int.MaxValue - 1 ? until + 1 : until;
    }
}
