"""Draw layered low-resolution WorldBox wall artillery from local pixels."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageColor
import math

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot'
OUT = RES / 'cannons'
OUT.mkdir(parents=True, exist_ok=True)
SIZE, DIRECTIONS = 48, 32
INK = '#282d2b'
WOOD = ['#503c2d', '#67503a', '#836247', '#a17e53', '#c29e68']
IRON = ['#272e2d', '#39423f', '#505b55', '#6c7669', '#939b86']
BRASS = ['#605a3d', '#8b8153', '#b4a572', '#d5c28b']


class Model:
    def __init__(self, index):
        angle = index * math.tau / DIRECTIONS
        self.dx, self.dy = math.cos(angle), math.sin(angle)
        self.faces = []
        self.offset = 0

    def world(self, p):
        u, v, h = p
        u += self.offset
        return (u*self.dx-v*self.dy, u*self.dy+v*self.dx, h)

    def project(self, p):
        x, y, z = self.world(p)
        return (round(24+x), round(31-y*.63-z*.95))

    def face(self, points, color, outline=None, bias=0):
        world = [self.world(p) for p in points]
        vertices=[(24+x,31-y*.63-z*.95,y-(.63/.95)*z+bias) for x,y,z in world]
        self.faces.append((vertices,color))

    def prism(self, u0, u1, v0, v1, z0, z1, palette):
        self.face([(u0,v0,z0),(u1,v0,z0),(u1,v0,z1),(u0,v0,z1)], palette[1], INK)
        self.face([(u0,v1,z0),(u1,v1,z0),(u1,v1,z1),(u0,v1,z1)], palette[2], INK)
        self.face([(u0,v0,z0),(u0,v1,z0),(u0,v1,z1),(u0,v0,z1)], palette[1], INK)
        self.face([(u1,v0,z0),(u1,v1,z0),(u1,v1,z1),(u1,v0,z1)], palette[2], INK)
        self.face([(u0,v0,z1),(u1,v0,z1),(u1,v1,z1),(u0,v1,z1)], palette[-1], INK)

    def cylinder(self, start, end, radius0, radius1, palette, cap=True):
        count = 12
        slope = (end[2]-start[2])/(end[0]-start[0])
        length = math.sqrt(1+slope*slope)

        def ring(center, radius):
            return [(center[0]-slope*radius*math.sin(i*math.tau/count)/length,
                     center[1]+radius*math.cos(i*math.tau/count),
                     center[2]+radius*math.sin(i*math.tau/count)/length)
                    for i in range(count)]

        a, b = ring(start, radius0), ring(end, radius1)
        for i in range(count):
            top = math.sin((i+.5)*math.tau/count)
            light = max(0, min(len(palette)-1, round((top*.66+.35)*(len(palette)-1))))
            self.face([a[i],a[(i+1)%count],b[(i+1)%count],b[i]], palette[light])
        if cap:
            self.face(a, palette[1], INK)
            self.face(b, palette[1], INK)
        return b

    def wheel(self, side):
        u, v, z = -2, side*6, 4.8
        count, radius = 12, 4

        def ring(vv, r):
            return [(u+math.cos(i*math.tau/count)*r, vv, z+math.sin(i*math.tau/count)*r)
                    for i in range(count)]

        near, far = ring(v-side*.75, radius), ring(v+side*.75, radius)
        for i in range(count):
            j=(i+1)%count
            self.face([near[i],near[j],far[j],far[i]], IRON[2] if i<6 else IRON[0], INK)
        for vv in (v-side*.76, v+side*.76):
            self.face(ring(vv, radius), IRON[1], INK)
            self.face(ring(vv, radius-1), WOOD[2], INK, -.03)
            self.face(ring(vv, radius-2), WOOD[1], None, -.06)
            for i in range(6):
                t=i*math.tau/6
                du,dz=math.cos(t),math.sin(t)
                self.face([(u-.5*dz,vv,z+.5*du),(u+.5*dz,vv,z-.5*du),
                           (u+du*3+.5*dz,vv,z+dz*3-.5*du),
                           (u+du*3-.5*dz,vv,z+dz*3+.5*du)], WOOD[3], None, -.1)
            self.face(ring(vv, 1.1), IRON[-1], INK, -.12)

    def image(self):
        # Per-pixel depth is shared by the whole cannon. Sorting independent
        # barrel/wood/wheel sprites was painting the barrel over the near wheel.
        image=Image.new('RGBA',(SIZE,SIZE));pixels=image.load()
        depth=[[float('inf') for x in range(SIZE)] for y in range(SIZE)]
        for vertices,color in self.faces:
            rgba=ImageColor.getcolor(color,'RGBA')
            for index in range(1,len(vertices)-1):
                a,b,c=vertices[0],vertices[index],vertices[index+1]
                den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
                if abs(den)<1e-8:continue
                for y in range(max(0,math.floor(min(a[1],b[1],c[1]))),min(SIZE-1,math.ceil(max(a[1],b[1],c[1])))+1):
                    for x in range(max(0,math.floor(min(a[0],b[0],c[0]))),min(SIZE-1,math.ceil(max(a[0],b[0],c[0])))+1):
                        px,py=x+.5,y+.5
                        w0=((b[1]-c[1])*(px-c[0])+(c[0]-b[0])*(py-c[1]))/den
                        w1=((c[1]-a[1])*(px-c[0])+(a[0]-c[0])*(py-c[1]))/den
                        w2=1-w0-w1
                        if min(w0,w1,w2)<-1e-7:continue
                        z=w0*a[2]+w1*b[2]+w2*c[2]
                        if z<depth[y][x]:depth[y][x]=z;pixels[x,y]=rgba
        # A restrained contour, no dark lines across every facet of the metal.
        silhouette=image.copy();edge=silhouette.load()
        for y in range(1,SIZE-1):
            for x in range(1,SIZE-1):
                if pixels[x,y][3]==0 and any(pixels[x+dx,y+dy][3] for dx,dy in ((0,1),(0,-1),(-1,0),(1,0))):edge[x,y]=ImageColor.getcolor(INK,'RGBA')
        image=silhouette
        return image


def base():
    im=Image.new('RGBA',(SIZE,SIZE));d=ImageDraw.Draw(im)
    d.ellipse((9,23,39,37),fill='#273b2944')
    slab=[(10,26),(17,21),(30,21),(37,26),(32,33),(17,33)]
    d.polygon([(x,y+2) for x,y in slab],fill='#666c5b')
    d.polygon(slab,fill='#a6a68a')
    d.line([(10,26),(17,21),(30,21)],fill='#d0ccaa')
    d.line([(17,33),(32,33),(37,26)],fill='#797e69')
    d.ellipse((15,24,32,31),fill=IRON[1])
    d.arc((15,23,32,30),180,350,fill=IRON[3])
    for x,y in ((14,26),(32,26),(19,31),(29,31)):d.point((x,y),fill='#e0d8b1')
    return im


def carriage(index, model=None):
    m=model or Model(index)
    m.prism(-10,3,-3.5,3.5,2,4,WOOD)
    m.prism(-3,-1,-7,7,4.4,5.5,IRON)
    for side in (-1,1):
        lo,hi=side*3.8-.9,side*3.8+.9
        m.prism(-9,2,lo,hi,4,6.5,WOOD)
        m.prism(-5,1,lo,hi,6.5,8.6,WOOD)
        m.prism(-5,-4,lo-.1,hi+.1,4,8.6,IRON)
        m.prism(0,.8,lo-.1,hi+.1,4,8.6,IRON)
        m.wheel(side)
    m.prism(-11,-9,-2.5,2.5,1.3,3.2,WOOD)
    m.prism(-8,-7,-.7,.7,5,7.6,IRON)
    m.prism(-9,-6,-.5,.5,7.6,8.4,BRASS)
    return m if model is not None else m.image()


def barrel(index, model=None, recoil=0):
    m=model or Model(index);m.offset=-recoil
    m.cylinder((-7,0,8.8),(10,0,10.16),3.05,2.35,IRON)
    m.cylinder((-7.6,0,8.75),(-5.5,0,8.92),3.25,3.25,IRON)
    m.cylinder((-2,0,9.2),(-.8,0,9.3),3,2.95,IRON)
    m.cylinder((7.5,0,9.96),(8.5,0,10.04),2.6,2.6,IRON)
    muzzle=m.cylinder((9.6,0,10.13),(11.3,0,10.26),2.85,2.85,IRON,False)
    inner=[(11.3-.08*math.sin(i*math.tau/12)*1.8,math.cos(i*math.tau/12)*1.8,10.26+math.sin(i*math.tau/12)*1.8) for i in range(12)]
    # The annular lip and recessed bore share the physical end plane. Depth
    # testing naturally hides them when the cannon points away from the camera.
    for i in range(12):
        j=(i+1)%12
        m.face([muzzle[i],muzzle[j],inner[j],inner[i]],IRON[3] if i<6 else IRON[1])
    recessed=[(x-.35,y,z-.028) for x,y,z in inner]
    m.face(recessed,'#101b1b')
    for i in range(12):
        j=(i+1)%12;m.face([inner[i],inner[j],recessed[j],recessed[i]],IRON[0])
    m.cylinder((-9,0,8.64),(-7.6,0,8.75),1.1,1.1,IRON)
    m.offset=0
    return m if model is not None else m.image()


def cannon(index,recoil=0):
    model=Model(index)
    carriage(index,model)
    barrel(index,model,recoil)
    frame=base();frame.alpha_composite(model.image())
    return frame


platform=base();platform.save(OUT/'base.png')
for i in range(DIRECTIONS):
    for pose,recoil in enumerate((0,.85,1.7,2.6)):
        frame=cannon(i,recoil)
        frame.save(OUT/f'cannon_v2_{i}_{pose}.png')
    if i%2==0:
        cannon(i).save(OUT/f'gun_{i//2}.png')

ball=Image.new('RGBA',(8,8));d=ImageDraw.Draw(ball)
d.ellipse((1,1,6,6),fill=INK);d.ellipse((2,1,5,4),fill=IRON[2]);d.point((2,2),fill=IRON[-1])
ball.save(OUT/'shell.png')
flash=Image.new('RGBA',(16,16));d=ImageDraw.Draw(flash)
d.polygon([(8,0),(10,5),(14,3),(12,7),(15,9),(11,10),(12,14),(8,12),(5,15),(5,11),(1,12),(4,8),(0,5),(5,5),(4,1),(7,4)],fill='#d98332')
d.polygon([(8,2),(10,6),(13,8),(10,10),(8,13),(5,10),(2,7),(6,6)],fill='#f3d478')
d.rectangle((6,6,9,9),fill='#fff3c4');flash.save(OUT/'flash.png')
smoke=Image.new('RGBA',(16,16));d=ImageDraw.Draw(smoke)
for box,color in [((2,6,10,13),'#747c70'),((7,3,14,11),'#a4aa97'),((3,3,11,10),'#c4c8b2'),((5,2,10,6),'#dce0ca')]:d.ellipse(box,fill=color)
smoke.save(OUT/'smoke.png')

icon=cannon(29)
icon.crop((5,6,46,41)).resize((18,18),Image.Resampling.NEAREST).save(RES/'icons/cannon.png')
(ROOT/'artifacts').mkdir(exist_ok=True)
sheet=Image.new('RGB',(SIZE*4,SIZE*2),'#6d7e51')
for slot,i in enumerate((0,4,8,12,16,20,24,28)):
    frame=cannon(i)
    sheet.paste(frame,(slot%4*SIZE,slot//4*SIZE),frame)
sheet.resize((768,384),Image.Resampling.NEAREST).save(ROOT/'artifacts/cannons-0.9.26.png')
print('Generated 32-direction cannons with 4 depth-correct recoil poses per direction.')
