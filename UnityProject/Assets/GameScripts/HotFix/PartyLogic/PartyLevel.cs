using System.Collections.Generic;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    public enum PartyBlockKind : byte
    {
        Grass = 0,
        Arena = 1,
        Stone = 2,
        Conveyor = 3,
        Tree = 4,
        Fence = 5
    }

    /// <summary>一块静态地形。逻辑用它做碰撞，表现层按同一份数据摆模型，所以看到的和撞到的一定对得上。</summary>
    public struct PartyBlock
    {
        public PartyBlockKind Kind;
        public FixBox Box;
    }

    public struct PartyPropSpawn
    {
        public int Id;
        public bool IsBall;
        public FixVec3 Position;
    }

    /// <summary>
    /// “派对小岛”的关卡数据：地形、机关、道具和出生点。全部是常量，客户端和服务端都从这里建世界。
    /// 坐标单位是米，Y 向上，广场地面在 Y=0。
    /// </summary>
    public static class PartyLevel
    {
        public const int ArenaTrigger = 1;
        public const int FirstSpringTrigger = 10;
        /// <summary>道具的 Id 从这里开始；玩家号必须小于它。</summary>
        public const int FirstPropId = 1000;

        static Fix64 F(int n, int d = 1) => Fix64.FromRatio(n, d);
        static FixVec3 V(int x, int y, int z) => FixVec3.FromInts(x, y, z);
        static FixVec3 V(Fix64 x, Fix64 y, Fix64 z) => new FixVec3(x, y, z);

        public static readonly Fix64 CharacterRadius = F(9, 20);
        public static readonly Fix64 CharacterHeight = F(11, 10);
        public static readonly Fix64 KillY = F(-10);

        public static readonly FixBox ArenaArea = new FixBox(V(4, 0, -12), V(14, 4, -2));

        /// <summary>树的位置（仅保留外围 5 棵景观树，每棵树有一个细柱子碰撞体，避开广场/钢琴/通道）。</summary>
        public static readonly int[,] Trees = { { -9, 10 }, { 14, 10 }, { -15, 11 }, { -6, -11 }, { 29, -3 } };

        public static readonly PartyBlock[] Blocks = BuildBlocks();

        static PartyBlock[] BuildBlocks()
        {
            var list = new List<PartyBlock>
            {
                new PartyBlock { Kind = PartyBlockKind.Grass, Box = new FixBox(V(-16, -1, -12), V(16, 0, 12)) },
                new PartyBlock { Kind = PartyBlockKind.Arena, Box = new FixBox(V(4, -1, -12), V(14, 0, -2)) },
                new PartyBlock { Kind = PartyBlockKind.Conveyor, Box = new FixBox(V(-6, -1, 5), V(4, 0, 7)) { SurfaceVelocity = V(3, 0, 0) } },
                new PartyBlock { Kind = PartyBlockKind.Stone, Box = new FixBox(V(-15, 0, -11), V(-10, 3, -5)) },
                new PartyBlock { Kind = PartyBlockKind.Stone, Box = new FixBox(V(-15, 0, 6), V(-11, 1, 10)) },
                new PartyBlock { Kind = PartyBlockKind.Stone, Box = new FixBox(V(-13, 1, 8), V(-11, 2, 10)) },
                new PartyBlock { Kind = PartyBlockKind.Grass, Box = new FixBox(V(24, -1, -4), V(30, 0, 4)) }
            };
            for (int i = 0; i < Trees.GetLength(0); i++)
            {
                Fix64 x = F(Trees[i, 0]), z = F(Trees[i, 1]), r = F(3, 10);
                list.Add(new PartyBlock { Kind = PartyBlockKind.Tree, Box = new FixBox(V(x - r, F(0), z - r), V(x + r, F(2), z + r)) });
            }
            // 小游戏场地靠外的两条边有矮围栏（可以跳过去）
            for (int x = 4; x < 14; x++)
                list.Add(new PartyBlock { Kind = PartyBlockKind.Fence, Box = new FixBox(V(F(x), F(0), F(-12)), V(F(x + 1), F(2, 5), F(-59, 5))) });
            for (int z = -12; z < -2; z++)
                list.Add(new PartyBlock { Kind = PartyBlockKind.Fence, Box = new FixBox(V(F(69, 5), F(0), F(z)), V(F(14), F(2, 5), F(z + 1))) });
            return list.ToArray();
        }

        /// <summary>弹跳垫：站上去会被弹起来（0~2 为主城，3~5 为北侧天空浮岛）。</summary>
        public static readonly FixBox[] Springs =
        {
            new FixBox(V(F(-19, 2), F(0), F(-11)), V(F(-8), F(3, 5), F(-19, 2))),
            new FixBox(V(F(-1), F(0), F(9)), V(F(1, 2), F(3, 5), F(21, 2))),
            new FixBox(V(F(26), F(0), F(-1)), V(F(55, 2), F(3, 5), F(1, 2))),
            PartyArchipelagoLevel.Springs[0],
            PartyArchipelagoLevel.Springs[1],
            PartyArchipelagoLevel.Springs[2]
        };

        public static FixPlatform[] CreatePlatforms()
        {
            return new[]
            {
                // 渡船：在广场和小岛之间来回
                new FixPlatform { Size = V(F(3), F(1, 2), F(3)), From = V(F(16), F(-1, 2), F(-3, 2)), To = V(F(21), F(-1, 2), F(-3, 2)), PeriodTicks = 240 },
                // 电梯：从地面升到高台
                new FixPlatform { Size = V(F(2), F(1, 2), F(2)), From = V(F(-10), F(-1, 2), F(-8)), To = V(F(-10), F(5, 2), F(-8)), PeriodTicks = 210 }
            };
        }

        public static readonly PartyPropSpawn[] Props =
        {
            new PartyPropSpawn { Id = 1001, Position = V(F(-3), F(0), F(-3)) },
            new PartyPropSpawn { Id = 1002, Position = V(F(-3, 2), F(0), F(-3)) },
            new PartyPropSpawn { Id = 1003, Position = V(F(-9, 4), F(0), F(-9, 2)) },
            new PartyPropSpawn { Id = 1101, IsBall = true, Position = V(F(3), F(0), F(2)) },
            new PartyPropSpawn { Id = 1102, IsBall = true, Position = V(F(27), F(0), F(2)) },
            new PartyPropSpawn { Id = 1103, IsBall = true, Position = V(F(-13), F(3), F(-8)) },
            new PartyPropSpawn { Id = 1104, IsBall = true, Position = V(F(-35), F(0), F(-12)) },
            new PartyPropSpawn { Id = 1105, IsBall = true, Position = V(F(-32), F(0), F(-10)) }
        };

        public static readonly FixVec3[] Spawns =
        {
            V(0, 0, 0), V(2, 0, 1), V(-2, 0, 1), V(1, 0, -2), V(-1, 0, -2), V(3, 0, -1), V(-3, 0, -1), V(0, 0, 3)
        };

        public static readonly Fix64 CrateSize = F(1);
        public static readonly Fix64 BallRadius = F(3, 5);

        /// <summary>按关卡数据创建物理世界（不含玩家）；重力、传送带速度等数值来自 PartyConfig。</summary>
        public static FixPhysicsWorld CreateWorld(PartyConfig config = null)
        {
            config = config ?? PartyConfig.Default;
            var world = new FixPhysicsWorld(new FixPhysicsConfig
            {
                GroundEnabled = false,
                ClampToWorld = false,
                Gravity = Fix64.FromRatio(config.GravityMmps2, 1000),
                SoftCharacterSeparation = true
            });
            Fix64 beltSpeed = Fix64.FromRatio(config.ConveyorSpeedMmps, 1000);
            for (int i = 0; i < Blocks.Length; i++)
            {
                FixBox box = Blocks[i].Box;
                if (Blocks[i].Kind == PartyBlockKind.Conveyor) box.SurfaceVelocity = new FixVec3(beltSpeed, Fix64.Zero, Fix64.Zero);
                world.AddBox(box);
            }
            foreach (FixPlatform platform in CreatePlatforms()) world.AddPlatform(platform);
            // 游乐园岛与群岛扩建：盒子、电梯、触发区都排在主城的后面，主城原有的序号不变。
            PartyParkLevel.AddTo(world);
            PartyArchipelagoLevel.AddTo(world);
            world.AddTrigger(ArenaTrigger, ArenaArea);
            for (int i = 0; i < Springs.Length; i++) world.AddTrigger(FirstSpringTrigger + i, Springs[i]);
            for (int i = 0; i < Props.Length; i++) SpawnProp(world, Props[i]);
            return world;
        }

        public static void SpawnProp(FixPhysicsWorld world, PartyPropSpawn prop)
        {
            if (prop.IsBall) world.AddBall(prop.Id, prop.Position, BallRadius, F(3, 5), F(11, 20), F(1, 40));
            else world.AddCrate(prop.Id, prop.Position, V(CrateSize, CrateSize, CrateSize), F(5, 2), F(1, 5));
        }

        public static bool TryGetProp(int id, out PartyPropSpawn prop)
        {
            for (int i = 0; i < Props.Length; i++)
            {
                if (Props[i].Id != id) continue;
                prop = Props[i];
                return true;
            }
            prop = default;
            return false;
        }
    }
}
