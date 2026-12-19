#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    //   * the second slash faces the held key (so it can turn round) and moves only with a key (RaidLungeStage stage 2).
    //  Here: the press is the simulation's own buffered press (a press shortly before 240 ms is taken at 240 ms: the project's input
    //  re-press jumps the source clock to the second body's start and no re-press ends the cast there.
    public static class RaidBloodScratch
    {
        public const float InputOpen = .24f, SecondAt = .60f; // 'Start Input'; bloodscratcha_body.ani's length = the second body's start
    }

    //     lerp(0, 100, t - static[0] 30, static[1] - static[0]) (clamped);
    //     motion speed = lerp(static[6] 150 %, static[7] 100 %) (an uncharged hop plays faster);
    //   * shockwave size lerp(static[11] 128 %, static[12] 192 %) (the .skl tooltip "충격파 범위 비율 <정수> ~ <정수>%").
    //  The move-speed stat does not enter this code (the distance is the static data); attack speed plays the whole motion faster (action clock).
    public static class RaidHopSmash
    {
        public const float HoldMin = .03f, HoldMax = .2f, DistMin = 50f, DistMax = 200f, HeightMin = 92f, HeightMax = 162f;
        public const float SpeedUncharged = 1.5f, SpeedCharged = 1f, WaveMin = 1.28f, WaveMax = 1.92f;
        public const float ReadyLength = .4f, RiseUntil = .36f, LandAt = .6f; // hopsmashready_body; hopsmashattack_body frame 6 / 10 starts
        static float Lerp(float a, float b, float t) => a + (b - a) * Mathf.Clamp(t, 0f, 1f);

        public static float DistanceWorld(float charge) => Lerp(DistMin, DistMax, charge) * RaidPcSkills.HitScale / RaidPcSkills.PxX;

        public static float WaveScale(float charge) => Lerp(WaveMin, WaveMax, charge);

        // forward offset (source px) and height (source px) t seconds into the attack body (action clock)
        public static float Forward(float charge, float t)
        {
            float d = Lerp(DistMin, DistMax, charge);

            if (t <= 0f)
            {
                return 0f;
            }

            if (t < RiseUntil)
            {
                return .8f * d * t / RiseUntil;
            }

            if (t < LandAt)
            {
                return .8f * d + .2f * d * (t - RiseUntil) / (LandAt - RiseUntil);
            }

            return d;
        }

        public static float Height(float charge, float t)
        {
            float h = Lerp(HeightMin, HeightMax, charge);

            if (t <= 0f || t >= LandAt)
            {
                return 0f;
            }

            if (t < RiseUntil)
            {
                float u = t / RiseUntil;
                return h * (2f * u - u * u);
            }

            float v = (t - RiseUntil) / (LandAt - RiseUntil);
            return h * (1f - v * v);
        }
    }

    public partial class RaidSimulation
    {
        // 2026-12-10 Blood Scratch's second slash on the re-press (RaidBloodScratch above). `pending` = the player's input buffer,
        //  `moveX` = the sideways input of this tick, `step` = source seconds one tick advances.
        void TickBloodScratchSecond(PlayerState p, float[] pending, float moveX, float step)
        {
            if (p.ActiveSkill != SkillId.BloodScratch || p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration
                || p.ActionElapsed >= RaidBloodScratch.SecondAt || SkillBook.For(p, SkillId.BloodScratch)?.Lunges == null)
            {
                return; // not casting, or the second slash already runs
            }

            int slot = (int)SkillId.BloodScratch;
            bool pressed = pending[slot] > 0f && pending[slot] >= Elapsed;
            int action = p.ActionSequence;

            if (pressed && p.ActionElapsed >= RaidBloodScratch.InputOpen)
            {
                pending[slot] = 0f;
                float skip = RaidBloodScratch.SecondAt - p.ActionElapsed;
                bool turn = moveX * p.Facing < -RaidPcLunge.KeyThreshold; // the held key is behind: the second slash turns round

                if (turn)
                {
                    p.Facing = -p.Facing;
                    p.ActionFacing = p.Facing;
                }

                foreach (AttackZone z in Zones)
                {
                    if (!z.FromPlayer || z.OwnerId != p.Id || z.SourceAction != action || z.Skill != slot || z.Age >= 0f)
                    {
                        continue; // only the hits that have not begun (the second slash's)
                    }

                    z.Age += skip;

                    if (turn)
                    {
                        z.Offset = new Vector2(-z.Offset.x, z.Offset.y);
                        z.Facing = p.Facing;
                        z.Center = p.Position + z.Offset;
                    }
                }

                p.ActionElapsed = RaidBloodScratch.SecondAt; // RaidPcLunge.Tick starts the second stage on this tick
                p.AttackTime = Mathf.Max(0f, p.AttackTime - skip / Mathf.Max(.01f, p.ActionRate));
                return;
            }

            if (p.ActionElapsed + step >= RaidBloodScratch.SecondAt)
            {
                // no re-press: the cast ends with the first body
                Zones.RemoveAll(z => z.FromPlayer && z.OwnerId == p.Id && z.SourceAction == action && z.Skill == slot && z.Age < 0f);
                p.ActionElapsed = p.ActionDuration = 0f; // like a cancelled action: the second body's sounds / effects never start
                p.AttackTime = 0f;
            }
        }

        // HopState: 0 none, 1 ready (charging), 2 jumping. HopCharge 0..1 (kept after the cast for presentation). HopStartX: the take-off x.
        void UpdateHopSmash(PlayerState p, PlayerCommand command)
        {
            bool live = p.ActiveSkill == SkillId.HopSmash && p.ActionDuration > 0f && p.ActionElapsed < p.ActionDuration;

            if (!live)
            {
                p.HopState = 0;
                return;
            }

            if (p.HopState == 1)
            {
                if (command != null && command.SkillHold && p.ActionElapsed < RaidHopSmash.HoldMax)
                {
                    return;
                }

                StartHopJump(
                    p,
                    Mathf.Clamp((p.ActionElapsed - RaidHopSmash.HoldMin) / (RaidHopSmash.HoldMax - RaidHopSmash.HoldMin), 0f, 1f));
            }

            if (p.HopState == 2)
            {
                float t = p.ActionElapsed - RaidHopSmash.ReadyLength;
                float target = p.HopStartX + RaidHopSmash.Forward(
                    p.HopCharge,
                    t) * RaidPcSkills.HitScale / RaidPcSkills.PxX * p.ActionFacing;
                p.Position = ArenaMoveFor(p, p.Position, new Vector2(target, p.Position.y));
            }
        }

        void StartHopJump(PlayerState p, float charge)
        {
            var def = SkillBook.Get(SkillId.HopSmash, p.Job);
            p.HopState = 2;
            p.HopCharge = charge;
            p.HopStartX = p.Position.x;
            p.ActionElapsed = RaidHopSmash.ReadyLength; // the ready pose ends on release: the attack body starts now
            p.ActionRate *= RaidHopSmash.SpeedUncharged + (RaidHopSmash.SpeedCharged - RaidHopSmash.SpeedUncharged) * charge;
            p.AttackTime = Mathf.Max(0f, def.Lock - RaidHopSmash.ReadyLength) / p.ActionRate;
            var vp = RaidVpEffects.Of(p, SkillId.HopSmash);
            float multiplier = CastDamageMultiplier(p, SkillId.HopSmash, def, vp);
            float wave = RaidHopSmash.WaveScale(charge);
            int hitIndex = 0;

            foreach (HitSpec hit in def.Hits)
            {
                bool shock = hit.Source == 1; // [damage info] finish_bs = the shockwave (hopsmashsub.obj)
                Vector2 offset = new Vector2(hit.Offset.x * p.ActionFacing * (shock ? wave : 1f), hit.Offset.y);
                AddZone(new AttackZone
                {
                    Center = p.Position + offset,
                    HalfSize = hit.Half * (shock ? wave : 1f) * MuseRules.RangeMultiplier(p, TickIndex) * SetRange(p),
                    Radius = hit.Radius * SetRange(p),
                    Shape = hit.Shape,
                    Telegraph = hit.Telegraph,
                    ActiveTime = hit.Active,
                    Recovery = hit.Recovery,
                    Damage = hit.Damage * multiplier,
                    Tag = def.Name,
                    Velocity = Vector2.zero,
                    FromPlayer = true,
                    RoomId = p.RoomId,
                    OwnerId = p.Id,
                    SourceAction = p.ActionSequence,
                    HitIndex = hitIndex++,
                    Skill = (int)SkillId.HopSmash,
                    Facing = p.ActionFacing,
                    Follow = true,
                    Offset = offset,
                    // 2026-12-10 the shockwave object (hopsmashsub.obj) plays at 100 % whatever the caster's speed (HitSpec.Detach;
                    //  CNHopSmash has no ANI-rate copy, Research/berserker-speed-scale-20261210/AUDIT.md section C): the cast clock up
                    //  to its creation, real time after it
                    PlaybackRate = shock && hit.Detach >= 0f ? 1f : p.ActionRate,
                    Age = shock && hit.Detach >= 0f
                        ? -(Mathf.Max(0f, hit.Detach - RaidHopSmash.ReadyLength) / p.ActionRate + Mathf.Max(0f, hit.Delay - hit.Detach))
                        : -Mathf.Max(0f, hit.Delay - RaidHopSmash.ReadyLength)
                });
            }
        }
    }
}
