using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 진입점. 어떤 씬이든 Play 를 누르면 자동으로 생성되어 코스·차량·카메라·UI를 전부 코드로 만든다.
    /// 메뉴에서 5종 면허(1종 대형, 1종 보통 수동/자동, 2종 보통 수동/자동)를 실시간으로 전환할 수 있다.
    /// </summary>
    public class SimRoot : MonoBehaviour
    {
        public enum State { Menu, Driving, Paused, Result }

        static bool booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { booted = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (booted) return;
            booted = true;
            var go = new GameObject("BusLicenseSim");
            DontDestroyOnLoad(go);
            go.AddComponent<SimRoot>();
        }

        public State St;
        public LicenseKind License = LicenseKind.Class1Large;
        public bool ExamMode;
        public bool AwaitOrder;
        public bool ShowHelp;
        public bool ShowPhone;
        public bool ShowSettings;
        /// <summary>도로주행 코스(용인 A코스). 1종 대형에는 없다.</summary>
        public bool RoadMode; public RoadAI Traffic;
        /// <summary>도로주행 코스 이름(A·B·C·D).</summary>
        public static string RoadCourseName = "A";
        public RoadCourse Road { get { return Course as RoadCourse; } }
        public CourseData Course;
        public BusController Bus;
        public ExamManager Exam;
        public CameraRig Rig;
        public Sfx Sfx;
        public ExamTerminal Terminal;
        public string BusMsg = "";
        public float BusMsgT;

        Hud hud;
        Vector2 prepPos;
        ReflectionProbe reflection;
        GameObject worldHolder;
        public RouteGuide Guide;
        /// <summary>마지막으로 코스·면허를 바꾸는 데 걸린 시간(시험용 기록).</summary>
        public static string LastSwitch = "";

        void Awake()
        {
            Application.targetFrameRate = 120;
            DisableSceneDefaults();
            MeshKit.Font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "NanumGothic", "Gulim", "Arial" }, 32);
            SetupLighting();

            Sfx = gameObject.AddComponent<Sfx>();
            Sfx.Init();

            Exam = new ExamManager { Sfx = Sfx };
            Exam.OnFinished = () => { St = State.Result; if (Bus != null) Bus.InputEnabled = false; };

            if (!PhoneDash.TestMode) // 지난번에 고른 시험·면허·코스
            {
                int lk = PlayerPrefs.GetInt("lastLicense", (int)License); if (lk >= 0 && lk < 5) License = (LicenseKind)lk;
                RoadCourseName = PlayerPrefs.GetString("lastCourse", "A"); RoadMode = PlayerPrefs.GetInt("lastRoad", 0) == 1 && LicenseSpec.IsRegular(License);
            }
            BuildWorld(License, true);

            GamePad.OnConnection += PadChanged;
            hud = new Hud(this);
            St = State.Menu;
            PhoneDash.AutoStart();
        }

        public void SetLicense(LicenseKind kind)
        {
            if (kind == License && Course != null && Bus != null) return;
            if (!LicenseSpec.IsRegular(kind)) RoadMode = false;
            Exam.Stop();
            Sfx.StopVoice();
            License = kind;
            BuildWorld(kind, false);
            Rig.CurrentMode = CameraRig.Mode.Overview;
            St = State.Menu;
            BusMsg = LicenseSpec.TabName(kind) + " 모드로 전환되었습니다";
            BusMsgT = 3.0f; SaveChoice();
        }

        /// <summary>장내기능 코스와 도로주행 코스를 바꾼다.</summary>
        public void SetRoad(bool on, string course = null)
        {
            if (on && !LicenseSpec.IsRegular(License)) return;
            if (course != null) RoadCourseName = course;
            Exam.Stop(); Sfx.StopVoice(); RoadMode = on; BuildWorld(License, false);
            Rig.CurrentMode = CameraRig.Mode.Overview; St = State.Menu;
            BusMsg = on ? "도로주행 " + RoadCourseName + "코스(용인)로 바꿨습니다" : "장내기능 코스로 바꿨습니다"; BusMsgT = 3f; SaveChoice();
        }

        void SaveChoice()
        {
            if (PhoneDash.TestMode) return;
            PlayerPrefs.SetInt("lastLicense", (int)License); PlayerPrefs.SetInt("lastRoad", RoadMode ? 1 : 0); PlayerPrefs.SetString("lastCourse", RoadCourseName); PlayerPrefs.Save();
        }

        // 한 번 지어 두고 바꿔 쓰는 것: 도로주행 지도(용인, 모든 코스·면허 공통)와 면허별 장내 코스. 차만 매번 새로 만든다.
        GameObject roadHolder; RoadCourse roadCourse; RoadAI roadAI;
        readonly System.Collections.Generic.Dictionary<LicenseKind, GameObject> fieldHolders = new System.Collections.Generic.Dictionary<LicenseKind, GameObject>();
        readonly System.Collections.Generic.Dictionary<LicenseKind, CourseData> fieldCourses = new System.Collections.Generic.Dictionary<LicenseKind, CourseData>();

        void BuildWorld(LicenseKind kind, bool firstInit)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (worldHolder != null) Destroy(worldHolder); // 차와 길 안내만 들어 있다
            worldHolder = new GameObject("Vehicle_" + kind + "_Holder");
            worldHolder.transform.SetParent(transform, false);
            bool large = !LicenseSpec.IsRegular(kind); const bool merged = true; // 장내 코스(보통·대형)가 모두 도로주행 지도 속 시험장 안에 있다

            if (merged && roadHolder == null)
            {
                roadHolder = new GameObject("World_Road"); roadHolder.transform.SetParent(transform, false);
                roadCourse = (RoadCourse)CourseBuilder.Build(roadHolder.transform, large ? LicenseKind.Class2Auto : kind, true);
                roadAI = roadHolder.AddComponent<RoadAI>(); roadAI.R = roadCourse; var rt = roadHolder.transform; roadAI.Make = (c, k, l) => CourseBuilder.AICar(rt, c, k, l); roadAI.Player = () => Bus;
            }
            // 달리는 면허의 코스와, 옆에 보이는 다른 코스(보통이면 대형, 대형이면 보통 하나)를 함께 둔다
            LicenseKind side = LicenseKind.Class1Large; if (large) { side = LicenseKind.Class2Auto; foreach (var k in fieldHolders.Keys) if (LicenseSpec.IsRegular(k)) side = k; }
            foreach (var k in new[] { side, kind })
            {
                if (fieldCourses.ContainsKey(k)) continue;
                var fh = new GameObject("World_Field_" + k); fh.transform.SetParent(transform, false);
                CourseBuilder.Merged = merged; fieldCourses[k] = CourseBuilder.Build(fh.transform, k, false); CourseBuilder.Merged = false; fieldHolders[k] = fh;
            }
            CourseData field = fieldCourses[kind];
            foreach (var kv in fieldHolders) kv.Value.SetActive(kv.Key == kind || kv.Key == side);
            if (roadHolder != null) roadHolder.SetActive(merged);
            if (large) RoadMode = false; // 1종 대형은 도로주행시험이 없다

            // 자리 맞추기: 달리는 쪽 코스를 원점에, 다른 쪽을 실제 위치 관계대로 옮겨 둔다
            System.Func<LicenseKind, Vector3> fpos = k => { Vector2 p = k == LicenseKind.Class1Large ? RoadCourse.LargeO : RoadCourse.FieldO; return new Vector3(p.x, roadCourse.FieldH, p.y); };
            System.Func<LicenseKind, Quaternion> frot = k => Quaternion.Euler(0f, k == LicenseKind.Class1Large ? RoadCourse.LargeYaw : RoadCourse.FieldYaw, 0f);
            var inv = RoadMode ? Quaternion.identity : Quaternion.Inverse(frot(kind)); var zero = RoadMode ? Vector3.zero : fpos(kind);
            roadHolder.transform.localRotation = inv; roadHolder.transform.localPosition = inv * -zero;
            foreach (var k in new[] { side, kind }) { var ft = fieldHolders[k].transform; ft.localRotation = inv * frot(k); ft.localPosition = inv * (fpos(k) - zero); }

            if (RoadMode) { roadCourse.UseCourse(RoadCourseName); roadCourse.License = kind; roadCourse.Low = false; roadCourse.ResetSignals(); roadCourse.Movers.Clear(); }
            Course = RoadMode ? (CourseData)roadCourse : field;
            Course.ApplyWear();
            if (roadAI != null) { roadAI.ClearCars(); roadAI.enabled = RoadMode; }
            Traffic = RoadMode ? roadAI : null;
            Guide = RouteGuide.Create(worldHolder.transform, Course);

            var busGo = new GameObject("Vehicle_" + kind);
            busGo.transform.SetParent(worldHolder.transform, false);
            Bus = busGo.AddComponent<BusController>();
            Bus.Spec = LicenseSpec.MakeVehicleSpec(kind);
            Bus.Course = Course;
            Bus.Sfx = Sfx;
            Sfx.SetEngineType(Bus.Spec.GasolineEngine);


            var visual = busGo.AddComponent<BusVisual>();
            visual.Build(Bus);
            Course.Emergency.Lamps = visual.AlarmLamps;
            Course.Emergency.OnMat = MeshKit.Unlit(new Color(1f, 0.12f, 0.05f));
            Course.Emergency.OffMat = MeshKit.Lit(new Color(0.5f, 0.05f, 0.04f), 0.6f);

            Bus.ResetTo(Course.StartPose, false, false, Bus.Spec.HasAirBrake ? 4.5f : 8f);
            Bus.InputEnabled = false;
            Bus.OnMessage += s => { BusMsg = s; BusMsgT = s.IndexOf('\n') >= 0 ? 7f : 3.5f; };

            if (firstInit)
            {
                Rig = gameObject.AddComponent<CameraRig>();
                Rig.Init(Bus, Course);
                Rig.CurrentMode = CameraRig.Mode.Overview;
            }
            else
            {
                Rig.AttachVehicle(Bus, Course);
            }
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) CourseBuilder.CullDistances(c, merged); // 장내기능 때도 둘레 도로 지도가 보인다
            visual.SetMirrorTextures(Rig.LeftRT, Rig.RightRT); visual.SetRoomMirror(Rig.RoomRT);
            Terminal = visual.Terminal; if (Terminal != null) Terminal.Bind(this);

            Exam.C = Course;
            Exam.Bus = Bus;
            foreach (var t in Course.Tasks) t.Reset();
            Course.Emergency.Reset();

            if (reflection != null)
            {
                reflection.transform.position = Course.Center + Vector3.up * 6f;
                reflection.RenderProbe();
            }
            LastSwitch = $"{kind} road={RoadMode} {watch.ElapsedMilliseconds}ms";
        }

        void OnDestroy() { GamePad.OnConnection -= PadChanged; Haptics.Stop(true); PhoneDash.Stop(false); }
        void OnApplicationQuit() { Haptics.Focus(false); }
        void OnApplicationFocus(bool on) { Haptics.Focus(on); }
        void OnApplicationPause(bool on) { if (on) Haptics.Stop(true); }

        void PadChanged(bool on)
        {
            BusMsg = on ? GamePad.Name + " 연결됨 — 안내를 패드 버튼으로 표시합니다" : "패드 연결이 끊겼습니다 — 안내를 키보드로 표시합니다";
            BusMsgT = 4f;
        }

        static void DisableSceneDefaults()
        {
            foreach (var c in Camera.allCameras) c.gameObject.SetActive(false);
            var dl = GameObject.Find("Directional Light");
            if (dl != null) dl.SetActive(false);
        }

        void SetupLighting()
        {
            var sun = new GameObject("Sun");
            sun.transform.SetParent(transform, false);
            sun.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = MeshKit.IsSRP ? 1.6f : 1.1f;
            l.color = new Color(1f, 0.97f, 0.92f);
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.82f;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.25f;
            QualitySettings.shadowDistance = 110f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.realtimeReflectionProbes = true;
            MeshTools.Globals(); RenderSettings.skybox = new Material(Resources.Load<Shader>("BusSky"));
            var pg = new GameObject("Reflection");
            pg.transform.SetParent(transform, false);
            pg.transform.position = new Vector3(48f, 6f, 45f);
            var probe = pg.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = Vector3.one * 2000f;
            probe.farClipPlane = 1500f;
            reflection = probe;
            RenderSettings.sun = l;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.64f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.26f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.fogColor = new Color(0.78f, 0.85f, 0.90f);
        }

        // ───────────────────── 상태 전환 ─────────────────────
        public void StartExam()
        {
            ExamMode = true;
            Exam.Stop();
            foreach (var t in Course.Tasks) t.Reset();
            Course.Emergency.Reset();
            Exam.CurIndex = 0;
            Exam.Score = 100;
            Exam.Log.Clear();
            Exam.FlashTimer = 0f;
            Sfx.Say("ready", true);
            Exam.Finished = Exam.Failed = false;
            Bus.ResetTo(Course.StartPose, false, false, Bus.Spec.HasAirBrake ? 4.5f : 8f);
            Bus.InputEnabled = true;
            prepPos = Bus.Pos;
            AwaitOrder = true;
            Rig.CurrentMode = CameraRig.Mode.Driver;
            St = State.Driving;
            ShowHelp = false; ShowSettings = false;
        }

        public void StartPractice(int index)
        {
            ExamMode = false;
            var t = index < Course.Tasks.Count ? Course.Tasks[index] : Course.Emergency; // 마지막 번호 = 돌발 연습
            Bus.ResetTo(t.Spawn, true, true, 8f);
            Bus.InputEnabled = true;
            AwaitOrder = false;
            Sfx.StopVoice();
            Exam.Begin(false, index);
            Rig.CurrentMode = CameraRig.Mode.Driver;
            St = State.Driving;
            ShowHelp = false; ShowSettings = false;
            Exam.Flash("연습: " + t.Name);
        }

        public void Resume() { St = State.Driving; ShowHelp = false; ShowSettings = false; }

        /// <summary>시험은 처음부터, 연습은 현재 과제부터 다시.</summary>
        public void Retry()
        {
            if (ExamMode) StartExam();
            else StartPractice(Course.Emergency.Active ? Course.Tasks.Count : Mathf.Clamp(Exam.CurIndex, 0, Course.Tasks.Count - 1));
        }

        public void GoMenu()
        {
            Exam.Stop();
            Sfx.StopVoice();
            Bus.InputEnabled = false;
            Rig.CurrentMode = CameraRig.Mode.Overview;
            St = State.Menu;
        }

        static int winW = 1600, winH = 900;

        /// <summary>전체 화면 ↔ 창. 창으로 돌아오면 이전 창 크기를 되살린다.</summary>
        public void ToggleFullscreen()
        {
            if (Screen.fullScreen) Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
            else
            {
                winW = Screen.width; winH = Screen.height;
                var d = Screen.currentResolution;
                Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow);
            }
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void BeginOrder()
        {
            AwaitOrder = false;
            Exam.Begin(true, 0);
            if (Road != null) { Sfx.Say("go", true); Exam.Flash("도로주행 시험 시작! 음성 안내를 따라 " + RoadCourseName + "코스를 달리세요"); }
            else if (LicenseSpec.IsRegular(License))
            {
                Sfx.Say("dev_begin", true);
                Exam.Flash("운전장치 조작 시험 시작! 음성 안내에 따라 조작하세요");
            }
            else
            {
                Sfx.Say("go", true);
                Exam.Flash("출발지시! 20초 이내에 출발하세요");
            }
        }

        // ───────────────────── 루프 ─────────────────────
        void Update()
        {
            PhoneDash.Poll();
            PhoneMenu();
            Tick();
            Guide.Tick(Bus, Exam, St == State.Driving || St == State.Paused);
            Haptics.Tick(Bus, St == State.Driving, Time.unscaledDeltaTime);
            PhoneDash.Publish(this);
        }

        /// <summary>폰·아이패드 화면의 진행 단추(시험 시작, 과제 고르기 …).</summary>
        void PhoneMenu()
        {
            int n;
            if (PhoneDash.Take("lic:", out n) && St == State.Menu && n >= 0 && n < 5) SetLicense((LicenseKind)n);
            if (PhoneDash.Take("task:", out n) && St == State.Menu && n >= 0 && n <= Course.Tasks.Count) { ShowPhone = false; StartPractice(n); }
            if (PhoneDash.Take("exam") && (St == State.Menu || St == State.Result)) { ShowPhone = false; StartExam(); }
            if (PhoneDash.Take("menu") && St != State.Menu) GoMenu();
            if (PhoneDash.Take("retry") && (St == State.Driving || St == State.Paused)) Retry();
            if (PhoneDash.Take("pause")) { if (St == State.Paused) Resume(); else if (St == State.Driving) St = State.Paused; }
        }

        void Tick()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            // 메뉴·일시정지에서는 화면을 절반만 그려 그래픽카드 부하(이어폰 단자로 새는 전기 잡음의 흔한 원인)를 줄인다
            int vs = St == State.Driving ? 1 : 2;
            if (QualitySettings.vSyncCount != vs) QualitySettings.vSyncCount = vs;
            GamePad.Poll();
            bool wheel = St == State.Driving && Options.MouseSteer && !GamePad.Active && Application.isFocused; // 마우스 핸들을 쓰는 동안만 화살표를 감춘다
            if ((Cursor.lockState == CursorLockMode.Locked) != wheel) { Cursor.lockState = wheel ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !wheel; }
            if (hud.Capturing) { hud.CaptureKey(); return; }
            if (GameInput.Down(K.F11)) ToggleFullscreen();
            if (GameInput.Down(K.F1)) ShowHelp = !ShowHelp;
            else if (ShowHelp && (GamePad.Pressed(Pad.East) || GamePad.Pressed(Pad.Start))) { ShowHelp = false; return; }
            if (ShowPhone && (GameInput.Down(K.Escape) || GamePad.Pressed(Pad.East))) ShowPhone = false;
            if (ShowSettings && (GameInput.Down(K.Escape) || GamePad.Pressed(Pad.East))) { ShowSettings = false; return; }
            if (ShowHelp && GameInput.Down(K.Escape)) { ShowHelp = false; return; }
            hud.Navigate();
            if (St == State.Paused)
            {
                if (GameInput.Down(K.Escape) || (!ShowHelp && (GamePad.Pressed(Pad.East) || GamePad.Pressed(Pad.Start)))) Resume();
                Sfx.UpdateEngine(false, 0f, 0f);
                Sfx.SetAlarm(false, false);
                return;
            }

            if (St == State.Driving)
            {
                if (GameInput.Down(K.Escape)) { St = State.Paused; return; }
                if (GameInput.Down(K.Backspace)) { Retry(); return; }
                if (GamePad.Pressed(Pad.Back) || (GamePad.Pressed(Pad.Start) && !AwaitOrder)) { St = State.Paused; return; }
                if (GameInput.Down(K.G)) { RouteGuide.On = !RouteGuide.On; BusMsg = RouteGuide.On ? "길 안내 켜짐" : "길 안내 꺼짐 — 실제 시험장처럼 노면 화살표를 보고 갑니다"; BusMsgT = 3f; }
                Rig.HandleInput();
                Bus.HandleInput(dt);
                Bus.Simulate(dt); if (Road != null) Road.Track(Bus.Pos);

                if (AwaitOrder)
                {
                    if (GameInput.Down(K.Enter) || PhoneDash.Take("start") || GamePad.Pressed(Pad.Start))
                    {
                        if (!Bus.Belt) { BusMsg = "안전벨트(" + (GamePad.Active ? GamePad.North : GameInput.Name(K.B)) + ")를 먼저 착용하세요"; BusMsgT = 3f; }
                        else if (LicenseSpec.IsRegular(License) && !Bus.EngineOn) { BusMsg = "시동(" + (GamePad.Active ? GamePad.West : GameInput.Name(K.I)) + ")을 먼저 거세요"; BusMsgT = 3f; }
                        else BeginOrder();
                    }
                    else if ((Bus.Pos - prepPos).magnitude > 0.5f)
                    {
                        BeginOrder();
                    }
                }
                Exam.Tick(dt);
            }
            else
            {
                if (St == State.Result && (GameInput.Down(K.Escape) || GamePad.Pressed(Pad.East))) GoMenu();
                Bus.HandleInput(dt);
                Bus.Simulate(dt);
                Exam.Tick(dt);
            }

            if (BusMsgT > 0f) BusMsgT -= dt;

            bool siren = Course.Emergency.Active && Course.Emergency.SirenOn;
            Sfx.UpdateEngine(Bus.EngineOn && St != State.Menu, Bus.Rpm, Bus.Throttle); // 메뉴에서는 조용하게
            Sfx.SetAlarm(St == State.Driving && Bus.EngineOn && Bus.LowAir, siren && St == State.Driving);
        }

        void OnGUI()
        {
            if (hud != null) hud.Draw();
        }
    }
}
