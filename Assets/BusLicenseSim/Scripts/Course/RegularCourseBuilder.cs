using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 1종 보통·2종 보통(수동/자동) 전용 장내기능시험장 생성기.
    /// 도로교통법 시행규칙 [별표 23]·[별표 24] 기준:
    ///   총 연장 300m 이상(약 627m), 정지상태 운전장치 조작 → 출발 → 경사로(높이 1.35m, 11%/8%, 정상 4m)
    ///   → 교차로(직진) → 직각주차(T자: 노폭 3.5m, 차고폭 3.0m, 차고길이 5.0m, 출입구 5.6m, 반경 1.0m, 확인선 1.0m)
    ///   → 교차로(좌회전) → 가속코스(40m, 최저/최고 20 표지) → 종료, 돌발 1회.
    /// </summary>
    public partial class CourseBuilder
    {
        CourseData RunRegular(Transform parent, LicenseKind license)
        {
            SiteW = 116f;
            SiteH = 82f;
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
            yellow = new MeshKit.Batch(MeshKit.Lit(new Color(0.78f, 0.53f, 0.08f), 0.1f));
            white = new MeshKit.Batch(MeshKit.Lit(new Color(0.70f, 0.70f, 0.68f), 0.1f));
            confirm = new MeshKit.Batch(MeshKit.Lit(new Color(0.82f, 0.82f, 0.82f), 0.1f));
            black = new MeshKit.Batch(MeshKit.Lit(new Color(0.10f, 0.10f, 0.10f), 0.1f));

            PaintBatches();
            var outer = Round(new[] { V(0, 0), V(SiteW, 0), V(SiteW, SiteH), V(0, SiteH) }, 7, 8, 8, 7);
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
            Surroundings();

            asphalt.Build("Asphalt", root); concrete.Build("ConcretePads", root); hillTop.Build("Hill", root);
            grass.Build("Islands", root); curb.Build("Curbs", root);
            yellow.Build("YellowLines", root); white.Build("WhiteLines", root);
            confirm.Build("ConfirmLines", root); black.Build("BlackHatch", root); BuildPaint();
            Leg(0, new float[] { 0, 7, 6, 6, 5, 4, 0 }, new List<Vector2> { V(16.5f, 3), V(109.5f, 3), V(109.5f, 41.8f), V(12.6f, 41.8f), V(12.6f, 68.8f), V(34, 68.8f), V(34, 50.5f) });
            Leg(IndexOf<RegularTParkTask>() + 1, new float[] { 0, 4, 4, 4, 6, 6, 6, 6, 0 }, new List<Vector2> { V(34, 58), V(34, 68.8f), V(54.2f, 68.8f), V(54.2f, 38.2f), V(111.2f, 38.2f), V(111.2f, 77.8f), V(3, 77.8f), V(3, 20), V(40, 20) });

            C.RouteLength = Length(
                V(16.5f, 3.0f), V(106f, 3.0f), V(109.5f, 10f), V(109.5f, 35f), V(102f, 41.8f),
                V(15f, 41.8f), V(12.6f, 46f), V(12.6f, 65f), V(16f, 68.8f), V(34f, 68.8f))
                + 28f
                + Length(
                V(34f, 68.8f), V(50f, 68.8f), V(54.2f, 64f), V(54.2f, 41f), V(58f, 38.2f),
                V(105f, 38.2f), V(111.2f, 44f), V(111.2f, 73f), V(105f, 77.8f), V(8f, 77.8f),
                V(3.0f, 72f), V(3.0f, 24f), V(8f, 20.0f), V(39f, 20.0f));
            C.Center = new Vector3(SiteW * 0.5f, 0f, SiteH * 0.5f);
            C.Extent = SiteW;
            return C;
        }

        void RegDeviceAndStart(bool auto)
        {
            Pose startSpawn = SpawnAt(16.5f, 3.0f, E);
            C.StartPose = startSpawn;

            // 1. 정지상태 운전장치 조작 (별표 24: 기어변속·전조등·방향지시등·와이퍼 중 무작위 2개, 연습은 4개 전체)
            C.Tasks.Add(new DeviceCheckTask
            {
                Name = "운전장치 조작",
                Hint = "정지 상태에서 안내 음성이 끝난 뒤 10초 안에 장치를 조작하고 원위치로 되돌립니다.\n" +
                       "· 전조등(L) 켜기 → 상향등(K) → 전조등(L) 끄기   · 좌/우 깜빡이(Q/E) 켰다 끄기   · 와이퍼(J) 켰다 끄기\n" +
                       (auto ? "· 기어변속: 브레이크(S) 밟고 D(1) 또는 R 넣었다가 P(Z) 복귀"
                             : "· 기어변속: 클러치(Shift) 밟고 1~2단 넣었다가 중립(N) 복귀"),
                F = new Frame(V(16.5f, 3.0f), E),
                AutoBegin = true,
                ActiveAtSpawn = true,
                Spawn = startSpawn
            });

            // 2. 출발
            var f = new Frame(V(22.5f, 3.0f), E);
            MeshKit.AddRect(white, f, -4.8f, 1.8f, 0f, 0.5f, Hf, 0.012f);
            Paint(f, 0f, 2.4f, "출발", 1.1f); Paint(f, -3.3f, 2.4f, "출발", 1.1f);
            Arrow(new Frame(f.W(0f, 8f), f.H), 0); Arrow(new Frame(f.W(-3.3f, 8f), f.H), 0);
            Sign(f, 2.3f, 4.5f, "max20", null, 0.8f);
            C.Tasks.Add(new StartTask
            {
                Name = "출발",
                Hint = auto
                    ? "① 브레이크(S) 밟고 시동(I) ② 안전벨트(B) ③ D단(1) 변속 ④ 좌측 깜빡이(Q)\n⑤ 주차브레이크 해제(P) ⑥ 브레이크를 떼고 부드럽게 출발 ⑦ 차로 진입 후 깜빡이 끄기"
                    : "① 클러치(Shift) 밟고 시동(I) ② 안전벨트(B) ③ 1단(1) 변속 ④ 좌측 깜빡이(Q)\n⑤ 주차브레이크 해제(P) ⑥ 반클러치로 부드럽게 출발 ⑦ 차로 진입 후 깜빡이 끄기",
                F = f, AutoBegin = true, EndByRear = false,
                End = new Gate(f, 8.5f, -5.0f, 2.0f),
                Spawn = SpawnAt(17.5f, 3.0f, E)
            });
        }

        void RegHill(bool auto)
        {
            var f = new Frame(V(50.0f, 3.0f), E);
            // 별표 23: 높이 1m 이상(1.35m), 오르막 10~12.5%(11%), 정상부 4m, 내리막 6.5~9%(8%)
            float height = 1.35f, up = height / 0.11f, top = 4f, down = height / 0.08f, approach = 5f;
            var hill = new HillRegion { F = new Frame(f.W(0f, approach), f.H), XMin = -4.8f, XMax = 1.8f, Up = up, Top = top, Down = down, Height = height };
            C.Hills.Add(hill);
            var L = new List<Vector2>(); var R = new List<Vector2>();
            float len = up + top + down;
            for (int i = 0; i <= 70; i++) { float y = len * i / 70f; L.Add(hill.F.W(-4.8f, y)); R.Add(hill.F.W(1.8f, y)); }
            MeshKit.AddStrip(hillTop, L, R, Hf, 0.006f, true);
            foreach (float y in new[] { 0.8f, up - 1f })
                for (int k = 0; k < 2; k++) MeshKit.AddRect(white, hill.F, -4.5f + k * 3.2f, -1.7f + k * 3.2f, y, y + 0.3f, Hf, 0.02f);
            MeshKit.AddLine(white, new List<Vector2> { hill.F.W(-1.5f, 0f), hill.F.W(-1.5f, len) }, LineW, Hf, 0.02f);
            C.Lines.Add(new LineFeature(new List<Vector2> { hill.F.W(-1.5f, 0f), hill.F.W(-1.5f, len) }, LineW, LineKind.Center, "차선"));
            Paint(f, 0f, 2.6f, "경사로", 0.75f);
            foreach (float x in new[] { -5.05f, 2.05f })
            {
                C.AddWall(hill.F.W(x, 0f), hill.F.W(x, len), 0.14f, "경사로 방호벽");
                StripedWall(hill.F, x, len, p => hill.HeightAt(hill.F.W(0f, hill.F.S(p))) + 0.55f);
            }
            Sign(f, 2.3f, 2.5f, "hill", "p_hill");
            C.Tasks.Add(new HillTask
            {
                Name = "경사로 정지 및 출발",
                Hint = auto
                    ? "흰 경사구획선 사이(정지구간)에서 브레이크를 밟아 3초 이상 완전 정지.\n신호음이 나면 브레이크를 떼고 가속 페달(W)을 밟아 밀리지 않게 출발하세요 (50cm 이상 밀림 -10점, 1m 이상 실격)."
                    : "흰 경사구획선 사이(정지구간)에 멈춰 3초 이상 대기 → 주차브레이크(P) 체결 가능.\n1단에서 가속(W)하며 반클러치로 차가 버틸 때 브레이크를 풀고 출발하세요 (50cm 이상 밀림 -10점, 1m 이상 실격).",
                F = f, Hill = hill, ZoneStart = 0.8f, ZoneEnd = up - 1f,
                Begin = new Gate(f, 0f, -5f, 2f), End = new Gate(f, approach + len + 1.5f, -5f, 2f),
                Spawn = SpawnAt(45.5f, 3.0f, E)
            });
        }

        void RegIntersections()
        {
            ModIntersection("교차로 ① 직진", new Frame(V(72.0f, 41.8f), Wst), 8.5f, 0, new Frame(V(47.5f, 41.8f), Wst), SpawnAt(82.0f, 41.8f, Wst));
        }

        // 별표 23 직각주차코스(1·2종 보통): 폭 3.5m, 차고 폭 3.0m, 차고 길이 5.0m(4.8m↑), 출입구 5.6m(4.8m↑), 반경 1.0m, 확인선 1.0m
        void RegTParking(bool auto)
        {
            var f = new Frame(V(34.0f, 62.5f), S);
            var line = Geo.Fillet(ToWorld(f, new[]
            {
                V(1.75f, 0f), V(1.75f, 14.8f), V(-1.75f, 14.8f),
                V(-1.75f, 8.6f), V(-6.75f, 8.6f), V(-6.75f, 5.6f), V(-1.75f, 5.6f), V(-1.75f, 0f)
            }), new[] { 0f, 0f, 0f, 1.0f, 0f, 0f, 1.0f, 0f }, 10);
            AddDetection(line, "직각주차코스");
            MeshKit.AddPolygon(concrete, line, Flat, 0.006f);
            var conf = AddConfirm(f.W(-5.75f, 5.82f), f.W(-5.75f, 8.38f), 0.15f, "직각주차코스");
            Sign(f, 2.55f, -1.0f, "park", null); Paint(f, 0f, -2f, "주차", 1.05f);
            C.Tasks.Add(new RegularTParkTask
            {
                Name = "직각주차코스(T자)", Voice = "tpark",
                Hint = "① 왼쪽 차고를 지나 똑바로 전진 ② 핸들을 왼쪽 끝까지 감아 후진(R)으로 차고 진입(좁으면 전진 수정 가능)\n" +
                       "③ 뒷바퀴가 흰 확인선에 닿아 '확인되었습니다'가 나오면 정지 ④ 주차브레이크(P) 체결 후 다시 해제(P) ⑤ 전진 우회전 탈출\n" +
                       "※ 검지선 접촉마다 -10점, 주차브레이크 미작동 -10점, 2분 초과 -10점, 확인선 미접촉 실격",
                F = f, TimeLimit = 120f,
                Garage = new Area(new List<Vector2> { f.W(-1.75f, 5.6f), f.W(-6.75f, 5.6f), f.W(-6.75f, 8.6f), f.W(-1.75f, 8.6f) }),
                ConfirmLine = conf,
                Begin = new Gate(f, 0f, -1.75f, 1.75f),
                End = new Gate(new Frame(f.O, N), 0f, -1.75f, 1.75f),
                Spawn = SpawnAt(21.0f, 68.8f, E)
            });
        }

        void RegLeftIntersection()
        {
            ModIntersection("교차로 ② 좌회전", new Frame(V(54.2f, 56.0f), S), 8.5f, -1, new Frame(V(64.5f, 38.2f), E), SpawnAt(54.2f, 63.0f, S));
        }

        void RegAccel(bool auto)
        {
            var f = new Frame(V(98.0f, 77.8f), Wst); // 가속 40m 구간: x = 82 → 42
            foreach (float y in new[] { 16f, 56f }) MeshKit.AddRect(white, f, -1.7f, 1.7f, y, y + 0.3f, Hf, 0.012f);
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
                Spawn = SpawnAt(104.5f, 77.8f, Wst)
            });
        }

        void RegEnd()
        {
            var f = new Frame(V(22.0f, 20.0f), E);
            MeshKit.AddRect(white, f, -1.8f, 1.8f, 16.0f, 16.5f, Hf, 0.012f);
            Paint(f, 0f, 13.6f, "종료", 1.15f);
            Sign(f, 4.6f, 5.0f, "slow", null);
            C.Tasks.Add(new EndTask
            {
                Name = "종료",
                Hint = "우측 방향지시등(E)을 켜고 종료선을 통과하면 시험이 끝납니다 (미작동 -5점).",
                F = f, EndY = 16.0f,
                Begin = new Gate(f, 0f, -2.5f, 2.5f),
                Spawn = SpawnAt(13.0f, 20.0f, E)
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
                    new Frame(V(90.0f, 41.8f), Wst),
                    new Frame(V(31.0f, 41.8f), Wst),
                    new Frame(V(12.6f, 54.0f), N),
                    new Frame(V(84.0f, 38.2f), E)
                },
                Spawn = SpawnAt(100.0f, 41.8f, Wst)
            };
        }

        void RegBuildIslands()
        {
            // 1. 남서 분리 녹지 (출발 도로와 종료 도로 사이 — 감독 부스 위치 포함)
            Island(Round(new[] { V(8.5f, 9.2f), V(50.5f, 9.2f), V(50.5f, 16.0f), V(8.5f, 16.0f) }, 2, 2, 2, 2), true);
            // 2. 종료 도로 북쪽 ~ 중앙 동서대로 남쪽 녹지
            Island(Round(new[] { V(8.5f, 24.4f), V(50.7f, 24.4f), V(50.7f, 35.0f), V(8.5f, 35.0f) }, 3, 2.5f, 2.5f, 3), true);
            // 3. 남동 큰 녹지 (경사로 북쪽 ~ 중앙 동서대로 남쪽)
            Island(Round(new[] { V(60.6f, 9.2f), V(102.5f, 9.2f), V(102.5f, 35.0f), V(60.6f, 35.0f) }, 3.5f, 4, 4, 3.5f), true);
            // 4. 서쪽 외곽 남하 차로 / 내부 북상 차로 분리대
            Island(Round(new[] { V(6.2f, 36.2f), V(8.6f, 36.2f), V(8.6f, 72.2f), V(6.2f, 72.2f) }, 1.0f, 1.0f, 1.0f, 1.0f), true);
            // 5. 북쪽 내부 도로 / 외곽 가속코스 분리대
            Island(Round(new[] { V(10.0f, 72.4f), V(105.5f, 72.4f), V(105.5f, 74.0f), V(10.0f, 74.0f) }, 0.7f, 0.7f, 0.7f, 0.7f), false);
            // 6. 직각주차 서쪽 녹지
            Island(Round(new[] { V(16.6f, 45.2f), V(31.6f, 45.2f), V(31.6f, 65.0f), V(16.6f, 65.0f) }, 2.5f, 1.2f, 1.2f, 2.5f), true);
            // 7. 직각주차 동쪽·남쪽 감싸는 녹지 (T자 차고 홈 포함)
            Island(Round(new[]
            {
                V(31.6f, 45.2f), V(50.7f, 45.2f), V(50.7f, 65.0f), V(36.4f, 65.0f),
                V(36.4f, 57.55f), V(41.4f, 57.55f), V(41.4f, 53.25f), V(36.4f, 53.25f),
                V(36.4f, 47.05f), V(31.6f, 47.05f)
            }, 0.8f, 2.5f, 2.5f, 1.0f, 0f, 0f, 0f, 0f, 0f, 0.8f), true);
            // 8. 북동 큰 녹지
            Island(Round(new[] { V(60.5f, 45.2f), V(106.5f, 45.2f), V(106.5f, 71.8f), V(60.5f, 71.8f) }, 3.5f, 4, 4, 3.5f), true);
        }

        /// <summary>황색 중앙선을 그리고 차로 준수 채점 대상으로 등록한다.</summary>
        void LaneLine(LineKind kind, string name, params Vector2[] p)
        {
            Line(yellow, LineW, p);
            C.Lines.Add(new LineFeature(new List<Vector2>(p), LineW, kind, name));
        }

        void RegRoadMarkings()
        {
            // 중앙선(황색)
            LaneLine(LineKind.Center, "중앙선", V(18f, 40.0f), V(49.5f, 40.0f));
            LaneLine(LineKind.Center, "중앙선", V(62.5f, 40.0f), V(104f, 40.0f));
            LaneLine(LineKind.Center, "중앙선", V(56.0f, 46.5f), V(56.0f, 66f));
            LaneLine(LineKind.Center, "중앙선", V(56.0f, 26.0f), V(56.0f, 33.5f));
            // 출발 도로 점선
            Dashed(V(10f, 4.8f), V(50f, 4.8f), 2.5f, 2.5f);
            C.Lines.Add(new LineFeature(new List<Vector2> { V(10f, 4.8f), V(50f, 4.8f) }, LineW, LineKind.Center, "차선"));
            // 연석 가장자리선(30cm)
            foreach (var isl in C.Islands)
            {
                if (isl.Bounds.height < 1.5f) continue;
                var o = MeshKit.Offset(isl.Poly, Geo.SignedArea(isl.Poly) > 0 ? -CurbGap : CurbGap); o.Add(o[0]);
                MeshKit.AddLine(yellow, o, 0.1f, Hf, 0.010f);
                C.Lines.Add(new LineFeature(o, 0.1f, LineKind.Edge, "길가장자리선"));
            }
            var ob = MeshKit.Offset(C.Pavement.Poly, Geo.SignedArea(C.Pavement.Poly) > 0 ? 0.3f : -0.3f); ob.Add(ob[0]);
            MeshKit.AddLine(yellow, ob, 0.1f, Flat, 0.010f);
            C.Lines.Add(new LineFeature(ob, 0.1f, LineKind.Edge, "길가장자리선"));

            // 진행 방향 화살표
            System.Action<float, float, float, int> ar = (x, y, h, t) => Arrow(new Frame(V(x, y), h), t);
            ar(94, 3, E, 0); ar(102, 3, E, -1); ar(109.5f, 20, N, 0); ar(109.5f, 32, N, -1); ar(95, 41.8f, Wst, 0); Diamond(new Frame(V(80, 41.8f), Wst), 0f, 0f); ar(69, 41.8f, Wst, 0);
            ar(35, 41.8f, Wst, 0); ar(21, 41.8f, Wst, 1); ar(12.6f, 51, N, 0); ar(12.6f, 62, N, 1); ar(25.5f, 68.8f, E, 1);
            ar(44, 68.8f, E, 1); Diamond(new Frame(V(54.2f, 60), S), 0f, 0f); ar(54.2f, 52.5f, S, -1); ar(80, 38.2f, E, 0); ar(102, 38.2f, E, -1);
            ar(111.2f, 54, N, 0); ar(111.2f, 69, N, -1); ar(68, 77.8f, Wst, 0); ar(14, 77.8f, Wst, -1); ar(3, 52, S, 0); ar(3, 28, S, -1); ar(27, 20, E, 0);
            TurnGuide(V(56, 45f), V(56, 40), V(60.3f, 40)); // ② 좌회전 유도선

            // 중앙 교차로 4방향 횡단보도
            Crosswalk(new Frame(V(56.0f, 45.2f), N), 3.6f, 2f);
            Crosswalk(new Frame(V(56.0f, 32.8f), N), 3.6f, 2f);
            Crosswalk(new Frame(V(60.5f, 40.0f), E), 3.6f, 2f);
            Crosswalk(new Frame(V(49.5f, 40.0f), E), 3.6f, 2f);
        }

        void RegIntersectionFurniture()
        {
            SignalHead(new Frame(V(57.8f, 46.0f), N), 3.2f, 0);
            SignalHead(new Frame(V(54.2f, 34.0f), S), 3.8f, 0);
            SignalHead(new Frame(V(50.0f, 41.8f), Wst), 3.7f, 1);
            SignalHead(new Frame(V(62.0f, 38.2f), E), 3.7f, 1);
            Sign(new Frame(V(72.0f, 41.8f), Wst), 3.8f, -2f, "cross", "p_cross");
            Sign(new Frame(V(54.2f, 56.0f), S), 4.0f, -2f, "cross", "p_cross");
            C.Signal.Apply();
        }
    }
}
