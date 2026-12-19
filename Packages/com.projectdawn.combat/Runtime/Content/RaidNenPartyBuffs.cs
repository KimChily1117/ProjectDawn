using ProjectDawn.Combat;
using Vector2 = ProjectDawn.Combat.RaidVector;

namespace DnfRaidDemo
{
    public partial class PlayerState
    {
        // Player ID + 1 permits old snapshots to read the inactive state as zero.
        public int RestoredNenKhaiSource, RestoredNenSunSource;
        public bool RestoredNenTiger, RestoredNenTigerDash;
    }

    public static partial class RaidNenTiger
    {
        public static bool Active(PlayerState p) => p != null && p.Job == CharacterJob.FemaleNenMaster && p.RestoredNenTiger;

        public static int Step(PlayerState p) => p.ActionAirborne ? 6 : p.RestoredNenTigerDash ? 5 : p.BasicHitStep % 5;

        public static SkillDef Attack(PlayerState p) => Attacks[Step(p)];

        public static HitSpec? Hit(int step, int index) => index >= 0 && index < Attacks[step].Hits.Length
            ? Attacks[step].Hits[index]
            : null;
    }

    public static class RaidNenPartyRules
    {
        internal const float RadiusPx = 900f;

        public static int WeaponElements(PlayerState p) => p != null && p.RestoredNenKhaiSource > 0 ? 1 << RaidElementRules.Light : 0;

        public static float Damage(PlayerState p) => p != null && p.RestoredNenKhaiSource == p.Id + 1 ? 1.20f : 1f;

        public static float ElementDamage(PlayerState p) => p != null && p.RestoredNenKhaiSource == p.Id + 1 ? 1.13f : 1f;

        public static float SpeedBonus(PlayerState p) => p == null || p.RestoredNenSunSource <= 0
            ? 0f
            : p.RestoredNenSunSource == p.Id + 1 ? .30f : .15f;

        public static int LightResistance(PlayerState p) => p != null && p.RestoredNenSunSource > 0 ? 30 : 0;

        public static int MagicDefense(PlayerState p) => p != null && p.RestoredNenSunSource > 0 ? 4512 : 0;
    }

    public partial class RaidSimulation
    {
        public bool InNenTigerAura(PlayerState ally)
        {
            if (ally.Hp <= 0 || ally.Departed)
            {
                return false;
            }

            foreach (var caster in Players)
            {
                if (!RaidNenTiger.Active(caster) || caster.Hp <= 0 || caster.Departed || caster.RoomId != ally.RoomId)
                {
                    continue;
                }

                var delta = caster.Position - ally.Position;
                float x = delta.x * RaidPcSkills.PxX, y = delta.y * RaidPcSkills.PxY;

                if (x * x + y * y <= RaidNenRanges.TigerPx * RaidNenRanges.TigerPx)
                {
                    return true;
                }
            }

            return false;
        }

        void FinishNenPartyCast(PlayerState caster, float before, float after)
        {
            if (caster.Job != CharacterJob.FemaleNenMaster || caster.Hp <= 0 || caster.Departed || caster.Disconnected || caster.ActionDuration <= 0 ||
                after < caster.ActionDuration || before >= caster.ActionDuration)
            {
                return;
            }

            var def = SkillBook.Get(caster.ActiveSkill);

            if (def.OwnerJob == caster.Job && def.SourceListIndex == 42)
            {
                CreateNenGuard(caster);
                return;
            }

            if (def.OwnerJob == caster.Job && def.SourceListIndex == 79)
            {
                caster.RestoredNenTiger = true;
                return;
            }

            bool khai = def.OwnerJob == caster.Job && def.SourceListIndex == 30;

            if (!khai && (def.OwnerJob != caster.Job || def.SourceListIndex != 36))
            {
                return;
            }

            foreach (var p in Players)
            {
                if (p.Hp <= 0 || p.Departed || p.Disconnected || p.RoomId != caster.RoomId)
                {
                    continue;
                }

                Vector2 delta = p.Position - caster.Position;
                float dx = delta.x * RaidPcSkills.PxX, dy = delta.y * RaidPcSkills.PxY;
                // 2026-11-30 live: Khai 900px, Sun's Breath 1500px (generated from the .skl static data)
                float radius = khai ? RaidNenRanges.KhaiPx : RaidNenRanges.SunPx;

                if (dx * dx + dy * dy > radius * radius)
                {
                    continue;
                }

                // A party member's application must never overwrite this recipient's stronger self buff.
                if (khai)
                {
                    if (p.RestoredNenKhaiSource != p.Id + 1)
                    {
                        p.RestoredNenKhaiSource = caster.Id + 1;
                    }
                }
                else if (p.RestoredNenSunSource != p.Id + 1)
                {
                    p.RestoredNenSunSource = caster.Id + 1;
                }
            }
        }
    }
}

