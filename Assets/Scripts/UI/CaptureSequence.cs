using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// What happens when the monster catches the player. It listens to MonsterBrain.Captured.
// Put it on one object of the scene ("GameFlow").
//
// 1. THE SCARE (about 1.7 s)
//    The view cuts to the player's eyes and the monster lunges at the camera in a fraction of a second
//    (arms out, face filling the screen), a white flash and a loud shriek hit together, then the camera
//    shakes (small, so it does not make you dizzy) while the light and the screen flicker and a few glitch
//    bars cross the picture. Then the screen goes darker little by little.
// 2. THE DEFEAT SCREEN
//    The camera drifts so that the monster's face stays on the right, half lit from the side, behind the
//    interface. On the left: "¡TE ATRAPÓ!" in aged white with a dark red shadow, and under it the
//    "Reintentar" button (hover and pressed effects). A dark vignette and a few stains of blood frame it.
//    The button reloads the current level only (GameReset puts the shared state back to normal).
// Everything is built by code and kept small for an integrated GPU: a handful of tiny textures and one extra camera.
public class CaptureSequence : MonoBehaviour
{
    // True from the moment of the capture. Other screens (the hiding view) stay away while it is true.
    public static bool InProgress { get; private set; }

    [Header("Caught shot (isometric view only)")]
    [Tooltip("Before the cut to the monster's face, the isometric camera shows the player flinching for this long.")]
    public float caughtShotTime = 0.5f;

    [Header("Scare")]
    [Tooltip("How long the monster takes to lunge at the camera (very short on purpose).")]
    public float lungeTime = 0.24f;
    public float scareTime = 1.75f;
    [Tooltip("Distance from the camera to the monster's face at the end of the lunge.")]
    public float faceDistance = 1.5f;
    public float startFov = 68f;
    public float impactFov = 32f;
    [Range(0f, 1f)] public float scareVolume = 0.75f;

    [Header("Defeat screen")]
    public string title = "¡TE ATRAPÓ!";
    public string retryText = "Reintentar";
    public float settleTime = 0.9f;
    [Tooltip("How far the face moves to the right of the screen (fraction of the screen width).")]
    [Range(0f, 0.35f)] public float faceShift = 0.2f;

    private enum Phase { Playing, Scare, Defeat }

    private Phase phase = Phase.Playing;
    private float phaseStart;

    // Effects driven by the sequence and drawn by OnGUI.
    private float flashAlpha;      // white flash
    private bool flickerOn;        // the picture blinks (and glitch bars cross it)
    private float darkAlpha;       // the screen darkens progressively
    private bool retrying;
    private float retryStart;

    // Small textures made once.
    private Texture2D white, vignette, blood, leftShade;
    private Texture2D buttonNormal, buttonHover, buttonActive;
    private GUIStyle titleStyle, buttonStyle;
    private Font horrorFont;

    void OnEnable()
    {
        MonsterBrain.Captured += OnCaptured;
    }

    void OnDisable()
    {
        MonsterBrain.Captured -= OnCaptured;
    }

    void Start()
    {
        InProgress = false;

        // Until now the monsters let the player go after a capture; from now on the capture is final.
        // Every monster has to be updated: in level 2 there are three of them.
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            brain.releaseAfterCapture = false;
        }

        BuildTextures();
    }

    // The brain that caught the player is the star of the scare; the others are stopped.
    void OnCaptured(MonsterBrain captor)
    {
        if (phase != Phase.Playing) return;
        StartCoroutine(Sequence(captor));
    }

    void Update()
    {
        // The keyboard also works on the defeat screen.
        if (phase == Phase.Defeat && !retrying && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.R)))
        {
            StartCoroutine(RetryRoutine());
        }
    }

    // ================================================================ the scare and the settle

    IEnumerator Sequence(MonsterBrain captor)
    {
        InProgress = true;
        phase = Phase.Scare;
        phaseStart = Time.unscaledTime;

        // In first person the player's body is not on the screen, so only the isometric view gets the extra shot.
        CameraViewSwitch viewSwitch = FindFirstObjectByType<CameraViewSwitch>();
        bool wasFirstPerson = viewSwitch != null && viewSwitch.IsFirstPerson;

        FreezePlayer();
        FreezeOtherMonsters(captor);

        // The monster that caught him (or the first one, in a scene with a single monster).
        MonsterBrain brain = captor != null ? captor : FindFirstObjectByType<MonsterBrain>();
        Transform monster = brain != null ? brain.transform : null;
        Transform head = monster != null ? FindDeep(monster, "Head") : null;
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();

        if (monster == null || head == null || movement == null)
        {
            // Nothing to show: go straight to the defeat screen.
            yield return StartCoroutine(DefeatOnly());
            yield break;
        }

        // The agent is switched off so that the monster can be moved by hand during the lunge.
        NavMeshAgent agent = monster.GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;

        // The shot of the player: he flinches and the monster closes in on him (the view is still the game's camera).
        if (!wasFirstPerson)
        {
            PlayerAnimator playerAnimator = movement.GetComponent<PlayerAnimator>();
            if (playerAnimator != null) playerAnimator.PlayCaught();

            Vector3 shotStart = monster.position;
            Vector3 shotToPlayer = movement.transform.position - monster.position;
            shotToPlayer.y = 0f;
            float shotDistance = shotToPlayer.magnitude;
            Vector3 shotDirection = shotDistance > 0.01f ? shotToPlayer / shotDistance : -monster.forward;
            float shotStep = Mathf.Max(0f, shotDistance - 1.1f);

            for (float shotT = 0f; shotT < caughtShotTime; shotT += Time.unscaledDeltaTime)
            {
                float shotE = Mathf.Clamp01(shotT / caughtShotTime);
                monster.position = shotStart + shotDirection * shotStep * shotE * shotE;
                yield return null;
            }
        }

        // ---- the scare camera, its light and its sound ----
        Vector3 eye = movement.transform.position + Vector3.up * 0.7f;

        GameObject cameraObject = new GameObject("ScareCamera");
        Camera scare = cameraObject.AddComponent<Camera>();
        scare.clearFlags = CameraClearFlags.SolidColor;
        scare.backgroundColor = Color.black;
        scare.nearClipPlane = 0.05f;
        scare.depth = 100f;
        scare.fieldOfView = startFov;
        cameraObject.transform.position = eye;

        Light faceLight = new GameObject("ScareLight").AddComponent<Light>();
        faceLight.type = LightType.Point;
        faceLight.color = new Color(1f, 0.92f, 0.85f);
        faceLight.intensity = 5f;
        faceLight.range = 8f;
        faceLight.shadows = LightShadows.None;

        AudioSource sound = cameraObject.AddComponent<AudioSource>();
        sound.spatialBlend = 0f;
        sound.volume = scareVolume * AudioSettingsController.SfxScale;
        sound.PlayOneShot(ProceduralSounds.Scare());

        Camera gameCamera = Camera.main;
        if (gameCamera != null) gameCamera.enabled = false;

        // ---- how far the monster must come so that its face fills the screen ----
        Vector3 face0 = FacePoint(head);
        Vector3 toCamera = eye - monster.position;
        toCamera.y = 0f;
        float horizontal = toCamera.magnitude;
        Vector3 toCameraDir = horizontal > 0.01f ? toCamera / horizontal : -monster.forward;
        float dy = face0.y - eye.y;
        float need = Mathf.Abs(dy) < faceDistance - 0.1f ? Mathf.Sqrt(faceDistance * faceDistance - dy * dy) : 0.4f;
        float travel = Mathf.Max(0f, horizontal - need);
        Vector3 monsterStart = monster.position;

        float elapsed = 0f;
        float flickerTimer = 0f;
        float fadeStart = scareTime - 0.55f;

        while (elapsed < scareTime)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            // The lunge: slow at first, then it throws itself at the camera (cubic ease-in).
            float tl = Mathf.Clamp01(elapsed / lungeTime);
            float ease = tl * tl * tl;
            monster.position = monsterStart + toCameraDir * travel * ease;

            // After the impact: shake that fades away, with a little roll, zoom jitter and flicker.
            float after = Mathf.Max(0f, elapsed - lungeTime);
            float shake = elapsed < lungeTime ? 0.008f : 0.11f * Mathf.Exp(-after * 3.2f);

            Vector3 face = FacePoint(head);
            Vector3 position = eye + Random.insideUnitSphere * shake;
            Quaternion look = Quaternion.LookRotation(face - position);
            float roll = Random.Range(-1f, 1f) * shake * 22f;

            cameraObject.transform.position = position;
            cameraObject.transform.rotation = look * Quaternion.Euler(0f, 0f, roll);
            scare.fieldOfView = Mathf.Lerp(startFov, impactFov, ease) + (after > 0f ? Random.Range(-1f, 1f) * shake * 18f : 0f);

            if (after > 0f && after < 0.85f)
            {
                flickerTimer -= dt;
                if (flickerTimer <= 0f)
                {
                    flickerTimer = Random.Range(0.04f, 0.11f);
                    flickerOn = Random.value < 0.4f;
                }
            }
            else
            {
                flickerOn = false;
            }

            faceLight.intensity = flickerOn ? 0.4f : 5f;
            faceLight.transform.position = position + Vector3.up * 0.3f - (face - position).normalized * 0.2f;

            // The white flash right at the impact.
            flashAlpha = elapsed < lungeTime ? 0f : Mathf.Clamp01(1f - after / 0.12f);

            // Then the screen goes darker little by little.
            darkAlpha = elapsed < fadeStart ? 0f : Mathf.Clamp01((elapsed - fadeStart) / (scareTime - fadeStart)) * 0.8f;

            yield return null;
        }

        // ---- the defeat screen: time stops, the mouse is free ----
        phase = Phase.Defeat;
        phaseStart = Time.unscaledTime;
        flashAlpha = 0f;
        flickerOn = false;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Final composition: the face on the right and lit from the side (half of it in shadow).
        Vector3 faceNow = FacePoint(head);
        Vector3 startPos = cameraObject.transform.position;
        Quaternion startRot = cameraObject.transform.rotation;
        float startFovNow = scare.fieldOfView;

        float finalFov = 38f;
        Vector3 direction = (startPos - faceNow).normalized;
        float distance = faceDistance * 1.12f;
        Vector3 baseCamera = faceNow + direction * distance;
        Quaternion finalRot = Quaternion.LookRotation(faceNow - baseCamera);
        Vector3 right = finalRot * Vector3.right;
        float aspect = Mathf.Max(0.5f, Screen.width / (float)Screen.height);
        float halfHeight = Mathf.Tan(finalFov * 0.5f * Mathf.Deg2Rad);
        float visibleWidth = 2f * distance * halfHeight * aspect;
        Vector3 finalPos = baseCamera - right * (faceShift * visibleWidth); // camera to the left = face to the right

        faceLight.color = new Color(1f, 0.82f, 0.75f);
        faceLight.range = 6f;

        float settle = 0f;
        float darkFrom = darkAlpha;

        while (true)
        {
            settle += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(settle / settleTime));

            // A very slow breathing sway so the picture is never dead still.
            Vector3 sway = (finalRot * Vector3.up) * Mathf.Sin(Time.unscaledTime * 0.9f) * 0.012f
                           + right * Mathf.Sin(Time.unscaledTime * 0.55f) * 0.012f;

            cameraObject.transform.position = Vector3.Lerp(startPos, finalPos, k) + sway * k;
            cameraObject.transform.rotation = Quaternion.Slerp(startRot, finalRot, k);
            scare.fieldOfView = Mathf.Lerp(startFovNow, finalFov, k);

            // The light moves to the side of the face: the left half is lit, the right half falls into shadow.
            Vector3 side = faceNow - right * 1.4f + Vector3.up * 0.6f + (baseCamera - faceNow).normalized * 0.7f;
            faceLight.transform.position = Vector3.Lerp(faceLight.transform.position, side, k);
            faceLight.intensity = Mathf.Lerp(5f, 3.2f, k) * (0.94f + 0.06f * Mathf.Sin(Time.unscaledTime * 7f));

            // From almost black the picture comes back to a dim, readable level.
            darkAlpha = Mathf.Lerp(darkFrom, 0.42f, k);

            yield return null;
        }
    }

    // No monster to film (should not happen): just show the defeat screen.
    IEnumerator DefeatOnly()
    {
        phase = Phase.Defeat;
        phaseStart = Time.unscaledTime;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        darkAlpha = 0.6f;
        yield break;
    }

    // The player cannot do anything any more, and the screen is cleaned of everything but the scare.
    void FreezePlayer()
    {
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();

        if (movement != null)
        {
            Behaviour[] stop =
            {
                movement,
                movement.GetComponent<PlayerRun>(),
                movement.GetComponent<PlayerNoise>(),
                movement.GetComponent<PlayerItems>(),
                movement.GetComponent<PlayerInteractor>(),
                movement.GetComponentInChildren<FlashlightController>(true)
            };
            foreach (Behaviour b in stop) if (b != null) b.enabled = false;
        }

        // Stops the view switch (it would capture the mouse again).
        CameraViewSwitch view = FindFirstObjectByType<CameraViewSwitch>();
        if (view != null) view.enabled = false;

        // No debug text over the scare (level 2 has up to three monsters).
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            brain.showDebug = false;
        }
    }

    // The monster that caught the player stays in the shot; the others stop dead so they cannot
    // walk into the scare camera, make noise or capture the player a second time.
    void FreezeOtherMonsters(MonsterBrain captor)
    {
        foreach (MonsterBrain other in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (other == captor) continue;

            other.enabled = false;
            other.showDebug = false;

            MonsterSenses senses = other.GetComponent<MonsterSenses>();
            if (senses != null) senses.enabled = false;

            MonsterNavigation navigation = other.GetComponent<MonsterNavigation>();
            if (navigation != null) navigation.enabled = false;

            MonsterAnimator animator = other.GetComponent<MonsterAnimator>();
            if (animator != null) animator.enabled = false;

            MonsterAudio audio = other.GetComponent<MonsterAudio>();
            if (audio != null) audio.enabled = false;

            NavMeshAgent agent = other.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
        }
    }

    static Vector3 FacePoint(Transform head)
    {
        return head.position + head.up * 0.3f;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name) return t;
        }
        return null;
    }

    // ================================================================ the screen

    void OnGUI()
    {
        if (phase == Phase.Playing) return;

        // The scare draws random things (blink, glitch bars): once per frame, not once per GUI event.
        if (phase == Phase.Scare && Event.current.type != EventType.Repaint) return;

        float w = Screen.width, h = Screen.height;
        float scale = h / 1080f;
        float since = Time.unscaledTime - phaseStart;

        // ---- the scare: flash, blink, glitch bars and the progressive darkness ----
        if (phase == Phase.Scare)
        {
            if (flickerOn)
            {
                Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.78f));
                DrawGlitchBars(w, h);
            }

            if (darkAlpha > 0f) Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, darkAlpha));
            if (flashAlpha > 0f) Fill(new Rect(0f, 0f, w, h), new Color(1f, 0.96f, 0.92f, flashAlpha * 0.95f));
            return;
        }

        // ---- the defeat screen ----
        float fade = Mathf.Clamp01(since / (settleTime * 0.8f));

        Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0f, 0f, darkAlpha));

        // A shade from the left so the text reads well, and the vignette around the whole screen.
        GUI.color = new Color(1f, 1f, 1f, 0.9f * fade);
        GUI.DrawTexture(new Rect(0f, 0f, w * 0.7f, h), leftShade);
        GUI.color = new Color(1f, 1f, 1f, fade);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), vignette);

        // Stains of blood in the corners and a few drips from the top (subtle).
        GUI.color = new Color(1f, 1f, 1f, 0.55f * fade);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), blood);
        GUI.color = Color.white;

        EnsureStyles(scale, w);

        // The title: aged white, with a dark red shadow, a faint tremor and a flicker now and then.
        float centerX = w * 0.31f;
        Rect titleRect = new Rect(centerX - w * 0.30f, h * 0.20f, w * 0.60f, 190f * scale);
        float tremor = Mathf.Floor(Time.unscaledTime * 10f);
        Vector2 jitter = new Vector2(Mathf.Sin(tremor * 12.9f), Mathf.Cos(tremor * 7.3f)) * 2f * scale;
        float flicker = Mathf.Sin(Time.unscaledTime * 31f) > 0.93f ? 0.55f : 1f;
        float titleAlpha = Mathf.Clamp01((since - 0.25f) / 0.45f) * flicker;

        DrawTitle(titleRect, jitter, titleAlpha, scale);

        // The button, under the message.
        float bw = 330f * scale, bh = 70f * scale;
        Rect button = new Rect(centerX - bw * 0.5f, titleRect.yMax + 14f * scale, bw, bh);
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((since - 0.55f) / 0.4f));

        if (!retrying && GUI.Button(button, retryText, buttonStyle))
        {
            StartCoroutine(RetryRoutine());
        }
        GUI.color = Color.white;

        // Pressing the button: a red flash and the screen closes to black before the level loads.
        if (retrying)
        {
            float r = Mathf.Clamp01((Time.unscaledTime - retryStart) / 0.4f);
            Fill(new Rect(0f, 0f, w, h), new Color(0.5f, 0f, 0f, (1f - r) * 0.5f));
            Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, r));
        }
    }

    void DrawTitle(Rect rect, Vector2 jitter, float alpha, float scale)
    {
        // Dark red shadow (thick), black outline, then the aged white letters.
        Color shadow = new Color(0.45f, 0.02f, 0.02f, alpha);
        Color outline = new Color(0f, 0f, 0f, alpha * 0.9f);
        Color text = new Color(0.88f, 0.84f, 0.76f, alpha);

        DrawLabel(rect, jitter + new Vector2(5f, 6f) * scale, shadow);
        DrawLabel(rect, jitter + new Vector2(-2f, 0f) * scale, outline);
        DrawLabel(rect, jitter + new Vector2(2f, 0f) * scale, outline);
        DrawLabel(rect, jitter + new Vector2(0f, 2f) * scale, outline);
        DrawLabel(rect, jitter + new Vector2(0f, -2f) * scale, outline);
        DrawLabel(rect, jitter, text);
    }

    void DrawLabel(Rect rect, Vector2 offset, Color color)
    {
        titleStyle.normal.textColor = color;
        GUI.Label(new Rect(rect.x + offset.x, rect.y + offset.y, rect.width, rect.height), title, titleStyle);
    }

    // Thin bright lines at random heights, only while the picture blinks.
    void DrawGlitchBars(float w, float h)
    {
        for (int i = 0; i < 4; i++)
        {
            float y = Random.value * h;
            float thickness = Random.Range(0.004f, 0.02f) * h;
            Color c = Random.value < 0.5f ? new Color(0.8f, 0.9f, 1f, 0.16f) : new Color(1f, 0.2f, 0.2f, 0.16f);
            Fill(new Rect(Random.value * w * 0.2f, y, w, thickness), c);
        }
    }

    void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, white);
        GUI.color = previous;
    }

    // ================================================================ retry

    IEnumerator RetryRoutine()
    {
        retrying = true;
        retryStart = Time.unscaledTime;

        AudioSource click = gameObject.GetComponent<AudioSource>();
        if (click == null) click = gameObject.AddComponent<AudioSource>();
        click.spatialBlend = 0f;
        click.PlayOneShot(ProceduralSounds.Click(), 0.9f * AudioSettingsController.SfxScale);

        yield return new WaitForSecondsRealtime(0.4f);
        Retry();
    }

    // Reloads the level the player is in (only this one).
    void Retry()
    {
        Time.timeScale = 1f;

        Scene scene = SceneManager.GetActiveScene();

#if UNITY_EDITOR
        // In the Editor the scene may not be in the Build Settings yet; this works either way.
        if (SceneUtility.GetBuildIndexByScenePath(scene.path) < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif

        SceneManager.LoadScene(scene.buildIndex);
    }

    // ================================================================ styles and textures

    void EnsureStyles(float scale, float screenWidth)
    {
        if (horrorFont == null)
        {
            // "Chiller" (comes with Office) if it is installed; otherwise the next one that exists.
            horrorFont = Font.CreateDynamicFontFromOSFont(new[] { "Chiller", "Impact", "Georgia", "Arial" }, 64);
        }

        // The size follows the screen, but never wider than the left 60% of it.
        int titleSize = Mathf.RoundToInt(Mathf.Min(170f * scale, screenWidth * 0.62f / 5.2f));

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Normal,
                wordWrap = false
            };
            titleStyle.font = horrorFont;

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                border = new RectOffset(3, 3, 3, 3)
            };
            buttonStyle.font = horrorFont;
            buttonStyle.normal.background = buttonNormal;
            buttonStyle.hover.background = buttonHover;
            buttonStyle.active.background = buttonActive;
            buttonStyle.focused.background = buttonNormal;
            buttonStyle.normal.textColor = new Color(0.92f, 0.9f, 0.88f);
            buttonStyle.hover.textColor = Color.white;
            buttonStyle.active.textColor = new Color(0.8f, 0.7f, 0.7f);
            buttonStyle.focused.textColor = buttonStyle.normal.textColor;
        }

        titleStyle.fontSize = titleSize;
        buttonStyle.fontSize = Mathf.Max(18, Mathf.RoundToInt(38f * scale));
    }

    void BuildTextures()
    {
        white = Texture2D.whiteTexture;

        // Dark vignette: clear in the middle, black at the corners.
        vignette = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        vignette.wrapMode = TextureWrapMode.Clamp;
        Color32[] v = new Color32[128 * 128];
        for (int y = 0; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;
                float a = Mathf.SmoothStep(0.35f, 1f, d) * 0.92f;
                v[y * 128 + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
        }
        vignette.SetPixels32(v);
        vignette.Apply();

        // A shade that is black on the left and clear on the right.
        leftShade = new Texture2D(64, 1, TextureFormat.RGBA32, false);
        leftShade.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 64; x++)
        {
            float a = 1f - Mathf.SmoothStep(0f, 1f, x / 63f);
            leftShade.SetPixel(x, 0, new Color(0.01f, 0f, 0f, a * 0.85f));
        }
        leftShade.Apply();

        // Blood: soft stains near the corners and the edges, and a few drips from the top.
        blood = new Texture2D(256, 256, TextureFormat.RGBA32, false);
        blood.wrapMode = TextureWrapMode.Clamp;
        float[] alpha = new float[256 * 256];
        System.Random rng = new System.Random(21);

        for (int i = 0; i < 16; i++)
        {
            // Blotches: centers near the border of the picture.
            float cx = (float)rng.NextDouble();
            float cy = (float)rng.NextDouble();
            if (rng.NextDouble() < 0.5) cx = cx < 0.5f ? cx * 0.25f : 1f - (1f - cx) * 0.25f;
            else cy = cy < 0.5f ? cy * 0.25f : 1f - (1f - cy) * 0.25f;
            float radius = Mathf.Lerp(0.03f, 0.09f, (float)rng.NextDouble());
            AddBlotch(alpha, cx, cy, radius, (float)rng.NextDouble());
        }

        for (int i = 0; i < 7; i++)
        {
            // Drips: a thin line that runs down from the top with a round end.
            float cx = 0.05f + 0.9f * (float)rng.NextDouble();
            float length = Mathf.Lerp(0.08f, 0.3f, (float)rng.NextDouble());
            AddDrip(alpha, cx, length, Mathf.Lerp(0.004f, 0.009f, (float)rng.NextDouble()));
        }

        Color32[] b = new Color32[256 * 256];
        for (int i = 0; i < b.Length; i++)
        {
            byte a = (byte)(Mathf.Clamp01(alpha[i]) * 255f);
            b[i] = new Color32(120, 8, 8, a);
        }
        blood.SetPixels32(b);
        blood.Apply();

        buttonNormal = MakeButtonTexture(new Color(0.09f, 0.05f, 0.05f), new Color(0.33f, 0.09f, 0.09f));
        buttonHover = MakeButtonTexture(new Color(0.20f, 0.06f, 0.06f), new Color(0.62f, 0.14f, 0.14f));
        buttonActive = MakeButtonTexture(new Color(0.04f, 0.02f, 0.02f), new Color(0.85f, 0.2f, 0.2f));
    }

    static void AddBlotch(float[] alpha, float cx, float cy, float radius, float seed)
    {
        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                float dx = x / 255f - cx, dy = y / 255f - cy;
                float angle = Mathf.Atan2(dy, dx);
                float wobble = 1f + 0.35f * Mathf.Sin(angle * 5f + seed * 10f) + 0.2f * Mathf.Sin(angle * 11f + seed * 3f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) / (radius * wobble);
                if (d < 1f) alpha[y * 256 + x] = Mathf.Max(alpha[y * 256 + x], (1f - d * d) * 0.9f);
            }
        }
    }

    static void AddDrip(float[] alpha, float cx, float length, float width)
    {
        for (int y = 0; y < 256; y++)
        {
            // y = 255 is the top of the picture: the drip runs down from there.
            float fromTop = (255 - y) / 255f;
            if (fromTop > length) continue;

            float taper = 1f - 0.4f * (fromTop / length);
            float tip = fromTop > length - width * 3f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (fromTop - (length - width * 3f)) / (width * 3f))) : 1f;

            for (int x = 0; x < 256; x++)
            {
                float dx = Mathf.Abs(x / 255f - cx) / (width * taper * tip + 0.0001f);
                if (dx < 1f) alpha[y * 256 + x] = Mathf.Max(alpha[y * 256 + x], (1f - dx * dx) * 0.85f);
            }
        }
    }

    // A flat button picture with a thin border (it stretches: GUIStyle.border keeps the edge).
    static Texture2D MakeButtonTexture(Color fill, Color border)
    {
        int size = 12;
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Point;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool edge = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                t.SetPixel(x, y, edge ? border : fill);
            }
        }

        t.Apply();
        return t;
    }
}
