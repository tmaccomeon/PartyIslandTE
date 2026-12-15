using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 南侧“阳光商场岛”视觉搭建（5 号岛，南桥直连主城）：
    /// 1. 迎宾蓝拱门、双语指路牌与迎宾气球束；
    /// 2. 4 座可进入/可买卖的特色商场建筑与门前柜台/招牌：
    ///    甜甜甜品屋、奇趣玩具城、梦幻精品馆、萌宠零食与收购站；
    /// 3. 中央许愿喷泉（带金色雕像与水花特效）、南岸萌趣百货大楼地标、售货机与休闲广场。
    /// 所有主建筑/柜台/喷泉/桌椅的碰撞严格对应 PartyArchipelagoLevel.AddMallColliders。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        Transform southMallRoot;

        void BuildSouthMallIsland()
        {
            southMallRoot = new GameObject("SouthMall").transform;
            southMallRoot.SetParent(root, false);

            // 主城南岸桥头路牌（指引过南桥去商场买东西/卖宝藏）
            Transform southSign = SpawnMallSignPost(new Vector3(-4.1f, 0f, -11.4f), -18f, "↓ 阳光商场岛", "买卖玩具·零食·收宝藏", "coral");
            RegisterInteractiveProp(InteractKind.PropFlagSign, "看路牌", "南桥路牌", new Vector3(-4.1f, 0f, -11.4f), southSign, 2.5f, 2.35f);

            // 南桥迎宾蓝拱门与欢迎牌、双色迎宾气球束（x=-1.25 对齐桥中心，门洞宽敞无遮挡）
            Transform mallArch = SpawnFit("opt_arch_blue", new Vector3(-1.25f, 0f, -21.0f), 0f, new Vector3(4.6f, 4.3f, 1.5f));
            if (mallArch != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "阳光商场拱门", new Vector3(-1.25f, 0f, -21.0f), mallArch, 3.6f, 3.1f);
            Transform welSign = SpawnFit("opt_welcomesign", new Vector3(1.85f, 0f, -22.2f), -12f, new Vector3(1.4f, 1.9f, 0.9f));
            if (welSign != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "欢迎来到阳光商场岛", new Vector3(1.85f, 0f, -22.2f), welSign, 2.4f, 1.9f);
            Transform mallBalL = SpawnFit("prop_balloons_pink", new Vector3(-4.1f, 0f, -21.3f), 15f, new Vector3(1.1f, 2.1f, 1.1f));
            if (mallBalL != null)
            {
                TrackBalloon(mallBalL);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "迎宾粉色气球", new Vector3(-4.1f, 0f, -21.3f), mallBalL, 2.3f, 2.0f);
            }
            Transform mallBalR = SpawnFit("prop_balloons_blue", new Vector3(2.05f, 0f, -21.3f), -15f, new Vector3(1.1f, 2.1f, 1.1f));
            if (mallBalR != null)
            {
                TrackBalloon(mallBalR);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "迎宾蓝色气球", new Vector3(2.05f, 0f, -21.3f), mallBalR, 2.3f, 2.0f);
            }

            // 阳光商场石板大道与中央大厅地坪（分层抬高，边界互留 2cm，零共面闪烁）
            Decal("mall-promenade", -3.2f, -24.55f, 0.7f, -20.02f, "path");
            Decal("mall-courtyard", -15.5f, -45.5f, 15.5f, -24.57f, "path");
            Decal("mall-plaza-diamond", -5.5f, -37.2f, 5.5f, -30.8f, "stone_top", 0.025f);
            Decal("mall-path-south", -2.2f, -46.2f, 2.2f, -45.52f, "stone_top", 0.020f);

            // 中央许愿喷泉与金色雕像（位于中心 (0, -34)）
            SpawnMallFountain(new Vector3(0f, 0f, -34.0f));
            RegisterInteractiveProp(InteractKind.PropFountainWish, "许愿", "阳光许愿喷泉", new Vector3(0f, 0f, -34.0f), null, 3.8f, 3.1f);

            // ---- 1号店：甜甜甜品屋（西北角）----
            if (SpawnFit("opt_foodbuildingtier3", new Vector3(-12.5f, 0f, -26.0f), 180f, new Vector3(5.8f, 3.8f, 3.8f)) == null)
                SpawnFit("opt_foodbuildingtier2", new Vector3(-12.5f, 0f, -26.0f), 180f, new Vector3(5.8f, 3.6f, 3.8f));
            Transform stallSweet = SpawnMallCounter("counter-sweet", new Vector3(-12.5f, 0f, -29.8f), 180f, "coral", "gold");
            SpawnFit("opt_candycane", new Vector3(-13.8f, 0f, -29.6f), 20f, new Vector3(0.55f, 1.35f, 0.55f));
            SpawnFit("opt_cup", new Vector3(-12.0f, 1.05f, -29.8f), 0f, new Vector3(0.32f, 0.38f, 0.32f));
            RegisterInteractiveProp(InteractKind.PropMallShop, "逛店", "甜甜甜品屋", new Vector3(-12.5f, 0f, -30.75f), stallSweet, 3.4f, 1.80f, 1);
            SpawnMallShopSign(new Vector3(-12.5f, 2.66f, -29.8f), 0f, "甜甜甜品屋", "草莓蛋糕·奶茶·冰淇淋", "coral");
            Transform sweetBal = SpawnFit("prop_balloons_pink", new Vector3(-10.1f, 0f, -29.8f), -10f, new Vector3(0.95f, 1.85f, 0.95f));
            if (sweetBal != null)
            {
                TrackBalloon(sweetBal);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "甜品屋气球", new Vector3(-10.1f, 0f, -29.8f), sweetBal, 2.2f, 1.85f);
            }

            // ---- 2号店：奇趣玩具城（东北角）----
            if (SpawnFit("opt_emotestickershop", new Vector3(12.5f, 0f, -26.0f), 180f, new Vector3(5.8f, 3.8f, 3.8f)) == null)
                SpawnFit("opt_sm_studentunionexteriortier1", new Vector3(12.5f, 0f, -26.0f), 180f, new Vector3(5.8f, 3.8f, 3.8f));
            Transform stallToy = SpawnMallCounter("counter-toy", new Vector3(12.5f, 0f, -29.8f), 180f, "gold", "coral");
            RegisterInteractiveProp(InteractKind.PropMallShop, "逛店", "奇趣玩具城", new Vector3(12.5f, 0f, -30.75f), stallToy, 3.4f, 1.80f, 2);
            SpawnMallShopSign(new Vector3(12.5f, 2.66f, -29.8f), 0f, "奇趣玩具城", "彩色魔方·泡泡机·烟花", "gold");
            Transform toyRubiks = SpawnFit("opt_prop_5_toys_rubiks", new Vector3(10.2f, 0f, -29.8f), 25f, new Vector3(0.9f, 0.9f, 0.9f));
            if (toyRubiks != null) RegisterInteractiveProp(InteractKind.PropToy, "玩一玩", "彩色大魔方", new Vector3(10.2f, 0f, -29.8f), toyRubiks, 2.2f, 1.2f);
            Transform toySoccer = SpawnFit("opt_prop_5_toys_soccerball", new Vector3(14.8f, 0f, -29.8f), 0f, new Vector3(0.85f, 0.85f, 0.85f));
            if (toySoccer != null) RegisterInteractiveProp(InteractKind.PropToy, "踢一踢", "派对彩虹球", new Vector3(14.8f, 0f, -29.8f), toySoccer, 2.2f, 1.15f);
            Transform toyPile = SpawnFit("opt_prop_5_toys_unorganizedpile", new Vector3(14.6f, 0f, -27.2f), -30f, new Vector3(1.2f, 0.7f, 1.2f));
            if (toyPile != null) RegisterInteractiveProp(InteractKind.PropToy, "玩一玩", "积木玩具堆", new Vector3(14.6f, 0f, -27.2f), toyPile, 2.3f, 1.1f);
            Transform toyHammer = SpawnFit("opt_hammerinflatable", new Vector3(10.2f, 0f, -27.2f), 20f, new Vector3(0.85f, 1.2f, 0.85f));
            if (toyHammer != null) RegisterInteractiveProp(InteractKind.PropToy, "挥一挥", "充气小锤子", new Vector3(10.2f, 0f, -27.2f), toyHammer, 2.2f, 1.3f);

            // ---- 3号店：梦幻精品馆（西南角）----
            if (SpawnFit("opt_clothingshop", new Vector3(-12.5f, 0f, -42.75f), 0f, new Vector3(5.8f, 3.9f, 4.2f)) == null)
                SpawnFit("opt_sm_salonexteriortier1", new Vector3(-12.5f, 0f, -42.75f), 0f, new Vector3(5.8f, 3.8f, 4.2f));
            Transform stallGift = SpawnMallCounter("counter-gift", new Vector3(-12.5f, 0f, -38.8f), 0f, "mint", "coral");
            RegisterInteractiveProp(InteractKind.PropMallShop, "逛店", "梦幻精品馆", new Vector3(-12.5f, 0f, -37.85f), stallGift, 3.4f, 1.80f, 4);
            SpawnMallShopSign(new Vector3(-12.5f, 2.66f, -38.8f), 180f, "梦幻精品馆", "星星许愿瓶·水晶音乐盒", "mint");

            // ---- 4号店：萌宠零食与高价收购站（东南角）----
            SpawnFit("opt_foodbuildingtier1", new Vector3(12.5f, 0f, -42.75f), 0f, new Vector3(5.8f, 3.6f, 4.2f));
            Transform stallPetSell = SpawnMallCounter("counter-pet", new Vector3(12.5f, 0f, -38.8f), 0f, "gold", "mint");
            RegisterInteractiveProp(InteractKind.PropMallSell, "买卖", "萌宠屋·收宝站", new Vector3(12.5f, 0f, -37.85f), stallPetSell, 3.4f, 1.80f, 1);
            SpawnMallShopSign(new Vector3(12.5f, 2.66f, -38.8f), 180f, "萌宠屋·收宝站", "宠物零食 & 卖花卖宝藏!", "gold");
            Transform petShopBal = SpawnFit("prop_balloons_blue", new Vector3(10.1f, 0f, -38.8f), 12f, new Vector3(0.95f, 1.85f, 0.95f));
            if (petShopBal != null)
            {
                TrackBalloon(petShopBal);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "收宝站气球", new Vector3(10.1f, 0f, -38.8f), petShopBal, 2.2f, 1.85f);
            }

            // ---- 南岸萌趣百货大楼地标 & 庆典气球柱 ----
            Transform grandMall = SpawnFit("opt_sm_libraryexteriortier1", new Vector3(0f, 0f, -48.7f), 0f, new Vector3(14.5f, 4.8f, 4.8f));
            RegisterInteractiveProp(InteractKind.PropMallShop, "逛商场", "阳光百货商场", new Vector3(0f, 0f, -46.0f), grandMall, 4.2f, 2.2f, 0);
            SpawnMallShopSign(new Vector3(0f, 3.05f, -46.2f), 180f, "阳光萌趣百货商场", "欢迎选购或出售海岛宝藏", "coral");
            Transform mallBanner1 = SpawnFit("prop_balloons_pink", new Vector3(-8.4f, 0f, -47.0f), 15f, new Vector3(1.25f, 2.4f, 1.25f));
            if (mallBanner1 != null)
            {
                TrackBalloon(mallBanner1);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "商场庆典气球", new Vector3(-8.4f, 0f, -47.0f), mallBanner1, 2.4f, 2.2f);
            }
            Transform mallBanner2 = SpawnFit("prop_balloons_blue", new Vector3(8.4f, 0f, -47.0f), -15f, new Vector3(1.25f, 2.4f, 1.25f));
            if (mallBanner2 != null)
            {
                TrackBalloon(mallBanner2);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "商场庆典气球", new Vector3(8.4f, 0f, -47.0f), mallBanner2, 2.4f, 2.2f);
            }

            // ---- 萌趣糖果饮品自动售货机（360°双面橱窗，亮眼可交互）、广场长椅、路灯、花树点缀 ----
            Transform vendL = SpawnCuteVendingMachine("vend-left", new Vector3(-7.2f, 0f, -33.5f), 25f, "coral");
            RegisterInteractiveProp(InteractKind.PropVending, "购买", "自动售货机", new Vector3(-7.2f, 0f, -33.5f), vendL, 2.6f, 2.2f);
            Transform vendR = SpawnCuteVendingMachine("vend-right", new Vector3(7.2f, 0f, -33.5f), -25f, "mint");
            RegisterInteractiveProp(InteractKind.PropVending, "购买", "自动售货机", new Vector3(7.2f, 0f, -33.5f), vendR, 2.6f, 2.2f);
            Transform benchL = SpawnFit("opt_bench", new Vector3(-4.5f, 0f, -25.8f), 0f, new Vector3(1.6f, 0.95f, 0.8f));
            RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "商场长椅", new Vector3(-4.5f, 0f, -25.8f), benchL, 2.3f, 1.1f);
            Transform benchR = SpawnFit("opt_bench", new Vector3(2.9f, 0f, -25.8f), 0f, new Vector3(1.6f, 0.95f, 0.8f));
            RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "商场长椅", new Vector3(2.9f, 0f, -25.8f), benchR, 2.3f, 1.1f);

            Vector4[] mallLamps =
            {
                new Vector4(-5.5f, 0f, -25.8f, 0f),
                new Vector4(4.2f, 0f, -25.8f, 0f),
                new Vector4(-6.8f, 0f, -39.5f, 180f),
                new Vector4(6.8f, 0f, -39.5f, 180f)
            };
            for (int i = 0; i < mallLamps.Length; i++)
            {
                var lp = new Vector3(mallLamps[i].x, mallLamps[i].y, mallLamps[i].z);
                Transform lamp = SpawnFit("opt_sm_lamppost", lp, mallLamps[i].w, new Vector3(0.65f, 2.5f, 0.65f));
                if (lamp != null) RegisterInteractiveProp(InteractKind.PropLamp, "开关灯", "商场路灯", lp, lamp, 2.3f, 2.72f);
            }

            Vector2[] cornerTrees = { new Vector2(-19f, -24f), new Vector2(19f, -24f), new Vector2(-19f, -48f), new Vector2(19f, -48f) };
            for (int i = 0; i < cornerTrees.Length; i++)
            {
                var tp = new Vector3(cornerTrees[i].x, 0f, cornerTrees[i].y);
                Transform tree = SpawnFit(i % 2 == 0 ? "opt_campustrees" : "opt_tree01", tp, i * 55f, new Vector3(2.4f, 3.2f, 2.4f));
                if (tree != null)
                {
                    TrackTree(tree);
                    ApplyFoliageWind(tree, 0.085f, 1.6f);
                    RegisterInteractiveProp(InteractKind.PropHarvestTree, "摇树", "商场景观树", tp, tree, 2.8f, 2.6f);
                }
            }

            Vector3[] mallFlora =
            {
                new Vector3(-7.6f, 0f, -22.8f), new Vector3(6.2f, 0f, -22.8f),
                new Vector3(-17.8f, 0f, -31.5f), new Vector3(17.8f, 0f, -29.6f),
                new Vector3(-17.8f, 0f, -36.5f), new Vector3(17.8f, 0f, -38.4f),
                new Vector3(-8.8f, 0f, -44.2f), new Vector3(8.8f, 0f, -44.2f)
            };
            for (int i = 0; i < mallFlora.Length; i++)
            {
                Transform flora = SpawnFit(i % 3 == 0 ? "opt_autumn_mushroom_01" : (i % 2 == 0 ? "opt_autumn_flower_01" : "opt_autumn_flower_02"),
                    mallFlora[i], i * 42f, new Vector3(1.1f, 0.72f, 1.1f));
                bool isMushroom = i % 3 == 0;
                if (flora != null)
                    RegisterInteractiveProp(isMushroom ? InteractKind.PropHarvestMushroom : InteractKind.PropHarvestFlower,
                        "采摘", isMushroom ? "森林小蘑菇" : "阳光小花", mallFlora[i], flora, 2.3f, 0.95f);
            }

            // 南岛东西岸边的可拾取贝壳与海岛宝石点
            Vector3 shoreW = new Vector3(-19.5f, 0f, -34.0f);
            Transform mallShellTr = SpawnFit("opt_shell", shoreW, 28f, new Vector3(0.68f, 0.38f, 0.68f));
            if (mallShellTr != null) mallShellTr.SetParent(southMallRoot, true);
            else
            {
                GameObject mallShell = MeshObject("mall-shore-shell", ParkMeshes.RoundedBox(new Vector3(0.56f, 0.22f, 0.48f), 0.09f), shoreW + Vector3.up * 0.11f, "coral", false);
                mallShell.transform.SetParent(southMallRoot, true);
                mallShellTr = mallShell.transform;
            }
            RegisterInteractiveProp(InteractKind.PropHarvestShell, "捡起", "海边彩虹贝壳", shoreW, mallShellTr, 2.5f, 0.95f);

            Vector3 shoreE = new Vector3(19.5f, 0f, -29.2f);
            Transform mallGem = Spawn("jewel", shoreE + Vector3.up * 0.35f, 25f, 1.6f);
            RegisterInteractiveProp(InteractKind.PropHarvestGem, "采集", "闪亮海岛宝石", shoreE, mallGem, 2.5f, 1.2f);

            Transform homeBridgeSign = SpawnMallSignPost(new Vector3(20.6f, 0f, -30.5f), -32f, "→ 梦幻家园岛", "DIY 专属童话小屋与庭院", "mint");
            RegisterInteractiveProp(InteractKind.PropFlagSign, "看路牌", "通往梦幻家园的花园木桥", new Vector3(20.6f, 0f, -30.5f), homeBridgeSign, 2.6f, 2.35f);
        }

        void SpawnMallFountain(Vector3 pos)
        {
            var holder = new GameObject("mall-wishing-fountain").transform;
            holder.SetParent(southMallRoot, false);
            holder.localPosition = pos;

            // 镂空水池底座 + 四面矮石池壁，保证通透水池水面与金色许愿雕像不被实心方块遮挡
            var floor = MeshObject("fountain-floor", ParkMeshes.RoundedBox(new Vector3(4.36f, 0.14f, 4.36f), 0.12f), new Vector3(0f, 0.06f, 0f), "stone");
            floor.transform.SetParent(holder, false);
            MeshObject("rim-n", ParkMeshes.RoundedBox(new Vector3(4.8f, 0.70f, 0.45f), 0.12f), new Vector3(0f, 0.35f, 2.175f), "stone_top").transform.SetParent(holder, false);
            MeshObject("rim-s", ParkMeshes.RoundedBox(new Vector3(4.8f, 0.70f, 0.45f), 0.12f), new Vector3(0f, 0.35f, -2.175f), "stone_top").transform.SetParent(holder, false);
            MeshObject("rim-e", ParkMeshes.RoundedBox(new Vector3(0.45f, 0.70f, 3.9f), 0.12f), new Vector3(2.175f, 0.35f, 0f), "stone_top").transform.SetParent(holder, false);
            MeshObject("rim-w", ParkMeshes.RoundedBox(new Vector3(0.45f, 0.70f, 3.9f), 0.12f), new Vector3(-2.175f, 0.35f, 0f), "stone_top").transform.SetParent(holder, false);

            var water = MeshObject("fountain-water", ParkMeshes.PoolWater(3.9f, 3.9f, 0.55f), new Vector3(0f, 0.56f, 0f), "basin_water", false);
            water.transform.SetParent(holder, false);
            water.GetComponent<Renderer>().material.SetVector("_PoolBounds", new Vector4(pos.x, pos.z, 1.95f, 1.95f));

            var plinth = MeshObject("fountain-plinth", ParkMeshes.RoundedBox(new Vector3(1.5f, 0.82f, 1.5f), 0.12f), new Vector3(0f, 0.41f, 0f), "white");
            plinth.transform.SetParent(holder, false);

            SpawnFit("opt_arkseedstatue", pos + Vector3.up * 0.80f, 0f, new Vector3(1.55f, 2.2f, 1.55f));
            mallFountains.Add(pos + new Vector3(-0.85f, 0.62f, 0f));
            mallFountains.Add(pos + new Vector3(0.85f, 0.62f, 0f));
        }

        Transform SpawnMallCounter(string name, Vector3 pos, float yaw, string roofMat, string accentMat)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(southMallRoot, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);

            MeshObject("counter-base", ParkMeshes.RoundedBox(new Vector3(2.4f, 0.96f, 0.96f), 0.06f), new Vector3(0f, 0.48f, 0f), "white").transform.SetParent(holder, false);
            MeshObject("counter-trim", ParkMeshes.RoundedBox(new Vector3(2.54f, 0.14f, 1.08f), 0.04f), new Vector3(0f, 0.98f, 0f), roofMat).transform.SetParent(holder, false);
            MeshObject("post-l", PartyMeshes.Box(new Vector3(0.14f, 1.1f, 0.14f)), new Vector3(-1.08f, 1.5f, 0f), "wood").transform.SetParent(holder, false);
            MeshObject("post-r", PartyMeshes.Box(new Vector3(0.14f, 1.1f, 0.14f)), new Vector3(1.08f, 1.5f, 0f), "wood").transform.SetParent(holder, false);
            MeshObject("canopy", ParkMeshes.RoundedBox(new Vector3(2.68f, 0.22f, 1.24f), 0.07f), new Vector3(0f, 2.08f, 0f), roofMat).transform.SetParent(holder, false);
            for (int i = -1; i <= 1; i++)
                MeshObject("stripe-" + i, ParkMeshes.RoundedBox(new Vector3(0.36f, 0.25f, 1.28f), 0.03f), new Vector3(i * 0.78f, 2.09f, 0f), "white", false).transform.SetParent(holder, false);
            MeshObject("jar-l", ParkMeshes.RoundedBox(new Vector3(0.32f, 0.28f, 0.32f), 0.08f), new Vector3(-0.62f, 1.19f, 0f), accentMat).transform.SetParent(holder, false);
            MeshObject("jar-r", ParkMeshes.RoundedBox(new Vector3(0.32f, 0.24f, 0.32f), 0.08f), new Vector3(0.62f, 1.17f, 0f), roofMat).transform.SetParent(holder, false);
            return holder;
        }

        Transform SpawnCuteVendingMachine(string name, Vector3 pos, float yaw, string bodyMat)
        {
            Transform optVm = SpawnFit("opt_vendingmachine", pos, yaw + 180f, new Vector3(1.22f, 2.12f, 1.02f));
            if (optVm != null)
            {
                optVm.name = name;
                optVm.SetParent(southMallRoot, true);
                return optVm;
            }
            var holder = new GameObject(name).transform;
            holder.SetParent(southMallRoot, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);

            MeshObject("vm-body", ParkMeshes.RoundedBox(new Vector3(1.16f, 2.05f, 0.96f), 0.09f), new Vector3(0f, 1.025f, 0f), bodyMat).transform.SetParent(holder, false);
            MeshObject("vm-cap", ParkMeshes.RoundedBox(new Vector3(1.24f, 0.16f, 1.04f), 0.06f), new Vector3(0f, 2.08f, 0f), "white").transform.SetParent(holder, false);
            MeshObject("vm-glass", ParkMeshes.RoundedBox(new Vector3(0.76f, 0.98f, 1.02f), 0.04f), new Vector3(-0.08f, 1.38f, 0f), "mint", false).transform.SetParent(holder, false);
            MeshObject("vm-shelf1", PartyMeshes.Box(new Vector3(0.62f, 0.14f, 1.05f)), new Vector3(-0.08f, 1.56f, 0f), "gold", false).transform.SetParent(holder, false);
            MeshObject("vm-shelf2", PartyMeshes.Box(new Vector3(0.62f, 0.14f, 1.05f)), new Vector3(-0.08f, 1.24f, 0f), "white", false).transform.SetParent(holder, false);
            MeshObject("vm-slot", PartyMeshes.Box(new Vector3(0.68f, 0.30f, 1.02f)), new Vector3(-0.08f, 0.42f, 0f), "dark", false).transform.SetParent(holder, false);
            MeshObject("vm-pad", ParkMeshes.RoundedBox(new Vector3(0.18f, 0.42f, 1.02f), 0.03f), new Vector3(0.40f, 1.32f, 0f), "gold", false).transform.SetParent(holder, false);
            return holder;
        }

        void SpawnMallShopSign(Vector3 pos, float yaw, string title, string subtitle, string badgeColorMat, Transform parent = null)
        {
            var sign = new GameObject("mall-sign-" + title).transform;
            sign.SetParent(parent != null ? parent : (southMallRoot != null ? southMallRoot : root), false);
            sign.localPosition = pos;
            sign.localRotation = Quaternion.Euler(0f, yaw, 0f);

            MeshObject("board-trim", ParkMeshes.RoundedBox(new Vector3(2.58f, 0.94f, 0.14f), 0.07f), Vector3.zero, badgeColorMat).transform.SetParent(sign, false);
            AddWorldBoardFace(sign, new Vector3(0f, 0f, -0.078f), Quaternion.identity, 2.40f, 0.78f, title, subtitle, 44, 24);
            AddWorldBoardFace(sign, new Vector3(0f, 0f, 0.078f), Quaternion.Euler(0f, 180f, 0f), 2.40f, 0.78f, title, subtitle, 44, 24);
        }

        Transform SpawnMallSignPost(Vector3 pos, float yaw, string title, string subtitle, string badgeColorMat, float scale = 1f)
        {
            var post = new GameObject("mall-signpost-" + title).transform;
            post.SetParent(southMallRoot != null ? southMallRoot : root, false);
            post.localPosition = pos;
            post.localRotation = Quaternion.Euler(0f, yaw, 0f);
            post.localScale = Vector3.one * scale;

            MeshObject("post-l", PartyMeshes.Box(new Vector3(0.12f, 1.3f, 0.12f)), new Vector3(-0.9f, 0.65f, 0f), "wood").transform.SetParent(post, false);
            MeshObject("post-r", PartyMeshes.Box(new Vector3(0.12f, 1.3f, 0.12f)), new Vector3(0.9f, 0.65f, 0f), "wood").transform.SetParent(post, false);
            SpawnMallShopSign(Vector3.up * 1.45f, 0f, title, subtitle, badgeColorMat, post);
            return post;
        }

        internal static void AddWorldBoardFace(Transform parent, Vector3 localPos, Quaternion localRot, float boardWidth, float boardHeight, string title, string subtitle, int titleSize, int subSize, bool whiteBackPanel = true)
        {
            var go = new GameObject("sign-canvas", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            const float scale = 0.008f;
            go.transform.localScale = Vector3.one * scale;

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            var rt = (RectTransform)go.transform;
            float pxW = boardWidth / scale;
            float pxH = boardHeight / scale;
            rt.sizeDelta = new Vector2(pxW, pxH);

            if (whiteBackPanel)
            {
                var bgGo = new GameObject("bg", typeof(RectTransform), typeof(Image));
                bgGo.transform.SetParent(rt, false);
                var bgRt = (RectTransform)bgGo.transform;
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
                var img = bgGo.GetComponent<Image>();
                img.color = new Color(0.99f, 0.985f, 0.96f, 1f);
                img.raycastTarget = false;
            }

            Font font = PartyHud.UIFont;
            bool hasSub = !string.IsNullOrEmpty(subtitle);
            Text titleTxt = PartyUIBuilder.LabelAt(font, "title", rt, PartyUIBuilder.CC, PartyUIBuilder.CC,
                new Vector2(0f, hasSub ? pxH * 0.16f : 0f), new Vector2(pxW - 36f, hasSub ? pxH * 0.56f : pxH - 10f),
                title, titleSize, TextAnchor.MiddleCenter, PartyUIBuilder.Ink);
            titleTxt.fontStyle = FontStyle.Normal;
            titleTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            titleTxt.verticalOverflow = VerticalWrapMode.Overflow;
            titleTxt.resizeTextForBestFit = true;
            titleTxt.resizeTextMinSize = 14;
            titleTxt.resizeTextMaxSize = titleSize;

            if (hasSub)
            {
                Text subTxt = PartyUIBuilder.LabelAt(font, "sub", rt, PartyUIBuilder.CC, PartyUIBuilder.CC,
                    new Vector2(0f, -pxH * 0.26f), new Vector2(pxW - 32f, pxH * 0.40f),
                    subtitle, subSize, TextAnchor.MiddleCenter, PartyUIBuilder.Ink);
                subTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                subTxt.verticalOverflow = VerticalWrapMode.Overflow;
                subTxt.resizeTextForBestFit = true;
                subTxt.resizeTextMinSize = 12;
                subTxt.resizeTextMaxSize = subSize;
            }
        }
    }
}
