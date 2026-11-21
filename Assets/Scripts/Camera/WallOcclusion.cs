using System.Collections.Generic;
using UnityEngine;

// Attach to the Main Camera. Every frame it casts a sphere from the player
// towards the camera and hides the OccludableWall objects in the way.
public class WallOcclusion : MonoBehaviour
{
    public Transform target;

    [Tooltip("Keep it smaller than the player's collider radius (0.5).")]
    public float radius = 0.4f;
    public float maxDistance = 40f;

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly HashSet<OccludableWall> current = new HashSet<OccludableWall>();
    private readonly HashSet<OccludableWall> hidden = new HashSet<OccludableWall>();

    void Start()
    {
        if (target == null)
        {
            PlayerMovement player = FindFirstObjectByType<PlayerMovement>();

            if (player != null)
            {
                target = player.transform;
            }
        }
    }

    // Switching the component off (checkbox in the Inspector) shows every wall again.
    void OnDisable()
    {
        foreach (OccludableWall wall in hidden)
        {
            if (wall != null)
            {
                wall.SetHidden(false);
            }
        }

        hidden.Clear();
        current.Clear();
    }

    void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 direction = -transform.forward;
        int count = Physics.SphereCastNonAlloc(
            target.position, radius, direction, hits, maxDistance, ~0, QueryTriggerInteraction.Ignore);

        current.Clear();

        for (int i = 0; i < count; i++)
        {
            OccludableWall wall = hits[i].collider.GetComponentInParent<OccludableWall>();

            if (wall != null)
            {
                current.Add(wall);
            }
        }

        foreach (OccludableWall wall in current)
        {
            wall.SetHidden(true);
        }

        foreach (OccludableWall wall in hidden)
        {
            if (wall != null && !current.Contains(wall))
            {
                wall.SetHidden(false);
            }
        }

        hidden.Clear();

        foreach (OccludableWall wall in current)
        {
            hidden.Add(wall);
        }
    }
}
