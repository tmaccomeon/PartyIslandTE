using System;
using System.Collections.Generic;
using System.Text;
using LobbySync.Physics;

namespace LobbySync.Tests
{
    /// <summary>物理模块的自动化测试：动态道具、运动平台、传送带、冲量、触发区、抓举投掷、确定性。</summary>
    public static class PhysicsTestCases
    {
        static readonly Fix64 Dt30 = Fix64.FromRatio(1, 30);

        public static List<KeyValuePair<string, Action>> All()
        {
            return new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("物理·动态道具：推箱子（重的更费劲）、箱子靠摩擦停下、球会弹会滚、箱子撞箱子、站到箱子上", Props),
                new KeyValuePair<string, Action>("物理·运动平台带着人和箱子走、升降平台、传送带、冲量弹跳", PlatformAndConveyor),
                new KeyValuePair<string, Action>("物理·触发区：进入、停留、离开事件，顺序固定", Triggers),
                new KeyValuePair<string, Action>("物理·抓举和投掷：举起、跟随、扔出、举的人消失后自动放下", GrabAndThrow),
                new KeyValuePair<string, Action>("物理·全部新能力混在一起跑 1800 帧：两个世界逐帧哈希相同，快照恢复后继续相同", Determinism)
            };
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static void Props()
        {
            var world = new FixPhysicsWorld();
            FixBody walker = world.AddBody(1, FixVec3.Zero, Fix64.Half, Fix64.FromInt(2));
            FixBody crate = world.AddCrate(100, FixVec3.FromInts(2, 0, 0), FixVec3.FromInts(1, 1, 1), Fix64.FromInt(3), Fix64.FromRatio(1, 5));
            for (int i = 0; i < 90; i++)
            {
                walker.MoveVelocity.X = Fix64.FromInt(4);
                world.Step(Dt30);
            }
            Check(crate.Position.X > Fix64.FromInt(4), "箱子应该被推走，实际 X=" + crate.Position.X);
            Check(walker.Position.X < Fix64.FromInt(11), "推着重箱子应该比空走慢（空走 3 秒是 12 米），实际 X=" + walker.Position.X);
            Check(walker.Position.X + walker.Radius <= crate.Position.X - crate.HalfX + Fix64.FromRatio(1, 20), "角色不应该穿进箱子");

            walker.MoveVelocity.X = Fix64.Zero;
            for (int i = 0; i < 90; i++) world.Step(Dt30);
            Fix64 rest = crate.Position.X;
            for (int i = 0; i < 30; i++) world.Step(Dt30);
            Check(crate.Position.X == rest, "没人推以后箱子应该靠摩擦停下来");

            var ballWorld = new FixPhysicsWorld();
            FixBody ball = ballWorld.AddBall(100, FixVec3.FromInts(0, 5, 0), Fix64.Half, Fix64.Half, Fix64.FromRatio(3, 5), Fix64.FromRatio(1, 50));
            bool touched = false, bounced = false;
            for (int i = 0; i < 90; i++)
            {
                ballWorld.Step(Dt30);
                if (ball.Position.Y.Raw == 0) touched = true;
                if (touched && ball.Position.Y > Fix64.One) bounced = true;
            }
            Check(bounced, "球落地后应该弹起来");
            for (int i = 0; i < 200; i++) ballWorld.Step(Dt30);
            Check(ball.Grounded, "球弹几下后应该停在地上");
            FixBody kicker = ballWorld.AddBody(1, FixVec3.FromInts(-3, 0, 0), Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 40; i++)
            {
                kicker.MoveVelocity.X = Fix64.FromInt(6);
                ballWorld.Step(Dt30);
            }
            kicker.MoveVelocity.X = Fix64.Zero;
            Fix64 kickerStop = kicker.Position.X;
            for (int i = 0; i < 30; i++) ballWorld.Step(Dt30);
            Check(ball.Position.X > kickerStop + Fix64.FromInt(2), "球被撞后应该自己滚出去一段，球 X=" + ball.Position.X + " 人 X=" + kickerStop);

            var pair = new FixPhysicsWorld();
            FixBody c1 = pair.AddCrate(100, FixVec3.FromInts(0, 0, 0), FixVec3.FromInts(1, 1, 1), Fix64.One, Fix64.FromRatio(1, 10));
            FixBody c2 = pair.AddCrate(101, FixVec3.FromInts(2, 0, 0), FixVec3.FromInts(1, 1, 1), Fix64.One, Fix64.FromRatio(1, 10));
            pair.Step(Dt30);
            pair.ApplyImpulse(c1, FixVec3.FromInts(8, 0, 0));
            for (int i = 0; i < 60; i++) pair.Step(Dt30);
            Check(c2.Position.X > Fix64.FromInt(2) + Fix64.FromRatio(1, 4), "箱子撞箱子，后一个应该被撞动，实际 X=" + c2.Position.X);
            Check(c2.Position.X - c1.Position.X >= Fix64.One - Fix64.FromRatio(1, 50), "两个箱子不应该重叠");

            var stand = new FixPhysicsWorld();
            FixBody baseCrate = stand.AddCrate(100, FixVec3.Zero, FixVec3.FromInts(2, 1, 2), Fix64.FromInt(3), Fix64.FromRatio(1, 5));
            FixBody jumper = stand.AddBody(1, FixVec3.FromInts(0, 4, 0), Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 60; i++) stand.Step(Dt30);
            Check(jumper.Grounded && jumper.GroundKind == FixGround.Body && jumper.Position.Y == Fix64.One, "角色应该能站在箱子上，实际 Y=" + jumper.Position.Y);
            Check(baseCrate.Position.X.Raw == 0 && baseCrate.Position.Z.Raw == 0, "被踩着的箱子不应该被挤走");
        }

        static void PlatformAndConveyor()
        {
            var world = new FixPhysicsWorld();
            world.AddPlatform(new FixPlatform { Size = FixVec3.FromInts(3, 1, 3), From = FixVec3.FromInts(-1, 2, -1), To = FixVec3.FromInts(9, 2, -1), PeriodTicks = 120 });
            FixBody rider = world.AddBody(1, new FixVec3(Fix64.Zero, Fix64.FromRatio(7, 2), Fix64.Half), Fix64.FromRatio(2, 5), Fix64.FromInt(2));
            FixBody cargo = world.AddCrate(100, new FixVec3(Fix64.FromRatio(5, 4), Fix64.FromRatio(7, 2), Fix64.Zero), FixVec3.FromInts(1, 1, 1), Fix64.One, Fix64.FromRatio(1, 5));
            for (int i = 0; i < 20; i++) world.Step(Dt30);
            Fix64 offset = rider.Position.X - world.Platforms[0].Current.X;
            for (int i = 0; i < 40; i++) world.Step(Dt30);
            Check(rider.Grounded && rider.GroundKind == FixGround.Platform, "角色应该站在平台上");
            Check(rider.Position.X > Fix64.FromInt(8), "平台走到另一头，角色应该被带过去，实际 X=" + rider.Position.X);
            Check(cargo.Position.X > Fix64.FromInt(9), "平台上的箱子也应该被带过去，实际 X=" + cargo.Position.X);
            for (int i = 0; i < 60; i++) world.Step(Dt30);
            Check(Fix64.Abs(rider.Position.X - world.Platforms[0].Current.X - offset) < Fix64.FromRatio(1, 50), "来回一趟后角色在平台上的相对位置不应该变，实际 X=" + rider.Position.X);
            Check(rider.Position.X < Fix64.One, "平台回到起点，角色应该跟着回来，实际 X=" + rider.Position.X);

            var lift = new FixPhysicsWorld();
            lift.AddPlatform(new FixPlatform { Size = FixVec3.FromInts(2, 1, 2), From = FixVec3.FromInts(-1, 0, -1), To = FixVec3.FromInts(-1, 4, -1), PeriodTicks = 120 });
            FixBody passenger = lift.AddBody(1, FixVec3.FromInts(0, 2, 0), Fix64.Half, Fix64.FromInt(2));
            Fix64 highest = Fix64.Zero;
            for (int i = 0; i < 120; i++)
            {
                lift.Step(Dt30);
                if (passenger.Position.Y > highest) highest = passenger.Position.Y;
            }
            Check(highest >= Fix64.FromInt(5) - Fix64.FromRatio(1, 10), "升降平台应该把角色抬到最高处，实际最高 " + highest);
            Check(passenger.Position.Y < Fix64.FromRatio(3, 2), "平台降回来，角色应该跟着下来，实际 Y=" + passenger.Position.Y);

            var belt = new FixPhysicsWorld();
            belt.AddBox(new FixBox(FixVec3.FromInts(-2, 0, -1), FixVec3.FromInts(8, 1, 1)) { SurfaceVelocity = FixVec3.FromInts(3, 0, 0) });
            FixBody idle = belt.AddBody(1, FixVec3.FromInts(0, 1, 0), Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 31; i++) belt.Step(Dt30);
            Check(Fix64.Abs(idle.Position.X - Fix64.FromInt(3)) < Fix64.FromRatio(1, 5), "站在传送带上 1 秒应该被带走 3 米，实际 " + idle.Position.X);

            var pad = new FixPhysicsWorld();
            FixBody hopper = pad.AddBody(1, FixVec3.Zero, Fix64.Half, Fix64.FromInt(2));
            pad.Step(Dt30);
            pad.ApplyImpulse(hopper, FixVec3.FromInts(0, 15, 0));
            Fix64 peak = Fix64.Zero;
            for (int i = 0; i < 60; i++)
            {
                pad.Step(Dt30);
                if (hopper.Position.Y > peak) peak = hopper.Position.Y;
            }
            Check(peak > Fix64.FromInt(4) && peak < Fix64.FromInt(5), "向上 15 的冲量应该弹到约 4.5 米高，实际 " + peak);
            Check(hopper.Grounded, "弹起后应该落回地面");
        }

        static void Triggers()
        {
            var world = new FixPhysicsWorld();
            world.AddTrigger(7, new FixBox(FixVec3.FromInts(4, 0, -2), FixVec3.FromInts(6, 3, 2)));
            world.AddTrigger(3, new FixBox(FixVec3.FromInts(4, 0, -2), FixVec3.FromInts(10, 3, 2)));
            FixBody b2 = world.AddBody(2, FixVec3.FromInts(0, 0, 1), Fix64.FromRatio(2, 5), Fix64.FromInt(2));
            FixBody b1 = world.AddBody(1, FixVec3.FromInts(0, 0, -1), Fix64.FromRatio(2, 5), Fix64.FromInt(2));
            var log = new StringBuilder();
            string firstEnter = null;
            for (int i = 0; i < 130; i++)
            {
                b1.MoveVelocity.X = Fix64.FromInt(3);
                b2.MoveVelocity.X = Fix64.FromInt(3);
                world.Step(Dt30);
                var frame = new StringBuilder();
                foreach (FixTriggerEvent e in world.TriggerEvents)
                    if (e.Kind != FixTriggerEventKind.Stay) frame.Append(e.Kind).Append(e.TriggerId).Append('/').Append(e.BodyId).Append(' ');
                if (frame.Length > 0 && firstEnter == null) firstEnter = frame.ToString();
                log.Append(frame);
                if (i == 50)
                {
                    Check(world.IsInside(3, 1) && world.IsInside(3, 2), "第 50 帧两个角色都应该在大触发区里");
                    int stays = 0;
                    foreach (FixTriggerEvent e in world.TriggerEvents)
                        if (e.Kind == FixTriggerEventKind.Stay) stays++;
                    Check(stays >= 2, "停留在触发区里应该每帧有停留事件");
                }
            }
            Check(firstEnter == "Enter3/1 Enter3/2 Enter7/1 Enter7/2 ", "进入事件应该按触发区 Id、物体 Id 排序，实际：" + firstEnter);
            string all = log.ToString();
            Check(all.Contains("Exit7/1") && all.Contains("Exit7/2") && all.Contains("Exit3/1") && all.Contains("Exit3/2"), "走出去应该有离开事件，实际：" + all);

            var removal = new FixPhysicsWorld();
            removal.AddTrigger(1, new FixBox(FixVec3.FromInts(-2, 0, -2), FixVec3.FromInts(2, 3, 2)));
            removal.AddBody(5, FixVec3.Zero, Fix64.Half, Fix64.FromInt(2));
            removal.Step(Dt30);
            Check(removal.IsInside(1, 5), "站在触发区里应该算在里面");
            removal.RemoveBody(5);
            removal.Step(Dt30);
            Check(!removal.IsInside(1, 5), "物体被移除后不应该还算在触发区里");
            Check(removal.TriggerEvents.Count == 1 && removal.TriggerEvents[0].Kind == FixTriggerEventKind.Exit, "物体被移除应该产生一次离开事件");
        }

        static void GrabAndThrow()
        {
            var world = new FixPhysicsWorld();
            FixBody holder = world.AddBody(1, FixVec3.Zero, Fix64.Half, Fix64.FromInt(2));
            FixBody other = world.AddBody(2, new FixVec3(Fix64.FromRatio(6, 5), Fix64.Zero, Fix64.Zero), Fix64.Half, Fix64.FromInt(2));
            FixBody crate = world.AddCrate(100, FixVec3.FromInts(0, 0, 6), FixVec3.FromInts(1, 1, 1), Fix64.One, Fix64.FromRatio(1, 5));
            world.Step(Dt30);
            var forward = new FixVec3(Fix64.One, Fix64.Zero, Fix64.Zero);
            Fix64 range = Fix64.FromRatio(8, 5);
            Check(world.FindGrabTarget(1, forward, range) == 2, "面前的角色应该能被选中");
            Check(world.FindGrabTarget(1, new FixVec3(-Fix64.One, Fix64.Zero, Fix64.Zero), range) == 0, "背后的不应该被选中");
            Check(world.Grab(1, 2), "应该能举起来");
            Check(!world.Grab(2, 100) && !world.Grab(1, 100), "被举着的人不能再举别的，举着东西的人也不能再举");
            for (int i = 0; i < 30; i++)
            {
                holder.MoveVelocity.Z = Fix64.FromInt(3);
                world.Step(Dt30);
            }
            holder.MoveVelocity.Z = Fix64.Zero;
            Check(other.HeldBy == 1 && other.Position.X == holder.Position.X && other.Position.Z == holder.Position.Z && other.Position.Y >= Fix64.FromInt(2),
                "被举着的应该一直在举它的人头顶");
            Check(holder.Position.Z > Fix64.FromRatio(5, 2), "举着东西走不应该被自己头顶的东西挡住，实际 Z=" + holder.Position.Z);
            Check(world.Throw(1, FixVec3.FromInts(8, 5, 0)) == 2, "应该能扔出去");
            Check(holder.Carrying == 0 && other.HeldBy == 0, "扔出去后关系应该解除");
            for (int i = 0; i < 60; i++) world.Step(Dt30);
            Check(other.Grounded && other.Position.X > holder.Position.X + Fix64.FromInt(4), "被扔出去的应该落在几米外，实际 X=" + other.Position.X);

            Check(world.Grab(1, 100), "举起箱子");
            world.Step(Dt30);
            Check(crate.Position.Y >= Fix64.FromInt(2), "箱子应该在头顶");
            world.RemoveBody(1);
            Check(crate.HeldBy == 0, "举的人消失后，被举的应该自动放下");
            for (int i = 0; i < 40; i++) world.Step(Dt30);
            Check(crate.Grounded, "放下后应该落到地上");
        }

        static FixPhysicsWorld CreateMixedWorld()
        {
            var w = new FixPhysicsWorld(new FixPhysicsConfig { GroundEnabled = false, ClampToWorld = false });
            w.AddBox(new FixBox(FixVec3.FromInts(-10, -1, -10), FixVec3.FromInts(10, 0, 10)));
            w.AddBox(new FixBox(FixVec3.FromInts(2, 0, 2), FixVec3.FromInts(5, 1, 3)) { SurfaceVelocity = FixVec3.FromInts(2, 0, 0) });
            w.AddPlatform(new FixPlatform { Size = FixVec3.FromInts(2, 1, 2), From = FixVec3.FromInts(-6, 0, -6), To = FixVec3.FromInts(-6, 3, 2), PeriodTicks = 90 });
            w.AddTrigger(1, new FixBox(FixVec3.FromInts(-3, 0, -3), FixVec3.FromInts(3, 4, 3)));
            return w;
        }

        static void Populate(FixPhysicsWorld w)
        {
            for (int id = 1; id <= 6; id++) w.AddBody(id, FixVec3.FromInts(id * 2 - 7, 1, id % 3 - 1), Fix64.Half, Fix64.FromRatio(3, 2));
            w.AddCrate(100, FixVec3.FromInts(0, 0, 4), FixVec3.FromInts(1, 1, 1), Fix64.FromInt(2), Fix64.FromRatio(1, 5));
            w.AddCrate(101, FixVec3.FromInts(-2, 0, -4), FixVec3.FromInts(1, 1, 1), Fix64.FromInt(2), Fix64.FromRatio(1, 5));
            w.AddBall(102, FixVec3.FromInts(1, 3, -2), Fix64.Half, Fix64.Half, Fix64.FromRatio(3, 5), Fix64.FromRatio(1, 30));
        }

        static void Determinism()
        {
            FixPhysicsWorld a = CreateMixedWorld(), b = CreateMixedWorld(), c = null;
            Populate(a);
            Populate(b);
            var writer = new ByteWriter();
            Func<FixPhysicsWorld, ulong> hash = w =>
            {
                writer.Reset();
                w.Save(writer);
                return StateHash.Compute(writer.ToSegment());
            };
            int grabs = 0, throws = 0, fallen = 0, events = 0;
            var worlds = new List<FixPhysicsWorld> { a, b };
            for (int frame = 1; frame <= 1800; frame++)
            {
                foreach (FixPhysicsWorld w in worlds)
                {
                    for (int id = 1; id <= 6; id++)
                    {
                        FixBody body = w.GetBody(id);
                        TestInput input = TestSim.Script(id * 7, frame);
                        body.MoveVelocity.X = Fix64.FromInt(input.X) / 127 * 5;
                        body.MoveVelocity.Z = Fix64.FromInt(input.Z) / 127 * 5;
                        if (input.Jump && body.Grounded) w.ApplyImpulse(body, FixVec3.FromInts(0, 8, 0));
                        if ((frame + id * 13) % 97 != 0) continue;
                        var forward = new FixVec3(Fix64.FromInt(input.X) / 127, Fix64.Zero, Fix64.FromInt(input.Z) / 127);
                        if (body.Carrying != 0)
                        {
                            w.Throw(id, forward * Fix64.FromInt(8) + FixVec3.FromInts(0, 5, 0));
                            if (w == a) throws++;
                        }
                        else
                        {
                            int target = w.FindGrabTarget(id, forward, Fix64.FromInt(2));
                            if (target != 0 && w.Grab(id, target) && w == a) grabs++;
                        }
                    }
                    w.Step(Dt30);
                    for (int i = 0; i < w.Bodies.Count; i++)
                    {
                        FixBody body = w.Bodies[i];
                        if (body.Position.Y > Fix64.FromInt(-12) || body.HeldBy != 0) continue;
                        body.Position = FixVec3.FromInts(0, 3, 0);
                        body.Velocity = FixVec3.Zero;
                        if (w == a) fallen++;
                    }
                    if (w == a) events += w.TriggerEvents.Count;
                }
                ulong expected = hash(a);
                Check(expected == hash(b), "第 " + frame + " 帧两个物理世界哈希不同");
                if (c != null) Check(expected == hash(c), "第 " + frame + " 帧从快照恢复的物理世界哈希不同");
                if (frame == 600)
                {
                    c = CreateMixedWorld();
                    writer.Reset();
                    a.Save(writer);
                    c.Load(new ByteReader(writer.ToArray()));
                    Check(hash(c) == expected, "快照恢复后哈希不同");
                    worlds.Add(c);
                }
            }
            Check(grabs >= 3 && throws >= 3, "测试过程里应该发生过抓举和投掷，实际 抓 " + grabs + " 扔 " + throws);
            Check(fallen >= 1 && events > 100, "测试过程里应该有东西掉出去过、触发过事件，实际 掉落 " + fallen + " 事件 " + events);
        }
    }
}
