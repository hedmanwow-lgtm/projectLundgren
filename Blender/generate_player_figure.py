"""
Generates a stylised low-poly esports player figure for the menu stage.

Run from the repository root:
    blender --background --python Blender/generate_player_figure.py

Writes Assets/Resources/Models/PlayerFigure.fbx (loaded by MenuBackdrop at runtime).
The figure is one mesh with one material, so Unity can tint it in team colours.
"""
import math
import os
import bpy
import bmesh

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "Models", "PlayerFigure.fbx")


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.materials):
        for item in list(block):
            block.remove(item)


def add_box(name, size, location, rotation=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def add_capsule(name, radius, depth, location, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=radius, depth=depth, location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.name = name
    return obj


def add_sphere(name, radius, location, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=radius, location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return obj


def build():
    parts = []
    # Blender is Z-up; the FBX exporter converts to Unity's Y-up.
    # Legs
    for side in (-1, 1):
        parts.append(add_capsule(f"thigh_{side}", 0.1, 0.48, (0.12 * side, 0, 0.66)))
        parts.append(add_capsule(f"shin_{side}", 0.09, 0.46, (0.12 * side, 0.02, 0.23)))
        parts.append(add_box(f"boot_{side}", (0.13, 0.26, 0.09), (0.12 * side, -0.05, 0.045), bevel=0.02))
    # Hips and torso with a tactical vest
    parts.append(add_box("hips", (0.38, 0.22, 0.16), (0, 0, 0.92), bevel=0.03))
    parts.append(add_box("torso", (0.44, 0.26, 0.5), (0, 0, 1.24), bevel=0.05))
    parts.append(add_box("vest", (0.48, 0.3, 0.34), (0, -0.01, 1.28), bevel=0.04))
    for i, x in enumerate((-0.14, 0.0, 0.14)):
        parts.append(add_box(f"pouch_{i}", (0.1, 0.06, 0.1), (x, -0.17, 1.18), bevel=0.01))
    # Arms holding a rifle in a low-ready pose
    for side in (-1, 1):
        parts.append(add_capsule(f"upper_arm_{side}", 0.075, 0.34, (0.29 * side, -0.04, 1.3), rotation=(math.radians(-20), math.radians(12 * side), 0)))
        parts.append(add_capsule(f"forearm_{side}", 0.065, 0.32, (0.2 * side, -0.2, 1.1), rotation=(math.radians(-70), 0, math.radians(-25 * side))))
    # Rifle held diagonally across the body
    parts.append(add_box("rifle_body", (0.78, 0.07, 0.11), (0.02, -0.26, 1.12), rotation=(0, math.radians(-28), 0), bevel=0.01))
    parts.append(add_box("rifle_stock", (0.18, 0.06, 0.15), (0.36, -0.26, 1.28), rotation=(0, math.radians(-28), 0), bevel=0.01))
    parts.append(add_box("rifle_mag", (0.06, 0.05, 0.17), (-0.04, -0.26, 1.02), rotation=(0, math.radians(-10), 0)))
    # Neck, head, cap and headset
    parts.append(add_capsule("neck", 0.06, 0.1, (0, 0, 1.53)))
    parts.append(add_sphere("head", 0.14, (0, 0, 1.68), scale=(0.95, 1.0, 1.1)))
    parts.append(add_sphere("cap", 0.15, (0, 0.01, 1.74), scale=(1.0, 1.05, 0.55)))
    parts.append(add_box("cap_brim", (0.2, 0.14, 0.02), (0, -0.15, 1.73), rotation=(math.radians(-8), 0, 0)))
    for side in (-1, 1):
        parts.append(add_capsule(f"earcup_{side}", 0.06, 0.05, (0.15 * side, 0, 1.68), rotation=(0, math.radians(90), 0)))

    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    fig = bpy.context.active_object
    fig.name = "PlayerFigure"
    bpy.ops.object.shade_flat()

    mat = bpy.data.materials.new("TeamColor")
    mat.diffuse_color = (0.85, 0.55, 0.15, 1.0)
    fig.data.materials.clear()
    fig.data.materials.append(mat)

    # Pivot at the feet
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return fig


def export(obj):
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.abspath(OUT),
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        object_types={"MESH"},
        mesh_smooth_type="FACE",
    )
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print(f"Exported {os.path.abspath(OUT)} ({tris} triangles)")


if __name__ == "__main__":
    clear_scene()
    export(build())
