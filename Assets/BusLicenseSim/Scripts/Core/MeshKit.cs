using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusSim
{
    /// <summary>머티리얼·메시를 코드로 만드는 도구. 별도 에셋 없이 Built-in / URP 모두에서 동작.</summary>
    public static class MeshKit
    {
        public static Font Font;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static bool IsSRP { get { return GraphicsSettings.currentRenderPipeline != null; } }

        public static Material Lit(Color c) { return Lit(c, 0.15f); }

        public static Material Lit(Color c, float smooth)
        {
            string key = "L" + c + smooth;
            Material m;
            if (cache.TryGetValue(key, out m)) return m;
            Shader sh = IsSRP ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            m = new Material(sh);
            SetColor(m, c);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            cache[key] = m;
            return m;
        }

        public static Material Unlit(Color c)
        {
            string key = "U" + c;
            Material m;
            if (cache.TryGetValue(key, out m)) return m;
            Shader sh = IsSRP ? Shader.Find("Universal Render Pipeline/Unlit") : Shader.Find("Unlit/Color");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            m = new Material(sh);
            SetColor(m, c);
            cache[key] = m;
            return m;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(t);
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            return Prim(t, parent, localPos, scale, mat, Quaternion.identity);
        }

        public static TextMesh Text(Transform parent, string text, Vector3 pos, Quaternion rot, float height, Color color)
        {
            var go = new GameObject("Text_" + text);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = height / 6.4f;
            tm.color = color;
            if (Font != null)
            {
                tm.font = Font;
                go.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
            }
            return tm;
        }

        static Material textMat;
        static Material TextMat()
        {
            if (textMat != null) return textMat;
            var sh = Resources.Load<Shader>("BusText");
            if (sh == null) return Font.material;
            textMat = new Material(sh);
            textMat.mainTexture = Font.material.mainTexture;
            Font.textureRebuilt += f => { if (textMat != null && f == Font) textMat.mainTexture = f.material.mainTexture; };
            return textMat;
        }

        /// <summary>다각형(시계/반시계 무관) 안쪽으로 두께 w, 높이 h 의 연석을 세운다.</summary>
        public static void AddCurb(Batch b, List<Vector2> poly, float w, float h, bool inward)
        {
            float sg = (Geo.SignedArea(poly) > 0 ? 1f : -1f) * (inward ? 1f : -1f);
            var inner = Offset(poly, w * sg);
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                int a0 = b.Add(Geo.To3(poly[i], -0.02f)), a1 = b.Add(Geo.To3(poly[k], -0.02f));
                int b0 = b.Add(Geo.To3(poly[i], h)), b1 = b.Add(Geo.To3(poly[k], h));
                b.TwoSided(a0, a1, b1); b.TwoSided(a0, b1, b0);
                int c0 = b.Add(Geo.To3(poly[i], h)), c1 = b.Add(Geo.To3(poly[k], h));
                int d0 = b.Add(Geo.To3(inner[i], h)), d1 = b.Add(Geo.To3(inner[k], h));
                b.TriUp(c0, c1, d1); b.TriUp(c0, d1, d0);
            }
        }

        /// <summary>닫힌 다각형을 왼쪽(반시계면 안쪽)으로 d 만큼 옮긴다.</summary>
        public static List<Vector2> Offset(List<Vector2> p, float d)
        {
            var r = new List<Vector2>(); int n = p.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 e0 = (p[i] - p[(i + n - 1) % n]).normalized, e1 = (p[(i + 1) % n] - p[i]).normalized;
                Vector2 n0 = new Vector2(-e0.y, e0.x), n1 = new Vector2(-e1.y, e1.x), m = (n0 + n1).normalized;
                r.Add(p[i] + m * (d / Mathf.Max(0.5f, Vector2.Dot(m, n1))));
            }
            return r;
        }

        /// <summary>정점/삼각형을 모아 한 번에 메시로 만드는 묶음.</summary>
        public class Batch
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<int> T = new List<int>();
            public Material Mat;
            public bool CastShadows;

            public Batch(Material m) { Mat = m; }

            public int Add(Vector3 v) { V.Add(v); return V.Count - 1; }

            /// <summary>위에서 보이도록(법선 +Y) 감김 순서를 자동으로 맞춘다.</summary>
            public void TriUp(int a, int b, int c)
            {
                Vector3 p0 = V[a], p1 = V[b], p2 = V[c];
                float cross = (p1.x - p0.x) * (p2.z - p0.z) - (p1.z - p0.z) * (p2.x - p0.x);
                if (cross > 0) { T.Add(a); T.Add(c); T.Add(b); }
                else { T.Add(a); T.Add(b); T.Add(c); }
            }

            public void TwoSided(int a, int b, int c)
            {
                // 뒷면은 정점을 따로 써야 법선이 상쇄되어 검게 나오지 않는다
                T.Add(a); T.Add(b); T.Add(c);
                int a2 = Add(V[a]), b2 = Add(V[b]), c2 = Add(V[c]);
                T.Add(a2); T.Add(c2); T.Add(b2);
            }

            public GameObject Build(string name, Transform parent)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                if (V.Count == 0) return go;
                var mesh = new Mesh();
                mesh.name = name;
                if (V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(V);
                var uv = new List<Vector2>(V.Count);
                for (int i = 0; i < V.Count; i++) uv.Add(new Vector2(V[i].x, V[i].z) / 12f); // 지면 텍스처: 12m 반복
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(T, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat;
                mr.shadowCastingMode = CastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }
        }

        /// <summary>왼쪽/오른쪽 경계선(같은 개수)으로 띠 모양 면을 만든다. skirt=true면 높은 부분 옆면을 바닥까지 내린다.</summary>
        public static void AddStrip(Batch b, List<Vector2> left, List<Vector2> right, Func<Vector2, float> h, float yOff, bool skirt)
        {
            int n = Mathf.Min(left.Count, right.Count);
            int baseL = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                b.Add(Geo.To3(left[i], h(left[i]) + yOff));
                b.Add(Geo.To3(right[i], h(right[i]) + yOff));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int l0 = baseL + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                b.TriUp(l0, r0, r1);
                b.TriUp(l0, r1, l1);
            }
            if (!skirt) return;
            AddSkirt(b, left, h, yOff);
            AddSkirt(b, right, h, yOff);
        }

        static void AddSkirt(Batch b, List<Vector2> edge, Func<Vector2, float> h, float yOff)
        {
            for (int i = 0; i < edge.Count - 1; i++)
            {
                float h0 = h(edge[i]), h1 = h(edge[i + 1]);
                if (h0 < 0.01f && h1 < 0.01f) continue;
                int a = b.Add(Geo.To3(edge[i], h0 + yOff));
                int c = b.Add(Geo.To3(edge[i + 1], h1 + yOff));
                int d = b.Add(Geo.To3(edge[i + 1], -0.05f));
                int e = b.Add(Geo.To3(edge[i], -0.05f));
                b.TwoSided(a, c, d);
                b.TwoSided(a, d, e);
            }
        }

        public static void AddPolygon(Batch b, List<Vector2> poly, Func<Vector2, float> h, float yOff)
        {
            var clean = Geo.RemoveDuplicates(poly, true);
            var tris = Geo.Triangulate(clean);
            int baseI = b.V.Count;
            foreach (var p in clean) b.Add(Geo.To3(p, h(p) + yOff));
            for (int i = 0; i < tris.Count; i += 3)
                b.TriUp(baseI + tris[i], baseI + tris[i + 1], baseI + tris[i + 2]);
        }

        /// <summary>노면 표시선(폭 width)을 꺾인선을 따라 그린다.</summary>
        public static void AddLine(Batch b, List<Vector2> ptsIn, float width, Func<Vector2, float> h, float yOff)
        {
            var pts = Geo.Resample(Geo.RemoveDuplicates(ptsIn, false), 0.5f);
            int n = pts.Count;
            if (n < 2) return;
            float hw = width * 0.5f;
            int baseI = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 dirPrev = i > 0 ? (pts[i] - pts[i - 1]).normalized : (pts[1] - pts[0]).normalized;
                Vector2 dirNext = i < n - 1 ? (pts[i + 1] - pts[i]).normalized : dirPrev;
                Vector2 t = (dirPrev + dirNext);
                if (t.sqrMagnitude < 1e-6f) t = dirNext;
                t.Normalize();
                Vector2 nrm = new Vector2(t.y, -t.x);
                Vector2 segN = new Vector2(dirNext.y, -dirNext.x);
                float scale = 1f / Mathf.Max(0.35f, Mathf.Abs(Vector2.Dot(nrm, segN)));
                Vector2 l = pts[i] - nrm * hw * scale;
                Vector2 r = pts[i] + nrm * hw * scale;
                b.Add(Geo.To3(l, h(pts[i]) + yOff));
                b.Add(Geo.To3(r, h(pts[i]) + yOff));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int l0 = baseI + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                b.TriUp(l0, r0, r1);
                b.TriUp(l0, r1, l1);
            }
        }

        /// <summary>지역 좌표계의 직사각형 (x0..x1, y0..y1) 을 칠한다.</summary>
        public static void AddRect(Batch b, Frame f, float x0, float x1, float y0, float y1, Func<Vector2, float> h, float yOff)
        {
            var poly = new List<Vector2> { f.W(x0, y0), f.W(x1, y0), f.W(x1, y1), f.W(x0, y1) };
            int i0 = b.Add(Geo.To3(poly[0], h(poly[0]) + yOff));
            int i1 = b.Add(Geo.To3(poly[1], h(poly[1]) + yOff));
            int i2 = b.Add(Geo.To3(poly[2], h(poly[2]) + yOff));
            int i3 = b.Add(Geo.To3(poly[3], h(poly[3]) + yOff));
            b.TriUp(i0, i1, i2);
            b.TriUp(i0, i2, i3);
        }

        public static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
