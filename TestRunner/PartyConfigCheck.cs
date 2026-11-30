using System;
using System.Collections.Generic;
using System.Reflection;
using LobbySync.Demo.PartyIsland;

namespace LobbySync.TestRunner
{
    /// <summary>
    /// party 配置表的自检：Server/GameConfig 下的 bytes（Luban server 目标产物）读出来的
    /// PartyConfig 要和 PartyConfig.Default 逐字段一致——Default 是数据的镜像，漂移了就报错。
    /// </summary>
    static class PartyConfigCheck
    {
        static string FindDir()
        {
            foreach (string dir in new[]
            {
                System.IO.Path.Combine(AppContext.BaseDirectory, "GameConfig"),
                "GameConfig",
                System.IO.Path.Combine("Server", "GameConfig"),
                System.IO.Path.Combine("..", "..", "Server", "GameConfig"),
                System.IO.Path.Combine("..", "..", "..", "..", "Server", "GameConfig"),
                System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Server", "GameConfig"),
            })
            {
                if (System.IO.Directory.Exists(dir) && System.IO.File.Exists(System.IO.Path.Combine(dir, "party_tbtuning.bytes")))
                    return dir;
            }
            throw new Exception("找不到 Server/GameConfig 下的 party 表 bytes");
        }

        public static string Run()
        {
            string dir = FindDir();
            PartyConfig fromBytes = PartyConfigLoader.FromBytesDirectory(dir);
            PartyConfig defaults = PartyConfig.Default;
            var mismatches = new List<string>();
            int fields = 0;
            foreach (FieldInfo f in typeof(PartyConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object a = f.GetValue(defaults), b = f.GetValue(fromBytes);
                if (f.FieldType == typeof(int))
                {
                    fields++;
                    if ((int)a != (int)b) mismatches.Add(f.Name + ": 默认 " + a + " / 表 " + b);
                }
                else if (f.FieldType == typeof(PartyWeatherSegment[]))
                {
                    var sa = (PartyWeatherSegment[])a;
                    var sb = (PartyWeatherSegment[])b;
                    if (sa.Length != sb.Length) { mismatches.Add(f.Name + ": 长度 " + sa.Length + " / " + sb.Length); continue; }
                    for (int i = 0; i < sa.Length; i++)
                    {
                        fields += 4;
                        if (sa[i].Order != sb[i].Order) mismatches.Add(f.Name + "[" + i + "].Order: " + sa[i].Order + " / " + sb[i].Order);
                        if (sa[i].Kind != sb[i].Kind) mismatches.Add(f.Name + "[" + i + "].Kind: " + sa[i].Kind + " / " + sb[i].Kind);
                        if (sa[i].DurationFrames != sb[i].DurationFrames) mismatches.Add(f.Name + "[" + i + "].DurationFrames: " + sa[i].DurationFrames + " / " + sb[i].DurationFrames);
                        if (sa[i].TransitionFrames != sb[i].TransitionFrames) mismatches.Add(f.Name + "[" + i + "].TransitionFrames: " + sa[i].TransitionFrames + " / " + sb[i].TransitionFrames);
                    }
                }
            }
            if (mismatches.Count > 0)
                throw new Exception("party 表 bytes 和 PartyConfig.Default 不一致（改数据后要同步默认值，或反过来）：\n    " + string.Join("\n    ", mismatches));
            if (fromBytes.ComputeHash() != defaults.ComputeHash())
                throw new Exception("逐字段一致但哈希不同？ComputeHash 漏了字段");
            return dir + " 读出的配置和 PartyConfig.Default 逐字段一致（" + fields + " 个字段），哈希 " + defaults.ComputeHash().ToString("x16");
        }
    }
}
