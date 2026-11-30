using System.Collections.Generic;

namespace LobbySync
{
    public enum FrameCommandKind : byte
    {
        Join = 1,
        Leave = 2,
        Input = 3
    }

    public struct FrameCommand
    {
        public FrameCommandKind Kind;
        public int PlayerId;
        public byte[] Payload;
    }

    /// <summary>服务器广播的一帧：帧号 + 这一帧发生的事（谁进来、谁离开、谁的输入变了）。</summary>
    public sealed class FrameData
    {
        public int Frame;
        public readonly List<FrameCommand> Commands = new List<FrameCommand>();

        public void Write(ByteWriter writer)
        {
            writer.WriteInt(Frame);
            writer.WriteUShort((ushort)Commands.Count);
            for (int i = 0; i < Commands.Count; i++)
            {
                FrameCommand c = Commands[i];
                writer.WriteByte((byte)c.Kind);
                writer.WriteInt(c.PlayerId);
                if (c.Kind == FrameCommandKind.Input) writer.WriteBytes(c.Payload);
            }
        }

        public static FrameData Read(ByteReader reader)
        {
            var frame = new FrameData { Frame = reader.ReadInt() };
            int count = reader.ReadUShort();
            for (int i = 0; i < count; i++)
            {
                var c = new FrameCommand { Kind = (FrameCommandKind)reader.ReadByte(), PlayerId = reader.ReadInt() };
                if (c.Kind == FrameCommandKind.Input) c.Payload = reader.ReadBytes();
                frame.Commands.Add(c);
            }
            return frame;
        }
    }
}
