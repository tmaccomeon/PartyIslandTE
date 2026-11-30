namespace LobbySync.Demo.PartyIsland
{
    /// <summary>天气种类。整数值和配置表 party.WeatherKind（SUNNY=0 … RAINBOW=4）一一对应。</summary>
    public enum WeatherKind
    {
        Sunny = 0,
        Cloudy = 1,
        LightRain = 2,
        Thunderstorm = 3,
        Rainbow = 4,
    }

    /// <summary>某一帧的天气：当前种类、正在过渡到的种类、过渡进度（千分比，0 表示完全是 Current）。</summary>
    public struct WeatherSample
    {
        public WeatherKind Current;
        public WeatherKind Next;
        /// <summary>0~1000。不过渡时为 0；锁定时恒为 0 且 Next == Current。</summary>
        public int BlendPermil;

        /// <summary>过渡进度的定点数形式（0~1），给规则层以后要用天气影响玩法时用。</summary>
        public Fix64 Blend => Fix64.FromInt(BlendPermil) / 1000;

        /// <summary>占主导的天气：过渡不到一半算 Current，过半算 Next。</summary>
        public WeatherKind Dominant => BlendPermil >= 500 ? Next : Current;
    }

    /// <summary>某一帧的雷电：是否打雷、强度、远近。</summary>
    public struct ThunderStrike
    {
        public bool Strike;
        /// <summary>强度，千分比，打雷时在 400~1000 之间；不打雷时为 0。</summary>
        public int IntensityPermil;
        /// <summary>远近，千分比，0 最近、1000 最远；画面层据此把雷声延迟 0.5~2 秒。不打雷时为 0。</summary>
        public int DistancePermil;
    }

    /// <summary>
    /// 时间表用 PartyConfig.WeatherSchedule（PartyWeatherSegment[]，来自 Luban 的 TbWeather；默认 7 段共 13800 帧）：
    /// 每段占 DurationFrames 帧，其中最后 TransitionFrames 帧是向下一段的过渡（过渡比时长长时按时长算）；
    /// 段的先后按数组下标，不看 Order 字段（PartyConfigLoader 已按 Order 排好）。
    /// 锁定值 lockKind 由调用方传入（合并后来自 sim.WeatherLock；-1 表示不锁定）。
    /// 天气规则：全部是帧号的纯函数，没有任何存储状态，只用整数运算，不引用 UnityEngine，不用时间和随机数。
    /// 中途加入、快照恢复、回放时各端自然算出同样的结果。
    /// </summary>
    public static class PartyWeather
    {
        public const int FramesPerSecond = 30;
        public const int KindCount = 5;

        /// <summary>雷电时间槽长度（帧）：每个槽里恰好打一次雷，平均间隔就是它（11.5 秒）。</summary>
        public const int ThunderSlotFrames = 345;
        /// <summary>雷在槽内的偏移范围（帧）：相邻两次雷的间隔落在 (345-105, 345+105) = 8~15 秒之内。</summary>
        public const int ThunderJitterFrames = 105;

        /// <summary>时间表一圈的总帧数（负的持续时间按 0 算）。空表返回 0。</summary>
        public static long CycleFrames(PartyWeatherSegment[] schedule)
        {
            if (schedule == null) return 0;
            long total = 0;
            for (int i = 0; i < schedule.Length; i++)
                if (schedule[i].DurationFrames > 0) total += schedule[i].DurationFrames;
            return total;
        }

        /// <summary>
        /// 第 frame 帧的天气。
        /// lockKind &gt;= 0 时锁定为该种类（超出枚举范围的按最后一种算），不看时间表。
        /// 时间表为空或总长为 0 时恒为晴天。负帧号按循环向前推（第 -1 帧就是一圈的最后一帧）。
        /// </summary>
        public static WeatherSample WeatherAt(int frame, PartyWeatherSegment[] schedule, int lockKind)
        {
            WeatherSample sample;
            if (lockKind >= 0)
            {
                WeatherKind locked = ClampKind(lockKind);
                sample.Current = locked;
                sample.Next = locked;
                sample.BlendPermil = 0;
                return sample;
            }

            long total = CycleFrames(schedule);
            if (total <= 0)
            {
                sample.Current = WeatherKind.Sunny;
                sample.Next = WeatherKind.Sunny;
                sample.BlendPermil = 0;
                return sample;
            }

            long t = FloorMod(frame, total);
            int count = schedule.Length;
            int index = -1;
            for (int i = 0; i < count; i++)
            {
                int duration = schedule[i].DurationFrames;
                if (duration <= 0) continue;
                if (t < duration) { index = i; break; }
                t -= duration;
            }
            if (index < 0)                               // 不会发生（t < total），保险起见
            {
                sample.Current = WeatherKind.Sunny;
                sample.Next = WeatherKind.Sunny;
                sample.BlendPermil = 0;
                return sample;
            }

            PartyWeatherSegment segment = schedule[index];
            WeatherKind current = ClampKind(segment.Kind);

            // 下一段：跳过持续时间不大于 0 的段；只有一段有效时下一段就是自己。
            WeatherKind next = current;
            for (int step = 1; step <= count; step++)
            {
                int j = (index + step) % count;
                if (schedule[j].DurationFrames <= 0) continue;
                next = ClampKind(schedule[j].Kind);
                break;
            }

            int transition = segment.TransitionFrames;
            if (transition > segment.DurationFrames) transition = segment.DurationFrames;
            int blend = 0;
            if (transition > 0)
            {
                long start = (long)segment.DurationFrames - transition;
                if (t >= start) blend = (int)((t - start) * 1000 / transition);   // 0~999，下一帧起由下一段接手（等价于 1000）
            }

            sample.Current = current;
            sample.Next = next;
            sample.BlendPermil = next == current ? 0 : blend;
            return sample;
        }

        /// <summary>
        /// 雷电时刻表（只和帧号有关，不看当前是什么天气）：把时间切成 345 帧一槽，每槽恰有一帧打雷，
        /// 这一帧在槽内的位置、强度、远近都由槽号的整数哈希决定。相邻两次间隔 8~15 秒，平均 11.5 秒。
        /// 画面层要先确认当时是雷阵雨，见带时间表的重载。
        /// </summary>
        public static ThunderStrike ThunderAt(int frame)
        {
            ThunderStrike result;
            long slot = FloorDiv(frame, ThunderSlotFrames);
            long offset = frame - slot * ThunderSlotFrames;
            uint h = Hash((uint)(slot & 0xFFFFFFFFL));
            if (offset != (long)(h % (uint)ThunderJitterFrames))
            {
                result.Strike = false;
                result.IntensityPermil = 0;
                result.DistancePermil = 0;
                return result;
            }
            uint h2 = Hash(h ^ 0x9E3779B9u);
            result.Strike = true;
            result.DistancePermil = (int)(h2 % 1001u);
            // 越近越强，再加一点各自的起伏；范围 400~1000。
            int strength = 1000 - result.DistancePermil * 450 / 1000 - (int)((h2 >> 12) % 151u);
            result.IntensityPermil = strength < 400 ? 400 : strength;
            return result;
        }

        /// <summary>
        /// 第 frame 帧在当前天气下是否真的打雷：只有雷阵雨占主导（过渡过半才算换天气）时才打，
        /// 过渡中的雷按雷阵雨所占的比例减弱。
        /// </summary>
        public static ThunderStrike ThunderAt(int frame, PartyWeatherSegment[] schedule, int lockKind)
        {
            ThunderStrike strike = ThunderAt(frame);
            if (!strike.Strike) return strike;
            WeatherSample weather = WeatherAt(frame, schedule, lockKind);
            if (weather.Dominant != WeatherKind.Thunderstorm)
            {
                strike.Strike = false;
                strike.IntensityPermil = 0;
                strike.DistancePermil = 0;
                return strike;
            }
            int share = weather.Current == WeatherKind.Thunderstorm ? 1000 - weather.BlendPermil : weather.BlendPermil;
            if (weather.Current == weather.Next) share = 1000;
            strike.IntensityPermil = strike.IntensityPermil * share / 1000;
            return strike;
        }

        /// <summary>
        /// 不晚于 frame 的最近一次雷电时刻表上的帧号（不看天气）。画面层中途加入时用它补上还没播完的闪光和雷声。
        /// 结果和 frame 的差不超过 2 个槽。
        /// </summary>
        public static int LastThunderFrame(int frame)
        {
            long slot = FloorDiv(frame, ThunderSlotFrames);
            long at = ThunderFrameOfSlot(slot);
            if (at > frame) at = ThunderFrameOfSlot(slot - 1);
            if (at < int.MinValue) at = int.MinValue;
            return (int)at;
        }

        /// <summary>雷声相对闪光的延迟帧数：0.5 秒（最近）到 2 秒（最远），即 15~60 帧。</summary>
        public static int ThunderDelayFrames(int distancePermil)
        {
            if (distancePermil < 0) distancePermil = 0;
            if (distancePermil > 1000) distancePermil = 1000;
            return 15 + distancePermil * 45 / 1000;
        }

        static long ThunderFrameOfSlot(long slot)
        {
            uint h = Hash((uint)(slot & 0xFFFFFFFFL));
            return slot * ThunderSlotFrames + (long)(h % (uint)ThunderJitterFrames);
        }

        static WeatherKind ClampKind(int kind)
        {
            if (kind < 0) return WeatherKind.Sunny;
            if (kind >= KindCount) return (WeatherKind)(KindCount - 1);
            return (WeatherKind)kind;
        }

        /// <summary>向下取整的除法（C# 的 / 向零取整，负数要修正）。b 必须大于 0。</summary>
        static long FloorDiv(long a, long b)
        {
            long q = a / b;
            if (a % b < 0) q--;
            return q;
        }

        /// <summary>结果恒在 [0, b) 内的取余。b 必须大于 0。</summary>
        static long FloorMod(long a, long b)
        {
            long r = a % b;
            return r < 0 ? r + b : r;
        }

        /// <summary>32 位整数哈希（murmur3 的收尾混合），各平台结果一致。</summary>
        static uint Hash(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x85EBCA6Bu;
                x ^= x >> 13;
                x *= 0xC2B2AE35u;
                x ^= x >> 16;
                return x;
            }
        }
    }
}
