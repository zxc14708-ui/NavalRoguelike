# 해역별 적 표식(깃발 · 선체 문장) 시안 시트:  python compose_insignia.py <renders 폴더> <출력 폴더>
import sys, json
from PIL import Image, ImageDraw, ImageFont
R, O = sys.argv[1], sys.argv[2]
F, FR = 'C:/Windows/Fonts/malgunbd.ttf', 'C:/Windows/Fonts/malgun.ttf'
def font(sz, b=True): return ImageFont.truetype(F if b else FR, sz)
BAR, INK, SUB, WARN = (22, 30, 38), (245, 245, 240), (170, 185, 195), (240, 150, 100)
rep = json.load(open(f'{R}/I_report.json', encoding='utf-8'))
KEYS = ('archipelago', 'channel', 'open', 'inland')
NOTE = {
    'archipelago': '깃발 ★ — 올리브 바탕 · 깃대 쪽 적 붉은 띠 · 크림 별 / 상부 구조물 옆벽에 같은 별',
    'channel': '깃발 ≫ — 짙은 회색 바탕 · 겹화살은 선수 쪽을 가리킴 / 상부 구조물 옆벽에 같은 화살',
    'open': '깃발 ⊕ — 청회색 바탕 · 고리와 십자 / 상부 구조물 옆벽에 같은 고리',
    'inland': '깃발 ⚙ — 회색 바탕 · 톱니 / 상부 구조물 옆벽에 같은 톱니',
}
ships = rep['ships']

def label(d, x, y, text, sz=15):
    w = d.textlength(text, font=font(sz))
    d.rounded_rectangle((x - w / 2 - 6, y - 12, x + w / 2 + 6, y + 12), 6, fill=(15, 20, 26))
    d.text((x, y), text, font=font(sz), fill=INK, anchor='mm')

rows = []
for k in KEYS:
    main = Image.open(f'{R}/I_{k}.png').convert('RGB').resize((1280, 720), Image.LANCZOS)
    d = ImageDraw.Draw(main)
    for text, x, y in rep[k]['labels']:
        label(d, int(x * 0.8), int(y * 0.8) - 30, text)
    side = Image.new('RGB', (640, 720), BAR)
    side.paste(Image.open(f'{R}/I_{k}_close.png').convert('RGB').resize((640, 360), Image.LANCZOS), (0, 0))
    small = Image.open(f'{R}/I_{k}_close_small.png').convert('RGB').crop((160, 90, 640, 360)).resize((320, 180), Image.LANCZOS)
    side.paste(small, (0, 360))
    ds = ImageDraw.Draw(side)
    ds.text((332, 372), '미사일정 가까이', font=font(16), fill=SUB)
    ds.text((332, 398), '(상부 옆벽이 짧고 낮아', font=font(14, False), fill=SUB)
    ds.text((332, 418), ' 문장 0.4m가 안 들어감 → 깃발만)', font=font(14, False), fill=SUB)
    ds.text((20, 552), '1080p 전투 화면에서 크기(가로×세로 px)', font=font(17), fill=INK)
    y = 582
    for name in ('EnemyModernCorvette', 'EnemyPccCorvette', 'EnemyMissileBoat', 'EnemyFastBoat'):
        p = rep[k]['px'][name]
        fl = '×'.join(map(str, p['flag_px']))
        hu = '×'.join(map(str, p['hull_px'])) if p['hull_px'] else '없음(깃발만)'
        ds.text((20, y), f"{ships[name]['label']}", font=font(15), fill=SUB)
        ds.text((170, y), f'깃발 {fl}', font=font(15, False), fill=INK)
        ds.text((330, y), f'상부 문장 {hu}', font=font(15, False), fill=INK if p['hull_px'] and p['hull_px'][0] >= 14 else WARN)
        y += 30
    label(ds, 110, 26, '현대식 초계함 가까이', 16)
    row = Image.new('RGB', (1920, 790), (10, 14, 18))
    hd = ImageDraw.Draw(row)
    hd.rectangle((0, 0, 1920, 70), fill=BAR)
    hd.text((22, 10), rep[k]['label'], font=font(28), fill=INK)
    hd.text((22, 44), NOTE[k], font=font(17, False), fill=SUB)
    row.paste(main, (0, 70)); row.paste(side, (1280, 70))
    rows.append(row)
H = sum(r.height for r in rows) + 6 * (len(rows) - 1)
sheet = Image.new('RGB', (1920, H), (10, 14, 18)); yy = 0
for r in rows: sheet.paste(r, (0, yy)); yy += r.height + 6
sheet.save(f'{O}/07_enemy_insignia.png'); print(sheet.size)

# 실제 전투 화면(1080p, 거리 72) 픽셀 그대로 2배 — 초계함 2척 부분
crops = []
for k in KEYS:
    ax, ay = rep[k]['battle_anchor']
    im = Image.open(f'{R}/I_{k}_battle.png').convert('RGB')
    c = im.crop((ax - 560, ay - 200, ax + 240, ay + 130))
    c = c.resize((c.width * 2, c.height * 2), Image.NEAREST)
    d = ImageDraw.Draw(c)
    lab = rep[k]['label'] + ' — 1080p 실제 픽셀 2배 확대'
    d.rounded_rectangle((10, 10, 24 + d.textlength(lab, font=font(22)), 48), 6, fill=BAR)
    d.text((17, 29), lab, font=font(22), fill=INK, anchor='lm')
    crops.append(c)
W, Hc = crops[0].size
g = Image.new('RGB', (W * 2 + 6, Hc * 2 + 6 + 60), (10, 14, 18))
for i, c in enumerate(crops):
    g.paste(c, ((i % 2) * (W + 6), 60 + (i // 2) * (Hc + 6)))
d = ImageDraw.Draw(g)
d.text((20, 30), '왼쪽 = 초계함(14m) · 오른쪽 = 현대식 초계함(20m). 깃발 48~50px · 상부 구조물 옆벽 문장 16~17×10px(선체 옆면일 때 12×7px의 약 2배 면적).',
       font=font(22), fill=INK, anchor='lm')
g.save(f'{O}/08_enemy_insignia_battle.png'); print(g.size)
