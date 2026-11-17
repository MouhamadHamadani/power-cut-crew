"""Shared helpers for the scripted models of Power Cut Crew (ours: no license, no attribution).

Everything is written in UNITY space: x right, y up, z forward, metres (1 Blender unit = 1 m). The helpers convert to
Blender's space, so a part placed at (0, 0.6, 0.62) here ends up at local (0, 0.6, 0.62) in the Unity prefab.

Style: chunky flat-shaded low-poly, flat colours from one palette. Every face gets the UV of its colour's cell in a
64x64 palette texture and all models share one material ("Palette"); a few named materials stay separate because the
game drives them (windows that light up, parts tinted by player slot).
"""
import math
import os
import struct
import zlib

import bmesh
import bpy
from mathutils import Matrix, Vector

# ---------- palette ----------

PALETTE = [
    # brand (CLAUDE.md / logo)
    ("night", "0F1630"), ("lamp", "FFC93C"), ("cream", "FFF4DC"), ("orange", "C2661A"), ("cable_black", "05070F"), ("spark_red", "FF4D3D"),
    # generator and tools
    ("rust", "B5532A"), ("olive", "6B7A3A"), ("olive_dark", "4C5A2A"), ("jerry_red", "C8302A"), ("red_dark", "8E1F1C"),
    ("steel", "8A9099"), ("steel_dark", "4A4F57"), ("steel_light", "B9BEC6"), ("rubber", "1E1F22"), ("white", "F2F0EA"),
    ("blue_drum", "2B62A8"), ("blue_dark", "1E4577"), ("wood", "8A5A33"), ("wood_dark", "5E3C22"), ("plug_orange", "F08A1C"),
    # street
    ("concrete", "A9A59C"), ("concrete_dark", "7D7A73"), ("concrete_light", "C9C4B8"), ("sand", "D9C7A0"),
    ("plaster_yellow", "E0C48A"), ("plaster_pink", "D9A58F"), ("plaster_blue", "8FAFC4"), ("plaster_green", "9DB58F"),
    ("shutter_green", "2F6B4F"), ("shutter_brown", "6B4A3A"), ("awning_red", "C43C3C"), ("awning_green", "2F8F5B"),
    ("awning_blue", "2F6FB5"), ("awning_yellow", "E0A21F"), ("asphalt", "2E3036"), ("sidewalk", "8F8C86"), ("curb", "B8B4AA"),
    ("tank_black", "2A2C30"), ("plastic_blue", "3F7FD0"), ("plastic_green", "58A55C"), ("cone_orange", "F2701D"),
    ("leaf", "4E8F45"), ("leaf_dark", "356B33"), ("terracotta", "B8643C"), ("glass_dark", "22303F"),
    ("car_white", "E6E4DD"), ("car_red", "B8342E"), ("car_blue", "33598C"), ("tire", "17181A"), ("light_warm", "FFE2A0"),
    # people
    ("skin_1", "F1C9A5"), ("skin_2", "C68E5E"), ("skin_3", "7A4A2A"), ("hair", "1F1A17"), ("jeans", "34496B"), ("shoe", "2B2B2B"),
    ("cap_red", "C8302A"), ("cap_blue", "2F6FB5"), ("cap_green", "2F8F5B"), ("hair_grey", "8C8880"),
]
PALETTE_INDEX = {name: i for i, (name, _) in enumerate(PALETTE)}
GRID = 8
assert len(PALETTE) <= GRID * GRID

# materials the game drives itself: they keep their own slot instead of the palette
SPECIAL = {
    "Window": "22303F",   # building windows: emission by the building's power
    "Glow": "FFE2A0",     # lamp bulbs and lit signs
    "Tint": "FFFFFF",     # tinted by player slot at run time
    "Skin": "F1C9A5",     # tinted by the chosen skin tone at run time
}


def hex_rgb(h):
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def cell_uv(color):
    i = PALETTE_INDEX[color]
    return ((i % GRID + 0.5) / GRID, 1.0 - (i // GRID + 0.5) / GRID)


def write_palette_png(path, cell=8):
    """The palette as a 64x64 PNG (sRGB, 8 px cells), written with the standard library only."""
    size = GRID * cell
    rows = []
    for y in range(size):
        row = bytearray([0])
        for x in range(size):
            i = (y // cell) * GRID + x // cell
            r, g, b = (int(c * 255 + 0.5) for c in hex_rgb(PALETTE[i][1] if i < len(PALETTE) else "FF00FF"))
            row += bytes((r, g, b))
        rows.append(bytes(row))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(b"".join(rows), 9)) + chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png)


# ---------- Unity space ----------

# Unity (x, y, z) -> Blender (-x, -z, y). With the FBX exporter's -Z forward / Y up and Unity's import this round-trips exactly.
C = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
C_INV = C.inverted()


def umat(pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    """A Unity TRS matrix (Euler degrees, Unity's order: z, then x, then y)."""
    rx, ry, rz = (math.radians(a) for a in rot)
    r = Matrix.Rotation(ry, 4, "Y") @ Matrix.Rotation(rx, 4, "X") @ Matrix.Rotation(rz, 4, "Z")
    s = Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    return Matrix.Translation(Vector(pos)) @ r @ s


def to_blender(m_unity):
    return C @ m_unity @ C_INV


AXIS_ROT = {"y": (0, 0, 0), "x": (0, 0, -90), "z": (90, 0, 0)}   # turns a part whose axis is Unity y onto x or z


class Part:
    """One exported mesh object. Geometry is given in model space; the object's own origin is its pivot."""

    def __init__(self, name, pivot=(0, 0, 0), parent=None):
        self.name, self.pivot, self.parent = name, pivot, parent
        self.bm = bmesh.new()
        self.colors = []

    def slot(self, color):
        assert color in PALETTE_INDEX or color in SPECIAL, f"unknown colour {color}"
        if color not in self.colors:
            self.colors.append(color)
        return self.colors.index(color)

    def paint(self, verts, color):
        faces = {f for v in verts for f in v.link_faces}
        i = self.slot(color)
        for f in faces:
            f.material_index = i
            f.smooth = False
        return faces

    # ----- primitives (Unity space) -----

    def box(self, size, pos, color, rot=(0, 0, 0), bevel=0.0):
        m = to_blender(umat(pos, rot, size))
        verts = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)["verts"]
        self.paint(verts, color)
        if bevel > 0:
            edges = list({e for v in verts for e in v.link_edges})
            out = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, offset_type="OFFSET", segments=1, profile=0.5, affect="EDGES", clamp_overlap=True)
            i = self.slot(color)
            for f in out["faces"]:
                f.material_index = i
                f.smooth = False
        return self

    def cyl(self, radius, height, pos, color, axis="y", segs=12, radius2=None, rot=None):
        """A cylinder (or a cone / frustum with radius2: radius at the low end, radius2 at the high end of its axis)."""
        r = rot if rot is not None else AXIS_ROT[axis]
        m = to_blender(umat(pos, r))
        verts = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius,
                                      radius2=radius if radius2 is None else radius2, depth=height, matrix=m)["verts"]
        self.paint(verts, color)
        return self

    def ball(self, radius, pos, color, segs=8, rings=6, scale=(1, 1, 1)):
        m = to_blender(umat(pos, (0, 0, 0), scale))
        verts = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=radius, matrix=m)["verts"]
        self.paint(verts, color)
        return self

    def torus(self, major, minor, pos, color, axis="y", segs=14, sides=6, rot=None, squash=(1, 1, 1)):
        """A ring around the given axis."""
        m = to_blender(umat(pos, rot if rot is not None else AXIS_ROT[axis], squash))
        verts = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            ring = []
            for j in range(sides):
                b = 2 * math.pi * j / sides
                r = major + minor * math.cos(b)
                # local Blender space with the ring's axis on Blender z (Unity y)
                ring.append(self.bm.verts.new(m @ Vector((r * math.cos(a), r * math.sin(a), minor * math.sin(b)))))
            verts.append(ring)
        new = []
        for i in range(segs):
            for j in range(sides):
                a, b = verts[i][j], verts[(i + 1) % segs][j]
                c, d = verts[(i + 1) % segs][(j + 1) % sides], verts[i][(j + 1) % sides]
                new.append(self.bm.faces.new((a, b, c, d)))
        bmesh.ops.recalc_face_normals(self.bm, faces=new)
        self.paint([v for ring in verts for v in ring], color)
        return self

    def poly(self, points, faces, color):
        """A closed shape from its own points (Unity space) and faces (index lists)."""
        verts = [self.bm.verts.new(C @ Vector(p)) for p in points]
        new = [self.bm.faces.new([verts[i] for i in f]) for f in faces]
        bmesh.ops.recalc_face_normals(self.bm, faces=new)
        self.paint(verts, color)
        return self

    def wedge(self, size, pos, color, rot=(0, 0, 0)):
        """A ramp: full height at the back (-z), down to nothing at the front (+z)."""
        m = umat(pos, rot, size)
        pts = [(-0.5, -0.5, -0.5), (0.5, -0.5, -0.5), (0.5, -0.5, 0.5), (-0.5, -0.5, 0.5), (-0.5, 0.5, -0.5), (0.5, 0.5, -0.5)]
        pts = [tuple(m @ Vector(p)) for p in pts]
        return self.poly(pts, [(0, 1, 2, 3), (0, 4, 5, 1), (4, 3, 2, 5), (0, 3, 4), (1, 5, 2)], color)

    def tube(self, points, radius, color, sides=6):
        """A pipe through points (straight pieces with ball joints): hoses, handles, cables."""
        for a, b in zip(points, points[1:]):
            va, vb = Vector(a), Vector(b)
            d = vb - va
            if d.length < 1e-6:
                continue
            # rotation that takes Unity y onto the piece's direction
            q = Vector((0, 1, 0)).rotation_difference(d.normalized())
            m = Matrix.Translation((va + vb) / 2) @ q.to_matrix().to_4x4()
            verts = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=sides, radius1=radius, radius2=radius,
                                          depth=d.length, matrix=to_blender(m))["verts"]
            self.paint(verts, color)
        for p in points[1:-1]:
            self.ball(radius, p, color, segs=sides, rings=4)
        return self


class Model:
    """A model = named parts (mesh objects) and empties, exported as one FBX.

    flat=True exports every part and empty at the top level (no parenting; each object's origin at its pivot, world placement). The parent names stay in
    the parts for Unity to rebuild the hierarchy (Editor/CharacterSetup): Blender's FBX export with bake_space_transform gives parented objects extra
    90 degree turns and offsets on the wrong axes (Prompt 11, bug 4)."""

    def __init__(self, name, flat=False):
        self.name = name
        self.flat = flat
        self.parts = {}
        self.empties = []
        self.main = self.part(name)

    def part(self, name, pivot=(0, 0, 0), parent=None):
        if name not in self.parts:
            self.parts[name] = Part(name, pivot, parent)
        return self.parts[name]

    def empty(self, name, pos, rot=(0, 0, 0), parent=None):
        self.empties.append((name, pos, rot, parent))

    def __getattr__(self, item):
        # model.box(...) draws on the main part
        return getattr(self.main, item)


# ---------- scene, export, preview ----------

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _material(name, rgb, palette_image=None):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1.0)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.8
        if palette_image is not None:
            tex = nodes.new("ShaderNodeTexImage")
            tex.image = palette_image
            tex.interpolation = "Closest"
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            nodes.active = tex
    return mat


def realize(model, palette_png):
    """Turn a Model into Blender objects in the current (empty) scene. Returns the objects."""
    image = bpy.data.images.load(palette_png, check_existing=True)
    palette_mat = _material("Palette", (1, 1, 1), image)
    scene = bpy.context.scene
    objects = {}
    for part in model.parts.values():
        bm = part.bm
        if len(bm.faces) == 0:
            continue
        uv = bm.loops.layers.uv.new("UVMap")
        final = ["Palette"] + [c for c in part.colors if c in SPECIAL]
        for f in bm.faces:
            color = part.colors[f.material_index]
            if color in SPECIAL:
                f.material_index = final.index(color)
                u, v = 0.5, 0.5
            else:
                f.material_index = 0
                u, v = cell_uv(color)
            for loop in f.loops:
                loop[uv].uv = (u, v)
        pivot_b = C @ Vector(part.pivot)
        bmesh.ops.translate(bm, verts=bm.verts, vec=-pivot_b)
        mesh = bpy.data.meshes.new(part.name)
        bm.to_mesh(mesh)
        bm.free()
        for name in final:
            mesh.materials.append(palette_mat if name == "Palette" else _material(name, hex_rgb(SPECIAL[name])))
        obj = bpy.data.objects.new(part.name, mesh)
        obj.location = pivot_b
        scene.collection.objects.link(obj)
        objects[part.name] = obj
    for name, pos, rot, parent in model.empties:
        obj = bpy.data.objects.new(name, None)
        obj.empty_display_size = 0.05
        obj.matrix_world = to_blender(umat(pos, rot))
        scene.collection.objects.link(obj)
        objects[name] = obj
    bpy.context.view_layer.update()
    if model.flat:
        return list(objects.values())
    for part in model.parts.values():
        if part.parent and part.name in objects and part.parent in objects:
            child, parent = objects[part.name], objects[part.parent]
            child.parent = parent
            child.matrix_parent_inverse = parent.matrix_world.inverted()
    for name, pos, rot, parent in model.empties:
        if parent and parent in objects:
            objects[name].parent = objects[parent]
            objects[name].matrix_parent_inverse = objects[parent].matrix_world.inverted()
    bpy.context.view_layer.update()
    return list(objects.values())


def export_fbx(objects, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH", "EMPTY"},
        axis_forward="-Z", axis_up="Y", global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
        path_mode="STRIP", embed_textures=False)


def bounds(objects):
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    for o in objects:
        if o.type != "MESH":
            continue
        for corner in o.bound_box:
            w = o.matrix_world @ Vector(corner)
            lo = Vector((min(lo.x, w.x), min(lo.y, w.y), min(lo.z, w.z)))
            hi = Vector((max(hi.x, w.x), max(hi.y, w.y), max(hi.z, w.z)))
    return lo, hi


def render_preview(objects, path, size=(480, 360), view=(35.0, 20.0)):
    """A fixed three-quarter view (yaw from the front-right, pitch from above), fitted to the model, Workbench, palette colours."""
    scene = bpy.context.scene
    lo, hi = bounds(objects)
    center = (lo + hi) / 2
    radius = max((hi - lo).length / 2, 0.05)
    yaw, pitch = math.radians(view[0]), math.radians(view[1])
    # Unity front is +z = Blender -y; look from the front-right, a little above
    direction = Vector((-math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = radius * 2.3
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = center + direction * (radius * 6 + 2)
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.clip_end = radius * 20 + 20
    scene.camera = cam
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 100
    scene.render.film_transparent = False
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "TEXTURE"
    shading.show_shadows = True
    shading.show_cavity = True
    shading.show_object_outline = True
    shading.object_outline_color = (0.02, 0.03, 0.06)
    world = bpy.data.worlds.new("PreviewWorld")
    world.color = (0.17, 0.2, 0.28)
    scene.world = world
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
