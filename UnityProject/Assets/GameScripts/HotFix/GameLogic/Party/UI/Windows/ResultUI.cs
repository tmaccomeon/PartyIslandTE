using System.Text;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 结算窗口：一局抢金币结束后的领奖台和名次列表。结算阶段由 PartyHud 驱动显隐。
    /// </summary>
    [Window(UILayer.Top, "ResultUI")]
    public class ResultUI : UIWindow
    {
        GameObject _card;
        Text _resultTitle, _resultList, _resultFooter;
        readonly RectTransform[] _podiumBars = new RectTransform[3];
        readonly Text[] _podiumNames = new Text[3], _podiumScores = new Text[3];
        readonly Image[] _podiumImages = new Image[3];
        readonly StringBuilder _builder = new StringBuilder();

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _card = FindChild("m_rect_Card").gameObject;
            _resultTitle = FindChildComponent<Text>("m_rect_Card/m_text_ResultTitle");
            _resultList = FindChildComponent<Text>("m_rect_Card/m_text_ResultList");
            _resultFooter = FindChildComponent<Text>("m_rect_Card/m_text_ResultFooter");
            for (int i = 0; i < 3; i++)
            {
                _podiumBars[i] = (RectTransform)FindChild("m_rect_Card/m_go_Podium" + (i + 1));
                _podiumImages[i] = _podiumBars[i].GetComponent<Image>();
                _podiumNames[i] = FindChildComponent<Text>("m_rect_Card/m_go_Podium" + (i + 1) + "/m_text_Name");
                _podiumScores[i] = FindChildComponent<Text>("m_rect_Card/m_go_Podium" + (i + 1) + "/m_text_Score");
            }
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void OnCreate()
        {
            _card.SetActive(false);
        }

        /// <summary>结算阶段每帧刷新；非结算阶段传 false 收起。</summary>
        public void RefreshResult(PartyClient client, PartyWorldView view, bool show, int secondsLeft)
        {
            if (_card.activeSelf != show) _card.SetActive(show);
            if (!show) return;
            PartySim sim = client.Sim;
            string unit = MiniGameUI.ScoreUnit(sim.CurrentMode);
            string modeName = MiniGameUI.ModeName(sim.CurrentMode);
            int myRank = -1;
            for (int i = 0; i < sim.Ranking.Count; i++)
                if (sim.Ranking[i].PlayerId == client.PlayerId) myRank = i;
            for (int i = 0; i < 3; i++)
            {
                bool has = i < sim.Ranking.Count;
                if (_podiumBars[i].gameObject.activeSelf != has) _podiumBars[i].gameObject.SetActive(has);
                if (!has) continue;
                PartyRank rank = sim.Ranking[i];
                bool mine = rank.PlayerId == client.PlayerId;
                _podiumImages[i].color = view.ColorFor(rank.PlayerId);
                _podiumNames[i].text = client.NameOf(rank.PlayerId) + (mine ? "（你）" : "");
                _podiumNames[i].color = mine ? new Color(0.76f, 0.44f, 0.08f) : PartyUIBuilder.Ink;
                PartyUIBuilder.ApplyUnifiedTextShadow(_podiumNames[i]);
                _podiumScores[i].text = rank.Score + " " + unit;
            }
            _builder.Length = 0;
            for (int i = 3; i < sim.Ranking.Count && i < 7; i++)
            {
                PartyRank rank = sim.Ranking[i];
                bool mine = rank.PlayerId == client.PlayerId;
                if (i > 3) _builder.Append("　　");
                _builder.Append(mine ? "<color=#e68a00>" : "").Append("第 ").Append(i + 1).Append(" 名 ").Append(client.NameOf(rank.PlayerId)).Append(' ').Append(rank.Score).Append(' ').Append(unit);
                _builder.Append(mine ? "</color>" : "");
            }
            _resultList.text = _builder.ToString();
            _resultTitle.text = modeName + " · " + (myRank == 0 ? "你是冠军！" : "本局排名");
            _resultFooter.text = (myRank >= 0 ? "你是第 " + (myRank + 1) + " 名　·　" : "这局你在观战　·　") + secondsLeft + " 秒后回到主城";
        }
    }
}
