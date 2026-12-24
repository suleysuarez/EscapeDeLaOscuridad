using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Drives the visual state of a glass button: the panel brightens progressively on hover, the rim
// shader speeds up its travelling highlight, the soft halo grows and the whole slab scales a
// little. On press it darkens and shrinks, so the click feels physical. The JUGAR button also
// keeps a faint breathing glow while idle.
//
// The Button itself uses no colour transition (Transition.None): every animated value is handled
// here with unscaled time, so the menu still reacts when the game is paused.
[RequireComponent(typeof(Button))]
public class MenuGlassButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    [Header("Layers (filled by MainMenuBuilder)")]
    public Image panel;
    public Image rim;
    public Image aura;
    public Image shadow;
    public TextMeshProUGUI label;

    [Header("Colour")]
    public Color idlePanelTint = Color.white;
    public Color hoverPanelTint = new Color(1.16f, 1.13f, 1.13f, 1f);
    public Color pressPanelTint = new Color(0.80f, 0.77f, 0.77f, 1f);
    public Color idleText = new Color(0.90f, 0.88f, 0.85f, 1f);
    public Color hoverText = new Color(1f, 0.98f, 0.94f, 1f);

    [Header("Rim shader")]
    public float idleRimGlow = 0.62f;
    public float hoverRimGlow = 1.55f;
    public float idleSweep = 0.30f;
    public float hoverSweep = 1.20f;
    [Range(0f, 1f)] public float idleRimAlpha = 0.60f;
    [Range(0f, 1f)] public float hoverRimAlpha = 1f;

    [Header("Halo")]
    [Range(0f, 1f)] public float idleAura = 0.045f;
    [Range(0f, 1f)] public float hoverAura = 0.34f;
    [Tooltip("Amplitude of the slow breathing halo. Only the main JUGAR button uses it.")]
    [Range(0f, 0.2f)] public float breathe = 0f;
    public float breatheSpeed = 0.34f;

    [Header("Motion")]
    public float hoverScale = 1.035f;
    public float pressScale = 0.975f;
    public float smooth = 13f;
    public bool hoverSound = true;

    Button button;
    Material rimMaterial;
    Color auraTint = Color.white;
    bool auraCaptured;
    bool hovered;
    bool selected;
    bool pressed;
    float highlight;
    float pressAmount;
    float scale = 1f;

    void Awake()
    {
        button = GetComponent<Button>();
    }

    void OnEnable()
    {
        scale = 1f;
        highlight = 0f;
        pressAmount = 0f;
        transform.localScale = Vector3.one;
    }

    void OnDisable()
    {
        hovered = selected = pressed = false;
        highlight = pressAmount = 0f;
        scale = 1f;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float ease = 1f - Mathf.Exp(-smooth * dt);

        bool interactive = button == null || button.IsInteractable();

        // A pointer hover lights the button fully; keyboard selection only warms it up a little,
        // so the automatic selection at start does not hide the slow idle breathing.
        float targetHighlight = !interactive ? 0f : hovered ? 1f : selected ? 0.36f : 0f;
        highlight = Mathf.Lerp(highlight, targetHighlight, ease);
        pressAmount = Mathf.Lerp(pressAmount, pressed && interactive ? 1f : 0f, ease);

        float targetScale = !interactive ? 1f :
            pressed ? pressScale : 1f + (hoverScale - 1f) * highlight;
        scale = Mathf.Lerp(scale, targetScale, ease);
        transform.localScale = new Vector3(scale, scale, 1f);

        float wave = (Mathf.Sin(Time.unscaledTime * breatheSpeed * Mathf.PI * 2f) + 1f) * 0.5f;
        float breath = breathe * wave * (1f - highlight * 0.55f);

        if (panel != null)
        {
            Color colour = Color.Lerp(idlePanelTint, hoverPanelTint, highlight);
            panel.color = Color.Lerp(colour, pressPanelTint, pressAmount);
        }

        if (aura != null)
        {
            // Captured lazily: the builder adds this component before filling the aura reference.
            if (!auraCaptured)
            {
                auraTint = aura.color;
                auraCaptured = true;
            }

            float alpha = Mathf.Lerp(idleAura, hoverAura, highlight) + breath;
            if (pressAmount > 0f) alpha *= Mathf.Lerp(1f, 0.72f, pressAmount);
            aura.color = new Color(auraTint.r, auraTint.g, auraTint.b, Mathf.Clamp01(alpha));
        }

        if (shadow != null)
        {
            Color shadowColor = shadow.color;
            shadowColor.a = Mathf.Lerp(0.50f, 0.66f, highlight);
            shadow.color = shadowColor;
        }

        if (rim != null)
        {
            if (rimMaterial == null) rimMaterial = rim.material;
            if (rimMaterial != null)
            {
                rimMaterial.SetFloat("_BaseGlow", Mathf.Lerp(idleRimGlow, hoverRimGlow, highlight));
                rimMaterial.SetFloat("_SweepStrength", Mathf.Lerp(idleSweep, hoverSweep, highlight));
            }

            Color rimColor = rim.color;
            rimColor.a = Mathf.Lerp(idleRimAlpha, hoverRimAlpha, highlight);
            rim.color = rimColor;
        }

        if (label != null)
        {
            label.color = Color.Lerp(idleText, hoverText, highlight);
        }
    }

    void OnDestroy()
    {
        // The material is created per button by the builder, so it must be released with it.
        if (rimMaterial != null) Destroy(rimMaterial);
    }

    // ================================================================ INPUT

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (hoverSound) MenuSounds.Hover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
    }
}
