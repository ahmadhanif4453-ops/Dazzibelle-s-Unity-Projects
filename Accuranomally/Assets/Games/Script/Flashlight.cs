using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the Player object. Press F to toggle.
public class Flashlight : MonoBehaviour
{
    public Camera aimCamera;                                   // Main Camera
    public Vector3 offset = new Vector3(0.35f, 1.5f, 0.3f);    // right, up, forward from the player
    public Color color = new Color(1f, 0.95f, 0.8f);
    public float intensity = 6f;
    public float range = 25f;
    public float spotAngle = 55f;
    public bool startOn = true;

    Light lamp;

    void Start()
    {
        GameObject go = new GameObject("Flashlight");
        lamp = go.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.color = color;
        lamp.intensity = intensity;
        lamp.range = range;
        lamp.spotAngle = spotAngle;
        lamp.innerSpotAngle = spotAngle * 0.5f;
        lamp.shadows = LightShadows.Soft;
        lamp.enabled = startOn;
    }

    void LateUpdate()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            lamp.enabled = !lamp.enabled;

        // sits on the character, points where the camera looks
        Quaternion yaw = Quaternion.Euler(0f, aimCamera.transform.eulerAngles.y, 0f);
        lamp.transform.position = transform.position + yaw * offset;
        lamp.transform.rotation = aimCamera.transform.rotation;
    }

    void OnDestroy()
    {
        if (lamp != null) Destroy(lamp.gameObject);
    }
}
