using System;
using System.Collections.Generic;

namespace LobbySync
{
    /// <summary>
    /// 帧同步世界：按帧号顺序吃进 FrameData，维护“谁在线、各自当前输入”，再驱动你的 ISimulation。
    /// 客户端和服务端各持有一个，喂同样的帧就得到同样的状态。
    /// </summary>
    public sealed class LockstepWorld<TInput> where TInput : struct
    {
        readonly ISimulation<TInput> simulation;
        readonly IInputCodec<TInput> codec;
        readonly List<PlayerInput<TInput>> inputs = new List<PlayerInput<TInput>>();
        readonly ByteWriter scratch = new ByteWriter(1024);
        readonly ByteReader reader = new ByteReader();

        public LockstepWorld(ISimulation<TInput> simulation, IInputCodec<TInput> codec)
        {
            this.simulation = simulation;
            this.codec = codec;
        }

        public int Frame { get; private set; }
        public ISimulation<TInput> Simulation => simulation;
        public int PlayerCount => inputs.Count;
        public IReadOnlyList<PlayerInput<TInput>> Inputs => inputs;

        int IndexOf(int playerId)
        {
            int lo = 0, hi = inputs.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                int id = inputs[mid].PlayerId;
                if (id == playerId) return mid;
                if (id < playerId) lo = mid + 1; else hi = mid - 1;
            }
            return ~lo;
        }

        public bool HasPlayer(int playerId) => IndexOf(playerId) >= 0;

        public void Apply(FrameData frame)
        {
            if (frame.Frame != Frame + 1)
                throw new InvalidOperationException("帧号不连续：当前 " + Frame + "，收到 " + frame.Frame);

            for (int i = 0; i < frame.Commands.Count; i++)
            {
                FrameCommand c = frame.Commands[i];
                int index = IndexOf(c.PlayerId);
                switch (c.Kind)
                {
                    case FrameCommandKind.Join:
                        if (index >= 0) break;
                        inputs.Insert(~index, new PlayerInput<TInput> { PlayerId = c.PlayerId });
                        simulation.OnPlayerJoined(c.PlayerId);
                        break;
                    case FrameCommandKind.Leave:
                        if (index < 0) break;
                        inputs.RemoveAt(index);
                        simulation.OnPlayerLeft(c.PlayerId);
                        break;
                    case FrameCommandKind.Input:
                        if (index < 0) break;
                        reader.Reset(c.Payload, 0, c.Payload.Length);
                        inputs[index] = new PlayerInput<TInput> { PlayerId = c.PlayerId, Input = codec.Read(reader) };
                        break;
                }
            }

            simulation.Step(frame.Frame, inputs);
            Frame = frame.Frame;
        }

        public void Save(ByteWriter writer)
        {
            writer.WriteInt(Frame);
            writer.WriteInt(inputs.Count);
            for (int i = 0; i < inputs.Count; i++)
            {
                writer.WriteInt(inputs[i].PlayerId);
                TInput input = inputs[i].Input;
                codec.Write(writer, in input);
            }
            simulation.Save(writer);
        }

        public void Load(ByteReader source)
        {
            Frame = source.ReadInt();
            int count = source.ReadInt();
            inputs.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = source.ReadInt();
                inputs.Add(new PlayerInput<TInput> { PlayerId = id, Input = codec.Read(source) });
            }
            simulation.Load(source);
        }

        public byte[] SaveToBytes()
        {
            scratch.Reset();
            Save(scratch);
            return scratch.ToArray();
        }

        public ulong ComputeHash()
        {
            scratch.Reset();
            Save(scratch);
            return StateHash.Compute(scratch.ToSegment());
        }
    }
}
