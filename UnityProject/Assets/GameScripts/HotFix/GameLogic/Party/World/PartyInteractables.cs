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
        PetCompanion,
        PropMallShop,
        PropMallSell,
        PropFountainWish,
        PropVending,
        PropHarvestFlower,
        PropHarvestMushroom,
        PropHarvestShell,
        PropHarvestGem,
        PropHarvestTree,
        PropToy,
        PropTent,
        PropBalloon,
        PropBalloonRide,
        PropLamp,
        PropFlagSign,
        PropBoat,
        PropBed,
        PropTrash,
        PropBarrel,
        YardPetCompanion,
        PropHomeSign,
        PropHomeFurniture,
        HomeMailbox,
        PropPianoGuide,
        PropArenaMode,
        PropSprintRaceStart,
        VehicleBoard,
        VehicleExit
    }

    public struct ScenePropSpot
    {
        public InteractKind Kind;
        public string Verb;
        public string Name;
        public Vector3 Pos;
        public float Radius;
        public float BeaconHeight;
        public int Param;
        public bool Minor;
        public Transform Visual;
        public Vector3 BaseScale;
        public Quaternion BaseRot;
        public float BounceTimer;
        public float NextRewardTime;
        public bool HideOnCooldown;
        public bool DimOnCooldown;
        public bool WasHidden;
        public bool ChestOpened;
        public float RockTimer;
        public float SeatYaw;
    }

    public struct InteractOption
    {
        public InteractKind Kind;
        public string Verb;
        public string TargetName;
        public Vector3 WorldPos;
        public int Param;
        public int PropToken;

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
                new PropSpot { Kind = InteractKind.PropWardrobeMirror, Verb = "使用", Name = "换装镜", Pos = new Vector3(-4.45f, 0f, 3.8f), Radius = 1.85f, BeaconHeight = 2.28f },
                new PropSpot { Kind = InteractKind.PropPetHouse, Verb = "领养", Name = "萌宠小屋", Pos = PartyWorldView.PetHousePos, Radius = 3.2f, BeaconHeight = 1.96f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "广场长椅", Pos = new Vector3(-5.8f, 0f, 3.6f), Radius = 2.4f },
                new PropSpot { Kind = InteractKind.PropBenchSit, Verb = "坐下", Name = "野餐桌", Pos = new Vector3(-6.2f, 0f, -8.8f), Radius = 2.5f },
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
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-49.08f, 0f, -14.56f), Radius = 2.5f },
                new PropSpot { Kind = InteractKind.PropBeachTowel, Verb = "休息", Name = "沙滩躺巾", Pos = new Vector3(-55.18f, 0f, -14.23f), Radius = 2.5f },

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

            // 0. 正在驾驶赛车 / 乘坐北岛观景热气球 / 坐在世界长椅或床铺上 -> 优先提供“下车/退出/起身”
            if (view.VehicleDriveActive)
                return new InteractOption { Kind = InteractKind.VehicleExit, Verb = "下车", TargetName = string.IsNullOrEmpty(view.ActiveVehicleName) ? "赛车" : view.ActiveVehicleName, WorldPos = myPos + Vector3.up * 1.1f };
            if (view.BalloonRideActive)
                return new InteractOption { Kind = InteractKind.LockstepStandUp, Verb = "退出", TargetName = "热气球观景", Param = 1, WorldPos = myPos + Vector3.up * 0.9f };
            if (view.WorldSeatActive)
                return new InteractOption { Kind = InteractKind.LockstepStandUp, Verb = "起身", TargetName = "休息座位", Param = 2, WorldPos = myPos + Vector3.up * 0.9f };

            // 1. 正在乘坐游乐设施 / 坐在椅子上 -> 起身 / 下车（滑梯与水滑梯自动滑到底离开，不显示起身按钮）
            if (me.State == PartyPlayerState.Riding)
            {
                if (me.Ride.Kind == RideKind.Slide || me.Ride.Kind == RideKind.WaterSlide) return default;
                bool isRide = me.Ride.Kind == RideKind.Coaster || me.Ride.Kind == RideKind.FerrisWheel;
                string rideName = me.Ride.Kind == RideKind.FerrisWheel ? "摩天轮" : (me.Ride.Kind == RideKind.Coaster ? "过山车" : (me.Ride.Kind == RideKind.Swing ? "秋千" : "座位"));
                return new InteractOption { Kind = InteractKind.LockstepStandUp, Verb = isRide ? "下车" : "起身", TargetName = rideName, WorldPos = myPos + Vector3.up * 0.9f };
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

            if (sim.Physics.IsInside(PartyParkLevel.FerrisBoardTrigger, client.PlayerId))
                return new InteractOption { Kind = InteractKind.LockstepGrab, Verb = "搭乘", TargetName = "摩天轮", WorldPos = new Vector3(53.0f, 1.2f, 24.4f) };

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

            // 4. 全部可交互场景物件（优先选择动态注册并绑定 3D 模型的物件；支持冷却隐藏与类别优先级）
            float bestDynPropScore = float.MaxValue;
            float bestSceneHorizSqr = float.MaxValue;
            bool bestSceneMinor = false;
            InteractOption bestSceneProp = default;
            int dynCount = view.InteractivePropCount;
            for (int i = 0; i < dynCount; i++)
            {
                ScenePropSpot s = view.GetInteractiveProp(i);
                if (s.HideOnCooldown && view.IsPropCoolingDown(i)) continue;
                if (Mathf.Abs(myPos.y - s.Pos.y) > 2.1f) continue;
                float dx = myPos.x - s.Pos.x, dz = myPos.z - s.Pos.z;
                float dSqr = dx * dx + dz * dz;
                if (dSqr > s.Radius * s.Radius) continue;
                float score = dSqr + PriorityPenalty(s.Kind, s.Minor);
                if (score < bestDynPropScore)
                {
                    bestDynPropScore = score;
                    bestSceneHorizSqr = dSqr;
                    bestSceneMinor = s.Minor;
                    string verb = s.Verb;
                    if (s.Kind == InteractKind.HomeMailbox && PartySettings.Quests.ClaimableCount > 0)
                        verb = "领奖(" + PartySettings.Quests.ClaimableCount + ")";
                    else if (s.Kind == InteractKind.PropChest && view.IsPropCoolingDown(i))
                        verb = "看看";
                    bestSceneProp = new InteractOption
                    {
                        Kind = s.Kind,
                        Verb = verb,
                        TargetName = s.Name,
                        WorldPos = s.Pos + Vector3.up * (s.BeaconHeight > 0f ? s.BeaconHeight : 1.25f),
                        Param = s.Param,
                        PropToken = i + 1
                    };
                }
            }
            if (bestSceneProp.Valid && (bestSceneProp.Kind == InteractKind.PropPetHouse || bestSceneProp.Kind == InteractKind.PropWardrobeMirror || bestSceneProp.Kind == InteractKind.PropSprintRaceStart))
                return bestSceneProp;
            if (view.TryFindNearestBoardableVehicle(myPos, out int vehIdx, out PartyVehicleController vehCtrl))
            {
                return new InteractOption
                {
                    Kind = InteractKind.VehicleBoard,
                    Verb = "驾驶",
                    TargetName = vehCtrl.Spec.DisplayName,
                    Param = vehIdx,
                    WorldPos = vehCtrl.InteractWorldPos
                };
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
            // 4b. 6 号梦幻家园室内外 DIY 家具（优先于次要庭院花草，且距离相近或更近时优先展示家具互动）
            if (view.TryFindNearestHomeFurniture(myPos, out PartyWorldView.HomeFurnitureOption homeOpt))
            {
                float hdx = myPos.x - homeOpt.WorldPos.x, hdz = myPos.z - homeOpt.WorldPos.z;
                float homeHorizSqr = hdx * hdx + hdz * hdz;
                if (!bestSceneProp.Valid || bestSceneMinor || homeHorizSqr <= bestSceneHorizSqr + 0.35f)
                {
                    return new InteractOption
                    {
                        Kind = InteractKind.PropHomeFurniture,
                        Verb = homeOpt.Verb,
                        TargetName = homeOpt.Name,
                        WorldPos = homeOpt.WorldPos,
                        Param = homeOpt.Uid
                    };
                }
            }
            if (bestSceneProp.Valid) return bestSceneProp;

            // 4a. 兜底静态表（若场景某些未绑定动态 Visual 的测试场景调用）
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

            // 5. 萌宠院子里散步的小动物：按 F 摸摸头
            if (view.TryFindNearestYardPet(myPos, out Vector3 yardPetPos, out string yardPetName, out int yardIndex))
            {
                return new InteractOption
                {
                    Kind = InteractKind.YardPetCompanion,
                    Verb = "摸摸",
                    TargetName = yardPetName,
                    WorldPos = yardPetPos + Vector3.up * 0.85f,
                    Param = yardIndex
                };
            }

            // 6. 身边跟随的小宠物：按 F 摸摸头冒爱心（赛道竞速期间隐藏免抢占交互栏）
            if (!view.SprintRaceRunning && view.TryGetPetPosition(client.PlayerId, out Vector3 petPos) && Mathf.Abs(petPos.y - myPos.y) <= 1.6f)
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
            if (opt.PropToken > 0) view.TriggerPropVisual(opt.PropToken - 1);
            int dynIdx = opt.PropToken - 1;
            string staticKey = opt.Kind + ":" + Mathf.RoundToInt(opt.WorldPos.x * 10f) + ":" + Mathf.RoundToInt(opt.WorldPos.z * 10f);
            switch (opt.Kind)
            {
                case InteractKind.LockstepGrab:
                    input?.QueueButton(PartyInput.Grab);
                    break;
                case InteractKind.LockstepStandUp:
                    if (view.BalloonRideActive)
                    {
                        view.StopBalloonScenicRide();
                        view.PlayUi("click");
                        hud?.Toast("结束了热气球观景之旅~");
                    }
                    else if (view.WorldSeatActive)
                    {
                        view.ClearWorldSeat();
                        view.PlayUi("click");
                        hud?.Toast("站起身伸了个懒腰~");
                    }
                    else
                    {
                        input?.QueueButton(PartyInput.Jump);
                    }
                    break;
                case InteractKind.PropArcade:
                    view.PlayUi("open");
                    hud?.OpenArcade();
                    break;
                case InteractKind.HomeMailbox:
                    view.PlayUi("open");
                    hud?.OpenMailbox();
                    break;
                case InteractKind.PropBenchSit:
                case InteractKind.PropBeachTowel:
                case InteractKind.PropBed:
                    ExecuteWorldSeat(opt, dynIdx, view, hud);
                    break;
                case InteractKind.PropChest:
                    view.PlayUi("start");
                    view.Fx.Coin(opt.WorldPos + Vector3.up * 0.4f);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropChest, opt.WorldPos);
                    bool chestPaid = dynIdx >= 0 ? view.TryConsumePropReward(dynIdx, 20f) : view.TryConsumeStaticReward(staticKey, 20f);
                    if (chestPaid)
                    {
                        if (dynIdx >= 0) view.MarkChestOpened(dynIdx);
                        view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.4f);
                        PartySettings.AddWalletCoins(10);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 10);
                        hud?.Toast("打开海岛宝箱！发现闪亮金币 +10！");
                    }
                    else
                    {
                        int waitSec = dynIdx >= 0 ? Mathf.CeilToInt(view.GetPropCooldownRemaining(dynIdx)) : 10;
                        hud?.Toast("宝箱已经被拿空啦，" + Mathf.Max(1, waitSec) + " 秒后重新装满宝藏~");
                    }
                    break;
                case InteractKind.PropLighthouse:
                    view.PlayUi("start");
                    view.PulseLighthouseBeacon();
                    view.Fx.Respawn(opt.WorldPos + Vector3.up * 3.1f);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropLighthouse, opt.WorldPos);
                    hud?.Toast("点亮观景灯塔！金色探照灯塔束已巡航");
                    break;
                case InteractKind.PropTicketOffice:
                    view.PlayUi("coin");
                    view.Fx.Coin(opt.WorldPos + Vector3.up * 0.5f);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropTicketOffice, opt.WorldPos);
                    input?.QueueEmote(1);
                    if (view.TryConsumeStaticReward(staticKey, 12f))
                    {
                        PartySettings.AddWalletCoins(3);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 3);
                        hud?.Toast("领取嘉年华纪念通行证！附赠零花钱 +3 金币");
                    }
                    else
                    {
                        hud?.Toast("领取嘉年华纪念通行证！");
                    }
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
                case InteractKind.PropMallShop:
                    view.PlayUi("click");
                    hud?.OpenShopTab(0, opt.Param);
                    break;
                case InteractKind.PropMallSell:
                    view.PlayUi("coin");
                    hud?.OpenShopTab(1, 0);
                    break;
                case InteractKind.PropFountainWish:
                {
                    Vector3 fountainPos = opt.WorldPos - Vector3.up * 0.25f;
                    view.PlayWishingCoinArc(fountainPos);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropFountainWish, fountainPos);
                    PartySettings.RecordQuestProgress(6, 1);
                    if (view.TryConsumePropReward(dynIdx, 12f))
                    {
                        PartySettings.AddWalletCoins(8);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 8);
                        hud?.Toast("向许愿喷泉抛下一枚金币，愿望一定会实现！(+8 金币)");
                    }
                    else
                    {
                        hud?.Toast("金币落入清澈喷泉激起水花，愿你天天开心~");
                    }
                    break;
                }
                case InteractKind.PropVending:
                    view.PlayUi("coin");
                    if (PartySettings.Wallet.Coins >= 10)
                    {
                        int chosenId = 1 + (Mathf.Abs(Mathf.RoundToInt(Time.time * 3f + opt.WorldPos.x)) % 8);
                        PartySettings.AddWalletCoins(-10);
                        PartySettings.AddBagItem(chosenId, 1);
                        view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.35f);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropVending, opt.WorldPos);
                        string itemName = PartyShop.TryGetItem(chosenId, out ShopItemDef def) ? def.Name : "小零食";
                        hud?.Toast("从售货机买到 " + itemName + "！");
                    }
                    else if (view.TryConsumePropReward(dynIdx, 15f))
                    {
                        PartySettings.AddBagItem(1, 1);
                        view.Fx.Hearts(opt.WorldPos + Vector3.up * 0.35f, 6);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropVending, opt.WorldPos);
                        hud?.Toast("售货机送你一份免费试吃小甜点！");
                    }
                    else
                    {
                        hud?.Toast("金币不足 10，去采花或卖宝藏赚金币吧！");
                    }
                    break;
                case InteractKind.PropHarvestFlower:
                    if (view.TryConsumePropReward(dynIdx, 14f))
                    {
                        PartySettings.AddBagItem(17, 1);
                        PartySettings.RecordQuestProgress(1, 1);
                        view.PlayUi("coin");
                        view.Fx.Hearts(opt.WorldPos + Vector3.up * 0.25f, 6);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHarvestFlower, opt.WorldPos);
                        hud?.Toast("采到 阳光小花 ×1！去南岛商场可以卖金币！");
                    }
                    else
                    {
                        view.PlayUi("click");
                        hud?.Toast("刚采过啦，过一会儿还会长出来~");
                    }
                    break;
                case InteractKind.PropHarvestMushroom:
                    if (view.TryConsumePropReward(dynIdx, 14f))
                    {
                        PartySettings.AddBagItem(18, 1);
                        PartySettings.RecordQuestProgress(1, 1);
                        view.PlayUi("coin");
                        view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.25f);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHarvestMushroom, opt.WorldPos);
                        hud?.Toast("采到 森林小蘑菇 ×1！去南岛商场可以卖金币！");
                    }
                    else
                    {
                        view.PlayUi("click");
                        hud?.Toast("刚采过啦，过一会儿还会长出来~");
                    }
                    break;
                case InteractKind.PropHarvestShell:
                    if (view.TryConsumePropReward(dynIdx, 14f))
                    {
                        PartySettings.AddBagItem(19, 1);
                        PartySettings.RecordQuestProgress(1, 1);
                        view.PlayUi("coin");
                        view.Fx.WaterSplash(opt.WorldPos + Vector3.up * 0.2f, 8);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHarvestShell, opt.WorldPos);
                        hud?.Toast("捡到 海边彩虹贝壳 ×1！去南岛商场可以卖金币！");
                    }
                    else
                    {
                        view.PlayUi("click");
                        hud?.Toast("刚捡过啦，潮水还会再带来新贝壳~");
                    }
                    break;
                case InteractKind.PropHarvestGem:
                    if (view.TryConsumePropReward(dynIdx, 14f))
                    {
                        PartySettings.AddBagItem(20, 1);
                        PartySettings.RecordQuestProgress(1, 1);
                        view.PlayUi("coin");
                        view.Fx.Coin(opt.WorldPos + Vector3.up * 0.35f);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHarvestGem, opt.WorldPos);
                        hud?.Toast("发现 闪亮海岛宝石 ×1！去南岛商场可以卖高价！");
                    }
                    else
                    {
                        view.PlayUi("click");
                        hud?.Toast("刚采集过啦，过一会儿还会闪亮出现~");
                    }
                    break;
                case InteractKind.PropHarvestTree:
                    if (view.TryConsumePropReward(dynIdx, 12f))
                    {
                        PartySettings.AddWalletCoins(4);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 4);
                        view.PlayUi("coin");
                        view.Fx.Coin(opt.WorldPos + Vector3.up * 0.45f);
                        view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.45f);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHarvestTree, opt.WorldPos);
                        hud?.Toast("摇一摇大树，掉下闪亮金币 +4！");
                    }
                    else
                    {
                        view.PlayUi("click");
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHarvestTree, opt.WorldPos);
                        hud?.Toast("大树沙沙作响，树叶真凉快~");
                    }
                    break;
                case InteractKind.PropToy:
                    view.PlayUi("start");
                    view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.35f);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropToy, opt.WorldPos);
                    input?.QueueEmote(1);
                    hud?.Toast("玩了一下 " + opt.TargetName + "，叮咚真有趣！");
                    break;
                case InteractKind.PropTent:
                    view.PlayUi("start");
                    view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.45f);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropTent, opt.WorldPos);
                    if (view.TryConsumePropReward(dynIdx, 15f))
                    {
                        PartySettings.AddWalletCoins(3);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 3);
                        hud?.Toast("参观 " + opt.TargetName + "，收到小礼物 +3 金币！");
                    }
                    else
                    {
                        hud?.Toast("欢快的 " + opt.TargetName + " 正在举办派对~");
                    }
                    break;
                case InteractKind.PropBalloon:
                    view.PlayUi("coin");
                    view.Fx.Confetti(opt.WorldPos + Vector3.up * 0.3f);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropBalloon, opt.WorldPos);
                    hud?.Toast("拍了拍 " + opt.TargetName + "，气球欢快跳起来啦！");
                    break;
                case InteractKind.PropBalloonRide:
                    view.PlayUi("start");
                    PartySettings.RecordQuestProgress(6, 1);
                    Vector3 anchor = dynIdx >= 0 ? view.GetInteractiveProp(dynIdx).Pos : opt.WorldPos;
                    view.StartBalloonScenicRide(anchor);
                    hud?.Toast("乘坐天空热气球升空俯瞰六岛美景！(按 F 或稍候自动落地)");
                    break;
                case InteractKind.PropLamp:
                {
                    view.PlayUi("click");
                    Vector3 lampBase = dynIdx >= 0 ? view.GetInteractiveProp(dynIdx).Pos : opt.WorldPos;
                    bool lit = view.ToggleLampNear(lampBase);
                    if (lit) view.Fx.Respawn(lampBase + Vector3.up * 2.2f);
                    view.SendWorldAction(PartyWorldActionKind.LampSet, lit ? 1 : 0, lampBase);
                    hud?.Toast(lit ? ("打开了 " + opt.TargetName + "，暖光照亮小路啦！") : ("熄灭了 " + opt.TargetName + " 的灯光"));
                    break;
                }
                case InteractKind.PropFlagSign:
                    view.PlayUi("click");
                    hud?.Toast("路标提示：" + opt.TargetName);
                    break;
                case InteractKind.PropBoat:
                    view.PlayUi("start");
                    if (dynIdx >= 0) view.TriggerBoatRock(dynIdx);
                    view.Fx.WaterSplash(opt.WorldPos + Vector3.down * 0.1f, 14);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropBoat, opt.WorldPos);
                    hud?.Toast("呜——" + opt.TargetName + "拉响汽笛摇晃起航啦！");
                    break;
                case InteractKind.PropTrash:
                    if (view.TryConsumePropReward(dynIdx, 15f))
                    {
                        PartySettings.AddWalletCoins(3);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 3);
                        view.PlayUi("coin");
                        view.Fx.Coin(opt.WorldPos + Vector3.up * 0.35f);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropTrash, opt.WorldPos);
                        hud?.Toast("把小岛打扫干干净净！获得环保奖励 +3 金币");
                    }
                    else
                    {
                        view.PlayUi("click");
                        hud?.Toast("垃圾桶已经很整洁啦！");
                    }
                    break;
                case InteractKind.PropBarrel:
                    if (view.TryConsumePropReward(dynIdx, 15f))
                    {
                        PartySettings.AddWalletCoins(5);
                        hud?.SpawnCoinRewardEffect(opt.WorldPos, 5);
                        view.PlayUi("coin");
                        view.Fx.Coin(opt.WorldPos + Vector3.up * 0.35f);
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropBarrel, opt.WorldPos);
                        hud?.Toast("打开木桶发现惊喜金币 +5！");
                    }
                    else
                    {
                        view.PlayUi("click");
                        view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropBarrel, opt.WorldPos);
                        hud?.Toast("咚咚咚，空木桶敲起来像小鼓！");
                    }
                    break;
                case InteractKind.YardPetCompanion:
                    view.PlayUi("coin");
                    view.TriggerYardPetBounce(opt.Param);
                    view.SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.YardPetCompanion, opt.WorldPos);
                    hud?.Toast("摸了摸 " + opt.TargetName + "，它开心地摇尾巴啦！");
                    break;
                case InteractKind.PropHomeSign:
                    view.PlayUi("open");
                    hud?.ShowHome(true);
                    break;
                case InteractKind.PropHomeFurniture:
                    view.InteractHomeFurniture(opt.Param, input, hud);
                    break;
                case InteractKind.PropPianoGuide:
                    view.TogglePianoGuide(hud);
                    break;
                case InteractKind.PropArenaMode:
                    if (view.Client != null && view.Client.Sim.Phase != PartyGamePhase.Idle)
                    {
                        view.PlayUi("click");
                        hud?.Toast("比赛进行中，本局结束后即可切换玩法！");
                    }
                    else
                    {
                        input?.QueueButton(PartyInput.SwitchMode, 0.12f);
                        view.PlayUi("click");
                    }
                    break;
                case InteractKind.PropSprintRaceStart:
                    view.StartSprintRace(true, hud);
                    break;
                case InteractKind.VehicleBoard:
                    view.EnterVehicle(opt.Param, hud);
                    break;
                case InteractKind.VehicleExit:
                    view.ExitVehicle(hud);
                    break;
            }
        }

        static float PriorityPenalty(InteractKind kind, bool minor)
        {
            if (minor) return 1.25f;
            switch (kind)
            {
                case InteractKind.PropArcade:
                case InteractKind.HomeMailbox:
                case InteractKind.PropWardrobeMirror:
                case InteractKind.PropPetHouse:
                case InteractKind.PropHomeSign:
                case InteractKind.PropMallShop:
                case InteractKind.PropMallSell:
                case InteractKind.PropPianoGuide:
                case InteractKind.PropArenaMode:
                case InteractKind.PropSprintRaceStart:
                case InteractKind.VehicleBoard:
                    return -0.65f;
                case InteractKind.PropChest:
                case InteractKind.PropBalloonRide:
                case InteractKind.PropFountainWish:
                case InteractKind.PropVending:
                case InteractKind.PropLighthouse:
                case InteractKind.PropTicketOffice:
                    return -0.25f;
                case InteractKind.PropBenchSit:
                case InteractKind.PropBeachTowel:
                case InteractKind.PropBed:
                    return 0.15f;
                default:
                    return 0f;
            }
        }

        static void ExecuteWorldSeat(InteractOption opt, int dynIdx, PartyWorldView view, PartyHud hud)
        {
            Vector3 basePos = dynIdx >= 0 ? view.GetInteractiveProp(dynIdx).Pos : new Vector3(opt.WorldPos.x, Mathf.Max(0f, opt.WorldPos.y - 0.8f), opt.WorldPos.z);
            float yaw = dynIdx >= 0 ? view.GetInteractiveProp(dynIdx).SeatYaw : 0f;
            int param = dynIdx >= 0 ? view.GetInteractiveProp(dynIdx).Param : opt.Param;
            bool lieDown = opt.Kind == InteractKind.PropBeachTowel || opt.Kind == InteractKind.PropBed || param == 1 || param == 2;

            Vector3 seatPos = basePos;
            float seatYaw = yaw;
            if (opt.Kind == InteractKind.PropBed)
            {
                seatPos = basePos + new Vector3(0f, 0.44f, 0f);
            }
            else if (param == 1)
            {
                seatPos = basePos + new Vector3(0f, 0.05f, 0f);
            }
            else if (param == 2)
            {
                seatPos = basePos + new Vector3(0f, 0.36f, 0f);
            }
            else if (param == 10 || opt.TargetName.Contains("野餐"))
            {
                Vector3 localZ = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float side = 1f;
                if (view.TryGetLocalActorPosition(out Vector3 lp))
                    side = Vector3.Dot(lp - basePos, localZ) >= 0f ? 1f : -1f;
                seatPos = basePos + localZ * (0.64f * side) + new Vector3(0f, 0.38f, 0f);
                seatYaw = side > 0f ? yaw + 180f : yaw;
            }
            else
            {
                seatPos = basePos + new Vector3(0f, 0.36f, 0f);
            }

            int seatKey = -1000 - Mathf.Max(0, dynIdx);
            view.EnterWorldSeat(seatKey, seatPos, seatYaw, basePos.y, lieDown);
            PartySettings.RecordQuestProgress(6, 1);
            string toast = opt.Kind == InteractKind.PropBed ? "躺上软绵绵的小床休息一会~" : (lieDown ? "躺在阳光下吹吹海风真惬意~" : "舒舒服服地坐下来休息一下~");
            hud?.Toast(toast + " (移动或按 F 起身)");
        }
    }
}
