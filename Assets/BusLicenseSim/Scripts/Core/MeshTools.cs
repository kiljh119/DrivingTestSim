using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusSim
{
    /// <summary>절차적 텍스처와 둥근 형상(둥근 상자, 회전체, 고리, 나무 잎 덩어리) 생성.</summary>
    public static class MeshTools
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        // ── 텍스처 ──
        public static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>이음매 없이 반복되는 값 노이즈(0..1).</summary>
        public static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int xa = ((x0 % period) + period) % period, ya = ((y0 % period) + period) % period;
            int xb = (xa + 1) % period, yb = (ya + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx), Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx), fy);
        }

        public static Texture2D MakeTex(int w, int h, Func<float, float, Color> f, bool repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var px = new Color[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h); });
            t.SetPixels(px);
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 9;
            t.Apply(true);
            return t;
        }

        public static Material Textured(Texture2D t, float smooth)
        {
            var m = new Material(MeshKit.Lit(Color.white, smooth));
            m.mainTexture = t;
            return m;
        }

        /// <summary>지면 재질. 셰이더 UV = 월드 좌표 / 12m.</summary>
        public static Material Surface(string kind)
        {
            Material m;
            if (mats.TryGetValue(kind, out m) && m != null) return m;
            Func<float, float, Color> f;
            float smooth = 0.08f;
            switch (kind)
            {
                case "asphalt":
                    f = (u, v) =>
                    {
                        float big = Noise(u, v, 4, 1) * 0.6f + Noise(u, v, 9, 2) * 0.4f;
                        float grain = Noise(u, v, 512, 3) * 0.55f + Hash((int)(u * 1024), (int)(v * 1024), 5) * 0.45f, mid = Noise(u, v, 64, 4);
                        float g = 0.255f + (big - 0.5f) * 0.07f + (grain - 0.5f) * 0.20f + (mid - 0.5f) * 0.035f;
                        return new Color(g, g * 1.01f, g * 1.04f);
                    };
                    break;
                case "concrete":
                    f = (u, v) =>
                    {
                        float big = Noise(u, v, 5, 11) * 0.5f + Noise(u, v, 13, 12) * 0.5f;
                        float g = 0.57f + (big - 0.5f) * 0.16f + (Noise(u, v, 200, 13) - 0.5f) * 0.05f + (Hash((int)(u * 1024), (int)(v * 1024), 15) - 0.5f) * 0.08f;
                        return new Color(g, g * 0.985f, g * 0.95f);
                    };
                    break;
                case "curb":
                    f = (u, v) => { float g = 0.66f + (Noise(u, v, 128, 21) - 0.5f) * 0.12f; return new Color(g, g, g * 0.97f); };
                    break;
                case "forest": // 멀리서 본 숲: 나무 하나하나의 둥근 머리
                    f = (u, v) =>
                    {
                        float d0 = 9f, id = 0f; float x = u * 22f, y = v * 22f; int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
                        for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                        {
                            int a = (cx + i + 22) % 22, b = (cy + j + 22) % 22; float px = cx + i + 0.2f + 0.6f * Hash(a, b, 41), py = cy + j + 0.2f + 0.6f * Hash(a, b, 42), d = (px - x) * (px - x) + (py - y) * (py - y);
                            if (d < d0) { d0 = d; id = Hash(a, b, 43); }
                        }
                        float s = Mathf.Clamp01(1.12f - d0 * 1.25f) * (0.80f + 0.40f * Noise(u, v, 200, 44));
                        return Color.Lerp(new Color(0.15f, 0.24f, 0.10f), new Color(0.30f, 0.36f, 0.15f), id) * s;
                    };
                    smooth = 0.0f;
                    break;
                default: // grass
                    f = (u, v) =>
                    {
                        float big = Noise(u, v, 5, 31) * 0.55f + Noise(u, v, 14, 32) * 0.45f;
                        float blade = Noise(u, v, 512, 33) * 0.5f + Noise(u, v, 170, 34) * 0.25f + Hash((int)(u * 1024), (int)(v * 1024), 35) * 0.25f;
                        Color a = Color.Lerp(new Color(0.19f, 0.31f, 0.10f), new Color(0.38f, 0.43f, 0.18f), Mathf.SmoothStep(0.25f, 0.85f, big));
                        return a * (0.62f + blade * 0.72f);
                    };
                    smooth = 0.02f;
                    break;
            }
            Globals(); bool asp = kind == "asphalt", con = kind == "concrete";
            // 사진 텍스처(Poly Haven, CC0)가 있으면 그것을 쓴다. 크기는 사진이 실제로 덮는 넓이(m)
            string photo = null; float photoSize = 0f;
            switch (kind) { case "asphalt": photo = "asphalt_04"; photoSize = 4.04f; break; case "concrete": photo = "concrete_floor_02"; photoSize = 2f; break; case "curb": photo = "concrete_wall_008"; photoSize = 2.71f; break; case "grass": photo = "grass_ground"; photoSize = 2.51f; break; }
            var ptex = photo != null ? Resources.Load<Texture2D>("Tex/" + photo) : null;
            if (ptex != null)
            {
                ptex.anisoLevel = 8; ptex.wrapMode = TextureWrapMode.Repeat;
                m = new Material(Resources.Load<Shader>("BusGround")) { mainTexture = ptex };
                m.SetFloat("_Size", photoSize); m.SetFloat("_Mix", 0.3f); m.SetFloat("_Macro", kind == "grass" ? 0.45f : 0.18f);
                m.SetFloat("_Road", asp ? 1f : con ? 0.8f : 0f); m.SetFloat("_Patch", asp ? 0.7f : 0f); m.SetFloat("_Smooth", smooth);
                m.SetColor("_Tint", asp ? new Color(0.60f, 0.61f, 0.63f) : kind == "grass" ? new Color(0.80f, 0.92f, 0.70f) : kind == "curb" ? new Color(0.92f, 0.92f, 0.92f) : Color.white); // 사진이 실제 한낮 아스팔트보다 밝다
                mats[kind] = m; return m;
            }
            m = new Material(Resources.Load<Shader>("BusGround")) { mainTexture = MakeTex(1024, 1024, f, true) };
            m.SetFloat("_Size", kind == "forest" ? 95f : 12f); m.SetFloat("_Macro", kind == "curb" ? 0.22f : asp ? 0.20f : con ? 0.24f : 0.5f);
            m.SetFloat("_Road", asp ? 1f : con ? 0.8f : 0f); m.SetFloat("_Patch", asp ? 1f : con ? 0.45f : 0f); m.SetFloat("_Smooth", smooth);
            mats[kind] = m;
            return m;
        }

        static Texture2D noiseTex;
        /// <summary>땅·도료·하늘 셰이더가 함께 쓰는 노이즈. R·G = 얼룩, B = 갈라진 금, A = 잔 알갱이.</summary>
        public static void Globals()
        {
            if (noiseTex == null)
            {
                System.Func<float, float, int, int, float> fbm = (u, v, p, s) => Noise(u, v, p, s) * 0.5f + Noise(u, v, p * 2, s + 1) * 0.27f + Noise(u, v, p * 5, s + 2) * 0.15f + Noise(u, v, p * 11, s + 3) * 0.08f;
                noiseTex = MakeTex(1024, 1024, (u, v) =>
                {
                    float wx = u * 7f + (fbm(u, v, 12, 71) - 0.5f) * 0.9f, wy = v * 7f + (fbm(u, v, 12, 81) - 0.5f) * 0.9f, d1 = 9f, d2 = 9f; int cx = Mathf.FloorToInt(wx), cy = Mathf.FloorToInt(wy);
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    {
                        int a = (cx + i + 7) % 7, b = (cy + j + 7) % 7; float dx = cx + i + Hash(a, b, 91) - wx, dy = cy + j + Hash(a, b, 92) - wy, d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                    }
                    return new Color(fbm(u, v, 5, 61), fbm(u, v, 9, 65), Mathf.Clamp01(1f - (d2 - d1) / 0.022f), Noise(u, v, 256, 69) * 0.6f + Hash((int)(u * 1024), (int)(v * 1024), 70) * 0.4f);
                }, true);
            }
            Shader.SetGlobalTexture("_BusNoise", noiseTex);
        }

        /// <summary>노면 표시 도료.</summary>
        public static Material RoadPaint(Color c, float wear)
        {
            Globals(); var m = new Material(Resources.Load<Shader>("BusRoadPaint")); m.SetColor("_Color", c); m.SetFloat("_Wear", wear); return m;
        }

        // ── 형상 ──
        public static GameObject Obj(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Mesh Grid(int nu, int nv, Func<int, int, Vector3> pos, Func<int, int, Vector3> nrm)
        {
            var V = new List<Vector3>(); var N = new List<Vector3>(); var T = new List<int>();
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { V.Add(pos(i, j)); N.Add(nrm(i, j)); }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * (nu + 1) + i, b = a + 1, c = a + nu + 2, d = a + nu + 1;
                    Tri(V, N, T, a, b, c); Tri(V, N, T, a, c, d);
                }
            var m = new Mesh();
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V); m.SetNormals(N); m.SetTriangles(T, 0); m.RecalculateBounds();
            return m;
        }

        // 법선 방향이 앞면이 되도록 감김 순서를 맞춘다.
        static void Tri(List<Vector3> V, List<Vector3> N, List<int> T, int a, int b, int c)
        {
            Vector3 g = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (g.sqrMagnitude < 1e-14f) return;
            T.Add(a);
            if (Vector3.Dot(g, N[a] + N[b] + N[c]) >= 0) { T.Add(b); T.Add(c); } else { T.Add(c); T.Add(b); }
        }

        public static Mesh RoundBox(Vector3 size, float r)
        {
            Vector3 h = size * 0.5f;
            r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
            const int nu = 24, nv = 14;
            Func<int, int, Vector3> n = (i, j) =>
            {
                // 모서리 사이(평평한 면) 구간이 정확히 나뉘도록 각 사분면을 나눠 표본화
                int q = i / 6; float f = (i % 6) / 5f; if (i == nu) { q = 0; f = 0f; } // 처음으로 돌아와 마지막 면을 닫는다
                float a = (q + Mathf.Min(1f, f) * 0.998f + 0.001f) * Mathf.PI * 0.5f;
                int hv = j / 7; if (j == nv) hv = 1; float g = j == nv ? 1f : (j % 7) / 6f;
                float b = (-1f + hv + g * 0.998f + 0.001f) * Mathf.PI * 0.5f;
                return new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
            };
            var m = Grid(nu, nv, (i, j) =>
            {
                Vector3 d = n(i, j);
                return d * r + new Vector3(Mathf.Sign(d.x) * (h.x - r), Mathf.Sign(d.y) * (h.y - r), Mathf.Sign(d.z) * (h.z - r));
            }, n);
            // 윗면·아랫면의 평평한 가운데 부분
            var V = new List<Vector3>(m.vertices); var N = new List<Vector3>(m.normals); var T = new List<int>(m.triangles);
            foreach (float s in new[] { 1f, -1f })
            {
                int k = V.Count; float x = h.x - r, z = h.z - r;
                foreach (var c in new[] { new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(x, 0, z), new Vector3(-x, 0, z) }) { V.Add(c + Vector3.up * h.y * s); N.Add(Vector3.up * s); }
                Tri(V, N, T, k, k + 1, k + 2); Tri(V, N, T, k, k + 2, k + 3);
            }
            m.Clear(); m.SetVertices(V); m.SetNormals(N); m.SetTriangles(T, 0); m.RecalculateBounds();
            return m;
        }

        public static GameObject Box(Transform p, Vector3 pos, Vector3 size, float r, Material m) { return Box(p, pos, size, r, m, Quaternion.identity); }
        public static GameObject Box(Transform p, Vector3 pos, Vector3 size, float r, Material m, Quaternion q) { return Obj("Box", p, RoundBox(size, r), m, pos, q); }

        /// <summary>X축을 중심으로 profile(x=축 방향, y=반지름)을 돌린 회전체.</summary>
        public static Mesh Lathe(Vector2[] prof, int seg)
        {
            var pts = new List<Vector2>(); var nr = new List<Vector2>();
            for (int i = 0; i < prof.Length - 1; i++)
            {
                Vector2 d = (prof[i + 1] - prof[i]).normalized, nn = new Vector2(-d.y, d.x);
                pts.Add(prof[i]); nr.Add(nn); pts.Add(prof[i + 1]); nr.Add(nn);
            }
            return Grid(seg, pts.Count - 1, (i, j) =>
            {
                float a = i * Mathf.PI * 2f / seg;
                return new Vector3(pts[j].x, pts[j].y * Mathf.Cos(a), pts[j].y * Mathf.Sin(a));
            }, (i, j) =>
            {
                float a = i * Mathf.PI * 2f / seg;
                return new Vector3(nr[j].x, nr[j].y * Mathf.Cos(a), nr[j].y * Mathf.Sin(a));
            });
        }

        public static Mesh Torus(float R, float r)
        {
            return Grid(48, 12, (i, j) =>
            {
                float a = i * Mathf.PI * 2f / 48, b = j * Mathf.PI * 2f / 12;
                return new Vector3((R + r * Mathf.Cos(b)) * Mathf.Cos(a), r * Mathf.Sin(b), (R + r * Mathf.Cos(b)) * Mathf.Sin(a));
            }, (i, j) =>
            {
                float a = i * Mathf.PI * 2f / 48, b = j * Mathf.PI * 2f / 12;
                return new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
            });
        }

        /// <summary>점들을 부드럽게 잇는 둥근 관. 양 끝은 막는다.</summary>
        public static Mesh Tube(Vector3[] p, float r, int seg)
        {
            var c = new List<Vector3>(); const int sub = 6;
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], d = p[i + 1], e = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub, t2 = t * t, t3 = t2 * t;
                    c.Add(0.5f * (2f * b + (d - a) * t + (2f * a - 5f * b + 4f * d - e) * t2 + (3f * b - a - 3f * d + e) * t3));
                }
            }
            c.Add(p[p.Length - 1]); int n = c.Count;
            var q = new Quaternion[n]; Vector3 up = Mathf.Abs((c[1] - c[0]).normalized.y) > 0.9f ? Vector3.right : Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 f = (c[Mathf.Min(n - 1, i + 1)] - c[Mathf.Max(0, i - 1)]).normalized;
                q[i] = Quaternion.LookRotation(f, up); up = q[i] * Vector3.up; // 비틀리지 않게 앞 단면의 위쪽을 이어 쓴다
            }
            return Grid(seg, n + 1, (i, j) =>
            {
                int k = Mathf.Clamp(j - 1, 0, n - 1); float a = i * Mathf.PI * 2f / seg, w = j == 0 || j == n + 1 ? 0f : r;
                return c[k] + q[k] * new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, 0);
            }, (i, j) =>
            {
                int k = Mathf.Clamp(j - 1, 0, n - 1); float a = i * Mathf.PI * 2f / seg;
                if (j == 0) return q[0] * Vector3.back; if (j == n + 1) return q[n - 1] * Vector3.forward;
                return q[k] * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            });
        }

        /// <summary>움직이지 않는 조각들을 재질별로 한 메시로 합친다. skip 이 참인 가지는 건드리지 않는다.</summary>
        public static void Merge(Transform root, Func<Transform, bool> skip)
        {
            var groups = new Dictionary<string, List<MeshRenderer>>();
            var stack = new Stack<Transform>(); stack.Push(root);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                if (t != root && skip(t)) continue;
                foreach (Transform ch in t) stack.Push(ch);
                var r = t.GetComponent<MeshRenderer>(); var f = t.GetComponent<MeshFilter>();
                if (r == null || f == null || f.sharedMesh == null || r.sharedMaterial == null) continue;
                string key = r.sharedMaterial.GetHashCode() + "|" + r.shadowCastingMode; List<MeshRenderer> l;
                if (!groups.TryGetValue(key, out l)) groups[key] = l = new List<MeshRenderer>();
                l.Add(r);
            }
            foreach (var l in groups.Values)
            {
                if (l.Count < 2) continue;
                var ci = new CombineInstance[l.Count];
                for (int i = 0; i < l.Count; i++) ci[i] = new CombineInstance { mesh = l[i].GetComponent<MeshFilter>().sharedMesh, transform = root.worldToLocalMatrix * l[i].transform.localToWorldMatrix };
                var m = new Mesh { indexFormat = IndexFormat.UInt32, name = "Merged" }; m.CombineMeshes(ci, true, true); m.RecalculateBounds();
                Obj("Merged", root, m, l[0].sharedMaterial, Vector3.zero, Quaternion.identity).GetComponent<MeshRenderer>().shadowCastingMode = l[0].shadowCastingMode;
                foreach (var r in l) { UnityEngine.Object.Destroy(r); }
            }
        }

        /// <summary>잎 무늬 카드를 흩뿌린 잎 덩어리. lobes: xyz=중심, w=반지름.</summary>
        public static Mesh LeafCloud(Vector4[] lobes, int count, float card, float flatten, int seed)
        {
            var rnd = new System.Random(seed);
            Func<float> R = () => (float)rnd.NextDouble();
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>();
            for (int i = 0; i < count; i++)
            {
                var l = lobes[i % lobes.Length];
                Vector3 d = new Vector3(R() * 2 - 1, R() * 2 - 1, R() * 2 - 1);
                if (d.sqrMagnitude < 0.01f || d.sqrMagnitude > 1f) { i--; continue; }
                d.Normalize();
                Vector3 c = new Vector3(l.x, l.y, l.z) + Vector3.Scale(d, new Vector3(1f, flatten, 1f)) * l.w * (0.62f + 0.38f * R());
                Quaternion q = Quaternion.Slerp(Quaternion.LookRotation(d), Quaternion.Euler(R() * 360f, R() * 360f, R() * 360f), 0.45f) * Quaternion.Euler(0, 0, R() * 360f);
                float s = card * (0.7f + 0.6f * R());
                Vector3 n = (d + Vector3.up * 0.35f).normalized;
                int k = V.Count;
                V.Add(c + q * new Vector3(-s, -s, 0)); V.Add(c + q * new Vector3(s, -s, 0)); V.Add(c + q * new Vector3(s, s, 0)); V.Add(c + q * new Vector3(-s, s, 0));
                U.Add(new Vector2(0, 0)); U.Add(new Vector2(1, 0)); U.Add(new Vector2(1, 1)); U.Add(new Vector2(0, 1));
                for (int j = 0; j < 4; j++) N.Add(n);
                T.Add(k); T.Add(k + 1); T.Add(k + 2); T.Add(k); T.Add(k + 2); T.Add(k + 3);
            }
            var m = new Mesh(); m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateBounds();
            return m;
        }

        static Texture2D leafTex;
        public static Material Leaves(Color tint)
        {
            if (leafTex == null)
            {
                var rnd = new System.Random(5); const int n = 95;
                var L = new Vector4[n]; var sh = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rnd.NextDouble()) * 0.40f;
                    L[i] = new Vector4(0.5f + Mathf.Cos(a) * d, 0.5f + Mathf.Sin(a) * d, (float)rnd.NextDouble() * Mathf.PI, 0.05f + (float)rnd.NextDouble() * 0.03f);
                    sh[i] = 0.55f + (float)rnd.NextDouble() * 0.6f;
                }
                leafTex = MakeTex(256, 256, (u, v) =>
                {
                    for (int i = n - 1; i >= 0; i--)
                    {
                        float dx = u - L[i].x, dy = v - L[i].y, c = Mathf.Cos(L[i].z), s = Mathf.Sin(L[i].z);
                        float p = (dx * c + dy * s) / L[i].w, q = (-dx * s + dy * c) / (L[i].w * 0.48f);
                        if (p * p + q * q < 1f) { float g = sh[i] * (Mathf.Abs(q) < 0.08f ? 1.15f : 1f); return new Color(g, g, g * 0.9f, 1f); }
                    }
                    return new Color(0.6f, 0.6f, 0.5f, 0f);
                }, false);
            }
            var shd = Resources.Load<Shader>("BusLeaves");
            if (shd == null || MeshKit.IsSRP) return MeshKit.Lit(tint, 0f);
            var m = new Material(shd); m.mainTexture = leafTex; m.SetColor("_Color", tint);
            return m;
        }
    }
}