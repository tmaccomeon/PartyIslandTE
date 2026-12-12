using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 纯表现层头部自然注视（Head Look-At）：在 Animator 求值完毕后的 LateUpdate 中，
    /// 温和叠加最多 ±32° 水平偏转与 ±16° 俯仰，让角色在靠近交互点、小伙伴打招呼或拍照时自然看向目标。
    /// </summary>
    public sealed class PartyHeadLookAt : MonoBehaviour
    {
        Animator _animator;
        Transform _headBone;
        Transform _forwardRef;
        Vector3 _targetWorld;
        bool _active;
        float _weight;
        Vector3 _smoothedDir;
        bool _hasDir;

        public void Init(Animator animator, Transform forwardRef)
        {
            _animator = animator;
            _forwardRef = forwardRef;
            if (_animator != null && _headBone == null)
            {
                _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
                if (_headBone == null)
                    _headBone = FindChildNamed(_animator.transform, "bip_head") ?? FindChildNamed(_animator.transform, "Head");
            }
        }

        public void SetTarget(Vector3 worldPos, bool active)
        {
            _targetWorld = worldPos;
            _active = active;
        }

        static Transform FindChildNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindChildNamed(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        void LateUpdate()
        {
            if (_headBone == null) return;
            float dt = Time.deltaTime;
            Vector3 refFwd = _forwardRef != null ? _forwardRef.forward : transform.forward;
            refFwd.y = 0f;
            if (refFwd.sqrMagnitude < 1e-4f) refFwd = Vector3.forward;
            refFwd.Normalize();

            bool validTarget = _active;
            Vector3 wantedDir = refFwd;
            if (validTarget)
            {
                Vector3 raw = _targetWorld - _headBone.position;
                float dist2 = raw.sqrMagnitude;
                if (dist2 < 0.04f || dist2 > 36f)
                {
                    validTarget = false;
                }
                else
                {
                    Vector3 flat = new Vector3(raw.x, 0f, raw.z);
                    if (flat.sqrMagnitude < 1e-4f)
                    {
                        validTarget = false;
                    }
                    else
                    {
                        float yaw = Vector3.SignedAngle(refFwd, flat.normalized, Vector3.up);
                        if (Mathf.Abs(yaw) > 88f)
                        {
                            validTarget = false;
                        }
                        else
                        {
                            float clampedYaw = Mathf.Clamp(yaw, -32f, 32f);
                            Vector3 horiz = Quaternion.AngleAxis(clampedYaw, Vector3.up) * refFwd;
                            float pitchDeg = Mathf.Atan2(raw.y, flat.magnitude) * Mathf.Rad2Deg;
                            float clampedPitch = Mathf.Clamp(pitchDeg, -16f, 16f);
                            Vector3 right = Vector3.Cross(Vector3.up, horiz).normalized;
                            wantedDir = (Quaternion.AngleAxis(-clampedPitch, right) * horiz).normalized;
                        }
                    }
                }
            }

            if (!_hasDir)
            {
                _smoothedDir = wantedDir;
                _hasDir = true;
            }
            else
            {
                _smoothedDir = Vector3.Slerp(_smoothedDir, wantedDir, 1f - Mathf.Exp(-10f * dt)).normalized;
            }

            _weight = Mathf.MoveTowards(_weight, validTarget ? 1f : 0f, dt * 4.5f);
            if (_weight <= 0.002f) return;

            Quaternion fullDelta = Quaternion.FromToRotation(refFwd, _smoothedDir);
            Quaternion applied = Quaternion.Slerp(Quaternion.identity, fullDelta, _weight);
            _headBone.rotation = applied * _headBone.rotation;
        }
    }
}
