# 로드뷰에서 본 용인 상가 외벽 종류를 텍스처로 그린다(알파 = 매끄러움: 유리 0.9, 벽 0.15).
#   python -X utf8 Tools/Models/facades.py   → Assets/BusLicenseSim/Resources/Tex/fac_*.png
# 한 장 = 가로 12.8 m × 2층(층 높이 3.6 m). 1층 가게(fac_shop)는 가로 12.8 m × 한 층(4.5 m).
import os, random
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/BusLicenseSim/Resources/Tex')
W, H = 1024, 576          # 12.8 m × 7.2 m → 80 px/m
PX = W / 12.8
rng = random.Random(5)


def m(x): return int(round(x * PX))


def noise(w, h, scale, amp, seed):
    r = np.random.default_rng(seed); a = r.random((max(2, h // scale), max(2, w // scale)))
    a = np.array(Image.fromarray((a * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), dtype=np.float32) / 255.0
    return (a - 0.5) * amp


def finish(img, gloss, name, grime=0.05, seed=1):
    a = np.asarray(img, dtype=np.float32)
    n = noise(img.width, img.height, 40, grime, seed)[..., None] + noise(img.width, img.height, 6, grime * 0.5, seed + 1)[..., None]
    a = np.clip(a * (1 + n), 0, 255).astype(np.uint8)
    out = Image.fromarray(a).convert('RGBA'); out.putalpha(gloss); out.save(os.path.join(OUT, name + '.png')); print(name, out.size)


def glass_rect(d, g, x0, y0, x1, y1, base, rows=1, cols=1, frame=(80, 84, 88), fw=0.06, refl=True):
    """유리창: 위가 밝은 하늘 반사, 창틀."""
    for yy in range(y0, y1):
        t = (yy - y0) / max(1, y1 - y0)
        c = tuple(int(base[i] * (1.25 - 0.45 * t) + (25 if refl and t < 0.35 else 0)) for i in range(3))
        d.line([(x0, yy), (x1 - 1, yy)], fill=c)
    g.rectangle([x0, y0, x1 - 1, y1 - 1], fill=235)
    f = max(1, m(fw))
    for k in range(cols + 1):
        x = x0 + (x1 - x0) * k // cols; d.rectangle([x - f // 2, y0, x + f // 2, y1], fill=frame); g.rectangle([x - f // 2, y0, x + f // 2, y1], fill=120)
    for k in range(rows + 1):
        y = y0 + (y1 - y0) * k // rows; d.rectangle([x0, y - f // 2, x1, y + f // 2], fill=frame); g.rectangle([x0, y - f // 2, x1, y + f // 2], fill=120)


def panels(d, color, jx, jy, joint, x0=0, y0=0, x1=W, y1=H):
    d.rectangle([x0, y0, x1, y1], fill=color)
    x = x0
    while x < x1: d.line([(x, y0), (x, y1)], fill=joint, width=2); x += m(jx)
    y = y0
    while y < y1: d.line([(x0, y), (x1, y)], fill=joint, width=2); y += m(jy)


def new():
    img = Image.new('RGB', (W, H)); g = Image.new('L', (W, H), 40); return img, ImageDraw.Draw(img), g, ImageDraw.Draw(g)


FL = H // 2  # 한 층 높이(px) — 그림 위가 위층


def alu():
    """회색 알루미늄 복합판(1.2 × 0.9 m) + 층마다 가로로 긴 창(파란 유리)."""
    img, d, g, gd = new(); panels(d, (178, 182, 186), 1.2, 0.9, (140, 144, 148)); gd.rectangle([0, 0, W, H], fill=70)
    for f in range(2):
        y = f * FL; glass_rect(d, gd, m(0.6), y + m(1.0), m(12.2), y + m(2.7), (60, 92, 128), 1, 8, (95, 99, 104))
    finish(img, g, 'fac_alu', 0.05, 2)


def stone():
    """갈색 돌판(1.2 × 0.6 m) 기둥과 층마다 초록 유리 띠."""
    img, d, g, gd = new(); panels(d, (150, 124, 100), 1.2, 0.6, (122, 100, 82)); gd.rectangle([0, 0, W, H], fill=50)
    for f in range(2):
        y = f * FL
        for x0 in (0.9, 7.3): glass_rect(d, gd, m(x0), y + m(0.75), m(x0 + 4.6), y + m(2.95), (58, 104, 96), 1, 3, (70, 74, 72))
    finish(img, g, 'fac_stone', 0.07, 3)


def glassblue():
    """파란 유리 커튼월: 1.6 m 칸, 층마다 어두운 띠(바닥 슬래브)."""
    img, d, g, gd = new()
    for f in range(2):
        y = f * FL; glass_rect(d, gd, 0, y, W, y + FL, (52, 98, 150), 2, 8, (150, 156, 162), 0.07)
        d.rectangle([0, y + FL - m(0.75), W, y + FL], fill=(40, 62, 92)); gd.rectangle([0, y + FL - m(0.75), W, y + FL], fill=200)
    finish(img, g, 'fac_glassblue', 0.03, 4)


def white():
    """흰 금속판(1.2 × 0.6 m) + 짙은 회색 창틀의 네모 창(2.4 × 1.6 m)."""
    img, d, g, gd = new(); panels(d, (232, 233, 233), 1.2, 0.6, (205, 207, 208)); gd.rectangle([0, 0, W, H], fill=60)
    for f in range(2):
        y = f * FL
        for x0 in (0.8, 4.0, 7.2, 10.4): glass_rect(d, gd, m(x0), y + m(1.0), m(x0 + 2.4), y + m(2.6), (70, 96, 102), 1, 2, (70, 72, 76), 0.08)
    finish(img, g, 'fac_white', 0.04, 5)


def plaster():
    """흰 도장 벽 + 작은 네모 창(근린생활 빌라)."""
    img, d, g, gd = new(); d.rectangle([0, 0, W, H], fill=(224, 220, 210)); gd.rectangle([0, 0, W, H], fill=25)
    for f in range(2):
        y = f * FL
        for x0 in (1.0, 3.6, 6.6, 9.6): glass_rect(d, gd, m(x0), y + m(1.0), m(x0 + 1.8), y + m(2.5), (80, 92, 96), 1, 2, (200, 200, 196), 0.06)
        d.rectangle([0, y + FL - m(0.25), W, y + FL], fill=(196, 192, 184))
    finish(img, g, 'fac_plaster', 0.08, 6)


def brick():
    img, d, g, gd = new(); d.rectangle([0, 0, W, H], fill=(150, 86, 66)); gd.rectangle([0, 0, W, H], fill=20)
    bw, bh = m(0.21), m(0.065)
    for r in range(0, H, bh):
        off = (r // bh % 2) * bw // 2
        for x in range(-off, W, bw):
            c = rng.randint(-14, 14); d.rectangle([x + 1, r + 1, x + bw - 1, r + bh - 1], fill=(150 + c, 84 + c // 2, 64 + c // 2))
    for f in range(2):
        y = f * FL
        for x0 in (1.0, 4.4, 7.8, 11.0): glass_rect(d, gd, m(x0), y + m(1.0), m(x0 + 1.6), y + m(2.6), (70, 84, 90), 1, 2, (230, 230, 226), 0.07)
    finish(img, g, 'fac_brick', 0.05, 7)


def shop():
    """1층 가게: 3.2 m 칸마다 유리 진열창과 출입문, 위에 색 간판 띠(글자 없음). 12.8 m × 4.5 m."""
    h = int(4.5 * PX); img = Image.new('RGB', (W, h)); g = Image.new('L', (W, h), 60); d = ImageDraw.Draw(img); gd = ImageDraw.Draw(g)
    d.rectangle([0, 0, W, h], fill=(120, 122, 124))
    signs = [(250, 205, 40), (40, 90, 170), (210, 50, 45), (245, 245, 240), (110, 60, 150), (40, 140, 80), (240, 130, 30), (30, 30, 34)]
    for k in range(4):
        x0, x1 = m(k * 3.2) + m(0.15), m((k + 1) * 3.2) - m(0.15)
        c = signs[(k * 3 + 1) % len(signs)]
        d.rectangle([x0, m(0.25), x1, m(1.15)], fill=c); gd.rectangle([x0, m(0.25), x1, m(1.15)], fill=110)
        d.rectangle([x0 + m(0.3), m(0.5), x0 + m(1.0), m(0.9)], fill=tuple(255 - v for v in c))  # 간판의 그림 자리(글자 대신 무늬)
        glass_rect(d, gd, x0, m(1.4), x1, h - m(0.1), (70, 86, 92), 1, 3, (52, 54, 58), 0.07, refl=False)
        # 진열창 안쪽(밝은 가게 안)
        d.rectangle([x0 + m(0.2), m(2.6), x1 - m(0.2), h - m(0.3)], fill=(150, 146, 132))
        if k % 2 == 0: d.rectangle([x1 - m(1.1), m(1.6), x1 - m(0.2), h - m(0.1)], fill=(40, 46, 50))  # 출입문
    img = img.filter(ImageFilter.SMOOTH)
    out = img.convert('RGBA'); out.putalpha(g); out.save(os.path.join(OUT, 'fac_shop.png')); print('fac_shop', out.size)


os.makedirs(OUT, exist_ok=True)
alu(); stone(); glassblue(); white(); plaster(); brick(); shop()
