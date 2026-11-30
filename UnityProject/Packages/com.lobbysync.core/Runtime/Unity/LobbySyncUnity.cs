using UnityEngine;

namespace LobbySync.Unity
{
    /// <summary>逻辑层（定点数）到表现层（浮点数）的转换。只能单向使用：表现层读逻辑层，绝不反过来。</summary>
    public static class FixUnity
    {
        public static Vector3 ToVector3(this FixVec3 v) => new Vector3(v.X.ToFloat(), v.Y.ToFloat(), v.Z.ToFloat());
    }

    /// <summary>
    /// 表现层插值：逻辑帧率（例如 30）低于渲染帧率时，在“上一逻辑帧”和“这一逻辑帧”的位置之间平滑过渡。
    /// 每应用一个逻辑帧调用 Push，渲染时用 FrameSyncClient.InterpolationAlpha 调用 Sample。
    /// </summary>
    public struct InterpolatedVector3
    {
        public Vector3 Previous;
        public Vector3 Current;

        public void Reset(Vector3 value)
        {
            Previous = value;
            Current = value;
        }

        public void Push(Vector3 value)
        {
            Previous = Current;
            Current = value;
        }

        public Vector3 Sample(float alpha) => Vector3.LerpUnclamped(Previous, Current, Mathf.Clamp01(alpha));
    }

    /// <summary>把框架日志接到 Unity 控制台。</summary>
    public static class LobbySyncUnityLog
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            SyncLog.Info = Debug.Log;
            SyncLog.Warn = Debug.LogWarning;
        }
    }
}
