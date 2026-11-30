using System;

namespace LobbySync
{
    /// <summary>状态哈希（FNV-1a 64 位）。两端哈希相同就说明逻辑状态逐字节一致。</summary>
    public static class StateHash
    {
        public static ulong Compute(ArraySegment<byte> data)
        {
            ulong hash = 14695981039346656037UL;
            byte[] array = data.Array;
            int end = data.Offset + data.Count;
            for (int i = data.Offset; i < end; i++)
            {
                hash ^= array[i];
                hash *= 1099511628211UL;
            }
            return hash;
        }
    }
}
