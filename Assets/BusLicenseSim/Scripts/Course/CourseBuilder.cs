using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 장내기능시험장을 코드로 생성한다.
    /// 배치·진행 순서: 용인운전면허시험장 1종 대형 코스(위성사진에서 잰 위치, 실제 주행 영상의 순서).
    ///   출발 → 횡단보도 → 경사로 → 굴절 → 교차로(직진) → 곡선 → 교차로(직진) → 방향전환 → 교차로(좌회전)
    ///   → 철길건널목 → 기어변속 → 평행주차 → 교차로(우회전) → 종료, 돌발 1회
    /// 과제 치수: 도로교통법 시행규칙 [별표 23](2026.2.24 개정). 나머지 도로 치수는 사진에서 잰 근사값.
    /// 좌표: x = 동쪽(m), y = 북쪽(m). 실제 시험장은 북쪽에서 동쪽으로 약 17.5도 돌아가 있다(여기서는 바로 세움).
    /// 건물·나무 등 주변 풍경은 CourseScenery.cs 에 있다.
    /// </summary>
    public partial class CourseBuilder
    {
        const float LineW = 0.15f, DetW = 0.12f, CurbH = 0.15f, CurbGap = 0.3f;
        const float N = 0f, E = Mathf.PI * 0.5f, S = Mathf.PI, Wst = -Mathf.PI * 0.5f;
        float SiteW = 95.5f, SiteH = 75.3f;

        CourseData C;
        Transform root;
        MeshKit.Batch asphalt, concrete, grass, curb, yellow, white, confirm, black, hillTop;
        System.Func<Vector2, float> Hf;
        static readonly System.Func<Vector2, float> Flat = p => 0f;
        readonly System.Random rnd = new System.Random(11);

        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        /// <summary>장내 코스를 도로주행 지도 안에 놓을 때(1·2종 보통): 둘레 땅·산·숲·도시는 짓지 않는다.</summary>
        public static bool Merged;
        public static CourseData Build(Transform parent, LicenseKind license = LicenseKind.Class1Large, bool road = false)
        {
            var b = new CourseBuilder();
            if (road && LicenseSpec.IsRegular(license)) return b.RunRoad(parent, license);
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
            yellow = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.88f, 0.60f, 0.08f), 0.55f));
            white = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.84f, 0.84f, 0.82f), 0.75f));
            confirm = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.80f, 0.80f, 0.80f), 0.45f));
            black = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.10f, 0.10f, 0.10f), 0.4f));

            PaintBatches();
            var outer = Round(new[] { V(-0.4f, -5f), V(85.2f, -5f), V(85.2f, 47.2f), V(95.5f, 47.2f), V(95.5f, 75.3f), V(13f, 75.3f), V(9.1f, 60f), V(8f, 52f), V(8.2f, 45f), V(4.5f, 40f), V(-0.4f, 33f) },
                6, 6, 0, 3, 3, 5, 4, 4, 3, 3, 4);
            C.Pavement = new Area(outer);
            MeshKit.AddPolygon(asphalt, outer, Flat, 0f);
            Curb(outer, false);
            C.Signal = new TrafficLight();

            // 진행 순서대로 과제 등록
            ModStart();
            ModCrosswalk();
            ModHill();
            ModCrank();
            ModIntersection("교차로 ① 직진", new Frame(V(52.5f, 50f), S), 8f, 0, new Frame(V(50.6f, 22f), S), SpawnAt(52.6f, 57.6f, S));
            ModSCurve();
            ModIntersection("교차로 ② 직진", new Frame(V(30f, 33f), E), 15.5f, 0, new Frame(V(56.5f, 31.2f), E), SpawnAt(22f, 33f, E));
            ModTurnaround();
            ModIntersection("교차로 ③ 좌회전", new Frame(V(54.1f, 12f), N), 13.2f, -1, new Frame(V(44f, 37.3f), Wst), SpawnAt(54.1f, 4.5f, N));
            ModRailroad();
            ModGear();
            ModParallel();
            ModIntersection("교차로 ④ 우회전", new Frame(V(70f, 36.2f), Wst), 8.7f, 1, new Frame(V(56.6f, 43.5f), N), SpawnAt(70.6f, 36.2f, Wst));
            // 주차칸 바로 앞이 교차로라서, 주차를 마치고 나오면 시작선 없이 이어진다
            C.Tasks[C.Tasks.Count - 1].Begin = null; C.Tasks[C.Tasks.Count - 1].AutoBegin = true;
            ModEnd();
            ModEmergency();

            BuildIslands();
            RoadMarkings();
            IntersectionFurniture();
            YonginLarge();

            asphalt.Build("Asphalt", root); concrete.Build("ConcretePads", root); hillTop.Build("Hill", root);
            grass.Build("Islands", root); curb.Build("Curbs", root);
            yellow.Build("YellowLines", root); white.Build("WhiteLines", root);
            confirm.Build("ConfirmLines", root); black.Build("BlackHatch", root); BuildPaint();
            Routes();

            foreach (var l in C.Legs) C.RouteLength += l.Length;
            RoadDetails();
            C.Center = new Vector3(SiteW * 0.5f, 0f, SiteH * 0.5f);
            C.Extent = SiteW;
            return C;
        }

        void Leg(int first, float[] r, List<Vector2> p) { C.Legs.Add(new RouteLeg(Geo.Fillet(p, r, 12), first)); }
        int IndexOf<T>() where T : ExamTask { return C.Tasks.FindIndex(t => t is T); }

        /// <summary>길 안내용 주행 경로(차로 한가운데).</summary>
        void Routes()
        {
            var a = new List<Vector2> { V(91, 73.35f), V(12.4f, 73.35f), V(12.4f, 46.2f), V(33.35f, 46.2f), V(33.35f, 61.2f), V(52.5f, 61.2f), V(52.5f, 40f), V(50.6f, 29f), V(50.6f, 1f), V(38.9f, 1f) };
            var r = new List<float> { 0, 8, 7, 3, 3, 6.5f, 10, 10, 6, 4.5f };
            foreach (var q in C.SPath) { a.Add(q); r.Add(0); }
            float ex = C.SPath[C.SPath.Count - 1].x;
            a.AddRange(new[] { V(ex, 33f), V(46f, 33f), V(57f, 31.4f), V(63.4f, 31.4f), V(63.4f, 14f) }); r.AddRange(new[] { 4.5f, 10, 10, 5, 0 });
            Leg(0, r.ToArray(), a);
            Leg(IndexOf<TurnaroundTask>() + 1, new float[] { 0, 5, 6, 6, 5, 7, 7, 6.5f, 7, 6.5f, 0 }, new List<Vector2> { V(63.4f, 16f), V(63.4f, 31.2f), V(79.2f, 31.2f), V(79.2f, 1f), V(54.1f, 1f), V(54.1f, 37.3f), V(2.1f, 37.3f), V(2.1f, -3f), V(83f, -3f), V(83f, 36.2f), V(64f, 36.2f) });
            Leg(IndexOf<ParallelTask>() + 1, new float[] { 0, 6, 5, 0 }, new List<Vector2> { V(82f, 36.2f), V(56.6f, 36.2f), V(56.6f, 49.2f), V(88f, 49.2f) });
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
            C.Islands.Add(new Area(poly)); if (green) lawns.Add(new Area(MeshKit.Offset(poly, 0.22f * (Geo.SignedArea(poly) > 0 ? 1f : -1f))));
            Curb(poly, true);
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
        void ModStart()
        {
            var f = new Frame(V(81.5f, 73.35f), Wst);
            MeshKit.AddRect(white, f, -5.1f, 1.6f, 0f, 0.5f, Hf, 0.012f);
            Paint(f, 0f, 2.6f, "출발", 1.2f); Paint(f, -3.6f, 2.6f, "출발", 1.2f);
            Sign(f, 3.0f, 5f, "max20", null, 0.8f);
            var t = new StartTask
            {
                Name = "출발",
                Hint = "① 클러치 밟고 시동(I) ② 안전벨트(B) ③ 공기압 5.5bar 이상 ④ 클러치(Shift) 밟고 2단(2)\n" +
                       "⑤ 좌측 깜빡이(Q) ⑥ 주차브레이크 해제(P) ⑦ 클러치를 천천히 떼며 출발 ⑧ 차로에 들어서면 깜빡이 끄기",
                F = f, AutoBegin = true, EndByRear = false,
                End = new Gate(f, 8.5f, -6f, 2f),
                Spawn = SpawnAt(81.5f + 7.3f, 73.35f, Wst)
            };
            C.StartPose = t.Spawn;
            C.Tasks.Add(t);
        }

        void ModCrosswalk()
        {
            var f = new Frame(V(73f, 73.35f), Wst);
            const float stopY = 4.0f; // x = 69
            MeshKit.AddRect(white, f, -5.1f, 1.6f, stopY, stopY + 0.3f, Hf, 0.012f);
            for (float x = -5.1f; x < 1.4f; x += 0.9f) MeshKit.AddRect(white, f, x, Mathf.Min(1.6f, x + 0.45f), stopY + 3.3f, stopY + 7.8f, Hf, 0.012f);
            Arrow(new Frame(f.W(0f, -11.8f), f.H), 0); Arrow(new Frame(f.W(-3.6f, -11.8f), f.H), 0); Diamond(f, 0f, -0.6f); Diamond(f, -3.6f, -0.6f);
            Sign(f, 3.0f, stopY - 3f, "walk", "p_walk");
            C.Tasks.Add(new StopLineTask
            {
                Name = "횡단보도 일시정지", What = "횡단보도",
                Hint = "정지선 앞 1m 이내(앞범퍼 기준)에 완전히 멈췄다가 출발. 멈출 때는 클러치도 함께 밟으세요.",
                F = f, StopY = stopY,
                Begin = new Gate(f, 0f, -6f, 2f), End = new Gate(f, 15.5f, -6f, 2f),
                Spawn = SpawnAt(81.2f, 73.35f, Wst)
            });
        }

        void ModHill()
        {
            var f = new Frame(V(60.5f, 73.35f), Wst);
            float height = 1.5f, up = height / 0.12f, top = 4f, down = height / 0.088f, approach = 3.5f; // 경사 시작 x = 57, 실제 구획선 x = 56·46 에 맞춘 12%
            var hill = new HillRegion { F = new Frame(f.W(0f, approach), f.H), XMin = -5.2f, XMax = 1.65f, Up = up, Top = top, Down = down, Height = height };
            C.Hills.Add(hill);
            var L = new List<Vector2>(); var R = new List<Vector2>();
            float len = up + top + down;
            for (int i = 0; i <= 80; i++) { float y = len * i / 80f; L.Add(hill.F.W(-5.2f, y)); R.Add(hill.F.W(1.65f, y)); }
            MeshKit.AddStrip(hillTop, L, R, Hf, 0.006f, true);
            // 경사구획선(백색 30cm): 오르막 시작 1m 지점, 상부 곡선부 시작 1m 못 미친 지점
            foreach (float y in new[] { 0.7f, up - 1f })
                for (int k = 0; k < 2; k++) MeshKit.AddRect(white, hill.F, -5.0f + k * 3.45f, -2.05f + k * 3.45f, y, y + 0.3f, Hf, 0.02f);
            MeshKit.AddLine(white, new List<Vector2> { hill.F.W(-1.8f, 0f), hill.F.W(-1.8f, len) }, LineW, Hf, 0.02f);
            Paint(f, 0f, 1.7f, "경사로", 0.8f);
            // 방호벽(가장자리선 바깥)
            foreach (float x in new[] { -5.45f, 1.95f })
            {
                C.AddWall(hill.F.W(x, 0f), hill.F.W(x, len), 0.14f, "경사로 방호벽");
                StripedWall(hill.F, x, len, p => hill.HeightAt(hill.F.W(0f, hill.F.S(p))) + 0.6f);
            }
            Sign(f, 3.0f, approach - 2f, "hill", "p_hill");
            C.Tasks.Add(new HillTask
            {
                Name = "경사로 정지 및 출발",
                Hint = "흰 경사구획선 2개 사이(정지구간)에 앞범퍼가 오도록 멈춰 3초 이상 대기.\n" +
                       "주차브레이크(P) → 클러치 밟고 1~2단 → 가속(W)하며 반클러치 → 차가 버티면 주차브레이크 해제(P) → 출발. 50cm 이상 밀리면 -10점",
                F = f, Hill = hill, ZoneStart = 1f, ZoneEnd = up - 1f,
                Begin = new Gate(f, 0f, -6f, 2f), End = new Gate(f, approach + len + 1f, -6f, 2f),
                Spawn = SpawnAt(71f, 73.35f, Wst)
            });
        }

        // 굴절: 폭 4.7, 모퉁이 사이(통로 중심 간격) 15, 출입구쪽 6, 모퉁이 반경 1.5. 동쪽으로 들어가 좌→우로 꺾는다.
        void ModCrank()
        {
            var f = new Frame(V(25f, 46.2f), E);
            var left = Geo.Fillet(ToWorld(f, new[] { V(-2.35f, 0f), V(-2.35f, 6f), V(-17.35f, 6f), V(-17.35f, 16.7f) }), new[] { 0f, 1.5f, 0f, 0f }, 10);
            var right = Geo.Fillet(ToWorld(f, new[] { V(2.35f, 0f), V(2.35f, 10.7f), V(-12.65f, 10.7f), V(-12.65f, 16.7f) }), new[] { 0f, 0f, 1.5f, 0f }, 10);
            AddDetection(left, "굴절코스"); AddDetection(right, "굴절코스");
            MeshKit.AddPolygon(concrete, Poly(left, right), Flat, 0.006f);
            Sign(f, 3.6f, -4f, "crank", "p_crank"); Paint(f, 0f, -3f, "굴절", 1.2f);
            C.Tasks.Add(new LineCourseTask
            {
                Name = "굴절코스 전진·통과", Voice = "crank",
                Hint = "우측 선과 30cm 간격으로 진입 → 왼쪽 앞바퀴가 안쪽 모퉁이를 1m쯤 지나면 멈추고 핸들을 왼쪽 끝까지.\n" +
                       "한 번에 안 되면 앞바퀴가 선에 닿기 전에 멈추고, 후진(R)으로 조금 물러나 다시 꺾으세요. 나갈 때는 반대로 오른쪽. 지정시간 2분",
                F = f, TimeLimit = 120f,
                Begin = new Gate(f, 0f, -2.35f, 2.35f),
                End = new Gate(new Frame(f.W(-15f, 16.7f), f.H), 0f, -2.35f, 2.35f),
                Spawn = SpawnAt(12.6f, 60f, S)
            });
        }

        // 곡선: 폭 4.2, 외측 반경 10(중심선 7.9), 외측 원주 3/8(135°) × 2. 북쪽으로 들어가 좌→우로 꺾는다.
        List<Vector2> sL, sR;
        void ModSCurve()
        {
            var f = new Frame(V(38.9f, 11.5f), N);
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
            for (int i = 1; i <= 3; i++) { P.Add(p + Geo.Fwd(h) * (0.5f * i)); H.Add(h); }
            p = P[P.Count - 1];
            sL = Along(P, H, -hw - CurbGap); sR = Along(P, H, hw + CurbGap);
            MeshKit.AddStrip(concrete, sL, sR, Flat, 0.006f, false);
            AddDetection(Along(P, H, -hw), "곡선코스"); AddDetection(Along(P, H, hw), "곡선코스");
            C.SPath = P;
            Sign(f, 3.4f, -1f, "scurve", "p_scurve"); Paint(f, 0f, -1.9f, "곡선", 1.2f);
            C.Tasks.Add(new LineCourseTask
            {
                Name = "곡선코스(S자) 전진·통과", Voice = "scurve",
                Hint = "폭 4.2m, 바깥쪽 반경 10m. 앞바퀴를 바깥쪽 선 가까이 붙여 아주 천천히 돌고,\n" +
                       "안쪽 미러로 뒷바퀴 간격을 확인하세요. 커브 방향이 바뀌는 곳에서 핸들을 풀어 반대로. 지정시간 2분",
                F = f, TimeLimit = 120f,
                Begin = new Gate(f, 0f, -hw, hw), End = new Gate(new Frame(p, h), 0f, -hw, hw),
                Spawn = SpawnAt(50.6f, 17f, S)
            });
        }

        // 방향전환: 폭 5.2, 차고 8, 출입구쪽 8, 모퉁이 반경 1.5, 확인선 1. 남쪽으로 들어가며 차고는 왼쪽, 들어온 입구로 되돌아 나온다.
        void ModTurnaround()
        {
            var f = new Frame(V(63.4f, 25.7f), S);
            var line = Geo.Fillet(ToWorld(f, new[] {
                V(2.6f, 0f), V(2.6f, 21.2f), V(-2.6f, 21.2f), V(-2.6f, 13.2f), V(-10.6f, 13.2f), V(-10.6f, 8f), V(-2.6f, 8f), V(-2.6f, 0f) }),
                new[] { 0f, 0f, 0f, 1.5f, 0f, 0f, 1.5f, 0f }, 10);
            AddDetection(line, "방향전환코스");
            MeshKit.AddPolygon(concrete, line, Flat, 0.006f);
            var conf = AddConfirm(f.W(-9.6f, 8.25f), f.W(-9.6f, 12.95f), 0.15f, "방향전환코스");
            Sign(f, 3.0f, -2f, "turn", null); Paint(f, 0f, -2f, "전환", 1.2f);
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
                Spawn = SpawnAt(54f, 31.6f, E)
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
            var f = new Frame(V(2.1f, 29f), S);
            const float stopY = 10.3f;
            MeshKit.AddRect(white, f, -1.5f, 1.5f, stopY, stopY + 0.3f, Hf, 0.012f);
            Paint(f, 0f, stopY - 2.2f, "정지", 1.15f);
            MeshKit.AddRect(concrete, f, -4.9f, 1.8f, stopY + 2f, stopY + 5.2f, Hf, 0.006f);
            var steel = MeshKit.Lit(new Color(0.42f, 0.38f, 0.35f), 0.7f); var wood = MeshKit.Lit(new Color(0.25f, 0.18f, 0.12f), 0.05f);
            foreach (float ry in new[] { stopY + 2.9f, stopY + 4.3f })
                MeshTools.Box(root, Geo.To3(f.W(1.0f, ry), 0.0f), new Vector3(16f, 0.06f, 0.07f), 0.01f, steel);
            for (float x = 2.2f; x < 9f; x += 0.59f) MeshTools.Box(root, Geo.To3(f.W(x, stopY + 3.6f), -0.05f), new Vector3(0.24f, 0.1f, 2.3f), 0.02f, wood);
            Sign(f, 2.5f, stopY - 6f, "train", "p_train");
            Sign(f, 2.5f, stopY - 3.5f, "stop", null, 0.85f);
            C.Tasks.Add(new StopLineTask
            {
                Name = "철길건널목 일시정지", What = "철길건널목",
                Hint = "정지선 앞 1m 이내에 완전히 멈춰 좌우를 확인한 뒤 통과.",
                F = f, StopY = stopY,
                Begin = new Gate(f, 0f, -2f, 2f), End = new Gate(f, 20f, -2f, 2f),
                Spawn = SpawnAt(6.4f, 36.4f, -2.2f)
            });
        }

        void ModGear()
        {
            var f = new Frame(V(12f, -3f), E); // 변속 구간 x = 22 → 62 (40m)
            foreach (float y in new[] { 10f, 50f }) MeshKit.AddRect(white, f, -1.6f, 1.5f, y, y + 0.3f, Hf, 0.012f);
            Paint(f, 0f, 7.5f, "변속", 1.15f);
            Sign(f, 2.7f, 0.3f, "min20", null, 0.8f);   // 시작 10m 전 최저속도
            Sign(f, 2.7f, 40f, "max20", null, 0.8f);  // 종료 10m 전 최고속도
            C.Tasks.Add(new GearTask
            {
                Name = "기어변속코스 전진",
                Hint = "2단으로 속도를 붙여 진입 → 시작선에서 클러치 밟고 3단 → 20km/h 이상 유지\n" +
                       "→ 종료선 전에 감속하며 2단으로 변속해 통과 (하나라도 못 하면 -10점). 이후 다시 20km/h 이하.",
                F = f, ZoneStart = 10f, ZoneEnd = 50f, ExcludeSpeedRule = true,
                Begin = new Gate(f, 0f, -2f, 2f), End = new Gate(f, 60f, -2f, 2f),
                Spawn = SpawnAt(3.6f, -2.9f, E)
            });
        }

        // 평행주차: 폭 3.5, 길이 15, 확인선은 안쪽 선에서 30cm
        void ModParallel()
        {
            var f = new Frame(V(88f, 36.2f), Wst); // 주차칸 x = 84 → 69, 도로 오른쪽(북쪽)
            const float b0 = 4f, b1 = 19f;
            MeshKit.AddRect(concrete, f, 1.5f, 5.3f, b0 - 0.25f, b1 + 0.25f, Hf, 0.006f);
            AddDetection(new List<Vector2> { f.W(1.5f, b0), f.W(5.0f, b0), f.W(5.0f, b1), f.W(1.5f, b1) }, "평행주차코스");
            var conf = AddConfirm(f.W(4.6f, b0 + 0.6f), f.W(4.6f, b1 - 0.6f), 0.2f, "평행주차코스");
            MeshKit.AddRect(white, f, 1.5f, 1.65f, b0 + 0.1f, b1 - 0.1f, Hf, 0.02f);
            Sign(f, 2.9f, b1 + 1.2f, "park", null);
            C.Tasks.Add(new ParallelTask
            {
                Name = "평행주차코스 주차", Voice = "parallel",
                Hint = "흰 선과 30cm 간격으로 나란히 전진 → 뒷바퀴가 주차칸 앞쪽 끝을 1m쯤 남기고 정지 → 핸들 오른쪽 끝까지 돌려 후진(R)\n" +
                       "→ 차가 45~50° 들어가면 핸들 왼쪽 끝까지 돌려 나란해질 때까지 후진 → 우측 앞·뒤 바퀴가 흰 확인선에 동시에 닿으면 정지 → 전진으로 출발",
                F = f, TimeLimit = 120f,
                Bay = new Area(new List<Vector2> { f.W(1.5f, b0), f.W(5.0f, b0), f.W(5.0f, b1), f.W(1.5f, b1) }),
                ConfirmLine = conf,
                LeaveS = b1 + 2.5f,
                Begin = new Gate(new Frame(V(83f, 27f), N), 0f, -2f, 2f), End = new Gate(f, b1 + 6f, -8f, 2f),
                Spawn = SpawnAt(83f, 18f, N)
            });
        }

        void ModEnd()
        {
            var f = new Frame(V(66f, 49.2f), E);
            MeshKit.AddRect(white, f, -5.5f, 1.7f, 17.5f, 18f, Hf, 0.012f);
            foreach (float x in new[] { 0f, -3.7f }) { Paint(f, x, 15.2f, "종료", 1.1f); Arrow(new Frame(f.W(x, 8f), f.H), 0); }
            Sign(f, 2.8f, 4.5f, "slow", null);
            C.Tasks.Add(new EndTask
            {
                Name = "종료",
                Hint = "우측 깜빡이(E)를 켜고 도로 오른쪽에 붙여 종료선을 통과.",
                F = f, EndY = 17.5f,
                Begin = new Gate(f, 1f, -6f, 2f),
                Spawn = SpawnAt(59.2f, 49.3f, E)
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
                    new Frame(V(28f, 37.3f), Wst), new Frame(V(12.5f, 57f), S), new Frame(V(32f, 33f), E),
                    new Frame(V(79.2f, 14f), S), new Frame(V(83f, 8f), N) },
                Spawn = SpawnAt(45f, 37.3f, Wst)
            };
        }

        // ───────────────────── 녹지(연석) ─────────────────────
        void BuildIslands()
        {
            // A 북서(굴절 위), B 가운데(굴절 안쪽), 북동
            Island(Round(new[] { V(18.3f, 48.85f), V(30.65f, 48.85f), V(30.65f, 63.85f), V(47.5f, 63.85f), V(53.6f, 60f), V(59f, 65f), V(57.5f, 67.9f), V(18.3f, 67.9f) }, 6, 1.3f, 0, 6, 1.2f, 1.2f, 0.8f, 7), true);
            Island(Round(new[] { V(10.8f, 39.5f), V(50.3f, 39.5f), V(50.3f, 58.55f), V(36f, 58.55f), V(36f, 43.55f), V(10.8f, 43.55f) }, 1.9f, 4, 7, 1.3f, 0, 1.9f), true);
            Island(Round(new[] { V(60.9f, 55f), V(90.3f, 55f), V(90.3f, 67.9f), V(60.9f, 67.9f) }, 3, 3, 3, 3), true);
            // 평행주차칸이 파인 녹지
            Island(Round(new[] { V(58.4f, 37.9f), V(68.7f, 37.9f), V(68.7f, 41.5f), V(84.3f, 41.5f), V(84.3f, 37.9f), V(85.25f, 37.9f), V(85.25f, 47.1f), V(58.4f, 47.1f) }, 3.8f, 0, 0, 0, 0, 0, 0, 4), true);
            // 방향전환 양옆
            Island(Round(new[] { V(56.3f, 2.6f), V(60.5f, 2.6f), V(60.5f, 28.4f), V(56.3f, 28.4f) }, 3.2f, 0.9f, 2.5f, 1.7f), true);
            Island(Round(new[] { V(66.3f, 2.6f), V(77.4f, 2.6f), V(77.4f, 28.4f), V(66.3f, 28.4f), V(66.3f, 18f), V(74.3f, 18f), V(74.3f, 12.2f), V(66.3f, 12.2f) }, 1, 5.5f, 6, 2.5f, 1.3f, 0, 0, 1.3f), true);

            // 곡선코스 양옆 (나가는 쪽 끝 1.5m 는 모퉁이를 둥글게 깎으려고 뺀다)
            var g = new List<Vector2>(sR); g.RemoveRange(g.Count - 3, 3); int gn = g.Count;
            g.AddRange(new[] { V(sR[sR.Count - 1].x, 30.9f), V(48.9f, 30.9f), V(48.9f, 8.6f), V(sR[0].x, 8.6f) });
            var gr = new float[g.Count]; gr[gn] = 4.5f; gr[gn + 1] = 4; gr[gn + 2] = 3.8f; gr[gn + 3] = 3.8f;
            Island(Round(g.ToArray(), gr), true);
            var h = new List<Vector2>(sL); int hn = h.Count;
            h.AddRange(new[] { V(sL[sL.Count - 1].x, 29.2f), V(7.4f, 29.2f), V(7.4f, 3.4f), V(32.3f, 3.4f), V(32.3f, 8.2f) });
            var hr = new float[h.Count]; hr[hn] = 1; hr[hn + 1] = 1; hr[hn + 2] = 4.5f; hr[hn + 3] = 2.3f; hr[hn + 4] = 2;
            Island(Round(h.ToArray(), hr), true);
        }

        // ───────────────────── 노면 표시 ─────────────────────
        void RoadMarkings()
        {
            // 중앙선(황색). 모퉁이와 갈림길에서는 끊는다(대형버스가 돌 때 앞바퀴가 크게 돈다)
            CenterLine(0f, V(13f, -1.1f), V(45f, -1.1f)); CenterLine(0f, V(63f, -1.1f), V(73f, -1.1f));
            CenterLine(0f, V(81.1f, 6f), V(81.1f, 24f)); CenterLine(0f, V(52.3f, 13f), V(52.3f, 23.5f)); CenterLine(0f, V(54.5f, 44.5f), V(54.5f, 50f));
            CenterLine(0f, V(3.6f, 7f), V(3.6f, 12.6f)); CenterLine(0f, V(3.6f, 17.2f), V(3.6f, 25f));
            CenterLine(0f, V(27f, 35.2f), V(46f, 35.2f)); CenterLine(0f, V(70f, 33.9f), V(76f, 33.9f));
            MeshKit.AddRect(white, new Frame(V(5.5f, 10.8f), N), -1.6f, 1.6f, 0f, 0.3f, Hf, 0.012f); // 반대쪽 철길 정지선
            // 차로 점선: 출발 도로, 서쪽 도로, 종료 도로
            Dashed(V(94f, 71.55f), V(82f, 71.55f), 3f, 3f); Dashed(V(79f, 71.55f), V(70f, 71.55f), 3f, 3f);
            Dashed(V(14.4f, 66f), V(14.4f, 52f), 3f, 3f); Dashed(V(62f, 51f), V(94f, 51f), 3f, 3f);
            // 가장자리선(연석에서 30cm)
            foreach (var isl in C.Islands)
            {
                if (isl.Bounds.height < 1.8f) continue;
                var o = MeshKit.Offset(isl.Poly, Geo.SignedArea(isl.Poly) > 0 ? -CurbGap : CurbGap); o.Add(o[0]);
                MeshKit.AddLine(yellow, o, 0.1f, Hf, 0.010f);
            }
            var ob = MeshKit.Offset(C.Pavement.Poly, Geo.SignedArea(C.Pavement.Poly) > 0 ? 0.3f : -0.3f); ob.Add(ob[0]);
            MeshKit.AddLine(yellow, ob, 0.1f, Flat, 0.010f);

            // 안전지대(황색 사선): 출발 도로와 종료 도로 사이, 방향전환코스 아래쪽
            Hatch(55.6f, 60.7f, 55.4f, 67.6f); Hatch(60.6f, 66.2f, 2.4f, 4.3f);

            // 화살표·예고 표시
            System.Action<float, float, float, int> ar = (x, y, h, t) => Arrow(new Frame(V(x, y), h), t);
            ar(12.6f, 64, S, 0); ar(16.2f, 60, S, 0); ar(12.6f, 54, S, -1); ar(16.2f, 54, S, -1);
            ar(52.5f, 54, S, 0); Diamond(new Frame(V(52.5f, 47), S), 0f, 0f); ar(56.6f, 45.5f, N, 1);
            ar(50.6f, 20, S, 0); ar(50.6f, 9.5f, S, 1); Diamond(new Frame(V(54.1f, 13), N), 0f, 0f); ar(54.1f, 20, N, -1); ar(43.5f, 1.6f, Wst, 1);
            ar(40.5f, 33, E, 0); Diamond(new Frame(V(34, 33), E), 0f, 0f); ar(38, 37.3f, Wst, 0); ar(14, 37.3f, Wst, -1); ar(72, 31.2f, E, 1);
            ar(79.2f, 22, S, 0); ar(79.2f, 9, S, 1); ar(72, 1, Wst, 0); ar(59.5f, 0.9f, Wst, 1);
            ar(2f, 4.5f, S, -1); ar(54, -3, E, 0); ar(75.5f, -3, E, -1); ar(83, 12, N, 0); ar(83, 25, N, -1);
            Diamond(new Frame(V(72f, 36.2f), Wst), 0f, 0f); ar(65, 36.2f, Wst, 1);
            // 교차로 안 회전 유도선: ③ 좌회전
            TurnGuide(V(52.2f, 30f), V(52.2f, 35.2f), V(47.6f, 35.2f));

            // 교차로 횡단보도 4방향
            Crosswalk(new Frame(V(54.35f, 37.7f), N), 3.7f, 2.4f); Crosswalk(new Frame(V(52.5f, 27.6f), N), 3.3f, 2.4f);
            Crosswalk(new Frame(V(47.8f, 35.2f), E), 4.0f, 2.2f); Crosswalk(new Frame(V(57.5f, 33.2f), E), 4.4f, 2.2f);
        }

        void Hatch(float x0, float x1, float y0, float y1)
        {
            for (float y = y0 - (x1 - x0); y < y1; y += 0.9f)
            {
                float a = Mathf.Max(x0, x0 + (y0 - y)), b = Mathf.Min(x1, x0 + (y1 - y));
                if (b - a < 0.2f) continue;
                MeshKit.AddLine(yellow, new List<Vector2> { V(a, y + a - x0), V(b, y + b - x0) }, 0.3f, Hf, 0.010f);
            }
        }

        void Crosswalk(Frame f, float half, float len)
        {
            for (float x = -half; x < half - 0.2f; x += 0.9f) MeshKit.AddRect(white, f, x, x + 0.45f, 0f, len, Hf, 0.012f);
        }

    }
}
