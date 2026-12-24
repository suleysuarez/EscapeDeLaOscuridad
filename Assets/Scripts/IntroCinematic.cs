
using System.Collections;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

public class IntroCinematic : MonoBehaviour
{
    public VideoPlayer videoPlayer;
    public GameObject menuCanvas;
    public GameObject cinematicCanvas;
    public string gameplayScene = "Level1_House";

    private bool finished;
    private bool finishRequested;
    private bool isPlaying;
    private AsyncOperation gameplayLoad;
    private GameObject skipHint;

    private void Update()
    {
        if (isPlaying && !finished && Input.GetKeyDown(KeyCode.R))
            SkipIntro();
    }

    private void Start()
    {
        if (cinematicCanvas != null) cinematicCanvas.SetActive(false);
        BuildSkipHint();
        if (videoPlayer != null)
        {
            videoPlayer.playOnAwake = false;
            videoPlayer.loopPointReached += OnVideoFinished;
        }
    }

    public void PlayIntro()
    {
        if (isPlaying) return;

        finished = false;
        finishRequested = false;
        isPlaying = true;

        if (menuCanvas != null) menuCanvas.SetActive(false);
        if (cinematicCanvas != null) cinematicCanvas.SetActive(true);
        if (skipHint != null) skipHint.SetActive(true);

        // Load the gameplay scene in the background during the video. Unity holds it
        // at 90% until the clip ends, then activation is immediate.
        StartCoroutine(PreloadGameplayScene());

        if (videoPlayer == null || videoPlayer.clip == null)
        {
            Debug.LogError("IntroCinematic: falta el VideoPlayer o su clip. Se continuará al nivel.", this);
            FinishIntro();
            return;
        }

        videoPlayer.Stop();
        videoPlayer.Play();
    }

    private IEnumerator PreloadGameplayScene()
    {
        if (string.IsNullOrEmpty(gameplayScene)) yield break;

        try
        {
            gameplayLoad = SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
        }
        catch (System.Exception exception)
        {
            Debug.LogError("IntroCinematic: no se pudo preparar la escena " + gameplayScene + ". " + exception.Message, this);
            yield break;
        }

        if (gameplayLoad == null)
        {
            Debug.LogError("IntroCinematic: Unity no pudo iniciar la carga de " + gameplayScene + ".", this);
            yield break;
        }

        gameplayLoad.allowSceneActivation = false;
        while (gameplayLoad.progress < 0.9f) yield return null;

        if (finishRequested) gameplayLoad.allowSceneActivation = true;
    }

    private void OnVideoFinished(VideoPlayer player)
    {
        FinishIntro();
    }

    public void SkipIntro()
    {
        FinishIntro();
    }

    private void BuildSkipHint()
    {
        if (cinematicCanvas == null) return;

        Canvas parentCanvas = cinematicCanvas.GetComponentInChildren<Canvas>(true);
        if (parentCanvas == null) return;

        GameObject root = new GameObject("IntroSkipHint", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(parentCanvas.transform, false);
        skipHint = root;

        Canvas overlayCanvas = root.GetComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 20;

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 1f);
        rootRect.pivot = new Vector2(0.5f, 1f);
        rootRect.anchoredPosition = new Vector2(0f, -28f);
        rootRect.sizeDelta = new Vector2(300f, 34f);

        MainMenuController menu = FindFirstObjectByType<MainMenuController>();
        TMP_FontAsset font = menu != null ? menu.menuFont : null;
        if (font == null)
        {
            TextMeshProUGUI sample = FindFirstObjectByType<TextMeshProUGUI>();
            if (sample != null) font = sample.font;
        }

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(root.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "Pulsa R para saltar";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 17f;
        label.fontStyle = FontStyles.Normal;
        label.color = Color.white;
        label.raycastTarget = false;
        if (font != null) label.font = font;

        Shadow shadow = labelObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(1f, -1f);
        skipHint.SetActive(false);
    }

    private void FinishIntro()
    {
        if (finished) return;

        finished = true;
        isPlaying = false;
        finishRequested = true;
        if (skipHint != null) skipHint.SetActive(false);

        if (gameplayLoad != null)
        {
            gameplayLoad.allowSceneActivation = true;
        }
        else if (!string.IsNullOrEmpty(gameplayScene))
        {
            // Covers a missing clip or an async preload that could not be started.
            SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
        }
        else
        {
            Debug.LogError("IntroCinematic: no se ha configurado la escena de gameplay.", this);
        }
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
            videoPlayer.loopPointReached -= OnVideoFinished;
    }
}

