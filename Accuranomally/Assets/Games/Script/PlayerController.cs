using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public Transform cameraTransform;
    public Animator animator;          // optional
    public float walkSpeed = 4f;
    public float runSpeed = 4f;
    public float jumpHeight = 1f;
    public float gravity = -20f;
    public float turnSpeed = 15f;

    CharacterController controller;
    float verticalSpeed;

    void Awake() => controller = GetComponent<CharacterController>();

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || cameraTransform == null) return;

        Vector2 input = new Vector2(
            (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
            (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
        input = Vector2.ClampMagnitude(input, 1f);
        bool running = kb.leftShiftKey.isPressed;

        // character always faces where the camera looks (shooter style)
        Quaternion yaw = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, yaw, turnSpeed * Time.deltaTime);

        Vector3 move = yaw * new Vector3(input.x, 0f, input.y) * (running ? runSpeed : walkSpeed);

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        if (controller.isGrounded && kb.spaceKey.wasPressedThisFrame)
            verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
        verticalSpeed += gravity * Time.deltaTime;
        move.y = verticalSpeed;

        controller.Move(move * Time.deltaTime);

        if (animator != null)
        {
            float amount = 1f;   // run animations only
            animator.SetFloat("MoveX", input.x * amount, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveY", input.y * amount, 0.1f, Time.deltaTime);
        }
    }
}
