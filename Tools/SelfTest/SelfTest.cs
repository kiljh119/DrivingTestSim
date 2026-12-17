using System.Collections; using System.Collections.Generic; using System.IO; using UnityEngine; using BusSim;
/// <summary>스피커로 나가는 최종 소리를 그대로 모은다.</summary>
public class AudioTap : MonoBehaviour
{
    public readonly List<float> Buf = new List<float>(); public int Ch = 2;
    void OnAudioFilterRead(float[] d, int ch) { lock (Buf) { Ch = ch; Buf.AddRange(d); } }
    public float[] Take() { lock (Buf) { var a = Buf.ToArray(); Buf.Clear(); return a; } }
}
public class SelfTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Go() { var g = new GameObject("SelfTest"); DontDestroyOnLoad(g); g.AddComponent<SelfTest>(); }
    SimRoot R; BusController B; ExamManager X; CourseData C; string dir; StreamWriter log; const float DT = .01f;
    const float N = 0, E = Mathf.PI / 2, S = Mathf.PI, W = -Mathf.PI / 2;
    int emCount; string lastVoice = "";
    void L(string s) { log.WriteLine(s); log.Flush(); }
    void Bind() { B = R.Bus; X = R.Exam; C = R.Course; }
    void Switch(LicenseKind k) { R.SetLicense(k); Bind(); }
    IEnumerator Shot(string n, int frames = 4) { Hold(); for (int i = 0; i < frames; i++) yield return null; ScreenCapture.CaptureScreenshot(dir + "/" + n + ".png"); yield return null; yield return null; }
    IEnumerator Both(string n) { R.Rig.CurrentMode = CameraRig.Mode.Driver; yield return Shot(n + "_d"); R.Rig.CurrentMode = CameraRig.Mode.Chase; yield return new WaitForSeconds(.9f); yield return Shot(n + "_c"); R.Rig.CurrentMode = CameraRig.Mode.Driver; }
    float roadV = 12f; // 도로 자동 주행 시험 속도
    void Hold() { B.Speed = 0; B.BrakePedal = 1f; B.BrakeApplied = 1f; B.Throttle = 0; B.ClutchPedal = B.Spec.AutoTransmission ? 0 : 1; }
    void Wait(float sec) { for (float t = 0; t < sec; t += DT) { Hold(); B.Simulate(DT); X.Tick(DT); } }
    float Step(float steer, float v)
    {
        if (B.Spec.AutoTransmission) { B.AutoSlot = v < 0 ? 1 : 3; B.ClutchPedal = 0; B.Throttle = 0; }
        else B.ClutchPedal = 1;
        B.BrakePedal = 0f; B.BrakeApplied = 0f;
        B.SteerWheelDeg = steer * B.Spec.SteeringLock; B.Speed = v; B.ParkingBrake = false; var p = B.Pos; bool was = X.Failed; B.Simulate(DT); X.Tick(DT); if (X.Failed && !was) L($"  FAILED AT {B.Pos} h {B.Heading * 57.3f:0} front {B.FrontBumper} wheels {B.WheelPos(0)} {B.WheelPos(1)} {B.WheelPos(2)} {B.WheelPos(3)}");
        if (C.Emergency.SirenOn) { emCount++; L($"  siren at {B.Pos}"); Wait(1f); B.Hazard = true; Wait(4f); B.Hazard = false; }
        return (B.Pos - p).magnitude;
    }
    bool Follow(float x, float y, float h, System.Func<bool> stop, float v = 4f)
    {
        var f = new Frame(new Vector2(x, y), h); int g = 0;
        while (!stop() && g++ < 20000)
        {
            float ld = B.Spec.Style == VehicleStyle.Bus ? 6f : 4.5f;
            Vector2 t = f.W(0, f.S(B.Pos) + ld) - B.Pos;
            float al = Mathf.DeltaAngle(B.Heading * Mathf.Rad2Deg, Mathf.Atan2(t.x, t.y) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            Step(Mathf.Clamp(Mathf.Atan(2 * B.Spec.Wheelbase * Mathf.Sin(al) / t.magnitude) * Mathf.Rad2Deg / B.Spec.MaxWheelAngle, -1, 1), v);
        }
        if (g >= 20000) L("  FOLLOW TIMEOUT"); return g < 20000;
    }
    float Fx => B.FrontBumper.x; float Fy => B.FrontBumper.y;

    // ---- hybrid A* ----
    struct Nd { public Vector2 p; public float h, g; public int par, st, dir; }
    static readonly float[] ST = { -1, -.7f, -.45f, -.2f, 0, .2f, .45f, .7f, 1 };
    static readonly float[] WX = new float[4], WZ = new float[4], HWd = new float[4];
    void Arc(ref Vector2 p, ref float h, float st, float d) { float k = Mathf.Tan(st * B.Spec.MaxWheelAngle * Mathf.Deg2Rad) / B.Spec.Wheelbase, dh = d * k; float c = Mathf.Abs(dh) < 1e-5f ? d : 2f * Mathf.Sin(dh / 2) / k; p += Geo.Fwd(h + dh / 2) * c; h += dh; }
    bool Free(Vector2 p, float h, float m)
    {
        Vector2 f = Geo.Fwd(h), r = Geo.Right(h);
        float curbPad = LicenseSpec.IsRegular(C.License) ? -0.04f : 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector2 w = p + r * WX[i] + f * WZ[i];
            if (!C.OnRoad(w, 0f)) return false;
            if (curbPad < 0f && (Geo.DistToPolyline(w, C.Pavement.Poly, true) < 0.05f)) return false;
            if (curbPad < 0f) foreach (var isl in C.Islands) if (Geo.InRect(isl.Bounds, w, 0.2f) && Geo.DistToPolyline(w, isl.Poly, true) < 0.05f) return false;
            foreach (var l in C.Lines) if (l.Kind != LineKind.Confirm && Geo.InRect(l.Bounds, w, 1f) && l.Dist(w) < (l.Kind == LineKind.Center && curbPad == 0f ? 0.13f : l.Width / 2 + HWd[i] + m)) return false; // 대형은 바퀴 중심이 중앙선을 넘지만 않으면 된다
        }
        var s = B.Spec;
        Vector2 bc = p + f * ((s.Wheelbase + s.FrontOverhang - s.RearOverhang) * 0.5f);
        Vector2 push; string hit;
        if (C.ResolveStructureCollision(bc, r, f, s.Width * 0.5f + 0.04f, s.Length * 0.5f + 0.04f, out push, out hit)) return false;
        return true;
    }
    bool Plan(string name, float gx, float gy, float gh, float tolLat = .25f, float tolLong = .6f, float tolDeg = 4, float m = .05f, float v = 2.5f, bool allowRev = false, float step = .5f)
    {
        var s = B.Spec; WX[0] = -s.FrontTrack / 2; WX[1] = s.FrontTrack / 2; WX[2] = -s.RearTrack / 2; WX[3] = s.RearTrack / 2; WZ[0] = WZ[1] = s.Wheelbase; WZ[2] = WZ[3] = 0; HWd[0] = HWd[1] = s.FrontTireHalf; HWd[2] = HWd[3] = s.RearTireHalf;
        var t0 = System.Diagnostics.Stopwatch.StartNew(); Vector2 gp = new Vector2(gx, gy); var gf = new Frame(gp, gh);
        var nodes = new List<Nd>(); var hk = new List<float>(); var hv = new List<int>(); var closed = new HashSet<long>();
        void Push(float k, int vv) { hk.Add(k); hv.Add(vv); int i = hk.Count - 1; while (i > 0) { int q = (i - 1) / 2; if (hk[q] <= hk[i]) break; (hk[q], hk[i]) = (hk[i], hk[q]); (hv[q], hv[i]) = (hv[i], hv[q]); i = q; } }
        int Pop() { int top = hv[0], n = hk.Count - 1; hk[0] = hk[n]; hv[0] = hv[n]; hk.RemoveAt(n); hv.RemoveAt(n); int i = 0; while (true) { int a = 2 * i + 1, b = a + 1, q = i; if (a < n && hk[a] < hk[q]) q = a; if (b < n && hk[b] < hk[q]) q = b; if (q == i) break; (hk[q], hk[i]) = (hk[i], hk[q]); (hv[q], hv[i]) = (hv[i], hv[q]); i = q; } return top; }
        float rTurn = s.Wheelbase / Mathf.Tan(s.MaxWheelAngle * Mathf.Deg2Rad);
        float Hh(Vector2 p, float h) => 1.3f * Mathf.Max((p - gp).magnitude, Mathf.Abs(Mathf.DeltaAngle(h * 57.2958f, gh * 57.2958f)) / 57.2958f * rTurn);
        nodes.Add(new Nd { p = B.Pos, h = B.Heading, par = -1, dir = 1, st = 4 }); Push(0, 0); int found = -1;
        if (!Free(B.Pos, B.Heading, m)) L($"  ({name}: start pose not free with margin)");
        while (hk.Count > 0 && nodes.Count < 4000000)
        {
            int i = Pop(); var n = nodes[i]; float hd = Mathf.Repeat(n.h * 57.2958f, 360f);
            long key = (long)Mathf.RoundToInt(n.p.x * 5) * 4000003L + (long)Mathf.RoundToInt(n.p.y * 5) * 1009L + Mathf.RoundToInt(hd / 4) % 90; key = key * 2 + (n.dir > 0 ? 1 : 0);
            bool goal = Mathf.Abs(gf.X(n.p)) <= tolLat && Mathf.Abs(gf.S(n.p)) <= tolLong && Mathf.Abs(Mathf.DeltaAngle(hd, gh * 57.2958f)) <= tolDeg;
            if (goal) { found = i; break; }
            if (!closed.Add(key)) continue;
            for (int d = 1; d >= (allowRev ? -1 : 1); d -= 2) for (int k = 0; k < ST.Length; k++)
            {
                Vector2 p = n.p; float h = n.h; bool ok = true;
                for (int q = 0; q < 2 && ok; q++) { Arc(ref p, ref h, ST[k], d * step / 2); ok = Free(p, h, m); }
                if (!ok) continue;
                float g = n.g + step * (d < 0 ? 1.3f : 1f) + Mathf.Abs(ST[k] - ST[n.st]) * .25f + Mathf.Abs(ST[k]) * .03f + (d != n.dir ? 3f : 0);
                nodes.Add(new Nd { p = p, h = h, g = g, par = i, st = k, dir = d }); Push(g + Hh(p, h), nodes.Count - 1);
            }
        }
        if (found < 0) { L($"PLAN {name}: NO PATH nodes {nodes.Count} {t0.ElapsedMilliseconds}ms from {B.Pos} {B.Heading * 57.3f:0}"); return false; }
        var path = new List<Nd>(); for (int i = found; nodes[i].par >= 0; i = nodes[i].par) path.Add(nodes[i]); path.Reverse();
        int sw = 0; for (int i = 1; i < path.Count; i++) if (path[i].dir != path[i - 1].dir) sw++;
        foreach (var n in path)
        {
            if (n.dir < 0 && B.Gear > 0) { Wait(.3f); B.ForceDriveGear(-1); } else if (n.dir > 0 && B.Gear < 0) { Wait(.3f); B.ForceDriveGear(1); }
            float go = 0; int gi = 0; while (go < step - 1e-4f && gi++ < 3000) go += Step(ST[n.st], n.dir * Mathf.Min(v, (step - go) / DT + .01f));
        }
        if (B.Gear < 0) { Wait(.3f); B.ForceDriveGear(1); }
        L($"PLAN {name}: ok len {path.Count * step:0.0}m dirchanges {sw} nodes {nodes.Count} {t0.ElapsedMilliseconds}ms end err {(B.Pos - nodes[found].p).magnitude * 100:0.0}cm score {X.Score} task {X.CurIndex + 1} t={X.TotalTime:0}");
        return true;
    }
    void Green(int axis) { int g = 0; while ((C.Signal.State(axis) != Signal.Green || C.Signal.Remaining(axis) < 8) && g++ < 2000) Wait(.05f); }
    void P(string w) { L($"{w}: pos {B.Pos} h {B.Heading * 57.3f:0} score {X.Score} task {X.CurIndex + 1} active {(X.Current != null && X.Current.Active)} running {X.Running} t={X.TotalTime:0}"); }

    // ---- virtual pad tests ----
    PadState V; void Put() { GamePad.Simulated = V; }
    IEnumerator Tap(Pad b) { V.Buttons |= b; Put(); yield return null; yield return null; V.Buttons &= ~b; Put(); yield return null; yield return null; }
    IEnumerator ComboTap(Pad hold, Pad tap) { V.Buttons |= hold; Put(); yield return null; V.Buttons |= tap; Put(); yield return null; yield return null; V.Buttons &= ~tap; Put(); yield return null; V.Buttons &= ~hold; Put(); yield return null; }
    // 길 안내 경로가 포장면 위에 있고 모든 과제의 출발점에서 길을 찾는지, 그리고 시험장 모습 사진
    IEnumerator CourseLook(string tag, Vector3 top, float fov)
    {
        foreach (var l in C.Legs) { float min = 9; Vector2 at = default; foreach (var q in l.P) { if (!C.OnRoad(q, 0)) { min = -1; at = q; break; } foreach (var il in C.Islands) { float d = Geo.DistToPolyline(q, il.Poly, true); if (d < min) { min = d; at = q; } } } string tu = ""; foreach (var u in l.Turns) tu += $" {u.S:0}:{u.Deg:0}"; L($"QUICK {tag} route len {l.Length:0} curb {min:0.00} at {at} turns{tu}"); if (min < .9f) L("[Err] route too close to curb"); }
        for (int i = 0; i <= C.Tasks.Count; i++)
        {
            R.StartPractice(i); RouteGuide.On = true; yield return null; yield return null;
            L($"QUICK {tag} guide {i + 1} {(i < C.Tasks.Count ? C.Tasks[i].Name : "돌발")}: {R.Guide.Text} off {R.Guide.Off:0.0}"); if (R.Guide.Text == "" || R.Guide.Off > 7f) L("[Err] guide lost");
            yield return Shot("c_" + tag + (i + 1), 2);
        }
        R.StartPractice(0); yield return null; R.Rig.enabled = false; var cam = R.Rig.Main; cam.transform.position = top; cam.transform.rotation = Quaternion.Euler(90, 0, 0); cam.fieldOfView = fov; yield return Shot("c_" + tag + "_top", 3);
        foreach (var n in new[] { "walk", "hill", "crank", "stop", "cross", "park" }) { var s = GameObject.Find("Sign_" + n); if (s == null) continue; var tr = s.transform; cam.transform.position = tr.position - tr.forward * 3f; cam.transform.rotation = tr.rotation; cam.fieldOfView = 40; yield return Shot("c_" + tag + "_s_" + n, 2); }
        { var tr = GameObject.Find("ArrowLamp").transform; cam.transform.position = tr.position - tr.forward * 9f + Vector3.down * 2.5f; cam.transform.LookAt(tr.position); cam.fieldOfView = 40; yield return Fr(8); yield return Shot("c_" + tag + "_signal", 2); }
        for (int i = 0; i < 4; i++) { Vector2 q = tag == "bus" ? new[] { new Vector2(54, 34), new Vector2(66, 16), new Vector2(34, 54), new Vector2(26, 20) }[i] : new[] { new Vector2(32, 79), new Vector2(20, 38), new Vector2(47, 40), new Vector2(14, 8) }[i]; cam.transform.position = new Vector3(q.x, 22, q.y); cam.transform.rotation = Quaternion.Euler(90, 0, 0); cam.fieldOfView = 50; yield return Shot("c_" + tag + "_z" + i, 2); } R.Rig.enabled = true;
    }
    // 모습 점검: 운전석에서 사방, 차 바깥, 신호등·노면·주변 (-look)
    IEnumerator LookTest()
    {
        foreach (var lk in new[] { LicenseKind.Class1Large, LicenseKind.Class1Manual, LicenseKind.Class2Auto })
        {
            Switch(lk); string t = lk == LicenseKind.Class1Large ? "bus" : lk == LicenseKind.Class1Manual ? "truck" : "sedan"; bool bus = t == "bus";
            R.Rig.Main.fieldOfView = 68; R.StartPractice(1); yield return Fr(.3f); yield return Shot("L_" + t + "_hud", 2);
            var cam = R.Rig.Main; var bt = B.transform; var s = B.Spec; R.Rig.enabled = false; R.enabled = false;
            foreach (var a in new[] { (-150f, 5f), (-90f, 10f), (-50f, 8f), (0f, 10f), (50f, 8f), (90f, 10f), (150f, 5f), (0f, 45f), (0f, -40f), (60f, 45f) })
            {
                cam.fieldOfView = 68; cam.transform.position = bt.TransformPoint(BusVisual.DriverEye(s)); cam.transform.rotation = bt.rotation * Quaternion.Euler(a.Item2, a.Item1, 0); yield return Shot($"L_{t}_in_{a.Item1:0}_{a.Item2:0}", 2);
            }
            float L2 = s.Length, zc = (s.Wheelbase + s.FrontOverhang - s.RearOverhang) / 2, h = s.Height * .5f; int n = 0;
            foreach (var d in new[] { new Vector3(.55f, .16f, .8f), new Vector3(-.6f, .2f, -.75f), new Vector3(1f, .1f, 0f), new Vector3(-.75f, .12f, .6f) })
            { cam.transform.position = bt.TransformPoint(new Vector3(0, h, zc) + d * (L2 * .85f + 2f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, h, zc))); cam.fieldOfView = 42; yield return Shot($"L_{t}_out{n++}", 2); }
            foreach (var m in new[] { -1f, 1f }) { cam.transform.position = bt.TransformPoint(new Vector3(m * (s.Width * .5f + 1.1f), s.Height * .75f, s.Wheelbase + s.FrontOverhang + 1.3f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(m * s.Width * .5f, s.Height * .68f, s.Wheelbase + s.FrontOverhang * .4f))); yield return Shot($"L_{t}_mir{(m < 0 ? "L" : "R")}", 2); }
            if (bus)
            {
                cam.fieldOfView = 24; cam.transform.position = bt.TransformPoint(BusVisual.DriverEye(s)); int k = 0;
                foreach (var rp in new[] { 0, 1 }) { cam.transform.LookAt(bt.TransformPoint(R.Rig.GetComponentInChildren<CameraRig>().Bus.GetComponent<BusVisual>().RoundPos(rp))); yield return Shot("L_bus_round" + k++, 2); }
                cam.fieldOfView = 40; cam.transform.position = bt.TransformPoint(new Vector3(2.6f, 2.0f, 12.5f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0.3f, 1.9f, 7f))); yield return Shot("L_bus_round2", 2);
            }
            if (t == "sedan") { R.enabled = true; R.Rig.enabled = true; continue; }
            var views = bus ? new[] { (80f, 73f, -90f), (56f, 46f, 200f), (30f, 33f, 90f), (12f, 56f, 180f), (54f, 20f, 0f), (2f, 10f, 0f), (40f, -2f, 90f), (86f, 20f, 0f), (70f, 50f, 45f), (48f, 64f, 0f) }
                            : new[] { (47.15f, 12f, 0f), (47.15f, 70f, 0f), (33f, 60f, 0f), (20f, 78f, 90f), (3f, 60f, 180f), (20f, 4f, 0f), (12f, 4f, 90f), (30f, 92f, -90f), (3f, 12f, 0f), (33f, 20f, 180f) };
            n = 0; foreach (var v in views) { cam.transform.position = new Vector3(v.Item1, 2.2f, v.Item2); cam.transform.rotation = Quaternion.Euler(3, v.Item3, 0); cam.fieldOfView = 60; yield return Shot($"L_{t}_view{n++}", 2); }
            { var tr = GameObject.Find("ArrowLamp").transform; cam.transform.position = tr.position - tr.forward * 5f + Vector3.down * 1.5f; cam.transform.LookAt(tr.position); cam.fieldOfView = 34; yield return Shot($"L_{t}_signal", 2); }
            R.enabled = true; R.Rig.enabled = true;
        }
        foreach (var lk in new[] { LicenseKind.Class1Large, LicenseKind.Class1Manual })
        {
            Switch(lk); R.Rig.Main.fieldOfView = 68; R.StartPractice(1); yield return Fr(.5f); Time.captureDeltaTime = 0; Application.targetFrameRate = -1; int f0 = Time.frameCount; float r0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - r0 < 4f) { QualitySettings.vSyncCount = 0; yield return null; } L($"FPS {lk} {(Time.frameCount - f0) / (Time.realtimeSinceStartup - r0):0}");
        }
        yield return UiLook();
        foreach (var lk in new[] { LicenseKind.Class1Large, LicenseKind.Class1Manual, LicenseKind.Class2Manual }) yield return AutoClutchTest(lk);
    }

    /// <summary>메뉴·설정·조작법·멈춤·결과 화면.</summary>
    IEnumerator UiLook()
    {
        GamePad.Simulated = null; Switch(LicenseKind.Class1Large); R.GoMenu(); yield return Fr(.3f); yield return Shot("U_menu_bus", 2);
        Switch(LicenseKind.Class2Auto); R.GoMenu(); yield return Fr(4f); yield return Shot("U_menu_auto", 2);
        R.ShowSettings = true; yield return Shot("U_settings", 2); R.ShowSettings = false; R.ShowHelp = true; yield return Shot("U_help_auto", 2); R.ShowHelp = false;
        Switch(LicenseKind.Class1Large); R.GoMenu(); R.ShowHelp = true; yield return Shot("U_help_bus", 2); R.ShowHelp = false;
        R.Rig.Main.fieldOfView = 68; R.StartExam(); yield return Fr(.4f); yield return Shot("U_prep", 2); R.St = SimRoot.State.Paused; yield return Shot("U_pause", 2); R.Resume();
        R.StartPractice(1); yield return Fr(.3f); X.Log.Add(new LogEntry { Time = 61, Points = 5, Text = "정지선 앞 1m 이내에 멈추지 않음" }); X.Log.Add(new LogEntry { Time = 95, Points = 10, Text = "경사로 정지 후 30초 초과" }); X.Score = 85; yield return Fr(.4f);
        R.Rig.CurrentMode = CameraRig.Mode.Chase; yield return Fr(1f); yield return Shot("U_chase", 2);
        R.ExamMode = true; X.Finished = true; R.St = SimRoot.State.Result; yield return Fr(.3f); yield return Shot("U_result", 2); X.Score = 60; X.Failed = true; X.FailReason = "총점 80점 미만"; yield return Fr(.3f); yield return Shot("U_result_fail", 2); R.GoMenu();
    }

    /// <summary>자동 클러치로 출발·변속·정지해도 시동이 꺼지지 않는지.</summary>
    IEnumerator AutoClutchTest(LicenseKind lk)
    {
        Application.targetFrameRate = -1; Time.captureDeltaTime = 1 / 60f; Switch(lk); Options.AutoClutch = true; V = default(PadState); Put(); R.StartPractice(lk == LicenseKind.Class1Large ? 10 : 1); yield return Fr(.5f); int first = lk == LicenseKind.Class1Large ? 2 : 1;
        B.AirBar = 8f; foreach (float gas in new[] { .25f, .6f, 1f })
        {
            for (int i = 0; i < first; i++) B.StepGear(1); yield return Fr(.8f); if (B.ParkingBrake) yield return Tap(Pad.South); float back = B.Speed; V.RT = gas; Put(); float low = 9999; for (float t = 0; t < 3f; t += Time.deltaTime) { low = Mathf.Min(low, B.Rpm); yield return null; }
            float v1 = B.SpeedKmh; B.StepGear(1); yield return Fr(1.5f); L($"AUTOCLUTCH {lk} gas {gas}: v {v1:0.0} -> {B.SpeedKmh:0.0} gear {B.GearName} lowest rpm {low:0} engine {B.EngineOn}"); V.RT = 0; V.LT = .7f; Put(); for (float t = 0; t < 8f && B.SpeedKmh > .2f; t += Time.deltaTime) yield return null; yield return Fr(.5f); Expect("auto clutch " + lk + " " + gas, B.EngineOn && v1 > 2f && B.Gear == first + 1 && B.SpeedKmh < .5f);
            B.TryShift(0); yield return Fr(.5f); V.LT = 0; Put();
        }
        Options.AutoClutch = false; GamePad.Simulated = null; Time.captureDeltaTime = 0;
    }
    IEnumerator Fr(float sec) { for (float t = 0; t < sec; t += Time.deltaTime) yield return null; }
    float laneH; Vector2 laneP;
    void Steer() { var f = new Frame(laneP, laneH); Vector2 t = f.W(0, f.S(B.Pos) + (B.Spec.Style == VehicleStyle.Bus ? 7f : 5f)) - B.Pos; float al = Mathf.DeltaAngle(B.Heading * 57.2958f, Mathf.Atan2(t.x, t.y) * 57.2958f) / 57.2958f; float want = Mathf.Clamp(Mathf.Atan(2 * B.Spec.Wheelbase * Mathf.Sin(al) / t.magnitude) * 57.2958f / B.Spec.MaxWheelAngle, -1, 1) * 900f; V.LX = Mathf.Abs(want) < 1f ? 0 : Mathf.Sign(want) * Mathf.Pow(Mathf.Abs(want) / 900f, 1 / 1.5f); }
    IEnumerator Drive(System.Func<bool> until, float kmh, float clutch = 0) { float t = 0; while (!until() && t < 60) { Steer(); V.RY = B.Spec.AutoTransmission ? 0 : -clutch; float d = kmh - B.Speed * 3.6f; V.RT = Mathf.Clamp(d * .12f, 0, .8f); V.LT = d < -2 ? Mathf.Clamp(-d * .05f, 0, .5f) : 0; Put(); t += Time.deltaTime; yield return null; } if (t >= 60) L("  PAD TIMEOUT"); }
    IEnumerator Stop(float brake) { V.RT = 0; V.RY = B.Spec.AutoTransmission ? 0 : -1; V.LT = brake; float t = 0; while (Mathf.Abs(B.Speed) > .005f && t < 20) { Steer(); Put(); t += Time.deltaTime; yield return null; } V.LX = 0; Put(); }
    IEnumerator Creep(float gas) { V.LT = 0; V.RT = gas; if (!B.Spec.AutoTransmission) { for (float c = 1; c > 0; c -= Time.deltaTime * .28f) { V.RY = -c; Steer(); Put(); yield return null; } V.RY = 0; } else { yield return Fr(1.0f); } Put(); }
    void PS(string w) { string s = $"PAD {w}: lic {R.License} state {R.St} score {X.Score} task {X.CurIndex + 1} engine {B.EngineOn} gear {B.GearName}({B.Gear}) v {B.SpeedKmh:0.0} front {B.FrontBumper} belt {B.Belt} P {B.ParkingBrake} ste {B.SteerWheelDeg:0}"; foreach (var e in X.Log) s += $" | {e.Points} {e.Text}"; L(s); }

    IEnumerator PadTest()
    {
        Application.targetFrameRate = -1; Time.captureDeltaTime = 1 / 60f;
        Switch(LicenseKind.Class1Large);
        V = default(PadState); Put(); R.GoMenu(); yield return Fr(.3f);
        yield return Tap(Pad.Down); yield return Shot2("pad_menu"); yield return Tap(Pad.Up); yield return Tap(Pad.South); yield return Fr(.3f); PS("menu A");
        yield return Shot2("pad_prep"); V.Buttons = Pad.LB; Put(); yield return Fr(.5f); yield return Tap(Pad.West); yield return Tap(Pad.North); yield return Fr(8); PS("started");
        yield return Tap(Pad.Start); yield return Tap(Pad.Up); yield return Tap(Pad.Up); yield return Tap(Pad.Left); yield return Tap(Pad.South); PS("in gear");
        laneP = new Vector2(0, 73.35f); laneH = W; V.Buttons = 0; V.RY = -1; Put(); yield return Creep(0); PS("moving off");
        yield return Drive(() => Fx < 77, 8); if (B.LeftSignal) yield return Tap(Pad.Left); yield return Drive(() => Fx < 72.5f, 8); yield return Drive(() => Fx < 70.1f, 5, 0); yield return Stop(.35f); yield return Fr(1); PS("crosswalk stop");
        yield return Tap(Pad.Start); yield return Fr(.3f); PS("paused"); yield return Shot2("pad_pause"); float tt = X.TotalTime; yield return Fr(1); L($"PAD pause clock moved {X.TotalTime - tt:0.00}"); yield return Tap(Pad.Down); yield return Tap(Pad.Down); yield return Tap(Pad.South); L("PAD help open " + R.ShowHelp); yield return Shot2("pad_help"); yield return Tap(Pad.East); L($"PAD help open {R.ShowHelp} state {R.St}"); yield return Tap(Pad.East); PS("resumed");
        yield return Creep(.15f); yield return Drive(() => Fx < 50.5f, 12); yield return Stop(.5f); yield return Tap(Pad.South); V.LT = 0; Put(); yield return Fr(3.5f); PS("hill stopped, P on");
        var hp = B.Pos; V.RT = .45f; for (float c = 1; c > .58f; c -= Time.deltaTime * .5f) { V.RY = -c; Put(); yield return null; } yield return Fr(.4f); L($"PAD biting rpm {B.Rpm:0} clutch {B.ClutchPedal:0.00}"); yield return Tap(Pad.South); float back = 0; for (float c = .58f; c > 0; c -= Time.deltaTime * .2f) { V.RY = -c; Steer(); Put(); back = Mathf.Min(back, Vector2.Dot(B.Pos - hp, Geo.Fwd(B.Heading))); yield return null; } V.RY = 0; Put(); L($"PAD hill rollback {-back * 100:0}cm");
        yield return Drive(() => B.Pos.x < 21.5f, 12); PS("after hill"); yield return Stop(.6f); V.LT = 0; V.RY = 0; Put();
        // gear change task with the pad
        R.StartPractice(10); yield return Fr(.3f); laneP = new Vector2(0, -3); laneH = E; V.Buttons = Pad.LB; Put(); yield return Fr(.5f); yield return Tap(Pad.Up); yield return Tap(Pad.Up); yield return Tap(Pad.South); V.Buttons = 0; V.RY = -1; Put(); yield return Creep(.2f);
        yield return Drive(() => Fx > 22, 17); V.Buttons = Pad.LB; V.RT = 0; Put(); yield return Fr(.35f); yield return Tap(Pad.Up); V.Buttons = 0; V.RY = -.8f; Put(); for (float c = .8f; c > 0; c -= Time.deltaTime * 1.2f) { V.RY = -c; V.RT = .5f; Steer(); Put(); yield return null; } V.RY = 0; PS("third");
        yield return Drive(() => Fx > 59, 23); V.RT = 0; V.RY = -1; V.LT = .4f; Put(); yield return Fr(.5f); yield return Tap(Pad.Down); V.LT = 0; Put(); yield return Creep(.1f); yield return Drive(() => B.Pos.x > 68, 12); PS("after gear task"); yield return Stop(.6f);
        // emergency
        R.StartPractice(C.Tasks.Count); yield return Fr(.3f); var sp = B.Heading; laneP = B.Pos; laneH = sp; V.RY = 0; V.Buttons = Pad.LB; Put(); yield return Fr(.5f); yield return Tap(Pad.Up); yield return Tap(Pad.Up); yield return Tap(Pad.South); V.Buttons = 0; V.RY = -1; Put(); yield return Creep(.1f); yield return Drive(() => C.Emergency.SirenOn, 10); yield return Stop(.9f); yield return Tap(Pad.East); PS("emergency"); yield return Fr(5); yield return Tap(Pad.East); yield return Creep(.1f); yield return Fr(2); PS("emergency done");

        // ---- 2종 보통 자동(승용차) 패드 시험: P->D 시프트락, RB+X/Y/A 등화·와이퍼, 크리프 출발, 경사로 ----
        Switch(LicenseKind.Class2Auto);
        V = default(PadState); Put(); R.StartPractice(1); yield return Fr(.3f); // 출발 연습
        yield return ComboTap(Pad.RB, Pad.West); yield return ComboTap(Pad.RB, Pad.North); yield return ComboTap(Pad.RB, Pad.South);
        L($"PAD C2Auto combos: head {B.Headlight} high {B.HighBeam} wiper {B.Wiper}");
        yield return ComboTap(Pad.RB, Pad.West); yield return ComboTap(Pad.RB, Pad.South);
        // 브레이크 안 밟고 P->R 시도하면 시프트락으로 P 유지, LT 밟고 십자키 ↑ 3번이면 D단 진입
        yield return Tap(Pad.Up); L($"PAD shiftlock without brake: slot {B.GearName}");
        V.LT = 0.8f; Put(); yield return Fr(.3f); yield return Tap(Pad.Up); yield return Tap(Pad.Up); yield return Tap(Pad.Up);
        L($"PAD shifted with brake: slot {B.GearName}");
        yield return Tap(Pad.Left); yield return Tap(Pad.South); // 좌깜빡이 + 사이드 해제
        laneP = new Vector2(47.15f, 0); laneH = N;
        V.LT = 0f; V.RT = 0f; Put(); yield return Fr(2.0f); L($"PAD auto creep speed {B.SpeedKmh:0.0}km/h");
        yield return Drive(() => Fy > 19.5f, 12); if (B.LeftSignal) yield return Tap(Pad.Left);
        yield return Drive(() => Fy > 30f, 6); yield return Stop(.5f); yield return Fr(1.0f); PS("C2Auto stop before hill");
        yield return Drive(() => Fy > 41.5f, 13); yield return Stop(.6f); yield return Fr(3.5f);
        var ahp = B.Pos; V.LT = 0f; V.RT = 0.45f; Put(); float aback = 0f;
        for (float t = 0; t < 3.0f; t += Time.deltaTime) { Steer(); Put(); aback = Mathf.Min(aback, Vector2.Dot(B.Pos - ahp, Geo.Fwd(B.Heading))); yield return null; }
        L($"PAD C2Auto hill rollback {-aback * 100:0}cm score {X.Score}");
        yield return Stop(.6f);
        Switch(LicenseKind.Class1Large);
        GamePad.Simulated = null; Time.captureDeltaTime = 0; Application.targetFrameRate = 120;
    }
    IEnumerator Shot2(string n) { yield return null; ScreenCapture.CaptureScreenshot(dir + "/" + n + ".png"); yield return null; yield return null; }

    // ---- 소리 시험: 상황별 출력을 shots/*.wav 로 저장하고 크기를 잰다 ----
    IEnumerator Rec(AudioTap tap, string name, float sec)
    {
        tap.Take(); int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
        yield return new WaitForSecondsRealtime(sec);
        var d = tap.Take(); double sum = 0; float pk = 0, jump = 0; for (int i = 0; i < d.Length; i++) { sum += d[i] * d[i]; pk = Mathf.Max(pk, Mathf.Abs(d[i])); if (i >= tap.Ch) jump = Mathf.Max(jump, Mathf.Abs(d[i] - d[i - tap.Ch])); }
        float rms = d.Length > 0 ? (float)System.Math.Sqrt(sum / d.Length) : 0f;
        L($"SOUND {name}: rms {20 * Mathf.Log10(rms + 1e-6f):0.0}dB peak {pk:0.000} maxjump {jump:0.000} engine {B.EngineOn} lowair {B.LowAir} rpm {B.Rpm:0} fps {(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0}");
        using (var w = new BinaryWriter(File.Create(dir + "/snd_" + name + ".wav")))
        {
            int sr = AudioSettings.outputSampleRate, n = d.Length * 2; w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)tap.Ch); w.Write(sr); w.Write(sr * tap.Ch * 2); w.Write((short)(tap.Ch * 2)); w.Write((short)16); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n);
            foreach (var x in d) w.Write((short)(Mathf.Clamp(x, -1, 1) * 32767));
        }
    }
    IEnumerator AudioTest()
    {
        var tap = FindAnyObjectByType<AudioListener>().gameObject.AddComponent<AudioTap>();
        R.GoMenu(); yield return new WaitForSecondsRealtime(2); yield return Rec(tap, "menu", 4);
        foreach (var k in new[] { LicenseKind.Class1Large, LicenseKind.Class2Auto })
        {
            Switch(k); R.StartExam(); yield return new WaitForSecondsRealtime(6); yield return Rec(tap, k + "_prep_engine_off", 2);
            B.EngineOn = true; B.EngineRadS = B.Spec.IdleRpm * Mathf.PI / 30f; yield return new WaitForSecondsRealtime(2); yield return Rec(tap, k + "_engine_idle", 3);
            B.AirBar = 8; yield return new WaitForSecondsRealtime(.5f); yield return Rec(tap, k + "_engine_idle_air_ok", 2);
        }
        R.GoMenu(); yield return new WaitForSecondsRealtime(2); yield return Rec(tap, "menu_after_drive", 3);
    }

    // ---- 폰 대시보드: 실제 WebSocket 으로 접속해 조작하고 결과를 확인한다 ----
    System.Net.WebSockets.ClientWebSocket sock; string got = "";
    void Tx(string m) { sock.SendAsync(new System.ArraySegment<byte>(System.Text.Encoding.UTF8.GetBytes(m)), System.Net.WebSockets.WebSocketMessageType.Text, true, System.Threading.CancellationToken.None).Wait(2000); }
    void Expect(string what, bool ok) { L((ok ? "PHONE ok " : "[Error] PHONE failed ") + what); }
    static string Get(string u) { using (var w = new System.Net.WebClient()) { w.Encoding = System.Text.Encoding.UTF8; return w.DownloadString(u); } }
    IEnumerator PhoneTest()
    {
        Expect("test mode", PhoneDash.TestMode); if (!PhoneDash.TestMode) yield break;
        Switch(LicenseKind.Class1Manual); PhoneDash.Start(); string b0 = PhoneDash.Url.Substring(0, PhoneDash.Url.IndexOf("/?")), good = PhoneDash.Key;
        Expect("page", Get(b0 + "/").Contains("면허 시험 대시보드")); Expect("wrong code refused", Get(b0 + "/check?k=AAAAAA") == "bad"); Expect("right code", Get(b0 + "/check?k=" + good) == "ok");
        bool refused = false; try { var w = new System.Net.WebSockets.ClientWebSocket(); w.ConnectAsync(new System.Uri(b0.Replace("http", "ws") + "/ws?k=WRONG2"), System.Threading.CancellationToken.None).Wait(3000); refused = w.State != System.Net.WebSockets.WebSocketState.Open; } catch (System.Exception) { refused = true; } Expect("wrong code cannot control", refused);
        sock = new System.Net.WebSockets.ClientWebSocket(); sock.ConnectAsync(new System.Uri(b0.Replace("http", "ws") + "/ws?k=" + good), System.Threading.CancellationToken.None).Wait(3000);
        var s = sock; new System.Threading.Thread(() => { try { var buf = new byte[8192]; while (true) { int n = 0; System.Net.WebSockets.WebSocketReceiveResult rr; do { rr = s.ReceiveAsync(new System.ArraySegment<byte>(buf, n, buf.Length - n), System.Threading.CancellationToken.None).Result; n += rr.Count; } while (!rr.EndOfMessage); got = System.Text.Encoding.UTF8.GetString(buf, 0, n); } } catch (System.Exception) { } }) { IsBackground = true }.Start();
        yield return Fr(.4f); Expect("connected " + PhoneDash.Devices, PhoneDash.Devices == 1); Expect("menu state", got.Contains("\"st\":\"menu\"") && got.Contains("\"tasks\":["));
        foreach (var lk in new[] { LicenseKind.Class1Large, LicenseKind.Class2Manual, LicenseKind.Class1Manual })
        {
            Switch(lk); bool bus = lk == LicenseKind.Class1Large; B.EngineOn = true; var sb = new System.Text.StringBuilder(); bool smooth = true; float rec = 0;
            foreach (float kmh in new[] { 0f, 4f, 10f, 20f, -5f }) { B.SteerWheelDeg = 900; B.Speed = kmh / 3.6f; sb.Append($" {kmh}km/h:"); B.SteerWheelDeg = 0; B.ReleaseWheel(1f); B.SteerWheelDeg = 900; float was = 900; for (int i = 1; i <= 300; i++) { B.ReleaseWheel(.02f); smooth &= B.SteerWheelDeg <= was + .01f && was - B.SteerWheelDeg < 14f && B.SteerWheelDeg >= 0; was = B.SteerWheelDeg; if (i % 50 == 0) sb.Append($" {was:0}"); if (kmh == 10f && rec == 0 && was <= 10f) rec = i * .02f; if (kmh == 0f) smooth &= was == 900; } }
            Expect($"wheel {lk} recovery {rec:0.00}{sb}", smooth && (bus ? rec > 2.2f && rec < 3.1f : rec > 1.7f && rec < 2.4f));
            System.Action<float, float> stick = (x, sec) => { for (float q = 0; q < sec; q += .02f) B.StickWheel(x, .02f); }; float half = Mathf.Pow(.5f, 1.5f) * 900;
            B.SteerWheelDeg = 0; B.Speed = 10 / 3.6f; stick(1, 3); float a1 = B.SteerWheelDeg; stick(.5f, 3); float a2 = B.SteerWheelDeg; stick(-.5f, 3); float a3 = B.SteerWheelDeg; B.Speed = 0; stick(-.2f, 2); float a4 = B.SteerWheelDeg; stick(.5f, 3); float a5 = B.SteerWheelDeg;
            Expect($"stick angle {a1:0} {a2:0} {a3:0} stopped {a4:0} {a5:0}", a1 == 900 && Mathf.Abs(a2 - half) < 1 && Mathf.Abs(a3 + half) < 1 && Mathf.Abs(a4 + half) < 1 && Mathf.Abs(a5 - half) < 1); B.Speed = 0; B.SteerWheelDeg = 0; B.EngineOn = false;
        }
        R.GoMenu(); yield return Fr(.2f); Tx("k:exam"); yield return Fr(.4f); Expect("exam started", R.St == SimRoot.State.Driving && R.AwaitOrder);
        Tx("k:belt"); Tx("c:1"); yield return Fr(.5f); Expect("belt, clutch " + B.ClutchPedal.ToString("0.00"), B.Belt && B.ClutchPedal > .95f);
        Tx("k:ign"); yield return Fr(.3f); Expect("engine", B.EngineOn); Tx("c:1"); Tx("k:gear:1"); yield return Fr(.3f); Expect("gear " + B.GearName, B.Gear == 1);
        foreach (var k in new[] { "left", "head", "high", "wiper", "park" }) { Tx("c:1"); Tx("k:" + k); } yield return Fr(.3f); Expect("switches", B.LeftSignal && B.Headlight && B.HighBeam && B.Wiper && !B.ParkingBrake);
        Tx("c:1"); Tx("s:200"); yield return Fr(.5f); Expect("steer " + B.SteerWheelDeg.ToString("0"), Mathf.Abs(B.SteerWheelDeg - 200) < 2); Tx("s:0"); yield return Fr(.4f); Tx("s:x");
        GamePad.Simulated = new PadState { Buttons = Pad.L3 }; yield return null; float idle = 0, bite = 0; for (float t = 0; t < .5f; t += Time.deltaTime) { Tx("c:1"); idle = Mathf.Max(idle, Haptics.Low); yield return null; }
        float gas = .35f; for (float t = 0; t < 1f; t += Time.deltaTime) { Tx("t:" + gas); Tx("c:0.6"); bite = Mathf.Max(bite, Haptics.Low); yield return null; }
        Expect($"rumble idle {idle:0.00} bite {bite:0.00}", idle > .015f && bite > idle + .1f); Expect($"moving {B.SpeedKmh:0.0}km/h", B.Speed > .2f); Expect("phone vibration value", System.Text.RegularExpressions.Regex.IsMatch(got, "\"vl\":0\\.[0-9]")); Expect("state v", got.Contains("\"gear\":\"1\""));
        Tx("b:1"); Tx("c:1"); Tx("t:x"); yield return Fr(.8f); Expect("braked", Mathf.Abs(B.Speed) < .05f);
        float lug = 0; for (float t = 0; t < 1.2f && B.EngineOn; t += Time.deltaTime) { Tx("b:1"); Tx("c:0"); lug = Mathf.Max(lug, Haptics.Low); yield return null; } yield return null; Expect($"stall shake {lug:0.00} engine {B.EngineOn}", lug > .5f && !B.EngineOn);
        int n0 = GamePad.Sent; R.St = SimRoot.State.Paused; yield return Fr(1.2f); Expect($"stop signal repeated {GamePad.Sent - n0}", GamePad.LastLow == 0 && GamePad.LastHigh == 0 && GamePad.Sent - n0 >= 5); yield return Fr(1f); n0 = GamePad.Sent; yield return Fr(.5f); Expect("then silent", GamePad.Sent == n0); R.St = SimRoot.State.Driving;
        B.EngineOn = true; B.EngineRadS = B.Spec.IdleRpm / 9.5493f; Tx("c:1"); Haptics.Kick(1f, 1f, 3f); yield return Fr(.1f); bool on0 = GamePad.LastLow > .5f; Haptics.Focus(false); yield return null; yield return null; Expect("window lost: vibration stays off", on0 && GamePad.LastLow == 0 && GamePad.LastHigh == 0); Haptics.Focus(true);
        n0 = GamePad.Sent; for (float t = 0; t < 4.5f; t += Time.deltaTime) { Tx("c:1"); B.EngineOn = true; yield return null; } Expect($"idle fades {GamePad.LastLow:0.000} sends/s {(GamePad.Sent - n0) / 4.5f:0}", GamePad.LastLow < .02f);
        Haptics.Level = 0; yield return Fr(.1f); Expect("rumble off", Haptics.Low == 0); Haptics.Level = 2;
        Tx("t:1"); yield return Fr(.3f); sock.Abort(); yield return Fr(1f); Expect("pedal released after disconnect " + B.Throttle.ToString("0.00"), B.Throttle < .05f && PhoneDash.Devices == 0);
        R.GoMenu(); yield return Fr(.2f); Expect("no rumble in menu", Haptics.Low == 0);
        for (int i = 0; i < 12; i++) Get(b0 + "/check?k=BBBBBB"); Expect("locked after many wrong codes", Get(b0 + "/check?k=" + good) == "busy");
        var m = QrCode.Encode(PhoneDash.Url); var qs = new System.Text.StringBuilder(); for (int y = 0; y < 29; y++) { for (int x = 0; x < 29; x++) qs.Append(m[y, x] ? '1' : '0'); qs.Append('\n'); } File.WriteAllText(dir + "/qr.txt", PhoneDash.Url + "\n" + qs);
        R.ShowPhone = true; yield return Shot2("q_phone"); R.ShowPhone = false; PhoneDash.Stop(); GamePad.Simulated = null; yield return null;
    }

    void RunDeviceChecks()
    {
        string handled = "";
        int guard = 0;
        while (X.Running && X.CurIndex == 0 && guard++ < 5000)
        {
            Hold(); B.Simulate(DT); X.Tick(DT);
            if (lastVoice != handled && lastVoice.StartsWith("dev_") && lastVoice != "dev_begin")
            {
                handled = lastVoice;
                switch (handled)
                {
                    case "dev_gear_m":
                        B.ClutchPedal = 1f; B.TryShift(2); Wait(0.25f); B.ClutchPedal = 1f; B.TryShift(0);
                        break;
                    case "dev_gear_a":
                        B.BrakePedal = 1f; B.TryAutoSlot(3); B.Simulate(DT); X.Tick(DT);
                        B.BrakePedal = 1f; B.TryAutoSlot(0); B.BrakePedal = 0f;
                        break;
                    case "dev_light":
                        B.Headlight = true; B.Simulate(DT); X.Tick(DT);
                        B.HighBeam = true; B.Simulate(DT); X.Tick(DT);
                        B.Headlight = false; B.HighBeam = false;
                        break;
                    case "dev_sig_l":
                        B.LeftSignal = true; for (int k = 0; k < 45; k++) { B.Simulate(DT); X.Tick(DT); }
                        B.LeftSignal = false;
                        break;
                    case "dev_sig_r":
                        B.RightSignal = true; for (int k = 0; k < 45; k++) { B.Simulate(DT); X.Tick(DT); }
                        B.RightSignal = false;
                        break;
                    case "dev_wiper":
                        B.Wiper = true; for (int k = 0; k < 50; k++) { B.Simulate(DT); X.Tick(DT); }
                        B.Wiper = false;
                        break;
                }
            }
        }
        L($"  device check done: curTask {X.CurIndex + 1} score {X.Score}");
    }

    void RunRegularExam(LicenseKind kind, int runNo, int seed)
    {
        Switch(kind);
        emCount = 0; lastVoice = ""; Random.InitState(seed);
        L($"==== EXAM RUN {runNo} ({kind})");
        R.StartExam(); B.InputEnabled = false; B.Belt = true; B.EngineOn = true; B.EngineRadS = 80; B.AirBar = 8;
        R.AwaitOrder = false; X.Begin(true, 0);

        // 1. 운전장치 조작 (무작위 2항목)
        RunDeviceChecks();

        // 2. 출발 -> 3. 경사로
        B.ForceDriveGear(2); B.LeftSignal = true;
        Follow(47.15f, 0, N, () => Fy > 19.5f, 3.8f); B.LeftSignal = false;
        Follow(47.15f, 0, N, () => Fy > 41.5f, 3.6f); Wait(3.5f); P("reg hill");
        Follow(47.15f, 0, N, () => B.Pos.y > 65.6f, 4.4f);

        // 4. 교차로 ① 좌회전
        Plan("reg bend", 45.9f, 74.6f, -.7f, .4f, .7f, 8); B.LeftSignal = true; Green(1); // 굽은 길 끝이 정지선이라 비스듬히 선다
        Plan("reg I1 left", 30.5f, 68f, S, .4f, 1.5f); B.LeftSignal = false; P("reg after I1");
        Follow(30.5f, 0, S, () => B.Pos.y < 48f, 3.8f);

        // 5. 직각주차(T자)
        Plan("reg T in", 13.5f, 40.4f, W, 1.1f, 3.0f, 18, .04f, 1.6f, true);
        Plan("reg T rev", 17.1f, 34.65f, N, .45f, .10f, 4, .04f, 1.2f, true, .35f);
        // 확인선 접촉 후 정지 및 주차브레이크 체결 -> 해제
        B.Speed = 0f; B.ParkingBrake = false; B.Simulate(DT); X.Tick(DT);
        B.ParkingBrake = true; Wait(0.6f);
        B.ParkingBrake = false; B.Simulate(DT); X.Tick(DT);
        Plan("reg T out", 28.2f, 40.2f, E, 1.3f, .9f, 35, .04f, 1.4f, true, .4f); P("reg after T");

        // 6. 남쪽 길 → 서쪽 길 → 교차로 ② 좌회전
        Plan("reg from T", 30.5f, 31f, S, .4f, 1.5f, 8, .04f, 2.0f, true);
        Follow(30.5f, 0, S, () => B.Pos.y < 17f, 4.4f);
        Plan("reg SE", 21f, 7.45f, W, .4f, 1.5f); Follow(0, 7.45f, W, () => B.Pos.x < 16f, 4.4f);
        Plan("reg SW", 6.6f, 19f, N, .3f, 1.5f); Follow(6.6f, 0, N, () => B.Pos.y > 68f, 4.4f);
        Plan("reg to I2", 15f, 78.25f, E, .35f, 1.5f); Follow(0, 78.25f, E, () => Fx > 25f, 3f); B.LeftSignal = true; Green(1);
        Plan("reg I2 left", 34.35f, 87.8f, N, .3f, 1.5f); B.LeftSignal = false; P("reg after I2");

        // 7. 윗길 → 가속코스 (40m: y = 74 -> 34)
        Plan("reg top", 24f, 97.8f, W, .3f, 1.5f); Follow(0, 97.8f, W, () => B.Pos.x < 13.5f, 4.4f);
        Plan("reg to Accel", 3.3f, 87f, S, .25f, 1.5f);
        B.ForceDriveGear(2);
        Follow(3.3f, 0, S, () => Fy < 73.5f, 4.8f);
        B.ForceDriveGear(3);
        Follow(3.3f, 0, S, () => Fy < (B.Spec.AutoTransmission ? 33.5f : 37.0f), 6.6f);
        B.ForceDriveGear(2);
        Follow(3.3f, 0, S, () => B.Pos.y < 15.5f, 4.4f); P("reg after accel");

        // 8. 종료
        Plan("reg to End", 13.5f, 4.4f, E, .25f, 1.5f);
        B.RightSignal = true;
        Follow(0, 4.4f, E, () => X.Finished || Fx > 25.0f, 4.0f);
        L($"EXAM RUN {runNo} finished={X.Finished} passed={X.Passed} score={X.Score} time={X.TimeUsed:0}/{X.TimeLimit:0} emergencies={emCount} state={R.St} reason={X.FailReason}"); foreach (var e in X.Log) L($"   {e.Time:0.0} {e.Points} {e.Text} at {B.Pos}");
        foreach (var e in X.Log) L($"   {e.Time:0.0} {e.Points} {e.Text}");
    }

    // 도로주행 코스: 만드는 데 걸린 시간, 경로를 따라 달리며 연석·높이 점검, 곳곳의 화면 (-road)
    /// <summary>법규를 지키는 시험 운전: 깜빡이, 신호, 서행을 지키고 이번 순간의 목표 속도를 돌려준다.</summary>
    float stopFor; bool waiting; Lane lawF;
    float LawSpeed(RoadCourse rc, float s, float vT)
    {
        var ev = RoadPlan.For(rc).Events; int sig = s < 40f ? -1 : 0, turn = 0; waiting = false;
        foreach (var e in ev)
        {
            float d = e.S - s; bool tn = RoadPlan.IsTurn(e.Kind); if (e.Kind == 4 || d > 60f || d < -60f) continue; if (tn && d < -22f) { vT = rc.Find(B.BodyCenter, Geo.Fwd(B.Heading), 2f, rc.Low, out float yu, out float yo) is Lane yl && yl.Junction ? Mathf.Min(vT, 6.5f) : vT; continue; } if (!tn && d < -6f) { float lu, lo; var bl = rc.Find(B.BodyCenter, Geo.Fwd(B.Heading), 2f, rc.Low, out lu, out lo); if (bl == null || Mathf.Abs(lo) < 0.5f || d < -35f) continue; }
            if (sig == 0 || d < 45f) { int w = e.Kind == 2 || e.Kind == 6 ? 1 : -1; if (sig == 0 || s >= 40f && d < 0f) sig = w; }
            if (tn && d > -60f && !(d < -8f && rc.Find(B.BodyCenter, Geo.Fwd(B.Heading), 2f, rc.Low, out float xu, out float xo) is Lane xl && !xl.Junction)) { vT = Mathf.Min(vT, 6.5f); if (turn == 0 && d < 45f && d > -6f) turn = e.Kind; }
        }
        if (rc.RouteLength - s < 60f && sig == 0) sig = 1; B.LeftSignal = sig < 0; B.RightSignal = sig > 0;
        Vector2 fw = Geo.Fwd(B.Heading); float u, o, left; var F = rc.Find(B.FrontBumper, fw, 2.2f, rc.Low, out u, out o);
        if (F != null && !F.Junction) vT = Mathf.Min(vT, F.Limit / 3.6f); float v = Mathf.Abs(B.Speed);
        if (F != null && !F.Junction && F.Stop >= 0)
        {
            float need = F.Length - u; bool go = rc.MayGo(F.Stop, turn == 2 ? 0 : turn, out left); if (go && left < need / Mathf.Max(v, 3f) + 0.5f && v * v / 5f < need - 1f) go = false;
            if (!go && turn == 2 && stopFor > 0.8f) go = true;
            if (!go) { vT = Mathf.Min(vT, need < 1.6f ? 0f : Mathf.Sqrt(2f * 1.8f * (need - 1.5f))); if (need < 12f && v < 0.1f) { waiting = true; stopFor += 0.02f; } }
        }
        else if (F != null && F.Junction) stopFor = 0f;
        if (F != null && F.Junction && lawF != null && !lawF.Junction) L($"      into junction s={s:0} v {v * 3.6f:0} from {lawF.Id} stop {lawF.Stop} to {F.Id} turn {F.Turn} want {turn} go {rc.MayGo(lawF.Stop, 0, out left)}/{rc.MayGo(lawF.Stop, 1, out left)}"); if (F != null) lawF = F;
        return vT;
    }

    void RoadDrive(RoadCourse rc, bool law = true)
    {
        if (law) rc.ResetSignals(); stopFor = 0f;
        { var pl = RoadPlan.For(rc); string t = ""; foreach (var e in pl.Events) t += $" {e.S:0}:{"-LRUTlr"[e.Kind]}"; L($"ROAD plan {rc.CourseName}: fast {pl.FastA:0}-{pl.FastB:0} events{t}"); t = ""; int a0 = -1; var cn = new int[5]; for (int i = 0; i * 2f < rc.RouteLength; i++) { Vector2 pp, dd; float zz = rc.RouteAt(i * 2f, out pp, out dd); var l = rc.Find(pp, dd, 2.2f, zz < -1.5f, out float uu, out float oo); if (l != null && l.Junction) { if (a0 < 0) { a0 = i; cn = new int[5]; } cn[Mathf.Clamp(l.Turn, 0, 4)]++; } else if (a0 >= 0) { rc.RouteAt(a0 * 2f - 6f, out pp, out Vector2 d0); rc.RouteAt(i * 2f + 6f, out pp, out Vector2 d1); t += $" {a0 * 2}-{i * 2}:{cn[0]}/{cn[1]}/{cn[2]}/{cn[3]}:{Vector2.SignedAngle(d0, d1):0}"; a0 = -1; } } L($"ROAD junctions {rc.CourseName} (S/L/R/U:angle){t}"); }
        // 경로를 따라 달리기(차 물리 그대로, 핸들은 앞쪽 경로점을 본다)
        int off = 0, hits = 0; float maxDz = 0f, prevH = B.transform.position.y; string lastHit = "";
        B.ResetTo(rc.PoseAt(14f), true, true, 8f); B.InputEnabled = false; B.Belt = true; B.ParkingBrake = false; X.Begin(false, 0); if (law) { B.AutoSlot = 3; roadV = 0f; } else { B.Speed = 12f; X.Tick(0.02f); X.Log.Clear(); X.Score = 100; } var sw = new System.Diagnostics.Stopwatch[4]; for (int i = 0; i < 4; i++) sw[i] = new System.Diagnostics.Stopwatch();
        float far = 0f; int still = 0;
        for (float sAt = 14f; sAt < rc.RouteLength - 15f;)
        {
            Vector2 p, d; float la = 7f; Vector2 fp = B.Pos; float best = 1e9f, bs = sAt;
            for (float q = sAt - 5f; q < sAt + 25f; q += 0.5f) { rc.RouteAt(q, out p, out d); float e = (p - fp).sqrMagnitude; if (e < best) { best = e; bs = q; } }
            if (bs > far + 1f) { far = bs; still = 0; } else if (++still > 400) { L($"  ROAD stuck at s={bs:0} {B.Pos}"); B.ResetTo(rc.PoseAt(bs + 8f), true, true, 8f); bs += 8f; far = bs; still = 0; }
            sAt = bs + 0.3f; rc.RouteAt(bs + la, out p, out d); Vector2 t = p - B.Pos;
            float al = Mathf.DeltaAngle(B.Heading * Mathf.Rad2Deg, Mathf.Atan2(t.x, t.y) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            sw[0].Start(); B.SteerWheelDeg = Mathf.Clamp(Mathf.Atan(2 * B.Spec.Wheelbase * Mathf.Sin(al) / t.magnitude) * Mathf.Rad2Deg / B.Spec.MaxWheelAngle, -1, 1) * B.Spec.SteeringLock; { Vector2 q0, d0, q1, d1; rc.RouteAt(bs + 3f, out q0, out d0); rc.RouteAt(bs + 28f, out q1, out d1); float ang = Vector2.Angle(d0, d1) * Mathf.Deg2Rad; rc.RouteAt(bs + 45f, out q1, out d1); ang = Mathf.Max(ang, Vector2.Angle(d0, d1) * Mathf.Deg2Rad); float vT = ang > 2.2f ? 4.5f : ang > 0.01f ? Mathf.Clamp(Mathf.Sqrt(5f * 25f / ang), 8f, 12f) : 12f; if (law) { vT = LawSpeed(rc, bs, vT); roadV = Mathf.MoveTowards(roadV, vT, vT > roadV ? 0.035f : 0.06f); rc.TickSignals(0.02f); if (waiting) still = 0; } else roadV = Mathf.MoveTowards(roadV, vT, 0.1f); B.Speed = roadV; } B.ParkingBrake = false; B.BrakePedal = 0; if (law) { B.BrakePedal = waiting ? 1f : 0f; B.AutoSlot = waiting ? 2 : 3; } B.Simulate(0.02f); /* 굽은 길 앞에서는 줄인다 */ sw[0].Stop(); if (bs > 760f && bs < 815f && Time.frameCount % 1 == 0 && Mathf.Repeat(bs, 3f) < 0.31f) L($"  UT s={bs:0} v {B.Speed:0.0} steer {B.SteerWheelDeg / B.Spec.SteeringLock:0.00} yaw {B.YawRate * 57.3f:0} kin {B.Speed * Mathf.Tan(B.WheelAngleDeg * Mathf.Deg2Rad) / B.Spec.Wheelbase * 57.3f:0} lat {B.LatVel:0.00} best {Mathf.Sqrt(best):0.0} pos {B.Pos}"); rc.Track(B.Pos); int lc = X.Log.Count; sw[3].Start(); X.Tick(0.02f); sw[3].Stop(); for (; lc < X.Log.Count && lc < 80; lc++) { var fl = rc.Find(B.FrontBumper, Geo.Fwd(B.Heading), 2.2f, rc.Low, out float fu, out float fo); L($"    ROAD at s={bs:0} t={X.TotalTime:0} v {B.SpeedKmh:0} {(B.LeftSignal ? "<" : "")}{(B.RightSignal ? ">" : "")} lane {(fl == null ? "-" : fl.Id + (fl.Junction ? "J" + fl.Turn : ""))}: {X.Log[lc].Text}"); }
            sw[1].Start(); for (int i = 0; i < 4; i++) { float dep; Vector2 ed; if (C.CheckCurb(B.WheelPos(i), out dep, out ed)) { if (off++ < 12) L($"  ROAD off-road wheel {i} at s={bs:0} {B.WheelPos(i)} low {rc.Low}"); } }
            sw[1].Stop(); sw[2].Start(); Vector2 push; string hit; var s2 = B.Spec; if (C.ResolveStructureCollision(B.BodyCenter, Geo.Right(B.Heading), Geo.Fwd(B.Heading), s2.Width * 0.5f, s2.Length * 0.5f, out push, out hit) && hit != lastHit) { hits++; lastHit = hit; L($"  ROAD hit {hit} at s={bs:0} {B.Pos}"); }
            sw[2].Stop(); float h = B.transform.position.y; maxDz = Mathf.Max(maxDz, Mathf.Abs(h - prevH)); prevH = h;
            if (law && B.SlipAngle > 0.06f) L($"  ROAD slip s={bs:0.0} v {B.SpeedKmh:0} steer {B.SteerWheelDeg:0} slip {B.SlipAngle * 57.3f:0.0} off {Mathf.Sqrt(best):0.00} yaw {B.YawRate * 57.3f:0}");
            if (best > 36f) { L($"  ROAD lost route at s={bs:0} {B.Pos}"); B.ResetTo(rc.PoseAt(bs + 5f), true, true, 8f); sAt = bs + 5f; }
            if (Mathf.Repeat(bs, 500f) < 0.3f) L($"  ROAD ms sim {sw[0].ElapsedMilliseconds} curb {sw[1].ElapsedMilliseconds} hit {sw[2].ElapsedMilliseconds} s={bs:0} pos {B.Pos} y {h:0.0} low {rc.Low} lane {(rc.Find(B.Pos, Geo.Fwd(B.Heading), 3f, rc.Low, out float u, out float o) is Lane ln ? ln.Road + ln.Id : "-")}");
        }
        L($"ROAD drive done: off-road wheel steps {off}, structure hits {hits}, max height step {maxDz:0.00}m, scoring ms {sw[3].ElapsedMilliseconds}");
        { var tk = rc.Tasks[0]; L($"ROAD score {X.Score} entries {X.Log.Count} status {tk.Status(X)}"); var cnt = new Dictionary<string, int>(); foreach (var e in X.Log) { string k = e.Text; cnt[k] = cnt.TryGetValue(k, out int n) ? n + 1 : 1; } foreach (var kv in cnt) L($"  ROAD score item {kv.Value}x {kv.Key}"); }
        for (int i = 0; i < 300; i++) { B.Speed = Mathf.MoveTowards(B.Speed, 0f, 0.05f); if (law) B.BrakePedal = 1f; B.Simulate(0.02f); X.Tick(0.02f); } B.ParkingBrake = true; for (int i = 0; i < 100; i++) { B.Simulate(0.02f); X.Tick(0.02f); }
        B.AutoSlot = 0; B.EngineOn = false; for (int i = 0; i < 50; i++) { B.Simulate(0.02f); X.Tick(0.02f); }
        L($"ROAD finish: task done {rc.Tasks[0].Done} force {rc.Tasks[0].ForceEnd} speed {B.Speed:0.00} last {(X.Log.Count > 0 ? X.Log[X.Log.Count - 1].Text : "-")}");
    }

    IEnumerator RoadTest()
    {
        Switch(LicenseKind.Class2Auto); float t0 = Time.realtimeSinceStartup; R.SetRoad(true); Bind(); var rc = (RoadCourse)C;
        L($"ROAD build {Time.realtimeSinceStartup - t0:0.0}s route {rc.RouteLength:0}m lanes {rc.Lanes.Length} signals {rc.Junctions.Length} mem {System.GC.GetTotalMemory(false) / 1048576}MB");
        { var ht = new int[5]; var hk = new int[5]; foreach (var l in rc.Lanes) { if (l.Junction) ht[Mathf.Clamp(l.Turn, 0, 4)]++; foreach (var k in l.Next) hk[Mathf.Clamp(k.Kind, 0, 4)]++; } L($"ROAD lanes: junction turn S/L/R/U {ht[0]}/{ht[1]}/{ht[2]}/{ht[3]} link kinds {hk[0]}/{hk[1]}/{hk[2]}/{hk[3]}"); }
        L("ROAD " + rc.Relief); R.StartPractice(0); yield return Fr(0.3f); R.Rig.enabled = false; { int vi = 0; foreach (var vw in new[] { new float[] { 26, -38, 14, 12, -62 }, new float[] { 19.5f, -42, 2.0f, 12, -66 }, new float[] { 14, -66, 2.0f, 8, -58 }, new float[] { 13, -60, 2.0f, 18.5f, -40 }, new float[] { 22, -72, 1.8f, 6, -62 }, new float[] { 12, -64, 2.0f, 8, -84 }, new float[] { 45, -75, 25, 10, -60 }, new float[] { -5, -70, 2.0f, 30, -77 } })
            { var cam = R.Rig.Main; cam.fieldOfView = 65; cam.transform.position = Geo.To3(new Vector2(vw[0], vw[1]), rc.Ground(new Vector2(vw[0], vw[1])) + vw[2]); cam.transform.LookAt(Geo.To3(new Vector2(vw[3], vw[4]), rc.Ground(new Vector2(vw[3], vw[4])) + 1.5f)); yield return Shot("tc_" + vi++, 4); } } R.Rig.enabled = true;
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-look") >= 0) yield break;
        R.StartPractice(0); RouteGuide.On = true; yield return Fr(1f); foreach (var e in X.Log) L($"  ROAD log {e.Text} {e.Points}");
        int f0 = Time.frameCount; float w0 = Time.realtimeSinceStartup; yield return Fr(2f); L($"ROAD fps {(Time.frameCount - f0) / (Time.realtimeSinceStartup - w0):0}");
        RoadDrive(rc); L("ROAD careless driver:"); RoadDrive(rc, false);
        foreach (var k in new[] { "B", "C", "D" }) { if (!rc.Courses.ContainsKey(k)) continue; R.SetRoad(true, k); Bind(); var rk = (RoadCourse)C; R.StartPractice(0); yield return Fr(0.5f); L($"ROAD course {k} route {rk.RouteLength:0}m start {rk.StartPose.P}"); RoadDrive(rk);
            foreach (float sq in k == "D" ? new[] { 40f, 560f, 2250f, 2420f, 2560f, 3400f } : new[] { 40f, 2000f })
            {
                B.ResetTo(rk.PoseAt(sq), true, true, 0f); for (int i = 0; i < 30; i++) B.Simulate(DT); R.Rig.enabled = true; R.Rig.CurrentMode = CameraRig.Mode.Driver; yield return Shot($"r{k}_{sq:0}_d", 6);
                R.Rig.enabled = false; var cm = R.Rig.Main; cm.fieldOfView = 60; cm.transform.position = B.transform.position + Geo.To3(-Geo.Fwd(B.Heading) * 45f, 28f); cm.transform.LookAt(B.transform.position + Geo.To3(Geo.Fwd(B.Heading) * 40f, 0f)); yield return Shot($"r{k}_{sq:0}_a", 3); R.Rig.enabled = true;
            }
        }
        // 표지판: 배치표의 자리마다 20 m 앞 운전석 높이에서 본다
        R.SetRoad(true, "A"); Bind(); rc = (RoadCourse)C; R.StartPractice(0); yield return Fr(0.5f); { var tx = Resources.Load<TextAsset>("Road/signs_a"); int si = 0; foreach (var ln in tx.text.Split('\n')) { var t = ln.Trim().Split(' '); if (t.Length < 6) continue; var ci = System.Globalization.CultureInfo.InvariantCulture; Vector2 sp = new Vector2(float.Parse(t[1], ci), float.Parse(t[2], ci)), sf = new Vector2(float.Parse(t[3], ci), float.Parse(t[4], ci)), sc = sp - sf * (t[0] == "U" ? 18f : 17f);
            R.Rig.enabled = false; var cm = R.Rig.Main; cm.fieldOfView = 50; cm.transform.position = Geo.To3(sc, rc.Ground(sc) + 1.5f); cm.transform.LookAt(Geo.To3(sp + new Vector2(sf.y, -sf.x) * 3f, rc.Ground(sp) + 4f)); yield return Shot($"sg_{si++:00}", 2); R.Rig.enabled = true; } }
        // 로드뷰를 보고 지은 건물: 로드뷰와 같은 자리(카메라 x, y → 보는 곳 x, y, 높이)
        { var bv = new[,] { { 733f, -1501f, 797f, -1530f, 9f }, { 727f, -1440f, 790f, -1540f, 9f }, { 827f, -1447f, 790f, -1520f, 9f }, { 736f, -1560f, 800f, -1610f, 14f }, { 1533f, -1991f, 1565f, -1950f, 10f }, { 1489f, -1908f, 1500f, -1880f, 4f }, { 1643f, -2125f, 1700f, -2080f, 12f }, { 2528f, -2097f, 2545f, -2140f, 6f }, { 2572f, -2037f, 2610f, -2060f, 3f }, { 2590f, -2000f, 2620f, -2018f, 3f }, { 2922f, -1617f, 2940f, -1645f, 7f }, { 2968f, -1590f, 2995f, -1605f, 4f }, { 3149f, -1533f, 3155f, -1562f, 3f }, { 3198f, -1518f, 3175f, -1480f, 6f }, { 3230f, -1518f, 3215f, -1478f, 6f }, { 737f, -1198f, 765f, -1185f, 4f }, { -9f, -235f, 11f, -257f, 6f }, { 229f, 415f, 274f, 416f, 8f }, { 212f, 548f, 260f, 566f, 6f } }; for (int q = 0; q < bv.GetLength(0); q++) { var bc = new Vector2(bv[q, 0], bv[q, 1]); var bt = new Vector2(bv[q, 2], bv[q, 3]); R.Rig.enabled = false; var cm = R.Rig.Main; cm.fieldOfView = 65; cm.transform.position = Geo.To3(bc, rc.Ground(bc) + 2.5f); cm.transform.LookAt(Geo.To3(bt, rc.Ground(bc) + bv[q, 4])); yield return Shot($"bd_{q:00}", 2); R.Rig.enabled = true; } }
        R.SetRoad(true, "A"); Bind(); rc = (RoadCourse)C; R.StartPractice(0); yield return Fr(0.5f);
        // 빠를 때 핸들을 확 꺾으면 타이어가 옆으로 밀리는지(접지 한계), 느릴 때는 예전처럼 도는지
        foreach (float kmh in new[] { 15f, 40f, 70f, 100f })
            foreach (float st in new[] { 0.045f, 1f })
            {
                B.ResetTo(rc.PoseAt(2300f), true, true, 8f); B.ParkingBrake = false; B.AutoSlot = 3; B.Gear = 4; float ms = 0f, ma = 0f, h0 = B.Heading; Vector2 p0 = B.Pos;
                for (int i = 0; i < 75; i++) { B.SteerWheelDeg = Mathf.Min(st * B.Spec.SteeringLock, i * 10f); if (i == 0) B.Speed = kmh / 3.6f; B.Simulate(0.02f); ms = Mathf.Max(ms, B.SlipAngle); ma = Mathf.Max(ma, Mathf.Abs(B.LatAccel)); }
                float kin = kmh / 3.6f * Mathf.Tan(st * B.Spec.MaxWheelAngle * Mathf.Deg2Rad) / B.Spec.Wheelbase * 57.3f;
                L($"ROAD physics {kmh}km/h steer {st:0.00}: yaw {(B.YawRate * 57.3f):0.0}deg/s (no-slip {kin:0.0}) slip {ms * 57.3f:0.0}deg latAcc {ma:0.0}m/s2 latVel {B.LatVel:0.00} turned {(B.Heading - h0) * 57.3f:0}deg moved {(B.Pos - p0).magnitude:0}m now {B.SpeedKmh:0}km/h");
            }
        // 다른 차: 몇 곳에 내 차를 세워 두고 60초씩 돌린다. 내 차는 오른쪽 깜빡이를 켠다(옆 차로 차가 비켜 주거나 막는 판단을 센다)
        Options.Traffic = 3; var ai = R.Traffic;
        if (ai == null) L("ERROR ROAD traffic: no RoadAI");
        else foreach (float s in new[] { 300f, 1600f, 2800f, 4000f })
        {
            B.ResetTo(rc.PoseAt(s), true, true, 8f); rc.Track(B.Pos); B.RightSignal = true; var tw = System.Diagnostics.Stopwatch.StartNew(); int maxClose = 0;
            for (int i = 0; i < 1200; i++) { ai.Step(B, 0.05f, 75); if (i % 100 == 99) { var st = ai.Stats(); int k = st.IndexOf("close<3m "); int c = int.Parse(st.Substring(k + 9).Split(' ')[0]); if (c > maxClose) maxClose = c; } }
            L($"ROAD traffic s={s:0}: {ai.Stats()} worst close {maxClose} ms/step {tw.ElapsedMilliseconds / 1200f:0.00}"); B.RightSignal = false; yield return null;
        }
        // 화면
        foreach (float s in new[] { 10f, 300f, 700f, 950f, 1120f, 1250f, 1600f, 1690f, 2200f, 2800f, 3150f, 3290f, 3400f, 3560f, 4000f, 4600f, 5300f })
        {
            for (float q = s - 90f; q < s; q += 2f) rc.Track(rc.PoseAt(q).P); // 지하차도로 들어왔는지 기억시킨다
            B.ResetTo(rc.PoseAt(s), true, true, 8f); rc.Track(B.Pos); for (int i = 0; i < 30; i++) { B.Simulate(DT); rc.Track(B.Pos); } if (ai != null) for (int i = 0; i < 400; i++) ai.Step(B, 0.05f, 75);
            R.Rig.enabled = true; R.Rig.CurrentMode = CameraRig.Mode.Driver; yield return Shot($"r_{s:0}_d", 6);
            R.Rig.enabled = false; var cam = R.Rig.Main; cam.fieldOfView = 60; cam.transform.position = B.transform.position + Geo.To3(-Geo.Fwd(B.Heading) * 45f, 28f); cam.transform.LookAt(B.transform.position + Geo.To3(Geo.Fwd(B.Heading) * 40f, 0f)); yield return Shot($"r_{s:0}_a", 3);
            R.Rig.enabled = true;
        }
        // 다른 차 가까이(바퀴·차종 확인): 내 차 앞쪽에서 가장 가까운 차를 옆에서 본다
        { B.ResetTo(rc.PoseAt(2200f), true, true, 8f); if (ai != null) for (int i = 0; i < 600; i++) ai.Step(B, 0.05f, 75); R.Rig.enabled = false; var cam = R.Rig.Main; int n = 0;
          foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { if (r.name != "AICar" || !r.gameObject.activeInHierarchy || n >= 3) continue; var t = r.transform; cam.fieldOfView = 50; cam.transform.position = t.position + t.right * 6.5f + t.forward * 1.5f + Vector3.up * 1.6f; cam.transform.LookAt(t.position + Vector3.up * 0.7f); yield return Shot($"r_car{n++}", 2); }
          R.Rig.enabled = true; }
        // 경로 위 신호 교차로마다 정지선 40 m 앞에서 본 모습
        { var seen = new HashSet<int>(); int n = 0;
          for (float q = 20f; q < rc.RouteLength - 20f && n < 12; q += 2f)
          {
              Vector2 p, d; float dz = rc.RouteAt(q, out p, out d); float u, o; var ln = rc.Find(p, d, 2f, dz < -1.5f, out u, out o);
              if (ln == null || ln.Junction || ln.Stop < 0 || rc.AppJ[ln.Stop] < 0 || ln.Length - u > 3f || !seen.Add(ln.Stop)) continue; n++;
              B.ResetTo(rc.PoseAt(q - 22f), true, true, 8f); rc.Track(B.Pos); for (int i = 0; i < 30; i++) { B.Simulate(DT); rc.Track(B.Pos); }
              R.Rig.enabled = true; R.Rig.CurrentMode = CameraRig.Mode.Driver; float lf; bool go = rc.MayGo(ln.Stop, 0, out lf);
              L($"ROAD signal {rc.Junctions[rc.AppJ[ln.Stop]].Name} s={q:0} light {rc.Light(ln.Stop)} straight {go}"); { float bd = 1e9f; Vector3 bp = Vector3.zero; int cnt = 0; foreach (var r2 in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { if (r2.name != "ArrowLamp") continue; cnt++; float dd = (r2.transform.position - Geo.To3(p, 0f)).magnitude; if (dd < bd) { bd = dd; bp = r2.transform.position; } } var ap = rc.App[ln.Stop]; L($"   lamps {cnt} nearest {bd:0} at {bp} stop {ap.Mid} junction {rc.Junctions[rc.AppJ[ln.Stop]].C} ground {rc.Ground(p):0.0}"); } yield return Shot($"r_sig{n}", 4);
          } }
        // 차선을 가까이서
        foreach (float q in new[] { 150f, 1800f, 3900f })
        {
            B.ResetTo(rc.PoseAt(q), true, true, 8f); rc.Track(B.Pos); R.Rig.enabled = false; var cam = R.Rig.Main; cam.fieldOfView = 60;
            cam.transform.position = B.transform.position + Geo.To3(Geo.Fwd(B.Heading) * 4f + Geo.Right(B.Heading) * 1.6f, 0.9f); cam.transform.rotation = Quaternion.LookRotation(Geo.To3(Geo.Fwd(B.Heading), -0.12f)); yield return Shot($"r_line{q:0}", 3); R.Rig.enabled = true;
        }
        // 로드뷰와 같은 자리에서 본 모습(카카오맵 2026년 6~7월과 나란히 비교): (위치 x, y, 눈높이, 바라보는 방위각°(북=0, 동=90), 이름)
        R.Rig.enabled = false;
        foreach (var v in new[] { new Vector4(118f, 3f, 260f, 0f), new Vector4(118f, -40f, 300f, 1f), new Vector4(30f, -76f, 20f, 2f), new Vector4(30f, -76f, 140f, 3f), new Vector4(30f, -76f, 230f, 4f), new Vector4(720.8f, -1248f, 81f, 5f), new Vector4(679f, -745.7f, 149f, 6f), new Vector4(316.8f, -640.1f, 200f, 7f), new Vector4(722.2f, -1417.5f, 186f, 8f), new Vector4(1563.9f, -2014f, 135f, 9f), new Vector4(-163.9f, -873.5f, 359f, 10f), new Vector4(-187.8f, -873.5f, 180f, 11f), new Vector4(-184.3f, -588f, 178f, 12f), new Vector4(-187.8f, -604.1f, 290f, 13f), new Vector4(-97.5f, -305.1f, 48f, 14f), new Vector4(-57.9f, -279.8f, 136f, 15f), new Vector4(15.3f, -185.6f, 300f, 16f), new Vector4(48.4f, -177.7f, 100f, 17f), new Vector4(196f, 560f, 20f, 18f), new Vector4(196f, 560f, 300f, 19f), new Vector4(205f, 300f, 60f, 20f), new Vector4(190f, 700f, 330f, 21f), new Vector4(120f, 300f, 170f, 22f), new Vector4(330f, 225f, 260f, 23f) })
        {
            var cam = R.Rig.Main; Vector2 p = new Vector2(v.x, v.y); float az = v.z * Mathf.Deg2Rad; cam.fieldOfView = 70;
            cam.transform.position = Geo.To3(p, rc.Ground(p) + 2.5f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(az), 0.08f, Mathf.Cos(az)));
            yield return Shot("r_rv" + (int)v.w, 6);
        }
        R.Rig.enabled = true;
        R.Rig.enabled = false; { var cam = R.Rig.Main; Vector2 p, d; rc.RouteAt(1300f, out p, out d); cam.transform.position = Geo.To3(p, 420f); cam.transform.rotation = Quaternion.Euler(90, 0, 0); cam.fieldOfView = 70; yield return Shot("r_top", 6); } R.Rig.enabled = true;
    }

    IEnumerator Start()
    {
        dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "shots"); Directory.CreateDirectory(dir); log = new StreamWriter(dir + "/log.txt");
        Application.logMessageReceived += (m, s, t) => { if (t != LogType.Log) L($"[{t}] {m} {s}"); };
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-audio") < 0) AudioListener.volume = 0f; // 시험 중에는 소리를 내지 않는다
        Application.runInBackground = true; yield return null; yield return null;
        R = FindAnyObjectByType<SimRoot>(); Bind(); L($"tasks {C.Tasks.Count} route {C.RouteLength:0}m startup {Time.realtimeSinceStartup:0.0}s");
        R.Sfx.OnSay += k => { lastVoice = k; L($"VOICE {k} t={X.TotalTime:0.0}"); };

        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-road") >= 0) { yield return RoadTest(); L("DONE"); log.Close(); Application.Quit(); yield break; }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-quick") >= 0)
        {
            foreach (var c in Resources.LoadAll<AudioClip>("Voice")) L($"CLIP {c.name} {c.length:0.00}s {c.frequency} loaded {c.loadState}");
            R.StartPractice(C.Tasks.Count); B.InputEnabled = false; B.Gear = 2; B.Speed = 2;
            {
                var src = R.GetComponents<AudioSource>();
                for (int g = 0; g < 6000 && !C.Emergency.SirenOn; g++) { B.ClutchPedal = 1; B.Speed = 3; B.ParkingBrake = false; B.SteerWheelDeg = 0; B.Simulate(DT); X.Tick(DT); }
                L($"AUDIO siren on {C.Emergency.SirenOn}");
                for (int k = 1; k <= 8; k++) L($"AXIS {k} {Input.GetAxisRaw("BusPad" + k)}");
                float t2 = Time.realtimeSinceStartup; string was = "";
                while (Time.realtimeSinceStartup - t2 < 4)
                {
                    Hold();
                    string now = $"voice {src[3].isPlaying}:{(src[3].clip ? src[3].clip.name : "")} alarm {src[1].isPlaying}";
                    if (now != was) { L($"AUDIO +{Time.realtimeSinceStartup - t2:0.00}s {now}"); was = now; }
                    yield return null;
                }
            }
            yield return CourseLook("bus", new Vector3(47.5f, 98f, 35f), 48); R.GoMenu();
            L($"QUICK before: connected {GamePad.Connected} active {GamePad.Active}");
            R.StartPractice(0); yield return null; yield return null; yield return Shot2("q_key");
            GamePad.Simulated = default(PadState); yield return null; yield return null; L($"QUICK plugged, untouched: connected {GamePad.Connected} active {GamePad.Active} msg {R.BusMsg}"); yield return Shot2("q_pad");
            R.GoMenu(); yield return Fr(.3f); yield return Shot2("q_menu"); R.ShowHelp = true; yield return Shot2("q_help"); R.ShowHelp = false;

            // 1종 보통(트럭)·2종 보통(승용차) 외형·운전석·메뉴·코스 맵 화면 캡처 점검
            GamePad.Simulated = null; yield return null;
            foreach (var lk in new[] { LicenseKind.Class1Manual, LicenseKind.Class1Auto, LicenseKind.Class2Manual, LicenseKind.Class2Auto })
            {
                Switch(lk); yield return Fr(.2f);
                L($"QUICK switch {lk}: tasks {C.Tasks.Count} route {C.RouteLength:0}m auto {B.Spec.AutoTransmission} len {B.Spec.Length:0.00}m w {B.Spec.Width:0.00}m");
            }
            Switch(LicenseKind.Class1Manual);
            if (File.Exists(DriveLog.FilePath)) File.Delete(DriveLog.FilePath);
            for (int k = 0; k < 4; k++)
            {
                R.StartPractice(1); yield return null; B.InputEnabled = false; B.ParkingBrake = k == 0; B.BrakePedal = k == 1 ? .5f : 0; B.Gear = k == 2 ? 3 : k == 3 ? 2 : 1; B.ClutchPedal = 0; yield return Fr(.6f);
                L($"QUICK stall {k}: on {B.EngineOn} {R.BusMsg.Replace('\n', ' ')}"); string[] want = { "주차브레이크", "브레이크를 밟을", "3단은", "2단으로" }; if (B.EngineOn || !R.BusMsg.Contains(want[k])) L("[Err] stall reason"); if (k == 1) yield return Shot2("q_stall"); B.InputEnabled = true;
            }
            L($"QUICK stall log lines {File.ReadAllLines(DriveLog.FilePath).Length}");
            yield return CourseLook("reg", new Vector3(26f, 118f, 51f), 48); R.GoMenu(); yield return Fr(.2f); yield return Shot2("q_menu_c1m");
            R.StartPractice(1); B.Headlight = true; yield return Fr(.2f); yield return Shot2("q_truck_cab");
            {
                var cam = R.Rig.Main; R.Rig.enabled = false; var bt = B.transform;
                cam.transform.position = bt.TransformPoint(new Vector3(3.4f, 1.5f, 6.2f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, 0.95f, 1.3f))); cam.fieldOfView = 45; yield return Shot2("q_truck_fr");
                cam.transform.position = bt.TransformPoint(new Vector3(-3.6f, 1.6f, -3.5f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, 0.95f, 1.0f))); yield return Shot2("q_truck_rear");
                cam.transform.position = bt.TransformPoint(new Vector3(-7f, 1.2f, 1.2f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, 0.95f, 1.2f))); yield return Shot2("q_truck_side");
                foreach (float z in new[] { -1f, 1f }) { cam.transform.position = bt.TransformPoint(new Vector3(-1.9f, 1.55f, 3.5f + z * 1.1f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(-1.0f, 1.4f, 3.5f))); cam.fieldOfView = 36; yield return Shot2("q_truck_mirror" + (z < 0 ? "_back" : "_front")); }
                cam.transform.position = new Vector3(58f, 102f, 41f); cam.transform.rotation = Quaternion.Euler(90, 0, 0); cam.fieldOfView = 48; yield return Shot2("q_reg_map");
                cam.fieldOfView = 68; R.Rig.enabled = true;
            }
            Switch(LicenseKind.Class2Auto); L("QUICK switch " + SimRoot.LastSwitch); yield return Fr(.2f); yield return Shot2("q_menu_c2a"); R.SetRoad(true, "D"); L("QUICK switch " + SimRoot.LastSwitch); Bind(); yield return Fr(.5f); yield return Shot2("q_menu_road"); R.SetRoad(true, "B"); L("QUICK switch " + SimRoot.LastSwitch); R.SetRoad(false); L("QUICK switch " + SimRoot.LastSwitch); Bind(); yield return Fr(.3f); R.Rig.CurrentMode = CameraRig.Mode.Overview; yield return Fr(.3f); yield return Shot2("q_field_merged"); { var hud0 = R.St; R.St = SimRoot.State.Driving; R.Rig.enabled = false; var cm = R.Rig.Main; cm.fieldOfView = 60; foreach (var v in new[] { new Vector3(26f, 70f, -70f), new Vector3(-60f, 40f, 50f), new Vector3(26f, 140f, 50.1f) }) { cm.transform.position = v; cm.transform.LookAt(new Vector3(26f, 0f, 50f)); yield return Fr(.3f); yield return Shot("q_merged_" + (int)v.x + "_" + (int)v.y, 3); } R.Rig.enabled = true; R.St = hud0; }
            R.ShowHelp = true; yield return Shot2("q_help_c2a"); R.ShowHelp = false;
            R.StartPractice(1); B.Headlight = true; B.HighBeam = true; yield return Fr(.2f); yield return Shot2("q_sedan_cab");
            {
                var cam = R.Rig.Main; R.Rig.enabled = false; var bt = B.transform;
                cam.transform.position = bt.TransformPoint(new Vector3(3.2f, 1.35f, 5.8f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, 0.78f, 1.3f))); cam.fieldOfView = 44; yield return Shot2("q_sedan_fr");
                cam.transform.position = bt.TransformPoint(new Vector3(-3.4f, 1.4f, -3.2f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, 0.78f, 1.1f))); yield return Shot2("q_sedan_rear");
                cam.transform.position = bt.TransformPoint(new Vector3(-6f, 1.1f, 1.2f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(0, 0.75f, 1.2f))); yield return Shot2("q_sedan_side");
                foreach (float z in new[] { -1f, 1f }) { cam.transform.position = bt.TransformPoint(new Vector3(-1.7f, 1.2f, 2.05f + z * 1.0f)); cam.transform.LookAt(bt.TransformPoint(new Vector3(-0.95f, 0.98f, 2.05f))); cam.fieldOfView = 36; yield return Shot2("q_sedan_mirror" + (z < 0 ? "_back" : "_front")); }
                cam.fieldOfView = 68; R.Rig.enabled = true;
            }
            Switch(LicenseKind.Class1Large);

            yield return PhoneTest();
            Switch(LicenseKind.Class1Large);
            GamePad.Simulated = null; yield return null; yield return null; L($"QUICK unplugged: connected {GamePad.Connected} active {GamePad.Active} msg {R.BusMsg}");
            GamePad.Simulated = default(PadState); yield return null; yield return null; L($"QUICK replugged: active {GamePad.Active}");
            foreach (var z in new[] { (960, 540), (900, 900), (1500, 500) })
            {
                Screen.SetResolution(z.Item1, z.Item2, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(.6f); L($"QUICK size {Screen.width}x{Screen.height}");
                R.GoMenu(); yield return Fr(.2f); yield return Shot2($"w{z.Item1}_menu"); R.StartPractice(0); yield return Fr(.2f); yield return Shot2($"w{z.Item1}_drive");
            }
            R.GoMenu(); R.ToggleFullscreen(); yield return new WaitForSecondsRealtime(1.5f); L($"QUICK full {Screen.fullScreen} {Screen.width}x{Screen.height}"); R.ToggleFullscreen(); yield return new WaitForSecondsRealtime(1.5f); L($"QUICK back {Screen.fullScreen} {Screen.width}x{Screen.height}");
            L("DONE"); log.Close(); Application.Quit(); yield break;
        }

        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-phonehold") >= 0) { PhoneDash.Start(); File.WriteAllText(dir + "/phone.txt", PhoneDash.Url); R.ShowPhone = true; yield return Shot2("phone_panel"); R.ShowPhone = false; var mc = R.Rig.Main; R.Rig.enabled = false; mc.transform.position = new Vector3(16f, 48f, 56f); mc.transform.rotation = Quaternion.Euler(90, 0, 0); mc.fieldOfView = 58; yield return Shot2("bus_corner_west"); mc.transform.position = new Vector3(78f, 48f, 10f); yield return Shot2("bus_corner_east"); R.Rig.enabled = true; float pt = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - pt < 900 && !File.Exists(dir + "/phone.stop")) yield return null; L("DONE"); log.Close(); Application.Quit(); yield break; }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-audio") >= 0) { yield return AudioTest(); L("DONE"); log.Close(); Application.Quit(); yield break; }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-look") >= 0) { yield return LookTest(); L("DONE"); log.Close(); Application.Quit(); yield break; }
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pad") >= 0) { yield return PadTest(); L("DONE"); log.Close(); Application.Quit(); yield break; }

        // ---- practice spawns check across large & regular ----
        foreach (var lk in new[] { LicenseKind.Class1Large, LicenseKind.Class1Manual, LicenseKind.Class2Auto })
        {
            Switch(lk);
            for (int i = 0; i <= C.Tasks.Count; i++)
            {
                R.StartPractice(i); B.InputEnabled = false;
                bool onRoad = C.OnRoad(B.WheelPos(0), 0) && C.OnRoad(B.WheelPos(1), 0) && C.OnRoad(B.WheelPos(2), 0) && C.OnRoad(B.WheelPos(3), 0);
                L($"spawn {lk} #{i + 1} onroad {onRoad} score {X.Score}");
                if (!onRoad) L($"[Error] offroad spawn {lk} #{i + 1} at {B.Pos}");
            }
        }

        // ---- 1종 대형 실전 시험 2회 ----
        Switch(LicenseKind.Class1Large);
        for (int run = 0; run < 2; run++)
        {
            emCount = 0; Random.InitState(100 + run);
            L($"==== EXAM RUN {run + 1} (Class1Large)"); R.StartExam(); B.InputEnabled = false; B.Belt = true; B.EngineOn = true; B.EngineRadS = 68; B.AirBar = 8; B.Gear = 2; R.AwaitOrder = false; X.Begin(true, 0);
            B.LeftSignal = true; Follow(0, 73.35f, W, () => Fx < 77); B.LeftSignal = false; Follow(0, 73.35f, W, () => Fx < 69.4f, 3); Wait(1); P("crosswalk");
            Follow(0, 73.35f, W, () => Fx < 50, 3); Wait(3.5f); P("hill"); Follow(0, 73.35f, W, () => B.Pos.x < 21.2f); P("after hill");
            Plan("to W road", 12.6f, 60, S, .6f, 2); Plan("to crank", 19.5f, 46.2f, E, .5f, 1.5f, 6);
            Plan("crank in", 32.4f, 51.85f, N, .9f, 2f, 25, .04f, 1.5f, true);
            Plan("crank out", 43.2f, 61.0f, E, .6f, 1.2f, 12, .04f, 1.5f, true); P("after crank"); Plan("to I1", 52.6f, 52.5f, S, .5f, 1f, 8); Follow(52.5f, 0, S, () => Fy < 43, 3); Green(0);
            Plan("I1 straight", 50.6f, 23, S, .3f, 1.5f); P("after I1"); Follow(50.6f, 0, S, () => B.Pos.y < 13); Plan("S entry", 38.9f, 12.6f, N, .5f, 1.5f, 10);
            Plan("S mid", 25.4f, 20.1f, -2.3562f, .8f, 1.5f, 15, .04f, 1.5f);
            Plan("S exit", 11.9f, 27.2f, N, .8f, 1f, 20, .04f, 1.5f); Plan("from S", 25, 33.2f, E, .7f, 2); P("after S"); Follow(0, 33f, E, () => Fx > 44.5f); Green(1); Follow(0, 33f, E, () => B.Pos.x > 49); P("in I2");
            Plan("T forward", 63.4f, 17, S, 1.2f, 8, 20, .04f, 1.5f, true); P("in T");
            Plan("T reverse", 72.95f, 15.1f, W, .5f, .12f, 4, .04f, 1.2f, true);
            Plan("T out", 64.3f, 28.5f, N, 2.5f, 1.5f, 40, .04f, 1.2f, true); P("after T"); Plan("to E road", 79.2f, 19, S, .5f, 1.5f, 5, .05f, 2, true); Follow(79.2f, 0, S, () => B.Pos.y < 11);
            Plan("SE", 70, 1f, W, .5f, 2); Plan("to S leg", 54.1f, 12.5f, N, .35f, 1.5f); Follow(54.1f, 0, N, () => Fy > 24); B.LeftSignal = true; Green(0);
            Plan("I3 left", 40, 37.3f, W, .5f, 2); B.LeftSignal = false; P("after I3"); Follow(0, 37.3f, W, () => B.Pos.x < 13); Plan("to rail", 2.2f, 29, S, .5f, 1.5f, 6); Follow(2.1f, 0, S, () => Fy < 19.2f, 3); Wait(1); P("rail");
            Follow(2.1f, 0, S, () => B.Pos.y < 7); Plan("to gear", 12, -3f, E, .5f, 2); Follow(0, -3f, E, () => Fx > 21.8f, 5); B.Gear = 3; Follow(0, -3f, E, () => Fx > 44, 6.5f);
            Follow(0, -3f, E, () => Fx > 60, 6.5f); B.Gear = 2; Follow(0, -3f, E, () => B.Pos.x > 73, 5); P("after gear");
            Plan("NE corner", 83, 9, N, .4f, 2); Follow(83, 0, N, () => B.Pos.y > 20); Plan("pass bay", 70.8f, 36.2f, W, .35f, 1);
            Plan("park", 78.5f, 39.82f, W, .06f, 1.0f, 1.2f, .03f, 1f, true, .4f); Wait(1);
            Plan("park out", 69.6f, 36.3f, W, .25f, .5f, 6, .05f, 1f, true, .4f); P("after park"); Follow(0, 36.2f, W, () => Fx < 61.9f, 2); B.RightSignal = true; Green(1); P("I4");
            Plan("I4 right", 56.6f, 43.8f, N, .45f, 1.2f, 8); P("after I4"); B.RightSignal = false; Plan("to end", 66, 49.2f, E, .5f, 2); B.RightSignal = true; Follow(0, 49.2f, E, () => X.Finished || Fx > 86);
            L($"EXAM RUN {run + 1} finished={X.Finished} passed={X.Passed} score={X.Score} time={X.TimeUsed:0}/{X.TimeLimit:0} emergencies={emCount} state={R.St} reason={X.FailReason}"); foreach (var e in X.Log) L($"   {e.Time:0.0} {e.Points} {e.Text}");
        }

        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bus") >= 0) { L("DONE"); log.Close(); Application.Quit(); yield break; }
        // ---- 1종 보통(수동/자동) · 2종 보통(수동/자동) 실전 시험 각 1회 (총 4회 = RUN 3..6) ----
        RunRegularExam(LicenseKind.Class1Manual, 3, 201);
        RunRegularExam(LicenseKind.Class1Auto, 4, 202);
        RunRegularExam(LicenseKind.Class2Manual, 5, 203);
        RunRegularExam(LicenseKind.Class2Auto, 6, 204);

        // ---- negative & curb/structure collision checks ----
        Switch(LicenseKind.Class1Large);
        void Neg(string n, int task, System.Action a) { R.StartPractice(task); B.InputEnabled = false; B.ForceDriveGear(2); a(); string s = n + ": score " + X.Score; foreach (var e in X.Log) s += " | " + e.Points + " " + e.Text; L("NEG " + s); }
        Neg("cross centre line DQ", 5, () => { B.Pos = new Vector2(42f, 37.4f); B.Heading = W; for (int i = 0; i < 300; i++) Step(-.25f, 2f); });
        Neg("touch centre line ok", 5, () => { B.Pos = new Vector2(42f, 35.2f + .08f + B.Spec.FrontTrack / 2); B.Heading = W; for (int i = 0; i < 100; i++) Step(0, 2f); });
        Neg("no belt", 0, () => { B.Belt = false; B.LeftSignal = true; Follow(0, 73.35f, W, () => Fx < 79); });
        Neg("no left signal", 0, () => Follow(0, 73.35f, W, () => Fx < 79));
        Neg("crosswalk no stop", 1, () => Follow(0, 73.35f, W, () => Fx < 62));
        Neg("crosswalk early stop", 1, () => { Follow(0, 73.35f, W, () => Fx < 72); Wait(1); Follow(0, 73.35f, W, () => Fx < 62); });
        Neg("hill no stop", 2, () => Follow(0, 73.35f, W, () => Fx < 40));
        Neg("crank straight", 3, () => { B.Pos = new Vector2(16f, 46.2f); B.Heading = E; Follow(0, 46.2f, E, () => Fx > 40); });
        Neg("red light I1", 4, () => { while (C.Signal.State(0) != Signal.Red) Wait(.1f); Follow(52.5f, 0, S, () => Fy < 38); });
        Neg("I3 left without signal", 8, () => { Green(0); Follow(54.1f, 0, N, () => Fy > 27); });
        Neg("I4 right on red after stop, with signal", 12, () => { Follow(0, 36.2f, W, () => Fx < 62.2f); while (C.Signal.State(1) != Signal.Red) Wait(.1f); Wait(1); B.RightSignal = true; Follow(0, 36.2f, W, () => Fx < 60.5f); });
        Neg("T skipped", 7, () => { Plan("T in", 63.4f, 19, S, 1f, 1.5f, 12, .04f, 1.5f, true); B.Gear = -1; for (int i = 0; i < 900; i++) Step(0, -2); });
        Neg("gear no shift", 10, () => Follow(0, -3, E, () => Fx > 68, 5));
        Neg("emergency ignored", C.Tasks.Count, () => { bool seen = false; while (Fx > 14) { B.ClutchPedal = 1; B.Speed = 3; B.ParkingBrake = false; B.SteerWheelDeg = 0; B.Simulate(DT); X.Tick(DT); seen |= C.Emergency.SirenOn; } L("  siren seen " + seen); });
        Neg("over 20kmh", 1, () => Follow(0, 73.35f, W, () => Fx < 72, 7));
        Neg("end no signal", 13, () => Follow(0, 49.2f, E, () => Fx > 85));
        Neg("kerb climb", 4, () => { for (int i = 0; i < 900; i++) Step(.5f, 2.2f); L($"  kerb climb roll={B.Roll * 57.3f:0.0}deg onCurb={B.AnyWheelOnCurb}"); });
        Neg("curb low-speed block", 0, () => { B.Pos = new Vector2(30f, -3.4f); B.Heading = E + 0.22f; B.Throttle = 0f; float minY = 99f; for (int i = 0; i < 600; i++) { Step(0f, 0.7f); for (int w = 0; w < 4; w++) minY = Mathf.Min(minY, B.WheelPos(w).y); } L($"  curb low-speed pos={B.Pos} minWheelY={minY:0.00} (edge y=-5) onCurb={B.AnyWheelOnCurb}"); });
        Neg("structure crash barrier", 0, () => { B.Pos = new Vector2(8.6f, 55f); B.Heading = S; for (int i = 0; i < 600; i++) Step(0f, 2.5f); L($"  barrier stop y={Fy:0.00} (barrier 41.7)"); });

        // 1·2종 보통 감점·실격 시험
        Switch(LicenseKind.Class2Auto);
        Neg("reg device timeout", 0, () => { Wait(50f); });
        Neg("reg over 20kmh (-3)", 2, () => Follow(47.15f, 0, N, () => Fy > 35.5f, 6.8f));
        Neg("reg curb touch DQ", 1, () => { for (int i = 0; i < 600; i++) Step(0.45f, 1.5f); });
        Neg("reg accel slow (-10)", 6, () => Follow(3.3f, 0, S, () => Fy < 29f, 4.2f));
        Neg("reg T no handbrake (-10)", 4, () =>
        {
            Follow(30.5f, 0, S, () => B.Pos.y < 48f, 3.8f);
            Plan("neg T in", 13.5f, 40.4f, W, 1.1f, 3.0f, 18, .04f, 1.6f, true);
            Plan("neg T rev", 17.1f, 34.65f, N, .45f, .10f, 4, .04f, 1.2f, true, .35f);
            // 주차브레이크 체결 없이 바로 탈출
            Plan("neg T out", 28.2f, 40.2f, E, 1.3f, .9f, 35, .04f, 1.4f, true, .4f);
        });
        Neg("reg centre line (-15)", 5, () => { Follow(0, 79.5f, E, () => Fx > 24f, 4f); });
        Neg("reg lane line at start (-15)", 1, () => { B.LeftSignal = true; Follow(48.1f, 0, N, () => Fy > 26f, 4f); });
        Neg("reg edge line (-15)", 5, () => { Follow(0, 77.62f, E, () => Fx > 24f, 4f); });
        Neg("reg red light DQ", 5, () => { while (C.Signal.State(1) != Signal.Red) Wait(.1f); Follow(0, 78.25f, E, () => Fx > 27f, 4f); });
        Neg("reg fresh yellow ok", 5, () => { B.LeftSignal = true; Green(1); Follow(0, 78.25f, E, () => Fx > 24.7f, 4f); while (!(C.Signal.State(1) == Signal.Yellow)) Wait(.02f); Follow(0, 78.25f, E, () => B.Pos.x > 34f, 4f); });
        Neg("reg stop past line on yellow DQ", 5, () => { B.LeftSignal = true; Green(1); Follow(0, 78.25f, E, () => Fx > 24.7f, 4f); while (!(C.Signal.State(1) == Signal.Yellow)) Wait(.02f); Follow(0, 78.25f, E, () => Fx > 26.1f, 4f); Wait(1f); });
        Neg("reg intersection 35s stop: -5 only", 5, () => { B.LeftSignal = true; Follow(0, 78.25f, E, () => Fx > 24f, 4f); Green(1); Follow(0, 78.25f, E, () => Fx > 32f, 4f); Wait(35f); });
        Neg("reg hill roll 60cm (-10)", 2, () => { Follow(47.15f, 0, N, () => Fy > 41.5f, 3.6f); Wait(3.5f); float x0 = Fy; while (x0 - Fy < .6f) Step(0, -1f); Follow(47.15f, 0, N, () => Fy > 50f, 3.6f); });
        Neg("reg hill roll 1.1m DQ", 2, () => { Follow(47.15f, 0, N, () => Fy > 41.5f, 3.6f); Wait(3.5f); float x0 = Fy; while (x0 - Fy < 1.1f) Step(0, -1f); });
        Neg("reg start after 25s: no deduction", 1, () => { Wait(25f); B.LeftSignal = true; Follow(47.15f, 0, N, () => Fy > 20.5f, 4f); B.LeftSignal = false; Follow(47.15f, 0, N, () => B.Pos.y > 25f, 4f); });
        Neg("reg auto accel kept to the end: ok", 6, () => { Follow(3.3f, 0, S, () => Fy < 76f, 4.5f); Follow(3.3f, 0, S, () => Fy < 33f, 6.4f); });
        Neg("reg auto accel dropped early (-10)", 6, () => { Follow(3.3f, 0, S, () => Fy < 76f, 4.5f); Follow(3.3f, 0, S, () => Fy < 47f, 6.4f); Follow(3.3f, 0, S, () => Fy < 32f, 4.5f); });
        Switch(LicenseKind.Class1Manual);
        Neg("reg manual accel 1-2-1: ok", 6, () => { B.ForceDriveGear(1); Follow(3.3f, 0, S, () => Fy < 73f, 4.5f); B.ForceDriveGear(2); Follow(3.3f, 0, S, () => Fy < 38f, 6.4f); B.ForceDriveGear(1); Follow(3.3f, 0, S, () => Fy < 32f, 4.5f); });
        Neg("reg manual accel no shift DQ", 6, () => { B.ForceDriveGear(2); Follow(3.3f, 0, S, () => Fy < 32f, 6.4f); });
        Neg("reg manual accel no downshift DQ", 6, () => { B.ForceDriveGear(2); Follow(3.3f, 0, S, () => Fy < 73f, 4.5f); B.ForceDriveGear(3); Follow(3.3f, 0, S, () => Fy < 32f, 6.4f); });

        L("DONE"); log.Close(); Application.Quit();
    }
}
