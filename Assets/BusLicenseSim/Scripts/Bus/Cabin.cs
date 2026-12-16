using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 실내와 사이드미러. 차체 안쪽면(Skin)이 문·기둥·천장을 만들고, 여기서 그 위에 대시보드·문 손잡이·좌석 등을 붙인다.
    /// 시험차 실내(센터페시아 위 채점기와 적·녹 경광등, 가운데 룸미러)는 실제 시험차 촬영 영상을 보고 맞췄다.
    /// </summary>
    public partial class BusVisual
    {
        Material mDash, mDark, mGrey, mLight, mFabric, mChrome, mSilver, mBelt;
        Material roomMat;
        /// <summary>룸미러 카메라 자리(차 기준).</summary>
        public Vector3 RoomMirrorPos; public float RoomMirrorFov = 20f;
        public ExamTerminal Terminal;
        readonly List<Telltale> telltales = new List<Telltale>();
        struct Telltale { public Renderer R; public Func<bool> On; public Material OnM, OffM; }

        // ───────────────────── 겉면 + 안쪽면 + 유리 ─────────────────────
        void Skin(string name, Mesh mesh, Texture2D tex, float smooth)
        {
            Shader so = Resources.Load<Shader>("BusBody"), si = Resources.Load<Shader>("BusBodyInner"), sg = Resources.Load<Shader>("BusGlass");
            if (so == null || si == null || sg == null || MeshKit.IsSRP) { MeshTools.Obj(name, root, mesh, MeshTools.Textured(tex, smooth), Vector3.zero, Quaternion.identity); return; }
            var o = new Material(so) { mainTexture = tex }; o.SetFloat("_Smooth", smooth);
            MeshTools.Obj(name, root, mesh, o, Vector3.zero, Quaternion.identity);
            var i = new Material(si) { mainTexture = tex };
            bool bus = s.Style == VehicleStyle.Bus;
            i.SetColor("_Low", bus ? new Color(0.43f, 0.44f, 0.45f) : new Color(0.19f, 0.195f, 0.205f));
            i.SetColor("_High", bus ? new Color(0.72f, 0.73f, 0.71f) : new Color(0.63f, 0.63f, 0.61f));
            i.SetFloat("_Belt", bus ? 1.455f : s.Style == VehicleStyle.Truck ? 1.105f : 0.92f);
            i.SetFloat("_Inset", bus ? 0.035f : 0.028f);
            MeshTools.Obj(name + "Inner", root, mesh, i, Vector3.zero, Quaternion.identity).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var g = new Material(sg) { mainTexture = tex };
            MeshTools.Obj(name + "Glass", root, mesh, g, Vector3.zero, Quaternion.identity).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void CabinMats()
        {
            mDash = MeshKit.Lit(new Color(0.155f, 0.16f, 0.17f), 0.22f); mDark = MeshKit.Lit(new Color(0.055f, 0.057f, 0.062f), 0.35f);
            mGrey = MeshKit.Lit(new Color(0.42f, 0.43f, 0.44f), 0.2f); mLight = MeshKit.Lit(new Color(0.70f, 0.71f, 0.69f), 0.12f);
            mFabric = MeshKit.Lit(new Color(0.23f, 0.25f, 0.28f), 0.05f); mChrome = MeshKit.Lit(new Color(0.70f, 0.71f, 0.72f), 0.8f);
            mSilver = MeshKit.Lit(new Color(0.50f, 0.51f, 0.53f), 0.55f); mBelt = MeshKit.Lit(new Color(0.09f, 0.09f, 0.10f), 0.15f);
        }

        Transform Node(string n, Vector3 p, Quaternion q) { var t = new GameObject(n).transform; t.SetParent(root, false); t.localPosition = p; t.localRotation = q; return t; }
        GameObject B(float x, float y, float z, float sx, float sy, float sz, float r, Material m) { return MeshTools.Box(root, new Vector3(x, y, z), new Vector3(sx, sy, sz), r, m); }
        GameObject B(float x, float y, float z, float sx, float sy, float sz, float r, Material m, float ex, float ey, float ez) { return MeshTools.Box(root, new Vector3(x, y, z), new Vector3(sx, sy, sz), r, m, Quaternion.Euler(ex, ey, ez)); }
        void Tube(float r, Material m, params Vector3[] p) { MeshTools.Obj("Tube", root, MeshTools.Tube(p, r, 10), m, Vector3.zero, Quaternion.identity); }
        GameObject Cyl(Transform par, Vector3 p, float d, float h, Material m, Quaternion q) { return MeshKit.Prim(PrimitiveType.Cylinder, par, p, new Vector3(d, h * 0.5f, d), m, q); }
        static Vector3 V3(float x, float y, float z) { return new Vector3(x, y, z); }

        // ───────────────────── 공통 부품 ─────────────────────
        /// <summary>채점기(화면)와 적·녹 경광등. p = 화면 가운데, standY = 올려놓은 면의 높이.</summary>
        void ScoreUnit(Vector3 p, float yaw, float w, float standY)
        {
            var t = Node("Terminal", p, Quaternion.Euler(8f, yaw, 0f));
            float h = w * 0.655f;
            MeshTools.Box(t, V3(0, 0, 0.014f), V3(w, h, 0.034f), 0.012f, mDark);
            MeshTools.Box(t, V3(0, -h * 0.5f + 0.012f, 0.05f), V3(w * 0.4f, 0.05f, 0.06f), 0.015f, mDark);
            MeshKit.Prim(PrimitiveType.Sphere, t, V3(w * 0.36f, -h * 0.5f + 0.009f, -0.003f), Vector3.one * 0.004f, MeshKit.Unlit(new Color(1f, 0.15f, 0.1f)));
            B(p.x, (p.y - h * 0.5f + standY) * 0.5f, p.z + 0.04f, 0.06f, Mathf.Max(0.02f, p.y - h * 0.5f - standY + 0.04f), 0.05f, 0.012f, mDark);
            Terminal = t.gameObject.AddComponent<ExamTerminal>();
            Terminal.Build(w * 0.90f, h * 0.82f, V3(0, 0.004f, -0.0045f));
            // 경광등: 아래 초록, 위 빨강
            float d = w * 0.24f, lx = p.x + w * 0.5f + d * 0.75f, lz = p.z + 0.03f, y0 = standY;
            Cyl(root, V3(lx, y0 + 0.01f, lz), d * 1.15f, 0.03f, mDark, Quaternion.identity);
            okLamp = Cyl(root, V3(lx, y0 + 0.025f + d * 0.42f, lz), d, d * 0.84f, greenOn, Quaternion.identity).GetComponent<Renderer>();
            Cyl(root, V3(lx, y0 + 0.025f + d * 0.86f, lz), d * 1.03f, 0.006f, mGrey, Quaternion.identity);
            AlarmLamps = new[] { Cyl(root, V3(lx, y0 + 0.028f + d * 1.30f, lz), d, d * 0.84f, redOff, Quaternion.identity).GetComponent<Renderer>() };
            Cyl(root, V3(lx, y0 + 0.03f + d * 1.74f, lz), d * 0.9f, 0.01f, mGrey, Quaternion.identity);
        }

        /// <summary>앞유리 안쪽 룸미러. 뒤를 보는 화면이 비친다.</summary>
        void RoomMirror(Vector3 p, float w, float h, float stalk)
        {
            Vector3 toEye = (DriverEye(s) - p).normalized, n = (toEye + Vector3.back).normalized;
            var t = Node("RoomMirror", p, Quaternion.LookRotation(-n, Vector3.up));
            MeshTools.Box(t, V3(0, 0, 0.012f), V3(w, h, 0.03f), h * 0.35f, mDark);
            Tube(0.007f, mDark, p + V3(0, 0, 0.03f), p + V3(0, stalk * 0.6f, 0.045f), p + V3(0, stalk, 0.06f));
            var sh = Resources.Load<Shader>("BusMirror"); if (sh == null) return;
            roomMat = new Material(sh); RoomMirrorPos = p + V3(0, 0, -0.02f);
            var q = new Surf(); const int k = 40; int mid = q.Add(V3(0, 0, -0.0045f), Vector3.back, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= k; i++)
            {
                float a = i * 2f * Mathf.PI / k, x = Mathf.Cos(a), y = Mathf.Sin(a);
                x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.35f); y = Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), 0.6f);
                q.Add(V3(x * w * 0.475f, y * h * 0.43f, -0.0045f), Vector3.back, new Vector2(0.5f + x * 0.5f, 0.5f + y * 0.5f));
            }
            for (int i = 0; i < k; i++) q.Tri(mid, mid + 1 + i, mid + 2 + i);
            MeshTools.Obj("MirrorGlass", t, q.ToMesh(), roomMat, Vector3.zero, Quaternion.identity);
        }

        public void SetRoomMirror(Texture t) { if (roomMat != null) roomMat.mainTexture = t; }

        void Vent(Transform par, Vector3 p, float w, float h)
        {
            MeshTools.Box(par, p, V3(w, h, 0.012f), 0.005f, mDark);
            for (int i = 0; i < 4; i++) MeshTools.Box(par, p + V3(0, h * (-0.33f + i * 0.22f), -0.007f), V3(w * 0.9f, h * 0.07f, 0.006f), 0.002f, mGrey);
        }

        /// <summary>문 안쪽: 팔걸이, 손잡이, 창문 스위치(또는 돌리는 손잡이), 스피커, 수납칸.</summary>
        void DoorCard(int sd, float x, float z0, float z1, float y0, float belt, bool crank)
        {
            float zc = (z0 + z1) * 0.5f, L = z1 - z0, h = belt - y0;
            B(sd * x, belt - 0.02f, zc, 0.07f, 0.035f, L, 0.015f, mDash);
            B(sd * (x - 0.005f), y0 + h * 0.36f, zc, 0.045f, h * 0.62f, L * 0.94f, 0.02f, mDash);
            B(sd * (x - 0.04f), belt - h * 0.40f, zc - L * 0.06f, 0.085f, 0.05f, L * 0.52f, 0.022f, mDark);
            B(sd * (x - 0.035f), belt - h * 0.22f, zc + L * 0.24f, 0.018f, 0.032f, 0.11f, 0.008f, mChrome);
            if (crank)
            {
                Cyl(root, V3(sd * (x - 0.035f), belt - h * 0.55f, zc + L * 0.27f), 0.05f, 0.03f, mDark, Quaternion.Euler(0, 0, 90));
                B(sd * (x - 0.055f), belt - h * 0.55f + 0.03f, zc + L * 0.27f + 0.03f, 0.016f, 0.10f, 0.022f, 0.007f, mDark, 35, 0, 0);
            }
            else for (int i = 0; i < 3; i++) B(sd * (x - 0.045f), belt - h * 0.40f + 0.028f, zc + L * (0.06f + i * 0.05f), 0.028f, 0.008f, L * 0.035f, 0.003f, mGrey);
            Cyl(root, V3(sd * (x - 0.028f), y0 + h * 0.24f, z1 - L * 0.17f), h * 0.34f, 0.012f, mDark, Quaternion.Euler(0, 0, 90));
            B(sd * (x - 0.04f), y0 + h * 0.13f, zc - L * 0.12f, 0.06f, h * 0.16f, L * 0.5f, 0.02f, mDark);
        }

        /// <summary>등받이가 감싸는 앞좌석 + 머리받침 + 안전벨트. p = 좌석 바닥 가운데, pillar = 벨트 고리 자리.</summary>
        void FrontSeat(Vector3 p, float w, Material m, int beltSide, float pillarX, float pillarY, float pillarZ)
        {
            MeshTools.Box(root, p + V3(0, 0.12f, 0), V3(w * 0.82f, 0.18f, 0.42f), 0.03f, mDark);
            MeshTools.Box(root, p + V3(0, 0.24f, 0.02f), V3(w * 0.78f, 0.11f, 0.50f), 0.05f, m, Quaternion.Euler(-4f, 0, 0));
            var bk = Node("SeatBack", p + V3(0, 0.27f, -0.20f), Quaternion.Euler(-13f, 0, 0));
            MeshTools.Box(bk, V3(0, 0.29f, 0), V3(w * 0.74f, 0.58f, 0.10f), 0.05f, m);
            MeshTools.Box(bk, V3(0, 0.29f, -0.035f), V3(w * 0.86f, 0.52f, 0.05f), 0.025f, mDark);
            foreach (int k in new[] { -1, 1 })
            {
                MeshTools.Box(root, p + V3(k * w * 0.42f, 0.26f, 0.02f), V3(w * 0.15f, 0.13f, 0.48f), 0.045f, m, Quaternion.Euler(-4f, 0, k * -14f));
                MeshTools.Box(bk, V3(k * w * 0.40f, 0.26f, 0.025f), V3(w * 0.15f, 0.48f, 0.10f), 0.045f, m, Quaternion.Euler(0, k * 18f, 0));
                Cyl(bk, V3(k * 0.05f, 0.61f, 0), 0.011f, 0.10f, mChrome, Quaternion.identity);
            }
            MeshTools.Box(bk, V3(0, 0.72f, 0.005f), V3(0.25f, 0.16f, 0.09f), 0.04f, m);
            // 안전벨트: 기둥 위 고리에서 좌석 옆으로
            Vector3 top = V3(beltSide * pillarX, pillarY, pillarZ), low = p + V3(beltSide * w * 0.5f, 0.12f, -0.18f), d = low - top;
            MeshTools.Box(root, (top + low) * 0.5f, V3(0.004f, 0.045f, d.magnitude), 0.001f, mBelt, Quaternion.LookRotation(d.normalized, Vector3.forward));
            MeshTools.Box(root, top, V3(0.03f, 0.07f, 0.05f), 0.012f, mDark);
            MeshTools.Box(root, p + V3(-beltSide * w * 0.5f, 0.24f, -0.12f), V3(0.03f, 0.12f, 0.05f), 0.01f, mDark, Quaternion.Euler(-20, 0, 0));
            MeshTools.Box(root, p + V3(-beltSide * w * 0.5f, 0.302f, -0.142f), V3(0.022f, 0.012f, 0.035f), 0.003f, MeshKit.Lit(new Color(0.75f, 0.06f, 0.05f), 0.4f), Quaternion.Euler(-20, 0, 0));
        }

        void Lamp(Transform c, float x, float y, float size, Material on, Material off, Func<bool> f)
        {
            var r = MeshTools.Box(c, V3(x, y, -0.014f), V3(size * 1.5f, size, 0.004f), 0.0015f, off).GetComponent<Renderer>();
            telltales.Add(new Telltale { R = r, On = f, OnM = on, OffM = off });
        }

        /// <summary>계기판 아래 표시등: 좌 방향지시등 · 전조등 · 상향등 · 주차브레이크 · 안전벨트 · 우 방향지시등.</summary>
        void TelltaleRow(Transform c, float y, float step, float size)
        {
            var dim = MeshKit.Lit(new Color(0.07f, 0.075f, 0.08f), 0.3f); var blueOn = MeshKit.Unlit(new Color(0.2f, 0.5f, 1f));
            Lamp(c, -2.5f * step, y, size, greenOn, dim, () => (bus.LeftSignal || bus.Hazard) && bus.BlinkOn);
            Lamp(c, -1.5f * step, y, size, greenOn, dim, () => bus.Headlight);
            Lamp(c, -0.5f * step, y, size, blueOn, dim, () => bus.HighBeam && bus.Headlight);
            Lamp(c, 0.5f * step, y, size, redOn, dim, () => bus.ParkingBrake);
            Lamp(c, 1.5f * step, y, size, redOn, dim, () => !bus.Belt);
            Lamp(c, 2.5f * step, y, size, greenOn, dim, () => (bus.RightSignal || bus.Hazard) && bus.BlinkOn);
        }

        void TickTelltales() { for (int i = 0; i < telltales.Count; i++) { var t = telltales[i]; t.R.sharedMaterial = t.On() ? t.OnM : t.OffM; } }

        void Wheel(Transform mount, float R, float hubW, float[] spokes, Material spokeMat)
        {
            steeringWheel = new GameObject("SteeringWheel").transform; steeringWheel.SetParent(mount, false);
            MeshTools.Obj("Rim", steeringWheel, MeshTools.Torus(R, R * 0.078f), mDark, Vector3.zero, Quaternion.identity);
            MeshTools.Box(steeringWheel, V3(0, -0.02f, -R * 0.04f), V3(hubW, 0.05f, hubW * 0.78f), 0.024f, mDash);
            MeshTools.Box(steeringWheel, V3(0, 0.006f, -R * 0.04f), V3(hubW * 0.30f, 0.006f, hubW * 0.2f), 0.003f, mSilver);
            foreach (float a in spokes)
            {
                MeshTools.Box(steeringWheel, Quaternion.Euler(0, a, 0) * V3(0, -0.012f, R * 0.62f), V3(R * 0.20f, 0.016f, R * 0.70f), 0.007f, mDark, Quaternion.Euler(-5f, a, 0));
                MeshTools.Box(steeringWheel, Quaternion.Euler(0, a, 0) * V3(0, -0.004f, R * 0.60f), V3(R * 0.11f, 0.010f, R * 0.50f), 0.004f, spokeMat, Quaternion.Euler(-5f, a, 0));
            }
            MeshTools.Box(steeringWheel, V3(0, R * 0.072f, R), V3(0.034f, 0.004f, R * 0.09f), 0.0015f, MeshKit.Unlit(new Color(0.95f, 0.65f, 0.1f))); // 핸들 위치 표시
        }

        // ───────────────────── 버스 실내 ─────────────────────
        void Interior()
        {
            CabinMats();
            Vector3 eye = DriverEye(s); float zc = (front + rear) * 0.5f, len = front - rear;
            var floor = MeshKit.Lit(new Color(0.27f, 0.28f, 0.29f), 0.12f); var yellow = MeshKit.Lit(new Color(0.88f, 0.66f, 0.08f), 0.3f);
            var rail = MeshKit.Lit(new Color(0.86f, 0.62f, 0.07f), 0.5f); var black = MeshKit.Lit(new Color(0.05f, 0.05f, 0.055f), 0.2f);
            var redSw = MeshKit.Lit(new Color(0.65f, 0.06f, 0.05f), 0.4f);
            float d0 = s.Wheelbase + 0.68f, d1 = s.Wheelbase + 1.76f, dc = (d0 + d1) * 0.5f, dl = d1 - d0, in0 = hw - 0.05f, st = 0.42f, fz = front - 0.08f; // 앞문 자리

            // 바닥과 앞문 계단
            B(0, 0.98f, (rear + 0.1f + d0) * 0.5f, hw * 2 - 0.08f, 0.05f, d0 - rear - 0.1f, 0.01f, floor);
            B((st - in0) * 0.5f, 0.98f, (d0 + fz) * 0.5f, st + in0, 0.05f, fz - d0, 0.01f, floor);
            B((st + in0) * 0.5f, 0.98f, (d1 + fz) * 0.5f, in0 - st, 0.05f, fz - d1, 0.01f, floor);
            B(0.61f, 0.70f, dc, 0.40f, 0.04f, dl, 0.01f, floor); B(0.99f, 0.42f, dc, 0.42f, 0.04f, dl, 0.01f, floor);
            B(st, 0.84f, dc, 0.02f, 0.28f, dl, 0.005f, mGrey); B(0.80f, 0.56f, dc, 0.02f, 0.28f, dl, 0.005f, mGrey);
            B(st + 0.01f, 1.006f, dc, 0.05f, 0.012f, dl, 0.004f, yellow); B(0.80f, 0.722f, dc, 0.05f, 0.012f, dl, 0.004f, yellow);
            foreach (float z in new[] { d0, d1 }) B((st + in0) * 0.5f, 0.69f, z, in0 - st, 0.60f, 0.03f, 0.005f, mGrey);
            // 바퀴집(좌석 아래 턱)
            foreach (float wz in new[] { 0f, s.Wheelbase }) foreach (int sd in new[] { -1, 1 }) B(sd * 0.92f, 1.08f, wz, 0.60f, 0.20f, 1.28f, 0.05f, floor);

            // 천장, 조명, 공기 통로, 손잡이
            B(0, 2.93f, zc - 0.1f, hw * 2 - 0.3f, 0.05f, len - 0.5f, 0.02f, mLight);
            foreach (int sd in new[] { -1, 1 })
            {
                B(sd * (hw - 0.17f), 2.80f, zc - 0.25f, 0.24f, 0.17f, len - 1.0f, 0.06f, mLight);
                B(sd * 0.36f, 2.90f, zc - 0.4f, 0.16f, 0.03f, len - 2.2f, 0.01f, MeshKit.Unlit(new Color(0.93f, 0.94f, 0.90f)));
                for (float z = rear + 0.8f; z < front - 1.5f; z += 0.95f) Cyl(root, V3(sd * (hw - 0.22f), 2.712f, z), 0.07f, 0.015f, mDark, Quaternion.identity);
                Tube(0.015f, mChrome, V3(sd * 0.40f, 2.88f, 5.15f), V3(sd * 0.40f, 2.66f, 5.0f), V3(sd * 0.40f, 2.63f, 4.7f), V3(sd * 0.40f, 2.63f, 1.0f), V3(sd * 0.40f, 2.63f, -2.1f), V3(sd * 0.40f, 2.66f, -2.35f), V3(sd * 0.40f, 2.88f, -2.5f));
                for (float z = 4.4f; z > -2f; z -= 0.8f)
                {
                    B(sd * 0.40f, 2.555f, z, 0.022f, 0.15f, 0.006f, 0.002f, mGrey);
                    MeshTools.Obj("Strap", root, MeshTools.Torus(0.046f, 0.0075f), mLight, V3(sd * 0.40f, 2.435f, z), Quaternion.Euler(90, 0, 0));
                }
                for (float z = 3.8f; z > -2.2f; z -= 1.9f) Tube(0.016f, rail, V3(sd * 0.30f, 1.0f, z), V3(sd * 0.30f, 1.8f, z), V3(sd * 0.31f, 2.4f, z), V3(sd * 0.40f, 2.9f, z));
            }
            // 앞문: 손잡이 봉, 위 개폐 장치, 뒤 가림판, 소화기
            B(hw - 0.15f, 2.74f, dc, 0.22f, 0.2f, dl + 0.1f, 0.03f, mGrey);
            foreach (float z in new[] { d0 - 0.05f, d1 + 0.05f }) Tube(0.017f, rail, V3(st + 0.04f, 1.0f, z), V3(st + 0.04f, 1.95f, z), V3(st + 0.04f, 2.9f, z));
            foreach (float z in new[] { dc - 0.09f, dc + 0.09f }) Tube(0.013f, rail, V3(hw - 0.06f, 1.05f, z), V3(hw - 0.12f, 1.15f, z), V3(hw - 0.12f, 1.75f, z), V3(hw - 0.06f, 1.85f, z));
            B(0.82f, 1.36f, d0 - 0.06f, 0.78f, 0.72f, 0.03f, 0.01f, mGrey);
            Cyl(root, V3(1.0f, 1.22f, d0 - 0.16f), 0.13f, 0.42f, MeshKit.Lit(new Color(0.72f, 0.05f, 0.04f), 0.5f), Quaternion.identity); Cyl(root, V3(1.0f, 1.46f, d0 - 0.16f), 0.05f, 0.08f, mDark, Quaternion.identity);

            // 앞유리 위: 덮개, 햇빛 가리개, 룸미러
            B(0, 2.78f, front - 0.40f, hw * 2 - 0.2f, 0.28f, 0.26f, 0.06f, mLight);
            foreach (float x in new[] { eye.x, 0.55f }) B(x, 2.60f, front - 0.31f, 0.86f, 0.15f, 0.02f, 0.008f, mDark, -10, 0, 0);
            RoomMirrorFov = 24f; RoomMirror(V3(-0.08f, 2.50f, front - 0.50f), 0.42f, 0.14f, 0.16f);

            // 대시보드: 운전자를 감싸며 오른쪽으로 낮아진다
            B(0f, 1.27f, front - 0.31f, hw * 2 - 0.16f, 0.52f, 0.40f, 0.10f, mDash); B(0f, 1.47f, front - 0.17f, hw * 2 - 0.30f, 0.05f, 0.30f, 0.02f, black);
            B(eye.x, 1.55f, front - 0.38f, 0.82f, 0.26f, 0.34f, 0.09f, mDash, -14, 0, 0);
            B(-0.10f, 1.43f, front - 0.50f, 0.52f, 0.32f, 0.34f, 0.07f, mDash, -20, 32, 0);
            Cluster(V3(eye.x, 1.59f, front - 0.555f), Quaternion.Euler(24f, 0, 0), mDark);
            var panel = Node("SwitchPanel", V3(-0.19f, 1.45f, front - 0.665f), Quaternion.Euler(20f, 32f, 0));
            MeshTools.Box(panel, V3(0, 0.008f, 0.004f), V3(0.42f, 0.17f, 0.012f), 0.006f, mDark);
            for (int i = 0; i < 12; i++)
            {
                var sp = V3(-0.16f + (i % 6) * 0.064f, 0.045f - (i / 6) * 0.075f, -0.004f);
                MeshTools.Box(panel, sp, V3(0.048f, 0.052f, 0.02f), 0.008f, i == 2 ? redSw : mDash);
                MeshTools.Box(panel, sp + V3(0, 0.012f, -0.0105f), V3(0.018f, 0.008f, 0.002f), 0.0005f, mLight);
            }
            for (int i = 0; i < 3; i++) Vent(root, V3(0.25f + i * 0.28f, 1.36f, front - 0.515f), 0.2f, 0.07f);
            B(0.55f, 1.20f, front - 0.515f, 0.74f, 0.14f, 0.012f, 0.005f, mDash); B(0.55f, 1.25f, front - 0.525f, 0.10f, 0.015f, 0.012f, 0.004f, mChrome); // 수납함
            ScoreUnit(V3(-0.25f, 1.745f, front - 0.40f), 25f, 0.29f, 1.60f);

            var mount = Node("SteeringWheelMount", V3(eye.x, 1.69f, front - 0.58f), Quaternion.Euler(-34f, 0, 0));
            Wheel(mount, 0.225f, 0.15f, new[] { 70f, -70f, 150f, -150f }, mDark);
            Cyl(mount, V3(0, -0.28f, 0), 0.085f, 0.48f, mDash, Quaternion.identity);
            foreach (int k in new[] { -1, 1 }) MeshTools.Box(mount, V3(k * 0.13f, -0.07f, 0.02f), V3(0.18f, 0.018f, 0.02f), 0.008f, mDark, Quaternion.Euler(0, 0, k * -10f));

            // 왼쪽 조작대: 문 스위치, 에어 주차브레이크 밸브
            B(-hw + 0.15f, 1.20f, eye.z - 0.10f, 0.20f, 0.40f, 0.95f, 0.04f, mDash);
            for (int i = 0; i < 4; i++) B(-hw + 0.15f, 1.408f, eye.z + 0.05f + i * 0.07f, 0.06f, 0.016f, 0.045f, 0.004f, i == 0 ? redSw : mGrey);
            handbrakePivot = Node("ParkingValve", V3(-hw + 0.16f, 1.40f, eye.z - 0.14f), Quaternion.identity);
            MeshTools.Box(handbrakePivot, V3(0, 0.045f, 0), V3(0.02f, 0.09f, 0.024f), 0.008f, mChrome); MeshKit.Prim(PrimitiveType.Sphere, handbrakePivot, V3(0, 0.10f, 0), Vector3.one * 0.04f, redSw);

            // 기어 레버와 페달
            leverPivot = Node("GearLever", V3(-0.30f, 1.0f, eye.z + 0.12f), Quaternion.identity);
            Cyl(leverPivot, V3(0, 0.26f, 0), 0.022f, 0.52f, mChrome, Quaternion.identity);
            MeshTools.Box(leverPivot, V3(0, 0.55f, 0), V3(0.058f, 0.078f, 0.058f), 0.028f, mDark);
            MeshTools.Obj("Boot", root, MeshTools.Lathe(new[] { P(0f, 0.11f), P(0.04f, 0.10f), P(0.05f, 0.085f), P(0.08f, 0.08f), P(0.09f, 0.06f), P(0.13f, 0.055f), P(0.15f, 0.02f) }, 24), mDark, V3(-0.30f, 1.005f, eye.z + 0.12f), Quaternion.Euler(0, 0, 90));
            clutchP = Pedal(eye.x - 0.19f, mDark); brakeP = Pedal(eye.x + 0.06f, mDark); gasP = Pedal(eye.x + 0.24f, mDark);

            // 운전석, 뒤 칸막이
            FrontSeat(V3(eye.x, 1.12f, eye.z - 0.24f), 0.50f, mFabric, -1, hw - 0.07f, 2.15f, eye.z - 0.52f); Cyl(root, V3(eye.x, 1.08f, eye.z - 0.24f), 0.30f, 0.18f, mDark, Quaternion.identity);
            float pz = eye.z - 0.80f;
            B(-0.74f, 1.50f, pz, 0.92f, 0.98f, 0.03f, 0.01f, mGrey); B(-0.74f, 2.00f, pz, 0.94f, 0.035f, 0.05f, 0.012f, mDash);
            Tube(0.017f, rail, V3(-0.27f, 1.0f, pz), V3(-0.27f, 2.0f, pz), V3(-0.27f, 2.9f, pz));
            // 승객석
            var seat = MeshKit.Lit(new Color(0.14f, 0.24f, 0.42f), 0.08f); var shell = MeshKit.Lit(new Color(0.50f, 0.52f, 0.54f), 0.3f);
            for (float z = 4.3f; z > -2.0f; z -= 0.95f)
                foreach (float x in new[] { -0.92f, -0.49f, 0.49f, 0.92f }) Seat(V3(x, 1.0f, z), seat, shell);
            for (int i = 0; i < 5; i++) Seat(V3(-0.88f + i * 0.44f, 1.06f, rear + 0.62f), seat, shell);
        }

        void Seat(Vector3 p, Material m, Material shell)
        {
            MeshTools.Box(root, p + V3(0, 0.39f, 0.01f), V3(0.41f, 0.08f, 0.40f), 0.035f, m, Quaternion.Euler(-4f, 0, 0));
            MeshTools.Box(root, p + V3(0, 0.345f, 0), V3(0.42f, 0.05f, 0.42f), 0.02f, shell);
            MeshTools.Box(root, p + V3(0, 0.70f, -0.215f), V3(0.39f, 0.60f, 0.06f), 0.028f, m, Quaternion.Euler(-9f, 0, 0));
            MeshTools.Box(root, p + V3(0, 0.69f, -0.25f), V3(0.42f, 0.62f, 0.04f), 0.02f, shell, Quaternion.Euler(-9f, 0, 0));
            Tube(0.011f, MeshKit.Lit(new Color(0.86f, 0.62f, 0.07f), 0.5f), p + V3(-0.15f, 0.96f, -0.30f), p + V3(-0.12f, 1.04f, -0.315f), p + V3(0.12f, 1.04f, -0.315f), p + V3(0.15f, 0.96f, -0.30f));
            MeshTools.Box(root, p + V3(0, 0.16f, -0.02f), V3(0.05f, 0.34f, 0.26f), 0.015f, mDark);
        }

        Transform Pedal(float x, Material m)
        {
            var t = Node("Pedal", V3(x, 1.02f, front - 0.50f), Quaternion.identity);
            MeshTools.Box(t, V3(0, 0.09f, 0), V3(0.08f, 0.15f, 0.018f), 0.006f, m, Quaternion.Euler(35f, 0, 0));
            for (int i = 0; i < 3; i++) MeshTools.Box(t, V3(0, 0.055f + i * 0.033f, -0.034f + i * 0.023f), V3(0.07f, 0.006f, 0.008f), 0.002f, mGrey, Quaternion.Euler(35f, 0, 0));
            return t;
        }

        // ───────────────────── 트럭·승용차 실내 ─────────────────────
        void BuildSmallInterior(bool truck, float cabinRear)
        {
            CabinMats();
            Vector3 eye = DriverEye(s);
            float floorY = truck ? 0.68f : 0.34f, dashY = truck ? 1.08f : 0.70f, dashZ = truck ? front - 0.36f : front - 1.48f, roofY = s.Height - 0.05f;
            float cabZ0 = cabinRear + 0.04f, cabZ1 = dashZ + 0.24f, inX = hw - 0.055f;
            var carpet = MeshKit.Lit(new Color(0.10f, 0.102f, 0.108f), 0.02f);

            // 바닥, 발판, 앞쪽 격벽
            B(0, floorY, (cabZ0 + cabZ1) * 0.5f, inX * 2f, 0.05f, cabZ1 - cabZ0, 0.01f, carpet);
            B(0, floorY + 0.14f, dashZ + 0.17f, inX * 2f, 0.40f, 0.05f, 0.01f, carpet, 32, 0, 0);
            foreach (int sd in new[] { -1, 1 }) B(sd * 0.36f, floorY + 0.03f, dashZ - 0.24f, 0.44f, 0.012f, 0.42f, 0.005f, mDark);
            if (truck) B(0, roofY - 0.01f, (cabZ0 + front - 0.47f) * 0.5f, 1.44f, 0.03f, front - 0.47f - cabZ0, 0.012f, mLight);

            // 문 안쪽
            foreach (int sd in new[] { -1, 1 })
            {
                if (truck) DoorCard(sd, hw - 0.045f, truckRear + 0.10f, front - 0.42f, floorY, 1.10f, true);
                else { DoorCard(sd, hw - 0.115f, 1.06f, 2.02f, floorY - 0.02f, 0.885f, false); DoorCard(sd, hw - 0.115f, 0.05f, 0.98f, floorY - 0.02f, 0.905f, true); }
            }

            // 대시보드
            float dw = truck ? hw * 1.86f : hw * 1.74f;
            B(0, dashY - 0.02f, dashZ + 0.02f, dw, 0.30f, 0.34f, 0.08f, mDash);
            B(0, dashY + 0.115f, dashZ + 0.02f, dw * 0.99f, 0.07f, 0.36f, 0.03f, mDark);
            B(eye.x, dashY + 0.15f, dashZ - 0.02f, 0.50f, 0.18f, 0.28f, 0.07f, mDash, -8, 0, 0);
            if (!truck) B(0, 0.895f, 2.09f, 1.34f, 0.05f, 0.42f, 0.02f, mDark, 9, 0, 0); else B(0, 1.135f, front - 0.22f, 1.5f, 0.04f, 0.22f, 0.015f, mDark);
            SmallCluster(V3(eye.x, dashY + 0.15f, dashZ - 0.155f), Quaternion.Euler(14f, 0, 0), mDark);
            // 조수석 쪽: 수납함과 은색 장식선
            float face = dashZ - 0.152f;
            B(0.46f, dashY - 0.06f, face, 0.46f, 0.17f, 0.014f, 0.006f, mDash); B(0.46f, dashY + 0.045f, face - 0.003f, 0.54f, 0.014f, 0.014f, 0.004f, mSilver); B(0.46f, dashY - 0.02f, face - 0.012f, 0.09f, 0.016f, 0.014f, 0.005f, mDark);
            // 센터페시아: 송풍구, 오디오, 비상등, 공조 손잡이
            var cs = Node("CenterStack", V3(0f, dashY - 0.03f, dashZ - 0.165f), Quaternion.Euler(8f, 0, 0));
            MeshTools.Box(cs, V3(0, -0.02f, 0.02f), V3(0.27f, 0.36f, 0.05f), 0.02f, mSilver);
            MeshTools.Box(cs, V3(0, -0.02f, 0.013f), V3(0.235f, 0.33f, 0.05f), 0.015f, mDash);
            foreach (int k in new[] { -1, 1 }) Vent(cs, V3(k * 0.058f, 0.105f, -0.014f), 0.105f, 0.06f);
            MeshTools.Box(cs, V3(0, 0.028f, -0.014f), V3(0.21f, 0.062f, 0.012f), 0.004f, mDark);
            MeshTools.Box(cs, V3(0, 0.037f, -0.0205f), V3(0.10f, 0.022f, 0.002f), 0.0005f, MeshKit.Unlit(new Color(0.16f, 0.34f, 0.42f)));
            foreach (int k in new[] { -1, 1 }) Cyl(cs, V3(k * 0.085f, 0.028f, -0.024f), 0.026f, 0.018f, mDash, Quaternion.Euler(90, 0, 0));
            MeshTools.Box(cs, V3(0, -0.03f, -0.015f), V3(0.034f, 0.022f, 0.01f), 0.003f, MeshKit.Lit(new Color(0.75f, 0.07f, 0.05f), 0.4f)); // 비상등
            for (int i = -1; i <= 1; i++)
            {
                Cyl(cs, V3(i * 0.07f, -0.085f, -0.02f), 0.048f, 0.022f, mDark, Quaternion.Euler(90, 0, 0));
                MeshTools.Box(cs, V3(i * 0.07f, -0.085f, -0.033f), V3(0.006f, 0.04f, 0.008f), 0.002f, mSilver);
            }
            foreach (int sd in new[] { -1, 1 }) Vent(root, V3(sd * (dw * 0.5f - 0.095f), dashY + 0.055f, face), 0.115f, 0.065f); // 양끝 송풍구
            if (truck) ScoreUnit(V3(-0.015f, 1.365f, dashZ + 0.03f), 25f, 0.235f, 1.225f);
            else ScoreUnit(V3(0.05f, 0.975f, dashZ - 0.08f), 20f, 0.235f, 0.845f);

            // 햇빛 가리개, 룸미러, 실내등, 조수석 위 손잡이
            foreach (int sd in new[] { -1, 1 })
                if (truck) B(sd * 0.40f, roofY - 0.055f, front - 0.58f, 0.46f, 0.018f, 0.15f, 0.008f, mLight, 14, 0, 0);
                else B(sd * 0.30f, 1.372f, 1.40f, 0.36f, 0.016f, 0.13f, 0.007f, mLight, 13, 0, 0);
            if (truck) { RoomMirrorFov = 18f; RoomMirror(V3(0.02f, roofY - 0.175f, front - 0.50f), 0.22f, 0.065f, 0.09f); }
            else { RoomMirrorFov = 17f; RoomMirror(V3(0.01f, 1.285f, 1.56f), 0.24f, 0.07f, 0.055f); }
            B(0, truck ? roofY - 0.03f : 1.397f, truck ? eye.z - 0.05f : 1.12f, 0.12f, 0.018f, 0.07f, 0.006f, MeshKit.Lit(new Color(0.85f, 0.85f, 0.80f), 0.6f));
            float gx = truck ? 0.66f : 0.50f, gy = truck ? roofY - 0.08f : 1.30f, gz = truck ? eye.z + 0.02f : 1.15f;
            Tube(0.011f, mLight, V3(gx + 0.04f, gy + 0.03f, gz - 0.11f), V3(gx, gy, gz - 0.08f), V3(gx, gy - 0.008f, gz), V3(gx, gy, gz + 0.08f), V3(gx + 0.04f, gy + 0.03f, gz + 0.11f));

            // 핸들과 레버
            var mount = Node("SteeringWheelMount", V3(eye.x, dashY + 0.17f, dashZ - 0.25f), Quaternion.Euler(truck ? -28f : -21f, 0f, 0f));
            Wheel(mount, truck ? 0.19f : 0.175f, 0.115f, truck ? new[] { 80f, -80f, 180f } : new[] { 78f, -78f, 155f, -155f }, truck ? mDark : mSilver);
            Cyl(mount, V3(0, -0.15f, 0), 0.075f, 0.26f, mDash, Quaternion.identity);
            foreach (int k in new[] { -1, 1 })
            {
                MeshTools.Box(mount, V3(k * 0.12f, -0.065f, 0.01f), V3(0.15f, 0.016f, 0.017f), 0.007f, mDark, Quaternion.Euler(0, 0, k * -10f));
                MeshTools.Box(mount, V3(k * 0.185f, -0.077f, 0.01f), V3(0.03f, 0.022f, 0.023f), 0.009f, mGrey, Quaternion.Euler(0, 0, k * -10f));
            }

            // 센터콘솔: 변속 레버, 주차브레이크, 컵 받침
            float consoleY = floorY + (truck ? 0.12f : 0.18f), consoleZ = eye.z + (truck ? 0.18f : 0.34f);
            B(0f, consoleY - 0.05f, consoleZ - 0.16f, 0.22f, 0.20f, 0.86f, 0.035f, mDash); B(0f, consoleY + 0.046f, consoleZ, 0.15f, 0.014f, 0.19f, 0.006f, mSilver); B(0f, consoleY + 0.052f, consoleZ, 0.125f, 0.010f, 0.165f, 0.004f, mDark);
            foreach (int k in new[] { -1, 1 }) Cyl(root, V3(k * 0.045f, consoleY + 0.05f, consoleZ - 0.45f), 0.078f, 0.012f, mDark, Quaternion.identity);
            leverPivot = Node("GearLever", V3(-0.01f, consoleY + 0.04f, consoleZ), Quaternion.identity);
            Cyl(leverPivot, V3(0, 0.12f, 0), 0.018f, 0.24f, mChrome, Quaternion.identity);
            MeshTools.Obj("Boot", root, MeshTools.Lathe(new[] { P(0f, 0.058f), P(0.03f, 0.05f), P(0.035f, 0.04f), P(0.06f, 0.036f), P(0.065f, 0.026f), P(0.09f, 0.012f) }, 20), mDark, V3(-0.01f, consoleY + 0.05f, consoleZ), Quaternion.Euler(0, 0, 90));
            if (s.AutoTransmission)
            {
                MeshTools.Box(leverPivot, V3(0, 0.23f, 0), V3(0.048f, 0.085f, 0.055f), 0.022f, mDark); MeshTools.Box(leverPivot, V3(-0.024f, 0.24f, 0.006f), V3(0.008f, 0.022f, 0.02f), 0.003f, mSilver);
                string[] pr = { "P", "R", "N", "D" };
                for (int i = 0; i < 4; i++) MeshKit.Text(root, pr[i], root.TransformPoint(V3(-0.052f, consoleY + 0.0585f, consoleZ + 0.055f - i * 0.036f)), root.rotation * Quaternion.Euler(90f, 0f, 0f), 0.026f, new Color(0.92f, 0.92f, 0.92f));
            }
            else MeshTools.Box(leverPivot, V3(0, 0.245f, 0), V3(0.046f, 0.062f, 0.046f), 0.0225f, mDark);
            handbrakePivot = Node("Handbrake", V3(0.06f, consoleY + 0.05f, consoleZ - 0.40f), Quaternion.identity);
            MeshTools.Box(handbrakePivot, V3(0, 0.02f, 0.12f), V3(0.028f, 0.032f, 0.24f), 0.012f, mDark); MeshTools.Box(handbrakePivot, V3(0, 0.02f, 0.245f), V3(0.014f, 0.014f, 0.02f), 0.006f, mChrome);

            // 페달: 자동은 넓은 브레이크 + 가속, 수동은 세 개
            float pedY = floorY + 0.08f, pedZ = dashZ - 0.08f;
            if (s.AutoTransmission) { clutchP = null; brakeP = SmallPedal(eye.x - 0.02f, pedY, pedZ, 0.12f); gasP = SmallPedal(eye.x + 0.14f, pedY, pedZ, 0.06f); }
            else { clutchP = SmallPedal(eye.x - 0.14f, pedY, pedZ, 0.065f); brakeP = SmallPedal(eye.x, pedY, pedZ, 0.065f); gasP = SmallPedal(eye.x + 0.14f, pedY, pedZ, 0.058f); }

            // 좌석
            float seatY = floorY + (truck ? 0.04f : 0f), bx = truck ? hw - 0.10f : 0.62f, by = truck ? 1.62f : 1.18f, bz = truck ? truckRear + 0.14f : 0.98f;
            foreach (int sd in new[] { -1, 1 }) FrontSeat(V3(-sd * eye.x, seatY, eye.z - 0.165f), truck ? 0.52f : 0.50f, mFabric, sd, bx, by, bz);
            if (!truck)
            {
                B(0, floorY + 0.20f, 0.42f, 1.24f, 0.22f, 0.46f, 0.06f, mFabric); B(0, floorY + 0.50f, 0.16f, 1.20f, 0.52f, 0.13f, 0.05f, mFabric, -16, 0, 0);
                foreach (float x in new[] { -0.38f, 0.38f }) B(x, 1.10f, 0.03f, 0.24f, 0.13f, 0.08f, 0.035f, mFabric, -16, 0, 0);
                B(0, 0.985f, -0.20f, 1.22f, 0.03f, 0.46f, 0.01f, mDark); // 뒷유리 아래 선반
            }
            else B(0, 1.02f, truckRear + 0.05f, 1.5f, 0.56f, 0.04f, 0.015f, mDash);
        }

        Transform SmallPedal(float x, float y, float z, float w)
        {
            var t = Node("Pedal", V3(x, y, z), Quaternion.identity);
            MeshTools.Box(t, V3(0, 0.06f, 0), V3(w, 0.10f, 0.016f), 0.005f, mDark, Quaternion.Euler(32f, 0, 0));
            for (int i = 0; i < 3; i++) MeshTools.Box(t, V3(0, 0.035f + i * 0.024f, -0.026f + i * 0.015f), V3(w * 0.85f, 0.005f, 0.006f), 0.0015f, mGrey, Quaternion.Euler(32f, 0, 0));
            return t;
        }

        // ───────────────────── 사이드미러 ─────────────────────
        void Mirrors()
        {
            var m = TrimBlackMat;
            foreach (int sd in new[] { -1, 1 })
            {
                // 앞 모서리 기둥 위쪽에서 앞으로 휘어 나온 팔 + 아래 받침대. 거울 통 뒤에 단단히 물린다.
                Vector3 c = V3(sd * (hw + 0.27f), 2.18f, front + 0.10f); Quaternion q = Quaternion.Euler(0, sd * 14f, 0);
                MirrorUnit(sd, c - q * V3(0, 0, 0.05f), q, 0.28f, 0.62f, 0.11f, MeshKit.Lit(new Color(0.04f, 0.04f, 0.045f), 0.45f));
                float x = hw, bz = front + 0.13f;
                Tube(0.019f, m, V3(sd * (x - 0.16f), 2.74f, front - 0.33f), V3(sd * (x - 0.02f), 2.80f, front - 0.16f), V3(sd * (x + 0.16f), 2.78f, front + 0.06f), V3(sd * (x + 0.25f), 2.66f, bz), V3(sd * (x + 0.27f), 2.48f, bz + 0.01f), V3(sd * (x + 0.27f), 2.30f, bz));
                Tube(0.013f, m, V3(sd * (x - 0.01f), 1.84f, front - 0.47f), V3(sd * (x + 0.09f), 1.87f, front - 0.30f), V3(sd * (x + 0.22f), 1.95f, bz - 0.12f), V3(sd * (x + 0.27f), 2.06f, bz));
                B(sd * (x - 0.145f), 2.735f, front - 0.325f, 0.10f, 0.13f, 0.06f, 0.02f, m, -7, sd * 42f, 0);
                B(sd * (x - 0.005f), 1.84f, front - 0.47f, 0.06f, 0.12f, 0.09f, 0.018f, m);
                B(sd * (x + 0.27f), 2.32f, bz - 0.01f, 0.07f, 0.10f, 0.06f, 0.02f, m);
                B(sd * (x + 0.27f), 2.05f, bz - 0.01f, 0.06f, 0.07f, 0.06f, 0.018f, m);
            }
            RoundMirrors();
        }

        // ── 버스의 둥근 볼록거울 ──
        // 0·1 = 좌우 사이드미러 아래(앞바퀴와 옆구리), 2 = 앞유리 오른쪽 위(앞범퍼 바로 앞)
        public readonly Material[] RoundMats = new Material[3];
        public Vector3 RoundPos(int i) { return i == 2 ? V3(hw - 0.42f, 2.50f, front + 0.46f) : V3((i == 0 ? -1 : 1) * (hw + 0.27f), 1.735f, front + 0.07f); }
        public static Quaternion RoundLook(int i) { return Quaternion.LookRotation(i == 2 ? new Vector3(-0.40f, -1f, -0.46f) : new Vector3(i == 0 ? -0.16f : 0.16f, -0.62f, -1f)); }
        public const float RoundFov = 104f;

        void RoundMirrors()
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 c = RoundPos(i); float r = i == 2 ? 0.145f : 0.12f, sd = i == 0 ? -1 : 1; Quaternion q = i == 2 ? Quaternion.Euler(14f, 30f, 0) : Quaternion.Euler(7f, sd * 14f, 0);
                var prof = new Vector2[11]; // 뒤쪽이 볼록한 얕은 사발
                for (int k = 0; k <= 10; k++) { float a = k / 10f * Mathf.PI * 0.5f; prof[k] = new Vector2(0.055f * Mathf.Cos(a), r * Mathf.Sin(a)); }
                MeshTools.Obj("RoundShell", root, MeshTools.Lathe(prof, 40), TrimBlackMat, c, q * Quaternion.Euler(0, -90f, 0));
                MeshTools.Obj("RoundRim", root, MeshTools.Torus(r - 0.004f, 0.008f), TrimBlackMat, c, q * Quaternion.Euler(90f, 0, 0));
                var m = new Mesh { name = "Round" }; const int n = 48; var v = new Vector3[n + 2]; var u = new Vector2[n + 2]; var t = new int[n * 3]; float g = r - 0.006f;
                v[0] = V3(0, 0, -0.022f); u[0] = new Vector2(0.5f, 0.5f);
                for (int k = 0; k <= n; k++) { float a = k * Mathf.PI * 2f / n; v[k + 1] = V3(Mathf.Cos(a) * g, Mathf.Sin(a) * g, -0.004f); u[k + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.49f, 0.5f + Mathf.Sin(a) * 0.49f); }
                for (int k = 0; k < n; k++) { t[k * 3] = 0; t[k * 3 + 1] = k + 2; t[k * 3 + 2] = k + 1; }
                m.vertices = v; m.uv = u; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
                RoundMats[i] = new Material(Resources.Load<Shader>("BusConvex")); RoundMats[i].SetFloat("_Half", RoundFov * 0.5f * Mathf.Deg2Rad);
                MeshTools.Obj("RoundGlass", root, m, RoundMats[i], c, q);
                Vector3 back = c + q * V3(0, 0, 0.05f);
                if (i < 2) { Tube(0.012f, TrimBlackMat, back, back + V3(0, 0.07f, 0.035f), V3(sd * (hw + 0.27f), 1.93f, front + 0.135f), V3(sd * (hw + 0.27f), 2.06f, front + 0.13f)); continue; }
                Tube(0.017f, TrimBlackMat, V3(hw - 0.30f, 2.84f, front - 0.24f), V3(hw - 0.33f, 2.92f, front + 0.02f), V3(hw - 0.38f, 2.90f, front + 0.34f), V3(hw - 0.42f, 2.74f, front + 0.53f), back);
                B(hw - 0.30f, 2.83f, front - 0.235f, 0.11f, 0.12f, 0.07f, 0.02f, TrimBlackMat, -7, 18f, 0);
            }
        }

        void BuildSmallMirrors(bool truck)
        {
            var blk = TrimBlackMat; var yel = MeshKit.Lit(ExamYellow, 0.78f);
            foreach (int sd in new[] { -1, 1 })
            {
                Quaternion q = Quaternion.Euler(0, sd * 14f, 0);
                if (truck)
                {
                    // 앞문 앞 모서리의 받침에 물린 위아래 두 팔
                    foreach (float y in new[] { 1.27f, 1.53f })
                    {
                        float bx = hw - TruckSideInset(y), bz = front - 0.40f - (y - 1.27f) * 0.34f;
                        B(sd * (bx + 0.002f), y, bz, 0.035f, 0.075f, 0.085f, 0.015f, blk);
                        Tube(0.0115f, blk, V3(sd * (bx - 0.01f), y, bz), V3(sd * (bx + 0.05f), y, bz + 0.015f), V3(sd * (hw + 0.13f), Mathf.Lerp(y, 1.40f, 0.25f), front - 0.255f), V3(sd * (hw + 0.185f), Mathf.Lerp(y, 1.40f, 0.35f), front - 0.245f));
                    }
                    MirrorUnit(sd, V3(sd * (hw + 0.185f), 1.40f, front - 0.30f), q, 0.19f, 0.34f, 0.075f, blk);
                }
                else
                {
                    // 앞문 유리 앞 모서리의 검은 받침에서 나온 목 + 차체색 통
                    B(sd * (hw - 0.085f), 0.925f, front - 1.35f, 0.05f, 0.085f, 0.15f, 0.022f, blk, 0, 0, sd * 12f);
                    B(sd * hw, 0.940f, front - 1.335f, 0.19f, 0.045f, 0.085f, 0.02f, yel, 0, 0, sd * 14f);
                    MirrorUnit(sd, V3(sd * (hw + 0.125f), 0.995f, front - 1.37f), q, 0.235f, 0.145f, 0.105f, yel);
                }
            }
        }

        // ───────────────────── 부품 합치기 ─────────────────────
        /// <summary>움직이거나 색이 바뀌는 것만 남기고 같은 재질끼리 한 덩어리로 합친다(그리기 횟수 절감).</summary>
        void MergeStatic()
        {
            var keep = new HashSet<Transform>();
            Action<Component> k = c => { if (c != null) keep.Add(c.transform); };
            foreach (var t in steerPivots) k(t); foreach (var t in spinners) k(t); foreach (var t in wiperPivots) k(t);
            k(steeringWheel); k(speedNeedle); k(rpmNeedle); k(airNeedle); k(leverPivot); k(handbrakePivot); k(clutchP); k(brakeP); k(gasP); k(okLamp);
            if (Terminal != null) k(Terminal.Screen);
            foreach (var l in new[] { leftLamps, rightLamps, brakeLamps, reverseLamps, headLamps, highLamps }) foreach (var r in l) k(r);
            foreach (var r in AlarmLamps) k(r); foreach (var t in telltales) k(t.R);
            MeshTools.Merge(root, t => keep.Contains(t) || t.GetComponent<TextMesh>() != null);
        }
    }
}
