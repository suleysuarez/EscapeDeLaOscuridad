using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// The rescue at the end of the second level.
// It is placed on the evacuation zone (a trigger in the clearing) and is wired to the helicopter.
//   1. The radio calls BeginSequence(): the helicopter appears far away, its lights come on and its
//      rotor starts turning.
//   2. It flies to the landing point (a straight, programmed move: no flight physics).
//   3. Once it has landed, the player can reach it: entering the zone ends the level.
//   4. The monsters give up and the final screen appears.
// Everything uses the scaled time, so pausing with Escape also pauses the flight.
public class HelicopterSequence : MonoBehaviour
{
    [Header("Flight")]
    public Transform helicopter;
    [Tooltip("Where the helicopter appears when the radio sends the signal.")]
    public Transform startPoint;
    [Tooltip("Where it lands (above the evacuation zone).")]
    public Transform landingPoint;
    public float flySpeed = 7f;
    public float landingHeight = 3.2f;

    [Header("Parts (animated by code)")]
    public Transform mainRotor;
    public Transform tailRotor;
    public float rotorSpeed = 1400f;
    public GameObject spotlight;
    public GameObject navigationLights;
    public GameObject[] extraLights;

    [Header("Final screen")]
    public string title = "¡HAS SOBREVIVIDO!";
    [Tooltip("The final text, one line per paragraph.")]
    public string[] lines = { "La noche terminó.", "Has logrado escapar." };
    public string menuHint = "Pulsa R para volver al menú principal";

    private enum Phase { Waiting, Incoming, Landed, Victory }

    private Phase phase = Phase.Waiting;
    private Transform player;
    private AudioSource rotorSound;
    private float fade;
    private float victoryTime;
    private GUIStyle titleStyle, lineStyle;

    public bool SequenceStarted { get { return phase != Phase.Waiting; } }

    void Start()
    {
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;

        if (helicopter != null)
        {
            helicopter.gameObject.SetActive(false);
            rotorSound = helicopter.GetComponent<AudioSource>();
            if (rotorSound == null) rotorSound = helicopter.gameObject.AddComponent<AudioSource>();
            rotorSound.clip = ProceduralSounds.Helicopter();
            rotorSound.loop = true;
            rotorSound.spatialBlend = 1f;
            rotorSound.minDistance = 12f;
            rotorSound.maxDistance = 90f;
            rotorSound.rolloffMode = AudioRolloffMode.Logarithmic;
            rotorSound.volume = 0f;
        }

        SetLights(false);
    }

    // Called by the RadioStation when the rescue signal is sent.
    public void BeginSequence()
    {
        if (phase != Phase.Waiting || helicopter == null) return;

        phase = Phase.Incoming;

        Vector3 from = startPoint != null ? startPoint.position : helicopter.position + new Vector3(60f, 25f, 60f);
        helicopter.position = from;
        if (startPoint != null) helicopter.rotation = startPoint.rotation;
        helicopter.gameObject.SetActive(true);

        SetLights(true);
        if (spotlight != null) spotlight.SetActive(false); // it comes on when it is close

        if (rotorSound != null)
        {
            rotorSound.Play();
            rotorSound.volume = 0.15f;
        }
    }

    void Update()
    {
        if (phase == Phase.Waiting) return;

        SpinRotors();

        if (phase == Phase.Incoming) Fly();
        else if (phase == Phase.Landed) HoverInPlace();

        if (phase == Phase.Victory)
        {
            victoryTime += Time.unscaledDeltaTime;
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime * 0.8f);

            if (Input.GetKeyDown(KeyCode.R))
            {
                Time.timeScale = 1f;
                int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity");
                if (index >= 0) SceneManager.LoadScene(index);
                else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }
    }

    void Fly()
    {
        if (landingPoint == null || helicopter == null) return;

        Vector3 target = landingPoint.position + Vector3.up * landingHeight;
        helicopter.position = Vector3.MoveTowards(helicopter.position, target, flySpeed * Time.deltaTime);

        // It turns smoothly towards the landing point while it flies.
        Vector3 flat = target - helicopter.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(flat);
            helicopter.rotation = Quaternion.Slerp(helicopter.rotation, look, 2f * Time.deltaTime);
        }

        // The sound grows as it gets closer, and the spotlight comes on for the last stretch.
        float distance = Vector3.Distance(helicopter.position, target);
        if (rotorSound != null) rotorSound.volume = Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(distance / 80f));
        if (spotlight != null && distance < 45f) spotlight.SetActive(true);

        if (distance < 0.6f) Land();
    }

    void Land()
    {
        phase = Phase.Landed;
        if (landingPoint != null)
        {
            helicopter.position = landingPoint.position + Vector3.up * landingHeight;
            helicopter.rotation = landingPoint.rotation;
        }
        HoverInPlace();

        // If the player is already waiting in the zone, no new OnTriggerEnter happens:
        // check it here so the level can always finish.
        TryWinIfInside();
    }

    void TryWinIfInside()
    {
        if (Level2Progress.Rescued) return;

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) return;

        SphereCollider zone = GetComponent<SphereCollider>();
        float radius = zone != null ? zone.radius * Mathf.Max(zone.transform.lossyScale.x, 0.01f) : 6f;
        Vector3 centre = transform.position + (zone != null ? zone.transform.TransformVector(zone.center) : Vector3.zero);

        if ((movement.transform.position - centre).magnitude <= radius) Win(movement);
    }

    // A small vertical bob so the landed helicopter is not dead still.
    void HoverInPlace()
    {
        if (helicopter == null) return;

        Vector3 basePosition = landingPoint != null
            ? landingPoint.position + Vector3.up * landingHeight
            : helicopter.position;

        helicopter.position = basePosition + Vector3.up * (Mathf.Sin(Time.time * 1.6f) * 0.12f);
    }

    void SpinRotors()
    {
        if (mainRotor != null) mainRotor.Rotate(0f, rotorSpeed * Time.deltaTime, 0f, Space.Self);
        if (tailRotor != null) tailRotor.Rotate(rotorSpeed * 1.3f * Time.deltaTime, 0f, 0f, Space.Self);
    }

    void OnTriggerEnter(Collider other)
    {
        if (phase != Phase.Landed || Level2Progress.Rescued) return;

        PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
        if (movement == null) return;

        Win(movement);
    }

    void Win(PlayerMovement movement)
    {
        phase = Phase.Victory;
        victoryTime = 0f;
        Level2Progress.Rescued = true;

        // The player stops controlling himself and the monsters give up.
        Behaviour[] playerComponents =
        {
            movement,
            movement.GetComponent<PlayerRun>(),
            movement.GetComponent<PlayerNoise>(),
            movement.GetComponent<PlayerFootsteps>(),
            movement.GetComponent<PlayerInteractor>(),
            movement.GetComponent<PlayerItems>(),
            movement.GetComponent<PlayerCrouch>(),
            movement.GetComponentInChildren<FlashlightController>(true)
        };
        foreach (Behaviour component in playerComponents) if (component != null) component.enabled = false;

        CameraViewSwitch view = FindFirstObjectByType<CameraViewSwitch>();
        if (view != null) view.enabled = false;

        ScareDirector scares = FindFirstObjectByType<ScareDirector>();
        if (scares != null) scares.enabled = false;

        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            brain.enabled = false;
            brain.showDebug = false;

            MonsterSenses senses = brain.GetComponent<MonsterSenses>();
            if (senses != null) senses.enabled = false;

            MonsterNavigation navigation = brain.GetComponent<MonsterNavigation>();
            if (navigation != null) navigation.enabled = false;

            NavMeshAgent agent = brain.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
        }

        if (rotorSound != null) rotorSound.volume = 1f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void SetLights(bool on)
    {
        if (navigationLights != null) navigationLights.SetActive(on);
        if (extraLights != null)
        {
            foreach (GameObject light in extraLights) if (light != null) light.SetActive(on);
        }
    }

    void OnGUI()
    {
        if (phase != Phase.Victory) return;
        if (Event.current.type != EventType.Repaint) return;

        float w = Screen.width, h = Screen.height;
        Color previous = GUI.color;

        // The picture fades to black, and then the message appears.
        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(fade));
        GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
        GUI.color = previous;

        if (fade < 0.85f) return;

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(34, Screen.height / 12),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.94f, 0.9f, 0.82f) }
            };

            lineStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(16, Screen.height / 34),
                normal = { textColor = new Color(0.82f, 0.79f, 0.73f) }
            };
        }

        float y = h * 0.36f;
        GUI.Label(new Rect(0f, y, w, h * 0.12f), title, titleStyle);

        for (int i = 0; i < lines.Length; i++)
        {
            GUI.Label(new Rect(0f, y + h * 0.10f + i * h * 0.05f, w, h * 0.05f), lines[i], lineStyle);
        }

        if (fade >= 1f)
        {
            GUI.Label(new Rect(0f, h * 0.8f, w, h * 0.06f), menuHint, lineStyle);
        }
    }
}
