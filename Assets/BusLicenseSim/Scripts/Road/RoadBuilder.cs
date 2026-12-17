using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusSim
{
    /// <summary>도로주행 코스의 신호등을 켜고 끈다. 신호 주기는 RoadCourse.Light 가 정한다.</summary>
    public class RoadSignals : MonoBehaviour
    {
        public RoadCourse R; public Renderer[][] Heads; int[] shown;
        void Update()
        {
            if (R == null || Heads == null) return;
            R.TickSignals(Time.deltaTime); if (shown == null) shown = new int[Heads.Length];
            for (int a = 0; a < Heads.Length; a++)
            {
                if (Heads[a] == null) continue; int l = R.Light(a); if (l == shown[a]) continue; shown[a] = l;
                for (int k = 0; k < 4; k++) Heads[a][k].sharedMaterial = CourseBuilder.Lamp(k, (l & (1 << k)) != 0);
            }
        }
    }

    /// <summary>경전철 전동차: 고가 위를 오가며 끝에서 20초 선다. 두 대는 반대 방향 선로(±1.3 m)를 쓴다.</summary>
    public class RoadTrains : MonoBehaviour
    {
        public Vector3[] Path; public readonly List<Transform> Cars = new List<Transform>(); float[] at; int[] dir; float[] wait; float total;
        void Start()
        {
            total = 0f; for (int i = 1; i < Path.Length; i++) total += (Path[i] - Path[i - 1]).magnitude;
            at = new float[Cars.Count]; dir = new int[Cars.Count]; wait = new float[Cars.Count]; for (int k = 0; k < Cars.Count; k++) { at[k] = total * (0.25f + 0.5f * k); dir[k] = k == 0 ? 1 : -1; }
        }
        void Update()
        {
            for (int k = 0; k < Cars.Count; k++)
            {
                if (wait[k] > 0f) wait[k] -= Time.deltaTime; else { at[k] += dir[k] * 15f * Time.deltaTime; if (at[k] > total - 8f || at[k] < 8f) { at[k] = Mathf.Clamp(at[k], 8f, total - 8f); dir[k] = -dir[k]; wait[k] = 20f; } }
                float s = at[k]; int i = 1; while (i < Path.Length - 1 && s > (Path[i] - Path[i - 1]).magnitude) { s -= (Path[i] - Path[i - 1]).magnitude; i++; }
                Vector3 a = Path[i - 1], b = Path[i], f = (b - a).normalized; Vector3 side = Vector3.Cross(Vector3.up, f).normalized * (dir[k] > 0 ? 1.3f : -1.3f);
                Cars[k].localPosition = a + f * Mathf.Min(s, (b - a).magnitude) + side + Vector3.up * 0.35f; Cars[k].localRotation = Quaternion.LookRotation(f); // 지도 기준(장내기능 때는 지도째 옮겨 둔다)
            }
        }
    }

    /// <summary>
    /// 용인 도로주행 코스의 모습. 노면·연석·지하차도·건물·나무·가로등·신호등·고가철도를 RoadCourse 자료로 만든다.
    /// 멀리 있는 작은 것은 카메라 층별 거리로 그리지 않는다(층 20 = 300 m, 층 21 = 700 m).
    /// </summary>
    public partial class CourseBuilder
    {
        public const int SmallLayer = 20, TreeLayer = 21;
        RoadCourse R;

        /// <summary>160 m 칸마다 따로 묶는다. 멀리 있는 칸은 화면 밖이면 그리지 않는다.</summary>
        class Bins
        {
            readonly Dictionary<long, MeshB> d = new Dictionary<long, MeshB>();
            public MeshB this[Vector2 p] { get { long k = ((long)Mathf.FloorToInt(p.x / 160f) << 32) ^ (uint)Mathf.FloorToInt(p.y / 160f); MeshB m; if (!d.TryGetValue(k, out m)) d[k] = m = new MeshB(); return m; } }
            public void Build(CourseBuilder b, string name, Material mat, bool shadow, int layer = 0)
            {
                foreach (var m in d.Values) { if (m.V.Count == 0) continue; var g = b.Put(m, name, mat, shadow); g.layer = layer; }
                d.Clear();
            }
        }

        /// <summary>바라보는 쪽(want)으로 앞면이 오게 넣는다. a,b = 아래 두 점, c,d = 위 두 점.</summary>
        static void Face(MeshB m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 want, Rect uv)
        {
            Vector3 n = Vector3.Cross(d - a, c - a); if (Vector3.Dot(n, want) >= 0f) m.Quad(a, b, c, d, uv, want.normalized); else m.Quad(b, a, d, c, new Rect(uv.xMax, uv.yMin, -uv.width, uv.height), want.normalized);
        }
        static readonly Rect UV1 = new Rect(0, 0, 1, 1);

        /// <summary>바닥 가운데 p, 반지름 r, 높이 h 인 n각 기둥(옆면만).</summary>
        static void Cyl(MeshB m, Vector3 p, float r, float h, int n = 8)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n; Vector3 o0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, o1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                Face(m, p + o0, p + o1, p + o1 + Vector3.up * h, p + o0 + Vector3.up * h, o0 + o1, UV1);
            }
        }
        /// <summary>a 에서 b 로 놓인 각기둥 막대(단면 w×h, 아래쪽 높이 기준).</summary>
        static void Beam(MeshB m, Vector3 a, Vector3 b, float w, float h)
        {
            Vector3 f = b - a; if (f.sqrMagnitude < 1e-4f) return; Vector3 s = Vector3.Cross(Vector3.up, f).normalized * (w * 0.5f), u = Vector3.up * h;
            Face(m, a + s, b + s, b + s + u, a + s + u, s, UV1); Face(m, a - s, b - s, b - s + u, a - s + u, -s, UV1); Face(m, a + u - s, b + u - s, b + u + s, a + u + s, Vector3.up, UV1);
            Face(m, a - s, a + s, a + s + u, a - s + u, -f, UV1); Face(m, b - s, b + s, b + s + u, b - s + u, f, UV1);
        }

        static Material paver;
        /// <summary>회색과 분홍빛이 섞인 보도블록(20×10 cm, 엇갈려 깔기).</summary>
        static Material Paver()
        {
            if (paver != null) return paver; MeshTools.Globals();
            var photo = Resources.Load<Texture2D>("Tex/brick_pavement_04"); // 붉은 벽돌 보도블록 사진(Poly Haven, CC0), 2 m
            if (photo != null) { photo.anisoLevel = 8; paver = new Material(Resources.Load<Shader>("BusGround")) { mainTexture = photo }; paver.SetFloat("_Size", 2f); paver.SetFloat("_Mix", 0f); paver.SetFloat("_Macro", 0.15f); paver.SetFloat("_Smooth", 0.1f); return paver; }
            paver = new Material(Resources.Load<Shader>("BusGround")) { mainTexture = MeshTools.MakeTex(1024, 1024, (u, v) =>
            {
                float by = v * 30f; int row = (int)by; float bx = u * 15f + (row & 1) * 0.5f; int col = (int)bx; float fx = Mathf.Repeat(bx, 1f), fy = Mathf.Repeat(by, 1f);
                if (fx < 0.03f || fy < 0.06f) return new Color(0.30f, 0.30f, 0.29f);
                float h = MeshTools.Hash(col % 15, row % 30, 51), g = 0.50f + h * 0.10f + (MeshTools.Noise(u, v, 256, 52) - 0.5f) * 0.06f;
                return h > 0.78f ? new Color(g * 0.95f, g * 0.93f, g * 0.90f) : new Color(g * 1.10f, g * 0.72f, g * 0.64f); // 길에서 본 것: 붉은 벽돌색 사이에 회색이 섞인다
            }, true) };
            paver.SetFloat("_Size", 3f); paver.SetFloat("_Mix", 0f); paver.SetFloat("_Macro", 0.25f); paver.SetFloat("_Smooth", 0.06f); return paver;
        }

        float TDepth(Vector2 p) { float s, o; RoadCourse.Section q; return R.InTunnel(p, out s, out o, out q) ? q.Depth : 0f; }

        CourseData RunRoad(Transform parent, LicenseKind license)
        {
            R = RoadCourse.Load(); C = R; R.UseCourse(SimRoot.RoadCourseName); R.License = license; R.Low = false; R.ResetSignals();
            R.PrepareField(); // 장내기능 코스 자리: 땅을 평평하게, 그 안의 나무·건물·가로등은 뺀다
            root = new GameObject("RoadCourse").transform; root.SetParent(parent, false);
            Shader.SetGlobalTexture("_BusWear", Texture2D.blackTexture); Shader.SetGlobalVector("_BusWearRect", new Vector4(0, 0, 1e-4f, 1e-4f));
            ReadSigns(); Surfaces(); Curbs(); Tunnel(); Rails(); Lamps(); Trees(); Hedges(); PowerLines(); Buildings(); Viaduct(); Overpass(); Bridges(); Flyovers(); SceneRoads(); Signals(); Furniture(); RoadSigns(); TestCentre();
            return R;
        }

        // ───────────────────── 노면 ─────────────────────
        void Surfaces()
        {
            var paint = new Dictionary<string, Material> {
                { "road", MeshTools.Surface("asphalt") }, { "walk", Paver() }, { "ground", MeshTools.Surface("grass") }, { "lot", MeshTools.Surface("concrete") }, { "far", MeshTools.Surface("forest") },
                { "white", MeshTools.RoadPaint(new Color(0.84f, 0.84f, 0.82f), 0.6f) }, { "yellow", MeshTools.RoadPaint(new Color(0.88f, 0.60f, 0.08f), 0.5f) }, { "red", MeshTools.RoadPaint(new Color(0.52f, 0.16f, 0.12f), 0.4f) } };
            paint["whiteT"] = paint["white"]; paint["yellowT"] = paint["yellow"];
            // 빨간 색칠 노면을 먼저, 차선은 그 위에 그린다(같은 순서로 그리면 가까이서 차선이 빨간 칠에 덮인다)
            paint["pink"] = MeshTools.RoadPaint(new Color(0.86f, 0.38f, 0.62f), 0.3f); paint["green"] = MeshTools.RoadPaint(new Color(0.20f, 0.62f, 0.36f), 0.3f); // 노면 색깔 유도선
            paint["red"].renderQueue = 2001; paint["pink"].renderQueue = 2001; paint["green"].renderQueue = 2001; paint["white"].renderQueue = 2002; paint["yellow"].renderQueue = 2002;
            foreach (var pt in R.Patches)
            {
                bool t = pt.Mat.EndsWith("T"), line = t || pt.Mat == "white" || pt.Mat == "yellow" || pt.Mat == "red" || pt.Mat == "pink" || pt.Mat == "green";
                float lift = pt.Mat == "walk" ? 0.15f : pt.Mat == "ground" || pt.Mat == "lot" ? 0.12f : pt.Mat == "far" ? 0.05f : pt.Mat == "red" ? 0.012f : pt.Mat == "pink" || pt.Mat == "green" ? 0.018f : line ? 0.025f : 0f;
                // 큰 삼각형을 잘게 나눠 땅의 굴곡을 따르게 한다(안 나누면 도로면이 차선을 덮거나 바퀴가 떠 보인다)
                float step = pt.Mat == "far" ? 0f : pt.Mat == "ground" || pt.Mat == "lot" ? 8f : 2.5f; var V2 = new List<Vector2>(); var T2 = new List<int>(); Subdivide(pt.V, pt.T, step, V2, T2);
                var v = new Vector3[V2.Count]; for (int i = 0; i < v.Length; i++) { Vector2 p = V2[i]; v[i] = Geo.To3(p, R.Ground(p) + lift - (t ? TDepth(p) : 0f)); }
                var m = new Mesh { name = pt.Mat, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.vertices = v; m.triangles = T2.ToArray(); m.RecalculateNormals();
                if (m.normals.Length > 0 && m.normals[0].y < 0f) { var tr = T2.ToArray(); System.Array.Reverse(tr); m.triangles = tr; m.RecalculateNormals(); }
                m.RecalculateBounds(); var g = MeshTools.Obj(pt.Mat, root, m, paint[pt.Mat], Vector3.zero, Quaternion.identity); var mr = g.GetComponent<MeshRenderer>(); mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// 삼각형을 step(m) 간격으로 나눈다. 변마다 나누는 수를 그 변의 길이로만 정해서, 이웃 삼각형과 맞닿은 변이 똑같이 나뉘어 틈이 생기지 않는다
        /// (안쪽 격자점 중 변 위의 점은 그 변의 나눔점으로 붙인다. 넓이 0 삼각형이 생겨도 그리는 데는 문제없다).
        /// </summary>
        static void Subdivide(Vector2[] V, int[] T, float step, List<Vector2> outV, List<int> outT)
        {
            if (step <= 0f) { outV.AddRange(V); outT.AddRange(T); return; }
            var map = new Dictionary<long, int>(); System.Func<Vector2, int> add = q => { long k = ((long)Mathf.RoundToInt(q.x * 100f) << 32) ^ (uint)Mathf.RoundToInt(q.y * 100f); int id; if (!map.TryGetValue(k, out id)) { id = outV.Count; outV.Add(q); map[k] = id; } return id; };
            System.Func<Vector2, Vector2, int> parts = (a, b) => Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / step), 1, 60);
            for (int t = 0; t + 2 < T.Length; t += 3)
            {
                Vector2 a = V[T[t]], b = V[T[t + 1]], c = V[T[t + 2]]; int kab = parts(a, b), kac = parts(a, c), kbc = parts(b, c), n = Mathf.Max(kab, Mathf.Max(kac, kbc));
                if (n == 1) { outT.Add(add(a)); outT.Add(add(b)); outT.Add(add(c)); continue; }
                var idx = new int[n + 1, n + 1];
                for (int i = 0; i <= n; i++) for (int j = 0; i + j <= n; j++)
                {
                    Vector2 q;
                    if (j == 0) q = Vector2.Lerp(a, b, Mathf.Round(i / (float)n * kab) / kab);
                    else if (i == 0) q = Vector2.Lerp(a, c, Mathf.Round(j / (float)n * kac) / kac);
                    else if (i + j == n) q = Vector2.Lerp(b, c, Mathf.Round(j / (float)n * kbc) / kbc);
                    else q = a + (b - a) * (i / (float)n) + (c - a) * (j / (float)n);
                    idx[i, j] = add(q);
                }
                for (int i = 0; i < n; i++) for (int j = 0; i + j < n; j++)
                {
                    outT.Add(idx[i, j]); outT.Add(idx[i + 1, j]); outT.Add(idx[i, j + 1]);
                    if (i + j + 1 < n) { outT.Add(idx[i + 1, j]); outT.Add(idx[i + 1, j + 1]); outT.Add(idx[i, j + 1]); }
                }
            }
        }

        /// <summary>포장면 가장자리의 연석: 차도 쪽(왼쪽)을 보는 15 cm 턱과 윗면.</summary>
        void Curbs()
        {
            var b = new Bins();
            foreach (var c in R.Curbs) for (int i = 1; i < c.Length; i++)
            {
                Vector2 a2 = c[i - 1], b2 = c[i], d = b2 - a2; if (d.sqrMagnitude < 1e-4f) continue; d.Normalize(); Vector2 rt = new Vector2(d.y, -d.x);
                if (TDepth((a2 + b2) * 0.5f) > 0.3f) continue; // 지하차도 가장자리는 벽이 따로 있다
                float ha = R.Ground(a2), hb = R.Ground(b2); var m = b[a2];
                Face(m, Geo.To3(a2, ha - 0.03f), Geo.To3(b2, hb - 0.03f), Geo.To3(b2, hb + 0.155f), Geo.To3(a2, ha + 0.155f), Geo.To3(-rt, 0f), UV1);
                Face(m, Geo.To3(a2, ha + 0.155f), Geo.To3(b2, hb + 0.155f), Geo.To3(b2 + rt * 0.18f, hb + 0.155f), Geo.To3(a2 + rt * 0.18f, ha + 0.155f), Vector3.up, UV1);
            }
            b.Build(this, "Curb", MeshTools.Surface("curb"), false);
        }

        // ───────────────────── 지하차도 ─────────────────────
        void Tunnel()
        {
            var floor = new MeshB(); var wall = new MeshB(); var frame = new MeshB(); var tile = new MeshB(); var green = new MeshB(); var top = new MeshB(); var lamp = new MeshB(); var steel = new MeshB(); var glass = new MeshB(); var T = R.Tunnel;
            for (int i = 1; i < T.Length; i++)
            {
                var a = T[i - 1]; var b = T[i]; float sm = (a.S + b.S) * 0.5f; if (b.S < R.Wall0 - 1f || a.S > R.Wall1 + 1f) continue;
                System.Func<RoadCourse.Section, float, float, Vector3> P = (q, o, dy) => { Vector2 p = q.C + q.R * o; return Geo.To3(p, R.Ground(p) - q.Depth + dy); };
                System.Func<RoadCourse.Section, float, float, Vector3> G = (q, o, dy) => { Vector2 p = q.C + q.R * o; return Geo.To3(p, R.Ground(q.C) + dy); };
                { // 바닥을 2 m 폭 띠로 나눠 땅 굴곡을 따른다(한 장이면 가운데가 떠서 차선을 덮는다)
                    int nk = Mathf.Max(1, Mathf.CeilToInt((a.Rt - a.L + 0.4f) / 2f));
                    for (int k = 0; k < nk; k++) { float u0 = k / (float)nk, u1 = (k + 1) / (float)nk; System.Func<RoadCourse.Section, float, float> O = (q, u) => Mathf.Lerp(q.L - 0.2f, q.Rt + 0.2f, u); Face(floor, P(a, O(a, u0), 0f), P(b, O(b, u0), 0f), P(b, O(b, u1), 0f), P(a, O(a, u1), 0f), Vector3.up, UV1); }
                }
                bool cover = sm > R.Cover0 && sm < R.Cover1, open = !cover;
                foreach (int sd in new[] { -1, 1 })
                {
                    float oa = sd < 0 ? a.L - 0.2f : a.Rt + 0.2f, ob = sd < 0 ? b.L - 0.2f : b.Rt + 0.2f; Vector3 inward = Geo.To3(a.R * -sd, 0f);
                    float ta = cover ? -0.9f : 0.15f, tb = ta;
                    Face(tile, P(a, oa, 0f), P(b, ob, 0f), G(b, ob, tb), G(a, oa, ta), inward, UV1);
                    Vector3 iw = inward * 0.02f; Face(wall, P(a, oa, 0f) + iw, P(b, ob, 0f) + iw, P(b, ob, 1.1f) + iw, P(a, oa, 1.1f) + iw, inward, UV1); Face(green, P(a, oa, 1.1f) + iw, P(b, ob, 1.1f) + iw, P(b, ob, 1.25f) + iw, P(a, oa, 1.25f) + iw, inward, UV1);
                    if (open) // 지상 쪽 방호벽(높이 1 m)과 난간
                    {
                        Vector3 o2 = Geo.To3(a.R * sd * 0.35f, 0f);
                        Face(wall, G(a, oa, 0.15f), G(b, ob, 0.15f), G(b, ob, 1.05f), G(a, oa, 1.05f), -inward, UV1); Face(wall, G(a, oa, 1.05f) - o2 * 0f, G(b, ob, 1.05f), G(b, ob, 1.05f) + o2, G(a, oa, 1.05f) + o2, Vector3.up, UV1);
                        Face(wall, G(a, oa, 0.15f) + o2, G(b, ob, 0.15f) + o2, G(b, ob, 1.05f) + o2, G(a, oa, 1.05f) + o2, -inward, UV1);
                        Beam(steel, G(a, oa, 1.75f) + o2 * 0.5f, G(b, ob, 1.75f) + o2 * 0.5f, 0.06f, 0.06f);
                    }
                }
                if (cover)
                {
                    Face(top, G(a, a.L - 0.2f, -0.9f), G(b, b.L - 0.2f, -0.9f), G(b, b.Rt + 0.2f, -0.9f), G(a, a.Rt + 0.2f, -0.9f), Vector3.down, UV1);
                    if (Mathf.Repeat(a.S, 6f) > Mathf.Repeat(b.S, 6f)) foreach (float f in new[] { 0.25f, 0.75f }) { float o = Mathf.Lerp(a.L, a.Rt, f); Vector3 c = G(a, o, -0.98f); lamp.Box(c, new Vector3(0.5f, 0.06f, 1.2f), Quaternion.LookRotation(Geo.To3(new Vector2(-a.R.y, a.R.x), 0f))); }
                }
                if (sm > R.Canopy0 && sm < R.Canopy1) // 유리 지붕: 둥근 강철 틀 위에 유리
                {
                    const int k = 8; float wa = a.Rt - a.L + 0.4f, wb = b.Rt - b.L + 0.4f;
                    for (int j = 0; j < k; j++)
                    {
                        float u0 = j / (float)k, u1 = (j + 1) / (float)k; System.Func<RoadCourse.Section, float, float, Vector3> arc = (q, u, w) => G(q, q.L - 0.2f + w * u, 1.05f + Mathf.Sin(u * Mathf.PI) * 2.6f);
                        Face(glass, arc(a, u0, wa), arc(b, u0, wb), arc(b, u1, wb), arc(a, u1, wa), Vector3.up, UV1);
                        if (Mathf.Repeat(a.S, 2.4f) > Mathf.Repeat(b.S, 2.4f)) Beam(frame, arc(a, u0, wa) - Vector3.up * 0.22f, arc(a, u1, wa) - Vector3.up * 0.22f, 0.16f, 0.22f);
                        Beam(frame, arc(a, u0, wa) - Vector3.up * 0.08f, arc(b, u0, wb) - Vector3.up * 0.08f, 0.06f, 0.06f);
                    }
                }
            }
            // 덮개 구간: 입구·출구의 베이지 벽 띠와 '강남대지하차도' 이름판, 안쪽의 가운데 벽(로드뷰 2026-07: 두 굴로 나뉜다)
            var portal = new MeshB(); var rl = R.TunnelRail;
            foreach (float sEnd in new[] { R.Cover0, R.Cover1 })
            {
                var q = T[0]; float best = 1e9f; foreach (var t in T) { float dd = Mathf.Abs(t.S - sEnd); if (dd < best) { best = dd; q = t; } }
                Vector2 fw = new Vector2(-q.R.y, q.R.x); float flo = R.Ground(q.C) - q.Depth, topY = R.Ground(q.C) + 1.05f, bot = flo + 4.6f, o0 = q.L - 0.6f, o1 = q.Rt + 0.6f;
                portal.Box(Geo.To3(q.C + q.R * ((o0 + o1) * 0.5f), (bot + topY) * 0.5f), new Vector3(o1 - o0, topY - bot, 0.8f), Quaternion.LookRotation(Geo.To3(fw, 0f)));
                Vector2 c0 = q.C + q.R * o0, c1 = q.C + q.R * o1; Face(portal, Geo.To3(c0 - fw * 0.4f, bot), Geo.To3(c1 - fw * 0.4f, bot), Geo.To3(c1 + fw * 0.4f, bot), Geo.To3(c0 + fw * 0.4f, bot), Vector3.down, UV1);
                float om = 0f, bm = 1e9f; foreach (var p in rl) { float dd = (p - q.C).sqrMagnitude; if (dd < bm) { bm = dd; om = Vector2.Dot(p - q.C, q.R); } }
                bool entry = sEnd == R.Cover0; Vector2 face = entry ? -fw : fw; float oc = entry ? (om + q.Rt) * 0.5f : (q.L + om) * 0.5f; // 그 입구로 들어가는 쪽 굴 위
                NamePlate("강남대지하차도", Geo.To3(q.C + q.R * oc + face * 0.42f, bot + 0.95f), face, 4.2f, 0.53f);
            }
            for (int i = 1; i < rl.Length; i++)
            {
                Vector2 p0 = rl[i - 1], p1 = rl[i]; float s0, s1, oo; RoadCourse.Section q0, q1; if (!R.InTunnel(p0, out s0, out oo, out q0) || !R.InTunnel(p1, out s1, out oo, out q1)) continue;
                if (Mathf.Min(s0, s1) < R.Cover0 || Mathf.Max(s0, s1) > R.Cover1) continue; Vector2 n = (p1 - p0).normalized; n = new Vector2(n.y, -n.x);
                foreach (int sd in new[] { -1, 1 })
                {
                    Vector2 a = p0 + n * (0.25f * sd), b = p1 + n * (0.25f * sd);
                    Face(portal, Geo.To3(a, R.Ground(p0) - q0.Depth), Geo.To3(b, R.Ground(p1) - q1.Depth), Geo.To3(b, R.Ground(q1.C) - 0.85f), Geo.To3(a, R.Ground(q0.C) - 0.85f), Geo.To3(n * sd, 0f), UV1);
                }
            }
            Put(portal, "TunnelPortal", MeshKit.Lit(new Color(0.84f, 0.82f, 0.76f), 0.15f), true);
            var tr = R.TunnelRail; for (int i = 1; i < tr.Length; i++) { Vector3 p = Geo.To3(tr[i - 1], R.Ground(tr[i - 1]) - TDepth(tr[i - 1])), q = Geo.To3(tr[i], R.Ground(tr[i]) - TDepth(tr[i])); Beam(steel, p + Vector3.up * 0.55f, q + Vector3.up * 0.55f, 0.06f, 0.3f); if (i % 2 == 0) Beam(steel, p, p + Vector3.up * 0.85f + (q - p).normalized * 0.1f, 0.1f, 0.1f); }
            Put(floor, "TunnelFloor", MeshTools.Surface("asphalt"), false); Put(wall, "TunnelWall", Tile(true), true); Put(tile, "TunnelTile", Tile(false), true); Put(green, "TunnelStripe", MeshKit.Lit(new Color(0.30f, 0.31f, 0.32f), 0.2f), false); Put(top, "TunnelRoof", MeshKit.Lit(new Color(0.42f, 0.42f, 0.40f), 0.05f), false);
            Put(frame, "CanopyFrame", MeshKit.Lit(new Color(0.30f, 0.33f, 0.35f), 0.4f), true); Put(lamp, "TunnelLamps", MeshKit.Unlit(new Color(1f, 0.90f, 0.70f)), false); Put(steel, "TunnelSteel", MeshKit.Lit(new Color(0.62f, 0.64f, 0.66f), 0.5f), true);
            var gm = new Material(Resources.Load<Shader>("BusGlass")) { mainTexture = Texture2D.blackTexture }; gm.SetColor("_Tint", new Color(0.78f, 0.86f, 0.86f, 0.30f)); // 반투명 폴리카보네이트
            var gg = Put(glass, "TunnelCanopy", gm, false);
            var back = new MeshB(); back.V.AddRange(glass.V); back.N.AddRange(glass.N.ConvertAll(n => -n)); back.U.AddRange(glass.U); for (int i = 0; i < glass.T.Count; i += 3) back.T.AddRange(new[] { glass.T[i], glass.T[i + 2], glass.T[i + 1] }); Put(back, "TunnelCanopyIn", gm, false);
        }

        // ───────────────────── 가드레일, 봉, 가로등 ─────────────────────
        void Rails()
        {
            var b = new Bins(); var o = new Bins(); var wb = new Bins();
            foreach (var l in R.Rails)
            {
                float acc = 0f;
                for (int i = 1; i < l.Length; i++)
                {
                    Vector3 p = Geo.To3(l[i - 1], R.Ground(l[i - 1])), q = Geo.To3(l[i], R.Ground(l[i])); var m = b[l[i - 1]];
                    Beam(m, p + Vector3.up * 0.48f, q + Vector3.up * 0.48f, 0.07f, 0.32f); float len = (q - p).magnitude;
                    for (float s = Mathf.Repeat(-acc, 2f); s < len; s += 2f) { Vector3 c = Vector3.Lerp(p, q, s / len); m.Box(c, new Vector3(0.1f, 0.85f, 0.1f)); }
                    acc += len;
                }
            }
            foreach (var p in R.Posts) { Vector3 c = Geo.To3(p, R.Ground(p)); Cyl(o[p], c, 0.04f, 0.78f, 6); foreach (float z in new[] { 0.42f, 0.6f }) Cyl(wb[p], c + Vector3.up * z, 0.043f, 0.08f, 6); }
            b.Build(this, "Guardrail", MeshKit.Lit(new Color(0.74f, 0.75f, 0.76f), 0.55f), true, SmallLayer);
            o.Build(this, "Posts", MeshKit.Lit(new Color(0.95f, 0.30f, 0.04f), 0.3f), false, SmallLayer); wb.Build(this, "PostBands", MeshKit.Lit(new Color(0.92f, 0.92f, 0.9f), 0.4f), false, SmallLayer);
        }

        void Lamps()
        {
            if (ModelLib.Get("street_lamp").Length > 0)
            {
                var sc = new ModelLib.Scatter();
                foreach (var l in R.Lamps) { Vector2 p = new Vector2(l.x, l.y), f = Geo.Fwd(l.z); sc.Add("street_lamp", Geo.To3(p, R.Ground(p) + 0.12f), Quaternion.LookRotation(Geo.To3(-f, 0f))); R.PutPole(p, 0.2f, "가로등"); }
                sc.Build(root, "StreetLamp", SmallLayer); return;
            }
            var b = new Bins(); var head = new Bins();
            foreach (var l in R.Lamps)
            {
                Vector2 p = new Vector2(l.x, l.y), f = Geo.Fwd(l.z); Vector3 c = Geo.To3(p, R.Ground(p) + 0.12f); var m = b[p];
                Cyl(m, c, 0.11f, 1.2f, 8); Cyl(m, c + Vector3.up * 1.2f, 0.08f, 8.0f, 8);
                Vector3 top = c + Vector3.up * 9.1f, tip = top + Geo.To3(f * 2.2f, 0.25f); Beam(m, c + Vector3.up * 8.8f, top, 0.12f, 0.12f); Beam(m, top, tip, 0.09f, 0.09f);
                head[p].Box(tip + Geo.To3(f * 0.35f, -0.12f), new Vector3(0.36f, 0.12f, 0.75f), Quaternion.LookRotation(Geo.To3(f, 0f)));
            }
            b.Build(this, "StreetLamp", MeshKit.Lit(new Color(0.55f, 0.57f, 0.59f), 0.45f), true, SmallLayer); head.Build(this, "LampHead", MeshKit.Lit(new Color(0.30f, 0.31f, 0.33f), 0.5f), false, SmallLayer);
        }

        // ───────────────────── 나무 ─────────────────────
        void Trees()
        {
            var tints = new[] { MeshTools.Leaves(new Color(0.20f, 0.31f, 0.10f)), MeshTools.Leaves(new Color(0.15f, 0.25f, 0.10f)), MeshTools.Leaves(new Color(0.30f, 0.36f, 0.13f)) };
            var rr = new System.Random(7); System.Func<float> Rn = () => (float)rr.NextDouble();
            var street = new Mesh[3]; var woods = new Mesh[3];
            for (int k = 0; k < 3; k++)
            {
                var lobes = new Vector4[6]; for (int q = 0; q < 6; q++) { float a = q * 1.2f + k; lobes[q] = new Vector4(Mathf.Cos(a) * (q == 5 ? 0.1f : 0.9f), q == 5 ? 5.0f : 3.4f + Rn() * 1.0f, Mathf.Sin(a) * (q == 5 ? 0.1f : 0.9f), 1.0f + Rn() * 0.3f); }
                street[k] = MeshTools.LeafCloud(lobes, 150, 0.5f, 0.85f, 30 + k);
                var wl = new Vector4[3]; for (int q = 0; q < 3; q++) { float a = q * 2.1f + k; wl[q] = new Vector4(Mathf.Cos(a) * 1.2f, 5.5f + Rn() * 2f, Mathf.Sin(a) * 1.2f, 2.0f + Rn() * 0.5f); }
                woods[k] = MeshTools.LeafCloud(wl, 42, 1.15f, 0.8f, 40 + k);
            }
            var groups = new Dictionary<long, List<CombineInstance>>(); var bark = new Bins();
            foreach (var t in R.Trees)
            {
                Vector2 p = new Vector2(t.x, t.y); float s = t.z; bool wood = t.w > 0.5f; int k = rr.Next(3), tint = wood ? (rr.Next(3) == 0 ? 2 : 1) : rr.Next(4) == 0 ? 1 : rr.Next(2) * 2;
                bool hide = false; foreach (var sg in signRows) { Vector2 sd = p - sg.P; float al = Vector2.Dot(sd, sg.F), la = sd.x * sg.F.y - sd.y * sg.F.x; if (la > 0f && la < 17f && al > (sg.Kind == 'A' || sg.Kind == 'G' ? -12f : -24f) && al < 3f) { hide = true; break; } } if (hide) continue; // 표지판을 가리는 가로수는 심지 않는다
                Vector3 c = Geo.To3(p, R.Ground(p) + 0.1f); Cyl(bark[p], c, 0.13f * s, (wood ? 5.0f : 3.6f) * s, 6);
                long key = (((long)Mathf.FloorToInt(p.x / 160f) << 32) ^ (uint)Mathf.FloorToInt(p.y / 160f)) * 3 + tint; List<CombineInstance> l; if (!groups.TryGetValue(key, out l)) groups[key] = l = new List<CombineInstance>();
                l.Add(new CombineInstance { mesh = wood ? woods[k] : street[k], transform = Matrix4x4.TRS(c, Quaternion.Euler(0, Rn() * 360f, 0), Vector3.one * s) });
            }
            foreach (var kv in groups)
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32, name = "Leaves" }; m.CombineMeshes(kv.Value.ToArray(), true, true); m.RecalculateBounds();
                var g = MeshTools.Obj("Leaves", root, m, tints[(int)(((kv.Key % 3) + 3) % 3)], Vector3.zero, Quaternion.identity); g.layer = TreeLayer;
            }
            bark.Build(this, "Trunks", MeshKit.Lit(new Color(0.23f, 0.17f, 0.12f), 0.05f), true, TreeLayer);
        }

        // ───────────────────── 건물 ─────────────────────
        void Buildings()
        {
            var walls = new Dictionary<string, Bins>(); var roofs = new Bins(); var ledge = new Bins(); var units = new Bins(); var rr = new System.Random(3);
            System.Func<string, Bins> W = k => { Bins b; if (!walls.TryGetValue(k, out b)) walls[k] = b = new Bins(); return b; };
            foreach (var bd in R.Buildings)
            {
                var P = bd.P; if (P.Length < 3) continue; float baseH = 1e9f; Vector2 cen = Vector2.zero; foreach (var p in P) { baseH = Mathf.Min(baseH, R.Ground(p)); cen += p; } cen /= P.Length; baseH -= 0.3f; if (bd.Name.StartsWith("#tc_annex")) baseH = R.Ground(GateP + Geo.Right(18f * Mathf.Deg2Rad) * 4.7f + Geo.Fwd(18f * Mathf.Deg2Rad) * 10f) - 0.15f; // 별관 바닥은 출발 장소 쪽 높이
                float h = Mathf.Max(3f, bd.H) + 0.3f; int floors = bd.Floors > 0 ? bd.Floors : Mathf.Max(1, Mathf.RoundToInt(bd.H / 3f));
                if (bd.Style == 99) { if (SpecialBuilding(bd, P, baseH + 0.3f)) continue; }
                if (bd.Style == 98 && ModelLib.Get("city_a").Length > 0) { cityBase[bd.Name.Substring(1)] = baseH + 0.2f; continue; } // 로드뷰를 보고 한 채씩 지은 건물
                int real = bd.Style % 100; bool shop = bd.Style >= 100 && floors > 1;
                string kind = real >= 10 && real < 16 ? "fac_" + RealKinds[real - 10] : bd.Style == 0 ? "apt" : bd.Style == 3 ? (rr.Next(3) == 0 ? "mid" : "brick") : bd.Style == 4 ? "mid" : bd.Style == 1 ? (rr.Next(2) == 0 ? "office" : "mid") : bd.Style == 2 ? "mid" : "office";
                float longest = 0f; for (int i = 0; i < P.Length; i++) longest = Mathf.Max(longest, (P[(i + 1) % P.Length] - P[i]).magnitude);
                for (int i = 0; i < P.Length; i++)
                {
                    Vector2 a = P[i], b = P[(i + 1) % P.Length], e = b - a; float len = e.magnitude; if (len < 0.05f) continue; Vector2 outn = new Vector2(e.y, -e.x) / len; // 반시계 윤곽: 바깥은 오른쪽
                    string k = kind; Rect uv;
                    if (real >= 10 && real < 16)
                    {
                        float us = Mathf.Max(0.25f, Mathf.Round(len / 3.2f) * 0.25f), gh = shop ? Mathf.Min(4.5f, h * 0.4f) : 0f;
                        if (shop) Face(W("fac_shop")[cen], Geo.To3(a, baseH), Geo.To3(b, baseH), Geo.To3(b, baseH + gh), Geo.To3(a, baseH + gh), Geo.To3(outn, 0f), new Rect(0, 0, us, 1f));
                        Face(W(k)[cen], Geo.To3(a, baseH + gh), Geo.To3(b, baseH + gh), Geo.To3(b, baseH + h), Geo.To3(a, baseH + h), Geo.To3(outn, 0f), new Rect(0, 0, us, (shop ? floors - 1 : floors) * 0.5f));
                        Face(roofs[cen], Geo.To3(a, baseH + h), Geo.To3(b, baseH + h), Geo.To3(b - outn * 0.3f, baseH + h + 0.8f), Geo.To3(a - outn * 0.3f, baseH + h + 0.8f), Geo.To3(outn, 0f), UV1);
                        continue;
                    }
                    if (kind == "apt" && len < longest * 0.55f && len < 18f) { k = "aptside"; uv = new Rect(0, 0, 1, floors / 16f); }
                    else if (kind == "apt") uv = new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(len / 12f) * 0.5f), floors / 4f);
                    else uv = new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(len / 6.4f) * 0.5f), floors * 0.5f);
                    Face(W(k)[cen], Geo.To3(a, baseH), Geo.To3(b, baseH), Geo.To3(b, baseH + h), Geo.To3(a, baseH + h), Geo.To3(outn, 0f), uv);
                    { // 입체 디테일: 아파트 긴 면은 층마다 발코니 턱과 세대 사이 벽, 다른 건물은 층 띠
                        Quaternion fq = Quaternion.LookRotation(Geo.To3(outn, 0f)); Vector2 mid = (a + b) * 0.5f, ed = e / len; float fh = h / Mathf.Max(1, floors); var lb = ledge[cen];
                        if (k == "apt" && len > 8f)
                        {
                            for (int f = 1; f < floors; f++) lb.Box(Geo.To3(mid + outn * 0.32f, baseH + f * fh - 0.08f), new Vector3(len - 1.0f, 0.16f, 0.64f), fq);
                            int nu = Mathf.Max(1, Mathf.RoundToInt(len / 6f)); for (int u = 0; u <= nu; u++) { Vector2 c = a + ed * (0.5f + (len - 1f) * u / nu); lb.Box(Geo.To3(c + outn * 0.32f, baseH + fh), new Vector3(0.22f, h - fh, 0.64f), fq); }
                            lb.Box(Geo.To3(mid + outn * 0.18f, baseH + h), new Vector3(len, 1.2f, 0.36f), fq); // 옥상 테두리
                        }
                        else if (k != "apt" && k != "aptside" && floors >= 2 && len > 4f)
                            for (int f = 1; f <= floors; f++) lb.Box(Geo.To3(mid + outn * 0.06f, baseH + f * fh - 0.05f), new Vector3(len + 0.12f, 0.12f, 0.12f), fq);
                    }
                    Face(roofs[cen], Geo.To3(a, baseH + h), Geo.To3(b, baseH + h), Geo.To3(b - outn * 0.3f, baseH + h + 0.8f), Geo.To3(a - outn * 0.3f, baseH + h + 0.8f), Geo.To3(outn, 0f), UV1); // 난간벽
                }
                var poly = new List<Vector2>(P); var tri = Geo.Triangulate(poly); var rm = roofs[cen]; int v0 = rm.V.Count;
                foreach (var p in P) { rm.V.Add(Geo.To3(p, baseH + h + 0.05f)); rm.N.Add(Vector3.up); rm.U.Add(Vector2.zero); }
                for (int i = 0; i + 2 < tri.Count; i += 3)
                {
                    Vector3 x = rm.V[v0 + tri[i]], y = rm.V[v0 + tri[i + 1]], z = rm.V[v0 + tri[i + 2]]; bool up = Vector3.Cross(y - x, z - x).y > 0f;
                    rm.T.Add(v0 + tri[i]); if (up) { rm.T.Add(v0 + tri[i + 2]); rm.T.Add(v0 + tri[i + 1]); } else { rm.T.Add(v0 + tri[i + 1]); rm.T.Add(v0 + tri[i + 2]); }
                }
                if (bd.Style == 0 && longest > 25f && h > 20f) rm.Box(Geo.To3(cen, baseH + h), new Vector3(5f, 3.5f, 5f)); // 옥상 기계실
                if (bd.Style != 0 && floors >= 2) // 옥상: 계단실, 물탱크, 실외기
                {
                    var ub = units[cen]; float area = 0f; for (int i = 0; i < P.Length; i++) area += P[i].x * P[(i + 1) % P.Length].y - P[(i + 1) % P.Length].x * P[i].y; area = Mathf.Abs(area) * 0.5f;
                    System.Func<Vector2> inside = () => { for (int t = 0; t < 12; t++) { Vector2 q = cen + new Vector2((float)rr.NextDouble() - 0.5f, (float)rr.NextDouble() - 0.5f) * Mathf.Sqrt(area) * 0.6f; if (InPoly(P, q)) return q; } return cen; };
                    if (area > 80f) rm.Box(Geo.To3(inside(), baseH + h + 1.4f), new Vector3(3.2f, 2.8f, 3.6f), Quaternion.Euler(0, (float)rr.NextDouble() * 90f, 0));
                    if (area > 120f && rr.Next(2) == 0) { Vector2 q = inside(); Cyl(ub, Geo.To3(q, baseH + h), 1.0f, 2.2f, 10); }
                    int na = Mathf.Clamp((int)(area / 60f), 1, 6); for (int i = 0; i < na; i++) ub.Box(Geo.To3(inside(), baseH + h + 0.45f), new Vector3(0.9f, 0.8f, 0.45f), Quaternion.Euler(0, rr.Next(4) * 90f, 0));
                }
                if (bd.Style == 0 && bd.Name.Length > 0 && bd.Name.Length <= 5 && char.IsDigit(bd.Name[0])) // 아파트 동 번호: 가장 짧은 벽 위쪽
                {
                    int bi = 0; float bl = 1e9f; for (int i = 0; i < P.Length; i++) { float l = (P[(i + 1) % P.Length] - P[i]).magnitude; if (l > 4f && l < bl) { bl = l; bi = i; } }
                    Vector2 a = P[bi], b = P[(bi + 1) % P.Length], e = (b - a).normalized, outn = new Vector2(e.y, -e.x); string no = bd.Name.EndsWith("동") ? bd.Name.Substring(0, bd.Name.Length - 1) : bd.Name;
                    MeshKit.Text(root, no, Geo.To3((a + b) * 0.5f + outn * 0.08f, baseH + h - 4.5f), Quaternion.LookRotation(Geo.To3(-outn, 0f)), 3.2f, new Color(0.24f, 0.36f, 0.50f));
                }
            }
            foreach (var kv in walls) kv.Value.Build(this, "Building", Facade(kv.Key), true);
            CityBuildings();
            roofs.Build(this, "Roof", MeshKit.Lit(new Color(0.55f, 0.56f, 0.56f), 0.1f), true);
            ledge.Build(this, "Ledge", MeshKit.Lit(new Color(0.86f, 0.85f, 0.82f), 0.15f), true);
            units.Build(this, "RoofUnits", MeshKit.Lit(new Color(0.78f, 0.79f, 0.78f), 0.35f), true);
        }

        static bool InPoly(Vector2[] P, Vector2 q)
        {
            bool c = false; for (int i = 0, j = P.Length - 1; i < P.Length; j = i++) if ((P[i].y > q.y) != (P[j].y > q.y) && q.x < (P[j].x - P[i].x) * (q.y - P[i].y) / (P[j].y - P[i].y) + P[i].x) c = !c; return c;
        }
        readonly Dictionary<string, float> cityBase = new Dictionary<string, float>();
        /// <summary>Tools/Models/city.py 가 코스 좌표 그대로 지은 건물들을 각자 바닥 높이에 놓는다.</summary>
        void CityBuildings()
        {
            int n = 0;
            foreach (var p in ModelLib.Get("city_a"))
            {
                float y; if (!cityBase.TryGetValue(p.Name, out y)) continue;
                var go = new GameObject(p.Name); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(0f, y, 0f) + (Vector3)p.M.GetColumn(3); go.transform.localRotation = p.M.rotation; go.transform.localScale = p.M.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = ModelLib.Mat(p.Mat); n++;
                if (n == 1) Debug.Log("ROAD city first " + p.Name + " mesh center " + go.GetComponent<Renderer>().bounds.center);
            }
            Debug.Log("ROAD city parts " + n + " buildings " + cityBase.Count);
        }

        static readonly string[] RealKinds = { "alu", "stone", "glassblue", "white", "plaster", "brick" };

        /// <summary>로드뷰를 보고 Blender 로 따로 만든 건물(시험장 본관 등). 이름 "#모델|정면x|정면y". 지도 윤곽의 긴 방향에 맞춰 늘리고 줄인다.</summary>
        bool SpecialBuilding(RoadCourse.Building bd, Vector2[] P, float baseH)
        {
            var t = bd.Name.Substring(1).Split('|'); if (t.Length < 3) return false; string model = t[0];
            var parts = ModelLib.Get(model); if (parts.Length == 0) return false;
            var inv = System.Globalization.CultureInfo.InvariantCulture; Vector2 face = new Vector2(float.Parse(t[1], inv), float.Parse(t[2], inv)).normalized;
            int li = 0; float best = 0f; for (int i = 0; i < P.Length; i++) { float l = (P[(i + 1) % P.Length] - P[i]).magnitude; if (l > best) { best = l; li = i; } }
            Vector2 u = (P[(li + 1) % P.Length] - P[li]).normalized, v = new Vector2(-u.y, u.x); if (Vector2.Dot(v, face) < 0f) v = -v; // v = 정면
            float u0 = 1e9f, u1 = -1e9f, v0 = 1e9f, v1 = -1e9f; foreach (var p in P) { float a = Vector2.Dot(p, u), b = Vector2.Dot(p, v); u0 = Mathf.Min(u0, a); u1 = Mathf.Max(u1, a); v0 = Mathf.Min(v0, b); v1 = Mathf.Max(v1, b); }
            Vector2 c = u * ((u0 + u1) * 0.5f) + v * ((v0 + v1) * 0.5f);
            var bb = new Bounds(); bool first = true;
            foreach (var p in parts) { var mb = p.Mesh.bounds; for (int k = 0; k < 8; k++) { var q = p.M.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, ((k & 4) >> 1) - 1))); if (first) { bb = new Bounds(q, Vector3.zero); first = false; } else bb.Encapsulate(q); } }
            var rot = Quaternion.LookRotation(Geo.To3(-v, 0f)); // 모델 정면(-Z)이 v 를 본다
            var obj = ModelLib.Place(model, root, Geo.To3(c, baseH), rot);
            var tr = root.Find(model); if (tr != null) { tr.localScale = new Vector3((u1 - u0) / Mathf.Max(1f, bb.size.x), 1f, (v1 - v0) / Mathf.Max(1f, bb.size.z)); }
            Debug.Log("ROAD special " + model + " L " + (u1 - u0).ToString("F1") + " W " + (v1 - v0).ToString("F1") + " model " + bb.size);
            return true;
        }

        // ───────────────────── 경전철 고가, 보행 육교 ─────────────────────
        /// <summary>용인경전철 고가: 흰 원기둥, 상자형 거더, 두 가닥 레일과 가운데 리액션 플레이트, 난간. 전동차가 오간다.</summary>
        void Viaduct()
        {
            var deck = new MeshB(); var pier = new MeshB(); var side = new MeshB(); var rail = new MeshB(); var plate = new MeshB(); var lines = new List<Vector3[]>();
            foreach (var l in R.Viaduct)
            {
                if (l.Length < 2) continue; var top = new float[l.Length];
                for (int i = 0; i < l.Length; i++) { float s = 0f; int n = 0; for (int j = Mathf.Max(0, i - 4); j <= Mathf.Min(l.Length - 1, i + 4); j++) { s += R.Ground(l[j]); n++; } top[i] = s / n + 11f; }
                float acc = 0f; var path = new Vector3[l.Length];
                for (int i = 0; i < l.Length; i++) path[i] = Geo.To3(l[i], top[i]);
                lines.Add(path);
                for (int i = 1; i < l.Length; i++)
                {
                    Vector3 a = path[i - 1], b = path[i]; Beam(deck, a - Vector3.up * 1.8f, b - Vector3.up * 1.8f, 3.2f, 1.6f); Beam(deck, a - Vector3.up * 0.25f, b - Vector3.up * 0.25f, 4.6f, 0.25f);
                    Vector3 s = Vector3.Cross(Vector3.up, b - a).normalized; foreach (float sd in new[] { -2.2f, 2.2f }) { Beam(side, a + s * sd, b + s * sd, 0.18f, 0.9f); Beam(side, a + s * sd * 1.01f + Vector3.up * 1.2f, b + s * sd * 1.01f + Vector3.up * 1.2f, 0.05f, 0.05f); }
                    foreach (float sd in new[] { -0.75f, 0.75f }) Beam(rail, a + s * sd, b + s * sd, 0.08f, 0.16f);
                    Beam(plate, a + Vector3.up * 0.02f, b + Vector3.up * 0.02f, 0.32f, 0.12f);
                    float len = (b - a).magnitude;
                    for (float t = Mathf.Repeat(-acc, 30f); t < len; t += 30f)
                    {
                        Vector2 p = Vector2.Lerp(l[i - 1], l[i], t / len); Vector2 _; if (R.OnPavement(p) && R.EdgeDist(p, out _) > 1.2f) continue; // 차도 한가운데에는 세우지 않는다
                        float g = R.Ground(p), y = Mathf.Lerp(a.y, b.y, t / len) - 1.8f; Cyl(pier, Geo.To3(p, g), 0.9f, y - g - 0.6f, 16); pier.Box(Geo.To3(p, y - 0.7f), new Vector3(3.6f, 0.7f, 1.8f), Quaternion.LookRotation(Vector3.Cross(Vector3.up, s)));
                    }
                    acc += len;
                }
            }
            var con = MeshKit.Lit(new Color(0.82f, 0.82f, 0.80f), 0.1f); Put(deck, "Viaduct", con, true); Put(pier, "ViaductPier", MeshKit.Lit(new Color(0.86f, 0.86f, 0.84f), 0.15f), true); Put(side, "ViaductSide", MeshKit.Lit(new Color(0.76f, 0.77f, 0.76f), 0.1f), true);
            Put(rail, "ViaductRail", MeshKit.Lit(new Color(0.42f, 0.36f, 0.30f), 0.4f), false); Put(plate, "ViaductPlate", MeshKit.Lit(new Color(0.55f, 0.50f, 0.45f), 0.5f), false);
            // 전동차: 한 칸짜리, 흰 차체에 초록 띠. 가장 긴 고가 위를 오간다(끝에서 잠시 서고 돌아간다)
            Vector3[] longest = null; float best = 0f; foreach (var p in lines) { float L = 0f; for (int i = 1; i < p.Length; i++) L += (p[i] - p[i - 1]).magnitude; if (L > best) { best = L; longest = p; } }
            if (longest == null || best < 200f) return;
            var tr = root.gameObject.AddComponent<RoadTrains>(); tr.Path = longest;
            for (int k = 0; k < 2; k++) { var car = TrainCar(); tr.Cars.Add(car); }
        }

        Transform TrainCar()
        {
            var g = new GameObject("Train").transform; g.SetParent(root, false); var body = new MeshB(); var band = new MeshB(); var glass = new MeshB(); var dark = new MeshB();
            body.Box(new Vector3(0, 0.55f, 0), new Vector3(2.6f, 2.9f, 12.4f)); body.Box(new Vector3(0, 0.6f, 6.4f), new Vector3(2.3f, 2.3f, 0.6f)); body.Box(new Vector3(0, 0.6f, -6.4f), new Vector3(2.3f, 2.3f, 0.6f));
            foreach (float sx in new[] { -1.31f, 1.31f }) { band.Box(new Vector3(sx, 1.15f, 0), new Vector3(0.04f, 0.18f, 12.2f)); glass.Box(new Vector3(sx, 1.9f, 0), new Vector3(0.04f, 0.95f, 10.6f)); }
            foreach (float sz in new[] { -6.72f, 6.72f }) glass.Box(new Vector3(0, 1.75f, sz), new Vector3(1.9f, 0.95f, 0.04f));
            dark.Box(new Vector3(0, 0f, 0), new Vector3(2.0f, 0.55f, 11f));
            MeshTools.Obj("Body", g, body.ToMesh("TrainBody"), MeshKit.Lit(new Color(0.93f, 0.93f, 0.92f), 0.6f), Vector3.zero, Quaternion.identity);
            MeshTools.Obj("Band", g, band.ToMesh("TrainBand"), MeshKit.Lit(new Color(0.10f, 0.55f, 0.30f), 0.5f), Vector3.zero, Quaternion.identity);
            MeshTools.Obj("Glass", g, glass.ToMesh("TrainGlass"), MeshKit.Lit(new Color(0.05f, 0.08f, 0.10f), 0.95f), Vector3.zero, Quaternion.identity);
            MeshTools.Obj("Bogie", g, dark.ToMesh("TrainBogie"), MeshKit.Lit(new Color(0.10f, 0.10f, 0.11f), 0.2f), Vector3.zero, Quaternion.identity);
            return g;
        }

        static Material tileMat;
        /// <summary>지하차도 벽 타일(로드뷰: 위는 크림색 벽돌 모양 60×30 cm, 아래 1.1 m 는 짙은 회색).</summary>
        static Material Tile(bool dark)
        {
            if (dark ? tileDark != null : tileMat != null) return dark ? tileDark : tileMat; MeshTools.Globals();
            Color baseC = dark ? new Color(0.36f, 0.37f, 0.38f) : new Color(0.95f, 0.94f, 0.90f), joint = dark ? new Color(0.24f, 0.24f, 0.25f) : new Color(0.74f, 0.73f, 0.70f);
            var m = new Material(Resources.Load<Shader>("BusGround")) { mainTexture = MeshTools.MakeTex(512, 512, (u, v) =>
            {
                int row = (int)(v * (dark ? 10f : 5f)), st = dark ? row % 2 : 0; float x = Mathf.Repeat(u * 5f + st * 0.5f, 1f), y = Mathf.Repeat(v * (dark ? 10f : 5f), 1f); if (x < 0.015f || y < (dark ? 0.04f : 0.015f)) return joint;
                float g = 1f + (MeshTools.Hash((int)(u * 5f + st * 0.5f), row, 61) - 0.5f) * 0.05f; return baseC * g;
            }, true) };
            m.SetFloat("_Size", 3f); m.SetFloat("_Mix", 0f); m.SetFloat("_Macro", 0.2f); m.SetFloat("_Smooth", 0.35f);
            if (dark) tileDark = m; else tileMat = m; return m;
        }
        static Material tileDark;

        // ───────────────────── 생울타리, 전봇대 ─────────────────────
        /// <summary>가로수 사이를 잇는 낮게 다듬은 생울타리(길가 쪽).</summary>
        void Hedges()
        {
            var hedge = MeshTools.LeafCloud(new[] { new Vector4(-2.5f, 0.45f, 0, 0.7f), new Vector4(-0.8f, 0.45f, 0, 0.7f), new Vector4(0.8f, 0.45f, 0, 0.7f), new Vector4(2.5f, 0.45f, 0, 0.7f) }, 150, 0.30f, 0.65f, 71);
            var groups = new Dictionary<long, List<CombineInstance>>(); Vector4 prev = Vector4.zero; var rr = new System.Random(9);
            foreach (var t in R.Trees)
            {
                if (t.w > 0.5f) { prev = Vector4.zero; continue; }
                Vector2 a = new Vector2(prev.x, prev.y), b = new Vector2(t.x, t.y); prev = t; float d = (b - a).magnitude; if (d < 5f || d > 10f || rr.Next(4) == 0) continue;
                Vector2 m = (a + b) * 0.5f, dir = (b - a) / d; Vector2 _; float ed = R.EdgeDist(m, out _); if (ed > 4f) continue;
                long key = ((long)Mathf.FloorToInt(m.x / 160f) << 32) ^ (uint)Mathf.FloorToInt(m.y / 160f); List<CombineInstance> l; if (!groups.TryGetValue(key, out l)) groups[key] = l = new List<CombineInstance>();
                l.Add(new CombineInstance { mesh = hedge, transform = Matrix4x4.TRS(Geo.To3(m, R.Ground(m) + 0.12f), Quaternion.LookRotation(Geo.To3(dir, 0f)) * Quaternion.Euler(0, 90, 0), new Vector3(d / 6.5f, 1f, 1f)) });
            }
            var mat = MeshTools.Leaves(new Color(0.17f, 0.30f, 0.10f));
            foreach (var l in groups.Values) { var m = new Mesh { indexFormat = IndexFormat.UInt32, name = "Hedge" }; m.CombineMeshes(l.ToArray(), true, true); m.RecalculateBounds(); MeshTools.Obj("Hedge", root, m, mat, Vector3.zero, Quaternion.identity).layer = SmallLayer; }
        }

        /// <summary>중부대로 바깥 길가의 콘크리트 전봇대와 처진 전선.</summary>
        void PowerLines()
        {
            var pole = new Bins(); var wire = new Bins(); var arms = new Bins();
            foreach (var l in R.Lanes)
            {
                if (l.Junction || l.Right >= 0 || l.Road != "중부대로" || l.Length < 60f) continue;
                Vector3 last = Vector3.zero; bool have = false;
                for (float u = 10f; u < l.Length - 5f; u += 38f)
                {
                    Vector2 d; float dz; Vector2 c = l.At(u, out d, out dz); if (dz < -0.5f) { have = false; continue; }
                    Vector2 p = c + new Vector2(d.y, -d.x) * 4.2f, _; if (R.OnPavement(p) || R.EdgeDist(p, out _) < 0.8f) { have = false; continue; }
                    float g = R.Ground(p); Cyl(pole[p], Geo.To3(p, g), 0.17f, 12.5f, 8); Vector3 top = Geo.To3(p, g + 11.8f); Vector3 ac = top - Geo.To3(new Vector2(d.y, -d.x), 0f) * 0.6f;
                    arms[p].Box(ac, new Vector3(2.2f, 0.12f, 0.12f), Quaternion.LookRotation(Geo.To3(d, 0f)));
                    if (have) foreach (float o in new[] { -0.9f, 0f, 0.9f }) for (int k = 0; k < 6; k++)
                    {
                        Vector3 sideA = Vector3.Cross(Vector3.up, top - last).normalized * o; float t0 = k / 6f, t1 = (k + 1) / 6f;
                        Vector3 w0 = Vector3.Lerp(last, top, t0) + sideA + Vector3.up * (0.1f - Mathf.Sin(t0 * Mathf.PI) * 0.9f), w1 = Vector3.Lerp(last, top, t1) + sideA + Vector3.up * (0.1f - Mathf.Sin(t1 * Mathf.PI) * 0.9f);
                        Beam(wire[p], w0, w1, 0.025f, 0.025f);
                    }
                    last = top; have = true;
                }
            }
            pole.Build(this, "PowerPole", MeshKit.Lit(new Color(0.66f, 0.66f, 0.64f), 0.1f), true, SmallLayer); arms.Build(this, "PoleArm", MeshKit.Lit(new Color(0.35f, 0.36f, 0.37f), 0.3f), false, SmallLayer);
            wire.Build(this, "Wires", MeshKit.Lit(new Color(0.08f, 0.08f, 0.08f), 0.2f), false, SmallLayer);
        }

        /// <summary>경로에서 가장 가까운 점까지의 거리와 그 점, 진행 방향.</summary>
        float NearRoute(Vector2 p, out Vector2 at, out Vector2 dir)
        {
            float best = 1e9f; at = p; dir = Vector2.up; var r = R.Route;
            for (int i = 1; i < r.Length; i++) { Vector2 q; float d = Geo.DistToSegment(p, r[i - 1], r[i], out q); if (d < best) { best = d; at = q; dir = (r[i] - r[i - 1]).normalized; } }
            return best;
        }


        void Overpass()
        {
            var o = R.Overpass; if (o == null || o.Length < 2) return; var m = new MeshB(); var rail = new MeshB();
            float y = Mathf.Max(R.Ground(o[0]), R.Ground(o[1])) + 6.2f; Vector3 a = Geo.To3(o[0], y), b = Geo.To3(o[1], y), s = Vector3.Cross(Vector3.up, b - a).normalized;
            Beam(m, a, b, 3.4f, 0.9f); foreach (float sd in new[] { -1.65f, 1.65f }) { Beam(rail, a + s * sd + Vector3.up * 0.9f, b + s * sd + Vector3.up * 0.9f, 0.08f, 1.2f); }
            foreach (var p in o) { float g = R.Ground(p); m.Box(Geo.To3(p, g), new Vector3(4.5f, y - g + 0.9f, 4.5f), Quaternion.LookRotation(b - a)); }
            Put(m, "Overpass", MeshKit.Lit(new Color(0.72f, 0.73f, 0.72f), 0.15f), true); Put(rail, "OverpassRail", MeshKit.Lit(new Color(0.30f, 0.50f, 0.62f), 0.4f), true);
        }

        /// <summary>코스 위를 지나는 다리: 아래 도로에서 정한 높이에 상판·난간을 놓고, 포장 밖에만 교각을 세운다.</summary>
        void Bridges()
        {
            var deck = new MeshB(); var side = new MeshB(); var pier = new MeshB(); var fDeck = new MeshB(); var fRail = new MeshB(); var glass = new MeshB();
            foreach (var br in R.Bridges)
            {
                var P = br.P; if (P.Length < 2) continue; float top = BridgeTop(br), th = br.W < 5f ? 0.9f : 1.7f, hw = br.W * 0.5f;
                if (br.W < 5f) { FootBridge(P, top, br.W, fDeck, fRail, glass); continue; }
                for (int i = 1; i < P.Length; i++)
                {
                    Vector3 a = Geo.To3(P[i - 1], top - th * 0.5f), b = Geo.To3(P[i], top - th * 0.5f); if ((b - a).sqrMagnitude < 0.01f) continue;
                    Vector3 s = Vector3.Cross(Vector3.up, b - a).normalized; Beam(deck, a, b, br.W, th);
                    foreach (float sd in new[] { -1f, 1f }) Beam(side, a + s * sd * (hw - 0.2f) + Vector3.up * (th * 0.5f + 0.5f), b + s * sd * (hw - 0.2f) + Vector3.up * (th * 0.5f + 0.5f), 0.35f, 1.0f);
                }
                float L = 0f; for (int i = 1; i < P.Length; i++) L += (P[i] - P[i - 1]).magnitude;
                for (float q = 6f; q < L - 3f; q += 24f)
                {
                    Vector2 p = P[0], d = Vector2.right; float acc = 0f;
                    for (int i = 1; i < P.Length; i++) { float l = (P[i] - P[i - 1]).magnitude; if (acc + l >= q) { d = (P[i] - P[i - 1]) / l; p = P[i - 1] + d * (q - acc); break; } acc += l; }
                    if (R.OnPavement(p) || R.Find(p, d, 3f, false, out float u, out float o, true) != null) continue; // 도로 위에는 세우지 않는다
                    float g = R.Ground(p); if (top - th - g < 1f) continue;
                    pier.Box(Geo.To3(p, g - 0.3f), new Vector3(Mathf.Min(br.W * 0.55f, 9f), top - th - g + 0.3f, 1.6f), Quaternion.LookRotation(Geo.To3(new Vector2(d.y, -d.x), 0f)));
                }
            }
            Put(fDeck, "FootBridge", MeshKit.Lit(new Color(0.25f, 0.62f, 0.58f), 0.3f), true); Put(fRail, "FootBridgeRail", MeshKit.Lit(new Color(0.93f, 0.93f, 0.91f), 0.3f), true);
            Put(glass, "FootBridgeGlass", MeshKit.Lit(new Color(0.42f, 0.58f, 0.62f), 0.85f), true);
            Put(deck, "BridgeDeck", MeshKit.Lit(new Color(0.66f, 0.66f, 0.64f), 0.12f), true); Put(side, "BridgeParapet", MeshKit.Lit(new Color(0.78f, 0.78f, 0.76f), 0.12f), true); Put(pier, "BridgePier", MeshKit.Lit(new Color(0.70f, 0.70f, 0.68f), 0.1f), true);
        }

        /// <summary>코스 밖 고속도로·연결로: 땅을 따라 깐 아스팔트, 가장자리 흰 실선, 차로 점선, 고속도로는 왼쪽 가장자리에 콘크리트 방호벽.</summary>
        float BridgeTop(RoadCourse.Bridge br)
        {
            float top = -1e9f; foreach (var p in br.P) if (R.OnPavement(p)) top = Mathf.Max(top, R.Ground(p)); // 아래로 지나가는 우리 도로 높이
            if (top < -1e8f) { float lo = 1e9f; foreach (var p in br.P) lo = Mathf.Min(lo, R.Ground(p)); top = lo; }
            return top + br.H;
        }

        /// <summary>코스 밖 도로의 높이: 땅 위 0.3 m. 다리(육교 말고) 끝에서 150 m 안쪽은 다리 상판 높이로 비탈져 올라간다.</summary>
        float SceneH(Vector2 p, List<Vector3> ends)
        {
            float g = R.Ground(p), h = g + 0.3f;
            foreach (var e in ends) { float d = (new Vector2(e.x, e.y) - p).magnitude; if (d < 150f) h = Mathf.Max(h, Mathf.Lerp(e.z, g + 0.3f, Mathf.SmoothStep(0f, 1f, d / 150f))); }
            return h;
        }

        void SceneRoads()
        {
            var top = new MeshB(); var paint = new MeshB(); var wall = new MeshB(); var bank = new MeshB();
            var ends = new List<Vector3>(); foreach (var br in R.Bridges) if (br.W >= 5f && br.P.Length > 1) { float t = BridgeTop(br) - 0.02f; ends.Add(new Vector3(br.P[0].x, br.P[0].y, t)); ends.Add(new Vector3(br.P[br.P.Length - 1].x, br.P[br.P.Length - 1].y, t)); }
            foreach (var sr in R.Scenery)
            {
                var P = sr.P; float hw = sr.W * 0.5f, u = 0f;
                for (int i = 1; i < P.Length; i++)
                {
                    Vector2 a = P[i - 1], b = P[i]; float L = (b - a).magnitude; if (L < 0.05f) continue; Vector2 d = (b - a) / L, n = new Vector2(d.y, -d.x);
                    float ga = SceneH(a, ends), gb = SceneH(b, ends);
                    if (ga - R.Ground(a) > 0.8f || gb - R.Ground(b) > 0.8f) // 다리로 올라가는 성토: 양옆 돌 옹벽
                        foreach (float sd in new[] { 1f, -1f }) { Vector2 o = n * (sd * (hw + 0.15f)); Face(bank, Geo.To3(a + o, R.Ground(a) - 0.5f), Geo.To3(b + o, R.Ground(b) - 0.5f), Geo.To3(b + o, gb + 0.9f), Geo.To3(a + o, ga + 0.9f), Geo.To3(n * sd, 0f), new Rect(u * 0.25f, 0f, L * 0.25f, 2f)); }
                    Face(top, Geo.To3(a + n * hw, ga), Geo.To3(b + n * hw, gb), Geo.To3(b - n * hw, gb), Geo.To3(a - n * hw, ga), Vector3.up, new Rect(u, 0f, L, sr.W));
                    foreach (float o in new[] { hw - 0.5f, -(hw - 0.5f) }) Beam(paint, Geo.To3(a + n * o, ga + 0.02f), Geo.To3(b + n * o, gb + 0.02f), 0.15f, 0.01f);
                    for (int k = 1; k < sr.Lanes; k++)
                    {
                        float o = -hw + 0.5f + (sr.W - 1f - (sr.Barrier ? 2f : 0.6f)) * k / sr.Lanes + (sr.Barrier ? 1.0f : 0f);
                        float m0 = Mathf.Repeat(u, 18f); for (float q = -m0; q < L; q += 18f) { float q0 = Mathf.Max(0f, q), q1 = Mathf.Min(L, q + 8f); if (q1 > q0) Beam(paint, Geo.To3(a + d * q0 + n * o, Mathf.Lerp(ga, gb, q0 / L) + 0.02f), Geo.To3(a + d * q1 + n * o, Mathf.Lerp(ga, gb, q1 / L) + 0.02f), 0.15f, 0.01f); }
                    }
                    if (sr.Barrier) Beam(wall, Geo.To3(a - n * (hw + 0.2f), ga - 0.1f), Geo.To3(b - n * (hw + 0.2f), gb - 0.1f), 0.5f, 1.0f); // 중앙 방호벽
                    u += L;
                }
            }
            Put(top, "SceneRoad", MeshTools.Surface("asphalt"), false); Put(paint, "SceneRoadPaint", MeshKit.Lit(new Color(0.92f, 0.92f, 0.9f), 0.2f), false); Put(bank, "SceneRoadBank", ModelLib.CityWall("stone", "a3a19b"), true); Put(wall, "SceneRoadBarrier", MeshKit.Lit(new Color(0.74f, 0.74f, 0.72f), 0.12f), true);
        }

        /// <summary>신갈제1고가도로처럼 우리 길 가운데 솟은 고가차도: 돌무늬 옹벽 위 2차로, 난간과 철망, 교차로는 교각 다리로 넘는다.</summary>
        void Flyovers()
        {
            var wall = new MeshB(); var deck = new MeshB(); var top = new MeshB(); var para = new MeshB(); var fence = new MeshB(); var paint = new MeshB(); var yel = new MeshB(); var pier = new MeshB();
            foreach (var fo in R.Flyovers)
            {
                float hw = fo.W * 0.5f, u = 0f;
                for (int i = 1; i < fo.P.Length; i++)
                {
                    Vector2 a = fo.P[i - 1], b = fo.P[i], d = (b - a).normalized, n = new Vector2(d.y, -d.x); float L = (b - a).magnitude;
                    float ga = R.Ground(a), gb = R.Ground(b), ta = ga + fo.H[i - 1], tb = gb + fo.H[i]; bool emb = fo.Wall[i] == 1 && fo.Wall[i - 1] == 1;
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        Vector2 ea = a + n * hw * sd, eb = b + n * hw * sd; Vector3 o = Geo.To3(n * sd, 0f);
                        if (emb) Face(wall, Geo.To3(ea, ga - 0.5f), Geo.To3(eb, gb - 0.5f), Geo.To3(eb, tb + 1.0f), Geo.To3(ea, ta + 1.0f), o, new Rect(u, 0f, L, tb - gb + 1.5f)); // 돌무늬 옹벽(난간까지 한 벽)
                        else { Face(deck, Geo.To3(ea, ta - 1.5f), Geo.To3(eb, tb - 1.5f), Geo.To3(eb, tb + 1.0f), Geo.To3(ea, ta + 1.0f), o, new Rect(u, 0f, L, 2.5f)); }
                        Beam(para, Geo.To3(ea - n * sd * 0.2f, ta), Geo.To3(eb - n * sd * 0.2f, tb), 0.4f, 1.0f); // 난간 윗면
                        Beam(fence, Geo.To3(ea - n * sd * 0.15f, ta + 2.4f), Geo.To3(eb - n * sd * 0.15f, tb + 2.4f), 0.06f, 0.08f);
                        Beam(fence, Geo.To3(ea - n * sd * 0.15f, ta + 1.7f), Geo.To3(eb - n * sd * 0.15f, tb + 1.7f), 0.04f, 0.05f);
                        Beam(fence, Geo.To3(ea - n * sd * 0.15f, ta + 1.0f), Geo.To3(ea - n * sd * 0.15f + d * 0.06f, ta + 1.0f), 0.06f, 1.45f); // 철망 기둥(3 m 간격)
                        Beam(yel, Geo.To3(ea - n * sd * 0.55f, ta + 0.02f), Geo.To3(eb - n * sd * 0.55f, tb + 0.02f), 0.15f, 0.01f); // 가장자리 황색선
                    }
                    if (!emb) Beam(deck, Geo.To3(a, ta - 1.5f), Geo.To3(b, tb - 1.5f), fo.W, 0.02f); // 다리 밑면
                    Face(top, Geo.To3(a + n * hw, ta), Geo.To3(b + n * hw, tb), Geo.To3(b - n * hw, tb), Geo.To3(a - n * hw, ta), Vector3.up, new Rect(u, 0f, L, fo.W)); // 포장
                    float m0 = Mathf.Repeat(u, 9f), m1 = m0 + L; // 가운데 흰 점선(3 m 칠, 6 m 빈칸)
                    for (float q = -m0; q < L; q += 9f) { float q0 = Mathf.Max(0f, q), q1 = Mathf.Min(L, q + 3f); if (q1 > q0) Beam(paint, Geo.To3(a + d * q0, Mathf.Lerp(ta, tb, q0 / L) + 0.02f), Geo.To3(a + d * q1, Mathf.Lerp(ta, tb, q1 / L) + 0.02f), 0.15f, 0.01f); }
                    u += L;
                }
                for (int i = 0; i < fo.P.Length; i++) if (fo.Wall[i] == 1 && (i == 0 || fo.Wall[i - 1] == 0)) // 옹벽이 시작되는 앞면
                {
                    Vector2 p = fo.P[i], d = (fo.P[Mathf.Min(i + 1, fo.P.Length - 1)] - p).normalized, n = new Vector2(d.y, -d.x); float g = R.Ground(p), t = g + fo.H[i];
                    Face(wall, Geo.To3(p + n * hw, g - 0.5f), Geo.To3(p - n * hw, g - 0.5f), Geo.To3(p - n * hw, t - 1.5f), Geo.To3(p + n * hw, t - 1.5f), Geo.To3(-d, 0f), new Rect(0f, 0f, fo.W, t - g));
                }
                foreach (var p in fo.Piers)
                {
                    int k = 0; float best = 1e9f; for (int i = 0; i < fo.P.Length; i++) { float e = (fo.P[i] - p).sqrMagnitude; if (e < best) { best = e; k = i; } }
                    Vector2 d = (fo.P[Mathf.Min(k + 1, fo.P.Length - 1)] - fo.P[Mathf.Max(k - 1, 0)]).normalized; float g = R.Ground(p), t = g + fo.H[k];
                    pier.Box(Geo.To3(p, g - 0.3f), new Vector3(fo.W * 0.6f, t - 1.5f - g + 0.3f, 1.6f), Quaternion.LookRotation(Geo.To3(d, 0f))); // 기둥
                    pier.Box(Geo.To3(p, t - 2.4f), new Vector3(fo.W * 0.8f, 0.9f, 1.9f), Quaternion.LookRotation(Geo.To3(d, 0f))); // 머리
                }
            }
            Put(wall, "FlyoverWall", ModelLib.CityWall("stone", "a3a19b"), true); Put(deck, "FlyoverDeck", MeshKit.Lit(new Color(0.68f, 0.68f, 0.66f), 0.12f), true);
            Put(top, "FlyoverTop", MeshTools.Surface("asphalt"), true); Put(para, "FlyoverParapet", MeshKit.Lit(new Color(0.74f, 0.74f, 0.72f), 0.12f), true);
            Put(fence, "FlyoverFence", MeshKit.Lit(new Color(0.55f, 0.58f, 0.58f), 0.4f), true); Put(paint, "FlyoverPaint", MeshKit.Lit(new Color(0.92f, 0.92f, 0.9f), 0.2f), false);
            Put(yel, "FlyoverYellow", MeshKit.Lit(new Color(0.95f, 0.72f, 0.12f), 0.2f), false); Put(pier, "FlyoverPier", MeshKit.Lit(new Color(0.70f, 0.70f, 0.68f), 0.1f), true);
        }

        /// <summary>보도육교(로드뷰: 신갈동 용구대로): 청록 철골 상판, 흰 장식 난간, 양 끝에 유리 승강기 탑과 길 따라 내려가는 계단.</summary>
        void FootBridge(Vector2[] P, float top, float w, MeshB deck, MeshB rail, MeshB glass)
        {
            float hw = w * 0.5f;
            for (int i = 1; i < P.Length; i++)
            {
                Vector3 a = Geo.To3(P[i - 1], top - 0.9f), b = Geo.To3(P[i], top - 0.9f); if ((b - a).sqrMagnitude < 0.01f) continue;
                Vector3 s = Vector3.Cross(Vector3.up, b - a).normalized; Beam(deck, a, b, w, 0.9f);
                foreach (float sd in new[] { -1f, 1f })
                {
                    Vector3 o = s * sd * (hw - 0.05f); Beam(rail, a + o + Vector3.up * 1.95f, b + o + Vector3.up * 1.95f, 0.08f, 0.08f); Beam(rail, a + o + Vector3.up * 1.05f, b + o + Vector3.up * 1.05f, 0.06f, 0.06f);
                    float L = (b - a).magnitude; Vector3 f = (b - a) / L; for (float q = 0f; q < L; q += 0.35f) Beam(rail, a + o + f * q + Vector3.up * 0.9f, a + o + f * (q + 0.04f) + Vector3.up * 0.9f, 0.04f, 1.1f); // 난간 살
                }
            }
            for (int e = 0; e < 2; e++)
            {
                Vector2 p = e == 0 ? P[0] : P[P.Length - 1], d = (e == 0 ? P[0] - P[1] : P[P.Length - 1] - P[P.Length - 2]).normalized, r = new Vector2(d.y, -d.x); // d: 바깥쪽, r: 길 방향
                float g = R.Ground(p); Vector2 tw = p + d * 1.8f;
                deck.Box(Geo.To3(tw, g), new Vector3(3.0f, 0.3f, 3.0f), Quaternion.LookRotation(Geo.To3(d, 0f))); // 승강기 탑 바닥
                for (int c = 0; c < 4; c++) { Vector2 cc = tw + (c % 2 == 0 ? 1f : -1f) * r * 1.45f + (c < 2 ? 1f : -1f) * d * 1.45f; deck.Box(Geo.To3(cc, g), new Vector3(0.22f, top - g + 2.6f, 0.22f), Quaternion.LookRotation(Geo.To3(d, 0f))); }
                glass.Box(Geo.To3(tw, g + 0.3f), new Vector3(2.8f, top - g + 2.0f, 2.8f), Quaternion.LookRotation(Geo.To3(d, 0f)));
                deck.Box(Geo.To3(tw, top + 2.2f), new Vector3(3.3f, 0.35f, 3.3f), Quaternion.LookRotation(Geo.To3(d, 0f))); // 탑 지붕
                Vector3 s0 = Geo.To3(p + d * 0.2f + r * 1.6f, top - 0.9f), s1 = Geo.To3(p + d * 0.2f + r * (1.6f + (top - g) * 1.7f), g); // 계단: 길 따라 내려간다
                Beam(deck, s0, s1, 1.8f, 0.45f); Beam(rail, s0 + Geo.To3(Vector2.zero, 0.9f) + Geo.To3(d * 0.85f, 0f), s1 + Geo.To3(d * 0.85f, 0.9f), 0.06f, 0.06f); Beam(rail, s0 + Geo.To3(-d * 0.85f, 0.9f), s1 + Geo.To3(-d * 0.85f, 0.9f), 0.06f, 0.06f);
                R.PutPole(tw, 1.6f, "육교 승강기");
            }
        }

        // ───────────────────── 신호등 ─────────────────────
        /// <summary>접근로마다 교차로 건너편 오른쪽 모서리에 기둥을 세우고, 차로 위로 뻗은 팔에 4색등을 단다.</summary>
        void Signals()
        {
            SignalMeshes(); var heads = new Renderer[R.App.Length][]; var pole = new MeshB(); var blk = new MeshB();
            for (int ai = 0; ai < R.App.Length; ai++)
            {
                int ji = R.AppJ[ai]; if (ji < 0) continue; var ap = R.App[ai]; var J = R.Junctions[ji];
                Vector2 mid = ap.Mid, e = ap.B - ap.A, f = new Vector2(-e.y, e.x).normalized; if (Vector2.Dot(J.C - mid, f) < 0f) f = -f; Vector2 rt = new Vector2(f.y, -f.x);
                // 실제처럼: 교차로 건너편 오른쪽 모퉁이에 기둥을 세우고, 긴 팔을 내 차로 위로 뻗어 등을 단다(등은 차로 한가운데쯤, 높이 5.2 m)
                Vector2 rightEnd = Vector2.Dot(ap.A - mid, rt) > 0f ? ap.A : ap.B, leftEnd = rightEnd == ap.A ? ap.B : ap.A; float width = e.magnitude;
                float across = Mathf.Clamp(Vector2.Dot(J.C - mid, f) * 2f + 2f, 14f, 60f);
                Vector2 target = Vector2.Lerp(leftEnd, rightEnd, 0.45f) + f * across; // 등이 올 자리
                Vector2 p = rightEnd + f * across; float lu, lo; int k = 0;
                for (; k < 50 && (R.OnPavement(p) || R.Find(p, f, 2.2f, false, out lu, out lo, true) != null); k++) p += rt * 0.5f; // 오른쪽 길가(포장 밖)까지
                if (k >= 50) { p = rightEnd + f * Mathf.Max(6f, across * 0.5f); for (k = 0; k < 40 && R.OnPavement(p); k++) p += rt * 0.5f; } // 못 찾으면 가까운 쪽 모퉁이
                float g = R.Ground(p); Quaternion face = Quaternion.LookRotation(Geo.To3(-f, 0f)); // 등은 다가오는 차를 본다
                float arm = Mathf.Clamp(Vector2.Dot(p - target, rt), 2.5f, 17f);
                Cyl(pole, Geo.To3(p, g), 0.16f, 1.3f, 12); Cyl(pole, Geo.To3(p, g + 1.3f), 0.13f, 5.4f, 12);
                Vector3 a0 = Geo.To3(p, g + 6.2f), a1 = Geo.To3(p - rt * arm, g + 6.0f); Beam(pole, a0, a1, 0.18f, 0.2f); Beam(pole, Geo.To3(p, g + 4.6f), Vector3.Lerp(a0, a1, 0.35f), 0.08f, 0.08f); // 팔과 버팀대
                R.PutPole(p, 0.16f, "신호등 지주");
                NamePlate(J.Name, Vector3.Lerp(a0, a1, 0.22f) + Vector3.up * 0.75f, -f); // 실제처럼 신호등 팔 위에 교차로 이름판
                foreach (var ut in uturns) if ((ut.P - mid).magnitude < 45f && Vector2.Dot(ut.F, f) > 0.8f) { NamePlate("r_@uturn", Vector3.Lerp(a0, a1, 0.62f) + Vector3.up * 0.75f, -f, 0.9f, 0.9f); break; } // 유턴할 수 있는 곳
                // 보행자 신호등은 기둥 아래쪽에
                var lamps = new Renderer[4]; Vector3 hc = Geo.To3(p - rt * arm, g + 5.6f);
                if (ModelLib.Get("signal_head").Length > 0)
                {
                    // Blender 로 만든 4색 신호등(차양·렌즈 테 포함). 렌즈는 왼쪽부터 적·황·좌회전·녹 순서가 되게 화면 위치로 정렬한다
                    var parts = ModelLib.Place("signal_head", root, Geo.To3(p - rt * arm, g + 6.0f), Quaternion.LookRotation(Geo.To3(f, 0f)) * Quaternion.Euler(0, 0, 0));
                    var ls = new List<Renderer>(); foreach (var kv in parts) if (kv.Key.StartsWith("Lens")) { kv.Value.shadowCastingMode = ShadowCastingMode.Off; ls.Add(kv.Value); }
                    Vector3 r3 = Geo.To3(rt, 0f); ls.Sort((x, y) => Vector3.Dot(x.bounds.center, r3).CompareTo(Vector3.Dot(y.bounds.center, r3)));
                    if (ls.Count == 4) { for (int i = 0; i < 4; i++) lamps[i] = ls[i]; heads[ai] = lamps; continue; }
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 c = hc + Geo.To3(rt * ((i - 1.5f) * 0.365f), 0f); blk.Box(c - Vector3.up * 0.19f, new Vector3(0.36f, 0.38f, 0.17f), face);
                    var go = MeshTools.Obj(i == 2 ? "ArrowLamp" : "Lamp", root, lensMesh, Lamp(i, false), c - Geo.To3(f, 0f) * 0.088f, face); lamps[i] = go.GetComponent<Renderer>(); lamps[i].shadowCastingMode = ShadowCastingMode.Off;
                    MeshTools.Obj("Visor", root, visorMesh, MeshKit.Lit(new Color(0.03f, 0.031f, 0.034f), 0.35f), c - Geo.To3(f, 0f) * 0.082f, face);
                }
                blk.Box(hc + Vector3.up * 0.19f - Vector3.up * 0.05f, new Vector3(0.06f, 0.25f, 0.06f), face);
                heads[ai] = lamps;
            }
            Put(pole, "SignalPoles", MeshKit.Lit(new Color(0.56f, 0.58f, 0.59f), 0.4f), true); Put(blk, "SignalHeads", MeshKit.Lit(new Color(0.03f, 0.031f, 0.034f), 0.35f), true);
            var rs = root.gameObject.AddComponent<RoadSignals>(); rs.R = R; rs.Heads = heads;
        }

        // ───────────────────── 거리 시설물(Blender 모델) ─────────────────────
        bool Sidewalk(Vector2 p) { Vector2 _; return !R.OnPavement(p) && TDepth(p) < 0.3f && R.EdgeDist(p, out _) > 0.35f; }
        /// <summary>교차로 이름판(1.8 × 0.45 m, Tools/RoadCourse/signs.py 가 그린 파란 판)을 다가오는 차 쪽으로 단다.</summary>
        void NamePlate(string name, Vector3 c, Vector2 face, float w = 1.8f, float h = 0.45f)
        {
            var tex = Resources.Load<Texture2D>("Tex/signs/" + name); if (tex == null) return; bool cut = name.Contains("@"); // @ = 둥글거나 세모난 판(그림의 투명한 곳을 도려낸다)
            Material m; if (!plateMats.TryGetValue(name, out m) && name.StartsWith("r_")) { m = new Material(Resources.Load<Shader>("BusLeaves")) { mainTexture = tex }; m.SetFloat("_Cutoff", 0.5f); m.SetFloat("_Glow", 0.3f); plateMats[name] = m; }
            if (m == null) { m = new Material(MeshKit.Lit(Color.white, 0.3f)); m.mainTexture = tex; m.SetColor("_EmissionColor", new Color(0.08f, 0.08f, 0.08f)); plateMats[name] = m; }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(go.GetComponent<Collider>()); go.name = "NamePlate"; go.transform.SetParent(root, false);
            go.transform.position = c; go.transform.rotation = Quaternion.LookRotation(Geo.To3(-face, 0f)); go.transform.localScale = new Vector3(w, h, 1f); go.GetComponent<Renderer>().sharedMaterial = m; if (cut) return;
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(back.GetComponent<Collider>()); back.name = "NamePlateBack"; back.transform.SetParent(go.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.03f); back.transform.localScale = new Vector3(1f, 1f, 0.05f); back.GetComponent<Renderer>().sharedMaterial = MeshKit.Lit(new Color(0.55f, 0.57f, 0.58f), 0.3f);
        }
        readonly Dictionary<string, Material> plateMats = new Dictionary<string, Material>();

        float JunctionDist(Vector2 p) { float d = 1e9f; foreach (var j in R.Junctions) d = Mathf.Min(d, (j.C - p).magnitude); return d; }
        bool NearCrossing(Vector2 p, float m)
        {
            foreach (var w in R.Walks) { Vector2 c = (w[0] + w[1] + w[2] + w[3]) * 0.25f; float rad = Mathf.Max((w[0] - w[2]).magnitude, (w[1] - w[3]).magnitude) * 0.5f + m; if ((c - p).sqrMagnitude < rad * rad) return true; }
            return false;
        }

        // ───────────────────── 도로 표지판 ─────────────────────
        struct SignRow { public char Kind; public Vector2 P, F; public string[] Img; public Vector2[] Size; }
        readonly List<SignRow> signRows = new List<SignRow>(), uturns = new List<SignRow>();
        /// <summary>배치표(Tools/RoadCourse/roadsigns.py 가 공단 영상에서 읽은 자리로 만든 것)를 읽는다.</summary>
        void ReadSigns()
        {
            var txt = Resources.Load<TextAsset>("Road/signs_a"); if (txt == null) return; var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var line in txt.text.Split('\n'))
            {
                var t = line.Trim().Split(' '); if (t.Length < 6) continue;
                var s = new SignRow { Kind = t[0][0], P = new Vector2(float.Parse(t[1], inv), float.Parse(t[2], inv)), F = new Vector2(float.Parse(t[3], inv), float.Parse(t[4], inv)), Img = new string[t.Length - 5], Size = new Vector2[t.Length - 5] };
                for (int i = 5; i < t.Length; i++) { var q = t[i].Split(':'); s.Img[i - 5] = "r_" + q[0]; s.Size[i - 5] = new Vector2(float.Parse(q[1], inv), float.Parse(q[2], inv)); }
                (s.Kind == 'U' ? uturns : signRows).Add(s);
            }
        }

        /// <summary>오른쪽 길가에 기둥을 세우고 판을 단다. A 머리 위로 뻗은 팔, G 길을 가로지르는 문형식, R 큰 판, P 작은 표지.</summary>
        void RoadSigns()
        {
            var pole = new MeshB(); int n = 0;
            foreach (var s in signRows)
            {
                Vector2 f = s.F, rt = new Vector2(f.y, -f.x), q = s.P; bool ok = false;
                for (int back = 0; back < 10 && !ok; back++) // 오른쪽 보도를 찾는다. 옆길 입구면 조금씩 뒤로 물린다
                {
                    q = s.P - f * (back * 3f); int k = 0; for (; k < 70 && (R.OnPavement(q) || TDepth(q) > 0.3f); k++) q += rt * 0.5f; q += rt * 0.55f;
                    ok = k < 70 && Sidewalk(q) && !NearCrossing(q, 0.5f);
                }
                if (!ok) { Debug.Log("ROAD sign skipped " + s.Img[0] + " at " + s.P); continue; }
                n++; float g = R.Ground(q); float off = Vector2.Dot(q - s.P, rt); // 기둥에서 주행 차로까지
                if (s.Kind == 'A' || s.Kind == 'G')
                {
                    float total = 0f; foreach (var z in s.Size) total += z.x + 0.25f; bool gate = s.Kind == 'G'; float h = g + 5.2f, big = 0f; foreach (var z in s.Size) big = Mathf.Max(big, z.y);
                    float len = gate ? Mathf.Max(off + 2.2f, total + 1.4f) : Mathf.Clamp(off + 0.6f, total + 1.0f, total + 4.5f);
                    Cyl(pole, Geo.To3(q, g), 0.17f, 5.2f + big + 0.35f, 12); R.PutPole(q, 0.17f, "표지판 기둥"); Vector3 e = Geo.To3(q - rt * len, 0f); e.y = h;
                    foreach (float y in new[] { 0.25f, big - 0.1f }) Beam(pole, Geo.To3(q, h + y), e + Vector3.up * y, 0.14f, 0.14f);
                    if (gate) { Vector2 l = q - rt * len; float gl = R.Ground(l); Cyl(pole, Geo.To3(l, gl), 0.17f, h - gl + big + 0.35f, 12); R.PutPole(l, 0.17f, "표지판 기둥"); }
                    float x = gate ? len - 0.4f : len - 0.1f, gap = gate ? Mathf.Max(0.2f, (len - 1.2f - total) / s.Img.Length + 0.25f) : 0.25f; // 왼쪽 판부터
                    for (int i = 0; i < s.Img.Length; i++) { float w = s.Size[i].x; NamePlate(s.Img[i], Geo.To3(q - rt * (x - w * 0.5f), h + (s.Size[i].y < big - 0.05f && !gate ? big * 0.5f : s.Size[i].y * 0.5f)) - Geo.To3(f * 0.16f, 0f), -f, w, s.Size[i].y); x -= w + gap; }
                }
                else
                {
                    bool large = s.Kind == 'R'; float y = g + (large ? 3.0f : 2.1f), top = y; foreach (var z in s.Size) top += z.y + 0.06f;
                    float w0 = s.Size[0].x, side = large ? 0.15f : 0f; Cyl(pole, Geo.To3(q, g), large ? 0.09f : 0.035f, top - g, 10); R.PutPole(q, large ? 0.1f : 0.06f, "표지판"); // 큰 판은 기둥에서 길 쪽으로 조금 나온다
                    for (int i = s.Img.Length - 1; i >= 0; i--) { NamePlate(s.Img[i], Geo.To3(q - rt * (side * w0), y + s.Size[i].y * 0.5f) - Geo.To3(f * (large ? 0.13f : 0.06f), 0f), -f, s.Size[i].x, s.Size[i].y); y += s.Size[i].y + 0.06f; }
                }
            }
            Put(pole, "SignPoles", MeshKit.Lit(new Color(0.60f, 0.62f, 0.63f), 0.45f), true); Debug.Log("ROAD signs " + n + "/" + signRows.Count + " u-turn " + uturns.Count);
        }

        void Furniture()
        {
            var fence = new ModelLib.Scatter(); var small = new ModelLib.Scatter(); var big = new ModelLib.Scatter(); var rr = new System.Random(21);
            // 교차로 앞 보도의 보행자 방호울타리(횡단보도 앞은 비운다)와 배전함
            float sinceBox = 0f;
            foreach (var c in R.Curbs) for (int i = 1; i < c.Length; i++)
            {
                Vector2 a2 = c[i - 1], b2 = c[i], d = b2 - a2; float L = d.magnitude; if (L < 0.5f) continue; d /= L; Vector2 rt = new Vector2(d.y, -d.x);
                for (float u = 0f; u + 2f <= L; u += 2f)
                {
                    Vector2 q = a2 + d * u + rt * 0.45f, q2 = q + d * 2f; float jd = JunctionDist(q);
                    if (jd > 16f && jd < 60f && Sidewalk(q) && Sidewalk(q2) && !NearCrossing(q, 2.5f) && !NearCrossing(q2, 2.5f))
                        fence.Add("ped_fence", Geo.To3(q, R.Ground(q) + 0.15f), Quaternion.LookRotation(Geo.To3(rt, 0f)));
                    sinceBox += 2f;
                    Vector2 bq = a2 + d * u + rt * 1.6f;
                    if (sinceBox > 140f && jd > 30f && Sidewalk(bq) && Sidewalk(bq + rt * 0.6f) && !NearCrossing(bq, 4f))
                    { small.Add(rr.Next(2) == 0 ? "utility_box_01" : "utility_box_02", Geo.To3(bq, R.Ground(bq) + 0.15f), Quaternion.LookRotation(Geo.To3(-rt, 0f))); R.PutPole(bq, 0.45f, "배전함"); sinceBox = rr.Next(60); }
                }
            }
            // 횡단보도 양 끝 보도의 볼라드
            foreach (var w in R.Walks)
            {
                Vector2 e0 = (w[0] + w[1]) * 0.5f, e1 = (w[2] + w[3]) * 0.5f, s0 = w[1] - w[0]; if ((w[1] - w[0]).sqrMagnitude > (w[2] - w[1]).sqrMagnitude) { e0 = (w[1] + w[2]) * 0.5f; e1 = (w[3] + w[0]) * 0.5f; s0 = w[2] - w[1]; }
                Vector2 ax = (e1 - e0).normalized, side = s0.normalized; float half = s0.magnitude * 0.5f;
                foreach (var end in new[] { e0 - ax * 1.0f, e1 + ax * 1.0f })
                    for (float o = -half; o <= half + 0.01f; o += Mathf.Max(1.5f, half))
                    { Vector2 q = end + side * o; if (Sidewalk(q)) { small.Add("bollard", Geo.To3(q, R.Ground(q) + 0.15f), Quaternion.identity); R.PutPole(q, 0.1f, "볼라드"); } }
            }
            // 버스 정류장 쉼터(지도에 있는 정류장 자리)
            var txt = Resources.Load<TextAsset>("Road/busstops_a");
            if (txt != null)
                foreach (var line in txt.text.Split('\n'))
                {
                    var t = line.Trim().Split(' '); if (t.Length < 2) continue; Vector2 s0 = new Vector2(float.Parse(t[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(t[1], System.Globalization.CultureInfo.InvariantCulture));
                    if (!R.InBounds(s0)) continue; Vector2 at; float ed = R.EdgeDist(s0, out at); if (ed > 7.9f) continue;
                    Vector2 n = (s0 - at); if (n.sqrMagnitude < 1e-4f) continue; n.Normalize(); if (R.OnPavement(s0)) n = -n; // n: 차도에서 멀어지는 쪽
                    Vector2 q = at + n * 1.9f; if (!Sidewalk(q) || !Sidewalk(q + n * 0.8f) || JunctionDist(q) < 20f) continue;
                    big.Add("bus_shelter", Geo.To3(q, R.Ground(q) + 0.15f), Quaternion.LookRotation(Geo.To3(n, 0f))); R.PutPole(q, 0.3f, "버스 정류장");
                }
            // 경로 오른쪽 보도에 제한속도 50 표지(500 m 마다)
            float next = 150f;
            for (int i = 1; i < R.Route.Length; i++)
            {
                if (R.RouteS[i] < next) continue; next = R.RouteS[i] + 500f;
                Vector2 f = (R.Route[i] - R.Route[i - 1]).normalized, rt = new Vector2(f.y, -f.x), q = R.Route[i]; int k = 0;
                for (; k < 60 && (R.OnPavement(q) || TDepth(q) > 0.3f); k++) q += rt * 0.5f; q += rt * 0.6f;
                if (k < 60 && Sidewalk(q) && JunctionDist(q) > 25f) { small.Add("sign_speed50", Geo.To3(q, R.Ground(q) + 0.15f), Quaternion.LookRotation(Geo.To3(f, 0f))); R.PutPole(q, 0.06f, "표지판"); }
            }
            fence.Build(root, "PedFence", SmallLayer, false); small.Build(root, "StreetProps", SmallLayer); big.Build(root, "BusShelter", SmallLayer);
            Debug.Log("ROAD furniture fences " + fence.Count + " props " + small.Count + " shelters " + big.Count);
        }

        /// <summary>도로주행 코스일 때 카메라가 멀리 있는 작은 것을 그리지 않게 한다.</summary>
        public static void CullDistances(Camera c, bool road)
        {
            var d = new float[32]; if (road) { d[SmallLayer] = 320f; d[TreeLayer] = 700f; }
            c.layerCullDistances = d; c.layerCullSpherical = road;
        }
    }
}
