using System;
using System.Collections.Generic;

namespace LobbySync.Physics
{
    public enum FixShape : byte
    {
        /// <summary>竖直圆柱（角色、球）。</summary>
        Cylinder = 0,
        /// <summary>不旋转的方盒子（箱子）。</summary>
        Box = 1
    }

    /// <summary>物体脚下踩着什么。</summary>
    public enum FixGround : byte
    {
        None = 0,
        Plane = 1,
        StaticBox = 2,
        Platform = 3,
        Body = 4
    }

    /// <summary>一个会动的物体：角色、球或箱子。Position 是底面中心。</summary>
    public sealed class FixBody
    {
        public int Id;
        public FixVec3 Position;
        /// <summary>惯性速度：受重力、摩擦、冲量影响，会一直保留。</summary>
        public FixVec3 Velocity;
        /// <summary>操控速度：每帧由你的规则设置（比如摇杆方向 × 移动速度），不受摩擦影响。</summary>
        public FixVec3 MoveVelocity;
        public FixShape Shape;
        /// <summary>圆柱半径；盒子时是水平方向较大的半边长。</summary>
        public Fix64 Radius;
        public Fix64 Height;
        /// <summary>盒子的水平半边长（Shape 为 Box 时有效）。</summary>
        public Fix64 HalfX, HalfZ;
        /// <summary>质量。互相挤开时重的少动、轻的多动。</summary>
        public Fix64 Mass = Fix64.One;
        /// <summary>是否是道具：被碰到时会获得速度滚出去或滑出去。角色一般为 false，只通过冲量获得速度。</summary>
        public bool Dynamic;
        /// <summary>站在地上时每帧损失的水平惯性速度比例（0~1）。</summary>
        public Fix64 GroundFriction;
        /// <summary>弹性（0~1）：落地和碰撞时反弹的比例。</summary>
        public Fix64 Bounce;
        public bool Grounded;
        public FixGround GroundKind;
        /// <summary>踩着的静态盒子序号、平台序号或物体 Id。</summary>
        public int GroundIndex;
        /// <summary>被谁举着（0 表示没有）。被举着的物体不参与碰撞。</summary>
        public int HeldBy;
        /// <summary>正举着谁（0 表示没有）。</summary>
        public int Carrying;
        /// <summary>
        /// 不参与碰撞（乘坐游乐设施时用）：位置完全由使用方每帧设置，世界不积分、不推挤、不被盒子挡，
        /// 别人也抓不到它、站不到它上面；触发区照常判定。
        /// </summary>
        public bool NoCollide;
        /// <summary>留给使用方的标记，框架不解释。</summary>
        public int Tag;
    }

    /// <summary>静态障碍物：轴对齐的盒子，可以挡路，也可以站上去。</summary>
    public struct FixBox
    {
        public FixVec3 Min;
        public FixVec3 Max;
        /// <summary>表面速度：站在上面的物体会被带着走（传送带）。</summary>
        public FixVec3 SurfaceVelocity;

        public FixBox(FixVec3 min, FixVec3 max)
        {
            Min = min;
            Max = max;
            SurfaceVelocity = FixVec3.Zero;
        }
    }

    /// <summary>运动平台：一个盒子在 From 和 To 之间匀速来回，位置只由世界帧数决定。</summary>
    public sealed class FixPlatform
    {
        public FixVec3 Size;
        /// <summary>最小角在路线起点和终点的位置。</summary>
        public FixVec3 From, To;
        /// <summary>来回一趟需要多少帧。</summary>
        public int PeriodTicks = 240;
        public int PhaseTicks;
        /// <summary>当前和上一帧的最小角位置（由世界维护）。</summary>
        public FixVec3 Current, Previous;

        public FixBox Box => new FixBox(Current, Current + Size);

        public FixVec3 Evaluate(int tick)
        {
            int period = Math.Max(2, PeriodTicks);
            int half = period / 2;
            int phase = (int)(((long)tick + PhaseTicks) % period);
            if (phase < 0) phase += period;
            int t = phase < half ? phase : period - phase;
            return From + (To - From) * Fix64.FromRatio(t, half);
        }
    }

    public enum FixTriggerEventKind : byte
    {
        Enter = 1,
        Stay = 2,
        Exit = 3
    }

    public struct FixTriggerEvent
    {
        public FixTriggerEventKind Kind;
        public int TriggerId;
        public int BodyId;
    }

    /// <summary>这一帧里两个物体撞到了一起。Speed 是相向速度，可用来判断撞得多重。</summary>
    public struct FixContact
    {
        public int BodyA;
        public int BodyB;
        public Fix64 Speed;
    }

    [Serializable]
    public sealed class FixPhysicsConfig
    {
        public Fix64 Gravity = Fix64.FromInt(25);
        /// <summary>是否有一个无限大的水平地面。关掉后物体可以从平台边缘掉下去。</summary>
        public bool GroundEnabled = true;
        public Fix64 GroundY = Fix64.Zero;
        /// <summary>是否把物体限制在世界边界内。</summary>
        public bool ClampToWorld = true;
        /// <summary>世界边界（以原点为中心的正方形半边长）。</summary>
        public Fix64 WorldHalfExtent = Fix64.FromInt(40);
        /// <summary>互相推挤的求解迭代次数，越大挤在一起时越稳定。</summary>
        public int PushIterations = 3;
        /// <summary>落地速度超过这个值才会反弹，避免球在地上无限小跳。</summary>
        public Fix64 BounceMinSpeed = Fix64.FromInt(2);
        /// <summary>相向速度超过这个值才记录为一次碰撞事件。</summary>
        public Fix64 ContactMinSpeed = Fix64.FromInt(1);
        /// <summary>角色之间开启柔和切向滑动错身，避免迎面顶牛或被静止角色卡死。</summary>
        public bool SoftCharacterSeparation = false;
    }

    /// <summary>
    /// 够主城用的简化确定性物理：走、跳、重力、落地、互相推挤、可推动的球和箱子、被盒子挡住或站上去、
    /// 运动平台、传送带、触发区、冲量、抓举和投掷。
    /// 全部用定点数，按 Id 固定顺序计算，所以各端结果逐位一致。
    /// 这是可选模块：你的 ISimulation 用不上物理就不要引用它。
    /// 静态盒子、平台、触发区属于关卡数据，不进快照，各端必须在创建世界时按同样的顺序添加。
    /// </summary>
    public sealed class FixPhysicsWorld
    {
        static readonly Fix64 Epsilon = Fix64.FromRatio(1, 64);

        readonly List<FixBody> bodies = new List<FixBody>();
        readonly List<FixBox> boxes = new List<FixBox>();
        readonly List<FixPlatform> platforms = new List<FixPlatform>();
        readonly List<KeyValuePair<int, FixBox>> triggers = new List<KeyValuePair<int, FixBox>>();
        readonly List<FixTriggerEvent> triggerEvents = new List<FixTriggerEvent>();
        readonly List<FixContact> contacts = new List<FixContact>();
        List<long> inside = new List<long>();
        List<long> insideScratch = new List<long>();

        public FixPhysicsWorld(FixPhysicsConfig config = null) { Config = config ?? new FixPhysicsConfig(); }

        public FixPhysicsConfig Config { get; }
        public int Tick { get; private set; }
        public IReadOnlyList<FixBody> Bodies => bodies;
        public IReadOnlyList<FixBox> Boxes => boxes;
        public IReadOnlyList<FixPlatform> Platforms => platforms;
        /// <summary>最近一次 Step 产生的触发区事件，按触发区 Id、物体 Id 升序。</summary>
        public IReadOnlyList<FixTriggerEvent> TriggerEvents => triggerEvents;
        /// <summary>最近一次 Step 产生的碰撞事件。</summary>
        public IReadOnlyList<FixContact> Contacts => contacts;

        // ---- 关卡数据 ----------------------------------------------------

        /// <summary>添加静态盒子，返回它的序号。</summary>
        public int AddBox(FixBox box)
        {
            boxes.Add(box);
            return boxes.Count - 1;
        }

        public int AddPlatform(FixPlatform platform)
        {
            platform.Current = platform.Evaluate(Tick);
            platform.Previous = platform.Current;
            platforms.Add(platform);
            return platforms.Count - 1;
        }

        /// <summary>添加触发区。Id 由你指定，事件按 Id 升序产生。</summary>
        public void AddTrigger(int triggerId, FixBox area)
        {
            int index = 0;
            while (index < triggers.Count && triggers[index].Key < triggerId) index++;
            triggers.Insert(index, new KeyValuePair<int, FixBox>(triggerId, area));
        }

        // ---- 物体 --------------------------------------------------------

        int IndexOf(int id)
        {
            int lo = 0, hi = bodies.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (bodies[mid].Id == id) return mid;
                if (bodies[mid].Id < id) lo = mid + 1; else hi = mid - 1;
            }
            return ~lo;
        }

        /// <summary>添加一个角色（圆柱）。已存在同 Id 的物体时直接返回它。Id 必须大于 0。</summary>
        public FixBody AddBody(int id, FixVec3 position, Fix64 radius, Fix64 height)
        {
            int index = IndexOf(id);
            if (index >= 0) return bodies[index];
            var body = new FixBody { Id = id, Position = position, Radius = radius, Height = height };
            bodies.Insert(~index, body);
            return body;
        }

        /// <summary>添加一个可以被推动的球（按圆柱近似）。</summary>
        public FixBody AddBall(int id, FixVec3 position, Fix64 radius, Fix64 mass, Fix64 bounce, Fix64 groundFriction)
        {
            FixBody body = AddBody(id, position, radius, radius * 2);
            body.Dynamic = true;
            body.Mass = mass;
            body.Bounce = bounce;
            body.GroundFriction = groundFriction;
            return body;
        }

        /// <summary>添加一个可以被推动的箱子（不旋转的盒子），角色可以站上去。</summary>
        public FixBody AddCrate(int id, FixVec3 position, FixVec3 size, Fix64 mass, Fix64 groundFriction)
        {
            FixBody body = AddBody(id, position, Fix64.Max(size.X, size.Z) / 2, size.Y);
            body.Shape = FixShape.Box;
            body.HalfX = size.X / 2;
            body.HalfZ = size.Z / 2;
            body.Dynamic = true;
            body.Mass = mass;
            body.GroundFriction = groundFriction;
            return body;
        }

        public bool RemoveBody(int id)
        {
            int index = IndexOf(id);
            if (index < 0) return false;
            FixBody body = bodies[index];
            if (body.Carrying != 0)
            {
                FixBody carried = GetBody(body.Carrying);
                if (carried != null) carried.HeldBy = 0;
            }
            if (body.HeldBy != 0)
            {
                FixBody holder = GetBody(body.HeldBy);
                if (holder != null) holder.Carrying = 0;
            }
            bodies.RemoveAt(index);
            return true;
        }

        public FixBody GetBody(int id)
        {
            int index = IndexOf(id);
            return index >= 0 ? bodies[index] : null;
        }

        /// <summary>施加冲量：速度立刻改变“冲量 ÷ 质量”。弹跳垫、击飞都用它。</summary>
        public void ApplyImpulse(FixBody body, FixVec3 impulse)
        {
            if (body == null || body.Mass.Raw <= 0) return;
            body.Velocity += new FixVec3(impulse.X / body.Mass, impulse.Y / body.Mass, impulse.Z / body.Mass);
            if (impulse.Y.Raw > 0) body.Grounded = false;
        }

        // ---- 抓举和投掷 --------------------------------------------------

        /// <summary>
        /// 在 holder 面前找一个可以举起来的物体：没被举着、自己也没举东西、高度相近、
        /// 中心离“面前 range/2 处”不超过 range。返回最近的那个的 Id（一样近取 Id 小的），没有返回 0。
        /// </summary>
        public int FindGrabTarget(int holderId, FixVec3 forward, Fix64 range)
        {
            FixBody holder = GetBody(holderId);
            if (holder == null) return 0;
            Fix64 px = holder.Position.X + forward.X * range / 2;
            Fix64 pz = holder.Position.Z + forward.Z * range / 2;
            Fix64 best = range * range;
            int found = 0;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                if (b.Id == holderId || b.HeldBy != 0 || b.Carrying != 0 || b.NoCollide) continue;
                if (b.Position.Y > holder.Position.Y + holder.Height || b.Position.Y + b.Height < holder.Position.Y) continue;
                Fix64 dx = b.Position.X - px, dz = b.Position.Z - pz;
                Fix64 sqr = dx * dx + dz * dz;
                if (sqr < best)
                {
                    best = sqr;
                    found = b.Id;
                }
            }
            return found;
        }

        /// <summary>举起一个物体。被举着的物体会跟在举它的人头顶，不参与碰撞。</summary>
        public bool Grab(int holderId, int targetId)
        {
            FixBody holder = GetBody(holderId), target = GetBody(targetId);
            if (holder == null || target == null || holder == target) return false;
            if (holder.HeldBy != 0 || holder.Carrying != 0 || target.HeldBy != 0 || target.Carrying != 0) return false;
            holder.Carrying = targetId;
            target.HeldBy = holderId;
            PlaceHeld(target, holder);
            return true;
        }

        /// <summary>把举着的物体以给定速度扔出去。返回被扔出去的物体 Id，没举东西返回 0。</summary>
        public int Throw(int holderId, FixVec3 velocity)
        {
            FixBody holder = GetBody(holderId);
            if (holder == null || holder.Carrying == 0) return 0;
            int targetId = holder.Carrying;
            FixBody target = GetBody(targetId);
            holder.Carrying = 0;
            if (target == null) return 0;
            target.HeldBy = 0;
            target.Velocity = velocity;
            target.MoveVelocity = FixVec3.Zero;
            target.Grounded = false;
            return targetId;
        }

        /// <summary>放下举着的物体（速度为零）。</summary>
        public int Release(int holderId) => Throw(holderId, FixVec3.Zero);

        static void PlaceHeld(FixBody target, FixBody holder)
        {
            target.Position = new FixVec3(holder.Position.X, holder.Position.Y + holder.Height + Epsilon, holder.Position.Z);
            target.Velocity = FixVec3.Zero;
            target.MoveVelocity = FixVec3.Zero;
            target.Grounded = false;
            target.GroundKind = FixGround.None;
        }

        // ---- 推进一帧 ----------------------------------------------------

        public void Step(Fix64 dt)
        {
            Tick++;
            contacts.Clear();
            for (int i = 0; i < platforms.Count; i++)
            {
                platforms[i].Previous = platforms[i].Current;
                platforms[i].Current = platforms[i].Evaluate(Tick);
            }

            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                if (b.HeldBy != 0 || b.NoCollide) continue;
                Integrate(b, dt);
            }

            for (int iteration = 0; iteration < Config.PushIterations; iteration++)
            {
                for (int i = 0; i < bodies.Count; i++)
                {
                    if (bodies[i].HeldBy != 0 || bodies[i].NoCollide) continue;
                    for (int j = i + 1; j < bodies.Count; j++)
                    {
                        if (bodies[j].HeldBy != 0 || bodies[j].NoCollide) continue;
                        Separate(bodies[i], bodies[j], iteration == 0);
                    }
                }
            }

            Fix64 limit = Config.WorldHalfExtent;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                if (b.HeldBy != 0 || b.NoCollide) continue;
                long hxRaw = (b.Shape == FixShape.Box ? b.HalfX : b.Radius).Raw;
                long hzRaw = (b.Shape == FixShape.Box ? b.HalfZ : b.Radius).Raw;
                long byMin = b.Position.Y.Raw, byMax = byMin + b.Height.Raw;
                long bxMin = b.Position.X.Raw - hxRaw, bxMax = b.Position.X.Raw + hxRaw;
                long bzMin = b.Position.Z.Raw - hzRaw, bzMax = b.Position.Z.Raw + hzRaw;
                for (int k = 0; k < boxes.Count; k++)
                {
                    FixBox box = boxes[k];
                    if (byMin >= box.Max.Y.Raw || byMax <= box.Min.Y.Raw ||
                        bxMax <= box.Min.X.Raw || bxMin >= box.Max.X.Raw ||
                        bzMax <= box.Min.Z.Raw || bzMin >= box.Max.Z.Raw) continue;
                    PushOutOfBox(b, box);
                    bxMin = b.Position.X.Raw - hxRaw; bxMax = b.Position.X.Raw + hxRaw;
                    bzMin = b.Position.Z.Raw - hzRaw; bzMax = b.Position.Z.Raw + hzRaw;
                }
                for (int k = 0; k < platforms.Count; k++) PushOutOfBox(b, platforms[k].Box);
                if (Config.ClampToWorld)
                {
                    Fix64 hx = b.Shape == FixShape.Box ? b.HalfX : b.Radius;
                    Fix64 hz = b.Shape == FixShape.Box ? b.HalfZ : b.Radius;
                    b.Position.X = Fix64.Clamp(b.Position.X, -limit + hx, limit - hx);
                    b.Position.Z = Fix64.Clamp(b.Position.Z, -limit + hz, limit - hz);
                }
            }

            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                if (b.HeldBy == 0) continue;
                FixBody holder = GetBody(b.HeldBy);
                if (holder == null || holder.Carrying != b.Id) b.HeldBy = 0;
                else PlaceHeld(b, holder);
            }

            UpdateTriggers();
        }

        void Integrate(FixBody b, Fix64 dt)
        {
            if (b.Grounded)
            {
                if (b.GroundKind == FixGround.StaticBox && b.GroundIndex < boxes.Count)
                    b.Position += boxes[b.GroundIndex].SurfaceVelocity * dt;
                else if (b.GroundKind == FixGround.Platform && b.GroundIndex < platforms.Count)
                    b.Position += platforms[b.GroundIndex].Current - platforms[b.GroundIndex].Previous;

                if (b.GroundFriction.Raw > 0)
                {
                    Fix64 keep = Fix64.One - b.GroundFriction;
                    b.Velocity.X *= keep;
                    b.Velocity.Z *= keep;
                }
            }

            Fix64 previousY = b.Position.Y;
            b.Velocity.Y -= Config.Gravity * dt;
            b.Position += (b.Velocity + b.MoveVelocity) * dt;
            b.Grounded = false;
            b.GroundKind = FixGround.None;
            b.GroundIndex = 0;

            long hxRaw = (b.Shape == FixShape.Box ? b.HalfX : b.Radius).Raw;
            long hzRaw = (b.Shape == FixShape.Box ? b.HalfZ : b.Radius).Raw;
            long bxMin = b.Position.X.Raw - hxRaw, bxMax = b.Position.X.Raw + hxRaw;
            long bzMin = b.Position.Z.Raw - hzRaw, bzMax = b.Position.Z.Raw + hzRaw;
            for (int k = 0; k < boxes.Count; k++)
            {
                FixBox box = boxes[k];
                if (bxMax <= box.Min.X.Raw || bxMin >= box.Max.X.Raw ||
                    bzMax <= box.Min.Z.Raw || bzMin >= box.Max.Z.Raw) continue;
                ResolveBox(b, box, previousY, box.Max.Y, FixGround.StaticBox, k);
                bxMin = b.Position.X.Raw - hxRaw; bxMax = b.Position.X.Raw + hxRaw;
                bzMin = b.Position.Z.Raw - hzRaw; bzMax = b.Position.Z.Raw + hzRaw;
            }
            for (int k = 0; k < platforms.Count; k++)
                ResolveBox(b, platforms[k].Box, previousY, platforms[k].Previous.Y + platforms[k].Size.Y, FixGround.Platform, k);

            if (b.Shape == FixShape.Cylinder)
            {
                for (int k = 0; k < bodies.Count; k++)
                {
                    FixBody other = bodies[k];
                    if (other == b || other.Shape != FixShape.Box || other.HeldBy != 0 || other.NoCollide) continue;
                    Fix64 top = other.Position.Y + other.Height;
                    if (previousY < top - Epsilon || b.Position.Y > top || b.Velocity.Y.Raw > 0) continue;
                    var area = new FixBox(
                        new FixVec3(other.Position.X - other.HalfX, other.Position.Y, other.Position.Z - other.HalfZ),
                        new FixVec3(other.Position.X + other.HalfX, top, other.Position.Z + other.HalfZ));
                    if (OverlapsXZ(b, area)) Land(b, top, FixGround.Body, other.Id);
                }
            }

            if (Config.GroundEnabled && b.Position.Y <= Config.GroundY) Land(b, Config.GroundY, FixGround.Plane, 0);
        }

        void Land(FixBody b, Fix64 y, FixGround kind, int index)
        {
            b.Position.Y = y;
            if (b.Bounce.Raw > 0 && b.Velocity.Y < -Config.BounceMinSpeed)
            {
                b.Velocity.Y = -(b.Velocity.Y * b.Bounce);
                return;
            }
            if (b.Velocity.Y.Raw < 0) b.Velocity.Y = Fix64.Zero;
            b.Grounded = true;
            b.GroundKind = kind;
            b.GroundIndex = index;
        }

        static bool OverlapsXZ(FixBody b, FixBox box)
        {
            if (b.Shape == FixShape.Box)
                return b.Position.X + b.HalfX > box.Min.X && b.Position.X - b.HalfX < box.Max.X &&
                       b.Position.Z + b.HalfZ > box.Min.Z && b.Position.Z - b.HalfZ < box.Max.Z;
            Fix64 dx = b.Position.X - Fix64.Clamp(b.Position.X, box.Min.X, box.Max.X);
            Fix64 dz = b.Position.Z - Fix64.Clamp(b.Position.Z, box.Min.Z, box.Max.Z);
            return dx * dx + dz * dz < b.Radius * b.Radius;
        }

        void ResolveBox(FixBody b, FixBox box, Fix64 previousY, Fix64 previousTop, FixGround kind, int index)
        {
            if (!OverlapsXZ(b, box)) return;
            if (previousY >= previousTop - Epsilon && b.Position.Y <= box.Max.Y && b.Velocity.Y.Raw <= 0)
            {
                Land(b, box.Max.Y, kind, index);
                return;
            }
            PushOutOfBox(b, box);
        }

        static void PushOutOfBox(FixBody b, FixBox box)
        {
            if (b.Position.Y >= box.Max.Y || b.Position.Y + b.Height <= box.Min.Y) return;
            if (!OverlapsXZ(b, box)) return;

            if (b.Shape == FixShape.Cylinder)
            {
                Fix64 dx = b.Position.X - Fix64.Clamp(b.Position.X, box.Min.X, box.Max.X);
                Fix64 dz = b.Position.Z - Fix64.Clamp(b.Position.Z, box.Min.Z, box.Max.Z);
                Fix64 sqr = dx * dx + dz * dz;
                if (sqr.Raw > 0)
                {
                    Fix64 distance = Fix64.Sqrt(sqr);
                    if (distance.Raw == 0) return;
                    Fix64 push = b.Radius - distance;
                    b.Position.X += dx / distance * push;
                    b.Position.Z += dz / distance * push;
                    return;
                }
            }

            Fix64 hx = b.Shape == FixShape.Box ? b.HalfX : b.Radius;
            Fix64 hz = b.Shape == FixShape.Box ? b.HalfZ : b.Radius;
            Fix64 left = b.Position.X + hx - box.Min.X, right = box.Max.X - (b.Position.X - hx);
            Fix64 back = b.Position.Z + hz - box.Min.Z, front = box.Max.Z - (b.Position.Z - hz);
            Fix64 min = Fix64.Min(Fix64.Min(left, right), Fix64.Min(back, front));
            if (min == left) { b.Position.X -= left; if (b.Velocity.X.Raw > 0) b.Velocity.X = -(b.Velocity.X * b.Bounce); }
            else if (min == right) { b.Position.X += right; if (b.Velocity.X.Raw < 0) b.Velocity.X = -(b.Velocity.X * b.Bounce); }
            else if (min == back) { b.Position.Z -= back; if (b.Velocity.Z.Raw > 0) b.Velocity.Z = -(b.Velocity.Z * b.Bounce); }
            else { b.Position.Z += front; if (b.Velocity.Z.Raw < 0) b.Velocity.Z = -(b.Velocity.Z * b.Bounce); }
        }

        /// <summary>算出 a 和 b 的水平接触：法线从 a 指向 b，depth 是重叠深度。</summary>
        static bool Contact(FixBody a, FixBody b, out Fix64 nx, out Fix64 nz, out Fix64 depth)
        {
            nx = Fix64.One;
            nz = Fix64.Zero;
            depth = Fix64.Zero;

            if (a.Shape == FixShape.Cylinder && b.Shape == FixShape.Cylinder)
            {
                Fix64 dx = b.Position.X - a.Position.X, dz = b.Position.Z - a.Position.Z;
                Fix64 sum = a.Radius + b.Radius;
                Fix64 sqr = dx * dx + dz * dz;
                if (sqr >= sum * sum) return false;
                Fix64 distance = Fix64.Sqrt(sqr);
                if (distance.Raw != 0)
                {
                    nx = dx / distance;
                    nz = dz / distance;
                }
                depth = sum - distance;
                return true;
            }

            if (a.Shape == FixShape.Box && b.Shape == FixShape.Box)
            {
                Fix64 dx = b.Position.X - a.Position.X, dz = b.Position.Z - a.Position.Z;
                Fix64 ox = a.HalfX + b.HalfX - Fix64.Abs(dx);
                Fix64 oz = a.HalfZ + b.HalfZ - Fix64.Abs(dz);
                if (ox.Raw <= 0 || oz.Raw <= 0) return false;
                if (ox < oz)
                {
                    nx = dx.Raw < 0 ? -Fix64.One : Fix64.One;
                    nz = Fix64.Zero;
                    depth = ox;
                }
                else
                {
                    nx = Fix64.Zero;
                    nz = dz.Raw < 0 ? -Fix64.One : Fix64.One;
                    depth = oz;
                }
                return true;
            }

            bool swapped = a.Shape == FixShape.Box;
            FixBody cylinder = swapped ? b : a, box = swapped ? a : b;
            Fix64 minX = box.Position.X - box.HalfX, maxX = box.Position.X + box.HalfX;
            Fix64 minZ = box.Position.Z - box.HalfZ, maxZ = box.Position.Z + box.HalfZ;
            Fix64 cx = Fix64.Clamp(cylinder.Position.X, minX, maxX) - cylinder.Position.X;
            Fix64 cz = Fix64.Clamp(cylinder.Position.Z, minZ, maxZ) - cylinder.Position.Z;
            Fix64 sq = cx * cx + cz * cz;
            if (sq >= cylinder.Radius * cylinder.Radius) return false;
            Fix64 d = Fix64.Sqrt(sq);
            if (d.Raw != 0)
            {
                nx = cx / d;
                nz = cz / d;
                depth = cylinder.Radius - d;
            }
            else
            {
                Fix64 left = cylinder.Position.X - minX, right = maxX - cylinder.Position.X;
                Fix64 back = cylinder.Position.Z - minZ, front = maxZ - cylinder.Position.Z;
                Fix64 min = Fix64.Min(Fix64.Min(left, right), Fix64.Min(back, front));
                if (min == left) { nx = Fix64.One; nz = Fix64.Zero; }
                else if (min == right) { nx = -Fix64.One; nz = Fix64.Zero; }
                else if (min == back) { nx = Fix64.Zero; nz = Fix64.One; }
                else { nx = Fix64.Zero; nz = -Fix64.One; }
                depth = min + cylinder.Radius;
            }
            if (swapped)
            {
                nx = -nx;
                nz = -nz;
            }
            return true;
        }

        void Separate(FixBody a, FixBody b, bool firstIteration)
        {
            if (a.Position.Y >= b.Position.Y + b.Height || b.Position.Y >= a.Position.Y + a.Height) return;
            if (!Contact(a, b, out Fix64 nx, out Fix64 nz, out Fix64 depth)) return;

            Fix64 invA = a.Mass.Raw > 0 ? Fix64.One / a.Mass : Fix64.Zero;
            Fix64 invB = b.Mass.Raw > 0 ? Fix64.One / b.Mass : Fix64.Zero;
            Fix64 invSum = invA + invB;
            if (invSum.Raw == 0) return;

            Fix64 vax = a.Velocity.X + a.MoveVelocity.X, vaz = a.Velocity.Z + a.MoveVelocity.Z;
            Fix64 vbx = b.Velocity.X + b.MoveVelocity.X, vbz = b.Velocity.Z + b.MoveVelocity.Z;
            Fix64 approach = (vax - vbx) * nx + (vaz - vbz) * nz;

            if (Config.SoftCharacterSeparation && !a.Dynamic && !b.Dynamic && a.Shape == FixShape.Cylinder && b.Shape == FixShape.Cylinder)
            {
                if (firstIteration && approach >= Config.ContactMinSpeed)
                    contacts.Add(new FixContact { BodyA = a.Id, BodyB = b.Id, Speed = approach });

                bool aMoving = a.MoveVelocity.X.Raw != 0 || a.MoveVelocity.Z.Raw != 0;
                bool bMoving = b.MoveVelocity.X.Raw != 0 || b.MoveVelocity.Z.Raw != 0;
                Fix64 shareA = invA / invSum;
                if (aMoving && !bMoving) shareA = Fix64.FromRatio(78, 100);
                else if (!aMoving && bMoving) shareA = Fix64.FromRatio(22, 100);
                Fix64 shareB = Fix64.One - shareA;

                Fix64 normalFactor = depth > Fix64.FromRatio(45, 100) ? Fix64.FromRatio(72, 100) : Fix64.FromRatio(36, 100);
                Fix64 push = depth * normalFactor;
                a.Position.X -= nx * push * shareA;
                a.Position.Z -= nz * push * shareA;
                b.Position.X += nx * push * shareB;
                b.Position.Z += nz * push * shareB;

                if (firstIteration && (approach.Raw > 0 || depth > Fix64.FromRatio(15, 100)))
                {
                    Fix64 tx = -nz, tz = nx;
                    Fix64 relTan = (vax - vbx) * tx + (vaz - vbz) * tz;
                    Fix64 sign = Fix64.Abs(relTan) > Fix64.FromRatio(1, 5)
                        ? (relTan.Raw > 0 ? Fix64.One : -Fix64.One)
                        : (a.Id < b.Id ? Fix64.One : -Fix64.One);
                    Fix64 slide = Fix64.Min(depth * Fix64.FromRatio(70, 100) + Fix64.FromRatio(3, 100), Fix64.FromRatio(11, 100));
                    a.Position.X += tx * sign * slide * shareA;
                    a.Position.Z += tz * sign * slide * shareA;
                    b.Position.X -= tx * sign * slide * shareB;
                    b.Position.Z -= tz * sign * slide * shareB;
                }
                return;
            }

            Fix64 shareA2 = invA / invSum;
            Fix64 shareB2 = Fix64.One - shareA2;
            a.Position.X -= nx * depth * shareA2;
            a.Position.Z -= nz * depth * shareA2;
            b.Position.X += nx * depth * shareB2;
            b.Position.Z += nz * depth * shareB2;

            if (approach.Raw <= 0) return;

            if (firstIteration && approach >= Config.ContactMinSpeed)
                contacts.Add(new FixContact { BodyA = a.Id, BodyB = b.Id, Speed = approach });

            if (a.Dynamic && b.Dynamic)
            {
                Fix64 bounce = Fix64.Min(a.Bounce, b.Bounce);
                Fix64 impulse = approach * (Fix64.One + bounce) / invSum;
                a.Velocity.X -= nx * impulse * invA;
                a.Velocity.Z -= nz * impulse * invA;
                b.Velocity.X += nx * impulse * invB;
                b.Velocity.Z += nz * impulse * invB;
            }
            else if (b.Dynamic)
            {
                Fix64 gain = approach * (Fix64.One + b.Bounce) * Fix64.Min(Fix64.One, shareB2 * 2);
                b.Velocity.X += nx * gain;
                b.Velocity.Z += nz * gain;
            }
            else if (a.Dynamic)
            {
                Fix64 gain = approach * (Fix64.One + a.Bounce) * Fix64.Min(Fix64.One, shareA2 * 2);
                a.Velocity.X -= nx * gain;
                a.Velocity.Z -= nz * gain;
            }
        }

        // ---- 触发区 ------------------------------------------------------

        static bool InsideTrigger(FixBody b, FixBox area)
        {
            if (b.Position.Y >= area.Max.Y || b.Position.Y + b.Height <= area.Min.Y) return false;
            return OverlapsXZ(b, area);
        }

        /// <summary>某个物体当前是否在某个触发区里（以最近一次 Step 的结果为准）。</summary>
        public bool IsInside(int triggerId, int bodyId) => inside.BinarySearch(((long)triggerId << 32) | (uint)bodyId) >= 0;

        void UpdateTriggers()
        {
            triggerEvents.Clear();
            insideScratch.Clear();
            for (int t = 0; t < triggers.Count; t++)
            {
                int triggerId = triggers[t].Key;
                for (int i = 0; i < bodies.Count; i++)
                    if (InsideTrigger(bodies[i], triggers[t].Value))
                        insideScratch.Add(((long)triggerId << 32) | (uint)bodies[i].Id);
            }

            int oldIndex = 0, newIndex = 0;
            while (oldIndex < inside.Count || newIndex < insideScratch.Count)
            {
                long oldKey = oldIndex < inside.Count ? inside[oldIndex] : long.MaxValue;
                long newKey = newIndex < insideScratch.Count ? insideScratch[newIndex] : long.MaxValue;
                long key = Math.Min(oldKey, newKey);
                FixTriggerEventKind kind;
                if (oldKey == newKey) { kind = FixTriggerEventKind.Stay; oldIndex++; newIndex++; }
                else if (newKey < oldKey) { kind = FixTriggerEventKind.Enter; newIndex++; }
                else { kind = FixTriggerEventKind.Exit; oldIndex++; }
                triggerEvents.Add(new FixTriggerEvent { Kind = kind, TriggerId = (int)(key >> 32), BodyId = (int)(uint)key });
            }

            List<long> swap = inside;
            inside = insideScratch;
            insideScratch = swap;
        }

        // ---- 存读 --------------------------------------------------------

        public void Save(ByteWriter writer)
        {
            writer.WriteInt(Tick);
            writer.WriteInt(bodies.Count);
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                writer.WriteInt(b.Id);
                writer.WriteVec3(b.Position);
                writer.WriteVec3(b.Velocity);
                writer.WriteVec3(b.MoveVelocity);
                writer.WriteByte((byte)b.Shape);
                writer.WriteFix(b.Radius);
                writer.WriteFix(b.Height);
                writer.WriteFix(b.HalfX);
                writer.WriteFix(b.HalfZ);
                writer.WriteFix(b.Mass);
                writer.WriteBool(b.Dynamic);
                writer.WriteFix(b.GroundFriction);
                writer.WriteFix(b.Bounce);
                writer.WriteBool(b.Grounded);
                writer.WriteByte((byte)b.GroundKind);
                writer.WriteInt(b.GroundIndex);
                writer.WriteInt(b.HeldBy);
                writer.WriteInt(b.Carrying);
                writer.WriteInt(b.Tag);
                writer.WriteBool(b.NoCollide);
            }
            writer.WriteInt(inside.Count);
            for (int i = 0; i < inside.Count; i++) writer.WriteLong(inside[i]);
        }

        public void Load(ByteReader reader)
        {
            Tick = reader.ReadInt();
            bodies.Clear();
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                var b = new FixBody { Id = reader.ReadInt() };
                b.Position = reader.ReadVec3();
                b.Velocity = reader.ReadVec3();
                b.MoveVelocity = reader.ReadVec3();
                b.Shape = (FixShape)reader.ReadByte();
                b.Radius = reader.ReadFix();
                b.Height = reader.ReadFix();
                b.HalfX = reader.ReadFix();
                b.HalfZ = reader.ReadFix();
                b.Mass = reader.ReadFix();
                b.Dynamic = reader.ReadBool();
                b.GroundFriction = reader.ReadFix();
                b.Bounce = reader.ReadFix();
                b.Grounded = reader.ReadBool();
                b.GroundKind = (FixGround)reader.ReadByte();
                b.GroundIndex = reader.ReadInt();
                b.HeldBy = reader.ReadInt();
                b.Carrying = reader.ReadInt();
                b.Tag = reader.ReadInt();
                b.NoCollide = reader.ReadBool();
                bodies.Add(b);
            }
            inside.Clear();
            int insideCount = reader.ReadInt();
            for (int i = 0; i < insideCount; i++) inside.Add(reader.ReadLong());
            triggerEvents.Clear();
            contacts.Clear();
            for (int i = 0; i < platforms.Count; i++)
            {
                platforms[i].Current = platforms[i].Evaluate(Tick);
                platforms[i].Previous = platforms[i].Current;
            }
        }
    }
}
