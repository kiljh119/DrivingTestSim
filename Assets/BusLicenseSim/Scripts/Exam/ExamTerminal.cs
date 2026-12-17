using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 시험차 대시보드 위의 채점기 화면. 요즘 쓰는 신형 채점기의 배치를 따랐다:
    /// 왼쪽 위 총점수, 가운데 큰 과제 그림, 그 옆 장치 표시, 오른쪽 응시 정보와 감점 내역, 아래 과제 그림 줄(파랑 = 남음, 주황 = 진행, 초록 = 통과).
    /// 화면은 안 보이는 곳에 펼쳐 놓은 그림판을 전용 카메라로 찍어 만들고, 같은 그림을 HUD 에서도 쓴다.
    /// </summary>
    public class ExamTerminal : MonoBehaviour
    {
        public const int W = 1024, H = 640;
        public RenderTexture RT;
        /// <summary>차에 붙은 화면 판(합치기에서 제외).</summary>
        public Transform Screen;

        SimRoot r; Transform canvas; Camera cam; Material screenMat;
        TextMesh tScore, tTime, tTask, tLost, tBig, tMode, tBottom, tResult, tKind, tCar, tStep;
        Renderer bigTile, bigIcon, resultBg;
        readonly TextMesh[] logs = new TextMesh[5];
        readonly List<Renderer> tiles = new List<Renderer>();
        readonly List<Material> icons = new List<Material>();
        readonly List<Dev> devs = new List<Dev>();
        struct Dev { public Renderer R; public System.Func<bool> On; public bool Warn; }
        Material mBlue, mOrange, mGreen, mRed, mOff, mOn, emergencyIcon;
        float next;
        static int slot;

        static Color C(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f); }
        static readonly Color Ink = C(0x14202C);

        /// <summary>차에 붙는 화면 판을 만든다. w·h = 화면 크기(m).</summary>
        public void Build(float w, float h, Vector3 p)
        {
            var sh = Resources.Load<Shader>("BusScreen");
            screenMat = sh != null ? new Material(sh) : new Material(MeshKit.Unlit(new Color(0.12f, 0.26f, 0.36f)));
            Screen = MeshKit.Prim(PrimitiveType.Quad, transform, p, new Vector3(w, h, 1f), screenMat).transform; Screen.name = "TerminalScreen";
        }

        public void Bind(SimRoot root)
        {
            r = root;
            RT = new RenderTexture(W, H, 16) { useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8, antiAliasing = 4, name = "Terminal" };
            screenMat.mainTexture = RT;
            canvas = new GameObject("TerminalCanvas").transform; canvas.SetParent(r.transform, false);
            canvas.position = new Vector3(0, -4000f - 40f * (slot++ % 4), 0); // 다른 카메라의 시야 밖
            var cg = new GameObject("TerminalCamera"); cg.transform.SetParent(canvas, false); cg.transform.localPosition = new Vector3(W * 0.005f, -H * 0.005f, -5f);
            cam = cg.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.orthographicSize = H * 0.005f; cam.aspect = W / (float)H; cam.nearClipPlane = 1f; cam.farClipPlane = 8f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = C(0xBFCDE0); cam.targetTexture = RT; cam.useOcclusionCulling = false; cam.renderingPath = RenderingPath.Forward;
            Layout();
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            if (RT != null) { if (cam != null) cam.targetTexture = null; RT.Release(); Destroy(RT); }
        }

        // ───────────────────── 그림판 ─────────────────────
        // 좌표는 왼쪽 위가 (0,0)인 픽셀. 1 단위 = 100 픽셀
        Renderer Rect(float x, float y, float w, float h, Material m, int z)
        {
            return MeshKit.Prim(PrimitiveType.Quad, canvas, new Vector3((x + w * 0.5f) * 0.01f, -(y + h * 0.5f) * 0.01f, -z * 0.02f), new Vector3(w * 0.01f, h * 0.01f, 1f), m).GetComponent<Renderer>();
        }
        Renderer Rect(float x, float y, float w, float h, int rgb, int z) { return Rect(x, y, w, h, MeshKit.Unlit(C(rgb)), z); }

        TextMesh Text(float x, float y, string s, float size, Color c, TextAnchor a, bool bold, int z)
        {
            var t = MeshKit.Text(canvas, s, canvas.position + new Vector3(x * 0.01f, -y * 0.01f, -z * 0.02f), Quaternion.identity, size * 0.01f, c);
            t.anchor = a; t.alignment = a == TextAnchor.MiddleLeft || a == TextAnchor.UpperLeft ? TextAlignment.Left : a == TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Center;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        void Box(float x, float y, float w, float h, int face, int edge, int z) { Rect(x, y, w, h, edge, z); Rect(x + 2, y + 2, w - 4, h - 4, face, z + 1); }

        void Layout()
        {
            mBlue = MeshKit.Unlit(C(0x2C62B4)); mOrange = MeshKit.Unlit(C(0xF08A1D)); mGreen = MeshKit.Unlit(C(0x5FAE2E)); mRed = MeshKit.Unlit(C(0xD23A2A));
            mOff = MeshKit.Unlit(C(0xA7B4C4)); mOn = MeshKit.Unlit(C(0x2F9E44));
            var tasks = r.Course.Tasks; bool reg = LicenseSpec.IsRegular(r.License);
            // 위 줄
            Rect(0, 0, W, 52, 0x39434F, 1); Rect(0, 50, W, 3, 0x1F2730, 2); Rect(318, 6, 388, 40, 0x11161C, 2);
            tMode = Text(512, 26, "기능시험", 27, Color.white, TextAnchor.MiddleCenter, true, 4);
            tCar = Text(22, 26, r.Bus.Spec.CarNo + "호차", 22, C(0xE6ECF2), TextAnchor.MiddleLeft, true, 4);
            tKind = Text(W - 22, 26, LicenseSpec.TabName(r.License), 20, C(0xE6ECF2), TextAnchor.MiddleRight, false, 4);
            // 왼쪽 위: 총점수·시험 시간
            Box(14, 66, 560, 74, 0xEFF4FA, 0x7F93AB, 2); Rect(16, 68, 104, 70, 0x3E5F8A, 4); Text(68, 103, "총점수", 24, Color.white, TextAnchor.MiddleCenter, true, 6);
            tScore = Text(196, 103, "100", 58, C(0x123E86), TextAnchor.MiddleCenter, true, 6);
            Rect(276, 68, 104, 70, 0x3E5F8A, 4); Text(328, 103, "시험시간", 22, Color.white, TextAnchor.MiddleCenter, true, 6);
            tTime = Text(476, 103, "00:00", 46, Ink, TextAnchor.MiddleCenter, true, 6);
            // 왼쪽 가운데: 과제 시간·감점, 큰 과제 그림, 장치 표시
            Box(14, 152, 560, 290, 0xDCE6F2, 0x7F93AB, 2);
            Text(98, 188, "과제시간", 20, C(0x3E4E60), TextAnchor.MiddleCenter, false, 4); tTask = Text(98, 226, "00:00", 42, Ink, TextAnchor.MiddleCenter, true, 4);
            Text(98, 296, "감점", 20, C(0x3E4E60), TextAnchor.MiddleCenter, false, 4); tLost = Text(98, 338, "0", 50, C(0xB3261E), TextAnchor.MiddleCenter, true, 4);
            tStep = Text(98, 408, "", 22, C(0x3E4E60), TextAnchor.MiddleCenter, true, 4);
            bigTile = Rect(190, 170, 196, 196, mBlue, 4); bigIcon = Rect(202, 182, 172, 172, mBlue, 5);
            tBig = Text(288, 402, "", 27, Ink, TextAnchor.MiddleCenter, true, 4);
            var b = r.Bus; int n = 0;
            AddDev("시동", () => b.EngineOn, false, ref n); AddDev("안전띠", () => b.Belt, true, ref n);
            AddDev("좌", () => b.LeftSignal || b.Hazard, false, ref n); AddDev("우", () => b.RightSignal || b.Hazard, false, ref n);
            AddDev("하향등", () => b.Headlight, false, ref n); AddDev("상향등", () => b.Headlight && b.HighBeam, false, ref n);
            AddDev("와이퍼", () => b.Wiper, false, ref n); AddDev("비상등", () => b.Hazard, false, ref n);
            AddDev("주차", () => b.ParkingBrake, false, ref n); AddDev("브레이크", () => b.BrakePedal > 0.05f, false, ref n);
            // 오른쪽: 응시 정보와 감점 내역
            Box(586, 66, 424, 376, 0xF6F9FC, 0x7F93AB, 2);
            string[] lab = { "수험번호", "성    명", "응시종목", "감점내역" }; string[] val = { "연습용", "응시자", LicenseSpec.TabName(r.License), "" };
            for (int i = 0; i < 4; i++)
            {
                float y = 68 + i * 48; Rect(588, y, 110, i == 3 ? 228 : 46, 0x3E5F8A, 4); Rect(588, y + 46, 420, 2, 0xB7C5D6, 5);
                Text(643, y + 23, lab[i], 21, Color.white, TextAnchor.MiddleCenter, true, 6); Text(712, y + 23, val[i], 22, Ink, TextAnchor.MiddleLeft, false, 6);
            }
            Text(643, 290, (r.Road != null ? 70 : 80) + "점 이상\n합격", 18, C(0xC9D8EA), TextAnchor.MiddleCenter, false, 6);
            for (int i = 0; i < logs.Length; i++) logs[i] = Text(708, 236 + i * 44, "", 17.5f, C(0xA51D17), TextAnchor.MiddleLeft, false, 6);
            // 아래: 과제 그림 줄
            Rect(0, 456, W, 118, 0x93A9C4, 1); Rect(0, 456, W, 2, 0x5E7896, 2);
            int cnt = tasks.Count; float step = Mathf.Min(112f, (W - 20f) / cnt), tw = Mathf.Min(82f, step - 8f), x0 = (W - step * cnt) * 0.5f;
            for (int i = 0; i < cnt; i++)
            {
                float x = x0 + step * i + (step - tw) * 0.5f, y = 464 + (82f - tw) * 0.5f;
                tiles.Add(Rect(x, y, tw, tw, mBlue, 3)); var im = IconMat(tasks[i]); icons.Add(im); Rect(x + tw * 0.08f, y + tw * 0.08f, tw * 0.84f, tw * 0.84f, im, 4);
                Text(x + tw * 0.5f, 560, ShortName(tasks[i]), cnt > 10 ? 14 : 18, Ink, TextAnchor.MiddleCenter, true, 4);
            }
            emergencyIcon = IconMat(r.Course.Emergency);
            // 맨 아래 안내 줄
            Rect(0, 576, W, 64, 0x1E4E94, 1); tBottom = Text(26, 608, "", 25, Color.white, TextAnchor.MiddleLeft, true, 4);
            // 합격·불합격
            resultBg = Rect(150, 190, 724, 190, mGreen, 10); tResult = Text(512, 285, "", 92, Color.white, TextAnchor.MiddleCenter, true, 12);
        }

        void AddDev(string label, System.Func<bool> on, bool warn, ref int n)
        {
            float x = 404 + (n % 2) * 84, y = 166 + (n / 2) * 54; n++;
            var bg = Rect(x, y, 78, 46, mOff, 4); Text(x + 39, y + 23, label, label.Length > 3 ? 16 : 19, Color.white, TextAnchor.MiddleCenter, true, 6);
            devs.Add(new Dev { R = bg, On = on, Warn = warn });
        }

        // ───────────────────── 과제 그림 ─────────────────────
        public static string ShortName(ExamTask t)
        {
            string n = t.Name;
            if (n.StartsWith("운전장치")) return "기기조작"; if (n.StartsWith("횡단보도")) return "횡단보도"; if (n.StartsWith("경사로")) return "경사로";
            if (n.StartsWith("굴절")) return "굴절"; if (n.StartsWith("곡선")) return "곡선"; if (n.StartsWith("방향전환")) return "방향전환"; if (n.StartsWith("직각")) return "직각주차";
            if (n.StartsWith("철길")) return "건널목"; if (n.StartsWith("기어변속")) return "기어변속"; if (n.StartsWith("평행")) return "평행주차"; if (n.StartsWith("돌발")) return "돌발";
            if (n.Contains("교차로")) return "교차로"; if (n.Contains("가속")) return "가속"; return n.Length > 5 ? n.Substring(0, 5) : n;
        }

        static readonly Dictionary<string, Material> iconCache = new Dictionary<string, Material>();
        static Vector2[] L(params float[] v) { var q = new Vector2[v.Length / 2]; for (int i = 0; i < q.Length; i++) q[i] = new Vector2(v[i * 2], v[i * 2 + 1]); return q; }

        static Material IconMat(ExamTask t)
        {
            string k = ShortName(t); Material m;
            if (iconCache.TryGetValue(k, out m) && m != null) return m;
            var s = new List<Vector2[]>(); float w = 0.045f;
            switch (k)
            {
                case "기기조작": case "기어변속": // 변속 단수 자리
                    s.Add(L(.2f, .8f, .2f, .2f)); s.Add(L(.5f, .8f, .5f, .2f)); s.Add(L(.8f, .8f, .8f, .2f)); s.Add(L(.2f, .5f, .8f, .5f));
                    foreach (float x in new[] { .2f, .5f, .8f }) foreach (float y in new[] { .2f, .8f }) for (int q = 0; q < 3; q++) s.Add(L(x - .05f, y - .03f + q * .03f, x + .05f, y - .03f + q * .03f)); break;
                case "출발": s.Add(L(.5f, .15f, .5f, .8f)); s.Add(L(.24f, .55f, .5f, .84f, .76f, .55f)); break;
                case "횡단보도": for (int i = 0; i < 5; i++) s.Add(L(.14f + i * .18f, .2f, .14f + i * .18f, .8f)); w = 0.055f; break;
                case "경사로": s.Add(L(.08f, .25f, .38f, .7f, .62f, .7f, .92f, .25f, .08f, .25f)); break;
                case "굴절": s.Add(L(.3f, .1f, .3f, .42f, .72f, .42f, .72f, .9f)); s.Add(L(.12f, .1f, .12f, .62f, .52f, .62f, .52f, .9f)); w = 0.035f; break;
                case "곡선": { var a = new Vector2[25]; for (int i = 0; i < 25; i++) { float u = i / 24f; a[i] = new Vector2(.5f + .24f * Mathf.Sin(u * Mathf.PI * 2f), .1f + .8f * u); } s.Add(a); w = 0.08f; break; }
                case "방향전환": case "직각주차": s.Add(L(.1f, .78f, .9f, .78f)); s.Add(L(.5f, .78f, .5f, .15f)); w = 0.09f; break;
                case "건널목": s.Add(L(.2f, .2f, .8f, .8f)); s.Add(L(.2f, .8f, .8f, .2f)); w = 0.07f; break;
                case "교차로": s.Add(L(.5f, .12f, .5f, .88f)); s.Add(L(.12f, .5f, .88f, .5f)); w = 0.10f; break;
                case "평행주차": s.Add(L(.34f, .15f, .34f, .84f, .62f, .84f, .74f, .74f, .74f, .58f, .62f, .47f, .34f, .47f)); w = 0.06f; break;
                case "가속": s.Add(L(.15f, .25f, .45f, .5f, .15f, .75f)); s.Add(L(.5f, .25f, .8f, .5f, .5f, .75f)); w = 0.06f; break;
                case "종료": s.Add(L(.25f, .1f, .25f, .9f)); s.Add(L(.25f, .86f, .8f, .86f, .8f, .5f, .25f, .5f)); s.Add(L(.25f, .68f, .8f, .68f)); s.Add(L(.52f, .5f, .52f, .86f)); break;
                default: s.Add(L(.5f, .38f, .5f, .88f)); s.Add(L(.5f, .16f, .5f, .18f)); w = 0.08f; break; // 돌발 !
            }
            var tex = MeshTools.MakeTex(128, 128, (u, v) =>
            {
                float d = 9f; var p = new Vector2(u, v);
                foreach (var l in s) for (int i = 1; i < l.Length; i++)
                {
                    Vector2 e = l[i] - l[i - 1]; float q = Mathf.Clamp01(Vector2.Dot(p - l[i - 1], e) / Mathf.Max(1e-6f, e.sqrMagnitude)); d = Mathf.Min(d, (p - l[i - 1] - e * q).magnitude);
                }
                return new Color(1, 1, 1, Mathf.Clamp01((w - d) * 64f + 0.5f));
            }, false);
            m = new Material(Resources.Load<Shader>("BusText")) { mainTexture = tex }; m.SetColor("_Color", Color.white);
            iconCache[k] = m; return m;
        }

        // ───────────────────── 갱신 ─────────────────────
        static string Clock(float s) { int n = Mathf.Max(0, (int)s); return (n / 60).ToString("00") + ":" + (n % 60).ToString("00"); }
        static void Set(TextMesh t, string s) { if (t.text != s) t.text = s; }

        /// <summary>긴 문장을 화면 폭에 맞게 자른다.</summary>
        static string Cut(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "…"; }

        void LateUpdate()
        {
            if (r == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.15f;
            Refresh();
        }

        public void Refresh()
        {
            var e = r.Exam; var tasks = r.Course.Tasks; var em = r.Course.Emergency; bool wait = r.AwaitOrder && r.St == SimRoot.State.Driving;
            bool road = r.Road != null; Set(tMode, road ? (r.ExamMode ? "도 로 시 험" : "도 로 연 습") : r.ExamMode ? "기 능 시 험" : "기 능 연 습");
            Set(tScore, e.HideScore ? "--" : Mathf.Max(0, e.Score).ToString()); tScore.color = e.Score >= e.PassScore ? C(0x123E86) : C(0xB3261E);
            Set(tTime, Clock(e.TimeUsed)); Set(tLost, e.HideScore ? "--" : (100 - Mathf.Max(0, e.Score)).ToString());
            var cur = e.Current; bool emg = em.Active && e.Running && !road;
            Set(tTask, Clock(cur != null && cur.Active ? cur.Elapsed : 0f)); Set(tStep, Mathf.Min(e.CurIndex + 1, tasks.Count) + " / " + tasks.Count);
            for (int i = 0; i < tiles.Count; i++) tiles[i].sharedMaterial = tasks[i].Done ? mGreen : i == e.CurIndex && !wait ? mOrange : mBlue;
            int k = Mathf.Clamp(e.CurIndex, 0, tasks.Count - 1);
            if (k < 0) { bigIcon.sharedMaterial = emergencyIcon; bigTile.sharedMaterial = mBlue; Set(tBig, "도로주행"); } // 도로주행 코스에는 장내 과제가 없다
            else
            {
                bigIcon.sharedMaterial = emg ? emergencyIcon : icons[k];
                bigTile.sharedMaterial = emg ? mRed : tasks[k].Done ? mGreen : cur != null && cur.Active ? mOrange : mBlue;
                Set(tBig, emg ? "돌발상황" : ShortName(tasks[k]));
            }
            foreach (var d in devs) d.R.sharedMaterial = d.On() ? mOn : d.Warn ? mRed : mOff;
            for (int i = 0; i < logs.Length; i++)
            {
                int j = e.HideScore ? -1 : e.Log.Count - 1 - i; string s = "";
                if (j >= 0) { var l = e.Log[j]; s = l.Points < 0 ? Cut(l.Text, 20) : "-" + l.Points + "  " + Cut(l.Text, 17); }
                Set(logs[i], s);
            }
            string msg = road && e.Running && !wait && e.FlashTimer <= 0f ? Cut(em.Active ? em.Status(e) : cur != null && cur.Active ? cur.Status(e) : "", 40) : emg ? "돌발! 급정지 후 비상점멸등" : wait ? "출발 대기 중 — 안전띠를 매고 출발지시를 기다리세요"
                : e.Finished ? (e.Passed ? "시험이 끝났습니다. 수고하셨습니다" : Cut(e.FailReason, 34)) : e.FlashTimer > 0f ? Cut(e.FlashText.Replace("▶ ", ""), 36) : cur == null ? "코스 종료" : cur.Active ? cur.Name + " 진행 중" : "다음 과제: " + cur.Name;
            Set(tBottom, msg);
            bool show = e.Finished && r.ExamMode; resultBg.gameObject.SetActive(show); tResult.gameObject.SetActive(show);
            if (show) { resultBg.sharedMaterial = e.Passed ? mGreen : mRed; Set(tResult, e.Passed ? "합  격" : "불 합 격"); }
            if (cam != null) cam.Render();
        }
    }
}
