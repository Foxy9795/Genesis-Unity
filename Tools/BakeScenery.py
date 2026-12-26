"""Optimize the downloaded moss-rock scan and meadow clump for Unity."""
from pathlib import Path

import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[1]
source = root / "Builds" / "Materials"
destination = root / "Assets" / "Resources" / "Genesis"

def bake(name, filename, height, limit):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.gltf(filepath=str(source / name / f"{name}.gltf"))
    candidates = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    model = max(candidates, key=lambda obj: len(obj.data.polygons))
    transform=model.matrix_world.copy()
    model.data=model.data.copy()
    model.data.transform(transform)
    model.parent=None
    model.matrix_world.identity()
    model.data.update()
    bounds=[v.co for v in model.data.vertices]
    x0,x1=min(p.x for p in bounds),max(p.x for p in bounds)
    y0,y1=min(p.y for p in bounds),max(p.y for p in bounds)
    z0,z1=min(p.z for p in bounds),max(p.z for p in bounds)
    offset=Vector(((x0+x1)*.5,(y0+y1)*.5,z0))
    scale=height/max(.01,z1-z0)
    for vertex in model.data.vertices:
        vertex.co=(vertex.co-offset)*scale
    bpy.ops.object.select_all(action="DESELECT")
    model.select_set(True)
    bpy.context.view_layer.objects.active=model
    if len(model.data.polygons)>limit:
        simplifier=model.modifiers.new("Game triangle budget","DECIMATE")
        simplifier.ratio=limit/len(model.data.polygons)
        bpy.ops.object.modifier_apply(modifier=simplifier.name)
    model.name=filename
    bpy.ops.export_scene.fbx(filepath=str(destination/f"{filename}.fbx"),use_selection=True,
                             add_leaf_bones=False,axis_forward="-Z",axis_up="Y")

bake("rock_moss_set_01","Moss Boulder",.61,850)
bake("grass_medium_01","Meadow Clump",.41,420)
