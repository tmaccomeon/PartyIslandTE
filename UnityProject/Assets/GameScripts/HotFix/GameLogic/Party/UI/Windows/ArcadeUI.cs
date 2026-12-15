using System;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 嘉年华街机「萌宠打地鼠」小游戏弹窗：
    /// 点冒出来的可爱萌宠（+10）与皇冠金宠（+25），躲开打瞌睡的小蜜蜂（-5）；
    /// 每局 20 秒，结算按得分自动奖励 5~30 枚金币并记录最高分与心愿进度。
    /// </summary>
    [Window(UILayer.Top, "ArcadeUI")]
    public class ArcadeUI : UIWindow
    {
        struct HoleRefs
        {
            public Button Btn;
            public Image Bg;
            public Image MoleBadge, MolePortrait;
            public Text MoleIcon, MoleName, PopDelta;
        }

        readonly PartyArcadeGame _game = new PartyArcadeGame();
        readonly HoleRefs[] _holes = new HoleRefs[PartyArcadeGame.HoleCount];

        Text _scoreText, _comboText, _timerText, _bestText, _feedbackText, _startLabel;
        Button _startBtn;
        int _seed = 1;
        bool _payoutHandled;

        public PartyArcadeGame Game => _game;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _scoreText = FindChildComponent<Text>("m_rect_Card/m_text_Score");
            _comboText = FindChildComponent<Text>("m_rect_Card/m_text_Combo");
            _timerText = FindChildComponent<Text>("m_rect_Card/m_text_Timer");
            _bestText = FindChildComponent<Text>("m_rect_Card/m_text_Best");
            _feedbackText = FindChildComponent<Text>("m_rect_Card/m_text_Feedback");
            _startBtn = FindChildComponent<Button>("m_rect_Card/m_btn_Start");
            _startLabel = FindChildComponent<Text>("m_rect_Card/m_btn_Start/m_text_Label");

            for (int i = 0; i < PartyArcadeGame.HoleCount; i++)
            {
                string p = "m_rect_Card/m_btn_Hole" + i;
                Button b = FindChildComponent<Button>(p);
                _holes[i] = new HoleRefs
                {
                    Btn = b,
                    Bg = b != null ? b.GetComponent<Image>() : null,
                    MoleBadge = FindChildComponent<Image>(p + "/m_img_Mole"),
                    MolePortrait = FindChildComponent<Image>(p + "/m_img_Mole/m_img_MolePortrait"),
                    MoleIcon = FindChildComponent<Text>(p + "/m_img_Mole/m_text_MoleIcon"),
                    MoleName = FindChildComponent<Text>(p + "/m_text_MoleName"),
                    PopDelta = FindChildComponent<Text>(p + "/m_text_PopDelta")
                };
            }

            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_img_Dim")?.onClick.AddListener(CloseWindow);
            FindChildComponent<Button>("m_rect_Card/m_btn_Close")?.onClick.AddListener(CloseWindow);
            _startBtn?.onClick.AddListener(StartNewRound);

            for (int i = 0; i < PartyArcadeGame.HoleCount; i++)
            {
                int idx = i;
                _holes[i].Btn?.onClick.AddListener(() => HitHole(idx));
            }
        }

        protected override void OnCreate()
        {
            StartNewRound();
        }

        public void OpenAndStart()
        {
            StartNewRound();
        }

        public void StartNewRound()
        {
            _seed = (_seed * 7 + Mathf.RoundToInt(Time.realtimeSinceStartup * 100f)) & 0x7FFF;
            if (_seed <= 0) _seed = 1;
            _payoutHandled = false;
            _game.Start(_seed);
            if (_feedbackText != null)
            {
                _feedbackText.color = PartyUIBuilder.InkSoft;
                _feedbackText.text = "快点冒出来的小萌宠，连击 3 次还有额外加分！";
                PartyUIBuilder.ApplyUnifiedTextShadow(_feedbackText);
            }
            PartyHud.PlaySound("start");
            RefreshUI();
        }

        public void HitHole(int index)
        {
            if (!_game.Running) return;
            if (!_game.HitHole(index, out ArcadeMoleKind kind, out int delta, out bool comboBonus))
            {
                PartyHud.PlaySound("click");
                return;
            }
            if (kind == ArcadeMoleKind.SleepyBee)
            {
                PartyHud.PlaySound("hit");
                if (_feedbackText != null)
                {
                    _feedbackText.color = PartyUIBuilder.Bad;
                    _feedbackText.text = "哎呀吵醒小蜜蜂啦！(" + delta + " 分)";
                    PartyUIBuilder.ApplyUnifiedTextShadow(_feedbackText);
                }
            }
            else if (kind == ArcadeMoleKind.GoldenPet)
            {
                PartyHud.PlaySound("coin");
                if (_feedbackText != null)
                {
                    _feedbackText.color = new Color(0.78f, 0.48f, 0.06f);
                    _feedbackText.text = comboBonus ? ("哇！抓到皇冠金宠大暴击 +" + delta + "！") : ("太棒啦！皇冠金宠 +" + delta + " 分！");
                    PartyUIBuilder.ApplyUnifiedTextShadow(_feedbackText);
                }
            }
            else
            {
                PartyHud.PlaySound("coin");
                if (_feedbackText != null)
                {
                    _feedbackText.color = new Color(0.12f, 0.56f, 0.26f);
                    _feedbackText.text = comboBonus ? ("超级连击 ×" + _game.Combo + "！+" + delta + " 分") : ("拍中可爱小萌宠！+" + delta + " 分");
                    PartyUIBuilder.ApplyUnifiedTextShadow(_feedbackText);
                }
            }
            RefreshUI();
        }

        public void AdvanceForTest(float dt)
        {
            _game.Tick(dt);
            CheckRoundFinish();
            RefreshUI();
        }

        protected override void OnUpdate()
        {
            if (!_game.Running) return;
            _game.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.08f));
            CheckRoundFinish();
            RefreshUI();
        }

        void CheckRoundFinish()
        {
            if (!_game.Finished || _payoutHandled) return;
            _payoutHandled = true;
            int reward = PartyArcadeGame.ComputeCoinReward(_game.Score);
            if (_game.Score > PartySettings.ArcadeBestScore)
                PartySettings.ArcadeBestScore = _game.Score;
            PartySettings.AddWalletCoins(reward);
            PartySettings.RecordQuestProgress(2, 1);

            PartyHud.PlaySound("start");
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            if (view != null && view.Alive && view.TryGetLocalActorPosition(out Vector3 lp))
            {
                view.Fx.Confetti(lp + Vector3.up * 1.4f);
                PartyHud.Current?.SpawnCoinRewardEffect(lp + Vector3.up * 1.2f, reward);
            }

            string summary = "挑战结束！得分 " + _game.Score + " · 最高连击 " + _game.MaxCombo + " · 赢取 +" + reward + " 金币！";
            if (_feedbackText != null)
            {
                _feedbackText.color = new Color(0.12f, 0.56f, 0.24f);
                _feedbackText.text = summary;
                PartyUIBuilder.ApplyUnifiedTextShadow(_feedbackText);
            }
            PartyHud.Current?.Toast(summary);
        }

        static Color GetPastelPetColor(int variant)
        {
            switch (Mathf.Abs(variant) % 6)
            {
                case 0: return new Color(0.96f, 0.44f, 0.62f, 1f);
                case 1: return new Color(0.26f, 0.72f, 0.98f, 1f);
                case 2: return new Color(0.24f, 0.80f, 0.66f, 1f);
                case 3: return new Color(0.64f, 0.50f, 0.96f, 1f);
                case 4: return new Color(0.98f, 0.56f, 0.24f, 1f);
                default: return new Color(0.84f, 0.38f, 0.78f, 1f);
            }
        }

        void RefreshUI()
        {
            if (_scoreText != null) _scoreText.text = "得分：" + _game.Score;
            if (_comboText != null) _comboText.text = "连击：" + _game.Combo;
            if (_timerText != null) _timerText.text = "剩余：" + _game.TimeLeft.ToString("0.0") + " 秒";
            if (_bestText != null) _bestText.text = "最高纪录：" + Mathf.Max(PartySettings.ArcadeBestScore, _game.Score);
            if (_startLabel != null) _startLabel.text = _game.Running ? "重新开始" : "再来一局";

            for (int i = 0; i < PartyArcadeGame.HoleCount; i++)
            {
                HoleRefs h = _holes[i];
                ArcadeHoleState st = _game.Holes[i];
                bool hasMole = st.Kind != ArcadeMoleKind.None;

                if (h.Bg != null)
                {
                    if (st.Kind == ArcadeMoleKind.GoldenPet) h.Bg.color = new Color(1.00f, 0.94f, 0.72f, 1f);
                    else if (st.Kind == ArcadeMoleKind.SleepyBee) h.Bg.color = new Color(1.00f, 0.86f, 0.86f, 1f);
                    else if (st.Kind == ArcadeMoleKind.CutePet) h.Bg.color = new Color(0.88f, 0.97f, 1.00f, 1f);
                    else h.Bg.color = new Color(0.91f, 0.96f, 0.88f, 1f);
                }

                if (h.MoleBadge != null)
                {
                    if (h.MoleBadge.gameObject.activeSelf != hasMole)
                        h.MoleBadge.gameObject.SetActive(hasMole);
                    if (hasMole)
                    {
                        float popScale = st.Whacked ? 0.82f : Mathf.Lerp(0.76f, 1.08f, Mathf.Clamp01(1f - Mathf.Abs(st.TimeLeft / Mathf.Max(0.1f, st.MaxTime) - 0.5f) * 1.4f));
                        h.MoleBadge.rectTransform.localScale = Vector3.one * popScale;
                        h.MoleBadge.color = st.Kind == ArcadeMoleKind.GoldenPet
                            ? new Color(1.00f, 0.74f, 0.14f, 1f)
                            : (st.Kind == ArcadeMoleKind.SleepyBee ? new Color(0.92f, 0.26f, 0.30f, 1f) : GetPastelPetColor(st.Variant));
                    }
                }

                if (hasMole)
                {
                    int v = Mathf.Clamp(st.Variant, 0, PartyArcadeGame.PetIcons.Length - 1);
                    if (h.MoleIcon != null) h.MoleIcon.text = PartyArcadeGame.PetIcons[v];
                    if (h.MolePortrait != null)
                    {
                        Sprite petSpr = PartyHud.Catalog?.GetSprite("arcade_pet_" + v);
                        bool hasSpr = petSpr != null;
                        if (h.MolePortrait.gameObject.activeSelf != hasSpr) h.MolePortrait.gameObject.SetActive(hasSpr);
                        if (hasSpr)
                        {
                            h.MolePortrait.sprite = petSpr;
                            h.MolePortrait.color = Color.white;
                            h.MolePortrait.preserveAspect = true;
                        }
                    }
                }

                if (h.MoleName != null)
                {
                    if (st.Kind == ArcadeMoleKind.GoldenPet) h.MoleName.text = "皇冠金宠 +25";
                    else if (st.Kind == ArcadeMoleKind.SleepyBee) h.MoleName.text = "别点小蜜蜂!";
                    else if (st.Kind == ArcadeMoleKind.CutePet) h.MoleName.text = "快拍我 +10";
                    else h.MoleName.text = "草丛洞穴";
                }

                if (h.PopDelta != null)
                {
                    bool showDelta = st.FeedbackTimer > 0f && !string.IsNullOrEmpty(st.FeedbackText);
                    if (h.PopDelta.gameObject.activeSelf != showDelta) h.PopDelta.gameObject.SetActive(showDelta);
                    if (showDelta)
                    {
                        h.PopDelta.text = st.FeedbackText;
                        h.PopDelta.color = st.FeedbackText.Contains("-") ? PartyUIBuilder.Bad : new Color(0.12f, 0.56f, 0.26f);
                        PartyUIBuilder.ApplyUnifiedTextShadow(h.PopDelta);
                    }
                }
            }
        }

        void CloseWindow()
        {
            PartyHud.PlaySound("close");
            PartyHud.Current?.ShowArcade(false);
        }
    }
}
