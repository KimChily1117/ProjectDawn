#nullable disable
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        public bool RestoredNenDashBasic, RestoredNenStompContact;
        public int RestoredNenChainStep;
    }

    public static partial class SkillBook
    {
        internal static readonly HitSpec NenOrbitShotReaction = new HitSpec { Reaction = HitReaction.Damage, Push = 50f, Lift = 200f };
        internal static SkillDef StompFinish, DashFinish, DashThird, DashFourth;

        internal static SkillDef NenChainBase(int id) => System.Array.Find(
            All,
            d => d.OwnerJob == CharacterJob.FemaleNenMaster && d.SourceListIndex == id);

        internal static SkillDef NenChainVariant(SkillDef def, int n) => def.SourceListIndex == 84
            && n == 2 ? DashFinish : def.SourceListIndex == 84 && n == 3 ? DashThird : def.SourceListIndex == 84 && n == 4 ? DashFourth :
            def.SourceListIndex == 17 && n >= 8 ? StompFinish : def;
    }

    public partial class RaidSimulation
    {
        static bool NenChainLive(PlayerState p) => p.ActionDuration > 0f
            && p.ActionElapsed < p.ActionDuration
            && p.Job == CharacterJob.FemaleNenMaster;

        static int NenNextChain(PlayerState p, SkillDef def)
        {
            if (!NenChainLive(p))
            {
                return 0;
            }

            if (def.SourceListIndex == 84)
            {
                if (p.ActiveSkill == SkillId.Basic && p.RestoredNenDashBasic && p.ActionElapsed >= .40f)
                {
                    return 1;
                }

                if (p.ActiveSkill == def.Id && p.RestoredNenChainStep == 1 && p.ActionElapsed >= .20f)
                {
                    return 2;
                }

                if (p.ActiveSkill == def.Id && p.RestoredNenChainStep == 2 && p.ActionElapsed >= .24f)
                {
                    return 3;
                }

                if (p.ActiveSkill == def.Id && p.RestoredNenChainStep == 3 && p.ActionElapsed >= .25f)
                {
                    return 4;
                }
            }

            if (def.SourceListIndex == 17 && p.ActiveSkill == def.Id && p.RestoredNenStompContact &&
                p.RestoredNenChainStep >= 1 && p.RestoredNenChainStep < 8)
            {
                return p.RestoredNenChainStep + 1;
            }

            return 0;
        }

        void TrackNenStompContact(AttackZone z)
        {
            if (z.Skill < SkillBook.LegacySkillCount)
            {
                return;
            }

            var s = SkillBook.Get((SkillId)z.Skill);

            if (s.OwnerJob != CharacterJob.FemaleNenMaster || s.SourceListIndex != 17)
            {
                return;
            }

            var p = Players.Find(x => x.Id == z.OwnerId && x.ActionSequence == z.SourceAction);

            if (p != null && !p.RestoredNenStompContact)
            {
                p.RestoredNenStompContact = true;

                // Reuse Fighter.chr's base jump power for the rebound until a separate native impulse is known.
                if (p.RestoredNenChainStep < 8)
                {
                    p.JumpVelocity = 470f / 65f;
                    p.JumpSpeedGravity = false;
                }
            }
        }

        bool TryNenChainInput(PlayerState p, PlayerCommand cmd, float[] pending, RaidVector move, int facing)
        {
            if (!NenChainLive(p))
            {
                return false;
            }

            var active = SkillBook.Get(p.ActiveSkill);
            int next = p.ActiveSkill == SkillId.Basic && p.RestoredNenDashBasic || active.SourceListIndex == 84
                ? 84
                : active.SourceListIndex == 17 ? 17 : 0;

            if (next == 0)
            {
                return false;
            }

            var def = SkillBook.NenChainBase(next);

            if (NenNextChain(p, def) == 0)
            {
                return false;
            }

            if (cmd != null && cmd.Basic && next == 84)
            {
                return TrySkill(p, def.Id, move, facing);
            }

            return TryBufferedSkill(p, def.Id, pending, move, facing);
        }
    }
}
