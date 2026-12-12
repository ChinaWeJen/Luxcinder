"""Bake native pixel contours into an oversampled atlas for crisp transformed text."""
from pathlib import Path
import argparse
import hashlib
import json
import struct
from PIL import Image, ImageFont

ROOT = Path(__file__).resolve().parents[1]
DIRECTORY = ROOT / 'Assets/Textures/Font'
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('font', nargs='?', choices=('OrangeFont', 'Pixel11px', 'ConcisePixel-10-Bold'), default='OrangeFont')
FONT_NAME = parser.parse_args().font
SOURCE = DIRECTORY / f'{FONT_NAME}.ttf'
PIXEL_SIZE = 10 if FONT_NAME == 'ConcisePixel-10-Bold' else 11
RASTER_SCALE = 4
LINE_SPACING = 14
DATA = SOURCE.read_bytes()

def u16(offset):
    return struct.unpack_from('>H', DATA, offset)[0]

def u32(offset):
    return struct.unpack_from('>I', DATA, offset)[0]

tables = {}
for index in range(u16(4)):
    offset = 12 + index * 16
    tables[DATA[offset:offset+4]] = u32(offset+8)
cmap = tables[b'cmap']
characters = set()
for index in range(u16(cmap+2)):
    table = cmap + u32(cmap + 4 + index*8 + 4)
    if u16(table) == 4:
        segments = u16(table+6)//2
        end = table+14
        start = end+segments*2+2
        delta = start+segments*2
        ranges = delta+segments*2
        for segment in range(segments):
            for code in range(max(32,u16(start+segment*2)), min(65534,u16(end+segment*2))+1):
                relative = u16(ranges+segment*2)
                glyph = u16(ranges+segment*2+relative+(code-u16(start+segment*2))*2) if relative else code
                if glyph and (glyph+u16(delta+segment*2)) % 65536:
                    characters.add(code)
    elif u16(table) == 12:
        for group in range(u32(table+12)):
            first,last,glyph = struct.unpack_from('>III',DATA,table+16+group*12)
            characters.update(code for code in range(max(32,first),min(65534,last)+1) if glyph+code-first)
if FONT_NAME == 'ConcisePixel-10-Bold':
    # The fallback covers translated dialogue and all kana without baking a second complete font.
    resources = list((ROOT / 'Localization').rglob('*.hjson'))
    resources += list((ROOT / 'Content' / 'DialogueSystem').rglob('*.luxscript2'))
    required = {ord(char) for path in resources for char in path.read_text(encoding='utf-8-sig')}
    required.update(range(0x3040, 0x3100))
    characters.intersection_update(required)
characters = sorted(code for code in characters if not 0xD800 <= code <= 0xDFFF)
is_pixel_font = FONT_NAME != 'OrangeFont'
font = ImageFont.truetype(str(SOURCE),PIXEL_SIZE if is_pixel_font else PIXEL_SIZE*RASTER_SCALE)
atlas_width = 4096
x=y=1
row_height=0
glyphs=[]
images=[]
for code in characters:
    char=chr(code)
    left,top,right,bottom=font.getbbox(char)
    mask=font.getmask(char,mode='1' if is_pixel_font else 'L')
    # Transparent padding is inside the glyph quad so filtered edges never clip or bleed.
    padding=1 if is_pixel_font else RASTER_SCALE
    width,height=max(1,mask.size[0])+padding*2,max(1,mask.size[1])+padding*2
    image=Image.new('RGBA',(width,height),(255,255,255,0))
    if mask.size[0] and mask.size[1]:
        mask_image=Image.new('RGBA',mask.size,(255,255,255,0))
        mask_image.putalpha(Image.frombytes('L',mask.size,bytes(mask)))
        image.alpha_composite(mask_image,(padding,padding))
    metric_scale=RASTER_SCALE if is_pixel_font else 1
    if is_pixel_font:
        # Preserve the binary 11px grid; large TTF outlines would change the native hinting.
        image=image.resize((width*RASTER_SCALE,height*RASTER_SCALE),Image.Resampling.NEAREST)
    width,height=image.size
    if x+width+1>atlas_width:
        x=1; y+=row_height+2; row_height=0
    if y+height+1>8192:
        raise RuntimeError('Font atlas exceeded its 8192px page height.')
    images.append((image,x,y))
    baseline_offset=0 if is_pixel_font else 3*RASTER_SCALE
    glyphs.append([code,x,y,width,height,(left-padding)*metric_scale,
        (top-padding)*metric_scale+baseline_offset,round(font.getlength(char)*metric_scale,4)])
    x+=width+2
    row_height=max(row_height,height)
used_height=y+row_height+1
atlas=Image.new('RGBA',(atlas_width,used_height))
for image,draw_x,draw_y in images:
    atlas.alpha_composite(image,(draw_x,draw_y))
atlas_name = {
    'OrangeFont': 'DialogueOrangeAtlas',
    'Pixel11px': 'DialoguePixelAtlas',
    'ConcisePixel-10-Bold': 'DialogueCjkFallbackAtlas',
}[FONT_NAME]
atlas.save(DIRECTORY/f'{atlas_name}.png',optimize=True)
metadata={'Source':SOURCE.name,'SourceSha256':hashlib.sha256(DATA).hexdigest(),
    'PixelSize':PIXEL_SIZE,'RasterScale':RASTER_SCALE,'LineSpacing':LINE_SPACING*RASTER_SCALE,
    'Rendering':'NativePixelContours' if is_pixel_font else 'Outline',
    'Width':atlas.width,'Height':atlas.height,'Glyphs':glyphs}
(DIRECTORY/f'{atlas_name}.json').write_text(json.dumps(metadata,separators=(',',':')),encoding='utf-8')
print(f'Baked {len(glyphs)} native {PIXEL_SIZE}px glyphs at {RASTER_SCALE}x; atlas {atlas.size}.')
