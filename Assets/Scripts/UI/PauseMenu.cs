using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One menu system for the whole game: Escape opens Pause, Pause reaches Help and Options, and
// Escape inside a submenu only goes back to Pause. Time is stopped once, at the Pause level, and
// restored only when the player actually resumes. Components are disabled/enabled in pairs so a
// player who was already hiding (or an agent that was already off) keeps its exact state.
public class PauseMenu : MonoBehaviour
{
    enum MenuState { Playing, Pause, Help, Options }

    static PauseMenu instance;

    public static bool IsOpen { get { return instance != null && instance.state != MenuState.Playing; } }

    [Header("Main menu integration (leave empty until the scene exists)")]
    [Tooltip("Scene name or Assets/Scenes/... path. Nothing happens if it is not in Build Settings.")]
    public string mainMenuSceneName = "MainMenu";

    [Header("Typography")]
    [Tooltip("SDF font baked by Setup Pause Menus. If empty, a native fallback is created at runtime.")]
    public TMP_FontAsset menuFont;

    [Header("Panels")]
    public GameObject backdrop;
    public CanvasGroup pausePanel;
    public CanvasGroup helpPanel;
    public CanvasGroup optionsPanel;

    [Header("Buttons")]
    public Button continueButton;
    public Button helpButton;
    public Button optionsButton;
    public Button restartButton;
    public Button exitButton;
    public Button closeButton;
    public Button helpBackButton;
    public Button optionsBackButton;
    public Button resetBrightnessButton;

    [Header("Options")]
    public Slider masterVolumeSlider;
    public TextMeshProUGUI masterVolumeValueText;
    public Slider musicVolumeSlider;
    public TextMeshProUGUI musicVolumeValueText;
    public Slider sfxVolumeSlider;
    public TextMeshProUGUI sfxVolumeValueText;
    public Slider brightnessSlider;
    public TextMeshProUGUI brightnessValueText;
    public TextMeshProUGUI exitStatusText;

    const float FadeTime = 0.18f;

    MenuState state = MenuState.Playing;
    float timeScaleBeforePause = 1f;
    bool audioWasPaused;
    bool busyRestart;

    readonly List<Behaviour> disabledByPause = new List<Behaviour>();
    readonly List<NavMeshAgent> disabledAgents = new List<NavMeshAgent>();

    readonly Dictionary<CanvasGroup, Coroutine> fades = new Dictionary<CanvasGroup, Coroutine>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        // The main menu is not gameplay: it has its own menu and must not get a pause menu.
        // Both checks are kept because the scene name alone would break if the scene is renamed.
        if (SceneManager.GetActiveScene().name == "MainMenu") return;
        if (FindFirstObjectByType<MainMenuController>() != null) return;

        if (FindFirstObjectByType<PauseMenu>() == null)
        {
            new GameObject("PauseMenu").AddComponent<PauseMenu>();
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        if (GetComponent<BrightnessController>() == null) gameObject.AddComponent<BrightnessController>();
        if (GetComponent<AudioSettingsController>() == null) gameObject.AddComponent<AudioSettingsController>();
        PauseMenuBuilder.EnsureUI(this);

        if (continueButton != null) continueButton.onClick.AddListener(Resume);
        if (closeButton != null) closeButton.onClick.AddListener(Resume);
        if (helpButton != null) helpButton.onClick.AddListener(ShowHelp);
        if (optionsButton != null) optionsButton.onClick.AddListener(ShowOptions);
        if (restartButton != null) restartButton.onClick.AddListener(RestartLevel);
        if (exitButton != null) exitButton.onClick.AddListener(ExitToMainMenu);
        if (helpBackButton != null) helpBackButton.onClick.AddListener(ShowPause);
        if (optionsBackButton != null) optionsBackButton.onClick.AddListener(ShowPause);
        if (resetBrightnessButton != null) resetBrightnessButton.onClick.AddListener(RestoreBrightness);

        BindPercentSlider(masterVolumeSlider, masterVolumeValueText, AudioSettingsController.CurrentMasterPercent, OnMasterVolumeChanged);
        BindPercentSlider(musicVolumeSlider, musicVolumeValueText, AudioSettingsController.CurrentMusicPercent, OnMusicVolumeChanged);
        BindPercentSlider(sfxVolumeSlider, sfxVolumeValueText, AudioSettingsController.CurrentSfxPercent, OnSfxVolumeChanged);
        BindPercentSlider(brightnessSlider, brightnessValueText, BrightnessController.CurrentPercent, OnBrightnessChanged);
    }

    void Start()
    {
        if (exitStatusText != null)
        {
            exitStatusText.text = string.IsNullOrWhiteSpace(mainMenuSceneName)
                ? "Menú principal próximamente"
                : string.Empty;
        }
    }

    void Update()
    {
        if (busyRestart) return;

        // Do not steal the defeat/victory screens: they already freeze the game on their own.
        if (CaptureSequence.InProgress || Level1Progress.Escaped || Level2Progress.Rescued) return;

        if (Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
    }

    void HandleEscape()
    {
        switch (state)
        {
            case MenuState.Playing:
                OpenPause();
                break;
            case MenuState.Pause:
                Resume();
                break;
            default:
                // From Help or Options: back to Pause, never straight back into the game.
                ShowPause();
                break;
        }
    }

    void OpenPause()
    {
        if (Time.timeScale <= 0f) return;

        timeScaleBeforePause = Time.timeScale;
        audioWasPaused = AudioListener.pause;

        state = MenuState.Pause;
        FreezeGame();
        Time.timeScale = 0f;
        AudioListener.pause = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (backdrop != null) backdrop.SetActive(true);
        ShowOnly(pausePanel);
        Select(continueButton);
    }

    void ShowPause()
    {
        state = MenuState.Pause;
        ShowOnly(pausePanel);
        Select(continueButton);
    }

    void ShowHelp()
    {
        state = MenuState.Help;
        ShowOnly(helpPanel);
        Select(helpBackButton);
    }

    void ShowOptions()
    {
        state = MenuState.Options;
        ShowOnly(optionsPanel);
        Select(optionsBackButton);
    }

    public void Resume()
    {
        if (state == MenuState.Playing) return;

        state = MenuState.Playing;
        HideAll();
        if (backdrop != null) backdrop.SetActive(false);

        RestoreGame();
        Time.timeScale = timeScaleBeforePause > 0f ? timeScaleBeforePause : 1f;
        AudioListener.pause = audioWasPaused;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        CameraViewSwitch view = FindFirstObjectByType<CameraViewSwitch>();
        if (view != null && view.IsFirstPerson) view.ResumeAfterPause();
    }

    // ---------------------------------------------------------------- freeze / restore

    void FreezeGame()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            AddIfEnabled(player);
            AddIfEnabled(player.GetComponent<PlayerRun>());
            AddIfEnabled(player.GetComponent<PlayerNoise>());
            AddIfEnabled(player.GetComponent<PlayerFootsteps>());
            AddIfEnabled(player.GetComponent<PlayerInteractor>());
            AddIfEnabled(player.GetComponent<PlayerItems>());
            AddIfEnabled(player.GetComponent<PlayerCrouch>());
            AddIfEnabled(player.GetComponent<PlayerAnimator>());
            AddIfEnabled(player.GetComponentInChildren<FlashlightController>(true));
        }

        // Every monster in the scene: level 1 has one, level 2 has three.
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            AddIfEnabled(brain);
            AddIfEnabled(brain.GetComponent<MonsterSenses>());
            AddIfEnabled(brain.GetComponent<MonsterNavigation>());
            AddIfEnabled(brain.GetComponent<MonsterAnimator>());
            AddIfEnabled(brain.GetComponent<MonsterAudio>());

            // The agent is disabled on its own (it is not a Behaviour), remembering that it was on.
            NavMeshAgent agent = brain.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled)
            {
                agent.enabled = false;
                disabledAgents.Add(agent);
            }
        }

        AddIfEnabled(FindFirstObjectByType<ScareDirector>());
        AddIfEnabled(FindFirstObjectByType<HelicopterSequence>());
    }

    void AddIfEnabled(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled) return;
        behaviour.enabled = false;
        disabledByPause.Add(behaviour);
    }

    void RestoreGame()
    {
        foreach (Behaviour behaviour in disabledByPause)
        {
            if (behaviour != null) behaviour.enabled = true;
        }
        disabledByPause.Clear();

        foreach (NavMeshAgent agent in disabledAgents)
        {
            if (agent != null) agent.enabled = true;
        }
        disabledAgents.Clear();
    }

    // ---------------------------------------------------------------- level actions

    void RestartLevel()
    {
        if (busyRestart) return;
        busyRestart = true;

        state = MenuState.Playing;
        HideAll();
        if (backdrop != null) backdrop.SetActive(false);
        Time.timeScale = 1f;
        AudioListener.pause = false;
        RestoreGame();

        Scene scene = SceneManager.GetActiveScene();

#if UNITY_EDITOR
        // Also works when Level1_House is opened directly instead of from Build Settings.
        if (SceneUtility.GetBuildIndexByScenePath(scene.path) < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }

    void ExitToMainMenu()
    {
        int index = FindSceneBuildIndex(mainMenuSceneName);
        if (index >= 0)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            RestoreGame();
            state = MenuState.Playing;
            SceneManager.LoadScene(index);
            return;
        }

        // There is no main menu scene yet. Stay paused and say so instead of throwing an error.
        if (exitStatusText != null)
        {
            exitStatusText.text = string.IsNullOrWhiteSpace(mainMenuSceneName)
                ? "Menú principal aún no disponible"
                : "No se encontró la escena indicada";
        }
    }

    static int FindSceneBuildIndex(string nameOrPath)
    {
        if (string.IsNullOrWhiteSpace(nameOrPath)) return -1;

        int direct = SceneUtility.GetBuildIndexByScenePath(nameOrPath);
        if (direct >= 0) return direct;

        if (!nameOrPath.Contains("/") && !nameOrPath.EndsWith(".unity"))
        {
            return SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/" + nameOrPath + ".unity");
        }

        return -1;
    }

    // ---------------------------------------------------------------- audio & brightness UI

    static void BindPercentSlider(Slider slider, TextMeshProUGUI label, int initialPercent,
        UnityEngine.Events.UnityAction<float> onChanged)
    {
        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(initialPercent);
            slider.onValueChanged.AddListener(onChanged);
        }

        UpdatePercentLabel(label, initialPercent);
    }

    AudioSettingsController ResolveAudioController()
    {
        AudioSettingsController controller = GetComponent<AudioSettingsController>();
        if (controller == null) controller = FindFirstObjectByType<AudioSettingsController>();
        return controller;
    }

    void OnMasterVolumeChanged(float value)
    {
        int percent = Mathf.RoundToInt(value);
        AudioSettingsController controller = ResolveAudioController();
        if (controller != null) controller.SetMasterPercent(percent);
        UpdatePercentLabel(masterVolumeValueText, percent);
    }

    void OnMusicVolumeChanged(float value)
    {
        int percent = Mathf.RoundToInt(value);
        AudioSettingsController controller = ResolveAudioController();
        if (controller != null) controller.SetMusicPercent(percent);
        UpdatePercentLabel(musicVolumeValueText, percent);
    }

    void OnSfxVolumeChanged(float value)
    {
        int percent = Mathf.RoundToInt(value);
        AudioSettingsController controller = ResolveAudioController();
        if (controller != null) controller.SetSfxPercent(percent);
        UpdatePercentLabel(sfxVolumeValueText, percent);
    }

    void OnBrightnessChanged(float value)
    {
        int percent = Mathf.RoundToInt(value);

        BrightnessController controller = GetComponent<BrightnessController>();
        if (controller == null) controller = FindFirstObjectByType<BrightnessController>();
        if (controller != null) controller.SetPercent(percent);

        UpdatePercentLabel(brightnessValueText, percent);
    }

    void RestoreBrightness()
    {
        BrightnessController.RestoreDefault();
        if (brightnessSlider != null) brightnessSlider.SetValueWithoutNotify(BrightnessController.DefaultPercent);
        UpdatePercentLabel(brightnessValueText, BrightnessController.DefaultPercent);

        AudioSettingsController.RestoreDefaults();
        if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(AudioSettingsController.DefaultPercent);
        if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(AudioSettingsController.DefaultPercent);
        if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(AudioSettingsController.DefaultPercent);
        UpdatePercentLabel(masterVolumeValueText, AudioSettingsController.DefaultPercent);
        UpdatePercentLabel(musicVolumeValueText, AudioSettingsController.DefaultPercent);
        UpdatePercentLabel(sfxVolumeValueText, AudioSettingsController.DefaultPercent);
    }

    static void UpdatePercentLabel(TextMeshProUGUI label, int percent)
    {
        if (label != null) label.text = percent + "%";
    }

    // ---------------------------------------------------------------- panels and fades

    void ShowOnly(CanvasGroup target)
    {
        CanvasGroup[] all = { pausePanel, helpPanel, optionsPanel };
        foreach (CanvasGroup group in all)
        {
            if (group == target) Show(group);
            else Hide(group);
        }
    }

    void HideAll()
    {
        CanvasGroup[] all = { pausePanel, helpPanel, optionsPanel };
        foreach (CanvasGroup group in all) Hide(group);
    }

    void Show(CanvasGroup group)
    {
        if (group == null) return;

        StopFade(group);
        group.gameObject.SetActive(true);
        fades[group] = StartCoroutine(Fade(group, 1f, false));
    }

    void Hide(CanvasGroup group)
    {
        if (group == null || !group.gameObject.activeSelf) return;

        StopFade(group);
        fades[group] = StartCoroutine(Fade(group, 0f, true));
    }

    void StopFade(CanvasGroup group)
    {
        Coroutine running;
        if (fades.TryGetValue(group, out running) && running != null) StopCoroutine(running);
        fades.Remove(group);
    }

    IEnumerator Fade(CanvasGroup group, float target, bool disableAtEnd)
    {
        float from = group.alpha;
        float elapsed = 0f;

        while (elapsed < FadeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / FadeTime));
            group.alpha = Mathf.Lerp(from, target, k);
            yield return null;
        }

        group.alpha = target;
        if (disableAtEnd) group.gameObject.SetActive(false);
        fades.Remove(group);
    }

    static void Select(Button button)
    {
        if (button != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;

        if (state != MenuState.Playing)
        {
            RestoreGame();
            Time.timeScale = timeScaleBeforePause > 0f ? timeScaleBeforePause : 1f;
            AudioListener.pause = audioWasPaused;
        }
    }
}
