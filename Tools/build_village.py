"""마을의 집, 나무, 가로등, 선물, 수레, 땅 모델을 만들어 Assets/Art/Village에 FBX로 저장한다.

색은 꼭짓점 색에 넣는다. 알파가 0인 면은 빛을 받지 않고 스스로 빛난다(창문, 전구).
좌표는 유니티와 같다. x는 오른쪽, y는 위, z는 앞이고 길이는 미터다.
실행: blender -b --factory-startup --python Tools/build_village.py
"""
import functools
import math
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector, noise

OUT = Path(__file__).resolve().parent.parent / "Assets/Art/Village"
UV_METERS = 6  # 무늬 한 장이 덮는 길이
SMOOTH_ANGLE = math.radians(38)
# 유니티 좌표를 블렌더 좌표로 바꾼다.
TO_BLENDER = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))

SNOW, SNOW_BLUE = "F4F3FB", "DDE3F6"
WOOD, DARK_WOOD, BARK = "9C6A48", "5E4038", "7A5440"
IRON, STONE, BRICK = "3A3D55", "8E8AA3", "A8604F"
LEAF, LEAF_DARK = "3F7D5B", "2F6550"
RED, GREEN, GOLD, CREAM = "C8423F", "3E8159", "EDBB55", "F6E7CB"
WINDOW = "FFCF73"

# 루돌프가 도는 길. 반지름과 깊이는 RudolphPatrol의 radius, trackDepth와 같다. (미터)
TRACK_RADIUS, TRACK_DEPTH = 4.5, 0.07
TRACK_HALF_WIDTH = 0.66
WHEEL_OFFSET = 0.49  # 길 가운데에서 수레바퀴까지
PATH_TILE, CURB = "B3A6A8", "A39CAE"
PACKED_SNOW = (0.62, 0.66, 0.84)  # 밟혀 다져진 눈의 색. 눈 색에 곱한다.
# 길가 눈 둔덕. 트리 쪽(-1)과 바깥쪽(1)이 따로 흔들린다. (미터)
CART_ROOM = 0.6  # 길 가운데에서 이만큼은 수레가 지나가도록 눈을 두껍게 쌓지 않는다.
# 트리 쪽을 낮게 해서, 둥근 단 위에 트리가 선 것처럼 보이지 않게 한다.
BANK_RETREAT = {-1: 0.65, 1: 0.5}  # 눈 가장자리가 가장 멀리 물러나는 거리
BANK_LOW, BANK_HIGH = 0.02, {-1: 0.21, 1: 0.32}
# 트리 쪽에서 눈이 두툼한 구간: (방향(도), 양옆으로 퍼지는 각도, 두툼한 정도). 시작할 때 보이는 앞쪽(270도)은 평평하게 둔다.
INNER_BANKS = ((203, 52, 1), (333, 38, 0.9), (78, 34, 0.8))
# 눈에 파묻힌 통통한 덩어리: (트리에서 본 방향(도, 0은 오른쪽, 90은 앞), 트리에서의 거리, 반지름, 높이)
SNOW_LUMPS = (
    (227, 6.0, 0.5, 0.4), (235, 5.75, 0.34, 0.27), (219, 5.8, 0.25, 0.17),
    (157, 5.95, 0.46, 0.36), (165, 5.8, 0.3, 0.22),
    (49, 5.95, 0.5, 0.4), (57, 6.1, 0.34, 0.27), (42, 5.8, 0.25, 0.18),
)
BULBS = ("FF6B5E", "FFD36B", "7FD88F", "7CC4F2")


def linear(color):
    channels = [int(color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels]


class Model:
    def __init__(self, name):
        self.name, self.mesh, self.paints = name, bmesh.new(), []
        self.paint_of = self.mesh.faces.layers.int.new("paint")
        self.random = random.Random(name)
        self.smooth_angle = SMOOTH_ANGLE  # 이보다 많이 꺾인 모서리는 각지게 그린다.
        self.tint = None  # 꼭짓점 자리 (x, y, z)를 받아 색에 곱할 값을 주는 함수

    def add(self, part, color, move=(0, 0, 0), turn=(0, 0, 0), glow=False, vary=0.05):
        """부품을 붙인다. turn은 도, vary는 면마다 밝기가 달라지는 정도."""
        rotation = Euler([math.radians(a) for a in turn], "XYZ").to_matrix().to_4x4()
        part.transform(Matrix.Translation(move) @ rotation)
        vertices = {v: self.mesh.verts.new(v.co) for v in part.verts}
        for face in part.faces:
            copy = self.mesh.faces.new([vertices[v] for v in face.verts])
            shade = 1 if glow else 1 + self.random.uniform(-vary, vary)
            copy[self.paint_of] = len(self.paints)
            self.paints.append([min(1, c * shade) for c in linear(color)] + [0 if glow else 1])
        part.free()

    def save(self):
        bmesh.ops.transform(self.mesh, matrix=TO_BLENDER, verts=self.mesh.verts)
        bmesh.ops.reverse_faces(self.mesh, faces=self.mesh.faces)
        mesh = bpy.data.meshes.new(self.name)
        self.mesh.to_mesh(mesh)
        self.mesh.free()
        paint_of = [d.value for d in mesh.attributes["paint"].data]
        colors = mesh.color_attributes.new("Color", "FLOAT_COLOR", "CORNER")
        uv = mesh.uv_layers.new(name="UV")
        for face in mesh.polygons:
            side = max(range(3), key=lambda i: abs(face.normal[i]))
            a, b = [i for i in range(3) if i != side]
            for corner in face.loop_indices:
                at = mesh.vertices[mesh.loops[corner].vertex_index].co
                uv.data[corner].uv = (at[a] / UV_METERS, at[b] / UV_METERS)
                color = self.paints[paint_of[face.index]]
                if self.tint:
                    color = [c * t for c, t in zip(color, (*self.tint(-at.x, at.z, -at.y), 1))]
                colors.data[corner].color = color
        mesh.attributes.remove(mesh.attributes["paint"])
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        mesh.set_sharp_from_angle(angle=self.smooth_angle)
        mesh.calc_loop_triangles()
        print(f"[모델] {self.name} 삼각형 {len(mesh.loop_triangles)}")

        shape = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(shape)
        bpy.ops.object.select_all(action="DESELECT")
        shape.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(OUT / (self.name + ".fbx")), use_selection=True, object_types={"MESH"},
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL",
                                 colors_type="LINEAR", mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False)
        bpy.data.objects.remove(shape)


# ---- 부품 ----

def box(x, y, z, bevel=0.02, segments=1):
    part = bmesh.new()
    bmesh.ops.create_cube(part, size=1)
    bmesh.ops.scale(part, vec=(x, y, z), verts=part.verts)
    if bevel:
        bmesh.ops.bevel(part, geom=part.edges[:], offset=bevel, segments=segments, affect="EDGES", profile=0.5)
    return part


def ball(radius, detail=1, squash=1.0):
    part = bmesh.new()
    bmesh.ops.create_icosphere(part, subdivisions=detail, radius=radius)
    bmesh.ops.scale(part, vec=(1, squash, 1), verts=part.verts)
    return part


def rings(loops, close_start=True, close_end=True):
    """같은 수의 점으로 된 고리들을 차례로 이어 겉면을 만든다."""
    part = bmesh.new()
    loops = [[part.verts.new(p) for p in loop] for loop in loops]
    count = len(loops[0])
    for a, b in zip(loops, loops[1:]):
        for i in range(count):
            j = (i + 1) % count
            part.faces.new((a[i], b[i], b[j], a[j]))
    if close_start:
        part.faces.new(loops[0])
    if close_end:
        part.faces.new(loops[-1][::-1])
    bmesh.ops.recalc_face_normals(part, faces=part.faces)
    return part


def turned(profile, sides=12, wave=lambda i, step: (1, 0)):
    """(반지름, 높이) 점들을 세로축 둘레로 돌린다. wave는 자리마다 (반지름 배율, 높이 차이)를 준다."""
    loops = []
    for step, (radius, height) in enumerate(profile):
        loop = []
        for i in range(sides):
            angle = 2 * math.pi * i / sides
            grow, lift = wave(i, step)
            loop.append((math.cos(angle) * radius * grow, height + lift, math.sin(angle) * radius * grow))
        loops.append(loop)
    return rings(loops)


def tube(points, radius, sides=6, closed=False):
    points = [Vector(p) for p in points]
    loops = []
    for i, at in enumerate(points):
        before = points[i - 1] if i or closed else at
        after = points[(i + 1) % len(points)] if i + 1 < len(points) or closed else at
        along = (after - before).normalized()
        side = along.cross(Vector((0, 0, 1)) if abs(along.z) < 0.9 else Vector((0, 1, 0))).normalized()
        up = side.cross(along)
        loops.append([at + (side * math.cos(a) + up * math.sin(a)) * radius for a in (2 * math.pi * k / sides for k in range(sides))])
    if closed:
        loops.append(loops[0])
    part = rings(loops, not closed, not closed)
    if closed:
        bmesh.ops.remove_doubles(part, verts=part.verts, dist=1e-5)
    return part


def prism(outline, depth):
    """(x, y) 테두리를 앞뒤로 depth만큼 늘인다."""
    return rings([[(x, y, z) for x, y in outline] for z in (-depth / 2, depth / 2)])


def slab(top, bottom):
    """가로세로 점 배열 두 장 사이를 채운다."""
    part = bmesh.new()
    top = [[part.verts.new(p) for p in line] for line in top]
    bottom = [[part.verts.new(p) for p in line] for line in bottom]
    rows, columns = len(top), len(top[0])
    for grid in (top, bottom):
        for r in range(rows - 1):
            for c in range(columns - 1):
                part.faces.new((grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]))
    border = [(0, c) for c in range(columns)] + [(r, columns - 1) for r in range(1, rows)] \
        + [(rows - 1, c) for c in range(columns - 2, -1, -1)] + [(r, 0) for r in range(rows - 2, 0, -1)]
    for (r0, c0), (r1, c1) in zip(border, border[1:] + border[:1]):
        part.faces.new((top[r0][c0], top[r1][c1], bottom[r1][c1], bottom[r0][c0]))
    bmesh.ops.recalc_face_normals(part, faces=part.faces)
    return part


def bow(model, at, size, color=RED, turn=(0, 0, 0)):
    """두 고리와 매듭, 늘어진 끈."""
    base = Matrix.Translation(at) @ Euler([math.radians(a) for a in turn]).to_matrix().to_4x4()
    for side in (-1, 1):
        loop = ball(size * 0.5, 1)
        bmesh.ops.scale(loop, vec=(1, 0.62, 0.4), verts=loop.verts)
        loop.transform(base @ Matrix.Translation((side * size * 0.5, size * 0.1, 0)) @ Matrix.Rotation(side * 0.35, 4, "Z"))
        model.add(loop, color)
        tail = box(size * 0.26, size * 0.7, size * 0.1, 0)
        tail.transform(base @ Matrix.Translation((side * size * 0.24, -size * 0.38, 0)) @ Matrix.Rotation(side * 0.4, 4, "Z"))
        model.add(tail, color)
    knot = ball(size * 0.2, 1)
    knot.transform(base)
    model.add(knot, color)


def wreath(model, at, radius):
    circle = [(math.cos(a) * radius + at[0], math.sin(a) * radius + at[1], at[2]) for a in (2 * math.pi * k / 14 for k in range(14))]
    model.add(tube(circle, radius * 0.32, 6, True), LEAF, vary=0.2)
    for k in range(0, 14, 2):
        x, y, z = circle[k]
        model.add(ball(radius * 0.11, 1), RED if k % 4 else GOLD, (x, y, z + radius * 0.3))
    bow(model, (at[0], at[1] - radius, at[2] + radius * 0.35), radius * 0.7)


# ---- 모델 ----

def house(name, width, depth, wall, pitch, wall_color, door_color, trim):
    m = Model(name)
    slope = math.tan(math.radians(pitch))
    half, front = width / 2, depth / 2
    peak = wall + half * slope
    m.add(prism([(-half, 0), (half, 0), (half, wall), (0, peak), (-half, wall)], depth), wall_color)
    m.add(box(width + 0.16, 0.32, depth + 0.16, 0.05), STONE, (0, 0.16, 0))
    for x in (-half, half):
        for z in (-front, front):
            m.add(box(0.17, wall, 0.17, 0.02), trim, (x, wall / 2, z))
    for z in (-front, front):
        m.add(box(width, 0.15, 0.1, 0.02), trim, (0, wall, z))
        m.add(box(0.13, peak - wall - 0.1, 0.09, 0.02), trim, (0, (peak + wall) / 2 - 0.05, z))

    # 지붕과 그 위에 두껍게 쌓인 눈
    over, end = 0.38, front + 0.3
    run = half + over
    for side in (-1, 1):
        at = lambda u, lift: (side * u * run, peak - u * run * slope + lift)
        roof_top = [[(*at(u, 0.14), z) for z in (-end, end)] for u in (0, 1)]
        roof_bottom = [[(*at(u, 0.02), z) for z in (-end, end)] for u in (0, 1)]
        m.add(slab(roof_top, roof_bottom), DARK_WOOD)
        top, bottom = [], []
        for i in range(7):
            u = i / 6
            high, low = [], []
            for k in range(13):
                v = k / 12
                z = (v * 2 - 1) * (end + 0.05)
                bump = noise.noise((side * u * 3 + width * 7, v * 5, pitch))
                hang = 0.09 * (0.5 + 0.5 * math.sin(v * 21 + side)) if i == 6 else 0
                puff = 0.17 + 0.07 * bump + (0.05 if 0 < i < 6 else 0) - (0.07 if k in (0, 12) else 0)
                x, y = at(u + hang, 0.14 + puff)
                high.append((x, y, z))
                x, y = at(u + hang, 0.12)
                low.append((x, y, z))
            top.append(high)
            bottom.append(low)
        m.add(slab(top, bottom), SNOW, vary=0.015)
        for k in range(7):
            length = m.random.uniform(0.12, 0.34)
            x, y = at(1.03, 0.1)
            m.add(turned([(0.004, -length), (0.035, 0)], 5), SNOW_BLUE, (x, y, (k / 6 * 2 - 1) * (end - 0.15) + m.random.uniform(-0.1, 0.1)))
        # 처마 끝을 따라 건 전구. 앞쪽 삼각 지붕 테두리에도 이어진다.
        for k in range(8):
            u = (k + 0.5) / 8
            x, y = at(u, -0.06)
            m.add(ball(0.055, 1), BULBS[k % 4], (x, y, end + 0.03), glow=True)

    # 문
    m.add(box(1.04, 1.9, 0.12, 0.03), trim, (0, 0.95, front + 0.04))
    m.add(box(0.82, 1.72, 0.12, 0.03), door_color, (0, 0.92, front + 0.08))
    for x in (-0.2, 0.2):
        m.add(box(0.03, 1.6, 0.02, 0), DARK_WOOD, (x, 0.92, front + 0.145))
    m.add(ball(0.055, 1), GOLD, (0.3, 0.86, front + 0.18))
    wreath(m, (0, 1.35, front + 0.19), 0.2)
    m.add(box(1.3, 0.14, 0.5, 0.04), STONE, (0, 0.07, front + 0.3))
    m.add(box(1.5, 0.12, 0.42, 0.05, 2), SNOW, (0, 2.02, front + 0.2))
    m.add(box(1.36, 0.08, 0.36, 0.02), DARK_WOOD, (0, 1.94, front + 0.18))

    def window(x, y, z, turn, w=0.62, h=0.74):
        spin = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "Y")
        def put(part, color, glow=False):
            part.transform(spin)
            m.add(part, color, glow=glow)
        def at(part, dx, dy, dz):
            bmesh.ops.translate(part, vec=(dx, dy, dz), verts=part.verts)
            return part
        put(box(w + 0.18, h + 0.18, 0.1, 0.02), CREAM)
        put(at(box(w, h, 0.04, 0), 0, 0, 0.045), WINDOW, True)
        put(at(box(0.05, h, 0.05, 0), 0, 0, 0.06), CREAM)
        put(at(box(w, 0.05, 0.05, 0), 0, 0.04, 0.06), CREAM)
        put(at(box(w + 0.3, 0.09, 0.2, 0.03), 0, -h / 2 - 0.1, 0.08), trim)
        put(at(box(w + 0.26, 0.1, 0.18, 0.04, 2), 0, -h / 2 - 0.02, 0.09), SNOW)

    offset = (half + 0.52) / 2 + 0.03
    for x in (-offset, offset):
        window(x, 1.32, front + 0.03, 0, min(0.62, half - 0.8))
        window(math.copysign(half + 0.03, x), 1.32, 0, math.copysign(90, x), 0.8)
    m.add(turned([(0.3, -0.06), (0.3, 0.05)], 14), CREAM, (0, wall + 0.42 * (peak - wall), front + 0.05), (90, 0, 0))
    m.add(turned([(0.22, -0.02), (0.22, 0.03)], 14), WINDOW, (0, wall + 0.42 * (peak - wall), front + 0.1), (90, 0, 0), glow=True)

    # 굴뚝
    x = half * 0.52
    height = peak - x * slope
    m.add(box(0.5, 1.3, 0.5, 0.03), BRICK, (x, height + 0.4, -front * 0.35))
    m.add(box(0.62, 0.14, 0.62, 0.03), STONE, (x, height + 1.05, -front * 0.35))
    m.add(box(0.64, 0.2, 0.64, 0.09, 2), SNOW, (x, height + 1.2, -front * 0.35))
    m.save()


def pine_tiers(m, sides, tiers, base=0.75, top=3.25, wide=1.08, with_snow=True, move=(0, 0, 0), scale=1.0):
    step = (top - base) / tiers
    for i in range(tiers):
        radius = wide * (1 - i / tiers * 0.78) * scale
        low, high = (base + i * step * 0.94) * scale, (base + (i + 1.55) * step * 0.94) * scale
        rise = high - low
        droop = 0.07 * radius
        tips = lambda k, s: ((1.07, -droop) if k % 2 else (0.93, droop * 0.4)) if s == 3 else (1, 0)
        profile = [(0.02, high), (radius * 0.34, low + rise * 0.62), (radius * 0.7, low + rise * 0.26), (radius, low), (radius * 0.35, low + rise * 0.16)]
        m.add(turned(profile, sides, tips), LEAF if i % 2 else LEAF_DARK, move, vary=0.07)
        if with_snow:
            edge = lambda k, s: ((1.12, -0.09 * rise) if k % 3 == 0 else (0.94, 0.05 * rise)) if s in (2, 3) else (1, 0)
            cap = [(0.03, high + 0.05 * scale), (radius * 0.37, low + rise * 0.66), (radius * 0.63, low + rise * 0.4), (radius * 0.55, low + rise * 0.36)]
            m.add(turned(cap, sides, edge), SNOW, move, vary=0.015)


def pine(name, decorated):
    m = Model(name)
    bark = lambda i, step: (1.1 if i % 2 else 0.92, 0)
    m.add(turned([(0.3, 0), (0.21, 0.12), (0.18, 0.95)], 10, bark), BARK, vary=0.12)
    pine_tiers(m, 18, 4)
    m.add(turned([(0.62, 0), (0.5, 0.07), (0.2, 0.13)], 12), SNOW, vary=0.015)
    if decorated:
        star = [(math.cos(a) * r, math.sin(a) * r) for a, r in ((math.pi / 2 + math.pi * k / 5, 0.2 if k % 2 == 0 else 0.09) for k in range(10))]
        m.add(prism(star, 0.08), GOLD, (0, 3.6, 0), glow=True)
        for tier, count in ((0, 9), (1, 8), (2, 6)):
            step = 2.5 / 4
            radius = 1.08 * (1 - tier / 4 * 0.78)
            for k in range(count):
                angle = 2 * math.pi * (k + tier * 0.4) / count
                place = (math.cos(angle) * radius * 0.96, 0.75 + tier * step * 0.94 + 0.1, math.sin(angle) * radius * 0.96)
                m.add(ball(0.065, 1), BULBS[(k + tier) % 4], place, glow=True)
    m.save()


def lamp():
    m = Model("StreetLamp")
    m.add(turned([(0.2, 0), (0.2, 0.1), (0.13, 0.16), (0.1, 0.36), (0.055, 0.44), (0.05, 2.35), (0.09, 2.4), (0.09, 2.47), (0.05, 2.5)], 10), IRON)
    m.add(turned([(0.11, 2.5), (0.17, 2.88)], 6), WINDOW, glow=True)
    for k in range(6):
        a = 2 * math.pi * k / 6
        m.add(tube([(math.cos(a) * 0.115, 2.5, math.sin(a) * 0.115), (math.cos(a) * 0.178, 2.88, math.sin(a) * 0.178)], 0.014, 4), IRON)
    m.add(turned([(0.23, 2.88), (0.22, 2.93), (0.07, 3.06), (0.02, 3.16)], 6), IRON)
    m.add(turned([(0.2, 2.94), (0.19, 3.0), (0.09, 3.11), (0.02, 3.16)], 10), SNOW, vary=0.015)
    m.add(turned([(0.42, 0), (0.3, 0.08), (0.14, 0.12)], 10), SNOW, vary=0.015)
    wreath(m, (0, 1.95, 0.08), 0.2)
    m.save()


def gift_box(m, size, box_color, ribbon, move=(0, 0, 0), turn=0):
    spin = (0, turn, 0)
    def at(x, y, z):
        return Vector(move) + Euler((0, math.radians(turn), 0)).to_matrix() @ Vector((x, y, z))
    x, y, z = size
    m.add(box(x, y * 0.8, z, 0.02), box_color, at(0, y * 0.4, 0), spin)
    m.add(box(x * 1.08, y * 0.24, z * 1.08, 0.025), box_color, at(0, y * 0.86, 0), spin)
    m.add(box(x * 0.17, y * 1.0, z * 1.1, 0.01), ribbon, at(0, y * 0.5, 0), spin)
    m.add(box(x * 1.1, y * 1.0, z * 0.17, 0.01), ribbon, at(0, y * 0.5, 0), spin)
    bow(m, at(0, y * 1.08, 0), min(x, z) * 0.38, ribbon, spin)


def gifts():
    for name, size, color, ribbon in (("GiftRed", (0.55, 0.5, 0.55), RED, CREAM), ("GiftGreen", (0.7, 0.36, 0.5), GREEN, GOLD), ("GiftCream", (0.42, 0.6, 0.42), CREAM, RED)):
        m = Model(name)
        gift_box(m, size, color, ribbon)
        m.save()


def cart():
    m = Model("GiftCart")
    m.add(box(0.84, 0.08, 1.16, 0.02), WOOD, (0, 0.4, 0))
    for x in (-0.42, 0.42):
        for y in (0.52, 0.68):
            m.add(box(0.05, 0.13, 1.2, 0.02), RED, (x, y, 0))
        for z in (-0.52, 0.52):
            m.add(box(0.08, 0.46, 0.08, 0.02), DARK_WOOD, (x, 0.58, z))
        m.add(box(0.055, 0.055, 1.0, 0.015), WOOD, (x * 0.76, 0.6, 1.0))
        circle = [(x * 1.18, 0.3 + math.cos(a) * 0.27, math.sin(a) * 0.27) for a in (2 * math.pi * k / 16 for k in range(16))]
        m.add(tube(circle, 0.035, 5, True), DARK_WOOD)
        for k in range(3):
            m.add(box(0.035, 0.52, 0.045, 0), WOOD, (x * 1.18, 0.3, 0), (60 * k, 0, 0))
        m.add(ball(0.06, 1), GOLD, (x * 1.22, 0.3, 0))
    for z in (-0.56, 0.56):
        m.add(box(0.8, 0.26, 0.05, 0.02), RED, (0, 0.6, z))
    m.add(tube([(-0.36, 0.3, 0), (0.36, 0.3, 0)], 0.03, 6), DARK_WOOD)
    gift_box(m, (0.38, 0.4, 0.38), GREEN, GOLD, (-0.17, 0.45, 0.28), 12)
    gift_box(m, (0.34, 0.5, 0.34), CREAM, RED, (0.2, 0.45, 0.22), -10)
    gift_box(m, (0.5, 0.34, 0.42), RED, CREAM, (0.02, 0.45, -0.28), 6)
    gift_box(m, (0.28, 0.24, 0.28), GOLD, RED, (-0.02, 0.82, -0.28), 30)
    m.save()


def smooth(start, end, value):
    t = min(max((value - start) / (end - start), 0), 1)
    return t * t * (3 - 2 * t)


def around(x, z, size, seed):
    """트리 둘레를 따라가며 천천히 바뀌는 -1~1 사이 값. size가 클수록 자주 바뀐다."""
    far = math.hypot(x, z) or 1
    return noise.noise((x / far * size, z / far * size, seed))


def bank_edge(x, z, side):
    """길 가운데에서 눈 가장자리까지의 거리. side는 트리 쪽이 -1, 바깥쪽이 1이다."""
    return CART_ROOM + BANK_RETREAT[side] * smooth(-0.3, 0.45, around(x, z, 2.6, 40 + side)) + 0.04 * around(x, z, 7, 50 + side)


def snow_bank(x, z):
    """길가에 이불처럼 덮인 눈의 (길 가운데에서 눈 가장자리까지, 이 자리의 눈 높이, 0~1로 나타낸 두툼한 정도)."""
    distance = math.hypot(x, z)
    side = 1 if distance > TRACK_RADIUS else -1
    edge = bank_edge(x, z, side)
    if side < 0:
        here = math.degrees(math.atan2(z, x))
        thick = max(amount * (1 - smooth(0.35, 1, abs((here - angle + 180) % 360 - 180) / spread)) for angle, spread, amount in INNER_BANKS)
    else:
        thick = smooth(-0.2, 0.4, around(x, z, 2.2, 61) + 0.15 * around(x, z, 5, 71))
    top = BANK_LOW + (BANK_HIGH[side] - BANK_LOW) * thick
    rise = 0.42 - 0.18 * thick  # 길 쪽은 둥글게 솟고
    fall = 1.0 + 0.6 * smooth(-0.3, 0.3, around(x, z, 3, 80 + side))  # 반대쪽은 길게 낮아진다.
    into = abs(distance - TRACK_RADIUS) - edge
    lip = (1 - (1 - min(max(into / rise, 0), 1)) ** 2) ** 0.75
    height = top * lip * (1 - smooth(rise, rise + fall, into)) * (1 + 0.5 * noise.noise((x * 0.8, z * 0.8, 31)))
    for angle, far, radius, lump in SNOW_LUMPS:
        a = math.radians(angle)
        near = math.hypot(x - math.cos(a) * far, z - math.sin(a) * far) / radius
        height = max(height, height * 0.25 + lump * max(1 - near * near, 0) ** 0.75)  # 아래쪽은 눈에 묻힌다.
    return edge, height, thick


def track(x, z):
    """루돌프가 밟고 다닌 길의 (눈 높이, 다져진 정도). 가운데는 다져져 꺼지고 양옆으로 눈이 밀려 있다."""
    away = abs(math.hypot(x, z) - TRACK_RADIUS)
    edge, bank, thick = snow_bank(x, z)
    inside = 1 - smooth(edge - 0.06, edge + 0.45 - 0.37 * thick, away)  # 눈이 얇은 곳은 길과 서서히 섞인다.
    worn = smooth(-0.08, 0.12, noise.noise((x * 1.2, z * 1.2, 21)))  # 많이 닳은 자리는 바닥 타일보다 낮다.
    bottom = -TRACK_DEPTH + 0.014 - 0.034 * worn + 0.012 * noise.noise((x * 4, z * 4, 5))
    rut = max(0, 1 - abs(away - WHEEL_OFFSET) / 0.12)
    return (bottom - 0.02 * rut) * inside + bank, inside * (0.75 + 0.4 * rut)


def ground_height(x, z):
    """걸어 다니는 광장은 거의 평평하고, 그 바깥은 눈 언덕이다."""
    edge = (abs(x) ** 6 + abs(z) ** 6) ** (1 / 6)
    t = min(max((edge - 14.6) / 8, 0), 1)
    hill = t * t * (3 - 2 * t) * (2.0 + 1.6 * noise.noise((x * 0.09, z * 0.09, 3)))
    path, packed = track(x, z)
    return (0.025 * noise.noise((x * 0.35, z * 0.35, 0)) - 0.012) * (1 - min(packed, 1)) + path + hill


@functools.lru_cache(maxsize=None)
def snow_tint(x, y, z):
    """다져진 길과, 눈 둔덕이 바닥과 만나는 오목한 자리를 조금 어둡게 한다."""
    shade = track(x, z)[1]
    if 2.4 < math.hypot(x, z) < 6.8:
        beside = sum(ground_height(x + dx, z + dz) for dx, dz in ((0.16, 0), (-0.16, 0), (0, 0.16), (0, -0.16))) / 4
        shade = max(shade, 0.8 * smooth(0.004, 0.05, beside - ground_height(x, z)))
    return [1 + (packed - 1) * shade for packed in PACKED_SNOW]


def ground():
    m = Model("Ground")
    m.smooth_angle = math.pi
    sides, fine = 120, 240  # 길 주변만 촘촘하다.
    # 눈 가장자리에서 잰 거리. 줄이 가장자리 선을 따라가야 둔덕이 매끈하다.
    steps = (-0.06, 0, 0.035, 0.08, 0.14, 0.21, 0.3, 0.42, 0.56, 0.71, 0.87, 1.04, 1.23, 1.45)
    rows = [(sides, lambda x, z, r=r: r) for r in (0.7, 1.4)]
    rows += [(fine, lambda x, z, step=step: TRACK_RADIUS - bank_edge(x, z, -1) - step) for step in reversed(steps)]
    rows += [(fine, lambda x, z, away=away: TRACK_RADIUS + away) for away in (-0.45, -0.3, -0.15, 0, 0.15, 0.3, 0.45)]
    rows += [(fine, lambda x, z, step=step: TRACK_RADIUS + bank_edge(x, z, 1) + step) for step in steps]
    rows += [(sides, lambda x, z, r=r: r) for r in (7.4, 7.9, 8.6, 9.7, 10.9, 12.1, 13.3, 14.5, 15.7, 16.9, 18.1, 19.4, 20.8, 22.4, 24.4, 27, 31, 37, 46)]
    part = bmesh.new()
    loops = []
    for count, distance in rows:
        loop = []
        for i in range(count):
            x, z = math.cos(2 * math.pi * i / count), math.sin(2 * math.pi * i / count)
            r = distance(x, z)
            loop.append(part.verts.new((x * r, ground_height(x * r, z * r), z * r)))
        loops.append(loop)
    middle = part.verts.new((0, 0, 0))
    for i in range(sides):
        part.faces.new((middle, loops[0][(i + 1) % sides], loops[0][i]))
    for a, b in zip(loops, loops[1:]):
        few = min(len(a), len(b))
        for i in range(few):
            j = (i + 1) % few
            if len(a) == len(b):
                part.faces.new((a[i], a[j], b[j], b[i]))
            elif len(a) < len(b):  # 촘촘한 줄로 넘어간다.
                part.faces.new((a[i], a[j], b[2 * j], b[2 * i + 1], b[2 * i]))
            else:
                part.faces.new((a[2 * i], a[2 * i + 1], a[2 * j], b[j], b[i]))
    m.add(part, SNOW, vary=0)
    m.tint = snow_tint
    m.save()


def wedge(inner, outer, start, end, bottom, top, edge):
    """둥근 길을 따라 놓는 돌 하나. 윗면 테두리를 edge만큼 깎는다. 각도는 라디안."""
    middle, radius = (start + end) / 2, (inner + outer) / 2
    def loop(shrink, y):
        turn = shrink / radius
        return [(math.cos(a) * r, y, math.sin(a) * r) for r, a in (
            (inner + shrink, start + turn), (inner + shrink, middle), (inner + shrink, end - turn),
            (outer - shrink, end - turn), (outer - shrink, middle), (outer - shrink, start + turn))]
    return rings([loop(0, bottom), loop(0, top - edge), loop(edge, top)], close_start=False)


def path_tiles():
    """눈길 바닥에 깔린 타일. 눈에 다 덮이는 것은 만들지 않는다."""
    m = Model("PathTiles")
    rows, wide, gap = 3, 1.32, 0.035
    for row in range(rows):
        inner = TRACK_RADIUS - wide / 2 + wide / rows * row
        outer = inner + wide / rows
        count = round(2 * math.pi * inner / 0.52)
        for k in range(count):
            start, end = (2 * math.pi * (k + side + row * 0.5) / count for side in (0, 1))
            top = -TRACK_DEPTH + m.random.uniform(-0.006, 0.006)
            corners = [(math.cos(a) * r, math.sin(a) * r) for r in (inner, (inner + outer) / 2, outer) for a in (start, (start + end) / 2, end)]
            if min(ground_height(x, z) for x, z in corners) < top:
                m.add(wedge(inner + gap / 2, outer - gap / 2, start + gap / 2 / inner, end - gap / 2 / inner, top - 0.05, top, 0.012), PATH_TILE, vary=0.14)
    m.save()


def tree_curb():
    """트리 발치를 두르는 낮은 경계석. 군데군데 눈이 얹혀 있다."""
    m = Model("TreeCurb")
    inner, outer, count = 1.2, 1.46, 17
    for k in range(count):
        start, end = (2 * math.pi * (k + side) / count for side in (0.03, 0.97))
        top = 0.17 + m.random.uniform(-0.012, 0.012)
        m.add(wedge(inner, outer + m.random.uniform(-0.015, 0.015), start, end, -0.06, top, 0.03), CURB, vary=0.09)
        if k % 5 not in (1, 4):
            m.add(wedge(inner + 0.01, outer - 0.01, start - 0.02, end + 0.02, top - 0.02, top + m.random.uniform(0.04, 0.06), 0.035), SNOW, vary=0.01)
    m.save()


def forest():
    """광장 바깥 언덕의 나무들. 가까이 갈 수 없어 간단하게 만든다."""
    m = Model("Forest")
    spots = []
    while len(spots) < 40:
        angle, distance = m.random.uniform(0, 2 * math.pi), m.random.uniform(18, 33)
        x, z = distance * math.cos(angle), distance * math.sin(angle)
        if (abs(x) ** 6 + abs(z) ** 6) ** (1 / 6) > 17 and all(math.hypot(x - a, z - b) > 2.6 for a, b in spots):
            spots.append((x, z))
    for x, z in spots:
        size = m.random.uniform(1.0, 1.7)
        base = ground_height(x, z) - 0.1
        m.add(turned([(0.2 * size, 0), (0.17 * size, 0.9 * size)], 5), BARK, (x, base, z))
        pine_tiers(m, 7, 3, move=(x, base, z), scale=size)
    m.save()


def snow_pile():
    m = Model("SnowPile")
    for x, z, radius, squash in ((0, 0, 0.6, 0.42), (0.55, 0.1, 0.4, 0.45), (-0.5, 0.12, 0.42, 0.36)):
        m.add(ball(radius, 2, squash), SNOW, (x, 0, z), vary=0.01)
    m.save()


bpy.ops.wm.read_factory_settings(use_empty=True)
OUT.mkdir(parents=True, exist_ok=True)
house("HouseCream", 3.5, 2.8, 2.3, 42, "EAD2AE", RED, DARK_WOOD)
house("HouseRed", 3.5, 2.8, 2.3, 42, "B5564C", GREEN, CREAM)
house("HouseBlue", 3.1, 2.8, 2.7, 50, "6F8FB5", GOLD, CREAM)
house("HouseGreen", 3.1, 2.8, 2.7, 50, "7FA08A", RED, DARK_WOOD)
pine("Pine", False)
pine("PineDecorated", True)
lamp()
gifts()
cart()
ground()
path_tiles()
tree_curb()
forest()
snow_pile()
