"""SCP-095 comic art (user 2026-12-18: "make the scp-095 comic books have actual panels and look like whats described in lore").

Original 1932-pulp style panel art for "The Atomic Adventures of Ronnie Ray-Gun": flat four-colour fills, heavy black ink
lines, Ben-Day dots in the skies and shadows, yellowed newsprint. Ronnie is a generic square-jawed spaceman in a fishbowl
helmet - not a likeness of anyone. The game lays the panels out at runtime (AnnexComics.cs) and letters the captions and
balloons over them, so the lost issues can show what is happening in the run.

Writes game/assets/annex/comic095/<key>.png: panels 640x480, covers 600x820.
"""
import math, os, random
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "game", "assets", "annex", "comic095")
os.makedirs(OUT, exist_ok=True)
SS = 2  # supersample

INK = (20, 16, 18)
PAPER = (238, 226, 196)
# a 1930s four-colour palette, slightly off-register and faded
RED = (200, 52, 40); DRED = (130, 30, 26)
YEL = (238, 196, 60); DYEL = (190, 140, 30)
BLUE = (52, 92, 160); DBLUE = (24, 40, 86); NAVY = (14, 18, 44)
GRN = (70, 140, 70); DGRN = (34, 80, 40); LIME = (150, 190, 70)
PURP = (120, 60, 140); DPURP = (66, 30, 84)
SKIN = (240, 190, 150); DSKIN = (200, 140, 104)
GREY = (150, 150, 146); DGREY = (88, 88, 90); LGREY = (200, 200, 194)
WHITE = (250, 246, 232); BROWN = (110, 70, 40); DBROWN = (60, 36, 22); TAR = (30, 22, 18)
ORANGE = (236, 130, 40); CONC = (170, 160, 140); SILVER = (196, 204, 210)


class P:
    """A panel canvas in unit coordinates: x 0..1000, y 0..h (h = 750 for panels, 1366 for covers)."""

    def __init__(self, w, h, bg=PAPER):
        self.W, self.H = w * SS, h * SS
        self.k = self.W / 1000
        self.img = Image.new("RGB", (self.W, self.H), bg)
        self.d = ImageDraw.Draw(self.img)
        self.uh = h * 1000 / w

    def p(self, pts):
        return [(x * self.k, y * self.k) for x, y in pts]

    def poly(self, pts, fill, w=5, ink=INK):
        self.d.polygon(self.p(pts), fill=fill, outline=None)
        if w: self.d.line(self.p(pts + [pts[0]]), fill=ink, width=int(w * SS), joint="curve")

    def rect(self, x0, y0, x1, y1, fill, w=5):
        self.poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], fill, w)

    def ell(self, cx, cy, rx, ry, fill, w=5, ink=INK):
        box = [(cx - rx) * self.k, (cy - ry) * self.k, (cx + rx) * self.k, (cy + ry) * self.k]
        self.d.ellipse(box, fill=fill, outline=ink if w else None, width=int(w * SS) if w else 0)

    def line(self, pts, w=5, col=INK):
        self.d.line(self.p(pts), fill=col, width=max(1, int(w * SS)), joint="curve")

    def arc(self, cx, cy, rx, ry, a0, a1, w=5, col=INK):
        box = [(cx - rx) * self.k, (cy - ry) * self.k, (cx + rx) * self.k, (cy + ry) * self.k]
        self.d.arc(box, a0, a1, fill=col, width=int(w * SS))

    def dots(self, x0, y0, x1, y1, col, step=14, r=3.2, fade=None):
        """Ben-Day dots over a rectangle (fade: dot size grows from top (0) to bottom (1))."""
        y = y0; row = 0
        while y < y1:
            x = x0 + (step / 2 if row % 2 else 0)
            while x < x1:
                rr = r * ((y - y0) / max(1, y1 - y0) if fade == "down" else 1 - (y - y0) / max(1, y1 - y0) if fade == "up" else 1)
                if rr > 0.6: self.ell(x, y, rr, rr, col, 0)
                x += step
            y += step * 0.866; row += 1

    def save(self, name):
        img = self.img.resize((self.W // SS, self.H // SS), Image.LANCZOS)
        # newsprint: a little warm grain, faded colours
        px = img.load(); rnd = random.Random(hash(name) & 0xffff)
        w, h = img.size
        for _ in range(w * h // 40):
            x, y = rnd.randrange(w), rnd.randrange(h)
            r, g, b = px[x, y]; n = rnd.randint(-14, 8)
            px[x, y] = (max(0, min(255, r + n)), max(0, min(255, g + n)), max(0, min(255, b + n - 4)))
        img = Image.blend(img, Image.new("RGB", img.size, PAPER), 0.1)
        img.save(os.path.join(OUT, name + ".png"))


# ------------------------------------------------------------------ backgrounds

def space(c, top=NAVY, bottom=DBLUE, stars=90, seed=1):
    rnd = random.Random(seed)
    c.rect(0, 0, 1000, c.uh, top, 0)
    c.rect(0, c.uh * 0.55, 1000, c.uh, bottom, 0)
    c.dots(0, c.uh * 0.35, 1000, c.uh * 0.6, bottom, 16, 5, "down")
    for _ in range(stars):
        x, y, r = rnd.uniform(0, 1000), rnd.uniform(0, c.uh), rnd.choice([2, 2, 3, 5])
        c.ell(x, y, r, r, WHITE if r < 5 else YEL, 0)
        if r == 5: c.line([(x - 12, y), (x + 12, y)], 2, YEL); c.line([(x, y - 12), (x, y + 12)], 2, YEL)


def saturn(c, cx, cy, r):
    c.ell(cx, cy, r * 2.1, r * 0.5, None, 9, DYEL)
    c.ell(cx, cy, r, r, ORANGE, 5)
    for k in (-0.4, 0, 0.35): c.arc(cx, cy + k * r, r * 0.98, r * 0.25, 0, 180, 4, DYEL)
    c.d.arc([(cx - r * 2.1) * c.k, (cy - r * 0.5) * c.k, (cx + r * 2.1) * c.k, (cy + r * 0.5) * c.k], 0, 180, fill=YEL, width=int(9 * SS))
    c.d.arc([(cx - r * 2.1) * c.k, (cy - r * 0.5) * c.k, (cx + r * 2.1) * c.k, (cy + r * 0.5) * c.k], 0, 180, fill=INK, width=int(2 * SS))


def corridor(c, wall=GREY, floor=DGREY, light=YEL, vx=500, vy=330):
    """A station corridor in one-point perspective."""
    H = c.uh
    c.rect(0, 0, 1000, H, wall, 0)
    c.poly([(0, H), (1000, H), (vx + 120, vy + 90), (vx - 120, vy + 90)], floor, 4)
    c.poly([(0, 0), (1000, 0), (vx + 120, vy - 90), (vx - 120, vy - 90)], DGREY, 4)
    c.rect(vx - 120, vy - 90, vx + 120, vy + 90, NAVY, 4)
    c.poly([(0, 0), (vx - 120, vy - 90), (vx - 120, vy + 90), (0, H)], wall, 4)
    c.poly([(1000, 0), (vx + 120, vy - 90), (vx + 120, vy + 90), (1000, H)], LGREY, 4)
    for t in (0.25, 0.5, 0.75):   # ribs
        x0 = t * (vx - 120); x1 = 1000 - t * (1000 - vx - 120)
        y0 = t * (vy - 90); y1 = H - t * (H - vy - 90)
        c.line([(x0, y1), (x0, y0), (x1, y0), (x1, y1)], 4)
        c.rect(x0 + 40, y0 - 6, x1 - 40, y0 + 10, light, 2)
    c.line([(0, H * 0.4), (vx - 120, vy - 30)], 7, DGREY); c.line([(0, H * 0.45), (vx - 120, vy - 20)], 4, INK)
    c.dots(0, H * 0.7, 1000, H, INK, 18, 3, "down")


def jungle(c, seed=3):
    rnd = random.Random(seed)
    c.rect(0, 0, 1000, c.uh, (210, 170, 200), 0)
    c.dots(0, 0, 1000, c.uh * 0.5, (240, 200, 120), 16, 5, "up")
    c.ell(760, 120, 70, 70, (250, 220, 120), 4)
    for _ in range(26):
        x, base, h = rnd.uniform(-50, 1050), c.uh + 20, rnd.uniform(200, 520)
        col = rnd.choice([PURP, DPURP, (150, 80, 170)])
        for side in (-1, 1):
            for k in range(5):
                a = math.radians(90 + side * (12 + k * 14))
                tip = (x + math.cos(a) * h * (1 - k * 0.12), base - math.sin(a) * h * (1 - k * 0.12))
                c.poly([(x - 8, base), tip, (x + 8, base)], col, 3)
    c.dots(0, c.uh * 0.6, 1000, c.uh, DPURP, 16, 4, "down")


def concrete_room(c, wall=CONC, floor=(120, 112, 100)):
    H = c.uh
    c.rect(0, 0, 1000, H * 0.68, wall, 0)
    c.rect(0, H * 0.68, 1000, H, floor, 4)
    for x in range(0, 1001, 250): c.line([(x, 0), (x, H * 0.68)], 3, (140, 130, 112))
    c.dots(0, 0, 1000, H * 0.68, (140, 130, 112), 20, 3)


# ------------------------------------------------------------------ figures

def ronnie(c, x, y, s=1.0, pose="stand", face=1, eyes="open", helmet=True):
    """Ronnie Ray-Gun standing on (x, y) (feet), about 560*s tall. face: 1 = facing right, -1 = left."""
    def T(px, py): return (x + px * s * face, y + py * s)
    def poly(pts, col, w=5): c.poly([T(a, b) for a, b in pts], col, w)
    # legs and boots
    if pose == "run":
        poly([(-30, -250), (10, -250), (70, -120), (110, -20), (70, 0), (30, -110)], RED)
        poly([(-10, -250), (30, -250), (-40, -120), (-110, -40), (-140, -70), (-80, -130)], DRED)
        poly([(60, -30), (130, -30), (140, 0), (60, 0)], DBROWN); poly([(-150, -80), (-100, -40), (-120, -20), (-170, -60)], DBROWN)
    else:
        poly([(-45, -250), (-5, -250), (-10, -40), (-50, -40)], RED); poly([(5, -250), (45, -250), (50, -40), (10, -40)], DRED)
        poly([(-60, -50), (-5, -50), (0, 0), (-75, 0)], DBROWN); poly([(5, -50), (60, -50), (75, 0), (5, 0)], DBROWN)
    # torso: tunic, belt, a bolt on the chest
    poly([(-75, -430), (75, -430), (60, -250), (-60, -250)], RED)
    poly([(-62, -275), (62, -275), (60, -248), (-60, -248)], YEL, 4)
    poly([(-10, -410), (25, -410), (5, -360), (30, -360), (-20, -295), (-5, -350), (-30, -350)], YEL, 3)
    # holster and ray-gun on the hip unless drawn
    if pose not in ("gun", "duel"):
        poly([(55, -275), (85, -275), (80, -205), (60, -205)], BROWN, 4)
    # arms
    def arm(sx, kind):
        sh = (sx * 78, -420)
        if kind == "down": el, ha = (sx * 92, -330), (sx * 88, -250)
        elif kind == "point": el, ha = (sx * 160, -430), (sx * 250, -440)
        elif kind == "gun": el, ha = (sx * 170, -400), (sx * 260, -410)
        elif kind == "up": el, ha = (sx * 110, -520), (sx * 120, -610)
        elif kind == "fist": el, ha = (sx * 150, -470), (sx * 240, -520)
        elif kind == "wheel": el, ha = (sx * 140, -350), (sx * 200, -330)
        elif kind == "salute": el, ha = (sx * 150, -470), (sx * 60, -560)
        elif kind == "shield": el, ha = (sx * 110, -480), (sx * 40, -540)
        elif kind == "back": el, ha = (sx * 40, -330), (sx * -40, -300)
        else: el, ha = (sx * 92, -330), (sx * 88, -250)
        c.line([T(*sh), T(*el), T(*ha)], 34 * s, INK); c.line([T(*sh), T(*el), T(*ha)], 26 * s, RED if sx > 0 else DRED)
        c.ell(*T(*ha), 20 * s, 20 * s, SKIN, 4)
        return ha
    poses = {"stand": ("down", "down"), "point": ("point", "down"), "gun": ("gun", "down"), "duel": ("fist", "back"), "wheel": ("wheel", "wheel"),
             "salute": ("salute", "down"), "shield": ("shield", "down"), "run": ("fist", "back"), "up": ("up", "down"), "blink": ("shield", "down")}
    fr, bk = poses.get(pose, ("down", "down"))
    arm(-1, bk)
    hand = arm(1, fr)
    if pose in ("gun", "duel") or fr == "gun":
        hx, hy = hand
        g = lambda a, b: (hx + a * s * face, hy + b * s)
        c.poly([g(-10, -10), g(70, -18), g(74, 4), g(10, 8), g(0, 40), g(-18, 36)], SILVER, 4)
        c.ell(*g(78, -7), 9 * s, 9 * s, YEL, 3)
        if pose == "gun":
            c.line([g(80, -8), g(260, -14)], 12 * s, YEL); c.line([g(80, -8), g(260, -14)], 4 * s, WHITE)
    # neck and head: square jaw, quiff
    poly([(-18, -460), (18, -460), (18, -428), (-18, -428)], SKIN, 3)
    poly([(-40, -560), (38, -560), (46, -500), (34, -462), (-30, -462), (-42, -500)], SKIN)
    poly([(-44, -560), (40, -575), (50, -548), (30, -540), (-44, -540)], (230, 180, 60), 4)   # the quiff, golden
    c.line([T(-8, -480), T(20, -480)], 4 * s)   # mouth
    c.line([T(6, -522), T(22, -505), T(8, -500)], 3 * s)   # nose
    if eyes == "open":
        c.ell(*T(18, -530), 7 * s, 6 * s, WHITE, 3); c.ell(*T(21, -530), 3 * s, 3 * s, INK, 0)
        c.line([T(6, -544), T(30, -546)], 5 * s)
    elif eyes == "shut":
        c.arc(*T(18, -528), 10 * s, 5 * s, 0, 180, 4 * s)
        for k in range(3): c.ell(*T(34 + k * 3, -515 + k * 12), 4 * s, 6 * s, (150, 200, 240), 2)   # a tear
    elif eyes == "wide":
        c.ell(*T(18, -530), 11 * s, 10 * s, WHITE, 3); c.ell(*T(22, -530), 3 * s, 3 * s, INK, 0)
        for k in range(3): c.line([T(-30 + k * 6, -600 - k * 4), T(-40 + k * 6, -625 - k * 4)], 3 * s)   # sweat
    if helmet:
        c.ell(*T(0, -515), 92 * s, 92 * s, None, 5)
        c.arc(*T(0, -515), 76 * s, 76 * s, 200, 250, 6 * s, WHITE)
        poly([(-70, -440), (70, -440), (78, -420), (-78, -420)], SILVER, 4)


def figure(c, x, y, s, body, head, face=1, arms="down", hat=None):
    """A simple pulp extra: body colour, head colour; hat 'cap' (admiral), 'helmet' (trooper), 'mask' (assassin)."""
    def T(px, py): return (x + px * s * face, y + py * s)
    def poly(pts, col, w=5): c.poly([T(a, b) for a, b in pts], col, w)
    poly([(-40, -240), (0, -240), (-5, 0), (-45, 0)], body); poly([(0, -240), (40, -240), (45, 0), (5, 0)], body)
    poly([(-70, -420), (70, -420), (55, -230), (-55, -230)], body)
    for sx in (-1, 1):
        if arms == "rifle" and sx > 0: continue
        ha = (sx * 80, -250) if arms == "down" else (sx * 150, -430)
        c.line([T(sx * 72, -410), T(*ha)], 30 * s); c.line([T(sx * 72, -410), T(*ha)], 22 * s, body)
        c.ell(*T(*ha), 17 * s, 17 * s, head, 4)
    if arms == "rifle":
        c.line([T(-40, -340), T(200, -380)], 14 * s); c.line([T(-40, -340), T(200, -380)], 8 * s, BROWN)
        c.line([T(60, -330), T(120, -380)], 28 * s); c.line([T(60, -330), T(120, -380)], 20 * s, body)
    poly([(-38, -540), (38, -540), (42, -470), (28, -440), (-28, -440), (-42, -470)], head)
    c.ell(*T(14, -500), 5 * s, 5 * s, INK, 0)
    if hat == "cap":
        poly([(-48, -545), (48, -545), (60, -570), (-40, -590)], NAVY); poly([(10, -545), (70, -540), (66, -530), (10, -535)], INK, 2)
        c.ell(*T(0, -575), 10 * s, 8 * s, YEL, 2)
        poly([(-5, -470), (40, -470), (36, -458), (-5, -462)], WHITE, 2)   # a white moustache
    elif hat == "helmet":
        poly([(-56, -520), (56, -520), (40, -575), (-40, -575)], DGREY); poly([(-70, -520), (70, -520), (70, -508), (-70, -508)], DGREY, 4)
    elif hat == "mask":
        poly([(-40, -545), (40, -545), (44, -470), (-44, -470)], WHITE)
        c.rect(*T(0, -515), *T(30, -505), INK, 0)


def statue173(c, x, y, s=1.0):
    """The concrete figure: a crude rebar-and-concrete sculpture, daubed red and green."""
    def T(px, py): return (x + px * s, y + py * s)
    def poly(pts, col, w=6): c.poly([T(a, b) for a, b in pts], col, w)
    poly([(-55, 0), (-40, -260), (40, -260), (60, 0)], CONC)
    poly([(-90, -260), (90, -260), (70, -470), (-70, -470)], CONC)
    for sx in (-1, 1): poly([(sx * 85, -440), (sx * 120, -420), (sx * 110, -230), (sx * 80, -240)], CONC)
    poly([(-55, -470), (55, -470), (62, -560), (40, -610), (-40, -610), (-62, -560)], (190, 180, 160))
    for (cx, cy, col) in ((-20, -560, RED), (25, -545, GRN), (0, -350, RED), (-50, -300, GRN), (60, -380, RED), (-15, -150, GRN)):
        c.ell(*T(cx, cy), 22 * s, 14 * s, col, 0)
    c.ell(*T(-18, -572), 10 * s, 8 * s, INK, 0); c.ell(*T(20, -572), 10 * s, 8 * s, INK, 0)
    c.line([T(-25, -530), T(25, -528)], 5 * s)
    for k in range(4): c.line([T(-80 + k * 50, -470 + k * 30), T(-60 + k * 50, -430 + k * 30)], 3 * s, DGREY)   # cracks


def oldman106(c, x, y, s=1.0, wall=False):
    def T(px, py): return (x + px * s, y + py * s)
    def poly(pts, col, w=6): c.poly([T(a, b) for a, b in pts], col, w)
    c.ell(*T(0, 0), 190 * s, 40 * s, TAR, 4)
    poly([(-45, 0), (-30, -240), (30, -240), (50, 0)], DBROWN)
    poly([(-75, -240), (75, -240), (60, -440), (-90, -420)], (60, 44, 32))
    for sx in (-1, 1): c.line([T(sx * 70, -420), T(sx * 150, -330), T(sx * 190, -260)], 26 * s); c.line([T(sx * 70, -420), T(sx * 150, -330), T(sx * 190, -260)], 18 * s, (80, 56, 40))
    for sx in (-1, 1):
        for k in range(3): c.line([T(sx * 190, -260), T(sx * (200 + k * 14), -220 + k * 6)], 5 * s)   # fingers
    poly([(-50, -440), (40, -440), (52, -520), (30, -580), (-36, -580), (-56, -510)], (96, 72, 52))
    c.ell(*T(-14, -530), 10 * s, 7 * s, (230, 220, 180), 3); c.ell(*T(20, -530), 10 * s, 7 * s, (230, 220, 180), 3)
    poly([(-30, -480), (30, -480), (24, -462), (-24, -462)], WHITE, 3)   # the grin
    for k in range(5): c.line([T(-24 + k * 12, -480), T(-24 + k * 12, -462)], 2 * s)
    for k in range(6): c.ell(*T(-60 + k * 25, -80 - (k % 3) * 40), 8 * s, 18 * s, TAR, 0)   # drips
    if wall:
        poly([(-160, -650), (-120, -650), (-120, 0), (-160, 0)], TAR, 0)


def giant096(c, x, y, s=1.0, face_hidden=True):
    def T(px, py): return (x + px * s, y + py * s)
    def poly(pts, col, w=5): c.poly([T(a, b) for a, b in pts], col, w)
    pale = (236, 230, 216)
    poly([(-110, 0), (-90, -120), (90, -120), (110, 0)], pale)   # folded legs
    poly([(-70, -120), (70, -120), (55, -400), (-55, -400)], pale)
    for k in range(5): c.arc(*T(0, -330 + k * 30), 45 * s, 10 * s, 20, 160, 3 * s, (170, 160, 150))   # ribs
    poly([(-40, -400), (40, -400), (46, -560), (-46, -560)], pale)
    for sx in (-1, 1):
        c.line([T(sx * 60, -390), T(sx * 120, -300), T(sx * 40, -500)], 26 * s); c.line([T(sx * 60, -390), T(sx * 120, -300), T(sx * 40, -500)], 20 * s, pale)
    if face_hidden:
        poly([(-58, -470), (58, -470), (62, -560), (-62, -560)], pale)   # the hands over the face
        for k in range(4): c.line([T(-50 + k * 33, -560), T(-44 + k * 33, -480)], 3 * s)
    else:
        c.ell(*T(0, -510), 34 * s, 60 * s, INK, 4)


def doctor049(c, x, y, s=1.0):
    def T(px, py): return (x + px * s, y + py * s)
    def poly(pts, col, w=5): c.poly([T(a, b) for a, b in pts], col, w)
    poly([(-110, 0), (-70, -430), (70, -430), (110, 0)], (36, 30, 34))
    poly([(-40, -430), (40, -430), (46, -530), (-46, -530)], (40, 34, 36))
    poly([(-46, -560), (46, -560), (40, -500), (-40, -500)], (40, 34, 36))   # hood
    poly([(10, -520), (150, -470), (20, -480)], (236, 226, 206))   # the beak
    c.ell(*T(10, -530), 14 * s, 14 * s, (190, 220, 200), 4); c.ell(*T(10, -530), 6 * s, 6 * s, INK, 0)
    c.line([T(60, -380), T(150, -300)], 24 * s); c.line([T(60, -380), T(150, -300)], 16 * s, (36, 30, 34))
    c.ell(*T(158, -292), 16 * s, 16 * s, (236, 226, 206), 4)


def trooper(c, x, y, s=1.0, face=1, down=False):
    if down:
        c.poly([(x - 220 * s, y - 20 * s), (x + 200 * s, y - 40 * s), (x + 210 * s, y), (x - 220 * s, y)], BLUE, 5)
        c.ell(x - 250 * s, y - 30 * s, 40 * s, 30 * s, DGREY, 5)
        return
    figure(c, x, y, s, BLUE, SKIN, face, "rifle", "helmet")


def helicopter(c, x, y, s=1.0, col=DGREY, smoke=False):
    def T(px, py): return (x + px * s, y + py * s)
    c.poly([T(-150, -40), T(100, -60), T(140, 0), T(100, 40), T(-120, 40)], col, 5)
    c.poly([T(-150, -20), T(-330, -10), T(-330, 10), T(-150, 20)], col, 5)
    c.poly([T(40, -40), T(120, -40), T(135, 0), T(50, 0)], (170, 200, 220), 4)
    c.line([T(-300, -150), T(300, -110)], 6 * s); c.line([T(0, -60), T(0, -130)], 6 * s)
    if smoke:
        for k in range(5): c.ell(*T(-120 - k * 40, -80 - k * 50), (30 + k * 12) * s, (26 + k * 10) * s, (90, 90, 90), 3)


def beast682(c, x, y, s=1.0):
    def T(px, py): return (x + px * s, y + py * s)
    c.poly([T(-300, 0), T(-200, -260), T(100, -330), T(320, -200), T(380, -60), T(260, 0)], DGRN, 6)
    for k in range(7): c.poly([T(-200 + k * 70, -260 - (k % 2) * 30), T(-170 + k * 70, -340), T(-140 + k * 70, -270)], GRN, 4)
    c.poly([T(250, -220), T(470, -260), T(500, -200), T(470, -150), T(300, -120)], DGRN, 6)   # the head
    c.poly([T(330, -160), T(490, -190), T(470, -150)], DRED, 3)   # the mouth
    for k in range(5): c.poly([T(350 + k * 26, -170), T(360 + k * 26, -150), T(370 + k * 26, -172)], WHITE, 2)
    c.ell(*T(420, -230), 12 * s, 9 * s, YEL, 3)
    for sx in (-1, 1): c.line([T(sx * 120, -60), T(sx * 160, 0)], 40 * s); c.line([T(sx * 120, -60), T(sx * 160, 0)], 30 * s, DGRN)


# ------------------------------------------------------------------ props

def rocket(c, x, y, s=1.0, ang=-20, flame=True):
    a = math.radians(ang); ca, sa = math.cos(a), math.sin(a)
    def T(px, py): return (x + (px * ca - py * sa) * s, y + (px * sa + py * ca) * s)
    if flame: c.poly([T(-200, -20), T(-330, 0), T(-200, 20)], ORANGE, 4); c.poly([T(-200, -10), T(-270, 0), T(-200, 10)], YEL, 0)
    c.poly([T(-200, -45), T(150, -45), T(260, 0), T(150, 45), T(-200, 45)], SILVER, 5)
    c.poly([T(-200, -45), T(-150, -45), T(-210, -120), T(-250, -110)], RED, 5)
    c.poly([T(-200, 45), T(-150, 45), T(-210, 120), T(-250, 110)], RED, 5)
    c.poly([T(150, -45), T(260, 0), T(150, 45)], RED, 5)
    for k in range(3): c.ell(*T(-60 + k * 70, 0), 18 * s, 18 * s, (160, 210, 240), 4)
    c.line([T(-200, 0), T(150, 0)], 2 * s, DGREY)


def lever_room(c, armed):
    concrete_room(c)
    H = c.uh
    c.rect(260, 160, 740, 560, DGREY, 6)
    for i, x in enumerate((380, 620)):
        c.rect(x - 40, 300, x + 40, 520, GREY, 5)
        if armed: c.line([(x, 420), (x + 10, 520)], 22); c.line([(x, 420), (x + 10, 520)], 14, RED); c.ell(x + 10, 525, 30, 30, RED, 5)
        else: c.line([(x, 420), (x + 10, 260)], 22); c.line([(x, 420), (x + 10, 260)], 14, RED); c.ell(x + 10, 255, 30, 30, RED, 5)
    c.ell(500, 230, 62, 62, WHITE, 6)
    c.line([(500, 230), (530 if armed else 460, 190)], 6)
    c.rect(430, 160, 570, 186, RED if armed else GRN, 4)
    c.dots(0, H * 0.7, 1000, H, INK, 18, 3, "down")


def control_room(c, lit):
    H = c.uh
    c.rect(0, 0, 1000, H, (70, 74, 80) if lit else (20, 22, 30), 0)
    for r in range(3):
        c.rect(60, 140 + r * 150, 940, 270 + r * 150, GREY if lit else (40, 42, 50), 5)
        for k in range(14):
            col = (YEL if (k + r) % 3 else RED) if lit else (50, 50, 56)
            c.ell(110 + k * 60, 205 + r * 150, 14, 14, col, 3)
            if lit and (k + r) % 3 == 0: c.ell(110 + k * 60, 205 + r * 150, 26, 26, None, 2, YEL)
    if not lit: c.dots(0, 0, 1000, H, (6, 8, 14), 12, 5)


def stair(c):
    H = c.uh
    c.rect(0, 0, 1000, H, CONC, 0)
    c.rect(330, 0, 670, 220, (180, 220, 250), 5)   # daylight at the top
    c.dots(330, 0, 670, 220, WHITE, 14, 4, "down")
    for k in range(9):
        y = 220 + k * 60; w = 170 + k * 45
        c.poly([(500 - w, y), (500 + w, y), (500 + w + 22, y + 60), (500 - w - 22, y + 60)], (150 - k * 6, 142 - k * 6, 124 - k * 6), 4)
    c.dots(0, 0, 330, H, (130, 120, 104), 18, 4, "up"); c.dots(670, 0, 1000, H, (130, 120, 104), 18, 4, "up")


# ------------------------------------------------------------------ the scenes

def scene(name, draw, w=640, h=480):
    c = P(w, h)
    draw(c)
    c.rect(0, 0, 1000, c.uh, None, 0)
    c.save(name)


def s_saturn(c):
    space(c, seed=11); saturn(c, 720, 260, 120); rocket(c, 330, 440, 1.0, -18)
    for k in range(6): c.line([(80 - k * 10, 520 + k * 22), (240 - k * 10, 470 + k * 22)], 3, WHITE)   # speed lines


def s_wheel(c):
    c.rect(0, 0, 1000, 750, (90, 96, 104), 0)
    c.ell(500, 230, 330, 180, NAVY, 7); space_window = P  # the bridge window
    for k in range(30): c.ell(260 + (k * 97) % 480, 120 + (k * 53) % 220, 3, 3, WHITE, 0)
    c.ell(700, 210, 60, 60, ORANGE, 4); c.ell(700, 210, 125, 26, None, 6, YEL)
    c.ell(560, 560, 110, 110, None, 16, BROWN); c.line([(450, 560), (670, 560)], 10, BROWN); c.line([(560, 450), (560, 670)], 10, BROWN)
    ronnie(c, 420, 760, 0.95, "wheel")
    c.dots(0, 560, 1000, 750, INK, 18, 3, "down")


def s_viewscreen(c):
    c.rect(0, 0, 1000, 750, (90, 96, 104), 0)
    c.rect(120, 60, 880, 520, (180, 220, 200), 10)
    c.dots(120, 60, 880, 520, (140, 190, 170), 12, 3)
    figure(c, 500, 760, 1.05, NAVY, SKIN, -1, "down", "cap")
    for k in range(10): c.line([(130, 80 + k * 44), (870, 80 + k * 44)], 2, (150, 200, 180))   # scan lines
    c.rect(0, 520, 1000, 750, DGREY, 5)
    for k in range(8): c.ell(90 + k * 115, 640, 18, 18, (RED, YEL, GRN)[k % 3], 3)


def s_duel(c):
    space(c, seed=21, stars=60)
    c.poly([(0, 560), (1000, 470), (1000, 750), (0, 750)], (120, 150, 110), 6)   # the flagship's hull
    for k in range(6): c.ell(100 + k * 170, 640 - k * 15, 22, 22, DGRN, 4)
    ronnie(c, 330, 610, 0.85, "duel")
    figure(c, 660, 580, 0.9, GRN, LIME, -1, "up")
    c.poly([(470, 300), (520, 250), (540, 310), (600, 290), (560, 340), (590, 390), (530, 370), (500, 420), (490, 360), (430, 360), (480, 330)], YEL, 5)   # POW star


def s_medal(c):
    c.rect(0, 0, 1000, 750, (110, 120, 150), 0)
    c.dots(0, 0, 1000, 750, (90, 100, 130), 18, 4)
    for x in (120, 880): c.rect(x - 60, 0, x + 60, 750, (140, 150, 180), 4)
    ronnie(c, 600, 780, 1.0, "salute", -1, helmet=False)
    figure(c, 330, 780, 1.0, NAVY, SKIN, 1, "point", "cap")
    c.ell(560, 400, 26, 26, YEL, 5); c.poly([(545, 360), (575, 360), (570, 380), (550, 380)], RED, 3)


def s_assassin(c):
    corridor(c, wall=(110, 112, 120), floor=(60, 62, 70))
    figure(c, 560, 720, 0.95, (24, 22, 28), (24, 22, 28), -1, "down", "mask")
    c.dots(0, 0, 1000, 750, (20, 20, 30), 14, 4, "up")


def s_hatch(c):
    corridor(c)
    c.rect(700, 150, 960, 620, DGREY, 6); c.rect(720, 170, 940, 600, NAVY, 4)   # the open hatch
    ronnie(c, 330, 760, 0.95, "stand", 1)
    c.line([(560, 120), (600, 80)], 5); c.line([(580, 150), (630, 130)], 5)   # a "?" of surprise lines


def s_shot(c):
    c.rect(0, 0, 1000, 750, (240, 170, 60), 0)
    c.dots(0, 0, 1000, 750, ORANGE, 16, 6)
    for k in range(12):
        a = k * math.tau / 12
        c.line([(500, 380), (500 + math.cos(a) * 700, 380 + math.sin(a) * 700)], 6, YEL)
    ronnie(c, 500, 770, 1.05, "shield", -1)
    c.poly([(470, 380), (520, 340), (540, 400), (480, 420)], WHITE, 4)   # the shot spanging off the chest-plate
    figure(c, 860, 780, 0.8, GREY, SKIN, -1, "down")


def s_unmask(c):
    corridor(c, wall=(200, 120, 80), floor=(120, 70, 50), light=WHITE)
    figure(c, 650, 770, 1.0, (24, 22, 28), (240, 190, 150), -1, "up")
    c.line([(620, 270), (680, 300)], 5, DRED)   # a scar
    c.poly([(380, 300), (460, 280), (470, 330), (390, 350)], WHITE, 4)   # the dropped mask
    ronnie(c, 260, 780, 0.9, "gun", 1)


def s_crash(c):
    jungle(c, seed=5)
    rocket(c, 520, 420, 1.15, 25, False)
    for k in range(7): c.ell(300 + k * 30, 380 - k * 40, 30 + k * 10, 26 + k * 8, (200, 200, 200), 3)   # smoke
    c.poly([(380, 520), (460, 460), (520, 540), (620, 470), (640, 560), (360, 580)], ORANGE, 4)


def s_ferns(c):
    jungle(c, seed=7)
    ronnie(c, 420, 760, 1.0, "point", 1)
    c.ell(840, 400, 60, 28, LIME, 4); c.ell(860, 390, 8, 8, RED, 0)   # something in the ferns


def s_lizards(c):
    jungle(c, seed=9)
    c.ell(500, 430, 180, 130, DYEL, 7); c.rect(320, 430, 680, 600, BROWN, 6)
    for k in range(5): c.ell(380 + k * 60, 480, 18, 18, (YEL, RED, GRN)[k % 3], 3)
    ronnie(c, 230, 770, 0.8, "up", 1)
    for x in (760, 880): figure(c, x, 770, 0.75, GRN, LIME, -1, "up")


def s_liftoff(c):
    jungle(c, seed=13)
    rocket(c, 520, 320, 1.0, -70)
    for k in range(8): c.ell(400 + k * 30, 650 - k * 20, 50, 34, (220, 220, 210), 3)


def s_statue(c):
    corridor(c); statue173(c, 520, 700, 0.95)


def s_statue_close(c):
    corridor(c, vx=500, vy=360); statue173(c, 560, 900, 1.4); ronnie(c, 160, 790, 0.9, "blink", 1, eyes="shut")


def s_ronnie_watch(c):
    c.rect(0, 0, 1000, 750, YEL, 0); c.dots(0, 0, 1000, 750, ORANGE, 14, 5)
    ronnie(c, 500, 1150, 1.9, "stand", 1, eyes="wide")


def s_plinth(c):
    concrete_room(c, wall=(130, 140, 160))
    c.rect(400, 420, 600, 600, (180, 170, 150), 5)
    for k in range(6): c.ell(380 + k * 50, 620, 18, 6, (150, 140, 120), 0)
    c.dots(0, 0, 1000, 750, (40, 40, 60), 16, 3, "up")


def s_slime(c):
    corridor(c, wall=(90, 84, 70), floor=(50, 44, 36))
    for k in range(9): c.line([(60 + k * 100, 40 + (k % 3) * 40), (70 + k * 100, 320 + (k % 4) * 60)], 14, TAR)
    c.ell(500, 680, 120, 30, TAR, 4)
    c.arc(500, 670, 50, 16, 10, 170, 5, WHITE)


def s_oldman(c):
    corridor(c, wall=(90, 84, 70), floor=(50, 44, 36)); oldman106(c, 560, 700, 0.95, True)


def s_run(c):
    corridor(c); ronnie(c, 430, 760, 1.0, "run", -1, eyes="wide")
    for k in range(6): c.line([(620 + k * 20, 330 + k * 50), (760 + k * 20, 330 + k * 50)], 5)


def s_cylinder(c):
    concrete_room(c, wall=(120, 120, 130))
    c.rect(330, 80, 670, 640, (170, 220, 230), 6); c.dots(330, 80, 670, 640, (140, 200, 210), 14, 3)
    c.rect(330, 470, 670, 640, TAR, 5)
    oldman106(c, 500, 600, 0.6)
    c.rect(330, 470, 670, 640, TAR, 5)
    c.line([(330, 80), (330, 640)], 8); c.line([(670, 80), (670, 640)], 8)


def s_giant(c):
    concrete_room(c, wall=(200, 200, 196)); giant096(c, 520, 690, 0.95)


def s_shield(c):
    c.rect(0, 0, 1000, 750, (190, 200, 210), 0); ronnie(c, 500, 800, 1.1, "shield", 1)


def s_monitor(c):
    c.rect(0, 0, 1000, 750, (40, 44, 50), 0)
    c.rect(220, 120, 780, 560, DGREY, 8); c.rect(260, 150, 740, 520, (150, 190, 170), 4)
    giant096(c, 500, 520, 0.6, face_hidden=False)
    for k in range(9): c.line([(262, 160 + k * 40), (738, 160 + k * 40)], 2, (120, 170, 150))


def s_cell(c):
    concrete_room(c, wall=(200, 200, 196))
    for k in range(9): c.line([(100 + k * 90, 120), (150 + k * 90, 420)], 4, DGREY)   # scored walls
    c.dots(0, 0, 1000, 750, (90, 90, 90), 16, 3, "up")


def s_doctor(c):
    concrete_room(c, wall=(110, 90, 110)); trooper(c, 560, 640, 0.9, down=True); doctor049(c, 380, 700, 0.95)


def s_risen(c):
    concrete_room(c, wall=(110, 90, 110)); figure(c, 520, 730, 0.95, BLUE, (170, 190, 160), 1, "point", "helmet")
    doctor049(c, 220, 730, 0.8)


def s_mask(c):
    concrete_room(c, wall=(150, 140, 130))
    c.rect(200, 450, 800, 500, BROWN, 5); c.line([(240, 500), (240, 720)], 12); c.line([(760, 500), (760, 720)], 12)
    c.poly([(420, 440), (600, 400), (440, 410)], (236, 226, 206), 4); c.ell(430, 420, 34, 26, (40, 34, 36), 4)


def s_troopers(c):
    corridor(c, wall=(110, 110, 100)); [trooper(c, x, 740, 0.75, -1 if x > 500 else 1) for x in (260, 470, 700)]


def s_ronnie_hands(c):
    corridor(c, wall=(110, 110, 100)); ronnie(c, 500, 780, 1.05, "up", 1, eyes="wide")


def s_empty_post(c):
    concrete_room(c, wall=(110, 110, 100))
    c.rect(150, 260, 450, 600, DGREY, 5); c.rect(550, 260, 850, 600, DGREY, 5)
    for x in (280, 700): c.poly([(x - 56, 660), (x + 56, 660), (x + 40, 610), (x - 40, 610)], DGREY, 5)


def s_levers_safe(c): lever_room(c, False)
def s_levers_armed(c): lever_room(c, True)
def s_control_lit(c): control_room(c, True)
def s_control_dark(c): control_room(c, False)


def s_stair(c):
    stair(c); ronnie(c, 500, 760, 0.8, "point", -1)


def s_torn(c):
    stair(c)
    rnd = random.Random(4)
    pts = [(1000, 0)] + [(560 + rnd.uniform(-60, 60), y) for y in range(0, 760, 40)] + [(1000, 750)]
    c.poly(pts, PAPER, 4)


def s_sky(c):
    c.rect(0, 0, 1000, 750, (150, 200, 240), 0); c.dots(0, 0, 1000, 750, WHITE, 16, 6, "down")
    for (x, y) in ((200, 200), (600, 140), (820, 300)): c.ell(x, y, 110, 40, WHITE, 4)


def s_gate_a(c, contained):
    c.rect(0, 0, 1000, 750, (40, 50, 80), 0); c.dots(0, 0, 1000, 750, NAVY, 16, 5, "up")
    c.rect(0, 560, 1000, 750, (90, 90, 90), 5)
    helicopter(c, 700, 180, 0.7)
    c.poly([(700, 220), (560, 600), (840, 600)], (250, 240, 170), 0)
    if not contained:
        oldman106(c, 450, 640, 0.7)
        for k in range(5): c.line([(950, 420 + k * 10), (560, 360 + k * 18)], 3, YEL)   # turret fire
    for x in (150, 260, 850): figure(c, x, 650, 0.42, INK, (60, 60, 60), 1, "rifle", "helmet")


def s_gate_b(c, armed):
    c.rect(0, 0, 1000, 750, (200, 100, 60) if armed else (90, 110, 140), 0); c.dots(0, 0, 1000, 750, DRED if armed else DBLUE, 16, 5, "down")
    c.rect(0, 580, 1000, 750, (90, 90, 90), 5)
    beast682(c, 420, 580, 0.9)
    helicopter(c, 730, 190, 0.6, smoke=True)
    if armed:
        c.poly([(60, 60), (300, 60), (300, 130), (60, 130)], RED, 5)
    for x in (120, 880, 940): figure(c, x, 680, 0.4, BLUE, SKIN, -1, "rifle", "helmet")


# ------------------------------------------------------------------ covers

def cover(name, art, title_col=RED):
    c = P(600, 820)
    H = c.uh
    sub = P(640, 480)   # the cover painting: drawn in its own canvas, pasted under the masthead
    art(sub)
    im = sub.img.resize((c.W, int(c.W * 0.75)), Image.LANCZOS)
    big = im.resize((int(im.width * 1.6), int(im.height * 1.6)), Image.LANCZOS)
    off = (big.width - c.W) // 2
    c.img.paste(big.crop((off, 0, off + c.W, c.H - int(260 * c.k))), (0, int(260 * c.k)))
    c.rect(0, 0, 1000, 260, title_col, 0)
    c.dots(0, 0, 1000, 260, DRED if title_col == RED else DBLUE, 16, 4, "down")
    c.rect(30, 30, 230, 230, YEL, 6)   # the issue box (lettered at runtime)
    c.rect(0, H - 170, 1000, H, YEL, 6)   # the title banner (lettered at runtime)
    c.save(name)


def back_page(name):
    c = P(600, 820, PAPER)
    H = c.uh
    c.rect(40, 40, 960, 230, RED, 6)
    for r in range(3):
        for k in range(3):
            x, y = 70 + k * 300, 290 + r * 330
            pts = []
            for j in range(16):
                a = j * math.tau / 16; rr = 135 if j % 2 == 0 else 112
                pts.append((x + 130 + math.cos(a) * rr, y + 140 + math.sin(a) * rr * 1.05))
            c.poly(pts, YEL if (r + k) % 2 == 0 else (250, 230, 150), 4)
    c.rect(40, H - 150, 960, H - 40, WHITE, 5)
    c.save(name)


SCENES = {
    "saturn": s_saturn, "wheel": s_wheel, "viewscreen": s_viewscreen, "duel": s_duel, "medal": s_medal,
    "assassin": s_assassin, "hatch": s_hatch, "shot": s_shot, "unmask": s_unmask,
    "crash": s_crash, "ferns": s_ferns, "lizards": s_lizards, "liftoff": s_liftoff,
    "statue": s_statue, "statue_close": s_statue_close, "ronnie_watch": s_ronnie_watch, "plinth": s_plinth,
    "slime": s_slime, "oldman": s_oldman, "run": s_run, "cylinder": s_cylinder,
    "giant": s_giant, "shield": s_shield, "monitor": s_monitor, "cell": s_cell,
    "doctor": s_doctor, "risen": s_risen, "mask": s_mask,
    "troopers": s_troopers, "ronnie_hands": s_ronnie_hands, "empty_post": s_empty_post,
    "levers_safe": s_levers_safe, "levers_armed": s_levers_armed, "control_lit": s_control_lit, "control_dark": s_control_dark,
    "stair": s_stair, "torn": s_torn, "sky": s_sky,
    "gate_a_open": lambda c: s_gate_a(c, True), "gate_a_106": lambda c: s_gate_a(c, False),
    "gate_b_safe": lambda c: s_gate_b(c, False), "gate_b_armed": lambda c: s_gate_b(c, True),
}
COVERS = {
    "cover1": (s_duel, RED), "cover2": (s_shot, (40, 60, 120)), "cover3": (s_lizards, (40, 110, 50)),
    "cover4": (s_statue_close, RED), "cover5": (s_oldman, (90, 60, 30)), "cover6": (s_giant, (40, 60, 120)),
    "cover7": (s_doctor, (90, 40, 110)), "cover8": (s_troopers, (60, 60, 60)), "cover9": (s_levers_armed, RED),
    "cover10": (s_control_dark, (30, 30, 60)), "cover11": (s_stair, (40, 110, 50)), "cover12": (s_sky, (40, 60, 120)),
}

# ------------------------------------------------------------------ second pass (user 2026-12-18: "model the comic panels more")
# Redefines the figures and backgrounds with more detail (shading, floor shadows, gloves, tanks, rivets, pipes, nebulae) and
# adds hand-lettered sound effects. Later definitions replace the first pass's.
from PIL import ImageFont

IMPACT = "C:/Windows/Fonts/impact.ttf"


def sfx(c, text, x, y, size=90, rot=-8, fill=YEL, edge=RED):
    """A sound effect lettered into the art: fat letters, a coloured edge, a black outline, tilted."""
    f = ImageFont.truetype(IMPACT, int(size * c.k))
    pad = int(size * c.k * 0.6)
    tmp = ImageDraw.Draw(Image.new("RGBA", (1, 1)))
    x0, y0, x1, y1 = tmp.textbbox((0, 0), text, font=f, stroke_width=int(10 * SS))
    lay = Image.new("RGBA", (x1 - x0 + 2 * pad, y1 - y0 + 2 * pad), (0, 0, 0, 0))
    d = ImageDraw.Draw(lay)
    d.text((pad - x0 + int(5 * SS), pad - y0 + int(6 * SS)), text, font=f, fill=INK, stroke_width=int(10 * SS), stroke_fill=INK)   # drop shadow
    d.text((pad - x0, pad - y0), text, font=f, fill=fill, stroke_width=int(9 * SS), stroke_fill=INK)
    d.text((pad - x0, pad - y0), text, font=f, fill=fill, stroke_width=int(5 * SS), stroke_fill=edge)
    d.text((pad - x0, pad - y0), text, font=f, fill=fill)
    lay = lay.rotate(rot, expand=True, resample=Image.BICUBIC)
    c.img.paste(lay, (int(x * c.k - lay.width / 2), int(y * c.k - lay.height / 2)), lay)


def shadow(c, x, y, w):
    c.ell(x, y + 4, w, w * 0.18, (40, 36, 40), 0)


def burst(c, x, y, r, col=YEL, n=14):
    pts = []
    for j in range(n * 2):
        a = j * math.pi / n; rr = r if j % 2 == 0 else r * 0.62
        pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr))
    c.poly(pts, col, 5)


def rivets(c, x0, y0, x1, y1, step=60, r=4, col=DGREY):
    for x in range(int(x0), int(x1), step): c.ell(x, y0, r, r, col, 2); c.ell(x, y1, r, r, col, 2)


_space0 = space
def space(c, top=NAVY, bottom=DBLUE, stars=90, seed=1):
    _space0(c, top, bottom, stars, seed)
    rnd = random.Random(seed + 100)
    for _ in range(3):   # nebulae: soft dotted clouds
        x, y, r = rnd.uniform(100, 900), rnd.uniform(60, c.uh * 0.5), rnd.uniform(90, 160)
        col = rnd.choice([(90, 50, 120), (50, 80, 130), (110, 40, 70)])
        c.dots(x - r, y - r * 0.5, x + r, y + r * 0.5, col, 12, 4)
    x, y = rnd.uniform(80, 920), rnd.uniform(60, 200)
    c.ell(x, y, 22, 22, (160, 120, 200), 3); c.arc(x, y, 22, 22, 300, 60, 6, (210, 180, 240))


_corr0 = corridor
def corridor(c, wall=GREY, floor=DGREY, light=YEL, vx=500, vy=330):
    _corr0(c, wall, floor, light, vx, vy)
    H = c.uh
    # pipes along the left top corner, a door with hazard stripes on the right wall, panel rivets, lamp halos
    for k, col in enumerate((BROWN, (150, 60, 50))):
        c.line([(0, 40 + k * 28), (vx - 120, vy - 80 + k * 6)], 14, INK); c.line([(0, 40 + k * 28), (vx - 120, vy - 80 + k * 6)], 9, col)
    dx0, dx1 = 820, 930
    c.poly([(dx0, 0.32 * H), (dx1, 0.22 * H), (dx1, 0.95 * H), (dx0, 0.82 * H)], (90, 96, 100), 5)
    for k in range(5):
        y = 0.34 * H + k * 0.1 * H
        c.poly([(dx0, y), (dx0 + 30, y - 8), (dx0 + 30, y + 22), (dx0, y + 30)], YEL, 2)
    c.ell(dx0 + 80, 0.55 * H, 10, 10, RED, 3)
    for t in (0.25, 0.5, 0.75):
        x0 = t * (vx - 120); y0 = t * (vy - 90)
        c.ell(500, y0 + 2, 80 * (1 - t) + 30, 12, None, 3, (255, 240, 170))
    rivets(c, 20, H * 0.12, 300, H * 0.88, 70, 3)


_room0 = concrete_room
def concrete_room(c, wall=CONC, floor=(120, 112, 100)):
    _room0(c, wall, floor)
    H = c.uh
    c.line([(0, 70), (1000, 70)], 18, INK); c.line([(0, 70), (1000, 70)], 12, (150, 70, 50))   # a pipe along the wall
    for x in (150, 650): c.line([(x, 70), (x, 90)], 8)
    c.rect(780, 160, 920, 250, DGREY, 4)                                                           # a vent
    for k in range(5): c.line([(790, 172 + k * 16), (910, 172 + k * 16)], 3)
    for k in range(10):                                                                              # hazard stripe at the wall foot
        x = k * 100
        c.poly([(x, H * 0.68), (x + 50, H * 0.68), (x + 30, H * 0.71), (x - 20, H * 0.71)], YEL, 0)
    c.line([(0, H * 0.71), (1000, H * 0.71)], 3)
    rnd = random.Random(int(sum(wall)))
    for _ in range(4):                                                                               # water stains
        x = rnd.uniform(50, 950); c.line([(x, 90), (x + rnd.uniform(-10, 10), 90 + rnd.uniform(80, 200))], 6, (wall[0] - 30, wall[1] - 30, wall[2] - 30))


_jungle0 = jungle
def jungle(c, seed=3):
    _jungle0(c, seed)
    rnd = random.Random(seed + 50)
    for _ in range(6):   # hanging vines
        x = rnd.uniform(0, 1000); L = rnd.uniform(120, 300)
        c.line([(x, 0), (x + 20, L * 0.5), (x - 10, L)], 6, DGRN)
        for k in range(4): c.ell(x + (k % 2) * 14 - 6, L * (0.25 + k * 0.2), 14, 8, GRN, 2)
    for _ in range(7):   # glowing mushrooms in the undergrowth
        x = rnd.uniform(40, 960); y = c.uh - rnd.uniform(20, 90)
        c.line([(x, y), (x, y - 30)], 8, WHITE); c.ell(x, y - 34, 22, 12, (120, 230, 200), 3)


def ronnie(c, x, y, s=1.0, pose="stand", face=1, eyes="open", helmet=True):
    """Ronnie Ray-Gun on (x, y) (feet), about 560*s tall, face 1 = right. Second pass: tank, gloves, cuffs, collar, shading."""
    def T(px, py): return (x + px * s * face, y + py * s)
    def poly(pts, col, w=5): c.poly([T(a, b) for a, b in pts], col, w)
    shadow(c, x, y, 110 * s)
    # the air tank on his back
    poly([(-95, -440), (-55, -440), (-55, -290), (-95, -290)], SILVER); c.line([T(-75, -440), T(-60, -480), T(-20, -470)], 6 * s)
    if pose == "run":
        poly([(-30, -250), (10, -250), (70, -120), (110, -20), (70, 0), (30, -110)], RED)
        poly([(-10, -250), (30, -250), (-40, -120), (-110, -40), (-140, -70), (-80, -130)], DRED)
        poly([(60, -40), (135, -40), (145, 0), (60, 0)], DBROWN); poly([(-150, -80), (-100, -40), (-120, -20), (-170, -60)], DBROWN)
        poly([(60, -60), (130, -60), (135, -40), (60, -40)], YEL, 3)
    else:
        poly([(-45, -250), (-5, -250), (-10, -40), (-50, -40)], RED); poly([(5, -250), (45, -250), (50, -40), (10, -40)], DRED)
        poly([(-62, -60), (-2, -60), (0, 0), (-76, 0)], DBROWN); poly([(5, -60), (62, -60), (76, 0), (5, 0)], DBROWN)
        poly([(-64, -80), (-2, -80), (-2, -58), (-64, -58)], YEL, 3); poly([(4, -80), (64, -80), (64, -58), (4, -58)], YEL, 3)   # boot cuffs
        c.line([T(-30, -200), T(-26, -120)], 3 * s, DRED)   # a crease
    # the tunic, shaded on its far side; belt and buckle; the bolt
    poly([(-75, -430), (75, -430), (60, -250), (-60, -250)], RED)
    poly([(20, -430), (75, -430), (60, -250), (16, -250)], DRED, 0)
    c.dots(*T(25, -425), *T(70, -260), (110, 26, 22), 12, 2.5) if face > 0 else None
    poly([(-62, -275), (62, -275), (60, -248), (-60, -248)], YEL, 4)
    poly([(-14, -278), (14, -278), (14, -246), (-14, -246)], SILVER, 3)
    poly([(-10, -410), (25, -410), (5, -360), (30, -360), (-20, -295), (-5, -350), (-30, -350)], YEL, 3)
    for k in range(4): c.ell(*T(-60 + k * 40, -420), 4 * s, 4 * s, SILVER, 2)   # rivets on the chest-plate edge
    if pose not in ("gun", "duel"):
        poly([(55, -275), (85, -275), (80, -205), (60, -205)], BROWN, 4); c.ell(*T(70, -268), 6 * s, 6 * s, SILVER, 2)
    def arm(sx, kind):
        sh = (sx * 78, -420)
        table = {"down": ((sx * 92, -330), (sx * 88, -250)), "point": ((sx * 160, -430), (sx * 250, -440)), "gun": ((sx * 170, -400), (sx * 260, -410)),
                 "up": ((sx * 110, -520), (sx * 120, -610)), "fist": ((sx * 150, -470), (sx * 240, -520)), "wheel": ((sx * 140, -350), (sx * 200, -330)),
                 "salute": ((sx * 150, -470), (sx * 60, -560)), "shield": ((sx * 110, -480), (sx * 40, -540)), "back": ((sx * 40, -330), (sx * -40, -300))}
        el, ha = table.get(kind, table["down"])
        col = RED if sx > 0 else DRED
        c.line([T(*sh), T(*el), T(*ha)], 36 * s, INK); c.line([T(*sh), T(*el), T(*ha)], 27 * s, col)
        c.ell(*T(*sh), 24 * s, 22 * s, col, 4)   # the shoulder
        # the gauntlet: a yellow cuff, a glove
        mx, my = (el[0] * 0.25 + ha[0] * 0.75), (el[1] * 0.25 + ha[1] * 0.75)
        c.line([T(mx, my), T(*ha)], 34 * s, INK); c.line([T(mx, my), T(*ha)], 26 * s, YEL)
        c.ell(*T(*ha), 21 * s, 21 * s, (236, 226, 206), 4)
        return ha
    poses = {"stand": ("down", "down"), "point": ("point", "down"), "gun": ("gun", "down"), "duel": ("fist", "back"), "wheel": ("wheel", "wheel"),
             "salute": ("salute", "down"), "shield": ("shield", "down"), "run": ("fist", "back"), "up": ("up", "down"), "blink": ("shield", "down")}
    fr, bk = poses.get(pose, ("down", "down"))
    arm(-1, bk)
    hand = arm(1, fr)
    if pose in ("gun", "duel"):
        hx, hy = hand
        g = lambda a, b: (hx + a * s * face, hy + b * s)
        c.poly([g(-10, -12), g(40, -22), g(76, -18), g(80, 6), g(10, 8), g(2, 44), g(-20, 40)], SILVER, 4)
        for k in range(3): c.ell(*g(30 + k * 14, -16), 5 * s, 9 * s, RED, 2)   # cooling rings
        c.ell(*g(84, -6), 10 * s, 10 * s, YEL, 3)
        if pose == "gun":
            c.line([g(86, -8), g(300, -16)], 16 * s, ORANGE); c.line([g(86, -8), g(300, -16)], 6 * s, WHITE)
            burst(c, *g(300, -16), 30 * s, YEL, 8)
    poly([(-26, -462), (26, -462), (30, -440), (-30, -440)], SILVER, 3)   # collar ring
    poly([(-18, -470), (18, -470), (18, -440), (-18, -440)], SKIN, 3)
    poly([(-40, -560), (38, -560), (46, -500), (34, -462), (-30, -462), (-42, -500)], SKIN)
    poly([(16, -560), (38, -560), (46, -500), (34, -462), (14, -462)], DSKIN, 0)   # the shadow side of the face
    c.line([T(-40, -560), T(38, -560), T(46, -500), T(34, -462), T(-30, -462), T(-42, -500), T(-40, -560)], 5 * s)
    poly([(-44, -560), (40, -575), (50, -548), (30, -540), (-44, -540)], (230, 180, 60), 4)
    c.line([T(-30, -566), T(20, -572)], 3 * s, DYEL)
    c.line([T(-8, -480), T(20, -480)], 4 * s); c.line([T(-4, -470), T(16, -470)], 2 * s, DSKIN)   # mouth, chin cleft line
    c.line([T(6, -522), T(22, -505), T(8, -500)], 3 * s)
    if eyes == "open":
        c.ell(*T(18, -530), 7 * s, 6 * s, WHITE, 3); c.ell(*T(21, -530), 3 * s, 3 * s, INK, 0)
        c.line([T(6, -544), T(30, -546)], 5 * s)
    elif eyes == "shut":
        c.arc(*T(18, -528), 10 * s, 5 * s, 0, 180, 4 * s)
        for k in range(3): c.ell(*T(34 + k * 3, -515 + k * 12), 4 * s, 6 * s, (150, 200, 240), 2)
    elif eyes == "wide":
        c.ell(*T(18, -530), 11 * s, 10 * s, WHITE, 3); c.ell(*T(22, -530), 3 * s, 3 * s, INK, 0)
        for k in range(3): c.line([T(-30 + k * 6, -600 - k * 4), T(-40 + k * 6, -625 - k * 4)], 3 * s)
    if helmet:
        c.ell(*T(0, -515), 92 * s, 92 * s, None, 5)
        c.arc(*T(0, -515), 76 * s, 76 * s, 200, 250, 7 * s, WHITE); c.arc(*T(0, -515), 82 * s, 82 * s, 20, 50, 4 * s, WHITE)
        c.line([T(30, -600), T(48, -650)], 4 * s); c.ell(*T(48, -654), 8 * s, 8 * s, RED, 3)   # the antenna
        poly([(-70, -440), (70, -440), (78, -420), (-78, -420)], SILVER, 4)


def figure(c, x, y, s, body, head, face=1, arms="down", hat=None, kind=None):
    """A pulp extra, second pass: shaded, shadowed, hands, a few kinds ('suit': the President; 'lizard'; 'venusian')."""
    def T(px, py): return (x + px * s * face, y + py * s)
    def poly(pts, col, w=5): c.poly([T(a, b) for a, b in pts], col, w)
    dark = tuple(max(0, int(v * 0.68)) for v in body)
    shadow(c, x, y, 100 * s)
    if kind == "lizard":   # a tail behind
        c.line([T(-30, -200), T(-160, -120), T(-230, -30)], 34 * s); c.line([T(-30, -200), T(-160, -120), T(-230, -30)], 24 * s, body)
    poly([(-40, -240), (0, -240), (-5, 0), (-45, 0)], body); poly([(0, -240), (40, -240), (45, 0), (5, 0)], dark)
    poly([(-50, -20), (0, -20), (2, 0), (-58, 0)], INK, 3); poly([(4, -20), (52, -20), (58, 0), (4, 0)], INK, 3)   # shoes
    poly([(-70, -420), (70, -420), (55, -230), (-55, -230)], body)
    poly([(15, -420), (70, -420), (55, -230), (12, -230)], dark, 0)
    c.line([T(-70, -420), T(70, -420), T(55, -230), T(-55, -230), T(-70, -420)], 5 * s)
    if kind == "suit":
        poly([(-20, -420), (20, -420), (0, -340)], WHITE, 3); poly([(-6, -410), (6, -410), (8, -330), (0, -315), (-8, -330)], RED, 2)
        c.line([T(-20, -420), T(-35, -300)], 3 * s); c.line([T(20, -420), T(35, -300)], 3 * s)
    if hat == "helmet":   # a trooper's webbing
        c.line([T(-60, -410), T(50, -250)], 10 * s, BROWN); c.rect(*T(-50, -270), *T(50, -248), BROWN, 3) if face > 0 else None
    for sx in (-1, 1):
        if arms == "rifle":
            continue
        ha = (sx * 80, -250) if arms == "down" else (sx * 150, -430) if arms == "up" else ((sx * 200, -400) if sx > 0 else (-80, -250))
        col = body if sx < 0 else dark
        c.line([T(sx * 72, -410), T(*ha)], 30 * s); c.line([T(sx * 72, -410), T(*ha)], 22 * s, col)
        c.ell(*T(*ha), 17 * s, 17 * s, head, 4)
        if kind == "lizard":
            for k in (-1, 0, 1): c.line([T(*ha), T(ha[0] + k * 14, ha[1] - 24)], 4 * s)   # claws
    if arms == "rifle":   # held across the chest, both hands on it
        c.line([T(-90, -300), T(170, -420)], 18 * s); c.line([T(-90, -300), T(170, -420)], 10 * s, (70, 60, 50))
        c.line([T(-90, -300), T(-20, -332)], 14 * s, BROWN)
        for (hx, hy) in ((-40, -322), (80, -378)):
            c.line([T(0, -410), T(hx, hy)], 28 * s); c.line([T(0, -410), T(hx, hy)], 20 * s, body); c.ell(*T(hx, hy), 15 * s, 15 * s, head, 4)
    poly([(-38, -540), (38, -540), (42, -470), (28, -440), (-28, -440), (-42, -470)], head)
    if kind == "lizard":
        poly([(10, -530), (90, -505), (85, -470), (10, -460)], head)   # the snout
        c.ell(*T(14, -515), 9 * s, 7 * s, YEL, 3); c.line([T(10, -515), T(18, -515)], 3 * s)
        for k in range(4): c.ell(*T(-30 + k * 18, -500 + (k % 2) * 16), 6 * s, 5 * s, tuple(int(v * 0.75) for v in head), 0)   # scales
        c.line([T(30, -472), T(84, -480)], 3 * s)
        for k in range(4): poly([(-30 + k * 16, -540), (-22 + k * 16, -565), (-14 + k * 16, -540)], (200, 80, 60), 2)   # a crest
    else:
        c.ell(*T(14, -500), 5 * s, 5 * s, INK, 0)
        c.line([T(8, -470), T(26, -472)], 3 * s)
    if hat == "cap":
        poly([(-48, -545), (48, -545), (60, -570), (-40, -590)], NAVY); poly([(10, -545), (70, -540), (66, -530), (10, -535)], INK, 2)
        c.ell(*T(0, -575), 10 * s, 8 * s, YEL, 2)
        poly([(-5, -470), (40, -470), (36, -458), (-5, -462)], WHITE, 2)
        for k in range(3): c.rect(*T(-50 + k * 22, -400), *T(-36 + k * 22, -388), (RED, YEL, BLUE)[k], 2)   # ribbons
        c.line([T(70, -420), T(70, -380)], 6 * s, YEL)   # epaulette fringe
    elif hat == "helmet":
        poly([(-56, -520), (56, -520), (40, -575), (-40, -575)], DGREY); poly([(-70, -520), (70, -520), (70, -508), (-70, -508)], DGREY, 4)
        c.line([T(-40, -500), T(-30, -450)], 3 * s, BROWN)   # chin strap
    elif hat == "mask":
        poly([(-40, -545), (40, -545), (44, -470), (-44, -470)], WHITE)
        c.rect(*T(0, -515), *T(30, -505), INK, 0)
    elif hat == "grey":
        poly([(-42, -545), (40, -548), (44, -520), (-44, -515)], LGREY, 3)
    if kind == "venusian":
        for sx in (-1, 1): poly([(sx * 38, -520), (sx * 80, -560), (sx * 60, -500)], (60, 160, 120), 3)   # fins


def trooper(c, x, y, s=1.0, face=1, down=False):
    if down:   # a fallen trooper, flat on his back
        def T(px, py): return (x + px * s, y + py * s)
        shadow(c, x, y, 230 * s)
        c.poly([T(-180, -40), T(60, -46), T(60, 0), T(-180, 0)], BLUE, 5)                 # body
        c.poly([T(60, -40), T(230, -30), T(230, -4), T(60, -8)], DBLUE, 5)                 # legs
        c.poly([T(230, -34), T(262, -40), T(262, 0), T(230, -2)], INK, 3)                  # boots
        c.ell(*T(-215, -28), 38 * s, 30 * s, SKIN, 5); c.poly([T(-255, -40), T(-175, -40), T(-185, -70), T(-245, -70)], DGREY, 5)   # head, helmet
        c.line([T(-160, -30), T(-120, 30)], 20 * s); c.line([T(-160, -30), T(-120, 30)], 14 * s, BLUE)
        c.line([T(-40, 10), T(140, 14)], 10 * s, (70, 60, 50))   # the dropped rifle
        return
    figure(c, x, y, s, BLUE, SKIN, face, "rifle", "helmet")


def helicopter(c, x, y, s=1.0, col=DGREY, smoke=False):
    def T(px, py): return (x + px * s, y + py * s)
    c.line([T(-110, 70), T(130, 70)], 7 * s); c.line([T(-60, 40), T(-70, 70)], 5 * s); c.line([T(70, 40), T(80, 70)], 5 * s)   # skids
    c.poly([T(-150, -40), T(100, -60), T(140, 0), T(100, 40), T(-120, 40)], col, 5)
    c.poly([T(-150, -20), T(-330, -10), T(-330, 10), T(-150, 20)], col, 5)
    c.ell(*T(-335, 0), 30 * s, 30 * s, None, 4)   # the tail rotor
    c.poly([T(40, -40), T(120, -40), T(135, 0), T(50, 0)], (170, 200, 220), 4)
    c.line([T(-40, -10), T(20, -10)], 4 * s, YEL)
    c.line([T(-300, -150), T(300, -110)], 6 * s); c.line([T(0, -60), T(0, -130)], 6 * s)
    if smoke:
        for k in range(5): c.ell(*T(-120 - k * 40, -80 - k * 50), (30 + k * 12) * s, (26 + k * 10) * s, (90, 90, 90), 3)
        burst(c, *T(-130, -40), 40 * s, ORANGE, 9)


# scenes: lettered effects and extra business
def s_duel(c):
    space(c, seed=21, stars=60)
    c.poly([(0, 560), (1000, 470), (1000, 750), (0, 750)], (120, 150, 110), 6)
    for k in range(6): c.ell(100 + k * 170, 640 - k * 15, 22, 22, DGRN, 4)
    rivets(c, 20, 600, 980, 700, 90, 5, DGRN)
    ronnie(c, 330, 610, 0.85, "duel")
    figure(c, 660, 580, 0.9, GRN, LIME, -1, "up", kind="venusian")
    burst(c, 520, 330, 90, YEL, 10)
    sfx(c, "POW!", 520, 330, 110, -12)


def s_shot(c):
    c.rect(0, 0, 1000, 750, (240, 170, 60), 0)
    c.dots(0, 0, 1000, 750, ORANGE, 16, 6)
    for k in range(12):
        a = k * math.tau / 12
        c.line([(500, 380), (500 + math.cos(a) * 700, 380 + math.sin(a) * 700)], 6, YEL)
    figure(c, 860, 780, 0.8, GREY, SKIN, -1, "down", "grey", kind="suit")
    ronnie(c, 500, 770, 1.05, "shield", -1)
    burst(c, 480, 400, 50, WHITE, 9)
    sfx(c, "BLAM!", 220, 180, 120, 10, YEL, RED)


def s_crash(c):
    jungle(c, seed=5)
    rocket(c, 520, 420, 1.15, 25, False)
    for k in range(7): c.ell(300 + k * 30, 380 - k * 40, 30 + k * 10, 26 + k * 8, (200, 200, 200), 3)
    c.poly([(380, 520), (460, 460), (520, 540), (620, 470), (640, 560), (360, 580)], ORANGE, 4)
    for (dx, dy) in ((700, 600), (240, 640), (820, 520)): c.poly([(dx, dy), (dx + 40, dy - 20), (dx + 30, dy + 20)], SILVER, 3)   # debris
    sfx(c, "KRA-KOOM!", 640, 140, 100, -6, ORANGE, RED)


def s_liftoff(c):
    jungle(c, seed=13)
    rocket(c, 520, 320, 1.0, -70)
    for k in range(8): c.ell(400 + k * 30, 650 - k * 20, 50, 34, (220, 220, 210), 3)
    for x in (180, 300, 820): figure(c, x, 760, 0.45, GRN, LIME, 1 if x < 500 else -1, "up", kind="lizard")
    sfx(c, "WHOOSH!", 760, 160, 90, 12, WHITE, BLUE)


def s_lizards(c):
    jungle(c, seed=9)
    c.ell(500, 430, 180, 130, DYEL, 7); c.rect(320, 430, 680, 600, BROWN, 6)
    for k in range(5): c.ell(380 + k * 60, 480, 18, 18, (YEL, RED, GRN)[k % 3], 3)
    c.line([(400, 540), (600, 540)], 6); c.ell(500, 560, 30, 18, SILVER, 3)   # its access panel, the wrench
    ronnie(c, 230, 770, 0.8, "up", 1)
    for x in (760, 880): figure(c, x, 770, 0.75, GRN, LIME, -1, "up", kind="lizard")


def s_saturn(c):
    space(c, seed=11); saturn(c, 720, 260, 120); rocket(c, 330, 440, 1.0, -18)
    for k in range(6): c.line([(80 - k * 10, 520 + k * 22), (240 - k * 10, 470 + k * 22)], 3, WHITE)
    sfx(c, "VROOOM!", 300, 640, 70, -4, WHITE, BLUE)


def s_viewscreen(c):
    c.rect(0, 0, 1000, 750, (90, 96, 104), 0)
    c.rect(100, 40, 900, 540, DGREY, 8); rivets(c, 120, 55, 890, 525, 80, 6, LGREY)
    c.rect(130, 70, 870, 510, (180, 220, 200), 6)
    c.dots(130, 70, 870, 510, (140, 190, 170), 12, 3)
    figure(c, 500, 760, 1.05, NAVY, SKIN, -1, "down", "cap")
    for k in range(10): c.line([(132, 80 + k * 44), (868, 80 + k * 44)], 2, (150, 200, 180))
    c.rect(0, 540, 1000, 750, DGREY, 5)
    for k in range(8): c.ell(90 + k * 115, 640, 18, 18, (RED, YEL, GRN)[k % 3], 3)
    for k in range(4): c.rect(120 + k * 220, 690, 220 + k * 220, 720, (60, 60, 64), 3)


def s_wheel(c):
    c.rect(0, 0, 1000, 750, (90, 96, 104), 0)
    c.ell(500, 230, 340, 190, DGREY, 8); c.ell(500, 230, 330, 180, NAVY, 5)
    for k in range(30): c.ell(260 + (k * 97) % 480, 120 + (k * 53) % 220, 3, 3, WHITE, 0)
    c.ell(700, 210, 60, 60, ORANGE, 4); c.ell(700, 210, 125, 26, None, 6, YEL)
    for k in range(5): c.ell(110 + k * 30, 470 + (k % 2) * 30, 14, 14, (RED, YEL, GRN)[k % 3], 3)   # dials either side
    for k in range(3): c.ell(860, 440 + k * 60, 26, 26, WHITE, 4); c.line([(860, 440 + k * 60), (875, 425 + k * 60)], 3)
    c.ell(560, 560, 110, 110, None, 16, BROWN); c.line([(450, 560), (670, 560)], 10, BROWN); c.line([(560, 450), (560, 670)], 10, BROWN)
    for k in range(8): a = k * math.tau / 8; c.ell(560 + math.cos(a) * 110, 560 + math.sin(a) * 110, 10, 10, BROWN, 3)
    ronnie(c, 420, 760, 0.95, "wheel")
    c.dots(0, 560, 1000, 750, INK, 18, 3, "down")


def s_medal(c):
    c.rect(0, 0, 1000, 750, (110, 120, 150), 0)
    c.dots(0, 0, 1000, 750, (90, 100, 130), 18, 4)
    for x in (120, 880): c.rect(x - 60, 0, x + 60, 750, (140, 150, 180), 4)
    for x in (300, 700):   # banners
        c.poly([(x - 70, 0), (x + 70, 0), (x + 70, 260), (x, 220), (x - 70, 260)], RED, 5); c.ell(x, 110, 34, 34, YEL, 4)
    ronnie(c, 600, 780, 1.0, "salute", -1, helmet=False)
    figure(c, 330, 780, 1.0, NAVY, SKIN, 1, "point", "cap")
    c.ell(560, 400, 26, 26, YEL, 5); c.poly([(545, 360), (575, 360), (570, 380), (550, 380)], RED, 3)
    for k in range(5): c.ell(80 + k * 200, 60 + (k % 2) * 40, 10, 10, (RED, YEL, BLUE, WHITE, GRN)[k], 0)   # confetti


def s_unmask(c):
    corridor(c, wall=(200, 120, 80), floor=(120, 70, 50), light=WHITE)
    figure(c, 650, 770, 1.0, (24, 22, 28), (240, 190, 150), -1, "up")
    c.line([(620, 270), (680, 300)], 5, DRED)
    c.poly([(380, 300), (460, 280), (470, 330), (390, 350)], WHITE, 4); c.rect(410, 300, 440, 312, INK, 0)
    ronnie(c, 260, 780, 0.9, "gun", 1)
    sfx(c, "GASP!", 820, 120, 70, 8, WHITE, RED)


def s_assassin(c):
    corridor(c, wall=(110, 112, 120), floor=(60, 62, 70))
    figure(c, 560, 720, 0.95, (24, 22, 28), (24, 22, 28), -1, "up", "mask")
    c.poly([(700, 300), (790, 260), (796, 270), (706, 312)], SILVER, 3)   # a blade in the raised hand
    c.dots(0, 0, 1000, 750, (20, 20, 30), 14, 4, "up")
    sfx(c, "tip...tip...", 230, 640, 50, -4, WHITE, DGREY)


def s_hatch(c):
    corridor(c)
    c.rect(700, 150, 960, 620, DGREY, 6); c.rect(720, 170, 940, 600, NAVY, 4)
    c.ell(830, 385, 60, 60, None, 8, (70, 70, 74)); c.line([(770, 385), (890, 385)], 6, (70, 70, 74))
    ronnie(c, 330, 760, 0.95, "stand", 1)
    sfx(c, "?", 560, 140, 120, 0, WHITE, BLUE)


def s_statue_close(c):
    corridor(c, vx=500, vy=360); statue173(c, 560, 900, 1.4); ronnie(c, 160, 790, 0.9, "blink", 1, eyes="shut")
    sfx(c, "skrrrch", 780, 680, 60, -10, (220, 220, 210), DGREY)


def s_oldman(c):
    corridor(c, wall=(90, 84, 70), floor=(50, 44, 36)); oldman106(c, 560, 700, 0.95, True)
    sfx(c, "SPLRRCH", 240, 640, 70, 6, (120, 100, 60), TAR)


def s_levers_armed(c):
    lever_room(c, True)
    sfx(c, "CLUNK!", 760, 620, 80, -8, YEL, RED)
    for k in range(3): c.ell(860 + k * 40, 120, 18, 18, RED, 4)   # warning lamps


def s_monitor(c):
    c.rect(0, 0, 1000, 750, (40, 44, 50), 0)
    c.rect(220, 120, 780, 560, DGREY, 8); c.rect(260, 150, 740, 520, (150, 190, 170), 4)
    giant096(c, 500, 520, 0.6, face_hidden=False)
    for k in range(9): c.line([(262, 160 + k * 40), (738, 160 + k * 40)], 2, (120, 170, 150))
    c.rect(440, 560, 560, 620, DGREY, 5)
    sfx(c, "BZZT", 820, 140, 70, 10, WHITE, (90, 160, 140))


def s_gate_b(c, armed):
    c.rect(0, 0, 1000, 750, (200, 100, 60) if armed else (90, 110, 140), 0); c.dots(0, 0, 1000, 750, DRED if armed else DBLUE, 16, 5, "down")
    c.rect(0, 580, 1000, 750, (90, 90, 90), 5)
    beast682(c, 420, 580, 0.9)
    helicopter(c, 730, 190, 0.6, smoke=True)
    if armed:
        c.poly([(60, 60), (300, 60), (300, 130), (60, 130)], RED, 5)
    for x in (120, 880, 940): figure(c, x, 680, 0.4, BLUE, SKIN, -1, "rifle", "helmet")
    sfx(c, "ROAAARR!", 300, 260, 90, -10, LIME, DGRN)


def s_run(c):
    corridor(c); ronnie(c, 430, 760, 1.0, "run", -1, eyes="wide")
    for k in range(6): c.line([(620 + k * 20, 330 + k * 50), (760 + k * 20, 330 + k * 50)], 5)
    c.ell(880, 690, 90, 24, TAR, 4)   # the black creeping in behind


def s_troopers(c):
    corridor(c, wall=(110, 110, 100)); [trooper(c, x, 740, 0.75, -1 if x > 500 else 1) for x in (260, 470, 700)]
    sfx(c, "HALT!", 500, 110, 80, 0, WHITE, RED)


SCENES.update({k: globals()["s_" + k] for k in ("duel", "shot", "crash", "liftoff", "lizards", "saturn", "viewscreen", "wheel", "medal", "unmask",
                                                "assassin", "hatch", "statue_close", "oldman", "levers_armed", "monitor", "run", "troopers")})
SCENES["gate_b_safe"] = lambda c: s_gate_b(c, False); SCENES["gate_b_armed"] = lambda c: s_gate_b(c, True)
COVERS.update({"cover1": (s_duel, RED), "cover2": (s_shot, (40, 60, 120)), "cover3": (s_lizards, (40, 110, 50)), "cover4": (s_statue_close, RED),
               "cover5": (s_oldman, (90, 60, 30)), "cover8": (s_troopers, (60, 60, 60)), "cover9": (s_levers_armed, RED)})


if __name__ == "__main__":
    for k, f in SCENES.items(): scene(k, f)
    for k, (f, col) in COVERS.items(): cover(k, f, col)
    back_page("back")
    print(f"comic095: {len(SCENES)} panels, {len(COVERS)} covers -> {os.path.normpath(OUT)}")
