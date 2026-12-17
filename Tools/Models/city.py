# 로드뷰를 보고 적은 건물 생김새(Tools/Models/city_a.json, make.py 가 만든다)로 건물을 한 채씩 짓는다.
#   blender -b --factory-startup --python Tools/Models/city.py -- <city_a.json> <out.fbx>
# 좌표: 코스 좌표 그대로(X 동, Y 북, Z 위, m). 바닥 높이는 게임이 건물마다 맞춘다.
# 오브젝트 이름 "b<번호>__<재질>". 재질 이름:
#   w_<종류>_<색>  벽(종류: panel, stone, plaster, tile, brick, conc) — 게임이 그 종류의 무늬에 색을 입힌다
#   g_<색> 유리, f_<색> 창틀·띠·난간, s_<색> 간판, r_<색> 지붕, d_<색> 어두운 안쪽
#
# 생김새(spec) 항목(모두 선택):
#   lv 층수, fh 층 높이(3.3), gh 1층 높이(4.2)
#   wall [종류, 색], wall2 [종류, 색]  (wall2: 1층 벽, 없으면 wall)
#   win  [방식, 유리색, 창 너비, 창 높이]  방식: ribbon(가로 띠창) punch(네모 창) curtain(유리벽) none
#   frame 창틀 색, band 층 띠 색(없으면 띠 없음)
#   shop  [간판 색, ...]  1층이 가게: 정면 칸마다 진열창과 튀어나온 간판(색을 차례로)
#   boards [[층, 색], ...] 위층 정면 가로 간판
#   roof [색, 구조물...]  구조물: tank(물탱크), box(기계실), stair(계단실)
#   pitch [색, 높이]  경사 지붕(주택)
#   front [x, y]  정면이 보는 방향(없으면 경로 쪽 모든 긴 벽)
#   chamfer m  모서리를 깎은 거리(팔각 탑)
#   spire [색, 높이]  교회 첨탑
#   canopy [dx, dy, 너비, 깊이, 높이, 지붕 색, 띠 색]  주유소 지붕(front 쪽을 깊이 방향으로)
import bpy, bmesh, json, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = argv[0], argv[1]
B = json.load(open(SRC, encoding='utf-8'))
for o in list(bpy.data.objects): bpy.data.objects.remove(o)

meshes = {}  # (번호, 재질) -> bmesh


def bm_of(bid, mat):
    k = (bid, mat)
    if k not in meshes: meshes[k] = bmesh.new()
    return meshes[k]


def quad(bm, a, b, c, d):
    vs = [bm.verts.new(p) for p in (a, b, c, d)]; bm.faces.new(vs)


def box(bm, c, sx, sy, sz, ex=None):
    """가운데 c, 크기. ex 가 있으면 (u, n) 축으로 돌린 상자."""
    u, n = ex if ex else (Vector((1, 0, 0)), Vector((0, 1, 0)))
    z = Vector((0, 0, 1)); c = Vector(c)
    P = [c + u * (sx / 2 * i) + n * (sy / 2 * j) + z * (sz / 2 * k) for k in (-1, 1) for j in (-1, 1) for i in (-1, 1)]
    vs = [bm.verts.new(p) for p in P]
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)): bm.faces.new([vs[i] for i in f])


def hexc(c): return c.lstrip('#').lower()


def wall_panel(bid, mat, a, b, z0, z1, n, holes, depth=0.18, glass=None, frame=None, mull=1.5):
    """벽면 a→b(바깥 n), 높이 z0..z1. holes: [(u0, u1, h0, h1)] 벽 길이 방향 u(m), 높이 h(z). 창 구멍엔 안쪽 벽(깊이)과 유리."""
    e = (b - a); L = e.length; u = e / L
    P = lambda s, z: Vector((a.x + u.x * s, a.y + u.y * s, z))
    bm = bm_of(bid, mat)
    xs = sorted({0.0, L} | {h[0] for h in holes} | {h[1] for h in holes})
    for i in range(len(xs) - 1):
        s0, s1 = xs[i], xs[i + 1]; m = (s0 + s1) / 2
        cut = [h for h in holes if h[0] <= m <= h[1]]
        zs = sorted({z0, z1} | {h[2] for h in cut} | {h[3] for h in cut})
        for j in range(len(zs) - 1):
            za, zb = zs[j], zs[j + 1]; zm = (za + zb) / 2
            if any(h[2] <= zm <= h[3] for h in cut): continue
            quad(bm, P(s0, za), P(s1, za), P(s1, zb), P(s0, zb))
    d = -n * depth
    for (s0, s1, h0, h1) in holes:
        # 안쪽 면(창 둘레)
        quad(bm, P(s0, h0), P(s0, h0) + d, P(s1, h0) + d, P(s1, h0))
        quad(bm, P(s1, h1), P(s1, h1) + d, P(s0, h1) + d, P(s0, h1))
        quad(bm, P(s0, h1), P(s0, h1) + d, P(s0, h0) + d, P(s0, h0))
        quad(bm, P(s1, h0), P(s1, h0) + d, P(s1, h1) + d, P(s1, h1))
        if glass:
            g = bm_of(bid, glass); quad(g, P(s0, h0) + d, P(s1, h0) + d, P(s1, h1) + d, P(s0, h1) + d)
        if frame:
            f = bm_of(bid, frame); k = max(1, round((s1 - s0) / mull))
            for q in range(1, k): s = s0 + (s1 - s0) * q / k; box(f, P(s, (h0 + h1) / 2) + d * 0.8, 0.06, 0.06, h1 - h0, (u, n))
            for hh in (h0 + 0.03, h1 - 0.03): box(f, P((s0 + s1) / 2, hh) + d * 0.8, s1 - s0, 0.06, 0.06, (u, n))


def canopy(b, bid, cen, fronts):
    """주유소 지붕: canopy = [건물 가운데에서 dx, dy, 너비, 깊이, 높이, 지붕 색, 띠 색]. front 쪽이 깊이 방향(길 쪽)."""
    cp = b.get('canopy')
    if not cp: return
    dx, dy, cw, cd, chh, ccol, cband = cp; u = fronts[0] if fronts else Vector((0, 1, 0)); v = Vector((u.y, -u.x, 0)); c0 = cen + Vector((dx, dy, 0))
    box(bm_of(bid, 'w_panel_' + hexc(ccol)), c0 + Vector((0, 0, chh + 0.45)), cw, cd, 0.9, (v, u))
    for sd in (1, -1): box(bm_of(bid, 's_' + hexc(cband)), c0 + u * (sd * (cd / 2 + 0.04)) + Vector((0, 0, chh + 0.5)), cw + 0.1, 0.1, 0.55, (v, u))  # 앞뒤 색 띠
    for sx in (-0.3, 0.3):
        box(bm_of(bid, 'w_panel_' + hexc(ccol)), c0 + v * (sx * cw) + Vector((0, 0, chh / 2)), 0.6, 0.6, chh, (v, u))  # 기둥
        box(bm_of(bid, 'f_9aa0a4'), c0 + v * (sx * cw) + u * 1.6 + Vector((0, 0, 0.8)), 1.2, 0.7, 1.6, (v, u))  # 주유기
    if b.get('lv') == 0:  # 지도 윤곽이 마당 전체일 때: 지붕 뒤 작은 사무동
        ow = min(cw * 0.5, 9.0)
        box(bm_of(bid, 'w_panel_' + hexc(ccol)), c0 - u * (cd / 2 + 3.5) + Vector((0, 0, 2.1)), ow, 5.0, 4.2, (v, u))
        box(bm_of(bid, 'g_4a6a7a'), c0 - u * (cd / 2 + 0.95) + Vector((0, 0, 1.6)), ow - 1.0, 0.1, 2.4, (v, u))


def build(b):
    bid = 'b%d' % b['id']; P = [Vector((x, y, 0)) for x, y in b['p']]
    ch = b.get('chamfer', 0)
    if ch:  # 모서리를 깎는다(팔각 탑 등)
        Q = []
        for i in range(len(P)):
            a0, p, a1 = P[i - 1], P[i], P[(i + 1) % len(P)]; d0 = (a0 - p); d1 = (a1 - p)
            if d0.length > 2 * ch + 0.3 and d1.length > 2 * ch + 0.3: Q += [p + d0.normalized() * ch, p + d1.normalized() * ch]
            else: Q.append(p)
        P = Q
    N = len(P)
    lv = int(b.get('lv', 3)); fh = b.get('fh', 3.3); gh = b.get('gh', 4.2 if b.get('shop') else fh)
    H = gh + (lv - 1) * fh
    wk, wc = b.get('wall', ['plaster', '#dddad2']); W = 'w_%s_%s' % (wk, hexc(wc))
    w2 = b.get('wall2'); W2 = 'w_%s_%s' % (w2[0], hexc(w2[1])) if w2 else W
    win = b.get('win', ['punch', '#3c4a50', 1.6, 1.5]); G = 'g_' + hexc(win[1]); F = 'f_' + hexc(b.get('frame', '#5a5e62'))
    band = b.get('band'); shop = b.get('shop'); boards = b.get('boards', [])
    fr = b.get('front'); fronts = [Vector((*v, 0)).normalized() for v in (fr if fr and isinstance(fr[0], list) else [fr])] if fr else []
    winside = b.get('winside', win)
    cen = sum(P, Vector()) / N
    if b.get('lv') == 0: canopy(b, bid, cen, fronts); return  # 지도 윤곽이 주유소 마당 전체: 건물 대신 지붕과 사무동만
    edges = []
    for i in range(N):
        a, c = P[i], P[(i + 1) % N]; e = c - a; L = e.length
        if L < 0.05: continue
        n = Vector((e.y, -e.x, 0)) / L  # 반시계 윤곽: 바깥은 오른쪽
        isf = any(n.dot(f) > 0.5 for f in fronts) if fronts else L > 6
        edges.append((a, c, n, L, isf))
    longest = max(L for *_, L, _ in edges)
    for (a, c, n, L, isf) in edges:
        # 1층
        if shop and isf and L > 3:
            k = max(1, round(L / 3.6)); w = L / k; holes = [(q * w + 0.25, (q + 1) * w - 0.25, 0.0, gh - 1.25) for q in range(k)]
            wall_panel(bid, W2, a, c, 0, gh, n, holes, 0.25, 'g_' + hexc('#46565c'), F, 1.2)
            u = (c - a) / L; S = shop
            for q in range(k):  # 간판: 칸마다 튀어나온 상자
                col = S[q % len(S)]; m = a + u * ((q + 0.5) * w); box(bm_of(bid, 's_' + hexc(col)), m + n * 0.18 + Vector((0, 0, gh - 0.65)), w - 0.3, 0.3, 0.9, (u, n))
            box(bm_of(bid, 'd_202326'), a + u * (L / 2) - n * 0.6 + Vector((0, 0, (gh - 1.25) / 2)), L - 0.6, 0.1, gh - 1.3, (u, n))  # 가게 안쪽 어둠
        else:
            holes = []
            ww = win if isf else winside
            if ww[0] != 'none' and L > 2.5:
                holes = windows(L, 0, gh, ww, isf, L >= longest * 0.6)
            wall_panel(bid, W2, a, c, 0, gh, n, holes, 0.18, G, F)
        # 위층
        for f in range(1, lv):
            z0 = gh + (f - 1) * fh; z1 = z0 + fh
            ww = win if isf else winside
            holes = windows(L, z0, z1, ww, isf, L >= longest * 0.6) if (ww[0] != 'none' and L > 2.5) else []
            wall_panel(bid, W, a, c, z0, z1, n, holes, 0.18 if ww[0] != 'curtain' else 0.05, 'g_' + hexc(ww[1]), F, 1.5)
            if band: u = (c - a) / L; box(bm_of(bid, 'f_' + hexc(band)), (a + c) / 2 + n * 0.06 + Vector((0, 0, z0)), L + 0.1, 0.14, 0.28, (u, n))
        for (fl, col, *_) in boards:
            if isf and L > 4 and fl < lv:
                u = (c - a) / L; z = gh + (fl - 1) * fh + fh * 0.18
                box(bm_of(bid, 's_' + hexc(col)), (a + c) / 2 + n * 0.15 + Vector((0, 0, z)), min(L - 0.6, max(4, L * 0.8)), 0.2, fh * 0.32, (u, n))
        # 난간
        u = (c - a) / L
        box(bm_of(bid, W), (a + c) / 2 - n * 0.1 + Vector((0, 0, H + 0.45)), L + 0.2, 0.22, 0.9, (u, n))
        box(bm_of(bid, F), (a + c) / 2 - n * 0.1 + Vector((0, 0, H + 0.93)), L + 0.24, 0.3, 0.06, (u, n))
    # 지붕
    rc = b.get('roof', ['#7d7f80']); R = 'r_' + hexc(rc[0])
    if b.get('pitch'):
        pc, ph = b['pitch']; bm = bm_of(bid, 'r_' + hexc(pc)); top = Vector((cen.x, cen.y, H + ph))
        for i in range(N):
            a = P[i] + Vector((0, 0, H)); c = P[(i + 1) % N] + Vector((0, 0, H)); da = a - cen; da.z = 0; dc = c - cen; dc.z = 0
            a2 = a + da.normalized() * 0.5 - Vector((0, 0, 0.2)); c2 = c + dc.normalized() * 0.5 - Vector((0, 0, 0.2))
            vs = [bm.verts.new(v) for v in (a2, c2, top)]; bm.faces.new(vs)
    else:
        bm = bm_of(bid, R); vs = [bm.verts.new(p + Vector((0, 0, H + 0.02))) for p in P]
        try: f = bm.faces.new(vs); bmesh.ops.triangulate(bm, faces=[f])
        except ValueError: pass
    canopy(b, bid, cen, fronts)
    if b.get('spire'):  # 교회 첨탑: [색, 높이]
        sc, sh = b['spire']; bm = bm_of(bid, 'f_' + hexc(sc)); w = 1.1; base = [Vector((cen.x + i * w, cen.y + j * w, H)) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; top = Vector((cen.x, cen.y, H + sh))
        for i in range(4): bm.faces.new([bm.verts.new(p) for p in (base[i], base[(i + 1) % 4], top)])
    import random; r = random.Random(b['id'])
    for it in rc[1:]:
        s = (2.2, 2.2, 1.8) if it == 'tank' else (3.5, 2.6, 2.4) if it == 'box' else (3.0, 4.0, 2.8)
        q = cen + Vector((r.uniform(-1, 1), r.uniform(-1, 1), 0)) * 2.0
        box(bm_of(bid, 'f_9fa3a6' if it == 'tank' else W), q + Vector((0, 0, H + s[2] / 2)), *s)


def windows(L, z0, z1, win, isf, big):
    kind, _, w, h = (win + [1.6, 1.5])[:4]; fhh = z1 - z0; h = min(h, fhh - 0.7); sill = z0 + max(0.5, (fhh - h) * 0.55)
    if kind == 'curtain': return [(0.15, L - 0.15, z0 + 0.12, z1 - 0.55)]
    if kind == 'ribbon': return [(0.5, L - 0.5, sill, sill + h)] if L > 2 else []
    gap = 1.1 if isf or big else 2.2; k = int((L - 0.8) // (w + gap))
    if k < 1: return []
    span = k * w + (k - 1) * gap; s = (L - span) / 2
    return [(s + q * (w + gap), s + q * (w + gap) + w, sill, sill + h) for q in range(k)]


for b in B: build(b)
for (bid, mat), bm in meshes.items():
    me = bpy.data.meshes.new(bid + '__' + mat); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001); bm.normal_update(); bm.to_mesh(me); bm.free()
    # UV: 면마다 가까운 축으로 투영(m 단위, 게임이 재질별로 크기를 정한다)
    uvl = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        nn = poly.normal; ax = max(range(3), key=lambda i: abs(nn[i]))
        for li in poly.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            if ax == 2: uvl.data[li].uv = (c.x, c.y)
            else: t = Vector((-nn.y, nn.x)); t = t / max(1e-6, t.length); uvl.data[li].uv = (c.x * t.x + c.y * t.y, c.z)
    o = bpy.data.objects.new(bid + '__' + mat, me); bpy.context.collection.objects.link(o)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         mesh_smooth_type='FACE', add_leaf_bones=False, object_types={'MESH'}, path_mode='STRIP')
print('CITY', len(B), 'buildings', len(meshes), 'meshes ->', OUT)
