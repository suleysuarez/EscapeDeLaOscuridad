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
    private float ajar; // 0 = closed, small = a crack; only used while the door is not open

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

    public bool IsAtOpenPosition
    {
        get { return isOpen && Quaternion.Angle(transform.localRotation, openRotation) < 1f; }
    }

    // Where the closed door is (middle of the leaf). The monster uses it to know when to open it.
    public Vector3 ClosedCenter
    {
        get { return closedCenter; }
    }

    // Called by the player (E). A door makes some noise that the monster can hear.
    public bool IsAjar { get { return !isOpen && ajar > 0.01f; } }

    // Leaves the door slightly open (a crack), e.g. 0.28 of the way. It is closed to the monster's pathing,
    // so a monster that walks through it still stops to open it fully.
    public void SetAjar(float fraction)
    {
        if (isOpen) return;
        ajar = Mathf.Clamp01(fraction);
    }

    public void Toggle()
    {
        isOpen = !isOpen;
        ajar = 0f;
        UpdatePrompt();
        NoiseSystem.Make(transform.position, 0.4f, 9f);
        InteractionSounds.Door(transform.position);
    }

    public void SetOpen(bool open)
    {
        if (isOpen == open) return;
        isOpen = open;
        ajar = 0f;
        UpdatePrompt();
        InteractionSounds.Door(transform.position);
    }

    void Update()
    {
        Quaternion target = isOpen ? openRotation : Quaternion.Slerp(closedRotation, openRotation, ajar);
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
