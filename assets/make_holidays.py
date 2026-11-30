"""Holiday costume layers for Deputy Degrees and Chilly Filly (owner approved 2026-11-30, holiday-preview.png).

Each costume is drawn over the normal "ok" frame. make_art.py turns the images into pixel rows for the app.
The program picks the costume from the PC clock only (see CowboyCooling.Core/Holidays.cs).
"""
from PIL import Image, ImageDraw

import make_art as cc

HOLIDAYS = ["halloween", "christmas", "newyear", "valentine", "stpatrick", "easter", "july4", "thanksgiving"]


def deputy_base(): return cc.deputy("ok").image()
def filly_base(): return cc.filly("ok").image()


# ---------------- costume layers ----------------
PAD = 16
class L:
    """Drawing layer in the mascot's own pixel coordinates (offset by PAD)."""
    def __init__(s, w, h): s.im = Image.new("RGBA", (w, h), (0, 0, 0, 0)); s.d = ImageDraw.Draw(s.im)
    def r(s, x0, y0, x1, y1, c): s.d.rectangle([x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD], fill=c)
    def p(s, x, y, c): s.r(x, y, x, y, c)
    def poly(s, pts, c): s.d.polygon([(x + PAD, y + PAD) for x, y in pts], fill=c)
    def ell(s, x0, y0, x1, y1, c): s.d.ellipse([x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD], fill=c)
    def line(s, pts, c, w=1): s.d.line([(x + PAD, y + PAD) for x, y in pts], fill=c, width=w)

def outlined(layer, oc):
    im = layer.copy(); px = layer.load(); out = im.load(); w, h = im.size
    for y in range(h):
        for x in range(w):
            if px[x, y][3]: continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3]:
                    out[x, y] = oc + (255,); break
    return im

def compose(base, oc, behind=None, front=None, recolor=None):
    w, h = base.width + 2 * PAD, base.height + 2 * PAD
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    if behind:
        l = L(w, h); behind(l); out.alpha_composite(outlined(l.im, oc))
    b = base.copy()
    if recolor: recolor(b)
    out.alpha_composite(b, (PAD, PAD))
    if front:
        l = L(w, h); front(l); out.alpha_composite(outlined(l.im, oc))
    # Keep the whole base frame (so the feet stay on the same line), plus whatever the costume adds.
    x0, y0, x1, y1 = out.getbbox()
    return out.crop((min(x0, PAD), min(y0, PAD), max(x1, PAD + base.width), max(y1, PAD + base.height)))

def recolor_where(img, fn):
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            c = px[x, y]
            if c[3]:
                n = fn(x, y, c[:3])
                if n: px[x, y] = n + (255,)

RED, WHITE, GREEN, DGREEN, GOLD, PINK, BROWN, ORANGE, BLACK = (214, 52, 52), (246, 244, 238), (58, 160, 80), (30, 110, 55), (240, 196, 60), (240, 120, 160), (120, 76, 40), (240, 130, 40), (28, 24, 30)
BLUE = (50, 90, 200)

def santa_hat(l, x0, x1, ybase, tipx, tipy):
    l.poly([(x0, ybase), (x1, ybase), (tipx, tipy)], RED)
    l.r(x0 - 1, ybase - 1, x1 + 1, ybase + 1, WHITE)
    l.ell(tipx - 2, tipy - 2, tipx + 2, tipy + 2, WHITE)

def party_hat(l, cx, ybase, h=10, w=4):
    l.poly([(cx - w, ybase), (cx + w, ybase), (cx, ybase - h)], (90, 120, 230))
    for i, yy in enumerate(range(ybase - h + 3, ybase, 3)):
        half = int(w * (yy - (ybase - h)) / h)
        l.r(cx - half, yy, cx + half, yy, (250, 210, 70) if i % 2 else (240, 90, 140))
    l.ell(cx - 1, ybase - h - 2, cx + 1, ybase - h, (250, 210, 70))

def top_hat(l, x0, x1, ybase, h, col, band, buckle=GOLD):
    l.r(x0 - 2, ybase - 1, x1 + 2, ybase, col)
    l.r(x0, ybase - h, x1, ybase - 1, col)
    l.r(x0, ybase - 4, x1, ybase - 3, band)
    cx = (x0 + x1) // 2
    l.r(cx - 1, ybase - 5, cx + 1, ybase - 2, buckle); l.p(cx, ybase - 4, band)

def bunny_ears(l, xa, xb, ybase, h=11):
    for x in (xa, xb):
        l.ell(x - 2, ybase - h, x + 2, ybase, WHITE)
        l.r(x, ybase - h + 3, x, ybase - 2, (244, 170, 190))

def heart(l, cx, cy, s, col):
    l.ell(cx - s, cy - s, cx, cy, col); l.ell(cx, cy - s, cx + s, cy, col)
    l.poly([(cx - s, cy - s // 2 + 1), (cx + s, cy - s // 2 + 1), (cx, cy + s)], col)

def shamrock(l, cx, cy, col=GREEN):
    for dx, dy in ((-2, 0), (2, 0), (0, -2)): l.ell(cx + dx - 1, cy + dy - 1, cx + dx + 1, cy + dy + 1, col)
    l.r(cx, cy + 1, cx, cy + 3, DGREEN)

def flag(l, x, y, w=8, h=6):
    l.r(x - 1, y, x - 1, y + h + 9, BROWN)
    for i in range(h): l.r(x, y + i, x + w, y + i, RED if i % 2 == 0 else WHITE)
    l.r(x, y, x + 3, y + 2, BLUE); l.p(x + 1, y + 1, WHITE)

def coin(l, x, y): l.ell(x - 2, y - 2, x + 2, y + 2, GOLD); l.p(x, y, (200, 150, 40))


def deputy_costume(h):
    b = deputy_base(); oc = (14, 18, 30)
    if h == "halloween":
        def rc(img):
            def f(x, y, c):
                if 21 <= y <= 33 and 8 <= x <= 27 and c != (14, 18, 30): return (36, 34, 44)
                if 37 <= y <= 44 and 11 <= x <= 25 and c in ((82, 104, 150), (58, 76, 116)): return (36, 34, 44)
                if 11 <= y <= 19 and c in ((226, 178, 136), (186, 134, 98)): return (236, 232, 214)
                if 34 <= y <= 35 and c in ((226, 178, 136), (186, 134, 98)): return (236, 232, 214)
                if 17 <= y <= 19 and c in ((110, 72, 44), (78, 50, 32)): return (236, 232, 214)
                return None
            recolor_where(img, f)
        def front(l):
            for y in (23, 25, 27, 29, 31): l.r(11, y, 15, y, WHITE); l.r(19, y, 23, y, WHITE)
            l.r(17, 22, 17, 32, WHITE)
            l.r(13, 38, 13, 44, WHITE); l.r(21, 38, 21, 44, WHITE)
            l.r(13, 13, 15, 15, BLACK); l.r(20, 13, 22, 15, BLACK); l.r(17, 16, 17, 16, BLACK)
            for x in range(14, 22, 2): l.p(x, 18, BLACK)
        return compose(b, oc, front=front, recolor=rc)
    if h == "christmas":
        def front(l):
            l.poly([(10, 7), (25, 7), (30, -6)], RED); l.r(9, 6, 26, 7, WHITE); l.ell(28, -8, 32, -4, WHITE)
            pts = [(x, y) for x, y in ((2, 35), (4, 34), (6, 34), (8, 36), (8, 38), (7, 40), (5, 41), (3, 40), (2, 38))]
            for i, (x, y) in enumerate(pts): l.p(x, y, [RED, GREEN, GOLD, BLUE][i % 4])
        return compose(b, oc, front=front)
    if h == "newyear":
        return compose(b, oc, front=lambda l: party_hat(l, 18, 2, 11, 4))
    if h == "valentine":
        def clear(img):
            px = img.load()
            for y in range(33, 43):
                for x in range(0, 9): px[x, y] = (0, 0, 0, 0)
        def front2(l):
            # heart-shaped rope lasso (gold rope with a pink heart inside)
            heart(l, 4, 36, 5, (227, 192, 141)); heart(l, 4, 36, 3, (240, 120, 160))
            l.r(8, 36, 10, 37, (227, 192, 141))
        return compose(b, oc, front=front2, recolor=clear)
    if h == "stpatrick":
        return compose(b, oc, front=lambda l: (top_hat(l, 11, 24, 8, 11, DGREEN, (20, 60, 30)), coin(l, 31, 31), shamrock(l, 13, 23)))
    if h == "easter":
        return compose(b, oc, front=lambda l: bunny_ears(l, 14, 21, 2, 12))
    if h == "july4":
        def rc(img):
            def f(x, y, c):
                if 7 <= y <= 8 and 11 <= x <= 24 and c in ((127, 211, 230), (34, 40, 58), (150, 160, 178)):
                    return WHITE if (x + y) % 3 == 0 else (BLUE if x < 18 else RED)
                return None
            recolor_where(img, f)
        return compose(b, oc, recolor=rc, front=lambda l: flag(l, 30, 22))
    if h == "thanksgiving":
        def front(l):
            l.ell(24, 30, 36, 37, (196, 140, 70)); l.ell(25, 30, 35, 34, (150, 70, 40))
            for x in range(26, 35, 3): l.p(x, 31, (230, 190, 120))
        return compose(b, oc, front=front)
    return compose(b, oc)


# ---- Chilly Filly (52x42). Head x0-18 rows 0-13, ear x8-10 rows 0-2, nose x0-2 rows 8-11, blanket x20-31 rows 12-24.
def filly_costume(h):
    b = filly_base(); oc = (14, 18, 30)
    if h == "halloween":
        def front(l):
            l.poly([(4, 4), (8, 4), (3, -8)], (250, 230, 120))
            for y in range(-6, 4, 3): l.r(4, y, 6, y, (240, 140, 200))
            l.ell(22, 18, 30, 26, ORANGE); l.r(25, 16, 26, 18, DGREEN); l.r(24, 20, 24, 25, (200, 100, 30)); l.r(28, 20, 28, 25, (200, 100, 30))
        return compose(b, oc, front=front)
    if h == "christmas":
        def front(l):
            for bx in (7, 11):
                l.line([(bx, 1), (bx - 1, -6)], BROWN, 1); l.line([(bx - 1, -3), (bx - 4, -6)], BROWN, 1); l.line([(bx, -1), (bx + 3, -4)], BROWN, 1)
            l.ell(-2, 8, 3, 12, (230, 40, 40)); l.p(-1, 9, WHITE)
        return compose(b, oc, front=front)
    if h == "newyear": return compose(b, oc, front=lambda l: party_hat(l, 6, 3, 9, 3))
    if h == "valentine": return compose(b, oc, front=lambda l: heart(l, 26, 18, 3, (230, 70, 110)))
    if h == "stpatrick": return compose(b, oc, front=lambda l: shamrock(l, 26, 18))
    if h == "easter": return compose(b, oc, front=lambda l: bunny_ears(l, 7, 11, 3, 9))
    if h == "july4": return compose(b, oc, front=lambda l: flag(l, 34, 4, 7, 5))
    if h == "thanksgiving":
        def front(l):
            for i, (x, y) in enumerate(((12, 12), (13, 14), (14, 16), (15, 18), (17, 19), (19, 20))):
                l.ell(x - 1, y - 1, x + 1, y + 1, [ORANGE, (180, 60, 30), (220, 180, 50)][i % 3])
        return compose(b, oc, front=front)
    return compose(b, oc)
