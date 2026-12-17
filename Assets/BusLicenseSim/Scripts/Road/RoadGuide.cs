using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>시험 경로에서 안내하고 채점할 곳: 회전, 차로변경, 지하차도, 지시속도 구간. 차로 자료에서 한 번만 뽑는다.</summary>
    public class RoadPlan
    {
        public struct Ev { public float S; public int Kind; } // 1 좌회전, 2 우회전, 3 유턴, 4 지하차도, 5 왼쪽 차로로, 6 오른쪽 차로로
        public readonly List<Ev> Events = new List<Ev>();
        public float FastA = -1f, FastB = -1f, End; // 지시속도 구간(별표 25: 400 m, 시속 40 km 이상으로 달릴 수 있는 도로)
        static readonly Dictionary<string, RoadPlan> done = new Dictionary<string, RoadPlan>();
        public static RoadPlan For(RoadCourse R) { RoadPlan p; if (!done.TryGetValue(R.CourseName, out p)) done[R.CourseName] = p = new RoadPlan(R); return p; }
        public static bool IsTurn(int k) { return k >= 1 && k <= 3; }

        RoadPlan(RoadCourse R)
        {
            const float st = 2f; int n = (int)(R.RouteLength / st); End = R.RouteLength; var ls = new Lane[n];
            for (int i = 0; i < n; i++) { Vector2 p, d; float dz = R.RouteAt(i * st, out p, out d), u, o; ls[i] = R.Find(p, d, 2.2f, dz < -1.5f, out u, out o); }
            // 회전: 앞뒤 12 m 방향이 35도 넘게 달라지고, 합쳐서 45도 넘게 도는 교차로
            for (int i = 1; i < n; i++)
            {
                if (Mathf.Abs(Bend(R, i * st)) < 35f) continue; int j = i; float sum = 0f; Vector2 p, q, d1;
                while (j < n && Mathf.Abs(Bend(R, j * st)) >= 20f) j++;
                R.RouteAt(i * st - 14f, out p, out q); for (float s = i * st - 14f; s <= j * st + 14f; s += 1f) { R.RouteAt(s, out p, out d1); sum += Vector2.SignedAngle(q, d1); q = d1; }
                int first = -1; for (int k = Mathf.Max(1, i - 12); k < Mathf.Min(n, j + 8) && first < 0; k++) if (ls[k] != null && ls[k].Junction) first = k;
                if (Mathf.Abs(sum) > 45f && first >= 0) Events.Add(new Ev { S = first * st, Kind = Mathf.Abs(sum) > 140f ? 3 : sum > 0f ? 1 : 2 });
                i = j + 5;
            }
            // 완만하게 도는 교차로: 지나는 연결 길이 거의 다 좌·우회전 길이고 30도 넘게 꺾이는 곳
            for (int i = 1, a = -1; i < n; i++)
            {
                if (ls[i] != null && ls[i].Junction) { if (a < 0) a = i; continue; } if (a < 0 || ls[i] == null && i < a + 3) continue;
                var c = new int[5]; for (int k = a; k < i; k++) if (ls[k] != null && ls[k].Junction) c[Mathf.Clamp(ls[k].Turn, 0, 4)]++; Vector2 p, d0, d1; R.RouteAt(a * st - 6f, out p, out d0); R.RouteAt(i * st + 6f, out p, out d1); float g = Vector2.SignedAngle(d0, d1), s0 = a * st;
                int t = g > 30f && c[1] > c[0] ? 1 : g < -30f && c[2] > c[0] ? 2 : 0; a = -1; if (t == 0) continue; bool has = false; foreach (var e in Events) if (Mathf.Abs(e.S - s0) < 45f) has = true; if (!has) Events.Add(new Ev { S = s0, Kind = t });
            }
            for (int i = 1; i < R.Route.Length; i++) if (R.RouteDz[i] < -0.5f) { Events.Add(new Ev { S = R.RouteS[i], Kind = 4 }); break; }
            // 차로변경: 같은 길에서 옆 차로로 옮겨 가는 곳
            Lane cur = null;
            for (int i = 0; i < n; i++)
            {
                var l = ls[i]; if (l == null) continue; if (l.Junction) { cur = null; continue; }
                if (cur != null && l != cur && (l.Id == cur.Left || l.Id == cur.Right)) Events.Add(new Ev { S = i * st, Kind = l.Id == cur.Left ? 5 : 6 });
                cur = l;
            }
            Events.Sort((x, y) => x.S.CompareTo(y.S));
            // 지시속도 구간: 제한 50 이상인 길에서 400 m. 교차로와 회전이 가장 적은 곳을 고른다
            float best = 1e9f; int len = (int)(400f / st);
            for (int a = (int)(250f / st); a + len < n - 100; a += 10)
            {
                float c = 0f; Lane pr = null;
                for (int i = a; i <= a + len; i++) { var l = ls[i]; if (l == null) c += 3f; else { if (!l.Junction && l.Limit < 50f) c += 5f; if (l.Junction && (pr == null || !pr.Junction)) c += 70f; } pr = l; }
                foreach (var e in Events) { if (IsTurn(e.Kind) && e.S > a * st - 60f && e.S < (a + len) * st + 80f) c += 900f; if (e.Kind > 4 && e.S > a * st && e.S < (a + len) * st) c += 40f; }
                if (c < best) { best = c; FastA = a * st; FastB = FastA + 400f; }
            }
            if (best > 500f) FastA = FastB = -1f;
        }
        static float Bend(RoadCourse R, float s) { Vector2 p, a, b; R.RouteAt(s - 12f, out p, out a); R.RouteAt(s + 12f, out p, out b); return Vector2.SignedAngle(a, b); }
    }

    /// <summary>경로에서 내 차가 어디쯤인지 찾고 길 안내 음성을 낸다. 시험·연습·자유 주행이 함께 쓴다.</summary>
    public class RoadGuide
    {
        public float S, MaxS, Off, Side; /* 경로에서 옆으로 벗어난 거리(오른쪽 +) */ public RoadPlan Plan; public string Text = "";
        int ri = 1, next, stage; float clock, lastSay; bool begun, fastA, fastB, arrive;
        public void Reset() { S = MaxS = Off = Side = 0f; ri = 1; next = stage = 0; clock = 0f; lastSay = -9f; begun = fastA = fastB = arrive = false; Text = ""; }

        static readonly string[] Soon = { "", "road_left", "road_right", "road_uturn", "road_tunnel", "road_lane_l", "road_lane_r" }, Now = { "", "road_left_now", "road_right_now", "road_uturn_now", "", "", "" };
        static readonly string[] Words = { "", "좌회전", "우회전", "유턴", "지하차도 진입", "왼쪽 차로로 변경", "오른쪽 차로로 변경" };
        void Say(ExamManager m, string k, bool beep) { m.Say(k, false, beep); lastSay = clock; }

        void Track(RoadCourse R, Vector2 c)
        {
            float bd = 1e9f; int bi = ri; Vector2 q;
            for (int i = Mathf.Max(1, ri - 10); i < Mathf.Min(R.Route.Length, ri + 80); i++) { float d = Geo.DistToSegment(c, R.Route[i - 1], R.Route[i], out q); if (d < bd) { bd = d; bi = i; } }
            if (bd > 60f) for (int i = 1; i < R.Route.Length; i++) { float d = Geo.DistToSegment(c, R.Route[i - 1], R.Route[i], out q); if (d < bd) { bd = d; bi = i; } }
            ri = bi; S = R.RouteS[ri]; MaxS = Mathf.Max(MaxS, S); Off = bd; Vector2 a = R.Route[ri - 1], b = R.Route[ri]; Side = -Geo.Cross((b - a).normalized, c - a);
        }

        public void Tick(ExamManager m, float dt)
        {
            var R = (RoadCourse)m.C; clock += dt; Plan = RoadPlan.For(R); Track(R, m.Bus.BodyCenter); var ev = Plan.Events; float v = Mathf.Abs(m.Bus.Speed);
            while (next < ev.Count && ev[next].S < S - 3f) { stage = RoadPlan.IsTurn(ev[next].Kind) ? -1 : 0; next++; }
            float d = next < ev.Count ? ev[next].S - S : 1e9f, rest = R.RouteLength - S; bool ending = MaxS > R.RouteLength * 0.5f;
            Text = rest < 130f && ending ? $"도착 지점까지 {Mathf.Max(0f, rest):0} m" : d < 400f ? $"{Mathf.Max(0f, Mathf.Round(d / 10f) * 10f):0} m 앞 {Words[ev[next].Kind]}" : "계속 직진";
            if (!begun) { if (clock < 0.3f) return; begun = true; if (d > 180f) { Say(m, "road_straight", true); return; } }
            if (stage == -1 && S > ev[next - 1].S + 35f) { stage = 0; if (d > 220f && rest > 200f) { Say(m, "road_straight", false); return; } }
            if (next < ev.Count)
            {
                int k = ev[next].Kind; float lead = k == 4 ? 200f : k > 4 ? 110f : Mathf.Clamp(v * 11f, 100f, 170f);
                if (stage <= 0 && d < lead && k > 4 && next > 0 && ev[next - 1].Kind == k && d > 12f && ev[next].S - ev[next - 1].S < 60f) { if (ev[next].S - ev[next - 1].S < 25f) stage = 1; d = lead; } // 연달아 두 번째 차로변경은 첫 번째를 지난 뒤에 안내한다
                if (stage <= 0 && d < lead) { if (d > 22f || !RoadPlan.IsTurn(k)) { stage = 1; Say(m, Soon[k], true); } else { stage = 2; Say(m, Now[k], true); } }
                else if (stage == 1 && Now[k] != "" && d < 40f && clock - lastSay > 4f) { stage = 2; Say(m, Now[k], false); }
            }
            if (Plan.FastA > 0f && !fastA && S > Plan.FastA - 40f && S < Plan.FastA + 60f) { fastA = true; Say(m, "road_fast", true); }
            if (fastA && !fastB && S > Plan.FastB) { fastB = true; Say(m, "road_fast_end", true); }
            if (!arrive && rest < 120f && ending) { arrive = true; Say(m, "road_arrive", true); }
        }
    }

    /// <summary>자유 주행: 채점하지 않고 길 안내만 한다.</summary>
    public class RoadFree : EmergencyTask
    {
        readonly RoadGuide guide = new RoadGuide();
        public override void Reset() { base.Reset(); guide.Reset(); }
        public override void Tick(ExamManager m, float dt) { if (dt > 0f) guide.Tick(m, dt); }
        public override string Status(ExamManager m) { return guide.Text; }
    }
}
