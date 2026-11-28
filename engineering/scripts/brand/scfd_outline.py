"""Outlines a raster ink at its native size for build-scfd-svg.py: no upscaling.

An alpha mask is contoured at 50% with marching squares (sub-pixel crossings), split at corners and fitted with cubic
Beziers (Schneider). Moved from the SVG agent's trace.py; only the functions the build imports are kept.
"""
import math
import sys
from PIL import Image

T = 127.5


def mask(path, crop, keep):
    im = Image.open(path).convert('RGBA').crop(crop)
    w, h = im.size
    px = im.load()
    a = [[0.0] * (w + 2) for _ in range(h + 2)]
    for y in range(h):
        row = a[y + 1]
        for x in range(w):
            r, g, b, al = px[x, y]
            if al and keep(r, g, b):
                row[x + 1] = float(al)
    return a, w + 2, h + 2


def contours(a, W, H):
    adj = {}

    def link(p, q):
        adj.setdefault(p, []).append(q)
        adj.setdefault(q, []).append(p)

    for y in range(H - 1):
        r0, r1 = a[y], a[y + 1]
        for x in range(W - 1):
            tl, tr, br, bl = r0[x] > T, r0[x + 1] > T, r1[x + 1] > T, r1[x] > T
            if tl == tr == br == bl:
                continue
            Tk, Bk, Lk, Rk = ('h', x, y), ('h', x, y + 1), ('v', x, y), ('v', x + 1, y)
            crossed = [k for k, c in ((Tk, tl != tr), (Rk, tr != br), (Bk, br != bl), (Lk, bl != tl)) if c]
            if len(crossed) == 2:
                link(*crossed)
            else:
                centre = (r0[x] + r0[x + 1] + r1[x] + r1[x + 1]) / 4 > T
                if centre == tl:
                    link(Tk, Rk); link(Bk, Lk)
                else:
                    link(Lk, Tk); link(Rk, Bk)

    def point(k):
        d, x, y = k
        if d == 'h':
            v0, v1 = a[y][x], a[y][x + 1]
            return (x + (T - v0) / (v1 - v0), y)
        v0, v1 = a[y][x], a[y + 1][x]
        return (x, y + (T - v0) / (v1 - v0))

    seen, loops = set(), []
    for start in adj:
        if start in seen:
            continue
        loop, prev, cur = [], None, start
        while cur not in seen:
            seen.add(cur)
            loop.append(point(cur))
            n = adj[cur]
            nxt = n[0] if n[0] != prev else n[1]
            prev, cur = cur, nxt
        if len(loop) > 8:
            loops.append(loop)
    return loops


sub = lambda p, q: (p[0] - q[0], p[1] - q[1])
add = lambda p, q: (p[0] + q[0], p[1] + q[1])
mul = lambda p, s: (p[0] * s, p[1] * s)
dot = lambda p, q: p[0] * q[0] + p[1] * q[1]
dist = lambda p, q: math.hypot(p[0] - q[0], p[1] - q[1])


def unit(v):
    n = math.hypot(*v) or 1.0
    return (v[0] / n, v[1] / n)


def bez(b, t):
    s = 1 - t
    return add(add(mul(b[0], s * s * s), mul(b[1], 3 * s * s * t)), add(mul(b[2], 3 * s * t * t), mul(b[3], t * t * t)))


def generate(pts, u, t1, t2):
    f, l = pts[0], pts[-1]
    c00 = c01 = c11 = x0 = x1 = 0.0
    for p, t in zip(pts, u):
        s = 1 - t
        b0, b1, b2, b3 = s * s * s, 3 * s * s * t, 3 * s * t * t, t * t * t
        a1, a2 = mul(t1, b1), mul(t2, b2)
        c00 += dot(a1, a1); c01 += dot(a1, a2); c11 += dot(a2, a2)
        tmp = sub(p, add(mul(f, b0 + b1), mul(l, b2 + b3)))
        x0 += dot(a1, tmp); x1 += dot(a2, tmp)
    det = c00 * c11 - c01 * c01
    seg = dist(f, l)
    al1 = (x0 * c11 - x1 * c01) / det if det else 0
    al2 = (c00 * x1 - c01 * x0) / det if det else 0
    if al1 < 1e-6 * seg or al2 < 1e-6 * seg:
        al1 = al2 = seg / 3
    return (f, add(f, mul(t1, al1)), add(l, mul(t2, al2)), l)


def reparam(pts, u, b):
    out = []
    d1 = [mul(sub(b[i + 1], b[i]), 3) for i in range(3)]
    d2 = [mul(sub(d1[i + 1], d1[i]), 2) for i in range(2)]
    for p, t in zip(pts, u):
        q = sub(bez(b, t), p)
        s = 1 - t
        q1 = add(add(mul(d1[0], s * s), mul(d1[1], 2 * s * t)), mul(d1[2], t * t))
        q2 = add(mul(d2[0], s), mul(d2[1], t))
        den = dot(q1, q1) + dot(q, q2)
        out.append(min(1.0, max(0.0, t - dot(q, q1) / den)) if den else t)
    return out


def fit(pts, t1, t2, err):
    if len(pts) == 2:
        d = dist(*pts) / 3
        return [(pts[0], add(pts[0], mul(t1, d)), add(pts[1], mul(t2, d)), pts[1])]
    u = [0.0]
    for i in range(1, len(pts)):
        u.append(u[-1] + dist(pts[i], pts[i - 1]))
    u = [x / u[-1] for x in u]
    b = generate(pts, u, t1, t2)

    def max_err(b, u):
        e, at = 0.0, len(pts) // 2
        for i in range(1, len(pts) - 1):
            d = sub(bez(b, u[i]), pts[i])
            if dot(d, d) > e:
                e, at = dot(d, d), i
        return e, at

    e, at = max_err(b, u)
    if e < err:
        return [b]
    if e < err * 9:
        for _ in range(12):
            u = reparam(pts, u, b)
            b = generate(pts, u, t1, t2)
            e, at = max_err(b, u)
            if e < err:
                return [b]
    tc = unit(sub(pts[at - 1], pts[at + 1]))
    return fit(pts[: at + 1], t1, tc, err) + fit(pts[at:], mul(tc, -1), t2, err)


def corners(loop, k=3, limit=50):
    n, ang = len(loop), []
    for i in range(n):
        v1, v2 = unit(sub(loop[i], loop[i - k])), unit(sub(loop[(i + k) % n], loop[i]))
        ang.append(math.degrees(math.acos(max(-1, min(1, dot(v1, v2))))))
    return [i for i in range(n) if ang[i] > limit and all(ang[i] >= ang[(i + j) % n] for j in range(-k, k + 1))]


def trace(loop, err):
    cs = corners(loop)
    n = len(loop)
    if not cs:
        cs = [0]
    curves = []
    for ci, c in enumerate(cs):
        end = cs[(ci + 1) % len(cs)]
        run = [loop[(c + j) % n] for j in range(((end - c) % n or n) + 1)]
        m = min(3, len(run) - 1)
        curves += fit(run, unit(sub(run[m], run[0])), unit(sub(run[-1 - m], run[-1])), err)
    return curves
