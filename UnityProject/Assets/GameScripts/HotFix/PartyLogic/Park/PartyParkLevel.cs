using System.Collections.Generic;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>游乐园岛的地形种类（画面层按种类选模型和材质）。</summary>
    public enum ParkBlockKind : byte
    {
        Ground = 0,
        Bridge = 1,
        Rail = 2,
        Gate = 3,
        Wall = 4,
        Roof = 5,
        /// <summary>室内地板：只给画面用（顶面和地面齐平），不加进物理世界。</summary>
        Floor = 6,
        Glass = 7,
        Rock = 8,
        PoolFloor = 9,
        PoolWall = 10,
        Stair = 11,
        Counter = 12,
        Shelf = 13,
        Furniture = 14,
        Deck = 15,
        /// <summary>秋千架之类的细柱和横梁。</summary>
        Frame = 16,
        /// <summary>塔台（滑梯平台、水滑梯塔、栈道塔）。</summary>
        Tower = 17
    }

    /// <summary>设施编号：ParkBlock.Group、触发区、座位都用它标明归属。</summary>
    public static class ParkGroup
    {
        public const int Ground = 0;
        public const int Bridge = 1;
        public const int Gate = 2;
        public const int Market = 3;
        public const int House = 4;
        public const int Cafe = 5;
        public const int Rockery = 6;
        public const int Slide = 7;
        public const int Trampoline = 8;
        public const int Swing = 9;
        public const int Coaster = 10;
        public const int WaterPark = 11;
        public const int GlassWalk = 12;
        public const int FerrisWheel = 13;
        public const int Count = 14;
    }

    /// <summary>一块静态地形。Group 是 ParkGroup 里的设施编号（画面层分组、镜头遮挡淡出用）。</summary>
    public struct ParkBlock
    {
        public ParkBlockKind Kind;
        public FixBox Box;
        public int Group;
    }

    public struct ParkTrigger
    {
        public int Id;
        public int Group;
        public FixBox Area;
    }

    /// <summary>座位：Position 是坐下后身体底面中心；YawDeg 是朝向（整数度，0 = +Z，90 = +X，顺时针俯视）。</summary>
    public struct ParkSeat
    {
        public int Id;
        public int Group;
        public FixVec3 Position;
        public int YawDeg;
    }

    /// <summary>秋千的一个座位：单摆支点、绳长、摆动平面朝向（YawDeg 方向为“向前”）、上座触发区。</summary>
    public struct ParkSwing
    {
        public int TriggerId;
        public FixVec3 Pivot;
        public Fix64 RopeLength;
        public int YawDeg;
        public FixBox MountArea;
    }

    public struct WaterArea
    {
        public FixBox Box;
        public Fix64 SurfaceY;
        public bool Deep;
    }

    /// <summary>门洞（不是碰撞，给画面摆门框和机器人找路用）。</summary>
    public struct ParkDoor
    {
        public int Group;
        public FixBox Opening;
        /// <summary>从室外走进门的方向（整数度，约定同 ParkSeat.YawDeg）。</summary>
        public int EnterYawDeg;
    }

    /// <summary>小地图条目。</summary>
    public struct ParkFacility
    {
        public int Group;
        public string Name;
        public FixVec3 Center;
        /// <summary>俯视外接矩形（Y 分量是该设施碰撞块的最低和最高处）。</summary>
        public FixBox Bounds;
        public int BlockCount;
    }

    /// <summary>
    /// 游乐园岛的关卡数据（暂存版，未接入 PartyLevel）。全部是常量，坐标单位米，Y 向上，地面 Y=0。
    /// 源码里的坐标用整数厘米写（C()/B() 辅助函数换算成 Fix64），不出现浮点数。
    /// </summary>
    public static class PartyParkLevel
    {
        // ---- 触发器 Id（现有关卡用了 1、10~12）----
        public const int FirstTriggerId = 100;
        public const int SlideEntryTrigger = 100;
        public const int FirstTrampolineTrigger = 101;   // 101、102
        public const int FirstSwingTrigger = 103;        // 103、104
        public const int CoasterBoardTrigger = 105;
        public const int WaterSlideEntryTrigger = 106;
        public const int FirstFountainTrigger = 107;     // 107、108
        public const int CafeCounterTrigger = 110;
        public const int FirstShelfTrigger = 111;        // 111、112、113
        public const int CheckoutTrigger = 114;
        /// <summary>山洞内部（净高 1.8 米）。物理没有天花板碰撞，规则层应当在这里禁止起跳，见 README。</summary>
        public const int CaveLowCeilingTrigger = 115;
        public const int ShallowWaterTrigger = 116;
        public const int DeepWaterTrigger = 117;
        public const int FerrisBoardTrigger = 118;
        public const int LastTriggerId = 118;

        // ---- 道具 Id 段（现有道具 1001~1103）----
        public const int FirstDrinkId = 2000;
        public const int MaxDrinks = 12;
        public const int FirstGoodsId = 2100;
        public const int MaxGoods = 16;
        public const int GoodsVariants = 4;

        // ---- 尺寸常量（厘米）----
        const int WallT = 25, WallH = 260, RoofT = 30, DoorHalf = 80, DoorH = 200;

        /// <summary>厘米 → Fix64 米。</summary>
        static Fix64 C(int cm) => Fix64.FromRatio(cm, 100);
        static FixVec3 P(int xCm, int yCm, int zCm) => new FixVec3(C(xCm), C(yCm), C(zCm));
        static FixBox Box(int x0, int y0, int z0, int x1, int y1, int z1) => new FixBox(P(x0, y0, z0), P(x1, y1, z1));

        // ---- 对外数据 ----
        public static readonly ParkBlock[] Blocks;
        public static readonly ParkTrigger[] Triggers;
        public static readonly ParkSeat[] Seats;
        public static readonly ParkDoor[] Doors;
        public static readonly ParkSwing[] Swings;
        public static readonly WaterArea[] Waters;
        public static readonly ParkFacility[] Facilities;

        /// <summary>出生点（游乐园内，(39,0,8) 附近）。</summary>
        public static readonly FixVec3[] Spawns =
        {
            P(3900, 0, 800), P(4000, 0, 700), P(4000, 0, 900), P(3800, 0, 700),
            P(3800, 0, 900), P(4100, 0, 700), P(4100, 0, 900), P(4200, 0, 800)
        };
        /// <summary>掉进海里后，落点靠近游乐园岛时回到这里。</summary>
        public static readonly FixVec3 RespawnPoint = P(3900, 0, 800);
        /// <summary>主城的重生点（现有逻辑用 PartyLevel.Spawns）；这里只给“离哪个岛近”的分界线：X 大于它算游乐园。</summary>
        public static readonly Fix64 RespawnSplitX = C(2500);

        /// <summary>整个扩建后世界的范围（合入时 WorldHalfExtent 至少要到 80）。</summary>
        public static readonly FixBox IslandArea = Box(3400, -200, -2000, 7400, 800, 2000);
        public static readonly Fix64 RequiredWorldHalfExtent = C(8000);

        // 滑梯
        public static readonly FixVec3[] SlidePath =
        {
            P(3800, 310, -550), P(3800, 300, -600), P(3800, 225, -700), P(3800, 140, -800),
            P(3800, 70, -900), P(3800, 30, -960), P(3800, 10, -1000)
        };
        public static readonly Fix64[] SlideCumulative;
        /// <summary>滑梯出口放下玩家的位置和方向（朝南，180°）。</summary>
        public static readonly FixVec3 SlideExit = P(3800, 0, -1050);
        public const int SlideExitYawDeg = 180;

        // 水滑梯
        public static readonly FixVec3[] WaterSlidePath =
        {
            P(5825, 360, -620), P(5836, 358, -706), P(5862, 304, -790), P(5930, 260, -900), P(6060, 210, -1030),
            P(6220, 160, -1140), P(6380, 110, -1260), P(6520, 70, -1390), P(6620, 40, -1520), P(6680, 20, -1640)
        };
        public static readonly Fix64[] WaterSlideCumulative;

        // 蹦床（触发区 Id = FirstTrampolineTrigger + 序号）
        public static readonly FixBox[] Trampolines =
        {
            Box(4220, 0, -900, 4380, 50, -700),
            Box(4420, 0, -900, 4580, 50, -700)
        };

        // 喷泉（触发区 Id = FirstFountainTrigger + 序号）
        public static readonly FixBox[] Fountains =
        {
            Box(5950, -60, -1800, 6100, 250, -1650),
            Box(6000, -60, -1400, 6150, 250, -1250)
        };

        // 玻璃栈道东端电梯（FixPlatform 参数）。顶面在 -1.0 ~ 6.2 米之间来回：
        // 物理只允许“从上面落到”盒子上，而且 FixPlatform 不能停站，所以让它在底下沉进码头 1 米
        // （约 2 秒里顶面不高于地面，人可以走上去，升上来时被托起），在顶上多升 0.2 米（往西走就落到玻璃上）。
        // 顶面和地面完全齐平的电梯不跳就上不去也下不来。
        public static readonly FixVec3 ElevatorSize = P(200, 50, 200);
        public static readonly FixVec3 ElevatorFrom = P(7100, -150, -1200);
        public static readonly FixVec3 ElevatorTo = P(7100, 570, -1200);
        public const int ElevatorPeriodTicks = 420;
        public static readonly Fix64 GlassWalkY = C(600);
        /// <summary>栈道南侧栏杆的缺口（“跳水口”），正下方是深水区。</summary>
        public static readonly FixBox GlassDiveGap = Box(6500, 600, -1200, 6700, 800, -1185);

        // 过山车
        public const int CoasterPointCount = 64;
        public const int CoasterCars = 4;
        /// <summary>车厢间距（米）。</summary>
        public static readonly Fix64 CoasterCarSpacing = C(150);
        /// <summary>车头在站台停车时的弧长位置。</summary>
        public static readonly Fix64 CoasterStationS = C(225);
        /// <summary>闭合轨道折线，CoasterPointCount 个点，最后一点接回第 0 点；相邻点间距均匀。</summary>
        public static readonly FixVec3[] CoasterTrack;
        /// <summary>累计长度表，CoasterPointCount+1 项：[i] 是从第 0 点沿轨道到第 i 点的长度，最后一项是全长。</summary>
        public static readonly Fix64[] CoasterCumulative;
        public static readonly Fix64 CoasterLength;
        public static readonly int CoasterLengthMm;

        /// <summary>过山车轨道的控制点（厘米，闭合 Catmull-Rom 样条；从站台中点出发先向东，含 11.4m 大俯冲 + 7.8m 驼峰飞跃）。</summary>
        static readonly int[,] CoasterControl =
        {
            { 5100, 60, 550 }, { 5400, 60, 550 }, { 5640, 140, 570 }, { 5820, 420, 720 },
            { 5910, 820, 900 }, { 5940, 1140, 1180 }, { 5880, 480, 1550 }, { 5720, 140, 1830 },
            { 5450, 480, 1880 }, { 5200, 800, 1880 }, { 4880, 620, 1860 }, { 4580, 440, 1700 },
            { 4420, 280, 1340 }, { 4460, 160, 960 }, { 4580, 90, 680 }, { 4740, 65, 565 },
            { 4850, 60, 550 }
        };

        static PartyParkLevel()
        {
            var blocks = new List<ParkBlock>(256);
            var triggers = new List<ParkTrigger>(24);
            var seats = new List<ParkSeat>(16);
            var doors = new List<ParkDoor>(4);

            BuildGround(blocks);
            BuildBridgeAndGate(blocks);
            BuildMarket(blocks, triggers, doors);
            BuildHouse(blocks, seats, doors);
            BuildCafe(blocks, triggers, seats, doors);
            BuildRockery(blocks, triggers);
            BuildSlide(blocks, triggers);
            BuildTrampolines(triggers);
            Swings = BuildSwings(blocks, triggers);
            BuildCoasterStation(blocks, triggers);
            Waters = BuildWaterPark(blocks, triggers);
            BuildGlassWalk(blocks);
            BuildFerrisWheel(blocks, triggers);

            Blocks = blocks.ToArray();
            Triggers = triggers.ToArray();
            Seats = seats.ToArray();
            Doors = doors.ToArray();

            SlideCumulative = BuildCumulative(SlidePath, false);
            WaterSlideCumulative = BuildCumulative(WaterSlidePath, false);

            CoasterTrack = BuildCoasterTrack();
            CoasterCumulative = BuildCumulative(CoasterTrack, true);
            CoasterLength = CoasterCumulative[CoasterCumulative.Length - 1];
            CoasterLengthMm = (int)((CoasterLength.Raw * 1000) >> Fix64.FractionBits);

            Facilities = BuildFacilities();
        }

        static void Add(List<ParkBlock> list, ParkBlockKind kind, int group, int x0, int y0, int z0, int x1, int y1, int z1)
        {
            list.Add(new ParkBlock { Kind = kind, Group = group, Box = Box(x0, y0, z0, x1, y1, z1) });
        }

        static void AddTrigger(List<ParkTrigger> list, int id, int group, FixBox area)
        {
            list.Add(new ParkTrigger { Id = id, Group = group, Area = area });
        }

        // ---- 地面和水池的坑 ------------------------------------------------

        static void BuildGround(List<ParkBlock> b)
        {
            const int g = ParkGroup.Ground;
            // 岛面 x 34~74、z -20~20，东南角 x 56~74、z -20~-4 是水池，不铺地面
            Add(b, ParkBlockKind.Ground, g, 3400, -100, -400, 7400, 0, 2000);
            Add(b, ParkBlockKind.Ground, g, 3400, -100, -2000, 5600, 0, -400);
        }

        // ---- 大桥和大门 ----------------------------------------------------

        static void BuildBridgeAndGate(List<ParkBlock> b)
        {
            Add(b, ParkBlockKind.Bridge, ParkGroup.Bridge, 1600, -100, 600, 3400, 0, 1000);
            // 两侧矮栏杆，每段 2 米，高 0.4 米（能跳过去，和主城围栏一样）
            for (int i = 0; i < 9; i++)
            {
                int x = 1600 + i * 200;
                Add(b, ParkBlockKind.Rail, ParkGroup.Bridge, x, 0, 600, x + 200, 40, 620);
                Add(b, ParkBlockKind.Rail, ParkGroup.Bridge, x, 0, 980, x + 200, 40, 1000);
            }
            // 拱门：两根柱子 + 横梁，中间通道宽 4 米（和桥一样宽）、净高 3.4 米
            Add(b, ParkBlockKind.Gate, ParkGroup.Gate, 3400, 0, 500, 3600, 400, 600);
            Add(b, ParkBlockKind.Gate, ParkGroup.Gate, 3400, 0, 1000, 3600, 400, 1100);
            Add(b, ParkBlockKind.Gate, ParkGroup.Gate, 3400, 340, 600, 3600, 400, 1000);
        }

        // ---- 房子通用：四面墙 + 门洞 + 屋顶 + 地板 ---------------------------

        /// <param name="doorNorth">门在北墙（+Z 一侧）还是南墙。</param>
        /// <param name="doorX">门洞中心的 X（厘米）。</param>
        static void BuildShell(List<ParkBlock> b, List<ParkDoor> doors, int g, int x0, int z0, int x1, int z1, bool doorNorth, int doorX)
        {
            // 东西墙（不含四角）
            Add(b, ParkBlockKind.Wall, g, x0, 0, z0 + WallT, x0 + WallT, WallH, z1 - WallT);
            Add(b, ParkBlockKind.Wall, g, x1 - WallT, 0, z0 + WallT, x1, WallH, z1 - WallT);
            // 没有门的那面墙
            int solidZ0 = doorNorth ? z0 : z1 - WallT;
            Add(b, ParkBlockKind.Wall, g, x0, 0, solidZ0, x1, WallH, solidZ0 + WallT);
            // 有门的那面墙：门左、门右、门楣
            int doorZ0 = doorNorth ? z1 - WallT : z0;
            Add(b, ParkBlockKind.Wall, g, x0, 0, doorZ0, doorX - DoorHalf, WallH, doorZ0 + WallT);
            Add(b, ParkBlockKind.Wall, g, doorX + DoorHalf, 0, doorZ0, x1, WallH, doorZ0 + WallT);
            Add(b, ParkBlockKind.Wall, g, doorX - DoorHalf, DoorH, doorZ0, doorX + DoorHalf, WallH, doorZ0 + WallT);
            // 屋顶和（只给画面的）地板
            Add(b, ParkBlockKind.Roof, g, x0, WallH, z0, x1, WallH + RoofT, z1);
            Add(b, ParkBlockKind.Floor, g, x0 + WallT, -10, z0 + WallT, x1 - WallT, 0, z1 - WallT);
            doors.Add(new ParkDoor
            {
                Group = g,
                Opening = Box(doorX - DoorHalf, 0, doorZ0, doorX + DoorHalf, DoorH, doorZ0 + WallT),
                EnterYawDeg = doorNorth ? 180 : 0
            });
        }

        static void AddSeat(List<ParkSeat> seats, int g, int xCm, int yCm, int zCm, int yaw)
        {
            seats.Add(new ParkSeat { Id = seats.Count + 1, Group = g, Position = P(xCm, yCm, zCm), YawDeg = yaw });
        }

        /// <summary>一把椅子：0.4 米见方、座面高 0.45 米的碰撞块 + 座位点。</summary>
        static void AddChair(List<ParkBlock> b, List<ParkSeat> seats, int g, int xCm, int zCm, int yaw)
        {
            Add(b, ParkBlockKind.Furniture, g, xCm - 20, 0, zCm - 20, xCm + 20, 45, zCm + 20);
            AddSeat(seats, g, xCm, 45, zCm, yaw);
        }

        // ---- 小超市 x 35~42、z 12~19，门朝南 --------------------------------

        static void BuildMarket(List<ParkBlock> b, List<ParkTrigger> t, List<ParkDoor> doors)
        {
            const int g = ParkGroup.Market;
            BuildShell(b, doors, g, 3500, 1200, 4200, 1900, false, 3850);
            // 货架：北墙一排、西墙一排、中间一排
            Add(b, ParkBlockKind.Shelf, g, 3600, 0, 1815, 4100, 180, 1875);
            Add(b, ParkBlockKind.Shelf, g, 3525, 0, 1400, 3585, 180, 1750);
            Add(b, ParkBlockKind.Shelf, g, 3800, 0, 1520, 4050, 140, 1580);
            AddTrigger(t, FirstShelfTrigger + 0, g, Box(3600, 0, 1715, 4100, 200, 1815));
            AddTrigger(t, FirstShelfTrigger + 1, g, Box(3585, 0, 1400, 3685, 200, 1750));
            AddTrigger(t, FirstShelfTrigger + 2, g, Box(3760, 0, 1440, 4090, 200, 1660));
            // 收银台在门的东侧
            Add(b, ParkBlockKind.Counter, g, 4030, 0, 1290, 4130, 100, 1430);
            AddTrigger(t, CheckoutTrigger, g, Box(3930, 0, 1260, 4175, 200, 1460));
        }

        // ---- 小房子 x 36~44、z -20~-13，门朝北 ------------------------------

        static void BuildHouse(List<ParkBlock> b, List<ParkSeat> seats, List<ParkDoor> doors)
        {
            const int g = ParkGroup.House;
            BuildShell(b, doors, g, 3600, -2000, 4400, -1300, true, 4000);
            Add(b, ParkBlockKind.Furniture, g, 3660, 0, -1955, 3820, 60, -1825);   // 床（对齐 90° 旋转 opt_brbed）
            Add(b, ParkBlockKind.Furniture, g, 4100, 0, -1850, 4220, 75, -1730);   // 桌
            AddChair(b, seats, g, 4050, -1790, 90);
            AddChair(b, seats, g, 4270, -1790, 270);
        }

        // ---- 咖啡厅 x 46~54、z -20~-13，门朝北 ------------------------------

        static void BuildCafe(List<ParkBlock> b, List<ParkTrigger> t, List<ParkSeat> seats, List<ParkDoor> doors)
        {
            const int g = ParkGroup.Cafe;
            BuildShell(b, doors, g, 4600, -2000, 5400, -1300, true, 5000);
            // 柜台靠南墙（柜台后面留 0.75 米给店员）
            Add(b, ParkBlockKind.Counter, g, 4750, 0, -1900, 5250, 100, -1830);
            AddTrigger(t, CafeCounterTrigger, g, Box(4750, 0, -1830, 5250, 200, -1730));
            // 四张桌子（0.8 米见方），每桌东西各一把椅子
            int[,] tables = { { 4750, -1460 }, { 4750, -1630 }, { 5250, -1460 }, { 5250, -1630 } };
            for (int i = 0; i < 4; i++)
            {
                int x = tables[i, 0], z = tables[i, 1];
                Add(b, ParkBlockKind.Furniture, g, x - 40, 0, z - 40, x + 40, 75, z + 40);
                AddChair(b, seats, g, x - 75, z, 90);
                AddChair(b, seats, g, x + 75, z, 270);
            }
        }

        // ---- 假山 x 62~72、z 6~18 -------------------------------------------

        public const int RockLevels = 11;
        /// <summary>山洞：东西向，z 11.2~12.8（宽 1.6），高 1.8。</summary>
        public static readonly FixBox CaveArea = Box(6200, 0, 1120, 7200, 180, 1280);
        /// <summary>山顶平台（Y=5）。</summary>
        public static readonly FixBox RockTopArea = Box(6600, 500, 1000, 6800, 700, 1400);

        static void BuildRockery(List<ParkBlock> b, List<ParkTrigger> t)
        {
            const int g = ParkGroup.Rockery;
            // 一层层往里收的石板：每层四周收 0.4 米；前 10 层每层高 0.45 米，最后一层 0.5 米，顶高 5 米。
            // 前 4 层（到 1.8 米）在山洞的位置断开。
            for (int k = 1; k <= RockLevels; k++)
            {
                int inset = (k - 1) * 40;
                int y0 = (k - 1) * 45, y1 = k < RockLevels ? k * 45 : 500;
                int x0 = 6200 + inset, x1 = 7200 - inset, z0 = 600 + inset, z1 = 1800 - inset;
                if (k <= 4)
                {
                    Add(b, ParkBlockKind.Rock, g, x0, y0, z0, x1, y1, 1120);
                    Add(b, ParkBlockKind.Rock, g, x0, y0, 1280, x1, y1, z1);
                }
                else Add(b, ParkBlockKind.Rock, g, x0, y0, z0, x1, y1, z1);
            }
            AddTrigger(t, CaveLowCeilingTrigger, g, CaveArea);
        }

        // ---- 滑梯 x 36~40、z -10~-2 -----------------------------------------

        static void BuildSlide(List<ParkBlock> b, List<ParkTrigger> t)
        {
            const int g = ParkGroup.Slide;
            // 登梯：从北边（z=-2）往南上，5 级，每级高 0.5、深 0.5；第 6 级是 3 米平台
            for (int i = 1; i <= 5; i++)
                Add(b, ParkBlockKind.Stair, g, 3720, 0, -200 - i * 50, 3880, i * 50, -200 - (i - 1) * 50);
            Add(b, ParkBlockKind.Tower, g, 3680, 0, -600, 3920, 300, -450);
            Add(b, ParkBlockKind.Rail, g, 3680, 300, -600, 3695, 340, -450);
            Add(b, ParkBlockKind.Rail, g, 3905, 300, -600, 3920, 340, -450);
            // 入口触发区在平台南半边；滑道本身没有碰撞（乘坐时位置由 SlidePath 决定）
            AddTrigger(t, SlideEntryTrigger, g, Box(3720, 300, -600, 3880, 450, -530));
        }

        static void BuildTrampolines(List<ParkTrigger> t)
        {
            for (int i = 0; i < Trampolines.Length; i++)
                AddTrigger(t, FirstTrampolineTrigger + i, ParkGroup.Trampoline, Trampolines[i]);
        }

        // ---- 秋千 x 48~54、z -10~-4 -----------------------------------------

        static ParkSwing[] BuildSwings(List<ParkBlock> b, List<ParkTrigger> t)
        {
            const int g = ParkGroup.Swing;
            // 架子：两根立柱（含前后八字落地脚）+ 3 米高横梁；秋千前后（±Z）摆
            Add(b, ParkBlockKind.Frame, g, 4840, 0, -770, 4860, 150, -630);
            Add(b, ParkBlockKind.Frame, g, 5340, 0, -770, 5360, 150, -630);
            Add(b, ParkBlockKind.Frame, g, 4840, 150, -710, 4860, 310, -690);
            Add(b, ParkBlockKind.Frame, g, 5340, 150, -710, 5360, 310, -690);
            Add(b, ParkBlockKind.Frame, g, 4860, 290, -710, 5340, 310, -690);
            var swings = new ParkSwing[2];
            for (int i = 0; i < 2; i++)
            {
                int x = 5000 + i * 200;
                swings[i] = new ParkSwing
                {
                    TriggerId = FirstSwingTrigger + i,
                    Pivot = P(x, 290, -700),
                    RopeLength = C(230),
                    YawDeg = 0,
                    MountArea = Box(x - 60, 0, -760, x + 60, 150, -640)
                };
                AddTrigger(t, swings[i].TriggerId, g, swings[i].MountArea);
            }
            return swings;
        }

        // ---- 过山车站台（轨道见 CoasterTrack）-------------------------------

        static void BuildCoasterStation(List<ParkBlock> b, List<ParkTrigger> t)
        {
            const int g = ParkGroup.Coaster;
            // 站台在轨道南侧，高 0.3 米（物理没有“迈台阶”，上去要跳一下）
            Add(b, ParkBlockKind.Deck, g, 4800, 0, 370, 5400, 30, 490);
            // 上车区 = 站台 + 站台南边 0.6 米的地面，站在台下也能上车
            AddTrigger(t, CoasterBoardTrigger, g, Box(4800, 0, 310, 5400, 230, 490));
        }

        // ---- 水上乐园 x 56~74、z -20~-4 -------------------------------------

        static WaterArea[] BuildWaterPark(List<ParkBlock> b, List<ParkTrigger> t)
        {
            const int g = ParkGroup.WaterPark;
            // 池壁：一圈 1 米宽、顶面和地面齐平的池沿；北壁在水滑梯塔台 (5700..5950) 处断开避免共面闪烁
            Add(b, ParkBlockKind.PoolWall, g, 5600, -200, -500, 5700, 0, -400);
            Add(b, ParkBlockKind.PoolWall, g, 5950, -200, -500, 7400, 0, -400);
            Add(b, ParkBlockKind.PoolWall, g, 5600, -200, -2000, 7400, 0, -1900);
            Add(b, ParkBlockKind.PoolWall, g, 5600, -200, -1900, 5700, 0, -500);
            Add(b, ParkBlockKind.PoolWall, g, 7300, -200, -1900, 7400, 0, -500);
            // 池底：浅水区 Y=-0.6，深水区 Y=-1.5
            Add(b, ParkBlockKind.PoolFloor, g, 5700, -200, -1900, 6400, -60, -500);
            Add(b, ParkBlockKind.PoolFloor, g, 6400, -200, -1900, 7300, -150, -500);
            // 浅水区西侧的下水台阶（-0.3）
            Add(b, ParkBlockKind.Stair, g, 5700, -60, -1500, 5800, -30, -1300);
            // 水滑梯塔台（3.5 米）：压在水池西北角，北边 6 级台阶（每级 0.5×0.5）
            for (int i = 1; i <= 6; i++)
                Add(b, ParkBlockKind.Stair, g, 5750, 0, -100 - i * 50, 5900, i * 50, -100 - (i - 1) * 50);
            Add(b, ParkBlockKind.Tower, g, 5700, -60, -700, 5950, 350, -400);
            AddTrigger(t, WaterSlideEntryTrigger, g, Box(5750, 350, -700, 5900, 500, -600));
            for (int i = 0; i < Fountains.Length; i++)
                AddTrigger(t, FirstFountainTrigger + i, g, Fountains[i]);

            var waters = new[]
            {
                new WaterArea { Box = Box(5700, -60, -1900, 6400, 0, -500), SurfaceY = Fix64.Zero, Deep = false },
                new WaterArea { Box = Box(6400, -150, -1900, 7300, 0, -500), SurfaceY = Fix64.Zero, Deep = true }
            };
            AddTrigger(t, ShallowWaterTrigger, g, waters[0].Box);
            AddTrigger(t, DeepWaterTrigger, g, waters[1].Box);
            return waters;
        }

        // ---- 玻璃栈道 x 56~71、z -12~-10、Y=6 -------------------------------

        static void BuildGlassWalk(List<ParkBlock> b)
        {
            const int g = ParkGroup.GlassWalk;
            // 西端：11 级台阶（每级高 0.5、深 0.75）从北往南上到塔台顶（6 米）
            for (int i = 1; i <= 11; i++)
                Add(b, ParkBlockKind.Stair, g, 5400, 0, -175 - i * 75, 5600, i * 50, -175 - (i - 1) * 75);
            Add(b, ParkBlockKind.Tower, g, 5400, 0, -1200, 5600, 600, -1000);
            // 玻璃步道，每段 3 米；两侧矮栏杆（高 0.4），南侧 x 65~67 留缺口
            for (int i = 0; i < 5; i++)
            {
                int x = 5600 + i * 300;
                Add(b, ParkBlockKind.Glass, g, x, 580, -1200, x + 300, 600, -1000);
                Add(b, ParkBlockKind.Rail, g, x, 600, -1015, x + 300, 640, -1000);
            }
            Add(b, ParkBlockKind.Rail, g, 5600, 600, -1200, 5900, 640, -1185);
            Add(b, ParkBlockKind.Rail, g, 5900, 600, -1200, 6200, 640, -1185);
            Add(b, ParkBlockKind.Rail, g, 6200, 600, -1200, 6500, 640, -1185);
            Add(b, ParkBlockKind.Rail, g, 6700, 600, -1200, 7100, 640, -1185);
            // 东端：水池里的小码头（和东池沿相连）+ 电梯
            Add(b, ParkBlockKind.Deck, g, 7100, -150, -1300, 7300, 0, -800);
        }

        // ---- 海滨摩天轮栈桥 x 45~61、z 20~30（无缝接东游乐园北岸 z=20）----

        static void BuildFerrisWheel(List<ParkBlock> b, List<ParkTrigger> t)
        {
            const int g = ParkGroup.FerrisWheel;
            // 栈桥平台顶面 Y=0 与游乐园草地齐平，玩家无需跳跃即可直接走上栈桥登乘
            Add(b, ParkBlockKind.Bridge, g, 4500, -100, 2000, 6100, 0, 3000);
            // 西/东/北三侧护栏（高 0.45m），合并为 3 根连续碰撞条以减轻物理遍历，南侧 z=20 敞开连接游乐园草地
            Add(b, ParkBlockKind.Rail, g, 4500, 0, 2980, 6100, 45, 3000);
            Add(b, ParkBlockKind.Rail, g, 4500, 0, 2000, 4520, 45, 3000);
            Add(b, ParkBlockKind.Rail, g, 6080, 0, 2000, 6100, 45, 3000);
            // 登乘触发区：覆盖南侧栈桥登乘区与最底端座舱下方
            AddTrigger(t, FerrisBoardTrigger, g, Box(4950, 0, 2180, 5650, 260, 2680));
        }

        public static FixPlatform[] CreatePlatforms()
        {
            return new[]
            {
                new FixPlatform { Size = ElevatorSize, From = ElevatorFrom, To = ElevatorTo, PeriodTicks = ElevatorPeriodTicks }
            };
        }

        // ---- 折线和弧长 ----------------------------------------------------

        /// <summary>累计长度表：[i] 是从第 0 点到第 i 点的折线长度；closed 时多一项（回到第 0 点的全长）。</summary>
        public static Fix64[] BuildCumulative(FixVec3[] points, bool closed)
        {
            int n = points.Length;
            var cumulative = new Fix64[closed ? n + 1 : n];
            Fix64 sum = Fix64.Zero;
            cumulative[0] = sum;
            for (int i = 1; i < cumulative.Length; i++)
            {
                sum += (points[i % n] - points[i - 1]).Magnitude;
                cumulative[i] = sum;
            }
            return cumulative;
        }

        /// <summary>
        /// 按弧长在折线上取位置和单位切线。闭合折线的 s 会按全长取模（可以为负）；不闭合的会夹在两端。
        /// </summary>
        public static void SamplePolyline(FixVec3[] points, Fix64[] cumulative, bool closed, Fix64 s, out FixVec3 position, out FixVec3 tangent)
        {
            int n = points.Length;
            Fix64 total = cumulative[cumulative.Length - 1];
            long raw = s.Raw;
            if (closed)
            {
                raw %= total.Raw;
                if (raw < 0) raw += total.Raw;
            }
            else
            {
                if (raw < 0) raw = 0;
                if (raw > total.Raw) raw = total.Raw;
            }
            // 二分找到所在的那一段：cumulative[lo] <= raw < cumulative[lo+1]
            int lo = 0, hi = cumulative.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (cumulative[mid].Raw <= raw) lo = mid; else hi = mid - 1;
            }
            FixVec3 a = points[lo], c = points[(lo + 1) % n];
            Fix64 segment = cumulative[lo + 1] - cumulative[lo];
            FixVec3 delta = c - a;
            if (segment.Raw <= 0)
            {
                position = a;
                tangent = delta.Normalized;
                return;
            }
            Fix64 f = Fix64.FromRaw(raw - cumulative[lo].Raw) / segment;
            position = a + delta * f;
            tangent = delta.Normalized;
        }

        public static void CoasterSample(Fix64 s, out FixVec3 position, out FixVec3 tangent)
            => SamplePolyline(CoasterTrack, CoasterCumulative, true, s, out position, out tangent);

        /// <summary>整数接口：弧长用毫米。</summary>
        public static void CoasterSampleMm(int mm, out FixVec3 position, out FixVec3 tangent)
            => CoasterSample(Fix64.FromRatio(mm, 1000), out position, out tangent);

        public static FixVec3 CoasterPosition(Fix64 s)
        {
            CoasterSample(s, out FixVec3 p, out _);
            return p;
        }

        public static FixVec3 CoasterTangent(Fix64 s)
        {
            CoasterSample(s, out _, out FixVec3 t);
            return t;
        }

        /// <summary>第 car 节车厢（0 是车头）在车头弧长为 headS 时的弧长位置。</summary>
        public static Fix64 CoasterCarS(Fix64 headS, int car) => headS - CoasterCarSpacing * car;

        static FixVec3 Times(FixVec3 v, int k) => new FixVec3(v.X * k, v.Y * k, v.Z * k);

        /// <summary>把控制点样条加密成细折线，再按弧长等分重采样成 CoasterPointCount 个点。全程定点数。</summary>
        static FixVec3[] BuildCoasterTrack()
        {
            const int Sub = 32;
            int n = CoasterControl.GetLength(0);
            var control = new FixVec3[n];
            for (int i = 0; i < n; i++) control[i] = P(CoasterControl[i, 0], CoasterControl[i, 1], CoasterControl[i, 2]);

            var dense = new FixVec3[n * Sub];
            for (int i = 0; i < n; i++)
            {
                FixVec3 p0 = control[(i + n - 1) % n], p1 = control[i], p2 = control[(i + 1) % n], p3 = control[(i + 2) % n];
                for (int j = 0; j < Sub; j++)
                {
                    Fix64 t = Fix64.FromRatio(j, Sub);
                    Fix64 t2 = t * t, t3 = t2 * t;
                    FixVec3 q = Times(p1, 2) + (p2 - p0) * t + (Times(p0, 2) - Times(p1, 5) + Times(p2, 4) - p3) * t2
                                + (Times(p1, 3) - p0 - Times(p2, 3) + p3) * t3;
                    dense[i * Sub + j] = q * Fix64.Half;
                }
            }

            FixVec3[] track = Resample(dense, CoasterPointCount);
            // 再等分两遍：重采样后的折线比细折线略短，多做两遍让相邻点的弦长更均匀
            track = Resample(Densify(track, 8), CoasterPointCount);
            track = Resample(Densify(track, 8), CoasterPointCount);
            return track;
        }

        /// <summary>闭合折线每段线性插入 k-1 个点（重采样时起点保持不变）。</summary>
        static FixVec3[] Densify(FixVec3[] points, int k)
        {
            int n = points.Length;
            var result = new FixVec3[n * k];
            for (int i = 0; i < n; i++)
            {
                FixVec3 a = points[i], d = points[(i + 1) % n] - a;
                for (int j = 0; j < k; j++) result[i * k + j] = a + d * Fix64.FromRatio(j, k);
            }
            return result;
        }

        /// <summary>闭合折线按弧长等分成 count 个点（第 0 个点不变）。</summary>
        static FixVec3[] Resample(FixVec3[] closedPoints, int count)
        {
            Fix64[] cumulative = BuildCumulative(closedPoints, true);
            Fix64 total = cumulative[cumulative.Length - 1];
            var result = new FixVec3[count];
            for (int i = 0; i < count; i++)
            {
                Fix64 s = Fix64.FromRaw(total.Raw * i / count);
                SamplePolyline(closedPoints, cumulative, true, s, out result[i], out _);
            }
            return result;
        }

        // ---- 水域查询 ------------------------------------------------------

        /// <summary>这个位置在不在水里：返回 Waters 的序号，不在返回 -1。只看水域盒（含池底那一面）。</summary>
        public static int WaterIndexAt(FixVec3 position)
        {
            for (int i = 0; i < Waters.Length; i++)
            {
                FixBox w = Waters[i].Box;
                if (position.X >= w.Min.X && position.X < w.Max.X && position.Z >= w.Min.Z && position.Z < w.Max.Z &&
                    position.Y >= w.Min.Y && position.Y < w.Max.Y) return i;
            }
            return -1;
        }

        /// <summary>掉进海里（低于 KillY）时该回哪个岛：true = 游乐园岛（RespawnPoint），false = 主城。</summary>
        public static bool RespawnInPark(FixVec3 position) => position.X > RespawnSplitX;

        // ---- 小地图 --------------------------------------------------------

        static readonly string[] FacilityNames =
        {
            "游乐园岛", "大桥", "游乐园大门", "小超市", "小房子", "咖啡厅", "假山",
            "滑梯", "蹦床", "秋千", "过山车", "水上乐园", "玻璃栈道", "摩天轮"
        };

        static void Grow(ref FixBox bounds, ref bool any, FixVec3 min, FixVec3 max)
        {
            if (!any)
            {
                bounds = new FixBox(min, max);
                any = true;
                return;
            }
            bounds.Min = new FixVec3(Fix64.Min(bounds.Min.X, min.X), Fix64.Min(bounds.Min.Y, min.Y), Fix64.Min(bounds.Min.Z, min.Z));
            bounds.Max = new FixVec3(Fix64.Max(bounds.Max.X, max.X), Fix64.Max(bounds.Max.Y, max.Y), Fix64.Max(bounds.Max.Z, max.Z));
        }

        /// <summary>每个设施的外接矩形 = 它的碰撞块、触发区、路径点的并集（自动算，不手写）。</summary>
        static ParkFacility[] BuildFacilities()
        {
            var result = new ParkFacility[ParkGroup.Count];
            for (int g = 0; g < ParkGroup.Count; g++)
            {
                FixBox bounds = default;
                bool any = false;
                int count = 0;
                for (int i = 0; i < Blocks.Length; i++)
                {
                    if (Blocks[i].Group != g) continue;
                    count++;
                    Grow(ref bounds, ref any, Blocks[i].Box.Min, Blocks[i].Box.Max);
                }
                for (int i = 0; i < Triggers.Length; i++)
                    if (Triggers[i].Group == g) Grow(ref bounds, ref any, Triggers[i].Area.Min, Triggers[i].Area.Max);
                FixVec3[] path = g == ParkGroup.Slide ? SlidePath : g == ParkGroup.WaterPark ? WaterSlidePath : g == ParkGroup.Coaster ? CoasterTrack : null;
                if (path != null)
                    for (int i = 0; i < path.Length; i++) Grow(ref bounds, ref any, path[i], path[i]);
                if (g == ParkGroup.GlassWalk) Grow(ref bounds, ref any, ElevatorFrom, ElevatorTo + ElevatorSize);
                if (g == ParkGroup.FerrisWheel) Grow(ref bounds, ref any, P(4580, 0, 2400), P(6020, 1720, 2700));
                if (g == ParkGroup.Ground) Grow(ref bounds, ref any, P(3400, -100, -2000), P(7400, 0, 2000));
                result[g] = new ParkFacility
                {
                    Group = g,
                    Name = FacilityNames[g],
                    Bounds = bounds,
                    Center = new FixVec3((bounds.Min.X + bounds.Max.X) / 2, Fix64.Zero, (bounds.Min.Z + bounds.Max.Z) / 2),
                    BlockCount = count
                };
            }
            return result;
        }

        // ---- 加进物理世界 --------------------------------------------------

        /// <summary>这种块要不要加进物理世界（Floor 只给画面用）。</summary>
        public static bool IsSolid(ParkBlockKind kind) => kind != ParkBlockKind.Floor;

        /// <summary>
        /// 把游乐园的碰撞块、电梯、触发区加进一个现有世界（各端必须在同一个时机调用，顺序固定）。
        /// 返回第一个碰撞块在 world.Boxes 里的序号。
        /// </summary>
        public static int AddTo(FixPhysicsWorld world)
        {
            int first = world.Boxes.Count;
            for (int i = 0; i < Blocks.Length; i++)
                if (IsSolid(Blocks[i].Kind)) world.AddBox(Blocks[i].Box);
            FixPlatform[] platforms = CreatePlatforms();
            for (int i = 0; i < platforms.Length; i++) world.AddPlatform(platforms[i]);
            for (int i = 0; i < Triggers.Length; i++) world.AddTrigger(Triggers[i].Id, Triggers[i].Area);
            return first;
        }
    }
}
