using System;
using LobbySync.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 按钮的手感：鼠标移上去放大一点并响一声，按下时缩一下。
    /// </summary>
    public class PartyButtonFx : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler,
        UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        public static Action<string> Sound;
        float target = 1f;
        bool down;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { target = 1.06f; Sound?.Invoke("hover"); }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { target = 1f; down = false; }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { down = true; }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { down = false; }
        void OnDisable() { transform.localScale = Vector3.one; target = 1f; down = false; }

        void Update()
        {
            float goal = down ? 0.95f : target;
            transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, goal, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
        }
    }

    /// <summary>面板出现时的弹出动效：从小一点放大到正常大小，带一点回弹。</summary>
    public class PartyPop : MonoBehaviour
    {
        public float Duration = 0.22f;
        float time;

        void OnEnable() { time = 0f; transform.localScale = Vector3.one * 0.85f; }

        void Update()
        {
            if (time >= Duration) return;
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / Duration);
            float back = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, back);
        }
    }

    /// <summary>
    /// 界面布局：派对小岛所有窗口的层级和样式都写在这里。
    /// 编辑器工具 PartyUIPrefabBuilder 调用这些方法生成带 m_ 前缀命名的 Prefab 存到 AssetRaw/UI；
    /// 运行时 UIWindow 按同样的节点名绑定，名字牌、飘字等动态节点也由这里现造。
    /// 布局以 1600×900 为基准，和存档版逐像素一致。
    /// </summary>
    public static class PartyUIBuilder
    {
        public const float ReferenceWidth = 1600f, ReferenceHeight = 900f;

        public static readonly string[] EmoteLabels = { "点头", "摇头", "坐下", "挥手" };
        public static readonly string[] EmoteMarks = { "好！", "不～", "zZ", "嗨！" };
        public static readonly string[] LookNames = PartyLook.Names;
        public static readonly Color Ink = new Color(0.13f, 0.2f, 0.29f), InkSoft = new Color(0.42f, 0.49f, 0.58f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.37f), Good = new Color(0.29f, 0.87f, 0.5f),
            Warn = new Color(1f, 0.79f, 0.24f), Bad = new Color(1f, 0.42f, 0.5f);

        public static readonly Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f), BL = new Vector2(0f, 0f),
            BR = new Vector2(1f, 0f), TC = new Vector2(0.5f, 1f), BC = new Vector2(0.5f, 0f), CC = new Vector2(0.5f, 0.5f),
            MR = new Vector2(1f, 0.5f);

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---- 搭界面的小工具 ----------------------------------------------

        /// <summary>热更程序集里的脚本序列化不进 Prefab：编辑器生成 Prefab 时跳过，运行时才真挂。</summary>
        static T Attach<T>(GameObject go) where T : Component
        {
            return Application.isPlaying ? go.AddComponent<T>() : null;
        }

        /// <summary>运行时给窗口里所有按钮补挂按钮动效（Prefab 里挂不了热更脚本）。</summary>
        public static void AttachButtonFx(Transform root)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                if (button.GetComponent<PartyButtonFx>() == null) button.gameObject.AddComponent<PartyButtonFx>();
        }

        /// <summary>Prefab 里烘的 PartyUIFont 是编辑器动态字体，打包后不可用；窗口绑定后统一换成运行时平台字体。</summary>
        public static void ApplyRuntimeFont(Transform root)
        {
            Font font = PartyHud.UIFont;
            if (font != null)
            {
                foreach (Text t in root.GetComponentsInChildren<Text>(true))
                    t.font = font;
            }
            PartyMobileUiScale.Apply(root);
        }

        /// <summary>运行时给指定节点补挂弹出动画。</summary>
        public static void AttachPop(Transform root, string path, float duration = -1f)
        {
            Transform t = root.Find(path);
            if (t == null) return;
            var pop = t.gameObject.AddComponent<PartyPop>();
            if (duration > 0f) pop.Duration = duration;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>按锚点和尺寸放一个矩形：anchor 是父物体上的参考点（0~1），pivot 是自身对齐点。</summary>
        public static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image Sprite(PartyCatalog assets, RectTransform rect, string sprite, Color color, bool sliced = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = assets.GetSprite(sprite);
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            return image;
        }

        public static Image Icon(PartyCatalog assets, string name, Transform parent, string sprite, Vector2 anchor, Vector2 position, float size, Color color)
        {
            Image image = Sprite(assets, Box(name, parent, anchor, anchor, position, new Vector2(size, size)), sprite, color, false);
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(Font font, string name, Transform parent, string text, int size, TextAnchor anchor, Color color, bool outline = false)
        {
            RectTransform rect = Stretch(name, parent);
            rect.offsetMin = new Vector2(16f, 10f);
            rect.offsetMax = new Vector2(-16f, -10f);
            return MakeText(font, rect, text, size, anchor, color, outline);
        }

        public static Text LabelAt(Font font, string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
            string text, int fontSize, TextAnchor align, Color color, bool outline = false) =>
            MakeText(font, Box(name, parent, anchor, pivot, position, size), text, fontSize, align, color, outline);

        public static Text MakeText(Font font, RectTransform rect, string text, int size, TextAnchor anchor, Color color, bool outline)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.alignment = anchor;
            label.color = color;
            label.text = text;
            label.lineSpacing = 1.15f;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (outline)
            {
                if (size <= 22)
                {
                    var s = rect.gameObject.AddComponent<Shadow>();
                    s.effectColor = new Color(0.05f, 0.12f, 0.24f, 0.72f);
                    s.effectDistance = new Vector2(0f, -1.5f);
                }
                else
                {
                    var o = rect.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0.06f, 0.14f, 0.28f, 0.78f);
                    o.effectDistance = new Vector2(1.2f, -1.2f);
                }
            }
            return label;
        }

        /// <summary>带手感和音效的按钮。点击回调在运行时由窗口绑定（生成 Prefab 时只搭结构）。</summary>
        public static Button MakeButton(PartyCatalog assets, RectTransform rect, string sprite, string text, int size, Font font)
        {
            Image image = Sprite(assets, rect, sprite, Color.white);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Sprite pressed = assets.GetSprite(sprite + "_pressed");
            if (pressed != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                SpriteState state = button.spriteState;
                state.pressedSprite = pressed;
                button.spriteState = state;
            }
            Attach<PartyButtonFx>(rect.gameObject);
            if (!string.IsNullOrEmpty(text))
            {
                bool isYellow = sprite == "button_yellow";
                Text label = Label(font, "m_text_Label", rect, text, size, TextAnchor.MiddleCenter,
                    isYellow ? new Color(0.18f, 0.14f, 0.08f) : Color.white, !isYellow);
                label.fontStyle = FontStyle.Bold;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = Mathf.Max(13, size - 6);
                label.resizeTextMaxSize = size;
                label.rectTransform.offsetMin = new Vector2(6f, 8f);
                label.rectTransform.offsetMax = new Vector2(-6f, -3f);
            }
            return button;
        }

        public static InputField MakeInput(PartyCatalog assets, Font font, RectTransform rect, string placeholder, int size, int limit)
        {
            Sprite(assets, rect, "input", Color.white);
            var field = rect.gameObject.AddComponent<InputField>();
            Text text = Label(font, "m_text_Text", rect, "", size, TextAnchor.MiddleLeft, Ink);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Text hint = Label(font, "m_text_Placeholder", rect, placeholder, size, TextAnchor.MiddleLeft, new Color(0.55f, 0.62f, 0.72f));
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        /// <summary>全屏打底 + 居中卡片的骨架，返回卡片本身。</summary>
        public static RectTransform Card(PartyCatalog assets, Font font, Transform parent, Vector2 size, string title, bool dim)
        {
            if (dim)
            {
                RectTransform shadeRect = Stretch("m_img_Dim", parent);
                var shade = shadeRect.gameObject.AddComponent<Image>();
                shade.color = new Color(0.04f, 0.1f, 0.2f, 0.56f);
            }
            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 10f), size);
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);
            if (!string.IsNullOrEmpty(title))
            {
                Text heading = LabelAt(font, "m_text_Title", card, TC, TC, new Vector2(0f, -26f), new Vector2(size.x - 60f, 60f), title, 40, TextAnchor.MiddleCenter, Ink);
                heading.fontStyle = FontStyle.Bold;
            }
            return card;
        }

        // ---- 各窗口的完整布局 ---------------------------------------------

        /// <summary>登录窗口：启动画面、名字、颜色、造型、进入按钮。</summary>
        public static void BuildLogin(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            dim.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.1f, 0.2f, 0.45f);
            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 8f), new Vector2(760f, 670f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);

            Text heading = LabelAt(font, "m_text_Title", card, TC, TC, new Vector2(0f, -24f), new Vector2(648f, 68f), "派对小岛", 56, TextAnchor.MiddleCenter, new Color(0.11f, 0.44f, 0.89f));
            heading.fontStyle = FontStyle.Bold;
            LabelAt(font, "m_text_Subtitle", card, TC, TC, new Vector2(0f, -94f), new Vector2(648f, 30f), "和朋友们在小岛上跑跳、推挤、抢金币", 21, TextAnchor.MiddleCenter, InkSoft);

            MakeInput(assets, font, Box("m_input_Name", card, TC, TC, new Vector2(0f, -142f), new Vector2(648f, 62f)), "给自己起个名字", 26, 8);

            LabelAt(font, "m_text_ColorLabel", card, TC, TC, new Vector2(0f, -220f), new Vector2(648f, 28f), "选一个颜色", 20, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 8; i++)
            {
                RectTransform slot = Box("m_btn_Color" + i, card, TC, CC, new Vector2(-245f + i * 70f, -274f), new Vector2(52f, 52f));
                Image ring = Sprite(assets, slot, "round", Ink, false);
                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = ring;
                Attach<PartyButtonFx>(slot.gameObject);
                Icon(assets, "m_img_Fill", slot, "round", CC, Vector2.zero, 42f, PartyWorldView.PlayerColors[i]);
            }

            LabelAt(font, "m_text_LookLabel", card, TC, TC, new Vector2(0f, -324f), new Vector2(648f, 28f), "选一个造型", 20, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < PartyLook.Count; i++)
            {
                int col = i % 6, row = i / 6;
                MakeButton(assets, Box("m_btn_Look" + i, card, TC, CC, new Vector2(-275f + col * 110f, -376f - row * 60f), new Vector2(104f, 50f)), "button_grey", LookNames[i], 17, font);
            }

            MakeButton(assets, Box("m_btn_Enter", card, BC, BC, new Vector2(-118f, 68f), new Vector2(412f, 76f)), "button_green", "进入小岛", 32, font);
            MakeButton(assets, Box("m_btn_Lan", card, BC, BC, new Vector2(212f, 68f), new Vector2(224f, 76f)), "button_yellow", "局域网联机", 23, font);
            LabelAt(font, "m_text_Tip", card, BC, BC, new Vector2(0f, 16f), new Vector2(648f, 26f), "点「进入小岛」直接游玩并开房 · 同 Wi-Fi 好友点右侧加入", 17, TextAnchor.MiddleCenter, InkSoft);

            // 同 Wi-Fi 局域网联机弹窗（默认收起，点“局域网联机”弹出）
            RectTransform lanPanel = Stretch("m_go_LanPanel", parent);
            Image lanShade = lanPanel.gameObject.AddComponent<Image>();
            lanShade.color = new Color(0.04f, 0.1f, 0.2f, 0.58f);
            RectTransform lanCard = Box("m_rect_LanCard", lanPanel, CC, CC, new Vector2(0f, 6f), new Vector2(760f, 596f));
            Sprite(assets, lanCard, "panel_light", Color.white);
            Attach<PartyPop>(lanCard.gameObject);

            Text lanTitle = LabelAt(font, "m_text_LanTitle", lanCard, TL, TL, new Vector2(28f, -18f), new Vector2(580f, 52f), "同 Wi-Fi 局域网联机", 34, TextAnchor.MiddleLeft, Ink);
            lanTitle.fontStyle = FontStyle.Bold;
            RectTransform lanClose = Box("m_btn_LanClose", lanCard, TR, TR, new Vector2(-20f, -18f), new Vector2(48f, 48f));
            MakeButton(assets, lanClose, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", lanClose, "icon_close", CC, new Vector2(0f, 2f), 24f, Color.white);

            RectTransform ipBar = Box("m_go_LocalIpBar", lanCard, TL, TL, new Vector2(28f, -80f), new Vector2(704f, 52f));
            Sprite(assets, ipBar, "panel_light", new Color(0.90f, 0.95f, 1f, 1f)).raycastTarget = false;
            Text ipText = Label(font, "m_text_LocalIp", ipBar, "正在检测本机局域网 IP… · 点「进入小岛」即自动建房", 19, TextAnchor.MiddleLeft, new Color(0.08f, 0.32f, 0.68f));
            ipText.fontStyle = FontStyle.Bold;
            ipText.resizeTextForBestFit = true;
            ipText.resizeTextMinSize = 14;
            ipText.resizeTextMaxSize = 20;

            Text roomsLbl = LabelAt(font, "m_text_RoomsLabel", lanCard, TL, TL, new Vector2(28f, -146f), new Vector2(540f, 40f), "附近同 Wi-Fi 房间（自动搜索）", 20, TextAnchor.MiddleLeft, Ink);
            roomsLbl.fontStyle = FontStyle.Bold;
            MakeButton(assets, Box("m_btn_LanRefresh", lanCard, TR, TR, new Vector2(-28f, -144f), new Vector2(130f, 44f)), "button", "刷新搜索", 19, font);

            RectTransform roomBox = Box("m_go_RoomList", lanCard, TL, TL, new Vector2(28f, -196f), new Vector2(704f, 248f));
            Sprite(assets, roomBox, "panel_light", new Color(0.95f, 0.97f, 1f, 1f)).raycastTarget = false;
            Label(font, "m_text_LanEmpty", roomBox, "暂未发现同 Wi-Fi 房间\n请让一方先点「进入小岛」建房，或在下方手动输入房主 IP 加入", 19, TextAnchor.MiddleCenter, InkSoft);
            for (int i = 0; i < 4; i++)
            {
                RectTransform rb = Box("m_btn_LanRoom" + i, roomBox, TL, TL, new Vector2(12f, -10f - i * 58f), new Vector2(680f, 52f));
                MakeButton(assets, rb, "button_green", "加入房间", 20, font);
                rb.gameObject.SetActive(false);
            }

            LabelAt(font, "m_text_ManualLabel", lanCard, TL, TL, new Vector2(28f, -456f), new Vector2(704f, 30f), "手动输入房主 IP（若列表没刷出，看对方小岛上的本机 IP）", 18, TextAnchor.MiddleLeft, InkSoft);
            MakeInput(assets, font, Box("m_input_LanHost", lanCard, TL, TL, new Vector2(28f, -490f), new Vector2(484f, 56f)), "例如 192.168.1.105", 22, 32);
            MakeButton(assets, Box("m_btn_LanJoin", lanCard, TR, TR, new Vector2(-28f, -490f), new Vector2(204f, 56f)), "button_green", "直接加入", 23, font);
            LabelAt(font, "m_text_LanHint", lanCard, BC, BC, new Vector2(0f, 14f), new Vector2(704f, 28f), "支持 手机↔手机、手机↔电脑 连同一个 Wi-Fi 一起玩", 17, TextAnchor.MiddleCenter, InkSoft);
            lanPanel.gameObject.SetActive(false);

            // 启动画面最后建：渲染顺序在最上层（登岛前盖住登录卡片，自己淡出）
            RectTransform splashRect = Stretch("m_go_Splash", parent);
            var back = splashRect.gameObject.AddComponent<Image>();
            back.color = new Color(0.14f, 0.48f, 0.90f);
            splashRect.gameObject.AddComponent<CanvasGroup>();
            Image logo = Icon(assets, "m_img_Logo", splashRect, "app_icon", CC, new Vector2(0f, 70f), 210f, Color.white);
            var logoPop = Attach<PartyPop>(logo.gameObject);
            if (logoPop != null) logoPop.Duration = 0.5f;
            Text title = LabelAt(font, "m_text_SplashTitle", splashRect, CC, CC, new Vector2(0f, -100f), new Vector2(900f, 96f), "派对小岛", 76, TextAnchor.MiddleCenter, Color.white, true);
            title.fontStyle = FontStyle.Bold;
            LabelAt(font, "m_text_SplashSub", splashRect, CC, CC, new Vector2(0f, -172f), new Vector2(900f, 38f), "夏日多人欢乐游乐场", 26, TextAnchor.MiddleCenter, new Color(0.86f, 0.94f, 1f));
        }

        /// <summary>主城 HUD：状态、玩家列表、聊天、表情栏、动作徽标、操作提示。</summary>
        public static void BuildHud(Transform hud, PartyCatalog assets, Font font)
        {
            RectTransform status = Box("m_go_StatusPanel", hud, TL, TL, new Vector2(24f, -24f), new Vector2(340f, 104f));
            Sprite(assets, status, "panel", Color.white);
            Icon(assets, "m_img_PeopleIcon", status, "icon_people", TL, new Vector2(22f, -18f), 28f, Color.white);
            Icon(assets, "m_img_PingIcon", status, "icon_ping", TL, new Vector2(22f, -54f), 28f, Color.white);
            Text statusText = LabelAt(font, "m_text_Status", status, TL, TL, new Vector2(56f, -14f), new Vector2(182f, 78f), "", 19, TextAnchor.UpperLeft, Color.white);
            statusText.lineSpacing = 1.3f;
            Icon(assets, "m_img_StallDot", status, "round", TR, new Vector2(-18f, -16f), 14f, Good);
            RectTransform weatherBtn = Box("m_btn_WeatherToggle", status, TR, TR, new Vector2(-12f, -48f), new Vector2(114f, 44f));
            MakeButton(assets, weatherBtn, "button", "", 14, font);
            Icon(assets, "m_img_WeatherIcon", weatherBtn, "weather_sunny", CC, new Vector2(-34f, 1f), 24f, Color.white);
            Text envLbl = LabelAt(font, "m_text_EnvBadge", weatherBtn, CC, CC, new Vector2(14f, 1f), new Vector2(76f, 34f), "晴·白天", 13, TextAnchor.MiddleCenter, Color.white, false);
            envLbl.fontStyle = FontStyle.Bold;
            var envOutline = envLbl.gameObject.AddComponent<Outline>();
            envOutline.effectColor = new Color(0.03f, 0.08f, 0.18f, 0.96f);
            envOutline.effectDistance = new Vector2(1.4f, -1.4f);

            RectTransform gear = Box("m_btn_Gear", hud, TR, TR, new Vector2(-24f, -24f), new Vector2(72f, 66f));
            MakeButton(assets, gear, "button", "", 20, font);
            Icon(assets, "m_img_Icon", gear, "icon_gear", CC, new Vector2(0f, 4f), 38f, Color.white);

            RectTransform aerialBtn = Box("m_btn_Aerial", hud, TR, TR, new Vector2(-108f, -24f), new Vector2(120f, 66f));
            MakeButton(assets, aerialBtn, "button_green", "航拍 V", 20, font);

            RectTransform wardrobeBtn = Box("m_btn_Wardrobe", hud, TR, TR, new Vector2(-240f, -24f), new Vector2(116f, 66f));
            MakeButton(assets, wardrobeBtn, "button_yellow", "装扮 B", 20, font);

            RectTransform petBtn = Box("m_btn_Pet", hud, TR, TR, new Vector2(-368f, -24f), new Vector2(116f, 66f));
            MakeButton(assets, petBtn, "button_red", "萌宠 P", 20, font);

            // 左上状态栏下方、小地图右侧空区放入“商场·金币 G”和“家园 H”按钮，8 种屏幕比例零重叠
            RectTransform shopBtn = Box("m_btn_Shop", hud, TL, TL, new Vector2(254f, -140f), new Vector2(110f, 58f));
            MakeButton(assets, shopBtn, "button_yellow", "商场 G\n120币", 15, font);
            RectTransform homeBtn = Box("m_btn_Home", hud, TL, TL, new Vector2(254f, -208f), new Vector2(110f, 58f));
            MakeButton(assets, homeBtn, "button_green", "家园 H", 17, font);
            RectTransform photoBtn = Box("m_btn_Photo", hud, TL, TL, new Vector2(254f, -274f), new Vector2(110f, 52f));
            MakeButton(assets, photoBtn, "button_yellow", "拍照 C", 17, font);

            RectTransform roster = Box("m_go_RosterPanel", hud, TR, TR, new Vector2(-24f, -102f), new Vector2(270f, 308f));
            Sprite(assets, roster, "panel", Color.white);
            Text rosterText = Label(font, "m_text_Roster", roster, "", 20, TextAnchor.UpperLeft, Color.white);
            rosterText.lineSpacing = 1.25f;

            RectTransform chat = Box("m_go_ChatPanel", hud, BL, BL, new Vector2(24f, 24f), new Vector2(480f, 228f));
            Sprite(assets, chat, "panel", Color.white);
            Text chatText = Label(font, "m_text_Chat", chat, "", 20, TextAnchor.LowerLeft, Color.white);
            chatText.rectTransform.offsetMin = new Vector2(18f, 72f);
            chatText.rectTransform.offsetMax = new Vector2(-18f, -18f);
            chatText.verticalOverflow = VerticalWrapMode.Truncate;
            MakeInput(assets, font, Box("m_input_Chat", chat, BL, BL, new Vector2(12f, 12f), new Vector2(346f, 50f)), "按回车聊天", 20, 40);
            MakeButton(assets, Box("m_btn_ChatSend", chat, BR, BR, new Vector2(-12f, 10f), new Vector2(104f, 54f)), "button", "发送", 21, font);

            RectTransform actions = Box("m_go_EmoteBar", hud, BR, BR, new Vector2(-24f, 24f), new Vector2(470f, 238f));
            for (int i = 0; i < EmoteLabels.Length; i++)
            {
                byte emote = (byte)(i + 1);
                RectTransform emoteRect = Box("m_btn_Emote" + emote, actions, BR, BR, new Vector2(-(3 - i) * 116f, 58f), new Vector2(110f, 60f));
                MakeButton(assets, emoteRect, "button_yellow", "", 20, font);
                Icon(assets, "m_img_EmoteIcon", emoteRect, "emote_" + emote, CC, new Vector2(-26f, 3f), 34f, Color.white);
                Text emoteLbl = LabelAt(font, "m_text_EmoteLabel", emoteRect, CC, CC, new Vector2(18f, 2f), new Vector2(62f, 44f), emote + "\n" + EmoteLabels[i], 16, TextAnchor.MiddleCenter, Ink);
                emoteLbl.fontStyle = FontStyle.Bold;
            }
            RectTransform dash = Box("m_go_DashBadge", actions, BR, BR, new Vector2(-106f, 154f), new Vector2(80f, 80f));
            Sprite(assets, dash, "badge", Color.white, false).raycastTarget = false;
            Icon(assets, "m_img_DashIcon", dash, "icon_dash", CC, Vector2.zero, 42f, Color.white);
            Image dashFill = Icon(assets, "m_img_DashCooldown", dash, "round", CC, Vector2.zero, 72f, new Color(0.03f, 0.08f, 0.16f, 0.72f));
            dashFill.type = Image.Type.Filled;
            dashFill.fillMethod = Image.FillMethod.Radial360;
            dashFill.fillOrigin = (int)Image.Origin360.Top;
            dashFill.fillAmount = 0f;
            RectTransform dashKeyBg = Box("m_go_DashKeyBg", dash, BC, TC, new Vector2(0f, -4f), new Vector2(92f, 26f));
            Sprite(assets, dashKeyBg, "panel", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_DashKey", dash, BC, TC, new Vector2(0f, -5f), new Vector2(110f, 24f), "J 翻滚", 16, TextAnchor.MiddleCenter, Color.white, true).fontStyle = FontStyle.Bold;
            RectTransform grab = Box("m_go_GrabBadge", actions, BR, BR, new Vector2(-6f, 154f), new Vector2(80f, 80f));
            Sprite(assets, grab, "badge", Color.white, false).raycastTarget = false;
            Icon(assets, "m_img_GrabIcon", grab, "icon_grab", CC, Vector2.zero, 42f, Color.white);
            RectTransform grabKeyBg = Box("m_go_GrabKeyBg", grab, BC, TC, new Vector2(0f, -4f), new Vector2(96f, 26f));
            Sprite(assets, grabKeyBg, "panel", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_GrabKey", grab, BC, TC, new Vector2(0f, -5f), new Vector2(110f, 24f), "K 抓举", 16, TextAnchor.MiddleCenter, Color.white, true).fontStyle = FontStyle.Bold;
            RectTransform hintBg = Box("m_go_HintBg", actions, BR, BR, new Vector2(0f, 0f), new Vector2(492f, 48f));
            Sprite(assets, hintBg, "panel", new Color(1f, 1f, 1f, 0.75f)).raycastTarget = false;
            LabelAt(font, "m_text_Hint", actions, BR, BR, new Vector2(-10f, 4f), new Vector2(472f, 40f), "WASD 移动 · 空格 跳 · Shift 跑 · V 航拍 · M 地图\n右键拖动转视角 · 滚轮缩放 · 回车聊天 · Esc 菜单", 15, TextAnchor.MiddleRight, Color.white, true);

            // 航拍模式底部工具栏（默认关闭；不计入常态 HUD 排布矩形）
            RectTransform aerialBar = Box("m_go_AerialBar", hud, BC, BC, new Vector2(0f, 24f), new Vector2(620f, 102f));
            RectTransform aerialHelpBg = Box("m_go_AerialHelpBg", aerialBar, TC, TC, new Vector2(0f, 0f), new Vector2(580f, 30f));
            Sprite(assets, aerialHelpBg, "panel", new Color(0.08f, 0.13f, 0.22f, 0.72f)).raycastTarget = false;
            LabelAt(font, "m_text_AerialHelp", aerialHelpBg, CC, CC, Vector2.zero, new Vector2(560f, 26f), "WASD 飞行 · Shift 加速 · 滚轮/空格/Ctrl 升降 · 右键/QE 旋转", 15, TextAnchor.MiddleCenter, Color.white, true);
            RectTransform aerialDeck = Box("m_go_AerialDeck", aerialBar, BC, BC, Vector2.zero, new Vector2(620f, 68f));
            Sprite(assets, aerialDeck, "panel", Color.white);
            Text altText = LabelAt(font, "m_text_AerialAlt", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(138f, 44f), "海拔 44m", 20, TextAnchor.MiddleLeft, Color.white, true);
            altText.fontStyle = FontStyle.Bold;
            MakeButton(assets, Box("m_btn_AerialOrbit", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(162f, 0f), new Vector2(130f, 48f)), "button", "绕岛 R", 19, font);
            MakeButton(assets, Box("m_btn_AerialPhoto", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(304f, 0f), new Vector2(130f, 48f)), "button_yellow", "纯享 H", 19, font);
            MakeButton(assets, Box("m_btn_AerialExit", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(446f, 0f), new Vector2(158f, 48f)), "button_green", "返回地面 V", 19, font);
            aerialBar.gameObject.SetActive(false);

            RectTransform photoRestore = Box("m_btn_AerialPhotoRestore", hud, BR, BR, new Vector2(-24f, 24f), new Vector2(218f, 46f));
            MakeButton(assets, photoRestore, "button", "H 显示界面 · V 返回", 16, font);
            photoRestore.gameObject.SetActive(false);

            // 环境控制浮窗（点击左上角天气按钮展开；放在左下聊天栏上方、商城/家园下方不与顶部横幅重叠）
            RectTransform envPanel = Box("m_go_EnvPanel", hud, TL, TL, new Vector2(24f, -372f), new Vector2(384f, 134f));
            Sprite(assets, envPanel, "panel", Color.white);
            LabelAt(font, "m_text_EnvTitle", envPanel, TC, TC, new Vector2(0f, -8f), new Vector2(356f, 22f), "环境调节 · T 切时段 · Y 切天气", 14, TextAnchor.MiddleCenter, Color.white, true);
            string[] timeBtnNames = { "m_btn_TimeAuto", "m_btn_TimeDay", "m_btn_TimeSunset", "m_btn_TimeNight" };
            string[] timeLabels = { "自动", "白天", "黄昏", "夜晚" };
            for (int i = 0; i < timeBtnNames.Length; i++)
                MakeButton(assets, Box(timeBtnNames[i], envPanel, TL, TL, new Vector2(14f + i * 90f, -34f), new Vector2(84f, 38f)), "button_grey", timeLabels[i], 15, font);
            string[] wBtnNames = { "m_btn_WeatherAuto", "m_btn_Weather0", "m_btn_Weather1", "m_btn_Weather2", "m_btn_Weather3", "m_btn_Weather4" };
            string[] wLabels = { "自动", "晴", "云", "雨", "雷", "虹" };
            for (int i = 0; i < wBtnNames.Length; i++)
                MakeButton(assets, Box(wBtnNames[i], envPanel, TL, TL, new Vector2(14f + i * 60f, -80f), new Vector2(54f, 40f)), "button_grey", wLabels[i], 15, font);
            envPanel.gameObject.SetActive(false);

            // 上下文“使用”交互按钮（靠近可交互物件或设施时出现，按 F 或点击使用）
            RectTransform interactBtn = Box("m_btn_Interact", hud, BC, BC, new Vector2(0f, 128f), new Vector2(316f, 64f));
            MakeButton(assets, interactBtn, "button_green", "F 使用", 22, font);
            Text interactTxt = interactBtn.Find("m_text_Label")?.GetComponent<Text>();
            if (interactTxt != null)
            {
                interactTxt.resizeTextForBestFit = true;
                interactTxt.resizeTextMinSize = 14;
                interactTxt.resizeTextMaxSize = 22;
                interactTxt.rectTransform.offsetMin = new Vector2(12f, 8f);
                interactTxt.rectTransform.offsetMax = new Vector2(-12f, -6f);
            }
            interactBtn.gameObject.SetActive(false);

            // 快捷玩具/零食使用按钮（持有泡泡机/烟花棒/甜品时出现在交互按钮下方，Q 键或点击触发真 3D 特效）
            RectTransform quickToyBtn = Box("m_btn_QuickToy", hud, BC, BC, new Vector2(0f, 54f), new Vector2(264f, 52f));
            MakeButton(assets, quickToyBtn, "button_yellow", "Q 用·彩虹泡泡机", 18, font);
            Text quickTxt = quickToyBtn.Find("m_text_Label")?.GetComponent<Text>();
            if (quickTxt != null)
            {
                quickTxt.resizeTextForBestFit = true;
                quickTxt.resizeTextMinSize = 13;
                quickTxt.resizeTextMaxSize = 18;
                quickTxt.rectTransform.offsetMin = new Vector2(12f, 8f);
                quickTxt.rectTransform.offsetMax = new Vector2(-12f, -6f);
            }
            quickToyBtn.gameObject.SetActive(false);

            // 乘坐游乐设施时的第一/第三视角一键切换按钮（仅乘坐过山车/摩天轮/滑梯/水滑梯/秋千时出现）
            RectTransform ridePovBtn = Box("m_btn_RidePov", hud, BC, BC, new Vector2(0f, 204f), new Vector2(288f, 54f));
            MakeButton(assets, ridePovBtn, "button", "V 切第三视角", 20, font);
            Text ridePovTxt = ridePovBtn.Find("m_text_Label")?.GetComponent<Text>();
            if (ridePovTxt != null)
            {
                ridePovTxt.resizeTextForBestFit = true;
                ridePovTxt.resizeTextMinSize = 14;
                ridePovTxt.resizeTextMaxSize = 20;
                ridePovTxt.rectTransform.offsetMin = new Vector2(12f, 6f);
                ridePovTxt.rectTransform.offsetMax = new Vector2(-12f, -6f);
            }
            ridePovBtn.gameObject.SetActive(false);

            // 7/8 号岛顶部竞速/驾驶遥测横幅（田径计时排名 / 赛车时速与氮气条）
            RectTransform raceBanner = Box("m_go_RaceBanner", hud, TC, TC, new Vector2(0f, -20f), new Vector2(600f, 106f));
            Sprite(assets, raceBanner, "panel_banner", Color.white).raycastTarget = false;
            Text raceMain = LabelAt(font, "m_text_RaceMain", raceBanner, TC, TC, new Vector2(0f, -10f), new Vector2(566f, 34f), "", 23, TextAnchor.MiddleCenter, Color.white, true);
            raceMain.fontStyle = FontStyle.Bold;
            Text raceSub = LabelAt(font, "m_text_RaceSub", raceBanner, TC, TC, new Vector2(0f, -45f), new Vector2(566f, 24f), "", 15, TextAnchor.MiddleCenter, Color.white, false);
            raceSub.fontStyle = FontStyle.Bold;
            var raceSubOutline = raceSub.gameObject.AddComponent<Outline>();
            raceSubOutline.effectColor = new Color(0.16f, 0.06f, 0.02f, 0.96f);
            raceSubOutline.effectDistance = new Vector2(1.4f, -1.4f);
            RectTransform raceBar = Box("m_go_RaceBar", raceBanner, BC, BC, new Vector2(0f, 12f), new Vector2(480f, 12f));
            Sprite(assets, raceBar, "bar_back", Color.white).raycastTarget = false;
            RectTransform raceFillRect = Stretch("m_img_RaceFill", raceBar);
            Image raceFillImg = Sprite(assets, raceFillRect, "bar_fill", new Color(0.28f, 0.86f, 1f, 1f));
            raceFillImg.type = Image.Type.Filled;
            raceFillImg.fillMethod = Image.FillMethod.Horizontal;
            raceFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            raceFillImg.fillAmount = 0f;
            raceFillImg.raycastTarget = false;
            raceBanner.gameObject.SetActive(false);
        }

        /// <summary>小游戏窗口：横幅、计时条、比分、中间倒计时大字。</summary>
        public static void BuildMiniGame(Transform hud, PartyCatalog assets, Font font)
        {
            RectTransform bannerRect = Box("m_go_GameBanner", hud, TC, TC, new Vector2(0f, -24f), new Vector2(560f, 92f));
            Sprite(assets, bannerRect, "panel_banner", Color.white);
            Attach<PartyPop>(bannerRect.gameObject);
            Icon(assets, "m_img_Trophy", bannerRect, "icon_trophy", new Vector2(0f, 0.5f), new Vector2(46f, 4f), 44f, Color.white);
            Text bannerText = LabelAt(font, "m_text_Banner", bannerRect, CC, CC, new Vector2(16f, 12f), new Vector2(460f, 44f), "", 30, TextAnchor.MiddleCenter, Color.white, true);
            bannerText.fontStyle = FontStyle.Bold;
            RectTransform timerBar = Box("m_go_TimerBar", bannerRect, BC, BC, new Vector2(16f, 16f), new Vector2(420f, 14f));
            Sprite(assets, timerBar, "bar_back", Color.white).raycastTarget = false;
            RectTransform fill = Box("m_img_TimerFill", timerBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(420f, 14f));
            Sprite(assets, fill, "bar_fill", Color.white).raycastTarget = false;

            RectTransform scoreBg = Box("m_go_ScoreBg", hud, TC, TC, new Vector2(0f, -122f), new Vector2(600f, 38f));
            Sprite(assets, scoreBg, "panel", Color.white).raycastTarget = false;
            RectTransform scoreFill = Stretch("m_img_ScoreFill", scoreBg);
            scoreFill.offsetMin = new Vector2(6f, 4f);
            scoreFill.offsetMax = new Vector2(-6f, -4f);
            Image scoreFillImg = scoreFill.gameObject.AddComponent<Image>();
            scoreFillImg.color = new Color(0.08f, 0.18f, 0.30f, 0.96f);
            scoreFillImg.raycastTarget = false;
            RectTransform scoreRect = Box("m_text_Score", hud, TC, TC, new Vector2(0f, -122f), new Vector2(580f, 38f));
            MakeText(font, scoreRect, "", 22, TextAnchor.MiddleCenter, Color.white, true);

            RectTransform count = Box("m_go_Countdown", hud, CC, CC, new Vector2(0f, 110f), new Vector2(600f, 240f));
            Text countdownText = MakeText(font, count, "", 200, TextAnchor.MiddleCenter, Color.white, true);
            countdownText.fontStyle = FontStyle.Bold;
            countdownText.GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);
        }

        /// <summary>结算窗口：领奖台 + 名次列表。</summary>
        public static void BuildResult(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform rect = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 96f), new Vector2(700f, 500f));
            Sprite(assets, rect, "panel_light", Color.white);
            Attach<PartyPop>(rect.gameObject);
            Icon(assets, "m_img_Trophy", rect, "icon_trophy", TC, new Vector2(-150f, -52f), 46f, new Color(0.96f, 0.7f, 0.12f));
            Text resultTitle = LabelAt(font, "m_text_ResultTitle", rect, TC, TC, new Vector2(10f, -24f), new Vector2(400f, 56f), "本局排名", 40, TextAnchor.MiddleCenter, Ink);
            resultTitle.fontStyle = FontStyle.Bold;

            float[] xs = { 0f, -190f, 190f };          // 第 1 名在中间，第 2 名在左，第 3 名在右
            float[] heights = { 170f, 120f, 84f };
            for (int i = 0; i < 3; i++)
            {
                RectTransform bar = Box("m_go_Podium" + (i + 1), rect, BC, BC, new Vector2(xs[i], 132f), new Vector2(170f, heights[i]));
                Sprite(assets, bar, "bar_fill", Color.white);
                Icon(assets, "m_img_Rank" + (i + 1), bar, "rank_" + (i + 1), TC, new Vector2(0f, 24f), 52f, Color.white);
                Text place = Label(font, "m_text_Place", bar, (i + 1).ToString(), 54, TextAnchor.MiddleCenter, Color.white, true);
                place.fontStyle = FontStyle.Bold;
                Text name = LabelAt(font, "m_text_Name", bar, TC, BC, new Vector2(0f, 40f), new Vector2(220f, 34f), "", 26, TextAnchor.MiddleCenter, Ink);
                name.fontStyle = FontStyle.Bold;
                LabelAt(font, "m_text_Score", bar, TC, BC, new Vector2(0f, 8f), new Vector2(220f, 30f), "", 22, TextAnchor.MiddleCenter, InkSoft);
            }
            LabelAt(font, "m_text_ResultList", rect, BC, BC, new Vector2(0f, 62f), new Vector2(640f, 80f), "", 22, TextAnchor.UpperCenter, Ink);
            LabelAt(font, "m_text_ResultFooter", rect, BC, BC, new Vector2(0f, 20f), new Vector2(640f, 30f), "", 20, TextAnchor.MiddleCenter, InkSoft);
        }

        /// <summary>设置窗口：音量、镜头、画质、分辨率、按键说明。</summary>
        public static void BuildSettings(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform card = Card(assets, font, parent, new Vector2(820f, 760f), "设置", true);
            RectTransform close = Box("m_btn_Close", card, TR, TR, new Vector2(-18f, -18f), new Vector2(64f, 60f));
            MakeButton(assets, close, "button_red", "", 20, font);
            Icon(assets, "m_img_Icon", close, "icon_close", CC, new Vector2(0f, 4f), 30f, Color.white);

            float y = -106f;
            void Row(string label, string icon)
            {
                if (icon != null) Icon(assets, "m_img_RowIcon", card, icon, TL, new Vector2(52f, y - 6f), 34f, new Color(0.24f, 0.55f, 0.94f));
                LabelAt(font, "m_text_RowLabel", card, TL, TL, new Vector2(100f, y), new Vector2(230f, 46f), label, 24, TextAnchor.MiddleLeft, Ink);
            }

            Row("音乐音量", "icon_music");
            MakeSlider(assets, font, card, "m_slider_Music", new Vector2(340f, y - 2f), 400f);
            y -= 62f;
            Row("音效音量", "icon_sound");
            MakeSlider(assets, font, card, "m_slider_Sfx", new Vector2(340f, y - 2f), 400f);
            y -= 62f;
            Row("镜头灵敏度", "icon_gear");
            MakeSlider(assets, font, card, "m_slider_Sensitivity", new Vector2(340f, y - 2f), 400f);
            y -= 66f;
            Row("镜头上下反向", null);
            MakeToggle(assets, font, card, "m_toggle_Invert", new Vector2(340f, y + 4f));
            LabelAt(font, "m_text_ShakeLabel", card, TL, TL, new Vector2(486f, y), new Vector2(150f, 46f), "撞击震动", 24, TextAnchor.MiddleLeft, Ink);
            MakeToggle(assets, font, card, "m_toggle_Shake", new Vector2(632f, y + 4f));
            y -= 66f;
            Row("切到后台时静音", null);
            MakeToggle(assets, font, card, "m_toggle_Mute", new Vector2(340f, y + 4f));
            LabelAt(font, "m_text_FullscreenLabel", card, TL, TL, new Vector2(486f, y), new Vector2(150f, 46f), "全屏", 24, TextAnchor.MiddleLeft, Ink);
            MakeToggle(assets, font, card, "m_toggle_Fullscreen", new Vector2(632f, y + 4f));
            y -= 66f;

            Row("画质", null);
            for (int i = 0; i < 3; i++)
            {
                Button button = MakeButton(assets, Box("m_btn_Quality" + i, card, TL, TL, new Vector2(340f + i * 136f, y + 4f), new Vector2(128f, 54f)), "button_grey", PartySettings.QualityNames[i], 22, font);
                button.transition = Selectable.Transition.None;
            }
            y -= 66f;

            Row("窗口大小", null);
            MakeButton(assets, Box("m_btn_Resolution", card, TL, TL, new Vector2(340f, y + 4f), new Vector2(264f, 54f)), "button", "1600 × 900", 22, font);
            y -= 70f;

            RectTransform help = Box("m_go_KeyHelp", card, TL, TL, new Vector2(48f, y), new Vector2(724f, 150f));
            Sprite(assets, help, "input", Color.white);
            Label(font, "m_text_KeyHelp", help, "<b>按键说明</b>\nWASD / 方向键 移动　空格 跳　Shift 跑　J 翻滚冲撞　K 抓举 / 投掷\n1~4 表情　回车 聊天　Esc 菜单\n鼠标右键拖动 或 Q / E 转视角　滚轮 缩放", 20, TextAnchor.UpperLeft, Ink).lineSpacing = 1.3f;
        }

        static void MakeSlider(PartyCatalog assets, Font font, Transform parent, string name, Vector2 position, float width)
        {
            RectTransform root = Box(name, parent, TL, TL, position, new Vector2(width, 40f));
            RectTransform back = Stretch("Back", root);
            back.offsetMin = new Vector2(10f, 14f);
            back.offsetMax = new Vector2(-10f, -14f);
            var backImg = back.gameObject.AddComponent<Image>();
            backImg.color = new Color(0.80f, 0.85f, 0.92f, 1f);
            backImg.raycastTarget = false;
            RectTransform fillArea = Stretch("FillArea", root);
            fillArea.offsetMin = new Vector2(10f, 14f);
            fillArea.offsetMax = new Vector2(-10f, -14f);
            RectTransform fill = Stretch("Fill", fillArea);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = new Color(0.24f, 0.55f, 0.94f, 1f);
            fillImg.raycastTarget = false;
            RectTransform handleArea = Stretch("HandleArea", root);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            RectTransform handle = Box("Handle", handleArea, new Vector2(0f, 0.5f), CC, Vector2.zero, new Vector2(24f, 24f));
            Image knob = Sprite(assets, handle, "round", Color.white, false);
            Icon(assets, "Dot", handle, "round", CC, Vector2.zero, 20f, new Color(0.24f, 0.55f, 0.94f));
            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
        }

        /// <summary>开/关切换按钮：运行时窗口绑定取值/设值，结构上就是一个按钮加文字。</summary>
        static void MakeToggle(PartyCatalog assets, Font font, Transform parent, string name, Vector2 position)
        {
            RectTransform rect = Box(name, parent, TL, TL, position, new Vector2(110f, 54f));
            Button button = MakeButton(assets, rect, "button_grey", "关", 22, font);
            button.transition = Selectable.Transition.None;
        }

        /// <summary>暂停菜单窗口。</summary>
        public static void BuildPause(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform card = Card(assets, font, parent, new Vector2(480f, 566f), "菜单", true);
            Text lanInfo = LabelAt(font, "m_text_LanInfo", card, TC, TC, new Vector2(0f, -84f), new Vector2(436f, 34f), "正在检测本机局域网 IP…", 19, TextAnchor.MiddleCenter, new Color(0.08f, 0.36f, 0.78f));
            lanInfo.fontStyle = FontStyle.Bold;
            lanInfo.resizeTextForBestFit = true;
            lanInfo.resizeTextMinSize = 14;
            lanInfo.resizeTextMaxSize = 19;
            MakeButton(assets, Box("m_btn_Resume", card, TC, TC, new Vector2(0f, -130f), new Vector2(340f, 72f)), "button_green", "继续游戏", 28, font);
            MakeButton(assets, Box("m_btn_Wardrobe", card, TC, TC, new Vector2(0f, -214f), new Vector2(340f, 72f)), "button_yellow", "Avatar 装扮", 28, font);
            MakeButton(assets, Box("m_btn_Settings", card, TC, TC, new Vector2(0f, -298f), new Vector2(340f, 72f)), "button", "设置", 28, font);
            MakeButton(assets, Box("m_btn_Quit", card, TC, TC, new Vector2(0f, -382f), new Vector2(340f, 72f)), "button_red", "退出游戏", 28, font);
            LabelAt(font, "m_text_Note", card, BC, BC, new Vector2(0f, 18f), new Vector2(440f, 28f), "打开菜单时游戏不会暂停，其他人还在动", 18, TextAnchor.MiddleCenter, InkSoft);
        }

        /// <summary>Avatar 实时装扮工坊窗口：左侧 3D 实时试穿舞台，右侧多部位分类挑选卡片。</summary>
        public static void BuildWardrobe(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dragBg = Stretch("m_go_PreviewDrag", parent);
            dragBg.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.16f, 0.18f);

            MakeButton(assets, Box("m_btn_TurnLeft", parent, BL, BL, new Vector2(48f, 44f), new Vector2(124f, 54f)), "button", "◀ 左转", 20, font);
            MakeButton(assets, Box("m_btn_TurnRight", parent, BL, BL, new Vector2(184f, 44f), new Vector2(124f, 54f)), "button", "右转 ▶", 20, font);
            MakeButton(assets, Box("m_btn_PreviewEmote", parent, BL, BL, new Vector2(320f, 44f), new Vector2(142f, 54f)), "button_yellow", "动作预览", 20, font);
            RectTransform tipBg = Box("m_go_StageTipBg", parent, BL, BL, new Vector2(40f, 104f), new Vector2(456f, 36f));
            Sprite(assets, tipBg, "panel", new Color(0.08f, 0.13f, 0.22f, 0.72f)).raycastTarget = false;
            LabelAt(font, "m_text_StageTip", tipBg, CC, CC, Vector2.zero, new Vector2(436f, 30f), "左侧展示实时试穿效果 · 拖动或点击按钮旋转角色", 17, TextAnchor.MiddleCenter, Color.white, true);

            RectTransform card = Box("m_rect_Card", parent, MR, MR, new Vector2(-24f, 0f), new Vector2(760f, 790f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);

            Text title = LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(28f, -16f), new Vector2(560f, 52f), "梦幻衣橱", 34, TextAnchor.MiddleLeft, Ink);
            title.fontStyle = FontStyle.Bold;
            RectTransform closeRect = Box("m_btn_Close", card, TR, TR, new Vector2(-20f, -18f), new Vector2(48f, 48f));
            MakeButton(assets, closeRect, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, new Vector2(0f, 2f), 24f, Color.white);

            string[] tabs = { "套装", "发型", "帽子", "眼镜", "翅膀包", "围巾色", "配色肤" };
            for (int i = 0; i < tabs.Length; i++)
                MakeButton(assets, Box("m_btn_Tab" + i, card, TL, TL, new Vector2(24f + i * 102f, -74f), new Vector2(96f, 48f)), "button_grey", tabs[i], 17, font);

            for (int i = 0; i < 12; i++)
            {
                int col = i % 3, row = i / 3;
                MakeButton(assets, Box("m_btn_Item" + i, card, TL, TL, new Vector2(24f + col * 240f, -132f - row * 62f), new Vector2(228f, 54f)), "button_grey", "-", 18, font);
            }

            RectTransform sub = Box("m_go_SubSection", card, TL, TL, new Vector2(24f, -384f), new Vector2(708f, 114f));
            LabelAt(font, "m_text_SubLabel", sub, TL, TL, new Vector2(0f, 0f), new Vector2(700f, 28f), "选一个喜欢发色", 19, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 8; i++)
            {
                RectTransform sw = Box("m_btn_SubColor" + i, sub, TL, TL, new Vector2(8f + i * 86f, -38f), new Vector2(62f, 62f));
                Image ring = Sprite(assets, sw, "round", Ink, false);
                var button = sw.gameObject.AddComponent<Button>();
                button.targetGraphic = ring;
                Attach<PartyButtonFx>(sw.gameObject);
                Icon(assets, "m_img_Fill", sw, "round", CC, Vector2.zero, 50f, Color.white);
            }

            RectTransform fav = Box("m_go_Favorites", card, TL, TL, new Vector2(24f, -510f), new Vector2(708f, 146f));
            LabelAt(font, "m_text_FavLabel", fav, TL, TL, new Vector2(0f, 0f), new Vector2(700f, 28f), "我的最爱衣橱（点最爱直接穿 · 点下面存入当前搭配）", 18, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 4; i++)
            {
                MakeButton(assets, Box("m_btn_FavLoad" + i, fav, TL, TL, new Vector2(i * 180f, -34f), new Vector2(168f, 58f)), "button_grey", "最爱 " + (i + 1) + "\n点下面存", 14, font);
                MakeButton(assets, Box("m_btn_FavSave" + i, fav, TL, TL, new Vector2(i * 180f, -98f), new Vector2(168f, 40f)), "button_yellow", "存入最爱", 16, font);
            }

            MakeButton(assets, Box("m_btn_Random", card, BL, BL, new Vector2(24f, 24f), new Vector2(148f, 60f)), "button_yellow", "魔法随机", 20, font);
            MakeButton(assets, Box("m_btn_Reset", card, BL, BL, new Vector2(184f, 24f), new Vector2(136f, 60f)), "button_grey", "恢复默认", 20, font);
            MakeButton(assets, Box("m_btn_Cancel", card, BR, BR, new Vector2(-236f, 24f), new Vector2(130f, 60f)), "button", "取消", 22, font);
            MakeButton(assets, Box("m_btn_Save", card, BR, BR, new Vector2(-24f, 24f), new Vector2(198f, 60f)), "button_green", "穿上出门!", 22, font);
        }

        /// <summary>萌宠小屋窗口：左侧 3D 与萌宠互动预览，右侧选宠、起名与挑泳圈色。</summary>
        public static void BuildPetUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dragBg = Stretch("m_go_PreviewDrag", parent);
            dragBg.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.16f, 0.14f);

            MakeButton(assets, Box("m_btn_TurnLeft", parent, BL, BL, new Vector2(36f, 40f), new Vector2(116f, 54f)), "button", "◀ 左转", 19, font);
            MakeButton(assets, Box("m_btn_TurnRight", parent, BL, BL, new Vector2(162f, 40f), new Vector2(116f, 54f)), "button", "右转 ▶", 19, font);
            MakeButton(assets, Box("m_btn_ActPet", parent, BL, BL, new Vector2(296f, 40f), new Vector2(118f, 54f)), "button_yellow", "摸摸头", 19, font);
            MakeButton(assets, Box("m_btn_ActFeed", parent, BL, BL, new Vector2(424f, 40f), new Vector2(118f, 54f)), "button_green", "喂零食", 19, font);
            MakeButton(assets, Box("m_btn_ActSpin", parent, BL, BL, new Vector2(552f, 40f), new Vector2(118f, 54f)), "button", "转圈圈", 19, font);
            RectTransform tipBg = Box("m_go_StageTipBg", parent, BL, BL, new Vector2(36f, 106f), new Vector2(634f, 38f));
            Sprite(assets, tipBg, "panel", new Color(0.08f, 0.13f, 0.22f, 0.72f)).raycastTarget = false;
            LabelAt(font, "m_text_StageTip", tipBg, CC, CC, Vector2.zero, new Vector2(614f, 30f), "拖动旋转看看萌宠 · 点下面按钮和它互动", 17, TextAnchor.MiddleCenter, Color.white, true);

            RectTransform card = Box("m_rect_Card", parent, MR, MR, new Vector2(-24f, 0f), new Vector2(720f, 740f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);

            Text title = LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(28f, -18f), new Vector2(540f, 52f), "萌宠小屋", 34, TextAnchor.MiddleLeft, Ink);
            title.fontStyle = FontStyle.Bold;
            RectTransform closeRect = Box("m_btn_Close", card, TR, TR, new Vector2(-20f, -20f), new Vector2(48f, 48f));
            MakeButton(assets, closeRect, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, new Vector2(0f, 2f), 24f, Color.white);

            LabelAt(font, "m_text_PetListLabel", card, TL, TL, new Vector2(28f, -82f), new Vector2(660f, 30f), "选一只萌宠小伙伴（共 8 只）", 21, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 1; i < PartyPet.KindCount; i++)
            {
                int idx = i - 1;
                int col = idx % 4, row = idx / 4;
                MakeButton(assets, Box("m_btn_Pet" + i, card, TL, TL, new Vector2(28f + col * 168f, -118f - row * 66f), new Vector2(160f, 56f)), "button_grey", PartyPet.Names[i], 18, font);
            }
            MakeButton(assets, Box("m_btn_Pet0", card, TL, TL, new Vector2(28f, -254f), new Vector2(664f, 46f)), "button_grey", "让小伙伴先在小屋休息", 18, font);

            LabelAt(font, "m_text_NameLabel", card, TL, TL, new Vector2(28f, -326f), new Vector2(660f, 30f), "给萌宠起个名字", 21, TextAnchor.MiddleLeft, InkSoft);
            MakeInput(assets, font, Box("m_input_PetName", card, TL, TL, new Vector2(28f, -362f), new Vector2(466f, 56f)), "起个可爱名字（如：小布丁）", 22, 8);
            MakeButton(assets, Box("m_btn_RandomName", card, TL, TL, new Vector2(508f, -362f), new Vector2(184f, 56f)), "button_yellow", "随机起名", 20, font);

            LabelAt(font, "m_text_CollarLabel", card, TL, TL, new Vector2(28f, -440f), new Vector2(660f, 30f), "项圈与泳圈颜色", 21, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 8; i++)
            {
                RectTransform sw = Box("m_btn_Collar" + i, card, TL, TL, new Vector2(34f + i * 83f, -480f), new Vector2(64f, 64f));
                Image ring = Sprite(assets, sw, "round", Ink, false);
                var button = sw.gameObject.AddComponent<Button>();
                button.targetGraphic = ring;
                Attach<PartyButtonFx>(sw.gameObject);
                Icon(assets, "m_img_Fill", sw, "round", CC, Vector2.zero, 52f, PartyWorldView.PetCollarColors[i]);
            }

            MakeButton(assets, Box("m_btn_Cancel", card, BR, BR, new Vector2(-248f, 26f), new Vector2(148f, 60f)), "button", "取消", 22, font);
            MakeButton(assets, Box("m_btn_Save", card, BR, BR, new Vector2(-28f, 26f), new Vector2(204f, 60f)), "button_green", "带它出发!", 22, font);
        }

        /// <summary>南岛「阳光萌趣商场」与随身背包界面：买买买 / 卖东西换金币 / 使用物品。</summary>
        public static void BuildShopUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.04f, 0.10f, 0.20f, 0.56f);
            dim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 6f), new Vector2(1020f, 690f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);

            Text title = LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(28f, -16f), new Vector2(560f, 48f), "阳光萌趣商场 · 买卖与背包", 32, TextAnchor.MiddleLeft, Ink);
            title.fontStyle = FontStyle.Bold;

            RectTransform coinPill = Box("m_go_CoinPill", card, TR, TR, new Vector2(-84f, -16f), new Vector2(226f, 48f));
            Sprite(assets, coinPill, "button_yellow", Color.white).raycastTarget = false;
            if (assets.GetSprite("icon_coin_pile") != null)
            {
                Image coinIco = Icon(assets, "m_img_CoinIco", coinPill, "icon_coin_pile", TL, new Vector2(14f, -9f), 30f, Color.white);
                coinIco.preserveAspect = true;
            }
            Text coinText = LabelAt(font, "m_text_Coins", coinPill, TL, TL, new Vector2(46f, -4f), new Vector2(170f, 40f), "金币：120", 21, TextAnchor.MiddleCenter, Color.white, true);
            coinText.fontStyle = FontStyle.Bold;

            RectTransform closeRect = Box("m_btn_Close", card, TR, TR, new Vector2(-20f, -18f), new Vector2(48f, 48f));
            MakeButton(assets, closeRect, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, new Vector2(0f, 2f), 24f, Color.white);

            string[] modes = { "买买买", "卖东西换币", "我的背包" };
            for (int i = 0; i < modes.Length; i++)
                MakeButton(assets, Box("m_btn_Mode" + i, card, TL, TL, new Vector2(28f + i * 188f, -76f), new Vector2(176f, 50f)), i == 0 ? "button" : "button_grey", modes[i], 20, font);
            LabelAt(font, "m_text_ModeTip", card, TL, TL, new Vector2(598f, -76f), new Vector2(394f, 50f), "去各岛采集小花/贝壳/宝石可高价卖出！", 16, TextAnchor.MiddleRight, InkSoft);

            RectTransform catRow = Box("m_go_CatRow", card, TL, TL, new Vector2(28f, -134f), new Vector2(720f, 44f));
            string[] cats = { "全部", "甜品屋", "玩具城", "萌宠屋", "精品馆" };
            for (int i = 0; i < cats.Length; i++)
                MakeButton(assets, Box("m_btn_Cat" + i, catRow, TL, TL, new Vector2(i * 126f, 0f), new Vector2(118f, 42f)), i == 0 ? "button_yellow" : "button_grey", cats[i], 16, font);

            MakeButton(assets, Box("m_btn_SellTreasures", card, TR, TR, new Vector2(-28f, -134f), new Vector2(228f, 44f)), "button_green", "一键卖出全部宝藏", 17, font);

            LabelAt(font, "m_text_Empty", card, CC, CC, new Vector2(0f, -18f), new Vector2(780f, 120f), "", 21, TextAnchor.MiddleCenter, InkSoft);

            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                RectTransform slot = Box("m_go_Slot" + i, card, TL, TL, new Vector2(28f + col * 488f, -188f - row * 106f), new Vector2(476f, 98f));
                Sprite(assets, slot, "panel_light", new Color(0.95f, 0.97f, 1f, 1f));

                RectTransform badge = Box("m_img_Badge", slot, TL, TL, new Vector2(12f, -16f), new Vector2(66f, 66f));
                Sprite(assets, badge, "round", new Color(1f, 0.45f, 0.58f, 1f), false).raycastTarget = false;
                Image itemIcon = Icon(assets, "m_img_ItemIcon", badge, "shop_item_1", CC, Vector2.zero, 52f, Color.white);
                itemIcon.preserveAspect = true;
                Text tag = Label(font, "m_text_Tag", badge, "甜", 24, TextAnchor.MiddleCenter, Color.white, true);
                tag.fontStyle = FontStyle.Bold;

                Text nameTxt = LabelAt(font, "m_text_ItemName", slot, TL, TL, new Vector2(88f, -10f), new Vector2(236f, 30f), "草莓奶油蛋糕", 20, TextAnchor.MiddleLeft, Ink);
                nameTxt.fontStyle = FontStyle.Bold;
                Text ownedTxt = LabelAt(font, "m_text_Owned", slot, TR, TR, new Vector2(-14f, -10f), new Vector2(132f, 26f), "已有 ×0", 15, TextAnchor.MiddleRight, InkSoft);
                ownedTxt.fontStyle = FontStyle.Bold;
                LabelAt(font, "m_text_ItemDesc", slot, TL, TL, new Vector2(88f, -42f), new Vector2(236f, 48f), "甜甜的粉红草莓小蛋糕", 14, TextAnchor.UpperLeft, InkSoft);
                MakeButton(assets, Box("m_btn_Action", slot, BR, BR, new Vector2(-12f, 12f), new Vector2(136f, 44f)), "button_yellow", "买 · 15币", 16, font);
            }

            MakeButton(assets, Box("m_btn_PrevPage", card, BL, BL, new Vector2(28f, 16f), new Vector2(138f, 44f)), "button_grey", "◀ 上一页", 17, font);
            LabelAt(font, "m_text_Page", card, BC, BC, new Vector2(0f, 18f), new Vector2(280f, 38f), "第 1 / 1 页", 18, TextAnchor.MiddleCenter, InkSoft);
            MakeButton(assets, Box("m_btn_NextPage", card, BR, BR, new Vector2(-28f, 16f), new Vector2(138f, 44f)), "button_grey", "下一页 ▶", 17, font);
        }

        /// <summary>嘉年华街机「萌宠打地鼠」小游戏界面。</summary>
        public static void BuildArcadeUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.04f, 0.10f, 0.20f, 0.58f);
            dim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 6f), new Vector2(960f, 650f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);

            Text title = LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(28f, -16f), new Vector2(520f, 48f), "萌宠打地鼠 · 嘉年华街机", 32, TextAnchor.MiddleLeft, Ink);
            title.fontStyle = FontStyle.Bold;

            RectTransform closeRect = Box("m_btn_Close", card, TR, TR, new Vector2(-20f, -18f), new Vector2(48f, 48f));
            MakeButton(assets, closeRect, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, new Vector2(0f, 2f), 24f, Color.white);

            Text score = LabelAt(font, "m_text_Score", card, TL, TL, new Vector2(32f, -72f), new Vector2(180f, 38f), "得分：0", 22, TextAnchor.MiddleLeft, Ink);
            score.fontStyle = FontStyle.Bold;
            Text combo = LabelAt(font, "m_text_Combo", card, TL, TL, new Vector2(228f, -72f), new Vector2(180f, 38f), "连击：0", 22, TextAnchor.MiddleLeft, new Color(0.86f, 0.42f, 0.12f));
            combo.fontStyle = FontStyle.Bold;
            Text timer = LabelAt(font, "m_text_Timer", card, TL, TL, new Vector2(424f, -72f), new Vector2(210f, 38f), "剩余：20.0 秒", 22, TextAnchor.MiddleLeft, new Color(0.11f, 0.46f, 0.86f));
            timer.fontStyle = FontStyle.Bold;
            Text best = LabelAt(font, "m_text_Best", card, TR, TR, new Vector2(-32f, -72f), new Vector2(220f, 38f), "最高纪录：0", 20, TextAnchor.MiddleRight, InkSoft);
            best.fontStyle = FontStyle.Bold;

            Text feedback = LabelAt(font, "m_text_Feedback", card, TC, TC, new Vector2(0f, -118f), new Vector2(880f, 34f), "点冒出来的小萌宠加分，别点到打瞌睡的小蜜蜂~", 18, TextAnchor.MiddleCenter, InkSoft);
            feedback.fontStyle = FontStyle.Bold;
            feedback.resizeTextForBestFit = true;
            feedback.resizeTextMinSize = 13;
            feedback.resizeTextMaxSize = 18;

            for (int i = 0; i < 9; i++)
            {
                int col = i % 3, row = i / 3;
                RectTransform hole = Box("m_btn_Hole" + i, card, TL, TL, new Vector2(48f + col * 298f, -160f - row * 134f), new Vector2(268f, 122f));
                Image holeBg = Sprite(assets, hole, "panel_light", new Color(0.91f, 0.96f, 0.88f, 1f));
                var btn = hole.gameObject.AddComponent<Button>();
                btn.targetGraphic = holeBg;
                Attach<PartyButtonFx>(hole.gameObject);

                RectTransform burrow = Box("m_img_Burrow", hole, BC, BC, new Vector2(0f, 35f), new Vector2(166f, 16f));
                Sprite(assets, burrow, "round", new Color(0.45f, 0.31f, 0.20f, 0.82f), false).raycastTarget = false;

                RectTransform mole = Box("m_img_Mole", hole, TC, TC, new Vector2(0f, -8f), new Vector2(158f, 60f));
                Sprite(assets, mole, "panel_light", new Color(0.32f, 0.78f, 0.98f, 1f), false).raycastTarget = false;
                Image portrait = Icon(assets, "m_img_MolePortrait", mole, "arcade_pet_0", TL, new Vector2(12f, -6f), 48f, Color.white);
                portrait.preserveAspect = true;
                Text moleIcon = LabelAt(font, "m_text_MoleIcon", mole, TR, TR, new Vector2(-10f, -6f), new Vector2(88f, 48f), "小狗", 21, TextAnchor.MiddleCenter, Color.white, true);
                moleIcon.fontStyle = FontStyle.Bold;

                Text moleName = LabelAt(font, "m_text_MoleName", hole, BC, BC, new Vector2(0f, 6f), new Vector2(244f, 24f), "草丛洞穴", 15, TextAnchor.MiddleCenter, InkSoft);
                moleName.fontStyle = FontStyle.Bold;

                Text popDelta = LabelAt(font, "m_text_PopDelta", hole, TR, TR, new Vector2(-8f, -6f), new Vector2(58f, 26f), "+10", 16, TextAnchor.MiddleRight, new Color(0.10f, 0.58f, 0.24f));
                popDelta.fontStyle = FontStyle.Bold;
                popDelta.gameObject.SetActive(false);
            }

            LabelAt(font, "m_text_Rule", card, BL, BL, new Vector2(32f, 20f), new Vector2(610f, 40f), "每局 20 秒 · 金宠双倍 + 连击奖励 · 自动发放 5~30 金币！", 17, TextAnchor.MiddleLeft, InkSoft);
            MakeButton(assets, Box("m_btn_Start", card, BR, BR, new Vector2(-32f, 16f), new Vector2(210f, 50f)), "button_green", "再来一局", 20, font);
        }

        /// <summary>6 号岛童话邮筒「每日海岛小冒险」心愿单界面。</summary>
        public static void BuildMailboxUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.04f, 0.10f, 0.20f, 0.56f);
            dim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 6f), new Vector2(960f, 640f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);

            Text title = LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(28f, -16f), new Vector2(560f, 48f), "童话邮筒 · 每日海岛小冒险", 32, TextAnchor.MiddleLeft, Ink);
            title.fontStyle = FontStyle.Bold;

            RectTransform coinPill = Box("m_go_CoinPill", card, TR, TR, new Vector2(-84f, -16f), new Vector2(226f, 48f));
            Sprite(assets, coinPill, "button_yellow", Color.white).raycastTarget = false;
            if (assets.GetSprite("icon_coin_pile") != null)
            {
                Image coinIco = Icon(assets, "m_img_CoinIco", coinPill, "icon_coin_pile", TL, new Vector2(14f, -9f), 30f, Color.white);
                coinIco.preserveAspect = true;
            }
            Text coinText = LabelAt(font, "m_text_Coins", coinPill, TL, TL, new Vector2(46f, -4f), new Vector2(170f, 40f), "金币：120", 21, TextAnchor.MiddleCenter, Color.white, true);
            coinText.fontStyle = FontStyle.Bold;

            RectTransform closeRect = Box("m_btn_Close", card, TR, TR, new Vector2(-20f, -18f), new Vector2(48f, 48f));
            MakeButton(assets, closeRect, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, new Vector2(0f, 2f), 24f, Color.white);

            Text summary = LabelAt(font, "m_text_Summary", card, TL, TL, new Vector2(28f, -72f), new Vector2(900f, 36f), "已完成 0 / 6 项海岛小冒险", 19, TextAnchor.MiddleLeft, InkSoft);
            summary.fontStyle = FontStyle.Bold;

            for (int i = 0; i < 6; i++)
            {
                int col = i % 2, row = i / 2;
                RectTransform slot = Box("m_go_Quest" + i, card, TL, TL, new Vector2(28f + col * 462f, -118f - row * 148f), new Vector2(442f, 134f));
                Sprite(assets, slot, "panel_light", new Color(0.95f, 0.97f, 1f, 1f));

                RectTransform dot = Box("m_img_DoneDot", slot, TL, TL, new Vector2(14f, -16f), new Vector2(20f, 20f));
                Sprite(assets, dot, "round", new Color(0.76f, 0.82f, 0.90f), false).raycastTarget = false;

                Text qTitle = LabelAt(font, "m_text_Title", slot, TL, TL, new Vector2(42f, -10f), new Vector2(256f, 30f), "小小采集家", 20, TextAnchor.MiddleLeft, Ink);
                qTitle.fontStyle = FontStyle.Bold;

                Text qProg = LabelAt(font, "m_text_Prog", slot, TR, TR, new Vector2(-14f, -10f), new Vector2(116f, 28f), "0 / 3", 17, TextAnchor.MiddleRight, InkSoft);
                qProg.fontStyle = FontStyle.Bold;

                Text qDesc = LabelAt(font, "m_text_Desc", slot, TL, TL, new Vector2(18f, -44f), new Vector2(406f, 38f), "在草地或沙滩采集小花/贝壳", 15, TextAnchor.UpperLeft, InkSoft);
                qDesc.resizeTextForBestFit = true;
                qDesc.resizeTextMinSize = 12;
                qDesc.resizeTextMaxSize = 15;

                if (assets.GetSprite("icon_chest_epic") != null)
                {
                    Image chestIco = Icon(assets, "m_img_RewardChest", slot, "icon_chest_epic", BL, new Vector2(16f, 18f), 28f, Color.white);
                    chestIco.preserveAspect = true;
                }
                Text qReward = LabelAt(font, "m_text_Reward", slot, BL, BL, new Vector2(48f, 16f), new Vector2(180f, 32f), "奖励 +25 金币", 16, TextAnchor.MiddleLeft, new Color(0.86f, 0.44f, 0.12f));
                qReward.fontStyle = FontStyle.Bold;

                MakeButton(assets, Box("m_btn_Claim", slot, BR, BR, new Vector2(-14f, 12f), new Vector2(148f, 42f)), "button_grey", "进行中", 16, font);
            }

            LabelAt(font, "m_text_FootTip", card, BL, BL, new Vector2(28f, 20f), new Vector2(610f, 36f), "小贴士：去各座海岛游玩互动，心愿单会自动打卡哦~", 16, TextAnchor.MiddleLeft, InkSoft);
            RectTransform resetBtn = Box("m_btn_ResetRound", card, BR, BR, new Vector2(-28f, 16f), new Vector2(232f, 46f));
            MakeButton(assets, resetBtn, "button_yellow", "开启新一轮冒险", 18, font);
            resetBtn.gameObject.SetActive(false);
        }

        /// <summary>6 号岛「梦幻家园 · 专属小屋与庭院 DIY」界面：上下轻量化浮条，中央通透直接点地摆放。</summary>
        public static void BuildHomeUI(Transform parent, PartyCatalog assets, Font font)
        {
            // 顶部栏
            RectTransform topBar = Box("m_go_TopBar", parent, TC, TC, new Vector2(0f, -12f), new Vector2(1120f, 62f));
            Sprite(assets, topBar, "panel_light", Color.white);
            Text homeTitle = LabelAt(font, "m_text_HomeTitle", topBar, TL, TL, new Vector2(18f, -10f), new Vector2(330f, 42f), "梦幻家园 DIY · 11/48", 21, TextAnchor.MiddleLeft, Ink);
            homeTitle.fontStyle = FontStyle.Bold;
            homeTitle.resizeTextForBestFit = true;
            homeTitle.resizeTextMinSize = 14;
            homeTitle.resizeTextMaxSize = 21;

            RectTransform coinPill = Box("m_go_CoinsPill", topBar, TL, TL, new Vector2(356f, -11f), new Vector2(140f, 40f));
            Sprite(assets, coinPill, "button_yellow", Color.white).raycastTarget = false;
            Text coinsTxt = Label(font, "m_text_HomeCoins", coinPill, "金币 120", 17, TextAnchor.MiddleCenter, Color.white, true);
            coinsTxt.fontStyle = FontStyle.Bold;

            MakeButton(assets, Box("m_btn_OrbitLeft", topBar, TL, TL, new Vector2(506f, -10f), new Vector2(64f, 42f)), "button_grey", "左转", 16, font);
            MakeButton(assets, Box("m_btn_OrbitRight", topBar, TL, TL, new Vector2(576f, -10f), new Vector2(64f, 42f)), "button_grey", "右转", 16, font);
            MakeButton(assets, Box("m_btn_GoHome", topBar, TR, TR, new Vector2(-258f, -10f), new Vector2(132f, 42f)), "button_yellow", "回家逛逛", 17, font);
            MakeButton(assets, Box("m_btn_Photo", topBar, TR, TR, new Vector2(-140f, -10f), new Vector2(110f, 42f)), "button_green", "拍照留念", 17, font);
            MakeButton(assets, Box("m_btn_HomeClose", topBar, TR, TR, new Vector2(-18f, -10f), new Vector2(114f, 42f)), "button_red", "完成离开", 17, font);

            // 中下选中家具操作浮条（仅点选已摆家具时展开）
            RectTransform selBar = Box("m_go_SelectBar", parent, BC, BC, new Vector2(0f, 226f), new Vector2(620f, 54f));
            Sprite(assets, selBar, "panel_light", Color.white);
            Text selName = LabelAt(font, "m_text_SelName", selBar, TL, TL, new Vector2(16f, -8f), new Vector2(210f, 38f), "已选家具", 17, TextAnchor.MiddleLeft, Ink);
            selName.fontStyle = FontStyle.Bold;
            selName.resizeTextForBestFit = true;
            selName.resizeTextMinSize = 13;
            selName.resizeTextMaxSize = 17;
            MakeButton(assets, Box("m_btn_SelRotate", selBar, TL, TL, new Vector2(234f, -8f), new Vector2(116f, 38f)), "button", "旋转 R", 16, font);
            MakeButton(assets, Box("m_btn_SelMove", selBar, TL, TL, new Vector2(358f, -8f), new Vector2(116f, 38f)), "button_yellow", "移动位置", 16, font);
            MakeButton(assets, Box("m_btn_SelDelete", selBar, TL, TL, new Vector2(482f, -8f), new Vector2(118f, 38f)), "button_red", "收起", 16, font);
            selBar.gameObject.SetActive(false);

            // 底部 DIY 工具坞
            RectTransform dock = Box("m_go_Dock", parent, BC, BC, new Vector2(0f, 10f), new Vector2(1260f, 210f));
            Sprite(assets, dock, "panel_light", Color.white);
            Attach<PartyPop>(dock.gameObject);

            string[] tabs = { "全部", "卧室", "客厅", "装饰", "庭院", "换风格" };
            for (int i = 0; i < tabs.Length; i++)
                MakeButton(assets, Box("m_btn_Tab" + i, dock, TL, TL, new Vector2(18f + i * 94f, -12f), new Vector2(88f, 40f)), i == 0 ? "button_yellow" : "button_grey", tabs[i], 15, font);

            LabelAt(font, "m_text_DockTip", dock, TL, TL, new Vector2(586f, -12f), new Vector2(142f, 40f), "点绿格摆 · R旋转", 13, TextAnchor.MiddleCenter, InkSoft);
            Text dockTipTxt = dock.Find("m_text_DockTip")?.GetComponent<Text>();
            if (dockTipTxt != null) { dockTipTxt.resizeTextForBestFit = true; dockTipTxt.resizeTextMinSize = 10; dockTipTxt.resizeTextMaxSize = 13; }
            MakeButton(assets, Box("m_btn_SelectMode", dock, TR, TR, new Vector2(-412f, -12f), new Vector2(114f, 40f)), "button_grey", "点选调整", 15, font);
            MakeButton(assets, Box("m_btn_Rotate", dock, TR, TR, new Vector2(-290f, -12f), new Vector2(114f, 40f)), "button", "旋转 0度", 15, font);
            MakeButton(assets, Box("m_btn_ResetDefault", dock, TR, TR, new Vector2(-146f, -12f), new Vector2(136f, 40f)), "button_green", "恢复默认", 15, font);
            MakeButton(assets, Box("m_btn_ClearAll", dock, TR, TR, new Vector2(-18f, -12f), new Vector2(120f, 40f)), "button_red", "清空重搭", 15, font);

            RectTransform itemRow = Box("m_go_ItemRow", dock, BC, BC, new Vector2(0f, 12f), new Vector2(1224f, 140f));
            MakeButton(assets, Box("m_btn_PrevPage", itemRow, TL, TL, new Vector2(0f, -28f), new Vector2(52f, 84f)), "button_grey", "<", 24, font);
            MakeButton(assets, Box("m_btn_NextPage", itemRow, TR, TR, new Vector2(0f, -28f), new Vector2(52f, 84f)), "button_grey", ">", 24, font);
            for (int i = 0; i < 7; i++)
            {
                RectTransform card = Box("m_btn_Card" + i, itemRow, TL, TL, new Vector2(60f + i * 158f, -6f), new Vector2(150f, 128f));
                Image cardBg = Sprite(assets, card, "panel_light", Color.white);
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardBg;
                Attach<PartyButtonFx>(card.gameObject);

                RectTransform zonePill = Box("m_img_ZonePill", card, TL, TL, new Vector2(8f, -8f), new Vector2(48f, 22f));
                Sprite(assets, zonePill, "button", Color.white).raycastTarget = false;
                Text zoneTxt = Label(font, "m_text_Zone", zonePill, "室内", 12, TextAnchor.MiddleCenter, Color.white, true);
                zoneTxt.fontStyle = FontStyle.Bold;
                zoneTxt.rectTransform.offsetMin = Vector2.zero;
                zoneTxt.rectTransform.offsetMax = Vector2.zero;

                Text copyTxt = LabelAt(font, "m_text_Copy", card, TR, TR, new Vector2(-8f, -8f), new Vector2(72f, 22f), "0/2", 12, TextAnchor.MiddleRight, InkSoft);
                copyTxt.fontStyle = FontStyle.Bold;

                Image itemIcon = Icon(assets, "m_img_ItemIcon", card, "home_ico_bed", CC, new Vector2(0f, 14f), 40f, Color.white);
                itemIcon.preserveAspect = true;

                Text nameTxt = LabelAt(font, "m_text_ItemName", card, CC, CC, new Vector2(0f, -15f), new Vector2(138f, 24f), "甜梦公主床", 15, TextAnchor.MiddleCenter, Ink);
                nameTxt.fontStyle = FontStyle.Bold;
                nameTxt.resizeTextForBestFit = true;
                nameTxt.resizeTextMinSize = 11;
                nameTxt.resizeTextMaxSize = 15;

                RectTransform statusBar = Box("m_img_StatusBar", card, BC, BC, new Vector2(0f, 6f), new Vector2(132f, 30f));
                Sprite(assets, statusBar, "button_green", Color.white).raycastTarget = false;
                Text priceTxt = Label(font, "m_text_Price", statusBar, "点击摆放", 14, TextAnchor.MiddleCenter, Color.white, true);
                priceTxt.fontStyle = FontStyle.Bold;
                priceTxt.rectTransform.offsetMin = new Vector2(4f, 4f);
                priceTxt.rectTransform.offsetMax = new Vector2(-4f, -2f);
            }

            RectTransform styleRow = Box("m_go_StyleRow", dock, BC, BC, new Vector2(0f, 12f), new Vector2(1224f, 140f));
            for (int i = 0; i < PartyHomeCatalog.StyleCount; i++)
            {
                RectTransform stCard = Box("m_btn_Style" + i, styleRow, TL, TL, new Vector2(34f + i * 294f, -8f), new Vector2(274f, 124f));
                Image stBg = Sprite(assets, stCard, "panel_light", Color.white);
                var stBtn = stCard.gameObject.AddComponent<Button>();
                stBtn.targetGraphic = stBg;
                Attach<PartyButtonFx>(stCard.gameObject);

                Sprite(assets, Box("m_img_SwatchWall", stCard, TL, TL, new Vector2(22f, -14f), new Vector2(68f, 28f)), "panel_light", Color.white).raycastTarget = false;
                Sprite(assets, Box("m_img_SwatchRoof", stCard, TL, TL, new Vector2(102f, -14f), new Vector2(68f, 28f)), "panel_light", Color.white).raycastTarget = false;
                Sprite(assets, Box("m_img_SwatchFloor", stCard, TL, TL, new Vector2(182f, -14f), new Vector2(68f, 28f)), "panel_light", Color.white).raycastTarget = false;

                Text stName = LabelAt(font, "m_text_StyleName", stCard, TL, TL, new Vector2(22f, -50f), new Vector2(230f, 34f), "奶油童话屋", 20, TextAnchor.MiddleCenter, Ink);
                stName.fontStyle = FontStyle.Bold;
                Text stTag = LabelAt(font, "m_text_StyleTag", stCard, BC, BC, new Vector2(0f, 10f), new Vector2(220f, 28f), "点击切换风格", 15, TextAnchor.MiddleCenter, InkSoft);
                stTag.fontStyle = FontStyle.Bold;
            }
            styleRow.gameObject.SetActive(false);
        }

        /// <summary>断线遮罩窗口。</summary>
        public static void BuildOverlay(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform shadeRect = Stretch("m_img_Dim", parent);
            shadeRect.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.1f, 0.2f, 0.62f);
            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 10f), new Vector2(640f, 240f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);
            RectTransform fill = Stretch("m_img_CardFill", card);
            fill.offsetMin = new Vector2(10f, 10f);
            fill.offsetMax = new Vector2(-10f, -10f);
            Image fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = new Color(0.97f, 0.985f, 1f, 1f);
            fillImg.raycastTarget = false;
            Text overlayText = Label(font, "m_text_Overlay", card, "", 26, TextAnchor.MiddleCenter, Ink);
            overlayText.rectTransform.offsetMin = new Vector2(24f, 84f);
            overlayText.rectTransform.offsetMax = new Vector2(-24f, -18f);
            overlayText.resizeTextForBestFit = true;
            overlayText.resizeTextMinSize = 18;
            overlayText.resizeTextMaxSize = 28;
            RectTransform backBtn = Box("m_btn_BackLogin", card, BC, BC, new Vector2(0f, 20f), new Vector2(240f, 54f));
            MakeButton(assets, backBtn, "button_yellow", "返回登录", 23, font);
            backBtn.gameObject.SetActive(false);
        }

        /// <summary>顶部提示条窗口。</summary>
        public static void BuildToast(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform toast = Box("m_go_Toast", parent, TC, TC, new Vector2(0f, -176f), new Vector2(640f, 68f));
            Sprite(assets, toast, "panel", Color.white).raycastTarget = false;
            Text toastText = Label(font, "m_text_Toast", toast, "", 20, TextAnchor.MiddleCenter, Color.white);
            toastText.rectTransform.offsetMin = new Vector2(20f, 8f);
            toastText.rectTransform.offsetMax = new Vector2(-20f, -8f);
            toastText.resizeTextForBestFit = true;
            toastText.resizeTextMinSize = 14;
            toastText.resizeTextMaxSize = 20;
            var group = toast.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
        }

        /// <summary>加载窗口：全屏蓝底 + 进度条 + 百分比。</summary>
        public static void BuildLoading(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform rect = Stretch("m_img_Back", parent);
            rect.gameObject.AddComponent<Image>().color = new Color(0.24f, 0.55f, 0.94f);
            LabelAt(font, "m_text_Title", rect, CC, CC, new Vector2(0f, 120f), new Vector2(900f, 100f), "派对小岛", 72, TextAnchor.MiddleCenter, Color.white, true).fontStyle = FontStyle.Bold;
            RectTransform bar = Box("m_go_BarBack", rect, CC, CC, new Vector2(0f, -40f), new Vector2(560f, 26f));
            Sprite(assets, bar, "bar_back", Color.white).raycastTarget = false;
            RectTransform fill = Box("m_img_BarFill", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(560f, 26f));
            Sprite(assets, fill, "bar_fill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_Progress", rect, CC, CC, new Vector2(0f, -90f), new Vector2(560f, 40f), "0%", 24, TextAnchor.MiddleCenter, Color.white);
        }

        /// <summary>名字牌层：所有名字牌、聊天气泡、飘字都造在这两个容器下。</summary>
        public static void BuildNameplates(Transform parent)
        {
            Stretch("m_go_Plates", parent);
            Stretch("m_go_Popups", parent);
        }

        /// <summary>单个名字牌（运行时动态创建）。</summary>
        public static void BuildPlate(PartyCatalog assets, Font font, RectTransform plate, int id)
        {
            Image bg = Sprite(assets, Stretch("m_img_Bg", plate), "panel", new Color(0.09f, 0.2f, 0.31f, 0.84f));
            bg.raycastTarget = false;
            Text name = MakeText(font, Stretch("m_text_Name", plate), "", 18, TextAnchor.MiddleCenter, Color.white, true);
            name.rectTransform.anchoredPosition = new Vector2(8f, 0f);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            name.fontStyle = FontStyle.Bold;
            Icon(assets, "m_img_Dot", plate, "round", CC, Vector2.zero, 12f, Color.white);
            LabelAt(font, "m_text_Me", plate, TC, BC, new Vector2(0f, 4f), new Vector2(60f, 20f), "▼", 16, TextAnchor.MiddleCenter, Gold, true);
            RectTransform bubble = Box("m_go_Bubble", plate, TC, BC, new Vector2(0f, 28f), new Vector2(280f, 54f));
            Sprite(assets, bubble, "bubble", Color.white).raycastTarget = false;
            var bubblePop = Attach<PartyPop>(bubble.gameObject);
            if (bubblePop != null) bubblePop.Duration = 0.18f;
            Label(font, "m_text_BubbleText", bubble, "", 19, TextAnchor.MiddleCenter, Ink);
            bubble.gameObject.SetActive(false);
        }

        static readonly (int group, string sprite)[] MinimapIcons =
        {
            (ParkGroup.Gate, "park_mapicon_gate"),
            (ParkGroup.Market, "park_mapicon_shop"),
            (ParkGroup.House, "park_mapicon_house"),
            (ParkGroup.Cafe, "park_mapicon_cafe"),
            (ParkGroup.Rockery, "park_mapicon_rockery"),
            (ParkGroup.Slide, "park_mapicon_slide"),
            (ParkGroup.Trampoline, "park_mapicon_trampoline"),
            (ParkGroup.Swing, "park_mapicon_swing"),
            (ParkGroup.Coaster, "park_mapicon_coaster"),
            (ParkGroup.WaterPark, "park_mapicon_waterpark"),
            (ParkGroup.GlassWalk, "park_mapicon_glasswalk"),
            (ParkGroup.FerrisWheel, "park_mapicon_coaster")
        };

        /// <summary>角落小地图与 M 键大地图窗口。</summary>
        public static void BuildMinimap(Transform parent, PartyCatalog assets, Font font)
        {
            const float miniW = 220f, miniH = 140f;
            const float viewW = 208f, viewH = 128f;
            const float miniMapW = 540f;
            float miniMapH = ParkMinimapMath.MapHeight(miniMapW);

            RectTransform mini = Box("m_go_MiniPanel", parent, TL, TL, new Vector2(24f, -140f), new Vector2(miniW, miniH));
            Image miniBg = Sprite(assets, mini, "panel", Color.white);
            var miniBtn = mini.gameObject.AddComponent<Button>();
            miniBtn.targetGraphic = miniBg;
            Attach<PartyButtonFx>(mini.gameObject);

            RectTransform viewport = Box("m_go_MiniViewport", mini, CC, CC, Vector2.zero, new Vector2(viewW, viewH));
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform miniMap = Box("m_go_MiniMap", viewport, CC, CC, Vector2.zero, new Vector2(miniMapW, miniMapH));
            RectTransform miniBaseRect = Box("m_img_MiniBase", miniMap, CC, CC, Vector2.zero, new Vector2(miniMapW, miniMapH));
            Sprite(assets, miniBaseRect, ParkAssetList.MinimapBase, Color.white, false).raycastTarget = false;
            for (int i = 0; i < MinimapIcons.Length; i++)
            {
                ParkFacility f = PartyParkLevel.Facilities[MinimapIcons[i].group];
                ParkMinimapMath.WorldToMap(f.Center.X.ToFloat(), f.Center.Z.ToFloat(), miniMapW, out float ix, out float iy);
                Icon(assets, "Icon_" + i, miniMap, MinimapIcons[i].sprite, CC, new Vector2(ix, iy), 12f, Color.white);
            }
            Stretch("m_go_MiniDots", miniMap);
            Icon(assets, "m_img_MiniArrow", miniMap, ParkAssetList.MinimapArrow, CC, Vector2.zero, 18f, Color.white);
            Text miniHint = LabelAt(font, "m_text_MiniHint", mini, BR, BR, new Vector2(-10f, 7f), new Vector2(88f, 22f), "M 地图", 14, TextAnchor.LowerRight, Color.white, false);
            miniHint.fontStyle = FontStyle.Bold;
            AddMapOutline(miniHint);

            // 全岛大地图（默认关闭）
            RectTransform bigPanel = Stretch("m_go_BigPanel", parent);
            RectTransform bigDim = Stretch("m_img_BigDim", bigPanel);
            var dimImg = bigDim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.04f, 0.1f, 0.2f, 0.55f);
            bigDim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", bigPanel, CC, CC, new Vector2(0f, 2f), new Vector2(760f, 716f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);
            Text title = LabelAt(font, "m_text_Title", card, TC, TC, new Vector2(-24f, -12f), new Vector2(670f, 42f), "派对小岛 · 八岛全览图（按 M 或点空白处关闭）", 23, TextAnchor.MiddleLeft, Ink);
            title.fontStyle = FontStyle.Bold;

            RectTransform closeRect = Box("m_btn_BigClose", card, TR, TR, new Vector2(-18f, -14f), new Vector2(44f, 44f));
            MakeButton(assets, closeRect, "button_red", "", 18, font);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, new Vector2(0f, 2f), 22f, Color.white);

            const float bigMapW = 600f;
            float bigMapH = ParkMinimapMath.MapHeight(bigMapW);
            RectTransform bigMap = Box("m_go_BigMap", card, BC, BC, new Vector2(0f, 118f), new Vector2(bigMapW, bigMapH));
            RectTransform bigBase = Box("m_img_BigBase", bigMap, CC, CC, Vector2.zero, new Vector2(bigMapW, bigMapH));
            Sprite(assets, bigBase, ParkAssetList.MinimapBase, Color.white, false).raycastTarget = false;
            Stretch("m_go_BigDots", bigMap);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < MinimapIcons.Length; i++)
                {
                    int group = MinimapIcons[i].group;
                    ParkFacility f = PartyParkLevel.Facilities[group];
                    ParkMinimapMath.WorldToMap(f.Center.X.ToFloat(), f.Center.Z.ToFloat(), bigMapW, out float ix, out float iy);
                    float dx = 0f, dy = 0f, ldx = 0f, ldy = 0f;
                    bool labelAbove = false;
                    bool showLabel = false;
                    switch (group)
                    {
                        case ParkGroup.Gate: dx = -12f; dy = 8f; break;
                        case ParkGroup.Market: dx = 4f; dy = 0f; break;
                        case ParkGroup.House: dx = -6f; dy = 0f; break;
                        case ParkGroup.Cafe: dx = 6f; dy = 0f; break;
                        case ParkGroup.Rockery: dx = 4f; dy = 4f; break;
                        case ParkGroup.Slide: dx = -6f; dy = 4f; break;
                        case ParkGroup.Trampoline: dx = 0f; dy = -2f; break;
                        case ParkGroup.Swing: dx = 6f; dy = 4f; break;
                        case ParkGroup.Coaster: dx = 0f; dy = 4f; ldx = -12f; ldy = 14f; labelAbove = true; showLabel = true; break;
                        case ParkGroup.WaterPark: dx = 10f; dy = -16f; ldx = 14f; ldy = -18f; labelAbove = false; showLabel = true; break;
                        case ParkGroup.GlassWalk: dx = 10f; dy = 12f; ldx = 22f; ldy = 4f; labelAbove = true; showLabel = true; break;
                        case ParkGroup.FerrisWheel: dx = 0f; dy = 4f; ldx = 14f; ldy = 14f; labelAbove = true; showLabel = true; break;
                    }
                    if (pass == 0)
                    {
                        Icon(assets, "BigIcon_" + i, bigMap, MinimapIcons[i].sprite, CC, new Vector2(ix + dx, iy + dy), 13f, Color.white);
                    }
                    else if (showLabel)
                    {
                        Text lbl = labelAbove
                            ? LabelAt(font, "BigLabel_" + i, bigMap, CC, BC, new Vector2(ix + ldx, iy + ldy + 8f), new Vector2(96f, 18f), f.Name, 12, TextAnchor.LowerCenter, Color.white, false)
                            : LabelAt(font, "BigLabel_" + i, bigMap, CC, TC, new Vector2(ix + ldx, iy + ldy - 8f), new Vector2(96f, 18f), f.Name, 12, TextAnchor.UpperCenter, Color.white, false);
                        lbl.fontStyle = FontStyle.Bold;
                        AddMapOutline(lbl);
                    }
                }
            }
            for (int i = 0; i < ParkMinimapMath.MainNames.Length; i++)
            {
                if (i == 4) continue;
                float wx = ParkMinimapMath.MainSpots[i, 0];
                float wz = ParkMinimapMath.MainSpots[i, 1];
                string mText = ParkMinimapMath.MainNames[i];
                if (i == 0) { wx = -2.5f; wz = -4.8f; }
                else if (i == 1) { wx = 15.5f; wz = -14.0f; }
                else if (i == 3) { mText = "东游乐园"; wx = 55f; wz = 1f; }
                else if (i == 5) { wx = -41f; wz = 9.5f; }
                else if (i == 9) { wx = 0f; wz = -31.5f; }
                ParkMinimapMath.WorldToMap(wx, wz, bigMapW, out float mx, out float my);
                Text mlbl = LabelAt(font, "MainLabel_" + i, bigMap, CC, CC, new Vector2(mx, my), new Vector2(116f, 22f), mText, 12, TextAnchor.MiddleCenter, Color.white, false);
                mlbl.fontStyle = FontStyle.Bold;
                AddMapOutline(mlbl);
            }
            Icon(assets, "m_img_BigArrow", bigMap, ParkAssetList.MinimapArrow, CC, Vector2.zero, 28f, Color.white);
            string[] warpNames = { "主城广场", "东游乐园", "西海滨岛", "北天空岛", "南商场岛", "梦幻家园", "赛跑田径", "极速赛车" };
            string[] warpSprites = { "button_yellow", "button", "button_green", "button", "button_yellow", "button_green", "button_red", "button" };
            for (int i = 0; i < warpNames.Length; i++)
            {
                int row = i / 4;
                int col = i % 4;
                float wx = (col - 1.5f) * 172f;
                float wy = row == 0 ? 64f : 14f;
                RectTransform wb = Box("m_btn_Warp" + (i + 1), card, BC, BC, new Vector2(wx, wy), new Vector2(162f, 42f));
                MakeButton(assets, wb, warpSprites[i], warpNames[i], 15, font);
            }
            bigPanel.gameObject.SetActive(false);
        }

        static void AddMapOutline(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.09f, 0.18f, 0.96f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>触屏控件窗口（TouchControlsUI）：左下摇杆、右下动作与表情盘、右上聊天与地图按钮。</summary>
        public static void BuildTouchControls(Transform root, PartyCatalog assets, Font font)
        {
            RectTransform safe = Stretch("m_rect_SafeArea", root);

            RectTransform stick = Box("m_rect_Stick", safe, BL, CC,
                new Vector2(TouchControlsUI.Margin + TouchControlsUI.DesignStick * 0.5f, TouchControlsUI.Margin + TouchControlsUI.DesignStick * 0.5f),
                new Vector2(TouchControlsUI.DesignStick, TouchControlsUI.DesignStick));
            Sprite(assets, Stretch("m_img_StickBase", stick), "round", new Color(0.14f, 0.22f, 0.36f, 0.46f), false);
            float knobSize = TouchControlsUI.DesignStick * TouchControlsUI.KnobScale;
            Sprite(assets, Box("m_img_StickKnob", stick, CC, CC, Vector2.zero, new Vector2(knobSize, knobSize)), "round", new Color(1f, 1f, 1f, 0.90f), false).raycastTarget = false;

            RectTransform actions = Box("m_go_Actions", safe, BR, BR, Vector2.zero, Vector2.zero);
            TouchRoundButton(assets, font, "m_btn_Jump", actions, "跳", new Color(0.28f, 0.78f, 0.44f, 0.86f));
            TouchRoundButton(assets, font, "m_btn_Dash", actions, "翻滚", new Color(0.14f, 0.22f, 0.36f, 0.64f));
            TouchRoundButton(assets, font, "m_btn_Grab", actions, "抓举", new Color(0.14f, 0.22f, 0.36f, 0.64f));
            TouchRoundButton(assets, font, "m_btn_Emote", actions, "表情", new Color(0.14f, 0.22f, 0.36f, 0.64f));

            RectTransform tray = Box("m_go_EmoteTray", actions, CC, CC, Vector2.zero, Vector2.zero);
            for (int i = 0; i < EmoteLabels.Length; i++)
                TouchRoundButton(assets, font, "m_btn_Emote" + (i + 1), tray, EmoteLabels[i], new Color(0.14f, 0.22f, 0.36f, 0.70f), "emote_" + (i + 1));
            tray.gameObject.SetActive(false);

            RectTransform topRight = Box("m_go_TopRight", safe, TR, TR, Vector2.zero, Vector2.zero);
            TouchRoundButton(assets, font, "m_btn_Chat", topRight, "聊天", new Color(0.14f, 0.22f, 0.36f, 0.64f));
            TouchRoundButton(assets, font, "m_btn_Map", topRight, "地图", new Color(0.14f, 0.22f, 0.36f, 0.64f));
        }

        static void TouchRoundButton(PartyCatalog assets, Font font, string name, Transform parent, string label, Color tint, string iconSprite = null)
        {
            RectTransform rect = Box(name, parent, CC, CC, Vector2.zero, new Vector2(TouchControlsUI.DesignButton, TouchControlsUI.DesignButton));
            Image image = Sprite(assets, rect, "round", tint, false);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            if (iconSprite != null) Icon(assets, "m_img_Icon", rect, iconSprite, CC, new Vector2(0f, 14f), 40f, Color.white);
            Text text = Label(font, "m_text_Label", rect, label, iconSprite != null ? 15 : 24, TextAnchor.MiddleCenter, Color.white, true);
            text.fontStyle = FontStyle.Bold;
            if (iconSprite != null)
            {
                text.rectTransform.offsetMin = new Vector2(4f, 6f);
                text.rectTransform.offsetMax = new Vector2(-4f, -54f);
            }
            else
            {
                text.rectTransform.offsetMin = Vector2.zero;
                text.rectTransform.offsetMax = Vector2.zero;
            }
        }

        /// <summary>萌趣拍立得「海岛自拍」界面（PhotoUI）。</summary>
        public static void BuildPhotoUI(Transform root, PartyCatalog assets, Font font)
        {
            // 1. 主题相框叠加层（所有边框与贴纸禁用 raycastTarget，让中央 3D 区域可自由拖拽旋转）
            RectTransform overlay = Stretch("m_go_FrameOverlay", root);
            RectTransform topR = (RectTransform)new GameObject("m_img_Top", typeof(RectTransform)).transform;
            topR.SetParent(overlay, false);
            topR.anchorMin = new Vector2(0f, 1f); topR.anchorMax = new Vector2(1f, 1f); topR.pivot = TC;
            topR.anchoredPosition = Vector2.zero; topR.sizeDelta = new Vector2(0f, 28f);
            topR.gameObject.AddComponent<Image>().color = new Color(0.99f, 0.97f, 0.93f, 0.98f);
            topR.GetComponent<Image>().raycastTarget = false;

            RectTransform botR = (RectTransform)new GameObject("m_img_Bottom", typeof(RectTransform)).transform;
            botR.SetParent(overlay, false);
            botR.anchorMin = new Vector2(0f, 0f); botR.anchorMax = new Vector2(1f, 0f); botR.pivot = BC;
            botR.anchoredPosition = Vector2.zero; botR.sizeDelta = new Vector2(0f, 160f);
            botR.gameObject.AddComponent<Image>().color = new Color(0.99f, 0.97f, 0.93f, 0.98f);
            botR.GetComponent<Image>().raycastTarget = false;

            RectTransform leftR = (RectTransform)new GameObject("m_img_Left", typeof(RectTransform)).transform;
            leftR.SetParent(overlay, false);
            leftR.anchorMin = new Vector2(0f, 0f); leftR.anchorMax = new Vector2(0f, 1f); leftR.pivot = new Vector2(0f, 0.5f);
            leftR.anchoredPosition = Vector2.zero; leftR.sizeDelta = new Vector2(28f, 0f);
            leftR.gameObject.AddComponent<Image>().color = new Color(0.99f, 0.97f, 0.93f, 0.98f);
            leftR.GetComponent<Image>().raycastTarget = false;

            RectTransform rightR = (RectTransform)new GameObject("m_img_Right", typeof(RectTransform)).transform;
            rightR.SetParent(overlay, false);
            rightR.anchorMin = new Vector2(1f, 0f); rightR.anchorMax = new Vector2(1f, 1f); rightR.pivot = new Vector2(1f, 0.5f);
            rightR.anchoredPosition = Vector2.zero; rightR.sizeDelta = new Vector2(28f, 0f);
            rightR.gameObject.AddComponent<Image>().color = new Color(0.99f, 0.97f, 0.93f, 0.98f);
            rightR.GetComponent<Image>().raycastTarget = false;

            Icon(assets, "m_img_StickerTL", overlay, "emote_1", TL, new Vector2(56f, -46f), 46f, Color.white);
            Icon(assets, "m_img_StickerTR", overlay, "emote_4", TR, new Vector2(-56f, -46f), 46f, Color.white);
            Icon(assets, "m_img_StickerL", overlay, "icon_coin", BL, new Vector2(64f, 64f), 50f, Color.white);
            Icon(assets, "m_img_StickerR", overlay, "weather_sunny", BR, new Vector2(-64f, 64f), 54f, Color.white);
            Text cap = LabelAt(font, "m_text_PolaroidCaption", overlay, BC, BC, new Vector2(0f, 126f), new Vector2(1100f, 30f), "Party Island ♥", 19, TextAnchor.MiddleCenter, Ink);
            cap.fontStyle = FontStyle.Bold;

            // 2. 快门白色闪光层
            RectTransform flashRect = Stretch("m_img_Flash", root);
            Image flashImg = flashRect.gameObject.AddComponent<Image>();
            flashImg.color = new Color(1f, 1f, 1f, 0f);
            flashImg.raycastTarget = false;
            flashRect.gameObject.SetActive(false);

            // 3. 底部轻量摄影控制坞
            RectTransform dock = Box("m_go_Dock", root, BC, BC, new Vector2(0f, 10f), new Vector2(1012f, 112f));
            Sprite(assets, dock, "panel_light", new Color(1f, 1f, 1f, 0.95f));
            for (int i = 0; i < PhotoUI.PoseNames.Length; i++)
            {
                float px = (i - 2.5f) * 160f;
                MakeButton(assets, Box("m_btn_Pose" + i, dock, TC, TC, new Vector2(px, -8f), new Vector2(150f, 38f)),
                    i == 1 ? "button_yellow" : "button_grey", PhotoUI.PoseNames[i], 16, font);
            }
            for (int i = 0; i < PhotoUI.FrameNames.Length; i++)
            {
                float fx = -422f + i * 116f;
                MakeButton(assets, Box("m_btn_Frame" + i, dock, BC, BC, new Vector2(fx, 10f), new Vector2(108f, 40f)),
                    i == 1 ? "button_green" : "button_grey", PhotoUI.FrameNames[i], 15, font);
            }
            MakeButton(assets, Box("m_btn_PetToggle", dock, BC, BC, new Vector2(82f, 10f), new Vector2(152f, 40f)), "button_yellow", "萌宠同框:开", 15, font);
            MakeButton(assets, Box("m_btn_Shutter", dock, BC, BC, new Vector2(262f, 10f), new Vector2(160f, 42f)), "button_green", "咔嚓拍照", 18, font);
            MakeButton(assets, Box("m_btn_Close", dock, BC, BC, new Vector2(414f, 10f), new Vector2(110f, 42f)), "button_red", "退出", 17, font);
        }
    }
}
