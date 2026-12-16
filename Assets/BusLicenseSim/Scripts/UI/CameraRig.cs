using UnityEngine;

namespace BusSim
{
    /// <summary>운전석 / 3인칭 / 위에서 보기 + 좌·우 사이드미러, 후방카메라, 탑뷰 보조화면(RenderTexture).</summary>
    public class CameraRig : MonoBehaviour
    {
        public enum Mode { Driver, Chase, Top, Overview }

        public BusController Bus;
        public CourseData Course;
        public Camera Main;
        public Mode CurrentMode = Mode.Driver;
        public bool ShowMirrors = true;
        public bool ShowTopInset = true;
        public RenderTexture LeftRT, RightRT, RearRT, TopRT, RoomRT;

        public readonly RenderTexture[] RoundRT = new RenderTexture[2]; // 버스의 둥근 볼록거울: 원미러(앞범퍼), 오른쪽 옆면
        readonly Camera[] roundCam = new Camera[2];
        public bool HasRound { get { return Bus != null && Bus.Spec.Style == VehicleStyle.Bus; } }

        Camera leftCam, rightCam, rearCam, topCam, roomCam;
        float yaw, pitch, chaseDist = 18f, topHeight = 40f;

        public void Init(BusController bus, CourseData course)
        {
            Bus = bus;
            Course = course;
            var go = new GameObject("MainCamera");
            go.tag = "MainCamera";
            go.transform.SetParent(transform, false);
            Main = go.AddComponent<Camera>();
            Main.nearClipPlane = 0.05f;
            Main.farClipPlane = 1500f;
            Main.fieldOfView = 68f;
            go.AddComponent<AudioListener>();

            LeftRT = new RenderTexture(512, 640, 24);
            RightRT = new RenderTexture(512, 640, 24);
            RearRT = new RenderTexture(400, 240, 16);
            TopRT = new RenderTexture(360, 360, 16);
            RoomRT = new RenderTexture(480, 144, 16);
            for (int i = 0; i < 2; i++) { RoundRT[i] = new RenderTexture(384, 384, 16); roundCam[i] = MakeCam("RoundMirror" + i, RoundRT[i], Vector3.zero, Quaternion.identity, BusVisual.RoundFov); roundCam[i].enabled = false; }
            roomCam = MakeCam("RoomMirrorCamera", RoomRT, Vector3.zero, Quaternion.identity, 18f); roomCam.enabled = false;
            leftCam = MakeCam("LeftMirror", LeftRT, Vector3.zero, Quaternion.identity, 38f);
            rightCam = MakeCam("RightMirror", RightRT, Vector3.zero, Quaternion.identity, 38f);
            rearCam = MakeCam("RearCamera", RearRT, Vector3.zero, Quaternion.identity, 80f);
            topCam = MakeCam("TopInset", TopRT, Vector3.zero, Quaternion.identity, 60f);
            topCam.transform.SetParent(transform, false);
            topCam.orthographic = true;
            AttachVehicle(bus, course);
        }

        public void AttachVehicle(BusController bus, CourseData course)
        {
            Bus = bus;
            Course = course;
            var s = bus.Spec;
            float front = s.Wheelbase + s.FrontOverhang, hw = s.Width * 0.5f;
            Vector3 lp, rp, bp;
            Quaternion lr, rr;
            if (s.Style == VehicleStyle.Bus)
            {
                lp = new Vector3(-(hw + 0.3f), 2.2f, front + 0.26f);
                rp = new Vector3(hw + 0.3f, 2.2f, front + 0.26f);
                lr = Quaternion.LookRotation(new Vector3(-0.05f, -0.20f, -1f));
                rr = Quaternion.LookRotation(new Vector3(0.05f, -0.20f, -1f));
                bp = new Vector3(0f, 2.9f, -s.RearOverhang - 0.05f);
                chaseDist = 18f; topHeight = 40f; topCam.orthographicSize = 13f;
            }
            else if (s.Style == VehicleStyle.Truck)
            {
                lp = new Vector3(-(hw + 0.19f), 1.40f, front - 0.32f);
                rp = new Vector3(hw + 0.19f, 1.40f, front - 0.32f);
                lr = Quaternion.LookRotation(new Vector3(-0.13f, -0.16f, -1f));
                rr = Quaternion.LookRotation(new Vector3(0.13f, -0.16f, -1f));
                bp = new Vector3(0f, 1.05f, -s.RearOverhang - 0.05f);
                chaseDist = 10.5f; topHeight = 28f; topCam.orthographicSize = 8.5f;
            }
            else
            {
                lp = new Vector3(-(hw + 0.13f), 0.99f, front - 1.34f);
                rp = new Vector3(hw + 0.13f, 0.99f, front - 1.34f);
                lr = Quaternion.LookRotation(new Vector3(-0.12f, -0.14f, -1f));
                rr = Quaternion.LookRotation(new Vector3(0.12f, -0.14f, -1f));
                bp = new Vector3(0f, 0.92f, -s.RearOverhang - 0.05f);
                chaseDist = 9.5f; topHeight = 26f; topCam.orthographicSize = 8.0f;
            }
            PlaceCam(leftCam, bus.transform, lp, lr, s.Style == VehicleStyle.Bus ? 38f : 42f);
            PlaceCam(rightCam, bus.transform, rp, rr, s.Style == VehicleStyle.Bus ? 38f : 42f);
            var vis = bus.GetComponent<BusVisual>();
            if (vis != null) PlaceCam(roomCam, bus.transform, vis.RoomMirrorPos, Quaternion.LookRotation(new Vector3(0f, s.Style == VehicleStyle.Bus ? -0.16f : -0.06f, -1f)), vis.RoomMirrorFov);
            if (vis != null) for (int i = 0; i < 2; i++)
            {
                PlaceCam(roundCam[i], bus.transform, HasRound ? vis.RoundPos(i) + new Vector3(0f, -0.02f, -0.07f) : Vector3.zero, BusVisual.RoundLook(i), BusVisual.RoundFov);
                if (vis.RoundMats[i] != null) vis.RoundMats[i].mainTexture = RoundRT[i];
            }
            PlaceCam(rearCam, bus.transform, bp, Quaternion.LookRotation(new Vector3(0f, -0.68f, -1f)), 80f);
        }

        /// <summary>차에 달린 사이드미러가 지금 화면 안에 보이는가. 보이면 보조 화면을 띄울 필요가 없다.</summary>
        public bool MirrorInView(bool left)
        {
            if (CurrentMode != Mode.Driver || Main == null) return false;
            return InView(left ? leftCam : rightCam);
        }
        /// <summary>운전석 화면에서 룸미러의 아래 끝(화면 위에서 잰 비율)과 가로 위치. 보이지 않으면 false.</summary>
        public bool RoomMirrorOnScreen(out float bottom, out float x)
        {
            bottom = 0f; x = 0f; if (CurrentMode != Mode.Driver || Main == null || roomCam == null) return false;
            Vector3 c = Main.WorldToViewportPoint(roomCam.transform.position), b = Main.WorldToViewportPoint(roomCam.transform.position - Vector3.up * 0.13f);
            if (c.z <= 0f || c.y < 0f || c.y > 1.05f) return false; bottom = 1f - Mathf.Min(c.y, b.y); x = c.x; return true;
        }
        public bool RoundInView(int i) { return CurrentMode == Mode.Driver && Main != null && InView(roundCam[i]); }
        bool InView(Camera c)
        {
            Vector3 v = Main.WorldToViewportPoint(c.transform.position);
            return v.z > 0f && v.x > 0.03f && v.x < 0.97f && v.y > 0.12f && v.y < 0.95f;
        }

        static void PlaceCam(Camera c, Transform parent, Vector3 pos, Quaternion rot, float fov)
        {
            if (c == null) return;
            c.transform.SetParent(parent, false);
            c.transform.localPosition = pos;
            c.transform.localRotation = rot;
            c.fieldOfView = fov;
        }

        Camera MakeCam(string name, RenderTexture rt, Vector3 localPos, Quaternion localRot, float fov)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Bus.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var c = go.AddComponent<Camera>();
            c.targetTexture = rt;
            c.fieldOfView = fov;
            c.nearClipPlane = 0.05f;
            c.farClipPlane = 400f;
            c.depth = -10;
            return c;
        }

        public void HandleInput()
        {
            if (GameInput.Down(K.C) || PhoneDash.Take("view") || GamePad.Pressed(Pad.R3))
            {
                CurrentMode = CurrentMode == Mode.Driver ? Mode.Chase : (CurrentMode == Mode.Chase ? Mode.Top : Mode.Driver);
                yaw = pitch = 0f;
            }
            if (GameInput.Down(K.V)) ShowMirrors = !ShowMirrors;
            if (GameInput.Down(K.M)) ShowTopInset = !ShowTopInset;
            float sc = GameInput.Scroll();
            if (sc != 0f)
            {
                if (CurrentMode == Mode.Chase) chaseDist = Mathf.Clamp(chaseDist - sc * 2f, 8f, 45f);
                if (CurrentMode == Mode.Top) topHeight = Mathf.Clamp(topHeight - sc * 4f, 12f, 120f);
                if (CurrentMode == Mode.Driver) Main.fieldOfView = Mathf.Clamp(Main.fieldOfView - sc * 3f, 40f, 95f);
            }
            if (GameInput.RightMouse())
            {
                Vector2 d = GameInput.MouseDelta();
                yaw = Mathf.Clamp(yaw + d.x * 3f, -170f, 170f);
                pitch = Mathf.Clamp(pitch - d.y * 3f, -60f, 45f);
            }
            else if (GameInput.Held(K.Comma) || GameInput.Held(K.Period)) // 누르고 있는 동안 고개를 돌린다. 둘 다 누르면 뒤를 본다
            {
                bool l = GameInput.Held(K.Comma), rr = GameInput.Held(K.Period);
                yaw = Mathf.MoveTowards(yaw, l && rr ? 160f : l ? -72f : 72f, 420f * Time.deltaTime);
            }
            else if (Mathf.Abs(GamePad.S.RX) > 0.15f) // 패드 오른쪽 스틱 좌우 = 고개 돌리기
                yaw = Mathf.MoveTowards(yaw, GamePad.S.RX * 95f, 260f * Time.deltaTime);
            else if (CurrentMode == Mode.Driver)
            {
                // 오른쪽 버튼을 떼면 서서히 정면으로
                yaw = Mathf.MoveTowards(yaw, 0f, 260f * Time.deltaTime);
                pitch = Mathf.MoveTowards(pitch, 0f, 60f * Time.deltaTime);
            }
        }

        void LateUpdate()
        {
            if (Bus == null || Main == null) return;
            var bt = Bus.transform;
            bool mirrors = ShowMirrors && CurrentMode != Mode.Overview;
            leftCam.enabled = mirrors;
            rightCam.enabled = mirrors;
            rearCam.enabled = mirrors && Bus.Gear < 0;
            if (mirrors && CurrentMode == Mode.Driver && Time.frameCount % 3 == 0) roomCam.Render(); // 룸미러는 세 장면에 한 번만 그린다
            if (mirrors && HasRound) roundCam[Time.frameCount % 2].Render(); // 두 개를 돌아가며 한 장면에 하나씩
            topCam.enabled = ShowTopInset && CurrentMode != Mode.Overview && CurrentMode != Mode.Top;

            switch (CurrentMode)
            {
                case Mode.Driver:
                    Main.transform.position = bt.TransformPoint(BusVisual.DriverEye(Bus.Spec));
                    Main.transform.rotation = bt.rotation * Quaternion.Euler(10f + pitch, yaw, 0f);
                    break;
                case Mode.Chase:
                {
                    bool small = Bus.Spec.Style != VehicleStyle.Bus;
                    Quaternion q = Quaternion.Euler(18f + pitch, Bus.Heading * Mathf.Rad2Deg + yaw, 0f);
                    Vector3 target = bt.position + Vector3.up * (small ? 1.35f : 2.0f) + bt.forward * (small ? 1.4f : 3f);
                    Vector3 want = target - q * Vector3.forward * chaseDist;
                    Main.transform.position = Vector3.Lerp(Main.transform.position, want, 1f - Mathf.Exp(-8f * Time.deltaTime));
                    Main.transform.rotation = Quaternion.LookRotation(target - Main.transform.position);
                    break;
                }
                case Mode.Top:
                {
                    Vector3 c = bt.position + bt.forward * (Bus.Spec.Style == VehicleStyle.Bus ? 2.2f : 1.3f);
                    Main.transform.position = c + Vector3.up * topHeight;
                    Main.transform.rotation = Quaternion.Euler(90f, Bus.Heading * Mathf.Rad2Deg, 0f);
                    break;
                }
                case Mode.Overview:
                {
                    float t = Time.time * 0.04f;
                    Vector3 c = Course.Center;
                    float r = Course.Extent * 0.55f;
                    Main.transform.position = c + new Vector3(Mathf.Sin(t) * r, Course.Extent * 0.34f, -Mathf.Cos(t) * r);
                    Main.transform.rotation = Quaternion.LookRotation(c - Main.transform.position);
                    break;
                }
            }

            if (topCam.enabled)
            {
                Vector3 c = bt.position + bt.forward * (Bus.Spec.Style == VehicleStyle.Bus ? 2.2f : 1.3f);
                topCam.transform.position = c + Vector3.up * (Bus.Spec.Style == VehicleStyle.Bus ? 40f : 28f);
                topCam.transform.rotation = Quaternion.Euler(90f, Bus.Heading * Mathf.Rad2Deg, 0f);
            }
        }
    }
}
