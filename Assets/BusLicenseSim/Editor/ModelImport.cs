using UnityEditor;

namespace BusSim.EditorTools
{
    /// <summary>Resources/Models 의 FBX(Blender 로 만든 것): 재질은 게임 코드가 입히고, 메시는 합칠 수 있게 읽기 가능으로 가져온다.</summary>
    public class ModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Models/")) return;
            var m = (ModelImporter)assetImporter;
            m.isReadable = true; m.materialImportMode = ModelImporterMaterialImportMode.None; m.importAnimation = false; m.animationType = ModelImporterAnimationType.None;
            m.importCameras = false; m.importLights = false; m.globalScale = 1f; m.useFileScale = true; m.bakeAxisConversion = true;
            m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk; m.meshCompression = ModelImporterMeshCompression.Off;
        }
    }
}
