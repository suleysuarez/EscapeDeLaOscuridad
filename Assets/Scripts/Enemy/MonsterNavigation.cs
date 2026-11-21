using UnityEngine;
using UnityEngine.AI;

// Moves the monster through the house with a NavMeshAgent. It only knows HOW to move; the brain
// (the state machine of the next stage) decides WHERE. It also:
//   - opens the closed doors that are on its way (the doors are not part of the NavMesh),
//   - only accepts destinations that can really be reached (a complete path),
//   - notices when it gets stuck,
//   - plays the walk / run / idle animation according to its speed.
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterNavigation : MonoBehaviour
{
    [Header("Speed")]
    public float walkSpeed = 2.4f;
    [Tooltip("Faster than the player (4), but the player can still get away with good decisions.")]
    public float runSpeed = 5.6f;

    [Header("Doors")]
    public float doorOpenDistance = 5f;
    [Tooltip("A door is opened only if the planned path passes this close to it.")]
    public float doorPathMargin = 2.6f;

    [Header("Stuck")]
    public float stuckSeconds = 2f;

    public NavMeshAgent Agent { get { return agent; } }
    public bool IsStuck { get; private set; }
    public float Speed { get { return agent.velocity.magnitude; } }

    private NavMeshAgent agent;
    private MonsterAnimator animator;
    private Door[] doors;
    private float stuckTimer;
    private float nextStuckCheck;
    private bool running;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<MonsterAnimator>();
        doors = FindObjectsByType<Door>(FindObjectsSortMode.None);

        // Make sure it stands on the NavMesh (if not, the bake is missing).
        NavMeshHit hit;
        if (NavMesh.SamplePosition(transform.position, out hit, 10f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
        }
        else
        {
            Debug.LogError("MonsterNavigation: there is no NavMesh near the monster. Run Tools > Escape > Setup Monster Navigation.", this);
        }

        agent.speed = walkSpeed;
    }

    // ---------- Commands for the brain ----------

    // Walks (or runs) to a point. Returns false if the point cannot be reached.
    public bool MoveTo(Vector3 target, bool run = false)
    {
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(target, out hit, 3f, NavMesh.AllAreas)) return false;

        NavMeshPath path = new NavMeshPath();
        if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;

        running = run;
        agent.speed = run ? runSpeed : walkSpeed;
        agent.isStopped = false;
        IsStuck = false;
        stuckTimer = 0f;
        return agent.SetPath(path);
    }

    public void Stop()
    {
        if (!agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.ResetPath();
    }

    public bool Arrived
    {
        get
        {
            if (agent.pathPending) return false;
            if (!agent.hasPath) return true;
            return agent.remainingDistance <= agent.stoppingDistance + 0.15f;
        }
    }

    // ---------- Every frame ----------

    void Update()
    {
        if (!agent.isOnNavMesh) return;

        OpenDoorsOnTheWay();
        UpdateAnimation();
        CheckStuck();
    }

    void OpenDoorsOnTheWay()
    {
        if (agent.velocity.sqrMagnitude < 0.04f || !agent.hasPath) return;

        Vector3 forward = agent.velocity.normalized;

        foreach (Door door in doors)
        {
            if (door == null || door.IsOpen) continue;

            Vector3 toDoor = door.ClosedCenter - transform.position;
            toDoor.y = 0f;
            if (toDoor.magnitude > doorOpenDistance) continue;
            if (Vector3.Dot(forward, toDoor.normalized) < 0.2f) continue;
            if (DistanceToPath(door.ClosedCenter) > doorPathMargin) continue;

            door.SetOpen(true);
        }
    }

    float DistanceToPath(Vector3 point)
    {
        Vector3[] corners = agent.path.corners;
        float best = float.MaxValue;
        point.y = 0f;

        for (int i = 0; i < corners.Length - 1; i++)
        {
            Vector3 a = corners[i]; a.y = 0f;
            Vector3 b = corners[i + 1]; b.y = 0f;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector3.Distance(point, a + ab * t));
        }

        return best;
    }

    // Walk / run / idle. The brain keeps control of the other poses (search, react, capture).
    void UpdateAnimation()
    {
        if (animator == null) return;

        MonsterAnimator.AnimState state = animator.state;
        bool free = state == MonsterAnimator.AnimState.Idle
                    || state == MonsterAnimator.AnimState.Walk
                    || state == MonsterAnimator.AnimState.Run;
        if (!free) return;

        float speed = agent.velocity.magnitude;

        if (speed > 0.2f)
        {
            animator.SetState(running ? MonsterAnimator.AnimState.Run : MonsterAnimator.AnimState.Walk);
            animator.speedMultiplier = Mathf.Clamp(speed / (running ? runSpeed : walkSpeed), 0.4f, 1.2f);
        }
        else
        {
            animator.SetState(MonsterAnimator.AnimState.Idle);
            animator.speedMultiplier = 1f;
        }
    }

    // It has a path but does not move for a while: report it (the brain picks another destination).
    void CheckStuck()
    {
        if (Time.time < nextStuckCheck) return;
        nextStuckCheck = Time.time + 0.5f;

        bool trying = agent.hasPath && !agent.pathPending && !Arrived && !agent.isStopped;

        if (trying && agent.velocity.magnitude < 0.1f)
        {
            stuckTimer += 0.5f;
            if (stuckTimer >= stuckSeconds)
            {
                IsStuck = true;
                Stop();
            }
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    void OnDrawGizmosSelected()
    {
        if (agent == null || !agent.hasPath) return;

        Gizmos.color = Color.magenta;
        Vector3[] corners = agent.path.corners;
        for (int i = 0; i < corners.Length - 1; i++)
        {
            Gizmos.DrawLine(corners[i] + Vector3.up * 0.2f, corners[i + 1] + Vector3.up * 0.2f);
        }
    }
}
