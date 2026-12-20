using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

//halo
public class Gun : MonoBehaviour
{
    [Header("References")]
    public Camera aimCamera;
    public Transform muzzle;              // the Muzzle child of the rifle
    public LayerMask hitMask = ~0;        // exclude the Player layer

    [Header("Shooting")]
    public float range = 100f;
    public float fireRate = 8f;           // shots per second
    public int damage = 10;

    [Header("Tracer")]
    public Color tracerColor = new Color(1f, 0.8f, 0.25f);
    public float tracerSpeed = 120f;
    public float tracerLength = 2.5f;
    public float tracerWidth = 0.03f;

    [Header("Muzzle flash")]
    public Color flashColor = new Color(1f, 0.65f, 0.15f);
    public float flashSize = 0.12f;
    public float flashTime = 0.05f;

    [Header("Extras")]
    public float recoil = 0.04f;          // metres of kick
    public AudioClip shotSound;           // optional
    public Material effectMaterial;       // optional, an Unlit material with a white base colour

    Material tracerMat, flashMat;
    Transform flash;
    Light flashLight;
    AudioSource audioSource;
    Vector3 kickOffset;
    float nextShot, flashOff, kick;

    void Start()
    {
        tracerMat = MakeMaterial(tracerColor);
        flashMat = MakeMaterial(flashColor);
        BuildFlash();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    // LateUpdate runs after the animation, so the muzzle is in its final position
    void LateUpdate()
    {
        transform.localPosition -= kickOffset;     // undo last frame's recoil
        kickOffset = Vector3.zero;
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 0.5f);

        bool firing = Mouse.current != null && Mouse.current.leftButton.isPressed;
        if (firing && Time.time >= nextShot)
        {
            nextShot = Time.time + 1f / fireRate;
            Shoot();
        }

        if (kick > 0f)
        {
            Vector3 back = -aimCamera.transform.forward * kick;
            kickOffset = transform.parent != null ? transform.parent.InverseTransformVector(back) : back;
            transform.localPosition += kickOffset;
        }

        bool showFlash = Time.time < flashOff;
        flash.gameObject.SetActive(showFlash);
        if (showFlash) flash.position = muzzle.position;
    }

    void Shoot()
    {
        // 1. find what the crosshair points at
        Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float skip = Mathf.Max(0f, Vector3.Dot(muzzle.position - ray.origin, ray.direction));
        Ray aim = new Ray(ray.GetPoint(skip), ray.direction);
        Vector3 target = Physics.Raycast(aim, out RaycastHit aimHit, range, hitMask, QueryTriggerInteraction.Ignore)
            ? aimHit.point : aim.GetPoint(range);

        // 2. fire from the muzzle toward that point
        Vector3 direction = (target - muzzle.position).normalized;
        float length = Vector3.Distance(muzzle.position, target) + 0.1f;
        Vector3 end = target;
        if (Physics.Raycast(muzzle.position, direction, out RaycastHit hit, length, hitMask, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            hit.collider.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
            StartCoroutine(Impact(hit.point + hit.normal * 0.03f));
        }

        // 3. effects
        StartCoroutine(Tracer(muzzle.position, end));
        flashOff = Time.time + flashTime;
        flash.rotation = Random.rotation;
        flash.localScale = Vector3.one * Random.Range(0.8f, 1.3f);
        kick = recoil;
        if (shotSound != null) audioSource.PlayOneShot(shotSound);
    }

    IEnumerator Tracer(Vector3 start, Vector3 end)
    {
        GameObject go = new GameObject("Tracer");
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = tracerMat;
        line.positionCount = 2;
        line.startWidth = tracerWidth * 0.3f;
        line.endWidth = tracerWidth;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Vector3 direction = (end - start).normalized;
        float total = Vector3.Distance(start, end);
        float head = Mathf.Min(tracerLength * 0.5f, total);

        while (head - tracerLength < total)
        {
            line.SetPosition(0, start + direction * Mathf.Clamp(head - tracerLength, 0f, total));
            line.SetPosition(1, start + direction * Mathf.Min(head, total));
            yield return null;
            head += tracerSpeed * Time.deltaTime;
        }
        Destroy(go);
    }

    IEnumerator Impact(Vector3 point)
    {
        GameObject spark = MakeCube("Impact", null, flashMat);
        spark.transform.position = point;
        spark.transform.rotation = Random.rotation;
        for (float t = 0f; t < 0.12f; t += Time.deltaTime)
        {
            spark.transform.localScale = Vector3.one * Mathf.Lerp(0.12f, 0f, t / 0.12f);
            yield return null;
        }
        Destroy(spark);
    }

    void BuildFlash()
    {
        flash = new GameObject("MuzzleFlash").transform;
        for (int i = 0; i < 3; i++)   // three crossed blocks make a star shape
        {
            Transform part = MakeCube("FlashPart", flash, flashMat).transform;
            Vector3 size = Vector3.one * flashSize * 0.35f;
            size[i] = flashSize * 1.4f;
            part.localScale = size;
        }
        flashLight = flash.gameObject.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = flashColor;
        flashLight.range = 4f;
        flashLight.intensity = 3f;
        flash.gameObject.SetActive(false);
    }

    GameObject MakeCube(string label, Transform parent, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = label;
        Collider col = cube.GetComponent<Collider>();
        col.enabled = false;               // effects must not block bullets
        Destroy(col);
        cube.transform.SetParent(parent, false);
        Renderer rend = cube.GetComponent<Renderer>();
        rend.sharedMaterial = material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return cube;
    }

    Material MakeMaterial(Color color)
    {
        Material m = effectMaterial != null
            ? new Material(effectMaterial)
            : new Material(Shader.Find("Sprites/Default"));
        m.color = color;
        return m;
    }

    void OnDestroy()
    {
        if (flash != null) Destroy(flash.gameObject);
    }
}