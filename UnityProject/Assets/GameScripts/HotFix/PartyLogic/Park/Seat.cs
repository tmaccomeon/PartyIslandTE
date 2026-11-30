namespace LobbySync.Demo.PartyIsland.Rides
{
    /// <summary>一个座位（椅子）的位置。不变的数据，不进快照。</summary>
    public sealed class SeatConfig
    {
        /// <summary>坐下后身体（脚底中心）的位置。</summary>
        public FixVec3 Position;
        /// <summary>坐下后面朝的水平方向（单位向量）。</summary>
        public Fix64 FacingX = Fix64.Zero, FacingZ = Fix64.One;
        /// <summary>站起来时放到面前多远（米）。</summary>
        public Fix64 ExitDistance = RideMath.F(3, 5);
        /// <summary>站起来时放到的高度（地面）。</summary>
        public Fix64 ExitY = Fix64.Zero;
        /// <summary>坐下后至少这么多帧才能站起来（免得同一次按键又坐又起）。</summary>
        public int MinSitTicks = 10;

        public FixVec3 ExitPosition =>
            new FixVec3(Position.X + FacingX * ExitDistance, ExitY, Position.Z + FacingZ * ExitDistance);
    }

    public struct SeatInput
    {
        /// <summary>想坐下的玩家（0 表示没有）。同一帧多人想坐时，由调用方按玩家号从小到大只传第一个。</summary>
        public int SitPlayerId;
        /// <summary>坐着的人按了跳（站起）。</summary>
        public bool StandPressed;
    }

    public struct SeatResult
    {
        public bool SatDown;
        public bool StoodUp;
        /// <summary>坐下或站起的是谁。</summary>
        public int PlayerId;
        /// <summary>站起时该放到的位置。</summary>
        public FixVec3 ExitPosition;
    }

    /// <summary>一个座位的状态。</summary>
    public struct Seat
    {
        /// <summary>坐着的玩家，0 表示空着。</summary>
        public int OccupantId;
        /// <summary>已经坐了多少帧。</summary>
        public int SitTicks;

        public bool Occupied => OccupantId != 0;

        /// <summary>坐着时的固定位置和朝向。</summary>
        public void Pose(SeatConfig config, out FixVec3 position, out Fix64 facingX, out Fix64 facingZ)
        {
            position = config.Position;
            facingX = config.FacingX;
            facingZ = config.FacingZ;
        }

        public SeatResult Step(SeatConfig config, SeatInput input)
        {
            var result = new SeatResult();
            if (OccupantId == 0)
            {
                if (input.SitPlayerId > 0)
                {
                    OccupantId = input.SitPlayerId;
                    SitTicks = 0;
                    result.SatDown = true;
                    result.PlayerId = OccupantId;
                }
                return result;
            }

            if (SitTicks < int.MaxValue) SitTicks++;
            if (input.StandPressed && SitTicks >= config.MinSitTicks)
            {
                result.StoodUp = true;
                result.PlayerId = OccupantId;
                result.ExitPosition = config.ExitPosition;
                OccupantId = 0;
                SitTicks = 0;
            }
            return result;
        }

        /// <summary>玩家掉线等情况：直接清空座位。</summary>
        public void Vacate()
        {
            OccupantId = 0;
            SitTicks = 0;
        }

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteInt(OccupantId);
            writer.WriteInt(SitTicks);
        }

        public void ReadFrom(ByteReader reader)
        {
            OccupantId = reader.ReadInt();
            SitTicks = reader.ReadInt();
        }
    }
}
