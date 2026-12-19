#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // 2026-12-09 BAKAL DRAGONS RESTORE round 4 (user: "3룡 패턴 복구하고. 2페이즈가 아마있을텐데 그거까지구현하자."): the shared dragon
    //  phase-2 frame. Report: Research/bakal-dragons-restore-20261209/R4-PHASE2-SPIRAZZI.md; dumps r4/*.txt. Only Spirazzi has data in the
    //  per-dragon tables below (round 5 2026-12-09: + Skasa, RaidSimulation.SkasaPhase2.cs). Skasa / Hismar have phase-2 sources too (skasa/action/incoming.act HP LIMIT ON 50 + change_phase.act 4520 ms ->
    //  skasa_p2.img, Last_Phase2.act; hismar/action/proc.act HP LIMIT ON 50 + phaseshift.act -> hismar_2p.img) -- not built yet: their 0 = off.
    // What the frame does, as the Spirazzi acts say (raid/incomming.act, raid/proc.act, raid/neutralize.act, raid/shiftto2phase.act):
    //  * incoming gate (incomming.act frame 35 = GateMs): HP <= LimitPercent -> phase 2 at once (cur_phase 2, HP LIMIT OFF, proc T11 OFF,
    //    LAST -> the phase-2 death act, AI -> the phase-2 lua, body image -> the 2p image), no transition; else HP LIMIT ON LimitPercent %
    //    + proc T11 ON. In this project the incoming only plays on the first entry with full HP, so the first branch is reached only when HP
    //    is forced (tests).
    //  * HP LIMIT ON: the dragon's HP cannot go under LimitPercent % (OrdinaryBossHpFloor; every boss damage path reads it).
    //  * proc T11 (CHECK TIME 100 while on): cur_phase != 2 and HP <= LimitPercent -> IMPROVED INVINCIBLE 10000 ms (HIT EFFECT ON), TARGET
    //    CASTING CANCEL, T1 (the turn check) OFF, T11 OFF, T12 ON.
    //  * proc T12 (CHECK TIME 100 while on): HP <= LimitPercent, cur_phase != 2, not already shifting, IS TARGET STATE 0, IS NEUTRALIZE
    //    RECOVERY STATE FALSE (+ Spirazzi: dungeon symbol sparazzi_poison_sock == 0) -> HP LIMIT OFF, SET NEUTRALIZE LIMIT 1, the transition.
    //  * neutralize.act (Spirazzi) CHECK TIME 120: cur_phase == 1 and HP <= 50 % -> SET STAND ACTION (the groggy ends), HP LIMIT OFF,
    //    T1 OFF, T11 RESET + ON, T12 OFF, IMPROVED INVINCIBLE 10000.
    //  * the transition action (DragonActPhaseShift): [UNINTERRUPTIBLE] (the neutralize gauge holds at 99.9 as for every uninterruptible
    //    dragon act), body / timing per dragon (RaidSimulation.SpirazziPhase2.cs StepSpzShift). Its FRAME SET 0 5 .. 40 HP LIMIT OFF +
    //    IMPROVED INVINCIBLE REMOVE 'SOURCE': the dragon takes damage during the transition.
    //  * the death act: Boss.Phase 2 plays Last2Ms (Spirazzi Last_2Phase.act, 00_Raid/Last.ani: 10 frames 3900 ms; the same reading as the
    //    phase-1 LastMs = the ANI's first pass).
    // PROJECT RULES (labelled, 미확인 in the engine):
    //  * CHECK TIME n counts from the tick the trigger was turned on (T11: the gate / the neutralize branch; T12: T11's fire) and fires when
    //    elapsed > n k (the round-1 reading).
    //  * IMPROVED INVINCIBLE = the dragon loses no HP (the floor is its current HP) and its neutralize gauge does not move; HIT EFFECT ON
    //    (hit sparks / sounds on an invincible target) is not drawn: the hit is dropped as an HP-floor hit is.
    //  * IS TARGET STATE 0 = the dragon is in its stand action (DragonActStay); IS NEUTRALIZE RECOVERY STATE = the dragon is in its
    //    neutralize action. SET NEUTRALIZE LIMIT and TARGET CASTING CANCEL have no counterpart (no dragon cast bar here): not applied.
    //  * Spirazzi T12's sparazzi_poison_sock symbol: built in round 8 (RaidSimulation.SpirazziMain.cs SpzSock; the shift waits while it is 1).
    // State: BossState.DragonPhaseFlags / DragonInvincibleUntil / DragonProcTick (per dragon: the stash keeps them; RaidSnapshotCodec v103
    //  fields; Clone / Checkpoint copy them as BossState values); Boss.Phase 1 -> 2 (dragon rooms only; PhaseTwoBattlefieldActive excludes
    //  the dragon rooms so the Bakal phase-2 floor / music do not follow).
    public partial class BossState
    {
        public int DragonPhaseFlags, DragonInvincibleUntil, DragonProcTick; // 2026-12-09 dragon phase 2 (RaidSimulation.DragonPhase.cs)
    }

    public static class DragonPhaseRules
    {
        // BossState.DragonPhaseFlags bits
        public const int FHpLimit = 1, FProcHp = 2, FProcShift = 4, FGateDone = 8, FTurnOff = 16, FGate0 = 32; // FGate0: Skasa incoming.act frame 0 (round 5)
        public const int ProcCheckMs = 100, GroggyCheckMs = 120, InvincibleMs = 10000;
        public const int ActShift = 39; // DragonAction of the transition
        // per dragon (Skasa, Hismar, Spirazzi): HP LIMIT ON %, incoming gate frame time, transition length, phase-2 death length; 0 = not built
        public static readonly float[] LimitPercent = { 50f, 50f, 50f }; // round 6: Hismar proc T2 -> B3 HP LIMIT ON 50 (RaidSimulation.HismarPhase2.cs) // round 5: Skasa incoming.act HP LIMIT ON 50
        public static readonly int[] GateMs = { 1480, 0, 4080 }, ShiftMs = { 6440, 9330, 8920 }, Last2Ms = { 3160, 0, 3900 }; // round 6 Hismar: gate at the incoming's frame 0, PhaseShiftReady 2680 + PhaseShift 6650, one Last.act // Skasa (round 5): incoming frame 12, Change_Phase_Jump 1920 + Change_Phase 4520 (+ Change_Phase_Dive 2520 from the trace), Last_Phase2.ani
        // the transition window in which players keep only the arrow keys (Spirazzi: USABLE KEY SET ARROW KEY frame 0 .. release frame 21)
        public static readonly int[] ArrowOnlyMs = { 6440, 8630, 4600 }; // round 6 Hismar: Ready frame 0 .. PhaseShift frame 62 // Skasa: Change_Phase_Jump ON SET .. Change_Phase ON REMOVE (DragonSub >= SubJump, RaidSimulation.SkasaPhase2.cs)

        public static bool Has(int d) => d >= 0 && d < LimitPercent.Length && LimitPercent[d] > 0f;
    }

    public partial class RaidSimulation
    {
        public const int DragonActPhaseShift = DragonPhaseRules.ActShift;

        public bool DragonPhaseTwo => InDragonBossRoom && Boss.Phase >= 2;
        public bool DragonInvincible => InDragonBossRoom && TickIndex < Boss.DragonInvincibleUntil;

        // the dragon HP floor of this frame: IMPROVED INVINCIBLE = the current HP, HP LIMIT ON = LimitPercent % of max HP
        long DragonPhaseHpFloor() // 2026-12-11 integer HP: the 50 % limit is exactly MaxHp / 2 (RaidHp.PercentOf)
        {
            if (!InDragonBossRoom || CurrentDragonDead)
            {
                return 0;
            }

            if (TickIndex < Boss.DragonInvincibleUntil)
            {
                return Boss.Hp;
            }

            int d = BakalDragon;
            return (Boss.DragonPhaseFlags & DragonPhaseRules.FHpLimit) != 0 && DragonPhaseRules.Has(d)
                ? DragonPhaseLimitHp(d)
                : 0;
        }

        long DragonPhaseLimitHp(int d) => RaidHp.PercentOf(Boss.MaxHp, DragonPhaseRules.LimitPercent[d]);

        bool DragonAtPhaseLimit(int d) => Boss.Hp <= DragonPhaseLimitHp(d);

        // [UNINTERRUPTIBLE] of the transition (+ Spirazzi's phase-2 TailPut acts)
        bool DragonPhaseUninterruptible => DragonAction == DragonActPhaseShift || SpirazziPhase2Uninterruptible || SpzMainUninterruptible /* round 8 */ || SkasaMainUninterruptible || HismarP2Uninterruptible; // round 6: Hismar RoarFront / Groggy // round 5: Skasa 1PhaseMain / WeatherChange

        // T1 OFF between T11 and the transition: the dragon's turn check waits
        bool DragonTurnProcOff => (Boss.DragonPhaseFlags & DragonPhaseRules.FTurnOff) != 0;

        // CHECK TIME `every` counted from `fromTick`: true on the tick a new window passes (elapsed > every k)
        bool DragonWindowCrossed(int fromTick, int every)
        {
            int e = TickIndex - fromTick;

            if (e <= 0)
            {
                return false;
            }

            int now = DragonRules.Ms(e), before = DragonRules.Ms(e - 1);
            return (now <= 0 ? 0 : (now - 1) / every) > (before <= 0 ? 0 : (before - 1) / every);
        }

        // incoming frame 35 (once per dragon): the phase-2 gate
        void DragonPhaseGate(int ms)
        {
            int d = BakalDragon;

            if (d == DragonRules.Skasa)
            {
                SkasaPhaseGate(ms); // round 5: incoming.act frame 0 (phase 2 at once) / frame 12 (HP LIMIT ON), RaidSimulation.SkasaPhase2.cs
                return;
            }

            if (d == DragonRules.Hismar)
            {
                HismarPhaseGate(ms); // round 6: proc T2 -> B3 (RaidSimulation.HismarPhase2.cs)
                return;
            }

            if (!DragonPhaseRules.Has(d) || (Boss.DragonPhaseFlags & DragonPhaseRules.FGateDone) != 0 || ms < DragonPhaseRules.GateMs[d])
            {
                return;
            }

            Boss.DragonPhaseFlags |= DragonPhaseRules.FGateDone;

            if (Boss.Phase >= 2)
            {
                return;
            }

            if (DragonAtPhaseLimit(d))
            {
                EnterDragonPhaseTwo(d, false); // HP rate <= 50: cur_phase 2, HP LIMIT OFF, T11 OFF, LAST / AI / image changes, no transition
                return;
            }

            Boss.DragonPhaseFlags |= DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcHp; // HP LIMIT ON 50.0 PERCENT + proc T11 ON
            Boss.DragonProcTick = TickIndex;
        }

        void EnterDragonPhaseTwo(int d, bool shift)
        {
            Boss.Phase = 2;
            Boss.DragonPhaseFlags &= ~(DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcHp | DragonPhaseRules.FProcShift | DragonPhaseRules.FTurnOff);
            Emit("DragonPhaseTwo", Boss.Position, d * 2 + (shift ? 1 : 0), -1);
        }

        // proc T11 / T12 and the neutralize branch; runs in UpdateDragon before the dragon's step
        void UpdateDragonPhase()
        {
            int d = BakalDragon;

            if (!DragonPhaseRules.Has(d) || Boss.Phase >= 2 || CurrentDragonDead || DragonAction == DragonActNone || DragonAction == DragonActLast
                || DragonAction == DragonActIncoming || DragonAction == DragonActPhaseShift || Boss.Hp <= 0f)
            {
                return;
            }

            if (d == DragonRules.Skasa)
            {
                UpdateSkasaPhase(); // round 5: proc T12 / neutralize.act / trace T8 have no CHECK TIME (RaidSimulation.SkasaPhase2.cs)
                return;
            }

            if (d == DragonRules.Hismar)
            {
                UpdateHismarPhase(); // round 6: proc T4 / T16 (RaidSimulation.HismarPhase2.cs)
                return;
            }

            int flags = Boss.DragonPhaseFlags;

            // neutralize.act CHECK TIME 120: phase 1 and HP <= 50 % -> the groggy ends
            if (DragonAction == DragonActNeutralize && DragonWindowCrossed(DragonActionTick, DragonPhaseRules.GroggyCheckMs) && DragonAtPhaseLimit(d))
            {
                SetDragonAction(DragonActStay);
                DragonNextThink = TickIndex;
                Boss.DragonPhaseFlags = (flags & ~(DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcShift)) | DragonPhaseRules.FProcHp | DragonPhaseRules.FTurnOff;
                Boss.DragonProcTick = TickIndex;
                Boss.DragonInvincibleUntil = TickIndex + DragonRules.Ticks(DragonPhaseRules.InvincibleMs);
                Emit("DragonPhaseInvincible", Boss.Position, d * 2 + 1, -1);
                return;
            }

            if ((flags & DragonPhaseRules.FProcHp) != 0)
            {
                if (DragonWindowCrossed(Boss.DragonProcTick, DragonPhaseRules.ProcCheckMs) && DragonAtPhaseLimit(d))
                {
                    Boss.DragonInvincibleUntil = TickIndex + DragonRules.Ticks(DragonPhaseRules.InvincibleMs);
                    Boss.DragonPhaseFlags = (flags & ~DragonPhaseRules.FProcHp) | DragonPhaseRules.FProcShift | DragonPhaseRules.FTurnOff;
                    Boss.DragonProcTick = TickIndex;
                    Emit("DragonPhaseInvincible", Boss.Position, d * 2, -1);
                    SpzMainCastCancel(); // 2026-12-09 restore round 8: proc T11 TARGET CASTING CANCEL (RaidSimulation.SpirazziMain.cs)
                }

                return;
            }

            if ((flags & DragonPhaseRules.FProcShift) != 0
                && DragonWindowCrossed(Boss.DragonProcTick, DragonPhaseRules.ProcCheckMs)
                && DragonAtPhaseLimit(d)
                && DragonAction == DragonActStay
                && !(d == DragonRules.Spirazzi && SpzSock)) // round 8: sparazzi_poison_sock == 0
            {
                Boss.DragonPhaseFlags = flags & ~(DragonPhaseRules.FHpLimit | DragonPhaseRules.FProcShift);
                BeginDragonPhaseShift(d);
            }
        }

        void BeginDragonPhaseShift(int d)
        {
            SetDragonAction(DragonActPhaseShift);
            Emit("DragonPhaseShift", Boss.Position, d, -1);

            if (d == DragonRules.Spirazzi)
            {
                BeginSpzShift();
                SpzMainShiftBegin(); // 2026-12-09 restore round 8: shiftto2phase frame 0 resets the PoisonFume main (RaidSimulation.SpirazziMain.cs)
            }
        }

        void StepDragonPhaseShift(int ms)
        {
            int d = BakalDragon;

            if (d == DragonRules.Spirazzi)
            {
                StepSpzShift(ms);
                SpzMainShift(ms); // 2026-12-09 restore round 8: frames 7 / 13 / 21 / 45 (RaidSimulation.SpirazziMain.cs)
            }
            else if (d == DragonRules.Skasa)
            {
                StepSkasaShift(); // round 5
            }
            else if (d == DragonRules.Hismar)
            {
                StepHismarShift(); // round 6: PhaseShiftRoarCenter / PhaseShiftReady / PhaseShift
            }
            else
            {
                EnterDragonPhaseTwo(d, true);
                HrEnd();
            }
        }

        // the death act length of the current phase
        int DragonLastMs(int d) => Boss.Phase >= 2 && DragonPhaseRules.Has(d) && DragonPhaseRules.Last2Ms[d] > 0
            ? DragonPhaseRules.Last2Ms[d]
            : DragonRules.LastMs[d];

        // USABLE KEY SET ARROW KEY during the transition: only the movement of the command stays (PROJECT RULE: run included, the arrow keys'
        //  double tap; every other key -- attack, skills, jump, dash, guard, potion -- is dropped)
        PlayerCommand DragonPhaseKeyFilter(PlayerCommand c)
        {
            if (c == null || !InDragonBossRoom || DragonAction != DragonActPhaseShift)
            {
                return c;
            }

            int d = BakalDragon;

            if (d == DragonRules.Skasa ? DragonSub < SkasaPhase2Rules.SubJump : d == DragonRules.Hismar ? !HismarArrowOnly : !DragonPhaseRules.Has(d) || DragonRules.Ms(TickIndex - DragonActionTick) >= DragonPhaseRules.ArrowOnlyMs[d])
            {
                return c;
            }

            var k = c.ShallowCopy();
            k.Basic = k.Dash = k.Jump = k.Guard = k.SpecialTap = k.TimingTap = k.Potion = k.SkillHold = k.EquipmentCommand = false;
            k.Skills = 0;
            k.MuseNote = 0;
            return k;
        }
    }
}
