using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 용인운전면허시험장 안의 장내 코스 밖 시설. 위성사진을 보고 위치를 옮겼다(좌표는 도로주행 지도 기준 m).
    /// 이륜차 코스, 유리 지붕 차고, 주차된 차, 정문 초소와 차단기. 높이와 색은 어림한 것이다.
    /// </summary>
    public partial class CourseBuilder
    {
        Vector3 On(Vector2 p, float up) { return Geo.To3(p, R.Ground(p) + up); }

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

            // ── 정문 초소와 차단기 ──
            var wall = new MeshB(); var dark = new MeshB(); var red = new MeshB(); Vector2 b0 = V(40f, -70.5f); Quaternion rot = Quaternion.Euler(0, 110f, 0); Vector3 bp = On(b0, 0f);
            wall.Sides(bp, new Vector3(2.4f, 1.0f, 2.0f), rot, true, true, UV1, UV1); dark.Sides(bp + Vector3.up, new Vector3(2.34f, 1.3f, 1.94f), rot, true, true, UV1, UV1); wall.Sides(bp + Vector3.up * 2.3f, new Vector3(2.9f, 0.25f, 2.5f), rot, true, true, UV1, UV1); wall.Top(bp + Vector3.up * 2.3f, new Vector3(2.9f, 0.25f, 2.5f), rot);
            R.PutPole(b0, 1.3f, "정문 초소"); Vector2 arm = b0 + V(-1.2f, -1.6f); wall.Sides(On(arm, 0f), new Vector3(0.35f, 1.1f, 0.35f), rot, true, true, UV1, UV1); wall.Top(On(arm, 0f), new Vector3(0.35f, 1.1f, 0.35f), rot);
            for (int i = 0; i < 6; i++) Beam((i & 1) == 0 ? wall : red, On(arm, 1.0f) + Vector3.up * i * 0.62f, On(arm, 1.0f) + Vector3.up * (i + 1) * 0.62f + new Vector3(0.02f, 0f, 0.02f), 0.09f, 0.09f); // 차단봉은 올라가 있다

            var white = MeshTools.RoadPaint(new Color(0.84f, 0.84f, 0.82f), 0.5f);
            Put(line, "LotLines", white, false).layer = SmallLayer; Put(wide, "BikeCurve", white, false); Put(rim, "BikeRim", MeshKit.Lit(new Color(0.55f, 0.42f, 0.26f), 0.1f), true);
            Put(arch, "GarageRoof", MeshKit.Lit(new Color(0.42f, 0.56f, 0.64f), 0.8f), true); Put(post, "GaragePosts", Steel, true);
            Put(wall, "GateBooth", MeshKit.Lit(new Color(0.86f, 0.87f, 0.87f), 0.3f), true); Put(dark, "GateGlass", MeshKit.Lit(new Color(0.07f, 0.11f, 0.15f), 0.9f), false); Put(red, "GateArm", MeshKit.Lit(new Color(0.80f, 0.10f, 0.08f), 0.3f), false);
        }
    }
}
