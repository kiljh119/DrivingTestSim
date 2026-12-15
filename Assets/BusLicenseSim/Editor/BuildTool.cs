using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BusSim.EditorTools
{
    /// <summary>메뉴 Bus License > Build Windows exe : Build 폴더에 실행 파일을 만든다.</summary>
    public static class BuildTool
    {
        const string Dir = "Assets/BusLicenseSim";
        const string ScenePath = Dir + "/BusLicense.unity";

        [MenuItem("Bus License/Build Windows exe")]
        public static void Build()
        {
            Prepare();
            // 처음에는 창 모드로 열고 테두리를 끌어 크기를 바꿀 수 있게 한다
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.allowFullscreenSwitch = true;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Icon.png");
            if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            string exe = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "BusLicenseSim.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            var rep = BuildPipeline.BuildPlayer(new[] { new EditorBuildSettingsScene(ScenePath, true) }, exe,
                BuildTarget.StandaloneWindows64, BuildOptions.None);
            bool ok = rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            Debug.Log("[BuildTool] " + rep.summary.result + " -> " + exe);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
            else if (ok) EditorUtility.RevealInFinder(exe);
        }

        // 코드에서 Shader.Find 로만 쓰는 셰이더는 빌드에서 빠지므로 Resources 머티리얼로 포함시킨다.
        static void Prepare()
        {
            Directory.CreateDirectory(Dir + "/Resources");
            PadAxes();
            Keep("KeepLit", MeshKit.IsSRP ? "Universal Render Pipeline/Lit" : "Standard");
            Keep("KeepUnlit", MeshKit.IsSRP ? "Universal Render Pipeline/Unlit" : "Unlit/Color");
            Keep("KeepSky", "Skybox/Procedural");
            if (!File.Exists(ScenePath))
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                RenderSettings.fog = true; // 안개 셰이더 변형 포함
                RenderSettings.fogMode = FogMode.Exponential;
                EditorSceneManager.SaveScene(s, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        // XInput 이 아닌 패드(PS·스위치)를 읽을 축 BusPad1~8 을 InputManager 에 등록한다.
        static void PadAxes()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset")[0]);
            var axes = so.FindProperty("m_Axes");
            for (int i = 0; i < axes.arraySize; i++) if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == "BusPad1") return;
            for (int k = 0; k < 8; k++)
            {
                axes.arraySize++;
                var a = axes.GetArrayElementAtIndex(axes.arraySize - 1);
                a.FindPropertyRelative("m_Name").stringValue = "BusPad" + (k + 1);
                foreach (var n in new[] { "descriptiveName", "descriptiveNegativeName", "negativeButton", "positiveButton", "altNegativeButton", "altPositiveButton" }) a.FindPropertyRelative(n).stringValue = "";
                a.FindPropertyRelative("gravity").floatValue = 0f; a.FindPropertyRelative("dead").floatValue = 0f; a.FindPropertyRelative("sensitivity").floatValue = 1f;
                a.FindPropertyRelative("snap").boolValue = false; a.FindPropertyRelative("invert").boolValue = false;
                a.FindPropertyRelative("type").intValue = 2; // 조이스틱 축
                a.FindPropertyRelative("axis").intValue = k; a.FindPropertyRelative("joyNum").intValue = 0;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Keep(string name, string shader)
        {
            string p = Dir + "/Resources/" + name + ".mat";
            var sh = Shader.Find(shader);
            if (sh == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) AssetDatabase.CreateAsset(new Material(sh), p);
            else m.shader = sh;
        }
    }
}