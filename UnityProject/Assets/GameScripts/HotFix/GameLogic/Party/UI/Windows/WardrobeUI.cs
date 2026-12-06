using System;
using GameLogic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    public sealed class WardrobeDragArea : MonoBehaviour, IDragHandler
    {
        public Action<float> OnRotated;
        public void OnDrag(PointerEventData eventData) => OnRotated?.Invoke(eventData.delta.x);
    }

    /// <summary>
    /// 局内 Avatar 实时换装窗口：
    /// 左侧全屏 3D 实时试穿舞台，右侧多分类（套装、帽子、眼镜、背包、围巾/发色、配色/肤色）面板，
    /// 任意点击立即生效到 3D 角色上；点击保存后持久化到本地设置并经业务服 RPC 广播给房间内其他玩家。
    /// </summary>
    [Window(UILayer.Top, "WardrobeUI")]
    public class WardrobeUI : UIWindow
    {
        static readonly Color[] HairSwatches =
        {
            new Color(0.86f, 0.89f, 0.94f),
            new Color(0.45f, 0.26f, 0.14f), new Color(0.92f, 0.74f, 0.24f), new Color(0.18f, 0.44f, 0.88f),
            new Color(0.95f, 0.46f, 0.72f), new Color(0.84f, 0.20f, 0.24f), new Color(0.24f, 0.78f, 0.68f),
            new Color(0.56f, 0.34f, 0.88f)
        };

        readonly Image[] _tabs = new Image[6];
        readonly Image[] _items = new Image[12];
        readonly Text[] _itemLabels = new Text[12];
        readonly Image[] _subRings = new Image[8];
        readonly Image[] _subFills = new Image[8];
        GameObject _subSection;
        Text _subLabel;

        int _activeTab;
        int _baselinePacked;
        PartyAppearance _working;
        byte _previewEmoteNext = 1;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            for (int i = 0; i < 6; i++)
                _tabs[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Tab" + i);
            for (int i = 0; i < 12; i++)
            {
                _items[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Item" + i);
                _itemLabels[i] = FindChildComponent<Text>("m_rect_Card/m_btn_Item" + i + "/m_text_Label");
            }
            _subSection = FindChild("m_rect_Card/m_go_SubSection")?.gameObject;
            _subLabel = FindChildComponent<Text>("m_rect_Card/m_go_SubSection/m_text_SubLabel");
            for (int i = 0; i < 8; i++)
            {
                _subRings[i] = FindChildComponent<Image>("m_rect_Card/m_go_SubSection/m_btn_SubColor" + i);
                _subFills[i] = FindChildComponent<Image>("m_rect_Card/m_go_SubSection/m_btn_SubColor" + i + "/m_img_Fill");
            }
            Transform drag = FindChild("m_go_PreviewDrag");
            if (drag != null)
            {
                var dragger = drag.GetComponent<WardrobeDragArea>() ?? drag.gameObject.AddComponent<WardrobeDragArea>();
                dragger.OnRotated = dx => PartyHud.Current?.RotateWardrobe(-dx * 0.45f);
            }
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void RegisterEvent()
        {
            for (int i = 0; i < 6; i++)
            {
                int tab = i;
                _tabs[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    SelectTab(tab);
                });
            }
            for (int i = 0; i < 12; i++)
            {
                int slot = i;
                _items[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    ClickItem(slot);
                });
            }
            for (int i = 0; i < 8; i++)
            {
                int sw = i;
                _subRings[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    ClickSubColor(sw);
                });
            }

            FindChildComponent<Button>("m_btn_TurnLeft")?.onClick.AddListener(() => { PartyHud.PlaySound("click"); PartyHud.Current?.RotateWardrobe(-40f); });
            FindChildComponent<Button>("m_btn_TurnRight")?.onClick.AddListener(() => { PartyHud.PlaySound("click"); PartyHud.Current?.RotateWardrobe(40f); });
            FindChildComponent<Button>("m_btn_PreviewEmote")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                PartyHud.Current?.SubmitEmote(_previewEmoteNext);
                _previewEmoteNext = (byte)(_previewEmoteNext % 4 + 1);
            });

            FindChildComponent<Button>("m_rect_Card/m_btn_Close")?.onClick.AddListener(CancelAndClose);
            FindChildComponent<Button>("m_rect_Card/m_btn_Cancel")?.onClick.AddListener(CancelAndClose);
            FindChildComponent<Button>("m_rect_Card/m_btn_Random")?.onClick.AddListener(RandomizeOutfit);
            FindChildComponent<Button>("m_rect_Card/m_btn_Reset")?.onClick.AddListener(ResetDefault);
            FindChildComponent<Button>("m_rect_Card/m_btn_Save")?.onClick.AddListener(SaveAndClose);
        }

        protected override void OnCreate()
        {
            SyncFromCurrentPlayer();
            SelectTab(0);
        }

        public void SyncFromCurrentPlayer()
        {
            _baselinePacked = PartyHud.Current != null ? PartyHud.Current.GetCurrentAppearance() : 0;
            _working = PartyLook.Unpack(_baselinePacked);
            RefreshView();
        }

        public void SelectTab(int tab)
        {
            _activeTab = Mathf.Clamp(tab, 0, 5);
            RefreshView();
        }

        void ClickItem(int index)
        {
            switch (_activeTab)
            {
                case 0: _working.Outfit = PartyLook.Clamp(index); break;
                case 1: _working.Hat = index; _working.HasCustom = true; break;
                case 2: _working.Glasses = index; _working.HasCustom = true; break;
                case 3: _working.Back = index; _working.HasCustom = true; break;
                case 4: _working.Scarf = index; _working.HasCustom = true; break;
                case 5: _working.SkinTone = index; _working.HasCustom = true; break;
            }
            ApplyPreview();
            RefreshView();
        }

        void ClickSubColor(int index)
        {
            if (_activeTab == 4)
            {
                _working.HairDye = index;
                _working.HasCustom = true;
            }
            else if (_activeTab == 5)
            {
                _working.Color = Mathf.Clamp(index, 0, 7);
            }
            ApplyPreview();
            RefreshView();
        }

        void RandomizeOutfit()
        {
            PartyHud.PlaySound("click");
            _working = new PartyAppearance
            {
                Outfit = UnityEngine.Random.Range(0, PartyLook.Count),
                Color = UnityEngine.Random.Range(0, 8),
                HasCustom = true,
                Hat = UnityEngine.Random.Range(1, PartyLook.HatChoices.Length),
                Glasses = UnityEngine.Random.Range(1, PartyLook.GlassesChoices.Length),
                Back = UnityEngine.Random.Range(1, PartyLook.BackChoices.Length),
                Scarf = UnityEngine.Random.Range(1, PartyLook.ScarfChoices.Length),
                HairDye = UnityEngine.Random.Range(0, PartyLook.HairDyeNames.Length),
                SkinTone = UnityEngine.Random.Range(0, PartyLook.SkinToneNames.Length)
            };
            ApplyPreview();
            RefreshView();
        }

        void ResetDefault()
        {
            PartyHud.PlaySound("click");
            _working = new PartyAppearance
            {
                Outfit = PartyLook.GetOutfit(_baselinePacked),
                Color = PartyLook.GetColor(_baselinePacked),
                HasCustom = false
            };
            ApplyPreview();
            RefreshView();
        }

        void CancelAndClose()
        {
            PartyHud.PlaySound("close");
            PartyHud.Current?.SetWardrobePreview(null);
            PartyHud.Current?.ShowWardrobe(false);
        }

        void SaveAndClose()
        {
            PartyHud.PlaySound("coin");
            int packed = PartyLook.Pack(in _working);
            PartyHud.Current?.SaveWardrobeAppearance(packed);
            PartyHud.Current?.ShowWardrobe(false);
            PartyHud.Current?.Toast("Avatar 新装扮已保存并同步");
        }

        void ApplyPreview()
        {
            PartyHud.Current?.SetWardrobePreview(PartyLook.Pack(in _working));
        }

        void RefreshView()
        {
            Sprite activeBtn = PartyHud.Catalog?.GetSprite("button_green");
            Sprite inactiveBtn = PartyHud.Catalog?.GetSprite("button_grey");
            Sprite tabBtn = PartyHud.Catalog?.GetSprite("button");

            for (int i = 0; i < _tabs.Length; i++)
                if (_tabs[i] != null) _tabs[i].sprite = i == _activeTab ? (tabBtn ?? activeBtn) : inactiveBtn;

            string[] options;
            int selected = 0;
            switch (_activeTab)
            {
                case 0: options = PartyLook.Names; selected = _working.Outfit; break;
                case 1: options = PartyLook.HatChoices; selected = _working.Hat; break;
                case 2: options = PartyLook.GlassesChoices; selected = _working.Glasses; break;
                case 3: options = PartyLook.BackChoices; selected = _working.Back; break;
                case 4: options = PartyLook.ScarfChoices; selected = _working.Scarf; break;
                default: options = PartyLook.SkinToneNames; selected = _working.SkinTone; break;
            }

            for (int i = 0; i < _items.Length; i++)
            {
                bool visible = i < options.Length;
                if (_items[i] != null)
                {
                    if (_items[i].gameObject.activeSelf != visible) _items[i].gameObject.SetActive(visible);
                    if (visible)
                    {
                        _items[i].sprite = i == selected ? activeBtn : inactiveBtn;
                        if (_itemLabels[i] != null) _itemLabels[i].text = options[i];
                    }
                }
            }

            bool showSub = _activeTab == 4 || _activeTab == 5;
            if (_subSection != null && _subSection.activeSelf != showSub) _subSection.SetActive(showSub);
            if (showSub)
            {
                bool hairTab = _activeTab == 4;
                if (_subLabel != null) _subLabel.text = hairTab ? "发色染色（左一为恢复套装默认）" : "角色主题色 & 脚下团队光环";
                int chosenSub = hairTab ? _working.HairDye : _working.Color;
                for (int i = 0; i < _subRings.Length; i++)
                {
                    if (_subRings[i] != null) _subRings[i].color = i == chosenSub ? PartyUIBuilder.Ink : new Color(0.84f, 0.89f, 0.96f);
                    if (_subFills[i] != null) _subFills[i].color = hairTab ? HairSwatches[i % HairSwatches.Length] : PartyWorldView.PlayerColors[i % PartyWorldView.PlayerColors.Length];
                }
            }
        }
    }
}
