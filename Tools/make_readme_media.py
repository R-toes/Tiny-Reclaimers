"""Builds the pictures and GIFs the README shows into Docs/media/.

    python Tools/make_readme_media.py

Needs Pillow (pip install pillow). Two kinds of picture come out of here:
  * gameplay.gif, a slideshow of real gameplay screenshots kept at full size in Docs/media/source/;
  * pictures composed from the game's sprite sheets, stage art, logo and class icons in TRASH-TD/Assets (hero-logo.gif,
    roster.gif, bestiary.gif, stages.png), so they stay true to the art.
Add or replace a screenshot in Docs/media/source/ and run this again.
"""
import os
import shutil
import sys

try:
    from PIL import Image, ImageDraw, ImageFont
except ImportError:
    sys.exit('This script needs Pillow: pip install pillow')

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, 'TRASH-TD', 'Assets')
ART = os.path.join(ASSETS, '_Project', 'Art')
UI = os.path.join(ASSETS, 'Resources', 'UI')
OUT = os.path.join(ROOT, 'Docs', 'media')
SOURCE = os.path.join(OUT, 'source')
FONT = os.path.join(ASSETS, 'Resources', 'Fonts', 'PressStart2P-Regular.ttf')

GOLD = (255, 204, 51)
WHITE = (240, 244, 248)
DIM = (150, 160, 172)
GREEN = (80, 230, 140)
PANEL = (24, 28, 36)
BG = (14, 17, 22)


def font(size):
    return ImageFont.truetype(FONT, size)


def load(path):
    return Image.open(path).convert('RGBA')


def scale(img, factor):
    return img.resize((int(img.width * factor), int(img.height * factor)), Image.NEAREST)


def text(draw, xy, content, size, fill=WHITE, anchor='la', shadow=True):
    f = font(size)
    x, y = xy
    if shadow:
        draw.text((x + max(1, size // 8), y + max(1, size // 8)), content, font=f, fill=(0, 0, 0), anchor=anchor)
    draw.text((x, y), content, font=f, fill=fill, anchor=anchor)


# ---------------------------------------------------------------- sprite sheets

# name: (file under Art/Operators, frames, row) -- 32x32 cells; frames is how many form the idle loop
OPERATORS = {
    'Guard': [
        ('Echosquire', 'Echosquire/Echosquire-Sheet.png', 8), ('Lockburn', 'Lockburn/Lockburn-Sheet.png', 8),
        ('Qihou', 'Qihou/Qihou_Sheet.png', 8), ('Scrapper', 'Scrapper/Scrapper-Sheet.png', 2),
        ('Stag-ger', 'Stag-ger/Stag-ger-Sheet.png', 4), ('Vespierce', 'Vespierce/Vespierce-Sheet.png', 8)],
    'Defender': [
        ('Ironhowl', 'Ironhowl/Ironhowl-Sheet.png', 8), ('Mlem', 'Mlem/Mlem_Sheet.png', 16),
        ('Mossmo', 'Mossmo/Mossmo-Sheet.png', 2), ('Thornchin', 'Thornchin/Thornchin-Sheet.png', 1)],
    'Sniper': [
        ('Basurocket', 'Basurocket/Basurocket-sheet.png', 5), ('Deadeye', 'Deadeye/Deadeye-Sheet.png', 8),
        ('Oquloct', 'Oquloct/Oquloct-Sheet.png', 8), ('Pompoth', 'Pompoth/Pompoth-Sheet.png', 6)],
    'Caster': [
        ('Castiel', 'Castiel/Castiel-Sheet.png', 12), ('Mechonk', 'Mechonk/Mechonk-Sheet.png', 4),
        ('Nekhrost', 'Nekhrost/Nekhrost-Sheet.png', 8), ('Resicochet', 'Resicochet/Resicochet-Sheet.png', 4)],
    'Medic': [
        ('Bubblets', 'Bubblets/Bubblets-Sheet.png', 2), ('Coalesce', 'Coalesce/Coalesce-Sheet.png', 4),
        ('Panacea', 'Panacea/Panacea Sheet.png', 8), ('Progeny', 'Progeny/Progeny-Sheet.png', 4)],
    'Specialist': [
        ('Drawgoo', 'Drawgoo/Drawgoo-Sheet.png', 8), ('Flurmonica', 'Flurmonica/Flurmonica-Sheet.png', 12),
        ('Framiliar', 'Framiliar/Framiliar-Sheet.png', 4)],
}

# name: (file under Art/Enemies, frame width, frame height, frames, row, flying)
ENEMIES = [
    ('Trash Bag', 'Trash Bag/Trash Bag Enemy Sheet.png', 32, 32, 4, 0, False),
    ('Drum Rat', 'Drum Rat/Drum Rat Sheet.png', 32, 32, 3, 0, False),
    ('Robozombie', 'Robozombie/Robozombie Grunt Sheet.png', 32, 32, 8, 0, False),
    ('Sand Plastic', 'Sand Plastic/Sand Plastic Enemy Sheet.png', 32, 32, 8, 0, False),
    ('Spoilcupine', 'Spoilcupine/Spoilcupine Sheet.png', 32, 32, 8, 0, False),
    ('Tick-Torque', 'Tick-Torque/Tick-Torque Sheet.png', 32, 32, 8, 0, False),
    ('Exploding Bug', 'Exploding Bug/Factory Exploding Bug Enemy Sheet.png', 32, 32, 8, 0, False),
    ('Gooelist', 'Gooelist/Gooelist Sheet.png', 32, 32, 8, 0, False),
    ('Junkernaut', 'Junkernaut/Junkernaut sheet.png', 32, 32, 8, 0, False),
    ('Sand Poncho', 'Sand Poncho/Sand Poncho Enemy Sheet.png', 32, 32, 8, 0, False),
    ('Smog Caster', 'Smog Caster/smog caster sheet.png', 32, 32, 8, 0, False),
    ('Roboflame', 'Roboflame/Roboflame Caster Sheet.png', 32, 32, 4, 0, False),
    ('Hextension', 'Hextension/Hextension Sheet.png', 32, 32, 8, 0, False),
    ('Askalaser', 'Askalaser/Askalaser Sheet.png', 32, 32, 8, 0, False),
    ('Occuloid', 'Occuloid and Occulite/Occuloid-Occulite Sheet.png', 32, 32, 4, 0, False),
    ('Occulorm', 'Occulorm/Occulorm Sheet.png', 32, 32, 8, 0, False),
    ('Pollution Tank', 'Pollution Tank/pollution tank.png', 64, 44, 8, 0, False),
    ('Sand Hulk', 'Sand Hulk/Sand Hulk Sheet.png', 64, 64, 8, 0, False),
    ('Eradicator', 'Eradicator/The Eradicator Sheet.png', 64, 64, 8, 0, False),
    ('Acid Flyer', 'Acid Flyer/acid flyer sheet.png', 32, 32, 8, 0, True),
    ('Robodrone', 'Robodrone/Robodrone Flyer Sheet.png', 32, 32, 4, 0, True),
    ('Skyshard', 'Skyshard/Skyshard Sheet.png', 32, 32, 8, 0, True),
    ('Talon Rat', 'Talon Rat/Talon Rat Sheet.png', 32, 32, 8, 0, True),
    ('Occuship', 'Occuship/Occuship Sheet.png', 64, 64, 8, 0, True),
]


def frames_of(path, fw, fh, count, row=0):
    sheet = load(path)
    return [sheet.crop((i * fw, row * fh, (i + 1) * fw, (row + 1) * fh)) for i in range(count)]


def operator_frames(rel, count):
    return frames_of(os.path.join(ART, 'Operators', rel.replace('/', os.sep)), 32, 32, count)


def enemy_by_name(name):
    for entry in ENEMIES:
        if entry[0] == name:
            n, rel, fw, fh, count, row, flying = entry
            return frames_of(os.path.join(ART, 'Enemies', rel.replace('/', os.sep)), fw, fh, count, row)
    raise KeyError(name)


def pick(frames, tick, ticks):
    """Frame for loop tick `tick` of `ticks`, so any frame count loops cleanly."""
    return frames[int(tick * len(frames) / ticks) % len(frames)]


def paste_bottom_center(canvas, sprite, cx, bottom):
    canvas.alpha_composite(sprite, (int(cx - sprite.width / 2), int(bottom - sprite.height)))


def save_gif(frames, path, ms):
    """One shared palette for every frame, so the still parts do not shimmer between frames."""
    sample = Image.new('RGB', (frames[0].width, frames[0].height * min(len(frames), 4)))
    for i, f in enumerate(frames[:4]):
        sample.paste(f.convert('RGB'), (0, i * f.height))
    palette = sample.quantize(255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    out = [f.convert('RGB').quantize(palette=palette, dither=Image.Dither.NONE) for f in frames]
    out[0].save(path, save_all=True, append_images=out[1:], duration=ms, loop=0, disposal=1, optimize=False)
    print('wrote', os.path.relpath(path, ROOT), '%.0f KB' % (os.path.getsize(path) / 1024))


def save_png(img, path):
    img.convert('RGB').save(path, optimize=True)
    print('wrote', os.path.relpath(path, ROOT), '%.0f KB' % (os.path.getsize(path) / 1024))


def darken(img, amount):
    shade = Image.new('RGBA', img.size, (0, 0, 0, int(255 * amount)))
    out = img.copy()
    out.alpha_composite(shade)
    return out


def cover(img, w, h):
    f = max(w / img.width, h / img.height)
    big = img.resize((int(img.width * f) + 1, int(img.height * f) + 1), Image.NEAREST)
    x = (big.width - w) // 2
    y = (big.height - h) // 2
    return big.crop((x, y, x + w, y + h))


def vignette(img, strength=0.55):
    w, h = img.size
    mask = Image.new('L', (w, h), 0)
    px = mask.load()
    for y in range(h):
        for x in range(w):
            dx = (x - w / 2) / (w / 2)
            dy = (y - h / 2) / (h / 2)
            px[x, y] = int(255 * strength * min(1.0, (dx * dx * 0.55 + dy * dy * 0.9)))
    shade = Image.new('RGBA', (w, h), (0, 0, 0, 255))
    shade.putalpha(mask)
    out = img.copy()
    out.alpha_composite(shade)
    return out


# ---------------------------------------------------------------- the pictures

def hero_backdrop(w, h):
    """Near-black with a green glow behind the logo, a faint grid and CRT scanlines."""
    img = Image.new('RGBA', (w, h))
    px = img.load()
    for y in range(h):
        for x in range(w):
            dx = (x - w / 2) / (w / 2)
            dy = (y - h * 0.46) / (h / 2)
            glow = max(0.0, 1.0 - (dx * dx * 0.7 + dy * dy * 1.3))
            px[x, y] = (int(6 + 10 * glow), int(11 + 40 * glow), int(10 + 26 * glow), 255)
    d = ImageDraw.Draw(img)
    for gx in range(0, w, 48):
        d.line((gx, 0, gx, h), fill=(80, 230, 140, 9))
    for gy in range(0, h, 48):
        d.line((0, gy, w, gy), fill=(80, 230, 140, 9))
    for sy in range(0, h, 4):
        d.line((0, sy, w, sy), fill=(0, 0, 0, 38))
    return vignette(img, 0.7)


def make_hero():
    w, h = 1280, 420
    base = hero_backdrop(w, h)

    logo_sheet = load(os.path.join(UI, 'Tiny Reclaimers Logo Wide animation.png'))
    logo_frames = [logo_sheet.crop((i * 320, 0, i * 320 + 320, 79)) for i in range(16)]

    # a few specks of green drifting up, like the dust in the wasteland air
    specks = [((i * 211) % w, (i * 97) % h, 1 + i % 3, 14 + (i * 7) % 18) for i in range(46)]

    ticks = 16
    out = []
    for t in range(ticks):
        frame = base.copy()
        d = ImageDraw.Draw(frame)
        for sx, sy, size, rise in specks:
            y = (sy - t * rise) % h
            d.rectangle((sx, y, sx + size, y + size), fill=(80, 230, 140, 70 + 20 * size))

        logo = scale(logo_frames[t], 3.4)
        frame.alpha_composite(logo, ((w - logo.width) // 2, 62))
        d = ImageDraw.Draw(frame)
        text(d, (w / 2, 62 + logo.height + 42), 'A CARD-DRAFT TOWER DEFENSE', 16, GREEN, 'mm')
        out.append(frame)
    save_gif(out, os.path.join(OUT, 'hero-logo.gif'), 110)


def make_roster():
    icons = load(os.path.join(UI, 'icons', 'class-icons.png'))
    cells = {'Sniper': (0, 0), 'Medic': (1, 0), 'Caster': (2, 0), 'Defender': (0, 1), 'Guard': (1, 1), 'Specialist': (2, 1)}
    roles = {'Guard': 'melee damage', 'Defender': 'tanks the path', 'Sniper': 'ranged damage', 'Caster': 'arts area damage',
             'Medic': 'heals allies', 'Specialist': 'utility and mimics'}
    colors = {'Guard': (232, 90, 90), 'Defender': (90, 210, 232), 'Sniper': (250, 205, 70), 'Caster': (170, 120, 240),
              'Medic': (90, 220, 130), 'Specialist': (250, 150, 80)}
    layout = [['Guard', 'Defender'], ['Sniper', 'Caster'], ['Medic', 'Specialist']]

    cell, pad = 100, 20
    block_w, block_h = 6 * cell, 190
    w, h = pad * 3 + block_w * 2, pad + 3 * (block_h + pad // 2) + 10
    ticks = 16
    out = []
    loaded = {c: [(n, operator_frames(rel, count)) for n, rel, count in items] for c, items in OPERATORS.items()}
    for t in range(ticks):
        frame = Image.new('RGBA', (w, h), BG)
        d = ImageDraw.Draw(frame)
        for r, row in enumerate(layout):
            for c, cls in enumerate(row):
                bx = pad + c * (block_w + pad)
                by = pad + r * (block_h + pad // 2)
                d.rectangle((bx, by, bx + block_w, by + block_h), fill=PANEL, outline=colors[cls])
                cx, cy = cells[cls]
                icon = icons.crop((cx * 32, cy * 32, cx * 32 + 32, cy * 32 + 32))
                frame.alpha_composite(scale(icon, 1), (bx + 12, by + 10))
                text(d, (bx + 52, by + 12), cls.upper(), 14, colors[cls])
                text(d, (bx + 52, by + 32), roles[cls], 8, DIM, shadow=False)
                for i, (name, frames) in enumerate(loaded[cls]):
                    sx = bx + 8 + i * cell + cell // 2
                    paste_bottom_center(frame, scale(pick(frames, t, ticks), 3), sx, by + 150)
                    text(d, (sx, by + 168), name.upper(), 8, WHITE, 'mm', shadow=False)
        out.append(frame)
    save_gif(out, os.path.join(OUT, 'roster.gif'), 120)


def make_bestiary():
    cols, cell_w, cell_h = 8, 150, 172
    rows = (len(ENEMIES) + cols - 1) // cols
    pad = 16
    w, h = cols * cell_w + pad * 2, rows * cell_h + pad * 2
    loaded = []
    for n, rel, fw, fh, count, row, flying in ENEMIES:
        loaded.append((n, flying, frames_of(os.path.join(ART, 'Enemies', rel.replace('/', os.sep)), fw, fh, count, row), fw))
    ticks = 16
    out = []
    for t in range(ticks):
        frame = Image.new('RGBA', (w, h), BG)
        d = ImageDraw.Draw(frame)
        for i, (name, flying, frames, fw) in enumerate(loaded):
            x = pad + (i % cols) * cell_w
            y = pad + (i // cols) * cell_h
            d.rectangle((x + 4, y + 4, x + cell_w - 4, y + cell_h - 4), fill=PANEL, outline=(60, 66, 78))
            factor = 2 if fw >= 64 else 3
            sprite = scale(pick(frames, t, ticks), factor)
            bottom = y + 132 - (14 if flying else 0)
            if flying:
                d.ellipse((x + cell_w / 2 - 22, y + 128, x + cell_w / 2 + 22, y + 136), fill=(0, 0, 0))
            paste_bottom_center(frame, sprite, x + cell_w / 2, bottom + 4)
            text(d, (x + cell_w / 2, y + 152), name.upper(), 8, WHITE if not flying else (150, 210, 255), 'mm', shadow=False)
        out.append(frame)
    save_gif(out, os.path.join(OUT, 'bestiary.gif'), 120)


def shot(name, w=1280, h=720):
    """A source screenshot, cropped to 16:9 (the screenshots differ by a few pixels) and sized to w x h."""
    path = os.path.join(SOURCE, name + '.png')
    if not os.path.exists(path):
        return None
    img = Image.open(path).convert('RGB')
    f = max(w / img.width, h / img.height)
    big = img.resize((round(img.width * f), round(img.height * f)), Image.LANCZOS)
    x, y = (big.width - w) // 2, (big.height - h) // 2
    return big.crop((x, y, x + w, y + h))


def save_jpg(img, name):
    path = os.path.join(OUT, name)
    img.convert('RGB').save(path, quality=90, optimize=True, progressive=True)
    print('wrote', os.path.relpath(path, ROOT), '%.0f KB' % (os.path.getsize(path) / 1024))


def caption_bar(img, number, name):
    """A small stage tag in the corner, in the game's own font."""
    d = ImageDraw.Draw(img, 'RGBA')
    w = img.width
    d.rectangle((0, img.height - 44, w, img.height), fill=(6, 10, 10, 200))
    d.rectangle((0, img.height - 44, 6, img.height), fill=GREEN + (255,))
    text(d, (22, img.height - 33), number, 9, GOLD, shadow=False)
    text(d, (22, img.height - 17), name.upper(), 12, WHITE, shadow=False)


def make_gameplay():
    """A slideshow of real in-game screenshots (the card draft, the preparation HUD, two waves in progress, the almanac), crossfading."""
    slides = [('card-draft', 'DRAFT', 'Choose your card'),
              ('prep-the-pale', 'STAGE 06', 'The Pale'),
              ('wave-blackwater-facilities', 'STAGE 01', 'Blackwater Facilities'),
              ('wave-nerc-works-plant', 'STAGE 04', 'NERC Works Plant'),
              ('reclaimers-intel', 'ALMANAC', "Reclaimers' Intel")]
    w, h = 800, 450
    images = []
    for name, number, title in slides:
        img = shot(name, w, h)
        if img is None:
            print('skipping gameplay.gif: missing', name)
            return
        caption_bar(img, number, title)
        images.append(img)

    hold_ms, fade_ms, fade_steps = 2600, 90, 3
    frames, durations = [], []
    for i, img in enumerate(images):
        frames.append(img)
        durations.append(hold_ms)
        nxt = images[(i + 1) % len(images)]
        for k in range(1, fade_steps + 1):
            frames.append(Image.blend(img, nxt, k / (fade_steps + 1)))
            durations.append(fade_ms)
    out = [f.quantize(256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.FLOYDSTEINBERG) for f in frames]
    path = os.path.join(OUT, 'gameplay.gif')
    out[0].save(path, save_all=True, append_images=out[1:], duration=durations, loop=0, disposal=1, optimize=False)
    print('wrote', os.path.relpath(path, ROOT), '%.0f KB' % (os.path.getsize(path) / 1024))


def make_stages():
    stages = [
        ('Level 1/level1 complete.png', 'STAGE 01', 'Blackwater Facilities', 'Mist and rain'),
        ('Level 2/level2 complete.png', 'STAGE 02', 'Milestone 9', 'Scrap thrown across the field'),
        ('Level 3/Level3 Complete.png', 'STAGE 03', 'Railyard Drain', 'Sandstorm'),
        ('Level 4/Level 4 Complete.png', 'STAGE 04', 'NERC Works Plant', 'Factory heat'),
        ('Level 5/Level 5 complete.png', 'STAGE 05', 'New Calder Basin', 'Highway traffic'),
        ('Level 6/level 6 complete.png', 'STAGE 06', 'The Pale', 'Acid rain'),
    ]
    tw, th, gap = 416, 270, 12
    w, h = tw * 3 + gap * 4, th * 2 + gap * 3
    img = Image.new('RGBA', (w, h), BG)
    d = ImageDraw.Draw(img)
    for i, (rel, num, name, hazard) in enumerate(stages):
        x = gap + (i % 3) * (tw + gap)
        y = gap + (i // 3) * (th + gap)
        art = cover(load(os.path.join(ART, 'Levels', rel.replace('/', os.sep))), tw, th)
        img.alpha_composite(art, (x, y))
        d.rectangle((x, y + th - 66, x + tw, y + th), fill=(8, 10, 14, 215))
        d = ImageDraw.Draw(img)
        text(d, (x + 12, y + th - 58), num, 9, GOLD, shadow=False)
        text(d, (x + 12, y + th - 40), name.upper(), 12, WHITE, shadow=False)
        text(d, (x + 12, y + th - 18), hazard.upper(), 8, GREEN, shadow=False)
        d.rectangle((x, y, x + tw - 1, y + th - 1), outline=(70, 78, 92))
    save_png(img, os.path.join(OUT, 'stages.png'))


def main():
    os.makedirs(OUT, exist_ok=True)
    make_hero()
    make_roster()
    make_bestiary()
    make_gameplay()
    make_stages()
    shutil.copyfile(os.path.join(ART, 'Levels', 'Act 1 Stage Selector Map.png'), os.path.join(OUT, 'campaign-map.png'))
    print('copied campaign-map.png')


if __name__ == '__main__':
    main()
