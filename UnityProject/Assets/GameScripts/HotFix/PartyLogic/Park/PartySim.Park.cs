using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// PartySim 的游乐园部分：乘坐（滑梯、水滑梯、秋千、过山车、椅子）、蹦床、喷泉、水、饮料和商品。
    /// 设施的状态都在这里，全部进快照（SavePark / LoadPark）。
    /// </summary>
    public sealed partial class PartySim
    {
        PartyPark park;
        Fix64 gravityStep;
        Swing[] swings;
        SwingInput[] swingInputs;
        int[] swingPushers;
        Coaster coaster;
        FerrisWheel ferrisWheel;
        Seat[] seats;
        readonly Carryables carryables = new Carryables();
        readonly List<RideState> riderScratch = new List<RideState>();

        /// <summary>
        /// 锁定的天气种类（WeatherKind 的整数值，0~4）；-1 表示不锁定，按时间表走。
        /// 服务端开局前设置（PartyServerOptions.WeatherLock），进快照和指纹，客户端加入时从快照拿到。
        /// </summary>
        public int WeatherLock { get; set; } = -1;

        /// <summary>设施参数和位置（不变的数据）。</summary>
        public PartyPark Park => park;
        /// <summary>秋千座位的状态（摆角、角速度），下标和 Park.Swings 对应。</summary>
        public IReadOnlyList<Swing> Swings => swings;
        /// <summary>过山车的状态（阶段、剩余帧、车头弧长、速度、圈数）。</summary>
        public Coaster Coaster => coaster;
        /// <summary>海滨摩天轮的当前转角帧计数。</summary>
        public FerrisWheel FerrisWheel => ferrisWheel;
        /// <summary>椅子的状态（谁坐着），下标和 Park.Seats 对应。</summary>
        public IReadOnlyList<Seat> Seats => seats;
        /// <summary>饮料和商品。</summary>
        public Carryables Carryables => carryables;

        /// <summary>第 index 个秋千座位现在的位置（坐着的人的身体底面中心）。</summary>
        public FixVec3 SwingSeatPosition(int index) => swings[index].SeatPosition(park.Swings[index]);
        /// <summary>过山车第 car 节车厢（0 是车头）的位置和朝向（带俯仰的单位向量）。</summary>
        public CoasterPose CoasterCar(int car) => coaster.Car(park.Coaster, car);
        /// <summary>过山车第 seat 个座位（车厢 × 2 + 左右）的位置和朝向。</summary>
        public CoasterPose CoasterSeat(int seat) => coaster.SeatPose(park.Coaster, seat);

        /// <summary>这个玩家手上拿着的饮料 / 商品；没有返回 false。</summary>
        public bool TryGetHeldItem(int playerId, out CarryItem item)
        {
            int id = carryables.HeldBy(playerId);
            if (id != 0) return carryables.TryGet(id, out item);
            item = default(CarryItem);
            return false;
        }

        void InitPark(PartyConfig c)
        {
            park = PartyPark.Get(c);
            swings = new Swing[park.Swings.Length];
            swingInputs = new SwingInput[swings.Length];
            swingPushers = new int[swings.Length];
            coaster.Reset(park.Coaster);
            ferrisWheel = default(FerrisWheel);
            seats = new Seat[park.Seats.Length];
        }

        static FixVec3 ParkSpawnPoint(int playerId)
        {
            FixVec3 p = PartyParkLevel.Spawns[playerId % PartyParkLevel.Spawns.Length];
            return new FixVec3(p.X, p.Y + F(1, 2), p.Z);
        }

        static int ToMilli(Fix64 value) => (int)((value.Raw * 1000) >> Fix64.FractionBits);
        static int ItemCode(CarryItem item) => (int)item.Kind * 100 + item.Variant;
        static int RideCode(RideState ride) => ride.RideId * 100 + ride.Seat;

        void ParkOnPlayerLeft(PartyPlayer player)
        {
            if (player.Ride.Kind == RideKind.Seat && player.Ride.RideId >= 0 && player.Ride.RideId < seats.Length)
                seats[player.Ride.RideId].Vacate();
            player.Ride = RideState.None;
            int item = carryables.HeldBy(player.Id);
            if (item != 0) carryables.Remove(item);
        }

        // ---- 每帧：设施自己前进 ------------------------------------------

        void StepFacilities()
        {
            CoasterResult result = coaster.Step(park.Coaster);
            if (result.Departed) Emit(PartyEventKind.CoasterDepart, 0, 0, CoasterCar(0).Position);
            if (result.Arrived) Emit(PartyEventKind.CoasterArrive, 0, 0, CoasterCar(0).Position);
            ferrisWheel.Step(park.FerrisWheel);

            IReadOnlyList<CarryItem> items = carryables.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].TicksLeft > 1) continue;
                FixBody holder = items[i].HolderId != 0 ? physics.GetBody(items[i].HolderId) : null;
                Emit(PartyEventKind.ItemExpire, items[i].HolderId, items[i].Id, holder != null ? holder.Position : items[i].Position, ItemCode(items[i]));
            }
            carryables.Step();

            for (int i = 0; i < swingInputs.Length; i++)
            {
                swingInputs[i] = default(SwingInput);
                swingPushers[i] = 0;
            }
        }

        // ---- 水 ----------------------------------------------------------

        WaterState StepWater(PartyPlayer player, FixBody body, bool jumpPressed)
        {
            WaterState before = player.Water.State;
            var input = new WaterInput { Position = body.Position, VelocityY = body.Velocity.Y, JumpPressed = jumpPressed };
            WaterResult result = player.Water.Step(park.Water, in input);
            if (result.OverrideVertical)
            {
                // 物理世界每帧先减一次重力，这里先加回去，等于这一帧垂直方向只听浮力的。
                body.Velocity.Y = result.VelocityY + gravityStep;
            }
            if (result.Leaped)
            {
                player.JumpBuffer = 0;
                player.AirJumpsUsed = 0;
                Emit(PartyEventKind.WaterLeap, player.Id, 0, body.Position);
            }
            if (result.State != WaterState.Land) player.AirJumpsUsed = 0;
            if (before == WaterState.Land && result.State != WaterState.Land)
                Emit(PartyEventKind.WaterEnter, player.Id, (int)result.State, body.Position, ToMilli(-input.VelocityY));
            else if (before != WaterState.Land && result.State == WaterState.Land)
                Emit(PartyEventKind.WaterExit, player.Id, 0, body.Position);
            return result.State;
        }

        // ---- 上车、下车 --------------------------------------------------

        /// <summary>玩家现在能不能上设施：正常状态、没被举着、没举着东西。</summary>
        static bool PlayerFree(PartyPlayer player, FixBody body) =>
            player.State == PartyPlayerState.Normal && body.HeldBy == 0 && body.Carrying == 0;

        bool TryBoardFerrisWheel(PartyPlayer player, FixBody body)
        {
            if (!PlayerFree(player, body) || !physics.IsInside(PartyParkLevel.FerrisBoardTrigger, player.Id)) return false;
            riderScratch.Clear();
            for (int i = 0; i < players.Count; i++) riderScratch.Add(players[i].Ride);
            int seat = ferrisWheel.FindBestBoardSeat(riderScratch, park.FerrisWheel);
            return seat >= 0 && Board(player, body, RideKind.FerrisWheel, 0, seat, true);
        }

        bool Board(PartyPlayer player, FixBody body, RideKind kind, int rideId, int seat, bool interact)
        {
            var context = new BoardContext { InZone = true, InteractPressed = interact, SeatFree = true, RideOpen = true, PlayerFree = PlayerFree(player, body) };
            if (!RideRules.TryBoard(ref player.Ride, kind, rideId, seat, in context)) return false;
            player.State = PartyPlayerState.Riding;
            player.Timer = 0;
            player.Emote = 0;
            player.JumpBuffer = 0;
            player.AirJumpsUsed = 0;
            body.NoCollide = true;
            body.Velocity = FixVec3.Zero;
            body.MoveVelocity = FixVec3.Zero;
            body.Grounded = false;
            body.GroundKind = FixGround.None;
            body.GroundIndex = 0;
            Emit(PartyEventKind.RideEnter, player.Id, (int)kind, body.Position, RideCode(player.Ride));
            return true;
        }

        void Unboard(PartyPlayer player, FixBody body, FixVec3 position, FixVec3 velocity)
        {
            RideState ride = player.Ride;
            player.Ride = RideState.None;
            player.Slide.Clear();
            player.State = PartyPlayerState.Normal;
            player.AirTicks = coyoteTicks + 1;
            player.JumpBuffer = 0;
            player.AirJumpsUsed = 0;
            body.NoCollide = false;
            body.Position = position;
            body.Velocity = velocity;
            body.MoveVelocity = FixVec3.Zero;
            body.Grounded = false;
            Emit(PartyEventKind.RideExit, player.Id, (int)ride.Kind, position, RideCode(ride));
        }

        static void Face(PartyPlayer player, Fix64 x, Fix64 z)
        {
            var flat = new FixVec3(x, Fix64.Zero, z);
            if (flat.SqrMagnitude.Raw == 0) return;
            flat = flat.Normalized;
            if (flat.X.Raw == 0 && flat.Z.Raw == 0) return;
            player.FacingX = flat.X;
            player.FacingZ = flat.Z;
        }

        PartyPlayer RiderOf(RideKind kind, int rideId, int seat)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Ride.Is(kind, rideId) && players[i].Ride.Seat == seat) return players[i];
            return null;
        }

        /// <summary>滑梯和水滑梯：走进入口触发区就自动开始滑。</summary>
        void TryAutoBoard(PartyPlayer player, FixBody body)
        {
            if (player.Ride.Riding || !PlayerFree(player, body)) return;
            if (physics.IsInside(PartyParkLevel.SlideEntryTrigger, player.Id))
            {
                if (Board(player, body, RideKind.Slide, 0, 0, false)) player.Slide.Enter(park.Slide);
            }
            else if (physics.IsInside(PartyParkLevel.WaterSlideEntryTrigger, player.Id))
            {
                if (Board(player, body, RideKind.WaterSlide, 0, 0, false)) player.Slide.Enter(park.WaterSlide);
            }
        }

        /// <summary>
        /// 互动键（抓举键新按下、身边没有可抓的东西）。固定优先级：
        /// 秋千座位 → 过山车 → 椅子 → 推秋千 → 咖啡柜台 / 货架 → 收银台 → 扔掉手上的东西。
        /// </summary>
        void Interact(PartyPlayer player, FixBody body, int heldItem)
        {
            if (!PlayerFree(player, body)) return;

            for (int i = 0; i < swings.Length; i++)
            {
                if (!physics.IsInside(PartyParkLevel.Swings[i].TriggerId, player.Id) || RiderOf(RideKind.Swing, i, 0) != null) continue;
                Board(player, body, RideKind.Swing, i, 0, true);
                return;
            }

            if (physics.IsInside(PartyParkLevel.CoasterBoardTrigger, player.Id) && coaster.CanBoard)
            {
                riderScratch.Clear();
                for (int i = 0; i < players.Count; i++) riderScratch.Add(players[i].Ride);
                int seat = RideRules.FindFreeSeat(riderScratch, RideKind.Coaster, 0, park.Coaster.SeatCount);
                if (seat >= 0)
                {
                    Board(player, body, RideKind.Coaster, 0, seat, true);
                    return;
                }
            }

            if (TryBoardFerrisWheel(player, body)) return;

            int chair = FindFreeChair(body.Position);
            if (chair >= 0)
            {
                if (Board(player, body, RideKind.Seat, chair, 0, true))
                    seats[chair].Step(park.Seats[chair], new SeatInput { SitPlayerId = player.Id });
                return;
            }

            for (int i = 0; i < swings.Length; i++)
            {
                if (!park.InSwingPushZone(i, body.Position)) continue;
                swingInputs[i].Push = true;
                swingPushers[i] = player.Id;
                return;
            }

            if (physics.IsInside(PartyParkLevel.CafeCounterTrigger, player.Id))
            {
                if (heldItem == 0) SpawnItem(player, body, CarryKind.Drink);
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                if (!physics.IsInside(PartyParkLevel.FirstShelfTrigger + i, player.Id)) continue;
                if (heldItem == 0) SpawnItem(player, body, CarryKind.Goods);
                return;
            }
            if (physics.IsInside(PartyParkLevel.CheckoutTrigger, player.Id))
            {
                if (heldItem != 0 && carryables.TryGet(heldItem, out CarryItem goods) && carryables.Checkout(heldItem))
                    Emit(PartyEventKind.ItemCheckout, player.Id, heldItem, body.Position, ItemCode(goods));
                return;
            }

            if (heldItem != 0 && carryables.TryGet(heldItem, out CarryItem dropped) && carryables.Remove(heldItem))
                Emit(PartyEventKind.ItemDrop, player.Id, heldItem, body.Position, ItemCode(dropped));
        }

        void SpawnItem(PartyPlayer player, FixBody body, CarryKind kind)
        {
            int id = carryables.TrySpawn(park.Carry, kind, player.Id);
            if (id != 0 && carryables.TryGet(id, out CarryItem item))
                Emit(PartyEventKind.ItemGet, player.Id, id, body.Position, ItemCode(item));
        }

        /// <summary>够得着的空椅子里最近的一把（一样近取序号小的），没有返回 -1。</summary>
        int FindFreeChair(FixVec3 position)
        {
            int found = -1;
            Fix64 best = PartyPark.SeatReach * PartyPark.SeatReach;
            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i].Occupied) continue;
                FixVec3 p = park.Seats[i].Position;
                if (position.Y > p.Y + Fix64.Half || position.Y < p.Y - Fix64.One) continue;
                Fix64 dx = position.X - p.X, dz = position.Z - p.Z;
                Fix64 sqr = dx * dx + dz * dz;
                if (sqr > best || (sqr == best && found >= 0)) continue;
                best = sqr;
                found = i;
            }
            return found;
        }

        // ---- 每帧：乘坐中的玩家 ------------------------------------------

        void ControlRide(PartyPlayer player, FixBody body, PartyInput input)
        {
            byte pressed = (byte)(input.Buttons & ~player.PrevButtons);
            player.PrevButtons = input.Buttons;
            if (player.DashCooldown > 0) player.DashCooldown--;
            player.JumpBuffer = 0;
            player.HeldTicks = 0;
            bool jump = (pressed & PartyInput.Jump) != 0;
            bool moving = input.X != 0 || input.Z != 0;

            switch (player.Ride.Kind)
            {
                case RideKind.Slide:
                case RideKind.WaterSlide:
                {
                    PathRideConfig config = player.Ride.Kind == RideKind.Slide ? park.Slide : park.WaterSlide;
                    PathRideResult result = player.Slide.Step(config);
                    if (result.Velocity.X.Raw != 0 || result.Velocity.Z.Raw != 0) Face(player, result.Velocity.X, result.Velocity.Z);
                    var leave = new LeaveContext { RideFinished = result.Finished };
                    if (result.Finished && RideRules.CanLeave(in player.Ride, in leave)) Unboard(player, body, result.Position, result.Velocity);
                    break;
                }
                case RideKind.Swing:
                {
                    // 加力：推摇杆（任何方向都算，镜头方向不进规则）；跳：跳出。
                    int index = player.Ride.RideId;
                    if (moving) swingInputs[index].Pump = true;
                    if (jump) swingInputs[index].JumpOff = true;
                    break;
                }
                case RideKind.Coaster:
                {
                    var leave = new LeaveContext { JumpPressed = jump, RideAllowsLeave = coaster.CanLeave };
                    if (!RideRules.CanLeave(in player.Ride, in leave)) break;
                    CoasterPose pose = coaster.SeatPose(park.Coaster, player.Ride.Seat);
                    Unboard(player, body, new FixVec3(pose.Position.X, PartyPark.CoasterExitY, PartyPark.CoasterExitZ), FixVec3.Zero);
                    break;
                }
                case RideKind.Seat:
                {
                    int index = player.Ride.RideId;
                    SeatResult result = seats[index].Step(park.Seats[index], new SeatInput { StandPressed = jump });
                    if (result.StoodUp) Unboard(player, body, park.SeatExits[index], FixVec3.Zero);
                    break;
                }
                case RideKind.FerrisWheel:
                {
                    var leave = new LeaveContext { JumpPressed = jump, RideAllowsLeave = true };
                    if (!RideRules.CanLeave(in player.Ride, in leave)) break;
                    Unboard(player, body, ferrisWheel.ExitPosition(park.FerrisWheel, player.Ride.Seat), FixVec3.Zero);
                    break;
                }
            }
        }

        void StepSwings()
        {
            for (int i = 0; i < swings.Length; i++)
            {
                SwingConfig config = park.Swings[i];
                SwingResult result = swings[i].Step(config, swingInputs[i]);
                if (result.PushApplied) Emit(PartyEventKind.SwingPush, swingPushers[i], i, result.SeatPosition);
                if (!result.Ejected) continue;
                PartyPlayer rider = RiderOf(RideKind.Swing, i, 0);
                if (rider == null) continue;
                FixBody body = physics.GetBody(rider.Id);
                Fix64 along = result.EjectVelocity.X * config.DirX + result.EjectVelocity.Z * config.DirZ;
                if (along.Raw < 0) Face(rider, -config.DirX, -config.DirZ); else Face(rider, config.DirX, config.DirZ);
                Unboard(rider, body, result.EjectPosition, result.EjectVelocity);
            }
        }

        /// <summary>把乘坐中的玩家摆到设施决定的位置（他们不参与物理，位置完全由这里给）。</summary>
        void PlaceRiders()
        {
            for (int i = 0; i < players.Count; i++)
            {
                PartyPlayer player = players[i];
                if (!player.Ride.Riding) continue;
                FixBody body = physics.GetBody(player.Id);
                switch (player.Ride.Kind)
                {
                    case RideKind.Slide:
                        body.Position = player.Slide.Position(park.Slide);
                        break;
                    case RideKind.WaterSlide:
                        body.Position = player.Slide.Position(park.WaterSlide);
                        break;
                    case RideKind.Swing:
                    {
                        SwingConfig config = park.Swings[player.Ride.RideId];
                        body.Position = swings[player.Ride.RideId].SeatPosition(config);
                        Face(player, config.DirX, config.DirZ);
                        break;
                    }
                    case RideKind.Coaster:
                    {
                        CoasterPose pose = coaster.SeatPose(park.Coaster, player.Ride.Seat);
                        body.Position = pose.Position;
                        Face(player, pose.Forward.X, pose.Forward.Z);
                        break;
                    }
                    case RideKind.Seat:
                    {
                        SeatConfig config = park.Seats[player.Ride.RideId];
                        body.Position = config.Position;
                        Face(player, config.FacingX, config.FacingZ);
                        break;
                    }
                    case RideKind.FerrisWheel:
                    {
                        body.Position = ferrisWheel.SeatPosition(park.FerrisWheel, player.Ride.Seat);
                        Face(player, Fix64.Zero, -Fix64.One);
                        break;
                    }
                }
                body.Velocity = FixVec3.Zero;
                body.MoveVelocity = FixVec3.Zero;
                body.Grounded = false;
            }
        }

        // ---- 蹦床和喷泉（物理推进之后）-----------------------------------

        void ResolveTrampolinesAndFountains()
        {
            IReadOnlyList<FixTriggerEvent> triggerEvents = physics.TriggerEvents;
            for (int i = 0; i < triggerEvents.Count; i++)
            {
                FixTriggerEvent e = triggerEvents[i];
                int fountain = e.TriggerId - PartyParkLevel.FirstFountainTrigger;
                if (e.Kind != FixTriggerEventKind.Enter || fountain < 0 || fountain >= PartyParkLevel.Fountains.Length) continue;
                PartyPlayer who = GetPlayer(e.BodyId);
                if (who == null || who.Ride.Riding) continue;
                Emit(PartyEventKind.Fountain, e.BodyId, fountain, physics.GetBody(e.BodyId).Position);
            }

            for (int i = 0; i < players.Count; i++)
            {
                PartyPlayer player = players[i];
                FixBody body = physics.GetBody(player.Id);
                if (player.Ride.Riding || body.HeldBy != 0) continue;

                // 蹦床：这一帧刚落在蹦床面上才弹；按着跳（或刚按过）弹得更高，不按就越弹越低。
                if (body.Grounded && !player.WasGrounded)
                {
                    for (int t = 0; t < PartyParkLevel.Trampolines.Length; t++)
                    {
                        if (!physics.IsInside(PartyParkLevel.FirstTrampolineTrigger + t, player.Id)) continue;
                        bool jump = (player.PrevButtons & PartyInput.Jump) != 0 || player.JumpBuffer > 0;
                        Fix64 speed = Trampoline.Bounce(park.Trampoline, player.ImpactVelY, jump);
                        if (speed.Raw <= 0) break;
                        body.Velocity.Y = speed;
                        body.Grounded = false;
                        player.JumpBuffer = 0;
                        player.AirTicks = coyoteTicks + 1;
                        player.AirJumpsUsed = 0;
                        Emit(PartyEventKind.Bounce, player.Id, t, body.Position, ToMilli(speed));
                        break;
                    }
                }

                // 喷泉：在水柱里就被往上托。
                for (int f = 0; f < PartyParkLevel.Fountains.Length; f++)
                {
                    if (!physics.IsInside(PartyParkLevel.FirstFountainTrigger + f, player.Id)) continue;
                    if (body.Velocity.Y < park.FountainLift)
                    {
                        body.Velocity.Y = park.FountainLift;
                        body.Grounded = false;
                    }
                    break;
                }
            }
        }

        // ---- 存读 --------------------------------------------------------

        void SavePark(ByteWriter writer)
        {
            writer.WriteInt(WeatherLock);
            for (int i = 0; i < swings.Length; i++) swings[i].WriteTo(writer);
            coaster.WriteTo(writer);
            ferrisWheel.WriteTo(writer);
            for (int i = 0; i < seats.Length; i++) seats[i].WriteTo(writer);
            carryables.WriteTo(writer);
        }

        void LoadPark(ByteReader reader)
        {
            WeatherLock = reader.ReadInt();
            for (int i = 0; i < swings.Length; i++) swings[i].ReadFrom(reader);
            coaster.ReadFrom(reader);
            ferrisWheel.ReadFrom(reader);
            for (int i = 0; i < seats.Length; i++) seats[i].ReadFrom(reader);
            carryables.ReadFrom(reader);
        }
    }
}
