using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>시험 코스의 길. First = 이 길을 쓰기 시작하는 과제 번호(주차 과제 앞뒤로 나뉜다).</summary>
    public class RouteLeg
    {
        public struct Turn { public float S, End, Deg; }
        public readonly List<Vector2> P;
        public readonly float[] S;
        public readonly int First;
        public readonly List<Turn> Turns = new List<Turn>();
        public float Length { get { return S[S.Length - 1]; } }

        public RouteLeg(List<Vector2> pts, int first)
        {
            P = Geo.Resample(Geo.RemoveDuplicates(pts, false), 0.5f); First = first; S = new float[P.Count];
            float acc = 0f, start = -1f, last = 0f;
            for (int i = 1; i < P.Count; i++)
            {
                S[i] = S[i - 1] + (P[i] - P[i - 1]).magnitude;
                if (i < 2) continue;
                float d = Vector2.SignedAngle(P[i] - P[i - 1], P[i - 1] - P[i - 2]); // 오른쪽 +
                if (Mathf.Abs(d) > 0.4f)
                {
                    if (start >= 0f && acc * d < 0f) Close(last, ref acc, ref start);
                    if (start < 0f) start = S[i - 1];
                    acc += d; last = S[i];
                }
                else if (start >= 0f && S[i] - last > 2.5f) Close(last, ref acc, ref start);
            }
            if (start >= 0f) Close(last, ref acc, ref start);
        }

        void Close(float end, ref float acc, ref float start)
        {
            if (Mathf.Abs(acc) > 40f) Turns.Add(new Turn { S = start, End = end, Deg = acc });
            acc = 0f; start = -1f;
        }

        public Vector2 At(float s, out Vector2 dir)
        {
            int lo = 0, hi = S.Length - 1; s = Mathf.Clamp(s, 0f, Length);
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (S[m] <= s) lo = m; else hi = m; }
            dir = (P[hi] - P[lo]).normalized; return Vector2.Lerp(P[lo], P[hi], Mathf.InverseLerp(S[lo], S[hi], s));
        }
    }

    /// <summary>길 안내(연습 도움 기능, 실제 시험장에는 없음): 노면의 파란 진행 표시와 다음 방향 문구.</summary>
    public class RouteGuide : MonoBehaviour
    {
        static int on = -1;
        public static bool On
        {
            get { if (on < 0) on = PhoneDash.TestMode ? 1 : PlayerPrefs.GetInt("guide", 1); return on == 1; }
            set { on = value ? 1 : 0; if (!PhoneDash.TestMode) { PlayerPrefs.SetInt("guide", on); PlayerPrefs.Save(); } }
        }

        public string Text = "";
        public int Dir;
        public float S, Off;
        public RouteLeg Leg;
        CourseData C; Mesh mesh; Renderer rend; Vector2 prev; bool seeded;
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Color> col = new List<Color>(); readonly List<int> tri = new List<int>();

        public static RouteGuide Create(Transform parent, CourseData c)
        {
            var g = new GameObject("RouteGuide"); g.transform.SetParent(parent, false);
            var r = g.AddComponent<RouteGuide>(); r.C = c;
            r.mesh = new Mesh { name = "RouteGuide" }; r.mesh.MarkDynamic(); g.AddComponent<MeshFilter>().sharedMesh = r.mesh;
            r.rend = g.AddComponent<MeshRenderer>(); r.rend.enabled = false;
            r.rend.sharedMaterial = new Material(Resources.Load<Shader>("BusText")) { mainTexture = Texture2D.whiteTexture };
            r.rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return r;
        }
        void OnDestroy() { if (mesh != null) Destroy(mesh); }

        static void Seek(Vector2 p, float h, RouteLeg l, float from, float to, bool byHeading, out float s, out float cost)
        {
            s = Mathf.Max(0f, from); cost = 1e9f; Vector2 f = Geo.Fwd(h);
            for (int i = 1; i < l.P.Count; i++)
            {
                if (l.S[i] < from || l.S[i] > to) continue;
                float d = (l.P[i] - p).magnitude; if (byHeading && Vector2.Dot(f, (l.P[i] - l.P[i - 1]).normalized) < 0.3f) d += 25f;
                if (d < cost) { cost = d; s = l.S[i]; }
            }
        }

        public void Tick(BusController b, ExamManager ex, bool driving)
        {
            Text = ""; Dir = 0; rend.enabled = false;
            if (!driving || C.Legs.Count == 0) { seeded = false; return; }
            Vector2 p = b.Pos + Geo.Fwd(b.Heading) * b.Spec.Wheelbase; float cost;
            bool free = ex.CurIndex >= C.Tasks.Count; // 돌발 연습: 어느 길인지 위치로 찾는다
            RouteLeg l = Leg;
            if (!free) { l = C.Legs[0]; foreach (var q in C.Legs) if (q.First <= ex.CurIndex) l = q; }
            if (!seeded || l != Leg || (p - prev).magnitude > 5f || Off > 8f)
            {
                if (free)
                {
                    float best = 1e9f;
                    foreach (var q in C.Legs) { float s0; Seek(p, b.Heading, q, 0f, 1e9f, true, out s0, out cost); if (cost < best) { best = cost; l = q; S = s0; } }
                }
                else Seek(p, b.Heading, l, 0f, 1e9f, true, out S, out cost);
                Leg = l; seeded = true;
            }
            float ns; Seek(p, b.Heading, Leg, S - 4f, S + 6f, false, out ns, out Off); S = ns; prev = p;
            if (!On || b.Gear < 0) return;
            bool parking = ex.Current != null && ex.Current.Active && (ex.Current is TurnaroundTask || ex.Current is ParallelTask || ex.Current is RegularTParkTask);
            float left = Leg.Length - S;

            // 다음 방향
            if (left <= 4f) Text = parking ? "주차 설명대로 조작" : "";
            else
            {
                foreach (var t in Leg.Turns)
                {
                    if (t.End < S + 1f) continue;
                    float d = t.S - S; if (d > 60f) break;
                    Dir = t.Deg > 0 ? 1 : -1;
                    string how = Mathf.Abs(t.Deg) > 105f ? (Dir > 0 ? "오른쪽으로 계속" : "왼쪽으로 계속") : Dir > 0 ? "우회전" : "좌회전";
                    Text = d > 2f ? Mathf.CeilToInt(d) + "m 앞 " + how : "지금 " + how; break;
                }
                if (Text == "") Text = "직진";
                if (Off > 4f) { Text = "파란 표시까지 직진"; Dir = 0; } // 길에서 떨어져 시작하는 연습
            }

            // 노면 표시: 앞 3m 부터 36m 까지 2.5m 간격의 ∧ 표시
            v.Clear(); col.Clear(); tri.Clear();
            for (float s = Mathf.Ceil((S + 3f) / 2.5f) * 2.5f; s < Mathf.Min(S + 36f, Leg.Length); s += 2.5f)
            {
                Vector2 f, c = Leg.At(s, out f), r = new Vector2(f.y, -f.x);
                var k = new Color(0.10f, 0.55f, 1f, 0.62f * Mathf.Clamp01((S + 37f - s) / 12f) * Mathf.Clamp01((s - S - 1.5f) / 2.5f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 tip = c + f * 0.45f, o = c + r * 0.55f * side, back = f * 0.42f; int i0 = v.Count;
                    Put(tip, k); Put(o, k); Put(o - back, k); Put(tip - back, k);
                    int a = side > 0 ? 1 : 2, e = side > 0 ? 2 : 1, g = side > 0 ? 2 : 3, w = side > 0 ? 3 : 2; // 위에서 보이는 감김 순서
                    tri.Add(i0); tri.Add(i0 + a); tri.Add(i0 + e); tri.Add(i0); tri.Add(i0 + g); tri.Add(i0 + w);
                }
            }
            mesh.Clear(); if (v.Count == 0) return;
            mesh.SetVertices(v); mesh.SetColors(col); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); rend.enabled = true;
        }
        void Put(Vector2 q, Color k) { v.Add(Geo.To3(q, C.Height(q) + 0.045f)); col.Add(k); }
    }
}
