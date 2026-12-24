using UnityEngine;

// Lives on the Player. Finds the closest Interactable in range,
// shows a "Presiona E" prompt and triggers it when E is pressed.
public class PlayerInteractor : MonoBehaviour
{
    public float interactRadius = 1.8f;
    public KeyCode interactKey = KeyCode.E;
    public int promptFontSize = 16;

    [Tooltip("How far above the object the prompt floats, in world units.")]
    public float promptHeight = 0.4f;

    private Interactable current;
    private Bounds currentBounds;
    private GUIStyle promptStyle;

    void Update()
    {
        current = FindClosest();

        if (current != null && Input.GetKeyDown(interactKey))
        {
            current.Interact();
        }
    }

    Interactable FindClosest()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position, interactRadius, ~0, QueryTriggerInteraction.Collide);

        Interactable best = null;
        float bestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            Interactable candidate = hit.GetComponentInParent<Interactable>();
            if (candidate == null || !candidate.enabled) continue;

            // Measure to the collider surface instead of the interactable's transform.
            // Hinged doors place that transform at the hinge, away from the usable leaf,
            // which otherwise forces the player to stand at the edge of the doorway.
            float distance = (hit.ClosestPoint(transform.position) - transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
                currentBounds = hit.bounds;
            }
        }

        return best;
    }

    // Short message in the middle of the screen, e.g. "No hay nada aqui".
    private static string messageText;
    private static float messageUntil;

    public static void ShowMessage(string text, float seconds = 2.5f)
    {
        messageText = text;
        messageUntil = Time.time + seconds;
    }

    void OnGUI()
    {
        if (PauseMenu.IsOpen) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = promptFontSize,
                fontStyle = FontStyle.Bold
            };
            promptStyle.normal.textColor = Color.white;
        }

        if (!string.IsNullOrEmpty(messageText) && Time.time < messageUntil)
        {
            Rect messageRect = new Rect(0f, Screen.height * 0.3f, Screen.width, 40f);
            Color old = GUI.color;
            GUI.color = Color.black;
            GUI.Label(new Rect(messageRect.x + 1f, messageRect.y + 1f, messageRect.width, messageRect.height), messageText, promptStyle);
            GUI.color = old;
            GUI.Label(messageRect, messageText, promptStyle);
        }

        if (current == null) return;

        string text = "[E] " + current.promptText;
        float x = Screen.width * 0.5f;
        float y = Screen.height * 0.8f; // fallback: bottom of the screen if there is no camera

        // Show the prompt above the object it belongs to.
        Camera cam = Camera.main;
        if (cam != null)
        {
            // Tall objects (doors, wardrobes): keep the prompt near eye level instead of far above.
            float anchorY = Mathf.Min(currentBounds.max.y + promptHeight, transform.position.y + 1.5f);
            Vector3 anchor = new Vector3(currentBounds.center.x, anchorY, currentBounds.center.z);
            Vector3 screen = cam.WorldToScreenPoint(anchor);

            if (screen.z > 0f)
            {
                x = screen.x;
                y = Screen.height - screen.y; // GUI y goes down, screen y goes up
            }
        }

        Rect rect = new Rect(x - 150f, y - 20f, 300f, 40f);

        // Dark copy behind the text so it stays readable on any background.
        Color previous = GUI.color;
        GUI.color = Color.black;
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, promptStyle);
        GUI.color = previous;
        GUI.Label(rect, text, promptStyle);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
