using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 机器人的游乐园部分：过桥、在园里沿固定的路口走、挨个玩设施。
    /// “爱玩游乐设施”的性格一直在园里轮流玩；其他性格偶尔去玩一两样再回主城。
    /// 和主城部分一样，这里的状态只决定“按什么键”，不属于世界状态，可以用小数。
    /// </summary>
    public sealed partial class PartyBot
    {
        enum Op : byte
        {
            /// <summary>直线走到一点。</summary>
            Go,
            /// <summary>直线走到一点，被台阶挡住就跳；坐上设施也算到了。</summary>
            Climb,
            /// <summary>走到一点并按互动键，直到坐上去 / 拿到东西 / 超时。</summary>
            Use,
            /// <summary>坐在设施上：按设施的玩法操作，直到下来。</summary>
            RideOut,
            /// <summary>在蹦床上按着跳。</summary>
            Bounce,
            /// <summary>在水里朝岸上走并按跳，直到上岸。</summary>
            Leap,
            Wait,
            /// <summary>在主城里走到一点（用主城那套绕障碍的走法）。</summary>
            MainTo
        }

        enum Act
        {
            None = -1, Slide = 0, Trampoline = 1, Swing = 2, Coaster = 3, Cafe = 4, Swim = 5, Rockery = 6
        }

        const int ActCount = 7;
        const int UseBoard = 0, UseCoaster = 1, UseItem = 2, UsePush = 3;

        struct Leg
        {
            public Op Op;
            public double X, Z, Radius;
            public int Arg, Limit;
            public bool Sprint, Emote;
        }

        // 园里的路口：相邻两个路口之间可以直线走，不会撞到东西。
        static readonly double[,] Nodes =
        {
            { 36.5, 8 },     // 0 大门里
            { 41, 1 },       // 1 北边大路西段
            { 47, 1 },       // 2
            { 51, 1.8 },     // 3 过山车站台南边
            { 62, 1 },       // 4 北边大路东段
            { 67, 3 },       // 5 假山南边
            { 41, -11.5 },   // 6 南边小路西段
            { 47, -11.5 },   // 7
            { 50, -11.5 },   // 8 咖啡厅门口
            { 40, -11.5 },   // 9 小房子门口
            { 38.5, 10.5 },  // 10 小超市门口
            { 66, -3 },      // 11 水池北岸
            { 38, -1 },      // 12 滑梯台阶前
            { 51, -9.5 }     // 13 秋千后面
        };

        static readonly int[][] Links =
        {
            new[] { 1, 10 }, new[] { 0, 2, 6, 12 }, new[] { 1, 3, 7 }, new[] { 2, 4 }, new[] { 3, 5, 11 }, new[] { 4 },
            new[] { 1, 7, 9 }, new[] { 6, 2, 8, 13 }, new[] { 7 }, new[] { 6 }, new[] { 0 }, new[] { 4 }, new[] { 1 }, new[] { 7 }
        };

        readonly List<Leg> legs = new List<Leg>();
        int legIndex, legTicks, legStuck, hopCooldown;
        bool tripActive, tripReturning, forcedTarget;
        double forcedX, forcedZ;
        int tripLeft;
        Act act = Act.None;
        int actStage, actCursor;
        bool jumpLast, grabLast;
        int rideLaps, swingIndex;
        double parkLastX, parkLastZ;

        /// <summary>现在是不是在去游乐园 / 在游乐园里玩的路上。</summary>
        public bool OnParkTrip => tripActive;
        /// <summary>正在玩（或正要去玩）的设施名字，调试和统计用。</summary>
        public string ParkActivity => act.ToString();

        void InitPark()
        {
            actCursor = seed * 3;
            if (Mood == PartyBotMood.RideFan)
            {
                tripActive = true;
                tripLeft = int.MaxValue;
            }
        }

        /// <summary>别的性格偶尔也去游乐园：玩一两样就回来。</summary>
        void MaybeStartTrip()
        {
            if (tripActive || islandTripActive || Mood == PartyBotMood.RideFan || Mood == PartyBotMood.Collector || Next(100) >= 3) return;
            tripActive = true;
            tripReturning = false;
            tripLeft = 1 + Next(2);
            actCursor += Next(ActCount);
            act = Act.None;
            legs.Clear();
            legIndex = 0;
        }

        void AddLeg(Op op, double x, double z, int arg = 0, int limit = 600, double radius = 0.4, bool sprint = false, bool emote = false) =>
            legs.Add(new Leg { Op = op, X = x, Z = z, Arg = arg, Limit = limit, Radius = radius, Sprint = sprint, Emote = emote });

        void Go(double x, double z, double radius = 0.4, bool sprint = false) => AddLeg(Op.Go, x, z, 0, 600, radius, sprint);

        void AbortPlan()
        {
            legs.Clear();
            legIndex = 0;
            legTicks = 0;
            legStuck = 0;
            act = Act.None;
        }

        static double Clamp(double v, double min, double max) => v < min ? min : (v > max ? max : v);

        /// <summary>从当前位置走到最近的路口（在水里、屋里时先出来），返回那个路口的序号。</summary>
        int Locate(double x, double y, double z)
        {
            if (y < -0.2 && x > 56.5 && z < -4.8)
            {
                if (x < 60.6) Go(61, Math.Min(z, -8.5));
                double ex = Clamp(x, 61, 72);
                Go(ex, -5.7);
                AddLeg(Op.Leap, ex, -4.3, 0, 400);
                Go(ex, -3);
                Go(Nodes[11, 0], Nodes[11, 1]);
                return 11;
            }
            if (z < -13 && z > -20 && x > 46 && x < 54)
            {
                Go(50, Clamp(z, -17.3, -14.3));
                Go(Nodes[8, 0], Nodes[8, 1]);
                return 8;
            }
            if (z < -13 && z > -20 && x > 36 && x < 44)
            {
                Go(40, Clamp(z, -19, -14.3));
                Go(Nodes[9, 0], Nodes[9, 1]);
                return 9;
            }
            if (z > 12 && z < 19 && x > 35 && x < 42)
            {
                Go(38.5, Clamp(z, 12.8, 14.5));
                Go(Nodes[10, 0], Nodes[10, 1]);
                return 10;
            }
            int best = 0;
            double bestSqr = double.MaxValue;
            for (int i = 0; i < Nodes.GetLength(0); i++)
            {
                double dx = Nodes[i, 0] - x, dz = Nodes[i, 1] - z, sqr = dx * dx + dz * dz;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = i;
            }
            Go(Nodes[best, 0], Nodes[best, 1]);
            return best;
        }

        /// <summary>沿路口走到 to（广度优先，路口很少）。</summary>
        void Route(int from, int to)
        {
            if (from == to) return;
            int count = Nodes.GetLength(0);
            var previous = new int[count];
            for (int i = 0; i < count; i++) previous[i] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(from);
            previous[from] = from;
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                if (node == to) break;
                foreach (int next in Links[node])
                {
                    if (previous[next] >= 0) continue;
                    previous[next] = node;
                    queue.Enqueue(next);
                }
            }
            var path = new List<int>();
            for (int node = to; node != from; node = previous[node]) path.Add(node);
            for (int i = path.Count - 1; i >= 0; i--) Go(Nodes[path[i], 0], Nodes[path[i], 1]);
        }

        void RouteFromHere(double x, double y, double z, int to) => Route(Locate(x, y, z), to);

        int Pause(PartySim sim, int ticks) => ticks * sim.Config.BotPauseScalePermil / 1000;

        /// <summary>腿走完了：决定接下来干什么。</summary>
        void Plan(PartySim sim, PartyPlayer self, double x, double y, double z)
        {
            legs.Clear();
            legIndex = 0;
            legTicks = 0;
            legStuck = 0;
            bool onBridge = x >= 15.5 && x < 33.5 && Math.Abs(z - 8) < 1.9 && y > -0.5;
            if (x < 33.5 && !onBridge)
            {
                // 在主城（或刚在主城重生）
                act = Act.None;
                if (tripReturning || tripLeft <= 0)
                {
                    tripActive = false;
                    tripReturning = false;
                    return;
                }
                AddLeg(Op.MainTo, 14.2, 8, 0, 2400, 0.9);
                Go(17, 8);
                Go(34.8, 8, 0.5, true);
                Go(Nodes[0, 0], Nodes[0, 1]);
                return;
            }
            if (onBridge)
            {
                act = Act.None;
                if (tripReturning || tripLeft <= 0)
                {
                    tripReturning = true;
                    Go(15, 8, 0.5, true);
                    Go(12.5, 7.5);
                }
                else
                {
                    Go(34.8, 8, 0.5, true);
                    Go(Nodes[0, 0], Nodes[0, 1]);
                }
                return;
            }

            // 在游乐园里
            if (act != Act.None && ContinueAct(sim, self, x, y, z)) return;
            act = Act.None;
            if (tripLeft <= 0)
            {
                tripReturning = true;
                RouteFromHere(x, y, z, 0);
                Go(34.8, 8);
                Go(15, 8, 0.5, true);
                Go(12.5, 7.5);
                return;
            }
            if (tripLeft != int.MaxValue) tripLeft--;
            act = (Act)(actCursor++ % ActCount);
            actStage = 0;
            AddLeg(Op.Wait, x, z, 0, Pause(sim, 20 + Next(50)));
            if (!ContinueAct(sim, self, x, y, z)) act = Act.None;
        }

        static bool SwingTaken(PartySim sim, int index)
        {
            for (int i = 0; i < sim.Players.Count; i++)
                if (sim.Players[i].Ride.Is(RideKind.Swing, index)) return true;
            return false;
        }

        /// <summary>给当前活动加下一段腿；活动结束返回 false。</summary>
        bool ContinueAct(PartySim sim, PartyPlayer self, double x, double y, double z)
        {
            int stage = actStage++;
            switch (act)
            {
                case Act.Slide:
                    if (stage > 0) return false;
                    RouteFromHere(x, y, z, 12);
                    AddLeg(Op.Climb, 38, -5.6, 0, 500, 0.3);
                    AddLeg(Op.RideOut, 38, -10, 0, 400);
                    AddLeg(Op.Wait, 38, -10.5, 0, 20);
                    Go(Nodes[9, 0], Nodes[9, 1]);
                    return true;

                case Act.Trampoline:
                {
                    if (stage > 0) return false;
                    RouteFromHere(x, y, z, 6);
                    double tx = 43 + 2 * Next(2);
                    Go(tx, -9.8);
                    Go(tx, -8, 0.3);
                    AddLeg(Op.Bounce, tx, -8, 0, 200 + Next(120));
                    AddLeg(Op.Wait, tx, -8, 0, 110);
                    Go(tx, -10.3);
                    Go(Nodes[6, 0], Nodes[6, 1]);
                    return true;
                }

                case Act.Swing:
                    if (stage == 0)
                    {
                        RouteFromHere(x, y, z, 13);
                        return true;
                    }
                    if (stage == 1)
                    {
                        swingIndex = seed % 2;
                        if (SwingTaken(sim, swingIndex)) swingIndex = 1 - swingIndex;
                        double sx = 50 + 2 * swingIndex;
                        if (SwingTaken(sim, swingIndex))
                        {
                            // 两个座位都有人：站在后面推一会儿
                            Go(sx, -8.5, 0.25);
                            AddLeg(Op.Use, sx, -8.5, UsePush, 150);
                            actStage = 3;
                            return true;
                        }
                        Go(sx, -8.3, 0.3);
                        AddLeg(Op.Use, sx, -7.0, UseBoard, 150);
                        AddLeg(Op.RideOut, sx, -7, 240 + Next(150), 700);
                        AddLeg(Op.Wait, sx, -7, 0, 45);
                        return true;
                    }
                    if (stage == 2)
                    {
                        // 跳出去以后落在秋千前面还是后面，回到大路的走法不一样
                        if (z > -7.1)
                        {
                            Go(Clamp(x, 49.3, 52.7), -4.2);
                            Go(Nodes[3, 0], Nodes[3, 1]);
                        }
                        else Go(Nodes[13, 0], Nodes[13, 1]);
                        return true;
                    }
                    if (stage == 3)
                    {
                        Go(Nodes[13, 0], Nodes[13, 1]);
                        return true;
                    }
                    return false;

                case Act.Coaster:
                    if (stage == 0)
                    {
                        RouteFromHere(x, y, z, 3);
                        Go(49.5 + Next(30) / 10.0, 3.2, 0.3);
                        AddLeg(Op.Use, legs[legs.Count - 1].X, 3.2, UseCoaster, 1500);
                        AddLeg(Op.RideOut, 51, 4.3, 0, 2400);
                        AddLeg(Op.Wait, 51, 4.3, 0, 12);
                        return true;
                    }
                    if (stage == 1)
                    {
                        Go(Clamp(x, 48.5, 53.5), 2.4);
                        Go(Nodes[3, 0], Nodes[3, 1]);
                        return true;
                    }
                    return false;

                case Act.Cafe:
                    if (stage == 0)
                    {
                        RouteFromHere(x, y, z, 8);
                        Go(50, -14.3, 0.3);
                        Go(50, -17.3, 0.3);
                        AddLeg(Op.Use, 50, -17.3, UseItem, 150);
                        return true;
                    }
                    if (stage == 1)
                    {
                        // 挑一把靠过道的空椅子（靠墙的那几把要从桌子缝里挤进去）
                        int[] inner = { 3, 5, 6, 8 };
                        int start = Next(inner.Length), chair = -1;
                        for (int i = 0; i < inner.Length && chair < 0; i++)
                        {
                            int candidate = inner[(start + i) % inner.Length];
                            if (candidate < sim.Seats.Count && !sim.Seats[candidate].Occupied) chair = candidate;
                        }
                        if (chair < 0) return true;
                        double sx = sim.Park.Seats[chair].Position.X.ToDouble(), sz = sim.Park.Seats[chair].Position.Z.ToDouble();
                        double standX = sx < 50 ? sx + 0.9 : sx - 0.9;
                        Go(50, sz, 0.3);
                        Go(standX, sz, 0.25);
                        AddLeg(Op.Use, standX, sz, UseBoard, 120);
                        AddLeg(Op.RideOut, sx, sz, Pause(sim, 160 + Next(200)), 900);
                        AddLeg(Op.Wait, sx, sz, 0, 15);
                        return true;
                    }
                    if (stage == 2)
                    {
                        Go(50, Clamp(z, -17.3, -14.3), 0.3);
                        Go(50, -14.3, 0.3);
                        Go(Nodes[8, 0], Nodes[8, 1]);
                        return true;
                    }
                    return false;

                case Act.Swim:
                    if (stage > 0) return false;
                    if (Next(2) == 0)
                    {
                        RouteFromHere(x, y, z, 11);
                        Go(66, -4.5);
                        Go(66, -7, 0.5);
                        Go(70, -10, 0.5);
                        Go(66, -14, 0.5);
                        Go(69, -8, 0.5);
                    }
                    else
                    {
                        // 从水滑梯滑下去
                        RouteFromHere(x, y, z, 4);
                        Go(58.25, -0.5, 0.3);
                        AddLeg(Op.Climb, 58.25, -6.6, 0, 700, 0.3);
                        AddLeg(Op.RideOut, 66, -16, 0, 500);
                        AddLeg(Op.Wait, 66, -16, 0, 40);
                        Go(68, -10, 0.5);
                    }
                    Go(67, -5.7, 0.5);
                    AddLeg(Op.Leap, 67, -4.3, 0, 400);
                    Go(Nodes[11, 0], Nodes[11, 1]);
                    return true;

                case Act.Rockery:
                    if (stage > 0) return false;
                    RouteFromHere(x, y, z, 5);
                    AddLeg(Op.Climb, 67, 12, 0, 1100, 0.5);
                    AddLeg(Op.Wait, 67, 12, 0, Pause(sim, 50 + Next(40)), 0.4, false, true);
                    Go(67, 4.5, 0.5);
                    Go(Nodes[5, 0], Nodes[5, 1]);
                    return true;
            }
            return false;
        }

        void Steer(ref PartyInput input, double dx, double dz, double distance)
        {
            if (distance < 1e-6) return;
            input.X = (sbyte)Math.Round(dx / distance * 127);
            input.Z = (sbyte)Math.Round(dz / distance * 127);
        }

        void PulseJump(ref PartyInput input)
        {
            if (!jumpLast) input.Buttons |= PartyInput.Jump;
        }

        /// <summary>
        /// 游乐园行程的每帧决策。返回 true 表示这一帧的输入已经定了；false 表示交给主城那套逻辑
        /// （可能带着 forcedTarget：必须先走到主城的桥头）。
        /// </summary>
        bool ParkThink(PartySim sim, int playerId, FixBody me, PartyPlayer self, ref PartyInput input)
        {
            forcedTarget = false;
            if (!tripActive)
            {
                if (!self.Ride.Riding) return false;
                // 不小心坐上了什么（比如被撞进滑梯入口）：能下就下
                if (self.Ride.Kind != RideKind.Slide && self.Ride.Kind != RideKind.WaterSlide) PulseJump(ref input);
                jumpLast = input.Has(PartyInput.Jump);
                return true;
            }

            double x = me.Position.X.ToDouble(), y = me.Position.Y.ToDouble(), z = me.Position.Z.ToDouble();
            double moved = Math.Sqrt((x - parkLastX) * (x - parkLastX) + (z - parkLastZ) * (z - parkLastZ));
            parkLastX = x;
            parkLastZ = z;
            if (hopCooldown > 0) hopCooldown--;
            // 被传走了（掉海重生）：原来的计划作废
            if (moved > 4 && !self.Ride.Riding) AbortPlan();

            if (legIndex >= legs.Count)
            {
                Plan(sim, self, x, y, z);
                if (!tripActive) return false;
            }
            if (legIndex >= legs.Count)
            {
                jumpLast = grabLast = false;
                return true;
            }

            Leg leg = legs[legIndex];
            legTicks++;
            double dx = leg.X - x, dz = leg.Z - z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            bool done = false, abort = false;
            bool blocked = self.State == PartyPlayerState.Stunned || self.State == PartyPlayerState.GetUp;

            switch (leg.Op)
            {
                case Op.MainTo:
                    if (distance < leg.Radius) done = true;
                    else if (legTicks > leg.Limit) abort = true;
                    else if (x > 33.5) done = true;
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
                    if (self.Ride.Riding)
                    {
                        // 上台阶是为了坐上去；平路上不小心坐上了别的东西就下来
                        if (leg.Op == Op.Climb) done = true;
                        else if (self.Ride.Kind != RideKind.Slide && self.Ride.Kind != RideKind.WaterSlide) PulseJump(ref input);
                        break;
                    }
                    if (distance < leg.Radius && (leg.Op == Op.Go || me.Grounded)) { done = true; break; }
                    if (legTicks > leg.Limit) { abort = true; break; }
                    Steer(ref input, dx, dz, distance);
                    if (leg.Sprint) input.Buttons |= PartyInput.Sprint;
                    if (blocked) break;
                    legStuck = moved < 0.02 ? legStuck + 1 : 0;
                    if (leg.Op == Op.Climb)
                    {
                        if (legStuck >= 1 && me.Grounded) PulseJump(ref input);
                    }
                    else if (legStuck > 18 && hopCooldown == 0 && (me.Grounded || self.Water.State == WaterState.Swimming))
                    {
                        // 平路上被什么挡住了（矮台阶、池沿）：跳一下
                        PulseJump(ref input);
                        if (input.Has(PartyInput.Jump)) hopCooldown = 25;
                    }
                    if (legStuck > 150) abort = true;
                    break;

                case Op.Use:
                {
                    bool holding = sim.TryGetHeldItem(playerId, out _);
                    if (leg.Arg == UseItem ? holding : (leg.Arg != UsePush && self.Ride.Riding)) { done = true; break; }
                    if (legTicks > leg.Limit) { done = true; break; }
                    if (distance > 0.2) Steer(ref input, dx, dz, distance);
                    bool ready = leg.Arg != UseCoaster || sim.Coaster.CanBoard;
                    if (leg.Arg == UseBoard && legTicks > 20 && distance > 0.8) { done = true; break; }
                    if (ready && distance < 0.7 && !grabLast && legTicks % 6 == 0 && !blocked &&
                        sim.Physics.FindGrabTarget(playerId, new FixVec3(self.FacingX, Fix64.Zero, self.FacingZ), Fix64.FromRatio(17, 10)) == 0)
                        input.Buttons |= PartyInput.Grab;
                    break;
                }

                case Op.RideOut:
                    if (!self.Ride.Riding) { done = true; break; }
                    if (legTicks == 1) rideLaps = sim.Coaster.Laps;
                    switch (self.Ride.Kind)
                    {
                        case RideKind.Swing:
                            if (legTicks < leg.Arg) input.Z = 127;
                            else PulseJump(ref input);
                            break;
                        case RideKind.Coaster:
                            if (sim.Coaster.CanLeave && (sim.Coaster.Laps > rideLaps || legTicks > leg.Limit)) PulseJump(ref input);
                            break;
                        case RideKind.Seat:
                            if (legTicks > leg.Arg) PulseJump(ref input);
                            break;
                    }
                    break;

                case Op.Bounce:
                    if (legTicks > leg.Limit) { done = true; break; }
                    if (distance > 0.25) Steer(ref input, dx, dz, distance);
                    input.Buttons |= PartyInput.Jump;
                    break;

                case Op.Leap:
                    if (me.Grounded && self.Water.State == WaterState.Land && y > -0.1) { done = true; break; }
                    if (legTicks > leg.Limit) { abort = true; break; }
                    Steer(ref input, dx, dz, distance);
                    if (legTicks % 4 == 0) PulseJump(ref input);
                    break;

                case Op.Wait:
                    if (legTicks > leg.Limit) { done = true; break; }
                    if (leg.Emote && legTicks > 8 && legTicks < 14 && me.Grounded) input.Emote = (byte)(1 + seed % PartyInput.MaxEmote);
                    break;
            }

            if (abort) AbortPlan();
            else if (done)
            {
                legIndex++;
                legTicks = 0;
                legStuck = 0;
            }
            jumpLast = input.Has(PartyInput.Jump);
            grabLast = input.Has(PartyInput.Grab);
            return true;
        }
    }
}
