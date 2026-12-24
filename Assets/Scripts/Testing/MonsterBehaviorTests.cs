#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Automatic behavior tests of the monster (stage 8). They run inside Play Mode of the Editor (this file does not
// exist in a build), with the time sped up, using the REAL monster, senses, brain, doors and NavMesh of the scene.
// Start them from the menu: Tools > Escape > Run Monster Behavior Tests (do not touch the keyboard or the mouse
// while they run: about 4 minutes). The report goes to the Console and to docs/monster_behavior_report.txt.
//
//   1. Patrol    does it visit many places, with a varied route, without getting stuck?
//   2. Senses    how long does it take to notice the player at different distances, in the dark and with the
//                flashlight, from behind, through a wall, hidden?
//   3. Chase     chase -> search -> patrol when it loses the player
//   4. Hiding    it finds a player it saw go in, and it does NOT find one it did not see go in
//   5. Escape    a running player with the monster 8 units behind: can he get away on a long run?
public class MonsterBehaviorTests : MonoBehaviour
{
    const string Flag = "EscapeRunBehaviorTests";
    const float SimSpeed = 5f;

    public static void RequestRun()
    {
        SessionState.SetBool(Flag, true);
        EditorApplication.isPlaying = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        SessionState.SetBool(Flag, false);
        new GameObject("MonsterBehaviorTests").AddComponent<MonsterBehaviorTests>();
    }

    private enum Mode { Front, Behind, Wall, Hidden }

    private struct DetectCase
    {
        public string label; public float distance; public bool lit; public Mode mode;
        public float expectWithin; // seconds; 0 or less = it should NOT notice the player at all
        public DetectCase(string label, float distance, bool lit, Mode mode, float expectWithin)
        { this.label = label; this.distance = distance; this.lit = lit; this.mode = mode; this.expectWithin = expectWithin; }
    }

    private readonly StringBuilder report = new StringBuilder();
    private int passes, warnings, failures;

    private MonsterBrain brain;
    private MonsterNavigation nav;
    private MonsterSenses senses;
    private PlayerMovement movement;
    private CharacterController controller;
    private Light flashlight;
    private MonsterPatrolPoint[] points;
    private Transform[] hideSpots;
    private Door[] doors;

    private readonly List<string> stateLog = new List<string>();
    private float stateLogStart;

    IEnumerator Start()
    {
        yield return null;
        yield return null;
        yield return StartCoroutine(RunAll());
    }

    // ================================================================ the whole run

    IEnumerator RunAll()
    {
        report.AppendLine("=== Monster behavior tests ===");
        report.AppendLine("(simulated time, sped up x" + SimSpeed + ")");

        if (!Setup())
        {
            Finish();
            yield break;
        }

        Time.timeScale = SimSpeed;
        AudioListener.volume = 0f;

        yield return StartCoroutine(Safe(TestPatrol(), "Patrol"));
        yield return StartCoroutine(Safe(TestSenses(), "Senses"));
        yield return StartCoroutine(Safe(TestChaseAndSearch(), "Chase and search"));
        yield return StartCoroutine(Safe(TestHiding(), "Hiding"));
        yield return StartCoroutine(Safe(TestEscape(), "Escape"));

        Finish();
    }

    // Runs a test and reports an exception instead of stopping everything.
    IEnumerator Safe(IEnumerator test, string name)
    {
        while (true)
        {
            bool more;
            try { more = test.MoveNext(); }
            catch (System.Exception e)
            {
                Fail("Test '" + name + "' crashed: " + e.GetType().Name + ": " + e.Message);
                yield break;
            }

            if (!more) yield break;
            yield return test.Current;
        }
    }

    bool Setup()
    {
        brain = FindFirstObjectByType<MonsterBrain>();
        movement = FindFirstObjectByType<PlayerMovement>();

        if (brain == null || movement == null)
        {
            Fail("There is no monster with a brain, or no player, in the scene.");
            return false;
        }

        nav = brain.GetComponent<MonsterNavigation>();
        senses = brain.GetComponent<MonsterSenses>();
        controller = movement.GetComponent<CharacterController>();
        flashlight = movement.GetComponentInChildren<Light>(true);
        points = FindObjectsByType<MonsterPatrolPoint>(FindObjectsSortMode.None);
        doors = FindObjectsByType<Door>(FindObjectsSortMode.None);

        List<Transform> spots = new List<Transform>();
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("HideSpot")) spots.Add(t);
        }
        hideSpots = spots.ToArray();

        if (nav == null || senses == null || controller == null || points.Length < 4)
        {
            Fail("Missing parts: navigation " + (nav != null) + ", senses " + (senses != null)
                 + ", controller " + (controller != null) + ", patrol points " + points.Length + ".");
            return false;
        }

        // The tests take control: nobody plays, nothing scares, nothing ends the level.
        movement.enabled = false;
        ScareDirector director = FindFirstObjectByType<ScareDirector>();
        if (director != null) director.enabled = false;
        CaptureSequence capture = FindFirstObjectByType<CaptureSequence>();
        if (capture != null) capture.enabled = false;
        CameraViewSwitch view = FindFirstObjectByType<CameraViewSwitch>();
        if (view != null) view.enabled = false;

        brain.releaseAfterCapture = true;
        brain.showDebug = false;
        nav.Agent.enabled = true;

        // The flashlight: the player carries it and the test turns the light on and off by hand.
        PlayerItems items = movement.GetComponent<PlayerItems>();
        if (items != null) items.Add("Linterna");
        FlashlightController controllerOfLight = movement.GetComponentInChildren<FlashlightController>(true);
        if (controllerOfLight != null) controllerOfLight.enabled = false;
        if (flashlight != null) flashlight.enabled = false;

        report.AppendLine("Patrol points: " + points.Length + ", hiding places: " + hideSpots.Length + ", doors: " + doors.Length);
        return true;
    }

    void Finish()
    {
        report.AppendLine();
        report.AppendLine("SUMMARY: " + passes + " ok, " + warnings + " warnings, " + failures + " failures.");

        Time.timeScale = 1f;
        AudioListener.volume = 1f;

        string text = report.ToString();
        Debug.Log(text);

        try
        {
            string folder = Path.Combine(Application.dataPath, "..", "docs");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "monster_behavior_report.txt"), text);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Could not write the report file: " + e.Message);
        }

        EditorApplication.isPlaying = false;
    }

    // ================================================================ 1. patrol

    IEnumerator TestPatrol()
    {
        report.AppendLine();
        report.AppendLine("--- 1. Patrol (240 s) ---");

        // Nothing disturbs it: the senses are off and the player is hidden in a far corner.
        senses.enabled = false;
        PlayerStatus.IsHidden = true;
        Teleport(new Vector3(-20f, 0f, -8f));

        brain.enabled = true;
        PlaceMonster(points[0].transform.position, 0f);
        brain.ResetToPatrol();

        List<string> visited = new List<string>();
        string lastVisited = null;
        int stuck = 0;
        bool wasStuck = false;

        float t = 0f;
        while (t < 240f)
        {
            yield return new WaitForSeconds(0.5f);
            t += 0.5f;

            foreach (MonsterPatrolPoint p in points)
            {
                if (nav.Speed < 0.3f && Flat(nav.transform.position, p.transform.position) < 2.4f && p.name != lastVisited)
                {
                    visited.Add(p.name);
                    lastVisited = p.name;
                }
            }

            if (nav.IsStuck && !wasStuck) stuck++;
            wasStuck = nav.IsStuck;
        }

        HashSet<string> distinct = new HashSet<string>(visited);
        int openDoors = 0;
        foreach (Door d in doors) if (d != null && d.IsOpen) openDoors++;

        // A repeated sequence of three places means a fixed route.
        int repeatedTriples = 0;
        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i + 2 < visited.Count; i++)
        {
            string key = visited[i] + ">" + visited[i + 1] + ">" + visited[i + 2];
            if (!seen.Add(key)) repeatedTriples++;
        }

        report.AppendLine("Visited " + visited.Count + " stops, " + distinct.Count + " different places of " + points.Length
                          + ". Route: " + string.Join(" > ", visited));
        report.AppendLine("Times stuck: " + stuck + ". Doors it opened: " + openDoors + " of " + doors.Length + ". Repeated 3-place sequences: " + repeatedTriples);

        Judge(distinct.Count >= 8, distinct.Count >= 5, "Patrol covers the house: " + distinct.Count + " different places in 240 s (expected 8 or more).");
        Judge(stuck == 0, stuck == 1, "Patrol does not get stuck: " + stuck + " time(s) (expected 0).");
        Judge(repeatedTriples <= 1, repeatedTriples <= 3, "Patrol route changes: " + repeatedTriples + " repeated 3-place sequence(s) (expected 1 or fewer).");

        PlayerStatus.IsHidden = false;
    }

    // ================================================================ 2. senses

    IEnumerator TestSenses()
    {
        report.AppendLine();
        report.AppendLine("--- 2. Senses: time to notice a player who stands still, in front of the monster ---");

        // Only the senses work: the brain does not move the monster while it is measured.
        senses.enabled = true;
        brain.enabled = false;

        DetectCase[] cases =
        {
            new DetectCase("dark, 4 m in front", 4f, false, Mode.Front, 4f),
            new DetectCase("dark, 8 m in front", 8f, false, Mode.Front, 12f),
            new DetectCase("dark, 10 m in front (near its limit of 12 m)", 10f, false, Mode.Front, 30f),
            new DetectCase("dark, 16 m in front (too far in the dark)", 16f, false, Mode.Front, 0f),
            new DetectCase("flashlight, 8 m in front", 8f, true, Mode.Front, 8f),
            new DetectCase("flashlight, 16 m in front", 16f, true, Mode.Front, 20f),
            new DetectCase("flashlight, 20 m in front (near its limit of 24 m)", 20f, true, Mode.Front, 30f),
            new DetectCase("flashlight, 32 m in front (too far)", 32f, true, Mode.Front, 0f),
            new DetectCase("dark, 8 m BEHIND it", 8f, false, Mode.Behind, 0f),
            new DetectCase("dark, 3 m behind it (it feels him)", 3f, false, Mode.Behind, 4f),
            new DetectCase("dark, 5 m in front but HIDDEN", 5f, false, Mode.Hidden, 0f),
            new DetectCase("dark, 6 m away but behind a real WALL or door", 6f, false, Mode.Wall, 0f)
        };

        // The patrol leaves doors open at random: close them all so that "a wall or a door" always means a barrier.
        foreach (Door d in doors) if (d != null) d.SetOpen(false);
        yield return new WaitForSeconds(1.5f);

        foreach (DetectCase c in cases)
        {
            // The wall case is tried in several places (a failure may depend on where it is); the others in one.
            List<Placement> spots = FindPlacements(c.distance, c.mode, c.mode == Mode.Wall ? 8 : 1);

            if (spots.Count == 0)
            {
                report.AppendLine("  [n/a] " + c.label + ": no place in the house has room for this test.");
                continue;
            }

            for (int i = 0; i < spots.Count; i++)
            {
                string label = spots.Count > 1 ? c.label + " (spot " + (i + 1) + " of " + spots.Count + ")" : c.label;
                yield return StartCoroutine(RunDetectCase(c, label, spots[i]));
            }
        }

        PlayerStatus.IsHidden = false;
        if (flashlight != null) flashlight.enabled = false;
        brain.enabled = true;
    }

    // Measures how long the senses take to notice the player in one placement.
    IEnumerator RunDetectCase(DetectCase c, string label, Placement spot)
    {
        PlayerStatus.IsHidden = c.mode == Mode.Hidden;
        if (flashlight != null) flashlight.enabled = c.lit;

        PlaceMonster(spot.monster, spot.yaw);
        brain.ResetToPatrol();
        nav.Stop();
        Teleport(spot.player);
        senses.ResetAwareness();

        // Diagnosis for the wall case: what do the three rays of the senses hit, and does any noise arrive?
        string rays = c.mode == Mode.Wall ? DescribeRays(nav.transform.position, movement.transform.position) : null;
        noiseEvents = 0;
        NoiseSystem.NoiseMade += CountNoise;

        float t = 0f, limit = c.mode == Mode.Wall ? 20f : 30f, maxAwareness = 0f;
        bool detected = false;

        while (t < limit)
        {
            yield return null;
            t += Time.deltaTime;
            maxAwareness = Mathf.Max(maxAwareness, senses.Awareness);
            if (senses.Awareness >= 0.999f) { detected = true; break; }
        }

        NoiseSystem.NoiseMade -= CountNoise;

        string result = detected ? "noticed in " + t.ToString("0.0") + " s" : "NOT noticed in " + limit + " s (awareness reached " + maxAwareness.ToString("0.00") + ")";

        if (c.expectWithin <= 0f)
        {
            Judge(!detected, false, label + ": " + result + " (expected: never)");
        }
        else if (detected)
        {
            Judge(t <= c.expectWithin, true, label + ": " + result + " (expected within " + c.expectWithin + " s)");
        }
        else
        {
            Judge(false, false, label + ": " + result + " (expected within " + c.expectWithin + " s)");
        }

        // When the wall case fails, say exactly what happened.
        if (rays != null && detected)
        {
            report.AppendLine("      diagnosis: " + rays + " | noises that reached it: " + noiseEvents
                              + " | sees the player at the end: " + senses.CanSeePlayer
                              + " | monster at " + nav.transform.position + ", player at " + movement.transform.position
                              + " | distance " + Flat(nav.transform.position, movement.transform.position).ToString("0.0"));
        }
    }

    // ================================================================ 3. chase and search

    IEnumerator TestChaseAndSearch()
    {
        report.AppendLine();
        report.AppendLine("--- 3. Chase -> search -> patrol ---");

        senses.enabled = false;   // the test plays the senses
        PlayerStatus.IsHidden = false;
        brain.enabled = true;

        Vector3 monsterPos = Vector3.zero, playerPos = Vector3.zero;
        float yaw = 0f;
        bool found = false;

        foreach (MonsterPatrolPoint basePoint in points)
        {
            monsterPos = basePoint.transform.position;
            if (TryPlacement(monsterPos, 10f, Mode.Front, out playerPos, out yaw)) { found = true; break; }
        }

        if (!found) { report.AppendLine("  [n/a] no place with 10 m of clear sight."); yield break; }

        BeginStateLog();
        PlaceMonster(monsterPos, yaw);
        brain.ResetToPatrol();
        Teleport(playerPos);

        // The monster "sees" him for a second (that starts the chase), then he vanishes far away.
        float t = 0f;
        while (t < 1.2f) { yield return null; t += Time.deltaTime; brain.ReportPlayerSeen(movement.transform.position); }
        Teleport(new Vector3(-20f, 0f, -8f));

        float total = 0f;
        while (total < 60f) { yield return new WaitForSeconds(0.5f); total += 0.5f; }

        EndStateLog();
        report.AppendLine("State changes: " + string.Join("  ", stateLog));

        float chaseAt = TimeOf("Chase"), searchAt = TimeOf("Search"), patrolAfterSearch = TimeOfAfter("Patrol", searchAt);

        Judge(chaseAt >= 0f, false, "It starts the chase when it sees the player.");
        Judge(searchAt >= 0f, false, "It starts to search after losing him"
                                    + (searchAt >= 0f ? " (" + (searchAt - chaseAt).ToString("0.0") + " s after the chase began; expected about 2.5 s after the last sighting)." : "."));
        Judge(patrolAfterSearch >= 0f, false, "It gives up and goes back to patrol"
                                              + (patrolAfterSearch >= 0f ? " after searching " + (patrolAfterSearch - searchAt).ToString("0.0") + " s (expected 10 to 24 s)." : "."));

        if (searchAt >= 0f && patrolAfterSearch >= 0f)
        {
            float d = patrolAfterSearch - searchAt;
            Judge(d >= 8f && d <= 26f, true, "Search duration " + d.ToString("0.0") + " s is within the expected 8 to 26 s.");
        }
    }

    // ================================================================ 4. hiding

    IEnumerator TestHiding()
    {
        report.AppendLine();
        report.AppendLine("--- 4. Hiding ---");

        if (hideSpots.Length < 2) { report.AppendLine("  [n/a] fewer than 2 hiding places."); yield break; }

        senses.enabled = false;
        brain.enabled = true;

        // ---- A: the monster saw him go in. Every hiding place is tried. ----
        float t;

        for (int h = 0; h < hideSpots.Length; h++)
        {
            Transform hs = hideSpots[h];
            MonsterPatrolPoint startA = FarthestByRoute(hs, 12f, 26f);
            Vector3 seenAt = Snap(hs.position + hs.forward * 4f);

            if (startA == null) { report.AppendLine("  [n/a] " + hs.name + ": no patrol point 12-26 m away."); continue; }

            PlayerStatus.IsHidden = false;
            PlayerStatus.MonsterSawEntering = false;
            PlaceMonster(startA.transform.position, 0f);
            brain.ResetToPatrol();
            Teleport(seenAt);

            BeginStateLog();
            t = 0f;
            while (t < 1f) { yield return null; t += Time.deltaTime; brain.ReportPlayerSeen(movement.transform.position); }

            // He ducks into the hiding place and the monster saw it.
            PlayerStatus.IsHidden = true;
            PlayerStatus.HideSpotPosition = hs.position;
            PlayerStatus.MonsterSawEntering = true;
            Teleport(hs.position);

            float captureTime = -1f;
            t = 0f;
            float nextTrace = 5f;
            StringBuilder trace = new StringBuilder();

            while (t < 60f)
            {
                yield return null;
                t += Time.deltaTime;
                if (brain.State == MonsterBrain.MonsterState.Capture) { captureTime = t; break; }

                // Where is the monster every 5 s, and how far from the hiding place?
                if (t >= nextTrace)
                {
                    trace.Append("t" + Mathf.RoundToInt(t) + ":" + Mathf.RoundToInt(Flat(nav.transform.position, hs.position)) + "m "
                                 + (nav.IsStuck ? "STUCK " : ""));
                    nextTrace += 5f;
                }
            }

            EndStateLog();

            string where = hs.name + " (the monster started at " + startA.name + ", " + Mathf.RoundToInt(Flat(startA.transform.position, hs.position))
                           + " m away in a straight line, the farthest by the walking route; he was last seen " + Mathf.RoundToInt(Flat(seenAt, hs.position)) + " m from it)";

            if (captureTime >= 0f) Judge(true, false, "It FINDS a player it saw go into " + where + " after " + captureTime.ToString("0.0") + " s.");
            else
            {
                Judge(false, false, "It did NOT find a player it saw go into " + where + " in 60 s. States: " + string.Join(" ", stateLog));
                report.AppendLine("      diagnosis: " + brain.DescribeSearch());
                report.AppendLine("      distance of the monster to the hiding place over time: " + trace);
            }
        }

        Transform spot = hideSpots[0];

        // ---- B: the monster did not see him go in ----
        brain.ResetToPatrol();
        PlayerStatus.IsHidden = false;
        PlayerStatus.MonsterSawEntering = false;

        MonsterPatrolPoint farPoint = PointAtDistance(spot.position, 32f, 80f);
        if (farPoint == null) { report.AppendLine("  [n/a] no patrol point far from the hiding place for test B."); yield break; }

        MonsterPatrolPoint startB = PointAtDistance(farPoint.transform.position, 12f, 26f);
        PlaceMonster(startB != null ? startB.transform.position : farPoint.transform.position, 0f);
        brain.ResetToPatrol();
        Teleport(farPoint.transform.position);

        t = 0f;
        while (t < 1f) { yield return null; t += Time.deltaTime; brain.ReportPlayerSeen(movement.transform.position); }

        // He runs to the hiding place far away, out of its sight, and hides.
        PlayerStatus.IsHidden = true;
        PlayerStatus.HideSpotPosition = spot.position;
        PlayerStatus.MonsterSawEntering = false;
        Teleport(spot.position);

        bool found = false;
        t = 0f;
        while (t < 50f)
        {
            yield return null;
            t += Time.deltaTime;
            if (brain.State == MonsterBrain.MonsterState.Capture) { found = true; break; }
        }

        Judge(!found, false, "It does NOT find a player it did not see go in (he hid " + Mathf.RoundToInt(Flat(farPoint.transform.position, spot.position))
                             + " m away from where it lost him)" + (found ? " - but it caught him after " + t.ToString("0.0") + " s." : " - 50 s without finding him."));

        PlayerStatus.IsHidden = false;
        PlayerStatus.MonsterSawEntering = false;
    }

    // ================================================================ 5. escape

    IEnumerator TestEscape()
    {
        report.AppendLine();
        report.AppendLine("--- 5. Escape: the player runs, the monster starts 8 m behind ---");

        PlayerStatus.IsHidden = false;
        senses.enabled = true;
        brain.enabled = true;
        if (flashlight != null) flashlight.enabled = false;

        // The old goal (x = 44) belonged to the pre-compact house and is now outside the map. Pick the
        // reachable patrol point that gives the longest walking route from the living-room start instead.
        Vector3 start = Snap(new Vector3(-8f, 0f, 2f));
        Vector3 goal = start;
        NavMeshPath path = new NavMeshPath();
        float pathLength = -1f;

        foreach (MonsterPatrolPoint p in points)
        {
            Vector3 candidate = Snap(p.transform.position);
            NavMeshPath candidatePath = new NavMeshPath();
            if (!NavMesh.CalculatePath(start, candidate, NavMesh.AllAreas, candidatePath)
                || candidatePath.status != NavMeshPathStatus.PathComplete) continue;

            float length = 0f;
            for (int i = 0; i < candidatePath.corners.Length - 1; i++)
                length += Vector3.Distance(candidatePath.corners[i], candidatePath.corners[i + 1]);

            if (length > pathLength)
            {
                pathLength = length;
                goal = candidate;
                path = candidatePath;
            }
        }

        if (pathLength < 20f)
        {
            report.AppendLine("  [n/a] no complete run of at least 20 m in the current layout.");
            yield break;
        }

        // Put the monster behind the player along the first leg of that route, 8 m away.
        Vector3 forward = path.corners.Length > 1 ? path.corners[1] - start : goal - start;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Vector3 monsterStart = Snap(start - forward.normalized * 8f);

        PlaceMonster(monsterStart, 90f);
        brain.ResetToPatrol();
        Teleport(start);

        float runSpeed = 4f * 1.35f; // PlayerMovement speed x PlayerRun multiplier
        PlayerMovement pm = movement;
        if (pm != null) runSpeed = pm.speed * 1.35f;

        int corner = 1;
        float t = 0f, minGap = 999f, gap = 0f;
        bool caught = false, arrived = false;
        controller.enabled = true;

        // At the start the monster has just seen him (one sighting: after that the real senses keep the chase going
        // for as long as it has him in sight), and the player is already running.
        BeginStateLog();
        brain.ReportPlayerSeen(movement.transform.position);

        float nextSample = 1f;
        StringBuilder gaps = new StringBuilder();

        while (t < 80f)
        {
            yield return null;
            t += Time.deltaTime;

            // The player runs along the path.
            if (corner < path.corners.Length)
            {
                Vector3 target = path.corners[corner];
                Vector3 toTarget = target - movement.transform.position;
                toTarget.y = 0f;

                if (toTarget.magnitude < 0.6f) corner++;
                else controller.Move(toTarget.normalized * runSpeed * Time.deltaTime);
            }

            gap = Flat(movement.transform.position, nav.transform.position);
            minGap = Mathf.Min(minGap, gap);

            if (t >= nextSample) { gaps.Append(gap.ToString("0.0")).Append(" "); nextSample += 2f; }

            if (brain.State == MonsterBrain.MonsterState.Capture) { caught = true; break; }
            if (Flat(movement.transform.position, goal) < 2f) { arrived = true; break; }
        }

        EndStateLog();
        report.AppendLine("Run of " + Mathf.RoundToInt(pathLength) + " m at " + runSpeed.ToString("0.0") + " m/s; monster chase speed "
                          + nav.runSpeed.ToString("0.0") + " m/s. Gap every 2 s: " + gaps);
        report.AppendLine("Result: " + (caught ? "CAUGHT after " + t.ToString("0.0") + " s" : arrived ? "reached the goal after " + t.ToString("0.0") + " s without being caught" : "time out")
                          + ". Smallest gap: " + minGap.ToString("0.0") + " m. State changes: " + string.Join("  ", stateLog));

        // Fair: on a long run a player starting 8 m ahead gets away, but the monster keeps closing in.
        Judge(!caught || t > 20f, true, "A long run is not hopeless: " + (caught ? "caught after " + t.ToString("0.0") + " s (expected: not before 20 s)." : "not caught."));
        Judge(minGap > 1f, true, "The monster really chases: smallest gap " + minGap.ToString("0.0") + " m (a gap that stays at 8 m would mean it does not chase).");
        Judge(nav.runSpeed >= runSpeed - 0.01f, true, "The monster is at least as fast as the running player (" + nav.runSpeed.ToString("0.0") + " vs " + runSpeed.ToString("0.0") + " m/s).");
    }

    // ================================================================ placement helpers

    private struct Placement
    {
        public Vector3 monster, player;
        public float yaw;
    }

    // A spot on the NavMesh at distance 'd' from the monster, in front of it (or behind it, or behind a wall).
    // 'yaw' is the direction the monster must face. It tries the 24 directions and takes the first that works.
    bool TryPlacement(Vector3 monsterPos, float d, Mode mode, out Vector3 playerPos, out float yaw)
    {
        for (int k = 0; k < 24; k++)
        {
            if (TryAngle(monsterPos, d, mode, k, out playerPos, out yaw)) return true;
        }

        playerPos = Vector3.zero;
        yaw = 0f;
        return false;
    }

    // One direction (k * 15 degrees).
    bool TryAngle(Vector3 monsterPos, float d, Mode mode, int k, out Vector3 playerPos, out float yaw)
    {
        float angle = k * 15f;
        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
        Vector3 candidate = monsterPos + (mode == Mode.Behind ? -dir : dir) * d;

        playerPos = Vector3.zero;
        yaw = angle;

        NavMeshHit hit;
        if (!NavMesh.SamplePosition(candidate, out hit, 0.6f, NavMesh.AllAreas)) return false;

        // The player must stand where a player really can: not inside a closed door or a wall (the door
        // doorways are part of the NavMesh, but the closed leaf is solid).
        if (!FreeForPlayer(hit.position)) return false;

        bool blocked = Physics.Linecast(monsterPos + Vector3.up * 2.9f, new Vector3(hit.position.x, 1f, hit.position.z),
                                        ~0, QueryTriggerInteraction.Ignore);

        // A wall test needs a real wall (or a door) in the way of the feet, chest AND head rays;
        // a low piece of furniture does not count: the monster is tall and sees over it.
        if (mode == Mode.Wall) { if (!BlockedByWall(monsterPos, hit.position)) return false; }
        else if (blocked) return false;

        playerPos = new Vector3(hit.position.x, 0f, hit.position.z);
        return true;
    }

    // Is there room for the player's body (a capsule of radius 0.45) at this point? The capsule is lifted
    // so that it does not touch the floor (its top is exactly at height 0), only walls, doors and furniture.
    static bool FreeForPlayer(Vector3 ground)
    {
        Vector3 bottom = new Vector3(ground.x, 0.6f, ground.z);
        Vector3 top = new Vector3(ground.x, 1.4f, ground.z);

        foreach (Collider c in Physics.OverlapCapsule(bottom, top, 0.45f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.GetComponentInParent<MonsterBrain>() != null || c.GetComponentInParent<PlayerMovement>() != null) continue;
            return false;
        }

        return true;
    }

    // Up to 'max' different placements spread over the whole house (all the base points and directions that work).
    List<Placement> FindPlacements(float d, Mode mode, int max)
    {
        List<Placement> all = new List<Placement>();

        foreach (MonsterPatrolPoint basePoint in points)
        {
            Vector3 m = basePoint.transform.position;

            for (int k = 0; k < 24; k++)
            {
                Vector3 p;
                float yaw;
                if (TryAngle(m, d, mode, k, out p, out yaw))
                {
                    Placement placement = new Placement();
                    placement.monster = m;
                    placement.player = p;
                    placement.yaw = yaw;
                    all.Add(placement);
                }
            }
        }

        if (all.Count <= max) return all;

        // Evenly spread, so they come from different parts of the house.
        List<Placement> chosen = new List<Placement>();
        for (int i = 0; i < max; i++) chosen.Add(all[(int)((i + 0.5f) * all.Count / max)]);
        return chosen;
    }

    private int noiseEvents;

    void CountNoise(Vector3 position, float loudness, float radius)
    {
        noiseEvents++;
    }

    // The same three rays the senses throw, and what each one hits.
    string DescribeRays(Vector3 monsterPos, Vector3 playerPos)
    {
        Vector3 eye = monsterPos + Vector3.up * 2.9f;
        float[] heights = { 0.2f, 1f, 1.8f };
        StringBuilder sb = new StringBuilder("rays ");

        foreach (float h in heights)
        {
            Vector3 point = new Vector3(playerPos.x, h, playerPos.z);
            Vector3 dir = point - eye;
            float length = dir.magnitude;
            RaycastHit hit;

            if (Physics.Raycast(eye, dir / length, out hit, length + 0.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                bool isPlayer = hit.collider.GetComponentInParent<PlayerMovement>() != null;
                sb.Append("[y" + h.ToString("0.0") + ": " + hit.collider.name + " at " + hit.distance.ToString("0.0") + " m"
                          + (isPlayer ? " = PLAYER" : "") + "] ");
            }
            else
            {
                sb.Append("[y" + h.ToString("0.0") + ": nothing] ");
            }
        }

        return sb.ToString();
    }

    bool BlockedByWall(Vector3 monsterPos, Vector3 playerPos)
    {
        Vector3 eye = monsterPos + Vector3.up * 2.9f;
        float[] heights = { 0.2f, 1f, 1.8f };

        foreach (float h in heights)
        {
            RaycastHit hit;
            if (!Physics.Linecast(eye, new Vector3(playerPos.x, h, playerPos.z), out hit, ~0, QueryTriggerInteraction.Ignore)) return false;

            bool wall = hit.collider.name.StartsWith("Wall_") || hit.collider.GetComponentInParent<Door>() != null;
            if (!wall) return false;
        }

        return true;
    }

    void PlaceMonster(Vector3 position, float yaw)
    {
        nav.Agent.Warp(position);
        nav.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    void Teleport(Vector3 position)
    {
        controller.enabled = false;
        movement.transform.position = new Vector3(position.x, 1f, position.z);
        controller.enabled = true;
        Physics.SyncTransforms();
    }

    Vector3 Snap(Vector3 p)
    {
        NavMeshHit hit;
        return NavMesh.SamplePosition(p, out hit, 6f, NavMesh.AllAreas) ? hit.position : p;
    }

    // Among the patrol points whose straight distance to a hiding place is between min and max, the one whose WALKING
    // route to it is the longest (the worst start for a monster that has to get there in time). Always the same one.
    // The route goes to a point in front of (or beside) the hiding place that can really be reached: the NavMesh point
    // nearest to the middle of a hiding place may be an island that nobody can walk to (the shower).
    MonsterPatrolPoint FarthestByRoute(Transform spot, float min, float max)
    {
        Vector3[] goals =
        {
            spot.position + spot.forward * 3f,
            spot.position + spot.right * 3f,
            spot.position - spot.right * 3f,
            spot.position - spot.forward * 3f,
            spot.position
        };

        foreach (Vector3 candidate in goals)
        {
            NavMeshHit goalHit;
            if (!NavMesh.SamplePosition(candidate, out goalHit, 4f, NavMesh.AllAreas)) continue;
            if (Vector3.Distance(goalHit.position, spot.position) > 6f) continue;

            MonsterPatrolPoint best = null;
            float bestLength = -1f;

            foreach (MonsterPatrolPoint p in points)
            {
                float straight = Flat(p.transform.position, spot.position);
                if (straight < min || straight > max) continue;

                NavMeshPath path = new NavMeshPath();
                if (!NavMesh.CalculatePath(Snap(p.transform.position), goalHit.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;

                float length = 0f;
                for (int i = 0; i < path.corners.Length - 1; i++) length += Vector3.Distance(path.corners[i], path.corners[i + 1]);

                if (length > bestLength) { bestLength = length; best = p; }
            }

            if (best != null) return best; // this goal can be reached from at least one patrol point
        }

        return null;
    }

    MonsterPatrolPoint PointAtDistance(Vector3 from, float min, float max)
    {
        foreach (MonsterPatrolPoint p in points)
        {
            float d = Flat(p.transform.position, from);
            if (d >= min && d <= max) return p;
        }
        return null;
    }

    static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ================================================================ state log and report

    void BeginStateLog()
    {
        EndStateLog();
        stateLog.Clear();
        stateLogStart = Time.time;
        brain.StateChanged += OnState;
    }

    void EndStateLog()
    {
        brain.StateChanged -= OnState;
    }

    void OnState(MonsterBrain source, MonsterBrain.MonsterState previous, MonsterBrain.MonsterState next)
    {
        stateLog.Add(next + "@" + (Time.time - stateLogStart).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s");
    }

    float TimeOf(string state)
    {
        return TimeOfAfter(state, -1f);
    }

    float TimeOfAfter(string state, float after)
    {
        foreach (string entry in stateLog)
        {
            int at = entry.IndexOf('@');
            if (entry.Substring(0, at) != state) continue;

            float time = float.Parse(entry.Substring(at + 1).Replace("s", ""), System.Globalization.CultureInfo.InvariantCulture);
            if (time > after) return time;
        }
        return -1f;
    }

    // ok = it is as designed; warn = acceptable but worth a look; otherwise it fails.
    void Judge(bool ok, bool warn, string message)
    {
        if (ok) { passes++; report.AppendLine("  [ok]   " + message); }
        else if (warn) { warnings++; report.AppendLine("  [WARN] " + message); }
        else { failures++; report.AppendLine("  [FAIL] " + message); }
    }

    void Fail(string message)
    {
        failures++;
        report.AppendLine("  [FAIL] " + message);
    }
}
#endif
