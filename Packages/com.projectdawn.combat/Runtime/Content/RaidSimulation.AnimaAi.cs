#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v121 (user 2026-11-11: "ai도 원본과 동일", scheduler first): Anima phase 1 chooses its next action by the source rule.
    // Source: contents/2025/artificialgodraid/monster/named/engravedanima/action/1phase/proc.act + engravedanima_1phase.mob
    // (notes: Research/nabel-ai-20261111/README.md).
    //   * o:think_term 1000: once a second, while the boss is idle and not recovering from a neutralize, it picks
    //       high  if high_Attack_ready && high_cnt < 2 && remaining time >= 60 s
    //       mid   else if mid_Attack_ready
    //       low   otherwise.
    //   * mid_Attack_timer 25000 / high_Attack_timer 45000 make the groups ready. They are re-armed by the attacks'
    //     last actions: a mid attack re-arms the mid timer (PROC trigger 6), a high attack the high and the mid timers
    //     (7, 6), the end of a groggy and the incoming all of them.
    //   * The two high attacks (ATTACK 18 = Attack_8, 22 = Attack_12) are used in an order shuffled once.
    // Mapping to this project's patterns: mid -> pattern 0 (Attack_6), high -> pattern 1 (Attack_8) / 2 (Attack_12).
    // The low group is complete (RaidSimulation.AnimaLow.cs). Mid: Attack_6 is pattern 0, Attack_9 runs like a low attack (v127).
    // "Remaining time" is the raid's time limit here (the source uses getNabelRemainKickTime(5)).
    public partial class RaidSimulation
    {
        public const int AnimaThinkTicks = 60, AnimaMidTimerTicks = 1500, AnimaHighTimerTicks = 2700;
        public int AnimaMidReadyTick,
            AnimaHighReadyTick,
            AnimaHighCount,
            AnimaHighOrder,
            AnimaAiPick = -1,
            AnimaAiRun = -1,
            NabelNeutralizeCount,
            AnimaMidOrder,
            AnimaMidIndex;
        public const int AnimaMidAttack6 = 0, AnimaMidAttack9 = 1, AnimaMidAttack11 = 2;

        public int AnimaMidSlot(int index) => (AnimaMidOrder >> (2 * (index % 3))) & 3;

        bool AnimaAiActive => IsNabel
            && NabelStage == 0
            && NabelBossPhase == 1
            && !NabelCorridor
            && !NabelInCamp
            && Mode == EncounterMode.Fighting;
        // What Select() / the host's Lua must return for the next pattern (-1 = no schedule: every other boss and phase).
        // v211: Anima phase 2 hands its source-scheduled group the same way (RaidSimulation.Anima2Ai.cs Anima2Pick: 0 Cube_Defense, 1 Find_Cube, 2 Cube_Big_Survive).
        public int AnimaAiScheduled => AnimaAiActive ? AnimaAiPick : Anima2AiActive ? Anima2Pick : -1;

        void ResetAnimaAi()
        {
            ResetAnimaLow();
            AnimaMidReadyTick = AnimaHighReadyTick = AnimaHighCount = AnimaHighOrder = AnimaMidOrder = AnimaMidIndex = 0;
            AnimaAiPick = -1;
            AnimaAiRun = -1;
            ResetAnima2Ai();
        } // v211 + the phase-2 scheduler
          // AnimaAiRun: -1 = nothing of ours running, else pattern + 10 (its mechanic was seen) + 100 (a groggy followed).
        void AnimaAiStarted(int pattern)
        {
            AnimaAiRun = pattern;
            AnimaAiPick = -1;

            if (pattern == 0)
            {
                AnimaMidReadyTick = int.MaxValue;
            }
            else
            {
                AnimaHighCount++;
                AnimaHighReadyTick = int.MaxValue;
            }
        }

        // v175 (live run v174-4p-finalon80, NabelContentTests TrackerGroggyGap): the tracker's success ends the mechanic at once and its groggy
        //  opens 36 ticks later (Groogy_0, 600 ms -- UpdateAnimaTrackerWaves). In between the boss is in Groogy_0, not idle: without this
        //  a think tick inside those 36 ticks started a low attack that then ran through the whole groggy.
        bool AnimaTrackerGroggyPending
        {
            get
            {
                if (NabelMechanicKind != -1 || NabelMechanicVulnerable || NabelMechanicProgress != 3)
                {
                    return false;
                }

                int n = 0;

                for (int i = 0; i < NabelObjectives.Count; i++)
                {
                    var o = NabelObjectives[i];

                    if (o.Kind != NabelObjectiveKind.AnimaTarget)
                    {
                        continue;
                    }

                    if (o.Progress <= 0 || (o.Counter & 4) != 0)
                    {
                        return false;
                    }

                    n++;
                }

                return n == 3;
            }
        }

        void UpdateAnimaAi()
        {
            if (!AnimaAiActive)
            {
                return;
            }

            if (NabelTransition || NabelPhaseTransitionActive || Boss.Hp <= 0)
            {
                _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                return;
            }

            if (AnimaMidReadyTick == 0 && AnimaHighReadyTick == 0)
            { // the incoming has ended: both timers start, the high order is drawn
                AnimaMidReadyTick = TickIndex + AnimaMidTimerTicks;
                AnimaHighReadyTick = TickIndex + (SourceFirstMainWait ? AnimaHighTimerTicks : NabelCalmTicks);
                AnimaHighOrder = (int)(NextRandom() % 2); // 2026-11-20 decision C: first high wait = the calm (source 45 s afterwards)
            }

            bool busy = NabelMechanicKind >= 0
                || NabelMechanicVulnerable
                || ProgramPattern >= 0
                || PendingPattern >= 0
                || AnimaLowRunning
                || AnimaTrackerGroggyPending;

            // a groggy that began any other way (a mechanic resumed from a snapshot, a test) still ends like groogy_loop: all timers re-armed
            if (AnimaAiRun < 0 && NabelMechanicVulnerable)
            {
                AnimaAiRun = 111;
            }

            if (AnimaAiRun >= 0)
            {
                if (NabelMechanicKind >= 0 && AnimaAiRun % 100 < 10)
                {
                    AnimaAiRun += 10;
                }

                if (NabelMechanicVulnerable && AnimaAiRun < 100)
                {
                    AnimaAiRun += 100;
                }

                if (!busy && AnimaAiRun % 100 >= 10)
                { // the attack (and its groggy) is over: re-arm the timers as its last action does
                    int pattern = AnimaAiRun % 10;
                    bool groggy = AnimaAiRun >= 100;
                    AnimaMidReadyTick = TickIndex + AnimaMidTimerTicks;

                    if (pattern != 0 || groggy)
                    {
                        AnimaHighReadyTick = TickIndex + AnimaHighTimerTicks;
                    }

                    AnimaAiRun = -1;
                }
            }

            if (busy || AnimaAiRun >= 0 || Boss.StaggerTime > 0)
            {
                _patternRemaining = Mathf.Max(_patternRemaining, 1f);
                return;
            }

            if (AnimaAiPick < 0 && TickIndex % AnimaThinkTicks == 0)
            {
                bool high = TickIndex >= AnimaHighReadyTick && AnimaHighCount < 2 && TimeLimit - Elapsed >= 60f;

                if (high)
                {
                    AnimaAiPick = (AnimaHighCount == 0) == (AnimaHighOrder == 0) ? 1 : 2;
                }
                else if (TickIndex >= AnimaMidReadyTick)
                {
                    // v127: the mid group (ATTACK 15 Attack_6, 19 Attack_9, 21 Attack_11) is used in an order shuffled once (Middle_Array, mid_cnt)
                    if ((AnimaMidOrder >> 8) == 0)
                    {
                        int[] o = { 0, 1, 2 };

                        for (int i = 2; i > 0; i--)
                        {
                            int j = (int)(NextRandom() % (uint)(i + 1));
                            int t = o[i];
                            o[i] = o[j];
                            o[j] = t;
                        }

                        AnimaMidOrder = o[0] | o[1] << 2 | o[2] << 4 | 1 << 8;
                    }

                    int slot = AnimaMidSlot(AnimaMidIndex);
                    AnimaMidIndex = (AnimaMidIndex + 1) % 3;

                    if (slot == AnimaMidAttack6)
                    {
                        AnimaAiPick = 0;
                    }
                    else if (slot == AnimaMidAttack9)
                    {
                        AnimaLowUntil = TickIndex + (int)Math.Ceiling(BeginAnimaAttack9() * 60f);
                        AnimaMidReadyTick = TickIndex + (int)(AnimaAttack9Rearm * 60f) + AnimaMidTimerTicks;
                    }
                    else if (slot == AnimaMidAttack11)
                    {
                        float d = BeginAnimaAttack11();

                        if (d > 0)
                        {
                            AnimaLowUntil = TickIndex + (int)Math.Ceiling(d * 60f);
                            AnimaMidReadyTick = TickIndex + (int)(AnimaA11Rearm * 60f) + AnimaMidTimerTicks;
                        }
                    } // v129
                }
                else
                {
                    BeginAnimaLow(); // v122: the low group (the next attack of its shuffled order; unimplemented slots wait one think)
                }
            }

            _patternRemaining = AnimaAiPick >= 0 ? 0f : Mathf.Max(_patternRemaining, 1f);
        }
        // v121 neutralize gauge: the requirement grows 1.5 times with every break ([destroy gauge increase rate] 1.5).
        float NabelNeutralizeScale => (float)Math.Pow(1.5, Math.Min(8, NabelNeutralizeCount));
    }
}
