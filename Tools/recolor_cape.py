# Makes Assets\lightcaller_cape from Assets\nhx_magic_weapons_317: the Lightcaller cape's cloth in the white of the rest of
# the set, which the mod puts on a copy of the cape's material (LightcallerCapeGlow.cs). Embedded in the DLL.
#
#   python Tools\recolor_cape.py Assets\nhx_magic_weapons_317 Assets\lightcaller_cape
#
# Needs UnityPy, numpy and texture2ddecoder (pip install UnityPy numpy, or into a temporary folder on PYTHONPATH, then
# run without -I).
#
# Why (the user, 2026-11-28, the cape's glow turned down: "it feels like it doesn't quite match with the white-ish
# armor"): the cloth is black in its texture (ArmorLightcaller_Cp_A_HD), with a beige hem; what made it look light was its
# glow, gold over the whole cloth (its emission map), which turned down shows the black. Magic Supremacy's own icon for it
# (LightCape) shows it white with a gold hem. The recolour: the cloth's texels (their brightest channel below HEM_FROM)
# take a neutral white, their darks and lights mapped from the cloth's range (CLOTH_LOW to CLOTH_HIGH, its 5th and 95th
# percentiles) onto WHITE_LOW to WHITE_HIGH, around the 0.89 of the set's own white cloth (in
# ArmorLightcaller_Ch-Lg-Cp_A_HD, the tabard: mean 0.888, spread 0.088), so the folds stay where they are; the hem (from
# HEM_TO up) stays as it is, and what's between (its antialiased edge) blends from one to the other. Transparency stays.
#
# The file is recolor_armor.py's (its format is described there): one texture, keyed by the original's name.
import os
import sys
import zlib
import struct

import numpy as np
import UnityPy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from recolor_armor import to_image, encode_texture, entry, check  # noqa: E402
from UnityPy.enums import TextureFormat as TF  # noqa: E402

TEXTURE = "ArmorLightcaller_Cp_A_HD"
CLOTH_LOW, CLOTH_HIGH = 0.004, 0.184
WHITE_LOW, WHITE_HIGH = 0.74, 0.98
HEM_FROM, HEM_TO = 0.30, 0.50


def recolor(a):
    rgb = a[..., :3]
    v = rgb.max(-1)
    shade = np.clip((v - CLOTH_LOW) / (CLOTH_HIGH - CLOTH_LOW), 0, 1)
    white = WHITE_LOW + shade * (WHITE_HIGH - WHITE_LOW)
    cloth = np.repeat(white[..., None], 3, -1)
    t = np.clip((v - HEM_FROM) / (HEM_TO - HEM_FROM), 0, 1)
    t = t * t * (3 - 2 * t)
    new = cloth * (1 - t[..., None]) + rgb * t[..., None]
    return np.concatenate([new, a[..., 3:]], -1).astype(np.float32)


def main(src, dst):
    env = UnityPy.load(src)
    found = [obj for obj in env.objects if obj.type.name == "Texture2D" and obj.peek_name() == TEXTURE]
    if len(found) != 1:
        raise SystemExit(f"{len(found)} textures named {TEXTURE} in the bundle")
    tex = found[0].read()
    original = np.asarray(tex.image.convert("RGBA"), dtype=np.float32) / 255.0
    white = to_image(recolor(original))
    fmt = TF.DXT5 if tex.m_TextureFormat in (TF.DXT5, TF.DXT5Crunched) else TF.DXT1
    data = encode_texture(white, fmt, tex.m_MipCount)
    check(TEXTURE, white, data, fmt, tex.m_Width, tex.m_Height)
    print(f"  {TEXTURE}: {tex.m_Width}x{tex.m_Height} {fmt.name}, {tex.m_MipCount} mips, {len(data):,} bytes")
    raw = b"NHXR" + struct.pack("<HH", 1, 1) + entry(TEXTURE, 0, fmt, tex.m_Width, tex.m_Height, tex.m_MipCount, data)
    packer = zlib.compressobj(9, zlib.DEFLATED, -15)
    out = packer.compress(raw) + packer.flush()
    open(dst, "wb").write(out)
    print(f"Wrote 1 entry, {len(raw):,} bytes, {len(out):,} deflated, to {dst}")
    if len(sys.argv) > 3:
        white.save(sys.argv[3])


if __name__ == "__main__":
    if len(sys.argv) not in (3, 4):
        raise SystemExit("usage: recolor_cape.py <nhx_magic_weapons_317 bundle> <output file> [preview png]")
    main(sys.argv[1], sys.argv[2])
