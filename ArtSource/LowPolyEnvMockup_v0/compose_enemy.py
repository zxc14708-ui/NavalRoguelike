# 해역별 적 도색 시안 시트:  python compose_enemy.py <renders 폴더> <출력 폴더>
import sys, json
from PIL import Image, ImageDraw, ImageFont
R, O = sys.argv[1], sys.argv[2]
F, FR = 'C:/Windows/Fonts/malgunbd.ttf', 'C:/Windows/Fonts/malgun.ttf'
def font(sz, b=True): return ImageFont.truetype(F if b else FR, sz)
BAR, INK, SUB = (22, 30, 38), (245, 245, 240), (170, 185, 195)
rep = json.load(open(f'{R}/E_report.json', encoding='utf-8'))
NOTE = {
    'current': '모든 해역 같은 회색 · 적갈색 갑판 — 해역이 바뀌어도 적은 같아 보인다',
    'archipelago': '짙은 녹청 선체 · 올리브 띠 무늬 상부 구조 · 문장 ★ — 섬 그늘의 연안 함대',
    'channel': '밝은 회녹 · 검은 얼룩 · 문장 ≫ — 어두운 물 위에서 밝게 떠 보이게',
    'open': '밝은 회청 · 대각선 착시 무늬 · 문장 ⊕ — 원양 정규 함대',
    'inland': '모래색 · 녹 얼룩 · 덧댄 판 · 문장 ⚙ — 개조선이 섞인 공업 세력',
}
rows = []
for k in ('current', 'archipelago', 'channel', 'open', 'inland'):
    main = Image.open(f'{R}/E_{k}.png').convert('RGB').resize((1280, 720), Image.LANCZOS)
    d = ImageDraw.Draw(main)
    for label, x, y in rep[k]['labels']:
        x, y = int(x * 0.8), int(y * 0.8) - 18
        w = d.textlength(label, font=font(15))
        d.rounded_rectangle((x - w / 2 - 6, y - 12, x + w / 2 + 6, y + 12), 6, fill=(15, 20, 26))
        d.text((x, y), label, font=font(15), fill=INK, anchor='mm')
    close = Image.open(f'{R}/E_{k}_close.png').convert('RGB').resize((640, 360), Image.LANCZOS)
    side = Image.new('RGB', (640, 720), BAR)
    side.paste(close, (0, 0))
    ds = ImageDraw.Draw(side)
    ds.text((20, 380), '현대식 초계함 가까이', font=font(18), fill=SUB)
    hv, dv = rep[k]['hull_vs_water'], rep[k]['deck_vs_water']
    ds.text((20, 420), f'선체 ↔ 물 명도 차 {int(hv * 100)}%', font=font(20), fill=INK if hv >= 0.25 else (240, 120, 90))
    ds.text((20, 452), f'갑판 ↔ 물 명도 차 {int(dv * 100)}% (색상으로 구분)', font=font(20, False), fill=SUB)
    ds.text((20, 500), '고정: 적갈색 갑판 · 무장 · 붉은 포인트 · 실루엣', font=font(16, False), fill=SUB)
    ds.text((20, 526), '해역별: 선체 · 상부 구조 색, 무늬, 갑판 문장', font=font(16, False), fill=SUB)
    row = Image.new('RGB', (1920, 790), (10, 14, 18))
    hd = ImageDraw.Draw(row)
    hd.rectangle((0, 0, 1920, 70), fill=BAR)
    hd.text((22, 10), rep[k]['label'], font=font(28), fill=INK)
    hd.text((22, 44), NOTE[k], font=font(17, False), fill=SUB)
    row.paste(main, (0, 70)); row.paste(side, (1280, 70))
    rows.append(row)
H = sum(r.height for r in rows) + 6 * (len(rows) - 1)
sheet = Image.new('RGB', (1920, H), (10, 14, 18)); y = 0
for r in rows: sheet.paste(r, (0, y)); y += r.height + 6
sheet.save(f'{O}/05_enemy_region_paint.png'); print(sheet.size)
# 한눈 비교: 해역 4종 가까이 2×2
cl = [Image.open(f'{R}/E_{k}_close.png').convert('RGB') for k in ('archipelago', 'channel', 'open', 'inland')]
g = Image.new('RGB', (1606, 906), (10, 14, 18))
for i, im in enumerate(cl):
    x, y = (i % 2) * 806, (i // 2) * 456
    g.paste(im, (x, y)); d = ImageDraw.Draw(g)
    lab = rep[('archipelago', 'channel', 'open', 'inland')[i]]['label']
    d.rounded_rectangle((x + 10, y + 10, x + 20 + d.textlength(lab, font=font(20)), y + 44), 6, fill=BAR)
    d.text((x + 15, y + 27), lab, font=font(20), fill=INK, anchor='lm')
g.save(f'{O}/06_enemy_region_close.png'); print(g.size)
