using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 1종 보통 트럭·2종 보통 승용차의 공통 부품: 바퀴·운전석 실내·거울·표지. 차체 겉모습은 VehicleBodySmall.cs.
    /// </summary>
    public partial class BusVisual
    {
        static readonly Color ExamYellow = new Color(0.95f, 0.72f, 0.10f);
        static readonly Color ExamDark = new Color(0.11f, 0.12f, 0.13f);
        static readonly Color TrimBlack = new Color(0.035f, 0.037f, 0.04f);

        // ═══════════════════════ 공통 부품 (바퀴·실내·미러·표지) ═══════════════════════
        Material TrimBlackMat { get { return MeshKit.Lit(TrimBlack, 0.45f); } }

        void SmallArchTrim(int sd, float wz, float r)
        {
            var q = new Surf();
            for (int k = 0; k <= 20; k++)
            {
                float a = Mathf.Lerp(Mathf.PI + 0.15f, -0.15f, k / 20f), c = Mathf.Cos(a), n = Mathf.Sin(a);
                float w = hw - 0.008f;
                q.Add(new Vector3(sd * (w + 0.012f), s.TireRadius + n * (r + 0.025f), wz + c * (r + 0.025f)), new Vector3(sd, 0, 0), Vector2.zero);
                q.Add(new Vector3(sd * (w + 0.012f), s.TireRadius + n * (r - 0.012f), wz + c * (r - 0.012f)), new Vector3(sd, 0, 0), Vector2.zero);
            }
            for (int k = 0; k < 20; k++) q.Quad(k * 2, k * 2 + 1, k * 2 + 3, k * 2 + 2);
            // 바퀴집 안쪽(차체 속이 비어 보이지 않게)
            int b0 = q.V.Count;
            for (int k = 0; k <= 20; k++)
            {
                float a = Mathf.Lerp(Mathf.PI + 0.15f, -0.15f, k / 20f), c = Mathf.Cos(a), n = Mathf.Sin(a);
                for (int e = 0; e < 2; e++) q.Add(new Vector3(sd * (hw - 0.02f - e * 0.32f), s.TireRadius + n * r, wz + c * r), new Vector3(0, -n, -c), Vector2.zero);
            }
            for (int k = 0; k < 20; k++) q.Quad(b0 + k * 2, b0 + k * 2 + 1, b0 + k * 2 + 3, b0 + k * 2 + 2);
            MeshTools.Obj("SmallArch", root, q.ToMesh(), TrimBlackMat, Vector3.zero, Quaternion.identity);
        }

        void RoofCapSign(Vector3 pos, string txt)
        {
            MeshTools.Box(root, pos, new Vector3(0.62f, 0.15f, 0.24f), 0.05f, MeshKit.Lit( new Color(1f, 0.82f, 0.15f), 0.6f));
            MeshTools.Box(root, pos - new Vector3(0, 0.075f, 0), new Vector3(0.68f, 0.025f, 0.28f), 0.01f, TrimBlackMat);
            Label(txt, pos + new Vector3(0, 0.005f, 0.125f), Vector3.forward, 0.075f, ExamDark);
            Label(txt, pos + new Vector3(0, 0.005f, -0.125f), Vector3.back, 0.075f, ExamDark);
        }

        void Plate(Vector3 pos, Vector3 outward, string txt)
        {
            Quaternion q = Quaternion.LookRotation(outward, Vector3.up);
            MeshTools.Box(root, pos, new Vector3(0.42f, 0.13f, 0.018f), 0.006f, MeshKit.Lit(new Color(0.94f, 0.95f, 0.94f), 0.4f), q);
            MeshTools.Box(root, pos - outward * 0.004f, new Vector3(0.44f, 0.15f, 0.014f), 0.006f, TrimBlackMat, q);
            Label(txt, pos + outward * 0.012f, outward, 0.078f, new Color(0.08f, 0.10f, 0.12f));
        }

        void SmallWheels(bool truckDualRear)
        {
            var tire = MeshKit.Lit(new Color(0.045f, 0.045f, 0.05f), 0.14f);
            var rim = MeshKit.Lit(new Color(0.72f, 0.74f, 0.76f), 0.70f);
            var hub = MeshKit.Lit(new Color(0.24f, 0.25f, 0.27f), 0.5f);
            for (int i = 0; i < 4; i++)
            {
                bool isFront = i < 2;
                float sd = i % 2 == 0 ? -1f : 1f;
                float w = (isFront ? s.FrontTireHalf : s.RearTireHalf) * 2f, h = w * 0.5f, R = s.TireRadius;
                float rimR = R * 0.60f;
                var pivot = new GameObject("WheelPivot" + i).transform;
                pivot.SetParent(root, false);
                pivot.localPosition = new Vector3(sd * (isFront ? s.FrontTrack : s.RearTrack) * 0.5f, R, isFront ? s.Wheelbase : 0f);
                var spin = new GameObject("Spin").transform; spin.SetParent(pivot, false);
                var outer = new GameObject("Outer").transform; outer.SetParent(spin, false);
                outer.localRotation = Quaternion.Euler(0, sd < 0 ? 180f : 0f, 0);

                Vector2[] tp = { P(-h, rimR - 0.01f), P(-h, R - 0.045f), P(-h + 0.025f, R - 0.008f), P(-h + 0.05f, R),
                                 P(h - 0.05f, R), P(h - 0.025f, R - 0.008f), P(h, R - 0.045f), P(h - 0.01f, rimR) };
                MeshTools.Obj("Tire", outer, MeshTools.Lathe(tp, 36), tire, Vector3.zero, Quaternion.identity);

                bool deepDish = truckDualRear && !isFront;
                Vector2[] rp = deepDish
                    ? new[] { P(h - 0.01f, rimR), P(h - 0.09f, rimR - 0.02f), P(h - 0.10f, rimR * 0.45f), P(h - 0.03f, rimR * 0.35f), P(h - 0.03f, 0.001f) }
                    : new[] { P(h - 0.01f, rimR), P(h - 0.025f, rimR - 0.02f), P(h - 0.015f, rimR * 0.55f), P(h + 0.008f, rimR * 0.25f), P(h + 0.008f, 0.001f) };
                MeshTools.Obj("Rim", outer, MeshTools.Lathe(rp, 32), rim, Vector3.zero, Quaternion.identity);

                int spokes = s.Style == VehicleStyle.Sedan ? 5 : 6;
                for (int k = 0; k < spokes; k++)
                {
                    float a = k * 360f / spokes;
                    if (s.Style == VehicleStyle.Sedan)
                        MeshTools.Box(outer, Quaternion.Euler(a, 0, 0) * new Vector3(h - 0.005f, rimR * 0.50f, 0f),
                            new Vector3(0.016f, rimR * 0.72f, 0.036f), 0.006f, rim, Quaternion.Euler(a, 0, 0));
                    else
                        MeshKit.Prim(PrimitiveType.Cylinder, outer, Quaternion.Euler(a, 0, 0) * new Vector3(deepDish ? h - 0.08f : h, rimR * 0.48f, 0f),
                            new Vector3(0.022f, 0.012f, 0.022f), hub, Quaternion.Euler(0, 0, 90));
                }
                if (isFront) steerPivots[i] = pivot;
                spinners[i] = spin;
            }
        }

        void BuildSmallInterior(bool truck, float cabinRear)
        {
            var dash = MeshKit.Lit(new Color(0.11f, 0.115f, 0.125f), 0.28f);
            var dark = MeshKit.Lit(new Color(0.05f, 0.052f, 0.058f), 0.38f);
            var fabric = MeshKit.Lit(new Color(0.17f, 0.19f, 0.22f), 0.12f);
            var headliner = MeshKit.Lit(new Color(0.62f, 0.63f, 0.62f), 0.12f);
            Vector3 eye = DriverEye(s);
            float floorY = truck ? 0.68f : 0.34f;
            float dashY = truck ? 1.08f : 0.70f;
            float dashZ = truck ? front - 0.36f : front - 1.48f;
            float roofY = s.Height - 0.05f;

            // 실내 바닥·천장·A필러·도어 내장 트림
            float cabZ0 = cabinRear + 0.06f, cabZ1 = dashZ + 0.18f, headEnd = truck ? dashZ - 0.35f : 1.36f;
            MeshTools.Box(root, new Vector3(0, floorY, (cabZ0 + cabZ1) * 0.5f), new Vector3(hw * 1.84f, 0.05f, cabZ1 - cabZ0), 0.01f, dark);
            MeshTools.Box(root, new Vector3(0, truck ? roofY - 0.01f : roofY - 0.05f, (cabZ0 + headEnd) * 0.5f), new Vector3(truck ? 1.28f : 1.0f, 0.03f, headEnd - cabZ0), 0.012f, headliner);
            foreach (int sd in new[] { -1, 1 })
            {
                float trimW = hw - (truck ? 0.06f : 0.10f);
                MeshTools.Box(root, new Vector3(sd * trimW, floorY + 0.28f, (cabZ0 + cabZ1) * 0.5f), new Vector3(0.06f, 0.52f, cabZ1 - cabZ0), 0.02f, dash);
                // A필러
                Vector3 ap0 = truck ? new Vector3(sd * 0.79f, 1.12f, front - 0.22f) : new Vector3(sd * 0.69f, 0.90f, 2.13f);
                Vector3 ap1 = truck ? new Vector3(sd * 0.68f, roofY - 0.04f, front - 0.52f) : new Vector3(sd * 0.525f, 1.345f, 1.45f);
                MeshTools.Box(root, (ap0 + ap1) * 0.5f, new Vector3(0.055f, 0.055f, (ap1 - ap0).magnitude), 0.018f, dash, Quaternion.LookRotation(ap1 - ap0));
            }
            // 실내 룸미러
            MeshTools.Box(root, new Vector3(0f, truck ? roofY - 0.11f : roofY - 0.13f, dashZ - (truck ? 0.34f : 0.42f)), new Vector3(0.22f, 0.065f, 0.03f), 0.012f, dark);

            // 대시보드 & 계기판 바이저 & 센터페시아
            MeshTools.Box(root, new Vector3(0, dashY, dashZ), new Vector3(hw * 1.80f, 0.30f, 0.38f), 0.09f, dash);
            MeshTools.Box(root, new Vector3(eye.x, dashY + 0.15f, dashZ - 0.02f), new Vector3(0.52f, 0.18f, 0.28f), 0.07f, dash, Quaternion.Euler(-8f, 0, 0));
            // 대시보드 윗면을 앞유리 아래까지 잇는다(틈으로 바닥이 비치지 않게)
            if (!truck) MeshTools.Box(root, new Vector3(0, 0.914f, 2.09f), new Vector3(1.32f, 0.05f, 0.40f), 0.02f, dash, Quaternion.Euler(-17f, 0, 0));
            SmallCluster(new Vector3(eye.x, dashY + 0.15f, dashZ - 0.155f), Quaternion.Euler(14f, 0, 0), dark);

            // 센터 채점 단말기 & 적·녹 경광등 (운전자 시야 오른쪽 위 대시보드)
            float tx = 0.06f, ty = dashY + 0.23f, tz = dashZ - 0.10f;
            MeshTools.Box(root, new Vector3(tx, ty, tz), new Vector3(0.22f, 0.15f, 0.03f), 0.012f, dark, Quaternion.Euler(6f, 18f, 0));
            MeshTools.Box(root, new Vector3(tx - 0.005f, ty, tz - 0.017f), new Vector3(0.185f, 0.115f, 0.004f), 0.002f,
                MeshKit.Unlit(new Color(0.11f, 0.25f, 0.35f)), Quaternion.Euler(6f, 18f, 0));
            okLamp = MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(tx + 0.17f, ty - 0.03f, tz + 0.01f), new Vector3(0.06f, 0.03f, 0.06f), greenOn).GetComponent<Renderer>();
            AlarmLamps = new[] { MeshKit.Prim(PrimitiveType.Cylinder, root, new Vector3(tx + 0.17f, ty + 0.035f, tz + 0.01f), new Vector3(0.06f, 0.03f, 0.06f), redOff).GetComponent<Renderer>() };

            // 스티어링 휠 + 좌(깜빡이/전조등)·우(와이퍼) 컬럼 레버 스톡
            var mount = new GameObject("SteeringWheelMount").transform; mount.SetParent(root, false);
            mount.localPosition = new Vector3(eye.x, dashY + 0.17f, dashZ - 0.25f);
            mount.localRotation = Quaternion.Euler(truck ? -28f : -21f, 0f, 0f);
            steeringWheel = new GameObject("SteeringWheel").transform; steeringWheel.SetParent(mount, false);
            float swR = truck ? 0.19f : 0.175f;
            MeshTools.Obj("Rim", steeringWheel, MeshTools.Torus(swR, 0.015f), dark, Vector3.zero, Quaternion.identity);
            MeshTools.Box(steeringWheel, new Vector3(0, -0.02f, 0), new Vector3(0.11f, 0.045f, 0.10f), 0.022f, dark);
            foreach (float a in new[] { 90f, -90f, 180f })
                MeshTools.Box(steeringWheel, Quaternion.Euler(0, a, 0) * new Vector3(0, -0.01f, swR * 0.55f), new Vector3(0.026f, 0.012f, swR * 0.8f), 0.005f, dark, Quaternion.Euler(-6f, a, 0));
            MeshTools.Box(steeringWheel, new Vector3(0, 0.013f, swR), new Vector3(0.035f, 0.005f, 0.018f), 0.002f, MeshKit.Unlit(new Color(0.95f, 0.65f, 0.1f)));
            MeshKit.Prim(PrimitiveType.Cylinder, mount, new Vector3(0, -0.15f, 0), new Vector3(0.055f, 0.14f, 0.055f), dark);
            // 좌·우 다기능 스위치 레버(전조등·깜빡이 / 와이퍼)
            MeshTools.Box(mount, new Vector3(-0.11f, -0.06f, 0f), new Vector3(0.14f, 0.016f, 0.016f), 0.006f, dark, Quaternion.Euler(0, 0, 12f));
            MeshTools.Box(mount, new Vector3(0.11f, -0.06f, 0f), new Vector3(0.14f, 0.016f, 0.016f), 0.006f, dark, Quaternion.Euler(0, 0, -12f));

            // 센터콘솔 + 변속기 레버(수동 H패턴 / 자동 P-R-N-D 게이트) + 사이드브레이크 레버
            float consoleY = floorY + (truck ? 0.12f : 0.18f);
            float consoleZ = eye.z + (truck ? 0.18f : 0.34f);
            MeshTools.Box(root, new Vector3(0f, consoleY - 0.05f, consoleZ - 0.12f), new Vector3(0.24f, 0.22f, 0.72f), 0.04f, dash);
            leverPivot = new GameObject("GearLever").transform; leverPivot.SetParent(root, false);
            leverPivot.localPosition = new Vector3(-0.02f, consoleY + 0.04f, consoleZ);
            MeshKit.Prim(PrimitiveType.Cylinder, leverPivot, new Vector3(0, 0.12f, 0), new Vector3(0.018f, 0.12f, 0.018f), MeshKit.Lit(new Color(0.65f, 0.66f, 0.68f), 0.8f));
            if (s.AutoTransmission)
            {
                // 자동 T자형 시프트 노브 & P-R-N-D 게이트 표시
                MeshTools.Box(leverPivot, new Vector3(0, 0.24f, 0), new Vector3(0.085f, 0.042f, 0.048f), 0.016f, dark);
                MeshKit.Text(root, "P  R  N  D", root.TransformPoint(new Vector3(-0.08f, consoleY + 0.07f, consoleZ)),
                    root.rotation * Quaternion.Euler(90f, -90f, 0f), 0.026f, new Color(0.9f, 0.9f, 0.9f));
            }
            else
            {
                MeshKit.Prim(PrimitiveType.Sphere, leverPivot, new Vector3(0, 0.25f, 0), Vector3.one * 0.052f, dark);
            }

            // 사이드브레이크(주차브레이크) 레버
            handbrakePivot = new GameObject("Handbrake").transform; handbrakePivot.SetParent(root, false);
            handbrakePivot.localPosition = new Vector3(-0.08f, consoleY + 0.05f, consoleZ - 0.26f);
            MeshTools.Box(handbrakePivot, new Vector3(0, 0.02f, 0.12f), new Vector3(0.028f, 0.032f, 0.24f), 0.012f, dark);

            // 페달: 자동변속기는 클러치 없이 넓은 브레이크 + 가속 2페달, 수동은 3페달
            float pedY = floorY + 0.08f, pedZ = dashZ - 0.08f;
            if (s.AutoTransmission)
            {
                clutchP = null;
                brakeP = SmallPedal(eye.x - 0.02f, pedY, pedZ, 0.12f, dark);
                gasP = SmallPedal(eye.x + 0.14f, pedY, pedZ, 0.06f, dark);
            }
            else
            {
                clutchP = SmallPedal(eye.x - 0.14f, pedY, pedZ, 0.065f, dark);
                brakeP = SmallPedal(eye.x, pedY, pedZ, 0.065f, dark);
                gasP = SmallPedal(eye.x + 0.14f, pedY, pedZ, 0.058f, dark);
            }

            // 시트 (운전석·조수석, 세단은 뒷좌석 포함)
            SmallSeat(new Vector3(eye.x, floorY, eye.z - 0.16f), fabric);
            SmallSeat(new Vector3(-eye.x, floorY, eye.z - 0.16f), fabric);
            if (!truck)
            {
                MeshTools.Box(root, new Vector3(0, floorY + 0.22f, 0.46f), new Vector3(1.10f, 0.18f, 0.40f), 0.05f, fabric);
                MeshTools.Box(root, new Vector3(0, floorY + 0.50f, 0.22f), new Vector3(1.06f, 0.48f, 0.12f), 0.05f, fabric, Quaternion.Euler(-14f, 0, 0));
            }
        }

        Transform SmallPedal(float x, float y, float z, float w, Material m)
        {
            var t = new GameObject("Pedal").transform; t.SetParent(root, false);
            t.localPosition = new Vector3(x, y, z);
            MeshTools.Box(t, new Vector3(0, 0.06f, 0), new Vector3(w, 0.11f, 0.016f), 0.005f, m, Quaternion.Euler(32f, 0, 0));
            return t;
        }

        void SmallSeat(Vector3 p, Material m)
        {
            MeshTools.Box(root, p + new Vector3(0, 0.22f, 0), new Vector3(0.46f, 0.12f, 0.46f), 0.045f, m);
            MeshTools.Box(root, p + new Vector3(0, 0.56f, -0.19f), new Vector3(0.44f, 0.58f, 0.11f), 0.045f, m, Quaternion.Euler(-11f, 0, 0));
            MeshTools.Box(root, p + new Vector3(0, 0.91f, -0.25f), new Vector3(0.22f, 0.16f, 0.09f), 0.035f, m); // 헤드레스트
        }

        void SmallCluster(Vector3 pos, Quaternion rot, Material dark)
        {
            var c = new GameObject("Cluster").transform; c.SetParent(root, false); c.localPosition = pos; c.localRotation = rot;
            MeshTools.Box(c, Vector3.zero, new Vector3(0.44f, 0.15f, 0.02f), 0.01f, dark);
            speedNeedle = Gauge(c, -0.095f, 0.062f, 12);
            rpmNeedle = Gauge(c, 0.055f, 0.062f, 8);
            airNeedle = Gauge(c, 0.165f, 0.038f, 4);
            MeshKit.Text(root, "km/h", c.TransformPoint(new Vector3(-0.095f, -0.033f, -0.015f)), c.rotation, 0.014f, Color.white);
            MeshKit.Text(root, "RPM", c.TransformPoint(new Vector3(0.055f, -0.033f, -0.015f)), c.rotation, 0.014f, Color.white);
            MeshKit.Text(root, "TEMP", c.TransformPoint(new Vector3(0.165f, -0.022f, -0.015f)), c.rotation, 0.011f, Color.white);
        }

        /// <summary>사이드미러 하나: 앞이 둥근 통, 검은 테두리, 그 안쪽에 들어앉은 거울. c = 거울면 가운데, 뒤(-z)를 본다.</summary>
        void MirrorUnit(int sd, Vector3 c, Quaternion q, float w, float h, float depth, Material body)
        {
            const int na = 48, nr = 10;
            System.Func<float, Vector2> rim = a =>
            {
                float x = Mathf.Cos(a), y = Mathf.Sin(a); // 모서리가 둥근 네모(초타원)
                return new Vector2(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.5f) * w * 0.5f, Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), 0.5f) * h * 0.5f);
            };
            var shell = new Surf(); var ring = new Surf(); var glass = new Surf();
            for (int j = 0; j <= nr; j++)
                for (int i = 0; i <= na; i++)
                {
                    float t = j / (float)nr * Mathf.PI * 0.5f, k = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(t)), 0.55f), z = depth * Mathf.Sin(t);
                    Vector2 p = rim(i * 2f * Mathf.PI / na) * k;
                    float ex = p.x / (w * 0.5f), ey = p.y / (h * 0.5f);
                    shell.Add(new Vector3(p.x, p.y, z), new Vector3(ex * ex * ex / w, ey * ey * ey / h, 0.5f * z / (depth * depth) + 0.001f), Vector2.zero);
                }
            for (int j = 0; j < nr; j++) for (int i = 0; i < na; i++) { int a = j * (na + 1) + i; shell.Quad(a, a + 1, a + na + 2, a + na + 1); }
            // 카메라 화면(가로:세로 4:5)을 찌그러뜨리지 않고 거울 모양만큼만 잘라 쓴다
            float asp = w / h / 0.8f, cu = Mathf.Min(1f, asp), cv = Mathf.Min(1f, 1f / asp);
            int mid = glass.Add(new Vector3(0, 0, 0.008f), Vector3.back, new Vector2(0.5f, 0.54f));
            for (int i = 0; i <= na; i++)
            {
                Vector2 p = rim(i * 2f * Mathf.PI / na); const float g = 0.90f;
                ring.Add(new Vector3(p.x, p.y, 0f), Vector3.back, Vector2.zero);
                ring.Add(new Vector3(p.x * 0.94f, p.y * 0.94f, -0.004f), Vector3.back, Vector2.zero);
                ring.Add(new Vector3(p.x * g, p.y * g, 0.008f), Vector3.back, Vector2.zero);
                glass.Add(new Vector3(p.x * g, p.y * g, 0.008f), Vector3.back, new Vector2(0.5f + p.x / w * cu, 0.5f + 0.04f * (cv < 1f ? 1f : 0f) + p.y / h * cv));
            }
            for (int i = 0; i < na; i++)
            {
                ring.Quad(i * 3, i * 3 + 1, i * 3 + 4, i * 3 + 3); ring.Quad(i * 3 + 1, i * 3 + 2, i * 3 + 5, i * 3 + 4);
                glass.Tri(mid, mid + 1 + i, mid + 2 + i);
            }
            MeshTools.Obj("MirrorShell", root, shell.ToMesh(), body, c, q);
            MeshTools.Obj("MirrorRim", root, ring.ToMesh(), TrimBlackMat, c, q);
            var sh = Resources.Load<Shader>("BusMirror");
            if (sh == null) return;
            var m = new Material(sh); mirrorMats[sd < 0 ? 0 : 1] = m;
            MeshTools.Obj("MirrorGlass", root, glass.ToMesh(), m, c, q);
        }

        void BuildSmallMirrors(bool truck)
        {
            var blk = TrimBlackMat;
            foreach (int sd in new[] { -1, 1 })
            {
                Quaternion q = Quaternion.Euler(0, sd * 14f, 0);
                if (truck)
                {
                    // 앞문 앞 모서리에서 위아래 두 팔로 잡는 세로형 미러
                    foreach (float y in new[] { 1.30f, 1.50f })
                        MeshTools.Box(root, new Vector3(sd * (hw + 0.045f), y, front - 0.275f), new Vector3(0.23f, 0.024f, 0.030f), 0.011f, blk, Quaternion.Euler(0, sd * -8f, 0));
                    MirrorUnit(sd, new Vector3(sd * (hw + 0.185f), 1.40f, front - 0.30f), q, 0.19f, 0.34f, 0.075f, blk);
                }
                else
                {
                    // 문 어깨선에 붙은 받침 + 차체색 통
                    MeshTools.Box(root, new Vector3(sd * (hw + 0.005f), 0.925f, front - 1.33f), new Vector3(0.17f, 0.042f, 0.085f), 0.02f, blk, Quaternion.Euler(0, 0, sd * 20f));
                    MirrorUnit(sd, new Vector3(sd * (hw + 0.125f), 0.995f, front - 1.37f), q, 0.235f, 0.145f, 0.105f, MeshKit.Lit(ExamYellow, 0.78f));
                }
            }
        }
    }
}
