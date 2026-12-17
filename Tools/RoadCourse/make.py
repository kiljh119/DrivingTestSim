"""course_a.py + OSM 자료 → Assets/BusLicenseSim/Resources/Road/course_a.bytes

쓰는 법: python -X utf8 make.py <OSM json 들이 있는 폴더>
  roads.json  도로(way[highway])      b.json  건물·땅 쓰임새·철도
  elev.npy    표고(없으면 AWS Terrain Tiles 에서 받는다)
  green.npy   4 m 칸의 풀·나무 구분(1125x1400, 0 포장 1 풀 2 나무. 없으면 지도의 녹지만 쓴다)
필요: numpy, scipy, shapely 2.1 이상
도로 중심선·건물 윤곽: (c) OpenStreetMap contributors, ODbL 1.0
"""
import sys, os, json, math, struct, io, urllib.request, heapq, collections, pickle
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
import shapely, shapely.affinity
from shapely.geometry import Polygon, MultiPolygon, LineString, Point, box
from shapely.ops import unary_union
import course_a as A

SRC = sys.argv[1]
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/BusLicenseSim/Resources/Road/course_a.bytes')
KX, KY = 111320 * math.cos(math.radians(37.277)), 110950.0
rng = np.random.default_rng(7)


# ───────── OSM ─────────
def load(f):
    d = json.load(open(os.path.join(SRC, f), encoding='utf-8'))['elements']
    return {e['id']: ((e['lon'] - A.LON0) * KX, (e['lat'] - A.LAT0) * KY) for e in d if e['type'] == 'node'}, d


N, D = load('roads.json')
WAYS = [e for e in D if e['type'] == 'way' and 'tags' in e]
BAD = ('footway', 'path', 'steps', 'cycleway', 'pedestrian', 'construction', 'track', 'corridor')
G = {}
for e in WAYS:
    t = e['tags']
    if t['highway'] in BAD: continue
    f = {'service': 3, 'residential': 1.5}.get(t['highway'], 1)
    for a, b in zip(e['nodes'], e['nodes'][1:]):
        L = math.dist(N[a], N[b])
        G.setdefault(a, []).append((b, L * f))
        if t.get('oneway') not in ('yes', '1'): G.setdefault(b, []).append((a, L * f))


def near(p): return min(G, key=lambda i: math.dist(N[i], p))


def route(a, b):
    a, b = near(a), near(b); dist = {a: 0}; P = {}; q = [(0, a)]
    while q:
        c, u = heapq.heappop(q)
        if u == b: break
        if c > dist[u]: continue
        for v, w in G.get(u, []):
            if c + w < dist.get(v, 1e18): dist[v] = c + w; P[v] = u; heapq.heappush(q, (c + w, v))
    o = [b]
    while o[-1] != a: o.append(P[o[-1]])
    return [N[i] for i in o[::-1]]


# ───────── 기준선 ─────────
class Ref:
    """부드럽게 다듬은 기준선. at(s, 옆거리) 로 좌표를 얻는다."""
    def __init__(self, pts, shift=0.0, step=.2):
        S = [0]
        for a, b in zip(pts, pts[1:]): S.append(S[-1] + math.dist(a, b))
        self.len = S[-1]; t = np.arange(0, self.len, step); p = np.array(pts); k = int(8 / step); g = np.ones(k) / k
        f = lambda v: np.convolve(np.pad(v, k // 2, 'edge'), g, 'same')[k // 2:][:len(t)]
        self.x, self.y = f(np.interp(t, S, p[:, 0])), f(np.interp(t, S, p[:, 1])); self.t = t + shift; self.j = np.arange(len(t))
        dx, dy = np.gradient(self.x), np.gradient(self.y); L = np.hypot(dx, dy); w = np.ones(41) / 41
        sm = lambda v: np.convolve(np.pad(v, 20, 'edge'), w, 'valid')
        dx, dy = sm(dx / L), sm(dy / L); L = np.hypot(dx, dy); self.dx, self.dy = dx / L, dy / L

    def at(self, t, o=0.0):
        t = np.asarray(t, float); x, y, dx, dy = (np.interp(t, self.t, v) for v in (self.x, self.y, self.dx, self.dy))
        ex = np.where(t > self.t[-1], t - self.t[-1], np.where(t < self.t[0], t - self.t[0], 0.))  # 끝 너머는 곧게
        return np.stack([x + dy * o + dx * ex, y - dx * o + dy * ex], -1)

    def dir(self, t): return np.array([np.interp(t, self.t, self.dx), np.interp(t, self.t, self.dy)])


REF = {}
for k, w in A.REF.items():
    if k == 'Y':  # 용구대로는 두 갈래로 나뉜 곳이 있어 길찾기 대신 적어 둔 가운데 선을 그대로 쓴다
        REF[k] = Ref(w, -math.dist(w[0], w[1]) - math.dist(w[1], w[2])); continue
    p = []
    for a, b in zip(w, w[1:]): p += route(a, b)[:-1]
    p.append(N[near(w[-1])])
    if k == 'E':  # 구갈사거리 쪽은 램프가 아니라 본선을 따라가게 바꾼다
        i = min(range(len(p)), key=lambda i: math.dist(p[i], (2364, -2256))); p = [(2306, -2318), (2331, -2287)] + p[i:]
        REF[k] = Ref(p, 49 - math.dist(p[0], p[1]) - math.dist(p[1], p[2]))
    else: REF[k] = Ref(p)


def tab(T, s):
    k = sorted(T); return np.array([np.interp(s, k, [T[q][i] for q in k]) for i in range(len(T[k[0]]))])


def block(r, s):
    for b in A.BLOCKS:
        if b[0] == r and b[1] - 1e-3 <= s <= b[2] + 1e-3: return b


def span(a, b, st): return np.linspace(a, b, max(1, int(round((b - a) / st))) + 1)


def band(r, s0, s1, f0, f1, st=4):
    t = span(s0, s1, st); L = [REF[r].at(s, f0(s)) for s in t]; R = [REF[r].at(s, f1(s)) for s in t]
    return Polygon(L + R[::-1]).buffer(0)


# ───────── 포장면 ─────────
EDGE = .45  # 길가장자리선에서 연석까지
corr = [band(r, a, b, lambda s: tab(B, s)[-1] - EDGE, lambda s: tab(F, s)[-1] + EDGE) for r, a, b, F, B, med in A.BLOCKS]
for x, y in zip(A.BLOCKS, A.BLOCKS[1:]):
    if x[0] != y[0] or (x[0] == 'J' and x[2] == 830): continue
    s = [x[2], y[1]]; lo = [tab(x[4], s[0])[-1], tab(y[4], s[1])[-1]]; hi = [tab(x[3], s[0])[-1], tab(y[3], s[1])[-1]]
    corr.append(band(x[0], s[0], s[1], lambda q: np.interp(q, s, lo) - EDGE, lambda q: np.interp(q, s, hi) + EDGE))
T = A.TUNNEL
tf = lambda s: tab(T['F'], s)[-1] + .55
tb = lambda s: tab(T['B'], s)[-1] - .55
corr.append(band('J', 830, 1505, lambda s: tab(T['SF'], s)[0] - EDGE, lambda s: tab(T['SF'], s)[-1] + EDGE))
corr.append(band('J', 830, 1505, lambda s: tab(T['SB'], s)[-1] - EDGE, lambda s: tab(T['SB'], s)[0] + EDGE))
corr.append(band('J', 1105, 1205, lambda s: tab(T['SB'], s)[-1], lambda s: tab(T['SF'], s)[-1]))  # 지하차도 위 교차로
corr.append(band('J', 830, 1505, tb, tf))
main = unary_union([c.buffer(.01) for c in corr])
WID = {'motorway': 11, 'trunk': 11, 'primary': 23, 'secondary': 17, 'tertiary': 11, 'residential': 7, 'unclassified': 6, 'service': 5, 'living_street': 6}
axis = unary_union([LineString(np.stack([r.x, r.y], 1)[::20]) for r in REF.values()])
own = axis.buffer(9)
side = []
for e in WAYS:
    t = e['tags']; h = t['highway']
    if h in BAD or len(e['nodes']) < 2 or t.get('tunnel') == 'yes' or t.get('name') == '강남대지하차도': continue
    l = LineString([N[i] for i in e['nodes']])
    if l.distance(axis) > 420: continue
    w = WID.get(h.replace('_link', ''), 6)
    if h.endswith('_link'): w = 7
    elif t.get('oneway') == 'yes': w = {'primary': 10.5, 'secondary': 8, 'tertiary': 7}.get(h, 4.5)
    if t.get('lanes') and h in ('primary', 'secondary'): w = 3.3 * int(t['lanes']) + 1.2
    if l.intersection(own).length > .6 * l.length or h.startswith('motorway'): continue  # 큰길 자신, 고속도로
    side.append(l.buffer(w / 2, cap_style='round' if h == 'service' else 'flat', join_style='round'))
for pts, no, ni, back in A.LEGS.values():
    if no < 2: continue
    for sg, n in ((-1, no), (1, ni)):  # 나가는 차로는 오른쪽
        l = LineString(pts); side.append(l.buffer(-sg * -1 * 0 + (n * 3.2 + .6) * (1 if sg > 0 else -1), single_sided=True))
# ───────── 표고 ─────────
X0, Y0, STEP, NX, NY = -900, -3500, 10.0, 560, 450


def elevation():
    from PIL import Image
    z = 14; n = 2 ** z; C = {}
    lo = A.LON0 + (X0 + STEP * np.arange(NX)) / KX; la = A.LAT0 + (Y0 + STEP * np.arange(NY)) / KY
    tx = (lo + 180) / 360 * n * 256 - .5; ty = (1 - np.arcsinh(np.tan(np.radians(la))) / math.pi) / 2 * n * 256 - .5

    def px(i, j):
        k = (i // 256, j // 256)
        if k not in C:
            u = f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{k[0]}/{k[1]}.png'
            a = np.asarray(Image.open(io.BytesIO(urllib.request.urlopen(u, timeout=40).read())).convert('RGB')).astype(float)
            C[k] = a[:, :, 0] * 256 + a[:, :, 1] + a[:, :, 2] / 256 - 32768
        return C[k][j % 256, i % 256]
    o = np.zeros((NY, NX))
    for j in range(NY):
        y = int(ty[j]); wy = ty[j] - y
        for i in range(NX):
            x = int(tx[i]); wx = tx[i] - x
            o[j, i] = (px(x, y) * (1 - wx) + px(x + 1, y) * wx) * (1 - wy) + (px(x, y + 1) * (1 - wx) + px(x + 1, y + 1) * wx) * wy
    return o


ef = os.path.join(SRC, 'elev.npy')
if not os.path.exists(ef): np.save(ef, elevation())
Z = np.load(ef); gx, gy = np.meshgrid(X0 + STEP * np.arange(NX), Y0 + STEP * np.arange(NY))
tp = np.concatenate([np.stack([r.x, r.y], 1)[::10] for r in REF.values()]); tree_axis = cKDTree(tp)
dd = tree_axis.query(np.stack([gx.ravel(), gy.ravel()], 1))[0].reshape(NY, NX)
w = np.clip((dd - 35) / 110, 0, 1); w = w * w * (3 - 2 * w)
H = gaussian_filter(Z, 8) * (1 - w) + gaussian_filter(Z, 2.2) * w - 60  # 길 근처는 넓게, 먼 산은 조금만 고르게


def Hz(p): p = np.asarray(p, float).reshape(-1, 2); return map_coordinates(H, [(p[:, 1] - Y0) / STEP, (p[:, 0] - X0) / STEP], order=1, mode='nearest')


for k, r in REF.items():
    z = Hz(np.stack([r.x, r.y], 1)[::100]); print('표고', k, np.round(z[::10], 1), '최대 기울기 %.1f%%' % (np.abs(np.diff(z)).max() * 5))

# ───────── 칠 ─────────
LAY = collections.defaultdict(list)  # 재질 -> 네 점(또는 세 점 + 겹친 점)


def quad(m, r, s0, s1, a0, a1, b0, b1): LAY[m].append(np.array([r.at(s0, a0), r.at(s0, a1), r.at(s1, b1), r.at(s1, b0)]))


def solid(m, r, f, s0, s1, w=.15, st=3.0):
    t = span(s0, s1, st)
    for a, b in zip(t, t[1:]): oa, ob = f(a), f(b); quad(m, r, a, b, oa - w / 2, oa + w / 2, ob - w / 2, ob + w / 2)


def dashed(m, r, f, s0, s1, on=3., off=5., w=.15):
    s = s0
    while s < s1 - .3:
        e = min(s + on, s1); oa, ob = f(s), f(e); quad(m, r, s, e, oa - w / 2, oa + w / 2, ob - w / 2, ob + w / 2); s += on + off


def lanelines(r, Tb, a, b, stop, sgn):
    """차로 사이의 흰 선. 정지선 앞 40 m 는 실선(진로변경 금지)."""
    R = REF[r]; n = len(Tb[min(Tb)]); W = lambda s, i: abs(tab(Tb, s)[i + 1] - tab(Tb, s)[i])
    for i in range(1, n - 1):
        f = lambda q, i=i: tab(Tb, q)[i]; run = None; S = list(np.arange(a, b, 2.0)) + [b]
        for q, s in enumerate(S):
            ok = W(s, i - 1) > 1.3 and W(s, i) > 1.3
            if ok and run is None: run = s
            if run is None or (ok and q < len(S) - 1): continue
            e = s if ok else S[q - 1]
            if stop is not None and abs((e if sgn > 0 else run) - stop) < 8 and e - run > 6:
                if sgn > 0: m = max(run, stop - 40); dashed('white', R, f, run, m); solid('white', R, f, m, e)
                else: m = min(e, stop + 40); dashed('white', R, f, m, e); solid('white', R, f, run, m)
            else: dashed('white', R, f, run, e)
            run = None
    solid('yellow', R, lambda q: tab(Tb, q)[n - 1], a, b)


def stopof(r, d, a, b):
    v = [s for q, e, s in A.STOPS if q == r and e == d and (abs(s - b) if d > 0 else abs(s - a)) < 6]; return v[0] if v else None


RAIL = []; POST = []
for r, a, b, F, B, med in A.BLOCKS:
    lanelines(r, F, a, b, stopof(r, 1, a, b), 1); lanelines(r, B, a, b, stopof(r, -1, a, b), -1)
    R = REF[r]; f0 = lambda s: tab(F, s)[0]; b0 = lambda s: tab(B, s)[0]; c = lambda s: (f0(s) + b0(s)) / 2; hw = lambda s: max((f0(s) - b0(s)) / 2 - .05, .14)
    ut = [u for u in A.UTURN if u[0] == r and a <= u[1] <= b]; cut = [a] + [x for u in ut for x in u[1:]] + [b]
    for s0, s1 in zip(cut[::2], cut[1::2]):
        if s1 - s0 > 1: solid('yellow', R, lambda s: c(s) + hw(s), s0, s1); solid('yellow', R, lambda s: c(s) - hw(s), s0, s1)
    for u in ut: dashed('white', R, c, u[1], u[2], .6, .6, .25)
    for s0, s1, k in med:
        if k == 'hatch':
            s = s0
            while s < s1:
                g = f0(s) - b0(s)
                if g > 1.0: p0, p1, d = R.at(s, b0(s) + .12), R.at(s + .9 * g, f0(s) - .12), R.dir(s) * .5; LAY['yellow'].append(np.array([p0, p1, p1 + d, p0 + d]))
                s += 2.2
            POST += [R.at(s, c(s)) for s in np.arange(s0, s1, 4.0) if f0(s) - b0(s) > 1.0]
        elif k == 'post': POST += [R.at(s, c(s)) for s in np.arange(s0, s1, 2.5)]
        else: RAIL.append(np.array([R.at(s, c(s)) for s in span(s0, s1, 4)]))
J = REF['J']
for Tb, d in ((T['F'], 1), (T['B'], -1)):  # 지하차도 안
    n = len(Tb[830])
    for i in range(1, n - 1): dashed('whiteT', J, lambda s: tab(Tb, s)[i], 830, 1505)
    solid('yellowT', J, lambda s: tab(Tb, s)[0] + d * .1, 830, 1505); solid('yellowT' if d > 0 else 'whiteT', J, lambda s: tab(Tb, s)[-1], 830, 1505)  # 동쪽으로 가는 굴은 벽 쪽 가장자리선도 노란색(로드뷰 2026-07)
RAILT = np.array([J.at(s, (tab(T['F'], s)[0] + tab(T['B'], s)[0]) / 2) for s in span(830, 1505, 4)])
for a, b in ((830, 1108), (1204, 1505)):  # 지하차도 옆 지상 차로
    dashed('white', J, lambda s: tab(T['SF'], s)[1], a, b)
    for m, k, i in (('yellow', 'SF', 2), ('white', 'SF', 0), ('yellow', 'SB', 1), ('white', 'SB', 0)): solid(m, J, lambda s: tab(T[k], s)[i], a, b)
for r, s0, s1, o0, o1 in A.RED:
    t = span(s0, s1, 4)
    for x, y in zip(t, t[1:]): quad('red', REF[r], x, y, o0, o1, o0, o1)


def edges(r, s):
    out = sorted((b[q], tab(b[4], b[q])[-1], tab(b[3], b[q])[-1]) for b in A.BLOCKS if b[0] == r for q in (1, 2)); k = [o[0] for o in out]
    return np.interp(s, k, [o[1] for o in out]), np.interp(s, k, [o[2] for o in out])


CW = []
for r, s0, s1 in A.CROSS:
    R = REF[r]; l, h = edges(r, (s0 + s1) / 2); m = (s0 + s1) / 2
    for a, b in ([(s0, s1)] if s1 - s0 < 7.5 else [(s0, m - .25), (m + .25, s1)]):
        o = l + .2
        while o < h - .3: quad('white', R, a, b, o, o + .45, o, o + .45); o += .9
    CW.append((r, s0, np.array([R.at(s0, l - .3), R.at(s0, h + .3), R.at(s1, h + .3), R.at(s1, l - .3)])))


def arrow(R, q, c, d, k):
    P0 = R.at(q, c); dr = R.dir(q) * d; rt = np.array([dr[1], -dr[0]])
    def poly(*p): p = list(p) + [p[-1]] * (4 - len(p)); LAY['white'].append(np.array([P0 + rt * x + dr * y for x, y in p]))
    if k == 'U':
        poly((.45, -2.5), (.62, -2.5), (.62, 1.2), (.45, 1.2)); poly((-.5, 1.1), (.62, 1.1), (.62, 1.45), (-.5, 1.45)); poly((-.5, -.2), (-.33, -.2), (-.33, 1.2), (-.5, 1.2)); poly((-.85, -.2), (.02, -.2), (-.415, -1.7)); return
    x0 = 0. if 'S' in k or 'U' in k else .45 if k[0] == 'L' else -.45
    poly((x0 - .1, -2.5), (x0 + .1, -2.5), (x0 + .1, .9), (x0 - .1, .9))
    if 'S' in k: poly((x0 - .38, .9), (x0 + .38, .9), (x0, 2.6))
    for c2, sg in (('L', -1), ('R', 1)):
        if c2 not in k: continue
        y = -.6 if 'S' in k else .55
        poly((x0, y), (x0 + sg * .6, y + .25), (x0 + sg * .6, y + .55), (x0, y + .35)); poly((x0 + sg * .55, y - .2), (x0 + sg * 1.35, y + .42), (x0 + sg * .55, y + 1.02))


STOP = []
for r, d, s in A.STOPS:
    R = REF[r]; b = block(r, s) or block(r, s - 6 * d); Tb = b[3] if d > 0 else b[4]; v = tab(Tb, min(max(s, b[1]), b[2])); lo, hi = min(v[0], v[-1]) + .1, max(v[0], v[-1]) - .1
    quad('white', R, s - .25, s + .25, lo, hi, lo, hi); STOP.append(((r, d, s), R.at(s, v[0]), R.at(s, v[-1])))
    for i, k in zip([i for i in range(len(v) - 1) if abs(v[i + 1] - v[i]) > 2.2], A.ARROWS.get((r, d, s), [])):
        for back in (9, 42):
            q = s - d * back
            if not b[1] <= q <= b[2]: continue
            u = tab(Tb, q)
            if abs(u[i + 1] - u[i]) > 2.4: arrow(R, q, (u[i] + u[i + 1]) / 2, d, k)
    if any(c[0] == r and 0 < ((c[1] + c[2]) / 2 - s) * d < 24 for c in A.CROSS):  # 횡단보도 예고 마름모
        for back in (56, 70):
            q = s - d * back
            if not b[1] + 3 < q < b[2] - 3: continue
            u = tab(Tb, q)
            for i in range(len(u) - 1):
                if abs(u[i + 1] - u[i]) < 2.6: continue
                c0 = (u[i] + u[i + 1]) / 2; P = [R.at(q, c0 - .75), R.at(q + 2.5, c0), R.at(q, c0 + .75), R.at(q - 2.5, c0)]; Q = [R.at(q, c0 - .55), R.at(q + 1.85, c0), R.at(q, c0 + .55), R.at(q - 1.85, c0)]
                for j in range(4): LAY['white'].append(np.array([P[j], P[(j + 1) % 4], Q[(j + 1) % 4], Q[j]]))

# ───────── 바깥 길 ─────────
LEG = {}
for k, (pts, no, ni, back) in A.LEGS.items():
    R = Ref(pts); L = R.len - .5; LEG[k] = (R, no, ni, back, L)
    if no > 1:
        for o in (-.14, .14): solid('yellow', R, lambda s: o, back, L)
        for n, sg in ((no, 1), (ni, -1)):
            for i in range(1, n): dashed('white', R, lambda s: sg * (i * 3.2 + .1), back, L)
    else: solid('yellow', R, lambda s: 0., back, L)
    quad('white', R, back - .25, back + .25, -ni * 3.2, -.1, -ni * 3.2, -.1)
    if back > 9:
        o = -ni * 3.2
        while o < no * 3.2: quad('white', R, back - 6.5, back - 2, o, o + .45, o, o + .45); o += .9
    STOP.append((k, R.at(back, -.1), R.at(back, -ni * 3.2)))

# ───────── 차로 연결망 ─────────
LANES = []; KEY = {}


def addlane(key, pts, dz=None, **kw):
    l = dict(p=np.array(pts), dz=np.zeros(len(pts)) if dz is None else np.array(dz), left=-1, right=-1, next=[], stop=-1, limit=50, road='', junc=0, u0=0., st=4., end=True, begin=True, turn='S', leg=0); l.update(kw)
    KEY[key] = len(LANES); LANES.append(l); return KEY[key]


def depth(s):
    f = lambda q: T['depth'] * np.interp(q, [T['s0'] + 8, T['deep0'], T['deep1'], T['s1'] - 22], [0, 1, 1, 0]); return float(np.mean(f(s + np.linspace(-14, 14, 15))))


def blocklanes(r, a, b, Tb, d, tag, dep=False, sp=50):
    """한 구간의 차로들. 폭이 2.5 m 넘는 곳만 차로로 본다. u0 = 구간 시작에서 차로 시작까지의 거리."""
    n = len(Tb[min(Tb)]) - 1; t = span(a, b, 4.0); tt = t if d > 0 else t[::-1]; ids = []; st = (b - a) / (len(t) - 1)
    for i in range(n):
        ok = [abs(tab(Tb, s)[i + 1] - tab(Tb, s)[i]) > 2.5 for s in tt]; best = (0, -1); j = 0
        while j < len(ok):
            e = j
            while e < len(ok) and ok[e]: e += 1
            if e == len(ok) and e - j >= 6 or best[1] < len(ok) - 1 and e - 1 - j > best[1] - best[0]: best = (j, e - 1)  # 교차로까지 이어지는 쪽을 먼저
            j = e + 1
        if best[1] - best[0] < 2: ids.append(-1); continue
        ss = tt[best[0]:best[1] + 1]; p = [REF[r].at(s, tab(Tb, s)[i:i + 2].mean()) for s in ss]
        ids.append(addlane((tag, i), p, [-depth(s) for s in ss] if dep else None, limit=sp, road=A.NAMES[r], u0=best[0] * st, st=st, begin=best[0] == 0, end=best[1] == len(tt) - 1))
    for i, k in enumerate(ids):
        if k >= 0:
            if i > 0: LANES[k]['left'] = ids[i - 1]
            if i < n - 1: LANES[k]['right'] = ids[i + 1]
    return ids


BL = {}
for r, a, b, F, B, med in A.BLOCKS:
    BL[(r, 1, a)] = BL[(r, 1, b)] = blocklanes(r, a, b, F, 1, (r, 1, a), sp=A.LIMIT[r]); BL[(r, -1, a)] = BL[(r, -1, b)] = blocklanes(r, a, b, B, -1, (r, -1, a), sp=A.LIMIT[r])
TF = blocklanes('J', 830, 1505, T['F'], 1, ('T', 1), True, A.LIMIT['J']); TB = blocklanes('J', 830, 1505, T['B'], -1, ('T', -1), True, A.LIMIT['J']); SF = blocklanes('J', 830, 1505, T['SF'], 1, ('S', 1))


def findb(r, d, s): return BL[min((k for k in BL if k[0] == r and k[1] == d), key=lambda k: abs(k[2] - s))]


LEGL = {}
for k, (R, no, ni, back, L) in LEG.items():
    t = span(back, L, 4.0)
    for inc, n in ((0, no), (1, ni)):
        o = lambda i: ((i + .5) * 3.2 + .1) * (-1 if inc else 1)
        ids = LEGL[(k, inc)] = [addlane((k, inc, i), [R.at(s, o(i)) for s in (t[::-1] if inc else t)], limit=50 if n > 1 else 30, st=(L - back) / (len(t) - 1), leg=1) for i in range(n)]
        for a, b in zip(ids, ids[1:]): LANES[a]['right'] = b; LANES[b]['left'] = a


def unit(v): return v / np.hypot(*v)


def bez(p0, d0, p1, d1, st=2.0):
    L = math.dist(p0, p1); c = float(np.dot(d0, d1)); h = L * (.36 if c > .3 else .40 if c > -.5 else .80); a, b = p0 + d0 * h, p1 - d1 * h
    t = np.linspace(0, 1, 41)[:, None]; q = (1 - t) ** 3 * p0 + 3 * t * (1 - t) ** 2 * a + 3 * t * t * (1 - t) * b + t ** 3 * p1
    s = np.r_[0, np.cumsum(np.hypot(*np.diff(q, axis=0).T))]; n = max(2, int(round(s[-1] / st))); u = np.linspace(0, s[-1], n + 1)
    return np.stack([np.interp(u, s, q[:, 0]), np.interp(u, s, q[:, 1])], 1), s[-1] / n


def link(a, b, kind, ia=None, ib=0):
    if a < 0 or b < 0: return None
    P, Q = LANES[a], LANES[b]; i = len(P['p']) - 1 if ia is None else ia; d0, d1 = unit(P['p'][i] - P['p'][i - 1]), unit(Q['p'][ib + 1] - Q['p'][ib])
    if math.dist(P['p'][i], Q['p'][ib]) < 1.5: P['next'].append((b, kind, i, ib)); return b
    p, st = bez(P['p'][i], d0, Q['p'][ib], d1, 1.0 if kind == 'U' else 2.0)
    lim = min(P['limit'], Q['limit']) if kind == 'S' else 13 if kind == 'U' else 18 if kind == 'R' else 40 if np.dot(d0, d1) > .5 else 28
    k = addlane(('c', a, b), p, np.linspace(P['dz'][i], Q['dz'][ib], len(p)), limit=lim, st=st, junc=1, road=Q['road'], turn=kind)
    P['next'].append((k, kind, i, 0)); LANES[k]['next'].append((b, 'S', len(p) - 1, ib)); return k


def through(src, dst):
    """교차로를 곧게 건너는 연결: 차로 수가 달라도 순서를 지키며 가장 덜 꺾이게."""
    S = [k for k in src if k >= 0 and LANES[k]['end']]; E = [k for k in dst if k >= 0 and LANES[k]['begin']]
    d = unit(LANES[S[0]]['p'][-1] - LANES[S[0]]['p'][-2]); nrm = np.array([d[1], -d[0]]); o = lambda k, e: float(np.dot(LANES[k]['p'][e], nrm)); best = None
    for sh in range(1 - len(S), len(E)):
        pr = [(i, i + sh) for i in range(len(S)) if 0 <= i + sh < len(E)]
        if len(pr) < min(len(S), len(E)): continue
        c = sum(abs(o(S[i], -1) - o(E[j], 0)) for i, j in pr) / len(pr)
        if best is None or c < best[0]: best = (c, pr)
    for i, j in best[1]: link(S[i], E[j], 'S')


ARW = {}
for (r, d, s), v in A.ARROWS.items(): ARW.update(zip([k for k in findb(r, d, s) if k >= 0 and LANES[k]['end']], v))
for x, y in zip(A.BLOCKS, A.BLOCKS[1:]):
    r = x[0]
    if r != y[0]: continue
    if r == 'J' and x[2] == 830:
        f0, f1, b1, b0 = BL[(r, 1, 830)], BL[(r, 1, 1505)], BL[(r, -1, 1505)], BL[(r, -1, 830)]
        for p, q in ((f0[:2], TF), (f0[3:5], SF), (TF, f1[1:3]), (SF, f1[3:5]), (b1[:3], TB), (TB, b0[1:4])):
            for a, b in zip(p, q): link(a, b, 'S')
        continue
    through([k for k in BL[(r, 1, x[2])] if 'S' in ARW.get(k, 'S')], BL[(r, 1, y[1])]); through([k for k in BL[(r, -1, y[1])] if 'S' in ARW.get(k, 'S')], BL[(r, -1, x[2])])
for a, la, b, lb, kind in A.TURNS:
    sa = LEGL[(a, 1)] if isinstance(a, str) else findb(*a); sb = LEGL[(b, 0)] if isinstance(b, str) else findb(*b)
    for i, j in zip(la, lb):
        if i >= len(sa) or j >= len(sb) or sa[i] < 0 or sb[j] < 0: print('!! 회전 차로 없음', a, i, b, j); continue
        if kind == 'U':
            ix = lambda k, q: int(np.argmin(np.hypot(*(LANES[k]['p'] - REF[q[0]].at(q[2])).T))); link(sa[i], sb[j], 'U', ix(sa[i], a), ix(sb[j], b))
        else: link(sa[i], sb[j], kind)
# 노면 색깔 유도선: 들어오는 차로 끝 30 m + 교차로 안 연결 차로 가운데에 45 cm 띠
for a, la, b, lb, col in A.GUIDE:
    sa = LEGL[(a, 1)] if isinstance(a, str) else findb(*a); sb = LEGL[(b, 0)] if isinstance(b, str) else findb(*b)
    for i, j in zip(la, lb):
        if ('c', sa[i], sb[j]) not in KEY: print('!! 유도선 차로 없음', a, i, b, j); continue
        P = np.asarray(LANES[sa[i]]['p'])[:, :2]; d = np.r_[0, np.cumsum(np.hypot(*np.diff(P, axis=0).T))]; P = P[d >= d[-1] - 30]
        P = np.vstack([P, np.asarray(LANES[KEY[('c', sa[i], sb[j])]]['p'])[:, :2]])
        for p0, p1 in zip(P, P[1:]):
            t = p1 - p0; L = np.hypot(*t)
            if L < .05: continue
            n = np.array([t[1], -t[0]]) / L * .225; LAY[col].append(np.array([p0 - n, p0 + n, p1 + n, p1 - n]))
# 작은 길로 드나드는 차로. 신호등 없이 양보하며 움직인다(stop = -2)
for n, (r, s, wid) in enumerate(A.SIDES):
    pts = LineString([N[i] for i in next(e for e in WAYS if e['id'] == wid)['nodes']]); R = REF[r]; best = None
    for sg in (1, -1):  # 길이 어느 쪽에 있나
        l, h = edges(r, s); e = h if sg > 0 else -l; ln = LineString([R.at(s, sg * (e + 3)), R.at(s, sg * (e + 60))]); q = pts.intersection(ln.buffer(22))
        if not q.is_empty and (best is None or q.length > best[0]): best = (q.length, sg, e)
    if best is None: print('!! 작은 길을 못 찾음', r, s, wid); continue
    _, sg, e = best; q = [R.at(s, sg * (e + 1))]; far = [np.array(p) for p in pts.segmentize(6).coords]; far = [p for p in far if 8 < np.dot(p - R.at(s), (R.at(s, sg) - R.at(s))) - e < 45 and abs(np.dot(p - R.at(s), R.dir(s))) < 30]
    if not far: print('!! 작은 길이 짧음', r, s, wid); continue
    f0 = min(far, key=lambda p: math.dist(p, q[0])); f1 = max(far, key=lambda p: math.dist(p, q[0])); q0 = f0 - unit(f1 - f0) * 4 if math.dist(f0, f1) > 10 else f0; dr = unit(f1 - f0) if math.dist(f0, f1) > 10 else R.at(0 + s, sg) - R.at(s)
    Q = Ref([tuple(q0 + dr * t) for t in (0, 15, 30, 48)]); t = span(0, 46, 4.0); oi = [addlane(('side', n, inc), [Q.at(u, -1.6 if inc else 1.6) for u in (t[::-1] if inc else t)], limit=30, st=46 / (len(t) - 1), leg=1, stop=-2 if inc else -1) for inc in (0, 1)]
    solid('yellow', Q, lambda u: 0., 3, 44)
    for d in (1, -1):
        bl = [b for b in A.BLOCKS if b[0] == r and (b[2] <= s + 4 if d > 0 else b[1] >= s - 4)]; mid = block(r, s)
        if mid: src = dst = BL[(r, d, mid[1])]; ix = lambda k, o: int(np.argmin(np.hypot(*(LANES[k]['p'] - R.at(s + d * o)).T)))
        else:
            b0 = max(bl, key=lambda b: b[2]) if d > 0 else min(bl, key=lambda b: b[1]); src = BL[(r, d, b0[1])]; nx = [b for b in A.BLOCKS if b[0] == r and (b[1] >= s - 4 if d > 0 else b[2] <= s + 4)]; b1 = min(nx, key=lambda b: b[1]) if d > 0 else max(nx, key=lambda b: b[2]); dst = BL[(r, d, b1[1])]
        sl = [k for k in src if k >= 0 and (mid or LANES[k]['end'])]; dl = [k for k in dst if k >= 0 and (mid or LANES[k]['begin'])]
        if sg == d:
            k = sl[-1]; link(k, oi[0], 'R', ix(k, -11) if mid else None); k = dl[-1]; link(oi[1], k, 'R', None, ix(k, 11) if mid else 0)
        elif not mid and 'L' in ARW.get(sl[0], 'S'): link(sl[0], oi[0], 'L')
dead = [(l['road'], *map(int, l['p'][-1]), ARW.get(i)) for i, l in enumerate(LANES) if l['end'] and not l['next'] and not l['leg']]
print('막다른 차로', dead)

turns = unary_union([LineString(l['p'][:, :2]).buffer(2.4 if l['turn'] != 'U' else 1.2) for l in LANES if l['junc']])
side += [Polygon(p).buffer(0) for p in getattr(A, 'YARD', [])]
side.append(LineString([(55, -87), (33, -78), (18, -72), (4, -67), (-12, -61)]).buffer(5.5)); side.append(LineString(A.LEGS['start'][0]).buffer(3.9))  # 정문 앞길과 정문 통로
pave = unary_union([main, turns] + side)
pave = pave.buffer(5.5).buffer(-5.501).buffer(0).buffer(-.4).buffer(.4)  # 모퉁이를 둥글게
openT = band('J', T['wall0'], T['cover'][0], tb, tf).union(band('J', T['cover'][1], T['wall1'], tb, tf))  # 위가 트인 지하차도
isl = [band('J', T['cover'][0] + 1, 1104, lambda s: tb(s) + .6, lambda s: tf(s) - .3), band('J', 1206, T['cover'][1] - 1, lambda s: tb(s) + .6, lambda s: tf(s) - .3)]
pave = pave.difference(openT).difference(unary_union(isl)).intersection(axis.buffer(420))
gs = [Polygon(g.exterior, [h for h in g.interiors if Polygon(h).area > 60]) for g in getattr(pave, 'geoms', [pave]) if g.area > 30]
pave = MultiPolygon(gs).buffer(0).simplify(.06)
print('포장면', round(pave.area), 'm2')

# ───────── 건물·땅 ─────────
NB, DB = load('b.json'); bl = []; green = []; rails = []
for e in DB:
    t = e.get('tags') or {}
    if e['type'] != 'way' or len(e['nodes']) < 2: continue
    p = [NB[i] for i in e['nodes'] if i in NB]
    if 'building' in t and len(p) > 3:
        g = Polygon(p).buffer(0)
        if g.geom_type == 'Polygon' and g.area >= 15: bl.append((g, t, e['id']))
    elif t.get('landuse') in ('grass', 'forest', 'village_green', 'cemetery', 'flowerbed') or t.get('natural') == 'wood' or t.get('leisure') in ('park', 'garden'):
        if len(p) > 3: green.append(Polygon(p).buffer(0))
    elif t.get('railway') in ('light_rail', 'rail'): rails.append((LineString(p), t))
# 지도(OSM)에 빠진 건물: 위성사진을 보고 윤곽을 땄다(course_a.py TRACED: 가운데 x, y, 동서 길이, 남북 길이, 회전°, 태그)
for i, (cx, cy, L, Wd, ang, tg) in enumerate(getattr(A, 'TRACED', [])):
    tg = dict(tg); sp = tg.pop('spec', None); oid = 9_000_000_000 + i
    g = shapely.affinity.rotate(box(cx - L / 2, cy - Wd / 2, cx + L / 2, cy + Wd / 2), ang, origin=(cx, cy))
    if sp: A.REAL[oid] = dict(spec=sp)
    bl.append((g, tg, oid))


def num(v):
    try: return float(str(v).split()[0].replace('m', ''))
    except Exception: return None


apt = [(g.centroid, num(t['building:levels'])) for g, t, _ in bl if t['building'] in ('apartments', 'residential') and num(t.get('building:levels'))]
aptT = cKDTree([(c.x, c.y) for c, _ in apt])
BUILD = []; BID = []; CITY = []; solid2 = main.union(pave.buffer(.5)); mainB = main.buffer(2.6)
KINDS = dict(alu=10, stone=11, glassblue=12, white=13, plaster=14, brick=15)
for g, t, oid in bl:
    ov = getattr(A, 'REAL', {}).get(oid)
    if ov and 'shift' in ov: g = shapely.affinity.translate(g, *ov['shift'])
    if ov and 'poly' in ov: g = shapely.geometry.polygon.orient(Polygon(ov['poly']), 1.0)  # 위성사진에서 다시 딴 윤곽
    d = g.distance(axis); k = t['building']; lv = num(t.get('building:levels')); h = num(t.get('height')); nm = t.get('name') or ''
    if ov:  # 로드뷰로 확인한 건물
        if 'spec' in ov:  # 로드뷰를 보고 적은 생김새로 Blender 가 따로 짓는 건물
            pg = shapely.geometry.polygon.orient(Polygon(g.exterior).simplify(.2), 1.0); CITY.append(dict(id=oid, p=[list(map(float, c)) for c in pg.exterior.coords[:-1]], **ov['spec']))
            BID.append(oid); sp = ov['spec']; fh = sp.get('fh', 3.3); BUILD.append((pg, 98, int(sp.get('lv', 3)), float(sp.get('gh', 4.2 if sp.get('shop') else fh) + (sp.get('lv', 3) - 1) * fh), '#b%d' % oid)); continue
        if 'model' in ov: BID.append(oid); BUILD.append((Polygon(g.exterior).simplify(.25), 99, int(ov.get('lv', 3)), float(ov.get('h', 12)), '#%s|%.3f|%.3f' % (ov['model'], *ov['face']))); continue
        lv = ov.get('lv', lv or 3); st = KINDS[ov['kind']] + (100 if ov.get('shop') else 0); h = ov.get('h', lv * 3.6 + .6 + (.9 if ov.get('shop') else 0))
        BID.append(oid); BUILD.append((Polygon(g.exterior).simplify(.25), st, int(lv), float(h), nm)); continue
    if k in ('apartments', 'residential') or (k == 'yes' and lv and lv >= 10): st = 0
    elif k in ('house', 'detached'): st = 3
    elif k in ('industrial', 'warehouse', 'garage', 'shed', 'roof'): st = 4
    elif k in ('school', 'university', 'public', 'hospital', 'kindergarten', 'church', 'civic'): st = 5
    else: st = 1 if rng.random() < .5 else 2
    if k == 'train_station' or nm.endswith('역'): st = 6
    if lv is None and h: lv = max(1, round(h / (2.85 if st == 0 else 3.6)))
    if lv is None:
        if st == 0: dd, i = aptT.query((g.centroid.x, g.centroid.y)); lv = apt[i][1] if dd < 400 else 15
        elif st == 3: lv = 2
        elif st == 4: lv = 1 if g.area < 900 else 2
        elif st == 5: lv = 4
        elif st == 6: lv = 3
        else: lv = 2 if g.area < 150 else 3 + int(rng.integers(0, 3))
    if h is None: h = lv * (2.85 if st == 0 else 3.0 if st == 3 else 5.5 if st == 4 else 3.7) + (1.2 if st == 0 else .6)
    if d > 420 and not (h > 30 and d < 1100): continue
    if d < 60:
        if g.intersection(solid2).area > .25 * g.area: continue
        if g.intersects(mainB):
            g = g.difference(mainB)
            if g.geom_type == 'MultiPolygon': g = max(g.geoms, key=lambda x: x.area)
            if g.is_empty or g.area < 12: continue
    BID.append(oid); BUILD.append((Polygon(g.exterior).simplify(.25), st, int(lv), float(h), nm))
json.dump(CITY, open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Models/city_a.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=0)
print('건물', len(BUILD), collections.Counter(b[1] for b in BUILD))


# ───────── 신호 ─────────
APP = {}
for nm, ph in A.SIGNALS.items():
    for _, m, _ in ph:
        for k in m: APP.setdefault(k, len(APP))
for k, i in APP.items():
    for l in (LEGL[(k, 1)] if isinstance(k, str) else findb(*k)):
        if l >= 0 and LANES[l]['end']: LANES[l]['stop'] = i
STOPD = {k: (a, b) for k, a, b in STOP}
CWI = {(r, s0): i for i, (r, s0, p) in enumerate(CW)}


# ───────── 시험 경로 ─────────
def laneat(r, d, s, l):
    b = block(r, s)
    if b is None: raise SystemExit(f'구간 밖: {r} {s}')
    return REF[r].at(s, tab(b[3] if d > 0 else b[4], s)[l:l + 2].mean())


def routeline(begin='start', ROUTE=A.ROUTE, end=None):
    out = []; tag = []
    def add(p, dz, n):
        for q, z in zip(p, dz): out.append((q[0], q[1], z)); tag.append(n)
    if begin == 'start':
        s0 = LANES[LEGL[('start', 1)][0]]; add(s0['p'], s0['dz'], 0); r, d, ks = ROUTE[0]; e = s0['p']; p, _ = bez(e[-1], unit(e[-1] - e[-2]), laneat(r, d, *ks[0]), REF[r].dir(ks[0][0]) * d); add(p, np.zeros(len(p)), 0)
    for n, (r, d, ks) in enumerate(ROUTE):
        if n:
            q, e, kq = ROUTE[n - 1]; p, _ = bez(laneat(q, e, *kq[-1]), REF[q].dir(kq[-1][0]) * e, laneat(r, d, *ks[0]), REF[r].dir(ks[0][0]) * d); add(p, np.zeros(len(p)), n)
        for (s0, l0), (s1, l1) in zip(ks, ks[1:]):
            b0, b1 = block(r, s0), block(r, s1)
            if b0 is None or b1 is None: raise SystemExit(f'구간 밖: {r} {s0} {s1}')
            for s in span(min(s0, s1), max(s0, s1), 2.0)[::d]:
                i = 3 if d > 0 else 4; dz = 0.
                if r == 'J' and 830 < s < 1505: o = tab(T['F'] if d > 0 else T['B'], s)[1:3].mean(); dz = -depth(s)
                elif b0 is b1:
                    f = np.clip((np.clip((s - s0) / (s1 - s0), 0, 1) - .2) / .6, 0, 1) if l0 != l1 else 0.; f = f * f * (3 - 2 * f); v = tab(b0[i], s); o = v[l0:l0 + 2].mean() * (1 - f) + v[l1:l1 + 2].mean() * f
                else: f = (s - s0) / (s1 - s0); o = tab(b0[i], s0)[l0:l0 + 2].mean() * (1 - f) + tab(b1[i], s1)[l1:l1 + 2].mean() * f
                add([REF[r].at(s, o)], [dz], n)
    if end == 'start':  # 시험장 사거리를 건너 정문으로 들어간다
        q, e, kq = ROUTE[-1]; s1 = LANES[LEGL[('start', 0)][0]]; f = s1['p']; p, _ = bez(laneat(q, e, *kq[-1]), REF[q].dir(kq[-1][0]) * e, f[0], unit(f[1] - f[0])); add(p, np.zeros(len(p)), len(ROUTE)); add(f, s1['dz'], len(ROUTE))
    p = np.array(out); keep = [0]
    for i in range(1, len(p)):
        if math.dist(p[i][:2], p[keep[-1]][:2]) > .8: keep.append(i)
    return p[keep], np.array(tag)[keep]


RT, RTAG = routeline(); print('시험 경로 %.0f m' % np.hypot(*np.diff(RT[:, :2], axis=0).T).sum())
FIN = REF[A.FINISH[0]].at(A.FINISH[2], -15)
COURSE = {}
# 코스 위를 지나가는 다리(고속도로·고가차로·보행 육교): 다리 구간만 상판으로 세운다
BRG = []
for e in WAYS:
    t = e['tags']; h = t['highway']
    if t.get('bridge') != 'yes' or t.get('name') in A.NAMES.values() or t.get('name') in ('강남대지하차도', '신갈제1고가도로'): continue  # 신갈제1고가도로는 FLYOVERS 로 따로 짓는다
    if h not in ('motorway', 'motorway_link', 'trunk', 'trunk_link', 'primary', 'primary_link', 'secondary', 'footway'): continue
    l = LineString([N[i] for i in e['nodes']])
    if l.distance(axis) > 15 or (h != 'footway' and l.intersection(own).length > .5 * l.length): continue  # 육교는 길을 가로지르니 이 검사에서 뺀다
    w = {'motorway': 3.5 * int(t.get('lanes', 3)) + 3, 'footway': 3.4}.get(h, 9.5 if h.endswith('_link') else 3.4 * int(t.get('lanes', 2)) + 2.5)
    BRG.append((np.array(l.coords), w, 6.2 if h == 'footway' else 7.6))
print('다리', len(BRG))
for k, (b0, rt, e0) in A.COURSES.items():
    c, ct = routeline(b0, rt, e0); fin = c[-6, :2] if e0 == 'start' else REF[e0[0]].at(e0[2], -15)
    COURSE[k] = (c, ct, fin); print('코스', k, '%.0f m' % np.hypot(*np.diff(c[:, :2], axis=0).T).sum())


# ───────── 면 나누기 ─────────
def cells(poly, size):
    """격자 칸으로 잘라 삼각형으로(높낮이를 따라가게)."""
    x0, y0, x1, y1 = poly.bounds; shapely.prepare(poly); out = []
    bx = np.array([box(i * size, j * size, (i + 1) * size, (j + 1) * size) for i in range(math.floor(x0 / size), math.ceil(x1 / size)) for j in range(math.floor(y0 / size), math.ceil(y1 / size))])
    inside = shapely.contains_properly(poly, bx); hit = shapely.intersects(poly, bx) & ~inside
    for b in bx[inside]: a, c, d, e = b.bounds; q = np.array([(a, c), (d, c), (d, e), (a, e)]); out += [q[[0, 1, 2]], q[[0, 2, 3]]]
    for b in shapely.intersection(poly, bx[hit]):
        for g in getattr(b, 'geoms', [b]):
            if g.geom_type != 'Polygon' or g.area < 1e-3: continue
            for tr in shapely.constrained_delaunay_triangles(g).geoms: out.append(np.array(tr.exterior.coords)[:3, :2])
    return out


inner = band('J', 826, 1509, lambda s: tab(T['SB'], s)[0] + .4, lambda s: tab(T['SF'], s)[0] - .4)
walk = pave.buffer(3.0).difference(pave).difference(inner).intersection(axis.buffer(330))
gnd = axis.buffer(420).difference(pave).difference(walk).difference(openT.buffer(.35))
gm = os.path.join(SRC, 'green.npy'); gmap = np.load(gm) if os.path.exists(gm) else None  # 4 m 칸: 0 포장·건물, 1 풀, 2 나무
gat = lambda p: gmap[np.clip(((p[..., 1] - Y0) / 4).astype(int), 0, gmap.shape[0] - 1), np.clip(((p[..., 0] - X0) / 4).astype(int), 0, gmap.shape[1] - 1)]
cell = np.stack(np.meshgrid(*[(np.arange(5) - 2) * 2.4] * 2), -1).reshape(-1, 2)
TRI = {'road': cells(pave, 10), 'walk': cells(walk, 10), 'ground': [], 'lot': [], 'far': cells(box(X0 + 1, Y0 + 1, X0 + STEP * (NX - 1) - 1, Y0 + STEP * (NY - 1) - 1).difference(axis.buffer(419)), 50)}
# 상가·공공건물 둘레 14 m 는 실제로 거의 포장(주차장·앞마당)이라, 위성에서 아주 푸른 곳만 풀로 둔다
shop_area = unary_union([b[0].buffer(14) for b in BUILD if b[1] not in (0, 3)]); shapely.prepare(shop_area)
for t in cells(gnd, 10):
    c = (np.floor(t.mean(0) / 10) + .5) * 10; gr = 1.0 if gmap is None else (gat(c + cell) > 0).mean()
    TRI['ground' if gr > (.85 if shop_area.contains(Point(*t.mean(0))) else .45) else 'lot'].append(t)
print({k: len(v) for k, v in TRI.items()}, {k: len(v) for k, v in LAY.items()})
CURB = []
for g in getattr(pave, 'geoms', [pave]):
    g = shapely.geometry.polygon.orient(g, 1.0)  # 포장면이 늘 왼쪽
    CURB += [np.array(r.coords) for r in [g.exterior] + list(g.interiors)]

# ───────── 나무·가로등 ─────────
blocked = unary_union([b[0].buffer(1.5) for b in BUILD]); shapely.prepare(blocked); shapely.prepare(pave); TREE = []; LAMP = []
junc = np.array([REF[r].at(s) for _, r, s, *_ in A.JUNC])
free = lambda p: not pave.contains(Point(p)) and not blocked.contains(Point(p))
for r, a, b, F, B, med in A.BLOCKS + [('J', 830, 1505, T['SF'], T['SB'], [])]:
    for d, Tb in ((1, F), (-1, B)):
        for s in np.arange(a + 6, b - 4, 8.0):
            p = REF[r].at(s, tab(Tb, s)[-1] + d * 1.75)
            if free(p) and np.hypot(*(junc - p).T).min() > 26: TREE.append((p[0], p[1], rng.uniform(.8, 1.15), 0))
        for s in np.arange(a + 14 + 14 * (d > 0), b - 4, 34.0):
            p = REF[r].at(s, tab(Tb, s)[-1] + d * 1.0); q = REF[r].dir(s); n = np.array([-q[1], q[0]]) * d
            if free(p): LAMP.append((p[0], p[1], math.atan2(n[0], n[1])))
woods = unary_union([g for g in green if g.is_valid and g.distance(axis) < 300]); shapely.prepare(woods)
keepout = unary_union([pave.buffer(4.6), openT.buffer(1.5), unary_union([l.buffer(6) for l, t in rails]).intersection(axis.buffer(400))]); shapely.prepare(keepout)
x0, y0, x1, y1 = axis.buffer(170).bounds
cand = np.array([(x + rng.uniform(-2.6, 2.6), y + rng.uniform(-2.6, 2.6)) for x in np.arange(x0, x1, 6.2) for y in np.arange(y0, y1, 6.2)]); pd = tree_axis.query(cand)[0]; wb = getattr(A, 'WOODBOX', (0, 0, 0, 0)); inw = (cand[:, 0] > wb[0]) & (cand[:, 1] > wb[1]) & (cand[:, 0] < wb[2]) & (cand[:, 1] < wb[3]); pd = np.where(inw, 0., pd); cand, pd = cand[pd < 150], pd[pd < 150]; pt = shapely.points(cand)
blocked4 = unary_union([b[0].buffer(4.) for b in BUILD]); shapely.prepare(blocked4)  # 숲 나무는 머리가 커서 건물에서 더 띄운다
ok = ~shapely.contains(keepout, pt) & ~shapely.contains(blocked4, pt); cand, pd, pt = cand[ok], pd[ok], pt[ok]
if gmap is not None: gi = gat(cand) > 1.5
else: gi = shapely.contains(woods, pt) * 1.
for p, d, g in zip(cand, pd, gi):
    if g > .5 and rng.random() < (1. if d < 60 else .55 if d < 100 else .3): TREE.append((p[0], p[1], rng.uniform(.75, 1.5), 1))
VIA = [np.array(l.segmentize(12).coords) for l, t in rails if t['railway'] == 'light_rail' and t.get('tunnel') != 'yes' and l.distance(axis) < 500]
print('나무', len(TREE), '가로등', len(LAMP), '봉', len(POST), '고가철도', len(VIA))

# ───────── 저장 ─────────
MAT = ['road', 'walk', 'ground', 'lot', 'far', 'white', 'yellow', 'red', 'whiteT', 'yellowT', 'pink', 'green']; f = io.BytesIO(); CH = 160.  # 묶음 칸 크기
def w(fm, *a): f.write(struct.pack('<' + fm, *a))
def st(s): b = s.encode('utf-8'); w('H', len(b)); f.write(b)
def arr(a, t='f'): f.write(np.asarray(a, '<f4' if t == 'f' else '<i4').tobytes())


w('i', 3); w('ffiif', X0, Y0, NX, NY, STEP); f.write(np.round(H * 100).astype('<i2').tobytes()); w('i', len(MAT))
for m in MAT:  # 재질마다 160 m 칸으로 묶는다
    st(m); C = {}; ch = 1600. if m == 'far' else CH
    for q in (TRI[m] if m in TRI else LAY[m]):
        c = q.mean(0); D3, V, I = C.setdefault((math.floor(c[0] / ch), math.floor(c[1] / ch)), ({}, [], [])); ids = []
        for p in q:
            k = (round(p[0] * 500), round(p[1] * 500)) if m in TRI else len(V)
            if k not in D3: D3[k] = len(V); V.append(p)
            ids.append(D3[k])
        for a, b, c in [(0, 1, 2), (0, 2, 3)][:len(ids) - 2]:
            a, b, c = ids[a], ids[b], ids[c]; A2 = (V[b][0] - V[a][0]) * (V[c][1] - V[a][1]) - (V[b][1] - V[a][1]) * (V[c][0] - V[a][0])
            if abs(A2) > 1e-7: I.extend((a, c, b) if A2 > 0 else (a, b, c))
    w('i', len(C))
    for (cx, cy), (_, V, I) in C.items(): w('iiii', cx, cy, len(V), len(I)); arr(V); arr(I, 'i')
w('i', len(CURB))
for c in CURB: w('i', len(c)); arr(c)
w('i', len(LANES))
for l in LANES:
    w('i', len(l['p'])); arr(np.c_[l['p'], l['dz']]); w('fff', l['u0'], l['st'], l['limit']); w('iiiiii', l['left'], l['right'], l['stop'], l['junc'], 'SLRU'.index(l['turn']), l['leg']); w('i', len(l['next']))
    for a, k, i, j in l['next']: w('iiii', a, 'SLRU'.index(k), i, j)
    st(l['road'])
w('i', len(APP))
for k in APP: a, b = STOPD[k]; arr(a); arr(b); w('i', 0 if isinstance(k, str) else k[1]); st(k if isinstance(k, str) else k[0])
w('i', len(CW))
for c in CW: arr(c[2])
w('i', len(A.SIGNALS))
for nm, ph in A.SIGNALS.items():
    j = [x for x in A.JUNC if x[0] == nm][0]; st(nm); arr(REF[j[1]].at(j[2])); w('i', len(ph))
    for sec, m, cw in ph:
        w('f', sec); w('i', len(m)); [w('ii', APP[k], ('S' in v) + 2 * ('L' in v)) for k, v in m.items()]; w('i', len(cw)); [w('i', CWI[c]) for c in cw]
w('i', len(RT)); arr(RT); arr(RTAG, 'i'); arr(FIN)
w('i', len(RAIL))
for p in RAIL: w('i', len(p)); arr(p)
for a in (RAILT, POST, TREE, LAMP): w('i', len(a)); arr(a)
w('i', len(BUILD))
for g, s, lv, h, nm in BUILD: c = np.array(shapely.geometry.polygon.orient(g, 1.0).exterior.coords)[:-1]; w('iiif', len(c), s, lv, h); arr(c); st(nm)
w('i', len(VIA))
for p in VIA: w('i', len(p)); arr(p)
tt = span(830, 1505, 5); w('i', len(tt))  # 지하차도 단면: s, 기준선 점, 오른쪽 방향, 벽 안쪽 양 끝, 깊이
for s in tt: p = J.at(s); d = J.dir(s); w('ffffffff', s, *p, d[1], -d[0], tb(s), tf(s), depth(s))
w('ffffff', T['wall0'], T['cover'][0], T['cover'][1], T['canopy'][0], T['canopy'][1], T['wall1']); arr([REF['E'].at(144, o) for o in (-26, 14)])  # 보행 육교
w('i', len(COURSE))  # 코스별 경로(A 포함): 이름, 점 수, 점(x, y, 깊이), 구간 번호, 도착점
for k, (c, ct, fin) in COURSE.items(): st(k); w('i', len(c)); arr(c); arr(ct, 'i'); arr(fin)
w('i', len(BRG))  # 위를 지나는 다리: 점 수, 점, 폭, 아래 도로에서 상판 윗면까지 높이
for c, wd, ht in BRG: w('i', len(c)); arr(c); w('ff', wd, ht)
# 코스 가까이 지나는 고속도로·연결로(달리지는 않고 보이기만): 우리 도로와 겹치는 부분은 잘라 낸다
XR = []; yax = LineString(np.stack([REF['Y'].x, REF['Y'].y], 1)[::10]); cutp = pave.buffer(2.0)
for e in WAYS:
    t = e['tags']; h = t['highway']
    if h not in ('motorway', 'motorway_link', 'trunk', 'trunk_link') or t.get('name') in A.NAMES.values(): continue
    l = LineString([N[i] for i in e['nodes']])
    if l.distance(yax) > 650: continue
    if t.get('bridge') == 'yes' and l.distance(axis) <= 15: continue  # 우리 길을 넘는 다리는 BRG 가 그린다
    ln = int(num(t.get('lanes')) or (2 if h in ('motorway', 'trunk') else 1)); wd = 3.5 * ln + (3.0 if h == 'motorway' else 1.6)
    for g in getattr(l.difference(cutp), 'geoms', [l.difference(cutp)]):
        if g.is_empty or g.length < 8: continue
        c = np.array(g.segmentize(6.0).coords); XR.append((c, wd, ln, 1 if h == 'motorway' else 0))
print('고속도로 조각', len(XR))
w('i', len(A.FLYOVERS))  # 고가차도: 점 수, 점, 상판 높이, 옹벽(1)/교각(0), 폭
for r, prof, wd in A.FLYOVERS:
    ss = np.arange(prof[0][0], prof[-1][0] + .1, 3.0); ks, hs, kk = zip(*prof)
    pts = np.array([REF[r].at(q, 0.0) for q in ss])[:, :2]; hh = np.interp(ss, ks, hs); kd = [int(kk[max(i for i in range(len(ks)) if ks[i] <= q + 1e-6)]) for q in ss]
    w('i', len(ss)); arr(pts); arr(hh); arr(kd, 'i'); w('f', wd)
w('i', len(XR))  # 보이기만 하는 고속도로: 점 수, 점, 폭, 차로 수, 중앙 방호벽(1)
for c, wd, ln, mb in XR: w('i', len(c)); arr(c); w('fii', wd, ln, mb)
os.makedirs(os.path.dirname(OUT), exist_ok=True); open(OUT, 'wb').write(f.getvalue()); print('저장', len(f.getvalue()) // 1024, 'KB', '차로', len(LANES))
pickle.dump(dict(COURSE=COURSE, LAY=dict(LAY), LANES=LANES, RT=RT, pave=pave, BUILD=BUILD, BID=BID, TREE=TREE, KEY=KEY, trench=openT), open(os.path.join(SRC, 'out.pkl'), 'wb'))
