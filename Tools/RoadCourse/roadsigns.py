# 길가·머리 위 도로 표지판: 그림(Tex/signs/r_*.png)과 배치표(Resources/Road/signs_a.txt)
#   python roadsigns.py <make.py 에 준 자료 폴더>   (make.py 를 먼저 돌려 out.pkl 이 있어야 한다)
# 글과 자리는 도로교통공단 용인 도로주행 A·B·D코스 공식 영상에서 읽었다. 흐려서 읽지 못한 표지판은 넣지 않았다.
# 영상은 2020년 무렵이라 속도 표지(60)는 지금의 제한 50 으로 바꿔 둔다.
import os, sys, pickle, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); RES = os.path.join(HERE, '../../Assets/BusLicenseSim/Resources'); OUT = os.path.join(RES, 'Tex/signs')
FB = 'C:/Windows/Fonts/malgunbd.ttf'; BL, GR, WH, YE, RD, BK = (0, 84, 178), (0, 112, 72), (250, 250, 250), (250, 190, 30), (206, 26, 34), (24, 24, 26)
fnt = lambda z: ImageFont.truetype(FB, z)
def fit(d, s, w, z):
    while z > 14 and max(d.textlength(q, font=fnt(z)) for q in s.split('\n')) > w: z -= 2
    return fnt(z)
def T(d, x, y, s, w, z, col=WH): d.multiline_text((x, y), s, font=fit(d, s, w, z), fill=col, anchor='mm', align='center', spacing=6)
def panel(W, H, bg=BL):
    im = Image.new('RGB', (W, H), bg); d = ImageDraw.Draw(im); d.rounded_rectangle([6, 6, W - 7, H - 7], 16, outline=WH, width=6); return im, d
def arrow(d, x, y, a, L, w=18, col=WH):
    """(x, y) 가운데, a 방향(도, 0 위·90 오른쪽)으로 길이 L 화살표"""
    r = math.radians(a); ux, uy = math.sin(r), -math.cos(r); px, py = -uy, ux; hx, hy = x + ux * L / 2, y + uy * L / 2; h = w * 1.5
    d.line([(x - ux * L / 2, y - uy * L / 2), (hx - ux * h, hy - uy * h)], fill=col, width=w); d.polygon([(hx, hy), (hx - ux * h * 1.2 + px * h * .9, hy - uy * h * 1.2 + py * h * .9), (hx - ux * h * 1.2 - px * h * .9, hy - uy * h * 1.2 - py * h * .9)], fill=col)
def chev(d, x, y, s, r): d.line([(x + s * r * .5, y - r), (x - s * r * .5, y), (x + s * r * .5, y + r)], fill=WH, width=13, joint='curve')
SIGN = {}
def save(n, im, w, h): im.save(os.path.join(OUT, 'r_' + n + '.png')); SIGN[n] = (w, h)
def street(n, tabs, left, right=None, dist=None, only=None):
    """머리 위 도로명 안내: 위 초록 칸 셋(왼쪽·직진·오른쪽), 아래 파란 칸에 도로 이름과 꺾쇠"""
    W, H = 1024, 340; im, d = panel(W, H); d.rectangle([14, 14, W - 15, 104], fill=GR)
    if not any(tabs): d.rectangle([14, 14, W - 15, 104], fill=BL)
    for i, t in enumerate(tabs):
        if not t: continue
        x = 14 + (W - 28) * (i + .5) / 3; arrow(d, x - 140, 60, (-90, 0, 90)[i], 40, 11); T(d, x + 24, 58, t, 250, 50)
        if i: d.line([(14 + (W - 28) * i / 3, 18), (14 + (W - 28) * i / 3, 100)], fill=WH, width=3)
    (ko, en) = left; b = H - 12 if not dist else H - 56
    if right:
        T(d, W * .27, 104 + (b - 104) * .40, ko, 400, 82); T(d, W * .27, 104 + (b - 104) * .82, en, 400, 40); T(d, W * .73, 104 + (b - 104) * .40, right[0], 400, 82); T(d, W * .73, 104 + (b - 104) * .82, right[1], 400, 40); d.line([(W / 2, 112), (W / 2, b)], fill=WH, width=3)
    else: T(d, W / 2, 104 + (b - 104) * .40, ko, 640, 96); T(d, W / 2, 104 + (b - 104) * .82, en, 640, 46)
    if only != 'R': chev(d, 46, 104 + (b - 104) / 2, 1, 36)
    if only != 'L': chev(d, W - 46, 104 + (b - 104) / 2, -1, 36)
    if dist: T(d, W / 2, H - 34, dist, 300, 42)
    save(n, im, 4.4, 1.46)
def simple(n, ko, en, a=None, foot='', W=720, H=420, bg=BL, w=2.4, h=1.4):
    im, d = panel(W, H, bg); side = a == 0
    T(d, W * (.58 if side else .5), H * .30, ko, W * (.72 if side else .9), 104); T(d, W * (.58 if side else .5), H * .54, en, W * (.72 if side else .9), 48)
    if side: arrow(d, W * .11, H * .5, 0, H * .56, 22); T(d, W * .58, H * .80, foot, W * .6, 56)
    elif a is not None: arrow(d, W * (.36 if foot else .5), H * .80, a, 150, 22); T(d, W * .66, H * .80, foot, W * .4, 70)
    else: T(d, W * .5, H * .80, foot, W * .6, 76)
    save(n, im, w, h)
def cross(n, left=None, right=None, up=None, dist=None, left_en='', right_en='', stem=True, w=3.6, h=2.2, second=None):
    """갈림길 그림 안내(세로 길 + 왼쪽·오른쪽 가지)"""
    W, H = 900, 550; im, d = panel(W, H); x = W * (.5 if left and right else .72 if left else .28); y = H * .5
    d.line([(x, H - 70 if dist else H - 40), (x, 90 if stem else y)], fill=WH, width=26)
    if stem: arrow(d, x, 96, 0, 110, 26)
    if left: d.line([(x - 120, y), (x, y)], fill=WH, width=24); T(d, (x - 120) / 2 + 12, y - 26, left, x - 160, 82); T(d, (x - 120) / 2 + 12, y + 40, left_en, x - 160, 38)
    if right: d.line([(x, y), (x + 120, y)], fill=WH, width=24); T(d, (x + 120 + W) / 2 - 12, y - 26, right, W - x - 160, 82); T(d, (x + 120 + W) / 2 - 12, y + 40, right_en, W - x - 160, 38)
    if second: d.line([(x, y + 130), (x + 120, y + 130)], fill=WH, width=18); T(d, (x + 120 + W) / 2 - 12, y + 130, second, W - x - 160, 52)
    if up: d.rounded_rectangle([x + (40 if x < W * .6 else -330), 26, x + (330 if x < W * .6 else -40), 96], 10, fill=GR, outline=WH, width=3); T(d, x + (185 if x < W * .6 else -185), 60, up, 260, 48)
    if dist: T(d, x - 110 if left else x + 110, H - 48, dist, 190, 52)
    save(n, im, w, h)
def lane(n, ko, en, sub=None, tab=None):
    W, H = 480, 400; im, d = panel(W, H); top = 14
    if tab: d.rectangle([14, 14, W - 15, 84], fill=GR); T(d, W / 2, 48, tab, 420, 46); top = 84
    T(d, W / 2, top + 62, ko, 430, 92); T(d, W / 2, top + 128, en, 400, 40)
    if sub: T(d, W / 2, top + 172, sub, 400, 44)
    arrow(d, W / 2, H - 66, 180, 88, 20); save(n, im, 2.7, 2.25)
def disc(n, draw, w=.9):
    S = 512; im = Image.new('RGBA', (S, S), (255, 255, 255, 0)); d = ImageDraw.Draw(im); draw(d, S); save('@' + n, im, w, w)
def uturn(d, S):
    d.ellipse([4, 4, S - 5, S - 5], fill=WH); d.ellipse([18, 18, S - 19, S - 19], fill=(0, 72, 168)); d.arc([160, 120, 352, 312], 180, 360, fill=WH, width=52); d.line([(326, 214), (326, 400)], fill=WH, width=52); d.line([(186, 214), (186, 300)], fill=WH, width=52); d.polygon([(186, 392), (106, 280), (266, 280)], fill=WH)
def nostop(d, S):
    d.ellipse([4, 4, S - 5, S - 5], fill=WH); d.ellipse([16, 16, S - 17, S - 17], fill=RD); d.ellipse([66, 66, S - 67, S - 67], fill=(0, 72, 168)); d.line([(120, 120), (392, 392)], fill=RD, width=46); d.line([(392, 120), (120, 392)], fill=RD, width=46); d.text((S / 2, S / 2), '주정차금지', font=fnt(66), fill=WH, anchor='mm', stroke_width=4, stroke_fill=(0, 72, 168))
def height(d, S):
    d.ellipse([4, 4, S - 5, S - 5], fill=RD); d.ellipse([62, 62, S - 63, S - 63], fill=WH); d.text((S / 2, S / 2), '4.5m', font=fnt(130), fill=BK, anchor='mm'); d.polygon([(S / 2 - 44, 92), (S / 2 + 44, 92), (S / 2, 150)], fill=BK); d.polygon([(S / 2 - 44, 420), (S / 2 + 44, 420), (S / 2, 362)], fill=BK)
def tri(inner):
    def f(d, S): d.polygon([(S / 2, 20), (S - 10, S - 50), (10, S - 50)], fill=RD); d.polygon([(S / 2, 96), (S - 74, S - 88), (74, S - 88)], fill=YE); inner(d, S)
    return f
def slow(d, S): d.polygon([(S / 2, S - 20), (S - 10, 50), (10, 50)], fill=RD); d.polygon([(S / 2, S - 96), (S - 74, 88), (74, 88)], fill=WH); d.text((S / 2, 146), '천천히', font=fnt(80), fill=BK, anchor='mm'); d.text((S / 2, 248), 'SLOW', font=fnt(62), fill=BK, anchor='mm')
def merge(d, S): d.line([(S / 2, 190), (S / 2, 400)], fill=BK, width=34); d.polygon([(S / 2, 150), (S / 2 - 44, 220), (S / 2 + 44, 220)], fill=BK); d.line([(S / 2 + 86, 392), (S / 2 + 8, 290)], fill=BK, width=26)
def plus(d, S): d.line([(S / 2, 190), (S / 2, 400)], fill=BK, width=40); d.line([(S / 2 - 92, 310), (S / 2 + 92, 310)], fill=BK, width=40)
def ped(d, S): d.ellipse([S / 2 - 24, 170, S / 2 + 24, 218], fill=BK); d.line([(S / 2, 222), (S / 2 - 8, 310)], fill=BK, width=36); d.line([(S / 2 - 8, 305), (S / 2 - 52, 400)], fill=BK, width=24); d.line([(S / 2 - 8, 305), (S / 2 + 44, 400)], fill=BK, width=24); d.line([(S / 2 - 50, 290), (S / 2, 236), (S / 2 + 54, 286)], fill=BK, width=20)

street('a1', ('기흥도서관', '기흥구청', '산양초교'), ('기흥로116번길', 'Giheung-ro 116beon-gil'), ('구갈로', 'Gugal-ro'))
street('a2', ('기흥구청', '구갈초등학교', '산양초교'), ('관곡로', 'Gwangok-ro')); street('a2d', ('기흥구청', '구갈초등학교', '산양초교'), ('관곡로', 'Gwangok-ro'), dist='150m')
street('a3', ('성남·수지구청', '기흥도서관', '기흥구청'), ('기흥로', 'Giheung-ro'))
street('a4', ('세종그랑시아', '용인시청', '기흥구청'), ('기흥로58번길', 'Giheung-ro 58beon-gil'), ('구갈로60번길', 'Gugal-ro 60beon-gil')); street('a4d', ('세종그랑시아', '용인시청', '기흥구청'), ('기흥로58번길', 'Giheung-ro 58beon-gil'), ('구갈로60번길', 'Gugal-ro 60beon-gil'), dist='100m')
street('a5', ('용인시청', '기흥역', '수원·신갈IC'), ('중부대로', 'Jungbu-daero'))
street('a6', ('수원IC', '용인시청', '용인한얼초교'), ('기흥역로', 'Giheungyeok-ro'), only='R'); street('b1', ('용인한얼초교', '수원·신갈IC', '수원CC'), ('기흥역로', 'Giheungyeok-ro'), only='L')
street('b2', ('기흥역', '수원·신갈IC', '기흥구청'), ('기흥역로', 'Giheungyeok-ro'), ('기흥로', 'Giheung-ro'))
street('b3', ('기흥구청', '신갈역', '세종그랑시아'), ('구갈로60번길', 'Gugal-ro 60beon-gil'), ('기흥로58번길', 'Giheung-ro 58beon-gil')); street('b3d', ('기흥구청', '신갈역', '세종그랑시아'), ('구갈로60번길', 'Gugal-ro 60beon-gil'), ('기흥로58번길', 'Giheung-ro 58beon-gil'), dist='200m')
street('a9', ('', '', ''), ('언동로', 'Eondong-ro'), only='L')
simple('knu', '강남대학교', 'Kangnam University', foot='3 km', bg=GR); simple('cityL', '용인시청', 'Yongin City Hall', -90, '6 km'); simple('cityL7', '용인시청', 'Yongin City Hall', -90, '7 km')
simple('police', '용인동부경찰서', 'Yongin Dongbu Police Station', 0, '', W=820); simple('yiu', '용인대학교', 'Yong In University', 0, '7.2 km', W=820)
simple('furn', '어정가구단지', 'Eojeong Furniture Town', -90, '', W=820)
cross('eojeong', '어정로', '이천·용인', None, '200m', 'Eojeong-ro', 'Icheon·Yongin'); cross('eondong', '언동로', None, None, '200m', 'Eondong-ro')
cross('gwangok', '관곡로', '흥덕4로', None, None, 'Gwangok-ro', 'Heungdeok 4-ro', second='용구대로'); cross('gwangokd', '관곡로', '흥덕4로', None, '120m', 'Gwangok-ro', 'Heungdeok 4-ro', second='용구대로')
def twin():
    W, H = 900, 400; im, d = panel(W, H); d.line([(W / 2, 14), (W / 2, H - 14)], fill=WH, width=4); arrow(d, 70, H / 2, 0, 220, 24); T(d, 270, 130, '구성', 260, 92); T(d, 270, 265, '동백', 260, 92); T(d, W * .75, 140, '초록마을', 380, 92); T(d, W * .75, 220, 'Chorok Maeul', 360, 42); arrow(d, W * .75, 312, 90, 190, 24); save('gusd', im, 3.6, 1.6)
twin()
def limit():
    W, H = 640, 460; im, d = panel(W, H); T(d, W / 2, 62, '차량운행제한', 420, 72); d.rectangle([28, 112, W - 29, 330], fill=(236, 226, 220)); T(d, W * .27, 180, '총중량 40t', 250, 56, BK); T(d, W * .27, 264, '축하중 10t', 250, 56, BK); T(d, W * .74, 160, '높이 4.0m', 230, 46, BK); T(d, W * .74, 222, '길이 16.7m', 230, 46, BK); T(d, W * .74, 284, '폭 2.5m', 230, 46, BK); T(d, W / 2, 392, '용 인 시 장', 360, 56); save('limit', im, 2.5, 1.8)
limit()
def tun():
    W, H = 800, 480; im, d = panel(W, H, GR); T(d, W / 2, 56, '전방 200m 강남대지하차도', 720, 62); T(d, W * .52, 128, '지하차도', 260, 52)
    for i in range(6): arrow(d, W * (.32 + .085 * i), 290, 180 if i < 2 else 0, 200, 17)
    T(d, W * .52, 430, '수원   수원·신갈', 420, 44); d.line([(W * .83, 420), (W * .83, 250)], fill=WH, width=18); arrow(d, W * .88, 250, 90, 90, 18); T(d, W * .90, 350, '구갈\n강남대', 120, 40)
    d.ellipse([40, 180, 200, 340], fill=RD); d.ellipse([62, 202, 178, 318], fill=WH); T(d, 120, 260, '4.5m', 108, 50, BK); save('tun200', im, 3.6, 2.16)
tun()
lane('jbT', '중부대로', 'Jungbu-daero', '(지하차도)', '수원·신갈IC'); lane('jbA', '중부대로', 'Jungbu-daero', '(지하차도)', '용인동부경찰서'); lane('gn', '강남로', 'Gangnam-ro', None, '구갈초등학교'); lane('gnB', '강남로', 'Gangnam-ro')
def flat(n, txt, W, H, bg, col, w, h, edge=None):
    im = Image.new('RGB', (W, H), bg); d = ImageDraw.Draw(im); d.rectangle([5, 5, W - 6, H - 6], outline=edge or col, width=6); T(d, W / 2, H / 2, txt, W - 40, int(H * .62), col); save(n, im, w, h)
flat('cam', '신호·과속 단속장비', 900, 150, YE, BK, 2.7, .45); flat('slowdn', '속도를 줄이시오', 720, 200, YE, BK, 2.2, .6); flat('danger', '과속위험', 720, 400, (20, 60, 140), WH, 2.4, 1.33)
disc('uturn', uturn); disc('nostop', nostop, .7); disc('h45', height, 1.0); disc('slow', slow, .95); disc('merge', tri(merge), .95); disc('plus', tri(plus), .95); disc('ped', tri(ped), .95)
def s50(d, S): d.ellipse([4, 4, S - 5, S - 5], fill=RD); d.ellipse([62, 62, S - 63, S - 63], fill=WH); d.text((S / 2, S / 2), '50', font=fnt(250), fill=BK, anchor='mm')
disc('s50', s50, .9)

# 배치: (코스, 출발점에서 m, 다는 방법, 그림...). A 머리 위 팔, R 길가 큰 판, P 길가 작은 표지, G 길을 가로지르는 문형식(왼쪽 차로부터)
PLACE = [
 ('A', 165, 'R', 'knu'), ('A', 476, 'A', 'a1'), ('A', 640, 'A', 'a2d'), ('A', 752, 'A', 'a2'), ('A', 985, 'A', 'a3'), ('A', 1440, 'A', 'a4d'), ('A', 1535, 'A', 'a4'), ('A', 1885, 'R', 'cityL'), ('A', 2122, 'A', 'a5'),
 ('A', 2315, 'R', 'police'), ('A', 2375, 'R', 'yiu'), ('A', 2470, 'A', 'a6'), ('A', 2665, 'R', 'police'), ('A', 2800, 'G', 'jbA', 'gn', 'jbA'), ('A', 3740, 'A', 'eojeong'), ('A', 4075, 'R', 'police'), ('A', 4200, 'R', 'limit'),
 ('A', 4470, 'R', 'furn'), ('A', 4655, 'A', 'gusd'), ('A', 4990, 'P', '@nostop'), ('A', 5190, 'A', 'eondong'), ('A', 5318, 'A', 'a9'),
 ('B', 90, 'P', '@nostop'), ('B', 300, 'P', '@nostop'), ('B', 480, 'P', '@nostop'), ('B', 690, 'P', '@nostop'), ('B', 760, 'P', '@nostop'), ('B', 1228, 'R', 'tun200'), ('B', 1340, 'G', 'jbT', 'jbT', 'jbT', 'gnB'),
 ('B', 2555, 'A', 'b1'), ('B', 2880, 'A', 'b2'), ('B', 3325, 'A', 'b3d'), ('B', 3525, 'A', 'b3'),
 ('D', 1235, 'R', 'cityL7'), ('D', 1300, 'P', '@ped', '@plus'), ('D', 1400, 'R', 'danger'), ('D', 1930, 'R', 'slowdn', '@s50'), ('D', 2005, 'A', 'gwangokd'), ('D', 2085, 'A', 'gwangok'), ('D', 2560, 'P', '@merge', '@slow'), ('D', 2285, 'P', '@ped', '@slow'), ('D', 2875, 'A', 'cam', '@s50')]
UT = {'A': (790, 5356), 'B': (4464,), 'C': (2034, 3936, 4600), 'D': (768, 2490, 4734)}
C = pickle.load(open(os.path.join(sys.argv[1], 'out.pkl'), 'rb'))['COURSE']; RTE = {}
for k, c in C.items(): p = np.asarray(c[0])[:, :2]; RTE[k] = (p, np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))])
def at(k, s): p, S = RTE[k]; f = lambda q: np.array([np.interp(q, S, p[:, 0]), np.interp(q, S, p[:, 1])]); a = f(s); v = f(s + 4) - f(s - 4); return a, v / np.hypot(*v)
rows = []
for k, s, m, *im in PLACE: a, v = at(k, s); rows.append('%s %.2f %.2f %.4f %.4f %s' % (m, *a, *v, ' '.join('%s:%.2f:%.2f' % (i, *SIGN[i]) for i in im)))
for k, L in UT.items():
    for s in L: a, v = at(k, s - 14); rows.append('U %.2f %.2f %.4f %.4f @uturn:0.9:0.9' % (*a, *v))
open(os.path.join(RES, 'Road/signs_a.txt'), 'w', encoding='utf-8', newline='\n').write('\n'.join(rows) + '\n'); print('road signs', len(rows), 'images', len(SIGN))
