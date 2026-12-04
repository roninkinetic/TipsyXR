"""Copy the original Godot audio used by TipsyXR and record source hashes."""

import hashlib
import json
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Unity/Assets/TipsyXR/Resources/Upstream/Audio"
SOURCE_REVISION = "c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc"

# Preserve the filenames, including the attribution in original sample names.
MUSIC = (
    "Piano Solo 1.ogg",
    "Piano Saxophone.ogg",
    "ShopTheme.ogg",
)
EFFECTS = (
    "VideoGameMenuButtonShort.wav",
    "PauseMenuSFX.wav",
    "842380__mihacappy__entrance_open1.wav",
    "Pickupglass.wav",
    "liquidpour.wav",
    "Shaker1.mp3",
    "Knifesheaf.wav",
    "KnifeStab.wav",
    "344665__daymonjlong__knife-slide.mp3",
    "699534__coin_small.wav",
    "213988__coin_medium.wav",
)
VERIFIED_CREDITS = {
    "SFX/344665__daymonjlong__knife-slide.mp3": {
        "creator": "daymonjlong",
        "assetPage": "https://freesound.org/people/daymonjlong/sounds/344665/",
        "license": "CC0-1.0",
    },
    "SFX/699534__coin_small.wav": {
        "creator": "Valenspire",
        "assetPage": "https://freesound.org/people/Valenspire/sounds/699534/",
        "license": "CC0-1.0",
    },
}


def main():
    files = {}
    for directory, names in (("Music", MUSIC), ("SFX", EFFECTS)):
        for name in names:
            local = Path(directory) / name
            source = Path("Audio") / local
            destination = OUTPUT / local
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT / source, destination)
            files[local.as_posix()] = {
                "source": source.as_posix(),
                "sha256": hashlib.sha256(destination.read_bytes()).hexdigest(),
                **VERIFIED_CREDITS.get(local.as_posix(), {}),
            }

    provenance = {
        "repository": "https://github.com/MHBoodram/GameDev",
        "commit": SOURCE_REVISION,
        "files": files,
    }
    (OUTPUT / "provenance.json").write_text(
        json.dumps(provenance, indent=2) + "\n", encoding="utf-8", newline="\n"
    )
    print(f"Copied {len(files)} original audio files into {OUTPUT}.")


if __name__ == "__main__":
    main()
