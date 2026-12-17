# Blender 로 거리 소품 모델을 만들어 Unity 로 내보낸다. 창 없이 돌린다:
#   blender.exe -b --factory-startup --python Tools/Models/build.py -- <내보낼 폴더> <Poly Haven 모델 폴더>
# 내보낸 FBX 안의 오브젝트 이름은 "부분__재질" 꼴이다. 게임 코드가 재질 이름을 보고 자기 재질을 입힌다.
# Poly Haven 모델(CC0)은 1k glTF 를 받아 면 수를 줄여서 내보낸다.
import bpy, bmesh, math, os, sys, shutil
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else 'Assets/BusLicenseSim/Resources/Models')
SRC = os.path.abspath(argv[1] if len(argv) > 1 else 'D:/Tools/assets')
os.makedirs(os.path.join(OUT, 'Tex'), exist_ok=True)


def clear():
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    for m in list(bpy.data.curves): bpy.data.curves.remove(m)


def mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def obj_from_bm(bm, name, m):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name + '__' + m, me); bpy.context.collection.objects.link(o); me.materials.append(mat(m)); return o


def box(name, m, c, s, bevel=0.0, seg=2, rot=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if bevel > 0: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=seg, affect='EDGES', profile=0.5)
    if rot: bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector((0, 0, 0)), matrix=rot)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(c)); return obj_from_bm(bm, name, m)


def cyl(name, m, a, b, r1, r2=None, seg=16, cap=True):
    """a 에서 b 로 가는 원기둥(끝 반지름 r2)."""
    r2 = r1 if r2 is None else r2; a = Vector(a); b = Vector(b); d = b - a; L = d.length
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=L)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0, 0, L / 2)))
    q = Vector((0, 0, 1)).rotation_difference(d.normalized()); bmesh.ops.rotate(bm, verts=bm.verts, cent=Vector((0, 0, 0)), matrix=q.to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=a); return obj_from_bm(bm, name, m)


def tube_path(name, m, pts, r, seg=10):
    """점들을 잇는 굽은 관(가로등 팔)."""
    objs = [cyl(name, m, pts[i], pts[i + 1], r, r, seg) for i in range(len(pts) - 1)]
    return join(objs, name + '__' + m)


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join(); o = bpy.context.active_object; o.name = name; return o


def merge_by_material():
    """같은 재질끼리 하나로 합친다(이름: 재질 + __ + 재질)."""
    groups = {}
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH': continue
        groups.setdefault(o.name.split('__')[-1].split('.')[0], []).append(o)
    for m, objs in groups.items():
        keep = [o for o in objs if o.name.split('__')[0].startswith('Lens')]  # 신호등 렌즈는 따로 둔다(켜고 끈다)
        rest = [o for o in objs if o not in keep]
        if rest: o = join(rest, 'part__' + m) if len(rest) > 1 else rest[0]; o.name = 'part__' + m


def export(name):
    bpy.ops.object.select_all(action='SELECT')
    for o in bpy.context.selected_objects:
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    p = os.path.join(OUT, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=p, use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, object_types={'MESH'}, path_mode='STRIP', embed_textures=False)
    tris = sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
    print('MODEL', name, 'objects', len(bpy.context.scene.objects), 'faces', tris)


# ───────────────────────── 직접 만드는 한국 거리 소품 ─────────────────────────
# 축: Blender +X 오른쪽, +Y 앞(차가 오는 쪽에서 보면 등이 -Y 를 본다), +Z 위. 원점은 바닥 가운데 또는 매다는 점.

def signal_head():
    """4색 가로형 신호등(적·황·좌회전·녹, 렌즈 지름 30 cm). 원점은 팔에 매다는 점(위 가운데). 등은 -Y 를 본다."""
    clear(); W, H, D = 1.42, 0.40, 0.24
    box('housing', 'housing', (0, 0, -H / 2 - 0.08), (W, D, H), bevel=0.05, seg=3)
    box('bracket', 'steel', (0, 0.02, -0.04), (0.10, 0.10, 0.12))
    box('clamp', 'steel', (0, 0.02, 0.0), (0.30, 0.16, 0.05), bevel=0.01)
    for i in range(4):
        x = (i - 1.5) * 0.345; c = Vector((x, -D / 2, -H / 2 - 0.08))
        # 차양: 위쪽 반만 덮은 원통 조각
        bm = bmesh.new(); seg = 14; r0, r1, L = 0.165, 0.17, 0.24
        for k in range(seg + 1):
            a = math.pi * (0.05 + 0.9 * k / seg)
            for (rr, y) in ((r0, 0), (r1, 0), (r1, -L), (r0, -L)):
                bm.verts.new((math.cos(a) * rr, y, math.sin(a) * rr))
        bm.verts.ensure_lookup_table()
        for k in range(seg):
            for j in range(4):
                v = [bm.verts[k * 4 + j], bm.verts[k * 4 + (j + 1) % 4], bm.verts[(k + 1) * 4 + (j + 1) % 4], bm.verts[(k + 1) * 4 + j]]
                bm.faces.new(v)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.translate(bm, verts=bm.verts, vec=c); obj_from_bm(bm, 'visor%d' % i, 'housing')
        # 렌즈 테와 렌즈
        cyl('rim%d' % i, 'steel', c + Vector((0, 0.005, 0)), c + Vector((0, -0.012, 0)), 0.158, 0.158, 24)
        o = cyl('Lens%d' % i, 'lens', c + Vector((0, -0.006, 0)), c + Vector((0, -0.022, 0)), 0.142, 0.135, 24); o.name = 'Lens%d__lens' % i
        me = o.data; uvl = me.uv_layers.new(name='UVMap')  # 렌즈 앞면 평면 투영(좌회전 화살표 그림이 맞게)
        for poly in me.polygons:
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co; uvl.data[li].uv = (0.5 - (co.x - c.x) / 0.284, (co.z - c.z) / 0.284 + 0.5)
    merge_by_material(); export('signal_head')


def street_lamp():
    """도로 가로등: 높이 10 m 원뿔 기둥, 굽은 팔 2.2 m, LED 등기구. 원점은 기둥 밑. 팔은 -Y(차도 쪽)로."""
    clear()
    box('base', 'steel', (0, 0, 0.35), (0.42, 0.42, 0.7), bevel=0.02)
    cyl('pole', 'steel', (0, 0, 0.7), (0, 0, 9.6), 0.115, 0.07, 16)
    cyl('door', 'steel', (0, -0.085, 1.0), (0, -0.085, 1.45), 0.04, 0.04, 8)
    pts = [Vector((0, 0, 9.4))] + [Vector((0, -2.3 * math.sin(t * math.pi / 2), 9.4 + 0.75 * (1 - math.cos(t * math.pi / 2)) * 0.6 + 0.3 * math.sin(t * math.pi))) for t in [k / 8 for k in range(1, 9)]]
    tube_path('arm', 'steel', pts, 0.045)
    end = pts[-1]
    box('lum', 'steel', end + Vector((0, -0.35, -0.02)), (0.32, 0.75, 0.09), bevel=0.03, rot=Matrix.Rotation(math.radians(-8), 3, 'X'))
    box('led', 'glass_lit', end + Vector((0, -0.35, -0.075)), (0.26, 0.62, 0.012), rot=Matrix.Rotation(math.radians(-8), 3, 'X'))
    merge_by_material(); export('street_lamp')


def ped_fence():
    """보행자 방호울타리 한 칸(2 m, 높이 1.0 m): 위·아래 가로대, 세로 살, 기둥. 원점은 칸의 왼쪽 기둥 밑, +X 로 뻗는다."""
    clear()
    for x in (0.0,):
        box('post', 'fence', (x, 0, 0.55), (0.07, 0.07, 1.1), bevel=0.008)
        box('cap', 'fence', (x, 0, 1.11), (0.09, 0.09, 0.025))
    box('top', 'fence', (1.0, 0, 1.0), (2.0, 0.06, 0.06), bevel=0.01)
    box('mid', 'fence', (1.0, 0, 0.82), (2.0, 0.035, 0.035))
    box('bot', 'fence', (1.0, 0, 0.18), (2.0, 0.05, 0.05), bevel=0.008)
    for k in range(1, 19):
        cyl('bar%d' % k, 'fence', (k * 0.105, 0, 0.18), (k * 0.105, 0, 1.0), 0.011, 0.011, 6, cap=False)
    box('reflect', 'reflector', (1.0, -0.032, 0.92), (0.22, 0.005, 0.06))  # 가운데 반사판
    merge_by_material(); export('ped_fence')


def bollard():
    """보도 볼라드(스테인리스, 높이 0.9 m, 노란 반사띠)."""
    clear()
    cyl('body', 'stainless', (0, 0, 0), (0, 0, 0.82), 0.09, 0.09, 20)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=8, radius=0.09); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -1e-4], context='VERTS')
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0, 0, 0.82))); obj_from_bm(bm, 'dome', 'stainless')
    cyl('band', 'reflector', (0, 0, 0.62), (0, 0, 0.70), 0.092, 0.092, 20, cap=False)
    merge_by_material(); export('bollard')


def bus_shelter():
    """버스 정류장 쉼터(길이 4.2 m): 철골, 유리 뒷벽·옆벽, 지붕, 긴 의자. 원점은 바닥 가운데, 앞(-Y)이 차도."""
    clear(); L, Dp, H = 4.2, 1.5, 2.6
    for x in (-L / 2, 0, L / 2):
        for y in (0.6, -0.6):
            box('col', 'frame', (x, y, H / 2), (0.08, 0.08, H))
    box('roof', 'frame', (0, 0, H + 0.06), (L + 0.4, Dp + 0.3, 0.12), bevel=0.03)
    box('roofglass', 'glass', (0, -0.2, H + 0.125), (L + 0.2, Dp - 0.2, 0.01))
    box('back', 'glass', (0, 0.62, 1.25), (L, 0.02, 2.2))
    for x in (-L / 2, L / 2): box('side', 'glass', (x, 0.2, 1.25), (0.02, 0.8, 2.2))
    box('bench', 'wood', (0, 0.35, 0.45), (L - 0.8, 0.42, 0.05), bevel=0.01)
    for x in (-1.4, 0, 1.4): box('leg', 'frame', (x, 0.35, 0.22), (0.05, 0.3, 0.44))
    box('sign', 'frame', (L / 2 + 0.6, 0, 1.4), (0.08, 0.08, 2.8)); box('signplate', 'signbus', (L / 2 + 0.6, -0.05, 2.55), (0.5, 0.02, 0.5), bevel=0.01)
    merge_by_material(); export('bus_shelter')


def sign_post(name, mat_face, shape='circle', size=0.6):
    """규제 표지판(지름 60 cm 원형 또는 삼각형) 기둥 2.6 m."""
    clear()
    cyl('post', 'galv', (0, 0, 0), (0, 0, 2.95), 0.038, 0.038, 12)
    if shape == 'circle':
        o = cyl('plate', mat_face, (0, -0.045, 2.55), (0, -0.055, 2.55), size / 2, size / 2, 32)
    else:
        bm = bmesh.new(); r = size / math.sqrt(3); vs = [bm.verts.new((math.sin(a) * r, -0.05, 2.55 + math.cos(a) * r)) for a in (0, 2 * math.pi / 3, 4 * math.pi / 3)]
        bm.faces.new(vs); bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.01); obj_from_bm(bm, 'plate', mat_face)
    box('clamp', 'galv', (0, -0.03, 2.55), (0.12, 0.03, 0.05))
    # 앞면 UV: 원판을 위에서 본 투영(x,z) → (u,v)
    for o in bpy.context.scene.objects:
        if o.name.endswith('__' + mat_face):
            me = o.data; uvl = me.uv_layers.new(name='UVMap')
            for poly in me.polygons:
                for li in poly.loop_indices:
                    co = me.vertices[me.loops[li].vertex_index].co; uvl.data[li].uv = ((co.x / size) + 0.5, (co.z - 2.55) / size + 0.5)
    merge_by_material(); export(name)


# ───────────────────────── 용인운전면허시험장 (로드뷰 2026년 6~7월을 보고) ─────────────────────────
def box_uv(o, su, sv=None, v0=0.0):
    """면마다 가장 가까운 축으로 투영한 UV(m 단위 / 타일 크기)."""
    sv = sv or su; me = o.data; uvl = me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        n = poly.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            c = o.matrix_world @ me.vertices[me.loops[li].vertex_index].co
            u, v = ((c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y))
            uvl.data[li].uv = (u / su, (v - v0) / sv)


def uv_all(rules):
    for o in bpy.context.scene.objects:
        m = o.name.split('__')[-1].split('.')[0]
        if m in rules: box_uv(o, *rules[m])


def plate(name, m, x0, x1, z0, z1, y):
    """정면(-Y)을 보는 얇은 판, UV 0..1 (간판)."""
    o = box(name, m, ((x0 + x1) / 2, y, (z0 + z1) / 2), (x1 - x0, 0.06, z1 - z0)); me = o.data; uvl = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        for li in poly.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co; uvl.data[li].uv = ((c.x - x0) / (x1 - x0), (c.z - z0) / (z1 - z0))
    return o


def tc_main():
    """본관: 길이 80 m(X, +X 가 북쪽), 깊이 24 m, 정면 -Y(동쪽 중부대로). 원점은 바닥 가운데."""
    clear(); D = 24.0; F = -D / 2
    # 남쪽 2층 날개
    box('s1', 'tc_panel', (-32, 0, 4.9), (16, D, 9.8)); box('s2', 'tc_panel', (-11, 0, 4.9), (6, D, 9.8))
    box('s3', 'tc_panel', (-19, 1.0, 4.9), (10, D - 2.0, 9.8)); box('s4', 'tc_panel', (-19, F + 1.0, 8.95), (10, 2.0, 1.7))  # 출입구 자리는 2 m 들어간다
    for x0 in (-38.5, -33.0): box('win', 'tc_glass', (x0 + 2.2, F - 0.02, 1.9), (4.4, 0.1, 1.8))
    for x0 in (-38.0, -35.0, -32.0, -29.0): box('win2', 'tc_glass', (x0 + 1.1, F - 0.02, 6.9), (2.2, 0.1, 1.5))
    # 2층 높이 출입구(움푹 들어감): 흰 테, 안쪽 유리벽과 문, 위 간판
    box('porch_back', 'tc_glass', (-19, F + 1.96, 3.9), (10, 0.1, 7.8))
    for x in (-23.9, -14.1): box('porch_side', 'tc_panel', (x, F + 1.0, 4.0), (0.3, 2.0, 8.0))
    for k in range(9): box('mull', 'frame', (-23.6 + k * 1.2, F + 1.94, 3.9), (0.08, 0.1, 7.6))
    box('transom', 'frame', (-19, F + 1.94, 3.0), (10, 0.1, 0.12))
    box('canopy', 'frame', (-19, F + 0.6, 3.3), (9.8, 2.6, 0.18))
    plate('plate', 'tc_plate', -22.5, -15.5, 8.4, 9.3, F - 0.05)
    # 셔터 칸
    box('shutter', 'shutter', (-11, F - 0.01, 2.2), (5.6, 0.1, 4.4))
    box('shutter_head', 'frame', (-11, F - 0.03, 4.5), (5.8, 0.12, 0.25))
    # 가운데 3층 탑(꼭대기 층 초록 유리)
    box('t', 'tc_panel', (-2, -1, 7.4), (12, D - 2, 14.8))
    box('t_glass', 'tc_curtain', (-2, F - 0.03, 12.0), (11.4, 0.1, 4.4))
    for k in range(3): box('t_win', 'tc_glass', (-6 + k * 4, F - 0.03, 6.9), (2.6, 0.1, 1.6))
    # 북쪽 3층: 1·2층 초록 유리벽, 3층 테라스
    box('n', 'tc_panel', (22, 0.5, 4.4), (36, D - 1, 8.8))
    box('n_glass', 'tc_curtain', (22, F + 0.5 - 0.03, 4.4), (35.4, 0.1, 8.8))
    box('n3', 'tc_panel', (22, 2.5, 10.8), (36, D - 5, 4.0))
    box('n3_glass', 'tc_glass', (22, F + 3.0 - 0.03, 10.6), (35.0, 0.1, 2.8))
    for k in range(7): box('col', 'tc_panel', (4.6 + k * 5.8, F + 0.9, 10.8), (0.5, 0.5, 4.0))
    box('slab', 'tc_panel', (22, 0.0, 13.1), (36.4, D + 0.2, 0.7))
    box('rail', 'frame', (22, F + 0.8, 9.85), (35.6, 0.06, 1.0))
    plate('sign', 'tc_sign', 26, 39, 12.8, 13.45, F - 0.15)
    # 뒷면(서쪽, 기능시험장 쪽) 창 줄
    for z in (2.0, 6.4, 10.6):
        for x in range(-36, 38, 5):
            if -8 < x < 4 and z > 10: continue
            if x < -8 and z > 9: continue
            box('back_win', 'tc_glass', (x, D / 2 + 0.02, z), (2.4, 0.1, 1.5))
    # 옥상 난간과 기계실
    for (x0, x1, z) in ((-40, -8, 9.8), (-8, 4, 14.8), (4, 40, 13.45)):
        box('par', 'tc_panel', ((x0 + x1) / 2, F + 0.1, z + 0.4), (x1 - x0, 0.2, 0.8)); box('par', 'tc_panel', ((x0 + x1) / 2, D / 2 - 0.1, z + 0.4), (x1 - x0, 0.2, 0.8))
        box('roof', 'roof', ((x0 + x1) / 2, 0, z + 0.03), (x1 - x0 - 0.2, D - 0.4, 0.06))
    box('ac', 'steel', (-28, 4, 10.6), (4, 2.5, 1.6)); box('ac', 'steel', (18, 5, 14.3), (5, 3, 1.6))
    uv_all({'tc_panel': (4.0,), 'tc_curtain': (4.8, 4.4)})
    merge_by_material(); export('tc_main')


def tc_annex():
    """출발 장소 옆 별관(위성사진 윤곽): 좁은 서쪽 동 + 초록 원뿔 지붕의 둥근 탑 + 통로 위를 건너는 동쪽 동. (e 동쪽, v 북쪽) → X = v - 17.5, Y = 7.45 - e."""
    clear(); H = 7.8
    def b(n, m, e0, e1, v0, v1, z0, z1): return box(n, m, ((v0 + v1) / 2 - 17.5, 7.45 - (e0 + e1) / 2, (z0 + z1) / 2), (v1 - v0, e1 - e0, z1 - z0))
    b('wing', 'tc_panel', -4.6, 2.2, -0.8, 35.8, 0, H)
    b('armL', 'tc_panel', 2.2, 4.9, 31, 35.8, 0, H); b('armR', 'tc_panel', 12.4, 19.5, 31, 35.8, 0, H); b('armT', 'tc_panel', 4.9, 12.4, 31, 35.8, 3.5, H)  # 가운데는 차가 지나는 통로
    # 동쪽 벽(출발 장소 쪽): 1층 유리문 세 벌과 창, 2층 띠창
    for v in (2.0, 5.2, 14.0, 17.2, 20.4): b('w1', 'tc_glass', 2.2, 2.26, v, v + 2.3, 1.0, 2.6); b('f1', 'frame', 2.2, 2.3, v + 1.1, v + 1.2, 1.0, 2.6)
    b('door', 'tc_glass', 2.2, 2.28, 9.0, 12.4, 0.1, 2.7)
    for v in (9.0, 10.1, 11.2, 12.3): b('dm', 'frame', 2.2, 2.34, v, v + 0.08, 0.1, 2.7)
    b('dh', 'frame', 2.2, 2.34, 9.0, 12.4, 2.6, 2.72); b('eave', 'frame', 2.2, 3.3, 8.6, 12.8, 2.9, 3.05)
    for v in (1.2, 4.6, 8.0, 11.4, 14.8, 18.2): b('w2', 'tc_glass', 2.2, 2.26, v, v + 2.6, 5.3, 6.8); b('f2', 'frame', 2.2, 2.3, v + 1.25, v + 1.35, 5.3, 6.8)
    for v in range(1, 34, 4):
        for z in (1.2, 5.2): b('w3', 'tc_glass', -4.66, -4.6, v, v + 2.2, z, z + 1.5)
    for e in (-3.2, -0.6): b('w4', 'tc_glass', e, e + 1.8, -0.86, -0.8, 5.2, 6.7); b('w5', 'tc_glass', e, e + 1.8, -0.86, -0.8, 1.2, 2.7)
    for e in (5.6, 8.0, 10.4, 13.4, 16.4): b('w6', 'tc_glass', e, e + 1.8, 30.94, 31.0, 5.2, 6.7); b('w7', 'tc_glass', e, e + 1.8, 35.8, 35.86, 5.2, 6.7)
    for (e0, e1, v0, v1) in ((-4.6, 2.2, -0.8, -0.6), (-4.6, -4.4, -0.8, 35.8), (2.0, 2.2, -0.8, 31), (2.2, 19.5, 31, 31.2), (-4.6, 19.5, 35.6, 35.8), (19.3, 19.5, 31, 35.8)): b('par', 'tc_panel', e0, e1, v0, v1, H, H + 0.7)
    b('roof', 'roof', -4.5, 2.1, -0.7, 35.7, H, H + 0.05); b('roof', 'roof', 2.1, 19.4, 31.1, 35.7, H, H + 0.05)
    c = (28.4 - 17.5, 7.45 - 0.3); R = 4.2
    cyl('tower', 'tc_panel', (*c, 0), (*c, 10.2), R, R, 40); cyl('band', 'tc_glass', (*c, 7.9), (*c, 9.7), R + 0.04, R + 0.04, 40, cap=False)
    for z in (1.2, 4.6): cyl('band2', 'tc_glass', (*c, z), (*c, z + 1.6), R + 0.03, R + 0.03, 40, cap=False)
    for k in range(20): q = 2 * math.pi * k / 20; cyl('mul', 'frame', (c[0] + math.cos(q) * (R + 0.05), c[1] + math.sin(q) * (R + 0.05), 1.2), (c[0] + math.cos(q) * (R + 0.05), c[1] + math.sin(q) * (R + 0.05), 9.7), 0.05, 0.05, 6)
    cyl('eave', 'frame', (*c, 10.1), (*c, 10.3), R + 0.7, R + 0.7, 40); cyl('dome', 'roofgreen', (*c, 10.3), (*c, 12.6), R + 0.75, 0.6, 40); cyl('tip', 'roofgreen', (*c, 12.6), (*c, 13.0), 0.6, 0.1, 20)
    uv_all({'tc_panel': (4.0,)})
    merge_by_material(); export('tc_annex')


def gh_station():
    """기흥역 역사(로드뷰 2026-07, 위성사진): 길 쪽(서쪽, +X) 끝이 둥글게 말려 내려오는 은색 판, 북쪽(-Y)은 청록 유리벽, 기둥 위에 떠 있다. 길이 75, 깊이 42(남쪽 낮은 동 포함)."""
    clear(); Y0, Y1 = -21.0, 6.0; Z0, Z1 = 4.0, 20.5; R = (Z1 - Z0) / 2; cx = 37.5 - R; cz = Z0 + R
    prof = [(-37.5, Z1)] + [(x, Z1) for x in range(-34, 29, 3)]                                       # 지붕(동→서)
    prof += [(cx + math.cos(math.radians(q)) * R, cz + math.sin(math.radians(q)) * R) for q in range(90, -91, -10)]
    prof += [(x, Z0) for x in range(28, -31, -3)] + [(-31.0, Z0)]
    bm = bmesh.new()
    for i in range(len(prof)):                                                                        # 껍질(앞으로 0.9 m 튀어나온 테두리까지)
        (xa, za), (xb, zb) = prof[i], prof[(i + 1) % len(prof)]
        vs = [bm.verts.new(p) for p in ((xa, Y0, za), (xa, Y1, za), (xb, Y1, zb), (xb, Y0, zb))]; bm.faces.new(vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); obj_from_bm(bm, 'shell', 'steel')
    def inset(p, t):  # 테두리 안쪽 윤곽
        x, z = p; dx, dz = x - cx, z - cz
        if x > cx: d = math.hypot(dx, dz); return (cx + dx * (d - t) / d, cz + dz * (d - t) / d)
        return (max(x, -37.5 + t + (0 if z > cz else 6.5)), z - t if z > cz else z + t)
    for y, fl in ((Y0, 1), (Y1, -1)):                                                                 # 양 옆 테두리 띠
        bm = bmesh.new()
        for i in range(len(prof)):
            a, b = prof[i], prof[(i + 1) % len(prof)]; c, d = inset(b, 1.3), inset(a, 1.3)
            for yy in (y, y + fl * 0.02): bm.faces.new([bm.verts.new((q[0], yy, q[1])) for q in ((a, b, c, d) if yy == y else (d, c, b, a))])
            bm.faces.new([bm.verts.new(q) for q in ((d[0], y, d[1]), (c[0], y, c[1]), (c[0], y + fl * 0.9, c[1]), (d[0], y + fl * 0.9, d[1]))])
            bm.faces.new([bm.verts.new(q) for q in ((d[0], y + fl * 0.9, d[1]), (c[0], y + fl * 0.9, c[1]), (c[0], y, c[1]), (d[0], y, d[1]))])
        obj_from_bm(bm, 'rim', 'galv')
    ins = [inset(p, 1.3) for p in prof]
    for y, m, rev in ((Y0 + 0.85, 'g_4fa3a5', 0), (Y1 - 0.85, 'tc_panel', 1)):                         # 북쪽 유리벽, 남쪽 판벽
        bm = bmesh.new(); vs = [bm.verts.new((x, y, z)) for x, z in ins]; f = bm.faces.new(vs); f.normal_update()
        if (f.normal.y > 0) != bool(rev): f.normal_flip()
        obj_from_bm(bm, 'side', m)
    for z in (7.4, 10.6, 13.8, 17.0): hw = math.sqrt(max(0, (R - 1.3) ** 2 - (z - cz) ** 2)); x0 = -35.6 + (Z1 - z) * 0.35; box('fin', 'galv', ((x0 + cx + hw) / 2, Y0 + 0.75, z), (cx + hw - x0, 0.25, 0.16))
    x = -32.0
    while x < 36:
        hh = R - 1.3 if x < cx else math.sqrt(max(0, (R - 1.3) ** 2 - (x - cx) ** 2))
        if hh > 1: box('mul', 'frame', (x, Y0 + 0.78, cz), (0.08, 0.14, hh * 2))
        x += 2.0
    for i in range(1, len(prof) - 1, 2):                                                              # 판 이음매(가로)
        x, z = prof[i]
        if x < cx and z < cz: continue
        o = cyl('seam', 'frame', (x, Y0, z), (x, Y1, z), 0.035, 0.035, 6)
    for y in range(int(Y0) + 3, int(Y1), 3):                                                          # 판 이음매(세로)
        pts = [(x, y, z) for x, z in prof[:42] if not (x < cx and z < cz)]; tube_path('seam2', 'frame', pts, 0.03, 5)
    for yc in (-6.5, 3.0):                                                                            # 길 쪽 세로 창살 두 줄(지붕에서 앞면까지)
        for q in range(84, -8, -4):
            a = math.radians(q); box('vent', 'trim', (cx + math.cos(a) * (R + 0.03), yc, cz + math.sin(a) * (R + 0.03)), (0.10, 3.6, 0.42), rot=None)
    for x in (-27, -13, 1, 15, 28):
        for y in (-17, -7.5, 2): box('pier', 'w_conc_a9a8a2', (x, y, 1.5), (1.6, 2.4, 6.0))
    box('deck', 'w_conc_a9a8a2', (0, -7.5, 3.7), (58, 22, 0.7))
    box('south', 'tc_panel', (12.5, 13.5, 4.5), (30, 15, 11)); box('sroof', 'roof', (12.5, 13.5, 10.05), (29.6, 14.6, 0.1)); box('sglass', 'tc_glass', (27.53, 13.5, 4.0), (0.1, 11, 3.0))
    uv_all({'tc_panel': (4.0,), 'w_conc_a9a8a2': (4.0,)})
    merge_by_material(); export('gh_station')


# ───────────────────────── Poly Haven 모델 줄이기 ─────────────────────────
def import_ph(name, ratio, rot_z=0.0):
    clear(); d = os.path.join(SRC, name); bpy.ops.import_scene.gltf(filepath=os.path.join(d, name + '.gltf'))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH': o.select_set(False)
    o = join(meshes, name + '__' + name) if len(meshes) > 1 else meshes[0]; o.name = name + '__' + name
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    for x in list(bpy.context.scene.objects):
        if x.type != 'MESH': bpy.data.objects.remove(x)
    if ratio < 1:
        md = o.modifiers.new('dec', 'DECIMATE'); md.ratio = ratio; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier='dec')
    if rot_z: o.rotation_euler[2] = rot_z
    for f in os.listdir(os.path.join(d, 'textures')):
        if '_diff_' in f or '_nor_gl_' in f: shutil.copy(os.path.join(d, 'textures', f), os.path.join(OUT, 'Tex', f.replace('_1k', '')))
    export(name)


tc_main(); tc_annex(); gh_station()
signal_head(); street_lamp(); ped_fence(); bollard(); bus_shelter()
sign_post('sign_speed50', 'sign50')
import_ph('utility_box_01', 1.0); import_ph('utility_box_02', 1.0)  # 길가 배전함(Poly Haven, CC0)
print('ALL DONE')
