using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the monster of the game in the scene from the data made by tools/monster/generate_monster.py:
// organic faceted low-poly meshes (torso with ribs, face with black sockets and open mouth, long arms,
// big hands with curved claws, bent legs, ragged shorts, boots) and three small procedural textures.
// The joints keep the names the MonsterAnimator moves (Hips, Spine, Neck, Head, Shoulder*, Elbow*,
// Hip*, Knee*, Finger*...), so the animation keeps working.
// Run it from the menu: Tools > Escape > Build Monster (Model).
// To change the shape, edit tools/monster/generate_monster.py, run it (python tools/monster/generate_monster.py)
// and run this menu again.
// Safe to run more than once: it rebuilds the model and keeps the position of an existing monster.
public static class BuildMonster
{
    const string RootName = "Monster";
    const string DataPath = "Assets/Models/Monster/monster_data.json";
    const string MeshFolder = "Assets/Models/Monster";
    const string MaterialsFolder = "Assets/Materials";
    const string TexturesFolder = "Assets/Textures";

    // Where a new monster stands: in the clear strip of the living room, 8 units from the start.
    static readonly Vector3 DefaultPosition = new Vector3(0f, 0f, 8f);
    const float DefaultYaw = 180f; // facing the player start
    const float ModelScale = 1.25f; // the model is 2.7 tall, so about 3.4 in the game (the player is 2)

    // ---- data written by the Python generator ----
    [System.Serializable] class RigJoint { public string name; public string parent; public float[] pos; public float[] rot; }
    [System.Serializable] class RigPart { public string name; public string joint; public string mesh; public string material; public float[] pos; public float[] rot; public float[] scale; }
    [System.Serializable] class MeshData { public string name; public string material; public float[] v; public float[] uv; public int[] t; }
    [System.Serializable] class MonsterData { public RigJoint[] joints; public RigPart[] parts; public MeshData[] meshes; }

    [MenuItem("Tools/Escape/Build Monster (Model)")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de construir el monstruo.", "OK");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        if (!File.Exists(DataPath))
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "No encuentro " + DataPath + ".\nEjecuta en una terminal:\npython tools/monster/generate_monster.py", "OK");
            return;
        }

        MonsterData data = JsonUtility.FromJson<MonsterData>(File.ReadAllText(DataPath));

        Vector3 position = DefaultPosition;
        float yaw = DefaultYaw;

        GameObject previous = GameObject.Find(RootName);
        if (previous != null)
        {
            position = previous.transform.position;
            yaw = previous.transform.eulerAngles.y;
            Undo.DestroyObjectImmediate(previous);
        }

        // Old meshes of the first version (made of tubes) are not used any more.
        AssetDatabase.DeleteAsset(MeshFolder + "/Mesh_Tube6.asset");
        AssetDatabase.DeleteAsset(MeshFolder + "/Mesh_Tube8.asset");

        Dictionary<string, Material> materials = CreateMaterials();
        Dictionary<string, Mesh> meshes = CreateMeshes(data);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Monster");
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        // Joints (the order in the file puts every parent before its children).
        Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
        joints[""] = root.transform;
        foreach (RigJoint j in data.joints)
        {
            GameObject go = new GameObject(j.name);
            go.transform.SetParent(joints[j.parent], false);
            go.transform.localPosition = ToVector(j.pos);
            go.transform.localRotation = Quaternion.Euler(ToVector(j.rot));
            joints[j.name] = go.transform;
        }

        // Parts: a mesh on a joint.
        foreach (RigPart part in data.parts)
        {
            GameObject go = new GameObject(part.name);
            go.transform.SetParent(joints[part.joint], false);
            go.transform.localPosition = ToVector(part.pos);
            go.transform.localRotation = Quaternion.Euler(ToVector(part.rot));
            go.transform.localScale = ToVector(part.scale);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[part.mesh];
            go.AddComponent<MeshRenderer>().sharedMaterial = materials[part.material];
        }

        // Physics and animation.
        CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 1.35f, 0f);
        capsule.radius = 0.45f;
        capsule.height = 2.7f;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        root.AddComponent<MonsterAnimator>();

        // Bigger than life: the whole monster (model and collider) is scaled.
        root.transform.localScale = Vector3.one * ModelScale;

        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        Debug.Log("Monster built at " + position + " (" + data.parts.Length + " parts, "
                  + data.meshes.Length + " meshes). Save the scene with Ctrl+S. "
                  + "In Play: U Idle, I Walk, O Run, J Search, K React, L Capture.");
    }

    // ---------- Meshes ----------

    static Dictionary<string, Mesh> CreateMeshes(MonsterData data)
    {
        Dictionary<string, Mesh> result = new Dictionary<string, Mesh>();

        foreach (MeshData md in data.meshes)
        {
            int count = md.v.Length / 3;
            Vector3[] vertices = new Vector3[count];
            Vector2[] uvs = new Vector2[count];

            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(md.v[i * 3], md.v[i * 3 + 1], md.v[i * 3 + 2]);
                uvs[i] = new Vector2(md.uv[i * 2], md.uv[i * 2 + 1]);
            }

            Mesh mesh = new Mesh();
            mesh.name = "Mesh_" + md.name;
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = md.t;
            mesh.RecalculateNormals(); // every triangle has its own vertices, so the shading is flat (faceted)
            mesh.RecalculateBounds();

            string path = MeshFolder + "/Mesh_" + md.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            result[md.name] = mesh;
        }

        return result;
    }

    // ---------- Materials and textures ----------

    static Dictionary<string, Material> CreateMaterials()
    {
        Dictionary<string, Material> result = new Dictionary<string, Material>();
        result["skin"] = TexturedMaterial("Mat_Monster_Skin", "Tex_MonsterSkin", 0.08f);
        result["head"] = TexturedMaterial("Mat_Monster_Head", "Tex_MonsterHead", 0.08f);
        result["cloth"] = TexturedMaterial("Mat_Monster_Cloth", "Tex_MonsterCloth", 0.05f);
        result["claw"] = FlatMaterial("Mat_Monster_Claw", new Color(0.1f, 0.07f, 0.07f), 0.3f);
        return result;
    }

    static Material TexturedMaterial(string name, string textureName, float smoothness)
    {
        string texturePath = TexturesFolder + "/" + textureName + ".png";

        // Sharp from a distance: trilinear and anisotropic filtering (see ImproveVisualQuality).
        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (importer != null && (importer.anisoLevel < 8 || importer.filterMode != FilterMode.Trilinear))
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }

        Material mat = LoadOrCreate(name);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material FlatMaterial(string name, Color color, float smoothness)
    {
        Material mat = LoadOrCreate(name);
        mat.SetColor("_BaseColor", color);
        mat.SetTexture("_BaseMap", null);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material LoadOrCreate(string name)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        return mat;
    }

    static Vector3 ToVector(float[] a)
    {
        return new Vector3(a[0], a[1], a[2]);
    }
}
