using System.Collections.Generic;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    public enum ArchipelagoBlockKind : byte
    {
        SandGround = 0,
        BeachPlaza = 1,
        Bridge = 2,
        Rail = 3,
        Conveyor = 4,
        Stage = 5,
        LagoonFloor = 6,
        Reef = 7,
        SkyDeck = 8,
        SkyStep = 9,
        Tower = 10,
        PoolWall = 11
    }

    public struct ArchipelagoBlock
    {
        public ArchipelagoBlockKind Kind;
        public FixBox Box;
    }

    /// <summary>
    /// 群岛扩建关卡数据（纯 C# 定点数）：
    /// 1. 西侧“阳光海滨嘉年华岛”（x -66..-24, z -20..20）：木桥+传送带直连主城西岸、海滨广场、舞台、
    ///    沙滩球场、浅/深海滨泳湾（可直接从沙滩走下水游泳）、礁石瀑布。
    /// 2. 北侧“天空浮岛与热气球观景港”（x -16..24, z 28..62, y 0..8.8）：北栈桥、阶梯浮岛、
    ///    双层天空平台（2m/5.5m）、Sky Elevator、弹簧跃迁链、热气球港湾、天空瀑布池与观景灯塔。
    /// 全部坐标严格避开原有主城、游乐园与海面重生测试点。
    /// </summary>
    public static class PartyArchipelagoLevel
    {
        public const int FirstWaterIndex = 2; // 0/1 为游乐园泳池，2/3 为西岛海滨泳湾

        static Fix64 C(int cm) => Fix64.FromRatio(cm, 100);
        static FixVec3 P(int xCm, int yCm, int zCm) => new FixVec3(C(xCm), C(yCm), C(zCm));
        static FixBox Box(int x0, int y0, int z0, int x1, int y1, int z1) => new FixBox(P(x0, y0, z0), P(x1, y1, z1));

        public static readonly ArchipelagoBlock[] Blocks;
        public static readonly WaterArea[] Waters;

        public static readonly FixBox[] Springs =
        {
            // 北侧踏脚浮岛 -> 下层天空平台 (y 1.0 -> 2.0)
            Box(-100, 100, 2200, 100, 160, 2400),
            // 下层天空平台 -> 上层观景台 (y 2.0 -> 5.2，紧邻 z=46 台阶边缘)
            Box(600, 200, 4400, 800, 260, 4560),
            // 上层观景台 -> 灯塔观景台 (y 5.2 -> 8.4，紧邻 x=0 灯塔边缘)
            Box(-220, 520, 5500, -40, 580, 5680)
        };

        public static readonly FixVec3[] WestSpawns =
        {
            P(-3000, 50, 0), P(-3100, 50, -300), P(-2900, 50, 300), P(-3300, 50, 100)
        };

        public static readonly FixVec3[] NorthSpawns =
        {
            P(200, 250, 3400), P(400, 250, 3600), P(-200, 250, 3400), P(100, 250, 3800)
        };

        // 主城西高台(-15..10)外缘在 x=-16，西桥从 x=-24..-16, z=-2..2 接出；传送带紧邻北侧 z=2.2..4.2
        public static readonly FixBox WestConveyorBox = new FixBox(P(-2400, -100, 220), P(-1600, 0, 420))
        {
            SurfaceVelocity = new FixVec3(C(-400), Fix64.Zero, Fix64.Zero)
        };

        // 浮台/天梯参数：下端沉入 y=2.0 以下，上端抬升到 y=5.2 以上 0.2m
        public static readonly FixVec3 SkyElevatorSize = P(220, 50, 220);
        public static readonly FixVec3 SkyElevatorFrom = P(-300, 150, 4400);
        public static readonly FixVec3 SkyElevatorTo = P(-300, 490, 4400);
        public const int SkyElevatorPeriodTicks = 240;

        static PartyArchipelagoLevel()
        {
            var list = new List<ArchipelagoBlock>(32);

            // ---- 1. 西侧：阳光海滨嘉年华岛 (x -66..-24, z -20..20) ----
            Add(list, ArchipelagoBlockKind.Bridge, -2400, -100, -200, -1600, 0, 200);
            Add(list, ArchipelagoBlockKind.Rail, -2400, 0, -200, -1600, 40, -180);
            Add(list, ArchipelagoBlockKind.Rail, -2400, 0, 180, -1600, 40, 200);
            list.Add(new ArchipelagoBlock { Kind = ArchipelagoBlockKind.Conveyor, Box = WestConveyorBox });

            // 东半部嘉年华主广场（硬质彩砖）与东南沙滩球场
            Add(list, ArchipelagoBlockKind.BeachPlaza, -4400, -100, -400, -2400, 0, 2000);
            Add(list, ArchipelagoBlockKind.SandGround, -4400, -100, -2000, -2400, 0, -400);
            // 嘉年华舞台及台阶
            Add(list, ArchipelagoBlockKind.Stage, -3800, 0, 1200, -2800, 50, 1800);
            Add(list, ArchipelagoBlockKind.SkyStep, -3600, 0, 1100, -3000, 25, 1200);

            // 西半部海滨泳湾与南北沙滩合抱
            Add(list, ArchipelagoBlockKind.SandGround, -6600, -100, 1200, -4400, 0, 2000);
            Add(list, ArchipelagoBlockKind.SandGround, -6600, -100, -2000, -4400, 0, -1200);
            // 西侧防浪礁石堤 & 瀑布岩壁
            Add(list, ArchipelagoBlockKind.Reef, -6600, -200, -1200, -6300, 0, 1200);
            Add(list, ArchipelagoBlockKind.Reef, -6600, 0, 500, -6320, 420, 1000);
            // 沙滩下水缓坡台阶 (-0.3m)、浅水区 (-0.6m)、深水泳池区 (-1.6m)
            Add(list, ArchipelagoBlockKind.LagoonFloor, -4600, -200, -1000, -4400, -30, 1000);
            Add(list, ArchipelagoBlockKind.LagoonFloor, -5100, -200, -1200, -4400, -60, 1200);
            Add(list, ArchipelagoBlockKind.LagoonFloor, -6300, -200, -1200, -5100, -160, 1200);
            // 海湾中央木质浮台/跳水台 (y=-0.2..0.35)
            Add(list, ArchipelagoBlockKind.Bridge, -5700, -20, -200, -5300, 35, 200);

            // ---- 2. 北侧：天空浮岛与热气球观景港 (x -16..24, z 28..62) ----
            // 北栈桥及栏杆
            Add(list, ArchipelagoBlockKind.Bridge, -200, -100, 1200, 200, 0, 2000);
            Add(list, ArchipelagoBlockKind.Rail, -200, 0, 1200, -180, 40, 2000);
            Add(list, ArchipelagoBlockKind.Rail, 180, 0, 1200, 200, 40, 2000);
            // 阶梯浮岛 + 踏脚石台阶
            Add(list, ArchipelagoBlockKind.SkyStep, -200, 0, 2000, 200, 50, 2100);
            Add(list, ArchipelagoBlockKind.SkyDeck, -300, -50, 2100, 300, 100, 2500);
            Add(list, ArchipelagoBlockKind.SkyStep, -200, 0, 2500, 200, 150, 2800);
            // 下层天空浮岛：热气球港湾广场 (y = 2.0)
            Add(list, ArchipelagoBlockKind.SkyDeck, -1400, 100, 2800, 1800, 200, 4600);
            // 上层观景浮岛 (y = 5.2)
            Add(list, ArchipelagoBlockKind.SkyDeck, -800, 420, 4600, 1200, 520, 6000);
            // 观景灯塔底座高台 (y = 8.4)
            Add(list, ArchipelagoBlockKind.Tower, 0, 520, 5400, 400, 840, 5800);

            Blocks = list.ToArray();

            Waters = new[]
            {
                // Index 2: 西岛海滨浅水湾（y -0.6..0，Deep=false）
                new WaterArea { Box = Box(-5100, -60, -1200, -4400, 0, 1200), SurfaceY = Fix64.Zero, Deep = false },
                // Index 3: 西岛海滨深水泳湾（y -1.6..0，Deep=true，游泳浮在水面）
                new WaterArea { Box = Box(-6300, -160, -1200, -5100, 0, 1200), SurfaceY = Fix64.Zero, Deep = true }
            };
        }

        static void Add(List<ArchipelagoBlock> list, ArchipelagoBlockKind kind, int x0, int y0, int z0, int x1, int y1, int z1)
        {
            list.Add(new ArchipelagoBlock { Kind = kind, Box = Box(x0, y0, z0, x1, y1, z1) });
        }

        public static FixPlatform[] CreatePlatforms()
        {
            return new[]
            {
                new FixPlatform
                {
                    Size = SkyElevatorSize,
                    From = SkyElevatorFrom,
                    To = SkyElevatorTo,
                    PeriodTicks = SkyElevatorPeriodTicks
                }
            };
        }

        /// <summary>
        /// 落海时先检查是否在西侧海滨岛或北侧天空岛海域；
        /// 若是，返回对应新岛的重生点（完全不干扰游乐园与主城既有判定）。
        /// </summary>
        public static bool TryGetExpansionRespawn(FixVec3 position, int playerId, out FixVec3 spawn)
        {
            if (position.X < C(-2000))
            {
                spawn = WestSpawns[(playerId & 0x7FFFFFFF) % WestSpawns.Length];
                return true;
            }
            if (position.Z > C(2600) && position.X <= C(2600))
            {
                spawn = NorthSpawns[(playerId & 0x7FFFFFFF) % NorthSpawns.Length];
                return true;
            }
            spawn = default(FixVec3);
            return false;
        }

        public static void AddTo(FixPhysicsWorld world)
        {
            for (int i = 0; i < Blocks.Length; i++)
                world.AddBox(Blocks[i].Box);
            FixPlatform[] platforms = CreatePlatforms();
            for (int i = 0; i < platforms.Length; i++)
                world.AddPlatform(platforms[i]);
        }
    }
}
