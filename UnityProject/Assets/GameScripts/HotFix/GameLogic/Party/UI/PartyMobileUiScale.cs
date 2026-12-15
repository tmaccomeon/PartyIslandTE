using System;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 移动端（20:9 高分屏如 2400×1080）全界面按钮与文字自适应放大：
    /// 1600×900 基准下保证全岛所有窗口的按钮高度（52~90px）与按钮字号（19~40px）在手机上清晰好按、不截断、不重叠；
    /// 仅在触屏/移动端生效，桌面版 100% 保持原样。
    /// </summary>
    public static class PartyMobileUiScale
    {
        sealed class MobileUiScaledMarker : MonoBehaviour
        {
        }

        public static void Apply(Transform root)
        {
            if (root == null) return;
            if (PlatformProfiles.Current == null || !PlatformProfiles.Current.UseTouchControls) return;
            ApplyInternal(root, skipIfMarked: true);
        }

        /// <summary>单元测试与校验用：无视当前平台强制对传入窗口执行移动端排版放大。</summary>
        public static void ApplyUnconditional(Transform root)
        {
            if (root == null) return;
            ApplyInternal(root, skipIfMarked: true);
        }

        /// <summary>主城 HUD 进入触屏模式时调用（在 IslandHudUI.SetTouchMode 之后覆盖按钮尺寸与字号）。</summary>
        public static void ApplyHud(Transform root)
        {
            if (root == null) return;
            ApplyIslandHud(root);
            BoostResidualFonts(root);
            ApplyAllUnifiedShadows(root);
        }

        static void ApplyInternal(Transform root, bool skipIfMarked)
        {
            if (skipIfMarked && root.GetComponent<MobileUiScaledMarker>() != null) return;
            if (root.GetComponent<MobileUiScaledMarker>() == null)
                root.gameObject.AddComponent<MobileUiScaledMarker>();

            if (IsWindow(root, "LoginUI")) ApplyLogin(root);
            else if (IsWindow(root, "IslandHudUI")) ApplyIslandHud(root);
            else if (IsWindow(root, "MinimapUI")) ApplyMinimap(root);
            else if (IsWindow(root, "TouchControlsUI")) ApplyTouchControls(root);
            else if (IsWindow(root, "WardrobeUI")) ApplyWardrobe(root);
            else if (IsWindow(root, "PetUI")) ApplyPet(root);
            else if (IsWindow(root, "ShopUI")) ApplyShop(root);
            else if (IsWindow(root, "HomeUI")) ApplyHome(root);
            else if (IsWindow(root, "PhotoUI")) ApplyPhoto(root);
            else if (IsWindow(root, "ArcadeUI")) ApplyArcade(root);
            else if (IsWindow(root, "MailboxUI")) ApplyMailbox(root);
            else if (IsWindow(root, "SettingsUI")) ApplySettings(root);
            else if (IsWindow(root, "MenuUI")) ApplyMenu(root);
            else if (IsWindow(root, "OverlayUI")) ApplyOverlay(root);

            if (!IsWindow(root, "NameplateLayer"))
                BoostResidualFonts(root);
            ApplyAllUnifiedShadows(root);
        }

        static void ApplyAllUnifiedShadows(Transform root)
        {
            Text[] texts = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
                PartyUIBuilder.ApplyUnifiedTextShadow(texts[i]);
        }

        static bool IsWindow(Transform root, string windowName)
        {
            string n = root.name;
            return string.Equals(n, windowName, StringComparison.Ordinal)
                || n.StartsWith(windowName + "(Clone)", StringComparison.Ordinal);
        }

        static void ApplyLogin(Transform root)
        {
            const string card = "m_rect_Card";
            Resize(root, card, null, new Vector2(960f, 776f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 118f));
            Resize(root, card + "/m_text_Title", new Vector2(0f, -14f), new Vector2(820f, 60f));
            SetTextFont(root, card + "/m_text_Title", 50, true, 36);
            Resize(root, card + "/m_text_Subtitle", new Vector2(0f, -78f), new Vector2(820f, 32f));
            SetTextFont(root, card + "/m_text_Subtitle", 23, true, 17);

            Resize(root, card + "/m_input_Name", new Vector2(0f, -134f), new Vector2(820f, 68f));
            PadInputField(root, card + "/m_input_Name", 28);

            Resize(root, card + "/m_text_ColorLabel", new Vector2(0f, -212f), new Vector2(820f, 32f));
            SetTextFont(root, card + "/m_text_ColorLabel", 24, true, 18);
            for (int i = 0; i < 8; i++)
            {
                string p = card + "/m_btn_Color" + i;
                Resize(root, p, new Vector2(-308f + i * 88f, -272f), new Vector2(60f, 60f));
                Resize(root, p + "/m_img_Fill", Vector2.zero, new Vector2(48f, 48f));
            }

            Resize(root, card + "/m_text_LookLabel", new Vector2(0f, -328f), new Vector2(820f, 32f));
            SetTextFont(root, card + "/m_text_LookLabel", 24, true, 18);
            for (int i = 0; i < PartyLook.Count; i++)
            {
                int col = i % 6, row = i / 6;
                string p = card + "/m_btn_Look" + i;
                Resize(root, p, new Vector2(-360f + col * 144f, -396f - row * 82f), new Vector2(138f, 70f));
                SetButtonFont(root, p, 24, 19);
            }

            Resize(root, card + "/m_btn_Enter", new Vector2(-154f, 76f), new Vector2(512f, 92f));
            SetButtonFont(root, card + "/m_btn_Enter", 36, 24);
            Resize(root, card + "/m_btn_Lan", new Vector2(262f, 76f), new Vector2(296f, 92f));
            SetButtonFont(root, card + "/m_btn_Lan", 27, 20);
            Resize(root, card + "/m_text_Tip", new Vector2(0f, 20f), new Vector2(840f, 32f));
            SetText(root, card + "/m_text_Tip", "点进入自动建房开玩 · 同 Wi-Fi 加入点右侧联机");
            SetTextFont(root, card + "/m_text_Tip", 21, true, 16);

            const string lanCard = "m_go_LanPanel/m_rect_LanCard";
            Resize(root, lanCard, new Vector2(0f, 4f), new Vector2(960f, 690f));
            Resize(root, lanCard + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 80f));
            Resize(root, lanCard + "/m_text_LanTitle", new Vector2(32f, -14f), new Vector2(680f, 54f));
            SetTextFont(root, lanCard + "/m_text_LanTitle", 36, true, 26);
            Resize(root, lanCard + "/m_btn_LanClose", new Vector2(-20f, -11f), new Vector2(58f, 58f));
            Resize(root, lanCard + "/m_btn_LanClose/m_img_Icon", Vector2.zero, new Vector2(28f, 28f));

            Resize(root, lanCard + "/m_go_LocalIpBar", new Vector2(32f, -92f), new Vector2(896f, 58f));
            SetTextFont(root, lanCard + "/m_go_LocalIpBar/m_text_LocalIp", 23, true, 18);

            Resize(root, lanCard + "/m_text_RoomsLabel", new Vector2(32f, -158f), new Vector2(660f, 44f));
            SetTextFont(root, lanCard + "/m_text_RoomsLabel", 23, true, 18);
            Resize(root, lanCard + "/m_btn_LanRefresh", new Vector2(-32f, -154f), new Vector2(168f, 52f));
            SetButtonFont(root, lanCard + "/m_btn_LanRefresh", 24, 20);

            Resize(root, lanCard + "/m_go_RoomList", new Vector2(32f, -214f), new Vector2(896f, 282f));
            SetTextFont(root, lanCard + "/m_go_RoomList/m_text_LanEmpty", 22, true, 18);
            for (int i = 0; i < 4; i++)
            {
                string rp = lanCard + "/m_go_RoomList/m_btn_LanRoom" + i;
                Resize(root, rp, new Vector2(12f, -12f - i * 68f), new Vector2(872f, 60f));
                SetButtonFont(root, rp, 24, 20);
            }

            Resize(root, lanCard + "/m_text_ManualLabel", new Vector2(32f, -510f), new Vector2(896f, 34f));
            SetTextFont(root, lanCard + "/m_text_ManualLabel", 22, true, 17);
            Resize(root, lanCard + "/m_input_LanHost", new Vector2(32f, -548f), new Vector2(626f, 66f));
            PadInputField(root, lanCard + "/m_input_LanHost", 26);
            Resize(root, lanCard + "/m_btn_LanJoin", new Vector2(-32f, -548f), new Vector2(252f, 66f));
            SetButtonFont(root, lanCard + "/m_btn_LanJoin", 28, 22);
            Resize(root, lanCard + "/m_text_LanHint", new Vector2(0f, 16f), new Vector2(896f, 34f));
            SetTextFont(root, lanCard + "/m_text_LanHint", 21, true, 16);
        }

        static void ApplyIslandHud(Transform root)
        {
            Resize(root, "m_go_StatusPanel", new Vector2(18f, -14f), new Vector2(376f, 84f));
            Resize(root, "m_go_StatusPanel/m_img_PeopleIcon", new Vector2(16f, -15f), new Vector2(22f, 22f));
            Resize(root, "m_go_StatusPanel/m_img_PingIcon", new Vector2(16f, -47f), new Vector2(22f, 22f));
            Resize(root, "m_go_StatusPanel/m_text_Status", new Vector2(46f, -8f), new Vector2(174f, 68f));
            SetTextFont(root, "m_go_StatusPanel/m_text_Status", 20, true, 16, 1.15f);
            Resize(root, "m_go_StatusPanel/m_img_StallDot", new Vector2(222f, -17f), new Vector2(12f, 12f));

            const string wToggle = "m_go_StatusPanel/m_btn_WeatherToggle";
            Resize(root, wToggle, new Vector2(-10f, -16f), new Vector2(128f, 52f));
            Resize(root, wToggle + "/m_img_WeatherIcon", new Vector2(-42f, 0f), new Vector2(24f, 24f));
            Resize(root, wToggle + "/m_text_EnvBadge", new Vector2(14f, 0f), new Vector2(86f, 40f));
            SetTextFont(root, wToggle + "/m_text_EnvBadge", 19, true, 15);

            void StyleMedallion(string path, Vector2 anchor, Vector2 pos, float w, float h, float medSize, float iconSize)
            {
                RectTransform r = FindRect(root, path);
                if (r == null) return;
                r.anchorMin = anchor;
                r.anchorMax = anchor;
                r.pivot = anchor;
                r.anchoredPosition = pos;
                r.sizeDelta = new Vector2(w, h);
                Resize(r, "m_img_Medallion", Vector2.zero, new Vector2(medSize, medSize));
                Resize(r, "m_img_Icon", new Vector2(0f, -medSize * 0.5f), new Vector2(iconSize, iconSize));
                Resize(r, "m_img_LabelBg", Vector2.zero, new Vector2(w + 4f, 26f));
                Resize(r, "m_text_Label", Vector2.zero, new Vector2(w + 6f, 24f));
                SetTextFont(r, "m_text_Label", 20, true, 14);
                SetTextOverflowTruncate(r, "m_text_Label");
            }

            // 右上菜单勋章与 TouchControlsUI 聊天/地图保持 112×112 居中大字体完全对称
            RectTransform gearRt = FindRect(root, "m_btn_Gear");
            if (gearRt != null)
            {
                gearRt.anchorMin = PartyUIBuilder.TR;
                gearRt.anchorMax = PartyUIBuilder.TR;
                gearRt.pivot = PartyUIBuilder.TR;
                gearRt.anchoredPosition = new Vector2(-18f, -18f);
                gearRt.sizeDelta = new Vector2(112f, 112f);
                RectTransform gMed = FindRect(gearRt, "m_img_Medallion");
                if (gMed != null) { gMed.anchorMin = PartyUIBuilder.CC; gMed.anchorMax = PartyUIBuilder.CC; gMed.pivot = PartyUIBuilder.CC; gMed.anchoredPosition = Vector2.zero; gMed.sizeDelta = new Vector2(112f, 112f); }
                RectTransform gIco = FindRect(gearRt, "m_img_Icon");
                if (gIco != null)
                {
                    gIco.anchorMin = PartyUIBuilder.CC; gIco.anchorMax = PartyUIBuilder.CC; gIco.pivot = PartyUIBuilder.CC; gIco.anchoredPosition = Vector2.zero; gIco.sizeDelta = new Vector2(54f, 54f);
                    Image gIcoImg = gIco.GetComponent<Image>();
                    if (gIcoImg != null) gIcoImg.color = new Color(0.95f, 0.88f, 0.72f, 0.28f);
                }
                Transform gLblBg = gearRt.Find("m_img_LabelBg");
                if (gLblBg != null) gLblBg.gameObject.SetActive(false);
                RectTransform gLbl = FindRect(gearRt, "m_text_Label");
                if (gLbl != null) { gLbl.anchorMin = PartyUIBuilder.CC; gLbl.anchorMax = PartyUIBuilder.CC; gLbl.pivot = PartyUIBuilder.CC; gLbl.anchoredPosition = Vector2.zero; gLbl.sizeDelta = new Vector2(104f, 48f); }
                SetTextFont(gearRt, "m_text_Label", 30, true, 24);
                SetTextOverflowTruncate(gearRt, "m_text_Label");
            }

            StyleMedallion("m_btn_Wardrobe", PartyUIBuilder.TL, new Vector2(252f, -116f), 78f, 88f, 62f, 32f);
            StyleMedallion("m_btn_Shop", PartyUIBuilder.TL, new Vector2(340f, -116f), 78f, 88f, 62f, 32f);
            StyleMedallion("m_btn_Pet", PartyUIBuilder.TL, new Vector2(428f, -116f), 78f, 88f, 62f, 32f);
            StyleMedallion("m_btn_Home", PartyUIBuilder.TL, new Vector2(252f, -218f), 78f, 88f, 62f, 32f);
            StyleMedallion("m_btn_Photo", PartyUIBuilder.TL, new Vector2(340f, -218f), 78f, 88f, 62f, 32f);
            StyleMedallion("m_btn_Aerial", PartyUIBuilder.TL, new Vector2(428f, -218f), 78f, 88f, 62f, 32f);

            RectTransform coinBadgeRt = FindRect(root, "m_go_CoinBadge");
            if (coinBadgeRt != null)
            {
                coinBadgeRt.anchorMin = PartyUIBuilder.TL;
                coinBadgeRt.anchorMax = PartyUIBuilder.TL;
                coinBadgeRt.pivot = PartyUIBuilder.TL;
                coinBadgeRt.anchoredPosition = new Vector2(406f, -28f);
                coinBadgeRt.sizeDelta = new Vector2(132f, 48f);
                RectTransform cIco = FindRect(coinBadgeRt, "m_img_CoinIco");
                if (cIco != null)
                {
                    cIco.anchoredPosition = new Vector2(24f, 0f);
                    cIco.sizeDelta = new Vector2(26f, 26f);
                }
                RectTransform cTxt = FindRect(coinBadgeRt, "m_text_Coins");
                if (cTxt != null)
                {
                    cTxt.anchoredPosition = new Vector2(44f, 0f);
                    cTxt.sizeDelta = new Vector2(78f, 36f);
                }
                SetTextFont(coinBadgeRt, "m_text_Coins", 22, true, 15);
                SetTextOverflowTruncate(coinBadgeRt, "m_text_Coins");
            }

            Resize(root, "m_go_EnvPanel", new Vector2(18f, -314f), new Vector2(480f, 166f));
            Resize(root, "m_go_EnvPanel/m_text_EnvTitle", new Vector2(0f, -10f), new Vector2(468f, 28f));
            SetTextFont(root, "m_go_EnvPanel/m_text_EnvTitle", 20, true, 15);
            string[] timeBtns = { "m_btn_TimeAuto", "m_btn_TimeDay", "m_btn_TimeSunset", "m_btn_TimeNight" };
            for (int i = 0; i < timeBtns.Length; i++)
            {
                string p = "m_go_EnvPanel/" + timeBtns[i];
                Resize(root, p, new Vector2(14f + i * 118f, -44f), new Vector2(110f, 52f));
                SetButtonFont(root, p, 23, 19);
            }
            string[] wBtns = { "m_btn_WeatherAuto", "m_btn_Weather0", "m_btn_Weather1", "m_btn_Weather2", "m_btn_Weather3", "m_btn_Weather4" };
            for (int i = 0; i < wBtns.Length; i++)
            {
                string p = "m_go_EnvPanel/" + wBtns[i];
                Resize(root, p, new Vector2(14f + i * 80f, -108f), new Vector2(72f, 52f));
                SetButtonFont(root, p, 23, 19);
            }

            Resize(root, "m_go_RosterPanel", new Vector2(-20f, -152f), new Vector2(298f, 266f));
            SetTextFont(root, "m_go_RosterPanel/m_text_Roster", 20, true, 16, 1.12f);
            SetRectOffsets(root, "m_go_RosterPanel/m_text_Roster", new Vector2(12f, 8f), new Vector2(-12f, -8f));

            Resize(root, "m_go_ChatPanel", new Vector2(20f, 286f), new Vector2(520f, 222f));
            SetTextFont(root, "m_go_ChatPanel/m_text_Chat", 20, false, 16, 1.12f);
            SetRectOffsets(root, "m_go_ChatPanel/m_text_Chat", new Vector2(20f, 74f), new Vector2(-16f, -18f));
            Resize(root, "m_go_ChatPanel/m_input_Chat", new Vector2(14f, 12f), new Vector2(364f, 56f));
            PadInputField(root, "m_go_ChatPanel/m_input_Chat", 22);
            Resize(root, "m_go_ChatPanel/m_btn_ChatSend", new Vector2(-12f, 10f), new Vector2(124f, 58f));
            SetButtonFont(root, "m_go_ChatPanel/m_btn_ChatSend", 25, 20);

            Resize(root, "m_btn_Interact", new Vector2(0f, 146f), new Vector2(384f, 84f));
            SetButtonFont(root, "m_btn_Interact", 28, 20);
            Resize(root, "m_btn_QuickToy", new Vector2(0f, 64f), new Vector2(344f, 68f));
            SetButtonFont(root, "m_btn_QuickToy", 24, 19);
            Resize(root, "m_btn_RidePov", new Vector2(0f, 240f), new Vector2(360f, 74f));
            SetButtonFont(root, "m_btn_RidePov", 26, 20);
            Resize(root, "m_go_RaceBanner", new Vector2(0f, -16f), new Vector2(640f, 114f));
            Resize(root, "m_go_RaceBanner/m_text_RaceMain", new Vector2(0f, -10f), new Vector2(604f, 38f));
            SetTextFont(root, "m_go_RaceBanner/m_text_RaceMain", 25, true, 18);
            Resize(root, "m_go_RaceBanner/m_text_RaceSub", new Vector2(0f, -48f), new Vector2(604f, 28f));
            SetTextFont(root, "m_go_RaceBanner/m_text_RaceSub", 18, true, 13);
            Resize(root, "m_go_RaceBanner/m_go_RaceBar", new Vector2(0f, 12f), new Vector2(520f, 14f));

            Resize(root, "m_go_AerialBar", new Vector2(0f, 20f), new Vector2(760f, 126f));
            Resize(root, "m_go_AerialBar/m_go_AerialHelpBg", null, new Vector2(720f, 36f));
            Resize(root, "m_go_AerialBar/m_go_AerialHelpBg/m_text_AerialHelp", null, new Vector2(700f, 32f));
            SetTextFont(root, "m_go_AerialBar/m_go_AerialHelpBg/m_text_AerialHelp", 20, true, 16);
            Resize(root, "m_go_AerialBar/m_go_AerialDeck", null, new Vector2(760f, 80f));
            Resize(root, "m_go_AerialBar/m_go_AerialDeck/m_text_AerialAlt", new Vector2(18f, 0f), new Vector2(166f, 54f));
            SetTextFont(root, "m_go_AerialBar/m_go_AerialDeck/m_text_AerialAlt", 25, true, 19);
            Resize(root, "m_go_AerialBar/m_go_AerialDeck/m_btn_AerialOrbit", new Vector2(190f, 0f), new Vector2(172f, 60f));
            SetButtonFont(root, "m_go_AerialBar/m_go_AerialDeck/m_btn_AerialOrbit", 24, 19);
            Resize(root, "m_go_AerialBar/m_go_AerialDeck/m_btn_AerialPhoto", new Vector2(372f, 0f), new Vector2(148f, 60f));
            SetButtonFont(root, "m_go_AerialBar/m_go_AerialDeck/m_btn_AerialPhoto", 24, 19);
            Resize(root, "m_go_AerialBar/m_go_AerialDeck/m_btn_AerialExit", new Vector2(530f, 0f), new Vector2(212f, 60f));
            SetButtonFont(root, "m_go_AerialBar/m_go_AerialDeck/m_btn_AerialExit", 24, 19);

            Resize(root, "m_btn_AerialPhotoRestore", new Vector2(-20f, 20f), new Vector2(220f, 60f));
            SetButtonFont(root, "m_btn_AerialPhotoRestore", 24, 19);
        }

        static void ApplyTouchControls(Transform root)
        {
            const string safe = "m_rect_SafeArea";
            SetButtonFont(root, safe + "/m_go_Actions/m_btn_Jump", 36, 22, 1.05f, new Vector2(6f, 4f), new Vector2(-6f, -4f));
            SetButtonFont(root, safe + "/m_go_Actions/m_btn_Dash", 28, 18, 0.95f, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            SetButtonFont(root, safe + "/m_go_Actions/m_btn_Grab", 30, 24, 1.05f, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            SetButtonFont(root, safe + "/m_go_Actions/m_btn_Emote", 30, 24, 1.05f, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            SetButtonFont(root, safe + "/m_go_TopRight/m_btn_Chat", 30, 24, 1.05f, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            SetButtonFont(root, safe + "/m_go_TopRight/m_btn_Map", 30, 24, 1.05f, new Vector2(4f, 4f), new Vector2(-4f, -4f));

            for (int i = 1; i <= 4; i++)
            {
                string ep = safe + "/m_go_Actions/m_go_EmoteTray/m_btn_Emote" + i;
                Resize(root, ep + "/m_img_Icon", new Vector2(0f, 17f), new Vector2(40f, 40f));
                SetButtonFont(root, ep, 20, 16, 1.05f, new Vector2(8f, 16f), new Vector2(-8f, -56f));
            }
        }

        static void ApplyMinimap(Transform root)
        {
            Resize(root, "m_go_MiniPanel", new Vector2(18f, -120f), null);
            Transform miniPanel = root.Find("m_go_MiniPanel");
            Transform hintT = root.Find("m_go_MiniPanel/m_text_MiniHint");
            if (miniPanel != null && hintT != null && miniPanel.Find("m_img_MiniHintBg") == null)
            {
                var bgGo = new GameObject("m_img_MiniHintBg", typeof(RectTransform));
                bgGo.layer = miniPanel.gameObject.layer;
                var bgRt = (RectTransform)bgGo.transform;
                bgRt.SetParent(miniPanel, false);
                bgRt.SetSiblingIndex(hintT.GetSiblingIndex());
                bgRt.anchorMin = PartyUIBuilder.BR;
                bgRt.anchorMax = PartyUIBuilder.BR;
                bgRt.pivot = PartyUIBuilder.BR;
                bgRt.anchoredPosition = new Vector2(-8f, 6f);
                bgRt.sizeDelta = new Vector2(84f, 28f);
                var bgImg = bgGo.AddComponent<Image>();
                Sprite panelSprite = PartyHud.Catalog?.GetSprite("hud_pill") ?? PartyHud.Catalog?.GetSprite("panel");
                if (panelSprite != null)
                {
                    bgImg.sprite = panelSprite;
                    bgImg.type = Image.Type.Sliced;
                }
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;
            }
            Resize(root, "m_go_MiniPanel/m_img_MiniHintBg", new Vector2(-8f, 6f), new Vector2(96f, 30f));
            Resize(root, "m_go_MiniPanel/m_text_MiniHint", new Vector2(-8f, 6f), new Vector2(96f, 30f));
            SetTextFont(root, "m_go_MiniPanel/m_text_MiniHint", 18, true, 14);
            Text hintLbl = hintT != null ? hintT.GetComponent<Text>() : null;
            if (hintLbl != null)
                hintLbl.alignment = TextAnchor.MiddleCenter;

            const string card = "m_go_BigPanel/m_rect_Card";
            Resize(root, card, null, new Vector2(900f, 820f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 82f));
            Resize(root, card + "/m_text_Title", new Vector2(-32f, -16f), new Vector2(760f, 48f));
            SetTextFont(root, card + "/m_text_Title", 27, true, 20);
            Resize(root, card + "/m_btn_BigClose", new Vector2(-16f, -11f), new Vector2(58f, 58f));
            Resize(root, card + "/m_btn_BigClose/m_img_Icon", Vector2.zero, new Vector2(28f, 28f));

            const string bigMap = card + "/m_go_BigMap";
            Resize(root, bigMap, new Vector2(0f, 152f), null);
            for (int i = 0; i < 16; i++)
            {
                RectTransform lbl = FindRect(root, bigMap + "/BigLabel_" + i);
                if (lbl != null) lbl.gameObject.SetActive(false);
            }
            for (int i = 0; i < 10; i++)
            {
                RectTransform tagBg = FindRect(root, bigMap + "/MainTagBg_" + i);
                if (tagBg != null) tagBg.sizeDelta = new Vector2(114f, 28f);
                RectTransform mlbl = FindRect(root, bigMap + "/MainLabel_" + i);
                if (mlbl == null) continue;
                mlbl.sizeDelta = new Vector2(108f, 26f);
                SetTextFont(mlbl, 17, true, 14);
            }
            for (int i = 0; i < 7; i++)
            {
                int row = i < 4 ? 0 : 1;
                int col = i < 4 ? i : i - 4;
                float wx = row == 0 ? (col - 1.5f) * 204f : (col - 1.0f) * 204f;
                string wp = card + "/m_btn_Warp" + (i + 1);
                Resize(root, wp, new Vector2(wx, row == 0 ? 80f : 16f), new Vector2(192f, 54f));
                SetButtonFont(root, wp, 22, 18);
            }
        }

        static void ApplyWardrobe(Transform root)
        {
            Resize(root, "m_btn_TurnLeft", new Vector2(24f, 34f), new Vector2(148f, 64f));
            SetButtonFont(root, "m_btn_TurnLeft", 25, 20);
            Resize(root, "m_btn_TurnRight", new Vector2(182f, 34f), new Vector2(148f, 64f));
            SetButtonFont(root, "m_btn_TurnRight", 25, 20);
            Resize(root, "m_btn_PreviewEmote", new Vector2(340f, 34f), new Vector2(168f, 64f));
            SetButtonFont(root, "m_btn_PreviewEmote", 25, 20);

            Resize(root, "m_go_StageTipBg", new Vector2(24f, 108f), new Vector2(484f, 40f));
            Resize(root, "m_go_StageTipBg/m_text_StageTip", Vector2.zero, new Vector2(464f, 34f));
            SetTextFont(root, "m_go_StageTipBg/m_text_StageTip", 20, true, 16);

            const string card = "m_rect_Card";
            Resize(root, card, new Vector2(-18f, 0f), new Vector2(860f, 816f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 76f));
            Resize(root, card + "/m_text_Title", new Vector2(24f, -12f), new Vector2(620f, 52f));
            SetTextFont(root, card + "/m_text_Title", 36, true, 26);
            Resize(root, card + "/m_btn_Close", new Vector2(-16f, -10f), new Vector2(56f, 56f));
            Resize(root, card + "/m_btn_Close/m_img_Icon", Vector2.zero, new Vector2(26f, 26f));

            for (int i = 0; i < 7; i++)
            {
                string p = card + "/m_btn_Tab" + i;
                Resize(root, p, new Vector2(20f + i * 118f, -82f), new Vector2(114f, 56f));
                SetButtonFont(root, p, 23, 18);
            }
            for (int i = 0; i < 12; i++)
            {
                int col = i % 3, row = i / 3;
                string p = card + "/m_btn_Item" + i;
                Resize(root, p, new Vector2(20f + col * 274f, -142f - row * 66f), new Vector2(264f, 58f));
                SetButtonFont(root, p, 24, 19);
            }

            Resize(root, card + "/m_go_SubSection", new Vector2(20f, -412f), new Vector2(820f, 106f));
            Resize(root, card + "/m_go_SubSection/m_text_SubLabel", Vector2.zero, new Vector2(800f, 30f));
            SetTextFont(root, card + "/m_go_SubSection/m_text_SubLabel", 23, true, 18);
            for (int i = 0; i < 8; i++)
            {
                string p = card + "/m_go_SubSection/m_btn_SubColor" + i;
                Resize(root, p, new Vector2(8f + i * 98f, -34f), new Vector2(64f, 64f));
                Resize(root, p + "/m_img_Fill", Vector2.zero, new Vector2(52f, 52f));
            }

            Resize(root, card + "/m_go_Favorites", new Vector2(20f, -524f), new Vector2(820f, 170f));
            Resize(root, card + "/m_go_Favorites/m_text_FavLabel", Vector2.zero, new Vector2(812f, 30f));
            SetTextFont(root, card + "/m_go_Favorites/m_text_FavLabel", 21, true, 17);
            for (int i = 0; i < PartySettings.FavoriteSlotCount; i++)
            {
                string lp = card + "/m_go_Favorites/m_btn_FavLoad" + i;
                Resize(root, lp, new Vector2(i * 206f, -32f), new Vector2(196f, 76f));
                SetButtonFont(root, lp, 20, 15, 1.02f, new Vector2(6f, 6f), new Vector2(-6f, -4f));

                string sp = card + "/m_go_Favorites/m_btn_FavSave" + i;
                Resize(root, sp, new Vector2(i * 206f, -114f), new Vector2(196f, 52f));
                SetButtonFont(root, sp, 22, 18);
            }

            Resize(root, card + "/m_btn_Random", new Vector2(20f, 18f), new Vector2(172f, 66f));
            SetButtonFont(root, card + "/m_btn_Random", 25, 20);
            Resize(root, card + "/m_btn_Reset", new Vector2(202f, 18f), new Vector2(166f, 66f));
            SetButtonFont(root, card + "/m_btn_Reset", 25, 20);
            Resize(root, card + "/m_btn_Cancel", new Vector2(-258f, 18f), new Vector2(152f, 66f));
            SetButtonFont(root, card + "/m_btn_Cancel", 26, 20);
            Resize(root, card + "/m_btn_Save", new Vector2(-20f, 18f), new Vector2(226f, 66f));
            SetButtonFont(root, card + "/m_btn_Save", 27, 21);
        }

        static void ApplyPet(Transform root)
        {
            Resize(root, "m_btn_ActPet", new Vector2(24f, 26f), new Vector2(156f, 62f));
            SetButtonFont(root, "m_btn_ActPet", 25, 20);
            Resize(root, "m_btn_ActFeed", new Vector2(190f, 26f), new Vector2(156f, 62f));
            SetButtonFont(root, "m_btn_ActFeed", 25, 20);
            Resize(root, "m_btn_ActSpin", new Vector2(356f, 26f), new Vector2(156f, 62f));
            SetButtonFont(root, "m_btn_ActSpin", 25, 20);

            Resize(root, "m_btn_TurnLeft", new Vector2(24f, 98f), new Vector2(166f, 60f));
            SetButtonFont(root, "m_btn_TurnLeft", 24, 19);
            Resize(root, "m_btn_TurnRight", new Vector2(202f, 98f), new Vector2(166f, 60f));
            SetButtonFont(root, "m_btn_TurnRight", 24, 19);

            Resize(root, "m_go_StageTipBg", new Vector2(24f, 168f), new Vector2(488f, 40f));
            Resize(root, "m_go_StageTipBg/m_text_StageTip", Vector2.zero, new Vector2(468f, 34f));
            SetTextFont(root, "m_go_StageTipBg/m_text_StageTip", 20, true, 16);

            const string card = "m_rect_Card";
            Resize(root, card, new Vector2(-18f, 0f), new Vector2(840f, 790f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 76f));
            Resize(root, card + "/m_text_Title", new Vector2(24f, -12f), new Vector2(620f, 52f));
            SetTextFont(root, card + "/m_text_Title", 36, true, 26);
            Resize(root, card + "/m_btn_Close", new Vector2(-16f, -10f), new Vector2(56f, 56f));
            Resize(root, card + "/m_btn_Close/m_img_Icon", Vector2.zero, new Vector2(26f, 26f));

            Resize(root, card + "/m_text_PetListLabel", new Vector2(24f, -82f), new Vector2(780f, 34f));
            SetTextFont(root, card + "/m_text_PetListLabel", 24, true, 18);
            for (int i = 1; i < PartyPet.KindCount; i++)
            {
                int idx = i - 1;
                int col = idx % 4, row = idx / 4;
                string p = card + "/m_btn_Pet" + i;
                Resize(root, p, new Vector2(24f + col * 198f, -120f - row * 74f), new Vector2(190f, 66f));
                SetButtonFont(root, p, 24, 20);
            }
            Resize(root, card + "/m_btn_Pet0", new Vector2(24f, -270f), new Vector2(784f, 60f));
            SetButtonFont(root, card + "/m_btn_Pet0", 24, 19);

            Resize(root, card + "/m_text_NameLabel", new Vector2(24f, -342f), new Vector2(780f, 34f));
            SetTextFont(root, card + "/m_text_NameLabel", 24, true, 18);
            Resize(root, card + "/m_input_PetName", new Vector2(24f, -380f), new Vector2(536f, 64f));
            PadInputField(root, card + "/m_input_PetName", 25);
            Resize(root, card + "/m_btn_RandomName", new Vector2(574f, -380f), new Vector2(234f, 64f));
            SetButtonFont(root, card + "/m_btn_RandomName", 25, 20);

            Resize(root, card + "/m_text_CollarLabel", new Vector2(24f, -464f), new Vector2(780f, 34f));
            SetTextFont(root, card + "/m_text_CollarLabel", 24, true, 18);
            for (int i = 0; i < PartyPet.ColorCount; i++)
            {
                string p = card + "/m_btn_Collar" + i;
                Resize(root, p, new Vector2(30f + i * 96f, -504f), new Vector2(68f, 68f));
                Resize(root, p + "/m_img_Fill", Vector2.zero, new Vector2(54f, 54f));
            }

            Resize(root, card + "/m_btn_Cancel", new Vector2(-276f, 24f), new Vector2(176f, 68f));
            SetButtonFont(root, card + "/m_btn_Cancel", 27, 21);
            Resize(root, card + "/m_btn_Save", new Vector2(-24f, 24f), new Vector2(240f, 68f));
            SetButtonFont(root, card + "/m_btn_Save", 27, 21);
        }

        static void ApplyShop(Transform root)
        {
            const string card = "m_rect_Card";
            Resize(root, card, null, new Vector2(1240f, 796f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 76f));
            Resize(root, card + "/m_text_Title", new Vector2(24f, -12f), new Vector2(740f, 52f));
            SetTextFont(root, card + "/m_text_Title", 34, true, 24);

            Resize(root, card + "/m_go_CoinPill", new Vector2(-88f, -11f), new Vector2(260f, 54f));
            Resize(root, card + "/m_go_CoinPill/m_img_CoinIco", new Vector2(14f, -10f), new Vector2(34f, 34f));
            Resize(root, card + "/m_go_CoinPill/m_text_Coins", new Vector2(50f, -5f), new Vector2(200f, 44f));
            SetTextFont(root, card + "/m_go_CoinPill/m_text_Coins", 25, true, 19);
            PartyUIBuilder.ApplyUnifiedTextShadow(root.Find(card + "/m_go_CoinPill/m_text_Coins")?.GetComponent<Text>());

            Resize(root, card + "/m_btn_Close", new Vector2(-16f, -10f), new Vector2(56f, 56f));
            Resize(root, card + "/m_btn_Close/m_img_Icon", Vector2.zero, new Vector2(26f, 26f));

            for (int i = 0; i < 3; i++)
            {
                string p = card + "/m_btn_Mode" + i;
                Resize(root, p, new Vector2(24f + i * 232f, -82f), new Vector2(220f, 54f));
                SetButtonFont(root, p, 25, 20);
            }
            Resize(root, card + "/m_text_ModeTip", new Vector2(730f, -82f), new Vector2(486f, 52f));
            SetTextFont(root, card + "/m_text_ModeTip", 20, true, 16);

            Resize(root, card + "/m_go_CatRow", new Vector2(24f, -142f), new Vector2(800f, 54f));
            for (int i = 0; i < 5; i++)
            {
                string p = card + "/m_go_CatRow/m_btn_Cat" + i;
                Resize(root, p, new Vector2(i * 156f, 0f), new Vector2(148f, 52f));
                SetButtonFont(root, p, 23, 19);
            }
            Resize(root, card + "/m_btn_SellTreasures", new Vector2(-24f, -142f), new Vector2(280f, 54f));
            SetButtonFont(root, card + "/m_btn_SellTreasures", 23, 19);
            SetTextFont(root, card + "/m_text_Empty", 26, true, 20);

            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                string slot = card + "/m_go_Slot" + i;
                Resize(root, slot, new Vector2(24f + col * 602f, -204f - row * 124f), new Vector2(586f, 116f));
                Resize(root, slot + "/m_img_Badge", new Vector2(12f, -20f), new Vector2(76f, 76f));
                Resize(root, slot + "/m_img_Badge/m_img_ItemIcon", Vector2.zero, new Vector2(60f, 60f));
                SetTextFont(root, slot + "/m_img_Badge/m_text_Tag", 28, true, 20);
                Resize(root, slot + "/m_text_ItemName", new Vector2(98f, -10f), new Vector2(282f, 34f));
                SetTextFont(root, slot + "/m_text_ItemName", 24, true, 19);
                Resize(root, slot + "/m_text_Owned", new Vector2(-14f, -10f), new Vector2(172f, 30f));
                SetTextFont(root, slot + "/m_text_Owned", 20, true, 16);
                Resize(root, slot + "/m_text_ItemDesc", new Vector2(98f, -46f), new Vector2(282f, 58f));
                SetTextFont(root, slot + "/m_text_ItemDesc", 20, true, 16, 1.08f);
                Resize(root, slot + "/m_btn_Action", new Vector2(-12f, 12f), new Vector2(186f, 56f));
                SetButtonFont(root, slot + "/m_btn_Action", 23, 19);
            }

            Resize(root, card + "/m_btn_PrevPage", new Vector2(24f, 16f), new Vector2(186f, 54f));
            SetButtonFont(root, card + "/m_btn_PrevPage", 24, 19);
            Resize(root, card + "/m_text_Page", new Vector2(0f, 18f), new Vector2(320f, 46f));
            SetTextFont(root, card + "/m_text_Page", 23, true, 18);
            Resize(root, card + "/m_btn_NextPage", new Vector2(-24f, 16f), new Vector2(186f, 54f));
            SetButtonFont(root, card + "/m_btn_NextPage", 24, 19);
        }

        static void ApplyHome(Transform root)
        {
            const string top = "m_go_TopBar";
            Resize(root, top, new Vector2(0f, -8f), new Vector2(1380f, 74f));
            Resize(root, top + "/m_text_HomeTitle", new Vector2(16f, -12f), new Vector2(336f, 50f));
            SetTextFont(root, top + "/m_text_HomeTitle", 25, true, 18);
            Resize(root, top + "/m_go_CoinsPill", new Vector2(360f, -11f), new Vector2(168f, 52f));
            SetTextFont(root, top + "/m_go_CoinsPill/m_text_HomeCoins", 22, true, 17);
            PartyUIBuilder.ApplyUnifiedTextShadow(root.Find(top + "/m_go_CoinsPill/m_text_HomeCoins")?.GetComponent<Text>());
            Resize(root, top + "/m_btn_OrbitLeft", new Vector2(538f, -10f), new Vector2(96f, 54f));
            SetButtonFont(root, top + "/m_btn_OrbitLeft", 23, 19);
            Resize(root, top + "/m_btn_OrbitRight", new Vector2(642f, -10f), new Vector2(96f, 54f));
            SetButtonFont(root, top + "/m_btn_OrbitRight", 23, 19);
            Resize(root, top + "/m_btn_GoHome", new Vector2(-338f, -10f), new Vector2(156f, 54f));
            SetButtonFont(root, top + "/m_btn_GoHome", 23, 19);
            Resize(root, top + "/m_btn_Photo", new Vector2(-176f, -10f), new Vector2(152f, 54f));
            SetButtonFont(root, top + "/m_btn_Photo", 23, 19);
            Resize(root, top + "/m_btn_HomeClose", new Vector2(-16f, -10f), new Vector2(152f, 54f));
            SetButtonFont(root, top + "/m_btn_HomeClose", 23, 19);

            const string sel = "m_go_SelectBar";
            Resize(root, sel, new Vector2(0f, 286f), new Vector2(800f, 68f));
            Resize(root, sel + "/m_text_SelName", new Vector2(16f, -9f), new Vector2(246f, 50f));
            SetTextFont(root, sel + "/m_text_SelName", 23, true, 18);
            Resize(root, sel + "/m_btn_SelRotate", new Vector2(272f, -7f), new Vector2(166f, 54f));
            SetButtonText(root, sel + "/m_btn_SelRotate", "旋转");
            SetButtonFont(root, sel + "/m_btn_SelRotate", 24, 19);
            Resize(root, sel + "/m_btn_SelMove", new Vector2(446f, -7f), new Vector2(168f, 54f));
            SetButtonFont(root, sel + "/m_btn_SelMove", 24, 19);
            Resize(root, sel + "/m_btn_SelDelete", new Vector2(622f, -7f), new Vector2(162f, 54f));
            SetButtonFont(root, sel + "/m_btn_SelDelete", 24, 19);

            const string dock = "m_go_Dock";
            Resize(root, dock, new Vector2(0f, 6f), new Vector2(1400f, 274f));
            for (int i = 0; i < 6; i++)
            {
                string p = dock + "/m_btn_Tab" + i;
                Resize(root, p, new Vector2(16f + i * 114f, -10f), new Vector2(108f, 54f));
                SetButtonFont(root, p, 22, 18);
            }
            Transform dockTip = root.Find(dock + "/m_text_DockTip");
            if (dockTip != null) dockTip.gameObject.SetActive(false);

            Resize(root, dock + "/m_btn_SelectMode", new Vector2(-506f, -10f), new Vector2(150f, 54f));
            SetButtonFont(root, dock + "/m_btn_SelectMode", 22, 18);
            Resize(root, dock + "/m_btn_Rotate", new Vector2(-340f, -10f), new Vector2(156f, 54f));
            SetButtonFont(root, dock + "/m_btn_Rotate", 22, 18);
            Resize(root, dock + "/m_btn_ResetDefault", new Vector2(-176f, -10f), new Vector2(156f, 54f));
            SetButtonFont(root, dock + "/m_btn_ResetDefault", 22, 18);
            Resize(root, dock + "/m_btn_ClearAll", new Vector2(-16f, -10f), new Vector2(152f, 54f));
            SetButtonFont(root, dock + "/m_btn_ClearAll", 22, 18);

            const string itemRow = dock + "/m_go_ItemRow";
            Resize(root, itemRow, new Vector2(0f, 8f), new Vector2(1368f, 198f));
            Resize(root, itemRow + "/m_btn_PrevPage", new Vector2(0f, -44f), new Vector2(54f, 108f));
            SetButtonFont(root, itemRow + "/m_btn_PrevPage", 34, 24);
            Resize(root, itemRow + "/m_btn_NextPage", new Vector2(0f, -44f), new Vector2(54f, 108f));
            SetButtonFont(root, itemRow + "/m_btn_NextPage", 34, 24);

            for (int i = 0; i < 7; i++)
            {
                string cp = itemRow + "/m_btn_Card" + i;
                Resize(root, cp, new Vector2(60f + i * 178f, -6f), new Vector2(172f, 186f));
                Resize(root, cp + "/m_img_ZonePill", new Vector2(8f, -8f), new Vector2(74f, 32f));
                SetTextFont(root, cp + "/m_img_ZonePill/m_text_Zone", 17, true, 13);
                SetRectOffsets(root, cp + "/m_img_ZonePill/m_text_Zone", new Vector2(6f, 2f), new Vector2(-6f, -2f));
                SetTextOverflowTruncate(root, cp + "/m_img_ZonePill/m_text_Zone");
                Resize(root, cp + "/m_text_Copy", new Vector2(-8f, -8f), new Vector2(82f, 28f));
                SetTextFont(root, cp + "/m_text_Copy", 19, true, 14);
                SetTextOverflowTruncate(root, cp + "/m_text_Copy");
                Resize(root, cp + "/m_img_ItemIcon", new Vector2(0f, 21f), new Vector2(42f, 42f));
                Resize(root, cp + "/m_text_ItemName", new Vector2(0f, -18f), new Vector2(160f, 32f));
                SetTextFont(root, cp + "/m_text_ItemName", 20, true, 15);
                SetTextOverflowTruncate(root, cp + "/m_text_ItemName");
                Resize(root, cp + "/m_img_StatusBar", new Vector2(0f, 8f), new Vector2(158f, 46f));
                SetTextFont(root, cp + "/m_img_StatusBar/m_text_Price", 19, true, 15);
                SetRectOffsets(root, cp + "/m_img_StatusBar/m_text_Price", new Vector2(6f, 6f), new Vector2(-6f, -3f));
                SetTextOverflowTruncate(root, cp + "/m_img_StatusBar/m_text_Price");
                PartyUIBuilder.ApplyUnifiedTextShadow(root.Find(cp + "/m_img_StatusBar/m_text_Price")?.GetComponent<Text>());
            }

            const string styleRow = dock + "/m_go_StyleRow";
            Resize(root, styleRow, new Vector2(0f, 8f), new Vector2(1368f, 198f));
            for (int i = 0; i < PartyHomeCatalog.StyleCount; i++)
            {
                string sp = styleRow + "/m_btn_Style" + i;
                Resize(root, sp, new Vector2(24f + i * 332f, -8f), new Vector2(320f, 178f));
                Resize(root, sp + "/m_img_SwatchWall", new Vector2(22f, -16f), new Vector2(80f, 30f));
                Resize(root, sp + "/m_img_SwatchRoof", new Vector2(118f, -16f), new Vector2(80f, 30f));
                Resize(root, sp + "/m_img_SwatchFloor", new Vector2(214f, -16f), new Vector2(80f, 30f));
                Resize(root, sp + "/m_text_StyleName", new Vector2(18f, -62f), new Vector2(284f, 44f));
                SetTextFont(root, sp + "/m_text_StyleName", 25, true, 20);
                Resize(root, sp + "/m_text_StyleTag", new Vector2(0f, 14f), new Vector2(264f, 36f));
                SetTextFont(root, sp + "/m_text_StyleTag", 20, true, 16);
            }
        }

        static void ApplyPhoto(Transform root)
        {
            const string dock = "m_go_Dock";
            Resize(root, dock, new Vector2(0f, 8f), new Vector2(1368f, 152f));
            for (int i = 0; i < PhotoUI.PoseNames.Length; i++)
            {
                string p = dock + "/m_btn_Pose" + i;
                Resize(root, p, new Vector2((i - 2.5f) * 218f, -10f), new Vector2(210f, 60f));
                SetButtonFont(root, p, 24, 19);
            }
            for (int i = 0; i < PhotoUI.FrameNames.Length; i++)
            {
                string p = dock + "/m_btn_Frame" + i;
                Resize(root, p, new Vector2(-548f + i * 156f, 12f), new Vector2(148f, 60f));
                SetButtonFont(root, p, 23, 18);
            }
            Resize(root, dock + "/m_btn_PetToggle", new Vector2(112f, 12f), new Vector2(232f, 60f));
            SetButtonFont(root, dock + "/m_btn_PetToggle", 23, 18);
            Resize(root, dock + "/m_btn_Shutter", new Vector2(354f, 12f), new Vector2(220f, 62f));
            SetButtonFont(root, dock + "/m_btn_Shutter", 26, 20);
            Resize(root, dock + "/m_btn_Close", new Vector2(548f, 12f), new Vector2(148f, 62f));
            SetButtonFont(root, dock + "/m_btn_Close", 26, 20);

            Resize(root, "m_go_FrameOverlay/m_text_PolaroidCaption", new Vector2(0f, 164f), new Vector2(1200f, 34f));
            SetTextFont(root, "m_go_FrameOverlay/m_text_PolaroidCaption", 23, true, 17);
        }

        static void ApplyArcade(Transform root)
        {
            const string card = "m_rect_Card";
            Resize(root, card, null, new Vector2(1120f, 740f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 74f));
            Resize(root, card + "/m_text_Title", new Vector2(28f, -12f), new Vector2(720f, 50f));
            SetTextFont(root, card + "/m_text_Title", 34, true, 24);
            Resize(root, card + "/m_btn_Close", new Vector2(-16f, -9f), new Vector2(56f, 56f));
            Resize(root, card + "/m_btn_Close/m_img_Icon", Vector2.zero, new Vector2(26f, 26f));

            Resize(root, card + "/m_text_Score", new Vector2(32f, -80f), new Vector2(230f, 38f));
            SetTextFont(root, card + "/m_text_Score", 26, true, 20);
            Resize(root, card + "/m_text_Combo", new Vector2(272f, -80f), new Vector2(210f, 38f));
            SetTextFont(root, card + "/m_text_Combo", 26, true, 20);
            Resize(root, card + "/m_text_Timer", new Vector2(492f, -80f), new Vector2(260f, 38f));
            SetTextFont(root, card + "/m_text_Timer", 26, true, 20);
            Resize(root, card + "/m_text_Best", new Vector2(-32f, -80f), new Vector2(280f, 38f));
            SetTextFont(root, card + "/m_text_Best", 26, true, 20);

            Resize(root, card + "/m_text_Feedback", new Vector2(0f, -124f), new Vector2(1040f, 40f));
            SetTextFont(root, card + "/m_text_Feedback", 22, true, 17);

            for (int i = 0; i < 9; i++)
            {
                int col = i % 3, row = i / 3;
                string hp = card + "/m_btn_Hole" + i;
                Resize(root, hp, new Vector2(40f + col * 348f, -172f - row * 152f), new Vector2(332f, 142f));
                Resize(root, hp + "/m_img_Burrow", new Vector2(0f, 42f), new Vector2(176f, 16f));
                Resize(root, hp + "/m_img_Mole", new Vector2(0f, -8f), new Vector2(194f, 68f));
                Resize(root, hp + "/m_img_Mole/m_img_MolePortrait", new Vector2(12f, -7f), new Vector2(54f, 54f));
                Resize(root, hp + "/m_img_Mole/m_text_MoleIcon", new Vector2(-10f, -7f), new Vector2(114f, 54f));
                SetTextFont(root, hp + "/m_img_Mole/m_text_MoleIcon", 25, true, 19);
                Resize(root, hp + "/m_text_MoleName", new Vector2(0f, 6f), new Vector2(296f, 30f));
                SetTextFont(root, hp + "/m_text_MoleName", 20, true, 16);
                Resize(root, hp + "/m_text_PopDelta", new Vector2(-10f, -6f), new Vector2(76f, 32f));
                SetTextFont(root, hp + "/m_text_PopDelta", 22, true, 17);
            }

            Resize(root, card + "/m_text_Rule", new Vector2(32f, 20f), new Vector2(760f, 48f));
            SetTextFont(root, card + "/m_text_Rule", 21, true, 17);
            Resize(root, card + "/m_btn_Start", new Vector2(-32f, 16f), new Vector2(248f, 62f));
            SetButtonFont(root, card + "/m_btn_Start", 25, 20);
        }

        static void ApplyMailbox(Transform root)
        {
            const string card = "m_rect_Card";
            Resize(root, card, null, new Vector2(1160f, 740f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 74f));
            Resize(root, card + "/m_text_Title", new Vector2(28f, -12f), new Vector2(720f, 50f));
            SetTextFont(root, card + "/m_text_Title", 34, true, 24);

            Resize(root, card + "/m_go_CoinPill", new Vector2(-88f, -10f), new Vector2(260f, 54f));
            Resize(root, card + "/m_go_CoinPill/m_img_CoinIco", new Vector2(14f, -10f), new Vector2(34f, 34f));
            Resize(root, card + "/m_go_CoinPill/m_text_Coins", new Vector2(50f, -5f), new Vector2(200f, 44f));
            SetTextFont(root, card + "/m_go_CoinPill/m_text_Coins", 25, true, 19);

            Resize(root, card + "/m_btn_Close", new Vector2(-16f, -9f), new Vector2(56f, 56f));
            Resize(root, card + "/m_btn_Close/m_img_Icon", Vector2.zero, new Vector2(26f, 26f));

            Resize(root, card + "/m_text_Summary", new Vector2(28f, -80f), new Vector2(1100f, 38f));
            SetTextFont(root, card + "/m_text_Summary", 24, true, 18);

            for (int i = 0; i < 6; i++)
            {
                int col = i % 2, row = i / 2;
                string qp = card + "/m_go_Quest" + i;
                Resize(root, qp, new Vector2(24f + col * 568f, -122f - row * 172f), new Vector2(544f, 160f));
                Resize(root, qp + "/m_img_DoneDot", new Vector2(14f, -16f), new Vector2(22f, 22f));
                Resize(root, qp + "/m_text_Title", new Vector2(42f, -10f), new Vector2(320f, 34f));
                SetTextFont(root, qp + "/m_text_Title", 24, true, 19);
                Resize(root, qp + "/m_text_Prog", new Vector2(-14f, -10f), new Vector2(140f, 32f));
                SetTextFont(root, qp + "/m_text_Prog", 22, true, 17);
                Resize(root, qp + "/m_text_Desc", new Vector2(18f, -48f), new Vector2(506f, 46f));
                SetTextFont(root, qp + "/m_text_Desc", 19, true, 15, 1.08f);
                Resize(root, qp + "/m_img_RewardChest", new Vector2(16f, 20f), new Vector2(30f, 30f));
                Resize(root, qp + "/m_text_Reward", new Vector2(52f, 18f), new Vector2(240f, 36f));
                SetTextFont(root, qp + "/m_text_Reward", 20, true, 16);
                Resize(root, qp + "/m_btn_Claim", new Vector2(-14f, 12f), new Vector2(192f, 56f));
                SetButtonFont(root, qp + "/m_btn_Claim", 23, 19);
            }

            Resize(root, card + "/m_text_FootTip", new Vector2(28f, 20f), new Vector2(760f, 42f));
            SetTextFont(root, card + "/m_text_FootTip", 20, true, 16);
            Resize(root, card + "/m_btn_ResetRound", new Vector2(-28f, 16f), new Vector2(276f, 58f));
            SetButtonFont(root, card + "/m_btn_ResetRound", 24, 19);
        }

        static void ApplySettings(Transform root)
        {
            Transform card = root.Find("m_rect_Card");
            if (card == null) return;
            var cardRect = (RectTransform)card;
            cardRect.sizeDelta = new Vector2(920f, 796f);

            Resize(root, "m_rect_Card/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 84f));
            Resize(root, "m_rect_Card/m_text_Title", new Vector2(0f, -16f), new Vector2(760f, 54f));
            SetTextFont(root, "m_rect_Card/m_text_Title", 40, true, 28);
            Resize(root, "m_rect_Card/m_btn_Close", new Vector2(-18f, -13f), new Vector2(58f, 58f));
            Resize(root, "m_rect_Card/m_btn_Close/m_img_Icon", Vector2.zero, new Vector2(28f, 28f));

            for (int i = 0; i < card.childCount; i++)
            {
                Transform child = card.GetChild(i);
                if (child.name == "m_text_RowLabel")
                {
                    var rt = (RectTransform)child;
                    rt.anchoredPosition = new Vector2(96f, rt.anchoredPosition.y);
                    rt.sizeDelta = new Vector2(256f, 48f);
                    SetTextFont(child, 27, true, 21);
                }
            }

            string[] sliders = { "m_slider_Music", "m_slider_Sfx", "m_slider_Sensitivity" };
            foreach (string s in sliders)
            {
                RectTransform srt = FindRect(root, "m_rect_Card/" + s);
                if (srt == null) continue;
                srt.anchoredPosition = new Vector2(360f, srt.anchoredPosition.y);
                srt.sizeDelta = new Vector2(476f, 44f);
                Resize(srt, "HandleArea/Handle", null, new Vector2(36f, 0f));
                Resize(srt, "HandleArea/Handle/Halo", null, new Vector2(36f, 36f));
                Resize(srt, "HandleArea/Handle/Dot", null, new Vector2(22f, 22f));
            }

            string[] leftToggles = { "m_toggle_Invert", "m_toggle_Mute" };
            foreach (string t in leftToggles)
            {
                RectTransform rt = FindRect(root, "m_rect_Card/" + t);
                if (rt == null) continue;
                rt.anchoredPosition = new Vector2(360f, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(124f, 60f);
                SetButtonFont(rt, 25, 20);
            }

            string[] midLabels = { "m_text_ShakeLabel", "m_text_FullscreenLabel" };
            foreach (string ml in midLabels)
            {
                RectTransform rt = FindRect(root, "m_rect_Card/" + ml);
                if (rt == null) continue;
                rt.anchoredPosition = new Vector2(516f, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(160f, 48f);
                SetTextFont(rt, 27, true, 21);
            }

            string[] rightToggles = { "m_toggle_Shake", "m_toggle_Fullscreen" };
            foreach (string t in rightToggles)
            {
                RectTransform rt = FindRect(root, "m_rect_Card/" + t);
                if (rt == null) continue;
                rt.anchoredPosition = new Vector2(690f, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(124f, 60f);
                SetButtonFont(rt, 25, 20);
            }

            for (int i = 0; i < 3; i++)
            {
                RectTransform qrt = FindRect(root, "m_rect_Card/m_btn_Quality" + i);
                if (qrt == null) continue;
                qrt.anchoredPosition = new Vector2(360f + i * 152f, qrt.anchoredPosition.y);
                qrt.sizeDelta = new Vector2(144f, 60f);
                SetButtonFont(qrt, 25, 20);
            }

            RectTransform res = FindRect(root, "m_rect_Card/m_btn_Resolution");
            if (res != null)
            {
                res.anchoredPosition = new Vector2(360f, res.anchoredPosition.y);
                res.sizeDelta = new Vector2(296f, 60f);
                SetButtonFont(res, 25, 20);
            }

            Resize(root, "m_rect_Card/m_go_KeyHelp", new Vector2(44f, -568f), new Vector2(832f, 166f));
            SetText(root, "m_rect_Card/m_go_KeyHelp/m_text_KeyHelp",
                "触屏操作说明\n左半屏拖动移动（外拉加速跑）　右半屏滑动转视角　双指捏合缩放\n右下按钮：跳 / 二段跳 · 冲刺撞击 · 抓举投掷 · 表情动作\n左上小地图旁：装扮 · 商场 · 萌宠 · 家园 · 拍照 · 航拍");
            SetTextFont(root, "m_rect_Card/m_go_KeyHelp/m_text_KeyHelp", 22, true, 18, 1.28f);
        }

        static void ApplyMenu(Transform root)
        {
            const string card = "m_rect_Card";
            Resize(root, card, null, new Vector2(560f, 636f));
            Resize(root, card + "/m_img_HeaderBg", Vector2.zero, new Vector2(0f, 84f));
            Resize(root, card + "/m_text_Title", new Vector2(0f, -16f), new Vector2(480f, 54f));
            SetTextFont(root, card + "/m_text_Title", 40, true, 28);
            Resize(root, card + "/m_text_LanInfo", new Vector2(0f, -92f), new Vector2(500f, 40f));
            SetTextFont(root, card + "/m_text_LanInfo", 23, true, 16);

            string[] btns = { "m_btn_Resume", "m_btn_Wardrobe", "m_btn_Settings", "m_btn_Quit" };
            for (int i = 0; i < btns.Length; i++)
            {
                string p = card + "/" + btns[i];
                Resize(root, p, new Vector2(0f, -138f - i * 96f), new Vector2(400f, 82f));
                SetButtonFont(root, p, 32, 24);
            }
            Resize(root, card + "/m_text_Note", new Vector2(0f, 20f), new Vector2(490f, 34f));
            SetTextFont(root, card + "/m_text_Note", 21, true, 16);
        }

        static void ApplyOverlay(Transform root)
        {
            const string card = "m_rect_Card";
            Resize(root, card, null, new Vector2(740f, 280f));
            SetRectOffsets(root, card + "/m_text_Overlay", new Vector2(28f, 98f), new Vector2(-28f, -20f));
            SetTextFont(root, card + "/m_text_Overlay", 30, true, 20);
            Resize(root, card + "/m_btn_BackLogin", new Vector2(0f, 22f), new Vector2(280f, 68f));
            SetButtonFont(root, card + "/m_btn_BackLogin", 28, 22);
        }

        static void BoostResidualFonts(Transform root)
        {
            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Text[] texts = buttons[i].GetComponentsInChildren<Text>(true);
                for (int j = 0; j < texts.Length; j++)
                {
                    Text t = texts[j];
                    if (t == null) continue;
                    t.fontStyle = FontStyle.Normal;
                    int next = t.fontSize < 22 ? Mathf.Clamp(Mathf.RoundToInt(t.fontSize * 1.35f), 22, 34) : t.fontSize;
                    bool multiLine = t.text != null && t.text.IndexOf('\n') >= 0;
                    int minFloor = multiLine ? 18 : 19;
                    t.verticalOverflow = VerticalWrapMode.Truncate;
                    if (!t.resizeTextForBestFit || t.fontSize < 22)
                    {
                        t.fontSize = next;
                        t.resizeTextForBestFit = true;
                        t.resizeTextMaxSize = next;
                        t.resizeTextMinSize = Mathf.Clamp(t.resizeTextMinSize > 0 ? t.resizeTextMinSize : next - 5, minFloor, next);
                    }
                    else
                    {
                        t.resizeTextMaxSize = Mathf.Max(t.resizeTextMaxSize, t.fontSize);
                        t.resizeTextMinSize = Mathf.Clamp(t.resizeTextMinSize, 15, t.resizeTextMaxSize);
                    }
                    PartyUIBuilder.ApplyUnifiedTextShadow(t);
                }
            }
        }

        static void PadInputField(Transform root, string inputPath, int fontSize)
        {
            SetTextFont(root, inputPath + "/m_text_Text", fontSize, false);
            SetTextFont(root, inputPath + "/m_text_Placeholder", fontSize, false);
            SetRectOffsets(root, inputPath + "/m_text_Text", new Vector2(26f, 8f), new Vector2(-18f, -6f));
            SetRectOffsets(root, inputPath + "/m_text_Placeholder", new Vector2(26f, 8f), new Vector2(-18f, -6f));
            Text ph = root.Find(inputPath + "/m_text_Placeholder")?.GetComponent<Text>();
            if (ph != null) ph.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        static RectTransform FindRect(Transform root, string path)
        {
            Transform t = string.IsNullOrEmpty(path) ? root : root.Find(path);
            return t as RectTransform;
        }

        static void Resize(Transform root, string path, Vector2? pos, Vector2? size)
        {
            RectTransform rt = FindRect(root, path);
            if (rt == null) return;
            if (pos.HasValue) rt.anchoredPosition = pos.Value;
            if (size.HasValue) rt.sizeDelta = size.Value;
        }

        static void SetButtonText(Transform root, string buttonPath, string text)
        {
            Text label = root.Find(buttonPath + "/m_text_Label")?.GetComponent<Text>();
            if (label != null) label.text = text;
        }

        static void SetText(Transform root, string path, string text)
        {
            Text label = root.Find(path)?.GetComponent<Text>();
            if (label != null) label.text = text;
        }

        static void SetTextOverflowTruncate(Transform root, string path)
        {
            Text label = root.Find(path)?.GetComponent<Text>();
            if (label != null) label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static void SetButtonFont(Transform root, string buttonPath, int fontSize, int minSize, float lineSpacing = 1.08f, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            Transform btn = root.Find(buttonPath);
            if (btn != null) SetButtonFont(btn, fontSize, minSize, lineSpacing, offsetMin, offsetMax);
        }

        static void SetButtonFont(Transform buttonTransform, int fontSize, int minSize, float lineSpacing = 1.08f, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            if (buttonTransform == null) return;
            Transform labelT = buttonTransform.Find("m_text_Label");
            Text label = labelT != null ? labelT.GetComponent<Text>() : buttonTransform.GetComponentInChildren<Text>(true);
            if (label == null) return;
            label.fontSize = fontSize;
            label.lineSpacing = lineSpacing;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = fontSize;
            label.resizeTextMinSize = Mathf.Clamp(minSize, 12, fontSize);
            if (labelT == label.transform)
            {
                label.rectTransform.offsetMin = offsetMin ?? new Vector2(6f, 7f);
                label.rectTransform.offsetMax = offsetMax ?? new Vector2(-6f, -3f);
            }
            PartyUIBuilder.ApplyUnifiedTextShadow(label);
        }

        static void SetTextFont(Transform root, string path, int fontSize, bool bestFit, int minSize = 14, float lineSpacing = -1f)
        {
            Transform t = root.Find(path);
            if (t != null) SetTextFont(t, fontSize, bestFit, minSize, lineSpacing);
        }

        static void SetTextFont(Transform target, int fontSize, bool bestFit, int minSize = 14, float lineSpacing = -1f)
        {
            Text label = target != null ? target.GetComponent<Text>() : null;
            if (label == null) return;
            label.fontStyle = FontStyle.Normal;
            label.fontSize = fontSize;
            if (lineSpacing > 0f) label.lineSpacing = lineSpacing;
            label.resizeTextForBestFit = bestFit;
            if (bestFit)
            {
                label.resizeTextMaxSize = fontSize;
                label.resizeTextMinSize = Mathf.Clamp(minSize, 12, fontSize);
            }
        }

        static void SetRectOffsets(Transform root, string path, Vector2 min, Vector2 max)
        {
            RectTransform rt = FindRect(root, path);
            if (rt == null) return;
            rt.offsetMin = min;
            rt.offsetMax = max;
        }
    }
}
