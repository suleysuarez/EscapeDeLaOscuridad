using System.Collections;
using UnityEngine;

// A hiding place (wardrobe, shower). E enters it, E again leaves it. Put it on the furniture together with an
// Interactable whose On Interact calls Toggle() (SetupHidingAndCapture does it for the HideSpot* objects).
//
// While hidden the player cannot move, is invisible, and the flashlight is off. The screen goes dark except for a
// narrow slit (the crack between the doors) through which he sees the room, so it is clear that he is inside.
// PlayerStatus tells the monster:
//   IsHidden            the senses almost cannot see or hear him
//   HideSpotPosition    where he is
//   MonsterSawEntering  true only if the monster had line of sight when he went in. If the monster did not
//                       see it, it does not know where he is: it only finds him if it happens to search here.
public class HidingSpot : MonoBehaviour
{
    public string enterPrompt = "Esconderse";
    public string exitPrompt = "Salir del escondite";
    [Tooltip("Seconds the doors take to open or close around the player.")]
    public float doorTime = 0.5f;

    public bool Occupied { get { return occupied; } }

    private Interactable interactable;
    private OpenablePart[] doors;
    private bool occupied;
    private bool busy;

    private Texture2D fadeLeft, fadeRight, white;
    private GUIStyle hintStyle;

    private PlayerMovement movement;
    private Behaviour[] switchedOff;
    private Renderer[] playerRenderers;
    private bool[] rendererWasOn;

    void Start()
    {
        interactable = GetComponent<Interactable>();
        doors = GetComponentsInChildren<OpenablePart>();
        UpdatePrompt();
    }

    // Called by the player (E).
    public void Toggle()
    {
        if (busy) return;

        if (occupied) StartCoroutine(Leave());
        else StartCoroutine(Enter());
    }

    // ---------- Going in ----------

    IEnumerator Enter()
    {
        movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) yield break;

        busy = true;
        NoiseSystem.Make(transform.position, 0.3f, 6f); // opening the doors makes a little noise
        SetDoors(true);

        // Did a monster see him go in? (It is looking at him right now, before he steps in.)
        // In level 2 there are three monsters: any of them can see it, and only the one that saw
        // it will know exactly where he is hiding.
        bool seen = false;
        MonsterBrain witness = null;
        foreach (MonsterSenses senses in FindObjectsByType<MonsterSenses>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (senses == null || !senses.CanSeePlayer) continue;

            seen = true;
            witness = senses.GetComponent<MonsterBrain>();
            break;
        }

        Transform player = movement.transform;
        CharacterController controller = movement.GetComponent<CharacterController>();

        // From now on the player does not control himself: no movement, no steps, no flashlight.
        switchedOff = new Behaviour[]
        {
            movement,
            movement.GetComponent<PlayerRun>(),
            movement.GetComponent<PlayerNoise>(),
            movement.GetComponent<PlayerCrouch>(),
            movement.GetComponentInChildren<FlashlightController>(true)
        };
        foreach (Behaviour b in switchedOff) if (b != null) b.enabled = false;

        Light flashlight = movement.GetComponentInChildren<Light>(true);
        if (flashlight != null) flashlight.enabled = false;

        controller.enabled = false;

        // He curls up and steps into the furniture while the doors open (you can see it in the isometric view).
        PlayerAnimator animator = movement.GetComponent<PlayerAnimator>();
        if (animator != null) animator.SetHiding(true);

        Vector3 from = player.position;
        Vector3 inside = InsidePosition();
        Vector3 goal = new Vector3(inside.x, from.y, inside.z);
        Vector3 way = goal - from;
        way.y = 0f;
        Quaternion fromRotation = player.rotation;
        Quaternion toRotation = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : fromRotation;

        for (float t = 0f; t < doorTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / doorTime);
            player.position = Vector3.Lerp(from, goal, k);
            player.rotation = Quaternion.Slerp(fromRotation, toRotation, Mathf.Min(1f, k * 3f));
            yield return null;
        }

        // Inside: now he is not visible, and he looks out.
        playerRenderers = player.GetComponentsInChildren<Renderer>();
        rendererWasOn = new bool[playerRenderers.Length];
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            rendererWasOn[i] = playerRenderers[i].enabled;
            playerRenderers[i].enabled = false;
        }

        player.position = goal;
        player.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        PlayerStatus.IsHidden = true;
        PlayerStatus.HideSpotPosition = transform.position;
        PlayerStatus.MonsterSawEntering = seen;
        PlayerStatus.SawBrain = witness;

        SetDoors(false);
        occupied = true;
        busy = false;
        UpdatePrompt();
    }

    // ---------- Coming out ----------

    IEnumerator Leave()
    {
        busy = true;
        NoiseSystem.Make(transform.position, 0.3f, 6f);
        SetDoors(true);

        Transform player = movement.transform;
        CharacterController controller = movement.GetComponent<CharacterController>();

        // The doors open: he is visible again (each renderer as it was: in first person the body stays hidden),
        // the dark view from inside is gone, and from now on the monster can see him.
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            if (playerRenderers[i] != null) playerRenderers[i].enabled = rendererWasOn[i];
        }

        PlayerStatus.IsHidden = false;
        PlayerStatus.MonsterSawEntering = false;
        PlayerStatus.SawBrain = null;
        occupied = false;
        UpdatePrompt();

        // He steps out to a free spot in front of the furniture.
        Vector3 from = player.position;
        Vector3 exit = ExitPosition(from.y);
        Vector3 way = exit - from;
        way.y = 0f;
        Quaternion fromRotation = player.rotation;
        Quaternion toRotation = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : fromRotation;
        float duration = doorTime * 0.9f;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            player.position = Vector3.Lerp(from, exit, k);
            player.rotation = Quaternion.Slerp(fromRotation, toRotation, Mathf.Min(1f, k * 3f));
            yield return null;
        }

        player.position = exit;
        controller.enabled = true;

        if (switchedOff != null)
        {
            foreach (Behaviour b in switchedOff) if (b != null) b.enabled = true;
        }

        PlayerAnimator animator = movement.GetComponent<PlayerAnimator>();
        if (animator != null) animator.SetHiding(false);

        yield return new WaitForSeconds(0.6f);
        SetDoors(false);
        busy = false;
    }

    // ---------- Helpers ----------

    void SetDoors(bool open)
    {
        foreach (OpenablePart door in doors) door.SetOpen(open);
    }

    // The middle of the furniture.
    Vector3 InsidePosition()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length > 0)
        {
            Bounds bounds = colliders[0].bounds;
            foreach (Collider c in colliders) bounds.Encapsulate(c.bounds);
            return bounds.center;
        }

        return transform.position;
    }

    // A free spot in front of the furniture (or at its sides if the front is blocked).
    Vector3 ExitPosition(float height)
    {
        Vector3 origin = transform.position;
        Vector3[] directions = { transform.forward, transform.right, -transform.right, -transform.forward };
        float[] distances = { 2.6f, 3.4f, 4.2f };

        foreach (float distance in distances)
        {
            foreach (Vector3 direction in directions)
            {
                Vector3 p = origin + direction * distance;
                p.y = height;

                if (!Physics.CheckCapsule(p + Vector3.down * 0.5f, p + Vector3.up * 0.5f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                {
                    return p;
                }
            }
        }

        Vector3 fallback = origin + transform.forward * 3f;
        fallback.y = height;
        return fallback;
    }

    void UpdatePrompt()
    {
        if (interactable != null)
        {
            interactable.promptText = occupied ? exitPrompt : enterPrompt;
        }
    }

    // ---------- The view from inside ----------

    // Dark wood all around and a thin vertical slit in the middle that "breathes": the crack between the doors.
    void OnGUI()
    {
        if (PauseMenu.IsOpen || !occupied || CaptureSequence.InProgress) return;
        if (Event.current.type != EventType.Repaint) return;

        int previousDepth = GUI.depth;
        GUI.depth = -50;
        if (fadeLeft == null) BuildFadeTextures();

        float w = Screen.width, h = Screen.height;
        float breathe = Mathf.Sin(Time.time * 1.6f);
        float slit = w * (0.085f + 0.008f * breathe);
        float soft = w * 0.05f;
        float cx = w * 0.5f;
        Color wood = new Color(0.025f, 0.015f, 0.01f, 0.985f);

        float leftEdge = cx - slit * 0.5f;
        float rightEdge = cx + slit * 0.5f;

        // The dark parts on each side, with a soft edge towards the slit.
        Fill(new Rect(0f, 0f, leftEdge - soft, h), wood);
        Fill(new Rect(rightEdge + soft, 0f, w - rightEdge - soft, h), wood);

        GUI.color = new Color(1f, 1f, 1f, 0.985f);
        GUI.DrawTexture(new Rect(leftEdge - soft, 0f, soft, h), fadeLeft);
        GUI.DrawTexture(new Rect(rightEdge, 0f, soft, h), fadeRight);
        GUI.color = Color.white;

        // A little darker at the top and the bottom of the slit.
        Fill(new Rect(leftEdge - soft, 0f, slit + soft * 2f, h * 0.08f), new Color(0f, 0f, 0f, 0.55f));
        Fill(new Rect(leftEdge - soft, h * 0.92f, slit + soft * 2f, h * 0.08f), new Color(0f, 0f, 0f, 0.55f));

        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                richText = false
            };
        }

        hintStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(h / 36f), 18, 30);
        hintStyle.normal.textColor = Color.white;
        Rect hintBox = new Rect(w * 0.5f - Mathf.Min(260f, w * 0.44f), h * 0.855f,
            Mathf.Min(520f, w * 0.88f), Mathf.Max(68f, h * 0.105f));
        Fill(hintBox, new Color(0.015f, 0.02f, 0.012f, 0.92f));
        string hint = "ESTÁS ESCONDIDO\n[E]  SALIR DEL ESCONDITE";
        GUI.color = new Color(0f, 0f, 0f, 0.95f);
        GUI.Label(new Rect(hintBox.x + 2f, hintBox.y + 2f, hintBox.width, hintBox.height), hint, hintStyle);
        GUI.color = new Color(1f, 1f, 1f, 1f);
        GUI.Label(hintBox, hint, hintStyle);
        GUI.color = Color.white;
        GUI.depth = previousDepth;
    }

    void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, white);
        GUI.color = previous;
    }

    void BuildFadeTextures()
    {
        white = Texture2D.whiteTexture;

        fadeLeft = new Texture2D(32, 1, TextureFormat.RGBA32, false);   // opaque on the left, clear on the right
        fadeRight = new Texture2D(32, 1, TextureFormat.RGBA32, false);  // the other way round
        fadeLeft.wrapMode = fadeRight.wrapMode = TextureWrapMode.Clamp;

        for (int x = 0; x < 32; x++)
        {
            float a = 1f - Mathf.SmoothStep(0f, 1f, x / 31f);
            fadeLeft.SetPixel(x, 0, new Color(0.025f, 0.015f, 0.01f, a));
            fadeRight.SetPixel(31 - x, 0, new Color(0.025f, 0.015f, 0.01f, a));
        }

        fadeLeft.Apply();
        fadeRight.Apply();
    }
}
