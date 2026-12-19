using System;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Server.Game
{
    public class Inventory
    {
        public const int Capacity = 512;
        public const int PacketItemLimit = 64;

        public static int? EmptySlot(IEnumerable<int> occupied)
        {
            var slots = occupied.Where(slot => slot >= 0 && slot < Capacity).ToArray();

            if (slots.Length >= Capacity)
            {
                return null;
            }

            var used = new HashSet<int>(slots);

            for (int slot = 0; slot < Capacity; slot++)
            {
                if (!used.Contains(slot))
                {
                    return slot;
                }
            }

            return null;
        }

        public IEnumerable<IMessage> Packets()
        {
            var items = Items.Values.OrderBy(i => i.Slot).ThenBy(i => i.ItemDbId).Select(i => i.Info.Clone()).ToArray();
            bool first = true;
            int index = 0;

            do
            {
                var batch = new List<ItemInfo>();
                int bytes = 0;

                while (index < items.Length && batch.Count < PacketItemLimit)
                {
                    int itemBytes = items[index].CalculateSize() + 8;

                    if (itemBytes > 60000)
                    {
                        throw new InvalidOperationException("Inventory item exceeds packet size");
                    }

                    if (batch.Count > 0 && bytes + itemBytes > 60000)
                    {
                        break;
                    }

                    batch.Add(items[index++]);
                    bytes += itemBytes;
                }

                if (first)
                {
                    var p = new S_ItemList();
                    p.Items.AddRange(batch);
                    yield return p;
                    first = false;
                }
                else
                {
                    var p = new S_AddItem();
                    p.Items.AddRange(batch);
                    yield return p;
                }
            } while (index < items.Length);
        }

        public void SendTo(Server.ClientSession session)
        {
            foreach (var packet in Packets())
            {
                session.Send(packet);
            }
        }
        public Dictionary<int, Item> Items = new Dictionary<int, Item>();

        public void Add(Item item)
        {
            Items.Add(item.ItemDbId, item);
        }

        public Item Get(int itemDbId)
        {
            Item item = null;
            Items.TryGetValue(itemDbId, out item);
            return item;
        }

        public Item Find(Func<Item, bool> condition)
        {
            foreach (Item item in Items.Values)
            {
                if (condition.Invoke(item))
                {
                    return item;
                }
            }

            return null;
        }

        public int? GetEmptySlot()
        {
            return EmptySlot(Items.Values.Select(i => i.Slot));
        }
    }
}
