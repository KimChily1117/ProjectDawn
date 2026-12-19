using DnfRaidDemo;

namespace ProjectDawn.Network
{
    // Client presentation policy only. Authority, input admission and final HP never use it.
    public static class RaidPartyPresentationPolicy
    {
        // null while the cast may still be corrected; once decided, its floor has an independent lifetime.
        public static bool? OutrageFloorStatus(PlayerState confirmed, int sequence)
        {
            if (confirmed == null || confirmed.ActionSequence < sequence)
            {
                return null;
            }

            if (confirmed.OutrageSequence != sequence)
            {
                return false;
            }

            if (confirmed.ActionSequence != sequence || confirmed.SkillLeapAge < 0f || confirmed.SkillLeapAge >= RaidOutrage.Impact)
            {
                return true;
            }

            return null;
        }

        public const float DamageFreshness = .75f;
        // v169 (user 2026-11-13): presentation-only rules around a rollback.
        //  - an effect shown for a prediction the server did not confirm fades out over RetractFadeSeconds instead of vanishing
        //  - a confirmed hit of the local player that was never predicted is shown by how old it is when it first arrives:
        //    younger than LateFullSeconds = everything; up to LateReducedSeconds = the damage number only (no hit stop, flash,
        //    shake or sound for a moment that has passed); older = nothing (its HP change is already in the confirmed state)
        public const float RetractFadeSeconds = .1f, LateFullSeconds = .2f, LateReducedSeconds = .75f;

        public enum LateFeedback
        {
            Full, Reduced, Omit
        }

        // v170: the start of a boss pattern / room mark round has no key of its own in the simulation; the presentation names it
        //  by its start tick, so the predicted start and the confirmed start are one entry of the effect journal
        public static bool PatternStart(CombatEvent e) => e != null && (e.Kind == "Pattern" || e.Kind == "RoomPattern");

        public static string PatternKey(string kind, int startTick) => (kind == "RoomPattern" ? "roompattern/" : "pattern/") + startTick;

        public static LateFeedback Late(float age) => age < LateFullSeconds
            ? LateFeedback.Full
            : age < LateReducedSeconds ? LateFeedback.Reduced : LateFeedback.Omit;

        public static float RetractAlpha(float elapsed) => elapsed <= 0
            ? 1f
            : elapsed >= RetractFadeSeconds ? 0f : 1f - elapsed / RetractFadeSeconds;
        public const float RemoteHoldScale = .45f;
        public const float RemoteSoundGain = .62f;
        public const float RemoteShakeLimit = 1.2f;
        public const float CombinedShakeLimit = 18f;

        public static bool Visible(CombatEvent e, int room) => e.RoomId == room;

        public static bool PredictContact(CombatEvent e, int localSlot, bool stale) =>
            e.Kind == "Damage" && e.Value > 0 && e.SourceId >= 0 && e.TargetId < 0 &&
            (e.SourceId == localSlot || !stale);

        // v73 (user): mob contacts are predicted for the local attacker only (damage font + hit feel, never HP).
        public static bool PredictMobContact(CombatEvent e, int localSlot) => (e.Kind == "NabelMobHit" || e.Kind == "ProtoTcTowerHit")
            && e.Value > 0
            && e.SourceId == localSlot; // v205 + the prototype's towers (FeedbackKey "tower/<attacker>/<action>/<hit>")
        // The mob id of a mob contact: its FeedbackKey is "mob/<mob id>/<attacker>/<action>/<hit>".
        public static int MobOfContact(CombatEvent e)
        {
            if (e == null || string.IsNullOrEmpty(e.FeedbackKey) || !e.FeedbackKey.StartsWith("mob/", System.StringComparison.Ordinal))
            {
                return -1;
            }

            int end = e.FeedbackKey.IndexOf('/', 4);
            int id;
            return end > 4 && int.TryParse(e.FeedbackKey.Substring(4, end - 4), out id) ? id : -1;
        }

        public static bool PredictFeedback(CombatEvent e, int localSlot, bool stale) =>
            e.Age == 0
                && (e.Kind == "Skill" && e.TargetId == localSlot || PredictContact(e, localSlot, stale) || PredictMobContact(e, localSlot));
    }
}
