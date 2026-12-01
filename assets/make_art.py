"""Builds the Cowboy Cooling pixel art (original design): Deputy Degrees and his horse Chilly Filly.

Outputs:
  art_preview.png   both characters and their state frames side by side (preview, not in the app)
  app.ico           icon for the .exe (Deputy's head on a dark tile)
  ../src/CowboyCooling.App/Art/CowboyArt.cs   all frames as data for the app
It also runs fetch_font.py, which downloads the UI font (fonts/, not in the repository).
"""
import os

from PIL import Image

import fetch_font

HERE = os.path.dirname(os.path.abspath(__file__))

PAL = {  # Desert Night
    "K": (14, 18, 30),      # outline (deep navy)
    "S": (226, 178, 136),   # skin
    "s": (186, 134, 98),    # skin shadow
    "T": (201, 160, 106),   # hat and vest (tan)
    "t": (150, 112, 70),    # tan shadow
    "M": (110, 72, 44),     # mustache, belt, boots (brown)
    "m": (78, 50, 32),      # brown shadow
    "I": (127, 211, 230),   # ice blue (bandana, hat band, mane)
    "i": (78, 159, 179),    # ice shadow
    "C": (232, 236, 242),   # shirt
    "c": (178, 190, 208),   # shirt shadow
    "J": (82, 104, 150),    # jeans
    "j": (58, 76, 116),     # jeans shadow
    "G": (227, 192, 141),   # gold / sand (star, buckle, spurs)
    "g": (190, 150, 92),    # gold shadow
    "k": (34, 40, 58),      # eyes, chip core, hooves
    "A": (150, 160, 178),   # temp gun body (grey)
    "a": (104, 114, 134),   # gun shadow
    "R": (224, 104, 124),   # laser dot (red)
    "H": (206, 218, 232),   # horse coat (pale frost grey)
    "h": (150, 168, 192),   # horse shadow
    "W": (255, 255, 255),   # eye shine, frost
    "D": (126, 200, 236),   # sweat drop
    "V": (108, 160, 92),    # cactus green
    "v": (72, 118, 66),     # cactus shadow
    "P": (227, 150, 170),   # pink nose
    "L": (120, 128, 144),   # locked badge (dull grey)
    "l": (88, 96, 112),     # locked badge shadow
}


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.g = [["."] * w for _ in range(h)]

    def p(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.g[y][x] = c

    def r(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.p(x, y, c)

    def outline(self):
        out = [row[:] for row in self.g]
        for y in range(self.h):
            for x in range(self.w):
                if self.g[y][x] != ".":
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < self.w and 0 <= ny < self.h and self.g[ny][nx] not in ".DR":
                        out[y][x] = "K"
                        break
        self.g = out

    def image(self):
        img = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        for y, row in enumerate(self.g):
            for x, c in enumerate(row):
                if c != ".":
                    img.putpixel((x, y), PAL[c] + (255,))
        return img


def deputy(state="ok", bounce=0, lasso=0):
    """Deputy Degrees, front view. state: ok | hot | warm | tip | lasso. bounce lifts the body 1 pixel (idle)."""
    c = Canvas(36, 50)
    b = -bounce
    hat = -2 if state == "tip" else 0  # tip: hat lifted
    # ten-gallon hat: dented crown, wide curled brim
    hb = b + hat
    c.r(11, 3 + hb, 24, 8 + hb, "T")
    c.r(11, 2 + hb, 15, 2 + hb, "T"); c.r(20, 2 + hb, 24, 2 + hb, "T")
    c.r(23, 3 + hb, 24, 8 + hb, "t")
    c.r(11, 7 + hb, 24, 8 + hb, "I")            # hat band
    c.r(17, 6 + hb, 18, 9 + hb, "A"); c.p(17, 7 + hb, "k"); c.p(18, 8 + hb, "k")  # fan badge
    if lasso % 2 == 1 or state == "tip":
        c.p(17, 6 + hb, "k"); c.p(18, 9 + hb, "k"); c.p(17, 7 + hb, "A"); c.p(18, 8 + hb, "A")  # badge turns
    c.r(5, 9 + hb, 30, 10 + hb, "T"); c.r(5, 10 + hb, 30, 10 + hb, "t")
    c.p(4, 8 + hb, "T"); c.p(31, 8 + hb, "T")   # curled brim tips
    if state in ("ok", "tip", "lasso"):
        c.p(8, 9 + hb, "W"); c.p(12, 9 + hb, "W"); c.p(25, 9 + hb, "W")  # frost on the brim
    if state == "tip":
        c.r(12, 11 + b, 23, 11 + b, "M")      # hair under the lifted hat
    # face
    c.r(12, 11 + b, 23, 19 + b, "S")
    c.r(12, 11 + b, 23, 11 + b, "s")          # hat shadow
    c.r(23, 12 + b, 23, 19 + b, "s")
    c.p(11, 14 + b, "S"); c.p(24, 14 + b, "S")  # ears
    c.r(14, 14 + b, 15, 14 + b, "k"); c.r(20, 14 + b, 21, 14 + b, "k")
    c.p(17, 16 + b, "s"); c.p(18, 16 + b, "s")  # nose
    # horseshoe mustache
    c.r(14, 17 + b, 21, 17 + b, "M")
    c.r(14, 18 + b, 14, 19 + b, "M"); c.r(21, 18 + b, 21, 19 + b, "M")
    c.r(16, 18 + b, 19, 18 + b, "m")
    if state in ("hot", "warm"):
        c.p(13, 12 + b, "D"); c.p(24, 12 + b, "D"); c.p(24, 13 + b, "D")  # sweat
    # bandana
    c.r(12, 20 + b, 23, 21 + b, "I"); c.r(15, 22 + b, 20, 22 + b, "I"); c.r(17, 23 + b, 18, 23 + b, "i")
    # shirt and vest
    c.r(11, 22 + b, 24, 35 + b, "C")
    c.r(22, 22 + b, 24, 35 + b, "c")
    c.r(11, 22 + b, 14, 35 + b, "T"); c.r(21, 22 + b, 24, 35 + b, "T"); c.r(24, 22 + b, 24, 35 + b, "t")
    # star badge with a CPU chip in the middle
    c.r(12, 25 + b, 14, 27 + b, "G"); c.p(13, 24 + b, "G"); c.p(13, 28 + b, "G")
    c.p(11, 26 + b, "G"); c.p(15, 26 + b, "G"); c.p(13, 26 + b, "k")
    # left arm: hangs down, or up (tips the hat, wipes the forehead, spins the lasso)
    if state == "tip":
        c.r(8, 16 + b, 10, 23 + b, "C"); c.r(8, 16 + b, 8, 23 + b, "c"); c.r(9, 8 + hat + b, 11, 9 + hat + b, "S"); c.r(9, 10 + hat + b, 10, 15 + b, "C")
    elif state == "warm":
        c.r(8, 18 + b, 10, 23 + b, "C"); c.r(8, 18 + b, 8, 23 + b, "c"); c.r(9, 13 + b, 13, 15 + b, "C"); c.r(12, 12 + b, 15, 13 + b, "S")
    elif state == "lasso":
        c.r(8, 10 + b, 10, 23 + b, "C"); c.r(8, 10 + b, 8, 23 + b, "c"); c.r(8, 8 + b, 10, 9 + b, "S")
        # spinning loop of fan cable above the hat: two shapes
        loop = [(2, 0), (5, -1), (9, -1), (12, 0), (13, 2), (11, 4), (7, 5), (3, 4), (1, 2)] if lasso % 2 == 0 else \
               [(1, 1), (4, -1), (8, -2), (12, -1), (14, 1), (12, 3), (8, 4), (4, 4), (2, 3)]
        for (dx, dy) in loop:
            c.p(dx, 2 + dy + b, "G"); c.p(dx + 1, 2 + dy + b, "G")
        c.r(9, 4 + b, 9, 7 + b, "G")
    else:
        c.r(8, 22 + b, 10, 33 + b, "C"); c.r(8, 22 + b, 8, 33 + b, "c")
        c.r(8, 34 + b, 10, 35 + b, "S")
    # right arm holds the infrared temp gun
    if state == "hot":   # gun raised and aimed
        c.r(25, 22 + b, 27, 24 + b, "C"); c.r(27, 18 + b, 29, 23 + b, "C"); c.r(29, 18 + b, 29, 23 + b, "c")
        c.r(27, 16 + b, 29, 17 + b, "S")
        c.r(27, 13 + b, 33, 15 + b, "A"); c.r(27, 15 + b, 33, 15 + b, "a"); c.r(28, 16 + b, 29, 17 + b, "a")
        c.p(34, 14 + b, "R"); c.p(35, 14 + b, "R")
    else:                # gun in the holster on the hip
        c.r(25, 22 + b, 27, 33 + b, "C"); c.r(27, 22 + b, 27, 33 + b, "c")
        c.r(25, 34 + b, 27, 35 + b, "S")
        c.r(25, 36 + b, 28, 38 + b, "M"); c.r(26, 35 + b, 29, 36 + b, "A"); c.p(30, 35 + b, "R")
    # belt and buckle
    c.r(11, 36 + b, 24, 37 + b, "M"); c.r(16, 36 + b, 19, 37 + b, "G"); c.r(17, 36 + b, 18, 37 + b, "g")
    # fan-cable lasso on the left hip (not while he spins it)
    for (x, y) in ([] if state == "lasso" else ((4, 36), (5, 35), (6, 35), (7, 36), (8, 37), (8, 38), (7, 39), (6, 40), (5, 40), (4, 39), (3, 38), (3, 37))):
        c.p(x, y + b, "G")
    if state != "lasso":
        c.p(9, 37 + b, "I"); c.p(10, 37 + b, "I")  # cable plug
    # jeans and boots (legs stay on the ground when he bounces)
    c.r(11, 38, 16, 44, "J"); c.r(19, 38, 24, 44, "J"); c.r(16, 38, 16, 44, "j"); c.r(24, 38, 24, 44, "j")
    if bounce == 0:
        c.r(17, 38, 18, 39, "J")
    c.r(10, 45, 16, 47, "M"); c.r(19, 45, 25, 47, "M"); c.r(10, 47, 16, 47, "m"); c.r(19, 47, 25, 47, "m")
    c.p(9, 46, "G"); c.p(26, 46, "G")          # spurs
    c.outline()
    return c


def filly(state="ok", tail=0, legs="stand"):
    """Chilly Filly, side view facing left. state: ok | hot (ears up, hoof stamp) | eat (head down) | nap. tail swings 0/1.
    legs: stand | run0 (legs stretched out) | run1 (legs gathered under her), for the gallop on the Watch strip."""
    c = Canvas(52, 42)
    if state == "eat":
        return filly_eat(tail)
    # body
    c.r(14, 15, 38, 27, "H")
    c.r(13, 17, 13, 25, "H"); c.r(39, 16, 39, 26, "H")
    c.r(14, 25, 38, 27, "h")
    for x in (18, 24, 30, 35):             # frosty dapples
        c.p(x, 19, "h"); c.p(x + 2, 22, "h")
    # neck and head
    for i, y in enumerate(range(6, 18)):
        c.r(8 + i // 3, y, 16 + i // 3, y, "H")
    c.r(2, 4, 12, 11, "H")
    c.r(1, 8, 6, 12, "h"); c.p(2, 9, "P"); c.p(2, 11, "k")   # muzzle, nostril
    c.r(1, 12, 5, 12, "h")
    if state == "nap":
        c.r(6, 6, 8, 6, "k")                # closed eye
        c.p(1, 1, "W"); c.r(2, 0, 3, 0, "W"); c.p(3, 1, "W"); c.p(2, 2, "W"); c.r(2, 3, 4, 3, "W")  # little Z
    else:
        c.p(7, 6, "k"); c.p(6, 6, "W")     # eye with shine
    ear_y = 0 if state == "hot" else 1
    c.r(9, ear_y, 10, 3, "H"); c.p(9, ear_y + 1, "P")
    # ice-blue mane
    for y in range(3, 15):
        x = 11 + (y - 3) // 2
        c.r(x, y, x + 2, y, "I")
        c.p(x + 2, y, "i")
    c.r(11, 2, 13, 4, "I")                 # forelock
    # saddle blanket and saddle
    c.r(20, 12, 31, 20, "I"); c.r(20, 20, 31, 20, "G"); c.r(20, 12, 20, 20, "G"); c.r(31, 12, 31, 20, "G")
    c.r(22, 10, 30, 13, "M"); c.r(22, 13, 30, 13, "m"); c.r(22, 7, 23, 9, "M")  # saddle + horn
    c.r(25, 14, 26, 23, "m"); c.r(24, 23, 27, 24, "G")                         # stirrup
    # legs and hooves
    if legs == "stand":
        front_lift = 2 if state == "hot" else 0
        for x0, lift in ((15, front_lift), (19, 0), (32, 0), (36, 0)):
            c.r(x0, 28, x0 + 2, 36 - lift, "H"); c.r(x0 + 2, 28, x0 + 2, 36 - lift, "h")
            c.r(x0, 37 - lift, x0 + 2, 38 - lift, "k")
    else:
        # gallop: each leg leans by "slant" pixels from hip to hoof; "lift" folds it up
        pose = {"run0": ((15, -4, 0), (19, -2, 1), (32, 3, 1), (36, 5, 0)),
                "run1": ((15, 2, 3), (19, 3, 2), (32, -2, 2), (36, -1, 3))}[legs]
        for x0, slant, lift in pose:
            bottom = 36 - lift
            for y in range(28, bottom + 1):
                dx = round((y - 28) * slant / 8)
                c.r(x0 + dx, y, x0 + 2 + dx, y, "H"); c.p(x0 + 2 + dx, y, "h")
            dx = round((bottom - 28) * slant / 8)
            c.r(x0 + dx, bottom + 1, x0 + 2 + dx, bottom + 2, "k")
    # flowing ice tail
    sw = tail
    for i, y in enumerate(range(15, 33)):
        x = 40 + min(i, 6) // 2 + (sw if i > 8 else 0)
        c.r(x, y, x + 2, y, "I"); c.p(x + 2, y, "i")
    c.outline()
    return c


def ride(frame=0):
    """Deputy Degrees riding Chilly Filly at a gallop (side view, facing left). frame 0/1 for the Watch strip."""
    c = Canvas(52, 70)
    bob = frame                                   # the horse and rider lift 1 pixel on the gathered step
    horse = filly("ok", tail=frame, legs="run0" if frame == 0 else "run1")
    for y, row in enumerate(horse.g):
        for x, ch in enumerate(row):
            if ch != ".":
                c.p(x, y + 28 - bob, ch)
    rider = deputy("ok")
    for y, row in enumerate(rider.g[:38]):        # hat to belt; he sits in the saddle
        for x, ch in enumerate(row):
            if ch != ".":
                c.p(x + 8, y + 2 - bob, ch)
    # one leg down the side of the horse, boot in the stirrup
    c.r(24, 40 - bob, 27, 48 - bob, "J"); c.r(27, 40 - bob, 27, 48 - bob, "j")
    c.r(23, 49 - bob, 28, 51 - bob, "M"); c.r(23, 51 - bob, 28, 51 - bob, "m"); c.p(29, 50 - bob, "G")
    c.outline()
    return c


def tumbleweed(turn=0):
    """A small tumbleweed, 14 x 14. turn 0..3 turns it by 90 degrees (exact pixels, no blur)."""
    c = Canvas(14, 14)
    ring = [(5, 0), (6, 0), (7, 0), (8, 0), (3, 1), (4, 1), (9, 1), (10, 1), (2, 2), (11, 2), (1, 3), (12, 3), (1, 4), (12, 4),
            (0, 5), (13, 5), (0, 6), (13, 6), (0, 7), (13, 7), (0, 8), (13, 8), (1, 9), (12, 9), (1, 10), (12, 10),
            (2, 11), (11, 11), (3, 12), (4, 12), (9, 12), (10, 12), (5, 13), (6, 13), (7, 13), (8, 13)]
    twigs = [(3, 3), (4, 4), (5, 5), (6, 6), (7, 7), (8, 8), (9, 9), (10, 10), (10, 3), (9, 4), (8, 5), (5, 8), (4, 9), (3, 10),
             (6, 2), (6, 3), (7, 4), (2, 7), (3, 7), (4, 6), (11, 6), (10, 7), (9, 6), (7, 11), (7, 10), (6, 9)]
    for x, y in ring:
        c.p(x, y, "g" if (x + y) % 3 else "M")
    for x, y in twigs:
        c.p(x, y, "t" if (x * y) % 2 else "M")
    for _ in range(turn % 4):                     # turn 90 degrees clockwise
        c.g = [list(r) for r in zip(*c.g[::-1])]
    return c


def cactus():
    """A saguaro cactus, 18 x 28."""
    c = Canvas(18, 28)
    c.r(7, 1, 10, 27, "V"); c.r(10, 1, 10, 27, "v"); c.r(8, 0, 9, 0, "V")
    c.r(2, 9, 4, 16, "V"); c.r(2, 16, 6, 18, "V"); c.r(4, 18, 6, 18, "v"); c.r(2, 8, 3, 8, "V")
    c.r(13, 5, 15, 13, "V"); c.r(11, 13, 15, 15, "V"); c.r(15, 6, 15, 15, "v"); c.r(14, 4, 15, 4, "V")
    for y in range(3, 26, 4):
        c.p(8, y, "v")                            # ribs
    c.p(3, 11, "v"); c.p(14, 8, "v")
    c.p(8, 0, "R"); c.p(9, 0, "R")               # small flower on top
    c.outline()
    return c


def filly_eat(tail=0):
    """Chilly Filly with her head down at a hay bale."""
    c = Canvas(52, 42)
    c.r(14, 15, 38, 27, "H"); c.r(13, 17, 13, 25, "H"); c.r(39, 16, 39, 26, "H"); c.r(14, 25, 38, 27, "h")
    for x in (18, 24, 30, 35):
        c.p(x, 19, "h"); c.p(x + 2, 22, "h")
    for i, y in enumerate(range(16, 30)):     # neck goes down
        c.r(9 + i // 4, y, 16 + i // 5, y, "H")
    c.r(3, 28, 12, 34, "H"); c.r(2, 31, 6, 35, "h"); c.p(3, 33, "P")
    c.p(9, 30, "k")
    for y in range(14, 27):
        c.r(15, y, 17, y, "I"); c.p(17, y, "i")
    c.r(20, 12, 31, 20, "I"); c.r(20, 20, 31, 20, "G"); c.r(20, 12, 20, 20, "G"); c.r(31, 12, 31, 20, "G")
    c.r(22, 10, 30, 13, "M"); c.r(22, 13, 30, 13, "m"); c.r(22, 7, 23, 9, "M")
    c.r(25, 14, 26, 23, "m"); c.r(24, 23, 27, 24, "G")
    for x0 in (15, 19, 32, 36):
        c.r(x0, 28, x0 + 2, 36, "H"); c.r(x0 + 2, 28, x0 + 2, 36, "h"); c.r(x0, 37, x0 + 2, 38, "k")
    c.r(0, 35, 9, 38, "G"); c.r(0, 37, 9, 38, "g"); c.p(2, 34, "G"); c.p(6, 34, "G")  # hay bale
    for i, y in enumerate(range(15, 33)):
        x = 40 + min(i, 6) // 2 + (tail if i > 8 else 0)
        c.r(x, y, x + 2, y, "I"); c.p(x + 2, y, "i")
    c.outline()
    return c


def preview():
    frames = [
        ("Deputy OK", deputy("ok").image()),
        ("Deputy idle", deputy("ok", bounce=1).image()),
        ("Deputy HOT", deputy("hot").image()),
        ("Deputy tip", deputy("tip").image()),
        ("Deputy warm", deputy("warm").image()),
        ("Deputy lasso", deputy("lasso", lasso=0).image()),
        ("Deputy lasso 2", deputy("lasso", lasso=1).image()),
        ("Filly OK", filly("ok").image()),
        ("Filly tail", filly("ok", tail=1).image()),
        ("Filly HOT", filly("hot").image()),
        ("Filly eat", filly("eat").image()),
        ("Filly nap", filly("nap").image()),
        ("Ride 0", ride(0).image()),
        ("Ride 1", ride(1).image()),
        ("Tumbleweed", tumbleweed(0).image()),
        ("Cactus", cactus().image()),
    ]
    scale, pad = 6, 24
    wsum = sum(f.width * scale + pad for _, f in frames) + pad
    hmax = max(f.height for _, f in frames) * scale + pad * 2 + 18
    sheet = Image.new("RGB", (wsum, hmax), (18, 24, 38))
    ground = hmax - pad - 6
    x = pad
    for _, f in frames:
        big = f.resize((f.width * scale, f.height * scale), Image.NEAREST)
        sheet.paste(big, (x, ground - big.height), big)
        x += big.width + pad
    for gx in range(0, wsum):                     # sand ground line
        for gy in range(ground, ground + 4):
            sheet.putpixel((gx, gy), (227, 192, 141) if (gx // 6) % 2 == 0 else (190, 150, 92))
    sheet.save(os.path.join(HERE, "art_preview.png"))


# Sheriff badges: a six-point sheriff star with ball tips and a 5 x 5 sign in the middle.
BADGE_SIGNS = {
    "ride":    ["K...K", "K...K", "K...K", ".K.K.", "..K.."],   # horseshoe
    "rodeo":   [".KKK.", "K.K.K", "KKKKK", "K.K.K", ".KKK."],   # game pad
    "week":    ["KKKKK", "....K", "...K.", "..K..", "..K.."],   # 7
    "month":   ["K.K.K", ".KKK.", "KKKKK", ".KKK.", "K.K.K"],   # snowflake
    "night":   [".KK..", "KK...", "KK...", "KK...", ".KK.."],   # moon
    "clean":   ["....K", "...K.", "..K..", "KKK..", "KKK.."],   # broom
    "photo":   [".K...", "KKKKK", "K.K.K", "KK.KK", "KKKKK"],   # camera
    "marathon": [".KKK.", "K.K.K", "K.KKK", "K...K", ".KKK."],  # clock
    "ice":     ["..K..", ".KKK.", "KKKKK", "KKKKK", ".KKK."],   # drop
    "boss":    [".KKK.", ".KKK.", "KKKKK", ".....", "....."],   # hat
}


def badge(sign, locked=False):
    """A sheriff badge, 24 x 24. Gold when earned, dull grey when locked."""
    import math
    c = Canvas(24, 24)
    face, shade = ("L", "l") if locked else ("G", "g")
    cx, cy = 11.5, 12.0
    pts = []
    for i in range(12):
        a = math.pi / 2 + i * math.pi / 6
        rad = 10.0 if i % 2 == 0 else 6.4
        pts.append((cx + rad * math.cos(a), cy - rad * math.sin(a)))

    def inside(x, y):
        hit = False
        for i in range(len(pts)):
            (x0, y0), (x1, y1) = pts[i], pts[i - 1]
            if (y0 > y) != (y1 > y) and x < (x1 - x0) * (y - y0) / (y1 - y0) + x0:
                hit = not hit
        return hit
    for y in range(24):
        for x in range(24):
            if inside(x + 0.5, y + 0.5):
                c.p(x, y, shade if x + 0.5 > cx + 3 or y + 0.5 > cy + 4 else face)
    for i in range(0, 12, 2):                   # ball tips
        bx, by = pts[i]
        bx, by = int(round(cx + 10.4 * (bx - cx) / 10.0)), int(round(cy + 10.4 * (by - cy) / 10.0))
        c.r(bx - 1, by - 1, bx, by, face)
    c.outline()
    for y, row in enumerate(BADGE_SIGNS[sign]):
        for x, ch in enumerate(row):
            if ch != ".":
                c.p(9 + x, 10 + y, "l" if locked else "M")
    return c


FRAMES = {
    "deputy_ok": lambda: deputy("ok"),
    "deputy_idle": lambda: deputy("ok", bounce=1),
    "deputy_hot": lambda: deputy("hot"),
    "filly_ok": lambda: filly("ok"),
    "filly_tail": lambda: filly("ok", tail=1),
    "filly_hot": lambda: filly("hot"),
    "deputy_tip": lambda: deputy("tip"),
    "deputy_warm": lambda: deputy("warm"),
    "deputy_lasso0": lambda: deputy("lasso", lasso=0),
    "deputy_lasso1": lambda: deputy("lasso", lasso=1),
    "filly_eat": lambda: filly("eat"),
    "filly_eat2": lambda: filly("eat", tail=1),
    "filly_nap": lambda: filly("nap"),
    "ride0": lambda: ride(0),
    "ride1": lambda: ride(1),
    "tumble0": lambda: tumbleweed(0),
    "tumble1": lambda: tumbleweed(1),
    "tumble2": lambda: tumbleweed(2),
    "tumble3": lambda: tumbleweed(3),
    "cactus": lambda: cactus(),
    **{f"badge_{k}": (lambda kk: (lambda: badge(kk)))(k) for k in BADGE_SIGNS},
    "badge_locked": lambda: badge("boss", locked=True),
}


class Rows:
    """Pixel rows made from an RGBA image (for the holiday costume frames)."""
    def __init__(self, g): self.g = g


def holiday_frames():
    """Adds deputy_<holiday> and filly_<holiday> frames. New colors get new palette characters."""
    import make_holidays as mh
    by_color = {v: k for k, v in PAL.items()}
    spare = iter("0123456789#$%&*+-=@^~!?<>:;|/(){}[]_ZYXVUQONLFEBzyxvuqonlfebdrw")
    frames = {}
    for h in mh.HOLIDAYS:
        for name, img in ((f"deputy_{h}", mh.deputy_costume(h)), (f"filly_{h}", mh.filly_costume(h))):
            rows = []
            for y in range(img.height):
                row = []
                for x in range(img.width):
                    r, g, b, a = img.getpixel((x, y))
                    if a < 128:
                        row.append("."); continue
                    if (r, g, b) not in by_color:
                        ch = next(spare)
                        while ch in PAL: ch = next(spare)
                        PAL[ch] = (r, g, b); by_color[(r, g, b)] = ch
                    row.append(by_color[(r, g, b)])
                rows.append(row)
            frames[name] = (lambda rr: (lambda: Rows(rr)))(rows)
    return frames


def write_cs():
    FRAMES.update(holiday_frames())
    used = sorted({ch for f in FRAMES.values() for row in f().g for ch in row if ch != "."})
    out = ["// <auto-generated> by assets/make_art.py. Do not edit by hand. </auto-generated>",
           "namespace CowboyCooling.App.Art;", "",
           "/// <summary>Deputy Degrees and Chilly Filly. '.' is transparent; other characters map to Colors.</summary>",
           "public static class CowboyArt", "{",
           "    public static readonly IReadOnlyDictionary<string, string[]> Frames = new Dictionary<string, string[]>", "    {"]
    for name, make in FRAMES.items():
        out.append(f'        ["{name}"] = new[]')
        out.append("        {")
        for row in make().g:
            out.append(f'            "{"".join(row)}",')
        out.append("        },")
    out += ["    };", "", "    public static readonly IReadOnlyDictionary<char, uint> Colors = new Dictionary<char, uint>", "    {"]
    for ch in used:
        r, g, b = PAL[ch]
        out.append(f"        ['{ch}'] = 0x{r:02X}{g:02X}{b:02X},")
    out += ["    };", "}", ""]
    path = os.path.join(HERE, "..", "src", "CowboyCooling.App", "Art", "CowboyArt.cs")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out))


def write_icon():
    head = deputy("ok").image().crop((2, 0, 34, 32))      # hat and face
    tile = Image.new("RGBA", (36, 36), (0, 0, 0, 0))
    for y in range(36):
        for x in range(36):
            corner = min(x, 35 - x) + min(y, 35 - y)
            if corner >= 3:
                edge = corner == 3 or min(x, 35 - x) == 0 or min(y, 35 - y) == 0
                # "Turquoise night" tile with a turquoise rim (owner look 2026-11-30)
                tile.putpixel((x, y), (63, 193, 176, 255) if edge else (23, 48, 45, 255))
    tile.paste(head, (2, 3), head)
    sizes = [16, 24, 32, 48, 64, 128, 256]
    big = tile.resize((288, 288), Image.NEAREST)
    big.save(os.path.join(HERE, "app.ico"), sizes=[(s, s) for s in sizes])


def write_mascot_images():
    """Family rule: every mascot has a full body image, a bust image and an icon image (PNG, pixel-sharp)."""
    out = os.path.join(HERE, "mascot")
    os.makedirs(out, exist_ok=True)
    body = deputy("ok").image()
    bust = body.crop((0, 0, 36, 34))                      # hat, face, bandana and chest star
    body.resize((body.width * 8, body.height * 8), Image.NEAREST).save(os.path.join(out, "deputy-full.png"))
    bust.resize((bust.width * 8, bust.height * 8), Image.NEAREST).save(os.path.join(out, "deputy-bust.png"))
    horse = filly("ok").image()
    horse.resize((horse.width * 8, horse.height * 8), Image.NEAREST).save(os.path.join(out, "chilly-filly-full.png"))
    Image.open(os.path.join(HERE, "app.ico")).convert("RGBA").resize((256, 256), Image.NEAREST).save(os.path.join(out, "deputy-icon.png"))


if __name__ == "__main__":
    fetch_font.fetch()
    preview()
    write_cs()
    write_icon()
    write_mascot_images()
