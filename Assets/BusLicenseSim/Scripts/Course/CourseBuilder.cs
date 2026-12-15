using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 장내기능시험장을 코드로 생성한다.
    /// 배치·진행 순서: 한국도로교통공단 포항운전면허시험장 「1종대형 기능시험 코스도」(항공사진)를 보고 옮김.
    ///   출발 → 횡단보도 → 경사로 → 굴절 → 교차로(직진) → 곡선 → 교차로(직진) → 방향전환 → 교차로(좌회전)
    ///   → 철길건널목 → 기어변속 → 교차로(우회전) → 평행주차 → 종료, 돌발 1회
    /// 과제 치수: 도로교통법 시행규칙 [별표 23](2026.2.24 개정). 나머지 도로 치수는 사진에서 잰 근사값.
    /// 좌표: x = 동쪽(m), y = 북쪽(m). 원점은 시험장 남서쪽 모서리.
    /// 건물·나무 등 주변 풍경은 CourseScenery.cs 에 있다.
    /// </summary>
    public partial class CourseBuilder
    {
        const float LineW = 0.15f, DetW = 0.12f, CurbH = 0.15f, CurbGap = 0.3f;
        const float N = 0f, E = Mathf.PI * 0.5f, S = Mathf.PI, Wst = -Mathf.PI * 0.5f;
        float SiteW = 141f, SiteH = 93f;

        CourseData C;
        Transform root;
        MeshKit.Batch asphalt, concrete, grass, curb, yellow, white, confirm, black, hillTop;
        System.Func<Vector2, float> Hf;
        static readonly System.Func<Vector2, float> Flat = p => 0f;
        readonly System.Random rnd = new System.Random(11);

        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        public static CourseData Build(Transform parent, LicenseKind license = LicenseKind.Class1Large)
        {
            var b = new CourseBuilder();
            return LicenseSpec.IsRegular(license) ? b.RunRegular(parent, license) : b.Run(parent);
        }

        CourseData Run(Transform parent)
        {
            C = new CourseData();
            root = new GameObject("Course").transform;
            root.SetParent(parent, false);
            Hf = p => C.Height(p);

            asphalt = new MeshKit.Batch(MeshTools.Surface("asphalt"));
            concrete = new MeshKit.Batch(MeshTools.Surface("concrete"));
            hillTop = new MeshKit.Batch(MeshTools.Surface("concrete")) { CastShadows = true };
            grass = new MeshKit.Batch(MeshTools.Surface("grass"));
            curb = new MeshKit.Batch(MeshTools.Surface("curb"));
            yellow = new MeshKit.Batch(MeshKit.Lit(new Color(0.78f, 0.53f, 0.08f), 0.1f));
            white = new MeshKit.Batch(MeshKit.Lit(new Color(0.70f, 0.70f, 0.68f), 0.1f));
            confirm = new MeshKit.Batch(MeshKit.Lit(new Color(0.80f, 0.80f, 0.80f), 0.1f));
            black = new MeshKit.Batch(MeshKit.Lit(new Color(0.10f, 0.10f, 0.10f), 0.1f));

            var outer = Round(new[] { V(0, 0), V(SiteW, 0), V(SiteW, SiteH), V(0, SiteH) }, 6, 12, 4, 4); // 북쪽 두 모퉁이는 바깥 차로 버스가 중앙선을 넘지 않고 돌 만큼 넓게
            C.Pavement = new Area(outer);
            MeshKit.AddPolygon(asphalt, outer, Flat, 0f);
            MeshKit.AddCurb(curb, outer, 0.18f, CurbH, false);
            C.Signal = new TrafficLight();

            // 진행 순서대로 과제 등록
            ModStart();
            ModCrosswalk();
            ModHill();
            ModCrank();
            ModIntersection("교차로 ① 직진", new Frame(V(64.3f, 30f), N), 8.4f, 0, new Frame(V(65.0f, 55.5f), N), SpawnAt(64.3f, 14f, N));
            ModSCurve();
            ModIntersection("교차로 ② 직진", new Frame(V(85f, 48.5f), Wst), 14.5f, 0, new Frame(V(52f, 48.5f), Wst), SpawnAt(101f, 48.5f, Wst));
            ModTurnaround();
            ModIntersection("교차로 ③ 좌회전", new Frame(V(61.4f, 68f), S), 13.5f, -1, new Frame(V(72f, 45.3f), E), SpawnAt(61.4f, 83f, S));
            ModRailroad();
            ModGear();
            ModIntersection("교차로 ④ 우회전", new Frame(V(38f, 45.3f), E), 16.5f, 1, new Frame(V(60.8f, 37.5f), S), SpawnAt(22f, 45.3f, E));
            ModParallel();
            ModEnd();
            ModEmergency();

            BuildIslands();
            RoadMarkings();
            IntersectionFurniture();
            Surroundings();

            asphalt.Build("Asphalt", root); concrete.Build("ConcretePads", root); hillTop.Build("Hill", root);
            grass.Build("Islands", root); curb.Build("Curbs", root);
            yellow.Build("YellowLines", root); white.Build("WhiteLines", root);
            confirm.Build("ConfirmLines", root); black.Build("BlackHatch", root);

            C.RouteLength = Length(
                V(24, 2.3f), V(126, 2.3f), V(137, 12), V(137, 30), V(126, 38.6f), V(90.5f, 38.6f), V(90.5f, 23.6f), V(70, 23.6f), V(64.3f, 30),
                V(65, 78), V(72, 84), V(97, 84), V(103, 74), V(103, 71)) + 37.2f + Length(
                V(130, 57), V(122, 48.5f), V(10, 48.5f), V(5, 54), V(5, 82), V(10, 87.7f), V(32, 87.7f), V(37.6f, 78)) + 42f + Length(
                V(37.6f, 78), V(43, 87.7f), V(56, 87.7f), V(61.4f, 80), V(61.4f, 50), V(68, 45.3f), V(130, 45.3f), V(139.2f, 54), V(139.2f, 84), V(131, 91),
                V(10, 91), V(1.8f, 82), V(1.8f, 54), V(10, 45.3f), V(54, 45.3f), V(60.8f, 38), V(56, 30.2f), V(12, 30.2f)) + 15f;
            C.Center = new Vector3(SiteW * 0.5f, 0f, SiteH * 0.5f);
            C.Extent = SiteW;
            return C;
        }

        static float Length(params Vector2[] p) { float l = 0; for (int i = 1; i < p.Length; i++) l += (p[i] - p[i - 1]).magnitude; return l; }
        static Pose SpawnAt(float x, float y, float h) { return new Pose(V(x, y), h); }

        // ───────────────────── 도형 도우미 ─────────────────────
        /// <summary>닫힌 다각형의 모서리를 둥글린다.</summary>
        static List<Vector2> Round(Vector2[] p, params float[] r)
        {
            int n = p.Length;
            var pts = new List<Vector2>(); var rr = new float[n + 2];
            Vector2 mid = (p[n - 1] + p[0]) * 0.5f;
            pts.Add(mid);
            for (int i = 0; i < n; i++) { pts.Add(p[i]); rr[i + 1] = i < r.Length ? r[i] : 0f; }
            pts.Add(mid);
            return Geo.RemoveDuplicates(Geo.Fillet(pts, rr, 10), true);
        }

        static List<Vector2> Poly(List<Vector2> L, List<Vector2> R)
        {
            var poly = new List<Vector2>(L);
            for (int i = R.Count - 1; i >= 0; i--) poly.Add(R[i]);
            return poly;
        }

        static List<Vector2> ToWorld(Frame f, Vector2[] local)
        {
            var r = new List<Vector2>();
            foreach (var v in local) r.Add(f.W(v.x, v.y));
            return r;
        }

        static List<Vector2> Along(List<Vector2> center, List<float> heading, float off)
        {
            var r = new List<Vector2>();
            for (int i = 0; i < center.Count; i++) r.Add(center[i] + Geo.Right(heading[i]) * off);
            return r;
        }

        void Island(List<Vector2> poly, bool green)
        {
            C.Islands.Add(new Area(poly));
            MeshKit.AddCurb(curb, poly, 0.18f, CurbH, true);
            float sg = Geo.SignedArea(poly) > 0 ? 1f : -1f;
            MeshKit.AddPolygon(green ? grass : concrete, MeshKit.Offset(poly, 0.17f * sg), Flat, green ? CurbH + 0.03f : CurbH - 0.005f);
        }

        /// <summary>동서 방향의 얇은 분리대 + 가드레일.</summary>
        void Divider(float x0, float x1, float y)
        {
            C.Islands.Add(new Area(new List<Vector2> { V(x0, y - 0.15f), V(x1, y - 0.15f), V(x1, y + 0.15f), V(x0, y + 0.15f) }));
            MeshTools.Box(root, new Vector3((x0 + x1) * 0.5f, 0.07f, y), new Vector3(x1 - x0, 0.2f, 0.3f), 0.04f, MeshTools.Surface("curb"));
            Rail(V(x0, y), V(x1, y));
        }

        void Line(MeshKit.Batch b, float w, params Vector2[] p) { MeshKit.AddLine(b, new List<Vector2>(p), w, Hf, 0.012f); }
        void LineR(MeshKit.Batch b, float w, float r, params Vector2[] p)
        {
            var rr = new float[p.Length]; for (int i = 0; i < rr.Length; i++) rr[i] = r;
            MeshKit.AddLine(b, Geo.Fillet(new List<Vector2>(p), rr, 12), w, Hf, 0.012f);
        }
        /// <summary>중앙선: 그리면서 채점용 선으로도 등록한다(1종 대형은 바퀴가 넘어가면 실격).</summary>
        void CenterLine(float r, params Vector2[] p)
        {
            var rr = new float[p.Length]; for (int i = 0; i < rr.Length; i++) rr[i] = r;
            var pts = Geo.Fillet(new List<Vector2>(p), rr, 12);
            MeshKit.AddLine(yellow, pts, LineW, Hf, 0.012f);
            C.Lines.Add(new LineFeature(pts, LineW, LineKind.Center, "중앙선"));
        }
        void Dashed(Vector2 a, Vector2 b, float on, float off)
        {
            float len = (b - a).magnitude; Vector2 d = (b - a) / len;
            for (float s = 0; s < len; s += on + off) Line(white, LineW, a + d * s, a + d * Mathf.Min(len, s + on));
        }

        void AddDetection(List<Vector2> pts, string owner)
        {
            C.Lines.Add(new LineFeature(pts, DetW, LineKind.Detection, owner));
            MeshKit.AddLine(yellow, pts, DetW, Hf, 0.022f);
        }

        LineFeature AddConfirm(Vector2 a, Vector2 b, float w, string owner)
        {
            var lf = new LineFeature(new List<Vector2> { a, b }, w, LineKind.Confirm, owner);
            C.Lines.Add(lf);
            MeshKit.AddLine(confirm, lf.Pts, w, Hf, 0.024f);
            return lf;
        }

        // ───────────────────── 과제 ─────────────────────
        static readonly Color SignYellow = new Color(0.9f, 0.7f, 0.1f), SignRed = new Color(0.7f, 0.08f, 0.08f);

        void ModStart()
        {
            var f = new Frame(V(31.2f, 2.3f), E);
            MeshKit.AddRect(white, f, -5.6f, 1.6f, 0f, 0.5f, Hf, 0.012f);
            Paint(f, 0f, 3.2f, "출발", 1.5f); Paint(f, -3.7f, 3.2f, "출발", 1.5f);
            SpeedSign(f, 3.0f, 5f, false);
            var t = new StartTask
            {
                Name = "출발",
                Hint = "① 클러치 밟고 시동(I) ② 안전벨트(B) ③ 공기압 5.5bar 이상 ④ 클러치(Shift) 밟고 2단(2)\n" +
                       "⑤ 좌측 깜빡이(Q) ⑥ 주차브레이크 해제(P) ⑦ 클러치를 천천히 떼며 출발 ⑧ 차로에 들어서면 깜빡이 끄기",
                F = f, AutoBegin = true, EndByRear = false,
                End = new Gate(f, 9f, -6f, 2f),
                Spawn = SpawnAt(31.2f - 7.3f, 2.3f, E)
            };
            C.StartPose = t.Spawn;
            C.Tasks.Add(t);
        }

        void ModCrosswalk()
        {
            var f = new Frame(V(40.4f, 2.3f), E);
            const float stopY = 9.0f; // x = 49.4
            MeshKit.AddRect(white, f, -5.6f, 1.6f, stopY, stopY + 0.3f, Hf, 0.012f);
            for (float x = -5.6f; x < 1.4f; x += 0.9f) MeshKit.AddRect(white, f, x, Mathf.Min(1.6f, x + 0.45f), stopY + 2.3f, stopY + 6.3f, Hf, 0.012f);
            Diamond(f, 0f, 2.5f); Diamond(f, -3.7f, 2.5f);
            BoardSign(f, 3.0f, stopY - 3f, "횡단보도\n일시정지", SignRed, Color.white);
            C.Tasks.Add(new StopLineTask
            {
                Name = "횡단보도 일시정지", What = "횡단보도",
                Hint = "정지선 앞 1m 이내(앞범퍼 기준)에 완전히 멈췄다가 출발. 멈출 때는 클러치도 함께 밟으세요.",
                F = f, StopY = stopY,
                Begin = new Gate(f, 0f, -6f, 2f), End = new Gate(f, 15.5f, -6f, 2f),
                Spawn = SpawnAt(32.5f, 2.3f, E)
            });
        }

        void ModHill()
        {
            var f = new Frame(V(58f, 2.3f), E);
            float height = 1.5f, up = height / 0.11f, top = 4f, down = height / 0.08f, approach = 8f; // 경사 시작 x = 66
            var hill = new HillRegion { F = new Frame(f.W(0f, approach), f.H), XMin = -5.8f, XMax = 1.8f, Up = up, Top = top, Down = down, Height = height };
            C.Hills.Add(hill);
            var L = new List<Vector2>(); var R = new List<Vector2>();
            float len = up + top + down;
            for (int i = 0; i <= 80; i++) { float y = len * i / 80f; L.Add(hill.F.W(-5.8f, y)); R.Add(hill.F.W(1.8f, y)); }
            MeshKit.AddStrip(hillTop, L, R, Hf, 0.006f, true);
            // 경사구획선(백색 30cm): 오르막 시작 1m 지점, 상부 곡선부 시작 1m 못 미친 지점
            foreach (float y in new[] { 0.7f, up - 1f })
                for (int k = 0; k < 2; k++) MeshKit.AddRect(white, hill.F, -5.5f + k * 3.7f, -2.2f + k * 3.7f, y, y + 0.3f, Hf, 0.02f);
            MeshKit.AddLine(white, new List<Vector2> { hill.F.W(-1.9f, 0f), hill.F.W(-1.9f, len) }, LineW, Hf, 0.02f);
            Paint(f, 0f, 4f, "경사로", 1.1f);
            // 방호벽(가장자리선 바깥)
            foreach (float x in new[] { -6.05f, 2.05f })
            {
                C.AddWall(hill.F.W(x, 0f), hill.F.W(x, len), 0.14f, "경사로 방호벽");
                var wl = new List<Vector2>(); var wr = new List<Vector2>();
                for (int i = 0; i <= 40; i++) { float y = len * i / 40f; wl.Add(hill.F.W(x - 0.12f, y)); wr.Add(hill.F.W(x + 0.12f, y)); }
                MeshKit.AddStrip(hillTop, wl, wr, p => hill.HeightAt(hill.F.W(0f, hill.F.S(p))) + 0.6f, 0f, true);
            }
            BoardSign(f, 3.2f, approach - 3f, "오르막\n경사", SignYellow, Color.black);
            C.Tasks.Add(new HillTask
            {
                Name = "경사로 정지 및 출발",
                Hint = "흰 경사구획선 2개 사이(정지구간)에 앞범퍼가 오도록 멈춰 3초 이상 대기.\n" +
                       "주차브레이크(P) → 클러치 밟고 1~2단 → 가속(W)하며 반클러치 → 차가 버티면 주차브레이크 해제(P) → 출발. 50cm 이상 밀리면 -10점",
                F = f, Hill = hill, ZoneStart = 1f, ZoneEnd = up - 1f,
                Begin = new Gate(f, 0f, -6f, 2f), End = new Gate(f, approach + len + 1f, -6f, 2f),
                Spawn = SpawnAt(47f, 2.3f, E)
            });
        }

        // 굴절: 폭 4.7, 모퉁이 사이(통로 중심 간격) 15, 출입구쪽 6, 모퉁이 반경 1.5. 서쪽으로 들어가 좌→우로 꺾는다.
        void ModCrank()
        {
            var f = new Frame(V(98.9f, 38.65f), Wst);
            var left = Geo.Fillet(ToWorld(f, new[] { V(-2.35f, 0f), V(-2.35f, 6f), V(-17.35f, 6f), V(-17.35f, 16.7f) }), new[] { 0f, 1.5f, 0f, 0f }, 10);
            var right = Geo.Fillet(ToWorld(f, new[] { V(2.35f, 0f), V(2.35f, 10.7f), V(-12.65f, 10.7f), V(-12.65f, 16.7f) }), new[] { 0f, 0f, 1.5f, 0f }, 10);
            AddDetection(left, "굴절코스"); AddDetection(right, "굴절코스");
            MeshKit.AddPolygon(concrete, Poly(left, right), Flat, 0.006f);
            BoardSign(f, 3.6f, -4f, "굴절코스", SignYellow, Color.black);
            C.Tasks.Add(new LineCourseTask
            {
                Name = "굴절코스 전진·통과", Voice = "crank",
                Hint = "우측 선과 30cm 간격으로 진입 → 왼쪽 앞바퀴가 안쪽 모퉁이를 1m쯤 지나면 멈추고 핸들을 왼쪽 끝까지.\n" +
                       "한 번에 안 되면 앞바퀴가 선에 닿기 전에 멈추고, 후진(R)으로 조금 물러나 다시 꺾으세요. 나갈 때는 반대로 오른쪽. 지정시간 2분",
                F = f, TimeLimit = 120f,
                Begin = new Gate(f, 0f, -2.35f, 2.35f),
                End = new Gate(new Frame(f.W(-15f, 16.7f), f.H), 0f, -2.35f, 2.35f),
                Spawn = SpawnAt(111.9f, 38.65f, Wst)
            });
        }

        // 곡선: 폭 4.2, 외측 반경 10(중심선 7.9), 외측 원주 3/8(135°) × 2. 남쪽으로 들어가 좌→우로 꺾는다.
        List<Vector2> sL, sR;
        void ModSCurve()
        {
            var f = new Frame(V(103.1f, 74.1f), S);
            const float hw = 2.1f, rc = 7.9f;
            var P = new List<Vector2>(); var H = new List<float>();
            Vector2 p = f.O; float h = f.H;
            for (int i = 0; i <= 6; i++) { P.Add(p + Geo.Fwd(h) * (0.5f * i)); H.Add(h); }
            p += Geo.Fwd(h) * 3f;
            foreach (float sg in new[] { -1f, 1f })
            {
                Vector2 c = p + Geo.Right(h) * rc * sg; float h0 = h;
                for (int i = 1; i <= 40; i++) { float a = 135f * Mathf.Deg2Rad * i / 40f * sg; P.Add(c - Geo.Right(h0 + a) * rc * sg); H.Add(h0 + a); }
                p = P[P.Count - 1]; h = H[H.Count - 1];
            }
            for (int i = 1; i <= 6; i++) { P.Add(p + Geo.Fwd(h) * (0.5f * i)); H.Add(h); }
            p = P[P.Count - 1];
            sL = Along(P, H, -hw - CurbGap); sR = Along(P, H, hw + CurbGap);
            MeshKit.AddStrip(concrete, sL, sR, Flat, 0.006f, false);
            AddDetection(Along(P, H, -hw), "곡선코스"); AddDetection(Along(P, H, hw), "곡선코스");
            C.SPath = P;
            BoardSign(f, 3.4f, -1f, "곡선코스", SignYellow, Color.black);
            C.Tasks.Add(new LineCourseTask
            {
                Name = "곡선코스(S자) 전진·통과", Voice = "scurve",
                Hint = "폭 4.2m, 바깥쪽 반경 10m. 앞바퀴를 바깥쪽 선 가까이 붙여 아주 천천히 돌고,\n" +
                       "안쪽 미러로 뒷바퀴 간격을 확인하세요. 커브 방향이 바뀌는 곳에서 핸들을 풀어 반대로. 지정시간 2분",
                F = f, TimeLimit = 120f,
                Begin = new Gate(f, 0f, -hw, hw), End = new Gate(new Frame(p, h), 0f, -hw, hw),
                Spawn = SpawnAt(84f, 84.5f, E)
            });
        }

        // 방향전환: 폭 5.2, 차고 8, 출입구쪽 8, 모퉁이 반경 1.5, 확인선 1. 남쪽으로 들어가며 차고는 왼쪽, 들어온 입구로 되돌아 나온다.
        void ModTurnaround()
        {
            var f = new Frame(V(37.6f, 78.7f), S);
            var line = Geo.Fillet(ToWorld(f, new[] {
                V(2.6f, 0f), V(2.6f, 21.2f), V(-2.6f, 21.2f), V(-2.6f, 13.2f), V(-10.6f, 13.2f), V(-10.6f, 8f), V(-2.6f, 8f), V(-2.6f, 0f) }),
                new[] { 0f, 0f, 0f, 1.5f, 0f, 0f, 1.5f, 0f }, 10);
            AddDetection(line, "방향전환코스");
            MeshKit.AddPolygon(concrete, line, Flat, 0.006f);
            var conf = AddConfirm(f.W(-9.6f, 8.25f), f.W(-9.6f, 12.95f), 0.15f, "방향전환코스");
            BoardSign(f, 3.0f, -2f, "방향전환", SignYellow, Color.black);
            C.Tasks.Add(new TurnaroundTask
            {
                Name = "방향전환코스(T자) 전·후진", Voice = "tturn",
                Hint = "① 차고는 왼쪽. 왼쪽 선과 30~50cm 간격으로 곧게, 앞바퀴가 막다른 선 1m 앞에 올 때까지 전진 ② 핸들 왼쪽 끝까지 → 후진(R),\n" +
                       "차가 차고와 나란해지면 핸들을 풀고 곧게 ③ 뒷바퀴가 흰 확인선에 닿으면 정지 ④ 곧게 전진, 앞바퀴가 차고 입구를 1.5m쯤 벗어나면 핸들 오른쪽 끝까지 → 들어온 입구로",
                F = f, TimeLimit = 120f,
                Garage = new Area(new List<Vector2> { f.W(-2.6f, 8f), f.W(-10.6f, 8f), f.W(-10.6f, 13.2f), f.W(-2.6f, 13.2f) }),
                ConfirmLine = conf,
                Begin = new Gate(f, 0f, -2.6f, 2.6f),
                End = new Gate(new Frame(f.O, N), 0f, -2.6f, 2.6f),
                Spawn = SpawnAt(18f, 87.7f, E)
            });
        }

        void ModIntersection(string name, Frame f, float stopY, int turn, Frame exit, Pose spawn)
        {
            MeshKit.AddRect(white, f, -1.5f, 1.5f, stopY, stopY + 0.3f, Hf, 0.012f);
            string how = turn == 0 ? "녹색에 직진 통과." : (turn < 0 ? "좌측 깜빡이(Q)를 켜고 녹색·좌회전 화살표에 좌회전." : "우측 깜빡이(E)를 켜고 우회전. 적색이면 정지선에서 일단 멈춘 뒤 우회전.");
            C.Tasks.Add(new IntersectionTask
            {
                Name = name,
                Hint = how + (LicenseSpec.IsRegular(C.License)
                    ? "\n황색·적색이면 정지선 앞에 정지. 신호를 어기거나 앞범퍼가 정지선을 넘으면 실격, 교차로 안에서 20초 이상 멈추면 -5점."
                    : "\n황색·적색이면 정지선 앞에 정지. 교차로 안에서 이유 없이 20초 이상 멈추면 감점, 30초면 실격."),
                F = f, StopY = stopY, Turn = turn,
                Axis = Mathf.Abs(Mathf.Cos(f.H)) > 0.5f ? 0 : 1,
                Begin = new Gate(f, 0f, -2f, 2f), End = new Gate(exit, 0f, -2f, 2f),
                Spawn = spawn
            });
        }

        void ModRailroad()
        {
            var f = new Frame(V(139.2f, 60f), N);
            const float stopY = 10.5f;
            MeshKit.AddRect(white, f, -1.5f, 1.5f, stopY, stopY + 0.3f, Hf, 0.012f);
            Paint(f, 0f, stopY - 2.5f, "정지", 1.2f);
            MeshKit.AddRect(concrete, f, -4.9f, 1.8f, stopY + 2f, stopY + 5.2f, Hf, 0.006f);
            var steel = MeshKit.Lit(new Color(0.42f, 0.38f, 0.35f), 0.7f); var wood = MeshKit.Lit(new Color(0.25f, 0.18f, 0.12f), 0.05f);
            foreach (float ry in new[] { stopY + 2.9f, stopY + 4.3f })
                MeshTools.Box(root, Geo.To3(f.W(1.0f, ry), 0.0f), new Vector3(16f, 0.06f, 0.07f), 0.01f, steel);
            for (float x = 2.2f; x < 9f; x += 0.59f) MeshTools.Box(root, Geo.To3(f.W(x, stopY + 3.6f), -0.05f), new Vector3(0.24f, 0.1f, 2.3f), 0.02f, wood);
            BoardSign(f, 2.5f, stopY - 6f, "철길\n건널목", SignYellow, Color.black);
            BoardSign(f, 2.5f, stopY - 3.5f, "일시정지", SignRed, Color.white);
            C.Tasks.Add(new StopLineTask
            {
                Name = "철길건널목 일시정지", What = "철길건널목",
                Hint = "정지선 앞 1m 이내에 완전히 멈춰 좌우를 확인한 뒤 통과.",
                F = f, StopY = stopY,
                Begin = new Gate(f, 0f, -2f, 2f), End = new Gate(f, 17f, -2f, 2f),
                Spawn = SpawnAt(139.2f, 51f, N)
            });
        }

        void ModGear()
        {
            var f = new Frame(V(120f, 91f), Wst); // 변속 구간 x = 97 → 57 (40m)
            foreach (float y in new[] { 23f, 63f }) MeshKit.AddRect(white, f, -1.6f, 1.5f, y, y + 0.3f, Hf, 0.012f);
            Paint(f, 0f, 20.5f, "변속", 1.3f);
            SpeedSign(f, 2.6f, 13f, true);   // 시작 10m 전 최저속도
            SpeedSign(f, 2.6f, 53f, false);  // 종료 10m 전 최고속도
            C.Tasks.Add(new GearTask
            {
                Name = "기어변속코스 전진",
                Hint = "2단으로 속도를 붙여 진입 → 시작선에서 클러치 밟고 3단 → 20km/h 이상 유지\n" +
                       "→ 종료선 전에 감속하며 2단으로 변속해 통과 (하나라도 못 하면 -10점). 이후 다시 20km/h 이하.",
                F = f, ZoneStart = 23f, ZoneEnd = 63f, ExcludeSpeedRule = true,
                Begin = new Gate(f, 0f, -2f, 2f), End = new Gate(f, 76f, -2f, 2f),
                Spawn = SpawnAt(129f, 91f, Wst)
            });
        }

        // 평행주차: 폭 3.5, 길이 15, 확인선은 안쪽 선에서 30cm
        void ModParallel()
        {
            var f = new Frame(V(60.2f, 30.2f), Wst);
            MeshKit.AddRect(concrete, f, -1.4f, 1.5f, 6f, 25f, Hf, 0.006f);
            MeshKit.AddRect(concrete, f, 1.5f, 5.3f, 7.75f, 23.25f, Hf, 0.006f);
            AddDetection(new List<Vector2> { f.W(1.5f, 8f), f.W(5.0f, 8f), f.W(5.0f, 23f), f.W(1.5f, 23f) }, "평행주차코스");
            var conf = AddConfirm(f.W(4.6f, 8.6f), f.W(4.6f, 22.4f), 0.2f, "평행주차코스");
            MeshKit.AddRect(white, f, 1.5f, 1.65f, 8.1f, 22.9f, Hf, 0.02f);
            BoardSign(f, 6.6f, 4.5f, "P 주차", new Color(0.1f, 0.25f, 0.65f), Color.white);
            C.Tasks.Add(new ParallelTask
            {
                Name = "평행주차코스 주차", Voice = "parallel",
                Hint = "흰 선과 30cm 간격으로 나란히 전진 → 뒷바퀴가 주차칸 앞쪽 끝을 1m쯤 남기고 정지 → 핸들 오른쪽 끝까지 돌려 후진(R)\n" +
                       "→ 차가 45~50° 들어가면 핸들 왼쪽 끝까지 돌려 나란해질 때까지 후진 → 우측 앞·뒤 바퀴가 흰 확인선에 동시에 닿으면 정지 → 전진으로 출발",
                F = f, TimeLimit = 120f,
                Bay = new Area(new List<Vector2> { f.W(1.5f, 8f), f.W(5.0f, 8f), f.W(5.0f, 23f), f.W(1.5f, 23f) }),
                ConfirmLine = conf,
                Begin = new Gate(f, 5f, -8f, 2f), End = new Gate(f, 36f, -8f, 2f),
                Spawn = SpawnAt(56f, 30.2f, Wst), ActiveAtSpawn = true
            });
        }

        void ModEnd()
        {
            var f = new Frame(V(24f, 30.2f), Wst);
            MeshKit.AddRect(white, f, -7.2f, 1.6f, 10.8f, 11.3f, Hf, 0.012f);
            foreach (float x in new[] { 0f, -2.9f, -5.8f }) Paint(f, x, 8.6f, "종료", 1.3f);
            BoardSign(f, 2.6f, 4.5f, "서행", SignRed, Color.white);
            C.Tasks.Add(new EndTask
            {
                Name = "종료",
                Hint = "우측 깜빡이(E)를 켜고 도로 오른쪽에 붙여 종료선을 통과.",
                F = f, EndY = 10.8f,
                Begin = new Gate(f, 0.5f, -8f, 2f),
                Spawn = SpawnAt(38f, 30.2f, Wst)
            });
        }

        // 돌발: 시험 중 아래 지점 가운데 한 곳에서 무작위로 발생(연습은 첫 지점)
        void ModEmergency()
        {
            C.Emergency = new EmergencyTask
            {
                Name = "돌발상황 급정지 및 출발",
                Hint = "차 안 경광등이 켜지고 경보가 울리면 2초 이내 정지(클러치+브레이크),\n정지 후 3초 이내 비상등(H). 경보가 꺼지면 비상등을 끄고 출발.",
                Triggers = new[] {
                    new Frame(V(36f, 48.5f), Wst), new Frame(V(64.8f, 66f), N), new Frame(V(5.1f, 62f), N),
                    new Frame(V(96f, 45.3f), E), new Frame(V(1.8f, 70f), S) },
                Spawn = SpawnAt(52f, 48.5f, Wst)
            };
        }

        // ───────────────────── 녹지(연석) ─────────────────────
        void BuildIslands()
        {
            // 방향전환 구역: 실제 시험장처럼 다른 면허용 T코스들이 함께 있음
            // 서쪽 두 모퉁이는 크게 깎음: 안쪽 차로 버스가 중앙선과 25cm 이상 떨어져 돌 수 있는 모양(더 좁히면 실격 없이 돌 수 없음)
            Island(Round(new[] { V(6.8f, 55.9f), V(12.3f, 50.4f), V(13, 50.4f), V(13, 61.7f), V(8.4f, 61.7f), V(8.4f, 66.5f), V(13, 66.5f), V(13, 86.2f), V(12.3f, 86.2f), V(6.8f, 80.7f) }, 4, 2.4f, 0.3f, 0.6f, 0, 0, 0.6f, 0.3f, 2.4f, 4), true);
            Island(Round(new[] { V(16.9f, 50.6f), V(19, 50.6f), V(19, 85.6f), V(16.9f, 85.6f) }, 1, 1, 1, 1), true);
            Island(Round(new[] { V(22.9f, 50.4f), V(28.4f, 50.4f), V(28.4f, 61.7f), V(24, 61.7f), V(24, 66.3f), V(28.4f, 66.3f), V(28.4f, 86.2f), V(22.9f, 86.2f), V(22.9f, 77), V(27, 77), V(27, 72.6f), V(22.9f, 72.6f) }, 2, 2, 0.6f, 0, 0, 0.6f, 2, 2, 0.6f, 0, 0, 0.6f), true);
            Island(Round(new[] { V(32.4f, 50.6f), V(34.7f, 50.6f), V(34.7f, 83.6f), V(32.4f, 83.6f) }, 1, 1, 1.1f, 1.1f), true);
            Island(Round(new[] { V(40.5f, 50.4f), V(50, 50.4f), V(50, 85.2f), V(40.5f, 85.2f), V(40.5f, 71), V(48.5f, 71), V(48.5f, 65.2f), V(40.5f, 65.2f) }, 2, 3, 4, 4, 1.3f, 0, 0, 1.3f), true);
            Island(Round(new[] { V(53.8f, 50.4f), V(59.2f, 50.4f), V(59.2f, 83.4f), V(53.8f, 83.4f), V(53.8f, 73.8f), V(57.6f, 73.8f), V(57.6f, 69.2f), V(53.8f, 69.2f) }, 1, 4, 2.6f, 2.6f, 0.6f, 0, 0, 0.6f), true);

            // 곡선코스 양옆
            var g = new List<Vector2>(sR); g.Reverse(); // 출구 → 입구
            var gp = new List<Vector2> { V(66.9f, 50.4f), V(117.5f, 50.4f) };
            gp.AddRange(g); gp.Add(V(sR[0].x, 80.4f)); gp.Add(V(72f, 80.4f)); gp.Add(V(66.9f, 74.5f));
            int gn = gp.Count;
            var gr = new float[gn]; gr[0] = 5; gr[1] = 3; gr[gn - 3] = 2.5f; gr[gn - 2] = 3; gr[gn - 1] = 3;
            Island(Round(gp.ToArray(), gr), true);
            var hp = new List<Vector2>(sL); // 입구 → 출구
            hp.Add(V(sL[sL.Count - 1].x, 52.2f)); hp.Add(V(134.4f, 52.2f)); hp.Add(V(134.4f, 86.2f)); hp.Add(V(108.8f, 86.2f)); hp.Add(V(sL[0].x, 79f));
            int hn = hp.Count;
            var hr = new float[hn]; hr[hn - 5] = 0.8f; hr[hn - 4] = 0.8f; hr[hn - 3] = 7; hr[hn - 2] = 3; hr[hn - 1] = 3;
            Island(Round(hp.ToArray(), hr), true);

            // 굴절코스 주변
            Island(Round(new[] { V(66.5f, 26.3f), V(87.9f, 26.3f), V(87.9f, 41.3f), V(125, 41.3f), V(125, 42.9f), V(66.5f, 42.9f) }, 7, 1.3f, 0, 0.7f, 0.7f, 4.5f), true);
            Island(Round(new[] { V(93.2f, 36), V(119.7f, 36), V(119.7f, 31), V(94.7f, 31), V(94.7f, 19.6f), V(78, 19.6f), V(78, 21), V(93.2f, 21) }, 1.3f, 2.4f, 2.4f, 0, 0.5f, 0.6f, 0.6f, 0), true);
            Island(Round(new[] { V(104, 9), V(130, 9), V(130, 20.5f), V(110, 20.5f), V(104, 14.5f) }, 2, 5.5f, 5.5f, 3, 2), true);
            Island(Round(new[] { V(72, 13.4f), V(100, 13.4f), V(100, 15), V(72, 15) }, 0.75f, 0.75f, 0.75f, 0.75f), false);

            // 평행주차 구역
            Island(Round(new[] { V(6.8f, 32), V(36.9f, 32), V(36.9f, 35.6f), V(52.5f, 35.6f), V(52.5f, 32), V(58.8f, 32), V(58.8f, 42.6f),
                V(47, 42.6f), V(47, 39.2f), V(39, 39.2f), V(39, 42.6f), V(32, 42.6f), V(32, 39.2f), V(24, 39.2f), V(24, 42.6f), V(17, 42.6f), V(17, 39.2f), V(9, 39.2f), V(9, 42.6f), V(6.8f, 42.6f) },
                1.2f, 0, 0, 0, 0, 3.2f, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.8f), true);
            foreach (float x in new[] { 9f, 24f, 39f }) MeshKit.AddRect(concrete, new Frame(V(x, 39.2f), N), 0f, 8f, 0f, 3.4f, Hf, 0.006f);

            Divider(14, 54, 8.65f); Divider(14, 54, 22.65f);
        }

        // ───────────────────── 노면 표시 ─────────────────────
        void RoadMarkings()
        {
            // 중앙선(황색): 바깥 순환로, 남북로, 동서로
            // 모퉁이 반경 6m: 안쪽·바깥쪽 차로 모두 대형버스(축간 4.8m)가 선을 넘지 않고 돌 수 있는 값
            CenterLine(6f, V(56, 46.9f), V(3.45f, 46.9f), V(3.45f, 89.7f), V(34f, 89.7f), V(46f, 89.2f), V(59f, 89.2f));
            CenterLine(6f, V(67.6f, 89.2f), V(137.6f, 89.2f), V(137.6f, 46.9f), V(129f, 46.9f));
            CenterLine(0f, V(69.4f, 46.9f), V(129f, 46.9f));
            CenterLine(0f, V(63.2f, 55.5f), V(63.2f, 84.6f));
            CenterLine(7f, V(62.4f, 38f), V(62.4f, 11f), V(72f, 11f));
            // 차로 점선: 출발 도로, 종료 도로
            Dashed(V(10, 4.2f), V(64, 4.2f), 3f, 3f); Dashed(V(104, 4.2f), V(126, 4.2f), 3f, 3f);
            Dashed(V(16, 28.7f), V(54, 28.7f), 3f, 3f); Dashed(V(16, 25.8f), V(54, 25.8f), 3f, 3f);
            // 가장자리선(연석에서 30cm)
            foreach (var isl in C.Islands)
            {
                if (isl.Bounds.height < 1.8f) continue;
                var o = MeshKit.Offset(isl.Poly, Geo.SignedArea(isl.Poly) > 0 ? -CurbGap : CurbGap); o.Add(o[0]);
                MeshKit.AddLine(yellow, o, 0.1f, Hf, 0.010f);
            }
            var ob = MeshKit.Offset(C.Pavement.Poly, Geo.SignedArea(C.Pavement.Poly) > 0 ? 0.3f : -0.3f); ob.Add(ob[0]);
            MeshKit.AddLine(yellow, ob, 0.1f, Flat, 0.010f);

            // 안전지대: 북쪽 삼거리 삼각형, 막힌 T코스의 황·흑 사선
            for (int k = 0; k < 3; k++)
            {
                float d = k * 0.75f;
                Line(yellow, LineW, V(59.3f + d * 1.7f, 88.9f - d * 0.6f), V(67.1f - d * 1.7f, 88.9f - d * 0.6f), V(63.2f, 84.8f + d * 1.2f), V(59.3f + d * 1.7f, 88.9f - d * 0.6f));
            }
            Hatch(13.2f, 16.7f, 71f, 85f); Hatch(19.2f, 22.7f, 51f, 69f); Hatch(28.6f, 32.2f, 70f, 85f);
            Hatch(34.9f, 40.3f, 51f, 57f); Hatch(50.2f, 53.6f, 51f, 66f);

            // 화살표·예고 표시
            Arrow(new Frame(V(37, 48.5f), Wst), 0); Arrow(new Frame(V(110, 48.5f), Wst), 0); Diamond(new Frame(V(80, 48.5f), Wst), 0f, 0f);
            Arrow(new Frame(V(50, 45.3f), E), 1); Diamond(new Frame(V(40, 45.3f), E), 0f, 0f); Arrow(new Frame(V(90, 45.3f), E), 0);
            Arrow(new Frame(V(64.4f, 33), N), 0); Diamond(new Frame(V(64.4f, 25), N), 0f, 0f); Arrow(new Frame(V(65, 62), N), 0);
            Arrow(new Frame(V(61.4f, 58), S), -1); Diamond(new Frame(V(61.4f, 66), S), 0f, 0f);
            Arrow(new Frame(V(5.1f, 60), N), 0); Arrow(new Frame(V(5.1f, 76), N), 1); Arrow(new Frame(V(26, 87.7f), E), 0);
            Arrow(new Frame(V(50, 91), Wst), 0); Arrow(new Frame(V(1.8f, 78), S), 0); Arrow(new Frame(V(1.8f, 57), S), -1);
            Arrow(new Frame(V(80, 84), E), 0); Arrow(new Frame(V(94, 84), E), 1); Arrow(new Frame(V(126, 48.5f), Wst), 0);
            Arrow(new Frame(V(116, 2.3f), E), 0); Arrow(new Frame(V(116, 6.2f), E), 0); Arrow(new Frame(V(137, 24), N), 0);
            Arrow(new Frame(V(112, 38.65f), Wst), 0); Arrow(new Frame(V(76, 23.65f), Wst), 1); Arrow(new Frame(V(139.2f, 56), N), 0);
            foreach (float y in new[] { 30.2f, 27.2f, 24.3f }) Arrow(new Frame(V(29, y), Wst), 0);

            // 교차로 횡단보도(너비 2m) 4방향
            Crosswalk(new Frame(V(62.9f, 50.6f), N), 3.4f, 2f); Crosswalk(new Frame(V(62.9f, 40.6f), N), 3.4f, 2f);
            Crosswalk(new Frame(V(66.6f, 46.9f), E), 3.0f, 2f); Crosswalk(new Frame(V(56.8f, 46.9f), E), 3.0f, 2f);
        }

        void Hatch(float x0, float x1, float y0, float y1)
        {
            MeshKit.AddRect(black, new Frame(V(0, 0), N), x0, x1, y0, y1, Hf, 0.005f);
            for (float y = y0 - (x1 - x0); y < y1; y += 0.9f)
            {
                float a = Mathf.Max(x0, x0 + (y0 - y)), b = Mathf.Min(x1, x0 + (y1 - y));
                if (b - a < 0.2f) continue;
                MeshKit.AddLine(yellow, new List<Vector2> { V(a, y + a - x0), V(b, y + b - x0) }, 0.3f, Hf, 0.010f);
            }
        }

        void Fill(Frame f, params Vector2[] p) { MeshKit.AddPolygon(white, ToWorld(f, p), Hf, 0.012f); }

        /// <summary>진행방향 화살표. turn: -1 좌, 0 직진, 1 우</summary>
        void Arrow(Frame f, int turn)
        {
            Fill(f, V(-0.09f, -2f), V(0.09f, -2f), V(0.09f, 0.9f), V(-0.09f, 0.9f));
            if (turn == 0) { Fill(f, V(-0.4f, 0.9f), V(0.4f, 0.9f), V(0f, 2.3f)); return; }
            float s = turn;
            Fill(f, V(-0.09f * s, 0.9f), V(0.5f * s, 0.9f), V(0.5f * s, 0.66f), V(-0.09f * s, 0.66f));
            Fill(f, V(0.5f * s, 0.3f), V(0.5f * s, 1.26f), V(1.15f * s, 0.78f));
        }

        void Diamond(Frame f, float x, float y)
        {
            MeshKit.AddLine(white, ToWorld(f, new[] { V(x, y - 2.2f), V(x - 0.65f, y), V(x, y + 2.2f), V(x + 0.65f, y), V(x, y - 2.2f) }), 0.18f, Hf, 0.012f);
        }

        void Crosswalk(Frame f, float half, float len)
        {
            for (float x = -half; x < half - 0.2f; x += 0.9f) MeshKit.AddRect(white, f, x, x + 0.45f, 0f, len, Hf, 0.012f);
        }

        void Paint(Frame f, float x, float y, string text, float size)
        {
            Vector2 p = f.W(x, y);
            var tm = MeshKit.Text(root, text, Geo.To3(p, Hf(p) + 0.03f), Quaternion.LookRotation(Vector3.down, f.Fwd3), size, new Color(0.9f, 0.9f, 0.88f));
            tm.transform.localScale = new Vector3(1f, 1.6f, 1f);
        }
    }
}
