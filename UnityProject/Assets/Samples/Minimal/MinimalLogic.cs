using System;
using System.Collections.Generic;

namespace LobbySync.Samples.Minimal
{
    // 从零接入只需要写这 3 样东西：
    //   1. 输入结构 + 编解码        （StepInput / StepInputCodec）
    //   2. 世界规则                  （LineSim）
    //   3. 谁能进来                  （ITicketVerifier，这里用最简单的 PlainTickets）
    // 表现层（把逻辑状态画出来）见同目录的 MinimalDemo.cs。

    /// <summary>1. 输入：每个玩家每帧想往左还是往右走。</summary>
    public struct StepInput
    {
        public sbyte Direction;
    }

    public sealed class StepInputCodec : IInputCodec<StepInput>
    {
        public void Write(ByteWriter writer, in StepInput input) => writer.WriteSByte(input.Direction);

        public StepInput Read(ByteReader reader)
        {
            sbyte d = reader.ReadSByte();
            return new StepInput { Direction = d > 0 ? (sbyte)1 : (d < 0 ? (sbyte)-1 : (sbyte)0) };
        }
    }

    /// <summary>2. 世界规则：所有玩家站在一条线上，按输入左右移动。</summary>
    public sealed class LineSim : ISimulation<StepInput>
    {
        static readonly Fix64 Speed = Fix64.FromRatio(1, 10);
        readonly SortedDictionary<int, Fix64> positions = new SortedDictionary<int, Fix64>();

        public IReadOnlyDictionary<int, Fix64> Positions => positions;

        public void OnPlayerJoined(int playerId) => positions[playerId] = Fix64.Zero;
        public void OnPlayerLeft(int playerId) => positions.Remove(playerId);

        public void Step(int frame, IReadOnlyList<PlayerInput<StepInput>> inputs)
        {
            for (int i = 0; i < inputs.Count; i++)
                positions[inputs[i].PlayerId] += Speed * inputs[i].Input.Direction;
        }

        public void Save(ByteWriter writer)
        {
            writer.WriteInt(positions.Count);
            foreach (KeyValuePair<int, Fix64> pair in positions)
            {
                writer.WriteInt(pair.Key);
                writer.WriteFix(pair.Value);
            }
        }

        public void Load(ByteReader reader)
        {
            positions.Clear();
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                int id = reader.ReadInt();
                positions[id] = reader.ReadFix();
            }
        }
    }

    /// <summary>3. 入场规则：票就是玩家号本身。只适合本地演示，正式项目请用 HmacTicketAuthority。</summary>
    public sealed class PlainTickets : ITicketVerifier
    {
        public bool TryVerify(string ticket, out int playerId) => int.TryParse(ticket, out playerId) && playerId > 0;
    }

    /// <summary>不依赖 Unity 的自检：进程内起 1 个服务端和 2 个客户端，跑 5 秒，确认两边状态一致。</summary>
    public static class MinimalSelfCheck
    {
        public static string Run()
        {
            var network = new MemoryNetwork();
            var server = new FrameSyncServer<StepInput>(network.CreateServer(), () => new LineSim(), new StepInputCodec(), new PlainTickets());
            server.Start(7000);

            var clients = new List<FrameSyncClient<StepInput>>();
            for (int id = 1; id <= 2; id++)
            {
                var client = new FrameSyncClient<StepInput>(network.CreateClient(30), new LineSim(), new StepInputCodec());
                client.Connect("memory", 7000, id.ToString());
                clients.Add(client);
            }

            for (int step = 0; step < 500; step++)
            {
                network.Advance(10);
                server.Update(0.01);
                clients[0].SetLocalInput(new StepInput { Direction = 1 });
                clients[1].SetLocalInput(new StepInput { Direction = (sbyte)(step / 100 % 2 == 0 ? -1 : 1) });
                for (int i = 0; i < clients.Count; i++) clients[i].Update(0.01);
            }

            for (int step = 0; step < 100; step++)
            {
                network.Advance(10);
                for (int i = 0; i < clients.Count; i++) clients[i].Update(0.01);
            }

            LockstepWorld<StepInput> serverWorld = server.GetLineWorld(1);
            foreach (FrameSyncClient<StepInput> client in clients)
            {
                if (client.State != SyncClientState.Running) throw new Exception("客户端没有进入运行状态");
                if (client.World.Frame != serverWorld.Frame) throw new Exception("客户端没有追上服务端的帧");
                if (client.World.ComputeHash() != serverWorld.ComputeHash()) throw new Exception("客户端与服务端状态不一致");
            }
            var sim = (LineSim)serverWorld.Simulation;
            return "帧 " + serverWorld.Frame + "，玩家 1 位置 " + sim.Positions[1] + "，玩家 2 位置 " + sim.Positions[2] + "，两个客户端与服务端哈希一致";
        }
    }
}
