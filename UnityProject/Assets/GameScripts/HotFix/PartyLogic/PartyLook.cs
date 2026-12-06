namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 外观编码表。登录时只同步一个 0~15 的整数（塞进名单现有的 color*16+look 字段），
    /// 客户端和服务端都用这张纯 C# 表解释，保证各端对同一玩家看到同一套角色与配饰。
    /// </summary>
    public static class PartyLook
    {
        public const int Count = 12;
        public const int CharacterCount = 12;

        public static readonly string[] Names =
        {
            "派对背带", "雪花毛衣", "水手服", "独角兽", "熊熊装", "企鹅雪装",
            "摇滚明星", "忍者", "英雄斗篷", "小鸡装", "机器人", "猫耳围巾"
        };

        // 0 维京帽、1 遮阳帽、2 熊耳帽、3 猫耳帽、4 企鹅帽、5 耳机；-1 不戴。
        static readonly int[] Hats = { 0, 1, 2, 3, 4, 5, 3, 2, 5, 1, -1, -1 };
        // 0 圆框眼镜、1 运动眼镜、2 滑雪镜；-1 不戴。
        static readonly int[] Glasses = { -1, -1, -1, -1, -1, 0, -1, -1, 1, 2, 0, -1 };
        // 0 小背包、1 猫背包、2 企鹅背包、3 龟壳背包；-1 不背。
        static readonly int[] Backs = { -1, -1, -1, -1, -1, -1, 1, 0, -1, -1, 3, 2 };
        static readonly bool[] Scarfs = { false, false, false, false, false, false, false, false, false, true, false, true };

        public static int Clamp(int look) => look >= 0 && look < Count ? look : 0;
        public static int Character(int look) => Clamp(look) % CharacterCount;
        public static int Hat(int look) => Hats[Clamp(look)];
        public static int GlassesIndex(int look) => Glasses[Clamp(look)];
        public static int Back(int look) => Backs[Clamp(look)];
        public static bool Scarf(int look) => Scarfs[Clamp(look)];
    }
}
