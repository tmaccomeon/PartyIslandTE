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
        HomeGround = 15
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
            Add(list, ArchipelagoBlockKind.PropSolid, 2980, 0, -3110, 3100, 210, -2990); // 布置家园路牌

            // ---- 5. 南岛商场建筑/喷泉/长椅 与 六岛全部静态摆件实体碰撞（零穿模治理） ----
            AddMallColliders(list);
            AddExistingPropColliders(list);
            AddParkDecorColliders(list);
            AddHomeIslandColliders(list);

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

            // 1号店：甜甜甜品屋（西北角，建筑+前摊柜台）
            Add(list, ArchipelagoBlockKind.PropSolid, -1550, 0, -2800, -950, 350, -2400);
            Add(list, ArchipelagoBlockKind.PropSolid, -1400, 0, -3050, -1100, 120, -2910);

            // 2号店：奇趣玩具城（东北角，建筑+前摊柜台）
            Add(list, ArchipelagoBlockKind.PropSolid, 950, 0, -2800, 1550, 350, -2400);
            Add(list, ArchipelagoBlockKind.PropSolid, 1100, 0, -3050, 1400, 120, -2910);

            // 3号店：梦幻精品馆（西南角，建筑+前摊柜台）
            Add(list, ArchipelagoBlockKind.PropSolid, -1550, 0, -4500, -950, 350, -4050);
            Add(list, ArchipelagoBlockKind.PropSolid, -1400, 0, -3950, -1100, 120, -3810);

            // 4号店：萌宠零食与收购站（东南角，建筑+前摊售货亭）
            Add(list, ArchipelagoBlockKind.PropSolid, 950, 0, -4500, 1550, 350, -4050);
            Add(list, ArchipelagoBlockKind.PropSolid, 1100, 0, -3950, 1400, 150, -3810);

            // 中央许愿喷泉池壁与中心金色雕像柱
            Add(list, ArchipelagoBlockKind.PropSolid, -240, 0, -3640, 240, 75, -3160);
            Add(list, ArchipelagoBlockKind.PropSolid, -90, 75, -3490, 90, 300, -3310);

            // 南端萌趣百货大楼地标
            Add(list, ArchipelagoBlockKind.PropSolid, -750, 0, -5120, 750, 450, -4620);

            // 商场自动售货机、广场长椅、四季树干、路灯、欢迎牌、路牌与玩具城展示道具
            Add(list, ArchipelagoBlockKind.PropSolid, -780, 0, -3420, -660, 210, -3280);
            Add(list, ArchipelagoBlockKind.PropSolid, 660, 0, -3420, 780, 210, -3280);
            Add(list, ArchipelagoBlockKind.PropSolid, -520, 0, -2640, -380, 95, -2520);
            Add(list, ArchipelagoBlockKind.PropSolid, 220, 0, -2640, 360, 95, -2520);
            Add(list, ArchipelagoBlockKind.PropSolid, -1935, 0, -2435, -1865, 220, -2365);
            Add(list, ArchipelagoBlockKind.PropSolid, 1865, 0, -2435, 1935, 220, -2365);
            Add(list, ArchipelagoBlockKind.PropSolid, -1935, 0, -4835, -1865, 220, -4765);
            Add(list, ArchipelagoBlockKind.PropSolid, 1865, 0, -4835, 1935, 220, -4765);
            Add(list, ArchipelagoBlockKind.PropSolid, 155, 0, -2255, 215, 190, -2185);  // 欢迎牌
            Add(list, ArchipelagoBlockKind.PropSolid, 2020, 0, -3085, 2100, 195, -3015); // 东桥路牌
            int[,] mallLamps = { { -550, -2580 }, { 420, -2580 }, { -680, -3950 }, { 680, -3950 } };
            for (int i = 0; i < mallLamps.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, mallLamps[i, 0] - 18, 0, mallLamps[i, 1] - 18, mallLamps[i, 0] + 18, 250, mallLamps[i, 1] + 18);
            int[,] mallToys = { { 1020, -2980 }, { 1480, -2980 } };
            for (int i = 0; i < mallToys.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, mallToys[i, 0] - 42, 0, mallToys[i, 1] - 42, mallToys[i, 0] + 42, 100, mallToys[i, 1] + 42);
        }

        static void AddExistingPropColliders(List<ArchipelagoBlock> list)
        {
            // 主城重要摆件（严格避开 PartyReplay 回放路线与机器人走廊）
            Add(list, ArchipelagoBlockKind.PropSolid, 640, 0, 300, 840, 200, 490);         // 萌宠小屋
            Add(list, ArchipelagoBlockKind.PropSolid, -500, 0, 345, -390, 210, 415);      // 换装镜
            Add(list, ArchipelagoBlockKind.PropSolid, -640, 0, 810, -440, 250, 1020);     // 主城西北嘉年华帐篷
            Add(list, ArchipelagoBlockKind.PropSolid, 1080, 0, 880, 1320, 250, 1120);     // 主城东北嘉年华帐篷
            Add(list, ArchipelagoBlockKind.PropSolid, 440, 0, 820, 680, 220, 980);        // 主城北小摊
            Add(list, ArchipelagoBlockKind.PropSolid, -710, 0, -950, -530, 100, -810);    // 主城西南野餐桌
            Add(list, ArchipelagoBlockKind.PropSolid, -625, 0, 290, -535, 95, 430);       // 广场长椅
            Add(list, ArchipelagoBlockKind.PropSolid, -475, 0, -475, -425, 240, -425);    // 主城西路灯
            Add(list, ArchipelagoBlockKind.PropSolid, 425, 0, 355, 475, 240, 405);        // 主城东路灯
            Add(list, ArchipelagoBlockKind.PropSolid, 655, 0, -205, 705, 340, -155);      // 竞技场拱门左柱
            Add(list, ArchipelagoBlockKind.PropSolid, 1095, 0, -205, 1145, 340, -155);    // 竞技场拱门右柱
            Add(list, ArchipelagoBlockKind.PropSolid, 348, 0, -155, 388, 145, -115);      // 抢金币告示牌（避开 (3,0,-1) 出生点）
            Add(list, ArchipelagoBlockKind.PropSolid, 265, 0, -545, 355, 95, -455);       // 竞技场宝箱
            Add(list, ArchipelagoBlockKind.PropSolid, 2805, 0, 205, 2895, 95, 295);       // 东岸小岛宝箱
            Add(list, ArchipelagoBlockKind.PropSolid, 2430, 0, 270, 2530, 110, 370);      // 东岛晶石堆
            Add(list, ArchipelagoBlockKind.PropSolid, -485, 0, -1165, -335, 180, -1115);  // 南桥指路牌
            Add(list, ArchipelagoBlockKind.PropSolid, -1245, 300, -1020, -1105, 500, -860); // 西高台帐篷
            Add(list, ArchipelagoBlockKind.PropSolid, -1445, 300, -1045, -1355, 390, -955); // 西高台宝箱
            Add(list, ArchipelagoBlockKind.PropSolid, -1480, 300, -1085, -1040, 395, -1035); // 西高台南围栏
            Add(list, ArchipelagoBlockKind.PropSolid, -1485, 300, -1060, -1435, 395, -530);  // 西高台西围栏
            Add(list, ArchipelagoBlockKind.PropSolid, -1445, 100, 655, -1345, 200, 855);     // 西中台双木桶
            Add(list, ArchipelagoBlockKind.PropSolid, -230, 0, 1070, -170, 100, 1130);       // 北门绿篱左
            Add(list, ArchipelagoBlockKind.PropSolid, 170, 0, 1070, 230, 100, 1130);         // 北门绿篱右
            Add(list, ArchipelagoBlockKind.PropSolid, 1555, 0, 156, 1585, 120, 182);         // 渡船西栈桥北柱
            Add(list, ArchipelagoBlockKind.PropSolid, 1555, 0, -182, 1585, 120, -156);       // 渡船西栈桥南柱
            Add(list, ArchipelagoBlockKind.PropSolid, 2415, 0, 156, 2445, 120, 182);         // 渡船东栈桥北柱
            Add(list, ArchipelagoBlockKind.PropSolid, 2415, 0, -182, 2445, 120, -156);       // 渡船东栈桥南柱

            // 西侧海滨嘉年华岛建筑/拱门柱/棕榈/遮阳伞/球网柱/彩旗/礁石
            Add(list, ArchipelagoBlockKind.PropSolid, -2560, 0, -220, -2480, 400, -130); // 红拱门南柱
            Add(list, ArchipelagoBlockKind.PropSolid, -2560, 0, 130, -2480, 400, 220);   // 红拱门北柱
            Add(list, ArchipelagoBlockKind.PropSolid, -3010, 0, 560, -2690, 310, 880);   // 帐篷4
            Add(list, ArchipelagoBlockKind.PropSolid, -4110, 0, 520, -3790, 310, 840);   // 帐篷5
            Add(list, ArchipelagoBlockKind.PropSolid, -2820, 0, 1380, -2620, 250, 1660); // 摊位2
            Add(list, ArchipelagoBlockKind.PropSolid, -4150, 0, 1380, -3950, 250, 1660); // 摊位3
            Add(list, ArchipelagoBlockKind.PropSolid, -2800, 0, -700, -2560, 260, -460); // 嘉年华售票亭
            Add(list, ArchipelagoBlockKind.PropSolid, -3580, 50, 1590, -3460, 230, 1710); // 街机1
            Add(list, ArchipelagoBlockKind.PropSolid, -3180, 50, 1590, -3060, 230, 1710); // 街机2
            Add(list, ArchipelagoBlockKind.PropSolid, -3750, 0, -325, -3550, 105, -175); // 海滨野餐桌1
            Add(list, ArchipelagoBlockKind.PropSolid, -4120, 0, -325, -3920, 105, -175); // 海滨野餐桌2
            Add(list, ArchipelagoBlockKind.PropSolid, -4300, 0, 290, -4200, 95, 470);    // 海滨长椅1
            Add(list, ArchipelagoBlockKind.PropSolid, -4300, 0, -470, -4200, 95, -290);  // 海滨长椅2
            Add(list, ArchipelagoBlockKind.PropSolid, -3418, 0, -738, -3382, 200, -702); // 沙滩球网北柱
            Add(list, ArchipelagoBlockKind.PropSolid, -3418, 0, -1598, -3382, 200, -1562); // 沙滩球网南柱
            Add(list, ArchipelagoBlockKind.PropSolid, -3820, 50, 1460, -3740, 340, 1540);  // 舞台西彩旗
            Add(list, ArchipelagoBlockKind.PropSolid, -2860, 50, 1460, -2780, 340, 1540);  // 舞台东彩旗
            int[,] palms = { { -4650, 1550 }, { -5650, 1620 }, { -6250, 1550 }, { -4750, -1600 }, { -5800, -1580 }, { -2650, -1650 } };
            for (int i = 0; i < palms.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, palms[i, 0] - 32, 0, palms[i, 1] - 32, palms[i, 0] + 32, 250, palms[i, 1] + 32);
            int[,] parasols = { { -4800, 1380 }, { -5350, 1400 }, { -5900, 1380 }, { -4850, -1420 }, { -5450, -1420 } };
            for (int i = 0; i < parasols.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, parasols[i, 0] - 18, 0, parasols[i, 1] - 18, parasols[i, 0] + 18, 225, parasols[i, 1] + 18);
            Add(list, ArchipelagoBlockKind.PropSolid, -6560, 0, -870, -6280, 170, -630);   // 海滨礁石0
            Add(list, ArchipelagoBlockKind.PropSolid, -6540, 0, 40, -6300, 145, 260);      // 海滨礁石1
            Add(list, ArchipelagoBlockKind.PropSolid, -6520, 400, 425, -6300, 545, 615);   // 瀑布顶礁石2
            Add(list, ArchipelagoBlockKind.PropSolid, -6520, 400, 885, -6300, 545, 1075);  // 瀑布顶礁石3

            // 北侧天空浮岛设施（避开北桥、天梯与弹簧跳转走廊）
            Add(list, ArchipelagoBlockKind.PropSolid, -210, 200, 2830, -120, 560, 2930); // 北蓝拱门西柱
            Add(list, ArchipelagoBlockKind.PropSolid, 120, 200, 2830, 210, 560, 2930);   // 北蓝拱门东柱
            Add(list, ArchipelagoBlockKind.PropSolid, -1190, 200, 3260, -910, 460, 3540); // 港湾售货亭
            Add(list, ArchipelagoBlockKind.PropSolid, 900, 200, 3310, 1000, 295, 3490);   // 云端长椅1
            Add(list, ArchipelagoBlockKind.PropSolid, 900, 200, 3810, 1000, 295, 3990);   // 云端长椅2
            Add(list, ArchipelagoBlockKind.PropSolid, 62, 840, 5462, 338, 1440, 5738);    // 观景灯塔塔身
            Add(list, ArchipelagoBlockKind.PropSolid, 15, 200, 4455, 125, 310, 4565);     // 云端晶石堆1
            Add(list, ArchipelagoBlockKind.PropSolid, 375, 200, 4455, 485, 310, 4565);    // 云端晶石堆2
            Add(list, ArchipelagoBlockKind.PropSolid, 544, 200, 3334, 576, 450, 3366);    // 北岛路灯东南
            Add(list, ArchipelagoBlockKind.PropSolid, -536, 200, 4234, -504, 450, 4266);  // 北岛路灯西北
            Add(list, ArchipelagoBlockKind.PropSolid, 704, 200, 4234, 736, 450, 4266);    // 北岛路灯东北
            Add(list, ArchipelagoBlockKind.PropSolid, -496, 520, 5134, -464, 770, 5166);  // 上层观景台西路灯
            Add(list, ArchipelagoBlockKind.PropSolid, 744, 520, 5134, 776, 770, 5166);    // 上层观景台东路灯
        }

        static void AddParkDecorColliders(List<ArchipelagoBlock> list)
        {
            // 游乐园静态树干/棕榈/长椅/躺椅/路灯/垃圾桶/遮阳伞/奇石/立式招牌（与 Bot 路网和回放路线无冲突）
            int[,] trees =
            {
                { 3520, 200 }, { 3500, -600 }, { 3520, -1100 }, { 4500, 1900 }, { 5200, 1900 },
                { 6000, 1900 }, { 7300, 300 }, { 7300, -200 }, { 3480, -1850 }, { 5500, -1600 }
            };
            for (int i = 0; i < trees.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, trees[i, 0] - 36, 0, trees[i, 1] - 36, trees[i, 0] + 36, 280, trees[i, 1] + 36);

            int[,] parkPalms = { { 6050, -260 }, { 6800, -220 }, { 7260, -280 } };
            for (int i = 0; i < parkPalms.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, parkPalms[i, 0] - 32, 0, parkPalms[i, 1] - 32, parkPalms[i, 0] + 32, 280, parkPalms[i, 1] + 32);

            int[,] benches = { { 3860, 480 }, { 4300, 1120 }, { 4560, -10 }, { 6480, 320 } };
            for (int i = 0; i < benches.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, benches[i, 0] - 65, 0, benches[i, 1] - 32, benches[i, 0] + 65, 90, benches[i, 1] + 32);

            int[,] loungers = { { 6400, -280 }, { 6760, -280 }, { 6960, -280 }, { 7120, -280 } };
            for (int i = 0; i < loungers.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, loungers[i, 0] - 60, 0, loungers[i, 1] - 34, loungers[i, 0] + 60, 70, loungers[i, 1] + 34);

            int[,] lanterns =
            {
                { 3650, 490 }, { 4460, 410 }, { 3920, -520 }, { 4560, -1040 }, { 5250, -1050 },
                { 4700, -10 }, { 5640, -10 }, { 5970, 320 }, { 6100, 1400 }
            };
            for (int i = 0; i < lanterns.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, lanterns[i, 0] - 16, 0, lanterns[i, 1] - 16, lanterns[i, 0] + 16, 250, lanterns[i, 1] + 16);

            int[,] trashes = { { 4320, 1120 }, { 5520, 290 } };
            for (int i = 0; i < trashes.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, trashes[i, 0] - 24, 0, trashes[i, 1] - 24, trashes[i, 0] + 24, 100, trashes[i, 1] + 24);

            int[,] parasols = { { 6480, -210 }, { 7040, -230 } };
            for (int i = 0; i < parasols.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, parasols[i, 0] - 18, 0, parasols[i, 1] - 18, parasols[i, 0] + 18, 225, parasols[i, 1] + 18);

            int[,] rocks = { { 7260, 530 }, { 6140, 1720 }, { 6600, 1870 }, { 7000, 530 }, { 6510, 510 }, { 6930, 510 } };
            for (int i = 0; i < rocks.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, rocks[i, 0] - 52, 0, rocks[i, 1] - 52, rocks[i, 0] + 52, 115, rocks[i, 1] + 52);

            Add(list, ArchipelagoBlockKind.PropSolid, 6410, 0, -1490, 6510, 240, -1410); // 泳池南角嘉年华帐篷（若生成则对齐）

            int[,] standingSigns =
            {
                { 6350, 520 }, { 3620, -140 }, { 4400, -620 }, { 4750, -460 }, { 5660, 350 },
                { 6120, -330 }, { 5320, -120 }, { 4210, 490 }, { 4180, -1050 }, { 6270, 310 }
            };
            for (int i = 0; i < standingSigns.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, standingSigns[i, 0] - 24, 0, standingSigns[i, 1] - 16, standingSigns[i, 0] + 24, 210, standingSigns[i, 1] + 16);
        }

        static void AddHomeIslandColliders(List<ArchipelagoBlock> list)
        {
            // 6 号岛四周彩篱护栏（西边桥口完全敞开）
            Add(list, ArchipelagoBlockKind.PropSolid, 3020, 0, -2505, 5650, 105, -2455); // 北彩篱
            Add(list, ArchipelagoBlockKind.PropSolid, 3020, 0, -4945, 5650, 105, -4895); // 南彩篱
            Add(list, ArchipelagoBlockKind.PropSolid, 5595, 0, -4920, 5645, 105, -2480); // 东彩篱

            // 四角大树
            int[,] homeTrees = { { 3040, -2580 }, { 5520, -2580 }, { 5520, -4820 }, { 3040, -4820 } };
            for (int i = 0; i < homeTrees.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, homeTrees[i, 0] - 38, 0, homeTrees[i, 1] - 38, homeTrees[i, 0] + 38, 300, homeTrees[i, 1] + 38);

            // 庭院路灯与木桥两侧装饰方柱
            int[,] homeLamps = { { 2980, -3120 }, { 2980, -3680 }, { 4010, -3420 }, { 4010, -3980 } };
            for (int i = 0; i < homeLamps.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, homeLamps[i, 0] - 18, 0, homeLamps[i, 1] - 18, homeLamps[i, 0] + 18, 250, homeLamps[i, 1] + 18);

            int[,] brPosts = { { 2215, -3115 }, { 2215, -3685 }, { 2885, -3115 }, { 2885, -3685 } };
            for (int i = 0; i < brPosts.GetLength(0); i++)
                Add(list, ArchipelagoBlockKind.PropSolid, brPosts[i, 0] - 22, 0, brPosts[i, 1] - 22, brPosts[i, 0] + 22, 110, brPosts[i, 1] + 22);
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
