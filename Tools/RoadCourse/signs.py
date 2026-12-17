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

# 시험장 출발 장소의 안내판(글은 공단 A·C코스 영상에서 읽은 것, 기관 표장은 넣지 않는다)
def plate(name, W, H, bg, rows, edge=None, shape=None):
    im = Image.new('RGB', (W, H), bg); d = ImageDraw.Draw(im)
    if edge: d.rectangle([6, 6, W - 7, H - 7], outline=edge, width=8)
    for txt, x, y, sz, col in rows: d.text((x * W, y * H), txt, font=ImageFont.truetype(F, sz), fill=col, anchor='mm', align='center', spacing=10)
    if shape: shape(d, W, H)
    im.save(os.path.join(OUT, name + '.png'))
w_, k_, r_ = (250, 250, 248), (24, 28, 60), (205, 30, 34)
def arrow(d, W, H): d.line([(.78 * W, .34 * H), (.78 * W, .20 * H), (.32 * W, .20 * H)], fill=(240, 190, 40), width=26); d.polygon([(.12 * W, .20 * H), (.36 * W, .11 * H), (.36 * W, .29 * H)], fill=(240, 190, 40))
def nopark(d, W, H): d.ellipse([.3 * W, .06 * H, .7 * W, .33 * H], fill=(24, 84, 170), outline=r_, width=14); d.text((.5 * W, .195 * H), 'P', font=ImageFont.truetype(F, 84), fill=w_, anchor='mm'); d.line([(.36 * W, .1 * H), (.64 * W, .29 * H)], fill=r_, width=14)
plate('도로주행교양실', 1024, 152, (22, 128, 82), [('도 로 주 행  교 양 실', .5, .5, 100, w_)])
plate('민원실', 320, 480, (20, 62, 120), [('민\n원\n실', .5, .66, 88, w_)], w_, arrow)
plate('도로주행출발', 320, 320, (24, 92, 60), [('도로주행\n출  발', .5, .5, 64, w_)], w_)
plate('교양실안내', 360, 440, (36, 112, 160), [('도로주행\n교양실 →', .5, .28, 60, w_), ('1종 보통\n2종 보통', .5, .7, 46, w_)])
plate('주차금지', 320, 480, w_, [('주\n차\n금\n지', .5, .67, 66, (30, 60, 140))], (70, 150, 205), nopark)
plate('정문', 320, 480, w_, [('용인\n운전면허\n시험장', .5, .5, 68, k_)], (70, 150, 205))
plate('시험용차량외', 280, 520, (236, 244, 250), [('시험용\n차량 외', .5, .24, 60, k_), ('출입\n금지', .5, .66, 96, r_)], (60, 130, 200))
def course(d, W, H): d.line([(60, 330), (200, 300), (330, 210), (470, 190), (560, 110), (700, 90)], fill=(90, 60, 160), width=10); [d.ellipse([x - 12, y - 12, x + 12, y + 12], fill=r_) for x, y in ((60, 330), (700, 90))]
plate('코스안내', 768, 460, w_, [('도로주행 코스 안내', .5, .08, 46, (20, 110, 80))], (120, 130, 130), course)
plate('시험안내', 768, 460, w_, [('시험 안내', .5, .1, 52, (20, 110, 80)), ('안전벨트 착용\n출발 전 좌우 확인\n음성 안내에 따라 주행', .5, .58, 46, k_)], (120, 130, 130))
print('centre plates')
