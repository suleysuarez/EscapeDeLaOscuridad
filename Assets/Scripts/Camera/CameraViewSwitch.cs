using UnityEngine;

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
    public float fieldOfView = 75f;

    private Camera cam;
    private CameraFollow follow;
    private Transform player;
    private Renderer[] playerRenderers;

    private bool firstPerson;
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

        // In the Editor the Game view must have focus for the cursor to lock. A click gives it
        // back (also after pressing Escape, which frees the cursor on purpose).
        if (firstPerson && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
        {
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
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Tells the player what to do when the mouse is not captured yet.
    void OnGUI()
    {
        if (!firstPerson || Cursor.lockState == CursorLockMode.Locked) return;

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

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, -80f, 80f);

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
