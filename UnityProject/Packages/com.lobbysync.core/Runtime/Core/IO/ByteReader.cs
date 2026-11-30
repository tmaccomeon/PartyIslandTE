using System;
using System.IO;
using System.Text;

namespace LobbySync
{
    /// <summary>小端字节读取器，越界时抛 EndOfStreamException（网络层据此丢弃坏包）。</summary>
    public sealed class ByteReader
    {
        byte[] buffer;
        int position;
        int end;

        public ByteReader() { buffer = Array.Empty<byte>(); }
        public ByteReader(byte[] data) { Reset(data, 0, data.Length); }
        public ByteReader(ArraySegment<byte> data) { Reset(data); }

        public void Reset(ArraySegment<byte> data) => Reset(data.Array, data.Offset, data.Count);

        public void Reset(byte[] data, int offset, int count)
        {
            buffer = data;
            position = offset;
            end = offset + count;
        }

        public int Remaining => end - position;

        void Need(int count)
        {
            if (count < 0 || position + count > end) throw new EndOfStreamException("ByteReader: 数据不完整");
        }

        public byte ReadByte() { Need(1); return buffer[position++]; }
        public bool ReadBool() => ReadByte() != 0;
        public sbyte ReadSByte() => (sbyte)ReadByte();

        public ushort ReadUShort()
        {
            Need(2);
            ushort v = (ushort)(buffer[position] | (buffer[position + 1] << 8));
            position += 2;
            return v;
        }

        public int ReadInt() => (int)ReadUInt();

        public uint ReadUInt()
        {
            Need(4);
            uint v = (uint)(buffer[position] | (buffer[position + 1] << 8) | (buffer[position + 2] << 16) | (buffer[position + 3] << 24));
            position += 4;
            return v;
        }

        public long ReadLong() => (long)ReadULong();

        public ulong ReadULong()
        {
            Need(8);
            ulong v = 0;
            for (int i = 0; i < 8; i++) v |= (ulong)buffer[position++] << (8 * i);
            return v;
        }

        public Fix64 ReadFix() => Fix64.FromRaw(ReadLong());

        public FixVec3 ReadVec3()
        {
            Fix64 x = ReadFix(), y = ReadFix(), z = ReadFix();
            return new FixVec3(x, y, z);
        }

        public byte[] ReadBytes()
        {
            int count = ReadInt();
            Need(count);
            var result = new byte[count];
            Buffer.BlockCopy(buffer, position, result, 0, count);
            position += count;
            return result;
        }

        public string ReadString() => Encoding.UTF8.GetString(ReadBytes());
    }
}
