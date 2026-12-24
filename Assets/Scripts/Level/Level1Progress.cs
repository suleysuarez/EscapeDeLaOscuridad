using UnityEngine;

// Shared progress of the first level. It lives outside the scene objects so the exit door, the
// key observer and the monster can all read the same state. GameReset clears it on every load.
public static class Level1Progress
{
    // True from the first time the player picks up the key (even if he drops it later).
    public static bool KeyFound;

    // True after the player walks out through the main door.
    public static bool Escaped;

    // True after the key has unlocked the main door.
    public static bool DoorUnlocked;

    public static void Reset()
    {
        KeyFound = false;
        Escaped = false;
        DoorUnlocked = false;
    }

    // Returns true only the first time, so the message and the monster alert are not repeated.
    public static bool NotifyKeyFound()
    {
        if (KeyFound) return false;
        KeyFound = true;
        return true;
    }
}
