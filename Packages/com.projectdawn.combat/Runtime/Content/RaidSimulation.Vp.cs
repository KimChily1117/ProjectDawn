#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
namespace DnfRaidDemo
{
    // v139 VP effects in the authoritative simulation (RaidVpEffects): every hook is a no-op for a skill without a chosen VP.
    public partial class RaidSimulation
    {
        // a VP with charges ("2회 스택형"): ChargesUsed counts spent charges, Cooldowns[i] is the running recharge ("1회 충전 쿨타임 20초")
        static bool VpCanCast(PlayerState p, int index, VpEffect vp) => vp.Charges > 0
            ? p.ChargesUsed[index] < vp.Charges
            : p.Cooldowns[index] <= 0f;

        static void VpSpendCooldown(PlayerState p, int index, VpEffect vp, float cooldown)
        {
            if (vp.Charges > 0)
            {
                p.ChargesUsed[index]++;

                if (p.Cooldowns[index] <= 0f)
                {
                    p.Cooldowns[index] = vp.ChargeSeconds;
                }

                return;
            }

            p.Cooldowns[index] = cooldown * vp.Cool;
        }

        // per tick after the cool times ran down: a finished recharge returns one charge and starts the next while any is spent
        void VpRecharge(PlayerState p)
        {
            for (int i = 0; i < p.ChargesUsed.Length; i++)
            {
                if (p.ChargesUsed[i] <= 0 || p.Cooldowns[i] > 0f)
                {
                    continue;
                }

                var vp = RaidVpEffects.Of(p, (SkillId)i);
                p.ChargesUsed[i]--;

                if (p.ChargesUsed[i] > 0 && vp.ChargeSeconds > 0f)
                {
                    p.Cooldowns[i] = vp.ChargeSeconds;
                }
            }
        }

        // 2026-12-10: how long a skill press stays buffered. During a VP whose text says "후딜레이를 캔슬" the press waits for the cancel
        //  point (the last hit's end, VpOnCast) instead of expiring after 0.35 s, so a press made during the hits still comes out at the
        //  cancel. A normal skill during attack recovery gets four additional 60 Hz ticks.
        //  This does not extend the network age limit or the jump and dodge queues.
        public const float SkillRecoveryGrace = 4f / 60f;
        float VpCancelBuffer(PlayerState p)
        {
            if (p.ActionElapsed < p.ActionDuration && SkillBook.Valid(p.ActiveSkill) && RaidVpEffects.Of(p, p.ActiveSkill).CancelAfterHits)
            {
                return Mathf.Max(InputBufferSeconds, p.AttackTime + InputBufferSeconds);
            }

            return InputBufferSeconds + (p.AttackTime > 0f ? SkillRecoveryGrace : 0f);
        }

        // the cast itself: HP cost, invulnerability, recovery cancel, the speed buff, the miss watch
        void VpOnCast(PlayerState p, SkillId skill, SkillDef def, VpEffect vp)
        {
            if (vp.HpCost > 0f)
            {
                p.Hp = Mathf.Max(1f, p.Hp - p.Hp * vp.HpCost);
            }

            if (vp.Invulnerable)
            {
                p.Invulnerable = Mathf.Max(p.Invulnerable, def.Duration / p.ActionRate);
            }

            if (vp.CancelAfterHits && def.Hits.Length > 0)
            {
                float last = 0f;

                foreach (var h in def.Hits)
                {
                    last = Mathf.Max(last, h.Delay + h.Telegraph + h.Active + (Math.Max(1, h.Repeat) - 1) * h.Interval);
                }

                p.AttackTime = Mathf.Min(p.AttackTime, last / p.ActionRate);
            }

            if (vp.MissCooldown > 0f)
            {
                p.VpMissSkill = (int)skill;
                p.VpMissSeq = p.ActionSequence;
                p.VpHits = 0;
            }
        }

        bool UpdateBerserkerLink(PlayerState p, PlayerCommand command, float[] buffer, Vector2 move)
        {
            if (p.Job != CharacterJob.Berserker || p.ActionDuration <= 0 || p.ActionElapsed >= p.ActionDuration)
            {
                return false;
            }

            var current = p.ActiveSkill;
            int vp = RaidVpEffects.Choice(p, current);

            if (current == SkillId.BloodyRave && vp == 2)
            {
                float dt = p.ActionRate * FixedStep;

                if (command != null && command.SkillHold && p.VpBerserkerHeldTicks < Math.Round(5f / FixedStep) &&
                   p.ActionElapsed >= RaidPcSkills.RaveAttractEnd - dt && p.ActionElapsed < RaidPcSkills.RaveAttractEnd + dt)
                {
                    p.VpBerserkerHeldTicks++;
                    p.ActionElapsed -= dt;
                    p.AttackTime += FixedStep;

                    foreach (var zone in Zones)
                    {
                        if (zone.FromPlayer && zone.OwnerId == p.Id && zone.SourceAction == p.ActionSequence && zone.Age < 0)
                        {
                            zone.Age -= dt;
                        }
                    }
                }

                return false;
            }

            SkillId first, second;
            float release;

            if (current == SkillId.BloodyRave && vp == 1)
            {
                first = SkillId.BloodBoom;
                second = SkillId.FatalBlood;
                release = RaidPcSkills.RaveVp1PreInput; // 2026-12-10 round 2: the start body's 'preInputSkillTiming' (495 ms), was the base slash 1.12 s
            }
            else if (current == SkillId.BloodSnatch && vp == 1)
            {
                first = SkillId.OutrageBreak;
                second = SkillId.BrutalCrusher;
                release = .920f;
            }
            else if (current == SkillId.BrutalCrusher && vp == 2)
            {
                first = SkillId.BloodSnatch;
                second = SkillId.OutrageBreak;
                release = SkillBook.Get(current).Hits[0].Delay;
            }
            else
            {
                return false;
            }

            if (p.ActionElapsed > release + p.ActionRate * FixedStep)
            {
                return false;
            }

            // 2026-12-10: also a press still in the input buffer (pressed on / just before the Rave's first tick -- the original "선입력")
            bool firstIn = command != null && command.Pressed(first) || buffer[(int)first] >= Elapsed;
            bool secondIn = command != null && command.Pressed(second) || buffer[(int)second] >= Elapsed;

            if (firstIn || secondIn)
            {
                var next = firstIn ? first : second;

                if (VpCanCast(p, (int)next, RaidVpEffects.Of(p, next)) && p.Mp >= RaidPieceEffects.MpCost(p, SkillBook.Get(next).Mp))
                {
                    p.VpBerserkerLink = (int)next;
                    p.VpBerserkerLinkSeq = p.ActionSequence;
                    buffer[(int)next] = 0f;
                }
            }

            if (p.VpBerserkerLinkSeq != p.ActionSequence
                || p.VpBerserkerLink == 0
                || p.ActionElapsed < release - p.ActionRate * FixedStep * .25f)
            {
                return false;
            }

            int previous = p.ActionSequence;
            var linked = (SkillId)p.VpBerserkerLink;
            p.VpBerserkerLink = 0;

            if (!TrySkill(p, linked, move, p.Facing))
            {
                return false;
            }

            if (current == SkillId.BloodyRave)
            {
                float extra = 0f;

                for (int i = Zones.Count - 1; i >= 0; i--)
                {
                    var z = Zones[i];

                    if (z.FromPlayer && z.OwnerId == p.Id && z.SourceAction == previous && z.Skill == (int)current)
                    {
                        extra += z.Damage;
                        RemoveZone(z);
                    }
                }

                AttackZone last = null;

                foreach (var z in Zones)
                {
                    if (z.FromPlayer
                        && z.OwnerId == p.Id
                        && z.SourceAction == p.ActionSequence
                        && (last == null || z.HitIndex > last.HitIndex))
                    {
                        last = z;
                    }
                }

                if (last != null)
                {
                    last.Damage += extra;
                }

                p.VpBerserkerReplacedSeq = previous;
            }

            return true;
        }

        bool TrySnatchTarget(PlayerState owner)
        {
            Vector2 destination = owner.Position;
            int rank = -1;
            float strength = -1f, nearest = float.MaxValue;

            void Consider(Vector2 point, int priority, float maxHp)
            {
                var delta = point - owner.Position;
                float dx = delta.x * RaidPcSkills.PxX / RaidPcSkills.HitScale;
                float dy = delta.y * RaidPcSkills.PxY / RaidPcSkills.HitScale;
                float distance = dx * dx + dy * dy;

                if (Math.Abs(dx) > 600f || Math.Abs(dy) > 200f || priority < rank ||
                   priority == rank && (maxHp < strength || maxHp == strength && distance >= nearest))
                {
                    return;
                }

                destination = point;
                rank = priority;
                strength = maxHp;
                nearest = distance;
            }

            if (!NabelCorridor && owner.RoomId == BossRoomId && Boss.Hp > 0 && !BossUntargetable && Boss.TransitionTime <= 0)
            {
                Consider(Boss.Position, 2, Boss.MaxHp);
            }

            foreach (var mob in NabelObjectives)
            {
                if (mob.Active && mob.Hp > 0 && mob.RoomId == owner.RoomId && mob.Kind == NabelObjectiveKind.CorridorMob)
                {
                    Consider(mob.Position, NabelMobElite(mob.Variant) ? 1 : 0, mob.MaxHp);
                }
            }

            if (rank < 0)
            {
                return false;
            }

            if (Math.Abs(destination.x - owner.Position.x) > .001f)
            {
                owner.Facing = destination.x > owner.Position.x ? 1 : -1;
            }

            owner.Position = ArenaMoveFor(
                owner,
                owner.Position,
                destination - new Vector2(owner.Facing * 50f * RaidPcSkills.HitScale / RaidPcSkills.PxX, 0f));
            return true;
        }

        // the speed buff ("모든 속도 10% 증가") multiplies action and move speed while it lasts
        //  2026-12-10 + the 드랍 더 비트 VP2 stage buff (static 15 = 100 -> +10 %, RaidSimulation.MuseVp.cs); the two add (stacking rule 미확인)
        float VpSpeed(PlayerState p) => (TickIndex < p.VpSpeedUntil ? 1.1f : 1f) + p.MuseVpStageSpeed;

        // damage taken during a cast with "받는 피해 감소"
        static float VpTaken(PlayerState p)
        {
            if (p.ActionDuration <= 0f || p.ActionElapsed >= p.ActionDuration || !SkillBook.Valid(p.ActiveSkill))
            {
                return 1f;
            }

            if (p.ActiveSkill == SkillId.BloodyRave && p.ActionElapsed >= RaidPcSkills.RaveAttractEnd)
            {
                return 1f;
            }

            return RaidVpEffects.Of(p, p.ActiveSkill).Taken;
        }

        // a hit of a player's zone landed on an enemy
        void VpOnContact(AttackZone zone, int target)
        {
            var owner = Players.Find(q => q.Id == zone.OwnerId);

            if (owner == null || !SkillBook.Valid((SkillId)zone.Skill))
            {
                return;
            }

            var vp = RaidVpEffects.Of(owner, (SkillId)zone.Skill);

            if (owner.VpMissSeq != 0 && zone.SourceAction == owner.VpMissSeq)
            {
                owner.VpHits++;
            }

            if (vp.PinchSeconds > 0f)
            {
                owner.VpPinchTime = vp.PinchSeconds; // v141 Blood Boom VP1
            }

            if (vp.Heal > 0f && zone.Skill != (int)SkillId.BloodyRave && owner.VpHealSeq != zone.SourceAction)
            {
                owner.VpHealSeq = zone.SourceAction;
                owner.Hp = Mathf.Min(owner.MaxHp, owner.Hp + owner.MaxHp * vp.Heal);
                Emit("VpHeal", owner.Position, owner.MaxHp * vp.Heal, owner.Id);
            }

            if (vp.HealPerEnemy > 0f)
            {
                if (owner.VpHealSeq != zone.SourceAction)
                {
                    owner.VpHealSeq = zone.SourceAction;
                    owner.VpHealCount = 0;
                }

                if (owner.VpHealCount < 6 && Array.IndexOf(owner.VpHealTargets, target, 0, owner.VpHealCount) < 0)
                {
                    owner.VpHealTargets[owner.VpHealCount++] = target;
                    owner.Hp = Mathf.Min(owner.MaxHp, owner.Hp + owner.MaxHp * vp.HealPerEnemy);
                    Emit("VpHeal", owner.Position, owner.MaxHp * vp.HealPerEnemy, owner.Id);
                }
            }
        }

        // "피격된 적이 없으면 남은 쿨타임 3초로 감소" once the watched cast is over
        void VpCheckMiss(PlayerState p)
        {
            if (p.VpMissSeq == 0)
            {
                return;
            }

            if (p.ActionSequence == p.VpMissSeq && p.ActionDuration > 0f && p.ActionElapsed < p.ActionDuration)
            {
                return;
            }

            if (p.VpHits == 0 && p.VpMissSkill > 0 && p.VpMissSkill < p.Cooldowns.Length)
            {
                var vp = RaidVpEffects.Of(p, (SkillId)p.VpMissSkill);
                p.Cooldowns[p.VpMissSkill] = Mathf.Min(p.Cooldowns[p.VpMissSkill], vp.MissCooldown);
            }

            p.VpMissSeq = 0;
        }
    }
}
