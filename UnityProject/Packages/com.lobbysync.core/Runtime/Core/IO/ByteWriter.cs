using System;
using System.Text;

namespace LobbySync
{
    /// <summary>小端字节写入器。快照、帧数据、网络消息都用它，字节布局各平台一致。</summary>
    public sealed class ByteWriter
    {
        byte[] buffer;
        int position;

        public ByteWriter(int capacity = 256) { buffer = new byte[capacity]; }

        public int Length => position;
        public void Reset() { position = 0; }

        void Ensure(int extra)
        {
            if (position + extra <= buffer.Length) return;
            int size = Math.Max(buffer.Length * 2, position + extra);
            Array.Resize(ref buffer, size);
        }

        public void WriteByte(byte v) { Ensure(1); buffer[position++] = v; }
        public void WriteBool(bool v) => WriteByte(v ? (byte)1 : (byte)0);
        public void WriteSByte(sbyte v) => WriteByte((byte)v);

        public void WriteUShort(ushort v)
        {
            Ensure(2);
            buffer[position++] = (byte)v;
            buffer[position++] = (byte)(v >> 8);
        }

        public void WriteInt(int v) => WriteUInt((uint)v);

        public void WriteUInt(uint v)
        {
            Ensure(4);
            buffer[position++] = (byte)v;
            buffer[position++] = (byte)(v >> 8);
            buffer[position++] = (byte)(v >> 16);
            buffer[position++] = (byte)(v >> 24);
        }

        public void WriteLong(long v) => WriteULong((ulong)v);

        public void WriteULong(ulong v)
        {
            Ensure(8);
            for (int i = 0; i < 8; i++) buffer[position++] = (byte)(v >> (8 * i));
        }

        public void WriteFix(Fix64 v) => WriteLong(v.Raw);

        public void WriteVec3(FixVec3 v) { WriteFix(v.X); WriteFix(v.Y); WriteFix(v.Z); }

        public void WriteBytes(byte[] data) => WriteBytes(data, 0, data == null ? 0 : data.Length);

        public void WriteBytes(byte[] data, int offset, int count)
        {
            WriteInt(count);
            WriteRaw(data, offset, count);
        }

        public void WriteRaw(byte[] data, int offset, int count)
        {
            if (count <= 0) return;
            Ensure(count);
            Buffer.BlockCopy(data, offset, buffer, position, count);
            position += count;
        }

        public void WriteString(string s) => WriteBytes(Encoding.UTF8.GetBytes(s ?? string.Empty));

        public byte[] ToArray()
        {
            var result = new byte[position];
            Buffer.BlockCopy(buffer, 0, result, 0, position);
            return result;
        }

        public ArraySegment<byte> ToSegment() => new ArraySegment<byte>(buffer, 0, position);
    }
}
