using System;
using System.Collections.Generic;
using DnfRaidDemo;

namespace ProjectDawn.Network
{
    // Presentation only. No network transport, simulation mutation or global time scaling.
    public sealed class PersonalHitFeedback
    {
        public readonly struct Profile
        {
            public readonly string Name;
            public readonly float Hold, Shake, Scale, Volume, Life;

            public Profile(string name, float hold, float shake, float scale, float volume, float life = .2f)
            {
                Name = name;
                Hold = hold;
                Shake = shake;
                Scale = scale;
                Volume = volume;
                Life = life;
            }
        }

        public static Profile Select(CombatEvent e)
        {
            if (e.Skill == (int)SkillId.Basic)
            {
                bool finish = e.Combo >= (e.Frenzy ? 3 : 2);
                return new Profile(
                    e.Frenzy ? "frenzy" : "basic",
                    finish ? .065f : e.Frenzy ? .042f : .05f,
                    finish ? 4.5f : 2.5f,
                    finish ? 1.2f : .85f,
                    .72f);
            }

            if (e.Skill == (int)SkillId.BloodSword)
            {
                return new Profile("bloodsword", .09f, 6f, 1.65f, .85f, .26f);
            }

            if (e.Skill == (int)SkillId.ExtremeOverkill)
            {
                if (e.HitIndex == 0)
                {
                    return new Profile("overkill-impact", .105f, 8f, 2f, .9f, .3f);
                }

                if (e.HitIndex == 9)
                {
                    return new Profile("overkill-last", .06f, 5f, 1.45f, .75f, .24f);
                }

                return new Profile("overkill-pulse", .008f, 1.1f, .6f, .32f, .12f);
            }

            switch ((SkillId)e.Skill)
            {
                case SkillId.Rage:
                    return e.HitIndex == 0
                        ? Slam("rage-slam", .065f, 5f)
                        : e.HitIndex == 5 ? Slash("rage-finish", .07f, 6f) : Slash("rage-cut", .018f, 2.3f);
                case SkillId.OutrageBreak:
                    return e.HitIndex == 0 ? Slam("outrage-slam", .085f, 7f) : Pulse("outrage-eruption");
                case SkillId.BrutalCrusher:
                    return Slam("brutal-slam", .085f, 7f);
                case SkillId.BloodSnatch:
                    return e.HitIndex == 0 ? Slash("snatch-grab", .025f, 2.8f) : Slam("snatch-slam", .08f, 6.5f);
                case SkillId.BloodyRave:
                    return e.HitIndex == 6 ? Slash("rave-finish", .075f, 6f) : Pulse("rave-vortex");
                case SkillId.RagingFury:
                    return e.HitIndex == 0 ? Slam("fury-erupt", .055f, 5f) : Pulse("fury-pulse");
                case SkillId.BloodBoom:
                    return Slam("bloodboom-burst", .075f, 6.5f);
                case SkillId.BloodRiven:
                    return e.HitIndex == 2 ? Slam("riven-burst", .085f, 7f) : Pulse("riven-rush");
                case SkillId.GoreCross:
                    return Slash("gorecross", .05f, 4f);
                case SkillId.Bloodlust:
                    return Slam("bloodlust-burst", .06f, 4.5f);
                case SkillId.BloodScratch:
                    return Slash("scratch-cut", .04f, 3.5f);
                case SkillId.CruelEngage:
                    return Slash("cruel-cut", e.HitIndex == 2 ? .065f : .03f, e.HitIndex == 2 ? 5f : 3f);
                case SkillId.FatalBlood:
                    return Slash("fatal-cut", e.HitIndex == 2 ? .075f : .035f, e.HitIndex == 2 ? 6f : 3.5f);
                case SkillId.RampantMadness:
                    return e.HitIndex == 0 ? Slam("rampant-slam", .075f, 6f) : Slash("rampant-finish", .08f, 7f);
                case SkillId.Destruction:
                    return e.HitIndex >= 4 ? Slam("destruction-impact", .09f, 8f) : Slash("destruction-cut", .03f, 4f);
                default:
                    return new Profile("other", .012f, 2.5f, .65f, .55f, .14f);
            }
        }
        public const float GreatSwordHitStop = .12f;

        public static bool IsMobHit(CombatEvent e) => e.FeedbackKey != null && e.FeedbackKey.StartsWith("mob/", StringComparison.Ordinal);

        static Profile Slam(string name, float hold, float shake) => new Profile(name, hold, shake, 1.55f, .85f, .25f);

        static Profile Slash(string name, float hold, float shake) => new Profile(name, hold, shake, 1.15f, .72f, .19f);

        static Profile Pulse(string name) => new Profile(name, .008f, 1.1f, .6f, .32f, .12f);
        readonly HashSet<string> seen = new HashSet<string>();
        readonly Queue<string> keys = new Queue<string>();
        readonly Queue<(float Time, float Hold)> budget = new Queue<(float, float)>();
        float used, holdUntil = -1, releaseUntil = -1, contactAge, lastHold = -1;
        int action = -1;
        int visualAction = -1;
        float lastVisualAge;

        public float LastHold
        {
            get; private set;
        }

        public bool Accept(CombatEvent e, int localSlot, float now, out Profile profile, bool remote = false)
        {
            profile = Select(e);
            LastHold = 0;

            // v105 (user 2026-11-10: "120ms 적용"): a hit on a room mob stops the attacker for the weapon's hit stun,
            // swordman.chr [weapon hit info] great sword = 120 ms. Not applied because unread / not asked:
            // the (2 - character stat) factor, the multi-hit reduction rate, Fatal Blood's [force hit stun time] 1000.
            if (IsMobHit(e))
            {
                profile = new Profile(profile.Name, GreatSwordHitStop, profile.Shake, profile.Scale, profile.Volume, profile.Life);
            }

            if (e.Kind != "Damage"
                || e.Value <= 0
                || e.TargetId >= 0
                || e.SourceId != localSlot
                || string.IsNullOrEmpty(e.FeedbackKey)
                || !seen.Add(e.FeedbackKey))
            {
                return false;
            }

            keys.Enqueue(e.FeedbackKey);

            if (keys.Count > 2048)
            {
                seen.Remove(keys.Dequeue());
            }

            while (budget.Count > 0 && now - budget.Peek().Time >= 1f)
            {
                used -= budget.Dequeue().Hold;
            }

            // At most 240ms of presentation stop per second; rapid multi-hit cannot pin the actor.
            float hold = Math.Min(
                profile.Hold * (remote ? RaidPartyPresentationPolicy.RemoteHoldScale : 1f),
                Math.Max(0, (remote ? .12f : .24f) - used));

            if (now - lastHold < .08f)
            {
                hold = 0;
            }

            if (hold > 0)
            {
                LastHold = hold;
                used += hold;
                budget.Enqueue((now, hold));
                lastHold = now;
                action = e.SourceAction;
                contactAge = e.ActionTime;
                holdUntil = now + hold;
                releaseUntil = holdUntil + .075f;
                holdKey = e.FeedbackKey;
            }

            return true;
        }

        public float VisualAge(int sequence, float current, float now)
        {
            if (sequence != visualAction)
            {
                visualAction = sequence;
                lastVisualAge = 0;
            }

            if (sequence != action || now >= releaseUntil)
            {
                lastVisualAge = current;
                return current;
            }

            float held = Math.Min(current, contactAge);
            // A delayed contact must not rewind an already displayed attack pose.
            held = Math.Min(current, Math.Max(held, lastVisualAge));

            if (now <= holdUntil)
            {
                lastVisualAge = held;
                return held;
            }

            float t = (now - holdUntil) / .075f;
            t = t * t * (3 - 2 * t);
            lastVisualAge = held + (current - held) * t;
            return lastVisualAge;
        }

        public void CancelHold()
        {
            action = -1;
            holdUntil = releaseUntil = -1;
            holdKey = null;
        }
        // v168: only the hit stop that this very hit started is released -- a retraction must not cut the hit stop of another, valid hit
        string holdKey;

        public bool CancelHold(string key)
        {
            if (key == null || holdKey != key)
            {
                return false;
            }

            CancelHold();
            return true;
        }

        // v167: a hit that was shown for a refused prediction may be shown again when it really happens
        public void Forget(string key)
        {
            if (key != null)
            {
                seen.Remove(key);
            }
        }

        public void Reset()
        {
            seen.Clear();
            keys.Clear();
            budget.Clear();
            used = 0;
            lastHold = -1;
            LastHold = 0;
            visualAction = -1;
            lastVisualAge = 0;
            CancelHold();
        }
    }
}
