using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Builds the pause, help and options UI with a cinematic psychological-horror aesthetic: deep
// charcoal surfaces, bone-white type, burgundy accents and generous, disciplined spacing. It is
// used by the Editor setup menu (which bakes the hierarchy into the scene) and as a runtime
// fallback, so the game is always playable without manual wiring. This file only builds views;
// PauseMenu keeps all the state and gameplay logic.
public static class PauseMenuBuilder
{
    static TMP_FontAsset cachedFont;
    static TMP_FontAsset cachedTitleFont;
    static TMP_FontAsset cachedHeaderFont;

    public static void EnsureUI(PauseMenu menu)
    {
        if (menu.pausePanel != null && menu.helpPanel != null && menu.optionsPanel != null &&
            menu.masterVolumeSlider != null && menu.masterVolumeValueText != null &&
            menu.musicVolumeSlider != null && menu.musicVolumeValueText != null &&
            menu.sfxVolumeSlider != null && menu.sfxVolumeValueText != null &&
            menu.brightnessSlider != null && menu.brightnessValueText != null)
        {
            return;
        }

        Build(menu);
    }

    public static void Build(PauseMenu menu)
    {
        Transform old = menu.transform.Find("MenuCanvas");
        if (old != null)
        {
            if (Application.isPlaying) Object.Destroy(old.gameObject);
            else Object.DestroyImmediate(old.gameObject);
        }

        TMP_FontAsset font = ResolveFont(menu);
        TMP_FontAsset titleFont = ResolveTitleFont(font);
        TMP_FontAsset headerFont = ResolveHeaderFont(titleFont);

        GameObject canvasObject = UiObject("MenuCanvas", menu.transform);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        // ---- Backdrop: darkened scrim lets the house show through faintly ----
        GameObject backdrop = UiObject("Backdrop", canvasObject.transform);
        Stretch(Rect(backdrop));
        AddImage(backdrop, new Color(0.008f, 0.008f, 0.012f, 0.88f));
        menu.backdrop = backdrop;
        AddVignette(backdrop.transform);

        BuildPausePanel(canvasObject.transform, menu, font, titleFont, headerFont);
        BuildHelpPanel(canvasObject.transform, menu, font, titleFont, headerFont);
        BuildOptionsPanel(canvasObject.transform, menu, font, titleFont, headerFont);

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(eventSystem.scene);
            }
#endif
        }
    }

    // ---------------------------------------------------------------- font

    static TMP_FontAsset ResolveFont(PauseMenu menu)
    {
        if (menu != null && menu.menuFont != null &&
            menu.menuFont != TMP_Settings.defaultFontAsset &&
            menu.menuFont.name.Contains("Inter"))
        {
            return menu.menuFont;
        }

        if (cachedFont != null) return cachedFont;

#if UNITY_EDITOR
        TMP_FontAsset baked = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Inter-Regular SDF.asset");
        if (baked != null)
        {
            cachedFont = baked;
            return cachedFont;
        }
#endif

        // High-resolution SDFAA atlas (90pt, 1024x1024) avoids pixelated edges at any resolution.
        string[] fontFiles =
        {
            System.IO.Path.Combine(Application.dataPath, "UI/Fonts/Inter-Regular.ttf"),
            "C:/Windows/Fonts/segoeui.ttf",
            "C:/Windows/Fonts/arial.ttf"
        };
        cachedFont = CreateRuntimeSdfFont(fontFiles, "Inter-Regular SDF (runtime)");

        if (cachedFont == null && TMP_Settings.defaultFontAsset != null)
        {
            cachedFont = TMP_Settings.defaultFontAsset;
        }

        if (cachedFont == null)
        {
            Font source = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            cachedFont = TMP_FontAsset.CreateFontAsset(source);
        }

        return cachedFont;
    }

    static TMP_FontAsset ResolveTitleFont(TMP_FontAsset fallback)
    {
        if (cachedTitleFont != null) return cachedTitleFont;

#if UNITY_EDITOR
        TMP_FontAsset baked = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Montserrat-SemiBold SDF.asset");
        if (baked != null)
        {
            cachedTitleFont = baked;
            return cachedTitleFont;
        }
#endif

        // Montserrat SemiBold / Bold in high-resolution SDFAA for clean, cinematic headings.
        string[] titleFiles =
        {
            System.IO.Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-SemiBold.ttf"),
            System.IO.Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-Bold.ttf"),
            "C:/Windows/Fonts/segoeui.ttf"
        };
        cachedTitleFont = CreateRuntimeSdfFont(titleFiles, "Montserrat-SemiBold SDF (runtime)");
        return cachedTitleFont != null ? cachedTitleFont : fallback;
    }

    static TMP_FontAsset ResolveHeaderFont(TMP_FontAsset fallback)
    {
        if (cachedHeaderFont != null) return cachedHeaderFont;

#if UNITY_EDITOR
        TMP_FontAsset baked = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Montserrat-Bold SDF.asset");
        if (baked != null)
        {
            cachedHeaderFont = baked;
            return cachedHeaderFont;
        }
#endif

        string[] headerFiles =
        {
            System.IO.Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-Bold.ttf"),
            System.IO.Path.Combine(Application.dataPath, "UI/Fonts/Montserrat-SemiBold.ttf"),
            "C:/Windows/Fonts/segoeui.ttf"
        };
        cachedHeaderFont = CreateRuntimeSdfFont(headerFiles, "Montserrat-Bold SDF (runtime)");
        return cachedHeaderFont != null ? cachedHeaderFont : fallback;
    }

    static TMP_FontAsset CreateRuntimeSdfFont(string[] candidatePaths, string assetName)
    {
        foreach (string file in candidatePaths)
        {
            if (!System.IO.File.Exists(file)) continue;
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(file, 0, 90, 9,
                GlyphRenderMode.SDFAA, 1024, 1024);
            if (font != null)
            {
                font.name = assetName;
                return font;
            }
        }
        return null;
    }

    // ================================================================ PAUSE PANEL
    // ================================================================

    static void BuildPausePanel(Transform canvas, PauseMenu menu, TMP_FontAsset font,
        TMP_FontAsset titleFont, TMP_FontAsset headerFont)
    {
        // Panel dimensions: compact and vertically centred with generous internal padding.
        const float panelW = 450f;
        const float panelH = 550f;

        GameObject panel;
        CanvasGroup group = CreatePanel(canvas, "PausePanel", panelW, panelH, font, out panel);

        // ---- Header zone ----

        // Eyebrow label: Montserrat Bold, clean tracking
        AddText(panel.transform, "Eyebrow", "ESCAPE DE LA OSCURIDAD", 11, DimBurgundy,
            TextAlignmentOptions.Center, new Vector2(0f, 240f), new Vector2(360f, 20f), headerFont,
            FontStyles.Normal, 4.0f);

        // Top decorative rule under eyebrow
        AddRule(panel.transform, new Vector2(0f, 226f), 270f, BurgundySoft);

        // Title: PAUSA — Montserrat SemiBold, large, crisp tracking
        AddText(panel.transform, "Title", "PAUSA", 48, Bone,
            TextAlignmentOptions.Center, new Vector2(0f, 186f), new Vector2(400f, 66f), titleFont,
            FontStyles.Normal, 10f);

        // Subtitle: atmospheric flavour text in Inter Regular italic
        AddText(panel.transform, "Subtitle", "La noche espera\u2026", 15, MutedGrey,
            TextAlignmentOptions.Center, new Vector2(0f, 148f), new Vector2(360f, 24f), font,
            FontStyles.Italic, 0.8f);

        // Decorative vector diamond below subtitle
        AddDiamond(panel.transform, "Diamond", new Vector2(0f, 129f), 6f, BurgundyAccent);

        // Separation rule before buttons
        AddRule(panel.transform, new Vector2(0f, 116f), 320f, Hairline);

        // ---- Buttons ----
        // Primary action ("Continuar") has extra height and breathing room below it.
        const float btnW = 312f;
        const float btnH = 42f;
        const float pitch = 48f;

        menu.continueButton = AddButton(panel.transform, "ContinueButton", "Continuar",
            new Vector2(0f, 70f), new Vector2(btnW, 48f), font, true);
        menu.helpButton = AddButton(panel.transform, "HelpButton", "Ayuda",
            new Vector2(0f, 16f), new Vector2(btnW, btnH), font, false);
        menu.optionsButton = AddButton(panel.transform, "OptionsButton", "Opciones",
            new Vector2(0f, 16f - pitch), new Vector2(btnW, btnH), font, false);
        menu.restartButton = AddButton(panel.transform, "RestartButton", "Reiniciar partida",
            new Vector2(0f, 16f - pitch * 2f), new Vector2(btnW, btnH), font, false);
        menu.exitButton = AddButton(panel.transform, "ExitButton", "Salir al menú principal",
            new Vector2(0f, 16f - pitch * 3f), new Vector2(btnW, btnH), font, false);

        // ---- Footer ----
        AddRule(panel.transform, new Vector2(0f, -172f), 320f, Hairline);

        AddDiamond(panel.transform, "FooterDiamond", new Vector2(0f, -186f), 5f, BurgundySoft);

        AddText(panel.transform, "FooterHint", "ESC  \u00B7  VOLVER AL JUEGO", 12, DimGrey,
            TextAlignmentOptions.Center, new Vector2(0f, -206f), new Vector2(360f, 22f), font,
            FontStyles.Normal, 2.4f);

        // Close button (×) top-right
        menu.closeButton = AddCloseButton(panel.transform, panelW, panelH, font);

        // Exit status text (shown when main menu scene is missing)
        menu.exitStatusText = AddText(panel.transform, "ExitStatus", string.Empty, 12, BurgundyText,
            TextAlignmentOptions.Center, new Vector2(0f, -232f), new Vector2(400f, 20f), font,
            FontStyles.Normal, 0f);

        // Bottom decorative rule
        AddRule(panel.transform, new Vector2(0f, -248f), 270f, BurgundySoft);

        menu.pausePanel = group;
    }

    // ================================================================ HELP PANEL
    // ================================================================

    static void BuildHelpPanel(Transform canvas, PauseMenu menu, TMP_FontAsset font,
        TMP_FontAsset titleFont, TMP_FontAsset headerFont)
    {
        const float panelW = 860f;
        const float panelH = 650f;

        GameObject panel;
        CanvasGroup group = CreatePanel(canvas, "HelpPanel", panelW, panelH, font, out panel);

        // Header
        AddText(panel.transform, "Eyebrow", "ESCAPE DE LA OSCURIDAD", 11, DimBurgundy,
            TextAlignmentOptions.Center, new Vector2(0f, 294f), new Vector2(560f, 20f), headerFont,
            FontStyles.Normal, 4.0f);

        AddText(panel.transform, "Title", "AYUDA", 40, Bone,
            TextAlignmentOptions.Center, new Vector2(0f, 258f), new Vector2(560f, 56f), titleFont,
            FontStyles.Normal, 8f);

        AddText(panel.transform, "Subtitle", "Controles, objetivo y consejos", 14, MutedGrey,
            TextAlignmentOptions.Center, new Vector2(0f, 224f), new Vector2(520f, 22f), font,
            FontStyles.Italic, 0.6f);

        AddRule(panel.transform, new Vector2(0f, 206f), 740f, BurgundySoft);

        // Vertical divider separating controls (left) from objective & tips (right)
        AddEdge(panel.transform, "ColumnDivider", new Vector2(12f, -22f), new Vector2(0.75f, 410f), HairlineDark);

        // ---- Left column: Controls ----
        const float leftX = -194f;
        const float leftW = 368f;

        AddText(panel.transform, "ControlsHeader", "CONTROLES", 13, Bone,
            TextAlignmentOptions.MidlineLeft, new Vector2(leftX, 174f), new Vector2(leftW, 24f), headerFont,
            FontStyles.Normal, 3.0f);
        AddRule(panel.transform, new Vector2(leftX, 158f), leftW, BurgundySoft);

        string controls =
            "<color=#ECE8DF>W / A / S / D</color>   \u00B7   Moverse\n" +
            "<color=#ECE8DF>Shift</color>   \u00B7   Correr (el monstruo te oye)\n" +
            "<color=#ECE8DF>Ctrl izquierdo</color>   \u00B7   Agacharse y pisar despacio\n" +
            "<color=#ECE8DF>E</color>   \u00B7   Interactuar, abrir puertas y esconderse\n" +
            "<color=#ECE8DF>F</color>   \u00B7   Encender o apagar la linterna\n" +
            "<color=#ECE8DF>G</color>   \u00B7   Soltar el objeto seleccionado\n" +
            "<color=#ECE8DF>1-9 / Rueda</color>   \u00B7   Elegir objeto de la barra\n" +
            "<color=#ECE8DF>V</color>   \u00B7   Cambiar vista isom\u00E9trica / 1.\u00AA persona\n" +
            "<color=#ECE8DF>Rat\u00F3n / Flechas</color>   \u00B7   Mirar en 1.\u00AA persona\n" +
            "<color=#ECE8DF>Escape</color>   \u00B7   Pausa (en submen\u00FAs, volver)";

        TMP_Text controlsBody = AddText(panel.transform, "ControlsBody", controls, 15, BodyGrey,
            TextAlignmentOptions.TopLeft, new Vector2(leftX, -38f), new Vector2(leftW, 376f), font,
            FontStyles.Normal, 0f);
        controlsBody.lineSpacing = 10f;

        // ---- Right column: Objective + Tips ----
        const float rightX = 206f;
        const float rightW = 356f;

        AddText(panel.transform, "ObjectiveHeader", "OBJETIVO DEL NIVEL", 13, Bone,
            TextAlignmentOptions.MidlineLeft, new Vector2(rightX, 174f), new Vector2(rightW, 24f), headerFont,
            FontStyles.Normal, 3.0f);
        AddRule(panel.transform, new Vector2(rightX, 158f), rightW, BurgundySoft);

        string objective =
            "Explora la casa en busca de la llave, escondida al azar dentro de un mueble. " +
            "Evita a la criatura, usa la llave en la puerta principal y sal de la casa para sobrevivir.";

        TMP_Text objectiveBody = AddText(panel.transform, "ObjectiveBody", objective, 15, BodyGrey,
            TextAlignmentOptions.TopLeft, new Vector2(rightX, 90f), new Vector2(rightW, 118f), font,
            FontStyles.Normal, 0f);
        objectiveBody.lineSpacing = 7f;

        AddText(panel.transform, "TipsHeader", "CONSEJOS DE SUPERVIVENCIA", 13, Bone,
            TextAlignmentOptions.MidlineLeft, new Vector2(rightX, 10f), new Vector2(rightW, 24f), headerFont,
            FontStyles.Normal, 3.0f);
        AddRule(panel.transform, new Vector2(rightX, -6f), rightW, BurgundySoft);

        string tips =
            "\u2022  Escucha los pasos y sonidos del monstruo para anticipar su ruta.\n" +
            "\u2022  La linterna te gu\u00EDa en la oscuridad, pero tambi\u00E9n delata tu posici\u00F3n.\n" +
            "\u2022  Busca armarios y la ducha para esconderte si te persigue.\n" +
            "\u2022  Ten especial cuidado al cruzar el sal\u00F3n despu\u00E9s de recoger la llave.";

        TMP_Text tipsBody = AddText(panel.transform, "TipsBody", tips, 15, BodyGrey,
            TextAlignmentOptions.TopLeft, new Vector2(rightX, -118f), new Vector2(rightW, 204f), font,
            FontStyles.Normal, 0f);
        tipsBody.lineSpacing = 7f;

        // Footer
        AddRule(panel.transform, new Vector2(0f, -250f), 740f, Hairline);
        menu.helpBackButton = AddButton(panel.transform, "HelpBackButton", "Volver a pausa",
            new Vector2(0f, -286f), new Vector2(250f, 42f), font, false);

        menu.helpPanel = group;
    }

    // ================================================================ OPTIONS PANEL
    // ================================================================

    static void BuildOptionsPanel(Transform canvas, PauseMenu menu, TMP_FontAsset font,
        TMP_FontAsset titleFont, TMP_FontAsset headerFont)
    {
        const float panelW = 520f;
        const float panelH = 580f;

        GameObject panel;
        CanvasGroup group = CreatePanel(canvas, "OptionsPanel", panelW, panelH, font, out panel);

        // Header
        AddText(panel.transform, "Eyebrow", "ESCAPE DE LA OSCURIDAD", 11, DimBurgundy,
            TextAlignmentOptions.Center, new Vector2(0f, 258f), new Vector2(400f, 20f), headerFont,
            FontStyles.Normal, 4.0f);

        AddText(panel.transform, "Title", "OPCIONES", 36, Bone,
            TextAlignmentOptions.Center, new Vector2(0f, 224f), new Vector2(440f, 52f), titleFont,
            FontStyles.Normal, 8f);

        AddRule(panel.transform, new Vector2(0f, 190f), 420f, BurgundySoft);

        // Audio & Brightness sliders (uniform 70px vertical pitch)
        TextMeshProUGUI masterVal;
        menu.masterVolumeSlider = AddOptionSlider(panel.transform, "MasterVolume", "VOLUMEN GENERAL",
            148f, AudioSettingsController.CurrentMasterPercent, font, headerFont, out masterVal);
        menu.masterVolumeValueText = masterVal;

        TextMeshProUGUI musicVal;
        menu.musicVolumeSlider = AddOptionSlider(panel.transform, "MusicVolume", "M\u00DASICA AMBIENTAL",
            78f, AudioSettingsController.CurrentMusicPercent, font, headerFont, out musicVal);
        menu.musicVolumeValueText = musicVal;

        TextMeshProUGUI sfxVal;
        menu.sfxVolumeSlider = AddOptionSlider(panel.transform, "SfxVolume", "EFECTOS Y AMBIENTE",
            8f, AudioSettingsController.CurrentSfxPercent, font, headerFont, out sfxVal);
        menu.sfxVolumeValueText = sfxVal;

        TextMeshProUGUI brightnessVal;
        menu.brightnessSlider = AddOptionSlider(panel.transform, "Brightness", "BRILLO",
            -62f, BrightnessController.CurrentPercent, font, headerFont, out brightnessVal);
        menu.brightnessValueText = brightnessVal;

        // Footer
        AddRule(panel.transform, new Vector2(0f, -132f), 420f, Hairline);

        menu.resetBrightnessButton = AddButton(panel.transform, "ResetBrightnessButton", "Restaurar valores",
            new Vector2(0f, -176f), new Vector2(260f, 40f), font, false);
        menu.optionsBackButton = AddButton(panel.transform, "OptionsBackButton", "Volver a pausa",
            new Vector2(0f, -228f), new Vector2(260f, 42f), font, false);

        // Bottom decorative rule
        AddRule(panel.transform, new Vector2(0f, -266f), 420f, BurgundySoft);

        menu.optionsPanel = group;
    }

    static Slider AddOptionSlider(Transform parent, string key, string label, float labelY,
        int initialPercent, TMP_FontAsset font, TMP_FontAsset headerFont, out TextMeshProUGUI valueText)
    {
        AddText(parent, key + "Label", label, 13, Bone,
            TextAlignmentOptions.MidlineLeft, new Vector2(-42f, labelY), new Vector2(336f, 22f), headerFont,
            FontStyles.Normal, 2.8f);

        float sliderY = labelY - 28f;
        GameObject sliderObject = UiObject(key + "Slider", parent);
        RectTransform sliderRect = Rect(sliderObject);
        sliderRect.anchorMin = sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.anchoredPosition = new Vector2(-42f, sliderY);
        sliderRect.sizeDelta = new Vector2(336f, 24f);

        GameObject background = UiObject("Background", sliderObject.transform);
        Stretch(Rect(background));
        AddImage(background, new Color(0.065f, 0.062f, 0.065f, 1f));
        OutlineSlider(background);

        GameObject fillArea = UiObject("FillArea", sliderObject.transform);
        RectTransform fillAreaRect = Rect(fillArea);
        fillAreaRect.anchorMin = new Vector2(0f, 0.28f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.72f);
        fillAreaRect.offsetMin = new Vector2(4f, 0f);
        fillAreaRect.offsetMax = new Vector2(-4f, 0f);
        GameObject fill = UiObject("Fill", fillArea.transform);
        Stretch(Rect(fill));
        AddImage(fill, new Color(0.34f, 0.07f, 0.07f, 1f));

        GameObject handleArea = UiObject("HandleArea", sliderObject.transform);
        RectTransform handleAreaRect = Rect(handleArea);
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(8f, 0f);
        handleAreaRect.offsetMax = new Vector2(-8f, 0f);
        GameObject handle = UiObject("Handle", handleArea.transform);
        RectTransform handleRect = Rect(handle);
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(0.5f, 0.5f);
        handleRect.sizeDelta = new Vector2(12f, 22f);
        Image handleImage = AddImage(handle, Bone);
        Outline outline = handle.AddComponent<Outline>();
        outline.effectColor = BurgundyBorder;
        outline.effectDistance = new Vector2(1f, -1f);

        Slider slider = sliderObject.AddComponent<Slider>();
        slider.fillRect = Rect(fill);
        slider.handleRect = Rect(handle);
        slider.targetGraphic = handleImage;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.wholeNumbers = true;
        slider.value = initialPercent;

        valueText = AddText(parent, key + "Value", initialPercent + "%", 15, Bone,
            TextAlignmentOptions.Center, new Vector2(174f, sliderY), new Vector2(68f, 26f), font,
            FontStyles.Normal, 0f);

        return slider;
    }

    // ================================================================ BUILDING BLOCKS
    // ================================================================

    static CanvasGroup CreatePanel(Transform canvas, string name, float width, float height,
        TMP_FontAsset font, out GameObject panel)
    {
        panel = UiObject(name, canvas);
        RectTransform panelRect = Rect(panel);
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(width, height);

        // Panel background: deep charcoal, nearly opaque
        AddImage(panel, PanelBg);

        // Inner background with slight gradient feel — a slightly lighter inner rectangle
        GameObject innerBg = UiObject("InnerGlow", panel.transform);
        RectTransform innerRect = Rect(innerBg);
        innerRect.anchorMin = new Vector2(0f, 0f);
        innerRect.anchorMax = new Vector2(1f, 1f);
        innerRect.offsetMin = new Vector2(2f, 2f);
        innerRect.offsetMax = new Vector2(-2f, -2f);
        AddImage(innerBg, PanelInner);

        // Outer frame: thin burgundy border (1px each side)
        AddEdge(panel.transform, "BorderTop", new Vector2(0f, height * 0.5f - 0.5f), new Vector2(width, 1f), BurgundyBorder);
        AddEdge(panel.transform, "BorderBottom", new Vector2(0f, -height * 0.5f + 0.5f), new Vector2(width, 1f), BurgundyBorder);
        AddEdge(panel.transform, "BorderLeft", new Vector2(-width * 0.5f + 0.5f, 0f), new Vector2(1f, height), BurgundyBorder);
        AddEdge(panel.transform, "BorderRight", new Vector2(width * 0.5f - 0.5f, 0f), new Vector2(1f, height), BurgundyBorder);

        // Inner frame: a second hairline 4px inside, creating a double-frame effect
        float inset = 4f;
        float iW = width - inset * 2f;
        float iH = height - inset * 2f;
        AddEdge(panel.transform, "InnerTop", new Vector2(0f, iH * 0.5f - 0.5f + (height - iH) * 0.5f - inset), new Vector2(iW, 0.5f), HairlineDark);
        AddEdge(panel.transform, "InnerBottom", new Vector2(0f, -iH * 0.5f + 0.5f - (height - iH) * 0.5f + inset), new Vector2(iW, 0.5f), HairlineDark);
        AddEdge(panel.transform, "InnerLeft", new Vector2(-iW * 0.5f + 0.5f - (width - iW) * 0.5f + inset, 0f), new Vector2(0.5f, iH), HairlineDark);
        AddEdge(panel.transform, "InnerRight", new Vector2(iW * 0.5f - 0.5f + (width - iW) * 0.5f - inset, 0f), new Vector2(0.5f, iH), HairlineDark);

        // Corner ornaments: small L-shaped ticks at corners for a crafted look
        float cornerLen = 18f;
        float cornerThick = 1.5f;
        // Top-left corner
        AddEdge(panel.transform, "CornerTL_H", new Vector2(-width * 0.5f + cornerLen * 0.5f + 1f, height * 0.5f - 1f), new Vector2(cornerLen, cornerThick), BurgundyAccent);
        AddEdge(panel.transform, "CornerTL_V", new Vector2(-width * 0.5f + 1f, height * 0.5f - cornerLen * 0.5f - 1f), new Vector2(cornerThick, cornerLen), BurgundyAccent);
        // Top-right corner
        AddEdge(panel.transform, "CornerTR_H", new Vector2(width * 0.5f - cornerLen * 0.5f - 1f, height * 0.5f - 1f), new Vector2(cornerLen, cornerThick), BurgundyAccent);
        AddEdge(panel.transform, "CornerTR_V", new Vector2(width * 0.5f - 1f, height * 0.5f - cornerLen * 0.5f - 1f), new Vector2(cornerThick, cornerLen), BurgundyAccent);
        // Bottom-left corner
        AddEdge(panel.transform, "CornerBL_H", new Vector2(-width * 0.5f + cornerLen * 0.5f + 1f, -height * 0.5f + 1f), new Vector2(cornerLen, cornerThick), BurgundyAccent);
        AddEdge(panel.transform, "CornerBL_V", new Vector2(-width * 0.5f + 1f, -height * 0.5f + cornerLen * 0.5f + 1f), new Vector2(cornerThick, cornerLen), BurgundyAccent);
        // Bottom-right corner
        AddEdge(panel.transform, "CornerBR_H", new Vector2(width * 0.5f - cornerLen * 0.5f - 1f, -height * 0.5f + 1f), new Vector2(cornerLen, cornerThick), BurgundyAccent);
        AddEdge(panel.transform, "CornerBR_V", new Vector2(width * 0.5f - 1f, -height * 0.5f + cornerLen * 0.5f + 1f), new Vector2(cornerThick, cornerLen), BurgundyAccent);

        CanvasGroup group = panel.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        panel.SetActive(false);
        return group;
    }

    static void AddVignette(Transform parent)
    {
        // Soft dark edges around the full screen for cinematic depth
        AddEdgeAnchored(parent, "VignetteTop", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(0f, -140f), new Color(0f, 0f, 0f, 0.30f));
        AddEdgeAnchored(parent, "VignetteBottom", new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0f, 0f), new Vector2(0f, 140f), new Color(0f, 0f, 0f, 0.30f));
        AddEdgeAnchored(parent, "VignetteLeft", new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Color(0f, 0f, 0f, 0.30f));
        AddEdgeAnchored(parent, "VignetteRight", new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(1f, 0.5f), new Vector2(140f, 0f), new Color(0f, 0f, 0f, 0.30f));
    }

    // ---------------------------------------------------------------- buttons

    static Button AddButton(Transform parent, string name, string label, Vector2 position,
        Vector2 size, TMP_FontAsset font, bool primary)
    {
        GameObject buttonObject = UiObject(name, parent);
        RectTransform rect = Rect(buttonObject);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = AddImage(buttonObject, Color.white);

        // Thin outline around button
        Outline outlineComp = buttonObject.AddComponent<Outline>();
        outlineComp.effectColor = primary ? BurgundyBorderStrong : HairlineDark;
        outlineComp.effectDistance = new Vector2(1f, -1f);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        if (primary)
        {
            // "Continuar" button: richer dark burgundy so it stands out as the primary action.
            colors.normalColor = new Color(0.15f, 0.055f, 0.055f, 1f);
            colors.highlightedColor = new Color(0.24f, 0.075f, 0.075f, 1f);
            colors.pressedColor = new Color(0.32f, 0.095f, 0.095f, 1f);
            colors.selectedColor = new Color(0.19f, 0.065f, 0.065f, 1f);
        }
        else
        {
            // Standard buttons: very dark charcoal
            colors.normalColor = new Color(0.062f, 0.058f, 0.062f, 1f);
            colors.highlightedColor = new Color(0.12f, 0.058f, 0.058f, 1f);
            colors.pressedColor = new Color(0.20f, 0.07f, 0.07f, 1f);
            colors.selectedColor = new Color(0.095f, 0.052f, 0.052f, 1f);
        }
        colors.disabledColor = new Color(0.06f, 0.06f, 0.06f, 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        button.colors = colors;

        // Left accent bar + subtle top highlight on primary button
        if (primary)
        {
            GameObject accent = UiObject("Accent", buttonObject.transform);
            RectTransform accentRect = Rect(accent);
            accentRect.anchorMin = new Vector2(0f, 0.14f);
            accentRect.anchorMax = new Vector2(0f, 0.86f);
            accentRect.anchoredPosition = new Vector2(5f, 0f);
            accentRect.sizeDelta = new Vector2(3f, 0f);
            AddImage(accent, BurgundyAccent).raycastTarget = false;

            GameObject topHighlight = UiObject("TopHighlight", buttonObject.transform);
            RectTransform topRect = Rect(topHighlight);
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.sizeDelta = new Vector2(0f, 1f);
            AddImage(topHighlight, new Color(0.52f, 0.16f, 0.16f, 0.35f)).raycastTarget = false;
        }

        // Button label text (Inter Regular without artificial bold dilation)
        TMP_Text text = AddText(buttonObject.transform, "Label", label, primary ? 19 : 16,
            primary ? Bone : BodyGrey, TextAlignmentOptions.Center, Vector2.zero, size, font,
            FontStyles.Normal, primary ? 1.8f : 0.6f);
        text.raycastTarget = false;

        return button;
    }

    static Button AddCloseButton(Transform parent, float panelW, float panelH, TMP_FontAsset font)
    {
        const float size = 28f;
        GameObject go = UiObject("CloseButton", parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        // Position relative to panel: top-right, inside the border
        rect.anchoredPosition = new Vector2(panelW * 0.5f - 20f, panelH * 0.5f - 20f);
        rect.sizeDelta = new Vector2(size, size);

        Image image = AddImage(go, new Color(0.06f, 0.055f, 0.058f, 1f));
        Outline outlineComp = go.AddComponent<Outline>();
        outlineComp.effectColor = HairlineDark;
        outlineComp.effectDistance = new Vector2(1f, -1f);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.45f, 0.18f, 0.18f, 1f);
        colors.pressedColor = new Color(0.55f, 0.22f, 0.22f, 1f);
        colors.selectedColor = new Color(0.35f, 0.14f, 0.14f, 1f);
        colors.fadeDuration = 0.10f;
        button.colors = colors;

        TMP_Text lbl = AddText(go.transform, "Label", "\u00D7", 20, MutedGrey,
            TextAlignmentOptions.Center, Vector2.zero, new Vector2(size, size), font,
            FontStyles.Normal, 0f);
        lbl.raycastTarget = false;
        return button;
    }

    // ---------------------------------------------------------------- text, rules, edges

    static TextMeshProUGUI AddText(Transform parent, string name, string content, int fontSize, Color color,
        TextAlignmentOptions alignment, Vector2 position, Vector2 size, TMP_FontAsset font,
        FontStyles style, float spacing)
    {
        GameObject go = UiObject(name, parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = style;
        text.characterSpacing = spacing;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.richText = true;
        text.extraPadding = true;
        text.raycastTarget = false;
        return text;
    }

    static void AddRule(Transform parent, Vector2 position, float width, Color color)
    {
        AddEdge(parent, "Rule", position, new Vector2(width, 0.75f), color);
    }

    static void AddDiamond(Transform parent, string name, Vector2 position, float size, Color color)
    {
        GameObject go = UiObject(name, parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(size, size);
        rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        AddImage(go, color).raycastTarget = false;
    }

    static void AddEdge(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        GameObject go = UiObject(name, parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        AddImage(go, color);
    }

    static void AddEdgeAnchored(Transform parent, string name, Vector2 min, Vector2 max,
        Vector2 pivot, Vector2 size, Color color)
    {
        GameObject go = UiObject(name, parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        AddImage(go, color);
    }

    static void OutlineSlider(GameObject go)
    {
        Outline outlineComp = go.AddComponent<Outline>();
        outlineComp.effectColor = HairlineDark;
        outlineComp.effectDistance = new Vector2(1f, -1f);
    }

    // ---------------------------------------------------------------- utilities

    static GameObject UiObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static RectTransform Rect(GameObject go)
    {
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Image AddImage(GameObject go, Color color)
    {
        Image image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    // ================================================================ COLOR PALETTE
    // ================================================================
    // Psychological horror palette: charcoal, bone, muted burgundy.
    // No bright red. No large coloured surfaces. Only restrained accents.

    // --- Text colours ---
    static readonly Color Bone        = new Color(0.92f, 0.89f, 0.84f, 1f);   // warm off-white
    static readonly Color BodyGrey    = new Color(0.80f, 0.78f, 0.74f, 1f);   // crisp readable body text
    static readonly Color MutedGrey   = new Color(0.64f, 0.61f, 0.57f, 1f);   // subtitles, hints
    static readonly Color DimGrey     = new Color(0.50f, 0.48f, 0.46f, 1f);   // footer hints
    static readonly Color DimBurgundy = new Color(0.56f, 0.30f, 0.29f, 1f);   // eyebrow labels

    // --- Accent colours (burgundy family, never bright) ---
    static readonly Color BurgundyAccent      = new Color(0.42f, 0.09f, 0.09f, 1f);     // corner ticks, bar
    static readonly Color BurgundySoft        = new Color(0.32f, 0.07f, 0.07f, 0.55f);  // decorative rules
    static readonly Color BurgundyBorder      = new Color(0.28f, 0.06f, 0.06f, 0.48f);  // panel outer frame
    static readonly Color BurgundyBorderStrong= new Color(0.46f, 0.11f, 0.11f, 0.82f);  // primary btn outline
    static readonly Color BurgundyText        = new Color(0.68f, 0.34f, 0.32f, 1f);     // status messages

    // --- Surface colours ---
    static readonly Color PanelBg     = new Color(0.038f, 0.035f, 0.040f, 0.97f);  // outer panel
    static readonly Color PanelInner  = new Color(0.048f, 0.044f, 0.050f, 0.95f);  // inner panel

    // --- Structural hairlines ---
    static readonly Color Hairline    = new Color(0.22f, 0.21f, 0.21f, 0.60f);   // visible separators
    static readonly Color HairlineDark= new Color(0.16f, 0.15f, 0.16f, 0.50f);   // subtle inner frame
}
