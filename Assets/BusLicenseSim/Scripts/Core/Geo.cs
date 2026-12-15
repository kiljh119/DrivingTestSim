using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 2D(x,z 평면) 기하 유틸리티. Vector2.x = 월드 X, Vector2.y = 월드 Z.
    /// 진행 방향(heading)은 +Z 기준 시계방향 라디안(유니티 Y축 회전과 동일).
    /// </summary>
    public static class Geo
    {
        public static Vector2 Fwd(float h) { return new Vector2(Mathf.Sin(h), Mathf.Cos(h)); }
        public static Vector2 Right(float h) { return new Vector2(Mathf.Cos(h), -Mathf.Sin(h)); }
        public static Vector3 To3(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }
        public static Vector2 To2(Vector3 p) { return new Vector2(p.x, p.z); }
        public static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 c;
            return DistToSegment(p, a, b, out c);
        }

        public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) { closest = a; return (p - a).magnitude; }
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            closest = a + ab * t;
            return (p - closest).magnitude;
        }

        public static float DistToPolyline(Vector2 p, List<Vector2> pts, bool closed)
        {
            Vector2 c;
            return DistToPolyline(p, pts, closed, out c);
        }

        public static float DistToPolyline(Vector2 p, List<Vector2> pts, bool closed, out Vector2 closest)
        {
            float best = float.MaxValue;
            closest = p;
            int n = pts.Count;
            if (n == 0) return best;
            if (n == 1) { closest = pts[0]; return (p - pts[0]).magnitude; }
            Vector2 c;
            for (int i = 0; i < n - 1; i++)
            {
                float d = DistToSegment(p, pts[i], pts[i + 1], out c);
                if (d < best) { best = d; closest = c; }
            }
            if (closed && n > 2)
            {
                float d = DistToSegment(p, pts[n - 1], pts[0], out c);
                if (d < best) { best = d; closest = c; }
            }
            return best;
        }

        /// <summary>회전된 직사각형(중심 boxC, 축 boxR/boxF, 반크기 hx/hz)과 원(c, r) 충돌 검사 및 밀어내는 벡터(차량 이동량).</summary>
        public static bool OverlapBoxCircle(Vector2 boxC, Vector2 boxR, Vector2 boxF, float hx, float hz, Vector2 c, float r, out Vector2 push)
        {
            Vector2 rel = c - boxC;
            float lx = Vector2.Dot(rel, boxR), lz = Vector2.Dot(rel, boxF);
            float cx = Mathf.Clamp(lx, -hx, hx), cz = Mathf.Clamp(lz, -hz, hz);
            float dx = lx - cx, dz = lz - cz;
            float d2 = dx * dx + dz * dz;
            if (d2 >= r * r) { push = Vector2.zero; return false; }
            if (d2 > 1e-8f)
            {
                float d = Mathf.Sqrt(d2);
                Vector2 nLocal = new Vector2(-dx / d, -dz / d); // 원에서 상자 중심 쪽으로 밀어냄
                push = (boxR * nLocal.x + boxF * nLocal.y) * (r - d);
                return true;
            }
            // 원 중심이 상자 내부에 들어온 경우: 가장 가까운 변으로 밀어냄
            float px = hx - Mathf.Abs(lx), pz = hz - Mathf.Abs(lz);
            if (px < pz) push = boxR * ((lx >= 0f ? -1f : 1f) * (px + r));
            else push = boxF * ((lz >= 0f ? -1f : 1f) * (pz + r));
            return true;
        }

        /// <summary>회전된 직사각형과 캡슐 선분(a~b, 두께 반경 r) 충돌 검사 및 밀어내는 벡터.</summary>
        public static bool OverlapBoxSegment(Vector2 boxC, Vector2 boxR, Vector2 boxF, float hx, float hz, Vector2 a, Vector2 b, float r, out Vector2 push)
        {
            push = Vector2.zero;
            float maxR = Mathf.Sqrt(hx * hx + hz * hz) + r + 0.5f;
            Vector2 closestBox;
            if (DistToSegment(boxC, a, b, out closestBox) > maxR) return false;
            float len = (b - a).magnitude;
            int steps = Mathf.Clamp(Mathf.CeilToInt(len / 0.35f), 1, 80);
            float bestMag = 0f;
            bool hit = false;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, (float)i / steps);
                Vector2 single;
                if (OverlapBoxCircle(boxC, boxR, boxF, hx, hz, p, r, out single))
                {
                    float m = single.sqrMagnitude;
                    if (m > bestMag) { bestMag = m; push = single; hit = true; }
                }
            }
            return hit;
        }

        public static bool PointInPolygon(Vector2 p, List<Vector2> poly)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if (((a.y > p.y) != (b.y > p.y)) &&
                    (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-12f) + a.x))
                    inside = !inside;
            }
            return inside;
        }

        public static float SignedArea(List<Vector2> poly)
        {
            float a = 0f;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                a += Cross(poly[j], poly[i]);
            return a * 0.5f;
        }

        public static Rect Bounds(List<Vector2> pts)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in pts)
            {
                if (p.x < x0) x0 = p.x;
                if (p.y < y0) y0 = p.y;
                if (p.x > x1) x1 = p.x;
                if (p.y > y1) y1 = p.y;
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        public static bool InRect(Rect r, Vector2 p, float margin)
        {
            return p.x >= r.xMin - margin && p.x <= r.xMax + margin &&
                   p.y >= r.yMin - margin && p.y <= r.yMax + margin;
        }

        /// <summary>꺾인선의 각 꼭짓점을 반경 radii[i]로 둥글게 깎는다(양 끝점은 제외).</summary>
        public static List<Vector2> Fillet(List<Vector2> pts, float[] radii, int segs)
        {
            var result = new List<Vector2>();
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                float r = (radii != null && i < radii.Length) ? radii[i] : 0f;
                if (i == 0 || i == n - 1 || r <= 0.001f)
                {
                    result.Add(pts[i]);
                    continue;
                }
                Vector2 b = pts[i];
                Vector2 d1 = (pts[i - 1] - b);
                Vector2 d2 = (pts[i + 1] - b);
                float l1 = d1.magnitude, l2 = d2.magnitude;
                d1 /= l1; d2 /= l2;
                float cosT = Mathf.Clamp(Vector2.Dot(d1, d2), -0.9999f, 0.9999f);
                float theta = Mathf.Acos(cosT);
                float t = r / Mathf.Tan(theta * 0.5f);
                t = Mathf.Min(t, Mathf.Min(l1, l2) * 0.49f);
                float rr = t * Mathf.Tan(theta * 0.5f);
                Vector2 t1 = b + d1 * t;
                Vector2 t2 = b + d2 * t;
                Vector2 bis = (d1 + d2).normalized;
                Vector2 c = b + bis * (rr / Mathf.Sin(theta * 0.5f));
                float a1 = Mathf.Atan2(t1.y - c.y, t1.x - c.x);
                float a2 = Mathf.Atan2(t2.y - c.y, t2.x - c.x);
                float da = Mathf.DeltaAngle(a1 * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int k = 0; k <= segs; k++)
                {
                    float a = a1 + da * k / segs;
                    result.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr);
                }
            }
            return result;
        }

        /// <summary>각 선분이 maxSeg 이하가 되도록 점을 보간해 넣는다(경사로 높이 반영용).</summary>
        public static List<Vector2> Resample(List<Vector2> pts, float maxSeg)
        {
            var r = new List<Vector2>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / maxSeg));
                for (int k = 0; k < n; k++) r.Add(Vector2.Lerp(a, b, (float)k / n));
            }
            if (pts.Count > 0) r.Add(pts[pts.Count - 1]);
            return r;
        }

        public static List<Vector2> RemoveDuplicates(List<Vector2> pts, bool closed)
        {
            var r = new List<Vector2>();
            foreach (var p in pts)
                if (r.Count == 0 || (r[r.Count - 1] - p).sqrMagnitude > 1e-6f) r.Add(p);
            if (closed && r.Count > 2 && (r[0] - r[r.Count - 1]).sqrMagnitude <= 1e-6f) r.RemoveAt(r.Count - 1);
            return r;
        }

        /// <summary>단순 다각형 귀 자르기 삼각분할. 인덱스(원본 리스트 기준)를 3개씩 돌려준다.</summary>
        public static List<int> Triangulate(List<Vector2> poly)
        {
            var tris = new List<int>();
            int n = poly.Count;
            if (n < 3) return tris;
            var idx = new List<int>();
            if (SignedArea(poly) > 0) for (int i = 0; i < n; i++) idx.Add(i);
            else for (int i = n - 1; i >= 0; i--) idx.Add(i);

            int guard = 0;
            while (idx.Count > 3 && guard < 10000)
            {
                guard++;
                bool found = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ip = idx[(i + idx.Count - 1) % idx.Count];
                    int ic = idx[i];
                    int inx = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[ip], b = poly[ic], c = poly[inx];
                    if (Cross(b - a, c - b) <= 1e-7f) continue; // 오목 꼭짓점
                    bool contains = false;
                    for (int j = 0; j < idx.Count; j++)
                    {
                        int q = idx[j];
                        if (q == ip || q == ic || q == inx) continue;
                        if (PointInTri(poly[q], a, b, c)) { contains = true; break; }
                    }
                    if (contains) continue;
                    tris.Add(ip); tris.Add(ic); tris.Add(inx);
                    idx.RemoveAt(i);
                    found = true;
                    break;
                }
                if (!found)
                {
                    // 퇴화된 경우: 아무 꼭짓점이나 잘라 진행
                    tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]);
                    idx.RemoveAt(1);
                }
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a);
            float d2 = Cross(c - b, p - b);
            float d3 = Cross(a - c, p - c);
            bool neg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool pos = (d1 > 0) || (d2 > 0) || (d3 > 0);
            return !(neg && pos);
        }
    }

    /// <summary>코스 모듈의 지역 좌표계. x = 오른쪽, y = 진행 방향.</summary>
    public struct Frame
    {
        public Vector2 O;
        public float H;
        public Frame(Vector2 o, float h) { O = o; H = h; }
        public Vector2 F { get { return Geo.Fwd(H); } }
        public Vector2 R { get { return Geo.Right(H); } }
        public Vector2 W(float x, float y) { return O + R * x + F * y; }
        public float S(Vector2 p) { return Vector2.Dot(p - O, F); }
        public float X(Vector2 p) { return Vector2.Dot(p - O, R); }
        public Vector3 Fwd3 { get { return Geo.To3(F, 0f); } }
    }

    public struct Pose
    {
        public Vector2 P;
        public float H;
        public Pose(Vector2 p, float h) { P = p; H = h; }
    }
}
