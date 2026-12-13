using System.Collections.Generic;
using System.Text;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 设施使用统计：每帧推进后调用一次 Observe，从这一帧的事件里数每种设施被用了多少次。
    /// 只读世界，不属于世界状态（测试、服务端日志、演示用）。
    /// </summary>
    public sealed class PartyFacilityStats
    {
        public static readonly string[] Names =
        {
            "滑梯", "水滑梯", "秋千", "过山车", "椅子", "蹦床", "游泳", "喷泉", "饮料", "商品", "假山登顶", "推秋千", "收银", "摩天轮"
        };

        public const int Slide = 0, WaterSlide = 1, Swing = 2, Coaster = 3, Seat = 4, Trampoline = 5, Swim = 6, Fountain = 7,
            Drink = 8, Goods = 9, RockTop = 10, SwingPush = 11, Checkout = 12, FerrisWheel = 13;

        public readonly int[] Counts = new int[Names.Length];
        readonly Dictionary<int, int> lastBounceFrame = new Dictionary<int, int>();
        readonly HashSet<int> onRockTop = new HashSet<int>();

        /// <summary>被用过（次数大于 0）的设施种类数。</summary>
        public int KindsUsed
        {
            get
            {
                int kinds = 0;
                for (int i = 0; i < Counts.Length; i++)
                    if (Counts[i] > 0) kinds++;
                return kinds;
            }
        }

        public void Observe(PartySim sim)
        {
            IReadOnlyList<PartyEvent> events = sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                PartyEvent e = events[i];
                switch (e.Kind)
                {
                    case PartyEventKind.RideEnter:
                        switch ((RideKind)e.B)
                        {
                            case RideKind.Slide: Counts[Slide]++; break;
                            case RideKind.WaterSlide: Counts[WaterSlide]++; break;
                            case RideKind.Swing: Counts[Swing]++; break;
                            case RideKind.Coaster: Counts[Coaster]++; break;
                            case RideKind.Seat: Counts[Seat]++; break;
                            case RideKind.FerrisWheel: Counts[FerrisWheel]++; break;
                        }
                        break;
                    case PartyEventKind.Bounce:
                        // 连着弹算一次：离上一次弹起超过 4 秒才算新的一次
                        if (!lastBounceFrame.TryGetValue(e.A, out int last) || sim.Frame - last > 120) Counts[Trampoline]++;
                        lastBounceFrame[e.A] = sim.Frame;
                        break;
                    case PartyEventKind.WaterEnter:
                        if (e.B == (int)WaterState.Swimming) Counts[Swim]++;
                        break;
                    case PartyEventKind.Fountain: Counts[Fountain]++; break;
                    case PartyEventKind.ItemGet:
                        if (e.C / 100 == (int)CarryKind.Drink) Counts[Drink]++; else Counts[Goods]++;
                        break;
                    case PartyEventKind.ItemCheckout: Counts[Checkout]++; break;
                    case PartyEventKind.SwingPush: Counts[SwingPush]++; break;
                }
            }

            FixBox top = PartyParkLevel.RockTopArea;
            for (int i = 0; i < sim.Players.Count; i++)
            {
                int id = sim.Players[i].Id;
                FixBody body = sim.Physics.GetBody(id);
                bool there = body != null && body.Grounded && body.Position.Y >= top.Min.Y - Fix64.FromRatio(1, 10) &&
                             body.Position.X >= top.Min.X && body.Position.X <= top.Max.X && body.Position.Z >= top.Min.Z && body.Position.Z <= top.Max.Z;
                if (there && onRockTop.Add(id)) Counts[RockTop]++;
                else if (!there) onRockTop.Remove(id);
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Counts.Length; i++)
            {
                if (i > 0) sb.Append("，");
                sb.Append(Names[i]).Append(' ').Append(Counts[i]);
            }
            sb.Append("；共用过 ").Append(KindsUsed).Append(" 种");
            return sb.ToString();
        }
    }
}
