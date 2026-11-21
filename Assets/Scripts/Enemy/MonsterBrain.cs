using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// The brain of the monster: a finite state machine that decides WHERE to go and WHAT to do.
// MonsterNavigation only moves it; the senses (next stage) feed the brain through three calls:
//   ReportPlayerSeen(position)   every frame the monster sees the player
//   HearNoise(position, loud)    a noise happened somewhere
//   (the brain forgets the player by itself when it stops receiving ReportPlayerSeen)
//
// States:
//   Patrol       walks to patrol points picked at random, stops to look around
//   Investigate  reacts to a noise, goes to it and looks around
//   Chase        runs after the player
//   Search       goes to where it last saw the player and checks the surroundings
//   Capture      has reached the player
//
// Debug keys (Editor only): N = a noise at the player's position, C = the monster "sees" the player
// (toggle). They stand in for the senses until the next stage.
[RequireComponent(typeof(MonsterNavigation))]
[DefaultExecutionOrder(10)] // after MonsterNavigation.Start, which puts the agent on the NavMesh
public class MonsterBrain : MonoBehaviour
{
    public enum MonsterState { Patrol, Investigate, Chase, Search, Capture }

    [Header("Patrol")]
    public Vector2 patrolWait = new Vector2(2f, 5f);
    [Range(0f, 1f)] public float observeChance = 0.55f;
    [Tooltip("Do not patrol to points closer than this.")]
    public float minPatrolDistance = 8f;
    [Tooltip("How many of the last visited points are skipped.")]
    public int avoidRecent = 3;

    [Header("Investigate")]
    public float reactTime = 0.9f;
    public Vector2 lookAroundTime = new Vector2(4f, 6f);

    [Header("Chase")]
    [Tooltip("Seconds without seeing the player before it starts to search.")]
    public float loseSightTime = 2.5f;
    public float captureDistance = 2.2f;

    [Header("Search")]
    public float searchRadius = 8f;
    public int searchPoints = 3;
    public Vector2 searchLookTime = new Vector2(2.5f, 4f);
    public float searchMaxTime = 16f;

    [Header("Capture")]
    public float captureHold = 3f;
    [Tooltip("Until the capture screen exists (stage 6) the monster lets the player go after a while.")]
    public bool releaseAfterCapture = true;

    [Header("Debug")]
    public bool showDebug = true;

    public MonsterState State { get; private set; }
    public static event Action Captured;

    private MonsterNavigation nav;
    private MonsterAnimator anim;
    private Transform player;
    private MonsterPatrolPoint[] patrolPoints;
    private readonly Queue<MonsterPatrolPoint> recent = new Queue<MonsterPatrolPoint>();
    private MonsterPatrolPoint currentPoint;

    private float stateTime;
    private int phase;                 // sub-step inside a state
    private float timer;               // generic timer of the current phase

    private float lastSeenTime = -999f;
    private Vector3 lastKnownPosition;
    private bool hasKnownPosition;

    private Vector3 noisePosition;
    private float noiseLoudness;

    private float repathTimer;
    private readonly List<Vector3> searchPlan = new List<Vector3>();
    private int searchIndex;

    private bool debugSeePlayer;

    public bool PlayerSeenNow { get { return Time.time - lastSeenTime < 0.35f; } }

    void Start()
    {
        nav = GetComponent<MonsterNavigation>();
        anim = GetComponent<MonsterAnimator>();

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;

        patrolPoints = FindObjectsByType<MonsterPatrolPoint>(FindObjectsSortMode.None);
        if (patrolPoints.Length == 0)
        {
            Debug.LogWarning("MonsterBrain: there are no patrol points. Run Tools > Escape > Setup Monster Brain.", this);
        }

        SetState(MonsterState.Patrol);
    }

    // ---------- What the senses tell the brain ----------

    public void ReportPlayerSeen(Vector3 position)
    {
        lastSeenTime = Time.time;
        lastKnownPosition = position;
        hasKnownPosition = true;
    }

    public void HearNoise(Vector3 position, float loudness = 1f)
    {
        if (State == MonsterState.Chase || State == MonsterState.Capture) return;

        // While investigating, only a louder noise changes the target.
        if (State == MonsterState.Investigate && loudness <= noiseLoudness) return;

        noisePosition = position;
        noiseLoudness = loudness;
        SetState(MonsterState.Investigate);
    }

    // ---------- State machine ----------

    void SetState(MonsterState next)
    {
        State = next;
        stateTime = 0f;
        phase = 0;
        timer = 0f;

        switch (next)
        {
            case MonsterState.Patrol:
                StartPatrolMove();
                break;

            case MonsterState.Investigate:
                nav.Stop();
                Play(MonsterAnimator.AnimState.React);
                timer = reactTime;
                break;

            case MonsterState.Chase:
                Play(MonsterAnimator.AnimState.Idle); // navigation takes over the walk/run pose
                repathTimer = 0f;
                break;

            case MonsterState.Search:
                BuildSearchPlan();
                MoveToSearchPoint();
                break;

            case MonsterState.Capture:
                nav.Stop();
                Play(MonsterAnimator.AnimState.Capture);
                if (Captured != null) Captured();
                break;
        }
    }

    void Update()
    {
        if (player == null || !nav.Agent.isOnNavMesh) return;

        DebugInput();
        stateTime += Time.deltaTime;

        // Seeing the player starts the chase from any state except the capture.
        if (PlayerSeenNow && State != MonsterState.Chase && State != MonsterState.Capture)
        {
            SetState(MonsterState.Chase);
        }

        switch (State)
        {
            case MonsterState.Patrol: UpdatePatrol(); break;
            case MonsterState.Investigate: UpdateInvestigate(); break;
            case MonsterState.Chase: UpdateChase(); break;
            case MonsterState.Search: UpdateSearch(); break;
            case MonsterState.Capture: UpdateCapture(); break;
        }
    }

    // ---------- Patrol ----------

    void UpdatePatrol()
    {
        if (phase == 0) // walking to the point
        {
            if (nav.IsStuck) StartPatrolMove();
            else if (nav.Arrived) BeginPatrolWait();
        }
        else            // standing there
        {
            timer -= Time.deltaTime;
            if (timer <= 0f) StartPatrolMove();
        }
    }

    void StartPatrolMove()
    {
        phase = 0;
        Play(MonsterAnimator.AnimState.Idle);

        List<MonsterPatrolPoint> candidates = new List<MonsterPatrolPoint>();
        foreach (MonsterPatrolPoint p in patrolPoints)
        {
            if (p == null || recent.Contains(p)) continue;
            if (Vector3.Distance(p.transform.position, transform.position) < minPatrolDistance) continue;
            candidates.Add(p);
        }

        while (candidates.Count > 0)
        {
            MonsterPatrolPoint chosen = PickWeighted(candidates);

            if (nav.MoveTo(chosen.transform.position))
            {
                currentPoint = chosen;
                return;
            }

            candidates.Remove(chosen); // unreachable: try another one
        }

        // Nothing to go to: stay a moment and try again (also frees the "recent" list).
        recent.Clear();
        phase = 1;
        timer = 1f;
    }

    // The longer ago a point was visited, the more likely it is chosen: the route keeps changing.
    MonsterPatrolPoint PickWeighted(List<MonsterPatrolPoint> candidates)
    {
        float total = 0f;
        float[] weights = new float[candidates.Count];

        for (int i = 0; i < candidates.Count; i++)
        {
            weights[i] = Mathf.Clamp(Time.time - candidates[i].lastVisitTime, 5f, 150f);
            total += weights[i];
        }

        float roll = UnityEngine.Random.value * total;
        for (int i = 0; i < candidates.Count; i++)
        {
            roll -= weights[i];
            if (roll <= 0f) return candidates[i];
        }

        return candidates[candidates.Count - 1];
    }

    void BeginPatrolWait()
    {
        phase = 1;

        float min = patrolWait.x, max = patrolWait.y;
        if (currentPoint != null)
        {
            currentPoint.lastVisitTime = Time.time;
            if (currentPoint.waitMin >= 0f) min = currentPoint.waitMin;
            if (currentPoint.waitMax >= 0f) max = currentPoint.waitMax;

            recent.Enqueue(currentPoint);
            while (recent.Count > avoidRecent) recent.Dequeue();
        }

        timer = UnityEngine.Random.Range(min, Mathf.Max(min, max));

        // Sometimes it just stands there, sometimes it looks around.
        Play(UnityEngine.Random.value < observeChance ? MonsterAnimator.AnimState.Search : MonsterAnimator.AnimState.Idle);
    }

    // ---------- Investigate ----------

    void UpdateInvestigate()
    {
        switch (phase)
        {
            case 0: // reacting: freezes and turns its head and body towards the noise
                FaceTowards(noisePosition, 220f);
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    Play(MonsterAnimator.AnimState.Idle);
                    if (nav.MoveTo(noisePosition)) phase = 1;
                    else SetState(MonsterState.Patrol); // cannot get there
                }
                break;

            case 1: // walking to the place of the noise
                if (nav.IsStuck) SetState(MonsterState.Patrol);
                else if (nav.Arrived)
                {
                    phase = 2;
                    timer = UnityEngine.Random.Range(lookAroundTime.x, lookAroundTime.y);
                    Play(MonsterAnimator.AnimState.Search);
                }
                break;

            case 2: // looking for whoever made it
                timer -= Time.deltaTime;
                if (timer <= 0f) SetState(MonsterState.Patrol);
                break;
        }
    }

    // ---------- Chase ----------

    void UpdateChase()
    {
        Vector3 target = PlayerSeenNow ? player.position : lastKnownPosition;

        // Close enough and it has just seen the player: caught.
        Vector3 flat = player.position - transform.position;
        flat.y = 0f;
        if (flat.magnitude < captureDistance && Time.time - lastSeenTime < 0.7f)
        {
            SetState(MonsterState.Capture);
            return;
        }

        // Update the route a few times per second, not every frame.
        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f || nav.IsStuck)
        {
            repathTimer = 0.25f;
            nav.MoveTo(target, true);
        }

        // It lost the player: it goes where it last saw the player and searches there.
        if (!PlayerSeenNow && Time.time - lastSeenTime > loseSightTime)
        {
            SetState(MonsterState.Search);
        }
    }

    // ---------- Search ----------

    void BuildSearchPlan()
    {
        searchPlan.Clear();
        searchIndex = 0;

        Vector3 center = hasKnownPosition ? lastKnownPosition : transform.position;
        searchPlan.Add(center);

        for (int i = 0; i < searchPoints; i++)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * searchRadius;
                NavMeshHit hit;
                if (NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out hit, 2f, NavMesh.AllAreas))
                {
                    searchPlan.Add(hit.position);
                    break;
                }
            }
        }
    }

    void MoveToSearchPoint()
    {
        while (searchIndex < searchPlan.Count)
        {
            Play(MonsterAnimator.AnimState.Idle);
            if (nav.MoveTo(searchPlan[searchIndex])) { phase = 0; return; }
            searchIndex++; // unreachable: skip it
        }

        SetState(MonsterState.Patrol); // nothing left to check
    }

    void UpdateSearch()
    {
        if (stateTime > searchMaxTime)
        {
            SetState(MonsterState.Patrol);
            return;
        }

        if (phase == 0) // walking to the point
        {
            if (nav.IsStuck) { searchIndex++; MoveToSearchPoint(); }
            else if (nav.Arrived)
            {
                phase = 1;
                timer = UnityEngine.Random.Range(searchLookTime.x, searchLookTime.y);
                Play(MonsterAnimator.AnimState.Search);
            }
        }
        else            // looking around
        {
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                searchIndex++;
                MoveToSearchPoint();
            }
        }
    }

    // ---------- Capture ----------

    void UpdateCapture()
    {
        FaceTowards(player.position, 360f);

        if (releaseAfterCapture && stateTime >= captureHold)
        {
            hasKnownPosition = false;
            lastSeenTime = -999f;
            SetState(MonsterState.Patrol);
        }
    }

    // ---------- Helpers ----------

    void Play(MonsterAnimator.AnimState s)
    {
        if (anim != null) anim.SetState(s);
    }

    void FaceTowards(Vector3 point, float degreesPerSecond)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(dir), degreesPerSecond * Time.deltaTime);
    }

    void DebugInput()
    {
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.N)) HearNoise(player.position, 1f);
        if (Input.GetKeyDown(KeyCode.C)) debugSeePlayer = !debugSeePlayer;
        if (debugSeePlayer) ReportPlayerSeen(player.position);
#endif
    }

    void OnGUI()
    {
        if (!showDebug) return;

        string text = "Monstruo: " + State;
        if (debugSeePlayer) text += "  (viendo al jugador)";
        GUI.Label(new Rect(10, 10, 520, 24), text);
        GUI.Label(new Rect(10, 30, 520, 24), "N = ruido junto al jugador   C = ver al jugador (activar/desactivar)");
    }
}
