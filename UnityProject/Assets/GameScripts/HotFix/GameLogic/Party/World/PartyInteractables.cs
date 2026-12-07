using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public enum InteractKind
    {
        None = 0,
        LockstepGrab,
        LockstepStandUp,
        PropArcade,
        PropBenchSit,
        PropChest,
        PropLighthouse,
        PropTicketOffice,
        PropBeachTowel,
        PropWardrobeMirror,
        PropPetHouse,
        PetCompanion
    }

    public struct InteractOption
    {
        public InteractKind Kind;
        public string Verb;
        public string TargetName;
        public Vector3 WorldPos;

        public bool Valid => Kind != InteractKind.None;
    }

    /// <summary>
    /// 岛上可交互物件发现与执行：
    /// 统一收敛 K 键抓举 / 游乐园设施乘坐 / 下车起身 与 新增休闲物件（街机、长椅、野餐桌、宝箱、
    /// 观景灯塔、嘉年华售票亭、沙滩躺巾、换装镜），在接近时驱动底部“[F] 动词 · 物件名”按钮与 3D 提示浮标。
    /// </summary>
    public static class PartyInteractables
    {
        struct PropSpot
        {
            public InteractKind Kind;
            public string Verb;
            public string Name;
            public Vector3 Pos;
            public float Radius;
            public float BeaconHeight;
        }

        static readonly PropSpot[] WorldProps = BuildProps();

        static PropSpot[] BuildProps()
        {
            var list = new List<PropSpot>
            {
                // 主城换装镜、萌宠小屋与休闲物件
                new PropSpot { Kind = InteractKind.PropWardrobeMirror, Verb = "使用", Name = "换装镜", Pos = new Vector3(-4.45f, 0f, 3.8f), Radius = 2.8f, BeaconHeight = 2.28f },
                new PropSpot { Kind = InteractKind.PropPetHouse, Verb = "领养", Name = "萌宠小屋", Pos = PartyWorldView.PetHousePos, Radius = 3.2f, BeaconHeight = 1.48f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "广场长椅", Pos = new Vector3(-5.8f, 0f, 3.6f), Radius = 2.4f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "野餐桌", Pos = new Vector3(-6.2f, 0f, -8.8f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "野餐桌", Pos = new Vector3(-5.2f, 0f, -7.8f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropChest, Verb = "打开", Name = "高台宝箱", Pos = new Vector3(-14.0f, 3.0f, -10.0f), Radius = 2.6f, BeaconHeight = 1.45f },

                // 西侧“阳光海滨嘉年华岛”互动物件
                new PropSpot { Kind = InteractKind.PropArcade, Verb = "游玩", Name = "街机游戏", Pos = new Vector3(-35.2f, 0.5f, 16.5f), Radius = 2.7f, BeaconHeight = 2.02f },
                new PropSpot { Kind = InteractKind.PropArcade, Verb = "游玩", Name = "街机游戏", Pos = new Vector3(-31.2f, 0.5f, 16.5f), Radius = 2.7f, BeaconHeight = 2.02f },
                new PropSpot { Kind = InteractKind.PropTicketOffice, Verb = "使用", Name = "嘉年华售票亭", Pos = new Vector3(-26.8f, 0f, -5.8f), Radius = 3.0f, BeaconHeight = 2.25f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "海滨野餐桌", Pos = new Vector3(-36.5f, 0f, -2.5f), Radius = 2.6f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "海滨野餐桌", Pos = new Vector3(-40.2f, 0f, -2.5f), Radius = 2.6f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "海滨长椅", Pos = new Vector3(-42.5f, 0f, 3.8f), Radius = 2.4f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "海滨长椅", Pos = new Vector3(-42.5f, 0f, -3.8f), Radius = 2.4f },
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-47.4f, 0f, 14.0f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-52.9f, 0f, 14.2f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-58.4f, 0f, 14.0f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-47.9f, 0f, -14.0f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-53.9f, 0f, -14.0f), Radius = 2.5f },

                // 北侧“天空浮岛与热气球观景港”
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "云端长椅", Pos = new Vector3(9.5f, 2.0f, 34.0f), Radius = 2.4f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "云端长椅", Pos = new Vector3(9.5f, 2.0f, 39.0f), Radius = 2.4f },
                new PropSpot { Kind = InteractKind.PropTicketOffice, Verb = "使用", Name = "港湾售货亭", Pos = new Vector3(-10.5f, 2.0f, 34.0f), Radius = 2.9f, BeaconHeight = 2.15f },
                new PropSpot { Kind = InteractKind.PropLighthouse, Verb = "点亮", Name = "观景灯塔", Pos = new Vector3(2.0f, 8.4f, 56.0f), Radius = 3.6f, BeaconHeight = 3.2f }
            };

            // 东侧游乐园长椅与泳池躺椅
            for (int i = 0; i < ParkDecorPlan.Decor.Length; i++)
            {
                ParkDecorItem d = ParkDecorPlan.Decor[i];
                if (d.Model == ParkAssetList.Bench)
                    list.Add(new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "游乐园长椅", Pos = new Vector3(d.X, 0f, d.Z), Radius = 2.4f });
                else if (d.Model == ParkAssetList.Lounger)
                    list.Add(new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "泳池躺椅", Pos = new Vector3(d.X, 0f, d.Z), Radius = 2.4f });
            }
            return list.ToArray();
        }

        public static InteractOption Evaluate(PartyClient client, PartyWorldView view)
        {
            if (client == null || view == null || !view.Alive) return default;
            PartySim sim = client.Sim;
            PartyPlayer me = sim.GetPlayer(client.PlayerId);
            FixBody myBody = sim.Physics.GetBody(client.PlayerId);
            if (me == null || myBody == null) return default;

            Vector3 myPos = myBody.Position.ToVector3();

            // 1. 正在乘坐游乐设施 / 坐在椅子上 -> 起身 / 下车
            if (me.State == PartyPlayerState.Riding)
            {
                string rideName = me.Ride.Kind == RideKind.Coaster ? "过山车" : (me.Ride.Kind == RideKind.Swing ? "秋千" : "座位");
                return new InteractOption { Kind = InteractKind.LockstepStandUp, Verb = "起身", TargetName = rideName, WorldPos = myPos + Vector3.up * 0.9f };
            }

            if (me.State != PartyPlayerState.Normal && me.State != PartyPlayerState.Emote) return default;
            if (myBody.HeldBy != 0) return default;

            // 2. 手持道具或举着物件/人 -> 收银台结账 / 扔出
            if (sim.TryGetHeldItem(client.PlayerId, out CarryItem heldItem))
            {
                if (sim.Physics.IsInside(PartyParkLevel.CheckoutTrigger, client.PlayerId))
                    return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "结账", TargetName = "收银台", WorldPos = new Vector3(40.8f, 1.0f, 13.6f) };
                return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "放下", TargetName = heldItem.Kind == CarryKind.Drink ? "饮料" : "商品", WorldPos = myPos + Vector3.up * 0.8f };
            }
            if (myBody.Carrying != 0)
                return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "扔出", TargetName = "手中物件", WorldPos = myPos + Vector3.up * 1.2f };

            // 3. 游乐园设施与抓举道具
            for (int i = 0; i < PartyParkLevel.Swings.Length; i++)
            {
                if (!sim.Physics.IsInside(PartyParkLevel.Swings[i].TriggerId, client.PlayerId)) continue;
                bool occupied = false;
                for (int p = 0; p < sim.Players.Count; p++)
                    if (sim.Players[p].Ride.Is(RideKind.Swing, i)) { occupied = true; break; }
                if (!occupied)
                {
                    Vector3 seatPos = sim.SwingSeatPosition(i).ToVector3();
                    return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "坐下", TargetName = "双人秋千", WorldPos = seatPos };
                }
            }

            if (sim.Physics.IsInside(PartyParkLevel.CoasterBoardTrigger, client.PlayerId) && sim.Coaster.CanBoard)
                return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "搭乘", TargetName = "过山车", WorldPos = new Vector3(51.0f, 0.8f, 4.3f) };

            for (int i = 0; i < PartyParkLevel.Seats.Length; i++)
            {
                if (i < sim.Seats.Count && sim.Seats[i].Occupied) continue;
                FixVec3 p = sim.Park.Seats[i].Position;
                if (myBody.Position.Y > p.Y + Fix64.Half || myBody.Position.Y < p.Y - Fix64.One) continue;
                float dx = myPos.x - p.X.ToFloat(), dz = myPos.z - p.Z.ToFloat();
                if (dx * dx + dz * dz <= 1.25f)
                    return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "坐下", TargetName = "室内座椅", WorldPos = p.ToVector3() };
            }

            for (int i = 0; i < PartyParkLevel.Swings.Length; i++)
            {
                if (!sim.Park.InSwingPushZone(i, myBody.Position)) continue;
                Vector3 seatPos = sim.SwingSeatPosition(i).ToVector3();
                return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "推一把", TargetName = "秋千", WorldPos = seatPos };
            }

            if (sim.Physics.IsInside(PartyParkLevel.CafeCounterTrigger, client.PlayerId))
                return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "点咖啡", TargetName = "咖啡吧台", WorldPos = new Vector3(50.0f, 1.1f, -18.5f) };

            for (int i = 0; i < 3; i++)
            {
                if (sim.Physics.IsInside(PartyParkLevel.FirstShelfTrigger + i, client.PlayerId))
                    return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "拿商品", TargetName = "超市货架", WorldPos = new Vector3(38.5f, 1.2f, 16.5f) };
            }

            // 附近可抓举的木箱 / 沙滩球
            float bestDynDistSqr = 2.35f * 2.35f;
            InteractOption bestDyn = default;
            IReadOnlyList<FixBody> bodies = sim.Physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                if (!b.Dynamic || b.Id < PartyLevel.FirstPropId || b.HeldBy != 0) continue;
                Vector3 bp = b.Position.ToVector3();
                if (Mathf.Abs(bp.y - myPos.y) > 1.5f) continue;
                float dSqr = (bp - myPos).sqrMagnitude;
                if (dSqr < bestDynDistSqr)
                {
                    bestDynDistSqr = dSqr;
                    bestDyn = new InteractOption
                    {
                        Kind = InteractKind.LockstepGrab,
                        Verb = "抓起",
                        TargetName = b.Shape == FixShape.Cylinder ? "弹力球" : "木箱",
                        WorldPos = bp + Vector3.up * b.Height.ToFloat()
                    };
                }
            }
            if (bestDyn.Valid) return bestDyn;

            // 4. 岛屿交互装饰物件（街机、长椅、宝箱、灯塔、售票亭、躺巾、换装镜）
            float bestScore = float.MaxValue;
            InteractOption bestProp = default;
            for (int i = 0; i < WorldProps.Length; i++)
            {
                PropSpot s = WorldProps[i];
                if (Mathf.Abs(myPos.y - s.Pos.y) > 1.8f) continue;
                float dx = myPos.x - s.Pos.x, dz = myPos.z - s.Pos.z;
                float dSqr = dx * dx + dz * dz;
                if (dSqr <= s.Radius * s.Radius && dSqr < bestScore)
                {
                    bestScore = dSqr;
                    bestProp = new InteractOption
                    {
                        Kind = s.Kind,
                        Verb = s.Verb,
                        TargetName = s.Name,
                        WorldPos = s.Pos + Vector3.up * (s.BeaconHeight > 0f ? s.BeaconHeight : 1.15f)
                    };
                }
            }
            if (bestProp.Valid) return bestProp;

            // 5. 身边跟随的小宠物：按 F 摸摸头冒爱心
            if (view.TryGetPetPosition(client.PlayerId, out Vector3 petPos) && Mathf.Abs(petPos.y - myPos.y) <= 1.6f)
            {
                float pdx = petPos.x - myPos.x, pdz = petPos.z - myPos.z;
                if (pdx * pdx + pdz * pdz <= 2.65f * 2.65f)
                {
                    PartyPetInfo petInfo = client.PetOf(client.PlayerId);
                    string petName = PartyPet.DisplayName(in petInfo);
                    return new InteractOption
                    {
                        Kind = InteractKind.PetCompanion,
                        Verb = "摸摸",
                        TargetName = string.IsNullOrEmpty(petName) ? "小伙伴" : petName,
                        WorldPos = petPos + Vector3.up * 0.85f
                    };
                }
            }
            return default;
        }

        public static void Execute(InteractOption opt, PartyInputSource input, PartyWorldView view, PartyHud hud)
        {
            if (!opt.Valid || view == null) return;
            switch (opt.Kind)
            {
                case InteractKind.LockstepGrab:
                    input?.QueueButton(PartyInput.Grab);
                    break;
                case InteractKind.LockstepStandUp:
                    input?.QueueButton(PartyInput.Jump);
                    break;
                case InteractKind.PropArcade:
                    view.PlayUi("coin");
                    view.Fx.Coin(opt.WorldPos + Vector3.up * 0.45f);
                    input?.QueueEmote(1);
                    hud?.Toast("游玩街机成功！刷出新纪录 +100 分");
                    break;
                case InteractKind.PropBenchSit:
                case InteractKind.PropBeachTowel:
                    view.PlayUi("click");
                    input?.QueueEmote(3);
                    hud?.Toast("坐下来吹吹海风休息一下~");
                    break;
                case InteractKind.PropChest:
                    view.PlayUi("start");
                    view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.4f);
                    view.Fx.Coin(opt.WorldPos + Vector3.up * 0.4f);
                    hud?.Toast("打开高台宝箱！触发海岛庆祝礼花！");
                    break;
                case InteractKind.PropLighthouse:
                    view.PlayUi("start");
                    view.PulseLighthouseBeacon();
                    view.Fx.Respawn(opt.WorldPos + Vector3.up * 5.2f);
                    hud?.Toast("点亮观景灯塔！金色探照灯塔束已巡航");
                    break;
                case InteractKind.PropTicketOffice:
                    view.PlayUi("coin");
                    view.Fx.Coin(opt.WorldPos + Vector3.up * 0.5f);
                    input?.QueueEmote(1);
                    hud?.Toast("领取嘉年华纪念通行证！");
                    break;
                case InteractKind.PropWardrobeMirror:
                    hud?.OpenWardrobe();
                    break;
                case InteractKind.PropPetHouse:
                    hud?.OpenPet();
                    break;
                case InteractKind.PetCompanion:
                    hud?.TriggerPetAction(PartyPet.ActionPet);
                    break;
            }
        }
    }
}
