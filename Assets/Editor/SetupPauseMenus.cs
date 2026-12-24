using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

// Creates/bakes the redesigned pause, help and options UI into Level1_House. Safe to run twice: it
// reuses the PauseMenu object and rebuilds only its MenuCanvas children, so references are always
// assigned. The game also creates the same UI automatically at runtime if this menu was never run.
public static class SetupPauseMenus
{
    const string SceneName = "Level1_House";
    const string FontPath = "Assets/UI/Fonts/Inter-Regular SDF.asset";
    const string TitleFontPath = "Assets/UI/Fonts/Montserrat-SemiBold SDF.asset";
    const string HeaderFontPath = "Assets/UI/Fonts/Montserrat-Bold SDF.asset";
    const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
    const string BakedFlag = "EscapePauseMenusVisualBaked_v5";

    // The redesign is applied to the open scene as soon as Unity finishes compiling these scripts.
    // Once per editor session, so opening/closing the scene never rebuilds it behind the user's back.
    [InitializeOnLoadMethod]
    static void BakeOnFirstCompile()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SessionState.GetBool(BakedFlag, false)) return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().name != SceneName) return;
            if (SessionState.GetBool(BakedFlag, false)) return;

            Run();
            SessionState.SetBool(BakedFlag, true);
        };
    }

    [MenuItem("Tools/Escape/Setup Pause Menus")]
    public static void Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogWarning("Setup Pause Menus: abre Assets/Scenes/" + SceneName + ".unity antes de ejecutarlo.");
            return;
        }

        PauseMenu menu = Object.FindFirstObjectByType<PauseMenu>();
        if (menu == null)
        {
            GameObject root = new GameObject("PauseMenu");
            menu = root.AddComponent<PauseMenu>();
        }

        if (menu.GetComponent<BrightnessController>() == null)
        {
            menu.gameObject.AddComponent<BrightnessController>();
        }

        if (menu.GetComponent<AudioSettingsController>() == null)
        {
            menu.gameObject.AddComponent<AudioSettingsController>();
        }

        EnsureTmpResources();
        EnsureTitleFontAsset();
        EnsureHeaderFontAsset();

        if (menu.menuFont == null ||
            menu.menuFont == TMP_Settings.defaultFontAsset ||
            !menu.menuFont.name.Contains("Inter"))
        {
            menu.menuFont = EnsureFontAsset();
        }

        PauseMenuBuilder.Build(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        if (Validate(menu))
        {
            Debug.Log("Setup Pause Menus: diseño de pausa, ayuda y opciones aplicado y guardado en " + SceneName + ".");
        }
    }

    // Used by headless Unity runs to bake the redesign without a GUI session.
    public static void BatchRun()
    {
        const string scenePath = "Assets/Scenes/" + SceneName + ".unity";
        if (SceneManager.GetActiveScene().path != scenePath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }
        Run();
    }

    [MenuItem("Tools/Escape/Validate Pause Menus")]
    public static void ValidateActive()
    {
        PauseMenu menu = Object.FindFirstObjectByType<PauseMenu>();
        if (menu == null)
        {
            Debug.LogError("Validate Pause Menus: no hay ningún objeto con PauseMenu en la escena.");
            return;
        }

        if (Validate(menu)) Debug.Log("Validate Pause Menus: todas las referencias están asignadas.");
    }

    static bool Validate(PauseMenu menu)
    {
        Object[] references =
        {
            menu.menuFont, menu.backdrop, menu.pausePanel, menu.helpPanel, menu.optionsPanel,
            menu.continueButton, menu.helpButton, menu.optionsButton, menu.restartButton,
            menu.exitButton, menu.closeButton, menu.helpBackButton, menu.optionsBackButton,
            menu.resetBrightnessButton, menu.masterVolumeSlider, menu.masterVolumeValueText,
            menu.musicVolumeSlider, menu.musicVolumeValueText, menu.sfxVolumeSlider,
            menu.sfxVolumeValueText, menu.brightnessSlider, menu.brightnessValueText,
            menu.exitStatusText
        };

        bool ok = true;
        foreach (Object reference in references)
        {
            if (reference == null)
            {
                Debug.LogError("Validate Pause Menus: falta una referencia en PauseMenu.");
                ok = false;
            }
        }

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            Debug.LogError("Validate Pause Menus: no hay EventSystem en la escena.");
            ok = false;
        }

        return ok;
    }

    static void EnsureTmpResources()
    {
        if (AssetDatabase.LoadAssetAtPath<TMP_Settings>(SettingsPath) != null &&
            TMP_Settings.defaultFontAsset != null) return;

        // Unity 6 ships TMP inside com.unity.ugui; its Essential Resources are already in the
        // package cache. Importing them is the official, offline way to get the SDF shader and font.
        string cache = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "PackageCache"));
        string[] packages = Directory.Exists(cache)
            ? Directory.GetFiles(cache, "TMP Essential Resources.unitypackage", SearchOption.AllDirectories)
            : new string[0];

        if (packages.Length > 0)
        {
            AssetDatabase.ImportPackage(packages[0], false);
            AssetDatabase.Refresh();
        }
    }

    // TextMeshPro is part of com.unity.ugui in Unity 6. Import its built-in essentials when needed
    // and bake crisp 1024x1024 SDFAA fonts from Inter Regular and Montserrat SemiBold.
    static TMP_FontAsset EnsureFontAsset()
    {
        string[] fontFiles =
        {
            Path.Combine(Application.dataPath, "UI/Fonts/Inter-Regular.ttf"),
            "C:/Windows/Fonts/segoeui.ttf",
            "C:/Windows/Fonts/arial.ttf"
        };
        TMP_FontAsset asset = EnsureSdfFontAsset(FontPath, "Inter-Regular SDF", fontFiles);
        return asset != null ? asset : TMP_Settings.defaultFontAsset;
    }

    static TMP_FontAsset EnsureTitleFontAsset()
    {
        string[] titleFiles =
        {
            Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-SemiBold.ttf"),
            Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-Bold.ttf"),
            "C:/Windows/Fonts/segoeui.ttf"
        };
        return EnsureSdfFontAsset(TitleFontPath, "Montserrat-SemiBold SDF", titleFiles);
    }

    static TMP_FontAsset EnsureHeaderFontAsset()
    {
        string[] headerFiles =
        {
            Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-Bold.ttf"),
            Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-SemiBold.ttf"),
            "C:/Windows/Fonts/segoeui.ttf"
        };
        return EnsureSdfFontAsset(HeaderFontPath, "Montserrat-Bold SDF", headerFiles);
    }

    static TMP_FontAsset EnsureSdfFontAsset(string assetPath, string assetName, string[] fontFiles)
    {
        EnsureTmpResources();

        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder("Assets/UI")) AssetDatabase.CreateFolder("Assets", "UI");
        if (!AssetDatabase.IsValidFolder("Assets/UI/Fonts")) AssetDatabase.CreateFolder("Assets/UI", "Fonts");

        // TMP's font engine needs the actual font file: a dynamic OS Font object has no readable
        // font data and CreateFontAsset silently returns null in headless runs.
        TMP_FontAsset asset = null;
        foreach (string file in fontFiles)
        {
            if (!File.Exists(file)) continue;
            asset = TMP_FontAsset.CreateFontAsset(file, 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            if (asset != null) break;
        }

        if (asset == null)
        {
            Debug.LogWarning("Setup Pause Menus: no se pudo generar la fuente SDF (" + assetName + "); se usará la fuente de respaldo.");
            return null;
        }

        asset.name = assetName;

        // Pre-populate ASCII + Spanish glyphs so every character is baked at full 90pt SDFAA quality.
        const string charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "¡¿ÁÉÍÓÚÜÑáéíóúüñ…·×•ªº";
        asset.TryAddCharacters(charset);

        AssetDatabase.CreateAsset(asset, assetPath);
        if (asset.atlasTexture != null) AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
        if (asset.material != null) AssetDatabase.AddObjectToAsset(asset.material, asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return asset;
    }
}
