using System;
using System.Collections.Generic;
using UnityEngine;

// Lives on the Player. Keeps the list of carried items (by name), draws them as a bar of
// icons at the bottom of the screen and lets the player drop the selected one.
//   - Select: keys 1..9 or the mouse wheel. The selected slot is highlighted.
//   - Drop: G puts the selected item back in the world (its "Pickup Object" is shown in
//     front of the player and can be picked up again with E).
// Call Add("Llave") / Remove("Llave") from an Interactable's On Interact event or from
// other scripts; Has("Llave") tells whether the player carries it.
// Item names must match an entry in "Icons"; without a picture the name is drawn as text.
public class PlayerItems : MonoBehaviour
{
    [Serializable]
    public class ItemIcon
    {
        public string itemName;
        public Texture2D icon;
        [Tooltip("The object in the scene that is hidden when picked up and shown again when dropped.")]
        public GameObject pickupObject;
    }

    public List<ItemIcon> icons = new List<ItemIcon>();
    public int slotSize = 48;
    public int fontSize = 11;
    public KeyCode dropKey = KeyCode.G;
    public float dropDistance = 0.9f;

    private readonly List<string> items = new List<string>();
    private int selected;
    private GUIStyle slotStyle;

    public bool Has(string itemName)
    {
        return items.Contains(itemName);
    }

    public void Add(string itemName)
    {
        if (!items.Contains(itemName))
        {
            items.Add(itemName);
            selected = items.Count - 1; // the new item becomes the selected one
            InteractionSounds.Pickup(transform.position);
        }
    }

    public void Remove(string itemName)
    {
        items.Remove(itemName);
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, items.Count - 1));
    }

    void Update()
    {
        // Inside a hiding place the player only has E: he cannot change or drop what he carries.
        if (items.Count == 0 || PlayerStatus.IsHidden) return;

        for (int i = 0; i < items.Count && i < 9; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                selected = i;
            }
        }

        float wheel = Input.mouseScrollDelta.y;
        if (wheel > 0f) selected = (selected + items.Count - 1) % items.Count;
        else if (wheel < 0f) selected = (selected + 1) % items.Count;

        if (Input.GetKeyDown(dropKey))
        {
            DropSelected();
        }
    }

    void DropSelected()
    {
        string itemName = items[selected];
        ItemIcon entry = FindEntry(itemName);

        if (entry == null || entry.pickupObject == null)
        {
            Debug.LogWarning("PlayerItems: '" + itemName + "' has no Pickup Object assigned in Icons, so it cannot be dropped.");
            return;
        }

        Remove(itemName);
        NoiseSystem.Make(transform.position, 0.5f, 8f); // an item hitting the floor is heard

        Vector3 dropPosition = FindDropPosition();
        entry.pickupObject.transform.position = dropPosition;
        entry.pickupObject.transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + 90f, 0f);
        entry.pickupObject.SetActive(true);
        InteractionSounds.Drop(dropPosition);
    }

    Vector3 FindDropPosition()
    {
        Vector3 chest = transform.position;
        Vector3 forward = transform.forward;
        float distance = dropDistance;

        // Do not drop inside a wall or a piece of furniture.
        if (Physics.Raycast(chest, forward, out RaycastHit wallHit, dropDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            distance = Mathf.Max(0.2f, wallHit.distance - 0.3f);
        }

        Vector3 point = chest + forward * distance;

        // Fall to whatever is below: floor or a table.
        if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit groundHit, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            point.y = groundHit.point.y + 0.02f;
        }
        else
        {
            point.y = 0.02f;
        }

        return point;
    }

    ItemIcon FindEntry(string itemName)
    {
        foreach (ItemIcon entry in icons)
        {
            if (entry.itemName == itemName) return entry;
        }
        return null;
    }

    void OnGUI()
    {
        if (PauseMenu.IsOpen || items.Count == 0) return;

        if (slotStyle == null)
        {
            slotStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            slotStyle.normal.textColor = Color.white;
        }

        const int spacing = 6;
        const int padding = 4;
        float totalWidth = items.Count * slotSize + (items.Count - 1) * spacing;
        float x = (Screen.width - totalWidth) * 0.5f;
        float y = Screen.height - slotSize - 24; // margin keeps the highlight border inside the view

        for (int i = 0; i < items.Count; i++)
        {
            string item = items[i];
            Rect slot = new Rect(x, y, slotSize, slotSize);
            ItemIcon entry = FindEntry(item);
            Texture2D icon = entry != null ? entry.icon : null;

            if (icon != null)
            {
                GUI.Box(slot, GUIContent.none, slotStyle);
                GUI.DrawTexture(
                    new Rect(x + padding, y + padding, slotSize - padding * 2, slotSize - padding * 2),
                    icon, ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.Box(slot, item, slotStyle);
            }

            if (i == selected)
            {
                // Slightly outside the slot, drawn after the box so nothing covers it.
                Rect outer = new Rect(slot.x - 2f, slot.y - 2f, slot.width + 4f, slot.height + 4f);
                DrawBorder(outer, 2, new Color(1f, 0.85f, 0.2f));
            }

            x += slotSize + spacing;
        }
    }

    static void DrawBorder(Rect r, float thickness, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
