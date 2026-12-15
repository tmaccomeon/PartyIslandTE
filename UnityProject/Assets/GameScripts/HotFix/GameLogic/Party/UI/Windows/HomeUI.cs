using System;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 6 号岛「梦幻家园 · 专属小屋与庭院 DIY」界面（HomeUI）：
    /// 顶部保留视角旋转、一键回家逛逛、拍照留念与完成退出；
    /// 底部轻量化工具坞按「全部 / 卧室 / 客厅 / 装饰 / 庭院 / 换风格」分类浏览并用金币解锁家具，
    /// 画面中央 70% 完全通透，直接点击 3D 小屋或庭院格子自由摆放、旋转与移动家具。
    /// </summary>
    [Window(UILayer.Top, "HomeUI")]
    public class HomeUI : UIWindow
    {
        const int PageSize = 7;

        struct CardRefs
        {
            public GameObject Root;
            public Image Bg, ZoneImg, StatusImg, IconImg;
            public Text ZoneText, CopyText, NameText, PriceText;
            public Button Btn;
        }

        struct StyleCardRefs
        {
            public Image Bg, WallSwatch, RoofSwatch, FloorSwatch;
            public Text NameText, TagText;
            public Button Btn;
        }

        readonly Image[] _tabImgs = new Image[6];
        readonly CardRefs[] _cards = new CardRefs[PageSize];
        readonly StyleCardRefs[] _styles = new StyleCardRefs[PartyHomeCatalog.StyleCount];
        readonly List<HomeItemDef> _filtered = new List<HomeItemDef>();

        GameObject _topBar, _dock, _selectBar, _itemRow, _styleRow;
        Text _titleText, _coinsText, _selNameText, _dockTipText, _rotateBtnText;
        Button _prevPageBtn, _nextPageBtn;

        int _tabIndex; // 0..4 家具分类, 5=换风格
        int _page;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _topBar = FindChild("m_go_TopBar")?.gameObject;
            _dock = FindChild("m_go_Dock")?.gameObject;
            _selectBar = FindChild("m_go_SelectBar")?.gameObject;
            _itemRow = FindChild("m_go_Dock/m_go_ItemRow")?.gameObject;
            _styleRow = FindChild("m_go_Dock/m_go_StyleRow")?.gameObject;

            _titleText = FindChildComponent<Text>("m_go_TopBar/m_text_HomeTitle");
            _coinsText = FindChildComponent<Text>("m_go_TopBar/m_go_CoinsPill/m_text_HomeCoins");
            _selNameText = FindChildComponent<Text>("m_go_SelectBar/m_text_SelName");
            _dockTipText = FindChildComponent<Text>("m_go_Dock/m_text_DockTip");
            _rotateBtnText = FindChildComponent<Text>("m_go_Dock/m_btn_Rotate/m_text_Label");
            _prevPageBtn = FindChildComponent<Button>("m_go_Dock/m_go_ItemRow/m_btn_PrevPage");
            _nextPageBtn = FindChildComponent<Button>("m_go_Dock/m_go_ItemRow/m_btn_NextPage");

            for (int i = 0; i < _tabImgs.Length; i++)
                _tabImgs[i] = FindChildComponent<Image>("m_go_Dock/m_btn_Tab" + i);

            for (int i = 0; i < PageSize; i++)
            {
                string p = "m_go_Dock/m_go_ItemRow/m_btn_Card" + i;
                GameObject go = FindChild(p)?.gameObject;
                _cards[i] = new CardRefs
                {
                    Root = go,
                    Bg = go != null ? go.GetComponent<Image>() : null,
                    Btn = go != null ? go.GetComponent<Button>() : null,
                    ZoneImg = FindChildComponent<Image>(p + "/m_img_ZonePill"),
                    ZoneText = FindChildComponent<Text>(p + "/m_img_ZonePill/m_text_Zone"),
                    CopyText = FindChildComponent<Text>(p + "/m_text_Copy"),
                    IconImg = FindChildComponent<Image>(p + "/m_img_ItemIcon"),
                    NameText = FindChildComponent<Text>(p + "/m_text_ItemName"),
                    StatusImg = FindChildComponent<Image>(p + "/m_img_StatusBar"),
                    PriceText = FindChildComponent<Text>(p + "/m_img_StatusBar/m_text_Price")
                };
            }

            for (int i = 0; i < PartyHomeCatalog.StyleCount; i++)
            {
                string p = "m_go_Dock/m_go_StyleRow/m_btn_Style" + i;
                _styles[i] = new StyleCardRefs
                {
                    Bg = FindChildComponent<Image>(p),
                    Btn = FindChildComponent<Button>(p),
                    WallSwatch = FindChildComponent<Image>(p + "/m_img_SwatchWall"),
                    RoofSwatch = FindChildComponent<Image>(p + "/m_img_SwatchRoof"),
                    FloorSwatch = FindChildComponent<Image>(p + "/m_img_SwatchFloor"),
                    NameText = FindChildComponent<Text>(p + "/m_text_StyleName"),
                    TagText = FindChildComponent<Text>(p + "/m_text_StyleTag")
                };
            }

            PartyUIBuilder.AttachButtonFx(rectTransform);
        }

        protected override void OnCreate()
        {
            if (PlatformProfiles.Current.UseTouchControls && gameObject.GetComponent<SafeAreaFitter>() == null)
                gameObject.AddComponent<SafeAreaFitter>();
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_go_TopBar/m_btn_HomeClose")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("close");
                PartyHud.Current?.ShowHome(false);
            });
            FindChildComponent<Button>("m_go_TopBar/m_btn_GoHome")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("spring");
                PartyHud.Current?.ShowHome(false);
                PartyHud.Current?.RequestGoHome();
            });
            FindChildComponent<Button>("m_go_TopBar/m_btn_OrbitLeft")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.OrbitHomeCamera(-30f));
            FindChildComponent<Button>("m_go_TopBar/m_btn_OrbitRight")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.OrbitHomeCamera(30f));
            FindChildComponent<Button>("m_go_TopBar/m_btn_Photo")?.onClick.AddListener(() => { PartyHud.PlaySound("open"); PartyHud.Current?.OpenPhotoMode(); });

            FindChildComponent<Button>("m_go_SelectBar/m_btn_SelRotate")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.RotateHomeActive());
            FindChildComponent<Button>("m_go_SelectBar/m_btn_SelMove")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.StartMoveSelectedHomeItem());
            FindChildComponent<Button>("m_go_SelectBar/m_btn_SelDelete")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.DeleteSelectedHomeItem());

            for (int i = 0; i < _tabImgs.Length; i++)
            {
                int idx = i;
                _tabImgs[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    SelectTab(idx);
                });
            }

            FindChildComponent<Button>("m_go_Dock/m_btn_SelectMode")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                PartyHud.Current?.ViewProvider?.Invoke()?.SelectHomeBrush(0);
            });
            FindChildComponent<Button>("m_go_Dock/m_btn_Rotate")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.RotateHomeActive());
            FindChildComponent<Button>("m_go_Dock/m_btn_ResetDefault")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.ResetHomeToDefault());
            FindChildComponent<Button>("m_go_Dock/m_btn_ClearAll")?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.ClearHomeAll());

            if (_prevPageBtn != null)
            {
                _prevPageBtn.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    if (_page > 0) { _page--; RefreshView(); }
                });
            }
            if (_nextPageBtn != null)
            {
                _nextPageBtn.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    int maxPage = Math.Max(0, (_filtered.Count - 1) / PageSize);
                    if (_page < maxPage) { _page++; RefreshView(); }
                });
            }

            for (int i = 0; i < PageSize; i++)
            {
                int slot = i;
                _cards[i].Btn?.onClick.AddListener(() => OnCardClicked(slot));
            }

            for (int i = 0; i < _styles.Length; i++)
            {
                int styleId = i;
                _styles[i].Btn?.onClick.AddListener(() => PartyHud.Current?.ViewProvider?.Invoke()?.SetHomeStyle(styleId));
            }
        }

        public void SyncAndRefresh()
        {
            RefreshView();
        }

        public void SelectTab(int tab)
        {
            _tabIndex = Mathf.Clamp(tab, 0, 5);
            _page = 0;
            RefreshView();
        }

        void OnCardClicked(int slot)
        {
            int idx = _page * PageSize + slot;
            if (idx < 0 || idx >= _filtered.Count) return;
            HomeItemDef def = _filtered[idx];
            PartyHomeState state = PartySettings.Home;
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();

            if (!state.IsUnlocked(def.Id))
            {
                if (state.TryUnlock(def.Id, PartySettings.Wallet))
                {
                    PartySettings.Save();
                    PartyHud.PlaySound("coin");
                    PartyHud.Current?.Toast("解锁新家具「" + def.Name + "」，点击地面即可摆放！");
                    view?.SelectHomeBrush(def.Id);
                }
                else
                {
                    PartyHud.PlaySound("hover");
                    PartyHud.Current?.Toast("金币不足（需要 " + def.Price + " 币），去拾宝或卖小花赚金币吧！");
                }
            }
            else
            {
                PartyHud.PlaySound("click");
                int nextBrush = view != null && view.HomeBrushItemId == def.Id ? 0 : def.Id;
                view?.SelectHomeBrush(nextBrush);
            }
            RefreshView();
        }

        public void RefreshView()
        {
            PartyHomeState state = PartySettings.Home;
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();

            if (_titleText != null)
                _titleText.text = "梦幻家园 DIY · " + state.Placements.Count + "/" + PartyHomeState.MaxPlacements + " 件";
            if (_coinsText != null)
                _coinsText.text = "金币 " + PartySettings.Wallet.Coins;

            for (int i = 0; i < _tabImgs.Length; i++)
            {
                if (_tabImgs[i] == null) continue;
                bool active = i == _tabIndex;
                PartyUIBuilder.SetButtonSprite(_tabImgs[i], active ? (i == 5 ? "button_green" : "button") : "button_grey");
            }

            int rotDeg = ((view != null ? view.HomeBrushRotSteps : 0) & 3) * 90;
            if (_rotateBtnText != null)
                _rotateBtnText.text = "旋转 " + rotDeg + "度";

            bool themeTab = _tabIndex == 5;
            if (_itemRow != null && _itemRow.activeSelf == themeTab) _itemRow.SetActive(!themeTab);
            if (_styleRow != null && _styleRow.activeSelf != themeTab) _styleRow.SetActive(themeTab);

            if (view != null && view.HomeSelectedUid > 0 && view.HomeBrushItemId == 0 && view.HomeMovingUid == 0)
            {
                HomePlacement sel = state.FindByUid(view.HomeSelectedUid);
                if (sel != null && PartyHomeCatalog.TryGetItem(sel.ItemId, out HomeItemDef selDef))
                {
                    if (_selectBar != null && !_selectBar.activeSelf) _selectBar.SetActive(true);
                    if (_selNameText != null) _selNameText.text = "已选：" + selDef.Name;
                }
                else if (_selectBar != null && _selectBar.activeSelf)
                {
                    _selectBar.SetActive(false);
                }
            }
            else if (_selectBar != null && _selectBar.activeSelf)
            {
                _selectBar.SetActive(false);
            }

            if (_dockTipText != null)
            {
                _dockTipText.text = view != null && view.HomeMovingUid > 0
                    ? "点绿格移 · 右键取消"
                    : (view != null && view.HomeBrushItemId > 0 ? "点绿格摆 · R旋转" : "点家具调 · 右键转");
            }

            if (themeTab) RefreshStyleCards(state);
            else RefreshItemCards(state, view);
        }

        void RefreshItemCards(PartyHomeState state, PartyWorldView view)
        {
            _filtered.Clear();
            for (int i = 0; i < PartyHomeCatalog.Items.Length; i++)
            {
                HomeItemDef d = PartyHomeCatalog.Items[i];
                if (_tabIndex == 0 || (int)d.Category == _tabIndex)
                    _filtered.Add(d);
            }

            int maxPage = Math.Max(0, (_filtered.Count - 1) / PageSize);
            if (_page > maxPage) _page = maxPage;

            if (_prevPageBtn != null) _prevPageBtn.interactable = _page > 0;
            if (_nextPageBtn != null) _nextPageBtn.interactable = _page < maxPage;

            Sprite greenBtn = PartyHud.Catalog?.GetSprite("button_green");
            Sprite blueBtn = PartyHud.Catalog?.GetSprite("button");
            Sprite yellowBtn = PartyHud.Catalog?.GetSprite("button_yellow");
            int activeBrush = view != null ? view.HomeBrushItemId : 0;

            for (int i = 0; i < PageSize; i++)
            {
                CardRefs c = _cards[i];
                int idx = _page * PageSize + i;
                bool show = idx < _filtered.Count;
                if (c.Root != null && c.Root.activeSelf != show) c.Root.SetActive(show);
                if (!show) continue;

                HomeItemDef def = _filtered[idx];
                bool unlocked = state.IsUnlocked(def.Id);
                bool selected = unlocked && activeBrush == def.Id;
                int placed = state.CountPlaced(def.Id);

                if (c.Bg != null)
                    c.Bg.color = selected ? new Color(1.00f, 0.95f, 0.82f, 1f) : (unlocked ? Color.white : new Color(0.94f, 0.92f, 0.88f, 1f));
                if (c.ZoneImg != null)
                    c.ZoneImg.sprite = def.ZoneRule == HomeZoneRule.OutdoorOnly ? greenBtn : (def.ZoneRule == HomeZoneRule.IndoorOnly ? blueBtn : yellowBtn);
                if (c.ZoneText != null)
                {
                    c.ZoneText.text = def.ZoneRule == HomeZoneRule.OutdoorOnly ? "庭院" : (def.ZoneRule == HomeZoneRule.IndoorOnly ? "室内" : "通用");
                    c.ZoneText.color = (def.ZoneRule != HomeZoneRule.OutdoorOnly && def.ZoneRule != HomeZoneRule.IndoorOnly) ? PartyUIBuilder.WarmInk : PartyUIBuilder.Ivory;
                    PartyUIBuilder.ApplyUnifiedTextShadow(c.ZoneText);
                }
                if (c.CopyText != null)
                    c.CopyText.text = placed + "/" + def.MaxCopies;
                if (c.NameText != null)
                    c.NameText.text = def.Name;
                if (c.IconImg != null)
                {
                    Sprite iconSpr = PartyHud.Catalog?.GetSprite(IconKeyForHomeItem(def.Id));
                    bool hasIcon = iconSpr != null;
                    if (c.IconImg.gameObject.activeSelf != hasIcon) c.IconImg.gameObject.SetActive(hasIcon);
                    if (hasIcon)
                    {
                        c.IconImg.sprite = iconSpr;
                        c.IconImg.color = unlocked ? Color.white : new Color(0.75f, 0.78f, 0.84f, 0.85f);
                        c.IconImg.preserveAspect = true;
                    }
                }
                if (c.StatusImg != null)
                    c.StatusImg.sprite = unlocked ? (selected ? blueBtn : greenBtn) : yellowBtn;
                if (c.PriceText != null)
                {
                    c.PriceText.text = unlocked ? (selected ? "摆放中" : "点击摆放") : (def.Price + " 币解锁");
                    c.PriceText.color = unlocked ? PartyUIBuilder.Ivory : PartyUIBuilder.WarmInk;
                    PartyUIBuilder.ApplyUnifiedTextShadow(c.PriceText);
                }
            }
        }

        static string IconKeyForHomeItem(int itemId)
        {
            switch (itemId)
            {
                case 1:
                case 2: return "home_ico_bed";
                case 3: return "home_ico_window";
                case 4: return "home_ico_wardrobe";
                case 5:
                case 9:
                case 18: return "home_ico_table";
                case 6:
                case 7: return "home_ico_couch";
                case 8: return "home_ico_chair";
                case 10: return "home_ico_kitchen";
                case 11:
                case 12: return "home_ico_bear";
                case 13: return "home_ico_fire";
                case 14: return "home_ico_lamp";
                case 15: return "home_ico_book";
                case 16: return "home_ico_plant";
                case 17:
                case 22: return "home_ico_house";
                case 19: return "shop_item_17";
                case 20: return "shop_item_15";
                case 21: return "weather_windy";
                default: return "home_ico_house";
            }
        }

        void RefreshStyleCards(PartyHomeState state)
        {
            for (int i = 0; i < _styles.Length; i++)
            {
                HomeStyleDef st = PartyHomeCatalog.GetStyle(i);
                StyleCardRefs sr = _styles[i];
                bool active = state.StyleId == st.Id;
                if (sr.Bg != null) sr.Bg.color = active ? new Color(1.00f, 0.94f, 0.76f, 1f) : Color.white;
                if (sr.WallSwatch != null) sr.WallSwatch.color = ParseColor(st.WallHex, Color.white);
                if (sr.RoofSwatch != null) sr.RoofSwatch.color = ParseColor(st.RoofHex, Color.white);
                if (sr.FloorSwatch != null) sr.FloorSwatch.color = ParseColor(st.FloorHex, Color.white);
                if (sr.NameText != null) sr.NameText.text = st.Name;
                if (sr.TagText != null)
                {
                    sr.TagText.text = active ? "当前使用中" : "点击切换风格";
                    sr.TagText.color = active ? new Color(0.14f, 0.56f, 0.30f) : PartyUIBuilder.InkSoft;
                    PartyUIBuilder.ApplyUnifiedTextShadow(sr.TagText);
                }
            }
        }

        static Color ParseColor(string hex, Color fallback)
        {
            return ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : fallback;
        }

        async UniTaskVoid TakeHomePhoto()
        {
            try
            {
                if (_topBar != null) _topBar.SetActive(false);
                if (_dock != null) _dock.SetActive(false);
                if (_selectBar != null) _selectBar.SetActive(false);
                await UniTask.WaitForEndOfFrame();
                string dir = Path.Combine(Application.persistentDataPath, "HomePhotos");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "home_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                ScreenCapture.CaptureScreenshot(file);
                await UniTask.Yield();
                if (this == null || gameObject == null) return;
                if (_topBar != null) _topBar.SetActive(true);
                if (_dock != null) _dock.SetActive(true);
                RefreshView();
                PartyHud.PlaySound("start");
                PartyHud.Current?.Toast("家园美照已保存！");
            }
            catch
            {
                if (_topBar != null) _topBar.SetActive(true);
                if (_dock != null) _dock.SetActive(true);
                PartyHud.Current?.Toast("拍照完成~");
            }
        }
    }
}
