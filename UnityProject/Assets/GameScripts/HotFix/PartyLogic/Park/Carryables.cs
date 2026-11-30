using System.Collections.Generic;

namespace LobbySync.Demo.PartyIsland.Rides
{
    public enum CarryKind : byte
    {
        /// <summary>咖啡厅的饮料。</summary>
        Drink = 0,
        /// <summary>小超市的商品。</summary>
        Goods = 1
    }

    public struct CarryItem
    {
        public int Id;
        public CarryKind Kind;
        /// <summary>外观编号（由 Id 算出，只影响画面）。</summary>
        public byte Variant;
        /// <summary>还能存在多少帧。</summary>
        public int TicksLeft;
        /// <summary>拿在谁手上（0 表示放在地上）。</summary>
        public int HolderId;
        /// <summary>放在地上时的位置（拿在手上时不用）。</summary>
        public FixVec3 Position;
    }

    /// <summary>饮料和商品的参数。不变的数据，不进快照。</summary>
    public sealed class CarryablesConfig
    {
        public int MaxDrinks = 12;
        public int MaxGoods = 16;
        /// <summary>存在时间（60 秒）。拿在手上也照样计时。</summary>
        public int LifetimeTicks = 1800;
        public int DrinkVariants = 3;
        public int GoodsVariants = 4;
    }

    /// <summary>
    /// 世界里所有饮料和商品：纯数据的增删。物品始终按 Id 从小到大排列，Id 从 1 递增、不重用。
    /// </summary>
    public sealed class Carryables
    {
        readonly List<CarryItem> items = new List<CarryItem>();
        readonly List<int> expired = new List<int>();
        int nextId = 1;

        public IReadOnlyList<CarryItem> Items => items;
        /// <summary>最近一次 Step 里到期消失的物品 Id（只给画面用，不进快照）。</summary>
        public IReadOnlyList<int> Expired => expired;
        public int NextId => nextId;

        public int Count(CarryKind kind)
        {
            int count = 0;
            for (int i = 0; i < items.Count; i++)
                if (items[i].Kind == kind) count++;
            return count;
        }

        int IndexOf(int id)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].Id == id) return i;
            return -1;
        }

        public bool TryGet(int id, out CarryItem item)
        {
            int index = IndexOf(id);
            item = index >= 0 ? items[index] : default(CarryItem);
            return index >= 0;
        }

        /// <summary>这个玩家手上拿的物品 Id，没有返回 0。</summary>
        public int HeldBy(int playerId)
        {
            if (playerId == 0) return 0;
            for (int i = 0; i < items.Count; i++)
                if (items[i].HolderId == playerId) return items[i].Id;
            return 0;
        }

        /// <summary>
        /// 在柜台（饮料）或货架（商品）前互动：生成一件并直接拿在手上。
        /// 数量到上限，或这个玩家手上已经有东西时不生成，返回 0；否则返回新物品的 Id。
        /// </summary>
        public int TrySpawn(CarryablesConfig config, CarryKind kind, int holderId)
        {
            if (holderId <= 0 || HeldBy(holderId) != 0) return 0;
            int limit = kind == CarryKind.Drink ? config.MaxDrinks : config.MaxGoods;
            if (Count(kind) >= limit) return 0;
            int variants = kind == CarryKind.Drink ? config.DrinkVariants : config.GoodsVariants;
            int id = nextId++;
            uint mixed = unchecked((uint)id * 2654435761u) >> 16;
            items.Add(new CarryItem
            {
                Id = id,
                Kind = kind,
                Variant = (byte)(variants > 0 ? mixed % (uint)variants : 0),
                TicksLeft = config.LifetimeTicks,
                HolderId = holderId
            });
            return id;
        }

        /// <summary>放下或扔掉：留在给定的位置继续计时。</summary>
        public bool Drop(int id, FixVec3 position)
        {
            int index = IndexOf(id);
            if (index < 0) return false;
            CarryItem item = items[index];
            item.HolderId = 0;
            item.Position = position;
            items[index] = item;
            return true;
        }

        /// <summary>捡起地上的物品。物品不在地上，或这个玩家手上已经有东西时失败。</summary>
        public bool PickUp(int id, int holderId)
        {
            int index = IndexOf(id);
            if (index < 0 || holderId <= 0 || items[index].HolderId != 0 || HeldBy(holderId) != 0) return false;
            CarryItem item = items[index];
            item.HolderId = holderId;
            items[index] = item;
            return true;
        }

        /// <summary>商品放到收银台：消失。只对商品有效。</summary>
        public bool Checkout(int id)
        {
            int index = IndexOf(id);
            if (index < 0 || items[index].Kind != CarryKind.Goods) return false;
            items.RemoveAt(index);
            return true;
        }

        public bool Remove(int id)
        {
            int index = IndexOf(id);
            if (index < 0) return false;
            items.RemoveAt(index);
            return true;
        }

        /// <summary>玩家离开世界时：他手上的东西掉在给定位置。</summary>
        public void DropHeldBy(int playerId, FixVec3 position)
        {
            int id = HeldBy(playerId);
            if (id != 0) Drop(id, position);
        }

        /// <summary>每帧一次：所有物品寿命减 1，到期的消失。</summary>
        public void Step()
        {
            expired.Clear();
            int kept = 0;
            for (int i = 0; i < items.Count; i++)
            {
                CarryItem item = items[i];
                if (--item.TicksLeft <= 0)
                {
                    expired.Add(item.Id);
                    continue;
                }
                items[kept++] = item;
            }
            if (kept < items.Count) items.RemoveRange(kept, items.Count - kept);
        }

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteInt(nextId);
            writer.WriteInt(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                CarryItem item = items[i];
                writer.WriteInt(item.Id);
                writer.WriteByte((byte)item.Kind);
                writer.WriteByte(item.Variant);
                writer.WriteInt(item.TicksLeft);
                writer.WriteInt(item.HolderId);
                writer.WriteVec3(item.Position);
            }
        }

        public void ReadFrom(ByteReader reader)
        {
            nextId = reader.ReadInt();
            items.Clear();
            expired.Clear();
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                var item = new CarryItem { Id = reader.ReadInt() };
                item.Kind = (CarryKind)reader.ReadByte();
                item.Variant = reader.ReadByte();
                item.TicksLeft = reader.ReadInt();
                item.HolderId = reader.ReadInt();
                item.Position = reader.ReadVec3();
                items.Add(item);
            }
        }
    }
}
