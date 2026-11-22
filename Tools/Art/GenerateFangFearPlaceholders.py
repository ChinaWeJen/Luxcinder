"""Deterministic, replaceable placeholder PNGs; no source boss artwork is modified."""
from pathlib import Path
import math
import random
import sys
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Textures/FangFear'
OUT.mkdir(parents=True, exist_ok=True)
names = ['BloodGate.png', 'BloodNerve.png', 'ShaftBackdrop.png']
if any((OUT / name).exists() for name in names) and '--force' not in sys.argv:
    raise SystemExit('Refusing to replace existing artwork. Pass --force only for placeholder regeneration.')
rng = random.Random(81723)
atlas = Image.new('RGBA', (128, 72))
for frame in range(3):
    panel = Image.new('RGBA', (128, 24))
    d = ImageDraw.Draw(panel)
    outline = [(0,4),(13,1),(31,3),(46,0),(64,2),(82,1),(105,3),(127,2),
               (127,20),(109,22),(89,21),(70,23),(43,21),(23,23),(0,20)]
    d.polygon(outline, fill=(115,39,53), outline=(171,73,78))
    for yy in (6,11,16):
        d.line([(0,yy),(30,yy-2),(58,yy+1),(88,yy-1),(127,yy+2)],fill=(154,60,69),width=2)
    for x in range(6,125,17):
        d.line([(x,3),(x+6,9),(x+3,19)],fill=(83,29,43),width=2)
    for _ in range(90):
        x,y=rng.randrange(1,127),rng.randrange(4,20)
        d.point((x,y),fill=(183,88,88) if rng.random()<.35 else (95,32,46))
    if frame:
        for x in (36,84) if frame==1 else (24,59,97):
            d.line([(x,0),(x-7,8),(x+6,13),(x-2,23)],fill=(227,169,140),width=1)
            d.line([(x-1,0),(x-9,8),(x+4,13),(x-4,23)],fill=(53,22,34),width=2)
    atlas.alpha_composite(panel,(0,frame*24))
atlas.resize((256,144),Image.Resampling.NEAREST).save(OUT/'BloodGate.png')

nerve=Image.new('RGBA',(28,96));d=ImageDraw.Draw(nerve)
points=[(14+int(math.sin(y*.12)*3),y) for y in range(96)]
d.line(points,fill=(101,37,56),width=7);d.line(points,fill=(196,90,96),width=3)
for y in (23,52,79):
    d.ellipse((6,y-7,22,y+8),fill=(145,53,70),outline=(225,173,116),width=2)
    d.line((12,y-3,16,y+3),fill=(240,193,136),width=2)
nerve.resize((56,192),Image.Resampling.NEAREST).save(OUT/'BloodNerve.png')

bg=Image.new('RGBA',(256,384),(26,17,27,255));d=ImageDraw.Draw(bg)
for yy in range(0,384,12):
    for xx in range(-8 if yy%24 else 0,256,22):
        value=rng.randrange(7)
        d.rectangle((xx,yy,xx+20,yy+10),fill=(30+value,19+value//2,29+value//2))
for side in (-1,1):
    path=[(128+side*(109+int(math.sin(y*.025)*6)),y) for y in range(384)]
    d.line(path,fill=(82,32,47),width=4)
    for yy in range(10,384,80):
        x=8 if side<0 else 248
        for j in range(6): d.line((x,yy,x-side*37,yy+9+j*4),fill=(65,50,65),width=1)
for yy in (110,304):
    d.ellipse((91,yy-24,165,yy+42),fill=(33,21,36))
    for side in (-1,1):
        for j in range(4):
            d.line([(128+side*17,yy+j*4),(128+side*(56+j*2),yy-19+j*9),
                    (128+side*91,yy+29+j*6)],fill=(42,26,43),width=2)
bg.resize((512,768),Image.Resampling.NEAREST).save(OUT/'ShaftBackdrop.png')
print('Generated:', ', '.join(names))
