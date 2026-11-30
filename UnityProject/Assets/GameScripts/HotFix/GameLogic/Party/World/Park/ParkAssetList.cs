using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>一个要登记进资源目录（PartyCatalog.models）的 Kenney 模型。</summary>
    public sealed class ParkModelAsset
    {
        /// <summary>资源目录里的名字（代码按它取）。</summary>
        public string Name;
        /// <summary>asset_cache 下的包名。</summary>
        public string Pack;
        /// <summary>模型文件名（不带扩展名），在 asset_cache/包/Models/FBX format/ 下。</summary>
        public string File;
        public string Use;
        /// <summary>true：拉伸到碰撞块的大小（三个方向各自缩放）；false：按 Scale 等比缩放。</summary>
        public bool Fit;
        public float Scale;
        /// <summary>OBJ 里量出来的原始尺寸（宽 X、高 Y、深 Z），来自 Staging/ParkAssets/模型尺寸.csv。</summary>
        public float SizeX, SizeY, SizeZ;
        /// <summary>摆放时的朝向说明。</summary>
        public string Facing;

        public string FbxPath => Pack + "/Models/FBX format/" + File + ".fbx";
    }

    /// <summary>一个画面层要用的材质。</summary>
    public sealed class ParkMaterialAsset
    {
        public string Name;
        /// <summary>"纯色"、"半透明"、"水"、"淡出"。</summary>
        public string Kind;
        /// <summary>RRGGBB。</summary>
        public string Color;
        public float Alpha;
        public string Use;
        /// <summary>true：必须登记（代码里没有可靠的兜底）；false：没登记时代码用 white 材质克隆一个同色的。</summary>
        public bool Required;
    }

    /// <summary>
    /// 游乐园画面层用到的模型、材质、图片名字表。ParkWorldBuilder 和 ParkRideViews 只按这里的名字取资源，
    /// assets_needed.md 由控制台检查程序从这张表生成（Checks/Program.cs），所以表和文档不会对不上。
    /// 纯 C#，不引用 UnityEngine。
    /// </summary>
    public static class ParkAssetList
    {
        // ---- 模型名（资源目录里的名字，统一加 park- 前缀，避免和主城已有的 tree、sign、flag 等重名）----
        public const string CoasterFront = "park-coaster-front";
        public const string CoasterCar = "park-coaster-car";
        public const string RideEntrance = "park-ride-entrance";
        public const string Bed = "park-bed";
        public const string Table = "park-table";
        public const string Chair = "park-chair";
        public const string Bar = "park-bar";
        public const string CoffeeMachine = "park-coffee-machine";
        public const string ShelfBoxes = "park-shelf-boxes";
        public const string ShelfBags = "park-shelf-bags";
        public const string CashRegister = "park-cash-register";
        public const string Bench = "park-bench";
        public const string Lantern = "park-lantern";
        public const string Trash = "park-trash";
        public const string Palm = "park-palm";
        public const string Lounger = "park-lounger";
        public const string Parasol = "park-parasol";
        public const string Buoy = "park-buoy";
        public const string Rock = "park-rock";
        public const string Tree = "park-tree";
        /// <summary>饮料外观：park-drink-0 ~ 2（Carryables 的 Variant）。</summary>
        public const string DrinkPrefix = "park-drink-";
        public const int DrinkVariants = 3;
        /// <summary>商品外观：park-goods-0 ~ 3。</summary>
        public const string GoodsPrefix = "park-goods-";
        public const int GoodsVariants = 4;

        static ParkModelAsset M(string name, string pack, string file, string use, bool fit, float scale, float sx, float sy, float sz, string facing)
        {
            return new ParkModelAsset { Name = name, Pack = pack, File = file, Use = use, Fit = fit, Scale = scale, SizeX = sx, SizeY = sy, SizeZ = sz, Facing = facing };
        }

        public static readonly ParkModelAsset[] Models =
        {
            M(CoasterFront, "coaster-kit", "coaster-train-front", "过山车车头（第 0 节）", true, 0f, 0.7f, 0.62f, 1.5f, "模型 +Z 当车头方向（没验证，反了就在 ParkRideViews.CarModelYaw 里改 180）；拉伸到 1.1×0.8×1.42 米"),
            M(CoasterCar, "coaster-kit", "coaster-train", "过山车第 1~3 节车厢", true, 0f, 0.7f, 0.62f, 1.3f, "同上"),
            M(RideEntrance, "coaster-kit", "ride-entrance", "过山车站台西头的入口牌坊（装饰）", false, 1.8f, 1.0f, 1.5f, 1.04f, "门洞朝南北"),
            M(Bed, "furniture-kit", "bedSingle", "小房子的床（碰撞块 2.0×0.5×1.4）", true, 0f, 0.57f, 0.37f, 1.12f, "转 90 度，床长边沿 X"),
            M(Table, "furniture-kit", "table", "小房子的桌子（1.2×0.75×1.2）、咖啡厅 4 张桌子（0.8×0.75×0.8）", true, 0f, 0.84f, 0.33f, 0.45f, "不转"),
            M(Chair, "furniture-kit", "chair", "小房子 2 把、咖啡厅 8 把椅子（碰撞块 0.4×0.45×0.4）", false, 2f, 0.2f, 0.47f, 0.2f, "朝向 = ParkSeat.YawDeg（假定模型椅面朝 +Z，没验证）"),
            M(Bar, "furniture-kit", "kitchenBar", "咖啡厅柜台（碰撞块 5.0×1.0×0.7，沿 X 排 5 节）", true, 0f, 0.43f, 0.42f, 0.21f, "不转；每节拉伸到 1.0×1.0×0.7"),
            M(CoffeeMachine, "furniture-kit", "kitchenCoffeeMachine", "柜台上的咖啡机（装饰）", false, 2f, 0.19f, 0.18f, 0.24f, "正面朝北（朝顾客，没验证模型正面是哪边）"),
            M(ShelfBoxes, "mini-shop", "shelf-boxes", "小超市货架（和 shelf-bags 交替）", true, 0f, 0.8f, 0.85f, 0.7f, "沿货架长边排，每节约 1~1.25 米宽；西墙那排转 90 度"),
            M(ShelfBags, "mini-shop", "shelf-bags", "小超市货架", true, 0f, 0.8f, 0.86f, 0.7f, "同上"),
            M(CashRegister, "mini-shop", "cash-register", "小超市收银台（碰撞块 1.0×1.0×1.4）", true, 0f, 0.9f, 0.59f, 0.85f, "不转"),
            M(Bench, "coaster-kit", "bench", "路边长椅（装饰，没有碰撞也不能坐）", false, 1.6f, 0.8f, 0.49f, 0.49f, "椅背朝外"),
            M(Lantern, "fantasy-town-kit", "lantern", "路灯（装饰）", false, 2f, 0.22f, 1.56f, 0.22f, "任意"),
            M(Trash, "coaster-kit", "trash", "垃圾桶（装饰）", false, 1.6f, 0.42f, 0.44f, 0.42f, "任意"),
            M(Palm, "nature-kit", "tree_palm", "泳池北边的棕榈树（装饰）", false, 2.8f, 0.94f, 1.51f, 1.01f, "任意"),
            M(Lounger, "furniture-kit", "loungeChairRelax", "泳池边躺椅（装饰）", false, 2f, 0.49f, 0.63f, 0.67f, "朝南（朝泳池）"),
            M(Parasol, "city-kit-commercial", "detail-parasol-a", "泳池边阳伞（装饰）", false, 5f, 0.35f, 0.45f, 0.4f, "任意"),
            M(Buoy, "watercraft-kit", "buoy", "深水区浮标（装饰，跟着水面轻轻晃）", false, 0.5f, 0.93f, 1.84f, 0.93f, "任意；模型底面在原点以下 0.3"),
            M(Rock, "nature-kit", "rock_tallA", "假山脚下的散石（装饰）", false, 1.4f, 0.98f, 1.0f, 0.68f, "任意"),
            M(Tree, "coaster-kit", "tree", "岛上的圆树（装饰）", false, 2.2f, 0.85f, 1.19f, 0.85f, "任意"),
            M(DrinkPrefix + "0", "food-kit", "cup-coffee", "饮料外观 0（拿在手上 / 放在地上）", false, 1.2f, 0.22f, 0.14f, 0.29f, "任意"),
            M(DrinkPrefix + "1", "food-kit", "soda-glass", "饮料外观 1", false, 1.0f, 0.26f, 0.41f, 0.3f, "任意"),
            M(DrinkPrefix + "2", "food-kit", "cup-tea", "饮料外观 2", false, 1.2f, 0.24f, 0.2f, 0.29f, "任意"),
            M(GoodsPrefix + "0", "food-kit", "soda-can", "商品外观 0", false, 1.1f, 0.22f, 0.35f, 0.22f, "任意"),
            M(GoodsPrefix + "1", "food-kit", "carton", "商品外观 1", false, 0.9f, 0.23f, 0.59f, 0.23f, "任意"),
            M(GoodsPrefix + "2", "food-kit", "bag", "商品外观 2", false, 0.8f, 0.22f, 0.6f, 0.41f, "任意"),
            M(GoodsPrefix + "3", "food-kit", "apple", "商品外观 3", false, 1.6f, 0.2f, 0.19f, 0.2f, "任意")
        };

        /// <summary>主城已经登记、游乐园直接复用的模型名（PartyIslandBuilder.Models 里已有）。</summary>
        public static readonly string[] ReusedModels = { "flowers", "flowers-tall", "grass", "plant" };

        /// <summary>主城已经登记、游乐园直接复用的材质名。</summary>
        public static readonly string[] ReusedMaterials =
        {
            "white", "grass", "dirt", "stone", "stone_top", "path", "wood", "coral", "gold", "mint", "dark", "hazard", "pad_stripes", "fx_circle", "fx_spark", "ring"
        };

        // ---- 材质名 ----
        public const string Glass = "park_glass";
        public const string PoolWater = "park_pool_water";
        public const string PoolTile = "park_pool_tile";
        public const string PoolEdge = "park_pool_edge";
        public const string Metal = "park_metal";
        public const string Rope = "park_rope";
        public const string Rubber = "park_rubber";
        public const string FloorWood = "park_floor_wood";
        public const string FloorTile = "park_floor_tile";
        public const string Trim = "park_trim";
        public const string WallPrefix = "park_wall_";      // + 设施编号（3、4、5）
        public const string RoofPrefix = "park_roof_";      // + 设施编号
        public const string FadeSuffix = "_fade";

        static ParkMaterialAsset Mat(string name, string kind, string color, float alpha, string use, bool required)
        {
            return new ParkMaterialAsset { Name = name, Kind = kind, Color = color, Alpha = alpha, Use = use, Required = required };
        }

        public static readonly ParkMaterialAsset[] Materials =
        {
            Mat(Glass, "半透明", "BDEBFF", 0.35f, "玻璃栈道的玻璃板。Standard 的 Transparent 模式，光滑度 0.85", true),
            Mat(PoolWater, "水", "63D2F2", 0.7f, "泳池水面。用 PartyIsland/Water 着色器（和海面同一个），换成浅水色；该着色器有没有透明度和颜色参数没看过，见 README", true),
            Mat(WallPrefix + "3" + FadeSuffix, "淡出", "DDF3FF", 1f, "小超市墙的可淡出版本（Standard 的 Fade 模式，透明度由代码每帧设）", true),
            Mat(WallPrefix + "4" + FadeSuffix, "淡出", "FFF4DC", 1f, "小房子墙的可淡出版本", true),
            Mat(WallPrefix + "5" + FadeSuffix, "淡出", "FFE3C2", 1f, "咖啡厅墙的可淡出版本", true),
            Mat(RoofPrefix + "3" + FadeSuffix, "淡出", "5FA8F5", 1f, "小超市屋顶的可淡出版本", true),
            Mat(RoofPrefix + "4" + FadeSuffix, "淡出", "FF9C7A", 1f, "小房子屋顶的可淡出版本", true),
            Mat(RoofPrefix + "5" + FadeSuffix, "淡出", "7BC8A4", 1f, "咖啡厅屋顶的可淡出版本", true),
            Mat(Trim + FadeSuffix, "淡出", "FFFFFF", 1f, "屋檐白边的可淡出版本", true),
            Mat(WallPrefix + "3", "纯色", "DDF3FF", 1f, "小超市的墙（浅蓝）", false),
            Mat(WallPrefix + "4", "纯色", "FFF4DC", 1f, "小房子的墙（米白）", false),
            Mat(WallPrefix + "5", "纯色", "FFE3C2", 1f, "咖啡厅的墙（浅杏）", false),
            Mat(RoofPrefix + "3", "纯色", "5FA8F5", 1f, "小超市的坡屋顶（蓝）", false),
            Mat(RoofPrefix + "4", "纯色", "FF9C7A", 1f, "小房子的坡屋顶（橙粉）", false),
            Mat(RoofPrefix + "5", "纯色", "7BC8A4", 1f, "咖啡厅的坡屋顶（绿）", false),
            Mat(Trim, "纯色", "FFFFFF", 1f, "屋檐、门框、招牌底板的白边", false),
            Mat(FloorWood, "纯色", "E8C99A", 1f, "小房子、咖啡厅的木地板", false),
            Mat(FloorTile, "纯色", "F2F6FA", 1f, "小超市的地砖", false),
            Mat(PoolTile, "纯色", "9FE3F5", 1f, "泳池池底", false),
            Mat(PoolEdge, "纯色", "F4FBFF", 1f, "泳池池沿", false),
            Mat(Metal, "纯色", "AEB9CC", 1f, "栏杆、支柱、玻璃边框、过山车支架（光滑度 0.5）", false),
            Mat(Rope, "纯色", "C9A56B", 1f, "秋千绳、气球线", false),
            Mat(Rubber, "纯色", "39465C", 1f, "蹦床弹面", false)
        };

        // ---- 界面图片 ----
        public const string MinimapBase = "minimap_base";
        public const string MinimapArrow = "minimap_arrow";
        public static readonly string[,] Sprites =
        {
            { MinimapBase, "minimap_base.png", "小地图底图 1024×512，gen_minimap.py 生成；导入为 Sprite（不切九宫格，Simple）" },
            { MinimapArrow, "minimap_arrow.png", "自己的位置和朝向箭头 64×64（尖头朝上），gen_minimap.py 生成" }
        };

        /// <summary>生成 assets_needed.md 的全文。</summary>
        public static string ToMarkdown()
        {
            var s = new StringBuilder();
            s.Append("# 游乐园画面层 · 需要登记进资源目录的模型和材质\n\n");
            s.Append("本文件由 `Checks/Program.cs` 从 `ParkAssetList.cs` 生成，不要手改；改表后重跑 `dotnet run -c Release --project Checks`。\n\n");
            s.Append("- 模型都来自 `asset_cache/` 里已有的 Kenney CC0 包，路径是 `asset_cache/<包>/Models/FBX format/<文件>.fbx`（检查程序已确认每个文件都在）。\n");
            s.Append("- 登记方式：拷进 `UnityProject/Assets/ThirdParty/Kenney/`（`tools/import_assets.py` 的做法），在 `PartyIslandBuilder` 里加一张“名字 → 文件”的表，写进 `PartyCatalog.models`。\n");
            s.Append("  现有的 `Models` 表是“名字 = 文件名”，这里的名字带 `park-` 前缀、和文件名不同，所以要新加一张两列的表。\n");
            s.Append("- **没登记也能跑**：模型取不到时 `ParkWorldBuilder` 会放一个同样大小的圆角方块占位；“可兜底”的材质取不到时用 `white` 克隆一个同色的。\n");
            s.Append("- “拉伸到碰撞块”和等比缩放都是运行时按模型的实际包围盒算的（`ParkWorldBuilder.Place`），不依赖轴心位置；下表的倍数只是按 OBJ 尺寸估的参考值。\n");
            s.Append("- 没有运行过 Unity：FBX 导入后的朝向、材质颜色都没看过。\n\n");

            s.Append("## 模型（").Append(Models.Length).Append(" 个）\n\n");
            s.Append("| 目录里的名字 | 包 | 文件 | 用途 | 缩放 | 原始尺寸 宽×高×深 | 朝向 |\n|---|---|---|---|---|---|---|\n");
            for (int i = 0; i < Models.Length; i++)
            {
                ParkModelAsset m = Models[i];
                s.Append("| `").Append(m.Name).Append("` | ").Append(m.Pack).Append(" | ").Append(m.File).Append(".fbx | ").Append(m.Use).Append(" | ");
                if (m.Fit) s.Append("拉伸到碰撞块");
                else s.Append("×").Append(m.Scale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                s.Append(" | ").Append(F(m.SizeX)).Append("×").Append(F(m.SizeY)).Append("×").Append(F(m.SizeZ)).Append(" | ").Append(m.Facing).Append(" |\n");
            }
            s.Append("\n复用主城已登记的模型：");
            for (int i = 0; i < ReusedModels.Length; i++) s.Append(i > 0 ? "、" : "").Append('`').Append(ReusedModels[i]).Append('`');
            s.Append("。\n\n");

            s.Append("## 材质（").Append(Materials.Length).Append(" 个）\n\n");
            s.Append("| 名字 | 类型 | 颜色 | 透明度 | 用途 | 必须登记 |\n|---|---|---|---|---|---|\n");
            for (int i = 0; i < Materials.Length; i++)
            {
                ParkMaterialAsset m = Materials[i];
                s.Append("| `").Append(m.Name).Append("` | ").Append(m.Kind).Append(" | #").Append(m.Color).Append(" | ").Append(F(m.Alpha)).Append(" | ").Append(m.Use).Append(" | ")
                    .Append(m.Required ? "是" : "否（可兜底）").Append(" |\n");
            }
            s.Append("\n“必须登记”的 9 个都是半透明材质：着色器的透明变体要随材质进包，运行时现改 Standard 的渲染模式在打包程序里不可靠（变体可能被裁掉）。\n");
            s.Append("没登记时的表现：玻璃和泳池水面用运行时改出来的半透明材质（编辑器里可用，打包后没验证）；墙和屋顶不做渐变，被挡住时直接隐藏。\n\n");
            s.Append("复用主城已登记的材质：");
            for (int i = 0; i < ReusedMaterials.Length; i++) s.Append(i > 0 ? "、" : "").Append('`').Append(ReusedMaterials[i]).Append('`');
            s.Append("。\n彩虹拱门的 7 个颜色、气球的颜色由代码用 `white` 克隆，不用登记。\n\n");

            s.Append("## 界面图片（").Append(Sprites.GetLength(0)).Append(" 张，登记进 `PartyCatalog.sprites`）\n\n");
            s.Append("| 名字 | 文件 | 说明 |\n|---|---|---|\n");
            for (int i = 0; i < Sprites.GetLength(0); i++)
                s.Append("| `").Append(Sprites[i, 0]).Append("` | ").Append(Sprites[i, 1]).Append(" | ").Append(Sprites[i, 2]).Append(" |\n");
            s.Append("\n小地图还复用已登记的 `panel`、`panel_light`、`round`。\n\n");

            s.Append("## 其他\n\n");
            s.Append("- 招牌和路牌的中文字用 `TextMesh` + 运行时的系统字体（`PartyHud.UIFont`），不需要登记资源。\n");
            s.Append("- 喷泉、水花用现有的 `fx_circle`、`fx_spark` 粒子材质。\n");
            s.Append("- 界面 Prefab：`MinimapUI`（`PartyUIPrefabBuilder` 里加一行 `BuildWindow(\"MinimapUI\", ..., ParkMinimapBuilder.Build)`）。\n");
            return s.ToString();
        }

        static string F(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }
}
