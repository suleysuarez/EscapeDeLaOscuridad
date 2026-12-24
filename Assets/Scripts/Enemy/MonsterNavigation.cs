using UnityEngine;
using UnityEngine.AI;

// Moves the monster through the house with a NavMeshAgent. It only knows HOW to move; the brain
// (MonsterBrain) decides WHERE. It also:
//   - only accepts destinations that can really be reached (a complete path),
//   - stops a moment to open the closed doors on its way (the doors are not part of the NavMesh):
//     the player can close a door behind him to gain a little time,
//   - notices when it gets stuck,
//   - plays the walk / run / idle animation according to its speed.
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterNavigation : MonoBehaviour
{
    [Header("Speed")]
    public float walkSpeed = 2.4f;
    [Tooltip("Faster than the player running (5.4), but only a little: good decisions let the player get away.")]
    public float runSpeed = 5.6f;

    [Header("Doors")]
    [Tooltip("It starts opening a closed door when it is this close to it.")]
    public float doorStopDistance = 3.4f;
    [Tooltip("Seconds it stands still opening a closed door. This is the time a closed door buys the player.")]
    public float doorPause = 0.7f;
    [Tooltip("A door is opened only if the planned path passes this close to it.")]
    public float doorPathMargin = 2.6f;

    [Header("Stuck")]
    public float stuckSeconds = 2f;

    public NavMeshAgent Agent { get { return agent; } }
    public bool IsStuck { get; private set; }
    public bool IsOpeningDoor { get { return pendingDoor != null; } }
    public float Speed { get { return agent == null ? 0f : agent.velocity.magnitude; } }

    private NavMeshAgent agent;
    private MonsterAnimator animator;
    private Door[] doors;
    private Door pendingDoor;
    private float doorTimer;
    private float stuckTimer;
    private float nextStuckCheck;
    private bool running;
    private bool traversingLink;
    private Vector3 linkStart;
    private Vector3 linkEnd;
    private float linkDuration;
    private float linkElapsed;

    void Awake()
    {
        // MonsterBrain.Start() can ask for a patrol move before another component's Start() has run,
        // so the agent must exist as soon as this object is created.
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<MonsterAnimator>();
        doors = FindObjectsByType<Door>(FindObjectsSortMode.None);

        if (agent == null) return;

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
        agent.autoTraverseOffMeshLink = false;
    }

    // ---------- Commands for the brain ----------

    // Walks (or runs) to a point. Returns false if the point cannot be reached.
    public bool MoveTo(Vector3 target, bool run = false)
    {
        return MoveTo(target, run ? runSpeed : walkSpeed);
    }

    // Same, with the speed chosen by the brain. 'snap' is how far from the target a point of the NavMesh may be.
    public bool MoveTo(Vector3 target, float speed, float snap = 3f)
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (agent == null) return false;
        if (traversingLink || agent.isOnOffMeshLink) return true;

        NavMeshHit hit;
        if (!NavMesh.SamplePosition(target, out hit, snap, NavMesh.AllAreas)) return false;

        NavMeshPath path = new NavMeshPath();
        if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;

        running = speed > (walkSpeed + runSpeed) * 0.5f;
        agent.speed = speed;
        agent.isStopped = pendingDoor != null; // keeps standing while it opens a door
        IsStuck = false;
        stuckTimer = 0f;
        return agent.SetPath(path);
    }

    // When the player is climbing or standing on the tower, aim for the linked landing
    // first. The NavMesh cannot sample a moving player above the stairs reliably.
    public bool TryGetTowerLanding(Vector3 target, out Vector3 landing)
    {
        landing = Vector3.zero;
        Transform tower = GameObject.Find("Forest/Tower")?.transform;
        Transform link = GameObject.Find("Forest/ClimbLinks/TowerLadder")?.transform;
        Transform end = link != null ? link.Find("End") : null;
        if (tower == null || end == null || target.y < tower.position.y + 2f) return false;

        Vector2 targetFlat = new Vector2(target.x, target.z);
        Vector2 towerFlat = new Vector2(tower.position.x, tower.position.z);
        if (Vector2.Distance(targetFlat, towerFlat) > 9f) return false;

        landing = end.position;
        return true;
    }

    public void Stop()
    {
        if (agent == null || !agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.ResetPath();
    }

    public bool Arrived
    {
        get
        {
            if (agent == null) return true;
            if (agent.pathPending) return false;
            if (!agent.hasPath) return true;
            return agent.remainingDistance <= agent.stoppingDistance + 0.15f;
        }
    }

    // ---------- Every frame ----------

    void Update()
    {
        if (agent == null || !agent.isOnNavMesh) return;

        if (HandleOffMeshLink()) return;

        HandleDoors();
        UpdateAnimation();
        CheckStuck();
    }

    bool HandleOffMeshLink()
    {
        if (!agent.isOnOffMeshLink)
        {
            if (traversingLink)
            {
                agent.updatePosition = true;
                agent.updateRotation = true;
            }
            traversingLink = false;
            return false;
        }

        if (!traversingLink)
        {
            OffMeshLinkData data = agent.currentOffMeshLinkData;
            linkStart = transform.position;
            linkEnd = data.endPos;
            // Let this traversal routine own the transform until it reaches the other
            // endpoint. The previous sideways Bezier arc pulled the monster off the stairs.
            agent.updatePosition = false;
            agent.updateRotation = false;
            float dist = Vector3.Distance(linkStart, linkEnd);
            float climbSpeed = Mathf.Max(agent.speed, 3.6f);
            linkDuration = Mathf.Max(0.25f, dist / climbSpeed);
            linkElapsed = 0f;
            traversingLink = true;
            IsStuck = false;
            stuckTimer = 0f;
        }

        linkElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(linkElapsed / linkDuration);
        Vector3 nextPosition = Vector3.Lerp(linkStart, linkEnd, t);
        agent.nextPosition = nextPosition;
        transform.position = nextPosition;

        Vector3 dir = linkEnd - linkStart;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 10f);
        }

        if (animator != null)
        {
            animator.SetState(running ? MonsterAnimator.AnimState.Run : MonsterAnimator.AnimState.Walk);
            animator.speedMultiplier = 1f;
        }

        if (t >= 1f)
        {
            transform.position = linkEnd;
            agent.nextPosition = linkEnd;
            agent.CompleteOffMeshLink();
            agent.updatePosition = true;
            agent.updateRotation = true;
            traversingLink = false;
        }

        return true;
    }

    void HandleDoors()
    {
        // Already opening one: wait, then open it and go on.
        if (pendingDoor != null)
        {
            doorTimer -= Time.deltaTime;
            if (doorTimer <= 0f)
            {
                pendingDoor.SetOpen(true);
                pendingDoor = null;
                if (agent.hasPath) agent.isStopped = false;
            }
            return;
        }

        if (!agent.hasPath || agent.isStopped || agent.desiredVelocity.sqrMagnitude < 0.04f) return;

        Vector3 forward = agent.desiredVelocity.normalized;

        foreach (Door door in doors)
        {
            if (door == null || door.IsOpen) continue;

            Vector3 toDoor = door.ClosedCenter - transform.position;
            toDoor.y = 0f;
            if (toDoor.magnitude > doorStopDistance) continue;
            if (Vector3.Dot(forward, toDoor.normalized) < 0.2f) continue;
            if (DistanceToPath(door.ClosedCenter) > doorPathMargin) continue;

            // Stops in front of the closed door for a moment.
            pendingDoor = door;
            doorTimer = doorPause;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            return;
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
        if (traversingLink || agent.isOnOffMeshLink) return;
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
