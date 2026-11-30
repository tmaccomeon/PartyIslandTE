using System.Collections.Generic;

namespace LobbySync
{
    /// <summary>某个玩家在某一帧生效的输入。</summary>
    public struct PlayerInput<TInput> where TInput : struct
    {
        public int PlayerId;
        public TInput Input;
    }

    /// <summary>输入结构的编解码。服务端收到客户端输入时也用它解码，解码失败的输入会被丢弃。</summary>
    public interface IInputCodec<TInput> where TInput : struct
    {
        void Write(ByteWriter writer, in TInput input);
        TInput Read(ByteReader reader);
    }

    /// <summary>
    /// 你的世界规则。客户端和服务端跑同一份实现。
    /// 要求：只用定点数和整数；不读时钟、不用随机数（要随机就把种子放进状态里）；
    /// 遍历顺序固定；Save 写出的内容必须包含影响后续计算的全部状态。
    /// </summary>
    public interface ISimulation<TInput> where TInput : struct
    {
        void OnPlayerJoined(int playerId);
        void OnPlayerLeft(int playerId);
        /// <summary>推进一帧。inputs 按 PlayerId 升序，包含当前线内所有玩家。</summary>
        void Step(int frame, IReadOnlyList<PlayerInput<TInput>> inputs);
        void Save(ByteWriter writer);
        void Load(ByteReader reader);
    }
}
