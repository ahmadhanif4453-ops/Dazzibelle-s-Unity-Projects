using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;                                  // the player
    public Vector3 shoulder = new Vector3(0.55f, 1.6f, 0f);   // right, up
    public float distance = 3f;
    public float aimDistance = 1.6f;
    public float normalFov = 60f;
    public float aimFov = 45f;
    public float sensitivity = 0.12f;
    public LayerMask obstacleMask = ~0;                       // exclude the Player layer

    Camera cam;
    float yaw, pitch = 10f, currentDistance;

    void Start()
    {
        cam = GetComponent<Camera>();
        currentDistance = distance;
        if (target != null) yaw = target.eulerAngles.y;

        Cursor.lockState = CursorLockMode.Locked;   // press Esc in the editor to free it
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        // Hentikan rotasi kamera saat game di-pause/mati atau kursor sedang terbuka
        if (Time.timeScale == 0f || Cursor.lockState != CursorLockMode.Locked)
            return;

        Mouse mouse = Mouse.current;
        if (target == null || mouse == null) return;

        Vector2 look = mouse.delta.ReadValue() * sensitivity;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -40f, 70f);

        bool aiming = mouse.rightButton.isPressed;
        float t = 12f * Time.deltaTime;
        currentDistance = Mathf.Lerp(currentDistance, aiming ? aimDistance : distance, t);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, aiming ? aimFov : normalFov, t);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 head = target.position + Vector3.up * shoulder.y;
        Vector3 pivot = head + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * shoulder.x;
        Vector3 desired = pivot - rotation * Vector3.forward * currentDistance;

        // pull the camera in when a wall is in the way
        Vector3 offset = desired - head;
        if (Physics.SphereCast(head, 0.2f, offset.normalized, out RaycastHit hit,
                               offset.magnitude, obstacleMask, QueryTriggerInteraction.Ignore))
            desired = head + offset.normalized * hit.distance;

        transform.SetPositionAndRotation(desired, rotation);
    }

    void OnGUI()   // simple crosshair
    {
        // Sembunyikan crosshair saat game di-pause/mati atau kursor sedang terbuka
        if (Time.timeScale == 0f || Cursor.lockState != CursorLockMode.Locked)
            return;

        float x = Screen.width * 0.5f, y = Screen.height * 0.5f;
        GUI.DrawTexture(new Rect(x - 8, y - 1, 16, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x - 1, y - 8, 2, 16), Texture2D.whiteTexture);
    }
}