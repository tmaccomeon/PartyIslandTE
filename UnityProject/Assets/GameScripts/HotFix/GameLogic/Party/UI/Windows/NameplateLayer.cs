using System.Collections.Generic;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 名字牌层（Bottom 层窗口）：每个玩家头顶的名字牌、聊天气泡，以及“+1”“好！”这类世界飘字和飞向计分的金币。
    /// 决定：做成 Bottom 层的 UIWindow（屏幕空间叠加画布），由 PartyHud 每帧喂数据；
    /// 不造世界空间 Canvas，因为原版就是屏幕空间跟随实现，保持一致。
    /// </summary>
    [Window(UILayer.Bottom, "NameplateLayer")]
    public class NameplateLayer : UIWindow
    {
        sealed class Plate
        {
            public RectTransform Root;
            public Text Name;
            public Image Dot;
            public GameObject Bubble, Me;
            public Text BubbleText;
            public float BubbleUntil;
        }

        sealed class Popup
        {
            public RectTransform Root;
            public Text Label;
            public CanvasGroup Group;
            public Vector3 World;
            public float Age, Life;
            public Color Color;
        }

        sealed class PetPlate
        {
            public RectTransform Root;
            public Text Name;
            public Image Bg, Dot;
        }

        RectTransform _plateLayer, _popupLayer;
        Camera _uiCamera;
        int _uiLayer;
        readonly Dictionary<int, Plate> _plates = new Dictionary<int, Plate>();
        readonly Dictionary<int, PetPlate> _petPlates = new Dictionary<int, PetPlate>();
        readonly List<Popup> _popups = new List<Popup>();
        readonly List<RectTransform> _flyingCoins = new List<RectTransform>();
        readonly List<Vector2> _flyingFrom = new List<Vector2>();
        readonly List<float> _flyingAge = new List<float>();
        readonly List<int> _scratch = new List<int>();

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _plateLayer = (RectTransform)FindChild("m_go_Plates");
            _popupLayer = (RectTransform)FindChild("m_go_Popups");
            _uiLayer = gameObject.layer;
        }

        protected override void OnCreate()
        {
            Canvas rootCanvas = Canvas != null ? Canvas.rootCanvas : null;
            _uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        /// <summary>这个玩家发了言：聊天行之外，头顶再冒个气泡。</summary>
        public void AddChatBubble(int playerId, string text)
        {
            if (_plates.TryGetValue(playerId, out Plate plate))
            {
                plate.BubbleText.text = text;
                plate.Bubble.SetActive(false);
                plate.Bubble.SetActive(true);
                plate.BubbleUntil = Time.unscaledTime + 4.5f;
            }
        }

        public void ShowNpcGreeting(int playerId, string text) => AddChatBubble(playerId, text);

        public void SpawnCoinRewardEffect(Vector3 worldPos, int coins, PartyWorldView view)
        {
            AddPopup("+" + coins + " 币", worldPos + Vector3.up * 0.95f, PartyUIBuilder.Gold, 36, 1.15f);
            if (view == null || view.Camera == null || _popupLayer == null) return;
            Vector3 screen = view.Camera.WorldToScreenPoint(worldPos + Vector3.up * 0.65f);
            if (screen.z <= 0.5f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupLayer, screen, _uiCamera, out Vector2 fromLocal)) return;
            int count = Mathf.Clamp(coins / 3 + 1, 2, 6);
            for (int i = 0; i < count; i++)
            {
                RectTransform coin = PartyUIBuilder.Box("FlyingCoin", _popupLayer, PartyUIBuilder.CC, PartyUIBuilder.CC, Vector2.zero, new Vector2(40f, 40f));
                PartyUIBuilder.Sprite(PartyHud.Catalog, coin, "icon_coin", Color.white, false).raycastTarget = false;
                SetLayerRecursive(coin.gameObject, _uiLayer);
                Vector2 scatter = new Vector2((i - (count - 1) * 0.5f) * 26f, (i % 2 == 0 ? 14f : -10f));
                coin.anchoredPosition = fromLocal + scatter;
                _flyingCoins.Add(coin);
                _flyingFrom.Add(fromLocal + scatter);
                _flyingAge.Add(-0.06f * i);
            }
        }

        void AddPopup(string text, Vector3 world, Color color, int size, float life)
        {
            var popup = new Popup { Root = PartyUIBuilder.Box("Popup", _popupLayer, PartyUIBuilder.CC, PartyUIBuilder.CC, Vector2.zero, new Vector2(200f, 60f)), World = world, Life = life, Color = color };
            popup.Group = popup.Root.gameObject.AddComponent<CanvasGroup>();
            popup.Label = PartyUIBuilder.MakeText(PartyHud.UIFont, PartyUIBuilder.Stretch("Text", popup.Root), text, size, TextAnchor.MiddleCenter, color, true);
            PartyUIBuilder.ApplyUnifiedTextShadow(popup.Label);
            SetLayerRecursive(popup.Root.gameObject, _uiLayer);
            _popups.Add(popup);
        }

        public void AddPetPopup(Vector3 world, string text, Color color) => AddPopup(text, world, color, 28, 1.1f);

        /// <summary>用导入的表情贴图做头顶表情弹泡，表情本体保持清晰，文字符号只作旧资源缺失时的兜底。</summary>
        void AddSpritePopup(string spriteName, Vector3 world, float life)
        {
            var popup = new Popup { Root = PartyUIBuilder.Box("EmotePopup", _popupLayer, PartyUIBuilder.CC, PartyUIBuilder.CC, Vector2.zero, new Vector2(96f, 96f)), World = world, Life = life, Color = Color.white };
            popup.Group = popup.Root.gameObject.AddComponent<CanvasGroup>();
            Image back = PartyUIBuilder.Sprite(PartyHud.Catalog, popup.Root, "round", new Color(1f, 1f, 1f, 0.88f), false);
            back.raycastTarget = false;
            RectTransform iconRect = PartyUIBuilder.Box("Icon", popup.Root, PartyUIBuilder.CC, PartyUIBuilder.CC, Vector2.zero, new Vector2(82f, 82f));
            PartyUIBuilder.Icon(PartyHud.Catalog, "m_img_Emote", iconRect, spriteName, PartyUIBuilder.CC, Vector2.zero, 78f, Color.white);
            SetLayerRecursive(popup.Root.gameObject, _uiLayer);
            _popups.Add(popup);
        }

        /// <summary>逻辑里发生的事：捡到金币冒“+1”，做表情时头顶冒一个符号。</summary>
        public void HandleWorldEvent(PartyEvent e, Vector3 at, PartyClient client, PartyWorldView view)
        {
            if (e.Kind == PartyEventKind.Coin)
            {
                bool mine = e.A == client.PlayerId;
                AddPopup("+1", at + Vector3.up * 0.6f, mine ? PartyUIBuilder.Gold : view.ColorFor(e.A), mine ? 44 : 30, 0.9f);
                if (mine)
                {
                    // 自己捡到的金币：一个小金币图标从捡到的地方飞向顶部的计分
                    Vector3 screen = view.Camera.WorldToScreenPoint(at);
                    if (screen.z > 0.5f)
                    {
                        RectTransform coin = PartyUIBuilder.Box("FlyingCoin", _popupLayer, PartyUIBuilder.CC, PartyUIBuilder.CC, Vector2.zero, new Vector2(44f, 44f));
                        PartyUIBuilder.Sprite(PartyHud.Catalog, coin, "icon_coin", Color.white, false).raycastTarget = false;
                        SetLayerRecursive(coin.gameObject, _uiLayer);
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupLayer, screen, _uiCamera, out Vector2 fromLocal);
                        coin.anchoredPosition = fromLocal;
                        _flyingCoins.Add(coin);
                        _flyingFrom.Add(fromLocal);
                        _flyingAge.Add(0f);
                    }
                }
            }
            else if (e.Kind == PartyEventKind.Emote && e.B >= 1 && e.B <= PartyUIBuilder.EmoteMarks.Length)
            {
                string spriteName = "emote_" + e.B;
                if (view.Assets.GetSprite(spriteName) != null)
                    AddSpritePopup(spriteName, at + Vector3.up * 2.1f, 1.3f);
                else
                    AddPopup(PartyUIBuilder.EmoteMarks[e.B - 1], at + Vector3.up * 2.1f, Color.white, 34, 1.3f);
            }
            else if (e.Kind == PartyEventKind.Hit && (e.A == client.PlayerId || e.B == client.PlayerId))
                AddPopup(e.A == client.PlayerId ? "撞到了！" : "哎哟！", at + Vector3.up * 1.8f, e.A == client.PlayerId ? PartyUIBuilder.Gold : PartyUIBuilder.Bad, 30, 0.9f);
            else if (e.Kind == PartyEventKind.GameStart)
                PartyHud.Current?.NotifyGameStart();
            else if (e.Kind == PartyEventKind.ModeChanged)
                PartyHud.Current?.Toast("竞技场已切换为【" + MiniGameUI.ModeName((PartyMiniGameMode)e.B) + "】：" + MiniGameUI.ModeRuleHint((PartyMiniGameMode)e.B));
            else if (e.Kind == PartyEventKind.CrownPickup)
            {
                if (e.A != 0)
                {
                    bool mine = e.A == client.PlayerId;
                    AddPopup("夺得皇冠！", at + Vector3.up * 0.45f, mine ? PartyUIBuilder.Gold : view.ColorFor(e.A), mine ? 40 : 30, 1.0f);
                }
                else
                {
                    AddPopup("皇冠掉落！", at + Vector3.up * 0.5f, PartyUIBuilder.Bad, 30, 0.9f);
                }
            }
            else if (e.Kind == PartyEventKind.CrownPoint)
            {
                bool mine = e.A == client.PlayerId;
                AddPopup("+1 ★", at + Vector3.up * 0.45f, mine ? PartyUIBuilder.Gold : view.ColorFor(e.A), mine ? 42 : 30, 0.85f);
            }
            else if (e.Kind == PartyEventKind.GameEnd && e.A != 0 && client.Sim.Config.ShowResults == 0)
                PartyHud.Current?.AddSystemLine(client.Sim.CurrentMode == PartyMiniGameMode.CoinGrab
                    ? "本局 " + client.NameOf(e.A) + " 拿了最多金币"
                    : "本局【" + MiniGameUI.ModeName(client.Sim.CurrentMode) + "】" + client.NameOf(e.A) + " 获得第一名！");
        }

        Plate CreatePlate(int id)
        {
            var plate = new Plate { Root = PartyUIBuilder.Box("Plate " + id, _plateLayer, PartyUIBuilder.CC, PartyUIBuilder.BC, Vector2.zero, new Vector2(110f, 30f)) };
            PartyUIBuilder.BuildPlate(PartyHud.Catalog, PartyHud.UIFont, plate.Root, id);
            SetLayerRecursive(plate.Root.gameObject, _uiLayer);
            plate.Name = plate.Root.Find("m_text_Name").GetComponent<Text>();
            plate.Dot = plate.Root.Find("m_img_Dot").GetComponent<Image>();
            plate.Me = plate.Root.Find("m_text_Me").gameObject;
            plate.Bubble = plate.Root.Find("m_go_Bubble").gameObject;
            plate.BubbleText = plate.Bubble.transform.Find("m_text_BubbleText").GetComponent<Text>();
            _plates.Add(id, plate);
            return plate;
        }

        PetPlate CreatePetPlate(int ownerId)
        {
            var root = PartyUIBuilder.Box("PetPlate " + ownerId, _plateLayer, PartyUIBuilder.CC, PartyUIBuilder.BC, Vector2.zero, new Vector2(100f, 24f));
            Image bg = PartyUIBuilder.Sprite(PartyHud.Catalog, PartyUIBuilder.Stretch("m_img_Bg", root), "hud_pill", new Color(1f, 1f, 1f, 0.90f));
            bg.raycastTarget = false;
            Text name = PartyUIBuilder.MakeText(PartyHud.UIFont, PartyUIBuilder.Stretch("m_text_Name", root), "", 15, TextAnchor.MiddleCenter, PartyUIBuilder.Ivory, true);
            name.rectTransform.anchoredPosition = new Vector2(7f, 0f);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            PartyUIBuilder.ApplyUnifiedTextShadow(name);
            Image dot = PartyUIBuilder.Icon(PartyHud.Catalog, "m_img_Dot", root, "round", PartyUIBuilder.CC, Vector2.zero, 10f, Color.white);
            SetLayerRecursive(root.gameObject, _uiLayer);
            var petPlate = new PetPlate { Root = root, Name = name, Bg = bg, Dot = dot };
            _petPlates.Add(ownerId, petPlate);
            return petPlate;
        }

        public void SetPhotoHidden(bool hidden)
        {
            if (_plateLayer != null && _plateLayer.gameObject.activeSelf == hidden) _plateLayer.gameObject.SetActive(!hidden);
            if (_popupLayer != null && _popupLayer.gameObject.activeSelf == hidden) _popupLayer.gameObject.SetActive(!hidden);
        }

        public void RefreshPlates(PartyClient client, PartyWorldView view)
        {
            PartySim sim = client.Sim;
            _scratch.Clear();
            foreach (int id in _plates.Keys) _scratch.Add(id);
            for (int i = 0; i < sim.Players.Count; i++)
            {
                int id = sim.Players[i].Id;
                _scratch.Remove(id);
                if (!_plates.TryGetValue(id, out Plate plate)) plate = CreatePlate(id);
                bool mine = id == client.PlayerId;
                string name = client.NameOf(id);
                if (plate.Name.text != name) plate.Name.text = name;
                plate.Name.color = mine ? PartyUIBuilder.Gold : PartyUIBuilder.Ivory;
                plate.Dot.color = view.ColorFor(id);
                float nameW = plate.Name.preferredWidth;
                plate.Root.sizeDelta = new Vector2(Mathf.Clamp(nameW + 44f, 88f, 220f), 30f);
                plate.Dot.rectTransform.anchoredPosition = new Vector2(8f - nameW * 0.5f - 12f, 0f);
                if (plate.Me.activeSelf != mine) plate.Me.SetActive(mine);
                if (plate.Bubble.activeSelf && Time.unscaledTime > plate.BubbleUntil) plate.Bubble.SetActive(false);

                bool aerialHide = view.PhotoCameraActive || (view.Aerial.Active && (view.Aerial.PhotoMode || view.Camera.transform.position.y > 36f));
                bool povSelfHide = mine && (view.RidePov.Active || view.VehicleFirstPersonActive);
                Vector3 head = Vector3.zero;
                bool visible = !aerialHide && !povSelfHide && view.TryGetHeadPosition(id, out head);
                if (visible && sim.CurrentMode == PartyMiniGameMode.CrownHold && sim.Phase == PartyGamePhase.Playing && id == sim.CrownHolderId)
                    head.y += 0.56f;
                Vector3 screen = visible ? view.Camera.WorldToScreenPoint(head) : Vector3.zero;
                visible &= screen.z > 0.5f && screen.z < 70f;
                if (plate.Root.gameObject.activeSelf != visible) plate.Root.gameObject.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_plateLayer, screen, _uiCamera, out Vector2 localPos))
                    plate.Root.anchoredPosition = localPos;
            }
            for (int i = 0; i < _scratch.Count; i++)
            {
                UnityEngine.Object.Destroy(_plates[_scratch[i]].Root.gameObject);
                _plates.Remove(_scratch[i]);
            }

            // 宠物小名牌
            _scratch.Clear();
            foreach (int id in _petPlates.Keys) _scratch.Add(id);
            bool aerialAllHide = view.PhotoCameraActive || (view.Aerial.Active && (view.Aerial.PhotoMode || view.Camera.transform.position.y > 36f));
            for (int i = 0; i < sim.Players.Count; i++)
            {
                int id = sim.Players[i].Id;
                PartyPetInfo petInfo = client.PetOf(id);
                if (petInfo.Kind <= 0 || !view.TryGetPetHeadPosition(id, out Vector3 petHead)) continue;
                _scratch.Remove(id);
                if (!_petPlates.TryGetValue(id, out PetPlate petPlate)) petPlate = CreatePetPlate(id);
                string petName = PartyPet.DisplayName(in petInfo);
                if (petPlate.Name.text != petName) petPlate.Name.text = petName;
                Color petTint = PartyWorldView.PetCollarColors[PartyPet.ClampColor(petInfo.Color)];
                petPlate.Dot.color = petTint;
                petPlate.Bg.color = Color.Lerp(Color.white, petTint, 0.20f);
                float pw = petPlate.Name.preferredWidth;
                petPlate.Root.sizeDelta = new Vector2(Mathf.Clamp(pw + 34f, 68f, 165f), 24f);
                petPlate.Dot.rectTransform.anchoredPosition = new Vector2(7f - pw * 0.5f - 10f, 0f);
                Vector3 pScreen = view.Camera.WorldToScreenPoint(petHead);
                bool showPet = !aerialAllHide && pScreen.z > 0.5f && pScreen.z < 55f;
                if (petPlate.Root.gameObject.activeSelf != showPet) petPlate.Root.gameObject.SetActive(showPet);
                if (showPet && RectTransformUtility.ScreenPointToLocalPointInRectangle(_plateLayer, pScreen, _uiCamera, out Vector2 petLocalPos))
                    petPlate.Root.anchoredPosition = petLocalPos;
            }
            for (int i = 0; i < _scratch.Count; i++)
            {
                UnityEngine.Object.Destroy(_petPlates[_scratch[i]].Root.gameObject);
                _petPlates.Remove(_scratch[i]);
            }
        }

        public void RefreshPopups(PartyWorldView view, float dt)
        {
            RectTransform scoreRect = PartyHud.Current?.ScoreRect;
            Vector2 scoreTarget = Vector2.zero;
            bool hasScoreTarget = false;
            if (_flyingCoins.Count > 0 && scoreRect != null)
            {
                Vector2 scoreScreen = RectTransformUtility.WorldToScreenPoint(_uiCamera, scoreRect.position);
                hasScoreTarget = RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupLayer, scoreScreen, _uiCamera, out scoreTarget);
            }
            for (int i = _flyingCoins.Count - 1; i >= 0; i--)
            {
                _flyingAge[i] += dt / 0.55f;
                float t = _flyingAge[i];
                if (t < 0f) continue;
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(_flyingCoins[i].gameObject);
                    _flyingCoins.RemoveAt(i);
                    _flyingFrom.RemoveAt(i);
                    _flyingAge.RemoveAt(i);
                    if (PartyHud.Current != null) PartyHud.Current.ScorePunch = 1f;
                    continue;
                }
                float k = t * t;
                Vector2 to = hasScoreTarget ? scoreTarget : _flyingCoins[i].anchoredPosition;
                Vector2 p = Vector2.Lerp(_flyingFrom[i], to, k);
                p.y += Mathf.Sin(t * Mathf.PI) * 60f;
                _flyingCoins[i].anchoredPosition = p;
                _flyingCoins[i].localScale = Vector3.one * Mathf.Lerp(1.2f, 0.6f, k);
            }

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup popup = _popups[i];
                popup.Age += dt;
                float t = popup.Age / popup.Life;
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(popup.Root.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }
                Vector3 screen = view.Camera.WorldToScreenPoint(popup.World + Vector3.up * t * 1.4f);
                bool visible = screen.z > 0.5f;
                if (popup.Root.gameObject.activeSelf != visible) popup.Root.gameObject.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupLayer, screen, _uiCamera, out Vector2 localPos))
                    popup.Root.anchoredPosition = localPos;
                popup.Root.localScale = Vector3.one * (t < 0.15f ? Mathf.Lerp(0.4f, 1.25f, t / 0.15f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - 0.15f) / 0.2f)));
                float alpha = 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
                if (popup.Group != null) popup.Group.alpha = alpha;
                if (popup.Label != null)
                {
                    Color c = popup.Color;
                    c.a = alpha;
                    popup.Label.color = c;
                }
            }
        }
    }
}
