#!/usr/bin/env python3
"""Makes the Road Back UI textures: rusted gunmetal plates, rivets, amber tabs.

Our own procedural art (no third-party images). Re-runnable; same seed, same output.
Usage: python3 tools/ui/make_ui_textures.py [output_dir]
Default output: Assets/_Project/Features/RoadBack/UI/Resources/Textures
Each frame is drawn for 9-slice use: keep the USS -unity-slice-* values equal to BORDER.
"""
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

BORDER = 24  # px of frame that must not stretch (matches -unity-slice-* in RoadBackUI.uss)
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Features", "RoadBack", "UI", "Resources", "Textures")

GUNMETAL = (46, 52, 54)
DARK = (22, 26, 27)
RUST = (120, 66, 34)
RUST_DARK = (70, 38, 22)
AMBER = (240, 150, 30)
AMBER_DARK = (150, 84, 14)
PAPER = (214, 202, 172)


def noise(size, seed, scale, blur):
    """Soft grey noise, 0..255, used to break up flat colour."""
    rnd = random.Random(seed)
    w, h = max(1, size[0] // scale), max(1, size[1] // scale)
    img = Image.new("L", (w, h))
    img.putdata([rnd.randint(0, 255) for _ in range(w * h)])
    return img.resize(size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))


def tint(base, color_a, color_b, mask):
    """Blend two colours by a greyscale mask."""
    a = Image.new("RGB", base.size, color_a)
    b = Image.new("RGB", base.size, color_b)
    return Image.composite(b, a, mask)


def metal(size, seed, base=GUNMETAL, rust_amount=0.35):
    """Brushed gunmetal with rust blooming from blotches and scratches."""
    w, h = size
    surface = tint(Image.new("RGB", size), tuple(int(c * 0.82) for c in base), base, noise(size, seed, 6, 2))
    # horizontal brushing
    brush = noise((w, h), seed + 1, 1, 0).resize((w // 8 or 1, h), Image.BILINEAR).resize((w, h), Image.BILINEAR)
    surface = Image.blend(surface, tint(surface, (0, 0, 0), (90, 96, 98), brush), 0.12)
    # rust blotches
    blot = noise(size, seed + 2, 24, 6).point(lambda v: 255 if v > 255 * (1 - rust_amount) else int(v * 0.4))
    blot = blot.filter(ImageFilter.GaussianBlur(3))
    rust = tint(Image.new("RGB", size), RUST_DARK, RUST, noise(size, seed + 3, 3, 1))
    surface = Image.composite(rust, surface, blot)
    # scratches
    draw = ImageDraw.Draw(surface)
    rnd = random.Random(seed + 4)
    for _ in range(max(2, w * h // 14000)):
        x, y = rnd.randrange(w), rnd.randrange(h)
        length = rnd.randint(6, max(8, w // 5))
        dx = rnd.choice([-1, 1]) * length
        dy = rnd.randint(-length // 4, length // 4)
        shade = rnd.choice([(104, 108, 106), (18, 20, 20)])
        draw.line([(x, y), (x + dx, y + dy)], fill=shade, width=1)
    return surface


def bevel(img, width, light=60, dark=70):
    """Raised edge: light top-left, dark bottom-right."""
    w, h = img.size
    draw = ImageDraw.Draw(img, "RGBA")
    for i in range(width):
        a = int(light * (1 - i / width))
        b = int(dark * (1 - i / width))
        draw.line([(i, i), (w - 1 - i, i)], fill=(255, 255, 255, a))
        draw.line([(i, i), (i, h - 1 - i)], fill=(255, 255, 255, a))
        draw.line([(i, h - 1 - i), (w - 1 - i, h - 1 - i)], fill=(0, 0, 0, b))
        draw.line([(w - 1 - i, i), (w - 1 - i, h - 1 - i)], fill=(0, 0, 0, b))
    return img


def rivet(draw, cx, cy, r):
    draw.ellipse([cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1], fill=(10, 10, 10, 200))
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(96, 98, 94, 255))
    draw.ellipse([cx - r + 1, cy - r + 1, cx + r // 2, cy + r // 2], fill=(170, 168, 158, 255))
    draw.ellipse([cx - 1, cy - 1, cx + r - 1, cy + r - 1], fill=(60, 52, 44, 255))


def frame(size, seed, inner_alpha, base=GUNMETAL, rivets=True, rust=0.35, inset=False):
    """Plate with a raised riveted border; centre is see-through when inner_alpha < 255."""
    w, h = size
    img = metal(size, seed, base, rust).convert("RGBA")
    bevel(img, 4)
    # inner field
    field = Image.new("RGBA", size, (0, 0, 0, 0))
    fd = ImageDraw.Draw(field)
    pad = BORDER - 8
    fd.rectangle([pad, pad, w - 1 - pad, h - 1 - pad], fill=(*DARK, 255))
    centre = metal((w - 2 * pad, h - 2 * pad), seed + 9, DARK, 0.12).convert("RGBA")
    centre.putalpha(inner_alpha)
    img.paste(centre, (pad, pad))
    d = ImageDraw.Draw(img, "RGBA")
    # recessed lip around the field
    d.rectangle([pad - 2, pad - 2, w - 1 - pad + 2, h - 1 - pad + 2], outline=(0, 0, 0, 170), width=2)
    d.rectangle([pad - 3, pad - 3, w - pad + 2, h - pad + 2], outline=(255, 255, 255, 28), width=1)
    if inset:
        d.rectangle([pad, pad, w - 1 - pad, h - 1 - pad], outline=(0, 0, 0, 200), width=3)
    if rivets:
        r = 5
        o = BORDER // 2 - 2
        for cx, cy in [(o, o), (w - 1 - o, o), (o, h - 1 - o), (w - 1 - o, h - 1 - o)]:
            rivet(d, cx, cy, r)
    return img


def corner_notches(img, cut):
    """Clip the four corners at 45 degrees for a stamped-steel look."""
    w, h = img.size
    mask = Image.new("L", img.size, 255)
    md = ImageDraw.Draw(mask)
    for pts in ([(0, 0), (cut, 0), (0, cut)], [(w, 0), (w - cut, 0), (w, cut)],
                [(0, h), (cut, h), (0, h - cut)], [(w, h), (w - cut, h), (w, h - cut)]):
        md.polygon(pts, fill=0)
    alpha = ImageChops.multiply(img.getchannel("A"), mask)
    img.putalpha(alpha)
    return img


def button(size, seed, base, glow=False):
    w, h = size
    img = metal(size, seed, base, 0.18).convert("RGBA")
    bevel(img, 3, 70, 90)
    d = ImageDraw.Draw(img, "RGBA")
    d.rectangle([0, 0, w - 1, h - 1], outline=(0, 0, 0, 220), width=2)
    if glow:
        d.rectangle([3, 3, w - 4, h - 4], outline=(*AMBER, 255), width=3)
    # hazard ticks at the ends
    for x in (8, w - 14):
        d.rectangle([x, 8, x + 5, h - 9], fill=(0, 0, 0, 70))
    return corner_notches(img, 6)


def tab(size, seed):
    """Amber header tab with stencil-style hazard stripes at the ends."""
    w, h = size
    img = metal(size, seed, AMBER, 0.12).convert("RGBA")
    img = Image.blend(img, Image.new("RGBA", size, (*AMBER, 255)), 0.45)
    bevel(img, 3, 80, 100)
    d = ImageDraw.Draw(img, "RGBA")
    stripes = Image.new("RGBA", (BORDER - 4, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stripes)
    for x0 in range(-h, BORDER, 10):
        sd.polygon([(x0, h), (x0 + 5, h), (x0 + 5 + h, 0), (x0 + h, 0)], fill=(20, 16, 10, 150))
    img.alpha_composite(stripes, (2, 0))
    img.alpha_composite(stripes, (w - BORDER + 2, 0))
    d = ImageDraw.Draw(img, "RGBA")
    d.rectangle([0, 0, w - 1, h - 1], outline=(40, 24, 6, 255), width=2)
    return corner_notches(img, 8)


def tab_fault(size, seed):
    """Distressed crimson header tab with hazard stripes for Jeep brake failure."""
    w, h = size
    fault_red = (188, 42, 30)
    img = metal(size, seed, fault_red, 0.14).convert("RGBA")
    img = Image.blend(img, Image.new("RGBA", size, (*fault_red, 255)), 0.42)
    bevel(img, 3, 85, 115)
    stripes = Image.new("RGBA", (BORDER - 4, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stripes)
    for x0 in range(-h, BORDER, 10):
        sd.polygon([(x0, h), (x0 + 5, h), (x0 + 5 + h, 0), (x0 + h, 0)], fill=(18, 8, 6, 175))
    img.alpha_composite(stripes, (2, 0))
    img.alpha_composite(stripes, (w - BORDER + 2, 0))
    d = ImageDraw.Draw(img, "RGBA")
    d.rectangle([0, 0, w - 1, h - 1], outline=(38, 10, 8, 255), width=2)
    return corner_notches(img, 8)


def jeep_dial(diameter, seed):
    """Weathered circular gunmetal bezel and recessed dark instrument face for the Jeep speedometer."""
    s = 2
    size = diameter * s
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))

    ring = metal((size, size), seed, (56, 62, 63), 0.30).convert("RGBA")
    ring_mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(ring_mask).ellipse([2, 2, size - 3, size - 3], fill=255)
    ring.putalpha(ring_mask)
    img.alpha_composite(ring)

    d = ImageDraw.Draw(img, "RGBA")
    d.ellipse([2, 2, size - 3, size - 3], outline=(8, 10, 10, 240), width=4)
    d.arc([5, 5, size - 6, size - 6], start=135, end=315, fill=(180, 176, 164, 95), width=4)
    d.arc([5, 5, size - 6, size - 6], start=315, end=135, fill=(0, 0, 0, 140), width=4)

    pad = int(size * 0.065)
    face = metal((size, size), seed + 17, (17, 21, 22), 0.06).convert("RGBA")
    face_mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(face_mask).ellipse([pad, pad, size - pad, size - pad], fill=255)
    face.putalpha(face_mask)
    img.alpha_composite(face)

    for k in range(8):
        alpha = int(170 * (1 - k / 8))
        d.ellipse([pad + k, pad + k, size - pad - k, size - pad - k], outline=(0, 0, 0, alpha), width=2)
    d.arc([pad - 2, pad - 2, size - pad + 2, size - pad + 2], start=315, end=135, fill=(215, 208, 192, 55), width=2)

    glare = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glare)
    gd.pieslice([pad + 12, pad + 10, size - pad - 12, size - pad - 10], start=200, end=320, fill=(230, 232, 226, 14))
    gd.ellipse([pad + 26, pad + 38, size - pad - 26, size - pad + 10], fill=(0, 0, 0, 0))
    img.alpha_composite(glare.filter(ImageFilter.GaussianBlur(4)))

    return img.resize((diameter, diameter), Image.LANCZOS)


def backdrop(size, seed):
    """Full-screen rust and grime wash for the title and safety screens."""
    w, h = size
    img = metal(size, seed, (52, 44, 38), 0.22).convert("RGB")
    vignette = Image.new("L", size, 0)
    vd = ImageDraw.Draw(vignette)
    steps = 40
    for i in range(steps):
        a = int(255 * (i / steps) ** 2)
        vd.ellipse([-w * 0.3 + i * w / 80, -h * 0.3 + i * h / 80, w * 1.3 - i * w / 80, h * 1.3 - i * h / 80], fill=a)
    vignette = vignette.filter(ImageFilter.GaussianBlur(30))
    img = Image.composite(img, Image.new("RGB", size, (6, 8, 9)), vignette)
    # big panel seams
    d = ImageDraw.Draw(img)
    for x in range(0, w, w // 4):
        d.line([(x, 0), (x, h)], fill=(12, 12, 12), width=3)
        d.line([(x + 3, 0), (x + 3, h)], fill=(110, 96, 82), width=1)
    return img


def paper(size, seed):
    w, h = size
    img = tint(Image.new("RGB", size), (176, 162, 128), PAPER, noise(size, seed, 4, 1)).convert("RGBA")
    stain = noise(size, seed + 1, 30, 8).point(lambda v: 255 if v > 200 else 0).filter(ImageFilter.GaussianBlur(6))
    img = Image.composite(Image.new("RGBA", size, (150, 112, 70, 255)), img, stain.point(lambda v: v // 3))
    d = ImageDraw.Draw(img, "RGBA")
    d.rectangle([0, 0, w - 1, h - 1], outline=(90, 70, 40, 200), width=2)
    return img


def well(size, seed):
    """Dark recessed slot (inputs, bars, journal rows)."""
    w, h = size
    img = metal(size, seed, (16, 19, 20), 0.05).convert("RGBA")
    d = ImageDraw.Draw(img, "RGBA")
    for i in range(4):
        a = 200 - i * 45
        d.line([(i, i), (w - 1 - i, i)], fill=(0, 0, 0, a))
        d.line([(i, i), (i, h - 1 - i)], fill=(0, 0, 0, a))
    d.line([(0, h - 1), (w - 1, h - 1)], fill=(255, 255, 255, 40))
    d.line([(w - 1, 0), (w - 1, h - 1)], fill=(255, 255, 255, 40))
    return img


def keycap(size, seed):
    """A stamped-steel key with a lower lip."""
    w, h = size
    img = metal(size, seed, (92, 94, 90), 0.1).convert("RGBA")
    bevel(img, 4, 110, 110)
    d = ImageDraw.Draw(img, "RGBA")
    d.rectangle([0, h - 8, w - 1, h - 1], fill=(0, 0, 0, 120))
    d.rectangle([0, 0, w - 1, h - 1], outline=(8, 8, 8, 255), width=3)
    return corner_notches(img, 8)


def mouse(lit):
    """Mouse outline; lit is "left" (button filled) or "move" (arrows around it)."""
    s = 4  # supersample
    img = Image.new("RGBA", (128 * s, 128 * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    box = [36 * s, 16 * s, 92 * s, 112 * s]
    d.rounded_rectangle(box, radius=28 * s, fill=(40, 44, 45, 255))
    if lit == "left":
        mask = Image.new("L", img.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle(box, radius=28 * s, fill=255)
        part = Image.new("L", img.size, 0)
        ImageDraw.Draw(part).rectangle([0, 0, 64 * s, 56 * s], fill=255)
        img.paste((*AMBER, 255), (0, 0), ImageChops.multiply(mask, part))
        d = ImageDraw.Draw(img)
    ink = (236, 230, 214, 255)
    d.rounded_rectangle(box, radius=28 * s, outline=ink, width=4 * s)
    d.line([(36 * s, 56 * s), (92 * s, 56 * s)], fill=ink, width=3 * s)
    d.line([(64 * s, 16 * s), (64 * s, 56 * s)], fill=ink, width=3 * s)
    d.rounded_rectangle([59 * s, 28 * s, 69 * s, 46 * s], radius=5 * s, fill=ink)
    if lit == "move":
        for pts in ([(4, 64), (24, 52), (24, 76)], [(124, 64), (104, 52), (104, 76)]):
            d.polygon([(x * s, y * s) for x, y in pts], fill=(*AMBER, 255))
    return img.resize((128, 128), Image.LANCZOS)


def item(kind):
    """Flat item icons for the field kit slots."""
    s = 4
    img = Image.new("RGBA", (128 * s, 128 * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    ink, steel, amber = (236, 230, 214, 255), (128, 132, 128, 255), (*AMBER, 255)

    def box(x0, y0, x1, y1, fill, r=4):
        d.rounded_rectangle([x0 * s, y0 * s, x1 * s, y1 * s], radius=r * s, fill=fill, outline=(10, 10, 10, 255), width=2 * s)

    def poly(points, fill):
        d.polygon([(x * s, y * s) for x, y in points], fill=fill)

    if kind == "torch":
        box(18, 52, 78, 76, steel)
        poly([(76, 50), (96, 40), (96, 88), (76, 78)], ink)
        poly([(100, 46), (122, 34), (122, 94), (100, 82)], (*AMBER, 140))
        box(36, 44, 54, 52, amber, 2)
    elif kind == "handset":
        box(70, 8, 80, 40, steel, 2)
        box(38, 32, 90, 120, steel, 8)
        box(46, 42, 82, 62, (40, 70, 66, 255))
        for y in (72, 86, 100):
            for x in (48, 62, 76):
                box(x - 1, y, x + 7, y + 8, ink, 2)
    elif kind == "fuse":
        box(34, 46, 94, 82, ink, 6)
        box(18, 40, 38, 88, steel)
        box(90, 40, 110, 88, steel)
        d.line([(40 * s, 64 * s), (56 * s, 54 * s), (72 * s, 74 * s), (88 * s, 64 * s)], fill=amber, width=4 * s)
    elif kind == "medkit":
        # A field case on its side: olive body, a steel handle and a white cross.
        box(14, 40, 114, 110, (86, 92, 70, 255), 6)
        box(14, 40, 114, 56, (66, 72, 54, 255), 6)
        box(52, 26, 76, 42, steel, 4)
        box(58, 62, 70, 98, ink, 2)
        box(40, 74, 88, 86, ink, 2)
    elif kind == "battery":
        # Heavy 12V car battery: charcoal casing, crimson (+) post on left, dark (-) post on right.
        box(18, 42, 110, 108, (46, 50, 54, 255), 6)
        box(18, 42, 110, 56, (34, 38, 42, 255), 5)
        box(32, 26, 48, 44, (196, 48, 40, 255), 3)
        box(80, 26, 96, 44, steel, 3)
        # Bold (+) and (-) polarity marks on the front face
        box(38, 68, 44, 92, (226, 72, 62, 255), 1)
        box(29, 77, 53, 83, (226, 72, 62, 255), 1)
        box(76, 77, 100, 83, ink, 1)
    else:  # cable
        for r in (46, 34, 22):
            d.ellipse([(64 - r) * s, (64 - r) * s, (64 + r) * s, (64 + r) * s], outline=steel, width=8 * s)
        box(96, 78, 120, 100, amber)
    return img.resize((128, 128), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    items = {
        "ui_panel": frame((256, 256), 11, 238),
        "ui_card": corner_notches(frame((192, 192), 12, 205, rust=0.25), 10),
        "ui_plate": corner_notches(frame((128, 96), 13, 220, rivets=False, rust=0.2), 6),
        "ui_tab": tab((256, 64), 14),
        "ui_tab_fault": tab_fault((256, 64), 77),
        "ui_jeep_dial": jeep_dial(256, 42),
        "ui_button": button((192, 64), 15, (78, 70, 60)),
        "ui_button_hover": button((192, 64), 15, (98, 88, 74), glow=True),
        "ui_button_primary": button((192, 64), 16, AMBER),
        "ui_well": well((128, 64), 17),
        "ui_paper": paper((256, 256), 18),
        "ui_backdrop": backdrop((1024, 576), 19),
        "ui_key": keycap((64, 64), 20),
        "ui_mouse_left": mouse("left"),
        "ui_mouse_move": mouse("move"),
        **{"ui_item_" + k: item(k) for k in ("torch", "handset", "fuse", "cable", "medkit", "battery")},
    }
    for name, img in items.items():
        path = os.path.join(OUT, name + ".png")
        img.save(path, optimize=True)
        print("wrote", os.path.normpath(path), img.size)


if __name__ == "__main__":
    main()
