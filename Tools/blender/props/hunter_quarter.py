"""Blender 5.1 -b -t 4 -P Tools/blender/props/hunter_quarter.py -- [names]
Run with -- preview for Cycles contact proofs, then without for the FBX files.
X along the wall, -Y towards the viewer. Feet or deck underside at zero.
"""
import os
import sys
import random
from math import sin, cos, pi
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import proplib as p

folder = "HunterQuarter"
root = os.path.join(p.PROPS, folder, "textures")
sets = ["rough_wood", "hessian_230", "rusty_metal_02", "rough_linen", "banner", "bone"]
original = p.tex_path


def texture(name, kind):
    if name == "bone":
        return original(name, kind)
    if name == "banner":
        if kind == "diff":
            return os.path.join(root, "antlers.png")
        name = "rough_linen"
    return os.path.join(root, f"{name}_{kind}_1k.jpg")


p.tex_path = texture


def paint():
    # Weathered ochre antlers on soot-stained linen, baked once in Blender.
    image = bpy.data.images.load(texture("rough_linen", "diff"))
    image.scale(1024,1024)
    rgba = np.array(image.pixels[:]).reshape(1024, 1024, 4)
    grey = rgba[:, :, 0]
    v, u = np.mgrid[:1024, :1024] / 1024
    u = np.where(u<.5,(u-.121)/.377,(u-.501)/.498)
    x = abs(u - .5 + .01*np.sin(32*v) + .022*(grey-.5))
    y = v + .014*(grey-.5)
    ink = np.zeros_like(x)
    for a,b,c,d,w in [(0,.25,0,.68,.03),(0,.44,.24,.63,.033),(.24,.63,.32,.88,.024),
                      (.19,.59,.13,.8,.019),(.27,.71,.39,.78,.014),(0,.27,.12,.43,.018),
                      (0,.66,.08,.75,.019)]:
        t = np.clip(((x-a)*(c-a)+(y-b)*(d-b))/((c-a)**2+(d-b)**2),0,1)
        ink = np.maximum(ink, (np.hypot(x-a-t*(c-a), y-b-t*(d-b)) < w*(1.3-t))*.94)
    ink *= np.clip((grey-np.percentile(grey,4))*18,0,1)
    dye = np.array([.18,.044,.023]) + ink[:,:,None]*[1.2,1.08,.72]
    rgba[:,:,:3] *= dye*(.33+.67*np.minimum(1,v[:,:,None]*3))
    image.pixels[:] = rgba.ravel()
    image.filepath_raw = texture("banner","diff")
    image.file_format = "PNG"
    image.save()


def bar(a,b,r=.065,w=None,m=0):
    w = w or r
    shape = p.prof_bar(r,w,.23) if lod == 0 else [(r,w),(-r,w),(-r,-w),(r,-w)]
    mesh.sweep([a,b],shape,mat=m,twist=j(-.045,.045))


def rod(path,r,m=1,scale=1.,loop=False,n=9):
    mesh.sweep(path,p.prof_round(max(4,n//(lod+1)),r,jit=.045),mat=m,scale=scale,closed=loop)


def ring(x,y,z,r,t=.018,m=1,tilt=.014):
    n = [11,7,5][lod]
    rod([(x+r*cos(a),y+r*sin(a),z+tilt*cos(a)) for a in (2*pi*i/n for i in range(n))],t,m,loop=True,n=5)


def tie(x,y,z,r=.095):
    if lod < 2:
        for i in range(3 if not lod else 1):
            ring(x,y,z+i*.031,r,.019 if not lod else .036)
        if not lod:
            rod([(x,y-r,z+.07),(x+.025,y-r-.024,z),(x-.03,y-r-.04,z-.12)],.014)


def rail(a,b):
    for h in (.48,.99):
        if lod==2 and h<.8:
            continue
        n = [12,6,3][lod]
        rod([p.V(a).lerp(p.V(b),i/n)+p.V(0,0,h-.19*sin(pi*i/n)) for i in range(n+1)],.026)


def deck(z,end=False,corner=False):
    for y in (-.58,.58):
        bar((-1.94,y,z-.13),(1.94,y,z-.13),.09)
    for i in range(16):
        x = -1.875+i*.25
        if end and i>13 and i%2==0:
            continue
        e = j(-.84,-.74) if not end or i<12 else j(-.48,.24)
        bar((x,e,z+j(-.015,.015)),(x+j(-.02,.02),j(.77,.85),z),.048,.118)
    for y in (-.7,.7):
        xs = [-1.84,.12,1.83] if not corner or y<0 else [-1.84,-.72,.72,1.84]
        for x in xs:
            bar((x,y,z-.38),(x+j(-.09,.09),y,z+j(1.05,1.32)),.055)
            tie(x,y,z+.95,.076)
        for a,b in zip(xs,xs[1:]):
            if (corner and y>0 and a==-.72) or (z>2 and y<0 and a<0) or (end and a>0):
                continue
            rail((a,y,z),(b,y,z))
    if corner:
        for i in range(5):
            y=.94+i*.24
            bar((-.82,y,z),(.83,y,z),.046,.113)
        for x in (-.72,.72):
            bar((x,.68,z-.13),(x,2,z-.13))
            bar((x,1.92,z-.28),(x,1.92,z+1.15),.055)
            rail((x,.7,z),(x,1.92,z))
    if end:
        rail((.12,.7,z),(1.83,.7,z))
        rod([(.12,-.7,z+.98),(.6,-.75,z+.12),(.83,-.8,z-.58)],.023)
        rod([(1.83,-.7,z+.98),(1.99,-.75,z+.17),(2.03,-.83,z-.71),(1.92,-.82,z-1.17)],.024)


def scaffold(height):
    deck(height)
    for y in (-.58,.58):
        for x in (-1.68,1.68):
            bar((x+j(-.08,.08),y,-.08),(x,y,height),.091)
        for k in range(height//2):
            z=k*2
            s=(-1)**k
            bar((-1.78,y-.09,z+.12),(1.78,y-.09,z+.08),.068)
            bar((-1.68*s,y+.092,z+.04),(1.68*s,y+.092,z+2),.062)
            for x in (-1.68,1.68):
                tie(x,y,z+.1,.146)
    for x in (-1.68,1.68):
        for k in range(height//2):
            z=k*2
            bar((x,-.69,z),(x,.68,z+2),.052)
    for x in (-1.24,-.68):
        bar((x,-1.005,0),(x,-.83,height+.62),.041)
    for i in range(1,3*height):
        z=i/3
        y=-1.04+.2*z/height
        bar((-1.33,y,z),(-.59,y,z+j(-.018,.018)),.032,.043)
        if not lod and i%3==1:
            for x in (-1.24,-.68):
                tie(x,y+.033,z,.068)

def flag(pole):
    top=3.55 if pole else 0
    if pole:
        rod([(-.73,0,-.06),(-.69,.02,top+.36)],.059,0)
        tie(-.69,0,top,.09)
        bar((-.72,0,top-.62),(-.12,0,top),.026)
    bar((-.86,0,top),(.83,0,top+.035),.044)
    for x in (-.58,0,.58):
        rod([(x,.06,top-.17),(x,.06,top+.075),(x,-.06,top+.075),(x,-.06,top-.18)],.022)
    cols,rows=[(38,25),(20,13),(10,7)][lod]
    grid=[]
    back={}
    for i in range(cols+1):
        u=i/cols
        length=2.26-.44*abs(2*u-1)-j(0,.27)
        grid.append([])
        for k in range(rows+1):
            v=k/rows
            x=(u-.5)*1.32+.09*v*sin(v*5)
            y=-.076-.061*sin(24*u+v*3)-.14*v+.045*cos(9*u-7*v)
            z=top-.09-2*v+(2-length)*v**9-.085*sin(pi*u)
            grid[i].append(mesh.bm.verts.new((x,y,z)))
            back[i,k]=mesh.bm.verts.new((x,y+.006,z))
            if i and k:
                ids=[(i-1,k),(i,k),(i,k-1),(i-1,k-1)]
                mesh.face([grid[a][b] for a,b in ids],[(.121+.377*a/cols,.999-.998*b/rows) for a,b in ids],4)
                mesh.face([back[idx] for idx in ids[::-1]],[(.501+.498*a/cols,.999-.998*b/rows) for a,b in ids[::-1]],4)


def stakes():
    for y in (-.22,.23):
        bar((-1.63,y,.28),(1.63,y,.26),.094)
    for i in range(12):
        x=i*.268-1.47
        h=j(1.02,1.67)
        tip=(x+j(-.11,.1),-.48,h)
        rod([(x,.23,-.05),(x,-.34,h-.26),tip],.108,0,lambda k,n:[1.,.88,.04][k])
        tie(x,0,.4,.127)
    bar((-1.64,-.22,.56),(1.66,-.22,.43),.071)
    for x in (-1.24,1.24):
        bar((x,.51,0),(x,-.29,.87),.071)


def watch():
    for x in (-.83,.83):
        for y in (-.72,.72):
            bar((x,y,0),(x,y,1.54),.086)
        bar((x,-.74,.06),(x,.74,1.36))
        bar((x,-.88,1.25),(x,.88,1.25),.082)
    for y in (-.72,.72):
        bar((-.91,y,.14),(.91,y,1.26))
        for x in (-.83,.83):
            tie(x,y,1.27,.116)
    for i in range(8):
        y=i*.224-.79
        bar((-.98,y,1.38),(j(.97,1.04),y,1.38),.047,.106)
    for i in range(14):
        a=2*pi*i/14
        rod([(r*cos(a),r*sin(a),h) for r,h in [(.27,1.42),(.21,1.61),(.39,2.1)]],.026,2)
    for z,r in [(1.59,.22),(1.69,.25),(2.04,.38)]:
        ring(0,0,z,r,.038,2,0)
    for i in range(6):
        a=i*1.14
        rod([(-.29*cos(a),-.29*sin(a),1.78+i*.034),(.31*cos(a),.31*sin(a),1.84+i*.035)],.059,0)


def skulls(ob):
    # Carve the sockets and split nasal bones while the skulls are still implicit surfaces.
    parts=[]
    for x,z in [(-.55,1.48),(.35,1.26)]:
        parts += [
            p.ellipsoid((x,-.15,z+.035),.147,1.08,.94,.87),
            p.capsule((x,-.17,z+.04),(x,-.29,z-.15),.091),
            p.capsule((x,-.29,z-.15),(x,-.37,z-.29),.058),
            p.ellipsoid((x,-.369,z-.301),.047,.62,1.35,1.47,neg=True)
        ]
        for s in (-1,1):
            parts += [
                p.capsule((x+s*.083,-.18,z+.07),(x+s*.167,-.195,z+.042),.044),
                p.capsule((x+s*.153,-.18,z+.04),(x+s*.126,-.195,z-.081),.033),
                p.capsule((x+s*.126,-.195,z-.078),(x+s*.073,-.269,z-.138),.033),
                p.capsule((x+s*.061,-.27,z-.145),(x+s*.041,-.38,z-.324),.031),
                p.ball((x+s*.135,-.243,z-.018),.071,neg=True,stiff=4.5),
                p.ball((x+s*.135,-.149,z-.031),.055,neg=True),
                p.ball((x+s*.063,-.343,z-.181),.037,neg=True)
            ]
    skull=p.metaball_mesh("Crania",parts,res=.009)
    p.decimate(skull,[4600,1500,570][lod])
    p.smart_uv(skull,angle=52,margin=.003)
    # Smart Project occasionally folds a triangle at the rim of a socket.
    # Isolate those faces in a small reserved strip, leaving the rest intact.
    import bmesh
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="DESELECT")
    bpy.ops.uv.select_overlap(extend=False)
    bm=bmesh.from_edit_mesh(skull.data)
    layer=bm.loops.layers.uv.active
    folded=[f for f in bm.faces if all(l.uv_select_vert for l in f.loops)]
    for f in bm.faces:
        for loop in f.loops:
            loop[layer].uv.y*=.95
    for i,face in enumerate(folded):
        for k,loop in enumerate(face.loops):
            a=2*pi*k/len(face.loops)
            loop[layer].uv=((i+.5+.42*cos(a))/max(24,len(folded)),.975+.019*sin(a))
    bpy.ops.object.mode_set(mode="OBJECT")
    p.smooth(skull,60)
    skull.data.materials.append(p.material("bone"))
    for uv in skull.data.uv_layers.active.data:
        uv.uv.x=.554+.445*uv.uv.x
    p.select_only([ob,skull])
    bpy.context.view_layer.objects.active=ob
    bpy.ops.object.join()


def trophies():
    for x in (-.94,.94):
        for y in (-.39,.39):
            bar((x,y,0),(x,0,2.19),.056)
        tie(x,0,1.94,.12)
    bar((-1.23,0,1.99),(1.2,0,2.05),.074)
    bar((-1,.21,.65),(1,.21,.58),.046)
    for x,z in [(-.55,1.48),(.35,1.26)]:
        rod([(x,0,2.08),(x,-.13,z)],.017)
        for s in (-1,1):
            rod([(x+s*r,-.12+v,z+h) for r,v,h in [(.1,0,.06),(.28,0,.16),(.38,.05,.38),(.31,.1,.56)]],
                .063,5,lambda k,n:[1.,.8,.47,.03][k])
            rod([(x+s*.28,-.12,z+.16),(x+s*.22,-.23,z+.37)],.036,5,lambda k,n:1-.95*k)
            if not lod:
                for i in range(5):
                    rod([(x+.059*s,-.268-.014*i,z-.145-.021*i),(x+.063*s,-.244-.014*i,z-.179-.021*i)],.012,5)
    for x in (-.13,.77):
        rod([(x,0,2.06),(x,-.16,1.28)],.018)
        for k in range(2 if not lod else 1):
            rod([(x+.18*cos(a),-.16-.044*k,1.07+.24*sin(a)) for a in (i*pi/9 for i in range(18))],.012,2,loop=True)
    for i in range(5):
        x=-.82+i*.17
        rod([(x,.2,.68),(x,.08,.51)],.015)
        rod([(x,.08,.53-k*.09) for k in range(5)],.026,5,lambda k,n:1.75 if k in (0,4) else 1.)


def stores():
    for x,z in [(-.48,0),(-.37,.78)]:
        for i in range(5):
            bar((x-.46,0,z+.08+i*.153),(x+.46,0,z+.08+i*.153),.073,.4)
        for y in (-.42,.42):
            for dx in (-.39,.39):
                bar((x+dx,y,z),(x+dx,y,z+.78),.056)
                ring(x+dx,y,z+.68,.071,.019,2)
            bar((x-.39,y,z+.03),(x+.39,y,z+.74),.054,.031)
    for x,y in [(.54,0),(1.14,.43)]:
        rod([(x,y,i*.24) for i in range(5)],.36,0,lambda i,n:1-.047*(i-2)**2,n=20)
        for i in (0,1,3,4):
            ring(x,y,.04+.22*i,.36*(1-.04*(i-2)**2),.026,2,0)
    for x,y,z in [(-.93,-.62,0),(-.48,-.77,0),(-.49,0,1.54)]:
        rod([(x+.056*sin(i),y,i*.116+z) for i in range(7)],.264,3,
            lambda i,n:[.68,.96,1.,.88,.63,.18,.4][i],n=17)
        tie(x-.05,y,z+.57,.061)


models = dict(Standard=lambda:flag(True), Drape=lambda:flag(False), Stakes=stakes,
              Watch=watch, Trophies=trophies, Stores=stores, Scaffold=lambda:scaffold(8), LowScaffold=lambda:scaffold(4),
              Walk=lambda:deck(.22), Bend=lambda:deck(.22,corner=True),
              Break=lambda:deck(.22,end=True))
args=p.args()
proof="preview" in args
if proof or not os.path.exists(texture("banner","diff")):
    paint()
for name,build in models.items():
    if set(args)-{"preview"} and name not in args:
        continue
    p.reset()
    objects=[]
    for lod in range(1 if proof else 3):
        random.seed(1977)
        j=random.Random(921).uniform
        mesh=p.MB()
        build()
        width = .118 if name in ("Standard","Drape") else (.55 if name=="Trophies" else 1.)
        density = mesh.pack(region=(0,0,width,1),margin=.002,rotate=False)
        assert density>0
        ob=mesh.obj(name+"_LOD"+str(lod),sets)
        if name=="Trophies":
            skulls(ob)
        p.select_only([ob])
        bpy.ops.object.material_slot_remove_unused()
        objects.append(ob)
        print(name,lod,p.triangles(ob),p.dims(ob))
    if proof:
        p.preview(objects,name,view=(.52,-1,.37),samples=4)
    else:
        # Export outside Assets so the importer only sees a complete file.
        staging=os.path.join(p.ROOT,"Temp","HunterQuarterExport")
        p.export(objects,staging,name)
        os.replace(os.path.join(staging,name+".fbx"),os.path.join(p.PROPS,folder,name+".fbx"))

