using System.Text;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 小游戏窗口：顶部横幅、计时条、比分，中间的倒计时大字，以及结算领奖台。
    /// </summary>
    [Window(UILayer.UI, "MiniGameUI")]
    public class MiniGameUI : UIWindow
    {
        Text _bannerText, _scoreText, _countdownText;
        Image _timerFill;
        RectTransform _bannerRect, _timerBar, _scoreRect;
        GameObject _bannerPanel, _countdownObject, _scoreBg;
        readonly StringBuilder _builder = new StringBuilder();
        float _countdownPulse, _scorePunch, _goTimer;
        int _lastCountdownNumber = -1, _lastMyScore;
        RectTransform _layoutBanner;
        bool _photoHidden;

        public RectTransform ScoreRect => _scoreRect;
        public RectTransform LayoutBanner => _layoutBanner;

        public static string ModeName(PartyMiniGameMode m)
        {
            switch (m)
            {
                case PartyMiniGameMode.CrownHold: return "皇冠争夺战";
                case PartyMiniGameMode.ColorTurf: return "彩虹抢地盘";
                default: return "抢金币";
            }
        }

        public static string ScoreUnit(PartyMiniGameMode m)
        {
            switch (m)
            {
                case PartyMiniGameMode.CrownHold: return "分";
                case PartyMiniGameMode.ColorTurf: return "格";
                default: return "枚金币";
            }
        }

        public static string ModeRuleHint(PartyMiniGameMode m)
        {
            switch (m)
            {
                case PartyMiniGameMode.CrownHold: return "夺取并守住星光皇冠，每秒记 1 分！冲撞/抓举可抢夺";
                case PartyMiniGameMode.ColorTurf: return "踩亮并占领更多彩虹方格，最终占地最多者获胜！";
                default: return "拾取沙地金币累计积分";
            }
        }
        /// <summary>自己的分刚涨（结算前清零）。</summary>
        public float ScorePunch { set => _scorePunch = Mathf.Max(_scorePunch, value); }
        /// <summary>“开始！”字样的剩余显示时间。</summary>
        public float GoTimer { set => _goTimer = value; }

        public void SetPhotoHidden(bool hidden)
        {
            _photoHidden = hidden;
            if (hidden)
            {
                if (_bannerPanel != null) _bannerPanel.SetActive(false);
                if (_timerBar != null) _timerBar.gameObject.SetActive(false);
                if (_scoreBg != null) _scoreBg.SetActive(false);
                if (_scoreRect != null) _scoreRect.gameObject.SetActive(false);
                if (_countdownObject != null) _countdownObject.SetActive(false);
            }
        }

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _bannerRect = (RectTransform)FindChild("m_go_GameBanner");
            _bannerPanel = _bannerRect.gameObject;
            _bannerText = FindChildComponent<Text>("m_go_GameBanner/m_text_Banner");
            _timerBar = (RectTransform)FindChild("m_go_GameBanner/m_go_TimerBar");
            _timerFill = FindChildComponent<Image>("m_go_GameBanner/m_go_TimerBar/m_img_TimerFill");
            _scoreBg = FindChild("m_go_ScoreBg")?.gameObject;
            _scoreRect = (RectTransform)FindChild("m_text_Score");
            _scoreText = _scoreRect.GetComponent<Text>();
            _countdownObject = FindChild("m_go_Countdown").gameObject;
            _countdownText = _countdownObject.GetComponent<Text>();
            _layoutBanner = _bannerRect;
            PartyUIBuilder.AttachPop(rectTransform, "m_go_GameBanner");
        }

        protected override void OnCreate()
        {
            _bannerPanel.SetActive(false);
            _timerBar.gameObject.SetActive(false);
            if (_scoreBg != null) _scoreBg.SetActive(false);
            _countdownObject.SetActive(false);
        }

        /// <summary>每帧刷新小游戏相关 UI。</summary>
        public void RefreshGame(PartyClient client, PartyWorldView view, float dt)
        {
            PartySim sim = client.Sim;
            int rate = sim.Rules.TickRate;
            PartyPlayer me = sim.GetPlayer(client.PlayerId);
            bool inArena = sim.Physics.IsInside(PartyLevel.ArenaTrigger, client.PlayerId);
            bool showBanner = false, showTimer = false;
            int countdownNumber = -1;
            _bannerText.color = Color.white;
            _bannerRect.localScale = Vector3.one * Mathf.Max(1f, _bannerRect.localScale.x - dt * 1.5f);
            string score = "";

            string modeName = ModeName(sim.CurrentMode);

            switch (sim.Phase)
            {
                case PartyGamePhase.Idle:
                    if (sim.PhaseTimer > 0)
                    {
                        showBanner = inArena;
                        _bannerText.text = "本轮休整中，" + (sim.PhaseTimer / rate + 1) + " 秒后开启【" + modeName + "】";
                    }
                    else
                    {
                        showBanner = sim.CountInArena() > 0 || inArena;
                        _bannerText.text = inArena
                            ? "当前玩法【" + modeName + "】· 再来 " + Mathf.Max(0, sim.Rules.MinPlayersToStart - sim.CountInArena()) + " 人开赛（F/M 切换玩法）"
                            : "有人在沙地等你玩【" + modeName + "】";
                    }
                    break;
                case PartyGamePhase.Countdown:
                    showBanner = true;
                    _bannerText.text = modeName + " 即将开始";
                    score = inArena ? ModeRuleHint(sim.CurrentMode) : "想参加就快走进东南角沙地";
                    countdownNumber = sim.PhaseTimer / rate + 1;
                    break;
                case PartyGamePhase.Playing:
                    showBanner = true;
                    showTimer = true;
                    int seconds = sim.PhaseTimer / rate + 1;
                    bool hurry = seconds <= 10;
                    _bannerText.text = modeName + "　剩 " + seconds + " 秒";
                    _bannerText.color = hurry ? new Color(1f, 0.93f, 0.6f) : Color.white;
                    if (hurry && sim.PhaseTimer % rate == rate - 1) _bannerRect.localScale = Vector3.one * 1.12f;
                    _timerFill.color = hurry ? PartyUIBuilder.Bad : Color.white;
                    ((RectTransform)_timerFill.transform).sizeDelta = new Vector2(420f * Mathf.Clamp01(sim.PhaseTimer / (float)sim.Rules.PlayTicks), 14f);
                    _builder.Length = 0;
                    for (int i = 0; i < sim.Players.Count; i++)
                    {
                        PartyPlayer p = sim.Players[i];
                        if (!p.InGame) continue;
                        if (_builder.Length > 0) _builder.Append("　");
                        _builder.Append("<color=#").Append(PartyUIBuilder.Hex(p.Id == client.PlayerId ? PartyUIBuilder.Gold : view.ColorFor(p.Id))).Append('>');
                        _builder.Append(p.Id == client.PlayerId ? "<b>" : "").Append(client.NameOf(p.Id)).Append(' ').Append(p.Score).Append(p.Id == client.PlayerId ? "</b>" : "").Append("</color>");
                    }
                    if (sim.CurrentMode == PartyMiniGameMode.CrownHold && sim.CrownHolderId != 0)
                        _builder.Append("　★持冠: ").Append(client.NameOf(sim.CrownHolderId));
                    if (me != null && !me.InGame) _builder.Append("　（走进沙地即可加入）");
                    score = _builder.ToString();
                    if (me != null && me.Score != _lastMyScore)
                    {
                        _lastMyScore = me.Score;
                        _scorePunch = Mathf.Max(_scorePunch, 0.6f);
                    }
                    break;
                case PartyGamePhase.Results:
                    _lastMyScore = 0;
                    if (inArena && sim.Config.ShowResults == 0)
                    {
                        showBanner = true;
                        int nextSecs = (sim.PhaseTimer + sim.Rules.IdleCooldownTicks) / rate + 1;
                        _bannerText.text = modeName + "结束！" + nextSecs + " 秒后开启下一轮";
                    }
                    break;
            }

            if (_bannerPanel.activeSelf != showBanner) _bannerPanel.SetActive(showBanner);
            if (_timerBar.gameObject.activeSelf != showTimer) _timerBar.gameObject.SetActive(showTimer);
            bool showScore = !string.IsNullOrEmpty(score);
            if (_scoreBg != null && _scoreBg.activeSelf != showScore) _scoreBg.SetActive(showScore);
            if (_scoreRect != null && _scoreRect.gameObject.activeSelf != showScore) _scoreRect.gameObject.SetActive(showScore);
            if (_scoreText.text != score) _scoreText.text = score;
            if (showScore && _scoreRect != null)
            {
                float w = Mathf.Clamp(_scoreText.preferredWidth + 48f, 600f, 1080f);
                _scoreRect.sizeDelta = new Vector2(w - 20f, _scoreRect.sizeDelta.y);
                if (_scoreBg != null)
                {
                    var bgRect = (RectTransform)_scoreBg.transform;
                    bgRect.sizeDelta = new Vector2(w, bgRect.sizeDelta.y);
                }
            }
            _scorePunch = Mathf.MoveTowards(_scorePunch, 0f, dt * 3f);
            _scoreRect.localScale = Vector3.one * (1f + _scorePunch * 0.25f);

            // 中间的倒计时大字：5、4、3、2、1，然后“开始！”
            _goTimer -= dt;
            if (countdownNumber != _lastCountdownNumber)
            {
                _lastCountdownNumber = countdownNumber;
                _countdownPulse = 1f;
            }
            bool showCount = (countdownNumber > 0 || _goTimer > 0f) && (view == null || !view.Aerial.Active);
            if (_countdownObject.activeSelf != showCount) _countdownObject.SetActive(showCount);
            if (showCount)
            {
                _countdownPulse = Mathf.MoveTowards(_countdownPulse, 0f, dt * 2.2f);
                bool go = countdownNumber <= 0;
                _countdownText.text = go ? "开始！" : countdownNumber.ToString();
                Font numberFont = PartyHud.Catalog != null ? PartyHud.Catalog.numberFont : null;
                _countdownText.font = !go && numberFont != null ? numberFont : PartyHud.UIFont;
                _countdownText.fontSize = go ? 150 : 200;
                _countdownText.color = go ? PartyUIBuilder.Gold : (countdownNumber <= 3 ? new Color(1f, 0.6f, 0.4f) : Color.white);
                _countdownObject.transform.localScale = Vector3.one * (1f + _countdownPulse * 0.6f);
            }
            bool suppressPlazaBanner = false;
            if (view != null)
            {
                if (view.VehicleDriveActive || view.SprintBannerVisible) suppressPlazaBanner = true;
                else if (!inArena && (me == null || !me.InGame) && view.TryGetActorPosition(client.PlayerId, out Vector3 myWPos))
                    suppressPlazaBanner = myWPos.x < -25f && (myWPos.z < -25f || myWPos.z > 25f);
            }
            if (_photoHidden || suppressPlazaBanner || (PartyHud.Current != null && (PartyHud.Current.MenuOpen || PartyHud.Current.BigMapOpen)))
            {
                if (_bannerPanel.activeSelf) _bannerPanel.SetActive(false);
                if (_timerBar.gameObject.activeSelf) _timerBar.gameObject.SetActive(false);
                if (_scoreBg != null && _scoreBg.activeSelf) _scoreBg.SetActive(false);
                if (_scoreRect != null && _scoreRect.gameObject.activeSelf) _scoreRect.gameObject.SetActive(false);
                if (_countdownObject.activeSelf) _countdownObject.SetActive(false);
            }
        }

    }
}
