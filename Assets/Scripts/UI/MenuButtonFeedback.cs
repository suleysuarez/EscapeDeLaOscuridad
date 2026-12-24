using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Subtle hover/press animation for the main-menu buttons, plus the interface sounds. It works
// together with the Button colour transition: the Button brightens the fill and this scales the
// whole button a little. Everything uses unscaled time, so it also animates if the game is paused.
[RequireComponent(typeof(RectTransform))]
public class MenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    public float hoverScale = 1.035f;
    public float pressScale = 0.97f;
    public float smooth = 14f;
    public bool hoverSound = true;

    bool hovered;
    bool selected;
    bool pressed;
    float current = 1f;

    void OnDisable()
    {
        hovered = selected = pressed = false;
        current = 1f;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float target = pressed ? pressScale : (hovered || selected ? hoverScale : 1f);
        current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-smooth * Time.unscaledDeltaTime));
        transform.localScale = new Vector3(current, current, 1f);
    }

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
        pressed = true;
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
