using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// The emergency radio of the communications tower. It reuses the interaction system (E) and the item bar.
//   - Without 3 batteries: "Faltan baterías para activar la radio."
//   - With 3 batteries: one state-controlled story starts (static, warning, hide, search, clue),
//     the existing monsters investigate the tower through NavMesh, and the helicopter is called.
// It can only start this sequence once per level run.
[RequireComponent(typeof(Interactable))]
public class RadioStation : MonoBehaviour
{
    [Header("Batteries")]
    [Tooltip("Number of batteries the radio needs (3).")]
    public int requiredBatteries = 3;
    public string missingMessage = "Faltan baterías para activar la radio. Búscalas en el bosque.";
    public string discoveredMessage = "La radio está apagada: necesita tres baterías.";
    public string partialMessage = "Tienes {0} de 3 baterías. Falta(n) {1}.";
    public string installMessage = "Has instalado las tres baterías. Sintonizando...";
    public string alreadyOnMessage = "La radio ya está encendida.";
    public string transmissionMessage = "«No es el guardia forestal. Hay una criatura en el bosque. Te ha oído en la torre. Baja y escóndete.»";
    public string sentMessage = "¡La señal fue enviada! Dirígete al claro.";

    [Header("Radio story")]
    [Tooltip("Optional recorded voice. The project currently has no voice recording; subtitles still play without it.")]
    public AudioClip warningVoice;
    [Tooltip("Optional recorded follow-up voice. Assign a recording here when one exists.")]
    public AudioClip followUpVoice;
    [TextArea(2, 4)]
    public string followUpMessage = "«Si sigues vivo, busca el claro al este. Cuando escuches el helicóptero, cruza la niebla y no vuelvas a la torre.»";
    [Min(0f)] public float staticLeadIn = 2f;
    [Tooltip("Seconds the player gets to leave the tower before all monsters are alerted and the third monster wakes.")]
    [Min(1f)] public float descentGraceSeconds = 7f;
    [Min(1f)] public float warningSubtitleDuration = 7f;
    [Min(1f)] public float followUpSubtitleDuration = 6f;
    [Min(1f)] public float monsterArrivalRadius = 9f;
    [Min(5f)] public float monsterDepartureRadius = 24f;

    [Header("Effects")]
    [Tooltip("LED of the radio: it is red while off and green once the signal is sent.")]
    public Renderer ledRenderer;
    public Color ledOffColor = new Color(0.45f, 0.06f, 0.05f);
    public Color ledOnColor = new Color(0.15f, 1f, 0.35f);

    [Header("Level 2 wiring")]
    [Tooltip("Monster that is asleep until the radio sends the signal (it is activated here).")]
    public GameObject dormantMonster;
    public HelicopterSequence helicopter;

    private Interactable interactable;
    private AudioSource speaker;
    private Coroutine transmission;
    private bool sequenceStarted;
    private MonsterBrain radioHunter;
    private Vector3 towerSearchPosition;
    private bool hunterReachedTower;
    private bool followUpStarted;
    private string activeSubtitle;
    private float subtitleUntil;
    private GUIStyle subtitleStyle;
    private float descentEndsAt;

    public float DescentSecondsRemaining
    {
        get
        {
            return Level2Progress.RadioStory == Level2Progress.RadioStoryState.Static
                ? Mathf.Max(0f, descentEndsAt - Time.time)
                : 0f;
        }
    }

    void Start()
    {
        BuildVisibleRadioFace();
        interactable = GetComponent<Interactable>();
        if (interactable != null)
        {
            interactable.promptText = "Prender la radio";
            interactable.onInteract.AddListener(Use);
        }
        else Debug.LogWarning("RadioStation: the object needs an Interactable.", this);

        // Keep the original solid collider on the radio. A separate trigger gives the
        // player a generous interaction area without changing the radio's physics shape.
        Transform range = transform.Find("RadioInteractionRange");
        if (range == null)
        {
            GameObject volume = new GameObject("RadioInteractionRange");
            range = volume.transform;
            range.SetParent(transform, false);
            Vector3 scale = transform.lossyScale;
            range.localScale = new Vector3(
                1f / Mathf.Max(0.001f, scale.x),
                1f / Mathf.Max(0.001f, scale.y),
                1f / Mathf.Max(0.001f, scale.z));
        }

        BoxCollider interactionVolume = range.GetComponent<BoxCollider>();
        if (interactionVolume == null) interactionVolume = range.gameObject.AddComponent<BoxCollider>();
        interactionVolume.isTrigger = true;
        interactionVolume.center = new Vector3(0f, 1f, 0f);
        interactionVolume.size = new Vector3(2.2f, 2.4f, 2.2f);

        speaker = GetComponent<AudioSource>();
        if (speaker == null) speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 1f;
        speaker.minDistance = 2f;
        speaker.maxDistance = 25f;
        speaker.rolloffMode = AudioRolloffMode.Logarithmic;

        UpdateLed();
    }

    void Update()
    {
        if (followUpStarted || (Level2Progress.RadioStory != Level2Progress.RadioStoryState.HideFromCreature &&
                                Level2Progress.RadioStory != Level2Progress.RadioStoryState.SearchingTower)) return;
        if (radioHunter == null) return;

        float distance = FlatDistance(radioHunter.transform.position, towerSearchPosition);
        if (distance <= monsterArrivalRadius)
        {
            hunterReachedTower = true;
            if (PlayerStatus.IsHidden) Level2Progress.RadioStory = Level2Progress.RadioStoryState.SearchingTower;
        }
        else if (radioHunter.State == MonsterBrain.MonsterState.Search && distance <= monsterDepartureRadius)
        {
            // The radio-specific investigation changes to Search only after the monster
            // has walked to the tower and looked around there.
            hunterReachedTower = true;
        }

        if (!PlayerStatus.IsHidden || !hunterReachedTower || distance < monsterDepartureRadius) return;
        if (radioHunter.State != MonsterBrain.MonsterState.Search && radioHunter.State != MonsterBrain.MonsterState.Patrol) return;

        followUpStarted = true;
        transmission = StartCoroutine(PlayFollowUp());
    }

    // The scene's original radio reads as a plain box from the play camera. Add a modeled face
    // to both sides at runtime so it remains legible regardless of which way the table faces.
    void BuildVisibleRadioFace()
    {
        if (transform.Find("RadioVisualUpgrade") != null) return;

        Transform root = new GameObject("RadioVisualUpgrade").transform;
        root.SetParent(transform, false);
        Material body = MakeVisualMaterial("Radio worn enamel", new Color(0.12f, 0.16f, 0.15f), 0.55f);
        Material metal = MakeVisualMaterial("Radio aged metal", new Color(0.42f, 0.38f, 0.29f), 0.78f);
        Material screen = MakeVisualMaterial("Radio dim display", new Color(0.36f, 0.28f, 0.12f), 0.35f);
        Material dark = MakeVisualMaterial("Radio grille", new Color(0.035f, 0.04f, 0.035f), 0.7f);

        for (int side = -1; side <= 1; side += 2)
        {
            float z = side * 0.53f;
            MakePart(root, "Faceplate" + side, new Vector3(0f, 0.04f, z), new Vector3(0.82f, 0.68f, 0.045f), metal);
            MakePart(root, "Display" + side, new Vector3(0.18f, 0.20f, z + side * 0.03f), new Vector3(0.40f, 0.22f, 0.035f), screen);
            MakePart(root, "Speaker" + side, new Vector3(-0.23f, 0.02f, z + side * 0.03f), new Vector3(0.22f, 0.45f, 0.035f), dark);
            for (int i = 0; i < 5; i++)
                MakePart(root, "Grille" + side + "_" + i, new Vector3(-0.23f, -0.15f + i * 0.075f, z + side * 0.055f), new Vector3(0.17f, 0.018f, 0.018f), metal);
            for (int i = 0; i < 2; i++)
            {
                GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                knob.name = "TuningKnob" + side + "_" + i;
                knob.transform.SetParent(root, false);
                knob.transform.localPosition = new Vector3(0.12f + i * 0.23f, -0.20f, z + side * 0.06f);
                knob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                knob.transform.localScale = new Vector3(0.085f, 0.035f, 0.085f);
                Collider c = knob.GetComponent<Collider>();
                if (c != null) Destroy(c);
                Renderer r = knob.GetComponent<Renderer>();
                r.sharedMaterial = metal;
            }
        }

        MakePart(root, "CarryHandle", new Vector3(0f, 0.58f, 0f), new Vector3(0.52f, 0.07f, 0.07f), metal);
        MakePart(root, "HandleLegL", new Vector3(-0.22f, 0.48f, 0f), new Vector3(0.06f, 0.18f, 0.07f), metal);
        MakePart(root, "HandleLegR", new Vector3(0.22f, 0.48f, 0f), new Vector3(0.06f, 0.18f, 0.07f), metal);
    }

    static Material MakeVisualMaterial(string name, Color color, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    static void MakePart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
    }

    public void Use()
    {
        if (sequenceStarted || Level2Progress.SignalSent || Level2Progress.RadioStory != Level2Progress.RadioStoryState.NotStarted)
        {
            PlayerInteractor.ShowMessage(alreadyOnMessage, 2.5f);
            return;
        }

        int have = Level2Progress.BatteriesCollected;

        if (have < requiredBatteries)
        {
            if (!Level2Progress.RadioDiscovered)
            {
                Level2Progress.RadioDiscovered = true;
                PlayerInteractor.ShowMessage(discoveredMessage + " " + missingMessage, 4f);
            }
            else
            {
                int missing = requiredBatteries - have;
                PlayerInteractor.ShowMessage(string.Format(partialMessage, have, missing), 3f);
            }

            if (speaker != null)
            {
                speaker.pitch = 1f;
                speaker.PlayOneShot(ProceduralSounds.RadioStatic(), 0.35f * AudioSettingsController.SfxScale);
            }

            return;
        }

        // The three batteries go into the radio: they are used up.
        sequenceStarted = true;
        Level2Progress.BatteriesCollected = 0;
        Level2Progress.RadioDiscovered = true;
        PlayerInteractor.ShowMessage(installMessage, 2.5f);

        if (transmission != null) StopCoroutine(transmission);
        transmission = StartCoroutine(SendSignal());
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void StartHiddenSequenceTest()
    {
        if (!PlayerStatus.IsHidden)
        {
            PlayerInteractor.ShowMessage("Escóndete en el arbusto antes de iniciar esta prueba.", 3f);
            return;
        }

        if (sequenceStarted || Level2Progress.RadioStory != Level2Progress.RadioStoryState.NotStarted)
        {
            PlayerInteractor.ShowMessage("[PRUEBA] La secuencia de radio ya comenzó.", 2.5f);
            return;
        }

        // Use the same radio event and state machine as normal play, with test batteries
        // so the hiding, monster, transmissions, clearing and helicopter can be checked quickly.
        Level2Progress.BatteriesCollected = requiredBatteries;
        PlayerInteractor.ShowMessage("[PRUEBA] Iniciando la secuencia completa de la radio.", 3f);
        Use();
    }
#endif

    IEnumerator SendSignal()
    {
        Level2Progress.RadioStory = Level2Progress.RadioStoryState.Static;
        towerSearchPosition = FindTowerSearchPosition();

        if (speaker != null)
        {
            speaker.pitch = 1f;
            speaker.PlayOneShot(ProceduralSounds.RadioStatic(), 0.5f * AudioSettingsController.SfxScale);
        }

        // The rescue helicopter starts approaching as soon as the radio call begins,
        // so the clearing and rescue are visible during the player's descent window.
        if (helicopter != null) helicopter.BeginSequence();

        // Give the player time to get down from the tower. The radio keeps crackling,
        // but no monster is alerted and the dormant third monster remains asleep yet.
        float grace = Mathf.Max(descentGraceSeconds, staticLeadIn);
        descentEndsAt = Time.time + grace;
        while (Time.time < descentEndsAt) yield return null;

        // The third monster needs one frame after activation to bind its existing
        // NavMeshAgent and brain before it receives the radio investigation.
        WakeDormantMonster();
        yield return null;
        AlertEveryMonster();
        NoiseSystem.Make(towerSearchPosition, 1f, 120f);
        DirectMonstersToRadio();

        Level2Progress.RadioStory = Level2Progress.RadioStoryState.WarningTransmission;
        PlayVoice(warningVoice);
        ShowSubtitle(transmissionMessage, warningVoice, warningSubtitleDuration);
        float warningWait = warningVoice != null ? Mathf.Max(warningSubtitleDuration, warningVoice.length) : warningSubtitleDuration;
        yield return new WaitForSeconds(warningWait);
        ClearSubtitle();

        // From here on the radio only answers that it is already on.
        Level2Progress.SignalSent = true;
        UpdateLed();
        Level2Progress.RadioStory = Level2Progress.RadioStoryState.HideFromCreature;
        PlayerInteractor.ShowMessage("Escóndete antes de que te encuentre.", 4f);

        transmission = null;
    }

    IEnumerator PlayFollowUp()
    {
        Level2Progress.RadioStory = Level2Progress.RadioStoryState.FollowUpTransmission;
        PlayVoice(followUpVoice);
        ShowSubtitle(followUpMessage, followUpVoice, followUpSubtitleDuration);
        float wait = followUpVoice != null ? Mathf.Max(followUpSubtitleDuration, followUpVoice.length) : followUpSubtitleDuration;
        yield return new WaitForSeconds(wait);
        ClearSubtitle();
        Level2Progress.RadioStory = Level2Progress.RadioStoryState.Complete;
        if (!Level2Progress.Rescued) PlayerInteractor.ShowMessage(sentMessage, 5f);
        transmission = null;
    }

    void DirectMonstersToRadio()
    {
        MonsterBrain[] brains = FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        float closest = float.MaxValue;
        foreach (MonsterBrain brain in brains)
        {
            if (brain == null) continue;
            if (!brain.InvestigateRadioNoise(towerSearchPosition, 1f)) continue;
            float distance = FlatDistance(brain.transform.position, towerSearchPosition);
            if (distance < closest)
            {
                closest = distance;
                radioHunter = brain;
            }
        }

        if (radioHunter == null)
            Debug.LogWarning("RadioStation: no active MonsterBrain can respond to the radio.", this);
    }

    Vector3 FindTowerSearchPosition()
    {
        GameObject ladder = GameObject.Find("Forest/ClimbLinks/TowerLadder");
        Transform start = ladder != null ? ladder.transform.Find("Start") : null;
        if (start != null) return start.position;

        GameObject tower = GameObject.Find("Forest/Tower");
        Vector3 origin = tower != null ? tower.transform.position : transform.position;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(origin, out hit, 30f, NavMesh.AllAreas)) return hit.position;

        Debug.LogWarning("RadioStation: no se encontró el acceso de navegación de la torre; se usará la posición de la torre.", this);
        return origin;
    }

    void PlayVoice(AudioClip clip)
    {
        if (speaker == null || clip == null) return;
        speaker.pitch = 1f;
        speaker.PlayOneShot(clip, AudioSettingsController.SfxScale);
    }

    void ShowSubtitle(string text, AudioClip voice, float fallbackDuration)
    {
        activeSubtitle = text;
        subtitleUntil = Time.time + (voice != null ? Mathf.Max(fallbackDuration, voice.length) : fallbackDuration);
    }

    void ClearSubtitle()
    {
        activeSubtitle = null;
        subtitleUntil = 0f;
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(activeSubtitle) || Time.time > subtitleUntil || PauseMenu.IsOpen || CaptureSequence.InProgress) return;
        int previousDepth = GUI.depth;
        GUI.depth = -40; // Keep radio subtitles legible above the foliage hiding overlay.
        if (subtitleStyle == null)
        {
            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                fontSize = Mathf.Max(16, Mathf.RoundToInt(Screen.height / 42f))
            };
            subtitleStyle.normal.textColor = new Color(1f, 0.94f, 0.78f, 1f);
        }

        Rect box = new Rect(Screen.width * 0.12f, Screen.height * 0.77f, Screen.width * 0.76f, Screen.height * 0.16f);
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Box(box, GUIContent.none);
        GUI.color = Color.white;
        GUI.Label(new Rect(box.x + 18f, box.y + 8f, box.width - 36f, box.height - 16f), activeSubtitle, subtitleStyle);
        GUI.depth = previousDepth;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void WakeDormantMonster()
    {
        if (dormantMonster == null) return;

        bool wasActive = dormantMonster.activeSelf;
        dormantMonster.SetActive(true);

        if (wasActive) return;

        MonsterBrain brain = dormantMonster.GetComponent<MonsterBrain>();
        if (brain != null)
        {
            brain.initialGracePeriod = 0f;
            brain.showDebug = false;
        }

        if (dormantMonster.GetComponent<MonsterAudio>() == null) dormantMonster.AddComponent<MonsterAudio>();

        ProceduralSounds.PlayAt(ProceduralSounds.Growl(), dormantMonster.transform.position, 0.9f, 60f);
    }

    // The radio call is loud: after it the active monsters move faster and search harder.
    void AlertEveryMonster()
    {
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (brain == null) continue;
            brain.SetAlert(true);
        }
    }

    void UpdateLed()
    {
        if (ledRenderer == null) return;

        Material material = ledRenderer.material; // own copy: only this LED changes
        material.EnableKeyword("_EMISSION");
        material.SetColor("_BaseColor", Level2Progress.SignalSent ? ledOnColor : ledOffColor);
        material.SetColor("_EmissionColor", Level2Progress.SignalSent ? ledOnColor * 2.5f : ledOffColor * 0.4f);
    }
}
