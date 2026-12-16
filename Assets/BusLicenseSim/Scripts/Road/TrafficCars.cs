using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusSim
{
    /// <summary>
    /// 도로주행 코스의 다른 차 모양(Tools/Models/cars.py 로 Blender 에서 만든 7종). 차체는 재질별 한 덩어리,
    /// 바퀴 4개와 깜빡이·브레이크등은 따로 두어 바퀴는 굴리고 등은 켜고 끈다.
    /// </summary>
    public static class TrafficCars
    {
        public static readonly string[] Names = { "car_sedan", "car_suv", "car_compact", "car_mini", "car_van", "car_truck", "car_taxi" };
        public static readonly float[] Length = { 4.88f, 4.65f, 4.20f, 3.60f, 5.15f, 5.10f, 4.88f };
        // 흔한 정도(%): 세단, SUV, 소형, 경차, 승합, 1톤 트럭, 택시
        static readonly int[] Share = { 30, 24, 14, 10, 7, 9, 6 };

        class Proto { public Mesh Body; public string[] BodyMats; public Mesh[] Wheel = new Mesh[4]; public string[][] WheelMats = new string[4][]; public Vector3[] WheelPos = new Vector3[4]; public Mesh[] Lamp = new Mesh[6]; public float R = 0.32f; }
        static readonly Dictionary<int, Proto> protos = new Dictionary<int, Proto>();
        static readonly string[] WheelTag = { "wheelFL", "wheelFR", "wheelRL", "wheelRR" }, LampTag = { "indFL", "indRL", "indFR", "indRR", "brakeL", "brakeR" };

        public static int Pick(System.Random rnd) { int r = rnd.Next(100); for (int k = 0; k < Share.Length; k++) { if (r < Share[k]) return k; r -= Share[k]; } return 0; }

        /// <summary>종류에 맞는 색(택시는 흰·주황, 트럭은 흰·파랑).</summary>
        public static Color Color(int kind, Color common, System.Random rnd)
        {
            if (kind == 6) return rnd.Next(3) == 0 ? new Color(0.90f, 0.50f, 0.12f) : new Color(0.90f, 0.90f, 0.88f);
            if (kind == 5) return rnd.Next(3) == 0 ? new Color(0.20f, 0.32f, 0.62f) : new Color(0.90f, 0.90f, 0.89f);
            return common;
        }

        static Proto Load(int kind)
        {
            Proto p; if (protos.TryGetValue(kind, out p)) return p;
            var parts = ModelLib.Get(Names[kind]); if (parts.Length == 0) { protos[kind] = null; return null; }
            // 앞바퀴가 +Z 쪽에 오도록 돌린다
            float zf = 0f, zr = 0f; foreach (var q in parts) { Vector3 c = q.M.GetColumn(3); if (q.Name.StartsWith("wheelF")) zf += c.z; else if (q.Name.StartsWith("wheelR")) zr += c.z; }
            Matrix4x4 F = zf < zr ? Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0)) : Matrix4x4.identity;
            p = new Proto(); var body = new Dictionary<string, List<CombineInstance>>(); var wheel = new Dictionary<string, List<CombineInstance>>[4]; for (int i = 0; i < 4; i++) wheel[i] = new Dictionary<string, List<CombineInstance>>();
            for (int i = 0; i < 4; i++) foreach (var q in parts) if (q.Name == WheelTag[i] && q.Mat == "tire") { p.WheelPos[i] = (F * q.M).GetColumn(3); p.R = Mathf.Max(0.2f, p.WheelPos[i].y); }
            foreach (var q in parts)
            {
                var M = F * q.M; int w = System.Array.IndexOf(WheelTag, q.Name), l = System.Array.IndexOf(LampTag, q.Name);
                if (l >= 0) { var m = new Mesh(); m.CombineMeshes(new[] { new CombineInstance { mesh = q.Mesh, transform = M } }, true, true); m.RecalculateBounds(); p.Lamp[l] = m; continue; }
                var dict = w >= 0 ? wheel[w] : body; if (w >= 0) M = Matrix4x4.Translate(-p.WheelPos[w]) * M;
                List<CombineInstance> lst; if (!dict.TryGetValue(q.Mat, out lst)) dict[q.Mat] = lst = new List<CombineInstance>();
                for (int s = 0; s < q.Mesh.subMeshCount; s++) lst.Add(new CombineInstance { mesh = q.Mesh, subMeshIndex = s, transform = M });
            }
            p.Body = Merge(body, out p.BodyMats);
            for (int i = 0; i < 4; i++) p.Wheel[i] = Merge(wheel[i], out p.WheelMats[i]);
            protos[kind] = p; return p;
        }

        static Mesh Merge(Dictionary<string, List<CombineInstance>> d, out string[] mats)
        {
            var subs = new List<CombineInstance>(); var names = new List<string>();
            foreach (var kv in d) { var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(kv.Value.ToArray(), true, true); subs.Add(new CombineInstance { mesh = m, transform = Matrix4x4.identity }); names.Add(kv.Key); }
            var r = new Mesh { indexFormat = IndexFormat.UInt32, name = "TrafficCar" }; r.CombineMeshes(subs.ToArray(), false, false); r.RecalculateBounds(); mats = names.ToArray(); return r;
        }

        static Material[] Mats(string[] names, Material paint) { var a = new Material[names.Length]; for (int i = 0; i < a.Length; i++) a[i] = names[i] == "paint" ? paint : ModelLib.Mat(names[i]); return a; }

        /// <summary>차 하나. lights 에는 왼앞·왼뒤·오른앞·오른뒤 깜빡이, 왼·오른 브레이크등 순서로 넣는다. 모델이 없으면 null.</summary>
        public static Transform Make(Transform parent, Color c, int kind, List<Renderer> lights, List<Transform> wheels, out float wheelR)
        {
            wheelR = 0.32f; var p = Load(kind); if (p == null) return null; wheelR = p.R; var paint = ModelLib.Paint(c);
            var t = new GameObject("AICar").transform; t.SetParent(parent, false);
            var b = t.gameObject.AddComponent<MeshFilter>(); b.sharedMesh = p.Body; t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = Mats(p.BodyMats, paint);
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject(WheelTag[i]).transform; w.SetParent(t, false); w.localPosition = p.WheelPos[i];
                w.gameObject.AddComponent<MeshFilter>().sharedMesh = p.Wheel[i]; w.gameObject.AddComponent<MeshRenderer>().sharedMaterials = Mats(p.WheelMats[i], paint); wheels.Add(w);
            }
            for (int i = 0; i < 6; i++)
            {
                var g = new GameObject(LampTag[i]); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = p.Lamp[i] ?? new Mesh();
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = ModelLib.Mat("lampoff"); r.shadowCastingMode = ShadowCastingMode.Off; lights.Add(r);
            }
            return t;
        }
    }
}
