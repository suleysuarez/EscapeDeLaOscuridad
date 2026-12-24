using UnityEngine;

// A place of the house the monster visits when it patrols (one per room or corner).
// The brain picks them at random, preferring the ones it has not visited for a while, so the route
// is never the same. Put them under the "MonsterPatrol" object (SetupMonsterBrain creates them).
public class MonsterPatrolPoint : MonoBehaviour
{
    [Tooltip("How long the monster stays here, in seconds. Negative = use the brain's default.")]
    public float waitMin = -1f;
    public float waitMax = -1f;

    [HideInInspector] public float lastVisitTime = -999f;

    [Tooltip("After the level 1 key is found, the monster revisits these points more often (the living room).")]
    public bool alertPatrolZone;

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.3f, 0.6f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1.2f);
    }
}
