"""Editable pixel artwork for Troy. Coordinates are half-resolution Terraria pixels."""
import argparse
import math
import random
from pathlib import Path

from PIL import Image, ImageDraw


OUT = Path(__file__).resolve().parents[2] / "Content/World/Troy/Scenery"
STONE = ("#524951", "#786971", "#978384", "#b09a90", "#c8ad97", "#e2c2a2", "#f0d0aa")
COOL = ("#222e39", "#34434c", "#47565b", "#586766", "#6e7973", "#889087", "#a0a18e")
BRONZE = ("#453d43", "#68524d", "#8f6850", "#af8159", "#c89c6a", "#e0b981", "#f2d69b")
GLAZE = ("#213f43", "#345453", "#466a65", "#60847a", "#75988a", "#a0b4a0")
IRON = ("#2d3742", "#424e55", "#596667", "#74807b", "#90958a", "#b9b49c")
WOOD = ("#483d43", "#644d48", "#86644f", "#a38261", "#bf9c73")
CLAY = ("#62464c", "#845453", "#ac6c59", "#c88b68", "#dfa47c")
RED = ("#573c4a", "#7e4952", "#a45c57", "#bc7767", "#d3987e")
BLUE = ("#353d54", "#49566c", "#62758a", "#829397", "#b0a48a")
LINEN = ("#575655", "#7e796a", "#a49a7e", "#c7bb96", "#e1d0a5")
PITCH = ("#292b39", "#373643", "#49424b", "#5c5054", "#73635d")
SKIN = ("#553f43", "#835c51", "#ae7963", "#d49b7a", "#e9b68b")
CLEAR = (0, 0, 0, 0)


def canvas(w, h):
    return Image.new("RGBA", (w, h), CLEAR)


def rect(d, x, y, w, h, color):
    if w > 0 and h > 0:
        d.rectangle((x, y, x+w-1, y+h-1), fill=color)


def stroke(d, points, color, width=1):
    d.line(points, fill=color, width=width)


def shape(d, points, color):
    d.polygon(points, fill=color)


def oval(d, x, y, w, h, color):
    d.ellipse((x, y, x+w-1, y+h-1), fill=color)


def molding(d, x, y, w, h, ramp, tone=3):
    rect(d, x, y, w, h, ramp[tone])
    rect(d, x+1, y, w-2, 1, ramp[min(tone+2, len(ramp)-1)])
    if h >= 3:
        rect(d, x, y+h-1, w, 1, ramp[max(0, tone-2)])
        rect(d, x, y+1, 1, h-2, ramp[max(0, tone-1)])


def courses(d, x, y, w, h, step, lift, ramp, seed):
    """Long bedding joints with sparse tool marks on individual blocks."""
    rng = random.Random(seed)
    rect(d, x, y, w, h, ramp[1])
    for row, top in enumerate(range(y, y+h, lift)):
        left = x - (step//2 if row % 2 else 0)
        while left < x+w:
            end = left + step + rng.randrange(-step//5, step//5+1)
            a, b = max(x, left+1), min(x+w, end)
            height = min(lift-1, y+h-top)
            if b-a > 1:
                tone = rng.choice((2, 3, 3, 3, 4))
                rect(d, a, top, b-a, height, ramp[tone])
                if b-a > 5:
                    rect(d, a+1, top, rng.randint(2, b-a-2), 1, ramp[tone+1])
                if b-a > 12 and height > 5 and rng.randrange(4) == 0:
                    k = rng.randint(a+2, b-6)
                    stroke(d, [(k, top+2), (k+2, top+2), (k+3, top+3)], ramp[tone-1])
            left = end


def arch(d, cx, base, rx, ry, depth, ramp, n, breaks=()):
    def coords(a, inset):
        return (round(cx+(rx-inset)*math.cos(a)), round(base-(ry-inset)*math.sin(a)))
    for i in range(n):
        if i in breaks:
            continue
        rays = [math.pi*(1-(i+t/3)/n) for t in range(4)]
        outside = [coords(a, 0) for a in rays]
        inside = [coords(a, depth) for a in rays]
        tone = (2, 3, 3, 4, 3, 2, 3)[i % 7]
        shape(d, outside+inside[::-1], ramp[tone])
        stroke(d, outside, ramp[min(tone+1, len(ramp)-1)])
        stroke(d, inside, ramp[1])
        stroke(d, [outside[0], inside[0]], ramp[1])


def column(d, cx, floor, height, wide=10, ramp=STONE, broken=False):
    top, foot = floor-height, floor-16
    courses(d, cx-wide-5, foot+2, 2*wide+11, 14, 18, 6, ramp, height)
    molding(d, cx-wide-8, floor-4, 2*wide+17, 4, ramp)
    molding(d, cx-wide-5, foot-1, 2*wide+11, 5, ramp)
    molding(d, cx-wide-3, foot-5, 2*wide+7, 4, ramp, 4)
    shaft = top+4 if broken else top+16
    rect(d, cx-wide, shaft, 2*wide+1, foot-shaft-5, ramp[3])
    rect(d, cx-wide, shaft, 3, foot-shaft-5, ramp[1])
    rect(d, cx+wide-2, shaft, 2, foot-shaft-5, ramp[5])
    for xx in range(cx-wide+4, cx+wide-2, 5):
        rect(d, xx, shaft+1, 2, foot-shaft-7, ramp[2])
        rect(d, xx+2, shaft+2, 1, foot-shaft-8, ramp[4])
    rng=random.Random(cx*29+height)
    for k, yy in enumerate(range(shaft+rng.randrange(16,25), foot-8, 24)):
        stroke(d, [(cx-wide+1, yy), (cx-2, yy), (cx, yy+1), (cx+wide-1, yy+1)], ramp[2])
        if k==1 or k==4:
            chip=cx+rng.randint(-wide+2,wide-5)
            stroke(d, [(chip-2, yy-4), (chip+1, yy), (chip, yy+4), (chip+3, yy+6)], ramp[1])
            stroke(d, [(chip+2, yy+1), (chip+1, yy+3)], ramp[4])
        if k%3!=1:
            p=cx+rng.randint(-wide+2,wide-4)
            stroke(d,[(p,yy-6),(p+2,yy-6),(p+3,yy-5)],ramp[4])
    if broken:
        pts = [(cx-wide, shaft+2), (cx-wide, top+3), (cx-5, top+4), (cx-2, top),
               (cx+3, top+1), (cx+5, top+4), (cx+wide, top+2), (cx+wide, shaft+2)]
        shape(d, pts, ramp[4])
        stroke(d, pts[1:-1], ramp[5])
    else:
        molding(d, cx-wide-3, top+12, 2*wide+7, 5, ramp)
        shape(d, [(cx-wide-8,top+4),(cx+wide+8,top+4),(cx+wide+3,top+12),(cx-wide-3,top+12)],ramp[4])
        for xx in range(cx-wide-3, cx+wide+4, 4):
            stroke(d, [(xx,top+6),(xx+1,top+10)],ramp[2])
        molding(d, cx-wide-9, top, 2*wide+19, 5, ramp, 4)


def sash(d, x, y, w, h, ramp):
    pts = [(x,y),(x+w,y),(x+w-1,y+h-7),(x+w-4,y+h-9),(x+w-6,y+h-3),
           (x+w//2,y+h-6),(x+4,y+h),(x+3,y+h-6),(x,y+h-3)]
    shape(d, pts, ramp[1])
    shape(d, [(x+3,y),(x+w//2,y),(x+w//2-1,y+h//2),(x+4,y+h-6),(x+2,y+h-9)], ramp[2])
    stroke(d, [(x+w-3,y+1),(x+w-5,y+h//2),(x+w-4,y+h-10)],ramp[0])
    for yy in (y+4, y+7):
        rect(d,x+1,yy,w-2,1,ramp[4])
    stroke(d,[(x+3,y+9),(x+w//2,y+12),(x+w-3,y+9)],ramp[3])


def amphora(d, x, bottom, size=1, ramp=CLAY):
    def points(seq):
        return [(x+round(a*size),bottom+round(b*size)) for a,b in seq]
    for sign in (-1, 1):
        stroke(d,points([(sign*2,-13),(sign*5,-14),(sign*7,-13),(sign*7,-9),(sign*4,-7)]),ramp[1],max(1,round(size*2)))
        stroke(d,points([(sign*5,-13),(sign*6,-13),(sign*6,-11)]),ramp[3])
    shape(d,points([(-3,-17),(3,-17),(2,-13),(5,-11),(6,-8),(4,-4),(1,-1),(2,0),(-3,0),(-2,-2),(-5,-5),(-6,-9),(-5,-11),(-2,-13)]),ramp[1])
    shape(d,points([(-2,-13),(1,-13),(4,-10),(4,-7),(1,-3),(-2,-3),(-4,-7),(-4,-10)]),ramp[2])
    stroke(d,points([(-3,-16),(3,-16)]),ramp[4])
    stroke(d,points([(-3,-10),(-1,-11),(2,-10)]),ramp[3],max(1,round(size)))
    stroke(d,points([(-4,-7),(0,-6),(4,-7)]),ramp[1])


def lamp(d, x, bottom):
    rect(d,x-1,bottom-18,2,5,BRONZE[1])
    stroke(d,[(x-5,bottom-12),(x-3,bottom-16),(x+2,bottom-16),(x+5,bottom-12)],BRONZE[4])
    molding(d,x-6,bottom-12,13,3,BRONZE)
    shape(d,[(x-5,bottom-9),(x+5,bottom-9),(x+3,bottom-3),(x-3,bottom-3)],BRONZE[3])
    rect(d,x-2,bottom-9,4,6,"#f1bc74")
    rect(d,x-1,bottom-8,2,4,"#ffe1a2")
    rect(d,x+2,bottom-8,1,6,BRONZE[2])
    molding(d,x-5,bottom-3,11,3,BRONZE)


def gatehouse():
    im=canvas(172,192); d=ImageDraw.Draw(im)
    sash(d,50,56,15,61,BLUE); sash(d,108,52,17,70,RED)
    arch(d,86,66,48,28,9,STONE,19,(2,))
    for x in (38,134):
        column(d,x,192,147,11)
    molding(d,11,41,150,7,STONE)
    rect(d,16,30,140,11,STONE[2])
    for x in range(18,155,7):
        if 93 < x < 107: continue
        rect(d,x,33,3,6,STONE[4]); rect(d,x+3,33,1,7,STONE[1])
    molding(d,6,24,160,7,STONE,4); molding(d,11,20,149,4,STONE)
    for x in (18,39,64,117,145):
        rect(d,x,29,5,1,STONE[2]); rect(d,x+1,27,2,1,STONE[3])
    courses(d,23,8,125,12,22,7,STONE,18)
    shape(d,[(26,9),(31,6),(46,6),(46,3),(68,3),(70,1),(98,1),(98,3),(112,3),(117,7),(137,7),(141,9)],STONE[4])
    stroke(d,[(29,7),(45,7),(47,4),(67,4),(71,1),(98,1)],STONE[5])
    for x in (31,46,61,103,119,135):
        oval(d,x-1,10,3,3,STONE[2])
        stroke(d,[(x,13),(x-1,16),(x-3,18)],STONE[2],2)
        stroke(d,[(x,15),(x+2,18),(x+4,18)],STONE[2])
        stroke(d,[(x+1,13),(x+4,14),(x+6,12)],STONE[5])
    oval(d,76,5,17,15,BRONZE[1]); oval(d,78,6,14,12,BRONZE[4]); oval(d,80,8,10,8,GLAZE[1])
    stroke(d,[(81,14),(84,10),(87,10),(89,14)],BRONZE[5])
    stroke(d,[(124,9),(121,12),(124,15),(120,19)],STONE[1])
    courses(d,77,169,18,23,11,6,STONE,43)
    molding(d,74,168,24,4,BRONZE)
    return im


def bellframe():
    im=canvas(60,71); d=ImageDraw.Draw(im)
    for x in (9,50):
        courses(d,x-3,13,7,56,10,8,STONE,50+x)
        molding(d,x-6,65,13,6,STONE)
        molding(d,x-5,12,11,5,WOOD)
    molding(d,2,7,56,7,WOOD); molding(d,6,4,48,4,WOOD)
    stroke(d,[(10,27),(19,14)],WOOD[1],3); stroke(d,[(49,26),(42,15)],WOOD[1],3)
    rect(d,28,13,3,9,IRON[2]); molding(d,24,21,11,4,BRONZE)
    body=[(26,23),(33,23),(36,27),(36,33),(38,39),(42,44),(43,46),(16,46),(20,40),(22,33),(23,27)]
    shape(d,body,BRONZE[1])
    shape(d,[(27,25),(32,25),(34,28),(34,35),(37,42),(39,44),(21,44),(24,37),(25,30)],BRONZE[3])
    stroke(d,[(27,26),(26,31),(25,37)],BRONZE[5],2)
    stroke(d,[(23,39),(29,40),(36,39)],BRONZE[2])
    stroke(d,[(23,36),(24,34),(25,34)],GLAZE[2])
    stroke(d,[(33,30),(34,32),(34,35)],BRONZE[2])
    rect(d,27,24,4,1,BRONZE[5]); rect(d,30,41,5,1,BRONZE[4])
    molding(d,15,44,30,4,BRONZE); oval(d,27,47,6,5,BRONZE[1])
    stroke(d,[(30,51),(31,54),(29,57),(30,59)],WOOD[3])
    oval(d,27,57,7,6,BRONZE[4]); oval(d,29,58,3,3,BRONZE[0])
    return im


def avenue(broken):
    h=72 if broken else 132
    im=canvas(46,h); column(ImageDraw.Draw(im),23,h,h-2,9,broken=broken)
    return im


def curb():
    im=canvas(72,19); d=ImageDraw.Draw(im)
    for x in (4,62):
        molding(d,x-3,15,10,4,STONE)
        rect(d,x,3,4,12,STONE[2]); molding(d,x-2,1,8,4,STONE)
    stroke(d,[(8,6),(22,9),(32,9),(42,7)],BRONZE[1],2)
    for x,y in ((12,7),(19,8),(27,9),(36,8)):
        rect(d,x,y,3,1,BRONZE[3])
    return im


def channel():
    im=canvas(86,18); d=ImageDraw.Draw(im)
    for x,h in [(3,4),(13,6),(24,8),(35,6),(50,9),(62,8),(72,5)]:
        rect(d,x,18-h,9,h,GLAZE[1]); rect(d,x+1,18-h,5,1,GLAZE[4])
    for x,y,w in [(0,15,25),(12,12,33),(29,14,29),(52,13,34),(35,10,18),(60,9,20)]:
        shape(d,[(x,y+2),(x+4,y),(x+w//2,y-2),(x+w-6,y),(x+w,y+3),(x+w-3,17),(x+2,17)],PITCH[1])
        stroke(d,[(x+2,y+1),(x+6,y),(x+w//2,y-1)],PITCH[3])
        stroke(d,[(x+w//2,y+1),(x+w//2+3,y+4),(x+w-4,y+4)],PITCH[0])
    return im


def market(style):
    im=canvas(110,76); d=ImageDraw.Draw(im); cloth=(RED,BLUE,LINEN)[style]
    for x in (7,99):
        molding(d,x-1,14,4,62,WOOD,2)
        for yy in (24,27,61):
            rect(d,x-2,yy,5,1,LINEN[2])
    stroke(d,[(8,22),(18,35),(27,20)],WOOD[1],2)
    stroke(d,[(98,21),(90,34),(84,23)],WOOD[1],2)
    for x in range(6,98,13):
        drop=round(6*math.sin(math.pi*(x-2)/102))
        pts=[(x,7+drop),(x+12,8+drop),(x+15,23+drop),(x+11,27+drop),(x+5,28+drop),(x,25+drop)]
        shape(d,pts,cloth[2 if (x//13)%3 else 1])
        shape(d,[(x+2,9+drop),(x+5,10+drop),(x+9,22+drop),(x+7,23+drop)],cloth[3 if (x//13)%3 else 2])
        stroke(d,[pts[1],(x+11,16+drop),pts[3]],cloth[1])
        stroke(d,[(x+2,23+drop),(x+6,25+drop),(x+11,24+drop)],cloth[3])
        if style!=2: d.point((x+7,26+drop),fill=BRONZE[3])
    stroke(d,[(3,9),(25,11),(49,15),(68,15),(91,10),(104,6)],WOOD[0],2)
    for x in (6,99):
        rect(d,x-1,3,3,8,WOOD[3]); oval(d,x-2,2,5,3,BRONZE[3])
    molding(d,57,52,40,4,WOOD,2)
    for x in (61,90): rect(d,x,56,3,20,WOOD[1])
    if style==0:
        for x,b,s in [(66,52,.78),(78,52,.96),(90,52,.65),(43,75,1.17)]:
            amphora(d,x,b,s)
        amphora(d,53,75,.71,GLAZE)
    elif style==1:
        for x,r in [(65,BLUE),(76,RED),(88,LINEN)]:
            molding(d,x-5,47,10,5,r,2); oval(d,x-5,46,4,6,r[3]); rect(d,x-4,48,2,2,r[1])
        sash(d,34,31,13,26,RED); sash(d,47,30,9,17,LINEN)
        stroke(d,[(29,32),(58,30)],WOOD[2])
        amphora(d,50,75,.72,CLAY)
    else:
        for x in (64,79):
            shape(d,[(x-5,52),(x-6,46),(x-3,42),(x+3,41),(x+6,46),(x+5,52)],LINEN[2])
            rect(d,x-3,42,6,2,WOOD[4]); stroke(d,[(x-3,45),(x-4,49)],LINEN[3])
        for x in (43,52): amphora(d,x,75,.64,CLAY)
    return im


def reservoir(variant):
    # One 46-tile bay. Its crown meets the excavated vault at tile Y337.
    w,h=368,264
    im=canvas(w,h); d=ImageDraw.Draw(im); rng=random.Random(492+variant)
    wall=("#1c2933","#2a3942","#35454c","#39494f","#405055","#49595a","#596666")
    courses(d,0,0,w,h,31,13,wall,281+variant)
    for x,y in ((46,110),(219,84),(319,160),(179,193)):
        stroke(d,[(x,y),(x+3,y+4),(x+1,y+7),(x+5,y+10),(x+3,y+14)],wall[1])
    for row in range(3):
        for k in range(-1,47):
            x=k*8+(row%2)*4; y=192+row*8
            if rng.random()>.54+.34*math.sin(.045*x+variant+row*.35): continue
            tone=rng.choice((1,2,2,3))
            rect(d,x+1,y,7,7,GLAZE[tone]); rect(d,x+1,y,4,1,GLAZE[tone+1])
            if rng.randrange(7)==0:
                stroke(d,[(x+4,y),(x+3,y+2),(x+5,y+4)],COOL[2])
    for x in range(22,w-10,37):
        y=214+rng.randrange(-2,3)
        stroke(d,[(x,y),(x+9,y),(x+11,y+1),(x+18,y+1)],COOL[3])
        stroke(d,[(x+6,y+1),(x+6,y+5),(x+8,y+7)],GLAZE[1])
    # Blind niches and the small louvred vent use the same voussoirs.
    for cx, floor, rx, ry, shaft in ((81+variant*14,260,19,17,43),(255-variant*22,259,24,20,54)):
        base=floor-shaft
        oval(d,cx-rx,base-ry,2*rx+1,2*ry+1,COOL[0])
        rect(d,cx-rx,base,rx*2+1,shaft,COOL[0])
        arch(d,cx,base,rx+3,ry+3,4,COOL,13)
        for sx in (cx-rx-2,cx+rx-1): molding(d,sx,base,4,shaft,COOL,2)
        molding(d,cx-rx-3,floor-3,2*rx+7,4,COOL,2)
    cx=174+variant*38; cy=64
    oval(d,cx-13,cy-13,27,27,COOL[0]); rect(d,cx-13,cy,27,13,COOL[0])
    arch(d,cx,cy,15,15,4,COOL,11)
    for y in (cy-4,cy+1,cy+6):
        stroke(d,[(cx-9,y+1),(cx+9,y-1)],GLAZE[3],2)
        stroke(d,[(cx-6,y),(cx+8,y-1)],GLAZE[4])
    molding(d,cx-16,cy+11,33,4,COOL)
    for xx in range(19,w-15,40):
        molding(d,xx,218,35,5,GLAZE,2)
        rect(d,xx+4,217,3,7,IRON[2]); rect(d,xx+5,217,1,2,BRONZE[4])
    for xx in (0,w):
        courses(d,xx-9,71,18,187,19,16,COOL,191+variant)
        for y in (76,153,242):
            molding(d,xx-13,y,26,5,COOL)
        molding(d,xx-16,254,32,10,COOL)
    arch(d,w//2,75,184,75,10,COOL,37)
    arch(d,w//2,75,174,65,3,COOL,31)
    # Remove the spandrel above the arch. The real sandstone vault supplies its silhouette.
    for xx in range(w):
        top=round(75-75*math.sqrt(max(0,1-((xx-w/2)/(w/2))**2)))
        if top>0: rect(d,xx,0,1,top,CLEAR)
    return im


def shelter():
    im=canvas(116,59); d=ImageDraw.Draw(im)
    for x,y in ((4,22),(48,13)):
        rect(d,x,y,3,59-y,WOOD[1]); rect(d,x+2,y+2,1,55-y,WOOD[3])
    stroke(d,[(5,22),(23,22),(49,14)],LINEN[3])
    pts=[(7,23),(47,15),(49,34),(46,39),(40,37),(36,42),(31,40),(25,44),(20,40),(14,41),(9,37)]
    shape(d,pts,LINEN[1])
    for x,y in [(13,23),(23,21),(34,19),(43,17)]:
        stroke(d,[(x,y),(x+2,y+8),(x+2,y+14)],LINEN[2],2)
    stroke(d,[(7,23),(24,21),(46,16)],LINEN[3])
    molding(d,57,37,49,4,WOOD,2)
    for x in (60,99):
        stroke(d,[(x,42),(x,49),(x+6,42)],WOOD[1],2)
    for x in (63,79):
        rect(d,x,32,5,5,COOL[4]); rect(d,x,32,5,1,LINEN[4])
        stroke(d,[(x+5,33),(x+7,33),(x+7,35),(x+5,35)],COOL[3])
    amphora(d,94,37,.62)
    for x,y,w in ((14,54,25),(42,55,22),(68,53,24)):
        molding(d,x,y,w,5,LINEN,2); oval(d,x,y,6,5,LINEN[3]); rect(d,x+2,y+2,3,1,LINEN[0])
        rect(d,x+w-6,y,2,5,WOOD[1])
    amphora(d,103,58,.68,GLAZE)
    return im


def bracket_lamp():
    im=canvas(23,34); d=ImageDraw.Draw(im)
    rect(d,2,3,3,13,IRON[2]); stroke(d,[(4,13),(13,4),(15,4)],BRONZE[2],2)
    molding(d,2,2,16,3,WOOD,2); rect(d,14,5,2,14,IRON[3])
    lamp(d,15,33)
    return im


def winding_gear(released):
    im=canvas(91,25); d=ImageDraw.Draw(im)
    stroke(d,[(6,24),(6,18),(18,6),(57,6)],IRON[0],3)
    for k in range(9,55,5):
        x=k; y=max(6,17-(x-7))
        stroke(d,[(x,y),(x+1,y-1),(x+3,y-1)],IRON[4])
    oval(d,8,6,15,15,IRON[0]); oval(d,10,8,11,11,BRONZE[3]); oval(d,12,10,7,7,IRON[1])
    rect(d,15,11,1,5,BRONZE[4]); rect(d,13,13,5,1,BRONZE[4])
    molding(d,54,7,34,15,IRON,2); rect(d,58,12,26,6,IRON[0])
    offset=10 if released else 0
    stroke(d,[(71+offset,16),(63+offset,16),(58+offset,11),(54+offset,11)],BRONZE[2],3)
    stroke(d,[(71+offset,15),(63+offset,15),(58+offset,10),(54+offset,10)],BRONZE[5])
    oval(d,68+offset,13,6,6,BRONZE[4]); rect(d,70+offset,13,2,1,BRONZE[6])
    return im


def shutter(raised):
    height=17 if raised else 144
    im=canvas(24,height); d=ImageDraw.Draw(im)
    for x in range(0,24,5):
        rect(d,x,0,5,height,IRON[1])
        rect(d,x+1,0,2,height,IRON[3]); rect(d,x+3,0,1,height,IRON[2])
    for y in ([0,5,10,14] if raised else [1,22,63,106,139]):
        molding(d,0,y,24,min(4,height-y),BRONZE,2)
        for x in (2,20): rect(d,x,y+1,2,1,BRONZE[5])
    if not raised:
        for y in (33,82,120):
            stroke(d,[(8,y),(10,y+2),(9,y+5)],IRON[1])
    return im


def hatch_plates():
    im=canvas(56,8); d=ImageDraw.Draw(im)
    rect(d,0,0,56,8,IRON[0]); molding(d,0,0,56,8,IRON,2)
    for x in (7,25,43):
        shape(d,[(x,5),(x+3,1),(x+8,1),(x+6,5)],BRONZE[3])
        stroke(d,[(x+1,4),(x+3,1),(x+7,1)],BRONZE[5])
    rect(d,5,7,46,1,BRONZE[4]); return im


def hatch_upright():
    im=canvas(19,45); d=ImageDraw.Draw(im)
    pts=[(9,43),(2,6),(3,2),(7,1),(10,4),(17,39),(16,44)]
    shape(d,pts,IRON[1]); stroke(d,pts[:5],IRON[4],2)
    for x,y in ((4,9),(6,19),(8,29)):
        stroke(d,[(x,y),(x+5,y-2),(x+7,y+1)],BRONZE[4],2)
    molding(d,8,40,11,5,BRONZE,3)
    return im


def counter(fixed):
    im=canvas(32,97); d=ImageDraw.Draw(im)
    molding(d,1,1,29,6,WOOD,2)
    for x in (6,25): rect(d,x,7,2,87,IRON[1])
    oval(d,9,5,14,14,IRON[0]); oval(d,11,7,10,10,BRONZE[3]); oval(d,14,10,4,4,IRON[0])
    top=52 if fixed else 25
    rect(d,14,14,3,top-14,IRON[1])
    for y in range(15,top-1,4): rect(d,15,y,2,2,IRON[4])
    shape(d,[(8,top+3),(12,top),(20,top),(24,top+3),(24,top+21),(8,top+21)],IRON[2])
    for j in range(3):
        molding(d,6,top+3+j*6,21,6,IRON,2)
        rect(d,9,top+5+j*6,2,2,BRONZE[3])
    molding(d,3,89,27,8,WOOD,2); return im


def lift_deck(fixed):
    # The east half sits one physical tile higher before the repair.
    im=canvas(80,16); d=ImageDraw.Draw(im)
    for x in range(80):
        y=0 if not fixed and 32<=x<64 else 8
        rect(d,x,y,1,16-y,WOOD[1]); rect(d,x,y,1,1,BRONZE[5]); rect(d,x,y+2,1,1,WOOD[3])
        if x%9 in (1,2): rect(d,x,y+3,1,2,IRON[4])
        if x%8==0: rect(d,x,y+4,1,12-y,IRON[1])
    if not fixed: stroke(d,[(30,10),(33,7),(35,7),(38,4)],BRONZE[2],2)
    return im


def fittings():
    # Each cell covers exactly one 16 x 16 world-pixel click target.
    im=canvas(8*9,16); d=ImageDraw.Draw(im)
    for row in range(2):
        y=row*8; warm=BRONZE if row==0 else (GLAZE[0],GLAZE[1],GLAZE[2],GLAZE[3],GLAZE[4],GLAZE[5],LINEN[4])
        for i in range(9):
            x=i*8
            if i in (0,5,6):
                oval(d,x,y,8,8,BRONZE[0]); oval(d,x+1,y+1,6,6,warm[4]); oval(d,x+2,y+2,4,4,IRON[0])
                rect(d,x+3,y+1,2,1,BRONZE[6]); rect(d,x+3,y+5,2,1,warm[3])
            elif i in (1,8):
                rect(d,x+3,y,2,3,WOOD[2]); oval(d,x+1,y+2,6,5,warm[2]); oval(d,x+2,y+2,4,3,warm[5])
                rect(d,x+2,y+4,3,2,IRON[1]); rect(d,x+3,y+6,2,1,BRONZE[4])
            elif i==7:
                shape(d,[(x,y+1),(x+7,y+1),(x+5,y+4),(x+4,y+4),(x+4,y+6),(x+6,y+7),(x+1,y+7),(x+3,y+5),(x+2,y+4)],BRONZE[3])
                rect(d,x+1,y+1,6,1,BRONZE[6]); rect(d,x+2,y+2,3,1,warm[3])
            else:
                molding(d,x,y+2,8,6,IRON,2); rect(d,x+1,y+4,6,2,IRON[0])
                pts=[(x+1,y+5),(x+3,y+5),(x+5,y+2)] if not row else [(x+3,y+5),(x+5,y+5),(x+6,y+3)]
                stroke(d,pts,warm[4],2); d.point(pts[-1],fill=BRONZE[6])
    return im


def bearer(d, x, foot, coat, wrap, side, phase):
    def p(a,b): return (x+side*a,foot+b)
    def trip(seq,c,w=1): stroke(d,[p(a,b) for a,b in seq],c,w)
    def polygon(seq,c): shape(d,[p(a,b) for a,b in seq],c)
    lead,back=((1,-2),(3,-4),(-1,1),(-3,3))[phase]
    for off,step,c in ((-2,back,WOOD[0]),(1,lead,WOOD[1])):
        trip([(off,-8),(off+step,-4),(off+step,-2),(off+step+1,-1)],c,3)
        trip([(off+step-1,-1),(off+step+2,-1)],WOOD[0],2)
    polygon([(-5,-18),(-1,-19),(3,-16),(4,-12),(2,-7),(-2,-6),(-6,-8)],coat[1])
    polygon([(-3,-17),(0,-18),(2,-15),(0,-10),(-3,-9)],coat[2])
    trip([(-5,-9),(-1,-8),(2,-9)],wrap[3])
    polygon([(-3,-23),(2,-23),(4,-20),(3,-17),(0,-17),(-2,-19)],SKIN[2])
    trip([(1,-21),(3,-21),(3,-19)],SKIN[4])
    polygon([(-5,-21),(-4,-24),(-1,-25),(3,-24),(5,-22),(2,-22),(-2,-22),(-3,-19),(-5,-18)],wrap[2])
    trip([(-3,-24),(0,-24),(3,-23)],wrap[4])
    trip([(-1,-16),(2,-13),(4,-11),(7,-11)],coat[3],2)
    trip([(5,-11),(8,-11)],SKIN[3],2)


def convoy(phase):
    im=canvas(62,28); d=ImageDraw.Draw(im)
    bearer(d,12,28,CLAY,LINEN,1,phase)
    bearer(d,50,28,GLAZE,BLUE,-1,(phase+2)%4 if phase else 0)
    molding(d,17,17,29,3,WOOD,2)
    shape(d,[(19,17),(20,13),(23,11),(27,11),(29,13),(33,12),(39,14),(43,16),(43,18),(21,18)],LINEN[2])
    oval(d,20,11,7,5,SKIN[2]); rect(d,21,12,4,1,SKIN[4]); rect(d,20,11,3,2,WOOD[0])
    shape(d,[(27,13),(31,12),(36,13),(42,16),(41,18),(28,17)],GLAZE[3])
    stroke(d,[(28,13),(32,13),(35,14)],GLAZE[5]); rect(d,38,16,2,1,LINEN[3])
    return im


def attendant():
    im=canvas(30,29); d=ImageDraw.Draw(im)
    bearer(d,9,29,BLUE,LINEN,1,0)
    amphora(d,22,27,.71,BRONZE)
    rect(d,22,15,2,2,BRONZE[0])
    return im


def waystone():
    im=canvas(33,65); d=ImageDraw.Draw(im)
    courses(d,4,56,26,9,13,5,STONE,56)
    pts=[(7,55),(7,12),(12,5),(18,1),(23,7),(25,16),(25,55)]
    shape(d,pts,STONE[2]); stroke(d,pts[1:5],STONE[5])
    shape(d,[(11,54),(11,15),(16,9),(18,6),(21,12),(21,54)],STONE[3])
    oval(d,11,18,10,10,BRONZE[2]); oval(d,13,20,6,6,BRONZE[4])
    for x,y in ((12,14),(20,14),(24,21),(8,21),(11,29),(22,29)):
        rect(d,x,y,2,2,BRONZE[3])
    stroke(d,[(16,28),(16,39),(20,43),(20,55)],BRONZE[4],2)
    stroke(d,[(16,38),(12,41),(8,41)],GLAZE[1],2)
    for y,w in ((45,5),(49,7),(53,4)): rect(d,10,y,w,1,STONE[2])
    molding(d,3,55,27,4,STONE); return im


def door(prison):
    w,h=(87,115) if prison else (111,116)
    im=canvas(w,h); d=ImageDraw.Draw(im); cx=w//2
    r=COOL if prison else STONE; rx=cx-11; ry=36; spring=43
    oval(d,cx-rx,spring-ry,2*rx+1,2*ry+1,COOL[0] if prison else "#485958")
    rect(d,cx-rx,spring,2*rx+1,h-spring,COOL[0] if prison else "#485958")
    arch(d,cx,spring,rx-4,ry-4,4,IRON if prison else GLAZE,17)
    arch(d,cx,spring,rx+2,ry+3,8,r,19)
    for side in (-1,1):
        x=cx+side*(rx-1)
        column(d,x,h,h-spring+3,4,r)
    if prison:
        for yy in (37,49,75,87,98):
            for xx in range(cx-rx+8+(yy%3)*3,cx+rx-9,12):
                rect(d,xx,yy,8,1,COOL[1])
        rect(d,cx-5,41,10,17,COOL[1]); rect(d,cx-4,42,8,14,GLAZE[1])
        for xx in (cx-2,cx+2): rect(d,xx,41,2,17,IRON[0])
        for x in range(cx-21,cx+24,8):
            rect(d,x,44,3,60,IRON[1]); rect(d,x+2,45,1,59,IRON[3])
        molding(d,cx-24,61,49,4,IRON,2); molding(d,cx-24,93,49,4,IRON,2)
        for x in (cx-14,cx,cx+14): rect(d,x,62,2,1,BRONZE[3])
        stroke(d,[(cx-21,70),(cx-9,74),(cx+3,76),(cx+20,72)],IRON[2],2)
        molding(d,cx-3,73,8,9,BRONZE,2); rect(d,cx,76,2,4,IRON[0])
        molding(d,cx-26,h-6,53,6,IRON,2)
    else:
        shadow=("#303e47","#3e4d50","#52605e","#63736a","#7b8979","#9b9f85")
        for distance in (2,1,0):
            ox=cx+distance*4; base=50+distance*4; radius=rx-11-distance*9
            arch(d,ox,base,radius,25-distance*5,3,shadow,13)
            for xx in (ox-radius,ox+radius-2):
                rect(d,xx,base,3,43-distance*8,shadow[2]); rect(d,xx+2,base+1,1,39-distance*8,shadow[3])
        shape(d,[(cx-34,105),(cx+8,76),(cx+20,76),(cx+39,105)],shadow[3])
        for yy in (80,84,90,98,104):
            half=round((yy-76)*.72)
            stroke(d,[(cx+12-half,yy),(cx+18+half//2,yy)],shadow[4])
        stroke(d,[(cx-34,105),(cx+8,76)],GLAZE[4])
        for edge in (cx-rx+7,cx+rx-8): rect(d,edge,43,2,61,GLAZE[4])
        for y in (52,67,81):
            stroke(d,[(cx-rx+13,y),(cx-rx+14,y+5),(cx-rx+11,y+8)],GLAZE[2])
        for k in range(4):
            inset=8-2*k
            molding(d,8+inset,h-12+3*k,w-16-2*inset,3,STONE,2+k%2)
    return im


def chalice():
    im=canvas(57,48); d=ImageDraw.Draw(im)
    courses(d,6,38,45,10,18,5,STONE,207); molding(d,3,45,51,3,STONE)
    molding(d,7,35,43,5,STONE,4)
    shape(d,[(17,34),(22,31),(25,29),(25,20),(22,18),(34,18),(31,21),(31,29),(35,32),(39,34)],BRONZE[2])
    rect(d,27,19,3,12,BRONZE[4]); molding(d,17,32,24,3,BRONZE)
    shape(d,[(9,9),(48,9),(46,14),(40,19),(34,21),(23,21),(17,18),(12,15)],BRONZE[2])
    shape(d,[(13,11),(43,11),(40,15),(33,18),(23,18),(16,15)],BRONZE[3])
    for x in (18,23,30,36): stroke(d,[(x,12),(x+2,15)],BRONZE[5])
    for x,sgn in ((9,-1),(47,1)):
        stroke(d,[(x,10),(x+3*sgn,7),(x+6*sgn,8),(x+5*sgn,13),(x+sgn,15)],BRONZE[4],2)
    oval(d,8,6,41,7,BRONZE[5]); oval(d,11,7,35,4,BRONZE[1])
    rect(d,19,8,19,1,GLAZE[3]); return im


def dome():
    im=canvas(520,163); d=ImageDraw.Draw(im)
    # The broken rib is on the same (east) shoulder as the far silhouette.
    arch(d,259,149,241,143,13,BRONZE,49,range(29,34))
    for x in (59,112,408,459):
        y=round(149-130*math.sqrt(max(0,1-((x-259)/231)**2)))
        stroke(d,[(x,y),(x+(5 if x<259 else -5),y+14)],BRONZE[1],3)
    for x,w in ((14,237),(256,99),(365,140)):
        molding(d,x,147,w,6,BRONZE,3); molding(d,x+2,154,w-4,6,STONE,2)
    return im


def storefront_back():
    im=canvas(154,67); d=ImageDraw.Draw(im)
    courses(d,3,35,146,32,22,9,STONE,77)
    molding(d,0,31,153,6,STONE,3)
    for x in (13,56,99):
        oval(d,x,38,28,29,STONE[1]); rect(d,x,52,28,15,STONE[1])
        arch(d,x+14,51,17,16,4,STONE,11)
        rect(d,x+3,52,4,15,STONE[0]); rect(d,x+9,55,1,12,STONE[2])
    for x in (11,33,56,76,99):
        y=24 if x<70 else 28
        molding(d,x,y,21,32-y,STONE,2)
    shape(d,[(19,24),(19,19),(31,19),(35,16),(50,16),(50,24)],STONE[3])
    return im


def terraces(near):
    w,h=800,99 if near else 113
    im=canvas(w,h); d=ImageDraw.Draw(im); rng=random.Random(144 if near else 217)
    colors=(("#665868","#786573","#8e7378","#a27d78","#b58d81") if near else
            ("#8a7180","#a18187","#b18e8c","#bc9791","#cba499"))
    ridge=[]
    for x in range(w+1):
        y=round(38+8*math.sin(2*math.pi*x/w*3)+5*math.sin(2*math.pi*x/w*7))
        ridge.append((x,y))
    shape(d,ridge+[(w,h),(0,h)],colors[1])
    for cx,span,step in ((49,80,14),(184,118,12),(351,94,13),(498,132,15),(691,98,12)):
        left=cx-span//2; right=cx+span//2
        for xx in range(left,right):
            yy=ridge[xx][1]+14
            rect(d,xx,yy,1,7,colors[1]); rect(d,xx,yy,1,1,colors[2])
            if (xx-left)%19 in (3,4): rect(d,xx,yy+2,1,5,colors[0])
        for row in (0,1):
            x=cx-span//2+row*3
            while x<cx+span//2:
                ww=rng.randint(step-3,step+4)
                base=ridge[x][1]+row*11+4; hh=rng.randint(6,13); y=base-hh
                rect(d,x,y,ww,hh,colors[2]); rect(d,x+ww-3,y,3,hh,colors[1])
                shape(d,[(x-2,y+1),(x+2,y-3),(x+ww-5,y-4),(x+ww+1,y+1)],colors[3])
                rect(d,x+2,y-3,max(2,ww-7),1,colors[4])
                for rx in range(x+3,x+ww-3,5): rect(d,rx,base-4,2,3,colors[0])
                x+=ww+rng.randrange(1,4)
    if near:
        for n in range(20):
            if n in (5,6,14): continue
            x=n*40; y=53+round(3*math.sin(math.tau*n/20))
            molding(d,x,y,40,4,colors,2)
            rect(d,x+1,y+4,4,24,colors[1]); rect(d,x+36,y+4,4,24,colors[1])
            arch(d,x+20,y+21,18,17,4,colors,11)
        for x in range(w):
            yy=round(80+6*math.sin(math.tau*x/w*5))
            rect(d,x,yy,1,h-yy,colors[0])
    return im


def far_court():
    im=canvas(162,85); d=ImageDraw.Draw(im)
    silhouette=("#69566b","#785e71","#8d6d78","#ac8281","#c79a89","#deb08e")
    shape(d,[(0,84),(14,75),(29,71),(42,61),(55,57),(60,48),(97,48),(107,57),(124,63),(136,73),(161,84)],silhouette[2])
    for x,y,w in [(42,65,36),(52,58,45),(58,52,42),(94,60,20)]: molding(d,x,y,w,3,silhouette,2)
    for x in range(62,102,8):
        rect(d,x,27,3,22,silhouette[0]); rect(d,x+2,28,1,19,silhouette[2])
    molding(d,54,47,56,4,silhouette,2); molding(d,57,24,49,4,silhouette,2)
    arch(d,81,24,24,17,3,silhouette,21,(13,14,15))
    hill=canvas(312,145); a=ImageDraw.Draw(hill)
    shape(a,[(0,141),(19,131),(39,128),(54,116),(80,111),(104,94),(126,80),(145,76),
             (170,73),(190,88),(215,99),(240,113),(266,118),(281,130),(311,142),(311,144),(0,144)],silhouette[2])
    for cx,y,ww in ((101,99,61),(132,89,46),(81,109,47),(186,95,29),(205,107,42),(246,121,24)):
        molding(a,cx,y,ww,3,silhouette,2)
    hill.alpha_composite(im,(75,0))
    for pts in [[(62,126),(88,109),(100,109),(85,116),(78,123)],[(108,94),(122,83),(141,82),(128,87)],
                [(178,78),(193,82),(202,91),(195,89)],[(200,96),(214,99),(227,109),(218,108)],
                [(225,112),(253,117),(264,124),(251,122)]]:
        shape(a,pts,"#967681")
    for x,y,n in ((90,109,3),(121,95,3),(154,84,2),(195,99,3),(219,110,2)):
        for k in range(n):
            xx=x+k*7; yy=y+(k%2)
            rect(a,xx,yy-4,6,4,silhouette[3]);rect(a,xx+3,yy-2,1,2,silhouette[1])
            stroke(a,[(xx-1,yy-4),(xx+2,yy-6),(xx+6,yy-4)],silhouette[2])
    for x,y in ((90,110),(113,100),(123,98),(184,96),(202,103),(246,119)):
        rect(a,x,y-6,9,6,silhouette[3]);shape(a,[(x-1,y-6),(x+2,y-9),(x+9,y-7),(x+10,y-5)],silhouette[2])
        rect(a,x+3,y-3,2,3,silhouette[1])
    return hill


def gallery():
    im=canvas(136,34); d=ImageDraw.Draw(im)
    for x in (5,47,92,130):
        rect(d,x,3,2,14,IRON[2]);rect(d,x,3,1,4,IRON[4])
        oval(d,x-1,1,4,3,BRONZE[2])
    for a,b in ((6,47),(48,92),(93,130)):
        stroke(d,[(a,5),((a+b)//2,8),(b,5)],IRON[3])
    molding(d,0,17,136,5,IRON,3)
    for x in (7,51,95):
        stroke(d,[(x,22),(x,32),(x+15,22)],IRON[1],3)
        stroke(d,[(x+2,30),(x+12,23)],BRONZE[2])
        rect(d,x-2,23,3,2,BRONZE[4])
    for x in range(3,135,17): rect(d,x,18,2,1,BRONZE[4])
    return im


def viaduct():
    w,h=96,122; im=canvas(w,h);d=ImageDraw.Draw(im)
    palette=("#463f4c","#62545b","#837171","#968079","#ad9686","#c7ac90","#ddbf9d")
    for cx in (0,96):
        courses(d,cx-9,38,18,84,17,10,palette,83)
        molding(d,cx-12,35,24,5,palette)
    arch(d,48,43,48,35,7,palette,19)
    for x in range(w):
        crown=round(43-35*math.sqrt(max(0,1-((x-48)/48)**2)))
        rect(d,x,5,1,max(0,crown-5),palette[2])
    for x in range(4,w,12):
        if x in (40,52): continue
        rect(d,x,10,3,1,palette[3])
    molding(d,0,0,w,7,palette,3)
    for x in (12,25,76,88):
        rect(d,x,7,5,2,GLAZE[2]);rect(d,x,7,3,1,GLAZE[4])
    return im


def bluff():
    w,h=192,64; im=canvas(w,h);d=ImageDraw.Draw(im);rng=random.Random(153)
    pal=("#292833","#33313c","#413b46","#4e454c","#5f5154","#786362")
    rect(d,0,0,w,h,pal[0])
    for row,y in enumerate(range(0,h,8)):
        ix=-15 if row%2 else -3
        while ix<w:
            ww=rng.randint(16,41); hh=rng.randint(5,9); size=3 if y<20 else 2 if y<44 else 1
            pts=[(ix,y+4),(ix+4,y+1),(ix+ww//2,y),(ix+ww-4,y+2),(ix+ww,y+5),
                 (ix+ww-6,y+hh),(ix+5,y+hh+1)]
            shape(d,pts,pal[rng.choice((size,size,max(1,size-1)))])
            if rng.random()>.38: stroke(d,pts[:3],pal[min(5,size+1)])
            ix+=ww-1
    # The section recedes into unlit natural rock over the lowest three courses.
    for y in range(39,h):
        t=(y-39)/(h-39)
        for x in range(w):
            r,g,b,_=im.getpixel((x,y))
            ramp=round(t*8)/8
            im.putpixel((x,y),(round(r*(1-.77*ramp)),round(g*(1-.77*ramp)),round(b*(1-.72*ramp)),255))
    return im


def well_rim():
    im=canvas(104,25);d=ImageDraw.Draw(im)
    for x,width in ((0,24),(80,24)):
        courses(d,x+1,18,width-2,7,11,4,COOL,46+x)
        molding(d,x,16,width,4,BRONZE,2)
        for k in range(x+3,x+width-1,7): rect(d,k,17,2,1,BRONZE[5])
    for x in (16,82):
        molding(d,x,7,4,10,IRON,2); oval(d,x-1,4,7,7,BRONZE[2])
        oval(d,x+1,6,3,3,BRONZE[4]);rect(d,x+1,8,2,1,IRON[0])
    stroke(d,[(8,13),(13,13),(18,9),(21,9)],BRONZE[5],2)
    return im


def enginehouse():
    im=canvas(344,224);d=ImageDraw.Draw(im)
    wall=("#23303a","#2d3c46","#384b52","#40535a","#4a5c60","#5b6969")
    courses(d,0,0,344,224,27,13,wall,454)
    for x in (5,95,176,265,337):
        courses(d,x-5,0,10,224,13,15,COOL,81+x)
        for y in (6,69,150,210): molding(d,x-7,y,14,5,COOL)
    for x in (23,107,193,276):
        for a,b in [(x,0),(x+54,0)]:
            stroke(d,[(a,b+1),(x+27,b+30)],WOOD[1],3)
        molding(d,x-5,28,75,7,WOOD,2)
    for y in (44,48): rect(d,12,y,317,2,IRON[2])
    for x in range(22,330,29): molding(d,x,43,4,10,BRONZE,2)
    # Cast flywheel, five spokes, iron tyre and square bearing cap.
    for cx,cy,rad in ((211,83,24),(249,78,13)):
        for i in range(12):
            a=math.tau*i/12; xx=round(cx+rad*math.cos(a)); yy=round(cy+rad*math.sin(a))
            rect(d,xx-2,yy-2,4,4,IRON[2])
        oval(d,cx-rad,cy-rad,2*rad+1,2*rad+1,IRON[3]);oval(d,cx-rad+3,cy-rad+3,2*rad-5,2*rad-5,wall[1])
        for i in range(5):
            a=math.tau*i/5
            stroke(d,[(cx,cy),(round(cx+(rad-2)*math.cos(a)),round(cy+(rad-2)*math.sin(a)))],BRONZE[2],3)
        oval(d,cx-5,cy-5,11,11,IRON[2]);molding(d,cx-3,cy-3,7,7,BRONZE,2)
    for x in (124,220):
        molding(d,x,178,42,5,WOOD,2)
        for k in range(4):molding(d,x+k*8,173-k%2*3,7,5,IRON,2)
    return im


def court_frieze():
    im=canvas(226,63);d=ImageDraw.Draw(im)
    wall=("#554d56","#6b5e65","#837373","#9a8480","#b09888","#c6ac94","#dac0a1")
    courses(d,2,13,222,50,32,10,wall,1544)
    molding(d,0,11,226,4,wall);molding(d,4,7,219,4,wall,4)
    for x in range(8,215,12):
        stroke(d,[(x,20),(x,16),(x+8,16),(x+8,20),(x+4,20),(x+4,18)],wall[2])
    for x,y in ((17,38),(35,36),(56,38),(151,38),(172,36),(192,38)):
        oval(d,x,y-7,4,4,wall[4]);stroke(d,[(x+1,y-3),(x-1,y+3),(x-4,y+7)],wall[2],2)
        stroke(d,[(x,y+1),(x+3,y+6),(x+6,y+6)],wall[2],2)
        stroke(d,[(x+1,y-2),(x+5,y),(x+8,y-4)],wall[5])
        oval(d,x+7,y-6,4,3,wall[2])
    for x in (89,108):
        oval(d,x-5,41,11,11,BRONZE[2]);oval(d,x-3,43,7,7,wall[3])
        for dx,dy in ((0,-3),(3,1),(-3,2)):stroke(d,[(x,46),(x+dx,46+dy)],BRONZE[2])
    shape(d,[(82,33),(94,37),(109,36),(116,31),(114,40),(106,44),(89,43)],wall[2])
    stroke(d,[(84,34),(95,38),(108,37),(116,32)],wall[5])
    for x in (117,128):
        shape(d,[(x,38),(x+3,33),(x+11,33),(x+14,27),(x+17,26),(x+20,29),(x+17,31),(x+15,36),(x+11,40),(x+4,39)],wall[2])
        stroke(d,[(x+4,38),(x+1,42),(x-1,44)],wall[4],2)
        stroke(d,[(x+12,38),(x+16,41),(x+18,40)],wall[4],2)
    for x in (10,64,161,206):
        stroke(d,[(x,51),(x+4,53),(x+2,56),(x+7,59)],wall[1])
    molding(d,2,57,222,6,wall,3)
    return im


def high_clouds():
    im=canvas(620,64); d=ImageDraw.Draw(im)
    c=("#a58691","#b79396","#c79c99")
    for x,y,w in ((15,35,64),(55,27,93),(111,34,57),(246,48,82),(272,44,104),(440,26,76),(502,18,83)):
        pts=[(x,y+3),(x+9,y+1),(x+w//3,y),(x+w//2,y-3),(x+w//2+7,y-2),(x+3*w//4,y-1),(x+w-5,y+2),(x+w,y+3)]
        shape(d,pts,c[0]);stroke(d,[(x+8,y+3),(x+w//3,y+3),(x+w//2,y+2),(x+3*w//4,y+2)],c[1])
    return im


def lamplight():
    # Additive illumination. Transparent space contributes no light; the wick,
    # metal and stone silhouettes live in their own binary-alpha sprites.
    im=canvas(128,94)
    for y in range(im.height):
        for x in range(im.width):
            radius=((x-64)/64)**2+((y-42)/50)**2
            level=round(30*max(0,1-radius)**2.5)
            if level:
                im.putpixel((x,y),(round(level*1.72),round(level*.93),round(level*.33),255))
    return im


def stack(frames):
    width,height=frames[0].size
    im=canvas(width,height*len(frames))
    for k,frame in enumerate(frames):
        if frame.size!=(width,height): raise ValueError("frames differ in size")
        im.paste(frame,(0,k*height))
    return im


def shaft():
    im=canvas(80,96); d=ImageDraw.Draw(im)
    courses(d,0,0,80,96,17,12,("#26323d","#31404a","#3c4c54","#43545a","#4a5b60","#536463"),27)
    for x in (5,68):
        rect(d,x,0,5,96,IRON[1]); rect(d,x+1,0,1,96,IRON[3])
        for y in (9,47,85):
            molding(d,x-3,y,11,5,BRONZE,2); rect(d,x-1,y+2,1,1,BRONZE[5])
    for y in (13,23,33,43):
        rect(d,25,y,27,5,COOL[0]); rect(d,26,y+4,23,1,GLAZE[2])
    stroke(d,[(14,93),(32,85),(38,85),(58,70)],IRON[1],3)
    return im


def paving(style):
    im=canvas(64,24); d=ImageDraw.Draw(im)
    ramp=COOL if style==3 else PITCH if style==1 else STONE
    courses(d,0,0,64,24,21,7,ramp if len(ramp)>5 else (*ramp,ramp[-1]),9)
    rect(d,0,0,64,1,ramp[4 if style==1 else 5])
    rect(d,0,8,64,2,ramp[1])
    if style==2:
        for x in (0,32):
            stroke(d,[(x,4),(x+8,4),(x+10,2),(x+21,2),(x+23,4),(x+31,4)],BRONZE[5])
            rect(d,x+14,3,3,1,BRONZE[3])
    if style==1:
        for x in (3,37): stroke(d,[(x,6),(x+7,6),(x+12,9),(x+19,9),(x+22,12)],GLAZE[1],2)
    return im


def wellhead():
    im=canvas(48,52); d=ImageDraw.Draw(im)
    courses(d,3,15,20,37,12,8,COOL,46); molding(d,0,12,26,5,STONE)
    for x in (5,11,17):rect(d,x,17,2,8,COOL[0])
    rect(d,17,28,3,22,BRONZE[2]); rect(d,18,29,1,20,BRONZE[4])
    # One child's shoe, at the lip of the well.
    shape(d,[(30,45),(35,45),(36,48),(41,48),(45,50),(44,51),(30,51)],WOOD[1])
    stroke(d,[(30,50),(35,50),(39,49),(43,50)],WOOD[3])
    return im


def olive():
    im=canvas(43,54); d=ImageDraw.Draw(im)
    for pts in [[(22,41),(21,24),(16,15),(13,9)],[(20,28),(28,20),(33,10)],
                [(22,34),(13,26),(8,18)],[(22,25),(23,14),(19,7)],[(24,29),(32,26),(37,19)]]:
        stroke(d,pts,WOOD[1],2)
        for k,(x,y) in enumerate(pts[1:]):
            for dx,dy in ((-4,-2),(3,-4),(2,1)):
                shape(d,[(x,y),(x+dx,y+dy),(x+dx+(-2 if dx<0 else 2),y+dy-2),(x+dx+1,y+dy-3)],GLAZE[2+k%2])
                d.point((x+dx,y+dy-2),fill=GLAZE[4])
    amphora(d,22,53,1.01)
    return im


def draw_sources():
    tall=canvas(67,277)
    column(ImageDraw.Draw(tall),33,277,276,15)
    return {
        "WestGate":gatehouse(), "BridgeBell":bellframe(), "Pillar":avenue(False),
        "BrokenPillar":avenue(True), "Parapet":curb(), "PitchChannel":channel(),
        "Market":stack([market(i) for i in range(3)]), "Arcade":storefront_back(),
        "Reservoir":stack([reservoir(i) for i in range(2)]), "Shelter":shelter(),
        "Lamp":bracket_lamp(), "Winch":stack([winding_gear(v) for v in (False,True)]),
        "Shutter":shutter(False), "RaisedShutter":shutter(True),
        "Hatch":hatch_plates(), "RaisedHatch":hatch_upright(),
        "Counterweight":stack([counter(v) for v in (False,True)]),
        "Dock":stack([lift_deck(v) for v in (False,True)]), "Fittings":fittings(),
        "Bearers":stack([convoy(i) for i in range(4)]), "WaterBearer":attendant(),
        "Waystone":waystone(), "SanctuaryDoor":door(False), "PrisonDoor":door(True),
        "Chalice":chalice(), "Diadem":dome(), "Terraces":terraces(False),
        "Aqueduct":terraces(True), "FarCourt":far_court(), "Shaft":shaft(),
        "Paving":stack([paving(i) for i in range(4)]), "Wellhead":wellhead(), "Olive":olive(), "CourtPillar":tall,
        "Gallery":gallery(), "Viaduct":viaduct(), "Bluff":bluff(), "EngineHouse":enginehouse(),
        "CourtFrieze":court_frieze(), "Clouds":high_clouds(), "LampLight":lamplight(), "WellRim":well_rim()
    }


def verify(name, source, path):
    with Image.open(path) as im:
        if im.mode!="RGBA" or im.size!=(source.width*2,source.height*2):
            raise ValueError(f"{name}: canvas or mode")
        if im.tobytes()!=source.resize(im.size, Image.Resampling.NEAREST).tobytes():
            raise ValueError(f"{name}: pixel grid or source mismatch")
        colors=im.getcolors(256)
        if not colors or any(c[3] not in (0,255) or (c[3]==0 and c!=CLEAR) for _,c in colors):
            raise ValueError(f"{name}: palette, transparent fringe or alpha")
        if not im.getbbox(): raise ValueError(f"{name}: empty texture")
        return len(colors)


def verify_frames(sources):
    strips={"Market":3,"Reservoir":2,"Winch":2,"Counterweight":2,"Dock":2,"Bearers":4,"Paving":4}
    for name,count in strips.items():
        sheet=sources[name]; height,remainder=divmod(sheet.height,count)
        frames=[sheet.crop((0,j*height,sheet.width,(j+1)*height)) for j in range(count)]
        if remainder or any(not frame.getbbox() for frame in frames) or len({f.tobytes() for f in frames})!=count:
            raise ValueError(f"{name}: incomplete or duplicate frames")
        if name=="Bearers" and len({f.crop((19,10,43,20)).tobytes() for f in frames})!=1:
            raise ValueError("Litter or handgrips shift during the walk cycle")
    pads=sources["Fittings"]
    if pads.size!=(72,16) or any(not pads.crop((x,y,x+8,y+8)).getbbox()
            for x in range(0,72,8) for y in (0,8)):
        raise ValueError("Interaction fittings must cover all 9 x 2 hotspots")
    if sources["Shutter"].size!=(24,144) or sources["Hatch"].size!=(56,8):
        raise ValueError("Shutter or hatch does not match its physical tile footprint")


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check",action="store_true",help="inspect the checked-in PNGs without writing")
    args=parser.parse_args()
    if not args.check: OUT.mkdir(parents=True,exist_ok=True)
    sources=draw_sources()
    verify_frames(sources)
    for name,source in sources.items():
        path=OUT/(name+".png")
        if not args.check:
            source.resize((source.width*2,source.height*2),Image.Resampling.NEAREST).save(path,optimize=True)
        colors=verify(name,source,path)
        print(f"{name:16} {source.width*2:4} x {source.height*2:<4} {colors:2} colors")
