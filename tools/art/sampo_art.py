"""Draws Sampo's artwork: the app icon, the tray icon, the installer images and sample wallpapers.

    python tools/art/sampo_art.py icons      # src/Sampo.Desktop/Assets and installer/ images
    python tools/art/sampo_art.py samples DIR [COUNT]   # wallpapers for screenshots

Needs Pillow. Everything is drawn large and scaled down, so edges stay smooth.
"""
import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "src" / "Sampo.Desktop" / "Assets"
INSTALLER = ROOT / "installer"

# Dusk palette: night indigo at the top, violet, then rose at the horizon; an amber sun.
SKY = [(0.0, (34, 24, 72)), (0.55, (104, 58, 140)), (1.0, (232, 128, 132))]
SUN = ((255, 226, 150), (255, 176, 96))
RIDGES = [(122, 70, 150), (78, 44, 112), (40, 24, 70)]


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


def gradient(stops, t):
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        if t <= t1:
            return lerp(c0, c1, (t - t0) / (t1 - t0) if t1 > t0 else 0)
    return stops[-1][1]


def vertical(size, stops, top=0.0, bottom=1.0):
    w, h = size
    col = Image.new("RGB", (1, h))
    for y in range(h):
        t = top + (bottom - top) * y / max(1, h - 1)
        col.putpixel((0, y), gradient(stops, min(1.0, max(0.0, t))))
    return col.resize((w, h))


def ridge(w, h, base, amp, seed, peaks):
    """A mountain line: a few peaks with uneven slopes, as a polygon reaching the bottom."""
    rnd = random.Random(seed)
    pts = [(-w * 0.05, base - amp * 0.1)]
    step = w * 1.1 / peaks
    for i in range(peaks):
        x0 = -w * 0.05 + i * step
        top = (x0 + step * (0.35 + 0.3 * rnd.random()), base - amp * (0.65 + 0.35 * rnd.random()))
        # A shoulder on one slope, so ridges do not look like waves.
        if rnd.random() < 0.5:
            pts.append((x0 + (top[0] - x0) * 0.55, base - amp * 0.45 * rnd.random() - (base - top[1]) * 0.35))
            pts.append(top)
        else:
            pts.append(top)
            pts.append((top[0] + (x0 + step - top[0]) * 0.45, base - (base - top[1]) * (0.35 + 0.2 * rnd.random())))
        pts.append((x0 + step, base - amp * 0.12 * rnd.random()))
    return pts + [(w * 1.05, h), (-w * 0.05, h)]


def scene(size, sky=SKY, sun=SUN, ridges=RIDGES, sun_at=(0.5, 0.47), sun_r=0.2, seed=7, peaks=(2, 3, 2), stars=True):
    w, h = size
    img = vertical(size, sky).convert("RGBA")
    d = ImageDraw.Draw(img)
    if stars:
        rnd = random.Random(seed * 31)
        for _ in range(int(w * h / 9000)):
            x, y = rnd.random() * w, rnd.random() * h * 0.45
            r = max(1, w / 900) * (0.5 + rnd.random())
            a = int(90 + 120 * rnd.random() * (1 - y / (h * 0.45)))
            d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 245, 230, a))
    cx, cy, r = sun_at[0] * w, sun_at[1] * h, sun_r * min(w, h)
    glow = Image.new("RGBA", size, (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((cx - r * 1.6, cy - r * 1.6, cx + r * 1.6, cy + r * 1.6), fill=sun[0] + (110,))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(r * 0.5)))
    disc = vertical((int(2 * r), int(2 * r)), [(0, sun[0]), (1, sun[1])]).convert("RGBA")
    mask = Image.new("L", disc.size, 0)
    ImageDraw.Draw(mask).ellipse((0, 0, disc.size[0] - 1, disc.size[1] - 1), fill=255)
    img.paste(disc, (int(cx - r), int(cy - r)), mask)
    bases = (0.66, 0.76, 0.88)
    amps = (0.20, 0.17, 0.12)
    for i, color in enumerate(ridges):
        layer = Image.new("RGBA", size, (0, 0, 0, 0))
        ImageDraw.Draw(layer).polygon(ridge(w, h, bases[i] * h, amps[i] * h, seed + i, peaks[i]), fill=color + (255,))
        img.alpha_composite(layer)
    return img


def squircle_mask(n, radius=0.23, inset=0.0):
    big = n * 4
    m = Image.new("L", (big, big), 0)
    pad = inset * big
    ImageDraw.Draw(m).rounded_rectangle((pad, pad, big - 1 - pad, big - 1 - pad), radius=radius * big, fill=255)
    return m.resize((n, n), Image.LANCZOS)


def app_icon(n=1024):
    art = scene((n, n), sun_at=(0.5, 0.5), sun_r=0.21, seed=5, peaks=(2, 2, 2))
    # A thin light rim, so the icon holds on dark taskbars.
    rim = Image.new("RGBA", (n, n), (255, 255, 255, 0))
    ImageDraw.Draw(rim).rounded_rectangle((n * 0.06, n * 0.06, n * 0.94, n * 0.94), radius=0.2 * n, outline=(255, 255, 255, 46), width=max(2, n // 200))
    art.alpha_composite(rim)
    out = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    out.paste(art, (0, 0), squircle_mask(n, 0.21, 0.06))
    return out


def tray_icon(n=256):
    """Fewer details than the app icon: one ridge, a big sun, no stars, no rim. Reads at 16 px."""
    art = scene((n, n), ridges=[(56, 30, 92)], sun_at=(0.5, 0.5), sun_r=0.27, stars=False, peaks=(2,), seed=3)
    out = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    out.paste(art, (0, 0), squircle_mask(n, 0.24, 0.0))
    return out


def save_ico(img, path, sizes):
    # Small sizes are scaled from a 4x copy, so lines stay crisp enough.
    frames = [img.resize((s, s), Image.LANCZOS) for s in sizes]
    frames[-1].save(path, format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[:-1])


def wizard_image(w, h):
    img = scene((w * 4, h * 4), sun_at=(0.5, 0.36), sun_r=0.17, seed=19, peaks=(1, 2, 1))
    return img.resize((w, h), Image.LANCZOS).convert("RGB")


def icons():
    ASSETS.mkdir(parents=True, exist_ok=True)
    INSTALLER.mkdir(parents=True, exist_ok=True)
    big = app_icon(1024)
    big.resize((256, 256), Image.LANCZOS).save(ASSETS / "Logo.png")
    big.resize((512, 512), Image.LANCZOS).save(ROOT / "docs" / "icon.png") if (ROOT / "docs").is_dir() else None
    save_ico(big, ASSETS / "AppIcon.ico", [16, 20, 24, 32, 40, 48, 64, 256])
    tray = tray_icon(512)
    save_ico(tray, ASSETS / "TrayIcon.ico", [16, 20, 24, 32, 40, 48, 64])
    # Installer: 164x314 and 55x55 at 100 %, plus larger copies for high DPI.
    for scale, suffix in ((1, "100"), (1.5, "150"), (2, "200")):
        wizard_image(round(164 * scale), round(314 * scale)).save(INSTALLER / f"wizard-{suffix}.bmp")
        small = Image.new("RGB", (round(55 * scale),) * 2, (255, 255, 255))
        icon = big.resize(small.size, Image.LANCZOS)
        small.paste(icon, (0, 0), icon)
        small.save(INSTALLER / f"wizard-small-{suffix}.bmp")


PALETTES = [
    ([(0, (20, 30, 70)), (0.6, (70, 90, 160)), (1, (240, 170, 120))], ((255, 236, 180), (255, 190, 110)), [(90, 100, 160), (55, 62, 120), (28, 32, 70)]),
    ([(0, (10, 40, 60)), (0.6, (40, 120, 140)), (1, (200, 230, 210))], ((255, 255, 230), (240, 240, 200)), [(40, 110, 120), (24, 76, 92), (12, 44, 58)]),
    ([(0, (60, 20, 40)), (0.6, (170, 60, 80)), (1, (255, 190, 120))], ((255, 240, 190), (255, 200, 120)), [(150, 60, 80), (100, 36, 62), (54, 20, 40)]),
    ([(0, (12, 16, 40)), (0.7, (30, 40, 90)), (1, (90, 90, 150))], ((240, 240, 255), (200, 205, 235)), [(50, 56, 110), (32, 36, 80), (16, 18, 46)]),
    ([(0, (110, 170, 220)), (0.7, (180, 215, 240)), (1, (250, 240, 220))], ((255, 250, 220), (255, 230, 160)), [(110, 140, 170), (70, 100, 130), (40, 64, 90)]),
    (SKY, SUN, RIDGES),
]


def samples(folder, count=12):
    out = Path(folder)
    out.mkdir(parents=True, exist_ok=True)
    rnd = random.Random(2026)
    for i in range(count):
        sky, sun, ridges = PALETTES[i % len(PALETTES)]
        img = scene(
            (1920, 1080),
            sky=sky,
            sun=sun,
            ridges=ridges,
            sun_at=(0.2 + 0.6 * rnd.random(), 0.3 + 0.25 * rnd.random()),
            sun_r=0.08 + 0.08 * rnd.random(),
            seed=100 + i,
            peaks=(rnd.randint(2, 4), rnd.randint(3, 5), rnd.randint(2, 4)),
            stars=sky[0][1][2] < 80,
        )
        img.convert("RGB").save(out / f"sampo-sample-{i + 1:02}.jpg", quality=90)


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "icons":
        icons()
    elif len(sys.argv) >= 3 and sys.argv[1] == "samples":
        samples(sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 12)
    else:
        print(__doc__)
        sys.exit(2)
