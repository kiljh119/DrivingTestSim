using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 시험용 차량 제원. 기본값은 1종 대형버스(도로교통법 시행규칙 제70조: 길이 9.45m↑, 너비 2.40m↑, 축간거리 4.80m↑, 최소회전반경 7.98m↑).
    /// 1종 보통(1톤 트럭)·2종 보통(승용차) 프리셋은 LicenseSpec.MakeVehicleSpec 에서 생성한다.
    /// </summary>
    [System.Serializable]
    public class BusSpec
    {
        public VehicleStyle Style = VehicleStyle.Bus;
        public bool AutoTransmission = false;
        public bool HasAirBrake = true;
        public bool HasExhaustBrake = true;
        public bool GasolineEngine = false;
        public int MaxGear = 6;
        public int CarNo = 22;

        public float Wheelbase = 4.8f;          // 축간거리
        public float FrontOverhang = 2.2f;      // 앞바퀴~앞범퍼
        public float RearOverhang = 3.0f;       // 뒷바퀴~뒤범퍼
        public float Width = 2.46f;
        public float Height = 3.2f;
        public float FrontTrack = 2.04f;        // 앞바퀴 좌우 간격(타이어 중심)
        public float RearTrack = 1.84f;         // 뒷바퀴 좌우 간격
        public float FrontTireHalf = 0.15f;     // 타이어 반폭
        public float RearTireHalf = 0.30f;      // 뒷타이어 반폭
        public float TireRadius = 0.5f;
        public float MaxWheelAngle = 41.9f;     // 앞바퀴 최대 조향각(도) → 바깥 앞바퀴 회전반경 7.98m
        public float SteeringLock = 900f;       // 핸들 최대 회전각(도) = 2.5바퀴
        public float Mass = 11500f;

        // 변속비: [0]=R, [1]=N, [2..7]=1~6단
        public float[] Ratios = { -6.2f, 0f, 6.5f, 4.0f, 2.4f, 1.5f, 1.0f, 0.78f };
        public float FinalDrive = 4.3f;

        public float EngineInertia = 3.5f;
        public float IdleRpm = 650f;
        public float MaxRpm = 2500f;
        public float StallRpm = 300f;
        public float MaxClutchTorque = 3000f;
        public float ClutchStiffness = 600f;
        public float TorqueScale = 1.0f;

        public float MaxBrakeDecel = 6.0f;      // 풋브레이크 최대 감속(m/s²)
        public float ParkingBrakeDecel = 3.5f;  // 주차 브레이크
        public float RollingCoef = 0.009f;

        public float Length { get { return Wheelbase + FrontOverhang + RearOverhang; } }
    }

    /// <summary>
    /// 차량 물리 모델(대형버스 / 1톤 트럭 / 승용차, 수동 / 자동변속기 공용).
    /// 위치 Pos = 뒷축 중심(지면), 진행 방향 = Heading(+Z 기준 시계방향 라디안).
    /// 연석 15cm 턱 승월·저항·기울기(Pitch/Roll)와 구조물(기둥·가드레일·벽) 차체 충돌을 함께 적분한다.
    /// </summary>
    public class BusController : MonoBehaviour
    {
        public BusSpec Spec = new BusSpec();
        public CourseData Course;
        public Sfx Sfx;

        // ── 상태 ──
        public Vector2 Pos;
        public float Heading;
        public float Speed;             // m/s (+전진, -후진)
        public float LatVel, YawRate;   // 무게중심 옆 속도(m/s, +오른쪽), 회전 속도(rad/s, +시계방향): 빠를 때 타이어가 옆으로 밀리는 계산
        public float SlipAngle, LatAccel; // 가장 크게 미끄러지는 바퀴의 옆 미끄럼각(rad), 옆 가속도(m/s², +오른쪽)
        public float SteerWheelDeg;     // 핸들 각도(+우)
        float steerRate;                // 핸들이 도는 속도(도/초, +우)
        public float Throttle, BrakePedal, ClutchPedal; // 0..1 (클러치 1 = 끝까지 밟음)
        public int Gear;                // 수동: -1 R, 0 N, 1..MaxGear / 자동 내부 현재 단수(-1, 0, 1..4)
        public int AutoSlot;            // 자동 레버 위치: 0=P, 1=R, 2=N, 3=D
        public bool EngineOn;
        public float EngineRadS;
        public float AirBar = 8f;       // 에어탱크 압력(bar, 에어브레이크 차량만 사용)
        public bool ParkingBrake = true;
        public bool Belt;
        public bool LeftSignal, RightSignal, Hazard;
        public bool Headlight, HighBeam, Wiper;
        public float WiperPhase;
        public bool ExhaustBrake;
        public bool ClutchHold;
        public float BrakeApplied;
        public float Pitch, Roll;
        public float BumpY;
        /// <summary>진동용 0..1: 반클러치로 미끄러지는 정도 / 회전수가 시동 꺼짐에 가까운 정도.</summary>
        public float ClutchShake, LugShake;
        public float WheelSpinDeg;
        public bool BlinkOn;
        public bool InputEnabled = true;

        public event System.Action<string> OnMessage;
        public event System.Action OnStall;
        public event System.Action OnOverRev;
        public event System.Action OnCurbContact;
        public event System.Action<string> OnStructureHit;

        float blinkT;
        float steerPeak;
        bool overRev;
        float bumpVel;
        float curbSfxCd, crashSfxCd;
        readonly bool[] onCurb = new bool[4];

        const float RadToRpm = 60f / (2f * Mathf.PI);

        public float Rpm { get { return EngineRadS * RadToRpm; } }
        public float SpeedKmh { get { return Mathf.Abs(Speed) * 3.6f; } }
        public float WheelAngleDeg { get { return SteerWheelDeg / Spec.SteeringLock * Spec.MaxWheelAngle; } }
        public Vector2 Fwd { get { return Geo.Fwd(Heading); } }
        public Vector2 RightV { get { return Geo.Right(Heading); } }
        public Vector2 FrontAxle { get { return Pos + Fwd * Spec.Wheelbase; } }
        public Vector2 FrontBumper { get { return Pos + Fwd * (Spec.Wheelbase + Spec.FrontOverhang); } }
        public Vector2 RearBumper { get { return Pos - Fwd * Spec.RearOverhang; } }
        public Vector2 BodyCenter { get { return Pos + Fwd * ((Spec.Wheelbase + Spec.FrontOverhang - Spec.RearOverhang) * 0.5f); } }
        public bool LowAir { get { return Spec.HasAirBrake && AirBar < 5.5f; } }

        public string GearName
        {
            get
            {
                if (Spec.AutoTransmission)
                {
                    switch (AutoSlot)
                    {
                        case 0: return "P";
                        case 1: return "R";
                        case 2: return "N";
                        default: return "D";
                    }
                }
                return Gear < 0 ? "R" : (Gear == 0 ? "N" : Gear.ToString());
            }
        }

        /// <summary>0 = 앞왼, 1 = 앞오른, 2 = 뒤왼, 3 = 뒤오른</summary>
        public Vector2 WheelPos(int i)
        {
            float x, z;
            switch (i)
            {
                case 0: x = -Spec.FrontTrack * 0.5f; z = Spec.Wheelbase; break;
                case 1: x = Spec.FrontTrack * 0.5f; z = Spec.Wheelbase; break;
                case 2: x = -Spec.RearTrack * 0.5f; z = 0f; break;
                default: x = Spec.RearTrack * 0.5f; z = 0f; break;
            }
            return Pos + RightV * x + Fwd * z;
        }

        public float TireHalfWidth(int i) { return i < 2 ? Spec.FrontTireHalf : Spec.RearTireHalf; }

        public bool AnyWheelOnCurb
        {
            get { return onCurb[0] || onCurb[1] || onCurb[2] || onCurb[3]; }
        }

        void Msg(string s) { if (OnMessage != null) OnMessage(s); }
        /// <summary>타이어 옆힘: 조금 비틀리면 비례해서 커지고, 한계를 지나면 오히려 조금 줄어든다(매직 포뮬러 꼴). c = 하중 1당 코너링 강성(1/rad).</summary>
        static float TyreForce(float al, float mu, float fz, float c) { const float C = 1.35f; return -mu * fz * Mathf.Sin(C * Mathf.Atan(c / (C * mu) * al)); }
        float slipF, slipR, axSm;                        // 타이어가 실제로 비틀린 각(앞·뒤), 부드럽게 한 앞뒤 가속도
        float leanR, leanRV, leanP, leanPV;              // 서스펜션이 눌려 차체가 기운 각(옆·앞뒤, rad)과 그 속도
        /// <summary>이 속도에서 옆 가속도 g(중력 배수)를 내는 핸들 각도. 느리면 끝까지.</summary>
        float GripWheel(float g) { float v = Mathf.Abs(Speed); if (v < 6f) return Spec.SteeringLock; float w = Mathf.Atan(Spec.Wheelbase * g * 9.81f * (1f / (v * v) + 1f / 784f)) * Mathf.Rad2Deg / Spec.MaxWheelAngle * Spec.SteeringLock; return Mathf.Min(Spec.SteeringLock, Mathf.Lerp(Spec.SteeringLock, w, (v - 6f) / 6f)); }

        public void ResetTo(Pose p, bool engineOn, bool belt, float air)
        {
            Pos = p.P; Heading = p.H; Speed = 0f; LatVel = YawRate = SlipAngle = LatAccel = 0f; slipF = slipR = axSm = leanR = leanRV = leanP = leanPV = 0f;
            SteerWheelDeg = 0f; steerRate = 0f; mousePend = 0f; keyHold = 0f; pendingGear = None; Throttle = BrakePedal = ClutchPedal = 0f; BrakeApplied = 0f;
            Gear = 0; AutoSlot = 0; // 자동은 P, 수동은 N
            EngineOn = engineOn; EngineRadS = engineOn ? Spec.IdleRpm / RadToRpm : 0f;
            AirBar = Spec.HasAirBrake ? air : 8f;
            ParkingBrake = true; Belt = belt;
            LeftSignal = RightSignal = Hazard = false;
            Headlight = HighBeam = Wiper = false; WiperPhase = 0f;
            ExhaustBrake = false; ClutchHold = false;
            BumpY = bumpVel = 0f; curbSfxCd = crashSfxCd = 0f;
            for (int i = 0; i < 4; i++) onCurb[i] = Course != null && !Course.OnRoad(WheelPos(i), 0f);
            steerPeak = 0f; overRev = false; DriveLog.Clear();
            ApplyTransform();
        }

        // ───────────────────── 입력 ─────────────────────
        /// <summary>
        /// 손을 놓았을 때 핸들이 풀리는 속도(도/초). 바퀴가 굴러야 풀리고 빠를수록 빨리 풀린다. 거의 일정한 속도로 풀리다가
        /// 가운데 근처에서만 살짝 느려져 정확히 똑바로 선다(BeamNG.drive 와 같은 모양. 그쪽은 약 990도/초로 더 빠르다).
        /// 속도값은 추정: 끝까지 감은 핸들이 10km/h 에서 승용차 약 2초, 버스 약 2.6초.
        /// </summary>
        float AlignRate()
        {
            float v = Mathf.Abs(Speed), a = Mathf.Abs(SteerWheelDeg);
            if (v < 0.15f || a < 0.01f) return 0f;
            float r = (Spec.Style == VehicleStyle.Bus ? 450f : 560f) * (1f - Mathf.Exp(-v / 1.2f)) * Mathf.Clamp01(0.2f + a / 110f);
            if (Speed < 0f) r *= 0.6f;   // 후진에서는 복원력이 약하다
            if (!EngineOn) r *= 0.4f;    // 파워 스티어링이 꺼져 뻑뻑함
            return -Mathf.Sign(SteerWheelDeg) * r;
        }

        /// <summary>
        /// 패드 스틱: 기울인 만큼이 핸들 각도다(유로트럭·BeamNG 등과 같은 방식). 감을 때는 손으로 돌리는 속도,
        /// 스틱을 덜 기울이면 그 각도까지 저절로 풀린다. 멈춰 있을 때는 풀리지 않으므로 반대로 기울여 되감는다.
        /// </summary>
        public void StickWheel(float lx, float dt)
        {
            float goal = Mathf.Sign(lx) * Mathf.Pow(Mathf.Abs(lx), 1.5f) * GripWheel(Spec.Style == VehicleStyle.Bus ? 0.5f : 0.75f), d = goal - SteerWheelDeg;
            if (goal * SteerWheelDeg > 0f && Mathf.Abs(goal) < Mathf.Abs(SteerWheelDeg))
            {
                ReleaseWheel(dt);
                if (Mathf.Abs(SteerWheelDeg) < Mathf.Abs(goal) || SteerWheelDeg == 0f) { SteerWheelDeg = goal; steerRate = 0f; }
                return;
            }
            float was = SteerWheelDeg;
            TurnWheel(Mathf.Sign(d) * Mathf.Min(520f, 40f + Mathf.Abs(d) * 8f), dt);
            if ((goal - was) * (goal - SteerWheelDeg) <= 0f) { SteerWheelDeg = goal; steerRate = 0f; }
        }

        /// <summary>핸들에서 손을 놓은 상태로 dt 만큼 진행.</summary>
        public void ReleaseWheel(float dt)
        {
            steerRate = Mathf.Lerp(steerRate, AlignRate(), 1f - Mathf.Exp(-dt / 0.1f));
            if (Mathf.Abs(Speed) < 0.15f) steerRate = 0f;
            float was = SteerWheelDeg; SteerWheelDeg += steerRate * dt;
            if (was * SteerWheelDeg < 0f) { SteerWheelDeg = 0f; steerRate = 0f; }
        }

        /// <summary>손으로 돌림. 푸는 방향이면 복원력이 보태진다.</summary>
        void TurnWheel(float rate, float dt)
        {
            float al = AlignRate(); if (al * rate > 0f) rate = Mathf.Sign(rate) * Mathf.Min(720f, Mathf.Abs(rate) + Mathf.Abs(al) * 0.6f);
            if (steerRate * rate < 0f) steerRate = 0f;
            steerRate = Mathf.MoveTowards(steerRate, rate, 4000f * dt);
            SteerWheelDeg = Mathf.Clamp(SteerWheelDeg + steerRate * dt, -Spec.SteeringLock, Spec.SteeringLock);
        }

        /// <summary>키보드: 빠를 때는 0.25g 쯤부터 천천히 감긴다. 실제 운전자가 그만큼만 돌리는 것과 같고, 계속 누르면 한계를 넘겨 앞이 밀릴 수도 있다.</summary>
        float KeyEase(float dir) { if (dir * SteerWheelDeg <= 0f || SpeedKmh < 22f) return 1f; float a = GripWheel(0.25f), b = GripWheel(0.55f); return Mathf.Lerp(1f, 0.15f, (Mathf.Abs(SteerWheelDeg) - a) / Mathf.Max(1f, b - a)); }

        float mousePend;                // 마우스로 돌리라고 한 각도 중 아직 못 돌린 만큼
        float keyHold;                  // 핸들 키를 누르고 있은 시간
        const int None = -99;
        int pendingGear = None;         // 자동 클러치가 다 밟히면 넣을 기어

        bool AutoClutch { get { return Options.AutoClutch && !Spec.AutoTransmission; } }

        /// <summary>마우스 핸들: 움직인 만큼 감고, 멈추면 그 각도를 잡고 있는다(손이 핸들 위에 있는 것과 같다).</summary>
        void MouseWheel(float dt)
        {
            steerRate = 0f;
            if (!GameInput.RightMouse()) mousePend += GameInput.MouseDelta().x * 9f * Options.SteerScale;
            float step = Mathf.Clamp(mousePend, -900f * dt, 900f * dt), was = SteerWheelDeg;
            SteerWheelDeg = Mathf.Clamp(was + step, -Spec.SteeringLock, Spec.SteeringLock); mousePend -= step;
            if (SteerWheelDeg != was + step) mousePend = 0f;
        }

        /// <summary>자동 클러치: 변속할 때와 엔진이 꺼질 만큼 느릴 때 밟고, 출발할 때는 회전수를 보며 반클러치를 쓴다.</summary>
        void RunAutoClutch(float dt)
        {
            float goal, idle = Spec.IdleRpm, sync = Mathf.Abs(Speed / Spec.TireRadius * GearRatio(Gear) * Spec.FinalDrive) * RadToRpm;
            if (pendingGear != None) goal = 1f;
            else if (Gear == 0 || sync > idle * 1.08f) goal = 0f;
            else if (Throttle < 0.04f || BrakePedal > 0.1f) goal = 1f;
            else goal = Mathf.Lerp(0.64f, 0.46f, sync / idle) - Throttle * 0.06f + Mathf.Clamp01((idle * 0.97f - Rpm) / idle * 2.5f) * 0.3f;
            ClutchPedal = Mathf.MoveTowards(ClutchPedal, goal, (goal > ClutchPedal ? 7f : ClutchPedal > 0.7f ? 3f : 0.8f) * dt);
            if (pendingGear != None && ClutchPedal >= 0.8f) { int g = pendingGear; pendingGear = None; TryShift(g); }
        }

        public void HandleInput(float dt)
        {
            if (!InputEnabled) { Throttle = 0f; mousePend = 0f; return; }

            bool acc = GameInput.Held(K.W) || GameInput.Held(K.Up);
            bool brk = GameInput.Held(K.S) || GameInput.Held(K.Down);
            var pad = GamePad.S;
            if (acc) Throttle = Mathf.MoveTowards(Throttle, 1f, 1.4f * dt);
            else { float g = Mathf.Max(pad.RT, PhoneDash.Gas); Throttle = Mathf.MoveTowards(Throttle, g, (PhoneDash.Gas >= 0f ? 8f : g > Throttle ? 4.5f : 3.5f) * dt); }
            if (brk) BrakePedal = Mathf.MoveTowards(BrakePedal, 1f, 2.0f * dt);
            else BrakePedal = Mathf.MoveTowards(BrakePedal, Mathf.Max(pad.LT, PhoneDash.Brake), (PhoneDash.Brake >= 0f ? 8f : 4.5f) * dt);

            if (Spec.AutoTransmission)
            {
                ClutchPedal = 0f;
                ClutchHold = false;
            }
            else if (AutoClutch && !GameInput.Held(K.LShift) && !GamePad.Held(Pad.LB)) { ClutchHold = false; RunAutoClutch(dt); } // 직접 밟으면 사람이 우선
            else
            {
                // 클러치: Shift 누르면 빠르게 밟힘, 떼면 천천히 올라옴(반클러치 구간은 더 천천히), Ctrl = 현재 위치 고정
                // 패드: LB = 끝까지 밟기, 오른쪽 스틱 아래 = 당긴 만큼 밟기, RB = 현재 위치 고정
                ClutchHold = GameInput.Held(K.LCtrl) || GamePad.Held(Pad.RB);
                float stick = StickClutch(Mathf.Max(0f, -pad.RY));
                if (GameInput.Held(K.LShift) || GamePad.Held(Pad.LB)) ClutchPedal = Mathf.MoveTowards(ClutchPedal, 1f, 4f * dt);
                else if (PhoneDash.Clutch >= 0f) ClutchPedal = Mathf.MoveTowards(ClutchPedal, PhoneDash.Clutch, 6f * dt); // 폰: 손을 떼면 아래의 '천천히 올라옴'을 따른다
                else if (!ClutchHold && stick > 0.02f) ClutchPedal = Mathf.MoveTowards(ClutchPedal, stick, (stick > ClutchPedal ? 5f : 2.5f) * dt);
                else if (!ClutchHold)
                {
                    float rate = (ClutchPedal > 0.3f && ClutchPedal < 0.8f) ? 0.2f : 1.2f;
                    ClutchPedal = Mathf.MoveTowards(ClutchPedal, 0f, rate * dt);
                }
            }

            // 핸들
            float steerIn = 0f;
            bool grip = (GameInput.Held(K.A) || GameInput.Held(K.Left)) && (GameInput.Held(K.D) || GameInput.Held(K.Right)); // 좌우를 함께 누르면 핸들을 잡고 있는 것
            if (GameInput.Held(K.A) || GameInput.Held(K.Left)) steerIn -= 1f;
            if (GameInput.Held(K.D) || GameInput.Held(K.Right)) steerIn += 1f;
            if (PhoneDash.Steering || grip) steerRate = 0f;
            keyHold = steerIn == 0f ? 0f : keyHold + dt;
            if (PhoneDash.Steering) SteerWheelDeg = Mathf.MoveTowards(SteerWheelDeg, Mathf.Clamp(PhoneDash.SteerDeg, -Spec.SteeringLock, Spec.SteeringLock), 1200f * dt);
            else if (GamePad.Held(Pad.L3)) { steerRate = 0f; SteerWheelDeg = Mathf.MoveTowards(SteerWheelDeg, 0f, Mathf.Min(480f, 30f + Mathf.Abs(SteerWheelDeg) * 5f) * dt); }
            else if (pad.LX != 0f && steerIn == 0f)
                StickWheel(pad.LX, dt);
            else if (steerIn != 0f)
            {
                // 짧게 누르면 조금씩, 계속 누르면 빨리 감긴다. 속도가 나면 덜 감긴다(키보드는 조금만 누르기가 안 되므로).
                mousePend = 0f;
                TurnWheel(steerIn * Mathf.Lerp(150f, 470f, keyHold / 0.45f) * Mathf.Lerp(1f, 0.55f, (SpeedKmh - 15f) / 25f) * KeyEase(steerIn) * Options.SteerScale, dt);
            }
            else if (Options.MouseSteer && !GamePad.Active) { if (!grip) MouseWheel(dt); }
            else if (!grip) ReleaseWheel(dt);

            // 기어 변속
            int pg;
            if (PhoneDash.Take("gear:", out pg)) TryShift(Mathf.Clamp(pg, -1, 6));
            if (Spec.AutoTransmission)
            {
                if (PhoneDash.Take("slot:", out pg)) TryAutoSlot(pg);
                if (GameInput.Down(K.Z)) TryAutoSlot(0); // P
                if (GameInput.Down(K.R)) TryAutoSlot(1); // R
                if (GameInput.Down(K.N) || GameInput.Down(K.D0)) TryAutoSlot(2); // N
                if (GameInput.Down(K.D1) || GameInput.Down(K.D2) || GameInput.Down(K.D3) || GameInput.Down(K.D4)) TryAutoSlot(3); // D
                if (GamePad.Pressed(Pad.Up) || GameInput.Down(K.F)) TryAutoSlot(Mathf.Clamp(AutoSlot + 1, 0, 3));
                if (GamePad.Pressed(Pad.Down)) TryAutoSlot(Mathf.Clamp(AutoSlot - 1, 0, 3));
            }
            else
            {
                if (GameInput.Down(K.D1)) TryShift(1);
                if (GameInput.Down(K.D2)) TryShift(2);
                if (GameInput.Down(K.D3)) TryShift(3);
                if (GameInput.Down(K.D4)) TryShift(4);
                if (GameInput.Down(K.D5)) TryShift(5);
                if (Spec.MaxGear >= 6 && GameInput.Down(K.D6)) TryShift(6);
                if (GameInput.Down(K.R)) TryShift(-1);
                if (GameInput.Down(K.N) || GameInput.Down(K.D0)) TryShift(0);

                if (GamePad.Pressed(Pad.Up) || GameInput.Down(K.F)) StepGear(1);
                if (GamePad.Pressed(Pad.Down) || GameInput.Down(K.Z)) StepGear(-1);
            }

            // 패드 RB 조합: RB + X(전조등), RB + Y(상향등), RB + A(와이퍼) — 기존 X/Y/A/B 주행 조작과 겹치지 않음
            bool padFn = GamePad.Held(Pad.RB);
            if (GameInput.Down(K.L) || PhoneDash.Take("head") || (padFn && GamePad.Pressed(Pad.West)))
            {
                Headlight = !Headlight;
                if (!Headlight) HighBeam = false;
                if (Sfx != null) Sfx.Tick(Headlight);
                Msg(Headlight ? "전조등(하향등) ON" : "전조등 OFF");
            }
            if (GameInput.Down(K.K) || PhoneDash.Take("high") || (padFn && GamePad.Pressed(Pad.North)))
            {
                if (!Headlight) { Headlight = true; HighBeam = true; }
                else HighBeam = !HighBeam;
                if (Sfx != null) Sfx.Tick(HighBeam);
                Msg(HighBeam ? "전조등 상향등 ON" : "전조등 하향등 전환");
            }
            if (GameInput.Down(K.J) || PhoneDash.Take("wiper") || (padFn && GamePad.Pressed(Pad.South)))
            {
                Wiper = !Wiper;
                if (Sfx != null) Sfx.Tick(Wiper);
                Msg(Wiper ? "와이퍼 작동 ON" : "와이퍼 OFF");
            }

            if (GameInput.Down(K.I) || PhoneDash.Take("ign") || (!padFn && GamePad.Pressed(Pad.West))) ToggleIgnition();
            if (GameInput.Down(K.P) || (GameInput.Down(K.Space) && !GameInput.Taken(K.Space)) || PhoneDash.Take("park") || (!padFn && GamePad.Pressed(Pad.South))) ToggleParking();
            if (GameInput.Down(K.Q) || PhoneDash.Take("left") || GamePad.Pressed(Pad.Left)) { LeftSignal = !LeftSignal; RightSignal = false; steerPeak = 0f; }
            if (GameInput.Down(K.E) || PhoneDash.Take("right") || GamePad.Pressed(Pad.Right)) { RightSignal = !RightSignal; LeftSignal = false; steerPeak = 0f; }
            if (GameInput.Down(K.T)) { Options.MouseSteer = !Options.MouseSteer; mousePend = 0f; Msg(Options.MouseSteer ? "마우스 핸들 켜짐 — 마우스를 좌우로 움직여 돌립니다" : "마우스 핸들 꺼짐"); }
            if (GameInput.Down(K.H) || PhoneDash.Take("haz") || (!padFn && GamePad.Pressed(Pad.East))) Hazard = !Hazard;
            if (GameInput.Down(K.B) || PhoneDash.Take("belt") || (!padFn && GamePad.Pressed(Pad.North))) { Belt = !Belt; Msg(Belt ? "안전벨트 착용" : "안전벨트 해제"); }
            if (Spec.HasExhaustBrake && (GameInput.Down(K.X) || PhoneDash.Take("exh"))) { ExhaustBrake = !ExhaustBrake; Msg(ExhaustBrake ? "배기브레이크 ON" : "배기브레이크 OFF"); }
        }

        // 클러치가 실제로 붙기 시작하는 구간. 화면 막대의 눈금과 같은 값.
        public const float BiteLow = 0.5f, BiteHigh = 0.72f;

        /// <summary>스틱은 이동 거리가 짧으므로 가운데 60%를 반클러치 구간에 배정해 미세하게 조절할 수 있게 한다.</summary>
        static float StickClutch(float v)
        {
            if (v < 0.2f) return v / 0.2f * BiteLow;
            if (v < 0.8f) return Mathf.Lerp(BiteLow, BiteHigh, (v - 0.2f) / 0.6f);
            return Mathf.Lerp(BiteHigh, 1f, (v - 0.8f) / 0.15f);
        }

        /// <summary>패드 십자키 변속: R - N - 1 - 2 … MaxGear 순서로 한 칸씩.</summary>
        public void StepGear(int d) { TryShift(Mathf.Clamp((pendingGear != None ? pendingGear : Gear) + d, -1, Spec.MaxGear)); }

        public void TryAutoSlot(int slot)
        {
            slot = Mathf.Clamp(slot, 0, 3);
            if (slot == AutoSlot) return;
            bool needBrake = (AutoSlot == 0 || slot == 0 || slot == 1 || AutoSlot == 1);
            if (needBrake && BrakePedal < 0.25f)
            {
                Msg("브레이크(" + (GamePad.Active ? GamePad.LT : GameInput.Name(K.S) + " 또는 ↓") + ")를 밟고 변속 레버를 움직이세요");
                return;
            }
            if ((slot == 0 || slot == 1) && Speed > 0.6f) { Msg("완전히 정지한 뒤 " + (slot == 0 ? "P" : "R") + "단으로 변속하세요"); return; }
            if (slot == 3 && Speed < -0.6f) { Msg("후진 중에는 D단으로 변속할 수 없습니다"); return; }
            AutoSlot = slot;
            Gear = slot == 1 ? -1 : (slot == 3 ? 1 : 0);
            if (Sfx != null) Sfx.Tick(true);
        }

        /// <summary>자동·수동 공용 강제 기어 설정 (자동 시험·연습 초기화용).</summary>
        public void ForceDriveGear(int g)
        {
            if (Spec.AutoTransmission)
            {
                if (g < 0) { AutoSlot = 1; Gear = -1; }
                else if (g == 0) { AutoSlot = 2; Gear = 0; }
                else { AutoSlot = 3; Gear = Mathf.Clamp(g, 1, 4); }
            }
            else Gear = Mathf.Clamp(g, -1, Spec.MaxGear);
        }

        public void TryShift(int g)
        {
            if (Spec.AutoTransmission)
            {
                TryAutoSlot(g < 0 ? 1 : (g == 0 ? 2 : 3));
                return;
            }
            if (g > Spec.MaxGear) g = Spec.MaxGear;
            if (g == Gear) { pendingGear = None; return; }
            if (ClutchPedal < 0.8f)
            {
                if (AutoClutch) { pendingGear = g; return; }
                Msg("기어 갈림! 클러치(" + (GamePad.Active ? GamePad.LB : GameInput.Name(K.LShift)) + ")를 끝까지 밟고 변속하세요");
                if (Sfx != null) Sfx.Grind();
                Haptics.Kick(0.2f, 0.85f, 0.35f);
                return;
            }
            if (g == -1 && Speed > 0.5f) { Msg("완전히 정지한 뒤 후진 기어를 넣으세요"); return; }
            if (g > 0 && Speed < -0.5f) { Msg("후진 중에는 전진 기어를 넣을 수 없습니다"); return; }
            Gear = g;
            Haptics.Kick(0.12f, 0.4f, 0.07f);
        }

        void ToggleIgnition()
        {
            if (EngineOn) { DriveLog.Write(this, "시동 버튼을 눌러서 끔"); EngineOn = false; Msg("시동 버튼을 눌러 시동을 껐습니다"); return; }
            if (Spec.AutoTransmission)
            {
                if (AutoSlot != 0 && AutoSlot != 2) { Msg("변속 레버를 P 또는 N에 두고 시동하세요"); return; }
            }
            else if (Gear != 0 && ClutchPedal < 0.8f)
            {
                Msg("기어를 중립(N)에 두거나 클러치를 밟고 시동하세요");
                return;
            }
            EngineOn = true;
            EngineRadS = Spec.IdleRpm / RadToRpm;
            if (Sfx != null) Sfx.Starter();
            Haptics.Kick(0.55f, 0.35f, 0.8f);
            Msg(Spec.HasAirBrake ? "시동 ON — 공기압 게이지를 확인하세요" : "시동 ON");
        }

        void ToggleParking()
        {
            if (ParkingBrake)
            {
                if (Spec.HasAirBrake && AirBar < 5.5f)
                {
                    Msg("공기압 부족(5.5bar 미만) — 주차브레이크가 풀리지 않습니다. 시동 걸고 압력이 찰 때까지 대기");
                    return;
                }
                ParkingBrake = false;
                if (Spec.HasAirBrake) AirBar -= 0.3f;
                Msg("주차브레이크 해제");
            }
            else { ParkingBrake = true; Msg("주차브레이크 체결"); }
        }

        // ───────────────────── 물리 ─────────────────────
        float ClutchEngagement()
        {
            if (Spec.AutoTransmission) return (AutoSlot == 1 || AutoSlot == 3) ? 1f : 0f;
            float e = Mathf.Clamp01((0.75f - ClutchPedal) / 0.4f);
            return e * e * (3f - 2f * e);
        }

        float GearRatio(int g)
        {
            if (g < 0) return Spec.Ratios[0];
            if (g == 0) return 0f;
            return Spec.Ratios[Mathf.Clamp(g + 1, 2, Spec.Ratios.Length - 1)];
        }

        // 대형 디젤(11L급) 기준 토크 곡선; 소형 트럭·승용차는 회전수 대역과 TorqueScale 로 스케일
        static readonly float[] TqRpm = { 0f, 400f, 600f, 900f, 1100f, 1700f, 2100f, 2400f, 2650f };
        static readonly float[] TqNm = { 0f, 750f, 1050f, 1400f, 1550f, 1550f, 1350f, 1050f, 0f };

        float EngineTorque(float rpm)
        {
            if (rpm <= 0f) return 0f;
            float mapped = rpm * (2400f / Mathf.Max(1500f, Spec.MaxRpm));
            for (int i = 1; i < TqRpm.Length; i++)
                if (mapped < TqRpm[i])
                    return Spec.TorqueScale * Mathf.Lerp(TqNm[i - 1], TqNm[i], (mapped - TqRpm[i - 1]) / (TqRpm[i] - TqRpm[i - 1]));
            return 0f;
        }

        public void Simulate(float dt)
        {
            if (dt <= 0f) return;
            var s = Spec;
            if (curbSfxCd > 0f) curbSfxCd -= dt;
            if (crashSfxCd > 0f) crashSfxCd -= dt;

            // 와이퍼 왕복 애니메이션
            if (Wiper || WiperPhase > 0.01f)
            {
                float prevCycle = Mathf.Floor(WiperPhase);
                WiperPhase += dt * 1.35f;
                if (!Wiper && Mathf.Floor(WiperPhase) > prevCycle) WiperPhase = 0f;
                else if (Wiper && Mathf.Floor(WiperPhase) > prevCycle && Sfx != null) Sfx.WiperSwish();
            }

            // 방향지시등 점멸 + 자동 복귀
            blinkT += dt;
            bool blink = (blinkT % 0.75f) < 0.375f;
            if (blink != BlinkOn)
            {
                BlinkOn = blink;
                if ((LeftSignal || RightSignal || Hazard) && Sfx != null) Sfx.Tick(blink);
            }
            if (LeftSignal || RightSignal)
            {
                float dirSteer = LeftSignal ? -SteerWheelDeg : SteerWheelDeg;
                if (dirSteer > steerPeak) steerPeak = dirSteer;
                if (steerPeak > 260f && dirSteer < 40f) { LeftSignal = RightSignal = false; steerPeak = 0f; }
            }
            else steerPeak = 0f; // 꺼져 있던 동안의 핸들 각도가 다음 깜빡이를 꺼 버리지 않게 한다

            // 브레이크 계통 (대형버스는 에어브레이크, 트럭·승용차는 유압브레이크)
            float serviceEff, springEff;
            if (s.HasAirBrake)
            {
                float prevApplied = BrakeApplied;
                BrakeApplied = Mathf.MoveTowards(BrakeApplied, BrakePedal, 5f * dt);
                if (BrakeApplied > prevApplied) AirBar -= (BrakeApplied - prevApplied) * 0.45f;
                if (EngineOn) AirBar += (0.12f + 0.25f * Rpm / 1500f) * dt;
                AirBar = Mathf.Clamp(AirBar, 0f, 8.5f);
                serviceEff = BrakeApplied * Mathf.Clamp01(AirBar / 5f);
                springEff = ParkingBrake ? 1f : Mathf.Clamp01((4.0f - AirBar) / 1.5f);
            }
            else
            {
                BrakeApplied = Mathf.MoveTowards(BrakeApplied, BrakePedal, 12f * dt);
                AirBar = 8f;
                serviceEff = BrakeApplied;
                springEff = ParkingBrake ? 1f : 0f;
            }

            // 자동변속기 D단 자동 변속
            if (s.AutoTransmission)
            {
                if (AutoSlot == 0 || AutoSlot == 2) Gear = 0;
                else if (AutoSlot == 1) Gear = -1;
                else
                {
                    float kmh = SpeedKmh;
                    if (Gear < 1) Gear = 1;
                    if (Gear == 1 && kmh > 11f) Gear = 2;
                    else if (Gear == 2 && kmh > 21f) Gear = 3;
                    else if (Gear == 3 && kmh > 35f) Gear = 4;
                    else if (Gear == 4 && kmh < 28f) Gear = 3;
                    else if (Gear == 3 && kmh < 16f) Gear = 2;
                    else if (Gear == 2 && kmh < 7f) Gear = 1;
                }
            }

            float engage = ClutchEngagement();
            float G = GearRatio(Gear) * s.FinalDrive;
            float cap = Gear == 0 ? 0f : engage * s.MaxClutchTorque;

            float hFL = Course != null ? Course.WheelHeight(WheelPos(0)) : 0f;
            float hFR = Course != null ? Course.WheelHeight(WheelPos(1)) : 0f;
            float hRL = Course != null ? Course.WheelHeight(WheelPos(2)) : 0f;
            float hRR = Course != null ? Course.WheelHeight(WheelPos(3)) : 0f;
            Pitch = Mathf.Atan2((hFL + hFR) * 0.5f - (hRL + hRR) * 0.5f, s.Wheelbase);
            Roll = Mathf.Atan2((hFL + hRL) * 0.5f - (hFR + hRR) * 0.5f, (s.FrontTrack + s.RearTrack) * 0.5f);

            float gradeF = -s.Mass * 9.81f * Mathf.Sin(Pitch);
            bool parkPawl = s.AutoTransmission && AutoSlot == 0;
            float frictionF = (serviceEff * s.MaxBrakeDecel + (springEff > 0f || parkPawl ? Mathf.Max(springEff, parkPawl ? 1.2f : 0f) * s.ParkingBrakeDecel : 0f)) * s.Mass
                              + s.Mass * 9.81f * s.RollingCoef;

            Vector2 prevPos = Pos;
            float prevHeading = Heading;

            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.002f), 1, 40);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                float rpm = EngineRadS * RadToRpm;
                float te = 0f, tf = 0f, fDrive = 0f;

                if (s.AutoTransmission)
                {
                    // 토크컨버터 유체 커플링 모델: 시동 꺼짐 없음 + D/R 크리프 토크
                    if (EngineOn)
                    {
                        float targetRpm = s.IdleRpm + Throttle * (s.MaxRpm * 0.72f - s.IdleRpm);
                        if (G != 0f)
                        {
                            float wheelRpm = Mathf.Abs(Speed / s.TireRadius * G) * RadToRpm;
                            targetRpm = Mathf.Max(targetRpm, Mathf.Clamp(wheelRpm, s.IdleRpm, s.MaxRpm));
                        }
                        EngineRadS = Mathf.MoveTowards(EngineRadS, targetRpm / RadToRpm, (3800f / RadToRpm) * h);
                        if (G != 0f && !parkPawl)
                        {
                            float dir = Mathf.Sign(G);
                            float signedV = Speed * dir;
                            // 브레이크를 떼면 시속 ~7km/h(2.0m/s)까지 스르륵 나가는 크리프 힘 + 가속 페달 구동력
                            float creepF = Mathf.Clamp01((2.1f - signedV) / 2.1f) * (s.Mass * 1.45f) * (1f - serviceEff * 0.85f);
                            float gasTorque = Throttle * EngineTorque(Mathf.Max(s.IdleRpm * 1.4f, EngineRadS * RadToRpm));
                            fDrive = dir * (creepF + gasTorque * Mathf.Abs(G) * 0.88f / s.TireRadius);
                        }
                    }
                    else
                    {
                        EngineRadS = Mathf.MoveTowards(EngineRadS, 0f, 60f * h);
                    }
                }
                else
                {
                    if (EngineOn)
                    {
                        float gov = Mathf.Clamp01((s.IdleRpm - rpm) / 150f);
                        float thr = Mathf.Max(Throttle, gov);
                        if (rpm > s.MaxRpm) thr *= Mathf.Clamp01(1f - (rpm - s.MaxRpm) / 140f);
                        te = thr * EngineTorque(rpm);
                    }
                    if (EngineRadS > 0.01f)
                    {
                        tf = (50f + 0.05f * rpm) * Mathf.Max(0.18f, s.TorqueScale);
                        if (EngineOn && ExhaustBrake && Throttle < 0.05f && Gear != 0 && engage > 0.8f)
                            tf += 350f * Mathf.Clamp01(rpm / 1800f);
                        if (!EngineOn) tf += 300f * Mathf.Max(0.2f, s.TorqueScale);
                    }
                    float ww = Speed / s.TireRadius * G;
                    float tc = cap > 0f ? Mathf.Clamp(s.ClutchStiffness * (EngineRadS - ww), -cap, cap) : 0f;
                    EngineRadS += (te - tf - tc) / s.EngineInertia * h;
                    if (EngineRadS < 0f) EngineRadS = 0f;
                    fDrive = G != 0f ? tc * G / s.TireRadius : 0f;
                }

                float frontal = s.Style == VehicleStyle.Bus ? 6.5f : (s.Style == VehicleStyle.Truck ? 3.2f : 2.2f);
                float aero = 0.5f * 1.2f * frontal * 0.55f * Speed * Mathf.Abs(Speed);
                float f = fDrive + gradeF - aero;
                float vt = Speed + f / s.Mass * h;
                float fr = frictionF / s.Mass * h;
                if (Mathf.Abs(vt) <= fr) vt = 0f;
                else vt -= Mathf.Sign(vt) * fr;
                float ax = (vt - Speed) / h; Speed = vt;

                // 조향: 느릴 때는 바퀴가 미끄러지지 않는 기하 모델(장내 코스 그대로), 빠를수록 타이어 힘으로 도는 2바퀴 모델
                bool busT = s.Style == VehicleStyle.Bus, truckT = s.Style == VehicleStyle.Truck;
                float delta = WheelAngleDeg * Mathf.Deg2Rad, L = s.Wheelbase, bR = L * (busT ? 0.42f : truckT ? 0.55f : 0.60f), aF = L - bR; // 무게중심: 승용·트럭은 앞쪽(앞 엔진), 버스는 뒤쪽
                float rk = Speed * Mathf.Tan(delta) / L, wDyn = Mathf.Clamp01((Speed - 6f) / 3f); // 시속 22km 아래(유턴·기능시험장)에서는 바퀴가 미끄러지지 않는다
                if (wDyn > 0f)
                {
                    float mu = busT ? 0.66f : truckT ? 0.74f : 0.88f, hG = busT ? 1.1f : truckT ? 0.75f : 0.52f, m = s.Mass, iz = m * aF * bR * (busT ? 1.2f : 1f), half = s.RearTrack * 0.5f;
                    float shift = Mathf.Clamp(axSm * hG / L * m, -0.25f * m * 9.81f, 0.25f * m * 9.81f); // 브레이크를 밟으면 무게가 앞으로, 가속하면 뒤로 옮겨 간다
                    float fzF = m * 9.81f * bR / L - shift, fzR = m * 9.81f * aF / L + shift;
                    float lim = Mathf.Sqrt(Mathf.Max(0.2f, 1f - Mathf.Pow(ax / (mu * 9.81f), 2f))); // 세게 밟거나 가속하면 옆으로 버틸 힘이 준다(마찰원)
                    float alF = Mathf.Atan2(LatVel + aF * YawRate, Speed) - delta, alR = Mathf.Atan2(LatVel - bR * YawRate, Speed);
                    float lag = Mathf.Min(1f, h * Speed / (busT ? 0.55f : truckT ? 0.40f : 0.30f)); slipF += (alF - slipF) * lag; slipR += (alR - slipR) * lag; // 타이어는 조금 굴러야 힘이 생긴다
                    float fyF = TyreForce(slipF, mu * lim, fzF, busT ? 8.5f : truckT ? 12f : 15f), fyR = TyreForce(slipR, mu * lim, fzR, busT ? 10.5f : truckT ? 17f : 21f);
                    // 차체 자세 제어(ESC): 핸들이 가리키는 만큼 돌지 않으면 안쪽·바깥쪽 바퀴 하나에 브레이크를 걸어 잡는다. 그만큼 속도도 준다
                    float rMax = 0.85f * mu * 9.81f / Speed, rRef = Mathf.Clamp(Speed * Mathf.Tan(delta) / (L * (1f + Speed * Speed / 784f)), -rMax, rMax), e = YawRate - rRef, mz = 0f;
                    if (Mathf.Abs(e) > 0.05f) mz -= (Mathf.Abs(e) - 0.05f) * Mathf.Sign(e) * m * aF * bR * 6f;
                    if (Mathf.Abs(alR) > 0.07f) mz += (Mathf.Abs(alR) - 0.07f) * Mathf.Sign(alR) * m * aF * bR * 60f; // 뒤가 4도 넘게 흐르면 세게 잡는다
                    float mMax = 0.42f * mu * m * 9.81f * half; mz = Mathf.Clamp(mz, -mMax, mMax);
                    float dv = (-fyF * Mathf.Sin(delta) - Mathf.Abs(mz) / half) / m + LatVel * YawRate; Speed = Mathf.Max(0.1f, Speed + dv * wDyn * h); // 꺾은 바퀴가 밀리면 차가 느려진다
                    LatAccel = (fyF * Mathf.Cos(delta) + fyR) / m;
                    LatVel += (LatAccel - Speed * YawRate) * h; YawRate += (aF * fyF * Mathf.Cos(delta) - bR * fyR + mz) / iz * h;
                    if (wDyn < 1f) { float k = 1f - Mathf.Exp(-h * 30f * (1f - wDyn) / (wDyn + 0.02f)); LatVel = Mathf.Lerp(LatVel, bR * rk, k); YawRate = Mathf.Lerp(YawRate, rk, k); }
                    SlipAngle = Mathf.Max(Mathf.Abs(slipF), Mathf.Abs(slipR)) * wDyn;
                }
                else { LatVel = bR * rk; YawRate = rk; SlipAngle = 0f; LatAccel = Speed * rk; slipF = slipR = 0f; }
                axSm += (ax - axSm) * Mathf.Min(1f, h / 0.15f);
                float dpsi = YawRate * h;
                Pos += (Geo.Fwd(Heading + dpsi * 0.5f) * Speed + Geo.Right(Heading + dpsi * 0.5f) * (LatVel - bR * YawRate)) * h; // Pos 는 뒷축 가운데
                Heading += dpsi;
                WheelSpinDeg += Speed * h / s.TireRadius * Mathf.Rad2Deg;
            }

            if (!s.AutoTransmission && EngineOn)
            {
                float slip = G != 0f && cap > 0f ? Mathf.Clamp01(Mathf.Abs(EngineRadS - Speed / s.TireRadius * G) / 12f) : 0f;
                ClutchShake = slip * Mathf.Clamp01(engage / 0.3f);
                LugShake = G != 0f ? Mathf.Clamp01((s.IdleRpm * 0.95f - Rpm) / (s.IdleRpm * 0.95f - s.StallRpm)) : 0f;
            }
            else ClutchShake = LugShake = 0f;

            // ── 연석(15cm 단차) 물리 반응: 저속 턱 저항·튕김 / 고속 덜컥 승월 + 차체 충격 ──
            if (Course != null && (Pos - prevPos).sqrMagnitude > 1e-10f)
            {
                bool blockedByCurb = false;
                for (int w = 0; w < 4; w++)
                {
                    Vector2 wp = WheelPos(w);
                    float depth; Vector2 edge;
                    bool nowCurb = Course.CheckCurb(wp, out depth, out edge);
                    if (nowCurb && !onCurb[w])
                    {
                        if (OnCurbContact != null) OnCurbContact();
                        // 저속·저출력에서는 15cm 연석 턱에 걸려 튕겨 멈추고, 속도가 있거나 가속 중이면 덜컥거리며 올라탄다
                        bool canClimb = Mathf.Abs(Speed) >= 1.15f || Throttle > 0.55f;
                        if (!canClimb)
                        {
                            blockedByCurb = true;
                            if (curbSfxCd <= 0f)
                            {
                                curbSfxCd = 0.35f;
                                if (Sfx != null) Sfx.CurbHit(0.65f);
                                bumpVel += 0.45f;
                                Msg("연석 턱에 걸렸습니다!");
                            }
                            break;
                        }
                        else
                        {
                            onCurb[w] = true;
                            Speed *= 0.68f;
                            bumpVel += 0.95f;
                            if (curbSfxCd <= 0f)
                            {
                                curbSfxCd = 0.30f;
                                if (Sfx != null) Sfx.CurbHit(1f);
                                Msg("연석을 밟고 올라탔습니다!");
                            }
                        }
                    }
                    else if (!nowCurb && onCurb[w])
                    {
                        onCurb[w] = false;
                        bumpVel -= 0.60f;
                        if (curbSfxCd <= 0f)
                        {
                            curbSfxCd = 0.25f;
                            if (Sfx != null) Sfx.CurbHit(0.55f);
                        }
                    }
                }
                if (blockedByCurb)
                {
                    Pos = prevPos;
                    Heading = prevHeading; LatVel = YawRate = 0f;
                    Speed = -Speed * 0.22f;
                    if (Mathf.Abs(Speed) < 0.08f) Speed = 0f;
                }

                // ── 구조물(기둥·가드레일·방호벽·감독부스·건물) 차체 충돌 해결 ──
                Vector2 push;
                string hitStructure;
                if (Course.ResolveStructureCollision(BodyCenter, RightV, Fwd, s.Width * 0.5f, s.Length * 0.5f, out push, out hitStructure))
                {
                    Pos += push;
                    float into = Vector2.Dot(Fwd * Speed, push.normalized);
                    if (into < 0f) Speed = -Speed * 0.15f;
                    if (Mathf.Abs(Speed) < 0.08f) Speed = 0f;
                    if (crashSfxCd <= 0f)
                    {
                        crashSfxCd = 0.6f;
                        bumpVel += 0.8f;
                        if (Sfx != null) Sfx.Crash(Mathf.Clamp(0.55f + Mathf.Abs(into) * 0.25f, 0.55f, 1f));
                        Msg("구조물 충돌 (" + hitStructure + ")!");
                    }
                    if (OnStructureHit != null) OnStructureHit(hitStructure);
                }
            }

            // 서스펜션 상하 충격 감쇠 진동
            bumpVel += (-140f * BumpY - 16f * bumpVel) * dt;
            BumpY = Mathf.Clamp(BumpY + bumpVel * dt, -0.08f, 0.14f);
            if (Mathf.Abs(BumpY) < 0.0005f && Mathf.Abs(bumpVel) < 0.002f) { BumpY = 0f; bumpVel = 0f; }

            if (!s.AutoTransmission && EngineOn && Rpm < s.StallRpm)
            {
                EngineOn = false;
                string why = DriveLog.StallReason(this); DriveLog.Write(this, "시동 꺼짐: " + why);
                Msg("시동 꺼짐: " + why + "\n클러치 밟고 N에서 다시 시동(" + (GamePad.Active ? GamePad.West : "I") + ")");
                if (Sfx != null) Sfx.Stall();
                Haptics.Kick(1f, 0.5f, 0.55f);
                if (OnStall != null) OnStall();
            }
            // 서스펜션: 돌면 바깥으로, 브레이크를 밟으면 앞으로 기울었다가 돌아온다
            float perG = Spec.Style == VehicleStyle.Bus ? 0.0095f : Spec.Style == VehicleStyle.Truck ? 0.0075f : 0.0070f, wn = Spec.Style == VehicleStyle.Bus ? 7f : 9.5f; int ns = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 12);
            for (int i = 0; i < ns; i++)
            {
                float hs = dt / ns; leanRV += ((Mathf.Clamp(LatAccel, -9f, 9f) * perG - leanR) * wn * wn - leanRV * wn * 0.9f) * hs; leanR += leanRV * hs;
                leanPV += ((Mathf.Clamp(axSm, -9f, 6f) * perG * 0.45f - leanP) * wn * wn - leanPV * wn * 0.9f) * hs; leanP += leanPV * hs;
            }
            if (Sfx != null) Sfx.Skid(Mathf.Clamp01((SlipAngle - 0.085f) / 0.12f) * Mathf.Clamp01(Mathf.Abs(Speed) / 8f), Mathf.Abs(Speed));
            DriveLog.Sample(this, dt);
            if (Rpm >= 4000f && !overRev) { overRev = true; if (OnOverRev != null) OnOverRev(); }
            if (Rpm < 3500f) overRev = false;

            ApplyTransform();
        }

        public void ApplyTransform()
        {
            float hFL = Course != null ? Course.WheelHeight(WheelPos(0)) : 0f;
            float hFR = Course != null ? Course.WheelHeight(WheelPos(1)) : 0f;
            float hRL = Course != null ? Course.WheelHeight(WheelPos(2)) : 0f;
            float hRR = Course != null ? Course.WheelHeight(WheelPos(3)) : 0f;
            Pitch = Mathf.Atan2((hFL + hFR) * 0.5f - (hRL + hRR) * 0.5f, Spec.Wheelbase);
            Roll = Mathf.Atan2((hFL + hRL) * 0.5f - (hFR + hRR) * 0.5f, (Spec.FrontTrack + Spec.RearTrack) * 0.5f) - Mathf.Clamp(leanR, -0.1f, 0.1f); // 돌 때 차체가 바깥으로 기운다
            float hRear = (hRL + hRR) * 0.5f + BumpY;
            transform.position = Geo.To3(Pos, hRear);
            transform.rotation = Quaternion.Euler(-(Pitch + Mathf.Clamp(leanP, -0.05f, 0.04f)) * Mathf.Rad2Deg, Heading * Mathf.Rad2Deg, -Roll * Mathf.Rad2Deg);
        }
    }
}
