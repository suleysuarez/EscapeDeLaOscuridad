using UnityEngine;

// The discreet objective of the second level, at the top centre of the screen.
// It only reads Level2Progress, so any script can change the objective by changing that state.
// It stays hidden during the pause menu, the capture screen and the final screen.
public class Level2Objectives : MonoBehaviour
{
    public string objective1 = "Encuentra las tres baterías para activar la radio.";
    public string objective2 = "Encuentra las tres baterías.";
    public string objective3 = "Localiza la torre de comunicaciones.";
    public string objective4 = "Sube a la torre y activa la radio.";
    public string objectiveRadioTransmission = "Escucha la transmisión de la radio.";
    public string objectiveHideFromCreature = "Escóndete antes de que te encuentre.";
    public string objectiveFollowUp = "Escucha la segunda transmisión.";
    public string objective5 = "¡La señal fue enviada! Dirígete al claro.";
    public string objective6 = "Sobrevive hasta que llegue el helicóptero.";
    public string objective7 = "Escapa.";

    [Tooltip("Seconds the helicopter needs to reach the clearing: after that the objective changes.")]
    public float helicopterArrivalTime = 14f;

    private GUIStyle style;
    private GUIStyle waypointStyle;
    private HelicopterSequence helicopter;
    private RadioStation radio;
    private float signalTime = -1f;

    void Awake()
    {
        helicopter = FindFirstObjectByType<HelicopterSequence>();
        radio = FindFirstObjectByType<RadioStation>();
    }

    void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!PauseMenu.IsOpen && Time.timeScale > 0f && Input.GetKeyDown(KeyCode.F7))
            GrantTestBatteries();
#endif

        if (Level2Progress.SignalSent && signalTime < 0f) signalTime = Time.time;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void GrantTestBatteries()
    {
        if (Level2Progress.RadioStory != Level2Progress.RadioStoryState.NotStarted)
        {
            PlayerInteractor.ShowMessage("[PRUEBA] La secuencia de la radio ya comenzó.", 2.5f);
            return;
        }

        int before = Level2Progress.BatteriesCollected;
        Level2Pickup[] pickups = FindObjectsByType<Level2Pickup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Level2Pickup pickup in pickups)
        {
            if (pickup != null && pickup.isRadioBattery && pickup.gameObject.activeInHierarchy &&
                Level2Progress.BatteriesCollected < 3)
            {
                // Reuse the real pickup method so the inventory, counter and object state
                // match collecting the batteries in the level.
                pickup.PickUp();
            }
        }

        if (Level2Progress.BatteriesCollected > before)
            PlayerInteractor.ShowMessage("[PRUEBA] Baterías: " + Level2Progress.BatteriesCollected + "/3", 2.5f);
        else
            PlayerInteractor.ShowMessage("[PRUEBA] No quedan baterías recogibles en la escena.", 2.5f);
    }
#endif

    // GUI.skin solo está disponible dentro de OnGUI, así que el estilo se crea la primera vez
    // que se dibuja, nunca en Start.
    void EnsureStyle()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperCenter,
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            style.normal.textColor = new Color(0.9f, 0.87f, 0.8f);
        }
    }

    string CurrentObjective()
    {
        if (Level2Progress.Rescued) return objective7;

        switch (Level2Progress.RadioStory)
        {
            case Level2Progress.RadioStoryState.Static:
                int remaining = radio != null ? Mathf.CeilToInt(radio.DescentSecondsRemaining) : 7;
                return "Baja de la torre: " + remaining + " s antes de que los monstruos ataquen.";
            case Level2Progress.RadioStoryState.WarningTransmission:
                return objectiveRadioTransmission;
            case Level2Progress.RadioStoryState.HideFromCreature:
            case Level2Progress.RadioStoryState.SearchingTower:
                return objectiveHideFromCreature;
            case Level2Progress.RadioStoryState.FollowUpTransmission:
                return objectiveFollowUp;
        }

        if (Level2Progress.SignalSent)
        {
            bool arrived = signalTime >= 0f && Time.time - signalTime >= helicopterArrivalTime;
            return arrived ? objective6 : objective5;
        }

        int batteries = Level2Progress.BatteriesCollected;

        if (batteries >= 3) return objective4;
        if (batteries > 0) return objective2;

        return Level2Progress.RadioDiscovered ? objective3 : objective1;
    }

    void OnGUI()
    {
        if (PauseMenu.IsOpen || CaptureSequence.InProgress || Level2Progress.Rescued) return;
        int previousDepth = GUI.depth;
        GUI.depth = -25; // Keep the countdown and objective visible through the hiding foliage.
        EnsureStyle();
        if (style == null)
        {
            GUI.depth = previousDepth;
            return;
        }

        float w = Screen.width;
        Rect rect = new Rect(w * 0.2f, Screen.height * 0.035f, w * 0.6f, 30f);

        // Dark copy behind the text so it stays readable over the trees.
        Color previous = GUI.color;
        GUI.color = Color.black;
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), CurrentObjective(), style);
        GUI.color = previous;
        GUI.Label(rect, CurrentObjective(), style);

        // Battery counter: BATERÍAS: X/3
        int batteries = Level2Progress.BatteriesCollected;
        string batteryText = "BATERÍAS: " + batteries + "/3";
        Rect batteryRect = new Rect(w * 0.02f, Screen.height * 0.085f, 220f, 28f);

        GUI.color = Color.black;
        GUI.Label(new Rect(batteryRect.x + 1f, batteryRect.y + 1f, batteryRect.width, batteryRect.height), batteryText, style);
        GUI.color = previous;
        GUI.Label(batteryRect, batteryText, style);

        DrawClearingWaypoint();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GUIStyle testHint = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.LowerRight,
            fontSize = 12,
            fontStyle = FontStyle.Normal
        };
        testHint.normal.textColor = new Color(0.72f, 0.76f, 0.68f, 0.8f);
        GUI.Label(new Rect(w * 0.70f, Screen.height * 0.93f, w * 0.28f, 24f), "F7: recoger baterías (prueba)", testHint);
#endif
        GUI.depth = previousDepth;
    }

    void DrawClearingWaypoint()
    {
        if (Level2Progress.RadioStory == Level2Progress.RadioStoryState.NotStarted ||
            Level2Progress.Rescued || helicopter == null || helicopter.landingPoint == null) return;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        Vector3 toClear = helicopter.landingPoint.position - player.transform.position;
        toClear.y = 0f;
        float distance = toClear.magnitude;
        string arrow = "↑";
        Camera view = Camera.main;
        if (view != null && toClear.sqrMagnitude > 0.01f)
        {
            Vector3 forward = view.transform.forward;
            Vector3 right = view.transform.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();
            float horizontal = Vector3.Dot(toClear.normalized, right);
            float vertical = Vector3.Dot(toClear.normalized, forward);
            arrow = Mathf.Abs(horizontal) > Mathf.Abs(vertical)
                ? (horizontal > 0f ? "→" : "←")
                : (vertical > 0f ? "↑" : "↓");
        }

        if (waypointStyle == null)
        {
            waypointStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(13, Screen.height / 55),
                fontStyle = FontStyle.Bold
            };
            waypointStyle.normal.textColor = new Color(0.93f, 0.9f, 0.72f, 1f);
        }

        int previousDepth = GUI.depth;
        GUI.depth = -30; // Keep the clearing direction visible while the player is hidden.
        Rect rect = new Rect(Screen.width * 0.66f, Screen.height * 0.085f, Screen.width * 0.32f, 38f);
        GUI.Box(rect, arrow + "  CLARO DE EVACUACIÓN  " + Mathf.RoundToInt(distance) + " m", waypointStyle);
        GUI.depth = previousDepth;
    }
}
