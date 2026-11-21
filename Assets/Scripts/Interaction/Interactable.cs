using UnityEngine;
using UnityEngine.Events;

// Marks an object as something the player can use with the E key.
// Needs a Collider (trigger or not) so PlayerInteractor can find it.
public class Interactable : MonoBehaviour
{
    [Tooltip("Text shown on screen, e.g. 'Recoger llave'.")]
    public string promptText = "Interactuar";

    [Tooltip("Actions to run when the player presses E.")]
    public UnityEvent onInteract = new UnityEvent();

    public void Interact()
    {
        onInteract.Invoke();
    }
}
