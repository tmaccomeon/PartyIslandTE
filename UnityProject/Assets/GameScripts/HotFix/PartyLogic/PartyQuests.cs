using System;
using System.Globalization;
using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    public struct QuestDef
    {
        public int Id;
        public string Title;
        public string Desc;
        public string Guide;
        public int Target;
        public int RewardCoins;
    }

    public static class PartyQuestCatalog
    {
        public static readonly QuestDef[] Quests =
        {
            new QuestDef { Id = 1, Title = "小小采集家", Desc = "采集小花、蘑菇、贝壳或宝石", Guide = "在草地/沙滩/瀑布旁按 F 采摘 3 次", Target = 3, RewardCoins = 25 },
            new QuestDef { Id = 2, Title = "打地鼠小能手", Desc = "挑战西岛海滨街机「萌宠打地鼠」", Guide = "过西桥到红房子旁街机玩 1 局", Target = 1, RewardCoins = 30 },
            new QuestDef { Id = 3, Title = "萌宠好伙伴", Desc = "摸摸或喂小零食给可爱萌宠", Guide = "靠近萌宠按 F 摸摸或喂小零食 2 次", Target = 2, RewardCoins = 20 },
            new QuestDef { Id = 4, Title = "小岛布置师", Desc = "DIY 装扮你的 6 号岛童话家园", Guide = "按 H 摆 1 件家具或换一套小屋风格", Target = 1, RewardCoins = 25 },
            new QuestDef { Id = 5, Title = "商场小达人", Desc = "去南岛阳光商场买买买或卖宝藏", Guide = "按 G 买 1 件玩具甜品或卖 1 件宝藏", Target = 1, RewardCoins = 20 },
            new QuestDef { Id = 6, Title = "欢乐冒险王", Desc = "吹海风坐下休息、许愿或坐热气球", Guide = "在长椅/躺巾休息、喷泉许愿或乘气球 2 次", Target = 2, RewardCoins = 25 }
        };

        public static bool TryGet(int id, out QuestDef def)
        {
            for (int i = 0; i < Quests.Length; i++)
            {
                if (Quests[i].Id == id) { def = Quests[i]; return true; }
            }
            def = default;
            return false;
        }
    }

    /// <summary>
    /// 6 号岛童话邮筒「每日海岛小冒险」心愿单状态（纯 C#，可跨天重置或手动开启新一轮）。
    /// </summary>
    public sealed class PartyQuestState
    {
        public const int Count = 6;

        public string DayKey { get; private set; } = "";
        public int[] Progress { get; } = new int[Count];
        public int ClaimedMask { get; private set; }

        public void EnsureDay(string dayKey)
        {
            string key = dayKey ?? "";
            if (string.IsNullOrEmpty(key) || string.Equals(DayKey, key, StringComparison.Ordinal)) return;
            DayKey = key;
            ResetProgress();
        }

        public void ResetProgress()
        {
            for (int i = 0; i < Count; i++) Progress[i] = 0;
            ClaimedMask = 0;
        }

        public void ResetAll(string dayKey)
        {
            DayKey = dayKey ?? "";
            ResetProgress();
        }

        public int GetProgress(int questId)
        {
            int idx = questId - 1;
            return idx >= 0 && idx < Count ? Progress[idx] : 0;
        }

        public bool IsClaimed(int questId)
        {
            int idx = questId - 1;
            return idx >= 0 && idx < Count && (ClaimedMask & (1 << idx)) != 0;
        }

        public bool IsCompleted(int questId)
        {
            return PartyQuestCatalog.TryGet(questId, out QuestDef def) && GetProgress(questId) >= def.Target;
        }

        public bool CanClaim(int questId) => IsCompleted(questId) && !IsClaimed(questId);

        public int CompletedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < PartyQuestCatalog.Quests.Length; i++)
                    if (Progress[i] >= PartyQuestCatalog.Quests[i].Target) n++;
                return n;
            }
        }

        public int ClaimedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Count; i++)
                    if ((ClaimedMask & (1 << i)) != 0) n++;
                return n;
            }
        }

        public int ClaimableCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < PartyQuestCatalog.Quests.Length; i++)
                    if (Progress[i] >= PartyQuestCatalog.Quests[i].Target && (ClaimedMask & (1 << i)) == 0) n++;
                return n;
            }
        }

        public bool AllClaimed => ClaimedCount >= Count;

        /// <summary>记录某项心愿进展，返回是否刚好在本步第一次达到目标。</summary>
        public bool RecordProgress(int questId, int delta = 1)
        {
            if (delta <= 0 || !PartyQuestCatalog.TryGet(questId, out QuestDef def)) return false;
            int idx = questId - 1;
            int prev = Progress[idx];
            if (prev >= def.Target) return false;
            int next = prev + delta;
            if (next > def.Target) next = def.Target;
            Progress[idx] = next;
            return prev < def.Target && next >= def.Target;
        }

        public bool TryClaim(int questId, out int rewardCoins)
        {
            rewardCoins = 0;
            if (!CanClaim(questId) || !PartyQuestCatalog.TryGet(questId, out QuestDef def)) return false;
            int idx = questId - 1;
            ClaimedMask |= 1 << idx;
            rewardCoins = def.RewardCoins;
            return true;
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append(DayKey ?? "").Append('|');
            for (int i = 0; i < Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Progress[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.Append('|').Append(ClaimedMask.ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public bool Deserialize(string raw, string expectedDayKey = null)
        {
            ResetProgress();
            if (string.IsNullOrEmpty(raw))
            {
                if (!string.IsNullOrEmpty(expectedDayKey)) DayKey = expectedDayKey;
                return false;
            }
            string[] parts = raw.Split('|');
            if (parts.Length < 3)
            {
                if (!string.IsNullOrEmpty(expectedDayKey)) DayKey = expectedDayKey;
                return false;
            }
            string savedDay = parts[0];
            if (!string.IsNullOrEmpty(expectedDayKey) && !string.Equals(savedDay, expectedDayKey, StringComparison.Ordinal))
            {
                DayKey = expectedDayKey;
                return false;
            }
            DayKey = savedDay;
            string[] progTokens = parts[1].Split(',');
            for (int i = 0; i < Count && i < progTokens.Length; i++)
            {
                if (int.TryParse(progTokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0)
                    Progress[i] = v > PartyQuestCatalog.Quests[i].Target ? PartyQuestCatalog.Quests[i].Target : v;
            }
            if (int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mask))
                ClaimedMask = mask & ((1 << Count) - 1);
            return true;
        }
    }
}
