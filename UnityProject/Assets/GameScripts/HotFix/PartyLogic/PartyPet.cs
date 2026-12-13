using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    public struct PartyPetInfo
    {
        public int Kind;
        public int Color;
        public string Name;
    }

    /// <summary>
    /// 萌宠图鉴与联机元数据（纯 C#，客户端与服务端共享校验）：
    /// 0 = 在小屋休息，1..8 = 8 种可领养的跟屁虫小伙伴（含人气小猫咪与彩虹小蜥蜴）。
    /// </summary>
    public static class PartyPet
    {
        public const int KindCount = 9;
        public const int ColorCount = 8;

        public const int ActionPet = 1;
        public const int ActionFeed = 2;
        public const int ActionSpin = 3;

        public static readonly string[] Names =
        {
            "在小屋休息", "布丁狗", "粉小猪", "小兔兔", "蓝小鸟", "云朵狗", "小狮子", "橘小猫", "彩虹蜥蜴"
        };

        public static readonly string[] DefaultNicknames =
        {
            "", "小布丁", "粉团子", "糯米兔", "蓝啾啾", "棉花糖", "小橘狮", "奶糖喵", "彩虹蜥"
        };

        public static readonly string[] CuteRandomNames =
        {
            "小布丁", "棉花糖", "糯米团", "甜甜圈", "小草莓", "水蜜桃",
            "小团子", "泡泡糖", "小奶糖", "小星宝", "糖豆儿", "蜜桃冻",
            "奶糖喵", "小橘子", "彩虹宝", "小呼噜"
        };

        public static readonly string[] ModelKeys =
        {
            null, "pet_basepet", "pet_pig", "pet_rabbit", "pet_bird", "pet_dog", "pet_lion", "pet_cat", "pet_lizard"
        };

        public static readonly string[] CollarNames =
        {
            "樱花粉", "奶油黄", "薄荷绿", "晴空蓝", "香芋紫", "蜜桃橘", "草莓红", "珍珠白"
        };

        public static int ClampKind(int kind) => kind >= 0 && kind < KindCount ? kind : 0;
        public static int ClampColor(int color) => color >= 0 && color < ColorCount ? color : 0;
        public static int ClampAction(int action) => action >= ActionPet && action <= ActionSpin ? action : ActionPet;

        public static string SanitizeName(string raw, int kind)
        {
            int k = ClampKind(kind);
            if (k == 0) return "";
            if (!string.IsNullOrEmpty(raw))
            {
                var sb = new StringBuilder();
                for (int i = 0; i < raw.Length && sb.Length < 8; i++)
                    if (!char.IsControl(raw[i])) sb.Append(raw[i]);
                string trimmed = sb.ToString().Trim();
                if (trimmed.Length > 0) return trimmed;
            }
            return DefaultNicknames[k];
        }

        public static string DisplayName(in PartyPetInfo info)
        {
            int k = ClampKind(info.Kind);
            if (k == 0) return "";
            return SanitizeName(info.Name, k);
        }
    }
}
