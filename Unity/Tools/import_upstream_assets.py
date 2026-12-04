"""Copy/convert selected upstream art without modifying the Godot source tree.

Run with Python + trimesh, numpy and Pillow. Generated assets are committed, so
Unity users do not need Python. The upstream GLB is baked to OBJ for Unity's
native importer; this intentionally omits lights, animation and PBR detail maps.
"""
from pathlib import Path
import hashlib
import json
import shutil

import trimesh

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Unity/Assets/TipsyXR/Resources/Upstream"


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    sources = ["Assets/3D/bar.glb", "Assets/NPC/Human/Scott.png", "Assets/UI/Logo.png"]
    for source in sources[1:]:
        shutil.copyfile(ROOT / source, OUT / Path(source).name)
    scene = trimesh.load_scene(ROOT / sources[0], process=False)
    # glTF +Z maps to the Unity room's +Z through the OBJ importer. Bake node
    # transforms, keeping authored meter dimensions and material assignments.
    obj, textures = trimesh.exchange.obj.export_obj(
        scene, include_normals=True, include_texture=True, return_texture=True,
        mtl_name="bar.mtl", header="Converted from MHBoodram/GameDev Assets/3D/bar.glb"
    )
    (OUT / "bar.obj").write_text(obj, encoding="utf-8")
    for name, data in textures.items():
        target = OUT / name
        if target.parent != OUT:
            raise ValueError("Unexpected texture path: " + name)
        target.write_bytes(data.encode("utf-8") if isinstance(data, str) else data)
    provenance = {
        "repository": "https://github.com/MHBoodram/GameDev",
        "commit": "c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc",
        "sources": {s: hashlib.sha256((ROOT / s).read_bytes()).hexdigest() for s in sources},
        "conversion": "Static OBJ bake; base-color textures; no Godot shaders, scripts or lights",
    }
    (OUT / "provenance.json").write_text(json.dumps(provenance, indent=2) + "\n", encoding="utf-8")
    print("Imported upstream bar, Scott and logo into", OUT)


if __name__ == "__main__":
    main()
