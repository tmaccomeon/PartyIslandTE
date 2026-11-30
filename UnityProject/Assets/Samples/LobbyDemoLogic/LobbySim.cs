using System.Collections.Generic;
using LobbySync.Physics;

namespace LobbySync.Samples.LobbyDemo
{
    /// <summary>示例输入：摇杆方向（-127~127）加一个跳跃键。</summary>
    public struct MoveInput
    {
        public sbyte X;
        public sbyte Z;
        public bool Jump;
    }

    public sealed class MoveInputCodec : IInputCodec<MoveInput>
    {
        public void Write(ByteWriter writer, in MoveInput input)
        {
            writer.WriteSByte(input.X);
            writer.WriteSByte(input.Z);
            writer.WriteBool(input.Jump);
        }

        public MoveInput Read(ByteReader reader)
        {
            return new MoveInput { X = reader.ReadSByte(), Z = reader.ReadSByte(), Jump = reader.ReadBool() };
        }
    }

    /// <summary>
    /// 示例主城的世界规则：每个玩家一个圆柱体，能走、能跳、能互相推，场景里有几个可以站上去的箱子。
    /// 这个类客户端和服务端共用，是“游戏相关内容”，不属于框架本体。
    /// </summary>
    public sealed class LobbySim : ISimulation<MoveInput>
    {
        public struct Avatar
        {
            public int PlayerId;
            public Fix64 FacingX;
            public Fix64 FacingZ;
        }

        static readonly Fix64 MoveSpeed = Fix64.FromInt(6);
        static readonly Fix64 JumpSpeed = Fix64.FromInt(9);
        static readonly Fix64 Radius = Fix64.FromRatio(1, 2);
        static readonly Fix64 Height = Fix64.FromRatio(8, 5);
        static readonly Fix64 Axis = Fix64.FromInt(127);

        readonly FixPhysicsWorld physics = new FixPhysicsWorld();
        readonly List<Avatar> avatars = new List<Avatar>();
        readonly Fix64 dt;

        public LobbySim(int tickRate)
        {
            dt = Fix64.FromRatio(1, tickRate);
            physics.AddBox(new FixBox(FixVec3.FromInts(4, 0, 4), FixVec3.FromInts(8, 1, 8)));
            physics.AddBox(new FixBox(FixVec3.FromInts(-9, 0, 3), FixVec3.FromInts(-6, 2, 6)));
            physics.AddBox(new FixBox(FixVec3.FromInts(-3, 0, -10), FixVec3.FromInts(3, 1, -8)));
        }

        public FixPhysicsWorld Physics => physics;
        public IReadOnlyList<Avatar> Avatars => avatars;

        int IndexOf(int playerId)
        {
            for (int i = 0; i < avatars.Count; i++)
                if (avatars[i].PlayerId == playerId) return i;
            return -1;
        }

        public bool TryGetAvatar(int playerId, out Avatar avatar)
        {
            int index = IndexOf(playerId);
            avatar = index >= 0 ? avatars[index] : default;
            return index >= 0;
        }

        public void OnPlayerJoined(int playerId)
        {
            int slot = playerId & 31;
            var spawn = FixVec3.FromInts((slot % 8 - 4) * 2 + 1, 0, (slot / 8 - 2) * 2 - 1);
            physics.AddBody(playerId, spawn, Radius, Height);
            int index = 0;
            while (index < avatars.Count && avatars[index].PlayerId < playerId) index++;
            avatars.Insert(index, new Avatar { PlayerId = playerId, FacingX = Fix64.Zero, FacingZ = Fix64.One });
        }

        public void OnPlayerLeft(int playerId)
        {
            physics.RemoveBody(playerId);
            int index = IndexOf(playerId);
            if (index >= 0) avatars.RemoveAt(index);
        }

        public void Step(int frame, IReadOnlyList<PlayerInput<MoveInput>> inputs)
        {
            for (int i = 0; i < inputs.Count; i++)
            {
                FixBody body = physics.GetBody(inputs[i].PlayerId);
                if (body == null) continue;
                MoveInput input = inputs[i].Input;

                var direction = new FixVec3(Fix64.FromInt(input.X) / Axis, Fix64.Zero, Fix64.FromInt(input.Z) / Axis);
                if (direction.SqrMagnitude > Fix64.One) direction = direction.Normalized;
                body.Velocity.X = direction.X * MoveSpeed;
                body.Velocity.Z = direction.Z * MoveSpeed;
                if (input.Jump && body.Grounded) body.Velocity.Y = JumpSpeed;

                if (input.X != 0 || input.Z != 0)
                {
                    FixVec3 facing = direction.Normalized;
                    int index = IndexOf(inputs[i].PlayerId);
                    if (index >= 0) avatars[index] = new Avatar { PlayerId = inputs[i].PlayerId, FacingX = facing.X, FacingZ = facing.Z };
                }
            }
            physics.Step(dt);
        }

        public void Save(ByteWriter writer)
        {
            physics.Save(writer);
            writer.WriteInt(avatars.Count);
            for (int i = 0; i < avatars.Count; i++)
            {
                writer.WriteInt(avatars[i].PlayerId);
                writer.WriteFix(avatars[i].FacingX);
                writer.WriteFix(avatars[i].FacingZ);
            }
        }

        public void Load(ByteReader reader)
        {
            physics.Load(reader);
            avatars.Clear();
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
                avatars.Add(new Avatar { PlayerId = reader.ReadInt(), FacingX = reader.ReadFix(), FacingZ = reader.ReadFix() });
        }
    }

    /// <summary>机器人：按固定规律乱走乱跳，用来在没有真人时制造同步流量。</summary>
    public static class BotBrain
    {
        public static MoveInput GetInput(int seed, int tick)
        {
            uint h = (uint)(seed * 73856093) ^ (uint)((tick / 40) * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            int pick = (int)(h % 9);
            sbyte x = (sbyte)((pick % 3 - 1) * 127);
            sbyte z = (sbyte)((pick / 3 - 1) * 127);
            bool jump = (h >> 8) % 5 == 0 && tick % 40 < 6;
            return new MoveInput { X = x, Z = z, Jump = jump };
        }
    }
}
