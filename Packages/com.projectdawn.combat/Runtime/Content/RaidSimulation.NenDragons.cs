using System;
using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        static bool IsNenDragonCast(PlayerState p) => p.Job == CharacterJob.FemaleNenMaster &&
            SkillBook.Get(p.ActiveSkill).SourceListIndex == 110 && p.ActionDuration > 0f;

        //  14373f070 (one call per NenHit [SET FLAG] 1): static[1] = 5 dragons; each takes a place k = rand % static[29] (= 7), drawn again
        //   while that place is already used in this call (14373f210..24d), then the size roll, then
        //   target x = parent x +/- static[7] +/- static[30 + 2k] + (rand % 20 - 10), target y = parent y + static[8] + static[31 + 2k] + (rand % 20 - 10).
        //  Only the caster's own first dragon of a call carries the attack flag (14373f44e..45a: parent == caster and loop index == 0);
        //   when that dragon is removed (14373ed10, 14373eece..ef75) the attack object 26236 MiniExp is made at
        //   caster x +/- static[7], caster y + static[8], z 0 -- not at a random place. Every dragon shows
        //   LightDragonThirteenExplosionSmall_02 at its own target (SmallVp_02 when the parent is the VP2 clone).
        //  So: one strike per flag in front of the caster (the old Dawn five-point formation and the boss aim are gone), and five
        //   drawn dragons per flag whose places come from NenDragonPlaces (presentation, no sim state).
        public const int NenSmallDragonFlags = 5, NenSmallDragonsPerFlag = 5, NenSmallDragonPlaceCount = 7;
        // lightdragonthirteen.skl [static data] 30..43
        static readonly int[] NenSmallDragonPlacePx = { 30, 50, -145, 15, 135, -35, 145, 15, -80, 55, -105, -35, 0, 0 };
        public const float NenDragonLastExpPx = 60f, NenDragonLastExpVp2Px = 66f;

        public static bool IsSmallDragonZone(AttackZone zone) => zone.FromPlayer && zone.HitIndex >= 0 &&
            zone.HitIndex < NenSmallDragonFlags && SkillBook.Valid((SkillId)zone.Skill) &&
            SkillBook.Get((SkillId)zone.Skill).OwnerJob == CharacterJob.FemaleNenMaster &&
            SkillBook.Get((SkillId)zone.Skill).SourceListIndex == 110;

        // static[7]: 220, VP2 option "[static] 7 % -5" = 209
        public static float NenDragonForwardPx(int vpChoice) => vpChoice == 2 ? NenDragonMovePx : NenDragonCasterMovePx;

        // The five targets of one flag as source px relative to the parent (x along the facing, y = source y, down the screen),
        //  and each dragon's size in percent (static[9] + (rand x ((static[10] - static[9]) / 5)) % 6: 100; VP2 105 / 107 / 109 ...).
        //  The engine uses its global rand(); here a private xorshift seeded by owner / action / flag gives every client the same places
        //  without touching the sim's random state. VP2 option "[static] 30..43 % 80" scales the place table by 1.8.
        public static void NenDragonPlaces(int ownerId, int action, int flag, int vpChoice, float[] xPx, float[] yPx, int[] sizePct)
        {
            uint s = (uint)(ownerId * 73856093) ^ (uint)(action * 19349663) ^ (uint)(flag * 83492791) ^ 0x9E3779B9u;

            if (s == 0)
            {
                s = 1;
            }

            int Next()
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                return (int)(s & 0x7fff); // rand() range
            }

            int size0 = vpChoice == 2 ? 105 : 100, size1 = vpChoice == 2 ? 175 : 130;
            float forward = NenDragonForwardPx(vpChoice), spread = vpChoice == 2 ? 1.8f : 1f;
            int used = 0;

            for (int i = 0; i < NenSmallDragonsPerFlag && i < xPx.Length; i++)
            {
                int k;

                do
                {
                    k = Next() % NenSmallDragonPlaceCount;
                }
                while ((used & 1 << k) != 0);

                used |= 1 << k;
                int size = Next() * ((size1 - size0) / 5) % 6 + size0;
                xPx[i] = forward + (int)(NenSmallDragonPlacePx[2 * k] * spread) + (Next() % 20 - 10);
                yPx[i] = (int)(NenSmallDragonPlacePx[2 * k + 1] * spread) + (Next() % 20 - 10);

                if (sizePct != null)
                {
                    sizePct[i] = size;
                }
            }
        }

        void AimNenDragons(PlayerState owner, SkillDef skill)
        {
            int choice = RaidVpEffects.Choice(owner, skill.Id);
            float forward = NenDragonForwardPx(choice) * SourceWorldX;

            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var z = Zones[i];

                if (!z.FromPlayer || z.OwnerId != owner.Id || z.SourceAction != owner.ActionSequence || z.Skill != (int)skill.Id)
                {
                    continue;
                }

                // z.Offset = the attack box centre relative to its object (facing applied by the cast)
                // VP2 hits 6..11 = the second strike of the same MiniExp / LastExp (NenEvolutionFor); they keep their own index, so
                //  the presentation (IsSmallDragonZone, the zone tracks of hits 0..5) plays once per object
                int part = choice == 2 ? z.HitIndex % 6 : z.HitIndex;

                if (choice == 1)
                {
                    z.HitIndex = part = 5;
                }

                if (part == 5)
                {
                    // LastExp: landing point + 60 px (VP2 + 66 px); the caster has landed when the strike starts
                    z.Follow = true;
                    z.Offset.x += owner.Facing * (choice == 2 ? NenDragonLastExpVp2Px : NenDragonLastExpPx) * SourceWorldX;
                    z.Center = owner.Position + z.Offset;
                }
                else
                {
                    // MiniExp: parent x +/- static[7], parent y + static[8] (= 0). The parent is always the caster: the engine gives
                    //  the VP2 clone's dragons no attack object (14373f44e..45a) -- they are drawn only (client).
                    z.Center = owner.Position + new RaidVector(owner.Facing * forward, 0f) + z.Offset;
                }
            }
        }
    }
}
