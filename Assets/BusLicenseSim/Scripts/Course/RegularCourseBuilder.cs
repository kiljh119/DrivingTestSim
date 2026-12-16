using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 1종 보통·2종 보통(수동/자동) 전용 장내기능시험장 생성기.
    /// 배치·순서: 용인운전면허시험장 1·2종 보통 코스(위성사진에서 잰 위치, 코스 안내 영상의 순서).
    ///   운전장치 조작 → 출발 → 경사로 → 교차로(좌회전) → 직각주차(T자) → 교차로(좌회전) → 윗길 → 가속 → 종료, 돌발 1회
    /// 연결도로: 차로 폭 3m 이상, 길가장자리선은 중앙선에서 3m, 연석은 그 바깥 25cm 이상([별표 23]). 채점하는 선은 칠한 선과 같은 자리다.
    /// 과제 치수: 도로교통법 시행규칙 [별표 23]·[별표 24]
    ///   총 연장 300m 이상, 경사로(높이 1.1m, 11.5%/8.2%, 정상 4m — 실제 구획선 간격에 맞춤),
    ///   직각주차(노폭 3.5m, 차고폭 3.0m, 차고길이 5.0m, 반경 1.0m, 확인선 1.0m), 가속 40m.
    /// </summary>
    public partial class CourseBuilder
    {
        CourseData RunRegular(Transform parent, LicenseKind license)
        {
            SiteW = 52f;
            SiteH = 99.7f;
            bool auto = LicenseSpec.IsAuto(license);

            C = new CourseData { License = license };
            root = new GameObject("Course_Regular").transform;
            root.SetParent(parent, false);
            Hf = p => C.Height(p);

            asphalt = new MeshKit.Batch(MeshTools.Surface("asphalt"));
            concrete = new MeshKit.Batch(MeshTools.Surface("concrete"));
            hillTop = new MeshKit.Batch(MeshTools.Surface("concrete")) { CastShadows = true };
            grass = new MeshKit.Batch(MeshTools.Surface("grass"));
            curb = new MeshKit.Batch(MeshTools.Surface("curb"));
            yellow = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.88f, 0.60f, 0.08f), 0.55f));
            white = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.84f, 0.84f, 0.82f), 0.75f));
            confirm = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.82f, 0.82f, 0.82f), 0.45f));
            black = new MeshKit.Batch(MeshTools.RoadPaint(new Color(0.10f, 0.10f, 0.10f), 0.4f));

            PaintBatches();
            var outer = Round(new[] { V(1.5f, 2.5f), V(52f, 2.5f), V(52f, 83.4f), V(36.2f, 83.4f), V(36.2f, 99.7f), V(1.5f, 99.7f) }, 6, 2, 8, 1.5f, 7.5f, 7);
            C.Pavement = new Area(outer);
            MeshKit.AddPolygon(asphalt, outer, Flat, 0f);
            Curb(outer, false);
            C.Signal = new TrafficLight();

            RegDeviceAndStart(auto);
            RegHill(auto);
            RegIntersections();
            RegTParking(auto);
            RegLeftIntersection();
            RegAccel(auto);
            RegEnd();
            RegEmergency(auto);

            RegBuildIslands();
            RegRoadMarkings();
            RegIntersectionFurniture();
            YonginRegular();

            asphalt.Build("Asphalt", root); concrete.Build("ConcretePads", root); hillTop.Build("Hill", root);
            grass.Build("Islands", root); curb.Build("Curbs", root);
            yellow.Build("YellowLines", root); white.Build("WhiteLines", root);
            confirm.Build("ConfirmLines", root); black.Build("BlackHatch", root); BuildPaint();
            Leg(0, new float[] { 0, 6.5f, 6.5f, 3, 0 }, new List<Vector2> { V(47.15f, 8f), V(47.15f, 78.3f), V(30.5f, 78.3f), V(30.5f, 40.4f), V(14f, 40.4f) });
            Leg(IndexOf<RegularTParkTask>() + 1, new float[] { 0, 3, 4.5f, 4, 6, 6.5f, 5, 5.5f, 4, 0 }, new List<Vector2> { V(16f, 40.4f), V(30.5f, 40.4f), V(30.5f, 7.45f), V(6.6f, 7.45f), V(6.6f, 78.25f), V(34.35f, 78.25f), V(34.35f, 97.8f), V(3.3f, 97.8f), V(3.3f, 4.4f), V(25f, 4.4f) });
            foreach (var l in C.Legs) C.RouteLength += l.Length;
            RoadDetails();
            C.Center = new Vector3(SiteW * 0.5f, 0f, SiteH * 0.5f);
            C.Extent = SiteH;
            return C;
        }

        void RegDeviceAndStart(bool auto)
        {
            Pose startSpawn = SpawnAt(47.15f, 9.6f, N);
            C.StartPose = startSpawn;

            // 1. 정지상태 운전장치 조작 (별표 24: 기어변속·전조등·방향지시등·와이퍼 중 무작위 2개, 연습은 4개 전체)
            C.Tasks.Add(new DeviceCheckTask
            {
                Name = "운전장치 조작",
                Hint = "정지 상태에서 안내 음성이 끝난 뒤 10초 안에 장치를 조작하고 원위치로 되돌립니다.\n" +
                       "· 전조등(L) 켜기 → 상향등(K) → 전조등(L) 끄기   · 좌/우 깜빡이(Q/E) 켰다 끄기   · 와이퍼(J) 켰다 끄기\n" +
                       (auto ? "· 기어변속: 브레이크(S) 밟고 D(1) 또는 R 넣었다가 P(Z) 복귀"
                             : "· 기어변속: 클러치(Shift) 밟고 1~2단 넣었다가 중립(N) 복귀"),
                F = new Frame(V(47.15f, 9.6f), N),
                AutoBegin = true,
                ActiveAtSpawn = true,
                Spawn = startSpawn
            });

            // 2. 출발
            var f = new Frame(V(47.15f, 14.5f), N);
            MeshKit.AddRect(white, f, -1.45f, 4.5f, 0f, 0.5f, Hf, 0.012f);
            Crosswalk(new Frame(V(48.6f, 16.4f), N), 2.95f, 2.2f);
            foreach (float x in new[] { 0f, 3.05f }) { Paint(f, x, 7.4f, "출발", 1.0f); Arrow(new Frame(f.W(x, 12.4f), f.H), 0); }
            Sign(f, 5.25f, 4.5f, "max20", null, 0.8f);
            C.Tasks.Add(new StartTask
            {
                Name = "출발",
                Hint = auto
                    ? "① 브레이크(S) 밟고 시동(I) ② 안전벨트(B) ③ D단(1) 변속 ④ 좌측 깜빡이(Q)\n⑤ 주차브레이크 해제(P) ⑥ 브레이크를 떼고 부드럽게 출발 ⑦ 차로 진입 후 깜빡이 끄기"
                    : "① 클러치(Shift) 밟고 시동(I) ② 안전벨트(B) ③ 1단(1) 변속 ④ 좌측 깜빡이(Q)\n⑤ 주차브레이크 해제(P) ⑥ 반클러치로 부드럽게 출발 ⑦ 차로 진입 후 깜빡이 끄기",
                F = f, AutoBegin = true, EndByRear = false,
                End = new Gate(f, 8.5f, -2f, 5f),
                Spawn = startSpawn
            });
        }

        void RegHill(bool auto)
        {
            var f = new Frame(V(47.15f, 31.5f), N);
            // 별표 23: 높이 1m 이상(1.1m), 오르막 10~12.5%(11.5%), 정상부 4m, 내리막 6.5~9%(8.2%). 실제 콘크리트 구간 y = 36.5 ~ 63.5
            float height = 1.1f, up = height / 0.115f, top = 4f, down = height / 0.082f, approach = 5f;
            var hill = new HillRegion { F = new Frame(f.W(0f, approach), f.H), XMin = -2.5f, XMax = 4.8f, Up = up, Top = top, Down = down, Height = height };
            C.Hills.Add(hill);
            var L = new List<Vector2>(); var R = new List<Vector2>();
            float len = up + top + down;
            for (int i = 0; i <= 70; i++) { float y = len * i / 70f; L.Add(hill.F.W(-2.5f, y)); R.Add(hill.F.W(4.8f, y)); }
            MeshKit.AddStrip(hillTop, L, R, Hf, 0.006f, true);
            foreach (float y in new[] { 0.8f, up - 1f })
                for (int k = 0; k < 2; k++) MeshKit.AddRect(white, hill.F, -1.45f + k * 3.05f, 1.4f + k * 3.1f, y, y + 0.3f, Hf, 0.02f);
            MeshKit.AddLine(white, new List<Vector2> { hill.F.W(1.5f, 0f), hill.F.W(1.5f, len) }, LineW, Hf, 0.02f);
            C.Lines.Add(new LineFeature(new List<Vector2> { hill.F.W(1.5f, 0f), hill.F.W(1.5f, len) }, LineW, LineKind.Center, "차선"));
            Paint(f, 0f, 2.6f, "경사로", 0.75f);
            foreach (float x in new[] { -2.8f, 5.1f })
            {
                C.AddWall(hill.F.W(x, 0f), hill.F.W(x, len), 0.14f, "경사로 방호벽");
                StripedWall(hill.F, x, len, p => hill.HeightAt(hill.F.W(0f, hill.F.S(p))) + 0.55f);
            }
            Sign(f, 5.45f, 2.5f, "hill", "p_hill");
            C.Tasks.Add(new HillTask
            {
                Name = "경사로 정지 및 출발",
                Hint = auto
                    ? "흰 경사구획선 사이(정지구간)에서 브레이크를 밟아 3초 이상 완전 정지.\n신호음이 나면 브레이크를 떼고 가속 페달(W)을 밟아 밀리지 않게 출발하세요 (50cm 이상 밀림 -10점, 1m 이상 실격)."
                    : "흰 경사구획선 사이(정지구간)에 멈춰 3초 이상 대기 → 주차브레이크(P) 체결 가능.\n1단에서 가속(W)하며 반클러치로 차가 버틸 때 브레이크를 풀고 출발하세요 (50cm 이상 밀림 -10점, 1m 이상 실격).",
                F = f, Hill = hill, ZoneStart = 0.8f, ZoneEnd = up - 1f,
                Begin = new Gate(f, 0f, -2f, 5f), End = new Gate(f, approach + len + 1.5f, -2f, 5f),
                Spawn = SpawnAt(47.15f, 26.5f, N)
            });
        }

        void RegIntersections()
        {
            ModIntersection("교차로 ① 좌회전", new Frame(V(47.15f, 78.3f), Wst), 7.45f, -1, new Frame(V(30.5f, 69f), S), SpawnAt(47.15f, 62.4f, N));
            C.Tasks[C.Tasks.Count - 1].Begin = new Gate(new Frame(V(47.15f, 66.6f), N), 0f, -2f, 2f); // 굽은 길 앞에서 시작
        }

        // 별표 23 직각주차코스(1·2종 보통): 폭 3.5m, 차고 폭 3.0m, 차고 길이 5.0m(4.8m↑), 출입구쪽 8.4m(4.8m↑), 반경 1.0m, 확인선 1.0m
        // 용인에는 같은 모양이 세 줄 있다. 시험은 가운데 줄을 쓴다.
        static readonly float[] TRow = { 57.6f, 40.4f, 23.2f };
        static Vector2[] TShape() { return new[] { V(1.75f, 0f), V(1.75f, 17.6f), V(-1.75f, 17.6f), V(-1.75f, 11.4f), V(-6.75f, 11.4f), V(-6.75f, 8.4f), V(-1.75f, 8.4f), V(-1.75f, 0f) }; }
        void RegTParking(bool auto)
        {
            var rr = new[] { 0f, 0f, 0f, 1.0f, 0f, 0f, 1.0f, 0f };
            foreach (float y in TRow)
            {
                var q = Geo.Fillet(ToWorld(new Frame(V(27f, y), Wst), TShape()), rr, 10);
                MeshKit.AddPolygon(concrete, q, Flat, 0.006f);
                if (y != TRow[1]) MeshKit.AddLine(yellow, q, DetW, Hf, 0.022f);
            }
            var f = new Frame(V(27f, TRow[1]), Wst);
            AddDetection(Geo.Fillet(ToWorld(f, TShape()), rr, 10), "직각주차코스");
            var conf = AddConfirm(f.W(-5.75f, 8.62f), f.W(-5.75f, 11.18f), 0.15f, "직각주차코스");
            Sign(f, 2.55f, -1.0f, "park", null); Paint(f, 0f, 2f, "주차", 1.05f);
            C.Tasks.Add(new RegularTParkTask
            {
                Name = "직각주차코스(T자)", Voice = "tpark",
                Hint = "① 왼쪽 차고를 지나 똑바로 전진 ② 핸들을 왼쪽 끝까지 감아 후진(R)으로 차고 진입(좁으면 전진 수정 가능)\n" +
                       "③ 뒷바퀴가 흰 확인선에 닿아 '확인되었습니다'가 나오면 정지 ④ 주차브레이크(P) 체결 후 다시 해제(P) ⑤ 전진 우회전 탈출\n" +
                       "※ 검지선 접촉마다 -10점, 주차브레이크 미작동 -10점, 2분 초과 -10점, 확인선 미접촉 실격",
                F = f, TimeLimit = 120f,
                Garage = new Area(new List<Vector2> { f.W(-1.75f, 8.4f), f.W(-6.75f, 8.4f), f.W(-6.75f, 11.4f), f.W(-1.75f, 11.4f) }),
                ConfirmLine = conf,
                Begin = new Gate(f, 0f, -1.75f, 1.75f),
                End = new Gate(new Frame(f.O, E), 0f, -1.75f, 1.75f),
                Spawn = SpawnAt(30.5f, 52f, S)
            });
        }

        void RegLeftIntersection()
        {
            ModIntersection("교차로 ② 좌회전", new Frame(V(15f, 78.25f), E), 10.4f, -1, new Frame(V(34.35f, 86.5f), N), SpawnAt(10.4f, 78.25f, E));
        }

        void RegAccel(bool auto)
        {
            var f = new Frame(V(3.3f, 90f), S); // 가속 40m 구간: y = 74 → 34
            foreach (float y in new[] { 16f, 56f }) MeshKit.AddRect(white, f, -1.5f, 1.4f, y, y + 0.3f, Hf, 0.012f);
            Paint(f, 0f, 13.5f, "가속", 1.15f);
            Sign(f, 2.6f, 6f, "min20", null, 0.8f);   // 시작 10m 전 최저속도 20
            Sign(f, 2.6f, 46f, "max20", null, 0.8f); // 종료 10m 전 최고속도 20
            C.Tasks.Add(new AccelCourseTask
            {
                Name = auto ? "가속코스 (20km/h 이상)" : "가속코스 (기어변속·20km/h 이상)",
                Voice = "accel",
                Hint = auto
                    ? "시작선부터 종료선까지 시속 20km 이상을 유지하세요 (미달 시 -10점).\n종료선을 지난 뒤 시속 20km 아래로 줄입니다."
                    : "시작선을 지나 한 단 올리고(1→2단 또는 2→3단) 시속 20km 이상 주행\n→ 종료선 전에 시속 20km 아래로 줄이며 한 단 내리세요. 20km/h 미달 -10점, 변속하지 않으면 실격.",
                F = f, ZoneStart = 16f, ZoneEnd = 56f, ExcludeSpeedRule = true,
                Begin = new Gate(f, 0f, -2.2f, 2.2f), End = new Gate(f, 70f, -2.2f, 2.2f),
                Spawn = SpawnAt(3.35f, 94.1f, S)
            });
        }

        void RegEnd()
        {
            var f = new Frame(V(10f, 4.4f), E);
            MeshKit.AddRect(white, f, -1.4f, 1.3f, 11f, 11.5f, Hf, 0.012f);
            Paint(f, 0f, 8.6f, "종료", 1.0f);
            Sign(f, 2.3f, 5.0f, "slow", null);
            C.Tasks.Add(new EndTask
            {
                Name = "종료",
                Hint = "우측 방향지시등(E)을 켜고 종료선을 통과하면 시험이 끝납니다 (미작동 -5점).",
                F = f, EndY = 11f,
                Begin = new Gate(f, 2.2f, -2f, 2f),
                Spawn = SpawnAt(8.2f, 4.4f, E)
            });
        }

        void RegEmergency(bool auto)
        {
            C.Emergency = new EmergencyTask
            {
                Name = "돌발상황 급정지 및 출발",
                Hint = "돌발 음성과 경광등이 켜지면 2초 이내 완전 정지" + (auto ? "(브레이크)" : "(클러치+브레이크)") +
                       " → 정지 후 3초 이내 비상등(H).\n경광등이 꺼지면 비상등을 끄고 출발하세요 (미이행 -10점).",
                Triggers = new[]
                {
                    new Frame(V(20f, 97.8f), Wst), new Frame(V(30.5f, 61f), S), new Frame(V(30.5f, 27f), S), new Frame(V(6.6f, 45f), N)
                },
                Spawn = SpawnAt(27.5f, 97.8f, Wst)
            };
        }

        void RegBuildIslands()
        {
            // 위쪽 섬: 실제로는 난간을 두른 높은 화단
            Island(Round(new[] { V(8.9f, 83.35f), V(28.7f, 83.35f), V(28.7f, 92.8f), V(8.9f, 92.8f) }, 2, 2, 2.5f, 2.5f), true);
            Rail(V(10.2f, 84.05f), V(27.4f, 84.05f)); Rail(V(10.2f, 92.1f), V(27.4f, 92.1f)); Rail(V(9.6f, 84.6f), V(9.6f, 91.2f)); Rail(V(28f, 84.6f), V(28f, 91.2f));
            // 경사로와 남북 도로 사이 긴 녹지
            longIsl = C.Islands.Count;
            Island(Round(new[] { V(36.3f, 10f), V(44.6f, 10f), V(44.6f, 76.2f), V(36.3f, 76.2f) }, 2, 2, 5, 1.8f), true);
            // 가운데 주차 구역: 오른쪽에서 들어가는 T자 세 줄과 왼쪽에서 들어가는 T자 세 줄이 엇갈려 파인 한 덩어리
            var p = new List<Vector2> { V(8.3f, 76.6f), V(28.7f, 76.6f) }; var r = new List<float> { 3f, 2f };
            System.Action<float, float, float> a = (x, y, rad) => { p.Add(V(x, y)); r.Add(rad); };
            foreach (float y in TRow)
            {
                a(28.7f, y + 2.05f, 1.5f); a(9.1f, y + 2.05f, 0); a(9.1f, y - 2.05f, 0); a(15.3f, y - 2.05f, 0.8f); a(15.3f, y - 7.1f, 0);
                a(18.9f, y - 7.1f, 0); a(18.9f, y - 2.05f, 0.8f); a(28.7f, y - 2.05f, 1.5f);
            }
            int south = p.Count; a(28.7f, 10.8f, 3.5f); a(8.3f, 10.8f, 4.5f);
            for (int i = 2; i >= 0; i--)
            {
                float y = TRow[i];
                a(8.3f, y + 3.6f, 0.7f); a(27.6f, y + 3.6f, 0); a(27.6f, y + 7.6f, 0); a(23.7f, y + 7.6f, 0.8f); a(23.7f, y + 12.4f, 0);
                a(20.2f, y + 12.4f, 0); a(20.2f, y + 7.6f, 0.8f); a(8.3f, y + 7.6f, 1.5f);
            }
            midIsl = C.Islands.Count; Island(Round(p.ToArray(), r.ToArray()), true);
            // 가장자리선은 연석보다 차도 안쪽에 있다: 남쪽은 빗금 바깥, 남북 도로와 출발 도로 쪽은 중앙선·차선에서 3m
            p[south] = V(28.7f, 9.2f); p[south + 1] = V(8.3f, 9.2f); r[south] = r[south + 1] = 5f;
            midEdge = Round(p.ToArray(), r.ToArray()); longEdge = Round(new[] { V(35.3f, 9.2f), V(45.35f, 9.2f), V(45.35f, 76.2f), V(35.3f, 76.2f) }, 2, 2, 5.5f, 2.2f);
        }
        int longIsl, midIsl; List<Vector2> midEdge, longEdge;

        /// <summary>황색 중앙선을 그리고 차로 준수 채점 대상으로 등록한다.</summary>
        void LaneLine(LineKind kind, string name, params Vector2[] p)
        {
            Line(yellow, LineW, p);
            C.Lines.Add(new LineFeature(new List<Vector2>(p), LineW, kind, name));
        }
        void LaneCurve(MeshKit.Batch b, string name, float r, params Vector2[] p)
        {
            LineR(b, LineW, r, p); var rr = new float[p.Length]; for (int i = 0; i < rr.Length; i++) rr[i] = r;
            C.Lines.Add(new LineFeature(Geo.Fillet(new List<Vector2>(p), rr, 12), LineW, LineKind.Center, name));
        }

        void RegRoadMarkings()
        {
            // 중앙선(황색). 모퉁이까지 칠한 선 그대로 채점한다
            LaneLine(LineKind.Center, "중앙선", V(32f, 14f), V(32f, 73.5f));
            LaneLine(LineKind.Center, "중앙선", V(5.0f, 14f), V(5.0f, 74f));
            LaneLine(LineKind.Center, "중앙선", V(11f, 80f), V(25.4f, 80f));
            LaneLine(LineKind.Center, "중앙선", V(5.0f, 84f), V(5.0f, 91f));
            LaneLine(LineKind.Center, "중앙선", V(10f, 96.2f), V(27.5f, 96.2f));
            LaneLine(LineKind.Center, "중앙선", V(32.5f, 86.5f), V(32.5f, 91f));
            LaneLine(LineKind.Center, "중앙선", V(13f, 5.9f), V(25f, 5.9f));
            LaneCurve(yellow, "중앙선", 5f, V(5f, 91f), V(5f, 96.2f), V(10f, 96.2f)); LaneCurve(yellow, "중앙선", 5f, V(27.5f, 96.2f), V(32.5f, 96.2f), V(32.5f, 91f)); LaneCurve(yellow, "중앙선", 7.9f, V(5f, 14f), V(5f, 5.9f), V(13f, 5.9f));
            // 출발·경사로 쪽은 두 차로 일방통행
            Dashed(V(48.65f, 5f), V(48.65f, 14f), 2.5f, 2.5f); Dashed(V(48.65f, 19f), V(48.65f, 36f), 2.5f, 2.5f);
            C.Lines.Add(new LineFeature(new List<Vector2> { V(48.65f, 5f), V(48.65f, 36f) }, LineW, LineKind.Center, "차선"));
            LaneCurve(white, "차선", 8f, V(48.65f, 63.6f), V(48.65f, 80.1f), V(39.7f, 80.1f));
            // 시험에 쓰지 않는 쪽 정지선
            MeshKit.AddRect(white, new Frame(V(33.5f, 70.7f), N), -1.4f, 1.4f, 0f, 0.3f, Hf, 0.012f); MeshKit.AddRect(white, new Frame(V(39.7f, 81.7f), Wst), -1.3f, 1.3f, 0f, 0.3f, Hf, 0.012f);
            Hatch(10.5f, 26.5f, 9.1f, 10.4f);
            // 길가장자리선
            for (int k = 0; k < C.Islands.Count; k++)
            {
                var isl = C.Islands[k]; var src = k == midIsl ? midEdge : k == longIsl ? longEdge : isl.Poly;
                if (isl.Bounds.height < 1.5f) continue;
                var o = MeshKit.Offset(src, Geo.SignedArea(src) > 0 ? -CurbGap : CurbGap); o.Add(o[0]);
                MeshKit.AddLine(yellow, o, 0.1f, Hf, 0.010f);
                C.Lines.Add(new LineFeature(o, 0.1f, LineKind.Edge, "길가장자리선"));
            }
            var ob = MeshKit.Offset(C.Pavement.Poly, Geo.SignedArea(C.Pavement.Poly) > 0 ? 0.3f : -0.3f); ob.Add(ob[0]);
            MeshKit.AddLine(yellow, ob, 0.1f, Hf, 0.010f);
            C.Lines.Add(new LineFeature(ob, 0.1f, LineKind.Edge, "길가장자리선"));

            // 진행 방향 화살표
            System.Action<float, float, float, int> ar = (x, y, h, t) => Arrow(new Frame(V(x, y), h), t);
            Diamond(new Frame(V(47.15f, 69f), N), 0f, 0f); ar(44.5f, 78.2f, Wst, -1);
            ar(30.5f, 64, S, 0); ar(30.5f, 48, S, 1); ar(30.5f, 30, S, 0); ar(30.5f, 16, S, 1); ar(33.5f, 22, N, 0); ar(33.5f, 52, N, 0);
            ar(17, 7.45f, Wst, 0); ar(6.6f, 20, N, 0); ar(6.6f, 42, N, 0); ar(6.6f, 69, N, 1); ar(14, 78.25f, E, 0); Diamond(new Frame(V(18.6f, 78.25f), E), 0f, 0f); ar(22.8f, 78.25f, E, -1);
            ar(34.35f, 90, N, -1); ar(13.5f, 97.8f, Wst, 0); ar(3.3f, 50, S, 0); ar(3.3f, 17, S, -1);
            TurnGuide(V(36.3f, 80f), V(32f, 80f), V(32f, 76.6f)); TurnGuide(V(29.2f, 80f), V(32.5f, 80f), V(32.5f, 83.2f));
            Crosswalk(new Frame(V(32.5f, 83.6f), N), 3.4f, 2f); Crosswalk(new Frame(V(32.5f, 74.4f), N), 3.4f, 2f);
            Crosswalk(new Frame(V(26.9f, 79.9f), E), 2.9f, 2f); Crosswalk(new Frame(V(36.6f, 79.9f), E), 3.2f, 2f);
        }

        void RegIntersectionFurniture()
        {
            SignalHead(new Frame(V(34.35f, 86.2f), N), 2.8f, 0);
            SignalHead(new Frame(V(30.5f, 73.8f), S), 2.55f, 0);
            SignalHead(new Frame(V(26.7f, 78.3f), Wst), 5.6f, 1);
            SignalHead(new Frame(V(38.4f, 78.25f), E), 2.9f, 1);
            Sign(new Frame(V(20f, 78.25f), E), 2.6f, 0f, "cross", "p_cross");
            Sign(new Frame(V(47.15f, 66f), N), 5.25f, 0f, "cross", "p_cross");
            C.Signal.Apply();
        }
    }
}
