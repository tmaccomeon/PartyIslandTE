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

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { target = 1.04f; Sound?.Invoke("hover"); }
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

    /// <summary>面板出现时的弹出动效：从小一点放大到正常大小，带一点轻盈回弹。</summary>
    public class PartyPop : MonoBehaviour
    {
        public float Duration = 0.20f;
        float time;

        void OnEnable() { time = 0f; transform.localScale = Vector3.one * 0.90f; }

        void Update()
        {
            if (time >= Duration) return;
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / Duration);
            float back = 1f + 1.8f * Mathf.Pow(t - 1f, 3f) + 0.8f * Mathf.Pow(t - 1f, 2f);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.90f, 1f, back);
        }
    }

    /// <summary>
    /// 界面布局：派对小岛所有窗口的层级和样式都写在这里。
    /// 编辑器工具 PartyUIPrefabBuilder 调用这些方法生成带 m_ 前缀命名的 Prefab 存到 AssetRaw/UI；
    /// 运行时 UIWindow 按同样的节点名绑定，名字牌、飘字等动态节点也由这里现造。
    /// 布局以 1600×900 为基准，全界面统一非加粗排版、统一字影系统与星穹金饰奇幻视觉体系。
    /// </summary>
    public static class PartyUIBuilder
    {
        public const float ReferenceWidth = 1600f, ReferenceHeight = 900f;

        public static readonly string[] EmoteLabels = { "点头", "摇头", "坐下", "挥手" };
        public static readonly string[] EmoteMarks = { "好！", "不～", "zZ", "嗨！" };
        public static readonly string[] LookNames = PartyLook.Names;
        public static readonly Color Ink = new Color(0.19f, 0.21f, 0.27f), InkSoft = new Color(0.43f, 0.39f, 0.33f);
        public static readonly Color Ivory = new Color(0.97f, 0.95f, 0.90f), Champagne = new Color(0.92f, 0.83f, 0.64f);
        public static readonly Color WarmInk = new Color(0.20f, 0.12f, 0.04f, 1f);
        public static readonly Color AccentBlue = new Color(0.22f, 0.34f, 0.52f);
        public static readonly Color SwatchSelected = new Color(0.16f, 0.23f, 0.40f, 1f), SwatchIdle = new Color(0.81f, 0.77f, 0.70f);
        public static readonly Color Gold = new Color(0.98f, 0.84f, 0.44f), Good = new Color(0.24f, 0.84f, 0.54f),
            Warn = new Color(0.98f, 0.78f, 0.30f), Bad = new Color(0.94f, 0.38f, 0.44f);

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

        /// <summary>全界面唯一权威字体阴影规范：强制非加粗、禁用 Outline、按明度统一施放清晰一致的 Drop Shadow。</summary>
        public static void ApplyUnifiedTextShadow(Text label)
        {
            if (label == null) return;
            label.fontStyle = FontStyle.Normal;
            Shadow[] effects = label.GetComponents<Shadow>();
            Shadow primary = null;
            Shadow ambient = null;
            for (int i = 0; i < effects.Length; i++)
            {
                Shadow fx = effects[i];
                if (fx is Outline)
                {
                    fx.enabled = false;
                    continue;
                }
                if (primary == null) primary = fx;
                else if (ambient == null) ambient = fx;
                else fx.enabled = false;
            }
            if (primary == null) primary = label.gameObject.AddComponent<Shadow>();

            float lum = 0.299f * label.color.r + 0.587f * label.color.g + 0.114f * label.color.b;
            if (lum >= 0.50f)
            {
                primary.enabled = true;
                primary.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f);
                primary.effectDistance = new Vector2(1.2f, -1.4f);
                primary.useGraphicAlpha = true;

                if (ambient == null) ambient = label.gameObject.AddComponent<Shadow>();
                ambient.enabled = true;
                ambient.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.42f);
                ambient.effectDistance = new Vector2(-0.7f, 0.7f);
                ambient.useGraphicAlpha = true;
            }
            else
            {
                primary.enabled = true;
                primary.effectColor = new Color(0.16f, 0.12f, 0.07f, 0.30f);
                primary.effectDistance = new Vector2(1.0f, -1.2f);
                primary.useGraphicAlpha = true;

                if (ambient != null) ambient.enabled = false;
            }
        }

        /// <summary>Prefab 里烘的 PartyUIFont 是编辑器动态字体，打包后不可用；窗口绑定后统一换成运行时平台字体并确保全局非加粗与统一字影。</summary>
        public static void ApplyRuntimeFont(Transform root)
        {
            Font font = PartyHud.UIFont;
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                if (font != null) t.font = font;
                t.fontStyle = FontStyle.Normal;
                if (!string.IsNullOrEmpty(t.text) && (t.text.IndexOf("<b>", StringComparison.Ordinal) >= 0 || t.text.IndexOf("</b>", StringComparison.Ordinal) >= 0))
                    t.text = t.text.Replace("<b>", "").Replace("</b>", "");
            }
            PartyMobileUiScale.Apply(root);
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
                ApplyUnifiedTextShadow(t);
        }

        /// <summary>运行时统一切换按钮底图与文字配色，并同步更新统一字影，确保浅羊皮纸/摩拉金/深星夜按钮都具备清晰对比度。</summary>
        public static void SetButtonSprite(Image image, string spriteName)
        {
            if (image == null) return;
            PartyCatalog cat = PartyHud.Catalog;
            if (cat != null)
            {
                Sprite s = cat.GetSprite(spriteName);
                if (s != null) image.sprite = s;
                Button btn = image.GetComponent<Button>();
                if (btn != null && btn.transition == Selectable.Transition.SpriteSwap)
                {
                    Sprite pressed = cat.GetSprite(spriteName + "_pressed");
                    if (pressed != null)
                    {
                        SpriteState st = btn.spriteState;
                        st.pressedSprite = pressed;
                        btn.spriteState = st;
                    }
                }
            }
            Text label = image.transform.Find("m_text_Label")?.GetComponent<Text>();
            if (label != null) ApplyButtonLabelStyle(label, spriteName);
        }

        public static void ApplyButtonLabelStyle(Text label, string spriteName)
        {
            if (label == null) return;
            bool isYellow = spriteName == "button_yellow";
            bool isGrey = spriteName == "button_grey";
            label.color = isGrey ? Ink : (isYellow ? WarmInk : Ivory);
            ApplyUnifiedTextShadow(label);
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
            rect.offsetMin = new Vector2(14f, 8f);
            rect.offsetMax = new Vector2(-14f, -8f);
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
            label.fontStyle = FontStyle.Normal;
            label.alignment = anchor;
            label.color = color;
            label.text = text;
            label.lineSpacing = 1.18f;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            ApplyUnifiedTextShadow(label);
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
                bool isGrey = sprite == "button_grey";
                Color labelCol = isGrey ? Ink : (isYellow ? WarmInk : Ivory);
                Text label = Label(font, "m_text_Label", rect, text, size, TextAnchor.MiddleCenter, labelCol);
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = Mathf.Max(12, size - 5);
                label.resizeTextMaxSize = size;
                label.rectTransform.offsetMin = new Vector2(6f, 5f);
                label.rectTransform.offsetMax = new Vector2(-6f, -3f);
                ApplyButtonLabelStyle(label, sprite);
            }
            return button;
        }

        /// <summary>星穹金环图标优先 HUD 圆形勋章按钮（顶部系统入口统一规范）。</summary>
        public static Button MakeHudMedallion(PartyCatalog assets, Font font, RectTransform rect, string iconKey, string caption)
        {
            Image hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();

            RectTransform medRect = Box("m_img_Medallion", rect, TC, TC, Vector2.zero, new Vector2(42f, 42f));
            Image medImg = Sprite(assets, medRect, "hud_medallion", Color.white, false);
            medImg.raycastTarget = false;
            button.targetGraphic = medImg;

            Sprite pressed = assets.GetSprite("hud_medallion_pressed");
            if (pressed != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                SpriteState state = button.spriteState;
                state.pressedSprite = pressed;
                button.spriteState = state;
            }

            RectTransform iconRect = Box("m_img_Icon", rect, TC, CC, new Vector2(0f, -21f), new Vector2(22f, 22f));
            Image iconImg = Sprite(assets, iconRect, iconKey, Ivory, false);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            RectTransform labelBg = Box("m_img_LabelBg", rect, BC, BC, Vector2.zero, new Vector2(50f, 16f));
            Sprite(assets, labelBg, "hud_pill", new Color(1f, 1f, 1f, 0.82f)).raycastTarget = false;

            Text label = LabelAt(font, "m_text_Label", rect, BC, BC, Vector2.zero, new Vector2(52f, 16f), caption, 11, TextAnchor.MiddleCenter, Ivory);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = 11;

            Attach<PartyButtonFx>(rect.gameObject);
            return button;
        }

        public static InputField MakeInput(PartyCatalog assets, Font font, RectTransform rect, string placeholder, int size, int limit)
        {
            Sprite(assets, rect, "input", Color.white);
            var field = rect.gameObject.AddComponent<InputField>();
            Text text = Label(font, "m_text_Text", rect, "", size, TextAnchor.MiddleLeft, Ink);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.rectTransform.offsetMin = new Vector2(14f, 4f);
            text.rectTransform.offsetMax = new Vector2(-14f, -4f);
            Text hint = Label(font, "m_text_Placeholder", rect, placeholder, size, TextAnchor.MiddleLeft, new Color(0.56f, 0.51f, 0.44f));
            hint.rectTransform.offsetMin = new Vector2(14f, 4f);
            hint.rectTransform.offsetMax = new Vector2(-14f, -4f);
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        /// <summary>HUD 专用暗夜半透明金边输入框（避免亮白块突兀破坏 3D 场景沉浸感）。</summary>
        public static InputField MakeDarkInput(PartyCatalog assets, Font font, RectTransform rect, string placeholder, int size, int limit)
        {
            Sprite(assets, rect, "input_dark", Color.white);
            var field = rect.gameObject.AddComponent<InputField>();
            Text text = Label(font, "m_text_Text", rect, "", size, TextAnchor.MiddleLeft, Ivory);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.rectTransform.offsetMin = new Vector2(12f, 4f);
            text.rectTransform.offsetMax = new Vector2(-12f, -4f);
            Text hint = Label(font, "m_text_Placeholder", rect, placeholder, size, TextAnchor.MiddleLeft, new Color(0.76f, 0.72f, 0.64f, 0.78f));
            hint.rectTransform.offsetMin = new Vector2(12f, 4f);
            hint.rectTransform.offsetMax = new Vector2(-12f, -4f);
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        /// <summary>为暖羊皮纸弹窗顶部叠加星夜鎏金标题栏底条（非射线阻挡）。</summary>
        static Image AddModalHeader(PartyCatalog assets, RectTransform card, float height = 72f)
        {
            var rect = (RectTransform)new GameObject("m_img_HeaderBg", typeof(RectTransform)).transform;
            rect.SetParent(card, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
            Image img = Sprite(assets, rect, "modal_header", Color.white);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>星夜金环圆形弹窗关闭按钮（优雅融入星夜标题栏）。</summary>
        static Button MakeModalCloseButton(PartyCatalog assets, Font font, RectTransform card, string name, Vector2 pos, float size = 44f)
        {
            RectTransform closeRect = Box(name, card, TR, TR, pos, new Vector2(size, size));
            Image img = Sprite(assets, closeRect, "hud_medallion", Color.white, false);
            var button = closeRect.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            Sprite pressed = assets.GetSprite("hud_medallion_pressed");
            if (pressed != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                SpriteState state = button.spriteState;
                state.pressedSprite = pressed;
                button.spriteState = state;
            }
            Attach<PartyButtonFx>(closeRect.gameObject);
            Icon(assets, "m_img_Icon", closeRect, "icon_close", CC, Vector2.zero, Mathf.Round(size * 0.46f), Ivory);
            return button;
        }

        /// <summary>全屏打底 + 居中星夜顶栏暖羊皮纸卡片骨架，返回卡片本身。</summary>
        public static RectTransform Card(PartyCatalog assets, Font font, Transform parent, Vector2 size, string title, bool dim)
        {
            if (dim)
            {
                RectTransform shadeRect = Stretch("m_img_Dim", parent);
                var shade = shadeRect.gameObject.AddComponent<Image>();
                shade.color = new Color(0.05f, 0.08f, 0.16f, 0.54f);
            }
            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 8f), size);
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);
            if (!string.IsNullOrEmpty(title))
            {
                AddModalHeader(assets, card, 76f);
                LabelAt(font, "m_text_Title", card, TC, TC, new Vector2(0f, -14f), new Vector2(size.x - 120f, 48f), title, 30, TextAnchor.MiddleCenter, Champagne);
            }
            return card;
        }

        // ---- 各窗口的完整布局 ---------------------------------------------

        /// <summary>登录窗口：星夜启幕画面、鎏金顶栏卡片、名字、颜色、造型、进入按钮。</summary>
        public static void BuildLogin(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            dim.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.16f, 0.52f);
            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 8f), new Vector2(740f, 656f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 96f);
            Attach<PartyPop>(card.gameObject);

            LabelAt(font, "m_text_Title", card, TC, TC, new Vector2(0f, -10f), new Vector2(640f, 52f), "✦  派 对 小 岛  ✦", 40, TextAnchor.MiddleCenter, new Color(0.96f, 0.89f, 0.74f));
            LabelAt(font, "m_text_Subtitle", card, TC, TC, new Vector2(0f, -64f), new Vector2(640f, 26f), "夏日奇幻群岛 · 与伙伴一起奔跑、冲刺与探险", 17, TextAnchor.MiddleCenter, new Color(0.84f, 0.87f, 0.93f));

            MakeInput(assets, font, Box("m_input_Name", card, TC, TC, new Vector2(0f, -124f), new Vector2(616f, 56f)), "给自己起个名字", 23, 8);

            LabelAt(font, "m_text_ColorLabel", card, TC, TC, new Vector2(0f, -198f), new Vector2(616f, 26f), "角色配色", 18, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 8; i++)
            {
                RectTransform slot = Box("m_btn_Color" + i, card, TC, CC, new Vector2(-245f + i * 70f, -250f), new Vector2(48f, 48f));
                Image ring = Sprite(assets, slot, "round", SwatchIdle, false);
                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = ring;
                Attach<PartyButtonFx>(slot.gameObject);
                Icon(assets, "m_img_Fill", slot, "round", CC, Vector2.zero, 38f, PartyWorldView.PlayerColors[i]);
            }

            LabelAt(font, "m_text_LookLabel", card, TC, TC, new Vector2(0f, -300f), new Vector2(616f, 26f), "初始造型", 18, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < PartyLook.Count; i++)
            {
                int col = i % 6, row = i / 6;
                MakeButton(assets, Box("m_btn_Look" + i, card, TC, CC, new Vector2(-260f + col * 104f, -354f - row * 56f), new Vector2(98f, 46f)), "button_grey", LookNames[i], 16, font);
            }

            MakeButton(assets, Box("m_btn_Enter", card, BC, BC, new Vector2(-112f, 64f), new Vector2(392f, 68f)), "button_green", "开始派对", 28, font);
            MakeButton(assets, Box("m_btn_Lan", card, BC, BC, new Vector2(202f, 64f), new Vector2(212f, 68f)), "button", "局域网联机", 21, font);
            LabelAt(font, "m_text_Tip", card, BC, BC, new Vector2(0f, 18f), new Vector2(616f, 26f), "点「开始派对」直接游玩并开房 · 同 Wi-Fi 好友点右侧加入", 16, TextAnchor.MiddleCenter, InkSoft);

            // 同 Wi-Fi 局域网联机弹窗（默认收起，点“局域网联机”弹出）
            RectTransform lanPanel = Stretch("m_go_LanPanel", parent);
            Image lanShade = lanPanel.gameObject.AddComponent<Image>();
            lanShade.color = new Color(0.05f, 0.08f, 0.16f, 0.56f);
            RectTransform lanCard = Box("m_rect_LanCard", lanPanel, CC, CC, new Vector2(0f, 6f), new Vector2(740f, 580f));
            Sprite(assets, lanCard, "panel_light", Color.white);
            AddModalHeader(assets, lanCard, 70f);
            Attach<PartyPop>(lanCard.gameObject);

            LabelAt(font, "m_text_LanTitle", lanCard, TL, TL, new Vector2(28f, -12f), new Vector2(560f, 46f), "同 Wi-Fi 局域网联机", 28, TextAnchor.MiddleLeft, Champagne);
            MakeModalCloseButton(assets, font, lanCard, "m_btn_LanClose", new Vector2(-18f, -13f), 44f);

            RectTransform ipBar = Box("m_go_LocalIpBar", lanCard, TL, TL, new Vector2(28f, -82f), new Vector2(684f, 48f));
            Sprite(assets, ipBar, "input", Color.white).raycastTarget = false;
            Text ipText = Label(font, "m_text_LocalIp", ipBar, "正在检测本机局域网 IP… · 点「开始派对」即自动建房", 18, TextAnchor.MiddleLeft, AccentBlue);
            ipText.resizeTextForBestFit = true;
            ipText.resizeTextMinSize = 14;
            ipText.resizeTextMaxSize = 19;

            LabelAt(font, "m_text_RoomsLabel", lanCard, TL, TL, new Vector2(28f, -142f), new Vector2(520f, 38f), "附近同 Wi-Fi 房间（自动搜索）", 19, TextAnchor.MiddleLeft, Ink);
            MakeButton(assets, Box("m_btn_LanRefresh", lanCard, TR, TR, new Vector2(-28f, -140f), new Vector2(124f, 42f)), "button", "刷新搜索", 18, font);

            RectTransform roomBox = Box("m_go_RoomList", lanCard, TL, TL, new Vector2(28f, -192f), new Vector2(684f, 238f));
            Sprite(assets, roomBox, "input", Color.white).raycastTarget = false;
            Label(font, "m_text_LanEmpty", roomBox, "暂未发现同 Wi-Fi 房间\n请让一方先点「开始派对」建房，或在下方手动输入房主 IP 加入", 18, TextAnchor.MiddleCenter, InkSoft);
            for (int i = 0; i < 4; i++)
            {
                RectTransform rb = Box("m_btn_LanRoom" + i, roomBox, TL, TL, new Vector2(10f, -10f - i * 56f), new Vector2(664f, 50f));
                MakeButton(assets, rb, "button_green", "加入房间", 19, font);
                rb.gameObject.SetActive(false);
            }

            LabelAt(font, "m_text_ManualLabel", lanCard, TL, TL, new Vector2(28f, -442f), new Vector2(684f, 28f), "手动输入房主 IP（若列表没刷出，看对方小岛上的本机 IP）", 17, TextAnchor.MiddleLeft, InkSoft);
            MakeInput(assets, font, Box("m_input_LanHost", lanCard, TL, TL, new Vector2(28f, -476f), new Vector2(468f, 52f)), "例如 192.168.1.105", 20, 32);
            MakeButton(assets, Box("m_btn_LanJoin", lanCard, TR, TR, new Vector2(-28f, -476f), new Vector2(200f, 52f)), "button_green", "直接加入", 21, font);
            LabelAt(font, "m_text_LanHint", lanCard, BC, BC, new Vector2(0f, 14f), new Vector2(684f, 26f), "支持 手机↔手机、手机↔电脑 连同一个 Wi-Fi 一起玩", 16, TextAnchor.MiddleCenter, InkSoft);
            lanPanel.gameObject.SetActive(false);

            // 启动画面最后建：渲染顺序在最上层（登岛前盖住登录卡片，自己淡出）
            RectTransform splashRect = Stretch("m_go_Splash", parent);
            var back = splashRect.gameObject.AddComponent<Image>();
            back.color = new Color(0.09f, 0.12f, 0.21f, 1f);
            splashRect.gameObject.AddComponent<CanvasGroup>();
            Image logo = Icon(assets, "m_img_Logo", splashRect, "app_icon", CC, new Vector2(0f, 68f), 200f, Color.white);
            var logoPop = Attach<PartyPop>(logo.gameObject);
            if (logoPop != null) logoPop.Duration = 0.5f;
            LabelAt(font, "m_text_SplashTitle", splashRect, CC, CC, new Vector2(0f, -94f), new Vector2(900f, 88f), "派 对 小 岛", 66, TextAnchor.MiddleCenter, new Color(0.97f, 0.91f, 0.75f));
            LabelAt(font, "m_text_SplashSub", splashRect, CC, CC, new Vector2(0f, -162f), new Vector2(900f, 36f), "夏日奇幻多人游乐场", 23, TextAnchor.MiddleCenter, Champagne);
        }

        /// <summary>主城 HUD：星穹奇幻图标优先四区布局（左上暗夜金边状态+地图、右上圆形星环图标列+联机队伍、左下暗透聊天、右下星环技能与表情胶囊）。</summary>
        public static void BuildHud(Transform hud, PartyCatalog assets, Font font)
        {
            // Zone 1: 左上轻薄暗夜鎏金状态胶囊（236×42）
            RectTransform status = Box("m_go_StatusPanel", hud, TL, TL, new Vector2(16f, -14f), new Vector2(236f, 42f));
            Sprite(assets, status, "hud_pill", Color.white);
            Icon(assets, "m_img_PeopleIcon", status, "icon_people", TL, new Vector2(10f, -7f), 12f, Champagne);
            Icon(assets, "m_img_PingIcon", status, "icon_ping", TL, new Vector2(10f, -23f), 12f, Champagne);
            Text statusText = LabelAt(font, "m_text_Status", status, TL, TL, new Vector2(26f, -4f), new Vector2(108f, 34f), "", 12, TextAnchor.UpperLeft, Ivory);
            statusText.lineSpacing = 1.14f;
            statusText.resizeTextForBestFit = true;
            statusText.resizeTextMinSize = 10;
            statusText.resizeTextMaxSize = 12;
            Icon(assets, "m_img_StallDot", status, "round", TL, new Vector2(134f, -10f), 7f, Good);

            RectTransform weatherBtn = Box("m_btn_WeatherToggle", status, TR, TR, new Vector2(-6f, -6f), new Vector2(84f, 30f));
            MakeButton(assets, weatherBtn, "hud_pill", "", 12, font);
            Icon(assets, "m_img_WeatherIcon", weatherBtn, "weather_sunny", CC, new Vector2(-26f, 0f), 16f, Color.white);
            LabelAt(font, "m_text_EnvBadge", weatherBtn, CC, CC, new Vector2(10f, 0f), new Vector2(56f, 22f), "晴·白天", 11, TextAnchor.MiddleCenter, Ivory);

            // Zone 2: 右上图标优先星环圆形勋章列（7 枚 48×60 整齐排布，左侧独立摩拉暗金药丸）
            RectTransform gear = Box("m_btn_Gear", hud, TR, TR, new Vector2(-16f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, gear, "icon_gear", "菜单");

            RectTransform aerialBtn = Box("m_btn_Aerial", hud, TR, TR, new Vector2(-70f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, aerialBtn, "icon_aerial", "航拍");

            RectTransform photoBtn = Box("m_btn_Photo", hud, TR, TR, new Vector2(-124f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, photoBtn, "icon_camera", "拍照");

            RectTransform homeBtn = Box("m_btn_Home", hud, TR, TR, new Vector2(-178f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, homeBtn, "icon_home", "家园");

            RectTransform shopBtn = Box("m_btn_Shop", hud, TR, TR, new Vector2(-232f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, shopBtn, "icon_shop", "商场");

            RectTransform petBtn = Box("m_btn_Pet", hud, TR, TR, new Vector2(-286f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, petBtn, "icon_pet", "萌宠");

            RectTransform wardrobeBtn = Box("m_btn_Wardrobe", hud, TR, TR, new Vector2(-340f, -16f), new Vector2(48f, 60f));
            MakeHudMedallion(assets, font, wardrobeBtn, "icon_wardrobe", "装扮");

            RectTransform coinBadge = Box("m_go_CoinBadge", hud, TR, TR, new Vector2(-396f, -21f), new Vector2(88f, 32f));
            Sprite(assets, coinBadge, "hud_pill", Color.white).raycastTarget = false;
            RectTransform coinIcoRect = Box("m_img_CoinIco", coinBadge, new Vector2(0f, 0.5f), CC, new Vector2(17f, 0f), new Vector2(18f, 18f));
            Image coinIco = Sprite(assets, coinIcoRect, "icon_coin", Color.white, false);
            coinIco.preserveAspect = true;
            coinIco.raycastTarget = false;
            Text coinBadgeTxt = LabelAt(font, "m_text_Coins", coinBadge, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(50f, 24f), "120", 14, TextAnchor.MiddleCenter, Gold);
            coinBadgeTxt.verticalOverflow = VerticalWrapMode.Truncate;
            coinBadgeTxt.resizeTextForBestFit = true;
            coinBadgeTxt.resizeTextMinSize = 11;
            coinBadgeTxt.resizeTextMaxSize = 14;

            // 星夜金边联机队伍清单（198×186，完整容纳 6 行伙伴 + 余量）
            RectTransform roster = Box("m_go_RosterPanel", hud, TR, TR, new Vector2(-16f, -86f), new Vector2(198f, 186f));
            Sprite(assets, roster, "panel", Color.white);
            Text rosterText = Label(font, "m_text_Roster", roster, "", 13, TextAnchor.UpperLeft, Ivory);
            rosterText.lineSpacing = 1.18f;
            rosterText.verticalOverflow = VerticalWrapMode.Truncate;
            rosterText.rectTransform.offsetMin = new Vector2(12f, 10f);
            rosterText.rectTransform.offsetMax = new Vector2(-12f, -10f);

            // Zone 3: 左下暗夜半透明聊天窗（328×154，暗金边输入框告别刺眼白块）
            RectTransform chat = Box("m_go_ChatPanel", hud, BL, BL, new Vector2(16f, 14f), new Vector2(328f, 154f));
            Sprite(assets, chat, "panel", new Color(1f, 1f, 1f, 0.88f));
            Text chatText = Label(font, "m_text_Chat", chat, "", 13, TextAnchor.LowerLeft, Ivory);
            chatText.lineSpacing = 1.16f;
            chatText.rectTransform.offsetMin = new Vector2(12f, 44f);
            chatText.rectTransform.offsetMax = new Vector2(-12f, -8f);
            chatText.verticalOverflow = VerticalWrapMode.Truncate;
            MakeDarkInput(assets, font, Box("m_input_Chat", chat, BL, BL, new Vector2(10f, 8f), new Vector2(238f, 32f)), "按回车发送消息…", 13, 40);
            RectTransform sendBtnRect = Box("m_btn_ChatSend", chat, BR, BR, new Vector2(-10f, 8f), new Vector2(64f, 32f));
            MakeButton(assets, sendBtnRect, "hud_pill", "发送", 13, font);
            Text sendLbl = sendBtnRect.Find("m_text_Label")?.GetComponent<Text>();
            if (sendLbl != null)
            {
                sendLbl.color = Champagne;
                ApplyUnifiedTextShadow(sendLbl);
            }

            // Zone 4: 右下星环元素技能勋章 + 暗夜金边表情胶囊 + 单行提示（382×148）
            RectTransform actions = Box("m_go_EmoteBar", hud, BR, BR, new Vector2(-16f, 14f), new Vector2(382f, 148f));
            for (int i = 0; i < EmoteLabels.Length; i++)
            {
                byte emote = (byte)(i + 1);
                RectTransform emoteRect = Box("m_btn_Emote" + emote, actions, BR, BR, new Vector2(-(3 - i) * 90f, 32f), new Vector2(82f, 34f));
                MakeButton(assets, emoteRect, "hud_pill", "", 13, font);
                Icon(assets, "m_img_EmoteIcon", emoteRect, "emote_" + emote, CC, new Vector2(-21f, 0f), 20f, Color.white);
                LabelAt(font, "m_text_EmoteLabel", emoteRect, CC, CC, new Vector2(11f, 0f), new Vector2(46f, 24f), EmoteLabels[i], 13, TextAnchor.MiddleCenter, Ivory);
            }

            RectTransform dash = Box("m_go_DashBadge", actions, BR, BR, new Vector2(-88f, 82f), new Vector2(62f, 62f));
            Sprite(assets, dash, "hud_medallion", Color.white, false).raycastTarget = false;
            Icon(assets, "m_img_DashIcon", dash, "icon_dash", CC, Vector2.zero, 30f, Ivory);
            Image dashFill = Icon(assets, "m_img_DashCooldown", dash, "round", CC, Vector2.zero, 54f, new Color(0.05f, 0.07f, 0.13f, 0.74f));
            dashFill.type = Image.Type.Filled;
            dashFill.fillMethod = Image.FillMethod.Radial360;
            dashFill.fillOrigin = (int)Image.Origin360.Top;
            dashFill.fillAmount = 0f;
            RectTransform dashKeyBg = Box("m_go_DashKeyBg", dash, BC, CC, new Vector2(0f, -4f), new Vector2(68f, 20f));
            Sprite(assets, dashKeyBg, "hud_pill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_DashKey", dash, BC, CC, new Vector2(0f, -4f), new Vector2(68f, 20f), "J 冲刺", 11, TextAnchor.MiddleCenter, Ivory);

            RectTransform grab = Box("m_go_GrabBadge", actions, BR, BR, new Vector2(-12f, 82f), new Vector2(62f, 62f));
            Sprite(assets, grab, "hud_medallion", Color.white, false).raycastTarget = false;
            Icon(assets, "m_img_GrabIcon", grab, "icon_grab", CC, Vector2.zero, 30f, Ivory);
            RectTransform grabKeyBg = Box("m_go_GrabKeyBg", grab, BC, CC, new Vector2(0f, -4f), new Vector2(68f, 20f));
            Sprite(assets, grabKeyBg, "hud_pill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_GrabKey", grab, BC, CC, new Vector2(0f, -4f), new Vector2(68f, 20f), "K 抓举", 11, TextAnchor.MiddleCenter, Ivory);

            RectTransform hintBg = Box("m_go_HintBg", actions, BR, BR, Vector2.zero, new Vector2(382f, 26f));
            Sprite(assets, hintBg, "hud_pill", new Color(1f, 1f, 1f, 0.88f)).raycastTarget = false;
            Text hintTxt = LabelAt(font, "m_text_Hint", actions, BR, BR, new Vector2(-14f, 3f), new Vector2(354f, 20f), "WASD 移动 · 空格 跳/二段跳 · J 冲刺 · K 抓举 · M 地图", 11, TextAnchor.MiddleRight, new Color(0.94f, 0.90f, 0.83f));
            hintTxt.resizeTextForBestFit = true;
            hintTxt.resizeTextMinSize = 9;
            hintTxt.resizeTextMaxSize = 11;

            // 航拍模式底部工具栏（默认关闭；不计入常态 HUD 排布矩形）
            RectTransform aerialBar = Box("m_go_AerialBar", hud, BC, BC, new Vector2(0f, 20f), new Vector2(560f, 92f));
            RectTransform aerialHelpBg = Box("m_go_AerialHelpBg", aerialBar, TC, TC, Vector2.zero, new Vector2(536f, 26f));
            Sprite(assets, aerialHelpBg, "hud_pill", new Color(1f, 1f, 1f, 0.88f)).raycastTarget = false;
            LabelAt(font, "m_text_AerialHelp", aerialHelpBg, CC, CC, Vector2.zero, new Vector2(520f, 22f), "WASD 飞行 · Shift 加速 · 空格/Ctrl 升降 · 右键/QE 旋转", 13, TextAnchor.MiddleCenter, Ivory);
            RectTransform aerialDeck = Box("m_go_AerialDeck", aerialBar, BC, BC, Vector2.zero, new Vector2(560f, 60f));
            Sprite(assets, aerialDeck, "panel", Color.white);
            LabelAt(font, "m_text_AerialAlt", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(118f, 38f), "海拔 44m", 17, TextAnchor.MiddleLeft, Champagne);
            MakeButton(assets, Box("m_btn_AerialOrbit", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(122f, 42f)), "hud_pill", "绕岛 R", 16, font);
            MakeButton(assets, Box("m_btn_AerialPhoto", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(272f, 0f), new Vector2(122f, 42f)), "hud_pill", "纯享 H", 16, font);
            MakeButton(assets, Box("m_btn_AerialExit", aerialDeck, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(404f, 0f), new Vector2(140f, 42f)), "button_green", "返回地面 V", 16, font);
            aerialBar.gameObject.SetActive(false);

            RectTransform photoRestore = Box("m_btn_AerialPhotoRestore", hud, BR, BR, new Vector2(-16f, 16f), new Vector2(198f, 42f));
            MakeButton(assets, photoRestore, "hud_pill", "H 显示界面 · V 返回", 14, font);
            photoRestore.gameObject.SetActive(false);

            // 环境控制浮窗（点击左上角天气按钮展开；整齐贴于小地图下方）
            RectTransform envPanel = Box("m_go_EnvPanel", hud, TL, TL, new Vector2(16f, -220f), new Vector2(328f, 118f));
            Sprite(assets, envPanel, "panel", Color.white);
            LabelAt(font, "m_text_EnvTitle", envPanel, TC, TC, new Vector2(0f, -8f), new Vector2(304f, 20f), "环境调节 · T 切时段 · Y 切天气", 13, TextAnchor.MiddleCenter, Champagne);
            string[] timeBtnNames = { "m_btn_TimeAuto", "m_btn_TimeDay", "m_btn_TimeSunset", "m_btn_TimeNight" };
            string[] timeLabels = { "自动", "白天", "黄昏", "夜晚" };
            for (int i = 0; i < timeBtnNames.Length; i++)
                MakeButton(assets, Box(timeBtnNames[i], envPanel, TL, TL, new Vector2(12f + i * 77f, -32f), new Vector2(71f, 34f)), "hud_pill", timeLabels[i], 14, font);
            string[] wBtnNames = { "m_btn_WeatherAuto", "m_btn_Weather0", "m_btn_Weather1", "m_btn_Weather2", "m_btn_Weather3", "m_btn_Weather4" };
            string[] wLabels = { "自动", "晴", "云", "雨", "雷", "虹" };
            for (int i = 0; i < wBtnNames.Length; i++)
                MakeButton(assets, Box(wBtnNames[i], envPanel, TL, TL, new Vector2(12f + i * 51f, -72f), new Vector2(46f, 34f)), "hud_pill", wLabels[i], 14, font);
            envPanel.gameObject.SetActive(false);

            // 上下文“使用”交互按钮（靠近可交互物件或设施时出现，按 F 或点击使用）
            RectTransform interactBtn = Box("m_btn_Interact", hud, BC, BC, new Vector2(0f, 86f), new Vector2(268f, 50f));
            MakeButton(assets, interactBtn, "button_green", "F 使用", 19, font);
            Text interactTxt = interactBtn.Find("m_text_Label")?.GetComponent<Text>();
            if (interactTxt != null)
            {
                interactTxt.resizeTextForBestFit = true;
                interactTxt.resizeTextMinSize = 13;
                interactTxt.resizeTextMaxSize = 19;
                interactTxt.rectTransform.offsetMin = new Vector2(12f, 6f);
                interactTxt.rectTransform.offsetMax = new Vector2(-12f, -4f);
            }
            interactBtn.gameObject.SetActive(false);

            // 快捷玩具/零食使用按钮（持有泡泡机/烟花棒/甜品时出现在交互按钮下方）
            RectTransform quickToyBtn = Box("m_btn_QuickToy", hud, BC, BC, new Vector2(0f, 28f), new Vector2(236f, 44f));
            MakeButton(assets, quickToyBtn, "button_yellow", "Q 用·彩虹泡泡机", 15, font);
            Text quickTxt = quickToyBtn.Find("m_text_Label")?.GetComponent<Text>();
            if (quickTxt != null)
            {
                quickTxt.resizeTextForBestFit = true;
                quickTxt.resizeTextMinSize = 12;
                quickTxt.resizeTextMaxSize = 16;
                quickTxt.rectTransform.offsetMin = new Vector2(10f, 6f);
                quickTxt.rectTransform.offsetMax = new Vector2(-10f, -4f);
            }
            quickToyBtn.gameObject.SetActive(false);

            // 乘坐游乐设施或驾驶赛车时的第一/第三视角一键切换按钮
            RectTransform ridePovBtn = Box("m_btn_RidePov", hud, BC, BC, new Vector2(0f, 146f), new Vector2(240f, 44f));
            MakeButton(assets, ridePovBtn, "hud_pill", "V 切第三视角", 17, font);
            Text ridePovTxt = ridePovBtn.Find("m_text_Label")?.GetComponent<Text>();
            if (ridePovTxt != null)
            {
                ridePovTxt.resizeTextForBestFit = true;
                ridePovTxt.resizeTextMinSize = 13;
                ridePovTxt.resizeTextMaxSize = 17;
                ridePovTxt.rectTransform.offsetMin = new Vector2(10f, 5f);
                ridePovTxt.rectTransform.offsetMax = new Vector2(-10f, -4f);
            }
            ridePovBtn.gameObject.SetActive(false);

            // 7 号极速赛车岛顶部驾驶遥测横幅（居中于 [550..1050]，与左右 HUD 留有 162px+ 安全间距）
            RectTransform raceBanner = Box("m_go_RaceBanner", hud, TC, TC, new Vector2(0f, -14f), new Vector2(500f, 86f));
            Sprite(assets, raceBanner, "panel_banner", Color.white).raycastTarget = false;
            Text raceMainTxt = LabelAt(font, "m_text_RaceMain", raceBanner, TC, TC, new Vector2(0f, -8f), new Vector2(472f, 28f), "", 18, TextAnchor.MiddleCenter, Ivory);
            raceMainTxt.verticalOverflow = VerticalWrapMode.Truncate;
            Text raceSubTxt = LabelAt(font, "m_text_RaceSub", raceBanner, TC, TC, new Vector2(0f, -38f), new Vector2(472f, 22f), "", 12, TextAnchor.MiddleCenter, Champagne);
            raceSubTxt.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform raceBar = Box("m_go_RaceBar", raceBanner, BC, BC, new Vector2(0f, 11f), new Vector2(416f, 10f));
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

        /// <summary>小游戏窗口：顶部星穹挑战横幅、计时条、比分、中间倒计时大字。</summary>
        public static void BuildMiniGame(Transform hud, PartyCatalog assets, Font font)
        {
            RectTransform bannerRect = Box("m_go_GameBanner", hud, TC, TC, new Vector2(0f, -14f), new Vector2(460f, 74f));
            Sprite(assets, bannerRect, "panel_banner", Color.white);
            Attach<PartyPop>(bannerRect.gameObject);
            Icon(assets, "m_img_Trophy", bannerRect, "icon_trophy", new Vector2(0f, 0.5f), new Vector2(36f, 2f), 32f, Gold);
            Text bannerText = LabelAt(font, "m_text_Banner", bannerRect, CC, CC, new Vector2(14f, 9f), new Vector2(380f, 34f), "", 23, TextAnchor.MiddleCenter, Ivory);
            bannerText.resizeTextForBestFit = true;
            bannerText.resizeTextMinSize = 15;
            bannerText.resizeTextMaxSize = 23;
            RectTransform timerBar = Box("m_go_TimerBar", bannerRect, BC, BC, new Vector2(14f, 12f), new Vector2(340f, 10f));
            Sprite(assets, timerBar, "bar_back", Color.white).raycastTarget = false;
            RectTransform fill = Box("m_img_TimerFill", timerBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(340f, 10f));
            Sprite(assets, fill, "bar_fill", Color.white).raycastTarget = false;

            RectTransform scoreBg = Box("m_go_ScoreBg", hud, TC, TC, new Vector2(0f, -94f), new Vector2(460f, 32f));
            Sprite(assets, scoreBg, "hud_pill", Color.white).raycastTarget = false;
            RectTransform scoreFill = Stretch("m_img_ScoreFill", scoreBg);
            scoreFill.offsetMin = new Vector2(4f, 3f);
            scoreFill.offsetMax = new Vector2(-4f, -3f);
            Image scoreFillImg = scoreFill.gameObject.AddComponent<Image>();
            scoreFillImg.color = new Color(0.08f, 0.11f, 0.20f, 0.32f);
            scoreFillImg.raycastTarget = false;
            RectTransform scoreRect = Box("m_text_Score", hud, TC, TC, new Vector2(0f, -94f), new Vector2(440f, 32f));
            MakeText(font, scoreRect, "", 17, TextAnchor.MiddleCenter, Ivory, true);

            RectTransform count = Box("m_go_Countdown", hud, CC, CC, new Vector2(0f, 100f), new Vector2(560f, 220f));
            MakeText(font, count, "", 180, TextAnchor.MiddleCenter, Ivory, true);
        }

        /// <summary>结算窗口：星夜顶栏 + 领奖台 + 名次列表。</summary>
        public static void BuildResult(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform rect = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 84f), new Vector2(680f, 480f));
            Sprite(assets, rect, "panel_light", Color.white);
            AddModalHeader(assets, rect, 72f);
            Attach<PartyPop>(rect.gameObject);
            Icon(assets, "m_img_Trophy", rect, "icon_trophy", TC, new Vector2(-150f, -15f), 40f, Gold);
            LabelAt(font, "m_text_ResultTitle", rect, TC, TC, new Vector2(12f, -12f), new Vector2(420f, 48f), "本局排名", 30, TextAnchor.MiddleCenter, Champagne);

            float[] xs = { 0f, -184f, 184f };          // 第 1 名在中间，第 2 名在左，第 3 名在右
            float[] heights = { 164f, 116f, 82f };
            for (int i = 0; i < 3; i++)
            {
                RectTransform bar = Box("m_go_Podium" + (i + 1), rect, BC, BC, new Vector2(xs[i], 126f), new Vector2(162f, heights[i]));
                Sprite(assets, bar, "bar_fill", Color.white);
                Icon(assets, "m_img_Rank" + (i + 1), bar, "rank_" + (i + 1), TC, new Vector2(0f, 22f), 48f, Color.white);
                Label(font, "m_text_Place", bar, (i + 1).ToString(), 46, TextAnchor.MiddleCenter, Ivory);
                LabelAt(font, "m_text_Name", bar, TC, BC, new Vector2(0f, 38f), new Vector2(210f, 32f), "", 22, TextAnchor.MiddleCenter, Ink);
                LabelAt(font, "m_text_Score", bar, TC, BC, new Vector2(0f, 8f), new Vector2(210f, 28f), "", 19, TextAnchor.MiddleCenter, InkSoft);
            }
            LabelAt(font, "m_text_ResultList", rect, BC, BC, new Vector2(0f, 58f), new Vector2(620f, 76f), "", 19, TextAnchor.UpperCenter, Ink);
            LabelAt(font, "m_text_ResultFooter", rect, BC, BC, new Vector2(0f, 18f), new Vector2(620f, 28f), "", 18, TextAnchor.MiddleCenter, InkSoft);
        }

        /// <summary>设置窗口：音量、镜头、画质、分辨率、按键说明。</summary>
        public static void BuildSettings(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform card = Card(assets, font, parent, new Vector2(800f, 740f), "设置", true);
            MakeModalCloseButton(assets, font, card, "m_btn_Close", new Vector2(-18f, -15f), 46f);

            float y = -98f;
            void Row(string label, string icon)
            {
                if (icon != null) Icon(assets, "m_img_RowIcon", card, icon, TL, new Vector2(50f, y - 8f), 28f, AccentBlue);
                LabelAt(font, "m_text_RowLabel", card, TL, TL, new Vector2(94f, y), new Vector2(226f, 44f), label, 21, TextAnchor.MiddleLeft, Ink);
            }

            Row("音乐音量", "icon_music");
            MakeSlider(assets, font, card, "m_slider_Music", new Vector2(332f, y - 2f), 400f);
            y -= 60f;
            Row("音效音量", "icon_sound");
            MakeSlider(assets, font, card, "m_slider_Sfx", new Vector2(332f, y - 2f), 400f);
            y -= 60f;
            Row("镜头灵敏度", "icon_gear");
            MakeSlider(assets, font, card, "m_slider_Sensitivity", new Vector2(332f, y - 2f), 400f);
            y -= 64f;
            Row("镜头上下反向", null);
            MakeToggle(assets, font, card, "m_toggle_Invert", new Vector2(332f, y + 4f));
            LabelAt(font, "m_text_ShakeLabel", card, TL, TL, new Vector2(478f, y), new Vector2(146f, 44f), "撞击震动", 21, TextAnchor.MiddleLeft, Ink);
            MakeToggle(assets, font, card, "m_toggle_Shake", new Vector2(624f, y + 4f));
            y -= 64f;
            Row("切到后台时静音", null);
            MakeToggle(assets, font, card, "m_toggle_Mute", new Vector2(332f, y + 4f));
            LabelAt(font, "m_text_FullscreenLabel", card, TL, TL, new Vector2(478f, y), new Vector2(146f, 44f), "全屏", 21, TextAnchor.MiddleLeft, Ink);
            MakeToggle(assets, font, card, "m_toggle_Fullscreen", new Vector2(624f, y + 4f));
            y -= 64f;

            Row("画质", null);
            for (int i = 0; i < 3; i++)
            {
                Button button = MakeButton(assets, Box("m_btn_Quality" + i, card, TL, TL, new Vector2(332f + i * 136f, y + 4f), new Vector2(126f, 50f)), "button_grey", PartySettings.QualityNames[i], 20, font);
                button.transition = Selectable.Transition.None;
            }
            y -= 64f;

            Row("窗口大小", null);
            MakeButton(assets, Box("m_btn_Resolution", card, TL, TL, new Vector2(332f, y + 4f), new Vector2(262f, 50f)), "button", "1600 × 900", 20, font);
            y -= 68f;

            RectTransform help = Box("m_go_KeyHelp", card, TL, TL, new Vector2(44f, y), new Vector2(712f, 148f));
            Sprite(assets, help, "input", Color.white);
            Label(font, "m_text_KeyHelp", help, "按键说明\nWASD / 方向键 移动　空格 跳 / 二段跳　Shift 跑　J 冲刺撞击　K 抓举 / 投掷\n1~4 表情　回车 聊天　M 地图　Esc 菜单\n鼠标右键拖动 或 Q / E 转视角　滚轮 缩放", 18, TextAnchor.UpperLeft, Ink).lineSpacing = 1.32f;
        }

        static void MakeSlider(PartyCatalog assets, Font font, Transform parent, string name, Vector2 position, float width)
        {
            RectTransform root = Box(name, parent, TL, TL, position, new Vector2(width, 40f));
            RectTransform back = Stretch("Back", root);
            back.offsetMin = new Vector2(10f, 15f);
            back.offsetMax = new Vector2(-10f, -15f);
            var backImg = back.gameObject.AddComponent<Image>();
            backImg.color = new Color(0.84f, 0.80f, 0.72f, 1f);
            backImg.raycastTarget = false;
            RectTransform fillArea = Stretch("FillArea", root);
            fillArea.offsetMin = new Vector2(10f, 15f);
            fillArea.offsetMax = new Vector2(-10f, -15f);
            RectTransform fill = Stretch("Fill", fillArea);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = new Color(0.82f, 0.66f, 0.34f, 1f);
            fillImg.raycastTarget = false;
            RectTransform handleArea = Stretch("HandleArea", root);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            // Slider 强制按 (val,0)..(val,1) 纵向拉伸 handleRect，因此将 Halo 与 Dot 放到中央锚定子物体上以严格保持 1:1 正圆
            RectTransform handle = Box("Handle", handleArea, new Vector2(0f, 0.5f), CC, Vector2.zero, new Vector2(28f, 0f));
            Image hitImg = handle.gameObject.AddComponent<Image>();
            hitImg.color = Color.clear;
            RectTransform halo = Box("Halo", handle, CC, CC, Vector2.zero, new Vector2(28f, 28f));
            Image knob = Sprite(assets, halo, "round", Champagne, false);
            knob.raycastTarget = false;
            Icon(assets, "Dot", handle, "round", CC, Vector2.zero, 16f, AccentBlue);
            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
        }

        /// <summary>开/关切换按钮：运行时窗口绑定取值/设值，结构上就是一个按钮加文字。</summary>
        static void MakeToggle(PartyCatalog assets, Font font, Transform parent, string name, Vector2 position)
        {
            RectTransform rect = Box(name, parent, TL, TL, position, new Vector2(108f, 50f));
            Button button = MakeButton(assets, rect, "button_grey", "关", 20, font);
            button.transition = Selectable.Transition.None;
        }

        /// <summary>暂停菜单窗口。</summary>
        public static void BuildPause(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform card = Card(assets, font, parent, new Vector2(460f, 538f), "菜单", true);
            Text lanInfo = LabelAt(font, "m_text_LanInfo", card, TC, TC, new Vector2(0f, -86f), new Vector2(416f, 32f), "正在检测本机局域网 IP…", 17, TextAnchor.MiddleCenter, AccentBlue);
            lanInfo.resizeTextForBestFit = true;
            lanInfo.resizeTextMinSize = 13;
            lanInfo.resizeTextMaxSize = 18;
            MakeButton(assets, Box("m_btn_Resume", card, TC, TC, new Vector2(0f, -128f), new Vector2(328f, 66f)), "button_green", "继续游戏", 24, font);
            MakeButton(assets, Box("m_btn_Wardrobe", card, TC, TC, new Vector2(0f, -206f), new Vector2(328f, 66f)), "button", "Avatar 装扮", 24, font);
            MakeButton(assets, Box("m_btn_Settings", card, TC, TC, new Vector2(0f, -284f), new Vector2(328f, 66f)), "button_grey", "设置", 24, font);
            MakeButton(assets, Box("m_btn_Quit", card, TC, TC, new Vector2(0f, -362f), new Vector2(328f, 66f)), "button_red", "退出游戏", 24, font);
            LabelAt(font, "m_text_Note", card, BC, BC, new Vector2(0f, 18f), new Vector2(420f, 26f), "打开菜单时游戏不会暂停，其他人还在动", 16, TextAnchor.MiddleCenter, InkSoft);
        }

        /// <summary>Avatar 实时装扮工坊窗口：左侧 3D 实时试穿舞台，右侧多部位分类挑选卡片。</summary>
        public static void BuildWardrobe(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dragBg = Stretch("m_go_PreviewDrag", parent);
            dragBg.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.16f, 0.14f);

            MakeButton(assets, Box("m_btn_TurnLeft", parent, BL, BL, new Vector2(40f, 38f), new Vector2(118f, 48f)), "hud_pill", "◀ 左转", 18, font);
            MakeButton(assets, Box("m_btn_TurnRight", parent, BL, BL, new Vector2(168f, 38f), new Vector2(118f, 48f)), "hud_pill", "右转 ▶", 18, font);
            MakeButton(assets, Box("m_btn_PreviewEmote", parent, BL, BL, new Vector2(296f, 38f), new Vector2(134f, 48f)), "button", "动作预览", 18, font);
            RectTransform tipBg = Box("m_go_StageTipBg", parent, BL, BL, new Vector2(40f, 94f), new Vector2(390f, 34f));
            Sprite(assets, tipBg, "hud_pill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_StageTip", tipBg, CC, CC, Vector2.zero, new Vector2(374f, 26f), "左侧展示实时试穿效果 · 拖动旋转角色", 15, TextAnchor.MiddleCenter, Ivory);

            RectTransform card = Box("m_rect_Card", parent, MR, MR, new Vector2(-20f, 0f), new Vector2(740f, 770f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 68f);
            Attach<PartyPop>(card.gameObject);

            LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(26f, -12f), new Vector2(540f, 44f), "梦幻衣橱", 28, TextAnchor.MiddleLeft, Champagne);
            MakeModalCloseButton(assets, font, card, "m_btn_Close", new Vector2(-18f, -12f), 44f);

            string[] tabs = { "套装", "发型", "帽子", "眼镜", "翅膀包", "围巾色", "配色肤" };
            for (int i = 0; i < tabs.Length; i++)
                MakeButton(assets, Box("m_btn_Tab" + i, card, TL, TL, new Vector2(22f + i * 100f, -78f), new Vector2(94f, 44f)), "button_grey", tabs[i], 16, font);

            for (int i = 0; i < 12; i++)
            {
                int col = i % 3, row = i / 3;
                MakeButton(assets, Box("m_btn_Item" + i, card, TL, TL, new Vector2(22f + col * 234f, -132f - row * 58f), new Vector2(224f, 50f)), "button_grey", "-", 17, font);
            }

            RectTransform sub = Box("m_go_SubSection", card, TL, TL, new Vector2(22f, -370f), new Vector2(696f, 110f));
            LabelAt(font, "m_text_SubLabel", sub, TL, TL, Vector2.zero, new Vector2(680f, 26f), "选一个喜欢发色", 18, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 8; i++)
            {
                RectTransform sw = Box("m_btn_SubColor" + i, sub, TL, TL, new Vector2(8f + i * 85f, -36f), new Vector2(58f, 58f));
                Image ring = Sprite(assets, sw, "round", SwatchIdle, false);
                var button = sw.gameObject.AddComponent<Button>();
                button.targetGraphic = ring;
                Attach<PartyButtonFx>(sw.gameObject);
                Icon(assets, "m_img_Fill", sw, "round", CC, Vector2.zero, 46f, Color.white);
            }

            RectTransform fav = Box("m_go_Favorites", card, TL, TL, new Vector2(22f, -490f), new Vector2(696f, 146f));
            LabelAt(font, "m_text_FavLabel", fav, TL, TL, Vector2.zero, new Vector2(680f, 26f), "我的最爱衣橱（点最爱直接穿 · 点下面存入当前搭配）", 17, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 4; i++)
            {
                RectTransform fl = Box("m_btn_FavLoad" + i, fav, TL, TL, new Vector2(i * 176f, -30f), new Vector2(166f, 60f));
                MakeButton(assets, fl, "button_grey", "最爱 " + (i + 1) + "\n点下面存", 14, font);
                Text flTxt = fl.Find("m_text_Label")?.GetComponent<Text>();
                if (flTxt != null)
                {
                    flTxt.lineSpacing = 1.05f;
                    flTxt.rectTransform.offsetMin = new Vector2(6f, 6f);
                    flTxt.rectTransform.offsetMax = new Vector2(-6f, -5f);
                }
                MakeButton(assets, Box("m_btn_FavSave" + i, fav, TL, TL, new Vector2(i * 176f, -96f), new Vector2(166f, 40f)), "button_yellow", "存入最爱", 15, font);
            }

            MakeButton(assets, Box("m_btn_Random", card, BL, BL, new Vector2(22f, 22f), new Vector2(142f, 54f)), "button_yellow", "魔法随机", 18, font);
            MakeButton(assets, Box("m_btn_Reset", card, BL, BL, new Vector2(174f, 22f), new Vector2(130f, 54f)), "button_grey", "恢复默认", 18, font);
            MakeButton(assets, Box("m_btn_Cancel", card, BR, BR, new Vector2(-228f, 22f), new Vector2(124f, 54f)), "button_grey", "取消", 19, font);
            MakeButton(assets, Box("m_btn_Save", card, BR, BR, new Vector2(-22f, 22f), new Vector2(194f, 54f)), "button_green", "穿上出门", 20, font);
        }

        /// <summary>萌宠小屋窗口：左侧 3D 与萌宠互动预览，右侧选宠、起名与挑泳圈色。</summary>
        public static void BuildPetUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dragBg = Stretch("m_go_PreviewDrag", parent);
            dragBg.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.16f, 0.12f);

            MakeButton(assets, Box("m_btn_TurnLeft", parent, BL, BL, new Vector2(36f, 38f), new Vector2(110f, 48f)), "hud_pill", "◀ 左转", 17, font);
            MakeButton(assets, Box("m_btn_TurnRight", parent, BL, BL, new Vector2(154f, 38f), new Vector2(110f, 48f)), "hud_pill", "右转 ▶", 17, font);
            MakeButton(assets, Box("m_btn_ActPet", parent, BL, BL, new Vector2(278f, 38f), new Vector2(110f, 48f)), "button_yellow", "摸摸头", 17, font);
            MakeButton(assets, Box("m_btn_ActFeed", parent, BL, BL, new Vector2(396f, 38f), new Vector2(110f, 48f)), "button_green", "喂零食", 17, font);
            MakeButton(assets, Box("m_btn_ActSpin", parent, BL, BL, new Vector2(514f, 38f), new Vector2(110f, 48f)), "button", "转圈圈", 17, font);
            RectTransform tipBg = Box("m_go_StageTipBg", parent, BL, BL, new Vector2(36f, 94f), new Vector2(588f, 34f));
            Sprite(assets, tipBg, "hud_pill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_StageTip", tipBg, CC, CC, Vector2.zero, new Vector2(568f, 26f), "拖动旋转看看萌宠 · 点下面按钮和它互动", 15, TextAnchor.MiddleCenter, Ivory);

            RectTransform card = Box("m_rect_Card", parent, MR, MR, new Vector2(-20f, 0f), new Vector2(704f, 720f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 68f);
            Attach<PartyPop>(card.gameObject);

            LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(26f, -12f), new Vector2(520f, 44f), "萌宠小屋", 28, TextAnchor.MiddleLeft, Champagne);
            MakeModalCloseButton(assets, font, card, "m_btn_Close", new Vector2(-18f, -12f), 44f);

            LabelAt(font, "m_text_PetListLabel", card, TL, TL, new Vector2(26f, -80f), new Vector2(650f, 28f), "选一只萌宠小伙伴（共 8 只）", 19, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 1; i < PartyPet.KindCount; i++)
            {
                int idx = i - 1;
                int col = idx % 4, row = idx / 4;
                MakeButton(assets, Box("m_btn_Pet" + i, card, TL, TL, new Vector2(26f + col * 164f, -114f - row * 62f), new Vector2(156f, 52f)), "button_grey", PartyPet.Names[i], 17, font);
            }
            MakeButton(assets, Box("m_btn_Pet0", card, TL, TL, new Vector2(26f, -244f), new Vector2(648f, 44f)), "button_grey", "让小伙伴先在小屋休息", 17, font);

            LabelAt(font, "m_text_NameLabel", card, TL, TL, new Vector2(26f, -312f), new Vector2(650f, 28f), "给萌宠起个名字", 19, TextAnchor.MiddleLeft, InkSoft);
            MakeInput(assets, font, Box("m_input_PetName", card, TL, TL, new Vector2(26f, -346f), new Vector2(458f, 52f)), "起个可爱名字（如：小布丁）", 20, 8);
            MakeButton(assets, Box("m_btn_RandomName", card, TL, TL, new Vector2(496f, -346f), new Vector2(178f, 52f)), "button_grey", "随机起名", 18, font);

            LabelAt(font, "m_text_CollarLabel", card, TL, TL, new Vector2(26f, -422f), new Vector2(650f, 28f), "项圈与泳圈颜色", 19, TextAnchor.MiddleLeft, InkSoft);
            for (int i = 0; i < 8; i++)
            {
                RectTransform sw = Box("m_btn_Collar" + i, card, TL, TL, new Vector2(32f + i * 81f, -460f), new Vector2(60f, 60f));
                Image ring = Sprite(assets, sw, "round", SwatchIdle, false);
                var button = sw.gameObject.AddComponent<Button>();
                button.targetGraphic = ring;
                Attach<PartyButtonFx>(sw.gameObject);
                Icon(assets, "m_img_Fill", sw, "round", CC, Vector2.zero, 48f, PartyWorldView.PetCollarColors[i]);
            }

            MakeButton(assets, Box("m_btn_Cancel", card, BR, BR, new Vector2(-236f, 24f), new Vector2(140f, 54f)), "button_grey", "取消", 20, font);
            MakeButton(assets, Box("m_btn_Save", card, BR, BR, new Vector2(-26f, 24f), new Vector2(196f, 54f)), "button_green", "带它出发", 20, font);
        }

        /// <summary>南岛「阳光萌趣商场」与随身背包界面：买买买 / 卖东西换金币 / 使用物品。</summary>
        public static void BuildShopUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.08f, 0.16f, 0.54f);
            dim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 6f), new Vector2(1000f, 676f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 68f);
            Attach<PartyPop>(card.gameObject);

            LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(26f, -12f), new Vector2(540f, 44f), "阳光萌趣商场 · 买卖与背包", 26, TextAnchor.MiddleLeft, Champagne);

            RectTransform coinPill = Box("m_go_CoinPill", card, TR, TR, new Vector2(-76f, -12f), new Vector2(214f, 44f));
            Sprite(assets, coinPill, "button_yellow", Color.white).raycastTarget = false;
            if (assets.GetSprite("icon_coin_pile") != null)
            {
                Image coinIco = Icon(assets, "m_img_CoinIco", coinPill, "icon_coin_pile", TL, new Vector2(12f, -8f), 28f, Color.white);
                coinIco.preserveAspect = true;
            }
            LabelAt(font, "m_text_Coins", coinPill, TL, TL, new Vector2(44f, -3f), new Vector2(160f, 38f), "金币：120", 19, TextAnchor.MiddleCenter, WarmInk);

            MakeModalCloseButton(assets, font, card, "m_btn_Close", new Vector2(-16f, -12f), 44f);

            string[] modes = { "买买买", "卖东西换币", "我的背包" };
            for (int i = 0; i < modes.Length; i++)
                MakeButton(assets, Box("m_btn_Mode" + i, card, TL, TL, new Vector2(26f + i * 182f, -76f), new Vector2(170f, 44f)), i == 0 ? "button" : "button_grey", modes[i], 18, font);
            LabelAt(font, "m_text_ModeTip", card, TL, TL, new Vector2(566f, -76f), new Vector2(408f, 44f), "去各岛采集小花/贝壳/宝石可高价卖出", 15, TextAnchor.MiddleRight, InkSoft);

            RectTransform catRow = Box("m_go_CatRow", card, TL, TL, new Vector2(26f, -128f), new Vector2(700f, 42f));
            string[] cats = { "全部", "甜品屋", "玩具城", "萌宠屋", "精品馆" };
            for (int i = 0; i < cats.Length; i++)
                MakeButton(assets, Box("m_btn_Cat" + i, catRow, TL, TL, new Vector2(i * 122f, 0f), new Vector2(114f, 38f)), i == 0 ? "button_yellow" : "button_grey", cats[i], 15, font);

            MakeButton(assets, Box("m_btn_SellTreasures", card, TR, TR, new Vector2(-26f, -128f), new Vector2(218f, 40f)), "button_green", "一键卖出全部宝藏", 16, font);

            LabelAt(font, "m_text_Empty", card, CC, CC, new Vector2(0f, -18f), new Vector2(760f, 120f), "", 20, TextAnchor.MiddleCenter, InkSoft);

            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                RectTransform slot = Box("m_go_Slot" + i, card, TL, TL, new Vector2(26f + col * 478f, -180f - row * 104f), new Vector2(468f, 96f));
                Sprite(assets, slot, "panel_light", new Color(0.99f, 0.97f, 0.93f, 1f));

                RectTransform badge = Box("m_img_Badge", slot, TL, TL, new Vector2(12f, -16f), new Vector2(64f, 64f));
                Sprite(assets, badge, "round", new Color(1f, 0.45f, 0.58f, 1f), false).raycastTarget = false;
                Image itemIcon = Icon(assets, "m_img_ItemIcon", badge, "shop_item_1", CC, Vector2.zero, 50f, Color.white);
                itemIcon.preserveAspect = true;
                Label(font, "m_text_Tag", badge, "甜", 22, TextAnchor.MiddleCenter, Ivory);

                LabelAt(font, "m_text_ItemName", slot, TL, TL, new Vector2(86f, -10f), new Vector2(232f, 28f), "草莓奶油蛋糕", 18, TextAnchor.MiddleLeft, Ink);
                LabelAt(font, "m_text_Owned", slot, TR, TR, new Vector2(-14f, -10f), new Vector2(128f, 24f), "已有 ×0", 14, TextAnchor.MiddleRight, InkSoft);
                LabelAt(font, "m_text_ItemDesc", slot, TL, TL, new Vector2(86f, -40f), new Vector2(232f, 46f), "甜甜的粉红草莓小蛋糕", 13, TextAnchor.UpperLeft, InkSoft);
                MakeButton(assets, Box("m_btn_Action", slot, BR, BR, new Vector2(-12f, 12f), new Vector2(132f, 42f)), "button_yellow", "买 · 15币", 15, font);
            }

            MakeButton(assets, Box("m_btn_PrevPage", card, BL, BL, new Vector2(26f, 16f), new Vector2(132f, 42f)), "button_grey", "◀ 上一页", 16, font);
            LabelAt(font, "m_text_Page", card, BC, BC, new Vector2(0f, 18f), new Vector2(280f, 36f), "第 1 / 1 页", 17, TextAnchor.MiddleCenter, InkSoft);
            MakeButton(assets, Box("m_btn_NextPage", card, BR, BR, new Vector2(-26f, 16f), new Vector2(132f, 42f)), "button_grey", "下一页 ▶", 16, font);
        }

        /// <summary>嘉年华街机「萌宠打地鼠」小游戏界面。</summary>
        public static void BuildArcadeUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.08f, 0.16f, 0.54f);
            dim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 6f), new Vector2(940f, 636f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 68f);
            Attach<PartyPop>(card.gameObject);

            LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(26f, -12f), new Vector2(520f, 44f), "萌宠打地鼠 · 嘉年华街机", 26, TextAnchor.MiddleLeft, Champagne);
            MakeModalCloseButton(assets, font, card, "m_btn_Close", new Vector2(-16f, -12f), 44f);

            LabelAt(font, "m_text_Score", card, TL, TL, new Vector2(30f, -74f), new Vector2(180f, 34f), "得分：0", 20, TextAnchor.MiddleLeft, Ink);
            LabelAt(font, "m_text_Combo", card, TL, TL, new Vector2(220f, -74f), new Vector2(180f, 34f), "连击：0", 20, TextAnchor.MiddleLeft, new Color(0.76f, 0.36f, 0.10f));
            LabelAt(font, "m_text_Timer", card, TL, TL, new Vector2(414f, -74f), new Vector2(210f, 34f), "剩余：20.0 秒", 20, TextAnchor.MiddleLeft, AccentBlue);
            LabelAt(font, "m_text_Best", card, TR, TR, new Vector2(-30f, -74f), new Vector2(220f, 34f), "最高纪录：0", 19, TextAnchor.MiddleRight, InkSoft);

            Text feedback = LabelAt(font, "m_text_Feedback", card, TC, TC, new Vector2(0f, -114f), new Vector2(860f, 30f), "点冒出来的小萌宠加分，别点到打瞌睡的小蜜蜂~", 17, TextAnchor.MiddleCenter, InkSoft);
            feedback.resizeTextForBestFit = true;
            feedback.resizeTextMinSize = 13;
            feedback.resizeTextMaxSize = 17;

            for (int i = 0; i < 9; i++)
            {
                int col = i % 3, row = i / 3;
                RectTransform hole = Box("m_btn_Hole" + i, card, TL, TL, new Vector2(44f + col * 292f, -152f - row * 132f), new Vector2(266f, 120f));
                Image holeBg = Sprite(assets, hole, "panel_light", new Color(0.95f, 0.96f, 0.90f, 1f));
                var btn = hole.gameObject.AddComponent<Button>();
                btn.targetGraphic = holeBg;
                Attach<PartyButtonFx>(hole.gameObject);

                RectTransform burrow = Box("m_img_Burrow", hole, BC, BC, new Vector2(0f, 34f), new Vector2(162f, 16f));
                Sprite(assets, burrow, "round", new Color(0.45f, 0.31f, 0.20f, 0.78f), false).raycastTarget = false;

                RectTransform mole = Box("m_img_Mole", hole, TC, TC, new Vector2(0f, -8f), new Vector2(156f, 58f));
                Sprite(assets, mole, "panel_light", new Color(0.32f, 0.78f, 0.98f, 1f), false).raycastTarget = false;
                Image portrait = Icon(assets, "m_img_MolePortrait", mole, "arcade_pet_0", TL, new Vector2(12f, -6f), 46f, Color.white);
                portrait.preserveAspect = true;
                LabelAt(font, "m_text_MoleIcon", mole, TR, TR, new Vector2(-10f, -6f), new Vector2(86f, 46f), "小狗", 19, TextAnchor.MiddleCenter, Ivory);

                LabelAt(font, "m_text_MoleName", hole, BC, BC, new Vector2(0f, 6f), new Vector2(240f, 22f), "草丛洞穴", 14, TextAnchor.MiddleCenter, InkSoft);

                Text popDelta = LabelAt(font, "m_text_PopDelta", hole, TR, TR, new Vector2(-8f, -6f), new Vector2(56f, 24f), "+10", 15, TextAnchor.MiddleRight, new Color(0.12f, 0.56f, 0.26f));
                popDelta.gameObject.SetActive(false);
            }

            LabelAt(font, "m_text_Rule", card, BL, BL, new Vector2(30f, 18f), new Vector2(600f, 38f), "每局 20 秒 · 金宠双倍 + 连击奖励 · 自动发放 5~30 金币", 16, TextAnchor.MiddleLeft, InkSoft);
            MakeButton(assets, Box("m_btn_Start", card, BR, BR, new Vector2(-30f, 14f), new Vector2(204f, 48f)), "button_green", "再来一局", 19, font);
        }

        /// <summary>6 号岛童话邮筒「每日海岛小冒险」心愿单界面。</summary>
        public static void BuildMailboxUI(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform dim = Stretch("m_img_Dim", parent);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.08f, 0.16f, 0.54f);
            dim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 6f), new Vector2(940f, 626f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 68f);
            Attach<PartyPop>(card.gameObject);

            LabelAt(font, "m_text_Title", card, TL, TL, new Vector2(26f, -12f), new Vector2(540f, 44f), "童话邮筒 · 每日海岛小冒险", 26, TextAnchor.MiddleLeft, Champagne);

            RectTransform coinPill = Box("m_go_CoinPill", card, TR, TR, new Vector2(-76f, -12f), new Vector2(214f, 44f));
            Sprite(assets, coinPill, "button_yellow", Color.white).raycastTarget = false;
            if (assets.GetSprite("icon_coin_pile") != null)
            {
                Image coinIco = Icon(assets, "m_img_CoinIco", coinPill, "icon_coin_pile", TL, new Vector2(12f, -8f), 28f, Color.white);
                coinIco.preserveAspect = true;
            }
            LabelAt(font, "m_text_Coins", coinPill, TL, TL, new Vector2(44f, -3f), new Vector2(160f, 38f), "金币：120", 19, TextAnchor.MiddleCenter, WarmInk);

            MakeModalCloseButton(assets, font, card, "m_btn_Close", new Vector2(-16f, -12f), 44f);

            LabelAt(font, "m_text_Summary", card, TL, TL, new Vector2(26f, -74f), new Vector2(880f, 32f), "已完成 0 / 6 项海岛小冒险", 18, TextAnchor.MiddleLeft, InkSoft);

            for (int i = 0; i < 6; i++)
            {
                int col = i % 2, row = i / 2;
                RectTransform slot = Box("m_go_Quest" + i, card, TL, TL, new Vector2(26f + col * 452f, -112f - row * 144f), new Vector2(436f, 132f));
                Sprite(assets, slot, "panel_light", new Color(0.99f, 0.97f, 0.93f, 1f));

                RectTransform dot = Box("m_img_DoneDot", slot, TL, TL, new Vector2(14f, -16f), new Vector2(18f, 18f));
                Sprite(assets, dot, "round", new Color(0.76f, 0.72f, 0.65f), false).raycastTarget = false;

                LabelAt(font, "m_text_Title", slot, TL, TL, new Vector2(40f, -10f), new Vector2(252f, 28f), "小小采集家", 18, TextAnchor.MiddleLeft, Ink);
                LabelAt(font, "m_text_Prog", slot, TR, TR, new Vector2(-14f, -10f), new Vector2(114f, 26f), "0 / 3", 16, TextAnchor.MiddleRight, InkSoft);

                Text qDesc = LabelAt(font, "m_text_Desc", slot, TL, TL, new Vector2(16f, -42f), new Vector2(404f, 36f), "在草地或沙滩采集小花/贝壳", 14, TextAnchor.UpperLeft, InkSoft);
                qDesc.resizeTextForBestFit = true;
                qDesc.resizeTextMinSize = 12;
                qDesc.resizeTextMaxSize = 14;

                if (assets.GetSprite("icon_chest_epic") != null)
                {
                    Image chestIco = Icon(assets, "m_img_RewardChest", slot, "icon_chest_epic", BL, new Vector2(14f, 16f), 26f, Color.white);
                    chestIco.preserveAspect = true;
                }
                LabelAt(font, "m_text_Reward", slot, BL, BL, new Vector2(46f, 14f), new Vector2(180f, 30f), "奖励 +25 金币", 15, TextAnchor.MiddleLeft, new Color(0.76f, 0.42f, 0.12f));

                MakeButton(assets, Box("m_btn_Claim", slot, BR, BR, new Vector2(-14f, 12f), new Vector2(144f, 40f)), "button_grey", "进行中", 15, font);
            }

            LabelAt(font, "m_text_FootTip", card, BL, BL, new Vector2(26f, 18f), new Vector2(600f, 34f), "小贴士：去各座海岛游玩互动，心愿单会自动打卡哦~", 15, TextAnchor.MiddleLeft, InkSoft);
            RectTransform resetBtn = Box("m_btn_ResetRound", card, BR, BR, new Vector2(-26f, 14f), new Vector2(224f, 44f));
            MakeButton(assets, resetBtn, "button_yellow", "开启新一轮冒险", 17, font);
            resetBtn.gameObject.SetActive(false);
        }

        /// <summary>6 号岛「梦幻家园 · 专属小屋与庭院 DIY」界面：顶部星夜鎏金控制栏 + 底部暖羊皮纸工具坞。</summary>
        public static void BuildHomeUI(Transform parent, PartyCatalog assets, Font font)
        {
            // 顶部星夜鎏金浮栏
            RectTransform topBar = Box("m_go_TopBar", parent, TC, TC, new Vector2(0f, -12f), new Vector2(1090f, 58f));
            Sprite(assets, topBar, "panel", Color.white);
            Text homeTitle = LabelAt(font, "m_text_HomeTitle", topBar, TL, TL, new Vector2(18f, -9f), new Vector2(320f, 40f), "梦幻家园 DIY · 11/48", 20, TextAnchor.MiddleLeft, Champagne);
            homeTitle.resizeTextForBestFit = true;
            homeTitle.resizeTextMinSize = 14;
            homeTitle.resizeTextMaxSize = 20;

            RectTransform coinPill = Box("m_go_CoinsPill", topBar, TL, TL, new Vector2(344f, -10f), new Vector2(136f, 38f));
            Sprite(assets, coinPill, "button_yellow", Color.white).raycastTarget = false;
            Label(font, "m_text_HomeCoins", coinPill, "金币 120", 16, TextAnchor.MiddleCenter, WarmInk);

            MakeButton(assets, Box("m_btn_OrbitLeft", topBar, TL, TL, new Vector2(490f, -9f), new Vector2(62f, 40f)), "hud_pill", "左转", 15, font);
            MakeButton(assets, Box("m_btn_OrbitRight", topBar, TL, TL, new Vector2(558f, -9f), new Vector2(62f, 40f)), "hud_pill", "右转", 15, font);
            MakeButton(assets, Box("m_btn_GoHome", topBar, TR, TR, new Vector2(-252f, -9f), new Vector2(126f, 40f)), "hud_pill", "回家逛逛", 16, font);
            MakeButton(assets, Box("m_btn_Photo", topBar, TR, TR, new Vector2(-136f, -9f), new Vector2(106f, 40f)), "button_green", "拍照留念", 16, font);
            MakeButton(assets, Box("m_btn_HomeClose", topBar, TR, TR, new Vector2(-16f, -9f), new Vector2(110f, 40f)), "button_red", "完成离开", 16, font);

            // 中下选中家具操作浮条（仅点选已摆家具时展开）
            RectTransform selBar = Box("m_go_SelectBar", parent, BC, BC, new Vector2(0f, 222f), new Vector2(600f, 52f));
            Sprite(assets, selBar, "panel_light", Color.white);
            Text selName = LabelAt(font, "m_text_SelName", selBar, TL, TL, new Vector2(16f, -8f), new Vector2(204f, 36f), "已选家具", 16, TextAnchor.MiddleLeft, Ink);
            selName.resizeTextForBestFit = true;
            selName.resizeTextMinSize = 13;
            selName.resizeTextMaxSize = 16;
            MakeButton(assets, Box("m_btn_SelRotate", selBar, TL, TL, new Vector2(226f, -8f), new Vector2(112f, 36f)), "button", "旋转 R", 15, font);
            MakeButton(assets, Box("m_btn_SelMove", selBar, TL, TL, new Vector2(346f, -8f), new Vector2(112f, 36f)), "button_yellow", "移动位置", 15, font);
            MakeButton(assets, Box("m_btn_SelDelete", selBar, TL, TL, new Vector2(466f, -8f), new Vector2(114f, 36f)), "button_red", "收起", 15, font);
            selBar.gameObject.SetActive(false);

            // 底部 DIY 工具坞
            RectTransform dock = Box("m_go_Dock", parent, BC, BC, new Vector2(0f, 10f), new Vector2(1248f, 206f));
            Sprite(assets, dock, "panel_light", Color.white);
            Attach<PartyPop>(dock.gameObject);

            string[] tabs = { "全部", "卧室", "客厅", "装饰", "庭院", "换风格" };
            for (int i = 0; i < tabs.Length; i++)
                MakeButton(assets, Box("m_btn_Tab" + i, dock, TL, TL, new Vector2(16f + i * 92f, -12f), new Vector2(86f, 38f)), i == 0 ? "button" : "button_grey", tabs[i], 15, font);

            Text dockTipTxt = LabelAt(font, "m_text_DockTip", dock, TL, TL, new Vector2(574f, -12f), new Vector2(146f, 38f), "点绿格摆 · R旋转", 13, TextAnchor.MiddleCenter, InkSoft);
            dockTipTxt.resizeTextForBestFit = true;
            dockTipTxt.resizeTextMinSize = 10;
            dockTipTxt.resizeTextMaxSize = 13;
            MakeButton(assets, Box("m_btn_SelectMode", dock, TR, TR, new Vector2(-404f, -12f), new Vector2(110f, 38f)), "button_grey", "点选调整", 14, font);
            MakeButton(assets, Box("m_btn_Rotate", dock, TR, TR, new Vector2(-286f, -12f), new Vector2(110f, 38f)), "button", "旋转 0度", 14, font);
            MakeButton(assets, Box("m_btn_ResetDefault", dock, TR, TR, new Vector2(-144f, -12f), new Vector2(132f, 38f)), "button_grey", "恢复默认", 14, font);
            MakeButton(assets, Box("m_btn_ClearAll", dock, TR, TR, new Vector2(-16f, -12f), new Vector2(118f, 38f)), "button_red", "清空重搭", 14, font);

            RectTransform itemRow = Box("m_go_ItemRow", dock, BC, BC, new Vector2(0f, 12f), new Vector2(1216f, 138f));
            MakeButton(assets, Box("m_btn_PrevPage", itemRow, TL, TL, new Vector2(0f, -26f), new Vector2(50f, 82f)), "button_grey", "<", 22, font);
            MakeButton(assets, Box("m_btn_NextPage", itemRow, TR, TR, new Vector2(0f, -26f), new Vector2(50f, 82f)), "button_grey", ">", 22, font);
            for (int i = 0; i < 7; i++)
            {
                RectTransform card = Box("m_btn_Card" + i, itemRow, TL, TL, new Vector2(58f + i * 158f, -6f), new Vector2(150f, 126f));
                Image cardBg = Sprite(assets, card, "panel_light", Color.white);
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardBg;
                Attach<PartyButtonFx>(card.gameObject);

                RectTransform zonePill = Box("m_img_ZonePill", card, TL, TL, new Vector2(8f, -8f), new Vector2(56f, 24f));
                Sprite(assets, zonePill, "button", Color.white).raycastTarget = false;
                Text zoneTxt = Label(font, "m_text_Zone", zonePill, "室内", 12, TextAnchor.MiddleCenter, Ivory);
                zoneTxt.rectTransform.offsetMin = new Vector2(4f, 2f);
                zoneTxt.rectTransform.offsetMax = new Vector2(-4f, -1f);

                LabelAt(font, "m_text_Copy", card, TR, TR, new Vector2(-8f, -8f), new Vector2(72f, 22f), "0/2", 12, TextAnchor.MiddleRight, InkSoft);

                Image itemIcon = Icon(assets, "m_img_ItemIcon", card, "home_ico_bed", CC, new Vector2(0f, 14f), 40f, Color.white);
                itemIcon.preserveAspect = true;

                Text nameTxt = LabelAt(font, "m_text_ItemName", card, CC, CC, new Vector2(0f, -15f), new Vector2(138f, 24f), "甜梦公主床", 14, TextAnchor.MiddleCenter, Ink);
                nameTxt.resizeTextForBestFit = true;
                nameTxt.resizeTextMinSize = 11;
                nameTxt.resizeTextMaxSize = 14;

                RectTransform statusBar = Box("m_img_StatusBar", card, BC, BC, new Vector2(0f, 6f), new Vector2(132f, 28f));
                Sprite(assets, statusBar, "button_green", Color.white).raycastTarget = false;
                Text priceTxt = Label(font, "m_text_Price", statusBar, "点击摆放", 13, TextAnchor.MiddleCenter, Ivory);
                priceTxt.rectTransform.offsetMin = new Vector2(4f, 3f);
                priceTxt.rectTransform.offsetMax = new Vector2(-4f, -2f);
            }

            RectTransform styleRow = Box("m_go_StyleRow", dock, BC, BC, new Vector2(0f, 12f), new Vector2(1216f, 138f));
            for (int i = 0; i < PartyHomeCatalog.StyleCount; i++)
            {
                RectTransform stCard = Box("m_btn_Style" + i, styleRow, TL, TL, new Vector2(30f + i * 294f, -8f), new Vector2(274f, 122f));
                Image stBg = Sprite(assets, stCard, "panel_light", Color.white);
                var stBtn = stCard.gameObject.AddComponent<Button>();
                stBtn.targetGraphic = stBg;
                Attach<PartyButtonFx>(stCard.gameObject);

                Sprite(assets, Box("m_img_SwatchWall", stCard, TL, TL, new Vector2(22f, -14f), new Vector2(68f, 28f)), "panel_light", Color.white).raycastTarget = false;
                Sprite(assets, Box("m_img_SwatchRoof", stCard, TL, TL, new Vector2(102f, -14f), new Vector2(68f, 28f)), "panel_light", Color.white).raycastTarget = false;
                Sprite(assets, Box("m_img_SwatchFloor", stCard, TL, TL, new Vector2(182f, -14f), new Vector2(68f, 28f)), "panel_light", Color.white).raycastTarget = false;

                LabelAt(font, "m_text_StyleName", stCard, TL, TL, new Vector2(22f, -48f), new Vector2(230f, 32f), "奶油童话屋", 19, TextAnchor.MiddleCenter, Ink);
                LabelAt(font, "m_text_StyleTag", stCard, BC, BC, new Vector2(0f, 10f), new Vector2(220f, 26f), "点击切换风格", 14, TextAnchor.MiddleCenter, InkSoft);
            }
            styleRow.gameObject.SetActive(false);
        }

        /// <summary>断线遮罩窗口。</summary>
        public static void BuildOverlay(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform shadeRect = Stretch("m_img_Dim", parent);
            shadeRect.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.16f, 0.58f);
            RectTransform card = Box("m_rect_Card", parent, CC, CC, new Vector2(0f, 10f), new Vector2(620f, 232f));
            Sprite(assets, card, "panel_light", Color.white);
            Attach<PartyPop>(card.gameObject);
            RectTransform fill = Stretch("m_img_CardFill", card);
            fill.offsetMin = new Vector2(10f, 10f);
            fill.offsetMax = new Vector2(-10f, -10f);
            Image fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = new Color(0.98f, 0.96f, 0.91f, 0.65f);
            fillImg.raycastTarget = false;
            Text overlayText = Label(font, "m_text_Overlay", card, "", 24, TextAnchor.MiddleCenter, Ink);
            overlayText.rectTransform.offsetMin = new Vector2(24f, 80f);
            overlayText.rectTransform.offsetMax = new Vector2(-24f, -18f);
            overlayText.resizeTextForBestFit = true;
            overlayText.resizeTextMinSize = 17;
            overlayText.resizeTextMaxSize = 25;
            RectTransform backBtn = Box("m_btn_BackLogin", card, BC, BC, new Vector2(0f, 18f), new Vector2(228f, 50f));
            MakeButton(assets, backBtn, "button_yellow", "返回登录", 21, font);
            backBtn.gameObject.SetActive(false);
        }

        /// <summary>顶部提示条窗口。</summary>
        public static void BuildToast(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform toast = Box("m_go_Toast", parent, TC, TC, new Vector2(0f, -138f), new Vector2(560f, 52f));
            Sprite(assets, toast, "hud_pill", Color.white).raycastTarget = false;
            Text toastText = Label(font, "m_text_Toast", toast, "", 17, TextAnchor.MiddleCenter, Ivory);
            toastText.rectTransform.offsetMin = new Vector2(18f, 6f);
            toastText.rectTransform.offsetMax = new Vector2(-18f, -6f);
            toastText.resizeTextForBestFit = true;
            toastText.resizeTextMinSize = 13;
            toastText.resizeTextMaxSize = 18;
            var group = toast.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
        }

        /// <summary>加载窗口：星夜天穹底 + 鎏金标题 + 进度条 + 百分比。</summary>
        public static void BuildLoading(Transform parent, PartyCatalog assets, Font font)
        {
            RectTransform rect = Stretch("m_img_Back", parent);
            rect.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.12f, 0.21f, 1f);
            LabelAt(font, "m_text_Title", rect, CC, CC, new Vector2(0f, 112f), new Vector2(900f, 92f), "派 对 小 岛", 64, TextAnchor.MiddleCenter, Champagne);
            RectTransform bar = Box("m_go_BarBack", rect, CC, CC, new Vector2(0f, -38f), new Vector2(520f, 20f));
            Sprite(assets, bar, "bar_back", Color.white).raycastTarget = false;
            RectTransform fill = Box("m_img_BarFill", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(520f, 20f));
            Sprite(assets, fill, "bar_fill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_Progress", rect, CC, CC, new Vector2(0f, -84f), new Vector2(520f, 36f), "0%", 21, TextAnchor.MiddleCenter, Ivory);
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
            Image bg = Sprite(assets, Stretch("m_img_Bg", plate), "hud_pill", new Color(1f, 1f, 1f, 0.88f));
            bg.raycastTarget = false;
            Text name = MakeText(font, Stretch("m_text_Name", plate), "", 16, TextAnchor.MiddleCenter, Ivory, true);
            name.rectTransform.anchoredPosition = new Vector2(8f, 0f);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            Icon(assets, "m_img_Dot", plate, "round", CC, Vector2.zero, 10f, Color.white);
            LabelAt(font, "m_text_Me", plate, TC, BC, new Vector2(0f, 4f), new Vector2(52f, 18f), "▼", 14, TextAnchor.MiddleCenter, Gold);
            RectTransform bubble = Box("m_go_Bubble", plate, TC, BC, new Vector2(0f, 26f), new Vector2(264f, 48f));
            Sprite(assets, bubble, "bubble", Color.white).raycastTarget = false;
            var bubblePop = Attach<PartyPop>(bubble.gameObject);
            if (bubblePop != null) bubblePop.Duration = 0.18f;
            Label(font, "m_text_BubbleText", bubble, "", 17, TextAnchor.MiddleCenter, Ink);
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

        /// <summary>角落小地图与 M 键七岛大地图窗口。</summary>
        public static void BuildMinimap(Transform parent, PartyCatalog assets, Font font)
        {
            const float miniW = 220f, miniH = 148f;
            const float viewW = MinimapUI.MiniViewportW, viewH = MinimapUI.MiniViewportH;
            const float miniMapW = MinimapUI.MiniMapW;
            float miniMapH = ParkMinimapMath.MapHeight(miniMapW);

            RectTransform mini = Box("m_go_MiniPanel", parent, TL, TL, new Vector2(16f, -64f), new Vector2(miniW, miniH));
            Image miniBg = Sprite(assets, mini, "panel", Color.white);
            var miniBtn = mini.gameObject.AddComponent<Button>();
            miniBtn.targetGraphic = miniBg;
            Attach<PartyButtonFx>(mini.gameObject);

            RectTransform viewport = Box("m_go_MiniViewport", mini, CC, CC, Vector2.zero, new Vector2(viewW, viewH));
            Image vpMaskImg = Sprite(assets, viewport, "input", Color.white);
            vpMaskImg.raycastTarget = false;
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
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
            RectTransform miniHintBg = Box("m_img_MiniHintBg", mini, BR, BR, new Vector2(-8f, 6f), new Vector2(68f, 22f));
            Sprite(assets, miniHintBg, "hud_pill", Color.white).raycastTarget = false;
            LabelAt(font, "m_text_MiniHint", mini, BR, BR, new Vector2(-8f, 6f), new Vector2(68f, 22f), "M 地图", 11, TextAnchor.MiddleCenter, Ivory);

            // 全岛大地图（默认关闭）
            RectTransform bigPanel = Stretch("m_go_BigPanel", parent);
            RectTransform bigDim = Stretch("m_img_BigDim", bigPanel);
            var dimImg = bigDim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.08f, 0.16f, 0.56f);
            bigDim.gameObject.AddComponent<Button>().targetGraphic = dimImg;

            RectTransform card = Box("m_rect_Card", bigPanel, CC, CC, new Vector2(0f, 2f), new Vector2(760f, 700f));
            Sprite(assets, card, "panel_light", Color.white);
            AddModalHeader(assets, card, 68f);
            Attach<PartyPop>(card.gameObject);
            LabelAt(font, "m_text_Title", card, TC, TC, new Vector2(-24f, -14f), new Vector2(660f, 40f), "派对小岛 · 七岛全览图（按 M 或点空白处关闭）", 21, TextAnchor.MiddleLeft, Champagne);

            MakeModalCloseButton(assets, font, card, "m_btn_BigClose", new Vector2(-16f, -13f), 42f);

            const float bigMapW = MinimapUI.BigMapW;
            float bigMapH = ParkMinimapMath.MapHeight(bigMapW);
            RectTransform bigMap = Box("m_go_BigMap", card, BC, BC, new Vector2(0f, 114f), new Vector2(bigMapW, bigMapH));
            RectTransform bigBase = Box("m_img_BigBase", bigMap, CC, CC, Vector2.zero, new Vector2(bigMapW, bigMapH));
            Sprite(assets, bigBase, ParkAssetList.MinimapBase, Color.white, false).raycastTarget = false;
            Stretch("m_go_BigDots", bigMap);
            for (int i = 0; i < MinimapIcons.Length; i++)
            {
                int group = MinimapIcons[i].group;
                ParkFacility f = PartyParkLevel.Facilities[group];
                ParkMinimapMath.WorldToMap(f.Center.X.ToFloat(), f.Center.Z.ToFloat(), bigMapW, out float ix, out float iy);
                float dx = 0f, dy = 0f;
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
                    case ParkGroup.Coaster: dx = 0f; dy = 4f; break;
                    case ParkGroup.WaterPark: dx = 10f; dy = -16f; break;
                    case ParkGroup.GlassWalk: dx = 10f; dy = 12f; break;
                    case ParkGroup.FerrisWheel: dx = 0f; dy = 4f; break;
                }
                Icon(assets, "BigIcon_" + i, bigMap, MinimapIcons[i].sprite, CC, new Vector2(ix + dx, iy + dy), 13f, Color.white);
            }
            // 图面仅保留 7 座主岛核心地标胶囊标签（主城广场标签下移避开喷泉出生点人物箭头）
            (string label, float wx, float wz)[] primaryIslands =
            {
                ("主城广场", 0f, -8.2f),
                ("东游乐园", 54f, 1f),
                ("西海滨岛", -45f, 2f),
                ("北天空岛", 2f, 43f),
                ("南商场岛", 0f, -36f),
                ("梦幻家园", 43f, -37f),
                ("极速赛车岛", -70f, 64f)
            };
            for (int i = 0; i < primaryIslands.Length; i++)
            {
                ParkMinimapMath.WorldToMap(primaryIslands[i].wx, primaryIslands[i].wz, bigMapW, out float mx, out float my);
                RectTransform tagBg = Box("MainTagBg_" + i, bigMap, CC, CC, new Vector2(mx, my), new Vector2(96f, 24f));
                Sprite(assets, tagBg, "hud_pill", Color.white).raycastTarget = false;
                LabelAt(font, "MainLabel_" + i, bigMap, CC, CC, new Vector2(mx, my), new Vector2(92f, 22f), primaryIslands[i].label, 14, TextAnchor.MiddleCenter, Ivory);
            }
            Icon(assets, "m_img_BigArrow", bigMap, ParkAssetList.MinimapArrow, CC, Vector2.zero, 26f, Color.white);

            // 7 座海岛居中 4+3 快速传送胶囊（默认第 1 岛当前高亮，运行时动态同步）
            string[] warpNames = { "1 主城广场", "2 东游乐园", "3 西海滨岛", "4 北天空岛", "5 南商场岛", "6 梦幻家园", "7 极速赛车岛" };
            string[] warpSprites = { "button", "button_grey", "button_grey", "button_grey", "button_grey", "button_grey", "button_grey" };
            for (int i = 0; i < warpNames.Length; i++)
            {
                int row = i < 4 ? 0 : 1;
                int col = i < 4 ? i : i - 4;
                float wx = row == 0 ? (col - 1.5f) * 168f : (col - 1.0f) * 168f;
                float wy = row == 0 ? 60f : 12f;
                RectTransform wb = Box("m_btn_Warp" + (i + 1), card, BC, BC, new Vector2(wx, wy), new Vector2(158f, 40f));
                MakeButton(assets, wb, warpSprites[i], warpNames[i], 15, font);
            }
            bigPanel.gameObject.SetActive(false);
        }

        /// <summary>触屏控件窗口（TouchControlsUI）：金色星盘摇杆 + 双金环技能勋章。</summary>
        public static void BuildTouchControls(Transform root, PartyCatalog assets, Font font)
        {
            RectTransform safe = Stretch("m_rect_SafeArea", root);

            RectTransform stick = Box("m_rect_Stick", safe, BL, CC,
                new Vector2(TouchControlsUI.Margin + TouchControlsUI.DesignStick * 0.5f, TouchControlsUI.Margin + TouchControlsUI.DesignStick * 0.5f),
                new Vector2(TouchControlsUI.DesignStick, TouchControlsUI.DesignStick));
            Sprite(assets, Stretch("m_img_StickBase", stick), "joy_ring", Color.white, false);
            float knobSize = TouchControlsUI.DesignStick * TouchControlsUI.KnobScale;
            Sprite(assets, Box("m_img_StickKnob", stick, CC, CC, Vector2.zero, new Vector2(knobSize, knobSize)), "joy_knob", Color.white, false).raycastTarget = false;

            RectTransform actions = Box("m_go_Actions", safe, BR, BR, Vector2.zero, Vector2.zero);
            TouchRoundButton(assets, font, "m_btn_Jump", actions, "跳", new Color(0.92f, 1f, 0.96f, 1f));
            TouchRoundButton(assets, font, "m_btn_Dash", actions, "冲刺", Color.white, null, "icon_dash");
            TouchRoundButton(assets, font, "m_btn_Grab", actions, "抓举", Color.white, null, "icon_grab");
            TouchRoundButton(assets, font, "m_btn_Emote", actions, "表情", Color.white);

            RectTransform tray = Box("m_go_EmoteTray", actions, CC, CC, Vector2.zero, Vector2.zero);
            for (int i = 0; i < EmoteLabels.Length; i++)
                TouchRoundButton(assets, font, "m_btn_Emote" + (i + 1), tray, EmoteLabels[i], Color.white, "emote_" + (i + 1));
            tray.gameObject.SetActive(false);

            RectTransform topRight = Box("m_go_TopRight", safe, TR, TR, Vector2.zero, Vector2.zero);
            TouchRoundButton(assets, font, "m_btn_Chat", topRight, "聊天", Color.white, null, "icon_chat");
            TouchRoundButton(assets, font, "m_btn_Map", topRight, "地图", Color.white);
        }

        static void TouchRoundButton(PartyCatalog assets, Font font, string name, Transform parent, string label, Color tint, string iconSprite = null, string watermarkSprite = null)
        {
            RectTransform rect = Box(name, parent, CC, CC, Vector2.zero, new Vector2(TouchControlsUI.DesignButton, TouchControlsUI.DesignButton));
            Image image = Sprite(assets, rect, "hud_medallion", tint, false);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            if (watermarkSprite != null)
            {
                Image wm = Icon(assets, "m_img_Watermark", rect, watermarkSprite, CC, Vector2.zero, 54f, new Color(0.95f, 0.88f, 0.72f, 0.28f));
                wm.preserveAspect = true;
            }
            if (iconSprite != null) Icon(assets, "m_img_Icon", rect, iconSprite, CC, new Vector2(0f, 15f), 40f, Color.white);
            Text text = Label(font, "m_text_Label", rect, label, iconSprite != null ? 16 : 24, TextAnchor.MiddleCenter, Ivory);
            if (iconSprite != null)
            {
                text.rectTransform.offsetMin = new Vector2(4f, 8f);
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

            Icon(assets, "m_img_StickerTL", overlay, "emote_1", TL, new Vector2(56f, -46f), 44f, Color.white);
            Icon(assets, "m_img_StickerTR", overlay, "emote_4", TR, new Vector2(-56f, -46f), 44f, Color.white);
            Icon(assets, "m_img_StickerL", overlay, "icon_coin", BL, new Vector2(64f, 64f), 48f, Color.white);
            Icon(assets, "m_img_StickerR", overlay, "weather_sunny", BR, new Vector2(-64f, 64f), 50f, Color.white);
            LabelAt(font, "m_text_PolaroidCaption", overlay, BC, BC, new Vector2(0f, 126f), new Vector2(1100f, 30f), "Party Island ♥", 18, TextAnchor.MiddleCenter, Ink);

            // 2. 快门白色闪光层
            RectTransform flashRect = Stretch("m_img_Flash", root);
            Image flashImg = flashRect.gameObject.AddComponent<Image>();
            flashImg.color = new Color(1f, 1f, 1f, 0f);
            flashImg.raycastTarget = false;
            flashRect.gameObject.SetActive(false);

            // 3. 底部轻量摄影控制坞
            RectTransform dock = Box("m_go_Dock", root, BC, BC, new Vector2(0f, 10f), new Vector2(1012f, 108f));
            Sprite(assets, dock, "panel_light", new Color(1f, 1f, 1f, 0.96f));
            for (int i = 0; i < PhotoUI.PoseNames.Length; i++)
            {
                float px = (i - 2.5f) * 160f;
                MakeButton(assets, Box("m_btn_Pose" + i, dock, TC, TC, new Vector2(px, -8f), new Vector2(150f, 36f)),
                    i == 1 ? "button" : "button_grey", PhotoUI.PoseNames[i], 15, font);
            }
            for (int i = 0; i < PhotoUI.FrameNames.Length; i++)
            {
                float fx = -422f + i * 116f;
                MakeButton(assets, Box("m_btn_Frame" + i, dock, BC, BC, new Vector2(fx, 10f), new Vector2(108f, 38f)),
                    i == 1 ? "button_green" : "button_grey", PhotoUI.FrameNames[i], 14, font);
            }
            MakeButton(assets, Box("m_btn_PetToggle", dock, BC, BC, new Vector2(82f, 10f), new Vector2(152f, 38f)), "button_yellow", "萌宠同框:开", 14, font);
            MakeButton(assets, Box("m_btn_Shutter", dock, BC, BC, new Vector2(262f, 10f), new Vector2(160f, 40f)), "button_green", "咔嚓拍照", 17, font);
            MakeButton(assets, Box("m_btn_Close", dock, BC, BC, new Vector2(414f, 10f), new Vector2(110f, 40f)), "button_red", "退出", 16, font);
        }
    }
}
