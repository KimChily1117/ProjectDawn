#nullable disable
using System;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-11 은자 에르곤 극 1페이즈 stage 2 -- the neutralize (Research/ergon-extreme-20261211/stage2/STAGE2.md §1; P1-SPEC §2 / §4,
    //  ergon_phase_1.mob [neutralize info], action/neutralize.act). Built the dragon way (RaidSimulation.Dragons.cs DragonGauge: own action,
    //  own recovery lock, own taken rate) with the Bakal gauge conversion; the Dawn 3.5 s project stagger (BeginStagger) never runs for Ergon.
    //  Data:
    //   - [hp percent gauge] 150, [destroy gauge increase rate] 1.5, [neutralize recovery time] 15 s;
    //   - Neutralize.act: BASE groggy.ani 120x5 15000 = 15600 ms; T0 f0 APPENDAGE 15000 PHYSICAL / MAGICAL DAMAGE REDUCE PERCENT RATE -35
    //     (= damage taken x1.35 for 15 s); T2 / T3 destroy the hidden monster and 53 passive kinds (all the built Ergon objects);
    //     T4 f0 pattern_state == 3 -> PROC T8 (ErgonRestPatternHook); the proc gates read [IS NEUTRALIZE RECOVERY STATE] FALSE.
    //  PROJECT RULES (flagged in STAGE2.md):
    //   - gauge per hit = the Bakal conversion: 100 x damage x BakalNeutralizeGaugeScale (12) / (MaxHp x 1.5 x 1.5^breaks) (the original per-skill
    //     neutralize values are 미확인, the same as for Nabel / Bakal);
    //   - recovery = 15000 ms from the break, read as a lock (the dragon reading of [neutralize recovery time]): no gauge gain, the proc gates
    //     stay closed; it ends inside the 15.6 s body;
    //   - a running pattern holds the gauge at 99.9 (user decision 2026-12-17; before: [UNINTERRUPTIBLE] actions only, the dragon rule) --
    //     the break waits for the first tick where the boss stands, walks or rests;
    //   - the parry bonus divides by the same scale (ParryNeutralizeScale);
    //   - the T3 destroy list is read as "every Ergon object" (warnings included); [allow damage state info] and the hold +25 % rule are not
    //     modelled (as Nabel / Bakal).
    public static class ErgonNeutralizeRules
    {
        public const float GaugePercent = 150f, GaugeIncrease = 1.5f, TakenRate = 1.35f;
        public const int RecoveryMs = 15000, VulnMs = 15000;
    }

    public partial class RaidSimulation
    {
        public float ErgonNeutralizeScale => ErgonNeutralizeRules.GaugePercent / 100f * (float)Math.Pow(ErgonNeutralizeRules.GaugeIncrease, ErgonAiVar[ErgonRules.VBreaks]);

        public bool ErgonNeutralized => IsErgon && (ErgonAiVar[ErgonRules.VAct] == ErgonP3Rules.ActNeutralize /* 2026-12-12 p3 */ || ErgonAiVar[ErgonRules.VAct] == ErgonRules.ActNeutralize || ErgonAiVar[ErgonRules.VAct] == ErgonP2Rules.ActNeutralize);

        public bool ErgonInRecovery => IsErgon && TickIndex < ErgonAiVar[ErgonRules.VRecoverUntil];

        public int ErgonBreaks => ErgonAiVar[ErgonRules.VBreaks];

        // damage taken multiplier (DamageBoss / BossTakenRateHud)
        public float ErgonTakenRate => ErgonPhase3 ? ErgonFinalTakenRate /* 2026-12-12 p3: +15 % appendage 0, +20 % Neutralize.act, added */ : IsErgon && TickIndex < ErgonAiVar[ErgonRules.VVulnUntil] ? (ErgonPhaseNow >= 2 ? ErgonP2Rules.TakenRate : ErgonNeutralizeRules.TakenRate) * ErgonP2MainTakenRate : ErgonP2MainTakenRate; // 2026-12-12 stage 3: E151 +40 % (RaidSimulation.ErgonP2Mains.cs) // 2026-12-12 phase 2 -60.5

        bool ErgonActHolds
        {
            get
            {
                if (ErgonGiant) return true; // 2026-12-12 p2 giant: no neutralize gauge during E20 .. E21
                int act = ErgonAiVar[ErgonRules.VAct];
                var d = ErgonRules.Get(act);
                if (d != null && d.Hold) return true;

                // USER DECISION 2026-12-17 ("무력화가 패턴중에는 터지지않도록"): every pattern holds the gauge, not only the [UNINTERRUPTIBLE]
                //  acts. Free = the boss stands, walks or rests. ErgonHeldBreak fires the waiting break before the next pattern is picked.
                if (act >= 0 && act != ErgonRules.ActRest && act != ErgonRules.ActRestShort
                    && act != ErgonP3Rules.ActStay && act != ErgonP3Rules.ActMove) return true;
                var q = ErgonP2Var;
                if (ErgonPhase3) return q[ErgonP3Rules.PExOn] != 0 || q[ErgonP3Rules.PExSlot] != 0;
                return ErgonPhase2 && (ErgonMiddleSlot != 0 || q[ErgonP2Rules.PMainDuring] != 0 || q[ErgonP2Rules.PPunishing] != 0);
            }
        }

        // DamageBoss (in place of the Dawn gauge): elementDamage = the hit after the element multiplier (the Bakal input)
        void ErgonGauge(float elementDamage)
        {
            if (Boss.Hp <= 0 || ErgonNeutralized || ErgonInRecovery || ErgonAiVar[ErgonRules.VInit] == 0)
            {
                Boss.Stagger = 0f;
                return;
            }

            Boss.Stagger += 100f * elementDamage * BakalNeutralizeGaugeScale / (Mathf.Max(1f, Boss.MaxHp) * ErgonNeutralizeScale);
            ErgonGaugeCheck();
        }

        // also after a parry bonus
        void ErgonGaugeCheck()
        {
            if (ErgonActHolds)
            {
                Boss.Stagger = Mathf.Min(99.9f, Boss.Stagger); // [UNINTERRUPTIBLE] (PROJECT RULE header)
                return;
            }

            if (Boss.Stagger >= 100f)
            {
                ErgonBreak();
            }
        }

        // Each AI update, before the schedulers: a gauge that filled up during a pattern breaks on the first free tick.
        void ErgonHeldBreak()
        {
            if (Boss.Stagger < 99.9f || Boss.Hp <= 0 || ErgonNeutralized || ErgonInRecovery || ErgonAiHold || ErgonActHolds) return;
            ErgonBreak();
        }

        void ErgonBreak()
        {
            var v = ErgonAiVar;
            Boss.Stagger = 0f; // never left at 100: BeginStagger (the Dawn stagger) must not see it
            v[ErgonRules.VBreaks]++;
            v[ErgonRules.VRecoverUntil] = TickIndex + ErgonMsTicks(ErgonNeutralizeRules.RecoveryMs);
            v[ErgonRules.VVulnUntil] = TickIndex + ErgonMsTicks(ErgonNeutralizeRules.VulnMs);
            Emit("ErgonNeutralize", Boss.Position, v[ErgonRules.VBreaks], -1);
            if (ErgonPhase3) { FinalNeutralize(); return; }
            BeginErgonAct(ErgonPhaseNow >= 2 ? ErgonP2Rules.ActNeutralize : ErgonRules.ActNeutralize, false); // f0: T0 / T3 / T4 in ErgonActEnter (2026-12-12 phase 2: its own Neutralize.act)
        }

        // tests / QA only: one boss hit of `elementDamage` on the gauge (the DamageBoss path without the HP / record side effects)
        public void ApplyErgonGauge(float elementDamage) => ErgonGauge(elementDamage);

        // the parry bonus (RaidSimulation.cs parry) uses the same gauge
        void ErgonParryGauge()
        {
            if (ErgonNeutralized || ErgonInRecovery)
            {
                Boss.Stagger = 0f;
                return;
            }

            ErgonGaugeCheck();
        }
    }
}
