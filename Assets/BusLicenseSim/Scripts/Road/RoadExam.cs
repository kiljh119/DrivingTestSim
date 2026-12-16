using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 도로주행시험 채점(도로교통법 시행규칙 [별표 26] 가운데 기계로 잴 수 있는 항목). 100점에서 깎고 70점 이상 합격.
    /// 길 안내 음성("잠시 후 우회전입니다" 등)도 여기서 낸다. 눈으로 확인하는 항목(고개 돌려 보기 등)은 채점하지 않는다.
    /// </summary>
    public class RoadTask : ExamTask
    {
        struct Turn { public float S; public int Kind; } // 1 좌, 2 우, 3 유턴, 4 지하차도
        readonly List<Turn> turns = new List<Turn>();
        int ri, nextSay, saidStraight = -1; float s, maxS;
        Lane prevFront, curLane; float accel, prevV, stopT, gearT, startT, centerT, offRouteT, endT, sigDist, afterChange, afterTurn;
        int sigDir, changeDir; bool gearDone, startDone, endSaid, endStopped, pbDone, departed;
        readonly Dictionary<string, float> cool = new Dictionary<string, float>();

        public RoadTask(string k = "A") { Name = "도로주행 " + k + "코스"; Hint = (k == "B" ? "어정사거리(A코스 도착점)에서 출발해 시험장으로 돌아옵니다." : k == "A" ? "시험장 정문을 나가 어정사거리까지 갑니다." : "시험장 정문을 나가 " + k + "코스를 돌아옵니다.") + " 음성 안내를 따라가세요. 70점 이상 합격입니다."; AutoBegin = true; ExcludeSpeedRule = true; }

        public override void Reset()
        {
            base.Reset(); ri = 0; nextSay = 0; saidStraight = -1; s = maxS = 0f; prevFront = curLane = null; accel = prevV = stopT = gearT = startT = centerT = offRouteT = endT = sigDist = afterChange = afterTurn = 0f;
            clock = 0f; sigDir = changeDir = 0; gearDone = startDone = endSaid = endStopped = pbDone = departed = false; cool.Clear();
        }

        public override void OnBegin(ExamManager m)
        {
            var R = (RoadCourse)m.C; turns.Clear();
            for (int i = 12; i < R.Route.Length - 12; i++)
            {
                if (R.RouteTag[i] == R.RouteTag[i - 1]) continue;
                Vector2 a = (R.Route[i] - R.Route[Mathf.Max(0, i - 12)]).normalized, b = (R.Route[Mathf.Min(R.Route.Length - 1, i + 12)] - R.Route[i]).normalized;
                float ang = Vector2.SignedAngle(a, b); if (Mathf.Abs(ang) < 35f) continue;
                turns.Add(new Turn { S = R.RouteS[i], Kind = Mathf.Abs(ang) > 140f ? 3 : ang > 0f ? 1 : 2 });
            }
            for (int i = 1; i < R.Route.Length; i++) if (R.RouteDz[i] < -0.5f) { turns.Add(new Turn { S = R.RouteS[i], Kind = 4 }); break; }
            turns.Sort((x, y) => x.S.CompareTo(y.S));
            prevV = m.Bus.Speed;
        }

        float clock; // 시험 진행 시간(쿨다운용)
        bool Ready(string k, float sec) { float t; if (cool.TryGetValue(k, out t) && clock < t) return false; cool[k] = clock + sec; return true; }

        public override string Status(ExamManager m)
        {
            var R = (RoadCourse)m.C; return $"{s / 1000f:0.0} / {R.RouteLength / 1000f:0.0} km" + (curLane != null && !curLane.Junction ? $"  제한 {curLane.Limit:0}km/h" : "");
        }

        public override void Tick(ExamManager m, float dt)
        {
            var R = (RoadCourse)m.C; var B = m.Bus; Vector2 fw = Geo.Fwd(B.Heading), c = B.BodyCenter, front = B.FrontBumper; float v = Mathf.Abs(B.Speed), kmh = B.SpeedKmh;
            if (dt <= 0f) return; clock += dt;
            // ── 경로 위치 ──
            float bd = 1e9f; int bi = ri;
            for (int i = Mathf.Max(1, ri - 10); i < Mathf.Min(R.Route.Length, ri + 80); i++) { Vector2 q; float d = Geo.DistToSegment(c, R.Route[i - 1], R.Route[i], out q); if (d < bd) { bd = d; bi = i; } }
            if (bd > 60f) for (int i = 1; i < R.Route.Length; i++) { Vector2 q; float d = Geo.DistToSegment(c, R.Route[i - 1], R.Route[i], out q); if (d < bd) { bd = d; bi = i; } }
            ri = bi; s = R.RouteS[ri]; maxS = Mathf.Max(maxS, s);
            if (bd > 25f) { offRouteT += dt; if (offRouteT > 3f && Ready("route", 30f)) m.Disqualify("지정된 시험 경로를 벗어남 (시험관 지시 불응)"); } else offRouteT = 0f;

            // ── 길 안내 음성 ──
            while (nextSay < turns.Count && turns[nextSay].S < s - 5f) nextSay++;
            if (nextSay < turns.Count)
            {
                var t = turns[nextSay]; float lead = t.Kind == 4 ? 200f : 140f;
                if (s > t.S - lead && saidStraight != -nextSay - 2) { saidStraight = -nextSay - 2; m.Say(t.Kind == 1 ? "road_left" : t.Kind == 2 ? "road_right" : t.Kind == 3 ? "road_uturn" : "road_tunnel", false, true); }
            }
            if (nextSay > 0 && saidStraight == -(nextSay - 1) - 2 && s > turns[nextSay - 1].S + 40f) { saidStraight = nextSay; if (nextSay >= turns.Count || turns[nextSay].S - s > 250f) m.Say("road_straight"); }

            // ── 차로 ──
            float u, off; Lane L = R.Find(c, fw, 2.0f, R.Low, out u, out off); float fu, foff; Lane F = R.Find(front, fw, 2.2f, R.Low, out fu, out foff);
            // 신호 위반: 정지선을 넘어 교차로로 들어갈 때 그 방향이 적색이면 실격
            if (F != null && prevFront != null && F != prevFront && F.Junction && !prevFront.Junction && prevFront.Stop >= 0)
            {
                int kind = 0; foreach (var k in prevFront.Next) if (k.To == F.Id) kind = k.Kind; float left;
                if (!R.MayGo(prevFront.Stop, kind, out left) && kind != 2) m.Disqualify("신호 위반 (적색 신호에 정지선을 넘어 교차로 진입)");
            }
            if (F != null && F != prevFront && F.Junction && (prevFront == null || !prevFront.Junction) && F.Turn != 0) { Signal(m, F.Turn == 2 ? 1 : -1, F.Turn == 3 ? "유턴" : "회전"); afterTurn = 0f; }
            if (F != null) prevFront = F;
            // 진로 변경
            if (L != null && !L.Junction && Mathf.Abs(off) < 1.2f)
            {
                if (curLane != null && L != curLane && !curLane.Junction)
                {
                    int dir = L.Id == curLane.Left ? -1 : L.Id == curLane.Right ? 1 : 0;
                    if (dir != 0) { Signal(m, dir, "진로변경"); changeDir = dir; afterChange = 0f; }
                }
                if (curLane != null && curLane.Junction) { changeDir = B.LeftSignal ? -1 : B.RightSignal ? 1 : 0; afterChange = 0f; }
                curLane = L;
            }
            else if (L != null && L.Junction) curLane = L;
            // 깜빡이를 켜고 달린 거리
            int sd = B.LeftSignal ? -1 : B.RightSignal ? 1 : 0; if (sd != sigDir) { sigDir = sd; sigDist = 0f; } else sigDist += v * dt;
            if (changeDir != 0)
            {
                afterChange += v * dt; if (sd != changeDir) changeDir = 0;
                else if (afterChange > 25f) { changeDir = 0; if (Ready("cancel", 5f)) m.Penalize(7, "진로변경 신호 미중지 (끝난 뒤에도 방향지시등을 켜 둠)"); }
            }
            // 중앙선 침범: 바퀴가 반대 방향 차로 위에 0.7초 넘게
            bool over = false;
            if (v > 1f) for (int w = 0; w < 4 && !over; w++)
            {
                Vector2 p = B.WheelPos(w); float a, b; Lane o = R.Find(p, -fw, 1.3f, R.Low, out a, out b);
                if (o != null && !o.Junction && R.Find(p, fw, 1.7f, R.Low, out a, out b) == null) over = true;
            }
            centerT = over ? centerT + dt : 0f; if (centerT > 0.7f && Ready("center", 10f)) m.Disqualify("중앙선 침범 (도로 중앙에서 오른쪽 부분 통행 위반)");
            // 속도 초과
            if (curLane != null && !curLane.Junction && kmh > curLane.Limit + 10f && Ready("speed", 15f)) m.Disqualify($"제한속도({curLane.Limit:0}km/h)를 시속 10km 넘게 초과");
            // 핸들 조작 미숙(별표 26 22번): 급하게 꺾어 타이어가 옆으로 밀림
            if (B.SlipAngle > 0.14f && v > 8f && Ready("slide", 6f)) m.Penalize(7, "핸들 조작 미숙 (급한 핸들 조작으로 타이어가 옆으로 밀림)");
            // 급브레이크·급출발
            accel = Mathf.Lerp(accel, (B.Speed - prevV) / dt, Mathf.Clamp01(dt * 8f)); prevV = B.Speed;
            if (accel < -5.5f && v > 2f && Ready("brake", 6f)) m.Penalize(7, "급브레이크 사용");
            if (accel > 3.6f && v < 8f && Ready("jump", 6f)) m.Penalize(7, "급조작·급출발");
            // 주차 브레이크
            if (B.ParkingBrake && v > 1.5f && !pbDone) { pbDone = true; m.Penalize(10, "주차 브레이크를 풀지 않고 출발"); }
            if (v > 3f) departed = true;
            // 정지 중
            if (v < 0.1f)
            {
                stopT += dt;
                bool inGear = B.Spec.AutoTransmission ? B.AutoSlot == 3 : (B.Gear != 0 && B.ClutchPedal > 0.5f && B.BrakePedal > 0.2f);
                gearT = inGear ? gearT + dt : 0f; if (gearT > 10f && !gearDone && departed && !endStopped) { gearDone = true; m.Penalize(5, "정지 중 기어 미중립 (10초 넘게 정지)"); }
                // 정지선 앞에서 진행 신호가 된 뒤 20초 안에 출발하지 않음
                bool atLine = curLane != null && !curLane.Junction && curLane.Stop >= 0 && curLane.Length - u < 12f; float left;
                if (atLine && R.MayGo(curLane.Stop, 0, out left) && !LeaderAhead(R, c, fw)) { startT += dt; if (startT > 20f && !startDone) { startDone = true; m.Penalize(10, "20초 안에 출발하지 못함"); } } else startT = 0f;
            }
            else { stopT = 0f; gearT = 0f; startT = 0f; gearDone = false; startDone = false; }

            // ── 도착 ──
            float rest = R.RouteLength - s;
            if (rest < 120f && !endSaid && maxS > R.RouteLength * 0.5f) { endSaid = true; m.Say("road_arrive", false, true); }
            if (endSaid && rest < 45f && v < 0.05f) { endStopped = true; endT += dt; }
            if (endStopped)
            {
                bool parked = B.ParkingBrake || (B.Spec.AutoTransmission && B.AutoSlot == 0);
                if (parked || endT > 15f)
                {
                    if (!parked) m.Penalize(5, "시험 종료 후 주차 브레이크 미작동");
                    ForceEnd = true; m.Say("road_end", true); m.FinishCourse();
                }
            }
        }

        /// <summary>바로 앞에 다른 차가 서 있으면 출발이 늦어도 내 탓이 아니다.</summary>
        static bool LeaderAhead(RoadCourse R, Vector2 c, Vector2 fw)
        {
            foreach (var o in R.Movers) { Vector2 d = o.C - c; float a = Vector2.Dot(d, fw); if (a > 2f && a < 14f && Mathf.Abs(Geo.Cross(fw, d)) < 1.6f) return true; }
            return false;
        }

        /// <summary>진로 변경·회전 때 방향지시등: 켜지 않았으면 7점, 30 m 전부터 켜지 않았으면 7점.</summary>
        void Signal(ExamManager m, int dir, string what)
        {
            int sd = m.Bus.LeftSignal ? -1 : m.Bus.RightSignal ? 1 : 0;
            if (sd != dir) { if (Ready("sig", 4f)) m.Penalize(7, what + " 때 방향지시등을 켜지 않음"); }
            else if (sigDist < 30f && Ready("sig30", 4f)) m.Penalize(7, what + " 30m 앞에서부터 방향지시등을 켜지 않음");
        }
    }
}
