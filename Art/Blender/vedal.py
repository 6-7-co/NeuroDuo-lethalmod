"""Original 29 cm turtle plush. Generate the same mesh for Unity and the inventory preview."""
import bpy, math, struct, random
import numpy as np
from math import sin,cos,pi,tau,sqrt
from mathutils import Vector
from pathlib import Path
out=Path(__file__).resolve().parents[2]/'.local'/'plush'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=np.random.default_rng(987)
palette=['7bc89b','377e69','ffe6ab','16564e','288d76','40ad87','18292c','fff9e6','f58d83','d19b54','1a4843','56ab83','d7b884','ffd569','4c9164','e7c788']
N=512
pixels=np.ones((N,N,4),dtype=np.float32)
y,x=np.indices((128,128))
for k,hexcode in enumerate(palette):
    base=np.array([int(hexcode[i:i+2],16) for i in (0,2,4)])/255
    noise=rng.normal(0,.044,(128,128))+.033*np.sin(x*2+y*1.6)+.02*np.cos(x*1.8-y*2)
    if k in (6,7):noise*=.12
    pixels[k//4*128:k//4*128+128,k%4*128:k%4*128+128,:3]=np.clip(base*(1+noise[:,:,None]),0,1)
im=bpy.data.images.new('Terry',N,N,alpha=False)
im.pixels.foreach_set(pixels.ravel())
im.filepath_raw=str(out/'Terry.png');im.file_format='PNG';im.save();im.pack()
verts=[];uv=[];faces=[]
def patch(n,m,fn,c,flip=False):
    for j in range(m+1):
        for i in range(n+1):
            u,v=i/n,j/m
            verts.append(tuple(fn(u,v)))
            uv.append(((c%4*128+4+120*u)/N,(c//4*128+4+120*v)/N))
            if i*j:
                a=len(verts)-1
                f=(a-n-2,a-n-1,a,a-1)
                faces.append(f[::-1] if flip else f)
def ball(center,r,c,yaw=0,n=16,m=10):
    def p(u,v):
        b=pi*(v-.5)*.9998
        x,y=r[0]*sin(tau*u)*cos(b),-r[1]*cos(tau*u)*cos(b)
        return center[0]+x*cos(yaw)-y*sin(yaw),center[1]+x*sin(yaw)+y*cos(yaw),center[2]+r[2]*sin(b)
    patch(n,m,p,c)
def cord(path,r,c,n=5):
    q=list(map(Vector,path));axis=Vector((0,0,1));frames=[]
    for i,pt in enumerate(q):
        t=(q[min(i+1,len(q)-1)]-q[max(0,i-1)]).normalized()
        if abs(t.dot(axis))>.96:axis=t.orthogonal()
        cross=t.cross(axis).normalized();axis=cross.cross(t).normalized()
        frames.append((axis,cross))
    def p(u,v):
        j=round(v*(len(q)-1));a,b=frames[j]
        return q[j]+r*(a*cos(tau*u)+b*sin(tau*u))
    patch(n,len(q)-1,p,c)
# Body, belly, four cotton fins with toe seams.
ball((0,.009,.046),(.099,.106,.043),0,n=24,m=12)
ball((0,.009,.031),(.093,.096,.031),2,n=24)
for s in (-1,1):
    for rear in (False,True):
        a=s*(.76 if not rear else -.77)
        center=(s*(.092 if not rear else .079),.084 if rear else -.046,.023)
        w,h=(.031,.057) if not rear else (.027,.049)
        ball(center,(w,h,.021),0 if not rear else 11,a)
        for side in (-1,1):
            pts=[]
            for t in np.linspace(0,1,6):
                xx=side*w*(.29-.05*t);yy=(1 if rear else -1)*h*(.93-t*.31)
                zz=.021*sqrt(max(0,1-(xx/w)**2-(yy/h)**2))
                pts.append((center[0]+xx*cos(a)-yy*sin(a),center[1]+xx*sin(a)+yy*cos(a),center[2]+zz))
            cord(pts,.00084,1)
ball((0,.107,.033),(.019,.032,.016),0)
# Quilted dome. Individual padded panels separated by deep green piping.
ball((0,.012,.057),(.107,.109,.072),3,n=32,m=14)
def dome(a,r,h=0):
    return (.107*r*cos(a),.012+.109*r*sin(a),.057+.072*sqrt(max(.001,1-r*r))+h)
for j in range(8):
    def quilt(u,v):
        a=tau*(j+.025+u*.95)/8
        return dome(a,.455+v*.54,.003+.006*sin(u*pi)*sin(v*pi))
    patch(7,8,quilt,[4,5,4,11][j%4],True)
def badge(u,v):
    a=tau*u
    return dome(a,.43*v,.004+.003*(1-v*v))
patch(32,6,badge,1,True)
for r,z,c,rad in [(1,.002,2,.006),(.993,-.004,9,.002),(.438,.003,2,.0014)]:
    cord([dome(a,r,z) for a in np.linspace(0,tau,49)],rad,c,7)
for a in np.linspace(0,tau,30,endpoint=False):
    cord([dome(t,.92,.0045) for t in (a,a+.088)],.0011,2,4)
# Raised embroidery on the upper shell.
for j,(digit,lines) in enumerate([('9','abfgc'),('8','abcdefg'),('7','abc')]):
    segs={'a':((0,1),(1,1)),'b':((1,1),(1,.5)),'c':((1,.5),(1,0)),'d':((0,0),(1,0)),'e':((0,.5),(0,0)),'f':((0,1),(0,.5)),'g':((0,.5),(1,.5))}
    for key in lines:
        pts=[]
        for x,y in segs[key]:
            X=(j-1)*.021+(x-.5)*.013;Y=(y-.5)*.027
            r=sqrt((X/.107)**2+(Y/.109)**2)
            pts.append((X,.012+Y,.057+.072*sqrt(1-r*r)+.007-.003*(r/.43)**2))
        cord(pts,.0021,13,7)
# Round stuffed face with a cream muzzle, glass button eyes and a sewn smile.
ball((0,-.093,.071),(.066,.065,.065),0,n=32,m=18)
ball((0,-.127,.053),(.054,.034,.033),2,n=24,m=14)
for s in (-1,1):
    ball((s*.032,-.147,.087),(.011,.0085,.014),6,s*.38)
    ball((s*.032-.002,-.155,.092),(.003,.002,.0035),7,n=8,m=6)
    ball((s*.044,-.143,.068),(.0095,.003,.0048),8,s*.58,n=12,m=7)
    ball((s*.006,-.158,.065),(.0015,.0013,.0012),9,n=7,m=5)
cord([(.017*t,-.161+.0019*t*t,.050+.005*t*t) for t in np.linspace(-1,1,16)],.0013,10)
for j in range(7):
    a=j*.15-.47
    cord([(.066*sin(b),-.093,.071+.065*cos(b)) for b in (a,a+.075)],.00085,1,4)
mesh=bpy.data.meshes.new("Vedal987")
mesh.from_pydata(verts,[],faces);mesh.update();mesh.calc_loop_triangles()
layer=mesh.uv_layers.new(name='Surface')
for loop in mesh.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
for p in mesh.polygons:p.use_smooth=True
obj=bpy.data.objects.new('Vedal987',mesh)
scene=bpy.context.scene
scene.collection.objects.link(obj)
mat=bpy.data.materials.new('Terry');mat.use_nodes=True
bs=mat.node_tree.nodes.get('Principled BSDF')
tx=mat.node_tree.nodes.new('ShaderNodeTexImage');tx.image=im
mat.node_tree.links.new(tx.outputs['Color'],bs.inputs['Base Color'])
bs.inputs['Roughness'].default_value=.88
mesh.materials.append(mat)
with open(out/'Vedal987.mesh','wb') as f:
    f.write(struct.pack('<III',0x37383956,len(verts),len(mesh.loop_triangles)))
    for (x,y,z),(u,v) in zip(verts,uv):f.write(struct.pack('<5f',x,z,y,u,v))
    for tri in mesh.loop_triangles:
        a,b,c=tri.vertices
        f.write(struct.pack('<3H',a,c,b))
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.4,.4,.4)
scene.render.engine='CYCLES';scene.cycles.samples=12
scene.render.film_transparent=True
scene.view_settings.view_transform='Standard'
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
def aim(o):o.rotation_euler=(Vector((0,-.01,.064))-o.location).to_track_quat('-Z','Y').to_euler()
for pos,power in [((-.3,-.48,.65),5.5),((.3,.24,.46),3.7)]:
    bpy.ops.object.light_add(type='AREA',location=pos)
    lamp=bpy.context.object;lamp.data.energy=power;lamp.data.size=.45;aim(lamp)
bpy.ops.object.camera_add()
cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=.355
for name,res,loc in [('Toy',256,(.38,-.55,.39)),('Plush',660,(.33,-.60,.43)),('Shell',540,(-.03,-.17,.85))]:
    scene.render.resolution_x=scene.render.resolution_y=res
    cam.location=loc;aim(cam)
    scene.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
print('Vedal987',len(verts),len(mesh.loop_triangles))
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Vedal987.blend'))
