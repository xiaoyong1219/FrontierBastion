import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

OUT_DIR = r"d:\develop\parttime\FrontierBastion\UnityProject\Assets\_Project\Models\BlenderArch"
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_mat(name, base_color, roughness=0.6, metallic=0.0):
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


def add_uv_box_projection(obj, scale=0.5):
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


def build_song_tiled_curved_roof(prefix, center_z, width_x, depth_y, roof_h, mat_tile, mat_wood, tile_rows_x=14):
    """
    真正的宋式飞檐翘角筒瓦歇山屋顶：
    - 凹曲举折坡面底板 + 檐下外露木椽子（Rafters）
    - 沿左右坡排布一根根独立的半圆柱筒瓦脊（Individual Barrel Roof Tiles）
    - 四角优雅上翘飞檐 + 正脊与两端雕塑鸱吻兽首（Chiwen Finials）
    """
    objs = []

    # 1. 构造高细分凹曲坡面屋顶壳体
    bm = bmesh.new()
    seg_x, seg_y = 20, 16
    verts_top = []
    verts_bot = []

    def roof_z(nx, ny):
        # nx, ny in [-1, 1]
        ax, ay = abs(nx), abs(ny)
        ridge_x = max(0.0, min(1.0, (ax - 0.42) / 0.58))
        slope_d = min(1.0, max(ay, ridge_x))
        concave = (max(0.0, 1.0 - slope_d) ** 1.55) * roof_h * 0.88
        corner_lift = (ax ** 3.2) * (ay ** 3.2) * roof_h * 0.32
        eave_lift = (slope_d ** 4.0) * roof_h * 0.06
        return center_z + concave + corner_lift + eave_lift

    for iy in range(seg_y + 1):
        ny = (iy / seg_y) * 2.0 - 1.0
        row_t, row_b = [], []
        for ix in range(seg_x + 1):
            nx = (ix / seg_x) * 2.0 - 1.0
            corner_out = max(0.0, abs(nx) - 0.45) * max(0.0, abs(ny) - 0.45) * 0.25
            px = nx * (width_x * 0.5) * (1.0 + corner_out)
            py = ny * (depth_y * 0.5) * (1.0 + corner_out)
            pz = roof_z(nx, ny)
            row_t.append(bm.verts.new((px, py, pz)))
            row_b.append(bm.verts.new((px * 0.97, py * 0.97, pz - max(0.10, roof_h * 0.07))))
        verts_top.append(row_t)
        verts_bot.append(row_b)

    for iy in range(seg_y):
        for ix in range(seg_x):
            bm.faces.new((verts_top[iy][ix], verts_top[iy][ix + 1], verts_top[iy + 1][ix + 1], verts_top[iy + 1][ix]))
            bm.faces.new((verts_bot[iy][ix], verts_bot[iy + 1][ix], verts_bot[iy + 1][ix + 1], verts_bot[iy][ix + 1]))

    # 封檐口边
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
    for poly in shell_obj.data.polygons:
        poly.use_smooth = True
    add_uv_box_projection(shell_obj, 0.55)
    objs.append(shell_obj)

    # 2. 沿屋面前后坡面精雕独立筒瓦垄（Individual Cylindrical Barrel Tile Ribs）！
    bm_ribs = bmesh.new()
    rib_r = max(0.035, width_x / (tile_rows_x * 6.5))
    for i in range(tile_rows_x + 1):
        nx = -0.92 + (i / tile_rows_x) * 1.84
        for side in (-1.0, 1.0):
            # 沿坡面从屋脊铺到檐口的 6 段筒瓦脊
            prev_ring = None
            for s in range(7):
                t = s / 6.0
                ny = side * (0.04 + t * 0.96)
                px = nx * (width_x * 0.5)
                py = ny * (depth_y * 0.5)
                pz = roof_z(nx, ny) + rib_r * 0.65
                ring = []
                for k in range(5):
                    ang = (k / 4.0) * math.pi
                    rx = px + math.cos(ang) * rib_r
                    rz = pz + math.sin(ang) * rib_r
                    ring.append(bm_ribs.verts.new((rx, py, rz)))
                if prev_ring is not None:
                    for k in range(4):
                        bm_ribs.faces.new((prev_ring[k], prev_ring[k + 1], ring[k + 1], ring[k]))
                prev_ring = ring

    rib_mesh = bpy.data.meshes.new(f"{prefix}_BarrelTiles")
    bm_ribs.to_mesh(rib_mesh)
    bm_ribs.free()
    rib_obj = bpy.data.objects.new(f"{prefix}_BarrelTiles", rib_mesh)
    bpy.context.collection.objects.link(rib_obj)
    rib_obj.data.materials.append(mat_tile)
    add_uv_box_projection(rib_obj, 0.6)
    objs.append(rib_obj)

    # 3. 檐口下排布宋式木椽子（Exposed Timber Rafters）
    rafter_count = max(6, int(width_x * 1.4))
    for i in range(rafter_count):
        rx = -width_x * 0.44 + (i / max(1, rafter_count - 1)) * width_x * 0.88
        for side in (-1.0, 1.0):
            ry = side * (depth_y * 0.43)
            rz = center_z + roof_h * 0.03
            objs.append(create_beveled_box(
                f"{prefix}_Rafter_{i}_{int(side)}",
                (rx, ry, rz),
                (0.07, depth_y * 0.16, 0.09),
                mat_wood,
                bevel_width=0.01,
                rot=(side * 0.18, 0.0, 0.0)
            ))

    # 4. 正脊与两端雕塑翘尾鸱吻（Ridge Beam & Chiwen Finials）
    ridge_z = center_z + roof_h * 0.90
    ridge_len = width_x * 0.46
    objs.append(create_beveled_box(f"{prefix}_MainRidge", (0, 0, ridge_z), (ridge_len, max(0.18, depth_y * 0.05), max(0.22, roof_h * 0.13)), mat_tile, 0.03))
    for side in (-1.0, 1.0):
        objs.append(create_beveled_box(
            f"{prefix}_Chiwen_{int(side)}",
            (side * (ridge_len * 0.50), 0, ridge_z + roof_h * 0.12),
            (max(0.18, width_x * 0.045), max(0.16, depth_y * 0.045), max(0.32, roof_h * 0.22)),
            mat_tile,
            0.03,
            rot=(0, side * 0.22, 0)
        ))

    return objs


def export_fbx(filename):
    bpy.ops.object.select_all(action='SELECT')
    out_path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        bake_anim=False
    )
    print(f"[BLENDER_OK] Exported {out_path}")


# ==============================================================================
# 1. 宋式精雕深凿石井（逐块倒角石砌井圈 + 井亭飞檐筒瓦 + 辘轳摇把 + 缠绕麻绳 + 铁箍木桶！）
# ==============================================================================
def build_song_stone_well():
    clear_scene()
    mat_stone = get_or_create_mat("Mat_SongStone", (0.52, 0.54, 0.58), 0.82)
    mat_wood = get_or_create_mat("Mat_SongTimber", (0.34, 0.20, 0.12), 0.72)
    mat_roof = get_or_create_mat("Mat_SongTile", (0.28, 0.30, 0.35), 0.65)
    mat_iron = get_or_create_mat("Mat_ForgedIron", (0.14, 0.15, 0.17), 0.42, 0.80)
    mat_rope = get_or_create_mat("Mat_HempRope", (0.58, 0.46, 0.28), 0.90)
    mat_water = get_or_create_mat("Mat_WellWater", (0.06, 0.24, 0.36), 0.08, 0.15)

    # 八角青石井台基座
    create_cylinder("Well_StoneApron", (0, 0, 0.12), 2.35, 0.24, mat_stone, segments=8)

    # 3 层交错干砌倒角石块围成真实石井圈（36 块独立天然错缝青石！）
    for layer in range(3):
        z = 0.38 + layer * 0.28
        offset_ang = (layer % 2) * (math.pi / 12.0)
        for i in range(12):
            ang = offset_ang + (i / 12.0) * math.pi * 2.0
            r = 1.24 + ((i * 7 + layer * 3) % 3 - 1) * 0.025
            create_beveled_box(
                f"WellStone_{layer}_{i}",
                (math.cos(ang) * r, math.sin(ang) * r, z),
                (0.32, 0.62, 0.26),
                mat_stone,
                bevel_width=0.04,
                rot=(0, 0, ang)
            )

    # 井口雕琢厚实整石压顶环
    for i in range(12):
        ang = (i / 12.0) * math.pi * 2.0
        create_beveled_box(
            f"WellCoping_{i}",
            (math.cos(ang) * 1.26, math.sin(ang) * 1.26, 1.14),
            (0.42, 0.68, 0.14),
            mat_stone,
            bevel_width=0.03,
            rot=(0, 0, ang)
        )

    # 井内幽深水面
    create_cylinder("Well_WaterSurface", (0, 0, 0.72), 1.08, 0.06, mat_water, segments=24)

    # 两侧宋式木构井架柱 + 石柱础 + 斜撑雀替
    for sx in (-1.45, 1.45):
        create_cylinder(f"WellPlinth_{sx}", (sx, 0, 0.30), 0.26, 0.34, mat_stone, segments=8)
        create_beveled_box(f"WellPost_{sx}", (sx, 0, 1.95), (0.24, 0.24, 3.10), mat_wood, 0.025)
        create_beveled_box(f"WellBrace_{sx}", (sx * 0.78, 0, 3.05), (0.58, 0.16, 0.16), mat_wood, 0.015, rot=(0, sx * 0.55, 0))
    create_beveled_box("WellTopBeam", (0, 0, 3.45), (3.45, 0.26, 0.24), mat_wood, 0.025)

    # 辘轳卷轴 + 曲柄摇把 + 螺旋缠绕麻绳 + 悬挂铁箍木桶！
    create_cylinder("WindlassDrum", (0, 0, 2.28), 0.14, 2.75, mat_wood, segments=14, rot=(0, math.pi / 2, 0))
    create_beveled_box("CrankArm", (1.68, 0, 2.12), (0.08, 0.08, 0.42), mat_iron, 0.01)
    create_cylinder("CrankHandle", (1.84, 0, 1.94), 0.045, 0.32, mat_wood, segments=10, rot=(0, math.pi / 2, 0))

    # 螺旋麻绳线圈 + 垂下吊绳
    for c in range(7):
        create_cylinder(f"RopeCoil_{c}", (-0.36 + c * 0.12, 0, 2.28), 0.175, 0.08, mat_rope, segments=14, rot=(0, math.pi / 2, 0))
    create_cylinder("HangingRope", (0, 0.14, 1.80), 0.028, 0.96, mat_rope, segments=8)

    # 铁箍木水桶（桶身 + 两道黑铁箍 + 铁提梁）
    create_cylinder("WoodBucket", (0, 0.14, 1.32), 0.24, 0.42, mat_wood, segments=12)
    create_cylinder("BucketHoop1", (0, 0.14, 1.44), 0.255, 0.045, mat_iron, segments=12)
    create_cylinder("BucketHoop2", (0, 0.14, 1.20), 0.255, 0.045, mat_iron, segments=12)

    # 井亭飞檐翘角单块筒瓦顶
    build_song_tiled_curved_roof("WellRoof", 3.55, 4.6, 3.9, 1.55, mat_roof, mat_wood, tile_rows_x=14)
    export_fbx("Blender_SongStoneWell.fbx")


# ==============================================================================
# 2. 宋式木构重檐潜火望楼亭子（石砌台基 + 柱础 + 斗拱挑檐 + 雕栏回廊 + 单块筒瓦飞檐顶！）
# ==============================================================================
def build_song_watchtower_pavilion():
    clear_scene()
    mat_stone = get_or_create_mat("Mat_SongStone", (0.50, 0.52, 0.56), 0.84)
    mat_wood = get_or_create_mat("Mat_SongTimber", (0.36, 0.18, 0.11), 0.68)
    mat_roof = get_or_create_mat("Mat_SongTile", (0.26, 0.28, 0.33), 0.64)
    mat_lantern = get_or_create_mat("Mat_LanternGlow", (1.0, 0.55, 0.15), 0.35)

    # 石砌台基 + 阶梯
    create_beveled_box("Tower_StoneBase", (0, 0, 0.90), (4.8, 4.8, 1.80), mat_stone, 0.08)
    create_beveled_box("Tower_BaseCap", (0, 0, 1.86), (5.1, 5.1, 0.18), mat_stone, 0.04)
    for st in range(4):
        create_beveled_box(f"Tower_Step_{st}", (0, -2.55 - st * 0.42, 1.55 - st * 0.38), (2.2, 0.46, 0.38), mat_stone, 0.03)

    # 下层四根朱漆圆柱 + 石柱础 + 斜向交叉木支撑
    corners = [(-1.75, -1.75), (1.75, -1.75), (-1.75, 1.75), (1.75, 1.75)]
    for i, (cx, cy) in enumerate(corners):
        create_cylinder(f"Plinth_{i}", (cx, cy, 2.08), 0.30, 0.30, mat_stone, segments=10)
        create_cylinder(f"LowerCol_{i}", (cx, cy, 4.10), 0.19, 4.00, mat_wood, segments=14)

    # 中段横枋与十字斜撑
    for side in (-1.75, 1.75):
        create_beveled_box(f"BeamX_{side}", (0, side, 4.0), (3.6, 0.18, 0.22), mat_wood, 0.02)
        create_beveled_box(f"BeamY_{side}", (side, 0, 4.0), (0.18, 3.6, 0.22), mat_wood, 0.02)
        create_beveled_box(f"DiagX_{side}", (0, side, 3.1), (3.8, 0.12, 0.14), mat_wood, 0.015, rot=(0, 0.48, 0))
        create_beveled_box(f"DiagY_{side}", (side, 0, 3.1), (0.12, 3.8, 0.14), mat_wood, 0.015, rot=(0.48, 0, 0))

    # 斗拱承托层 + 瞭望挑台木地板
    for cx, cy in corners:
        create_beveled_box(f"DougongA_{cx}_{cy}", (cx * 1.12, cy * 1.12, 5.85), (0.68, 0.68, 0.22), mat_wood, 0.02)
        create_beveled_box(f"DougongB_{cx}_{cy}", (cx * 1.24, cy * 1.24, 6.04), (0.92, 0.92, 0.20), mat_wood, 0.02)
    create_beveled_box("LookoutDeck", (0, 0, 6.22), (5.5, 5.5, 0.28), mat_wood, 0.03)

    # 四面精细宋式望柱寻杖木护栏（竖向雕花栏杆，不再是实心木板！）
    for side in (-2.55, 2.55):
        create_beveled_box(f"RailTopX_{side}", (0, side, 7.18), (5.2, 0.14, 0.12), mat_wood, 0.02)
        create_beveled_box(f"RailBotX_{side}", (0, side, 6.50), (5.2, 0.12, 0.10), mat_wood, 0.015)
        create_beveled_box(f"RailTopY_{side}", (side, 0, 7.18), (0.14, 5.2, 0.12), mat_wood, 0.02)
        create_beveled_box(f"RailBotY_{side}", (side, 0, 6.50), (0.12, 5.2, 0.10), mat_wood, 0.015)
        for p in range(-4, 5):
            if abs(p) == 4:
                continue
            create_beveled_box(f"SpindleX_{side}_{p}", (p * 0.56, side, 6.84), (0.08, 0.08, 0.68), mat_wood, 0.01)
            create_beveled_box(f"SpindleY_{side}_{p}", (side, p * 0.56, 6.84), (0.08, 0.08, 0.68), mat_wood, 0.01)

    # 上层亭柱 + 檐枋 + 飞檐翘角筒瓦大亭顶
    for i, (cx, cy) in enumerate(corners):
        ux, uy = cx * 1.24, cy * 1.24
        create_cylinder(f"UpperCol_{i}", (ux, uy, 7.75), 0.15, 2.90, mat_wood, segments=14)
        create_beveled_box(f"UpperDougong_{i}", (ux, uy, 9.15), (0.62, 0.62, 0.24), mat_wood, 0.02)

    # 檐下悬红宫灯
    create_cylinder("HangingLantern", (0, -2.55, 8.25), 0.24, 0.48, mat_lantern, segments=6)

    build_song_tiled_curved_roof("PavilionRoof", 9.25, 7.4, 7.4, 2.55, mat_roof, mat_wood, tile_rows_x=18)
    export_fbx("Blender_SongWatchtowerPavilion.fbx")


# ==============================================================================
# 3. 宋式青瓦白墙边关医馆（青石台基 + 雕花格扇木窗 + 朱木柱网 + 单块筒瓦飞檐大屋顶！）
# ==============================================================================
def build_song_infirmary():
    clear_scene()
    mat_stone = get_or_create_mat("Mat_SongStone", (0.50, 0.52, 0.56), 0.84)
    mat_plaster = get_or_create_mat("Mat_SongPlaster", (0.82, 0.80, 0.75), 0.88)
    mat_wood = get_or_create_mat("Mat_SongTimber", (0.35, 0.19, 0.12), 0.70)
    mat_roof = get_or_create_mat("Mat_SongTile", (0.22, 0.34, 0.33), 0.62)
    mat_window = get_or_create_mat("Mat_WarmWindow", (1.0, 0.68, 0.28), 0.30)

    create_beveled_box("Inf_Base", (0, 0, 0.38), (8.4, 6.8, 0.76), mat_stone, 0.06)
    for s in range(2):
        create_beveled_box(f"Inf_Step_{s}", (0, -3.55 - s * 0.38, 0.52 - s * 0.26), (2.6, 0.42, 0.26), mat_stone, 0.03)

    # 夯土粉墙主体 + 完整四面宋式朱木柱网与檐枋
    create_beveled_box("Inf_Walls", (0, 0, 2.35), (7.0, 5.4, 3.20), mat_plaster, 0.03)
    for x in (-3.52, -1.25, 1.25, 3.52):
        for y in (-2.72, 2.72):
            create_cylinder(f"InfCol_{x}_{y}", (x, y, 2.35), 0.16, 3.35, mat_wood, segments=12)
    create_beveled_box("Inf_EaveBeamF", (0, -2.72, 3.88), (7.3, 0.26, 0.28), mat_wood, 0.02)
    create_beveled_box("Inf_EaveBeamB", (0, 2.72, 3.88), (7.3, 0.26, 0.28), mat_wood, 0.02)

    # 中央朱木对开门 + 两侧格扇雕花暖光窗
    create_beveled_box("Inf_DoorFrame", (0, -2.74, 1.95), (1.85, 0.18, 2.45), mat_wood, 0.02)
    for wx in (-2.38, 2.38):
        create_beveled_box(f"Inf_WinGlow_{wx}", (wx, -2.72, 2.30), (1.35, 0.10, 1.25), mat_window, 0.01)
        # 十字木窗棂网格
        create_beveled_box(f"Inf_WinMullV_{wx}", (wx, -2.77, 2.30), (0.07, 0.08, 1.28), mat_wood, 0.01)
        create_beveled_box(f"Inf_WinMullH_{wx}", (wx, -2.77, 2.30), (1.38, 0.08, 0.07), mat_wood, 0.01)

    build_song_tiled_curved_roof("InfRoof", 3.98, 9.8, 8.2, 2.95, mat_roof, mat_wood, tile_rows_x=20)
    export_fbx("Blender_SongInfirmary.fbx")


# ==============================================================================
# 4. 宏伟雁门主关重檐城楼（双层单块筒瓦飞檐大殿 + 斗拱柱廊 + 雕花格窗！）
# ==============================================================================
def build_song_gatehouse():
    clear_scene()
    mat_stone = get_or_create_mat("Mat_SongStone", (0.48, 0.50, 0.55), 0.85)
    mat_wood = get_or_create_mat("Mat_SongTimber", (0.40, 0.15, 0.11), 0.66)
    mat_roof = get_or_create_mat("Mat_SongTile", (0.26, 0.28, 0.32), 0.60)
    mat_window = get_or_create_mat("Mat_WarmWindow", (1.0, 0.65, 0.24), 0.30)

    # 雄伟石砌城台
    create_beveled_box("GH_Bastion", (0, 0, 3.6), (34.0, 15.5, 7.2), mat_stone, 0.15)
    create_beveled_box("GH_BastionTrim", (0, 0, 7.28), (34.8, 16.2, 0.35), mat_stone, 0.06)

    # 一层朱木大殿 + 柱廊 + 斗拱 + 雕花格窗
    create_beveled_box("GH_Hall1", (0, 0, 10.1), (25.0, 11.2, 5.4), mat_wood, 0.06)
    for x in (-12.5, -8.5, -4.2, 0.0, 4.2, 8.5, 12.5):
        for y in (-6.1, 6.1):
            create_cylinder(f"GH_Col1_{x}_{y}", (x, y, 10.1), 0.36, 5.5, mat_wood, segments=14)
            create_beveled_box(f"GH_DG1_{x}_{y}", (x, y, 12.65), (1.05, 1.05, 0.42), mat_wood, 0.03)
    for wx in (-8.5, -4.2, 0.0, 4.2, 8.5):
        create_beveled_box(f"GH_Win1_{wx}", (wx, -5.66, 10.1), (2.4, 0.15, 2.2), mat_window, 0.02)
        create_beveled_box(f"GH_Win1V_{wx}", (wx, -5.74, 10.1), (0.14, 0.12, 2.25), mat_wood, 0.01)
        create_beveled_box(f"GH_Win1H_{wx}", (wx, -5.74, 10.1), (2.45, 0.12, 0.14), mat_wood, 0.01)

    build_song_tiled_curved_roof("GH_Roof1", 12.85, 35.5, 19.8, 4.2, mat_roof, mat_wood, tile_rows_x=28)

    # 二层箭楼 + 重檐歇山大顶
    create_beveled_box("GH_Hall2", (0, 0, 17.6), (17.5, 8.6, 4.6), mat_wood, 0.06)
    for x in (-8.2, -4.1, 0.0, 4.1, 8.2):
        for y in (-4.6, 4.6):
            create_cylinder(f"GH_Col2_{x}_{y}", (x, y, 17.6), 0.28, 4.7, mat_wood, segments=12)
            create_beveled_box(f"GH_DG2_{x}_{y}", (x, y, 19.8), (0.85, 0.85, 0.36), mat_wood, 0.03)
    for wx in (-4.1, 0.0, 4.1):
        create_beveled_box(f"GH_Win2_{wx}", (wx, -4.36, 17.6), (2.2, 0.15, 1.8), mat_window, 0.02)

    build_song_tiled_curved_roof("GH_Roof2", 20.0, 27.5, 15.6, 5.4, mat_roof, mat_wood, tile_rows_x=24)
    export_fbx("Blender_SongGatehouse.fbx")


if __name__ == "__main__":
    build_song_stone_well()
    build_song_watchtower_pavilion()
    build_song_infirmary()
    build_song_gatehouse()
    print("[BLENDER_ALL_DONE] Generated 4 sculpted Song-dynasty architectural FBX models!")
