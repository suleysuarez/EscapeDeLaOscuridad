using UnityEngine;

// The sound of the player's own steps on the old wooden floor: soft when walking, louder and quicker when running
// (Shift). They are only for the player to hear: what the monster hears is PlayerNoise. No steps while hidden.
// Created by AmbientAudio when the level starts: nothing to set up.
[RequireComponent(typeof(CharacterController))]
public class PlayerFootsteps : MonoBehaviour
{
    [Range(0f, 1f)] public float masterVolume = 0.8f;

    [Header("Walking")]
    public float walkInterval = 0.55f;
    public float walkVolume = 0.16f;

    [Header("Running")]
    public float runInterval = 0.3f;
    public float runVolume = 0.45f;

    private CharacterController controller;
    private PlayerMotion motion;
    private PlayerRun run;
    private PlayerCrouch crouch;
    private AudioSource source;
    private float timer;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        motion = PlayerMotion.Of(gameObject);
        run = GetComponent<PlayerRun>();
        crouch = GetComponent<PlayerCrouch>();

        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
    }

    void Update()
    {
        if (!controller.enabled || PlayerStatus.IsHidden || CaptureSequence.InProgress) return;

        if (motion.Speed < 0.5f)
        {
            timer = 0.05f; // the first step sounds right away
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        bool running = run != null && run.IsRunning;
        bool crouching = crouch != null && crouch.IsCrouching;
        source.pitch = Random.Range(0.92f, 1.08f);
        source.PlayOneShot(ProceduralSounds.PlayerStep(Random.Range(0, 2)),
                           (running ? runVolume : walkVolume) * masterVolume * (crouching ? 0.35f : 1f));
        timer = running ? runInterval : walkInterval * (crouching ? 1.5f : 1f);
    }
}
