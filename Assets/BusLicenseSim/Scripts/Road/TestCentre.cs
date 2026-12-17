using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 용인운전면허시험장 안의 장내 코스 밖 시설. 위성사진을 보고 위치를 옮겼다(좌표는 도로주행 지도 기준 m).
    /// 이륜차 코스, 유리 지붕 차고, 주차된 차, 정문과 출발 장소. 높이와 색은 어림한 것이다.
    /// </summary>
    public partial class CourseBuilder
    {
        Vector3 On(Vector2 p, float up) { return Geo.To3(p, R.Ground(p) + up); }

        static readonly Vector2 GateP = new Vector2(5.5f, -56.5f); // 본관 동쪽 벽의 남쪽 끝
        /// <summary>도로주행 출발 장소: 본관과 주차장 사이, 초록 바닥에 둥근 반투명 지붕. 남쪽 정문으로 나간다(위성사진, 공단 A·C코스 영상).</summary>
        void StartPlace(System.Action<MeshB, Vector2[], float, float, float> strip)
        {
            const float ga = 18f * Mathf.Deg2Rad; Vector2 ex = Geo.Right(ga), ey = Geo.Fwd(ga); System.Func<float, float, Vector2> Q = (e, v) => GateP + ex * e + ey * v; System.Func<float, float, float, Vector3> Q3 = (e, v, h) => On(Q(e, v), h);
            var green = new MeshB(); var pave = new MeshB(); var curb = new MeshB(); var roof = new MeshB(); var steel = new MeshB(); var fenceW = new MeshB(); var mesh = new MeshB(); var blue = new MeshB(); var wood = new MeshB(); var dark = new MeshB(); var yel = new MeshB(); var pil = new MeshB();
            const float eL = 4.7f, eR = 12.7f, v0 = 10f, v1 = 27.5f; // 통로 왼쪽·오른쪽 연석, 지붕의 앞뒤 끝
            for (int gi = 0; gi < 12; gi++) for (int gj = 0; gj < 13; gj++) { float e0 = Mathf.Lerp(eL + 0.1f, eR - 0.1f, gi / 12f), e1 = Mathf.Lerp(eL + 0.1f, eR - 0.1f, (gi + 1) / 12f), w0 = Mathf.Lerp(v0 - 1f, v1 + 1f, gj / 13f), w1 = Mathf.Lerp(v0 - 1f, v1 + 1f, (gj + 1) / 13f); Face(green, Q3(e0, w0, 0.02f), Q3(e1, w0, 0.02f), Q3(e1, w1, 0.02f), Q3(e0, w1, 0.02f), Vector3.up, UV1); }
            strip(pave, new[] { Q(3.3f, -3.4f), Q(3.3f, v0) }, 2.5f, 0f, 0.14f); strip(green, new[] { Q(3.3f, v0), Q(3.3f, v1) }, 2.5f, 0f, 0.14f);
            foreach (float e in new[] { eL, eR }) { strip(curb, new[] { Q(e, -3.4f), Q(e, v1) }, 0.2f, 0f, 0.16f); strip(yel, new[] { Q(e + (e < 8f ? 0.45f : -0.45f), -4f), Q(e + (e < 8f ? 0.45f : -0.45f), v1) }, 0.12f, 0.022f, 0.006f); }
            // 둥근 지붕: 청록 반투명 판, 1.1 m 마다 흰 살, 4.4 m 마다 위가 굽은 기둥
            const int n = 14; const float rc = (eL + eR) * 0.5f, rw = (eR - eL) * 0.5f + 0.7f, h0 = 2.75f, rise = 1.25f; System.Func<int, float, Vector3> at = (i, v) => { float a = Mathf.PI * i / n; return Q3(rc - Mathf.Cos(a) * rw, v, h0 + Mathf.Sin(a) * rise); };
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / n; Vector3 up = Geo.To3(ex * -Mathf.Cos(a), Mathf.Sin(a) * 2f);
                for (float v = v0; v < v1 - 0.1f; v += 3.5f) { Face(roof, at(i, v), at(i, v + 3.5f), at(i + 1, v + 3.5f), at(i + 1, v), up, UV1); Face(roof, at(i, v), at(i, v + 3.5f), at(i + 1, v + 3.5f), at(i + 1, v), -up, UV1); }
                for (float v = v0; v <= v1 + 0.05f; v += 1.09f) Beam(steel, at(i, v) - Vector3.up * 0.05f, at(i + 1, v) - Vector3.up * 0.05f, 0.05f, 0.05f);
            }
            for (int i = 2; i < n; i += 3) Beam(steel, at(i, v0) - Vector3.up * 0.1f, at(i, v1) - Vector3.up * 0.1f, 0.05f, 0.05f);
            for (float v = v0 + 0.2f; v < v1; v += 4.3f) foreach (float sd in new[] { -1f, 1f })
                { float e = rc + sd * (rw - 0.35f); Cyl(steel, Q3(e, v, 0f), 0.055f, 2.2f, 8); Beam(steel, Q3(e, v, 2.2f), Q3(e + sd * 0.1f, v, 2.6f), 0.1f, 0.06f); Beam(steel, Q3(e + sd * 0.1f, v, 2.6f), Q3(e - sd * 0.5f, v, 3.3f), 0.1f, 0.06f); R.PutPole(Q(e, v), 0.07f, "지붕 기둥"); }
            // 본관 쪽 초록 철망 난간, 주차장 쪽 흰 울타리
            for (float v = v0 + 1.5f; v < v1 - 0.5f; v += 2f) { Cyl(mesh, Q3(4.45f, v, 0.14f), 0.035f, 1.05f, 6); R.PutPole(Q(4.45f, v), 0.05f, "난간"); if (v + 2f < v1 - 0.4f) { Beam(mesh, Q3(4.45f, v, 1.1f), Q3(4.45f, v + 2f, 1.1f), 0.04f, 0.04f); Beam(mesh, Q3(4.45f, v, 0.25f), Q3(4.45f, v + 2f, 0.25f), 0.04f, 0.04f); for (float u = 0.2f; u < 2f; u += 0.2f) Beam(mesh, Q3(4.45f, v + u, 0.25f), Q3(4.45f, v + u + 0.02f, 1.1f), 0.015f, 0.015f); for (float y = 0.45f; y < 1.05f; y += 0.2f) Beam(mesh, Q3(4.45f, v, y), Q3(4.45f, v + 2f, y), 0.012f, 0.012f); } }
            for (float v = -3f; v < v1; v += 0.17f) { float k = Mathf.Repeat(v + 3f, 2.04f) / 2.04f, top = 1.0f + 0.16f * Mathf.Abs(k * 2f - 1f); Beam(fenceW, Q3(13.0f, v, 0.1f), Q3(13.0f, v + 0.04f, 0.1f), 0.02f, top); }
            foreach (float y in new[] { 0.25f, 0.9f }) strip(fenceW, new[] { Q(13.0f, -3f), Q(13.0f, v1) }, 0.04f, y, 0.05f); for (float v = -3f; v < v1; v += 2.04f) { Cyl(fenceW, Q3(13.0f, v, 0f), 0.045f, 1.25f, 8); R.PutPole(Q(13.0f, v), 0.1f, "울타리"); }
            // 정문: 콘크리트 기둥과 열어 둔 하늘색 철문(문짝은 안쪽으로 접혀 있다)
            foreach (float e in new[] { 3.95f, 13.35f })
            {
                Quaternion rot = Quaternion.LookRotation(Geo.To3(ey, 0f)); pil.Sides(Q3(e, -4.4f, 0f), new Vector3(0.6f, 2.5f, 0.6f), rot, true, true, UV1, UV1); pil.Top(Q3(e, -4.4f, 0f), new Vector3(0.6f, 2.5f, 0.6f), rot); R.PutPole(Q(e, -4.4f), 0.4f, "정문 기둥");
                float l = e < 8f ? 4.45f : 12.85f; foreach (float y in new[] { 0.2f, 1.1f, 1.95f }) Beam(blue, Q3(l, -4.0f, y), Q3(l, -1.2f, y), 0.07f, 0.08f); for (float v = -4.0f; v <= -1.15f; v += 0.14f) Beam(blue, Q3(l, v, 0.2f), Q3(l, v + 0.05f, 0.2f), 0.05f, 1.8f);
                NamePlate(e < 8f ? "주차금지" : "정문", Q3(l + (e < 8f ? 0.08f : -0.08f), -2.6f, 1.15f), e < 8f ? ex : -ex, 1.0f, 1.5f); NamePlate(e < 8f ? "주차금지" : "정문", Q3(e < 8f ? 4.05f : 13.35f, -4.78f, 1.3f), -ey, 0.9f, 1.35f);
            }
            // 문 옆 대기 쉼터: 둥근 지붕, 뒤에 안내 게시판, 긴 의자
            for (int i = 0; i < 8; i++)
            {
                System.Func<int, float, Vector3> sh = (k, e) => { float a = Mathf.PI * 0.62f * k / 8f; return Q3(e, -2.3f - Mathf.Sin(a) * 1.9f, 2.0f + (1f - Mathf.Cos(a)) * 0.45f); };
                Face(roof, sh(i, -1.6f), sh(i, 3.1f), sh(i + 1, 3.1f), sh(i + 1, -1.6f), Vector3.up, UV1); Face(roof, sh(i, -1.6f), sh(i, 3.1f), sh(i + 1, 3.1f), sh(i + 1, -1.6f), Vector3.down, UV1); foreach (float e in new[] { -1.6f, 0.75f, 3.1f }) Beam(steel, sh(i, e), sh(i + 1, e), 0.06f, 0.06f);
            }
            foreach (float e in new[] { -1.6f, 0.75f, 3.1f }) { Cyl(steel, Q3(e, -2.3f, 0f), 0.05f, 2.0f, 8); R.PutPole(Q(e, -2.3f), 0.1f, "대기 쉼터"); }
            NamePlate("시험안내", Q3(-0.45f, -2.42f, 1.35f), -ey, 2.0f, 1.2f); NamePlate("코스안내", Q3(1.9f, -2.42f, 1.35f), -ey, 2.0f, 1.2f);
            foreach (float e in new[] { -0.45f, 1.9f }) { for (int k = 0; k < 3; k++) Beam(wood, Q3(e - 0.9f, -3.0f - k * 0.14f, 0.42f), Q3(e + 0.9f, -3.0f - k * 0.14f, 0.42f), 0.11f, 0.04f); foreach (float s in new[] { -0.7f, 0.7f }) Beam(dark, Q3(e + s, -3.32f, 0f), Q3(e + s, -2.95f, 0f), 0.06f, 0.42f); }
            // 안내판: 본관 벽 간판, 민원실 화살표, 출발 표지, 시험용 차량 외 출입금지
            NamePlate("도로주행교양실", Q3(2.45f + 0.12f, 8.5f, 4.3f), ex, 6.4f, 0.95f); NamePlate("시험용차량외", Q3(3.2f, -4.6f, 1.25f), -ey, 0.8f, 1.5f);
            System.Action<string, float, float, float, float, Vector2> post = (nm, e, v, w, h, face) => { Cyl(steel, Q3(e, v, 0f), 0.035f, 2.2f + h * 0.5f, 8); NamePlate(nm, Q3(e, v, 2.2f) + Geo.To3(face * 0.05f, 0f), face, w, h); R.PutPole(Q(e, v), 0.06f, "안내판"); };
            post("민원실", 12.95f, v0 + 1.4f, 0.8f, 1.2f, ey); post("도로주행출발", 4.3f, 4.5f, 0.75f, 0.75f, ey); post("교양실안내", 3.0f, v0 + 0.6f, 0.9f, 1.1f, ey);
            // 별관 아래로 지나는 통로(장내 코스로 이어진다) 앞 횡단보도
            for (float e = 5.2f; e < 10f; e += 0.9f) Beam(fenceW, Q3(e, v1 - 2.6f, 0.02f), Q3(e, v1 - 0.6f, 0.02f), 0.45f, 0.006f);

            var teal = new Material(MeshKit.Lit(new Color(0.16f, 0.50f, 0.47f), 0.7f)); teal.EnableKeyword("_EMISSION"); teal.SetColor("_EmissionColor", new Color(0.05f, 0.22f, 0.20f));
            Put(green, "StartFloor", MeshKit.Lit(new Color(0.18f, 0.40f, 0.34f), 0.15f), false); Put(pave, "StartWalk", MeshKit.Lit(new Color(0.56f, 0.54f, 0.50f), 0.1f), false); Put(curb, "StartCurb", MeshKit.Lit(new Color(0.62f, 0.62f, 0.60f), 0.1f), false);
            Put(yel, "StartYellow", MeshTools.RoadPaint(new Color(0.85f, 0.62f, 0.10f), 0.5f), false); Put(roof, "StartRoof", teal, false); Put(steel, "StartSteel", MeshKit.Lit(new Color(0.80f, 0.82f, 0.82f), 0.6f), true); Put(fenceW, "StartFence", MeshKit.Lit(new Color(0.90f, 0.91f, 0.90f), 0.3f), true).layer = SmallLayer;
            Put(mesh, "StartRail", MeshKit.Lit(new Color(0.10f, 0.45f, 0.24f), 0.3f), true).layer = SmallLayer; Put(blue, "StartGate", MeshKit.Lit(new Color(0.30f, 0.60f, 0.80f), 0.4f), true); Put(wood, "StartBench", MeshKit.Lit(new Color(0.42f, 0.29f, 0.18f), 0.2f), true); Put(dark, "StartDark", MeshKit.Lit(new Color(0.05f, 0.055f, 0.06f), 0.1f), false); Put(pil, "StartPillar", MeshKit.Lit(new Color(0.50f, 0.50f, 0.48f), 0.1f), true);
        }

        void TestCentre()
        {
            var rr = new System.Random(21); System.Func<float> Rn = () => (float)rr.NextDouble(); var line = new MeshB();
            const float yaw = RoadCourse.FieldYaw; Vector2 ex = Geo.Right(yaw * Mathf.Deg2Rad), ey = Geo.Fwd(yaw * Mathf.Deg2Rad);

            // ── 주차된 차: 줄의 시작, 끝, 차 머리 방향(도), 간격, 찬 비율, 구획선 ──
            System.Action<Vector2, Vector2, float, float, float, bool> row = (a, b, head, gap, fill, marks) =>
            {
                Vector2 d = (b - a).normalized; float len = (b - a).magnitude; Vector2 f = Geo.Fwd(head * Mathf.Deg2Rad);
                for (float s = 0f; s <= len; s += gap)
                {
                    Vector2 p = a + d * s; if (marks) { Vector2 q = p - d * (gap * 0.5f); Beam(line, On(q - f * 2.5f, 0.02f), On(q + f * 2.5f, 0.02f), 0.1f, 0.01f); }
                    if (Rn() > fill) continue; CarBody(On(p, 0.03f), head + (rr.Next(3) == 0 ? 180f : 0f) + (Rn() - 0.5f) * 4f, CarColors[rr.Next(CarColors.Length)], rr.Next(3)).gameObject.layer = SmallLayer; R.PutPole(p, 1.0f, "주차된 차량");
                }
            };
            row(V(-12.5f, 1f), V(11.5f, 77f), yaw + 62f, 3.4f, 0.8f, false); row(V(-11f, 40f), V(1.5f, 80f), yaw + 62f, 3.4f, 0.7f, false); // 보통 코스 서쪽 길 양옆
            row(V(29.3f, -36f), V(20.5f, -64f), yaw + 90f, 2.6f, 0.85f, true); row(V(41.5f, -35f), V(33.5f, -60f), yaw + 90f, 2.6f, 0.9f, true); row(V(47f, -36.5f), V(39f, -61.5f), yaw + 90f, 2.6f, 0.9f, true); // 본관 동쪽 주차장
            row(V(57f, -40f), V(50f, -62f), yaw + 90f, 2.6f, 0.85f, true); row(V(44f, -24f), V(59f, -28.5f), yaw, 2.6f, 0.9f, true);
            // 이륜차 코스 옆에 세워 둔 노란 시험차
            for (int i = 0; i < 5; i++) { Vector2 p = V(-12.5f, 31f) - ey * (i * 5.2f); CarBody(On(p, 0.03f), yaw + 8f, new Color(0.93f, 0.66f, 0.06f), 0).gameObject.layer = SmallLayer; R.PutPole(p, 1.0f, "시험용 차량"); }

            // ── 이륜차 코스: 낮은 턱으로 둘러싼 긴 마당에 굴절·S자 길을 흰 선으로 그렸다 ──
            var rim = new MeshB(); var wide = new MeshB();
            System.Action<MeshB, Vector2[], float, float, float> strip = (m, q, w, up, h) => { for (int i = 1; i < q.Length; i++) for (int k = 0; k < 4; k++) Beam(m, On(Vector2.Lerp(q[i - 1], q[i], k / 4f), up), On(Vector2.Lerp(q[i - 1], q[i], (k + 1) / 4f), up), w, h); };
            Vector2 o = V(-38f, 4.5f); System.Func<float, float, Vector2> L = (x, y) => o + ex * x + ey * y;
            strip(rim, new[] { L(0, 0), L(0, 49), L(14.5f, 49), L(14.5f, 0), L(9f, 0) }, 0.35f, 0f, 0.35f); strip(rim, new[] { L(6f, 0), L(0, 0) }, 0.35f, 0f, 0.35f);
            strip(line, new[] { L(1.8f, 12), L(1.8f, 40), L(4.4f, 40), L(4.4f, 12), L(1.8f, 12) }, 0.15f, 0.03f, 0.01f); // 좁은 길
            var sp = new List<Vector2>(); for (int i = 0; i <= 30; i++) { float a = i / 30f; sp.Add(L(9.2f + Mathf.Sin(a * Mathf.PI * 2f) * 2.9f, 46f - a * 25f)); } strip(wide, sp.ToArray(), 0.9f, 0.03f, 0.01f); // 곡선
            strip(line, new[] { L(5.6f, 4f), L(5.6f, 9f), L(10.5f, 9f), L(10.5f, 14f) }, 0.15f, 0.03f, 0.01f); strip(line, new[] { L(7.2f, 4f), L(7.2f, 7.4f), L(12.1f, 7.4f), L(12.1f, 14f) }, 0.15f, 0.03f, 0.01f); // 굴절

            // ── 유리 지붕 차고: 낮은 벽 위에 둥근 지붕 ──
            var arch = new MeshB(); var post = new MeshB(); Vector2 g = V(-48.3f, 11.5f); const float gw = 7f, gl = 8f; const int n = 12;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n; System.Func<float, float, Vector3> at = (a, y) => On(g, 0f) + Geo.To3(ex * (-Mathf.Cos(a) * gw) + ey * y, 3.0f + Mathf.Sin(a) * 2.2f);
                Vector3 m = Geo.To3(ex * -Mathf.Cos((a0 + a1) * 0.5f), Mathf.Sin((a0 + a1) * 0.5f)); Face(arch, at(a0, -gl), at(a0, gl), at(a1, gl), at(a1, -gl), m, UV1); Face(arch, at(a0, -gl), at(a0, gl), at(a1, gl), at(a1, -gl), -m, UV1);
            }
            for (float y = -gl; y <= gl; y += 4f) foreach (float x in new[] { -gw, gw }) { Vector2 p = g + ex * x + ey * y; Cyl(post, On(p, 0f), 0.08f, 3f, 6); R.PutPole(p, 0.1f, "차고 기둥"); }

            StartPlace(strip);

            var white = MeshTools.RoadPaint(new Color(0.84f, 0.84f, 0.82f), 0.5f);
            Put(line, "LotLines", white, false).layer = SmallLayer; Put(wide, "BikeCurve", white, false); Put(rim, "BikeRim", MeshKit.Lit(new Color(0.55f, 0.42f, 0.26f), 0.1f), true);
            Put(arch, "GarageRoof", MeshKit.Lit(new Color(0.42f, 0.56f, 0.64f), 0.8f), true); Put(post, "GaragePosts", Steel, true);
        }
    }
}
