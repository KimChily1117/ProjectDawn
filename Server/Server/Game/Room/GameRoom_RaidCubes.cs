using System;
using System.Linq;
using DnfRaidDemo;
using Server.Game.Object;
using Server.Game.Storage;

namespace Server.Game.Room
{
    // 2026-12-11 (user: "무색큐브 개념도 넣고"): 무색 큐브 조각 carried into the raid (RaidSimulation.Cubes.cs). The raid start copies the
    //  inventory count into PlayerState.Cubes; when the member's raid ends (EndRaid / clear return / leave) the used count
    //  (start - the simulation's count) is taken from the inventory once.
    public partial class GameRoom
    {
        private int[] _raidRemyStock = Array.Empty<int>();
        private int[] _raidCubeStart = Array.Empty<int>();

        private void BeginRaidCubes(int slot, Player owner, DnfRaidDemo.PlayerState fighter)
        {
            if (_raidCubeStart.Length != _raidRoster.Length)
            {
                _raidRemyStock = new int[_raidRoster.Length];
                _raidCubeStart = Enumerable.Repeat(-1, _raidRoster.Length).ToArray();
            }

            int n = owner.Inven.Items.Values.Where(i => i.TemplateId == DnfRaidDemo.RaidCubes.ItemId && !i.Equipped).Sum(i => i.Count);
            fighter.Cubes = n;
            _raidCubeStart[slot] = n;
            int carried = owner.Inven.Items.Values.Where(i => RaidGoldShop.IsRemy(i.TemplateId)
                && !i.Equipped && i.Slot >= 0 && i.Slot < Inventory.Capacity).Sum(i => i.Count);
            _raidRemyStock[slot] = carried;
            fighter.PotionCharges = RaidSimulation.PotionStartCharges + carried;
        }

        internal static void ConsumeRaidStock(StorageTx t, StorageOwner owner, int template, int quantity)
        {
            if (quantity <= 0) return;
            foreach (var row in owner.Inventory.Where(r => r.TemplateId == template && !r.Equipped
                && r.Slot >= 0 && r.Slot < Inventory.Capacity).OrderBy(r => r.Slot).ToList())
            {
                int take = Math.Min(quantity, row.Count);
                owner.TakeFromInventory(t, row, take);
                quantity -= take;
                if (quantity == 0) break;
            }
        }

        internal static void ConsumeRemy(StorageTx t, StorageOwner owner, int used)
        {
            if (used <= 0) return;
            int bound = (int)Math.Min(used, GoldRules.UnitsOwned(owner, RaidGoldShop.BoundRemyId));
            ConsumeRaidStock(t, owner, RaidGoldShop.BoundRemyId, bound);
            ConsumeRaidStock(t, owner, RaidGoldShop.RemyId, used - bound);
        }

        private sealed class RaidCubeUse
        {
            public Player Player;
            public int Account, Start, Used, Remy;
        }

        // What this member used, once. Null when there is nothing to take.
        private RaidCubeUse TakeRaidCubes(int slot)
        {
            if (slot < 0 || slot >= _raidCubeStart.Length || _raidCubeStart[slot] < 0)
            {
                return null;
            }

            int start = _raidCubeStart[slot];
            _raidCubeStart[slot] = -1;
            var players = _raid?.Engine.FinalSnapshot?.Content?.Simulation?.Players;
            int left = players != null && slot < players.Count ? players[slot].Cubes : start;
            int used = Math.Max(0, start - Math.Max(0, left));
            int usedRemy = players != null && slot < players.Count
                ? RaidSimulation.RemyStockUsed(_raidRemyStock[slot], players[slot].PotionCharges) : 0;
            var player = slot < _raidPlayers.Length ? _raidPlayers[slot] : null;

            if ((used == 0 && usedRemy == 0) || player == null || !GoldTradeSchema.Ready)
            {
                return null;
            }

            return new RaidCubeUse
            {
                Player = player,
                Account = player.Session?.AccountDbId ?? _raidRoster[slot].AccountDbId,
                Start = start,
                Used = used,
                Remy = usedRemy
            };
        }

        // SQL only; the caller applies the change to the character on the room thread.
        private static InventoryChange SaveRaidCubes(RaidCubeUse use)
        {
            try
            {
                InventoryChange changed = null;
                StorageTx.Run(t =>
                {
                    var o = StorageOwner.Begin(t, use.Account, use.Player.PlayerDbId);

                    if (o == null)
                    {
                        return "Invalid";
                    }

                    ConsumeRaidStock(t, o, RaidCubes.ItemId, use.Used);
                    ConsumeRemy(t, o, use.Remy);

                    t.Commit();
                    changed = o.Change;
                    return "Ok";
                });
                Console.WriteLine("[RAID_CUBES] Player=" + use.Player.PlayerDbId + " Start=" + use.Start + " Used=" + use.Used + " RemyUsed=" + use.Remy);
                return changed;
            }
            catch (Exception e)
            {
                Console.WriteLine("[RAID_CUBES][FAILED] Player=" + use.Player.PlayerDbId + " " + e.GetType().Name);
                return null;
            }
        }

        // A raid that ends without a clear, or a member who leaves. A clear takes the cubes with the reward (QueueRaidReward).
        private void SettleRaidCubes(int slot)
        {
            var use = TakeRaidCubes(slot);

            if (use == null)
            {
                return;
            }

            use.Player.Session?.SendInventoryAfter(use.Player, SaveRaidCubes(use));
        }
    }
}
