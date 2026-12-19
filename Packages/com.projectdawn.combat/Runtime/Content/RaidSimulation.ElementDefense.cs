#nullable disable
using System;
using ProjectDawn.Combat;
using V = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public int RestoredDecoyUntil, RestoredDecoyRoom, RestoredDecoyBuffUntil;
        public V RestoredDecoyOrigin;
        public bool RestoredKeepFailed;
    }

    public partial class RaidSimulation
    {
        static readonly SkillDef PhaseShift = Array.Find(
            SkillBook.All,
            s => s.OwnerJob == CharacterJob.FemaleElementalist && s.SourceListIndex == 3);

        void UpdateDecoyPickup(PlayerState caster)
        {
            if (caster.RestoredDecoyUntil <= TickIndex || caster.Hp <= 0 || caster.Departed || caster.RoomId != caster.RestoredDecoyRoom)
            {
                return;
            }

            foreach (var ally in Players)
            {
                if (ally.Hp <= 0 || ally.Departed || ally.RoomId != caster.RestoredDecoyRoom)
                {
                    continue;
                }

                var delta = ally.Position - caster.RestoredDecoyOrigin;

                // Use the Decoy.obj pickup attack box (source coordinates include an elevated sprite).
                if (delta.x < -17 * ElementPixelX || delta.x > 18 * ElementPixelX || Math.Abs(delta.y) > 12 * ElementPixelY)
                {
                    continue;
                }

                ally.RestoredDecoyBuffUntil = TickIndex + SourceBuffTicks(28);
                caster.RestoredDecoyUntil = 0;
                Emit("DecoyPickup", ally.Position, 25, ally.Id);
                break;
            }
        }

        // 2026-12-01 Blink (skill 423, live skill/mage/blink.skl): [executable states] stand attack dash jump damage down -> besides the ordinary
        static readonly SkillDef Blink = Array.Find(
            SkillBook.All,
            s => s.OwnerJob == CharacterJob.FemaleElementalist && s.SourceListIndex == ElementalistEngineSource.BlinkSkillIndex);

        bool TryHitEscape(PlayerState p, PlayerCommand cmd, float[] pending, V move)
        {
            if (p.Job != CharacterJob.FemaleElementalist || cmd == null || (p.StunTime <= 0 && p.RestoredDownUntil <= TickIndex))
            {
                return false;
            }

            var pick = cmd.Pressed(PhaseShift.Id) ? PhaseShift : Blink != null && cmd.Pressed(Blink.Id) ? Blink : null;

            if (pick == null)
            {
                return false;
            }

            pending[(int)pick.Id] = 0;
            return TrySkill(p, pick.Id, move);
        }

        // CNBlink state 0xc4, sub-state 0 update (14701e150, after vt688(0) = const data key 0 = 0 ms): target = position + x: left input -static[0] px,
        //  right input +static[0] px, no input at all -> facing direction x static[0] (a vertical input alone moves y only); y: up input -static[1] px,
        //  down input +static[1] px (the project's move axis passes the sign as Phase Shift does); the walkable limit is searched (ArenaMoveFor);
        //  the position is set at once, motion BlinkJump 230 ms follows. No invincibility call exists in the class.
        void BlinkMove(PlayerState p, V move)
        {
            int sx = move.x > .0001f ? 1 : move.x < -.0001f ? -1 : 0, sy = move.y > .0001f ? 1 : move.y < -.0001f ? -1 : 0;

            if (sx == 0 && sy == 0)
            {
                sx = p.Facing < 0 ? -1 : 1;
            }

            p.Position = ArenaMoveFor(
                p,
                p.Position,
                p.Position + new V(
                    sx * ElementalistEngineSource.BlinkXPx * ElementPixelX,
                    sy * ElementalistEngineSource.BlinkYPx * ElementPixelY));
            p.StunTime = 0;
            p.RestoredDownUntil = 0;
            p.ActionRate = 1f;
        }

        void WarpFromHit(PlayerState p, V move)
        {
            //  (level > 0) -> Blink replaces the warp (and its decoy). Every Elementalist has Blink in the project, so the warp is off.
            if (Blink != null)
            {
                return;
            }

            p.RestoredDecoyRoom = p.RoomId;
            p.RestoredDecoyOrigin = p.Position;
            p.RestoredDecoyUntil = TickIndex + SourceBuffTicks(30f);
            //  normalised vector); no input -> away from the facing.
            int sx = move.x > .0001f ? 1 : move.x < -.0001f ? -1 : 0, sy = move.y > .0001f ? 1 : move.y < -.0001f ? -1 : 0;

            if (sx == 0 && sy == 0)
            {
                sx = -p.Facing;
            }

            p.Position = ArenaMoveFor(
                p,
                p.Position,
                p.Position + new V(
                    sx * ElementalistEngineSource.PhaseShiftXPx * ElementPixelX,
                    sy * ElementalistEngineSource.PhaseShiftYPx * ElementPixelY));
            p.JumpHeight = p.JumpVelocity = p.StunTime = 0;
            p.RestoredDownUntil = 0;
            p.Invulnerable = Math.Max(p.Invulnerable, .5f);
            p.ActionRate = 1f;
        }

        float DecoySpeed(PlayerState p) => p.RestoredDecoyBuffUntil > TickIndex ? .10f : 0f;

        //  Start body attack boxes -- frame 6 (the sensor box), frame 7 none, frames 8-9 a small box (ElementalistEngineSource.KeepOutLate*).
        //  The first target decides (141166fa0 keeps the first target): an ordinary corridor mob is grabbed (ABody + hold object, hit 1); a
        //  non-grabbable target (boss, elite, other objects) -> KeepOutSuccessBody + KeepOutfail object (hit 2), the skill ends after the
        //  180 ms body; nothing hit -> KeepOutFail_Body, no object (sub-state 1 creates it only with a target), the same short end.
        bool KeepOutContact(AttackZone sensor)
        {
            if (sensor.HitIndex != 0)
            {
                return false;
            }

            float gap = ElementalistEngineSource.KeepOutGapMs * .001f, late = ElementalistEngineSource.KeepOutLateMs * .001f;
            bool last = sensor.Age + FixedStep * sensor.PlaybackRate >= sensor.ActiveTime;
            NabelObjective held = null;
            bool contact = false;

            if (sensor.Age < gap || sensor.Age >= late)
            {
                if (sensor.Age >= late)
                {
                    var origin = sensor.Center - sensor.Offset;
                    sensor.Offset = new V(
                        ElementalistEngineSource.KeepOutLateCenterXPx * ElementPixelX * sensor.Facing,
                        ElementalistEngineSource.KeepOutLateCenterYPx * ElementPixelY);
                    sensor.Center = origin + sensor.Offset;
                    sensor.HalfSize = new V(
                        ElementalistEngineSource.KeepOutLateHalfXPx * ElementPixelX,
                        ElementalistEngineSource.KeepOutLateHalfYPx * ElementPixelY);
                }

                held = NabelObjectives.Find(o => o.Active && o.Hp > 0 && o.RoomId == sensor.RoomId && o.Kind == NabelObjectiveKind.CorridorMob &&
                    !NabelMobElite(o.Variant) && Intersects(sensor, o.Position, NabelMobHalf(o.Variant)));
                contact = held != null || ElementObjectContact(sensor);
            }

            if (!contact && !last)
            {
                return true;
            }

            var owner = Players.Find(p => p.Id == sensor.OwnerId && p.RoomId == sensor.RoomId && p.ActionSequence == sensor.SourceAction);

            if (owner != null)
            {
                owner.RestoredKeepFailed = held == null;

                if (held == null)
                {
                    float end = ElementalistEngineSource.KeepOutShortEndMs * .001f;

                    if (owner.ActionDuration > end)
                    {
                        owner.ActionDuration = end;
                        owner.AttackTime = Math.Max(0f, (end - owner.ActionElapsed) / Math.Max(.0001f, owner.ActionRate));
                    }
                }
            }

            foreach (var z in Zones.ToArray())
            {
                if (!z.FromPlayer
                    || z.RoomId != sensor.RoomId
                    || z.OwnerId != sensor.OwnerId
                    || z.SourceAction != sensor.SourceAction
                    || z.Skill != sensor.Skill
                    || z.HitIndex == 0)
                {
                    continue;
                }

                if (z.HitIndex != (held != null ? 1 : 2) || !contact)
                {
                    RemoveZone(z);
                }
                else if (held != null)
                {
                    z.Center = held.Position + z.Offset;
                    held.State = 2;
                    held.StateStartTick = TickIndex;
                    held.NextActionTick = TickIndex + SourceBuffTicks(-z.Age + z.ActiveTime);

                    // 2026-12-08 (user: "모든 캐릭터 무적기"): keepout.skl explain -- invincible from the doll's attach until it explodes,
                    //  only when a grabbable target was caught (Research/closing-20261208/skills-original.md)
                    if (owner != null)
                    {
                        owner.Invulnerable = Math.Max(owner.Invulnerable, SourceBuffTicks(-z.Age + z.ActiveTime) * FixedStep);
                    }
                }
            }

            RemoveZone(sensor);
            return true;
        }
    }
}
