using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

// Prepares the furniture where the key can be hidden: a fridge, kitchen drawers, drawer
// units, cabinets... Each one gets a collider, an Interactable ("Abrir cajón"...) and a
// KeyContainer; then a "KeySpawner" object is created with the list of containers and the
// Key_Pickup. At the start of the level the spawner picks one container at random.
// Run it from the menu: Tools > Escape > Setup Random Key Containers.
// Safe to run more than once: it reuses what already exists and refreshes the list.
public static class SetupKeyContainers
{
    const string SpawnerName = "KeySpawner";
    const string PickupName = "Key_Pickup";

    struct Kind
    {
        public string modelName;
        public string prompt;
        public int max; // how many of that furniture can hold the key

        public Kind(string modelName, string prompt, int max)
        {
            this.modelName = modelName;
            this.prompt = prompt;
            this.max = max;
        }
    }

    static readonly Kind[] Kinds =
    {
        new Kind("kitchenFridgeLarge", "Abrir nevera", 1),
        new Kind("kitchenCabinetDrawer", "Abrir cajón", 2),
        new Kind("sideTableDrawers", "Abrir cajón", 2),
        new Kind("cabinetBedDrawerTable", "Abrir cajón", 1),
        new Kind("bookcaseClosedDoors", "Abrir armario", 2),
        new Kind("cabinetTelevisionDoors", "Abrir armario", 1)
    };

    [MenuItem("Tools/Escape/Setup Random Key Containers")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de configurar los muebles.", "OK");
            return;
        }

        List<KeyContainer> containers = new List<KeyContainer>();
        List<string> report = new List<string>();

        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);

        foreach (Kind kind in Kinds)
        {
            int taken = 0;

            foreach (Transform t in all)
            {
                if (taken >= kind.max) break;
                if (t.name != kind.modelName) continue;

                KeyContainer container = Prepare(t.gameObject, kind.prompt);
                containers.Add(container);
                taken++;
            }

            report.Add(kind.modelName + ": " + taken);
        }

        if (containers.Count == 0)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "No encontré muebles para esconder la llave. ¿Está construida la casa?", "OK");
            return;
        }

        GameObject spawnerObject = GameObject.Find(SpawnerName);
        if (spawnerObject == null)
        {
            spawnerObject = new GameObject(SpawnerName);
            Undo.RegisterCreatedObjectUndo(spawnerObject, "Create KeySpawner");
        }

        KeySpawner spawner = spawnerObject.GetComponent<KeySpawner>();
        if (spawner == null) spawner = spawnerObject.AddComponent<KeySpawner>();

        spawner.containers = containers;
        spawner.keyPickup = FindPickup();
        EditorUtility.SetDirty(spawner);

        EditorSceneManager.MarkSceneDirty(spawnerObject.scene);
        Selection.activeGameObject = spawnerObject;
        Debug.Log("Key containers ready: " + containers.Count + " (" + string.Join(", ", report) + "). "
                  + (spawner.keyPickup != null ? "" : "Key_Pickup not found: run Build Key Pickup first. ")
                  + "Save the scene with Ctrl+S.");
    }

    static KeyContainer Prepare(GameObject furniture, string prompt)
    {
        if (furniture.GetComponentInChildren<Collider>() == null)
        {
            AddBoxCollider(furniture);
        }

        Interactable interactable = furniture.GetComponent<Interactable>();
        if (interactable == null) interactable = Undo.AddComponent<Interactable>(furniture);
        interactable.promptText = prompt;

        KeyContainer container = furniture.GetComponent<KeyContainer>();
        if (container == null) container = Undo.AddComponent<KeyContainer>(furniture);

        container.openPrompt = prompt;
        container.closePrompt = prompt.Replace("Abrir", "Cerrar");

        // The model's own doors and drawers ("door", "doorLeft", "drawer", "drawerRight"...).
        foreach (Transform child in furniture.GetComponentsInChildren<Transform>(true))
        {
            if (child == furniture.transform) continue;

            string lower = child.name.ToLowerInvariant();
            bool isDoor = lower.StartsWith("door");
            bool isDrawer = lower.StartsWith("drawer");
            if (!isDoor && !isDrawer) continue;
            if (child.GetComponentInChildren<Renderer>() == null) continue;

            OpenablePart part = child.GetComponent<OpenablePart>();
            if (part == null) part = Undo.AddComponent<OpenablePart>(child.gameObject);
            part.kind = isDrawer ? OpenablePart.Kind.Drawer : OpenablePart.Kind.Door;
            EditorUtility.SetDirty(part);
        }

        if (interactable.onInteract.GetPersistentEventCount() == 0)
        {
            UnityEventTools.AddPersistentListener(interactable.onInteract, container.Search);
        }

        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(container);
        return container;
    }

    // Box around all the renderers, expressed in the furniture's own space.
    static void AddBoxCollider(GameObject furniture)
    {
        Renderer[] renderers = furniture.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds local = new Bounds();
        bool first = true;

        foreach (Renderer r in renderers)
        {
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Bounds b = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 point = furniture.transform.InverseTransformPoint(r.transform.TransformPoint(corner));

                if (first) { local = new Bounds(point, Vector3.zero); first = false; }
                else local.Encapsulate(point);
            }
        }

        if (first) return;

        BoxCollider box = Undo.AddComponent<BoxCollider>(furniture);
        box.center = local.center;
        box.size = local.size;
    }

    static GameObject FindPickup()
    {
        foreach (Interactable item in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.gameObject.name == PickupName) return item.gameObject;
        }
        return null;
    }
}
