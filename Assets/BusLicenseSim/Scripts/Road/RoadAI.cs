using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 도로주행 코스의 다른 차들. 차로 그래프를 따라 달리며 앞차 간격(IDM), 신호, 교차로 양보, 깜빡이를 켠 뒤의 차로 변경을 한다.
    /// 차마다 성격(양보하는 정도, 앞차와의 간격, 원하는 속도)이 달라서, 내 차가 깜빡이를 켜면 비켜 주는 차도 있고 붙어서 막는 차도 있다.
    /// 내 차 둘레 약 400 m 안에서만 만들고, 멀어지면 없앤다.
    /// </summary>
    public class RoadAI : MonoBehaviour
    {
        public delegate Transform CarMaker(Color c, int kind, List<Renderer> lights);
        public RoadCourse R; public System.Func<BusController> Player; public CarMaker Make;
        public static readonly string[] DensityNames = { "없음", "적게", "보통", "많이" }, MannerNames = { "잘 비켜 줌", "보통", "잘 안 비켜 줌" };
        static readonly int[] Counts = { 0, 22, 45, 75 };
        static readonly float[] CarLen = { 4.6f, 4.5f, 3.7f };
        static readonly Color[] Paint = { new Color(0.88f, 0.88f, 0.87f), new Color(0.05f, 0.05f, 0.055f), new Color(0.46f, 0.48f, 0.50f), new Color(0.92f, 0.92f, 0.90f), new Color(0.10f, 0.16f, 0.30f), new Color(0.24f, 0.25f, 0.27f), new Color(0.62f, 0.63f, 0.64f), new Color(0.38f, 0.07f, 0.06f), new Color(0.80f, 0.80f, 0.78f) };

        class Car
        {
            public Transform T; public Renderer[] Lit; public int Kind; public float Len; public Transform[] Wheels; public float WheelR = 0.32f, Spin;
            public Lane L; public float U, V, Want, Polite, Headway; public bool HasLink; public Lane.Link Link;
            public Lane To; public float ToU, Change; public int Blink; public float BlinkT, Wait, Acc, CoolDown;
            public int Decided; // 내 차의 끼어들기: 0 아직, 1 비켜 줌, -1 막음
            public Vector2 Pos, Fwd; public bool Low;
        }
        readonly List<Car> cars = new List<Car>(); readonly Stack<Car> pool = new Stack<Car>();
        readonly Dictionary<int, List<KeyValuePair<Car, float>>> onLane = new Dictionary<int, List<KeyValuePair<Car, float>>>();
        readonly System.Random rnd = new System.Random(17); float R01() { return (float)rnd.NextDouble(); }
        static Material litOn, amberOn, off;

        /// <summary>점검용: 지금 있는 차 수.</summary>
        public int Count { get { return cars.Count; } }
        public int Yields, Blocks, Removed;
        /// <summary>점검용: 차 수, 평균 속도, 같은 높이에서 가장 가까운 두 차의 거리, 3 m 안에 붙은 쌍 수, 멈춘 차 수.</summary>
        public string Stats()
        {
            float sum = 0f, minD = 999f; int close = 0, stopped = 0, longWait = 0; foreach (var c in cars) if (c.Wait > 30f) longWait++;
            for (int i = 0; i < cars.Count; i++) { sum += cars[i].V; if (cars[i].V < 0.2f) stopped++; for (int j = i + 1; j < cars.Count; j++) { if (cars[i].Low != cars[j].Low) continue; float d = (cars[i].Pos - cars[j].Pos).magnitude; if (d < minD) minD = d; if (d < 3f) close++; } }
            return $"cars {cars.Count} avg {(cars.Count > 0 ? sum / cars.Count * 3.6f : 0f):0}km/h stopped {stopped} nearest {minD:0.0}m close<3m {close} yields {Yields} blocks {Blocks} removed {Removed} waited>30s {longWait}";
        }

        void Update()
        {
            var bus = Player(); float dt = Mathf.Min(Time.deltaTime, 0.05f);
            int want = Counts[Mathf.Clamp(Options.Traffic, 0, 3)];
            if (bus == null || want == 0) { while (cars.Count > 0) Recycle(cars.Count - 1); R.Movers.Clear(); return; }
            Step(bus, dt, want);
        }

        /// <summary>한 번 진행(점검에서 직접 부른다).</summary>
        public void Step(BusController bus, float dt, int want)
        {
            for (int k = 0; k < 3 && cars.Count < want; k++) TrySpawn(bus);
            Index();
            Vector2 pc = bus.BodyCenter, pf = Geo.Fwd(bus.Heading); float pu, po; Lane pl = R.Find(pc, pf, 2.6f, R.Low, out pu, out po);
            int pSig = bus.LeftSignal ? -1 : bus.RightSignal ? 1 : 0; Lane pTarget = pl == null || pSig == 0 ? null : pSig < 0 ? (pl.Left >= 0 ? R.Lanes[pl.Left] : null) : (pl.Right >= 0 ? R.Lanes[pl.Right] : null);
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var c = cars[i]; if ((c.Pos - pc).sqrMagnitude > 460f * 460f) { Recycle(i); continue; }
                if (!Drive(c, dt, bus, pc, pTarget, pl, pu)) { Recycle(i); Removed++; }
            }
            R.Movers.Clear(); foreach (var c in cars) R.Movers.Add(new RoadCourse.Mover { C = c.Pos, F = c.Fwd, Low = c.Low, Half = c.Len * 0.5f });
        }

        // ───────────────────── 만들기와 없애기 ─────────────────────
        void TrySpawn(BusController bus)
        {
            var l = R.Lanes[rnd.Next(R.Lanes.Length)]; if (l.Junction || l.Length < 40f || l.Next.Length == 0) return;
            float u = 10f + R01() * (l.Length - 20f); Vector2 d; float dz; Vector2 p = l.At(u, out d, out dz); float dist = (p - bus.Pos).magnitude;
            if (dist > 400f || dist < 60f) return; if (dist < 150f && Vector2.Dot(p - bus.Pos, Geo.Fwd(bus.Heading)) > -30f) return; // 가까운 곳은 내 차 뒤쪽(안 보이는 곳)에만 만든다
            if (onLane.ContainsKey(l.Id)) foreach (var o in onLane[l.Id]) if (Mathf.Abs(o.Value - u) < 30f) return;
            foreach (var o in cars) if ((o.Pos - p).sqrMagnitude < 400f) return;
            var c = pool.Count > 0 ? pool.Pop() : null; int kind = TrafficCars.Pick(rnd);
            if (c == null || c.Kind != kind)
            {
                if (c != null) Destroy(c.T.gameObject); var lights = new List<Renderer>(); var wl = new List<Transform>(); float wr; Color col = TrafficCars.Color(kind, Paint[rnd.Next(Paint.Length)], rnd);
                c = new Car { Kind = kind, Len = TrafficCars.Length[kind] }; c.T = TrafficCars.Make(transform, col, kind, lights, wl, out wr); c.WheelR = wr;
                if (c.T == null) { int k = Mathf.Min(kind, 2); lights.Clear(); c.Len = CarLen[k]; c.T = Make(col, k, lights); } // 모델이 없으면 예전 모양
                c.Lit = lights.ToArray(); c.Wheels = wl.ToArray();
            }
            c.T.gameObject.SetActive(true);
            float manner = Options.Manners; // 0 잘 비켜 줌 … 2 잘 안 비켜 줌
            c.L = l; c.U = u; c.Want = l.Limit / 3.6f * (0.85f + R01() * 0.3f); c.V = c.Want * 0.8f; c.Polite = Mathf.Clamp01(R01() * 0.8f + 0.55f - manner * 0.35f);
            c.Headway = Mathf.Lerp(0.9f, 1.8f, c.Polite) * (0.85f + R01() * 0.3f); c.HasLink = false; c.To = null; c.Change = 0f; c.Blink = 0; c.Wait = 0f; c.Decided = 0; c.CoolDown = 5f;
            Place(c); cars.Add(c);
        }
        void Recycle(int i) { var c = cars[i]; cars.RemoveAt(i); c.T.gameObject.SetActive(false); pool.Push(c); }

        void Index()
        {
            foreach (var l in onLane.Values) l.Clear();
            foreach (var c in cars) { Add(c.L.Id, c, c.U); if (c.To != null) Add(c.To.Id, c, c.ToU); }
        }
        void Add(int id, Car c, float u) { List<KeyValuePair<Car, float>> l; if (!onLane.TryGetValue(id, out l)) onLane[id] = l = new List<KeyValuePair<Car, float>>(); l.Add(new KeyValuePair<Car, float>(c, u)); }

        // ───────────────────── 달리기 ─────────────────────
        /// <summary>lane 위 u 앞쪽에서 가장 가까운 차까지의 빈 거리와 그 차 속도. 차는 c 자신을 뺀다.</summary>
        float Ahead(Lane lane, float u, Car me, float limit, out float vl)
        {
            float best = limit; vl = 0f; List<KeyValuePair<Car, float>> l;
            if (onLane.TryGetValue(lane.Id, out l)) foreach (var o in l) { if (o.Key == me) continue; float g = o.Value - u - (o.Key.Len + me.Len) * 0.5f; if (o.Value > u && g < best) { best = g; vl = o.Key.V; } }
            return best;
        }

        bool Drive(Car c, float dt, BusController bus, Vector2 pc, Lane pTarget, Lane pl, float pu)
        {
            var L = c.L;
            if (!c.HasLink) PickLink(c);
            float end = c.HasLink ? c.Link.From * L.Step : L.Length; Lane next = c.HasLink ? R.Lanes[c.Link.To] : null; int kind = c.HasLink ? c.Link.Kind : 0;
            // 앞 간격
            float vl, gap = Ahead(L, c.U, c, 150f, out vl), v2;
            if (c.To != null) { float g2 = Ahead(c.To, c.ToU, c, 150f, out v2); if (g2 < gap) { gap = g2; vl = v2; } }
            if (next != null && end - c.U < 150f) { float g3 = end - c.U + Ahead(next, c.Link.At * next.Step - 0.01f, c, 150f, out v2); if (g3 < gap) { gap = g3; vl = v2; } }
            // 내 차
            float off, bu = L.Project(pc, out off), headway = c.Headway;
            if (Mathf.Abs(off) < 2.3f && bu > c.U && bu - c.U < 120f && !(Mathf.Abs(bus.transform.position.y - c.T.position.y) > 2.5f)) { float g = bu - c.U - (c.Len + bus.Spec.Length) * 0.5f; if (g < gap) { gap = g; vl = Mathf.Max(0f, bus.Speed); } }
            if (pTarget != null && pTarget.Id == L.Id && pl != null) // 내 차가 이 차로로 들어오려고 깜빡이를 켰다
            {
                float rel = bu - c.U;
                if (rel > -6f && rel < 45f)
                {
                    if (c.Decided == 0) { c.Decided = R01() < c.Polite * (rel > 12f ? 1.15f : 0.8f) ? 1 : -1; if (c.Decided > 0) Yields++; else Blocks++; }
                    if (c.Decided > 0) { float g = rel - c.Len - 7f; if (g < gap) { gap = Mathf.Max(0.5f, g); vl = Mathf.Max(0f, bus.Speed * 0.85f); } }
                    else headway = 0.6f; // 붙어서 틈을 주지 않는다
                }
            }
            else c.Decided = 0;
            float vmax = c.Want;
            // 신호와 정지선
            if (next != null && L.Stop >= 0 && !L.Junction)
            {
                float d = end - c.U - c.Len * 0.5f - 0.8f, left; bool go = R.MayGo(L.Stop, kind, out left);
                if (kind == 2 && !go) { go = true; if (d < 25f) vmax = Mathf.Min(vmax, d < 3f && c.Wait < 2f ? 0.5f : 4f); } // 적색 우회전: 멈칫한 뒤 천천히
                bool stop = !go || (left < RoadCourse.Amber + 0.2f && d > c.V * c.V / 6f + 2f);
                if (stop && d > -1.5f && d < gap) { gap = Mathf.Max(0.1f, d); vl = 0f; }
                if (stop && d < 3f && c.V < 0.3f) c.Wait += dt; else if (!stop) c.Wait = 0f;
            }
            else if (next != null && L.Stop == -2) { float d = end - c.U; if (d < 20f) vmax = Mathf.Min(vmax, 4f); }
            // 교차로 안에서 길이 겹치는 차가 있으면 기다린다
            if (next != null && next.Junction && end - c.U < 10f && c.Wait < 8f)
                foreach (int x in next.Cross) { List<KeyValuePair<Car, float>> l; if (onLane.TryGetValue(x, out l) && l.Count > 0) { float d = end - c.U - c.Len * 0.5f - 0.5f; if (d < gap) { gap = Mathf.Max(0.1f, d); vl = 0f; } c.Wait += dt * 0.5f; break; } }
            if (kind != 0 && end - c.U < 45f) vmax = Mathf.Min(vmax, kind == 3 ? 4f : kind == 1 ? 7.5f : 6f);
            if (L.Junction) vmax = Mathf.Min(vmax, L.Turn == 0 ? c.Want : L.Turn == 3 ? 4f : 7f);
            // IDM
            const float aMax = 1.7f, bComf = 2.4f, s0 = 2.2f; float dv = c.V - vl, ss = s0 + Mathf.Max(0f, c.V * headway + c.V * dv / (2f * Mathf.Sqrt(aMax * bComf)));
            float acc = aMax * (1f - Mathf.Pow(c.V / Mathf.Max(1f, vmax), 4f) - (ss / Mathf.Max(0.1f, gap)) * (ss / Mathf.Max(0.1f, gap)));
            c.Acc = Mathf.Clamp(acc, -8f, aMax); c.V = Mathf.Max(0f, c.V + c.Acc * dt); if (gap < 0.3f) c.V = 0f;
            float du = c.V * dt; c.U += du; if (c.To != null) c.ToU += du;
            // 차로 바꾸기
            if (c.To != null)
            {
                c.BlinkT += dt; if (c.BlinkT > 1.6f) c.Change += dt / 3.2f;
                if (c.Change >= 1f) { c.L = c.To; c.U = c.ToU; c.To = null; c.Change = 0f; c.Blink = 0; c.HasLink = false; c.CoolDown = 6f; }
                else if (c.ToU > c.To.Length - 2f) { c.To = null; c.Change = 0f; c.Blink = 0; }
            }
            else
            {
                c.CoolDown -= dt;
                if (c.CoolDown < 0f && !L.Junction && L.Stop < 0 || c.CoolDown < 0f && !L.Junction && end - c.U > 60f) TryChange(c, gap, vl, end, pl, pu);
            }
            // 다음 차로로
            if (c.To == null && c.U >= end)
            {
                if (next == null) return false;
                c.U = c.Link.At * next.Step + (c.U - end); c.L = next; c.HasLink = false;
            }
            Place(c); Lights(c);
            return true;
        }

        void PickLink(Car c)
        {
            var L = c.L; float tot = 0f; int pick = -1;
            for (int i = 0; i < L.Next.Length; i++)
            {
                var k = L.Next[i]; if (k.From * L.Step < c.U - 0.5f) continue; var n = R.Lanes[k.To];
                float w = (k.Kind == 0 ? 6f : k.Kind == 3 ? 0.3f : 1.5f) * (n.Next.Length == 0 && !n.Junction ? 0.05f : 1f); tot += w; if (R01() * tot < w) pick = i;
            }
            c.HasLink = pick >= 0; if (pick >= 0) c.Link = L.Next[pick];
        }

        void TryChange(Car c, float gap, float vl, float end, Lane pl, float pu)
        {
            var L = c.L; bool deadEnd = !c.HasLink && L.Length - c.U < 220f; bool slow = gap < 45f && vl < c.Want - 3f;
            if (!deadEnd && !(slow && R01() < 0.02f)) return;
            foreach (int side in R01() < 0.5f ? new[] { -1, 1 } : new[] { 1, -1 })
            {
                int id = side < 0 ? L.Left : L.Right; if (id < 0) continue; var n = R.Lanes[id]; float nu = c.U + L.U0 - n.U0; if (nu < 5f || nu > n.Length - 40f) continue;
                float v2, ahead = Ahead(n, nu, c, 200f, out v2); if (ahead < Mathf.Max(12f, c.V * 1.2f)) continue; if (!deadEnd && v2 < vl + 2f && ahead < 80f) continue;
                if (Behind(n, nu, c) < Mathf.Max(10f, c.V * 1.5f)) continue;
                if (pl != null && pl.Id == n.Id && Mathf.Abs(pu - nu) < 18f) continue; // 내 차 바로 옆으로는 들어오지 않는다
                c.To = n; c.ToU = nu; c.Change = 0f; c.Blink = side; c.BlinkT = 0f; return;
            }
        }
        float Behind(Lane lane, float u, Car me)
        {
            float best = 999f; List<KeyValuePair<Car, float>> l;
            if (onLane.TryGetValue(lane.Id, out l)) foreach (var o in l) { if (o.Key == me) continue; float g = u - o.Value - (o.Key.Len + me.Len) * 0.5f; if (o.Value <= u && g < best) best = g; }
            return best;
        }

        void Place(Car c)
        {
            Vector2 d; float dz; Vector2 p = c.L.At(c.U, out d, out dz);
            if (c.To != null && c.Change > 0f) { Vector2 d2; float z2; Vector2 q = c.To.At(c.ToU, out d2, out z2); float t = Mathf.SmoothStep(0f, 1f, c.Change); Vector2 side = q - p; p = Vector2.Lerp(p, q, t); dz = Mathf.Lerp(dz, z2, t); d = (d + side.normalized * Mathf.Sin(t * Mathf.PI) * 0.12f).normalized; }
            if (c.Wheels != null && c.Wheels.Length > 0) { float ds = Vector2.Dot(p - c.Pos, d); if (Mathf.Abs(ds) < 5f) { c.Spin = Mathf.Repeat(c.Spin + ds / c.WheelR * Mathf.Rad2Deg, 360f); var q = Quaternion.Euler(c.Spin, 0f, 0f); foreach (var w in c.Wheels) w.localRotation = q; } } // 달린 만큼 바퀴를 굴린다
            c.Pos = p; c.Fwd = d; c.Low = dz < -1.5f;
            c.T.position = Geo.To3(p, R.Ground(p) + dz); c.T.rotation = Quaternion.LookRotation(Geo.To3(d, 0f));
        }

        void Lights(Car c)
        {
            if (c.Lit == null || c.Lit.Length < 6) return;
            if (off == null) { off = MeshKit.Lit(new Color(0.25f, 0.05f, 0.04f), 0.8f); litOn = MeshKit.Unlit(new Color(1f, 0.08f, 0.05f)); amberOn = MeshKit.Unlit(new Color(1f, 0.55f, 0.05f)); }
            int sig = c.Blink != 0 ? c.Blink : c.HasLink && c.Link.Kind != 0 && c.L.Length - c.U < 40f ? (c.Link.Kind == 2 ? 1 : -1) : 0; bool on = (Time.time * 1.5f % 1f) < 0.55f;
            SetMat(c.Lit[0], sig < 0 && on ? amberOn : off); SetMat(c.Lit[1], sig < 0 && on ? amberOn : off); SetMat(c.Lit[2], sig > 0 && on ? amberOn : off); SetMat(c.Lit[3], sig > 0 && on ? amberOn : off);
            bool brake = c.Acc < -0.6f || c.V < 0.2f; SetMat(c.Lit[4], brake ? litOn : off); SetMat(c.Lit[5], brake ? litOn : off);
        }
        static void SetMat(Renderer r, Material m) { if (r.sharedMaterial != m) r.sharedMaterial = m; }
    }
}
