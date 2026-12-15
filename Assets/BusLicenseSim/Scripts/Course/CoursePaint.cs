using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 노면 표시(글자·화살표·마름모·유도선)와 칠한 연석, 교통표지판, 신호등.
    /// 모양은 강남운전면허시험장과 자동차학원 1종 대형 코스의 실제 촬영 영상(항공·운전석)을 보고 맞췄다.
    /// </summary>
    public partial class CourseBuilder
    {
        MeshKit.Batch curbY, curbB; // 연석의 황색·흑색 칠
        const float StripeLen = 0.6f;

        void PaintBatches()
        {
            curbY = new MeshKit.Batch(MeshKit.Lit(new Color(0.86f, 0.62f, 0.07f), 0.15f)) { CastShadows = true };
            curbB = new MeshKit.Batch(MeshKit.Lit(new Color(0.07f, 0.07f, 0.075f), 0.2f)) { CastShadows = true };
        }
        void BuildPaint() { curbY.Build("CurbYellow", root); curbB.Build("CurbBlack", root); }

        /// <summary>황색·흑색을 번갈아 칠한 연석.</summary>
        void Curb(List<Vector2> poly, bool inward)
        {
            float sg = (Geo.SignedArea(poly) > 0 ? 1f : -1f) * (inward ? 1f : -1f);
            var inner = MeshKit.Offset(poly, 0.18f * sg);
            float s = 0f; int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n; float len = (poly[k] - poly[i]).magnitude, d = 0f;
                while (d < len - 1e-3f)
                {
                    int cell = Mathf.FloorToInt((s + d) / StripeLen + 1e-3f);
                    float e = Mathf.Min(len, (cell + 1) * StripeLen - s), t0 = d / len, t1 = e / len;
                    if (e <= d) break;
                    var b = (cell & 1) == 0 ? curbY : curbB;
                    Vector2 o0 = Vector2.Lerp(poly[i], poly[k], t0), o1 = Vector2.Lerp(poly[i], poly[k], t1), i0 = Vector2.Lerp(inner[i], inner[k], t0), i1 = Vector2.Lerp(inner[i], inner[k], t1);
                    int a0 = b.Add(Geo.To3(o0, -0.02f)), a1 = b.Add(Geo.To3(o1, -0.02f)), b0 = b.Add(Geo.To3(o0, CurbH)), b1 = b.Add(Geo.To3(o1, CurbH));
                    b.TwoSided(a0, a1, b1); b.TwoSided(a0, b1, b0);
                    int c0 = b.Add(Geo.To3(o0, CurbH)), c1 = b.Add(Geo.To3(o1, CurbH)), d0 = b.Add(Geo.To3(i0, CurbH)), d1 = b.Add(Geo.To3(i1, CurbH));
                    b.TriUp(c0, c1, d1); b.TriUp(c0, d1, d0);
                    d = e;
                }
                s += len;
            }
        }

        /// <summary>경사로 옆 방호벽: 1m 마다 황색·흑색.</summary>
        void StripedWall(Frame f, float x, float len, System.Func<Vector2, float> h)
        {
            for (int i = 0; i < Mathf.CeilToInt(len); i++)
            {
                float a = i, c = Mathf.Min(len, i + 1f);
                MeshKit.AddStrip((i & 1) == 0 ? curbY : curbB, new List<Vector2> { f.W(x - 0.12f, a), f.W(x - 0.12f, c) }, new List<Vector2> { f.W(x + 0.12f, a), f.W(x + 0.12f, c) }, h, 0f, true);
            }
        }

        void Fill(Frame f, params Vector2[] p) { MeshKit.AddPolygon(white, ToWorld(f, p), Hf, 0.012f); }

        /// <summary>진행방향 화살표(길이 5m). turn: -1 좌, 0 직진, 1 우</summary>
        void Arrow(Frame f, int turn)
        {
            if (turn == 0)
            {
                Fill(f, V(-0.1f, -2.5f), V(0.1f, -2.5f), V(0.1f, 0.7f), V(-0.1f, 0.7f));
                Fill(f, V(-0.38f, 0.7f), V(0.38f, 0.7f), V(0f, 2.5f)); return;
            }
            float s = turn, x0 = -0.5f * s;
            var p = new List<Vector2> { V(x0, -2.5f), V(x0, 0.6f) };
            for (int i = 1; i <= 8; i++) { float a = i / 8f * Mathf.PI * 0.5f; p.Add(V(x0 + 0.7f * s * (1f - Mathf.Cos(a)), 0.6f + 0.8f * Mathf.Sin(a))); }
            MeshKit.AddLine(white, ToWorld(f, p.ToArray()), 0.22f, Hf, 0.012f);
            Fill(f, V(x0 + 0.7f * s, 0.85f), V(x0 + 0.7f * s, 1.95f), V(x0 + 1.75f * s, 1.4f));
        }

        /// <summary>횡단보도 예고(마름모, 5m × 1.5m).</summary>
        void Diamond(Frame f, float x, float y)
        {
            MeshKit.AddLine(white, ToWorld(f, new[] { V(x - 0.375f, y - 1.25f), V(x - 0.75f, y), V(x, y + 2.5f), V(x + 0.75f, y), V(x, y - 2.5f), V(x - 0.375f, y - 1.25f) }), 0.2f, Hf, 0.012f);
        }

        /// <summary>교차로 안 회전 유도선(백색 점선): 중앙선 끝에서 중앙선 끝으로.</summary>
        void TurnGuide(Vector2 a, Vector2 corner, Vector2 b)
        {
            var p = new List<Vector2>();
            for (int i = 0; i <= 40; i++) { float t = i / 40f; p.Add((1 - t) * (1 - t) * a + 2 * t * (1 - t) * corner + t * t * b); }
            float s = 0f; var seg = new List<Vector2>();
            for (int i = 1; i < p.Count; i++)
            {
                bool on = s % 1.1f < 0.65f;
                if (on) { if (seg.Count == 0) seg.Add(p[i - 1]); seg.Add(p[i]); }
                if ((!on || i == p.Count - 1) && seg.Count > 1) { MeshKit.AddLine(white, seg, LineW, Hf, 0.013f); seg = new List<Vector2>(); }
                s += (p[i] - p[i - 1]).magnitude;
            }
        }

        // ───────────────────── 노면 글자 ─────────────────────
        // 도로용 글자는 획 굵기가 일정하고 세로로 길다. 글꼴 대신 자모의 획을 직접 칠한다.
        static Vector2[] P(params float[] v) { var r = new Vector2[v.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(v[i * 2], v[i * 2 + 1]); return r; }
        static readonly Vector2[] Ring = P(.5f, 0, .78f, 0, 1, .25f, 1, .75f, .78f, 1, .22f, 1, 0, .75f, 0, .25f, .22f, 0, .5f, 0);
        static Vector2[][] Jamo(char c)
        {
            switch (c)
            {
                case 'ㄱ': return new[] { P(0, 1, 1, 1, 1, 0) };
                case 'ㄴ': return new[] { P(0, 1, 0, 0, 1, 0) };
                case 'ㄷ': return new[] { P(1, 1, 0, 1, 0, 0, 1, 0) };
                case 'ㄹ': return new[] { P(0, 1, 1, 1, 1, .5f, 0, .5f, 0, 0, 1, 0) };
                case 'ㅁ': return new[] { P(.5f, 0, 1, 0, 1, 1, 0, 1, 0, 0, .5f, 0) };
                case 'ㅂ': return new[] { P(0, 1, 0, 0, 1, 0, 1, 1), P(0, .5f, 1, .5f) };
                case 'ㅅ': return new[] { P(.5f, 1, 0, 0), P(.5f, 1, 1, 0) };
                case 'ㅇ': return new[] { Ring };
                case 'ㅈ': return new[] { P(0, 1, 1, 1), P(.5f, 1, 0, 0), P(.5f, 1, 1, 0) };
                case 'ㅊ': return new[] { P(.3f, 1, .7f, 1), P(0, .72f, 1, .72f), P(.5f, .72f, 0, 0), P(.5f, .72f, 1, 0) };
                case 'ㅎ':
                    var h = new Vector2[Ring.Length]; for (int i = 0; i < h.Length; i++) h[i] = new Vector2(Ring[i].x * .8f + .1f, Ring[i].y * .5f);
                    return new[] { P(.3f, 1, .7f, 1), P(0, .74f, 1, .74f), h };
            }
            Debug.LogError("노면 글자에 없는 자음: " + c); return new Vector2[0][];
        }
        const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ", Jong = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";

        /// <summary>노면에 글자를 칠한다. (x, y) = 글 한가운데, size = 글자 하나의 폭(m). 자음은 Jamo, 모음은 ㅏㅑㅓㅕㅗㅘㅛㅜㅠㅡㅣ 만 지원.</summary>
        void Paint(Frame f, float x, float y, string text, float size)
        {
            float gap = size * 0.28f, h = size * 1.9f, w = text.Length * size + (text.Length - 1) * gap, sw = size * 0.135f;
            for (int i = 0; i < text.Length; i++)
            {
                int u = text[i] - 0xAC00, ci = u / 588, vi = u % 588 / 28, ji = u % 28;
                float ox = x - w * 0.5f + i * (size + gap), oy = y - h * 0.5f;
                System.Action<Vector2[][], float, float, float, float> put = (st, x0, x1, y0, y1) =>
                {
                    foreach (var s in st)
                    {
                        var q = new Vector2[s.Length];
                        for (int k = 0; k < q.Length; k++) q[k] = V(ox + size * Mathf.Lerp(x0, x1, s[k].x), oy + h * Mathf.Lerp(y0, y1, s[k].y));
                        MeshKit.AddLine(white, ToWorld(f, q), sw, Hf, 0.016f);
                    }
                };
                var dot = P(0, 0, 1, 0); var stem = P(0, 0, 0, 1);
                bool fin = ji > 0, mix = vi == 9, horiz = mix || vi == 8 || vi == 12 || vi == 13 || vi == 17 || vi == 18;
                float bot = fin ? 0.38f : 0f, full = 1f - bot;
                var cho = Jamo(Cho[ci]);
                if (fin) put(Jamo(Jong[ji]), 0.08f, 1f, 0f, 0.27f);
                if (horiz)
                {
                    float right = mix ? 0.66f : 1f, vy = bot + full * 0.06f, vh = full * 0.24f;
                    put(cho, 0.1f * right, 0.9f * right, bot + full * 0.47f, 1f);
                    bool up = vi == 8 || vi == 9 || vi == 12; float bar = up || vi == 18 ? vy : vy + vh;
                    put(new[] { dot }, 0f, right, bar, bar);
                    if (vi != 18) foreach (float sx in vi == 12 || vi == 17 ? new[] { 0.3f, 0.7f } : new[] { 0.5f }) put(new[] { stem }, sx * right, sx * right, vy, vy + vh);
                    if (mix) { put(new[] { stem }, 0.86f, 0.86f, bot, 1f); put(new[] { dot }, 0.86f, 1.06f, bot + full * 0.5f, bot + full * 0.5f); }
                }
                else
                {
                    bool left = vi == 4 || vi == 6, rightTick = vi == 0 || vi == 2, two = vi == 2 || vi == 6;
                    float bx = rightTick ? 0.78f : 0.95f;
                    put(cho, 0f, left ? 0.55f : 0.6f, bot + full * 0.12f, bot + full * 0.95f);
                    put(new[] { stem }, bx, bx, bot, 1f);
                    if (left || rightTick)
                        foreach (float ty in two ? new[] { 0.38f, 0.66f } : new[] { 0.53f })
                            put(new[] { dot }, rightTick ? bx : 0.7f, rightTick ? 1.04f : bx, bot + full * ty, bot + full * ty);
                }
            }
        }

        // ───────────────────── 교통표지판 ─────────────────────
        static readonly Dictionary<string, Material> signMats = new Dictionary<string, Material>();
        static Material SignMat(string name)
        {
            Material m; if (signMats.TryGetValue(name, out m) && m != null) return m;
            var t = Resources.Load<Texture2D>("Signs/" + name);
            if (t == null) Debug.LogError("표지판 그림 없음: " + name); else { t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 8; }
            m = new Material(Resources.Load<Shader>("BusLeaves")) { mainTexture = t }; m.SetFloat("_Cutoff", 0.5f); if (!name.StartsWith("b_")) m.SetFloat("_Glow", 0.3f); // 반사지: 그늘에서도 밝다
            signMats[name] = m; return m;
        }

        /// <summary>표지판. tex = Resources/Signs 의 그림, plate = 아래 보조표지 그림(없으면 null).</summary>
        void Sign(Frame f, float x, float y, string tex, string plate, float size = 0.95f)
        {
            Vector2 p = f.W(x, y); Pole(p, 2.95f, 0.035f, Steel, "표지판 기둥");
            string back = tex == "stop" ? "b_oct" : tex == "slow" ? "b_slow" : tex.EndsWith("20") ? "b_disc" : tex == "park" || tex == "turn" ? "b_sq" : "b_tri";
            Quaternion face = Quaternion.LookRotation(f.Fwd3); Vector3 c = Geo.To3(p, 2.95f - size * 0.5f) - f.Fwd3 * 0.05f;
            SignQuad(tex, c, face, size, size); SignQuad(back, c + f.Fwd3 * 0.012f, face, size, size);
            if (plate == null) return;
            Vector3 q = c + Vector3.down * (size * 0.5f + 0.17f); SignQuad(plate, q, face, 0.8f, 0.28f);
            MeshTools.Box(root, q + f.Fwd3 * 0.014f, new Vector3(0.79f, 0.27f, 0.01f), 0.003f, Steel, face);
        }

        void SignQuad(string tex, Vector3 c, Quaternion face, float w, float h)
        {
            var g = MeshKit.Prim(PrimitiveType.Quad, root, c, new Vector3(w, h, 1f), SignMat(tex), face); g.name = "Sign_" + tex;
        }

        /// <summary>신호등: 회색 강관 기둥에서 차로 위로 뻗은 팔, 검은 가로형 4색(적·황·좌회전 화살표·녹).</summary>
        void SignalHead(Frame f, float poleX, int axis)
        {
            var pm = MeshKit.Lit(new Color(0.62f, 0.64f, 0.65f), 0.45f); var blk = MeshKit.Lit(new Color(0.035f, 0.037f, 0.04f), 0.25f);
            Quaternion face = Quaternion.LookRotation(f.Fwd3);
            const float hy = 4.75f, arm = 5.2f;
            Pole(f.W(poleX, 0f), 5.7f, 0.095f, pm, "신호등 지주");
            MeshKit.Prim(PrimitiveType.Cylinder, root, Geo.To3(f.W(poleX, 0f), 0.15f), new Vector3(0.42f, 0.15f, 0.42f), pm);
            float tip = -1.0f;
            MeshKit.Prim(PrimitiveType.Cylinder, root, Geo.To3(f.W((poleX + tip) * 0.5f, 0f), arm), new Vector3(0.11f, (poleX - tip) * 0.5f, 0.11f), pm, face * Quaternion.Euler(0, 0, 90));
            foreach (float bx in new[] { -0.65f, 0.45f }) MeshTools.Box(root, Geo.To3(f.W(bx, 0f), arm - 0.1f), new Vector3(0.06f, 0.3f, 0.06f), 0.01f, pm, face);
            MeshTools.Box(root, Geo.To3(f.W(-0.1f, -0.06f), hy), new Vector3(1.72f, 0.46f, 0.2f), 0.06f, blk, face);
            MeshTools.Box(root, Geo.To3(f.W(-0.1f, 0.05f), hy), new Vector3(1.92f, 0.64f, 0.02f), 0.008f, blk, face); // 배면판
            var hood = MeshTools.Lathe(new[] { V(0f, 0.185f), V(0.24f, 0.185f), V(0.24f, 0.173f), V(0f, 0.173f) }, 20);
            var lamps = new Renderer[4];
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = f.W(-0.1f + (-0.6f + i * 0.4f), -0.17f);
                var disc = MeshKit.Prim(PrimitiveType.Cylinder, root, Geo.To3(p, hy), new Vector3(0.33f, 0.012f, 0.33f), blk, face * Quaternion.Euler(90, 0, 0)).GetComponent<Renderer>();
                lamps[i] = i == 2 ? MeshTools.Obj("ArrowLamp", root, ArrowLamp(), blk, Geo.To3(p, hy) - f.Fwd3 * 0.02f, face).GetComponent<Renderer>() : disc;
                MeshTools.Obj("Hood", root, hood, blk, Geo.To3(p, hy), face * Quaternion.Euler(0, 90, 0));
            }
            C.Signal.Add(lamps, axis);
        }

        static Mesh arrowLamp;
        static Mesh ArrowLamp()
        {
            if (arrowLamp != null) return arrowLamp;
            arrowLamp = new Mesh { name = "ArrowLamp" };
            arrowLamp.vertices = new[] { new Vector3(-0.14f, 0, 0), new Vector3(-0.01f, 0.12f, 0), new Vector3(-0.01f, -0.12f, 0), new Vector3(-0.02f, 0.04f, 0), new Vector3(0.13f, 0.04f, 0), new Vector3(0.13f, -0.04f, 0), new Vector3(-0.02f, -0.04f, 0) };
            arrowLamp.triangles = new[] { 0, 1, 2, 3, 4, 5, 3, 5, 6 }; // 운전자 쪽(-Z)에서 보이는 방향
            arrowLamp.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            arrowLamp.RecalculateBounds(); return arrowLamp;
        }
    }
}
