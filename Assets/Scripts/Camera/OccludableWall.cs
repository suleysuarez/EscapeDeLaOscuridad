using UnityEngine;
using UnityEngine.Rendering;

// Marks a wall that can be hidden when it blocks the camera's view of the player.
// A hidden wall is not drawn, but it still casts shadows (so it keeps blocking
// light) and its collider keeps working.
public class OccludableWall : MonoBehaviour
{
    private Renderer[] renderers;
    private ShadowCastingMode[] originalModes;
    private bool hidden;

    void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        originalModes = new ShadowCastingMode[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            originalModes[i] = renderers[i].shadowCastingMode;
        }
    }

    public void SetHidden(bool value)
    {
        if (value == hidden)
        {
            return;
        }

        hidden = value;

        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : originalModes[i];
        }
    }
}
