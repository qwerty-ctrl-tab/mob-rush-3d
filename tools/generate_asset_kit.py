# Mob Rush low-poly asset kit generator (Blender 4.x, bpy)
# Run in Blender: Scripting tab -> paste -> Run Script, OR headless:
#   blender --background --python generate_asset_kit.py
# Exports one Unity-ready FBX per asset into EXPORT_DIR.
# Conventions (per spec): 1 unit = 1 m, origin bottom-center on Z=0,
# FBX axis_forward=-Z / axis_up=Y, transforms applied, beveled chunky shapes,
# named flat Principled materials (Roughness 0.75, Specular 0.2).

import bpy
import math
import os
import random

EXPORT_DIR = os.path.expanduser("~/MobRushAssets")
random.seed(42)

# ----------------------------------------------------------------- helpers

def srgb(hex_color):
    """'#RRGGBB' -> linear RGBA tuple for Principled Base Color."""
    h = hex_color.lstrip('#')
    r, g, b = (int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
    return (r ** 2.2, g ** 2.2, b ** 2.2, 1.0)


def make_material(name, hex_color, roughness=0.75, specular=0.2, metallic=0.0, alpha=1.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except Exception:
        pass
    bsdf = None
    if mat.node_tree:
        for node in mat.node_tree.nodes:
            if node.type == 'BSDF_PRINCIPLED':
                bsdf = node
                break
    if bsdf:
        bsdf.inputs['Base Color'].default_value = srgb(hex_color)
        bsdf.inputs['Roughness'].default_value = roughness
        bsdf.inputs['Metallic'].default_value = metallic
        for spec_name in ('Specular IOR Level', 'Specular'):
            if spec_name in bsdf.inputs:
                bsdf.inputs[spec_name].default_value = specular
                break
        if alpha < 1.0 and 'Alpha' in bsdf.inputs:
            bsdf.inputs['Alpha'].default_value = alpha
            try:
                mat.blend_method = 'BLEND'
            except Exception:
                pass
    return mat


# Shared stylized materials (flat colours, hue-separated for URP readability)
M_TEAM = make_material('M_TeamColor', '#2563EB')
M_ACCENT = make_material('M_Accent', '#232936')
M_STONE_L = make_material('M_StoneLight', '#B9C2CC', roughness=0.9)
M_STONE_D = make_material('M_StoneDark', '#7C8794', roughness=0.9)
M_ROOF = make_material('M_RoofBlue', '#2F6FDE')
M_GOLD = make_material('M_GoldTrim', '#F5B301', roughness=0.4, metallic=0.4)
M_WOOD = make_material('M_Wood', '#9A6224', roughness=0.85)
M_IRON = make_material('M_Iron', '#3A4150', roughness=0.5, metallic=0.6)
M_GLASS = make_material('M_GateGlass', '#22C55E', roughness=0.25, specular=0.4, alpha=0.45)
M_METAL = make_material('M_Metal', '#AEB9C6', roughness=0.35, metallic=0.85)
M_RED = make_material('M_HazardRed', '#EF4444')
M_WHITE = make_material('M_White', '#F7F7F7')
M_CONCRETE = make_material('M_Concrete', '#B7BDC4', roughness=0.9)
M_TRUNK = make_material('M_Trunk', '#8A5A33', roughness=0.95)
M_PINE = make_material('M_Pine', '#2F8F46', roughness=0.9)
M_PINE_D = make_material('M_PineDark', '#256B38', roughness=0.9)
M_ROCK = make_material('M_Rock', '#8B95A1', roughness=0.95)


def _finish(obj, mat, bevel=0.0):
    """Apply rotation/scale, flat-shade (crisp stylized facets), optional bevel, assign material."""
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    for poly in obj.data.polygons:
        poly.use_smooth = False
    if bevel > 0:
        mod = obj.modifiers.new('Bevel', 'BEVEL')
        mod.width = bevel
        mod.segments = 2
        try:
            bpy.ops.object.modifier_apply(modifier=mod.name)
        except Exception as e:
            print('bevel apply failed on', obj.name, e)
    if mat:
        obj.data.materials.append(mat)
    return obj


def box(name, loc, dims, mat, rot=(0.0, 0.0, 0.0), bevel=0.03):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.dimensions = dims
    return _finish(o, mat, bevel)


def cyl(name, loc, radius, depth, mat, rot=(0.0, 0.0, 0.0), vertices=12, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth,
                                        location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    return _finish(o, mat, bevel)


def cone(name, loc, radius1, radius2, depth, mat, rot=(0.0, 0.0, 0.0), vertices=12, bevel=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius1, radius2=radius2,
                                    depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    return _finish(o, mat, bevel)


def sphere(name, loc, radius, mat, scale=(1.0, 1.0, 1.0), segments=14, rings=10):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings,
                                         radius=radius, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    return _finish(o, mat)


def parent_keep(objs, root):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    root.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.object.parent_set(type='OBJECT', keep_transform=True)


def make_root(name):
    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0.0, 0.0, 0.0))
    root = bpy.context.active_object
    root.name = name
    return root


def export_asset(fbx_name, root, parts):
    """Export root + parts as one FBX with the Unity settings from the spec."""
    coll_name = fbx_name + '_col'
    coll = bpy.data.collections.new(coll_name)
    bpy.context.scene.collection.children.link(coll)
    for o in [root] + parts:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        coll.objects.link(o)

    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    os.makedirs(EXPORT_DIR, exist_ok=True)
    path = os.path.join(EXPORT_DIR, fbx_name + '.fbx')
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        axis_forward='-Z',
        axis_up='Y',
        apply_unit_scale=True,
        bake_space_transform=True,
        object_types={'EMPTY', 'MESH'},
    )
    print('EXPORTED', path)
    return path


def clear_scene():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)


# ------------------------------------------------------------------- assets

def build_mob_unit():
    root = make_root('SM_MobUnit')
    parts = []
    # legs + shoes (front is -Y)
    for side, x in (('L', -0.11), ('R', 0.11)):
        parts.append(cone('Leg' + side, (x, 0.0, 0.19), 0.10, 0.07, 0.34, M_ACCENT, vertices=10))
        shoe = sphere('Shoe' + side, (x, -0.05, 0.05), 0.09, M_WHITE, scale=(0.95, 1.6, 0.55))
        parts.append(shoe)
    # belt + chunky torso
    parts.append(cyl('Belt', (0.0, 0.0, 0.36), 0.25, 0.10, M_ACCENT, vertices=14))
    parts.append(sphere('Torso', (0.0, 0.0, 0.60), 0.27, M_TEAM, scale=(1.05, 0.8, 1.2)))
    # arms + hands
    for side, x, rz in (('L', -0.33, 0.28), ('R', 0.33, -0.28)):
        parts.append(cyl('Arm' + side, (x, 0.0, 0.62), 0.065, 0.36, M_TEAM,
                         rot=(0.0, 0.0, rz), vertices=10))
        parts.append(sphere('Hand' + side, (x * 1.15, 0.0, 0.44), 0.07, M_ACCENT))
    # head, helmet dome, crest, visor
    parts.append(sphere('Head', (0.0, 0.0, 1.0), 0.20, M_TEAM))
    parts.append(sphere('Helmet', (0.0, 0.02, 1.06), 0.225, M_TEAM, scale=(1.0, 1.0, 0.72)))
    parts.append(box('Crest', (0.0, 0.01, 1.24), (0.06, 0.34, 0.16), M_ACCENT,
                     rot=(math.radians(-10), 0.0, 0.0), bevel=0.02))
    parts.append(box('Visor', (0.0, -0.18, 1.01), (0.26, 0.08, 0.10), M_ACCENT, bevel=0.02))
    parent_keep(parts, root)
    export_asset('SM_MobUnit', root, parts)


def build_castle_base():
    root = make_root('SM_Castle_Base')
    parts = []
    parts.append(box('MainWall', (0.0, 0.4, 1.8), (5.6, 3.2, 3.6), M_STONE_L, bevel=0.05))
    # wall battlements (front top edge)
    for i, x in enumerate(range(-2, 3)):
        parts.append(box(f'WallCrenel{i}', (x * 1.05, -1.05, 3.85), (0.42, 0.3, 0.5), M_STONE_D, bevel=0.02))
    # corner towers with battlements + flared roofs
    for side, x in (('L', -2.85), ('R', 2.85)):
        parts.append(cone('Tower' + side, (x, 0.2, 2.3), 1.3, 1.02, 4.6, M_STONE_L, vertices=8))
        parts.append(cyl('TowerRing' + side, (x, 0.2, 4.75), 1.15, 0.35, M_STONE_D, vertices=8))
        for j in range(6):
            a = math.radians(j * 60)
            parts.append(box(f'TowerCrenel{side}{j}',
                             (x + math.cos(a) * 1.05, 0.2 + math.sin(a) * 1.05, 5.1),
                             (0.34, 0.34, 0.4), M_STONE_D, bevel=0.02))
        parts.append(cone('TowerRoof' + side, (x, 0.2, 5.75), 1.5, 0.08, 1.5, M_ROOF, vertices=8))
    # recessed archway (dark inset + arch top + keystones + gold trim)
    parts.append(box('ArchRecess', (0.0, -1.26, 1.3), (2.4, 0.12, 2.6), M_STONE_D, bevel=0.0))
    parts.append(cyl('ArchTop', (0.0, -1.26, 2.6), 1.2, 0.12, M_STONE_D,
                     rot=(math.pi / 2, 0.0, 0.0), vertices=14))
    for k, deg in enumerate((30, 60, 90, 120, 150)):
        a = math.radians(deg)
        parts.append(box(f'Keystone{k}',
                         (math.cos(a) * 1.5, -1.3, 2.6 + math.sin(a) * 1.5),
                         (0.34, 0.18, 0.5), M_STONE_L,
                         rot=(0.0, math.radians(90 - deg), 0.0), bevel=0.02))
    parts.append(box('GoldTrim', (0.0, -1.28, 3.35), (3.0, 0.14, 0.18), M_GOLD, bevel=0.02))
    # buttresses + windows
    for side, x in (('L', -2.3), ('R', 2.3)):
        parts.append(box('Buttress' + side, (x, -1.35, 1.6), (0.5, 0.6, 3.2), M_STONE_D,
                         rot=(math.radians(-7), 0.0, 0.0), bevel=0.03))
    for side, x in (('L', -1.7), ('R', 1.7)):
        parts.append(box('Window' + side, (x, -1.28, 2.3), (0.5, 0.1, 0.7), M_GOLD, bevel=0.0))
    parent_keep(parts, root)
    export_asset('SM_Castle_Base', root, parts)


def build_gate_door():
    root = make_root('SM_Castle_GateIntact')
    parts = []
    for side, x in (('L', -0.59), ('R', 0.59)):
        parts.append(box('DoorSlab' + side, (x, 0.0, 1.15), (1.14, 0.16, 2.3), M_WOOD, bevel=0.02))
    parts.append(cyl('DoorArchTop', (0.0, 0.0, 2.3), 1.14, 0.16, M_WOOD,
                     rot=(math.pi / 2, 0.0, 0.0), vertices=14))
    for i, z in enumerate((0.45, 1.3, 2.15)):
        parts.append(box(f'IronBand{i}', (0.0, -0.12, z), (2.34, 0.08, 0.22), M_IRON, bevel=0.01))
        for j, x in enumerate((-0.9, -0.45, 0.0, 0.45, 0.9)):
            stud = sphere(f'Stud{i}_{j}', (x, -0.18, z), 0.05, M_METAL, scale=(1.0, 0.5, 1.0),
                          segments=8, rings=6)
            parts.append(stud)
    for side, x in (('L', -0.28), ('R', 0.28)):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.11, minor_radius=0.03,
                                         major_segments=12, minor_segments=6,
                                         location=(x, -0.18, 1.05),
                                         rotation=(math.pi / 2, 0.0, 0.0))
        ring = bpy.context.active_object
        ring.name = 'DoorRing' + side
        parts.append(_finish(ring, M_IRON))
    parent_keep(parts, root)
    export_asset('SM_Castle_GateIntact', root, parts)


def build_debris():
    for i in range(1, 11):
        root = make_root(f'SM_Debris_{i:02d}')
        sx, sy, sz = (random.uniform(0.35, 0.8), random.uniform(0.15, 0.3), random.uniform(0.3, 0.7))
        mat = M_WOOD if i % 2 == 1 else M_IRON
        chunk = box(f'Chunk{i}', (0.0, 0.0, sz / 2.0), (sx, sy, sz), mat,
                    rot=(random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, 1.5)),
                    bevel=0.03)
        parts = [chunk]
        if i <= 5:  # larger chunks carry an iron stud
            parts.append(sphere(f'ChunkStud{i}', (0.12, -0.14, sz * 0.7), 0.06, M_METAL,
                                scale=(1.0, 0.6, 1.0), segments=8, rings=6))
        parent_keep(parts, root)
        export_asset(f'SM_Debris_{i:02d}', root, parts)


def build_gate_frame_and_glass():
    root = make_root('SM_GateFrame')
    parts = []
    for side, x in (('L', -1.5), ('R', 1.5)):
        parts.append(box('Pillar' + side, (x, 0.0, 1.5), (0.38, 0.38, 3.0), M_ACCENT, bevel=0.04))
        parts.append(box('PillarBase' + side, (x, 0.0, 0.15), (0.62, 0.62, 0.3), M_ACCENT, bevel=0.04))
    parts.append(box('TopBar', (0.0, 0.0, 3.15), (3.4, 0.4, 0.45), M_ACCENT, bevel=0.04))
    parts.append(cyl('TopCrown', (0.0, 0.0, 3.45), 0.2, 3.4, M_ACCENT,
                     rot=(0.0, math.pi / 2, 0.0), vertices=12))
    parent_keep(parts, root)
    export_asset('SM_GateFrame', root, parts)

    groot = make_root('SM_GateGlass')
    bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0.0, 0.0, 1.5),
                                     rotation=(math.pi / 2, 0.0, 0.0))
    glass = bpy.context.active_object
    glass.name = 'GateGlassPlane'
    glass.scale = (2.6, 2.6, 1.0)
    _finish(glass, M_GLASS)
    parent_keep([glass], groot)
    export_asset('SM_GateGlass', groot, [glass])


def build_saw():
    root = make_root('SM_SpinningSaw')
    parts = []
    parts.append(box('Rail', (0.0, 0.0, 0.11), (4.4, 0.55, 0.22), M_IRON, bevel=0.03))
    for side, x in (('L', -1.9), ('R', 1.9)):
        parts.append(box('Post' + side, (x, 0.0, 0.55), (0.22, 0.22, 1.1), M_IRON, bevel=0.02))
    parts.append(cyl('Axle', (0.0, 0.0, 1.05), 0.09, 4.0, M_METAL,
                     rot=(0.0, math.pi / 2, 0.0), vertices=10))
    parts.append(cyl('Blade', (0.0, 0.0, 1.05), 0.9, 0.14, M_METAL,
                     rot=(math.pi / 2, 0.0, 0.0), vertices=24))
    for k in range(12):
        a = math.radians(k * 30)
        parts.append(cone(f'Tooth{k}',
                          (math.cos(a) * 0.99, 0.0, 1.05 + math.sin(a) * 0.99),
                          0.13, 0.02, 0.3, M_METAL, vertices=6,
                          rot=(0.0, math.radians(90 - k * 30), 0.0)))
    parts.append(cyl('Hub', (0.0, 0.0, 1.05), 0.3, 0.26, M_RED,
                     rot=(math.pi / 2, 0.0, 0.0), vertices=12))
    for k in range(6):
        a = math.radians(k * 60 + 30)
        parts.append(box(f'HubStripe{k}',
                         (math.cos(a) * 0.19, -0.15, 1.05 + math.sin(a) * 0.19),
                         (0.16, 0.06, 0.16), M_WHITE, bevel=0.0))
    parent_keep(parts, root)
    export_asset('SM_SpinningSaw', root, parts)


def build_barrier():
    root = make_root('SM_RoadBarrier')
    parts = []
    parts.append(box('Base', (0.0, 0.0, 0.3), (2.6, 0.5, 0.6), M_CONCRETE, bevel=0.04))
    parts.append(box('TopRail', (0.0, 0.0, 0.85), (2.6, 0.42, 0.4), M_CONCRETE, bevel=0.04))
    for i, x in enumerate((-1.04, -0.52, 0.0, 0.52, 1.04)):
        mat = M_RED if i % 2 == 0 else M_WHITE
        parts.append(box(f'Stripe{i}', (x, -0.27, 0.85), (0.44, 0.06, 0.34), mat, bevel=0.0))
    for side, x in (('L', -1.3), ('R', 1.3)):
        parts.append(box('Bumper' + side, (x, 0.35, 0.25), (0.4, 1.1, 0.35), M_IRON,
                         rot=(math.radians(30), 0.0, 0.0), bevel=0.03))
    parent_keep(parts, root)
    export_asset('SM_RoadBarrier', root, parts)


def build_env_props():
    root = make_root('SM_Env_PineTree')
    parts = [
        cyl('Trunk', (0.0, 0.0, 0.4), 0.13, 0.8, M_TRUNK, vertices=8),
        cone('Tier1', (0.0, 0.0, 1.35), 1.15, 0.15, 1.5, M_PINE, vertices=8),
        cone('Tier2', (0.0, 0.0, 2.25), 0.85, 0.12, 1.3, M_PINE_D, vertices=8),
        cone('Tier3', (0.0, 0.0, 3.05), 0.55, 0.05, 1.1, M_PINE, vertices=8),
    ]
    parent_keep(parts, root)
    export_asset('SM_Env_PineTree', root, parts)

    rroot = make_root('SM_Env_RockCluster')
    rparts = []
    for name, loc, radius, scale, ry in (
            ('RockA', (0.0, 0.0, 0.4), 0.65, (1.0, 0.85, 0.7), 0.2),
            ('RockB', (0.6, 0.15, 0.28), 0.45, (1.0, 0.9, 0.75), 0.7),
            ('RockC', (-0.52, -0.1, 0.22), 0.32, (0.9, 1.0, 0.7), 1.3)):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=radius, location=loc,
                                              rotation=(0.0, 0.0, ry))
        o = bpy.context.active_object
        o.name = name
        o.scale = scale
        rparts.append(_finish(o, M_ROCK))
    parent_keep(rparts, rroot)
    export_asset('SM_Env_RockCluster', rroot, rparts)


def main():
    clear_scene()
    build_mob_unit()
    build_castle_base()
    build_gate_door()
    build_debris()
    build_gate_frame_and_glass()
    build_saw()
    build_barrier()
    build_env_props()
    print('Mob Rush asset kit exported to', EXPORT_DIR)


if __name__ == '__main__':
    main()
