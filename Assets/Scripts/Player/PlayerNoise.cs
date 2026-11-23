using UnityEngine;

// The noise of the player's steps. Walking is almost silent (only heard from very close);
// running is loud and carries through the house. Other noises (doors, drawers, dropped items)
// are reported by those scripts through NoiseSystem.
[RequireComponent(typeof(CharacterController))]
public class PlayerNoise : MonoBehaviour
{
    [Header("Walking")]
    public float walkInterval = 0.8f;
    public float walkLoudness = 0.15f;
    public float walkRadius = 3f;

    [Header("Running")]
    public float runInterval = 0.45f;
    public float runLoudness = 1f;
    public float runRadius = 16f;

    private CharacterController controller;
    private PlayerRun run;
    private float timer;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        run = GetComponent<PlayerRun>();
    }

    void Update()
    {
        Vector3 flat = controller.velocity;
        flat.y = 0f;

        if (flat.magnitude < 0.5f)
        {
            timer = 0f; // standing still: no noise, and the next step is heard at once
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        bool running = run != null && run.IsRunning;
        NoiseSystem.Make(transform.position,
                         running ? runLoudness : walkLoudness,
                         running ? runRadius : walkRadius);
        timer = running ? runInterval : walkInterval;
    }
}
