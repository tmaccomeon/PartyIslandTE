using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using YooAsset;
using YooAsset.Editor;

namespace LobbySync.Demo.PartyIsland.EditorTools
{
    /// <summary>
    /// 编辑器工具：把派对小岛用到的美术资源登记进资源目录（PartyCatalog），生成材质和场景，打 Windows 包。
    /// 想换美术，改下面几张对照表里的路径，再点一次菜单即可。
    /// 产出：AssetRaw/Configs/PartyCatalog.asset、AssetRaw/Materials/*.mat、AssetRaw/Scenes/PartyIsland.unity、
    ///       AssetRaw/UI/*.prefab（界面窗口，PartyUIPrefabBuilder）。
    /// </summary>
    public static class PartyIslandBuilder
    {
        const string Kenney = "Assets/ThirdParty/Kenney/";
        const string Gms = "Assets/ThirdParty/GmsAssets/";
        const string Art = "Assets/AssetRaw/";
        const string Generated = "Assets/AssetRaw/";
        const string ScenePath = "Assets/AssetRaw/Scenes/PartyIsland.unity";
        public const string CatalogPathPublic = "Assets/AssetRaw/Configs/PartyCatalog.asset";
        const string CatalogPath = CatalogPathPublic;
        const string OutputExe = "../Builds/Windows_dev/PartyIslandTE.exe";

        static readonly string[] Characters = { "character-oobi", "character-oodi", "character-ooli", "character-oopi", "character-oozi" };

        static readonly string[] Models =
        {
            "conveyor-belt", "arrow", "tree-pine", "tree", "tree-pine-small", "fence-straight", "spring", "block-moving-large", "block-moving-blue",
            "flag", "sign", "chest", "coin-gold", "ladder", "barrel", "star", "jewel", "hedge", "poles", "rocks", "flowers", "flowers-tall", "grass",
            "mushrooms", "plant", "crate", "crate-strong", "crate-item", "barrel"
        };

        // gmsassets 精选资源：Avatar 配饰和场景道具都用 FBX 模型本身：FBX 自带骨骼绑定，避免 auto_*.prefab 跨文件引用骨骼在热更包中失效。
        static readonly string[,] GmsModels =
        {
            { "hat_viking", "Avatar/Hat/Hat_48_PartyViking/Hat_48_PartyViking.fbx" },
            { "hat_sun", "Avatar/Hat/Hat_SunHat/Hat_SunHat.fbx" },
            { "hat_bear", "Avatar/Hat/Hat_Bear_Girl/Hat_Bear_Girl.fbx" },
            { "hat_cat", "Avatar/Hat/Hat_Cat/Hat_Cat.fbx" },
            { "hat_penguin", "Avatar/Hat/Hat_Penguin/Hat_Penguin.fbx" },
            { "hat_headphones", "Avatar/Hat/Headphones_Apple/Headphones_Apple.fbx" },
            { "glasses_round", "Avatar/Glasses/Glasses_16/Glasses_16.fbx" },
            { "glasses_sport", "Avatar/Glasses/Glasses_06/Glasses_06.fbx" },
            { "glasses_ski", "Avatar/Glasses/Glasses_Ski/Glasses_Ski.fbx" },
            { "back_bag", "Avatar/Back/Bag_03/Bag_03.fbx" },
            { "back_cat", "Avatar/Back/Bag_Cat/Bag_Cat.fbx" },
            { "back_penguin", "Avatar/Back/Bag_Penguin/Bag_Penguin.fbx" },
            { "back_shell", "Avatar/Back/Bag_TurtleShell/Bag_TurtleShell.fbx" },
            { "scarf_striped", "Avatar/Accessory/Accessory_Striped/Accessory_Striped_Scarf.fbx" },
            { "prop_balloons_bundle_00", "Props/Prop-Balloons_Bundle_00.fbx" },
            { "prop_balloons_bundle_01", "Props/Prop-Balloons_Bundle_01.fbx" },
            { "prop_balloons_pink", "Props/Prop-Balloons_Pink.fbx" },
            { "prop_balloons_blue", "Props/Prop-Balloons_Blue.fbx" },
            { "prop_arch_blue", "Props/Arch_Blue.fbx" },
            { "prop_arch_red", "Props/Arch_Red.fbx" },
            { "prop_arch_recess", "Props/Arch_Recess.fbx" },
            { "prop_banner_1", "Props/Heroic_Holidays_Banner_v1.fbx" },
            { "prop_banner_2", "Props/Heroic_Holidays_Banner_v2.fbx" },
            { "prop_carnival_tent_1", "Props/Carnival_Tent_1.fbx" },
            { "prop_carnival_tent_2", "Props/Carnival_Tent_2.fbx" },
            { "prop_carnival_tent_3", "Props/Carnival_Tent_3.fbx" },
            { "prop_treehouse", "Props/FT_Treehouse.fbx" },
            { "opt_arcademachine01", "Opt/ArcadeMachine01_90.prefab" },
            { "opt_arcademachine02", "Opt/ArcadeMachine02_90.prefab" },
            { "opt_arch_blue", "Opt/Arch_Blue_90.prefab" },
            { "opt_arch_recess", "Opt/Arch_Recess_90.prefab" },
            { "opt_arch_red", "Opt/Arch_Red_90.prefab" },
            { "opt_arkseedstatue", "Opt/ArkseedStatue_90.prefab" },
            { "opt_autumn_flower_01", "Opt/Autumn_Flower_01_90.prefab" },
            { "opt_autumn_flower_02", "Opt/Autumn_Flower_02_90.prefab" },
            { "opt_autumn_flower_05", "Opt/Autumn_Flower_05_90.prefab" },
            { "opt_autumn_grass_01", "Opt/Autumn_Grass_01_90.prefab" },
            { "opt_autumn_grass_02", "Opt/Autumn_Grass_02_90.prefab" },
            { "opt_autumn_mushroom_01", "Opt/Autumn_Mushroom_01_90.prefab" },
            { "opt_bench", "Opt/Bench_90.prefab" },
            { "opt_boat002", "Opt/Boat002_90.prefab" },
            { "opt_boat003", "Opt/Boat003_90.prefab" },
            { "opt_campustreeb", "Opt/CampusTreeB_90.prefab" },
            { "opt_campustrees", "Opt/CampusTreeS_90.prefab" },
            { "opt_carnival_tent_1", "Opt/Carnival_Tent_1_90.prefab" },
            { "opt_carnival_tent_2", "Opt/Carnival_Tent_2_90.prefab" },
            { "opt_carnival_tent_3", "Opt/Carnival_Tent_3_90.prefab" },
            { "opt_carnival_tent_4", "Opt/Carnival_Tent_4_90.prefab" },
            { "opt_carnival_tent_5", "Opt/Carnival_Tent_5_90.prefab" },
            { "opt_carnival_tent_6", "Opt/Carnival_Tent_6_90.prefab" },
            { "opt_carnival_tent_7", "Opt/Carnival_Tent_7_90.prefab" },
            { "opt_colorfence", "Opt/ColorFence_90.prefab" },
            { "opt_dock001", "Opt/Dock001_90.prefab" },
            { "opt_floatingisland", "Opt/FloatingIsland_90.prefab" },
            { "opt_foodbuildingtier1", "Opt/FoodBuildingTier1_90.prefab" },
            { "opt_foodbuildingtier2", "Opt/FoodBuildingTier2_90.prefab" },
            { "opt_ft_lg_treehouse", "Opt/FT_LG_Treehouse_90.prefab" },
            { "opt_ft_treehouse", "Opt/FT_Treehouse_90.prefab" },
            { "opt_gritsterstatue", "Opt/GritsterStatue_90.prefab" },
            { "opt_hammerinflatable", "Opt/HammerInflatable_90.prefab" },
            { "opt_hedge_01", "Opt/Hedge_01_90.prefab" },
            { "opt_hedge_02", "Opt/Hedge_02_90.prefab" },
            { "opt_heroic_holidays_banner_v1", "Opt/Heroic_Holidays_Banner_v1_90.prefab" },
            { "opt_heroic_holidays_banner_v2", "Opt/Heroic_Holidays_Banner_v2_90.prefab" },
            { "opt_hotairballoon", "Opt/HotAirBalloon_90.prefab" },
            { "opt_house_01", "Opt/House_01_90.prefab" },
            { "opt_house_02", "Opt/House_02_90.prefab" },
            { "opt_house_03", "Opt/House_03_90.prefab" },
            { "opt_island150g_1", "Opt/Island150G_1_90.prefab" },
            { "opt_island270g_1", "Opt/Island270G_1_90.prefab" },
            { "opt_island450g_1", "Opt/Island450G_1_90.prefab" },
            { "opt_island50g", "Opt/Island50G_90.prefab" },
            { "opt_island90g_1", "Opt/Island90G_1_90.prefab" },
            { "opt_lamppost", "Opt/Lamppost_90.prefab" },
            { "opt_logfence01", "Opt/LogFence01_90.prefab" },
            { "opt_logfence02", "Opt/LogFence02_90.prefab" },
            { "opt_pine01", "Opt/pine01_90.prefab" },
            { "opt_pine02", "Opt/Pine02_90.prefab" },
            { "opt_prop_5_toys_rubiks", "Opt/Prop-5_Toys_Rubiks_90.prefab" },
            { "opt_prop_5_toys_soccerball", "Opt/Prop-5_Toys_SoccerBall_90.prefab" },
            { "opt_prop_5_toys_unorganizedpile", "Opt/Prop-5_Toys_UnorganizedPile_90.prefab" },
            { "opt_prop_5_toys_unorganizedpile_toy1", "Opt/Prop-5_Toys_UnorganizedPile_Toy1_90.prefab" },
            { "opt_prop_banner_combined", "Opt/Prop-Banner_Combined_90.prefab" },
            { "opt_prop_carnivalsign", "Opt/Prop-CarnivalSign_90.prefab" },
            { "opt_prop_carnivaltent", "Opt/Prop-CarnivalTent_90.prefab" },
            { "opt_prop_picnictable", "Opt/Prop-PicnicTable_90.prefab" },
            { "opt_rock_pile_01", "Opt/Rock_Pile_01_90.prefab" },
            { "opt_rock_pile_02", "Opt/Rock_Pile_02_90.prefab" },
            { "opt_signboard", "Opt/Signboard_90.prefab" },
            { "opt_sm_gentrees_01", "Opt/SM_GenTrees_01_90.prefab" },
            { "opt_sm_gentrees_02", "Opt/SM_GenTrees_02_90.prefab" },
            { "opt_sm_gentrees_03", "Opt/SM_GenTrees_03_90.prefab" },
            { "opt_sm_kiosk", "Opt/SM_Kiosk_90.prefab" },
            { "opt_sm_lamppost", "Opt/SM_LampPost_90.prefab" },
            { "opt_sm_libraryexteriortier1", "Opt/SM_LibraryExteriorTier1_90.prefab" },
            { "opt_sm_salonexteriortier1", "Opt/SM_SalonExteriorTier1_90.prefab" },
            { "opt_sm_studentunionexteriortier1", "Opt/SM_StudentUnionExteriorTier1_90.prefab" },
            { "opt_sm_woodbench", "Opt/SM_WoodBench_90.prefab" },
            { "opt_stall1", "Opt/Stall1_90.prefab" },
            { "opt_stall2", "Opt/Stall2_90.prefab" },
            { "opt_stall3", "Opt/Stall3_90.prefab" },
            { "opt_ticketoffice", "Opt/TicketOffice_90.prefab" },
            { "opt_tree01", "Opt/Tree01_90.prefab" },
            { "opt_vendingmachine", "Opt/VendingMachine_90.prefab" },
            { "opt_welcomesign", "Opt/WelcomeSign_90.prefab" },
            { "opt_brbed_l", "Opt/BRbedL_90.prefab" },
            { "opt_brbed", "Opt/BRbed_90.prefab" },
            { "opt_dressingtable", "Opt/DressingTable_90.prefab" },
            { "opt_brwardrobe", "Opt/BRwardrobe_90.prefab" },
            { "opt_brnighttable", "Opt/BRnighttable_90.prefab" },
            { "opt_brsofa_purple", "Opt/BRsofaPurple_90.prefab" },
            { "opt_brsofa_red", "Opt/BRsofaRed_90.prefab" },
            { "opt_brchair_a", "Opt/BRchairA_90.prefab" },
            { "opt_dorm_diningtable", "Opt/Dormitory_DiningTable_90.prefab" },
            { "opt_minikitchen", "Opt/SM_MiniKitchen_90.prefab" },
            { "opt_brcarpet01", "Opt/BRCarpet01_90.prefab" },
            { "opt_dorm_bearskin", "Opt/Dormitory_BearSkin_90.prefab" },
            { "opt_brfireplace", "Opt/BRfireplace_90.prefab" },
            { "opt_brlamp", "Opt/BRlamp_90.prefab" },
            { "opt_bookcase", "Opt/Bookcase_90.prefab" },
            { "opt_sm_gazebo", "Opt/SM_Gazebo_90.prefab" },
            { "opt_fountain", "Opt/Fountain_90.prefab" },
            { "opt_flowerbed", "Opt/FlowerBed_90.prefab" },
            { "opt_mailbox", "Opt/Mailbox_90.prefab" },
            { "opt_potted01", "Opt/Archaeological_potted01_90.prefab" },
            { "opt_palm_a", "Opt/Prop-PalmTreeA_90.prefab" },
            { "opt_palm_b", "Opt/Prop-PalmTreeB_90.prefab" },
            { "opt_shell", "Opt/Shell_90.prefab" },
            { "opt_woodsailboat", "Opt/Prop-WoodSailBoat_90.prefab" },
            { "opt_rowboat", "Opt/Prop-Rowboat_90.prefab" },
            { "opt_chest_a", "Opt/Achaological_ChestA_90.prefab" },
            { "opt_chest_b", "Opt/Achaological_ChestB_90.prefab" },
            { "opt_potted02", "Opt/Archaeological_potted02_90.prefab" },
            { "opt_potted03", "Opt/Archaeological_potted03_90.prefab" },
            { "opt_autumn_flower_03", "Opt/Autumn_Flower_03_90.prefab" },
            { "opt_autumn_flower_04", "Opt/Autumn_Flower_04_90.prefab" },
            { "opt_autumn_flower_06", "Opt/Autumn_Flower_06_90.prefab" },
            { "opt_trampoline_top", "Opt/trampolinedtop_90.prefab" },
            { "opt_cup", "Opt/Cup_90.prefab" },
            { "opt_milk", "Opt/Milk_90.prefab" },
            { "opt_candycane", "Opt/CandyCane_90.prefab" },
            { "opt_foodbuildingtier3", "Opt/FoodBuildingTier3_90.prefab" },
            { "opt_clothingshop", "Opt/ClothingShop_90.prefab" },
            { "opt_emotestickershop", "Opt/EmoteStickerShop_90.prefab" },
            { "opt_coffeetable_a", "Opt/Dormitory_CoffeeTableA_90.prefab" },
            { "opt_brcarpet02", "Opt/BRCarpet02_90.prefab" },
            { "opt_brdeskchair", "Opt/BRDeskChair_90.prefab" },
            { "opt_arrowsign_body", "Opt/ArrowSign_body_90.prefab" },
            { "opt_arrowsign_blades", "Opt/ArrowSign_blades_90.prefab" },
            // Batch 4: 4 Resident NPCs, 6 3D handheld toys, campfire pit & flame VFX.
            { "opt_npc_jobee", "Opt/Jobee_90.prefab" },
            { "opt_npc_larry", "Opt/Larry_90.prefab" },
            { "opt_npc_zoya", "Opt/Zoya_90.prefab" },
            { "opt_npc_robot", "Opt/SmallRobot_90.prefab" },
            { "opt_tool_fryingpan", "Opt/Tool-Frying_Pan_90.prefab" },
            { "opt_tool_fish", "Opt/Tool-Fish_90.prefab" },
            { "opt_tool_lightsaber", "Opt/Tool-LightSaber_90.prefab" },
            { "opt_tool_banjo", "Opt/Tool-Banjo_90.prefab" },
            { "opt_tool_saxophone", "Opt/Tool-Saxophone_90.prefab" },
            { "opt_tool_chickenleg", "Opt/Tool-ChickenLeg_90.prefab" },
            { "opt_campfire", "Opt/Prop-Campfire_90.prefab" },
            { "fxprefab_campfire", "Effects/VFX_CampFire.prefab" },
            { "fxprefab_bubbles", "Effects/Bubbles.prefab" },
            { "fxprefab_buff_spring", "Effects/Buff_Spring.prefab" },
            { "fxprefab_campus_waterfall", "Effects/Campus_Waterfall.prefab" },
            { "fxprefab_cfx_firework_trails_gravity", "Effects/CFX_Firework_Trails_Gravity.prefab" },
            { "fxprefab_defeatedsmoke", "Effects/DefeatedSmoke.prefab" },
            { "fxprefab_endfirework", "Effects/EndFireWork.prefab" },
            { "fxprefab_jumptrail", "Effects/JumpTrail.prefab" },
            { "fxprefab_poof_effect", "Effects/Poof_Effect.prefab" },
            { "fxprefab_rain", "Effects/Rain.prefab" },
            { "fxprefab_teleporteffect", "Effects/TeleportEffect.prefab" },
            { "fxprefab_vfx_coinburst", "Effects/VFX_CoinBurst.prefab" },
            { "fxprefab_vfx_coinburstlittle", "Effects/VFX_CoinBurstLittle.prefab" },
            { "fxprefab_vfx_dizzy_stars", "Effects/VFX_Dizzy_Stars.prefab" },
            { "fxprefab_vfx_spawn", "Effects/VFX_Spawn.prefab" },
            { "prop_floating_island", "Props/FloatingIsland.fbx" },
            // Batch 5: 赛跑田径岛 & EVP5 极速赛车岛车辆、赛道道具
            { "veh_exotic1", "Vehicles/Exotic1_Real.prefab" },
            { "veh_sports1", "Vehicles/Sports1_Real.prefab" },
            { "veh_monster_pink", "Vehicles/Monster_Truck_Pink_Pre.prefab" },
            { "veh_buggy", "Vehicles/Buggy.prefab" },
            { "veh_sedan1", "Vehicles/Sedan1_Real.prefab" },
            { "veh_muscle1", "Vehicles/Muscle1_Real.prefab" },
            { "veh_sports2", "Vehicles/Sports2_Real.prefab" },
            { "prop_finish_arch", "Props/Track/Prop-FinishLine_90.prefab" },
            { "prop_finish_ribbon", "Props/Track/Prop-FinishLineRibbon_90.prefab" },
            { "prop_podium", "Props/Track/Prop-Podium_90.prefab" },
            { "prop_stadium_rows", "Props/Track/Prop-Stadium_Rows_90.prefab" },
            { "prop_race_gantry", "Props/Track/StartFinish_low_90.prefab" },
            { "prop_barrier_1", "Props/Track/Barrier1_90.prefab" },
            { "prop_barrier_2", "Props/Track/Barrier2_90.prefab" },
            { "prop_race_flag", "Props/Track/Flag_90.prefab" }
        };

        // 真实录音替换表：资源名 -> GmsAssets/Audio 下的 mp3（不含扩展名）。同名会覆盖合成/Kenney 版本。
        static readonly string[,] RealSounds =
        {
            { "music_lobby", "Audio/Music/Music-festival" }, { "music_game", "Audio/Music/BGM-gritster_race" }, { "music_results", "Audio/Music/Muisc-voxel_playground" },
            { "music_west", "Audio/Music/Music-festival" }, { "music_mall", "Audio/Music/Music-HL_walkaround-21" },
            { "music_sky", "Audio/Music/Arcadia-World" }, { "music_park_fun", "Audio/Music/Muisc-voxel_playground" },
            { "music_home", "Audio/Music/BGM-Chanchito" },
            { "sfx_beach_waves", "Audio/Environment/SFX-Water_Lapping" },
            { "sfx_campfire_loop", "Audio/Environment/fire-burning-loop.wav" },
            { "pet_eat", "Audio/Pets/Pet-Eat" },
            { "pet_poof", "Audio/Pets/Pet-Poof" },
            { "ambience", "Audio/Environment/SFX-Meadow" },
            { "weather_rain_light", "Audio/Environment/amb2_rain" }, { "weather_rain_heavy", "Audio/Environment/XXrain2" },
            { "weather_birds", "Audio/Environment/01_birds" }, { "weather_wind", "Audio/Environment/sfx05_wind" },
            { "click", "Audio/UI/UI-Accept" }, { "hover", "Audio/UI/UI-Hover_Mouse" }, { "open", "Audio/UI/UI-Green_Button_Positive" },
            { "close", "Audio/UI/UI-Close" }, { "chat", "Audio/UI/UI-Tech_rollover" }, { "toast", "Audio/UI/UI-Reward" },
            { "coin", "Audio/Interaction/SFX-Coin_Pick_Up" }, { "hit", "Audio/Interaction/SFX-Poof" },
            { "spring", "Audio/Interaction/SFX-Sparkle_Burst" }, { "respawn", "Audio/Interaction/SFX-Sparkle_Burst" },
            { "land", "Audio/Interaction/SFX-Box_Placed" }, { "start", "Audio/Interaction/SFX-Reward1" },
            { "go", "Audio/Interaction/SFX-Reward2" }, { "end", "Audio/Interaction/SFX-Reward3" },
            { "race_countdown", "Audio/Racing/SFX-start_countdown" }, { "race_cheer", "Audio/Racing/SFX-Cheering_1" },
            { "race_boost", "Audio/Racing/Speed_boost" }, { "car_hit", "Audio/Racing/wheelcar-hit" }
        };

        const string EvpAudioRoot = "Assets/ThirdParty/EVP5/Audio/";
        const string EvpVfxRoot = "Assets/ThirdParty/EVP5/Visual Effects/";
        static readonly string[,] EvpSounds =
        {
            { "evp_engine", "Car Engine Run 01.wav" },
            { "evp_engine_truck", "truck engine.wav" },
            { "evp_skid", "skid loop 4.aiff" },
            { "evp_turbo", "turbo.wav" },
            { "evp_turbo_dump", "Turbo Dump.wav" },
            { "evp_impact", "hood impact 7.wav" },
            { "evp_bump", "tire impact low.aiff" }
        };

        // 脚步声顺序是地表编码：0 草地、1 木头、2 石头、3 泥/沙。PartyWorldView 按脚下地表选变体。
        static readonly string[] RealFootsteps = { "footstep-grass", "footstep-wood", "footstep-rock", "footstep-dirt" };
        static readonly string[] RealThunder = { "SFX-Thunder", "SFX-Thunder2", "SFX-Thunder" };
        static readonly string[] RealPetCoo = { "Pet-Coo_1", "Pet-Coo_2" };
        static readonly string[] RealPetJump = { "Pet-Jump_1", "Pet-Jump_2" };

        // 音效名 -> 文件（不带序号的前缀会把同名的几个变体都收进来）
        static readonly string[,] Sounds =
        {
            { "step", "Impact/footstep_grass_" }, { "jump", "Interface/drop_00" }, { "land", "Impact/impactSoft_medium_" }, { "dash", "Interface/maximize_003" },
            { "hit", "Impact/impactPunch_heavy_" }, { "spring", "Interface/pluck_00" }, { "grab", "Interface/select_002" }, { "throw", "Interface/minimize_004" },
            { "coin", "Interface/glass_00" }, { "respawn", "Interface/open_001" }, { "emote", "Interface/question_00" }, { "countdown", "Interface/tick_001" },
            { "start", "Interface/confirmation_002" }, { "end", "Interface/bong_001" }, { "click", "Interface/click_001" }, { "chat", "Interface/switch_002" }, { "open", "Interface/maximize_006" }, { "close", "Interface/minimize_006" }, { "toast", "Interface/confirmation_001" }
        };

        static readonly string[,] GeneratedSounds =
        {
            { "music_lobby", "music_lobby" }, { "music_game", "music_game" }, { "music_results", "music_results" }, { "ambience", "ambience" },
            { "belt", "belt_loop" }, { "chime", "platform_chime" }, { "scrape", "crate_scrape" }, { "boing", "ball_boing" }, { "whoosh", "whoosh" },
            { "hover", "ui_hover" }, { "beep", "count_beep" }, { "go", "count_go" }, { "coin", "coin_ding" }, { "thud", "crate_thud" },
            // 天气（Tools/gen_weather_audio.py）：四个循环。雷声有 3 个变体，见 WeatherThunder。
            { "weather_rain_light", "weather_rain_light" }, { "weather_rain_heavy", "weather_rain_heavy" },
            { "weather_birds", "weather_birds" }, { "weather_wind", "weather_wind" }
        };

        /// <summary>雷声的 3 个变体，登记在同一个名字 weather_thunder 下：下标 0 近、1 中、2 远。</summary>
        static readonly string[] WeatherThunder = { "weather_thunder_1", "weather_thunder_2", "weather_thunder_3" };

        static readonly string[] ParkMusic = { "park_music_carousel", "park_music_cafe" };
        static readonly string[] ParkLoopSounds =
        {
            "park_fountain_loop", "park_waterslide_flow_loop", "park_coaster_roll_loop",
            "park_coaster_chain_loop", "park_swim_loop", "park_swing_creak_loop"
        };
        static readonly string[] ParkOneShotSounds =
        {
            "park_slide_whoosh", "park_land_soft", "park_swing_whoosh", "park_coaster_dive_whee",
            "park_coaster_brake", "park_coaster_bell", "park_water_splash", "park_door_open",
            "park_door_close", "park_coffee_machine", "park_item_pop", "park_cashier", "park_sit"
        };
        static readonly string[] ParkTrampolineSounds = { "park_trampoline_boing_1", "park_trampoline_boing_2", "park_trampoline_boing_3" };
        static readonly string[] ParkGlassStepSounds = { "park_glass_step_1", "park_glass_step_2", "park_glass_step_3" };

        static readonly string[] ParkMapSprites =
        {
            "minimap_base", "minimap_arrow", "park_mapicon_gate", "park_mapicon_slide", "park_mapicon_swing",
            "park_mapicon_coaster", "park_mapicon_glasswalk", "park_mapicon_trampoline", "park_mapicon_house",
            "park_mapicon_cafe", "park_mapicon_shop", "park_mapicon_waterpark", "park_mapicon_rockery"
        };

        static readonly string[] ParkSignTextures =
        {
            "park_sign_banner", "park_sign_slide", "park_sign_swing", "park_sign_coaster", "park_sign_glasswalk",
            "park_sign_trampoline", "park_sign_house", "park_sign_cafe", "park_sign_shop", "park_sign_waterpark",
            "park_sign_rockery", "park_sign_to_park", "park_sign_to_plaza"
        };

        static readonly string[,] Sprites =
        {
            { "panel", "UI/Grey/Default/button_square_flat" }, { "button", "UI/Blue/Default/button_rectangle_depth_flat" },
            { "button_green", "UI/Green/Default/button_rectangle_depth_flat" }, { "button_yellow", "UI/Yellow/Default/button_rectangle_depth_flat" },
            { "input", "UI/Extra/Default/input_rectangle" }, { "round", "UI/Grey/Default/button_round_flat" }
        };

        static readonly string[][] UiSprites =
        {
            new[] { "panel", "panel_dark", "40" }, new[] { "panel_light", "panel_light", "40" }, new[] { "panel_banner", "panel_banner", "40" },
            new[] { "bubble", "bubble", "24" }, new[] { "input", "input", "26" }, new[] { "round", "dot", "0" }, new[] { "badge", "badge", "0" },
            new[] { "button", "btn_blue", "30" }, new[] { "button_pressed", "btn_blue_pressed", "30" },
            new[] { "button_green", "btn_green", "30" }, new[] { "button_green_pressed", "btn_green_pressed", "30" },
            new[] { "button_yellow", "btn_yellow", "30" }, new[] { "button_yellow_pressed", "btn_yellow_pressed", "30" },
            new[] { "button_red", "btn_red", "30" }, new[] { "button_red_pressed", "btn_red_pressed", "30" },
            new[] { "button_grey", "btn_grey", "30" }, new[] { "button_grey_pressed", "btn_grey_pressed", "30" },
            new[] { "bar_back", "bar_back", "12" }, new[] { "bar_fill", "bar_fill", "12" },
            new[] { "icon_gear", "icon_gear", "0" }, new[] { "icon_sound", "icon_sound", "0" }, new[] { "icon_music", "icon_music", "0" },
            new[] { "icon_chat", "icon_chat", "0" }, new[] { "icon_smile", "icon_smile", "0" }, new[] { "icon_coin", "icon_coin", "0" },
            new[] { "icon_ping", "icon_ping", "0" }, new[] { "icon_people", "icon_people", "0" }, new[] { "icon_trophy", "icon_trophy", "0" },
            new[] { "icon_close", "icon_close", "0" }, new[] { "icon_clock", "icon_clock", "0" }, new[] { "icon_dash", "icon_dash", "0" },
            new[] { "icon_grab", "icon_grab", "0" }, new[] { "app_icon", "app_icon", "0" },
            new[] { "hud_medallion", "hud_medallion", "0" }, new[] { "hud_medallion_pressed", "hud_medallion_pressed", "0" },
            new[] { "hud_pill", "hud_pill", "22" }, new[] { "hud_pill_pressed", "hud_pill_pressed", "22" },
            new[] { "input_dark", "input_dark", "22" }, new[] { "modal_header", "modal_header", "32" },
            new[] { "joy_ring", "joy_ring", "0" }, new[] { "joy_knob", "joy_knob", "0" },
            new[] { "icon_wardrobe", "icon_wardrobe", "0" }, new[] { "icon_pet", "icon_pet", "0" }, new[] { "icon_shop", "icon_shop", "0" },
            new[] { "icon_home", "icon_home", "0" }, new[] { "icon_camera", "icon_camera", "0" }, new[] { "icon_aerial", "icon_aerial", "0" }
        };

        static Shader WorldStylizedShader() => Shader.Find("PartyIsland/WorldStylized") ?? Shader.Find("Standard");

        static Material Solid(string name, Color color, float smoothness = 0.1f)
        {
            var material = new Material(Shader.Find("Standard")) { color = color };
            material.SetFloat("_Glossiness", smoothness);
            return Save(name, material);
        }

        static Material StylizedSolid(string name, Color color, float smoothness = 0.08f, float macroStrength = 0.06f, float rimStrength = 0.16f, float wetScale = 1f)
        {
            var material = new Material(WorldStylizedShader()) { color = color };
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_MacroStrength")) material.SetFloat("_MacroStrength", macroStrength);
            if (material.HasProperty("_RimStrength")) material.SetFloat("_RimStrength", rimStrength);
            if (material.HasProperty("_WetScale")) material.SetFloat("_WetScale", wetScale);
            return Save(name, material);
        }

        static Material StylizedTextured(string name, string texture, float smoothness = 0.06f, Color? tint = null, float macroStrength = 0.11f, float rimStrength = 0.15f)
        {
            var material = new Material(WorldStylizedShader()) { color = tint ?? Color.white };
            material.mainTexture = ArtTexture(texture);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_MacroStrength")) material.SetFloat("_MacroStrength", macroStrength);
            if (material.HasProperty("_RimStrength")) material.SetFloat("_RimStrength", rimStrength);
            return Save(name, material);
        }

        static Material StylizedParkTiled(string name, string texture, Color tint, float smoothness = 0.06f, float macroStrength = 0.08f, float wetScale = 1f)
        {
            var material = new Material(WorldStylizedShader()) { color = tint };
            material.mainTexture = ParkTexture(texture, true, true, false, 512);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_MacroStrength")) material.SetFloat("_MacroStrength", macroStrength);
            if (material.HasProperty("_WetScale")) material.SetFloat("_WetScale", wetScale);
            return Save(name, material);
        }

        static Material CustomShaderMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogError("[派对小岛] 找不到着色器 " + shaderName); return null; }
            if (ShaderUtil.ShaderHasError(shader))
            {
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                    Debug.LogError("[派对小岛] 着色器 " + shaderName + " 编译信息：" + message.severity + " 第 " + message.line + " 行 " + message.message);
                return null;
            }
            return Save(name, new Material(shader));
        }

        static Texture2D ArtTexture(string name, bool repeat = true)
        {
            string path = Art + "Textures/" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少程序生成的贴图 " + path + "，先运行 tools/gen_textures.py"); return null; }
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// 天气用的贴图（Tools/gen_weather_textures.py）。导入设置和场景贴图不同：
        /// 云噪声当数据用（关 sRGB、Repeat、开 Mip、不压缩）；雨丝和水花 Clamp + 透明；彩虹色带 Clamp、关 Mip。
        /// </summary>
        static Texture2D WeatherTexture(string name, bool repeat, bool data, bool mip)
        {
            string path = Art + "Textures/" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少天气贴图 " + path + "，先运行 Tools/gen_weather_textures.py"); return null; }
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.sRGBTexture = !data;
            importer.alphaIsTransparency = !data;
            importer.mipmapEnabled = mip;
            importer.anisoLevel = 1;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 512;
            importer.textureCompression = data ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>用自写着色器建材质；着色器找不到或编译有错都算缺失（返回 null）。</summary>
        static Material WeatherMaterial(string name, string shaderName, string textureProperty, Texture2D texture)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogError("[派对小岛] 找不到着色器 " + shaderName); return null; }
            if (ShaderUtil.ShaderHasError(shader))
            {
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                    Debug.LogError("[派对小岛] 着色器 " + shaderName + " 编译信息：" + message.severity + " 第 " + message.line + " 行 " + message.message);
                return null;
            }
            if (texture == null) return null;
            var material = new Material(shader);
            material.SetTexture(textureProperty, texture);
            return Save(name, material);
        }

        /// <summary>带贴图的哑光材质。tiling 是“每米重复几次”，场景搭建时再按物体尺寸换算。</summary>
        static Material Textured(string name, string texture, float smoothness = 0.05f, Color? tint = null)
        {
            var material = new Material(Shader.Find("Standard")) { color = tint ?? Color.white };
            material.mainTexture = ArtTexture(texture);
            material.SetFloat("_Glossiness", smoothness);
            return Save(name, material);
        }

        static Material Blend(string name, string texture, Color tint)
        {
            var material = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
            material.mainTexture = ArtTexture(texture, false);
            material.SetColor("_TintColor", tint);
            return Save(name, material);
        }

        static Texture2D ParkTexture(string name, bool repeat, bool srgb, bool alpha, int maxSize = 512, bool clampVOnly = false)
        {
            string path = Art + "Textures/" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少游乐园贴图 " + path); return null; }
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaIsTransparency = alpha;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = repeat ? 4 : 1;
            importer.maxTextureSize = maxSize;
            if (clampVOnly)
            {
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
            }
            else
            {
                importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material ParkTiled(string name, string texture, Color tint, float smoothness = 0.06f)
        {
            var material = new Material(Shader.Find("Standard")) { color = tint };
            material.mainTexture = ParkTexture(texture, true, true, false, 512);
            material.SetFloat("_Glossiness", smoothness);
            return Save(name, material);
        }

        static Material ParkCutout(string name, string texture, float smoothness = 0.08f)
        {
            var material = new Material(Shader.Find("Standard")) { color = Color.white };
            material.mainTexture = ParkTexture(texture, false, true, true, 1024);
            material.SetFloat("_Mode", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.SetFloat("_Glossiness", smoothness);
            material.EnableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 2450;
            return Save(name, material);
        }

        static Material ParkTransparent(string name, Color color, float alpha, float smoothness, Texture2D tex, bool transparentMode)
        {
            var material = new Material(Shader.Find("Standard"));
            color.a = alpha;
            material.color = color;
            if (tex != null) material.mainTexture = tex;
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Mode", transparentMode ? 3f : 2f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", transparentMode ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            if (transparentMode)
            {
                material.DisableKeyword("_ALPHABLEND_ON");
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            else
            {
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            material.renderQueue = 3000;
            return Save(name, material);
        }

        static Color HexRgb(string hex)
        {
            if (ColorUtility.TryParseHtmlString("#" + hex, out Color c)) return c;
            return Color.white;
        }

        static AudioClip LoadParkAudio(string fileName, AudioClipLoadType loadType, AudioCompressionFormat format, float quality = 0.65f)
        {
            string path = Art + "Audios/" + fileName + ".wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少游乐园声音 " + path); return null; }
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            if (s.loadType != loadType || s.compressionFormat != format)
            {
                s.loadType = loadType;
                s.compressionFormat = format;
                s.quality = quality;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static AudioClip LoadGmsAudio(string relative, AudioClipLoadType loadType, AudioCompressionFormat format, float quality = 0.65f)
        {
            string path = (relative.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase) || relative.EndsWith(".mp3", System.StringComparison.OrdinalIgnoreCase))
                ? Gms + relative
                : Gms + relative + ".mp3";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少 gmsassets 声音 " + path); return null; }
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            if (s.loadType != loadType || s.compressionFormat != format)
            {
                s.loadType = loadType;
                s.compressionFormat = format;
                s.quality = quality;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static AudioClip LoadDirectAudio(string path, AudioClipLoadType loadType, AudioCompressionFormat format, float quality = 0.55f)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少音频资源 " + path); return null; }
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            if (s.loadType != loadType || s.compressionFormat != format)
            {
                s.loadType = loadType;
                s.compressionFormat = format;
                s.quality = quality;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static string EnsureCheckeredTexture()
        {
            string path = Art + "Textures/track_checkered.png";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            const int size = 128;
            const int cell = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool white = ((x / cell) + (y / cell)) % 2 == 0;
                    pixels[y * size + x] = white ? new Color32(246, 248, 252, 255) : new Color32(34, 40, 52, 255);
                }
            }
            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            return path;
        }

        static void PutSound(PartyCatalog catalog, string name, IList<AudioClip> clips)
        {
            if (clips == null || clips.Count == 0) return;
            catalog.sounds.RemoveAll(x => x.name == name);
            catalog.sounds.Add(new PartyCatalog.Sound { name = name, clips = new List<AudioClip>(clips).ToArray() });
        }

        static Sprite GmsSprite(string relative, int maxSize = 256)
        {
            string path = Gms + relative + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("[派对小岛] 缺少 gmsassets 图片 " + path); return null; }
            importer.textureType = TextureImporterType.Sprite;
            int border = relative.Contains("btn_") || relative.Contains("button") ? 16 : (relative.Contains("sliced") || relative.Contains("Frames/") ? 10 : 0);
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = maxSize;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void PutSprite(PartyCatalog catalog, string name, Sprite sprite)
        {
            if (sprite == null) return;
            catalog.sprites.RemoveAll(x => x.name == name);
            catalog.sprites.Add(new PartyCatalog.NamedSprite { name = name, sprite = sprite });
        }

        static Sprite EnsureNightMoonSprite()
        {
            string path = Art + "UI/weather_night.png";
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            var outerCenter = new Vector2(30f, 32f);
            var cutCenter = new Vector2(40f, 37f);
            var starA = new Vector2(47f, 47f);
            var starB = new Vector2(52f, 26f);
            var moonColor = new Color(1.00f, 0.94f, 0.72f, 1f);
            var starColor = new Color(0.94f, 0.98f, 1.00f, 1f);

            float StarAlpha(Vector2 p, Vector2 c, float r)
            {
                float ax = Mathf.Abs(p.x - c.x), ay = Mathf.Abs(p.y - c.y);
                float cross = Mathf.Max(
                    Mathf.Clamp01(1f - ax / (r * 0.26f)) * Mathf.Clamp01(1f - ay / r),
                    Mathf.Clamp01(1f - ay / (r * 0.26f)) * Mathf.Clamp01(1f - ax / r));
                float core = Mathf.Clamp01(1f - Vector2.Distance(p, c) / (r * 0.36f));
                return Mathf.Clamp01(Mathf.Max(cross, core));
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float dOuter = Vector2.Distance(p, outerCenter);
                    float dCut = Vector2.Distance(p, cutCenter);
                    float outerAlpha = 1f - Mathf.SmoothStep(19.5f, 21.0f, dOuter);
                    float cutMask = Mathf.SmoothStep(16.5f, 18.0f, dCut);
                    float moonA = outerAlpha * cutMask;
                    float starAVal = Mathf.Max(StarAlpha(p, starA, 6.5f), StarAlpha(p, starB, 4.5f));
                    float alpha = Mathf.Clamp01(Mathf.Max(moonA, starAVal));
                    Color rgb = starAVal > moonA ? starColor : moonColor;
                    rgb.a = alpha;
                    pixels[y * size + x] = rgb;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteBorder = Vector4.zero;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static string EnsureHeartTexture()
        {
            string path = Art + "Textures/fx_heart.png";
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - size * 0.5f) / (size * 0.30f);
                    float ny = (y + 0.5f - size * 0.43f) / (size * 0.30f);
                    float eq = Mathf.Pow(nx * nx + ny * ny - 1f, 3f) - nx * nx * ny * ny * ny;
                    float t = Mathf.Clamp01(Mathf.InverseLerp(-0.06f, 0.08f, eq));
                    float alpha = 1f - t * t * (3f - 2f * t);
                    if (Mathf.Abs(nx) > 1.48f || Mathf.Abs(ny) > 1.48f) alpha = 0f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return path;
        }

        static Material Particle(string name, string texture, Color tint)
        {
            var material = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            if (material.mainTexture == null) Debug.LogError("[派对小岛] 缺少贴图 " + texture);
            material.SetColor("_TintColor", tint);
            return Save(name, material);
        }

        static Material ParticleAdditive(string name, string texture, Color tint)
        {
            var material = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            if (material.mainTexture == null) Debug.LogError("[派对小岛] 缺少贴图 " + texture);
            material.SetColor("_TintColor", tint);
            return Save(name, material);
        }

        static Material Save(string name, Material material)
        {
            // mat_ 前缀：材质文件和同名贴图共存时 YooAsset 按文件名定址会撞名，运行时用不到文件名所以加前缀避开。
            string path = Generated + "Materials/mat_" + name + ".mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static string WhiteTexture()
        {
            string path = Art + "Textures/white.png";
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var pixels = new Color32[64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            return path;
        }

        static void EnsureAlwaysIncludedShaders()
        {
            Object[] assetsAtPath = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assetsAtPath == null || assetsAtPath.Length == 0 || assetsAtPath[0] == null) return;
            var so = new SerializedObject(assetsAtPath[0]);
            SerializedProperty prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return;

            var existing = new HashSet<Shader>();
            for (int i = 0; i < prop.arraySize; i++)
            {
                Shader s = prop.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s != null) existing.Add(s);
            }

            string[] required =
            {
                "Standard",
                "Legacy Shaders/Particles/Additive",
                "Legacy Shaders/Particles/Additive (Soft)",
                "Legacy Shaders/Particles/Alpha Blended",
                "Legacy Shaders/Particles/Alpha Blended Premultiply",
                "Mobile/Particles/Additive",
                "Mobile/Particles/Alpha Blended",
                "Particles/Standard Unlit",
                "Skybox/Panoramic",
                "Custom/EVP Tire Marks",
                "Custom/EVP Particles Alpha Blended Shadows"
            };

            bool changed = false;
            foreach (string shaderName in required)
            {
                Shader s = Shader.Find(shaderName);
                if (s == null || existing.Contains(s)) continue;
                int idx = prop.arraySize;
                prop.InsertArrayElementAtIndex(idx);
                prop.GetArrayElementAtIndex(idx).objectReferenceValue = s;
                existing.Add(s);
                changed = true;
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        [MenuItem("LobbySync/派对小岛/生成资源目录和场景")]
        public static void Build()
        {
            EnsureAlwaysIncludedShaders();
            Directory.CreateDirectory(Generated + "Materials");
            AssetDatabase.Refresh();
            var catalog = ScriptableObject.CreateInstance<PartyCatalog>();
            int missing = 0;

            var characters = new List<GameObject>();
            characters.AddRange(PartyAvatarBuilder.BuildAll());
            if (characters.Count == 0)
            {
                Debug.LogError("[派对小岛] 模块化角色生成失败，回退到 Kenney 角色");
                foreach (string name in Characters)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "Platformer/" + name + ".fbx");
                    if (prefab == null) { Debug.LogError("[派对小岛] 缺少角色 " + name); missing++; continue; }
                    characters.Add(prefab);
                }
                missing++;
            }
            catalog.characters = characters.ToArray();

            foreach (string name in Models)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "Platformer/" + name + ".fbx");
                if (prefab == null) { Debug.LogError("[派对小岛] 缺少模型 " + name); missing++; continue; }
                catalog.models.Add(new PartyCatalog.Model { name = name, prefab = prefab });
            }

            foreach (ParkModelAsset pm in ParkAssetList.Models)
            {
                string path = Kenney + "Park/" + pm.Pack + "/" + pm.File + ".fbx";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { Debug.LogError("[派对小岛] 缺少游乐园模型 " + path); missing++; continue; }
                catalog.models.Add(new PartyCatalog.Model { name = pm.Name, prefab = prefab });
            }

            Dictionary<string, GameObject> bakedAccessories = PartyAvatarBuilder.BuildAccessories();
            foreach (KeyValuePair<string, GameObject> acc in bakedAccessories)
                catalog.models.Add(new PartyCatalog.Model { name = acc.Key, prefab = acc.Value });

            Dictionary<string, GameObject> bakedPets = PartyPetBuilder.BuildAll();
            foreach (KeyValuePair<string, GameObject> pet in bakedPets)
                catalog.models.Add(new PartyCatalog.Model { name = pet.Key, prefab = pet.Value });
            if (bakedPets.Count < 8) missing += 8 - bakedPets.Count;

            GameObject petHouse = PartyPetBuilder.BuildPetHouse();
            if (petHouse != null) catalog.models.Add(new PartyCatalog.Model { name = "prop_pethouse", prefab = petHouse });
            else missing++;

            for (int i = 0; i < GmsModels.GetLength(0); i++)
            {
                string key = GmsModels[i, 0];
                if (bakedAccessories.ContainsKey(key)) continue;
                string path = Gms + GmsModels[i, 1];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { Debug.LogError("[派对小岛] 缺少 gmsassets 模型 " + path); missing++; continue; }
                catalog.models.Add(new PartyCatalog.Model { name = key, prefab = prefab });
            }

            for (int i = 0; i < Sounds.GetLength(0); i++)
            {
                string prefix = Kenney + "Audio/" + Sounds[i, 1];
                var clips = new List<AudioClip>();
                foreach (string file in Directory.GetFiles(Path.GetDirectoryName(prefix), Path.GetFileName(prefix) + "*.ogg"))
                    clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(file.Replace('\\', '/')));
                if (clips.Count == 0) { Debug.LogError("[派对小岛] 缺少音效 " + prefix); missing++; }
                catalog.sounds.Add(new PartyCatalog.Sound { name = Sounds[i, 0], clips = clips.ToArray() });
            }

            // 代码合成的声音（tools/gen_audio.py）。同名的会追加到已有的变体后面。
            for (int i = 0; i < GeneratedSounds.GetLength(0); i++)
            {
                string path = Art + "Audios/" + GeneratedSounds[i, 1] + ".wav";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) { Debug.LogError("[派对小岛] 缺少合成的声音 " + path + "，先运行 tools/gen_audio.py"); missing++; continue; }
                var audioImporter = AssetImporter.GetAtPath(path) as AudioImporter;
                if (audioImporter != null && (GeneratedSounds[i, 1].StartsWith("music") || GeneratedSounds[i, 1].StartsWith("weather_")) && !audioImporter.defaultSampleSettings.loadType.Equals(AudioClipLoadType.CompressedInMemory))
                {
                    AudioImporterSampleSettings settings = audioImporter.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.CompressedInMemory;
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    settings.quality = 0.6f;
                    audioImporter.defaultSampleSettings = settings;
                    audioImporter.SaveAndReimport();
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
                catalog.sounds.RemoveAll(x => x.name == GeneratedSounds[i, 0]);
                catalog.sounds.Add(new PartyCatalog.Sound { name = GeneratedSounds[i, 0], clips = new[] { clip } });
            }

            // 真实录音覆盖程序合成/Kenney 槽位：音乐和环境声 Streaming+Vorbis，短反馈 DecompressOnLoad+ADPCM。
            for (int i = 0; i < RealSounds.GetLength(0); i++)
            {
                string name = RealSounds[i, 0];
                bool longLoop = name.StartsWith("music") || name.StartsWith("weather_") || name == "ambience" || name == "sfx_beach_waves" || name == "sfx_campfire_loop";
                AudioClip clip = LoadGmsAudio(RealSounds[i, 1], longLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad,
                    longLoop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM, longLoop ? 0.62f : 0.45f);
                if (clip == null) { missing++; continue; }
                PutSound(catalog, name, new[] { clip });
            }

            var petCoos = new List<AudioClip>();
            foreach (string file in RealPetCoo)
            {
                AudioClip clip = LoadGmsAudio("Audio/Pets/" + file, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.55f);
                if (clip == null) missing++;
                else petCoos.Add(clip);
            }
            if (petCoos.Count > 0) PutSound(catalog, "pet_coo", petCoos);

            var petJumps = new List<AudioClip>();
            foreach (string file in RealPetJump)
            {
                AudioClip clip = LoadGmsAudio("Audio/Pets/" + file, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.55f);
                if (clip == null) missing++;
                else petJumps.Add(clip);
            }
            if (petJumps.Count > 0) PutSound(catalog, "pet_jump", petJumps);

            // 脚步：固定变体顺序对应地表（草地/木头/石头/泥沙滩），画面层按脚下地表选。
            var realSteps = new List<AudioClip>();
            foreach (string file in RealFootsteps)
            {
                AudioClip clip = LoadGmsAudio("Audio/Footsteps/" + file, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.45f);
                if (clip == null) missing++;
                else realSteps.Add(clip);
            }
            if (realSteps.Count == RealFootsteps.Length) PutSound(catalog, "step", realSteps);

            for (int i = 0; i < EvpSounds.GetLength(0); i++)
            {
                AudioClip clip = LoadDirectAudio(EvpAudioRoot + EvpSounds[i, 1], AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.52f);
                if (clip == null) missing++;
                else PutSound(catalog, EvpSounds[i, 0], new[] { clip });
            }

            // 雷声换成真实录音；保留 3 个槽位（近/中/远），远景复用较柔和的第二声。
            var realThunder = new List<AudioClip>();
            foreach (string file in RealThunder)
            {
                AudioClip clip = LoadGmsAudio("Audio/Environment/" + file, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.5f);
                if (clip == null) missing++;
                else realThunder.Add(clip);
            }
            if (realThunder.Count == RealThunder.Length) PutSound(catalog, "weather_thunder", realThunder);

            // 雷声：3 个变体放在同一个名字下（短音效，Decompress On Load 即默认设置）。
            var thunder = new List<AudioClip>();
            foreach (string file in WeatherThunder)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "Audios/" + file + ".wav");
                if (clip == null) { Debug.LogError("[派对小岛] 缺少雷声 " + file + "，先运行 Tools/gen_weather_audio.py"); missing++; continue; }
                thunder.Add(clip);
            }
            if (!catalog.sounds.Exists(x => x.name == "weather_thunder"))
                catalog.sounds.Add(new PartyCatalog.Sound { name = "weather_thunder", clips = thunder.ToArray() });

            // 游乐园音效（Staging/ParkArt）：音乐 Streaming+Vorbis，循环与短音效 DecompressOnLoad+ADPCM
            foreach (string m in ParkMusic)
            {
                AudioClip clip = LoadParkAudio(m, AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis);
                if (clip == null) { missing++; continue; }
                catalog.sounds.Add(new PartyCatalog.Sound { name = m, clips = new[] { clip } });
            }
            foreach (string l in ParkLoopSounds)
            {
                AudioClip clip = LoadParkAudio(l, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
                if (clip == null) { missing++; continue; }
                catalog.sounds.Add(new PartyCatalog.Sound { name = l, clips = new[] { clip } });
            }
            foreach (string o in ParkOneShotSounds)
            {
                AudioClip clip = LoadParkAudio(o, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
                if (clip == null) { missing++; continue; }
                catalog.sounds.Add(new PartyCatalog.Sound { name = o, clips = new[] { clip } });
            }
            var boings = new List<AudioClip>();
            foreach (string b in ParkTrampolineSounds)
            {
                AudioClip clip = LoadParkAudio(b, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
                if (clip == null) { missing++; continue; }
                boings.Add(clip);
            }
            if (boings.Count > 0) catalog.sounds.Add(new PartyCatalog.Sound { name = "park_trampoline_boing", clips = boings.ToArray() });
            var glassSteps = new List<AudioClip>();
            foreach (string g in ParkGlassStepSounds)
            {
                AudioClip clip = LoadParkAudio(g, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
                if (clip == null) { missing++; continue; }
                glassSteps.Add(clip);
            }
            if (glassSteps.Count > 0) catalog.sounds.Add(new PartyCatalog.Sound { name = "park_glass_step", clips = glassSteps.ToArray() });

            var pianoNotes = new List<AudioClip>(8);
            for (int pIdx = 0; pIdx < 8; pIdx++)
            {
                AudioClip clip = LoadParkAudio("piano_note_" + pIdx, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.7f);
                if (clip == null) missing++;
                else pianoNotes.Add(clip);
            }
            if (pianoNotes.Count > 0) PutSound(catalog, "piano_note", pianoNotes);

            for (int i = 0; i < Sprites.GetLength(0); i++)
            {
                string path = Kenney + Sprites[i, 1] + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) { Debug.LogError("[派对小岛] 缺少图片 " + path); missing++; continue; }
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteBorder = new Vector4(14f, 16f, 14f, 14f);
                importer.SaveAndReimport();
                catalog.sprites.Add(new PartyCatalog.NamedSprite { name = Sprites[i, 0], sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path) });
            }

            // 代码绘制的界面素材（tools/gen_ui.py）：名字 -> 文件名、九宫格边距。同名的会覆盖上面 Kenney 的。
            foreach (string[] item in UiSprites)
            {
                string path = Art + "UI/" + item[1] + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) { Debug.LogError("[派对小岛] 缺少界面图片 " + path + "，先运行 tools/gen_ui.py"); missing++; continue; }
                float border = float.Parse(item[2], System.Globalization.CultureInfo.InvariantCulture);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteBorder = new Vector4(border, border, border, border);
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                catalog.sprites.RemoveAll(x => x.name == item[0]);
                catalog.sprites.Add(new PartyCatalog.NamedSprite { name = item[0], sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path) });
            }

            // 小地图底图、箭头与 11 个设施图标
            foreach (string mapSprite in ParkMapSprites)
            {
                string path = Art + "UI/" + mapSprite + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) { Debug.LogError("[派对小岛] 缺少地图图片 " + path); missing++; continue; }
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteBorder = Vector4.zero;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                catalog.sprites.RemoveAll(x => x.name == mapSprite);
                catalog.sprites.Add(new PartyCatalog.NamedSprite { name = mapSprite, sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path) });
            }

            // gmsassets 卡通表情、天气图标、名次奖牌和徽章。
            PutSprite(catalog, "emote_1", GmsSprite("UI/Emojis/Emoji-Body_Thumbs_Up"));
            PutSprite(catalog, "emote_2", GmsSprite("UI/Emojis/Emoji-Body_Thumbs_Down"));
            PutSprite(catalog, "emote_3", GmsSprite("UI/Emojis/Emoji-Face_Celebrate"));
            PutSprite(catalog, "emote_4", GmsSprite("UI/Emojis/Emoji-Body_Hand_Wave"));
            PutSprite(catalog, "emote_party", GmsSprite("UI/Emojis/Emoji-Object_Party_Popper"));
            PutSprite(catalog, "weather_sunny", GmsSprite("UI/Icons/Icn_Emoji-sun"));
            PutSprite(catalog, "weather_cloudy", GmsSprite("UI/Icons/Cloud_Puff"));
            PutSprite(catalog, "weather_rain", GmsSprite("UI/Icons/Icn_Emoji-cloud-storm"));
            PutSprite(catalog, "weather_windy", GmsSprite("UI/Icons/Emoji-Nature_Water_Wave"));
            PutSprite(catalog, "weather_thunder", GmsSprite("UI/Icons/Emoji-Symbols_Lightning"));
            PutSprite(catalog, "weather_rainbow", GmsSprite("UI/Icons/Emoji-Nature_Rainbow"));
            PutSprite(catalog, "weather_night", EnsureNightMoonSprite());
            PutSprite(catalog, "rank_1", GmsSprite("UI/Ranking/rank_1"));
            PutSprite(catalog, "rank_2", GmsSprite("UI/Ranking/rank_2"));
            PutSprite(catalog, "rank_3", GmsSprite("UI/Ranking/rank_3"));
            PutSprite(catalog, "badge_gold", GmsSprite("UI/Badges/HeroBadge-Gold"));
            PutSprite(catalog, "badge_amethyst", GmsSprite("UI/Badges/HeroBadge-Amethyst"));
            PutSprite(catalog, "ui_window", GmsSprite("UI/Frames/window_sliced"));
            PutSprite(catalog, "ui_frame_bg", GmsSprite("UI/Frames/frame_bg_sliced"));
            PutSprite(catalog, "ui_banner", GmsSprite("UI/Frames/banner"));
            PutSprite(catalog, "ui_button_blue", GmsSprite("UI/Frames/btn_large_blue"));
            PutSprite(catalog, "ui_button_orange", GmsSprite("UI/Frames/btn_large_orange"));
            PutSprite(catalog, "ui_button_green", GmsSprite("UI/Frames/btn_small_green"));
            PutSprite(catalog, "nameplate_blue", GmsSprite("UI/Nameplates/blue_comic", 1024));
            PutSprite(catalog, "nameplate_pink", GmsSprite("UI/Nameplates/pink_hearts", 1024));
            PutSprite(catalog, "nameplate_yellow", GmsSprite("UI/Nameplates/yellow_stars", 1024));
            PutSprite(catalog, "nameplate_sky", GmsSprite("UI/Nameplates/skyblue_sky", 1024));

            // Batch 3: 商场 20 件商品、家园家具、街机萌宠头像与通用功能 2D 图标（限 256px 控制显存）。
            for (int i = 1; i <= 20; i++)
                PutSprite(catalog, "shop_item_" + i, GmsSprite("UI/Shop/shop_item_" + i, 256));
            string[] homeIcons =
            {
                "home_ico_bed", "home_ico_couch", "home_ico_chair", "home_ico_table", "home_ico_lamp",
                "home_ico_book", "home_ico_fire", "home_ico_plant", "home_ico_house", "home_ico_window",
                "home_ico_bear", "home_ico_wardrobe", "home_ico_kitchen"
            };
            for (int i = 0; i < homeIcons.Length; i++)
                PutSprite(catalog, homeIcons[i], GmsSprite("UI/Home/" + homeIcons[i], 256));
            for (int i = 0; i < 8; i++)
                PutSprite(catalog, "arcade_pet_" + i, GmsSprite("UI/Arcade/arcade_pet_" + i, 256));
            PutSprite(catalog, "icon_camera", GmsSprite("UI/Icons/icon_camera", 128));
            PutSprite(catalog, "icon_coin_pile", GmsSprite("UI/Icons/icon_coin_pile", 128));
            PutSprite(catalog, "icon_chest_epic", GmsSprite("UI/Icons/icon_chest_epic", 128));

            catalog.uiFont = AssetDatabase.LoadAssetAtPath<Font>(Gms + "Fonts/ZhanKuKuaiLeTi2016.ttf");
            if (catalog.uiFont == null) { Debug.LogError("[派对小岛] 缺少内置中文字体 " + Gms + "Fonts/ZhanKuKuaiLeTi2016.ttf"); missing++; }
            catalog.numberFont = AssetDatabase.LoadAssetAtPath<Font>(Gms + "Fonts/Acme-Regular.ttf");
            if (catalog.numberFont == null) { Debug.LogError("[派对小岛] 缺少数字字体 " + Gms + "Fonts/Acme-Regular.ttf"); missing++; }

            var sky = new Material(Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex", ArtTexture("sky_panorama"));
            sky.SetFloat("_Exposure", 1f);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));

            // 自然写实海面 PartyIsland/Water：三段深浅渐层、有机近岸、菲涅尔反射与天气/昼夜联动。
            Texture2D oceanWaveTex = ArtTexture("water");
            Texture2D cloudNoiseTex = WeatherTexture("weather_cloud_noise", true, true, true);
            Texture2D causticsTex = ParkTexture("park_caustics", true, false, false, 512);
            var water = new Material(Shader.Find("PartyIsland/Water"));
            water.mainTexture = oceanWaveTex;
            if (cloudNoiseTex != null) water.SetTexture("_FoamTex", cloudNoiseTex);
            water.SetColor("_Deep", new Color(0.042f, 0.145f, 0.255f, 1f));
            water.SetColor("_Mid", new Color(0.075f, 0.295f, 0.395f, 1f));
            water.SetColor("_Shallow", new Color(0.175f, 0.505f, 0.535f, 1f));
            water.SetColor("_Foam", new Color(0.88f, 0.93f, 0.95f, 1f));
            water.SetFloat("_ShoreWidth", 4.8f);
            water.SetVector("_IslandA", new Vector4(0f, 0f, 16f, 12f));
            water.SetVector("_IslandB", new Vector4(27f, 0f, 3f, 4f));
            water.SetVector("_IslandC", new Vector4(54f, 0f, 20f, 20f));
            water.SetVector("_IslandD", new Vector4(-45f, 0f, 21f, 20f));
            // 北侧“天空浮岛”悬浮于海面上空，只为北桥桥墩保留浪花，浮岛下方保持纯净深海
            water.SetVector("_IslandE", new Vector4(0f, 16f, 2f, 4f));
            // 南侧“阳光商场岛”与南栈桥浪花（抵消 3.1m 岛崖透视遮挡，确保四面海岸均呈碧绿浅滩+白浪）
            water.SetVector("_IslandF", new Vector4(0f, -36f, 25.6f, 19.4f));
            water.SetVector("_IslandG", new Vector4(-1.25f, -16f, 3.0f, 4.8f));
            water.SetVector("_IslandH", new Vector4(43.0f, -37.0f, 14.5f, 13.5f));
            water.SetVector("_IslandI", new Vector4(25.5f, -34.0f, 4.0f, 2.8f));
            // 7号“极速赛车岛” + 连海滨大桥（原西南田径岛已移除，_IslandJ/K/L 移至远海避免原点幽灵泡沫）
            water.SetVector("_IslandJ", new Vector4(-9999f, -9999f, 0.1f, 0.1f));
            water.SetVector("_IslandK", new Vector4(-9999f, -9999f, 0.1f, 0.1f));
            water.SetVector("_IslandL", new Vector4(-9999f, -9999f, 0.1f, 0.1f));
            water.SetVector("_IslandM", new Vector4(-70.0f, 62.0f, 46.0f, 34.0f));
            water.SetVector("_IslandN", new Vector4(-33.0f, 24.0f, 3.5f, 4.5f));

            string particles = Kenney + "Particles/";
            var materials = new Dictionary<string, Material>
            {
                { "sky", Save("sky", sky) },
                { "grass", StylizedTextured("grass", "grass", 0.04f, new Color(0.90f, 0.96f, 0.84f), 0.14f, 0.15f) },
                { "dirt", StylizedTextured("dirt", "cliff", 0.05f, Color.white, 0.12f, 0.12f) },
                { "sand", StylizedTextured("sand", "sand", 0.05f, new Color(0.97f, 0.92f, 0.82f), 0.11f, 0.14f) },
                { "path", StylizedTextured("path", "path", 0.06f, new Color(0.94f, 0.93f, 0.91f), 0.08f, 0.14f) },
                { "conveyor", Textured("conveyor", "conveyor", 0.3f) },
                { "pad_stripes", Textured("pad_stripes", "pad_stripes", 0.3f) },
                { "hazard", Textured("hazard", "hazard", 0.2f) },
                { "arena_line", Textured("arena_line", "arena_line") },
                { "white", Solid("white", Color.white) },
                { "wood", StylizedSolid("wood", new Color(0.84f, 0.62f, 0.40f), 0.08f, 0.06f, 0.14f) },
                { "coral", StylizedSolid("coral", new Color(1f, 0.46f, 0.54f), 0.25f, 0.04f, 0.22f) },
                { "gold", StylizedSolid("gold", new Color(1f, 0.81f, 0.28f), 0.65f, 0.03f, 0.24f) },
                { "mint", StylizedSolid("mint", new Color(0.35f, 0.85f, 0.79f), 0.25f, 0.04f, 0.22f) },
                { "far_island", StylizedSolid("far_island", new Color(0.55f, 0.78f, 0.72f), 0.06f, 0.08f, 0.18f) },
                { "blob_shadow", Blend("blob_shadow", "blob_shadow", new Color(0.5f, 0.5f, 0.5f, 0.42f)) },
                { "glow", Blend("glow", "glow", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "ring", Blend("ring", "ring", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "stone", StylizedTextured("stone", "stone", 0.05f, new Color(0.88f, 0.90f, 0.93f), 0.10f, 0.14f) },
                { "stone_top", StylizedTextured("stone_top", "stone_top", 0.05f, new Color(0.90f, 0.92f, 0.90f), 0.09f, 0.14f) },
                { "dark", StylizedSolid("dark", new Color(0.28f, 0.31f, 0.38f), 0.08f, 0.04f, 0.14f) },
                { "pad", StylizedSolid("pad", new Color(0.98f, 0.48f, 0.58f), 0.2f, 0.04f, 0.22f) },
                { "water", Save("water", water) },
                { "ball_a", Textured("ball_a", "ball_a", 0.55f) },
                { "ball_c", Textured("ball_c", "ball_c", 0.55f) },
                { "ball_b", Textured("ball_b", "ball_b", 0.55f) },
                { "marker", Particle("marker", particles + "circle_03.png", new Color(1f, 0.85f, 0.2f, 0.5f)) },
                { "fx_smoke", Particle("fx_smoke", particles + "smoke_04.png", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_star", Particle("fx_star", particles + "star_06.png", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_spark", Particle("fx_spark", particles + "spark_04.png", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_circle", Particle("fx_circle", particles + "circle_02.png", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_water_ring", ParticleAdditive("fx_water_ring", particles + "circle_02.png", new Color(0.42f, 0.48f, 0.52f, 0.48f)) },
                { "fx_water_drop", ParticleAdditive("fx_water_drop", particles + "circle_05.png", new Color(0.45f, 0.50f, 0.54f, 0.55f)) },
                { "fx_water_mist", Particle("fx_water_mist", particles + "smoke_07.png", new Color(0.75f, 0.86f, 0.94f, 0.36f)) },
                { "fx_magic", Particle("fx_magic", particles + "magic_03.png", new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_confetti", Particle("fx_confetti", WhiteTexture(), new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_heart", Particle("fx_heart", EnsureHeartTexture(), new Color(0.5f, 0.5f, 0.5f, 0.5f)) },
                { "fx_dressup_star", ParticleAdditive("fx_dressup_star", particles + "star_08.png", new Color(0.50f, 0.46f, 0.28f, 0.50f)) },
                { "night_glow", Save("night_glow", new Material(Shader.Find("PartyIsland/NightGlow"))) },
                { "light_beam", Save("light_beam", new Material(Shader.Find("PartyIsland/LightBeam"))) },
                { "post_process", CustomShaderMaterial("post_process", "Hidden/PartyIsland/PostProcess") },
                { "foliage_wind", CustomShaderMaterial("foliage_wind", "PartyIsland/FoliageWind") },
                { "home_ghost_ok", ParkTransparent("home_ghost_ok", new Color(0.24f, 0.92f, 0.56f), 0.52f, 0.05f, null, false) },
                { "home_ghost_bad", ParkTransparent("home_ghost_bad", new Color(0.98f, 0.34f, 0.34f), 0.55f, 0.05f, null, false) },
                { "home_grid_mat", ParkTransparent("home_grid_mat", new Color(1f, 1f, 1f), 0.38f, 0.02f, null, false) },
                { "track_tartan", StylizedSolid("track_tartan", new Color(0.82f, 0.29f, 0.23f), 0.14f, 0.05f, 0.14f) },
                { "track_asphalt", StylizedSolid("track_asphalt", new Color(0.20f, 0.23f, 0.28f), 0.18f, 0.07f, 0.10f) },
                { "track_curb_red", StylizedSolid("track_curb_red", new Color(0.92f, 0.22f, 0.22f), 0.12f, 0.03f, 0.16f) },
                { "track_curb_white", StylizedSolid("track_curb_white", new Color(0.96f, 0.97f, 0.99f), 0.12f, 0.03f, 0.16f) },
                { "track_boost_pad", StylizedSolid("track_boost_pad", new Color(0.16f, 0.88f, 0.96f), 0.35f, 0.04f, 0.28f) }
            };
            string checkerPath = EnsureCheckeredTexture();
            var checkerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(checkerPath);
            if (checkerTex != null)
            {
                var checkerMat = new Material(WorldStylizedShader()) { mainTexture = checkerTex, color = Color.white };
                if (checkerMat.HasProperty("_Glossiness")) checkerMat.SetFloat("_Glossiness", 0.12f);
                if (checkerMat.HasProperty("_MacroStrength")) checkerMat.SetFloat("_MacroStrength", 0.02f);
                materials["track_checkered"] = Save("track_checkered", checkerMat);
            }
            void CloneEvpMaterial(string key, string relPath, System.Action<Material> patch = null)
            {
                Material src = AssetDatabase.LoadAssetAtPath<Material>(EvpVfxRoot + relPath);
                if (src == null) { Debug.LogError("[派对小岛] 缺少 EVP5 材质 " + EvpVfxRoot + relPath); missing++; return; }
                var mat = new Material(src);
                patch?.Invoke(mat);
                materials[key] = Save(key, mat);
            }
            CloneEvpMaterial("evp_skidmarks", "Tire marks/Skidmarks.mat", m =>
            {
                Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Shader sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (sh != null) m.shader = sh;
                if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.08f, 0.08f, 0.10f, 0.72f));
            });
            CloneEvpMaterial("evp_tire_smoke", "Tire particles/Tire Smoke.mat", m =>
            {
                Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Shader sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (sh != null) m.shader = sh;
                if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.84f, 0.88f, 0.92f, 0.42f));
            });
            // 克隆并修正第三方特效材质（保持 ThirdParty/GmsAssets 原文件只读，清除 _Usedepth 隐身缺陷、压低过曝与暗边）。
            void CloneExternalMaterial(string key, string relative, System.Action<Material> patch)
            {
                Material src = AssetDatabase.LoadAssetAtPath<Material>(Gms + relative);
                if (src == null) { Debug.LogError("[派对小岛] 缺少特效材质 " + Gms + relative); missing++; return; }
                var clone = new Material(src);
                patch?.Invoke(clone);
                materials[key] = Save(key, clone);
            }
            CloneExternalMaterial("fx_circle_rainbow", "Hovl/Resources/Materials/CircleRainbow15cg.mat", m =>
            {
                if (m.HasProperty("_Usedepth")) m.SetFloat("_Usedepth", 0f);
                if (m.HasProperty("_Emission")) m.SetFloat("_Emission", 1.6f);
            });
            CloneExternalMaterial("fx_star_hovl", "Hovl/Resources/Materials/Star12bcg.mat", m =>
            {
                if (m.HasProperty("_Usedepth")) m.SetFloat("_Usedepth", 0f);
                if (m.HasProperty("_Emission")) m.SetFloat("_Emission", 1.8f);
            });
            CloneExternalMaterial("fx_flash", "Hovl/Resources/Materials/Flash30bcg.mat", m =>
            {
                Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Shader addCg = Shader.Find("Hovl/Particles/Add_CenterGlow") ?? Shader.Find("Legacy Shaders/Particles/Additive");
                if (addCg != null) m.shader = addCg;
                if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_Usedepth")) m.SetFloat("_Usedepth", 0f);
                if (m.HasProperty("_Emission")) m.SetFloat("_Emission", 2.0f);
            });
            CloneExternalMaterial("fx_trail", "Hovl/Resources/Materials/Trail55bcg.mat", m =>
            {
                if (m.HasProperty("_Usedepth")) m.SetFloat("_Usedepth", 0f);
                if (m.HasProperty("_Emission")) m.SetFloat("_Emission", 1.6f);
            });
            CloneExternalMaterial("fx_glow", "Hovl/Resources/Materials/Glow1cg.mat", m =>
            {
                if (m.HasProperty("_Usedepth")) m.SetFloat("_Usedepth", 0f);
                if (m.HasProperty("_Emission")) m.SetFloat("_Emission", 2.0f);
            });
            CloneExternalMaterial("fx_coin_sparkle", "CoinPickup/Mat_Sparkle.mat", m =>
            {
                Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Shader add = Shader.Find("Legacy Shaders/Particles/Additive");
                if (add != null) m.shader = add;
                if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.50f, 0.44f, 0.24f, 0.55f));
            });

            foreach (string customName in new[] { "post_process", "foliage_wind" })
                if (!materials.TryGetValue(customName, out Material cm) || cm == null) { Debug.LogError("[派对小岛] 着色器材质缺失 " + customName); missing++; materials.Remove(customName); }

            // 天气（着色器在 AssetRaw/Shaders，随材质进 AssetBundle）。
            materials["weather_sky"] = WeatherMaterial("weather_sky", "PartyIsland/WeatherSky", "_CloudTex", cloudNoiseTex);
            Texture2D panoramicSky = AssetDatabase.LoadAssetAtPath<Texture2D>(Gms + "Sky/HL_Sky3_x4096.png");
            if (materials["weather_sky"] != null && panoramicSky != null)
            {
                materials["weather_sky"].SetTexture("_SkyTex", panoramicSky);
                materials["weather_sky"].SetFloat("_SkyTexAmount", 0.58f);
            }
            materials["weather_rain"] = WeatherMaterial("weather_rain", "PartyIsland/Rain", "_MainTex", WeatherTexture("weather_rain_streak", false, false, true));
            materials["weather_splash"] = WeatherMaterial("weather_splash", "PartyIsland/Rain", "_MainTex", WeatherTexture("weather_splash_atlas", false, false, true));
            materials["weather_rainbow"] = WeatherMaterial("weather_rainbow", "PartyIsland/Rainbow", "_MainTex", WeatherTexture("weather_rainbow_ramp", false, false, false));
            foreach (string weatherName in new[] { "weather_sky", "weather_rain", "weather_splash", "weather_rainbow" })
                if (materials[weatherName] == null) { Debug.LogError("[派对小岛] 天气材质 " + weatherName + " 没建出来"); missing++; materials.Remove(weatherName); }

            // 游乐园材质（ParkAssetList + ParkArt 贴图 + 招牌 Cutout）
            Texture2D glassTex = ParkTexture("park_glass", true, true, true, 512);
            Texture2D wallPaperA = ParkTexture("park_wallpaper_a", true, true, false, 512);
            Texture2D wallPaperB = ParkTexture("park_wallpaper_b", true, true, false, 512);
            Texture2D roofTileTex = ParkTexture("park_roof_tiles", true, true, false, 512);
            materials[ParkAssetList.Glass] = ParkTransparent(ParkAssetList.Glass, HexRgb("BDEBFF"), 0.55f, 0.85f, glassTex, true);
            var poolWater = new Material(Shader.Find("PartyIsland/PoolWater"));
            poolWater.mainTexture = oceanWaveTex;
            if (causticsTex != null) poolWater.SetTexture("_FoamTex", causticsTex);
            poolWater.SetColor("_Shallow", HexRgb("5AF0FA"));
            poolWater.SetColor("_Deep", HexRgb("178BD8"));
            poolWater.SetColor("_Foam", new Color(0.96f, 0.99f, 1f, 1f));
            poolWater.SetFloat("_Tiling", 0.22f);
            poolWater.SetFloat("_Speed", 0.9f);
            poolWater.SetFloat("_DeepEdgeX", 64f);
            poolWater.SetFloat("_DeepDir", 1f);
            poolWater.SetFloat("_MinAlpha", 0.42f);
            poolWater.SetFloat("_MaxAlpha", 0.74f);
            poolWater.SetVector("_PoolBounds", new Vector4(65f, -12f, 8f, 7f));
            materials[ParkAssetList.PoolWater] = Save(ParkAssetList.PoolWater, poolWater);

            var lagoonWater = new Material(Shader.Find("PartyIsland/PoolWater"));
            lagoonWater.mainTexture = oceanWaveTex;
            if (causticsTex != null) lagoonWater.SetTexture("_FoamTex", causticsTex);
            lagoonWater.SetColor("_Shallow", HexRgb("5DF4EA"));
            lagoonWater.SetColor("_Deep", HexRgb("128FCC"));
            lagoonWater.SetColor("_Foam", new Color(0.96f, 0.99f, 1f, 1f));
            lagoonWater.SetFloat("_Tiling", 0.18f);
            lagoonWater.SetFloat("_Speed", 0.85f);
            lagoonWater.SetFloat("_DeepEdgeX", -51f);
            lagoonWater.SetFloat("_DeepDir", -1f);
            lagoonWater.SetFloat("_MinAlpha", 0.40f);
            lagoonWater.SetFloat("_MaxAlpha", 0.74f);
            lagoonWater.SetVector("_PoolBounds", new Vector4(-53.5f, 0f, 9.5f, 12f));
            materials["beach_lagoon_water"] = Save("beach_lagoon_water", lagoonWater);

            var basinWater = new Material(Shader.Find("PartyIsland/PoolWater"));
            basinWater.mainTexture = oceanWaveTex;
            if (causticsTex != null) basinWater.SetTexture("_FoamTex", causticsTex);
            basinWater.SetColor("_Shallow", HexRgb("5DF0FA"));
            basinWater.SetColor("_Deep", HexRgb("26AEE8"));
            basinWater.SetColor("_Foam", new Color(0.96f, 0.99f, 1f, 1f));
            basinWater.SetFloat("_Tiling", 0.35f);
            basinWater.SetFloat("_Speed", 1.1f);
            basinWater.SetFloat("_DeepDir", 0f);
            basinWater.SetFloat("_MinAlpha", 0.48f);
            basinWater.SetFloat("_MaxAlpha", 0.76f);
            basinWater.SetVector("_PoolBounds", new Vector4(0f, 0f, 1.8f, 1.4f));
            materials["basin_water"] = Save("basin_water", basinWater);

            var wfMat = new Material(Shader.Find("PartyIsland/Waterfall"));
            wfMat.mainTexture = causticsTex != null ? causticsTex : oceanWaveTex;
            if (cloudNoiseTex != null) wfMat.SetTexture("_FoamTex", cloudNoiseTex);
            wfMat.SetColor("_WaterColor", new Color(0.24f, 0.82f, 0.98f, 0.82f));
            wfMat.SetColor("_FoamColor", new Color(0.96f, 0.99f, 1f, 0.96f));
            wfMat.SetFloat("_Speed", 2.2f);
            wfMat.SetFloat("_StreakScale", 2.5f);
            wfMat.SetFloat("_EdgeSoftness", 0.16f);
            wfMat.SetFloat("_FoamBias", 0.18f);
            materials["park_waterfall"] = Save("park_waterfall", wfMat);

            var wfFoamMat = new Material(Shader.Find("PartyIsland/Waterfall"));
            wfFoamMat.mainTexture = causticsTex != null ? causticsTex : oceanWaveTex;
            if (cloudNoiseTex != null) wfFoamMat.SetTexture("_FoamTex", cloudNoiseTex);
            wfFoamMat.SetColor("_WaterColor", new Color(0.55f, 0.92f, 1f, 0.56f));
            wfFoamMat.SetColor("_FoamColor", new Color(0.98f, 0.995f, 1f, 0.95f));
            wfFoamMat.SetFloat("_Speed", 2.75f);
            wfFoamMat.SetFloat("_StreakScale", 3.2f);
            wfFoamMat.SetFloat("_EdgeSoftness", 0.22f);
            wfFoamMat.SetFloat("_FoamBias", 0.34f);
            materials["park_waterfall_foam"] = Save("park_waterfall_foam", wfFoamMat);
            materials[ParkAssetList.FloorWood] = StylizedParkTiled(ParkAssetList.FloorWood, "park_floor_wood", Color.white, 0.06f, 0.05f, 0f);
            materials[ParkAssetList.PoolTile] = StylizedParkTiled(ParkAssetList.PoolTile, "park_pool_tile", Color.white, 0.15f, 0.04f);
            materials["park_bridge_planks"] = StylizedParkTiled("park_bridge_planks", "park_bridge_planks", Color.white, 0.06f, 0.06f);
            materials["park_soft_mat"] = StylizedParkTiled("park_soft_mat", "park_soft_mat", Color.white, 0.05f, 0.05f);
            materials["park_rock"] = StylizedParkTiled("park_rock", "park_rock", Color.white, 0.05f, 0.11f);
            materials[ParkAssetList.FloorTile] = StylizedSolid(ParkAssetList.FloorTile, HexRgb("F2F6FA"), 0.15f, 0.04f, 0.14f, 0f);
            materials[ParkAssetList.PoolEdge] = StylizedSolid(ParkAssetList.PoolEdge, HexRgb("F4FBFF"), 0.15f, 0.04f, 0.14f);
            materials[ParkAssetList.Metal] = Solid(ParkAssetList.Metal, HexRgb("AEB9CC"), 0.5f);
            materials[ParkAssetList.Rope] = Solid(ParkAssetList.Rope, HexRgb("C9A56B"), 0.08f);
            materials[ParkAssetList.Rubber] = Solid(ParkAssetList.Rubber, HexRgb("39465C"), 0.1f);
            materials[ParkAssetList.Trim] = Solid(ParkAssetList.Trim, Color.white, 0.1f);
            materials[ParkAssetList.Trim + ParkAssetList.FadeSuffix] = ParkTransparent(ParkAssetList.Trim + ParkAssetList.FadeSuffix, Color.white, 1f, 0.1f, null, false);
            foreach (ParkMaterialAsset pm in ParkAssetList.Materials)
            {
                if (materials.ContainsKey(pm.Name)) continue;
                bool isFade = pm.Name.EndsWith(ParkAssetList.FadeSuffix);
                bool isRoof = pm.Name.StartsWith(ParkAssetList.RoofPrefix);
                Texture2D tex = isRoof ? roofTileTex : (pm.Name.Contains("_4") ? wallPaperA : wallPaperB);
                if (isFade)
                {
                    materials[pm.Name] = ParkTransparent(pm.Name, HexRgb(pm.Color), pm.Alpha, 0.08f, tex, false);
                }
                else
                {
                    var mat = new Material(WorldStylizedShader()) { color = HexRgb(pm.Color), mainTexture = tex };
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);
                    if (mat.HasProperty("_MacroStrength")) mat.SetFloat("_MacroStrength", isRoof ? 0.07f : 0.05f);
                    materials[pm.Name] = Save(pm.Name, mat);
                }
            }
            foreach (string signTex in ParkSignTextures)
                materials[signTex] = ParkCutout(signTex, signTex);

            for (int avatarIndex = 0; avatarIndex < PartyAvatarBuilder.Count; avatarIndex++)
            {
                string hairName = "avatar_hair_" + avatarIndex;
                Material hairMat = AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/Avatar/" + hairName + ".mat");
                if (hairMat != null) materials[hairName] = hairMat;
                string skinName = "avatar_skin_" + avatarIndex;
                Material skinMat = AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/Avatar/" + skinName + ".mat");
                if (skinMat != null) materials[skinName] = skinMat;
                foreach (string expression in PartyAvatarBuilder.ExpressionNames)
                {
                    string materialName = "avatar_face_" + avatarIndex + "_" + expression;
                    Material faceMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/Avatar/" + materialName + ".mat");
                    if (faceMaterial != null) materials[materialName] = faceMaterial;
                }
            }

            foreach (KeyValuePair<string, Material> pair in PartyPetBuilder.BuildBasePetSkinMaterials())
                materials[pair.Key] = pair.Value;

            foreach (KeyValuePair<string, Material> pair in materials)
                catalog.materials.Add(new PartyCatalog.NamedMaterial { name = pair.Key, material = pair.Value });

            AssetDatabase.DeleteAsset(CatalogPath);
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            AssetDatabase.SaveAssets();

            // 场景只是一个空壳（世界由 PartyWorldView 在代码里搭），保证打包有场景可用
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);

            // 界面窗口 Prefab 一并重新生成；从磁盘重新读 catalog——上面的场景保存会触发 UnloadUnusedAssets，
            // 内存里的 ScriptableObject 实例可能已被卸载变成假 null。
            PartyUIPrefabBuilder.BuildAll(AssetDatabase.LoadAssetAtPath<PartyCatalog>(CatalogPath));

            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene("Assets/Scenes/main.unity", true) };
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
                if (existing.path != ScenePath && existing.path != "Assets/Scenes/main.unity") scenes.Add(existing);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[派对小岛] 资源目录和场景已生成：角色 " + catalog.characters.Length + "，模型 " + catalog.models.Count + "，音效 " + catalog.sounds.Count +
                      "，图片 " + catalog.sprites.Count + "，材质 " + catalog.materials.Count + "，缺失 " + missing);
            if (Application.isBatchMode && missing > 0) EditorApplication.Exit(1);
        }

        /// <summary>YooAsset 离线模式资源构建：DefaultPackage → StreamingAssets。</summary>
        public static bool BuildYooAsset(BuildTarget target = BuildTarget.StandaloneWindows64)
        {
            string pkgRoot = AssetBundleBuilderHelper.GetDefaultBuildOutputRoot() + "/" + target + "/DefaultPackage";
            string versionDir = pkgRoot + "/dev";
            string outputCacheDir = pkgRoot + "/OutputCache";
            if (Directory.Exists(versionDir)) Directory.Delete(versionDir, true);
            if (Directory.Exists(outputCacheDir)) Directory.Delete(outputCacheDir, true);
            var buildParameters = new BuiltinBuildParameters
            {
                BuildOutputRoot = AssetBundleBuilderHelper.GetDefaultBuildOutputRoot(),
                BuildinFileRoot = AssetBundleBuilderHelper.GetStreamingAssetsRoot(),
                BuildPipeline = "BuiltinBuildPipeline",
                BuildBundleType = (int)EBuildBundleType.AssetBundle,
                BuildTarget = target,
                PackageName = "DefaultPackage",
                PackageVersion = "dev",
                EnableSharePackRule = true,
                VerifyBuildingResult = true,
                FileNameStyle = EFileNameStyle.HashName,
                BuildinFileCopyOption = EBuildinFileCopyOption.ClearAndCopyAll,
                BuildinFileCopyParams = "DefaultPackage",
                CompressOption = ECompressOption.LZ4
            };
            var pipeline = new BuiltinBuildPipeline();
            YooAsset.Editor.BuildResult result = pipeline.Run(buildParameters, true);
            Debug.Log("[派对小岛] YooAsset 构建（" + target + "）：" + (result.Success ? "成功" : "失败 " + result.ErrorInfo));
            return result.Success;
        }

        /// <summary>HybridCLR 流程：切换目标平台 → Generate All → 编译热更新 DLL → 拷进 AssetRaw/DLL。</summary>
        public static void BuildHybridDlls(BuildTarget target = BuildTarget.StandaloneWindows64)
        {
#if ENABLE_HYBRIDCLR
            BuildTargetGroup group = target == BuildTarget.Android ? BuildTargetGroup.Android : BuildTargetGroup.Standalone;
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.IL2CPP);
            HybridCLR.Editor.Commands.PrebuildCommand.GenerateAll();
            BuildDLLCommand.BuildAndCopyDlls(target);
#else
            Debug.LogError("[派对小岛] ENABLE_HYBRIDCLR 未定义，先执行 BuildDLLCommand.EnableHybridCLR");
            if (Application.isBatchMode) EditorApplication.Exit(1);
#endif
        }

        /// <summary>HybridCLR 一条龙：Generate All → 编译热更 DLL → 拷 AssetRaw → YooAsset → 打 IL2CPP 开发包到 Windows_dev。</summary>
        public static void BuildDevHybrid()
        {
            BuildHybridDlls(BuildTarget.StandaloneWindows64);
            BuildPlayerImpl(ScriptingImplementation.IL2CPP, OutputExe);
        }

        /// <summary>打 Android 真机可直接安装的离线 APK（IL2CPP + ARM64 + HybridCLR + YooAsset），输出到 Builds/Android/PartyIslandTE.apk。</summary>
        [MenuItem("LobbySync/派对小岛/打 Android APK (IL2CPP+HybridCLR)")]
        public static void BuildAndroidApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            PlayerSettings.productName = "派对小岛";
            PlayerSettings.companyName = "LobbySyncDemo";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lobbysync.partyisland");
            PlayerSettings.bundleVersion = "2.0.0";
            PlayerSettings.Android.bundleVersionCode = 200;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.maxAspectRatio = 2.5f;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
            {
                UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3,
                UnityEngine.Rendering.GraphicsDeviceType.Vulkan
            });
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = true;

            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "UI/app_icon.png");
            if (appIcon != null)
            {
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { appIcon });
                int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
                if (sizes != null && sizes.Length > 0)
                {
                    var icons = new Texture2D[sizes.Length];
                    for (int i = 0; i < sizes.Length; i++) icons[i] = appIcon;
                    PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, icons);
                }
            }

            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            BuildHybridDlls(BuildTarget.Android);
            Build();
            if (!BuildYooAsset(BuildTarget.Android))
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildAppBundle = false;
            const string outputApk = "../Builds/Android/PartyIslandTE.apk";
            string fullApkPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outputApk));
            string outDir = Path.GetDirectoryName(fullApkPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
            if (Directory.Exists(fullApkPath)) Directory.Delete(fullApkPath, true);
            else if (File.Exists(fullApkPath)) File.Delete(fullApkPath);

            UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/main.unity" },
                locationPathName = outputApk,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            Debug.Log("[派对小岛] Android APK 打包结果：" + report.summary.result + "，大小 " + report.summary.totalSize + " 字节，错误 " + report.summary.totalErrors);
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        /// <summary>打 Windows 开发包：热更 DLL → 生成 link.xml → 资源目录 → UI Prefab → YooAsset → 播放器。可 batchmode 调 -executeMethod。</summary>
        [MenuItem("LobbySync/派对小岛/打 Windows 开发包")]
        public static void BuildWindowsPlayer()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
#if ENABLE_HYBRIDCLR
            HybridCLR.Editor.Commands.CompileDllCommand.CompileDll(BuildTarget.StandaloneWindows64);
            HybridCLR.Editor.Commands.LinkGeneratorCommand.GenerateLinkXml(BuildTarget.StandaloneWindows64);
            BuildDLLCommand.CopyHotUpdateAssembliesToAssetPath(BuildTarget.StandaloneWindows64);
            AssetDatabase.Refresh();
#endif
            BuildPlayerImpl(ScriptingImplementation.Mono2x, OutputExe);
        }

        /// <summary>打 Windows IL2CPP 包（HybridCLR 的目标后端），输出到 Builds/Windows_il2cpp/。</summary>
        public static void BuildWindowsPlayerIL2CPP() => BuildPlayerImpl(ScriptingImplementation.IL2CPP, "../Builds/Windows_il2cpp/PartyIslandTE.exe");

        /// <summary>正式发布包（IL2CPP + HybridCLR）：GenerateAll + 拷贝热更与 AOT 元数据 DLL → 打包到 Builds/Windows/PartyIslandTE.exe。</summary>
        [MenuItem("LobbySync/派对小岛/打 Windows 正式包 (IL2CPP+HybridCLR)")]
        public static void BuildWindowsFormalHybrid()
        {
            BuildHybridDlls();
            BuildPlayerImpl(ScriptingImplementation.IL2CPP, "../Builds/Windows/PartyIslandTE.exe");
        }

        static void BuildPlayerImpl(ScriptingImplementation backend, string outputExe)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            Build();
            if (!BuildYooAsset(BuildTarget.StandaloneWindows64))
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            PlayerSettings.productName = "PartyIslandTE";
            PlayerSettings.companyName = "LobbySyncDemo";
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, backend);
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "UI/app_icon.png");
            if (appIcon != null) PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { appIcon });
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/main.unity" },
                locationPathName = outputExe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log("[派对小岛] 打包结果：" + report.summary.result + "，大小 " + report.summary.totalSize + " 字节，错误 " + report.summary.totalErrors);
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
