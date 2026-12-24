using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Plans the scares so that the monster creates fear and uncertainty without ever being unfair.
// It does NOT teleport the monster and it does NOT cheat: it only asks the real monster (MonsterBrain) to walk to
// a place and stand there, and the senses and the chase work as always. Four kinds of scare, never the same one
// twice in a row:
//   Door ajar   a door of the bedroom, the study or the bathroom is left open a crack from inside; the monster
//               stands behind it, in the dark, breathing. If the player comes close it jumps on him.
//   Glimpse     the monster walks into the player's view far away (at the end of a hallway) and, after he has
//               seen it for a moment, it turns and disappears, patrolling far from him for a while.
//   Watch       the monster stands still in a dark room near the player's way, staring at him. Nothing happens
//               unless he gets too close (ambush).
//   Prowl       for a minute the patrol prefers the rooms around the player, without showing itself: the
//               steps, breathing and growls get closer and farther, but he never knows where it is.
// Guarantees: no scare in the first seconds, a long calm after every scare and after every chase, no scare while
// the player is hidden or the monster is doing something else, a time limit for each scare, and any chase,
// noise or capture cancels it at once.
// Put it on the "GameFlow" object. In the Editor, B asks for a scare right now (to test them).
// (The monster is moved only by the brain: this script never touches its position.)
public class ScareDirector : MonoBehaviour
{
    [Header("Pacing")]
    public float firstScareDelay = 35f;
    public Vector2 scareInterval = new Vector2(55f, 95f);
    [Tooltip("Calm after a chase: no scares for this long.")]
    public float calmAfterChase = 70f;
    public float maxScareTime = 26f;
    [Tooltip("The forest (level 2) has no bedroom/study/bathroom doors: turn this off there.")]
    public bool allowDoorAjar = true;

    [Header("Where the scares can happen (distance to the player, in world units)")]
    public Vector2 doorRange = new Vector2(10f, 34f);
    public Vector2 glimpseRange = new Vector2(16f, 42f);
    public Vector2 watchRange = new Vector2(12f, 30f);

    [Header("Glimpse")]
    [Tooltip("It disappears after the player has seen it for this long.")]
    public float glimpseSeenTime = 1.6f;

    private enum Kind { DoorAjar, Glimpse, Watch, Prowl }

    private MonsterBrain[] brains;
    private MonsterBrain brain;          // the monster that performs the current scare
    private MonsterNavigation nav;
    private Transform player;
    private Door[] doors;
    private MonsterPatrolPoint[] points; // the patrol points of 'brain'

    private float nextScare;
    private float lastChaseTime = -999f;
    private bool active;
    private Kind current;
    private Kind? last;
    private float activeStart;
    private Door activeDoor;
    private bool ajarDone;
    private float seenTimer;
    private bool forceNow;
    private float nextBrainRefresh;

    void Start()
    {
        brains = FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;

        doors = FindObjectsByType<Door>(FindObjectsSortMode.None);

        nextScare = Time.time + firstScareDelay + Random.Range(0f, 20f);

        foreach (MonsterBrain candidate in brains) candidate.StateChanged += OnBrainState;
    }

    void OnDestroy()
    {
        if (brains == null) return;

        foreach (MonsterBrain candidate in brains)
        {
            if (candidate != null) candidate.StateChanged -= OnBrainState;
        }
    }

    void OnBrainState(MonsterBrain source, MonsterBrain.MonsterState previous, MonsterBrain.MonsterState next)
    {
        if (next == MonsterBrain.MonsterState.Chase) lastChaseTime = Time.time;

        // Anything but a calm patrol cancels the scare in progress (only if it is the monster
        // that was performing it: another monster chasing does not cancel a scripted scare).
        if (active && source == brain && next != MonsterBrain.MonsterState.Scripted && next != MonsterBrain.MonsterState.Patrol)
        {
            active = false;
            nextScare = Time.time + (next == MonsterBrain.MonsterState.Chase ? calmAfterChase : Random.Range(scareInterval.x, scareInterval.y));
        }
    }

    // Keeps the subscription list in sync with the monsters that are awake right now.
    void RefreshBrains()
    {
        MonsterBrain[] current = FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        foreach (MonsterBrain old in brains)
        {
            if (old == null) continue;

            bool stillThere = false;
            foreach (MonsterBrain candidate in current)
            {
                if (candidate == old) { stillThere = true; break; }
            }

            if (!stillThere) old.StateChanged -= OnBrainState;
        }

        foreach (MonsterBrain candidate in current)
        {
            bool known = false;
            foreach (MonsterBrain old in brains)
            {
                if (candidate == old) { known = true; break; }
            }

            if (!known) candidate.StateChanged += OnBrainState;
        }

        brains = current;
    }

    void Update()
    {
        if (player == null || CaptureSequence.InProgress) return;

        // In the forest the third monster wakes up when the radio is used: add it to the list so
        // its chases pause the scares and it can perform them too.
        if (Time.time >= nextBrainRefresh)
        {
            nextBrainRefresh = Time.time + 2f;
            RefreshBrains();
        }

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.B)) forceNow = true;
#endif

        if (active)
        {
            UpdateActive();
            return;
        }

        bool due = Time.time >= nextScare || forceNow;
        if (!due) return;

        // Conditions: a calm patrol, nobody hidden, and a long time since the last chase.
        if (PlayerStatus.IsHidden) { forceNow = false; return; }
        if (Time.time - lastChaseTime <= calmAfterChase && !forceNow) return;

        MonsterBrain chosen = PickBrain();
        if (chosen == null) { forceNow = false; return; }

        forceNow = false;
        StartScare(chosen);
    }

    // A monster that is calmly patrolling and can really do a scripted scare.
    MonsterBrain PickBrain()
    {
        List<MonsterBrain> candidates = new List<MonsterBrain>();

        foreach (MonsterBrain candidate in brains)
        {
            if (candidate == null || candidate.enabled == false) continue;
            if (candidate.State != MonsterBrain.MonsterState.Patrol) continue;
            if (candidate.GraceActive) continue;
            if (candidate.Navigation == null) continue;
            candidates.Add(candidate);
        }

        return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
    }

    // ---------- Choosing and starting a scare ----------

    void StartScare(MonsterBrain chosen)
    {
        brain = chosen;
        nav = chosen.Navigation;
        points = chosen.PatrolPoints;
        if (points == null) points = new MonsterPatrolPoint[0];

        Door ajarDoor = null;
        MonsterPatrolPoint ajarRoom = allowDoorAjar ? FindAjarDoor(out ajarDoor) : null;
        MonsterPatrolPoint glimpse = FindPoint(glimpseRange, true, 60f);
        MonsterPatrolPoint watch = FindPoint(watchRange, false, 70f);

        List<Kind> options = new List<Kind>();
        if (ajarRoom != null) { options.Add(Kind.DoorAjar); options.Add(Kind.DoorAjar); options.Add(Kind.DoorAjar); }
        if (glimpse != null) { options.Add(Kind.Glimpse); options.Add(Kind.Glimpse); options.Add(Kind.Glimpse); }
        if (watch != null) { options.Add(Kind.Watch); options.Add(Kind.Watch); options.Add(Kind.Watch); }
        options.Add(Kind.Prowl); options.Add(Kind.Prowl);

        // Never the same one twice in a row (unless nothing else is possible).
        if (last.HasValue && options.Exists(k => k != last.Value)) options.RemoveAll(k => k == last.Value);

        Kind kind = options[Random.Range(0, options.Count)];
        bool started = false;

        switch (kind)
        {
            case Kind.DoorAjar:
                started = brain.BeginScripted(ajarRoom.transform.position, 9f, ajarDoor.ClosedCenter, false, true);
                activeDoor = ajarDoor;
                ajarDone = false;
                if (started) Debug.Log("[Susto] Puerta entreabierta: " + ajarDoor.name + " (" + ajarRoom.name + ")");
                break;

            case Kind.Glimpse:
                started = brain.BeginScripted(glimpse.transform.position, 4f, player.position, true, false);
                seenTimer = 0f;
                if (started) Debug.Log("[Susto] Vistazo al fondo: " + glimpse.name);
                break;

            case Kind.Watch:
                started = brain.BeginScripted(watch.transform.position, 11f, player.position, true, true);
                if (started) Debug.Log("[Susto] Vigila desde la oscuridad: " + watch.name);
                break;

            case Kind.Prowl:
                brain.PreferPlayerArea(12f, 34f, 75f);
                Debug.Log("[Susto] Ronda cerca del jugador durante un minuto");
                last = Kind.Prowl;
                nextScare = Time.time + Random.Range(scareInterval.x, scareInterval.y);
                return;
        }

        if (!started)
        {
            nextScare = Time.time + 10f; // could not do it now: try again soon
            return;
        }

        current = kind;
        active = true;
        activeStart = Time.time;
    }

    // A door of a room whose door is far enough from the player, and the room's patrol point behind it.
    MonsterPatrolPoint FindAjarDoor(out Door door)
    {
        door = null;
        List<Door> candidates = new List<Door>();
        List<MonsterPatrolPoint> rooms = new List<MonsterPatrolPoint>();

        foreach (Door d in doors)
        {
            if (d == null || d.IsOpen) continue;

            MonsterPatrolPoint room = RoomBehind(d);
            if (room == null) continue;

            float dist = Flat(d.ClosedCenter, player.position);
            if (dist < doorRange.x || dist > doorRange.y) continue;
            if (Flat(room.transform.position, player.position) < 9f) continue; // the player is in that room
            if (Flat(nav.transform.position, player.position) < 14f) continue;

            if (PathLength(room.transform.position) > 80f) continue;

            candidates.Add(d);
            rooms.Add(room);
        }

        if (candidates.Count == 0) return null;

        int i = Random.Range(0, candidates.Count);
        door = candidates[i];
        return rooms[i];
    }

    // The patrol point of the room a door belongs to: Door_Bedroom -> "Dormitorio", Door_Study -> "Estudio",
    // Door_Bathroom -> "Bano" (the names that SetupMonsterBrain gives them).
    MonsterPatrolPoint RoomBehind(Door door)
    {
        string wanted = null;
        if (door.name.Contains("Bedroom")) wanted = "Dormitorio";
        else if (door.name.Contains("Study")) wanted = "Estudio";
        else if (door.name.Contains("Bathroom")) wanted = "Bano";
        if (wanted == null) return null;

        foreach (MonsterPatrolPoint p in points)
        {
            if (p != null && p.name == wanted) return p;
        }
        return null;
    }

    // A patrol point at a distance from the player; with 'inView' it must have a clear line to him.
    MonsterPatrolPoint FindPoint(Vector2 range, bool inView, float maxPath)
    {
        List<MonsterPatrolPoint> candidates = new List<MonsterPatrolPoint>();
        Vector3 eye = player.position + Vector3.up * 1.4f;

        foreach (MonsterPatrolPoint p in points)
        {
            if (p == null) continue;

            float dist = Flat(p.transform.position, player.position);
            if (dist < range.x || dist > range.y) continue;
            if (Flat(nav.transform.position, player.position) < 14f) continue;

            if (inView)
            {
                // The player has to be able to see that place (a hallway, a big room).
                Vector3 target = p.transform.position + Vector3.up * 1.6f;
                if (Physics.Linecast(eye, target, ~0, QueryTriggerInteraction.Ignore)) continue;
            }

            if (PathLength(p.transform.position) > maxPath) continue;
            candidates.Add(p);
        }

        return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
    }

    // ---------- While a scare is going on ----------

    void UpdateActive()
    {
        // It ended (or was cancelled) by itself.
        if (!brain.ScriptedActive)
        {
            EndScare();
            return;
        }

        if (Time.time - activeStart > maxScareTime)
        {
            brain.EndScripted(true);
            EndScare();
            return;
        }

        if (current == Kind.DoorAjar && !ajarDone && brain.ScriptedArrived && activeDoor != null)
        {
            // It is behind the door now: it pushes it open a crack, and the wood groans.
            activeDoor.SetAjar(0.28f);
            ProceduralSounds.PlayAt(ProceduralSounds.Creak(), activeDoor.ClosedCenter, 0.7f * AudioSettingsController.SfxScale, 40f);
            ajarDone = true;
        }

        if (current == Kind.Glimpse)
        {
            // Once the player has seen it for a moment, it turns away and disappears.
            if (PlayerSeesMonster() && Flat(nav.transform.position, player.position) > 10f) seenTimer += Time.deltaTime;
            else seenTimer = Mathf.Max(0f, seenTimer - Time.deltaTime);

            if (seenTimer >= glimpseSeenTime)
            {
                brain.EndScripted(true);
                EndScare();
            }
        }
    }

    void EndScare()
    {
        active = false;
        last = current;
        nextScare = Time.time + Random.Range(scareInterval.x, scareInterval.y);

        brain = null;
        nav = null;
        points = null;
    }

    // ---------- Helpers ----------

    // Is the monster on the player's screen and not hidden behind something?
    bool PlayerSeesMonster()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        Collider body = brain.GetComponent<Collider>();
        if (body == null) return false;

        if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(cam), body.bounds)) return false;

        Vector3 head = brain.transform.position + Vector3.up * 2.8f;
        RaycastHit hit;
        if (Physics.Linecast(cam.transform.position, head, out hit, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.collider.GetComponentInParent<MonsterBrain>() != null;
        }

        return true;
    }

    float PathLength(Vector3 target)
    {
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(target, out hit, 3f, NavMesh.AllAreas)) return float.MaxValue;

        NavMeshPath path = new NavMeshPath();
        if (!nav.Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return float.MaxValue;

        float length = 0f;
        for (int i = 0; i < path.corners.Length - 1; i++) length += Vector3.Distance(path.corners[i], path.corners[i + 1]);
        return length;
    }

    static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
