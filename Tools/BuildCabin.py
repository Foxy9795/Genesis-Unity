"""Generate the river valley's timber cabin in Blender, then export an FBX for Unity."""
import math
import random
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

project = Path(__file__).resolve().parents[1]
output = project / "Assets" / "Resources" / "Genesis"
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
random.seed(49)

parts = {}
materials = {
    "Lime": (.73, .66, .52),
    "Oak": (.20, .13, .08),
    "Slate": (.24, .27, .30),
    "Stone": (.41, .37, .29),
    "Glass": (.08, .14, .15),
    "Iron": (.14, .16, .16),
}

def face(name, vertices, uv):
    positions, polygons, coords = parts.setdefault(name, ([], [], []))
    offset = len(positions)
    positions.extend(tuple(v) for v in vertices)
    polygons.append(tuple(range(offset, offset + len(vertices))))
    coords.append(uv)

corner_signs = (
    (-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),
    (-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1),
)
facets = ((0,3,2,1),(4,5,6,7),(0,1,5,4),(2,3,7,6),(3,0,4,7),(1,2,6,5))

def box(name, center, extent, rotation=None):
    origin = Vector(center)
    matrix = rotation if rotation is not None else Matrix.Identity(3)
    points = [origin + matrix @ Vector([d * e * .5 for d, e in zip(sign, extent)]) for sign in corner_signs]
    for quad in facets:
        p = [points[i] for i in quad]
        u = max(.06, (p[1]-p[0]).length) / 2.2
        v = max(.06, (p[3]-p[0]).length) / 2.2
        off = random.random()*.84
        face(name, p, ((off,0),(off+u,0),(off+u,v),(off,v)))

def beam(a, b, width, depth=None, material="Oak"):
    delta = Vector(b) - Vector(a)
    center = (Vector(a)+Vector(b))/2
    box(material, center, (width, depth or width, delta.length),
        delta.normalized().to_track_quat("Z","Y").to_matrix())

box("Stone",(0,0,.27),(4.82,5.33,.62))
for side in (-1,1):
    y=side*2.57
    for x,w in ((-1.52,1.06),(1.52,1.06)):
        box("Lime",(x,y,1.55),(w,.23,2.12))
    box("Lime",(0,y,2.47),(4.49,.23,.39))
    box("Lime",(0,y,1.79),(.72,.23,1.45))
    box("Oak",(0,y+side*.13,1.14),(.94,.106,1.82))
    box("Stone",(0,y+side*.23,.38),(1.22,.60,.20))
    for x in (-1.47,1.47):
        box("Oak",(x,y+side*.135,1.64),(.86,.14,.91))
        box("Glass",(x,y+side*.222,1.64),(.68,.031,.70))
        for edge in (-1,0,1):
            box("Oak",(x+edge*.341,y+side*.244,1.64),(.053,.038,.73))
            box("Oak",(x,y+side*.244,1.64+edge*.334),(.70,.039,.057))
        box("Stone",(x,y+side*.21,1.225),(1.02,.28,.10))
    for x in (-2.2,-.52,.52,2.2):
        beam((x,y+side*.144,.51),(x+.026,y+side*.144,2.67),.16,.14)
    beam((-2.26,y+side*.15,2.61),(2.26,y+side*.15,2.61),.16)
    beam((-2.26,y+side*.15,.51),(2.26,y+side*.15,.51),.16)
    beam((-2.2,y+side*.17,.56),(-.55,y+side*.17,2.58),.126,.081)
    beam((2.2,y+side*.17,.56),(.55,y+side*.17,2.58),.126,.081)
    tip=(0,y,4.30)
    face("Lime",[(-2.19,y,2.65),(2.19,y,2.65),tip] if side<0 else [(2.19,y,2.65),(-2.19,y,2.65),tip],
         ((0,0),(2,0),(1,.7)))
    beam((-2.27,y+side*.12,2.67),(0,y+side*.12,4.33),.16)
    beam((2.27,y+side*.12,2.67),(0,y+side*.12,4.33),.16)
    beam((0,y+side*.13,2.61),(0,y+side*.13,4.27),.15)

for side in (-1,1):
    x=side*2.18
    box("Lime",(x,0,1.55),(.24,5.09,2.13))
    for y in (-2.50,-.83,.87,2.50):
        beam((x+side*.14,y,.53),(x+side*.14,y,2.66),.155)
    for n in range(3):
        y=-2.48+n*1.67
        beam((x+side*.13,y,.58),(x+side*.13,y+1.6,2.60),.119)
    beam((x+side*.13,-2.62,2.62),(x+side*.13,2.62,2.62),.16)
    beam((x+side*.13,-2.62,.54),(x+side*.13,2.62,.54),.16)

slope=math.atan2(1.77,2.54)
for side in (-1,1):
    rotation=Matrix.Rotation(side*slope,3,"Y")
    box("Oak",(side*1.265,0,3.40),(2.99,5.87,.106),rotation)
    for row in range(11):
        for n in range(15):
            x=2.48-row*.228+random.uniform(-.034,.034)
            y=-2.876+n*.393+(row%2)*.143
            if y>2.85: continue
            z=4.42-x*(1.76/2.54)+random.uniform(-.019,.019)
            box("Slate",(side*x,y,z),(.34,.420,.063),rotation)
    for y in (-2.78,2.78):
        beam((side*2.60,y,2.60),(0,y,4.48),.16,.118)
for n in range(16):
    box("Slate",(0,-2.82+n*.37,4.47),(.31,.405,.128))
box("Stone",(1.09,.88,3.85),(.64,.68,2.31))
box("Stone",(1.09,.88,4.93),(.81,.84,.19))
box("Iron",(1.09,.88,5.04),(.43,.44,.025))

for name, (vertices, faces, uvs) in parts.items():
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for polygon, coordinates in zip(mesh.polygons, uvs):
        for index, coordinate in zip(polygon.loop_indices, coordinates):
            uv_layer.data[index].uv = coordinate
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    material=bpy.data.materials.new(name)
    material.diffuse_color=(*materials[name],1)
    mesh.materials.append(material)
    obj.select_set(True)

bpy.ops.export_scene.fbx(filepath=str(output/"River Cabin.fbx"), use_selection=True,
                         add_leaf_bones=False, axis_forward="-Z", axis_up="Y")
