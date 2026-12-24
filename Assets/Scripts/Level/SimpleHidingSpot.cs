using System.Collections;
using UnityEngine;

// Escondite en arbusto del bosque (Nivel 2):
// - Integrado con Interactable / PlayerInteractor (tecla E).
// - Actualiza PlayerStatus (IsHidden, HideSpotPosition, MonsterSawEntering, SawBrain) para que el monstruo no detecte al jugador.
// - Transición suave hacia el centro del arbusto, bloqueando movimiento y reproduciendo un sonido sutil de hojas al entrar/salir.
[RequireComponent(typeof(Collider))]
public class SimpleHidingSpot : MonoBehaviour
{
    [Tooltip("Texto mostrado al estar cerca (PlayerInteractor antepone '[E] ').")]
    public string promptEnter = "Esconderse";

    [Tooltip("Texto mostrado mientras está escondido (PlayerInteractor antepone '[E] ').")]
    public string promptExit = "Salir del escondite";

    [Tooltip("Duración de la transición suave al entrar o salir.")]
    public float transitionTime = 0.3f;

    private Interactable interactable;
    private Collider triggerCollider;
    private AudioSource audioSource;
    private AudioClip enterClip;
    private AudioClip exitClip;

    private bool hidden;
    private bool busy;
    private float nextToggleTime;

    private PlayerMovement movement;
    private Transform player;
    private CharacterController controller;
    private Behaviour[] disabledBehaviours;
    private bool[] disabledBehavioursWereEnabled;
    private Renderer[] playerRenderers;
    private bool[] rendererWasEnabled;
    private Collider[] playerColliders;
    private bool[] colliderWasEnabled;
    private FlashlightController flashlightController;
    private Light flashlight;
    private bool flashlightWasEnabled;
    private Vector3 enterPosition;
    private Quaternion enterRotation;
    private CameraViewSwitch cameraView;
    private Vector2 enterLookAngles;
    private bool savedLookAngles;
    private Texture2D fadeLeft;
    private Texture2D fadeRight;
    private GUIStyle hintStyle;
    private CursorLockMode cursorLockBeforeHide;
    private bool cursorVisibleBeforeHide;

    void Awake()
    {
        triggerCollider = GetComponent<Collider>();
        if (triggerCollider != null) triggerCollider.isTrigger = true;

        interactable = GetComponent<Interactable>();
        if (interactable == null)
            interactable = gameObject.AddComponent<Interactable>();

        interactable.promptText = promptEnter;
        interactable.onInteract.AddListener(ToggleHide);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0.6f;
            audioSource.volume = 0.45f;
        }

        enterClip = CreateRustleClip("LeafEnter", 17, 0.28f, 0.16f);
        exitClip = CreateRustleClip("LeafExit", 43, 0.24f, 0.22f);
    }

    public void ToggleHide()
    {
        if (busy || Time.time < nextToggleTime) return;
        nextToggleTime = Time.time + 0.25f;

        if (hidden)
            StartCoroutine(ExitRoutine());
        else
            StartCoroutine(EnterRoutine());
    }

    IEnumerator EnterRoutine()
    {
        movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) yield break;

        // Comprobar proximidad real al arbusto.
        float flatDist = Vector2.Distance(
            new Vector2(movement.transform.position.x, movement.transform.position.z),
            new Vector2(transform.position.x, transform.position.z));
        if (flatDist > 3.2f) yield break;

        busy = true;
        player = movement.transform;
        cursorLockBeforeHide = Cursor.lockState;
        cursorVisibleBeforeHide = Cursor.visible;
        controller = player.GetComponent<CharacterController>();
        enterPosition = player.position;
        enterRotation = player.rotation;
        cameraView = Camera.main != null ? Camera.main.GetComponent<CameraViewSwitch>() : null;
        savedLookAngles = cameraView != null;
        if (savedLookAngles) enterLookAngles = cameraView.GetLookAngles();

        // Verificar si algún monstruo vio al jugador entrar.
        bool seen = false;
        MonsterBrain witness = null;
        foreach (MonsterSenses senses in FindObjectsByType<MonsterSenses>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (senses != null && senses.CanSeePlayer)
            {
                seen = true;
                witness = senses.GetComponent<MonsterBrain>();
                break;
            }
        }

        // Bloquear controles de movimiento y linterna.
        disabledBehaviours = new Behaviour[]
        {
            movement,
            movement.GetComponent<PlayerRun>(),
            movement.GetComponent<PlayerNoise>(),
            movement.GetComponent<PlayerCrouch>(),
            movement.GetComponentInChildren<FlashlightController>(true)
        };
        disabledBehavioursWereEnabled = new bool[disabledBehaviours.Length];
        for (int i = 0; i < disabledBehaviours.Length; i++)
        {
            Behaviour behaviour = disabledBehaviours[i];
            if (behaviour == null) continue;
            disabledBehavioursWereEnabled[i] = behaviour.enabled;
            behaviour.enabled = false;
        }

        flashlightController = movement.GetComponentInChildren<FlashlightController>(true);
        flashlight = flashlightController != null
            ? flashlightController.FlashlightLight
            : movement.GetComponentInChildren<Light>(true);
        flashlightWasEnabled = flashlight != null && flashlight.enabled;
        if (flashlight != null) flashlight.enabled = false;

        if (controller != null) controller.enabled = false;

        PlayerAnimator anim = movement.GetComponent<PlayerAnimator>();
        if (anim != null) anim.SetHiding(true);

        PlayRustle(enterClip);

        // Deja al jugador dentro del follaje, junto a una pequeña abertura hacia el exterior.
        Vector3 peekDirection = transform.forward;
        peekDirection.y = 0f;
        if (peekDirection.sqrMagnitude < 0.001f) peekDirection = Vector3.forward;
        peekDirection.Normalize();
        Vector3 startPos = player.position;
        float groundY = SampleGroundY(transform.position, startPos.y);
        Vector3 targetPos = new Vector3(transform.position.x, groundY + 0.55f, transform.position.z) + peekDirection * 1.35f;

        for (float t = 0f; t < transitionTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, transitionTime));
            player.position = Vector3.Lerp(startPos, targetPos, k);
            yield return null;
        }
        player.position = targetPos;
        player.rotation = Quaternion.LookRotation(peekDirection, Vector3.up);
        if (cameraView != null) cameraView.LookToward(peekDirection);

        // Ocultar visualmente al jugador y desactivar sus colliders mientras está dentro.
        playerRenderers = player.GetComponentsInChildren<Renderer>(true);
        rendererWasEnabled = new bool[playerRenderers.Length];
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            if (playerRenderers[i] == null) continue;
            rendererWasEnabled[i] = playerRenderers[i].enabled;
            playerRenderers[i].enabled = false;
        }

        playerColliders = player.GetComponentsInChildren<Collider>(true);
        colliderWasEnabled = new bool[playerColliders.Length];
        for (int i = 0; i < playerColliders.Length; i++)
        {
            if (playerColliders[i] == null || playerColliders[i] == controller) continue;
            colliderWasEnabled[i] = playerColliders[i].enabled;
            playerColliders[i].enabled = false;
        }

        hidden = true;
        PlayerStatus.IsHidden = true;
        PlayerStatus.HideSpotPosition = transform.position;
        PlayerStatus.MonsterSawEntering = seen;
        PlayerStatus.SawBrain = witness;
        if (cameraView != null)
        {
            Vector3 peekCameraPosition = transform.position + peekDirection * 3.4f + Vector3.up * 1.25f;
            cameraView.BeginHiddenPeek(peekCameraPosition, peekDirection);
        }

        if (interactable != null) interactable.promptText = promptExit;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // The development-only signal test is a real on-screen button, so free the
        // cursor while hidden. The original cursor state is restored when leaving.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
#endif
        busy = false;
    }

    IEnumerator ExitRoutine()
    {
        if (player == null)
        {
            hidden = false;
            PlayerStatus.IsHidden = false;
            yield break;
        }

        busy = true;
        PlayRustle(exitClip);

        // Restaurar visibilidad y colliders antes de salir.
        if (playerRenderers != null)
        {
            for (int i = 0; i < playerRenderers.Length; i++)
                if (playerRenderers[i] != null) playerRenderers[i].enabled = rendererWasEnabled[i];
        }

        if (playerColliders != null)
        {
            for (int i = 0; i < playerColliders.Length; i++)
                if (playerColliders[i] != null && playerColliders[i] != controller)
                    playerColliders[i].enabled = colliderWasEnabled[i];
        }

        Vector3 startPos = player.position;
        Vector3 exitPos = enterPosition != Vector3.zero ? enterPosition : transform.position + Vector3.back * 1.6f;
        exitPos.y = Mathf.Max(exitPos.y, SampleGroundY(exitPos, exitPos.y) + 0.95f);

        for (float t = 0f; t < transitionTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, transitionTime));
            player.position = Vector3.Lerp(startPos, exitPos, k);
            yield return null;
        }
        player.position = exitPos;
        player.rotation = enterRotation;
        if (cameraView != null)
        {
            cameraView.EndHiddenPeek();
            if (savedLookAngles) cameraView.SetLookAngles(enterLookAngles);
        }

        PlayerAnimator anim = movement != null ? movement.GetComponent<PlayerAnimator>() : null;
        if (anim != null) anim.SetHiding(false);

        if (controller != null) controller.enabled = true;

        if (disabledBehaviours != null && disabledBehavioursWereEnabled != null)
        {
            for (int i = 0; i < disabledBehaviours.Length; i++)
            {
                Behaviour behaviour = disabledBehaviours[i];
                if (behaviour != null) behaviour.enabled = disabledBehavioursWereEnabled[i];
            }
        }

        if (flashlight != null && flashlightWasEnabled)
            flashlight.enabled = true;

        hidden = false;
        PlayerStatus.IsHidden = false;
        PlayerStatus.MonsterSawEntering = false;
        PlayerStatus.SawBrain = null;

        if (interactable != null) interactable.promptText = promptEnter;

        player = null;
        movement = null;
        controller = null;
        cameraView = null;
        savedLookAngles = false;
        enterPosition = Vector3.zero;
        busy = false;

        Cursor.lockState = cursorLockBeforeHide;
        Cursor.visible = cursorVisibleBeforeHide;
    }

    void PlayRustle(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    void OnGUI()
    {
        if (PauseMenu.IsOpen || !hidden || CaptureSequence.InProgress) return;
        if (fadeLeft == null) BuildPeekTextures();

        int previousDepth = GUI.depth;
        GUI.depth = -30;

        float width = Screen.width;
        float height = Screen.height;
        float slit = width * (0.085f + 0.006f * Mathf.Sin(Time.time * 1.6f));
        float soft = width * 0.05f;
        float center = width * 0.5f;
        Color foliageShade = new Color(0.008f, 0.016f, 0.004f, 0.985f);
        float leftEdge = center - slit * 0.5f;
        float rightEdge = center + slit * 0.5f;

        FillPeek(new Rect(0f, 0f, leftEdge - soft, height), foliageShade);
        FillPeek(new Rect(rightEdge + soft, 0f, width - rightEdge - soft, height), foliageShade);
        GUI.color = new Color(1f, 1f, 1f, 0.99f);
        GUI.DrawTexture(new Rect(leftEdge - soft, 0f, soft, height), fadeLeft);
        GUI.DrawTexture(new Rect(rightEdge, 0f, soft, height), fadeRight);
        GUI.color = Color.white;
        FillPeek(new Rect(leftEdge - soft, 0f, slit + soft * 2f, height * 0.08f), new Color(0f, 0f, 0f, 0.55f));
        FillPeek(new Rect(leftEdge - soft, height * 0.92f, slit + soft * 2f, height * 0.08f), new Color(0f, 0f, 0f, 0.55f));

        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                richText = false
            };
        }
        hintStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(height / 36f), 18, 30);
        hintStyle.normal.textColor = Color.white;
        Rect hintBox = new Rect(width * 0.5f - Mathf.Min(260f, width * 0.44f), height * 0.855f,
            Mathf.Min(520f, width * 0.88f), Mathf.Max(68f, height * 0.105f));
        FillPeek(hintBox, new Color(0.008f, 0.018f, 0.004f, 0.94f));
        string hint = "ESTÁS ESCONDIDO\n[E]  SALIR DEL ESCONDITE";
        GUI.color = new Color(0f, 0f, 0f, 0.95f);
        GUI.Label(new Rect(hintBox.x + 2f, hintBox.y + 2f, hintBox.width, hintBox.height), hint, hintStyle);
        GUI.color = Color.white;
        GUI.Label(hintBox, hint, hintStyle);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Rect testButton = new Rect(width * 0.5f - 190f, height * 0.79f, 380f, 46f);
        bool canStartTest = Level2Progress.RadioStory == Level2Progress.RadioStoryState.NotStarted;
        bool oldGuiEnabled = GUI.enabled;
        GUI.enabled = oldGuiEnabled && canStartTest;
        if (GUI.Button(testButton, canStartTest ? "PRUEBA: RADIO + CLARO + HELICÓPTERO" : "PRUEBA DE SEÑAL EN CURSO"))
        {
            RadioStation radio = FindFirstObjectByType<RadioStation>();
            if (radio != null) radio.StartHiddenSequenceTest();
        }
        GUI.enabled = oldGuiEnabled;
#endif
        GUI.depth = previousDepth;
    }

    void FillPeek(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    void BuildPeekTextures()
    {
        fadeLeft = new Texture2D(32, 1, TextureFormat.RGBA32, false);
        fadeRight = new Texture2D(32, 1, TextureFormat.RGBA32, false);
        fadeLeft.wrapMode = fadeRight.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 32; x++)
        {
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, x / 31f);
            Color shade = new Color(0.008f, 0.016f, 0.004f, alpha);
            fadeLeft.SetPixel(x, 0, shade);
            fadeRight.SetPixel(31 - x, 0, shade);
        }
        fadeLeft.Apply();
        fadeRight.Apply();
    }

    static float SampleGroundY(Vector3 pos, float fallbackY)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(pos.x, pos.y + 4f, pos.z), Vector3.down, out hit, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return fallbackY;
    }

    static AudioClip CreateRustleClip(string clipName, int seed, float duration, float brightness)
    {
        const int rate = 22050;
        int samples = Mathf.Max(1, (int)(rate * duration));
        float[] data = new float[samples];
        System.Random rng = new System.Random(seed);
        float prev = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)samples;
            float env = Mathf.Sin(t * Mathf.PI); // entrada y salida suaves
            float white = (float)rng.NextDouble() * 2f - 1f;
            prev = Mathf.Lerp(prev, white, brightness);
            data[i] = (white - prev * 0.7f) * env * 0.35f;
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnDisable()
    {
        if (hidden)
        {
            hidden = false;
            PlayerStatus.IsHidden = false;
            PlayerStatus.MonsterSawEntering = false;
            PlayerStatus.SawBrain = null;
        }
    }
}
