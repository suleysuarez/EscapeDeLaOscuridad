using UnityEditor;
using UnityEngine;

// Starts the automatic behavior tests of the monster (see MonsterBehaviorTests).
// Tools > Escape > Run Monster Behavior Tests. It enters Play Mode, runs everything with the time sped up and
// leaves Play Mode by itself when it is done. The report goes to the Console and to docs/monster_behavior_report.txt.
public static class RunMonsterBehaviorTests
{
    [MenuItem("Tools/Escape/Run Monster Behavior Tests")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Escape de la oscuridad", "Detén el modo Play antes de lanzar las pruebas.", "OK");
            return;
        }

        bool go = EditorUtility.DisplayDialog("Escape de la oscuridad",
            "Las pruebas entran en Play Mode, simulan situaciones con el monstruo (patrulla, detección, persecución, " +
            "escondites y una huida) y salen solas.\n\n" +
            "Duran unos 3-4 minutos. NO toques el teclado ni el ratón mientras corren.\n\n" +
            "El informe queda en la Console y en docs/monster_behavior_report.txt.",
            "Empezar", "Cancelar");

        if (go) MonsterBehaviorTests.RequestRun();
    }
}
