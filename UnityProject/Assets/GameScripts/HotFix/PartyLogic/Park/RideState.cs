using System.Collections.Generic;

namespace LobbySync.Demo.PartyIsland.Rides
{
    public enum RideKind : byte
    {
        None = 0,
        Slide = 1,
        WaterSlide = 2,
        Swing = 3,
        Coaster = 4,
        Seat = 5,
        FerrisWheel = 6
    }

    /// <summary>玩家身上的通用乘坐状态：坐在哪种设施、第几个、哪个座位。</summary>
    public struct RideState
    {
        public RideKind Kind;
        /// <summary>同一种设施里的第几个（关卡数据里的序号）。</summary>
        public int RideId;
        /// <summary>座位号（滑梯没有座位，为 0）。</summary>
        public int Seat;

        public bool Riding => Kind != RideKind.None;

        public static readonly RideState None = new RideState();

        public bool Is(RideKind kind, int rideId) => Kind == kind && RideId == rideId;

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteByte((byte)Kind);
            writer.WriteInt(RideId);
            writer.WriteInt(Seat);
        }

        public void ReadFrom(ByteReader reader)
        {
            Kind = (RideKind)reader.ReadByte();
            RideId = reader.ReadInt();
            Seat = reader.ReadInt();
        }
    }

    /// <summary>上车时玩家和设施的情况（由调用方填）。</summary>
    public struct BoardContext
    {
        /// <summary>玩家站在这个设施的上车区里。</summary>
        public bool InZone;
        /// <summary>这一帧按下了互动键。</summary>
        public bool InteractPressed;
        /// <summary>要坐的座位是空的（滑梯填 true）。</summary>
        public bool SeatFree;
        /// <summary>设施现在允许上车（过山车填 Coaster.CanBoard，其他填 true）。</summary>
        public bool RideOpen;
        /// <summary>玩家现在可以互动：没被眩晕、没被举着、没举着别的玩家。</summary>
        public bool PlayerFree;
    }

    /// <summary>下车时的情况（由调用方填）。</summary>
    public struct LeaveContext
    {
        /// <summary>这一帧按下了跳。</summary>
        public bool JumpPressed;
        /// <summary>设施现在允许下车（过山车填 Coaster.CanLeave，座位填“已经坐够最短时间”，其他填 true）。</summary>
        public bool RideAllowsLeave;
        /// <summary>设施自己结束了这次乘坐（滑梯到终点）。</summary>
        public bool RideFinished;
    }

    /// <summary>上车、下车的判定。只做判断和改 RideState，设施自己的状态由调用方接着处理。</summary>
    public static class RideRules
    {
        /// <summary>这种设施是不是走进上车区就自动开始（滑梯、水滑梯）。其他要按互动键。</summary>
        public static bool AutoBoard(RideKind kind) => kind == RideKind.Slide || kind == RideKind.WaterSlide;

        /// <summary>这种设施能不能自己按跳离开（滑梯不能，只能滑到底）。</summary>
        public static bool JumpLeaves(RideKind kind) => kind == RideKind.Swing || kind == RideKind.Coaster || kind == RideKind.Seat || kind == RideKind.FerrisWheel;

        public static bool CanBoard(in RideState current, RideKind kind, in BoardContext context)
        {
            if (kind == RideKind.None || current.Riding) return false;
            if (!context.InZone || !context.PlayerFree || !context.RideOpen || !context.SeatFree) return false;
            return AutoBoard(kind) || context.InteractPressed;
        }

        /// <summary>能上就上：成功时把 state 设成坐在这个设施上，返回 true。</summary>
        public static bool TryBoard(ref RideState state, RideKind kind, int rideId, int seat, in BoardContext context)
        {
            if (!CanBoard(in state, kind, in context)) return false;
            state.Kind = kind;
            state.RideId = rideId;
            state.Seat = seat;
            return true;
        }

        public static bool CanLeave(in RideState current, in LeaveContext context)
        {
            if (!current.Riding) return false;
            if (context.RideFinished) return true;
            return JumpLeaves(current.Kind) && context.JumpPressed && context.RideAllowsLeave;
        }

        /// <summary>能下就下：成功时清空 state，返回 true。</summary>
        public static bool TryLeave(ref RideState state, in LeaveContext context)
        {
            if (!CanLeave(in state, in context)) return false;
            state = RideState.None;
            return true;
        }

        /// <summary>
        /// 在所有玩家的乘坐状态里找这个设施号最小的空座位，没有返回 -1。
        /// riders 的顺序不影响结果。
        /// </summary>
        public static int FindFreeSeat(IReadOnlyList<RideState> riders, RideKind kind, int rideId, int seatCount)
        {
            for (int seat = 0; seat < seatCount; seat++)
            {
                bool taken = false;
                for (int i = 0; i < riders.Count; i++)
                {
                    if (riders[i].Is(kind, rideId) && riders[i].Seat == seat) { taken = true; break; }
                }
                if (!taken) return seat;
            }
            return -1;
        }

        /// <summary>点是否在一个轴对齐的盒子（上车区）里。</summary>
        public static bool InZone(FixVec3 position, FixVec3 min, FixVec3 max) =>
            position.X >= min.X && position.X <= max.X
            && position.Y >= min.Y && position.Y <= max.Y
            && position.Z >= min.Z && position.Z <= max.Z;
    }
}
