#nullable disable
using System;
namespace DnfRaidDemo
{
    // 2026-11-22 BAKAL-VARIETY round 1 (Research/BAKAL-VARIETY-ROUND1-20261122.md; user approved "나벨과 같은 방식"): Bakal's neutralize gauge.
    //   [hitstun resistance] 100, [neutralize info] [hp percent gauge] 150.0 [gauge recovery time] 20000 [destroy gauge increase rate] 1.75
    //   [allow damage state info] 0 15000.
    // How the Nabel line reads its own [neutralize info] (RaidSimulation.cs DamageBoss, v121; NabelNeutralizeScale in RaidSimulation.AnimaAi.cs):
    //   gauge = [hp percent gauge] % of max HP in dealt damage (after the element multiplier), x [destroy gauge increase rate] per break,
    //   the break count capped at 8; a full gauge starts BeginStagger (3.5 s). [gauge recovery time] and [allow damage state info] are not used
    //   by the Nabel line, so they are not used here either (미적용, same as Nabel).
    // 프로젝트 해석 (marked):
    //   * Bakal uses the same formula with its own values: Boss.Stagger += 100 x damage / (MaxHp x 1.5 x 1.75^breaks). No x6 depletion rate
    //     (that is the dragons' project rule, RaidSimulation.Dragons.cs, unchanged).
    //   * the break count lives in NabelNeutralizeCount (the Nabel field; Nabel resets it per encounter / phase because each Nabel phase is a
    //     new monster with new HP). Bakal phase 2 is the same bakal.mob monster on the same HP bar, so round 1 did not reset the count at phase 2; with
    //     the gauge scale (2026-11-22, section 6) phase 2 starts its own count like each Nabel phase (BeginPhaseTwo) -- otherwise phase 2
    //     never broke in the harness. Reset also when the Bakal fight is created (ResetState).
    //   * the parry bonus (v94: 18 / gauge scale) divides by Bakal's whole gauge size here, as the Nabel line divides by its whole gauge (100 %).
    //   * BeginStagger itself (3.5 s, pattern cancel, the protected meteor / charge volleys) is unchanged.
    public partial class RaidSimulation
    {
        public const float BakalGaugePercent = 150f, BakalGaugeIncrease = 1.75f; // bakal.mob [neutralize info]
                                                                                 // 프로젝트 해석 (user-approved 2026-11-22, Q1 answer (b) "Hp는 여기서 줄이면 더 줄어들거같은데. 전자가 더 맞을거같아"): with the gauge at
                                                                                 //  150 % of max HP Bakal never broke (HP locks reset the gauge on every leave). Dealt damage counts x BakalNeutralizeGaugeScale toward
                                                                                 //  the gauge, the dragons' GaugeDepletionRate precedent (DragonRules, x6). Not original data. Value from the harness full-run
                                                                                 //  (Research/BAKAL-VARIETY-ROUND1-20261122.md section 6).
        public const float BakalNeutralizeGaugeScale = 12f; // tried x6 / x12 / x18 / x24 (section 6): x6 left 0-1 breaks per phase, x12 = 2 + 1
        /// <summary>Bakal is the boss (outside the dragons' rooms in the Bakal raid).</summary>
        public bool BakalNeutralizeGauge => IsBakalContent && !InDragonBossRoom; // IsBakalContent: not Nabel / training / 깨어난 숲
        /// <summary>Bakal's gauge size in max-HP units: 1.5 x 1.75^breaks (breaks capped at 8 like NabelNeutralizeScale).</summary>
        public float BakalNeutralizeScale => BakalGaugePercent / 100f * (float)Math.Pow(
            BakalGaugeIncrease,
            Math.Min(8, NabelNeutralizeCount));
        /// <summary>The divisor of the v94 parry bonus: Nabel's scale, Bakal's gauge, 1 for the dragons (as before: their count was always 0).</summary>
        float ParryNeutralizeScale => IsNabel ? NabelNeutralizeScale : BakalNeutralizeGauge ? BakalNeutralizeScale : IsErgon ? ErgonNeutralizeScale : 1f; // 2026-12-11 Ergon (ErgonNeutralize.cs)
    }
}
