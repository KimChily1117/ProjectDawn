#nullable disable
using System;
namespace DnfRaidDemo
{
    // 2026-12-01 (user, female Nen Master 광휘의 넨: "쓸 때 공중에 떠 있어야 하는데 적용 안 된 것 같다") -- source caster lift.
    //   * entering 1 queues a position move on the caster (14696bbb0, struct 1469609b0): target = the caster's (x, y, z) with
    //     z += [static data] 0 (.skl dungeon static 200), duration per axis = the Move ANI's own length (141e53240(ani, 0), 120 ms at
    //     speed 1), axis type 2 = linear (142aaee30 -> 14731cd90: start + (target - start) x elapsed / duration, truncated).
    //   * nothing else changes z until the release: the update sends passive object 25661 NenOfBrillianceExp (list/passiveobject.lst)
    //     height (the same call ends most air skills; the project's jump fall is its ordinary gravity).
    //  Project scale: source px x HitScale (1.15) = map px; map px / 65 = JumpHeight units (the HopSmash rule).
    //  Not modelled: the hold-to-charge release time (static 1 = 540 ms minimum, level column 4 = 1080 ms maximum; the action keeps
    //  the recorded 2117 ms release) and an interrupted lift (a cancelled action returns to the floor at once, as the other skill arcs).
    public partial class RaidSimulation
    {
        // the def's lift in source px at action time t (seconds, action clock)
        public static float CasterLiftPx(SkillDef def, float t)
        {
            var p = def?.CasterLift;

            if (p == null || p.Length < 2)
            {
                return 0f;
            }

            float ms = t * 1000f;

            if (ms <= p[0])
            {
                return p[1];
            }

            for (int i = 2; i + 1 < p.Length; i += 2)
            {
                if (ms > p[i])
                {
                    continue;
                }

                float span = p[i] - p[i - 2];
                return span <= 0f ? p[i + 1] : p[i - 1] + (p[i + 1] - p[i - 1]) * ((ms - p[i - 2]) / span);
            }

            return p[p.Length - 1];
        }

        // JumpHeight units while the lifting action runs (0 once it ended or was cancelled -- the fall then runs on JumpHeight)
        static float CasterLiftElevation(PlayerState player, float extrapolation)
        {
            if (player.ActionDuration <= 0f || player.ActionElapsed >= player.ActionDuration || player.Hp <= 0f || player.StunTime > 0f)
            {
                return 0f;
            }

            var def = SkillBook.Get(player.ActiveSkill);

            if (def.CasterLift == null)
            {
                return 0f;
            }

            float t = Math.Min(player.ActionDuration, player.ActionElapsed + extrapolation * player.ActionRate);
            return CasterLiftPx(def, t) * RaidPcSkills.HitScale / RaidPlayerAttackBoxes.JumpPx;
        }

        // the action reaches its end this tick: the release enters the jump state at the held height with no vertical speed
        void FinishCasterLift(PlayerState player, float nextActionTime)
        {
            if (player.ActionDuration <= 0f || player.Hp <= 0f || player.StunTime > 0f)
            {
                return;
            }

            if (player.ActionElapsed >= player.ActionDuration || nextActionTime < player.ActionDuration)
            {
                return;
            }

            var def = SkillBook.Get(player.ActiveSkill);

            if (def.CasterLift == null || !def.CasterLiftFalls)
            {
                return;
            }

            float h = CasterLiftPx(def, player.ActionDuration) * RaidPcSkills.HitScale / RaidPlayerAttackBoxes.JumpPx;

            if (h <= player.JumpHeight)
            {
                return;
            }

            player.JumpHeight = h;
            player.JumpVelocity = 0f;
            player.JumpSpeedGravity = false; // the drop after a lift falls with the base gravity
        }

        // map px above the floor at which a hit of this def is created `delay` seconds into the action (the caster's height then plus
        //  the def's object z); BoxHeightPx of a non-following zone
        static float CasterLiftHitHeightPx(PlayerState player, SkillDef def, float delay)
        {
            float now = PlayerHeightPx(player);

            if (def?.CasterLift == null)
            {
                return now;
            }

            return player.JumpHeight * RaidPlayerAttackBoxes.JumpPx + (CasterLiftPx(
                def,
                delay) + def.CasterLiftObjectZ) * RaidPcSkills.HitScale; // ground-only cast
        }
    }
}
