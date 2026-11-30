"""Copy only the 27 required Kenney CC0 park models and textures from asset_cache/ into PartyIslandTE."""
import os
import shutil

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CACHE = os.path.join(ROOT, "asset_cache")
DEST = os.path.join(ROOT, "PartyIslandTE", "UnityProject", "Assets", "ThirdParty", "Kenney", "Park")

MODELS = [
    ("coaster-kit", "coaster-train-front"),
    ("coaster-kit", "coaster-train"),
    ("coaster-kit", "ride-entrance"),
    ("furniture-kit", "bedSingle"),
    ("furniture-kit", "table"),
    ("furniture-kit", "chair"),
    ("furniture-kit", "kitchenBar"),
    ("furniture-kit", "kitchenCoffeeMachine"),
    ("mini-shop", "shelf-boxes"),
    ("mini-shop", "shelf-bags"),
    ("mini-shop", "cash-register"),
    ("coaster-kit", "bench"),
    ("fantasy-town-kit", "lantern"),
    ("coaster-kit", "trash"),
    ("nature-kit", "tree_palm"),
    ("furniture-kit", "loungeChairRelax"),
    ("city-kit-commercial", "detail-parasol-a"),
    ("watercraft-kit", "buoy"),
    ("nature-kit", "rock_tallA"),
    ("coaster-kit", "tree"),
    ("food-kit", "cup-coffee"),
    ("food-kit", "soda-glass"),
    ("food-kit", "cup-tea"),
    ("food-kit", "soda-can"),
    ("food-kit", "carton"),
    ("food-kit", "bag"),
    ("food-kit", "apple"),
]


def main():
    copied_fbx = 0
    copied_tex = set()
    for pack, name in MODELS:
        src_fbx = os.path.join(CACHE, pack, "Models", "FBX format", f"{name}.fbx")
        if not os.path.isfile(src_fbx):
            raise FileNotFoundError(f"Missing FBX: {src_fbx}")
        pack_dir = os.path.join(DEST, pack)
        os.makedirs(pack_dir, exist_ok=True)
        shutil.copy2(src_fbx, os.path.join(pack_dir, f"{name}.fbx"))
        copied_fbx += 1

        tex_src = os.path.join(CACHE, pack, "Models", "FBX format", "Textures", "colormap.png")
        if os.path.isfile(tex_src) and pack not in copied_tex:
            tex_dir = os.path.join(pack_dir, "Textures")
            os.makedirs(tex_dir, exist_ok=True)
            shutil.copy2(tex_src, os.path.join(tex_dir, "colormap.png"))
            copied_tex.add(pack)

    print(f"Copied {copied_fbx} FBX models and {len(copied_tex)} colormap textures into {DEST}")


if __name__ == "__main__":
    main()
