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
                Cars[k].position = a + f * Mathf.Min(s, (b - a).magnitude) + side + Vector3.up * 0.35f; Cars[k].rotation = Quaternion.LookRotation(f);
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
            R = RoadCourse.Load(); C = R; R.License = license; R.Low = false; R.ResetSignals();
            root = new GameObject("RoadCourse").transform; root.SetParent(parent, false);
            Shader.SetGlobalTexture("_BusWear", Texture2D.blackTexture); Shader.SetGlobalVector("_BusWearRect", new Vector4(0, 0, 1e-4f, 1e-4f));
            Surfaces(); Curbs(); Tunnel(); Rails(); Lamps(); Trees(); Hedges(); PowerLines(); Buildings(); ShopSigns(); Viaduct(); Overpass(); Signals(); Gantries();
            return R;
        }

        // ───────────────────── 노면 ─────────────────────
        void Surfaces()
        {
            var paint = new Dictionary<string, Material> {
                { "road", MeshTools.Surface("asphalt") }, { "walk", Paver() }, { "ground", MeshTools.Surface("grass") }, { "lot", MeshTools.Surface("concrete") }, { "far", MeshTools.Surface("forest") },
                { "white", MeshTools.RoadPaint(new Color(0.84f, 0.84f, 0.82f), 0.6f) }, { "yellow", MeshTools.RoadPaint(new Color(0.88f, 0.60f, 0.08f), 0.5f) }, { "red", MeshTools.RoadPaint(new Color(0.52f, 0.16f, 0.12f), 0.4f) } };
            paint["whiteT"] = paint["white"]; paint["yellowT"] = paint["yellow"];
            foreach (var pt in R.Patches)
            {
                bool t = pt.Mat.EndsWith("T"), line = t || pt.Mat == "white" || pt.Mat == "yellow" || pt.Mat == "red";
                float lift = pt.Mat == "walk" ? 0.15f : pt.Mat == "ground" || pt.Mat == "lot" ? 0.12f : pt.Mat == "far" ? 0.05f : line ? 0.012f : 0f;
                var v = new Vector3[pt.V.Length]; for (int i = 0; i < v.Length; i++) { Vector2 p = pt.V[i]; v[i] = Geo.To3(p, R.Ground(p) + lift - (t ? TDepth(p) : 0f)); }
                var m = new Mesh { name = pt.Mat, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.vertices = v; m.triangles = pt.T; m.RecalculateNormals();
                if (m.normals.Length > 0 && m.normals[0].y < 0f) { var tr = (int[])pt.T.Clone(); System.Array.Reverse(tr); m.triangles = tr; m.RecalculateNormals(); }
                m.RecalculateBounds(); var g = MeshTools.Obj(pt.Mat, root, m, paint[pt.Mat], Vector3.zero, Quaternion.identity); var mr = g.GetComponent<MeshRenderer>(); mr.shadowCastingMode = ShadowCastingMode.Off;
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
                Face(floor, P(a, a.L - 0.2f, 0f), P(b, b.L - 0.2f, 0f), P(b, b.Rt + 0.2f, 0f), P(a, a.Rt + 0.2f, 0f), Vector3.up, UV1);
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
            var tr = R.TunnelRail; for (int i = 1; i < tr.Length; i++) { Vector3 p = Geo.To3(tr[i - 1], R.Ground(tr[i - 1]) - TDepth(tr[i - 1])), q = Geo.To3(tr[i], R.Ground(tr[i]) - TDepth(tr[i])); Beam(steel, p + Vector3.up * 0.55f, q + Vector3.up * 0.55f, 0.06f, 0.3f); if (i % 2 == 0) Beam(steel, p, p + Vector3.up * 0.85f + (q - p).normalized * 0.1f, 0.1f, 0.1f); }
            Put(floor, "TunnelFloor", MeshTools.Surface("asphalt"), false); Put(wall, "TunnelWall", MeshTools.Surface("concrete"), true); Put(tile, "TunnelTile", Tile(), true); Put(green, "TunnelStripe", MeshKit.Lit(new Color(0.12f, 0.45f, 0.30f), 0.3f), false); Put(top, "TunnelRoof", MeshKit.Lit(new Color(0.42f, 0.42f, 0.40f), 0.05f), false);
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
            var walls = new Dictionary<string, Bins>(); var roofs = new Bins(); var rr = new System.Random(3);
            System.Func<string, Bins> W = k => { Bins b; if (!walls.TryGetValue(k, out b)) walls[k] = b = new Bins(); return b; };
            foreach (var bd in R.Buildings)
            {
                var P = bd.P; if (P.Length < 3) continue; float baseH = 1e9f; Vector2 cen = Vector2.zero; foreach (var p in P) { baseH = Mathf.Min(baseH, R.Ground(p)); cen += p; } cen /= P.Length; baseH -= 0.3f;
                float h = Mathf.Max(3f, bd.H) + 0.3f; int floors = bd.Floors > 0 ? bd.Floors : Mathf.Max(1, Mathf.RoundToInt(bd.H / 3f));
                string kind = bd.Style == 0 ? "apt" : bd.Style == 3 ? (rr.Next(3) == 0 ? "mid" : "brick") : bd.Style == 4 ? "mid" : bd.Style == 1 ? (rr.Next(2) == 0 ? "office" : "mid") : bd.Style == 2 ? "mid" : "office";
                float longest = 0f; for (int i = 0; i < P.Length; i++) longest = Mathf.Max(longest, (P[(i + 1) % P.Length] - P[i]).magnitude);
                for (int i = 0; i < P.Length; i++)
                {
                    Vector2 a = P[i], b = P[(i + 1) % P.Length], e = b - a; float len = e.magnitude; if (len < 0.05f) continue; Vector2 outn = new Vector2(e.y, -e.x) / len; // 반시계 윤곽: 바깥은 오른쪽
                    string k = kind; Rect uv;
                    if (kind == "apt" && len < longest * 0.55f && len < 18f) { k = "aptside"; uv = new Rect(0, 0, 1, floors / 16f); }
                    else if (kind == "apt") uv = new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(len / 12f) * 0.5f), floors / 4f);
                    else uv = new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(len / 6.4f) * 0.5f), floors * 0.5f);
                    Face(W(k)[cen], Geo.To3(a, baseH), Geo.To3(b, baseH), Geo.To3(b, baseH + h), Geo.To3(a, baseH + h), Geo.To3(outn, 0f), uv);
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
                if (bd.Style == 0 && bd.Name.Length > 0 && bd.Name.Length <= 5 && char.IsDigit(bd.Name[0])) // 아파트 동 번호: 가장 짧은 벽 위쪽
                {
                    int bi = 0; float bl = 1e9f; for (int i = 0; i < P.Length; i++) { float l = (P[(i + 1) % P.Length] - P[i]).magnitude; if (l > 4f && l < bl) { bl = l; bi = i; } }
                    Vector2 a = P[bi], b = P[(bi + 1) % P.Length], e = (b - a).normalized, outn = new Vector2(e.y, -e.x); string no = bd.Name.EndsWith("동") ? bd.Name.Substring(0, bd.Name.Length - 1) : bd.Name;
                    MeshKit.Text(root, no, Geo.To3((a + b) * 0.5f + outn * 0.08f, baseH + h - 4.5f), Quaternion.LookRotation(Geo.To3(-outn, 0f)), 3.2f, new Color(0.24f, 0.36f, 0.50f));
                }
            }
            foreach (var kv in walls) kv.Value.Build(this, "Building", Facade(kv.Key), true);
            roofs.Build(this, "Roof", MeshKit.Lit(new Color(0.55f, 0.56f, 0.56f), 0.1f), true);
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
        /// <summary>지하차도 벽의 흰 타일(30 cm).</summary>
        static Material Tile()
        {
            if (tileMat != null) return tileMat; MeshTools.Globals();
            tileMat = new Material(Resources.Load<Shader>("BusGround")) { mainTexture = MeshTools.MakeTex(512, 512, (u, v) =>
            {
                float x = Mathf.Repeat(u * 10f, 1f), y = Mathf.Repeat(v * 10f, 1f); if (x < 0.04f || y < 0.04f) return new Color(0.55f, 0.55f, 0.53f);
                float g = 0.86f + (MeshTools.Hash((int)(u * 10f), (int)(v * 10f), 61) - 0.5f) * 0.05f; return new Color(g, g, g * 0.98f);
            }, true) };
            tileMat.SetFloat("_Size", 3f); tileMat.SetFloat("_Mix", 0f); tileMat.SetFloat("_Macro", 0.15f); tileMat.SetFloat("_Smooth", 0.35f); return tileMat;
        }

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

        // ───────────────────── 상가 간판 ─────────────────────
        static readonly string[] ShopWords = { "약국", "편의점", "부동산", "치킨", "분식", "학원", "의원", "치과", "미용실", "세탁", "카페", "안경", "피자", "한식", "국밥", "꽃집", "수학학원", "태권도", "공인중개사", "마트", "정육점", "빵집", "PC방", "노래방", "한의원", "보쌈", "커피", "헤어", "피아노", "영어", "중국집", "김밥" };
        static readonly Color[] ShopColors = { new Color(0.85f, 0.12f, 0.10f), new Color(0.10f, 0.30f, 0.70f), new Color(0.95f, 0.75f, 0.10f), new Color(0.10f, 0.55f, 0.25f), new Color(0.95f, 0.95f, 0.93f), new Color(0.45f, 0.15f, 0.50f), new Color(0.95f, 0.45f, 0.10f), new Color(0.08f, 0.08f, 0.09f) };
        /// <summary>경로 가까운 상가 건물의 길 쪽 벽에 층마다 간판을 단다(가게 이름은 흔한 낱말로 지어 붙인 것).</summary>
        void ShopSigns()
        {
            var rr = new System.Random(21); var panels = new MeshB[ShopColors.Length]; for (int i = 0; i < panels.Length; i++) panels[i] = new MeshB(); int texts = 0;
            foreach (var bd in R.Buildings)
            {
                if ((bd.Style != 1 && bd.Style != 2) || bd.H > 30f) continue; var P = bd.P; Vector2 cen = Vector2.zero; foreach (var p in P) cen += p; cen /= P.Length;
                Vector2 rp, rd; float rs = NearRoute(cen, out rp, out rd); if (rs > 70f) continue; float baseH = 1e9f; foreach (var p in P) baseH = Mathf.Min(baseH, R.Ground(p));
                int floors = Mathf.Clamp(bd.Floors > 0 ? bd.Floors : Mathf.RoundToInt(bd.H / 3f), 1, 5);
                for (int i = 0; i < P.Length; i++)
                {
                    Vector2 a = P[i], b = P[(i + 1) % P.Length], e = b - a; float len = e.magnitude; if (len < 7f) continue; Vector2 outn = new Vector2(e.y, -e.x) / len; Vector2 mid = (a + b) * 0.5f;
                    if (Vector2.Dot(outn, (rp - mid).normalized) < 0.5f) continue; e /= len;
                    for (int f = 0; f < floors; f++)
                    {
                        float y = baseH + 2.6f + f * 3.0f, w = Mathf.Min(len - 1.5f, 4f + (float)rr.NextDouble() * len * 0.5f), off = ((float)rr.NextDouble() - 0.5f) * (len - w - 1f); int c = rr.Next(ShopColors.Length);
                        Vector2 s0 = mid + e * (off - w * 0.5f) + outn * 0.12f, s1 = mid + e * (off + w * 0.5f) + outn * 0.12f; float hh = f == 0 ? 1.0f : 0.8f;
                        Face(panels[c], Geo.To3(s0, y), Geo.To3(s1, y), Geo.To3(s1, y + hh), Geo.To3(s0, y + hh), Geo.To3(outn, 0f), UV1);
                        if (texts < 900 && rs < 45f) { texts++; Color tc = c == 4 || c == 2 ? new Color(0.1f, 0.1f, 0.12f) : Color.white; MeshKit.Text(root, ShopWords[rr.Next(ShopWords.Length)], Geo.To3((s0 + s1) * 0.5f + outn * 0.03f, y + hh * 0.5f), Quaternion.LookRotation(Geo.To3(-outn, 0f)), hh * 0.62f, tc).gameObject.layer = SmallLayer; }
                    }
                }
            }
            for (int i = 0; i < panels.Length; i++) if (panels[i].V.Count > 0) Put(panels[i], "ShopSigns", MeshKit.Lit(ShopColors[i], 0.45f), false).layer = SmallLayer;
        }

        /// <summary>경로에서 가장 가까운 점까지의 거리와 그 점, 진행 방향.</summary>
        float NearRoute(Vector2 p, out Vector2 at, out Vector2 dir)
        {
            float best = 1e9f; at = p; dir = Vector2.up; var r = R.Route;
            for (int i = 1; i < r.Length; i++) { Vector2 q; float d = Geo.DistToSegment(p, r[i - 1], r[i], out q); if (d < best) { best = d; at = q; dir = (r[i] - r[i - 1]).normalized; } }
            return best;
        }

        // ───────────────────── 방향 표지판 ─────────────────────
        /// <summary>신호 교차로 60 m 앞, 길 위로 뻗은 파란 방향 표지판. 왼쪽·직진·오른쪽으로 이어지는 길 이름을 쓴다.</summary>
        void Gantries()
        {
            var steel = new MeshB(); var blue = new MeshB(); var arrow = new MeshB();
            for (int ai = 0; ai < R.App.Length; ai++)
            {
                int ji = R.AppJ[ai]; if (ji < 0) continue; var ap = R.App[ai]; var J = R.Junctions[ji]; Vector2 e = ap.B - ap.A; if (e.magnitude < 9f) continue;
                Vector2 mid = ap.Mid, f = new Vector2(-e.y, e.x).normalized; if (Vector2.Dot(J.C - mid, f) < 0f) f = -f; Vector2 rt = new Vector2(f.y, -f.x);
                string left = null, right = null;
                for (int bi = 0; bi < R.App.Length; bi++)
                {
                    if (bi == ai || R.AppJ[bi] != ji || R.App[bi].Road == ap.Road) continue; Vector2 out2 = (R.App[bi].Mid - J.C).normalized; float c = Geo.Cross(f, out2);
                    if (Vector2.Dot(f, out2) > 0.7f) continue; if (c > 0.3f && left == null) left = R.App[bi].Road; else if (c < -0.3f && right == null) right = R.App[bi].Road;
                }
                Vector2 curb = Vector2.Dot(ap.A - mid, rt) > 0f ? ap.A : ap.B; Vector2 p = curb - f * 60f + rt * 1.2f, _; int k = 0; for (; k < 16 && (R.OnPavement(p) || R.EdgeDist(p, out _) < 0.6f); k++) p += rt * 0.5f; if (k >= 16) continue;
                float g = R.Ground(p), span = Mathf.Min(e.magnitude, 12f); Cyl(steel, Geo.To3(p, g), 0.22f, 7.6f, 12); Beam(steel, Geo.To3(p, g + 7.0f), Geo.To3(p - rt * span, g + 7.0f), 0.25f, 0.3f); R.PutPole(p, 0.25f, "표지판 기둥");
                Quaternion face = Quaternion.LookRotation(Geo.To3(f, 0f)); float pw = span - 0.6f; Vector2 pc = p - rt * (span * 0.5f + 0.3f) - f * 0.25f; float y0 = g + 5.4f, ph = 2.2f;
                Face(blue, Geo.To3(pc + rt * pw * 0.5f, y0), Geo.To3(pc - rt * pw * 0.5f, y0), Geo.To3(pc - rt * pw * 0.5f, y0 + ph), Geo.To3(pc + rt * pw * 0.5f, y0 + ph), Geo.To3(-f, 0f), UV1);
                string[] t = { left, ap.Road, right }; float[] x = { -pw * 0.33f, 0f, pw * 0.33f };
                for (int q = 0; q < 3; q++)
                {
                    if (string.IsNullOrEmpty(t[q])) continue; Vector2 c = pc - rt * x[q] - f * 0.03f;
                    MeshKit.Text(root, t[q], Geo.To3(c, y0 + 0.55f), face, 0.42f, Color.white).gameObject.layer = SmallLayer;
                    Vector3 ab = Geo.To3(c, y0 + 1.25f), up = Vector3.up * 0.55f, sd = Geo.To3(-rt, 0f) * (q == 0 ? -1 : 1) * 0.45f; Vector3 fw = Geo.To3(-f, 0f) * 0.01f;
                    if (q == 1) { Face(arrow, ab - Geo.To3(rt, 0f) * 0.07f + fw, ab + Geo.To3(rt, 0f) * 0.07f + fw, ab + Geo.To3(rt, 0f) * 0.07f + up + fw, ab - Geo.To3(rt, 0f) * 0.07f + up + fw, Geo.To3(-f, 0f), UV1); }
                    else { Face(arrow, ab + up * 0.5f - Vector3.up * 0.07f + fw, ab + up * 0.5f - Vector3.up * 0.07f + sd + fw, ab + up * 0.5f + Vector3.up * 0.07f + sd + fw, ab + up * 0.5f + Vector3.up * 0.07f + fw, Geo.To3(-f, 0f), UV1); }
                }
            }
            Put(steel, "GantrySteel", MeshKit.Lit(new Color(0.60f, 0.62f, 0.63f), 0.45f), true); Put(blue, "GantrySign", MeshKit.Lit(new Color(0.05f, 0.27f, 0.62f), 0.3f), false).layer = SmallLayer; Put(arrow, "GantryArrows", MeshKit.Lit(Color.white, 0.3f), false).layer = SmallLayer;
        }

        void Overpass()
        {
            var o = R.Overpass; if (o == null || o.Length < 2) return; var m = new MeshB(); var rail = new MeshB();
            float y = Mathf.Max(R.Ground(o[0]), R.Ground(o[1])) + 6.2f; Vector3 a = Geo.To3(o[0], y), b = Geo.To3(o[1], y), s = Vector3.Cross(Vector3.up, b - a).normalized;
            Beam(m, a, b, 3.4f, 0.9f); foreach (float sd in new[] { -1.65f, 1.65f }) { Beam(rail, a + s * sd + Vector3.up * 0.9f, b + s * sd + Vector3.up * 0.9f, 0.08f, 1.2f); }
            foreach (var p in o) { float g = R.Ground(p); m.Box(Geo.To3(p, g), new Vector3(4.5f, y - g + 0.9f, 4.5f), Quaternion.LookRotation(b - a)); }
            Put(m, "Overpass", MeshKit.Lit(new Color(0.72f, 0.73f, 0.72f), 0.15f), true); Put(rail, "OverpassRail", MeshKit.Lit(new Color(0.30f, 0.50f, 0.62f), 0.4f), true);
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
                Vector2 curb = Vector2.Dot(ap.A - mid, rt) > 0f ? ap.A : ap.B; float across = Mathf.Clamp(Vector2.Dot(J.C - mid, f) * 2f, 12f, 70f), width = e.magnitude;
                Vector2 p = curb + f * across + rt * 0.8f; float lu, lo; for (int k = 0; k < 30 && (R.OnPavement(p) || R.Find(p, f, 2.8f, false, out lu, out lo, true) != null); k++) p += rt * 0.5f; // 포장면과 차로(교차로 안 연결 길 포함)를 피한다
                float g = R.Ground(p); Quaternion face = Quaternion.LookRotation(Geo.To3(-f, 0f)); // 등은 다가오는 차를 본다
                Cyl(pole, Geo.To3(p, g), 0.12f, 1.3f, 10); Cyl(pole, Geo.To3(p, g + 1.3f), 0.095f, 5.0f, 10);
                float arm = Mathf.Clamp(width * 0.75f, 3f, 9f); Vector3 a0 = Geo.To3(p, g + 5.6f), a1 = Geo.To3(p - rt * arm, g + 5.6f); Beam(pole, a0, a1, 0.16f, 0.16f);
                R.PutPole(p, 0.13f, "신호등 지주");
                var lamps = new Renderer[4]; Vector3 hc = Geo.To3(p - rt * (arm - 0.9f), g + 5.15f);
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

        /// <summary>도로주행 코스일 때 카메라가 멀리 있는 작은 것을 그리지 않게 한다.</summary>
        public static void CullDistances(Camera c, bool road)
        {
            var d = new float[32]; if (road) { d[SmallLayer] = 320f; d[TreeLayer] = 700f; }
            c.layerCullDistances = d; c.layerCullSpherical = road;
        }
    }
}
