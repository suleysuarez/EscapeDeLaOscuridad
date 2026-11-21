using UnityEngine;

// Shared state of the player that the monster needs to know about.
// The hiding system (stage 6) fills it in; until then the player is never hidden.
public static class PlayerStatus
{
    // True while the player is inside a hiding place (wardrobe...).
    public static bool IsHidden;

    // Where the hiding place is, and whether the monster saw the player go in.
    public static Vector3 HideSpotPosition;
    public static bool MonsterSawEntering;
}
