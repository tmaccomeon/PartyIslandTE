namespace LobbySync.Demo.PartyIsland
{
    public struct PartyAppearance
    {
        public int Outfit;
        public int Color;
        public bool HasCustom;
        public int Hat;
        public int Glasses;
        public int Back;
        public int Scarf;
        public int HairDye;
        public int SkinTone;
    }

    /// <summary>
    /// 外观编码与换装部位映射表（纯 C#，客户端与服务端共同校验和解释）：
    /// - 兼容旧编码 0~127：`color * 16 + outfit`（HasCustom = false，直接沿用预制整套模型）。
    /// - 扩展编码（bit7 = 1）：在保留 outfit(0..3) 与 color(4..6) 的同时携带头饰、眼镜、背包、
    ///   围巾、发色和肤色（bits 8..25），支持局内换装 RPC 实时同步给全房间玩家。
    /// </summary>
    public static class PartyLook
    {
        public const int Count = 12;
        public const int CharacterCount = 12;
        public const int CustomFlag = 1 << 7;

        public static readonly string[] Names =
        {
            "派对背带", "雪花毛衣", "水手服", "独角兽", "熊熊装", "企鹅雪装",
            "摇滚明星", "忍者", "英雄斗篷", "小鸡装", "机器人", "猫耳围巾"
        };

        // 0 维京帽、1 遮阳帽、2 熊耳帽、3 猫耳帽、4 企鹅帽、5 耳机；-1 不戴（给非人形或兼容接口用）。
        static readonly int[] Hats = { 0, 1, 2, 3, 4, 5, 3, 2, 5, 1, -1, -1 };
        // 0 圆框眼镜、1 运动眼镜、2 滑雪镜；-1 不戴。
        static readonly int[] Glasses = { -1, -1, -1, -1, -1, 0, -1, -1, 1, 2, 0, -1 };
        // 0 小背包、1 猫背包、2 企鹅背包、3 龟壳背包；-1 不背。
        static readonly int[] Backs = { -1, -1, -1, -1, -1, -1, 1, 0, -1, -1, 3, 2 };
        static readonly bool[] Scarfs = { false, false, false, false, false, false, false, false, false, true, false, true };

        public static readonly string[] HatChoices =
        {
            "套装默认", "不戴帽", "维京头盔", "度假草帽", "熊耳帽", "猫耳帽",
            "企鹅帽", "潮酷耳机", "公主皇冠", "小飞侠帽", "雪人毛线帽", "水手帽"
        };

        public static readonly string[] HatModelKeys =
        {
            null, null, "hat_viking", "hat_sun", "hat_bear", "hat_cat",
            "hat_penguin", "hat_headphones", "hat_tiara", "hat_peterpan", "hat_snowman", "hat_sailor"
        };

        public static readonly string[] GlassesChoices =
        {
            "套装默认", "不戴眼镜", "圆框眼镜", "运动墨镜", "滑雪护目镜"
        };

        public static readonly string[] GlassesModelKeys =
        {
            null, null, "glasses_round", "glasses_sport", "glasses_ski"
        };

        public static readonly string[] BackChoices =
        {
            "套装默认", "不背包", "帆布书包", "猫咪背包", "企鹅背包", "龟壳背包"
        };

        public static readonly string[] BackModelKeys =
        {
            null, null, "back_bag", "back_cat", "back_penguin", "back_shell"
        };

        public static readonly string[] ScarfChoices = { "套装默认", "无围巾", "条纹围巾" };
        public const string ScarfModelKey = "scarf_striped";

        public static readonly string[] HairDyeNames =
        {
            "套装默认", "焦糖棕", "蜜糖金", "深海蓝", "樱花粉", "烈焰红", "薄荷青", "星空紫"
        };

        public static readonly string[] SkinToneNames =
        {
            "套装默认", "暖桃粉", "阳光蜜", "小麦棕", "雪瓷白"
        };

        public static int Clamp(int look) => look >= 0 && look < Count ? look : 0;
        public static int Character(int look) => Clamp(look) % CharacterCount;
        public static int Hat(int look) => Hats[Clamp(look)];
        public static int GlassesIndex(int look) => Glasses[Clamp(look)];
        public static int Back(int look) => Backs[Clamp(look)];
        public static bool Scarf(int look) => Scarfs[Clamp(look)];

        public static bool HasCustom(int packed) => (packed & CustomFlag) != 0;
        public static int GetOutfit(int packed) => Clamp(packed & 15);
        public static int GetColor(int packed) => (packed >> 4) & 7;

        public static PartyAppearance Unpack(int packed)
        {
            bool custom = HasCustom(packed);
            return new PartyAppearance
            {
                Outfit = GetOutfit(packed),
                Color = GetColor(packed),
                HasCustom = custom,
                Hat = custom ? ClampRange((packed >> 8) & 15, HatChoices.Length) : 0,
                Glasses = custom ? ClampRange((packed >> 12) & 7, GlassesChoices.Length) : 0,
                Back = custom ? ClampRange((packed >> 15) & 7, BackChoices.Length) : 0,
                Scarf = custom ? ClampRange((packed >> 18) & 3, ScarfChoices.Length) : 0,
                HairDye = custom ? ClampRange((packed >> 20) & 7, HairDyeNames.Length) : 0,
                SkinTone = custom ? ClampRange((packed >> 23) & 7, SkinToneNames.Length) : 0
            };
        }

        public static int Pack(in PartyAppearance a)
        {
            int outfit = Clamp(a.Outfit);
            int color = ClampRange(a.Color, 8);
            bool anyCustom = a.HasCustom || a.Hat != 0 || a.Glasses != 0 || a.Back != 0 || a.Scarf != 0 || a.HairDye != 0 || a.SkinTone != 0;
            if (!anyCustom) return color * 16 + outfit;

            int value = outfit | (color << 4) | CustomFlag;
            value |= ClampRange(a.Hat, HatChoices.Length) << 8;
            value |= ClampRange(a.Glasses, GlassesChoices.Length) << 12;
            value |= ClampRange(a.Back, BackChoices.Length) << 15;
            value |= ClampRange(a.Scarf, ScarfChoices.Length) << 18;
            value |= ClampRange(a.HairDye, HairDyeNames.Length) << 20;
            value |= ClampRange(a.SkinTone, SkinToneNames.Length) << 23;
            return value;
        }

        public static int SanitizePacked(int packed)
        {
            if (packed < 0) return 0;
            PartyAppearance a = Unpack(packed);
            return Pack(in a);
        }

        static int ClampRange(int v, int count) => v >= 0 && v < count ? v : 0;
    }
}
