"""Blender 5.1: blender -b --python-exit-code 1 -P Tools/blender/props/supplies.py.

One mesh per pickup. Coordinates below are in millimetres, Z up.
UV rectangles refer to the four swatches of FieldSupplies.png.
"""
import os
import sys
from math import cos, sin, tau, pi
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proplib as prop

OUT = os.path.join(prop.ROOT, "Assets", "_Project", "Resources", "Supplies")
GAUZE = (.009, .51, .49, .99)
STAIN = (.398, .56, .48, .79)
LABEL = (.51, .508, .99, .993)
NAVY = (.522, .62, .62, .923)
LID = (.007, .007, .493, .493)
PAINT = (.012, .35, .485, .477)
BRASS = (.51, .014, .98, .49)
TARNISH = (.512, .02, .89, .126)


def uv(rect, u, v):
    x, y, right, top = rect
    return (x + (right-x)*u, y + (top-y)*v)


def mesh(verts, faces, coords, smooth=True):
    data = bpy.data.meshes.new("Surface")
    data.from_pydata(verts, [], faces)
    data.update()
    layer = data.uv_layers.new()
    for poly, values in zip(data.polygons, coords):
        poly.use_smooth = smooth
        for loop, value in zip(poly.loop_indices, values):
            layer.data[loop].uv = value
    obj = bpy.data.objects.new("Part", data)
    bpy.context.collection.objects.link(obj)
    return obj


def grid(rows, cols, point, mapping, wrap=False):
    stride = cols if wrap else cols+1
    verts = [point(i, j) for i in range(rows+1) for j in range(stride)]
    faces, coords = [], []
    for i in range(rows):
        for j in range(cols):
            a = i*stride + j
            b = i*stride + (j+1) % stride
            faces.append((a, a+stride, b+stride, b))
            coords.append([mapping(i+di, j+dj) for di, dj in ((0,0),(1,0),(1,1),(0,1))])
    return mesh(verts, faces, coords)


def turned(profile, rect, z, y=0, segments=24, label=False):
    def point(i, j):
        x, r = profile[i]
        t = tau*j/segments - pi
        return (x, y+r*sin(t), z+r*cos(t))

    def mapping(i, j):
        u = j/segments
        if label:
            # Mirror the printed wrap across the two side seams.
            u = 1 - abs((2*u+.5) % 2 - 1)
        return uv(rect, u, i/(len(profile)-1))
    return grid(len(profile)-1, segments, point, mapping, True)


def box(center, size, radius, rect, lid=False):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)
    data = obj.data
    layer = data.uv_layers.active
    for face in data.polygons:
        axis = max(range(3), key=lambda k: abs(face.normal[k]))
        for loop in face.loop_indices:
            p = data.vertices[data.loops[loop].vertex_index].co - Vector(center)
            a, b = ((1, 2), (0, 2), (0, 1))[axis]
            u, v = p[a]/size[a]+.5, p[b]/size[b]+.5
            patch = LID if lid and face.normal.z > .9 else rect
            layer.data[loop].uv = uv(patch, u, v)
    bevel = obj.modifiers.new("Rolled edge", "BEVEL")
    bevel.width = radius
    bevel.segments = 3 if radius >= 3 else 2
    bevel.harden_normals = True
    bpy.ops.object.modifier_apply(modifier=bevel.name)


def tin():
    box((0,0,50), (267,163,98), 9, PAINT)
    box((0,0,5), (270,166,10), 4, PAINT)
    box((0,0,93), (269,165,7), 3, NAVY)
    box((0,0,108), (276,171,24), 8, PAINT, lid=True)
    box((0,0,98), (278,173,6), 2.5, PAINT)
    # Recessed label panel and folded rim.
    for sign in (-1, 1):
        box((0, sign*74,120), (248,4,3), 1.4, PAINT)
        box((sign*123,0,120), (4,149,3), 1.4, PAINT)
        x = sign*83
        box((x,83,92), (39,6,40), 2, TARNISH)
        hinge = turned([(-22,.2),(-21,5),(21,5),(22,.2)], BRASS, 95, 88, 12)
        hinge.location.x = x
        for h in (24, 66):
            box((sign*133,0,h), (6,123,8), 3, PAINT)
    box((0,-84,76), (43,7,48), 3, NAVY)
    box((0,-88,87), (27,8,47), 3, BRASS)
    box((0,-94,72), (35,6,12), 2, TARNISH)
    for x in (-16,16):
        box((x,-89,59), (5,4,5), 1.8, BRASS)


def cell():
    z = 53
    turned([(-114, .1),(-114,43),(-112,49),(-107,53),(-101,53),
            (-99,50),(99,50),(101,53),(107,53),(110,50),(110,.1)], BRASS, z)
    turned([(-99,50),(-97,51),(96,51),(99,50)], NAVY, z)
    turned([(-95,51.25),(94,51.25)], LABEL, z, label=True)
    for sign in (-1,1):
        x = sign*101
        turned([(x-2,51),(x-1,53),(x+1,53),(x+2,51)], TARNISH, z)
    turned([(110,.1),(110,41),(112,39),(112,.1)], NAVY, z)
    turned([(111,.1),(111,23),(113,21),(114,17),(123,16),(125,13),(125,.1)], BRASS, z)
    turned([(-116,.1),(-116,34),(-115,37),(-113,37)], TARNISH, z)

def dressing():
    # Slightly crushed gauze spool with an open centre and individual end folds.
    n = 28
    def shell(x, r, a):
        wrinkle = 1.4*sin(5*a + x*.046) + .9*sin(9*a - x*.07) + .6*sin(13*a)
        radius = r + wrinkle*r/74
        return (x + 1.7*sin(4*a+x*.02), radius*sin(a), max(0, 68+radius*cos(a)))

    profile = [(-108,68),(-105,73),(-92,74),(-72,72),(-45,75),(-17,72),
               (8,71),(39,74),(65,72),(92,74),(104,73),(108,68)]
    grid(len(profile)-1,n,lambda i,j: shell(*profile[i],tau*j/n-pi),
         lambda i,j: uv(GAUZE, i/(len(profile)-1), j/n),True)
    for side in (-1,1):
        folds = [(108,68)]
        for r in range(65,14,-8):
            folds.extend([(110+sin(r), r),(106, r-4)])
        folds.append((104,13))
        def end(i,j):
            x,r = folds[i]
            return shell(side*x, r, side*tau*j/n)
        grid(len(folds)-1,n,end,lambda i,j: uv(GAUZE,.45+.41*cos(tau*j/n)*folds[i][1]/68,
             .5+.41*sin(tau*j/n)*folds[i][1]/68),True)
    turned([(105,13),(-105,13)], STAIN,68,segments=16)

    # Crooked, stained binding wound round the gauze.
    def wrap(i,j):
        a = tau*j/n
        return shell(-23+9*i+10*sin(a+.7), (72,76,77,76,77,76,72)[i], a)
    grid(6,n,wrap,lambda i,j: uv(STAIN,.15+i*.14,abs((j/n*4+1)%2-1)),True)

    # Two cross-wound strands over the compression band.
    for side in (-1, 1):
        def cord(i,j):
            a = tau*i/n
            b = tau*j/6
            x = 4+10*sin(a+.7)+side*(11+8*sin(a-.9))
            return shell(x+2.6*cos(b),78+2.6*sin(b),a)
        grid(n,6,cord,lambda i,j: uv(TARNISH,i/n,j/6))

    # Loose torn end fans out from under the roll.
    def tail(i,j):
        t = i/6
        x = (j/26-.5)*(173-34*t)+19*t
        y = 31 + 100*t + t*t*(4*sin(2*j)+3*cos(j*5)+6*sin(j*.7))
        z = 2+15*(1-t)**5 + (2+2*t)*(.5+.5*cos(j*1.6+t*4))
        return x, -y, z
    flap = grid(6,26,tail,lambda i,j: uv(GAUZE,.17+.031*j,.35+.1*i))
    prop.select_only([flap])
    bpy.context.view_layer.objects.active = flap
    solid = flap.modifiers.new("Hem","SOLIDIFY")
    solid.thickness = 1.4
    bpy.ops.object.modifier_apply(modifier=solid.name)


def build(name, fn):
    prop.reset()
    fn()
    parts = list(bpy.context.scene.objects)
    prop.select_only(parts)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.name = obj.data.name = name
    for v in obj.data.vertices:
        v.co *= .001
    obj.data.update()
    prop.PROPS = OUT
    prop.export(obj, "", name)


for model, builder in (("Ammo", tin), ("Bandage", dressing), ("Battery", cell)):
    build(model, builder)

