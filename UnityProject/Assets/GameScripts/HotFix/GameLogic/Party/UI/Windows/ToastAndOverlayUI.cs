using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 顶部提示条（Tips 层）：有人加入、离开时滑出一条提示，自己消隐。
    /// </summary>
    [Window(UILayer.Tips, "ToastUI")]
    public class ToastUI : UIWindow
    {
        GameObject _toast;
        CanvasGroup _toastGroup;
        Text _toastText;
        RectTransform _toastRect;
        float _toastTime;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _toast = FindChild("m_go_Toast").gameObject;
            _toastRect = (RectTransform)_toast.transform;
            _toastGroup = _toast.GetComponent<CanvasGroup>();
            _toastText = FindChildComponent<Text>("m_go_Toast/m_text_Toast");
        }

        protected override void OnCreate()
        {
            _toast.SetActive(false);
        }

        /// <summary>顶部滑出一条提示。</summary>
        public void Toast(string message)
        {
            _toastText.text = message;
            _toastTime = 3.4f;
            _toast.SetActive(true);
            PartyHud.PlaySound("toast");
        }

        public void Clear()
        {
            _toastTime = 0f;
            if (_toast != null) _toast.SetActive(false);
        }

        protected override void OnUpdate()
        {
            if (!_toast.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            _toastTime -= dt;
            float show = Mathf.Clamp01((3.4f - _toastTime) / 0.2f) * Mathf.Clamp01(_toastTime / 0.3f);
            _toastGroup.alpha = show;
            float baseY = PartyHud.Current != null && PartyHud.Current.HomeVisible ? -92f
                : (PartyHud.Current != null && (PartyHud.Current.MenuOpen || PartyHud.Current.BigMapOpen) ? -24f : -182f);
            _toastRect.anchoredPosition = new Vector2(0f, baseY + (1f - show) * 14f);
            if (_toastTime <= 0f) _toast.SetActive(false);
        }
    }

    /// <summary>
    /// 断线/错误遮罩（System 层）：连接中断、入场被拒这类必须让玩家看到的信息。
    /// </summary>
    [Window(UILayer.System, "OverlayUI")]
    public class OverlayUI : UIWindow
    {
        GameObject _dim, _card;
        Text _overlayText;
        Button _backBtn;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _dim = FindChild("m_img_Dim").gameObject;
            _card = FindChild("m_rect_Card").gameObject;
            _overlayText = FindChildComponent<Text>("m_rect_Card/m_text_Overlay");
            _backBtn = FindChildComponent<Button>("m_rect_Card/m_btn_BackLogin");
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void OnCreate()
        {
            _dim.SetActive(false);
            _card.SetActive(false);
            if (_backBtn != null) _backBtn.gameObject.SetActive(false);
        }

        protected override void RegisterEvent()
        {
            AddUIEvent<string>(INetEvent_Event.OnJoinRejected, HandleJoinRejected);
            AddUIEvent<string>(INetEvent_Event.OnConnectionOverlay, ShowOverlay);
            _backBtn?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                ShowOverlay("", false);
                PartyHud.Current?.RequestReturnToLogin();
            });
        }

        void HandleJoinRejected(string message)
        {
            PartySession session = PartyHud.Current?.Session;
            bool allowBack = session != null && (session.JoinedLanRoom || session.JoinedExisting);
            ShowOverlay(message, allowBack);
        }

        /// <summary>传空字符串收起。</summary>
        public void ShowOverlay(string message) => ShowOverlay(message, false);

        /// <summary>显示断线/进不去提示，可选显示“返回登录”按钮。</summary>
        public void ShowOverlay(string message, bool allowReturnToLogin)
        {
            bool show = !string.IsNullOrEmpty(message);
            if (show) _overlayText.text = message;
            if (_backBtn != null) _backBtn.gameObject.SetActive(show && allowReturnToLogin);
            if (_card.activeSelf != show)
            {
                _card.SetActive(show);
                _dim.SetActive(show);
            }
        }

        public bool OverlayVisible => _card.activeSelf;
    }
}
