using UnityEngine;
using UnityEngine.SceneManagement;

// Small trigger placed just outside the front door. It only fires when the door is really open,
// so the closed door can never be skipped (the key is used up when the door is unlocked).
// Once it fires it shows a quiet victory screen and freezes the level. From there E goes on to the
// next level (the forest) and R repeats this one.
[RequireComponent(typeof(BoxCollider))]
public class Level1Exit : MonoBehaviour
{
    public Door exitDoor;
    public string title = "Has escapado";
    public string subtitle = "Nivel 1 completado";

    [Tooltip("Scene loaded when the player presses E. Empty = stay on this screen.")]
    public string nextSceneName = "Level2_Forest";

    private bool finished;
    private bool leaving;
    private float transitionStartedAt;
    private const float TransitionDuration = 0.9f;
    private GUIStyle titleStyle;
    private GUIStyle textStyle;

    void Awake()
    {
        // A kinematic body makes trigger callbacks reliable with the player's
        // CharacterController, without adding forces or changing the level physics.
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    void OnTriggerEnter(Collider other)
    {
        TryExit(other);
    }

    void OnTriggerStay(Collider other)
    {
        // The player can enter this trigger while approaching the door. Check again as
        // they cross the doorway so opening the door mid-overlap still leads to level 2.
        TryExit(other);
    }

    void TryExit(Collider other)
    {
        if (finished || Level1Progress.Escaped) return;

        PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
        if (movement == null) return;

        if (exitDoor == null || !exitDoor.IsOpen) return;

        // Do not freeze the player just for touching the trigger from inside. The
        // character's center must pass the front wall plane before the transition starts.
        if (movement.transform.position.z >= exitDoor.transform.position.z - 0.55f) return;

        Level1Progress.Escaped = true;
        finished = true;
        PlayerInteractor.ShowMessage(title, 3f);
        Freeze(movement);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
        leaving = true;
        transitionStartedAt = Time.unscaledTime;
        StartCoroutine(LoadNextLevelAfterFade());
    }

    void Freeze(PlayerMovement movement)
    {
        Behaviour[] components =
        {
            movement,
            movement.GetComponent<PlayerRun>(),
            movement.GetComponent<PlayerNoise>(),
            movement.GetComponent<PlayerCrouch>(),
            movement.GetComponent<PlayerFootsteps>(),
            movement.GetComponent<PlayerInteractor>(),
            movement.GetComponent<PlayerItems>(),
            movement.GetComponentInChildren<FlashlightController>(true)
        };

        foreach (Behaviour component in components)
        {
            if (component != null) component.enabled = false;
        }

        CameraViewSwitch view = FindFirstObjectByType<CameraViewSwitch>();
        if (view != null) view.enabled = false;

        // Level 1 has one monster, but the screen must also work with more than one.
        foreach (MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            brain.showDebug = false;
            brain.enabled = false;

            MonsterSenses senses = brain.GetComponent<MonsterSenses>();
            if (senses != null) senses.enabled = false;

            MonsterNavigation navigation = brain.GetComponent<MonsterNavigation>();
            if (navigation != null) navigation.enabled = false;

            UnityEngine.AI.NavMeshAgent agent = brain.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
        }

        ScareDirector scares = FindFirstObjectByType<ScareDirector>();
        if (scares != null) scares.enabled = false;
    }

    void Update()
    {
        if (!finished || leaving) return;

        if (Input.GetKeyDown(KeyCode.R))
        {
            Time.timeScale = 1f;
            ReloadCurrent();
        }
    }

    System.Collections.IEnumerator LoadNextLevelAfterFade()
    {
        while (Time.unscaledTime - transitionStartedAt < TransitionDuration)
            yield return null;

        string path = "Assets/Scenes/" + nextSceneName + ".unity";
        Time.timeScale = 1f;
        int index = SceneUtility.GetBuildIndexByScenePath(path);

        if (index >= 0)
        {
            SceneManager.LoadScene(index);
            yield break;
        }

#if UNITY_EDITOR
        // In the Editor the scene may not be in the Build Settings yet: this works either way.
        if (System.IO.File.Exists(path))
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                path, new LoadSceneParameters(LoadSceneMode.Single));
            yield break;
        }
#endif

        // Keep the failure visible if a build is missing the linked next scene.
        Debug.LogError("Level1Exit: no está disponible la escena siguiente: " + path, this);
        leaving = false;
        PlayerInteractor.ShowMessage("La siguiente escena no está disponible", 3f);
    }

    void ReloadCurrent()
    {
#if UNITY_EDITOR
        // Works both when the scene is in Build Settings and when it is opened directly.
        if (SceneManager.GetActiveScene().buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                SceneManager.GetActiveScene().path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUI()
    {
        if (PauseMenu.IsOpen || !finished) return;

        EnsureStyles();

        float elapsed = Time.unscaledTime - transitionStartedAt;
        float fade = Mathf.Clamp01(elapsed / TransitionDuration);
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, 1f - fade);

        float centerY = Screen.height * 0.42f;
        GUI.Label(new Rect(0f, centerY, Screen.width, 80f), title, titleStyle);
        GUI.Label(new Rect(0f, centerY + 70f, Screen.width, 40f), subtitle, textStyle);
        GUI.color = previous;
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(32, Screen.height / 14),
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.92f, 0.88f, 0.79f) }
        };

        textStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(15, Screen.height / 42),
            normal = { textColor = new Color(0.78f, 0.75f, 0.69f) }
        };
    }
}
