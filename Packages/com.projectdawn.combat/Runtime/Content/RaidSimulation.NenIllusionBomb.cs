#nullable disable
using System;
using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        // 2026-12-03 환영폭쇄 (Illusion Bomb, nenmaster_69, skill/fighter/illusionbomb.skl). Snapshot v91.
        //  NenStandingIllusion: the build switch "#119 의지를 담은 넨 not learned" -- the illusion (nenmaster_8) then stands for its
        //  7 s and #69 turns it into a bomb. Default false = the Lv95+ build the sim always had (the clone rushes and detonates once).
        public bool NenStandingIllusion;
        public int NenIllusionBornTick, NenIllusionUntilTick, NenIllusionRoom, NenIllusionFacing;
        public RaidVector NenIllusionPos;
    }

    public static partial class SkillBook
    {
        static SkillDef nenStandingIllusion;

        // kensin.skl [reference skill] 69: with #69 learned the cool time is 10000 ms (not 7000) and the cast is allowed out of [attack];
        //  the explosion replaces the rush hit, so the standing variant has no hit of its own.
        internal static SkillDef NenStandingIllusionDef(SkillDef original)
        {
            lock (NenEvolutionVariants)
            {
                if (nenStandingIllusion != null && nenStandingIllusion.Id == original.Id)
                {
                    return nenStandingIllusion;
                }

                var d = original.Copy();
                d.Hits = new HitSpec[0];
                d.Cooldown = 10f;
                return nenStandingIllusion = d;
            }
        }

        // illusionbomb.atk: [damage reaction] [damage] [push aside] 50 [lift up] 100 (hit ordinal 1 of nenmaster_8; the rush hit is ordinal 0)
        public static readonly HitSpec NenIllusionBombReaction = new HitSpec { Reaction = HitReaction.Damage, Push = 50f, Lift = 100f };
    }

    public partial class RaidSimulation
    {
        // fighterillusionbomb.mob [width] 50 30 (source px) -> the illusion's body rectangle (half sizes), drawn at the player scale 1.15.
        //  hurt rectangle is the nearest proven geometry.
        static readonly Vector2 NenIllusionBodyHalf = new Vector2(
            25f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
            15f * RaidPcSkills.HitScale / RaidPcSkills.PxY);
        // illusionbombeffect_00.ani [ATTACK BOX] -95 -34 -88 185 73 174 on frames 0..5 (6 x 60 ms): box centre (-2.5, +2.5) px,
        public const int NenIllusionBombHit = 1;
        public const float NenIllusionLifeSeconds = 7f, NenIllusionBombZ = 50f, NenIllusionBombActive = .36f;
        static readonly Vector2 NenIllusionBombOffset = new Vector2(
            -2.5f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
            -2.5f * RaidPcSkills.HitScale / RaidPcSkills.PxY);
        static readonly Vector2 NenIllusionBombHalf = new Vector2(
            92.5f * RaidPcSkills.HitScale / RaidPcSkills.PxX,
            36.5f * RaidPcSkills.HitScale / RaidPcSkills.PxY);

        public bool NenIllusionAlive(PlayerState p) => p.NenIllusionUntilTick > TickIndex;

        static bool NenStandingCast(PlayerState p, SkillDef def) =>
            p.NenStandingIllusion && def.OwnerJob == CharacterJob.FemaleNenMaster && def.SourceListIndex == 8;

        // after the cast: the illusion appears when the 0.2 s casting phase ends (kensin.skl [casting time] 200) and stands 7 s
        //  (kensin level 1 duration column 7000 ms). A recast replaces the old illusion without exploding it.
        void StartNenIllusion(PlayerState p, SkillDef def)
        {
            if (!NenStandingCast(p, def))
            {
                return;
            }

            int born = TickIndex + RaidSetEffects.Ticks((int)Math.Round(200f / p.ActionRate));
            p.NenIllusionBornTick = born;
            p.NenIllusionUntilTick = born + RaidSetEffects.Ticks((int)(NenIllusionLifeSeconds * 1000f));
            p.NenIllusionRoom = p.RoomId;
            p.NenIllusionFacing = p.Facing < 0 ? -1 : 1;
            p.NenIllusionPos = p.Position;
            Emit("NenIllusionStart", p.Position, 0f, p.Id);
        }

        // re-press of the skill key while the illusion stands (kensin key re-input -> handler 140d62cd0, skill id 0x45) explodes it
        bool TryNenIllusionRepress(PlayerState p, SkillDef def)
        {
            if (!NenStandingCast(p, def) || !NenIllusionAlive(p) || TickIndex < p.NenIllusionBornTick)
            {
                return false;
            }

            ExplodeNenIllusion(p, 1);
            return true;
        }

        // enemy contact (handler 140d623c0 -> 140d5e200). Runs every tick for the owner.
        void TickNenIllusion(PlayerState p)
        {
            if (p.NenIllusionUntilTick == 0)
            {
                return;
            }

            if (p.Hp <= 0 || p.Departed)
            {
                p.NenIllusionUntilTick = 0;
                return;
            }

            if (!NenIllusionAlive(p))
            {
                p.NenIllusionUntilTick = 0;
                return;
            } // expired: the illusion just vanishes (no call site explodes it)
            if (TickIndex < p.NenIllusionBornTick)
            {
                return;
            }

            var probe = new AttackZone
            {
                FromPlayer = false,
                RoomId = p.NenIllusionRoom,
                Center = p.NenIllusionPos,
                HalfSize = NenIllusionBodyHalf,
                Facing = p.NenIllusionFacing,
                Shape = ZoneShape.Box
            };

            if (NenObjectReached(probe))
            {
                ExplodeNenIllusion(p, 0);
            }
        }

        void ExplodeNenIllusion(PlayerState p, int reason)
        {
            var def = SkillBook.Get(SkillBook.NenChainBase(8).Id);
            var hit = def.Hits.Length > 0 ? def.Hits[0] : null;
            // damage: the .skl [damage group] `attack` rate (illusionbomb.skl level coefficient) = the same rate the #119 rush hit uses
            //  (both groups carry base attack 1); every other factor is the shared cast multiplier (attack term, job / RaidBalance rate, party, set).
            float rate = hit != null ? hit.Damage : 17.84f;
            var vp = RaidVpEffects.Of(p, def.Id);
            float power = CastDamageMultiplier(p, def.Id, def, vp);
            var spec = new HitSpec
            {
                Delay = 0f,
                Active = NenIllusionBombActive,
                Offset = NenIllusionBombOffset,
                Half = NenIllusionBombHalf
            };
            var offset = new Vector2(NenIllusionBombOffset.x * p.NenIllusionFacing, NenIllusionBombOffset.y);
            float size = vp.Range * SetRange(p);
            var pos = p.NenIllusionPos;
            AddZone(new AttackZone
            {
                FromPlayer = true,
                RoomId = p.NenIllusionRoom,
                OwnerId = p.Id,
                Skill = (int)def.Id,
                SourceAction = -1 - TickIndex,
                HitIndex = NenIllusionBombHit,
                Tag = def.Name,
                Center = pos + offset,
                Offset = offset,
                Facing = p.NenIllusionFacing,
                HalfSize = NenIllusionBombHalf * size,
                Shape = ZoneShape.Box,
                Age = 0f,
                ActiveTime = NenIllusionBombActive,
                Recovery = 0f,
                Damage = rate * power,
                PlaybackRate = 1f,
                BoxEntry = RaidPlayerAttackBoxes.Bind(def.Key, NenIllusionBombHit, spec),
                BoxHeightPx = NenIllusionBombZ
            });
            p.NenIllusionUntilTick = 0; // flag set: the illusion is gone, it cannot explode a second time
            Emit("NenIllusionBomb", pos, reason, p.Id);
            var evt = Events[Events.Count - 1];
            evt.Facing = p.NenIllusionFacing;
            evt.SourceAction = -1 - TickIndex;
            evt.Skill = (int)def.Id;
            evt.HitIndex = NenIllusionBombHit;
        }
    }
}
