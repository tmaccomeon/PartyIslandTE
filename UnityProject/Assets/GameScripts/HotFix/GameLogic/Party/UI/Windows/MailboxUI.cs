using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 6 号岛童话邮筒 ·「每日海岛小冒险」心愿单窗口：
    /// 展示 6 个适合亲子体验的轻松心愿进度，达成后可当场领取海岛金币并在全数完成后开启新一轮！
    /// </summary>
    [Window(UILayer.Top, "MailboxUI")]
    public class MailboxUI : UIWindow
    {
        struct QuestRefs
        {
            public Image DoneDot, ClaimImg;
            public Text Title, Desc, Prog, Reward, ClaimLabel;
            public Button ClaimBtn;
        }

        readonly QuestRefs[] _quests = new QuestRefs[PartyQuestState.Count];
        Text _coinsText, _summaryText;
        GameObject _resetBtnObj;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _coinsText = FindChildComponent<Text>("m_rect_Card/m_go_CoinPill/m_text_Coins");
            _summaryText = FindChildComponent<Text>("m_rect_Card/m_text_Summary");
            _resetBtnObj = FindChild("m_rect_Card/m_btn_ResetRound")?.gameObject;

            for (int i = 0; i < PartyQuestState.Count; i++)
            {
                string p = "m_rect_Card/m_go_Quest" + i;
                _quests[i] = new QuestRefs
                {
                    DoneDot = FindChildComponent<Image>(p + "/m_img_DoneDot"),
                    Title = FindChildComponent<Text>(p + "/m_text_Title"),
                    Desc = FindChildComponent<Text>(p + "/m_text_Desc"),
                    Prog = FindChildComponent<Text>(p + "/m_text_Prog"),
                    Reward = FindChildComponent<Text>(p + "/m_text_Reward"),
                    ClaimImg = FindChildComponent<Image>(p + "/m_btn_Claim"),
                    ClaimBtn = FindChildComponent<Button>(p + "/m_btn_Claim"),
                    ClaimLabel = FindChildComponent<Text>(p + "/m_btn_Claim/m_text_Label")
                };
            }

            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_img_Dim")?.onClick.AddListener(CloseWindow);
            FindChildComponent<Button>("m_rect_Card/m_btn_Close")?.onClick.AddListener(CloseWindow);
            FindChildComponent<Button>("m_rect_Card/m_btn_ResetRound")?.onClick.AddListener(ResetAdventureRound);

            for (int i = 0; i < PartyQuestState.Count; i++)
            {
                int questId = i + 1;
                _quests[i].ClaimBtn?.onClick.AddListener(() => ClaimQuest(questId));
            }
        }

        protected override void OnCreate()
        {
            RefreshView();
        }

        public void RefreshView()
        {
            Sprite greenBtn = PartyHud.Catalog?.GetSprite("button_green");
            Sprite yellowBtn = PartyHud.Catalog?.GetSprite("button_yellow");
            Sprite greyBtn = PartyHud.Catalog?.GetSprite("button_grey");

            PartyQuestState st = PartySettings.Quests;
            if (_coinsText != null) _coinsText.text = "金币：" + PartySettings.Wallet.Coins;
            if (_summaryText != null)
            {
                _summaryText.text = "已完成 " + st.CompletedCount + " / " + PartyQuestState.Count +
                    " 项海岛小冒险 · 待领奖励 " + st.ClaimableCount + " 项";
            }
            if (_resetBtnObj != null && _resetBtnObj.activeSelf != st.AllClaimed)
                _resetBtnObj.SetActive(st.AllClaimed);

            for (int i = 0; i < PartyQuestState.Count; i++)
            {
                QuestRefs q = _quests[i];
                QuestDef def = PartyQuestCatalog.Quests[i];
                int cur = st.GetProgress(def.Id);
                bool done = st.IsCompleted(def.Id);
                bool claimed = st.IsClaimed(def.Id);
                bool canClaim = st.CanClaim(def.Id);

                if (q.Title != null) q.Title.text = def.Title;
                if (q.Desc != null) q.Desc.text = def.Guide;
                if (q.Prog != null) q.Prog.text = cur + " / " + def.Target;
                if (q.Reward != null) q.Reward.text = "奖励 +" + def.RewardCoins + " 金币";

                if (q.DoneDot != null)
                    q.DoneDot.color = claimed ? PartyUIBuilder.Good : (canClaim ? PartyUIBuilder.Gold : new Color(0.76f, 0.82f, 0.90f));

                if (q.ClaimImg != null)
                    q.ClaimImg.sprite = canClaim ? yellowBtn : (claimed ? greenBtn : greyBtn);
                if (q.ClaimBtn != null)
                    q.ClaimBtn.interactable = canClaim;
                if (q.ClaimLabel != null)
                    q.ClaimLabel.text = claimed ? "已领奖 ✓" : (canClaim ? ("领 +" + def.RewardCoins + " 币") : "进行中");
            }
        }

        void ClaimQuest(int questId)
        {
            if (!PartySettings.Quests.TryClaim(questId, out int coins))
            {
                PartyHud.PlaySound("click");
                return;
            }
            PartySettings.AddWalletCoins(coins);
            PartyHud.PlaySound("coin");

            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            if (view != null && view.Alive && view.TryGetLocalActorPosition(out Vector3 lp))
            {
                view.Fx.Confetti(lp + Vector3.up * 1.3f);
                view.Fx.Coin(lp + Vector3.up * 1.1f);
                PartyHud.Current?.SpawnCoinRewardEffect(lp + Vector3.up * 1.1f, coins);
            }

            if (PartyQuestCatalog.TryGet(questId, out QuestDef def))
                PartyHud.Current?.Toast("心愿礼花绽放！完成「" + def.Title + "」领到 +" + coins + " 金币！");
            RefreshView();
        }

        void ResetAdventureRound()
        {
            if (!PartySettings.Quests.AllClaimed) return;
            PartySettings.Quests.ResetProgress();
            PartySettings.Save();
            PartyHud.PlaySound("start");
            PartyHud.Current?.Toast("太厉害啦！新一轮 6 项海岛小冒险已开启~");
            RefreshView();
        }

        void CloseWindow()
        {
            PartyHud.PlaySound("close");
            PartyHud.Current?.ShowMailbox(false);
        }
    }
}
