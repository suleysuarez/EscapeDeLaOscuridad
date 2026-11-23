using UnityEngine;

// The ears of the game. The AudioListener normally sits on the camera, but in the isometric view the camera is
// about 20 units away from the player, so every 3D sound (the monster's steps and breathing) would arrive as if it
// came from far away, almost silent. This puts the listener at the player's head instead, turned like the camera
// (only its horizontal direction), so left and right are the same as on the screen.
// Created by AmbientAudio when the level starts: nothing to set up.
public class ListenerRig : MonoBehaviour
{
    private Transform player;
    private Camera view;

    public static void Ensure()
    {
        if (FindFirstObjectByType<ListenerRig>() != null) return;

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) return;

        // Only one AudioListener can work at a time: the camera's one is switched off.
        foreach (AudioListener existing in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            existing.enabled = false;
        }

        GameObject go = new GameObject("AudioListenerRig");
        go.AddComponent<AudioListener>();
        ListenerRig rig = go.AddComponent<ListenerRig>();
        rig.player = movement.transform;
        rig.Follow();
    }

    void LateUpdate()
    {
        Follow();
    }

    void Follow()
    {
        if (player == null) return;

        if (view == null) view = Camera.main;

        Vector3 forward = view != null ? view.transform.forward : player.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = player.forward;

        transform.position = player.position + Vector3.up * 1.5f;
        transform.rotation = Quaternion.LookRotation(forward);
    }
}
