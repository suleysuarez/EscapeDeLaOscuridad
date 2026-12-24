using UnityEngine;

// F toggles the light, but only while the player carries the flashlight (the item named
// "Linterna" is in PlayerItems). Picking it up and dropping it is handled by the
// Interactable on the pickup and by PlayerItems (G drops the selected item).
public class FlashlightController : MonoBehaviour
{
    [Tooltip("If true, F works even without carrying the item (for testing).")]
    public bool startsUnlocked = false;

    [Tooltip("Must match the item name used in PlayerItems.")]
    public string itemName = "Linterna";

    private Light flashlight;
    private PlayerItems playerItems;

    public Light FlashlightLight
    {
        get
        {
            if (flashlight == null) flashlight = GetComponent<Light>() ?? GetComponentInChildren<Light>(true);
            return flashlight;
        }
    }

    void Start()
    {
        flashlight = GetComponent<Light>() ?? GetComponentInChildren<Light>(true);
        playerItems = GetComponentInParent<PlayerItems>();

        if (flashlight != null)
        {
            flashlight.enabled = false;
        }
    }

    void Update()
    {
        if (flashlight == null) return;

        bool carrying = startsUnlocked || (playerItems != null && playerItems.Has(itemName));

        if (!carrying)
        {
            // Dropped: the light goes out with it.
            flashlight.enabled = false;
            return;
        }

        if (Input.GetKeyDown(KeyCode.F))
        {
            flashlight.enabled = !flashlight.enabled;
            InteractionSounds.Flashlight(flashlight.transform.position);
        }
    }

    // Still called by the pickup's On Interact event. Carrying is now decided by
    // PlayerItems, so there is nothing to do here.
    public void Unlock()
    {
    }
}
