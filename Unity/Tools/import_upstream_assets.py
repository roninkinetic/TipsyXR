"""Copy/convert selected upstream art without modifying the Godot source tree.

Run with Python + trimesh, numpy and Pillow for the GLB conversion, or use
--pixel-only to refresh the lossless original art copies with just Python.
The upstream GLB is baked to OBJ for Unity's native importer, which omits
lights, animation and PBR detail maps. Unity users do not need Python.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Unity/Assets/TipsyXR/Resources/Upstream"
SOURCE_REVISION = "c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc"
LEGACY_COPIES = {
    "Scott.png": "Assets/NPC/Human/Scott.png",
    "Logo.png": "Assets/UI/Logo.png",
}
PIXEL_COPIES = {
    **{
        f"Bottles/{name}.png": f"Assets/Items/Drinks/{name}.png"
        for name in ("gin", "rum", "whiskey", "vodka", "tequila", "blood", "spirit", "beer")
    },
    **{
        f"Bottles/{name}_{layer}.png": f"Assets/Items/Drinks/{name}_{layer}.png"
        for name in ("gin", "rum", "whiskey", "vodka", "tequila", "blood", "spirit")
        for layer in ("color", "outline")
    },
    **{
        f"Cups/{name}.png": f"Assets/Items/{name}.png"
        for name in ("inside_shot_glass", "outside_shot_glass", "beer", "beer_outside")
    },
    **{
        f"Garnishes/{name}.png": f"Assets/Items/Ingreidents/{source}.png"
        for name, source in {
            "herb": "mint",
            "cherry": "cherry",
            "olive": "olive",
            "lemon_half": "halfLemon",
            "lemon_sliced": "lemonSlice",
            "lemon_whole": "wholeLemon",
            "ice_ball": "Ice_Circle",
            "ice": "Ice_Block",
        }.items()
    },
    "Garnishes/shaker.png": "Assets/Items/shaker.png",
    "Garnishes/ice_bucket.png": "Assets/Items/Ice_Bucket.png",
    "Garnishes/knife.png": "Assets/Items/Ingreidents/Knife.png",
    "Minigames/rod.png": "Assets/Items/Ingreidents/Fishing_Rod.png",
    "Minigames/blood.png": "Assets/Items/Ingreidents/Blood.png",
    "Minigames/fish.png": "Assets/NPC/UI/fish.png",
    "NPC/Fishy-Sheet.png": "Assets/NPC/Fish/Fishy-Sheet.png",
    # The GLB's front counter uses Furniture Wood, sourced from Wood049.
    "Environment/Counter.png": "Assets/3D/bar_Wood049_1K-PNG_Color.png",
    **{
        f"UI/{name}.png": f"Assets/UI/{name}.png"
        for name in ("Logo", "Game_Title_Asset", "Hand", "Hand-Sheet", "Coin", "Green_Arrow")
    },
    "NPC/Scott.png": "Assets/NPC/Human/Scott.png",
    "NPC/Scott-Sheet.png": "Assets/NPC/Human/Scott-Sheet.png",
    **{
        f"NPC/{name}.png": f"Assets/NPC/{folder}/{name}.png"
        for folder, sheets in {
            "Fish": ("Fishman-Sheet",),
            "Human": ("Loan-Sheet", "Rebecca-Sheet", "Sanji-Sheet"),
            "Slime": ("slime-Sheet", "slime_girl-Sheet"),
            "Vampire": ("Cesti-Sheet", "Rapunzel-Sheet", "Victoria-Sheet", "vampire"),
        }.items()
        for name in sheets
    },
    **{
        f"Fonts/{name}": f"Assets/Font/{name}"
        for name in ("Merchant Copy.ttf", "fs-a-pixel-away.otf", "EquipmentPro.ttf")
    },
}


def copy_assets(copies, directory):
    for destination, source in copies.items():
        target = directory / destination
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT / source, target)


def convert_room(source):
    import trimesh

    scene = trimesh.load_scene(ROOT / source, process=False)
    # glTF +Z maps to the Unity room's +Z through the OBJ importer. Bake node
    # transforms, keeping authored meter dimensions and material assignments.
    obj, textures = trimesh.exchange.obj.export_obj(
        scene, include_normals=True, include_texture=True, return_texture=True,
        mtl_name="bar.mtl", header="Converted from MHBoodram/GameDev Assets/3D/bar.glb"
    )
    (OUT / "bar.obj").write_text(obj, encoding="utf-8", newline="\n")
    for name, data in textures.items():
        target = OUT / name
        if target.parent != OUT:
            raise ValueError("Unexpected texture path: " + name)
        target.write_bytes(data.encode("utf-8") if isinstance(data, str) else data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pixel-only", action="store_true", help="Leave the existing converted room in place.")
    args = parser.parse_args()

    room_source = "Assets/3D/bar.glb"
    copy_assets(LEGACY_COPIES, OUT)
    copy_assets(PIXEL_COPIES, OUT / "Pixel")
    if not args.pixel_only:
        convert_room(room_source)

    sources = dict.fromkeys((room_source, *LEGACY_COPIES.values(), *PIXEL_COPIES.values()))
    provenance = {
        "repository": "https://github.com/MHBoodram/GameDev",
        "commit": SOURCE_REVISION,
        "sources": {s: hashlib.sha256((ROOT / s).read_bytes()).hexdigest() for s in sources},
        "pixelCopies": {f"Pixel/{destination}": source for destination, source in PIXEL_COPIES.items()},
        "conversion": "Static OBJ bake; base-color textures; no Godot shaders, scripts or lights",
    }
    (OUT / "provenance.json").write_text(
        json.dumps(provenance, indent=2) + "\n", encoding="utf-8", newline="\n"
    )
    print(f"Imported {len(PIXEL_COPIES)} original pixel art and font files into {OUT / 'Pixel'}.")


if __name__ == "__main__":
    main()
