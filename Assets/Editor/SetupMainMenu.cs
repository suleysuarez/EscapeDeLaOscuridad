using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Creates the MainMenu scene with the real UI baked into it (background, four buttons, options and
// credits panels) and puts it first in Build Settings. Safe to run more than once: it rebuilds the
// scene from scratch. The runtime also builds the same menu by itself, so the scene works even if
// this menu has never been executed.
public static class SetupMainMenu
{
    const string ScenePath = "Assets/Scenes/MainMenu.unity";
    const string BackgroundPath = "Assets/UI/MainMenu/MainMenuBackground.png";
    const string RoundedPath = "Assets/UI/MainMenu/RoundedPanel.png";
    const string FontPath = "Assets/UI/Fonts/Inter-Regular SDF.asset";
    const string TitleFontPath = "Assets/UI/Fonts/Montserrat-Bold SDF.asset";
    const string MusicPath = "Assets/Audio/Horror_Ambient.mp3";
    const string LevelPath = "Assets/Scenes/Level1_House.unity";

    [MenuItem("Tools/Escape/Build Main Menu Scene")]
    public static void BuildScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Build Main Menu Scene: sal del Play Mode antes de construir la escena.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject root = new GameObject("MainMenu");
        MainMenuController menu = root.AddComponent<MainMenuController>();

        menu.backgroundTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
        menu.roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
        menu.menuFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        menu.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        menu.menuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);

        MainMenuBuilder.Build(menu);
        EnsureCamera();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();

        Debug.Log("Build Main Menu Scene: escena creada con el menú completo y guardada en " + ScenePath +
                  ". MainMenu es ahora la primera escena de Build Settings.");
        Selection.activeGameObject = root;
    }

    [MenuItem("Tools/Escape/Validate Main Menu")]
    public static void Validate()
    {
        MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();

        if (menu == null)
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                Debug.LogError("Validate Main Menu: abre " + ScenePath + " antes de ejecutarlo.");
            }
            else
            {
                Debug.LogError("Validate Main Menu: la escena no tiene MainMenuController.");
            }
            return;
        }

        bool ok = true;
        Object[] references =
        {
            menu.backgroundTexture, menu.roundedSprite, menu.menuFont, menu.titleFont, menu.menuMusic,
            menu.canvas, menu.canvasGroup, menu.background, menu.scrim, menu.optionsPanel,
            menu.creditsPanel, menu.playButton, menu.optionsButton, menu.creditsButton,
            menu.quitButton, menu.optionsBackButton, menu.creditsBackButton, menu.resetVolumesButton,
            menu.musicSlider, menu.musicValue, menu.sfxSlider, menu.sfxValue, menu.creditsBody
        };

        int missing = 0;
        foreach (Object reference in references)
        {
            if (reference == null) missing++;
        }

        if (missing > 0)
        {
            Debug.LogError("Validate Main Menu: faltan " + missing +
                           " referencias en MainMenuController. Vuelve a ejecutar Tools > Escape > Build Main Menu Scene.");
            ok = false;
        }

        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            Debug.LogError("Validate Main Menu: no hay EventSystem en la escena.");
            ok = false;
        }

        if (SceneUtility.GetBuildIndexByScenePath(ScenePath) != 0)
        {
            Debug.LogError("Validate Main Menu: MainMenu no es la primera escena de Build Settings.");
            ok = false;
        }

        if (SceneUtility.GetBuildIndexByScenePath(LevelPath) < 0)
        {
            Debug.LogError("Validate Main Menu: " + LevelPath + " no está en Build Settings.");
            ok = false;
        }

        if (ok)
        {
            Debug.Log("Validate Main Menu: referencias, EventSystem y Build Settings correctos.");
        }
    }

    static void EnsureCamera()
    {
        if (Object.FindFirstObjectByType<Camera>() != null) return;

        GameObject cameraObject = new GameObject("MenuCamera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.012f, 0.014f, 0.020f, 1f);
        camera.cullingMask = 0;
        camera.orthographic = true;
        camera.depth = -100f;
        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<AudioListener>();
    }

    static void AddToBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes =
            new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        scenes.RemoveAll(delegate (EditorBuildSettingsScene scene) { return scene.path == ScenePath; });
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));

        if (!scenes.Exists(delegate (EditorBuildSettingsScene scene) { return scene.path == LevelPath; }))
        {
            scenes.Add(new EditorBuildSettingsScene(LevelPath, true));
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
