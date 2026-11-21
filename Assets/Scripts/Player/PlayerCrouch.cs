using UnityEngine;

// Hold Left Ctrl to crouch: slower (half speed), quieter (the monster hears the steps from much closer) and a bit
// harder to notice. It does not change the CharacterController (its size stays as it is): it only multiplies the
// speed that PlayerMovement uses. It runs right after PlayerRun, which sets the speed first.
[RequireComponent(typeof(PlayerMovement))]
[DefaultExecutionOrder(-9)]
public class PlayerCrouch : MonoBehaviour
{
    public KeyCode key = KeyCode.LeftControl;
    [Range(0.2f, 1f)] public float speedMultiplier = 0.5f;

    // True while the key is held (also read by PlayerRun before this script runs this frame).
    public bool WantsToCrouch { get { return Input.GetKey(key) && !PlayerStatus.IsHidden; } }

    public bool IsCrouching { get; private set; }

    private PlayerMovement movement;

    void Start()
    {
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        IsCrouching = WantsToCrouch;

        if (IsCrouching)
        {
            movement.speed *= speedMultiplier;
        }
    }
}
