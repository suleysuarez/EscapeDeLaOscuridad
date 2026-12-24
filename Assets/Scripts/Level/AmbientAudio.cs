using UnityEngine;

// The ambience of the night, at a moderate volume:
//   - rain on the roof and a deep hum of the house (two soft loops),
//   - creaks of old wood and dull thuds somewhere in the house, at random places 12 to 28 units from the
//     player, now and then. They are only atmosphere: the monster does not hear them and they never
//     mean it is there. They keep the player unsure of what is making each noise.
// Put it on the "GameFlow" object.
public class AmbientAudio : MonoBehaviour
{
    [Range(0f, 1f)] public float masterVolume = 0.8f;
    public float rainVolume = 0.16f;
    public float droneVolume = 0.12f;

    [Header("Noises of the house")]
    public Vector2 creakInterval = new Vector2(16f, 32f);
    public Vector2 thumpInterval = new Vector2(45f, 90f);
    public Vector2 distanceRange = new Vector2(12f, 28f);

    private AudioSource rain;
    private AudioSource drone;
    private Transform player;
    private float nextCreak;
    private float nextThump;

    void Start()
    {
        rain = MakeLoop(ProceduralSounds.Rain());
        drone = MakeLoop(ProceduralSounds.Drone());

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;

            // The ears at the player, and his own steps (both are created here: nothing to set up).
            ListenerRig.Ensure();
            if (movement.GetComponent<PlayerFootsteps>() == null) movement.gameObject.AddComponent<PlayerFootsteps>();
        }

        // The monsters' sounds, in case the setup menu was not run (level 2 has three monsters).
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (brain.GetComponent<MonsterAudio>() == null) brain.gameObject.AddComponent<MonsterAudio>();
        }

        nextCreak = Time.time + Random.Range(8f, 16f);
        nextThump = Time.time + Random.Range(30f, 60f);
    }

    AudioSource MakeLoop(AudioClip clip)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        source.Play();
        return source;
    }

    void Update()
    {
        // During the capture the scare has the stage alone.
        float fade = CaptureSequence.InProgress ? 0f : 1f;
        rain.volume = Mathf.MoveTowards(rain.volume, rainVolume * masterVolume * fade, 0.2f * Time.unscaledDeltaTime + 0.01f);
        drone.volume = Mathf.MoveTowards(drone.volume, droneVolume * masterVolume * fade, 0.2f * Time.unscaledDeltaTime + 0.01f);

        if (player == null || CaptureSequence.InProgress) return;

        if (Time.time >= nextCreak)
        {
            nextCreak = Time.time + Random.Range(creakInterval.x, creakInterval.y);
            ProceduralSounds.PlayAt(ProceduralSounds.Creak(), RandomPlace(), 0.5f * masterVolume);
        }

        if (Time.time >= nextThump)
        {
            nextThump = Time.time + Random.Range(thumpInterval.x, thumpInterval.y);
            ProceduralSounds.PlayAt(ProceduralSounds.Thump(), RandomPlace(), 0.45f * masterVolume, 60f);
        }
    }

    Vector3 RandomPlace()
    {
        Vector2 direction = Random.insideUnitCircle.normalized;
        float distance = Random.Range(distanceRange.x, distanceRange.y);
        return player.position + new Vector3(direction.x, 0f, direction.y) * distance;
    }
}
