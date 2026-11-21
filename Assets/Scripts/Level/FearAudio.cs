using UnityEngine;

// The player's heartbeat. It is silent while the monster is far away and speeds up and gets louder as it
// gets closer, and even more when it is hunting or searching for him. Hiding with the monster close is the
// most tense moment of the game: the heart is loud and the monster is right there.
// It only depends on distance and on what the monster is doing (not on the walls), like a real fear.
// Put it on the "GameFlow" object.
public class FearAudio : MonoBehaviour
{
    [Range(0f, 1f)] public float masterVolume = 0.8f;
    [Tooltip("The heart starts to be heard when the monster is closer than this.")]
    public float hearingDistance = 24f;

    private MonsterBrain brain;
    private Transform player;
    private AudioSource source;
    private float timer;

    void Start()
    {
        brain = FindFirstObjectByType<MonsterBrain>();
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;

        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
    }

    void Update()
    {
        if (brain == null || player == null || CaptureSequence.InProgress) return;

        float distance = Vector3.Distance(player.position, brain.transform.position);
        float near = Mathf.Clamp01(1f - distance / hearingDistance);

        float state;
        switch (brain.State)
        {
            case MonsterBrain.MonsterState.Chase: state = 1f; break;
            case MonsterBrain.MonsterState.Search: state = 0.7f; break;
            case MonsterBrain.MonsterState.Scripted: state = 0.6f; break;
            case MonsterBrain.MonsterState.Investigate: state = 0.5f; break;
            default: state = 0.35f; break;
        }

        float fear = near * state;

        // Hiding with the monster close: the heart pounds.
        if (PlayerStatus.IsHidden && distance < 12f) fear = Mathf.Max(fear, 0.85f);

        if (fear < 0.12f)
        {
            timer = 0f;
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        // Slower and soft when the fear is low, fast and strong when it is high.
        timer = Mathf.Lerp(1.1f, 0.42f, fear);
        source.PlayOneShot(ProceduralSounds.Heartbeat(), Mathf.Lerp(0.15f, 0.8f, fear) * masterVolume);
    }
}
