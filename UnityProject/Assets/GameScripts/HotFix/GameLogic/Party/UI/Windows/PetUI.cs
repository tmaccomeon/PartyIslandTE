using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 萌宠小屋领养与互动界面：
    /// 左侧全屏 3D 预览主角与萌宠（支持拖拽旋转、摸摸头、喂零食、转圈圈互动），
    /// 右侧大按钮挑选萌宠、起可爱昵称、选配项圈与泳圈颜色，确认后同步全房间。
    /// </summary>
    [Window(UILayer.Top, "PetUI")]
    public class PetUI : UIWindow
    {
        readonly Image[] _petButtons = new Image[PartyPet.KindCount];
        readonly Image[] _collarRings = new Image[PartyPet.ColorCount];
        InputField _nameInput;
        int _selectedKind = 1;
        int _selectedColor;

        public bool IsTyping => _nameInput != null && _nameInput.isFocused;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            for (int i = 0; i < PartyPet.KindCount; i++)
                _petButtons[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Pet" + i);
            _nameInput = FindChildComponent<InputField>("m_rect_Card/m_input_PetName");
            for (int i = 0; i < PartyPet.ColorCount; i++)
                _collarRings[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Collar" + i);

            Transform drag = FindChild("m_go_PreviewDrag");
            if (drag != null)
            {
                var dragger = drag.GetComponent<WardrobeDragArea>() ?? drag.gameObject.AddComponent<WardrobeDragArea>();
                dragger.OnRotated = dx => PartyHud.Current?.RotatePet(-dx * 0.45f);
            }
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void RegisterEvent()
        {
            for (int i = 0; i < PartyPet.KindCount; i++)
            {
                int kind = i;
                _petButtons[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    SelectPetKind(kind);
                });
            }
            for (int i = 0; i < PartyPet.ColorCount; i++)
            {
                int color = i;
                _collarRings[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    _selectedColor = color;
                    ApplyPreview();
                    RefreshView();
                });
            }
            FindChildComponent<Button>("m_rect_Card/m_btn_RandomName")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                if (_nameInput != null)
                    _nameInput.text = PartyPet.CuteRandomNames[Random.Range(0, PartyPet.CuteRandomNames.Length)];
            });
            FindChildComponent<Button>("m_btn_TurnLeft")?.onClick.AddListener(() => { PartyHud.PlaySound("click"); PartyHud.Current?.RotatePet(-40f); });
            FindChildComponent<Button>("m_btn_TurnRight")?.onClick.AddListener(() => { PartyHud.PlaySound("click"); PartyHud.Current?.RotatePet(40f); });
            FindChildComponent<Button>("m_btn_ActPet")?.onClick.AddListener(() => TriggerStudioAction(PartyPet.ActionPet));
            FindChildComponent<Button>("m_btn_ActFeed")?.onClick.AddListener(() => TriggerStudioAction(PartyPet.ActionFeed));
            FindChildComponent<Button>("m_btn_ActSpin")?.onClick.AddListener(() => TriggerStudioAction(PartyPet.ActionSpin));

            FindChildComponent<Button>("m_rect_Card/m_btn_Close")?.onClick.AddListener(CancelAndClose);
            FindChildComponent<Button>("m_rect_Card/m_btn_Cancel")?.onClick.AddListener(CancelAndClose);
            FindChildComponent<Button>("m_rect_Card/m_btn_Save")?.onClick.AddListener(SaveAndClose);
        }

        protected override void OnCreate()
        {
            if (PlatformProfiles.Current.UseTouchControls && gameObject.GetComponent<SafeAreaFitter>() == null)
                gameObject.AddComponent<SafeAreaFitter>();
            SyncFromCurrentPlayer();
        }

        public void SyncFromCurrentPlayer()
        {
            PartyPetInfo current = PartyHud.Current != null ? PartyHud.Current.GetCurrentPet() : default;
            _selectedKind = PartyPet.ClampKind(current.Kind);
            _selectedColor = PartyPet.ClampColor(current.Color);
            if (_nameInput != null)
                _nameInput.text = _selectedKind > 0 ? PartyPet.SanitizeName(current.Name, _selectedKind) : "";
            RefreshView();
        }

        void SelectPetKind(int kind)
        {
            int next = PartyPet.ClampKind(kind);
            if (_nameInput != null && next > 0)
            {
                string trimmed = _nameInput.text.Trim();
                bool isDefaultOld = trimmed.Length == 0 || (_selectedKind > 0 && trimmed == PartyPet.DefaultNicknames[_selectedKind]);
                if (isDefaultOld) _nameInput.text = PartyPet.DefaultNicknames[next];
            }
            _selectedKind = next;
            ApplyPreview();
            RefreshView();
        }

        void TriggerStudioAction(int actionKind)
        {
            if (_selectedKind == 0)
            {
                PartyHud.Current?.Toast("先在右边挑一只萌宠小伙伴出来陪你吧！");
                return;
            }
            PartyHud.Current?.TriggerPetAction(actionKind);
        }

        void ApplyPreview()
        {
            PartyHud.Current?.SetPetPreview(_selectedKind, _selectedColor);
        }

        void RefreshView()
        {
            Sprite activeBtn = PartyHud.Catalog?.GetSprite("button_green");
            Sprite inactiveBtn = PartyHud.Catalog?.GetSprite("button_grey");
            for (int i = 0; i < _petButtons.Length; i++)
                if (_petButtons[i] != null) _petButtons[i].sprite = i == _selectedKind ? activeBtn : inactiveBtn;
            for (int i = 0; i < _collarRings.Length; i++)
                if (_collarRings[i] != null) _collarRings[i].color = i == _selectedColor ? PartyUIBuilder.Ink : new Color(0.84f, 0.89f, 0.96f);
        }

        void CancelAndClose()
        {
            PartyHud.PlaySound("close");
            PartyHud.Current?.SetPetPreview(null, null);
            PartyHud.Current?.ShowPet(false);
        }

        void SaveAndClose()
        {
            PartyHud.PlaySound("coin");
            string rawName = _nameInput != null ? _nameInput.text : "";
            string cleanName = PartyPet.SanitizeName(rawName, _selectedKind);
            PartyHud.Current?.SavePet(_selectedKind, _selectedColor, cleanName);
            PartyHud.Current?.ShowPet(false);
            if (_selectedKind == 0)
                PartyHud.Current?.Toast("小伙伴已经回萌宠小屋休息啦~");
            else
                PartyHud.Current?.Toast("萌宠「" + cleanName + "」闪亮登场！已同步给大家看");
        }
    }
}
