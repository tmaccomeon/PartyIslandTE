using System;
using System.Collections.Generic;
using System.Text;
using LobbySync.Physics;

namespace LobbySync.Tests
{
    public struct TestInput
    {
        public sbyte X;
        public sbyte Z;
        public bool Jump;
    }

    public sealed class TestInputCodec : IInputCodec<TestInput>
    {
        public void Write(ByteWriter writer, in TestInput input)
        {
            writer.WriteSByte(input.X);
            writer.WriteSByte(input.Z);
            writer.WriteBool(input.Jump);
        }

        public TestInput Read(ByteReader reader) => new TestInput { X = reader.ReadSByte(), Z = reader.ReadSByte(), Jump = reader.ReadBool() };
    }

    public sealed class TestSim : ISimulation<TestInput>
    {
        static readonly Fix64 Speed = Fix64.FromInt(5);
        static readonly Fix64 Jump = Fix64.FromInt(8);
        static readonly Fix64 Dt = Fix64.FromRatio(1, 30);
        public readonly FixPhysicsWorld Physics = new FixPhysicsWorld();

        public TestSim()
        {
            Physics.AddBox(new FixBox(FixVec3.FromInts(3, 0, 3), FixVec3.FromInts(6, 1, 6)));
        }

        public void OnPlayerJoined(int playerId) =>
            Physics.AddBody(playerId, FixVec3.FromInts(playerId % 5, 0, playerId % 3), Fix64.Half, Fix64.FromInt(2));

        public void OnPlayerLeft(int playerId) => Physics.RemoveBody(playerId);

        public void Step(int frame, IReadOnlyList<PlayerInput<TestInput>> inputs)
        {
            for (int i = 0; i < inputs.Count; i++)
            {
                FixBody body = Physics.GetBody(inputs[i].PlayerId);
                TestInput input = inputs[i].Input;
                body.Velocity.X = Fix64.FromInt(input.X) / 127 * Speed;
                body.Velocity.Z = Fix64.FromInt(input.Z) / 127 * Speed;
                if (input.Jump && body.Grounded) body.Velocity.Y = Jump;
            }
            Physics.Step(Dt);
        }

        public void Save(ByteWriter writer) => Physics.Save(writer);
        public void Load(ByteReader reader) => Physics.Load(reader);

        public static TestInput Script(int seed, int tick)
        {
            uint h = (uint)(seed * 2654435761u) ^ (uint)((tick / 15) * 40503);
            h ^= h >> 11;
            h *= 0x9E3779B1;
            h ^= h >> 15;
            return new TestInput
            {
                X = (sbyte)((int)(h % 3) * 127 - 127),
                Z = (sbyte)((int)((h >> 4) % 3) * 127 - 127),
                Jump = (h >> 9) % 4 == 0
            };
        }
    }

    /// <summary>进程内测试台：一个假网络、一个场景服、若干客户端，时间由测试手动推进。</summary>
    public sealed class TestBed
    {
        public sealed class Client
        {
            public int PlayerId;
            public MemoryClientTransport Transport;
            public FrameSyncClient<TestInput> Sync;
            public TestSim Sim;
            public readonly Dictionary<int, ulong> Hashes = new Dictionary<int, ulong>();
            public SyncRejectReason? Rejected;
            public bool SendInputs = true;
            public int Ticks;
        }

        public const int Port = 9000;
        public readonly MemoryNetwork Network = new MemoryNetwork();
        public readonly HmacTicketAuthority Tickets = new HmacTicketAuthority(Encoding.UTF8.GetBytes("test-secret-0123456789abcdef"));
        public readonly FrameSyncServer<TestInput> Server;
        public readonly List<Client> Clients = new List<Client>();
        public readonly Dictionary<long, ulong> ServerHashes = new Dictionary<long, ulong>();

        public TestBed(SyncServerConfig config = null)
        {
            Server = new FrameSyncServer<TestInput>(Network.CreateServer(), () => new TestSim(), new TestInputCodec(), Tickets, config);
            Server.OnLineFrame = (line, frame, world) => ServerHashes[((long)line << 32) | (uint)frame] = world.ComputeHash();
            Server.Start(Port);
        }

        public Client AddClient(int playerId, int latencyMs, SyncClientConfig config = null, string ticket = null)
        {
            var client = new Client { PlayerId = playerId, Transport = Network.CreateClient(latencyMs), Sim = new TestSim() };
            client.Sync = new FrameSyncClient<TestInput>(client.Transport, client.Sim, new TestInputCodec(), config);
            client.Sync.OnFrameApplied = frame => client.Hashes[frame] = client.Sync.World.ComputeHash();
            client.Sync.OnRejected = reason => client.Rejected = reason;
            client.Sync.Connect("memory", Port, ticket ?? Tickets.Issue(playerId, 600));
            Clients.Add(client);
            return client;
        }

        public void Run(double seconds, int stepMs = 10)
        {
            int steps = (int)(seconds * 1000 / stepMs);
            for (int i = 0; i < steps; i++)
            {
                Network.Advance(stepMs);
                Server.Update(stepMs / 1000.0);
                for (int c = 0; c < Clients.Count; c++)
                {
                    Client client = Clients[c];
                    if (client.SendInputs) client.Sync.SetLocalInput(TestSim.Script(client.PlayerId, client.Ticks++));
                    client.Sync.Update(stepMs / 1000.0);
                }
            }
        }

        /// <summary>核对客户端每一帧的哈希是否与服务端同一帧的哈希相同，返回核对过的帧数。</summary>
        public int AssertMatchesServer(Client client)
        {
            int compared = 0;
            long lineKey = (long)client.Sync.LineId << 32;
            foreach (KeyValuePair<int, ulong> pair in client.Hashes)
            {
                if (!ServerHashes.TryGetValue(lineKey | (uint)pair.Key, out ulong expected)) continue;
                compared++;
                if (expected != pair.Value)
                    throw new Exception("玩家 " + client.PlayerId + " 在第 " + pair.Key + " 帧与服务端状态不一致");
            }
            if (compared == 0) throw new Exception("玩家 " + client.PlayerId + " 没有任何可核对的帧");
            return compared;
        }
    }
}
