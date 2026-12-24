using UnityEngine;

// Shared progress of the second level (the forest). It lives outside the scene objects so the radio,
// the pickups, the HUD, the helicopter and the pause menu all read the same state.
// GameReset clears it on every load, so "Reintentar" starts the level from the beginning.
public static class Level2Progress
{
    public enum RadioStoryState
    {
        NotStarted,
        Static,
        WarningTransmission,
        HideFromCreature,
        SearchingTower,
        FollowUpTransmission,
        Complete
    }

    // Number of batteries collected (0 to 3).
    public static int BatteriesCollected;

    // True when the rescue signal has been sent (from then on the radio does nothing else).
    public static bool SignalSent;

    // True when the player has reached the helicopter: the level is over.
    public static bool Rescued;

    // True the first time the player uses the radio (even without batteries): the HUD changes.
    public static bool RadioDiscovered;

    // One-way narrative flow for the radio encounter. The scene reload reset keeps retries clean.
    public static RadioStoryState RadioStory;

    public static void Reset()
    {
        BatteriesCollected = 0;
        SignalSent = false;
        Rescued = false;
        RadioDiscovered = false;
        RadioStory = RadioStoryState.NotStarted;
    }
}
