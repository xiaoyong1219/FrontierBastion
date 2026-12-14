import bpy
import bmesh
import math
import os
from mathutils import Vector

OUT_DIR = r"d:\develop\parttime\FrontierBastion\UnityProject\Assets\_Project\Models\BlenderArch"
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_mat(name, base_color, roughness=0.65, metallic=0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    return mat


def add_uv_box_projection(obj, scale=0.45):
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)
    bm.to_mesh(mesh)
    bm.free()


def create_beveled_box(name, loc, size, mat, bevel_width=0.03, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel_width > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel_width
        mod.segments = 2
        bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.data.materials.append(mat)
    add_uv_box_projection(obj, 0.45)
    return obj


def create_cylinder(name, loc, radius, depth, mat, segments=16, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=segments, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    add_uv_box_projection(obj, 0.5)
    return obj


def build_curved_gable_roof(prefix, center_loc, width_x, depth_y, roof_h, mat_tile, mat_wood, tile_rows_x=16):
    """
    宋式悬山/歇山凹曲瓦顶（带独立半圆柱筒瓦脊与檐下木椽子），精准复刻设计图中的清雅宋式民居灰青瓦顶！
    """
    objs = []
    cx, cy, cz = center_loc
    bm = bmesh.new()
    seg_x, seg_y = 18, 14
    verts_top, verts_bot = [], []

    def roof_z(nx, ny):
        ay = abs(ny)
        concave = (max(0.0, 1.0 - ay) ** 1.42) * roof_h
        eave_lift = (ay ** 3.6) * roof_h * 0.08
        end_lift = (abs(nx) ** 3.0) * (ay ** 2.0) * roof_h * 0.14
        return cz + concave + eave_lift + end_lift

    for iy in range(seg_y + 1):
        ny = (iy / seg_y) * 2.0 - 1.0
        rt, rb = [], []
        for ix in range(seg_x + 1):
            nx = (ix / seg_x) * 2.0 - 1.0
            px = cx + nx * (width_x * 0.5)
            py = cy + ny * (depth_y * 0.5)
            pz = roof_z(nx, ny)
            rt.append(bm.verts.new((px, py, pz)))
            rb.append(bm.verts.new((px, py, pz - 0.14)))
        verts_top.append(rt)
        verts_bot.append(rb)

    for iy in range(seg_y):
        for ix in range(seg_x):
            bm.faces.new((verts_top[iy][ix], verts_top[iy][ix + 1], verts_top[iy + 1][ix + 1], verts_top[iy + 1][ix]))
            bm.faces.new((verts_bot[iy][ix], verts_bot[iy + 1][ix], verts_bot[iy + 1][ix + 1], verts_bot[iy][ix + 1]))

    for ix in range(seg_x):
        bm.faces.new((verts_bot[0][ix], verts_bot[0][ix + 1], verts_top[0][ix + 1], verts_top[0][ix]))
        bm.faces.new((verts_top[seg_y][ix], verts_top[seg_y][ix + 1], verts_bot[seg_y][ix + 1], verts_bot[seg_y][ix]))
    for iy in range(seg_y):
        bm.faces.new((verts_top[iy][0], verts_top[iy + 1][0], verts_bot[iy + 1][0], verts_bot[iy][0]))
        bm.faces.new((verts_bot[iy][seg_x], verts_bot[iy + 1][seg_x], verts_top[iy + 1][seg_x], verts_top[iy][seg_x]))

    mesh = bpy.data.meshes.new(f"{prefix}_RoofShell")
    bm.to_mesh(mesh)
    bm.free()
    shell_obj = bpy.data.objects.new(f"{prefix}_RoofShell", mesh)
    bpy.context.collection.objects.link(shell_obj)
    shell_obj.data.materials.append(mat_tile)
    for p in shell_obj.data.polygons:
        p.use_smooth = True
    add_uv_box_projection(shell_obj, 0.55)
    objs.append(shell_obj)

    # 独立筒瓦脊（Barrel Tile Ribs）
    bm_ribs = bmesh.new()
    rib_r = max(0.032, width_x / (tile_rows_x * 6.0))
    for i in range(tile_rows_x + 1):
        nx = -0.94 + (i / tile_rows_x) * 1.88
        for side in (-1.0, 1.0):
            prev_ring = None
            for s in range(6):
                t = s / 5.0
                ny = side * (0.04 + t * 0.96)
                px = cx + nx * (width_x * 0.5)
                py = cy + ny * (depth_y * 0.5)
                pz = roof_z(nx, ny) + rib_r * 0.65
                ring = []
                for k in range(5):
                    ang = (k / 4.0) * math.pi
                    ring.append(bm_ribs.verts.new((px + math.cos(ang) * rib_r, py, pz + math.sin(ang) * rib_r)))
                if prev_ring is not None:
                    for k in range(4):
                        bm_ribs.faces.new((prev_ring[k], prev_ring[k + 1], ring[k + 1], ring[k]))
                prev_ring = ring

    rib_mesh = bpy.data.meshes.new(f"{prefix}_TileRibs")
    bm_ribs.to_mesh(rib_mesh)
    bm_ribs.free()
    rib_obj = bpy.data.objects.new(f"{prefix}_TileRibs", rib_mesh)
    bpy.context.collection.objects.link(rib_obj)
    rib_obj.data.materials.append(mat_tile)
    add_uv_box_projection(rib_obj, 0.6)
    objs.append(rib_obj)

    # 正脊与两端微微上翘的脊吻
    ridge = create_beveled_box(f"{prefix}_MainRidge", (cx, cy, cz + roof_h + 0.14), (width_x * 1.01, 0.24, 0.28), mat_tile, 0.04)
    objs.append(ridge)
    for sx in (-1.0, 1.0):
        fin = create_beveled_box(
            f"{prefix}_Finial_{'L' if sx < 0 else 'R'}",
            (cx + sx * width_x * 0.49, cy, cz + roof_h + 0.34),
            (0.28, 0.22, 0.44),
            mat_tile,
            0.03,
            rot=(0, sx * -0.18, 0),
        )
        objs.append(fin)

    # 檐下木椽子（Exposed Rafters）
    for i in range(9):
        nx = -0.88 + (i / 8.0) * 1.76
        px = cx + nx * (width_x * 0.5)
        for sy in (-1.0, 1.0):
            py = cy + sy * (depth_y * 0.43)
            pz = roof_z(nx, sy * 0.88) - 0.18
            objs.append(create_beveled_box(f"{prefix}_Raf_{i}_{int(sy)}", (px, py, pz), (0.11, 0.55, 0.12), mat_wood, 0.015, rot=(sy * 0.22, 0, 0)))

    return objs


def join_objects(objs, final_name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = final_name
    return obj


def export_fbx(filename):
    path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
    )
    print(f"[Blender4.2] Exported -> {path}")


# ==============================================================================
# 1. 宋式石拱桥（Blender_SongStoneArchBridge.fbx）
# 跨度 16m，宽 4.6m，高 4.0m，带真实半圆石券拱圈、拱肩石砌、阶梯拱面与雕刻石栏柱！
# ==============================================================================
def build_song_stone_arch_bridge():
    clear_scene()
    mat_stone = get_or_create_mat("MAT_SongStone", (0.58, 0.60, 0.62), 0.78)
    mat_trim = get_or_create_mat("MAT_SongStoneTrim", (0.48, 0.50, 0.52), 0.72)
    mat_road = get_or_create_mat("MAT_SongRoad", (0.64, 0.62, 0.56), 0.85)

    objs = []
    span = 16.0
    half_span = span * 0.5
    width = 4.6
    arch_r = 4.6
    deck_crown_z = 3.65

    def deck_z(x):
        t = min(1.0, abs(x) / half_span)
        return 0.45 + (1.0 - t * t) * (deck_crown_z - 0.45)

    def arch_underside_z(x):
        if abs(x) >= arch_r:
            return -1.4
        return 0.1 + math.sqrt(max(0.0, arch_r * arch_r - x * x)) * 0.62

    # 1) 构造精确带半圆洞的石桥主体拱肩（Spandrel & Vault Mesh）
    bm = bmesh.new()
    segs = 32
    xs = [-half_span + (i / segs) * span for i in range(segs + 1)]
    half_w = width * 0.5

    front_top, front_bot, back_top, back_bot = [], [], [], []
    for x in xs:
        zt = deck_z(x)
        zb = arch_underside_z(x)
        front_top.append(bm.verts.new((x, -half_w, zt)))
        front_bot.append(bm.verts.new((x, -half_w, zb)))
        back_top.append(bm.verts.new((x, half_w, zt)))
        back_bot.append(bm.verts.new((x, half_w, zb)))

    for i in range(segs):
        # 两侧外立面
        bm.faces.new((front_bot[i], front_bot[i + 1], front_top[i + 1], front_top[i]))
        bm.faces.new((back_top[i], back_top[i + 1], back_bot[i + 1], back_bot[i]))
        # 顶面桥路
        bm.faces.new((front_top[i], front_top[i + 1], back_top[i + 1], back_top[i]))
        # 拱腹内壁
        bm.faces.new((back_bot[i], back_bot[i + 1], front_bot[i + 1], front_bot[i]))

    # 两端封口
    bm.faces.new((back_bot[0], front_bot[0], front_top[0], back_top[0]))
    bm.faces.new((front_bot[segs], back_bot[segs], back_top[segs], front_top[segs]))

    mesh = bpy.data.meshes.new("BridgeMainArch")
    bm.to_mesh(mesh)
    bm.free()
    arch_obj = bpy.data.objects.new("BridgeMainArch", mesh)
    bpy.context.collection.objects.link(arch_obj)
    arch_obj.data.materials.append(mat_stone)
    add_uv_box_projection(arch_obj, 0.35)
    objs.append(arch_obj)

    # 2) 拱券外圈凸显的楔形石拱砖（Voussoir Arch Ring Stones）
    voussoirs = 19
    for i in range(voussoirs):
        ang = math.pi * (0.06 + (i / (voussoirs - 1)) * 0.88)
        vx = math.cos(ang) * (arch_r + 0.16)
        vz = 0.1 + math.sin(ang) * (arch_r * 0.62 + 0.18)
        for sy in (-1.0, 1.0):
            objs.append(
                create_beveled_box(
                    f"Voussoir_{i}_{int(sy)}",
                    (vx, sy * (half_w + 0.08), vz),
                    (0.56, 0.28, 0.72),
                    mat_trim,
                    0.03,
                    rot=(0.0, ang - math.pi * 0.5, 0.0),
                )
            )

    # 3) 拱桥石阶踏步（Stepped Cobblestone Deck）
    steps = 26
    for i in range(steps):
        x = -half_span * 0.94 + (i / (steps - 1)) * (span * 0.94)
        z = deck_z(x) + 0.05
        dx = 0.05
        slope = math.atan2(deck_z(x + dx) - deck_z(x - dx), 2.0 * dx)
        objs.append(create_beveled_box(f"BridgeStep_{i}", (x, 0.0, z), (0.62, width - 0.56, 0.16), mat_road, 0.025, rot=(0.0, -slope, 0.0)))

    # 4) 两侧宋式石栏杆、望柱（含圆石莲花柱头）与栏板！
    post_count = 9
    for sy in (-1.0, 1.0):
        py = sy * (half_w - 0.16)
        for i in range(post_count):
            px = -half_span * 0.92 + (i / (post_count - 1)) * (span * 0.92)
            pz = deck_z(px)
            # 望柱身 + 柱头莲座圆球
            objs.append(create_beveled_box(f"Post_{int(sy)}_{i}", (px, py, pz + 0.58), (0.30, 0.30, 1.18), mat_trim, 0.03))
            objs.append(create_beveled_box(f"PostCap_{int(sy)}_{i}", (px, py, pz + 1.24), (0.36, 0.36, 0.22), mat_stone, 0.05))
            # 望柱之间的石栏板与扶手
            if i < post_count - 1:
                nx = -half_span * 0.92 + ((i + 1) / (post_count - 1)) * (span * 0.92)
                nz = deck_z(nx)
                mx = (px + nx) * 0.5
                mz = (pz + nz) * 0.5
                seg_len = math.hypot(nx - px, nz - pz)
                tilt = math.atan2(nz - pz, nx - px)
                objs.append(create_beveled_box(f"RailPanel_{int(sy)}_{i}", (mx, py, mz + 0.42), (seg_len, 0.18, 0.72), mat_stone, 0.02, rot=(0.0, -tilt, 0.0)))
                objs.append(create_beveled_box(f"Handrail_{int(sy)}_{i}", (mx, py, mz + 0.88), (seg_len + 0.06, 0.28, 0.16), mat_trim, 0.03, rot=(0.0, -tilt, 0.0)))

    # 5) 两侧桥墩防撞石基
    for sx in (-1.0, 1.0):
        objs.append(create_beveled_box(f"Abutment_{int(sx)}", (sx * (half_span - 1.2), 0.0, -0.8), (3.4, width + 0.7, 2.2), mat_trim, 0.05))

    join_objects(objs, "SongStoneArchBridge")
    export_fbx("Blender_SongStoneArchBridge.fbx")


# ==============================================================================
# 2. 宋式河畔水车磨坊（Blender_SongWaterwheelMill.fbx）
# 关键：主体建筑与旋转水车轮（Waterwheel_Rotor）分成两个独立子对象导出，Unity 中直接旋转水车！
# ==============================================================================
def build_song_waterwheel_mill():
    clear_scene()
    mat_stone = get_or_create_mat("MAT_SongStone", (0.52, 0.55, 0.58), 0.80)
    mat_wood = get_or_create_mat("MAT_SongTimber", (0.42, 0.26, 0.15), 0.65)
    mat_plaster = get_or_create_mat("MAT_SongPlaster", (0.84, 0.80, 0.72), 0.88)
    mat_tile = get_or_create_mat("MAT_SongRoofTile", (0.34, 0.37, 0.40), 0.62)
    mat_glow = get_or_create_mat("MAT_SongWindowGlow", (1.0, 0.74, 0.30), 0.20)
    mat_iron = get_or_create_mat("MAT_SongIron", (0.20, 0.21, 0.23), 0.42, 0.80)

    body_objs = []

    # 1) 石砌河岸防潮台基（高 1.6m，深扎河床不悬空）
    body_objs.append(create_beveled_box("MillStoneBase", (0.0, 0.0, 0.2), (6.8, 5.4, 2.4), mat_stone, 0.05))
    body_objs.append(create_beveled_box("MillPlinth", (0.0, 0.0, 1.5), (7.1, 5.7, 0.28), mat_stone, 0.04))

    # 2) 白墙灰泥主房体 + 木骨结构柱梁
    body_objs.append(create_beveled_box("MillHallWall", (0.0, 0.0, 3.1), (6.2, 4.8, 3.0), mat_plaster, 0.02))
    for sx in (-3.1, 0.0, 3.1):
        for sy in (-2.4, 2.4):
            body_objs.append(create_beveled_box(f"Col_{sx}_{sy}", (sx, sy, 3.1), (0.28, 0.28, 3.15), mat_wood, 0.02))
    body_objs.append(create_beveled_box("MidBeamF", (0.0, -2.42, 2.55), (6.3, 0.16, 0.18), mat_wood, 0.015))
    body_objs.append(create_beveled_box("TopBeamF", (0.0, -2.42, 4.55), (6.4, 0.22, 0.22), mat_wood, 0.02))

    # 木门、暖光木格窗与粮袋货架
    body_objs.append(create_beveled_box("MillDoor", (-1.1, -2.44, 2.65), (1.35, 0.16, 2.1), mat_wood, 0.02))
    body_objs.append(create_beveled_box("MillWindow", (1.4, -2.44, 3.25), (1.45, 0.12, 1.05), mat_glow, 0.01))
    body_objs.append(create_beveled_box("WindowMullionH", (1.4, -2.49, 3.25), (1.50, 0.08, 0.09), mat_wood, 0.01))
    body_objs.append(create_beveled_box("WindowMullionV", (1.4, -2.49, 3.25), (0.09, 0.08, 1.10), mat_wood, 0.01))

    # 附建小木储粮棚（靠河侧上方）
    body_objs.append(create_beveled_box("MillShedWall", (-3.8, 0.3, 2.45), (1.7, 3.6, 1.8), mat_wood, 0.03))
    body_objs.extend(build_curved_gable_roof("MillShedRoof", (-3.8, 0.3, 3.35), 2.3, 4.2, 0.9, mat_tile, mat_wood, tile_rows_x=7))

    # 石砌烟囱（供冒出袅袅炊烟！）
    body_objs.append(create_beveled_box("MillChimney", (-2.1, 1.6, 5.4), (0.78, 0.78, 2.6), mat_stone, 0.04))
    body_objs.append(create_beveled_box("ChimneyCap", (-2.1, 1.6, 6.75), (0.98, 0.98, 0.18), mat_stone, 0.03))

    # 宋式灰青凹曲筒瓦大屋顶
    body_objs.extend(build_curved_gable_roof("MillMainRoof", (0.0, 0.0, 4.65), 8.2, 6.8, 2.45, mat_tile, mat_wood, tile_rows_x=16))

    # 水车木轴支架与木槽引水道（Water Flume）
    wheel_center = (3.85, 0.0, 2.15)
    body_objs.append(create_beveled_box("FlumeTrough", (3.85, 2.6, 3.85), (0.85, 3.4, 0.45), mat_wood, 0.02))
    body_objs.append(create_beveled_box("AxleBracket", (4.55, 0.0, 1.1), (0.35, 0.65, 2.6), mat_wood, 0.02))
    body_objs.append(create_cylinder("WheelAxle", (3.7, 0.0, 2.15), 0.24, 2.2, mat_iron, 12, rot=(0.0, math.pi * 0.5, 0.0)))

    body_joined = join_objects(body_objs, "SongWaterwheelMill_Body")

    # 3) 独立旋转大水车（Waterwheel_Rotor，原点正好位于轮轴中心，方便 Unity 绕本地 X 轴旋转！）
    wheel_objs = []
    wheel_r = 2.05
    spokes = 12
    # 中心木毂
    wheel_objs.append(create_cylinder("WheelHub", wheel_center, 0.42, 0.92, mat_wood, 14, rot=(0.0, math.pi * 0.5, 0.0)))
    wheel_objs.append(create_cylinder("WheelIronBand", wheel_center, 0.45, 0.20, mat_iron, 14, rot=(0.0, math.pi * 0.5, 0.0)))

    # 双层外轮辋 + 12 根辐条 + 12 块木水斗浆叶
    for i in range(spokes):
        ang = (i / spokes) * math.pi * 2.0
        ca, sa = math.cos(ang), math.sin(ang)
        # 辐条（从圆心到外缘）
        sx = wheel_center[0]
        sy = wheel_center[1] + ca * (wheel_r * 0.5)
        sz = wheel_center[2] + sa * (wheel_r * 0.5)
        wheel_objs.append(
            create_beveled_box(
                f"Spoke_{i}",
                (sx, sy, sz),
                (0.14, wheel_r, 0.14),
                mat_wood,
                0.015,
                rot=(ang, 0.0, 0.0),
            )
        )
        # 外轮缘木弧段（双侧）
        next_ang = ((i + 1) / spokes) * math.pi * 2.0
        mid_ang = (ang + next_ang) * 0.5
        rim_seg_len = 2.0 * wheel_r * math.sin(math.pi / spokes) + 0.08
        for side_x in (-0.36, 0.36):
            ry = wheel_center[1] + math.cos(mid_ang) * wheel_r
            rz = wheel_center[2] + math.sin(mid_ang) * wheel_r
            wheel_objs.append(
                create_beveled_box(
                    f"Rim_{i}_{side_x}",
                    (wheel_center[0] + side_x, ry, rz),
                    (0.14, 0.24, rim_seg_len),
                    mat_wood,
                    0.015,
                    rot=(mid_ang, 0.0, 0.0),
                )
            )
        # 水斗浆叶（Paddles）
        py = wheel_center[1] + ca * (wheel_r + 0.12)
        pz = wheel_center[2] + sa * (wheel_r + 0.12)
        wheel_objs.append(
            create_beveled_box(
                f"Paddle_{i}",
                (wheel_center[0], py, pz),
                (0.84, 0.44, 0.09),
                mat_wood,
                0.015,
                rot=(ang + 0.32, 0.0, 0.0),
            )
        )

    wheel_joined = join_objects(wheel_objs, "Waterwheel_Rotor")
    # 将旋转中心移到真实轮轴 center！
    bpy.context.scene.cursor.location = wheel_center
    bpy.ops.object.select_all(action="DESELECT")
    wheel_joined.select_set(True)
    bpy.context.view_layer.objects.active = wheel_joined
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")

    export_fbx("Blender_SongWaterwheelMill.fbx")


# ==============================================================================
# 3. 宋式石墙合院民居（Blender_SongCourtyardHouse.fbx）
# 精准复刻设计图左下角与村落中心的灰石矮围墙、双坡筒瓦正堂、偏房门楼、晾晒柴棚与青石院落！
# ==============================================================================
def build_song_courtyard_house():
    clear_scene()
    mat_stone = get_or_create_mat("MAT_SongStone", (0.55, 0.56, 0.58), 0.82)
    mat_plaster = get_or_create_mat("MAT_SongPlaster", (0.86, 0.83, 0.76), 0.88)
    mat_wood = get_or_create_mat("MAT_SongTimber", (0.40, 0.25, 0.14), 0.65)
    mat_tile = get_or_create_mat("MAT_SongRoofTile", (0.32, 0.35, 0.38), 0.62)
    mat_glow = get_or_create_mat("MAT_SongWindowGlow", (1.0, 0.72, 0.28), 0.20)

    objs = []

    # 1) 整座院落的青石压实院坪地基（11m x 10.4m，防山坡浮空下探 -0.9m）
    objs.append(create_beveled_box("CourtyardFloor", (0.0, 0.0, -0.35), (11.2, 10.4, 1.0), mat_stone, 0.04))

    # 2) 正堂主屋（坐北朝南，位于院落北侧 y = +2.2m）
    objs.append(create_beveled_box("MainHallPlinth", (0.0, 2.2, 0.35), (8.2, 4.6, 0.5), mat_stone, 0.03))
    objs.append(create_beveled_box("MainHallBody", (0.0, 2.2, 2.05), (7.6, 4.1, 2.9), mat_plaster, 0.02))
    # 宋式露明木柱与梁枋
    for cx in (-3.75, -1.25, 1.25, 3.75):
        objs.append(create_beveled_box(f"MainColF_{cx}", (cx, 0.14, 2.05), (0.24, 0.24, 2.95), mat_wood, 0.015))
        objs.append(create_beveled_box(f"MainColB_{cx}", (cx, 4.26, 2.05), (0.24, 0.24, 2.95), mat_wood, 0.015))
    objs.append(create_beveled_box("MainBeamF", (0.0, 0.12, 3.42), (7.8, 0.22, 0.22), mat_wood, 0.015))
    # 双扇雕木正门与两侧暖黄格栅窗
    objs.append(create_beveled_box("MainDoor", (0.0, 0.12, 1.65), (1.65, 0.16, 2.15), mat_wood, 0.02))
    for wx in (-2.45, 2.45):
        objs.append(create_beveled_box(f"MainWin_{wx}", (wx, 0.12, 2.15), (1.35, 0.12, 1.0), mat_glow, 0.01))
        objs.append(create_beveled_box(f"MainWinBarH_{wx}", (wx, 0.06, 2.15), (1.40, 0.06, 0.08), mat_wood, 0.01))
        objs.append(create_beveled_box(f"MainWinBarV_{wx}", (wx, 0.06, 2.15), (0.08, 0.06, 1.04), mat_wood, 0.01))
    # 正堂石烟囱
    objs.append(create_beveled_box("MainChimney", (2.8, 3.5, 4.4), (0.62, 0.62, 2.2), mat_stone, 0.03))
    # 正堂飞檐筒瓦悬山大屋顶
    objs.extend(build_curved_gable_roof("MainHallRoof", (0.0, 2.2, 3.55), 9.4, 5.8, 2.15, mat_tile, mat_wood, tile_rows_x=18))

    # 3) 西厢侧屋小柴棚（紧贴西院墙，丰富建筑剪影层次！）
    objs.append(create_beveled_box("WestShedBody", (-4.1, -1.5, 1.25), (2.2, 3.2, 2.1), mat_plaster, 0.02))
    objs.append(create_beveled_box("WestShedPost1", (-2.95, -0.1, 1.25), (0.18, 0.18, 2.15), mat_wood, 0.015))
    objs.append(create_beveled_box("WestShedPost2", (-2.95, -2.9, 1.25), (0.18, 0.18, 2.15), mat_wood, 0.015))
    objs.extend(build_curved_gable_roof("WestShedRoof", (-3.95, -1.5, 2.35), 3.1, 4.0, 1.05, mat_tile, mat_wood, tile_rows_x=8))

    # 4) 环绕整座庭院的宋式块石矮围墙（带瓦片压顶墙檐！）
    wall_h = 1.45
    wall_z = 0.15 + wall_h * 0.5
    # 西墙、东墙、北墙
    objs.append(create_beveled_box("WallWest", (-5.35, 0.0, wall_z), (0.45, 10.2, wall_h), mat_stone, 0.03))
    objs.append(create_beveled_box("WallEast", (5.35, 0.0, wall_z), (0.45, 10.2, wall_h), mat_stone, 0.03))
    objs.append(create_beveled_box("WallNorth", (0.0, 5.05, wall_z), (11.1, 0.45, wall_h), mat_stone, 0.03))
    # 南院墙（中央偏右留出 2.2m 院门洞！）
    objs.append(create_beveled_box("WallSouthL", (-2.75, -5.05, wall_z), (5.6, 0.45, wall_h), mat_stone, 0.03))
    objs.append(create_beveled_box("WallSouthR", (3.85, -5.05, wall_z), (3.4, 0.45, wall_h), mat_stone, 0.03))
    # 围墙顶灰瓦压檐
    objs.append(create_beveled_box("WallCapW", (-5.35, 0.0, wall_h + 0.20), (0.64, 10.35, 0.16), mat_tile, 0.02))
    objs.append(create_beveled_box("WallCapE", (5.35, 0.0, wall_h + 0.20), (0.64, 10.35, 0.16), mat_tile, 0.02))
    objs.append(create_beveled_box("WallCapSL", (-2.75, -5.05, wall_h + 0.20), (5.7, 0.64, 0.16), mat_tile, 0.02))
    objs.append(create_beveled_box("WallCapSR", (3.85, -5.05, wall_h + 0.20), (3.5, 0.64, 0.16), mat_tile, 0.02))

    # 5) 宋式小门楼（院门柱 + 门额 + 迷你双坡青瓦门楼顶！）
    gate_x = 1.1
    objs.append(create_beveled_box("GatePillarL", (gate_x - 1.05, -5.05, 1.35), (0.34, 0.34, 2.4), mat_wood, 0.02))
    objs.append(create_beveled_box("GatePillarR", (gate_x + 1.05, -5.05, 1.35), (0.34, 0.34, 2.4), mat_wood, 0.02))
    objs.append(create_beveled_box("GateLintel", (gate_x, -5.05, 2.42), (2.5, 0.38, 0.28), mat_wood, 0.02))
    objs.extend(build_curved_gable_roof("GateRoof", (gate_x, -5.05, 2.58), 3.2, 1.9, 0.82, mat_tile, mat_wood, tile_rows_x=8))

    # 6) 院内生活小景：石磨盘与木柴垛
    objs.append(create_cylinder("YardMillstone", (2.8, -2.2, 0.45), 0.55, 0.42, mat_stone, 14))
    for i in range(4):
        objs.append(create_cylinder(f"FirewoodLog_{i}", (-1.8, -3.9 + i * 0.24, 0.32), 0.12, 1.35, mat_wood, 8, rot=(0.0, math.pi * 0.5, 0.0)))

    join_objects(objs, "SongCourtyardHouse")
    export_fbx("Blender_SongCourtyardHouse.fbx")


if __name__ == "__main__":
    build_song_stone_arch_bridge()
    build_song_waterwheel_mill()
    build_song_courtyard_house()
    print("[Blender4.2] All 3 Song Valley Landmarks (Bridge, WaterwheelMill, CourtyardHouse) exported!")
