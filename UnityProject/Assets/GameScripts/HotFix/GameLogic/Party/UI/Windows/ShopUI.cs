using System;
using System.Collections.Generic;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 阳光萌趣商场 & 随身背包窗口：
    /// 1. 「买买买」分页：按 全部 / 甜品屋 / 玩具城 / 萌宠屋 / 精品馆 浏览并用金币购买；
    /// 2. 「卖东西换币」分页：卖出商品或各岛采集的花朵/蘑菇/贝壳/宝石，支持一键卖出全部宝藏；
    /// 3. 「我的背包」分页：使用持有的甜品/玩具/礼物/宠物零食，触发欢乐特效、喂食动作或礼花！
    /// </summary>
    [Window(UILayer.Top, "ShopUI")]
    public class ShopUI : UIWindow
    {
        const int PageSize = 8;

        struct SlotRefs
        {
            public GameObject Root;
            public Image Bg, Badge, ItemIcon;
            public Text Tag, Name, Owned, Desc, ActionLabel;
            public Image ActionBtnImg;
            public Button ActionBtn;
        }

        readonly Image[] _modeImgs = new Image[3];
        readonly Image[] _catImgs = new Image[5];
        readonly SlotRefs[] _slots = new SlotRefs[PageSize];
        readonly List<ShopItemDef> _filtered = new List<ShopItemDef>();

        GameObject _catRow, _sellTreasuresObj;
        Text _coinsText, _modeTipText, _emptyText, _pageText;
        Button _prevBtn, _nextBtn;

        int _mode;      // 0=买买买, 1=卖东西, 2=我的背包
        int _catFilter; // 0=全部, 1=甜品, 2=玩具, 3=萌宠, 4=礼物
        int _page;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _coinsText = FindChildComponent<Text>("m_rect_Card/m_go_CoinPill/m_text_Coins");
            _modeTipText = FindChildComponent<Text>("m_rect_Card/m_text_ModeTip");
            _emptyText = FindChildComponent<Text>("m_rect_Card/m_text_Empty");
            _pageText = FindChildComponent<Text>("m_rect_Card/m_text_Page");
            _prevBtn = FindChildComponent<Button>("m_rect_Card/m_btn_PrevPage");
            _nextBtn = FindChildComponent<Button>("m_rect_Card/m_btn_NextPage");
            _catRow = FindChild("m_rect_Card/m_go_CatRow")?.gameObject;
            _sellTreasuresObj = FindChild("m_rect_Card/m_btn_SellTreasures")?.gameObject;

            for (int i = 0; i < 3; i++)
                _modeImgs[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Mode" + i);
            for (int i = 0; i < 5; i++)
                _catImgs[i] = FindChildComponent<Image>("m_rect_Card/m_go_CatRow/m_btn_Cat" + i);

            for (int i = 0; i < PageSize; i++)
            {
                string prefix = "m_rect_Card/m_go_Slot" + i;
                GameObject go = FindChild(prefix)?.gameObject;
                _slots[i] = new SlotRefs
                {
                    Root = go,
                    Bg = go != null ? go.GetComponent<Image>() : null,
                    Badge = FindChildComponent<Image>(prefix + "/m_img_Badge"),
                    ItemIcon = FindChildComponent<Image>(prefix + "/m_img_Badge/m_img_ItemIcon"),
                    Tag = FindChildComponent<Text>(prefix + "/m_img_Badge/m_text_Tag"),
                    Name = FindChildComponent<Text>(prefix + "/m_text_ItemName"),
                    Owned = FindChildComponent<Text>(prefix + "/m_text_Owned"),
                    Desc = FindChildComponent<Text>(prefix + "/m_text_ItemDesc"),
                    ActionBtnImg = FindChildComponent<Image>(prefix + "/m_btn_Action"),
                    ActionBtn = FindChildComponent<Button>(prefix + "/m_btn_Action"),
                    ActionLabel = FindChildComponent<Text>(prefix + "/m_btn_Action/m_text_Label")
                };
            }

            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_img_Dim")?.onClick.AddListener(CloseWindow);
            FindChildComponent<Button>("m_rect_Card/m_btn_Close")?.onClick.AddListener(CloseWindow);

            for (int i = 0; i < 3; i++)
            {
                int m = i;
                _modeImgs[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    SetMode(m, _catFilter);
                });
            }

            for (int i = 0; i < 5; i++)
            {
                int c = i;
                _catImgs[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    _catFilter = c;
                    _page = 0;
                    RefreshView();
                });
            }

            FindChildComponent<Button>("m_rect_Card/m_btn_SellTreasures")?.onClick.AddListener(SellAllTreasures);

            if (_prevBtn != null)
            {
                _prevBtn.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    if (_page > 0) { _page--; RefreshView(); }
                });
            }
            if (_nextBtn != null)
            {
                _nextBtn.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    int maxPage = Mathf.Max(0, (_filtered.Count - 1) / PageSize);
                    if (_page < maxPage) { _page++; RefreshView(); }
                });
            }

            for (int i = 0; i < PageSize; i++)
            {
                int slotIdx = i;
                _slots[i].ActionBtn?.onClick.AddListener(() => HandleSlotAction(slotIdx));
            }
        }

        protected override void OnCreate()
        {
            RefreshView();
        }

        public void OpenWith(int mode, int catFilter)
        {
            SetMode(mode, catFilter);
        }

        public void SetMode(int mode, int catFilter)
        {
            _mode = Mathf.Clamp(mode, 0, 2);
            _catFilter = Mathf.Clamp(catFilter, 0, 4);
            _page = 0;
            RefreshView();
        }

        public void RefreshView()
        {
            Sprite greenBtn = PartyHud.Catalog?.GetSprite("button_green");
            Sprite blueBtn = PartyHud.Catalog?.GetSprite("button");
            Sprite yellowBtn = PartyHud.Catalog?.GetSprite("button_yellow");
            Sprite greyBtn = PartyHud.Catalog?.GetSprite("button_grey");

            if (_coinsText != null) _coinsText.text = "金币：" + PartySettings.Wallet.Coins;

            for (int i = 0; i < 3; i++)
                if (_modeImgs[i] != null) _modeImgs[i].sprite = i == _mode ? (i == 1 ? greenBtn : blueBtn) : greyBtn;

            if (_catRow != null) _catRow.SetActive(_mode == 0);
            if (_sellTreasuresObj != null) _sellTreasuresObj.SetActive(_mode == 1);

            for (int i = 0; i < 5; i++)
                if (_catImgs[i] != null) _catImgs[i].sprite = i == _catFilter ? yellowBtn : greyBtn;

            if (_modeTipText != null)
            {
                _modeTipText.text = _mode == 0
                    ? "用金币购买喜欢的小零食、玩具和礼物~"
                    : (_mode == 1 ? "卖出背包物品或各岛捡到的花朵/贝壳/宝石换金币！" : "点「使用」即可放礼花、品尝美食或喂给小宠物！");
            }

            RebuildList();

            int totalPages = Mathf.Max(1, (_filtered.Count + PageSize - 1) / PageSize);
            if (_page >= totalPages) _page = totalPages - 1;
            if (_page < 0) _page = 0;

            if (_emptyText != null)
            {
                bool isEmpty = _filtered.Count == 0;
                _emptyText.gameObject.SetActive(isEmpty);
                if (isEmpty)
                {
                    _emptyText.text = _mode == 1
                        ? "背包里还没有可卖的东西哦！\n去各个小岛采小花、捡贝壳、开宝箱，或来商场逛逛吧~"
                        : "背包里空空的，快去「买买买」逛一逛，\n或在各个小岛采摘小花/蘑菇/贝壳吧！";
                }
            }

            int start = _page * PageSize;
            for (int i = 0; i < PageSize; i++)
            {
                int idx = start + i;
                SlotRefs s = _slots[i];
                if (s.Root == null) continue;
                bool show = idx < _filtered.Count;
                if (s.Root.activeSelf != show) s.Root.SetActive(show);
                if (!show) continue;

                ShopItemDef def = _filtered[idx];
                int owned = PartySettings.Wallet.GetCount(def.Id);
                if (s.Name != null) s.Name.text = def.Name;
                if (s.Desc != null) s.Desc.text = def.Desc;
                if (s.Owned != null) s.Owned.text = owned > 0 ? "已有 ×" + owned : "未拥有";
                Sprite itemSprite = PartyHud.Catalog?.GetSprite("shop_item_" + def.Id);
                Color accent = ParseHex(def.AccentHex);
                if (s.Badge != null) s.Badge.color = itemSprite != null ? Color.Lerp(accent, Color.white, 0.52f) : accent;
                if (s.ItemIcon != null)
                {
                    bool hasIcon = itemSprite != null;
                    if (s.ItemIcon.gameObject.activeSelf != hasIcon) s.ItemIcon.gameObject.SetActive(hasIcon);
                    if (hasIcon)
                    {
                        s.ItemIcon.sprite = itemSprite;
                        s.ItemIcon.color = Color.white;
                        s.ItemIcon.preserveAspect = true;
                    }
                }
                if (s.Tag != null)
                {
                    bool showTag = itemSprite == null;
                    if (s.Tag.gameObject.activeSelf != showTag) s.Tag.gameObject.SetActive(showTag);
                    if (showTag) s.Tag.text = TagForCategory(def.Category);
                }

                if (_mode == 0)
                {
                    bool canAfford = PartySettings.Wallet.Coins >= def.BuyPrice;
                    if (s.ActionLabel != null) s.ActionLabel.text = "买 · " + def.BuyPrice + "币";
                    if (s.ActionBtnImg != null) s.ActionBtnImg.sprite = canAfford ? yellowBtn : greyBtn;
                }
                else if (_mode == 1)
                {
                    if (s.ActionLabel != null) s.ActionLabel.text = "卖1个 +" + def.SellPrice;
                    if (s.ActionBtnImg != null) s.ActionBtnImg.sprite = greenBtn;
                }
                else
                {
                    if (s.ActionLabel != null) s.ActionLabel.text = def.Category == ShopCategory.PetTreats ? "喂宠物" : "使用/玩";
                    if (s.ActionBtnImg != null) s.ActionBtnImg.sprite = blueBtn;
                }
            }

            if (_pageText != null) _pageText.text = "第 " + (_page + 1) + " / " + totalPages + " 页（共 " + _filtered.Count + " 件）";
            if (_prevBtn != null) { _prevBtn.interactable = _page > 0; if (_prevBtn.image != null) _prevBtn.image.color = _prevBtn.interactable ? Color.white : new Color(1f, 1f, 1f, 0.45f); }
            if (_nextBtn != null) { _nextBtn.interactable = _page < totalPages - 1; if (_nextBtn.image != null) _nextBtn.image.color = _nextBtn.interactable ? Color.white : new Color(1f, 1f, 1f, 0.45f); }
        }

        void RebuildList()
        {
            _filtered.Clear();
            for (int i = 0; i < PartyShop.Items.Length; i++)
            {
                ShopItemDef item = PartyShop.Items[i];
                if (_mode == 0)
                {
                    if (!item.CanBuy) continue;
                    if (_catFilter > 0 && (int)item.Category != _catFilter - 1) continue;
                    _filtered.Add(item);
                }
                else
                {
                    if (PartySettings.Wallet.GetCount(item.Id) > 0)
                        _filtered.Add(item);
                }
            }
        }

        void HandleSlotAction(int slotIndex)
        {
            int idx = _page * PageSize + slotIndex;
            if (idx < 0 || idx >= _filtered.Count) return;
            ShopItemDef def = _filtered[idx];

            if (_mode == 0)
            {
                if (!PartySettings.TryBuyShopItem(def.Id, 1))
                {
                    PartyHud.PlaySound("click");
                    PartyHud.Current?.Toast("金币不够啦！去抢金币、逛街机或采小花拿来卖吧~");
                    return;
                }
                PartyHud.PlaySound("coin");
                PartySettings.RecordQuestProgress(5, 1);
                PartyHud.Current?.Toast("买下「" + def.Name + "」(-" + def.BuyPrice + " 币)！按 Q 或在背包点使用~");
                SpawnLocalItemFx(def);
                RefreshView();
            }
            else if (_mode == 1)
            {
                if (!PartySettings.TrySellShopItem(def.Id, 1)) return;
                PartyHud.PlaySound("coin");
                PartySettings.RecordQuestProgress(5, 1);
                PartyHud.Current?.Toast("卖出「" + def.Name + "」赚了 +" + def.SellPrice + " 金币！");
                RefreshView();
            }
            else
            {
                if (!PartySettings.TryUseShopItem(def.Id)) return;
                if (def.Category != ShopCategory.Treasures)
                {
                    PartySettings.QuickUseItemId = def.Id;
                    PartySettings.Save();
                }
                PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
                if (view != null && view.Alive) view.PlayShopItemWorldEffect(def, PartyHud.Current);
                PartyHud.Current?.Toast(def.UseToast);
                RefreshView();
            }
        }

        void SellAllTreasures()
        {
            int soldCount = 0;
            int gained = 0;
            for (int i = 0; i < PartyShop.Items.Length; i++)
            {
                ShopItemDef item = PartyShop.Items[i];
                if (item.Category != ShopCategory.Treasures) continue;
                int cnt = PartySettings.Wallet.GetCount(item.Id);
                if (cnt <= 0) continue;
                if (PartySettings.Wallet.TrySell(item.Id, cnt))
                {
                    soldCount += cnt;
                    gained += cnt * item.SellPrice;
                }
            }
            if (soldCount <= 0)
            {
                PartyHud.PlaySound("click");
                PartyHud.Current?.Toast("背包里暂时没有花朵/蘑菇/贝壳等海岛宝藏哦~");
                return;
            }
            PartySettings.Save();
            PartyHud.PlaySound("coin");
            PartyHud.Current?.Toast("一口气卖出 " + soldCount + " 件宝藏，净赚 +" + gained + " 金币！");
            RefreshView();
        }

        static void SpawnLocalItemFx(ShopItemDef def)
        {
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            if (view == null || !view.Alive) return;
            view.PlayShopItemWorldEffect(def, PartyHud.Current);
        }

        static string TagForCategory(ShopCategory c)
        {
            switch (c)
            {
                case ShopCategory.Sweets: return "甜";
                case ShopCategory.Toys: return "玩";
                case ShopCategory.PetTreats: return "宠";
                case ShopCategory.Gifts: return "礼";
                default: return "宝";
            }
        }

        static Color ParseHex(string hex)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out Color c)) return c;
            return new Color(0.98f, 0.72f, 0.28f);
        }

        void CloseWindow()
        {
            PartyHud.PlaySound("close");
            PartyHud.Current?.ShowShop(false);
        }
    }
}
