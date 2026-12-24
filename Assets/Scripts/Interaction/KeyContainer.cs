using UnityEngine;

// A piece of furniture the player can open and close (fridge, drawer, cabinet...).
// Needs an Interactable on the same object whose On Interact calls Search().
// Each press of E opens or closes its doors and drawers (OpenablePart). The first time it
// is opened, the player finds out whether it holds the key; KeySpawner decides which one does.
public class KeyContainer : MonoBehaviour
{
    public bool holdsKey;

    [Tooltip("Must match the item name used in PlayerItems.")]
    public string keyItemName = "Llave";

    public string openPrompt = "Abrir";
    public string closePrompt = "Cerrar";

    private OpenablePart[] parts;
    private Interactable interactable;
    private bool isOpen;
    private bool searched;

    void Start()
    {
        parts = GetComponentsInChildren<OpenablePart>();
        interactable = GetComponent<Interactable>();
        UpdatePrompt();
    }

    public void Search()
    {
        isOpen = !isOpen;

        foreach (OpenablePart part in parts)
        {
            part.SetOpen(isOpen);
        }

        UpdatePrompt();
        NoiseSystem.Make(transform.position, 0.35f, 7f); // drawers and doors of furniture are heard
        InteractionSounds.Furniture(transform.position);

        // Only the first time it is opened do we look inside.
        if (!isOpen || searched) return;
        searched = true;

        if (holdsKey)
        {
            PlayerItems items = FindFirstObjectByType<PlayerItems>();
            if (items != null) items.Add(keyItemName);
            // Level1KeyObserver shows the single "Has encontrado la llave" message and raises the alert.
        }
        else
        {
            PlayerInteractor.ShowMessage("No hay nada aquí");
        }
    }

    void UpdatePrompt()
    {
        if (interactable != null)
        {
            interactable.promptText = isOpen ? closePrompt : openPrompt;
        }
    }
}
