using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Two camera views: the fixed isometric one and a first-person one. Adds itself to the Main Camera
// when Play starts (no scene change needed). V switches between them.
//   - Mouse: look around. The player turns with the camera, so the flashlight points where you look.
//   - WASD: move relative to where you look (PlayerMovement already works relative to the camera).
//   - V: switch camera. The isometric camera is restored exactly as it was.
// Set "Start In First Person" to false to start in the isometric view.
public class CameraViewSwitch : MonoBehaviour
{
    public bool startInFirstPerson = true;
    public KeyCode toggleKey = KeyCode.V;
    public float mouseSensitivity = 2f;
    public float eyeHeight = 0.7f;   // above the player's center (capsule is 2 tall, center at 1)
    public float fieldOfView = 62f;      // lower = things look bigger and closer
    public float keyTurnSpeed = 120f;    // degrees per second with the arrow keys (works without the mouse)

    private Camera cam;
    private CameraFollow follow;
    private Transform player;

    private bool firstPerson;
    private bool hiddenPeekActive;
    private bool followEnabledBeforePeek;
    private bool firstPersonBeforePeek;
    private Vector3 hiddenPeekPosition;
    private Quaternion rotationBeforePeek;

    // True while the first person view is active.
    public bool IsFirstPerson { get { return firstPerson; } }
    private bool clickedSinceEnter;
    private float yaw;
    private float pitch;

    // Isometric camera settings, saved to restore them.
    private bool savedOrthographic;
    private float savedFov;
    private float savedNear;
    private Quaternion savedRotation;

    public Vector2 GetLookAngles()
    {
        return new Vector2(yaw, pitch);
    }

    public void SetLookAngles(Vector2 angles)
    {
        yaw = angles.x;
        pitch = Mathf.Clamp(angles.y, -80f, 80f);
        if (firstPerson && player != null) player.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (firstPerson && player != null)
        {
            transform.SetPositionAndRotation(
                player.position + Vector3.up * eyeHeight,
                Quaternion.Euler(pitch, yaw, 0f));
        }
    }

    public void LookToward(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        pitch = 0f;
        if (player != null) player.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void BeginHiddenPeek(Vector3 cameraPosition, Vector3 lookDirection)
    {
        lookDirection.y = 0f;
        if (lookDirection.sqrMagnitude < 0.001f) lookDirection = Vector3.forward;
        lookDirection.Normalize();

        hiddenPeekPosition = cameraPosition;
        hiddenPeekActive = true;
        firstPersonBeforePeek = firstPerson;
        rotationBeforePeek = transform.rotation;
        followEnabledBeforePeek = follow != null && follow.enabled;
        if (follow != null) follow.enabled = false;
        yaw = Mathf.Atan2(lookDirection.x, lookDirection.z) * Mathf.Rad2Deg;
        pitch = 0f;
        transform.SetPositionAndRotation(hiddenPeekPosition, Quaternion.LookRotation(lookDirection, Vector3.up));
    }

    public void EndHiddenPeek()
    {
        if (!hiddenPeekActive) return;
        hiddenPeekActive = false;
        if (follow != null) follow.enabled = followEnabledBeforePeek;
        if (!firstPersonBeforePeek) transform.rotation = rotationBeforePeek;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        // Also after every later scene load (the level is reloaded when the player retries).
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AddToMainCamera();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AddToMainCamera();
    }

    static void AddToMainCamera()
    {
        Camera main = Camera.main;
        if (main != null && main.GetComponent<CameraViewSwitch>() == null)
        {
            main.gameObject.AddComponent<CameraViewSwitch>();
        }
    }

    void Start()
    {
        cam = GetComponent<Camera>();
        follow = GetComponent<CameraFollow>();

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null || cam == null)
        {
            enabled = false;
            return;
        }

        player = movement.transform;
        // No cacheamos los renderers: los buscamos dinámicamente en SetPlayerVisible para
        // asegurar que todas las partes del cuerpo (cabeza, torso, brazos, piernas) se
        // reactiven al salir de la primera persona, incluso si se añaden después de Start.
        if (startInFirstPerson) Enter();
    }

    void Update()
    {
        // While the pause menu is open the camera must not react to V, the mouse or the arrows.
        if (PauseMenu.IsOpen || Time.timeScale <= 0f) return;

        if (!hiddenPeekActive && Input.GetKeyDown(toggleKey))
        {
            if (firstPerson) Exit(); else Enter();
        }

        // In the Editor the Game view must have focus for the cursor to lock. Any click gives it
        // back, and also after pressing Escape (which frees the cursor on purpose).
        if (firstPerson && Input.GetMouseButtonDown(0))
        {
            clickedSinceEnter = true;
            LockCursor();
        }
    }

    // When the window gets the focus back (e.g. after clicking the Game view), lock again.
    void OnApplicationFocus(bool focused)
    {
        if (focused && firstPerson && !PauseMenu.IsOpen && Time.timeScale > 0f)
        {
            LockCursor();
        }
    }

    static void LockCursor()
    {
        // Going through "None" first makes the Editor engage the lock again.
        Cursor.lockState = CursorLockMode.None;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Mouse movement of this frame in pixels. The new Input System is used when there is a mouse
    // (the project has both input systems active), the classic one otherwise.
    static Vector2 MouseDelta()
    {
        if (Mouse.current != null)
        {
            return Mouse.current.delta.ReadValue() * 0.1f;
        }

        return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f * 0.1f;
    }

    // Tells the player what to do when the mouse is not captured yet.
    void OnGUI()
    {
        // Shown until the first click: the Editor only gives the mouse to the Game view after a click.
        if (PauseMenu.IsOpen || !firstPerson || (clickedSinceEnter && Cursor.lockState == CursorLockMode.Locked)) return;

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;

        GUI.Label(new Rect(0f, Screen.height * 0.45f, Screen.width, 40f),
                  "Haz clic en la pantalla para controlar la cámara con el ratón", style);
    }

    void LateUpdate()
    {
        if (PauseMenu.IsOpen || Time.timeScale <= 0f || (!firstPerson && !hiddenPeekActive)) return;

        Vector2 look = MouseDelta();
        yaw += look.x * mouseSensitivity;
        pitch -= look.y * mouseSensitivity;

        // Arrow keys also turn the camera, so it can always be controlled.
        if (Input.GetKey(KeyCode.LeftArrow)) yaw -= keyTurnSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.RightArrow)) yaw += keyTurnSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.UpArrow)) pitch -= keyTurnSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.DownArrow)) pitch += keyTurnSpeed * Time.deltaTime;
        pitch = Mathf.Clamp(pitch, -80f, 80f);

        if (hiddenPeekActive)
        {
            if (firstPerson && player != null) player.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(hiddenPeekPosition, Quaternion.Euler(pitch, yaw, 0f));
            return;
        }

        // Runs after PlayerMovement.Update, so the player always faces where the camera looks.
        player.rotation = Quaternion.Euler(0f, yaw, 0f);
        transform.SetPositionAndRotation(player.position + Vector3.up * eyeHeight, Quaternion.Euler(pitch, yaw, 0f));
    }

    void Enter()
    {
        savedOrthographic = cam.orthographic;
        savedFov = cam.fieldOfView;
        savedNear = cam.nearClipPlane;
        savedRotation = transform.rotation;

        if (follow != null) follow.enabled = false;

        cam.orthographic = false;
        cam.fieldOfView = fieldOfView;
        cam.nearClipPlane = 0.05f;

        yaw = player.eulerAngles.y;
        pitch = 0f;
        clickedSinceEnter = false;

        SetPlayerVisible(false);
        LockCursor();
        firstPerson = true;
    }

    void Exit()
    {
        EndHiddenPeek();
        firstPerson = false;

        cam.orthographic = savedOrthographic;
        cam.fieldOfView = savedFov;
        cam.nearClipPlane = savedNear;
        transform.rotation = savedRotation;

        // CameraFollow keeps its offset and puts the camera back on its next LateUpdate.
        if (follow != null) follow.enabled = true;

        SetPlayerVisible(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Called by the pause menu when play resumes in first person: the mouse is usable again
    // straight away, without showing the "click to look" hint another time.
    public void ResumeAfterPause()
    {
        if (!firstPerson) return;
        clickedSinceEnter = true;
        LockCursor();
    }

    // Hide/show the whole player body. Busca los renderers dinámicamente para no perderse
    // ninguna parte (cabeza, torso, brazos, piernas) ni fallar si el modelo cambia en runtime.
    void SetPlayerVisible(bool visible)
    {
        if (player == null) return;

        foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
        {
            if (r != null) r.enabled = visible;
        }
    }

    void OnDisable()
    {
        if (firstPerson) Exit();
    }
}
