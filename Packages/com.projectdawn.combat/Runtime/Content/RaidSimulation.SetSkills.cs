#nullable disable
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "나머지 방어구들도 다 구현으로 넣어, 이제 미구현은 없어"): per-set hooks for the 115 epic set equipment skills
    //  (Research/set-skills-20261211/INVENTORY.md). Each set implements its partial methods in its own file RaidSimulation.Set<id>.cs, so
    //  sets can be ported independently. Only the worn full set's hooks run (RaidPcLoadout.EffectSet). State: PlayerState.SetSkillI /
    //  SetSkillF (one worn set at a time owns both arrays; cleared when the set changes). 16205 칠흑 keeps RaidSimulation.HolyUnholy.cs.
    public partial class RaidSimulation
    {
        // per tick, after ApplyHolyUnholy (commands = this tick's inputs; EquipmentCommand = the B key [use command])
        void SetSkillsTick(PlayerState p, IReadOnlyList<PlayerCommand> commands)
        {
            int set = RaidPcLoadout.EffectSet(p);

            if (p.SetSkillOwner != set)
            {
                System.Array.Clear(p.SetSkillI, 0, p.SetSkillI.Length);
                System.Array.Clear(p.SetSkillF, 0, p.SetSkillF.Length);
                p.SetSkillOwner = set;
            }

            switch (set)
            {
                case 16201: Tick16201(p, commands); break;
                case 16202: Tick16202(p, commands); break;
                case 16203: Tick16203(p, commands); break;
                case 16204: Tick16204(p, commands); break;
                case 16206: Tick16206(p, commands); break;
                case 16207: Tick16207(p, commands); break;
                case 16208: Tick16208(p, commands); break;
                case 16209: Tick16209(p, commands); break;
                case 16210: Tick16210(p, commands); break;
                case 16211: Tick16211(p, commands); break;
                case 16212: Tick16212(p, commands); break;
            }
        }

        // a skill cast spent its MP (PieceSpendMp: every cast path)
        void SetSkillsCast(PlayerState p, SkillDef d)
        {
            switch (RaidPcLoadout.EffectSet(p))
            {
                case 16201: Cast16201(p, d); break;
                case 16202: Cast16202(p, d); break;
                case 16203: Cast16203(p, d); break;
                case 16204: Cast16204(p, d); break;
                case 16206: Cast16206(p, d); break;
                case 16207: Cast16207(p, d); break;
                case 16208: Cast16208(p, d); break;
                case 16209: Cast16209(p, d); break;
                case 16210: Cast16210(p, d); break;
                case 16211: Cast16211(p, d); break;
                case 16212: Cast16212(p, d); break;
            }
        }

        // a player's (non set-object) hit landed on an enemy (SetOnAttackSuccess)
        void SetSkillsHit(PlayerState p, AttackZone zone, Vector2 target)
        {
            switch (RaidPcLoadout.EffectSet(p))
            {
                case 16201: Hit16201(p, zone, target); break;
                case 16202: Hit16202(p, zone, target); break;
                case 16203: Hit16203(p, zone, target); break;
                case 16204: Hit16204(p, zone, target); break;
                case 16206: Hit16206(p, zone, target); break;
                case 16207: Hit16207(p, zone, target); break;
                case 16208: Hit16208(p, zone, target); break;
                case 16209: Hit16209(p, zone, target); break;
                case 16210: Hit16210(p, zone, target); break;
                case 16211: Hit16211(p, zone, target); break;
                case 16212: Hit16212(p, zone, target); break;
            }
        }

        // damage the player is about to take (after the Muse / 칠흑 shields); may lower it
        float SetSkillsIncoming(PlayerState p, float damage)
        {
            switch (RaidPcLoadout.EffectSet(p))
            {
                case 16201: Incoming16201(p, ref damage); break;
                case 16202: Incoming16202(p, ref damage); break;
                case 16203: Incoming16203(p, ref damage); break;
                case 16204: Incoming16204(p, ref damage); break;
                case 16206: Incoming16206(p, ref damage); break;
                case 16207: Incoming16207(p, ref damage); break;
                case 16208: Incoming16208(p, ref damage); break;
                case 16209: Incoming16209(p, ref damage); break;
                case 16210: Incoming16210(p, ref damage); break;
                case 16211: Incoming16211(p, ref damage); break;
                case 16212: Incoming16212(p, ref damage); break;
            }

            return damage;
        }

        // extra super armor from a set skill (SetSuperArmor)
        bool SetSkillsSuperArmor(PlayerState p)
        {
            bool on = false;

            switch (RaidPcLoadout.EffectSet(p))
            {
                case 16201: SuperArmor16201(p, ref on); break;
                case 16202: SuperArmor16202(p, ref on); break;
                case 16203: SuperArmor16203(p, ref on); break;
                case 16204: SuperArmor16204(p, ref on); break;
                case 16206: SuperArmor16206(p, ref on); break;
                case 16207: SuperArmor16207(p, ref on); break;
                case 16208: SuperArmor16208(p, ref on); break;
                case 16209: SuperArmor16209(p, ref on); break;
                case 16210: SuperArmor16210(p, ref on); break;
                case 16211: SuperArmor16211(p, ref on); break;
                case 16212: SuperArmor16212(p, ref on); break;
            }

            return on;
        }

        partial void Tick16201(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16201(PlayerState p, SkillDef d);
        partial void Hit16201(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16201(PlayerState p, ref float damage);
        partial void SuperArmor16201(PlayerState p, ref bool on);
        partial void Tick16202(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16202(PlayerState p, SkillDef d);
        partial void Hit16202(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16202(PlayerState p, ref float damage);
        partial void SuperArmor16202(PlayerState p, ref bool on);
        partial void Tick16203(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16203(PlayerState p, SkillDef d);
        partial void Hit16203(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16203(PlayerState p, ref float damage);
        partial void SuperArmor16203(PlayerState p, ref bool on);
        partial void Tick16204(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16204(PlayerState p, SkillDef d);
        partial void Hit16204(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16204(PlayerState p, ref float damage);
        partial void SuperArmor16204(PlayerState p, ref bool on);
        partial void Tick16206(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16206(PlayerState p, SkillDef d);
        partial void Hit16206(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16206(PlayerState p, ref float damage);
        partial void SuperArmor16206(PlayerState p, ref bool on);
        partial void Tick16207(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16207(PlayerState p, SkillDef d);
        partial void Hit16207(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16207(PlayerState p, ref float damage);
        partial void SuperArmor16207(PlayerState p, ref bool on);
        partial void Tick16208(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16208(PlayerState p, SkillDef d);
        partial void Hit16208(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16208(PlayerState p, ref float damage);
        partial void SuperArmor16208(PlayerState p, ref bool on);
        partial void Tick16209(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16209(PlayerState p, SkillDef d);
        partial void Hit16209(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16209(PlayerState p, ref float damage);
        partial void SuperArmor16209(PlayerState p, ref bool on);
        partial void Tick16210(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16210(PlayerState p, SkillDef d);
        partial void Hit16210(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16210(PlayerState p, ref float damage);
        partial void SuperArmor16210(PlayerState p, ref bool on);
        partial void Tick16211(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16211(PlayerState p, SkillDef d);
        partial void Hit16211(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16211(PlayerState p, ref float damage);
        partial void SuperArmor16211(PlayerState p, ref bool on);
        partial void Tick16212(PlayerState p, IReadOnlyList<PlayerCommand> commands);
        partial void Cast16212(PlayerState p, SkillDef d);
        partial void Hit16212(PlayerState p, AttackZone zone, Vector2 target);
        partial void Incoming16212(PlayerState p, ref float damage);
        partial void SuperArmor16212(PlayerState p, ref bool on);
    }

    public static partial class RaidSetSkills
    {
        public const int IntSlots = 32, FloatSlots = 16;

        // multiplied into RaidPcLoadout.AttackTerm (final damage)
        public static float Final(PlayerState p)
        {
            float f = 1f;

            switch (p == null ? 0 : RaidPcLoadout.EffectSet(p))
            {
                case 16201: Final16201(p, ref f); break;
                case 16202: Final16202(p, ref f); break;
                case 16203: Final16203(p, ref f); break;
                case 16204: Final16204(p, ref f); break;
                case 16206: Final16206(p, ref f); break;
                case 16207: Final16207(p, ref f); break;
                case 16208: Final16208(p, ref f); break;
                case 16209: Final16209(p, ref f); break;
                case 16210: Final16210(p, ref f); break;
                case 16211: Final16211(p, ref f); break;
                case 16212: Final16212(p, ref f); break;
            }

            return f;
        }

        // multiplied into RaidSetEffects.SkillCooldownRate (inside the 0.3 floor)
        public static float Cooldown(PlayerState p, SkillDef d)
        {
            float r = 1f;

            switch (p == null ? 0 : RaidPcLoadout.EffectSet(p))
            {
                case 16201: Cool16201(p, d, ref r); break;
                case 16202: Cool16202(p, d, ref r); break;
                case 16203: Cool16203(p, d, ref r); break;
                case 16204: Cool16204(p, d, ref r); break;
                case 16206: Cool16206(p, d, ref r); break;
                case 16207: Cool16207(p, d, ref r); break;
                case 16208: Cool16208(p, d, ref r); break;
                case 16209: Cool16209(p, d, ref r); break;
                case 16210: Cool16210(p, d, ref r); break;
                case 16211: Cool16211(p, d, ref r); break;
                case 16212: Cool16212(p, d, ref r); break;
            }

            return r;
        }

        static partial void Final16201(PlayerState p, ref float f);
        static partial void Cool16201(PlayerState p, SkillDef d, ref float r);
        static partial void Final16202(PlayerState p, ref float f);
        static partial void Cool16202(PlayerState p, SkillDef d, ref float r);
        static partial void Final16203(PlayerState p, ref float f);
        static partial void Cool16203(PlayerState p, SkillDef d, ref float r);
        static partial void Final16204(PlayerState p, ref float f);
        static partial void Cool16204(PlayerState p, SkillDef d, ref float r);
        static partial void Final16206(PlayerState p, ref float f);
        static partial void Cool16206(PlayerState p, SkillDef d, ref float r);
        static partial void Final16207(PlayerState p, ref float f);
        static partial void Cool16207(PlayerState p, SkillDef d, ref float r);
        static partial void Final16208(PlayerState p, ref float f);
        static partial void Cool16208(PlayerState p, SkillDef d, ref float r);
        static partial void Final16209(PlayerState p, ref float f);
        static partial void Cool16209(PlayerState p, SkillDef d, ref float r);
        static partial void Final16210(PlayerState p, ref float f);
        static partial void Cool16210(PlayerState p, SkillDef d, ref float r);
        static partial void Final16211(PlayerState p, ref float f);
        static partial void Cool16211(PlayerState p, SkillDef d, ref float r);
        static partial void Final16212(PlayerState p, ref float f);
        static partial void Cool16212(PlayerState p, SkillDef d, ref float r);
    }
}
