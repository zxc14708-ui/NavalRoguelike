# 렌더 결과를 비교 시트 · GIF로 묶는다:  python compose.py <renders 폴더> <출력 폴더>
import sys, os
from PIL import Image, ImageDraw, ImageFont
R, O = sys.argv[1], sys.argv[2]
F = 'C:/Windows/Fonts/malgunbd.ttf'; FR = 'C:/Windows/Fonts/malgun.ttf'
def font(sz, bold=True): return ImageFont.truetype(F if bold else FR, sz)
BAR, INK, SUB = (22, 30, 38), (245, 245, 240), (170, 185, 195)

def panel(img, title, sub, w):
    img = img.resize((w, int(img.height * w / img.width)), Image.LANCZOS)
    hb = 78
    out = Image.new('RGB', (w, img.height + hb), BAR)
    out.paste(img, (0, hb))
    d = ImageDraw.Draw(out)
    d.text((22, 10), title, font=font(28), fill=INK)
    d.text((22, 46), sub, font=font(18, False), fill=SUB)
    return out

def stack(ps, path):
    W = max(p.width for p in ps); H = sum(p.height for p in ps) + 6 * (len(ps) - 1)
    s = Image.new('RGB', (W, H), (10, 14, 18)); y = 0
    for p in ps: s.paste(p, (0, y)); y += p.height + 6
    s.save(path); print(path, s.size)

# 1) 스타일 비교
stack([
    panel(Image.open(f'{R}/A_current.png'), 'A · 지금 그대로', '게임 재질 색 · 부드러운 명암 · 해안 물빛 그라데이션 (Unity 재질 값을 그대로 옮김)', 1280),
    panel(Image.open(f'{R}/B_flat.png'), 'B · 면 단위 명암만', '모델·색은 그대로, 셰이더에서 면 법선만 사용 — 바위·경사면만 달라지고 평평한 섬 윗면은 거의 같다', 1280),
    panel(Image.open(f'{R}/C_flat_palette.png'), 'C · 면 단위 명암 + 팔레트  (추천)', '팔레트 32색 · 지형 높이 띠(젖은 모래/모래/풀 2톤/절벽) · 물빛 2단 + 포말선 · 각진 항적 · 깊은 물 얼룩', 1280),
], f'{O}/01_style_compare.png')

# 2) 해역 테마(같은 섬 · 팔레트 줄만 교체 + 식생 교체)
th = [('archipelago', '1 군도 · 열대', '야자수 · 밝은 모래 · 청록 물'), ('channel', '2 좁은 수로 · 온대 피오르', '침엽수 · 회색 모래 · 짙은 회녹 물'),
      ('open', '3 개방해역 · 환초', '흰 모래 · 넓은 옥색 얕은 물 · 짙은 청색 바다'), ('inland', '4 내해 · 공업 지대', '식생 줄임 · 탁한 물 · 유정 플랫폼')]
ps = [panel(Image.open(f'{R}/T_{k}.png'), t, s, 960) for k, t, s in th]
W, H = ps[0].width, ps[0].height
s = Image.new('RGB', (W * 2 + 6, H * 2 + 6), (10, 14, 18))
for i, p in enumerate(ps): s.paste(p, ((i % 2) * (W + 6), (i // 2) * (H + 6)))
s.save(f'{O}/02_region_themes.png'); print('themes', s.size)

# 3) 상호작용 — 번호 표시 + 범례
img = Image.open(f'{R}/D_interaction_raw.png').convert('RGB')
d = ImageDraw.Draw(img)
labels = [l.rstrip('\n').split('\t') for l in open(f'{R}/D_labels.txt', encoding='utf-8')]
for k, x, y, txt in labels:
    x, y = int(x), int(y) - 28
    d.ellipse((x - 19, y - 19, x + 19, y + 19), fill=(230, 60, 40), outline=(255, 255, 255), width=3)
    d.text((x, y), k, font=font(24), fill=(255, 255, 255), anchor='mm')
leg = Image.new('RGB', (600, img.height), BAR)
dl = ImageDraw.Draw(leg)
dl.text((24, 22), '상호작용 시안', font=font(30), fill=INK)
dl.text((24, 66), '같은 장면에서 기지 섬을 공격한 뒤', font=font(18, False), fill=SUB)
y = 120
kinds = {'1': '전투 효과', '2': '전투 효과', '3': '전투 효과', '4': '반응 연출', '5': '반응 연출', '6': '반응 연출'}
for k, _, _, txt in labels:
    dl.ellipse((24, y, 58, y + 34), fill=(230, 60, 40)); dl.text((41, y + 17), k, font=font(20), fill=(255, 255, 255), anchor='mm')
    dl.text((72, y - 2), txt, font=font(20), fill=INK)
    dl.text((72, y + 26), kinds[k], font=font(15, False), fill=(240, 170, 90) if kinds[k] == '전투 효과' else SUB)
    y += 78
dl.text((24, y + 20), '전투 효과 = 기지 역할(레이더/보급/연료)과 묶인 보상·약화', font=font(16, False), fill=SUB)
dl.text((24, y + 46), '반응 연출 = 판정 없음 (Explosions counted:false 규칙)', font=font(16, False), fill=SUB)
dl.text((24, y + 72), '파괴는 부품 단위로 미리 쪼갠 로우폴리 조각으로', font=font(16, False), fill=SUB)
out = Image.new('RGB', (img.width + leg.width, img.height)); out.paste(img, (0, 0)); out.paste(leg, (img.width, 0))
out.save(f'{O}/03_interaction.png'); print('interaction', out.size)

# 4) 움직임 GIF
frames = []
names = sorted(os.listdir(f'{R}/motion'))
cap = '움직임 루프 — 야자수·풀 바람 · 레이더 회전 · 포대 선회 · 탐조등 훑기 · 부표 출렁임 · 어선 순회 · 갈매기 · 해안 포말 · 항적 흐름'
for n in names:
    im = Image.open(f'{R}/motion/{n}').convert('RGB')
    dd = ImageDraw.Draw(im)
    dd.rectangle((0, im.height - 34, im.width, im.height), fill=BAR)
    dd.text((12, im.height - 17), cap, font=font(14, False), fill=INK, anchor='lm')
    frames.append(im.convert('P', palette=Image.ADAPTIVE, colors=200))
frames[0].save(f'{O}/04_motion.gif', save_all=True, append_images=frames[1:], duration=90, loop=0, optimize=True)
print('gif', len(frames), os.path.getsize(f'{O}/04_motion.gif'))
