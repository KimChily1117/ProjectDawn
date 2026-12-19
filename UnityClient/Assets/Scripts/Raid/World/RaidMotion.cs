using UnityEngine;

namespace DnfRaidDemo
{
    // Action selection uses authoritative gameplay state. Renderers resolve the
    // selected poses using recovered original ANI frames and timing.
    public static class RaidMotion
    {
        public struct Pose
        {
            public string Clip;
            public float Time;
            public bool Once;
            public int Facing;

            public Pose(string clip, float time, bool once, int facing)
            {
                Clip = clip;
                Time = time;
                Once = once;
                Facing = facing;
            }
        }

        public static bool BloodSwordWeapon(PlayerState p, float age)
        {
            return p.Hp > 0f && p.StunTime <= 0f && p.ActiveSkill == SkillId.BloodSword
                && p.ActionDuration > 0f && age >= 0f && age < p.ActionDuration
                && !p.ActionAirborne && p.JumpHeight <= .01f;
        }

        public static Pose Player(PlayerState p, bool walking, float loopTime, float extrapolation = 0)
        {
            if (p.Job == CharacterJob.Muse)
            {
                return MusePlayer(p, walking, loopTime, extrapolation);
            }

            if (p.Hp <= 0)
            {
                return new Pose("death", loopTime, true, p.Facing);
            }

            if (p.StunTime > 0)
            {
                return new Pose("hurt", loopTime, true, p.Facing);
            }

            float age = Mathf.Min(p.ActionDuration, p.ActionElapsed + extrapolation * p.ActionRate);
            bool action = p.ActionDuration > 0 && age < p.ActionDuration;

            if (action)
            {
                string clip;
                float time;

                if ((p.ActionAirborne || p.JumpHeight > .01f) &&
                    (p.ActiveSkill == SkillId.Basic || p.ActiveSkill == SkillId.BloodSword))
                {
                    clip = "air_attack";
                    time = age / p.ActionDuration * (6f / 18f);
                }
                else if (p.ActiveSkill == SkillId.ExtremeOverkill && !p.ActionOverkillFinish)
                {
                    clip = "sk_berserk";
                    time = age;
                }
                else if (p.ActiveSkill == SkillId.Basic)
                {
                    clip = p.ActionDashAttack
                        ? RaidDashAttack.Clip
                        : p.ActionFrenzy
                            ? RaidFrenzy.Clip(p.BasicComboStep)
                            : p.BasicComboStep == 0 ? "attack" : p.BasicComboStep == 1 ? "attack2" : "attack3";
                    time = age;
                }
                else if (SkillBook.Valid(p.ActiveSkill) && SkillBook.Get(p.ActiveSkill).Clip != null)
                {
                    // Skill clips are stretched over the action (clip fps = frames / duration at load).
                    clip = SkillBook.Get(p.ActiveSkill).Clip;
                    time = age;
                }
                else
                {
                    clip = "cast";
                    time = age / p.ActionDuration * (4f / 9f);
                }

                return new Pose(clip, time, true, p.ActionFacing == 0 ? p.Facing : p.ActionFacing);
            }

            if (p.JumpHeight > .001f || p.JumpVelocity > 0)
            {
                float flight = JumpFlight(p);

                if (flight < .08f)
                {
                    return new Pose("jump_takeoff", flight / .08f * (2f / 14f), true, p.Facing);
                }

                if (p.JumpVelocity > 0)
                {
                    return new Pose("jump_rise", (flight - .08f) * .68f, true, p.Facing);
                }

                return new Pose("jump_fall", Mathf.Max(0, -p.JumpVelocity / RaidSimulation.JumpGravityFor(p)), true, p.Facing);
            }

            if (p.LandingTime > 0)
            {
                return new Pose("land", .10f - p.LandingTime, true, p.Facing);
            }

            // 2026-11-20 (user: "걷는거 뛰는거 구분"): swordman.chr [move motion] = Move.ani ("walk", sm_body 98-105) and
            //  [dash motion] = Dash.ani ("run", 51-58). Same rule as the server's PlayerMotionKind (RaidSimulation.PlayerMotion.cs):
            //  running or the dodge -> Dash, otherwise moving -> Move.
            return new Pose(p.Running || p.DashTime > 0 ? "run" : walking ? "walk" : "idle", loopTime, false, p.Facing);
        }

        // 2026-12-10 time since take-off, from the launch speed this jump really had: with constant gravity and the sim's exact step
        //  v0^2 = v^2 + 2 g h, so a 도약 jump (+200 jump power) no longer starts with a negative clock (the take-off picture used to
        //  hang in the air for ~0.2 s and the fall picture for ~0.5 s). Equal to the old formula when there is no bonus.
        public static float JumpFlight(PlayerState p)
        {
            float g = RaidSimulation.JumpGravityFor(p);
            float v0 = Mathf.Sqrt(Mathf.Max(0f, p.JumpVelocity * p.JumpVelocity + 2f * g * Mathf.Max(0f, p.JumpHeight)));
            return (v0 - p.JumpVelocity) / g;
        }

        // [IMAGE POS] x of the body ANI minus the avatar sheets' standing origin (-232): Move.ani frames sit at -235.
        public static float BodyClipOffsetX(string clip)
        {
            return clip == "walk" ? -3f : 0f;
        }

        static Pose MusePlayer(PlayerState p, bool walking, float loopTime, float extrapolation)
        {
            if (p.Hp <= 0)
            {
                return new Pose("muse_death", loopTime, true, p.Facing);
            }

            if (p.StunTime > 0)
            {
                return new Pose("muse_hurt", loopTime, true, p.Facing);
            }

            float age = Mathf.Min(p.ActionDuration, p.ActionElapsed + extrapolation * p.ActionRate);

            if (p.ActionDuration > 0 && age < p.ActionDuration)
            {
                return new Pose(
                p.ActiveSkill == SkillId.Basic && (p.ActionAirborne || p.JumpHeight > .01f)
                    ? "muse_air_attack"
                    : SkillBook.Get(p.ActiveSkill, p.Job).Clip ?? "muse_idle",
                age, true, p.ActionFacing == 0 ? p.Facing : p.ActionFacing);
            }

            if (p.JumpHeight > .001f || p.JumpVelocity > 0)
            {
                float flight = JumpFlight(p);

                if (flight < .1f)
                {
                    return new Pose("muse_jump_takeoff", flight / .1f * .26f, true, p.Facing);
                }

                return new Pose(
                    p.JumpVelocity > 0 ? "muse_jump_rise" : "muse_jump_fall",
                    Mathf.Max(0, -p.JumpVelocity / RaidSimulation.JumpGravityFor(p)),
                    true,
                    p.Facing);
            }

            if (p.LandingTime > 0)
            {
                return new Pose("muse_jump_land", .1f - p.LandingTime, true, p.Facing);
            }

            return new Pose(walking || p.DashTime > 0 ? (p.Running ? "muse_run" : "muse_walk") : "muse_idle", loopTime, false, p.Facing);
        }

        // Atlas frame IDs retain transparent slots removed by packing. A missing atlas row is an
        // intentional empty frame, not permission to advance to the next visible sprite early.
        // Duration retimes a one-shot to its owning action window; a loop keeps its native cadence
        // but stops at Duration. Returning -1 means the playback window has ended.
        public static int AtlasFrame(int frameCount, float fps, float time, bool loop, float duration = 0f)
        {
            if (frameCount <= 0 || fps <= 0f || time < 0f || float.IsNaN(time) || float.IsInfinity(time))
            {
                return -1;
            }

            if (duration > 0f && time >= duration)
            {
                return -1;
            }

            float step = !loop && duration > 0f ? time / duration * frameCount : time * fps;

            if (!loop && duration <= 0f && step >= frameCount)
            {
                return -1;
            }

            if (loop)
            {
                step %= frameCount;
            }

            return Mathf.Clamp(Mathf.FloorToInt(step), 0, frameCount - 1);
        }

        public static int Frame(int[] frames, float fps, float[] durations, float time, bool once)
        {
            time = Mathf.Max(0, time);

            if (durations != null && durations.Length == frames.Length)
            {
                float total = 0;

                foreach (float duration in durations)
                {
                    total += Mathf.Max(.001f, duration);
                }

                if (once && time >= total)
                {
                    return frames[frames.Length - 1];
                }

                time %= total;

                for (int i = 0; i < frames.Length; i++)
                {
                    time -= Mathf.Max(.001f, durations[i]);

                    if (time < 0)
                    {
                        return frames[i];
                    }
                }

                return frames[frames.Length - 1];
            }

            int frame = Mathf.FloorToInt(time * fps);
            return frames[once ? Mathf.Min(frame, frames.Length - 1) : frame % frames.Length];
        }
    }
}
