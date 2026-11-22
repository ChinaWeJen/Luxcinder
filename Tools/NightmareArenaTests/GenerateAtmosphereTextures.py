"""Regenerate cached, domain-warped nebula textures. Requires Pillow and numpy."""
from pathlib import Path
import base64, io
import numpy as np
from PIL import Image, ImageDraw

def noise(rng,w,h,gx,gy):
    a=(rng.random((gy,gx))*255).astype(np.uint8)
    return np.asarray(Image.fromarray(a).resize((w,h),Image.Resampling.BICUBIC),dtype=np.float32)/255

def cloud_png(seed,w=384,h=240,strip=False):
    rng=np.random.default_rng(seed)
    yy,xx=np.mgrid[-1:1:complex(h),-1:1:complex(w)]
    n1=noise(rng,w,h,7,5);n2=noise(rng,w,h,15,10);n3=noise(rng,w,h,31,21);n4=noise(rng,w,h,61,41)
    u=xx+.27*(n1-.5)+.12*np.sin(yy*5+n2*2)
    v=yy+.38*(n2-.5)
    if strip:
        env=np.clip((yy+1)/.4,0,1)**.85
        env*=.74+.26*np.sin(xx*5+n1*4)**2
    else:
        angle=rng.uniform(-.6,.6);a=u*np.cos(angle)+v*np.sin(angle);b=-u*np.sin(angle)+v*np.cos(angle)
        env=np.exp(-((a+.22)**2/.42+(b+.1)**2/.18))
        env+=.8*np.exp(-((a-.29)**2/.18+(b-.22)**2/.12))
        env+=.45*np.exp(-((a+.06)**2/.66+(b-.39)**2/.06))
        env=np.clip(env,0,1)
    fbm=n1*.38+n2*.31+n3*.2+n4*.11
    density=np.clip(env*(.58+fbm*1.1)-.1,0,1)**1.2
    if strip:density=np.clip(env*(.55+fbm*.8),0,1)**1.15
    feather=np.clip((1-np.abs(xx))/.17,0,1)*np.clip((1-np.abs(yy))/.18,0,1)
    if strip:feather=np.clip((1-np.abs(xx))/.06,0,1)*np.clip((yy+1)/.1,0,1)
    strands=np.clip(1-np.abs(n2-.51)*13,0,1)**3*density
    t=np.clip(density*.65+strands*.22,0,1)
    rgb=np.stack([62+108*t,29+71*t,112+112*t],axis=-1)
    alpha=np.clip((density*(155 if strip else 170)+strands*14)*feather,0,180)
    rgba=np.dstack([rgb,alpha]).astype(np.uint8)
    im=Image.fromarray(rgba);buf=io.BytesIO();im.save(buf,format='PNG',optimize=True)
    return 'data:image/png;base64,'+base64.b64encode(buf.getvalue()).decode()

out = Path(__file__).resolve().parents[2] / "Assets/Textures/NightmareArena"
out.mkdir(parents=True, exist_ok=True)
for i, seed in enumerate([41, 103, 291], 1):
    (out / f"Nebula{i}.png").write_bytes(base64.b64decode(cloud_png(seed).split(",")[1]))

im=Image.new('RGBA',(48,32));d=ImageDraw.Draw(im)
for x,y,w,h in [(9,21,15,9),(24,17,20,10),(37,24,14,8)]:
 d.line([(x,y+3),(x-1,31)],fill=(68,40,100,255),width=3)
 d.ellipse((x-w//2-2,y-h//2-2,x+w//2+2,y+h//2+2),fill=(119,64,190,30))
 d.polygon([(x-w//2,y+2),(x-w//2+2,y-2),(x-2,y-h//2),(x+3,y-h//2+1),(x+w//2,y+1),(x+w//2-2,y+3)],fill=(98,60,138,255))
 d.line([(x-w//2+2,y-1),(x-1,y-h//2+1),(x+3,y-h//2+2)],fill=(168,118,194,255),width=2)
 d.line([(x-w//2+2,y+3),(x+w//2-2,y+3)],fill=(192,134,219,240),width=1)
 d.point((x-3,y-2),fill=(226,181,239,255))
im.save(out/'RimGrowth.png')
