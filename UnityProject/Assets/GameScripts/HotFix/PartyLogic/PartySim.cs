using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>主城沙地竞技场的三种多人竞技轮换玩法。</summary>
    public enum PartyMiniGameMode : byte
    {
        CoinGrab = 0,
        CrownHold = 1,
        ColorTurf = 2
    }

    /// <summary>玩家每帧的输入：摇杆方向、几个按键、想做的表情。一共 4 个字节。</summary>
    public struct PartyInput
    {
        public const byte Jump = 1, Dash = 2, Grab = 4, Sprint = 8, GoHome = 16, Warp = 32, SwitchMode = 64, DriveSync = 128;
        public const byte AllButtons = Jump | Dash | Grab | Sprint | GoHome | Warp | SwitchMode | DriveSync;
        public const byte MaxEmote = 4;

        public sbyte X;
        public sbyte Z;
        public byte Buttons;
        /// <summary>0 表示不做表情，1~4 是表情编号。</summary>
        public byte Emote;

        public bool Has(byte button) => (Buttons & button) != 0;
    }

    public sealed class PartyInputCodec : IInputCodec<PartyInput>
    {
        public void Write(ByteWriter writer, in PartyInput input)
        {
            writer.WriteSByte(input.X);
            writer.WriteSByte(input.Z);
            writer.WriteByte(input.Buttons);
            writer.WriteByte(input.Emote);
        }

        /// <summary>服务端也用它解码，所以这里把所有值限制在合法范围内。</summary>
        public PartyInput Read(ByteReader reader)
        {
            sbyte x = reader.ReadSByte(), z = reader.ReadSByte();
            byte buttons = reader.ReadByte(), emote = reader.ReadByte();
            byte cleanButtons = (byte)(buttons & PartyInput.AllButtons);
            byte maxEmote = (cleanButtons & PartyInput.Warp) != 0 ? (byte)7 : PartyInput.MaxEmote;
            return new PartyInput
            {
                X = x == sbyte.MinValue ? (sbyte)-127 : x,
                Z = z == sbyte.MinValue ? (sbyte)-127 : z,
                Buttons = cleanButtons,
                Emote = emote > maxEmote ? (byte)0 : emote
            };
        }
    }

    public enum PartyPlayerState : byte
    {
        Normal = 0,
        /// <summary>冲刺撞击中。</summary>
        Dash = 1,
        /// <summary>被撞飞或被扔出去，暂时不能操作。</summary>
        Stunned = 2,
        Emote = 3,
        /// <summary>眩晕结束，正在爬起来。</summary>
        GetUp = 4,
        /// <summary>坐在游乐设施或椅子上（细节看 PartyPlayer.Ride）。身体位置由设施决定，不参与推挤。</summary>
        Riding = 5,
        /// <summary>在深水里游泳（浮在水面，按跳冲出水面）。</summary>
        Swimming = 6
    }

    public sealed class PartyPlayer
    {
        public int Id;
        public Fix64 FacingX, FacingZ = Fix64.One;
        public PartyPlayerState State;
        public int Timer;
        public int DashCooldown;
        public byte PrevButtons;
        public byte Emote;
        public int HeldTicks;
        public bool WasGrounded;
        /// <summary>离地多少帧了（站在地上为 0）。</summary>
        public int AirTicks;
        /// <summary>跳跃键还被记着多少帧。</summary>
        public int JumpBuffer;
        /// <summary>当前腾空周期已用空中二段跳次数（0 或 1）。</summary>
        public int AirJumpsUsed;
        /// <summary>是否在本局小游戏里。</summary>
        public bool InGame;
        /// <summary>本局得分。</summary>
        public int Score;
        /// <summary>进主城以来一共捡了多少金币。</summary>
        public int TotalCoins;
        /// <summary>正在坐哪个设施（种类、第几个、座位）。Kind 为 None 表示没在坐。</summary>
        public RideState Ride;
        /// <summary>滑梯 / 水滑梯上的进度（只在 Ride.Kind 是 Slide / WaterSlide 时有用）。</summary>
        public PathRide Slide;
        /// <summary>水里的状态：Land / Shallow / Swimming，以及冲出水面的剩余帧。</summary>
        public Water Water;
        /// <summary>这一帧物理推进前的垂直速度（蹦床算反弹用）。临时量，不进快照。</summary>
        public Fix64 ImpactVelY;
        /// <summary>7 号极速赛车岛驾驶同步期间保持免碰撞的剩余帧数。</summary>
        public int DrivingTicks;
    }

    public enum PartyGamePhase : byte
    {
        Idle = 0,
        Countdown = 1,
        Playing = 2,
        Results = 3
    }

    public struct PartyCoin
    {
        public int Id;
        public Fix64 X, Z;
    }

    public struct PartyRank
    {
        public int PlayerId;
        public int Score;
    }

    public enum PartyEventKind : byte
    {
        Jump, Land, Dash, Hit, Spring, Grab, Throw, Coin, Respawn, Emote, GameCountdown, GameStart, GameEnd, GameCancel,
        // ---- 游乐园（字段含义见 docs/park_logic_notes.md）----
        /// <summary>上车 / 坐下：A 玩家，B RideKind，C 设施号 × 100 + 座位号。</summary>
        RideEnter,
        /// <summary>下车 / 站起 / 滑到底 / 跳出秋千：A 玩家，B RideKind，C 设施号 × 100 + 座位号，Position 是放下的位置。</summary>
        RideExit,
        /// <summary>蹦床弹起：A 玩家，B 第几张蹦床，C 弹起速度（毫米/秒）。</summary>
        Bounce,
        /// <summary>进了喷泉：A 玩家，B 第几个喷泉。</summary>
        Fountain,
        /// <summary>入水：A 玩家，B 1 浅水 / 2 深水，C 入水时向下的速度（毫米/秒）。</summary>
        WaterEnter,
        /// <summary>出水（脚离开水面或走上岸）：A 玩家。</summary>
        WaterExit,
        /// <summary>游泳时按跳冲出水面：A 玩家。</summary>
        WaterLeap,
        /// <summary>拿到饮料 / 商品：A 玩家，B 物品 Id，C CarryKind × 100 + 外观。</summary>
        ItemGet,
        /// <summary>商品放到收银台：A 玩家，B 物品 Id，C CarryKind × 100 + 外观。</summary>
        ItemCheckout,
        /// <summary>把手上的东西扔掉：A 玩家，B 物品 Id，C CarryKind × 100 + 外观。</summary>
        ItemDrop,
        /// <summary>物品到期消失：A 拿着它的玩家，B 物品 Id，C CarryKind × 100 + 外观。</summary>
        ItemExpire,
        /// <summary>推了秋千一下：A 推的人，B 第几个秋千。</summary>
        SwingPush,
        /// <summary>过山车关门出站 / 回站开门：A 过山车号（现在只有 0）。</summary>
        CoasterDepart, CoasterArrive,
        /// <summary>传送回 6 号梦幻家园岛：A 玩家。</summary>
        HomeTeleport,
        /// <summary>竞技场切换玩法：A 切换者(0为自动轮换)，B PartyMiniGameMode。</summary>
        ModeChanged,
        /// <summary>皇冠争夺战捡起或抢走皇冠：A 新持有者(0为掉落)，B 原持有者。</summary>
        CrownPickup,
        /// <summary>皇冠争夺战每秒持有得分：A 持有者，B 当前积分。</summary>
        CrownPoint,
        /// <summary>彩虹抢地盘翻砖占领：A 占领者，B 地块序号(0..24)，C 原占领者。</summary>
        TurfFlip,
        /// <summary>7 号赛跑田径岛踩到加速带：A 玩家，B 加速带索引。</summary>
        SpeedBoost
    }

    /// <summary>这一帧发生的事，只给表现层播特效和音效用，不影响逻辑，也不进快照。</summary>
    public struct PartyEvent
    {
        public PartyEventKind Kind;
        public int A, B;
        /// <summary>第三个参数（只有游乐园的事件用）。</summary>
        public int C;
        public FixVec3 Position;
    }

    /// <summary>可调的玩法数值。客户端和服务端必须用同一份。</summary>
    [Serializable]
    /// <summary>
    /// 一局小游戏的流程参数（默认值来自 PartyConfig；--fast-rounds 和测试可以覆盖单个字段）。
    /// </summary>
    public sealed class PartyRules
    {
        public int TickRate = 30;
        public int CountdownTicks;
        public int PlayTicks;
        public int ResultTicks;
        public int IdleCooldownTicks;
        public int MinPlayersToStart;
        public int MaxCoins;
        public int CoinSpawnInterval;
        public bool RotateModes = true;
        public PartyMiniGameMode InitialMode = PartyMiniGameMode.CoinGrab;

        public PartyRules() : this(PartyConfig.Default) { }

        public PartyRules(PartyConfig config)
        {
            CountdownTicks = config.CountdownFrames;
            PlayTicks = config.PlayFrames;
            ResultTicks = config.ResultFrames;
            IdleCooldownTicks = config.IdleCooldownFrames;
            MinPlayersToStart = config.MinPlayers;
            MaxCoins = config.MaxCoins;
            CoinSpawnInterval = config.CoinSpawnIntervalFrames;
        }
    }

    /// <summary>
    /// 派对小岛的世界规则：角色的走、跑、跳、冲刺撞击、抓举投掷、表情；
    /// 弹跳垫、传送带、移动平台、可推的箱子和球、掉出去重生；以及“抢金币”小游戏的整个流程。
    /// 客户端和服务端跑同一份代码，只用定点数和整数。
    /// </summary>
    public sealed partial class PartySim : ISimulation<PartyInput>
    {
        static Fix64 F(int n, int d = 1) => Fix64.FromRatio(n, d);
        static Fix64 Mmps(int mmps) => Fix64.FromRatio(mmps, 1000);

        static readonly Fix64 Axis = F(127);
        static readonly Fix64 GrabRange = F(195, 100);
        static readonly Fix64 ThrowForward = F(21, 2);
        static readonly Fix64 ThrowUp = F(33, 5);
        static readonly Fix64 CoinReach = F(9, 10);
        static readonly Fix64 KnockFriction = F(1, 5);
        const int EmoteTicks = 75, MaxHeldTicks = 75;

        readonly PartyConfig config;
        readonly PartyRules rules;
        // 可调玩法与节奏数值来自 PartyConfig（配置表）；基础交互常量见上方字段：
        readonly Fix64 WalkSpeed, SprintSpeed, CarrySpeed, DashSpeed, JumpSpeed, SpringSpeed;
        readonly Fix64 KnockForward, KnockUp;
        readonly int dashTicks, stunTicks, thrownStunTicks, getUpTicks, coyoteTicks, jumpBufferTicks;
        /// <summary>冲刺冷却（帧）。界面用它画冷却指示。</summary>
        public int DashCooldownTicks => config.DashCooldownFrames;
        /// <summary>眩晕结束后的起身时间（帧），这段时间还不能动。</summary>
        public int GetUpTicks => getUpTicks;

        readonly Fix64 dt;
        readonly FixPhysicsWorld physics;
        readonly List<PartyPlayer> players = new List<PartyPlayer>();
        readonly List<PartyCoin> coins = new List<PartyCoin>();
        readonly List<PartyRank> ranking = new List<PartyRank>();
        readonly List<PartyEvent> events = new List<PartyEvent>();
        uint rng = 0x9E3779B9;
        int nextCoinId = 1;

        public const int TurfCols = 5, TurfRows = 5, TurfCount = 25;
        readonly int[] turfOwners = new int[TurfCount];
        int crownScoreTick, crownStealCooldown;

        public PartySim(PartyRules rules = null, PartyConfig config = null)
        {
            this.config = config ?? PartyConfig.Default;
            this.rules = rules ?? new PartyRules(this.config);
            CurrentMode = this.rules.InitialMode;
            CrownX = F(9);
            CrownZ = F(-7);
            dt = Fix64.FromRatio(1, this.rules.TickRate);
            PartyConfig c = this.config;
            WalkSpeed = Mmps(c.WalkSpeedMmps);
            SprintSpeed = Mmps(c.RunSpeedMmps);
            CarrySpeed = Mmps(c.CarrySpeedMmps);
            DashSpeed = Mmps(c.DashSpeedMmps);
            JumpSpeed = Mmps(c.JumpSpeedMmps);
            SpringSpeed = Mmps(c.SpringSpeedMmps);
            KnockForward = Mmps(c.KnockForwardMmps);
            KnockUp = Mmps(c.KnockUpMmps);
            dashTicks = c.DashFrames;
            stunTicks = c.StunFrames;
            thrownStunTicks = c.ThrownStunFrames;
            getUpTicks = c.GetupFrames;
            coyoteTicks = c.CoyoteFrames;
            jumpBufferTicks = c.JumpBufferFrames;
            physics = PartyLevel.CreateWorld(c);
            gravityStep = Mmps(c.GravityMmps2) * dt;
            InitPark(c);
        }

        public PartyRules Rules => rules;
        /// <summary>这份世界用的数值配置（加入房间时校验它的哈希）。</summary>
        public PartyConfig Config => config;
        public FixPhysicsWorld Physics => physics;
        public IReadOnlyList<PartyPlayer> Players => players;
        public IReadOnlyList<PartyCoin> Coins => coins;
        /// <summary>上一局的排名（结算阶段有效）。</summary>
        public IReadOnlyList<PartyRank> Ranking => ranking;
        /// <summary>最近一帧发生的事。</summary>
        public IReadOnlyList<PartyEvent> Events => events;
        public int Frame { get; private set; }
        public PartyGamePhase Phase { get; private set; }
        public int PhaseTimer { get; private set; }
        public int RoundsCompleted { get; private set; }
        public PartyMiniGameMode CurrentMode { get; private set; }
        public int CrownHolderId { get; private set; }
        public Fix64 CrownX { get; private set; }
        public Fix64 CrownZ { get; private set; }

        public int GetTurfOwner(int index) => (index >= 0 && index < TurfCount) ? turfOwners[index] : 0;

        public static void GetTurfTileCenter(int index, out Fix64 cx, out Fix64 cz)
        {
            int col = index % TurfCols;
            int row = index / TurfCols;
            cx = F(5 + col * 2);
            cz = F(-11 + row * 2);
        }

        int IndexOf(int playerId)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Id == playerId) return i;
            return -1;
        }

        public PartyPlayer GetPlayer(int playerId)
        {
            int index = IndexOf(playerId);
            return index >= 0 ? players[index] : null;
        }

        public int CountInArena()
        {
            int count = 0;
            for (int i = 0; i < players.Count; i++)
                if (physics.IsInside(PartyLevel.ArenaTrigger, players[i].Id)) count++;
            return count;
        }

        void Emit(PartyEventKind kind, int a, int b, FixVec3 position, int c = 0) =>
            events.Add(new PartyEvent { Kind = kind, A = a, B = b, C = c, Position = position });

        // ---- 进出 --------------------------------------------------------

        public void OnPlayerJoined(int playerId)
        {
            if (playerId <= 0 || playerId >= PartyLevel.FirstPropId || IndexOf(playerId) >= 0) return;
            FixBody body = physics.AddBody(playerId, SpawnPoint(playerId), PartyLevel.CharacterRadius, PartyLevel.CharacterHeight);
            body.GroundFriction = KnockFriction;
            int index = 0;
            while (index < players.Count && players[index].Id < playerId) index++;
            players.Insert(index, new PartyPlayer { Id = playerId });
        }

        public void OnPlayerLeft(int playerId)
        {
            int index = IndexOf(playerId);
            if (index < 0) return;
            if (CrownHolderId == playerId)
            {
                FixBody leftBody = physics.GetBody(playerId);
                DropCrownAt(leftBody != null ? leftBody.Position : new FixVec3(CrownX, Fix64.Zero, CrownZ), playerId);
            }
            ParkOnPlayerLeft(players[index]);
            physics.RemoveBody(playerId);
            players.RemoveAt(index);
        }

        static FixVec3 SpawnPoint(int playerId)
        {
            FixVec3 p = PartyLevel.Spawns[playerId % PartyLevel.Spawns.Length];
            return new FixVec3(p.X, p.Y + F(1, 2), p.Z);
        }

        // ---- 每帧 --------------------------------------------------------

        public void Step(int frame, IReadOnlyList<PlayerInput<PartyInput>> inputs)
        {
            events.Clear();
            Frame = frame;

            StepFacilities();

            for (int i = 0; i < inputs.Count; i++)
            {
                PartyPlayer player = GetPlayer(inputs[i].PlayerId);
                FixBody body = physics.GetBody(inputs[i].PlayerId);
                if (player == null || body == null) continue;
                if (player.Ride.Riding) ControlRide(player, body, inputs[i].Input);
                else
                {
                    Control(player, body, inputs[i].Input);
                    TryAutoBoard(player, body);
                }
            }

            StepSwings();
            PlaceRiders();
            for (int i = 0; i < players.Count; i++) players[i].ImpactVelY = physics.GetBody(players[i].Id).Velocity.Y;

            physics.Step(dt);

            ResolveDashHits();
            ResolveSprings();
            ResolveTrampolinesAndFountains();
            ResolveFalls();

            for (int i = 0; i < players.Count; i++)
            {
                FixBody body = physics.GetBody(players[i].Id);
                if (players[i].Ride.Riding)
                {
                    players[i].WasGrounded = false;
                    players[i].AirTicks = Math.Min(players[i].AirTicks + 1, 10000);
                    players[i].AirJumpsUsed = 0;
                    continue;
                }
                if (body.Grounded && !players[i].WasGrounded && body.HeldBy == 0) Emit(PartyEventKind.Land, players[i].Id, 0, body.Position);
                players[i].WasGrounded = body.Grounded;
                players[i].AirTicks = body.Grounded ? 0 : Math.Min(players[i].AirTicks + 1, 10000);
                if (body.Grounded) players[i].AirJumpsUsed = 0;
            }

            UpdateGame();
        }

        void Control(PartyPlayer player, FixBody body, PartyInput input)
        {
            byte pressed = (byte)(input.Buttons & ~player.PrevButtons);
            player.PrevButtons = input.Buttons;
            if (player.DashCooldown > 0) player.DashCooldown--;
            if (player.DrivingTicks > 0)
            {
                if (--player.DrivingTicks == 0 && !player.Ride.Riding)
                    body.NoCollide = false;
            }
            if ((pressed & PartyInput.Jump) != 0) player.JumpBuffer = jumpBufferTicks;
            else if (player.JumpBuffer > 0) player.JumpBuffer--;

            if (body.HeldBy != 0)
            {
                body.MoveVelocity = FixVec3.Zero;
                if (++player.HeldTicks > MaxHeldTicks)
                {
                    physics.Release(body.HeldBy);
                    body.Velocity = new FixVec3(Fix64.Zero, F(5), Fix64.Zero);
                }
                return;
            }
            player.HeldTicks = 0;

            if ((pressed & PartyInput.SwitchMode) != 0 && Phase == PartyGamePhase.Idle && body.HeldBy == 0 && !player.Ride.Riding)
            {
                CurrentMode = (PartyMiniGameMode)(((int)CurrentMode + 1) % 3);
                FixVec3 arenaCenter = (PartyLevel.ArenaArea.Min + PartyLevel.ArenaArea.Max) * Fix64.Half;
                Emit(PartyEventKind.ModeChanged, player.Id, (int)CurrentMode, arenaCenter);
            }

            // 一键回到 6 号「梦幻家园」岛（小游戏中或被抓住/骑乘时忽略，保持公平）
            if ((pressed & PartyInput.GoHome) != 0 && !player.InGame && !player.Ride.Riding && body.HeldBy == 0 &&
                (player.State == PartyPlayerState.Normal || player.State == PartyPlayerState.Swimming || player.State == PartyPlayerState.Emote))
            {
                body.Position = PartyArchipelagoLevel.HomeSpawnPoint(player.Id);
                body.Velocity = FixVec3.Zero;
                body.MoveVelocity = FixVec3.Zero;
                player.State = PartyPlayerState.Normal;
                player.Emote = 0;
                player.Water = default(Water);
                if (player.DrivingTicks > 0)
                {
                    player.DrivingTicks = 0;
                    if (!player.Ride.Riding) body.NoCollide = false;
                }
                player.FacingX = Fix64.One;
                player.FacingZ = Fix64.Zero;
                Emit(PartyEventKind.HomeTeleport, player.Id, 6, body.Position);
                return;
            }

            // 7 号岛真实赛车驾驶态下的确定性位置同步（仅在 7 号岛范围且未入小游戏/未乘坐游乐设施时生效）
            if (input.Has(PartyInput.DriveSync) && !player.InGame && !player.Ride.Riding && body.HeldBy == 0 &&
                PartyArchipelagoLevel.IsInDriveIsland(body.Position))
            {
                PartyArchipelagoLevel.DecodeDriveSyncXZ(input.X, input.Z, out Fix64 dx, out Fix64 dz);
                body.Position = new FixVec3(dx, Fix64.Zero, dz);
                body.Velocity = FixVec3.Zero;
                body.MoveVelocity = FixVec3.Zero;
                body.Grounded = true;
                body.NoCollide = true;
                player.DrivingTicks = 18;
                player.State = PartyPlayerState.Normal;
                player.Emote = 0;
                player.Water = default(Water);
                return;
            }

            // 全岛大地图 1~7 号岛确定性彩虹传送（同样受小游戏 / 骑乘 / 被抓举公平保护）
            if ((pressed & PartyInput.Warp) != 0 && input.Emote >= 1 && input.Emote <= 7 && !player.InGame && !player.Ride.Riding && body.HeldBy == 0 &&
                (player.State == PartyPlayerState.Normal || player.State == PartyPlayerState.Swimming || player.State == PartyPlayerState.Emote))
            {
                int slot = player.Id & 0x7FFFFFFF;
                FixVec3 dest;
                switch (input.Emote)
                {
                    case 1: dest = SpawnPoint(player.Id); break;
                    case 2: dest = PartyParkLevel.RespawnPoint; break;
                    case 3: dest = PartyArchipelagoLevel.WestSpawns[slot % PartyArchipelagoLevel.WestSpawns.Length]; break;
                    case 4: dest = PartyArchipelagoLevel.NorthSpawns[slot % PartyArchipelagoLevel.NorthSpawns.Length]; break;
                    case 5: dest = PartyArchipelagoLevel.SouthSpawns[slot % PartyArchipelagoLevel.SouthSpawns.Length]; break;
                    case 6: dest = PartyArchipelagoLevel.HomeSpawnPoint(player.Id); break;
                    default: dest = PartyArchipelagoLevel.DriveSpawns[(player.Id > 0 ? player.Id - 1 : 0) % PartyArchipelagoLevel.DriveSpawns.Length]; break;
                }
                body.Position = dest;
                body.Velocity = FixVec3.Zero;
                body.MoveVelocity = FixVec3.Zero;
                player.State = PartyPlayerState.Normal;
                player.Emote = 0;
                player.Water = default(Water);
                if (player.DrivingTicks > 0)
                {
                    player.DrivingTicks = 0;
                    if (!player.Ride.Riding) body.NoCollide = false;
                }
                player.FacingX = Fix64.One;
                player.FacingZ = Fix64.Zero;
                Emit(PartyEventKind.HomeTeleport, player.Id, input.Emote, body.Position);
                return;
            }

            // 水：浅水减速，深水浮起来（眩晕着掉进去也会浮）。
            bool canAct = player.State == PartyPlayerState.Normal || player.State == PartyPlayerState.Swimming || player.State == PartyPlayerState.Emote;
            WaterState water = StepWater(player, body, canAct && (pressed & PartyInput.Jump) != 0);
            bool swimming = water == WaterState.Swimming;

            switch (player.State)
            {
                case PartyPlayerState.Stunned:
                    body.MoveVelocity = FixVec3.Zero;
                    if (--player.Timer <= 0 && (body.Grounded || swimming))
                    {
                        player.State = PartyPlayerState.GetUp;
                        player.Timer = getUpTicks;
                    }
                    return;
                case PartyPlayerState.GetUp:
                    body.MoveVelocity = FixVec3.Zero;
                    if (--player.Timer <= 0) player.State = PartyPlayerState.Normal;
                    return;
                case PartyPlayerState.Dash:
                    body.MoveVelocity = new FixVec3(player.FacingX * DashSpeed, Fix64.Zero, player.FacingZ * DashSpeed);
                    if (!body.Grounded && body.Velocity.Y.Raw < 0) body.Velocity.Y = Fix64.Zero;
                    if (--player.Timer <= 0) player.State = PartyPlayerState.Normal;
                    return;
                case PartyPlayerState.Emote:
                    body.MoveVelocity = FixVec3.Zero;
                    bool wantsOut = input.X != 0 || input.Z != 0 || (pressed & (PartyInput.Jump | PartyInput.Dash | PartyInput.Grab)) != 0;
                    if (--player.Timer > 0 && !wantsOut) return;
                    player.State = PartyPlayerState.Normal;
                    player.Emote = 0;
                    break;
            }

            if (swimming)
            {
                player.State = PartyPlayerState.Swimming;
                player.Emote = 0;
                player.JumpBuffer = 0;
                player.AirJumpsUsed = 0;
                if (body.Carrying != 0) physics.Release(player.Id);
            }
            else if (player.State == PartyPlayerState.Swimming) player.State = PartyPlayerState.Normal;

            var direction = new FixVec3(Fix64.FromInt(input.X) / Axis, Fix64.Zero, Fix64.FromInt(input.Z) / Axis);
            bool moving = input.X != 0 || input.Z != 0;
            if (direction.SqrMagnitude > Fix64.One) direction = direction.Normalized;
            if (moving)
            {
                FixVec3 facing = direction.Normalized;
                if (facing.X.Raw != 0 || facing.Z.Raw != 0)
                {
                    player.FacingX = facing.X;
                    player.FacingZ = facing.Z;
                }
            }
            bool carrying = body.Carrying != 0;
            Fix64 speed = carrying ? CarrySpeed : (input.Has(PartyInput.Sprint) ? SprintSpeed : WalkSpeed);
            speed = Water.MoveSpeed(park.Water, water, speed);
            body.MoveVelocity = direction * speed;

            // 山洞里顶太低（物理没有天花板），不让起跳。
            if (physics.IsInside(PartyParkLevel.CaveLowCeilingTrigger, player.Id)) player.JumpBuffer = 0;
            bool canJump = !swimming && (body.Grounded || (player.AirTicks <= coyoteTicks && body.Velocity.Y.Raw <= 0));
            bool canDoubleJump = !swimming && !canJump && player.AirJumpsUsed < 1 && player.AirTicks > 0;
            if (player.JumpBuffer > 0 && (canJump || canDoubleJump))
            {
                player.JumpBuffer = 0;
                player.AirTicks = coyoteTicks + 1;
                if (canDoubleJump)
                {
                    player.AirJumpsUsed++;
                    body.Velocity.Y = JumpSpeed * F(108, 100);
                    if (moving)
                    {
                        FixVec3 dirNorm = direction.Normalized;
                        if (dirNorm.X.Raw != 0 || dirNorm.Z.Raw != 0)
                        {
                            Fix64 boostSpd = carrying ? CarrySpeed : (input.Has(PartyInput.Sprint) ? SprintSpeed : WalkSpeed);
                            body.MoveVelocity = new FixVec3(dirNorm.X * boostSpd, Fix64.Zero, dirNorm.Z * boostSpd);
                            player.FacingX = dirNorm.X;
                            player.FacingZ = dirNorm.Z;
                        }
                    }
                    Emit(PartyEventKind.Jump, player.Id, 1, body.Position);
                }
                else
                {
                    body.Velocity.Y = JumpSpeed;
                    Emit(PartyEventKind.Jump, player.Id, 0, body.Position);
                }
                body.Grounded = false;
            }

            var forward = new FixVec3(player.FacingX, Fix64.Zero, player.FacingZ);
            if ((pressed & PartyInput.Grab) != 0)
            {
                if (swimming) return;
                if (carrying)
                {
                    int thrown = physics.Throw(player.Id, new FixVec3(forward.X * ThrowForward, ThrowUp, forward.Z * ThrowForward));
                    PartyPlayer victim = GetPlayer(thrown);
                    if (victim != null)
                    {
                        victim.State = PartyPlayerState.Stunned;
                        victim.Timer = thrownStunTicks;
                        victim.Emote = 0;
                    }
                    if (thrown != 0) Emit(PartyEventKind.Throw, player.Id, thrown, body.Position);
                }
                else
                {
                    // 手上拿着饮料或商品时不能再抓别的；在摩天轮登乘区优先上车；身边没有可抓的东西时，抓举键就是互动键。
                    int item = carryables.HeldBy(player.Id);
                    if (item == 0 && TryBoardFerrisWheel(player, body)) return;
                    int target = item != 0 ? 0 : physics.FindGrabTarget(player.Id, forward, GrabRange);
                    if (target == 0) Interact(player, body, item);
                    else if (physics.Grab(player.Id, target))
                    {
                        PartyPlayer grabbed = GetPlayer(target);
                        if (grabbed != null)
                        {
                            grabbed.State = PartyPlayerState.Normal;
                            grabbed.Emote = 0;
                            grabbed.HeldTicks = 0;
                            grabbed.AirJumpsUsed = 0;
                            if (Phase == PartyGamePhase.Playing && CurrentMode == PartyMiniGameMode.CrownHold && CrownHolderId == target)
                            {
                                if (player.InGame) TransferCrown(player.Id, target, body.Position);
                                else DropCrownAt(body.Position, target);
                            }
                        }
                        Emit(PartyEventKind.Grab, player.Id, target, body.Position);
                    }
                }
                return;
            }

            if ((pressed & PartyInput.Dash) != 0 && player.DashCooldown == 0 && !carrying && !swimming)
            {
                player.State = PartyPlayerState.Dash;
                player.Timer = dashTicks;
                player.DashCooldown = DashCooldownTicks;
                body.MoveVelocity = new FixVec3(player.FacingX * DashSpeed, Fix64.Zero, player.FacingZ * DashSpeed);
                if (!body.Grounded && body.Velocity.Y.Raw < 0) body.Velocity.Y = Fix64.Zero;
                Emit(PartyEventKind.Dash, player.Id, 0, body.Position);
                return;
            }

            if (input.Emote != 0 && !moving && body.Grounded && !carrying && player.State == PartyPlayerState.Normal)
            {
                player.State = PartyPlayerState.Emote;
                player.Emote = input.Emote;
                player.Timer = EmoteTicks;
                Emit(PartyEventKind.Emote, player.Id, input.Emote, body.Position);
            }
        }

        void ResolveDashHits()
        {
            IReadOnlyList<FixContact> contacts = physics.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                PartyPlayer a = GetPlayer(contacts[i].BodyA), b = GetPlayer(contacts[i].BodyB);
                if (a == null || b == null) continue;
                if (a.State == PartyPlayerState.Dash && b.State != PartyPlayerState.Dash) Knock(a, b);
                else if (b.State == PartyPlayerState.Dash && a.State != PartyPlayerState.Dash) Knock(b, a);
            }
        }

        void Knock(PartyPlayer attacker, PartyPlayer victim)
        {
            FixBody body = physics.GetBody(victim.Id);
            if (body == null || body.HeldBy != 0) return;
            if (body.Carrying != 0) physics.Release(victim.Id);
            body.Velocity = new FixVec3(attacker.FacingX * KnockForward, KnockUp, attacker.FacingZ * KnockForward);
            body.Grounded = false;
            victim.State = PartyPlayerState.Stunned;
            victim.Timer = stunTicks;
            victim.Emote = 0;
            if (Phase == PartyGamePhase.Playing && CurrentMode == PartyMiniGameMode.CrownHold && CrownHolderId == victim.Id)
            {
                if (attacker.InGame) TransferCrown(attacker.Id, victim.Id, body.Position);
                else DropCrownAt(body.Position, victim.Id);
            }
            attacker.State = PartyPlayerState.Normal;
            attacker.Timer = 0;
            Emit(PartyEventKind.Hit, attacker.Id, victim.Id, body.Position);
        }

        void ResolveSprings()
        {
            IReadOnlyList<FixTriggerEvent> triggerEvents = physics.TriggerEvents;
            for (int i = 0; i < triggerEvents.Count; i++)
            {
                FixTriggerEvent e = triggerEvents[i];
                if (e.Kind == FixTriggerEventKind.Exit || e.TriggerId < PartyLevel.FirstSpringTrigger ||
                    e.TriggerId >= PartyLevel.FirstSpringTrigger + PartyLevel.Springs.Length) continue;
                FixBody body = physics.GetBody(e.BodyId);
                if (body == null || body.HeldBy != 0 || body.NoCollide || body.Velocity.Y.Raw > 0) continue;
                body.Velocity.Y = SpringSpeed;
                body.Grounded = false;
                PartyPlayer sprungPlayer = GetPlayer(e.BodyId);
                if (sprungPlayer != null) sprungPlayer.AirJumpsUsed = 0;
                Emit(PartyEventKind.Spring, e.BodyId, e.TriggerId - PartyLevel.FirstSpringTrigger, body.Position);
            }
        }

        void ResolveFalls()
        {
            IReadOnlyList<FixBody> bodies = physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody body = bodies[i];
                if (body.Position.Y > PartyLevel.KillY || body.HeldBy != 0 || body.NoCollide) continue;
                if (body.Carrying != 0) physics.Release(body.Id);
                PartyPlayer player = GetPlayer(body.Id);
                if (player != null)
                {
                    // 掉进海里：先判西侧海滨岛与北侧天空岛，否则落点离主城还是游乐园近就回哪个岛。
                    if (PartyArchipelagoLevel.TryGetExpansionRespawn(body.Position, body.Id, out FixVec3 expSpawn))
                        body.Position = expSpawn;
                    else
                        body.Position = PartyParkLevel.RespawnInPark(body.Position) ? ParkSpawnPoint(body.Id) : SpawnPoint(body.Id);
                    player.Water = default(Water);
                    player.State = PartyPlayerState.Normal;
                    player.Timer = 0;
                    player.Emote = 0;
                    player.AirJumpsUsed = 0;
                }
                else if (PartyLevel.TryGetProp(body.Id, out PartyPropSpawn prop))
                {
                    body.Position = new FixVec3(prop.Position.X, prop.Position.Y + F(2), prop.Position.Z);
                }
                body.Velocity = FixVec3.Zero;
                body.MoveVelocity = FixVec3.Zero;
                Emit(PartyEventKind.Respawn, body.Id, 0, body.Position);
            }
        }

        // ---- 小游戏：抢金币 ----------------------------------------------

        uint NextRandom()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return rng;
        }

        void UpdateGame()
        {
            FixVec3 center = (PartyLevel.ArenaArea.Min + PartyLevel.ArenaArea.Max) * Fix64.Half;
            switch (Phase)
            {
                case PartyGamePhase.Idle:
                    if (PhaseTimer > 0) { PhaseTimer--; break; }
                    if (CountInArena() >= rules.MinPlayersToStart)
                    {
                        Phase = PartyGamePhase.Countdown;
                        PhaseTimer = rules.CountdownTicks;
                        Emit(PartyEventKind.GameCountdown, 0, 0, center);
                    }
                    break;

                case PartyGamePhase.Countdown:
                    if (CountInArena() < rules.MinPlayersToStart)
                    {
                        Phase = PartyGamePhase.Idle;
                        PhaseTimer = 0;
                        Emit(PartyEventKind.GameCancel, 0, 0, center);
                        break;
                    }
                    if (--PhaseTimer > 0) break;
                    Phase = PartyGamePhase.Playing;
                    PhaseTimer = rules.PlayTicks;
                    coins.Clear();
                    ranking.Clear();
                    CrownHolderId = 0;
                    CrownX = F(9);
                    CrownZ = F(-7);
                    crownScoreTick = 0;
                    crownStealCooldown = 0;
                    Array.Clear(turfOwners, 0, TurfCount);
                    for (int i = 0; i < players.Count; i++)
                    {
                        players[i].InGame = physics.IsInside(PartyLevel.ArenaTrigger, players[i].Id);
                        players[i].Score = 0;
                    }
                    Emit(PartyEventKind.GameStart, 0, (int)CurrentMode, center);
                    break;

                case PartyGamePhase.Playing:
                    for (int i = 0; i < players.Count; i++)
                    {
                        PartyPlayer p = players[i];
                        if (p.InGame || p.Ride.Riding) continue;
                        FixBody b = physics.GetBody(p.Id);
                        if (b != null && b.HeldBy == 0 && physics.IsInside(PartyLevel.ArenaTrigger, p.Id))
                        {
                            p.InGame = true;
                            p.Score = 0;
                        }
                    }
                    if (CurrentMode == PartyMiniGameMode.CoinGrab)
                    {
                        if (coins.Count < rules.MaxCoins && PhaseTimer % rules.CoinSpawnInterval == 0) SpawnCoin();
                        CollectCoins();
                    }
                    else if (CurrentMode == PartyMiniGameMode.CrownHold)
                    {
                        UpdateCrownHold();
                    }
                    else if (CurrentMode == PartyMiniGameMode.ColorTurf)
                    {
                        UpdateColorTurf();
                    }
                    if (--PhaseTimer > 0) break;
                    Phase = PartyGamePhase.Results;
                    PhaseTimer = rules.ResultTicks;
                    coins.Clear();
                    CrownHolderId = 0;
                    if (CurrentMode == PartyMiniGameMode.ColorTurf)
                    {
                        for (int i = 0; i < players.Count; i++)
                        {
                            PartyPlayer p = players[i];
                            if (p.InGame && p.Score > 0) p.TotalCoins += Math.Max(1, p.Score / 2);
                        }
                    }
                    BuildRanking();
                    if (CurrentMode == PartyMiniGameMode.ColorTurf && ranking.Count > 0 && ranking[0].Score > 0)
                    {
                        PartyPlayer top = GetPlayer(ranking[0].PlayerId);
                        if (top != null) top.TotalCoins += 3;
                    }
                    RoundsCompleted++;
                    Emit(PartyEventKind.GameEnd, ranking.Count > 0 ? ranking[0].PlayerId : 0, (int)CurrentMode, center);
                    break;

                case PartyGamePhase.Results:
                    if (--PhaseTimer > 0) break;
                    Phase = PartyGamePhase.Idle;
                    PhaseTimer = rules.IdleCooldownTicks;
                    Array.Clear(turfOwners, 0, TurfCount);
                    for (int i = 0; i < players.Count; i++) players[i].InGame = false;
                    if (rules.RotateModes)
                    {
                        CurrentMode = (PartyMiniGameMode)(((int)CurrentMode + 1) % 3);
                        Emit(PartyEventKind.ModeChanged, 0, (int)CurrentMode, center);
                    }
                    break;
            }
        }

        void DropCrownAt(FixVec3 pos, int prevHolder)
        {
            Fix64 cx = pos.X < F(5) ? F(5) : (pos.X > F(13) ? F(13) : pos.X);
            Fix64 cz = pos.Z < F(-11) ? F(-11) : (pos.Z > F(-3) ? F(-3) : pos.Z);
            CrownHolderId = 0;
            CrownX = cx;
            CrownZ = cz;
            crownScoreTick = 0;
            crownStealCooldown = 20;
            Emit(PartyEventKind.CrownPickup, 0, prevHolder, new FixVec3(cx, Fix64.One, cz));
        }

        void TransferCrown(int newHolderId, int prevHolderId, FixVec3 pos)
        {
            CrownHolderId = newHolderId;
            CrownX = pos.X;
            CrownZ = pos.Z;
            crownScoreTick = 0;
            crownStealCooldown = 20;
            Emit(PartyEventKind.CrownPickup, newHolderId, prevHolderId, new FixVec3(pos.X, pos.Y + F(2), pos.Z));
        }

        void UpdateCrownHold()
        {
            if (crownStealCooldown > 0) crownStealCooldown--;
            if (CrownHolderId != 0)
            {
                PartyPlayer holder = GetPlayer(CrownHolderId);
                FixBody hb = physics.GetBody(CrownHolderId);
                bool invalid = holder == null || hb == null || !holder.InGame || holder.State == PartyPlayerState.Stunned ||
                    holder.Ride.Riding || hb.HeldBy != 0 ||
                    hb.Position.X < F(3) || hb.Position.X > F(15) || hb.Position.Z < F(-13) || hb.Position.Z > F(-1) ||
                    hb.Position.Y < -Fix64.One || hb.Position.Y > F(5);
                if (invalid)
                {
                    DropCrownAt(hb != null ? hb.Position : new FixVec3(CrownX, Fix64.Zero, CrownZ), CrownHolderId);
                    return;
                }
                CrownX = hb.Position.X;
                CrownZ = hb.Position.Z;
                if (++crownScoreTick >= rules.TickRate)
                {
                    crownScoreTick = 0;
                    holder.Score++;
                    holder.TotalCoins++;
                    Emit(PartyEventKind.CrownPoint, holder.Id, holder.Score, new FixVec3(hb.Position.X, hb.Position.Y + F(2), hb.Position.Z));
                }
                return;
            }
            if (crownStealCooldown > 0) return;
            Fix64 bestDist = F(12, 10) * F(12, 10);
            int picker = 0;
            FixVec3 pickPos = FixVec3.Zero;
            for (int i = 0; i < players.Count; i++)
            {
                PartyPlayer p = players[i];
                if (!p.InGame || p.State == PartyPlayerState.Stunned || p.Ride.Riding) continue;
                FixBody b = physics.GetBody(p.Id);
                if (b == null || b.HeldBy != 0 || b.Position.Y > F(2) || b.Position.Y < -Fix64.One) continue;
                Fix64 dx = b.Position.X - CrownX, dz = b.Position.Z - CrownZ;
                Fix64 d = dx * dx + dz * dz;
                if (d <= bestDist)
                {
                    bestDist = d;
                    picker = p.Id;
                    pickPos = b.Position;
                }
            }
            if (picker != 0) TransferCrown(picker, 0, pickPos);
        }

        void UpdateColorTurf()
        {
            for (int i = 0; i < players.Count; i++)
            {
                PartyPlayer p = players[i];
                if (!p.InGame || p.State == PartyPlayerState.Stunned || p.Ride.Riding) continue;
                FixBody b = physics.GetBody(p.Id);
                if (b == null || b.HeldBy != 0 || b.Position.Y > F(2) || b.Position.Y < -Fix64.One) continue;
                if (b.Position.X < F(4) || b.Position.X >= F(14) || b.Position.Z < F(-12) || b.Position.Z >= F(-2)) continue;
                int col = ((b.Position.X - F(4)) / F(2)).ToIntFloor();
                int row = ((b.Position.Z - F(-12)) / F(2)).ToIntFloor();
                if (col < 0) col = 0; else if (col >= TurfCols) col = TurfCols - 1;
                if (row < 0) row = 0; else if (row >= TurfRows) row = TurfRows - 1;
                int idx = row * TurfCols + col;
                if (turfOwners[idx] != p.Id)
                {
                    int prev = turfOwners[idx];
                    turfOwners[idx] = p.Id;
                    GetTurfTileCenter(idx, out Fix64 cx, out Fix64 cz);
                    Emit(PartyEventKind.TurfFlip, p.Id, idx, new FixVec3(cx, Fix64.Zero, cz), prev);
                }
            }
            for (int i = 0; i < players.Count; i++)
                if (players[i].InGame) players[i].Score = 0;
            for (int t = 0; t < TurfCount; t++)
            {
                int owner = turfOwners[t];
                if (owner == 0) continue;
                PartyPlayer op = GetPlayer(owner);
                if (op != null && op.InGame) op.Score++;
            }
        }

        void SpawnCoin()
        {
            FixBox area = PartyLevel.ArenaArea;
            int width = (area.Max.X - area.Min.X).ToIntFloor() - 2, depth = (area.Max.Z - area.Min.Z).ToIntFloor() - 2;
            Fix64 x = area.Min.X + Fix64.One + Fix64.FromRatio(NextRandom() % (uint)(width * 4 + 1), 4);
            Fix64 z = area.Min.Z + Fix64.One + Fix64.FromRatio(NextRandom() % (uint)(depth * 4 + 1), 4);
            coins.Add(new PartyCoin { Id = nextCoinId++, X = x, Z = z });
        }

        void CollectCoins()
        {
            Fix64 reach = CoinReach * CoinReach;
            for (int c = coins.Count - 1; c >= 0; c--)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    PartyPlayer player = players[i];
                    if (!player.InGame) continue;
                    FixBody body = physics.GetBody(player.Id);
                    if (body.HeldBy != 0 || body.Position.Y > F(2) || body.Position.Y < -Fix64.One) continue;
                    Fix64 dx = body.Position.X - coins[c].X, dz = body.Position.Z - coins[c].Z;
                    if (dx * dx + dz * dz > reach) continue;
                    player.Score++;
                    player.TotalCoins++;
                    Emit(PartyEventKind.Coin, player.Id, coins[c].Id, new FixVec3(coins[c].X, Fix64.Half, coins[c].Z));
                    coins.RemoveAt(c);
                    break;
                }
            }
        }

        void BuildRanking()
        {
            ranking.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].InGame) continue;
                var entry = new PartyRank { PlayerId = players[i].Id, Score = players[i].Score };
                int index = 0;
                while (index < ranking.Count && ranking[index].Score >= entry.Score) index++;
                ranking.Insert(index, entry);
            }
        }

        // ---- 存读 --------------------------------------------------------

        public void Save(ByteWriter writer)
        {
            writer.WriteInt(Frame);
            physics.Save(writer);
            writer.WriteInt(players.Count);
            for (int i = 0; i < players.Count; i++)
            {
                PartyPlayer p = players[i];
                writer.WriteInt(p.Id);
                writer.WriteFix(p.FacingX);
                writer.WriteFix(p.FacingZ);
                writer.WriteByte((byte)p.State);
                writer.WriteInt(p.Timer);
                writer.WriteInt(p.DashCooldown);
                writer.WriteByte(p.PrevButtons);
                writer.WriteByte(p.Emote);
                writer.WriteInt(p.HeldTicks);
                writer.WriteBool(p.WasGrounded);
                writer.WriteInt(p.AirTicks);
                writer.WriteInt(p.JumpBuffer);
                writer.WriteInt(p.AirJumpsUsed);
                writer.WriteBool(p.InGame);
                writer.WriteInt(p.Score);
                writer.WriteInt(p.TotalCoins);
                p.Ride.WriteTo(writer);
                p.Slide.WriteTo(writer);
                p.Water.WriteTo(writer);
                writer.WriteInt(p.DrivingTicks);
            }
            SavePark(writer);
            writer.WriteByte((byte)Phase);
            writer.WriteInt(PhaseTimer);
            writer.WriteInt(RoundsCompleted);
            writer.WriteUInt(rng);
            writer.WriteInt(nextCoinId);
            writer.WriteInt(coins.Count);
            for (int i = 0; i < coins.Count; i++)
            {
                writer.WriteInt(coins[i].Id);
                writer.WriteFix(coins[i].X);
                writer.WriteFix(coins[i].Z);
            }
            writer.WriteInt(ranking.Count);
            for (int i = 0; i < ranking.Count; i++)
            {
                writer.WriteInt(ranking[i].PlayerId);
                writer.WriteInt(ranking[i].Score);
            }
            writer.WriteByte((byte)CurrentMode);
            writer.WriteInt(CrownHolderId);
            writer.WriteFix(CrownX);
            writer.WriteFix(CrownZ);
            writer.WriteInt(crownScoreTick);
            writer.WriteInt(crownStealCooldown);
            for (int i = 0; i < TurfCount; i++) writer.WriteInt(turfOwners[i]);
        }

        public void Load(ByteReader reader)
        {
            Frame = reader.ReadInt();
            physics.Load(reader);
            players.Clear();
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                var p = new PartyPlayer { Id = reader.ReadInt() };
                p.FacingX = reader.ReadFix();
                p.FacingZ = reader.ReadFix();
                p.State = (PartyPlayerState)reader.ReadByte();
                p.Timer = reader.ReadInt();
                p.DashCooldown = reader.ReadInt();
                p.PrevButtons = reader.ReadByte();
                p.Emote = reader.ReadByte();
                p.HeldTicks = reader.ReadInt();
                p.WasGrounded = reader.ReadBool();
                p.AirTicks = reader.ReadInt();
                p.JumpBuffer = reader.ReadInt();
                p.AirJumpsUsed = reader.ReadInt();
                p.InGame = reader.ReadBool();
                p.Score = reader.ReadInt();
                p.TotalCoins = reader.ReadInt();
                p.Ride.ReadFrom(reader);
                p.Slide.ReadFrom(reader);
                p.Water.ReadFrom(reader);
                p.DrivingTicks = reader.ReadInt();
                players.Add(p);
            }
            LoadPark(reader);
            Phase = (PartyGamePhase)reader.ReadByte();
            PhaseTimer = reader.ReadInt();
            RoundsCompleted = reader.ReadInt();
            rng = reader.ReadUInt();
            nextCoinId = reader.ReadInt();
            coins.Clear();
            int coinCount = reader.ReadInt();
            for (int i = 0; i < coinCount; i++) coins.Add(new PartyCoin { Id = reader.ReadInt(), X = reader.ReadFix(), Z = reader.ReadFix() });
            ranking.Clear();
            int rankCount = reader.ReadInt();
            for (int i = 0; i < rankCount; i++) ranking.Add(new PartyRank { PlayerId = reader.ReadInt(), Score = reader.ReadInt() });
            CurrentMode = (PartyMiniGameMode)reader.ReadByte();
            CrownHolderId = reader.ReadInt();
            CrownX = reader.ReadFix();
            CrownZ = reader.ReadFix();
            crownScoreTick = reader.ReadInt();
            crownStealCooldown = reader.ReadInt();
            for (int i = 0; i < TurfCount; i++) turfOwners[i] = reader.ReadInt();
            events.Clear();
        }
    }
}
