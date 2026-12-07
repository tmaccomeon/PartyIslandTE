using System;
using System.Collections.Generic;
using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    public enum ShopCategory : byte
    {
        Sweets = 0,
        Toys = 1,
        PetTreats = 2,
        Gifts = 3,
        Treasures = 4
    }

    public struct ShopItemDef
    {
        public int Id;
        public ShopCategory Category;
        public string Name;
        public string Desc;
        public int BuyPrice;
        public int SellPrice;
        public bool CanBuy;
        public string AccentHex;
        public string UseToast;
    }

    /// <summary>
    /// 南岛「阳光商场岛」商品目录与纯逻辑买卖/背包状态：
    /// 纯 C#（无 UnityEngine 依赖），同时服务运行时商店 UI、互动掉落与 .NET 回归测试。
    /// </summary>
    public static class PartyShop
    {
        public const int DefaultCoins = 120;
        public const int CategoryCount = 5;

        public static readonly string[] CategoryNames = { "甜品屋", "玩具城", "萌宠屋", "精品馆", "海岛宝藏" };

        public static readonly ShopItemDef[] Items =
        {
            // 1..4 甜甜甜品屋
            Item(1, ShopCategory.Sweets, "草莓奶油蛋糕", "甜甜的粉红草莓小蛋糕，吃了心情超棒！", 15, 10, true, "FF6F91", "啊呜一口草莓蛋糕，甜蜜冒泡中！"),
            Item(2, ShopCategory.Sweets, "珍珠奶茶", "QQ弹弹的黑糖波霸奶茶，满满幸福感", 12, 8, true, "F4A261", "咕噜喝了一大口珍珠奶茶，超满足！"),
            Item(3, ShopCategory.Sweets, "彩虹冰淇淋", "七彩棉花糖口味冰淇淋，清凉解暑", 10, 7, true, "56CFE1", "吃下彩虹冰淇淋，浑身冒出清凉泡泡！"),
            Item(4, ShopCategory.Sweets, "星光马卡龙", "闪闪发光的法式马卡龙礼盒", 18, 12, true, "C77DFF", "咬一口星光马卡龙，绽放甜美星光！"),

            // 5..8 奇趣玩具城
            Item(5, ShopCategory.Toys, "彩色魔方", "转呀转不停的益智七彩魔方", 20, 14, true, "FF9F1C", "咔嗒几下拼好彩色魔方，好厉害！"),
            Item(6, ShopCategory.Toys, "彩虹泡泡机", "吹出漫天梦幻小泡泡的魔法玩具", 25, 18, true, "4CC9F0", "噗噜噜~ 吹出了一大串七彩魔法泡泡！"),
            Item(7, ShopCategory.Toys, "魔法烟花棒", "挥一挥就能放出迷你庆祝礼花！", 30, 20, true, "FF595E", "咻——啪！闪亮彩虹烟花在身边绽放！"),
            Item(8, ShopCategory.Toys, "弹力彩虹球", "能弹得超高还会发光的彩虹玩具球", 22, 15, true, "8AC926", "咚咚拍起弹力彩虹球，快乐翻倍！"),

            // 9..12 萌宠零食与用品屋
            Item(9, ShopCategory.PetTreats, "甜甜小饼干", "小宠物最爱吃的酥脆黄油小饼干", 10, 7, true, "FFB703", "给小宠物喂了甜甜小饼干，它开心地直转圈！"),
            Item(10, ShopCategory.PetTreats, "蜂蜜小鱼干", "香喷喷的营养小鱼干，吃完毛色亮晶晶", 14, 10, true, "FB8500", "小宠物叼起蜂蜜小鱼干，乐得冒出小爱心！"),
            Item(11, ShopCategory.PetTreats, "超级彩虹罐头", "豪华大满足！宠物吃完开心得蹦三尺高", 24, 16, true, "EC4899", "超级彩虹罐头开饭啦！小宠物高兴地跳起来啦！"),
            Item(12, ShopCategory.PetTreats, "迷你小黄鸭挂饰", "软萌可爱的宠物夏日小挂饰礼盒", 28, 19, true, "FFD166", "给小宠物戴上亮闪闪的小黄鸭挂饰，太可爱啦！"),

            // 13..16 梦幻精品馆
            Item(13, ShopCategory.Gifts, "星星许愿瓶", "装满夜空微光的玻璃许愿星瓶", 35, 24, true, "7209B7", "对着星星许愿瓶许下心愿，星光bling~"),
            Item(14, ShopCategory.Gifts, "水晶音乐盒", "会轻轻旋转奏响童话旋律的水晶球", 45, 32, true, "3A86FF", "水晶音乐盒叮咚响起温柔的旋律~"),
            Item(15, ShopCategory.Gifts, "爱心气球束", "飘呀飘的粉蓝派对气球装饰束", 16, 11, true, "FF4D6D", "放飞一束甜甜的派对爱心气球！"),
            Item(16, ShopCategory.Gifts, "公主蝴蝶结礼盒", "亮晶晶的梦幻丝带蝴蝶结小礼盒", 40, 28, true, "F72585", "打开公主蝴蝶结礼盒，魔法亮片飘满身！"),

            // 17..20 岛上采集宝藏（仅可出售换金币！）
            Item(17, ShopCategory.Treasures, "阳光小花", "在岛上草地采摘的香香小花，可去南岛商场卖金币", 0, 8, false, "FF70A6", "闻了闻阳光小花，香气扑鼻~"),
            Item(18, ShopCategory.Treasures, "森林小蘑菇", "大树和小草旁发现的圆滚滚小蘑菇，商场高价收购", 0, 12, false, "E07A5F", "哇，这是一朵软软可爱的森林小蘑菇！"),
            Item(19, ShopCategory.Treasures, "海边彩虹贝壳", "沙滩边和礁石旁捡到的闪亮贝壳，贝壳收藏最爱", 0, 15, false, "38BDF8", "把彩虹贝壳贴在耳边，能听到大海的声音~"),
            Item(20, ShopCategory.Treasures, "闪亮海岛宝石", "宝箱和许愿高台发现的稀有彩虹宝石，超值钱！", 0, 25, false, "A855F7", "闪亮宝石折射出七彩光芒！")
        };

        public const int ItemCount = 20;

        static ShopItemDef Item(int id, ShopCategory cat, string name, string desc, int buy, int sell, bool canBuy, string hex, string toast)
        {
            return new ShopItemDef
            {
                Id = id,
                Category = cat,
                Name = name,
                Desc = desc,
                BuyPrice = buy,
                SellPrice = sell,
                CanBuy = canBuy,
                AccentHex = hex,
                UseToast = toast
            };
        }

        public static bool TryGetItem(int itemId, out ShopItemDef def)
        {
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].Id == itemId)
                {
                    def = Items[i];
                    return true;
                }
            }
            def = default(ShopItemDef);
            return false;
        }
    }

    /// <summary>玩家的金币与背包状态（买卖、掉落、持久化序列化）。</summary>
    public sealed class PartyWalletState
    {
        public int Coins { get; set; } = PartyShop.DefaultCoins;
        readonly int[] counts = new int[PartyShop.ItemCount + 1];

        public int GetCount(int itemId) => itemId >= 1 && itemId <= PartyShop.ItemCount ? counts[itemId] : 0;

        public int TotalItemCount
        {
            get
            {
                int sum = 0;
                for (int i = 1; i < counts.Length; i++) sum += counts[i];
                return sum;
            }
        }

        public void Reset(int initialCoins = PartyShop.DefaultCoins)
        {
            Coins = initialCoins < 0 ? 0 : initialCoins;
            Array.Clear(counts, 0, counts.Length);
        }

        public void AddCoins(int delta)
        {
            long next = (long)Coins + delta;
            if (next < 0) next = 0;
            if (next > 999999) next = 999999;
            Coins = (int)next;
        }

        public bool AddItem(int itemId, int qty = 1)
        {
            if (qty <= 0 || itemId < 1 || itemId > PartyShop.ItemCount) return false;
            int next = counts[itemId] + qty;
            counts[itemId] = next > 999 ? 999 : next;
            return true;
        }

        public bool TryBuy(int itemId, int qty = 1)
        {
            if (qty <= 0 || !PartyShop.TryGetItem(itemId, out ShopItemDef def) || !def.CanBuy || def.BuyPrice <= 0)
                return false;
            int cost = def.BuyPrice * qty;
            if (Coins < cost) return false;
            Coins -= cost;
            AddItem(itemId, qty);
            return true;
        }

        public bool TrySell(int itemId, int qty = 1)
        {
            if (qty <= 0 || !PartyShop.TryGetItem(itemId, out ShopItemDef def) || def.SellPrice <= 0)
                return false;
            if (itemId < 1 || itemId >= counts.Length || counts[itemId] < qty)
                return false;
            counts[itemId] -= qty;
            AddCoins(def.SellPrice * qty);
            return true;
        }

        public bool TryUse(int itemId)
        {
            if (itemId < 1 || itemId >= counts.Length || counts[itemId] <= 0) return false;
            counts[itemId]--;
            return true;
        }

        public string SerializeBag()
        {
            var sb = new StringBuilder();
            for (int i = 1; i < counts.Length; i++)
            {
                if (counts[i] <= 0) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(i).Append(':').Append(counts[i]);
            }
            return sb.ToString();
        }

        public void DeserializeBag(string data)
        {
            Array.Clear(counts, 0, counts.Length);
            if (string.IsNullOrEmpty(data)) return;
            string[] parts = data.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                int sep = parts[i].IndexOf(':');
                if (sep <= 0) continue;
                if (int.TryParse(parts[i].Substring(0, sep), out int id) &&
                    int.TryParse(parts[i].Substring(sep + 1), out int cnt) &&
                    id >= 1 && id <= PartyShop.ItemCount && cnt > 0)
                {
                    counts[id] = cnt > 999 ? 999 : cnt;
                }
            }
        }
    }
}
