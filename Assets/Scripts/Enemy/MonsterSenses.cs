using UnityEngine;
using UnityEngine.AI;

// What the monster can see and hear. It only reports to the brain (MonsterBrain); the brain decides.
//
// SIGHT. The monster does not see the player instantly. An "awareness" value (0..1) fills up while the
// player is visible, faster the closer, the more in front, when moving and above all when running or with
// the flashlight on, and drains when the player is out of sight:
//   - distance:     the farther, the slower (about 12 units in the dark, 24 with the flashlight on)
//   - field of view: only in front (a short fade at the edges); a very close player is felt anyway
//   - walls:        three rays (feet, chest, head) from the eyes; closed doors and furniture block them
//   - movement:     standing still is harder to notice, running is easier
//   - hiding:       a hidden player is almost invisible (the hiding system comes in stage 6)
// Awareness above "suspicionThreshold": the monster goes to check the place (investigate).
// Awareness full: it has found the player (chase). While chasing, it keeps seeing the player as long as it has
// line of sight; the brain starts to search if the player is lost.
//
// HEARING. It listens to NoiseSystem (steps, running, doors, drawers, dropped items). A noise is heard only
// if it is within its radius AND the walking route to it is not much longer (walls muffle sounds).
[RequireComponent(typeof(MonsterBrain))]
[RequireComponent(typeof(MonsterNavigation))]
public class MonsterSenses : MonoBehaviour
{
    [Header("Sight")]
    [Tooltip("Height of the eyes above the feet, in world units (the monster is about 3.4 tall).")]
    public float eyeHeight = 2.9f;
    public float fieldOfView = 110f;
    public float viewDistanceDark = 12f;
    public float viewDistanceLit = 24f;
    [Tooltip("Closer than this and in sight, it notices the player even from behind.")]
    public float closeRadius = 3.5f;

    [Header("Awareness")]
    public float gainPerSecond = 0.9f;
    public float decayPerSecond = 0.3f;
    [Range(0f, 1f)] public float suspicionThreshold = 0.45f;
    public float suspicionCooldown = 6f;
    public float runningMultiplier = 1.6f;
    public float stillMultiplier = 0.5f;
    public float lightMultiplier = 1.4f;
    public float hiddenMultiplier = 0.05f;
    [Tooltip("A crouched player is noticed this much more slowly, and only from a shorter distance when he is very close.")]
    [Range(0.1f, 1f)] public float crouchMultiplier = 0.6f;

    [Header("Hearing")]
    [Tooltip("A noise is ignored if the walking route to it is longer than radius x this (walls muffle it).")]
    public float routeFactor = 1.6f;

    public float Awareness { get; private set; }
    public bool CanSeePlayer { get; private set; }

    private MonsterBrain brain;
    private MonsterNavigation nav;
    private Transform player;
    private CharacterController playerController;
    private PlayerRun playerRun;
    private PlayerCrouch playerCrouch;
    private PlayerMotion playerMotion;
    private Light flashlight;

    private float tickTimer;
    private float nextSuspicion;

    void Start()
    {
        brain = GetComponent<MonsterBrain>();
        nav = GetComponent<MonsterNavigation>();

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            playerController = movement.GetComponent<CharacterController>();
            playerRun = movement.GetComponent<PlayerRun>();
            playerCrouch = movement.GetComponent<PlayerCrouch>();
            playerMotion = PlayerMotion.Of(movement.gameObject);
            flashlight = movement.GetComponentInChildren<Light>(true);
        }
    }

    void OnEnable()
    {
        NoiseSystem.NoiseMade += OnNoise;
    }

    void OnDisable()
    {
        NoiseSystem.NoiseMade -= OnNoise;
    }

    // Empties the awareness. Used by the behavior tests (MonsterBehaviorTests).
    public void ResetAwareness()
    {
        Awareness = 0f;
        CanSeePlayer = false;
        nextSuspicion = 0f;
        tickTimer = 0f;
    }

    // ---------- Sight ----------

    void Update()
    {
        if (player == null || !nav.Agent.isOnNavMesh) return;

        // At the beginning of a run the monster patrols but cannot notice the player yet.
        if (brain != null && brain.GraceActive)
        {
            Awareness = 0f;
            CanSeePlayer = false;
            tickTimer = 0f;
            return;
        }

        // 10 times per second is enough and keeps the raycasts cheap.
        tickTimer += Time.deltaTime;
        if (tickTimer < 0.1f) return;
        float dt = tickTimer;
        tickTimer = 0f;

        Look(dt);
    }

    void Look(float dt)
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 flat = player.position - transform.position;
        flat.y = 0f;
        float distance = flat.magnitude;

        bool lit = flashlight != null && flashlight.enabled;
        bool running = playerRun != null && playerRun.IsRunning;
        bool moving = playerMotion != null && playerMotion.Speed > 0.5f;   // the REAL speed (see PlayerMotion)
        bool hidden = PlayerStatus.IsHidden;
        bool crouching = playerCrouch != null && playerCrouch.IsCrouching;

        float maxDistance = lit ? viewDistanceLit : viewDistanceDark;
        if (running) maxDistance *= 1.25f;

        // Line of sight: how many of the three points of the player can the eyes reach?
        float visible = distance <= maxDistance ? VisibleFraction(eye) : 0f;

        // Field of view.
        float angle = flat.sqrMagnitude > 0.001f ? Vector3.Angle(transform.forward, flat) : 0f;
        float half = fieldOfView * 0.5f;
        float fov = angle <= half ? 1f : (angle <= half + 25f ? Mathf.InverseLerp(half + 25f, half, angle) * 0.4f : 0f);

        bool close = !hidden && distance < closeRadius * (crouching ? 0.7f : 1f) && visible > 0f;
        CanSeePlayer = visible > 0f && (fov > 0f || close);

        // Awareness gain.
        float distanceFactor = Mathf.Clamp01(1f - distance / maxDistance);
        float moveFactor = running ? runningMultiplier : (moving ? 1f : stillMultiplier);
        float gain = gainPerSecond * distanceFactor * fov * visible * moveFactor * (lit ? lightMultiplier : 1f);
        if (hidden) gain *= hiddenMultiplier;
        if (crouching) gain *= crouchMultiplier;
        if (close) gain = Mathf.Max(gain, 1.2f);
        if (!CanSeePlayer) gain = 0f;

        bool chasing = brain.State == MonsterBrain.MonsterState.Chase || brain.State == MonsterBrain.MonsterState.Capture;

        if (chasing)
        {
            // Once the chase started it keeps the player as long as it has line of sight.
            if (visible > 0f && !hidden)
            {
                brain.ReportPlayerSeen(player.position);
                Awareness = 1f;
            }
            else
            {
                Awareness = Mathf.Max(0f, Awareness - decayPerSecond * dt);
            }
            return;
        }

        if (gain > 0f) Awareness += gain * dt;
        else Awareness -= decayPerSecond * dt;
        Awareness = Mathf.Clamp01(Awareness);

        if (Awareness >= 1f)
        {
            brain.ReportPlayerSeen(player.position);           // found: the brain starts the chase
        }
        else if (gain > 0f && Awareness >= suspicionThreshold && Time.time >= nextSuspicion)
        {
            brain.HearNoise(player.position, 0.5f);            // glimpsed something: go and check
            nextSuspicion = Time.time + suspicionCooldown;
        }
    }

    float VisibleFraction(Vector3 eye)
    {
        // A player climbing the ladder temporarily disables the CharacterController,
        // so an unobstructed ray may end without hitting a player collider. Hiding spots
        // remain invisible because they explicitly mark the player as hidden.
        if (PlayerStatus.IsHidden) return 0f;

        Vector3 center = player.position;
        Vector3[] points = { center + Vector3.down * 0.8f, center, center + Vector3.up * 0.8f };
        int seen = 0;

        foreach (Vector3 point in points)
        {
            Vector3 direction = point - eye;
            float length = direction.magnitude;
            RaycastHit hit;

            if (!Physics.Raycast(eye, direction / length, out hit, length + 0.5f, ~0, QueryTriggerInteraction.Ignore) ||
                hit.collider.GetComponentInParent<PlayerMovement>() != null) seen++;
        }

        return seen / (float)points.Length;
    }

    // ---------- Hearing ----------

    void OnNoise(Vector3 position, float loudness, float radius)
    {
        if (brain == null || nav == null || !nav.Agent.isOnNavMesh) return;
        if (brain.GraceActive) return;

        // A hidden player is only heard from very close.
        float straight = Vector3.Distance(transform.position, position);
        if (PlayerStatus.IsHidden && straight > 3f) return;
        if (straight > radius) return;

        // Walls: the walking route to the noise must not be much longer than the straight line.
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(position, out hit, 3f, NavMesh.AllAreas)) return;

        NavMeshPath path = new NavMeshPath();
        if (!nav.Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return;
        if (RouteLength(path) > radius * routeFactor) return;

        brain.HearNoise(position, loudness);

        // A loud noise nearby (somebody running close) also puts it on alert.
        if (loudness >= 0.8f && straight < radius * 0.5f)
        {
            Awareness = Mathf.Max(Awareness, Mathf.Min(suspicionThreshold + 0.2f, 0.95f));
        }
    }

    static float RouteLength(NavMeshPath path)
    {
        float length = 0f;
        for (int i = 0; i < path.corners.Length - 1; i++)
        {
            length += Vector3.Distance(path.corners[i], path.corners[i + 1]);
        }
        return length;
    }

    // ---------- Debug (Scene view only) ----------

    void OnDrawGizmosSelected()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        float half = fieldOfView * 0.5f;

        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.8f);
        Gizmos.DrawLine(eye, eye + Quaternion.Euler(0f, half, 0f) * transform.forward * viewDistanceDark);
        Gizmos.DrawLine(eye, eye + Quaternion.Euler(0f, -half, 0f) * transform.forward * viewDistanceDark);

        Gizmos.color = new Color(1f, 1f, 0.3f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, closeRadius);
    }
}
