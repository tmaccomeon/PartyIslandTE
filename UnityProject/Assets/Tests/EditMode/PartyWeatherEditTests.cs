using System;
using System.Collections.Generic;
using LobbySync;
using LobbySync.Demo.PartyIsland;
using NUnit.Framework;

namespace LobbySync.DemoEditTests
{
    /// <summary>
    /// 天气规则（PartyWeather）的 9 项测试。时间表用 PartyConfig.Default.WeatherSchedule
    /// （和 Luban 的 TbWeather 一致：7 段共 13800 帧）。原来是 Staging/Weather/Tests 下的命令行测试，这里改写成 EditMode 测试。
    /// </summary>
    public class PartyWeatherEditTests
    {
        const int Cycle = 13800;

        static PartyWeatherSegment[] Schedule() => PartyConfig.Default.WeatherSchedule;

        static PartyWeatherSegment Seg(int kind, int duration, int transition) =>
            new PartyWeatherSegment { Kind = kind, DurationFrames = duration, TransitionFrames = transition };

        static void Check(bool ok, string what) => Assert.IsTrue(ok, what);

        static bool Same(WeatherSample a, WeatherSample b) =>
            a.Current == b.Current && a.Next == b.Next && a.BlendPermil == b.BlendPermil;

        static bool Same(ThunderStrike a, ThunderStrike b) =>
            a.Strike == b.Strike && a.IntensityPermil == b.IntensityPermil && a.DistancePermil == b.DistancePermil;

        [Test]
        public void T1_默认时间表_一圈13800帧_七段依次是晴多云小雨雷阵雨彩虹多云晴()
        {
            PartyWeatherSegment[] schedule = Schedule();
            Check(PartyWeather.CycleFrames(schedule) == Cycle, "总帧数是 " + PartyWeather.CycleFrames(schedule));
            int[] kinds = { 0, 1, 2, 3, 4, 1, 0 };
            int[] durations = { 5400, 2700, 1800, 600, 900, 1200, 1200 };
            int[] transitions = { 300, 300, 300, 150, 300, 300, 0 };
            Check(schedule.Length == kinds.Length, "段数是 " + schedule.Length);
            for (int i = 0; i < kinds.Length; i++)
            {
                Check(schedule[i].Kind == kinds[i], "第 " + i + " 段种类不对");
                Check(schedule[i].DurationFrames == durations[i], "第 " + i + " 段时长不对");
                Check(schedule[i].TransitionFrames == transitions[i], "第 " + i + " 段过渡不对");
            }
            Check((int)WeatherKind.Sunny == 0 && (int)WeatherKind.Cloudy == 1 && (int)WeatherKind.LightRain == 2
                  && (int)WeatherKind.Thunderstorm == 3 && (int)WeatherKind.Rainbow == 4, "枚举整数值要和配置表一致");
            Check(PartyWeather.KindCount == 5, "种类数不对");
        }

        [Test]
        public void T2_任意帧的结果只依赖帧号_乱序重复换一份等值的时间表都一样()
        {
            PartyWeatherSegment[] schedule = Schedule();
            var forward = new WeatherSample[30000];
            var thunder = new ThunderStrike[30000];
            for (int f = 0; f < forward.Length; f++)
            {
                forward[f] = PartyWeather.WeatherAt(f, schedule, -1);
                thunder[f] = PartyWeather.ThunderAt(f, schedule, -1);
            }
            PartyWeatherSegment[] copy = Schedule();
            Check(!ReferenceEquals(copy, schedule), "应该是另一份数组");
            for (int f = forward.Length - 1; f >= 0; f--)
            {
                Check(Same(forward[f], PartyWeather.WeatherAt(f, copy, -1)), "倒序第 " + f + " 帧天气不同");
                Check(Same(thunder[f], PartyWeather.ThunderAt(f, copy, -1)), "倒序第 " + f + " 帧雷电不同");
            }
            // 用固定的整数序列跳着访问（不用随机数），中间穿插别的帧的调用
            uint x = 12345;
            for (int i = 0; i < 20000; i++)
            {
                x = x * 1664525u + 1013904223u;
                int f = (int)(x % (uint)forward.Length);
                PartyWeather.WeatherAt((int)(x >> 3), copy, -1);
                PartyWeather.ThunderAt((int)(x >> 5));
                Check(Same(forward[f], PartyWeather.WeatherAt(f, schedule, -1)), "跳访第 " + f + " 帧天气不同");
                Check(Same(thunder[f], PartyWeather.ThunderAt(f, schedule, -1)), "跳访第 " + f + " 帧雷电不同");
            }
        }

        [Test]
        public void T3_循环正确_每段起止帧对_隔一圈相同_一圈走完回到晴天()
        {
            PartyWeatherSegment[] schedule = Schedule();
            int start = 0;
            for (int i = 0; i < schedule.Length; i++)
            {
                PartyWeatherSegment s = schedule[i];
                var kind = (WeatherKind)s.Kind;
                var next = (WeatherKind)schedule[(i + 1) % schedule.Length].Kind;
                WeatherSample first = PartyWeather.WeatherAt(start, schedule, -1);
                Check(first.Current == kind && first.BlendPermil == 0, "第 " + i + " 段第一帧不对");
                WeatherSample beforeBlend = PartyWeather.WeatherAt(start + s.DurationFrames - s.TransitionFrames - 1, schedule, -1);
                Check(beforeBlend.Current == kind && beforeBlend.BlendPermil == 0, "第 " + i + " 段过渡前一帧不对");
                WeatherSample last = PartyWeather.WeatherAt(start + s.DurationFrames - 1, schedule, -1);
                Check(last.Current == kind && last.Next == next, "第 " + i + " 段最后一帧种类不对");
                if (s.TransitionFrames > 0 && next != kind)
                {
                    WeatherSample blendStart = PartyWeather.WeatherAt(start + s.DurationFrames - s.TransitionFrames, schedule, -1);
                    Check(blendStart.Current == kind && blendStart.Next == next && blendStart.BlendPermil == 0, "第 " + i + " 段过渡第一帧不对");
                    WeatherSample half = PartyWeather.WeatherAt(start + s.DurationFrames - s.TransitionFrames / 2, schedule, -1);
                    Check(half.Current == kind && half.Next == next && half.BlendPermil == 500, "第 " + i + " 段过渡一半时是 " + half.BlendPermil);
                    Check(last.BlendPermil >= 990 && last.BlendPermil < 1000, "第 " + i + " 段最后一帧是 " + last.BlendPermil);
                }
                else
                {
                    // 最后一段（晴，过渡 0）接回第一段（晴）：硬切且同种，进度恒 0
                    Check(last.BlendPermil == 0, "第 " + i + " 段没有过渡，最后一帧进度应为 0");
                }
                start += s.DurationFrames;
            }
            Check(start == Cycle, "各段加起来不是一圈");
            for (int f = 0; f < Cycle; f++)
            {
                WeatherSample a = PartyWeather.WeatherAt(f, schedule, -1);
                Check(Same(a, PartyWeather.WeatherAt(f + Cycle, schedule, -1)), "第 " + f + " 帧和下一圈不同");
                Check(Same(a, PartyWeather.WeatherAt(f + Cycle * 7, schedule, -1)), "第 " + f + " 帧和第 8 圈不同");
            }
            WeatherSample wrap = PartyWeather.WeatherAt(Cycle, schedule, -1);
            Check(wrap.Current == WeatherKind.Sunny && wrap.BlendPermil == 0, "一圈走完没回到晴天");
            var seen = new bool[PartyWeather.KindCount];
            for (int f = 0; f < Cycle; f++) seen[(int)PartyWeather.WeatherAt(f, schedule, -1).Current] = true;
            for (int k = 0; k < seen.Length; k++) Check(seen[k], "一圈里没出现 " + (WeatherKind)k);
        }

        [Test]
        public void T4_过渡单调_进度不减_每帧最多前进7千分点_换段时不跳变()
        {
            PartyWeatherSegment[] schedule = Schedule();
            WeatherSample prev = PartyWeather.WeatherAt(0, schedule, -1);
            int transitions = 0;
            for (int f = 1; f <= Cycle * 2; f++)
            {
                WeatherSample now = PartyWeather.WeatherAt(f, schedule, -1);
                Check(now.BlendPermil >= 0 && now.BlendPermil <= 1000, "第 " + f + " 帧进度越界 " + now.BlendPermil);
                if (now.Current == prev.Current)
                {
                    // 同种天气相邻的两段（一圈的末段晴接首段晴）进度恒 0，下一种天气可以变
                    if (prev.BlendPermil > 0) Check(now.Next == prev.Next, "第 " + f + " 帧下一种天气中途变了");
                    Check(now.BlendPermil >= prev.BlendPermil, "第 " + f + " 帧进度倒退");
                    // 最短的过渡是 150 帧（雷阵雨→彩虹），每帧 6.67‰
                    Check(now.BlendPermil - prev.BlendPermil <= 7, "第 " + f + " 帧进度跳了 " + (now.BlendPermil - prev.BlendPermil));
                }
                else
                {
                    transitions++;
                    Check(now.Current == prev.Next, "第 " + f + " 帧换段后不是上一段的目标天气");
                    Check(prev.BlendPermil >= 990, "第 " + f + " 帧换段前进度只有 " + prev.BlendPermil);
                    Check(now.BlendPermil == 0, "第 " + f + " 帧换段后进度不是 0");
                }
                Check(now.Blend >= Fix64.Zero && now.Blend <= Fix64.One, "定点进度越界");
                Check(now.Dominant == (now.BlendPermil >= 500 ? now.Next : now.Current), "主导天气不对");
                prev = now;
            }
            // 每圈 6 次换天气（末段晴→首段晴不算）
            Check(transitions == 12, "两圈里换天气 " + transitions + " 次，应为 12");
        }

        [Test]
        public void T5_锁定有效_锁定时任何帧都是该天气不过渡_负数不锁_越界值不崩()
        {
            PartyWeatherSegment[] schedule = Schedule();
            int[] frames = { int.MinValue, -Cycle - 1, -1, 0, 1, 5399, 5400, 9000, 12345, Cycle, 1000000, int.MaxValue };
            for (int k = 0; k < PartyWeather.KindCount; k++)
            {
                foreach (int f in frames)
                {
                    WeatherSample s = PartyWeather.WeatherAt(f, schedule, k);
                    Check(s.Current == (WeatherKind)k && s.Next == (WeatherKind)k && s.BlendPermil == 0, "锁定 " + k + " 第 " + f + " 帧不对");
                    Check(Same(s, PartyWeather.WeatherAt(f, null, k)), "锁定时不应该看时间表");
                }
                for (int f = 0; f < Cycle; f += 7)
                    Check(PartyWeather.WeatherAt(f, schedule, k).Current == (WeatherKind)k, "锁定 " + k + " 第 " + f + " 帧不对");
            }
            Check(PartyWeather.WeatherAt(100, schedule, 99).Current == WeatherKind.Rainbow, "越界的锁定值应按最后一种算");
            Check(PartyWeather.WeatherAt(6000, schedule, -1).Current == WeatherKind.Cloudy, "-1 不应该锁定");
            Check(PartyWeather.WeatherAt(6000, schedule, -5).Current == WeatherKind.Cloudy, "负数都不锁定");
            // 锁定雷阵雨：按时刻表打雷；锁定别的：永不打雷
            int locked = 0;
            for (int f = 0; f < Cycle; f++)
            {
                if (PartyWeather.ThunderAt(f, schedule, (int)WeatherKind.Thunderstorm).Strike) locked++;
                Check(!PartyWeather.ThunderAt(f, schedule, (int)WeatherKind.Sunny).Strike, "锁定晴天还打雷");
                Check(!PartyWeather.ThunderAt(f, schedule, (int)WeatherKind.LightRain).Strike, "锁定小雨还打雷");
            }
            Check(locked >= Cycle / 450 && locked <= Cycle / 240 + 1, "锁定雷阵雨一圈打雷 " + locked + " 次");
        }

        [Test]
        public void T6_雷电间隔_相邻间隔都在8到15秒内_强度400到1000_延迟半秒到2秒()
        {
            const int span = 30 * 3600 * 10;       // 10 小时
            int count = 0, last = int.MinValue, minGap = int.MaxValue, maxGap = 0;
            long gapSum = 0, intensitySum = 0;
            int minIntensity = int.MaxValue, maxIntensity = 0, minDelay = int.MaxValue, maxDelay = 0;
            var distanceBuckets = new int[4];
            for (int f = 0; f < span; f++)
            {
                ThunderStrike s = PartyWeather.ThunderAt(f);
                if (!s.Strike)
                {
                    if (s.IntensityPermil != 0 || s.DistancePermil != 0) Assert.Fail("不打雷的帧强度应为 0");
                    continue;
                }
                count++;
                Check(PartyWeather.LastThunderFrame(f) == f, "LastThunderFrame 在打雷帧上应返回自己");
                if (last != int.MinValue)
                {
                    int gap = f - last;
                    gapSum += gap;
                    if (gap < minGap) minGap = gap;
                    if (gap > maxGap) maxGap = gap;
                    Check(PartyWeather.LastThunderFrame(f - 1) == last, "LastThunderFrame 没找到上一次");
                }
                last = f;
                intensitySum += s.IntensityPermil;
                if (s.IntensityPermil < minIntensity) minIntensity = s.IntensityPermil;
                if (s.IntensityPermil > maxIntensity) maxIntensity = s.IntensityPermil;
                Check(s.DistancePermil >= 0 && s.DistancePermil <= 1000, "远近越界");
                distanceBuckets[Math.Min(3, s.DistancePermil / 250)]++;
                int delay = PartyWeather.ThunderDelayFrames(s.DistancePermil);
                if (delay < minDelay) minDelay = delay;
                if (delay > maxDelay) maxDelay = delay;
            }
            double mean = gapSum / (double)(count - 1) / 30.0;
            UnityEngine.Debug.Log("[天气测试] 10 小时共 " + count + " 次；间隔 平均 " + mean.ToString("F2") + " 秒，最短 " + (minGap / 30.0).ToString("F2")
                                  + " 秒，最长 " + (maxGap / 30.0).ToString("F2") + " 秒；强度 " + minIntensity + "~" + maxIntensity + "‰（平均 "
                                  + (intensitySum / count) + "）；雷声延迟 " + minDelay + "~" + maxDelay + " 帧；远近四档分布 "
                                  + string.Join("/", distanceBuckets));
            Check(mean >= 8.0 && mean <= 15.0, "平均间隔 " + mean + " 秒");
            Check(minGap >= 240, "最短间隔 " + minGap + " 帧");
            Check(maxGap <= 450, "最长间隔 " + maxGap + " 帧");
            Check(minIntensity >= 400 && maxIntensity <= 1000, "强度越界");
            Check(maxIntensity >= 900, "没有强雷");
            Check(minDelay >= 15 && maxDelay <= 60, "延迟越界");
            foreach (int b in distanceBuckets) Check(b > count / 8, "远近分布太偏");
            Check(PartyWeather.ThunderDelayFrames(-5) == 15 && PartyWeather.ThunderDelayFrames(0) == 15
                  && PartyWeather.ThunderDelayFrames(1000) == 60 && PartyWeather.ThunderDelayFrames(5000) == 60, "延迟端点不对");
        }

        [Test]
        public void T7_默认时间表里_只有雷阵雨占主导时打雷_每圈1到3次_过渡中的雷更弱()
        {
            // 雷阵雨占主导的窗口：小雨→雷阵雨过渡过半（第 9750 帧）到雷阵雨→彩虹过渡过半（第 10425 帧），共 675 帧。
            // 相邻两次雷相隔 241~449 帧，所以每圈 1~3 次。
            PartyWeatherSegment[] schedule = Schedule();
            int total = 0, weakened = 0;
            for (int lap = 0; lap < 20; lap++)
            {
                int count = 0;
                for (int f = lap * Cycle; f < (lap + 1) * Cycle; f++)
                {
                    ThunderStrike s = PartyWeather.ThunderAt(f, schedule, -1);
                    if (!s.Strike) continue;
                    count++;
                    WeatherSample w = PartyWeather.WeatherAt(f, schedule, -1);
                    Check(w.Dominant == WeatherKind.Thunderstorm, "第 " + f + " 帧不是雷阵雨却打雷");
                    int inLap = f - lap * Cycle;
                    Check(inLap >= 9750 && inLap < 10425, "第 " + f + " 帧在雷阵雨窗口之外打雷");
                    ThunderStrike raw = PartyWeather.ThunderAt(f);
                    Check(raw.Strike && s.DistancePermil == raw.DistancePermil, "和时刻表不一致");
                    Check(s.IntensityPermil <= raw.IntensityPermil && s.IntensityPermil >= raw.IntensityPermil / 2, "过渡中的强度不对");
                    if (w.BlendPermil == 0) Check(s.IntensityPermil == raw.IntensityPermil, "非过渡期强度不应减弱");
                    else if (s.IntensityPermil < raw.IntensityPermil) weakened++;
                }
                Check(count >= 1 && count <= 3, "第 " + lap + " 圈打雷 " + count + " 次");
                total += count;
            }
            UnityEngine.Debug.Log("[天气测试] 20 圈共打雷 " + total + " 次，其中过渡期被减弱的 " + weakened + " 次");
            Check(weakened > 0, "20 圈里应该有落在过渡期的雷");
        }

        [Test]
        public void T8_负帧号和超大帧号不崩_结果合法_负帧号按循环向前推()
        {
            PartyWeatherSegment[] schedule = Schedule();
            int[] frames =
            {
                int.MinValue, int.MinValue + 1, -2000000000, -Cycle - 1, -Cycle, -Cycle + 1, -346, -345, -344, -1, 0, 1,
                Cycle - 1, Cycle, 2000000000, int.MaxValue - 1, int.MaxValue
            };
            foreach (int f in frames)
            {
                WeatherSample s = PartyWeather.WeatherAt(f, schedule, -1);
                Check((int)s.Current >= 0 && (int)s.Current < 5 && (int)s.Next >= 0 && (int)s.Next < 5, "第 " + f + " 帧种类越界");
                Check(s.BlendPermil >= 0 && s.BlendPermil <= 1000, "第 " + f + " 帧进度越界");
                ThunderStrike t = PartyWeather.ThunderAt(f);
                Check(t.IntensityPermil >= 0 && t.IntensityPermil <= 1000, "第 " + f + " 帧雷电强度越界");
                PartyWeather.ThunderAt(f, schedule, -1);
                int lastThunder = PartyWeather.LastThunderFrame(f);
                Check(lastThunder <= f, "LastThunderFrame 晚于当前帧");
                if (f > int.MinValue + 1000)
                {
                    Check((long)f - lastThunder <= 450, "第 " + f + " 帧离上次雷电 " + ((long)f - lastThunder) + " 帧");
                    Check(PartyWeather.ThunderAt(lastThunder).Strike, "LastThunderFrame 指的帧不打雷");
                }
            }
            for (int f = -30000; f < 0; f++)
                Check(Same(PartyWeather.WeatherAt(f, schedule, -1), PartyWeather.WeatherAt(f + Cycle * 3, schedule, -1)), "负帧 " + f + " 没按循环算");
            // 第 -1 帧是一圈的最后一帧：末段的晴（过渡 0）
            WeatherSample minusOne = PartyWeather.WeatherAt(-1, schedule, -1);
            Check(minusOne.Current == WeatherKind.Sunny && minusOne.BlendPermil == 0, "第 -1 帧应是末段晴天");
            // 第 -1201 帧是倒数第二段（多云→晴）的最后一帧
            WeatherSample cloudyEnd = PartyWeather.WeatherAt(-1201, schedule, -1);
            Check(cloudyEnd.Current == WeatherKind.Cloudy && cloudyEnd.Next == WeatherKind.Sunny && cloudyEnd.BlendPermil >= 990, "第 -1201 帧应是多云的最后一帧");
            // 负帧号上雷电间隔同样规整
            int last = int.MinValue;
            for (int f = -40000; f < 40000; f++)
            {
                if (!PartyWeather.ThunderAt(f).Strike) continue;
                if (last != int.MinValue) Check(f - last >= 240 && f - last <= 450, "跨零点的雷电间隔 " + (f - last));
                last = f;
            }
            // 最大帧号附近一整圈扫一遍
            for (long f = (long)int.MaxValue - Cycle; f <= int.MaxValue; f++)
            {
                WeatherSample s = PartyWeather.WeatherAt((int)f, schedule, -1);
                if (s.BlendPermil < 0 || s.BlendPermil > 1000) Assert.Fail("大帧号进度越界");
                PartyWeather.ThunderAt((int)f, schedule, -1);
            }
        }

        [Test]
        public void T9_异常时间表不崩_空表全0负时长过渡比时长长单段过渡为0种类越界()
        {
            int[] frames = { int.MinValue, -1, 0, 1, 299, 300, 301, 100000, int.MaxValue };
            var cases = new List<PartyWeatherSegment[]>
            {
                null,
                new PartyWeatherSegment[0],
                new[] { Seg(1, 0, 0), Seg(2, -50, 10) },
                new[] { Seg(1, 100, 5000), Seg(2, 200, -3) },
                new[] { Seg(3, 300, 100) },
                new[] { Seg(0, 300, 0), Seg(4, 300, 0) },
                new[] { Seg(77, 300, 30), Seg(-4, 300, 30) },
                new[] { Seg(0, int.MaxValue, 300), Seg(1, int.MaxValue, int.MaxValue) },
                new[] { Seg(0, 100, 10), Seg(1, 0, 10), Seg(2, 100, 10) },
            };
            foreach (PartyWeatherSegment[] c in cases)
            {
                foreach (int f in frames)
                {
                    WeatherSample s = PartyWeather.WeatherAt(f, c, -1);
                    Check((int)s.Current >= 0 && (int)s.Current < 5 && (int)s.Next >= 0 && (int)s.Next < 5, "种类越界");
                    Check(s.BlendPermil >= 0 && s.BlendPermil <= 1000, "进度越界");
                    PartyWeather.ThunderAt(f, c, -1);
                }
            }
            Check(PartyWeather.WeatherAt(50, null, -1).Current == WeatherKind.Sunny, "空表应为晴天");
            Check(PartyWeather.WeatherAt(50, cases[2], -1).Current == WeatherKind.Sunny, "总长为 0 应为晴天");
            // 过渡比时长长：整段都在过渡
            WeatherSample whole = PartyWeather.WeatherAt(50, cases[3], -1);
            Check(whole.Current == WeatherKind.Cloudy && whole.Next == WeatherKind.LightRain && whole.BlendPermil == 500, "整段过渡时进度不对：" + whole.BlendPermil);
            // 负的过渡帧数当 0
            Check(PartyWeather.WeatherAt(299, cases[3], -1).BlendPermil == 0, "负的过渡帧数应当 0");
            // 单段：下一种是自己，进度恒 0
            for (int f = 0; f < 600; f++)
            {
                WeatherSample s = PartyWeather.WeatherAt(f, cases[4], -1);
                Check(s.Current == WeatherKind.Thunderstorm && s.Next == WeatherKind.Thunderstorm && s.BlendPermil == 0, "单段时间表不对");
            }
            // 过渡为 0：硬切
            Check(PartyWeather.WeatherAt(299, cases[5], -1).BlendPermil == 0 && PartyWeather.WeatherAt(300, cases[5], -1).Current == WeatherKind.Rainbow, "过渡为 0 时应硬切");
            // 时长为 0 的段被跳过：晴的下一种是小雨
            WeatherSample skip = PartyWeather.WeatherAt(95, cases[8], -1);
            Check(skip.Current == WeatherKind.Sunny && skip.Next == WeatherKind.LightRain && skip.BlendPermil == 500, "没跳过时长为 0 的段");
            Check(PartyWeather.WeatherAt(100, cases[8], -1).Current == WeatherKind.LightRain, "没跳过时长为 0 的段");
        }

        [Test]
        public void T10_室内避雨遮挡与钢琴音频资产_屋内无雨屋外正常且八音阶波形饱满()
        {
            var shelters = new List<WeatherView.WeatherShelter>
            {
                new WeatherView.WeatherShelter { MinX = 40.75f, MaxX = 53.25f, MinZ = -43.25f, MaxZ = -30.75f, RoofY = 3.65f, ClipAbove = false },
                new WeatherView.WeatherShelter { MinX = 35.85f, MaxX = 44.15f, MinZ = -20.15f, MaxZ = -12.85f, RoofY = 3.05f, ClipAbove = false }
            };
            // 1. 屋内地面/半空应全程判定避雨；屋外庭院不被避雨
            Check(WeatherView.IsPointInShelters(shelters, new UnityEngine.Vector3(47f, 0.5f, -37f)), "6号岛小屋室内应避雨");
            Check(WeatherView.IsPointInShelters(shelters, new UnityEngine.Vector3(40f, 1.0f, -16.5f)), "游乐园小房子室内应避雨");
            Check(!WeatherView.IsPointInShelters(shelters, new UnityEngine.Vector3(35f, 0.5f, -37f)), "家园屋外庭院不应被判成避雨");
            Check(!WeatherView.IsPointInShelters(shelters, new UnityEngine.Vector3(47f, 8.0f, -37f)), "屋顶关闭时屋顶上方雨丝应能落到屋顶表面");

            // 2. DIY / 屋顶切开模式下（ClipAbove=true），室内正上方空中雨丝一并清除
            WeatherView.WeatherShelter diyHome = shelters[0];
            diyHome.ClipAbove = true;
            shelters[0] = diyHome;
            Check(WeatherView.IsPointInShelters(shelters, new UnityEngine.Vector3(47f, 8.0f, -37f)), "家园DIY透视模式下屋顶上方雨丝也应清除");

            // 3. 彩虹钢琴 8 键音阶独立 WAV 资产应存在且有饱满波形
            float[] buf = new float[2048];
            for (int i = 0; i < 8; i++)
            {
                var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AudioClip>("Assets/AssetRaw/Audios/piano_note_" + i + ".wav");
                Assert.IsNotNull(clip, "缺少钢琴按键音频 Assets/AssetRaw/Audios/piano_note_" + i + ".wav");
                Assert.GreaterOrEqual(clip.length, 0.7f, "钢琴音频时长太短：" + clip.name);
                clip.GetData(buf, 0);
                float peak = 0f;
                for (int s = 0; s < buf.Length; s++) peak = Math.Max(peak, Math.Abs(buf[s]));
                Assert.Greater(peak, 0.45f, "钢琴音频峰值过低或静音：" + clip.name);
            }
        }
    }
}
