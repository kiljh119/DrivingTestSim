# 도로주행 코스를 달리는 다른 차들(상표·로고 없는 흔한 국산 차 모양). 창 없이:
#   blender.exe -b --factory-startup --python Tools/Models/cars.py -- <내보낼 폴더>
# 차마다 car_<종류>.fbx 하나. 앞이 +Y, 위가 +Z, 차 길이 가운데가 원점, 바닥 z = 0.
# 오브젝트 이름은 "부분__재질". 바퀴는 wheelFL·wheelFR·wheelRL·wheelRR(원점 = 바퀴 중심)이고
# 깜빡이·브레이크등은 indFL·indFR·indRL·indRR·brakeL·brakeR 로 따로 둔다(게임이 켜고 끈다).
# 재질: paint(게임이 차마다 색을 입힘), cglass, trim, tire, rim, chrome, headlamp, taillamp, lampoff, plate, cargo
import bpy, bmesh, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else 'Assets/BusLicenseSim/Resources/Models')


def clear():
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)


def mat(n): return bpy.data.materials.get(n) or bpy.data.materials.new(n)


def obj(bm, name, m, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name + '__' + m, me); bpy.context.collection.objects.link(o); me.materials.append(mat(m)); o.location = loc
    for p in me.polygons: p.use_smooth = True
    return o


def box(name, m, c, s, bevel=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if bevel > 0: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', profile=0.5)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(c)); o = obj(bm, name, m)
    for p in o.data.polygons: p.use_smooth = False
    return o


def loft(name, sections, mats=None):
    """sections: [(y, [(x, z), ...]), ...] 같은 수의 점으로 된 닫힌 단면들을 이어 붙인다. mats(face 중심 z, y) → 재질 번호."""
    bm = bmesh.new(); rings = []
    for y, pts in sections: rings.append([bm.verts.new((x, y, z)) for x, z in pts])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            try: bm.faces.new((a[i], a[j], b[j], b[i]))
            except ValueError: pass
    for r in (rings[0], rings[-1]):
        try: bm.faces.new(r if r is rings[-1] else list(reversed(r)))
        except ValueError: pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    names = mats[0] if mats else ['paint']; o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for nm in names: me.materials.append(mat(nm))
    if mats:
        for p in me.polygons: p.material_index = mats[1](p.center.z, p.center.y)
    for p in me.polygons: p.use_smooth = True
    return o


def split_by_material(o, base):
    """재질이 여럿인 오브젝트를 재질마다 나눠 '부분__재질' 이름을 붙인다."""
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.mesh.separate(type='MATERIAL')
    for p in bpy.context.selected_objects:
        if p.data.materials: p.name = base + '__' + p.data.materials[0].name


def section(w, zb, zt, k=4.0, n=24, top_in=1.0):
    """초타원 단면: 반폭 w, 아래 zb, 위 zt. top_in < 1 이면 위로 갈수록 좁아진다(유리창 기울기)."""
    pts = []; zc = (zb + zt) / 2; hz = (zt - zb) / 2
    for i in range(n):
        a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a)
        x = math.copysign(abs(c) ** (2 / k), c) * w; z = math.copysign(abs(s) ** (2 / k), s) * hz
        if z > 0: x *= 1 - (1 - top_in) * (z / hz)
        pts.append((x, zc + z))
    return pts


def wheel(tag, x, y, R, W, spokes=5):
    """바퀴 하나: 원점이 바퀴 중심. 바깥쪽(림)이 +x 쪽(왼쪽 바퀴는 게임이 뒤집지 않도록 여기서 거울)."""
    out = 1 if x > 0 else -1; parts = []
    bm = bmesh.new(); seg = 28
    prof = [(-W / 2, R * 0.66), (-W / 2, R * 0.93), (-W / 2 + .03, R), (W / 2 - .03, R), (W / 2, R * 0.93), (W / 2, R * 0.66)]
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; rings.append([bm.verts.new((px * out, math.cos(a) * r, math.sin(a) * r)) for px, r in prof])
    for i in range(seg):
        a, b = rings[i], rings[(i + 1) % seg]
        for k in range(len(prof) - 1): bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); parts.append(obj(bm, 'wheel' + tag, 'tire', (x, y, R)))
    # 림: 오목한 원판 + 바큇살(돌아가는 게 보이게)
    bm = bmesh.new(); rr = R * 0.66
    bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=rr, radius2=rr * 0.92, depth=0.04)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Vector((0, 0, 1)).rotation_difference(Vector((out, 0, 0))).to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((out * (W / 2 - 0.06), 0, 0)))
    parts.append(obj(bm, 'wheel' + tag, 'trim', (x, y, R)))
    bm = bmesh.new()
    for k in range(spokes):
        a = 2 * math.pi * k / spokes; c, s = math.cos(a), math.sin(a)
        for v in bmesh.ops.create_cube(bm, size=1.0)['verts']:
            vx, vy, vz = v.co.x * 0.03, v.co.y * rr * 0.80, v.co.z * 0.07
            v.co = Vector((vx + out * (W / 2 - 0.025), (vy + rr * 0.45) * c - vz * s, (vy + rr * 0.45) * s + vz * c))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=rr * 0.22, radius2=rr * 0.22, depth=0.05)
    for v in bm.verts[-26:]:
        v.co = Vector((out * (W / 2 - 0.02) + v.co.z, v.co.x, v.co.y))
    parts.append(obj(bm, 'wheel' + tag, 'rim', (x, y, R)))
    return parts


def lamp(name, m, c, s): return box(name, m, c, s, 0.01)


def car(kind):
    """승용차 계열. 값은 흔한 국산 차 크기(m)."""
    D = {  # 길이, 폭, 높이, 축거, 바퀴 반지름, 앞 내민 길이, 앞유리 시작(앞에서), 지붕 끝(앞에서), 뒷모양(0 세단·1 해치·2 SUV·3 승합)
        'mini':    (3.60, 1.60, 1.52, 2.40, 0.29, 0.62, 1.05, 3.40, 1),
        'compact': (4.20, 1.78, 1.46, 2.62, 0.31, 0.85, 1.30, 3.85, 1),
        'sedan':   (4.88, 1.86, 1.45, 2.85, 0.33, 0.95, 1.55, 3.45, 0),
        'taxi':    (4.88, 1.86, 1.45, 2.85, 0.33, 0.95, 1.55, 3.45, 0),
        'suv':     (4.65, 1.88, 1.70, 2.76, 0.36, 0.92, 1.35, 4.45, 2),
        'van':     (5.15, 1.99, 1.78, 3.09, 0.34, 0.95, 0.95, 4.95, 3),
    }[kind]
    L, Wd, H, WB, R, OF, WS, RE, back = D; w = Wd / 2; yF = L / 2; yR = -L / 2
    yFA = yF - OF; yRA = yFA - WB; belt = {0: 0.92, 1: 0.95, 2: 1.06, 3: 1.02}[back] + (0.02 if kind == 'mini' else 0)
    def bottom(y):  # 바퀴집: 바퀴 위로 밑면을 올린다
        z = 0.20 + (0.04 if back >= 2 else 0)
        for ya in (yFA, yRA):
            d = abs(y - ya); ar = R + 0.06
            if d < ar: z = max(z, R + math.sqrt(ar * ar - d * d) * 0.92)
        return z
    def top(y):  # 아래 몸통 윗선(본닛·트렁크 높이)
        t = (y - yR) / L
        hood = belt - 0.08 - max(0, (y - (yF - 0.35))) * 0.55
        trunk = belt - (0.02 if back == 0 else 0) - max(0, ((yR + 0.25) - y)) * 0.5
        return min(hood, trunk) if back != 3 else belt - max(0, (y - (yF - 0.25))) * 0.9
    ys = []
    y = yR
    while y < yF - 1e-6: ys.append(y); y += 0.06
    ys.append(yF)
    def width(y):
        e = min(y - yR, yF - y); return w * (0.86 + 0.14 * min(1, e / 0.45)) if e < 0.45 else w
    secs = []
    for i, y in enumerate(ys):
        f = 0.985 if i in (0, len(ys) - 1) else 1.0
        secs.append((y, section(width(y) * f, bottom(y), top(y), 5.0, 28, 0.96)))
    loft('body__paint', secs)
    # 유리창 부분(그린하우스): 앞유리 아래 yA → 지붕 앞 yB … 지붕 뒤 yC → 뒷유리 아래 yD
    yA = yF - WS; yB = yA - (0.75 if back != 3 else 0.55) * (0.75 if back == 3 else 1); yC = yF - RE; yD = yC - {0: 0.62, 1: 0.18, 2: 0.10, 3: 0.08}[back]
    yD = max(yD, yR + 0.12)
    roof = H
    gh = []; n = 26
    for i in range(n + 1):
        y = yD + (yA - yD) * i / n
        if y > yB: z = belt + (roof - belt) * (yA - y) / (yA - yB)
        elif y < yC: z = belt + (roof - belt) * (y - yD) / max(.01, (yC - yD))
        else: z = roof
        z = max(z, belt + 0.02); gh.append((y, section(width(y) * 0.93, belt - 0.04, z, 6.0, 28, 0.80)))
    g = loft('glass', gh, (['cglass', 'paint', 'trim'], lambda zc, yc: 1 if zc > roof - 0.07 else 2 if abs(yc - (yA + yD) / 2 - 0.05) < 0.06 and zc > belt + 0.05 and back != 3 else 0))
    split_by_material(g, 'cabin')
    # 범퍼·그릴·등·번호판·거울
    box('bumperF', 'trim', (0, yF - 0.05, 0.36), (Wd * 0.92, 0.14, 0.20), 0.03); box('bumperR', 'trim', (0, yR + 0.05, 0.38), (Wd * 0.92, 0.14, 0.18), 0.03)
    box('grille', 'trim', (0, yF - 0.02, 0.58 if back != 3 else 0.62), (Wd * 0.48, 0.06, 0.16), 0.02)
    box('plateF', 'plate', (0, yF + 0.005, 0.40), (0.52, 0.02, 0.11)); box('plateR', 'plate', (0, yR - 0.005, 0.55 if back != 0 else 0.62), (0.52, 0.02, 0.11))
    zl = top(yF - 0.1) - 0.10
    for sx, t in ((-1, 'L'), (1, 'R')):
        lamp('head' + t, 'headlamp', (sx * w * 0.68, yF - 0.05, zl), (w * 0.42, 0.12, 0.10))
        lamp('ind' + 'F' + t, 'lampoff', (sx * w * 0.90, yF - 0.07, zl - 0.03), (0.10, 0.10, 0.06))
        zt = top(yR + 0.1) - 0.08 if back == 0 else belt - 0.05
        lamp('tail' + t, 'taillamp', (sx * w * 0.74, yR + 0.07, zt), (w * 0.40, 0.08, 0.10))
        lamp('brake' + t, 'lampoff', (sx * w * 0.66, yR + 0.05, zt + 0.01), (w * 0.24, 0.06, 0.07))
        lamp('ind' + 'R' + t, 'lampoff', (sx * w * 0.92, yR + 0.08, zt - 0.08), (0.12, 0.06, 0.05))
        box('mirror' + t, 'paint', (sx * (w + 0.09), yA - 0.10, belt + 0.10), (0.16, 0.08, 0.11), 0.02)
        box('sill' + t, 'trim', (sx * (width((yFA + yRA) / 2) - 0.01), (yFA + yRA) / 2, 0.26), (0.04, WB - 2 * R - 0.15, 0.08))
        box('handle' + t + '1', 'chrome', (sx * (w + 0.005), yFA - R - 0.55, belt - 0.12), (0.02, 0.16, 0.03))
        if back != 3 or True: box('handle' + t + '2', 'chrome', (sx * (w + 0.005), yRA + R + 0.45, belt - 0.12), (0.02, 0.16, 0.03))
    if kind == 'taxi':  # 지붕 위 갓등(글씨 없음)과 문짝 띠
        box('taxiSign', 'headlamp', (0, (yB + yC) / 2, roof + 0.10), (0.62, 0.22, 0.18), 0.04)
        for sx in (-1, 1): box('taxiBand' + str(sx), 'cargo', (sx * (w + 0.004), (yFA + yRA) / 2, belt - 0.26), (0.01, WB - 2 * R, 0.10))
    if back == 2:
        for sx in (-1, 1): box('rail' + str(sx), 'trim', (sx * w * 0.70, (yB + yC) / 2, roof + 0.03), (0.04, (yB - yC) * 0.9, 0.04))
    for tag, x, y in (('FL', -w + 0.12, yFA), ('FR', w - 0.12, yFA), ('RL', -w + 0.12, yRA), ('RR', w - 0.12, yRA)):
        wheel(tag, x, y, R, 0.22 if kind != 'mini' else 0.17, 5 if kind in ('sedan', 'compact', 'taxi') else 6)


def truck():
    """1톤 트럭(캡오버, 짐칸 난간). 길이 5.1, 폭 1.74."""
    L, Wd, R = 5.10, 1.74, 0.30; w = Wd / 2; yF = L / 2; yR = -L / 2; yFA = yF - 0.95; yRA = yFA - 2.64
    secs = []
    for i in range(17):
        y = yF - 1.75 + 1.75 * i / 16; e = yF - y
        top_z = 1.97 - max(0, 0.25 - e) * 0.6; bot = 0.42 if abs(y - yFA) > R + 0.05 else R + 0.38
        secs.append((y, section(w * (0.97 if e > 0.1 else 0.93), bot, top_z, 7.0, 28, 0.93)))
    c = loft('cab', secs, (['paint', 'cglass'], lambda zc, yc: 1 if zc > 1.22 and zc < 1.85 and (yc > yF - 0.20 or yc > yF - 1.45) and yc < yF - 0.02 else 0))
    split_by_material(c, 'cab')
    box('chassis', 'trim', (0, (yR + yF - 1.75) / 2, 0.52), (0.85, yF - 1.75 - yR, 0.18))
    bedL = yF - 1.85 - yR; yb = yR + bedL / 2
    box('bed', 'cargo', (0, yb, 0.78), (Wd, bedL, 0.06))
    for sx in (-1, 1): box('gate' + str(sx), 'cargo', (sx * (w - 0.02), yb, 1.02), (0.04, bedL, 0.44), 0.01)
    box('gateR', 'cargo', (0, yR + 0.02, 1.02), (Wd, 0.04, 0.44), 0.01); box('gateF', 'cargo', (0, yF - 1.83, 1.20), (Wd, 0.05, 0.80), 0.01)
    box('bumperF', 'trim', (0, yF - 0.02, 0.48), (Wd * 0.96, 0.10, 0.18), 0.02); box('plateF', 'plate', (0, yF + 0.01, 0.50), (0.52, 0.02, 0.11)); box('plateR', 'plate', (0, yR - 0.01, 0.62), (0.52, 0.02, 0.11))
    for sx, t in ((-1, 'L'), (1, 'R')):
        lamp('head' + t, 'headlamp', (sx * w * 0.70, yF - 0.02, 0.78), (0.30, 0.06, 0.14)); lamp('indF' + t, 'lampoff', (sx * w * 0.90, yF - 0.02, 0.62), (0.10, 0.06, 0.06))
        lamp('tail' + t, 'taillamp', (sx * w * 0.72, yR - 0.01, 0.62), (0.30, 0.04, 0.10)); lamp('brake' + t, 'lampoff', (sx * w * 0.62, yR - 0.02, 0.62), (0.12, 0.04, 0.08)); lamp('indR' + t, 'lampoff', (sx * w * 0.88, yR - 0.02, 0.62), (0.10, 0.04, 0.08))
        box('mirror' + t, 'trim', (sx * (w + 0.18), yF - 0.25, 1.45), (0.06, 0.06, 0.26), 0.01)
        box('step' + t, 'trim', (sx * (w - 0.05), yF - 0.55, 0.40), (0.12, 0.45, 0.04))
    for tag, x, y in (('FL', -w + 0.13, yFA), ('FR', w - 0.13, yFA), ('RL', -w + 0.17, yRA), ('RR', w - 0.17, yRA)):
        wheel(tag, x, y, R, 0.20, 6)


def export(name):
    for o in bpy.data.objects: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, bake_space_transform=True, add_leaf_bones=False, object_types={'MESH'})


for k in ('mini', 'compact', 'sedan', 'taxi', 'suv', 'van'):
    clear(); car(k); export('car_' + k); print('CAR', k, len(bpy.data.objects))
clear(); truck(); export('car_truck'); print('CAR truck', len(bpy.data.objects))
