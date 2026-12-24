using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

// Start of the second level: puts the player at the entrance of the forest and every monster in its
// own area, always far from the player and from each other. It runs before the Awake of
// MonsterNavigation, so each agent is warped to its point from the first frame.
// It also gives the player the flashlight he escaped with (the item, not a new system).
[DefaultExecutionOrder(-100)]
public class Level2Spawns : MonoBehaviour
{
    [System.Serializable]
    public class MonsterPlacement
    {
        public MonsterBrain monster;
        [Tooltip("Points of this monster's own area. Setup Level 2 Gameplay creates and links them.")]
        public List<Transform> spawnPoints = new List<Transform>();
    }

    public Transform playerSpawnPoint;
    [Tooltip("Existing player prefab used when the scene is loaded without a player instance.")]
    public GameObject playerPrefab;
    public GameObject monsterPrefab;
    [Tooltip("Existing foliage prefab used to provide the level's functional hiding place.")]
    public GameObject hidingBushPrefab;
    public List<MonsterPlacement> monsters = new List<MonsterPlacement>();

    [Tooltip("Minimum flat distance between the player and any monster at the start.")]
    public float minPlayerDistance = 30f;

    [Tooltip("Minimum flat distance between two monsters at the start.")]
    public float minMonsterDistance = 25f;

    [Tooltip("Item the player already carries at the start of the level.")]
    public string startingItem = "Linterna";

    void Awake()
    {
        EnsurePlayer();
        EnsureMonsters();
        EnsureHidingBush();
        WidenTowerAccess();
        RebuildLevelNavMesh();
        PlacePlayer();
        PlaceHidingBushOnReachableNavMesh();
        TuneFlashlight();
        BindCameras();
        PlaceMonsters();
        GiveStartingItems();
    }

    void WidenTowerAccess()
    {
        Transform tower = GameObject.Find("Forest/Tower") != null
            ? GameObject.Find("Forest/Tower").transform : null;
        if (tower == null) return;

        // Keep the imported watchtower at its original proportions. The wider landing is
        // made from adjoining floor sections below, so the tower mesh is never duplicated
        // or scaled on top of those sections.
        Transform model = tower.Find("TowerModel");
        if (model != null)
        {
            foreach (MeshFilter mesh in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.sharedMesh == null || mesh.GetComponent<Collider>() != null) continue;
                MeshCollider collider = mesh.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh.sharedMesh;
            }
        }

        SetPart(tower, "FloorNorth", new Vector3(0f, 14.37f, 1.825f), new Vector3(5.2f, 0.10f, 1.55f));
        SetPart(tower, "FloorSouth", new Vector3(0f, 14.37f, -1.825f), new Vector3(5.2f, 0.10f, 1.55f));
        SetPart(tower, "FloorEast", new Vector3(1.25f, 14.37f, 0f), new Vector3(2.7f, 0.10f, 2.1f));
        SetPart(tower, "FloorWest", new Vector3(-2.2f, 14.37f, 0f), new Vector3(0.8f, 0.10f, 2.1f));
        Transform colliders = tower.Find("TowerColliders");
        if (colliders != null)
        {
            SetPart(colliders, "RailNorth", new Vector3(0f, 14.95f, 2.53f), new Vector3(5.2f, 1.15f, 0.14f));
            SetPart(colliders, "RailSouth", new Vector3(0f, 14.95f, -2.53f), new Vector3(5.2f, 1.15f, 0.14f));
            SetPart(colliders, "RailEast", new Vector3(2.53f, 14.95f, 0f), new Vector3(0.14f, 1.15f, 5.2f));
            SetPart(colliders, "RailWest", new Vector3(-2.53f, 14.95f, 0f), new Vector3(0.14f, 1.15f, 5.2f));
            SetPart(colliders, "LegNW", new Vector3(-2.25f, 2f, 2.25f), new Vector3(0.45f, 4f, 0.45f));
            SetPart(colliders, "LegNE", new Vector3(2.25f, 2f, 2.25f), new Vector3(0.45f, 4f, 0.45f));
            SetPart(colliders, "LegSW", new Vector3(-2.25f, 2f, -2.25f), new Vector3(0.45f, 4f, 0.45f));
            SetPart(colliders, "LegSE", new Vector3(2.25f, 2f, -2.25f), new Vector3(0.45f, 4f, 0.45f));
        }
        SetPart(tower, "HatchFrameN", new Vector3(-0.95f, 14.44f, 1.05f), new Vector3(1.7f, 0.04f, 0.06f));
        SetPart(tower, "HatchFrameS", new Vector3(-0.95f, 14.44f, -1.05f), new Vector3(1.7f, 0.04f, 0.06f));
        SetPart(tower, "HatchFrameE", new Vector3(-0.10f, 14.44f, 0f), new Vector3(0.06f, 0.04f, 2.1f));
        SetPart(tower, "HatchFrameW", new Vector3(-1.80f, 14.44f, 0f), new Vector3(0.06f, 0.04f, 2.1f));
        Transform platformTrigger = tower.Find("LadderPlatformTrigger");
        if (platformTrigger != null)
        {
            platformTrigger.localPosition = new Vector3(0.75f, platformTrigger.localPosition.y, -0.44f);
            BoxCollider box = platformTrigger.GetComponent<BoxCollider>();
            if (box != null) box.size = new Vector3(1.4f, 2.2f, 1.8f);
        }
        Transform climb = GameObject.Find("Forest/ClimbLinks/TowerLadder")?.transform;
        if (climb != null)
        {
            Transform start = climb.Find("Start");
            Transform end = climb.Find("End");
            if (start != null) start.position = new Vector3(-0.93f, start.position.y, 11.56f);
            if (end != null) end.position = new Vector3(0.75f, end.position.y, 11.56f);
            NavMeshLink ladderLink = climb.GetComponent<NavMeshLink>();
            if (ladderLink != null) ladderLink.width = 1.2f;
        }
    }

    void RebuildLevelNavMesh()
    {
        NavMeshSurface surface = GameObject.Find("Forest")?.GetComponent<NavMeshSurface>();
        if (surface != null) surface.BuildNavMesh();
    }

    void PlaceHidingBushOnReachableNavMesh()
    {
        SimpleHidingSpot[] spots = FindObjectsByType<SimpleHidingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        SimpleHidingSpot bushSpot = null;
        foreach (SimpleHidingSpot spot in spots)
        {
            if (spot != null && (spot.name.Contains("Bush") || spot.name.Contains("HidingBush")))
            {
                bushSpot = spot;
                break;
            }
        }

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (bushSpot == null || player == null) return;

        Transform bushRoot = bushSpot.transform.parent != null && bushSpot.transform.parent.name == "HidingBush_Runtime"
            ? bushSpot.transform.parent : bushSpot.transform;
        Vector3[] candidates =
        {
            new Vector3(-35f, 0f, 25f),
            new Vector3(-35f, 0f, -25f),
            new Vector3(-38f, 0f, 5f)
        };

        foreach (Vector3 candidate in candidates)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(candidate, out hit, 5f, NavMesh.AllAreas)) continue;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(player.transform.position, hit.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;

            bushRoot.position = hit.position;
            Debug.Log("[Level2Spawns] El escondite quedó en una zona accesible, lejos de la torre: " + hit.position, bushSpot);
            return;
        }

        Debug.LogWarning("[Level2Spawns] No se encontró una ruta completa hasta el arbusto; revisa el NavMesh del bosque.", bushSpot);
    }

    static void SetPart(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        Transform part = parent.Find(name);
        if (part == null) return;
        part.localPosition = localPosition;
        part.localScale = size;
    }

    void EnsureHidingBush()
    {
        Vector3 hidingPosition = new Vector3(-35f, 0f, 25f);
        Vector3 peekDirection = hidingPosition - new Vector3(0f, 0f, 12f);
        peekDirection.y = 0f;
        Quaternion hidingRotation = Quaternion.LookRotation(peekDirection.normalized, Vector3.up);
        SimpleHidingSpot[] existingSpots = FindObjectsByType<SimpleHidingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (SimpleHidingSpot existing in existingSpots)
        {
            if (existing == null || (!existing.name.Contains("Bush") && !existing.name.Contains("HidingBush"))) continue;
            Transform existingRoot = existing.transform.parent != null && existing.transform.parent.name == "HidingBush_Runtime"
                ? existing.transform.parent : existing.transform;
            existingRoot.position = hidingPosition;
            existingRoot.rotation = hidingRotation;
            existing.transform.localScale = new Vector3(7f, 5f, 7f);
            ApplyDarkFoliage(existing.gameObject);
            BoxCollider existingTrigger = existing.GetComponent<BoxCollider>();
            if (existingTrigger == null) existingTrigger = existing.gameObject.AddComponent<BoxCollider>();
            existingTrigger.isTrigger = true;
            existingTrigger.center = new Vector3(0f, 0.9f, 0f);
            existingTrigger.size = new Vector3(3.8f, 2.2f, 3.8f);
            return;
        }

        if (hidingBushPrefab == null) return;

        GameObject holder = new GameObject("HidingBush_Runtime");
        // Set well off the tower approach and main path, in the west-north forest area.
        holder.transform.position = hidingPosition;
        holder.transform.rotation = hidingRotation;
        holder.SetActive(false);
        GameObject bush = Instantiate(hidingBushPrefab, holder.transform);
        bush.name = "HidingBush";
        bush.transform.localPosition = Vector3.zero;
        bush.transform.localRotation = Quaternion.identity;
        bush.transform.localScale = new Vector3(7f, 5f, 7f);

        ApplyDarkFoliage(bush);

        foreach (Collider existing in bush.GetComponentsInChildren<Collider>(true))
            Destroy(existing);

        BoxCollider trigger = bush.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.9f, 0f);
        trigger.size = new Vector3(3.8f, 2.2f, 3.8f);
        SimpleHidingSpot hiding = bush.GetComponent<SimpleHidingSpot>();
        if (hiding == null) hiding = bush.AddComponent<SimpleHidingSpot>();
        hiding.promptEnter = "Esconderse";
        hiding.promptExit = "Salir del escondite";
        holder.SetActive(true);
    }

    static void ApplyDarkFoliage(GameObject bush)
    {
        Shader foliageShader = Shader.Find("Universal Render Pipeline/Lit");
        if (foliageShader != null)
        {
            foreach (Renderer renderer in bush.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Texture albedo = null;
                    Material old = materials[i];
                    if (old != null)
                    {
                        if (old.HasProperty("_BaseMap")) albedo = old.GetTexture("_BaseMap");
                        if (albedo == null && old.HasProperty("_MainTex")) albedo = old.GetTexture("_MainTex");
                    }
                    Material foliage = new Material(foliageShader);
                    foliage.name = "Hiding Bush Foliage";
                    foliage.SetColor("_BaseColor", new Color(0.22f, 0.34f, 0.14f, 1f));
                    if (albedo != null) foliage.SetTexture("_BaseMap", albedo);
                    foliage.SetFloat("_Surface", 0f);
                    foliage.SetFloat("_AlphaClip", 1f);
                    foliage.SetFloat("_Cutoff", 0.25f);
                    foliage.EnableKeyword("_ALPHATEST_ON");
                    materials[i] = foliage;
                }
                renderer.sharedMaterials = materials;
            }
        }
    }

    void EnsureMonsters()
    {
        if (monsters.Count > 0 || monsterPrefab == null) return;

        GameObject root = new GameObject("MonsterZones_Runtime");
        root.transform.position = Vector3.zero;
        GameObject monsterRoot = new GameObject("Monsters_Runtime");
        monsterRoot.transform.SetParent(root.transform, false);
        monsterRoot.SetActive(false);

        Vector3[] centres = { new Vector3(-22f, 0f, 8f), new Vector3(8f, 0f, 30f), new Vector3(30f, 0f, 14f) };
        for (int i = 0; i < centres.Length; i++)
        {
            GameObject zone = new GameObject("Zone" + (char)('A' + i));
            zone.transform.SetParent(root.transform, false);
            zone.transform.position = centres[i];
            List<Transform> points = new List<Transform>();
            for (int p = 0; p < 6; p++)
            {
                float angle = p * Mathf.PI / 3f;
                Vector3 candidate = centres[i] + new Vector3(Mathf.Cos(angle) * 9f, 0f, Mathf.Sin(angle) * 9f);
                NavMeshHit hit;
                if (NavMesh.SamplePosition(candidate, out hit, 8f, NavMesh.AllAreas)) candidate = hit.position;
                GameObject marker = new GameObject("PatrolPoint" + (p + 1));
                marker.transform.SetParent(zone.transform, false);
                marker.transform.position = candidate;
                marker.AddComponent<MonsterPatrolPoint>();
                points.Add(marker.transform);
            }

            GameObject monster = Instantiate(monsterPrefab, centres[i], Quaternion.identity, monsterRoot.transform);
            monster.name = "Monster" + (char)('A' + i);
            MonsterBrain brain = monster.GetComponent<MonsterBrain>();
            if (brain != null)
            {
                brain.patrolRoot = zone.transform;
                brain.initialGracePeriod = i == 2 ? 0f : 10f;
            }
            monsters.Add(new MonsterPlacement { monster = brain, spawnPoints = points });
            if (i == 2) monster.SetActive(false);
        }
        monsterRoot.SetActive(true);
    }

    void EnsurePlayer()
    {
        if (FindFirstObjectByType<PlayerMovement>() != null || playerPrefab == null) return;

        Vector3 position = playerSpawnPoint != null ? playerSpawnPoint.position : Vector3.zero;
        Quaternion rotation = playerSpawnPoint != null ? playerSpawnPoint.rotation : Quaternion.identity;
        Instantiate(playerPrefab, position, rotation);
    }

    void PlacePlayer()
    {
        if (playerSpawnPoint == null) return;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        player.transform.position = playerSpawnPoint.position;
        player.transform.rotation = playerSpawnPoint.rotation;
    }

    void BindCameras()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        foreach (CameraFollow follow in FindObjectsByType<CameraFollow>(FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            follow.target = player.transform;
        }
    }

    void TuneFlashlight()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        FlashlightController controller = player.GetComponentInChildren<FlashlightController>(true);
        Light spot = controller != null ? controller.GetComponent<Light>() : null;
        if (spot == null && controller != null) spot = controller.GetComponentInChildren<Light>(true);
        if (spot == null)
        {
            foreach (Light candidate in player.GetComponentsInChildren<Light>(true))
            {
                if (candidate.type == LightType.Spot)
                {
                    spot = candidate;
                    break;
                }
            }
        }
        if (spot == null) return;

        spot.type = LightType.Spot;
        spot.range = Mathf.Max(spot.range, 35f);
        spot.intensity = Mathf.Max(spot.intensity, 8f);
        spot.spotAngle = 110f;
        spot.innerSpotAngle = 50f;
        spot.shadows = LightShadows.None;
    }

    void PlaceMonsters()
    {
        Vector3 playerPosition = playerSpawnPoint != null ? playerSpawnPoint.position : Vector3.zero;
        List<Vector3> taken = new List<Vector3>();

        foreach (MonsterPlacement placement in monsters)
        {
            if (placement == null || placement.monster == null) continue;

            Vector3 chosen;
            if (ChoosePoint(placement.spawnPoints, playerPosition, taken, out chosen))
            {
                placement.monster.transform.position = chosen;

                NavMeshAgent agent = placement.monster.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(chosen);

                taken.Add(chosen);
            }
            else
            {
                Debug.LogWarning("Level2Spawns: no spawn point for " + placement.monster.name
                                 + ". It keeps its scene position.", this);
                taken.Add(placement.monster.transform.position);
            }
        }
    }

    bool ChoosePoint(List<Transform> points, Vector3 playerPosition, List<Vector3> taken, out Vector3 chosen)
    {
        chosen = Vector3.zero;

        List<Vector3> reachable = new List<Vector3>();
        List<Vector3> safe = new List<Vector3>();

        foreach (Transform point in points)
        {
            if (point == null) continue;

            Vector3 position = point.position;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(position, out hit, 3f, NavMesh.AllAreas)) position = hit.position;

            reachable.Add(position);

            if (Flat(playerPosition, position) < minPlayerDistance) continue;

            bool tooClose = false;
            foreach (Vector3 other in taken)
            {
                if (Flat(other, position) < minMonsterDistance) { tooClose = true; break; }
            }
            if (tooClose) continue;

            safe.Add(position);
        }

        List<Vector3> pool = safe.Count > 0 ? safe : reachable;
        if (pool.Count == 0) return false;

        // Seeded locally, so the spawn changes on every retry without touching Unity's global Random.
        System.Random rng = new System.Random(System.Guid.NewGuid().GetHashCode());
        chosen = pool[rng.Next(pool.Count)];
        return true;
    }

    void GiveStartingItems()
    {
        if (string.IsNullOrEmpty(startingItem)) return;

        PlayerItems items = FindFirstObjectByType<PlayerItems>();
        if (items != null && !items.Has(startingItem)) items.Add(startingItem);
    }

    static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
