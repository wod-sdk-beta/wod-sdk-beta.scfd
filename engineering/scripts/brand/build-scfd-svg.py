#!/usr/bin/env python3
"""Builds the SCFD vector masters: scfd-symbol.svg, scfd-lockup.svg and favicon.svg.

Relay (the symbol) is constructed, not traced: straight edges on two shared angles, D/16 fillets at every angular join
and 3D/16 on the two profile curves, a constant diagonal gap. The line positions below were measured once from the
approved 1,024 px raster mark of the previous geometry. The lettering keeps the approved SCFD letters: their master
alpha is traced at native size, near-straight runs become lines and near-axis lines snap to the axis.
Usage: python3 build-scfd-svg.py <repo>/product/brand/scfd-master.png <out-dir>
"""
import math
import os
import sys

sys.dont_write_bytecode = True  # keep __pycache__ out of the repository
from scfd_outline import mask, contours, trace  # noqa: E402

# --- Relay -------------------------------------------------------------------------------------------------------
D = 890.0                     # visible width of the symbol in the 1,024 frame (66.6 .. 956.7)
r, R = D / 16, 3 * D / 16     # angular joins; the two profile curves (navy top-left, green bottom-right)
OUTER, INNER = 66.5, 57.5     # edge angles from horizontal: outer sides (67.2, 66.1); diagonal cuts (57.7, 56.0, 59.0, 58.2)


def slant(angle, anchor):
    """A line through `anchor` rising to the right at `angle` degrees: x as a function of y."""
    k = 1 / math.tan(math.radians(angle))
    return lambda y: anchor[0] - (y - anchor[1]) * k


def offset(angle, anchor, by):
    """The parallel line `by` units to the right (perpendicular distance)."""
    return (anchor[0] + by / math.sin(math.radians(angle)), anchor[1])


def gap_pair(angle, navy_anchor, green_anchor):
    """Re-centres a facing navy/green cut pair so both lie `GAP` apart around their measured middle."""
    to = (green_anchor[0] - (navy_anchor[1] - green_anchor[1]) / math.tan(math.radians(angle)), navy_anchor[1])
    mid = ((navy_anchor[0] + to[0]) / 2, navy_anchor[1])
    return offset(angle, mid, -GAP / 2), offset(angle, mid, GAP / 2)


# Measured perpendicular gaps of the two diagonal cuts are 59 and 48 px; both take their mean.
GAP = 53.5
navy_low, green_low = gap_pair(INNER, (324.0, 572.45), (328.25, 675.35))
navy_up, green_up = gap_pair(INNER, (719.2, 316.5), (697.35, 439.45))

# Polygons as (x(y) line or None, y) corners, in drawing order; each vertex = (point, radius).
def at(line, y):
    return (line(y), y)


nl, nu, gl, gu = slant(INNER, navy_low), slant(INNER, navy_up), slant(INNER, green_low), slant(INNER, green_up)
navy_outer = slant(OUTER, (144.2, 432.5))  # the navy left side leans like the green right side
green_outer = slant(OUTER, (880.7, 584.0))
N_TOP, N_BOTTOM, N_NOTCH = 172.2, 692.2, 439.2
G_TOP, G_BOTTOM, G_NOTCH = 350.0, 852.8, 524.2

navy = [
    (at(navy_outer, N_TOP), R), (at(navy_outer, N_BOTTOM), r), (at(nl, N_BOTTOM), r),
    (at(nl, N_NOTCH), r), (at(nu, N_NOTCH), r), (at(nu, N_TOP), r),
]
green = [
    (at(green_outer, G_TOP), r), (at(gu, G_TOP), r), (at(gu, G_NOTCH), r),
    (at(gl, G_NOTCH), r), (at(gl, G_BOTTOM), r), (at(green_outer, G_BOTTOM), R),
]


def num(v):
    s = ('%.1f' % v).rstrip('0').rstrip('.')
    return '0' if s == '-0' else s


def rounded(poly):
    """Path `d` for a polygon whose corners are filleted with circular arcs."""
    n, out = len(poly), []
    for i in range(n):
        (v, rad), prev, nxt = poly[i], poly[i - 1][0], poly[(i + 1) % n][0]
        d1 = ((v[0] - prev[0]) / math.dist(v, prev), (v[1] - prev[1]) / math.dist(v, prev))
        d2 = ((nxt[0] - v[0]) / math.dist(v, nxt), (nxt[1] - v[1]) / math.dist(v, nxt))
        turn = math.acos(max(-1, min(1, d1[0] * d2[0] + d1[1] * d2[1])))
        t = rad * math.tan(turn / 2)
        p_in, p_out = (v[0] - d1[0] * t, v[1] - d1[1] * t), (v[0] + d2[0] * t, v[1] + d2[1] * t)
        sweep = 1 if d1[0] * d2[1] - d1[1] * d2[0] > 0 else 0
        out.append(('M' if i == 0 else 'L') + f'{num(p_in[0])} {num(p_in[1])}')
        out.append(f'A{num(rad)} {num(rad)} 0 0 {sweep} {num(p_out[0])} {num(p_out[1])}')
    return ''.join(out) + 'Z'


# --- Lettering ---------------------------------------------------------------------------------------------------
LET_X, LET_Y = 839, 191        # the lettering crop in scfd-master.png, 1,264 x 384


def lettering(path, err=0.6):
    loops = contours(*mask(path, (LET_X, LET_Y, LET_X + 1264, LET_Y + 384), lambda *_: True))
    parts = []
    for loop in loops:
        segs = []
        for b in trace(loop, err * err):
            p0, p1, p2, p3 = [[c[0] - 0.5, c[1] - 0.5] for c in b]
            chord = math.dist(p0, p3) or 1
            off = max(abs((p3[0] - p0[0]) * (p0[1] - c[1]) - (p0[0] - c[0]) * (p3[1] - p0[1])) / chord for c in (p1, p2))
            segs.append(['L', p0, p3] if off < 0.8 else ['C', p0, p1, p2, p3])
        n = len(segs)
        for i, s in enumerate(segs):                         # share end points between neighbours
            segs[(i + 1) % n][1] = s[-1]
        for i, s in enumerate(segs):                         # snap near-axis lines
            if s[0] != 'L':
                continue
            p, q = s[1], s[2]
            ang = abs(math.degrees(math.atan2(q[1] - p[1], q[0] - p[0]))) % 180
            axis = 1 if min(ang, 180 - ang) < 2.5 else 0 if abs(ang - 90) < 2.5 else None
            if axis is None:
                continue
            m = (p[axis] + q[axis]) / 2
            for pt, nb in ((p, segs[i - 1]), (q, segs[(i + 1) % n])):
                delta = m - pt[axis]
                pt[axis] = m
                if nb[0] == 'C':                             # keep the neighbour's tangent at the moved point
                    ctrl = nb[3] if pt is nb[-1] else nb[2]
                    ctrl[axis] += delta
        d, cur = 'M' + f'{num(segs[0][1][0])} {num(segs[0][1][1])}', segs[0][1]
        for s in segs:
            end = s[-1]
            if s[0] == 'L':
                if num(end[1]) == num(cur[1]):
                    d += 'H' + num(end[0])
                elif num(end[0]) == num(cur[0]):
                    d += 'V' + num(end[1])
                else:
                    d += 'L' + f'{num(end[0])} {num(end[1])}'
            else:
                d += 'C' + ' '.join(f'{num(c[0])} {num(c[1])}' for c in s[2:])
            cur = end
        parts.append(d + 'Z')
    return ''.join(parts)


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit('Usage: python3 build-scfd-svg.py <scfd-master.png> <out-dir>')
    master, out = sys.argv[1:3]
    os.makedirs(out, exist_ok=True)
    ink, accent, letters = rounded(navy), rounded(green), lettering(master)
    # Symbol frame: the 1,024 mark. Lockup: the 718 x 168 horizontal logo (symbol 900 x 693 crop at 61,166 -> 200 x 154
    # at 0,7; lettering 1,264 x 384 -> 474 x 144 at 244,12).
    style = ('<style>.ink{fill:var(--scfd-ink,#23324F)}.accent{fill:var(--scfd-accent,#0D7350)}'
             '%s</style>')
    dark = '@media (prefers-color-scheme:dark){.ink{fill:var(--scfd-ink,#F5FCF9)}.accent{fill:var(--scfd-accent,#67E1AB)}}'
    sym = f'<path class="ink" d="{ink}"/><path class="accent" d="{accent}"/>'
    files = {
        'scfd-symbol.svg': f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024">{style % ""}'
                           f'<g id="symbol">{sym}</g></svg>\n',
        'favicon.svg': f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024">{style % dark}{sym}</svg>\n',
        'scfd-lockup.svg': f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 718 168">{style % ""}'
                           f'<g id="symbol" transform="translate(-13.556 -29.889) scale(.22222)">{sym}</g>'
                           f'<g id="lettering" transform="translate(244 12) scale(.375)">'
                           f'<path class="ink" fill-rule="evenodd" d="{letters}"/></g></svg>\n',
    }
    for name, body in files.items():
        open(f'{out}/{name}', 'w').write(body)
        print(name, len(body.encode()), 'bytes')
