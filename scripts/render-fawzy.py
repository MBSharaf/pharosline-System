"""Builds Fairouz (called Fawzy in the code), the original PHAROSLINE robot, and renders one transparent layer per body part.

Run: blender --background --factory-startup --python scripts/render-fawzy.py -- <output dir> [layer ...]

Every layer shares one 459x560 canvas (rendered at double size), so the web rig stacks them and rotates each one about
the joint positions below (given in canvas pixels, origin top left).
"""
import math
import sys

import bpy
from mathutils import Vector

WIDTH, HEIGHT = 459, 560
OUT, *ONLY = sys.argv[sys.argv.index("--") + 1 :]

NECK = (229.5, 216)
SHOULDERS = {"left": (150, 268), "right": (309, 268)}
HIPS = {"left": (196, 414), "right": (263, 414)}


def at(px, py, depth=0.0):
    """Canvas pixel to world position. Negative depth is towards the camera."""
    return Vector(((px - WIDTH / 2) / 100, depth, (HEIGHT - py) / 100))


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def material(name, color, roughness=0.3, metallic=0.0, coat=0.0, emission=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")

    def linear(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    rgba = [linear(int(color[i : i + 2], 16) / 255) for i in (0, 2, 4)] + [1]
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Coat Weight"].default_value = coat
    if emission:
        bsdf.inputs["Emission Color"].default_value = rgba
        bsdf.inputs["Emission Strength"].default_value = emission
    return mat


def two_tone(name, mask):
    """White shell with blue where mask(node, x, z) is above zero, so the boundary stays crisp at any size."""
    mat = material(name, "ECE9E2", 0.28, coat=0.5)
    tree = mat.node_tree
    bsdf = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")

    def node(operation, a, b=0.0):
        out = tree.nodes.new("ShaderNodeMath")
        out.operation = operation
        for i, value in enumerate((a, b)):
            if isinstance(value, (int, float)):
                out.inputs[i].default_value = value
            else:
                tree.links.new(value, out.inputs[i])
        return out.outputs[0]

    coords = tree.nodes.new("ShaderNodeTexCoord")
    split = tree.nodes.new("ShaderNodeSeparateXYZ")
    tree.links.new(coords.outputs["Object"], split.inputs[0])
    inside = node("GREATER_THAN", mask(node, split.outputs["X"], split.outputs["Z"]), 0.0)

    mix = tree.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    colors = [s for s in mix.inputs if s.type == "RGBA"]
    colors[0].default_value = bsdf.inputs["Base Color"].default_value
    colors[1].default_value = BLUE_RGBA
    tree.links.new(inside, mix.inputs[0])
    tree.links.new(next(s for s in mix.outputs if s.type == "RGBA"), bsdf.inputs["Base Color"])
    return mat


def crest(node, x, z):
    edge = node("ADD", node("MULTIPLY", node("MULTIPLY", x, x), 0.16 / 1.22 ** 2), 0.56)
    return node("MINIMUM", node("SUBTRACT", z, edge), node("SUBTRACT", 0.80, node("ABSOLUTE", x)))


def shoulders(node, x, z):
    dx = node("SUBTRACT", node("ABSOLUTE", x), 0.84)
    dz = node("SUBTRACT", z, 0.27)
    return node("SUBTRACT", 0.37 ** 2, node("ADD", node("MULTIPLY", dx, dx), node("MULTIPLY", dz, dz)))


WHITE = material("white", "ECE9E2", 0.28, coat=0.5)
BLUE = material("blue", "1D6FB8", 0.24, metallic=0.25, coat=0.6)
DARK = material("dark", "23272E", 0.38, coat=0.2)
VISOR = material("visor", "07090D", 0.16, coat=0.3)
IRIS = material("iris", "2F9BEA", 0.15, emission=0.55)
PUPIL = material("pupil", "03101F", 0.1)
SPARK = material("spark", "FFFFFF", 0.1, emission=1.6)
BLUE_RGBA = next(n for n in BLUE.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value[:]
AMBER = material("amber", "F0A52C", 0.25, coat=0.6, emission=0.45)
LIP = material("lip", "E9F6FF", 0.3, emission=0.9)
BLUSH = material("blush", "F08C9A", 0.5, emission=0.35)
TONGUE = material("tongue", "E0616B", 0.4, emission=0.25)

parts = {}


def keep(part, obj, mat=None):
    if mat is not None:
        obj.data.materials.append(mat)
    parts.setdefault(part, []).append(obj)
    return obj


def mesh_object(name, verts, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    for poly in mesh.polygons:
        poly.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    return obj


def blob(part, center, radii, mat, e1=1.0, e2=1.0):
    """Superellipsoid: e < 1 gives soft boxes. radii are (half width, half depth, half height)."""
    rows, cols = 64, 96

    def power(v, e):
        return math.copysign(abs(v) ** e, v)

    verts = []
    for i in range(rows + 1):
        lat = -math.pi / 2 + math.pi * i / rows
        for j in range(cols):
            lon = -math.pi + 2 * math.pi * j / cols
            verts.append((
                radii[0] * power(math.cos(lat), e1) * power(math.cos(lon), e2),
                radii[1] * power(math.cos(lat), e1) * power(math.sin(lon), e2),
                radii[2] * power(math.sin(lat), e1),
            ))
    faces = []
    for i in range(rows):
        for j in range(cols):
            a, b = i * cols + j, i * cols + (j + 1) % cols
            faces.append((a, b, b + cols, a + cols))
    obj = mesh_object(part, verts, faces)
    obj.location = center
    obj.data.materials.append(mat)
    return keep(part, obj)


def ball(part, center, radius, mat, squash=1.0):
    return blob(part, center, (radius, radius * squash, radius), mat)


def limb(part, start, end, r_start, r_end, mat):
    """Rounded tapered tube between two points."""
    axis = end - start
    length = axis.length
    sides, cap = 40, 10
    profile = [(r_start * math.cos(a), -r_start * math.sin(a) * 0.55) for a in
               (math.pi / 2 * (1 - i / cap) for i in range(cap + 1))]
    profile += [(r_end * math.cos(a), length + r_end * math.sin(a) * 0.55) for a in
                (math.pi / 2 * i / cap for i in range(cap + 1))]
    verts = [(r * math.cos(2 * math.pi * j / sides), r * math.sin(2 * math.pi * j / sides), z)
             for r, z in profile for j in range(sides)]
    faces = []
    for i in range(len(profile) - 1):
        for j in range(sides):
            a, b = i * sides + j, i * sides + (j + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    obj = mesh_object(part, verts, faces)
    obj.location = start
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis.normalized())
    return keep(part, obj, mat)


def stroke(part, points, radius, mat):
    curve = bpy.data.curves.new(part, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.use_fill_caps = True
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for point, co in zip(spline.points, points):
        point.co = (*co, 1)
    obj = bpy.data.objects.new(part, curve)
    scene.collection.objects.link(obj)
    keep(part, obj, mat)
    for end in (points[0], points[-1]):
        ball(part, Vector(end), radius, mat)
    return obj


# ---------------------------------------------------------------- head
HEAD_C = at(229.5, 132)
HEAD_R = (1.22, 0.92, 0.90)
# The blue crest sweeps over the top of the skull.
blob("head", HEAD_C, HEAD_R, two_tone("crest", crest), 0.86, 0.86)

# Visor: a soft black screen standing just proud of the face.
FACE_Y = -0.62
blob("head", at(229.5, 141, FACE_Y), (0.93, 0.40, 0.63), VISOR, 0.72, 0.72)

# Ear pods with a blue ring and an amber light.
for side in (-1, 1):
    ear = at(229.5 + side * 121, 140, -0.05)
    blob("head", ear, (0.20, 0.34, 0.34), BLUE, 0.7, 1.0)
    blob("head", ear + Vector((side * 0.13, 0, 0)), (0.13, 0.23, 0.23), WHITE, 0.7, 1.0)
    ball("head", ear + Vector((side * 0.25, 0, 0)), 0.065, AMBER)

# Antenna: its amber tip is the lighthouse of PHAROSLINE.
limb("head", at(229.5, 52), at(229.5, 27), 0.045, 0.035, DARK)
ball("head", at(229.5, 22), 0.135, AMBER)
blob("head", at(229.5, 50), (0.20, 0.20, 0.09), BLUE, 0.8, 1.0)

FRONT = FACE_Y - 0.385


def eyes(part, opened):
    for side in (-1, 1):
        cx = 229.5 + side * 39
        if not opened:
            stroke(part, [at(cx - 19 + 38 * i / 12, 137 + 9 * math.sin(math.pi * i / 12), FRONT - 0.02)
                          for i in range(13)], 0.040, IRIS)
            for x, dx, dy in ((9, 3, 8), (15, 7, 6)):
                y = 137 + 9 * math.sin(math.pi * (x + 19) / 38)
                stroke(part, [at(cx + side * x, y, FRONT - 0.02), at(cx + side * (x + dx), y + dy, FRONT - 0.02)], 0.022, IRIS)
            continue
        for degrees in (22, 45, 68):  # lashes fan out from the upper outer edge
            sin, cos = math.sin(math.radians(degrees)), math.cos(math.radians(degrees))
            stroke(part, [at(cx + side * 20 * sin, 135 - 23 * cos, FRONT - 0.03),
                          at(cx + side * 30 * sin, 135 - 33 * cos, FRONT - 0.03)], 0.024, SPARK)
        blob(part, at(cx, 135, FRONT), (0.215, 0.065, 0.245), SPARK)
        blob(part, at(cx - side * 2, 137, FRONT - 0.045), (0.175, 0.045, 0.205), IRIS)
        blob(part, at(cx - side * 3, 139, FRONT - 0.075), (0.105, 0.030, 0.135), PUPIL)
        ball(part, at(cx + 6, 129, FRONT - 0.11), 0.045, SPARK, 0.4)
        ball(part, at(cx - 6, 148, FRONT - 0.11), 0.020, SPARK, 0.4)


def smile(part):
    stroke(part, [at(211 + 37 * i / 14, 171 + 9 * math.sin(math.pi * i / 14), FRONT - 0.015)
                  for i in range(15)], 0.026, LIP)


def open_mouth(part):
    blob(part, at(229.5, 177, FRONT + 0.01), (0.19, 0.05, 0.14), LIP)
    blob(part, at(229.5, 177, FRONT - 0.02), (0.16, 0.045, 0.115), PUPIL)
    blob(part, at(229.5, 182, FRONT - 0.045), (0.105, 0.030, 0.052), TONGUE)


eyes("face-open", True)
eyes("face-closed", False)
for face in ("face-open", "face-closed"):
    for side in (-1, 1):
        blob(face, at(229.5 + side * 62, 168, FRONT + 0.04), (0.105, 0.04, 0.055), BLUSH)
smile("mouth-smile")
open_mouth("mouth-open")

# ---------------------------------------------------------------- torso
limb("torso", at(229.5, 250), at(229.5, 212), 0.27, 0.24, DARK)
blob("torso", at(229.5, 297), (0.82, 0.60, 0.64), two_tone("chest", shoulders), 0.80, 0.86)
blob("torso", at(229.5, 362), (0.60, 0.46, 0.24), BLUE, 0.6, 0.9)
blob("torso", at(229.5, 396), (0.69, 0.52, 0.31), WHITE, 0.82, 0.9)
blob("torso", at(229.5, 291, -0.585), (0.245, 0.07, 0.245), DARK)
blob("torso", at(229.5, 291, -0.635), (0.165, 0.055, 0.165), AMBER)

# ---------------------------------------------------------------- arms
for name, side in (("left", -1), ("right", 1)):
    part = f"{name}-arm"
    shoulder = at(*SHOULDERS[name])
    elbow = at(229.5 + side * 118, 328, -0.05)
    wrist = at(229.5 + side * 132, 381, -0.12)
    ball(part, shoulder + Vector((side * 0.06, 0, 0)), 0.29, BLUE)
    limb(part, shoulder + Vector((side * 0.14, 0, -0.10)), elbow, 0.175, 0.115, WHITE)
    ball(part, elbow, 0.165, DARK)
    limb(part, elbow.lerp(wrist, 0.14), wrist, 0.135, 0.215, WHITE)
    ball(part, wrist, 0.175, DARK)
    palm = wrist + Vector((side * 0.025, -0.02, -0.23))
    blob(part, palm, (0.215, 0.165, 0.215), DARK, 0.85, 0.9)
    for i in range(3):
        base = palm + Vector((side * (-0.11 + 0.12 * i), -0.02, -0.12))
        tip = base + Vector((side * (-0.015 + 0.035 * i), -0.03, -0.22))
        limb(part, base, tip, 0.068, 0.056, DARK)
    limb(part, palm + Vector((-side * 0.14, -0.06, 0.02)), palm + Vector((-side * 0.26, -0.12, -0.13)), 0.074, 0.060, DARK)

# ---------------------------------------------------------------- legs
for name, side in (("left", -1), ("right", 1)):
    part = f"{name}-leg"
    hip = at(*HIPS[name])
    knee = at(229.5 + side * 41, 463, -0.03)
    ankle = at(229.5 + side * 45, 512, 0.0)
    ball(part, hip, 0.20, DARK)
    limb(part, hip, hip.lerp(knee, 0.82), 0.215, 0.150, WHITE)
    ball(part, knee, 0.180, DARK)
    limb(part, knee.lerp(ankle, 0.20), ankle, 0.175, 0.250, WHITE)
    ball(part, ankle, 0.165, DARK)
    foot_x = 229.5 + side * 49
    blob(part, at(foot_x, 533, -0.14), (0.35, 0.47, 0.20), WHITE, 0.75, 0.85)
    blob(part, at(foot_x, 548, -0.14), (0.37, 0.49, 0.085), DARK, 0.5, 0.85)

# ---------------------------------------------------------------- camera, light, render
camera_data = bpy.data.cameras.new("camera")
camera_data.type = "ORTHO"
camera_data.ortho_scale = HEIGHT / 100
camera = bpy.data.objects.new("camera", camera_data)
camera.location = (0, -12, HEIGHT / 200)
camera.rotation_euler = (math.pi / 2, 0, 0)
scene.collection.objects.link(camera)
scene.camera = camera

world = bpy.data.worlds.new("world")
scene.world = world
world.use_nodes = True
background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
background.inputs["Color"].default_value = (0.72, 0.78, 0.86, 1)
background.inputs["Strength"].default_value = 0.42


def sun(name, strength, direction, color=(1, 1, 1), angle=25):
    data = bpy.data.lights.new(name, "SUN")
    data.energy, data.color, data.angle = strength, color, math.radians(angle)
    light = bpy.data.objects.new(name, data)
    light.rotation_mode = "QUATERNION"
    light.rotation_quaternion = Vector(direction).normalized().to_track_quat("Z", "Y")
    scene.collection.objects.link(light)


sun("key", 2.1, (-0.7, -0.8, 0.8), (1.0, 0.96, 0.9))
sun("fill", 0.55, (1.0, -0.7, 0.05), (0.85, 0.91, 1.0), 60)
sun("rim", 2.6, (0.8, 0.7, 0.5), (0.7, 0.85, 1.0), 10)

scene.render.engine = "CYCLES"
scene.cycles.samples = 48
scene.cycles.use_denoising = True
scene.render.film_transparent = True
scene.render.resolution_x, scene.render.resolution_y = WIDTH, HEIGHT
scene.render.resolution_percentage = 200  # he fills a whole phone screen when opened
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"

# A head layer is the skull plus one face, so the web rig swaps faces by laying one head over another.
LAYERS = {
    "head": ("head", "face-open", "mouth-smile"),
    "head-blink": ("head", "face-closed", "mouth-smile"),
    "head-talk": ("head", "face-open", "mouth-open"),
    "torso": ("torso",),
    "left-arm": ("left-arm",),
    "right-arm": ("right-arm",),
    "left-leg": ("left-leg",),
    "right-leg": ("right-leg",),
}

for layer, groups in LAYERS.items():
    if ONLY and layer not in ONLY:
        continue
    for name, objects in parts.items():
        for obj in objects:
            obj.hide_render = name not in groups
    scene.render.filepath = f"{OUT}/{layer}.png"
    bpy.ops.render.render(write_still=True)
    print("rendered", layer)
