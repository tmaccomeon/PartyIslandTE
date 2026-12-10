using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 机器人的群岛探索行程：让逛岛/闲逛机器人（以及偶发的捣乱者）走过西桥、南桥、花园木桥与北栈桥，
    /// 前往西侧阳光海滨嘉年华岛、北侧天空浮岛、南侧阳光商场岛与 6 号梦幻家园庭院游玩互动，
    /// 让多座岛屿都保持热闹生机，同时绝不干扰游乐园与沙地抢金币的原有职责分配。
    /// </summary>
    public sealed partial class PartyBot
    {
        public enum IslandDest : byte
        {
            None = 0,
            WestBeach = 1,
            SouthMall = 2,
            DreamHome = 3,
            NorthSky = 4
        }

        // 西、北、南、家园循环顺序：让不同种子的探索机器人一开局就分流到不同海岛
        static readonly IslandDest[] IslandOrder =
        {
            IslandDest.WestBeach, IslandDest.NorthSky, IslandDest.SouthMall, IslandDest.DreamHome
        };

        // 南岛阳光商场安全通行路口（严格绕开中心许愿喷泉、东西自动售货机与店铺摊位碰撞体）
        static readonly double[,] MallNodes =
        {
            { -1.25, -23.5 }, // 0 南桥WELCOME拱门内广场
            { -1.25, -29.0 }, // 1 北中庭
            { -5.0,  -31.5 }, // 2 西北过道
            { -12.5, -32.2 }, // 3 1号店·甜甜甜品屋
            { -12.5, -36.5 }, // 4 3号店·梦幻精品馆
            { -5.0,  -37.5 }, // 5 西南过道
            { 0.0,   -41.5 }, // 6 南端百货大楼广场
            { 5.0,   -37.5 }, // 7 东南过道
            { 12.5,  -36.5 }, // 8 4号店·萌宠零食站
            { 12.5,  -32.2 }, // 9 2号店·奇趣玩具城
            { 5.0,   -31.5 }, // 10 东北过道
            { 19.5,  -34.0 }  // 11 东岸花园木桥入口（通向 6 号梦幻家园）
        };

        static readonly int[][] MallLinks =
        {
            new[] { 1 },
            new[] { 0, 2, 10 },
            new[] { 1, 3, 5 },
            new[] { 2, 4 },
            new[] { 3, 5 },
            new[] { 2, 4, 6 },
            new[] { 5, 7 },
            new[] { 6, 8, 10 },
            new[] { 7, 9, 11 },
            new[] { 8, 10, 11 },
            new[] { 1, 7, 9 },
            new[] { 8, 9 }
        };

        readonly List<Leg> islandLegs = new List<Leg>();
        int islandLegIndex, islandLegTicks, islandLegStuck, islandHopCooldown;
        bool islandTripActive, islandReturning;
        int islandTripsLeft, islandCursor, islandStage, westSubCursor;
        IslandDest islandDest = IslandDest.None;
        double islandLastX, islandLastZ;

        public bool OnIslandTrip => islandTripActive;
        public string IslandDestination => islandDest.ToString();

        void InitArchipelago()
        {
            westSubCursor = seed;
            if (Mood == PartyBotMood.Wanderer)
            {
                islandTripActive = true;
                islandTripsLeft = int.MaxValue;
                if (seed == 5) islandCursor = 0;       // 泡泡：西侧海滨嘉年华 -> 北侧天空浮岛
                else if (seed == 7) islandCursor = 2;  // 年糕：南侧阳光商场 -> 6号梦幻家园
                else islandCursor = 1;                 // 更多闲逛者：优先北侧天空浮岛
            }
            else
            {
                islandCursor = 1;
            }
        }

        void MaybeStartIslandTrip(PartySim sim)
        {
            if (tripActive || islandTripActive) return;
            if (Mood == PartyBotMood.Wanderer)
            {
                islandTripActive = true;
                islandReturning = false;
                islandTripsLeft = int.MaxValue;
                islandDest = IslandDest.None;
                return;
            }
            if (Mood != PartyBotMood.Troublemaker) return;
            if (sim.Phase != PartyGamePhase.Idle || sim.CountInArena() > 0) return;
            int chance = sim.RoundsCompleted >= 1 ? 14 : 4;
            if (Next(100) >= chance) return;
            islandTripActive = true;
            islandReturning = false;
            islandTripsLeft = 1;
            islandDest = IslandDest.None;
            islandLegs.Clear();
            islandLegIndex = 0;
            islandStage = 0;
        }

        void AddIslandLeg(Op op, double x, double z, int arg = 0, int limit = 600, double radius = 0.5, bool sprint = false, bool emote = false) =>
            islandLegs.Add(new Leg { Op = op, X = x, Z = z, Arg = arg, Limit = limit, Radius = radius, Sprint = sprint, Emote = emote });

        void IslandGo(double x, double z, double radius = 0.5, bool sprint = false) =>
            AddIslandLeg(Op.Go, x, z, 0, 700, radius, sprint);

        void AbortIslandPlan()
        {
            islandLegs.Clear();
            islandLegIndex = 0;
            islandLegTicks = 0;
            islandLegStuck = 0;
            islandStage = 0;
        }

        void RouteMall(double x, double z, int to)
        {
            int from = 0;
            double best = double.MaxValue;
            for (int i = 0; i < MallNodes.GetLength(0); i++)
            {
                double dx = MallNodes[i, 0] - x, dz = MallNodes[i, 1] - z;
                double d = dx * dx + dz * dz;
                if (d < best) { best = d; from = i; }
            }
            IslandGo(MallNodes[from, 0], MallNodes[from, 1], 0.55);
            if (from == to) return;

            int count = MallNodes.GetLength(0);
            var prev = new int[count];
            for (int i = 0; i < count; i++) prev[i] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(from);
            prev[from] = from;
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                if (cur == to) break;
                foreach (int next in MallLinks[cur])
                {
                    if (prev[next] >= 0) continue;
                    prev[next] = cur;
                    queue.Enqueue(next);
                }
            }
            var path = new List<int>();
            for (int cur = to; cur != from && cur >= 0; cur = prev[cur]) path.Add(cur);
            for (int i = path.Count - 1; i >= 0; i--)
                IslandGo(MallNodes[path[i], 0], MallNodes[path[i], 1], 0.55);
        }

        void EnqueueBridgeTo(IslandDest dest)
        {
            switch (dest)
            {
                case IslandDest.WestBeach:
                    AddIslandLeg(Op.MainTo, -13.5, -0.5, 0, 2200, 0.75);
                    IslandGo(-15.5, -0.4, 0.5);
                    IslandGo(-24.5, 0.0, 0.6, true);
                    IslandGo(-27.0, 0.0, 0.6);
                    break;

                case IslandDest.SouthMall:
                case IslandDest.DreamHome:
                    AddIslandLeg(Op.MainTo, -1.25, -10.2, 0, 2200, 0.75);
                    IslandGo(-1.25, -12.5, 0.5);
                    IslandGo(-1.25, -20.5, 0.6, true);
                    IslandGo(-1.25, -23.5, 0.6);
                    break;

                case IslandDest.NorthSky:
                    AddIslandLeg(Op.MainTo, 1.2, 10.5, 0, 2200, 0.7);
                    IslandGo(1.1, 11.6, 0.5);
                    IslandGo(0.0, 13.0, 0.5);
                    IslandGo(0.0, 19.2, 0.55);
                    AddIslandLeg(Op.Climb, 0.0, 29.5, 0, 900, 0.65);
                    IslandGo(0.0, 31.5, 0.65);
                    break;
            }
        }

        void PlanIsland(PartySim sim, double x, double y, double z)
        {
            islandLegs.Clear();
            islandLegIndex = 0;
            islandLegTicks = 0;
            islandLegStuck = 0;

            bool inHome = x >= 26.5 && z <= -22.0;
            bool inMall = z <= -18.5 && x > -24.0 && x < 26.5;
            bool onSouthBridge = Math.Abs(x + 1.25) < 2.2 && z <= -11.5 && z > -21.0;
            bool inWest = x <= -20.5 && z > -24.0;
            bool onWestBridge = x < -15.0 && x > -24.5 && Math.Abs(z) < 2.3;
            bool inNorthSky = z >= 18.0 && x >= -16.0 && x <= 20.0;
            bool onNorthBridge = Math.Abs(x) < 2.2 && z >= 11.5 && z < 18.0;

            // 1. 若已在某座外岛或跨海桥上
            if (inHome)
            {
                if (!islandReturning && islandDest == IslandDest.DreamHome && islandStage < 2)
                {
                    if (islandStage == 0)
                    {
                        IslandGo(36.8, -36.8, 0.6);
                        AddIslandLeg(Op.Wait, 36.8, -36.8, 0, Pause(sim, 35 + Next(25)), 0.5, false, true);
                        IslandGo(35.5, -43.5, 0.6);
                        AddIslandLeg(Op.Wait, 35.5, -43.5, 0, Pause(sim, 30 + Next(25)));
                    }
                    else
                    {
                        IslandGo(36.5, -28.0, 0.6);
                        AddIslandLeg(Op.Wait, 36.5, -28.0, 0, Pause(sim, 30 + Next(25)), 0.5, false, true);
                        IslandGo(33.0, -34.0, 0.6);
                    }
                    islandStage++;
                    return;
                }

                // 离开梦幻家园回南岛商场桥头（若接下来要去别的岛或回主城，都需经过南岛）
                islandReturning = true;
                IslandGo(33.0, -34.0, 0.6);
                IslandGo(21.5, -34.0, 0.6, true);
                IslandGo(MallNodes[11, 0], MallNodes[11, 1], 0.6);
                return;
            }

            if (inMall)
            {
                // 从南岛直接过东花园木桥进 6 号梦幻家园（顺路不绕回主城）
                if (!islandReturning && islandDest == IslandDest.DreamHome && islandStage == 0)
                {
                    islandReturning = false;
                    RouteMall(x, z, 11);
                    IslandGo(22.0, -34.0, 0.6);
                    IslandGo(29.5, -34.0, 0.6, true);
                    IslandGo(33.0, -34.0, 0.6);
                    return;
                }

                if (!islandReturning && islandDest == IslandDest.SouthMall && islandStage == 0)
                {
                    int[] mallSpots = { 3, 6, 8, 9, 4 };
                    int pick = mallSpots[Next(mallSpots.Length)];
                    RouteMall(x, z, pick);
                    AddIslandLeg(Op.Wait, MallNodes[pick, 0], MallNodes[pick, 1], 0, Pause(sim, 40 + Next(35)), 0.5, false, true);
                    islandStage = 1;
                    // 若还有多次探索行程，逛完南岛顺路切换到梦幻家园
                    if (islandTripsLeft > 0)
                    {
                        islandDest = IslandDest.DreamHome;
                        if (islandTripsLeft != int.MaxValue) islandTripsLeft--;
                        islandStage = 0;
                    }
                    return;
                }

                islandReturning = true;
                RouteMall(x, z, 0);
                IslandGo(-1.25, -20.0, 0.55);
                IslandGo(-1.25, -12.0, 0.6, true);
                IslandGo(-1.25, -9.5, 0.7);
                return;
            }

            if (onSouthBridge)
            {
                if (!islandReturning && (islandDest == IslandDest.SouthMall || islandDest == IslandDest.DreamHome))
                {
                    IslandGo(-1.25, -20.5, 0.6, true);
                    IslandGo(-1.25, -23.5, 0.6);
                }
                else
                {
                    islandReturning = true;
                    IslandGo(-1.25, -12.0, 0.6, true);
                    IslandGo(-1.25, -9.5, 0.7);
                }
                return;
            }

            if (inWest)
            {
                if (!islandReturning && islandDest == IslandDest.WestBeach && islandStage == 0)
                {
                    islandStage = 1;
                    int actIdx = westSubCursor++ % 3;
                    if (actIdx == 0)
                    {
                        // 舞台前应援 + 沙滩散步
                        IslandGo(-33.0, 9.5, 0.6);
                        AddIslandLeg(Op.Wait, -33.0, 9.5, 0, Pause(sim, 40 + Next(25)), 0.5, false, true);
                        IslandGo(-33.0, -9.5, 0.6);
                        AddIslandLeg(Op.Wait, -33.0, -9.5, 0, Pause(sim, 30 + Next(20)));
                    }
                    else if (actIdx == 1)
                    {
                        // 西岛海滨泳湾下水游泳一圈（绕开中央木浮台 x:-57..-53, z:-2..2）
                        IslandGo(-36.0, 0.0, 0.6);
                        IslandGo(-43.0, 0.0, 0.6);
                        IslandGo(-48.0, 4.5, 0.75);
                        IslandGo(-54.5, 6.0, 0.75);
                        IslandGo(-59.0, 4.0, 0.75);
                        IslandGo(-59.0, -4.5, 0.75);
                        IslandGo(-54.5, -6.0, 0.75);
                        IslandGo(-48.0, -2.5, 0.75);
                        IslandGo(-45.5, 0.0, 0.65);
                        AddIslandLeg(Op.Leap, -42.5, 0.0, 0, 360, 0.6);
                    }
                    else
                    {
                        // 南沙滩排球场探索
                        IslandGo(-39.5, -12.5, 0.6);
                        AddIslandLeg(Op.Wait, -39.5, -12.5, 0, Pause(sim, 40 + Next(30)), 0.5, false, true);
                        IslandGo(-34.0, -5.5, 0.6);
                    }
                    IslandGo(-27.0, 0.0, 0.6);
                    return;
                }

                islandReturning = true;
                IslandGo(-27.0, 0.0, 0.6);
                IslandGo(-24.0, 0.0, 0.55);
                IslandGo(-15.0, -0.4, 0.6, true);
                IslandGo(-12.0, 0.0, 0.7);
                return;
            }

            if (onWestBridge)
            {
                if (!islandReturning && islandDest == IslandDest.WestBeach)
                {
                    IslandGo(-24.5, 0.0, 0.6, true);
                    IslandGo(-27.0, 0.0, 0.6);
                }
                else
                {
                    islandReturning = true;
                    IslandGo(-15.0, -0.4, 0.6, true);
                    IslandGo(-12.0, 0.0, 0.7);
                }
                return;
            }

            if (inNorthSky)
            {
                if (!islandReturning && islandDest == IslandDest.NorthSky && islandStage == 0)
                {
                    if (y < 1.75)
                    {
                        AddIslandLeg(Op.Climb, 0.0, 29.5, 0, 900, 0.65);
                        IslandGo(0.0, 31.5, 0.65);
                    }
                    else
                    {
                        islandStage = 1;
                        if (Next(2) == 0)
                        {
                            IslandGo(-6.0, 34.0, 0.65);
                            AddIslandLeg(Op.Wait, -6.0, 34.0, 0, Pause(sim, 35 + Next(25)), 0.5, false, true);
                            IslandGo(5.0, 35.5, 0.65);
                        }
                        else
                        {
                            IslandGo(0.5, 40.5, 0.65);
                            AddIslandLeg(Op.Wait, 0.5, 40.5, 0, Pause(sim, 35 + Next(25)), 0.5, false, true);
                            IslandGo(-6.5, 39.5, 0.65);
                        }
                        IslandGo(0.0, 31.5, 0.65);
                    }
                    return;
                }

                // 返回主城：沿 x=1.48 避开北桥弹簧，再沿 x=1.10 过北栈桥并避开主城北侧弹簧
                islandReturning = true;
                if (y >= 1.75)
                {
                    IslandGo(0.0, 31.5, 0.65);
                    IslandGo(0.0, 27.5, 0.6);
                }
                if (z > 21.5)
                {
                    IslandGo(1.48, 26.5, 0.55);
                    IslandGo(1.48, 21.2, 0.55);
                }
                IslandGo(1.10, 19.5, 0.55);
                IslandGo(1.10, 13.0, 0.55, true);
                IslandGo(1.20, 10.2, 0.6);
                IslandGo(2.0, 8.0, 0.7);
                return;
            }

            if (onNorthBridge)
            {
                if (!islandReturning && islandDest == IslandDest.NorthSky)
                {
                    IslandGo(0.0, 19.2, 0.55);
                    AddIslandLeg(Op.Climb, 0.0, 29.5, 0, 900, 0.65);
                    IslandGo(0.0, 31.5, 0.65);
                }
                else
                {
                    islandReturning = true;
                    IslandGo(1.10, 13.0, 0.55, true);
                    IslandGo(1.20, 10.2, 0.6);
                    IslandGo(2.0, 8.0, 0.7);
                }
                return;
            }

            // 2. 在主城：如果本轮旅程次数已用完且不是常驻逛岛性格，则交回主城逻辑；否则继续前往下一座岛
            islandDest = IslandDest.None;
            if (islandTripsLeft <= 0)
            {
                islandTripActive = false;
                islandReturning = false;
                return;
            }
            if (islandTripsLeft != int.MaxValue) islandTripsLeft--;
            islandReturning = false;
            islandStage = 0;
            islandDest = IslandOrder[islandCursor++ % IslandOrder.Length];
            EnqueueBridgeTo(islandDest);
        }

        /// <summary>
        /// 群岛探索行程的每帧决策：返回 true 表示这一帧由群岛行程接管；
        /// 返回 false 时若设置了 forcedTarget，则走主城避障导航前往桥头。
        /// </summary>
        bool ArchipelagoThink(PartySim sim, int playerId, FixBody me, PartyPlayer self, ref PartyInput input)
        {
            if (!islandTripActive) return false;

            double x = me.Position.X.ToDouble(), y = me.Position.Y.ToDouble(), z = me.Position.Z.ToDouble();
            double moved = Math.Sqrt((x - islandLastX) * (x - islandLastX) + (z - islandLastZ) * (z - islandLastZ));
            islandLastX = x;
            islandLastZ = z;
            if (islandHopCooldown > 0) islandHopCooldown--;

            // 落水或传送：作废旧路径从当前位置重算
            if (moved > 4 && !self.Ride.Riding) AbortIslandPlan();

            // 偶发探索者在主城准备出发时，若玩家正在沙地等人开局，先留下凑人数抢金币
            bool waitingInArena = sim.Phase == PartyGamePhase.Countdown || (sim.Phase == PartyGamePhase.Idle && sim.PhaseTimer == 0 && sim.CountInArena() > 0);
            if (waitingInArena && Mood != PartyBotMood.Wanderer && x > -16.5 && x < 16.5 && z > -12.5 && z < 12.5)
            {
                islandTripActive = false;
                islandReturning = false;
                islandDest = IslandDest.None;
                AbortIslandPlan();
                return false;
            }

            if (self.Ride.Riding)
            {
                if (self.Ride.Kind != RideKind.Slide && self.Ride.Kind != RideKind.WaterSlide) PulseJump(ref input);
                jumpLast = input.Has(PartyInput.Jump);
                return true;
            }

            if (islandLegIndex >= islandLegs.Count)
            {
                PlanIsland(sim, x, y, z);
                if (!islandTripActive) return false;
            }
            if (islandLegIndex >= islandLegs.Count)
            {
                jumpLast = grabLast = false;
                return true;
            }

            Leg leg = islandLegs[islandLegIndex];
            islandLegTicks++;
            double dx = leg.X - x, dz = leg.Z - z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            bool done = false, abort = false;
            bool blocked = self.State == PartyPlayerState.Stunned || self.State == PartyPlayerState.GetUp;

            switch (leg.Op)
            {
                case Op.MainTo:
                    if (distance < leg.Radius) done = true;
                    else if (islandLegTicks > leg.Limit) abort = true;
                    else
                    {
                        forcedTarget = true;
                        forcedX = leg.X;
                        forcedZ = leg.Z;
                        jumpLast = grabLast = false;
                        return false;
                    }
                    break;

                case Op.Go:
                case Op.Climb:
                    if (distance < leg.Radius && (leg.Op == Op.Go || me.Grounded)) { done = true; break; }
                    if (islandLegTicks > leg.Limit) { abort = true; break; }
                    Steer(ref input, dx, dz, distance);
                    if (leg.Sprint) input.Buttons |= PartyInput.Sprint;
                    if (blocked) break;
                    islandLegStuck = moved < 0.02 ? islandLegStuck + 1 : 0;
                    if (leg.Op == Op.Climb)
                    {
                        if (islandLegStuck >= 1 && me.Grounded) PulseJump(ref input);
                    }
                    else if (islandLegStuck > 18 && islandHopCooldown == 0 && (me.Grounded || self.Water.State == WaterState.Swimming))
                    {
                        PulseJump(ref input);
                        if (input.Has(PartyInput.Jump)) islandHopCooldown = 25;
                    }
                    if (islandLegStuck > 150) abort = true;
                    break;

                case Op.Leap:
                    if (me.Grounded && self.Water.State == WaterState.Land && y > -0.1) { done = true; break; }
                    if (islandLegTicks > leg.Limit) { abort = true; break; }
                    Steer(ref input, dx, dz, distance);
                    if (islandLegTicks % 4 == 0) PulseJump(ref input);
                    break;

                case Op.Wait:
                    if (islandLegTicks > leg.Limit) { done = true; break; }
                    if (leg.Emote && islandLegTicks > 8 && islandLegTicks < 14 && me.Grounded)
                        input.Emote = (byte)(1 + seed % PartyInput.MaxEmote);
                    break;
            }

            if (abort) AbortIslandPlan();
            else if (done)
            {
                islandLegIndex++;
                islandLegTicks = 0;
                islandLegStuck = 0;
            }
            jumpLast = input.Has(PartyInput.Jump);
            grabLast = false;
            return true;
        }
    }
}
