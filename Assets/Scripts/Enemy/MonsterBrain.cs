using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// The brain of the monster: a finite state machine that decides WHERE to go and WHAT to do.
// MonsterNavigation only moves it; MonsterSenses feeds the brain through two calls:
//   ReportPlayerSeen(position)   every moment the monster sees the player
//   HearNoise(position, loud)    a noise happened somewhere
// (the brain forgets the player by itself when it stops receiving ReportPlayerSeen)
//
// States:
//   Patrol       walks to patrol points picked at random, stops to look around
//   Investigate  reacts to a noise, goes to it (a little cautious) and looks around
//   Chase        runs after the player. It aims where the player is GOING (not only where he is),
//                starts a bit slower and speeds up, and loses time opening closed doors.
//   Search       it lost the player: a short pause of confusion, then it goes to the last known
//                position, to where the player was heading, to the hiding places nearby (it stays a
//                few seconds in front of each) and to a few random places around. A longer chase means
//                a longer, more thorough search. Then it goes back to patrol.
//   Capture      has reached the player (or found him hidden)
//   Scripted     used by the ScareDirector for controlled scares: go to a place, stand there (looking at a point
//                or at the player) and then leave. It can ambush: if the player comes too close it starts a chase.
//
// Debug keys (Editor only): N = a noise at the player's position, C = the monster "sees" the player (toggle).
[RequireComponent(typeof(MonsterNavigation))]
[DefaultExecutionOrder(10)] // after MonsterNavigation.Start, which puts the agent on the NavMesh
public class MonsterBrain : MonoBehaviour
{
    public enum MonsterState { Patrol, Investigate, Chase, Search, Capture, Scripted }

    [Header("Start")]
    [Tooltip("Seconds at the beginning of each run in which the monster patrols but cannot see, hear or catch the player.")]
    public float initialGracePeriod = 6f;

    [Header("Patrol")]
    [Tooltip("Optional. If assigned, this monster only uses the patrol points under this object. Empty = every point in the scene (level 1).")]
    public Transform patrolRoot;
    public Vector2 patrolWait = new Vector2(2f, 5f);
    [Range(0f, 1f)] public float observeChance = 0.55f;
    [Tooltip("Do not patrol to points closer than this.")]
    public float minPatrolDistance = 8f;
    [Tooltip("How many of the last visited points are skipped.")]
    public int avoidRecent = 3;

    [Header("Alert after the key (level 1)")]
    [Tooltip("Patrol speed multiplier once the player has found the key.")]
    public float alertPatrolSpeedFactor = 1.25f;
    [Tooltip("Patrol pauses are multiplied by this in alert mode.")]
    [Range(0.1f, 1f)] public float alertPatrolWaitFactor = 0.55f;
    [Tooltip("In alert mode it accepts nearer patrol points, so it changes room more often.")]
    public float alertMinPatrolDistance = 5f;
    public int alertAvoidRecent = 2;

    [Header("Investigate")]
    public float reactTime = 0.9f;
    [Tooltip("Speed while going to a noise, as a multiple of the walking speed (a little cautious).")]
    public float investigateSpeedFactor = 1.25f;
    public Vector2 lookAroundTime = new Vector2(4f, 6f);

    [Header("Chase")]
    [Tooltip("Seconds without seeing the player before it starts to search.")]
    public float loseSightTime = 2.5f;
    [Tooltip("In alert mode it keeps the last sighting in mind for a little longer.")]
    public float alertLoseSightTime = 3.5f;
    public float captureDistance = 2.2f;
    [Tooltip("At the start of a chase it runs at this fraction of its speed, and reaches full speed in 'ramp time'.")]
    [Range(0.4f, 1f)] public float chaseStartFactor = 0.75f;
    public float chaseRampTime = 0.7f;
    [Tooltip("It aims this many seconds ahead of the player's movement (0 = just where he is).")]
    public float leadTime = 0.5f;

    [Header("Search")]
    public float searchRadius = 8f;
    public int searchPoints = 3;
    public Vector2 searchLookTime = new Vector2(2.5f, 4f);
    [Tooltip("Base search time. A long chase adds up to 40% of its length (max 20 s).")]
    public float searchMaxTime = 16f;
    [Tooltip("Extra search seconds once the key has been found.")]
    public float alertSearchTimeBonus = 10f;
    [Tooltip("Speed while searching, as a multiple of the walking speed.")]
    public float searchSpeedFactor = 1.45f;
    [Tooltip("Search speed multiplier in alert mode.")]
    public float alertSearchSpeedFactor = 1.15f;
    [Tooltip("Extra random stops and hiding places checked in alert mode.")]
    public int alertSearchExtraPoints = 2;
    public int alertHideSpotsExtra = 1;
    public float alertSearchRadiusBonus = 3f;
    [Tooltip("When it loses the player it stands confused for this long before it moves.")]
    public float lostPause = 1f;
    [Tooltip("How many hiding places near the last known position it checks.")]
    public int hideSpotsToCheck = 2;
    public Vector2 hideSpotWait = new Vector2(3f, 5f);

    [Header("Capture")]
    public float captureHold = 3f;
    [Tooltip("Until the capture screen exists (stage 6) the monster lets the player go after a while.")]
    public bool releaseAfterCapture = true;

    [Header("Debug")]
    public bool showDebug = true;
    [Tooltip("Vertical slot for the debug text when several monsters share the screen (0, 1, 2...).")]
    public int debugIndex = 0;

    [Header("Scripted (scares)")]
    [Tooltip("Speed while going to the place of a scare, as a multiple of the walking speed.")]
    public float scriptedSpeedFactor = 1.25f;
    [Tooltip("An ambushing monster starts a chase if the player comes closer than this (and it can see him).")]
    public float ambushDistance = 6.5f;
    [Tooltip("After a scare it patrols away from the player: it avoids points closer than this for a while.")]
    public float awayDistance = 28f;

    public MonsterState State { get; private set; }
    // The brain that caught the player is sent, so the capture screen can film the right monster.
    public static event Action<MonsterBrain> Captured;

    // (the brain, previous state, new state). The audio, the scare director and the tests listen to it.
    // The brain is sent because level 2 has more than one monster: the scare director needs to know
    // which of them changed state.
    public event Action<MonsterBrain, MonsterState, MonsterState> StateChanged;

    private struct SearchStop
    {
        public Vector3 position;
        public Transform hideSpot; // null for an ordinary point
    }

    private MonsterNavigation nav;
    private MonsterAnimator anim;
    private Transform player;
    private CharacterController playerController;
    private MonsterPatrolPoint[] patrolPoints;
    private Transform[] hideSpots;
    private readonly Queue<MonsterPatrolPoint> recent = new Queue<MonsterPatrolPoint>();
    private MonsterPatrolPoint currentPoint;

    private float stateTime;
    private bool searchAfterRadioInvestigation;
    private float graceUntil;           // short protected phase at the beginning of a run
    private int phase;                 // sub-step inside a state
    private float timer;               // generic timer of the current phase

    private float lastSeenTime = -999f;
    private Vector3 lastKnownPosition;
    private Vector3 lastKnownVelocity;
    private bool hasKnownPosition;

    private Vector3 noisePosition;
    private float noiseLoudness;

    private float repathTimer;
    private float lastChaseDuration;
    private float searchBudget;
    private Transform mustInspect; // the hiding place it SAW the player enter: it does not give up before opening it
    private readonly List<SearchStop> searchPlan = new List<SearchStop>();
    private int searchIndex;
    private bool inspected;

    private bool debugSeePlayer;

    private bool alerted;             // set when the level 1 key is found; never changes the state machine itself
    private bool nextAlertRoom = true; // alternates living-room patrols with the rest of the house

    private Vector3 scriptPosition;
    private Vector3 scriptLookAt;
    private bool scriptFollowPlayer;
    private bool scriptAmbush;
    private float scriptStay;

    private float awayUntil;
    private float preferMin, preferMax, preferUntil;
    private Vector3 preferAreaCenter;
    private bool preferPlayerArea = true;

    public bool PlayerSeenNow { get { return Time.time - lastSeenTime < 0.35f; } }
    public bool IsAlerted { get { return alerted; } }

    // What this brain patrols and how it moves. Used by ScareDirector to keep every scare in the
    // area of the monster that performs it.
    public MonsterPatrolPoint[] PatrolPoints { get { return patrolPoints; } }
    public MonsterNavigation Navigation { get { return nav; } }

    // True during the first seconds of a run. The monster still patrols, but the senses are muted.
    public bool GraceActive { get { return Time.time < graceUntil; } }

    void Start()
    {
        nav = GetComponent<MonsterNavigation>();
        anim = GetComponent<MonsterAnimator>();

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            playerController = movement.GetComponent<CharacterController>();
        }

        // Each monster can own a small patrol area. Without a root it keeps the old behaviour
        // (all the points in the scene), so level 1 does not change.
        patrolPoints = patrolRoot != null
            ? patrolRoot.GetComponentsInChildren<MonsterPatrolPoint>(true)
            : FindObjectsByType<MonsterPatrolPoint>(FindObjectsSortMode.None);
        if (patrolPoints.Length == 0)
        {
            Debug.LogWarning("MonsterBrain: there are no patrol points. Run Tools > Escape > Setup Monster Brain.", this);
        }

        // Hiding places (wardrobes, the shower): the monster checks the ones near where it lost the player.
        List<Transform> spots = new List<Transform>();
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("HideSpot")) spots.Add(t);
        }
        foreach (SimpleHidingSpot spot in FindObjectsByType<SimpleHidingSpot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (spot != null && !spots.Contains(spot.transform)) spots.Add(spot.transform);
        }
        hideSpots = spots.ToArray();

        graceUntil = Time.time + Mathf.Max(0f, initialGracePeriod);
        SetState(MonsterState.Patrol);
    }

    // ---------- What the senses tell the brain ----------

    public void ReportPlayerSeen(Vector3 position)
    {
        if (GraceActive || PlayerStatus.IsHidden) return;

        // Where the player is going: smoothed velocity from the last sightings.
        if (hasKnownPosition && Time.time - lastSeenTime < 0.5f)
        {
            float dt = Mathf.Max(0.02f, Time.time - lastSeenTime);
            Vector3 v = (position - lastKnownPosition) / dt;
            v.y = 0f;
            lastKnownVelocity = Vector3.Lerp(lastKnownVelocity, v, 0.3f);
        }
        else
        {
            lastKnownVelocity = Vector3.zero;
        }

        lastSeenTime = Time.time;
        lastKnownPosition = position;
        hasKnownPosition = true;
    }

    public void HearNoise(Vector3 position, float loudness = 1f)
    {
        if (GraceActive) return;
        if (State == MonsterState.Chase || State == MonsterState.Capture) return;

        // While investigating, only a louder noise changes the target.
        if (State == MonsterState.Investigate && loudness <= noiseLoudness) return;

        noisePosition = position;
        noiseLoudness = loudness;
        SetState(MonsterState.Investigate);
    }

    // The tower radio uses the existing investigation and search states. This clears the
    // opening grace period for this story event, sends the monster through normal NavMesh
    // movement to the sound, then starts a wider search around that point after arrival.
    public bool InvestigateRadioNoise(Vector3 position, float loudness = 1f)
    {
        if (State == MonsterState.Chase || State == MonsterState.Capture || State == MonsterState.Scripted) return false;

        graceUntil = Time.time;
        searchAfterRadioInvestigation = true;
        hasKnownPosition = true;
        lastKnownPosition = position;
        lastSeenTime = Time.time;
        lastKnownVelocity = Vector3.zero;
        noisePosition = position;
        noiseLoudness = loudness;
        SetState(MonsterState.Investigate);
        return State == MonsterState.Investigate;
    }

    // Called once by Level1KeyObserver. The existing state machine keeps running; only the
    // patrol/search parameters change, so sight, hearing, doors and capture stay untouched.
    public void SetAlert(bool alert)
    {
        if (alerted == alert) return;

        alerted = alert;
        nextAlertRoom = true;
        recent.Clear();

        if (alert && State == MonsterState.Patrol && nav != null)
        {
            StartPatrolMove(); // the increase in pace is felt immediately
        }
    }

    // ---------- State machine ----------

    void SetState(MonsterState next)
    {
        // During the initial grace period it may only patrol. This also blocks forced scares
        // and hidden-player captures from changing the state machine too early.
        if (GraceActive && (next == MonsterState.Chase || next == MonsterState.Capture))
        {
            next = MonsterState.Patrol;
        }

        // A hiding spot is a safe place. The monster may search and inspect it, but it
        // cannot trigger the capture system while the player is inside it.
        if (next == MonsterState.Capture && PlayerStatus.IsHidden)
        {
            if (State == MonsterState.Search) return;
            next = MonsterState.Search;
        }

        MonsterState previous = State;
        if (next != MonsterState.Investigate && next != MonsterState.Search)
            searchAfterRadioInvestigation = false;
        if (previous == MonsterState.Chase) lastChaseDuration = stateTime;

        State = next;
        stateTime = 0f;
        phase = 0;
        timer = 0f;

        if (StateChanged != null) StateChanged(this, previous, next);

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
                searchBudget = searchMaxTime + (alerted ? alertSearchTimeBonus : 0f)
                               + Mathf.Min(lastChaseDuration, 20f) * 0.4f;
                BuildSearchPlan();

                if (previous == MonsterState.Chase)
                {
                    // It lost him: a moment of confusion before it moves.
                    nav.Stop();
                    Play(MonsterAnimator.AnimState.Search);
                    phase = -1;
                    timer = lostPause;
                }
                else
                {
                    MoveToSearchStop();
                }
                break;

            case MonsterState.Scripted:
                Play(MonsterAnimator.AnimState.Idle);
                if (!nav.MoveTo(scriptPosition, nav.walkSpeed * scriptedSpeedFactor))
                {
                    SetState(MonsterState.Patrol); // cannot get there: the scare is cancelled
                }
                break;

            case MonsterState.Capture:
                nav.Stop();
                Play(MonsterAnimator.AnimState.Capture);
                if (Captured != null) Captured(this);
                break;
        }
    }

    void Update()
    {
        if (player == null || !nav.Agent.isOnNavMesh) return;

        DebugInput();
        stateTime += Time.deltaTime;

        // Seeing the player starts the chase from any state except the capture.
        if (!PlayerStatus.IsHidden && PlayerSeenNow && State != MonsterState.Chase && State != MonsterState.Capture)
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
            case MonsterState.Scripted: UpdateScripted(); break;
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

        float minDistance = alerted ? alertMinPatrolDistance : minPatrolDistance;
        bool hasAlertZones = false;
        foreach (MonsterPatrolPoint p in patrolPoints)
        {
            if (p != null && p.alertPatrolZone) { hasAlertZones = true; break; }
        }

        // In alert mode it alternates a lap of the living room with a lap of the other rooms.
        bool fixedAreaPreference = !preferPlayerArea && Time.time < preferUntil;
        bool roomTurn = !fixedAreaPreference && alerted && hasAlertZones && nextAlertRoom;
        bool otherTurn = !fixedAreaPreference && alerted && hasAlertZones && !nextAlertRoom;

        List<MonsterPatrolPoint> candidates = CollectPatrolCandidates(minDistance);
        if (roomTurn || otherTurn)
        {
            candidates.RemoveAll(p => roomTurn ? !p.alertPatrolZone : p.alertPatrolZone);
            if (candidates.Count == 0) candidates = CollectPatrolCandidates(minDistance); // no alternative: use any point
        }

        float speed = alerted ? nav.walkSpeed * alertPatrolSpeedFactor : nav.walkSpeed;

        while (candidates.Count > 0)
        {
            MonsterPatrolPoint chosen = PickWeighted(candidates);

            if (nav.MoveTo(chosen.transform.position, speed))
            {
                currentPoint = chosen;
                if (alerted && hasAlertZones) nextAlertRoom = !chosen.alertPatrolZone;
                return;
            }

            candidates.Remove(chosen); // unreachable: try another one
        }

        // Nothing to go to: stay a moment and try again (also frees the "recent" list).
        recent.Clear();
        phase = 1;
        timer = 1f;
    }

    List<MonsterPatrolPoint> CollectPatrolCandidates(float minDistance)
    {
        List<MonsterPatrolPoint> candidates = new List<MonsterPatrolPoint>();
        foreach (MonsterPatrolPoint p in patrolPoints)
        {
            if (p == null || recent.Contains(p)) continue;
            if (Vector3.Distance(p.transform.position, transform.position) < minDistance) continue;
            if (Time.time < awayUntil && Vector3.Distance(p.transform.position, player.position) < awayDistance) continue;
            candidates.Add(p);
        }
        return candidates;
    }

    // The longer ago a point was visited, the more likely it is chosen: the route keeps changing.
    MonsterPatrolPoint PickWeighted(List<MonsterPatrolPoint> candidates)
    {
        float total = 0f;
        float[] weights = new float[candidates.Count];

        for (int i = 0; i < candidates.Count; i++)
        {
            weights[i] = Mathf.Clamp(Time.time - candidates[i].lastVisitTime, 5f, 150f);
            if (alerted && candidates[i].alertPatrolZone) weights[i] *= 1.5f;

            // A temporary preference biases existing NavMesh patrol points toward the player
            // or a fixed landmark. Movement remains on the existing navigation system.
            if (Time.time < preferUntil)
            {
                Vector3 target = preferPlayerArea ? player.position : preferAreaCenter;
                float d = Vector3.Distance(candidates[i].transform.position, target);
                if (d >= preferMin && d <= preferMax) weights[i] *= preferPlayerArea ? 3f : 8f;
            }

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
            int keep = alerted ? alertAvoidRecent : avoidRecent;
            while (recent.Count > keep) recent.Dequeue();
        }

        if (alerted)
        {
            min *= alertPatrolWaitFactor;
            max *= alertPatrolWaitFactor;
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
                    if (nav.MoveTo(noisePosition, nav.walkSpeed * investigateSpeedFactor)) phase = 1;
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
                if (timer <= 0f)
                {
                    if (searchAfterRadioInvestigation)
                    {
                        searchAfterRadioInvestigation = false;
                        SetState(MonsterState.Search);
                    }
                    else SetState(MonsterState.Patrol);
                }
                break;
        }
    }

    // ---------- Chase ----------

    void UpdateChase()
    {
        // Close enough (both horizontally and vertically) and it has just seen the player: caught.
        Vector3 flat = player.position - transform.position;
        float heightDiff = Mathf.Abs(flat.y);
        flat.y = 0f;
        if (flat.magnitude < captureDistance && heightDiff < 2.2f && Time.time - lastSeenTime < 0.7f)
        {
            SetState(MonsterState.Capture);
            return;
        }

        // Update the route a few times per second, not every frame.
        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f || nav.IsStuck)
        {
            repathTimer = 0.25f;

            // Starts a bit slower and reaches full speed: a fair chance at the beginning.
            float ramp = Mathf.Clamp01(stateTime / Mathf.Max(0.01f, chaseRampTime));
            float speed = nav.runSpeed * Mathf.Lerp(chaseStartFactor, 1f, ramp);

            Vector3 target = ChaseTarget(flat.magnitude, speed);
            Vector3 towerLanding;
            if (nav.TryGetTowerLanding(target, out towerLanding)) target = towerLanding;
            if (!nav.MoveTo(target, speed, 6f) && PlayerSeenNow)
            {
                nav.MoveTo(player.position, speed, 6f); // the predicted point failed: go straight to him
            }
        }

        // It lost the player: it goes where it last saw the player and searches there.
        float grace = alerted ? alertLoseSightTime : loseSightTime;
        if (!PlayerSeenNow && Time.time - lastSeenTime > grace)
        {
            SetState(MonsterState.Search);
        }
    }

    // Where to run to: where the player is going to be soon (while he is in sight), or where he was last seen.
    Vector3 ChaseTarget(float distance, float speed)
    {
        if (!PlayerSeenNow) return lastKnownPosition;

        Vector3 velocity = playerController != null ? playerController.velocity : Vector3.zero;
        velocity.y = 0f;

        float lead = Mathf.Min(leadTime, distance / Mathf.Max(0.1f, speed));
        return player.position + velocity * lead;
    }

    // ---------- Search ----------

    void BuildSearchPlan()
    {
        searchPlan.Clear();
        searchIndex = 0;

        float radius = searchRadius + (alerted ? alertSearchRadiusBonus : 0f);
        int points = searchPoints + (alerted ? alertSearchExtraPoints : 0);
        int spots = hideSpotsToCheck + (alerted ? alertHideSpotsExtra : 0);

        // Only the monster that actually saw the player go into a hiding place knows where he is.
        bool sawMe = PlayerStatus.MonsterSawEntering
                     && (PlayerStatus.SawBrain == null || PlayerStatus.SawBrain == this);

        Vector3 center = hasKnownPosition ? lastKnownPosition : transform.position;
        AddSearchStop(center, null);

        // Alert mode: revisit the last known position and its immediate surroundings more often.
        if (alerted && hasKnownPosition)
        {
            for (int i = 0; i < alertSearchExtraPoints; i++)
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * radius * 0.6f;
                    NavMeshHit nearHit;
                    if (!NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out nearHit, 2f, NavMesh.AllAreas)) continue;
                    AddSearchStop(nearHit.position, null);
                    break;
                }
            }
        }

        // Where the player was heading when it lost him.
        if (lastKnownVelocity.sqrMagnitude > 0.5f)
        {
            Vector3 ahead = center + lastKnownVelocity.normalized * 9f;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(ahead, out hit, 4f, NavMesh.AllAreas)) AddSearchStop(hit.position, null);
        }

        // Hiding places near there. If it saw the player go into one, that one comes first.
        List<Transform> near = new List<Transform>();
        foreach (Transform spot in hideSpots)
        {
            if (spot == null) continue;
            if (Vector3.Distance(spot.position, center) <= radius * 1.6f) near.Add(spot);
        }

        near.Sort((a, b) => Vector3.Distance(a.position, center).CompareTo(Vector3.Distance(b.position, center)));

        mustInspect = null;
        Transform enteredSpot = null;

        if (sawMe)
        {
            Transform entered = null;
            float best = float.MaxValue;
            foreach (Transform spot in hideSpots)
            {
                if (spot == null) continue;
                float d = Vector3.Distance(spot.position, PlayerStatus.HideSpotPosition);
                if (d < best) { best = d; entered = spot; }
            }

            if (entered != null)
            {
                enteredSpot = entered;
                near.Remove(entered);
                near.Insert(0, entered);
            }
        }

        for (int i = 0; i < near.Count && i < spots + (sawMe ? 1 : 0); i++)
        {
            Vector3 approach;
            if (FindApproach(near[i], out approach)) AddSearchStop(approach, near[i]);
        }

        // It saw him go in: it goes straight to that hiding place (before anything else), and it will not
        // give up until it has opened it, however far away it is by the walking route.
        if (enteredSpot != null)
        {
            for (int i = 0; i < searchPlan.Count; i++)
            {
                if (searchPlan[i].hideSpot != enteredSpot) continue;

                SearchStop first = searchPlan[i];
                searchPlan.RemoveAt(i);
                searchPlan.Insert(0, first);
                mustInspect = enteredSpot;
                break;
            }
        }

        // A few random places around.
        for (int i = 0; i < points; i++)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
                NavMeshHit hit;
                if (NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out hit, 2f, NavMesh.AllAreas))
                {
                    AddSearchStop(hit.position, null);
                    break;
                }
            }
        }
    }

    // Where the monster stands to open a hiding place: a point of the NavMesh in front of it (or at its sides, or
    // the nearest one) that the monster can really walk to. The nearest point alone may be on the other side of a
    // wall, or on a little island that cannot be reached.
    bool FindApproach(Transform spot, out Vector3 approach)
    {
        Vector3[] candidates =
        {
            spot.position + spot.forward * 3f,
            spot.position + spot.right * 3f,
            spot.position - spot.right * 3f,
            spot.position - spot.forward * 3f,
            spot.position
        };

        foreach (Vector3 c in candidates)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(c, out hit, 4f, NavMesh.AllAreas)) continue;
            if (Vector3.Distance(hit.position, spot.position) > 6f) continue;

            NavMeshPath path = new NavMeshPath();
            if (nav.Agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
            {
                approach = hit.position;
                return true;
            }
        }

        approach = Vector3.zero;
        return false;
    }

    // What the last search plan was (for the behavior tests and for debugging).
    public string DescribeSearch()
    {
        string text = "search plan (" + searchPlan.Count + " stops, stopped at " + searchIndex + "): ";

        for (int i = 0; i < searchPlan.Count; i++)
        {
            SearchStop stop = searchPlan[i];
            text += "[" + i + (stop.hideSpot != null ? " hide:" + stop.hideSpot.name : "") + " "
                    + stop.position.x.ToString("0") + "," + stop.position.z.ToString("0") + "] ";
        }

        return text + " mustInspect=" + (mustInspect != null ? mustInspect.name : "no");
    }

    void AddSearchStop(Vector3 position, Transform hideSpot)
    {
        SearchStop stop = new SearchStop();
        stop.position = position;
        stop.hideSpot = hideSpot;
        searchPlan.Add(stop);
    }

    void MoveToSearchStop()
    {
        while (searchIndex < searchPlan.Count)
        {
            Play(MonsterAnimator.AnimState.Idle);
            float speed = nav.walkSpeed * searchSpeedFactor * (alerted ? alertSearchSpeedFactor : 1f);
            if (nav.MoveTo(searchPlan[searchIndex].position, speed)) { phase = 0; return; }
            searchIndex++; // unreachable: skip it
        }

        SetState(MonsterState.Patrol); // nothing left to check
    }

    void UpdateSearch()
    {
        bool mustFinish = mustInspect != null && stateTime < searchBudget + 45f;
        if (stateTime > searchBudget && !mustFinish)
        {
            SetState(MonsterState.Patrol);
            return;
        }

        if (phase == -1) // confused for a moment after losing the player
        {
            timer -= Time.deltaTime;
            if (timer <= 0f) MoveToSearchStop();
            return;
        }

        SearchStop stop = searchPlan[Mathf.Min(searchIndex, searchPlan.Count - 1)];

        if (phase == 0) // walking to the stop
        {
            if (nav.IsStuck) { searchIndex++; MoveToSearchStop(); }
            else if (nav.Arrived)
            {
                phase = 1;
                inspected = false;
                timer = stop.hideSpot != null
                    ? UnityEngine.Random.Range(hideSpotWait.x, hideSpotWait.y)   // it stays a while by a hiding place
                    : UnityEngine.Random.Range(searchLookTime.x, searchLookTime.y);
                Play(MonsterAnimator.AnimState.Search);
            }
        }
        else            // looking around (or at the hiding place)
        {
            if (stop.hideSpot != null)
            {
                FaceTowards(stop.hideSpot.position, 200f);

                // Halfway through, it inspects the hiding place. Hiding remains safe;
                // the search continues and the player can be detected after leaving it.
                if (!inspected && timer < hideSpotWait.x * 0.5f)
                {
                    inspected = true;
                    if (stop.hideSpot == mustInspect) mustInspect = null;
                }
            }

            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                searchIndex++;
                MoveToSearchStop();
            }
        }
    }

    // ---------- Scripted (scares, driven by the ScareDirector) ----------

    public bool ScriptedActive { get { return State == MonsterState.Scripted; } }
    public bool ScriptedArrived { get { return State == MonsterState.Scripted && phase >= 1; } }

    // Goes to 'position', stays there 'stay' seconds looking at 'lookAt' (or at the player) and then leaves.
    // With 'ambush' it starts a chase if the player comes too close. Only possible while patrolling.
    public bool BeginScripted(Vector3 position, float stay, Vector3 lookAt, bool followPlayer, bool ambush)
    {
        if (GraceActive || State != MonsterState.Patrol) return false;

        scriptPosition = position;
        scriptLookAt = lookAt;
        scriptFollowPlayer = followPlayer;
        scriptAmbush = ambush;
        scriptStay = stay;

        SetState(MonsterState.Scripted);
        return State == MonsterState.Scripted;
    }

    // Ends the scare. 'awayFromPlayer': it disappears, patrolling far from the player for a while.
    public void EndScripted(bool awayFromPlayer)
    {
        if (State != MonsterState.Scripted) return;

        if (awayFromPlayer)
        {
            awayUntil = Time.time + 25f;
            recent.Clear();
        }

        SetState(MonsterState.Patrol);
    }

    // For the next 'seconds' the patrol prefers points between 'min' and 'max' units from the player.
    public void PreferPlayerArea(float min, float max, float seconds)
    {
        if (GraceActive) return;

        preferPlayerArea = true;
        preferMin = min;
        preferMax = max;
        preferUntil = Time.time + seconds;
    }

    // For a key-triggered alert, bias patrol toward an existing point near the entrance.
    // This does not teleport the monster or alter its NavMesh pathing.
    public void PreferPatrolArea(Vector3 center, float min, float max, float seconds)
    {
        preferPlayerArea = false;
        preferAreaCenter = center;
        preferMin = min;
        preferMax = max;
        preferUntil = Time.time + seconds;

        if (State == MonsterState.Patrol && nav != null)
            StartPatrolMove();
    }

    void UpdateScripted()
    {
        if (phase == 0) // going there
        {
            if (nav.IsStuck) { SetState(MonsterState.Patrol); return; }

            if (nav.Arrived)
            {
                phase = 1;
                timer = scriptStay;
                Play(MonsterAnimator.AnimState.Idle); // it stands still and watches
            }
            return;
        }

        // Standing there, looking.
        FaceTowards(scriptFollowPlayer ? player.position : scriptLookAt, 110f);

        if (scriptAmbush)
        {
            Vector3 flat = player.position - transform.position;
            flat.y = 0f;

            if (flat.magnitude < ambushDistance && !PlayerStatus.IsHidden && PlayerInSight())
            {
                ReportPlayerSeen(player.position); // too close: it jumps on him (the chase starts)
                return;
            }
        }

        timer -= Time.deltaTime;
        if (timer <= 0f) EndScripted(true);
    }

    bool PlayerInSight()
    {
        Vector3 eye = transform.position + Vector3.up * 2.9f;
        RaycastHit hit;

        if (Physics.Linecast(eye, player.position, out hit, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.collider.GetComponentInParent<PlayerMovement>() != null;
        }

        return true;
    }

    // Forgets everything and goes back to patrolling. Used by the behavior tests (MonsterBehaviorTests).
    public void ResetToPatrol()
    {
        hasKnownPosition = false;
        lastSeenTime = -999f;
        lastKnownVelocity = Vector3.zero;
        awayUntil = 0f;
        preferUntil = 0f;
        alerted = false;
        nextAlertRoom = true;
        searchAfterRadioInvestigation = false;
        recent.Clear();
        graceUntil = 0f; // test helper: behaviour tests need normal detection immediately
        SetState(MonsterState.Patrol);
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
        if (PauseMenu.IsOpen || !showDebug) return;

        string text = "Monstruo: " + State + (GraceActive ? "  (inicio protegido)" : "")
                      + (alerted ? "  (alerta por la llave)" : "");
        if (State == MonsterState.Search && searchPlan.Count > 0)
        {
            text += "  parada " + Mathf.Min(searchIndex + 1, searchPlan.Count) + "/" + searchPlan.Count
                    + "  tiempo " + stateTime.ToString("0") + "/" + searchBudget.ToString("0") + " s";
        }
        if (State == MonsterState.Chase) text += "  " + stateTime.ToString("0.0") + " s";
        if (nav != null && nav.IsOpeningDoor) text += "  (abriendo una puerta)";
        if (debugSeePlayer) text += "  (viendo al jugador)";

        // A different vertical slot per monster so the texts do not overlap in level 2.
        float top = 10f + debugIndex * 46f;
        GUI.Label(new Rect(10, top, 620, 24), text);
        GUI.Label(new Rect(10, top + 20f, 620, 24), "N = ruido junto al jugador   C = ver al jugador (activar/desactivar)");
    }
}
