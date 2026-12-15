using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 시험장 버스 외형과 운전석. 원점 = 뒷축 중심 지면.
    /// 한국도로교통공단 「1종대형 시험 안내 영상」에 나오는 시험용 버스(흰 차체, 뒤쪽 황색·녹색 도색)를 보고 만든 모양.
    /// 차체 바깥면은 한쪽 면만 그리므로 운전석에서는 보이지 않고, 실내는 따로 만든다.
    /// </summary>
    public partial class BusVisual : MonoBehaviour
    {
        const float Bottom = 0.32f, SkirtTop = 1.16f, RoofR = 0.28f, FrontR = 0.42f, RearR = 0.26f, ArchR = 0.60f;

        BusController bus;
        BusSpec s;
        Transform root;
        float front, rear, hw;
        readonly Transform[] steerPivots = new Transform[2];
        readonly Transform[] spinners = new Transform[4];
        Transform steeringWheel, speedNeedle, rpmNeedle, airNeedle, leverPivot, handbrakePivot, clutchP, brakeP, gasP;
        readonly List<Renderer> leftLamps = new List<Renderer>(), rightLamps = new List<Renderer>(), brakeLamps = new List<Renderer>(), reverseLamps = new List<Renderer>();
        readonly List<Renderer> headLamps = new List<Renderer>(), highLamps = new List<Renderer>();
        readonly List<Transform> wiperPivots = new List<Transform>();
        Light headSpotL, headSpotR;
        Renderer okLamp;
        Material ambOn, ambOff, redOn, redOff, whiteOn, whiteOff, greenOn, greenOff, highBeamOn;
        readonly Material[] mirrorMats = new Material[2];
        public Renderer[] AlarmLamps;

        static readonly Color White = new Color(0.88f, 0.89f, 0.88f), Green = new Color(0.05f, 0.47f, 0.24f), Orange = new Color(0.90f, 0.62f, 0.16f);

        public static Vector3 DriverEye(BusSpec s)
        {
            if (s.Style == VehicleStyle.Truck) return new Vector3(-0.42f, 1.54f, s.Wheelbase + s.FrontOverhang - 0.84f);
            if (s.Style == VehicleStyle.Sedan) return new Vector3(-0.34f, 1.17f, s.Wheelbase + s.FrontOverhang - 2.20f);
            return new Vector3(-0.70f, 2.15f, s.Wheelbase + s.FrontOverhang - 1.0f);
        }

        public void Build(BusController b)
        {
            bus = b; s = b.Spec; root = transform;
            front = s.Wheelbase + s.FrontOverhang; rear = -s.RearOverhang; hw = s.Width * 0.5f;
            ambOn = MeshKit.Unlit(new Color(1f, 0.6f, 0.05f)); ambOff = MeshKit.Lit(new Color(0.65f, 0.33f, 0.06f), 0.8f);
            redOn = MeshKit.Unlit(new Color(1f, 0.1f, 0.08f)); redOff = MeshKit.Lit(new Color(0.42f, 0.03f, 0.03f), 0.8f);
            whiteOn = MeshKit.Unlit(new Color(1f, 0.98f, 0.90f)); whiteOff = MeshKit.Lit(new Color(0.7f, 0.7f, 0.7f), 0.8f);
            highBeamOn = MeshKit.Unlit(new Color(0.88f, 0.95f, 1f));
            greenOn = MeshKit.Unlit(new Color(0.15f, 1f, 0.4f)); greenOff = MeshKit.Lit(new Color(0.03f, 0.3f, 0.1f), 0.7f);

            if (s.Style == VehicleStyle.Truck)
            {
                BuildTruck();
                SetupHeadSpots(0.72f, front + 0.05f, 0.56f);
                return;
            }
            if (s.Style == VehicleStyle.Sedan)
            {
                BuildSedan();
                SetupHeadSpots(0.62f, front + 0.04f, 0.62f);
                return;
            }

            Shell();
            FrontDetails();
            RearDetails();
            Wheels();
            Interior();
            Mirrors();
            SetupHeadSpots(0.95f, front + 0.06f, 0.82f);
        }

        void SetupHeadSpots(float y, float z, float xOff)
        {
            headSpotL = MakeSpot("HeadSpotL", new Vector3(-xOff, y, z));
            headSpotR = MakeSpot("HeadSpotR", new Vector3(xOff, y, z));
        }

        Light MakeSpot(string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 58f;
            l.range = 32f;
            l.intensity = 2.2f;
            l.color = new Color(1f, 0.97f, 0.88f);
            l.enabled = false;
            return l;
        }

        // ───────────────────── 차체 외피 ─────────────────────
        class Surf
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public int Add(Vector3 v, Vector3 n, Vector2 uv) { V.Add(v); N.Add(n.normalized); U.Add(uv); return V.Count - 1; }
            public void Tri(int a, int b, int c)
            {
                Vector3 g = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (g.sqrMagnitude < 1e-14f) return;
                T.Add(a);
                if (Vector3.Dot(g, N[a] + N[b] + N[c]) >= 0f) { T.Add(b); T.Add(c); } else { T.Add(c); T.Add(b); }
            }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
            public Mesh ToMesh()
            {
                var m = new Mesh();
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>앞유리가 뒤로 눕는 정도.</summary>
        float Lean(float y, float z)
        {
            if (y <= 1.3f) return 0f;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((z - (front - 1.2f)) / 0.9f));
            return (y - 1.3f) * 0.13f * w;
        }

        void Rows(out List<float> ys, out List<float> ins, out List<Vector2> nrm, float from)
        {
            ys = new List<float>(); ins = new List<float>(); nrm = new List<Vector2>(); // nrm: x=바깥, y=위
            float roofY = s.Height - RoofR;
            for (int i = 0; i <= 12; i++)
            {
                float y = Mathf.Lerp(from, roofY, i / 12f);
                ys.Add(y); ins.Add(y < 0.6f ? (0.6f - y) * 0.16f : 0f); nrm.Add(new Vector2(1f, y < 0.6f ? -0.16f : 0f));
            }
            for (int i = 1; i <= 8; i++)
            {
                float a = i / 8f * Mathf.PI * 0.5f;
                ys.Add(roofY + RoofR * Mathf.Sin(a)); ins.Add(RoofR * (1f - Mathf.Cos(a))); nrm.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }

        void Shell()
        {
            float len = front - rear;
            // 옆면
            foreach (int side in new[] { -1, 1 })
            {
                int sd = side;
                var q = new Surf();
                List<float> ys, ins; List<Vector2> nr;
                Rows(out ys, out ins, out nr, SkirtTop);
                const int nz = 48;
                float z0 = rear + RearR, z1 = front - FrontR;
                for (int j = 0; j < ys.Count; j++)
                    for (int i = 0; i <= nz; i++)
                    {
                        float z = Mathf.Lerp(z0, z1, i / (float)nz);
                        q.Add(new Vector3(sd * (hw - ins[j]), ys[j], z - Lean(ys[j], z)), new Vector3(sd * nr[j].x, nr[j].y, 0f), new Vector2((z - rear) / len, ys[j] / s.Height));
                    }
                for (int j = 0; j < ys.Count - 1; j++)
                    for (int i = 0; i < nz; i++) { int a = j * (nz + 1) + i; q.Quad(a, a + 1, a + nz + 2, a + nz + 1); }
                // 하부: 바퀴 아치를 도려낸 판
                var lower = new List<Vector2> { new Vector2(z0, SkirtTop), new Vector2(z0, Bottom) };
                foreach (float wz in new[] { 0f, s.Wheelbase })
                {
                    float a0 = Mathf.Asin((Bottom - s.TireRadius) / ArchR);
                    for (int k = 0; k <= 22; k++)
                    {
                        float a = Mathf.Lerp(Mathf.PI - a0, a0, k / 22f);
                        lower.Add(new Vector2(wz + Mathf.Cos(a) * ArchR, s.TireRadius + Mathf.Sin(a) * ArchR));
                    }
                }
                lower.Add(new Vector2(z1, Bottom)); lower.Add(new Vector2(z1, SkirtTop));
                int b0 = q.V.Count;
                foreach (var p in lower) q.Add(new Vector3(sd * (hw - (p.y < 0.6f ? (0.6f - p.y) * 0.16f : 0f)), p.y, p.x), new Vector3(sd, 0, 0), new Vector2((p.x - rear) / len, p.y / s.Height));
                var tr = Geo.Triangulate(lower);
                for (int i = 0; i < tr.Count; i += 3) q.Tri(b0 + tr[i], b0 + tr[i + 1], b0 + tr[i + 2]);
                var tex = MeshTools.MakeTex(2048, 656, (u, v) => PaintSide(rear + u * len, v * s.Height, sd), false);
                MeshTools.Obj("Side", root, q.ToMesh(), MeshTools.Textured(tex, 0.72f), Vector3.zero, Quaternion.identity);
                // 아치 테두리
                foreach (float wz in new[] { 0f, s.Wheelbase }) ArchTrim(sd, wz);
            }
            // 앞·뒤(모서리 포함해 펼친 좌표)
            EndCap(1, FrontR, PaintFront);
            EndCap(-1, RearR, PaintRear);
            // 지붕
            float rh = hw - RoofR;
            MeshTools.Box(root, new Vector3(0, s.Height - 0.02f, (front + rear) * 0.5f - 0.1f), new Vector3(rh * 2f + 0.06f, 0.042f, len - 0.65f), 0.02f, MeshKit.Lit(White, 0.6f));
            MeshTools.Box(root, new Vector3(0, s.Height + 0.07f, 1.2f), new Vector3(1.5f, 0.2f, 2.6f), 0.09f, MeshKit.Lit(White, 0.5f));  // 에어컨
            MeshTools.Box(root, new Vector3(0, s.Height + 0.04f, 4.4f), new Vector3(0.8f, 0.1f, 0.8f), 0.04f, MeshKit.Lit(new Color(0.6f, 0.62f, 0.62f), 0.3f));
            // 차대
            var dark = MeshKit.Lit(new Color(0.03f, 0.03f, 0.03f), 0.1f);
            MeshTools.Box(root, new Vector3(0, 0.62f, (front + rear) * 0.5f), new Vector3(1.0f, 0.55f, len - 0.5f), 0.05f, dark);
            foreach (float wz in new[] { 0f, s.Wheelbase }) // 바퀴집
            {
                MeshTools.Box(root, new Vector3(0, 1.13f, wz), new Vector3(hw * 2f - 0.04f, 0.04f, 1.24f), 0.01f, dark);
                MeshTools.Box(root, new Vector3(0, 0.76f, wz), new Vector3(1.16f, 0.78f, 1.3f), 0.02f, dark);
                foreach (float e in new[] { -0.64f, 0.64f }) MeshTools.Box(root, new Vector3(0, 0.74f, wz + e), new Vector3(hw * 2f - 0.10f, 0.80f, 0.03f), 0.01f, dark);
            }
        }

        void ArchTrim(int sd, float wz)
        {
            var q = new Surf();
            for (int k = 0; k <= 24; k++)
            {
                float a = Mathf.Lerp(Mathf.PI + 0.28f, -0.28f, k / 24f), c = Mathf.Cos(a), n = Mathf.Sin(a);
                q.Add(new Vector3(sd * (hw + 0.012f), s.TireRadius + n * (ArchR + 0.035f), wz + c * (ArchR + 0.035f)), new Vector3(sd, 0, 0), Vector2.zero);
                q.Add(new Vector3(sd * (hw + 0.012f), s.TireRadius + n * (ArchR - 0.01f), wz + c * (ArchR - 0.01f)), new Vector3(sd, 0, 0), Vector2.zero);
            }
            for (int k = 0; k < 24; k++) q.Quad(k * 2, k * 2 + 1, k * 2 + 3, k * 2 + 2);
            MeshTools.Obj("ArchTrim", root, q.ToMesh(), MeshKit.Lit(new Color(0.07f, 0.07f, 0.07f), 0.2f), Vector3.zero, Quaternion.identity);
        }

        void EndCap(int dir, float r, Func<float, float, Color> paint)
        {
            var q = new Surf();
            List<float> ys, ins; List<Vector2> nr;
            Rows(out ys, out ins, out nr, Bottom);
            float flat = hw - r, arc = r * Mathf.PI * 0.5f, half = flat + arc;
            const int na = 12, ns = 10, n = na * 2 + ns;
            for (int j = 0; j < ys.Count; j++)
                for (int i = 0; i <= n; i++)
                {
                    float t, cx, a; // t: 펼친 거리(-half..half)
                    if (i <= na) { a = -Mathf.PI * 0.5f * (1f - i / (float)na); cx = -flat; t = -flat + a * r; }
                    else if (i < na + ns) { a = 0f; float k = (i - na) / (float)ns; cx = Mathf.Lerp(-flat, flat, k); t = cx; }
                    else { a = Mathf.PI * 0.5f * (i - na - ns) / na; cx = flat; t = flat + a * r; }
                    Vector3 pn = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a) * dir);
                    float z0 = dir > 0 ? front - r : rear + r;
                    Vector3 p = new Vector3(cx, ys[j], z0) + pn * (r - ins[j]);
                    p.z -= Lean(ys[j], p.z);
                    Vector3 nn = pn * nr[j].x + Vector3.up * (nr[j].y + (dir > 0 && ys[j] > 1.3f ? 0.13f * Mathf.Cos(a) : 0f));
                    q.Add(p, nn, new Vector2(t / (half * 2f) + 0.5f, ys[j] / s.Height));
                }
            for (int j = 0; j < ys.Count - 1; j++)
                for (int i = 0; i < n; i++) { int a = j * (n + 1) + i; q.Quad(a, a + 1, a + n + 2, a + n + 1); }
            var tex = MeshTools.MakeTex(1024, 1024, (u, v) => paint((u - 0.5f) * half * 2f, v * s.Height), false);
            MeshTools.Obj(dir > 0 ? "Front" : "Rear", root, q.ToMesh(), MeshTools.Textured(tex, 0.74f), Vector3.zero, Quaternion.identity);
        }

        // ───────────────────── 도색(텍스처) ─────────────────────
        static bool In(float v, float a, float b) { return v >= a && v <= b; }

        /// <summary>모서리가 둥근 직사각형 안인지.</summary>
        static bool RR(float x, float y, float x0, float x1, float y0, float y1, float r)
        {
            float dx = Mathf.Max(0f, Mathf.Max(x0 + r - x, x - (x1 - r))), dy = Mathf.Max(0f, Mathf.Max(y0 + r - y, y - (y1 - r)));
            return dx * dx + dy * dy <= r * r;
        }

        static Color Pane(float y) { return Color.Lerp(new Color(0.045f, 0.06f, 0.07f), new Color(0.10f, 0.13f, 0.15f), Mathf.InverseLerp(1.4f, 2.7f, y)); }

        Color PaintSide(float z, float y, int side)
        {
            // 도색: 흰 차체, 뒤쪽은 황색, 아래는 앞으로 갈수록 가늘어지는 녹색
            float greenTop = 1.32f - Mathf.Pow(Mathf.Clamp01((z - rear) / 5.2f), 1.5f) * 1.05f;
            float orangeZ = -0.75f + (y - 1.2f) * 0.55f;
            Color c = White;
            if (z < orangeZ) c = Orange;
            if (y < greenTop) c = Green;
            else if (y < greenTop + 0.05f && z < 2.1f) c = White;
            c *= 1f - 0.16f * Mathf.Clamp01((0.75f - y) / 0.45f); // 아래쪽 흙먼지

            // 판 이음선, 점검 덮개
            if (Mathf.Abs(y - 1.17f) < 0.006f || (y < 1.17f && y > Bottom && Mathf.Abs(Mathf.Repeat(z + 0.35f, 1.4f) - 0.7f) < 0.004f)) c *= 0.62f;
            if (Mathf.Abs(y - 2.80f) < 0.012f) c *= 0.75f;

            // 옆유리 띠
            float bandEnd = front - 0.40f;
            if (RR(z, y, rear + 0.35f, bandEnd, 1.46f, 2.68f, 0.07f))
            {
                c = new Color(0.02f, 0.02f, 0.022f);
                float p = Mathf.Repeat(z - rear - 0.45f, 1.36f);
                if (RR(p, y, 0.05f, 1.31f, 1.53f, 2.62f, 0.07f)) c = Pane(y);
                if (In(p, 0.05f, 1.31f) && Mathf.Abs(y - 2.25f) < 0.012f) c = new Color(0.02f, 0.02f, 0.022f);
            }
            // 앞문(오른쪽, 앞바퀴 앞)
            if (side > 0)
            {
                float d0 = s.Wheelbase + 0.72f, d1 = d0 + 1.0f;
                if (RR(z, y, d0 - 0.04f, d1 + 0.04f, 0.38f, 2.72f, 0.05f))
                {
                    c = new Color(0.05f, 0.05f, 0.055f);
                    float m = (d0 + d1) * 0.5f, lx = z < m ? z - d0 : z - m;
                    if (In(z, d0, d1) && In(y, 0.42f, 2.68f)) c = new Color(0.55f, 0.57f, 0.58f);
                    if (RR(lx, y, 0.05f, 0.45f, 0.60f, 1.35f, 0.05f) || RR(lx, y, 0.05f, 0.45f, 1.46f, 2.60f, 0.05f)) c = Pane(y);
                    if (Mathf.Abs(z - m) < 0.012f) c = new Color(0.02f, 0.02f, 0.02f);
                }
            }
            c.a = 1f;
            return c;
        }

        Color PaintFront(float t, float y)
        {
            float a = Mathf.Abs(t);
            Color c = White;
            if (y < 0.74f + 0.05f * a) c = new Color(0.36f, 0.42f, 0.46f);              // 회색 범퍼
            if (Mathf.Abs(y - (0.74f + 0.05f * a)) < 0.008f) c = new Color(0.15f, 0.16f, 0.17f);
            if (RR(t, y, -0.62f, 0.62f, 0.40f, 0.56f, 0.04f)) c = Mathf.Repeat(y, 0.04f) < 0.015f ? new Color(0.22f, 0.24f, 0.25f) : new Color(0.04f, 0.04f, 0.05f);
            if (RR(a, y - LampY(a), 0.57f, 1.27f, -0.13f, 0.13f, 0.08f))                   // 전조등 테두리
            {
                c = new Color(0.07f, 0.075f, 0.08f);
                if (RR(a, y - LampY(a), 0.585f, 1.255f, -0.115f, 0.115f, 0.07f)) c = Color.Lerp(new Color(0.30f, 0.32f, 0.34f), new Color(0.66f, 0.69f, 0.72f), Mathf.InverseLerp(-0.115f, 0.115f, y - LampY(a)));
                foreach (float o in new[] { 0.70f, 0.92f }) if ((a - o) * (a - o) + (y - LampY(o)) * (y - LampY(o)) < 0.0090f) c = new Color(0.16f, 0.17f, 0.18f);
            }
            if (Mathf.Abs(y - 1.22f) < 0.006f && a < 1.2f) c *= 0.6f;                     // 앞 덮개 이음선
            // 앞유리: 검은 테두리 + 유리, 위쪽 행선판
            float top = 2.86f - 0.05f * a * a;
            if (RR(t, y, -1.42f, 1.42f, 1.36f, top, 0.16f))
            {
                c = new Color(0.02f, 0.02f, 0.022f);
                if (RR(t, y, -1.34f, 1.34f, 1.45f, 2.52f, 0.12f)) c = Pane(y) * 1.05f;
            }
            // 중앙 엠블럼(상표 없는 타원)
            float e = (t * t) / (0.10f * 0.10f) + (y - 1.08f) * (y - 1.08f) / (0.055f * 0.055f);
            if (e < 1f && e > 0.55f) c = new Color(0.5f, 0.52f, 0.54f);
            c.a = 1f;
            return c;
        }

        Color PaintRear(float t, float y)
        {
            float a = Mathf.Abs(t);
            Color c = y < 1.32f ? Green : Orange;
            if (Mathf.Abs(y - 1.345f) < 0.025f) c = White;
            if (y > 0.74f && y < 1.20f && a < 0.62f) c *= Mathf.Repeat(y, 0.07f) < 0.03f ? 0.45f : 0.85f;  // 엔진룸 통풍구
            if (y < 0.62f) c = new Color(0.33f, 0.37f, 0.38f);
            if (RR(t, y, -0.92f, 0.92f, 1.82f, 2.62f, 0.10f)) c = RR(t, y, -0.87f, 0.87f, 1.87f, 2.57f, 0.08f) ? Pane(y) : new Color(0.02f, 0.02f, 0.022f);
            c.a = 1f;
            return c;
        }

        // ───────────────────── 앞·뒤 세부 ─────────────────────
        TextMesh Label(string text, Vector3 p, Vector3 outward, float h, Color c)
        {
            return MeshKit.Text(root, text, root.TransformPoint(p), root.rotation * Quaternion.LookRotation(-outward, Vector3.up), h, c);
        }

        static float LampY(float a) { return 0.94f + 0.12f * (a - 0.7f); }

        /// <summary>앞면을 따라 휜 자리(펼친 거리 t, 높이 y)에 볼록한 등을 붙인다.</summary>
        Renderer Lens(float t, float y, float size, Material m)
        {
            float flat = hw - FrontR, a = Mathf.Abs(t) <= flat ? 0f : Mathf.Sign(t) * (Mathf.Abs(t) - flat) / FrontR;
            var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            var p = new Vector3(Mathf.Clamp(t, -flat, flat), y, front - FrontR) + n * (FrontR + 0.002f);
            return MeshKit.Prim(PrimitiveType.Sphere, root, p, new Vector3(size, size, 0.05f), m, Quaternion.LookRotation(n)).GetComponent<Renderer>();
        }

        void FrontDetails()
        {
            var blk = MeshKit.Lit(new Color(0.03f, 0.03f, 0.03f), 0.5f);
            foreach (int sd in new[] { -1, 1 })
            {
                // 모서리를 감싸는 비스듬한 전조등(테두리는 앞면 도색에 포함)과 안개등
                headLamps.Add(Lens(sd * 0.92f, LampY(0.92f), 0.165f, whiteOff));
                highLamps.Add(Lens(sd * 0.70f, LampY(0.70f), 0.165f, whiteOff));
                (sd < 0 ? leftLamps : rightLamps).Add(Lens(sd * 1.14f, LampY(1.14f), 0.14f, ambOff));
                Lens(sd * 0.86f, 0.50f, 0.13f, whiteOff);                // 옆면 방향지시등
                (sd < 0 ? leftLamps : rightLamps).Add(MeshTools.Box(root, new Vector3(sd * (hw + 0.01f), 1.0f, s.Wheelbase - 0.85f), new Vector3(0.04f, 0.07f, 0.16f), 0.015f, ambOff).GetComponent<Renderer>());
                // 와이퍼(유리 아래쪽에 눕혀 두고 작동 시 회전)
                var wp = new GameObject("WiperPivot").transform; wp.SetParent(root, false);
                wp.localPosition = new Vector3(sd * 0.52f - 0.25f, 1.44f, front + 0.028f);
                MeshTools.Box(wp, new Vector3(0.42f, 0.02f, 0f), new Vector3(0.86f, 0.016f, 0.014f), 0.005f, blk);
                wiperPivots.Add(wp);
                // 차폭등
                MeshTools.Box(root, new Vector3(sd * 0.75f, 3.02f, front - 0.30f), new Vector3(0.12f, 0.05f, 0.08f), 0.02f, ambOff);
            }
            // 번호판(녹색)과 차량 번호
            MeshTools.Box(root, new Vector3(0, 0.64f, front + 0.01f), new Vector3(0.44f, 0.17f, 0.02f), 0.008f, MeshKit.Lit(new Color(0.04f, 0.30f, 0.16f), 0.3f));
            Label("시험 22", new Vector3(0, 0.64f, front + 0.026f), Vector3.forward, 0.10f, Color.white);
            Label("22", new Vector3(0.78f, 1.22f + 0.03f, front + 0.006f), Vector3.forward, 0.22f, Green);
            Label("기능시험", new Vector3(0, 2.68f, front + 0.012f - Lean(2.68f, front)), Quaternion.Euler(-7.4f, 0, 0) * Vector3.forward, 0.17f, new Color(1f, 0.62f, 0.15f));
            // 옆면 글자
            foreach (int sd in new[] { -1, 1 })
                Label("운전면허시험장", new Vector3(sd * (hw + 0.006f), 1.31f, 2.35f), new Vector3(sd, 0, 0), 0.17f, new Color(0.08f, 0.22f, 0.16f));
        }

        void RearDetails()
        {
            foreach (int sd in new[] { -1, 1 })
            {
                float x = sd * 0.98f, z = rear - 0.005f;
                MeshTools.Box(root, new Vector3(x, 1.02f, z + 0.01f), new Vector3(0.21f, 0.62f, 0.06f), 0.025f, MeshKit.Lit(new Color(0.04f, 0.04f, 0.04f), 0.5f));
                brakeLamps.Add(MeshTools.Box(root, new Vector3(x, 1.20f, z - 0.015f), new Vector3(0.17f, 0.18f, 0.06f), 0.025f, redOff).GetComponent<Renderer>());
                (sd < 0 ? leftLamps : rightLamps).Add(MeshTools.Box(root, new Vector3(x, 1.01f, z - 0.015f), new Vector3(0.17f, 0.16f, 0.06f), 0.025f, ambOff).GetComponent<Renderer>());
                reverseLamps.Add(MeshTools.Box(root, new Vector3(x, 0.83f, z - 0.015f), new Vector3(0.17f, 0.15f, 0.06f), 0.025f, whiteOff).GetComponent<Renderer>());
                brakeLamps.Add(MeshTools.Box(root, new Vector3(sd * 0.55f, 2.80f, z - 0.005f), new Vector3(0.2f, 0.06f, 0.05f), 0.02f, redOff).GetComponent<Renderer>());
            }
            Label("운전면허시험장", new Vector3(0, 1.58f, rear - 0.012f), Vector3.back, 0.2f, new Color(0.12f, 0.16f, 0.12f));
            MeshTools.Box(root, new Vector3(0, 0.50f, rear - 0.01f), new Vector3(2.2f, 0.24f, 0.10f), 0.05f, MeshKit.Lit(new Color(0.33f, 0.37f, 0.38f), 0.4f));
        }

        // ───────────────────── 바퀴 ─────────────────────
        void Wheels()
        {
            var tire = MeshKit.Lit(new Color(0.045f, 0.045f, 0.048f), 0.12f); var rim = MeshKit.Lit(new Color(0.60f, 0.61f, 0.62f), 0.6f);
            var hub = MeshKit.Lit(new Color(0.33f, 0.34f, 0.35f), 0.5f);
            for (int i = 0; i < 4; i++)
            {
                bool isFront = i < 2; float sd = i % 2 == 0 ? -1f : 1f;
                float w = (isFront ? s.FrontTireHalf : s.RearTireHalf) * 2f, h = w * 0.5f, R = s.TireRadius;
                var pivot = new GameObject("WheelPivot" + i).transform;
                pivot.SetParent(root, false);
                pivot.localPosition = new Vector3(sd * (isFront ? s.FrontTrack : s.RearTrack) * 0.5f, R, isFront ? s.Wheelbase : 0f);
                var spin = new GameObject("Spin").transform; spin.SetParent(pivot, false);
                var outer = new GameObject("Outer").transform; outer.SetParent(spin, false);
                outer.localRotation = Quaternion.Euler(0, sd < 0 ? 180f : 0f, 0); // 이하 +X = 바깥쪽
                Vector2[] tp = { P(-h, .28f), P(-h, R - .07f), P(-h + .035f, R - .012f), P(-h + .07f, R), P(h - .07f, R), P(h - .035f, R - .012f), P(h, R - .07f), P(h - .012f, .30f), P(h - .03f, .28f) };
                MeshTools.Obj("Tire", outer, MeshTools.Lathe(tp, 48), tire, Vector3.zero, Quaternion.identity);
                Vector2[] rp = isFront
                    ? new[] { P(h - .03f, .285f), P(h - .005f, .285f), P(h - .015f, .265f), P(h - .05f, .25f), P(h - .03f, .20f), P(h + .005f, .17f), P(h + .015f, .11f), P(h + .05f, .095f), P(h + .06f, .06f), P(h + .06f, .001f) }
                    : new[] { P(h - .03f, .285f), P(h - .005f, .285f), P(h - .015f, .265f), P(h - .13f, .25f), P(h - .15f, .20f), P(h - .13f, .15f), P(h - .13f, .12f), P(h - .03f, .105f), P(h - .02f, .07f), P(h - .02f, .001f) };
                MeshTools.Obj("Rim", outer, MeshTools.Lathe(rp, 40), rim, Vector3.zero, Quaternion.identity);
                float bx = isFront ? h + .005f : h - .135f, hx = isFront ? h - .035f : h - .14f;
                for (int k = 0; k < 10; k++)
                {
                    float a = k * Mathf.PI * 0.2f;
                    MeshKit.Prim(PrimitiveType.Cylinder, outer, new Vector3(bx + .012f, Mathf.Cos(a) * .145f, Mathf.Sin(a) * .145f), new Vector3(.03f, .018f, .03f), hub, Quaternion.Euler(0, 0, 90));
                    if (k % 2 == 0) MeshKit.Prim(PrimitiveType.Cylinder, outer, new Vector3(hx, Mathf.Cos(a + .3f) * .222f, Mathf.Sin(a + .3f) * .222f), new Vector3(.045f, .016f, .045f), tire, Quaternion.Euler(0, 0, 90));
                }
                if (isFront) steerPivots[i] = pivot;
                spinners[i] = spin;
            }
        }
        static Vector2 P(float x, float y) { return new Vector2(x, y); }

        // ───────────────────── 실내 ─────────────────────
        void Interior()
        {
            var dash = MeshKit.Lit(new Color(0.10f, 0.105f, 0.11f), 0.25f); var dark = MeshKit.Lit(new Color(0.045f, 0.045f, 0.05f), 0.35f);
            var grey = MeshKit.Lit(new Color(0.42f, 0.43f, 0.44f), 0.2f); var light = MeshKit.Lit(new Color(0.66f, 0.67f, 0.66f), 0.15f);
            var floor = MeshKit.Lit(new Color(0.20f, 0.21f, 0.22f), 0.1f); var blue = MeshKit.Lit(new Color(0.06f, 0.16f, 0.55f), 0.75f);
            var seat = MeshKit.Lit(new Color(0.12f, 0.20f, 0.36f), 0.1f);
            float len = front - rear, zc = (front + rear) * 0.5f;
            Vector3 eye = DriverEye(s);

            // 바닥·천장·벽
            MeshTools.Box(root, new Vector3(0, 0.98f, zc - 0.5f), new Vector3(hw * 2 - 0.08f, 0.05f, len - 1.5f), 0.01f, floor);
            MeshTools.Box(root, new Vector3(-0.35f, 0.98f, front - 0.6f), new Vector3(1.5f, 0.05f, 0.9f), 0.01f, floor);
            MeshTools.Box(root, new Vector3(0, 2.93f, zc - 0.2f), new Vector3(hw * 2 - 0.3f, 0.05f, len - 0.8f), 0.02f, light);
            foreach (int sd in new[] { -1, 1 })
            {
                float zEnd = sd < 0 ? front - 0.45f : s.Wheelbase + 0.68f;
                MeshTools.Box(root, new Vector3(sd * (hw - 0.05f), 1.23f, (rear + 0.2f + zEnd) * 0.5f), new Vector3(0.05f, 0.5f, zEnd - rear - 0.2f), 0.015f, grey);
                MeshTools.Box(root, new Vector3(sd * (hw - 0.09f), 2.80f, zc - 0.2f), new Vector3(0.12f, 0.26f, len - 0.9f), 0.05f, light);
                for (float z = rear + 0.45f + 1.36f; z < zEnd - 0.1f; z += 1.36f)
                    MeshTools.Box(root, new Vector3(sd * (hw - 0.05f), 2.08f, z), new Vector3(0.05f, 1.25f, 0.09f), 0.015f, dark);
                // 앞 기둥(A필러): 앞유리 양끝
                MeshTools.Box(root, new Vector3(sd * (hw - 0.06f), 2.08f, front - 0.60f), new Vector3(0.045f, 1.5f, 0.06f), 0.02f, dark, Quaternion.Euler(-7.4f, 0, 0));
            }
            // 앞문 문틀과 손잡이
            foreach (float z in new[] { s.Wheelbase + 0.72f, s.Wheelbase + 1.22f, s.Wheelbase + 1.70f })
                MeshTools.Box(root, new Vector3(hw - 0.05f, 1.6f, z), new Vector3(0.04f, 2.2f, 0.05f), 0.012f, dark);
            // 앞유리 위 덮개
            MeshTools.Box(root, new Vector3(0, 2.76f, front - 0.36f), new Vector3(hw * 2 - 0.2f, 0.28f, 0.22f), 0.07f, dash);
            // 뒤 벽
            MeshTools.Box(root, new Vector3(0, 1.4f, rear + 0.2f), new Vector3(hw * 2 - 0.1f, 0.85f, 0.05f), 0.02f, grey);

            // 계기판: 운전자 앞은 높고 오른쪽으로 갈수록 낮게 돌아나가는 형태
            MeshTools.Box(root, new Vector3(-0.1f, 1.30f, front - 0.33f), new Vector3(2.1f, 0.42f, 0.42f), 0.12f, dash);
            MeshTools.Box(root, new Vector3(eye.x, 1.55f, front - 0.38f), new Vector3(0.80f, 0.26f, 0.34f), 0.10f, dash, Quaternion.Euler(-14f, 0, 0));
            MeshTools.Box(root, new Vector3(-0.10f, 1.43f, front - 0.50f), new Vector3(0.52f, 0.32f, 0.34f), 0.08f, dash, Quaternion.Euler(-20f, 32f, 0));
            Cluster(new Vector3(eye.x, 1.59f, front - 0.555f), Quaternion.Euler(24f, 0, 0), dark);
            // 오른쪽 스위치판
            var panel = new GameObject("SwitchPanel").transform; panel.SetParent(root, false);
            panel.localPosition = new Vector3(-0.19f, 1.45f, front - 0.665f); panel.localRotation = Quaternion.Euler(20f, 32f, 0);
            for (int i = 0; i < 12; i++)
                MeshTools.Box(panel, new Vector3(-0.16f + (i % 6) * 0.064f, 0.045f - (i / 6) * 0.075f, 0f), new Vector3(0.05f, 0.055f, 0.02f), 0.008f, i == 2 ? redOff : dark);
            // 채점 단말기(작은 화면)와 적·녹 경광등
            MeshTools.Box(root, new Vector3(-0.06f, 1.69f, front - 0.50f), new Vector3(0.27f, 0.19f, 0.035f), 0.015f, dark, Quaternion.Euler(8f, 22f, 0));
            MeshTools.Box(root, new Vector3(-0.066f, 1.69f, front - 0.519f), new Vector3(0.23f, 0.15f, 0.004f), 0.002f, MeshKit.Unlit(new Color(0.12f, 0.26f, 0.36f)), Quaternion.Euler(8f, 22f, 0));
            MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(0.20f, 1.575f, front - 0.48f), new Vector3(0.085f, 0.03f, 0.085f), dark);
            okLamp = MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(0.20f, 1.645f, front - 0.48f), new Vector3(0.078f, 0.04f, 0.078f), greenOn).GetComponent<Renderer>();
            AlarmLamps = new[] { MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(0.20f, 1.727f, front - 0.48f), new Vector3(0.078f, 0.04f, 0.078f), redOff).GetComponent<Renderer>() };
            MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(0.20f, 1.77f, front - 0.48f), new Vector3(0.08f, 0.006f, 0.08f), dark);

            // 핸들
            var mount = new GameObject("SteeringWheelMount").transform; mount.SetParent(root, false);
            mount.localPosition = new Vector3(eye.x, 1.69f, front - 0.58f); mount.localRotation = Quaternion.Euler(-34f, 0, 0);
            steeringWheel = new GameObject("SteeringWheel").transform; steeringWheel.SetParent(mount, false);
            MeshTools.Obj("Rim", steeringWheel, MeshTools.Torus(0.225f, 0.0155f), dark, Vector3.zero, Quaternion.identity);
            MeshTools.Box(steeringWheel, new Vector3(0, -0.035f, 0), new Vector3(0.15f, 0.06f, 0.13f), 0.028f, dark);
            foreach (float a in new[] { 90f, -90f, 160f, -160f })
                MeshTools.Box(steeringWheel, Quaternion.Euler(0, a, 0) * new Vector3(0, -0.016f, 0.14f), new Vector3(0.028f, 0.014f, 0.17f), 0.006f, dark, Quaternion.Euler(-9f, a, 0));
            MeshTools.Box(steeringWheel, new Vector3(0, 0.014f, 0.225f), new Vector3(0.045f, 0.006f, 0.02f), 0.002f, MeshKit.Unlit(new Color(0.95f, 0.65f, 0.1f))); // 핸들 위치 표시
            MeshKit.Prim(PrimitiveType.Cylinder, mount, new Vector3(0, -0.28f, 0), new Vector3(0.07f, 0.24f, 0.07f), dark);

            // 기어 레버
            leverPivot = new GameObject("GearLever").transform; leverPivot.SetParent(root, false); leverPivot.localPosition = new Vector3(-0.30f, 1.0f, eye.z + 0.12f);
            MeshKit.Prim(PrimitiveType.Cylinder, leverPivot, new Vector3(0, 0.26f, 0), new Vector3(0.022f, 0.26f, 0.022f), MeshKit.Lit(new Color(0.6f, 0.6f, 0.6f), 0.8f));
            MeshKit.Prim(PrimitiveType.Sphere, leverPivot, new Vector3(0, 0.54f, 0), Vector3.one * 0.065f, dark);
            MeshTools.Box(root, new Vector3(-0.30f, 1.03f, eye.z + 0.12f), new Vector3(0.2f, 0.1f, 0.2f), 0.04f, dark);
            // 페달
            clutchP = Pedal(eye.x - 0.19f, dark); brakeP = Pedal(eye.x + 0.06f, dark); gasP = Pedal(eye.x + 0.24f, dark);

            // 운전석·승객석·파란 손잡이 봉
            Seat(new Vector3(eye.x, 1.0f, eye.z - 0.22f), dark);
            for (float z = 4.3f; z > -2.2f; z -= 0.95f)
                foreach (float x in new[] { -0.92f, -0.48f, 0.48f, 0.92f }) if (Mathf.Abs(z - s.Wheelbase) > 0.4f) Seat(new Vector3(x, 1.0f, z), seat);
            foreach (var p in new[] { new Vector2(0.42f, s.Wheelbase + 0.75f), new Vector2(-0.22f, eye.z - 0.75f), new Vector2(0.42f, 3.0f), new Vector2(-0.42f, 1.2f) })
                MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(p.x, 1.95f, p.y), new Vector3(0.035f, 0.97f, 0.035f), blue);
            MeshTools.Box(root, new Vector3(-0.68f, 1.42f, eye.z - 0.78f), new Vector3(0.9f, 0.8f, 0.03f), 0.01f, grey);
        }

        Transform Pedal(float x, Material m)
        {
            var t = new GameObject("Pedal").transform; t.SetParent(root, false); t.localPosition = new Vector3(x, 1.02f, front - 0.52f);
            MeshTools.Box(t, new Vector3(0, 0.09f, 0), new Vector3(0.08f, 0.17f, 0.018f), 0.006f, m, Quaternion.Euler(35f, 0, 0));
            return t;
        }

        void Seat(Vector3 p, Material m)
        {
            MeshTools.Box(root, p + new Vector3(0, 0.36f, 0), new Vector3(0.42f, 0.13f, 0.42f), 0.05f, m);
            MeshTools.Box(root, p + new Vector3(0, 0.70f, -0.2f), new Vector3(0.42f, 0.66f, 0.11f), 0.05f, m, Quaternion.Euler(-8f, 0, 0));
            MeshTools.Box(root, p + new Vector3(0, 0.16f, 0), new Vector3(0.12f, 0.32f, 0.26f), 0.02f, MeshKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.2f));
        }

        void Cluster(Vector3 pos, Quaternion rot, Material dark)
        {
            var c = new GameObject("Cluster").transform; c.SetParent(root, false); c.localPosition = pos; c.localRotation = rot;
            MeshTools.Box(c, Vector3.zero, new Vector3(0.60f, 0.20f, 0.02f), 0.01f, dark);
            speedNeedle = Gauge(c, -0.12f, 0.085f, 12); rpmNeedle = Gauge(c, 0.08f, 0.085f, 10); airNeedle = Gauge(c, 0.225f, 0.05f, 5);
            MeshKit.Text(root, "km/h", c.TransformPoint(new Vector3(-0.12f, -0.045f, -0.016f)), c.rotation, 0.018f, Color.white);
            MeshKit.Text(root, "rpm", c.TransformPoint(new Vector3(0.08f, -0.045f, -0.016f)), c.rotation, 0.018f, Color.white);
            MeshKit.Text(root, "AIR", c.TransformPoint(new Vector3(0.225f, -0.028f, -0.016f)), c.rotation, 0.014f, Color.white);
        }

        static Transform Gauge(Transform c, float x, float r, int ticks)
        {
            var tex = MeshTools.MakeTex(256, 256, (u, v) =>
            {
                float dx = u * 2f - 1f, dy = v * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 0.97f) return new Color(0.35f, 0.36f, 0.38f);
                float a = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = 위, 시계방향
                float k = (a + 125f) / 250f * ticks;
                bool tick = a > -127f && a < 127f && d > 0.74f && d < 0.90f && Mathf.Abs(k - Mathf.Round(k)) * 250f / ticks * Mathf.Deg2Rad * d < 0.022f;
                return tick ? new Color(0.95f, 0.95f, 0.95f) : new Color(0.015f, 0.016f, 0.02f);
            }, false);
            var g = new GameObject("Gauge").transform; g.SetParent(c, false); g.localPosition = new Vector3(x, 0, -0.012f);
            MeshKit.Prim(PrimitiveType.Quad, g, Vector3.zero, new Vector3(r * 2, r * 2, 1), MeshTools.Textured(tex, 0.3f));
            var n = new GameObject("Needle").transform; n.SetParent(g, false); n.localPosition = new Vector3(0, 0, -0.006f);
            MeshKit.Prim(PrimitiveType.Cube, n, new Vector3(0, r * 0.36f, 0), new Vector3(r * 0.05f, r * 0.86f, 0.002f), MeshKit.Unlit(new Color(1f, 0.25f, 0.1f)));
            return n;
        }

        // ───────────────────── 사이드미러(실시간 반사 화면) ─────────────────────
        void Mirrors()
        {
            var blk = MeshKit.Lit(new Color(0.04f, 0.04f, 0.045f), 0.45f);
            foreach (int sd in new[] { -1, 1 })
            {
                Vector3 c = new Vector3(sd * (hw + 0.27f), 2.18f, front + 0.10f);
                MeshTools.Box(root, c + new Vector3(-sd * 0.16f, 0.40f, -0.14f), new Vector3(0.045f, 0.045f, 0.46f), 0.018f, blk, Quaternion.Euler(0, sd * 48f, 0));
                // 거울면이 운전자 눈 쪽을 향하도록 조금 돌림
                Quaternion q = Quaternion.Euler(0, sd * 14f, 0);
                MirrorUnit(sd, c - q * new Vector3(0, 0, 0.05f), q, 0.28f, 0.62f, 0.11f, blk);
            }
        }

        public void SetMirrorTextures(Texture left, Texture right)
        {
            if (mirrorMats[0] != null) mirrorMats[0].mainTexture = left;
            if (mirrorMats[1] != null) mirrorMats[1].mainTexture = right;
        }

        // ───────────────────── 움직임 ─────────────────────
        static void SetLamps(List<Renderer> rs, bool on, Material onM, Material offM)
        {
            foreach (var r in rs) r.sharedMaterial = on ? onM : offM;
        }

        static void Dial(Transform n, float v) { n.localRotation = Quaternion.Euler(0, 0, 125f - 250f * Mathf.Clamp01(v)); }

        void LateUpdate()
        {
            if (bus == null) return;
            for (int i = 0; i < 2; i++) if (steerPivots[i] != null) steerPivots[i].localRotation = Quaternion.Euler(0, bus.WheelAngleDeg, 0);
            for (int i = 0; i < 4; i++) if (spinners[i] != null) spinners[i].localRotation = Quaternion.Euler(bus.WheelSpinDeg % 360f, 0, 0);
            if (steeringWheel != null) steeringWheel.localRotation = Quaternion.Euler(0, bus.SteerWheelDeg, 0);
            if (speedNeedle != null) Dial(speedNeedle, bus.SpeedKmh / 120f);
            if (rpmNeedle != null) Dial(rpmNeedle, bus.Rpm / Mathf.Max(3000f, s.MaxRpm));
            if (airNeedle != null) Dial(airNeedle, s.HasAirBrake ? bus.AirBar / 10f : (bus.EngineOn ? 0.52f : 0.08f));
            if (clutchP != null) clutchP.localRotation = Quaternion.Euler(bus.ClutchPedal * 22f, 0, 0);
            if (brakeP != null) brakeP.localRotation = Quaternion.Euler(bus.BrakePedal * 18f, 0, 0);
            if (gasP != null) gasP.localRotation = Quaternion.Euler(bus.Throttle * 18f, 0, 0);
            if (handbrakePivot != null)
                handbrakePivot.localRotation = Quaternion.Slerp(handbrakePivot.localRotation, Quaternion.Euler(bus.ParkingBrake ? -28f : -4f, 0, 0), 1f - Mathf.Exp(-14f * Time.deltaTime));
            if (leverPivot != null)
            {
                Quaternion targetRot;
                if (s.AutoTransmission)
                {
                    float pitch = -15f + bus.AutoSlot * 10f; // P(-15) → R(-5) → N(+5) → D(+15)
                    targetRot = Quaternion.Euler(pitch, 0, 0);
                }
                else
                {
                    int g = bus.Gear;
                    float gx = g == 0 ? 0f : (g < 0 ? -14f : ((g - 1) / 2 - 1) * 9f), gz = g == 0 ? 0f : (g < 0 ? 10f : (g % 2 == 1 ? 10f : -10f));
                    targetRot = Quaternion.Euler(gz, 0, -gx);
                }
                leverPivot.localRotation = Quaternion.Slerp(leverPivot.localRotation, targetRot, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }

            float wipeAng = Mathf.Sin(Mathf.Repeat(bus.WiperPhase, 1f) * Mathf.PI) * 74f;
            float wipeTilt = s.Style == VehicleStyle.Bus ? -7.4f : (s.Style == VehicleStyle.Truck ? -21f : -63f);
            for (int i = 0; i < wiperPivots.Count; i++)
                if (wiperPivots[i] != null) wiperPivots[i].localRotation = Quaternion.Euler(wipeTilt, 0f, wipeAng);

            bool blink = bus.BlinkOn;
            SetLamps(leftLamps, (bus.LeftSignal || bus.Hazard) && blink, ambOn, ambOff);
            SetLamps(rightLamps, (bus.RightSignal || bus.Hazard) && blink, ambOn, ambOff);
            SetLamps(brakeLamps, bus.BrakePedal > 0.05f, redOn, redOff);
            SetLamps(reverseLamps, bus.Gear < 0, whiteOn, whiteOff);
            SetLamps(headLamps, bus.Headlight, bus.HighBeam ? highBeamOn : whiteOn, whiteOff);
            SetLamps(highLamps, bus.Headlight && bus.HighBeam, highBeamOn, whiteOff);
            if (headSpotL != null && headSpotR != null)
            {
                headSpotL.enabled = headSpotR.enabled = bus.Headlight;
                if (bus.Headlight)
                {
                    float ang = bus.HighBeam ? 1.5f : 8f;
                    headSpotL.transform.localRotation = headSpotR.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
                    headSpotL.range = headSpotR.range = bus.HighBeam ? 55f : 28f;
                    headSpotL.intensity = headSpotR.intensity = bus.HighBeam ? 3.2f : 2.0f;
                }
            }
            if (okLamp != null) okLamp.sharedMaterial = bus.Belt && bus.EngineOn ? greenOn : greenOff;
        }
    }
}
