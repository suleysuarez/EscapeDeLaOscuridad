using UnityEngine;

// A hinged door. Put it on the pivot object (placed on the hinge) together with an Interactable
// whose On Interact calls Toggle(). The door leaf is a child with a collider, so it blocks
// the player and the light while closed.
public class Door : MonoBehaviour
{
    [Tooltip("Degrees the door turns around Y when opened. Negative turns the other way.")]
    public float openAngle = 90f;
    public float speed = 180f; // degrees per second

    public string openPrompt = "Abrir puerta";
    public string closePrompt = "Cerrar puerta";

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool isOpen;
    private Interactable interactable;
    private Vector3 closedCenter;

    void Start()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);

        interactable = GetComponent<Interactable>();
        UpdatePrompt();

        Collider leaf = GetComponentInChildren<Collider>();
        closedCenter = leaf != null ? leaf.bounds.center : transform.position;
    }

    public bool IsOpen
    {
        get { return isOpen; }
    }

    // Where the closed door is (middle of the leaf). The monster uses it to know when to open it.
    public Vector3 ClosedCenter
    {
        get { return closedCenter; }
    }

    // Called by the player (E). A door makes some noise that the monster can hear.
    public void Toggle()
    {
        isOpen = !isOpen;
        UpdatePrompt();
        NoiseSystem.Make(transform.position, 0.4f, 9f);
    }

    public void SetOpen(bool open)
    {
        if (isOpen == open) return;
        isOpen = open;
        UpdatePrompt();
    }

    void Update()
    {
        Quaternion target = isOpen ? openRotation : closedRotation;
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, speed * Time.deltaTime);
    }

    void UpdatePrompt()
    {
        if (interactable != null)
        {
            interactable.promptText = isOpen ? closePrompt : openPrompt;
        }
    }
}
