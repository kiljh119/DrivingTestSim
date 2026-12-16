# 교차로 이름판(파란 바탕 흰 글씨): Resources/Tex/signs/<교차로 이름>.png
import os, sys
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import course_a as A
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/BusLicenseSim/Resources/Tex/signs')
F = 'C:/Windows/Fonts/malgunbd.ttf'
for i, j in enumerate(A.JUNC):
    if '미확인' in j[0]: continue
    nm = j[0].rstrip('0123456789')  # 어정가구단지1 → 어정가구단지
    W, H = 512, 128; im = Image.new('RGB', (W, H), (0, 82, 164)); d = ImageDraw.Draw(im)
    d.rounded_rectangle([5, 5, W - 6, H - 6], 10, outline=(255, 255, 255), width=5)
    sz = 78
    while True:
        f = ImageFont.truetype(F, sz); w = d.textlength(nm, font=f)
        if w < W - 50 or sz < 30: break
        sz -= 2
    d.text((W / 2, H / 2 + 2), nm, font=f, fill=(255, 255, 255), anchor='mm')
    im.save(os.path.join(OUT, j[0] + '.png'))
print('signs', len(A.JUNC))

# 지하차도 입구 이름판(흰 바탕 검은 글씨, 로드뷰 2026-07)
W, H = 1024, 128; im = Image.new('RGB', (W, H), (236, 234, 226)); d = ImageDraw.Draw(im); nm = '강 남 대 지 하 차 도'
f = ImageFont.truetype(F, 84); d.text((W / 2, H / 2 + 2), nm, font=f, fill=(28, 28, 30), anchor='mm')
im.save(os.path.join(OUT, '강남대지하차도.png')); print('tunnel plate')
