using UnityEngine;

// Small bridge between the inventory and the first-level progression. The existing key systems
// (KeyContainer and Key_Pickup) only call PlayerItems.Add; this observer notices it once, shows the
// discreet message and puts the existing MonsterBrain into its alerted behaviour.
public class Level1KeyObserver : MonoBehaviour
{
    public string keyItemName = "Llave";

    private PlayerItems items;
    private bool alertSent;
    private GUIStyle objectiveStyle;

    void Update()
    {
        if (items == null) items = FindFirstObjectByType<PlayerItems>();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!PauseMenu.IsOpen && Time.timeScale > 0f && Input.GetKeyDown(KeyCode.F6) &&
            items != null && !items.Has(keyItemName))
        {
            items.Add(keyItemName);
            PlayerInteractor.ShowMessage("[PRUEBA] Se agregó la llave al inventario.", 2.5f);
        }
#endif

        if (items == null || !items.Has(keyItemName)) return;

        if (Level1Progress.NotifyKeyFound())
        {
            PlayerInteractor.ShowMessage("Has encontrado la llave", 3f);
        }

        // The brain may still be starting up; keep trying until it exists.
        if (!alertSent)
        {
            MonsterBrain brain = FindFirstObjectByType<MonsterBrain>();
            if (brain != null)
            {
                brain.SetAlert(true);
                Door entrance = GameObject.Find("Door_MainEntrance")?.GetComponent<Door>();
                if (entrance != null)
                {
                    // Prefer the existing patrol points around the front entrance for a
                    // while after the key is found. The monster still walks there via NavMesh.
                    brain.PreferPatrolArea(entrance.transform.position, 0f, 18f, 75f);
                }
                alertSent = true;
            }
        }
    }

    void OnGUI()
    {
        if (PauseMenu.IsOpen || CaptureSequence.InProgress || Level1Progress.Escaped) return;
        if (objectiveStyle == null)
        {
            objectiveStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperCenter,
                fontSize = Mathf.Max(15, Mathf.RoundToInt(Screen.height / 48f)),
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            objectiveStyle.normal.textColor = new Color(0.92f, 0.88f, 0.8f);
        }

        if (items == null) items = FindFirstObjectByType<PlayerItems>();
        bool hasKey = items != null && items.Has(keyItemName);
        string objective;
        if (Level1Progress.DoorUnlocked)
            objective = "Sal por la puerta abierta para llegar al bosque.";
        else if (hasKey)
            objective = "Usa la llave en la puerta principal.";
        else if (Level1Progress.KeyFound)
            objective = "Recupera la llave y úsala en la puerta principal.";
        else
            objective = "Encuentra la llave: está escondida en uno de los muebles.";

        Rect rect = new Rect(Screen.width * 0.16f, Screen.height * 0.035f, Screen.width * 0.68f, 34f);
        Color previous = GUI.color;
        GUI.color = Color.black;
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), objective, objectiveStyle);
        GUI.color = previous;
        GUI.Label(rect, objective, objectiveStyle);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GUIStyle hint = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.LowerLeft };
        hint.normal.textColor = new Color(0.72f, 0.76f, 0.68f, 0.8f);
        GUI.Label(new Rect(12f, Screen.height - 28f, 240f, 22f), "F6: obtener llave (prueba)", hint);
#endif
    }
}
