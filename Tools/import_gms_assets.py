#!/usr/bin/env python3
"""Import the curated gmsassets subset used by PartyIslandTE.

The source asset library is large and mixed-purpose, so this script copies only the
manifest below. Binary assets are copied together with their .meta files; material,
prefab and model-importer GUID references are followed recursively so selected FBX
assets keep their intended textures/materials/shaders.
"""
from __future__ import annotations

import os
import re
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_SOURCE = Path(r"D:\Project\WorkProject\gmsassets\Assets")
SOURCE = Path(os.environ.get("GMSASSETS_ROOT", str(DEFAULT_SOURCE)))
DEST = ROOT / "UnityProject" / "Assets" / "ThirdParty" / "GmsAssets"
INDEX_CACHE = ROOT / "Tools" / ".gmsassets_guid_index.txt"

GUID_RE = re.compile(r"guid:\s*([0-9a-fA-F]{32})")
TEXT_EXTENSIONS = {".mat", ".prefab", ".shader", ".cginc", ".asset", ".controller", ".meta"}


def rel(posix: str) -> Path:
    return Path(*posix.split("/"))


# (source relative path, destination relative path). Directories are copied wholesale.
ENTRIES: list[tuple[str, str]] = [
    # Fonts
    ("AAResources/BuiltIn/Font/ZhanKuKuaiLeTi2016.ttf", "Fonts/ZhanKuKuaiLeTi2016.ttf"),
    ("AAResourcesExtends/UI/Font/Acme-Regular.ttf", "Fonts/Acme-Regular.ttf"),

    # Music and environmental audio
    ("AAResourcesExtends/Music_SFX/Music-festival.mp3", "Audio/Music/Music-festival.mp3"),
    ("AAResourcesExtends/Music_SFX/Muisc-voxel_playground.mp3", "Audio/Music/Muisc-voxel_playground.mp3"),
    ("AAResourcesExtends/Music_SFX/Music-HL_walkaround-21.mp3", "Audio/Music/Music-HL_walkaround-21.mp3"),
    ("AAResourcesExtends/Music_SFX/BGM/BGM-gritster_race.mp3", "Audio/Music/BGM-gritster_race.mp3"),
    ("AAResourcesExtends/Audio/bgm/Arcadia-World.mp3", "Audio/Music/Arcadia-World.mp3"),
    ("AAResourcesExtends/Music_SFX/BGM/BGM-Chanchito.mp3", "Audio/Music/BGM-Chanchito.mp3"),
    ("AAResourcesExtends/Music & SFX/fire-burning-loop.wav", "Audio/Environment/fire-burning-loop.wav"),
    ("AAResourcesExtends/Sounds/Pet-Coo_1.mp3", "Audio/Pets/Pet-Coo_1.mp3"),
    ("AAResourcesExtends/Sounds/Pet-Coo_2.mp3", "Audio/Pets/Pet-Coo_2.mp3"),
    ("AAResourcesExtends/Sounds/Pet-Eat.mp3", "Audio/Pets/Pet-Eat.mp3"),
    ("AAResourcesExtends/Sounds/Pet-Jump_1.mp3", "Audio/Pets/Pet-Jump_1.mp3"),
    ("AAResourcesExtends/Sounds/Pet-Jump_2.mp3", "Audio/Pets/Pet-Jump_2.mp3"),
    ("AAResourcesExtends/Sounds/Pet-Poof.mp3", "Audio/Pets/Pet-Poof.mp3"),
    # Batch 4 Pets 2.0: Cat (full clips), Bearded Dragon, and BasePet 8-color skins.
    ("AAResourcesExtends/Packages/Animal/Cat/CatModel.FBX", "Pets/Cat/CatModel.FBX"),
    ("AAResourcesExtends/Packages/Animal/Cat/CatModel.fbm/cat_diffuse.png", "Pets/Cat/cat_diffuse.png"),
    ("AAResourcesExtends/Packages/Animal/Cat/CatIdle.anim", "Pets/Cat/CatIdle.anim"),
    ("AAResourcesExtends/Packages/Animal/Cat/CatRunning.anim", "Pets/Cat/CatRunning.anim"),
    ("AAResourcesExtends/Packages/Animal/Cat/CatJumping.anim", "Pets/Cat/CatJumping.anim"),
    ("AAResourcesExtends/Packages/Animal/AllColorsForBeardedDragon/RPG_mini_pet_bearded_1226184039_texture_fbx/beaderdDragPet.fbx", "Pets/Lizard/beaderdDragPet.fbx"),
    ("AAResourcesExtends/Packages/Animal/AllColorsForBeardedDragon/RPG_mini_pet_bearded_1226184039_texture_fbx/greenandorangeliz.png", "Pets/Lizard/greenandorangeliz.png"),
    ("AAResourcesExtends/Packages/Animal/AllColorsForBeardedDragon/LizIdle.fbx", "Pets/Lizard/LizIdle.fbx"),
    ("AAResourcesExtends/Packages/Animal/AllColorsForBeardedDragon/LizRun.fbx", "Pets/Lizard/LizRun.fbx"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Red.png", "Pets/BasePet/Skins/BasePet_Base_Red.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Yellow.png", "Pets/BasePet/Skins/BasePet_Base_Yellow.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Green.png", "Pets/BasePet/Skins/BasePet_Base_Green.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Blue.png", "Pets/BasePet/Skins/BasePet_Base_Blue.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Pruple.png", "Pets/BasePet/Skins/BasePet_Base_Pruple.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Orange.png", "Pets/BasePet/Skins/BasePet_Base_Orange.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_Brown.png", "Pets/BasePet/Skins/BasePet_Base_Brown.png"),
    ("AAResourcesExtends/Pet/10ColorsOfPetTextures/BasePet/BasePet_Base_White.png", "Pets/BasePet/Skins/BasePet_Base_White.png"),
    ("AAResourcesExtends/Music_SFX/Envrionment_SFX/SFX-Water_Lapping.mp3", "Audio/Environment/SFX-Water_Lapping.mp3"),
    ("AAResourcesExtends/Music_SFX/Envrionment_SFX/SFX-Meadow.mp3", "Audio/Environment/SFX-Meadow.mp3"),
    ("AAResourcesExtends/Music_SFX/Envrionment_SFX/SFX-Calm_Water.mp3", "Audio/Environment/SFX-Calm_Water.mp3"),
    ("AAResourcesExtends/Music_SFX/Envrionment_SFX/SFX-Creaking_Bridge.mp3", "Audio/Environment/SFX-Creaking_Bridge.mp3"),
    ("AAResourcesExtends/Sounds_b1/SFX-Thunder.mp3", "Audio/Environment/SFX-Thunder.mp3"),
    ("AAResourcesExtends/Sounds_b1/SFX-Thunder2.mp3", "Audio/Environment/SFX-Thunder2.mp3"),
    ("AAResourcesExtends/English/Resource/eslvids/eslvid20/Sound/amb2_rain.mp3", "Audio/Environment/amb2_rain.mp3"),
    ("AAResourcesExtends/English/Resource/eslvids/eslvid32/Sound/XXrain2.mp3", "Audio/Environment/XXrain2.mp3"),
    ("AAResourcesExtends/English/Resource/eslvids/eslvid20/Sound/sfx05_wind.mp3", "Audio/Environment/sfx05_wind.mp3"),
    ("AAResourcesExtends/English/Resource/eslvids/eslvid3/SFX/01_birds.mp3", "Audio/Environment/01_birds.mp3"),

    # UI and interaction audio
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Accept.mp3", "Audio/UI/UI-Accept.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Back.mp3", "Audio/UI/UI-Back.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Cancel.mp3", "Audio/UI/UI-Cancel.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Close.mp3", "Audio/UI/UI-Close.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Green_Button_Positive.mp3", "Audio/UI/UI-Green_Button_Positive.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Hover_Mouse.mp3", "Audio/UI/UI-Hover_Mouse.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Reward.mp3", "Audio/UI/UI-Reward.mp3"),
    ("AAResourcesExtends/Music_SFX/UI_SFX/UI-Tech_rollover.mp3", "Audio/UI/UI-Tech_rollover.mp3"),
    ("AAResourcesExtends/Music_SFX/SFX-Coin_Pick_Up.mp3", "Audio/Interaction/SFX-Coin_Pick_Up.mp3"),
    ("AAResourcesExtends/july26_sounds/SFX-Reward1.mp3", "Audio/Interaction/SFX-Reward1.mp3"),
    ("AAResourcesExtends/july26_sounds/SFX-Reward2.mp3", "Audio/Interaction/SFX-Reward2.mp3"),
    ("AAResourcesExtends/july26_sounds/SFX-Reward3.mp3", "Audio/Interaction/SFX-Reward3.mp3"),
    ("AAResourcesExtends/Sounds_b1/SFX-Sparkle_Burst.mp3", "Audio/Interaction/SFX-Sparkle_Burst.mp3"),
    ("AAResourcesExtends/Sounds_b1/SFX-Poof.mp3", "Audio/Interaction/SFX-Poof.mp3"),
    ("AAResourcesExtends/Sounds_b1/SFX-Box_Placed.mp3", "Audio/Interaction/SFX-Box_Placed.mp3"),
    ("AAResourcesExtends/SFX/footsteps/footstep-grass.mp3", "Audio/Footsteps/footstep-grass.mp3"),
    ("AAResourcesExtends/SFX/footsteps/footstep-wood.mp3", "Audio/Footsteps/footstep-wood.mp3"),
    ("AAResourcesExtends/SFX/footsteps/footstep-rock.mp3", "Audio/Footsteps/footstep-rock.mp3"),
    ("AAResourcesExtends/SFX/footsteps/footstep-dirt.mp3", "Audio/Footsteps/footstep-dirt.mp3"),

    # Avatar accessories: 6 hats + 3 glasses + 4 backs + striped scarf.
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_48_PartyViking", "Avatar/Hat/Hat_48_PartyViking"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_SunHat", "Avatar/Hat/Hat_SunHat"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_Bear_Girl", "Avatar/Hat/Hat_Bear_Girl"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_Cat", "Avatar/Hat/Hat_Cat"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_Penguin", "Avatar/Hat/Hat_Penguin"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Headphones_Apple", "Avatar/Hat/Headphones_Apple"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Chicken_Suit", "Avatar/Hat/Chicken_Suit"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_ninja", "Avatar/Hat/Hat_ninja"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Heroic_Costume", "Avatar/Hat/Heroic_Costume"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Robot_Costume", "Avatar/Hat/Robot_Costume"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/SailorUniform", "Avatar/Hat/SailorUniform"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/UnicornPrincess", "Avatar/Hat/UnicornPrincess"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_Snowman", "Avatar/Hat/Hat_Snowman"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Glasses/Glasses_00", "Avatar/Glasses/Glasses_00"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Glasses/Glasses_01", "Avatar/Glasses/Glasses_01"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Glasses/Glasses_Ski", "Avatar/Glasses/Glasses_Ski"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Back/Bag_00", "Avatar/Back/Bag_00"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Back/Bag_Cat", "Avatar/Back/Bag_Cat"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Back/Bag_Penguin", "Avatar/Back/Bag_Penguin"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Back/Bag_TurtleShell", "Avatar/Back/Bag_TurtleShell"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Accessory/Accessory_Striped", "Avatar/Accessory/Accessory_Striped"),

    # Selected island/park props. Their material/texture dependencies are followed recursively.
    ("AAResourcesExtends/Props/Prop-Balloons_Bundle_00.fbx", "Props/Prop-Balloons_Bundle_00.fbx"),
    ("AAResourcesExtends/Props/Prop-Balloons_Bundle_01.fbx", "Props/Prop-Balloons_Bundle_01.fbx"),
    ("AAResourcesExtends/Props/Prop-Balloons_Pink.fbx", "Props/Prop-Balloons_Pink.fbx"),
    ("AAResourcesExtends/Props/Prop-Balloons_Blue.fbx", "Props/Prop-Balloons_Blue.fbx"),
    ("AAResourcesExtends/Props/Arch_Blue.fbx", "Props/Arch_Blue.fbx"),
    ("AAResourcesExtends/Props/Arch_Red.fbx", "Props/Arch_Red.fbx"),
    ("AAResourcesExtends/Props/Arch_Recess.fbx", "Props/Arch_Recess.fbx"),
    ("AAResourcesExtends/Props/Heroic_Holidays_Banner_v1.fbx", "Props/Heroic_Holidays_Banner_v1.fbx"),
    ("AAResourcesExtends/Props/Heroic_Holidays_Banner_v2.fbx", "Props/Heroic_Holidays_Banner_v2.fbx"),
    ("AAResourcesExtends/Props/Carnival_Tent_1.fbx", "Props/Carnival_Tent_1.fbx"),
    ("AAResourcesExtends/Props/Carnival_Tent_2.fbx", "Props/Carnival_Tent_2.fbx"),
    ("AAResourcesExtends/Props/Carnival_Tent_3.fbx", "Props/Carnival_Tent_3.fbx"),
    ("AAResourcesExtends/Props/FT_Treehouse.fbx", "Props/FT_Treehouse.fbx"),
    ("AAResourcesExtends/Props/FloatingIsland.fbx", "Props/FloatingIsland.fbx"),

    # Complete small third-party effect/water packs.
    ("Hovl Studio/Resources", "Hovl/Resources"),
    ("LowPolyWaterV2", "LowPolyWaterV2"),
    ("Coin PIckup", "CoinPickup"),

    # UI art: four quick emotes, weather icons, winner medals and rank badges.
    ("AAResourcesExtends/2D UI Assets/Emojis/Body/Emoji-Body_Hand_Wave.png", "UI/Emojis/Emoji-Body_Hand_Wave.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Body/Emoji-Body_Thumbs_Up.png", "UI/Emojis/Emoji-Body_Thumbs_Up.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Body/Emoji-Body_Thumbs_Down.png", "UI/Emojis/Emoji-Body_Thumbs_Down.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Face/Emoji-Face_Celebrate.png", "UI/Emojis/Emoji-Face_Celebrate.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Face/Emoji-Face_Laugh.png", "UI/Emojis/Emoji-Face_Laugh.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Object/Emoji-Object_Party_Popper.png", "UI/Emojis/Emoji-Object_Party_Popper.png"),
    ("AAResourcesExtends/UI_Art/Icons/Emojis/Icn_Emoji-sun.png", "UI/Icons/Icn_Emoji-sun.png"),
    ("AAResourcesExtends/UI_Art/Icons/Emojis/Icn_Emoji-cloud-storm.png", "UI/Icons/Icn_Emoji-cloud-storm.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Voxels/040-Cloud_Puff_Icon.png", "UI/Icons/Cloud_Puff.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Symbol/Emoji-Symbols_Lightning.png", "UI/Icons/Emoji-Symbols_Lightning.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Nature/Emoji-Nature_Rainbow.png", "UI/Icons/Emoji-Nature_Rainbow.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Nature/Emoji-Nature_Water_Wave.png", "UI/Icons/Emoji-Nature_Water_Wave.png"),
    ("AAResourcesExtends/UI/RankingList/rank_1-b1ad9978.png", "UI/Ranking/rank_1.png"),
    ("AAResourcesExtends/UI/RankingList/rank_2-0c574a3b.png", "UI/Ranking/rank_2.png"),
    ("AAResourcesExtends/UI/RankingList/rank_3-2e4c6faa.png", "UI/Ranking/rank_3.png"),
    ("AAResourcesExtends/UI_Art/Badges/HeroBadge-Beta-Gold.png", "UI/Badges/HeroBadge-Gold.png"),
    ("AAResourcesExtends/UI_Art/Badges/HeroBadge-Beta-Amethyst.png", "UI/Badges/HeroBadge-Amethyst.png"),
]
# ---------------------------------------------------------------------------
# Second-pass carnival island overhaul set. These entries are deliberately
# file-level (rather than whole AvatarEditor directories) so multi-color costume
# folders do not pull hundreds of unused texture variants into the project.
# ---------------------------------------------------------------------------

AVATAR_CLIPS = [
    "IdleLoop", "WalkLoop", "RunLoop", "Sprint_loop", "Jump", "JumpLoop", "HighFall_loop", "Dash",
    "SwimLoop", "ItemHold_loop", "ItemGrab_loop", "ItemThrow_loop", "Hurt_loop", "Dizzy_loop",
    "Defeated", "DefeatedLoop", "Cheer_loop", "Laugh_loop", "JubiSlide_loop", "GroundSitIdleLoop",
    "BenchSitIdleLoop", "Push_loop", "Pull_loop", "Peace", "MartialArtsBow", "CarDriveIdle_loop",
]
ENTRIES.extend(
    (f"AAResourcesExtends/Avatar/AvatarV4/Clips/{clip}.anim", f"Avatar/Clips/{clip}.anim")
    for clip in AVATAR_CLIPS
)
ENTRIES.extend([
    ("AAResourcesExtends/Avatar/AvatarV4/AvatarV4Fbx.fbx", "Avatar/Core/AvatarV4Fbx.fbx"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Body/Body/Body.fbx", "Avatar/Body/Body/Body.fbx"),
])
ENTRIES.extend(
    (f"AAResourcesExtends/Avatar/AvatarEditor/Head/Head_0{i}/Head_0{i}.fbx", f"Avatar/Head/Head_0{i}/Head_0{i}.fbx")
    for i in range(4)
)
ENTRIES.extend(
    (f"AAResourcesExtends/Avatar/AvatarEditor/Hair/Hair_0{i}/Hair_0{i}.fbx", f"Avatar/Hair/Hair_0{i}/Hair_0{i}.fbx")
    for i in range(6)
)
ENTRIES.extend(
    ("AAResourcesExtends/Avatar/AvatarEditor/Face/" + name, "Avatar/Face/" + name)
    for name in ["Face_Default_color.png", "Face_Happy_color.png", "Face_Dizzy_color.png", "Face_Cry_color.png"]
)

AVATAR_OUTFIT_FILES = [
    "Top/Shirt_Striped_Overalls/Shirt_Striped_Overalls.fbx",
    "Bottom/Pants_Striped_Overalls/Pants_Striped_Overalls.fbx",
    "Shoes/Shoes_Hightop_Sneakers/Shoes_Hightop_Sneakers.fbx",
    "Top/Shirt_07_UglyXmasSweater/Shirt_07_UglyXmasSweater.fbx",
    "Bottom/Pants_00/Pants_00.fbx",
    "Top/SailorUniform/SailorUniform_UP.fbx",
    "Bottom/SailorUniform/SailorUniform_Pants.fbx",
    "Shoes/SailorUniform/SailorUniform_Shoes.fbx",
    "Top/Shirt_ninja/Shirt_ninja.fbx",
    "Bottom/Pants_ninja/Pants_ninja.fbx",
    "Shoes/Shoes_ninja/Shoes_ninja.fbx",
    "Top/UnicornPrincess/Shirt_Unicorn_Princess.fbx",
    "Bottom/UnicornPrincess/Skirt_Unicorn_Princess.fbx",
    "Shoes/UnicornPrincess/Shoes_Unicorn_Princess.fbx",
    "Top/Rocker_Girl/Shirt_Rocker_Girl_Costume.fbx",
    "Bottom/Rocker_Girl/Shorts_Rocker_Girl_Costume.fbx",
    "Shoes/Rocker_Girl/Shoes_Rocker_Girl_Costume.fbx",
    "Top/Heroic_Costume/Shirt_Heroic_Costume.fbx",
    "Bottom/Heroic_Costume/Pants_Heroic_Costume.fbx",
    "Shoes/Heroic_Costume/Shoes_Heroic_Costume.fbx",
    "Top/Shirt_Snowflake/Shirt_Snowflake.fbx",
    "Bottom/Pants_Snowflake/Pants_Snowflake.fbx",
    "Shoes/Shoes_Snow/Shoes_Snow.fbx",
    "Top/Chicken_Suit/Shirt_ChickenSuit.fbx",
    "Bottom/Chicken_Suit/Pants_ChickenSuit.fbx",
    "Shoes/Chicken_Suit/Shoes_ChickenSuit.fbx",
    "Top/Bear_Costume/Shirt_Bear_Costume.fbx",
    "Bottom/Bear_Costume/Pants_Bear_Costume.fbx",
    "Shoes/Bear_Costume/Shoes_Bear_Costume.fbx",
    "Top/Robot_Costume/Shirt_Robot_Costume.fbx",
    "Bottom/Robot_Costume/Pants_Robot_Costume.fbx",
    "Shoes/Robot_Costume/Shoes_Robot_Costume.fbx",
]
ENTRIES.extend(
    ("AAResourcesExtends/Avatar/AvatarEditor/" + name, "Avatar/" + name)
    for name in AVATAR_OUTFIT_FILES
)

for outfit in AVATAR_OUTFIT_FILES:
    source_dir = SOURCE / "AAResourcesExtends" / "Avatar" / "AvatarEditor" / rel(outfit).parent
    if not source_dir.exists():
        continue
    for material in sorted(source_dir.glob("mat_*.mat")):
        source_rel = material.relative_to(SOURCE).as_posix()
        dest_rel = "Avatar/" + outfit.rsplit("/", 1)[0] + "/" + material.name
        ENTRIES.append((source_rel, dest_rel))
for hair_index in range(6):
    hair_dir = SOURCE / "AAResourcesExtends" / "Avatar" / "AvatarEditor" / "Hair" / f"Hair_0{hair_index}"
    if not hair_dir.exists():
        continue
    for material in sorted(hair_dir.glob("mat_*.mat")):
        source_rel = material.relative_to(SOURCE).as_posix()
        ENTRIES.append((source_rel, f"Avatar/Hair/Hair_0{hair_index}/" + material.name))
ENTRIES.extend([
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_Tiara", "Avatar/Hat/Hat_Tiara"),
    ("AAResourcesExtends/Avatar/AvatarEditor/Hat/Hat_49_PeterPan", "Avatar/Hat/Hat_49_PeterPan"),
])

OPT_PREFABS = [
    "Island450G_1_90.prefab", "Island270G_1_90.prefab", "Island150G_1_90.prefab", "Island90G_1_90.prefab",
    "Island50G_90.prefab", "HotAirBalloon_90.prefab", "Tree01_90.prefab", "SM_GenTrees_01_90.prefab",
    "SM_GenTrees_02_90.prefab", "SM_GenTrees_03_90.prefab", "pine01_90.prefab", "Pine02_90.prefab",
    "CampusTreeB_90.prefab", "CampusTreeS_90.prefab", "Autumn_Flower_01_90.prefab", "Autumn_Flower_02_90.prefab",
    "Autumn_Flower_05_90.prefab", "Autumn_Grass_01_90.prefab", "Autumn_Grass_02_90.prefab", "Autumn_Mushroom_01_90.prefab",
    "Hedge_01_90.prefab", "Hedge_02_90.prefab", "Rock_Pile_01_90.prefab", "Rock_Pile_02_90.prefab",
    "LogFence01_90.prefab", "LogFence02_90.prefab", "Lamppost_90.prefab", "SM_LampPost_90.prefab",
    "Bench_90.prefab", "SM_WoodBench_90.prefab", "Boat002_90.prefab", "Boat003_90.prefab", "Dock001_90.prefab",
    "WelcomeSign_90.prefab", "Signboard_90.prefab", "ColorFence_90.prefab", "ArkseedStatue_90.prefab",
    "GritsterStatue_90.prefab", "HammerInflatable_90.prefab", "ArcadeMachine01_90.prefab", "ArcadeMachine02_90.prefab",
    "VendingMachine_90.prefab", "FoodBuildingTier1_90.prefab", "FoodBuildingTier2_90.prefab", "House_01_90.prefab",
    "House_02_90.prefab", "House_03_90.prefab", "SM_LibraryExteriorTier1_90.prefab", "SM_SalonExteriorTier1_90.prefab",
    "SM_StudentUnionExteriorTier1_90.prefab", "TicketOffice_90.prefab", "SM_Kiosk_90.prefab",
    "Props/FloatingIsland_90.prefab", "Props/FT_LG_Treehouse_90.prefab", "Props/FT_Treehouse_90.prefab",
    "Props/Arch_Blue_90.prefab", "Props/Arch_Red_90.prefab", "Props/Arch_Recess_90.prefab",
    "Props/Carnival_Tent_1_90.prefab", "Props/Carnival_Tent_2_90.prefab", "Props/Carnival_Tent_3_90.prefab",
    "Props/Carnival_Tent_4_90.prefab", "Props/Carnival_Tent_5_90.prefab", "Props/Carnival_Tent_6_90.prefab",
    "Props/Carnival_Tent_7_90.prefab", "Props/Prop-CarnivalSign_90.prefab", "Props/Prop-CarnivalTent_90.prefab",
    "Props/Prop-Banner_Combined_90.prefab", "Props/Heroic_Holidays_Banner_v1_90.prefab", "Props/Heroic_Holidays_Banner_v2_90.prefab",
    "Props/Prop-5_Toys_UnorganizedPile_90.prefab", "Props/Prop-5_Toys_UnorganizedPile_Toy1_90.prefab",
    "Props/Prop-5_Toys_Rubiks_90.prefab", "Props/Prop-5_Toys_SoccerBall_90.prefab", "Props/Prop-PicnicTable_90.prefab",
    "SolidColorModel/Stall1_90.prefab", "SolidColorModel/Stall2_90.prefab", "SolidColorModel/Stall3_90.prefab",
    "BRbedL_90.prefab", "BRbed_90.prefab", "DressingTable_90.prefab", "BRwardrobe_90.prefab",
    "BRnighttable_90.prefab", "BRsofaPurple_90.prefab", "BRsofaRed_90.prefab", "BRchairA_90.prefab",
    "Dormitory_DiningTable_90.prefab", "SM_MiniKitchen_90.prefab", "BRCarpet01_90.prefab",
    "Dormitory_BearSkin_90.prefab", "BRfireplace_90.prefab", "BRlamp_90.prefab", "Bookcase_90.prefab",
    "Props/SM_Gazebo_90.prefab", "Fountain_90.prefab", "FlowerBed_90.prefab", "Mailbox_90.prefab",
    "Archaeological_potted01_90.prefab",
    # Batch 2 quality upgrade: replace procedural palms, shells, chests, trampoline, boats, shops & potted flora.
    "Props/Prop-PalmTreeA_90.prefab", "Props/Prop-PalmTreeB_90.prefab",
    "Shell_90.prefab", "Props/Prop-WoodSailBoat_90.prefab", "Props/Prop-Rowboat_90.prefab",
    "Achaological_ChestA_90.prefab", "Achaological_ChestB_90.prefab",
    "Archaeological_potted02_90.prefab", "Archaeological_potted03_90.prefab",
    "Autumn_Flower_03_90.prefab", "Autumn_Flower_04_90.prefab", "Autumn_Flower_06_90.prefab",
    "Patch/Models/trampolinedtop_90.prefab",
    "Cup_90.prefab", "Milk_90.prefab", "CandyCane_90.prefab",
    "FoodBuildingTier3_90.prefab", "ClothingShop_90.prefab", "EmoteStickerShop_90.prefab",
    "Dormitory_CoffeeTableA_90.prefab", "BRCarpet02_90.prefab", "BRDeskChair_90.prefab",
    "ArrowSign_body_90.prefab", "ArrowSign_blades_90.prefab",
    # Batch 4: 4 Resident NPCs, 6 3D Handheld Party Toys, and Night Campfire pit.
    "Animation/Animator/Jobee_90.prefab", "Animation/Animator/Larry_90.prefab",
    "Animation/Animator/Zoya_90.prefab", "SmallRobot_90.prefab",
    "Tools/Tool-Frying_Pan_90.prefab", "Tools/Tool-Fish_90.prefab",
    "Tools/Tool-LightSaber_90.prefab", "Tools/Tool-Banjo_90.prefab",
    "Tools/Tool-Saxophone_90.prefab", "Tools/Tool-ChickenLeg_90.prefab",
    "Props/Prop-Campfire_90.prefab",
]
ENTRIES.extend(
    ("AAResourcesExtends/Assets_Opt/" + name, "Opt/" + name.split("/")[-1])
    for name in OPT_PREFABS
)

EFFECT_PREFABS = [
    "JMOAssets/CFX_Firework_Trails_Gravity.prefab", "VFXAssets/VFX_CoinBurst.prefab", "VFXAssets/VFX_CoinBurstLittle.prefab",
    "VFXAssets/VFX_Spawn.prefab", "FC/TeleportEffect.prefab", "FC/JumpTrail.prefab", "FC/Buff_Spring.prefab",
    "FC/EndFireWork.prefab", "VFXAssets/VFX_Dizzy_Stars.prefab", "FC/Poof_Effect.prefab", "FC/DefeatedSmoke.prefab",
    "FC/Bubbles.prefab", "VFXAssets/Campus_Waterfall.prefab", "FC/Rain.prefab",
    "VFXAssets/VFX_CampFire.prefab",
]
ENTRIES.extend(
    ("AAResourcesExtends/Packages/Effect/" + name, "Effects/" + name.split("/")[-1])
    for name in EFFECT_PREFABS
)

ENTRIES.extend([
    ("AAResourcesExtends/Skybox/HL_Sky3_x4096.png", "Sky/HL_Sky3_x4096.png"),
    ("AAResourcesExtends/Skybox/HL_SkyDark_x4096.png", "Sky/HL_SkyDark_x4096.png"),
    ("AAResourcesExtends/Skybox/dawn_x4096.png", "Sky/dawn_x4096.png"),
    ("AAResourcesExtends/Skybox/dusk1_x4096.png", "Sky/dusk1_x4096.png"),
])

CARNIVAL_UI = [
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/window Sliced.png", "UI/Frames/window_sliced.png"),
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/frameBG Sliced.png", "UI/Frames/frame_bg_sliced.png"),
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/HL_UI-CHB-Window Sliced.png", "UI/Frames/chb_window_sliced.png"),
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/HL_UI_CHB-btnLarge-Blue Sliced.png", "UI/Frames/btn_large_blue.png"),
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/HL_UI_CHB-btnLarge-Orange Sliced.png", "UI/Frames/btn_large_orange.png"),
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/HL_UI_CHB-btnSmall-green Sliced.png", "UI/Frames/btn_small_green.png"),
    ("AAResourcesExtends/UI/UIicon/HL-UIs-sliced/HL_UI-Banner.png", "UI/Frames/banner.png"),
    ("AAResourcesExtends/UI_Art/Buttons/Btn_Blue-blank.png", "UI/Buttons/btn_blue_blank.png"),
    ("AAResourcesExtends/UI_Art/Buttons/Btn_Green-blank.png", "UI/Buttons/btn_green_blank.png"),
    ("AAResourcesExtends/UI_Art/Buttons/Btn_Orange-blank.png", "UI/Buttons/btn_orange_blank.png"),
    ("AAResourcesExtends/UI_Art/Buttons/Btn_QuickChat-default.png", "UI/Buttons/btn_quickchat.png"),
    ("AAResourcesExtends/UI_Art/Buttons/Btn_home.png", "UI/Buttons/btn_home.png"),
    ("AAResourcesExtends/2D UI Assets/UI/UI_Nameplates/UI-Nameplates_Basic_Blue_Comic.png", "UI/Nameplates/blue_comic.png"),
    ("AAResourcesExtends/2D UI Assets/UI/UI_Nameplates/UI-Nameplates_Basic_Yellow_Stars.png", "UI/Nameplates/yellow_stars.png"),
    ("AAResourcesExtends/2D UI Assets/UI/UI_Nameplates/UI-Nameplates_Basic_Pink_Hearts.png", "UI/Nameplates/pink_hearts.png"),
    ("AAResourcesExtends/2D UI Assets/UI/UI_Nameplates/UI-Nameplates_Basic_SkyBlue_Sky.png", "UI/Nameplates/skyblue_sky.png"),
    # Batch 3 quality upgrade: crisp 2D icons for ShopUI (20 items), HomeUI furniture, ArcadeUI moles & HUD/Mailbox.
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-banana-strawberry-crepe-icon.png", "UI/Shop/shop_item_1.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-chocolate-shake-icon.png", "UI/Shop/shop_item_2.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-vanilla-ice-cream-crepe-icon.png", "UI/Shop/shop_item_3.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-candy-corn-icon.png", "UI/Shop/shop_item_4.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Props/image-blue-yoyo-icon.png", "UI/Shop/shop_item_5.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Symbol/Emoji-Symbols_Sparkle.png", "UI/Shop/shop_item_6.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Place/Emoji-Place_Fireworks.png", "UI/Shop/shop_item_7.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Object/Emoji-Object_Soccerball.png", "UI/Shop/shop_item_8.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-pancakes-on-a-stick-icon.png", "UI/Shop/shop_item_9.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Fish/image-fish-golden-shiner-icon.png", "UI/Shop/shop_item_10.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-fruit-salad-berries-icon.png", "UI/Shop/shop_item_11.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Props/image-purple-collar-icon.png", "UI/Shop/shop_item_12.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Symbol/Emoji-Symbols_Star.png", "UI/Shop/shop_item_13.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Symbol/Emoji-Symbols_Music_Notes.png", "UI/Shop/shop_item_14.png"),
    ("AAResourcesExtends/2D UI Assets/UI/UI_Karmzah_2/Icon-Balloons.png", "UI/Shop/shop_item_15.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Object/Emoji-Object_Gift_Box.png", "UI/Shop/shop_item_16.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Nature/Emoji-Nature_Sunflower.png", "UI/Shop/shop_item_17.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Nature/Emoji-Nature_Leaf_Clover.png", "UI/Shop/shop_item_18.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Fossils/image-fossil-shell-icon.png", "UI/Shop/shop_item_19.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Voxels/025-Diamond_Icon.png", "UI/Shop/shop_item_20.png"),
    # HomeUI furniture icons
    ("AAResourcesExtends/2D UI Assets/Ill-bed-frame-and-mattress.png", "UI/Home/home_ico_bed.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Furniture/image-couch-icon.png", "UI/Home/home_ico_couch.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Furniture/image-chair-wood-icon.png", "UI/Home/home_ico_chair.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Furniture/image-table_wood-icon.png", "UI/Home/home_ico_table.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Furniture/image-lamp_floor-icon.png", "UI/Home/home_ico_lamp.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Props/image-purple-magicbook-icon.png", "UI/Home/home_ico_book.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Nature/Emoji-Nature_Fire.png", "UI/Home/home_ico_fire.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Props/image-clay-pot-icon.png", "UI/Home/home_ico_plant.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/2D_House_Icons/Icon-Simple_House_Gold.png", "UI/Home/home_ico_house.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Furniture/image-window_curtain-icon.png", "UI/Home/home_ico_window.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Props/image-brown-teddy-bear-icon.png", "UI/Home/home_ico_bear.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Furniture/image-door_wood-icon.png", "UI/Home/home_ico_wardrobe.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Consumables/Food/image-food-strawberry-shake-icon.png", "UI/Home/home_ico_kitchen.png"),
    # ArcadeUI mole portraits
    ("AAResourcesExtends/2D UI Assets/UI/UI_KidEinstein_4/Icon-Dog_Face.png", "UI/Arcade/arcade_pet_0.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Avatar/Hats/image-hat-beanie-cat-avatar-icon.png", "UI/Arcade/arcade_pet_1.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Kid_Einstein_14/Icon-Pig.png", "UI/Arcade/arcade_pet_2.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Kid_Einstein_14/Icon-Chicken.png", "UI/Arcade/arcade_pet_3.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Animal/Emoji-Animal_Turkey.png", "UI/Arcade/arcade_pet_4.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Props/image-brown-teddy-bear-icon.png", "UI/Arcade/arcade_pet_5.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Face/Emoji-Face_Hero.png", "UI/Arcade/arcade_pet_6.png"),
    ("AAResourcesExtends/2D UI Assets/Emojis/Face/Emoji-Face_Devil.png", "UI/Arcade/arcade_pet_7.png"),
    # Extra HUD / Photo / Mailbox icons
    ("AAResourcesExtends/Camera/CameraIcon.png", "UI/Icons/icon_camera.png"),
    ("AAResourcesExtends/Icons/Icon-coin_pile.png", "UI/Icons/icon_coin_pile.png"),
    ("AAResourcesExtends/2D UI Assets/Icons/Chests/UI-Icon_Chest_Epic.png", "UI/Icons/icon_chest_epic.png"),
]
ENTRIES.extend(CARNIVAL_UI)

# Batch 5: Island #7 (Sprint Track) & Island #8 (EVP5 Driving Circuit) vehicles, stadium props, and racing audio.
VEHICLE_ENTRIES = [
    ("AAResourcesExtends/Exotic1_Real.prefab", "Vehicles/Exotic1_Real.prefab"),
    ("AAResourcesExtends/Sports1_Real.prefab", "Vehicles/Sports1_Real.prefab"),
    ("AAResourcesExtends/Vehicles/EVPPrefabs/Monster_Truck_Pink_Pre.prefab", "Vehicles/Monster_Truck_Pink_Pre.prefab"),
    ("AAResourcesExtends/Buggy.prefab", "Vehicles/Buggy.prefab"),
    ("AAResourcesExtends/Sedan1_Real.prefab", "Vehicles/Sedan1_Real.prefab"),
    ("AAResourcesExtends/Muscle1_Real.prefab", "Vehicles/Muscle1_Real.prefab"),
    ("AAResourcesExtends/Sports2_Real.prefab", "Vehicles/Sports2_Real.prefab"),
    ("AAResourcesExtends/Assets_Opt/Props/Prop-FinishLine_90.prefab", "Props/Track/Prop-FinishLine_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/Props/Prop-FinishLineRibbon_90.prefab", "Props/Track/Prop-FinishLineRibbon_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/Props/Prop-Podium_90.prefab", "Props/Track/Prop-Podium_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/Props/Prop-Stadium_Rows_90.prefab", "Props/Track/Prop-Stadium_Rows_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/StartFinish_low_90.prefab", "Props/Track/StartFinish_low_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/SolidColorModel/Barrier1_90.prefab", "Props/Track/Barrier1_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/SolidColorModel/Barrier2_90.prefab", "Props/Track/Barrier2_90.prefab"),
    ("AAResourcesExtends/Assets_Opt/Flag_90.prefab", "Props/Track/Flag_90.prefab"),
    ("AAResourcesExtends/Music_SFX/NewV1/SFX-start_countdown.mp3", "Audio/Racing/SFX-start_countdown.mp3"),
    ("AAResourcesExtends/Music_SFX/NewV1/SFX-Cheering_1.mp3", "Audio/Racing/SFX-Cheering_1.mp3"),
    ("AAResourcesExtends/Music_SFX/NewV2/Speed_boost.mp3", "Audio/Racing/Speed_boost.mp3"),
    ("AAResourcesExtends/Music_SFX/wheelcar-hit.mp3", "Audio/Racing/wheelcar-hit.mp3"),
]
ENTRIES.extend(VEHICLE_ENTRIES)


def read_guid(meta: Path) -> str | None:
    try:
        with meta.open("r", encoding="utf-8", errors="ignore") as f:
            for _ in range(4):
                line = f.readline()
                if not line:
                    break
                m = GUID_RE.search(line)
                if m:
                    return m.group(1).lower()
    except OSError:
        pass
    return None


def build_index() -> dict[str, Path]:
    if INDEX_CACHE.exists() and INDEX_CACHE.stat().st_mtime >= SOURCE.stat().st_mtime:
        index: dict[str, Path] = {}
        for line in INDEX_CACHE.read_text(encoding="utf-8").splitlines():
            guid, path = line.split("\t", 1)
            index[guid] = Path(path)
        return index

    print(f"[gms-import] indexing GUIDs under {SOURCE} ...")
    index = {}
    for meta in SOURCE.rglob("*.meta"):
        guid = read_guid(meta)
        if guid:
            index[guid] = meta.with_suffix("") if meta.suffix == ".meta" else meta
            # Path.with_suffix('') strips the real extension too because the file is foo.png.meta.
            index[guid] = Path(str(meta)[:-5])
    INDEX_CACHE.write_text("\n".join(f"{g}\t{p}" for g, p in index.items()), encoding="utf-8")
    print(f"[gms-import] indexed {len(index)} assets")
    return index


def strip_mesh_colliders(text: str) -> str:
    """Remove baked-scene MeshCollider blocks from optimized visual prefabs."""
    if "MeshCollider:" not in text:
        return text
    parts = re.split(r"(?m)^--- ", text)
    out = [parts[0]]
    removed: set[str] = set()
    for doc in parts[1:]:
        full = "--- " + doc
        if re.search(r"(?m)^MeshCollider:", full):
            m = re.match(r"--- !u!\d+ &(\d+)", full)
            if m:
                removed.add(m.group(1))
            continue
        out.append(full)
    text = "".join(out)
    for file_id in removed:
        text = re.sub(rf"(?m)^\s*- component: \{{fileID: {file_id}\}}\n", "", text)
    return text


def copy_file(src: Path, dst: Path) -> bool:
    if not src.exists():
        print(f"[gms-import] MISSING {src}")
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    src_meta = Path(str(src) + ".meta")
    if src_meta.exists():
        dst_meta = Path(str(dst) + ".meta")
        shutil.copy2(src_meta, dst_meta)
        if src.suffix.lower() in {".fbx", ".obj"}:
            meta_text = dst_meta.read_text(encoding="utf-8", errors="ignore")
            meta_text = re.sub(r"generateSecondaryUV:\s*1", "generateSecondaryUV: 0", meta_text)
            dst_meta.write_text(meta_text, encoding="utf-8")
    if src.suffix.lower() == ".prefab" and src.name.endswith("_90.prefab"):
        text = dst.read_text(encoding="utf-8", errors="ignore")
        stripped = strip_mesh_colliders(text)
        if stripped != text:
            dst.write_text(stripped, encoding="utf-8")
    return True


def copy_entry(src: Path, dst: Path, copied: set[Path]) -> int:
    count = 0
    if src.is_dir():
        dst.mkdir(parents=True, exist_ok=True)
        src_dir_meta = Path(str(src) + ".meta")
        if src_dir_meta.exists():
            shutil.copy2(src_dir_meta, Path(str(dst) + ".meta"))
        for item in src.rglob("*"):
            if item.is_dir():
                continue
            target = dst / item.relative_to(src)
            if copy_file(item, target):
                copied.add(item.resolve())
                count += 1
    else:
        if copy_file(src, dst):
            copied.add(src.resolve())
            count += 1
    return count


def dependency_text(path: Path) -> str:
    parts = []
    if path.suffix.lower() in TEXT_EXTENSIONS and path.stat().st_size < 8 * 1024 * 1024:
        text = path.read_text(encoding="utf-8", errors="ignore")
        if path.suffix.lower() == ".prefab" and path.name.endswith("_90.prefab"):
            text = strip_mesh_colliders(text)
        parts.append(text)
    meta = Path(str(path) + ".meta")
    if meta.exists() and meta.stat().st_size < 1024 * 1024:
        parts.append(meta.read_text(encoding="utf-8", errors="ignore"))
    return "\n".join(parts)


def copy_dependencies(copied: set[Path], index: dict[str, Path]) -> int:
    count = 0
    seen_guids: set[str] = set()
    queue = list(copied)
    processed: set[Path] = set()
    while queue:
        asset = queue.pop(0)
        if asset in processed or not asset.exists() or asset.is_dir():
            continue
        processed.add(asset)
        try:
            text = dependency_text(asset)
        except OSError:
            continue
        for guid in GUID_RE.findall(text):
            guid = guid.lower()
            if guid in seen_guids or guid == "0000000000000000f000000000000000":
                continue
            seen_guids.add(guid)
            dep = index.get(guid)
            if dep is None or not dep.exists() or dep.is_dir() or dep.resolve() in copied:
                continue
            if dep.suffix.lower() in {".cs", ".asmdef", ".dll", ".unity"}:
                continue
            try:
                relative = dep.relative_to(SOURCE)
            except ValueError:
                continue
            target = DEST / "Deps" / relative
            if copy_file(dep, target):
                copied.add(dep.resolve())
                queue.append(dep.resolve())
                count += 1
    return count


def main() -> int:
    if not SOURCE.exists():
        print(f"[gms-import] source not found: {SOURCE}")
        return 2
    DEST.mkdir(parents=True, exist_ok=True)
    copied: set[Path] = set()
    direct = 0
    missing = 0
    for src_rel, dst_rel in ENTRIES:
        src = SOURCE / rel(src_rel)
        dst = DEST / rel(dst_rel)
        if not src.exists():
            print(f"[gms-import] MISSING {src_rel}")
            missing += 1
            continue
        direct += copy_entry(src, dst, copied)

    index = build_index()
    deps = copy_dependencies(copied, index)
    print(f"[gms-import] copied {direct} manifest files + {deps} dependency files into {DEST}; missing={missing}")
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
