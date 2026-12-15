# 교통표지판 그림(Assets/BusLicenseSim/Resources/Signs)을 다시 그린다. 실행: python Tools/signs.py (Pillow 필요)
# 모양은 도로교통법 시행규칙 [별표 6]의 주의·규제·지시표지를 보고 단순하게 옮긴 것.
import os, math
from PIL import Image, ImageDraw, ImageFont
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"..","Assets","BusLicenseSim","Resources","Signs"); os.makedirs(OUT,exist_ok=True)
N=1024; RED=(200,22,30,255); YEL=(255,205,20,255); BLU=(0,82,165,255); BLK=(18,18,18,255); WHT=(246,246,246,255); GRY=(120,124,128,255)
def font(s): return ImageFont.truetype(r"C:\Windows\Fonts\malgunbd.ttf",s)
def new(): im=Image.new("RGBA",(N,N),(128,128,128,0)); return im,ImageDraw.Draw(im)
def rpoly(d,pts,r,fill):   # 모서리가 둥근 다각형
    d.polygon(pts,fill=fill); n=len(pts)
    for i in range(n): d.line([pts[i],pts[(i+1)%n]],fill=fill,width=2*r)
    for x,y in pts: d.ellipse([x-r,y-r,x+r,y+r],fill=fill)
def text(d,xy,t,s,fill): d.text(xy,t,font=font(s),fill=fill,anchor="mm")
def save(im,name):
    # 투명한 곳에도 가까운 색을 채워 가장자리에 회색 테가 생기지 않게 한다
    a=im.getchannel("A"); im=im.resize((512,512),Image.LANCZOS); bg=im.copy()
    from PIL import ImageFilter
    b=im.convert("RGBa").filter(ImageFilter.GaussianBlur(6)).convert("RGBA"); out=Image.composite(im,b,im.getchannel("A").point(lambda v:255 if v>127 else 0)); out.putalpha(im.getchannel("A")); out.save(os.path.join(OUT,name+".png"))
TRI=[(512,120),(950,878),(74,878)]
def tri(name,sym):
    im,d=new(); rpoly(d,TRI,50,RED); c=(512,625); rpoly(d,[(c[0]+(x-c[0])*.80,c[1]+(y-c[1])*.80) for x,y in TRI],26,YEL); sym(d); save(im,name)
def arrow(d,pts,w,head):
    d.line(pts,fill=BLK,width=w,joint="curve"); (x0,y0),(x1,y1)=pts[-2],pts[-1]; a=math.atan2(y1-y0,x1-x0)
    d.polygon([(x1+head*1.25*math.cos(a),y1+head*1.25*math.sin(a)),(x1+head*.8*math.cos(a+math.pi/2),y1+head*.8*math.sin(a+math.pi/2)),(x1+head*.8*math.cos(a-math.pi/2),y1+head*.8*math.sin(a-math.pi/2))],fill=BLK)
def cross(d): d.rectangle([472,400,552,840],fill=BLK); d.rectangle([320,610,704,690],fill=BLK)
def walk(d):
    d.ellipse([478,330,552,404],fill=BLK); d.line([(512,420),(505,600)],fill=BLK,width=74)
    d.line([(505,590),(440,700),(395,800)],fill=BLK,width=46,joint="curve"); d.line([(510,590),(570,690),(600,800)],fill=BLK,width=46,joint="curve")
    d.line([(510,440),(420,520),(400,590)],fill=BLK,width=34,joint="curve"); d.line([(515,440),(590,520),(630,570)],fill=BLK,width=34,joint="curve")
    for x in (270,390,510,630): d.polygon([(x+20,820),(x+90,820),(x+80,862),(x,862)],fill=BLK)
def hill(d): d.polygon([(250,830),(790,830),(790,600)],fill=BLK); text(d,(455,640),"10%",140,BLK)
def crank(d): arrow(d,[(600,840),(600,650),(440,650),(440,500)],56,82)
def scurve(d): arrow(d,[(600,840)]+[(520+80*math.cos(t)*1.0,690-150*t/math.pi*1.0+0) for t in [i*math.pi/16 for i in range(17)]]+[(440,480)],56,82)
def train(d):
    d.rounded_rectangle([300,560,560,720],20,fill=BLK); d.rectangle([540,470,700,720],fill=BLK); d.rectangle([585,510,655,590],fill=YEL); d.polygon([(340,560),(350,450),(420,450),(430,560)],fill=BLK)
    d.ellipse([450,505,520,575],fill=BLK); d.polygon([(300,720),(230,800),(300,800)],fill=BLK)
    for x in (350,470,620): d.ellipse([x-52,690,x+52,794],fill=BLK); d.ellipse([x-20,722,x+20,762],fill=YEL)
    d.rectangle([215,806,780,832],fill=BLK)
tri("cross",cross); tri("walk",walk); tri("hill",hill); tri("crank",crank); tri("scurve",scurve); tri("train",train)
im,d=new(); o=[(512+480*math.cos(math.radians(22.5+45*i)),512+480*math.sin(math.radians(22.5+45*i))) for i in range(8)]; d.polygon(o,fill=WHT)
d.polygon([(512+(x-512)*.94,512+(y-512)*.94) for x,y in o],fill=RED); text(d,(512,440),"정지",330,WHT); text(d,(512,690),"STOP",190,WHT); save(im,"stop")
im,d=new(); T=[(x,1000-y) for x,y in TRI]; rpoly(d,T,50,RED); c=(512,375); rpoly(d,[(c[0]+(x-c[0])*.76,c[1]+(y-c[1])*.76) for x,y in T],22,WHT); text(d,(512,300),"천천히",170,BLK); text(d,(512,460),"SLOW",100,BLK); save(im,"slow")
im,d=new(); d.ellipse([24,24,1000,1000],fill=RED); d.ellipse([134,134,890,890],fill=WHT); text(d,(512,500),"20",520,BLK); save(im,"max20")
im,d=new(); d.ellipse([24,24,1000,1000],fill=WHT); d.ellipse([44,44,980,980],fill=BLU); text(d,(512,470),"20",500,WHT); d.rectangle([300,770,724,816],fill=WHT); save(im,"min20")
def blue(name,f): im,d=new(); d.rounded_rectangle([40,40,984,984],70,fill=WHT); d.rounded_rectangle([62,62,962,962],54,fill=BLU); f(d); save(im,name)
def park(d): text(d,(512,240),"주차",260,WHT); text(d,(512,640),"P",620,WHT)
def turn(d):
    global BLK
    k=BLK; BLK=WHT; arrow(d,[(600,700),(600,250)],70,90); arrow(d,[(600,470),(330,470)],70,90); BLK=k; text(d,(512,840),"방향전환",190,WHT)
blue("park",park); blue("turn",turn)
for n,f in (("b_tri",lambda d:rpoly(d,TRI,50,GRY)),("b_slow",lambda d:rpoly(d,T,50,GRY)),("b_oct",lambda d:d.polygon(o,fill=GRY)),("b_disc",lambda d:d.ellipse([24,24,1000,1000],fill=GRY)),("b_sq",lambda d:d.rounded_rectangle([40,40,984,984],70,fill=GRY))): im,d=new(); f(d); save(im,n)
for n,t in (("p_walk","횡단보도"),("p_hill","경사로"),("p_crank","굴절코스"),("p_scurve","곡선코스"),("p_train","철길건널목"),("p_cross","교차로")):
    im=Image.new("RGBA",(N,360),BLK); d=ImageDraw.Draw(im); d.rectangle([16,16,N-17,343],fill=WHT); d.rectangle([34,34,N-35,325],outline=BLK,width=8); text(d,(512,172),t,170 if len(t)>4 else 200,BLK); im.resize((512,180),Image.LANCZOS).save(os.path.join(OUT,n+".png"))
