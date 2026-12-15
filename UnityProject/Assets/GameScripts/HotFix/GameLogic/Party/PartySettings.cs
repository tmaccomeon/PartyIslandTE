using System;
using GameLogic;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 玩家的本地设置：音量、镜头、画质、显示。存在 PlayerPrefs 里，下次启动还在。
    /// 这些只影响本机的表现，不会进入同步逻辑。
    /// 音量以 GameModule.Audio 的 MusicVolume/SoundVolume/UISoundVolume 为准：
    /// 设置页改的是这些值，PartySettings 负责持久化并在加载时同步过去。
    /// </summary>
    public static class PartySettings
    {
        /// <summary>存储键的前缀。测试时换一个前缀，避免动到真实设置。</summary>
        public static string Prefix = "PartyIslandTE.";

        public static float MusicVolume = 0.6f;
        public static float SfxVolume = 0.8f;
        /// <summary>镜头灵敏度倍数（0.3~2.5）。</summary>
        public static float CameraSensitivity = 1f;
        public static bool InvertY;
        /// <summary>撞击时镜头是否震动。</summary>
        public static bool Shake = true;
        public static bool MuteOnFocusLoss = true;
        /// <summary>画质：0 流畅、1 均衡、2 精致。</summary>
        public static int Quality = 2;
        public static bool Fullscreen;
        public static int ResolutionIndex = 1;
        public static string PlayerName = "";
        public static int ColorIndex = -1;
        public static int LookIndex = -1;
        public static int CustomAppearance = -1;
        public const int FavoriteSlotCount = 4;
        public static readonly int[] FavoriteLooks = { -1, -1, -1, -1 };
        public static int PetKind = 1;
        public static int PetColor;
        public static string PetName = "";
        public static int ArcadeBestScore;
        public static float BestSprintSeconds;
        public static float BestLapSeconds;
        public static int QuickUseItemId;
        public static string LastLanHost = "";
        public static readonly PartyWalletState Wallet = new PartyWalletState();
        public static readonly PartyHomeState Home = new PartyHomeState();
        public static readonly PartyQuestState Quests = new PartyQuestState();
        static bool usingRemoteHomeLayout;
        static string personalHomeBackup = "";

        static string TodayKey() => DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

        public static readonly int[,] Resolutions = { { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1440 } };
        public static readonly string[] QualityNames = { "流畅", "均衡", "精致" };

        /// <summary>设置发生变化（界面改了值或重新读取之后）。</summary>
        public static event Action Changed;

        /// <summary>把持久化的音量同步到 GameModule.Audio，之后的读取都以那里为准。</summary>
        public static void ApplyToAudioModule()
        {
            GameModule.Audio.MusicVolume = MusicVolume;
            GameModule.Audio.SoundVolume = SfxVolume;
            GameModule.Audio.UISoundVolume = SfxVolume;
        }

        public static void ResetToDefaults()
        {
            MusicVolume = 0.6f;
            SfxVolume = 0.8f;
            CameraSensitivity = 1f;
            InvertY = false;
            Shake = true;
            MuteOnFocusLoss = true;
            Quality = PlatformProfiles.Current.DefaultQuality;
            Fullscreen = false;
            ResolutionIndex = 1;
            PlayerName = "";
            ColorIndex = -1;
            LookIndex = -1;
            CustomAppearance = -1;
            for (int i = 0; i < FavoriteSlotCount; i++) FavoriteLooks[i] = -1;
            PetKind = 1;
            PetColor = 0;
            PetName = "";
            ArcadeBestScore = 0;
            BestSprintSeconds = 0f;
            BestLapSeconds = 0f;
            QuickUseItemId = 0;
            LastLanHost = "";
            usingRemoteHomeLayout = false;
            personalHomeBackup = "";
            Wallet.Reset(PartyShop.DefaultCoins);
            Home.ApplyStarterLayout(false);
            Quests.ResetAll(TodayKey());
        }

        public static void Load()
        {
            ResetToDefaults();
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "music", MusicVolume));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "sfx", SfxVolume));
            CameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "sensitivity", CameraSensitivity), 0.3f, 2.5f);
            InvertY = PlayerPrefs.GetInt(Prefix + "invertY", 0) != 0;
            Shake = PlayerPrefs.GetInt(Prefix + "shake", 1) != 0;
            MuteOnFocusLoss = PlayerPrefs.GetInt(Prefix + "muteUnfocused", 1) != 0;
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "quality", Quality), 0, 2);
            Fullscreen = PlayerPrefs.GetInt(Prefix + "fullscreen", 0) != 0;
            ResolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "resolution", ResolutionIndex), 0, Resolutions.GetLength(0) - 1);
            PlayerName = PlayerPrefs.GetString(Prefix + "name", "");
            ColorIndex = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "color", -1), -1, 7);
            LookIndex = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "look", -1), -1, PartyLook.Count - 1);
            int savedApp = PlayerPrefs.GetInt(Prefix + "appearance", -1);
            CustomAppearance = savedApp >= 0 ? PartyLook.SanitizePacked(savedApp) : -1;
            for (int i = 0; i < FavoriteSlotCount; i++)
            {
                int fav = PlayerPrefs.GetInt(Prefix + "fav_look_" + i, -1);
                FavoriteLooks[i] = fav >= 0 ? PartyLook.SanitizePacked(fav) : -1;
            }
            PetKind = PartyPet.ClampKind(PlayerPrefs.GetInt(Prefix + "pet_kind", 1));
            PetColor = PartyPet.ClampColor(PlayerPrefs.GetInt(Prefix + "pet_color", 0));
            PetName = PartyPet.SanitizeName(PlayerPrefs.GetString(Prefix + "pet_name", ""), PetKind);
            ArcadeBestScore = Mathf.Max(0, PlayerPrefs.GetInt(Prefix + "arcade_best", 0));
            BestSprintSeconds = Mathf.Max(0f, PlayerPrefs.GetFloat(Prefix + "best_sprint_sec", 0f));
            BestLapSeconds = Mathf.Max(0f, PlayerPrefs.GetFloat(Prefix + "best_lap_sec", 0f));
            QuickUseItemId = Mathf.Max(0, PlayerPrefs.GetInt(Prefix + "quick_item", 0));
            LastLanHost = PlayerPrefs.GetString(Prefix + "last_lan_host", "");
            Wallet.Coins = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "coins", PartyShop.DefaultCoins), 0, 999999);
            Wallet.DeserializeBag(PlayerPrefs.GetString(Prefix + "bag", ""));
            string homeRaw = PlayerPrefs.GetString(Prefix + "home_data", "");
            if (!Home.Deserialize(homeRaw)) Home.ApplyStarterLayout(false);
            string questRaw = PlayerPrefs.GetString(Prefix + "quests", "");
            Quests.Deserialize(questRaw, TodayKey());
            ApplyToAudioModule();
            Changed?.Invoke();
            GameEvent.Get<ISettingsEvent>()?.OnSettingsChanged();
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "music", MusicVolume);
            PlayerPrefs.SetFloat(Prefix + "sfx", SfxVolume);
            PlayerPrefs.SetFloat(Prefix + "sensitivity", CameraSensitivity);
            PlayerPrefs.SetInt(Prefix + "invertY", InvertY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "shake", Shake ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "muteUnfocused", MuteOnFocusLoss ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "quality", Quality);
            PlayerPrefs.SetInt(Prefix + "fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "resolution", ResolutionIndex);
            PlayerPrefs.SetString(Prefix + "name", PlayerName ?? "");
            PlayerPrefs.SetInt(Prefix + "color", ColorIndex);
            PlayerPrefs.SetInt(Prefix + "look", LookIndex);
            PlayerPrefs.SetInt(Prefix + "appearance", CustomAppearance);
            for (int i = 0; i < FavoriteSlotCount; i++)
                PlayerPrefs.SetInt(Prefix + "fav_look_" + i, FavoriteLooks[i]);
            PlayerPrefs.SetInt(Prefix + "pet_kind", PetKind);
            PlayerPrefs.SetInt(Prefix + "pet_color", PetColor);
            PlayerPrefs.SetString(Prefix + "pet_name", PetName ?? "");
            PlayerPrefs.SetInt(Prefix + "arcade_best", ArcadeBestScore);
            PlayerPrefs.SetFloat(Prefix + "best_sprint_sec", BestSprintSeconds);
            PlayerPrefs.SetFloat(Prefix + "best_lap_sec", BestLapSeconds);
            PlayerPrefs.SetInt(Prefix + "quick_item", QuickUseItemId);
            PlayerPrefs.SetString(Prefix + "last_lan_host", LastLanHost ?? "");
            PlayerPrefs.SetInt(Prefix + "coins", Wallet.Coins);
            PlayerPrefs.SetString(Prefix + "bag", Wallet.SerializeBag());
            PlayerPrefs.SetString(Prefix + "home_data", usingRemoteHomeLayout ? personalHomeBackup : Home.Serialize());
            PlayerPrefs.SetString(Prefix + "quests", Quests.Serialize());
            PlayerPrefs.Save();
            ApplyToAudioModule();
            Changed?.Invoke();
            GameEvent.Get<ISettingsEvent>()?.OnSettingsChanged();
        }

        /// <summary>加入他人房间时临时应用房主的家园摆设，不覆盖本地玩家自己的存档。</summary>
        public static void ApplyRemoteHomeLayout(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            if (!usingRemoteHomeLayout)
            {
                personalHomeBackup = Home.Serialize();
                usingRemoteHomeLayout = true;
            }
            Home.Deserialize(raw);
            Changed?.Invoke();
        }

        /// <summary>退回登录页或恢复本地房主身份时还原自己的本地家园存档。</summary>
        public static void RestorePersonalHomeLayout()
        {
            if (!usingRemoteHomeLayout) return;
            usingRemoteHomeLayout = false;
            if (!Home.Deserialize(personalHomeBackup)) Home.ApplyStarterLayout(false);
            personalHomeBackup = "";
            Changed?.Invoke();
        }

        public static void AddWalletCoins(int delta, bool save = true)
        {
            Wallet.AddCoins(delta);
            if (save) Save();
            else { Changed?.Invoke(); GameEvent.Get<ISettingsEvent>()?.OnSettingsChanged(); }
        }

        public static bool AddBagItem(int itemId, int qty = 1, bool save = true)
        {
            if (!Wallet.AddItem(itemId, qty)) return false;
            if (save) Save();
            else { Changed?.Invoke(); GameEvent.Get<ISettingsEvent>()?.OnSettingsChanged(); }
            return true;
        }

        public static bool TryBuyShopItem(int itemId, int qty = 1)
        {
            if (!Wallet.TryBuy(itemId, qty)) return false;
            if (PartyShop.TryGetItem(itemId, out ShopItemDef def) && def.Category != ShopCategory.Treasures)
                QuickUseItemId = itemId;
            Save();
            return true;
        }

        public static int GetPreferredQuickUseItemId()
        {
            if (QuickUseItemId > 0 && Wallet.GetCount(QuickUseItemId) > 0
                && PartyShop.TryGetItem(QuickUseItemId, out ShopItemDef curDef)
                && curDef.Category != ShopCategory.Treasures)
                return QuickUseItemId;
            for (int i = 0; i < PartyShop.Items.Length; i++)
            {
                ShopItemDef item = PartyShop.Items[i];
                if (item.Category == ShopCategory.Treasures) continue;
                if (Wallet.GetCount(item.Id) > 0)
                {
                    QuickUseItemId = item.Id;
                    return item.Id;
                }
            }
            return 0;
        }

        public static bool RecordQuestProgress(int questId, int delta = 1)
        {
            Quests.EnsureDay(TodayKey());
            bool newlyCompleted = Quests.RecordProgress(questId, delta);
            Save();
            if (newlyCompleted && PartyQuestCatalog.TryGet(questId, out QuestDef def))
                PartyHud.Current?.Toast("心愿达成「" + def.Title + "」！去6号岛童话邮筒领 +" + def.RewardCoins + " 币奖励吧~");
            return newlyCompleted;
        }

        public static bool TrySellShopItem(int itemId, int qty = 1)
        {
            if (!Wallet.TrySell(itemId, qty)) return false;
            Save();
            return true;
        }

        public static bool TryUseShopItem(int itemId)
        {
            if (!Wallet.TryUse(itemId)) return false;
            Save();
            return true;
        }

        /// <summary>删除所有已保存的设置（测试收尾用）。</summary>
        public static void DeleteSaved()
        {
            foreach (string key in new[] { "music", "sfx", "sensitivity", "invertY", "shake", "muteUnfocused", "quality", "fullscreen", "resolution", "name", "color", "look", "appearance", "fav_look_0", "fav_look_1", "fav_look_2", "fav_look_3", "pet_kind", "pet_color", "pet_name", "arcade_best", "best_sprint_sec", "best_lap_sec", "quick_item", "coins", "bag", "home_data", "quests" })
                PlayerPrefs.DeleteKey(Prefix + key);
        }

        /// <summary>把画质设置应用到引擎，并统一关闭软粒子避免贴地特效被深度裁切。</summary>
        public static void ApplyQuality()
        {
            PlatformProfiles.Current.Quality.GetTier(Quality).Apply();
            QualitySettings.softParticles = false;
        }

        /// <summary>把分辨率和全屏设置应用到窗口。只在玩家主动改设置时调用，启动时不调用（不覆盖命令行指定的窗口大小）。</summary>
        public static void ApplyDisplay()
        {
            if (Fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Resolutions[ResolutionIndex, 0], Resolutions[ResolutionIndex, 1], FullScreenMode.Windowed);
        }
    }
}
