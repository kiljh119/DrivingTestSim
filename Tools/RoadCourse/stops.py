# 지도(OSM)의 버스 정류장 위치를 코스 좌표로 바꿔 Resources/Road/busstops_a.txt 에 적는다(한 줄에 "x y 이름").
#   python -X utf8 stops.py <OSM json 폴더>
import json, math, os, sys
import course_a as A
KX, KY = 111320 * math.cos(math.radians(37.277)), 110950.0
d = json.load(open(os.path.join(sys.argv[1], 'b.json'), encoding='utf-8'))['elements']
out = []
for e in d:
    t = e.get('tags', {})
    if e['type'] == 'node' and (t.get('highway') == 'bus_stop' or t.get('public_transport') == 'platform'):
        out.append('%.2f %.2f %s' % ((e['lon'] - A.LON0) * KX, (e['lat'] - A.LAT0) * KY, (t.get('name') or '').replace(' ', '_')))
p = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/BusLicenseSim/Resources/Road/busstops_a.txt')
open(p, 'w', encoding='utf-8').write('\n'.join(out) + '\n'); print('정류장', len(out))
