using UnityEngine;

// The sounds of the monster, in 3D (they come from where it is and get quieter with distance):
//   - heavy steps, faster when it runs (it never sounds the same twice),
//   - slow raspy breathing that you hear when it is near, stronger when it is hunting you,
//   - growls: a loud one when it starts to chase you, a short grunt when it hears something, and now and
//     then a distant one while it patrols.
// Walls muffle it: when something solid is between it and the listener the sound loses its high tones
// and gets quieter, so you can hear it "behind the wall" without knowing exactly where.
// All sounds are made by code (ProceduralSounds). Volumes are moderate; masterVolume scales them all.
[RequireComponent(typeof(MonsterBrain))]
[RequireComponent(typeof(MonsterNavigation))]
public class MonsterAudio : MonoBehaviour
{
    [Range(0f, 1f)] public float masterVolume = 0.8f;
    public float maxDistance = 45f;

    [Header("Growls")]
    public Vector2 idleGrowlInterval = new Vector2(24f, 50f);

    private MonsterBrain brain;
    private MonsterNavigation nav;
    private Transform listener;

    private AudioSource stepsSource;
    private AudioSource breathSource;
    private AudioSource voiceSource;
    private AudioLowPassFilter lowpass;

    private float stepTimer;
    private float growlTimer;
    private float occlusionTimer;
    private bool occluded;

    void Start()
    {
        brain = GetComponent<MonsterBrain>();
        nav = GetComponent<MonsterNavigation>();

        // One child with the three sources and the low-pass filter (the filter affects the whole object).
        GameObject audio = new GameObject("Audio");
        audio.transform.SetParent(transform, false);
        audio.transform.localPosition = Vector3.up * 2f;

        stepsSource = MakeSource(audio, 1f);

        breathSource = MakeSource(audio, 0f);
        breathSource.clip = ProceduralSounds.Breath();
        breathSource.loop = true;
        breathSource.Play();

        voiceSource = MakeSource(audio, 1f);

        // The filter needs an AudioSource on the same object, so it is added AFTER the sources.
        lowpass = audio.AddComponent<AudioLowPassFilter>();
        if (lowpass != null) lowpass.cutoffFrequency = 22000f;

        growlTimer = Random.Range(idleGrowlInterval.x, idleGrowlInterval.y);
        brain.StateChanged += OnStateChanged;
    }

    void OnDestroy()
    {
        if (brain != null) brain.StateChanged -= OnStateChanged;
    }

    AudioSource MakeSource(GameObject host, float volume)
    {
        AudioSource s = host.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = 6f;
        s.maxDistance = maxDistance;
        s.volume = volume;
        return s;
    }

    // ---------- Reactions to what the brain does ----------

    void OnStateChanged(MonsterBrain source, MonsterBrain.MonsterState previous, MonsterBrain.MonsterState next)
    {
        if (voiceSource == null) return;

        switch (next)
        {
            case MonsterBrain.MonsterState.Chase:
                // It has found you: a loud, low growl.
                Say(1.0f, 0.88f);
                break;

            case MonsterBrain.MonsterState.Investigate:
                // It heard something: a short grunt.
                Say(0.45f, 1.3f);
                break;

            case MonsterBrain.MonsterState.Search:
                // It lost you: an angry breath out.
                if (previous == MonsterBrain.MonsterState.Chase) Say(0.5f, 1.1f);
                break;
        }
    }

    void Say(float volume, float pitch)
    {
        voiceSource.pitch = pitch;
        voiceSource.PlayOneShot(ProceduralSounds.Growl(), volume * masterVolume);
    }

    // ---------- Every frame ----------

    void Update()
    {
        if (CaptureSequence.InProgress)
        {
            breathSource.volume = 0f; // the scare camera has its own sound
            return;
        }

        if (listener == null)
        {
            // The ears are at the player (see ListenerRig).
            PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null) listener = pm.transform;
            else return;
        }

        UpdateOcclusion();
        UpdateSteps();
        UpdateBreath();
        UpdateIdleGrowl();
    }

    // Is something solid between the monster and the listener? Then the sound is muffled.
    void UpdateOcclusion()
    {
        occlusionTimer -= Time.deltaTime;
        if (occlusionTimer <= 0f)
        {
            occlusionTimer = 0.2f;

            Vector3 from = listener.position + Vector3.up * 1.5f;
            Vector3 to = transform.position + Vector3.up * 2.5f;
            RaycastHit hit;

            occluded = Physics.Linecast(from, to, out hit, ~0, QueryTriggerInteraction.Ignore)
                       && hit.collider.GetComponentInParent<MonsterBrain>() == null
                       && hit.collider.GetComponentInParent<PlayerMovement>() == null;
        }

        if (lowpass == null) return; // (the muffling is only a detail: everything else still works)

        float target = occluded ? 850f : 22000f;
        lowpass.cutoffFrequency = Mathf.Lerp(lowpass.cutoffFrequency, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    void UpdateSteps()
    {
        float speed = nav.Speed;

        if (speed < 0.3f)
        {
            stepTimer = 0.1f; // the next step sounds right away when it starts to move
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer > 0f) return;

        float run = Mathf.InverseLerp(nav.walkSpeed, nav.runSpeed, speed);
        stepsSource.pitch = Random.Range(0.9f, 1.1f);
        stepsSource.PlayOneShot(ProceduralSounds.Footstep(Random.Range(0, 3)),
                                Mathf.Lerp(0.8f, 1f, run) * masterVolume * (occluded ? 0.65f : 1f));

        stepTimer = Mathf.Lerp(0.85f, 0.36f, run);
    }

    void UpdateBreath()
    {
        float level;
        switch (brain.State)
        {
            case MonsterBrain.MonsterState.Chase: level = 0.9f; break;
            case MonsterBrain.MonsterState.Search: level = 0.7f; break;
            case MonsterBrain.MonsterState.Scripted: level = 0.55f; break; // standing still and watching: you hear it
            case MonsterBrain.MonsterState.Investigate: level = 0.5f; break;
            case MonsterBrain.MonsterState.Capture: level = 0f; break;
            default: level = 0.35f; break;
        }

        float target = level * 0.9f * masterVolume * (occluded ? 0.6f : 1f);
        breathSource.volume = Mathf.Lerp(breathSource.volume, target, 1f - Mathf.Exp(-2f * Time.deltaTime));
        breathSource.pitch = brain.State == MonsterBrain.MonsterState.Chase ? 1.12f : 1f;
    }

    void UpdateIdleGrowl()
    {
        if (brain.State != MonsterBrain.MonsterState.Patrol && brain.State != MonsterBrain.MonsterState.Scripted) return;

        growlTimer -= Time.deltaTime;
        if (growlTimer > 0f) return;

        growlTimer = Random.Range(idleGrowlInterval.x, idleGrowlInterval.y);
        Say(0.5f, Random.Range(0.8f, 1f));
    }
}
