using System;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    public enum PartyBotMood
    {
        /// <summary>爱逛的：慢悠悠到处走，常停下来看看、做表情，很少惹事。</summary>
        Wanderer = 0,
        /// <summary>爱抢金币的：小游戏一开就往沙地跑，比赛时最积极。</summary>
        Collector = 1,
        /// <summary>爱捣乱的：喜欢撞人、举东西扔东西。</summary>
        Troublemaker = 2,
        /// <summary>爱玩游乐设施的：过桥去游乐园，滑梯、蹦床、秋千、过山车、咖啡厅、游泳、假山轮流玩。</summary>
        RideFan = 3
    }

    /// <summary>
    /// 机器人：看着自己本地的世界状态决定按什么键，和真人玩家一样只产生输入。
    /// 行为像人：走一段、停一会儿、偶尔做表情；会绕开树、围栏和石台，不往海里走；
    /// 冲撞和抓举都有很长的间隔。有四种性格（游乐园部分在 Park/PartyBot.Park.cs）。
    /// 它的内部状态（含小数运算和随机数）不属于世界状态，只影响“按了什么键”，所以不要求确定性。
    /// </summary>
    public sealed partial class PartyBot
    {
        static readonly double[,] WanderPoints =
        {
            { 0, 0 }, { -3, -2 }, { 2.5, 2 }, { -1, 3.5 }, { 2, 8.5 }, { -8.5, 3 }, { 9.5, 5.5 }, { -8.5, -3 }, { 11.5, 6.5 }, { -12.5, 3 },
            { 2, -6 }, { -8.5, -8.5 }, { 10, 0 }, { -3, 9.5 }, { 3, 9 }, { 14.5, 0 }, { -1.5, -4.5 }, { 5, 3 }
        };

        readonly int seed;
        uint rng;
        double targetX, targetZ;
        bool hasTarget, sprintThisWalk;
        int pauseTicks, emoteTicks, avoidTicks, avoidSign = 1, stuckTicks, hopTicks, anchorTicks, skipTileIndex = -1, skipTileTicks;
        int dashCooldown, grabCooldown, carryTicks, emoteCooldown;
        byte emote;
        double lastX, lastZ, anchorX, anchorZ;

        /// <summary>按种子分配性格：使小游戏、游乐园与四方群岛同时各有机器人分布。</summary>
        static readonly PartyBotMood[] MoodBySeed =
        {
            PartyBotMood.Wanderer, PartyBotMood.Collector, PartyBotMood.Troublemaker, PartyBotMood.RideFan,
            PartyBotMood.Collector, PartyBotMood.Wanderer, PartyBotMood.RideFan, PartyBotMood.Wanderer
        };

        public PartyBot(int seed) : this(seed, MoodBySeed[(seed < 0 ? -seed : seed) % MoodBySeed.Length]) { }

        /// <summary>指定性格（测试和演示用）。</summary>
        public PartyBot(int seed, PartyBotMood mood)
        {
            this.seed = seed < 0 ? -seed : seed;
            rng = (uint)(this.seed * 2654435761u + 12345u) | 1u;
            Mood = mood;
            InitPark();
            InitArchipelago();
            dashCooldown = 150 + Next(600);
            grabCooldown = 300 + Next(900);
            pauseTicks = 20 + Next(60);
        }

        public PartyBotMood Mood { get; }

        int Next(int range)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (int)(rng % (uint)Math.Max(1, range));
        }

        /// <summary>这个位置脚下有没有地（不含渡船和电梯）。</summary>
        static bool HasGround(double x, double z)
        {
            for (int i = 0; i < PartyLevel.Blocks.Length; i++)
            {
                PartyBlock b = PartyLevel.Blocks[i];
                if (b.Kind == PartyBlockKind.Tree || b.Kind == PartyBlockKind.Fence) continue;
                if (x > b.Box.Min.X.ToDouble() && x < b.Box.Max.X.ToDouble() && z > b.Box.Min.Z.ToDouble() && z < b.Box.Max.Z.ToDouble()) return true;
            }
            for (int i = 0; i < PartyArchipelagoLevel.Blocks.Length; i++)
            {
                ArchipelagoBlock b = PartyArchipelagoLevel.Blocks[i];
                if (b.Kind == ArchipelagoBlockKind.Rail || b.Kind == ArchipelagoBlockKind.PropSolid ||
                    b.Kind == ArchipelagoBlockKind.PoolWall || b.Kind == ArchipelagoBlockKind.Reef ||
                    b.Kind == ArchipelagoBlockKind.Tower) continue;
                if (x > b.Box.Min.X.ToDouble() && x < b.Box.Max.X.ToDouble() && z > b.Box.Min.Z.ToDouble() && z < b.Box.Max.Z.ToDouble()) return true;
            }
            return false;
        }

        /// <summary>这个位置有没有挡路的东西（树、围栏、比脚高的石台）。</summary>
        static bool Blocked(double x, double z, double feetY)
        {
            const double margin = 0.55;
            for (int i = 0; i < PartyLevel.Blocks.Length; i++)
            {
                PartyBlock b = PartyLevel.Blocks[i];
                if (b.Box.Max.Y.ToDouble() <= feetY + 0.25) continue;
                if (x > b.Box.Min.X.ToDouble() - margin && x < b.Box.Max.X.ToDouble() + margin &&
                    z > b.Box.Min.Z.ToDouble() - margin && z < b.Box.Max.Z.ToDouble() + margin) return true;
            }
            for (int i = 0; i < PartyArchipelagoLevel.Blocks.Length; i++)
            {
                ArchipelagoBlock b = PartyArchipelagoLevel.Blocks[i];
                if (b.Box.Max.Y.ToDouble() <= feetY + 0.25 || b.Box.Min.Y.ToDouble() >= feetY + 1.2) continue;
                if (x > b.Box.Min.X.ToDouble() - margin && x < b.Box.Max.X.ToDouble() + margin &&
                    z > b.Box.Min.Z.ToDouble() - margin && z < b.Box.Max.Z.ToDouble() + margin) return true;
            }
            return false;
        }

        static bool Walkable(double x, double z, double feetY) => HasGround(x, z) && !Blocked(x, z, feetY);

        void PickWanderTarget(double x, double z)
        {
            for (int tries = 0; tries < 6; tries++)
            {
                int index = Next(WanderPoints.GetLength(0));
                double tx = WanderPoints[index, 0] + (Next(21) - 10) * 0.1, tz = WanderPoints[index, 1] + (Next(21) - 10) * 0.1;
                double d = Math.Sqrt((tx - x) * (tx - x) + (tz - z) * (tz - z));
                if (d < 3 || d > 16) continue;
                targetX = tx;
                targetZ = tz;
                break;
            }
            hasTarget = true;
            sprintThisWalk = Next(100) < (Mood == PartyBotMood.Wanderer ? 6 : 14);
        }

        public PartyInput Think(PartySim sim, int playerId)
        {
            var input = new PartyInput();
            FixBody me = sim.Physics.GetBody(playerId);
            PartyPlayer self = sim.GetPlayer(playerId);
            if (me == null || self == null || me.HeldBy != 0) return input;

            double x = me.Position.X.ToDouble(), y = me.Position.Y.ToDouble(), z = me.Position.Z.ToDouble();
            if (dashCooldown > 0) dashCooldown--;
            if (grabCooldown > 0) grabCooldown--;
            if (emoteCooldown > 0) emoteCooldown--;
            if (skipTileTicks > 0) skipTileTicks--;

            // 游乐园与群岛探索行程：这一帧若被远岛行程接管，则直接返回
            if (ParkThink(sim, playerId, me, self, ref input)) return input;
            if (ArchipelagoThink(sim, playerId, me, self, ref input)) return input;

            bool playing = sim.Phase == PartyGamePhase.Playing && self.InGame;
            bool waitingInArena = sim.Phase == PartyGamePhase.Idle && sim.PhaseTimer == 0 && sim.CountInArena() > 0;
            bool gameOpen = sim.Phase == PartyGamePhase.Countdown || (sim.Phase == PartyGamePhase.Idle && sim.PhaseTimer == 0);
            bool joins = Mood == PartyBotMood.Collector
                ? gameOpen
                : (waitingInArena || sim.Phase == PartyGamePhase.Countdown && (seed % 2 == 0 || Mood == PartyBotMood.Troublemaker));

            // ---- 决定去哪 ----
            bool hurry = false, mustMove = false;
            int targetTile = -1;
            if (forcedTarget)
            {
                // 要去游乐园：先走到主城的桥头
                targetX = forcedX;
                targetZ = forcedZ;
                hasTarget = true;
                mustMove = true;
                pauseTicks = 0;
            }
            else if (playing && sim.CurrentMode == PartyMiniGameMode.CoinGrab && sim.Coins.Count > 0)
            {
                double best = double.MaxValue;
                for (int i = 0; i < sim.Coins.Count; i++)
                {
                    double cx = sim.Coins[i].X.ToDouble(), cz = sim.Coins[i].Z.ToDouble();
                    double d = (cx - x) * (cx - x) + (cz - z) * (cz - z) + ((sim.Coins[i].Id * 7 + seed * 13) % 5) * 1.5;
                    if (d >= best) continue;
                    best = d;
                    targetX = cx;
                    targetZ = cz;
                }
                hasTarget = true;
                mustMove = true;
                hurry = Mood == PartyBotMood.Collector ? best > 4 : best > 30;
                pauseTicks = 0;
            }
            else if (playing && sim.CurrentMode == PartyMiniGameMode.CrownHold)
            {
                if (sim.CrownHolderId == playerId)
                {
                    double fx = 9.0, fz = -7.0;
                    double nearestDist = 999.0;
                    for (int i = 0; i < sim.Players.Count; i++)
                    {
                        PartyPlayer op = sim.Players[i];
                        if (op.Id == playerId || !op.InGame) continue;
                        FixBody ob = sim.Physics.GetBody(op.Id);
                        if (ob == null) continue;
                        double ox = ob.Position.X.ToDouble() - x, oz = ob.Position.Z.ToDouble() - z;
                        double d = ox * ox + oz * oz;
                        if (d < nearestDist) { nearestDist = d; fx = x - ox; fz = z - oz; }
                    }
                    targetX = Math.Max(5.5, Math.Min(12.5, fx));
                    targetZ = Math.Max(-10.5, Math.Min(-3.5, fz));
                    hasTarget = true;
                    mustMove = true;
                    hurry = true;
                    pauseTicks = 0;
                }
                else
                {
                    targetX = sim.CrownX.ToDouble();
                    targetZ = sim.CrownZ.ToDouble();
                    hasTarget = true;
                    mustMove = true;
                    hurry = true;
                    pauseTicks = 0;
                    double cdx = targetX - x, cdz = targetZ - z;
                    if (sim.CrownHolderId != 0 && cdx * cdx + cdz * cdz < 4.8 && dashCooldown == 0 && me.Carrying == 0)
                    {
                        input.Buttons |= PartyInput.Dash;
                        dashCooldown = 90;
                    }
                }
            }
            else if (playing && sim.CurrentMode == PartyMiniGameMode.ColorTurf)
            {
                double best = double.MaxValue;
                bool found = false;
                for (int i = 0; i < PartySim.TurfCount; i++)
                {
                    if (sim.GetTurfOwner(i) == playerId) continue;
                    PartySim.GetTurfTileCenter(i, out Fix64 cxFix, out Fix64 czFix);
                    double cx = cxFix.ToDouble(), cz = czFix.ToDouble();
                    double penalty = (skipTileTicks > 0 && i == skipTileIndex) ? 8.0 : 0.0;
                    double d = (cx - x) * (cx - x) + (cz - z) * (cz - z) + ((i * 7 + seed * 11) % 5) * 0.8 + penalty;
                    if (d >= best) continue;
                    best = d;
                    targetX = cx;
                    targetZ = cz;
                    targetTile = i;
                    found = true;
                }
                hasTarget = found;
                mustMove = found;
                hurry = best > 2.5;
                pauseTicks = 0;
            }
            else if (playing)
            {
                mustMove = false;
                hasTarget = false;
            }
            else if (joins)
            {
                // 去沙地里各自的位置站好等开局
                targetX = 6.5 + seed % 5 * 1.3;
                targetZ = -4.5 - seed / 5 % 4 * 1.6;
                hasTarget = true;
                mustMove = true;
                hurry = sim.Phase == PartyGamePhase.Countdown && sim.PhaseTimer < 90;
                pauseTicks = 0;
            }
            else if (pauseTicks > 0)
            {
                pauseTicks--;
                hasTarget = false;
            }
            else if (!hasTarget)
            {
                if (Mood != PartyBotMood.Collector)
                {
                    MaybeStartIslandTrip(sim);
                    MaybeStartTrip();
                }
                PickWanderTarget(x, z);
            }

            // ---- 走过去 ----
            double dx = targetX - x, dz = targetZ - z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            bool moving = hasTarget && distance > (mustMove && playing ? 0.3 : 0.7);
            if (hasTarget && !moving && !playing)
            {
                // 到了：停一会儿，可能做个表情
                hasTarget = false;
                if (!mustMove)
                {
                    int raw = Mood == PartyBotMood.Wanderer ? 60 + Next(150) : 30 + Next(90);
                    pauseTicks = raw * sim.Config.BotPauseScalePermil / 1000;
                    if (emoteCooldown == 0 && Next(100) < (Mood == PartyBotMood.Wanderer ? 45 : 20))
                    {
                        emote = (byte)(1 + Next(PartyInput.MaxEmote));
                        emoteTicks = 4;
                        emoteCooldown = 600 + Next(900);
                    }
                    else if (Next(100) < 8) hopTicks = 3;
                }
            }

            if (moving)
            {
                double nx = dx / distance, nz = dz / distance;
                // 避障：前方有东西或没有地，就向一侧偏转
                if (avoidTicks > 0) avoidTicks--;
                bool clear = Walkable(x + nx * 1.1, z + nz * 1.1, y);
                if (!clear && avoidTicks == 0)
                {
                    avoidTicks = 24;
                    double lx = -nz, lz = nx;
                    bool left = Walkable(x + (nx + lx) * 0.9, z + (nz + lz) * 0.9, y), right = Walkable(x + (nx - lx) * 0.9, z + (nz - lz) * 0.9, y);
                    avoidSign = left == right ? (Next(2) == 0 ? 1 : -1) : (left ? 1 : -1);
                }
                if (avoidTicks > 0)
                {
                    double angle = avoidSign * (clear ? 0.7 : 1.35);
                    double c = Math.Cos(angle), s = Math.Sin(angle);
                    double rx = nx * c - nz * s, rz = nx * s + nz * c;
                    nx = rx;
                    nz = rz;
                }

                // 主动避让迎面或堵路的其他角色，避免人卡人
                double bestPeerSqr = 2.40;
                double peerSide = 0.0, peerSteerWeight = 0.0;
                int peerId = 0;
                for (int i = 0; i < sim.Players.Count; i++)
                {
                    int oid = sim.Players[i].Id;
                    if (oid == playerId) continue;
                    FixBody ob = sim.Physics.GetBody(oid);
                    if (ob == null || ob.NoCollide || ob.HeldBy != 0) continue;
                    if (Math.Abs(ob.Position.Y.ToDouble() - y) > 1.1) continue;
                    double ox = ob.Position.X.ToDouble() - x, oz = ob.Position.Z.ToDouble() - z;
                    double distSqr = ox * ox + oz * oz;
                    if (distSqr >= bestPeerSqr) continue;
                    double along = ox * nx + oz * nz;
                    if (along <= 0.05) continue;
                    double side = ox * (-nz) + oz * nx;
                    if (Math.Abs(side) >= 0.92) continue;
                    bestPeerSqr = distSqr;
                    peerSide = side;
                    peerId = oid;
                    peerSteerWeight = Math.Max(0.35, 1.0 - Math.Sqrt(distSqr) / 1.55) * 0.95;
                }
                if (peerId != 0)
                {
                    double steerSign = Math.Abs(peerSide) > 0.12 ? (peerSide > 0 ? -1.0 : 1.0) : (playerId < peerId ? 1.0 : -1.0);
                    double lx = -nz, lz = nx;
                    if (!Walkable(x + (nx + lx * steerSign * 0.75) * 0.9, z + (nz + lz * steerSign * 0.75) * 0.9, y) &&
                        Walkable(x + (nx - lx * steerSign * 0.75) * 0.9, z + (nz - lz * steerSign * 0.75) * 0.9, y))
                        steerSign = -steerSign;
                    double sx = nx + lx * steerSign * peerSteerWeight;
                    double sz = nz + lz * steerSign * peerSteerWeight;
                    double slen = Math.Sqrt(sx * sx + sz * sz);
                    if (slen > 1e-4) { nx = sx / slen; nz = sz / slen; }
                }

                input.X = (sbyte)Math.Round(nx * 127);
                input.Z = (sbyte)Math.Round(nz * 127);
                if (hurry || (sprintThisWalk && distance > 5)) input.Buttons |= PartyInput.Sprint;

                // 走不动（单帧卡顿或 24 帧净位移不足）：偏转方向并临时换格/换目标
                if (anchorTicks == 0) { anchorX = x; anchorZ = z; }
                anchorTicks++;
                double movedSqr = (x - lastX) * (x - lastX) + (z - lastZ) * (z - lastZ);
                stuckTicks = movedSqr < 0.0009 ? stuckTicks + 1 : 0;
                if (anchorTicks >= 24)
                {
                    double netSqr = (x - anchorX) * (x - anchorX) + (z - anchorZ) * (z - anchorZ);
                    anchorX = x; anchorZ = z; anchorTicks = 0;
                    if (netSqr < 0.20) stuckTicks = 26;
                }
                if (stuckTicks > 25)
                {
                    stuckTicks = 0;
                    anchorTicks = 0;
                    anchorX = x; anchorZ = z;
                    avoidSign = -avoidSign;
                    avoidTicks = 30;
                    if (targetTile >= 0) { skipTileIndex = targetTile; skipTileTicks = 45; }
                    if (!mustMove) PickWanderTarget(x, z);
                }
            }
            else { stuckTicks = 0; anchorTicks = 0; }
            lastX = x;
            lastZ = z;

            if (hopTicks > 0)
            {
                hopTicks--;
                input.Buttons |= PartyInput.Jump;
            }
            if (emoteTicks > 0 && !moving)
            {
                emoteTicks--;
                input.Emote = emote;
            }

            // ---- 冲撞：面前有人、冷却到了才撞 ----
            if (dashCooldown == 0 && moving && me.Carrying == 0)
            {
                for (int i = 0; i < sim.Players.Count; i++)
                {
                    if (sim.Players[i].Id == playerId) continue;
                    FixBody other = sim.Physics.GetBody(sim.Players[i].Id);
                    double ox = other.Position.X.ToDouble() - x, oz = other.Position.Z.ToDouble() - z;
                    double along = ox * self.FacingX.ToDouble() + oz * self.FacingZ.ToDouble();
                    if (along < 0.6 || along > 2.4 || ox * ox + oz * oz > 6.5) continue;
                    input.Buttons |= PartyInput.Dash;
                    dashCooldown = Mood == PartyBotMood.Troublemaker ? 450 + Next(600) : (Mood == PartyBotMood.Collector ? 900 + Next(900) : 2400 + Next(1800));
                    break;
                }
            }

            // ---- 抓举：举一会儿再扔 ----
            if (me.Carrying != 0)
            {
                if (++carryTicks > 50 + seed % 40)
                {
                    input.Buttons |= PartyInput.Grab;
                    carryTicks = 0;
                }
            }
            else
            {
                carryTicks = 0;
                if (grabCooldown == 0 && !playing && moving)
                {
                    int target = sim.Physics.FindGrabTarget(playerId, new FixVec3(self.FacingX, Fix64.Zero, self.FacingZ), Fix64.FromRatio(17, 10));
                    if (target != 0)
                    {
                        input.Buttons |= PartyInput.Grab;
                        grabCooldown = Mood == PartyBotMood.Troublemaker ? 900 + Next(900) : 3000 + Next(2400);
                    }
                }
            }
            return input;
        }
    }
}
