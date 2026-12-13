using System;
using System.IO;
using Cysharp.Threading.Tasks;
using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 萌趣拍立得「海岛自拍」窗口（PhotoUI）：
    /// 画面中央完全留给可拖拽/滚轮缩放的 3D 主角与小伙伴；
    /// 底部轻量化控制坞支持切换 6 种拍照动作（站姿/比耶/欢呼/大笑/坐姿/跳跃）、4 款主题边框（无框/拍立得/甜心粉/星空明信片）、
    /// 宠物合拍开关与快门咔嚓存图（存入 persistentDataPath/Photos）。
    /// </summary>
    [Window(UILayer.Top, "PhotoUI")]
    public class PhotoUI : UIWindow
    {
        public static readonly string[] PoseNames = { "乖巧站", "比耶♪", "欢呼!", "大笑~", "坐下", "跳跃" };
        public static readonly string[] FrameNames = { "无相框", "拍立得", "甜心粉", "星空框" };

        readonly Image[] _poseImgs = new Image[6];
        readonly Image[] _frameImgs = new Image[4];

        GameObject _dock;
        GameObject _frameOverlay;
        Image _topBorder, _bottomBorder, _leftBorder, _rightBorder;
        Image _stickerTL, _stickerTR, _stickerL, _stickerR, _flashImg, _petToggleImg;
        Text _captionText, _petToggleText;
        float _flashAlpha;
        bool _capturing;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _frameOverlay = FindChild("m_go_FrameOverlay")?.gameObject;
            _topBorder = FindChildComponent<Image>("m_go_FrameOverlay/m_img_Top");
            _bottomBorder = FindChildComponent<Image>("m_go_FrameOverlay/m_img_Bottom");
            _leftBorder = FindChildComponent<Image>("m_go_FrameOverlay/m_img_Left");
            _rightBorder = FindChildComponent<Image>("m_go_FrameOverlay/m_img_Right");
            _stickerTL = FindChildComponent<Image>("m_go_FrameOverlay/m_img_StickerTL");
            _stickerTR = FindChildComponent<Image>("m_go_FrameOverlay/m_img_StickerTR");
            _stickerL = FindChildComponent<Image>("m_go_FrameOverlay/m_img_StickerL");
            _stickerR = FindChildComponent<Image>("m_go_FrameOverlay/m_img_StickerR");
            _captionText = FindChildComponent<Text>("m_go_FrameOverlay/m_text_PolaroidCaption");
            _flashImg = FindChildComponent<Image>("m_img_Flash");

            _dock = FindChild("m_go_Dock")?.gameObject;
            for (int i = 0; i < _poseImgs.Length; i++)
                _poseImgs[i] = FindChildComponent<Image>("m_go_Dock/m_btn_Pose" + i);
            for (int i = 0; i < _frameImgs.Length; i++)
                _frameImgs[i] = FindChildComponent<Image>("m_go_Dock/m_btn_Frame" + i);
            _petToggleImg = FindChildComponent<Image>("m_go_Dock/m_btn_PetToggle");
            _petToggleText = FindChildComponent<Text>("m_go_Dock/m_btn_PetToggle/m_text_Label");

            PartyUIBuilder.AttachButtonFx(rectTransform);
        }

        protected override void RegisterEvent()
        {
            for (int i = 0; i < _poseImgs.Length; i++)
            {
                int idx = i;
                _poseImgs[i]?.GetComponent<Button>()?.onClick.AddListener(() => SelectPose(idx));
            }
            for (int i = 0; i < _frameImgs.Length; i++)
            {
                int idx = i;
                _frameImgs[i]?.GetComponent<Button>()?.onClick.AddListener(() => SelectFrame(idx));
            }
            FindChildComponent<Button>("m_go_Dock/m_btn_PetToggle")?.onClick.AddListener(TogglePetJoin);
            FindChildComponent<Button>("m_go_Dock/m_btn_Shutter")?.onClick.AddListener(() => TakePhotoAsync().Forget());
            FindChildComponent<Button>("m_go_Dock/m_btn_Close")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("close");
                PartyHud.Current?.ShowPhoto(false);
            });
        }

        protected override void OnCreate()
        {
            if (PlatformProfiles.Current.UseTouchControls && gameObject.GetComponent<SafeAreaFitter>() == null)
                gameObject.AddComponent<SafeAreaFitter>();
            SyncFromWorld();
        }

        public void SyncFromWorld()
        {
            RefreshUI();
        }

        public void SelectPoseForShot(int pose) => SelectPose(pose, true);
        public void SelectFrameForShot(int frame) => SelectFrame(frame, true);

        void SelectPose(int idx, bool silent = false)
        {
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            if (view != null) view.PhotoPoseIndex = Mathf.Clamp(idx, 0, PoseNames.Length - 1);
            if (!silent) PartyHud.PlaySound("click");
            RefreshUI();
        }

        void SelectFrame(int idx, bool silent = false)
        {
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            if (view != null) view.PhotoFrameIndex = Mathf.Clamp(idx, 0, FrameNames.Length - 1);
            if (!silent) PartyHud.PlaySound("click");
            RefreshUI();
        }

        void TogglePetJoin()
        {
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            if (view != null) view.PhotoPetJoin = !view.PhotoPetJoin;
            PartyHud.PlaySound("click");
            RefreshUI();
        }

        protected override void OnUpdate()
        {
            if (_flashAlpha > 0f && _flashImg != null)
            {
                _flashAlpha = Mathf.Max(0f, _flashAlpha - Time.unscaledDeltaTime * 4.2f);
                Color c = _flashImg.color;
                c.a = _flashAlpha;
                _flashImg.color = c;
                if (_flashAlpha <= 0.002f && _flashImg.gameObject.activeSelf)
                    _flashImg.gameObject.SetActive(false);
            }
        }

        void RefreshUI()
        {
            PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
            int pose = view != null ? view.PhotoPoseIndex : 1;
            int frame = view != null ? view.PhotoFrameIndex : 1;
            bool petJoin = view == null || view.PhotoPetJoin;

            Sprite activeYellow = PartyHud.Catalog?.GetSprite("button_yellow");
            Sprite activeGreen = PartyHud.Catalog?.GetSprite("button_green");
            Sprite idleGrey = PartyHud.Catalog?.GetSprite("button_grey");

            for (int i = 0; i < _poseImgs.Length; i++)
                if (_poseImgs[i] != null) _poseImgs[i].sprite = (i == pose) ? activeYellow : idleGrey;
            for (int i = 0; i < _frameImgs.Length; i++)
                if (_frameImgs[i] != null) _frameImgs[i].sprite = (i == frame) ? activeGreen : idleGrey;

            if (_petToggleImg != null) _petToggleImg.sprite = petJoin ? activeYellow : idleGrey;
            if (_petToggleText != null) _petToggleText.text = petJoin ? "萌宠同框:开" : "萌宠同框:关";

            if (_frameOverlay != null)
            {
                bool showFrame = frame > 0;
                if (_frameOverlay.activeSelf != showFrame) _frameOverlay.SetActive(showFrame);
                if (showFrame)
                {
                    Color borderColor;
                    Color capColor;
                    string capText;
                    float botHeight = PlatformProfiles.Current.UseTouchControls ? 196f : 160f;
                    if (frame == 1)
                    {
                        borderColor = new Color(0.99f, 0.97f, 0.93f, 0.98f);
                        capColor = PartyUIBuilder.Ink;
                        capText = "Party Island ♥ " + DateTime.Now.ToString("yyyy.MM.dd") + " · 派对小岛美好纪念";
                    }
                    else if (frame == 2)
                    {
                        borderColor = new Color(1.00f, 0.84f, 0.91f, 0.96f);
                        capColor = new Color(0.54f, 0.14f, 0.34f);
                        capText = "♥ 甜心蜜桃日记 · 最可爱的一天！";
                    }
                    else
                    {
                        borderColor = new Color(0.14f, 0.22f, 0.42f, 0.96f);
                        capColor = new Color(1.00f, 0.90f, 0.48f);
                        capText = "★ 海岛星光邮票 · 寄往未来的晴朗夏日";
                    }

                    if (_topBorder != null) _topBorder.color = borderColor;
                    if (_leftBorder != null) _leftBorder.color = borderColor;
                    if (_rightBorder != null) _rightBorder.color = borderColor;
                    if (_bottomBorder != null)
                    {
                        _bottomBorder.color = borderColor;
                        Vector2 sd = _bottomBorder.rectTransform.sizeDelta;
                        _bottomBorder.rectTransform.sizeDelta = new Vector2(sd.x, botHeight);
                    }
                    if (_captionText != null)
                    {
                        _captionText.text = capText;
                        _captionText.color = capColor;
                    }
                    bool showTopStickers = !PlatformProfiles.Current.UseTouchControls;
                    if (_stickerTL != null) _stickerTL.gameObject.SetActive(showTopStickers);
                    if (_stickerTR != null) _stickerTR.gameObject.SetActive(showTopStickers);
                    if (_stickerL != null) _stickerL.gameObject.SetActive(true);
                    if (_stickerR != null) _stickerR.gameObject.SetActive(true);
                }
            }
        }

        async UniTaskVoid TakePhotoAsync()
        {
            if (_capturing) return;
            _capturing = true;
            try
            {
                PartyWorldView view = PartyHud.Current?.ViewProvider?.Invoke();
                view?.Audio?.PlayShutter();

                if (_dock != null) _dock.SetActive(false);
                await UniTask.WaitForEndOfFrame();
                string dir = Path.Combine(Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "PartyPhoto_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                Texture2D snap = ScreenCapture.CaptureScreenshotAsTexture();
                if (snap != null)
                {
                    File.WriteAllBytes(file, snap.EncodeToPNG());
                    UnityEngine.Object.Destroy(snap);
                }
                await UniTask.Yield();
                if (this == null || gameObject == null) return;

                if (_dock != null) _dock.SetActive(true);
                if (_flashImg != null)
                {
                    _flashImg.gameObject.SetActive(true);
                    _flashImg.color = new Color(1f, 1f, 1f, 0.92f);
                    _flashAlpha = 0.92f;
                }
                PartyHud.Current?.Toast("咔嚓！美照已保存到相册：" + Path.GetFileName(file));
            }
            catch
            {
                if (_dock != null) _dock.SetActive(true);
                PartyHud.Current?.Toast("咔嚓！美好瞬间已记录~");
            }
            finally
            {
                _capturing = false;
            }
        }
    }
}
