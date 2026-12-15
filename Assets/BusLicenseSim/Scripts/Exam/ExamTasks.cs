using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 시험 과제 하나(출발, 경사로, 굴절 …). 채점 기준은 도로교통법 시행규칙 [별표 24](2026.2.24 개정)의 1종 대형 / 1·2종 보통 항목을 따름.
    /// </summary>
    public abstract class ExamTask
    {
        public string Name;
        public string Hint;
        public string Voice;              // 코스 진입 때 신호음 뒤에 나오는 안내 음성
        public Frame F;
        public Gate Begin;
        public Gate End;
        public bool EndByRear = true;     // 종료 판정을 뒷바퀴(후축)로 할지
        public bool AutoBegin;            // 시작선 없이 바로 시작
        public bool ExcludeSpeedRule;     // 20km/h 지정속도 규칙 제외 구간
        public float TimeLimit;           // 0 = 없음
        public int OvertimePenalty = 5;   // 지정시간 초과 시 감점(대형 5점, 1·2종 보통 직각주차 10점)
        public Pose Spawn;                // 연습 모드 시작 위치
        public bool ActiveAtSpawn;        // 연습 시작 위치가 이미 과제 시작선을 지난 경우

        [System.NonSerialized] public bool Active, Done;
        [System.NonSerialized] public float Elapsed;
        [System.NonSerialized] public int OvertimeCount;
        [System.NonSerialized] public bool ForceEnd;

        public virtual void Reset()
        {
            Active = false; Done = false; Elapsed = 0f; OvertimeCount = 0; ForceEnd = false;
        }
        public virtual void OnBegin(ExamManager m) { }
        public virtual void Tick(ExamManager m, float dt) { }
        public virtual void OnEnd(ExamManager m) { }
        public virtual string Status(ExamManager m) { return ""; }

        /// <summary>1·2종 보통인지. 별표 24 의 채점 항목이 1종 대형과 다르다.</summary>
        protected static bool Reg(ExamManager m) { return LicenseSpec.IsRegular(m.C.License); }
        protected static bool Stopped(ExamManager m) { return Mathf.Abs(m.Bus.Speed) < 0.05f; }
    }

    // ───────────────────────── 출발 ─────────────────────────
    public class StartTask : ExamTask
    {
        float sinceOrder;
        bool departed, dq;
        Vector2 startPos;

        public override void Reset() { base.Reset(); sinceOrder = 0; departed = false; dq = false; }

        public override void OnBegin(ExamManager m) { startPos = m.Bus.Pos; sinceOrder = 0; }

        public override void Tick(ExamManager m, float dt)
        {
            if (departed) return;
            sinceOrder += dt;
            if ((m.Bus.Pos - startPos).magnitude > 0.5f)
            {
                departed = true;
                if (sinceOrder > 20f && !Reg(m)) m.Penalize(5, // 20초 감점은 1종 대형에만 있다
                    "출발지시 후 20초 이내 출발하지 못함");
                if (!m.Bus.LeftSignal) m.Penalize(5, "출발(도로 중앙 진입) 시 좌측 방향지시등 미작동");
            }
            else if (sinceOrder > 30f && !dq)
            {
                dq = true;
                m.Disqualify("출발선에서 30초 이내 출발하지 못함");
            }
        }

        public override void OnEnd(ExamManager m)
        {
            if (m.Bus.LeftSignal || m.Bus.RightSignal)
            {
                if (Reg(m)) m.Flash("차로에 들어왔으면 방향지시등을 끄세요 (감점 항목은 아님)");
                else m.Penalize(5, "진입 후 방향지시등을 끄지 않음");
            }
        }

        public override string Status(ExamManager m)
        {
            if (!departed) return "출발지시 후 " + sinceOrder.ToString("0.0") + (Reg(m) ? "초 (30초 이내 출발)" : "초 (20초 이내 출발)");
            return "주행 차로 진입 후 방향지시등 끄기";
        }
    }

    // ───────────────────────── 경사로 ─────────────────────────
    public class HillTask : ExamTask
    {
        public HillRegion Hill;
        public float ZoneStart, ZoneEnd;
        float stopTimer, sinceStop, stopS, maxBack;
        bool stopDone, passed, failed, rolled;

        public override void Reset()
        {
            base.Reset();
            stopTimer = sinceStop = stopS = maxBack = 0f;
            stopDone = passed = failed = rolled = false;
        }

        public override void Tick(ExamManager m, float dt)
        {
            float s = Hill.S(m.Bus.FrontBumper);
            bool inZone = s >= ZoneStart && s <= ZoneEnd;
            if (!stopDone)
            {
                if (inZone && Stopped(m))
                {
                    stopTimer += dt;
                    if (stopTimer >= 3f)
                    {
                        stopDone = true;
                        stopS = s;
                        sinceStop = 0f;
                        if (m.Sfx != null) m.Sfx.Beep(); // 3초 정지가 끝나면 신호음
                        m.Flash("경사로 정지 확인 (3초) — 밀리지 않게 출발하세요");
                    }
                }
                else stopTimer = 0f;

                if (s > ZoneEnd + 0.3f && !failed)
                {
                    failed = true;
                    m.Disqualify("경사로 정지구간에서 3초 이상 정지하지 않음 (경사로 미이행)");
                }
            }
            else if (!passed)
            {
                sinceStop += dt;
                float back = stopS - s;
                if (back > maxBack) maxBack = back;
                if (back >= 0.5f && !rolled)
                {
                    rolled = true;
                    m.Penalize(10, "경사로 출발 시 후방으로 50cm 이상 밀림");
                }
                if (Reg(m) && back >= 1f && !failed)
                {
                    failed = true;
                    m.Disqualify("경사로 출발 시 후방으로 1m 이상 밀림");
                }
                if (s < 0f && !failed)
                {
                    failed = true;
                    m.Disqualify("경사로에서 밀려 앞범퍼가 경사로 사면을 벗어남");
                }
                if (s > ZoneEnd + 0.3f) passed = true;
                else if (sinceStop > 30f && !failed)
                {
                    failed = true;
                    m.Disqualify("경사로 정지 후 30초 이내 통과하지 못함");
                }
            }
        }

        public override string Status(ExamManager m)
        {
            float s = Hill.S(m.Bus.FrontBumper);
            if (!stopDone)
            {
                if (s < ZoneStart) return "정지구간까지 " + (ZoneStart - s).ToString("0.0") + "m";
                if (s <= ZoneEnd) return "정지구간 안 — 완전히 정지 " + stopTimer.ToString("0.0") + " / 3.0초";
                return "정지구간 지남";
            }
            if (!passed) return "출발! 밀린 거리 " + (Mathf.Max(0, stopS - s) * 100f).ToString("0") + "cm (50cm 미만) · " + (30f - sinceStop).ToString("0") + "초 남음";
            return "경사로 통과";
        }
    }

    // ───────────────────────── 굴절 / 곡선 (검지선 + 2분) ─────────────────────────
    public class LineCourseTask : ExamTask
    {
        public override string Status(ExamManager m)
        {
            return "경과 " + Elapsed.ToString("0") + "초 / 지정시간 120초 · 검지선(노란 선)을 밟지 마세요";
        }
    }

    // ───────────────────────── 방향전환(T자) ─────────────────────────
    public class TurnaroundTask : ExamTask
    {
        public Area Garage;
        public LineFeature ConfirmLine;
        bool entered, confirmed;

        public override void Reset() { base.Reset(); entered = confirmed = false; }

        public override void Tick(ExamManager m, float dt)
        {
            if (!entered && m.Bus.Speed < -0.05f && Garage.Contains(m.Bus.Pos)) entered = true;
            if (entered && !confirmed && (m.Touches(ConfirmLine, 2) || m.Touches(ConfirmLine, 3)))
            {
                confirmed = true;
                m.Say("confirm", false, true);
                m.Flash("확인선 접촉 확인 — 전진으로 우회전하여 빠져나가세요");
            }
        }

        public override void OnEnd(ExamManager m)
        {
            if (!entered) m.Disqualify("방향전환코스 미이행 (후진으로 차고에 들어가지 않음)");
            else if (!confirmed) m.Penalize(5, "방향전환: 뒷바퀴가 확인선에 접촉하지 않음");
        }

        public override string Status(ExamManager m)
        {
            string st = !entered ? "① 차고를 지나쳐 전진 → ② 후진으로 차고 진입"
                : (!confirmed ? "③ 뒷바퀴가 흰색 확인선에 닿을 때까지 후진" : "④ 전진으로 우회전하여 탈출");
            return st + " · " + Elapsed.ToString("0") + "/120초";
        }
    }

    // ───────────────────────── 평행주차 ─────────────────────────
    public class ParallelTask : ExamTask
    {
        public Area Bay;
        public LineFeature ConfirmLine;
        public float LeaveS;              // 한 번 들어갔던 차의 뒷바퀴가 여기를 지나면 코스를 떠난 것으로 본다
        bool entered, forwardEntry, parked;

        public override void Reset() { base.Reset(); entered = forwardEntry = parked = false; }

        public override void Tick(ExamManager m, float dt)
        {
            var bus = m.Bus;
            bool frontIn = Bay.Contains(bus.FrontAxle);
            bool rearIn = Bay.Contains(bus.Pos);
            if (!entered && rearIn) // 왼쪽으로 크게 돌아 들어올 때 앞바퀴만 칸에 스치는 것은 진입이 아니다
            {
                entered = true;
                if (bus.Speed > 0.05f) forwardEntry = true;
            }
            if (entered && !parked && Stopped(m) && m.Touches(ConfirmLine, 1) && m.Touches(ConfirmLine, 3))
            {
                parked = true;
                m.Say("confirm", false, true);
                m.Flash("주차 확인 (앞·뒤 바퀴 확인선 접촉) — 전진으로 출발하세요");
            }
            if (bus.Speed > 0.05f && ((parked && !frontIn && !rearIn) || (entered && F.S(bus.Pos) > LeaveS))) ForceEnd = true;
        }

        public override void OnEnd(ExamManager m)
        {
            if (!entered) m.Disqualify("평행주차코스 미이행");
            else if (forwardEntry) m.Penalize(10, "평행주차: 전진으로 진입");
            else if (!parked) m.Penalize(10, "평행주차: 앞·뒤 바퀴가 확인선에 동시에 접촉하지 않음");
        }

        public override string Status(ExamManager m)
        {
            string st = !entered ? "주차칸을 지나 정차 → 후진으로 진입"
                : (!parked ? "우측 앞·뒤 바퀴가 흰색 확인선에 동시에 닿게 나란히 정차" : "전진으로 검지선 밟지 않고 출발");
            return st + " · " + Elapsed.ToString("0") + "/120초";
        }
    }

    // ───────────────────────── 횡단보도 / 철길건널목 일시정지 ─────────────────────────
    public class StopLineTask : ExamTask
    {
        public float StopY;
        public string What;
        bool validStop, earlyStop, evaluated;

        public override void Reset() { base.Reset(); validStop = earlyStop = evaluated = false; }

        public override void Tick(ExamManager m, float dt)
        {
            float d = StopY - F.S(m.Bus.FrontBumper); // 정지선까지 남은 거리(+ 앞)
            if (Stopped(m) && !evaluated)
            {
                if (d >= -0.05f && d <= 1.0f)
                {
                    if (!validStop) m.Flash(What + " 일시정지 확인");
                    validStop = true;
                }
                else if (d > 1.0f && d < 10f) earlyStop = true;
                else if (d < -0.05f && d > -8f && !validStop)
                {
                    evaluated = true;
                    m.Penalize(5, What + ": 앞범퍼가 정지선을 침범하여 정지");
                }
            }
            if (!evaluated && d < -1.5f)
            {
                evaluated = true;
                if (validStop) return;
                if (earlyStop) m.Penalize(5, What + ": 정지선 1m 이전에 정지");
                else m.Penalize(5, What + " 앞 일시정지 불이행");
            }
        }

        public override string Status(ExamManager m)
        {
            float d = StopY - F.S(m.Bus.FrontBumper);
            if (validStop) return "일시정지 완료 — 통과";
            if (d > 0) return "정지선까지 " + d.ToString("0.0") + "m (0~1m 안에서 정지)";
            return "정지선 통과";
        }
    }

    // ───────────────────────── 신호 교차로 ─────────────────────────
    public enum Signal { Green, Yellow, Red }

    /// <summary>십자형 교차로 신호: 남북(축 0)과 동서(축 1)가 번갈아 녹색(직진·좌회전 동시신호).</summary>
    public class TrafficLight
    {
        public const float Y = 3f;
        const float G = 16f, Cycle = (G + Y) * 2f;
        float t;
        int shown = -1;
        readonly List<Renderer[]> heads = new List<Renderer[]>();
        readonly List<int> axes = new List<int>();
        readonly Material off = MeshKit.Lit(new Color(0.10f, 0.10f, 0.10f), 0.6f);
        readonly Material[] on = { MeshKit.Unlit(new Color(1f, 0.1f, 0.05f)), MeshKit.Unlit(new Color(1f, 0.75f, 0.05f)), MeshKit.Unlit(new Color(0.1f, 1f, 0.45f)), MeshKit.Unlit(new Color(0.1f, 1f, 0.45f)) };

        public void Add(Renderer[] lamps, int axis) { heads.Add(lamps); axes.Add(axis); }
        public void Reset() { t = Random.Range(0f, Cycle); Apply(); }
        public void Tick(float dt) { t = (t + dt) % Cycle; Apply(); }

        float Phase(int axis) { return (t + (axis == 0 ? 0f : G + Y)) % Cycle; }
        public Signal State(int axis)
        {
            float u = Phase(axis);
            return u < G ? Signal.Green : (u < G + Y ? Signal.Yellow : Signal.Red);
        }
        public float Remaining(int axis)
        {
            float u = Phase(axis);
            return u < G ? G - u : (u < G + Y ? G + Y - u : Cycle - u);
        }
        public void Apply()
        {
            int key = (int)State(0) * 3 + (int)State(1);
            if (key == shown) return;
            shown = key;
            for (int i = 0; i < heads.Count; i++)
            {
                var s = State(axes[i]);
                for (int k = 0; k < 4; k++)
                {
                    bool lit = (k == 0 && s == Signal.Red) || (k == 1 && s == Signal.Yellow) || (k >= 2 && s == Signal.Green);
                    heads[i][k].sharedMaterial = lit ? on[k] : off;
                }
            }
        }
    }

    public class IntersectionTask : ExamTask
    {
        public float StopY;
        public int Axis;   // 진입 방향: 0 남북, 1 동서
        public int Turn;   // -1 좌회전, 0 직진, 1 우회전
        bool crossedStop, stoppedAtLine, p20, dq, lateCross;
        float stopInBox;

        public override void Reset()
        {
            base.Reset();
            crossedStop = stoppedAtLine = p20 = dq = lateCross = false;
            stopInBox = 0f;
        }

        public override void Tick(ExamManager m, float dt)
        {
            var light = m.C.Signal.State(Axis);
            float s = F.S(m.Bus.FrontBumper);
            if (!crossedStop)
            {
                if (Stopped(m) && StopY - s < 4f) stoppedAtLine = true;
                if (Stopped(m) && light != Signal.Green && StopY - s < 15f) m.WaitExcluded += dt; // 신호대기는 지정시간에서 제외
                if (s > StopY)
                {
                    crossedStop = true;
                    bool runRed = light == Signal.Red && !(Turn == 1 && stoppedAtLine);
                    if (Reg(m))
                    {
                        // 1·2종 보통: 신호 위반은 실격. 황색은 켜진 지 1초가 넘었으면 멈출 수 있었던 것으로 본다.
                        bool runYellow = light == Signal.Yellow && m.C.Signal.Remaining(Axis) < TrafficLight.Y - 1f;
                        if (runRed || runYellow) { dq = true; m.Disqualify("신호 위반 (" + (runRed ? "적색" : "황색") + " 신호에 앞범퍼가 정지선을 넘음)"); }
                        lateCross = light != Signal.Green;
                    }
                    else if (runRed) m.Penalize(5, "신호 위반 (적색 신호에 정지선 통과)");
                    if (Turn == -1 && !m.Bus.LeftSignal) m.Penalize(5, "교차로 좌회전 시 좌측 방향지시등 미작동");
                    if (Turn == 1 && !m.Bus.RightSignal) m.Penalize(5, "교차로 우회전 시 우측 방향지시등 미작동");
                }
            }
            else if (Stopped(m))
            {
                stopInBox += dt;
                if (lateCross && !dq) { dq = true; m.Disqualify("신호 위반 (앞범퍼가 정지선을 넘어 정지)"); }
                if (stopInBox > 20f && !p20) { p20 = true; m.Penalize(5, "교차로 내에서 20초 이상 이유 없이 정차"); }
                if (stopInBox > 30f && !dq && !Reg(m)) // 30초 실격은 1종 대형에만 있다
                    { dq = true; m.Disqualify("교차로 내에서 30초 이상 정차"); }
            }
        }

        public override string Status(ExamManager m)
        {
            string way = Turn == 0 ? "직진" : (Turn < 0 ? "좌회전" : "우회전");
            if (crossedStop) return way + "하여 교차로를 빠져나가세요";
            var s = m.C.Signal.State(Axis);
            string l = s == Signal.Green ? "녹색" : (s == Signal.Yellow ? "황색" : "적색");
            return way + " · 신호 " + l + " (" + Mathf.CeilToInt(m.C.Signal.Remaining(Axis)) + "초) · 정지선까지 " + Mathf.Max(0f, StopY - F.S(m.Bus.FrontBumper)).ToString("0.0") + "m";
        }
    }

    // ───────────────────────── 기어변속 ─────────────────────────
    public class GearTask : ExamTask
    {
        public float ZoneStart, ZoneEnd;
        bool was3, checkedEnd;
        float max3;

        public override void Reset() { base.Reset(); was3 = checkedEnd = false; max3 = 0f; }

        public override void Tick(ExamManager m, float dt)
        {
            float s = F.S(m.Bus.FrontBumper);
            if (s >= ZoneStart && s <= ZoneEnd && m.Bus.Gear == 3)
            {
                was3 = true;
                max3 = Mathf.Max(max3, m.Bus.SpeedKmh);
            }
            if (!checkedEnd && s > ZoneEnd)
            {
                checkedEnd = true;
                string why = null;
                if (!was3) why = "구간 안에서 2단→3단 변속을 하지 않음";
                else if (max3 < 20f) why = "3단에서 시속 20km 미만";
                else if (m.Bus.Gear != 2) why = "종료지점에서 3단→2단 변속을 하지 않음";
                if (why != null) m.Penalize(10, "기어변속: " + why);
                else m.Flash("기어변속 통과 — 속도를 20km/h 이하로 줄이세요");
            }
        }

        public override string Status(ExamManager m)
        {
            float s = F.S(m.Bus.FrontBumper);
            if (s < ZoneStart) return "시작지점까지 " + (ZoneStart - s).ToString("0") + "m — 시작지점부터 3단, 20km/h 이상";
            if (s <= ZoneEnd) return "3단 · 20km/h 이상 유지 → 종료지점 전 2단 (남은 거리 " + (ZoneEnd - s).ToString("0") + "m) · 최고 " + max3.ToString("0") + "km/h";
            return "구간 종료 — 20km/h 이하로 감속";
        }
    }

    // ───────────────────────── 돌발 ─────────────────────────
    public class EmergencyTask : ExamTask
    {
        public Frame[] Triggers;      // 발생 후보 지점
        public Renderer[] Lamps;
        public Material OnMat, OffMat;
        Gate gate;
        Vector2 prev;
        float t, stopAt;
        bool triggered, stopped, hazardOk, lampOff, resolved, failed;
        public bool SirenOn { get { return triggered && !lampOff; } }

        public override void Reset()
        {
            base.Reset();
            gate = null;
            triggered = stopped = hazardOk = lampOff = resolved = failed = false;
            t = stopAt = 0f;
            SetLamps(false);
        }

        /// <summary>이번 시험의 돌발 지점을 정한다. index 가 음수면 무작위.</summary>
        public void Arm(ExamManager m, int index)
        {
            Active = true;
            gate = new Gate(Triggers[index < 0 ? Random.Range(0, Triggers.Length) : index], 0f, -2f, 2f);
            prev = m.Bus.FrontBumper;
        }
        public bool Busy { get { return Active && triggered && !resolved; } }

        void SetLamps(bool on)
        {
            if (Lamps == null) return;
            foreach (var r in Lamps) r.sharedMaterial = on ? OnMat : OffMat;
        }

        void Fail(ExamManager m, string why)
        {
            if (failed) return;
            failed = true;
            m.Penalize(10, "돌발: " + why);
        }

        public override void Tick(ExamManager m, float dt)
        {
            var bus = m.Bus;
            if (gate == null) return;
            bool hit = gate.Crossed(prev, bus.FrontBumper);
            prev = bus.FrontBumper;
            if (!triggered && hit)
            {
                triggered = true;
                t = 0f;
                SetLamps(true);
                m.Say("emergency", true);
                m.Flash("돌발! 즉시 정지 → 비상등(H)");
            }
            if (!triggered || resolved) return;
            t += dt;
            if (!stopped && Stopped(m)) { stopped = true; stopAt = t; }
            if (!stopped && t > 2f) Fail(m, "돌발등 점등 후 2초 이내 정지하지 못함");
            if (stopped && !hazardOk)
            {
                if (bus.Hazard) hazardOk = true;
                else if (t - stopAt > 3f) Fail(m, "정지 후 3초 이내 비상점멸등 미작동");
            }
            if (!lampOff && ((stopped && t - stopAt > 4f) || t > 10f))
            {
                lampOff = true;
                SetLamps(false);
                m.Flash("돌발등 소등 — 비상등 끄고 출발");
            }
            if (stopped && bus.Speed > 0.3f)
            {
                if (bus.Hazard) Fail(m, "출발 시 비상점멸등을 끄지 않음");
                resolved = true;
            }
            if (!stopped && t > 6f) resolved = true;
        }

        public override string Status(ExamManager m)
        {
            if (!triggered) return "주행하세요. 경광등이 켜지면 2초 이내 정지, 3초 이내 비상등";
            if (resolved) return "돌발 과제 완료";
            if (!stopped) return "정지하세요! " + t.ToString("0.0") + "초";
            if (!lampOff) return hazardOk ? "비상등 OK — 돌발등이 꺼질 때까지 대기" : "비상등(H)을 켜세요!";
            return "비상등을 끄고 출발";
        }
    }

    // ───────────────────────── 종료 ─────────────────────────
    public class EndTask : ExamTask
    {
        public float EndY;
        bool finished;

        public override void Reset() { base.Reset(); finished = false; }

        public override void Tick(ExamManager m, float dt)
        {
            if (finished) return;
            if (F.S(m.Bus.FrontBumper) > EndY)
            {
                finished = true;
                if (!m.Bus.RightSignal) m.Penalize(5, "종료 시 우측 방향지시등 미작동");
                ForceEnd = true;
                m.FinishCourse();
            }
        }

        public override string Status(ExamManager m)
        {
            return "우측 방향지시등(E)을 켜고 종료선 통과 · 종료선까지 " + Mathf.Max(0f, EndY - F.S(m.Bus.FrontBumper)).ToString("0") + "m";
        }
    }

    // ───────────────────────── 1·2종 보통: 정지상태 운전장치 조작 ─────────────────────────
    public class DeviceCheckTask : ExamTask
    {
        public enum Kind { Gear, Light, SignalLeft, SignalRight, Wiper }

        readonly List<Kind> queue = new List<Kind>();
        int idx;
        const float Limit = 10f;          // 안내 음성이 끝난 뒤 조작할 수 있는 시간
        float timer, gapTimer, holdTimer; // timer 는 음성이 나오는 동안 음수(미리 조작해도 인정)
        int step; // 각 항목 내부 단계
        Vector2 startPos;
        bool started;

        public override void Reset()
        {
            base.Reset();
            queue.Clear();
            idx = 0; timer = gapTimer = holdTimer = 0f; step = 0; started = false;
        }

        public override void OnBegin(ExamManager m)
        {
            startPos = m.Bus.Pos;
            queue.Clear();
            if (m.ExamMode)
            {
                // 별표 24: 4개 항목(기어변속, 전조등, 방향지시등, 와이퍼) 중 무작위 2개 평가
                var pool = new List<Kind> { Kind.Gear, Kind.Light, Random.value < 0.5f ? Kind.SignalLeft : Kind.SignalRight, Kind.Wiper };
                for (int i = 0; i < 2; i++)
                {
                    int pick = Random.Range(0, pool.Count);
                    queue.Add(pool[pick]);
                    pool.RemoveAt(pick);
                }
            }
            else
            {
                // 연습 모드에서는 4가지를 모두 연습할 수 있도록 순서대로 출제
                queue.Add(Kind.Gear);
                queue.Add(Kind.Light);
                queue.Add(Kind.SignalLeft);
                queue.Add(Kind.Wiper);
            }
            idx = 0; step = 0; timer = 0f; gapTimer = 0.6f; started = false;
        }

        void PromptCurrent(ExamManager m)
        {
            step = 0; timer = 0f; holdTimer = 0f;
            var k = queue[idx];
            var b = m.Bus;
            string vk = k == Kind.Gear ? (b.Spec.AutoTransmission ? "dev_gear_a" : "dev_gear_m") : k == Kind.Light ? "dev_light"
                : k == Kind.SignalLeft ? "dev_sig_l" : k == Kind.SignalRight ? "dev_sig_r" : "dev_wiper";
            if (m.Sfx != null) timer = -m.Sfx.Length(vk);
            // 시작 전 해당 장치가 이미 켜져 있으면 안내에 반영
            switch (k)
            {
                case Kind.Gear:
                    m.Say(b.Spec.AutoTransmission ? "dev_gear_a" : "dev_gear_m", true);
                    m.Flash(b.Spec.AutoTransmission
                        ? "기기조작: 브레이크 밟고 D(또는 R)단에 넣었다가 다시 P단으로 복귀하세요"
                        : "기기조작: 클러치(Shift) 밟고 기어를 넣었다가 다시 중립(N)으로 복귀하세요");
                    break;
                case Kind.Light:
                    b.Headlight = false; b.HighBeam = false;
                    m.Say("dev_light", true);
                    m.Flash("기기조작: 전조등(L) 켜기 → 상향등(K) 전환 → 전조등(L) 끄기");
                    break;
                case Kind.SignalLeft:
                    b.LeftSignal = b.RightSignal = false;
                    m.Say("dev_sig_l", true);
                    m.Flash("기기조작: 좌측 방향지시등(Q)을 켰다가 끄세요");
                    break;
                case Kind.SignalRight:
                    b.LeftSignal = b.RightSignal = false;
                    m.Say("dev_sig_r", true);
                    m.Flash("기기조작: 우측 방향지시등(E)을 켰다가 끄세요");
                    break;
                case Kind.Wiper:
                    b.Wiper = false;
                    m.Say("dev_wiper", true);
                    m.Flash("기기조작: 와이퍼(J)를 작동시켰다가 끄세요");
                    break;
            }
        }

        static string ItemTitle(Kind k)
        {
            switch (k)
            {
                case Kind.Gear: return "기어변속";
                case Kind.Light: return "전조등 조작";
                case Kind.SignalLeft: return "좌측 방향지시등";
                case Kind.SignalRight: return "우측 방향지시등";
                default: return "와이퍼 조작";
            }
        }

        public override void Tick(ExamManager m, float dt)
        {
            var b = m.Bus;
            if (!b.EngineOn)
            {
                return; // 시동을 걸 때까지 대기
            }
            // 조작 중 차량이 출발선을 향해 움직여 버리면 남은 항목 감점 후 즉시 종료
            if ((b.Pos - startPos).magnitude > 0.6f)
            {
                while (idx < queue.Count)
                {
                    m.Penalize(5, "운전장치 조작(" + ItemTitle(queue[idx]) + ") 미완료 상태로 출발");
                    idx++;
                }
                FinishCheck(m);
                return;
            }

            if (gapTimer > 0f)
            {
                gapTimer -= dt;
                if (gapTimer <= 0f)
                {
                    if (idx >= queue.Count) { FinishCheck(m); return; }
                    started = true;
                    PromptCurrent(m);
                }
                return;
            }
            if (!started || idx >= queue.Count) return;

            timer += dt;
            var cur = queue[idx];
            bool done = false;
            switch (cur)
            {
                case Kind.Gear:
                    if (b.Spec.AutoTransmission)
                    {
                        if (step == 0 && (b.AutoSlot == 1 || b.AutoSlot == 3)) step = 1;
                        else if (step == 1 && b.AutoSlot == 0) done = true;
                    }
                    else
                    {
                        if (step == 0 && b.Gear != 0) step = 1;
                        else if (step == 1 && b.Gear == 0) done = true;
                    }
                    break;
                case Kind.Light:
                    if (step == 0 && b.Headlight && !b.HighBeam) step = 1;
                    else if (step == 0 && b.Headlight && b.HighBeam) step = 2; // 바로 상향까지 켠 경우도 허용
                    else if (step == 1 && b.Headlight && b.HighBeam) step = 2;
                    else if (step == 2 && !b.Headlight) done = true;
                    break;
                case Kind.SignalLeft:
                    if (step == 0 && b.LeftSignal) { holdTimer += dt; if (holdTimer >= 0.35f) step = 1; }
                    else if (step == 1 && !b.LeftSignal && !b.RightSignal) done = true;
                    break;
                case Kind.SignalRight:
                    if (step == 0 && b.RightSignal) { holdTimer += dt; if (holdTimer >= 0.35f) step = 1; }
                    else if (step == 1 && !b.RightSignal && !b.LeftSignal) done = true;
                    break;
                case Kind.Wiper:
                    if (step == 0 && b.Wiper) { holdTimer += dt; if (holdTimer >= 0.4f) step = 1; }
                    else if (step == 1 && !b.Wiper) done = true;
                    break;
            }

            if (done)
            {
                if (m.Sfx != null) m.Sfx.Beep();
                m.Flash(ItemTitle(cur) + " 확인 완료!");
                idx++;
                started = false;
                gapTimer = 0.9f;
            }
            else if (timer > Limit)
            {
                m.Penalize(5, "운전장치 조작(" + ItemTitle(cur) + ") 제한시간 초과");
                b.Headlight = b.HighBeam = b.Wiper = b.LeftSignal = b.RightSignal = false;
                idx++;
                started = false;
                gapTimer = 1.1f;
            }
        }

        void FinishCheck(ExamManager m)
        {
            ForceEnd = true;
            if (m.ExamMode)
            {
                m.Say("go", false, true);
                m.Flash("운전장치 조작 종료 — 출발지시! 좌측 깜빡이를 켜고 30초 이내 출발하세요");
            }
            else
            {
                m.Say("confirm", false, false);
                m.Flash("운전장치 조작 연습 완료! (Backspace: 다시 연습 / Esc: 메뉴)");
            }
        }

        public override string Status(ExamManager m)
        {
            if (!m.Bus.EngineOn) return "먼저 시동(I)을 거세요";
            if (idx >= queue.Count) return "운전장치 조작 완료";
            if (!started) return "다음 지시 대기 중... (" + (idx + 1) + "/" + queue.Count + ")";
            var cur = queue[idx];
            string stepHint = "";
            switch (cur)
            {
                case Kind.Gear:
                    stepHint = m.Bus.Spec.AutoTransmission
                        ? (step == 0 ? "브레이크(S) 밟고 D(1) 또는 R 입력" : "다시 주차단 P(Z)로 복귀")
                        : (step == 0 ? "클러치(Shift) 밟고 1~2단 또는 R 입력" : "클러치 밟고 중립 N(0)으로 복귀");
                    break;
                case Kind.Light:
                    stepHint = step == 0 ? "① 전조등 켜기(L)" : (step == 1 ? "② 상향등 전환(K)" : "③ 전조등 끄기(L)");
                    break;
                case Kind.SignalLeft:
                    stepHint = step == 0 ? "① 좌측 깜빡이 켜기(Q)" : "② 좌측 깜빡이 끄기(Q)";
                    break;
                case Kind.SignalRight:
                    stepHint = step == 0 ? "① 우측 깜빡이 켜기(E)" : "② 우측 깜빡이 끄기(E)";
                    break;
                case Kind.Wiper:
                    stepHint = step == 0 ? "① 와이퍼 켜기(J)" : "② 와이퍼 끄기(J)";
                    break;
            }
            return "[" + (idx + 1) + "/" + queue.Count + " " + ItemTitle(cur) + "] " + stepHint + " · 남은 시간 " + Mathf.Clamp(Limit - timer, 0f, Limit).ToString("0.0") + "초";
        }
    }

    // ───────────────────────── 1·2종 보통: 직각주차(T자) ─────────────────────────
    public class RegularTParkTask : ExamTask
    {
        public Area Garage;
        public LineFeature ConfirmLine;
        bool entered, confirmed, brakeChecked, wasBrakeOff;

        public RegularTParkTask() { OvertimePenalty = 10; }

        public override void Reset()
        {
            base.Reset();
            entered = confirmed = brakeChecked = wasBrakeOff = false;
        }

        public override void Tick(ExamManager m, float dt)
        {
            if (!m.Bus.ParkingBrake) wasBrakeOff = true;
            if (!entered && Garage.Contains(m.Bus.Pos)) entered = true;
            if (entered && !confirmed && (m.Touches(ConfirmLine, 2) || m.Touches(ConfirmLine, 3)))
            {
                confirmed = true;
                m.Say("confirm", false, true);
                m.Flash("확인되었습니다! 정지 후 주차브레이크(P)를 채웠다가 풀고 나가세요");
            }
            if (confirmed && !brakeChecked && Stopped(m) && wasBrakeOff && m.Bus.ParkingBrake)
            {
                brakeChecked = true;
                if (m.Sfx != null) m.Sfx.Beep();
                m.Flash("주차브레이크 확인 완료 — 해제(P)하고 전진으로 빠져나가세요");
            }
        }

        public override void OnEnd(ExamManager m)
        {
            if (!entered || !confirmed) m.Disqualify("직각주차코스 미이행 (확인선을 접촉하지 않고 이탈)");
            else if (!brakeChecked) m.Penalize(10, "직각주차: 확인선 접촉 후 주차브레이크 미작동");
        }

        public override string Status(ExamManager m)
        {
            string st = !entered ? "① 전진 진입 후 후진으로 왼쪽 차고 진입"
                : (!confirmed ? "② 뒷바퀴가 흰색 확인선에 닿을 때까지 후진"
                : (!brakeChecked ? "③ 정지 상태에서 주차브레이크(P) 체결!"
                : (m.Bus.ParkingBrake ? "④ 주차브레이크 해제(P) 후 우회전 탈출" : "④ 검지선을 밟지 않고 입구로 전진 탈출")));
            return st + " · " + Elapsed.ToString("0") + "/120초";
        }
    }

    // ───────────────────────── 1·2종 보통: 가속코스 (수동·자동 겸용) ─────────────────────────
    public class AccelCourseTask : ExamTask
    {
        public float ZoneStart, ZoneEnd;
        const float Min = 19.5f;          // 계기 오차 0.5km/h 허용
        bool shiftedUp, reached, dropped, checkedEnd;
        float maxKmh;
        int entryGear, topGear;           // 시작선을 넘을 때의 단수, 구간 안에서 올린 단수

        public override void Reset()
        {
            base.Reset();
            shiftedUp = reached = dropped = checkedEnd = false;
            maxKmh = 0f; entryGear = topGear = 0;
        }

        public override void Tick(ExamManager m, float dt)
        {
            float s = F.S(m.Bus.FrontBumper), kmh = m.Bus.SpeedKmh;
            bool auto = m.Bus.Spec.AutoTransmission;
            int g = m.Bus.Gear;
            if (s < ZoneStart) { if (g > 0) entryGear = g; return; }
            if (s <= ZoneEnd)
            {
                maxKmh = Mathf.Max(maxKmh, kmh);
                if (kmh >= Min) reached = true;
                else if (reached) dropped = true;
                // 수동: 구간 안에서 2단 또는 3단으로 올려야 한다(1→2, 2→3 모두 인정)
                if (!auto && g > entryGear && (g == 2 || g == 3)) { shiftedUp = true; topGear = g; }
                return;
            }
            if (checkedEnd) return;
            checkedEnd = true;
            if (!auto && !shiftedUp) { m.Disqualify("가속코스 미이행 (구간 안에서 2단 또는 3단으로 변속하지 않음)"); return; }
            if (!auto && !(g >= 1 && g <= 2 && g < topGear)) { m.Disqualify("가속코스 미이행 (종료 지점 전에 1단 또는 2단으로 내리지 않음)"); return; }
            if (!reached) m.Penalize(10, "가속코스: 가속구간 내 시속 20km 미만 주행");
            else if (auto && dropped) m.Penalize(10, "가속코스: 종료 지점 전에 시속 20km 아래로 떨어짐");
            else m.Flash("가속코스 통과 — 시속 20km 아래로 줄이세요");
        }

        public override string Status(ExamManager m)
        {
            float s = F.S(m.Bus.FrontBumper);
            bool auto = m.Bus.Spec.AutoTransmission;
            if (s < ZoneStart)
                return "가속구간까지 " + (ZoneStart - s).ToString("0") + "m — " + (auto ? "20km/h 이상으로 올려 종료선까지 유지" : "시작선을 지나 한 단 올리고 20km/h 이상");
            if (s <= ZoneEnd)
                return (auto ? "종료선까지 20km/h 이상 유지" : (shiftedUp ? "20km/h 이상 → 종료선 전에 감속하며 한 단 내리기" : "한 단 올리세요 (2단 또는 3단)"))
                     + " (남은 " + (ZoneEnd - s).ToString("0") + "m · 최고 " + maxKmh.ToString("0") + "km/h)";
            return "가속구간 종료 — 시속 20km 아래로 유지";
        }
    }
}
