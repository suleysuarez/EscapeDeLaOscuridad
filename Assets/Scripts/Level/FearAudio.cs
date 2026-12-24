using UnityEngine;

// The player's heartbeat. It is silent while the monsters are far away and speeds up and gets louder as
// the nearest danger gets closer, and even more when one of them is hunting or searching for him. Hiding
// with a monster close is the most tense moment of the game: the heart is loud and the monster is right there.
// It only depends on distance and on what each monster is doing (not on the walls), like a real fear.
// Level 2 has three monsters: the one that produces the most fear is the one that is used.
// Put it on the "GameFlow" object.
public class FearAudio : MonoBehaviour
{
    [Range(0f, 1f)] public float masterVolume = 0.8f;
    [Tooltip("The heart starts to be heard when a monster is closer than this.")]
    public float hearingDistance = 24f;

    private MonsterBrain[] brains;
    private Transform player;
    private AudioSource source;
    private float timer;
    private float nextBrainRefresh;

    void Start()
    {
        brains = FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;

        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
    }

    void Update()
    {
        if (player == null || CaptureSequence.InProgress) return;

        // The third monster wakes up during the level: refresh the list now and then.
        if (brains == null || brains.Length < 3)
        {
            if (Time.time >= nextBrainRefresh)
            {
                nextBrainRefresh = Time.time + 1f;
                brains = FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }
        }

        float fear = 0f;

        if (brains != null)
        {
            foreach (MonsterBrain brain in brains)
            {
                if (brain == null) continue;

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

                float level = near * state;

                // Hiding with a monster close: the heart pounds.
                if (PlayerStatus.IsHidden && distance < 12f) level = Mathf.Max(level, 0.85f);

                if (level > fear) fear = level;
            }
        }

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
