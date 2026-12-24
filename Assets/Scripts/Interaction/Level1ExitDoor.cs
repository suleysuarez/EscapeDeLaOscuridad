using UnityEngine;

// The main entrance of level 1. It uses the existing hinged Door movement, but its Interactable
// calls Interact() instead of Door.Toggle(), so it cannot be opened without the key.
[RequireComponent(typeof(Door))]
public class Level1ExitDoor : MonoBehaviour
{
    public string keyItemName = "Llave";
    public string lockedMessage = "Necesitas encontrar la llave";
    public string openMessage = "La puerta está abierta";
    public string usedMessage = "Has usado la llave";

    private Door door;
    private PlayerItems items;
    private Interactable interactable;
    private Collider leafCollider;
    private float openingWidth = 4.9f;

    void Awake()
    {
        door = GetComponent<Door>();
        interactable = GetComponent<Interactable>();
        Transform leaf = transform.Find("Leaf");
        leafCollider = leaf != null ? leaf.GetComponent<Collider>() : GetComponentInChildren<Collider>();
        if (leafCollider != null) openingWidth = leafCollider.bounds.size.x;
    }

    // Wired to Interactable.onInteract in the scene setup.
    public void Interact()
    {
        if (door == null) door = GetComponent<Door>();
        if (door.IsOpen)
        {
            PlayerInteractor.ShowMessage(openMessage, 2f);
            return;
        }

        if (items == null) items = FindFirstObjectByType<PlayerItems>();
        if (items == null || !items.Has(keyItemName))
        {
            PlayerInteractor.ShowMessage(lockedMessage, 2.5f);
            return;
        }

        door.SetOpen(true);
        MakePassageClear();
        AlignPlayerWithOpening();
        FacePlayerThroughDoor();
        Level1Progress.DoorUnlocked = true;
        NoiseSystem.Make(transform.position, 0.5f, 12f); // the front door is loud
        items.Remove(keyItemName); // the key stays in the lock: it cannot be dropped afterwards
        PlayerInteractor.ShowMessage(string.IsNullOrEmpty(usedMessage) ? openMessage : usedMessage, 2.5f);

        if (interactable != null) interactable.promptText = "Puerta abierta";
    }

    void MakePassageClear()
    {
        // The animated leaf must not hold the CharacterController in the threshold.
        if (leafCollider != null) leafCollider.enabled = false;

        // Clear any solid scene collider occupying the center of this doorway. This
        // catches stale/overlapping wall colliders left by previous scene layouts while
        // leaving the surrounding wall and floor colliders intact.
        Vector3 acrossOpening = door.transform.forward;
        acrossOpening.y = 0f;
        if (acrossOpening.sqrMagnitude < 0.01f) acrossOpening = Vector3.right;
        acrossOpening.Normalize();
        Vector3 center = door.transform.position + acrossOpening * (openingWidth * 0.5f);
        center.y += 1f;

        Collider[] blockers = Physics.OverlapBox(center, new Vector3(0.95f, 1f, 0.85f),
            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        foreach (Collider blocker in blockers)
        {
            if (blocker == null || blocker == leafCollider || blocker.isTrigger) continue;
            if (player != null && blocker.transform.IsChildOf(player.transform)) continue;
            if (blocker.attachedRigidbody != null) continue;
            if (blocker.bounds.max.y <= 0.2f) continue; // keep the floor beneath the doorway

            blocker.enabled = false;
            Debug.Log("Level1ExitDoor: collider despejado en la abertura: " + blocker.name, blocker);
        }
    }

    void FacePlayerThroughDoor()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        // This entrance faces world -Z. Align the view and movement axis so holding W
        // takes the player straight through rather than on the old isometric diagonal.
        CameraViewSwitch view = Camera.main != null
            ? Camera.main.GetComponent<CameraViewSwitch>()
            : FindFirstObjectByType<CameraViewSwitch>();
        if (view != null) view.LookToward(Vector3.back);
        else player.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
    }

    void AlignPlayerWithOpening()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null || player.transform.position.z < door.transform.position.z) return;

        Vector3 acrossOpening = door.transform.forward;
        acrossOpening.y = 0f;
        if (acrossOpening.sqrMagnitude < 0.01f) acrossOpening = Vector3.right;
        acrossOpening.Normalize();

        float currentOffset = Vector3.Dot(player.transform.position - door.transform.position, acrossOpening);
        float targetOffset = openingWidth * 0.5f;
        Vector3 aligned = player.transform.position + acrossOpening * (targetOffset - currentOffset);
        player.transform.position = aligned;
    }

}
