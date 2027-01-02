"""Turns the generated Kaito mesh into the game's rigged, animated model and exports it as one GLB.

Run from the repository root (Blender 5.3):

    blender --background --factory-startup --python tools/art/blender/kaito.py -- [--preview DIR]

Reads ``source/kaito_trellis.glb`` (made with the trellis-community TRELLIS space from
``source/kaito_front.jpeg``, a Gemini concept the owner approved on 2027-01-02) and writes
``assets/3d/wardline/heroes/kaito.glb``. ``--preview DIR`` also renders check images there.

The script scales the mesh to 1.8 m, puts the concept's face on the head, brightens the dark
texture, makes the cyan strips glow, adds the Data-Blade, builds the skeleton and keys the animations.

Conventions the game relies on:

* Metres, feet at the origin, facing Blender -Y (Godot +Z). The character's right hand is on -X.
* Bones ``root``, ``torso``, ``head``, ``arm-left``, ``arm-right``, ``leg-left``, ``leg-right`` keep
  the names of the Kenney characters it replaces; forearms and shins are added.
* Animation names and lengths match the Kenney characters, because game code plays them by name.
* The blade is part of the ``kaito-body`` mesh, on its own ``blade`` bone in the right hand, so the game
  attaches no weapon and the ground pound can turn the grip over.
"""

import math
import pathlib
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

FPS = 30
HEIGHT = 1.8
HERE = pathlib.Path(__file__).resolve().parent
OUTPUT = HERE.parents[2] / "assets/3d/wardline/heroes/kaito.glb"

# Where the figure stands in source/kaito_front.jpeg, in pixels: top of the hair, soles, middle.
PICTURE_TOP, PICTURE_BOTTOM, PICTURE_MIDDLE = 77, 2231, 864
# The part of the head that takes the picture's face, in metres.
FACE_HALF_WIDTH, FACE_LOW, FACE_HIGH = 0.085, 1.425, 1.585


def linear(value):
    """Converts one sRGB channel (0-255) to the linear value Blender materials expect."""
    c = value / 255
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def material(name, rgb, roughness=0.75, metallic=0.0, glow=0.0):
    """Creates a flat-colour material; ``glow`` above zero makes it emit its own colour."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    shader = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    colour = (*[linear(c) for c in rgb], 1)
    shader.inputs["Base Color"].default_value = colour
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    if glow:
        shader.inputs["Emission Color"].default_value = colour
        shader.inputs["Emission Strength"].default_value = glow
    return mat


def add_mesh(bm, mat, bone):
    """Turns a bmesh into an object with one material, fully weighted to one bone."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("part")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    obj = bpy.data.objects.new("part", mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.vertex_groups.new(name=bone).add(range(len(mesh.vertices)), 1.0, "REPLACE")
    return obj


def select_only(objects, active):
    """Makes ``objects`` the selection, with ``active`` as the active one, for operators."""
    for obj in bpy.context.scene.collection.objects:
        obj.select_set(obj in objects)
    bpy.context.view_layer.objects.active = active


def pixels(image):
    """An image's pixels as a ``(rows, columns, 4)`` array, bottom row first."""
    width, height = image.size
    data = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(data)
    return data.reshape(height, width, 4)


def new_image(name, data):
    """Makes a packed image from a ``(rows, columns, 4)`` array, so the export can embed it."""
    image = bpy.data.images.new(name, data.shape[1], data.shape[0], alpha=True)
    image.pixels.foreach_set(data.astype(np.float32).ravel())
    image.pack()
    return image


def textured(name, image, glow=None, strength=1.0):
    """A matt material showing ``image``; ``glow`` is an optional emission map."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.85
    base = nodes.new("ShaderNodeTexImage")
    base.image = image
    links.new(base.outputs["Color"], shader.inputs["Base Color"])
    if glow:
        emission = nodes.new("ShaderNodeTexImage")
        emission.image = glow
        links.new(emission.outputs["Color"], shader.inputs["Emission Color"])
        shader.inputs["Emission Strength"].default_value = strength
    return mat


def load_mesh():
    """Imports the generated mesh, applies its transforms and stands it 1.8 m tall on the origin."""
    bpy.ops.import_scene.gltf(filepath=str(HERE / "source/kaito_trellis.glb"))
    body = next(o for o in bpy.context.scene.collection.objects if o.type == "MESH")
    world = body.matrix_world.copy()
    body.parent = None
    body.data.transform(world)
    body.matrix_world = Matrix.Identity(4)
    for obj in list(bpy.context.scene.collection.objects):
        if obj != body:
            bpy.data.objects.remove(obj)
    low = min(v.co.z for v in body.data.vertices)
    high = max(v.co.z for v in body.data.vertices)
    body.data.transform(Matrix.Scale(HEIGHT / (high - low), 4) @ Matrix.Translation((0, 0, -low)))
    select_only([body], body)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0005)  # Merges split seams so outlines do not crack.
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.shade_smooth()
    return body


def brighten(body):
    """Lifts the very dark generated texture and builds a glow map from its cyan strips."""
    source = next(n.image for n in body.data.materials[0].node_tree.nodes if n.type == "TEX_IMAGE")
    data = pixels(source).copy()
    rgb = data[..., :3]
    cyan = (rgb[..., 2] > 0.35) & (rgb[..., 1] > 0.3) & (rgb[..., 2] - rgb[..., 0] > 0.2)
    rgb[:] = np.clip(rgb ** 0.82 * 1.12, 0, 1)
    glow = np.zeros_like(data)
    glow[..., 3] = 1
    glow[cyan, :3] = rgb[cyan]
    body.data.materials[0] = textured("body", new_image("kaito-body-colour", data),
                                      new_image("kaito-body-glow", glow), 0.9)


def paint_face(body):
    """Projects the approved picture's face onto the front of the head.

    The picture is a straight front view of the same figure, so a flat projection along Y lines up.
    """
    picture = bpy.data.images.load(str(HERE / "source/kaito_front.jpeg"))
    full = pixels(picture)
    rows, columns = full.shape[:2]
    per_metre = (PICTURE_BOTTOM - PICTURE_TOP) / HEIGHT
    left = int(PICTURE_MIDDLE - FACE_HALF_WIDTH * per_metre)
    right = int(PICTURE_MIDDLE + FACE_HALF_WIDTH * per_metre)
    top = int(PICTURE_BOTTOM - FACE_HIGH * per_metre)
    bottom = int(PICTURE_BOTTOM - FACE_LOW * per_metre)
    crop = full[rows - bottom:rows - top, left:right].copy()
    mesh = body.data
    mesh.materials.append(textured("face", new_image("kaito-face", crop)))
    uv = mesh.uv_layers.active.data
    painted = 0
    for face in mesh.polygons:
        centre = face.center
        if not (abs(centre.x) < FACE_HALF_WIDTH * 0.9 and FACE_LOW < centre.z < FACE_HIGH - 0.005
                and centre.y < -0.03 and face.normal.y < -0.25):
            continue
        face.material_index = 1
        painted += 1
        for loop in face.loop_indices:
            point = mesh.vertices[mesh.loops[loop].vertex_index].co
            uv[loop].uv = ((point.x * per_metre + PICTURE_MIDDLE - left) / (right - left),
                           (point.z * per_metre - (PICTURE_BOTTOM - bottom)) / (bottom - top))
    print("face polygons", painted)


def build_blade():
    """The Data-Blade: long and single-edged, held forward and down in the right hand."""
    wrap = material("grip", (24, 22, 30), 0.6)
    guard = material("guard", (74, 84, 108), 0.45, 0.35)
    steel = material("steel", (200, 214, 230), 0.25, 0.8)
    cyan = material("spine", (0, 215, 245), 0.4, glow=0.9)
    hand = Vector(HAND)
    forward = Vector((0, -0.94, -0.34)).normalized()
    up = Vector((0, -0.34, 0.94)).normalized()
    frame = Matrix((Vector((1, 0, 0)), forward, up)).transposed()
    parts = []

    def along(offset, width, length, height, mat, shift=0.0):
        """Adds a box on the blade's axis: ``offset`` along it, ``shift`` towards its back."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for vert in bm.verts:
            vert.co = Vector((vert.co.x * width, vert.co.y * length, vert.co.z * height))
        bmesh.ops.transform(bm, matrix=Matrix.Translation(hand + forward * offset + up * shift) @ frame.to_4x4(),
                            verts=bm.verts)
        parts.append(add_mesh(bm, mat, "blade"))

    along(-0.04, 0.032, 0.24, 0.04, wrap)
    along(-0.17, 0.04, 0.03, 0.05, guard)
    along(0.09, 0.1, 0.022, 0.082, guard)
    along(0.53, 0.014, 0.86, 0.06, steel)
    along(0.51, 0.022, 0.82, 0.018, cyan, 0.031)

    tip = bmesh.new()
    base = hand + forward * 0.96
    points = [base + up * 0.03, base - up * 0.03, base + forward * 0.12 + up * 0.04]
    front = [tip.verts.new(p + Vector((0.007, 0, 0))) for p in points]
    back = [tip.verts.new(p - Vector((0.007, 0, 0))) for p in points]
    tip.faces.new(front)
    tip.faces.new(back[::-1])
    for i in range(3):
        tip.faces.new((front[i], back[i], back[(i + 1) % 3], front[(i + 1) % 3]))
    parts.append(add_mesh(tip, steel, "blade"))
    return parts


# Joints measured on the generated mesh, which stands in an A-pose.
HAND = (-0.43, -0.015, 0.845)
BONES = (
    # name, parent, head, tail
    ("root", None, (0, 0, 0.95), (0, 0, 1.05)),
    ("torso", "root", (0, 0, 1.05), (0, 0, 1.40)),
    ("head", "torso", (0, 0, 1.43), (0, 0, 1.75)),
    ("arm-left", "torso", (0.20, 0, 1.36), (0.31, 0, 1.13)),
    ("forearm-left", "arm-left", (0.31, 0, 1.13), (0.43, 0, 0.84)),
    ("arm-right", "torso", (-0.20, 0, 1.36), (-0.31, 0, 1.13)),
    ("forearm-right", "arm-right", (-0.31, 0, 1.13), (-0.43, 0, 0.84)),
    ("blade", "forearm-right", HAND, (HAND[0], HAND[1] - 0.3, HAND[2] - 0.108)),
    ("leg-left", "root", (0.11, 0, 0.93), (0.15, 0, 0.50)),
    ("shin-left", "leg-left", (0.15, 0, 0.50), (0.19, 0, 0.08)),
    ("leg-right", "root", (-0.11, 0, 0.93), (-0.15, 0, 0.50)),
    ("shin-right", "leg-right", (-0.15, 0, 0.50), (-0.19, 0, 0.08)),
)


def arm_edge(z):
    """How far from the middle the arm starts at a height, below where it joins the shoulder."""
    return 0.29 if z < 1.0 else 0.235 if z < 1.1 else 0.185


def weigh(body, rig):
    """Gives every vertex bone weights.

    Blender's automatic weights fail on generated meshes with holes, so they are worked out on a
    watertight voxel copy and transferred back. Rules then stop the arms dragging the armour skirt
    and the torso dragging the hands, and keep the large left shoulder plate partly on the torso.
    """
    proxy = body.copy()
    proxy.data = body.data.copy()
    bpy.context.scene.collection.objects.link(proxy)
    remesh = proxy.modifiers.new("voxel", "REMESH")
    remesh.mode, remesh.voxel_size = "VOXEL", 0.012
    select_only([proxy], proxy)
    bpy.ops.object.modifier_apply(modifier="voxel")
    select_only([proxy, rig], rig)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    body.vertex_groups.clear()
    for bone in rig.data.bones:
        body.vertex_groups.new(name=bone.name)
    transfer = body.modifiers.new("weights", "DATA_TRANSFER")
    transfer.object = proxy
    transfer.use_vert_data = True
    transfer.data_types_verts = {"VGROUP_WEIGHTS"}
    transfer.vert_mapping = "POLYINTERP_NEAREST"
    transfer.layers_vgroup_select_src = "ALL"
    transfer.layers_vgroup_select_dst = "NAME"
    select_only([body], body)
    bpy.ops.object.modifier_apply(modifier="weights")
    bpy.data.objects.remove(proxy)

    names = [group.name for group in body.vertex_groups]
    for vert in body.data.vertices:
        x, z = vert.co.x, vert.co.z
        side = "left" if x > 0 else "right"
        weights = {names[g.group]: g.weight for g in vert.groups if g.weight > 0.001}
        if z < 1.22:
            if z > 0.72 and abs(x) > arm_edge(z):  # Lower down, wide parts are boots, not hands.
                weights = {k: v for k, v in weights.items() if k in (f"arm-{side}", f"forearm-{side}")}
                if z < 0.95:
                    weights = {f"forearm-{side}": 1.0}
                weights = weights or {f"forearm-{side}" if z < 1.13 else f"arm-{side}": 1.0}
            else:
                weights = {k: v for k, v in weights.items() if "arm" not in k} or {"root": 1.0}
        if 0.62 < z < 1.0 and abs(x) <= arm_edge(z):  # The armour skirt follows the hips more than the legs.
            total = sum(weights.values())
            weights = {k: v / total * 0.5 for k, v in weights.items()}
            weights["root"] = weights.get("root", 0) + 0.5
        if x > 0.17 and z > 1.36 and z < 1.6:  # The large shoulder plate.
            weights = {"arm-left": 0.5, "torso": 0.5}
        if z > 1.52 and abs(x) < 0.2:
            weights = {"head": 1.0}
        total = sum(weights.values())
        if total <= 0:
            weights, total = {"torso": 1.0}, 1.0
        for group in body.vertex_groups:
            group.remove([vert.index])
        for name, value in weights.items():
            body.vertex_groups[name].add([vert.index], value / total, "REPLACE")


def build_rig(body, blade):
    """Creates the armature, weighs the body, joins the blade to it and binds both."""
    armature = bpy.data.armatures.new("kaito-rig")
    rig = bpy.data.objects.new("kaito", armature)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head, tail in BONES:
        bone = armature.edit_bones.new(name)
        bone.head, bone.tail = head, tail
        if parent:
            bone.parent = armature.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    # The automatic weights must not give any of the body to the blade.
    rig.data.bones["blade"].use_deform = False
    weigh(body, rig)
    rig.data.bones["blade"].use_deform = True
    select_only([body, *blade], body)
    bpy.ops.object.join()
    body.name = body.data.name = "kaito-body"
    body.parent = rig
    body.modifiers.new("rig", "ARMATURE").object = rig
    return rig


# Pose angles are degrees about the armature's axes: x pitch, y roll, z yaw.
# For a hanging limb, negative x swings it forward. Positive x leans the torso forward.
# The right arm moves away from the body with positive y, the left with negative y.
# A negative x on a forearm bends the elbow; a positive x on a shin bends the knee.
SPREAD = {"arm-left": 11, "arm-right": -11, "leg-left": 4, "leg-right": -4}
GUARD = {"arm-right": (-22, 6, 0), "forearm-right": (-38, 0, 0), "arm-left": (4, -6, 0), "forearm-left": (-14, 0, 0),
         "leg-left": (-4, -3, 0), "leg-right": (3, 3, 0), "shin-left": (6, 0, 0), "shin-right": (4, 0, 0)}


def pose(base=GUARD, lift=0.0, **changes):
    """A full pose: the base with some bones replaced. ``lift`` raises the hips, in metres.

    Bone names are given with underscores (``arm_right``).
    """
    result = dict(base)
    result.update({name.replace("_", "-"): value for name, value in changes.items()})
    result["lift"] = lift
    return result


def stride(arm, leg, knee_front, knee_back, lean, lift, left_leads):
    """One contact pose of a walk or run; the blade arm swings less than the free arm."""
    sign = 1 if left_leads else -1
    return pose(lift=lift, torso=(lean, 0, 5 * sign), head=(-lean * 0.6, 0, -5 * sign),
                leg_left=(-leg * sign, -2, 0), leg_right=(leg * sign, 2, 0),
                shin_left=(knee_front if left_leads else knee_back, 0, 0),
                shin_right=(knee_back if left_leads else knee_front, 0, 0),
                arm_left=(arm * sign, -7, 0), forearm_left=(-28, 0, 0),
                arm_right=(-18 - arm * 0.35 * sign, 8, 0), forearm_right=(-40, 0, 0))


def passing(lean, lift, knee, swing_left):
    """The mid-step pose, with one leg passing under the hips."""
    return pose(lift=lift, torso=(lean, 0, 0), head=(-lean * 0.6, 0, 0),
                leg_left=(-6 if swing_left else 4, -2, 0), leg_right=(4 if swing_left else -6, 2, 0),
                shin_left=(knee if swing_left else 6, 0, 0), shin_right=(6 if swing_left else knee, 0, 0),
                arm_left=(0, -7, 0), forearm_left=(-26, 0, 0), arm_right=(-18, 8, 0), forearm_right=(-40, 0, 0))


def animations():
    """Every animation as ``name: (seconds, [(fraction_of_length, pose), ...])``.

    Names and lengths are those of the Kenney characters.
    """
    rest = pose()
    breathe = pose(lift=-0.012, torso=(2.5, 0, 0), head=(-1.5, 0, 0), arm_left=(5, -9, 0),
                   arm_right=(-24, 8, 0), forearm_right=(-41, 0, 0))
    walk = [stride(22, 26, 8, 30, 4, -0.02, True), passing(4, 0.015, 45, False),
            stride(22, 26, 8, 30, 4, -0.02, False), passing(4, 0.015, 45, True)]
    run = [stride(45, 42, 20, 70, 16, -0.035, True), passing(16, 0.035, 100, False),
           stride(45, 42, 20, 70, 16, -0.035, False), passing(16, 0.035, 100, True)]

    windup = pose(torso=(-4, 0, -40), head=(0, 0, 30), arm_right=(-105, 45, -35), forearm_right=(-55, 0, 0),
                  arm_left=(-35, -20, 0), forearm_left=(-55, 0, 0), leg_left=(-18, -4, 0), leg_right=(14, 4, 0))
    cut = pose(lift=-0.07, torso=(12, 0, 38), head=(-6, 0, -28), arm_right=(-62, -6, 55), forearm_right=(-8, 0, 0),
               arm_left=(28, -30, 0), forearm_left=(-30, 0, 0), leg_left=(-32, -4, 0), shin_left=(34, 0, 0),
               leg_right=(24, 4, 0), shin_right=(12, 0, 0))
    follow = pose(cut, lift=-0.08, torso=(14, 0, 48), arm_right=(-30, -10, 60), forearm_right=(-14, 0, 0))

    hold = pose(torso=(3, 0, -14), head=(0, 0, 12), arm_right=(-78, 10, 22), forearm_right=(-18, 0, 0),
                arm_left=(-55, -8, -30), forearm_left=(-48, 0, 0), leg_left=(-14, -4, 0), leg_right=(12, 4, 0))
    recoil = pose(hold, torso=(-5, 0, -14), arm_right=(-96, 10, 22), arm_left=(-72, -8, -30))

    kick_ready = pose(torso=(-6, 0, 0), leg_right=(-60, 4, 0), shin_right=(90, 0, 0), arm_left=(-30, -35, 0))
    kick = pose(torso=(-16, 0, 10), head=(10, 0, 0), leg_right=(-92, 4, 0), shin_right=(8, 0, 0),
                arm_left=(25, -40, 0), arm_right=(10, 30, 0), forearm_right=(-35, 0, 0))

    nod = pose(head=(18, 0, 0), torso=(5, 0, 0))
    shake_left, shake_right = pose(head=(0, 0, 24)), pose(head=(0, 0, -24))

    stagger = pose(lift=-0.12, torso=(-22, 0, 10), head=(-18, 0, 0), arm_left=(-30, -60, 0), arm_right=(-20, 55, 0),
                   leg_left=(-24, -4, 0), shin_left=(40, 0, 0))
    down = pose(lift=-0.83, root=(-88, 0, 0), torso=(-3, 0, 6), head=(6, 0, 30), arm_left=(10, -70, 0),
                forearm_left=(-20, 0, 0), arm_right=(6, 62, 0), forearm_right=(0, 0, -90), leg_left=(-6, -12, 0),
                leg_right=(4, 10, 0), shin_left=(8, 0, 0), shin_right=(24, 0, 0))

    crouch = pose(lift=-0.3, torso=(22, 0, 0), head=(-14, 0, 0), leg_left=(-55, -6, 0), shin_left=(85, 0, 0),
                  leg_right=(-35, 6, 0), shin_right=(80, 0, 0), arm_left=(20, -35, 0), arm_right=(15, 35, 0))
    airborne = pose(torso=(8, 0, 0), head=(-6, 0, 0), leg_left=(-60, -5, 0), shin_left=(80, 0, 0),
                    leg_right=(-10, 5, 0), shin_right=(45, 0, 0), arm_left=(-35, -55, 0), arm_right=(-25, 50, 0),
                    forearm_right=(-30, 0, 0))

    # The ground pound: the blade is turned point-down (its own bone) and driven into the ground.
    raised = pose(torso=(-8, 0, 0), head=(12, 0, 0), arm_right=(-135, 14, 24), forearm_right=(-40, 0, 0),
                  arm_left=(-135, -14, -24), forearm_left=(-40, 0, 0), blade=(-100, 0, 0), leg_left=(-70, -5, 0),
                  shin_left=(95, 0, 0), leg_right=(-20, 5, 0), shin_right=(85, 0, 0))
    slam = pose(lift=-0.45, torso=(42, 0, 8), head=(-24, 0, -6), arm_right=(-62, -4, 20), forearm_right=(-22, 0, 0),
                arm_left=(-66, 4, -32), forearm_left=(-34, 0, 0), blade=(115, 0, 0), leg_left=(-82, -8, 0),
                shin_left=(88, 0, 0), leg_right=(2, 8, 0), shin_right=(96, 0, 0))
    driven = pose(slam, lift=-0.5, torso=(48, 0, 8))
    astride = pose(lift=-0.06, torso=(12, 0, 0), head=(-8, 0, 0), leg_left=(-14, -4, 0), leg_right=(10, 4, 0),
                   arm_right=(-24, 8, 0), forearm_right=(-44, 0, 0))

    seated = pose(lift=-0.3, torso=(12, 0, 0), head=(-10, 0, 0), leg_left=(-80, -8, 0), shin_left=(80, 0, 0),
                  leg_right=(-80, 8, 0), shin_right=(80, 0, 0), arm_left=(-55, -8, 0), forearm_left=(-25, 0, 0),
                  arm_right=(-55, 8, 0), forearm_right=(-25, 0, 0))

    def loop(keys):
        """Spaces poses evenly and returns to the first, so the cycle repeats cleanly."""
        return [(i / len(keys), p) for i, p in enumerate(keys)] + [(1.0, keys[0])]

    return {
        "idle": (1.333, loop([rest, breathe])),
        "walk": (0.667, loop(walk)),
        "sprint": (0.5, loop(run)),
        "jump": (0.5, [(0, crouch), (0.3, airborne), (1, airborne)]),
        "crouch": (0.2, [(0, rest), (0.5, crouch), (1, crouch)]),
        "pound-fall": (0.1, [(0, raised), (1, raised)]),
        "pound-land": (0.55, [(0, slam), (0.15, driven), (0.7, driven), (1, astride)]),
        "drive": (0.167, [(0, seated), (1, seated)]),
        "die": (0.333, [(0, rest), (0.45, stagger), (1, down)]),
        "holding-right": (0.167, [(0, hold), (1, hold)]),
        "holding-right-shoot": (0.2, [(0, hold), (0.4, recoil), (1, hold)]),
        "attack-melee-right": (0.417, [(0, rest), (0.28, windup), (0.55, cut), (0.75, follow), (1, rest)]),
        "attack-kick-right": (0.533, [(0, rest), (0.3, kick_ready), (0.55, kick), (0.72, kick), (1, rest)]),
        "interact-right": (0.667, [(0, rest), (0.35, hold), (0.65, hold), (1, rest)]),
        "emote-yes": (0.667, [(0, rest), (0.3, nod), (0.5, rest), (0.72, nod), (1, rest)]),
        "emote-no": (0.667, [(0, rest), (0.22, shake_left), (0.5, shake_right), (0.76, shake_left), (1, rest)]),
    }


def animate(rig):
    """Keys every animation as its own action on an NLA track, which the glTF export writes out."""
    bpy.context.scene.render.fps = FPS
    rig.animation_data_create()
    rest = {bone.name: bone.matrix_local.to_3x3() for bone in rig.data.bones}
    for name, (seconds, keys) in animations().items():
        action = bpy.data.actions.new(name)
        rig.animation_data.action = action
        previous = {}
        for fraction, values in keys:
            frame = fraction * seconds * FPS
            for bone in rig.pose.bones:
                turn = Euler([math.radians(v) for v in values.get(bone.name, (0, 0, 0))], "XYZ").to_matrix()
                turn = turn @ Euler((0, math.radians(SPREAD.get(bone.name, 0)), 0)).to_matrix()
                rotation = (rest[bone.name].inverted() @ turn @ rest[bone.name]).to_quaternion()
                if bone.name in previous:
                    rotation.make_compatible(previous[bone.name])
                previous[bone.name] = rotation
                bone.rotation_mode = "QUATERNION"
                bone.rotation_quaternion = rotation
                bone.keyframe_insert("rotation_quaternion", frame=frame)
            hips = rig.pose.bones["root"]
            hips.location = rest["root"].inverted() @ Vector((0, 0, values["lift"]))
            hips.keyframe_insert("location", frame=frame)
        track = rig.animation_data.nla_tracks.new()
        track.name = name
        track.strips.new(name, 0, action)
        track.mute = True
        rig.animation_data.action = None


def export(rig, body):
    """Writes the model, rig and animations to the GLB the game loads."""
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    for obj in bpy.context.scene.collection.objects:
        obj.select_set(obj in (rig, body))
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.ops.export_scene.gltf(filepath=str(OUTPUT), export_format="GLB", use_selection=True, export_yup=True,
                              export_animations=True, export_animation_mode="NLA_TRACKS", export_apply=False,
                              export_force_sampling=True)
    print("exported", OUTPUT, OUTPUT.stat().st_size, "bytes")


def preview(rig, folder):
    """Renders the rest pose from several sides and one frame of key animations, for review."""
    folder = pathlib.Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("preview")
    scene.world.use_nodes = True
    background = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs["Color"].default_value = (0.16, 0.17, 0.22, 1)
    for energy, angles in ((3.0, (50, 0, -35)), (1.6, (60, 0, 140))):
        light = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        light.data.energy = energy
        light.rotation_euler = [math.radians(a) for a in angles]
        scene.collection.objects.link(light)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 2.5
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.resolution_x = scene.render.resolution_y = 600

    def shot(name, azimuth, elevation, action=None, fraction=0.0):
        """Renders one view; ``action`` poses the rig at that fraction of the animation first."""
        for track in rig.animation_data.nla_tracks:
            track.mute = track.name != action
        for bone in rig.pose.bones:
            bone.matrix_basis = Matrix.Identity(4)
        scene.frame_set(0 if action is None else round(animations()[action][0] * FPS * fraction))
        direction = Euler((math.radians(90 - elevation), 0, math.radians(azimuth))).to_matrix() @ Vector((0, 0, 1))
        camera.location = Vector((0, 0, 0.95)) + direction * 6
        camera.rotation_euler = (math.radians(90 - elevation), 0, math.radians(azimuth))
        scene.render.filepath = str(folder / f"{name}.png")
        bpy.ops.render.render(write_still=True)

    camera.data.ortho_scale = 0.45
    scene.render.filepath = str(folder / "face.png")
    camera.location = Vector((0, -6, 1.56))
    camera.rotation_euler = (math.radians(90), 0, 0)
    bpy.ops.render.render(write_still=True)
    camera.data.ortho_scale = 2.5
    shot("front", 0, 5)
    shot("side", 90, 5)
    shot("back", 180, 5)
    shot("game", 0, 55)
    shot("walk", 60, 15, "walk", 0.0)
    shot("sprint", 90, 10, "sprint", 0.25)
    shot("windup", 20, 25, "attack-melee-right", 0.28)
    shot("cut", 20, 25, "attack-melee-right", 0.55)
    shot("hold", 35, 20, "holding-right", 0.0)
    shot("die", 45, 40, "die", 1.0)
    shot("pound-fall", 70, 10, "pound-fall", 0.0)
    shot("pound-side", 90, 5, "pound-land", 0.4)
    shot("pound-front", 35, 20, "pound-land", 0.4)


def main():
    """Builds, animates and exports Kaito, and renders previews when asked."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body = load_mesh()
    brighten(body)
    paint_face(body)
    rig = build_rig(body, build_blade())
    body = next(o for o in rig.children if o.type == "MESH")
    animate(rig)
    export(rig, body)
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--preview" in arguments:
        preview(rig, arguments[arguments.index("--preview") + 1])


main()
