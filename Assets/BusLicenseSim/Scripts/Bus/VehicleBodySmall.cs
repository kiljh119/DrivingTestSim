using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 1종 보통 트럭과 2종 보통 승용차의 겉모습.
    /// 트럭: 시험장에서 쓰는 흰색 1톤 트럭(포터·봉고급). 곧게 선 앞면, 앞유리 바로 아래 큰 세로형 전조등, 짐칸 뒤쪽만 주황·초록.
    /// 승용차: 시험장에서 쓰는 노란색 소형 세단(엑센트·프라이드급). 둥근 지붕, 짧은 트렁크, 뒤로 찢어진 전조등.
    /// 제조사·기관 로고는 넣지 않는다.
    /// </summary>
    public partial class BusVisual
    {
        static readonly Color TruckWhite = new Color(0.90f, 0.91f, 0.90f);
        static readonly Color TextGreen = new Color(0.05f, 0.33f, 0.19f);
        static readonly Color DarkPlastic = new Color(0.10f, 0.105f, 0.115f);

        // ───────────────────── 도우미 ─────────────────────
        /// <summary>(x,y) 점들을 넘침 없이 부드럽게 잇는 곡선. k = x0,y0,x1,y1,… (x 오름차순)</summary>
        static float Curve(float[] k, float x)
        {
            int n = k.Length / 2;
            if (x <= k[0]) return k[1];
            if (x >= k[2 * n - 2]) return k[2 * n - 1];
            int i = 0; while (x > k[2 * i + 2]) i++;
            float h = k[2 * i + 2] - k[2 * i], t = (x - k[2 * i]) / h, d = (k[2 * i + 3] - k[2 * i + 1]) / h;
            float m0 = d, m1 = d;
            if (i > 0) m0 = Tangent((k[2 * i + 1] - k[2 * i - 1]) / (k[2 * i] - k[2 * i - 2]), d);
            if (i < n - 2) m1 = Tangent(d, (k[2 * i + 5] - k[2 * i + 3]) / (k[2 * i + 4] - k[2 * i + 2]));
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * k[2 * i + 1] + (t3 - 2 * t2 + t) * h * m0 + (-2 * t3 + 3 * t2) * k[2 * i + 3] + (t3 - t2) * h * m1;
        }
        static float Tangent(float a, float b) { return a * b <= 0f ? 0f : 2f * a * b / (a + b); }
        static float Smooth(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

        /// <summary>네 모서리(안아래·밖아래·밖위·안위) 안의 일부분.</summary>
        static Vector2[] Sub(Vector2[] q, float u0, float u1, float v0, float v1)
        {
            Func<float, float, Vector2> f = (u, v) => Vector2.Lerp(Vector2.Lerp(q[0], q[1], u), Vector2.Lerp(q[3], q[2], u), v);
            return new[] { f(u0, v0), f(u1, v0), f(u1, v1), f(u0, v1) };
        }

        /// <summary>차체 곡면을 그대로 따라가는 둥근 사각 조각(등화류). surf 는 (x,y) → 차체 표면.</summary>
        Renderer Patch(Vector2[] q, int sd, Func<float, float, Vector3> surf, int dir, float off, Material m, float round = 0.28f)
        {
            var g = new Surf(); const int n = 12;
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float a = i * 2f / n - 1f, b = j * 2f / n - 1f;
                    float u = a * Mathf.Sqrt(1f - round * b * b) * 0.5f + 0.5f, v = b * Mathf.Sqrt(1f - round * a * a) * 0.5f + 0.5f;
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(q[0], q[1], u), Vector2.Lerp(q[3], q[2], u), v);
                    const float e = 0.01f;
                    Vector3 c = surf(p.x, p.y), nr = Vector3.Cross(surf(p.x + e, p.y) - surf(p.x - e, p.y), surf(p.x, p.y + e) - surf(p.x, p.y - e)).normalized;
                    if (nr.z * dir < 0f) nr = -nr;
                    float dome = off + 0.006f * (1f - a * a) * (1f - b * b);
                    c += nr * dome; nr.x *= sd; c.x *= sd;
                    g.Add(c, nr, new Vector2(u, v));
                }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i; g.Quad(a, a + 1, a + n + 2, a + n + 1); }
            return MeshTools.Obj("Lamp", root, g.ToMesh(), m, Vector3.zero, Quaternion.identity).GetComponent<Renderer>();
        }

        void Turn(int sd, Renderer r) { (sd < 0 ? leftLamps : rightLamps).Add(r); }

        /// <summary>세로로 선 네모 판(짐칸 옆·뒤 도색).</summary>
        void Panel(Vector3 a, Vector3 b, Vector3 up, Vector3 nrm, Material m)
        {
            var g = new Surf();
            g.Add(a, nrm, new Vector2(0, 0)); g.Add(b, nrm, new Vector2(1, 0)); g.Add(b + up, nrm, new Vector2(1, 1)); g.Add(a + up, nrm, new Vector2(0, 1));
            g.Quad(0, 1, 2, 3);
            MeshTools.Obj("Panel", root, g.ToMesh(), m, Vector3.zero, Quaternion.identity);
        }

        // ═══════════════════════ 1종 보통: 흰색 1톤 트럭 ═══════════════════════
        const float TruckBase = 0.28f, TruckCorner = 0.21f, TruckRoofR = 0.13f;
        float truckRear; // 캡 뒷벽 z

        void BuildTruck()
        {
            truckRear = s.Wheelbase - 0.56f;
            BuildTruckCab();
            BuildTruckBed(truckRear - 0.06f);
            SmallWheels(true);
            BuildSmallInterior(true, truckRear);
            BuildSmallMirrors(true);
        }

        // 앞면 가운데의 z. 범퍼는 조금 나오고, 앞유리는 약 21도만 눕는다.
        float TruckFrontZ(float y)
        {
            float z = front - 0.05f;
            z += 0.05f * (1f - Smooth(0.55f, 0.61f, y)) - 0.05f * (1f - Smooth(0.26f, 0.36f, y));
            if (y > 0.60f) z -= 0.05f * Mathf.Clamp01((y - 0.60f) / 0.48f);
            if (y > 1.08f) z -= 0.34f * (y - 1.08f) / (s.Height - 1.08f);
            return z;
        }

        float TruckSideInset(float y)
        {
            if (y < 0.45f) return (0.45f - y) * 0.16f;
            if (y > 1.12f) return Mathf.Pow((y - 1.12f) / (s.Height - 1.12f), 1.4f) * 0.11f;
            return 0f;
        }

        float TruckRoofInset(float y)
        {
            float t = Mathf.Clamp01((y - (s.Height - TruckRoofR)) / TruckRoofR);
            return TruckRoofR * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)));
        }

        /// <summary>캡 겉면(오른쪽 반). a: 0 뒤 → 0.6 앞 모서리 시작 → 0.72 앞면 시작 → 1 앞면 가운데.</summary>
        Vector3 TruckShell(float a, float y)
        {
            float ri = TruckRoofInset(y), w = hw - TruckSideInset(y) - ri, zf = TruckFrontZ(y) - ri, r = TruckCorner;
            if (a <= 0.6f) return new Vector3(w, y, Mathf.Lerp(truckRear + ri * 0.4f, zf - r, a / 0.6f));
            if (a <= 0.72f)
            {
                float g = (a - 0.6f) / 0.12f * Mathf.PI * 0.5f;
                return new Vector3(w - r + Mathf.Cos(g) * r, y, zf - r + Mathf.Sin(g) * r);
            }
            float x = (w - r) * (1f - (a - 0.72f) / 0.28f);
            return new Vector3(x, y, zf + 0.03f * (1f - (x / (w - r)) * (x / (w - r))));
        }

        /// <summary>앞면 위의 점 (x≥0, y).</summary>
        Vector3 TruckFace(float x, float y)
        {
            float w = hw - TruckSideInset(y), zf = TruckFrontZ(y), r = TruckCorner, f = w - r;
            if (x <= f) return new Vector3(x, y, zf + 0.03f * (1f - (x / f) * (x / f)));
            float k = Mathf.Clamp01((x - f) / r);
            return new Vector3(x, y, zf - r * (1f - Mathf.Sqrt(1f - k * k)));
        }

        void BuildTruckCab()
        {
            const int na = 92; int ny = 44;
            float H = s.Height, arch = 0.42f;
            var tex = MeshTools.MakeTex(2048, 1024, (u, v) => PaintTruckCab(TruckShell(u, Mathf.Lerp(TruckBase, H, v)), u), false);
            foreach (int sd in new[] { 1, -1 })
            {
                var q = new Surf();
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= na; i++)
                    {
                        float a = i / (float)na;
                        float dz = TruckShell(a, 0.5f).z - s.Wheelbase, yb = TruckBase;
                        if (a <= 0.6f && Mathf.Abs(dz) < arch) yb = s.TireRadius + Mathf.Sqrt(arch * arch - dz * dz);
                        float y = j <= 16 ? Mathf.Lerp(yb, 0.95f, j / 16f)
                                : j <= 34 ? Mathf.Lerp(0.95f, H - TruckRoofR, (j - 16) / 18f)
                                : H - TruckRoofR + TruckRoofR * Mathf.Sin((j - 34) / 10f * Mathf.PI * 0.5f) * 0.9995f;
                        Vector3 p = TruckShell(a, y);
                        float a0 = Mathf.Max(0f, a - 0.004f), a1 = Mathf.Min(1f, a + 0.004f), y0 = y - 0.004f, y1 = Mathf.Min(H - 0.0002f, y + 0.004f);
                        Vector3 n = Vector3.Cross(TruckShell(a, y1) - TruckShell(a, y0), TruckShell(a1, y) - TruckShell(a0, y)).normalized;
                        if (Vector3.Dot(n, new Vector3(p.x, 0.2f, a > 0.6f ? 1f : 0f)) < 0f) n = -n;
                        if (i == na) n.x = 0f;
                        q.Add(new Vector3(p.x * sd, p.y, p.z), new Vector3(n.x * sd, n.y, n.z), new Vector2(a, Mathf.InverseLerp(TruckBase, H, y)));
                    }
                for (int j = 0; j < ny; j++) for (int i = 0; i < na; i++) { int a = j * (na + 1) + i; q.Quad(a, a + 1, a + na + 2, a + na + 1); }
                Skin("TruckCab", q.ToMesh(), tex, 0.72f);

                // 지붕
                var r = new Surf();
                for (int i = 0; i <= na; i++)
                {
                    Vector3 p = TruckShell(i / (float)na, H - 0.0001f);
                    for (int k = 0; k <= 4; k++)
                    {
                        float t = k / 4f;
                        r.Add(new Vector3(p.x * sd * (1f - t), H + 0.012f * t * (2f - t), p.z), new Vector3(sd * 0.06f * (1f - t), 1f, 0f), Vector2.zero);
                    }
                }
                for (int i = 0; i < na; i++) for (int k = 0; k < 4; k++) { int a = i * 5 + k; r.Quad(a, a + 1, a + 6, a + 5); }
                MeshTools.Obj("TruckRoof", root, r.ToMesh(), MeshKit.Lit(TruckWhite, 0.65f), Vector3.zero, Quaternion.identity);
                SmallArchTrim(sd, s.Wheelbase, arch);
            }

            // 뒷벽(뒷유리 포함)
            {
                var q = new Surf();
                for (int j = 0; j <= 30; j++)
                {
                    float y = Mathf.Lerp(0.45f, H - 0.001f, j / 30f); Vector3 p = TruckShell(0f, y);
                    q.Add(new Vector3(-p.x, y, p.z), Vector3.back, new Vector2(0.5f - p.x * 0.5f, j / 30f));
                    q.Add(new Vector3(p.x, y, p.z), Vector3.back, new Vector2(0.5f + p.x * 0.5f, j / 30f));
                }
                for (int j = 0; j < 30; j++) q.Quad(j * 2, j * 2 + 1, j * 2 + 3, j * 2 + 2);
                var t = MeshTools.MakeTex(512, 512, (u, v) =>
                {
                    float x = (u - 0.5f) * 2f, y = Mathf.Lerp(0.45f, H, v);
                    if (RR(x, y, -0.56f, 0.56f, 1.30f, 1.74f, 0.07f)) return RR(x, y, -0.53f, 0.53f, 1.33f, 1.71f, 0.05f) ? Pane(1.5f + y * 0.4f) : TrimBlack;
                    return TruckWhite;
                }, false);
                Skin("TruckBack", q.ToMesh(), t, 0.6f);
            }

            RoofCapSign(new Vector3(0, H + 0.095f, front - 0.85f), "1종보통 " + s.CarNo);

            foreach (int sd in new[] { -1, 1 })
            {
                // 앞유리 바로 아래 모서리를 감싸는 세로형 전조등: 위쪽 전조등, 아래쪽 방향지시등
                var q = new[] { V2(0.49f, 0.655f), V2(0.825f, 0.675f), V2(0.845f, 0.965f), V2(0.565f, 0.90f) };
                Patch(q, sd, TruckFace, 1, 0.002f, MeshKit.Lit(new Color(0.16f, 0.17f, 0.18f), 0.85f));
                headLamps.Add(Patch(Sub(q, 0.46f, 0.94f, 0.36f, 0.93f), sd, TruckFace, 1, 0.008f, whiteOff));
                highLamps.Add(Patch(Sub(q, 0.07f, 0.42f, 0.36f, 0.90f), sd, TruckFace, 1, 0.008f, whiteOff));
                Turn(sd, Patch(Sub(q, 0.07f, 0.93f, 0.07f, 0.29f), sd, TruckFace, 1, 0.008f, ambOff));
                Turn(sd, MeshTools.Box(root, new Vector3(sd * (hw + 0.002f), 0.92f, s.Wheelbase + 0.52f), new Vector3(0.022f, 0.045f, 0.10f), 0.01f, ambOff).GetComponent<Renderer>());
                Patch(new[] { V2(0.56f, 0.42f), V2(0.70f, 0.42f), V2(0.70f, 0.50f), V2(0.56f, 0.50f) }, sd, TruckFace, 1, 0.004f, MeshKit.Lit(new Color(0.62f, 0.63f, 0.64f), 0.85f)); // 안개등

                var wp = new GameObject("TruckWiper" + sd).transform; wp.SetParent(root, false);
                wp.localPosition = new Vector3(sd * 0.34f - 0.20f, 1.135f, TruckFace(0.3f, 1.135f).z + 0.025f);
                wp.localRotation = Quaternion.Euler(-21f, 0f, 0f);
                MeshTools.Box(wp, new Vector3(0.26f, 0.015f, 0f), new Vector3(0.54f, 0.014f, 0.012f), 0.004f, MeshKit.Lit(TrimBlack, 0.4f));
                wiperPivots.Add(wp);

                Label("운전면허시험장", new Vector3(sd * (hw + 0.006f), 0.86f, 2.98f), new Vector3(sd, 0, 0), 0.085f, TextGreen);
            }
            Plate(new Vector3(0, 0.44f, TruckFace(0f, 0.44f).z + 0.012f), Vector3.forward, "시험 " + s.CarNo);
            Label(s.CarNo.ToString(), new Vector3(0.30f, 1.0f, TruckFace(0.30f, 1.0f).z + 0.008f), new Vector3(0f, 0.1f, 1f), 0.15f, TextGreen);
        }

        static Vector2 V2(float x, float y) { return new Vector2(x, y); }

        Color PaintTruckCab(Vector3 p, float a)
        {
            float y = p.y, z = p.z, x = p.x;
            Color c = TruckWhite;
            if (y < 0.345f) return DarkPlastic; // 아래 테두리
            float w = hw - TruckSideInset(y);
            if (a < 0.66f)
            {
                // 문 이음선
                float df = TruckFrontZ(1.0f) - 0.17f - Mathf.Max(0f, y - 1.10f) * 0.42f, dr = truckRear + 0.09f; // 문 앞 끝(유리가 앞 모서리 가까이까지 와서 운전석에서 왼쪽 거울이 보인다)
                if (y > 0.40f && y < 1.86f && (Mathf.Abs(z - df) < 0.006f || Mathf.Abs(z - dr) < 0.006f)) c *= 0.55f;
                if (z > dr && z < df && (Mathf.Abs(y - 0.40f) < 0.005f || Mathf.Abs(y - 1.86f) < 0.005f)) c *= 0.55f;
                if (Mathf.Abs(y - 1.04f) < 0.010f && z < df && z > dr) c *= 0.90f; // 옆면 굴곡
                // 옆 유리: 앞쪽 아래가 한 단 내려간다
                float lo = Mathf.Lerp(1.20f, 1.11f, Smooth(2.95f, 3.10f, z)), hi = 1.80f;
                float zr = dr + 0.05f, zf = df - 0.045f;
                if (z > zr && z < zf && y > lo && y < hi)
                {
                    c = TrimBlack;
                    if (z > zr + 0.028f && z < zf - 0.028f && y > lo + 0.028f && y < hi - 0.028f && Mathf.Abs(z - (zf - 0.24f)) > 0.010f) c = Pane(1.5f + (y - 1.1f) * 1.1f);
                }
                if (RR(z, y, dr + 0.05f, dr + 0.19f, 0.985f, 1.025f, 0.014f)) c = TrimBlack; // 손잡이
            }
            if (a >= 0.60f)
            {
                if (Mathf.Abs(y - 0.605f) < 0.006f) c *= 0.5f;                  // 범퍼 이음선
                if (Mathf.Abs(y - 1.085f) < 0.004f) c *= 0.6f;                  // 앞 덮개 이음선
                if (RR(x, y, -1f, 0.46f, 0.755f, 0.835f, 0.02f))                // 전조등 사이 가는 그릴
                    c = Mathf.Abs(y - 0.795f) < 0.006f ? new Color(0.45f, 0.46f, 0.47f) : TrimBlack;
                if (RR(x, y, -1f, 0.48f, 0.375f, 0.52f, 0.03f))                 // 범퍼 공기구멍
                    c = Mathf.Repeat(y, 0.034f) < 0.012f ? new Color(0.20f, 0.21f, 0.22f) : TrimBlack;
                float gx = w - 0.075f;
                if (RR(x, y, -2f, gx, 1.115f, 1.845f, 0.07f))                   // 앞유리
                    c = RR(x, y, -2f, gx - 0.035f, 1.165f, 1.80f, 0.05f) ? Pane(1.4f + (y - 1.1f) * 1.3f) : TrimBlack;
            }
            c.a = c.a < 0.01f ? 0f : 1f;
            return c;
        }

        // 흰 짐칸. 뒤로 갈수록 초록 띠와 주황색
        Color PaintTruckBed(float z, float y)
        {
            float d = z - (rear + 0.62f + (y - 0.80f) * 1.1f);
            Color c = d < 0f ? Orange : (d < 0.10f ? Green : TruckWhite);
            if (y < 0.85f + Mathf.Clamp01((rear + 2.0f - z) / 2.0f) * 0.05f && z < rear + 2.0f) c = Green;
            if (Mathf.Repeat(y - 0.80f, 0.095f) < 0.012f) c *= 0.84f;           // 가로 골
            if (Mathf.Abs(Mathf.Repeat(z - rear, 0.60f) - 0.30f) < 0.012f) c *= 0.80f; // 세로 기둥
            if (y > 1.155f) c = c * 0.9f;
            c.a = c.a < 0.01f ? 0f : 1f;
            return c;
        }

        void BuildTruckBed(float bedFront)
        {
            float bedLen = bedFront - rear, zc = (bedFront + rear) * 0.5f, y0 = 0.80f, hh = 0.38f;
            var frameMat = MeshKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.25f);
            var deckMat = MeshKit.Lit(new Color(0.42f, 0.43f, 0.44f), 0.18f);
            var guardMat = MeshKit.Lit(new Color(0.62f, 0.64f, 0.66f), 0.55f);
            var gateMat = MeshKit.Lit(TruckWhite, 0.5f);

            foreach (int sd in new[] { -1, 1 })
            {
                MeshTools.Box(root, new Vector3(sd * 0.38f, 0.54f, zc + 0.4f), new Vector3(0.10f, 0.16f, bedLen + 0.8f), 0.02f, frameMat);
                float gz0 = 0.56f, gz1 = s.Wheelbase - 0.62f;
                MeshTools.Box(root, new Vector3(sd * (hw - 0.05f), 0.46f, (gz0 + gz1) * 0.5f), new Vector3(0.04f, 0.07f, gz1 - gz0), 0.015f, guardMat);
                MeshTools.Box(root, new Vector3(sd * (hw - 0.05f), 0.34f, (gz0 + gz1) * 0.5f), new Vector3(0.04f, 0.07f, gz1 - gz0), 0.015f, guardMat);
                MeshTools.Box(root, new Vector3(sd * (hw - 0.18f), 0.70f, 0f), new Vector3(0.38f, 0.03f, 0.90f), 0.012f, frameMat);
                MeshTools.Box(root, new Vector3(sd * (hw - 0.18f), 0.42f, -0.46f), new Vector3(0.36f, 0.40f, 0.02f), 0.008f, frameMat);
            }
            var tankProf = new[] { P(-0.34f, 0.01f), P(-0.34f, 0.17f), P(0.34f, 0.17f), P(0.34f, 0.01f) };
            MeshTools.Obj("FuelTank", root, MeshTools.Lathe(tankProf, 24), frameMat, new Vector3(0.55f, 0.47f, 1.12f), Quaternion.Euler(0, 90, 0));
            MeshTools.Box(root, new Vector3(-0.56f, 0.48f, 1.12f), new Vector3(0.34f, 0.28f, 0.56f), 0.04f, frameMat);

            // 바닥, 옆문·뒷문
            MeshTools.Box(root, new Vector3(0, 0.76f, zc), new Vector3(hw * 2f - 0.02f, 0.08f, bedLen), 0.02f, deckMat);
            var sideTex = MeshTools.MakeTex(1024, 256, (u, v) => PaintTruckBed(rear + u * bedLen, y0 + v * hh), false);
            var rearTex = MeshTools.MakeTex(512, 256, (u, v) =>
            {
                float y = y0 + v * hh; Color c = v < 0.24f ? Green : Orange;
                if (Mathf.Repeat(y - 0.80f, 0.095f) < 0.012f) c *= 0.86f;
                if (Mathf.Abs(Mathf.Abs(u - 0.5f) - 0.42f) < 0.010f) c *= 0.7f;
                c.a = c.a < 0.01f ? 0f : 1f; return c;
            }, false);
            Material sideMat = MeshTools.Textured(sideTex, 0.5f), rearMat = MeshTools.Textured(rearTex, 0.5f);
            foreach (int sd in new[] { -1, 1 })
            {
                MeshTools.Box(root, new Vector3(sd * (hw - 0.025f), y0 + hh * 0.5f, zc), new Vector3(0.045f, hh, bedLen), 0.008f, gateMat);
                Panel(new Vector3(sd * (hw + 0.001f), y0, rear), new Vector3(sd * (hw + 0.001f), y0, bedFront), Vector3.up * hh, new Vector3(sd, 0, 0), sideMat);
                Label("기능시험 " + s.CarNo, new Vector3(sd * (hw + 0.005f), 1.0f, zc + 0.30f), new Vector3(sd, 0, 0), 0.10f, TextGreen);
            }
            MeshTools.Box(root, new Vector3(0, y0 + hh * 0.5f, rear + 0.025f), new Vector3(hw * 2f - 0.02f, hh, 0.045f), 0.008f, gateMat);
            Panel(new Vector3(hw - 0.005f, y0, rear), new Vector3(-hw + 0.005f, y0, rear), Vector3.up * hh, Vector3.back, rearMat);
            Label("운전면허시험장", new Vector3(0, 1.03f, rear - 0.005f), Vector3.back, 0.11f, new Color(0.15f, 0.13f, 0.08f));

            // 캡 뒤 보호대
            foreach (float x in new[] { -(hw - 0.06f), -0.28f, 0.28f, hw - 0.06f })
                MeshTools.Box(root, new Vector3(x, 1.32f, bedFront - 0.03f), new Vector3(0.045f, 1.05f, 0.045f), 0.02f, gateMat);
            foreach (float y in new[] { 1.28f, 1.56f, 1.83f })
                MeshTools.Box(root, new Vector3(0, y, bedFront - 0.03f), new Vector3(hw * 2f - 0.08f, 0.04f, 0.04f), 0.018f, gateMat);

            // 뒤 범퍼·번호판·등
            MeshTools.Box(root, new Vector3(0, 0.44f, rear + 0.05f), new Vector3(hw * 2f - 0.24f, 0.12f, 0.08f), 0.02f, frameMat);
            Plate(new Vector3(0, 0.60f, rear + 0.02f), Vector3.back, "시험 " + s.CarNo);
            foreach (int sd in new[] { -1, 1 })
            {
                float x = sd * (hw - 0.26f), z = rear + 0.03f;
                MeshTools.Box(root, new Vector3(x, 0.62f, z), new Vector3(0.38f, 0.14f, 0.06f), 0.02f, TrimBlackMat);
                Turn(sd, MeshTools.Box(root, new Vector3(x + sd * 0.115f, 0.62f, z - 0.02f), new Vector3(0.115f, 0.11f, 0.04f), 0.015f, ambOff).GetComponent<Renderer>());
                brakeLamps.Add(MeshTools.Box(root, new Vector3(x, 0.62f, z - 0.02f), new Vector3(0.115f, 0.11f, 0.04f), 0.015f, redOff).GetComponent<Renderer>());
                reverseLamps.Add(MeshTools.Box(root, new Vector3(x - sd * 0.115f, 0.62f, z - 0.02f), new Vector3(0.10f, 0.11f, 0.04f), 0.015f, whiteOff).GetComponent<Renderer>());
            }
        }

        // ═══════════════════════ 2종 보통: 노란색 소형 세단 ═══════════════════════
        // 길이 방향 높이 (뒤 끝 -0.97, 뒷바퀴 0, 앞바퀴 2.57, 앞 끝 3.40)
        static readonly float[] SdTop = { -0.97f, 0.945f, -0.88f, 0.995f, -0.50f, 1.045f, -0.10f, 1.245f, 0.36f, 1.405f, 0.90f, 1.455f, 1.38f, 1.425f, 1.85f, 1.215f, 2.28f, 0.995f, 2.65f, 0.935f, 3.05f, 0.855f, 3.28f, 0.785f, 3.40f, 0.735f };
        static readonly float[] SdBelt = { -0.97f, 0.885f, -0.50f, 0.945f, 0.60f, 0.925f, 2.20f, 0.875f, 2.80f, 0.815f, 3.20f, 0.735f, 3.40f, 0.675f };
        static readonly float[] SdRoofW = { -0.97f, 0.66f, -0.50f, 0.68f, 0.36f, 0.555f, 0.90f, 0.570f, 1.38f, 0.565f, 2.28f, 0.685f, 2.80f, 0.70f, 3.40f, 0.60f };
        const float SdArch = 0.365f;
        const int SdJ = 36; // 단면 점 수 - 1

        float SdHalf(float zs)
        {
            float f = Mathf.Clamp01((zs - (front - 0.55f)) / 0.55f), r = Mathf.Clamp01((rear + 0.5f - zs) / 0.5f);
            return hw * (1f - 0.13f * f * f - 0.08f * r * r);
        }
        float SdBow(float x, int dir) { return (dir > 0 ? 0.34f : 0.22f) * Mathf.Pow(Mathf.Abs(x) / hw, 2.6f); }
        static float SdRake(float y, int dir)
        {
            return dir > 0 ? 0.12f * Mathf.Pow(Mathf.Clamp01((y - 0.44f) / 0.31f), 1.5f) + 0.05f * (1f - Smooth(0.20f, 0.34f, y))
                           : 0.07f * Mathf.Pow(Mathf.Clamp01((y - 0.58f) / 0.38f), 1.4f) + 0.05f * (1f - Smooth(0.22f, 0.36f, y));
        }
        /// <summary>앞(dir 1)·뒤(dir -1) 끝 면 위의 점.</summary>
        Vector3 SdFace(float x, float y, int dir)
        {
            return new Vector3(x, y, dir > 0 ? front - SdBow(x, 1) - SdRake(y, 1) : rear + SdBow(x, -1) + SdRake(y, -1));
        }

        /// <summary>zs 자리의 단면 오른쪽 반. 아래(문턱) → 어깨 → 창 → 지붕 가운데. w = 조절점 번호(0..10).</summary>
        Vector4[] SdSection(float zs)
        {
            float w = SdHalf(zs), yT = Curve(SdTop, zs), yS = Curve(SdBelt, zs), yb = 0.20f;
            float wf = Smooth(front - 1.0f, front, zs), wr = Smooth(rear + 0.75f, rear, zs);
            float zSide = zs - (SdBow(w, 1) + SdRake(0.5f, 1)) * wf + (SdBow(w, -1) + SdRake(0.5f, -1)) * wr;
            foreach (float c in new[] { 0f, s.Wheelbase })
            {
                float d = zSide - c;
                if (Mathf.Abs(d) < SdArch) yb = Mathf.Max(yb, s.TireRadius + Mathf.Sqrt(SdArch * SdArch - d * d));
            }
            float yE = Mathf.Max(yT - 0.055f, yS + 0.024f), wR = Mathf.Min(Curve(SdRoofW, zs), w - 0.10f), x5 = w - 0.080f, y5 = yS + 0.016f;
            var p = new List<Vector4>
            {
                new Vector4(w - 0.055f, yb, 0, 0), new Vector4(w - 0.014f, yb + 0.06f, 0, 1), new Vector4(w, Mathf.Lerp(yb, yS, 0.45f), 0, 2),
                new Vector4(w - 0.008f, Mathf.Lerp(yb, yS, 0.82f), 0, 3), new Vector4(w - 0.032f, yS - 0.006f, 0, 4), new Vector4(x5, y5, 0, 5),
                new Vector4(Mathf.Lerp(x5, wR, 0.5f) + 0.018f, Mathf.Lerp(y5, yE, 0.5f), 0, 6), new Vector4(wR, yE, 0, 7),
                new Vector4(wR * 0.86f, yT - 0.020f, 0, 8), new Vector4(wR * 0.5f, yT - 0.005f, 0, 9), new Vector4(0f, yT, 0, 10)
            };
            for (int k = 0; k < 2; k++) // 모서리 깎기로 둥글게
            {
                var q = new List<Vector4> { p[0] };
                for (int i = 0; i < p.Count - 1; i++) { q.Add(Vector4.Lerp(p[i], p[i + 1], 0.25f)); q.Add(Vector4.Lerp(p[i], p[i + 1], 0.75f)); }
                q.Add(p[p.Count - 1]);
                p = q;
            }
            var o = new Vector4[SdJ + 1];
            for (int j = 0; j <= SdJ; j++)
            {
                float t = j * (p.Count - 1f) / SdJ; int i = Mathf.Min((int)t, p.Count - 2);
                Vector4 v = Vector4.Lerp(p[i], p[i + 1], t - i);
                v.z = zs - (SdBow(v.x, 1) + SdRake(v.y, 1)) * wf + (SdBow(v.x, -1) + SdRake(v.y, -1)) * wr;
                o[j] = v;
            }
            return o;
        }

        Vector3 SdCapNormal(float x, float y, int dir)
        {
            const float e = 0.004f;
            var n = new Vector3((SdBow(x + e, dir) - SdBow(x - e, dir)) / (2 * e), (SdRake(y + e, dir) - SdRake(y - e, dir)) / (2 * e), 1f).normalized;
            n.z *= dir;
            return n;
        }

        void BuildSedan()
        {
            BuildSedanBody();
            SmallWheels(false);
            BuildSmallInterior(false, 0.36f);
            BuildSmallMirrors(false);
        }

        void BuildSedanBody()
        {
            const int nz = 150;
            var T = new Vector4[nz + 1][];
            for (int i = 0; i <= nz; i++) T[i] = SdSection(Mathf.Lerp(rear, front, i / (float)nz));

            var tex = MeshTools.MakeTex(2048, 1024, (u, v) =>
            {
                float fi = u * nz, fj = v * SdJ; int i = Mathf.Min((int)fi, nz - 1), j = Mathf.Min((int)fj, SdJ - 1);
                Vector4 p = Vector4.Lerp(Vector4.Lerp(T[i][j], T[i + 1][j], fi - i), Vector4.Lerp(T[i][j + 1], T[i + 1][j + 1], fi - i), fj - j);
                return PaintSedan(p, Mathf.Lerp(rear, front, u));
            }, false);
            foreach (int sd in new[] { 1, -1 })
            {
                var q = new Surf();
                for (int i = 0; i <= nz; i++)
                    for (int j = 0; j <= SdJ; j++)
                    {
                        Vector4 a = T[Mathf.Max(0, i - 1)][j], b = T[Mathf.Min(nz, i + 1)][j], c = T[i][Mathf.Max(0, j - 1)], d = T[i][Mathf.Min(SdJ, j + 1)], p = T[i][j];
                        Vector3 n = Vector3.Cross((Vector3)(d - c), (Vector3)(b - a)).normalized;
                        if (Vector3.Dot(n, new Vector3(p.x, p.w > 6f ? 1f : 0.05f, 0f)) < 0f) n = -n;
                        if (j == SdJ) n.x = 0f;
                        if (i == 0) n = (n + SdCapNormal(p.x, p.y, -1)).normalized;
                        if (i == nz) n = (n + SdCapNormal(p.x, p.y, 1)).normalized;
                        q.Add(new Vector3(p.x * sd, p.y, p.z), new Vector3(n.x * sd, n.y, n.z), new Vector2(i / (float)nz, j / (float)SdJ));
                    }
                for (int i = 0; i < nz; i++) for (int j = 0; j < SdJ; j++) { int a = i * (SdJ + 1) + j; q.Quad(a, a + 1, a + SdJ + 2, a + SdJ + 1); }
                Skin("SedanBody", q.ToMesh(), tex, 0.80f);
                SmallArchTrim(sd, 0f, SdArch);
                SmallArchTrim(sd, s.Wheelbase, SdArch);
            }
            SedanCap(T[nz], 1, PaintSedanFront);
            SedanCap(T[0], -1, PaintSedanRear);
            MeshTools.Box(root, new Vector3(0, 0.29f, (front + rear) * 0.5f), new Vector3(1.22f, 0.16f, s.Length - 0.7f), 0.05f, TrimBlackMat);

            RoofCapSign(new Vector3(0, s.Height + 0.085f, 0.95f), "2종보통 " + s.CarNo);
            Plate(new Vector3(0, 0.50f, SdFace(0, 0.50f, 1).z + 0.014f), Vector3.forward, "시험 " + s.CarNo);
            Plate(new Vector3(0, 0.715f, SdFace(0, 0.715f, -1).z - 0.012f), Vector3.back, "시험 " + s.CarNo);
            Func<float, float, Vector3> ff = (x, y) => SdFace(x, y, 1), rf = (x, y) => SdFace(x, y, -1);
            var lens = MeshKit.Lit(new Color(0.20f, 0.21f, 0.23f), 0.9f);
            foreach (int sd in new[] { -1, 1 })
            {
                // 전조등: 그릴 옆에서 시작해 모서리를 돌아 펜더까지 한 덩어리로 이어진다(펜더 쪽은 PaintSedan 에서 칠한다)
                var h = new[] { V2(0.335f, 0.560f), V2(0.737f, 0.584f), V2(0.737f, 0.682f), V2(0.375f, 0.634f) };
                Patch(h, sd, ff, 1, 0.003f, lens, 0.04f);
                headLamps.Add(Patch(Sub(h, 0.46f, 0.76f, 0.12f, 0.90f), sd, ff, 1, 0.008f, whiteOff, 0.12f));
                highLamps.Add(Patch(Sub(h, 0.10f, 0.43f, 0.16f, 0.86f), sd, ff, 1, 0.008f, whiteOff, 0.12f));
                Turn(sd, Patch(Sub(h, 0.79f, 0.99f, 0.12f, 0.90f), sd, ff, 1, 0.008f, ambOff, 0.08f));
                Patch(new[] { V2(0.53f, 0.345f), V2(0.62f, 0.345f), V2(0.62f, 0.415f), V2(0.53f, 0.415f) }, sd, ff, 1, 0.004f, MeshKit.Lit(new Color(0.66f, 0.67f, 0.68f), 0.85f)); // 안개등
                Turn(sd, MeshTools.Box(root, new Vector3(sd * (hw + 0.002f), 0.70f, s.Wheelbase - 0.47f), new Vector3(0.016f, 0.028f, 0.075f), 0.007f, ambOff).GetComponent<Renderer>());

                // 모서리를 감싸는 후미등
                var t = new[] { V2(0.445f, 0.712f), V2(0.780f, 0.706f), V2(0.775f, 0.860f), V2(0.495f, 0.866f) };
                Patch(t, sd, rf, -1, 0.003f, MeshKit.Lit(new Color(0.30f, 0.03f, 0.03f), 0.9f), 0.05f);
                brakeLamps.Add(Patch(Sub(t, 0.03f, 0.98f, 0.47f, 0.95f), sd, rf, -1, 0.008f, redOff, 0.07f));
                Turn(sd, Patch(Sub(t, 0.46f, 0.98f, 0.06f, 0.43f), sd, rf, -1, 0.008f, ambOff, 0.07f));
                reverseLamps.Add(Patch(Sub(t, 0.04f, 0.43f, 0.06f, 0.43f), sd, rf, -1, 0.008f, whiteOff, 0.07f));

                var wp = new GameObject("SedanWiper" + sd).transform; wp.SetParent(root, false);
                wp.localPosition = new Vector3(sd * 0.28f - 0.16f, 0.990f, 2.285f);
                wp.localRotation = Quaternion.Euler(-63f, 0f, 0f);
                MeshTools.Box(wp, new Vector3(0.25f, 0.012f, 0f), new Vector3(0.50f, 0.012f, 0.010f), 0.004f, TrimBlackMat);
                wiperPivots.Add(wp);

                Label("운전면허시험장", new Vector3(sd * (hw + 0.006f), 0.60f, 1.28f), new Vector3(sd, 0, 0), 0.075f, TextGreen);
                // 뒤 펜더의 흰 번호표
                MeshTools.Box(root, new Vector3(sd * (hw - 0.020f), 0.775f, -0.50f), new Vector3(0.012f, 0.13f, 0.15f), 0.004f, MeshKit.Lit(new Color(0.93f, 0.94f, 0.93f), 0.4f));
                Label(s.CarNo.ToString(), new Vector3(sd * (hw - 0.012f), 0.775f, -0.50f), new Vector3(sd, 0, 0), 0.085f, TextGreen);
            }
            brakeLamps.Add(MeshTools.Box(root, new Vector3(0, Curve(SdTop, 0.33f) - 0.004f, 0.33f), new Vector3(0.26f, 0.025f, 0.04f), 0.01f, redOff).GetComponent<Renderer>());
        }

        void SedanCap(Vector4[] sec, int dir, Func<float, float, Color> paint)
        {
            var q = new Surf(); const int nx = 40;
            for (int j = 0; j <= SdJ; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float t = i * 2f / nx - 1f, x = t * sec[j].x, y = sec[j].y;
                    Vector3 n = SdCapNormal(x, y, dir);
                    // 가장자리는 옆면과 섞어 모서리가 부드럽게 이어지게
                    Vector3 side = new Vector3(Mathf.Sign(t) * (sec[j].w < 5f ? 1f : 0.2f), sec[j].w < 5f ? 0.1f : 1f, 0f);
                    n = Vector3.Slerp(n, (n + side * 0.8f).normalized, Mathf.Pow(Mathf.Abs(t), 10f));
                    q.Add(SdFace(x, y, dir), n, new Vector2(x / (2f * hw) + 0.5f, y));
                }
            for (int j = 0; j < SdJ; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i; q.Quad(a, a + 1, a + nx + 2, a + nx + 1); }
            var tex = MeshTools.MakeTex(1024, 1024, (u, v) => paint(Mathf.Abs(u - 0.5f) * 2f * hw, v), false);
            MeshTools.Obj(dir > 0 ? "SedanFront" : "SedanRear", root, q.ToMesh(), MeshTools.Textured(tex, 0.80f), Vector3.zero, Quaternion.identity);
        }

        Color PaintSedanFront(float x, float y)
        {
            Color c = ExamYellow;
            if (y < 0.262f) return DarkPlastic;
            if (RR(x, y, -1f, 0.29f, 0.590f, 0.632f, 0.015f)) c = Mathf.Abs(y - 0.611f) < 0.005f ? new Color(0.62f, 0.63f, 0.64f) : TrimBlack; // 위쪽 가는 그릴
            float hex = 0.47f - Mathf.Abs(y - 0.375f) * 0.9f;                   // 아래쪽 육각 그릴
            if (y > 0.285f && y < 0.465f && x < hex)
                c = (Mathf.Repeat(x * 22f, 1f) < 0.16f || Mathf.Repeat(y * 34f, 1f) < 0.22f) ? new Color(0.17f, 0.18f, 0.19f) : TrimBlack;
            if (RR(x, y, 0.505f, 0.66f, 0.325f, 0.435f, 0.03f)) c = TrimBlack;  // 안개등 자리
            if (Mathf.Abs(y - 0.690f) < 0.004f && x < 0.42f) c *= 0.6f;         // 보닛 끝선
            c.a = c.a < 0.01f ? 0f : 1f;
            return c;
        }

        Color PaintSedanRear(float x, float y)
        {
            Color c = ExamYellow;
            if (y < 0.30f) return DarkPlastic;
            if (RR(x, y, -1f, 0.31f, 0.635f, 0.80f, 0.03f)) c *= 0.86f;         // 번호판 자리
            if (Mathf.Abs(y - 0.600f) < 0.005f) c *= 0.55f;                     // 범퍼와 트렁크 이음선
            if (RR(x, y, 0.52f, 0.66f, 0.40f, 0.43f, 0.012f)) c = new Color(0.45f, 0.04f, 0.04f); // 반사판
            c.a = c.a < 0.01f ? 0f : 1f;
            return c;
        }

        Color PaintSedan(Vector4 p, float zs)
        {
            float y = p.y, z = p.z, k = p.w;
            Color c = ExamYellow;
            if (y < 0.235f) return DarkPlastic;
            float yS = Curve(SdBelt, zs), yT = Curve(SdTop, zs), yE = yT - 0.055f;
            if (k < 4.6f)
            {
                // 뒤로 갈수록 올라가는 옆면 굴곡
                float crease = Mathf.Lerp(0.80f, 0.60f, Mathf.InverseLerp(-0.6f, 2.3f, z));
                if (z > -0.75f && z < 2.75f && y < crease && y > crease - 0.05f) c *= Mathf.Lerp(0.86f, 1f, (crease - y) / 0.05f);
                // 문 이음선
                bool body = y > 0.27f;
                float f0 = 2.09f + (y - 0.6f) * 0.06f, f1 = 1.02f, f2 = y > 0.62f ? -0.06f : Mathf.Lerp(0.36f, -0.06f, Smooth(0.30f, 0.64f, y));
                if (body && (Mathf.Abs(z - f0) < 0.0055f || Mathf.Abs(z - f1) < 0.0055f || Mathf.Abs(z - f2) < 0.0065f)) c *= 0.5f;
                if (z > f2 && z < f0 && Mathf.Abs(y - 0.275f) < 0.005f) c *= 0.5f;
                if (RR(z, y, 1.09f, 1.25f, yS - 0.115f, yS - 0.080f, 0.016f) || RR(z, y, 0.03f, 0.19f, yS - 0.115f, yS - 0.080f, 0.016f)) c = new Color(0.72f, 0.54f, 0.07f);
            }
            // 전조등이 펜더 쪽으로 이어지는 부분
            if (zs > front - 0.42f && k > 2.2f && k < 4.7f)
            {
                float t = (zs - (front - 0.42f)) / 0.42f, mid = Mathf.Lerp(yS - 0.030f, 0.633f, t), half = 0.050f * Mathf.Pow(t, 0.7f);
                if (Mathf.Abs(y - mid) < half) c = Mathf.Abs(y - mid) > half - 0.007f ? TrimBlack : Color.Lerp(new Color(0.20f, 0.21f, 0.23f), new Color(0.62f, 0.64f, 0.66f), Smooth(0.25f, 0.6f, t) * (1f - Smooth(0.86f, 0.93f, t)));
            }
            if (zs < rear + 0.13f && k > 1.5f && k < 4.8f && y > 0.705f + (zs - rear) * 0.35f && y < 0.860f) c = new Color(0.32f, 0.03f, 0.03f); // 후미등 옆면
            // 옆 유리
            if (k > 4.4f && k < 7.3f && z > -0.36f && z < 2.10f && y > yS + 0.030f && y < yE - 0.012f)
            {
                c = TrimBlack;
                if (z > -0.30f && z < 2.04f && y > yS + 0.050f && y < yE - 0.036f && Mathf.Abs(z - 1.02f) > 0.045f && Mathf.Abs(z - 0.10f) > 0.014f) c = Pane(1.4f + (y - yS) * 2.0f);
            }
            // 앞유리·뒷유리
            if (k > 7.45f && z > 1.47f && z < 2.27f) c = k > 7.62f && z > 1.52f && z < 2.21f ? Pane(1.6f + (2.2f - z)) : TrimBlack;
            if (k > 7.45f && z > -0.44f && z < 0.36f) c = k > 7.62f && z > -0.39f && z < 0.31f ? Pane(1.7f + (z + 0.4f) * 0.6f) : TrimBlack;
            // 보닛·트렁크 이음선
            if (z > 2.31f && Mathf.Abs(k - 5.75f) < 0.05f) c *= 0.55f;
            if (z < -0.49f && Mathf.Abs(k - 5.9f) < 0.06f) c *= 0.55f;
            if (Mathf.Abs(z - 2.31f) < 0.010f && k > 5.7f) c = TrimBlack;
            c.a = c.a < 0.01f ? 0f : 1f;
            return c;
        }
    }
}
