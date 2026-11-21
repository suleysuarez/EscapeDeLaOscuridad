using UnityEngine;

// Hold Shift to run. It does not change PlayerMovement: it only multiplies the public "speed" of
// PlayerMovement while the key is held. A little slower than the monster when it chases (5.6),
// so running buys distance but the monster slowly closes in: the player has to use doors and hiding places.
[RequireComponent(typeof(PlayerMovement))]
[DefaultExecutionOrder(-10)] // before PlayerMovement.Update so the new speed is used in the same frame
public class PlayerRun : MonoBehaviour
{
    public float runMultiplier = 1.35f;

    public bool IsRunning { get; private set; }

    private PlayerMovement movement;
    private PlayerCrouch crouch;
    private float baseSpeed;

    void Start()
    {
        movement = GetComponent<PlayerMovement>();
        crouch = GetComponent<PlayerCrouch>();
        baseSpeed = movement.speed;
    }

    void Update()
    {
        // Crouching wins: nobody runs while crouched.
        bool crouching = crouch != null && crouch.WantsToCrouch;
        bool shift = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && !crouching;
        bool moving = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D);

        IsRunning = shift && moving;
        movement.speed = shift ? baseSpeed * runMultiplier : baseSpeed;
    }
}
