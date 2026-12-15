namespace LobbySync.Demo.PartyIsland
{
    /// <summary>天气时间表里的一段（对应 TbWeather 一行，kind 是 WeatherKind 枚举的整数值）。</summary>
    public struct PartyWeatherSegment
    {
        public int Order;
        public int Kind;
        public int DurationFrames;
        public int TransitionFrames;
    }

    /// <summary>
    /// 派对小岛的数值配置（纯数据，全是 int；单位看后缀：_mm 毫米、_mmps 毫米/秒、_mmps2 毫米/秒²、
    /// _frames 帧（30 帧 = 1 秒）、_permil 千分比）。字段和 Configs/GameConfig 里的 party 表一一对应，
    /// Default 必须和 Datas/party/*.json 的值一致——有测试逐字段对比 bytes 防漂移。
    /// 客户端由 GameLogic 从 GameConfig 读，服务端/TestRunner 由 PartyConfigLoader 读同一份 bytes；
    /// 加入房间时校验 ComputeHash()，不一致拒绝。
    /// </summary>
    public sealed class PartyConfig
    {
        // ---- TbTuning ----
        public int WalkSpeedMmps = 2600;
        public int RunSpeedMmps = 4200;
        public int CarrySpeedMmps = 2000;
        public int GravityMmps2 = 18000;
        public int JumpSpeedMmps = 7250;
        public int SpringSpeedMmps = 12000;
        public int DashSpeedMmps = 9500;
        public int DashFrames = 11;
        public int DashCooldownFrames = 42;
        public int KnockForwardMmps = 6200;
        public int KnockUpMmps = 5000;
        public int StunFrames = 36;
        public int ThrownStunFrames = 32;
        public int GetupFrames = 12;
        public int CoyoteFrames = 6;
        public int JumpBufferFrames = 6;
        public int BotPauseScalePermil = 1500;
        public int ConveyorSpeedMmps = 1500;

        // ---- TbMiniGame ----
        public int CountdownFrames = 150;
        public int PlayFrames = 1800;
        public int ResultFrames = 120;
        public int IdleCooldownFrames = 150;
        public int MinPlayers = 2;
        public int MaxCoins = 6;
        public int CoinSpawnIntervalFrames = 30;
        /// <summary>打完一局弹不弹结算面板：0 = 不弹（默认），非 0 = 弹。</summary>
        public int ShowResults = 0;

        // ---- TbFacility（游乐园设施；表里一行一个数值，id 就是下面字段名的小写下划线形式）----
        public int SlideMaxSpeedMmps = 9000;
        public int WaterSlideMaxSpeedMmps = 9000;
        /// <summary>秋千最大摆角（度）。</summary>
        public int SwingMaxAngleDeg = 60;
        /// <summary>推秋千一下得到的角速度（毫弧度/秒）。</summary>
        public int SwingPushImpulseMradps = 500;
        /// <summary>过山车一圈的目标帧数。设计稿是 40 秒，实际轨道只有 47.7 米（平均 1.2 米/秒，太慢），改成 28 秒。</summary>
        public int CoasterLapFrames = 840;
        public int CoasterDwellFrames = 180;
        public int TrampolineMaxHeightMm = 6000;
        public int TrampolineRestitutionPermil = 1050;
        public int FountainLiftMmps = 5000;
        public int SwimSpeedMmps = 1800;
        public int ShallowSpeedPermil = 700;
        public int SwimJumpSpeedMmps = 6500;
        public int SeatMinSitFrames = 10;
        public int MaxDrinks = 12;
        public int MaxGoods = 16;
        public int CarryLifetimeFrames = 1800;

        // ---- TbWeather（kind 用 WeatherKind 的整数值；默认时间表约 8 分钟一圈）----
        public PartyWeatherSegment[] WeatherSchedule =
        {
            new PartyWeatherSegment { Order = 0, Kind = 0, DurationFrames = 5400, TransitionFrames = 300 },
            new PartyWeatherSegment { Order = 1, Kind = 1, DurationFrames = 2700, TransitionFrames = 300 },
            new PartyWeatherSegment { Order = 2, Kind = 2, DurationFrames = 1800, TransitionFrames = 300 },
            new PartyWeatherSegment { Order = 3, Kind = 3, DurationFrames = 600,  TransitionFrames = 150 },
            new PartyWeatherSegment { Order = 4, Kind = 4, DurationFrames = 900,  TransitionFrames = 300 },
            new PartyWeatherSegment { Order = 5, Kind = 1, DurationFrames = 1200, TransitionFrames = 300 },
            new PartyWeatherSegment { Order = 6, Kind = 0, DurationFrames = 1200, TransitionFrames = 0 },
        };

        public static PartyConfig Default => new PartyConfig();

        /// <summary>按固定字段顺序算 64 位 FNV-1a 哈希；任何字段变化都会改哈希。</summary>
        public ulong ComputeHash()
        {
            ulong h = 14695981039346656037UL;
            h = Mix(h, WalkSpeedMmps); h = Mix(h, RunSpeedMmps); h = Mix(h, CarrySpeedMmps);
            h = Mix(h, GravityMmps2); h = Mix(h, JumpSpeedMmps); h = Mix(h, SpringSpeedMmps);
            h = Mix(h, DashSpeedMmps); h = Mix(h, DashFrames); h = Mix(h, DashCooldownFrames);
            h = Mix(h, KnockForwardMmps); h = Mix(h, KnockUpMmps);
            h = Mix(h, StunFrames); h = Mix(h, ThrownStunFrames); h = Mix(h, GetupFrames);
            h = Mix(h, CoyoteFrames); h = Mix(h, JumpBufferFrames);
            h = Mix(h, BotPauseScalePermil); h = Mix(h, ConveyorSpeedMmps);
            h = Mix(h, CountdownFrames); h = Mix(h, PlayFrames); h = Mix(h, ResultFrames);
            h = Mix(h, IdleCooldownFrames); h = Mix(h, MinPlayers); h = Mix(h, MaxCoins);
            h = Mix(h, CoinSpawnIntervalFrames); h = Mix(h, ShowResults);
            h = Mix(h, SlideMaxSpeedMmps); h = Mix(h, WaterSlideMaxSpeedMmps);
            h = Mix(h, SwingMaxAngleDeg); h = Mix(h, SwingPushImpulseMradps);
            h = Mix(h, CoasterLapFrames); h = Mix(h, CoasterDwellFrames);
            h = Mix(h, TrampolineMaxHeightMm); h = Mix(h, TrampolineRestitutionPermil);
            h = Mix(h, FountainLiftMmps);
            h = Mix(h, SwimSpeedMmps); h = Mix(h, ShallowSpeedPermil); h = Mix(h, SwimJumpSpeedMmps);
            h = Mix(h, SeatMinSitFrames);
            h = Mix(h, MaxDrinks); h = Mix(h, MaxGoods); h = Mix(h, CarryLifetimeFrames);
            if (WeatherSchedule != null)
            {
                h = Mix(h, WeatherSchedule.Length);
                foreach (PartyWeatherSegment s in WeatherSchedule)
                {
                    h = Mix(h, s.Order); h = Mix(h, s.Kind);
                    h = Mix(h, s.DurationFrames); h = Mix(h, s.TransitionFrames);
                }
            }
            return h;
        }

        static ulong Mix(ulong h, int v) => (h ^ (uint)v) * 1099511628211UL;
    }
}
