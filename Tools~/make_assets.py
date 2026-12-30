#!/usr/bin/env python3
"""Turns the assets of the first version of the game into files Unity can read.
usage: make_assets.py <source/assets folder> <folder with the button pictures as PNG> <Unity project>"""
import glob, json, os, shutil, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt

src, uiicons, proj = sys.argv[1:4]
out = os.path.join(proj, 'Assets/Resources')
for d in ('tex', 'chars', 'anims', 'audio', 'ui'):
    os.makedirs(os.path.join(out, d), exist_ok=True)


def white_edges(im):
    """gives see-through pixels the colour of their neighbours, so no dark rim shows when the picture is scaled"""
    a = np.array(im.convert('RGBA'))
    solid = a[..., 3] > 8
    if solid.all() or not solid.any():
        return Image.fromarray(a)
    _, (iy, ix) = edt(~solid, return_indices=True)
    a[..., :3] = a[iy, ix, :3]
    return Image.fromarray(a)


for f in sorted(glob.glob(src + '/tex/*')):
    if f.endswith('.import'): continue
    n = os.path.splitext(os.path.basename(f))[0]
    im = Image.open(f)
    im = im.convert('RGB') if im.mode == 'RGB' else white_edges(im)
    im.save(f'{out}/tex/{n}.png', optimize=True)
for f in sorted(glob.glob(src + '/chars/*.glb')):
    n = os.path.splitext(os.path.basename(f))[0]
    shutil.copyfile(f, f'{out}/chars/{n}.bytes')
    shutil.copyfile(f'{src}/chars/{n}.json', f'{out}/chars/{n}_info.json')
    Image.open(f'{src}/chars/{n}.webp').convert('RGBA').save(f'{out}/chars/{n}_atlas.png')
shutil.copyfile(src + '/anims/anims.glb', out + '/anims/anims.bytes')
for f in glob.glob(src + '/audio/*.ogg'):
    shutil.copyfile(f, f'{out}/audio/{os.path.basename(f)}')

# ---- one picture for everything on the screen: icons and letters
EM, SPREAD, UP = 48, 8, 4
CHARS = ''.join(map(chr, range(33, 127))) + '–—‘’“”•…·×°★←→'
cells = []  # (kind, key, image, extra)
for f in sorted(glob.glob(src + '/icons/*.png')):
    cells.append(('pic', os.path.basename(f)[:-4], white_edges(Image.open(f)), None))
for f in sorted(glob.glob(uiicons + '/*.png')):
    cells.append(('pic', 'ui_' + os.path.basename(f)[:-4], white_edges(Image.open(f).resize((96, 96), Image.LANCZOS)), None))
info = {'em': EM, 'spread': SPREAD, 'fonts': {}, 'pics': {}}
for key, file in (('ui', 'ui.ttf'), ('bold', 'ui_bold.ttf'), ('title', 'title.ttf')):
    font = ImageFont.truetype(f'{src}/fonts/{file}', EM * UP)
    info['fonts'][key] = {'space': font.getlength(' ') / UP / EM, 'glyphs': {}}
    for c in CHARS:
        l, t, r, b = font.getbbox(c, anchor='ls')
        # whole pixels of the small picture, plus room for the soft edge
        x0, y0 = l // UP - SPREAD, t // UP - SPREAD
        w, h = -(-r // UP) + SPREAD - x0, -(-b // UP) + SPREAD - y0
        big = Image.new('L', (w * UP, h * UP), 0)
        ImageDraw.Draw(big).text((-x0 * UP, -y0 * UP), c, font=font, fill=255, anchor='ls')
        on = np.array(big) > 127
        d = (edt(on) - edt(~on)) / UP
        d = d.reshape(h, UP, w, UP).mean(axis=(1, 3))
        a = np.clip(0.5 + d / (2 * SPREAD), 0, 1)
        im = np.full((h, w, 4), 255, np.uint8)
        im[..., 3] = np.round(a * 255)
        cells.append(('glyph', (key, c), Image.fromarray(im), (font.getlength(c) / UP / EM, x0 / EM, y0 / EM)))
W, H = 2048, 1024
sheet = Image.new('RGBA', (W, H), (255, 255, 255, 0))
x = y = row = 0
for kind, key, im, extra in sorted(cells, key=lambda c: -c[2].height):
    if x + im.width + 2 > W:
        x, y, row = 0, y + row, 0
    row = max(row, im.height + 2)
    assert y + row <= H, 'the atlas is full'
    sheet.paste(im, (x + 1, y + 1))
    box = [x + 1, y + 1, im.width, im.height]
    if kind == 'pic':
        info['pics'][key] = box
    else:
        info['fonts'][key[0]]['glyphs'][key[1]] = box + [round(v, 5) for v in extra]
    x += im.width + 2
sheet.save(out + '/ui/atlas.png', optimize=True)
json.dump(info, open(out + '/ui/atlas_info.json', 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
print(len(cells), 'pictures and letters, atlas filled to', y + row, 'of', H)
