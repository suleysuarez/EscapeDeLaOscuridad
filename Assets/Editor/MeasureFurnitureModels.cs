using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Writes a report with the size, pivot and materials of every model in
// Assets/Models/Furniture. It does not touch the open scene (the models are
// instantiated in a temporary preview scene).
// Run it from the menu: Tools > Escape > Measure Furniture Models.
// The report is written to <project>/Temp/furniture_report.txt.
public static class MeasureFurnitureModels
{
    const string ModelsFolder = "Assets/Models/Furniture";

    [MenuItem("Tools/Escape/Measure Furniture Models")]
    public static void Measure()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
        if (guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No hay modelos en " + ModelsFolder + ".", "OK");
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine("name | size x,y,z | pivot offset (center - origin) | min.y | renderers | materials (shader)");

        Scene preview = EditorSceneManager.NewPreviewScene();

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                continue;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, preview);
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                report.AppendLine(asset.name + " | no renderers");
                Object.DestroyImmediate(instance);
                continue;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            StringBuilder materials = new StringBuilder();
            foreach (Renderer r in renderers)
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null)
                    {
                        materials.Append(m.name).Append(" (").Append(m.shader != null ? m.shader.name : "no shader").Append("); ");
                    }
                }
            }

            report.AppendLine(string.Format(
                "{0} | {1:0.###},{2:0.###},{3:0.###} | {4:0.###},{5:0.###},{6:0.###} | {7:0.###} | {8} | {9}",
                asset.name,
                bounds.size.x, bounds.size.y, bounds.size.z,
                bounds.center.x, bounds.center.y, bounds.center.z,
                bounds.min.y,
                renderers.Length,
                materials));

            Object.DestroyImmediate(instance);
        }

        EditorSceneManager.ClosePreviewScene(preview);

        // Import scale of the first model, to know whether the file scale is applied.
        string firstPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        ModelImporter importer = AssetImporter.GetAtPath(firstPath) as ModelImporter;
        if (importer != null)
        {
            report.AppendLine();
            report.AppendLine("Importer (" + firstPath + "): globalScale=" + importer.globalScale
                              + ", useFileScale=" + importer.useFileScale
                              + ", materialImportMode=" + importer.materialImportMode);
        }

        string reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/furniture_report.txt"));
        File.WriteAllText(reportPath, report.ToString());

        Debug.Log("Furniture report written to " + reportPath + " (" + guids.Length + " models).");
    }
}
