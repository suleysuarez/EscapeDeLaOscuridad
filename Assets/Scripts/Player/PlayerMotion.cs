using UnityEngine;

// How fast the player REALLY moves, measured from how far his position changes every frame.
//
// Why it exists: PlayerMovement calls CharacterController.Move twice per frame (walking, then gravity), and
// CharacterController.velocity only keeps the LAST call, the gravity one. So controller.velocity never showed the
// walking speed: the animation, the sound of the steps, the noise the monster hears and the monster's "is he moving?"
// all thought the player was standing still. They all read this script now.
//
// A jump of position (a teleport, being led into a hiding place) is not walking, so it is ignored when it is too fast.
public class PlayerMotion : MonoBehaviour
{
    [Tooltip("Above this speed (units per second) a change of position is a teleport, not walking.")]
    public float teleportSpeed = 14f;

    // Horizontal speed in units per second, and the horizontal velocity.
    public float Speed { get; private set; }
    public Vector3 Velocity { get; private set; }
    public bool IsMoving { get { return Speed > 0.3f; } }

    private Vector3 lastPosition;
    private bool ready;

    // Finds the PlayerMotion of an object, or adds it (so nothing breaks if it was not set up).
    public static PlayerMotion Of(GameObject player)
    {
        PlayerMotion motion = player.GetComponent<PlayerMotion>();
        if (motion == null) motion = player.AddComponent<PlayerMotion>();
        return motion;
    }

    void Start()
    {
        lastPosition = transform.position;
        ready = true;
    }

    // After every other script has moved the player in this frame.
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!ready || dt <= 0f) return;

        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        lastPosition = transform.position;

        Vector3 velocity = delta / dt;
        if (velocity.magnitude > teleportSpeed) velocity = Vector3.zero;

        Velocity = velocity;
        Speed = velocity.magnitude;
    }
}
