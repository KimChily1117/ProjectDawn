using System;

namespace DnfRaidDemo
{
    [Serializable]
    public sealed class NabelGuardState
    {
        public int Charges = 1;
        public int NextChargeTick = -1;
        public int ActiveUntil = -1;
        public int PerfectUntil = -1;
        public int LastPressTick = -1;
        // v136: the guard pose (control lock) ends here; the guard itself stays armed until ActiveUntil
        public int StanceUntil = -1;
        public int SuccessCount;
        // Snapshot this flag too: multiple collisions during one activation cannot farm charges.
        public bool PerfectRefunded;

        public NabelGuardState Clone() => (NabelGuardState)MemberwiseClone();
    }

    /// <summary>
    /// Deterministic Dawn guard rules, at 60 simulation ticks/second. Window lengths are
    /// Dawn tuning, not recovered original binary values. Invoke on authoritative ticks;
    /// the caller must filter unguardable attacks before calling TryBlock.
    /// </summary>
    public static class NabelGuard
    {
        public const int MaximumCharges = 3;
        public const int RechargeTicks = 15 * 60;
        // v136 (user 2026-11-12: "패링 ... 유예시간을 1초 ~ 1.15초 정도 미리 깔아두게 해주고. 무적 판정도 줄 것"): a press arms the
        //  guard for 1.15 s, so it can be laid down ahead of the hit; every guardable hit in that window is blocked (no damage, no stun).
        //  The guard pose -- the part that locks movement and attacks -- stays 0.3 s (the old window); after it the player acts freely
        //  while the guard stays armed (my choice: a 1.15 s lock would make the early press a trap).
        public const int ActiveTicks = 69;
        public const int StanceTicks = 18;
        // v123 (user 2026-11-11: "패링은 유예 시간동안 타이밍 맞출수있도록"): a violet / white parry counts during the whole guard window.
        public const int PerfectTicks = ActiveTicks;

        public static bool IsActive(NabelGuardState state, int tick) =>
            tick >= 0 && state.LastPressTick >= 0 && tick >= state.LastPressTick && tick < state.ActiveUntil;

        public static bool InStance(NabelGuardState state, int tick) => IsActive(state, tick) && tick < state.StanceUntil;

        /// <summary>Process recharge each tick, even while dead. v136: a jump ends the guard pose only; the guard stays armed.</summary>
        public static void Tick(NabelGuardState state, int tick, bool jump)
        {
            if (tick < 0)
            {
                return;
            }

            state.Charges = Math.Max(0, Math.Min(MaximumCharges, state.Charges));

            if (jump && state.StanceUntil > tick)
            {
                state.StanceUntil = tick;
            }

            if (state.Charges == MaximumCharges)
            {
                state.NextChargeTick = -1;
                return;
            }

            if (state.NextChargeTick < 0)
            {
                state.NextChargeTick = AddTicks(tick, RechargeTicks);
                return;
            }

            if (tick < state.NextChargeTick)
            {
                return;
            }

            long gained = 1L + ((long)tick - state.NextChargeTick) / RechargeTicks;
            state.Charges = (int)Math.Min(MaximumCharges, state.Charges + gained);
            state.NextChargeTick = state.Charges == MaximumCharges ? -1 :
                AddTicks(state.NextChargeTick, (int)(gained * RechargeTicks));
        }

        /// <summary>Call only on a fresh input edge. Arms the guard; when grounded and not stunned it also starts the guard pose
        /// (InStance), which permits the caller to cancel an action. v136: a press in the air or in hit stun arms the guard without
        /// the pose (laid down ahead of the next hit).</summary>
        public static bool Begin(NabelGuardState state, int tick, bool alive, bool grounded, bool awakening, bool stunned)
        {
            if (tick < 0 || tick <= state.LastPressTick || !alive || awakening || IsActive(state, tick))
            {
                return false;
            }

            Tick(state, tick, false);

            if (state.Charges <= 0)
            {
                return false;
            }

            state.Charges--;

            if (state.NextChargeTick < 0)
            {
                state.NextChargeTick = AddTicks(tick, RechargeTicks);
            }

            state.LastPressTick = tick;
            state.ActiveUntil = AddTicks(tick, ActiveTicks);
            state.PerfectUntil = AddTicks(tick, PerfectTicks);
            state.StanceUntil = grounded && !stunned ? AddTicks(tick, StanceTicks) : tick;
            state.PerfectRefunded = false;
            return true;
        }

        /// <summary>
        /// A perfect cue requires the perfect window; other guardable hits use the active window.
        /// End ticks are exclusive. Multiple hits can be blocked, but a perfect refund and success
        /// counter increment happen at most once per activation. This method never awards damage.
        /// </summary>
        public static bool CanBlock(NabelGuardState state, int tick, bool perfectCue) =>
            IsActive(state, tick) && (!perfectCue || tick < state.PerfectUntil);

        public static bool TryBlock(NabelGuardState state, int tick, bool perfectCue)
        {
            if (!CanBlock(state, tick, perfectCue))
            {
                return false;
            }

            if (perfectCue && !state.PerfectRefunded)
            {
                state.PerfectRefunded = true;
                state.Charges = Math.Min(MaximumCharges, Math.Max(0, state.Charges) + 1);

                if (state.Charges == MaximumCharges)
                {
                    state.NextChargeTick = -1;
                }

                if (state.SuccessCount < int.MaxValue)
                {
                    state.SuccessCount++;
                }
            }

            return true;
        }

        private static int AddTicks(int tick, int delta) => (int)Math.Min(int.MaxValue, (long)tick + delta);
    }
}
