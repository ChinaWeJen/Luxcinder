"""Bake the localized menu fonts into texture/metrics pairs."""
import json
from pathlib import Path

from PIL import Image, ImageFont


ROOT = Path(__file__).resolve().parents[1]
FONT_DIR = ROOT / 'Assets/Textures/Font'
ATLAS_WIDTH = 2048
PADDING = 2
RASTER_SCALE = 2
FALLBACK_CHARACTERS = set(
    '单人模式成就创意工坊设置制作人员退出游戏简体中文繁體中文單多人創工坊離製員開遊戲'
    '個性化字體更換遊戲預設雙欄主選單開啟關閉跟隨語言更新情報更新日誌製作組社群載入器'
    '字体更换默认双栏主菜单开启关闭跟随游戏语言更新情报制作组社区模组管理'
)


def menu_characters():
    files = list((ROOT / 'Localization/Runtime').glob('*.hjson'))
    files += list((ROOT / 'Content/Menu/UpdateLogs').glob('*.txt'))
    files += list((ROOT / 'Content/Menu').glob('*.cs'))
    files.append(ROOT / 'Common/Systems/LuxcinderLanguageSystem.cs')
    # Home entries supplied by Terraria's own localization.
    characters = set('单人模式多人模式成就创意工坊设置制作人员退出模组管理下載離開遊戲創意工坊設置設定製作人員')
    for path in files:
        characters.update(path.read_text(encoding='utf-8-sig'))
    characters.update(map(chr, range(0x20, 0x250)))  # Latin and extended Latin
    characters.update(map(chr, range(0x400, 0x500)))  # Cyrillic
    characters.update(map(chr, range(0x3040, 0x3100)))  # Kana
    return sorted(char for char in characters if ord(char) <= 0xffff and char.isprintable())


def load_face(filename, point_size, alignment_glyph, weight):
    font = ImageFont.truetype(str(FONT_DIR / filename), point_size)
    if weight is not None:
        font.set_variation_by_axes([weight])
    missing = font.getmask('\U0010ffff', mode='L')
    _, top, _, bottom = font.getbbox(alignment_glyph, anchor='ls')
    return font, missing.size, bytes(missing), (top + bottom) // 2


def bake(name, filename, point_size, alignment_glyph, characters, atlas_width, weight=None):
    font, missing_size, missing_pixels, center = load_face(filename, point_size * RASTER_SCALE, alignment_glyph, weight)
    fallback = ImageFont.truetype(str(FONT_DIR / 'ConcisePixel-10-Bold.ttf'), round(point_size * RASTER_SCALE * 0.78))
    fallback_missing = fallback.getmask('\U0010ffff', mode='L')
    fallback_reference = '国' if filename == 'Chinese01.ttf' else 'Single'
    _, fallback_top, _, fallback_bottom = fallback.getbbox(fallback_reference, anchor='ls')
    fallback_center = (fallback_top + fallback_bottom) // 2
    x = y = PADDING
    row_height = 0
    glyphs = []
    masks = []
    for char in characters:
        glyph_font = font
        glyph_center = center
        mask, (left, top) = glyph_font.getmask2(char, mode='L', anchor='ls')
        pixels = bytes(mask)
        if mask.size == missing_size and pixels == missing_pixels:
            if char not in FALLBACK_CHARACTERS:
                continue
            glyph_font = fallback
            glyph_center = fallback_center
            mask, (left, top) = glyph_font.getmask2(char, mode='L', anchor='ls')
            pixels = bytes(mask)
            if mask.size == fallback_missing.size and pixels == bytes(fallback_missing):
                continue
        ink_width, ink_height = mask.size
        width, height = max(1, ink_width), max(1, ink_height)
        if x + width + PADDING > atlas_width:
            x, y = PADDING, y + row_height + PADDING
            row_height = 0
        glyphs.append([ord(char), x, y, width, height, round(left / RASTER_SCALE),
                       round((top - glyph_center) / RASTER_SCALE), round(glyph_font.getlength(char) / RASTER_SCALE, 4)])
        if ink_width and ink_height:
            masks.append((Image.frombytes('L', mask.size, pixels), (x, y)))
        x += width + PADDING
        row_height = max(row_height, height)

    atlas_height = y + row_height + PADDING
    if atlas_height > 4096:
        raise ValueError(f'{name} exceeds the 4096px atlas height limit.')
    alpha = Image.new('L', (atlas_width, atlas_height))
    for mask, position in masks:
        alpha.paste(mask, position)
    # The menu uses AlphaBlend with rawimg textures. Store premultiplied white coverage.
    atlas = Image.merge('RGBA', (alpha, alpha, alpha, alpha))
    atlas.save(FONT_DIR / f'{name}.png', optimize=True)
    (FONT_DIR / f'{name}.json').write_text(json.dumps(glyphs, separators=(',', ':')) + '\n', encoding='utf-8')


if __name__ == '__main__':
    characters = menu_characters()
    letters = [char for char in characters if char.isascii() and char.isalpha()]
    bake('MainMenuChineseHeading', 'Chinese01.ttf', 46, '国', characters, 8192)
    bake('MainMenuChineseBody', 'Chinese01.ttf', 18, '国', characters, ATLAS_WIDTH)
    # English01 uses ornaments for digits and some punctuation, including the period.
    bake('MainMenuEnglishHeading', 'English01.otf', 36, 'H', letters, 1024)
    bake('MainMenuEnglishBody', 'English01.otf', 14, 'H', letters, 512)
    bake('MainMenuJapaneseHeading', 'ReggaeOne-Regular.ttf', 42, '国', characters, 8192)
    bake('MainMenuJapaneseBody', 'ReggaeOne-Regular.ttf', 18, '国', characters, ATLAS_WIDTH)
    bake('MainMenuTraditionalHeading', 'NotoSerifTC.ttf', 42, '國', characters, 8192, weight=900)
    bake('MainMenuTraditionalBody', 'NotoSerifTC.ttf', 18, '國', characters, ATLAS_WIDTH, weight=600)
