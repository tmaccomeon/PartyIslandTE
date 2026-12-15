using System.Collections.Generic;
using GameLogic;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 角落小地图与全岛大地图（M 键或点击切换）。只读逻辑位置和世界朝向。
    /// </summary>
    [Window(UILayer.UI, "MinimapUI")]
    public class MinimapUI : UIWindow
    {
        public const float MiniViewportW = 200f;
        public const float MiniViewportH = 128f;
        public const float MiniMapW = 520f;
        public const float BigMapW = 640f;

        RectTransform _miniPanel, _miniMap, _miniArrow, _miniDots;
        RectTransform _bigPanel, _bigMap, _bigArrow, _bigDots;
        readonly Image[] _warpBtnImgs = new Image[7];
        int _lastHighlightedIsland = -1;
        readonly List<Image> _miniDotPool = new List<Image>();
        readonly List<Image> _bigDotPool = new List<Image>();

        public RectTransform LayoutPanel => _miniPanel;
        public bool BigMapOpen => _bigPanel != null && _bigPanel.gameObject.activeSelf;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _miniPanel = (RectTransform)FindChild("m_go_MiniPanel");
            _miniMap = (RectTransform)FindChild("m_go_MiniPanel/m_go_MiniViewport/m_go_MiniMap");
            _miniDots = (RectTransform)FindChild("m_go_MiniPanel/m_go_MiniViewport/m_go_MiniMap/m_go_MiniDots");
            _miniArrow = (RectTransform)FindChild("m_go_MiniPanel/m_go_MiniViewport/m_go_MiniMap/m_img_MiniArrow");

            _bigPanel = (RectTransform)FindChild("m_go_BigPanel");
            _bigMap = (RectTransform)FindChild("m_go_BigPanel/m_rect_Card/m_go_BigMap");
            _bigDots = (RectTransform)FindChild("m_go_BigPanel/m_rect_Card/m_go_BigMap/m_go_BigDots");
            _bigArrow = (RectTransform)FindChild("m_go_BigPanel/m_rect_Card/m_go_BigMap/m_img_BigArrow");
            for (int i = 0; i < _warpBtnImgs.Length; i++)
                _warpBtnImgs[i] = FindChildComponent<Image>("m_go_BigPanel/m_rect_Card/m_btn_Warp" + (i + 1));
            PartyUIBuilder.AttachPop(rectTransform, "m_go_BigPanel/m_rect_Card");
            PartyUIBuilder.AttachButtonFx(rectTransform);
        }

        protected override void OnCreate()
        {
            if (_bigPanel != null) _bigPanel.gameObject.SetActive(false);
            if (PlatformProfiles.Current.UseTouchControls)
            {
                if (gameObject.GetComponent<SafeAreaFitter>() == null)
                    gameObject.AddComponent<SafeAreaFitter>();
                var miniHint = FindChildComponent<Text>("m_go_MiniPanel/m_text_MiniHint");
                if (miniHint != null) miniHint.text = "大地图";
                var bigTitle = FindChildComponent<Text>("m_go_BigPanel/m_rect_Card/m_text_Title");
                if (bigTitle != null) bigTitle.text = "派对小岛 · 七岛全览图（点击空处关闭）";
            }
        }

        protected override void RegisterEvent()
        {
            Button miniBtn = FindChildComponent<Button>("m_go_MiniPanel");
            if (miniBtn != null) miniBtn.onClick.AddListener(() => { PartyHud.PlaySound("click"); ToggleBigMap(); });
            Button bigBg = FindChildComponent<Button>("m_go_BigPanel/m_img_BigDim");
            if (bigBg != null) bigBg.onClick.AddListener(() => { PartyHud.PlaySound("close"); SetBigMap(false); });
            Button bigClose = FindChildComponent<Button>("m_go_BigPanel/m_rect_Card/m_btn_BigClose");
            if (bigClose != null) bigClose.onClick.AddListener(() => { PartyHud.PlaySound("close"); SetBigMap(false); });
            for (int i = 1; i <= 7; i++)
            {
                byte islandIdx = (byte)i;
                Button warpBtn = FindChildComponent<Button>("m_go_BigPanel/m_rect_Card/m_btn_Warp" + i);
                if (warpBtn != null)
                {
                    warpBtn.onClick.AddListener(() =>
                    {
                        PartyHud.PlaySound("spring");
                        SetBigMap(false);
                        PartyHud.Current?.RequestWarp(islandIdx);
                    });
                }
            }
        }

        public void ToggleBigMap() => SetBigMap(!BigMapOpen);

        public void SetBigMap(bool open)
        {
            if (_bigPanel != null && _bigPanel.gameObject.activeSelf != open)
                _bigPanel.gameObject.SetActive(open);
        }

        public void SetPhotoHidden(bool hidden)
        {
            if (_miniPanel != null && _miniPanel.gameObject.activeSelf == hidden)
                _miniPanel.gameObject.SetActive(!hidden);
        }

        public void Refresh(PartyClient client, PartyWorldView view)
        {
            if (client == null || view == null || _miniMap == null) return;
            PartySim sim = client.Sim;
            if (!view.TryGetActorPosition(client.PlayerId, out Vector3 me)) me = Vector3.zero;

            ParkMinimapMath.MiniMapOffset(me.x, me.z, MiniMapW, MiniViewportW, MiniViewportH, out float ox, out float oy);
            _miniMap.anchoredPosition = new Vector2(ox, oy);

            PartyPlayer local = sim.GetPlayer(client.PlayerId);
            float yaw = 0f;
            if (local != null)
            {
                float fx = local.FacingX.ToFloat();
                float fz = local.FacingZ.ToFloat();
                if (fx * fx + fz * fz > 1e-6f) yaw = Mathf.Atan2(fx, fz) * Mathf.Rad2Deg;
            }
            float rot = ParkMinimapMath.ArrowRotation(yaw);

            ParkMinimapMath.WorldToMap(me.x, me.z, MiniMapW, out float ax, out float ay);
            _miniArrow.anchoredPosition = new Vector2(ax, ay);
            _miniArrow.localEulerAngles = new Vector3(0f, 0f, rot);

            bool showBig = BigMapOpen;
            if (showBig && _bigArrow != null)
            {
                ParkMinimapMath.WorldToMap(me.x, me.z, BigMapW, out float bx, out float by);
                _bigArrow.anchoredPosition = new Vector2(bx, by);
                _bigArrow.localEulerAngles = new Vector3(0f, 0f, rot);

                int curIsland = DetectIsland(me.x, me.z);
                if (curIsland != _lastHighlightedIsland)
                {
                    _lastHighlightedIsland = curIsland;
                    for (int i = 0; i < _warpBtnImgs.Length; i++)
                        if (_warpBtnImgs[i] != null) PartyUIBuilder.SetButtonSprite(_warpBtnImgs[i], (i + 1) == curIsland ? "button" : "button_grey");
                }
            }

            UpdateDots(_miniDots, _miniDotPool, MiniMapW, 8f, sim, view, client.PlayerId);
            if (showBig && _bigDots != null) UpdateDots(_bigDots, _bigDotPool, BigMapW, 16f, sim, view, client.PlayerId);
        }

        static int DetectIsland(float x, float z)
        {
            if (x <= -24f && z >= 26f) return 7; // 极速赛车岛
            if (x >= 28f && z <= -22f) return 6; // 梦幻家园
            if (z <= -20f && x > -24f && x < 28f) return 5; // 南商场岛
            if (z >= 24f && x > -24f && x < 28f) return 4; // 北天空岛
            if (x <= -22f && z > -22f && z < 24f) return 3; // 西海滨岛
            if (x >= 26f && z > -22f && z < 26f) return 2; // 东游乐园
            return 1; // 主城广场
        }

        static void UpdateDots(RectTransform layer, List<Image> pool, float mapW, float size, PartySim sim, PartyWorldView view, int localId)
        {
            if (layer == null) return;
            int used = 0;
            IReadOnlyList<PartyPlayer> players = sim.Players;
            for (int i = 0; i < players.Count; i++)
            {
                PartyPlayer p = players[i];
                if (p.Id == localId) continue;
                FixBody body = sim.Physics.GetBody(p.Id);
                if (body == null) continue;
                Image dot = EnsureDot(layer, pool, used, size);
                used++;
                if (!view.TryGetActorPosition(p.Id, out Vector3 actorPos))
                    actorPos = new Vector3(body.Position.X.ToFloat(), 0f, body.Position.Z.ToFloat());
                ParkMinimapMath.WorldToMap(actorPos.x, actorPos.z, mapW, out float dx, out float dy);
                dot.rectTransform.anchoredPosition = new Vector2(dx, dy);
                dot.color = view.ColorFor(p.Id);
                dot.gameObject.SetActive(true);
            }
            for (int i = used; i < pool.Count; i++)
                pool[i].gameObject.SetActive(false);
        }

        static Image EnsureDot(Transform layer, List<Image> pool, int index, float size)
        {
            while (pool.Count <= index)
            {
                Image img = PartyUIBuilder.Icon(PartyHud.Catalog, "Dot_" + pool.Count, layer, "round", PartyUIBuilder.CC, Vector2.zero, size, Color.white);
                if (size >= 12f)
                {
                    var outline = img.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.06f, 0.12f, 0.24f, 0.95f);
                    outline.effectDistance = new Vector2(1.5f, -1.5f);
                }
                pool.Add(img);
            }
            return pool[index];
        }
    }
}
