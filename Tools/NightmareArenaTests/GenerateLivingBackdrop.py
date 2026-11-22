"""Paint a reproducible pixel-art living cavern wall. Requires Pillow and numpy.

Coordinates are arena-local tiles. Each output texel covers two world pixels.
The backgrounds are decorative world sprites, never collision or worldgen data.
"""
from pathlib import Path
import math
import argparse
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--out-dir", type=Path, default=Path(__file__).resolve().parents[2] / "Documents/GeneratedNightmareBackdrop")
parser.add_argument("--force", action="store_true", help="Allow overwriting generated output; do not point this at hand-edited art.")
args = parser.parse_args()
OUT = args.out_dir.resolve()
if OUT.exists() and any(OUT.glob("*.png")) and not args.force:
    raise SystemExit("PNG files already exist in the output directory. Choose a new --out-dir; --force explicitly permits overwriting.")
OUT.mkdir(parents=True, exist_ok=True)
S, W, H = 8, 1600, 832
rng = random.Random(419713)
nr = np.random.default_rng(419713)


def next_layer(name):
    global art, d, stage_name
    stages.append((stage_name, art))
    stage_name = name
    art = Image.new("RGBA", (W, H))
    d = ImageDraw.Draw(art)


def p(q):
    return tuple(round(z * S) for z in q)


def noise(gx, gy):
    a = Image.fromarray((nr.random((gy, gx)) * 255).astype(np.uint8))
    return np.asarray(a.resize((W, H), Image.Resampling.BICUBIC), dtype=np.float32) / 255


yy, xx = np.mgrid[0:H, 0:W]
n0, n1, n2 = noise(13, 9), noise(41, 23), noise(160, 84)
folds = np.abs(np.sin(xx * .018 + yy * .011 + n0 * 5))
shade = n0 * 8 + n1 * 5 + n2 * 3 + folds * 2
base = np.dstack((21 + shade * .71, 21 + shade * .74, 28 + shade * .9))
base = (base // 2 * 2).astype(np.uint8)
art = Image.fromarray(np.dstack((base, np.full((H, W), 255, dtype=np.uint8))))
d = ImageDraw.Draw(art)
stage_name = "BaseWall"
stages = []
pulse = Image.new("RGBA", art.size)
pd = ImageDraw.Draw(pulse)


def poly(points, fill, outline=None, width=1):
    d.polygon([p(q) for q in points], fill=fill)
    if outline:
        d.line([p(q) for q in points + [points[0]]], fill=outline, width=width)


def ellipse(center, rx, ry, fill, outline=None, width=1):
    x, y = center
    d.ellipse((round((x-rx)*S), round((y-ry)*S), round((x+rx)*S), round((y+ry)*S)),
              fill=fill, outline=outline, width=width)


def bezier(a, b, c, e, count=110):
    result = []
    for i in range(count + 1):
        t = i / count; u = 1 - t
        result.append((u*u*u*a[0] + 3*u*u*t*b[0] + 3*u*t*t*c[0] + t*t*t*e[0],
                       u*u*u*a[1] + 3*u*u*t*b[1] + 3*u*t*t*c[1] + t*t*t*e[1]))
    return result


def tube(points, width, tip=.14, color=(58, 35, 73, 255), vascular=False, embedded=False):
    """Build a sculpted silhouette with a shadowed rim and narrow grazing highlight."""
    sections = []
    for i, (x, y) in enumerate(points):
        prev = points[max(0, i-1)]; nxt = points[min(len(points)-1, i+1)]
        dx, dy = nxt[0]-prev[0], nxt[1]-prev[1]; length = max(.001, math.hypot(dx, dy))
        normal = (-dy/length, dx/length)
        t = i/(len(points)-1)
        radius = width * ((1-t)**.7 * (1-tip) + tip) * (1 + .055*math.sin(t*24))
        if embedded:
            radius *= min(1, .04 + t * 5)
        sections.append((x,y,normal[0],normal[1],radius))
    edge = [(x+nx*r,y+ny*r) for x,y,nx,ny,r in sections]
    edge += [(x-nx*r,y-ny*r) for x,y,nx,ny,r in reversed(sections)]
    poly(edge, (31,20,41,255), (28,18,38,255), 2)
    inner = [(x+nx*r*.76,y+ny*r*.76) for x,y,nx,ny,r in sections]
    inner += [(x-nx*r*.78,y-ny*r*.78) for x,y,nx,ny,r in reversed(sections)]
    poly(inner, color)
    highlight = [p((x+nx*r*.42-.12,y+ny*r*.42-.16)) for x,y,nx,ny,r in sections[:-7]]
    d.line(highlight, fill=(color[0]+10,color[1]+7,color[2]+12,255), width=max(1,int(width*S*.23)))
    d.line([p((x-nx*r*.42,y-ny*r*.42)) for x,y,nx,ny,r in sections], fill=(42,25,53,255), width=max(1,int(width*S*.13)))
    for i in range(5,len(sections)-3,6 if width>1 else 10):
        x,y,nx,ny,r = sections[i]
        # Crosswise folds follow the curved surface and vary in spacing/strength.
        if width>.5 and rng.random()<.67:
            offset = rng.uniform(-.25,.2)
            rib=bezier((x-nx*r*.45+ny*.22,y-ny*r*.45-nx*.22),
                       (x-nx*r*.2-ny*.25,y-ny*r*.2+nx*.25),
                       (x+nx*r*.12-ny*.18,y+ny*r*.12+nx*.18),
                       (x+nx*r*.52,y+ny*r*.52),10)
            d.line([p(q) for q in rib],fill=(47,28,59,255),width=1)
            if rng.random()<.65:
                d.point(p((x+nx*r*.4+offset,y+ny*r*.4)), fill=(91,57,109,255))
    if vascular:
        # Sparse, disconnected glints allow regional pulses without lighting the whole wall at once.
        for j in range(2, len(points)-5):
            if (j//8)%4 in (0,1):
                width_px=max(1,round(width*S*.15*(1-j/len(points))))
                pd.line([p(points[j]),p(points[j+1])],fill=(124,88,111,rng.randrange(85,160)),width=width_px)
    return sections


# Broad overlapping tissue plates create depth before the vascular network is painted.
plates = [((21,21),18,23),((58,8),29,17),((158,10),29,21),((185,39),21,28),
          ((175,81),28,21),((120,99),31,15),((54,93),29,21),((13,65),18,29)]
for (cx,cy),rx,ry in plates:
    outline=[]
    for i in range(74):
        a=i/74*math.tau; wobble=1+.09*math.sin(a*3+cx)+.04*math.sin(a*7+cy)
        outline.append((cx+math.cos(a)*rx*wobble,cy+math.sin(a)*ry*wobble))
    poly(outline,(36,32,42,255),(30,28,36,255),2)
    for j in range(15):
        x=cx+rng.uniform(-.8,.8)*rx;y=cy+rng.uniform(-.7,.7)*ry
        if ((x-cx)/rx)**2+((y-cy)/ry)**2>.75:continue
        pts=bezier((x-4,y-1),(x-1,y+3),(x+3,y-3),(x+7,y+1),24)
        d.line([p(q) for q in pts],fill=(44,38,48,255),width=rng.randrange(1,3))

next_layer("CoreMembrane")

# The membrane frames the anchored eye and narrows into the shelf below the stalk.
# Keep the recess open and the ribs broken so they do not read as a warning ring.
cx, cy = 101, 38
for rx, ry, fill in ((22, 26, (40, 28, 47, 220)), (17, 24, (34, 24, 42, 235)),
                     (11, 21, (20, 16, 26, 255))):
    outline = []
    for i in range(100):
        a = i / 100 * math.tau
        wobble = 1 + .075 * math.sin(a * 5 + 1) + .045 * math.sin(a * 9)
        taper = 1 - .57 * max(0, math.sin(a)) ** 2
        outline.append((cx + math.cos(a) * rx * wobble * taper, cy + math.sin(a) * ry * wobble))
    poly(outline, fill)

socket_roots = [
    ((69, 10), (83, 12), (82, 29), (91, 34), 2.7),
    ((89, 4), (83, 20), (94, 22), (96, 29), 2.1),
    ((115, 5), (130, 16), (119, 23), (110, 33), 2.8),
    ((136, 17), (126, 23), (129, 33), (114, 39), 1.7),
    ((75, 46), (83, 41), (90, 53), (99, 57), 2.3),
    ((127, 49), (115, 43), (119, 54), (103, 60), 2.4),
    ((79, 68), (90, 59), (95, 65), (101, 57), 1.7),
    ((125, 70), (119, 66), (112, 63), (104, 59), 1.8),
]
for start, first, second, end, width in socket_roots:
    tube(bezier(start, first, second, end), width, tip=.06, color=(52, 34, 60, 255), embedded=True)

for side in (-1, 1):
    for i in range(7):
        y = 27 + i * 3.3
        start = (cx + side * (16 + rng.uniform(-1, 3)), y - rng.uniform(1, 5))
        end = (cx + side * rng.uniform(8, 12), y + rng.uniform(1, 3))
        curve = bezier(start, (start[0] - side * 7, y - 1), (end[0] + side * 4, y + 4), end, 30)
        d.line([p(q) for q in curve], fill=(58, 38, 64, 180), width=rng.randrange(2, 5))

next_layer("Tentacles")

# Four large tendrils remain behind the flight path, embedded into the wall rather than floating.
tentacles = [
    ((-8,9),(9,4),(32,38),(31,49),4.8),
    ((-6,63),(16,58),(27,73),(39,81),4.2),
    ((209,18),(185,12),(178,35),(166,38),5.0),
    ((208,87),(172,108),(161,86),(149,81),5.2),
]
for a,b,c,e,width in tentacles:
    sections=tube(bezier(a,b,c,e),width,color=(53,33,65,255))
    for i in range(12,len(sections)-7,10):
        x,y,nx,ny,r=sections[i]
        center=(x-nx*r*.25,y-ny*r*.25)
        ellipse(center,max(.18,r*.28),max(.14,r*.20),(31,20,40,255),(62,48,73,255),2)
        ellipse((center[0]-.15,center[1]-.12),max(.09,r*.1),max(.08,r*.07),(71,66,76,255))

next_layer("Veins")

# Arteries converge toward the central scar, with asymmetrical collateral branches.
arteries = [
    ((-5,32),(20,33),(42,53),(58,74),1.85),
    ((14,-6),(32,9),(53,12),(76,29),2.1),
    ((69,-6),(57,14),(72,24),(79,34),1.45),
    ((143,-5),(149,10),(130,18),(126,29),1.6),
    ((207,34),(174,36),(158,53),(144,72),2.25),
    ((201,74),(181,63),(156,69),(135,77),1.55),
    ((157,110),(160,93),(138,91),(119,75),1.9),
    ((36,109),(44,92),(67,89),(80,70),2.15),
    ((9,91),(31,88),(38,63),(55,52),1.35),
]
for idx,(a,b,c,e,width) in enumerate(arteries):
    pts=bezier(a,b,c,e);tube(pts,width,color=(61,35,78,255),vascular=True)
    for branch in range(4):
        k=24+branch*17;root=pts[k];nx=pts[k+2][0]-pts[k-2][0];ny=pts[k+2][1]-pts[k-2][1]
        length=max(.01,math.hypot(nx,ny));nx,ny=-ny/length,nx/length
        side=1 if (idx+branch)%2 else -1;reach=rng.uniform(8,19)
        end=(root[0]+nx*reach*side+rng.uniform(-3,3),root[1]+ny*reach*side+rng.uniform(-3,3))
        tangent=(-ny,nx)
        ctl=(root[0]+tangent[0]*reach*.3+nx*reach*.12*side,
             root[1]+tangent[1]*reach*.3+ny*reach*.12*side)
        ctl2=(end[0]-ny*3,end[1]+nx*3)
        child=bezier(root,ctl,ctl2,end,60)
        tube(child,width*.36,tip=.04,color=(54,31,69,255),vascular=branch%2==0)
        for fork in (24,39):
            start=child[fork];tip=(start[0]+nx*rng.uniform(3,7)*-side,start[1]+ny*rng.uniform(3,7)*-side+2)
            twig=bezier(start,(start[0]+ny*2,start[1]-nx*2),(tip[0]-ny,tip[1]+nx),tip,28)
            d.line([p(q) for q in twig],fill=(60,35,74,255),width=2)


def flesh_cluster(cx,cy,rx,ry,seed):
    r=random.Random(seed)
    # Connective scar tissue under the lobules, with indented necrotic voids.
    for i in range(9):
        a=i/9*math.tau;ellipse((cx+math.cos(a)*rx*.45,cy+math.sin(a)*ry*.45),rx*.62,ry*.53,(29,19,38,255))
    for i in range(27):
        a=r.random()*math.tau;dist=math.sqrt(r.random());x=cx+math.cos(a)*rx*dist;y=cy+math.sin(a)*ry*dist
        w=r.uniform(1.3,3.8);h=r.uniform(1.1,2.8)
        color=r.choice([(62,37,70,255),(58,33,66,255),(68,40,73,255),(54,32,62,255)])
        lump=[]
        for j in range(30):
            a=j/30*math.tau;rad=1+.15*math.sin(a*3+i)+.07*math.sin(a*7+i*.7)
            lump.append((x+math.cos(a)*w*rad,y+math.sin(a)*h*rad))
        poly(lump,(35,21,43,255))
        poly([(x+(px-x)*.9-.12,y+(py-y)*.84-.18) for px,py in lump],color)
        # Irregular folds cross the lobule rather than tracing a circular bubble highlight.
        fold=bezier((x-w*.75,y+h*.1),(x-w*.3,y-h*.7),(x+w*.2,y+h*.45),(x+w*.65,y-h*.15),20)
        d.line([p(z) for z in fold],fill=(78,46,83,255),width=2)
        d.line([p((px+.12,py+.24)) for px,py in fold[3:-2]],fill=(45,25,52,255),width=2)
        if i%6==0:
            ellipse((x+w*.2,y+h*.1),w*.34,h*.45,(26,18,34,255),(44,27,53,255),1)
            for k in range(3):
                d.line([p((x-w*.55+k*.35,y+h*.05)),p((x-w*.15+k*.38,y+h*.58))],fill=(43,25,50,255),width=1)
    for i in range(18):
        a=r.random()*math.tau;x=cx+math.cos(a)*rx*.85;y=cy+math.sin(a)*ry*.85
        ellipse((x,y),r.uniform(.12,.28),r.uniform(.1,.24),(82,53,92,255))


next_layer("FleshMasses")

clusters=[(22,24,9,11),(48,13,11,6),(160,17,12,8),(185,53,8,12),(166,89,12,7),
          (121,98,14,6),(50,91,11,9),(14,73,7,11)]
for i,cluster in enumerate(clusters):flesh_cluster(*cluster,810+i*37)

next_layer("TornMembranes")

# Tattered, sagging membranes stretch between the peripheral arteries.
membranes = [
    [(26,30),(39,33),(50,43),(45,47),(41,41),(37,44),(34,38),(28,40)],
    [(148,25),(164,24),(171,34),(164,38),(161,32),(157,36),(153,31),(150,34)],
    [(143,79),(154,76),(166,81),(160,90),(156,84),(152,89),(148,84)],
    [(46,75),(60,80),(67,88),(59,91),(56,85),(52,88),(49,82)]
]
for polygon in membranes:
    poly(polygon,(43,26,54,255),(50,30,63,255),1)
    start=polygon[0];end=polygon[2]
    for i in range(1,6):
        t=i/7;mid=(start[0]*(1-t)+end[0]*t,start[1]*(1-t)+end[1]*t)
        d.line([p(start),p((mid[0]+1,mid[1]+3)),p(end)],fill=(54,32,65,255),width=1)


def swallowed_remains(cx,cy,flip=1):
    def q(x,y):return (cx+x*flip,cy+y)
    # An incomplete, ancient shell/vertebral cage, partly grown into the rear wall.
    spine=bezier(q(-1,-7),q(-2,-2),q(1,4),q(-1,10),55)
    tube(spine,.42,tip=.7,color=(68,53,75,255))
    for i in range(7):
        y=-4+i*1.5;width=3.9-i*.26
        for side in (-1,1):
            curve=bezier(q(-.4,y),q(side*width,y-.5),q(side*(width+1),y+1.7),q(side*width*.45,y+2.9),28)
            d.line([p(z) for z in curve],fill=(28,19,37,255),width=5)
            d.line([p((x-.12,z-.16)) for x,z in curve[:-4]],fill=(76,59,82,255),width=3)
    # A broken crown and an empty socket, deliberately kept below platform brightness.
    poly([q(-2.8,-9),q(-1.8,-11),q(1.5,-10.4),q(3,-8),q(2,-5.4),q(-1,-5.8)],(62,47,70,255),(28,19,36,255),2)
    ellipse(q(.4,-8),1.05,.85,(25,18,34,255))
    d.line([p(q(-1.1,-10)),p(q(-.5,-8.5)),p(q(-1.7,-6.4))],fill=(32,22,42,255),width=2)
    # A creeping artery crosses the cage: the body is embedded, never a collectible prop.
    tube(bezier(q(-7,-6),q(-4,-3),q(4,3),q(7,8)),.68,tip=.12,color=(54,30,66,255),vascular=True)


next_layer("Remains")

swallowed_remains(30,69,1)
swallowed_remains(174,47,-1)

next_layer("FineDetails")

# Small accretions and etched hairline vessels break up otherwise empty wall plates.
for i in range(290):
    x=rng.uniform(5,195);y=rng.uniform(3,102)
    if ((x-101)/31)**2+((y-43)/32)**2<1:continue
    if rng.random()<.5:
        a=rng.uniform(0,math.tau);length=rng.uniform(.6,2.8)
        d.line([p((x,y)),p((x+math.cos(a)*length,y+math.sin(a)*length))],fill=(48,29,60,255),width=1)
    else:
        ellipse((x,y),rng.uniform(.1,.32),rng.uniform(.12,.5),(59,37,72,255))

# Export independent transparent full-arena layers. Source pixels are never painted over
# each other here; an artist can replace one file without retaining any generated motif.
stages.append((stage_name, art))
edge=np.minimum.reduce((xx/20,(W-1-xx)/20,yy/20,(H-1-yy)/20,np.ones((H,W))))
edge=np.clip(edge,0,1)
core=np.exp(-(((xx/S-101)/13)**2+((yy/S-38)/21)**2))
striations=np.abs(np.sin(xx*.22+yy*.12+n0*7+n1*5))**7
merged=Image.new("RGBA",(W,H))
for name, image in stages:
    a=np.asarray(image).copy()
    material=(a[:,:,0]>45)&(a[:,:,2]>55)&(a[:,:,3]>0)
    grain=nr.random((H,W))-.5
    relief=((striations-.25)*3+grain*2)*material
    rgb=np.clip(a[:,:,:3].astype(np.float32)+relief[...,None],0,255)
    if name == "BaseWall":
        rgb += ((n1 - .5) * 4 + (n2 - .5) * 3)[..., None]
    else:
        # Cold stone behind the warmer, desaturated tissue. Leave the socket's dark interior intact.
        rgb = np.clip(rgb @ np.array(((.94, .21, .17), (.22, .74, .21), (-.02, .04, .63))), 0, 255)
        if name != "CoreMembrane":
            calm = (1 - core * .72)[..., None]
            rgb = rgb * calm + base * (1 - calm)
    a[:,:,:3] = np.clip(rgb, 0, 255).astype(np.uint8)
    a[:,:,3]=(a[:,:,3]*edge).astype(np.uint8)
    layer=Image.fromarray(a)
    layer.save(OUT/(name+".png"),optimize=True)
    merged=Image.alpha_composite(merged,layer)
pa=np.asarray(pulse).copy()
pa[:,:,3]=(pa[:,:,3]*edge*(1-core*.85)).astype(np.uint8)
Image.fromarray(pa).save(OUT/'VeinPulse.png',optimize=True)
# This reference composite is generated beside the layers and is never loaded by the game.
merged.save(OUT/'_CompositeReference.png',optimize=True)
print(f"Painted {len(stages)} replaceable layers and VeinPulse.png in {OUT}")
