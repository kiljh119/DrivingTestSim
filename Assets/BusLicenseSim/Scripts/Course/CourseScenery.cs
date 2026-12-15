using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>표지판·신호등·가드레일과 시험장 주변 풍경.</summary>
    public partial class CourseBuilder
    {
        static Material Steel { get { return MeshKit.Lit(new Color(0.55f, 0.56f, 0.57f), 0.55f); } }

        GameObject Pole(Vector2 p, float h, float r, Material m, string obsName = "기둥")
        {
            if (obsName != null && C != null) C.AddPole(p, Mathf.Max(0.07f, r), obsName);
            return MeshKit.Prim(PrimitiveType.Cylinder, root, Geo.To3(p, h * 0.5f), new Vector3(r * 2, h * 0.5f, r * 2), m);
        }

        void IntersectionFurniture()
        {
            // 신호등: 건너편 오른쪽 기둥 + 가로대, 4색(적·황·좌회전·녹)
            SignalHead(new Frame(V(56.4f, 41.2f), N), 3.6f, 0);
            SignalHead(new Frame(V(50.6f, 29.2f), S), 3.6f, 0);
            SignalHead(new Frame(V(47.8f, 37.3f), Wst), 3.7f, 1);
            SignalHead(new Frame(V(58.2f, 31.2f), E), 3.8f, 1);
            Sign(new Frame(V(52.5f, 47f), S), 3.1f, 0f, "cross", "p_cross"); Sign(new Frame(V(54.1f, 15f), N), 3.3f, 0f, "cross", "p_cross");
            Sign(new Frame(V(36f, 33f), E), 3.1f, 0f, "cross", "p_cross");
            C.Signal.Apply();
        }

        void Rail(Vector2 a, Vector2 b)
        {
            if (C != null) C.AddWall(a, b, 0.09f, "가드레일");
            Vector2 d = (b - a).normalized; float len = (b - a).magnitude;
            Quaternion q = Quaternion.LookRotation(Geo.To3(d, 0));
            var m = MeshKit.Lit(new Color(0.75f, 0.76f, 0.77f), 0.5f);
            foreach (float y in new[] { 0.5f, 0.8f }) MeshKit.Prim(PrimitiveType.Cube, root, Geo.To3((a + b) * 0.5f, y), new Vector3(0.05f, 0.14f, len), m, q);
            for (float s = 0; s <= len + 0.1f; s += 2.5f) Pole(a + d * s, 0.9f, 0.05f, m, null);
        }

        // ───────────────────── 용인 시험장 주변 ─────────────────────
        MeshKit.Batch[] stone; MeshKit.Batch deck;

        void Land()
        {
            stone = new[] { new MeshKit.Batch(MeshKit.Lit(new Color(0.47f, 0.43f, 0.38f), 0.05f)), new MeshKit.Batch(MeshKit.Lit(new Color(0.40f, 0.37f, 0.33f), 0.05f)), new MeshKit.Batch(MeshKit.Lit(new Color(0.53f, 0.49f, 0.43f), 0.05f)), new MeshKit.Batch(MeshKit.Lit(new Color(0.17f, 0.16f, 0.15f), 0.02f)) };
            deck = new MeshKit.Batch(MeshTools.Surface("asphalt"));
            var land = new MeshKit.Batch(MeshTools.Surface("grass"));
            const float big = 900f;
            for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++)
            {
                float s = big * 2f / 12f, x = SiteW * 0.5f - big + i * s, y = SiteH * 0.5f - big + j * s;
                MeshKit.AddRect(land, new Frame(V(x, y), N), 0, s, 0, s, Flat, -0.08f);
            }
            land.Build("Land", root);
        }

        void EndLand()
        {
            foreach (var b in stone) b.Build("StoneWall", root);
            deck.Build("Deck", root);
            Mountains(520f, 62f, 5, new Color(0.30f, 0.38f, 0.36f)); Mountains(760f, 120f, 9, new Color(0.45f, 0.54f, 0.60f));
        }

        /// <summary>용인 시험장을 둘러싼 돌 옹벽. 높이는 h0 에서 h1 로 바뀐다.</summary>
        void StoneWall(Vector2 a, Vector2 b, float h0, float h1)
        {
            C.AddWall(a, b, 0.2f, "옹벽");
            Vector2 d = (b - a).normalized; float len = (b - a).magnitude; const float bw = 0.95f, bh = 0.46f;
            System.Action<MeshKit.Batch, float, float, float, float, float> quad = (m, s0, s1, z0, z1, push) =>
            {
                // 앞뒤 두 면
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 o = new Vector2(d.y, -d.x) * (side * (0.16f + push));
                    int i0 = m.Add(Geo.To3(a + d * s0 + o, z0)), i1 = m.Add(Geo.To3(a + d * s1 + o, z0)), i2 = m.Add(Geo.To3(a + d * s1 + o, z1)), i3 = m.Add(Geo.To3(a + d * s0 + o, z1));
                    m.TwoSided(i0, i1, i2); m.TwoSided(i0, i2, i3);
                }
            };
            for (float s = 0; s < len - 0.01f; s += bw)
            {
                float e = Mathf.Min(len, s + bw), h = Mathf.Lerp(h0, h1, (s + e) * 0.5f / len);
                quad(stone[3], s, e, -0.1f, h, 0f);
                int row = 0;
                for (float z = 0; z < h - 0.1f; z += bh, row++)
                {
                    float sh = (row & 1) == 0 ? 0f : bw * 0.5f;
                    quad(stone[rnd.Next(3)], Mathf.Max(0f, s - sh) + 0.02f, Mathf.Max(0.05f, e - sh) - 0.02f, z + 0.02f, Mathf.Min(h, z + bh) - 0.02f, 0.03f + (float)rnd.NextDouble() * 0.03f);
                }
                MeshTools.Box(root, Geo.To3(a + d * ((s + e) * 0.5f), h + 0.05f), new Vector3(0.5f, 0.12f, e - s), 0.02f, MeshTools.Surface("concrete"), Quaternion.LookRotation(Geo.To3(d, 0)));
            }
        }

        static Material fenceMat;
        /// <summary>초록 철망 울타리.</summary>
        void GreenFence(Vector2 a, Vector2 b, float y0, float h, bool solid)
        {
            if (solid) C.AddWall(a, b, 0.08f, "울타리");
            if (fenceMat == null)
            {
                var tx = MeshTools.MakeTex(128, 128, (u, v) =>
                {
                    float p = Mathf.Repeat(u * 8f, 1f), q = Mathf.Repeat(v * 4f, 1f);
                    bool bar = p < 0.2f || q < 0.1f; return new Color(0.03f, 0.36f, 0.26f, bar ? 1f : 0f);
                }, true);
                fenceMat = new Material(Resources.Load<Shader>("BusLeaves")) { mainTexture = tx }; fenceMat.SetFloat("_Cutoff", 0.4f); fenceMat.SetFloat("_Glow", 0.1f);
            }
            Vector2 d = (b - a).normalized; float len = (b - a).magnitude; Quaternion q0 = Quaternion.LookRotation(new Vector3(d.y, 0, -d.x));
            var post = MeshKit.Lit(new Color(0.03f, 0.30f, 0.22f), 0.35f);
            for (float s = 0; s < len - 0.05f; s += 2f)
            {
                float w = Mathf.Min(2f, len - s);
                MeshKit.Prim(PrimitiveType.Quad, root, Geo.To3(a + d * (s + w * 0.5f), y0 + h * 0.5f), new Vector3(w, h, 1), fenceMat, q0);
                MeshKit.Prim(PrimitiveType.Cube, root, Geo.To3(a + d * s, y0 + h * 0.5f), new Vector3(0.07f, h, 0.07f), post, q0);
            }
            foreach (float y in new[] { 0.04f, h }) MeshKit.Prim(PrimitiveType.Cube, root, Geo.To3((a + b) * 0.5f, y0 + y), new Vector3(len, 0.06f, 0.06f), post, q0);
        }

        /// <summary>굽은 길 바깥의 노랑·검정 폐타이어 방호벽.</summary>
        void Tires(params Vector2[] line)
        {
            var y = MeshKit.Lit(new Color(0.88f, 0.70f, 0.06f), 0.15f); var k = MeshKit.Lit(new Color(0.05f, 0.05f, 0.055f), 0.15f); var m = MeshTools.Torus(0.24f, 0.11f);
            for (int i = 1; i < line.Length; i++) C.AddWall(line[i - 1], line[i], 0.3f, "타이어 방호벽");
            int n = 0; var q = Geo.Resample(new List<Vector2>(line), 0.68f);
            foreach (var p in q)
            {
                for (int r = 0; r < 2; r++) MeshTools.Obj("Tire", root, m, ((n + r) & 1) == 0 ? y : k, Geo.To3(p, 0.36f), Quaternion.LookRotation(Vector3.up) * Quaternion.Euler(0, 90, 0)).transform.localPosition += new Vector3(0, r * 0.62f, 0);
                n++;
            }
        }

        /// <summary>칸칸이 색이 다른 낮은 방호벽.</summary>
        void ColorBarrier(Vector2 a, Vector2 b, Color c0, Color c1, float h, float cell)
        {
            C.AddWall(a, b, 0.2f, "방호벽"); Vector2 d = (b - a).normalized; float len = (b - a).magnitude; Quaternion q = Quaternion.LookRotation(Geo.To3(d, 0));
            var m0 = MeshKit.Lit(c0, 0.3f); var m1 = MeshKit.Lit(c1, 0.3f); int i = 0;
            for (float s = 0; s < len - 0.05f; s += cell, i++)
            {
                float w = Mathf.Min(cell, len - s);
                MeshTools.Box(root, Geo.To3(a + d * (s + w * 0.5f), h * 0.5f), new Vector3(0.32f, h, w - 0.02f), 0.05f, (i & 1) == 0 ? m0 : m1, q);
            }
        }

        /// <summary>골함석 지붕을 얹은 긴 차양.</summary>
        void Canopy(float x0, float x1, float y0, float y1, float h, Color roof)
        {
            var a = MeshKit.Lit(roof, 0.45f); var b = MeshKit.Lit(roof * 0.86f, 0.45f); int i = 0;
            for (float x = x0; x < x1 - 0.1f; x += 0.8f, i++) MeshKit.Prim(PrimitiveType.Cube, root, new Vector3(x + 0.4f, h, (y0 + y1) * 0.5f), new Vector3(0.8f, 0.08f, y1 - y0), (i & 1) == 0 ? a : b, Quaternion.Euler(-4, 0, 0));
            for (float x = x0 + 0.5f; x < x1; x += 6f) { Pole(V(x, y0 + 0.6f), h, 0.08f, Steel); Pole(V(x, y1 - 0.6f), h, 0.08f, Steel); }
        }

        /// <summary>파란 반원 지붕이 있는 보행 통로.</summary>
        void ArchWalk(Vector2 a, Vector2 b)
        {
            Vector2 d = (b - a).normalized, n = new Vector2(d.y, -d.x); float len = (b - a).magnitude;
            var m = new MeshKit.Batch(MeshKit.Lit(new Color(0.16f, 0.50f, 0.72f), 0.6f)) { CastShadows = true }; const int k = 10; const float r = 1.5f;
            for (int i = 0; i < k; i++)
            {
                float u0 = Mathf.PI * i / k, u1 = Mathf.PI * (i + 1) / k;
                int i0 = m.Add(Geo.To3(a + n * (r * Mathf.Cos(u0)), 2.5f + r * 0.8f * Mathf.Sin(u0))), i1 = m.Add(Geo.To3(a + n * (r * Mathf.Cos(u1)), 2.5f + r * 0.8f * Mathf.Sin(u1)));
                int i2 = m.Add(Geo.To3(b + n * (r * Mathf.Cos(u1)), 2.5f + r * 0.8f * Mathf.Sin(u1))), i3 = m.Add(Geo.To3(b + n * (r * Mathf.Cos(u0)), 2.5f + r * 0.8f * Mathf.Sin(u0)));
                m.TwoSided(i0, i1, i2); m.TwoSided(i0, i2, i3);
            }
            m.Build("ArchWalk", root);
            for (float s = 0.3f; s < len; s += 3f) foreach (float side in new[] { -r, r }) Pole(a + d * s + n * side, 2.5f, 0.05f, Steel, "통로 기둥");
        }

        static readonly Color[] CarColors = { new Color(0.9f, 0.9f, 0.9f), new Color(0.12f, 0.12f, 0.13f), new Color(0.5f, 0.52f, 0.55f), new Color(0.35f, 0.08f, 0.08f), new Color(0.15f, 0.22f, 0.4f), new Color(0.95f, 0.95f, 0.93f) };
        void ParkedRow(float x0, float x1, float y, float z) { for (float x = x0; x < x1; x += 2.75f) if (rnd.NextDouble() > 0.25) Car(new Vector3(x, z, y), 0f, CarColors[rnd.Next(CarColors.Length)]); }

        Material[] leafs; Mesh shrubM; Mesh[] crownsM;
        void Greens()
        {
            leafs = new[] { MeshTools.Leaves(new Color(0.20f, 0.31f, 0.10f)), MeshTools.Leaves(new Color(0.36f, 0.19f, 0.11f)), MeshTools.Leaves(new Color(0.33f, 0.38f, 0.13f)) };
            shrubM = MeshTools.LeafCloud(new[] { new Vector4(0, 0, 0, 1f) }, 260, 0.26f, 0.85f, 1);
            crownsM = new Mesh[4];
            for (int k = 0; k < 4; k++)
            {
                var lobes = new Vector4[7];
                for (int q = 0; q < 7; q++)
                {
                    float a = q * 1.05f + k, d = q == 6 ? 0.1f : 1.0f;
                    lobes[q] = new Vector4(Mathf.Cos(a) * d, q == 6 ? 5.1f : 3.3f + (float)rnd.NextDouble() * 1.2f, Mathf.Sin(a) * d, 1.05f + (float)rnd.NextDouble() * 0.35f);
                }
                crownsM[k] = MeshTools.LeafCloud(lobes, 420, 0.42f, 0.85f, 10 + k);
            }
        }
        void Shrub(Vector2 p, float s) { Foliage(shrubM, leafs[rnd.Next(3)], Geo.To3(p, 0.18f + s * 0.45f), new Vector3(s * 1.1f, s * 0.8f, s * 1.1f)); }
        void Grove(int n, float x0, float x1, float y0, float y1, float s0, float s1)
        {
            for (int i = 0; i < n; i++) Tree(V(Mathf.Lerp(x0, x1, (float)rnd.NextDouble()), Mathf.Lerp(y0, y1, (float)rnd.NextDouble())), Mathf.Lerp(s0, s1, (float)rnd.NextDouble()), crownsM, leafs[rnd.Next(6) == 0 ? 1 : rnd.Next(2) * 2]);
        }

        /// <summary>1종 대형 코스: 북쪽 옹벽과 긴 차양, 서쪽·남쪽은 바로 숲, 동쪽은 건물.</summary>
        void YonginLarge()
        {
            Land(); Greens();
            MeshKit.AddRect(deck, new Frame(V(48f, 77.3f), N), 0, 52f, 0, 26f, Flat, -0.03f);
            MeshKit.AddRect(deck, new Frame(V(85.2f, 36f), N), 0, 22f, 0, 42f, Flat, -0.04f);
            StoneWall(V(9f, 77.6f), V(48.5f, 77.4f), 1.9f, 1.5f); Rail(V(49.5f, 77.2f), V(95f, 77.2f));
            Canopy(49f, 97f, 78.2f, 86f, 3.9f, new Color(0.78f, 0.86f, 0.90f)); ParkedRow(52f, 95f, 82f, 0f);
            Building(new Vector3(107f, 0, 66f), new Vector3(16f, 13f, 44f), 4, null); Building(new Vector3(72f, 0, 112f), new Vector3(56f, 14f, 14f), 4, "용인운전면허시험장");
            StoneWall(V(9f, 77.6f), V(5.2f, 61.6f), 1.6f, 1.4f); StoneWall(V(5.2f, 61.6f), V(4.2f, 52.6f), 1.4f, 1.0f); StoneWall(V(4.2f, 52.6f), V(4.6f, 46f), 1.0f, 0.8f);
            Tires(V(10.2f, 76.8f), V(6.4f, 61.4f));
            // 막아 둔 샛길과 남쪽 길의 주황·흰 방호벽
            Color or = new Color(0.90f, 0.33f, 0.06f), wh = new Color(0.88f, 0.88f, 0.86f);
            ColorBarrier(V(5.6f, 41.7f), V(10.7f, 41.7f), or, wh, 0.8f, 1f); ColorBarrier(V(8f, -7.1f), V(76f, -7.1f), or, new Color(0.10f, 0.45f, 0.25f), 0.85f, 1.2f);
            ColorBarrier(V(-2.5f, 0f), V(-2.5f, 32.5f), new Color(0.92f, 0.68f, 0.06f), wh, 0.5f, 0.9f); Tires(V(-2.5f, 34f), V(2.6f, 41.6f)); Rail(V(-3.4f, 34.6f), V(1.7f, 42.2f));
            GreenFence(V(87.3f, -3f), V(87.3f, 34f), 0f, 1.9f, true);
            foreach (var q in new[] { V(26.5f, 60f), V(27.5f, 56f), V(46f, 55f), V(47f, 46.5f), V(80f, 62f), V(55f, 64.6f), V(72.5f, 8.5f), V(33f, 29f), V(45f, 26f), V(22f, 12f) }) Shrub(q, 1.1f);
            for (float x = 33f; x < 45f; x += 1.6f) Shrub(V(x, 29.6f), 0.55f);
            Grove(70, -42f, -4f, -35f, 85f, 1.0f, 1.9f); Grove(22, -9f, 3f, 43f, 84f, 0.9f, 1.4f); Grove(75, -10f, 92f, -45f, -9.5f, 1.0f, 1.9f); Grove(20, 90f, 112f, -30f, 34f, 0.9f, 1.5f); Grove(14, 14f, 46f, 80f, 92f, 0.8f, 1.2f);
            EndLand();
        }

        /// <summary>1·2종 보통 코스: 돌 옹벽 위의 주차장과 길, 서쪽 초록 울타리, 남쪽 관제탑과 파란 통로.</summary>
        void YonginRegular()
        {
            Land(); Greens();
            StoneWall(V(0f, 101.6f), V(52.8f, 101.6f), 2.3f, 2.9f); StoneWall(V(52.8f, 101.6f), V(52.8f, 62f), 2.9f, 1.7f); StoneWall(V(52.8f, 62f), V(52.8f, 20f), 1.7f, 0.5f);
            StoneWall(V(38.1f, 85.4f), V(52.6f, 85.4f), 1.3f, 1.3f); StoneWall(V(38.1f, 85.4f), V(38.1f, 101.3f), 1.3f, 1.3f); // 북동쪽 높은 화단
            MeshKit.AddRect(deck, new Frame(V(38.2f, 85.5f), N), 0, 14.5f, 0, 16f, Flat, 1.28f);
            foreach (float x in new[] { 40f, 43f, 48f }) Car(new Vector3(x, 1.3f, 89f), 0f, CarColors[rnd.Next(CarColors.Length)]);
            MeshKit.AddRect(deck, new Frame(V(-6f, 101.8f), N), 0, 80f, 0, 24f, Flat, 2.3f); ParkedRow(3f, 33f, 108f, 2.35f); ParkedRow(40f, 52f, 108f, 2.35f); ParkedRow(4f, 60f, 118f, 2.35f);
            GreenFence(V(0f, 101.9f), V(52.8f, 101.9f), 2.7f, 1.6f, false); GreenFence(V(53.1f, 101f), V(53.1f, 24f), 2.2f, 1.5f, false);
            GreenFence(V(-0.2f, 9f), V(-0.2f, 93f), 0f, 2.1f, true); Tires(V(0.1f, 94.5f), V(1.6f, 99.2f), V(6f, 101f));
            Building(new Vector3(82f, 0, 62f), new Vector3(26f, 14.5f, 70f), 4, null);
            // 관제탑(흰 건물과 유리 전망층), 파란 통로, 주황·검정 방호벽
            C.AddBoxWalls(V(26f, -6.5f), 9f, 7f, "관제탑");
            var wall = MeshKit.Lit(new Color(0.86f, 0.87f, 0.87f), 0.2f); var glass = MeshKit.Lit(new Color(0.06f, 0.11f, 0.2f), 0.92f); var blue = MeshKit.Lit(new Color(0.10f, 0.20f, 0.42f), 0.5f);
            MeshTools.Box(root, new Vector3(26f, 3.6f, -6.5f), new Vector3(9f, 7.2f, 7f), 0.06f, wall); MeshTools.Box(root, new Vector3(26f, 8.4f, -6.5f), new Vector3(9.6f, 2.4f, 7.6f), 0.08f, glass); MeshTools.Box(root, new Vector3(26f, 9.9f, -6.5f), new Vector3(10.4f, 0.6f, 8.4f), 0.1f, blue);
            foreach (float y in new[] { 1.8f, 5f }) for (float x = 23f; x < 30f; x += 2f) MeshTools.Box(root, new Vector3(x, y, -2.98f), new Vector3(1.2f, 1.3f, 0.08f), 0.02f, glass);
            ArchWalk(V(32.5f, -1.6f), V(52f, -1.6f));
            Color or = new Color(0.90f, 0.40f, 0.12f), bk = new Color(0.06f, 0.06f, 0.06f);
            ColorBarrier(V(6f, 0.9f), V(21f, 0.9f), or, bk, 0.8f, 0.6f); ColorBarrier(V(31f, 0.9f), V(44f, 0.9f), or, bk, 0.8f, 0.6f);
            // 서쪽 길 중앙선의 주황 시선유도봉(부딪혀도 휘는 것이라 구조물로 치지 않는다)
            var om = MeshKit.Lit(new Color(0.95f, 0.30f, 0.04f), 0.3f); var wm = MeshKit.Lit(new Color(0.92f, 0.92f, 0.9f), 0.4f);
            for (float y = 24f; y < 66f; y += 3f) { MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(5f, 0.36f, y), new Vector3(0.08f, 0.36f, 0.08f), om); foreach (float z in new[] { 0.45f, 0.6f }) MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(5f, z, y), new Vector3(0.085f, 0.03f, 0.085f), wm); }
            for (float y = 13f; y < 74f; y += 4.5f) Shrub(V(40.4f + (float)rnd.NextDouble(), y), 0.6f + (float)rnd.NextDouble() * 0.5f);
            foreach (var q in new[] { V(12f, 73.5f), V(16.5f, 73f), V(25.5f, 68.5f), V(12f, 15f), V(23.5f, 15.5f), V(11.5f, 52f), V(25.6f, 52f), V(11.5f, 35f), V(25.6f, 35f) }) Shrub(q, 0.9f);
            Grove(26, -34f, -4f, -10f, 98f, 0.9f, 1.4f); Grove(18, 56f, 66f, -4f, 48f, 0.8f, 1.2f); Grove(34, -30f, 70f, -50f, -16f, 0.9f, 1.5f); Grove(34, -30f, 90f, 132f, 170f, 1.0f, 1.7f);
            EndLand();
        }

        void Foliage(Mesh m, Material mat, Vector3 p, Vector3 s)
        {
            MeshTools.Obj("Foliage", root, m, mat, p, Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0)).transform.localScale = s;
        }

        void Tree(Vector2 p, float s, Mesh[] crowns, Material leaf)
        {
            var bark = MeshKit.Lit(new Color(0.23f, 0.17f, 0.12f), 0.05f);
            bool nearSite = p.x > -15f && p.x < SiteW + 15f && p.y > -15f && p.y < SiteH + 20f;
            Pole(p, 3.6f * s, 0.12f * s, bark, nearSite ? "가로수" : null);
            for (int k = 0; k < 3; k++)
                MeshKit.Prim(PrimitiveType.Cylinder, root, Geo.To3(p, 3.0f * s) + Quaternion.Euler(0, k * 120f, 0) * new Vector3(0.35f, 0f, 0f) * s, new Vector3(0.09f, 0.7f, 0.09f) * s, bark, Quaternion.Euler(0, k * 120f, -32f));
            Foliage(crowns[rnd.Next(crowns.Length)], leaf, Geo.To3(p, 0f), Vector3.one * s);
        }
        void Car(Vector3 p, float yaw, Color c)
        {
            if (C != null) C.AddBoxWalls(new Vector2(p.x, p.z), 1.8f, 4.4f, "주차된 차량");
            var go = new GameObject("Car").transform; go.SetParent(root, false); go.localPosition = p; go.localRotation = Quaternion.Euler(0, yaw, 0);
            var paint = MeshKit.Lit(c, 0.75f); var glass = MeshKit.Lit(new Color(0.05f, 0.07f, 0.09f), 0.95f); var tire = MeshKit.Lit(new Color(0.04f, 0.04f, 0.04f), 0.1f);
            MeshTools.Box(go, new Vector3(0, 0.62f, 0), new Vector3(1.78f, 0.62f, 4.4f), 0.22f, paint);
            MeshTools.Box(go, new Vector3(0, 1.08f, -0.2f), new Vector3(1.5f, 0.66f, 2.3f), 0.3f, glass);
            MeshTools.Box(go, new Vector3(0, 1.36f, -0.25f), new Vector3(1.3f, 0.1f, 1.6f), 0.05f, paint);
            foreach (float x in new[] { -0.8f, 0.8f }) foreach (float z in new[] { -1.35f, 1.35f })
                MeshKit.Prim(PrimitiveType.Cylinder, go, new Vector3(x, 0.32f, z), new Vector3(0.64f, 0.1f, 0.64f), tire, Quaternion.Euler(0, 0, 90));
        }

        void Building(Vector3 c, Vector3 size, int floors, string sign)
        {
            if (C != null) C.AddBoxWalls(new Vector2(c.x, c.z), size.x, size.z, sign ?? "시험장 건물");
            var wall = MeshKit.Lit(new Color(0.80f, 0.79f, 0.75f), 0.15f); var glass = MeshKit.Lit(new Color(0.10f, 0.15f, 0.2f), 0.95f);
            MeshKit.Prim(PrimitiveType.Cube, root, c + Vector3.up * size.y * 0.5f, size, wall);
            MeshKit.Prim(PrimitiveType.Cube, root, c + Vector3.up * (size.y + 0.2f), new Vector3(size.x + 0.6f, 0.5f, size.z + 0.6f), MeshKit.Lit(new Color(0.45f, 0.46f, 0.48f), 0.3f));
            float fh = size.y / floors;
            for (int k = 0; k < floors; k++)
                for (float x = -size.x * 0.5f + 1.6f; x < size.x * 0.5f - 1f; x += 3.1f)
                    MeshKit.Prim(PrimitiveType.Cube, root, c + new Vector3(x + 0.7f, fh * (k + 0.5f), -size.z * 0.5f - 0.01f), new Vector3(2.4f, fh * 0.45f, 0.08f), glass);
            for (int k = 0; k < floors; k++)
                for (float z = -size.z * 0.5f + 1.6f; z < size.z * 0.5f - 1f; z += 3.1f)
                    foreach (float side in new[] { -1f, 1f })
                        MeshKit.Prim(PrimitiveType.Cube, root, c + new Vector3(side * (size.x * 0.5f + 0.01f), fh * (k + 0.5f), z + 0.7f), new Vector3(0.08f, fh * 0.45f, 2.4f), glass);
            if (sign != null) MeshKit.Text(root, sign, c + new Vector3(0, size.y - 0.55f, -size.z * 0.5f - 0.12f), Quaternion.identity, 1.0f, new Color(0.08f, 0.25f, 0.5f));
        }

        void Mountains(float dist, float height, int seed, Color col)
        {
            var b = new MeshKit.Batch(MeshKit.Unlit(col));
            const int n = 180;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n, x = Mathf.Cos(a), y = Mathf.Sin(a);
                float h = height * (0.35f + 1.44f * Mathf.PerlinNoise(x * 2.2f + seed, y * 2.2f + seed) * Mathf.PerlinNoise(x * 5f + seed * 2, y * 5f + 13f) + 0.12f * Mathf.PerlinNoise(x * 17f + 50, y * 17f + 50));
                Vector2 p = V(SiteW * 0.5f + x * dist, SiteH * 0.5f + y * dist);
                b.Add(Geo.To3(p, -2f)); b.Add(Geo.To3(p + V(x, y) * height * 0.8f, h));
            }
            for (int k = 2; k <= n * 2; k += 2) { b.TwoSided(k - 2, k - 1, k + 1); b.TwoSided(k - 2, k + 1, k); }
            b.Build("Mountains", root);
        }
    }
}
