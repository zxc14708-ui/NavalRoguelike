"""Measure visual attachment surfaces in Blender world metres."""
import math
from mathutils import Vector
from mathutils.bvhtree import BVHTree

def ancestors(o):
    while o:
        yield o
        o=o.parent

def surface(meshes):
    verts,faces,tags=[],[],[]
    for o in meshes:
        offset=len(verts)
        verts.extend(o.matrix_world@v.co for v in o.data.vertices)
        for f in o.data.polygons:
            faces.append([offset+i for i in f.vertices])
            m=o.material_slots[f.material_index].material if o.material_slots else None
            tags.append((o.name.lower(),m.name.lower() if m else ''))
    return BVHTree.FromPolygons(verts,faces),tags

def pole_base(objects,mast,radar,stern):
    if mast:
        pts=[mast.matrix_world@v.co for v in mast.data.vertices]
        top=max(p.z for p in pts)
        rim=[p for p in pts if p.z>top-.001]
        return sum(rim,Vector())/len(rim)
    if radar:
        # Follow the bearing centre down onto its fixed supporting mesh.
        fixed=[o for o in objects if o.type=='MESH' and not any('pivot' in p.name.lower() for p in ancestors(o))]
        tree,_=surface(fixed)
        org=radar.matrix_world.translation.copy();org.z+=.02
        hit=tree.ray_cast(org,(0,0,-1))[0]
        if hit is not None:return hit
        raise ValueError('Missing fixed mast support '+radar.name)
    return stern

def swept(meshes):
    for o in meshes:
        piv=next((p for p in ancestors(o) if 'radarpivot' in p.name.lower() and p.type=='EMPTY'),None)
        if not piv and not any(k in o.name.lower() for k in ('rotatingscanner','scannerface','aesa')):continue
        pts=[o.matrix_world@v.co for v in o.data.vertices]
        center=piv.matrix_world.translation if piv else sum(pts,Vector())/len(pts)
        yield center,max(math.hypot(p.x-center.x,p.y-center.y) for p in pts),max(p.z for p in pts)

def clearance(meshes,base,width):
    xmin,xmax=base.x-.9,base.x+.9
    ymin,ymax=base.y-width-.1,base.y+.5
    top=base.z
    for o in meshes:
        pts=[o.matrix_world@v.co for v in o.data.vertices]
        for f in o.data.polygons:
            poly=[pts[i] for i in f.vertices]
            if max(v.z for v in poly)<=top:continue
            for axis,bound,sign in [(0,xmin,1),(0,xmax,-1),(1,ymin,1),(1,ymax,-1)]:
                clipped=[]
                for a,b in zip(poly,poly[1:]+poly[:1]):
                    da=(a[axis]-bound)*sign;db=(b[axis]-bound)*sign
                    if da>=0:clipped.append(a)
                    if (da<0)!=(db<0):clipped.append(a.lerp(b,da/(da-db)))
                poly=clipped
                if not poly:break
            if poly:top=max(top,max(p.z for p in poly))
    for center,r,z in swept(meshes):
        dx=max(xmin-center.x,0,center.x-xmax);dy=max(ymin-center.y,0,center.y-ymax)
        if dx*dx+dy*dy<=r*r:top=max(z,top)
    return math.ceil((top+.12)*10000)/10000

def wall(meshes,deck,length,mid):
    tree,tags=surface(meshes)
    def ray(y,z):
        hit,n,idx,_=tree.ray_cast((100,y,z),(-1,0,0))
        if hit is None or n.x<.75:return None
        name,material=tags[idx]
        if any(k in name for k in ('weapon','launcher','gun','turret','radar','scanner','hull_mesh','continuoushull','hardchineshell')):return None
        if not (any(k in material for k in ('superstructure','naval blue grey','enemy hull grey')) or any(k in name for k in ('bridge','deckhouse','hangar','mastfoundation'))):return None
        if any(k in material for k in ('glass','sensor','weapon')):return None
        return hit,n
    best=None
    step=.06
    top=max((o.matrix_world@v.co).z for o in meshes for v in o.data.vertices)
    for j in range(-20,21):
        y=mid+length*j/50
        run=[]
        for k in range(math.ceil((top-deck)/step)+2):
            z=deck+.09+k*step
            h=ray(y,z)
            if run and (not h or abs((h[0]-run[0][0]).dot(run[0][1]))>.055 or h[1].dot(run[0][1])<.97):
                center,n=run[len(run)//2]
                half=.0
                while half<1.2:
                    test=half+step
                    if not all((v:=ray(y+dy,p.z)) and abs((v[0]-center).dot(n))<.06 and v[1].dot(n)>.95 for dy in [-test,test] for p,_ in run[::max(1,len(run)//4)]):break
                    half=test
                size=min(1.6,len(run)*step*.78,2*half*.85)
                if size>=.4 and (best is None or size>best[0]):best=(size,center+n*.02,n)
                run=[]
            if h:run.append(h)
    if not best:return None
    size,p,n=best
    return dict(pos=[round(p[i],4) for i in (0,2,1)],normal=[round(n[i],4) for i in (0,2,1)],size=round(size,4))

