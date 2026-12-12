using UnityEngine;
using UnityEngine.EventSystems;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 特色互动 2：萌趣拍立得「海岛自拍模式」（纯表现层，进入时锁定主角原地摆拍、萌宠站到身旁合拍、镜头围绕主体自由推拉旋转）。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        public bool PhotoCameraActive { get; private set; }
        public int PhotoPoseIndex { get; set; } = 1;
        public bool PhotoPetJoin { get; set; } = true;
        public int PhotoFrameIndex { get; set; } = 1;

        float photoYaw = 180f;
        float photoPitch = 7f;
        float photoDistance = 3.45f;
        float photoFocusHeight = 0.78f;
        float photoPinchDist = -1f;

        public void BeginPhotoMode()
        {
            PhotoCameraActive = true;
            PhotoPoseIndex = 1; // 默认比耶甜笑
            PhotoPetJoin = true;
            photoPitch = 7f;
            photoDistance = 3.45f;
            photoFocusHeight = 0.78f;
            if (actors.TryGetValue(client.PlayerId, out Actor mine))
                photoYaw = mine.Facing.eulerAngles.y + 180f;
            else
                photoYaw = 180f;
            photoPinchDist = -1f;
        }

        public void EndPhotoMode()
        {
            PhotoCameraActive = false;
            PhotoPoseIndex = 0;
            photoPinchDist = -1f;
        }

        public void OrbitPhotoCamera(float deltaYaw, float deltaPitch)
        {
            photoYaw += deltaYaw;
            photoPitch = Mathf.Clamp(photoPitch + deltaPitch, -10f, 38f);
        }

        public void ZoomPhotoCamera(float deltaDist)
        {
            photoDistance = Mathf.Clamp(photoDistance + deltaDist, 2.0f, 6.2f);
        }

        public void FrameShotForTest(int pose, int frame, float yawOffset = 0f, float distance = 3.15f)
        {
            PhotoPoseIndex = Mathf.Clamp(pose, 0, 5);
            PhotoFrameIndex = Mathf.Clamp(frame, 0, 3);
            if (actors.TryGetValue(client.PlayerId, out Actor mine))
                photoYaw = mine.Facing.eulerAngles.y + 180f + yawOffset;
            photoPitch = 7f;
            photoDistance = Mathf.Clamp(distance, 2.0f, 6.2f);
        }

        void UpdatePhotoCamera(float deltaTime)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!CameraInputBlocked)
            {
                if (Input.touchCount > 0)
                {
                    Touch t0 = default, t1 = default;
                    int touchHits = 0;
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        Touch t = Input.GetTouch(i);
                        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId);
                        if (overUi || t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                        if (touchHits == 0) t0 = t;
                        else if (touchHits == 1) t1 = t;
                        touchHits++;
                    }
                    float dpi = Screen.dpi > 1f ? Screen.dpi : (Application.isMobilePlatform ? 160f : 96f);
                    float pxToCm = 2.54f / dpi;
                    if (touchHits >= 2)
                    {
                        float dist = (t0.position - t1.position).magnitude;
                        if (photoPinchDist >= 0f)
                            photoDistance = Mathf.Clamp(photoDistance - (dist - photoPinchDist) * pxToCm * 1.4f, 2.0f, 6.2f);
                        photoPinchDist = dist;
                    }
                    else
                    {
                        photoPinchDist = -1f;
                        if (touchHits == 1 && t0.phase == TouchPhase.Moved)
                        {
                            photoYaw += t0.deltaPosition.x * pxToCm * 28f;
                            photoPitch = Mathf.Clamp(photoPitch - t0.deltaPosition.y * pxToCm * 20f, -10f, 38f);
                        }
                    }
                }
                else
                {
                    photoPinchDist = -1f;
                    bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                    if (!pointerOverUi)
                    {
                        if (Input.GetMouseButton(0) || Input.GetMouseButton(1))
                        {
                            photoYaw += Input.GetAxis("Mouse X") * 4.2f;
                            photoPitch = Mathf.Clamp(photoPitch - Input.GetAxis("Mouse Y") * 3.0f, -10f, 38f);
                        }
                        float scroll = Input.GetAxis("Mouse ScrollWheel");
                        if (Mathf.Abs(scroll) > 0.001f)
                            photoDistance = Mathf.Clamp(photoDistance - scroll * 2.6f, 2.0f, 6.2f);
                    }
                }
            }
            else
            {
                photoPinchDist = -1f;
            }
#endif
            if (!actors.TryGetValue(client.PlayerId, out Actor mine) || mine.Root == null || Camera == null) return;
            Vector3 basePos = mine.Root.position;
            Quaternion rot = Quaternion.Euler(photoPitch, photoYaw, 0f);
            Vector3 right = rot * Vector3.right;
            Vector3 camDir = rot * Vector3.forward;

            // 当带宠物合拍时略向右偏移焦距，确保人和宠物都在画面黄金居中区
            Vector3 focus = basePos + Vector3.up * photoFocusHeight + (PhotoPetJoin ? right * 0.22f : Vector3.zero);
            Vector3 desiredCamPos = focus - camDir * photoDistance;
            float ground = GroundHeightBelow(desiredCamPos, false);
            float floorMin = (ground > -20f ? ground : -3.1f) + 0.45f;
            if (desiredCamPos.y < floorMin) desiredCamPos.y = floorMin;

            float blend = 1f - Mathf.Exp(-12f * deltaTime);
            Camera.transform.position = Vector3.Lerp(Camera.transform.position, desiredCamPos, blend);
            Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(focus - Camera.transform.position), blend);
        }

        static string PhotoPoseClipName(int poseIndex)
        {
            switch (poseIndex)
            {
                case 1: return "Peace";
                case 2: return "Cheer_loop";
                case 3: return "Laugh_loop";
                case 4: return "GroundSitIdleLoop";
                case 5: return "JumpLoop";
                default: return "IdleLoop";
            }
        }
    }
}
