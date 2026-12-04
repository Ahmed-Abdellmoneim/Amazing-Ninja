#!/usr/bin/env python3
"""
Turns the original artwork in art-source/ into the game-ready PNGs in
"Amazing Ninja/Assets/".

What it fixes:
  * Real alpha transparency. The original frames were JPEGs / PNGs on a white
    background and the game keyed out only the exact colour of pixel (0,0).
    JPEG noise and anti-aliased edges left a white halo around every sprite
    that was very visible on the coloured platforms. Here the background is
    flood-filled from the borders, edges get a soft alpha, and the white is
    "un-mixed" from edge pixels so no halo remains. Enclosed white areas
    (the ninja's eyes) stay opaque.
  * One frame size and one anchor point per character. Every frame is placed
    on a CANVAS_W x CANVAS_H canvas so that the character's feet / body centre
    sit at (ANCHOR_X, ANCHOR_Y). The game draws every frame at
    (x - ANCHOR_X, footY - ANCHOR_Y), so switching between run, attack, jump,
    landing and death no longer makes the ninja pop up/down or sideways.

Usage:  python3 tools/process_sprites.py  (run from the repository root)
Requires Pillow and numpy.
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "art-source")
DST = os.path.join(ROOT, "Amazing Ninja", "Assets")

CANVAS_W, CANVAS_H = 200, 160
ANCHOR_X, ANCHOR_Y = 80, 150          # feet / body-centre point inside the canvas

LO, HI = 26, 110
MAX_HOLE = 12                         # enclosed white areas larger than this become transparent                      # distance-from-white thresholds for edge alpha


def cutout(path):
    """Return an RGBA image with the white background removed cleanly."""
    rgb = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    dist = (255.0 - rgb).max(axis=2)                     # 0 = white, 255 = black/saturated

    # Background = white-ish pixels connected to the image border.
    h, w = dist.shape
    pad = Image.new("L", (w + 2, h + 2), 255)
    pad.paste(Image.fromarray(np.where(dist <= LO, 255, 0).astype(np.uint8)), (1, 1))
    ImageDraw.floodfill(pad, (0, 0), 128)
    filled = np.asarray(pad).copy()
    # Enclosed white areas: keep small ones (the eyes) opaque, but treat larger
    # ones (gaps between legs/arms) as background too.
    holes = np.argwhere(filled == 255)
    for (y, x) in holes:
        if filled[y, x] != 255:
            continue
        tmp = Image.fromarray(filled).copy()
        ImageDraw.floodfill(tmp, (int(x), int(y)), 77)
        region = (np.asarray(tmp) == 77)
        filled[region] = 128 if region.sum() > MAX_HOLE else 200
    bg = (filled[1:-1, 1:-1] == 128)

    # Pixels touching the background get a soft alpha; the interior stays opaque.
    bg_img = Image.fromarray((bg * 255).astype(np.uint8))
    near_bg = np.asarray(bg_img.filter(ImageFilter.MaxFilter(5))) > 0
    soft = np.clip((dist - LO) / float(HI - LO), 0.0, 1.0)
    alpha = np.where(bg, 0.0, np.where(near_bg, soft, 1.0))
    alpha[alpha < 0.06] = 0.0

    # Un-mix white from semi-transparent edge pixels: c = a*fg + (1-a)*255.
    a = np.maximum(alpha, 1e-3)[..., None]
    fg = np.clip((rgb - 255.0 * (1.0 - a)) / a, 0, 255)
    fg = np.where(alpha[..., None] >= 0.999, rgb, fg)

    out = np.dstack([fg, alpha * 255.0]).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def place(img, dx, dy):
    """Put a 165x128 / 146x128 source frame on the shared canvas at offset (dx, dy)."""
    canvas = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    canvas.alpha_composite(img, (dx, dy)) if dx >= 0 and dy >= 0 else canvas.paste(img, (dx, dy), img)
    return canvas


def bottom(img):
    a = np.asarray(img)[..., 3]
    ys = np.nonzero(a.max(axis=1) > 40)[0]
    return int(ys.max()) + 1


def save(img, name):
    path = os.path.join(DST, "Sprites", name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path, optimize=True)


def animation(name, files, dx, dy, per_frame_feet=False):
    """
    dx, dy move the source frame so that its body centre / feet land on the anchor.
    Values were measured from each animation's body centroid and lowest pixel
    (the run cycle is the reference: body centre x=75, feet y=128).
    """
    for i, f in enumerate(files):
        img = cutout(os.path.join(SRC, f))
        oy = dy
        if per_frame_feet:                        # stand this frame exactly on the ground line
            oy = ANCHOR_Y - bottom(img)
        save(place(img, dx, oy), "%s_%02d.png" % (name, i))


def main():
    run_dx, run_dy = ANCHOR_X - 75, ANCHOR_Y - 128          # (5, 22)

    # Hero ------------------------------------------------------------------
    animation("ninja_run", ["%d.jpg" % i for i in range(-1, 14)], run_dx, run_dy)
    animation("ninja_attack", ["Hit%d.jpg" % i for i in range(1, 6)], run_dx - 2, run_dy)
    # Jump frames: the tumbling ball was drawn ~23px too high and ~10px too far right
    # relative to the running body, so the hero visibly "teleported" on take-off.
    animation("ninja_jump", ["J%d.png" % i for i in range(1, 22)], run_dx - 10, run_dy + 23)
    # Landing: L0 is the same ball as the jump; L1-L3 un-curl. They floated ~30px above
    # the ground and then snapped down. Each frame now stands on the ground line.
    animation("ninja_land", ["L%d.png" % i for i in range(1, 4)], run_dx + 1, 0, per_frame_feet=True)
    animation("ninja_death", ["PD%d.png" % i for i in range(1, 5)], run_dx - 5, run_dy)

    # Enemies (red swordsmen, facing left) --------------------------------------
    en_dy = ANCHOR_Y - 126
    animation("enemy_idle", ["EA1.png"], ANCHOR_X - 75, en_dy)
    animation("enemy_attack", ["EA%d.png" % i for i in range(2, 8)], ANCHOR_X - 75, en_dy)
    animation("enemy_attack_back", ["EAR%d.png" % i for i in range(2, 8)], ANCHOR_X - 70, en_dy)
    animation("enemy_death", ["ED%d.png" % i for i in range(1, 7)], ANCHOR_X - 75, en_dy)

    # Runner ("slave") ninjas that must be jumped over ---------------------------
    animation("runner", ["slave%d.png" % i for i in range(1, 16)], ANCHOR_X - 91, run_dy)

    # UI --------------------------------------------------------------------
    ui = {"Intro1.jpg": "title.png", "Intro2.jpg": "play_button.png",
          "Intro3.jpg": "tutorial_attack.png", "Intro4.jpg": "tutorial_jump.png",
          "GAME OVER.jpg": "game_over.png"}
    os.makedirs(os.path.join(DST, "UI"), exist_ok=True)
    for src, dst in ui.items():
        img = cutout(os.path.join(SRC, src))
        img = img.crop(img.getbbox())
        img.save(os.path.join(DST, "UI", dst), optimize=True)


if __name__ == "__main__":
    main()
