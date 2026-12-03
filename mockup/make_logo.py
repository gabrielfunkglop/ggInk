"""Generate the ggInk logo in the old ppInk marker style: chunky felt-tip strokes
with slightly uneven width, blobby ends and ink-splash drops."""
import math, sys

GOLD = "#EFC642"

def catmull(pts, n=24):
    P = [pts[0]] + pts + [pts[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i-1], P[i], P[i+1], P[i+2]
        for k in range(n):
            t = k / n
            t2, t3 = t*t, t*t*t
            out.append(tuple(0.5*((2*p1[j]) + (-p0[j]+p2[j])*t + (2*p0[j]-5*p1[j]+4*p2[j]-p3[j])*t2 + (-p0[j]+3*p1[j]-3*p2[j]+p3[j])*t3) for j in (0, 1)))
    out.append(pts[-1])
    return out

def stroke(pts, w, seed, smooth=True, wob=0.10, blob=1.12):
    S = catmull(pts) if smooth else densify(pts)
    # arc length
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
        # marker "pressure": gentle wobble along the stroke, slightly fuller ends
        r = w/2 * (1 + wob*math.sin(seed + L[i]/9) + 0.05*math.sin(seed*2.3 + L[i]/4.1))
        r *= 1 + 0.10*(math.exp(-s*14) + math.exp(-(1-s)*14))
        # uneven left/right edges like a felt tip
        rl = r * (1 + 0.05*math.sin(seed*1.7 + L[i]/5.3))
        rr = r * (1 + 0.05*math.cos(seed*0.9 + L[i]/6.1))
        left.append((p[0]+nx*rl, p[1]+ny*rl)); right.append((p[0]-nx*rr, p[1]-ny*rr))
    poly = left + right[::-1]
    d = "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in poly) + "Z"
    caps = [circle(S[0], w/2*blob), circle(S[-1], w/2*blob)]
    return [d] + caps

def densify(pts, step=2.0):
    out = []
    for a, b in zip(pts, pts[1:]):
        n = max(1, int(math.dist(a, b)/step))
        out += [(a[0]+(b[0]-a[0])*k/n, a[1]+(b[1]-a[1])*k/n) for k in range(n)]
    out.append(pts[-1])
    return out

def circle(c, r):
    x, y = c
    return f"M{x-r:.1f} {y:.1f} a{r:.1f} {r:.1f} 0 1 0 {2*r:.1f} 0 a{r:.1f} {r:.1f} 0 1 0 {-2*r:.1f} 0Z"

def drop(head, r, tail, tl):
    """Teardrop: round head of radius r at `head`, tapering to a point `tl` away in direction `tail` (degrees)."""
    a = math.radians(tail); ca, sa = math.cos(a), math.sin(a)
    pts = []
    for k in range(73):
        t = 2*math.pi*k/72
        u = math.cos(t)                                   # -1 = round head, +1 = point
        v = math.sin(t) * abs(math.sin(t/2))**1.4
        # map u: head centre at u=-0.45, point at u=+1 -> distance tl
        along = (u + 0.45) / 1.45 * tl if u > -0.45 else (u + 0.45) / 0.55 * r
        across = v / 0.77 * r
        pts.append((head[0] + ca*along - sa*across, head[1] + sa*along + ca*across))
    return "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in pts) + "Z"

W = 17   # main stroke width (was 12 in the clean version)
w = 14   # small g
paths = []
# big G sweeping down, flat-ish bottom, rising to the point
paths += stroke([(130, 86), (100, 102), (67, 127), (44, 154), (33, 184), (37, 212), (50, 238)], W, 1.0)
paths += stroke([(50, 238), (58, 244), (76, 241), (94, 226), (110, 199)], W, 2.0)
paths += stroke([(110, 199), (134, 234)], W, 3.0, smooth=False)
paths += stroke([(82, 197), (104, 184), (124, 170)], W, 4.0)
# small g
paths += stroke([(174, 107), (158, 110), (144, 128), (137, 150), (141, 168), (155, 173), (173, 163)], w, 5.0)
paths += stroke([(154, 152), (179, 136)], w, 6.0, smooth=False)
paths += stroke([(171, 154), (173, 168)], w, 7.0, smooth=False)
# ink splashes where the two marks were: a teardrop flying up-right and a dot
paths.append(drop((173, 65), 13, 135, 32))
paths.append(circle((147, 58), 7.5))

body = "\n  ".join(f'<path d="{d}"/>' for d in paths)
svg = f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 20 224 240">
 <g fill="{GOLD}">
  {body}
 </g>
</svg>
'''
open(sys.argv[1], "w").write(svg)
