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


def copy_file(src: Path, dst: Path) -> bool:
    if not src.exists():
        print(f"[gms-import] MISSING {src}")
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    src_meta = Path(str(src) + ".meta")
    if src_meta.exists():
        shutil.copy2(src_meta, Path(str(dst) + ".meta"))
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
        parts.append(path.read_text(encoding="utf-8", errors="ignore"))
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
