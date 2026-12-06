using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 登录窗口：启动画面 + 名字/颜色/造型选择 + 进入按钮。Prefab 由 PartyUIPrefabBuilder 生成。
    /// </summary>
    [Window(UILayer.UI, "LoginUI")]
    public class LoginUI : UIWindow
    {
        GameObject _splash;
        CanvasGroup _splashGroup;
        float _splashTime;
        InputField _nameField;
        readonly Image[] _colorRings = new Image[8];
        readonly Image[] _lookButtons = new Image[PartyLook.Count];
        int _chosenColor = -1, _chosenLook = -1;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _splash = FindChild("m_go_Splash").gameObject;
            _splashGroup = _splash.GetComponent<CanvasGroup>();
            _nameField = FindChildComponent<InputField>("m_rect_Card/m_input_Name");
            for (int i = 0; i < 8; i++)
                _colorRings[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Color" + i);
            for (int i = 0; i < PartyLook.Count; i++)
                _lookButtons[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Look" + i);
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
            PartyUIBuilder.AttachPop(rectTransform, "m_go_Splash/m_img_Logo", 0.5f);
        }

        protected override void RegisterEvent()
        {
            for (int i = 0; i < 8; i++)
            {
                int index = i;
                _colorRings[i].GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    _chosenColor = _chosenColor == index ? -1 : index;
                    RefreshLoginChoices();
                });
            }
            for (int i = 0; i < PartyLook.Count; i++)
            {
                int index = i;
                _lookButtons[i].GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    _chosenLook = _chosenLook == index ? -1 : index;
                    RefreshLoginChoices();
                });
            }
            FindChildComponent<Button>("m_rect_Card/m_btn_Enter").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                SubmitLogin();
            });
        }

        protected override void OnCreate()
        {
            _chosenColor = PartySettings.ColorIndex;
            _chosenLook = PartySettings.LookIndex;
            _nameField.text = PartySettings.PlayerName;
            RefreshLoginChoices();
        }

        void RefreshLoginChoices()
        {
            for (int i = 0; i < _colorRings.Length; i++) _colorRings[i].color = i == _chosenColor ? PartyUIBuilder.Ink : new Color(0.84f, 0.89f, 0.96f);
            for (int i = 0; i < _lookButtons.Length; i++)
                _lookButtons[i].sprite = PartyHud.Catalog.GetSprite(i == _chosenLook ? "ui_button_green" : "ui_button_blue");
        }

        public bool IsTyping => _nameField != null && _nameField.isFocused;
        public string TypedName { get => _nameField.text; set => _nameField.text = value; }

        public void SubmitLogin()
        {
            string name = _nameField.text.Trim();
            if (name.Length == 0) name = "小岛客" + Random.Range(10, 99);
            PartySettings.PlayerName = name;
            PartySettings.ColorIndex = _chosenColor;
            PartySettings.LookIndex = _chosenLook;
            PartySettings.Save();
            PartyHud.Current?.SubmitLogin(name, _chosenColor, _chosenLook);
        }

        /// <summary>显示登录卡片（窗口被复用时卡片可能还是 HideLogin 收起的状态）。</summary>
        public void ShowLogin()
        {
            FindChild("m_img_Dim").gameObject.SetActive(true);
            FindChild("m_rect_Card").gameObject.SetActive(true);
        }

        /// <summary>登岛后收起登录卡片；启动画面至少再亮 0.8 秒。</summary>
        public void HideLogin()
        {
            FindChild("m_img_Dim").gameObject.SetActive(false);
            FindChild("m_rect_Card").gameObject.SetActive(false);
            _splashTime = Mathf.Max(_splashTime, 0.8f);
        }

        protected override void OnUpdate()
        {
            if (_splash == null) return;
            float dt = Time.unscaledDeltaTime;
            _splashTime += Mathf.Min(dt, 0.05f);      // 启动第一帧很长，不能让它把启动画面直接跳过
            _splashGroup.alpha = 1f - Mathf.Clamp01((_splashTime - 0.9f) / 0.5f);
            if (_splashTime > 1.4f)
            {
                UnityEngine.Object.Destroy(_splash);
                _splash = null;
            }
        }
    }
}
