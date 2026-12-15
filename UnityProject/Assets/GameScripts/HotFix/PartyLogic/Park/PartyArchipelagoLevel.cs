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
        PoolWall = 11,
        MallGround = 12,
        MallPlaza = 13,
        PropSolid = 14,
        HomeGround = 15,
        SprintGround = 16,
        DriveGround = 17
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
    /// 3. 南侧“阳光商场岛”（x -22..22, z -52..-20）：南栈桥直连主城、4 座可买卖商城店铺、许愿喷泉与南岸大商场。
    /// 4. 主城/西岛/北岛/南岛关键建筑与景观实心碰撞（彻底解决穿模）。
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

        public static readonly FixVec3[] SouthSpawns =
        {
            P(-125, 50, -2350), P(-325, 50, -2500), P(100, 50, -2500), P(-125, 50, -2700)
        };

        public static readonly FixVec3[] HomeSpawns =
        {
            P(3200, 50, -3380), P(3260, 50, -3450), P(3140, 50, -3310), P(3220, 50, -3300)
        };

        public static FixVec3 HomeSpawnPoint(int playerId) => HomeSpawns[(playerId & 0x7FFFFFFF) % HomeSpawns.Length];
        public static bool IsInHomeIsland(FixVec3 position) => position.X >= C(2300) && position.Z <= C(-2200);

        // 7 号岛「赛跑田径岛」与 8 号岛「极速赛车岛」坐标、重生点与加速带（纯定点数确定性常量）
        public static readonly FixVec3[] SprintSpawns =
        {
            P(-4700, 50, -3400), P(-4500, 50, -3400), P(-4900, 50, -3400), P(-4700, 50, -3200)
        };
        public static readonly FixVec3[] DriveSpawns =
        {
            P(-3400, 50, 3200), P(-3600, 50, 3200), P(-3200, 50, 3200), P(-3400, 50, 3400)
        };
        public const float SprintStraightMinX = -64f, SprintStraightMaxX = -44f, SprintCenterZ = -50f, SprintInnerR = 6.0f, SprintOuterR = 13.2f;
        public static readonly FixBox[] SprintBoostZones =
        {
            Box(-6150, -20, -4200, -5850, 100, -3880),
            Box(-7520, -20, -5150, -7200, 100, -4850),
            Box(-5550, -20, -6120, -5250, 100, -5800),
            Box(-3600, -20, -5150, -3280, 100, -4850)
        };

        public static bool IsInSprintIsland(FixVec3 position) =>
            position.X >= C(-8100) && position.X <= C(-2700) && position.Z >= C(-7300) && position.Z <= C(-2700);

        public static bool IsInDriveIsland(FixVec3 position) =>
            position.X >= C(-11700) && position.X <= C(-2300) && position.Z >= C(2700) && position.Z <= C(9700);

        public static void EncodeDriveSyncXZ(float worldX, float worldZ, out sbyte bx, out sbyte bz)
        {
            float nx = (worldX - (-70f)) / 44f;
            float nz = (worldZ - 62f) / 32f;
            int ix = (int)System.Math.Round(nx * 127f);
            int iz = (int)System.Math.Round(nz * 127f);
            if (ix < -127) ix = -127; else if (ix > 127) ix = 127;
            if (iz < -127) iz = -127; else if (iz > 127) iz = 127;
            bx = (sbyte)ix;
            bz = (sbyte)iz;
        }

        public static void DecodeDriveSyncXZ(sbyte bx, sbyte bz, out Fix64 worldX, out Fix64 worldZ)
        {
            worldX = C(-7000) + (Fix64.FromInt(bx) * C(4400)) / Fix64.FromInt(127);
            worldZ = C(6200) + (Fix64.FromInt(bz) * C(3200)) / Fix64.FromInt(127);
        }

        // 主城西高台(-15..10)外缘在 x=-16，西桥从 x=-24..-16, z=-2..2 接出；传送带紧邻北侧 z=2.2..4.2
        public static readonly FixBox WestConveyorBox = new FixBox(P(-2400, -100, 220), P(-1600, 0, 420))
        {
            SurfaceVelocity = new FixVec3(C(-400), Fix64.Zero, Fix64.Zero)
        };

        // 浮台/天梯参数：下端仅略高于 y=2.0 防共面闪烁，Z 终止于 45.65 防撞上层甲板 (z >= 46.0)
        public static readonly FixVec3 SkyElevatorSize = P(220, 50, 220);
        public static readonly FixVec3 SkyElevatorFrom = P(-300, 151, 4345);
        public static readonly FixVec3 SkyElevatorTo = P(-300, 490, 4345);
        public const int SkyElevatorPeriodTicks = 240;

        static PartyArchipelagoLevel()
        {
            var list = new List<ArchipelagoBlock>(96);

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
            // 沙滩下水缓坡台阶（全宽 z=-12..12 分级缓降，消除两侧悬崖空气墙）与深水区 (-1.6m)
            Add(list, ArchipelagoBlockKind.LagoonFloor, -4520, -200, -1200, -4400, -15, 1200);
            Add(list, ArchipelagoBlockKind.LagoonFloor, -4720, -200, -1200, -4520, -30, 1200);
            Add(list, ArchipelagoBlockKind.LagoonFloor, -4920, -200, -1200, -4720, -45, 1200);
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
            // 上层观景浮岛 (y = 5.2) 与东西两侧伴生浮空迷你绿洲
            Add(list, ArchipelagoBlockKind.SkyDeck, -800, 420, 4600, 1200, 520, 6000);
            Add(list, ArchipelagoBlockKind.SkyDeck, -2200, 280, 4500, -1650, 400, 5050);
            Add(list, ArchipelagoBlockKind.SkyDeck, 1650, 360, 4650, 2250, 480, 5250);
            // 观景灯塔底座高台 (y = 8.4，西侧留宽裕平台边沿)
            Add(list, ArchipelagoBlockKind.Tower, -120, 520, 5400, 400, 840, 5800);

            // ---- 3. 南侧：阳光商场岛 (x -22..22, z -52..-20) ----
            Add(list, ArchipelagoBlockKind.Bridge, -300, -60, -2000, 50, 0, -1200);
            Add(list, ArchipelagoBlockKind.Rail, -300, 0, -2000, -282, 45, -1200);
            Add(list, ArchipelagoBlockKind.Rail, 32, 0, -2000, 50, 45, -1200);
            Add(list, ArchipelagoBlockKind.MallGround, -2200, -100, -5200, 2200, 0, -2000);

            // ---- 4. 东南侧：6 号岛「梦幻家园」 (x 29..57, z -50..-24) + 花园木桥 ----
            Add(list, ArchipelagoBlockKind.Bridge, 2200, -60, -3650, 2900, 0, -3150);
            Add(list, ArchipelagoBlockKind.Rail, 2200, 0, -3675, 2900, 95, -3635);
            Add(list, ArchipelagoBlockKind.Rail, 2200, 0, -3165, 2900, 95, -3125);
            Add(list, ArchipelagoBlockKind.HomeGround, 2900, -160, -5000, 5700, 0, -2400);

            // 童话小屋四面外墙（西面 z -39.0..-35.0 留出 4m 敞开拱门）
            Add(list, ArchipelagoBlockKind.PropSolid, 4080, 0, -3120, 5320, 360, -3080); // 北墙
            Add(list, ArchipelagoBlockKind.PropSolid, 5280, 0, -4320, 5320, 360, -3080); // 东墙
            Add(list, ArchipelagoBlockKind.PropSolid, 4080, 0, -4320, 5320, 360, -4280); // 南墙
            Add(list, ArchipelagoBlockKind.PropSolid, 4080, 0, -3500, 4120, 360, -3080); // 西墙北段
            Add(list, ArchipelagoBlockKind.PropSolid, 4080, 0, -4320, 4120, 360, -3900); // 西墙南段
            Add(list, ArchipelagoBlockKind.PropSolid, 2990, 0, -3810, 3070, 140, -3710); // 庭院小邮箱
            Add(list, ArchipelagoBlockKind.PropSolid, 2920, 0, -3140, 3160, 220, -2960); // 布置家园路牌
            Add(list, ArchipelagoBlockKind.PropSolid, 3466, 0, -4606, 3574, 72, -4494);  // 庭院暖暖篝火

            // ---- 5. 南岛商场建筑/喷泉/长椅 与 六岛全部静态摆件实体碰撞（零穿模治理） ----
            AddMallColliders(list);
            AddExistingPropColliders(list);
            AddParkDecorColliders(list);
            AddHomeIslandColliders(list);
            AddSprintTrackIsland(list);
            AddDrivingIsland(list);

            Blocks = list.ToArray();

            Waters = new[]
            {
                // Index 2: 西岛海滨浅水湾（y -0.6..0，Deep=false）
                new WaterArea { Box = Box(-5100, -60, -1200, -4400, 0, 1200), SurfaceY = Fix64.Zero, Deep = false },
                // Index 3: 西岛海滨深水泳湾（y -1.6..0，Deep=true，游泳浮在水面）
                new WaterArea { Box = Box(-6300, -160, -1200, -5100, 0, 1200), SurfaceY = Fix64.Zero, Deep = true }
            };
        }

        static void AddMallColliders(List<ArchipelagoBlock> list)
        {
            // 南桥欢迎蓝拱门左右立柱（中间 -265..15 完全畅通）
            Add(list, ArchipelagoBlockKind.PropSolid, -365, 0, -2160, -265, 360, -2040);
            Add(list, ArchipelagoBlockKind.PropSolid, 15, 0, -2160, 115, 360, -2040);

            // 1号店：甜甜甜品屋（西北角，贴合实际视觉包围盒）
            Add(list, ArchipelagoBlockKind.PropSolid, -1456, 0, -2790, -1044, 284, -2410);
            Add(list, ArchipelagoBlockKind.PropSolid, -1400, 0, -3050, -1100, 125, -2910);

            // 2号店：奇趣玩具城（东北角，解放前方 toyPile / toyHammer）
            Add(list, ArchipelagoBlockKind.PropSolid, 1200, 0, -2790, 1300, 323, -2410);
            Add(list, ArchipelagoBlockKind.PropSolid, 1100, 0, -3050, 1400, 125, -2910);

            // 3号店：梦幻精品馆（西南角）
            Add(list, ArchipelagoBlockKind.PropSolid, -1540, 0, -4385, -960, 341, -4165);
            Add(list, ArchipelagoBlockKind.PropSolid, -1400, 0, -3950, -1100, 125, -3810);

            // 4号店：萌宠零食与收购站（东南角）
            Add(list, ArchipelagoBlockKind.PropSolid, 1154, 0, -4446, 1346, 360, -4104);
            Add(list, ArchipelagoBlockKind.PropSolid, 1100, 0, -3950, 1400, 125, -3810);

            // 中央许愿喷泉池壁与中心金色雕像柱
            Add(list, ArchipelagoBlockKind.PropSolid, -240, 0, -3640, 240, 75, -3160);
            Add(list, ArchipelagoBlockKind.PropSolid, -78, 75, -3478, 78, 225, -3322);

            // 南端萌趣百货大楼地标
            Add(list, ArchipelagoBlockKind.PropSolid, -394, 0, -5110, 394, 289, -4630);

            // 商场自动售货机、广场长椅、四季树干、路灯、欢迎牌、路牌、驻场NPC与玩具城展示道具
            Add(list, ArchipelagoBlockKind.PropSolid, -780, 0, -3420, -660, 210, -3280);
            Add(list, ArchipelagoBlockKind.PropSolid, 660, 0, -3420, 780, 210, -3280);
            Add(list, ArchipelagoBlockKind.PropSolid, -530, 0, -2609, -370, 36, -2551);
            Add(list, ArchipelagoBlockKind.PropSolid, 210, 0, -2609, 370, 36, -2551);
            Add(list, ArchipelagoBlockKind.PropSolid, -1935, 0, -2435, -1865, 220, -2365);
            Add(list, ArchipelagoBlockKind.PropSolid, 1865, 0, -2435, 1935, 220, -2365);
            Add(list, ArchipelagoBlockKind.PropSolid, -1935, 0, -4835, -1865, 220, -4765);
            Add(list, ArchipelagoBlockKind.PropSolid, 1865, 0, -4835, 1935, 220, -4765);
            Add(list, ArchipelagoBlockKind.PropSolid, 115, 0, -2255, 255, 165, -2185);   // 欢迎牌
            Add(list, ArchipelagoBlockKind.PropSolid, 1930, 0, -3130, 2190, 220, -2970); // 东桥路牌
            Add(list, ArchipelagoBlockKind.PropSolid, -1284, 0, -2879, -1216, 155, -2811); // Zoya NPC
            Add(list, ArchipelagoBlockKind.PropSolid, 1216, 0, -4054, 1284, 155, -3986);   // Larry NPC
            int[,] mallLamps = { { -550, -2580 }, { 420, -2580 }, { -680, -3950 }, { 680, -3950 } };
            for (int i = 0; i < mallLamps.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, mallLamps[i, 0] - 18, 0, mallLamps[i, 1] - 18, mallLamps[i, 0] + 18, 250, mallLamps[i, 1] + 18);
            int[,] mallToys = { { 1020, -2980 }, { 1480, -2980 }, { 1460, -2720 }, { 1020, -2720 } };
            for (int i = 0; i < mallToys.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, mallToys[i, 0] - 42, 0, mallToys[i, 1] - 42, mallToys[i, 0] + 42, 100, mallToys[i, 1] + 42);
        }

        static void AddExistingPropColliders(List<ArchipelagoBlock> list)
        {
            // 主城重要摆件（严格避开 PartyReplay 回放路线与机器人走廊）
            Add(list, ArchipelagoBlockKind.PropSolid, 640, 0, 300, 840, 200, 490);         // 萌宠小屋
            Add(list, ArchipelagoBlockKind.PropSolid, -525, 0, 311, -365, 187, 449);      // 换装镜
            Add(list, ArchipelagoBlockKind.PropSolid, -640, 0, 810, -440, 250, 1020);     // 主城西北嘉年华帐篷
            Add(list, ArchipelagoBlockKind.PropSolid, 880, 0, 924, 1120, 96, 1076);      // 主城东北嘉年华帐篷
            Add(list, ArchipelagoBlockKind.PropSolid, -695, 0, -950, -545, 48, -810);    // 主城西南野餐桌
            Add(list, ArchipelagoBlockKind.PropSolid, -625, 0, 290, -535, 38, 430);       // 广场长椅
            Add(list, ArchipelagoBlockKind.PropSolid, -475, 0, -475, -425, 240, -425);    // 主城西路灯
            Add(list, ArchipelagoBlockKind.PropSolid, 602, 0, 740, 638, 250, 780);        // 主城东路灯
            Add(list, ArchipelagoBlockKind.PropSolid, 655, 0, -205, 705, 340, -155);      // 竞技场拱门左柱
            Add(list, ArchipelagoBlockKind.PropSolid, 1095, 0, -205, 1145, 340, -155);    // 竞技场拱门右柱
            Add(list, ArchipelagoBlockKind.PropSolid, 275, 0, -165, 461, 165, -105);      // 竞技场告示牌
            Add(list, ArchipelagoBlockKind.PropSolid, 265, 0, -545, 355, 95, -455);       // 竞技场宝箱
            Add(list, ArchipelagoBlockKind.PropSolid, 2805, 0, 205, 2895, 95, 295);       // 东岸小岛宝箱
            Add(list, ArchipelagoBlockKind.PropSolid, 2430, 0, 270, 2530, 110, 370);      // 东岛晶石堆
            Add(list, ArchipelagoBlockKind.PropSolid, -535, 0, -1205, -285, 220, -1075);  // 南桥指路牌
            Add(list, ArchipelagoBlockKind.PropSolid, -1245, 300, -1020, -1105, 500, -860); // 西高台帐篷
            Add(list, ArchipelagoBlockKind.PropSolid, -1425, 300, -1025, -1335, 390, -935); // 西高台宝箱
            Add(list, ArchipelagoBlockKind.PropSolid, -1480, 300, -1070, -1040, 340, -1048); // 西高台南围栏
            Add(list, ArchipelagoBlockKind.PropSolid, -1470, 300, -1060, -1448, 340, -530);  // 西高台西围栏
            Add(list, ArchipelagoBlockKind.PropSolid, -1445, 100, 655, -1345, 200, 855);     // 西中台双木桶
            Add(list, ArchipelagoBlockKind.PropSolid, -230, 0, 1070, -170, 100, 1130);       // 北门绿篱左
            Add(list, ArchipelagoBlockKind.PropSolid, 170, 0, 1070, 230, 100, 1130);         // 北门绿篱右
            Add(list, ArchipelagoBlockKind.PropSolid, 1555, 0, 145, 1585, 120, 175);         // 渡船西栈桥北柱
            Add(list, ArchipelagoBlockKind.PropSolid, 1555, 0, -175, 1585, 120, -145);       // 渡船西栈桥南柱
            Add(list, ArchipelagoBlockKind.PropSolid, 2415, 0, 145, 2445, 120, 175);         // 渡船东栈桥北柱
            Add(list, ArchipelagoBlockKind.PropSolid, 2415, 0, -175, 2445, 120, -145);       // 渡船东栈桥南柱
            Add(list, ArchipelagoBlockKind.PropSolid, 348, 0, 326, 412, 135, 394);           // 主城机器人小云
            Add(list, ArchipelagoBlockKind.PropSolid, 1185, 0, 95, 1255, 145, 135);          // 钢琴点歌台
            Add(list, ArchipelagoBlockKind.PropSolid, -625, 0, 478, 425, 24, 498);           // 主传送带南护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -625, 0, 702, 425, 24, 722);           // 主传送带北护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -2415, 0, 202, -1585, 20, 218);        // 西传送带南护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -2415, 0, 422, -1585, 20, 438);        // 西传送带北护栏
            Add(list, ArchipelagoBlockKind.PropSolid, 1430, 0, 495, 1610, 210, 545);         // 主城前往游乐园路牌

            // 西侧海滨嘉年华岛建筑/拱门柱/棕榈/遮阳伞/球网柱/彩旗/礁石
            Add(list, ArchipelagoBlockKind.PropSolid, -2560, 0, -220, -2480, 400, -130); // 红拱门南柱
            Add(list, ArchipelagoBlockKind.PropSolid, -2560, 0, 130, -2480, 400, 220);   // 红拱门北柱
            Add(list, ArchipelagoBlockKind.PropSolid, -2930, 0, 640, -2770, 320, 800);   // 帐篷4
            Add(list, ArchipelagoBlockKind.PropSolid, -4130, 0, 500, -3770, 320, 860);   // 帐篷5
            Add(list, ArchipelagoBlockKind.PropSolid, -2740, 0, 1360, -2500, 250, 1680); // 摊位2（右移避开舞台）
            Add(list, ArchipelagoBlockKind.PropSolid, -4170, 0, 1360, -3930, 250, 1680); // 摊位3
            Add(list, ArchipelagoBlockKind.PropSolid, -2800, 0, -700, -2560, 145, -460); // 嘉年华售票亭
            Add(list, ArchipelagoBlockKind.PropSolid, -3580, 50, 1590, -3460, 230, 1710); // 街机1
            Add(list, ArchipelagoBlockKind.PropSolid, -3180, 50, 1590, -3060, 230, 1710); // 街机2
            Add(list, ArchipelagoBlockKind.PropSolid, -3750, 0, -325, -3550, 55, -175);  // 海滨野餐桌1
            Add(list, ArchipelagoBlockKind.PropSolid, -4120, 0, -325, -3920, 55, -175);  // 海滨野餐桌2
            Add(list, ArchipelagoBlockKind.PropSolid, -4300, 0, 290, -4200, 42, 470);    // 海滨长椅1
            Add(list, ArchipelagoBlockKind.PropSolid, -4300, 0, -470, -4200, 42, -290);  // 海滨长椅2
            Add(list, ArchipelagoBlockKind.PropSolid, -3418, 0, -738, -3382, 200, -702); // 沙滩球网北柱
            Add(list, ArchipelagoBlockKind.PropSolid, -3418, 0, -1598, -3382, 200, -1562); // 沙滩球网南柱
            Add(list, ArchipelagoBlockKind.PropSolid, -3760, 50, 1460, -3680, 140, 1540);  // 舞台西彩旗（内收且匹配身高）
            Add(list, ArchipelagoBlockKind.PropSolid, -2920, 50, 1460, -2840, 140, 1540);  // 舞台东彩旗
            Add(list, ArchipelagoBlockKind.PropSolid, -4174, 0, -736, -4066, 72, -624);    // 西湾沙滩篝火
            int[,] palms = { { -4650, 1550 }, { -5650, 1620 }, { -6250, 1550 }, { -4750, -1600 }, { -5800, -1580 }, { -2650, -1650 } };
            for (int i = 0; i < palms.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, palms[i, 0] - 32, 0, palms[i, 1] - 32, palms[i, 0] + 32, 250, palms[i, 1] + 32);
            int[,] parasols = { { -4800, 1380 }, { -5350, 1400 }, { -5900, 1380 }, { -4850, -1420 }, { -5450, -1420 } };
            for (int i = 0; i < parasols.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, parasols[i, 0] - 18, 0, parasols[i, 1] - 18, parasols[i, 0] + 18, 225, parasols[i, 1] + 18);
            Add(list, ArchipelagoBlockKind.PropSolid, -6560, 0, -870, -6280, 170, -630);   // 海滨礁石0
            Add(list, ArchipelagoBlockKind.PropSolid, -6540, 0, 40, -6300, 145, 260);      // 海滨礁石1
            Add(list, ArchipelagoBlockKind.PropSolid, -6480, 400, 425, -6290, 545, 615);   // 瀑布顶礁石2
            Add(list, ArchipelagoBlockKind.PropSolid, -6480, 400, 885, -6290, 545, 1075);  // 瀑布顶礁石3
            Add(list, ArchipelagoBlockKind.PropSolid, -6340, -27, 460, -6160, 63, 620);    // 西瀑布池岸礁石左
            Add(list, ArchipelagoBlockKind.PropSolid, -6340, -27, 880, -6160, 63, 1040);   // 西瀑布池岸礁石右

            // 北侧天空浮岛设施（避开北桥、天梯与弹簧跳转走廊）
            Add(list, ArchipelagoBlockKind.PropSolid, -210, 200, 2830, -120, 560, 2930); // 北蓝拱门西柱
            Add(list, ArchipelagoBlockKind.PropSolid, 120, 200, 2830, 210, 560, 2930);   // 北蓝拱门东柱
            Add(list, ArchipelagoBlockKind.PropSolid, -1105, 200, 3330, -995, 460, 3470); // 港湾售货亭（贴合实际尺寸）
            Add(list, ArchipelagoBlockKind.PropSolid, 900, 200, 3310, 1000, 240, 3490);   // 云端长椅1
            Add(list, ArchipelagoBlockKind.PropSolid, 900, 200, 3810, 1000, 240, 3990);   // 云端长椅2
            Add(list, ArchipelagoBlockKind.PropSolid, 62, 840, 5462, 338, 1440, 5738);    // 观景灯塔塔身
            Add(list, ArchipelagoBlockKind.PropSolid, -35, 200, 4455, 75, 310, 4565);     // 云端晶石堆1（外移脱离瀑布池壁）
            Add(list, ArchipelagoBlockKind.PropSolid, 425, 200, 4455, 535, 310, 4565);    // 云端晶石堆2（外移脱离瀑布池壁）
            Add(list, ArchipelagoBlockKind.PropSolid, -536, 200, 3334, -504, 450, 3366);  // 北岛路灯西南
            Add(list, ArchipelagoBlockKind.PropSolid, 544, 200, 3334, 576, 450, 3366);    // 北岛路灯东南
            Add(list, ArchipelagoBlockKind.PropSolid, -536, 200, 4234, -504, 450, 4266);  // 北岛路灯西北
            Add(list, ArchipelagoBlockKind.PropSolid, 704, 200, 4234, 736, 450, 4266);    // 北岛路灯东北
            Add(list, ArchipelagoBlockKind.PropSolid, -496, 520, 5134, -464, 770, 5166);  // 上层观景台西路灯
            Add(list, ArchipelagoBlockKind.PropSolid, 744, 520, 5134, 776, 770, 5166);    // 上层观景台东路灯
            Add(list, ArchipelagoBlockKind.PropSolid, -324, 150, 4336, -306, 590, 4354);  // 天梯西南导柱
            Add(list, ArchipelagoBlockKind.PropSolid, -74, 150, 4336, -56, 590, 4354);    // 天梯东南导柱
            Add(list, ArchipelagoBlockKind.PropSolid, -324, 150, 4556, -306, 590, 4574);  // 天梯西北导柱
            Add(list, ArchipelagoBlockKind.PropSolid, -74, 150, 4556, -56, 590, 4574);    // 天梯东北导柱
            Add(list, ArchipelagoBlockKind.PropSolid, 95, 511, 4605, 405, 526, 4635);     // 上层天池南边沿
            Add(list, ArchipelagoBlockKind.PropSolid, 95, 511, 4885, 405, 526, 4915);     // 上层天池北边沿
            Add(list, ArchipelagoBlockKind.PropSolid, 80, 194, 4295, 420, 212, 4325);     // 下层瀑布潭南边沿
        }

        static void AddParkDecorColliders(List<ArchipelagoBlock> list)
        {
            // 游乐园静态树干/棕榈/长椅/躺椅/路灯/垃圾桶/遮阳伞/奇石/立式招牌（与 Bot 路网和回放路线无冲突）
            int[,] trees =
            {
                { 3520, 200 }, { 4500, 1900 }, { 6000, 1900 },
                { 7320, 300 }, { 3480, -1850 }, { 5500, -1600 }
            };
            for (int i = 0; i < trees.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, trees[i, 0] - 36, 0, trees[i, 1] - 36, trees[i, 0] + 36, 280, trees[i, 1] + 36);

            int[,] parkPalms = { { 5950, -260 }, { 6620, -220 }, { 7260, -340 } };
            for (int i = 0; i < parkPalms.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, parkPalms[i, 0] - 32, 0, parkPalms[i, 1] - 32, parkPalms[i, 0] + 32, 280, parkPalms[i, 1] + 32);

            int[,] benches = { { 3720, 440 }, { 4300, 1120 }, { 4560, -10 }, { 6480, 320 } };
            for (int i = 0; i < benches.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, benches[i, 0] - 65, 0, benches[i, 1] - 32, benches[i, 0] + 65, 90, benches[i, 1] + 32);

            int[,] loungers = { { 6400, -280 }, { 6760, -280 }, { 6960, -280 }, { 7120, -280 } };
            for (int i = 0; i < loungers.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, loungers[i, 0] - 49, 0, loungers[i, 1] - 67, loungers[i, 0] + 49, 75, loungers[i, 1] + 67);

            int[,] lanterns =
            {
                { 3650, 360 }, { 4460, 410 }, { 3980, -520 }, { 4560, -1040 }, { 5250, -1050 },
                { 4810, -10 }, { 5640, -10 }, { 5970, 320 }, { 6100, 1400 }
            };
            for (int i = 0; i < lanterns.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, lanterns[i, 0] - 16, 0, lanterns[i, 1] - 16, lanterns[i, 0] + 16, 250, lanterns[i, 1] + 16);

            int[,] trashes = { { 4420, 1120 }, { 5520, 290 } };
            for (int i = 0; i < trashes.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, trashes[i, 0] - 24, 0, trashes[i, 1] - 24, trashes[i, 0] + 24, 100, trashes[i, 1] + 24);

            int[,] parasols = { { 6480, -210 }, { 7040, -230 } };
            for (int i = 0; i < parasols.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, parasols[i, 0] - 18, 0, parasols[i, 1] - 18, parasols[i, 0] + 18, 225, parasols[i, 1] + 18);

            int[,] rocks = { { 7260, 530 }, { 6140, 1720 }, { 6600, 1870 }, { 7080, 530 }, { 6510, 510 }, { 6930, 510 } };
            for (int i = 0; i < rocks.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, rocks[i, 0] - 42, 0, rocks[i, 1] - 42, rocks[i, 0] + 42, 115, rocks[i, 1] + 42);

            int[,] standingSigns =
            {
                { 6260, 520 }, { 3620, -140 }, { 4400, -620 }, { 4860, -460 }, { 5660, 350 },
                { 6120, -330 }, { 5320, -120 }, { 4210, 490 }, { 4180, -1050 }, { 6270, 310 }
            };
            for (int i = 0; i < standingSigns.GetLength(0); i++)
            {
                int hw = i < 7 ? 85 : 24;
                int hh = i < 7 ? 210 : 230;
                Add(list, ArchipelagoBlockKind.PropSolid, standingSigns[i, 0] - hw, 0, standingSigns[i, 1] - 14, standingSigns[i, 0] + hw, hh, standingSigns[i, 1] + 14);
            }
            Add(list, ArchipelagoBlockKind.PropSolid, 4690, 0, 265, 4750, 270, 292);      // 过山车入口牌坊南柱
            Add(list, ArchipelagoBlockKind.PropSolid, 4690, 0, 428, 4750, 270, 455);      // 过山车入口牌坊北柱
            Add(list, ArchipelagoBlockKind.PropSolid, 3550, 0, 565, 3730, 180, 615);      // 返回主城路牌
            Add(list, ArchipelagoBlockKind.PropSolid, 3716, 0, 1031, 3784, 155, 1099);    // 游乐园导游乔比
            Add(list, ArchipelagoBlockKind.PropSolid, 5960, -60, -1790, 6090, 0, -1660);  // 泳池喷泉1底座
            Add(list, ArchipelagoBlockKind.PropSolid, 6010, -60, -1390, 6140, 0, -1260);  // 泳池喷泉2底座
            Add(list, ArchipelagoBlockKind.PropSolid, 6580, 448, 830, 6860, 502, 1010);    // 假山瀑布顶溢流口
            foreach (int px in new[] { 6450, 6720, 6980 })
            {
                foreach (int pz in new[] { -1020, -1204 })
                    Add(list, ArchipelagoBlockKind.PropSolid, px - 12, 150, pz, px + 12, 580, pz + 24);
            }
            foreach (int ex in new[] { 7097, 7285 })
            {
                foreach (int pz in new[] { -1203, -1015 })
                    Add(list, ArchipelagoBlockKind.PropSolid, ex, -150, pz, ex + 18, 630, pz + 18);
            }
        }

        static void AddHomeIslandColliders(List<ArchipelagoBlock> list)
        {
            // 6 号岛四周彩篱护栏（西边桥口完全敞开）
            Add(list, ArchipelagoBlockKind.PropSolid, 3020, 0, -2505, 5650, 105, -2455); // 北彩篱
            Add(list, ArchipelagoBlockKind.PropSolid, 3020, 0, -4945, 5650, 105, -4895); // 南彩篱
            Add(list, ArchipelagoBlockKind.PropSolid, 5595, 0, -4920, 5645, 105, -2480); // 东彩篱

            // 对角外侧两棵疏朗大树
            int[,] homeTrees = { { 3060, -2580 }, { 5500, -4800 } };
            for (int i = 0; i < homeTrees.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, homeTrees[i, 0] - 38, 0, homeTrees[i, 1] - 38, homeTrees[i, 0] + 38, 300, homeTrees[i, 1] + 38);

            // 庭院路灯与木桥两侧装饰方柱
            int[,] homeLamps = { { 2980, -3230 }, { 2980, -3680 }, { 4010, -3420 }, { 4010, -3980 } };
            for (int i = 0; i < homeLamps.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, homeLamps[i, 0] - 18, 0, homeLamps[i, 1] - 18, homeLamps[i, 0] + 18, 250, homeLamps[i, 1] + 18);
            Add(list, ArchipelagoBlockKind.PropSolid, 2928, 0, -3012, 2992, 185, -2948); // 家园迎宾气球

            int[,] brPosts = { { 2215, -3115 }, { 2215, -3685 }, { 2885, -3115 }, { 2885, -3685 } };
            for (int i = 0; i < brPosts.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, brPosts[i, 0] - 22, 0, brPosts[i, 1] - 22, brPosts[i, 0] + 22, 110, brPosts[i, 1] + 22);
        }

        static void AddSprintTrackIsland(List<ArchipelagoBlock> list)
        {
            // 7 号岛「赛跑田径岛」：主平台 (x -80..-28, z -72..-28) + 东桥连南商场 + 北桥连西海滨
            Add(list, ArchipelagoBlockKind.SprintGround, -8000, -300, -7200, -2800, 0, -2800);
            Add(list, ArchipelagoBlockKind.Bridge, -2800, -60, -4200, -2200, 0, -3800);
            Add(list, ArchipelagoBlockKind.Rail, -2800, 0, -4200, -2200, 45, -4182);
            Add(list, ArchipelagoBlockKind.Rail, -2800, 0, -3818, -2200, 45, -3800);
            Add(list, ArchipelagoBlockKind.Bridge, -4400, -60, -2800, -4000, 0, -2000);
            Add(list, ArchipelagoBlockKind.Rail, -4400, 0, -2800, -4382, 45, -2000);
            Add(list, ArchipelagoBlockKind.Rail, -4018, 0, -2800, -4000, 45, -2000);

            // 跑道外非通行静态碰撞（内场领奖台、看台、起跑发令柱、终点拱门外立柱）
            Add(list, ArchipelagoBlockKind.PropSolid, -5580, 0, -5140, -5220, 85, -4860);   // 中心领奖台
            Add(list, ArchipelagoBlockKind.PropSolid, -6400, 0, -7060, -4400, 220, -6580); // 南看台
            Add(list, ArchipelagoBlockKind.PropSolid, -7600, 0, -3420, -6400, 220, -2980); // 西北看台
            Add(list, ArchipelagoBlockKind.PropSolid, -5100, 0, -3550, -5000, 145, -3450); // 起跑发令台
            Add(list, ArchipelagoBlockKind.PropSolid, -5450, 0, -4420, -5350, 360, -4340); // 终点拱门内侧柱
            Add(list, ArchipelagoBlockKind.PropSolid, -5450, 0, -3660, -5350, 360, -3580); // 终点拱门外侧柱
            // 四座体育场夜间泛光灯塔底柱
            int[,] towers = { { -7820, -6920 }, { -3020, -6920 }, { -7820, -3080 }, { -3020, -3080 } };
            for (int i = 0; i < towers.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, towers[i, 0] - 28, 0, towers[i, 1] - 28, towers[i, 0] + 28, 360, towers[i, 1] + 28);
        }

        static void AddDrivingIsland(List<ArchipelagoBlock> list)
        {
            // 8 号岛「极速赛车岛」：开阔大岛 (x -116..-24, z 28..96) + 东南桥连西海滨岛北岸
            Add(list, ArchipelagoBlockKind.DriveGround, -11600, -300, 2800, -2400, 0, 9600);
            Add(list, ArchipelagoBlockKind.Bridge, -3600, -60, 2000, -3000, 0, 2800);
            Add(list, ArchipelagoBlockKind.Rail, -3600, 0, 2000, -3582, 45, 2800);
            Add(list, ArchipelagoBlockKind.Rail, -3018, 0, 2000, -3000, 45, 2800);

            // 环岛低矮安全护栏（南侧 x=-36..-30 留出桥梁出口）
            Add(list, ArchipelagoBlockKind.PropSolid, -11600, 0, 2800, -11530, 120, 9600); // 西护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -2470, 0, 2800, -2400, 120, 9600);   // 东护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -11600, 0, 9530, -2400, 120, 9600);  // 北护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -11600, 0, 2800, -3620, 120, 2870);  // 南左护栏
            Add(list, ArchipelagoBlockKind.PropSolid, -2980, 0, 2800, -2400, 120, 2870);   // 南右护栏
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
        /// 落海时检查是否位于西侧海滨岛、北侧天空岛或南侧商场岛海域；
        /// 若是，返回对应新岛的重生点（完全不干扰游乐园与主城既有判定）。
        /// </summary>
        public static bool TryGetExpansionRespawn(FixVec3 position, int playerId, out FixVec3 spawn)
        {
            if (IsInHomeIsland(position))
            {
                spawn = HomeSpawnPoint(playerId);
                return true;
            }
            if (position.X < C(-2500) && position.Z < C(-2500))
            {
                spawn = SprintSpawns[(playerId & 0x7FFFFFFF) % SprintSpawns.Length];
                return true;
            }
            if (position.Z > C(2300) && position.X <= C(-2300))
            {
                spawn = DriveSpawns[(playerId & 0x7FFFFFFF) % DriveSpawns.Length];
                return true;
            }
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
            if (position.Z < C(-1600) && position.X <= C(2500))
            {
                spawn = SouthSpawns[(playerId & 0x7FFFFFFF) % SouthSpawns.Length];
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
