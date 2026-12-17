using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    public struct LogEntry
    {
        public float Time;
        public int Points;   // 감점(양수). 실격은 -1
        public string Text;
    }

    /// <summary>
    /// 채점 진행. 시험 모드는 실격·80점 미만 즉시 종료, 연습 모드는 기록만 하고 계속 주행.
    /// </summary>
    public class ExamManager
    {
        public CourseData C;
        public BusController Bus;
        public Sfx Sfx;

        public bool ExamMode;
        public bool Running;
        public bool Finished;
        public bool Failed;
        public string FailReason = "";
        public int Score = 100;
        public float TotalTime;
        public float WaitExcluded;
        public float TimeLimit;
        public int CurIndex;
        public readonly List<LogEntry> Log = new List<LogEntry>();

        public string FlashText = "";
        public float FlashTimer;
        public System.Action OnFinished;

        Vector2 prevFront, prevRear;
        readonly Vector2[] prevWheel = new Vector2[4];
        bool overSpeed, onLaneLine;
        float laneCooldown;
        int overtimeSteps;
        float offRoadCooldown, beltCooldown, crashCooldown;
        BusController boundBus;

        public ExamTask Current { get { return CurIndex < C.Tasks.Count ? C.Tasks[CurIndex] : null; } }
        public float TimeUsed { get { return TotalTime - WaitExcluded; } }
        public bool Passed { get { return Finished && !Failed && Score >= PassScore; } }
        /// <summary>합격 점수: 장내기능 80점, 도로주행 70점.</summary>
        public int PassScore { get { return C is RoadCourse ? 70 : 80; } }

        public void Begin(bool examMode, int startIndex)
        {
            ExamMode = examMode;
            foreach (var t in C.Tasks) t.Reset();
            C.Emergency.Reset();
            C.Signal.Reset();
            for (int i = 0; i < startIndex && i < C.Tasks.Count; i++) C.Tasks[i].Done = true;
            CurIndex = startIndex;
            Running = true;
            Finished = false;
            Failed = false;
            FailReason = "";
            Score = 100;
            TotalTime = 0f;
            WaitExcluded = 0f;
            overtimeSteps = 0;
            overSpeed = onLaneLine = false;
            laneCooldown = 0f;
            offRoadCooldown = beltCooldown = crashCooldown = 0f;
            Log.Clear();
            foreach (var l in C.Lines) { l.Touching = false; l.Cooldown = 0f; }
            prevFront = Bus.FrontBumper;
            prevRear = Bus.Pos;
            for (int i = 0; i < 4; i++) prevWheel[i] = Bus.WheelPos(i);
            // 지정시간 (별표 23 비고): 대형 = 코스길이/15km/h + 40초 + 480초, 1·2종 보통 = 코스길이/15km/h + 40초 + 120초 + 운전장치조작 300초
            bool reg = LicenseSpec.IsRegular(C.License);
            TimeLimit = C is RoadCourse ? 1e9f : C.RouteLength / (15f / 3.6f) + 40f + (reg ? (120f + 300f) : 480f);
            if (examMode) C.Emergency.Arm(this, -1);
            else if (startIndex >= C.Tasks.Count) C.Emergency.Arm(this, 0); // 돌발 연습
            else if (C.Tasks[startIndex].ActiveAtSpawn) { var t0 = C.Tasks[startIndex]; t0.Active = true; t0.OnBegin(this); if (t0.Voice != null) Say(t0.Voice, false, true); }
            if (boundBus != Bus)
            {
                boundBus = Bus;
                Bus.OnStall += () => { if (Running) { if (C is RoadCourse) { Penalize(7, "기기조작 미숙으로 엔진 정지"); Unable(); } else Penalize(5, "시동 꺼짐 (엔진 정지)"); } };
                Bus.OnOverRev += () => { if (Running) { if (C is RoadCourse) Penalize(7, "급조작·급출발 (엔진 지나친 공회전)"); else Penalize(5, "엔진 4,000RPM 이상 회전"); } };
                Bus.OnCurbContact += () =>
                {
                    if (!Running || offRoadCooldown > 0f) return;
                    if (C is RoadCourse) { offRoadCooldown = 5f; Penalize(7, "조향 불량 (바퀴가 연석에 닿음)"); }
                    else if (LicenseSpec.IsRegular(C.License))
                    {
                        offRoadCooldown = 3f;
                        Disqualify("차 바퀴가 연석(경계석)에 접촉함");
                    }
                };
                Bus.OnStructureHit += what =>
                {
                    if (!Running || crashCooldown > 0f) return;
                    crashCooldown = 3f;
                    Disqualify(C is RoadCourse ? "교통사고·안전사고 (" + what + "와 부딪힘)" : "구조물 접촉·안전사고 (" + what + ")");
                };
            }
        }

        public void Stop() { Running = false; }
        /// <summary>도로주행시험 중에는 점수를 보여 주지 않는다(별표 26 비고 마).</summary>
        public bool HideScore { get { return C is RoadCourse && (ExamMode && Running || C.Emergency.Active); } }
        /// <summary>도로주행 지도의 자유 주행: 길 안내만 하고 채점하지 않는다.</summary>
        bool RoadFree { get { return C is RoadCourse && C.Emergency.Active; } }
        void Unable() { var t = C.Tasks.Count > 0 ? C.Tasks[0] as RoadTask : null; if (t != null && t.Active && Running) t.Unable(this); }
        public void Say(string key, bool now = false, bool beep = false) { if (Sfx != null) Sfx.Say(key, now, beep); }

        public void Flash(string s)
        {
            FlashText = s;
            FlashTimer = 3.5f;
        }

        public void Penalize(int pts, string reason, string voice = null)
        {
            if (!Running || RoadFree) return;
            Score -= pts;
            Log.Add(new LogEntry { Time = TotalTime, Points = pts, Text = reason });
            if (C is RoadCourse) // 별표 26 비고 마: 시험 중에는 감점을 알리지 않고 끝난 뒤 채점표로 알려 준다. 연습에서는 글로만 보여 준다(길 안내 음성과 겹치지 않게)
            {
                if (!ExamMode) { Flash("-" + pts + "점  " + reason); if (Sfx != null) Sfx.Ding(); }
                else if (Score < PassScore) { Fail("점수 미달 (" + PassScore + "점 미만)"); Say("fail", true); }
                return;
            }
            Flash("-" + pts + "점  " + reason);
            if (Sfx != null && voice != "line") Sfx.Ding();
            Say(voice == null || voice == "line" ? "minus" + pts : voice);
            if (ExamMode && Score < PassScore) { Fail("점수 미달 (" + PassScore + "점 미만)"); Say("fail"); }
        }

        public void Disqualify(string reason)
        {
            if (!Running || RoadFree) return;
            Log.Add(new LogEntry { Time = TotalTime, Points = -1, Text = "[실격] " + reason });
            if (Sfx != null) Sfx.Ding();
            if (ExamMode) { Fail("실격: " + reason); Say("dqend", true); }
            else { if (!(C is RoadCourse)) Say("dq", true); Flash("[실격 사유] " + reason + " (연습 모드라 계속 진행)"); }
        }

        void Fail(string r)
        {
            if (Failed) return;
            Failed = true;
            FailReason = r;
            Running = false;
            Finished = true;
            if (OnFinished != null) OnFinished();
        }

        public void FinishCourse()
        {
            if (!Running) return;
            if (ExamMode)
            {
                Running = false;
                Finished = true;
                if (Score < PassScore) { Failed = true; FailReason = "점수 미달 (" + PassScore + "점 미만)"; }
                Say(Failed ? "fail" : (C.License == LicenseKind.Class1Large ? "pass" : "pass_gen"));
                if (OnFinished != null) OnFinished();
            }
            else
            {
                Flash("코스 종료 — 연습 완료! (Esc: 메뉴)");
            }
        }

        // ── 바퀴·선 판정 ──
        public bool Touches(LineFeature f, int wheel)
        {
            Vector2 w = Bus.WheelPos(wheel);
            float lim = f.Width * 0.5f + Bus.TireHalfWidth(wheel);
            if (!Geo.InRect(f.Bounds, w, lim)) return false;
            return f.Dist(w) <= lim;
        }

        static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        /// <summary>바퀴 중심이 a 에서 b 로 움직이며 선을 가로질렀는지.</summary>
        static bool Crosses(LineFeature f, Vector2 a, Vector2 b)
        {
            if (!Geo.InRect(f.Bounds, b, 1f) || (b - a).sqrMagnitude < 1e-12f || (b - a).sqrMagnitude > 4f) return false;
            for (int i = 1; i < f.Pts.Count; i++)
            {
                Vector2 p = f.Pts[i - 1], d = f.Pts[i] - p;
                float s0 = Cross(d, a - p), s1 = Cross(d, b - p);
                if ((s0 < 0f) == (s1 < 0f)) continue;
                float t = Cross(b - a, p - a) , u = Cross(b - a, p + d - a);
                if ((t < 0f) != (u < 0f)) return true;
            }
            return false;
        }

        public bool AnyWheelTouches(LineFeature f)
        {
            for (int i = 0; i < 4; i++) if (Touches(f, i)) return true;
            return false;
        }

        public void Tick(float dt)
        {
            C.Signal.Tick(dt);
            if (FlashTimer > 0) FlashTimer -= dt;
            if (!Running) return;

            TotalTime += dt;
            Vector2 front = Bus.FrontBumper;
            Vector2 rear = Bus.Pos;

            if (C.Emergency.Active) C.Emergency.Tick(this, dt);

            // ── 과제 진행 ──
            var cur = Current;
            if (cur != null)
            {
                if (!cur.Active)
                {
                    if (cur.AutoBegin || (cur.Begin != null && cur.Begin.Crossed(prevFront, front)))
                    {
                        cur.Active = true;
                        cur.Elapsed = 0f;
                        cur.OnBegin(this);
                        Flash("▶ " + cur.Name);
                        if (cur.Voice != null) Say(cur.Voice, false, true);
                    }
                }
                if (cur.Active)
                {
                    cur.Elapsed += dt;
                    if (cur.TimeLimit > 0f && cur.Elapsed > cur.TimeLimit * (cur.OvertimeCount + 1))
                    {
                        cur.OvertimeCount++;
                        int otPts = cur.OvertimePenalty > 0 ? cur.OvertimePenalty : 5;
                        Penalize(otPts, cur.Name + " 지정시간(2분) 초과", otPts == 10 ? "timeout10" : "timeout");
                    }
                    cur.Tick(this, dt);

                    bool ended = cur.ForceEnd;
                    if (!ended && cur.End != null)
                        ended = cur.EndByRear ? cur.End.Crossed(prevRear, rear) : cur.End.Crossed(prevFront, front);
                    // 다음 과제 시작선을 먼저 넘으면 강제 종료
                    var next = CurIndex + 1 < C.Tasks.Count ? C.Tasks[CurIndex + 1] : null;
                    if (!ended && next != null && next.Begin != null && next.Begin.Crossed(prevFront, front)) ended = true;

                    if (ended && Running)
                    {
                        cur.OnEnd(this);
                        cur.Active = false;
                        cur.Done = true;
                        CurIndex++;
                        // 같은 프레임에 다음 과제 시작선을 넘었으면 바로 시작
                        var nx = Current;
                        if (nx != null && nx.Begin != null && nx.Begin.Crossed(prevFront, front))
                        {
                            nx.Active = true; nx.Elapsed = 0f; nx.OnBegin(this);
                            Flash("▶ " + nx.Name);
                            if (nx.Voice != null) Say(nx.Voice, false, true);
                        }
                    }
                }
            }
            if (!Running) return;

            bool reg = LicenseSpec.IsRegular(C.License);
            if (crashCooldown > 0) crashCooldown -= dt;

            // ── 검지선 접촉 (대형 5점, 1·2종 보통 직각주차 10점) ──
            int detPts = reg ? 10 : 5;
            for (int i = 0; i < C.Lines.Count; i++)
            {
                var l = C.Lines[i];
                if (l.Kind != LineKind.Detection) continue;
                if (l.Cooldown > 0) l.Cooldown -= dt;
                bool touching = AnyWheelTouches(l);
                if (touching && !l.Touching && l.Cooldown <= 0f)
                {
                    if (Sfx != null) Sfx.Trill();
                    Penalize(detPts, l.Owner + " 검지선 접촉", "line");
                    l.Cooldown = 1.0f;
                }
                l.Touching = touching;
            }

            // ── 차로 준수 (1·2종 보통 15점): 바퀴가 중앙선·차선·길가장자리선에 닿을 때마다. 직각주차 안은 검지선으로 채점 ──
            if (laneCooldown > 0f) laneCooldown -= dt;
            if (reg && !(Current is RegularTParkTask && Current.Active))
            {
                LineFeature hit = null;
                for (int i = 0; i < C.Lines.Count && hit == null; i++)
                {
                    var l = C.Lines[i];
                    if ((l.Kind == LineKind.Center || l.Kind == LineKind.Edge) && AnyWheelTouches(l)) hit = l;
                }
                if (hit != null && !onLaneLine && laneCooldown <= 0f)
                {
                    laneCooldown = 2f;
                    Penalize(15, "차로 준수: 바퀴가 " + hit.Owner + "에 닿음");
                }
                onLaneLine = hit != null;
            }
            else onLaneLine = false;

            // ── 차로 이탈 (바퀴가 연석을 넘어 포장면 밖) → 실격 ──
            if (offRoadCooldown > 0) offRoadCooldown -= dt;
            float roadMargin = reg ? 0.02f : 0.35f;
            for (int w = 0; w < 4; w++)
            {
                if (!C.OnRoad(Bus.WheelPos(w), roadMargin) && offRoadCooldown <= 0f)
                {
                    offRoadCooldown = 3f;
                    Disqualify(C is RoadCourse ? "차도를 벗어나 보도·길 밖으로 나감" : reg ? "차로를 벗어남 (바퀴가 연석·경계선을 넘음)" : "차로를 벗어남 (연석을 넘어 도로 밖으로 나감)");
                    break;
                }
            }

            // ── 차로 이탈 (대형): 바퀴가 중앙선을 넘어감 → 실격 (별표 24 제1호 나목 (4) "단 1회라도 차로를 벗어난 때"). 살짝 밟은 것은 이탈로 보지 않는다 ──
            if (!reg && offRoadCooldown <= 0f)
            {
                for (int i = 0; i < C.Lines.Count && offRoadCooldown <= 0f; i++)
                {
                    if (C.Lines[i].Kind != LineKind.Center) continue;
                    for (int w = 0; w < 4; w++)
                        if (Crosses(C.Lines[i], prevWheel[w], Bus.WheelPos(w)))
                        {
                            offRoadCooldown = 3f;
                            Disqualify("차로를 벗어남 (바퀴가 중앙선을 넘어감)");
                            break;
                        }
                }
            }
            for (int w = 0; w < 4; w++) prevWheel[w] = Bus.WheelPos(w);

            // ── 좌석안전띠 ──
            if (beltCooldown > 0) beltCooldown -= dt;
            if (!Bus.Belt && Mathf.Abs(Bus.Speed) > 0.1f && beltCooldown <= 0f)
            {
                beltCooldown = 5f;
                Disqualify("좌석안전띠 미착용 상태로 주행");
            }

            // ── 지정속도 20km/h 초과 (가속/기어변속코스 제외: 대형 1점, 1·2종 보통 3점) ──
            bool excluded = (cur != null && cur.Active && cur.ExcludeSpeedRule) || C is RoadCourse; // 도로주행은 별표 26: 제한속도 +10km/h 초과는 실격(RoadExam)
            float kmh = Bus.SpeedKmh;
            if (!excluded && kmh > 20.5f && !overSpeed)
            {
                overSpeed = true;
                Penalize(reg ? 3 : 1, "지정속도(20km/h) 초과");
            }
            if (kmh < 19f) overSpeed = false;

            // ── 전체 지정시간 초과: 5초마다 감점 (대형 1점, 1·2종 보통 3점) ──
            if (ExamMode && TimeUsed > TimeLimit)
            {
                int steps = Mathf.FloorToInt((TimeUsed - TimeLimit) / 5f) + 1;
                while (overtimeSteps < steps && Running)
                {
                    overtimeSteps++;
                    Penalize(reg ? 3 : 1, "전체 지정시간 초과");
                }
            }

            prevFront = front;
            prevRear = rear;
        }
    }
}
