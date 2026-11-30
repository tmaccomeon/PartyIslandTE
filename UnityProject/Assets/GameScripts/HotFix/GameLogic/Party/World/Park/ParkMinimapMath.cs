namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 小地图的坐标换算（纯 C#，不引用 UnityEngine）。常量必须和 gen_minimap.py 里的一致——
    /// 脚本会把它用的数写进 minimap_constants.json，控制台检查会逐项对比。
    /// 底图 minimap_base.png：1024×512，上北（+Z）右东（+X），覆盖世界 x -22~78、z -25~25。
    /// </summary>
    public static class ParkMinimapMath
    {
        public const float WorldMinX = -22f, WorldMaxX = 78f, WorldMinZ = -25f, WorldMaxZ = 25f;
        public const int ImageWidth = 1024, ImageHeight = 512;
        /// <summary>每米多少像素（横竖一样）。</summary>
        public const float PixelsPerMeter = 10.24f;

        public const float WorldWidth = WorldMaxX - WorldMinX, WorldDepth = WorldMaxZ - WorldMinZ;

        /// <summary>世界坐标 → 底图像素（原点在左上角，x 向右，y 向下）。</summary>
        public static void WorldToPixel(float worldX, float worldZ, out float pixelX, out float pixelY)
        {
            pixelX = (worldX - WorldMinX) * PixelsPerMeter;
            pixelY = (WorldMaxZ - worldZ) * PixelsPerMeter;
        }

        public static void PixelToWorld(float pixelX, float pixelY, out float worldX, out float worldZ)
        {
            worldX = pixelX / PixelsPerMeter + WorldMinX;
            worldZ = WorldMaxZ - pixelY / PixelsPerMeter;
        }

        /// <summary>世界坐标 → 0~1（u 向右，v 向上，和 UGUI 的锚点方向一样）。</summary>
        public static void WorldToNormalized(float worldX, float worldZ, out float u, out float v)
        {
            u = (worldX - WorldMinX) / WorldWidth;
            v = (worldZ - WorldMinZ) / WorldDepth;
        }

        /// <summary>
        /// 世界坐标 → 地图矩形里的位置（以矩形中心为原点，单位是界面像素）。mapWidth 是地图矩形在界面上的宽，
        /// 高固定是宽的一半。
        /// </summary>
        public static void WorldToMap(float worldX, float worldZ, float mapWidth, out float x, out float y)
        {
            WorldToNormalized(worldX, worldZ, out float u, out float v);
            x = (u - 0.5f) * mapWidth;
            y = (v - 0.5f) * mapWidth * (WorldDepth / WorldWidth);
        }

        /// <summary>
        /// 角落小地图：地图矩形要挪到哪儿，才能让 (worldX, worldZ) 正好在窗口中心。
        /// 地图比窗口大的方向上会夹住，不把地图外面露出来；比窗口小的方向上居中。
        /// </summary>
        public static void MiniMapOffset(float worldX, float worldZ, float mapWidth, float windowWidth, float windowHeight, out float offsetX, out float offsetY)
        {
            WorldToMap(worldX, worldZ, mapWidth, out float x, out float y);
            float mapHeight = mapWidth * (WorldDepth / WorldWidth);
            offsetX = ClampScroll(-x, mapWidth, windowWidth);
            offsetY = ClampScroll(-y, mapHeight, windowHeight);
        }

        static float ClampScroll(float offset, float mapSize, float windowSize)
        {
            float limit = (mapSize - windowSize) * 0.5f;
            if (limit <= 0f) return 0f;
            return offset < -limit ? -limit : (offset > limit ? limit : offset);
        }

        /// <summary>
        /// 朝向箭头在界面上的旋转角（度，UGUI 的 Z 轴旋转，逆时针为正）。yawDegrees 是世界朝向：0 = +Z（图上朝上），90 = +X（图上朝右）。
        /// 箭头图片默认尖头朝上。
        /// </summary>
        public static float ArrowRotation(float yawDegrees) => -yawDegrees;

        /// <summary>主城（PartyLevel）在地图上要标名字的地方：名字、世界 x、世界 z。坐标取自 PartyLevel.cs 第 60~66 行的块。</summary>
        public static readonly string[] MainNames = { "出生广场", "小游戏场", "高台", "游乐区", "对岸小岛" };
        public static readonly float[,] MainSpots = { { 0f, 0f }, { 9f, -7f }, { -12.5f, -8f }, { -1f, 8.5f }, { 27f, 0f } };
    }
}
