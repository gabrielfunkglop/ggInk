"""Generate ggInk's artwork: logo, program/tray icons and the toolbar images.

Run from the repository root:   python tools/make_art.py
Needs Pillow and Windows 11's Segoe Fluent Icons font (C:/Windows/Fonts/SegoeIcons.ttf).

Toolbar images keep their historical file names and sizes (see src/Properties/Resources.resx)
because the app loads them by name; a file of the same name next to ppInk.exe overrides the
built-in one, which is why pens and line-style tags are written to ppInk/ as well.
"""
import math, os, re
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "src")
RUN = os.path.join(ROOT, "ppInk")
ART = os.path.join(ROOT, "art")
ICONFONT = "C:/Windows/Fonts/SegoeIcons.ttf"
TEXTFONT = "C:/Windows/Fonts/seguisb.ttf"

GOLD = (239, 198, 66, 255)
INK = (28, 22, 4, 255)          # glyph colour on gold
FG = (234, 234, 236, 255)       # glyph colour on the dark toolbar
MUTED = (150, 150, 156, 255)
TILE = (22, 22, 25, 255)        # program icon tile
SS = 4                          # supersampling factor

# ----------------------------------------------------------------------------------------------
# Logo (marker style). Coordinates in a 224x240 box whose origin is (0, 20).
# ----------------------------------------------------------------------------------------------

def _catmull(pts, n=24):
    P = [pts[0]] + pts + [pts[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i-1], P[i], P[i+1], P[i+2]
        for k in range(n):
            t = k / n; t2, t3 = t*t, t*t*t
            out.append(tuple(0.5*((2*p1[j]) + (-p0[j]+p2[j])*t + (2*p0[j]-5*p1[j]+4*p2[j]-p3[j])*t2
                                  + (-p0[j]+3*p1[j]-3*p2[j]+p3[j])*t3) for j in (0, 1)))
    out.append(pts[-1])
    return out

def _densify(pts, step=2.0):
    out = []
    for a, b in zip(pts, pts[1:]):
        n = max(1, int(math.dist(a, b)/step))
        out += [(a[0]+(b[0]-a[0])*k/n, a[1]+(b[1]-a[1])*k/n) for k in range(n)]
    out.append(pts[-1])
    return out

def _stroke(pts, w, seed, smooth=True, wob=0.10, blob=1.12):
    S = _catmull(pts) if smooth else _densify(pts)
    L = [0.0]
    for a, b in zip(S, S[1:]):
        L.append(L[-1] + math.dist(a, b))
    tot = L[-1] or 1
    left, right = [], []
    for i, p in enumerate(S):
        a = S[max(i-1, 0)]; b = S[min(i+1, len(S)-1)]
        dx, dy = b[0]-a[0], b[1]-a[1]; d = math.hypot(dx, dy) or 1
        nx, ny = -dy/d, dx/d
        s = L[i] / tot
        r = w/2 * (1 + wob*math.sin(seed + L[i]/9) + 0.05*math.sin(seed*2.3 + L[i]/4.1))
        r *= 1 + 0.10*(math.exp(-s*14) + math.exp(-(1-s)*14))
        rl = r * (1 + 0.05*math.sin(seed*1.7 + L[i]/5.3))
        rr = r * (1 + 0.05*math.cos(seed*0.9 + L[i]/6.1))
        left.append((p[0]+nx*rl, p[1]+ny*rl)); right.append((p[0]-nx*rr, p[1]-ny*rr))
    return [("poly", left + right[::-1]), ("circle", S[0], w/2*blob), ("circle", S[-1], w/2*blob)]

def _drop(head, r, tail, tl):
    a = math.radians(tail); ca, sa = math.cos(a), math.sin(a)
    pts = []
    for k in range(73):
        t = 2*math.pi*k/72
        u = math.cos(t)
        v = math.sin(t) * abs(math.sin(t/2))**1.4
        along = (u + 0.45) / 1.45 * tl if u > -0.45 else (u + 0.45) / 0.55 * r
        across = v / 0.77 * r
        pts.append((head[0] + ca*along - sa*across, head[1] + sa*along + ca*across))
    return [("poly", pts)]

def logo_shapes(wmul=1.0):
    """wmul thickens the strokes (used for tiny icon sizes)."""
    W, w = 17*wmul, 14*min(wmul, 1.25)
    s = []
    s += _stroke([(130, 86), (100, 102), (67, 127), (44, 154), (33, 184), (37, 212), (50, 238)], W, 1.0)
    s += _stroke([(50, 238), (58, 244), (76, 241), (94, 226), (110, 199)], W, 2.0)
    s += _stroke([(110, 199), (134, 234)], W, 3.0, smooth=False)
    s += _stroke([(82, 197), (104, 184), (124, 170)], W, 4.0)
    s += _stroke([(174, 107), (158, 110), (144, 128), (137, 150), (141, 168), (155, 173), (173, 163)], w, 5.0)
    s += _stroke([(154, 152), (179, 136)], w, 6.0, smooth=False)
    s += _stroke([(171, 154), (173, 168)], w, 7.0, smooth=False)
    s += _drop((173, 65), 13*min(wmul, 1.3), 135, 32)
    s += [("circle", (147, 58), 7.5*min(wmul, 1.4))]
    return s

LOGO_BOX = (0, 20, 224, 240)   # x, y, w, h of the logo's own coordinate box

def logo_svg(color="#EFC642"):
    parts = []
    for sh in logo_shapes():
        if sh[0] == "poly":
            parts.append('<path d="M' + " L".join(f"{x:.1f} {y:.1f}" for x, y in sh[1]) + 'Z"/>')
        else:
            (x, y), r = sh[1], sh[2]
            parts.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}"/>')
    x, y, w, h = LOGO_BOX
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{x} {y} {w} {h}">\n <g fill="{color}">\n  '
            + "\n  ".join(parts) + "\n </g>\n</svg>\n")

def draw_logo(img, box, color=GOLD, wmul=1.0):
    """Draw the logo fitted (aspect kept, centred) into box=(x0,y0,x1,y1) of an RGBA image."""
    bx, by, bw, bh = LOGO_BOX
    x0, y0, x1, y1 = box
    sc = min((x1-x0)/bw, (y1-y0)/bh)
    ox = x0 + ((x1-x0) - bw*sc)/2 - bx*sc
    oy = y0 + ((y1-y0) - bh*sc)/2 - by*sc
    d = ImageDraw.Draw(img)
    for sh in logo_shapes(wmul):
        if sh[0] == "poly":
            d.polygon([(ox+x*sc, oy+y*sc) for x, y in sh[1]], fill=color)
        else:
            (x, y), r = sh[1], sh[2]
            d.ellipse([ox+(x-r)*sc, oy+(y-r)*sc, ox+(x+r)*sc, oy+(y+r)*sc], fill=color)

def logo_image(size, color=GOLD, tile=None, wmul=1.0, pad=0.10):
    big = Image.new("RGBA", (size*SS, size*SS), (0, 0, 0, 0))
    S = size*SS
    if tile:
        ImageDraw.Draw(big).rounded_rectangle([0, 0, S-1, S-1], radius=S*0.22, fill=tile)
        pad = max(pad, 0.14)
    draw_logo(big, (S*pad, S*pad, S*(1-pad), S*(1-pad)), color, wmul)
    return big.resize((size, size), Image.LANCZOS)

def save_ico(path, frames):
    frames = sorted(frames, key=lambda im: im.size[0], reverse=True)
    frames[0].save(path, format="ICO", sizes=[f.size for f in frames], append_images=frames[1:])

def ico_frames(color=GOLD, tile=None, sizes=(16, 20, 24, 32, 40, 48, 64, 128, 256)):
    out = []
    for s in sizes:
        wm = 1.7 if s <= 16 else 1.45 if s <= 24 else 1.2 if s <= 40 else 1.0
        out.append(logo_image(s, color, tile, wm, pad=0.04 if not tile else 0.14))
    return out

# ----------------------------------------------------------------------------------------------
# Toolbar images
# ----------------------------------------------------------------------------------------------

_fonts = {}
def ifont(px):
    if px not in _fonts:
        _fonts[px] = ImageFont.truetype(ICONFONT, px)
    return _fonts[px]

class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.im = Image.new("RGBA", (w*SS, h*SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)
        self.u = min(w, h) * SS / 64.0          # 1 unit = 1px of a 64px icon
    def P(self, x, y):                          # position in 64-unit space, centred box
        ox = (self.w*SS - 64*self.u) / 2; oy = (self.h*SS - 64*self.u) / 2
        return (ox + x*self.u, oy + y*self.u)
    def glyph(self, cp, color=FG, size=34, cx=32, cy=32):
        f = ifont(int(size*self.u)); ch = chr(cp)
        x0, y0, x1, y1 = self.d.textbbox((0, 0), ch, font=f)
        px, py = self.P(cx, cy)
        self.d.text((px-(x0+x1)/2, py-(y0+y1)/2), ch, font=f, fill=color)
    def line(self, pts, color=FG, w=3.2, dash=None):
        P = [self.P(*p) for p in pts]
        if dash:
            for a, b in zip(P, P[1:]):
                L = math.dist(a, b); n = max(1, int(L/(dash*self.u)))
                for k in range(0, n, 2):
                    t0, t1 = k/n, min((k+1)/n, 1)
                    self.d.line([(a[0]+(b[0]-a[0])*t0, a[1]+(b[1]-a[1])*t0),
                                 (a[0]+(b[0]-a[0])*t1, a[1]+(b[1]-a[1])*t1)], fill=color, width=int(w*self.u))
        else:
            self.d.line(P, fill=color, width=int(w*self.u), joint="curve")
        r = w*self.u/2
        if not dash:
            for p in (P[0], P[-1]):
                self.d.ellipse([p[0]-r, p[1]-r, p[0]+r, p[1]+r], fill=color)
    def poly(self, pts, fill=None, outline=None, w=3.2):
        P = [self.P(*p) for p in pts]
        if fill:
            self.d.polygon(P, fill=fill)
        if outline:
            self.d.line(P + [P[0]], fill=outline, width=int(w*self.u), joint="curve")
    def rect(self, x0, y0, x1, y1, fill=None, outline=None, w=3.2, r=3):
        self.d.rounded_rectangle([*self.P(x0, y0), *self.P(x1, y1)], radius=r*self.u, fill=fill,
                                 outline=outline, width=int(w*self.u) if outline else 0)
    def oval(self, x0, y0, x1, y1, fill=None, outline=None, w=3.2):
        self.d.ellipse([*self.P(x0, y0), *self.P(x1, y1)], fill=fill, outline=outline,
                       width=int(w*self.u) if outline else 0)
    def active_bg(self):
        m = 3*self.u
        self.d.rounded_rectangle([m, m, self.w*SS-m, self.h*SS-m], radius=min(self.w, self.h)*SS*0.22, fill=GOLD)
    def text(self, s, cx, cy, size, color=FG):
        f = ImageFont.truetype(TEXTFONT, int(size*self.u))
        x0, y0, x1, y1 = self.d.textbbox((0, 0), s, font=f)
        px, py = self.P(cx, cy)
        self.d.text((px-(x0+x1)/2, py-(y0+y1)/2), s, font=f, fill=color)
    def out(self):
        return self.im.resize((self.w, self.h), Image.LANCZOS)

# Icon recipes. Each takes a canvas and the glyph colour; `act` variants get a gold tile first.
def g(cp, size=34):
    return lambda c, col: c.glyph(cp, col, size * 1.08)

BLOB = [(14, 40), (12, 28), (20, 18), (33, 16), (40, 22), (50, 18), (54, 30), (48, 42), (36, 46), (24, 50)]
def _blob(c, col, fill):
    pts = _smooth_closed(BLOB)
    c.poly(pts, fill=fill, outline=col, w=3)
def _smooth_closed(pts, n=10):
    P = pts + pts[:3]
    out = []
    for i in range(len(pts)):
        out += _catmull(P[i:i+4], n)[n:2*n]
    return out

def _cutout(c, col, shape):
    # dashed outline + scissors: "erase inside / cut out" variant
    if shape == "rect":
        c.line([(12, 14), (46, 14), (46, 44), (12, 44), (12, 14)], col, 2.6, dash=3.2)
    elif shape == "oval":
        pts = [(29+17*math.cos(t/24*2*math.pi), 29+14*math.sin(t/24*2*math.pi)) for t in range(25)]
        c.line(pts, col, 2.6, dash=3.0)
    elif shape == "mlines":
        c.line([(12, 44), (12, 24), (24, 12), (46, 12), (46, 30), (34, 44), (12, 44)], col, 2.6, dash=3.2)
    else:
        c.line(_smooth_closed(BLOB) + [_smooth_closed(BLOB)[0]], col, 2.6, dash=3.0)
    c.glyph(0xE8C6, col, 26, 44, 46)

FILLS = {"B": (16, 16, 18, 255), "W": (250, 250, 250, 255), "C": GOLD}

def shape(kind, fill=None):
    def f(c, col):
        fc = FILLS.get(fill) if fill else None
        if kind == "rect":
            c.rect(14, 16, 50, 48, fill=fc, outline=col, w=3.4, r=3)
        elif kind == "oval":
            c.oval(12, 14, 52, 50, fill=fc, outline=col, w=3.4)
        elif kind == "hand":
            _blob(c, col, fc)
        elif kind == "mlines":
            pts = [(14, 50), (14, 28), (28, 14), (50, 14), (50, 34), (36, 50)]
            if fc:
                c.poly(pts, fill=fc, outline=col, w=3.2)
            else:
                c.line(pts, col, 3.4)
    return f

def numb(fill=None):
    def f(c, col):
        fc = FILLS.get(fill) if fill else None
        c.oval(11, 11, 53, 53, fill=fc, outline=col, w=3.6)
        tc = col if not fc else ((20, 20, 20, 255) if fill in ("W", "C") else FG)
        c.text("1", 32, 33, 26, tc)
    return f

def arrow(at_end=True):
    def f(c, col):
        a, b = (14, 50), (50, 14)
        c.line([a, b], col, 3.6)
        tip, base = (b, a) if at_end else (a, b)
        ang = math.atan2(tip[1]-base[1], tip[0]-base[0])
        for s in (-1, 1):
            q = (tip[0]-13*math.cos(ang+s*0.45), tip[1]-13*math.sin(ang+s*0.45))
            c.line([tip, q], col, 3.6)
    return f

def line_tool(c, col):
    c.line([(14, 50), (50, 14)], col, 3.8)

def mlines_open(c, col):
    c.line([(12, 48), (24, 20), (38, 40), (52, 14)], col, 3.6)

def lasso(c, col):
    pts = [(32+20*math.cos(t/30*2*math.pi), 26+13*math.sin(t/30*2*math.pi)) for t in range(31)]
    c.line(pts, col, 3.0, dash=3.4)
    c.line([(22, 37), (18, 46), (24, 52)], col, 3.2)

def magnet(c, col):
    # horseshoe magnet, opening upwards
    pts = [(20, 14), (20, 34)] + [(32-12*math.cos(t/12*math.pi), 34+12*math.sin(t/12*math.pi)) for t in range(13)] + [(44, 14)]
    c.line(pts, col, 7.0)
    tip = MUTED if col != INK else (120, 92, 20, 255)     # pole tips in a second tone
    c.line([(20, 12), (20, 18)], tip, 7.0)
    c.line([(44, 12), (44, 18)], tip, 7.0)

def zoomwin(c, col):
    c.line([(10, 12), (40, 12), (40, 38), (10, 38), (10, 12)], col, 2.6, dash=3.2)
    c.glyph(0xE71E, col, 26, 42, 42)

def edit_tool(c, col):
    c.line([(10, 12), (42, 12), (42, 40), (10, 40), (10, 12)], col, 2.6, dash=3.2)
    c.glyph(0xE8B0, col, 26, 44, 44)

def penwidth(c, col):
    for y, w in ((20, 2.2), (32, 4.2), (45, 7.0)):
        c.line([(14, y), (50, y)], col, w)

def page(fwd):
    def f(c, col):
        c.glyph(0xE7C3, col, 40, 32, 32)
        c.glyph(0xE72A if fwd else 0xE72B, col, 18, 32, 38)
    return f

def video(badge):
    def f(c, col):
        c.glyph(0xE714, col, 34, 30, 30)
        bc = {"rec": (232, 64, 52, 255), "stop": (70, 200, 110, 255), "pause": GOLD, "bcst": (232, 64, 52, 255),
              "dead": (232, 64, 52, 255), "unk": (150, 150, 156, 255)}[badge]
        c.oval(36, 36, 58, 58, fill=bc)
        if badge == "rec":
            c.oval(42.5, 42.5, 51.5, 51.5, fill=(255, 255, 255, 255))
        elif badge == "stop":
            c.rect(42, 42, 52, 52, fill=(255, 255, 255, 255), r=1)
        elif badge == "pause":
            c.rect(41.5, 41.5, 45.5, 52.5, fill=INK, r=1); c.rect(48.5, 41.5, 52.5, 52.5, fill=INK, r=1)
        elif badge == "bcst":
            c.text("L", 47, 47, 13, (255, 255, 255, 255))
        elif badge == "dead":
            c.line([(43, 43), (51, 51)], (255, 255, 255, 255), 2.6); c.line([(51, 43), (43, 51)], (255, 255, 255, 255), 2.6)
        else:
            c.text("?", 47, 47, 14, (255, 255, 255, 255))
    return f

def chevron(cp):
    return lambda c, col: c.glyph(cp, MUTED, 30)

RECIPES = {
    "pointer": g(0xE8B0, 32), "eraser": g(0xE75C, 32), "undo": g(0xE7A7, 30), "garbage": g(0xE74D, 32),
    "snap": g(0xE722, 32), "exit": g(0xE711, 26), "save": g(0xE74E, 30), "open": g(0xED25, 32),
    "visible": g(0xE7B3, 32), "visible_not": g(0xED1A, 32), "Zoom": g(0xE71E, 30), "pan": g(0xE7C2, 32),
    "pan_copy": g(0xE8C8, 30), "scale": g(0xE740, 28), "rotate": g(0xE7AD, 30), "lasso": lasso,
    "Magnetic": magnet, "ZoomWin": zoomwin, "tool_edit": edit_tool, "tool_clipart": g(0xE91B, 32),
    "tool_picker": g(0xEF3C, 32), "tool_txtL": g(0xE8E4, 32), "tool_txtR": g(0xE8E2, 32),
    "tool_hand": g(0xEE56, 34), "tool_line": line_tool, "tool_mlines": mlines_open,
    "tool_rect": shape("rect"), "tool_oval": shape("oval"), "tool_numb": numb(), "tool_enAr": arrow(True),
    "tool_stAr": arrow(False), "penwidth": penwidth, "blackboard": g(0xE7F4, 32), "draw": g(0xEE56, 34),
    "pinned": g(0xE841, 28), "unpinned": g(0xE718, 28), "PageNext": page(True), "PagePrev": page(False),
    "pan1": g(0xE7C2, 32), "pan_hand": g(0xE7C9, 32),
}
for k in ("hand", "rect", "oval", "mlines"):
    for f in "BWC":
        RECIPES[f"tool_{k}_filled{f}"] = shape(k, f)
    RECIPES[f"tool_{k}_out"] = (lambda kk: lambda c, col: _cutout(c, col, kk))(k)
for f in "BWC":
    RECIPES[f"tool_numb_fill{f}"] = numb(f)
for b, n in (("rec", "VidRecord"), ("stop", "VidStop"), ("pause", "VidPause"), ("bcst", "VidBroadcast"),
             ("dead", "VidDead"), ("unk", "VidUnk")):
    RECIPES[n] = video(b)

# resource name -> (recipe, active?)
def plan():
    p = {}
    simple = ["pointer", "eraser", "undo", "garbage", "snap", "exit", "save", "open", "visible", "visible_not",
              "Zoom", "pan", "scale", "lasso", "Magnetic", "tool_edit", "tool_clipart", "tool_picker", "tool_txtL",
              "tool_txtR", "tool_hand", "tool_line", "tool_mlines", "tool_rect", "tool_oval", "tool_numb",
              "tool_enAr", "tool_stAr", "penwidth", "blackboard", "draw", "unpinned", "PageNext", "PagePrev",
              "VidRecord", "VidStop", "VidPause", "VidBroadcast", "VidDead", "VidUnk"]
    for n in simple:
        p[n] = (n, False)
    for n in ["pointer", "eraser", "Zoom", "scale", "lasso", "tool_edit", "tool_clipart", "tool_txtL", "tool_txtR",
              "tool_hand", "tool_line", "tool_rect", "tool_oval", "tool_numb", "tool_enAr", "tool_stAr", "Magnetic"]:
        p[n + "_act"] = (n, True)
    p["rotate_act"] = ("rotate", True)
    p["ZoomWin_act"] = ("ZoomWin", True)
    p["pan_act"] = ("pan_hand", True)
    p["pan1_act"] = ("pan1", True)
    p["pan_copy"] = ("pan_copy", True)
    p["pinned"] = ("pinned", True)
    for k in ("hand", "rect", "oval", "mlines"):
        for f in "BWC":
            p[f"tool_{k}_filled{f}"] = (f"tool_{k}_filled{f}", False)
        p[f"tool_{k}_out"] = (f"tool_{k}_out", False)
    for f in "BWC":
        p[f"tool_numb_fill{f}"] = (f"tool_numb_fill{f}", False)
    return p

def render(recipe, w, h, active):
    c = Canvas(w, h)
    if active:
        c.active_bg()
    RECIPES[recipe](c, INK if active else FG)
    return c.out()

# --- pens: the *_col image is tinted with the pen colour by the app, *_bg is drawn underneath ---
PEN = 128
def pen_images(kind, selected):
    cx, cy = 64, 54
    r = {"pen": 25, "PRpen": 33, "Lpen": 0}[kind]
    def can():
        return Image.new("RGBA", (PEN*SS, PEN*SS), (0, 0, 0, 0))
    bg, col = can(), can()
    db, dc = ImageDraw.Draw(bg), ImageDraw.Draw(col)
    s = SS
    if kind == "Lpen":   # highlighter: wide chisel swatch
        box = [(cx-34)*s, (cy-22)*s, (cx+34)*s, (cy+22)*s]
        rr = 9*s
        if selected:
            db.rounded_rectangle([box[0]-9*s, box[1]-9*s, box[2]+9*s, box[3]+9*s], radius=rr+8*s, outline=GOLD, width=6*s)
        db.rounded_rectangle([box[0]-2*s, box[1]-2*s, box[2]+2*s, box[3]+2*s], radius=rr+2*s, fill=(96, 96, 102, 255))
        dc.rounded_rectangle(box, radius=rr, fill=(255, 255, 255, 255))
    else:
        if selected:
            R = r + 11
            db.ellipse([(cx-R)*s, (cy-R)*s, (cx+R)*s, (cy+R)*s], outline=GOLD, width=6*s)
        R = r + 2
        db.ellipse([(cx-R)*s, (cy-R)*s, (cx+R)*s, (cy+R)*s], fill=(96, 96, 102, 255))
        dc.ellipse([(cx-r)*s, (cy-r)*s, (cx+r)*s, (cy+r)*s], fill=(255, 255, 255, 255))
    return bg.resize((PEN, PEN), Image.LANCZOS), col.resize((PEN, PEN), Image.LANCZOS)

def ls_tag(style):
    c = Canvas(PEN, PEN)
    y = 112; x0, x1 = 34, 94
    s = SS
    d = c.d
    col = (215, 215, 220, 255)
    def seg(a, b, w=5):
        d.line([(a*s, y*s), (b*s, y*s)], fill=col, width=w*s)
    def dot(x):
        d.ellipse([(x-3)*s, (y-3)*s, (x+3)*s, (y+3)*s], fill=col)
    pat = {"Solid": "L", "Dash": "ll", "Dot": "ddddd", "DashDot": "ldld", "DashDotDot": "ldd"}.get(style)
    if pat is None:                       # "Stroke": pressure-sensitive line, drawn as a taper
        pts = [(x0 + (x1-x0)*t/20, y) for t in range(21)]
        for i, (x, yy) in enumerate(pts):
            rr = 1 + 3.2*math.sin(math.pi*i/20)
            d.ellipse([(x-rr)*s, (yy-rr)*s, (x+rr)*s, (yy+rr)*s], fill=col)
        return c.im.resize((PEN, PEN), Image.LANCZOS)
    units = sum(4 if ch == "l" else 1.6 for ch in pat) + 1.2*(len(pat)-1)
    k = (x1-x0)/units; x = x0
    if pat == "L":
        seg(x0, x1)
    else:
        for ch in pat:
            if ch == "l":
                seg(x, x+4*k); x += 4*k + 1.2*k
            else:
                dot(x+0.8*k); x += 1.6*k + 1.2*k
    return c.im.resize((PEN, PEN), Image.LANCZOS)

def fading_tag():
    c = Canvas(PEN, PEN); d = c.d; s = SS
    for i in range(5):     # five little bars fading out, top-right corner
        a = int(255*(1 - i/5))
        x = 92 + i*6
        d.rounded_rectangle([x*s, 10*s, (x+4)*s, 24*s], radius=2*s, fill=(239, 198, 66, a))
    return c.im.resize((PEN, PEN), Image.LANCZOS)

def thin_bar(w, h):
    c = Canvas(w, h); s = SS
    if w < h:
        c.d.rounded_rectangle([w*s*0.3, h*s*0.15, w*s*0.7, h*s*0.85], radius=w*s*0.2, fill=MUTED)
    else:
        c.d.rounded_rectangle([w*s*0.15, h*s*0.3, w*s*0.85, h*s*0.7], radius=h*s*0.2, fill=MUTED)
    return c.out()

def dock_img(w, h, cp):
    c = Canvas(w, h)
    c.glyph(cp, MUTED, 30)
    return c.out()

def width_panel(w, h):
    c = Canvas(w, h); s = SS
    c.d.polygon([(10*s, (h-6)*s), ((w-10)*s, 8*s), ((w-10)*s, (h-6)*s)], fill=(86, 86, 92, 255))
    return c.out()

# ----------------------------------------------------------------------------------------------

def lighten(im):
    """Dark pixels become the light text colour (alpha kept); coloured pixels are left alone."""
    im = im.convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g_, b, a = px[x, y]
            if a and max(r, g_, b) < 110 and max(r, g_, b) - min(r, g_, b) < 40:
                px[x, y] = (FG[0], FG[1], FG[2], a)
    return im

def resx_files():
    s = open(os.path.join(SRC, "Properties", "Resources.resx"), encoding="utf-8").read()
    out = {}
    for n, f, t in re.findall(r'<data name="([^"]+)" type="System.Resources.ResXFileRef[^"]*">\s*<value>([^;]+);([^,]+)', s):
        out[n] = os.path.normpath(os.path.join(SRC, "Properties", f))
    return out

def main():
    os.makedirs(ART, exist_ok=True)
    files = resx_files()
    written = []

    def put(name, img, also_run=False):
        path = files[name]
        img.save(path); written.append(os.path.relpath(path, ROOT))
        if also_run:
            rp = os.path.join(RUN, os.path.basename(path))
            img.save(rp); written.append(os.path.relpath(rp, ROOT))

    # logo + icons
    open(os.path.join(ART, "ggInk-logo.svg"), "w").write(logo_svg())
    logo_image(512).save(os.path.join(ART, "ggInk-logo-512.png"))
    logo_image(256, tile=TILE).save(os.path.join(ART, "ggInk-icon-256.png"))
    put("FloatingCall", logo_image(192, pad=0.02))
    save_ico(files["icon_red"], ico_frames(GOLD, TILE)); written.append("src/icon_red.ico")
    save_ico(os.path.join(SRC, "tray_logo.ico"), ico_frames(GOLD, None, (16, 20, 24, 32, 40, 48, 64))); written.append("src/tray_logo.ico")
    save_ico(files["icon_white"], ico_frames((250, 250, 250, 255), None, (16, 20, 24, 32, 40, 48, 64))); written.append("src/icon_white.ico")

    # toolbar
    for name, (recipe, active) in plan().items():
        w, h = Image.open(files[name]).size
        put(name, render(recipe, w, h, active))
    for kind in ("pen", "PRpen", "Lpen"):
        for sel in (False, True):
            bg, col = pen_images(kind, sel)
            base = kind + ("S" if sel else "")
            put(base + "_bg", bg, True); put(base + "_col", col, True)
    for st in ("Solid", "Dash", "Dot", "DashDot", "DashDotDot", "Stroke"):
        put(st + "LSTag", ls_tag(st), os.path.exists(os.path.join(RUN, st + "LSTag.png")))
    put("fadingTag", fading_tag(), True)
    put("ExtraPens", thin_bar(*Image.open(files["ExtraPens"]).size))
    put("ExtraPensV", thin_bar(*Image.open(files["ExtraPensV"]).size))
    for n, cp in (("dock", 0xE76C), ("dockback", 0xE76B), ("dockV", 0xE70D), ("dockbackV", 0xE70E)):
        put(n, dock_img(*Image.open(files[n]).size, cp))
    put("penwidthpanel", width_panel(*Image.open(files["penwidthpanel"]).size))
    # dialog-only pictures drawn in black: lighten their dark pixels for the dark dialogs
    for n in ("DashStyleSolid", "DashStyleDash", "DashStyleDot", "DashStyleDashDot", "DashStyleDashDotDot",
              "DashStyleStroke", "toolbar2Left", "toolbar2Right", "toolbar2Up", "toolbar2Down", "i18n", "DblHeadArrowVert"):
        put(n, lighten(Image.open(files[n])))   # idempotent: only dark pixels change
    print(f"{len(written)} files written")

if __name__ == "__main__":
    main()
