using GameLogic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 触屏控件窗口：左下虚拟摇杆，右下跳/二段跳、冲刺、抓举、表情，右上聊天和地图。
    /// 手指归属与按钮按下判定全部由 TouchControlsModel 负责（支持真机触摸、鼠标模拟与 ScriptedTouchSource）。
    /// </summary>
    [Window(UILayer.UI, "TouchControlsUI")]
    public class TouchControlsUI : UIWindow
    {
        /// <summary>按钮的最小物理边长（毫米）。</summary>
        public const float MinButtonMillimeters = 9f;
        /// <summary>1600×900 画布上的设计尺寸（画布单位）。</summary>
        public const float DesignButton = 112f, DesignStick = 240f, Margin = 36f, Gap = 14f;
        /// <summary>跳按钮比其他按钮大多少倍。</summary>
        public const float JumpScale = 1.3f;
        /// <summary>柄的直径占底座直径的比例。</summary>
        public const float KnobScale = 0.42f;
        /// <summary>柄最多能离开中心多远，占底座半径的比例。</summary>
        public const float StickTravel = 0.75f;
        /// <summary>手指落在底座半径的这个倍数以内算抓住摇杆。</summary>
        public const float StickGrabScale = 1.25f;
        /// <summary>摇杆底座的最小直径是最小按钮边长的多少倍。</summary>
        public const float StickMinButtons = 2.2f;
        const float GearMargin = 18f, GearWidth = 112f;
        const float HeldScale = 0.92f;

        static readonly string[] ButtonPaths =
        {
            "m_rect_SafeArea/m_go_Actions/m_btn_Jump",
            "m_rect_SafeArea/m_go_Actions/m_btn_Dash",
            "m_rect_SafeArea/m_go_Actions/m_btn_Grab",
            "m_rect_SafeArea/m_go_Actions/m_btn_Emote",
            "m_rect_SafeArea/m_go_TopRight/m_btn_Chat",
            "m_rect_SafeArea/m_go_TopRight/m_btn_Map",
            "m_rect_SafeArea/m_go_Actions/m_go_EmoteTray/m_btn_Emote1",
            "m_rect_SafeArea/m_go_Actions/m_go_EmoteTray/m_btn_Emote2",
            "m_rect_SafeArea/m_go_Actions/m_go_EmoteTray/m_btn_Emote3",
            "m_rect_SafeArea/m_go_Actions/m_go_EmoteTray/m_btn_Emote4"
        };

        RectTransform _safeArea, _stick, _stickKnob;
        GameObject _emoteTray, _grabBtnGo, _emoteBtnGo;
        UnityEngine.UI.Image _stickBaseImg, _stickKnobImg, _jumpImg, _dashImg, _grabImg;
        UnityEngine.UI.Text _jumpLabel, _dashLabel, _grabLabel, _emoteLabel;
        readonly RectTransform[] _buttons = new RectTransform[TouchControlsModel.ButtonCount];
        readonly Vector3[] _corners = new Vector3[4];
        SafeAreaFitter _fitter;
        TouchInput _input;
        Camera _uiCamera;
        bool _layoutDirty = true;
        int _lastWidth, _lastHeight;
        float _lastDpi, _pixelsPerUnit, _stickTravelUnits, _stickDiameter;
        Vector2 _stickHomePos;

        public float ButtonSize { get; private set; }
        public float PixelsPerUnit => _pixelsPerUnit;
        public RectTransform ButtonRect(TouchButtonId id) => _buttons[(int)id];
        public RectTransform StickRect => _stick;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _safeArea = (RectTransform)FindChild("m_rect_SafeArea");
            _stick = (RectTransform)FindChild("m_rect_SafeArea/m_rect_Stick");
            _stickKnob = (RectTransform)FindChild("m_rect_SafeArea/m_rect_Stick/m_img_StickKnob");
            _stickBaseImg = FindChildComponent<UnityEngine.UI.Image>("m_rect_SafeArea/m_rect_Stick/m_img_StickBase");
            _stickKnobImg = _stickKnob != null ? _stickKnob.GetComponent<UnityEngine.UI.Image>() : null;
            _emoteTray = FindChild("m_rect_SafeArea/m_go_Actions/m_go_EmoteTray").gameObject;
            for (int i = 0; i < ButtonPaths.Length; i++)
                _buttons[i] = (RectTransform)FindChild(ButtonPaths[i]);
            _jumpImg = _buttons[(int)TouchButtonId.Jump]?.GetComponent<UnityEngine.UI.Image>();
            _jumpLabel = FindChildComponent<UnityEngine.UI.Text>("m_rect_SafeArea/m_go_Actions/m_btn_Jump/m_text_Label");
            _dashImg = _buttons[(int)TouchButtonId.Dash]?.GetComponent<UnityEngine.UI.Image>();
            _dashLabel = FindChildComponent<UnityEngine.UI.Text>("m_rect_SafeArea/m_go_Actions/m_btn_Dash/m_text_Label");
            _grabBtnGo = _buttons[(int)TouchButtonId.Grab]?.gameObject;
            _grabImg = _buttons[(int)TouchButtonId.Grab]?.GetComponent<UnityEngine.UI.Image>();
            _grabLabel = FindChildComponent<UnityEngine.UI.Text>("m_rect_SafeArea/m_go_Actions/m_btn_Grab/m_text_Label");
            _emoteBtnGo = _buttons[(int)TouchButtonId.Emote]?.gameObject;
            _emoteLabel = FindChildComponent<UnityEngine.UI.Text>("m_rect_SafeArea/m_go_Actions/m_btn_Emote/m_text_Label");
        }

        protected override void OnCreate()
        {
            _fitter = _safeArea.gameObject.AddComponent<SafeAreaFitter>();
            _fitter.Changed += MarkLayoutDirty;
            Canvas root = Canvas != null ? Canvas.rootCanvas : null;
            _uiCamera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
        }

        protected override void OnDestroy()
        {
            if (_fitter != null) _fitter.Changed -= MarkLayoutDirty;
            if (_input != null) _input.Model.Reset();
        }

        /// <summary>接上输入。之后窗口每帧和 input.Model 交换数据。</summary>
        public void Bind(TouchInput input)
        {
            _input = input;
            _layoutDirty = true;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject != null && gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
                if (!visible) _input?.Model.Reset();
                else _layoutDirty = true;
            }
        }

        public void RefreshCombatState(PartyClient client, PartyWorldView view)
        {
            bool aerial = view != null && view.Aerial.Active;
            if (_grabBtnGo != null && _grabBtnGo.activeSelf == aerial) _grabBtnGo.SetActive(!aerial);
            if (_emoteBtnGo != null && _emoteBtnGo.activeSelf == aerial) _emoteBtnGo.SetActive(!aerial);
            if (_input != null)
            {
                _input.SuppressEmoteTray = aerial || (view != null && view.VehicleDriveActive);
                _input.Model.SetButtonEnabled(TouchButtonId.Grab, !aerial);
                _input.Model.SetButtonEnabled(TouchButtonId.Emote, !aerial);
            }
            if (aerial)
            {
                if (_jumpLabel != null && _jumpLabel.text != "上升") _jumpLabel.text = "上升";
                if (_jumpImg != null)
                {
                    Sprite med = PartyHud.Catalog?.GetSprite("hud_medallion");
                    if (med != null) _jumpImg.sprite = med;
                    _jumpImg.color = new Color(0.86f, 1f, 0.94f, 1f);
                }
                if (_dashLabel != null && _dashLabel.text != "下降") _dashLabel.text = "下降";
                if (_dashImg != null) _dashImg.color = new Color(0.82f, 0.94f, 1f, 1f);
                return;
            }
            if (view != null && view.VehicleDriveActive)
            {
                if (_grabBtnGo != null && !_grabBtnGo.activeSelf) _grabBtnGo.SetActive(true);
                if (_emoteBtnGo != null && !_emoteBtnGo.activeSelf) _emoteBtnGo.SetActive(true);
                if (_input != null)
                {
                    _input.Model.SetButtonEnabled(TouchButtonId.Grab, true);
                    _input.Model.SetButtonEnabled(TouchButtonId.Emote, true);
                }
                if (_jumpLabel != null && _jumpLabel.text != "油门") _jumpLabel.text = "油门";
                if (_jumpImg != null)
                {
                    Sprite med = PartyHud.Catalog?.GetSprite("hud_medallion");
                    if (med != null) _jumpImg.sprite = med;
                    _jumpImg.color = new Color(0.88f, 1f, 0.92f, 1f);
                }
                if (_dashLabel != null)
                {
                    if (_dashLabel.text != "刹车\n倒车") _dashLabel.text = "刹车\n倒车";
                    if (_dashLabel.alignment != TextAnchor.MiddleCenter) _dashLabel.alignment = TextAnchor.MiddleCenter;
                }
                if (_grabLabel != null && _grabLabel.text != "氮气") _grabLabel.text = "氮气";
                if (_emoteLabel != null && _emoteLabel.text != "漂移") _emoteLabel.text = "漂移";
                if (_dashImg != null) _dashImg.color = new Color(1f, 0.72f, 0.72f, 1f);
                if (_grabImg != null) _grabImg.color = view.VehicleNitroNormalized > 0.08f
                    ? new Color(0.80f, 0.96f, 1f, 1f)
                    : new Color(0.60f, 0.63f, 0.70f, 0.65f);
                return;
            }
            if (_emoteLabel != null && _emoteLabel.text != "表情") _emoteLabel.text = "表情";
            PartyPlayer me = client?.Sim?.GetPlayer(client.PlayerId);
            LobbySync.Physics.FixBody body = client?.Sim?.Physics?.GetBody(client.PlayerId);
            bool canDoubleJump = me != null && body != null
                && !body.Grounded
                && me.AirJumpsUsed == 0
                && me.State != PartyPlayerState.Swimming
                && me.State != PartyPlayerState.Riding
                && !me.Ride.Riding;
            string wantJump = canDoubleJump ? "二段跳" : "跳";
            if (_jumpLabel != null && _jumpLabel.text != wantJump) _jumpLabel.text = wantJump;
            if (_jumpImg != null)
            {
                Sprite jumpSpr = PartyHud.Catalog?.GetSprite(canDoubleJump ? "hud_medallion_pressed" : "hud_medallion");
                if (jumpSpr != null) _jumpImg.sprite = jumpSpr;
                _jumpImg.color = canDoubleJump ? new Color(0.82f, 1f, 0.94f, 1f) : new Color(0.92f, 1f, 0.96f, 1f);
            }
            bool dashCooling = me != null && me.DashCooldown > 0;
            if (_dashLabel != null)
            {
                string wantDash = dashCooling ? "冷却" : "冲刺";
                if (_dashLabel.text != wantDash) _dashLabel.text = wantDash;
            }
            if (_dashImg != null)
                _dashImg.color = dashCooling ? new Color(0.62f, 0.65f, 0.72f, 0.70f) : Color.white;

            bool carrying = body != null && body.Carrying != 0;
            if (_grabLabel != null)
            {
                string wantGrab = carrying ? "扔出" : "抓举";
                if (_grabLabel.text != wantGrab) _grabLabel.text = wantGrab;
            }
            if (_grabImg != null)
                _grabImg.color = carrying ? new Color(1f, 0.88f, 0.55f, 1f) : Color.white;
        }

        void MarkLayoutDirty() => _layoutDirty = true;

        protected override void OnUpdate()
        {
            if (_input == null) return;

            float dpi = _input.Source.Dpi;
            if (Screen.width != _lastWidth || Screen.height != _lastHeight || dpi != _lastDpi) _layoutDirty = true;
            if (_layoutDirty) ApplyLayout(dpi);
            if (_pixelsPerUnit <= 0f) return;

            PushRectsToModel();
            RefreshVisuals();
        }

        void ApplyLayout(float dpi)
        {
            _pixelsPerUnit = MeasurePixelsPerUnit();
            if (_pixelsPerUnit <= 0f) return;

            _layoutDirty = false;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _lastDpi = dpi;

            float minUnits = TouchMetrics.MinCanvasUnits(MinButtonMillimeters, dpi, _pixelsPerUnit);
            float s = Mathf.Clamp(Mathf.Max(DesignButton, minUnits), DesignButton, 126f);
            float big = s * JumpScale;
            ButtonSize = s;

            Place(TouchButtonId.Jump, -(Margin + big * 0.5f), Margin + big * 0.5f, big);
            Place(TouchButtonId.Dash, -(Margin + big + Gap + s * 0.5f), Margin + s * 0.5f, s);
            Place(TouchButtonId.Grab, -(Margin + s * 0.5f), Margin + big + Gap + s * 0.5f, s);
            Place(TouchButtonId.Emote, -(Margin + big + Gap + s * 0.5f), Margin + s + Gap + s * 0.5f, s);

            float trayY = Margin + big + Gap + s + Gap + s * 0.5f;
            for (int i = 0; i < PartyInput.MaxEmote; i++)
            {
                int fromRight = PartyInput.MaxEmote - 1 - i;
                Place(TouchButtonId.Emote1 + i, -(Margin + s * 0.5f) - fromRight * (s + Gap), trayY, s);
            }

            float topY = -(GearMargin + s * 0.5f);
            float mapX = -(GearMargin + GearWidth + Gap + s * 0.5f);
            Place(TouchButtonId.Map, mapX, topY, s);
            Place(TouchButtonId.Chat, mapX - (s + Gap), topY, s);

            _stickDiameter = Mathf.Clamp(Mathf.Max(DesignStick, minUnits * StickMinButtons), DesignStick, 264f);
            _stickHomePos = new Vector2(Margin + _stickDiameter * 0.5f, Margin + _stickDiameter * 0.5f);
            _stick.anchoredPosition = _stickHomePos;
            _stick.sizeDelta = new Vector2(_stickDiameter, _stickDiameter);
            float knob = _stickDiameter * KnobScale;
            _stickKnob.sizeDelta = new Vector2(knob, knob);
            _stickTravelUnits = _stickDiameter * 0.5f * StickTravel;
        }

        void Place(TouchButtonId id, float x, float y, float size)
        {
            RectTransform rect = _buttons[(int)id];
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(size, size);
        }

        float MeasurePixelsPerUnit()
        {
            float units = _safeArea.rect.width;
            if (units <= 0f) return 0f;
            return ScreenRect(_safeArea).width / units;
        }

        Rect ScreenRect(RectTransform rect)
        {
            rect.GetWorldCorners(_corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(_uiCamera, _corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(_uiCamera, _corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        void PushRectsToModel()
        {
            TouchControlsModel model = _input.Model;
            for (int i = 0; i < _buttons.Length; i++)
            {
                _buttons[i].localScale = Vector3.one;
                model.SetButtonRect((TouchButtonId)i, ScreenRect(_buttons[i]));
            }
            Rect safePx = ScreenRect(_safeArea);
            Vector3 homeLocal = new Vector3(_safeArea.rect.xMin + _stickHomePos.x, _safeArea.rect.yMin + _stickHomePos.y, 0f);
            model.StickCenter = RectTransformUtility.WorldToScreenPoint(_uiCamera, _safeArea.TransformPoint(homeLocal));
            model.StickRadius = _stickTravelUnits * _pixelsPerUnit;
            model.StickGrabRadius = _stickDiameter * 0.5f * StickGrabScale * _pixelsPerUnit;
            model.FloatingStickBounds = new Rect(safePx.xMin, safePx.yMin, safePx.width * 0.44f, safePx.height * 0.58f);
        }

        void RefreshVisuals()
        {
            TouchControlsModel model = _input.Model;
            if (model.StickActive && _safeArea != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_safeArea, model.ActiveStickCenter, _uiCamera, out Vector2 stickLocal))
            {
                _stick.anchoredPosition = stickLocal - _safeArea.rect.min;
            }
            else
            {
                _stick.anchoredPosition = _stickHomePos;
            }
            _stickKnob.anchoredPosition = model.StickKnobOffset / _pixelsPerUnit;
            bool sprinting = model.StickActive && model.Move.magnitude >= TouchInput.SprintThreshold;
            if (_stickBaseImg != null)
                _stickBaseImg.color = sprinting ? new Color(1f, 0.90f, 0.56f, 1f) : Color.white;
            if (_stickKnobImg != null)
                _stickKnobImg.color = sprinting ? new Color(1f, 0.94f, 0.64f, 1f) : Color.white;
            if (_emoteTray.activeSelf != _input.EmoteTrayOpen) _emoteTray.SetActive(_input.EmoteTrayOpen);
            for (int i = 0; i < _buttons.Length; i++)
                _buttons[i].localScale = model.IsHeld((TouchButtonId)i) ? new Vector3(HeldScale, HeldScale, 1f) : Vector3.one;
        }
    }
}
