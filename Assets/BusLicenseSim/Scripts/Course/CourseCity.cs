using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusSim
{
    /// <summary>시험장 바깥 도로를 오가는 차. 시험과는 상관없는 배경이다.</summary>
    public class RoadTraffic : MonoBehaviour
    {
        public struct Mover { public Transform T; public float V; }
        public readonly List<Mover> Cars = new List<Mover>();
        public float Min = -170f, Max = 260f;
        void Update()
        {
            foreach (var m in Cars)
            {
                var p = m.T.localPosition; p.z += m.V * Time.deltaTime;
                if (p.z > Max) p.z = Min; else if (p.z < Min) p.z = Max;
                m.T.localPosition = p;
            }
        }
    }

    /// <summary>
    /// 시험장 담장 너머와 건물·주차 차량. 2026년 6월 거리 사진에서 본 것:
    /// 흰 석재 판과 청록 유리 띠의 본관, 동쪽의 넓은 도로(주황 시선유도봉·가로수), 그 건너 흰 고층 아파트와 붉은 벽돌 건물, 서쪽 숲 언덕.
    /// 건물의 정확한 위치와 크기는 어림한 값이다.
    /// </summary>
    public partial class CourseBuilder
    {
        // ───────────────────── 메시 묶음(면마다 법선·UV) ─────────────────────
        class MeshB
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> U = new List<Vector2>(); public readonly List<int> T = new List<int>();
            /// <summary>바깥에서 볼 때 왼쪽 아래, 오른쪽 아래, 오른쪽 위, 왼쪽 위.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv, Vector3? normal = null)
            {
                int i = V.Count; Vector3 n = normal ?? Vector3.Cross(d - a, c - a).normalized;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d); for (int k = 0; k < 4; k++) N.Add(n);
                U.Add(new Vector2(uv.xMin, uv.yMin)); U.Add(new Vector2(uv.xMax, uv.yMin)); U.Add(new Vector2(uv.xMax, uv.yMax)); U.Add(new Vector2(uv.xMin, uv.yMax));
                T.Add(i); T.Add(i + 3); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 1);
            }
            /// <summary>상자의 옆면. long = 앞뒤(±z) 면, side = 좌우(±x) 면을 넣을지.</summary>
            public void Sides(Vector3 c, Vector3 s, Quaternion q, bool front, bool side, Rect uvF, Rect uvS)
            {
                Vector3 x = q * Vector3.right * s.x * 0.5f, z = q * Vector3.forward * s.z * 0.5f, y = Vector3.up * s.y;
                if (front) { Quad(c - x - z, c + x - z, c + x - z + y, c - x - z + y, uvF); Quad(c + x + z, c - x + z, c - x + z + y, c + x + z + y, uvF); }
                if (side) { Quad(c + x - z, c + x + z, c + x + z + y, c + x - z + y, uvS); Quad(c - x + z, c - x - z, c - x - z + y, c - x + z + y, uvS); }
            }
            public void Top(Vector3 c, Vector3 s, Quaternion q)
            {
                Vector3 x = q * Vector3.right * s.x * 0.5f, z = q * Vector3.forward * s.z * 0.5f, y = Vector3.up * s.y;
                Quad(c - x - z + y, c + x - z + y, c + x + z + y, c - x + z + y, new Rect(0, 0, 1, 1));
            }
            /// <summary>바닥 가운데가 c 인 상자.</summary>
            public void Box(Vector3 c, Vector3 s, Quaternion q) { var r = new Rect(0, 0, 1, 1); Sides(c, s, q, true, true, r, r); Top(c, s, q); }
            public void Box(Vector3 c, Vector3 s) { Box(c, s, Quaternion.identity); }
            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name }; if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateBounds(); return m;
            }
        }

        GameObject Put(MeshB b, string name, Material m, bool shadow = true)
        {
            var g = MeshTools.Obj(name, root, b.ToMesh(name), m, Vector3.zero, Quaternion.identity);
            g.GetComponent<MeshRenderer>().shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g;
        }

        // ───────────────────── 건물 외벽 ─────────────────────
        static readonly Dictionary<string, Material> facades = new Dictionary<string, Material>();
        static Color Glass(int i, int j, int s, Color a)
        {
            float h = MeshTools.Hash(i, j, s); // 블라인드를 내린 창과 어두운 창이 섞인다
            return h > 0.82f ? new Color(0.62f, 0.66f, 0.64f, 0.45f) : new Color(a.r * (0.75f + h * 0.5f), a.g * (0.75f + h * 0.5f), a.b * (0.75f + h * 0.5f), 0.95f);
        }
        /// <summary>외벽 재질. 텍스처 알파 = 매끄러움(유리 0.95, 벽 0.1).</summary>
        static Material Facade(string kind)
        {
            Material m; if (facades.TryGetValue(kind, out m) && m != null) return m;
            if (kind.StartsWith("fac_")) // 로드뷰를 보고 그린 외벽(Tools/Models/facades.py)
            {
                var t = Resources.Load<Texture2D>("Tex/" + kind); if (t != null) { t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Repeat; facades[kind] = m = new Material(Resources.Load<Shader>("BusFacade")) { mainTexture = t }; return m; }
                kind = "office";
            }
            System.Func<float, float, Color> f; int w = 1024, h = 512;
            System.Func<float, float, int, float> grime = (u, v, s) => (MeshTools.Noise(u, v, 24, s) - 0.5f) * 0.05f + (MeshTools.Noise(u, v, 200, s + 1) - 0.5f) * 0.03f;
            if (kind == "office") f = (u, v) => // 12.8m × 2층
            {
                float x = u * 12.8f, fl = v * 2f, y = Mathf.Repeat(fl, 1f); int row = (int)fl;
                float px = Mathf.Repeat(x, 6.4f);
                if (px > 0.9f && y > 0.34f && y < 0.93f)
                {
                    float q = (px - 0.9f) / 1.1f; int col = (int)q + (int)(x / 6.4f) * 5; float fx = Mathf.Repeat(q, 1f);
                    bool mull = fx < 0.055f || fx > 0.945f || y < 0.36f || y > 0.91f || Mathf.Abs(y - 0.50f) < 0.010f;
                    if (mull) return new Color(0.50f, 0.54f, 0.54f, 0.5f);
                    return Glass(col, row, 3, new Color(0.10f, 0.25f, 0.26f));
                }
                float g = 0.83f + grime(u, v, 5); bool joint = Mathf.Repeat(x, 0.9f) < 0.02f || Mathf.Repeat(y, 0.17f) < 0.008f; if (joint) g *= 0.86f;
                return new Color(g, g * 0.985f, g * 0.95f, 0.18f);
            };
            else if (kind == "apt") { h = 1024; f = (u, v) => // 두 세대 24m × 4층
            {
                float x = Mathf.Repeat(u * 24f, 12f), fl = v * 4f, y = Mathf.Repeat(fl, 1f); int row = (int)fl, unit = (int)(u * 2f);
                float g = 0.86f + grime(u, v, 7);
                if (x < 0.5f) return new Color(0.50f, 0.60f, 0.70f, 0.1f);
                if (y < 0.04f) return new Color(g * 0.8f, g * 0.8f, g * 0.8f, 0.1f);
                foreach (var r in new[] { new Vector2(1.2f, 4.6f), new Vector2(5.2f, 8.6f), new Vector2(9.3f, 11.3f) })
                    if (x > r.x && x < r.y && y > 0.20f && y < 0.86f)
                    {
                        float q = (x - r.x) / (r.y - r.x), hx = Mathf.Abs(Mathf.Repeat(q * 2f, 1f) - 0.5f);
                        if (hx > 0.47f || y < 0.23f || y > 0.83f) return new Color(0.88f, 0.89f, 0.9f, 0.4f);
                        if (y < 0.48f && Mathf.Repeat(x, 0.16f) < 0.035f || Mathf.Abs(y - 0.48f) < 0.012f) return new Color(0.75f, 0.77f, 0.79f, 0.4f);
                        return Glass(unit * 8 + (int)(q * 2f) + (int)r.x * 3, row, 9, new Color(0.20f, 0.26f, 0.32f));
                    }
                return new Color(g, g * 0.99f, g * 0.97f, 0.1f);
            }; }
            else if (kind == "aptside") { w = 256; f = (u, v) =>
            {
                float g = 0.87f + grime(u, v, 13); if (u > 0.12f && u < 0.24f) return new Color(0.38f, 0.52f, 0.68f, 0.1f); if (u > 0.26f && u < 0.29f) return new Color(0.62f, 0.66f, 0.70f, 0.1f);
                if (Mathf.Repeat(v * 16f, 1f) < 0.02f) g *= 0.92f; return new Color(g, g * 0.99f, g * 0.97f, 0.1f);
            }; }
            else if (kind == "brick") f = (u, v) =>
            {
                float x = Mathf.Repeat(u * 12.8f, 3.2f), fl = v * 2f, y = Mathf.Repeat(fl, 1f);
                if (x > 0.7f && x < 2.5f && y > 0.28f && y < 0.82f)
                {
                    float hx = Mathf.Abs(Mathf.Repeat((x - 0.7f) / 0.9f, 1f) - 0.5f); if (hx > 0.46f || y < 0.31f || y > 0.79f) return new Color(0.80f, 0.79f, 0.76f, 0.3f);
                    return Glass((int)(u * 12.8f / 0.9f), (int)fl, 17, new Color(0.13f, 0.17f, 0.20f));
                }
                float by = v * 96f; int r = (int)by; float bx = u * 60f + (r & 1) * 0.5f; bool mort = Mathf.Repeat(by, 1f) < 0.14f || Mathf.Repeat(bx, 1f) < 0.06f;
                float k = 0.85f + MeshTools.Hash((int)bx % 60, r, 19) * 0.3f; return mort ? new Color(0.46f, 0.38f, 0.33f, 0.05f) : new Color(0.43f * k, 0.20f * k, 0.14f * k, 0.08f);
            };
            else f = (u, v) => // 흰 중층 건물: 가로로 긴 창
            {
                float x = u * 12.8f, fl = v * 2f, y = Mathf.Repeat(fl, 1f);
                if (y > 0.38f && y < 0.80f) { float q = Mathf.Repeat(x, 1.6f); if (q < 0.07f || y < 0.40f || y > 0.78f) return new Color(0.30f, 0.32f, 0.34f, 0.4f); return Glass((int)(x / 1.6f), (int)fl, 23, new Color(0.14f, 0.20f, 0.27f)); }
                float g = 0.80f + grime(u, v, 25); if (Mathf.Repeat(x, 3.2f) < 0.025f) g *= 0.88f; return new Color(g, g, g, 0.15f);
            };
            m = new Material(Resources.Load<Shader>("BusFacade")) { mainTexture = MeshTools.MakeTex(w, h, f, true) };
            facades[kind] = m; return m;
        }

        static Material Wall { get { return MeshKit.Lit(new Color(0.80f, 0.79f, 0.76f), 0.15f); } }
        static Material Roof { get { return MeshKit.Lit(new Color(0.44f, 0.45f, 0.46f), 0.15f); } }

        /// <summary>본관 같은 시험장 건물. 벽은 석재 판과 청록 유리 띠, 지붕에 난간벽과 설비, 남쪽·서쪽에 현관.</summary>
        void Building(Vector3 c, Vector3 size, int floors, string sign)
        {
            if (C != null) C.AddBoxWalls(new Vector2(c.x, c.z), size.x, size.z, sign ?? "시험장 건물");
            Quaternion q = Quaternion.identity; var b = new MeshB(); float top = size.y - 0.9f;
            b.Sides(c, new Vector3(size.x, top, size.z), q, true, true, new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(size.x / 6.4f) * 0.5f), floors * 0.5f), new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(size.z / 6.4f) * 0.5f), floors * 0.5f));
            Put(b, "Building", Facade("office"));
            var w = new MeshB(); w.Box(c + Vector3.up * top, new Vector3(size.x + 0.3f, 0.9f, size.z + 0.3f)); w.Box(c, new Vector3(size.x + 0.24f, 0.55f, size.z + 0.24f));
            // 모서리 기둥
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) w.Box(c + new Vector3(sx * size.x * 0.5f, 0, sz * size.z * 0.5f), new Vector3(0.9f, top, 0.9f));
            Put(w, "BuildingTrim", Wall);
            var r = new MeshB(); r.Box(c + Vector3.up * size.y, new Vector3(size.x - 0.5f, 0.04f, size.z - 0.5f)); r.Box(c + new Vector3(size.x * 0.22f, size.y, 0), new Vector3(Mathf.Min(7f, size.x * 0.4f), 2.6f, Mathf.Min(6f, size.z * 0.4f)));
            for (int i = 0; i < 4; i++) r.Box(c + new Vector3(-size.x * 0.3f, size.y, (i - 1.5f) * Mathf.Min(2.4f, size.z * 0.2f)), new Vector3(1.6f, 1.3f, 1.2f));
            Put(r, "BuildingRoof", Roof);
            Porch(c + new Vector3(0, 0, -size.z * 0.5f), 0f); Porch(c + new Vector3(-size.x * 0.5f, 0, 0), 90f);
            if (sign != null) MeshKit.Text(root, sign, c + new Vector3(0, size.y - 0.45f, -size.z * 0.5f - 0.2f), q, 1.15f, new Color(0.07f, 0.22f, 0.42f));
        }

        /// <summary>현관: 차양, 둥근 기둥 두 개, 유리문, 낮은 계단.</summary>
        void Porch(Vector3 p, float yaw)
        {
            Quaternion q = Quaternion.Euler(0, yaw, 0); var g = new GameObject("Porch").transform; g.SetParent(root, false); g.localPosition = p; g.localRotation = q;
            var white = MeshKit.Lit(new Color(0.86f, 0.86f, 0.84f), 0.3f); var glass = MeshKit.Lit(new Color(0.07f, 0.15f, 0.16f), 0.95f); var alu = MeshKit.Lit(new Color(0.62f, 0.64f, 0.65f), 0.6f);
            MeshTools.Box(g, new Vector3(0, 3.35f, -1.7f), new Vector3(8.4f, 0.45f, 3.6f), 0.04f, white);
            foreach (float x in new[] { -3.6f, 3.6f }) MeshKit.Prim(PrimitiveType.Cylinder, g, new Vector3(x, 1.6f, -3.1f), new Vector3(0.36f, 1.6f, 0.36f), alu);
            for (int i = 0; i < 3; i++) MeshTools.Box(g, new Vector3(0, 0.075f + i * 0.15f, -1.5f + i * 0.17f), new Vector3(7.6f, 0.15f, 3.0f - i * 0.34f), 0.01f, MeshTools.Surface("concrete"));
            MeshTools.Box(g, new Vector3(0, 1.75f, -0.1f), new Vector3(6.4f, 2.7f, 0.14f), 0.01f, glass);
            for (int i = 0; i <= 6; i++) MeshTools.Box(g, new Vector3(-3.2f + i * 6.4f / 6f, 1.75f, -0.18f), new Vector3(0.07f, 2.7f, 0.07f), 0.005f, alu);
            MeshTools.Box(g, new Vector3(0, 2.45f, -0.18f), new Vector3(6.4f, 0.07f, 0.07f), 0.005f, alu);
        }

        /// <summary>판상형 아파트. 넓은 면은 창, 좁은 옆면에는 동 번호.</summary>
        void Apartment(float x, float y, float w, int floors, float yaw, string no)
        {
            const float d = 12.5f; float h = floors * 2.85f; Quaternion q = Quaternion.Euler(0, yaw, 0); var c = new Vector3(x, 0, y); var s = new Vector3(w, h, d);
            var a = new MeshB(); a.Sides(c, s, q, true, false, new Rect(0, 0, Mathf.Max(1f, Mathf.Round(w / 12f) * 0.5f), floors / 4f), default(Rect)); Put(a, "Apartment", Facade("apt"), false);
            var e = new MeshB(); e.Sides(c, s, q, false, true, default(Rect), new Rect(0, 0, 1, floors / 16f)); Put(e, "ApartmentSide", Facade("aptside"), false);
            var t = new MeshB(); t.Box(c + Vector3.up * h, new Vector3(w + 0.5f, 1.1f, d + 0.5f), q);
            for (float k = -w * 0.5f + 7f; k < w * 0.5f - 4f; k += 24f) { t.Box(c + q * new Vector3(k, 0, 0) + Vector3.up * (h + 1f), new Vector3(6f, 4.2f, 6.5f), q); t.Box(c + q * new Vector3(k, 0, 0) + Vector3.up * (h + 5.2f), new Vector3(7.2f, 0.4f, 7.6f), q); }
            Put(t, "ApartmentTop", MeshKit.Lit(new Color(0.74f, 0.76f, 0.78f), 0.1f), false);
            foreach (float sd in new[] { -1f, 1f }) // 옆면 위쪽 번호
                MeshKit.Text(root, no, c + q * new Vector3(sd * (w * 0.5f + 0.08f), 0, sd * 1.6f) + Vector3.up * (h - 5.5f), q * Quaternion.Euler(0, sd > 0 ? -90f : 90f, 0), 3.4f, new Color(0.24f, 0.36f, 0.50f));
        }

        void Block(float x, float y, Vector3 s, int floors, string kind, float yaw = 0f)
        {
            var c = new Vector3(x, 0, y); Quaternion q = Quaternion.Euler(0, yaw, 0); var b = new MeshB();
            b.Sides(c, s, q, true, true, new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(s.x / 6.4f) * 0.5f), floors * 0.5f), new Rect(0, 0, Mathf.Max(0.5f, Mathf.Round(s.z / 6.4f) * 0.5f), floors * 0.5f)); Put(b, "Block", Facade(kind), false);
            var t = new MeshB(); t.Box(c + Vector3.up * s.y, new Vector3(s.x + 0.4f, 0.8f, s.z + 0.4f), q); t.Box(c + Vector3.up * s.y, new Vector3(s.x * 0.3f, 3.2f, s.z * 0.4f), q); Put(t, "BlockTop", kind == "brick" ? MeshKit.Lit(new Color(0.40f, 0.36f, 0.33f), 0.1f) : Roof, false);
        }

        /// <summary>동쪽 큰길과 건너편 동네. rx = 큰길 한가운데의 x.</summary>
        void City(float rx, float y0, float y1)
        {
            float mid = (y0 + y1) * 0.5f;
            MeshKit.AddRect(deck, new Frame(V(rx, -260f), N), -13f, 13f, 0f, 620f, Flat, -0.03f);
            var walk = new MeshKit.Batch(MeshTools.Surface("concrete"));
            foreach (float sx in new[] { -16.5f, 13f }) MeshKit.AddRect(walk, new Frame(V(rx + sx, -260f), N), 0f, 3.5f, 0f, 620f, p => 0.12f, 0f);
            MeshKit.AddRect(walk, new Frame(V(rx + 16.5f, -120f), N), 0f, 95f, 0f, 400f, Flat, -0.05f); walk.Build("Sidewalk", root);
            var cb = new MeshB(); foreach (float sx in new[] { -13.1f, 13.1f }) cb.Box(new Vector3(rx + sx, -0.05f, 50f), new Vector3(0.2f, 0.2f, 620f)); Put(cb, "RoadCurb", MeshTools.Surface("curb"), false);
            // 차선: 가운데 두 줄 황색, 안쪽 백색 점선, 가장자리 황색
            foreach (float x in new[] { -0.2f, 0.2f, -12.4f, 12.4f }) Line(yellow, 0.14f, V(rx + x, -200f), V(rx + x, 300f));
            foreach (float x in new[] { -8.4f, -4.4f, 4.4f, 8.4f }) Dashed(V(rx + x, -120f), V(rx + x, 220f), 3f, 5f);
            // 주황 시선유도봉
            var post = new MeshB(); var band = new MeshB(); Quaternion q8 = Quaternion.Euler(0, 45, 0);
            for (float y = -90f; y < 200f; y += 2.5f) foreach (Quaternion q in new[] { Quaternion.identity, q8 }) { post.Box(new Vector3(rx, 0, y), new Vector3(0.075f, 0.78f, 0.075f), q); foreach (float z in new[] { 0.42f, 0.6f }) band.Box(new Vector3(rx, z, y), new Vector3(0.082f, 0.08f, 0.082f), q); }
            Put(post, "MedianPosts", MeshKit.Lit(new Color(0.95f, 0.30f, 0.04f), 0.3f), false); Put(band, "MedianBands", MeshKit.Lit(new Color(0.92f, 0.92f, 0.9f), 0.4f), false);
            // 가로등과 가로수
            var lamp = new MeshB();
            for (float y = -80f; y < 200f; y += 28f) foreach (float s in new[] { -1f, 1f })
            {
                var p = new Vector3(rx + s * 13.8f, 0, y + (s > 0 ? 14f : 0f)); foreach (Quaternion q in new[] { Quaternion.identity, q8 }) lamp.Box(p, new Vector3(0.14f, 9f, 0.14f), q);
                lamp.Box(p + new Vector3(-s * 1.1f, 8.95f, 0), new Vector3(2.4f, 0.08f, 0.08f)); lamp.Box(p + new Vector3(-s * 2.3f, 8.86f, 0), new Vector3(0.8f, 0.1f, 0.3f));
            }
            Put(lamp, "StreetLamps", MeshKit.Lit(new Color(0.50f, 0.52f, 0.54f), 0.5f), false);
            for (float y = -70f; y < 190f; y += 9f) foreach (float s in new[] { -1f, 1f }) Tree(V(rx + s * 15.2f, y + 4f), 0.85f + (float)rnd.NextDouble() * 0.35f, crownsM, leafs[rnd.Next(2) * 2]);
            // 건너편: 흰 고층 아파트, 흰 중층 건물, 붉은 벽돌 건물
            float ax = rx + 46f;
            Apartment(ax, mid + 34f, 48f, 18, 90f, "301"); Apartment(ax + 44f, mid + 62f, 48f, 20, 62f, "302"); Apartment(ax + 40f, mid + 2f, 48f, 20, 90f, "303"); Apartment(ax + 10f, mid + 104f, 48f, 15, 90f, "103"); Apartment(ax + 58f, mid - 58f, 48f, 18, 100f, "105");
            Block(rx + 33f, mid - 22f, new Vector3(20f, 22f, 22f), 6, "mid"); Block(rx + 31f, mid - 52f, new Vector3(16f, 17f, 18f), 5, "brick"); Block(rx + 32f, mid - 82f, new Vector3(18f, 14f, 24f), 4, "mid"); Block(rx + 30f, mid + 78f, new Vector3(14f, 11f, 16f), 3, "brick");
            // 오가는 차
            var tr = root.gameObject.AddComponent<RoadTraffic>(); float[] lanes = { -10.4f, -6.4f, -2.4f, 2.4f, 6.4f, 10.4f };
            for (int i = 0; i < 12; i++)
            {
                bool up = i % 6 >= 3; var t = CarBody(new Vector3(rx + lanes[i % 6], -0.03f, -160f + i * 36f + (float)rnd.NextDouble() * 15f), up ? 0f : 180f, CarColors[rnd.Next(CarColors.Length)], rnd.Next(3));
                tr.Cars.Add(new RoadTraffic.Mover { T = t, V = (up ? 1f : -1f) * (10f + (float)rnd.NextDouble() * 4f) });
            }
        }

        // ───────────────────── 숲 언덕 ─────────────────────
        /// <summary>시험장을 둘러싼 산. 서쪽은 가깝고 높으며, 동쪽(시내)은 멀고 낮다.</summary>
        void Hills()
        {
            const int na = 260, nr = 22; var V3 = new Vector3[(na + 1) * (nr + 1)]; var T = new List<int>(); Vector2 o = V(SiteW * 0.5f, SiteH * 0.5f);
            for (int j = 0; j <= nr; j++) for (int i = 0; i <= na; i++)
            {
                float a = i % na * Mathf.PI * 2f / na, ca = Mathf.Cos(a), sa = Mathf.Sin(a), east = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, 0.75f, ca));
                float r0 = Mathf.Lerp(135f, 360f, east), t = j / (float)nr, r = Mathf.Lerp(r0, 1000f, t * t * 0.6f + t * 0.4f);
                Vector2 p = o + V(ca, sa) * r; float k = (r - r0) / (1000f - r0);
                float n = Mathf.PerlinNoise(p.x * 0.006f + 31f, p.y * 0.006f + 17f) * 0.65f + Mathf.PerlinNoise(p.x * 0.019f + 5f, p.y * 0.019f + 9f) * 0.25f + Mathf.PerlinNoise(p.x * 0.07f + 50f, p.y * 0.07f + 50f) * 0.06f;
                float h = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.6f)) * Mathf.Lerp(62f, 30f, east) * n * 1.5f + Mathf.Clamp01(k * 1.4f - 0.3f) * 120f * n;
                V3[j * (na + 1) + i] = Geo.To3(p, j == 0 ? -0.6f : h - 0.1f + (MeshTools.Hash(i % na, j, 3) - 0.5f) * Mathf.Min(6f, h * 0.2f));
            }
            for (int j = 0; j < nr; j++) for (int i = 0; i < na; i++) { int a = j * (na + 1) + i, b = a + 1, c = a + na + 1, d = c + 1; T.AddRange(new[] { a, c, d, a, d, b }); }
            var m = new Mesh { name = "Hills" }; m.SetVertices(V3); m.SetTriangles(T, 0); m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[nr / 2 * (na + 1)].y < 0f) { T.Reverse(); m.SetTriangles(T, 0); m.RecalculateNormals(); }
            MeshTools.Obj("Hills", root, m, MeshTools.Surface("forest"), Vector3.zero, Quaternion.identity).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ───────────────────── 자동차 ─────────────────────
        static readonly Color[] CarColors = { new Color(0.88f, 0.88f, 0.87f), new Color(0.05f, 0.05f, 0.055f), new Color(0.46f, 0.48f, 0.50f), new Color(0.90f, 0.90f, 0.88f), new Color(0.10f, 0.16f, 0.30f), new Color(0.24f, 0.25f, 0.27f), new Color(0.62f, 0.63f, 0.64f), new Color(0.38f, 0.07f, 0.06f) };
        static readonly Mesh[] carMesh = new Mesh[3]; static readonly Texture2D[] carTex = new Texture2D[3]; static readonly Dictionary<string, Material> carMat = new Dictionary<string, Material>();

        // 옆모습의 지붕선(z, 높이). 앞에서 뒤로. 0 승용, 1 SUV, 2 소형
        static readonly float[][] CarTop = {
            new[] { 2.30f, .66f, 2.12f, .78f, 1.05f, .97f, .22f, 1.42f, -.15f, 1.46f, -.75f, 1.43f, -1.55f, 1.06f, -2.15f, 1.00f, -2.30f, .84f },
            new[] { 2.25f, .80f, 2.08f, .98f, 1.12f, 1.09f, .48f, 1.60f, .05f, 1.67f, -1.55f, 1.64f, -2.10f, 1.12f, -2.25f, .96f },
            new[] { 1.85f, .68f, 1.70f, .84f, 1.00f, .97f, .28f, 1.46f, -.15f, 1.51f, -1.15f, 1.47f, -1.68f, 1.02f, -1.82f, .86f } };
        static readonly float[] CarHalf = { .91f, .93f, .80f }, CarAxle = { 1.36f, 1.33f, 1.18f }, CarWheel = { .325f, .355f, .29f };

        static float CarRoof(int k, float z)
        {
            var t = CarTop[k]; if (z >= t[0]) return t[1];
            for (int i = 2; i < t.Length; i += 2) if (z >= t[i]) return Mathf.Lerp(t[i + 1], t[i - 1], (z - t[i]) / (t[i - 2] - t[i]));
            return t[t.Length - 1];
        }
        static float CarRoofS(int k, float z) { float s = 0f; for (int i = -2; i <= 2; i++) s += CarRoof(k, z + i * 0.05f); return s / 5f; }

        /// <summary>z 위치의 차체 단면(왼쪽 아래 → 지붕 → 오른쪽 아래)을 고르게 나눈 점들.</summary>
        static Vector2[] CarSection(int k, float z, int n)
        {
            float L0 = CarTop[k][0], L1 = CarTop[k][CarTop[k].Length - 2], end = Mathf.Min(L0 - z, z - L1);
            float round = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(1f - Mathf.Clamp01(end / 0.5f), 2f))), w = CarHalf[k] * Mathf.Lerp(0.82f, 1f, round);
            float T = CarRoofS(k, z) - (1f - Mathf.Clamp01(end / 0.12f)) * 0.05f, belt = k == 1 ? 1.02f : 0.90f, yb = 0.22f + (1f - round) * 0.08f, b = Mathf.Min(belt, T - 0.10f);
            float wt = w - 0.05f - 0.24f * Mathf.Clamp01((T - belt) / 0.5f);
            var p = Geo.Fillet(new List<Vector2> { V(-w + 0.05f, yb), V(-w, yb + 0.14f), V(-w, b), V(-wt, T), V(wt, T), V(w, b), V(w, yb + 0.14f), V(w - 0.05f, yb) }, new[] { 0f, 0.1f, 0.25f, 0.12f, 0.12f, 0.25f, 0.1f, 0f }, 5);
            float len = 0f; for (int i = 1; i < p.Count; i++) len += (p[i] - p[i - 1]).magnitude;
            var r = new Vector2[n + 1]; int j = 1; float acc = 0f;
            for (int i = 0; i <= n; i++)
            {
                float s = len * i / n; while (j < p.Count - 1 && acc + (p[j] - p[j - 1]).magnitude < s) { acc += (p[j] - p[j - 1]).magnitude; j++; }
                r[i] = Vector2.Lerp(p[j - 1], p[j], (s - acc) / Mathf.Max(1e-5f, (p[j] - p[j - 1]).magnitude));
            }
            return r;
        }

        // 텍스처 알파: 0 = 차체 색을 곱하는 도장면, 0.5 = 무광 부품, 1 = 유리·등
        static Color CarPaint(int k, Vector3 p)
        {
            Color paint = new Color(1, 1, 1, 0), trim = new Color(0.05f, 0.05f, 0.055f, 0.5f), glass = new Color(0.03f, 0.04f, 0.05f, 1f);
            float T = CarRoofS(k, p.z), belt = k == 1 ? 1.02f : 0.90f, sl = Mathf.Abs(CarRoofS(k, p.z + 0.06f) - CarRoofS(k, p.z - 0.06f)) / 0.12f, ax = Mathf.Abs(p.x), w = CarHalf[k];
            foreach (float s in new[] { -1f, 1f }) { float d = new Vector2(p.z - s * CarAxle[k], p.y - CarWheel[k]).magnitude; if (ax > w - 0.25f && d < CarWheel[k] + 0.05f) return new Color(0.01f, 0.01f, 0.01f, 0.5f); if (k == 1 && ax > w - 0.25f && d < CarWheel[k] + 0.13f) return trim; }
            if (p.y < 0.30f + (k == 1 ? 0.12f : 0f)) return trim;
            bool side = p.y < T - 0.055f && p.y > belt && ax > (w - 0.29f);
            if (side)
            {
                float z0 = k == 2 ? 0.02f : -0.12f; // 가운데 기둥
                if (p.y > belt + 0.035f && p.y < T - 0.085f && T > belt + 0.17f) return Mathf.Abs(p.z - z0) < 0.035f ? trim : glass;
                return T > belt + 0.1f ? trim : paint;
            }
            if (p.y > belt && sl > 0.36f && T > belt + 0.10f) return glass; // 앞·뒤 유리
            if (p.y < belt && ax > w - 0.1f)
            {
                foreach (float d in new[] { 0.92f, k == 2 ? 0.02f : -0.12f, k == 2 ? -0.85f : -1.05f }) if (Mathf.Abs(p.z - d) < 0.008f && p.y > 0.36f) return trim;
                foreach (float d in new[] { 0.06f, -0.94f }) if (Mathf.Abs(p.z - d) < 0.09f && Mathf.Abs(p.y - belt + 0.13f) < 0.016f) return new Color(0.35f, 0.35f, 0.36f, 0.5f);
            }
            float L0 = CarTop[k][0], L1 = CarTop[k][CarTop[k].Length - 2];
            if (p.z > L0 - 0.42f && ax > w * 0.62f && p.y > 0.60f && p.y < 0.72f) return new Color(0.80f, 0.82f, 0.84f, 1f);
            if (p.z < L1 + 0.35f && ax > w * 0.62f && p.y > 0.68f && p.y < 0.82f) return new Color(0.55f, 0.02f, 0.02f, 1f);
            return paint;
        }

        static Color CarCap(int k, bool front, float x, float y)
        {
            Color paint = new Color(1, 1, 1, 0), trim = new Color(0.04f, 0.04f, 0.045f, 0.5f); float ax = Mathf.Abs(x), w = CarHalf[k];
            if (y < 0.34f) return trim;
            if (ax < 0.26f && y > (front ? 0.40f : 0.52f) && y < (front ? 0.52f : 0.64f)) return ax > 0.245f ? trim : new Color(0.88f, 0.88f, 0.86f, 0.5f);
            if (front)
            {
                if (ax > w * 0.5f && y > 0.58f && y < 0.72f) return ax < w * 0.53f || y < 0.60f ? trim : new Color(0.82f, 0.85f, 0.88f, 1f);
                if (ax < w * 0.48f && y > 0.54f && y < 0.68f) return Mathf.Repeat(y, 0.035f) < 0.012f ? new Color(0.55f, 0.56f, 0.57f, 0.5f) : trim;
                if (ax < w * 0.7f && y < 0.42f) return trim;
            }
            else if (ax > w * 0.45f && y > 0.66f && y < 0.82f) return y < 0.69f ? new Color(0.75f, 0.35f, 0.05f, 1f) : new Color(0.58f, 0.02f, 0.02f, 1f);
            return paint;
        }

        static void BuildCar(int k)
        {
            const int n = 34, m = 64; var b = new MeshB(); float L0 = CarTop[k][0], L1 = CarTop[k][CarTop[k].Length - 2];
            System.Func<float, float> zAt = v => Mathf.Lerp(L1, L0, v);
            var rows = new Vector2[m + 1][]; for (int j = 0; j <= m; j++) rows[j] = CarSection(k, zAt(j / (float)m), n);
            for (int j = 0; j <= m; j++) for (int i = 0; i <= n; i++) { b.V.Add(new Vector3(rows[j][i].x, rows[j][i].y, zAt(j / (float)m))); b.N.Add(Vector3.up); b.U.Add(new Vector2(i / (float)n, j / (float)m * 0.7f)); }
            for (int j = 0; j < m; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i, c = a + n + 1; b.T.AddRange(new[] { a, c, c + 1, a, c + 1, a + 1 }); }
            var body = b.ToMesh("Car" + k); body.RecalculateNormals(); b.N.Clear(); b.N.AddRange(body.normals);
            if (b.N[(m / 2) * (n + 1) + n / 2].y < 0f) { b.T.Reverse(); for (int i = 0; i < b.N.Count; i++) b.N[i] = -b.N[i]; }
            for (int e = 0; e < 2; e++) // 앞뒤 마감
            {
                bool front = e == 0; float z = front ? L0 : L1; var s = rows[front ? m : 0]; float off = front ? 0f : 0.42f; int c0 = b.V.Count; Vector3 nz = new Vector3(0, 0.05f, front ? 1 : -1).normalized;
                System.Action<Vector2> add = q => { b.V.Add(new Vector3(q.x, q.y, z)); b.N.Add(nz); b.U.Add(new Vector2(off + 0.4f * (q.x + 1f) * 0.5f, 0.72f + 0.26f * q.y / 1.2f)); };
                add(new Vector2(0, 0.5f)); foreach (var q in s) add(q); add(s[0]);
                for (int i = 1; i <= n + 1; i++) if (front) b.T.AddRange(new[] { c0, c0 + i + 1, c0 + i }); else b.T.AddRange(new[] { c0, c0 + i, c0 + i + 1 });
            }
            float R = CarWheel[k]; const int ns = 20;
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
            {
                float xo = sx * (CarHalf[k] - 0.005f), xi = sx * (CarHalf[k] - 0.2f); int c0 = b.V.Count; Vector3 c = new Vector3(xo, R, sz * CarAxle[k]);
                System.Action<Vector3, Vector3, Vector2> add = (p, nn, u) => { b.V.Add(p); b.N.Add(nn); b.U.Add(new Vector2(0.92f + u.x * 0.07f, 0.85f + u.y * 0.12f)); };
                add(c, new Vector3(sx, 0, 0), Vector2.zero);
                for (int i = 0; i <= ns; i++) { float a = i * Mathf.PI * 2f / ns; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); add(c + new Vector3(0, d.y * R, d.x * R), new Vector3(sx, 0, 0), d); }
                for (int i = 0; i <= ns; i++) { float a = i * Mathf.PI * 2f / ns; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var nn = new Vector3(0, d.y, d.x); add(c + nn * R, nn, d); add(new Vector3(xi, c.y, c.z) + nn * R, nn, d); }
                for (int i = 1; i <= ns; i++) if (sx > 0) b.T.AddRange(new[] { c0, c0 + i + 1, c0 + i }); else b.T.AddRange(new[] { c0, c0 + i, c0 + i + 1 });
                int t0 = c0 + ns + 2; for (int i = 0; i < ns; i++) { int a = t0 + i * 2; if (sx > 0) b.T.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 }); else b.T.AddRange(new[] { a, a + 3, a + 2, a, a + 1, a + 3 }); }
            }
            carMesh[k] = b.ToMesh("Car" + k);
            const int tw = 512, th = 1024; var sec = new Vector2[th][];
            System.Threading.Tasks.Parallel.For(0, (int)(th * 0.705f), y => sec[y] = CarSection(k, zAt(Mathf.Clamp01((y + 0.5f) / th / 0.7f)), 128));
            carTex[k] = MeshTools.MakeTex(tw, th, (u, v) =>
            {
                int y = Mathf.Clamp((int)(v * th), 0, th - 1);
                if (sec[y] != null) { float q = u * 128f; int i = Mathf.Clamp((int)q, 0, 127); Vector2 s = Vector2.Lerp(sec[y][i], sec[y][i + 1], q - i); return CarPaint(k, new Vector3(s.x, s.y, zAt(Mathf.Clamp01(v / 0.7f)))); }
                if (u < 0.41f) return CarCap(k, true, u / 0.4f * 2f - 1f, (v - 0.72f) / 0.26f * 1.2f);
                if (u < 0.83f) return CarCap(k, false, (u - 0.42f) / 0.4f * 2f - 1f, (v - 0.72f) / 0.26f * 1.2f);
                float wx = (u - 0.92f) / 0.07f, wy = (v - 0.85f) / 0.12f, r = Mathf.Sqrt(wx * wx + wy * wy), a = Mathf.Atan2(wy, wx);
                if (r > 0.70f || r < 0.10f) return new Color(0.035f, 0.035f, 0.037f, 0.5f);
                return r > 0.60f || r < 0.2f || Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 0.4f), 1f) - 0.5f) < 0.24f ? new Color(0.60f, 0.61f, 0.63f, 0.5f) : new Color(0.06f, 0.06f, 0.06f, 0.5f);
            }, false);
        }

        /// <summary>도로의 AI 차 한 대. lights 에 깜빡이(앞왼,뒤왼,앞오,뒤오)와 브레이크등(왼,오) 여섯 개를 담는다.</summary>
        public static Transform AICar(Transform parent, Color c, int kind, List<Renderer> lights)
        {
            if (carMesh[kind] == null || carTex[kind] == null) BuildCar(kind);
            string key = kind + c.ToString(); Material m;
            if (!carMat.TryGetValue(key, out m) || m == null) { m = new Material(Resources.Load<Shader>("BusCar")) { mainTexture = carTex[kind] }; m.SetColor("_Color", c); carMat[key] = m; }
            var t = MeshTools.Obj("AICar", parent, carMesh[kind], m, Vector3.zero, Quaternion.identity).transform;
            float w = CarHalf[kind], L0 = CarTop[kind][0], L1 = CarTop[kind][CarTop[kind].Length - 2]; var off = MeshKit.Lit(new Color(0.25f, 0.05f, 0.04f), 0.8f);
            System.Func<Vector3, Vector3, Renderer> lamp = (p, s) => { var b = new MeshB(); b.Box(p, s); var go = MeshTools.Obj("Lamp", t, b.ToMesh("AILamp"), off, Vector3.zero, Quaternion.identity); go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go.GetComponent<Renderer>(); };
            foreach (float sx in new[] { -1f, 1f }) { lights.Add(lamp(new Vector3(sx * w * 0.86f, 0.62f, L0 - 0.10f), new Vector3(0.16f, 0.06f, 0.16f))); lights.Add(lamp(new Vector3(sx * w * 0.82f, 0.70f, L1 + 0.03f), new Vector3(0.18f, 0.06f, 0.08f))); }
            foreach (float sx in new[] { -1f, 1f }) lights.Add(lamp(new Vector3(sx * w * 0.70f, 0.77f, L1 + 0.02f), new Vector3(0.26f, 0.07f, 0.08f)));
            return t;
        }

        Transform CarBody(Vector3 p, float yaw, Color c, int kind)
        {
            if (carMesh[kind] == null || carTex[kind] == null) BuildCar(kind);
            string key = kind + c.ToString(); Material m;
            if (!carMat.TryGetValue(key, out m) || m == null) { m = new Material(Resources.Load<Shader>("BusCar")) { mainTexture = carTex[kind] }; m.SetColor("_Color", c); carMat[key] = m; }
            return MeshTools.Obj("Car", root, carMesh[kind], m, p, Quaternion.Euler(0, yaw, 0)).transform;
        }

        void Car(Vector3 p, float yaw, Color c)
        {
            if (C != null) C.AddBoxWalls(new Vector2(p.x, p.z), 1.85f, 4.5f, "주차된 차량");
            CarBody(p, yaw + (rnd.Next(4) == 0 ? 180f : 0f) + (float)(rnd.NextDouble() - 0.5) * 3f, c, rnd.Next(3));
        }
        void ParkedRow(float x0, float x1, float y, float z)
        {
            for (float x = x0; x < x1; x += 2.75f)
            {
                if (rnd.NextDouble() > 0.25) Car(new Vector3(x, z, y), 0f, CarColors[rnd.Next(CarColors.Length)]);
                foreach (float s in new[] { -1.375f, 1.375f }) MeshKit.AddRect(white, new Frame(V(x + s, y - 2.5f), N), -0.05f, 0.05f, 0f, 5f, q => z, 0.015f); // 주차 구획선
            }
        }

        // ───────────────────── 노면의 흔적과 잔디 ─────────────────────
        static Texture2D wearTex;
        /// <summary>코스 위를 달린 차들의 바퀴 자국(빨강)과 길 가장자리의 흙먼지(초록)를 굽는다.</summary>
        void Wear(float track)
        {
            const int n = 512; var r = C.Pavement.Bounds; r.xMin -= 4f; r.yMin -= 4f; r.xMax += 4f; r.yMax += 4f; var a = new float[n * n]; var e = new float[n * n];
            System.Action<float[], Vector2, float, float> stamp = (d, p, rad, amt) =>
            {
                float cx = (p.x - r.xMin) / r.width * n, cy = (p.y - r.yMin) / r.height * n, rx = rad / r.width * n, ry = rad / r.height * n;
                for (int y = Mathf.Max(0, (int)(cy - ry)); y <= Mathf.Min(n - 1, (int)(cy + ry) + 1); y++) for (int x = Mathf.Max(0, (int)(cx - rx)); x <= Mathf.Min(n - 1, (int)(cx + rx) + 1); x++)
                { float q = new Vector2((x + 0.5f - cx) / rx, (y + 0.5f - cy) / ry).magnitude; if (q < 1f) d[y * n + x] = Mathf.Max(d[y * n + x], amt * (1f - q * q)); }
            };
            foreach (var l in C.Legs) for (int i = 1; i < l.P.Count; i++)
            {
                Vector2 d = (l.P[i] - l.P[i - 1]).normalized, s = new Vector2(d.y, -d.x);
                for (int k = 0; k < 3; k++) { Vector2 p = Vector2.Lerp(l.P[i - 1], l.P[i], k / 3f); stamp(a, p + s * track, 0.42f, 1f); stamp(a, p - s * track, 0.42f, 1f); stamp(a, p, 0.8f, 0.35f); }
            }
            var edges = new List<List<Vector2>> { C.Pavement.Poly }; foreach (var i in C.Islands) edges.Add(i.Poly);
            foreach (var poly in edges) for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count]; float len = (q - p).magnitude;
                for (float s = 0; s < len; s += 0.4f) stamp(e, Vector2.Lerp(p, q, s / len), 0.75f, 1f);
            }
            if (wearTex != null) Object.Destroy(wearTex);
            wearTex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color[n * n]; for (int i = 0; i < px.Length; i++) px[i] = new Color(a[i], e[i], 0, 1);
            wearTex.SetPixels(px); wearTex.Apply(true);
            Shader.SetGlobalTexture("_BusWear", wearTex); Shader.SetGlobalVector("_BusWearRect", new Vector4(r.xMin, r.yMin, 1f / r.width, 1f / r.height));
        }

        static Material grateMat, holeMat, bladeMat;
        /// <summary>빗물받이, 맨홀, 화단 가장자리의 풀.</summary>
        void RoadDetails()
        {
            Wear(LicenseSpec.IsRegular(C.License) ? 0.74f : 0.98f);
            if (grateMat == null)
            {
                grateMat = new Material(Resources.Load<Shader>("BusLeaves")) { mainTexture = MeshTools.MakeTex(64, 64, (u, v) => { bool rim = u < 0.1f || u > 0.9f || v < 0.06f || v > 0.94f || Mathf.Abs(v - 0.5f) < 0.03f; return rim || Mathf.Repeat(u * 7f, 1f) < 0.45f ? new Color(0.27f, 0.26f, 0.25f, 1) : new Color(0.015f, 0.015f, 0.015f, 1); }, false) };
                holeMat = new Material(Resources.Load<Shader>("BusLeaves")) { mainTexture = MeshTools.MakeTex(128, 128, (u, v) =>
                {
                    float x = u * 2 - 1, y = v * 2 - 1, d = Mathf.Sqrt(x * x + y * y); if (d > 0.98f) return new Color(0.2f, 0.2f, 0.2f, 0);
                    if (d > 0.90f) return new Color(0.36f, 0.35f, 0.34f, 1); if (d > 0.86f) return new Color(0.03f, 0.03f, 0.03f, 1);
                    bool g = Mathf.Repeat(u * 9f + ((int)(v * 18f) & 1) * 0.5f, 1f) < 0.22f || Mathf.Repeat(v * 18f, 1f) < 0.2f; float k = g ? 0.16f : 0.27f; return new Color(k, k * 0.97f, k * 0.93f, 1);
                }, false) };
                bladeMat = new Material(Resources.Load<Shader>("BusLeaves")) { mainTexture = MeshTools.MakeTex(128, 64, (u, v) =>
                {
                    for (int i = 0; i < 17; i++)
                    {
                        float b = (i + 0.5f) / 17f + (MeshTools.Hash(i, 1, 5) - 0.5f) * 0.03f, lean = (MeshTools.Hash(i, 2, 5) - 0.5f) * 0.22f, h = 0.5f + 0.48f * MeshTools.Hash(i, 3, 5); if (v > h) continue;
                        float t = v / h, c = b + lean * t * t; if (Mathf.Abs(u - c) < 0.021f * (1f - t * 0.85f)) { float s = 0.55f + 0.5f * t + 0.15f * MeshTools.Hash(i, 4, 5); return new Color(0.36f * s, 0.46f * s, 0.19f * s, 1f); }
                    }
                    return new Color(0.34f, 0.43f, 0.18f, 0);
                }, false) }; bladeMat.SetFloat("_Cutoff", 0.35f);
            }
            var g0 = new MeshB(); var full = new Rect(0, 0, 1, 1); var outer = C.Pavement.Poly; float sg = Geo.SignedArea(outer) > 0 ? 1f : -1f, next = 5f, acc = 0f;
            for (int i = 0; i < outer.Count; i++)
            {
                Vector2 p = outer[i], q = outer[(i + 1) % outer.Count], d = (q - p).normalized, n = new Vector2(-d.y, d.x) * sg; float len = (q - p).magnitude;
                for (; next < acc + len; next += 13f)
                {
                    Vector2 c = p + d * (next - acc) + n * 0.125f; if (C.Height(c + n) > 0.01f) continue;
                    Vector2 a = d * 0.28f, b = n * 0.11f; if (Geo.Cross(a, b) < 0f) b = -b;
                    g0.Quad(Geo.To3(c - a - b, 0.009f), Geo.To3(c + a - b, 0.009f), Geo.To3(c + a + b, 0.009f), Geo.To3(c - a + b, 0.009f), full, Vector3.up);
                }
                acc += len;
            }
            Put(g0, "Grates", grateMat, false);
            var h0 = new MeshB();
            foreach (var l in C.Legs) for (float s = 17f; s < l.Length - 5f; s += 47f)
            {
                int i = Mathf.Clamp((int)(s / l.Length * (l.P.Count - 2)), 1, l.P.Count - 2); Vector2 d = (l.P[i + 1] - l.P[i]).normalized, c = l.P[i] + new Vector2(d.y, -d.x) * 0.25f; if (C.Height(c) > 0.005f) continue;
                h0.Quad(Geo.To3(c + V(-0.36f, -0.36f), 0.008f), Geo.To3(c + V(0.36f, -0.36f), 0.008f), Geo.To3(c + V(0.36f, 0.36f), 0.008f), Geo.To3(c + V(-0.36f, 0.36f), 0.008f), full, Vector3.up);
            }
            Put(h0, "Manholes", holeMat, false);
            // 풀: 화단 안과 바깥쪽 잔디의 연석 근처
            foreach (var isl in lawns)
            {
                var gr = new MeshB(); var bb = isl.Bounds; int cnt = Mathf.Min(5200, (int)(bb.width * bb.height * 6f));
                for (int i = 0; i < cnt; i++) { var p = V(Mathf.Lerp(bb.xMin, bb.xMax, (float)rnd.NextDouble()), Mathf.Lerp(bb.yMin, bb.yMax, (float)rnd.NextDouble())); if (isl.Contains(p)) Tuft(gr, p, CurbH + 0.02f); }
                if (gr.V.Count > 0) Put(gr, "Grass", bladeMat, false);
            }
            var og = new MeshB();
            for (int i = 0; i < outer.Count; i++)
            {
                Vector2 p = outer[i], q = outer[(i + 1) % outer.Count], d = (q - p).normalized, n = new Vector2(d.y, -d.x) * sg; float len = (q - p).magnitude;
                for (int k = 0; k < len * 9f; k++) { Vector2 c = p + d * (len * (float)rnd.NextDouble()) + n * (0.22f + 2.6f * Mathf.Pow((float)rnd.NextDouble(), 1.6f)); if (!C.Pavement.Contains(c) && !Paved(c)) Tuft(og, c, -0.08f); }
            }
            Put(og, "GrassOut", bladeMat, false);
        }

        readonly List<Area> lawns = new List<Area>(); readonly List<Rect> pavedRects = new List<Rect>();
        bool Paved(Vector2 c) { foreach (var r in pavedRects) if (r.Contains(c)) return true; return false; }
        /// <summary>바깥쪽 포장면(주차장·통행로).</summary>
        void Deck(float x, float y, float w, float h, float z) { MeshKit.AddRect(deck, new Frame(V(x, y), N), 0, w, 0, h, Flat, z); pavedRects.Add(new Rect(x, y, w, h)); }

        void Tuft(MeshB b, Vector2 p, float y)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI, w = 0.16f + (float)rnd.NextDouble() * 0.12f, h = 0.09f + (float)rnd.NextDouble() * 0.10f; Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * w, c = Geo.To3(p, y), t = new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * 0.08f + Vector3.up * h;
            b.Quad(c - d, c + d, c + d + t, c - d + t, new Rect(0, 0, 1, 1), Vector3.up);
        }
    }
}
