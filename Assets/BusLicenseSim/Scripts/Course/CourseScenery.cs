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

        void SpeedSign(Frame f, float x, float y, bool minimum)
        {
            Vector2 p = f.W(x, y); Pole(p, 2.9f, 0.035f, Steel, "속도제한 표지판 기둥");
            Quaternion face = Quaternion.LookRotation(f.Fwd3), disc = face * Quaternion.Euler(90, 0, 0);
            Vector3 top = Geo.To3(p, 2.55f) - f.Fwd3 * 0.06f;
            MeshKit.Prim(PrimitiveType.Cylinder, root, top, new Vector3(0.75f, 0.012f, 0.75f), MeshKit.Lit(minimum ? new Color(0.08f, 0.2f, 0.6f) : new Color(0.75f, 0.06f, 0.06f), 0.4f), disc);
            if (!minimum) MeshKit.Prim(PrimitiveType.Cylinder, root, top - f.Fwd3 * 0.008f, new Vector3(0.57f, 0.012f, 0.57f), MeshKit.Lit(new Color(0.95f, 0.95f, 0.95f), 0.3f), disc);
            MeshKit.Text(root, "20", top - f.Fwd3 * 0.04f, face, 0.32f, minimum ? Color.white : Color.black);
            if (minimum) MeshKit.Prim(PrimitiveType.Cube, root, top - f.Fwd3 * 0.02f + Vector3.down * 0.2f, new Vector3(0.36f, 0.035f, 0.01f), MeshKit.Lit(Color.white), face);
        }

        void BoardSign(Frame f, float x, float y, string text, Color plate, Color textColor)
        {
            Vector2 p = f.W(x, y); Pole(p, 2.9f, 0.035f, Steel, "안내 표지판 기둥");
            Quaternion face = Quaternion.LookRotation(f.Fwd3); Vector3 top = Geo.To3(p, 2.45f) - f.Fwd3 * 0.06f;
            MeshTools.Box(root, top, new Vector3(1.05f, 0.72f, 0.03f), 0.012f, MeshKit.Lit(plate, 0.35f), face);
            MeshKit.Text(root, text, top - f.Fwd3 * 0.03f, face, 0.19f, textColor);
        }

        void IntersectionFurniture()
        {
            // 신호등: 건너편 오른쪽 황색 기둥 + 가로대, 4색(적·황·좌회전·녹)
            SignalHead(new Frame(V(65.0f, 54.2f), N), 3.4f, 0);
            SignalHead(new Frame(V(61.0f, 39.0f), S), 3.4f, 0);
            SignalHead(new Frame(V(55.6f, 48.5f), Wst), 3.2f, 1);
            SignalHead(new Frame(V(69.2f, 45.3f), E), 3.2f, 1);
            BoardSign(new Frame(V(64.3f, 32f), N), 3.2f, 0f, "+ 교차로", SignYellow, Color.black);
            BoardSign(new Frame(V(78f, 48.5f), Wst), 3.0f, 0f, "+ 교차로", SignYellow, Color.black);
            C.Signal.Apply();
        }

        void SignalHead(Frame f, float poleX, int axis)
        {
            var pm = MeshKit.Lit(new Color(0.85f, 0.6f, 0.08f), 0.4f); var blk = MeshKit.Lit(new Color(0.05f, 0.05f, 0.05f), 0.3f);
            Quaternion face = Quaternion.LookRotation(f.Fwd3);
            Pole(f.W(poleX, 0f), 4.6f, 0.085f, pm, "신호등 지주");
            MeshKit.Prim(PrimitiveType.Cube, root, Geo.To3(f.W(poleX * 0.5f - 0.3f, 0f), 4.45f), new Vector3(poleX + 0.8f, 0.09f, 0.09f), pm, face);
            MeshTools.Box(root, Geo.To3(f.W(-0.1f, -0.1f), 4.1f), new Vector3(1.62f, 0.44f, 0.22f), 0.05f, blk, face);
            var hoodMesh = MeshTools.Lathe(new[] { V(0f, 0.175f), V(0.2f, 0.175f), V(0.2f, 0.165f), V(0f, 0.165f) }, 20);
            var lamps = new Renderer[4];
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = f.W(-0.1f + (-0.57f + i * 0.38f), -0.23f);
                lamps[i] = MeshKit.Prim(PrimitiveType.Cylinder, root, Geo.To3(p, 4.1f), new Vector3(0.31f, 0.012f, 0.31f), blk, face * Quaternion.Euler(90, 0, 0)).GetComponent<Renderer>();
                MeshTools.Obj("Hood", root, hoodMesh, blk, Geo.To3(p, 4.1f), face * Quaternion.Euler(0, 90, 0));
            }
            C.Signal.Add(lamps, axis);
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

        void Surroundings()
        {
            // 바깥 땅
            var land = new MeshKit.Batch(MeshTools.Surface("grass"));
            const float big = 900f;
            for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++)
            {
                float s = big * 2f / 12f, x = SiteW * 0.5f - big + i * s, y = SiteH * 0.5f - big + j * s;
                MeshKit.AddRect(land, new Frame(V(x, y), N), 0, s, 0, s, Flat, -0.08f);
            }
            land.Build("Land", root);

            // 북쪽: 태양광 주차장과 시험장 건물 (외곽 연석 바깥으로 대형버스 오버행 여유 1.8m 확보)
            var lot = new MeshKit.Batch(MeshTools.Surface("asphalt"));
            MeshKit.AddRect(lot, new Frame(V(0, SiteH + 2f), N), -14, SiteW + 2f, 0, 35, Flat, -0.03f);
            MeshKit.AddRect(lot, new Frame(V(-14, -12), N), 0, 13, 0, SiteH + 14f, Flat, -0.03f);
            lot.Build("ParkingLot", root);
            Rail(V(8, SiteH + 1.8f), V(SiteW - 7f, SiteH + 1.8f));
            var panel = MeshKit.Lit(new Color(0.06f, 0.09f, 0.2f), 0.85f);
            for (float x = 10; x < SiteW - 13f; x += 12.2f)
            {
                MeshTools.Box(root, new Vector3(x + 6f, 3.7f, SiteH + 7f), new Vector3(12f, 0.1f, 6.4f), 0.02f, panel, Quaternion.Euler(-10, 0, 0));
                for (int k = 1; k < 6; k++) MeshKit.Prim(PrimitiveType.Cube, root, new Vector3(x + k * 2f, 3.77f, SiteH + 7f), new Vector3(0.04f, 0.02f, 6.4f), Steel, Quaternion.Euler(-10, 0, 0));
                Pole(V(x + 1, SiteH + 6.6f), 3.6f, 0.09f, Steel); Pole(V(x + 11, SiteH + 6.6f), 3.6f, 0.09f, Steel);
            }
            Color[] cc = { new Color(0.9f, 0.9f, 0.9f), new Color(0.12f, 0.12f, 0.13f), new Color(0.5f, 0.52f, 0.55f), new Color(0.35f, 0.08f, 0.08f), new Color(0.15f, 0.22f, 0.4f) };
            for (float x = 12; x < SiteW - 15f; x += 2.75f) if (rnd.NextDouble() > 0.3) Car(new Vector3(x, 0, SiteH + 7f), 0f, cc[rnd.Next(cc.Length)]);
            Building(new Vector3(52, 0, SiteH + 28f), new Vector3(52, 12.5f, 13), 3, "운전면허시험장");
            Building(new Vector3(Mathf.Min(104f, SiteW - 16f), 0, SiteH + 30f), new Vector3(26, 8.5f, 12), 2, null);

            // 감독 부스(사진의 파란 지붕)
            C.Islands.Add(new Area(new List<Vector2> { V(28, 10.8f), V(34, 10.8f), V(34, 15.2f), V(28, 15.2f) }));
            C.AddBoxWalls(V(31f, 13f), 5.5f, 4.0f, "감독관 부스");
            var wall = MeshKit.Lit(new Color(0.85f, 0.86f, 0.86f), 0.2f);
            MeshTools.Box(root, new Vector3(31, 1.3f, 13f), new Vector3(5.5f, 2.6f, 4f), 0.04f, wall);
            MeshTools.Box(root, new Vector3(31, 1.75f, 13f), new Vector3(5.54f, 0.9f, 3.4f), 0.02f, MeshKit.Lit(new Color(0.07f, 0.1f, 0.13f), 0.9f));
            MeshTools.Box(root, new Vector3(31, 2.75f, 13f), new Vector3(6.3f, 0.25f, 4.8f), 0.05f, MeshKit.Lit(new Color(0.08f, 0.42f, 0.72f), 0.4f));

            // 관목(실제 시험장 녹지처럼 동그랗게 다듬은 것)과 나무
            var leaf = new[] { MeshTools.Leaves(new Color(0.20f, 0.31f, 0.10f)), MeshTools.Leaves(new Color(0.36f, 0.19f, 0.11f)), MeshTools.Leaves(new Color(0.33f, 0.38f, 0.13f)) };
            var shrub = MeshTools.LeafCloud(new[] { new Vector4(0, 0, 0, 1f) }, 260, 0.26f, 0.85f, 1);
            var crowns = new Mesh[4];
            for (int k = 0; k < 4; k++)
            {
                var lobes = new Vector4[7];
                for (int q = 0; q < 7; q++)
                {
                    float a = q * 1.05f + k, d = q == 6 ? 0.1f : 1.0f;
                    lobes[q] = new Vector4(Mathf.Cos(a) * d, q == 6 ? 5.1f : 3.3f + (float)rnd.NextDouble() * 1.2f, Mathf.Sin(a) * d, 1.05f + (float)rnd.NextDouble() * 0.35f);
                }
                crowns[k] = MeshTools.LeafCloud(lobes, 420, 0.42f, 0.85f, 10 + k);
            }
            for (int i = 0; i < 400; i++)
            {
                var p = V((float)rnd.NextDouble() * SiteW, (float)rnd.NextDouble() * SiteH);
                foreach (var a in C.Islands)
                {
                    if (!a.Contains(p) || a.Bounds.height < 5f || Geo.DistToPolyline(p, a.Poly, true) < 1.6f || rnd.NextDouble() > 0.3) continue;
                    float s = 0.55f + (float)rnd.NextDouble() * 0.5f;
                    Foliage(shrub, leaf[rnd.Next(3)], Geo.To3(p, 0.18f + s * 0.45f), new Vector3(s * 1.1f, s * 0.8f, s * 1.1f));
                }
            }
            for (int i = 0; i < 260; i++)
            {
                var p = V(-70f + (float)rnd.NextDouble() * 290f, -75f + (float)rnd.NextDouble() * 250f);
                if (p.x > -19 && p.x < SiteW + 6 && p.y > -6 && p.y < SiteH + 41f) continue;
                Tree(p, 0.8f + (float)rnd.NextDouble() * 0.8f, crowns, leaf[rnd.Next(5) == 0 ? 1 : rnd.Next(2) * 2]);
            }
            for (float x = 6; x < SiteW - 3f; x += 11f) Tree(V(x, -5f - (float)rnd.NextDouble() * 2f), 0.8f + (float)rnd.NextDouble() * 0.3f, crowns, leaf[0]);
            for (float y = 4; y < SiteH - 3f; y += 11f) Tree(V(SiteW + 11.5f, y), 0.9f, crowns, leaf[2]);
            Mountains(520f, 62f, 5, new Color(0.30f, 0.38f, 0.36f)); Mountains(760f, 120f, 9, new Color(0.45f, 0.54f, 0.60f));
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
