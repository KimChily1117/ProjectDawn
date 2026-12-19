using System.Collections.Generic;
using System.Linq;
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // Only charges used beyond the dungeon allowance are taken from the persistent bag.
        public static int RemyStockUsed(int carried, int remaining) =>
            System.Math.Max(0, carried - System.Math.Max(0, remaining));

        // The actor's ordinary stun is recoverable. Encounter-owned grabs, puzzle states and timers stay intact.
        public static bool NeedsRemy(PlayerState p) => p.Hp < p.MaxHp || p.Mp < p.MaxMp || p.StunTime > 0f;

        void ApplyPotions(IReadOnlyList<PlayerCommand> commands)
        {
            // Inventory, heal amount and cooldown are server-replayed state, never client values.
            if (commands == null)
            {
                return;
            }

            foreach (var p in Players)
            {
                if (p.Hp <= 0
                    || !NeedsRemy(p)
                    || p.Departed
                    || p.Disconnected
                    || p.PotionCharges <= 0
                    || TickIndex < p.NextPotionTick)
                {
                    continue;
                }

                if (!commands.Any(c => c.PlayerId == p.Id && c.Potion))
                {
                    continue;
                }

                float before = p.Hp, mana = p.Mp;
                p.Hp = System.Math.Min(p.MaxHp, p.Hp + p.MaxHp * PotionHealFraction);
                p.Mp = System.Math.Min(p.MaxMp, p.Mp + p.MaxMp * PotionManaFraction);
                p.StunTime = 0f;
                p.PotionCharges--;
                p.NextPotionTick = TickIndex + PotionCooldownTicks;
                Emit("Heal", p.Position, p.Hp - before, p.Id);

                if (p.Mp > mana)
                {
                    Emit("ManaHeal", p.Position, p.Mp - mana, p.Id);
                }
            }
        }
    }
}
