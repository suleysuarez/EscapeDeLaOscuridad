using UnityEngine;
using UnityEngine.SceneManagement;

// Puts the shared (static) state back to normal every time a scene loads, so that "Reintentar"
// (reloading the level) starts clean: normal time, nobody hidden, mouse not captured by the last scene.
public static class GameReset
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Reset();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Reset();
    }

    static void Reset()
    {
        Time.timeScale = 1f;
        PlayerStatus.IsHidden = false;
        PlayerStatus.MonsterSawEntering = false;
        PlayerStatus.HideSpotPosition = Vector3.zero;
        PlayerStatus.SawBrain = null;
        Level1Progress.Reset();
        Level2Progress.Reset();
    }
}
