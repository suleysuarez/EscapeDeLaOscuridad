using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The main menu of the game (scene MainMenu). It owns the four buttons, the Options and Credits
// panels, the music and the small interface sounds. The visual hierarchy is created by
// MainMenuBuilder, either baked into the scene by Tools > Escape > Build Main Menu Scene or at
// runtime, so the menu always works even before that setup menu is run.
//
// Nothing here touches the gameplay: JUGAR only loads Level1_House, and the volume sliders use the
// same AudioSettingsController and PlayerPrefs as the pause menu, so the settings carry over.
public class MainMenuController : MonoBehaviour
{
    public const string LevelScenePath = "Assets/Scenes/Level1_House.unity";
    const float PanelFadeTime = 0.16f;

    enum View { Main, Options, Credits }

    [Header("Scene loaded by JUGAR")]
    public string levelSceneName = "Level1_House";

    [Header("Artwork, type and music")]
    [Tooltip("Reference artwork used as the menu background.")]
    public Texture2D backgroundTexture;
    [Tooltip("Rounded 9-sliced sprite used by the buttons and panels.")]
    public Sprite roundedSprite;
    public TMP_FontAsset menuFont;
    public TMP_FontAsset titleFont;
    public AudioClip menuMusic;
    [Range(0f, 1f)] public float musicVolume = 0.2f;

    [Header("Credits panel")]
    [TextArea(4, 12)]
    public string creditsText =
        "SULEY SUÁREZ\n" +
        "Programación, diseño y arte\n" +
        "\n" +
        "Escape de la oscuridad\n" +
        "Proyecto universitario · 2026\n" +
        "\n" +
        "Unity 6 · Universal Render Pipeline\n" +
        "Música: Horror Ambient";

    [Header("Built hierarchy (filled by Tools > Escape > Build Main Menu Scene)")]
    public Canvas canvas;
    public CanvasGroup canvasGroup;
    public RawImage background;
    public CanvasGroup scrim;
    public CanvasGroup optionsPanel;
    public CanvasGroup creditsPanel;
    public Button playButton;
    public Button optionsButton;
    public Button creditsButton;
    public Button quitButton;
    public Button optionsBackButton;
    public Button creditsBackButton;
    public Button resetVolumesButton;
    public Slider musicSlider;
    public TextMeshProUGUI musicValue;
    public Slider sfxSlider;
    public TextMeshProUGUI sfxValue;
    public TextMeshProUGUI creditsBody;

    View view = View.Main;
    AudioSettingsController audioSettings;
    IntroCinematic introCinematic;
    AudioSource music;
    bool busy;
    float lastSfxPreview;
    static MainMenuController instance;
    readonly Dictionary<CanvasGroup, Coroutine> fades = new Dictionary<CanvasGroup, Coroutine>();

    // ================================================================ UNITY

    void Awake()
    {
        // Only one menu may exist. If the scene is loaded twice (or a level is loaded additively),
        // the extra copy removes itself before creating a second canvas, music or EventSystem.
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        // Coming back from a paused or frozen level must never leave the menu frozen.
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        EnsureCameraAndListener();
        EnsureMusic();
        EnsureAudioSettings();
        EnsureMenuSounds();

        // Always rebuild. The scene may contain a canvas baked by an older version of the builder;
        // rebuilding guarantees exactly one visual per button and one OnClick per action, and it
        // also makes the menu work if the scene was never baked.
        MainMenuBuilder.Build(this);

        introCinematic = FindFirstObjectByType<IntroCinematic>();
        if (introCinematic != null)
        {
            introCinematic.menuCanvas = canvas != null ? canvas.gameObject : null;
        }

        Wire();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        SetPanel(optionsPanel, false, true);
        SetPanel(creditsPanel, false, true);
        SetScrim(false, true);
        view = View.Main;

        Select(playButton);
    }

    void Update()
    {
        if (busy) return;

        // Escape closes the open panel; in the main view it does nothing.
        if (view != View.Main && Input.GetKeyDown(KeyCode.Escape))
        {
            ShowMain();
        }
    }

    // ================================================================ WIRING

    void Wire()
    {
        Hook(playButton, Play);
        Hook(optionsButton, OpenOptions);
        Hook(creditsButton, OpenCredits);
        Hook(quitButton, QuitGame);

        HookBack(optionsBackButton, ShowMain);
        HookBack(creditsBackButton, ShowMain);
        Hook(resetVolumesButton, RestoreVolumeDefaults);

        BindSlider(musicSlider, OnMusicChanged);
        BindSlider(sfxSlider, OnSfxChanged);

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(AudioSettingsController.CurrentMusicPercent);
        }
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(AudioSettingsController.CurrentSfxPercent);
        }

        UpdateVolumeLabels(AudioSettingsController.CurrentMusicPercent,
            AudioSettingsController.CurrentSfxPercent);

        if (creditsBody != null && !string.IsNullOrEmpty(creditsText))
        {
            creditsBody.text = creditsText;
        }
    }

    static void BindSlider(Slider slider, UnityEngine.Events.UnityAction<float> onChanged)
    {
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.wholeNumbers = true;
        slider.onValueChanged.RemoveListener(onChanged);
        slider.onValueChanged.AddListener(onChanged);
    }

    static void Hook(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            MenuSounds.Click();
            action();
        });
    }

    static void HookBack(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            MenuSounds.Back();
            action();
        });
    }

    // ================================================================ BUTTONS

    void Play()
    {
        if (busy) return;
        if (introCinematic != null)
        {
            StartCoroutine(PlayIntro());
        }
        else
        {
            StartCoroutine(LoadLevel());
        }
    }

    IEnumerator PlayIntro()
    {
        busy = true;
        if (playButton != null) playButton.interactable = false;

        if (canvasGroup != null)
        {
            float time = 0f;
            const float duration = 0.28f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, time / duration);
                yield return null;
            }
            canvasGroup.alpha = 0f;
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;
        introCinematic.PlayIntro();
    }

    void QuitGame()
    {
        if (busy) return;
        busy = true;

#if UNITY_EDITOR
        // In the Editor Application.Quit() does nothing, so stop Play Mode instead.
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    IEnumerator LoadLevel()
    {
        busy = true;
        if (playButton != null) playButton.interactable = false;

        // Quick fade to black before leaving the menu.
        if (canvasGroup != null)
        {
            float time = 0f;
            const float duration = 0.28f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, time / duration);
                yield return null;
            }
            canvasGroup.alpha = 0f;
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;

        int index = SceneUtility.GetBuildIndexByScenePath(LevelScenePath);
        if (index >= 0)
        {
            SceneManager.LoadScene(index);
            yield break;
        }

#if UNITY_EDITOR
        // The level does not have to be in Build Settings to play it from the Editor.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            LevelScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        if (!string.IsNullOrEmpty(levelSceneName))
        {
            SceneManager.LoadScene(levelSceneName);
        }
        else
        {
            Debug.LogError("MainMenu: " + LevelScenePath + " is not in Build Settings.");
        }
#endif
    }

    // ================================================================ PANELS

    void OpenOptions()
    {
        view = View.Options;
        SetPanel(creditsPanel, false);
        SetPanel(optionsPanel, true);
        SetScrim(true);
        Select(optionsBackButton);
    }

    void OpenCredits()
    {
        view = View.Credits;
        SetPanel(optionsPanel, false);
        SetPanel(creditsPanel, true);
        SetScrim(true);
        Select(creditsBackButton);
    }

    void ShowMain()
    {
        view = View.Main;
        SetPanel(optionsPanel, false);
        SetPanel(creditsPanel, false);
        SetScrim(false);
        Select(playButton);
    }

    void SetPanel(CanvasGroup panel, bool show)
    {
        SetPanel(panel, show, false);
    }

    void SetPanel(CanvasGroup panel, bool show, bool instant)
    {
        if (panel == null) return;

        panel.interactable = show;
        panel.blocksRaycasts = show;

        if (instant)
        {
            panel.alpha = show ? 1f : 0f;
            panel.transform.localScale = Vector3.one * (show ? 1f : 0.97f);
            return;
        }

        Fade(panel, show ? 1f : 0f, show ? 1f : 0.97f);
    }

    void SetScrim(bool show)
    {
        SetScrim(show, false);
    }

    void SetScrim(bool show, bool instant)
    {
        if (scrim == null) return;

        scrim.blocksRaycasts = show;

        Image image = scrim.GetComponent<Image>();
        if (image != null) image.raycastTarget = show;

        if (instant)
        {
            scrim.alpha = show ? 0.72f : 0f;
            return;
        }

        Fade(scrim, show ? 0.72f : 0f, 1f);
    }

    // Fades a CanvasGroup over PanelFadeTime and, if wanted, pops its scale slightly.
    void Fade(CanvasGroup group, float targetAlpha, float targetScale)
    {
        if (group == null) return;

        Coroutine running;
        if (fades.TryGetValue(group, out running) && running != null)
        {
            StopCoroutine(running);
        }
        fades[group] = StartCoroutine(FadeRoutine(group, targetAlpha, targetScale));
    }

    IEnumerator FadeRoutine(CanvasGroup group, float targetAlpha, float targetScale)
    {
        float time = 0f;
        float startAlpha = group.alpha;
        float startScale = group.transform.localScale.x;

        while (time < PanelFadeTime)
        {
            time += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(time / PanelFadeTime);
            // Ease out for a soft, quick transition.
            float eased = 1f - (1f - progress) * (1f - progress);

            group.alpha = Mathf.Lerp(startAlpha, targetAlpha, eased);
            float scale = Mathf.Lerp(startScale, targetScale, eased);
            group.transform.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }

        group.alpha = targetAlpha;
        group.transform.localScale = new Vector3(targetScale, targetScale, 1f);
        fades[group] = null;
    }

    static void Select(Button button)
    {
        if (button == null || EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(button.gameObject);
    }

    // ================================================================ VOLUME

    void OnMusicChanged(float value)
    {
        int percent = Mathf.RoundToInt(value);
        if (audioSettings != null) audioSettings.SetMusicPercent(percent);
        if (musicValue != null) musicValue.text = percent + "%";
    }

    void OnSfxChanged(float value)
    {
        int percent = Mathf.RoundToInt(value);
        if (audioSettings != null) audioSettings.SetSfxPercent(percent);
        if (sfxValue != null) sfxValue.text = percent + "%";

        // A short preview so the new volume can be heard, but not on every pixel of dragging.
        if (Time.unscaledTime - lastSfxPreview > 0.12f)
        {
            lastSfxPreview = Time.unscaledTime;
            MenuSounds.Click();
        }
    }

    void RestoreVolumeDefaults()
    {
        AudioSettingsController.RestoreDefaults();

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(AudioSettingsController.CurrentMusicPercent);
        }
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(AudioSettingsController.CurrentSfxPercent);
        }

        UpdateVolumeLabels(AudioSettingsController.CurrentMusicPercent,
            AudioSettingsController.CurrentSfxPercent);
    }

    void UpdateVolumeLabels(int musicPercent, int sfxPercent)
    {
        if (musicValue != null) musicValue.text = musicPercent + "%";
        if (sfxValue != null) sfxValue.text = sfxPercent + "%";
    }

    // ================================================================ RUNTIME SETUP

    void EnsureCameraAndListener()
    {
        if (Camera.main == null && FindFirstObjectByType<Camera>() == null)
        {
            GameObject cameraObject = new GameObject("MenuCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.014f, 0.020f, 1f);
            camera.cullingMask = 0;
            camera.orthographic = true;
            camera.depth = -100f;
            cameraObject.tag = "MainCamera";
        }

        if (FindFirstObjectByType<AudioListener>() == null)
        {
            Camera main = Camera.main;
            GameObject target = main != null ? main.gameObject : gameObject;
            target.AddComponent<AudioListener>();
        }
    }

    void EnsureMusic()
    {
        GameObject existing = GameObject.Find("BackgroundMusic");
        if (existing != null)
        {
            music = existing.GetComponent<AudioSource>();
        }

        if (music == null)
        {
            GameObject musicObject = new GameObject("BackgroundMusic");
            musicObject.transform.SetParent(transform, false);
            music = musicObject.AddComponent<AudioSource>();
        }

        music.playOnAwake = false;
        music.loop = true;
        music.spatialBlend = 0f;
        music.volume = musicVolume;

        if (menuMusic != null && music.clip != menuMusic)
        {
            music.clip = menuMusic;
        }

        if (music.clip != null && !music.isPlaying)
        {
            music.Play();
        }
    }

    void EnsureAudioSettings()
    {
        audioSettings = GetComponent<AudioSettingsController>();
        if (audioSettings == null) audioSettings = FindFirstObjectByType<AudioSettingsController>();
        if (audioSettings == null) audioSettings = gameObject.AddComponent<AudioSettingsController>();
    }

    void EnsureMenuSounds()
    {
        GameObject soundObject = new GameObject("MenuSfx");
        soundObject.transform.SetParent(transform, false);

        AudioSource source = soundObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 1f;

        MenuSounds.Bind(source);
    }
}
