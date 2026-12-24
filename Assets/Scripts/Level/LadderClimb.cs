using UnityEngine;

// Ladder climb system integrated with the existing Interactable / PlayerInteractor system.
// Placed on the ladder trigger objects (base and platform).
//   - The player approaches and sees "[E] Climb up/down the tower" via PlayerInteractor.
//   - Pressing E triggers Interactable.onInteract, which calls StartClimb().
//   - While climbing, CharacterController and PlayerMovement are disabled.
//   - On arrival, normal control is restored and a short cooldown prevents instant re-trigger.
[RequireComponent(typeof(Collider))]
public class LadderClimb : MonoBehaviour
{
    [Tooltip("Destination to climb to (upper platform or ground). Auto-assigned if null.")]
    public Transform destination;

    [Tooltip("Climb speed in meters per second.")]
    public float climbSpeed = 3f;

    [Tooltip("Seconds before the ladder can be used again after arriving.")]
    public float climbCooldown = 2f;

    [Tooltip("Text shown when the player should climb up.")]
    public string promptUp = "Subir la torre [E]";

    [Tooltip("Text shown when the player should climb down.")]
    public string promptDown = "Bajar de la torre [E]";

    private Interactable interactable;
    private bool climbing;
    private Transform player;
    private CharacterController controller;
    private Vector3 startPosition;
    private Vector3 endPosition;
    private float journeyLength;
    private float startTime;
    private float nextClimbTime;
    private bool playerInside;

    void Awake()
    {
        // Ensure this object has a trigger collider.
        var collider = GetComponent<Collider>();
        if (collider != null) collider.isTrigger = true;

        // Get or create the Interactable so PlayerInteractor can detect this ladder.
        interactable = GetComponent<Interactable>();
        if (interactable == null)
            interactable = gameObject.AddComponent<Interactable>();

        interactable.promptText = promptUp;
        interactable.onInteract.AddListener(StartClimb);

        // Auto-assign destination: look for the sibling trigger (base <-> platform).
        if (destination == null && transform.parent != null)
        {
            string myName = gameObject.name;
            string siblingName = myName.Contains("Base") ? "LadderPlatformTrigger" : "LadderBaseTrigger";
            var sibling = transform.parent.Find(siblingName);
            if (sibling != null) destination = sibling;

            // Fallback: any other LadderClimb in the same parent.
            if (destination == null)
            {
                var others = transform.parent.GetComponentsInChildren<LadderClimb>(true);
                foreach (var other in others)
                {
                    if (other != this && other.destination != null)
                    {
                        destination = other.transform;
                        break;
                    }
                }
            }
        }

        Debug.Log("[LadderClimb] Awake on " + gameObject.name + ", destination=" + (destination != null ? destination.name : "null"));
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null && !climbing)
        {
            playerInside = true;
            player = other.GetComponentInParent<PlayerMovement>().transform;
            controller = player.GetComponent<CharacterController>();
            UpdatePrompt();
            Debug.Log("[LadderClimb] Player entered trigger on " + gameObject.name);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null && !climbing)
        {
            playerInside = false;
            if (player != null && other.GetComponentInParent<PlayerMovement>().transform == player)
            {
                player = null;
                controller = null;
            }
            Debug.Log("[LadderClimb] Player exited trigger on " + gameObject.name);
        }
    }

    void Update()
    {
        if (climbing)
        {
            UpdateClimb();
        }
    }

    // Called by Interactable.onInteract when the player presses E near the ladder.
    public void StartClimb()
    {
        if (destination == null)
        {
            Debug.LogWarning("[LadderClimb] destination is null on " + gameObject.name);
            return;
        }

        if (Time.time < nextClimbTime)
        {
            Debug.Log("[LadderClimb] Ignoring E: cooldown active on " + gameObject.name);
            return;
        }

        // Re-fetch the player if we lost the reference.
        if (player == null || controller == null)
        {
            PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
            if (movement != null)
            {
                player = movement.transform;
                controller = movement.GetComponent<CharacterController>();
            }
        }

        if (player == null || controller == null)
        {
            Debug.LogWarning("[LadderClimb] No player/controller found on " + gameObject.name);
            return;
        }

        climbing = true;
        startTime = Time.time;
        startPosition = player.position;
        // Mover al destino completo (XZ + Y) para llegar exactamente a la plataforma.
        endPosition = destination.position;
        // Mantener una pequeña separación en Y para no quedar dentro del collider del destino.
        endPosition.y = destination.position.y + 0.5f;
        journeyLength = Vector3.Distance(startPosition, endPosition);

        Debug.Log("[LadderClimb] StartClimb on " + gameObject.name + " from " + startPosition + " to " + endPosition);

        // Disable player control during climb.
        controller.enabled = false;
        var playerMovement = player.GetComponent<PlayerMovement>();
        if (playerMovement != null) playerMovement.enabled = false;

        PlayerInteractor.ShowMessage("Subiendo...", 2f);
    }

    void UpdateClimb()
    {
        if (player == null) { climbing = false; FinishClimb(); return; }

        float t = (Time.time - startTime) * climbSpeed / Mathf.Max(0.01f, journeyLength);
        t = Mathf.Clamp01(t);

        // Move along the ladder axis toward destination.
        player.position = Vector3.Lerp(startPosition, endPosition, t);

        if (t >= 1f)
        {
            FinishClimb();
        }
    }

    void FinishClimb()
    {
        climbing = false;
        Debug.Log("[LadderClimb] FinishClimb on " + gameObject.name);

        // Snap exactly to destination.
        if (player != null && destination != null)
        {
            player.position = new Vector3(destination.position.x, destination.position.y + 0.5f, destination.position.z);
        }

        // Restore player control.
        if (controller != null) controller.enabled = true;
        var movement = player?.GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = true;

        // Cooldown so the ladder doesn't re-trigger immediately on arrival.
        nextClimbTime = Time.time + 2f;

        player = null;
        controller = null;
        playerInside = false;
    }

    // Updates the Interactable prompt based on whether the player is at the bottom or top.
    void UpdatePrompt()
    {
        if (interactable == null || destination == null || player == null) return;

        // If player is near the bottom trigger, show "Climb up". If near top, show "Climb down".
        bool playerBelowDestination = player.position.y < destination.position.y;
        interactable.promptText = playerBelowDestination ? promptUp : promptDown;

        Debug.Log("[LadderClimb] Prompt set to: " + interactable.promptText);
    }
}
