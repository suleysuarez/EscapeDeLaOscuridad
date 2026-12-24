using UnityEngine;

// A pickup of the second level (one of the three batteries of the radio). It reuses the interaction
// and the item bar of level 1: the object marks itself as found, the item goes to PlayerItems and the
// object disappears. If the player drops the battery later, it can be picked up again with E.
[RequireComponent(typeof(Interactable))]
public class Level2Pickup : MonoBehaviour
{
    [Tooltip("Name of the item in the PlayerItems bar (e.g. 'Bateria1', 'Bateria2', 'Bateria3').")]
    public string itemName = "Bateria1";

    [Tooltip("Message shown when the player picks it up.")]
    public string pickupMessage = "Has encontrado una batería";

    [Tooltip("Mark this battery as found in the shared counter (Level2Progress.BatteriesCollected).")]
    public bool isRadioBattery = true;

    private Interactable interactable;

    void Start()
    {
        interactable = GetComponent<Interactable>();
        if (interactable != null) interactable.onInteract.AddListener(PickUp);
        else Debug.LogWarning("Level2Pickup: the object needs an Interactable.", this);
    }

    public void PickUp()
    {
        PlayerItems items = FindFirstObjectByType<PlayerItems>();
        if (items != null) items.Add(itemName);

        if (isRadioBattery)
        {
            Level2Progress.BatteriesCollected++;
            // Clamp to 3 just in case.
            if (Level2Progress.BatteriesCollected > 3) Level2Progress.BatteriesCollected = 3;
        }

        PlayerInteractor.ShowMessage(pickupMessage + "  [" + itemName + "]", 3f);
        gameObject.SetActive(false);
    }
}
