using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusSim
{
    /// <summary>
    /// Blender 로 만든 모델(Resources/Models/*.fbx)을 읽는다. FBX 안 오브젝트 이름은 "부분__재질" 꼴이고, 재질은 여기서 이름을 보고 입힌다.
    /// 모델 축: 원점은 바닥(또는 매다는 점), 앞(등·팔이 향하는 쪽)은 -Z.
    /// </summary>
    public static class ModelLib
    {
        public struct Part { public Mesh Mesh; public string Mat; public string Name; public Matrix4x4 M; }
        static readonly Dictionary<string, Part[]> cache = new Dictionary<string, Part[]>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static bool fixKnown; static Matrix4x4 Fix = Matrix4x4.identity;

        public static Part[] Get(string name)
        {
            Part[] p; if (cache.TryGetValue(name, out p)) return p;
            var go = Resources.Load<GameObject>("Models/" + name); var list = new List<Part>();
            if (go != null)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue; string n = mf.gameObject.name; int k = n.IndexOf("__"); string m = k >= 0 ? n.Substring(k + 2) : n; int dot = m.IndexOf('.'); if (dot >= 0) m = m.Substring(0, dot);
                    list.Add(new Part { Mesh = mf.sharedMesh, Mat = m, Name = k >= 0 ? n.Substring(0, k) : n, M = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                }
            if (name != "street_lamp" && !fixKnown) Get("street_lamp"); // 축 확인용
            if (name == "street_lamp" && list.Count > 0 && !fixKnown)
            {
                // 가로등 팔은 앞(-Z)으로 뻗어 있어야 한다. 반대로 들어왔으면 모든 모델을 180° 돌린다
                float z = 0f; int n = 0; foreach (var q in list) foreach (var v in q.Mesh.vertices) { var w = q.M.MultiplyPoint3x4(v); if (w.y > 9f) { z += w.z; n++; } }
                fixKnown = true; Fix = n > 0 && z / n > 0f ? Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0)) : Matrix4x4.identity; Debug.Log("MODEL axis fix " + (Fix != Matrix4x4.identity));
            }
            for (int i = 0; i < list.Count; i++) { var q = list[i]; q.M = Fix * q.M; list[i] = q; }
            cache[name] = p = list.ToArray(); return p;
        }

        static Material Model(string key, Color c, float metal, float smooth, string tex = null, Color emit = default(Color))
        {
            Material m; if (mats.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Resources.Load<Shader>("BusModel")); m.SetColor("_Color", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Glossiness", smooth); m.SetColor("_EmissionColor", emit);
            if (tex != null)
            {
                var t = Resources.Load<Texture2D>(tex); if (t != null) { t.anisoLevel = 4; m.mainTexture = t; }
                var nrm = tex.EndsWith("_diff") ? Resources.Load<Texture2D>(tex.Substring(0, tex.Length - 5) + "_nor_gl") : null; if (nrm != null) m.SetTexture("_BumpMap", nrm);
            }
            mats[key] = m; return m;
        }

        /// <summary>재질 이름 → 게임 재질.</summary>
        public static Material Mat(string key)
        {
            switch (key)
            {
                case "housing": return Model(key, new Color(0.06f, 0.065f, 0.07f), 0.3f, 0.45f);
                case "steel": return Model(key, new Color(0.56f, 0.58f, 0.60f), 0.65f, 0.5f);
                case "galv": return Model(key, new Color(0.66f, 0.68f, 0.69f), 0.7f, 0.45f);
                case "stainless": return Model(key, new Color(0.78f, 0.79f, 0.80f), 0.9f, 0.75f);
                case "fence": return Model(key, new Color(0.74f, 0.76f, 0.77f), 0.4f, 0.45f);
                case "frame": return Model(key, new Color(0.22f, 0.24f, 0.26f), 0.6f, 0.45f);
                case "reflector": return Model(key, new Color(0.95f, 0.75f, 0.05f), 0f, 0.6f, null, new Color(0.18f, 0.13f, 0f));
                case "glass_lit": return Model(key, new Color(0.9f, 0.9f, 0.85f), 0f, 0.8f, null, new Color(0.35f, 0.35f, 0.32f));
                case "wood": return Model(key, new Color(0.45f, 0.30f, 0.18f), 0f, 0.3f);
                case "signbus": return Model(key, Color.white, 0f, 0.4f, "Tex/signbus");
                case "sign50": return Model(key, Color.white, 0f, 0.4f, "Tex/sign50");
                // 시험장 건물(로드뷰를 보고 만든 것)
                case "tc_panel": return Model(key, new Color(0.86f, 0.87f, 0.87f), 0.15f, 0.35f, "Tex/tc_panel");
                case "tc_curtain": return Model(key, new Color(0.85f, 0.9f, 0.9f), 0.4f, 0.85f, "Tex/tc_curtain");
                case "tc_sign": return Model(key, new Color(0.9f, 0.9f, 0.9f), 0f, 0.4f, "Tex/tc_sign");
                case "tc_plate": return Model(key, new Color(0.88f, 0.88f, 0.88f), 0.2f, 0.4f, "Tex/tc_plate");
                case "tc_glass": return Model(key, new Color(0.16f, 0.27f, 0.27f), 0.5f, 0.9f);
                case "shutter": return Model(key, new Color(0.38f, 0.39f, 0.41f), 0.5f, 0.4f);
                case "roof": return Model(key, new Color(0.48f, 0.49f, 0.49f), 0f, 0.1f);
                case "roofgreen": return Model(key, new Color(0.30f, 0.55f, 0.46f), 0.3f, 0.5f);
                case "shadow": return Model(key, new Color(0.05f, 0.05f, 0.05f), 0f, 0f);
                // 다른 차(Tools/Models/cars.py)
                case "cglass": return Model(key, new Color(0.07f, 0.09f, 0.10f), 0.5f, 0.92f);
                case "trim": return Model(key, new Color(0.05f, 0.05f, 0.055f), 0.1f, 0.35f);
                case "tire": return Model(key, new Color(0.035f, 0.035f, 0.04f), 0f, 0.15f);
                case "rim": return Model(key, new Color(0.70f, 0.72f, 0.74f), 0.8f, 0.6f);
                case "chrome": return Model(key, new Color(0.80f, 0.81f, 0.82f), 0.9f, 0.8f);
                case "headlamp": return Model(key, new Color(0.85f, 0.87f, 0.88f), 0.6f, 0.9f, null, new Color(0.10f, 0.10f, 0.09f));
                case "taillamp": return Model(key, new Color(0.45f, 0.04f, 0.03f), 0.2f, 0.85f);
                case "lampoff": return Model(key, new Color(0.55f, 0.30f, 0.08f), 0.2f, 0.8f);
                case "plate": return Model(key, new Color(0.92f, 0.92f, 0.90f), 0f, 0.4f);
                case "cargo": return Model(key, new Color(0.16f, 0.28f, 0.58f), 0.2f, 0.4f);
                case "glass":
                    {
                        Material m; if (mats.TryGetValue(key, out m) && m != null) return m;
                        m = new Material(Resources.Load<Shader>("BusGlass")) { mainTexture = Texture2D.blackTexture }; m.SetColor("_Tint", new Color(0.70f, 0.80f, 0.82f, 0.25f)); mats[key] = m; return m;
                    }
                default:
                    if (key.Length > 2 && key[1] == '_') return CityMat(key);
                    return Model(key, Color.white, 0.1f, 0.35f, "Models/Tex/" + key + "_diff"); // Poly Haven 모델: 같은 이름의 사진 텍스처
            }
        }

        /// <summary>차 도장: 색마다 하나.</summary>
        public static Material Paint(Color c) { return Model("paint" + ColorUtility.ToHtmlStringRGB(c), c, 0.35f, 0.72f); }

        static Color Hex(string h) { Color c; return ColorUtility.TryParseHtmlString("#" + h, out c) ? c : Color.gray; }
        /// <summary>건물 생성기(Tools/Models/city.py)의 재질: w_종류_색(벽), g_색(유리), f_색(틀), s_색(간판), r_색(지붕), d_색(안쪽).</summary>
        /// <summary>건물 외벽과 같은 재질(종류: stone·conc·tile·brick·panel·plaster, 색: 16진수).</summary>
        public static Material CityWall(string kind, string hex) { return CityMat("w_" + kind + "_" + hex); }
        static Material CityMat(string key)
        {
            Material m; if (mats.TryGetValue(key, out m) && m != null) return m;
            char k = key[0]; string rest = key.Substring(2);
            if (k == 'w')
            {
                int u = rest.IndexOf('_'); string kind = u > 0 ? rest.Substring(0, u) : "plaster"; Color c = Hex(u > 0 ? rest.Substring(u + 1) : rest);
                string tex = kind == "panel" ? "Tex/tc_panel" : kind == "stone" ? "Tex/w_stone" : kind == "tile" ? "Tex/w_tile" : kind == "brick" ? "Tex/fac_brick" : kind == "conc" ? "Tex/concrete_wall_008" : "Tex/w_plaster";
                float tile = kind == "panel" ? 4f : kind == "stone" ? 2.4f : kind == "tile" ? 1.2f : kind == "brick" ? 12.8f : kind == "conc" ? 2.71f : 4f;
                m = Model(key, kind == "brick" ? Color.Lerp(Color.white, c, 0.3f) : c, kind == "panel" ? 0.25f : 0f, kind == "panel" ? 0.45f : 0.15f, tex);
                m.mainTextureScale = new Vector2(1f / tile, 1f / (kind == "brick" ? 7.2f : tile)); return m;
            }
            Color col = Hex(rest);
            switch (k)
            {
                case 'g': return Model(key, col * 0.75f, 0.6f, 0.93f);
                case 'f': return Model(key, col, 0.5f, 0.5f);
                case 's': return Model(key, col, 0f, 0.55f, null, col * 0.25f);
                case 'r': return Model(key, col, 0f, 0.1f);
                default: return Model(key, col, 0f, 0.05f);
            }
        }

        /// <summary>모델 하나를 오브젝트로 놓는다(렌즈처럼 따로 켜고 꺼야 하는 것). 부분 이름 → 렌더러.</summary>
        public static Dictionary<string, Renderer> Place(string name, Transform parent, Vector3 pos, Quaternion rot, bool shadows = true)
        {
            var d = new Dictionary<string, Renderer>(); var root = new GameObject(name).transform; root.SetParent(parent, false); root.position = pos; root.rotation = rot;
            foreach (var p in Get(name))
            {
                var go = new GameObject(p.Name); go.transform.SetParent(root, false); go.transform.localPosition = p.M.GetColumn(3); go.transform.localRotation = p.M.rotation; go.transform.localScale = p.M.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(p.Mat); r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; d[p.Name] = r;
            }
            return d;
        }

        /// <summary>같은 모델을 많이 놓을 때: 160 m 칸·재질별로 묶어 한 메시로 합친다.</summary>
        public class Scatter
        {
            readonly Dictionary<string, List<CombineInstance>> d = new Dictionary<string, List<CombineInstance>>(); public int Count;
            public void Add(string name, Vector3 pos, Quaternion rot, float scale = 1f)
            {
                var parts = Get(name); if (parts.Length == 0) return; Count++; var w = Matrix4x4.TRS(pos, rot, Vector3.one * scale);
                string cell = Mathf.FloorToInt(pos.x / 160f) + "," + Mathf.FloorToInt(pos.z / 160f);
                foreach (var p in parts)
                {
                    string k = p.Mat + "|" + cell; List<CombineInstance> l; if (!d.TryGetValue(k, out l)) d[k] = l = new List<CombineInstance>();
                    for (int s = 0; s < p.Mesh.subMeshCount; s++) l.Add(new CombineInstance { mesh = p.Mesh, subMeshIndex = s, transform = w * p.M });
                }
            }
            public void Build(Transform parent, string name, int layer, bool shadows = true)
            {
                foreach (var kv in d)
                {
                    var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(kv.Value.ToArray(), true, true); m.RecalculateBounds();
                    var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = layer; go.AddComponent<MeshFilter>().sharedMesh = m;
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(kv.Key.Substring(0, kv.Key.IndexOf('|'))); r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
            }
        }
    }
}
