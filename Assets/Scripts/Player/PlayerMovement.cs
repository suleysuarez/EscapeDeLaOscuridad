
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public float speed = 4f;
    public float gravity = -9.81f;
    public float rotationSpeed = 720f;
    [Tooltip("Fuerza del salto (tecla Space). Útil para salir si el jugador queda atrapado.")]
    public float jumpForce = 6f;

    private CharacterController controller;
    private Vector3 verticalVelocity;
    private Transform cameraTransform;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    void Update()
    {
        // Si el CharacterController está inactivo (escondido o subiendo escalera), no mover.
        if (controller == null || !controller.enabled) return;
        float horizontal = 0f;
        float vertical = 0f;

        if (Input.GetKey(KeyCode.A)) horizontal = -1f;
        if (Input.GetKey(KeyCode.D)) horizontal = 1f;
        if (Input.GetKey(KeyCode.S)) vertical = -1f;
        if (Input.GetKey(KeyCode.W)) vertical = 1f;

        // Salto con Space para salir si el jugador queda atrapado.
        bool jump = Input.GetKeyDown(KeyCode.Space);

        // Movement is relative to the camera, so W always goes "up" on screen.
        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;

        if (cameraTransform != null)
        {
            forward = cameraTransform.forward;
            forward.y = 0f;
            forward.Normalize();

            right = cameraTransform.right;
            right.y = 0f;
            right.Normalize();
        }

        Vector3 movement = right * horizontal + forward * vertical;
        movement = Vector3.ClampMagnitude(movement, 1f);

        controller.Move(movement * speed * Time.deltaTime);

        if (movement.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(movement, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        if (controller.isGrounded && verticalVelocity.y < 0)
        {
            verticalVelocity.y = -2f;
        }

        // Aplicar salto si está en el suelo o en el aire (para salir de atascos).
        if (jump)
        {
            verticalVelocity.y = jumpForce;
        }

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }
}

