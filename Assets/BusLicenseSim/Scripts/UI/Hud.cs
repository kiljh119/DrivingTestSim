using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 화면: 응시표 모양의 메뉴, 주행 중 표시, 결과표, 조작법, 설정. 기준 해상도 높이 900.
    /// 모양의 바탕은 시험장에서 보는 것들이다: 종이 서식(괘선·체크·붉은 도장), 파란 도로 안내표지, 시험차의 노란색.
    /// </summary>
    public class Hud
    {
        readonly SimRoot r;
        float W, RefH = 900f;
        const float MinW = 1340f;

        static Color Rgb(int v, float a = 1f) { return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, a); }
        static readonly Color Paper = Rgb(0xF3F0E6), Ink = Rgb(0x1E1D1A), Soft = Rgb(0x6A665B), Rule = Rgb(0xB9B3A2), Mark = Rgb(0xFFDF5E), Red = Rgb(0xC3301C), Sign = Rgb(0x0B4EA2), Night = Rgb(0x17181A), Green = Rgb(0x2C9A4B), Amber = Rgb(0xF0A21A), Faint = Rgb(0xE6E1D2);

        public Hud(SimRoot root) { r = root; }

        // ───────────────── 그리기 도우미 ─────────────────
        static void Fill(Rect rc, Color c) { if (Event.current.type != EventType.Repaint) return; var o = GUI.color; GUI.color = c; GUI.DrawTexture(rc, Texture2D.whiteTexture); GUI.color = o; }
        static void Frame(Rect rc, float t, Color c) { Fill(new Rect(rc.x, rc.y, rc.width, t), c); Fill(new Rect(rc.x, rc.yMax - t, rc.width, t), c); Fill(new Rect(rc.x, rc.y, t, rc.height), c); Fill(new Rect(rc.xMax - t, rc.y, t, rc.height), c); }
        static void HLine(float x, float y, float w, Color c, float t = 1f) { Fill(new Rect(x, y, w, t), c); }
        static void VLine(float x, float y, float h, Color c, float t = 1f) { Fill(new Rect(x, y, t, h), c); }
        void Sheet(Rect rc) { Fill(new Rect(rc.x + 3, rc.y + 4, rc.width, rc.height), new Color(0, 0, 0, 0.28f)); Fill(rc, Paper); }

        readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
        GUIStyle St(int size, TextAnchor a, bool bold, bool wrap)
        {
            int key = size * 64 + (int)a * 4 + (bold ? 2 : 0) + (wrap ? 1 : 0); GUIStyle s;
            if (styles.TryGetValue(key, out s)) return s;
            s = new GUIStyle { font = MeshKit.Font, fontSize = size, alignment = a, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, wordWrap = wrap, richText = true, clipping = TextClipping.Overflow }; s.normal.textColor = Color.white;
            styles[key] = s; return s;
        }
        void Txt(Rect rc, string t, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false, bool wrap = false) { var o = GUI.contentColor; GUI.contentColor = c; GUI.Label(rc, t, St(size, a, bold, wrap)); GUI.contentColor = o; }
        float Tall(string t, int size, float w, bool bold = false) { return St(size, TextAnchor.UpperLeft, bold, true).CalcHeight(new GUIContent(t), w); }
        float Wide(string t, int size, bool bold = false) { return St(size, TextAnchor.UpperLeft, bold, false).CalcSize(new GUIContent(t)).x; }

        static readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        /// <summary>꺾인 선으로 그리는 흰 그림(알파). 색은 GUI.color 로 입힌다.</summary>
        static Texture2D Art(string key, float width, params float[][] lines)
        {
            Texture2D t; if (art.TryGetValue(key, out t) && t != null) return t;
            t = MeshTools.MakeTex(128, 128, (u, v) =>
            {
                float d = 9f; var p = new Vector2(u, v);
                foreach (var l in lines) for (int i = 2; i < l.Length; i += 2)
                {
                    Vector2 a = new Vector2(l[i - 2], l[i - 1]), e = new Vector2(l[i], l[i + 1]) - a; float q = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-6f, e.sqrMagnitude)); d = Mathf.Min(d, (p - a - e * q).magnitude);
                }
                return new Color(1, 1, 1, Mathf.Clamp01((width * 0.5f - d) * 70f + 0.5f));
            }, false);
            art[key] = t; return t;
        }
        static Texture2D ArrowArt(int dir)
        {
            if (dir == 0) return Art("a0", 0.13f, new[] { .5f, .1f, .5f, .86f }, new[] { .24f, .62f, .5f, .88f, .76f, .62f });
            return dir < 0 ? Art("a-", 0.13f, new[] { .74f, .1f, .74f, .62f, .2f, .62f }, new[] { .40f, .40f, .18f, .62f, .40f, .84f }) : Art("a+", 0.13f, new[] { .26f, .1f, .26f, .62f, .8f, .62f }, new[] { .60f, .40f, .82f, .62f, .60f, .84f });
        }
        static Texture2D CheckArt { get { return Art("chk", 0.13f, new[] { .10f, .52f, .36f, .18f, .92f, .92f }); } }
        static Texture2D Tri(bool left) { return left ? Art("tl", 0.30f, new[] { .62f, .24f, .30f, .5f, .62f, .76f, .62f, .24f }, new[] { .6f, .5f, .86f, .5f }) : Art("tr", 0.30f, new[] { .38f, .24f, .70f, .5f, .38f, .76f, .38f, .24f }, new[] { .4f, .5f, .14f, .5f }); }
        static void Pic(Rect rc, Texture t, Color c) { if (Event.current.type != EventType.Repaint) return; var o = GUI.color; GUI.color = c; GUI.DrawTexture(rc, t); GUI.color = o; }

        static Texture2D ring;
        static Texture2D Ring
        {
            get
            {
                if (ring != null) return ring;
                return ring = MeshTools.MakeTex(160, 160, (u, v) =>
                {
                    float x = u * 2 - 1, y = v * 2 - 1, d = Mathf.Sqrt(x * x + y * y), a = 0f;
                    a = Mathf.Max(a, Mathf.Clamp01((0.10f - Mathf.Abs(d - 0.87f)) * 60f)); if (d < 0.86f) { a = Mathf.Max(a, Mathf.Clamp01((0.055f - Mathf.Abs(y)) * 60f)); if (y < 0) a = Mathf.Max(a, Mathf.Clamp01((0.06f - Mathf.Abs(x)) * 60f)); }
                    a = Mathf.Max(a, Mathf.Clamp01((0.23f - d) * 60f));
                    bool top = y > 0.74f && Mathf.Abs(x) < 0.09f; return top ? new Color(1f, 0.64f, 0.1f, a) : new Color(1, 1, 1, a);
                }, false);
            }
        }
        static Texture2D stamp;
        /// <summary>고무도장: 이중 네모 테두리, 잉크가 고르지 않게 묻은 자국.</summary>
        static Texture2D StampArt
        {
            get
            {
                if (stamp != null) return stamp;
                return stamp = MeshTools.MakeTex(512, 256, (u, v) =>
                {
                    float x = Mathf.Min(u, 1 - u) * 2f, y = Mathf.Min(v, 1 - v), d = Mathf.Min(x, y), n = MeshTools.Noise(u, v, 40, 5) * 0.6f + MeshTools.Noise(u, v, 130, 6) * 0.4f;
                    float a = d > 0.02f && d < 0.055f || d > 0.075f && d < 0.088f ? 1f : 0f; return new Color(1, 1, 1, a * Mathf.Clamp01(1.35f - n * 0.9f));
                }, false);
            }
        }

        // ───────────────── 패드로 고르기 ─────────────────
        readonly List<Rect> rects = new List<Rect>(), drawn = new List<Rect>();
        int sel; bool confirm, stickHeld, btnEnabled = true, toStart; object screenKey;

        public void Navigate()
        {
            confirm = false;
            object key = r.ShowSettings ? (object)"set" : r.ShowPhone ? (object)"phone" : r.St;
            if (!Equals(key, screenKey))
            {
                screenKey = key;
                sel = 0; toStart = r.St == SimRoot.State.Menu && !r.ShowPhone && !r.ShowSettings; // 메뉴에서는 '시험 시작'이 먼저 골라져 있다(위 = 종목, 오른쪽 = 과제 연습). 차례는 한 번 그려 봐야 안다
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
                    // 버튼 크기가 제각각이라 가장자리 사이의 거리로 잰다
                    Rect a = rects[sel], b = rects[i]; Vector2 v = b.center - a.center;
                    float along = Vector2.Dot(v, d), side = d.x != 0 ? Mathf.Max(0f, Mathf.Max(b.yMin - a.yMax, a.yMin - b.yMax)) + Mathf.Abs(v.y) * 0.2f : Mathf.Max(0f, Mathf.Max(b.xMin - a.xMax, a.xMin - b.xMax)) + Mathf.Abs(v.x) * 0.2f;
                    if (i != sel && along > 5f && along + side * 4f < bd) { bd = along + side * 4f; best = i; }
                }
                if (best >= 0) sel = best;
            }
            if (GamePad.Pressed(Pad.South)) confirm = true;
        }

        /// <summary>누를 수 있는 자리. 모양은 부르는 쪽에서 그리고, 여기서는 형광펜 강조(마우스가 올라갔거나 패드로 고른 것)만 알려 준다.</summary>
        bool Hit(Rect rc, out bool hot)
        {
            bool rep = Event.current.type == EventType.Repaint; int i = drawn.Count; if (rep) drawn.Add(rc);
            bool on = i == sel && GamePad.Active && btnEnabled; hot = rep && (on || (btnEnabled && !GamePad.Active && rc.Contains(Event.current.mousePosition)));
            bool hit = GUI.Button(rc, GUIContent.none, GUIStyle.none) && btnEnabled;
            if (rep && on && confirm) { confirm = false; return true; }
            return hit;
        }

        /// <summary>먹색 단추(주된 동작).</summary>
        bool Solid(Rect rc, string t, int size = 22)
        {
            bool hot, hit = Hit(rc, out hot); Fill(rc, hot ? Mark : Ink); if (hot) Frame(rc, 2, Ink); Txt(rc, t, size, hot ? Ink : Paper, TextAnchor.MiddleCenter, true); return hit;
        }
        /// <summary>괘선 칸 단추.</summary>
        bool Cell(Rect rc, string t, bool on = false, int size = 16)
        {
            bool hot, hit = Hit(rc, out hot); if (hot) Fill(rc, Mark); else if (on) Fill(rc, Ink); Frame(rc, 1, Ink); Txt(rc, t, size, on && !hot ? Paper : Ink, TextAnchor.MiddleCenter, on); return hit;
        }

        static string Clock(float t) { int s = Mathf.Max(0, Mathf.FloorToInt(t)); return (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); }

        public void Draw()
        {
            float scale = Mathf.Max(0.05f, Mathf.Min(Screen.height / 900f, Screen.width / MinW));
            W = Screen.width / scale; RefH = Screen.height / scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            bool repaint = Event.current.type == EventType.Repaint;
            if (repaint) drawn.Clear();
            btnEnabled = !r.ShowHelp;
            if (r.St != SimRoot.State.Menu) DrawDriving();
            if (r.ShowSettings && r.St != SimRoot.State.Driving) DrawSettings();
            else if (r.St == SimRoot.State.Paused) DrawPause();
            else if (r.St == SimRoot.State.Menu) { if (r.ShowPhone) DrawPhone(); else DrawMenu(); }
            else if (r.St == SimRoot.State.Result) DrawResult();
            if (repaint)
            {
                if (toStart) { if (menuStart >= 0) sel = menuStart; toStart = false; }
                else if (drawn.Count != rects.Count && sel < rects.Count && drawn.Count > 0) // 단추 수가 바뀌어도(1종 대형은 도로주행 단추가 없다) 고른 자리를 지킨다
                {
                    Vector2 c = rects[sel].center; int near = 0; for (int i = 1; i < drawn.Count; i++) if ((drawn[i].center - c).sqrMagnitude < (drawn[near].center - c).sqrMagnitude) near = i; sel = near;
                }
                rects.Clear(); rects.AddRange(drawn);
            }
            if (r.ShowHelp) DrawHelp();
        }

        // ───────────────── 메뉴: 응시표 ─────────────────
        static readonly LicenseKind[] AllLicenses = { LicenseKind.Class1Large, LicenseKind.Class1Manual, LicenseKind.Class1Auto, LicenseKind.Class2Manual, LicenseKind.Class2Auto };
        static readonly string[] CarOf = { "대형버스, 수동 6단", "1톤 트럭, 수동 5단", "1톤 트럭, 자동", "승용차, 수동 5단", "승용차, 자동" };

        static readonly Dictionary<string, string> CourseWay = new Dictionary<string, string>
        {
            { "A", "시험장 → 도현마을 → 구갈지구대 유턴 → 기흥역 → 강남대지하차도 → 어정사거리" },
            { "B", "어정사거리 → 구갈사거리 → 강남대지하차도 → 기흥역 → 구갈지구대 유턴 → 시험장" },
            { "C", "시험장 → 기흥역 → 유턴 → 시험장사거리 유턴 → 구갈지구대 유턴 → 시험장" },
            { "D", "시험장 → 용구대로 → 구성사거리 유턴 → 신갈중 유턴 → 기흥구청입구 유턴 → 시험장" },
        };
        static readonly string[] TrafficNames = { "없음", "적게", "보통", "많이" }, MannerNames = { "잘 비켜 줌", "보통", "잘 안 비켜 줌" };
        int menuStart = -1; // 패드로 처음 고를 단추('시험 시작')의 차례

        void DrawMenu()
        {
            bool road = r.RoadMode, roadOk = LicenseSpec.IsRegular(r.License); var tasks = r.Course.Tasks; int count = tasks.Count + 1;
            float h = 760f, gap = 22f, w1 = 600f, w2 = 430f, y = (RefH - h) * 0.5f, x = Mathf.Clamp((W - w1 - w2 - gap) * 0.5f, 40f, 72f); // 왼쪽에 붙여 코스가 보이게 한다
            // ── 왼쪽: 응시표
            var a = new Rect(x, y, w1, h); Sheet(a); float px = a.x + 34, pw = a.width - 68;
            Txt(new Rect(px, a.y + 24, pw, 20), road ? "자동차운전면허 도로주행시험 (연습용)" : "자동차운전면허 장내기능시험 (연습용)", 15, Soft);
            Txt(new Rect(px, a.y + 44, pw, 52), "응 시 표", 40, Ink, TextAnchor.MiddleLeft, true);
            Txt(new Rect(px, a.y + 64, pw, 30), r.Bus.Spec.CarNo + "호차", 22, Ink, TextAnchor.MiddleRight, true);
            HLine(px, a.y + 104, pw, Ink, 2);
            // 1) 시험 종류: 장내기능 / 도로주행
            float ky = a.y + 116, kw = (pw - 8f) * 0.5f;
            Txt(new Rect(px, ky, pw, 20), "1. 시험 종류", 14, Soft);
            if (Cell(new Rect(px, ky + 22, kw, 46), "장내기능시험", !road, 18) && road) r.SetRoad(false);
            var rb = new Rect(px + kw + 8f, ky + 22, kw, 46);
            if (roadOk) { if (Cell(rb, "도로주행시험 (용인)", road, 18) && !road) r.SetRoad(true); }
            else { Frame(rb, 1, Rule); Txt(rb, "도로주행 (1종 대형은 없음)", 15, Soft, TextAnchor.MiddleCenter); }
            // 2) 면허 종류
            float ty = ky + 84; const float rh = 44f;
            Txt(new Rect(px, ty, pw, 20), "2. 면허 종류", 14, Soft); ty += 22;
            for (int i = 0; i < AllLicenses.Length; i++)
            {
                var lk = AllLicenses[i]; bool cur = lk == r.License, hot; var rc = new Rect(px, ty + i * rh, pw, rh); bool hit = Hit(rc, out hot);
                if (hot) Fill(rc, Mark); else if (cur) Fill(rc, Faint);
                var bx = new Rect(rc.x + 14, rc.y + 13, 18, 18); Frame(bx, 1.5f, Ink); if (cur) Pic(new Rect(bx.x - 1, bx.y - 9, 28, 28), CheckArt, Red);
                Txt(new Rect(rc.x + 50, rc.y, 250, rh), LicenseSpec.TabName(lk), 19, Ink, TextAnchor.MiddleLeft, cur);
                Txt(new Rect(rc.x + 300, rc.y, pw - 314, rh), CarOf[i] + (road && !LicenseSpec.IsRegular(lk) ? " · 장내기능만" : ""), 15, cur ? Ink : Soft, TextAnchor.MiddleRight);
                HLine(px, rc.yMax, pw, Rule); if (hit) r.SetLicense(lk);
            }
            float iy = ty + rh * 5 + 14; float c3 = pw / 3f;
            string[] k3 = { road ? "코스" : "코스 길이", "합격 점수", road ? "출발" : "과제" };
            string[] v3 = { road ? SimRoot.RoadCourseName + "코스 " + (r.Course.RouteLength / 1000f).ToString("0.0") + "km" : "약 " + Mathf.RoundToInt(r.Course.RouteLength / 10f) * 10 + "m", (road ? "70" : "80") + "점 이상", road ? (SimRoot.RoadCourseName == "B" ? "어정사거리" : "시험장 안") : tasks.Count + "개, 돌발 1회" };
            for (int i = 0; i < 3; i++) { Txt(new Rect(px + c3 * i + 2, iy, c3, 20), k3[i], 14, Soft); Txt(new Rect(px + c3 * i + 2, iy + 20, c3, 28), v3[i], 20, Ink, TextAnchor.MiddleLeft, true); if (i > 0) VLine(px + c3 * i - 14, iy + 3, 42, Rule); }
            if (Event.current.type == EventType.Repaint) menuStart = drawn.Count;
            if (Solid(new Rect(px, iy + 62, pw, 62), road ? SimRoot.RoadCourseName + "코스 시험 시작" : "시험 시작", 25)) r.StartExam();
            Txt(new Rect(px, iy + 128, pw, 22), road ? "음성 안내를 따라 끝까지 달립니다. 실격하거나 70점 아래로 내려가면 바로 끝납니다." : "처음부터 끝까지 달립니다. 실격하거나 80점 아래로 내려가면 바로 끝납니다.", 14, Soft);
            float by = iy + 160; float cw = pw / 3f;
            if (Cell(new Rect(px, by, cw - 4, 40), "조작법")) r.ShowHelp = true;
            if (Cell(new Rect(px + cw + 2, by, cw - 4, 40), "설정")) r.ShowSettings = true;
            int dev = PhoneDash.Devices; if (Cell(new Rect(px + cw * 2 + 4, by, cw - 4, 40), dev > 0 ? "폰 " + dev + "대 연결됨" : "폰을 계기판으로")) { r.ShowPhone = true; PhoneDash.Start(); }
            if (Cell(new Rect(px, by + 47, cw * 1.5f - 2, 40), Screen.fullScreen ? "창으로 보기" : "전체 화면으로 보기")) r.ToggleFullscreen();
            if (Cell(new Rect(px + cw * 1.5f + 4, by + 47, cw * 1.5f - 4, 40), "끝내기")) r.Quit();
            Txt(new Rect(px, a.yMax - 40, pw, 32), GamePad.Connected ? GamePad.Name + (GamePad.Name.Contains("패드") ? "" : " 패드") + " 연결됨. 십자키로 고르고 " + GamePad.South + " 버튼으로 누릅니다." : "고른 시험·면허·코스는 다음에 켤 때도 그대로 남습니다.", 13, Soft, TextAnchor.MiddleLeft, false, true);
            // ── 오른쪽
            if (road) DrawRoadSide(new Rect(a.xMax + gap, y, w2, h), tasks.Count);
            else
            {
                var b = new Rect(a.xMax + gap, y, w2, Mathf.Min(h, 116f + count * 46f)); Sheet(b); float qx = b.x + 26, qw = b.width - 52;
                Txt(new Rect(qx, b.y + 26, qw, 34), "과제별 연습", 24, Ink, TextAnchor.MiddleLeft, true); Txt(new Rect(qx, b.y + 60, qw, 40), "감점과 실격을 알려 주기만 하고 계속 달립니다.", 14, Soft, TextAnchor.UpperLeft, false, true);
                HLine(qx, b.y + 90, qw, Ink, 2); float lh = Mathf.Min(46f, (b.height - 116f) / count);
                for (int i = 0; i < count; i++)
                {
                    bool hot; var rc = new Rect(qx, b.y + 92 + i * lh, qw, lh); bool hit = Hit(rc, out hot); if (hot) Fill(rc, Mark);
                    Txt(new Rect(rc.x + 4, rc.y, 30, lh), (i + 1).ToString(), 15, Soft, TextAnchor.MiddleRight); Txt(new Rect(rc.x + 48, rc.y, qw - 50, lh), i < tasks.Count ? tasks[i].Name : r.Course.Emergency.Name, 17, i < tasks.Count ? Ink : Red);
                    HLine(qx, rc.yMax, qw, Rule); if (hit) r.StartPractice(i);
                }
            }
            if (r.BusMsgT > 0f) Notice(new Vector2(x + (w1 + w2 + gap) * 0.5f, y - 36), r.BusMsg, 17);
        }

        /// <summary>도로주행일 때 오른쪽: 코스 고르기, 연습 주행, 교통량·끼워 주기.</summary>
        void DrawRoadSide(Rect b, int taskCount)
        {
            var keys = new List<string>(); var rc0 = RoadCourse.Load(); foreach (var k in new[] { "A", "B", "C", "D" }) if (rc0.Courses.ContainsKey(k)) keys.Add(k);
            Sheet(b); float qx = b.x + 26, qw = b.width - 52, cy = b.y + 26;
            Txt(new Rect(qx, cy, qw, 34), "3. 코스 고르기", 24, Ink, TextAnchor.MiddleLeft, true); cy += 40;
            Txt(new Rect(qx, cy, qw, 20), "용인운전면허시험장 도로주행 코스", 14, Soft); cy += 26; HLine(qx, cy, qw, Ink, 2); cy += 6;
            foreach (var k in keys)
            {
                bool cur = SimRoot.RoadCourseName == k, hot; var rc = new Rect(qx, cy, qw, 74); bool hit = Hit(rc, out hot);
                if (hot) Fill(rc, Mark); else if (cur) Fill(rc, Ink);
                Color fg = cur && !hot ? Paper : Ink; var S = rc0.Courses[k].S; float len = S != null && S.Length > 0 ? S[S.Length - 1] : 0f;
                Txt(new Rect(rc.x + 12, rc.y + 6, qw - 24, 28), k + "코스", 20, fg, TextAnchor.MiddleLeft, true);
                Txt(new Rect(rc.x + 12, rc.y + 6, qw - 24, 28), (len / 1000f).ToString("0.0") + " km", 15, fg, TextAnchor.MiddleRight);
                string way; CourseWay.TryGetValue(k, out way); Txt(new Rect(rc.x + 12, rc.y + 32, qw - 24, 40), way ?? "", 13, cur && !hot ? new Color(0.85f, 0.85f, 0.82f) : Soft, TextAnchor.UpperLeft, false, true);
                if (!cur) HLine(qx, rc.yMax, qw, Rule); cy += 76;
                if (hit && !cur) r.SetRoad(true, k);
            }
            cy += 10; Txt(new Rect(qx, cy, qw, 20), "연습 (계속 달림)", 14, Soft); cy += 22;
            if (Cell(new Rect(qx, cy, qw, 42), "연습 주행: 감점만 알려 줌", false, 16)) r.StartPractice(0); cy += 48;
            if (Cell(new Rect(qx, cy, qw, 42), "자유 주행: 채점 없음", false, 16)) r.StartPractice(taskCount); cy += 58;
            Txt(new Rect(qx, cy, qw, 20), "다른 차 (누를 때마다 바뀜)", 14, Soft); cy += 22; float hw = (qw - 8f) * 0.5f;
            if (Cell(new Rect(qx, cy, hw, 42), "교통량: " + TrafficNames[Options.Traffic], false, 15)) Options.Traffic = (Options.Traffic + 1) % 4;
            if (Cell(new Rect(qx + hw + 8f, cy, hw, 42), "끼워 주기: " + MannerNames[Options.Manners], false, 15)) Options.Manners = (Options.Manners + 1) % 3;
        }

        /// <summary>가운데 맞춘 짧은 알림 띠.</summary>
        void Notice(Vector2 c, string t, int size, bool warn = false)
        {
            int nl = t.IndexOf('\n'); float w = 0; foreach (var l in t.Split('\n')) w = Mathf.Max(w, Wide(l, size, true)); float h = (nl >= 0 ? 2 : 1) * size * 1.5f + 14f;
            var rc = new Rect(c.x - w * 0.5f - 20, c.y - h * 0.5f, w + 40, h); Fill(rc, warn ? Red : Night); Txt(rc, t, size, Color.white, TextAnchor.MiddleCenter, true);
        }

        Rect Centered(float w, float h) { var rc = new Rect((W - w) * 0.5f, (RefH - h) * 0.5f, w, h); Fill(new Rect(0, 0, W, RefH), new Color(0.05f, 0.05f, 0.05f, 0.45f)); Sheet(rc); return rc; }

        void DrawPause()
        {
            var now = r.Exam.Current; string tip = !r.ExamMode && now != null ? Keys(now.Hint) : ""; float tipH = tip.Length > 0 ? Tall(tip, 14, 356f) + 48f : 0f; // 연습 중에는 이 과제의 요령을 다시 볼 수 있다
            var rc = Centered(420, 398 + tipH); float x = rc.x + 32, w = rc.width - 64; if (tipH > 0f) { Txt(new Rect(x, rc.y + 378, w, 22), now.Name, 15, Ink, TextAnchor.MiddleLeft, true); Txt(new Rect(x, rc.y + 402, w, tipH), tip, 14, Soft, TextAnchor.UpperLeft, false, true); }
            Txt(new Rect(x, rc.y + 22, w, 44), "잠시 멈춤", 28, Ink, TextAnchor.MiddleLeft, true); if (r.ExamMode) Txt(new Rect(x, rc.y + 22, w, 44), Clock(r.Exam.TimeUsed), 22, Soft, TextAnchor.MiddleRight);
            HLine(x, rc.y + 72, w, Ink, 2);
            string[] t = { "계속하기", r.ExamMode ? "시험 처음부터 다시" : "이 과제 다시", "조작법", "설정", "메뉴로 나가기" };
            for (int i = 0; i < t.Length; i++)
            {
                bool hot; var q = new Rect(x, rc.y + 74 + i * 58, w, 58); bool hit = Hit(q, out hot); if (hot) Fill(q, Mark);
                Txt(new Rect(q.x + 10, q.y, w, q.height), t[i], 20, Ink, TextAnchor.MiddleLeft, i == 0); HLine(x, q.yMax, w, Rule);
                if (!hit) continue; if (i == 0) r.Resume(); else if (i == 1) r.Retry(); else if (i == 2) r.ShowHelp = true; else if (i == 3) r.ShowSettings = true; else r.GoMenu(); return;
            }
        }

        // ───────────────── 설정 ─────────────────
        int capture = -1; string captureMsg = "";
        public bool Capturing { get { return capture >= 0; } }
        public void CaptureKey()
        {
            if (GameInput.Down(K.Escape) || GamePad.Pressed(Pad.East)) { capture = -1; captureMsg = ""; return; }
            if (GameInput.Capture(Options.Acts[capture].Key)) { capture = -1; captureMsg = ""; }
        }

        void DrawSettings()
        {
            var rc = Centered(1060, 900); float x = rc.x + 38, w = rc.width - 76, y = rc.y + 24;
            Txt(new Rect(x, y, w, 40), "설정", 28, Ink, TextAnchor.MiddleLeft, true);
            if (Cell(new Rect(rc.xMax - 38 - 120, y, 120, 38), "닫기")) { r.ShowSettings = false; capture = -1; return; }
            HLine(x, y + 50, w, Ink, 2); y += 58;
            y = Choice(x, y, w, "핸들 조작", "마우스: 좌우로 움직인 만큼 감기고, 멈추면 그대로 잡고 있습니다", new[] { "키보드", "마우스" }, Options.MouseSteer ? 1 : 0, i => Options.MouseSteer = i == 1);
            y = Choice(x, y, w, "핸들 빠르기", "키보드와 마우스에 함께 적용됩니다", Options.SteerNames, Options.Steer, i => Options.Steer = i);
            y = Choice(x, y, w, "클러치", "자동: 변속과 출발 때 대신 밟아 줍니다. 실제 시험에는 없는 도움입니다", new[] { "직접 밟기", "자동" }, Options.AutoClutch ? 1 : 0, i => Options.AutoClutch = i == 1);
            y = Choice(x, y, w, "길 안내", "파란 표지와 노면의 파란 화살표", new[] { "켬", "끔" }, RouteGuide.On ? 0 : 1, i => RouteGuide.On = i == 0);
            y = Choice(x, y, w, "도로 교통량", "도로주행 코스에 다니는 다른 차의 수", RoadAI.DensityNames, Options.Traffic, i => Options.Traffic = i);
            y = Choice(x, y, w, "끼워 주기", "깜빡이를 켰을 때 옆 차로 차들이 비켜 주는 정도", RoadAI.MannerNames, Options.Manners, i => Options.Manners = i);
            y = Choice(x, y, w, "패드 진동", "", Haptics.LevelNames, Haptics.Level, i => { Haptics.Level = i; Haptics.Kick(0.6f, 0.4f, 0.4f); });
            y += 16; Txt(new Rect(x, y, w, 30), "키 바꾸기", 20, Ink, TextAnchor.MiddleLeft, true);
            Txt(new Rect(x + 110, y + 2, w, 28), capture >= 0 ? "<b>" + Options.Acts[capture].Name + "</b>에 쓸 키를 누르세요 (Esc 취소)" : "바꿀 칸을 누른 뒤 새 키를 누르세요. 숫자 키와 화살표는 항상 쓸 수 있습니다.", 14, capture >= 0 ? Red : Soft);
            if (Cell(new Rect(rc.xMax - 38 - 130, y, 130, 32), "처음 값으로", false, 14)) { GameInput.ResetKeys(); capture = -1; }
            y += 40; HLine(x, y, w, Ink, 1.5f); const int rows = 9; float cw = (w - 40) / 3f, lh = Mathf.Min(34f, (rc.yMax - 24 - y) / rows);
            for (int i = 0; i < Options.Acts.Length; i++)
            {
                var act = Options.Acts[i]; var q = new Rect(x + i / rows * (cw + 20), y + i % rows * lh, cw, lh); bool hot, hit = Hit(q, out hot); if (capture == i || hot) Fill(q, Mark);
                Txt(new Rect(q.x + 6, q.y, cw, lh), act.Name, 15, Ink); string n = capture == i ? "…" : GameInput.Name(act.Key); float kw = Mathf.Max(30, Wide(n, 14, true) + 16); Cap(new Rect(q.xMax - kw - 4, q.y + 5, kw, lh - 10), n, 14);
                HLine(q.x, q.yMax, cw, Rule); if (hit) capture = capture == i ? -1 : i;
            }
        }

        float Choice(float x, float y, float w, string name, string note, string[] opt, int cur, System.Action<int> set)
        {
            Txt(new Rect(x, y, 130, 48), name, 18, Ink, TextAnchor.MiddleLeft, true); Txt(new Rect(x + 130, y, 500, 48), note, 14, Soft); float ow = 92f, ox = x + w - ow * opt.Length;
            for (int i = 0; i < opt.Length; i++) if (Cell(new Rect(ox + i * ow, y + 6, ow + 1, 36), opt[i], i == cur, 15) && i != cur) set(i);
            HLine(x, y + 48, w, Rule); return y + 49;
        }

        /// <summary>자판 한 개.</summary>
        void Cap(Rect rc, string t, int size) { Fill(rc, Color.white); Frame(rc, 1, Ink); Fill(new Rect(rc.x, rc.yMax - 3, rc.width, 3), Ink); Txt(new Rect(rc.x, rc.y, rc.width, rc.height - 2), t, size, Ink, TextAnchor.MiddleCenter, true); }

        // ───────────────── 폰·아이패드 연결 ─────────────────
        Texture2D qr; string qrFor;
        void DrawPhone()
        {
            var rc = Centered(900, 560); float w = rc.width;
            Txt(new Rect(rc.x + 38, rc.y + 22, w - 76, 40), "폰이나 아이패드를 계기판으로 쓰기", 26, Ink, TextAnchor.MiddleLeft, true); HLine(rc.x + 38, rc.y + 70, w - 76, Ink, 2);
            if (PhoneDash.Running && PhoneDash.Url != null)
            {
                if (qrFor != PhoneDash.Url) { if (qr != null) Object.Destroy(qr); qr = QrCode.Texture(PhoneDash.Url); qrFor = PhoneDash.Url; }
                if (qr != null) GUI.DrawTexture(new Rect(rc.x + 38, rc.y + 88, 320, 320), qr);
                string addr = PhoneDash.Url.Substring(0, PhoneDash.Url.IndexOf("/?"));
                string more = PhoneDash.OtherUrls.Count > 0 ? "\n안 되면  " + string.Join("  또는  ", PhoneDash.OtherUrls.ToArray()) : "";
                Txt(new Rect(rc.x + 392, rc.y + 88, w - 430, 330),
                    "<b>1.</b> 폰을 이 컴퓨터와 같은 공유기(와이파이)에 연결하세요.\n\n" +
                    "<b>2.</b> 카메라로 왼쪽 QR 코드를 비추고, 뜨는 주소를 누르세요. 앱은 필요 없습니다.\n\n" +
                    "<b>3.</b> 직접 입력하려면\n<size=22><b>" + addr + "</b></size>" + more + "\n접속 코드  <size=22><b>" + PhoneDash.Key + "</b></size>\n\n" +
                    "<color=#C3301C>처음 한 번 Windows 보안 창이 뜨면 허용을 눌러 주세요. 허용하지 않으면 폰에서 열리지 않습니다.</color>", 16, Ink, TextAnchor.UpperLeft, false, true);
                int n = PhoneDash.Devices;
                Txt(new Rect(rc.x + 38, rc.y + 424, w - 76, 30), n > 0 ? n + "대 연결됨. 폰에서 면허와 과제를 골라 시작할 수 있습니다." : "연결을 기다리는 중", 17, n > 0 ? Green : Soft, TextAnchor.MiddleLeft, n > 0);
            }
            else Txt(new Rect(rc.x + 60, rc.y + 180, w - 120, 120), PhoneDash.Running ? "공유기(와이파이나 랜선)에 연결되어 있지 않습니다. 연결한 뒤 껐다 켜 주세요." : "지금은 꺼져 있습니다." + (PhoneDash.Error != null ? "\n" + PhoneDash.Error : ""), 18, Ink, TextAnchor.MiddleCenter, false, true);
            float bw = (w - 76 - 20) / 3f, by = rc.yMax - 76;
            if (Cell(new Rect(rc.x + 38, by, bw, 46), "닫기", false, 18)) r.ShowPhone = false;
            if (Cell(new Rect(rc.x + 48 + bw, by, bw, 46), "접속 코드 새로 만들기", false, 18)) PhoneDash.ChangeKey();
            if (Cell(new Rect(rc.x + 58 + bw * 2, by, bw, 46), PhoneDash.Running ? "폰 연결 끄기" : "폰 연결 켜기", false, 18)) { if (PhoneDash.Running) PhoneDash.Stop(); else PhoneDash.Start(); }
        }

        // ───────────────── 주행 화면 ─────────────────
        object hintFor; float hintAt, hintTop;
        void DrawDriving()
        {
            var bus = r.Bus; var ex = r.Exam; var rig = r.Rig; bool driver = rig.CurrentMode == CameraRig.Mode.Driver;
            const float m = 14f; float right = W - m;
            // ── 오른쪽 위: 과제 이름과 점수 한 줄. 시간이 걸린 일(남은 초 등)이 있을 때만 한 줄 더 나온다.
            //    감점 내역은 차 안 채점 화면과 가운데 알림에 나오므로 여기서는 길을 가리지 않게 뺀다.
            var cur = ex.Current; var em = r.Course.Emergency; if (em.Active && (em.Busy || cur == null)) cur = em; bool road = r.Road != null, alarm = cur == em && !r.AwaitOrder && !road;
            string name = road ? "도로주행 " + SimRoot.RoadCourseName + "코스" : r.AwaitOrder ? "시험 준비" : alarm ? "돌발  " + cur.Name : cur != null ? (ex.CurIndex + 1) + "/" + r.Course.Tasks.Count + "  " + cur.Name : "모든 과제 완료", st = !road && !r.AwaitOrder && cur != null && cur.Active ? Keys(cur.Status(ex)) : "";
            float nw = Mathf.Min(Wide(name, 15, true), 250f), sw = nw + 72f; var s = new Rect(right - sw, m, sw, 30); Fill(s, alarm ? Red : Night);
            Txt(new Rect(s.x + 12, s.y, nw, 30), Cut(name, 15, nw + 1f), 15, Color.white, TextAnchor.MiddleLeft, true); Fill(new Rect(s.xMax - 48, s.y, 48, 30), Paper); Txt(new Rect(s.xMax - 48, s.y, 48, 30), ex.HideScore ? "--" : ex.Score.ToString(), 18, ex.Score >= ex.PassScore ? Ink : Red, TextAnchor.MiddleCenter, true);
            if (st.Length > 0) { float tw = Mathf.Min(Wide(st, 14), 290f), th = Tall(st, 14, tw + 1f) + 8f; var q = new Rect(right - tw - 24, s.yMax, tw + 24, th); Fill(q, Paper); Txt(new Rect(q.x + 12, q.y + 4, tw + 1f, th), st, 14, Red, TextAnchor.UpperLeft, false, true); }
            // ── 요령: 과제가 바뀌면 계기 띠 위에 잠깐 나왔다 사라진다(준비 안내는 출발지시까지 남는다)
            string hi = r.AwaitOrder ? Keys(PrepText()) : cur != null && !(cur.Active && r.ExamMode) ? Keys(cur.Hint) : ""; object hk = r.AwaitOrder ? (object)"prep" : cur;
            if (!Equals(hk, hintFor)) { hintFor = hk; hintAt = Time.time; } hintTop = RefH - 92f;
            if (hi.Length > 0 && (r.AwaitOrder || Time.time - hintAt < 10f)) { float hh = Tall(hi, 15, 716f) + 14f; var q = new Rect((W - 748f) * 0.5f - 60f, RefH - 98f - hh, 748f, hh); Fill(q, Paper); Txt(new Rect(q.x + 16, q.y + 7, 716f, hh), hi, 15, Ink, TextAnchor.UpperLeft, false, true); hintTop = q.y; }
            float ry = 116f; { float mb, mx; if (rig.RoomMirrorOnScreen(out mb, out mx) && mx * W > right - 330f) ry = Mathf.Max(ry, mb * RefH + 12f); } // 룸미러를 가리지 않게 그 아래로
            // ── 거울: 차에 달린 거울이 화면에 안 보일 때만 띄운다
            if (rig.ShowMirrors)
            {
                if (!rig.MirrorInView(true)) Inset(new Rect(m + 3, 116, 152, 182), rig.LeftRT, null, true);
                if (!rig.MirrorInView(false)) { Inset(new Rect(right - 155, ry, 152, 182), rig.RightRT, null, true); ry += 194; }
                if (rig.HasRound) // 둥근 거울: 원미러(앞범퍼와 정지선), 오른쪽 옆면
                {
                    const float d = 104f; if (!rig.RoundInView(1)) Round(new Rect(right - d, ry, d, d), rig.RoundRT[1]); if (!rig.RoundInView(0)) Round(new Rect(right - d * 2 - 8, ry, d, d), rig.RoundRT[0]);
                }
                if (bus.Gear < 0) Inset(new Rect(m + 3, 426, 250, 150), rig.RearRT, "뒤쪽", true);
            }
            if (rig.ShowTopInset && rig.CurrentMode != CameraRig.Mode.Top) Inset(new Rect(m + 3, RefH - 54f - 190f, 190f, 190f), rig.TopRT, null, false); // 오른쪽 아래에는 차 안의 채점기가 보인다

            DrawDash(bus);

            // ── 길 안내: 도로 표지판
            if (r.Guide.Text.Length > 0)
            {
                string gt = r.Guide.Text; float gw = Wide(gt, 23, true) + 96; var g = new Rect(W * 0.5f - gw * 0.5f, 16, gw, 62); Fill(g, Sign); Frame(new Rect(g.x + 4, g.y + 4, g.width - 8, g.height - 8), 2, Color.white);
                Pic(new Rect(g.x + 16, g.y + 10, 42, 42), ArrowArt(r.Guide.Dir), Color.white); Txt(new Rect(g.x + 66, g.y, gw, g.height), gt, 23, Color.white, TextAnchor.MiddleLeft, true);
            }
            if (ex.FlashTimer > 0f) Notice(new Vector2(W * 0.5f, 112), Keys(ex.FlashText).Replace("▶ ", ""), 20);
            if (bus.EngineOn && bus.LowAir) Notice(new Vector2(W * 0.5f, 160), "공기압이 낮습니다. 찰 때까지 기다리세요", 18, (Time.time % 1f) < 0.6f);
            else if (!bus.Belt) Notice(new Vector2(W * 0.5f, 160), Keys("안전벨트를 매지 않았습니다 (B)"), 18, (Time.time % 1.2f) < 0.7f);
            if (r.BusMsgT > 0f) Notice(new Vector2(W * 0.5f, hintTop - (r.BusMsg.IndexOf('\n') >= 0 ? 46 : 32)), Options.Keys(r.BusMsg), 17);
        }

        string Cut(string t, int size, float w) { if (Wide(t, size) <= w) return t; int n = t.Length; while (n > 4 && Wide(t.Substring(0, n) + "…", size) > w) n--; return t.Substring(0, n) + "…"; }

        string PrepText()
        {
            bool auto = r.Bus.Spec.AutoTransmission;
            if (r.Road != null) return (auto ? "1. 변속 레버 P 에서 시동(I)\n" : "1. 중립(N) 또는 클러치(Shift) 밟고 시동(I)\n") + "2. 안전벨트(B). 매지 않고 달리면 실격입니다\n준비가 되면 <b>Enter</b> 를 누르세요. 20초 안에 왼쪽 깜빡이(Q)를 켜고 출발합니다. 점수는 실제 시험처럼 끝난 뒤에 나옵니다.";
            if (!LicenseSpec.IsRegular(r.License)) return "1. 클러치(Shift) 밟고 시동(I)\n2. 안전벨트(B)\n3. 공기압 5.5bar 이상\n준비가 되면 <b>Enter</b> 를 누르세요. 출발지시 뒤 20초 안에 출발해야 하고, 30초를 넘기면 실격입니다.";
            return (auto ? "1. 변속 레버 P 에서 시동(I)\n" : "1. 중립(N) 또는 클러치(Shift) 밟고 시동(I)\n") + "2. 안전벨트(B). 매지 않고 달리면 실격입니다\n준비가 되면 <b>Enter</b> 를 누르세요. 기어, 전조등(L), 깜빡이(Q/E), 와이퍼(J) 가운데 두 가지를 시킨 뒤 출발지시가 나옵니다.";
        }

        void Inset(Rect rc, Texture tex, string name, bool flip)
        {
            Fill(new Rect(rc.x - 3, rc.y - 3, rc.width + 6, rc.height + 6), Night);
            if (tex != null) GUI.DrawTextureWithTexCoords(rc, tex, flip ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1));
            if (name != null) { var l = new Rect(rc.x, rc.y, Wide(name, 14, true) + 16, 24); Fill(l, Night); Txt(l, name, 14, Color.white, TextAnchor.MiddleCenter, true); }
        }

        static Material convex;
        static void Round(Rect rc, Texture t)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (convex == null) { convex = new Material(Resources.Load<Shader>("BusConvex")); convex.SetFloat("_Half", BusVisual.RoundFov * 0.5f * Mathf.Deg2Rad); }
            Graphics.DrawTexture(rc, t, convex);
        }

        /// <summary>아래쪽 계기 띠: 속도, 기어, 켜진 등, 핸들 각도, 페달.</summary>
        void DrawDash(BusController bus)
        {
            bool auto = bus.Spec.AutoTransmission, air = bus.Spec.HasAirBrake; float w = 748, h = 78, x = (W - w) * 0.5f - 60f, y = RefH - h - 14; Fill(new Rect(x, y, w, h), Night); Color dim = Rgb(0x8E9196), off = Rgb(0x3A3C40), white = Rgb(0xF4F4F2);
            // 속도·회전수
            Txt(new Rect(x + 8, y + 2, 82, 54), bus.SpeedKmh.ToString("0"), 46, white, TextAnchor.MiddleRight, true); Txt(new Rect(x + 96, y + 24, 60, 24), "km/h", 14, dim);
            float max = Mathf.Max(2800f, bus.Spec.MaxRpm), red = air ? 2300f : 3800f; var rb = new Rect(x + 20, y + 60, 116, 6); Fill(rb, off); Fill(new Rect(rb.x, rb.y, rb.width * Mathf.Clamp01(bus.Rpm / max), 6), bus.Rpm > red ? Red : white); Fill(new Rect(rb.x + rb.width * red / max, rb.y - 2, 2, 10), Red);
            VLine(x + 156, y + 12, h - 24, off);
            // 기어
            if (auto) { string[] sl = { "P", "R", "N", "D" }; for (int i = 0; i < 4; i++) { var q = new Rect(x + 170 + i * 27, y + 22, 25, 34); bool on = bus.AutoSlot == i; if (on) Fill(q, white); Txt(q, sl[i], 20, on ? Night : dim, TextAnchor.MiddleCenter, true); } }
            else { Txt(new Rect(x + 170, y + 4, 106, 52), bus.GearName, 42, white, TextAnchor.MiddleCenter, true); Txt(new Rect(x + 170, y + 54, 106, 18), "기어", 13, dim, TextAnchor.MiddleCenter); }
            VLine(x + 290, y + 12, h - 24, off);
            // 등: 켜진 것만 밝다
            bool bl = bus.BlinkOn; Pic(new Rect(x + 300, y + 8, 32, 32), Tri(true), (bus.LeftSignal || bus.Hazard) && bl ? Rgb(0x3BD16A) : off); Pic(new Rect(x + 446, y + 8, 32, 32), Tri(false), (bus.RightSignal || bus.Hazard) && bl ? Rgb(0x3BD16A) : off);
            System.Action<float, float, float, string, bool, Color> lamp = (lx, ly, lw, t, on, c) => Txt(new Rect(x + lx, y + ly, lw, 20), t, 14, on ? c : Rgb(0x55585D), TextAnchor.MiddleCenter, on);
            lamp(332, 14, 57, "시동", bus.EngineOn, Rgb(0x3BD16A)); lamp(389, 14, 57, "벨트", bus.Belt, Rgb(0x3BD16A));
            lamp(300, 48, 60, "주차", bus.ParkingBrake, Rgb(0xFF5A44)); lamp(358, 48, 62, bus.HighBeam ? "상향등" : "전조등", bus.Headlight, bus.HighBeam ? Rgb(0x5FA8FF) : Rgb(0x3BD16A));
            if (air) { lamp(420, 48, 62, bus.AirBar.ToString("0.0") + "bar", true, bus.LowAir ? Rgb(0xFF5A44) : white); } else lamp(420, 48, 62, "와이퍼", bus.Wiper, Rgb(0x3BD16A));
            VLine(x + 490, y + 12, h - 24, off);
            // 핸들
            var wc = new Rect(x + 506, y + 10, 58, 58); var mt = GUI.matrix; Vector3 pv = wc.center; GUI.matrix = mt * Matrix4x4.TRS(pv, Quaternion.Euler(0, 0, bus.SteerWheelDeg), Vector3.one) * Matrix4x4.Translate(-pv); Pic(wc, Ring, white); GUI.matrix = mt;
            float turns = bus.SteerWheelDeg / 360f; Txt(new Rect(x + 568, y + 16, 60, 26), Mathf.Abs(turns) < 0.02f ? "0" : Mathf.Abs(turns).ToString("0.0"), 20, white, TextAnchor.MiddleLeft, true); Txt(new Rect(x + 568, y + 40, 60, 18), Mathf.Abs(turns) < 0.02f ? "바퀴" : turns < 0 ? "바퀴 왼쪽" : "바퀴 오른쪽", 12, dim);
            // 페달
            float px = x + 646; System.Action<int, string, float, Color> pedal = (i, t, v, c) => { var q = new Rect(px + i * 32, y + 10, 20, 44); Fill(q, off); Fill(new Rect(q.x, q.yMax - 44 * Mathf.Clamp01(v), 20, 44 * Mathf.Clamp01(v)), c); Txt(new Rect(q.x - 10, q.yMax + 3, 40, 16), t, 12, dim, TextAnchor.MiddleCenter); };
            if (!auto)
            {
                pedal(0, "클", bus.ClutchPedal, bus.ClutchPedal > 0.3f && bus.ClutchPedal < 0.8f ? Amber : white);
                foreach (float bite in new[] { BusController.BiteLow, BusController.BiteHigh }) Fill(new Rect(px - 4, y + 54 - 44 * bite, 28, 1.5f), Amber);
            }
            pedal(1, "브", bus.BrakePedal, Rgb(0xFF5A44)); pedal(2, "가", bus.Throttle, Rgb(0x3BD16A));
            string help = GamePad.Active ? GamePad.Start + " 멈춤" : "F1 조작법    Esc 멈춤"; if (r.ExamMode && (r.Exam.Running || r.Exam.Finished)) help = "<b>" + Clock(r.Exam.TimeUsed) + (r.Road != null ? "" : " / " + Clock(r.Exam.TimeLimit)) + "</b>    " + help; float hw = Wide(help, 13) + 20; Fill(new Rect(14, RefH - 14 - 26, hw, 26), Night); Txt(new Rect(14, RefH - 14 - 26, hw, 26), help, 13, white, TextAnchor.MiddleCenter);
        }

        // ───────────────── 결과표 ─────────────────
        void DrawResult()
        {
            var ex = r.Exam; bool pass = ex.Passed, road = r.Road != null;
            // 같은 감점은 한 줄로 묶는다
            var log = new List<LogEntry>(); var times = new List<int>();
            foreach (var g in ex.Log) { int at = -1; for (int q = 0; q < log.Count; q++) if (log[q].Text == g.Text) at = q; if (at < 0) { log.Add(g); times.Add(1); } else { var z = log[at]; if (g.Points > 0) z.Points += g.Points; log[at] = z; times[at]++; } }
            int n = Mathf.Min(log.Count, 11); var rc = Centered(680, 400 + Mathf.Max(2, n) * 30 + (!pass && ex.FailReason.Length > 0 ? 40 : 0)); float x = rc.x + 40, w = rc.width - 80;
            Txt(new Rect(x, rc.y + 26, w, 20), road ? "자동차운전면허 도로주행시험 (연습용)" : "자동차운전면허 장내기능시험 (연습용)", 15, Soft); Txt(new Rect(x, rc.y + 46, w, 48), "채 점 표", 36, Ink, TextAnchor.MiddleLeft, true); HLine(x, rc.y + 104, w, Ink, 2);
            string[] k = { "응시종목", "점수", "걸린 시간" }, v = { LicenseSpec.TabName(r.License), ex.Score + "점", Clock(ex.TimeUsed) + (road ? "" : " / " + Clock(ex.TimeLimit)) };
            for (int i = 0; i < 3; i++) { float y = rc.y + 106 + i * 40; Fill(new Rect(x, y, 120, 40), Faint); Txt(new Rect(x + 12, y, 120, 40), k[i], 16, Ink); Txt(new Rect(x + 136, y, 300, 40), v[i], i == 1 ? 22 : 18, i == 1 && ex.Score < ex.PassScore ? Red : Ink, TextAnchor.MiddleLeft, true); HLine(x, y + 40, w, Rule); }
            float ty = rc.y + 246; Txt(new Rect(x, ty, w, 28), "감점 내역", 18, Ink, TextAnchor.MiddleLeft, true); HLine(x, ty + 32, w, Ink, 1.5f); ty += 34;
            for (int i = 0; i < n; i++)
            {
                var e = log[log.Count - n + i]; int cnt = times[log.Count - n + i]; float y = ty + i * 30; Txt(new Rect(x + 4, y, 60, 30), Clock(e.Time), 15, Soft); Txt(new Rect(x + 70, y, w - 150, 30), Cut(e.Text, 16, w - 180) + (cnt > 1 ? "  ×" + cnt : ""), 16, Ink); Txt(new Rect(x, y, w - 6, 30), e.Points < 0 ? "실격" : "-" + e.Points, 16, Red, TextAnchor.MiddleRight, true); HLine(x, y + 30, w, Rule);
            }
            if (n == 0) Txt(new Rect(x + 4, ty, w, 36), "감점 없음", 17, Ink);
            if (!pass && ex.FailReason.Length > 0 && true) Txt(new Rect(x + 4, ty + n * 30 + 8, w, 50), ex.FailReason, 16, Red, TextAnchor.UpperLeft, false, true);
            // 도장
            var sr = new Rect(rc.xMax - 262, rc.y + 92, 220, 110); var mt = GUI.matrix; Vector3 pv = sr.center; GUI.matrix = mt * Matrix4x4.TRS(pv, Quaternion.Euler(0, 0, -11f), Vector3.one) * Matrix4x4.Translate(-pv);
            Color ink = Rgb(0xC3301C, 0.86f); Pic(sr, StampArt, ink); Txt(sr, pass ? "합  격" : "불 합 격", 42, ink, TextAnchor.MiddleCenter, true); GUI.matrix = mt;
            if (Solid(new Rect(x, rc.yMax - 80, w * 0.6f, 52), "다시 시험 보기", 20)) r.StartExam(); if (Cell(new Rect(x + w * 0.6f + 10, rc.yMax - 80, w * 0.4f - 10, 52), "메뉴로", false, 18)) r.GoMenu();
        }

        // ───────────────── 조작법 ─────────────────
        struct Line { public string[] Caps; public string Text; public Line(string t, params string[] c) { Text = t; Caps = c; } }

        void DrawHelp()
        {
            bool auto = r.Bus != null && r.Bus.Spec.AutoTransmission, large = r.License == LicenseKind.Class1Large, pad = GamePad.Active; btnEnabled = true;
            var rc = Centered(1080, 752); float x = rc.x + 40, w = rc.width - 80;
            Txt(new Rect(x, rc.y + 22, w, 42), pad ? "패드 조작법" : "키보드·마우스 조작법", 28, Ink, TextAnchor.MiddleLeft, true); Txt(new Rect(x, rc.y + 22, w, 42), LicenseSpec.TabName(r.License) + "    " + (pad ? GamePad.East + " 닫기" : "F1 닫기"), 15, Soft, TextAnchor.MiddleRight); HLine(x, rc.y + 70, w, Ink, 2);
            float cw = (w - 44) / 2f, yl = rc.y + 78, yr = yl; System.Func<K, string> N = GameInput.Name;
            if (pad)
            {
                yl = Group(x, yl, cw, "핸들과 페달", new Line("핸들", "왼쪽 스틱 ←→"), new Line("핸들 똑바로", "L3"), new Line("가속 (당긴 만큼)", GamePad.RT), new Line("브레이크 (당긴 만큼)", GamePad.LT));
                yl = auto ? Group(x, yl, cw, "변속", new Line("P, R, N, D 한 칸씩", "십자키 ↑", "↓")) : Group(x, yl, cw, "클러치와 변속", new Line("클러치 (당긴 만큼)", "오른쪽 스틱 ↓"), new Line("클러치 끝까지", GamePad.LB), new Line("클러치 그 자리에 고정", GamePad.RB), new Line("기어 한 단씩", "십자키 ↑", "↓"));
                yr = Group(x + cw + 44, yr, cw, "스위치", new Line("시동", GamePad.West), new Line("안전벨트", GamePad.North), new Line("주차브레이크", GamePad.South), new Line("비상등", GamePad.East), new Line("깜빡이", "십자키 ←", "→"), new Line("전조등", GamePad.RB, GamePad.West), new Line("상향등", GamePad.RB, GamePad.North), new Line("와이퍼", GamePad.RB, GamePad.South));
                yr = Group(x + cw + 44, yr, cw, "화면", new Line("둘러보기", "오른쪽 스틱 ←→"), new Line("시점 바꾸기", "R3"), new Line("시험 시작, 멈춤", GamePad.Start));
            }
            else
            {
                yl = Group(x, yl, cw, "핸들과 페달", new Line("가속", N(K.W), "↑"), new Line("브레이크", N(K.S), "↓"), new Line("핸들 (둘 다 누르면 잡고 있기)", N(K.A), N(K.D)), new Line("마우스 핸들 켜고 끄기", N(K.T)));
                yl = auto ? Group(x, yl, cw, "변속 (브레이크를 밟고)", new Line("레버 한 칸 위로 (P→R→N→D)", N(K.F)), new Line("P, R, N, D 바로 넣기", N(K.Z), N(K.R), N(K.N), "1"))
                    : Group(x, yl, cw, "클러치와 변속", new Line("클러치 (떼면 천천히 올라옴)", N(K.LShift)), new Line("클러치 그 자리에 고정", N(K.LCtrl)), new Line("기어 한 단 위로, 아래로", N(K.F), N(K.Z)), new Line("기어 바로 넣기", "1", large ? "~ 6" : "~ 5", N(K.R), N(K.N)));
                yl = Group(x, yl, cw, "둘러보기", new Line("왼쪽, 오른쪽 보기", N(K.Comma), N(K.Period)), new Line("마음대로 둘러보기", "마우스 오른쪽 단추 끌기"), new Line("확대", "휠"));
                var sw = new List<Line> { new Line("시동", N(K.I)), new Line("안전벨트", N(K.B)), new Line("주차브레이크", N(K.P), "Space"), new Line("왼쪽, 오른쪽 깜빡이", N(K.Q), N(K.E)), new Line("비상등", N(K.H)), new Line("전조등, 상향등", N(K.L), N(K.K)), new Line("와이퍼", N(K.J)) }; if (large) sw.Add(new Line("배기브레이크", N(K.X)));
                yr = Group(x + cw + 44, yr, cw, "스위치", sw.ToArray());
                yr = Group(x + cw + 44, yr, cw, "화면과 진행", new Line("시점 바꾸기", N(K.C)), new Line("거울 화면, 위에서 보기", N(K.V), N(K.M)), new Line("길 안내", N(K.G)), new Line("시험 시작", "Enter"), new Line("다시 하기", "Backspace"), new Line("멈춤", "Esc"));
            }
            float fy = Mathf.Max(yl, yr) + 14; if (fy > rc.yMax - 84) fy = rc.yMax - 84; HLine(x, fy, w, Ink, 1.5f);
            string go = large ? "클러치 밟고 시동 → 안전벨트 → 공기압 5.5bar → 2단 → 왼쪽 깜빡이 → 주차브레이크 풀기 → 클러치를 천천히 떼며 출발" : auto ? "P 에서 시동 → 안전벨트 → 브레이크 밟고 D → 왼쪽 깜빡이 → 주차브레이크 풀기 → 브레이크를 떼면 출발" : "클러치 밟고 시동 → 안전벨트 → 1단 → 왼쪽 깜빡이 → 주차브레이크 풀기 → 클러치를 천천히 떼며 출발";
            string ban = "실격: 안전벨트 미착용, 연석·구조물에 닿음, " + (large ? "중앙선 넘음, 경사로에서 1m 넘게 밀림" : "신호 위반, 경사로에서 1m 넘게 밀림, 직각주차 확인선을 밟지 않음") + (pad ? "" : "   ·   키는 설정에서 바꿀 수 있습니다");
            Txt(new Rect(x, fy + 8, w, 26), "<b>출발 순서</b>   " + go, 15, Ink); Txt(new Rect(x, fy + 34, w, 26), ban, 15, Red);
        }

        float Group(float x, float y, float w, string title, params Line[] lines)
        {
            Txt(new Rect(x, y + 8, w, 26), title, 16, Soft, TextAnchor.MiddleLeft, true); y += 36; HLine(x, y, w, Ink);
            foreach (var l in lines)
            {
                Txt(new Rect(x + 2, y, w, 33), l.Text, 16, Ink); float cx = x + w;
                for (int i = l.Caps.Length - 1; i >= 0; i--) { float kw = Mathf.Max(30f, Wide(l.Caps[i], 14, true) + 16f); cx -= kw; Cap(new Rect(cx, y + 5, kw, 24), l.Caps[i], 14); cx -= 6; }
                y += 33; HLine(x, y, w, Rule);
            }
            return y + 4;
        }

        // ───────────────── 안내문 속 키 이름 ─────────────────
        /// <summary>키보드면 바꾼 키 이름으로, 패드를 쓰고 있으면 패드 버튼 이름으로 바꾼다.</summary>
        static string Keys(string s)
        {
            if (!GamePad.Active) return Options.Keys(s);
            string fnL = GamePad.RB + "+" + GamePad.West, fnK = GamePad.RB + "+" + GamePad.North, fnJ = GamePad.RB + "+" + GamePad.South;
            return s.Replace("2단(2)", "2단(십자키 ↑ 두 번)").Replace("1단(1)", "1단(십자키 ↑)").Replace("D단(1)", "D단(십자키 ↑)").Replace("D(1)", "D(십자키 ↑)").Replace("후진(R)", "후진(R단)")
                .Replace("(I)", "(" + GamePad.West + ")").Replace("(B)", "(" + GamePad.North + ")").Replace("(Shift)", "(" + GamePad.LB + ")").Replace("(S)", "(" + GamePad.LT + ")").Replace("(W)", "(" + GamePad.RT + ")")
                .Replace("(P)", "(" + GamePad.South + ")").Replace("(H)", "(" + GamePad.East + ")").Replace("(Z)", "(십자키 ↓)").Replace("(N)", "(십자키)").Replace("(0)", "(십자키)")
                .Replace("(Q/E)", "(십자키 ←/→)").Replace("(Q)", "(십자키 ←)").Replace("(E)", "(십자키 →)")
                .Replace("(L)", "(" + fnL + ")").Replace("(K)", "(" + fnK + ")").Replace("(J)", "(" + fnJ + ")").Replace("(L·K)", "(" + fnL + ", " + fnK + ")").Replace("(Q·E)", "(십자키 ←/→)")
                .Replace("<b>Enter</b>", "<b>" + GamePad.Start + "</b>").Replace("(Esc: 메뉴)", "(" + GamePad.Start + ": 메뉴)");
        }
    }
}
