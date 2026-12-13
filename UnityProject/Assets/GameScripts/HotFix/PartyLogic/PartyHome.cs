using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    public enum HomeCategory : byte
    {
        All = 0,
        Bedroom = 1,
        Living = 2,
        Decor = 3,
        Courtyard = 4
    }

    public enum HomeZone : byte
    {
        Blocked = 0,
        Courtyard = 1,
        Indoor = 2
    }

    public enum HomeZoneRule : byte
    {
        Anywhere = 0,
        IndoorOnly = 1,
        OutdoorOnly = 2
    }

    public enum HomeInteractKind : byte
    {
        None = 0,
        Sit = 1,
        Sleep = 2,
        Lamp = 3,
        Wardrobe = 4,
        PetNook = 5,
        Fireplace = 6,
        Fountain = 7,
        FunBounce = 8
    }

    public struct HomeItemDef
    {
        public int Id;
        public string Name;
        public HomeCategory Category;
        public HomeZoneRule ZoneRule;
        public int FootprintW;
        public int FootprintD;
        public bool IsRug;
        public string ModelKey;
        public float SizeX;
        public float SizeY;
        public float SizeZ;
        public int Price;
        public int MaxCopies;
        public HomeInteractKind Interact;
        public string InteractVerb;
        public string InteractToast;
    }

    public struct HomeStyleDef
    {
        public int Id;
        public string Name;
        public string WallHex;
        public string RoofHex;
        public string FloorHex;
        public string LawnHex;
        public string AccentHex;
    }

    public sealed class HomePlacement
    {
        public int Uid;
        public int ItemId;
        public int GridX;
        public int GridZ;
        public int RotSteps; // 0..3 -> 0 / 90 / 180 / 270 度
        public bool Lit;     // 台灯/壁炉开关状态
    }

    /// <summary>
    /// 6 号岛「梦幻家园」纯逻辑目录、网格验证、买家具与 DIY 布局序列化（无 UnityEngine 依赖）。
    /// </summary>
    public static class PartyHomeCatalog
    {
        public const int StyleCount = 4;

        public static readonly string[] CategoryNames = { "全部", "卧室", "客厅", "装饰", "庭院" };

        public static readonly HomeStyleDef[] Styles =
        {
            new HomeStyleDef { Id = 0, Name = "奶油童话屋", WallHex = "FFF4E4", RoofHex = "FF6B7F", FloorHex = "DFB889", LawnHex = "87D674", AccentHex = "FF8FA3" },
            new HomeStyleDef { Id = 1, Name = "樱花粉甜心", WallHex = "FFD6E8", RoofHex = "FF4D94", FloorHex = "F6B8CE", LawnHex = "A2EA8E", AccentHex = "FF75B5" },
            new HomeStyleDef { Id = 2, Name = "薄荷晴空屋", WallHex = "E9FFF8", RoofHex = "4BA8FF", FloorHex = "E9DAC1", LawnHex = "6FD1A3", AccentHex = "38BDF8" },
            new HomeStyleDef { Id = 3, Name = "星空薰衣草", WallHex = "EFE8FF", RoofHex = "8A66F6", FloorHex = "B99374", LawnHex = "68BC9C", AccentHex = "A78BFA" }
        };

        public static readonly HomeItemDef[] Items =
        {
            // ---- 卧室 (1..5) ----
            Item(1, "甜梦公主床", HomeCategory.Bedroom, HomeZoneRule.IndoorOnly, 2, 2, false, "opt_brbed_l", 2.00f, 1.25f, 2.05f, 0, 2, HomeInteractKind.Sleep, "躺下", "在软绵绵的甜梦公主床上美美小憩了一下！"),
            Item(2, "温馨单人床", HomeCategory.Bedroom, HomeZoneRule.IndoorOnly, 1, 2, false, "opt_brbed", 1.10f, 1.05f, 1.98f, 20, 3, HomeInteractKind.Sleep, "躺下", "爬上温馨单人床盖好小被子，好暖和~"),
            Item(3, "童话梳妆台", HomeCategory.Bedroom, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_dressingtable", 1.70f, 1.45f, 0.85f, 0, 2, HomeInteractKind.Wardrobe, "打扮", "对着童话梳妆台挑一套漂漂亮亮的新造型！"),
            Item(4, "梦幻大衣柜", HomeCategory.Bedroom, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_brwardrobe", 1.78f, 2.10f, 0.86f, 25, 2, HomeInteractKind.Wardrobe, "换装", "打开梦幻大衣柜，看看今天穿哪套衣服~"),
            Item(5, "床头小桌", HomeCategory.Bedroom, HomeZoneRule.IndoorOnly, 1, 1, false, "opt_brnighttable", 0.78f, 0.78f, 0.78f, 0, 4, HomeInteractKind.FunBounce, "查看", "床头小抽屉里藏着一颗闪闪发光的许愿糖果！"),

            // ---- 客厅 (6..10) ----
            Item(6, "香芋紫沙发", HomeCategory.Living, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_brsofa_purple", 1.90f, 0.98f, 0.92f, 0, 3, HomeInteractKind.Sit, "坐下", "窝进香芋紫沙发里摇晃双脚，太惬意啦！"),
            Item(7, "草莓红沙发", HomeCategory.Living, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_brsofa_red", 1.90f, 0.98f, 0.92f, 30, 3, HomeInteractKind.Sit, "坐下", "坐在鲜艳的草莓红沙发上歇一会儿~"),
            Item(8, "柔软单人椅", HomeCategory.Living, HomeZoneRule.Anywhere, 1, 1, false, "opt_brchair_a", 0.90f, 0.95f, 0.90f, 0, 4, HomeInteractKind.Sit, "坐下", "坐到柔软单人椅上享受午后时光！"),
            Item(9, "下午茶餐桌", HomeCategory.Living, HomeZoneRule.Anywhere, 2, 2, false, "opt_dorm_diningtable", 1.85f, 0.88f, 1.55f, 25, 2, HomeInteractKind.Sit, "入座", "在下午茶餐桌旁开一场开心的小派对！"),
            Item(10, "迷你小厨房", HomeCategory.Living, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_minikitchen", 1.90f, 1.85f, 0.90f, 45, 2, HomeInteractKind.FunBounce, "做美食", "滋滋~ 在迷你小厨房里烤出香喷喷的小饼干！"),

            // ---- 装饰 (11..16) ----
            Item(11, "花纹软地毯", HomeCategory.Decor, HomeZoneRule.IndoorOnly, 2, 2, true, "opt_brcarpet01", 2.08f, 0.06f, 2.08f, 0, 4, HomeInteractKind.None, "", ""),
            Item(12, "萌熊毛绒毯", HomeCategory.Decor, HomeZoneRule.IndoorOnly, 2, 2, true, "opt_dorm_bearskin", 2.05f, 0.08f, 2.05f, 30, 3, HomeInteractKind.FunBounce, "摸摸", "软乎乎的毛绒小熊地毯，踩上去超舒服！"),
            Item(13, "暖暖小壁炉", HomeCategory.Decor, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_brfireplace", 1.75f, 1.65f, 0.85f, 40, 2, HomeInteractKind.Fireplace, "开关火", ""),
            Item(14, "暖光落地灯", HomeCategory.Decor, HomeZoneRule.Anywhere, 1, 1, false, "opt_brlamp", 0.70f, 1.85f, 0.70f, 0, 6, HomeInteractKind.Lamp, "开关灯", ""),
            Item(15, "童话大书架", HomeCategory.Decor, HomeZoneRule.IndoorOnly, 2, 1, false, "opt_bookcase", 1.75f, 2.02f, 0.74f, 25, 3, HomeInteractKind.FunBounce, "看绘本", "抽出一本彩绘童话书，读到一段魔法故事！"),
            Item(16, "花园绿盆栽", HomeCategory.Decor, HomeZoneRule.Anywhere, 1, 1, false, "opt_potted01", 0.78f, 1.15f, 0.78f, 15, 6, HomeInteractKind.FunBounce, "浇水", "哗啦浇了一点水，小绿植精神抖擞地晃了晃！"),

            // ---- 庭院 (17..22) ----
            Item(17, "萌宠小窝", HomeCategory.Courtyard, HomeZoneRule.OutdoorOnly, 2, 2, false, "prop_pethouse", 1.92f, 1.75f, 1.92f, 0, 2, HomeInteractKind.PetNook, "呼唤宠物", "小宠物开心地扑到萌宠小窝前转起圆圈冒爱心！"),
            Item(18, "户外野餐桌", HomeCategory.Courtyard, HomeZoneRule.OutdoorOnly, 2, 2, false, "opt_prop_picnictable", 1.92f, 0.92f, 1.75f, 0, 3, HomeInteractKind.Sit, "野餐", "坐在庭院野餐桌旁吹着海风喝果汁~"),
            Item(19, "花园鲜花坛", HomeCategory.Courtyard, HomeZoneRule.OutdoorOnly, 2, 1, false, "opt_flowerbed", 1.88f, 0.56f, 0.90f, 0, 6, HomeInteractKind.FunBounce, "赏花", "凑近五颜六色的鲜花坛深吸一口花香，真香呀！"),
            Item(20, "派对气球束", HomeCategory.Courtyard, HomeZoneRule.Anywhere, 1, 1, false, "prop_balloons_pink", 0.85f, 1.95f, 0.85f, 15, 6, HomeInteractKind.FunBounce, "拍拍", "轻轻一拍，彩色气球束高高弹起随风摇摆！"),
            Item(21, "许愿小喷泉", HomeCategory.Courtyard, HomeZoneRule.OutdoorOnly, 2, 2, false, "opt_fountain", 1.95f, 1.65f, 1.95f, 45, 2, HomeInteractKind.Fountain, "许愿", "在庭院小喷泉前许下一个甜蜜愿望，水花四溅！"),
            Item(22, "花园大凉亭", HomeCategory.Courtyard, HomeZoneRule.OutdoorOnly, 3, 3, false, "opt_sm_gazebo", 2.95f, 3.15f, 2.95f, 55, 1, HomeInteractKind.Sit, "乘凉", "走进梦幻花园大凉亭，看着海景静静发呆~")
        };

        public const int ItemCount = 22;

        static HomeItemDef Item(int id, string name, HomeCategory cat, HomeZoneRule zoneRule, int w, int d, bool rug,
            string modelKey, float sx, float sy, float sz, int price, int maxCopies, HomeInteractKind interact, string verb, string toast)
        {
            return new HomeItemDef
            {
                Id = id,
                Name = name,
                Category = cat,
                ZoneRule = zoneRule,
                FootprintW = w,
                FootprintD = d,
                IsRug = rug,
                ModelKey = modelKey,
                SizeX = sx,
                SizeY = sy,
                SizeZ = sz,
                Price = price,
                MaxCopies = maxCopies,
                Interact = interact,
                InteractVerb = verb,
                InteractToast = toast
            };
        }

        public static bool TryGetItem(int itemId, out HomeItemDef def)
        {
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].Id == itemId)
                {
                    def = Items[i];
                    return true;
                }
            }
            def = default(HomeItemDef);
            return false;
        }

        public static HomeStyleDef GetStyle(int styleId)
        {
            int idx = styleId >= 0 && styleId < Styles.Length ? styleId : 0;
            return Styles[idx];
        }
    }

    /// <summary>
    /// 6 号岛「梦幻家园」纯逻辑网格与家具摆放状态。
    /// 网格原点位于 (31, -46)，宽 22m (x 31..53)、深 19m (z -46..-27)。
    /// 庭院区为 gx 0..8 (x 31..40)、室内区为 gx 11..20, gz 4..13 (x 42..52, z -42..-32)。
    /// </summary>
    public sealed class PartyHomeState
    {
        public const int GridOriginX = 31;
        public const int GridOriginZ = -46;
        public const int GridW = 22;
        public const int GridH = 19;
        public const int MaxPlacements = 48;

        public int StyleId { get; set; }
        public List<HomePlacement> Placements { get; } = new List<HomePlacement>();
        readonly HashSet<int> unlockedIds = new HashSet<int>();
        int nextUid = 1;

        public PartyHomeState()
        {
            UnlockFreeItems();
        }

        void UnlockFreeItems()
        {
            for (int i = 0; i < PartyHomeCatalog.Items.Length; i++)
            {
                if (PartyHomeCatalog.Items[i].Price <= 0)
                    unlockedIds.Add(PartyHomeCatalog.Items[i].Id);
            }
        }

        public bool IsUnlocked(int itemId) => unlockedIds.Contains(itemId);

        public int UnlockedCount => unlockedIds.Count;

        public bool TryUnlock(int itemId, PartyWalletState wallet)
        {
            if (!PartyHomeCatalog.TryGetItem(itemId, out HomeItemDef def)) return false;
            if (unlockedIds.Contains(itemId)) return true;
            if (def.Price <= 0)
            {
                unlockedIds.Add(itemId);
                return true;
            }
            if (wallet == null || wallet.Coins < def.Price) return false;
            wallet.Coins -= def.Price;
            unlockedIds.Add(itemId);
            return true;
        }

        public void SetStyle(int styleId)
        {
            StyleId = styleId >= 0 && styleId < PartyHomeCatalog.StyleCount ? styleId : 0;
        }

        public static HomeZone GetZone(int gx, int gz)
        {
            if (gx < 0 || gx >= GridW || gz < 0 || gz >= GridH) return HomeZone.Blocked;
            // 室内区：小屋四墙内部留足 0.8m 余量 (x 42..52, z -42..-32)
            if (gx >= 11 && gx <= 20 && gz >= 4 && gz <= 13) return HomeZone.Indoor;
            // 庭院区 (x 31..40, z -46..-27)，保留西桥口与欢迎出生区 (gx <= 2, gz 11..13) 及西南篝火区畅通
            if (gx <= 8)
            {
                if (gx <= 2 && gz >= 11 && gz <= 13) return HomeZone.Blocked;
                if (gx >= 4 && gx <= 6 && gz >= 0 && gz <= 1) return HomeZone.Blocked;
                return HomeZone.Courtyard;
            }
            return HomeZone.Blocked;
        }

        public static bool WorldToGrid(float wx, float wz, out int gx, out int gz)
        {
            gx = (int)Math.Floor(wx - GridOriginX);
            gz = (int)Math.Floor(wz - GridOriginZ);
            return gx >= 0 && gx < GridW && gz >= 0 && gz < GridH;
        }

        public static void GridToWorldCenter(int gx, int gz, int w, int d, out float wx, out float wz)
        {
            wx = GridOriginX + gx + w * 0.5f;
            wz = GridOriginZ + gz + d * 0.5f;
        }

        public static void GetFootprint(HomeItemDef def, int rotSteps, out int w, out int d)
        {
            int r = ((rotSteps % 4) + 4) % 4;
            if ((r & 1) == 0)
            {
                w = def.FootprintW;
                d = def.FootprintD;
            }
            else
            {
                w = def.FootprintD;
                d = def.FootprintW;
            }
        }

        public int CountPlaced(int itemId)
        {
            int count = 0;
            for (int i = 0; i < Placements.Count; i++)
                if (Placements[i].ItemId == itemId) count++;
            return count;
        }

        public HomePlacement FindByUid(int uid)
        {
            for (int i = 0; i < Placements.Count; i++)
                if (Placements[i].Uid == uid) return Placements[i];
            return null;
        }

        public HomePlacement FindAtCell(int gx, int gz)
        {
            HomePlacement rugHit = null;
            for (int i = 0; i < Placements.Count; i++)
            {
                HomePlacement p = Placements[i];
                if (!PartyHomeCatalog.TryGetItem(p.ItemId, out HomeItemDef def)) continue;
                GetFootprint(def, p.RotSteps, out int pw, out int pd);
                if (gx >= p.GridX && gx < p.GridX + pw && gz >= p.GridZ && gz < p.GridZ + pd)
                {
                    if (!def.IsRug) return p;
                    rugHit = p;
                }
            }
            return rugHit;
        }

        public bool CanPlace(int itemId, int gx, int gz, int rotSteps, int ignoreUid = -1)
        {
            if (!PartyHomeCatalog.TryGetItem(itemId, out HomeItemDef def)) return false;
            if (ignoreUid < 0)
            {
                if (Placements.Count >= MaxPlacements) return false;
                if (CountPlaced(itemId) >= def.MaxCopies) return false;
            }

            GetFootprint(def, rotSteps, out int w, out int d);
            for (int x = gx; x < gx + w; x++)
            {
                for (int z = gz; z < gz + d; z++)
                {
                    HomeZone zone = GetZone(x, z);
                    if (zone == HomeZone.Blocked) return false;
                    if (def.ZoneRule == HomeZoneRule.IndoorOnly && zone != HomeZone.Indoor) return false;
                    if (def.ZoneRule == HomeZoneRule.OutdoorOnly && zone != HomeZone.Courtyard) return false;
                }
            }

            // 碰撞检查：地毯仅与地毯互斥，普通家具仅与普通家具互斥（支持地毯上摆沙发/茶几）
            for (int i = 0; i < Placements.Count; i++)
            {
                HomePlacement other = Placements[i];
                if (other.Uid == ignoreUid) continue;
                if (!PartyHomeCatalog.TryGetItem(other.ItemId, out HomeItemDef otherDef)) continue;
                if (otherDef.IsRug != def.IsRug) continue;
                GetFootprint(otherDef, other.RotSteps, out int ow, out int od);
                bool overlapX = gx < other.GridX + ow && gx + w > other.GridX;
                bool overlapZ = gz < other.GridZ + od && gz + d > other.GridZ;
                if (overlapX && overlapZ) return false;
            }
            return true;
        }

        public bool TryPlace(int itemId, int gx, int gz, int rotSteps, out HomePlacement placed)
        {
            placed = null;
            if (!IsUnlocked(itemId)) return false;
            int normRot = ((rotSteps % 4) + 4) % 4;
            if (!CanPlace(itemId, gx, gz, normRot)) return false;
            bool defaultLit = PartyHomeCatalog.TryGetItem(itemId, out HomeItemDef def) &&
                              (def.Interact == HomeInteractKind.Lamp || def.Interact == HomeInteractKind.Fireplace);
            placed = new HomePlacement
            {
                Uid = nextUid++,
                ItemId = itemId,
                GridX = gx,
                GridZ = gz,
                RotSteps = normRot,
                Lit = defaultLit
            };
            Placements.Add(placed);
            return true;
        }

        public bool TryMove(int uid, int gx, int gz, int rotSteps)
        {
            HomePlacement existing = FindByUid(uid);
            if (existing == null) return false;
            int normRot = ((rotSteps % 4) + 4) % 4;
            if (!CanPlace(existing.ItemId, gx, gz, normRot, uid)) return false;
            existing.GridX = gx;
            existing.GridZ = gz;
            existing.RotSteps = normRot;
            return true;
        }

        public bool TryRotate(int uid)
        {
            HomePlacement existing = FindByUid(uid);
            if (existing == null) return false;
            int nextRot = (existing.RotSteps + 1) & 3;
            if (!CanPlace(existing.ItemId, existing.GridX, existing.GridZ, nextRot, uid)) return false;
            existing.RotSteps = nextRot;
            return true;
        }

        public bool TryRemove(int uid)
        {
            for (int i = 0; i < Placements.Count; i++)
            {
                if (Placements[i].Uid == uid)
                {
                    Placements.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public bool ToggleLit(int uid)
        {
            HomePlacement p = FindByUid(uid);
            if (p == null) return false;
            p.Lit = !p.Lit;
            return p.Lit;
        }

        public void ClearAll()
        {
            Placements.Clear();
            nextUid = 1;
        }

        public void ApplyStarterLayout(bool keepUnlocks = true)
        {
            if (!keepUnlocks)
            {
                StyleId = 0;
                unlockedIds.Clear();
            }
            UnlockFreeItems();
            ClearAll();

            // 室内默认温馨布置（11 件中的 7 件在室内，4 件在庭院，中央门口留宽敞动线）
            TryPlace(11, 15, 8, 0, out _);   // 花纹软地毯 (2x2)
            TryPlace(1, 18, 11, 2, out _);   // 甜梦公主床 (2x2)
            TryPlace(5, 17, 12, 2, out _);   // 床头小桌 (1x1)
            TryPlace(3, 13, 13, 2, out _);   // 童话梳妆台 (2x1，靠北墙朝南)
            TryPlace(6, 15, 5, 0, out _);    // 香芋紫沙发 (2x1，靠南面朝北)
            TryPlace(8, 18, 7, 3, out _);    // 柔软单人椅 (1x1，面朝西)
            TryPlace(14, 19, 5, 0, out _);   // 暖光落地灯 (1x1，默认点亮)

            // 庭院默认布置（4 件）
            TryPlace(17, 4, 14, 2, out _);   // 萌宠小窝 (2x2)
            TryPlace(18, 4, 2, 0, out _);    // 户外野餐桌 (2x2)
            TryPlace(19, 6, 12, 1, out _);   // 花园鲜花坛 北 (1x2)
            TryPlace(19, 6, 5, 1, out _);    // 花园鲜花坛 南 (1x2)
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("v1|").Append(StyleId.ToString(CultureInfo.InvariantCulture)).Append('|');
            var sorted = new List<int>(unlockedIds);
            sorted.Sort();
            for (int i = 0; i < sorted.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(sorted[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.Append('|');
            for (int i = 0; i < Placements.Count; i++)
            {
                HomePlacement p = Placements[i];
                if (i > 0) sb.Append(';');
                sb.Append(p.Uid.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(p.ItemId.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(p.GridX.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(p.GridZ.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(p.RotSteps.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(p.Lit ? '1' : '0');
            }
            return sb.ToString();
        }

        public bool Deserialize(string raw)
        {
            StyleId = 0;
            unlockedIds.Clear();
            UnlockFreeItems();
            ClearAll();
            if (string.IsNullOrEmpty(raw)) return false;
            string[] parts = raw.Split('|');
            if (parts.Length < 4 || parts[0] != "v1") return false;

            if (int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int st))
                SetStyle(st);

            if (!string.IsNullOrEmpty(parts[2]))
            {
                string[] uTokens = parts[2].Split(',');
                for (int i = 0; i < uTokens.Length; i++)
                {
                    if (int.TryParse(uTokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) &&
                        PartyHomeCatalog.TryGetItem(id, out _))
                        unlockedIds.Add(id);
                }
            }

            if (!string.IsNullOrEmpty(parts[3]))
            {
                string[] entries = parts[3].Split(';');
                int maxUid = 0;
                for (int i = 0; i < entries.Length; i++)
                {
                    if (string.IsNullOrEmpty(entries[i])) continue;
                    string[] f = entries[i].Split(',');
                    if (f.Length < 5) continue;
                    if (!int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid) || uid <= 0) continue;
                    if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int itemId)) continue;
                    if (!int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int gx)) continue;
                    if (!int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int gz)) continue;
                    if (!int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int rot)) continue;
                    bool lit = f.Length >= 6 && f[5] == "1";
                    if (!unlockedIds.Contains(itemId)) unlockedIds.Add(itemId);
                    if (!CanPlace(itemId, gx, gz, rot)) continue;
                    Placements.Add(new HomePlacement
                    {
                        Uid = uid,
                        ItemId = itemId,
                        GridX = gx,
                        GridZ = gz,
                        RotSteps = ((rot % 4) + 4) % 4,
                        Lit = lit
                    });
                    if (uid > maxUid) maxUid = uid;
                }
                nextUid = maxUid + 1;
            }
            return true;
        }
    }
}
