using UnityEngine;

namespace BusSim
{
    /// <summary>IMGUI 화면: 면허 선택 메뉴, 계기판(수동·자동·에어/유압 대응), 채점판, 미러, 결과, 조작법. 기준 해상도 높이 900.</summary>
    public class Hud
    {
        readonly SimRoot r;
        bool init;
        GUIStyle body, small, big, huge, title, btn, btnSel, center, centerBig, label, btnS, flash;
        Texture2D tPanel, tPanelDark, tBar, tFillG, tFillA, tFillR, tFillB, tOff, tRing, tWhite;
        float W;
        const float MinW = 1340f;
        float RefH = 900f;

        public Hud(SimRoot root) { r = root; }

        GUIStyle Style(GUIStyle baseStyle, int size, FontStyle fs, TextAnchor anchor, Color c)
        {
            var s = new GUIStyle(baseStyle);
            if (MeshKit.Font != null) s.font = MeshKit.Font;
            s.fontSize = size;
            s.fontStyle = fs;
            s.alignment = anchor;
            s.wordWrap = true;
            s.richText = true;
            s.clipping = TextClipping.Overflow;
            s.normal.textColor = c;
            return s;
        }

        void Init()
        {
            init = true;
            body = Style(GUI.skin.label, 17, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
            small = Style(GUI.skin.label, 14, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.85f, 0.88f, 0.9f));
            label = Style(GUI.skin.label, 14, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            big = Style(GUI.skin.label, 25, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            huge = Style(GUI.skin.label, 60, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            title = Style(GUI.skin.label, 32, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            center = Style(GUI.skin.label, 17, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            centerBig = Style(GUI.skin.label, 28, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.3f));
            flash = Style(GUI.skin.label, 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.3f));
            btn = Style(GUI.skin.button, 18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            btn.hover.textColor = new Color(1f, 0.9f, 0.4f);
            btnS = new GUIStyle(btn); btnS.fontSize = 15;
            btnSel = new GUIStyle(btnS);
            btnSel.normal.textColor = new Color(0.55f, 1f, 0.72f);
            btnSel.hover.textColor = new Color(0.75f, 1f, 0.85f);

            tPanel = MeshKit.Tex(new Color(0f, 0f, 0f, 0.55f));
            tPanelDark = MeshKit.Tex(new Color(0.05f, 0.06f, 0.08f, 0.92f));
            tBar = MeshKit.Tex(new Color(1f, 1f, 1f, 0.15f));
            tFillG = MeshKit.Tex(new Color(0.2f, 0.85f, 0.4f, 0.95f));
            tFillA = MeshKit.Tex(new Color(1f, 0.65f, 0.1f, 0.95f));
            tFillR = MeshKit.Tex(new Color(0.95f, 0.2f, 0.15f, 0.95f));
            tFillB = MeshKit.Tex(new Color(0.25f, 0.55f, 1f, 0.95f));
            tOff = MeshKit.Tex(new Color(1f, 1f, 1f, 0.08f));
            tWhite = MeshKit.Tex(Color.white);
            tRing = MakeRing(128);
        }

        static Texture2D MakeRing(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / c;
                    bool ring = d > 0.78f && d < 0.98f;
                    bool spoke = (Mathf.Abs(dx) < n * 0.035f && dy > 0 && d < 0.8f) || (Mathf.Abs(dy) < n * 0.03f && d < 0.8f && d > 0.0f);
                    bool hub = d < 0.22f;
                    bool mark = Mathf.Abs(dx) < n * 0.05f && dy > 0 && d > 0.76f && d < 1.0f;
                    Color col = new Color(0, 0, 0, 0);
                    if (ring || spoke || hub) col = new Color(0.85f, 0.87f, 0.9f, 0.95f);
                    if (mark) col = new Color(1f, 0.55f, 0.1f, 1f);
                    t.SetPixel(x, y, col);
                }
            t.Apply();
            return t;
        }

        // ── 패드 메뉴 이동 ──
        readonly System.Collections.Generic.List<Rect> rects = new System.Collections.Generic.List<Rect>(), drawn = new System.Collections.Generic.List<Rect>();
        int sel;
        bool confirm, stickHeld, btnEnabled = true;
        object screenKey;

        public void Navigate()
        {
            confirm = false;
            object key = r.ShowPhone ? (object)"phone" : r.St;
            if (!Equals(key, screenKey))
            {
                screenKey = key;
                sel = r.St == SimRoot.State.Menu && !r.ShowPhone ? 5 : 0; // 메뉴 진입 시 기본 포커스 = '실전 시험'(위로 가면 면허 선택, 아래로 가면 과제 연습)
                rects.Clear();
                return;
            }
            if (r.St == SimRoot.State.Driving || r.ShowHelp || !GamePad.Connected || rects.Count == 0) return;
            Vector2 d = Vector2.zero; var p = GamePad.S;
            if (GamePad.Pressed(Pad.Up)) d.y = -1; else if (GamePad.Pressed(Pad.Down)) d.y = 1;
            else if (GamePad.Pressed(Pad.Left)) d.x = -1; else if (GamePad.Pressed(Pad.Right)) d.x = 1;
            bool tilt = Mathf.Max(Mathf.Abs(p.LX), Mathf.Abs(p.LY)) > 0.6f;
            if (tilt && !stickHeld) d = Mathf.Abs(p.LX) > Mathf.Abs(p.LY) ? new Vector2(Mathf.Sign(p.LX), 0) : new Vector2(0, -Mathf.Sign(p.LY));
            stickHeld = tilt;
            sel = Mathf.Clamp(sel, 0, rects.Count - 1);
            if (d != Vector2.zero)
            {
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < rects.Count; i++)
                {
                    Vector2 v = rects[i].center - rects[sel].center;
                    float along = Vector2.Dot(v, d), side = Mathf.Abs(v.x * d.y - v.y * d.x);
                    if (along > 5f && along + side * 2f < bd) { bd = along + side * 2f; best = i; }
                }
                if (best >= 0) sel = best;
            }
            if (GamePad.Pressed(Pad.South)) confirm = true;
        }

        bool Btn(Rect rc, string text, GUIStyle st, bool activeTab = false)
        {
            bool rep = Event.current.type == EventType.Repaint;
            int i = drawn.Count;
            if (rep) drawn.Add(rc);
            if (rep && activeTab) GUI.DrawTexture(new Rect(rc.x - 2, rc.y - 2, rc.width + 4, rc.height + 4), tFillB);
            bool on = rep && i == sel && GamePad.Active && btnEnabled;
            if (on) GUI.DrawTexture(new Rect(rc.x - 4, rc.y - 4, rc.width + 8, rc.height + 8), tFillA);
            bool hit = GUI.Button(rc, text, st) && btnEnabled;
            if (on && confirm) { confirm = false; return true; }
            return hit;
        }

        void Panel(Rect rc) { GUI.DrawTexture(rc, tPanel); }

        void Bar(Rect rc, float v, Texture2D fill)
        {
            GUI.DrawTexture(rc, tBar);
            var f = rc;
            f.width = rc.width * Mathf.Clamp01(v);
            GUI.DrawTexture(f, fill);
        }

        void VBar(Rect rc, float v, Texture2D fill, string name)
        {
            GUI.DrawTexture(rc, tBar);
            var f = rc;
            f.height = rc.height * Mathf.Clamp01(v);
            f.y = rc.yMax - f.height;
            GUI.DrawTexture(f, fill);
            GUI.Label(new Rect(rc.x - 18, rc.yMax + 2, rc.width + 36, 20), name, label);
        }

        void Lamp(Rect rc, string text, bool on, Texture2D onTex)
        {
            GUI.DrawTexture(rc, on ? onTex : tOff);
            GUI.Label(rc, text, label);
        }

        static string Clock(float t)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(t));
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        public void Draw()
        {
            if (!init) Init();
            float scale = Mathf.Max(0.05f, Mathf.Min(Screen.height / 900f, Screen.width / MinW));
            W = Screen.width / scale;
            RefH = Screen.height / scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            bool repaint = Event.current.type == EventType.Repaint;
            if (repaint) drawn.Clear();
            btnEnabled = !r.ShowHelp;
            switch (r.St)
            {
                case SimRoot.State.Paused: DrawDriving(); DrawPause(); break;
                case SimRoot.State.Menu: if (r.ShowPhone) DrawPhone(); else DrawMenu(); break;
                case SimRoot.State.Driving: DrawDriving(); break;
                case SimRoot.State.Result: DrawDriving(); DrawResult(); break;
            }
            if (repaint) { rects.Clear(); rects.AddRange(drawn); }
            if (r.ShowHelp) DrawHelp();
        }

        void DrawPause()
        {
            float w = 420, h = 340;
            var rc = new Rect((W - w) * 0.5f, (RefH - h) * 0.5f - 40, w, h);
            GUI.DrawTexture(rc, tPanelDark);
            GUI.Label(new Rect(rc.x, rc.y + 16, w, 44), "일시정지", title);
            if (Btn(new Rect(rc.x + 50, rc.y + 76, w - 100, 50), "계속하기", btn)) r.Resume();
            else if (Btn(new Rect(rc.x + 50, rc.y + 138, w - 100, 50), r.ExamMode ? "시험 처음부터 다시" : "현재 과제 다시", btn)) r.Retry();
            else if (Btn(new Rect(rc.x + 50, rc.y + 200, w - 100, 50), "조작법 보기", btn)) r.ShowHelp = true;
            else if (Btn(new Rect(rc.x + 50, rc.y + 262, w - 100, 50), "메뉴로 나가기", btn)) r.GoMenu();
        }

        /// <summary>안내문 속 키 이름을 패드 버튼 이름으로 바꾼다(패드를 쓰고 있을 때만).</summary>
        static string Keys(string s)
        {
            if (!GamePad.Active) return s;
            string fnL = GamePad.RB + "+" + GamePad.West;
            string fnK = GamePad.RB + "+" + GamePad.North;
            string fnJ = GamePad.RB + "+" + GamePad.South;
            return s.Replace("시동(I)", "시동(" + GamePad.West + ")").Replace("벨트(B)", "벨트(" + GamePad.North + ")")
                .Replace("안전벨트(B)", "안전벨트(" + GamePad.North + ")")
                .Replace("(Shift)", "(" + GamePad.LB + ")").Replace("클러치(Shift)", "클러치(" + GamePad.LB + ")")
                .Replace("브레이크(S)", "브레이크(" + GamePad.LT + ")")
                .Replace("2단(2)", "2단(십자키 ↑ 두 번)").Replace("1단(1)", "1단(십자키 ↑)")
                .Replace("D단(1)", "D단(십자키 ↑)").Replace("D(1)", "D(십자키 ↑)").Replace("P(Z)", "P(십자키 ↓)")
                .Replace("중립(N)", "중립(십자키)").Replace("N(0)", "중립(십자키)")
                .Replace("깜빡이(Q)", "깜빡이(십자키 ←)").Replace("깜빡이(E)", "깜빡이(십자키 →)")
                .Replace("방향지시등(Q)", "방향지시등(십자키 ←)").Replace("방향지시등(E)", "방향지시등(십자키 →)")
                .Replace("깜빡이 켜기(Q)", "깜빡이 켜기(십자키 ←)").Replace("깜빡이 끄기(Q)", "깜빡이 끄기(십자키 ←)")
                .Replace("깜빡이 켜기(E)", "깜빡이 켜기(십자키 →)").Replace("깜빡이 끄기(E)", "깜빡이 끄기(십자키 →)")
                .Replace("(Q/E)", "(십자키 ←/→)")
                .Replace("전조등 켜기(L)", "전조등 켜기(" + fnL + ")").Replace("전조등 끄기(L)", "전조등 끄기(" + fnL + ")").Replace("전조등(L)", "전조등(" + fnL + ")")
                .Replace("상향등 전환(K)", "상향등 전환(" + fnK + ")").Replace("상향등(K)", "상향등(" + fnK + ")")
                .Replace("와이퍼 켜기(J)", "와이퍼 켜기(" + fnJ + ")").Replace("와이퍼 끄기(J)", "와이퍼 끄기(" + fnJ + ")").Replace("와이퍼(J)", "와이퍼(" + fnJ + ")")
                .Replace("브레이크 해제(P)", "브레이크 해제(" + GamePad.South + ")").Replace("주차브레이크(P)", "주차브레이크(" + GamePad.South + ")")
                .Replace("해제(P)", "해제(" + GamePad.South + ")")
                .Replace("가속(W)", "가속(" + GamePad.RT + ")").Replace("가속 페달(W)", "가속(" + GamePad.RT + ")")
                .Replace("비상등(H)", "비상등(" + GamePad.East + ")").Replace("후진(R)", "후진(R단)")
                .Replace("미착용 (B)", "미착용 (" + GamePad.North + ")").Replace("<b>Enter</b>", "<b>" + GamePad.Start + "</b>")
                .Replace("(Esc: 메뉴)", "(" + GamePad.Start + " 버튼: 메뉴)");
        }

        static readonly LicenseKind[] AllLicenses =
        {
            LicenseKind.Class1Large,
            LicenseKind.Class1Manual,
            LicenseKind.Class1Auto,
            LicenseKind.Class2Manual,
            LicenseKind.Class2Auto
        };

        // ───────────────── 메뉴 ─────────────────
        void DrawMenu()
        {
            var tasks = r.Course.Tasks;
            int cols = 3, count = tasks.Count + 1;
            int rows = (count + cols - 1) / cols;
            float w = 980, h = Mathf.Max(680f, 360f + rows * 56f + 96f);
            var rc = new Rect((W - w) * 0.5f, (RefH - h) * 0.5f, w, h);
            GUI.DrawTexture(rc, tPanelDark);

            GUI.Label(new Rect(rc.x, rc.y + 14, w, 44), LicenseSpec.Title(r.License), title);
            GUI.Label(new Rect(rc.x + 30, rc.y + 60, w - 60, 48), LicenseSpec.Subtitle(r.License), center);

            // 면허 종별 5개 탭 (버튼 인덱스 0..4)
            float tw = (w - 80 - 4 * 8) / 5f;
            for (int i = 0; i < AllLicenses.Length; i++)
            {
                var lk = AllLicenses[i];
                bool cur = lk == r.License;
                var tr = new Rect(rc.x + 40 + i * (tw + 8), rc.y + 116, tw, 44);
                string txt = (cur ? "● " : "") + LicenseSpec.TabName(lk);
                if (Btn(tr, txt, cur ? btnSel : btnS, cur)) r.SetLicense(lk);
            }

            // 실전 시험 시작 (버튼 인덱스 5 = 메뉴 기본 포커스)
            if (Btn(new Rect(rc.x + 190, rc.y + 174, w - 380, 56), "실전 시험 시작 (전체 코스 · 실격/80점 미만 즉시 종료)", btn))
                r.StartExam();

            GUI.Label(new Rect(rc.x, rc.y + 242, w, 28), "과제별 연습 (감점·실격은 표시만 되고 계속 주행)", big);
            float bw = (w - 80 - (cols - 1) * 12) / cols, bh = 46;
            for (int i = 0; i < count; i++)
            {
                int cx = i % cols, cy = i / cols;
                var b = new Rect(rc.x + 40 + cx * (bw + 12), rc.y + 278 + cy * (bh + 10), bw, bh);
                if (Btn(b, (i + 1) + ". " + (i < tasks.Count ? tasks[i].Name : r.Course.Emergency.Name), btnS)) r.StartPractice(i);
            }

            float by = rc.y + 278 + rows * (bh + 10) + 12;
            float fw = (w - 80 - 5 * 10) / 6f, fx = rc.x + 40;
            int dev = PhoneDash.Devices;
            if (Btn(new Rect(fx, by, fw, 44), GamePad.Active ? "패드 조작법" : "조작법 (F1)", btnS)) r.ShowHelp = !r.ShowHelp;
            if (Btn(new Rect(fx + (fw + 10), by, fw, 44), dev > 0 ? "폰·아이패드 " + dev + "대" : "폰·아이패드 연결", dev > 0 ? btnSel : btnS)) { r.ShowPhone = true; PhoneDash.Start(); }
            if (Btn(new Rect(fx + (fw + 10) * 2, by, fw, 44), "진동: " + Haptics.LevelNames[Haptics.Level], btnS)) { Haptics.Level = (Haptics.Level + 1) % 4; Haptics.Kick(0.6f, 0.4f, 0.4f); }
            if (Btn(new Rect(fx + (fw + 10) * 3, by, fw, 44), (Screen.fullScreen ? "창 모드로" : "전체 화면") + (GamePad.Active ? "" : " (F11)"), btnS)) r.ToggleFullscreen();
            if (Btn(new Rect(fx + (fw + 10) * 4, by, fw, 44), "길 안내: " + (RouteGuide.On ? "켬" : "끔"), btnS)) RouteGuide.On = !RouteGuide.On;
            if (Btn(new Rect(fx + (fw + 10) * 5, by, fw, 44), "프로그램 종료", btnS)) r.Quit();
            GUI.Label(new Rect(rc.x + 40, by + 52, w - 80, 54),
                (GamePad.Connected ? "<color=#7dff9a>패드 연결됨: " + GamePad.Name + "</color> — 십자키 ↑로 상단 면허 선택, ↓로 과제 선택, " + GamePad.South + " 버튼으로 시작\n" : "콘솔 패드(Xbox·PS4·PS5)를 연결하면 자동으로 인식합니다. 상단 버튼에서 1종 대형 / 1·2종 보통(수동·자동)을 고르세요.\n") +
                "※ 실제 시험장마다 코스 배치 순서·차량 제원이 다를 수 있습니다. 시험 전 응시 시험장의 안내를 꼭 확인하세요.", small);

            if (r.BusMsgT > 0f)
            {
                var mr = new Rect(W * 0.5f - 280, rc.y - 42, 560, 34);
                GUI.DrawTexture(mr, tPanel);
                GUI.Label(mr, r.BusMsg, center);
            }
        }

        // ───────────────── 폰·아이패드 연결 ─────────────────
        Texture2D qr; string qrFor;
        void DrawPhone()
        {
            float w = 900, h = 560;
            var rc = new Rect((W - w) * 0.5f, (RefH - h) * 0.5f, w, h);
            GUI.DrawTexture(rc, tPanelDark);
            GUI.Label(new Rect(rc.x, rc.y + 18, w, 44), "폰·아이패드를 대시보드로 쓰기", title);
            if (PhoneDash.Running && PhoneDash.Url != null)
            {
                if (qrFor != PhoneDash.Url) { if (qr != null) Object.Destroy(qr); qr = QrCode.Texture(PhoneDash.Url); qrFor = PhoneDash.Url; }
                if (qr != null) GUI.DrawTexture(new Rect(rc.x + 40, rc.y + 84, 330, 330), qr);
                string addr = PhoneDash.Url.Substring(0, PhoneDash.Url.IndexOf("/?"));
                string more = PhoneDash.OtherUrls.Count > 0 ? "\n    안 되면  " + string.Join("  또는  ", PhoneDash.OtherUrls.ToArray()) : "";
                GUI.Label(new Rect(rc.x + 400, rc.y + 84, w - 440, 330),
                    "<b>1.</b> 폰이나 아이패드를 이 컴퓨터와 <b>같은 공유기(와이파이)</b>에 연결하세요.\n\n" +
                    "<b>2.</b> 카메라로 왼쪽 QR 코드를 비추고, 뜨는 주소를 누르세요. 앱은 설치하지 않아도 됩니다.\n\n" +
                    "<b>3.</b> 직접 입력하려면  <color=#7dff9a><b>" + addr + "</b></color>" + more + "\n    접속 코드  <color=#ffe066><b>" + PhoneDash.Key + "</b></color>\n\n" +
                    "<color=#ffb36b>처음 한 번 Windows 보안 창이 뜨면 허용을 눌러 주세요. 허용하지 않으면 폰에서 열리지 않습니다.</color>", body);
                int n = PhoneDash.Devices;
                GUI.Label(new Rect(rc.x + 40, rc.y + 424, w - 80, 30), n > 0 ? "<color=#7dff9a><b>" + n + "대 연결됨</b> — 폰에서 면허와 과제를 골라 시작할 수 있습니다</color>" : "연결을 기다리는 중…", center);
            }
            else
                GUI.Label(new Rect(rc.x + 60, rc.y + 180, w - 120, 120), PhoneDash.Running ? "공유기(와이파이나 랜선)에 연결되어 있지 않습니다. 연결한 뒤 껐다 켜 주세요." : "지금은 꺼져 있습니다." + (PhoneDash.Error != null ? "\n" + PhoneDash.Error : ""), center);
            float bw = (w - 80 - 24) / 3f, by = rc.yMax - 82;
            if (Btn(new Rect(rc.x + 40, by, bw, 50), "닫기", btn)) r.ShowPhone = false;
            if (Btn(new Rect(rc.x + 52 + bw, by, bw, 50), "접속 코드 새로 만들기", btn)) PhoneDash.ChangeKey();
            if (Btn(new Rect(rc.x + 64 + bw * 2, by, bw, 50), PhoneDash.Running ? "폰 연결 끄기" : "폰 연결 켜기", btn)) { if (PhoneDash.Running) PhoneDash.Stop(); else PhoneDash.Start(); }
        }

        // ───────────────── 주행 화면 ─────────────────
        void DrawDriving()
        {
            var bus = r.Bus;
            var ex = r.Exam;
            var rig = r.Rig;
            bool auto = bus.Spec.AutoTransmission;
            bool reg = LicenseSpec.IsRegular(r.License);

            if (rig.ShowMirrors)
            {
                if (rig.CurrentMode != CameraRig.Mode.Driver || W < RefH * 1.42f || bus.Spec.Style != VehicleStyle.Bus)
                    Mirror(new Rect(10, 300, 176, 200), rig.LeftRT, "좌측 미러", true);
                Mirror(new Rect(W - 186, 300, 176, 200), rig.RightRT, "우측 미러", true);
                if (bus.Gear < 0) Mirror(new Rect(10, 512, 230, 140), rig.RearRT, "후방 카메라", true);
            }
            if (rig.ShowTopInset && rig.CurrentMode != CameraRig.Mode.Top)
                Mirror(new Rect(W - 206, 512, 196, 196), rig.TopRT, GamePad.Active ? "위에서 보기" : "위에서 보기 (M)", false);

            var cur = ex.Current;
            var em = r.Course.Emergency;
            if (em.Active && (em.Busy || cur == null)) cur = em;
            bool showHint = !(cur != null && cur.Active && r.ExamMode) || r.AwaitOrder;
            var info = new Rect(10, 10, 540, showHint ? 222 : 112);
            Panel(info);
            string mode = r.ExamMode ? "<color=#ff9a3c>[실전 시험]</color>" : "<color=#6fd3ff>[과제 연습]</color>";
            string scoreCol = ex.Score >= 90 ? "#7dff9a" : (ex.Score >= 80 ? "#ffd84a" : "#ff5a4a");
            string head = mode + " <color=#cde4ff>" + LicenseSpec.TabName(r.License) + "</color>   점수 <b><color=" + scoreCol + ">" + ex.Score + "</color></b>";
            if (r.ExamMode && (ex.Running || ex.Finished))
                head += "  " + Clock(ex.TimeUsed) + "/" + Clock(ex.TimeLimit);
            GUI.Label(new Rect(info.x + 14, info.y + 8, info.width - 28, 28), head, body);

            if (r.AwaitOrder)
            {
                GUI.Label(new Rect(info.x + 14, info.y + 38, info.width - 28, 28), "<b>시험 준비</b>", body);
                string prepTxt;
                if (!reg)
                {
                    prepTxt = "운전석에 앉았습니다. 다음을 준비한 뒤 <b>Enter</b> 를 누르면 출발지시가 내려집니다.\n" +
                              "· 클러치(Shift) 밟고 시동(I)\n· 안전벨트(B) — 시험 내내 착용해야 함(미착용 실격)\n· 공기압이 5.5bar 이상 찰 때까지 대기\n" +
                              "출발지시 후 20초 이내 출발(30초 초과 실격)";
                }
                else if (auto)
                {
                    prepTxt = "운전석에 앉았습니다. 다음을 준비한 뒤 <b>Enter</b> 를 누르면 정지상태 운전장치 조작 시험이 시작됩니다.\n" +
                              "· 변속 레버 P 확인 후 시동(I) 켜기\n· 안전벨트(B) 착용 (미착용 주행 시 실격)\n" +
                              "· 기어변속 / 전조등(L·K) / 깜빡이(Q·E) / 와이퍼(J) 중 무작위 2가지 평가 후 출발지시";
                }
                else
                {
                    prepTxt = "운전석에 앉았습니다. 다음을 준비한 뒤 <b>Enter</b> 를 누르면 정지상태 운전장치 조작 시험이 시작됩니다.\n" +
                              "· 중립(N) 또는 클러치(Shift) 밟고 시동(I) 켜기\n· 안전벨트(B) 착용 (미착용 주행 시 실격)\n" +
                              "· 기어변속 / 전조등(L·K) / 깜빡이(Q·E) / 와이퍼(J) 중 무작위 2가지 평가 후 출발지시";
                }
                GUI.Label(new Rect(info.x + 14, info.y + 68, info.width - 28, 150), Keys(prepTxt), small);
            }
            else if (cur != null)
            {
                GUI.Label(new Rect(info.x + 14, info.y + 38, info.width - 28, 28),
                    (cur == em ? "<color=#ff6a4a>돌발</color>" : "과제 " + (ex.CurIndex + 1) + "/" + r.Course.Tasks.Count) + "  <b>" + cur.Name + "</b>" + (cur.Active ? "" : "  <color=#aaaaaa>(접근 중)</color>"), body);
                string st = cur.Active ? cur.Status(ex) : "";
                if (st.Length > 0)
                    GUI.Label(new Rect(info.x + 14, info.y + 66, info.width - 28, 46), "<color=#ffe066>" + Keys(st) + "</color>", body);
                if (showHint) GUI.Label(new Rect(info.x + 14, info.y + 114, info.width - 28, 102), Keys(cur.Hint), small);
            }
            else
            {
                GUI.Label(new Rect(info.x + 14, info.y + 40, info.width - 28, 60), "모든 과제 완료", body);
            }

            // 오른쪽 위: 감점 기록
            int rows = Mathf.Clamp(ex.Log.Count, 1, 5);
            var logR = new Rect(W - 370, 10, 360, 38 + rows * 24);
            Panel(logR);
            GUI.Label(new Rect(logR.x + 12, logR.y + 6, logR.width - 24, 24), "<b>감점 기록</b>", body);
            int shown = 0;
            for (int i = ex.Log.Count - 1; i >= 0 && shown < 5; i--, shown++)
            {
                var e = ex.Log[i];
                string pts = e.Points < 0 ? "<color=#ff5a4a>실격</color>" : "<color=#ff9a3c>-" + e.Points + "</color>";
                GUI.Label(new Rect(logR.x + 12, logR.y + 32 + shown * 24, logR.width - 24, 24),
                    pts + "  " + e.Text + "  <color=#888888>" + Clock(e.Time) + "</color>", small);
            }
            if (ex.Log.Count == 0) GUI.Label(new Rect(logR.x + 12, logR.y + 34, logR.width - 24, 24), "없음", small);

            DrawDash(bus);

            if (ex.FlashTimer > 0f)
            {
                float fx = 560, fw = Mathf.Max(400, W - 370 - 10 - fx);
                var fr = new Rect(fx, 10, fw, 62);
                GUI.DrawTexture(fr, tPanel);
                GUI.Label(fr, Keys(ex.FlashText), flash);
            }
            if (r.Guide.Text.Length > 0)
            {
                var gr = new Rect(W * 0.5f - 150, 80, 300, 40); GUI.DrawTexture(gr, tPanel);
                GUI.Label(gr, "<color=#7cc4ff>" + (r.Guide.Dir < 0 ? "←  " : "") + r.Guide.Text + (r.Guide.Dir > 0 ? "  →" : "") + "</color>", flash);
            }
            if (r.BusMsgT > 0f)
            {
                bool two = r.BusMsg.IndexOf('\n') >= 0; var mr = new Rect(W * 0.5f - 330, RefH - (two ? 222 : 196), 660, two ? 60 : 34);
                GUI.DrawTexture(mr, tPanel);
                GUI.Label(mr, r.BusMsg, center);
            }
            if (bus.EngineOn && bus.LowAir && (Time.time % 1f) < 0.6f)
                GUI.Label(new Rect(W * 0.5f - 300, 160, 600, 40), "<color=#ff4a3a><b>⚠ 공기압 부족 — 대기하세요</b></color>", centerBig);
            if (!bus.Belt && (Time.time % 1.2f) < 0.7f)
                GUI.Label(new Rect(W * 0.5f - 300, 126, 600, 34), Keys("<color=#ff6a4a>안전벨트 미착용 (B)</color>"), center);

            string bottomBar;
            if (GamePad.Active)
                bottomBar = auto
                    ? GamePad.Start + " 일시정지 · 십자키 ↑↓ P-R-N-D 변속 · " + GamePad.RB + "+X/Y/A 전조등/상향/와이퍼 · R3 시점 · L3 핸들 정렬"
                    : GamePad.Start + " 일시정지 · 오른쪽 스틱 ↓ 클러치 · " + GamePad.RB + "+X/Y/A 전조등/상향/와이퍼 · R3 시점 · L3 핸들 정렬";
            else
                bottomBar = auto
                    ? "F1 조작법 · Z/R/N/1 기어(P/R/N/D) · P 주차브레이크 · L/K 전조등/상향 · J 와이퍼 · C 시점 · G 길 안내 · Backspace 다시 · Esc 메뉴"
                    : "F1 조작법 · Shift 클러치 · L/K 전조등/상향 · J 와이퍼 · C 시점 · V 미러 · M 탑뷰 · G 길 안내 · Backspace 다시 · Esc 메뉴";
            GUI.Label(new Rect(W * 0.5f - 480, RefH - 22, 960, 20), "<color=#cccccc>" + bottomBar + "</color>", label);
        }

        void Mirror(Rect rc, Texture tex, string name, bool flip)
        {
            GUI.DrawTexture(new Rect(rc.x - 3, rc.y - 3, rc.width + 6, rc.height + 6), tPanelDark);
            if (tex != null) GUI.DrawTextureWithTexCoords(rc, tex, flip ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1));
            GUI.DrawTexture(new Rect(rc.x, rc.y, rc.width, 24), tPanel);
            GUI.Label(new Rect(rc.x, rc.y + 2, rc.width, 20), name, label);
        }

        void DrawDash(BusController bus)
        {
            float w = 900, h = 126;
            float x0 = (W - w) * 0.5f, y0 = RefH - h - 26;
            GUI.DrawTexture(new Rect(x0, y0, w, h), tPanel);

            // 속도 & RPM
            GUI.Label(new Rect(x0 + 10, y0 + 2, 160, 56), bus.SpeedKmh.ToString("0"), huge);
            string dir = bus.Speed < -0.05f ? " (후진)" : "";
            GUI.Label(new Rect(x0 + 10, y0 + 58, 160, 18), "km/h" + dir, label);
            float rpm = bus.Rpm;
            float maxGaugeRpm = Mathf.Max(2800f, bus.Spec.MaxRpm);
            float redline = bus.Spec.HasAirBrake ? 2300f : 3800f;
            Bar(new Rect(x0 + 20, y0 + 84, 140, 12), rpm / maxGaugeRpm, rpm > redline ? tFillR : tFillG);
            GUI.Label(new Rect(x0 + 10, y0 + 100, 160, 18), rpm.ToString("0") + " rpm", label);

            // 기어 (자동은 P-R-N-D 슬롯 표시 포함)
            var gr = new Rect(x0 + 182, y0 + 10, 88, 84);
            GUI.DrawTexture(gr, tOff);
            GUI.Label(gr, bus.GearName, huge);
            if (bus.Spec.AutoTransmission)
            {
                string[] slots = { "P", "R", "N", "D" };
                for (int i = 0; i < 4; i++)
                {
                    var sr = new Rect(gr.x + i * 22f, gr.yMax + 4, 20f, 18f);
                    GUI.DrawTexture(sr, bus.AutoSlot == i ? tFillA : tOff);
                    GUI.Label(sr, slots[i], label);
                }
            }
            else
            {
                GUI.Label(new Rect(gr.x, gr.yMax + 6, gr.width, 18), "기어", label);
            }

            // 중앙 상단: 대형버스는 공기압 게이지, 1·2종 보통은 등화·와이퍼·변속 상태바
            if (bus.Spec.HasAirBrake)
            {
                GUI.Label(new Rect(x0 + 286, y0 + 5, 220, 18), "공기압 " + bus.AirBar.ToString("0.0") + " bar", label);
                Bar(new Rect(x0 + 286, y0 + 27, 220, 10), bus.AirBar / 10f, bus.LowAir ? tFillR : tFillB);
                GUI.DrawTexture(new Rect(x0 + 286 + 220 * 0.55f, y0 + 23, 2, 18), tWhite);
            }
            else
            {
                string vehTag = (bus.Spec.Style == VehicleStyle.Truck ? "1톤 트럭" : "승용차") + " · " + (bus.Spec.AutoTransmission ? "자동(P-R-N-D)" : "수동 5단");
                GUI.Label(new Rect(x0 + 286, y0 + 8, 220, 22), "<color=#b8d8ff>" + vehTag + "</color>", label);
            }

            // 표시등 8칸
            bool blink = bus.BlinkOn;
            float lx = x0 + 286, ly = y0 + 44;
            Lamp(new Rect(lx, ly, 52, 32), "◀", (bus.LeftSignal || bus.Hazard) && blink, tFillG);
            Lamp(new Rect(lx + 56, ly, 52, 32), "▶", (bus.RightSignal || bus.Hazard) && blink, tFillG);
            Lamp(new Rect(lx + 112, ly, 52, 32), "비상", bus.Hazard && blink, tFillR);
            Lamp(new Rect(lx + 168, ly, 52, 32), "주차P", bus.ParkingBrake, tFillR);
            Lamp(new Rect(lx, ly + 38, 52, 32), "시동", bus.EngineOn, tFillG);
            Lamp(new Rect(lx + 56, ly + 38, 52, 32), "벨트", bus.Belt, tFillG);
            if (bus.Spec.HasAirBrake)
            {
                Lamp(new Rect(lx + 112, ly + 38, 52, 32), "배기", bus.ExhaustBrake, tFillA);
                Lamp(new Rect(lx + 168, ly + 38, 52, 32), "고정", bus.ClutchHold, tFillA);
            }
            else
            {
                string beamTxt = bus.Headlight ? (bus.HighBeam ? "상향" : "전조") : "전조";
                Lamp(new Rect(lx + 112, ly + 38, 52, 32), beamTxt, bus.Headlight, bus.HighBeam ? tFillB : tFillG);
                Lamp(new Rect(lx + 168, ly + 38, 52, 32), "와이퍼", bus.Wiper, tFillA);
            }

            // 핸들
            var wc = new Rect(x0 + 548, y0 + 6, 92, 92);
            Matrix4x4 m = GUI.matrix;
            float sFactor = Mathf.Min(Screen.height / 900f, Screen.width / MinW);
            GUIUtility.RotateAroundPivot(bus.SteerWheelDeg, wc.center * sFactor);
            GUI.DrawTexture(wc, tRing);
            GUI.matrix = m;
            float turns = bus.SteerWheelDeg / 360f;
            string side = turns < -0.02f ? "좌 " : (turns > 0.02f ? "우 " : "");
            GUI.Label(new Rect(wc.x - 20, wc.yMax + 3, wc.width + 40, 18), "핸들 " + side + Mathf.Abs(turns).ToString("0.00") + "바퀴", label);

            // 페달 (자동변속기는 클러치 막대 숨김, 브레이크·가속 2페달 표시)
            float px = x0 + 694;
            if (bus.Spec.AutoTransmission)
            {
                VBar(new Rect(px + 28, y0 + 10, 56, 84), bus.BrakePedal, tFillR, "브레이크");
                VBar(new Rect(px + 128, y0 + 10, 48, 84), bus.Throttle, tFillG, "가속");
            }
            else
            {
                VBar(new Rect(px, y0 + 10, 36, 84), bus.ClutchPedal, bus.ClutchPedal > 0.3f && bus.ClutchPedal < 0.8f ? tFillA : tFillB, "클러치");
                foreach (float bite in new[] { BusController.BiteLow, BusController.BiteHigh })
                    GUI.DrawTexture(new Rect(px - 5, y0 + 94 - 84 * bite, 46, 2), tFillA);
                VBar(new Rect(px + 75, y0 + 10, 36, 84), bus.BrakePedal, tFillR, "브레이크");
                VBar(new Rect(px + 150, y0 + 10, 36, 84), bus.Throttle, tFillG, "가속");
            }
        }

        // ───────────────── 결과 ─────────────────
        void DrawResult()
        {
            var ex = r.Exam;
            float w = 760, h = 600;
            var rc = new Rect((W - w) * 0.5f, (RefH - h) * 0.5f, w, h);
            GUI.DrawTexture(rc, tPanelDark);
            bool pass = ex.Passed;
            GUI.Label(new Rect(rc.x, rc.y + 18, w, 68), pass ? "<color=#7dff9a>합 격</color>" : "<color=#ff5a4a>불 합 격</color>", huge);
            GUI.Label(new Rect(rc.x, rc.y + 92, w, 38), LicenseSpec.TabName(r.License) + " · " + ex.Score + "점 (80점 이상 합격) · " + Clock(ex.TimeUsed) + " / " + Clock(ex.TimeLimit), big);
            if (!pass && ex.FailReason.Length > 0)
                GUI.Label(new Rect(rc.x + 30, rc.y + 136, w - 60, 30), "<color=#ff9a8a>" + ex.FailReason + "</color>", center);
            GUI.Label(new Rect(rc.x + 40, rc.y + 176, w - 80, 24), "<b>감점·실격 내역</b>", body);
            int i0 = Mathf.Max(0, ex.Log.Count - 13);
            for (int i = i0; i < ex.Log.Count; i++)
            {
                var e = ex.Log[i];
                string pts = e.Points < 0 ? "실격" : "-" + e.Points;
                GUI.Label(new Rect(rc.x + 40, rc.y + 206 + (i - i0) * 24, w - 80, 24), Clock(e.Time) + "   " + pts + "   " + e.Text, small);
            }
            if (ex.Log.Count == 0) GUI.Label(new Rect(rc.x + 40, rc.y + 206, w - 80, 24), "감점 없음 — 완벽합니다!", small);
            if (Btn(new Rect(rc.x + 60, rc.yMax - 70, 300, 50), "다시 시험", btn)) r.StartExam();
            if (Btn(new Rect(rc.xMax - 360, rc.yMax - 70, 300, 50), "메뉴로", btn)) r.GoMenu();
        }

        // ───────────────── 도움말 ─────────────────
        void DrawHelp()
        {
            bool auto = r.Bus != null && r.Bus.Spec.AutoTransmission;
            bool large = r.License == LicenseKind.Class1Large;
            float w = 920, h = 660;
            var rc = new Rect((W - w) * 0.5f, (RefH - h) * 0.5f, w, h);
            GUI.DrawTexture(rc, tPanelDark);
            GUI.Label(new Rect(rc.x, rc.y + 14, w, 40),
                (GamePad.Active ? "패드 조작법 — " : "키보드 조작법 — ") + LicenseSpec.TabName(r.License) +
                (GamePad.Active ? " (" + GamePad.East + " 닫기)" : " (F1 닫기)"), title);

            if (GamePad.Active)
            {
                string pl =
                    "<b>페달·핸들</b>\n" +
                    GamePad.RT + "  가속 페달 (당긴 만큼)\n" +
                    GamePad.LT + "  브레이크 페달 (당긴 만큼)\n" +
                    "왼쪽 스틱 ←→  핸들 (기울인 만큼 감김, 놓으면 풀림)\n" +
                    "왼쪽 스틱 누르기(L3)  핸들 똑바로 정렬\n\n" +
                    (auto
                        ? "<b>자동변속기 (P - R - N - D)</b>\n" +
                          "십자키 ↑ / ↓  레버 한 칸씩 이동 (P ↔ R ↔ N ↔ D)\n" +
                          "※ P에서 빼거나 R↔D 전환 시 브레이크(" + GamePad.LT + ")를 밟고 조작\n" +
                          "※ D단에서 브레이크를 떼면 천천히 전진(크리프 주행)\n\n"
                        : "<b>클러치 & 수동변속</b>\n" +
                          "오른쪽 스틱 ↓  당긴 만큼 클러치 밟힘 (반클러치)\n" +
                          GamePad.LB + "  클러치 끝까지 밟기 · " + GamePad.RB + "  클러치 위치 고정\n" +
                          "십자키 ↑ / ↓  클러치 끝까지 밟고 기어 한 단씩 (R-N-1-2…)\n\n") +
                    "<b>화면 시점</b>\n" +
                    "오른쪽 스틱 ←→ 둘러보기 · 누르기(R3) 시점 변경\n" +
                    GamePad.Start + "  시험 시작 / 일시정지";

                string pr =
                    "<b>차량 스위치</b>\n" +
                    GamePad.West + "  시동 켜기/끄기\n" +
                    GamePad.North + "  안전벨트 착용/해제\n" +
                    GamePad.South + "  주차(사이드)브레이크 체결/해제\n" +
                    GamePad.East + "  비상점멸등\n" +
                    "십자키 ← / →  좌·우 방향지시등(깜빡이)\n\n" +
                    "<b>운전장치 조작 (전조등·와이퍼)</b>\n" +
                    GamePad.RB + " + " + GamePad.West + "  전조등(하향등) 켜기/끄기\n" +
                    GamePad.RB + " + " + GamePad.North + "  상향등 전환\n" +
                    GamePad.RB + " + " + GamePad.South + "  와이퍼 켜기/끄기\n\n" +
                    "<b>출발 요약</b>\n" +
                    (large
                        ? GamePad.LB + " 밟고 " + GamePad.West + " 시동 → " + GamePad.North + " 벨트 → 공기압 5.5bar↑\n→ 2단 → 십자키 ← 깜빡이 → " + GamePad.South + " 주차브레이크 해제 → 반클러치 출발"
                        : (auto
                            ? "P단에서 " + GamePad.West + " 시동 → " + GamePad.North + " 벨트 → " + GamePad.Start + " 기기조작 완료\n→ " + GamePad.LT + " 밟고 D단 → 십자키 ← 깜빡이 → " + GamePad.South + " 주차브레이크 해제 → 출발"
                            : GamePad.LB + " 밟고 " + GamePad.West + " 시동 → " + GamePad.North + " 벨트 → " + GamePad.Start + " 기기조작 완료\n→ 1단 → 십자키 ← 깜빡이 → " + GamePad.South + " 주차브레이크 해제 → 반클러치 출발"));

                GUI.Label(new Rect(rc.x + 40, rc.y + 68, w * 0.5f - 45, h - 84), pl, body);
                GUI.Label(new Rect(rc.x + w * 0.5f + 15, rc.y + 68, w * 0.5f - 45, h - 84), pr, body);
                return;
            }

            string left =
                "<b>페달·핸들</b>\n" +
                "W / ↑  가속 페달\n" +
                "S / ↓  브레이크 페달\n" +
                "A · D / ← · →  핸들 (둘 다 누르면 잡고 있기, 놓으면 풀림)\n" +
                (auto
                    ? "\n<b>자동변속기 (클러치 없음)</b>\n" +
                      "Z  주차단(P)   ·   R  후진(R)\n" +
                      "N 또는 0  중립(N)   ·   1  주행(D)\n" +
                      "※ P에서 빼거나 R↔D 전환 시 브레이크(S)를 밟고 변속\n\n"
                    : "Left Shift  클러치 밟기 (떼면 천천히 올라옴)\n" +
                      "Left Ctrl  클러치 위치 고정 (반클러치 유지)\n\n" +
                      "<b>수동변속 (클러치를 끝까지 밟고)</b>\n" +
                      (large ? "1~6 전진 기어" : "1~5 전진 기어") + " · R 후진 · N(또는 0) 중립\n\n") +
                "<b>스위치·운전장치</b>\n" +
                "I 시동 · P 주차(사이드)브레이크 · B 안전벨트\n" +
                "Q 좌측 깜빡이 · E 우측 깜빡이 · H 비상등\n" +
                "L 전조등(하향) · K 상향등 전환 · J 와이퍼" +
                (large ? " · X 배기브레이크" : "");

            string right =
                "<b>화면·진행</b>\n" +
                "C 시점(운전석 / 3인칭 / 위) · V 미러 · M 탑뷰 · G 길 안내\n" +
                "마우스 우클릭 드래그: 둘러보기 · 휠: 확대\n" +
                "F11 전체 화면 / 창 모드 (테두리 드래그 크기 조절)\n" +
                "Enter 시험 시작 · Backspace 다시 · Esc 메뉴\n\n" +
                "<b>출발 및 주의사항</b>\n" +
                (large
                    ? "1. 클러치 밟고 시동(I) · 벨트(B) → 공기압 5.5bar↑ 대기\n2. 2단 변속 → 좌측 깜빡이(Q) → 주차브레이크 해제(P)\n3. 반클러치로 출발, 차로 진입 후 깜빡이 소등\n"
                    : (auto
                        ? "1. P단에서 시동(I) · 벨트(B) → Enter로 기기조작 2항목 수행\n2. 브레이크(S) 밟고 D단(1) → 좌측 깜빡이(Q) → 주차브레이크 해제(P)\n3. 브레이크를 떼면 스르륵 출발, 차로 진입 후 깜빡이 소등\n"
                        : "1. 클러치 밟고 시동(I) · 벨트(B) → Enter로 기기조작 2항목 수행\n2. 1단 변속 → 좌측 깜빡이(Q) → 주차브레이크 해제(P)\n3. 반클러치로 부드럽게 출발, 차로 진입 후 깜빡이 소등\n")) +
                "\n<b>실격 주의</b>: 안전벨트 미착용, 연석 접촉·승월, 구조물 충돌, 직각주차 확인선 미접촉·경사로 미정지" +
                (large ? ", 중앙선을 넘어감" : ", 신호 위반, 가속코스 미변속(수동)\n<b>차로 준수</b>: 중앙선·차선·길가장자리선에 바퀴가 닿을 때마다 -15점");

            GUI.Label(new Rect(rc.x + 40, rc.y + 68, w * 0.5f - 45, h - 84), left, body);
            GUI.Label(new Rect(rc.x + w * 0.5f + 15, rc.y + 68, w * 0.5f - 45, h - 84), right, body);
        }
    }
}
