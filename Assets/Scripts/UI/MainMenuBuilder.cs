using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Builds the whole visual hierarchy of the main menu. The artwork (MainMenuBackground.png) only
// contains the scene, the title and the character: every button is a real Unity UI element here.
//
// The builder is used twice:
//   * Tools > Escape > Build Main Menu Scene bakes it into Assets/Scenes/MainMenu.unity
//   * MainMenuController rebuilds it on Awake, so an old baked canvas can never leave duplicated
//     or unclickable buttons behind.
public static class MainMenuBuilder
{
    const float RefWidth = 1920f;
    const float RefHeight = 1080f;
    const float ArtAspect = 1672f / 941f;

    // Right-hand column, in the free area of the artwork.
    const float ButtonX = 600f;
    static readonly Vector2 PlayCenter = new Vector2(ButtonX, -75f);
    static readonly Vector2 PlaySize = new Vector2(430f, 112f);
    static readonly Vector2 OptionsCenter = new Vector2(ButtonX, -190f);
    static readonly Vector2 CreditsCenter = new Vector2(ButtonX, -294f);
    static readonly Vector2 QuitCenter = new Vector2(ButtonX, -398f);
    static readonly Vector2 SmallSize = new Vector2(430f, 90f);

    // ---------------------------------------------------------------- colours

    static readonly Color Bone = new Color(0.95f, 0.93f, 0.89f, 1f);
    static readonly Color BodyGrey = new Color(0.78f, 0.77f, 0.74f, 1f);
    static readonly Color MutedGrey = new Color(0.63f, 0.66f, 0.73f, 1f);
    static readonly Color Crimson = new Color(0.56f, 0.075f, 0.10f, 1f);
    static readonly Color CrimsonHover = new Color(0.74f, 0.12f, 0.15f, 1f);
    static readonly Color CrimsonPress = new Color(0.38f, 0.045f, 0.07f, 1f);
    static readonly Color Slate = new Color(0.115f, 0.125f, 0.165f, 0.96f);
    static readonly Color SlateHover = new Color(0.19f, 0.20f, 0.26f, 0.98f);
    static readonly Color SlatePress = new Color(0.08f, 0.09f, 0.12f, 1f);
    static readonly Color PanelBorder = new Color(0.36f, 0.09f, 0.10f, 0.95f);
    static readonly Color PanelFill = new Color(0.035f, 0.04f, 0.052f, 0.98f);
    static readonly Color BurgundyText = new Color(0.72f, 0.38f, 0.36f, 1f);

    // Halo colours of the glass buttons.
    static readonly Color PlayAura = new Color(0.96f, 0.20f, 0.16f, 1f);
    static readonly Color OptionsAura = new Color(0.44f, 0.66f, 1.00f, 1f);
    static readonly Color CreditsAura = new Color(0.72f, 0.62f, 0.92f, 1f);
    static readonly Color QuitAura = new Color(0.80f, 0.76f, 0.68f, 1f);

    static Sprite generatedRounded;

    // ================================================================ BUILD

    public static void Build(MainMenuController menu)
    {
        if (menu == null) return;

        TMP_FontAsset font = menu.menuFont != null ? menu.menuFont : FallbackFont();
        TMP_FontAsset titleFont = menu.titleFont != null ? menu.titleFont : font;
        Sprite rounded = menu.roundedSprite != null ? menu.roundedSprite : RoundedFallback();

        // Remove any canvas from an older build (or from a duplicated menu) before rebuilding.
        Transform old = menu.transform.Find("MenuCanvas");
        if (old != null)
        {
            // Deactivate first, so a canvas baked by an older version cannot keep catching clicks
            // during the frame in which Destroy is deferred.
            old.gameObject.SetActive(false);
            if (Application.isPlaying) Object.Destroy(old.gameObject);
            else Object.DestroyImmediate(old.gameObject);
        }

        // Also remove any other overlay canvas left directly under the menu root.
        Canvas[] looseCanvases = menu.GetComponentsInChildren<Canvas>(true);
        foreach (Canvas loose in looseCanvases)
        {
            if (loose.transform.parent == menu.transform)
            {
                loose.gameObject.SetActive(false);
                if (Application.isPlaying) Object.Destroy(loose.gameObject);
                else Object.DestroyImmediate(loose.gameObject);
            }
        }

        GameObject canvasObject = UiObject("MenuCanvas", menu.transform);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();
        CanvasGroup canvasGroup = canvasObject.AddComponent<CanvasGroup>();
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.alpha = 1f;

        menu.canvas = canvas;
        menu.canvasGroup = canvasGroup;

        // ---- Black backdrop (fills the bars on screens that are not 16:9) ----
        GameObject backdrop = UiObject("Backdrop", canvasObject.transform);
        Stretch(Rect(backdrop));
        Image backdropImage = AddImage(backdrop, new Color(0.008f, 0.009f, 0.013f, 1f));
        backdropImage.raycastTarget = false;

        // ---- 16:9 frame that holds the artwork and the buttons together ----
        GameObject frame = UiObject("ArtFrame", canvasObject.transform);
        RectTransform frameRect = Rect(frame);
        Stretch(frameRect);
        AspectRatioFitter fitter = frame.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = ArtAspect;

        GameObject background = UiObject("Background", frame.transform);
        Stretch(Rect(background));
        RawImage raw = background.AddComponent<RawImage>();
        raw.texture = menu.backgroundTexture != null ? menu.backgroundTexture : FallbackTexture();
        raw.color = Color.white;
        raw.raycastTarget = false;
        menu.background = raw;

        BuildAtmosphere(frame.transform, rounded);

        // ---- Real menu buttons ----
        GameObject buttonRow = UiObject("Buttons", frame.transform);
        Stretch(Rect(buttonRow));

        menu.playButton = AddGlassButton(buttonRow.transform, "PlayButton", "JUGAR", PlayCenter,
            PlaySize, 46f, titleFont, GlassButtonArt.Style.Play, PlayAura, true);
        menu.optionsButton = AddGlassButton(buttonRow.transform, "OptionsButton", "OPCIONES",
            OptionsCenter, SmallSize, 34f, titleFont, GlassButtonArt.Style.Options, OptionsAura,
            false);
        menu.creditsButton = AddGlassButton(buttonRow.transform, "CreditsButton", "CRÉDITOS",
            CreditsCenter, SmallSize, 34f, titleFont, GlassButtonArt.Style.Credits, CreditsAura,
            false);
        menu.quitButton = AddGlassButton(buttonRow.transform, "QuitButton", "SALIR",
            QuitCenter, SmallSize, 34f, titleFont, GlassButtonArt.Style.Quit, QuitAura, false);

        // ---- Dark scrim and panels, above everything else ----
        GameObject scrimObject = UiObject("Scrim", canvasObject.transform);
        Stretch(Rect(scrimObject));
        Image scrimImage = AddImage(scrimObject, new Color(0f, 0f, 0f, 0.72f));
        scrimImage.raycastTarget = false;
        CanvasGroup scrim = scrimObject.AddComponent<CanvasGroup>();
        scrim.alpha = 0f;
        scrim.blocksRaycasts = false;
        menu.scrim = scrim;

        BuildOptions(menu, canvasObject.transform, font, titleFont, rounded);
        BuildCredits(menu, canvasObject.transform, font, titleFont, rounded);

        EnsureEventSystem();
    }

    // ================================================================ ATMOSPHERE

    static void BuildAtmosphere(Transform frame, Sprite rounded)
    {
        // Dark ramp on the right: the buttons are always readable and any transition of the
        // artwork into the night is hidden.
        GameObject shadeObject = UiObject("SideShade", frame);
        RectTransform shadeRect = Rect(shadeObject);
        shadeRect.anchorMin = new Vector2(1f, 0f);
        shadeRect.anchorMax = new Vector2(1f, 1f);
        shadeRect.pivot = new Vector2(1f, 0.5f);
        shadeRect.sizeDelta = new Vector2(1080f, 0f);
        shadeRect.anchoredPosition = Vector2.zero;
        RawImage shade = shadeObject.AddComponent<RawImage>();
        shade.color = new Color(1f, 1f, 1f, 0f);
        shade.raycastTarget = false;

        // Two slow banks of mist over the house and the yard.
        RawImage mistFar = AddMist(frame, "MistFar", new Vector2(2600f, 900f),
            new Vector2(80f, 130f), -2.5f);
        RawImage mistNear = AddMist(frame, "MistNear", new Vector2(2400f, 780f),
            new Vector2(-60f, -190f), 1.8f);

        // Soft vignette to focus the centre of the scene.
        GameObject vignetteObject = UiObject("Vignette", frame);
        Stretch(Rect(vignetteObject));
        RawImage vignette = vignetteObject.AddComponent<RawImage>();
        vignette.color = new Color(0f, 0f, 0f, 0f);
        vignette.raycastTarget = false;

        MenuAtmosphere atmosphere = frame.gameObject.AddComponent<MenuAtmosphere>();
        atmosphere.sideShade = shade;
        atmosphere.mistNear = mistNear;
        atmosphere.mistFar = mistFar;
        atmosphere.vignette = vignette;
    }

    static RawImage AddMist(Transform parent, string name, Vector2 size, Vector2 position,
        float rotation)
    {
        GameObject go = UiObject(name, parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);

        RawImage image = go.AddComponent<RawImage>();
        image.color = new Color(1f, 1f, 1f, 0f);
        image.raycastTarget = false;
        return image;
    }

    // ================================================================ PANELS

    static void BuildOptions(MainMenuController menu, Transform canvas, TMP_FontAsset font,
        TMP_FontAsset titleFont, Sprite rounded)
    {
        Transform panel;
        CanvasGroup group = CreatePanel(canvas, "OptionsPanel", new Vector2(780f, 600f), rounded,
            out panel);

        AddText(panel, "Eyebrow", "ESCAPE DE LA OSCURIDAD", 12f, BurgundyText,
            TextAlignmentOptions.Center, new Vector2(0f, 250f), new Vector2(520f, 20f), titleFont,
            FontStyles.Normal, 4f);

        AddText(panel, "Title", "OPCIONES", 44f, Bone, TextAlignmentOptions.Center,
            new Vector2(0f, 208f), new Vector2(600f, 60f), titleFont, FontStyles.Normal, 8f);

        AddText(panel, "Subtitle", "Ajusta el sonido de la noche", 15f, MutedGrey,
            TextAlignmentOptions.Center, new Vector2(0f, 168f), new Vector2(520f, 22f), font,
            FontStyles.Italic, 0.5f);

        AddRule(panel, new Vector2(0f, 146f), 650f, new Color(0.32f, 0.07f, 0.08f, 0.55f));

        TextMeshProUGUI musicValue;
        menu.musicSlider = AddSlider(panel, "Music", "MÚSICA AMBIENTAL", 100f,
            AudioSettingsController.CurrentMusicPercent, font, titleFont, out musicValue);
        menu.musicValue = musicValue;

        TextMeshProUGUI sfxValue;
        menu.sfxSlider = AddSlider(panel, "Sfx", "EFECTOS Y AMBIENTE", 18f,
            AudioSettingsController.CurrentSfxPercent, font, titleFont, out sfxValue);
        menu.sfxValue = sfxValue;

        AddText(panel, "Hint", "Los cambios se guardan al instante.", 13f, MutedGrey,
            TextAlignmentOptions.Center, new Vector2(0f, -58f), new Vector2(560f, 20f), font,
            FontStyles.Italic, 0f);

        menu.resetVolumesButton = AddSolidButton(panel, "ResetButton", "Restaurar valores",
            new Vector2(0f, -130f), new Vector2(320f, 46f), 20f, font, rounded, false, false);
        menu.optionsBackButton = AddSolidButton(panel, "BackButton", "Volver",
            new Vector2(0f, -200f), new Vector2(320f, 52f), 22f, font, rounded, false, false);

        menu.optionsPanel = group;
    }

    static void BuildCredits(MainMenuController menu, Transform canvas, TMP_FontAsset font,
        TMP_FontAsset titleFont, Sprite rounded)
    {
        Transform panel;
        CanvasGroup group = CreatePanel(canvas, "CreditsPanel", new Vector2(780f, 640f), rounded,
            out panel);

        AddText(panel, "Eyebrow", "ESCAPE DE LA OSCURIDAD", 12f, BurgundyText,
            TextAlignmentOptions.Center, new Vector2(0f, 270f), new Vector2(520f, 20f), titleFont,
            FontStyles.Normal, 4f);

        AddText(panel, "Title", "CRÉDITOS", 44f, Bone, TextAlignmentOptions.Center,
            new Vector2(0f, 230f), new Vector2(600f, 60f), titleFont, FontStyles.Normal, 8f);

        AddRule(panel, new Vector2(0f, 196f), 650f, new Color(0.32f, 0.07f, 0.08f, 0.55f));

        TextMeshProUGUI body = AddText(panel, "CreditsBody", menu.creditsText, 20f, BodyGrey,
            TextAlignmentOptions.Center, new Vector2(0f, 26f), new Vector2(620f, 300f), font,
            FontStyles.Normal, 0f);
        body.lineSpacing = 12f;
        menu.creditsBody = body;

        AddRule(panel, new Vector2(0f, -150f), 650f, new Color(0.32f, 0.07f, 0.08f, 0.55f));

        menu.creditsBackButton = AddSolidButton(panel, "BackButton", "Volver",
            new Vector2(0f, -225f), new Vector2(320f, 52f), 22f, font, rounded, false, false);

        menu.creditsPanel = group;
    }

    // ================================================================ BUILDING BLOCKS

    static CanvasGroup CreatePanel(Transform canvas, string name, Vector2 size, Sprite rounded,
        out Transform content)
    {
        GameObject root = UiObject(name, canvas);
        RectTransform rect = Rect(root);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;

        Image border = root.AddComponent<Image>();
        border.sprite = rounded;
        border.type = Image.Type.Sliced;
        border.color = PanelBorder;

        GameObject fillObject = UiObject("Fill", root.transform);
        RectTransform fillRect = Rect(fillObject);
        Stretch(fillRect);
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);

        Image fill = fillObject.AddComponent<Image>();
        fill.sprite = rounded;
        fill.type = Image.Type.Sliced;
        fill.color = PanelFill;

        content = fillObject.transform;

        CanvasGroup group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    // One visible element per button: a single rounded Image (plus its label and an optional soft
    // shadow). The Button tints that same Image on hover / press / keyboard selection.
    static Button AddSolidButton(Transform parent, string name, string label, Vector2 center,
        Vector2 size, float fontSize, TMP_FontAsset font, Sprite rounded, bool primary,
        bool withShadow)
    {
        GameObject root = UiObject(name, parent);
        RectTransform rect = Rect(root);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = center;
        rect.sizeDelta = size;

        if (primary)
        {
            // Soft red glow that breathes. It is a very faint halo (never a second plate), so the
            // button still reads as a single element.
            GameObject auraObject = UiObject("Aura", root.transform);
            RectTransform auraRect = Rect(auraObject);
            auraRect.anchorMin = auraRect.anchorMax = new Vector2(0.5f, 0.5f);
            auraRect.sizeDelta = size + new Vector2(44f, 32f);
            auraRect.anchoredPosition = Vector2.zero;

            Image auraImage = auraObject.AddComponent<Image>();
            auraImage.sprite = rounded;
            auraImage.type = Image.Type.Sliced;
            auraImage.color = new Color(0.85f, 0.13f, 0.15f, 0.06f);
            auraImage.raycastTarget = false;

            MenuPulse pulse = auraObject.AddComponent<MenuPulse>();
            pulse.minAlpha = 0.045f;
            pulse.maxAlpha = 0.14f;
            pulse.speed = 0.17f;
        }

        if (withShadow)
        {
            GameObject shadowObject = UiObject("Shadow", root.transform);
            RectTransform shadowRect = Rect(shadowObject);
            shadowRect.anchorMin = shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
            shadowRect.sizeDelta = size;
            shadowRect.anchoredPosition = new Vector2(0f, -8f);

            Image shadowImage = shadowObject.AddComponent<Image>();
            shadowImage.sprite = rounded;
            shadowImage.type = Image.Type.Sliced;
            shadowImage.color = new Color(0f, 0f, 0f, 0.42f);
            shadowImage.raycastTarget = false;
        }

        GameObject fillObject = UiObject("Fill", root.transform);
        RectTransform fillRect = Rect(fillObject);
        Stretch(fillRect);

        Image fill = fillObject.AddComponent<Image>();
        fill.sprite = rounded;
        fill.type = Image.Type.Sliced;
        fill.color = Color.white;

        Button button = root.AddComponent<Button>();
        button.targetGraphic = fill;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        colors.normalColor = primary ? Crimson : Slate;
        colors.highlightedColor = primary ? CrimsonHover : SlateHover;
        colors.pressedColor = primary ? CrimsonPress : SlatePress;
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.22f, 0.22f, 0.24f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        button.colors = colors;

        // Subtle rim light instead of an extra plate, so there is never a second button.
        Outline outline = fillObject.AddComponent<Outline>();
        outline.effectColor = primary
            ? new Color(1f, 0.42f, 0.42f, 0.36f)
            : new Color(0.62f, 0.70f, 0.85f, 0.28f);
        outline.effectDistance = new Vector2(1.6f, -1.6f);
        outline.useGraphicAlpha = true;

        AddText(root.transform, "Label", label, fontSize, Bone, TextAlignmentOptions.Center,
            Vector2.zero, size, font, FontStyles.Normal, primary ? 2.5f : 1.5f);

        MenuButtonFeedback feedback = root.AddComponent<MenuButtonFeedback>();
        feedback.hoverScale = primary ? 1.04f : 1.03f;
        feedback.pressScale = 0.97f;

        return button;
    }

    // A glass slab built from three procedural sprites: the translucent panel, the worn rim and a
    // soft halo reused as glow and shadow. The Button keeps a single target graphic and its own
    // onClick, so all the menu logic stays the same; MenuGlassButton animates the layers.
    static Button AddGlassButton(Transform parent, string name, string label, Vector2 center,
        Vector2 size, float fontSize, TMP_FontAsset font, GlassButtonArt.Style style,
        Color auraTint, bool primary)
    {
        GameObject root = UiObject(name, parent);
        RectTransform rect = Rect(root);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = center;
        rect.sizeDelta = size;

        GlassButtonArt.Set art = GlassButtonArt.Get(style, Mathf.RoundToInt(size.x),
            Mathf.RoundToInt(size.y));

        // Deep shadow, so the slab sits on the scene instead of floating over it.
        GameObject shadowObject = UiObject("Shadow", root.transform);
        RectTransform shadowRect = Rect(shadowObject);
        shadowRect.anchorMin = shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadowRect.sizeDelta = size + new Vector2(34f, 28f);
        shadowRect.anchoredPosition = new Vector2(0f, -9f);
        Image shadowImage = shadowObject.AddComponent<Image>();
        shadowImage.sprite = art.glow;
        shadowImage.color = new Color(0f, 0f, 0f, 0.50f);
        shadowImage.raycastTarget = false;

        // Soft halo behind the glass. It brightens on hover and, for JUGAR, breathes while idle.
        GameObject auraObject = UiObject("Aura", root.transform);
        RectTransform auraRect = Rect(auraObject);
        auraRect.anchorMin = auraRect.anchorMax = new Vector2(0.5f, 0.5f);
        auraRect.sizeDelta = size + new Vector2(58f, 42f);
        auraRect.anchoredPosition = Vector2.zero;
        Image auraImage = auraObject.AddComponent<Image>();
        auraImage.sprite = art.glow;
        auraImage.color = new Color(auraTint.r, auraTint.g, auraTint.b, primary ? 0.10f : 0.035f);
        auraImage.raycastTarget = false;

        GameObject panelObject = UiObject("Glass", root.transform);
        RectTransform panelRect = Rect(panelObject);
        Stretch(panelRect);
        Image panel = panelObject.AddComponent<Image>();
        panel.sprite = art.panel;
        panel.type = Image.Type.Simple;
        panel.color = Color.white;

        GameObject rimObject = UiObject("Rim", root.transform);
        Stretch(Rect(rimObject));
        Image rim = rimObject.AddComponent<Image>();
        rim.sprite = art.rim;
        rim.type = Image.Type.Simple;
        rim.color = new Color(1f, 1f, 1f, 0.60f);
        rim.raycastTarget = false;
        Material rimMaterial = CreateRimMaterial();
        if (rimMaterial != null) rim.material = rimMaterial;

        TextMeshProUGUI text = AddText(root.transform, "Label", label, fontSize, Bone,
            TextAlignmentOptions.Center, Vector2.zero, size, font, FontStyles.Normal,
            primary ? 2.5f : 1.5f);
        Shadow textShadow = text.gameObject.AddComponent<Shadow>();
        textShadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        textShadow.effectDistance = new Vector2(1.5f, -1.5f);
        textShadow.useGraphicAlpha = true;

        Button button = root.AddComponent<Button>();
        button.targetGraphic = panel;
        button.transition = Selectable.Transition.None;

        MenuGlassButton glass = root.AddComponent<MenuGlassButton>();
        glass.panel = panel;
        glass.rim = rim;
        glass.aura = auraImage;
        glass.shadow = shadowImage;
        glass.label = text;
        glass.hoverScale = primary ? 1.045f : 1.030f;
        glass.pressScale = primary ? 0.972f : 0.978f;
        glass.idleAura = primary ? 0.09f : 0.030f;
        glass.hoverAura = primary ? 0.34f : 0.26f;
        glass.breathe = primary ? 0.055f : 0f;

        return button;
    }

    static Material CreateRimMaterial()
    {
        Shader shader = Shader.Find("Escape/GlassRim");
        if (shader == null) shader = Resources.Load<Shader>("GlassRim");
        if (shader == null) return null;

        Material material = new Material(shader);
        material.hideFlags = HideFlags.DontSave;
        return material;
    }

    static Slider AddSlider(Transform parent, string key, string label, float y, int initialPercent,
        TMP_FontAsset font, TMP_FontAsset titleFont, out TextMeshProUGUI valueText)
    {
        AddText(parent, key + "Label", label, 15f, Bone, TextAlignmentOptions.MidlineLeft,
            new Vector2(-40f, y), new Vector2(430f, 24f), titleFont, FontStyles.Normal, 2.5f);

        valueText = AddText(parent, key + "Value", initialPercent + "%", 17f, Bone,
            TextAlignmentOptions.Center, new Vector2(292f, y - 30f), new Vector2(80f, 26f), font,
            FontStyles.Normal, 0f);

        GameObject sliderObject = UiObject(key + "Slider", parent);
        RectTransform sliderRect = Rect(sliderObject);
        sliderRect.anchorMin = sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.anchoredPosition = new Vector2(-40f, y - 30f);
        sliderRect.sizeDelta = new Vector2(430f, 22f);

        GameObject background = UiObject("Background", sliderObject.transform);
        Stretch(Rect(background));
        Image backgroundImage = AddImage(background, new Color(0.07f, 0.068f, 0.075f, 1f));
        backgroundImage.raycastTarget = false;

        GameObject fillArea = UiObject("FillArea", sliderObject.transform);
        RectTransform fillAreaRect = Rect(fillArea);
        fillAreaRect.anchorMin = new Vector2(0f, 0.30f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.70f);
        fillAreaRect.offsetMin = new Vector2(2f, 0f);
        fillAreaRect.offsetMax = new Vector2(-2f, 0f);

        GameObject fill = UiObject("Fill", fillArea.transform);
        Stretch(Rect(fill));
        AddImage(fill, new Color(0.52f, 0.10f, 0.12f, 1f)).raycastTarget = false;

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

        Slider slider = sliderObject.AddComponent<Slider>();
        slider.fillRect = Rect(fill);
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.wholeNumbers = true;
        slider.value = initialPercent;

        return slider;
    }

    static TextMeshProUGUI AddText(Transform parent, string name, string content, float fontSize,
        Color color, TextAlignmentOptions alignment, Vector2 position, Vector2 size,
        TMP_FontAsset font, FontStyles style, float spacing)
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
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = true;
        text.raycastTarget = false;
        return text;
    }

    static void AddRule(Transform parent, Vector2 position, float width, Color color)
    {
        GameObject go = UiObject("Rule", parent);
        RectTransform rect = Rect(go);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, 1f);
        AddImage(go, color).raycastTarget = false;
    }

    // ================================================================ UTILITIES

    public static void EnsureEventSystem()
    {
        EventSystem existing = Object.FindFirstObjectByType<EventSystem>();
        if (existing == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            return;
        }

        if (existing.GetComponent<BaseInputModule>() == null)
        {
            existing.gameObject.AddComponent<StandaloneInputModule>();
        }
    }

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

    static TMP_FontAsset FallbackFont()
    {
        if (TMP_Settings.defaultFontAsset != null) return TMP_Settings.defaultFontAsset;
        Font legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return TMP_FontAsset.CreateFontAsset(legacy);
    }

    // Plain night gradient used only if the background texture is missing.
    static Texture2D FallbackTexture()
    {
        const int height = 128;
        Texture2D texture = new Texture2D(2, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color top = new Color(0.10f, 0.13f, 0.20f, 1f);
        Color bottom = new Color(0.01f, 0.012f, 0.018f, 1f);
        for (int y = 0; y < height; y++)
        {
            Color row = Color.Lerp(bottom, top, y / (float)(height - 1));
            texture.SetPixel(0, y, row);
            texture.SetPixel(1, y, row);
        }
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;
        return texture;
    }

    // Rounded, 9-sliced sprite generated in code. The editor setup uses RoundedPanel.png instead,
    // so this only runs when the menu builds itself without that asset.
    static Sprite RoundedFallback()
    {
        if (generatedRounded != null) return generatedRounded;

        const int size = 64;
        const int radius = 14;
        const int border = 18;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        float inner = half - radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - half) - inner;
                float dy = Mathf.Abs(y + 0.5f - half) - inner;
                float ox = Mathf.Max(dx, 0f);
                float oy = Mathf.Max(dy, 0f);
                float outside = Mathf.Sqrt(ox * ox + oy * oy);
                float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
                float distance = outside + inside - radius;
                float alpha = Mathf.Clamp01(0.5f - distance);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;

        generatedRounded = Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
        generatedRounded.hideFlags = HideFlags.HideAndDontSave;
        return generatedRounded;
    }
}
