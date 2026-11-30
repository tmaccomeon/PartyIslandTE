using System;
using System.Collections.Generic;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 设置窗口：音量、镜头、画质、分辨率、按键说明。改的值都进 PartySettings（PlayerPrefs + GameModule.Audio）。
    /// </summary>
    [Window(UILayer.Top, "SettingsUI")]
    public class SettingsUI : UIWindow
    {
        readonly List<Action> _refreshers = new List<Action>();

        void BindSlider(string name, float min, float max, Func<float> get, Action<float> set)
        {
            Slider slider = FindChildComponent<Slider>("m_rect_Card/" + name);
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = get();
            slider.onValueChanged.AddListener(value =>
            {
                set(value);
                PartySettings.Save();
            });
            _refreshers.Add(() => slider.SetValueWithoutNotify(get()));
        }

        void BindToggle(string name, Func<bool> get, Action<bool> set)
        {
            Button button = FindChildComponent<Button>("m_rect_Card/" + name);
            Text label = button.transform.Find("m_text_Label").GetComponent<Text>();
            Image image = (Image)button.targetGraphic;
            void Refresh()
            {
                image.sprite = PartyHud.Catalog.GetSprite(get() ? "button_green" : "button_grey");
                label.text = get() ? "开" : "关";
            }
            button.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                set(!get());
                PartySettings.Save();
                Refresh();
            });
            Refresh();
            _refreshers.Add(Refresh);
        }

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_rect_Card/m_btn_Close").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("close");
                PartyHud.Current?.ShowSettings(false);
            });

            BindSlider("m_slider_Music", 0f, 1f, () => PartySettings.MusicVolume, v => PartySettings.MusicVolume = v);
            BindSlider("m_slider_Sfx", 0f, 1f, () => PartySettings.SfxVolume, v => PartySettings.SfxVolume = v);
            BindSlider("m_slider_Sensitivity", 0.3f, 2.5f, () => PartySettings.CameraSensitivity, v => PartySettings.CameraSensitivity = v);
            BindToggle("m_toggle_Invert", () => PartySettings.InvertY, v => PartySettings.InvertY = v);
            BindToggle("m_toggle_Shake", () => PartySettings.Shake, v => PartySettings.Shake = v);
            BindToggle("m_toggle_Mute", () => PartySettings.MuteOnFocusLoss, v => PartySettings.MuteOnFocusLoss = v);
            BindToggle("m_toggle_Fullscreen", () => PartySettings.Fullscreen, v =>
            {
                PartySettings.Fullscreen = v;
                PartySettings.ApplyDisplay();
            });

            var qualityImages = new Image[3];
            void RefreshQuality()
            {
                for (int i = 0; i < 3; i++) qualityImages[i].sprite = PartyHud.Catalog.GetSprite(i == PartySettings.Quality ? "button" : "button_grey");
            }
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                Button button = FindChildComponent<Button>("m_rect_Card/m_btn_Quality" + i);
                button.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    PartySettings.Quality = index;
                    PartySettings.ApplyQuality();
                    PartySettings.Save();
                    RefreshQuality();
                });
                qualityImages[i] = (Image)button.targetGraphic;
            }
            RefreshQuality();
            _refreshers.Add(RefreshQuality);

            Text resolutionLabel = FindChildComponent<Text>("m_rect_Card/m_btn_Resolution/m_text_Label");
            void RefreshResolution() => resolutionLabel.text = PartySettings.Resolutions[PartySettings.ResolutionIndex, 0] + " × " + PartySettings.Resolutions[PartySettings.ResolutionIndex, 1];
            resolutionLabel.rectTransform.offsetMin = new Vector2(6f, 12f);
            resolutionLabel.rectTransform.offsetMax = new Vector2(-6f, -4f);
            FindChildComponent<Button>("m_rect_Card/m_btn_Resolution").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                PartySettings.ResolutionIndex = (PartySettings.ResolutionIndex + 1) % PartySettings.Resolutions.GetLength(0);
                PartySettings.Fullscreen = false;
                PartySettings.ApplyDisplay();
                PartySettings.Save();
                for (int i = 0; i < _refreshers.Count; i++) _refreshers[i]();
            });
            RefreshResolution();
            _refreshers.Add(RefreshResolution);
        }

        protected override void OnRefresh()
        {
            for (int i = 0; i < _refreshers.Count; i++) _refreshers[i]();
        }
    }
}
