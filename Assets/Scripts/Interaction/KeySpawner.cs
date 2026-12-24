using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// At the start of the level it picks one random KeyContainer to hold the key and hides
// the Key_Pickup object (the key is found by searching the container). Key_Pickup stays
// in the scene because it is what reappears if the player drops the key later.
// Only reachable containers are used, so a reload never hides the key behind the walls
// or inside an isolated NavMesh island.
public class KeySpawner : MonoBehaviour
{
    public List<KeyContainer> containers = new List<KeyContainer>();
    public GameObject keyPickup;

    // The container chosen in this play session (useful for tests and debugging).
    public KeyContainer Chosen { get; private set; }

    void Start()
    {
        containers.RemoveAll(c => c == null);
        if (containers.Count == 0) return; // nothing to choose from: leave the key where it is

        // A previous play session may have marked one of them while testing in the Editor.
        foreach (KeyContainer container in containers) container.holdsKey = false;

        List<KeyContainer> candidates = new List<KeyContainer>();
        foreach (KeyContainer container in containers)
        {
            if (container == null || !container.gameObject.activeInHierarchy) continue;
            if (container.GetComponentInChildren<Collider>() == null) continue;

            NavMeshHit near;
            if (!NavMesh.SamplePosition(container.transform.position, out near, 5f, NavMesh.AllAreas)) continue;

            // The walking route must exist: a straight line through a wall is not enough.
            NavMeshHit start;
            PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
            if (player != null && NavMesh.SamplePosition(player.transform.position, out start, 5f, NavMesh.AllAreas))
            {
                NavMeshPath path = new NavMeshPath();
                if (!NavMesh.CalculatePath(start.position, near.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;
            }

            candidates.Add(container);
        }

        // If the NavMesh is missing or every check failed, keep the original random behaviour.
        if (candidates.Count == 0) candidates.AddRange(containers);

        Chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        Chosen.holdsKey = true;

        if (keyPickup != null)
        {
            keyPickup.SetActive(false);
        }
    }
}
