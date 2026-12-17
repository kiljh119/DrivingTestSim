using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 도로주행시험 채점(도로교통법 시행규칙 [별표 26], 2026-02-24 개정). 100점에서 깎고 70점 이상 합격. 줄 끝 괄호 안 번호는 별표의 항목 번호다.
    /// 프로그램이 알 수 없는 항목은 채점하지 않는다: 차문(1), 눈으로 하는 안전 확인(2·23·29), 시동키 다시 돌리기(14), 발 위치(19), 손 위치(22의 3~6), 앞지르기·끼어들기(26·27) 등.
    /// 별표에 숫자가 없는 "급하게", "서행", "저속" 같은 말은 여기서 정한 값으로 잰다.
    /// </summary>
    public class RoadTask : ExamTask
    {
        const float SlowTurn = 30f; // 교차로에서 돌 때 서행으로 보는 속도(km/h)
        readonly RoadGuide guide = new RoadGuide(); readonly Dictionary<string, float> cool = new Dictionary<string, float>();
        float clock, accel, prevV, gearT, startT, centerT, offT, endT, sigDist, afterChange, sinceChange, stopLineT, backM, shakeT, lowT, lugT, coastT, laneT, noBrakeT, offEngT, slideT, jamT, fastMax, redGone, depart, turnGone, pumpT, lim, limT, inSide, turnH, turnDist, outDist;
        int sigDir, turnSig, changeDir, lastChange, pump, pumpDir, bad; Lane prevFront, curLane, fromLane;
        bool red, redPen, inCross, turnJudged, inChange, gearDone, startDone, endSaid, endStopped, pbDone, departed, departSig, fastBlocked, fastDone, lateDone, engDone, settled;

        public RoadTask(string k = "A") { Name = "도로주행 " + k + "코스"; Hint = (k == "B" ? "어정사거리(A코스 도착점)에서 출발해 시험장으로 돌아옵니다." : k == "A" ? "시험장 정문을 나가 어정사거리까지 갑니다." : "시험장 정문을 나가 " + k + "코스를 돌아옵니다.") + " 음성 안내를 따라가세요. 70점 이상 합격입니다."; AutoBegin = true; ExcludeSpeedRule = true; }

        public override void Reset()
        {
            base.Reset(); guide.Reset(); cool.Clear();
            clock = accel = prevV = gearT = startT = centerT = offT = endT = sigDist = afterChange = stopLineT = backM = shakeT = lowT = lugT = coastT = laneT = noBrakeT = offEngT = slideT = jamT = fastMax = redGone = depart = turnGone = pumpT = lim = limT = inSide = turnH = turnDist = 0f; outDist = sinceChange = 1e9f;
            sigDir = turnSig = changeDir = lastChange = pump = pumpDir = bad = 0; prevFront = curLane = fromLane = null;
            red = redPen = inCross = turnJudged = inChange = gearDone = startDone = endSaid = endStopped = pbDone = departed = departSig = fastBlocked = fastDone = lateDone = engDone = settled = false;
        }
        public override void OnBegin(ExamManager m) { guide.Plan = RoadPlan.For((RoadCourse)m.C); prevV = m.Bus.Speed; }

        bool Ready(string k, float sec) { float t; if (cool.TryGetValue(k, out t) && clock < t) return false; cool[k] = clock + sec; return true; }
        /// <summary>별표 26 실격 1): 출발불능·엔진정지·급브레이크·급출발이 3번.</summary>
        public void Unable(ExamManager m) { if (++bad == 3) m.Disqualify("출발불능·엔진정지·급브레이크·급출발 3회 이상"); }

        public override string Status(ExamManager m)
        {
            var R = (RoadCourse)m.C; if (endStopped) return m.Bus.Spec.AutoTransmission ? "주차 브레이크를 채우고 P에 둔 뒤 시동을 끄세요" : "주차 브레이크를 채우고 1단에 넣은 뒤 시동을 끄세요"; return $"{guide.S / 1000f:0.0} / {R.RouteLength / 1000f:0.0} km" + (curLane != null && !curLane.Junction ? $"  제한 {curLane.Limit:0}km/h" : "") + (guide.Text != "" ? "  " + guide.Text : "");
        }

        public override void Tick(ExamManager m, float dt)
        {
            if (dt <= 0f) return;
            var R = (RoadCourse)m.C; var B = m.Bus; Vector2 fw = Geo.Fwd(B.Heading), c = B.BodyCenter; float v = Mathf.Abs(B.Speed), kmh = B.SpeedKmh, left; bool auto = B.Spec.AutoTransmission;
            clock += dt; guide.Tick(m, dt); float s = guide.S, rest = R.RouteLength - s; bool ending = rest < 60f && guide.MaxS > R.RouteLength * 0.5f;
            if (guide.Off > 25f) { offT += dt; if (offT > 3f && Ready("route", 30f)) m.Disqualify("지정된 시험 경로를 벗어남 (시험관 지시 불응)"); } else offT = 0f;

            float u, off, fu, foff; Lane L = R.Find(c, fw, 2.0f, R.Low, out u, out off), F = R.Find(B.FrontBumper, fw, 2.2f, R.Low, out fu, out foff);
            Junction(m, R, B, F, v, kmh, dt);
            LaneRules(m, R, B, L, u, off, v, dt, ending);

            float lead = Lead(R, c, fw, B.Spec.Length); // 앞차 뒤끝까지 거리(없으면 큰 값)
            float toLine = L != null && !L.Junction && L.Stop >= 0 ? L.Length - u - B.Spec.Length * 0.5f : 999f;
            float toTurn = 999f; foreach (var e in guide.Plan.Events) if (RoadPlan.IsTurn(e.Kind) && e.S > s - 30f) { toTurn = e.S - s; break; }

            // ── 속도 ──
            if (curLane != null && !curLane.Junction) { if (curLane.Limit >= lim) { lim = curLane.Limit; limT = 0f; } else if ((limT += dt) > 3f) { lim = curLane.Limit; limT = 0f; } } // 제한속도가 낮아진 곳에서는 3초 동안 줄일 시간을 준다
            if (curLane != null && !curLane.Junction && kmh > lim + 10f && Ready("speed", 15f)) m.Disqualify($"최고속도({curLane.Limit:0}km/h)를 시속 10km 넘게 초과");
            bool free = lead > 45f && toLine > 90f && toTurn > 110f && departed && !ending && L != null && !L.Junction;
            if (free && L.Limit >= 50f && kmh < L.Limit * 0.5f) { lowT += dt; if (lowT > 10f && Ready("low", 40f)) m.Penalize(5, "저속 (앞이 비었는데 통상 속도보다 느리게 주행)"); } else lowT = 0f; // (15)
            if (guide.Plan.FastA > 0f && !fastDone) // 지시속도 구간 (16)
            {
                if (s > guide.Plan.FastA && s < guide.Plan.FastB) { fastMax = Mathf.Max(fastMax, kmh); if (lead < 25f || toLine < 60f && !R.MayGo(L.Stop, 0, out left)) fastBlocked = true; }
                else if (s >= guide.Plan.FastB) { fastDone = true; if (fastMax > 0f && fastMax < 40f && !fastBlocked) m.Penalize(5, $"지시속도 구간에서 시속 40km에 이르지 못함 (최고 {fastMax:0}km/h)"); }
            }
            accel = Mathf.Lerp(accel, (B.Speed - prevV) / dt, Mathf.Clamp01(dt * 8f)); prevV = B.Speed;
            int pd = B.BrakePedal > 0.25f ? -1 : B.Throttle > 0.25f ? 1 : 0; pumpT -= dt; if (pumpT < 0f) { pump = 0; pumpDir = 0; } // 빈 길에서 가속과 제동을 되풀이 (16)
            if (free && v > 4f && pd != 0 && pd != pumpDir) { pumpDir = pd; if (pumpT < 0f) pumpT = 15f; if (++pump >= 7 && Ready("pump", 40f)) m.Penalize(5, "속도 유지 불능 (가속과 제동을 되풀이)"); }
            bool high = B.Rpm > B.Spec.IdleRpm + (B.Spec.MaxRpm - B.Spec.IdleRpm) * 0.62f;
            if (!auto && high && B.Gear > 0 && B.Gear < B.Spec.MaxGear - 1 && v > 3f) { lugT += dt; if (lugT > 4f && Ready("lug", 30f)) m.Penalize(5, "가속 불가 (저속기어에서 가속만 계속함)"); } else lugT = 0f; // (17)

            // ── 제동·조향 ──
            if (accel < -5.5f && v > 2f && lead > Mathf.Max(6f, v * 0.9f) && Ready("brake", 6f)) { m.Penalize(7, "급브레이크 사용"); Unable(m); } // (21)
            if (accel > 3.6f && v < 8f && Ready("jump", 6f)) { m.Penalize(7, "급조작·급출발"); Unable(m); } // (9)
            bool cut = auto ? B.AutoSlot == 2 || B.AutoSlot == 0 : B.ClutchPedal > 0.8f || B.Gear == 0;
            if (cut && v > 5.5f) { coastT += dt; if (coastT > 3f && Ready("coast", 30f)) m.Penalize(5, auto ? "엔진브레이크 미숙 (달리면서 변속레버를 중립에 둠)" : "엔진브레이크 미숙 (클러치를 밟거나 중립으로 타력주행)"); } else coastT = 0f; // (18)
            if (v > 8f && (B.SlipAngle > 0.105f || v > 14f && Mathf.Abs(B.LatAccel) > 5.2f)) { slideT += dt; if (slideT > 0.3f && Ready("slide", 8f)) m.Penalize(7, "핸들 조작 미숙 (급한 핸들 조작으로 타이어가 옆으로 밀림)"); } else slideT = 0f; // (22)
            if (!auto && Mathf.Max(B.ClutchShake, B.LugShake) > 0.55f && v > 0.2f) { shakeT += dt; if (shakeT > 1.5f && Ready("shake", 25f)) m.Penalize(5, "심한 진동 (클러치·기어 조작 불량)"); } else shakeT = 0f; // (10)
            if ((auto ? B.AutoSlot != 1 : B.Gear != -1) && B.Speed < -0.02f) { backM -= B.Speed * dt; if (backM > 1f && Ready("roll", 20f)) m.Disqualify("뒤로 1미터 이상 밀림 (교통사고를 일으킬 위험)"); } else if (B.Speed > 0.3f) backM = 0f;
            Gap(m, R, B, c, fw, v, off);

            // ── 출발 ──
            if (B.ParkingBrake && v > 1.5f && !pbDone) { pbDone = true; m.Penalize(10, "주차 브레이크를 풀지 않고 출발"); } // (3)
            if (!departed && v < 0.3f) { startT += dt; if (startT > 20f && !startDone) { startDone = true; m.Penalize(10, "20초 안에 출발하지 못함"); Unable(m); } } // (5)
            if (v > 0.5f && !departed) { departed = true; startT = 0f; if (B.LeftSignal) departSig = true; else m.Penalize(5, "출발할 때 왼쪽 방향지시등을 켜지 않음"); } // (11)
            if (departed && depart < 80f)
            {
                depart += v * dt;
                if (departSig && !B.LeftSignal) { departSig = false; if (depart < 5f) m.Penalize(5, "차로에 들어가기 전에 출발 신호를 끔"); } // (12)
                if (departSig && depart > 45f) { departSig = false; if (toTurn > 60f && NextSame(-1) > 110f) m.Penalize(5, "출발이 끝났는데도 방향지시등을 계속 켜 둠"); } // (13)
            }
            if (departed && !endStopped && !B.EngineOn) { offEngT += dt; if (offEngT > 10f && !engDone) { engDone = true; m.Penalize(7, "시동이 꺼진 뒤 10초 안에 다시 걸지 못함"); } } else { offEngT = 0f; engDone = false; } // (6)

            // ── 정지 중 ──
            if (v < 0.1f && departed && !endStopped)
            {
                gearT = (auto ? B.AutoSlot == 3 || B.AutoSlot == 1 : B.Gear != 0) ? gearT + dt : 0f; if (gearT > 10f && !gearDone) { gearDone = true; m.Penalize(5, "정지 중 기어 미중립 (10초 이상 정지)"); } // (4)
                noBrakeT = B.BrakePedal < 0.05f && !B.ParkingBrake ? noBrakeT + dt : 0f; if (noBrakeT > 2f && Ready("nobrake", 25f)) m.Penalize(5, "정지 중 브레이크 페달을 밟지 않음"); // (20)
                if (toLine < 12f && lead > 12f && R.MayGo(L.Stop, toTurn < 25f ? TurnKind(s) : 0, out left)) // 갈 수 있는 신호인데 서 있음
                {
                    startT += dt; if (startT > 10f && !lateDone && Behind(R, c, fw, 18f)) { lateDone = true; m.Penalize(7, "진행 신호인데 출발하지 않아 뒤차를 방해함"); } // (7)
                    if (startT > 20f && !startDone) { startDone = true; m.Penalize(10, "20초 안에 출발하지 못함"); Unable(m); } // (5)
                }
                else startT = 0f;
                if (L != null && L.Junction && !red) { jamT += dt; if (jamT > 6f && Ready("jam", 40f)) m.Penalize(7, lead < 8f ? "꼬리 물기 (앞이 막힌 교차로에 들어가 멈춤)" : "교차로 안에서 정차"); } else jamT = 0f; // (41·42)
            }
            else if (departed) { gearT = noBrakeT = jamT = 0f; if (v > 0.5f) { startT = 0f; gearDone = startDone = lateDone = false; } }

            // ── 종료: 주차 브레이크, P(수동은 1단·후진), 시동 끄기 ──
            if (ending && rest < 45f && v < 0.05f) endStopped = true;
            if (endStopped && v > 1f) { endStopped = false; endT = 0f; }
            if (endStopped)
            {
                endT += dt; bool pb = B.ParkingBrake, gear = auto ? B.AutoSlot == 0 : B.Gear == 1 || B.Gear == -1, eng = !B.EngineOn;
                endSaid = true;
                if (pb && gear && eng || endT > 25f)
                {
                    if (!pb) m.Penalize(5, "종료 후 주차 브레이크 미작동"); if (!eng) m.Penalize(5, "종료 후 엔진을 끄지 않음"); if (!gear) m.Penalize(5, auto ? "종료 후 변속레버를 P에 두지 않음" : "종료 후 기어를 1단이나 후진에 두지 않음"); // (44·45·46)
                    ForceEnd = true; if (m.Running) { m.Say("road_end", true); m.FinishCourse(); }
                }
            }
        }

        int TurnKind(float s) { foreach (var e in guide.Plan.Events) if (RoadPlan.IsTurn(e.Kind) && e.S > s - 5f) return e.Kind == 2 ? 0 : e.Kind; return 0; }

        // ───────────────────── 교차로: 신호, 정지선, 서행 ─────────────────────
        void Junction(ExamManager m, RoadCourse R, BusController B, Lane F, float v, float kmh, float dt)
        {
            float left;
            // 정지선 앞 12 m 안에서 멈춘 적이 있는지(적색에 우회전할 때 본다)
            if (F != null && !F.Junction && F.Stop >= 0) { float o, u = F.Project(B.FrontBumper, out o); if (F.Length - u >= 12f) stopLineT = 0f; else if (v < 0.3f) stopLineT += dt; }
            if (F != null && prevFront != null && F != prevFront && F.Junction && !prevFront.Junction)
            {
                float po, pu = prevFront.Project(B.FrontBumper, out po); int plan = TurnNear(guide.S, 25f);
                if (prevFront.Stop >= 0 && prevFront.Length - pu < 6f)
                {
                    int kind = plan; foreach (var k in prevFront.Next) if (k.To == F.Id) kind = k.Kind;
                    if (!R.MayGo(prevFront.Stop, kind, out left) && (plan == kind || !R.MayGo(prevFront.Stop, plan, out left)))
                    {
                        if (kind != 2) { red = true; redPen = false; redGone = 0f; }
                        else if (stopLineT < 0.4f) m.Disqualify("신호 위반 (적색 신호에 일시정지하지 않고 우회전)");
                    }
                }
                stopLineT = 0f;
                inCross = true; turnJudged = false; turnH = B.Heading; turnGone = 0f; turnSig = sigDir; turnDist = sigDist;
            }
            if (F != null) prevFront = F;
            // 적색에 정지선을 넘음: 4 m 안에서 멈추면 정지선 침범 (43), 더 가면 신호 위반으로 실격
            if (red)
            {
                redGone += Mathf.Max(0f, B.Speed) * dt;
                if (redGone > 4f) { red = false; m.Disqualify("신호 위반 (적색 신호에 정지선을 넘어 교차로 진입)"); }
                else if (v < 0.1f)
                {
                    if (!redPen) { redPen = true; m.Penalize(10, "정지선 침범 (정지선을 넘어 멈춤)"); }
                    if (curLane != null && curLane.Stop >= 0 && R.MayGo(curLane.Stop, TurnKind(guide.S), out left)) red = false;
                }
            }
            // 좌·우회전 때 서행 (37)
            outDist += v * dt; if (F != null && F.Junction && F.Turn != 0) outDist = 0f;
            if (!inCross) return; turnGone += v * dt; float deg = Mathf.DeltaAngle(turnH * Mathf.Rad2Deg, B.Heading * Mathf.Rad2Deg); int near = TurnNear(guide.S, 60f);
            if (!turnJudged && Mathf.Abs(deg) > 25f && (near != 0 || F != null && F.Junction && F.Turn != 0)) // 실제로 25도 넘게 돌았을 때 들어올 때의 방향지시등을 본다
            {
                turnJudged = true; int dir = deg > 0f ? 1 : -1; string what = dir > 0 ? "우회전" : near == 3 ? "유턴" : "좌회전";
                if (turnSig != dir) { if (Ready("sig", 4f)) m.Penalize(7, what + " 때 방향지시등을 켜지 않음"); } else if (turnDist < 30f && guide.S > 120f /* D코스 첫 좌회전은 정문에서 너무 가까워 30 m 를 채울 수 없다 */ && Ready("sig30", 4f)) m.Penalize(7, what + " 30m 앞에서부터 방향지시등을 켜지 않음");
            }
            if (turnJudged) { outDist = 0f; if (kmh > SlowTurn + 2f && Mathf.Abs(B.YawRate) > 0.14f && F != null && F.Junction && Ready("slow", 15f)) m.Penalize(10, $"서행 위반 (교차로에서 돌 때 시속 {SlowTurn:0}km 초과)"); }
            if (F != null && !F.Junction && L0(R, B) || turnGone > 110f) inCross = false;
        }

        static bool L0(RoadCourse R, BusController B) { float u, o; var l = R.Find(B.BodyCenter, Geo.Fwd(B.Heading), 2f, R.Low, out u, out o); return l != null && !l.Junction; }
        /// <summary>가까운 곳에 예정된 회전(없으면 0).</summary>
        int TurnNear(float s, float max) { foreach (var e in guide.Plan.Events) if (RoadPlan.IsTurn(e.Kind) && e.S > s - max && e.S < s + 20f) return e.Kind; return 0; }

        // ───────────────────── 차로: 진로변경, 차로유지, 중앙선 ─────────────────────
        void LaneRules(ExamManager m, RoadCourse R, BusController B, Lane L, float u, float off, float v, float dt, bool ending)
        {
            int sd = B.LeftSignal ? -1 : B.RightSignal ? 1 : 0; if (sd != sigDir) { sigDir = sd; sigDist = 0f; } else sigDist += v * dt; sinceChange += v * dt;
            if (L != null && !L.Junction)
            {
                if (curLane != null && L != curLane)
                {
                    int dir = curLane.Junction ? 0 : L.Id == curLane.Left ? -1 : L.Id == curLane.Right ? 1 : 0;
                    if (curLane.Junction && fromLane != null && curLane.Turn == 0) // 교차로 안에서 차로를 바꿔 나옴
                    {
                        bool ok = false, side = false; foreach (var k in fromLane.Next) foreach (var q in R.Lanes[k.To].Next) { if (q.To == L.Id) ok = true; if (k.Kind == 0 && (L.Left == q.To || L.Right == q.To)) side = true; }
                        if (!ok && side && Mathf.Abs(guide.Side - inSide) > 2.3f && Ready("ban", 8f)) m.Penalize(7, "교차로 안에서 진로변경 (금지 장소)"); // (35)
                    }
                    if (dir != 0 && !inCross && outDist > 22f && Ready("chg", 1f)) // 교차로를 막 돌아 나온 때는 차로를 고르는 중이다
                    {
                        Signal(m, dir, "진로변경"); // (30·31)
                        if (L.Stop >= 0 && L.Length - u - B.Spec.Length * 0.5f < 38f && !Planned(dir, 20f, 1) && Ready("ban", 8f)) m.Penalize(7, "정지선 앞 실선 구간에서 진로변경 (금지 장소)"); // (35)
                        if (dir == lastChange && sinceChange < 45f && !Planned(dir, 60f, 2)) m.Penalize(7, "진로변경 과다 (차로 2개를 연속으로 변경)"); // (34)
                        if (RearDanger(R, B, L)) m.Penalize(7, "진로변경 미숙 (옆 차로 뒤차 바로 앞으로 들어감)"); // (36)
                        lastChange = dir; sinceChange = 0f; inChange = sd == dir; settled = false; changeDir = dir; afterChange = 0f;
                    }
                }
                if (curLane != null && curLane.Junction && curLane.Turn != 0 && sd != 0) { changeDir = sd; afterChange = -25f; settled = true; inChange = false; } // 회전 뒤에는 조금 더 봐준다
                curLane = fromLane = L; inSide = guide.Side;
            }
            else if (L != null) curLane = L;

            if (changeDir != 0)
            {
                if (!settled && Mathf.Abs(off) < 0.6f) settled = true;
                if (sd != changeDir) { if (inChange && !settled && Mathf.Abs(off) > 0.8f && Ready("keep", 5f)) m.Penalize(7, "진로변경이 끝나기 전에 방향지시등을 끔"); changeDir = 0; inChange = false; } // (32)
                else if (settled)
                {
                    afterChange += v * dt;
                    if (NextSame(changeDir) < 130f) { changeDir = 0; inChange = false; } // 곧 같은 쪽으로 또 켜야 한다
                    else if (afterChange > 12f) { changeDir = 0; inChange = false; if (Ready("cancel", 5f)) m.Penalize(7, "진로변경·회전이 끝난 뒤에도 방향지시등을 끄지 않음"); } // (33)
                }
            }

            // 차로유지 미숙 (28): 신호 없이 차체가 옆 차로로 0.25 m 넘게 들어간 채 달림
            bool leak = false;
            if (L != null && !L.Junction && v > 3f && changeDir == 0 && sd == 0 && sinceChange > 40f && !ending)
            {
                int nb = off > 0f ? L.Right : L.Left; if (nb >= 0) { float o; R.Lanes[nb].Project(B.BodyCenter, out o); float w = Mathf.Abs(o) + Mathf.Abs(off); if (w > 2.4f && w < 4.5f && Mathf.Abs(off) + B.Spec.Width * 0.5f > w * 0.5f + 0.25f) leak = true; }
            }
            laneT = leak ? laneT + dt : 0f; if (laneT > 1.5f && Ready("keeplane", 15f)) m.Penalize(5, "차로유지 미숙 (차체가 옆 차로를 침범한 채 주행)");

            // 중앙선 침범: 바퀴가 반대 방향 차로 위에 0.7초 넘게
            bool over = false; Vector2 fw = Geo.Fwd(B.Heading);
            if (v > 1f) for (int w = 0; w < 4 && !over; w++)
            {
                Vector2 p = B.WheelPos(w); float a, b; Lane o = R.Find(p, -fw, 1.3f, R.Low, out a, out b);
                if (o != null && !o.Junction && R.Find(p, fw, 1.7f, R.Low, out a, out b) == null) over = true;
            }
            centerT = over ? centerT + dt : 0f; if (centerT > 0.7f && Ready("center", 10f)) m.Disqualify("중앙선 침범 (도로 중앙에서 오른쪽 부분 통행 위반)");
        }

        /// <summary>시험 경로가 이 근처에서 같은 쪽으로 차로를 n번 이상 옮기게 되어 있는지.</summary>
        bool Planned(int dir, float near, int n) { int k = 0; foreach (var e in guide.Plan.Events) if (e.Kind == (dir > 0 ? 6 : 5) && Mathf.Abs(e.S - guide.S) < near) k++; return k >= n; }

        /// <summary>바로 다음에 신호를 켤 곳이 같은 쪽이면 거기까지의 거리.</summary>
        float NextSame(int dir)
        {
            foreach (var e in guide.Plan.Events) { if (e.S < guide.S + 3f || e.Kind == 4) continue; return (e.Kind == 2 || e.Kind == 6 ? 1 : -1) == dir ? e.S - guide.S : 999f; }
            return dir > 0 ? guide.Plan.End - guide.S : 999f;
        }

        /// <summary>옆 차로로 들어갈 때 뒤차가 급히 줄여야 하는 거리인지.</summary>
        static bool RearDanger(RoadCourse R, BusController B, Lane L)
        {
            Vector2 fw = Geo.Fwd(B.Heading), tail = B.RearBumper;
            foreach (var o in R.Movers)
            {
                if (o.Low != R.Low || Vector2.Dot(o.F, fw) < 0.7f) continue; float a = Vector2.Dot(tail - o.C, fw) - o.Half; if (a < -B.Spec.Length || a > 40f) continue;
                float w; L.Project(o.C, out w); if (Mathf.Abs(w) > 1.3f) continue; float dv = o.V - Mathf.Max(0f, B.Speed); if (a < 2f || dv > 0.5f && a / dv < 2f) return true;
            }
            return false;
        }

        /// <summary>1미터 간격 미유지 (24): 서 있거나 마주 오는 차 옆을 지날 때, 내 차가 그쪽으로 치우쳐 1 m 안으로 붙음.</summary>
        void Gap(ExamManager m, RoadCourse R, BusController B, Vector2 c, Vector2 fw, float v, float off)
        {
            if (v < 3f || Mathf.Abs(off) < 0.3f) return; Vector2 rt = Geo.Right(B.Heading);
            foreach (var o in R.Movers)
            {
                float al = Vector2.Dot(o.F, fw); if (o.Low != R.Low || o.V > 0.5f && al > 0f || Mathf.Abs(al) < 0.9f) continue; Vector2 d = o.C - c; float s = Vector2.Dot(d, rt);
                if (Mathf.Abs(Vector2.Dot(d, fw)) > B.Spec.Length * 0.5f + o.Half || s * off <= 0f) continue; float g = Mathf.Abs(s) - B.Spec.Width * 0.5f - 0.92f;
                if (g < 0.9f && g > -0.5f && Ready("gap", 20f)) m.Penalize(7, "옆 차와 1미터 간격을 유지하지 않음");
            }
        }

        static float Lead(RoadCourse R, Vector2 c, Vector2 fw, float len)
        {
            float best = 999f; foreach (var o in R.Movers) { if (o.Low != R.Low) continue; Vector2 d = o.C - c; float a = Vector2.Dot(d, fw) - len * 0.5f - o.Half; if (a > -1f && a < best && Mathf.Abs(Geo.Cross(fw, d)) < 1.6f) best = a; }
            return best;
        }
        static bool Behind(RoadCourse R, Vector2 c, Vector2 fw, float max) { foreach (var o in R.Movers) { if (o.Low != R.Low) continue; Vector2 d = o.C - c; float a = -Vector2.Dot(d, fw); if (a > 2f && a < max && Mathf.Abs(Geo.Cross(fw, d)) < 1.6f) return true; } return false; }

        /// <summary>진로변경·회전 때 방향지시등: 켜지 않았으면 (30), 30 m 전부터 켜지 않았으면 (31).</summary>
        void Signal(ExamManager m, int dir, string what)
        {
            int sd = m.Bus.LeftSignal ? -1 : m.Bus.RightSignal ? 1 : 0;
            if (sd != dir) { if (Ready("sig", 4f)) m.Penalize(7, what + " 때 방향지시등을 켜지 않음"); }
            else if (sigDist < 30f && outDist > 60f && !Planned(dir, 60f, 2) && Ready("sig30", 4f)) m.Penalize(7, what + " 30m 앞에서부터 방향지시등을 켜지 않음");
        }
    }
}
