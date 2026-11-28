# Makes Assets\springbloom_parasol from Assets\nhx_magic_weapons_317: the Springbloom Parasol's flowers and the petals and
# leaves drifting around it in the Lightcaller set's white and gold, which the mod puts on copies of their materials
# (ParasolLook.cs). Embedded in the DLL.
#
#   python Tools\recolor_parasol.py Assets\nhx_magic_weapons_317 Assets\springbloom_parasol [preview folder]
#
# Needs UnityPy, numpy and texture2ddecoder (pip install UnityPy numpy, or into a temporary folder on PYTHONPATH, then
# run without -I).
#
# Why (the user, 2026-11-28: "Can we also play with the color of the flowers on the parasol and the petals floating
# around it? Maybe we can make them fit the outfit a bit better"): Magic Supremacy's are cherry blossoms, pink, with teal
# leaves, centres and a teal ring of dots, glowing on the black canopy; the set is white with gold trims glowing gold.
# - The canopy's glow map (StaffWindcallerBuff_02_E_HD; its base texture has the same shapes in black, and the glow is
#   what shows): its pink texels (hues around PINK) turn a warm white (FLOWER: hue, saturation), its teal ones (around
#   TEAL) gold (LEAF), each keeping its brightness; how much by how close its hue is (within HUE_REACH) and how
#   saturated (full from SATURATED). The black stays black.
# - The petal (Petal_DO, pink) and leaf (a green tea leaf's photo) the parasol scatters: grey, each texel its brightest
#   channel, transparency kept, so that the colours the mod gives their particles (white and gold) show as they are.
# The file is recolor_armor.py's (its format is described there), its textures keyed by the originals' names.
import os
import struct
import sys
import zlib

import numpy as np
import UnityPy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from recolor_armor import rgb_to_hsv, hsv_to_rgb, to_image, encode_texture, entry, check  # noqa: E402
from UnityPy.enums import TextureFormat as TF  # noqa: E402

GLOW = "StaffWindcallerBuff_02_E_HD"
GREYED = ["Petal_DO", "pngtree-tea-leaf-png-png-image_10117348"]

PINK = 310.0
TEAL = 155.0
HUE_REACH = 55.0
SATURATED = 0.15
FLOWER = (45.0, 0.10)
LEAF = (43.0, 0.70)


def near(h, centre):
    distance = np.abs(((h - centre + 180) % 360) - 180)
    w = np.clip(1 - distance / HUE_REACH, 0, 1)
    return w * w * (3 - 2 * w)


def recolor_glow(a):
    rgb = a[..., :3]
    h, s, v = rgb_to_hsv(rgb)
    saturated = np.clip(s / SATURATED, 0, 1)
    pink = near(h, PINK) * saturated
    teal = near(h, TEAL) * saturated
    flower = hsv_to_rgb(np.full_like(h, FLOWER[0]), np.full_like(s, FLOWER[1]), v)
    leaf = hsv_to_rgb(np.full_like(h, LEAF[0]), np.full_like(s, LEAF[1]), v)
    new = rgb * (1 - pink - teal)[..., None] + flower * pink[..., None] + leaf * teal[..., None]
    return np.concatenate([np.clip(new, 0, 1), a[..., 3:]], -1).astype(np.float32)


def grey(a):
    v = a[..., :3].max(-1)
    return np.concatenate([np.repeat(v[..., None], 3, -1), a[..., 3:]], -1).astype(np.float32)


def main(src, dst, preview=None):
    env = UnityPy.load(src)
    textures = {}
    for obj in env.objects:
        if obj.type.name == "Texture2D":
            textures.setdefault(obj.peek_name(), []).append(obj)
    entries = []
    for name, change in [(GLOW, recolor_glow)] + [(name, grey) for name in GREYED]:
        found = textures.get(name, [])
        if len(found) != 1:
            raise SystemExit(f"{len(found)} textures named {name} in the bundle")
        tex = found[0].read()
        original = np.asarray(tex.image.convert("RGBA"), dtype=np.float32) / 255.0
        image = to_image(change(original))
        fmt = TF.DXT5 if tex.m_TextureFormat in (TF.DXT5, TF.DXT5Crunched) else TF.DXT1
        data = encode_texture(image, fmt, tex.m_MipCount)
        check(name, image, data, fmt, tex.m_Width, tex.m_Height)
        entries.append(entry(name, 0, fmt, tex.m_Width, tex.m_Height, tex.m_MipCount, data))
        print(f"  {name}: {tex.m_Width}x{tex.m_Height} {fmt.name}, {tex.m_MipCount} mips, {len(data):,} bytes")
        if preview:
            image.save(os.path.join(preview, name[:40] + ".png"))
    raw = b"NHXR" + struct.pack("<HH", 1, len(entries)) + b"".join(entries)
    packer = zlib.compressobj(9, zlib.DEFLATED, -15)
    out = packer.compress(raw) + packer.flush()
    open(dst, "wb").write(out)
    print(f"Wrote {len(entries)} entries, {len(raw):,} bytes, {len(out):,} deflated, to {dst}")


if __name__ == "__main__":
    if len(sys.argv) not in (3, 4):
        raise SystemExit("usage: recolor_parasol.py <nhx_magic_weapons_317 bundle> <output file> [preview folder]")
    main(*sys.argv[1:])
