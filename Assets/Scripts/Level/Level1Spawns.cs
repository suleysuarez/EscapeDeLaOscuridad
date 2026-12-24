using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Places the player at a fixed point of the living room and the monster at a random,
// reachable point far away at the beginning of level 1. It runs before MonsterNavigation.Awake,
// so the existing NavMeshAgent is warped to the chosen point from the very first frame.
// It does not create another AI: MonsterBrain still starts in Patrol and decides every move.
[DefaultExecutionOrder(-100)]
public class Level1Spawns : MonoBehaviour
{
    public Transform playerSpawnPoint;

    [Tooltip("Interior points where the monster may appear. Setup Level 1 Escape creates and links them.")]
    public List<Transform> monsterSpawnPoints = new List<Transform>();

    [Tooltip("Minimum flat distance, in world units, between the player and the monster at the start.")]
    public float minSpawnDistance = 18f;

    [Tooltip("Avoid using the same spawn marker twice in a row when another one is available.")]
    public bool avoidImmediateRepeat = true;

    private static string lastSpawnName;

    void Awake()
    {
        PlacePlayer();
        PlaceMonster();
    }

    void PlacePlayer()
    {
        if (playerSpawnPoint == null) return;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        player.transform.position = playerSpawnPoint.position;
        player.transform.rotation = playerSpawnPoint.rotation;
    }

    void PlaceMonster()
    {
        MonsterBrain brain = FindFirstObjectByType<MonsterBrain>();
        if (brain == null) return;

        Transform chosen = ChooseSpawn();
        if (chosen == null)
        {
            Debug.LogWarning("Level1Spawns: there are no monster spawn points. The monster keeps its scene position.", this);
            return;
        }

        Vector3 target = chosen.position;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(target, out hit, 2f, NavMesh.AllAreas))
        {
            target = hit.position;
        }

        brain.transform.position = target;

        NavMeshAgent agent = brain.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.Warp(target);
        }

        lastSpawnName = chosen.name;
    }

    // Prefers far, reachable points. If the minimum distance cannot be met, it uses the farthest
    // reachable one; if the NavMesh is unavailable, it still picks the farthest marker without throwing.
    Transform ChooseSpawn()
    {
        Vector3 playerPos = playerSpawnPoint != null ? playerSpawnPoint.position : Vector3.zero;

        NavMeshHit playerHit;
        bool hasStart = NavMesh.SamplePosition(playerPos, out playerHit, 5f, NavMesh.AllAreas);
        Vector3 start = hasStart ? playerHit.position : playerPos;

        List<Transform> reachable = new List<Transform>();
        List<Transform> safe = new List<Transform>();

        foreach (Transform point in monsterSpawnPoints)
        {
            if (point == null) continue;

            NavMeshHit hit;
            if (!NavMesh.SamplePosition(point.position, out hit, 3f, NavMesh.AllAreas)) continue;

            if (hasStart)
            {
                NavMeshPath path = new NavMeshPath();
                if (!NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;
            }

            reachable.Add(point);
            if (FlatDistance(playerPos, hit.position) >= minSpawnDistance) safe.Add(point);
        }

        List<Transform> pool = safe;
        if (pool.Count == 0)
        {
            pool = reachable.Count > 0 ? reachable : NonNullPoints();
            if (pool.Count == 0) return null;

            if (safe.Count == 0 && (reachable.Count == 0 || hasStart))
            {
                Debug.LogWarning("Level1Spawns: no spawn point keeps the minimum distance; using the farthest one.", this);
            }
            return Farthest(pool, playerPos);
        }

        if (avoidImmediateRepeat && pool.Count > 1 && !string.IsNullOrEmpty(lastSpawnName))
        {
            List<Transform> withoutRepeat = new List<Transform>();
            foreach (Transform point in pool)
            {
                if (point.name != lastSpawnName) withoutRepeat.Add(point);
            }
            if (withoutRepeat.Count > 0) pool = withoutRepeat;
        }

        // Seeded locally so the choice changes on every retry without altering Unity's global Random.
        System.Random rng = new System.Random(Guid.NewGuid().GetHashCode());
        return pool[rng.Next(pool.Count)];
    }

    List<Transform> NonNullPoints()
    {
        List<Transform> result = new List<Transform>();
        foreach (Transform point in monsterSpawnPoints)
        {
            if (point != null) result.Add(point);
        }
        return result;
    }

    static Transform Farthest(List<Transform> points, Vector3 from)
    {
        Transform best = points[0];
        float bestDistance = -1f;

        foreach (Transform point in points)
        {
            float distance = FlatDistance(from, point.position);
            if (distance > bestDistance)
            {
                bestDistance = distance;
                best = point;
            }
        }

        return best;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
