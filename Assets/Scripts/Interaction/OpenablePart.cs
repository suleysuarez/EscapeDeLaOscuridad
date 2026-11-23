using UnityEngine;

// A door or a drawer of a piece of furniture (the separate meshes "door", "doorLeft",
// "drawer"... of the Kenney models). KeyContainer opens and closes it with SetOpen().
// It works in world space and figures out the direction by itself:
//   - the front of the furniture is the root's forward (yaw 0 = faces +Z, see the furniture builder),
//     flipped if the part is actually behind the body;
//   - a door turns around its outer vertical edge so its free edge swings to the front;
//   - a drawer slides out to the front.
public class OpenablePart : MonoBehaviour
{
    public enum Kind { Door, Drawer }

    public Kind kind = Kind.Door;

    [Tooltip("How far a door opens, in degrees.")]
    public float openAngle = 100f;

    [Tooltip("How far a drawer slides out, as a fraction of the furniture depth.")]
    [Range(0.1f, 1f)]
    public float slideFraction = 0.6f;

    [Tooltip("Opening speed, in full openings per second.")]
    public float speed = 2.5f;

    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private Vector3 hinge;
    private float signedAngle;
    private Vector3 slideOffset;

    private float progress; // 0 = closed, 1 = open
    private bool target;

    void Start()
    {
        Transform root = transform.parent;
        KeyContainer container = GetComponentInParent<KeyContainer>();
        HidingSpot hidingSpot = GetComponentInParent<HidingSpot>();
        if (container != null) root = container.transform;
        else if (hidingSpot != null) root = hidingSpot.transform;

        Bounds body = CombinedBounds(root.gameObject);
        Bounds part = CombinedBounds(gameObject);

        closedPosition = transform.position;
        closedRotation = transform.rotation;

        Vector3 front = Flat(root.forward);
        Vector3 right = Flat(root.right);
        Vector3 offset = part.center - body.center;

        // The part is on the front face of the furniture; if not, the front is the other way.
        if (Vector3.Dot(offset, front) < 0f) front = -front;

        if (kind == Kind.Drawer)
        {
            float depth = 2f * Extent(body, front);
            slideOffset = front * depth * slideFraction;
        }
        else
        {
            // Hinge on the outer side edge. A single centered door hinges on its right side.
            float side = Vector3.Dot(offset, right);
            float sign = Mathf.Abs(side) < 0.01f ? 1f : Mathf.Sign(side);
            float half = Extent(part, right);

            hinge = part.center + right * sign * half;
            Vector3 freeEdge = -right * sign * (2f * half);

            signedAngle = openAngle;
            Vector3 swung = Quaternion.AngleAxis(signedAngle, Vector3.up) * freeEdge;
            if (Vector3.Dot(swung, front) < 0f) signedAngle = -signedAngle;
        }
    }

    public void SetOpen(bool open)
    {
        target = open;
    }

    void Update()
    {
        float goal = target ? 1f : 0f;
        if (Mathf.Approximately(progress, goal)) return;

        progress = Mathf.MoveTowards(progress, goal, speed * Time.deltaTime);
        float eased = Mathf.SmoothStep(0f, 1f, progress);

        if (kind == Kind.Drawer)
        {
            transform.SetPositionAndRotation(closedPosition + slideOffset * eased, closedRotation);
        }
        else
        {
            Quaternion turn = Quaternion.AngleAxis(signedAngle * eased, Vector3.up);
            transform.SetPositionAndRotation(hinge + turn * (closedPosition - hinge), turn * closedRotation);
        }
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
    }

    // Half size of the bounds measured along a horizontal direction.
    static float Extent(Bounds b, Vector3 direction)
    {
        return Mathf.Abs(direction.x) * b.extents.x + Mathf.Abs(direction.z) * b.extents.z;
    }

    static Bounds CombinedBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;

        foreach (Renderer r in renderers)
        {
            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);
        }

        return bounds;
    }
}
