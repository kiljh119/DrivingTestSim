using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BusSim
{
    /// <summary>도로의 차로 하나(또는 교차로 안의 연결 길 하나). 점 사이 간격은 Step 으로 일정하다.</summary>
    public class Lane
    {
        public struct Link { public int To, Kind, From, At; } // Kind: 0 직진 1 좌회전 2 우회전 3 유턴. From·At = 나가고 들어가는 점 번호
        public Vector2[] P; public float[] Dz; public float U0, Step, Limit, Length;
        public int Id, Left, Right, Stop, Turn; public bool Junction, Leg; public Link[] Next; public string Road;
        public readonly List<int> Cross = new List<int>(); // 길이 겹치는 다른 연결 길
        public Vector2 At(float u, out Vector2 dir, out float dz)
        {
            float f = Mathf.Clamp(u / Step, 0f, P.Length - 1.001f); int i = (int)f; f -= i;
            Vector2 d0 = P[i + 1] - P[i], d = d0; if (f < 0.5f && i > 0) d = Vector2.Lerp(P[i] - P[i - 1], d0, 0.5f + f); else if (f >= 0.5f && i + 2 < P.Length) d = Vector2.Lerp(d0, P[i + 2] - P[i + 1], f - 0.5f);
            dir = d.normalized; dz = Mathf.Lerp(Dz[i], Dz[i + 1], f); return P[i] + d0 * f;
        }
        public Vector2 At(float u) { Vector2 d; float z; return At(u, out d, out z); }
        /// <summary>점에서 가장 가까운 곳. off = 오른쪽이 +.</summary>
        public float Project(Vector2 p, out float off)
        {
            int best = 0; float bd = 1e9f; for (int i = 0; i < P.Length; i++) { float d = (P[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            int a = Mathf.Clamp(best, 0, P.Length - 2); Vector2 e = P[a + 1] - P[a]; float t = Vector2.Dot(p - P[a], e) / e.sqrMagnitude;
            if (t < 0f && a > 0) { a--; e = P[a + 1] - P[a]; t = Vector2.Dot(p - P[a], e) / e.sqrMagnitude; }
            off = -Geo.Cross(e, p - P[a]) / e.magnitude; return (a + t) * Step;
        }
    }

    /// <summary>
    /// 용인 도로주행 코스. Tools/RoadCourse/make.py 가 만든 자료(Resources/Road)를 읽고, 차가 묻는 것(높이, 연석, 구조물)에 답한다.
    /// 도로 중심선과 건물 윤곽은 OpenStreetMap(ODbL), 차로 폭과 정지선은 위성사진에서 잰 값이다.
    /// 지하차도와 그 위 교차로는 위치가 겹치므로, 차가 트인 구간을 지나 들어갔는지를 Low 로 기억한다.
    /// </summary>
    public class RoadCourse : CourseData
    {
        public struct Patch { public string Mat; public int Cx, Cy; public Vector2[] V; public int[] T; }
        public struct Approach { public Vector2 A, B; public int Dir; public string Road; public Vector2 Mid { get { return (A + B) * 0.5f; } } }
        public struct Phase { public float Sec; public Dictionary<int, int> Go; public int[] Walk; } // Go: 접근로 -> 1 직진, 2 좌회전, 3 둘 다
        public class Junction { public string Name; public Vector2 C; public Phase[] Ph; public float Cycle, T; }
        public struct Building { public Vector2[] P; public int Style, Floors; public float H; public string Name; }
        public struct Section { public float S; public Vector2 C, R; public float L, Rt, Depth; }

        static RoadCourse cached; static byte[] bytes;
        public static RoadCourse Load() { return cached ?? (cached = new RoadCourse()); }

        float gx, gy, step; int nx, ny; short[] hm;
        public readonly List<Patch> Patches = new List<Patch>(); public Vector2[][] Curbs; public Lane[] Lanes; public Approach[] App; public Vector2[][] Walks; public Junction[] Junctions;
        public Vector2[] Route; public float[] RouteDz, RouteS; public int[] RouteTag; public Vector2 Finish;
        public Vector2[][] Rails, Viaduct; public Vector2[] TunnelRail, Posts, Overpass; public Vector4[] Trees; public Vector3[] Lamps; public Building[] Buildings; public Section[] Tunnel;
        public float Wall0, Cover0, Cover1, Canopy0, Canopy1, Wall1;

        BinaryReader r;
        int I() { return r.ReadInt32(); }
        float F() { return r.ReadSingle(); }
        Vector2 V2() { return new Vector2(r.ReadSingle(), r.ReadSingle()); }
        Vector2[] V2s() { return V2s(I()); }
        Vector2[] V2s(int n) { var a = new Vector2[n]; for (int i = 0; i < n; i++) a[i] = V2(); return a; }
        int[] Is(int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = I(); return a; }
        string St() { return System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())); }

        RoadCourse()
        {
            bytes = Resources.Load<TextAsset>("Road/course_a").bytes; r = new BinaryReader(new MemoryStream(bytes)); if (I() != 3) Debug.LogError("도로 자료의 판이 다릅니다");
            gx = F(); gy = F(); nx = I(); ny = I(); step = F(); hm = new short[nx * ny]; for (int i = 0; i < hm.Length; i++) hm[i] = r.ReadInt16();
            for (int m = I(); m > 0; m--) { string mat = St(); for (int c = I(); c > 0; c--) { int cx = I(), cy = I(), nv = I(), nt = I(); Patches.Add(new Patch { Mat = mat, Cx = cx, Cy = cy, V = V2s(nv), T = Is(nt) }); } }
            Curbs = new Vector2[I()][]; for (int i = 0; i < Curbs.Length; i++) Curbs[i] = V2s();
            Lanes = new Lane[I()];
            for (int i = 0; i < Lanes.Length; i++)
            {
                int n = I(); var l = Lanes[i] = new Lane { Id = i, P = new Vector2[n], Dz = new float[n] }; for (int k = 0; k < n; k++) { l.P[k] = V2(); l.Dz[k] = F(); }
                l.U0 = F(); l.Step = F(); l.Limit = F(); l.Left = I(); l.Right = I(); l.Stop = I(); l.Junction = I() == 1; l.Turn = I(); l.Leg = I() == 1; l.Length = (n - 1) * l.Step;
                l.Next = new Lane.Link[I()]; for (int k = 0; k < l.Next.Length; k++) l.Next[k] = new Lane.Link { To = I(), Kind = I(), From = I(), At = I() }; l.Road = St();
            }
            App = new Approach[I()]; for (int i = 0; i < App.Length; i++) App[i] = new Approach { A = V2(), B = V2(), Dir = I(), Road = St() };
            Walks = new Vector2[I()][]; for (int i = 0; i < Walks.Length; i++) Walks[i] = V2s(4);
            Junctions = new Junction[I()];
            for (int i = 0; i < Junctions.Length; i++)
            {
                var j = Junctions[i] = new Junction { Name = St(), C = V2() }; j.Ph = new Phase[I()];
                for (int k = 0; k < j.Ph.Length; k++) { var p = new Phase { Sec = F(), Go = new Dictionary<int, int>() }; for (int q = I(); q > 0; q--) { int a = I(); p.Go[a] = I(); } p.Walk = Is(I()); j.Ph[k] = p; j.Cycle += p.Sec; }
            }
            int rn = I(); Route = new Vector2[rn]; RouteDz = new float[rn]; RouteS = new float[rn]; for (int i = 0; i < rn; i++) { Route[i] = V2(); RouteDz[i] = F(); if (i > 0) RouteS[i] = RouteS[i - 1] + (Route[i] - Route[i - 1]).magnitude; }
            RouteTag = Is(rn); Finish = V2();
            Rails = new Vector2[I()][]; for (int i = 0; i < Rails.Length; i++) Rails[i] = V2s(); TunnelRail = V2s(); Posts = V2s();
            Trees = new Vector4[I()]; for (int i = 0; i < Trees.Length; i++) Trees[i] = new Vector4(F(), F(), F(), F()); Lamps = new Vector3[I()]; for (int i = 0; i < Lamps.Length; i++) Lamps[i] = new Vector3(F(), F(), F());
            Buildings = new Building[I()]; for (int i = 0; i < Buildings.Length; i++) { int n = I(); var b = new Building { Style = I(), Floors = I(), H = F(), P = V2s(n) }; b.Name = St(); Buildings[i] = b; }
            Viaduct = new Vector2[I()][]; for (int i = 0; i < Viaduct.Length; i++) Viaduct[i] = V2s();
            Tunnel = new Section[I()]; for (int i = 0; i < Tunnel.Length; i++) Tunnel[i] = new Section { S = F(), C = V2(), R = V2(), L = F(), Rt = F(), Depth = F() };
            Wall0 = F(); Cover0 = F(); Cover1 = F(); Canopy0 = F(); Canopy1 = F(); Wall1 = F(); Overpass = V2s(2);
            if (r.BaseStream.Position < r.BaseStream.Length)
                for (int k = I(); k > 0; k--)
                {
                    string nm = St(); int n = I(); var c = new CourseRoute { P = new Vector2[n], Dz = new float[n], S = new float[n] };
                    for (int i = 0; i < n; i++) { c.P[i] = V2(); c.Dz[i] = F(); if (i > 0) c.S[i] = c.S[i - 1] + (c.P[i] - c.P[i - 1]).magnitude; }
                    c.Tag = Is(n); c.Finish = V2(); Courses[nm] = c;
                }
            if (r.BaseStream.Position < r.BaseStream.Length)
            {
                Bridges = new Bridge[I()]; for (int i = 0; i < Bridges.Length; i++) Bridges[i] = new Bridge { P = V2s(), W = F(), H = F() };
                if (r.BaseStream.Position < r.BaseStream.Length)
                {
                    Flyovers = new Flyover[I()];
                    for (int i = 0; i < Flyovers.Length; i++) { int n = I(); var fo = new Flyover { P = V2s(n), H = new float[n] }; for (int j = 0; j < n; j++) fo.H[j] = F(); fo.Wall = Is(n); fo.W = F(); Flyovers[i] = fo; }
                    if (r.BaseStream.Position < r.BaseStream.Length) { Scenery = new SceneRoad[I()]; for (int i = 0; i < Scenery.Length; i++) Scenery[i] = new SceneRoad { P = V2s(), W = F(), Lanes = I(), Barrier = I() == 1 }; }
                }
            }
            r.Close(); bytes = null;
            if (!Courses.ContainsKey("A")) Courses["A"] = new CourseRoute { P = Route, Dz = RouteDz, S = RouteS, Tag = RouteTag, Finish = Finish };

            BuildGrid(); BuildWalls(); Crossings();
            AppJ = new int[App.Length]; for (int i = 0; i < AppJ.Length; i++) AppJ[i] = -1;
            for (int j = 0; j < Junctions.Length; j++) foreach (var p in Junctions[j].Ph) foreach (int a in p.Go.Keys) AppJ[a] = j;
            License = LicenseKind.Class1Manual; CurbHeight = 0.15f; Signal = new TrafficLight();
            UseCourse("A");
        }

        public struct Bridge { public Vector2[] P; public float W, H; }
        /// <summary>우리 길 가운데 솟은 고가차도: 점마다 상판 윗면 높이(땅에서), 옹벽(1)인지 교각 다리(0)인지.</summary>
        public class Flyover { public Vector2[] P; public float[] H; public int[] Wall; public float W; public readonly List<Vector2> Piers = new List<Vector2>(); }
        public Flyover[] Flyovers = new Flyover[0];
        /// <summary>코스 가까이 지나는 고속도로·연결로(보이기만 한다).</summary>
        public struct SceneRoad { public Vector2[] P; public float W; public int Lanes; public bool Barrier; }
        public SceneRoad[] Scenery = new SceneRoad[0];

        // ── 장내기능 코스(1·2종 보통)를 시험장 안 실제 자리에 둔다: 위성사진에 코스 윤곽을 겹쳐 맞춘 값 ──
        public static readonly Vector2 FieldO = new Vector2(-8.6f, -9.0f); public const float FieldYaw = 17.5f;
        /// <summary>1종 대형 코스 자리(본관 서쪽). 위성사진의 굴절·S자·방향전환·교차로에 겹쳐 맞췄다.</summary>
        public static readonly Vector2 LargeO = new Vector2(-109.5f, -66.2f); public const float LargeYaw = 18f;
        static Vector2 FEx { get { float a = FieldYaw * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), -Mathf.Sin(a)); } }
        static Vector2 FEy { get { float a = FieldYaw * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); } }
        public static Vector2 FieldToMap(Vector2 l) { return FieldO + FEx * l.x + FEy * l.y; }
        public static Vector2 MapToField(Vector2 m) { Vector2 d = m - FieldO; return new Vector2(Vector2.Dot(d, FEx), Vector2.Dot(d, FEy)); }
        /// <summary>장내기능 코스 부지(관제탑·옹벽 포함) 안인지.</summary>
        public static bool InField(Vector2 m, float pad = 0f) { return FieldDist(m) < pad + 0.001f; }
        /// <summary>장내 코스 부지(보통 하나, 대형은 ㄴ자라 둘)까지의 거리. 안이면 0.</summary>
        public static float FieldDist(Vector2 m)
        {
            float a = LargeYaw * Mathf.Deg2Rad; Vector2 d = m - LargeO, g = new Vector2(Vector2.Dot(d, new Vector2(Mathf.Cos(a), -Mathf.Sin(a))), Vector2.Dot(d, new Vector2(Mathf.Sin(a), Mathf.Cos(a))));
            return Mathf.Min(Box(MapToField(m), -4f, 57f, -11f, 104f), Mathf.Min(Box(g, -3.5f, 87f, -8.5f, 87f), Box(g, 80f, 97f, 46.5f, 87f)));
        }
        static float Box(Vector2 l, float x0, float x1, float y0, float y1) { float dx = Mathf.Max(x0 - l.x, 0f, l.x - x1), dy = Mathf.Max(y0 - l.y, 0f, l.y - y1); return Mathf.Sqrt(dx * dx + dy * dy); }
        public static Vector2 LargeToMap(Vector2 l) { float a = LargeYaw * Mathf.Deg2Rad; return LargeO + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * l.x + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * l.y; }
        /// <summary>장내기능 코스 바닥 높이(지도 높이 기준).</summary>
        public float FieldH = float.NaN;
        public string Relief = "";
        public void PrepareField()
        {
            if (!float.IsNaN(FieldH)) return;
            float sum = 0f; int n = 0; for (float x = -4f; x <= 57f; x += 4f) for (float y = -11f; y <= 104f; y += 4f) { sum += Ground(FieldToMap(new Vector2(x, y))); n++; }
            float s2 = 0f; int n2 = 0; for (float x = 0f; x <= 84f; x += 4f) for (float y = 0f; y <= 76f; y += 4f) { s2 += Ground(LargeToMap(new Vector2(x, y))); n2++; } Relief = $"field heights: regular {sum / n:0.00} large {s2 / n2:0.00}";
            FieldH = (sum + s2) / (n + n2); short low = (short)Mathf.RoundToInt((FieldH - 0.3f) * 100f);
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                Vector2 q = new Vector2(gx + i * step, gy + j * step); if (q.x < -160f || q.x > 100f || q.y < -140f || q.y > 130f) continue; float d = FieldDist(q);
                if (d < 12f) { int k = j * nx + i; hm[k] = (short)Mathf.RoundToInt(Mathf.Lerp(low, hm[k], Mathf.SmoothStep(0f, 1f, d / 12f))); }
            }
            var tr = new List<Vector4>(); foreach (var t in Trees) if (!InField(new Vector2(t.x, t.y), 2f)) tr.Add(t); Trees = tr.ToArray();
            var lp = new List<Vector3>(); foreach (var t in Lamps) if (!InField(new Vector2(t.x, t.y), 1f)) lp.Add(t); Lamps = lp.ToArray();
            var bs = new List<Building>(); foreach (var b in Buildings) { Vector2 c = Vector2.zero; foreach (var p in b.P) c += p; if (b.P.Length == 0 || !InField(c / b.P.Length, 1f)) bs.Add(b); } Buildings = bs.ToArray();
        }
        /// <summary>코스 위를 지나는 다리(고속도로·고가차로·육교).</summary>
        public Bridge[] Bridges = new Bridge[0];
        public class CourseRoute { public Vector2[] P; public float[] Dz, S; public int[] Tag; public Vector2 Finish; }
        /// <summary>코스 이름(A·B·C·D) → 경로. 도로와 건물은 모두 같고 달리는 길만 다르다.</summary>
        public readonly Dictionary<string, CourseRoute> Courses = new Dictionary<string, CourseRoute>();
        public string CourseName = "A";
        /// <summary>시험 경로를 바꾸고 출발 위치·과제를 다시 만든다.</summary>
        public void UseCourse(string k)
        {
            CourseRoute c; if (!Courses.TryGetValue(k, out c)) { k = "A"; c = Courses[k]; }
            CourseName = k; Route = c.P; RouteDz = c.Dz; RouteS = c.S; RouteTag = c.Tag; Finish = c.Finish; int rn = Route.Length;
            bool inside = k != "B"; // B코스는 A코스가 끝난 어정사거리에서 출발한다
            Emergency = new RoadFree { Name = "자유 주행 (채점 없음)", Hint = (inside ? "시험장 출발 장소에서 나와 " : "어정사거리에서 출발해 ") + k + "코스를 따라 달립니다. 길 안내만 나오고 채점하지 않습니다.", Triggers = new[] { new Frame(new Vector2(1e5f, 1e5f), 0f) } };
            RouteLength = RouteS[rn - 1]; Vector2 d = (Route[1] - Route[0]).normalized; StartPose = PoseAt(inside ? 9f : 14f); // 시험장에서는 둥근 지붕 아래 본관 쪽 차로
            Vector2 c0 = Route[0]; Center = Geo.To3(c0 + d * 40f, Ground(c0)); Extent = 220f;
            Legs.Clear(); Tasks.Clear(); Legs.Add(new RouteLeg(new List<Vector2>(Route), 0)); Emergency.Spawn = StartPose; Tasks.Add(new RoadTask(k) { Spawn = StartPose });
        }

        // ───────────────────── 신호 ─────────────────────
        /// <summary>접근로가 속한 교차로(신호 없으면 -1).</summary>
        public int[] AppJ;
        public const float Amber = 3f;
        public void ResetSignals() { var r = new System.Random(5); foreach (var j in Junctions) j.T = (float)r.NextDouble() * j.Cycle; }
        public void TickSignals(float dt) { foreach (var j in Junctions) if (j.Cycle > 0f) j.T = (j.T + dt) % j.Cycle; }
        int PhaseAt(Junction j, out float rem)
        {
            float t = j.T; for (int k = 0; k < j.Ph.Length; k++) { if (t < j.Ph[k].Sec) { rem = j.Ph[k].Sec - t; return k; } t -= j.Ph[k].Sec; }
            rem = 0f; return j.Ph.Length - 1;
        }
        static int Go(Phase p, int a) { int v; return p.Go.TryGetValue(a, out v) ? v : 0; }
        /// <summary>접근로의 등: 1 적, 2 황, 4 좌회전 화살표, 8 녹. 신호가 없는 곳은 0.</summary>
        public int Light(int a)
        {
            if (a < 0 || a >= AppJ.Length || AppJ[a] < 0) return 0; var j = Junctions[AppJ[a]]; float rem; int k = PhaseAt(j, out rem);
            int cur = Go(j.Ph[k], a), drop = rem < Amber ? cur & ~Go(j.Ph[(k + 1) % j.Ph.Length], a) : 0, l = 0;
            if ((cur & 1) != 0 && (drop & 1) == 0) l |= 8; if ((cur & 2) != 0 && (drop & 2) == 0) l |= 4; if (drop != 0) l |= 2; if ((l & 10) == 0) l |= 1; return l;
        }
        /// <summary>직진(turn 0·2) 또는 좌회전·유턴(1·3)이 지금 갈 수 있는지와, 그 신호가 바뀌기까지 남은 초.</summary>
        public bool MayGo(int a, int turn, out float left)
        {
            left = 999f; if (a < 0 || a >= AppJ.Length || AppJ[a] < 0) return true; var j = Junctions[AppJ[a]]; float rem; int k = PhaseAt(j, out rem); int need = turn == 1 || turn == 3 ? 2 : 1;
            if ((Go(j.Ph[k], a) & need) == 0) { left = 0f; return false; }
            left = rem; for (int q = 1; q < j.Ph.Length && (Go(j.Ph[(k + q) % j.Ph.Length], a) & need) != 0; q++) left += j.Ph[(k + q) % j.Ph.Length].Sec; return true;
        }

        public float RouteAt(float s, out Vector2 p, out Vector2 dir)
        {
            int lo = 0, hi = RouteS.Length - 1; s = Mathf.Clamp(s, 0f, RouteS[hi]); while (hi - lo > 1) { int m = (lo + hi) / 2; if (RouteS[m] <= s) lo = m; else hi = m; }
            float f = Mathf.InverseLerp(RouteS[lo], RouteS[hi], s); p = Vector2.Lerp(Route[lo], Route[hi], f); dir = (Route[hi] - Route[lo]).normalized; return Mathf.Lerp(RouteDz[lo], RouteDz[hi], f);
        }
        /// <summary>경로의 s 지점(뒷바퀴 위치)에 길 방향으로 선 자세.</summary>
        public Pose PoseAt(float s) { Vector2 p, d; RouteAt(s, out p, out d); return new Pose(p, Mathf.Atan2(d.x, d.y)); }

        // ───────────────────── 높이와 지하차도 ─────────────────────
        public bool Low;
        public bool InBounds(Vector2 p) { return p.x > gx + 10f && p.y > gy + 10f && p.x < gx + (nx - 1) * step - 10f && p.y < gy + (ny - 1) * step - 10f; }
        public float Ground(Vector2 p)
        {
            float x = Mathf.Clamp((p.x - gx) / step, 0f, nx - 1.001f), y = Mathf.Clamp((p.y - gy) / step, 0f, ny - 1.001f); int i = (int)x, j = (int)y; x -= i; y -= j; int k = j * nx + i;
            return (Mathf.Lerp(hm[k], hm[k + 1], x) * (1f - y) + Mathf.Lerp(hm[k + nx], hm[k + nx + 1], x) * y) * 0.01f;
        }
        /// <summary>지하차도 통로 안인지. o = 가운데 기준선에서 오른쪽으로 잰 거리.</summary>
        public bool InTunnel(Vector2 p, out float s, out float o, out Section at)
        {
            s = o = 0f; at = default(Section); if (p.x < tunB.xMin || p.x > tunB.xMax || p.y < tunB.yMin || p.y > tunB.yMax) return false;
            int b = -1; float bd = 900f; for (int i = 0; i < Tunnel.Length; i++) { float d = (Tunnel[i].C - p).sqrMagnitude; if (d < bd) { bd = d; b = i; } } if (b < 0) return false;
            Vector2 f = new Vector2(-Tunnel[b].R.y, Tunnel[b].R.x); float t = Vector2.Dot(p - Tunnel[b].C, f); if (t < 0f && b > 0) b--; if (b > Tunnel.Length - 2) b = Tunnel.Length - 2;
            var A = Tunnel[b]; var B = Tunnel[b + 1]; f = new Vector2(-A.R.y, A.R.x); float k = Mathf.Clamp01(Vector2.Dot(p - A.C, f) / (B.C - A.C).magnitude);
            Vector2 c = Vector2.Lerp(A.C, B.C, k), r2 = Vector2.Lerp(A.R, B.R, k).normalized; o = Vector2.Dot(p - c, r2); s = Mathf.Lerp(A.S, B.S, k);
            at = new Section { S = s, C = c, R = r2, L = Mathf.Lerp(A.L, B.L, k), Rt = Mathf.Lerp(A.Rt, B.Rt, k), Depth = Mathf.Lerp(A.Depth, B.Depth, k) };
            return o > at.L - 0.6f && o < at.Rt + 0.6f && Vector2.Dot(p - Tunnel[0].C, new Vector2(-Tunnel[0].R.y, Tunnel[0].R.x)) > 0f;
        }
        Rect tunB;
        bool Open(float s) { return s > Wall0 && s < Cover0 || s > Cover1 && s < Wall1; }
        /// <summary>차가 지하차도로 내려갔는지 기억한다(트인 구간을 지나야만 바뀐다).</summary>
        public void Track(Vector2 p) { float s, o; Section q; if (!InTunnel(p, out s, out o, out q)) Low = false; else if (Open(s)) Low = true; }
        public bool Under(Vector2 p) { float s, o; Section q; return Low && InTunnel(p, out s, out o, out q); }
        public override float Height(Vector2 p)
        {
            float h = Ground(p), s, o; Section q; if (InTunnel(p, out s, out o, out q) && (Low || Open(s))) h -= q.Depth; return h;
        }

        // ───────────────────── 연석 ─────────────────────
        const float Cell = 8f; float cx0, cy0; int cw, ch; List<int>[] cells; bool[] paved; Vector2[] sa, sb;
        void BuildGrid()
        {
            var a = new List<Vector2>(); var b = new List<Vector2>(); Rect all = new Rect(Curbs[0][0], Vector2.zero);
            foreach (var c in Curbs) for (int i = 1; i < c.Length; i++) { a.Add(c[i - 1]); b.Add(c[i]); all.min = Vector2.Min(all.min, c[i]); all.max = Vector2.Max(all.max, c[i]); }
            sa = a.ToArray(); sb = b.ToArray(); cx0 = all.xMin - 20f; cy0 = all.yMin - 20f; cw = (int)((all.width + 40f) / Cell) + 1; ch = (int)((all.height + 40f) / Cell) + 1; cells = new List<int>[cw * ch]; paved = new bool[cw * ch]; var rows = new List<float>[ch];
            for (int i = 0; i < sa.Length; i++)
            {
                int x0 = X(Mathf.Min(sa[i].x, sb[i].x)), x1 = X(Mathf.Max(sa[i].x, sb[i].x)), y0 = Y(Mathf.Min(sa[i].y, sb[i].y)), y1 = Y(Mathf.Max(sa[i].y, sb[i].y));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int k = y * cw + x; if (cells[k] == null) cells[k] = new List<int>(); cells[k].Add(i); }
                for (int y = y0 - 1; y <= y1 + 1; y++) { if (y < 0 || y >= ch) continue; float yc = Yc(y); if ((sa[i].y > yc) == (sb[i].y > yc)) continue; if (rows[y] == null) rows[y] = new List<float>(); rows[y].Add(sa[i].x + (sb[i].x - sa[i].x) * (yc - sa[i].y) / (sb[i].y - sa[i].y)); }
            }
            for (int y = 0; y < ch; y++) { if (rows[y] == null) continue; rows[y].Sort(); int n = 0; for (int x = 0; x < cw; x++) { float xc = Xc(x); while (n < rows[y].Count && rows[y][n] < xc) n++; paved[y * cw + x] = (n & 1) == 1; } }
            tunB = new Rect(Tunnel[0].C, Vector2.zero); foreach (var t in Tunnel) { tunB.min = Vector2.Min(tunB.min, t.C); tunB.max = Vector2.Max(tunB.max, t.C); } tunB.min -= Vector2.one * 25f; tunB.max += Vector2.one * 25f;
        }
        int X(float x) { return Mathf.Clamp((int)((x - cx0) / Cell), 0, cw - 1); }
        int Y(float y) { return Mathf.Clamp((int)((y - cy0) / Cell), 0, ch - 1); }
        float Xc(int x) { return cx0 + (x + 0.5f) * Cell + 0.0137f; }
        float Yc(int y) { return cy0 + (y + 0.5f) * Cell + 0.0071f; }

        public bool OnPavement(Vector2 p)
        {
            int x = X(p.x), y = Y(p.y), k = y * cw + x; bool inside = paved[k]; var l = cells[k]; if (l == null) return inside;
            Vector2 c = new Vector2(Xc(x), Yc(y)), d = c - p; // 칸 가운데까지 가는 동안 가장자리를 몇 번 넘는지 센다
            foreach (int i in l)
            {
                Vector2 e = sb[i] - sa[i]; float s0 = Geo.Cross(d, sa[i] - p), s1 = Geo.Cross(d, sb[i] - p); if ((s0 > 0f) == (s1 > 0f)) continue;
                float t0 = Geo.Cross(e, p - sa[i]), t1 = Geo.Cross(e, c - sa[i]); if ((t0 > 0f) != (t1 > 0f)) inside = !inside;
            }
            return inside;
        }
        /// <summary>가장 가까운 연석까지의 거리(8 m 안에서만).</summary>
        public float EdgeDist(Vector2 p, out Vector2 at)
        {
            at = p; float best = Cell; int x = X(p.x), y = Y(p.y); for (int j = Mathf.Max(0, y - 1); j <= Mathf.Min(ch - 1, y + 1); j++) for (int i = Mathf.Max(0, x - 1); i <= Mathf.Min(cw - 1, x + 1); i++)
            { var l = cells[j * cw + i]; if (l == null) continue; foreach (int k in l) { Vector2 q; float d = Geo.DistToSegment(p, sa[k], sb[k], out q); if (d < best) { best = d; at = q; } } }
            return best;
        }
        bool InTrench(Vector2 p) { float s, o; Section q; return InTunnel(p, out s, out o, out q) && (Low || Open(s)); }
        public override bool CheckCurb(Vector2 p, out float depth, out Vector2 edge)
        {
            depth = 0f; edge = p; if (InTrench(p) || OnPavement(p)) return false; depth = EdgeDist(p, out edge); return true;
        }
        public override bool OnRoad(Vector2 p, float margin) { Vector2 q; return InTrench(p) || OnPavement(p) || margin > 0f && EdgeDist(p, out q) <= margin; }

        // ───────────────────── 부딪히는 것 ─────────────────────
        struct Solid { public Vector2 A, B; public float R; public string Name; public int Level; } // Level 0 땅 위, 1 지하차도 안, 2 둘 다
        const float WCell = 16f; readonly Dictionary<long, List<Solid>> solids = new Dictionary<long, List<Solid>>();
        static long Key(int x, int y) { return ((long)x << 32) ^ (uint)y; }
        void Put(Vector2 a, Vector2 b, float rad, string name, int level)
        {
            var s = new Solid { A = a, B = b, R = rad, Name = name, Level = level }; int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - rad) / WCell), x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + rad) / WCell), y0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - rad) / WCell), y1 = Mathf.FloorToInt((Mathf.Max(a.y, b.y) + rad) / WCell);
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { List<Solid> l; if (!solids.TryGetValue(Key(x, y), out l)) solids[Key(x, y)] = l = new List<Solid>(); l.Add(s); }
        }
        public void PutPole(Vector2 p, float rad, string name) { Put(p, p, rad, name, 0); }
        void BuildWalls()
        {
            foreach (var l in Rails) for (int i = 1; i < l.Length; i++) Put(l[i - 1], l[i], 0.1f, "중앙분리대", 0);
            for (int i = 1; i < TunnelRail.Length; i++) Put(TunnelRail[i - 1], TunnelRail[i], 0.1f, "중앙분리대", 1);
            for (int i = 1; i < Tunnel.Length; i++)
            {
                var a = Tunnel[i - 1]; var b = Tunnel[i]; if (b.S < Wall0 || a.S > Wall1) continue; int lv = Open((a.S + b.S) * 0.5f) ? 2 : 1;
                Put(a.C + a.R * (a.L - 0.2f), b.C + b.R * (b.L - 0.2f), 0.18f, "지하차도 벽", lv); Put(a.C + a.R * (a.Rt + 0.2f), b.C + b.R * (b.Rt + 0.2f), 0.18f, "지하차도 벽", lv);
            }
            foreach (var fo in Flyovers) // 고가차도: 옹벽 구간은 양옆 벽, 다리 구간은 교차로를 피해 교각
            {
                float hw = fo.W * 0.5f, acc = 0f, next = 0f;
                for (int i = 1; i < fo.P.Length; i++)
                {
                    Vector2 a = fo.P[i - 1], b = fo.P[i], d = (b - a).normalized, n = new Vector2(d.y, -d.x); acc += (b - a).magnitude;
                    if (fo.Wall[i] == 1 && fo.Wall[i - 1] == 1) { Put(a + n * hw, b + n * hw, 0.25f, "고가차도 옹벽", 0); Put(a - n * hw, b - n * hw, 0.25f, "고가차도 옹벽", 0); }
                    else if (fo.Wall[i] == 1) Put(b + n * hw, b - n * hw, 0.25f, "고가차도 옹벽", 0); // 옹벽이 시작되는 앞면
                    else if (acc >= next)
                    {
                        bool nearJ = false; foreach (var J in Junctions) if ((J.C - b).sqrMagnitude < 34f * 34f) nearJ = true;
                        if (!nearJ) { fo.Piers.Add(b); Put(b + d * 0.8f, b - d * 0.8f, 0.9f, "고가차도 교각", 0); next = acc + 26f; }
                    }
                }
            }
            foreach (var t in Trees) Put(new Vector2(t.x, t.y), new Vector2(t.x, t.y), 0.14f * t.z, "가로수", 0);
            foreach (var t in Lamps) Put(new Vector2(t.x, t.y), new Vector2(t.x, t.y), 0.1f, "가로등", 0);
            foreach (var b in Buildings) for (int i = 0; i < b.P.Length; i++) Put(b.P[i], b.P[(i + 1) % b.P.Length], 0.1f, "건물", 0);
        }
        /// <summary>움직이는 다른 차(RoadAI 가 매 프레임 채운다).</summary>
        public struct Mover { public Vector2 C, F; public bool Low; public float Half, V; }
        public readonly List<Mover> Movers = new List<Mover>();
        public override bool ResolveStructureCollision(Vector2 c, Vector2 rt, Vector2 f, float hx, float hz, out Vector2 total, out string hit)
        {
            total = Vector2.zero; hit = null; bool any = false, low = Under(c); float rad = hz + 1f;
            foreach (var m in Movers)
            {
                if (m.Low != low || (m.C - c).sqrMagnitude > (hz + m.Half + 2f) * (hz + m.Half + 2f)) continue;
                for (int k = -1; k <= 1; k++) { Vector2 push; if (Geo.OverlapBoxCircle(c + total, rt, f, hx, hz, m.C + m.F * (k * (m.Half - 0.9f)), 0.92f, out push)) { total += push; hit = hit ?? "다른 차"; any = true; } }
            }
            for (int x = Mathf.FloorToInt((c.x - rad) / WCell); x <= Mathf.FloorToInt((c.x + rad) / WCell); x++) for (int y = Mathf.FloorToInt((c.y - rad) / WCell); y <= Mathf.FloorToInt((c.y + rad) / WCell); y++)
            {
                List<Solid> l; if (!solids.TryGetValue(Key(x, y), out l)) continue;
                foreach (var s in l)
                {
                    if (s.Level != 2 && s.Level != (low ? 1 : 0)) continue; Vector2 push;
                    bool h = s.A == s.B ? Geo.OverlapBoxCircle(c + total, rt, f, hx, hz, s.A, s.R, out push) : Geo.OverlapBoxSegment(c + total, rt, f, hx, hz, s.A, s.B, s.R, out push);
                    if (!h) continue; total += push; if (hit == null) hit = s.Name; any = true;
                }
            }
            return any;
        }

        // ───────────────────── 차로 찾기 ─────────────────────
        readonly Dictionary<long, List<int>> laneCells = new Dictionary<long, List<int>>();
        void Crossings()
        {
            foreach (var l in Lanes) foreach (var p in l.P) { long k = Key(Mathf.FloorToInt(p.x / WCell), Mathf.FloorToInt(p.y / WCell)); List<int> q; if (!laneCells.TryGetValue(k, out q)) laneCells[k] = q = new List<int>(); if (q.Count == 0 || q[q.Count - 1] != l.Id) q.Add(l.Id); }
            var js = new List<Lane>(); foreach (var l in Lanes) if (l.Junction) js.Add(l);
            for (int i = 0; i < js.Count; i++) for (int j = i + 1; j < js.Count; j++)
            {
                Lane a = js[i], b = js[j]; if ((a.P[a.P.Length / 2] - b.P[b.P.Length / 2]).magnitude > (a.Length + b.Length) * 0.6f || (a.P[0] - b.P[0]).magnitude < 1.5f) continue; bool hit = false; // 같은 차로에서 갈라진 것은 뺀다
                for (int m = 0; m < a.P.Length && !hit; m++) for (int n = 0; n < b.P.Length; n++) if ((a.P[m] - b.P[n]).sqrMagnitude < 4.4f && Mathf.Abs(a.Dz[m] - b.Dz[n]) < 2f) { hit = true; break; }
                if (hit) { a.Cross.Add(b.Id); b.Cross.Add(a.Id); }
            }
        }
        /// <summary>그 자리의 차로. heading 과 방향이 같은 것을 먼저 찾는다. 없으면 null.</summary>
        public Lane Find(Vector2 p, Vector2 fwd, float max, bool low, out float u, out float off, bool any = false)
        {
            Lane best = null; float bd = max; u = off = 0f;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            {
                List<int> q; if (!laneCells.TryGetValue(Key(Mathf.FloorToInt(p.x / WCell) + x, Mathf.FloorToInt(p.y / WCell) + y), out q)) continue;
                foreach (int id in q)
                {
                    var l = Lanes[id]; float o, v = l.Project(p, out o); if (Mathf.Abs(o) > bd || v < -2f || v > l.Length + 2f) continue; Vector2 d; float dz; l.At(v, out d, out dz);
                    if ((dz < -1.5f) != low && Mathf.Abs(dz) > 1.5f) continue; if (!any && Vector2.Dot(d, fwd) < 0.5f) continue; float c = Mathf.Abs(o) + (l.Junction ? 0.4f : 0f); if (c >= bd) continue; bd = c; best = l; u = v; off = o;
                }
            }
            return best;
        }
    }
}
