using System;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 把 Luban 生成的 GameConfig.Tables（party 表）翻译成 PartyLogic 的纯数据 PartyConfig。
    /// 客户端传 ConfigSystem.Instance.Tables；服务端和 TestRunner 用 server 目标生成的同一份代码
    /// 加 Server/GameConfig 下的 bytes 构造 Tables 传进来。本文件不引用 UnityEngine，
    /// 由 csproj 链进服务端和测试工程共用。
    /// </summary>
    public static class PartyConfigLoader
    {
        public static PartyConfig FromTables(GameConfig.Tables tables)
        {
            GameConfig.party.TbTuning t = tables.TbTuning;
            GameConfig.party.TbMiniGame m = tables.TbMiniGame;
            var config = new PartyConfig
            {
                WalkSpeedMmps = t.WalkSpeedMmps,
                RunSpeedMmps = t.RunSpeedMmps,
                CarrySpeedMmps = t.CarrySpeedMmps,
                GravityMmps2 = t.GravityMmps2,
                JumpSpeedMmps = t.JumpSpeedMmps,
                SpringSpeedMmps = t.SpringSpeedMmps,
                DashSpeedMmps = t.DashSpeedMmps,
                DashFrames = t.DashFrames,
                DashCooldownFrames = t.DashCooldownFrames,
                KnockForwardMmps = t.KnockForwardMmps,
                KnockUpMmps = t.KnockUpMmps,
                StunFrames = t.StunFrames,
                ThrownStunFrames = t.ThrownStunFrames,
                GetupFrames = t.GetupFrames,
                CoyoteFrames = t.CoyoteFrames,
                JumpBufferFrames = t.JumpBufferFrames,
                BotPauseScalePermil = t.BotPauseScalePermil,
                ConveyorSpeedMmps = t.ConveyorSpeedMmps,
                CountdownFrames = m.CountdownFrames,
                PlayFrames = m.PlayFrames,
                ResultFrames = m.ResultFrames,
                IdleCooldownFrames = m.IdleCooldownFrames,
                MinPlayers = m.MinPlayers,
                MaxCoins = m.MaxCoins,
                CoinSpawnIntervalFrames = m.CoinSpawnIntervalFrames,
                ShowResults = m.ShowResults ? 1 : 0,   // 表里是 bool，配置类里统一用 int
            };

            // 游乐园设施：TbFacility 一行一个数值（id → value）
            GameConfig.party.TbFacility f = tables.TbFacility;
            config.SlideMaxSpeedMmps = f.Get("slide_max_speed_mmps").Value;
            config.WaterSlideMaxSpeedMmps = f.Get("water_slide_max_speed_mmps").Value;
            config.SwingMaxAngleDeg = f.Get("swing_max_angle_deg").Value;
            config.SwingPushImpulseMradps = f.Get("swing_push_impulse_mradps").Value;
            config.CoasterLapFrames = f.Get("coaster_lap_frames").Value;
            config.CoasterDwellFrames = f.Get("coaster_dwell_frames").Value;
            config.TrampolineMaxHeightMm = f.Get("trampoline_max_height_mm").Value;
            config.TrampolineRestitutionPermil = f.Get("trampoline_restitution_permil").Value;
            config.FountainLiftMmps = f.Get("fountain_lift_mmps").Value;
            config.SwimSpeedMmps = f.Get("swim_speed_mmps").Value;
            config.ShallowSpeedPermil = f.Get("shallow_speed_permil").Value;
            config.SwimJumpSpeedMmps = f.Get("swim_jump_speed_mmps").Value;
            config.SeatMinSitFrames = f.Get("seat_min_sit_frames").Value;
            config.MaxDrinks = f.Get("max_drinks").Value;
            config.MaxGoods = f.Get("max_goods").Value;
            config.CarryLifetimeFrames = f.Get("carry_lifetime_frames").Value;

            GameConfig.party.TbWeather w = tables.TbWeather;
            var schedule = new PartyWeatherSegment[w.DataList.Count];
            for (int i = 0; i < w.DataList.Count; i++)
            {
                GameConfig.party.Weather row = w.DataList[i];
                schedule[i] = new PartyWeatherSegment
                {
                    Order = row.Order,
                    Kind = (int)row.Kind,
                    DurationFrames = row.DurationFrames,
                    TransitionFrames = row.TransitionFrames,
                };
            }
            Array.Sort(schedule, (a, b) => a.Order.CompareTo(b.Order));
            config.WeatherSchedule = schedule;
            return config;
        }

        /// <summary>用 server 目标生成的代码从 bytes 目录构造 Tables（dotnet 服务端/TestRunner 用）。</summary>
        public static PartyConfig FromBytesDirectory(string dir)
        {
            var tables = new GameConfig.Tables(name =>
                new Luban.ByteBuf(System.IO.File.ReadAllBytes(System.IO.Path.Combine(dir, name + ".bytes"))));
            return FromTables(tables);
        }
    }
}
