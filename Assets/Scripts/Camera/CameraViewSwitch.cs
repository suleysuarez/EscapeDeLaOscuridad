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
    private Renderer[] playerRenderers;

    private bool firstPerson;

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
        playerRenderers = player.GetComponentsInChildren<Renderer>();

        if (startInFirstPerson) Enter();
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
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
        if (focused && firstPerson)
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
        if (!firstPerson || (clickedSinceEnter && Cursor.lockState == CursorLockMode.Locked)) return;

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
        if (!firstPerson) return;

        Vector2 look = MouseDelta();
        yaw += look.x * mouseSensitivity;
        pitch -= look.y * mouseSensitivity;

        // Arrow keys also turn the camera, so it can always be controlled.
        if (Input.GetKey(KeyCode.LeftArrow)) yaw -= keyTurnSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.RightArrow)) yaw += keyTurnSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.UpArrow)) pitch -= keyTurnSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.DownArrow)) pitch += keyTurnSpeed * Time.deltaTime;
        pitch = Mathf.Clamp(pitch, -80f, 80f);

        // Runs after PlayerMovement.Update, so the player always faces where the camera looks.
        player.rotation = Quaternion.Euler(0f, yaw, 0f);
        transform.SetPositionAndRotation(
            player.position + Vector3.up * eyeHeight,
            Quaternion.Euler(pitch, yaw, 0f));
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

    // Hide the capsule so it does not block the view (the flashlight light is not a renderer).
    void SetPlayerVisible(bool visible)
    {
        foreach (Renderer r in playerRenderers)
        {
            if (r != null) r.enabled = visible;
        }
    }

    void OnDisable()
    {
        if (firstPerson) Exit();
    }
}
