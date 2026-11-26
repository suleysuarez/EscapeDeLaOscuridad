using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Replaces the capsule of the player with the character: a young adventurer in an olive hooded jacket with a
// backpack, holding a flashlight, built from the data of tools/player/generate_player.py.
//   - The Player object, its CharacterController (2 x 0.5), PlayerMovement, the camera, the Flashlight and the Halo
//     are kept. Only the capsule (MeshFilter + MeshRenderer on the Player) is removed.
//   - A child "Model" is added (feet at the bottom of the CharacterController) with the joints and the parts.
//   - PlayerAnimator (the animation) and PlayerCrouch (Left Ctrl) are added to the Player.
//   - The light of the Flashlight is moved to the lens of the flashlight in the hand, with the same direction.
// Run it from the menu: Tools > Escape > Build Player (Character). Safe to run more than once.
// To change the look: edit tools/player/generate_player.py, run it (python tools/player/generate_player.py
// --preview imagen.png draws the result without opening Unity) and run this menu again.
public static class BuildPlayer
{
    const string PlayerName = "Player";

    // The model is scaled up from the feet so that he is easy to see from the isometric camera in a house that is
    // twice as big as in the first design. The CharacterController (his real, physical size) does not change.
    const float ModelScale = 1.4f;
    const string ModelName = "Model";
    const string DataPath = "Assets/Models/Player/player_data.json";
    const string MeshFolder = "Assets/Models/Player";
    const string MaterialsFolder = "Assets/Materials";
    const string TexturesFolder = "Assets/Textures";

    [System.Serializable] class RigJoint { public string name; public string parent; public float[] pos; public float[] rot; }
    [System.Serializable] class RigPart { public string name; public string joint; public string mesh; public string material; public float[] pos; public float[] rot; public float[] scale; }
    [System.Serializable] class MeshData { public string name; public string material; public float[] v; public float[] uv; public int[] t; }
    [System.Serializable] class PlayerData { public RigJoint[] joints; public RigPart[] parts; public MeshData[] meshes; }

    // material key -> texture file (the same as in the generator)
    static readonly Dictionary<string, string> Textures = new Dictionary<string, string>
    {
        { "jacket", "Tex_PlayerJacket.png" }, { "tee", "Tex_PlayerTee.png" }, { "pants", "Tex_PlayerPants.png" },
        { "boots", "Tex_PlayerBoots.png" }, { "pack", "Tex_PlayerPack.png" }, { "hair", "Tex_PlayerHair.png" },
        { "skin", "Tex_PlayerSkin.png" }, { "face", "Tex_PlayerFace.png" }
    };

    [MenuItem("Tools/Escape/Build Player (Character)")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de construir el personaje.", "OK");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        GameObject player = GameObject.Find(PlayerName);
        if (player == null || player.GetComponent<CharacterController>() == null)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encuentro el objeto 'Player' con su CharacterController.", "OK");
            return;
        }

        if (!File.Exists(DataPath))
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad",
                "No encuentro " + DataPath + ".\nEjecuta en una terminal:\npython tools/player/generate_player.py", "OK");
            return;
        }

        PlayerData data = JsonUtility.FromJson<PlayerData>(File.ReadAllText(DataPath));

        // ---- the capsule goes away; the CharacterController and everything else stays ----
        MeshRenderer capsuleRenderer = player.GetComponent<MeshRenderer>();
        MeshFilter capsuleFilter = player.GetComponent<MeshFilter>();
        if (capsuleRenderer != null) Undo.DestroyObjectImmediate(capsuleRenderer);
        if (capsuleFilter != null) Undo.DestroyObjectImmediate(capsuleFilter);

        Transform old = player.transform.Find(ModelName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Dictionary<string, Material> materials = CreateMaterials();
        Dictionary<string, Mesh> meshes = CreateMeshes(data);

        // ---- the model: feet at the bottom of the CharacterController (2 high, centered on the Player) ----
        GameObject model = new GameObject(ModelName);
        Undo.RegisterCreatedObjectUndo(model, "Build Player");
        model.transform.SetParent(player.transform, false);
        model.transform.localPosition = new Vector3(0f, -1f, 0f);
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * ModelScale;

        Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
        joints[""] = model.transform;

        foreach (RigJoint j in data.joints)
        {
            GameObject go = new GameObject(j.name);
            go.transform.SetParent(joints[j.parent], false);
            go.transform.localPosition = ToVector(j.pos);
            go.transform.localRotation = Quaternion.Euler(ToVector(j.rot));
            joints[j.name] = go.transform;
        }

        Renderer lens = null;

        foreach (RigPart part in data.parts)
        {
            GameObject go = new GameObject(part.name);
            go.transform.SetParent(joints[part.joint], false);
            go.transform.localPosition = ToVector(part.pos);
            go.transform.localRotation = Quaternion.Euler(ToVector(part.rot));
            go.transform.localScale = ToVector(part.scale);

            go.AddComponent<MeshFilter>().sharedMesh = meshes[part.mesh];
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[part.material];

            // The light is born inside the flashlight in the hand: its own pieces must not shadow it.
            if (part.name == "Flashlight" || part.name == "FlashlightLens" || part.name == "HandMeshR")
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (part.name == "FlashlightLens") lens = renderer;
        }

        // ---- the components ----
        if (player.GetComponent<PlayerCrouch>() == null) Undo.AddComponent<PlayerCrouch>(player);
        if (player.GetComponent<PlayerAnimator>() == null) Undo.AddComponent<PlayerAnimator>(player);

        // The model is the last child, so "Flashlight" (the light) stays the first one and keeps being found first.
        model.transform.SetAsLastSibling();

        // ---- the Halo (a soft warm light that follows the player) was inside his body: it goes above and in front
        Transform halo = player.transform.Find("Halo");
        if (halo != null)
        {
            Undo.RecordObject(halo, "Move halo");
            halo.localPosition = new Vector3(0f, 2.3f, 0.7f);
        }

        // ---- the light of the flashlight goes to the lens (same direction, so it still points ahead) ----
        string lightNote = "";
        Transform flashlight = player.transform.Find("Flashlight");
        if (flashlight != null && lens != null)
        {
            Undo.RecordObject(flashlight, "Move flashlight light");
            Vector3 lensPosition = player.transform.InverseTransformPoint(lens.bounds.center);
            flashlight.localPosition = lensPosition;
            lightNote = " The light of the flashlight is now at the lens (" + lensPosition.ToString("0.00") + " from the player).";
        }

        EditorSceneManager.MarkSceneDirty(player.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = player;

        Debug.Log("Player character built (" + data.parts.Length + " parts, " + data.meshes.Length + " meshes)." + lightNote
                  + " Crouch with Left Ctrl. Save the scene with Ctrl+S.");
    }

    // ---------- Meshes ----------

    static Dictionary<string, Mesh> CreateMeshes(PlayerData data)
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
            mesh.name = "PlayerMesh_" + md.name;
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = md.t;
            mesh.RecalculateNormals(); // every triangle has its own vertices: flat, faceted shading
            mesh.RecalculateBounds();

            string path = MeshFolder + "/PlayerMesh_" + md.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            result[md.name] = mesh;
        }

        return result;
    }

    // ---------- Materials ----------

    static Dictionary<string, Material> CreateMaterials()
    {
        Dictionary<string, Material> result = new Dictionary<string, Material>();

        result["jacket"] = Textured("jacket", 0.10f);
        result["tee"] = Textured("tee", 0.10f);
        result["pants"] = Textured("pants", 0.08f);
        result["boots"] = Textured("boots", 0.18f);
        result["pack"] = Textured("pack", 0.08f);
        result["hair"] = Textured("hair", 0.25f);
        result["skin"] = Textured("skin", 0.18f);
        result["face"] = Textured("face", 0.18f);

        result["eyewhite"] = Flat("eyewhite", new Color(0.93f, 0.91f, 0.87f), 0.3f);
        result["iris"] = Flat("iris", new Color(0.18f, 0.12f, 0.09f), 0.5f);
        result["sole"] = Flat("sole", new Color(0.11f, 0.095f, 0.085f), 0.1f);
        result["metal"] = Flat("metal", new Color(0.17f, 0.18f, 0.2f), 0.55f);

        // The lens shines when the light is on (PlayerAnimator drives its emission).
        Material lens = Flat("lens", new Color(0.3f, 0.3f, 0.32f), 0.6f);
        lens.EnableKeyword("_EMISSION");
        lens.SetColor("_EmissionColor", new Color(0.05f, 0.05f, 0.05f));
        EditorUtility.SetDirty(lens);
        result["lens"] = lens;

        return result;
    }

    static Material Textured(string key, float smoothness)
    {
        string texturePath = TexturesFolder + "/" + Textures[key];

        // Sharp from a distance: trilinear and anisotropic filtering (like the rest of the game).
        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (importer != null && (importer.anisoLevel < 8 || importer.filterMode != FilterMode.Trilinear))
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }

        Material mat = LoadOrCreate("Mat_Player_" + key);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);

        // A faint glow of its own colour (12 %), so the clothes never turn into a black silhouette at night.
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        mat.SetTexture("_EmissionMap", texture);
        mat.SetColor("_EmissionColor", new Color(0.12f, 0.12f, 0.12f));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Flat(string key, Color color, float smoothness)
    {
        Material mat = LoadOrCreate("Mat_Player_" + key);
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
