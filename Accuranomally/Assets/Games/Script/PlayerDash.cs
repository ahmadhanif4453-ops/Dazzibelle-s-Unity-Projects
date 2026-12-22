using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerDash : MonoBehaviour
{
    [Header("Referensi")]
    public Camera aimCamera;                  
    public AudioClip dashSound;               

    [Header("Pengaturan Dash")]
    public float dashDistance = 3.5f;         
    public float dashDuration = 0.18f;        
    public float dashCooldown = 1.0f;         
    public bool dashForwardIfNoInput = false; 

    [Header("UI Cooldown Dash")]
    public Slider dashCooldownBar;            
    public Color readyColor = Color.white;    
    public Color cooldownColor = new Color(1f, 1f, 1f, 0.4f); 
    public Image dashIcon;                    
    public TextMeshProUGUI cooldownText;      

    [Header("Opsional: Matikan Sementara Saat Dash")]
    public MonoBehaviour[] scriptsToDisableDuringDash; 

    private CharacterController characterController;
    private Rigidbody rb;
    private PlayerHealth playerHealth;
    private AudioSource audioSource;
    private Image dashFillImage;
    private Coroutine dashCoroutine;
    private float nextDashTime = 0f;
    private bool isDashing = false;

    public bool IsDashing => isDashing;
    public float CooldownRemaining => Mathf.Max(0f, nextDashTime - Time.time);

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        rb = GetComponent<Rigidbody>();
        playerHealth = GetComponentInParent<PlayerHealth>();
        audioSource = GetComponent<AudioSource>();

        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (dashCooldownBar != null)
        {
            dashCooldownBar.minValue = 0f;
            dashCooldownBar.maxValue = 1f;
            dashCooldownBar.value = 1f;
            dashCooldownBar.interactable = false;

            if (dashCooldownBar.fillRect != null)
            {
                dashFillImage = dashCooldownBar.fillRect.GetComponent<Image>();
            }
        }

        UpdateDashUI();
    }

    private void OnDisable()
    {
        if (isDashing)
        {
            StopDash();
        }
    }

    private void Update()
    {
        UpdateDashUI();

        if (Time.timeScale == 0f || (playerHealth != null && playerHealth.IsDead))
        {
            if (isDashing) StopDash();
            return;
        }

        if (isDashing || Time.time < nextDashTime) return;
        if (Keyboard.current == null) return;

        bool shiftPressed = Keyboard.current.leftShiftKey.wasPressedThisFrame
            || Keyboard.current.rightShiftKey.wasPressedThisFrame;

        if (!shiftPressed) return;

        Vector3 dashDir = GetDashDirection();
        if (dashDir.sqrMagnitude < 0.001f) return;

        dashCoroutine = StartCoroutine(PerformDash(dashDir));
    }

    private void UpdateDashUI()
    {
        float remaining = CooldownRemaining;
        bool isReady = remaining <= 0f;
        float progress = (isReady || dashCooldown <= 0f)
            ? 1f
            : 1f - Mathf.Clamp01(remaining / dashCooldown);

        if (dashCooldownBar != null)
        {
            dashCooldownBar.value = progress;
        }

        if (dashFillImage != null)
        {
            dashFillImage.color = isReady ? readyColor : cooldownColor;
        }

        if (dashIcon != null)
        {
            Color c = dashIcon.color;
            c.a = isReady ? 1f : cooldownColor.a;
            dashIcon.color = c;
        }

        if (cooldownText != null)
        {
            cooldownText.text = isReady ? "" : remaining.ToString("0.0");
        }
    }

    private Vector3 GetDashDirection()
    {
        float inputX = 0f;
        float inputY = 0f;

        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) inputY += 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) inputY -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) inputX += 1f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) inputX -= 1f;

        Transform refTransform = aimCamera != null ? aimCamera.transform : transform;

        Vector3 forward = refTransform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = transform.forward;
            forward.y = 0f;
        }
        forward.Normalize();

        Vector3 right = refTransform.right;
        right.y = 0f;
        if (right.sqrMagnitude < 0.001f)
        {
            right = transform.right;
            right.y = 0f;
        }
        right.Normalize();

        Vector3 dir = forward * inputY + right * inputX;

        if (dir.sqrMagnitude < 0.001f)
        {
            return dashForwardIfNoInput ? forward : Vector3.zero;
        }

        return dir.normalized;
    }

    private IEnumerator PerformDash(Vector3 direction)
    {
        isDashing = true;
        nextDashTime = Time.time + dashCooldown;
        UpdateDashUI();

        if (dashSound != null)
        {
            if (audioSource != null)
                audioSource.PlayOneShot(dashSound);
            else
                AudioSource.PlayClipAtPoint(dashSound, transform.position);
        }

        SetExtraScriptsEnabled(false);

        float duration = Mathf.Max(0.05f, dashDuration);
        float dashSpeed = dashDistance / duration;
        float elapsed = 0f;

        if (characterController != null && characterController.enabled)
        {
            while (elapsed < duration)
            {
                if (playerHealth != null && playerHealth.IsDead) break;

                characterController.Move(direction * (dashSpeed * Time.deltaTime));
                elapsed += Time.deltaTime;
                yield return null;
            }
        }
        else if (rb != null && !rb.isKinematic)
        {
            while (elapsed < duration)
            {
                if (playerHealth != null && playerHealth.IsDead) break;

#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = new Vector3(direction.x * dashSpeed, rb.linearVelocity.y, direction.z * dashSpeed);
#else
                rb.velocity = new Vector3(direction.x * dashSpeed, rb.velocity.y, direction.z * dashSpeed);
#endif
                elapsed += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
#else
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
#endif
        }
        else
        {
            while (elapsed < duration)
            {
                if (playerHealth != null && playerHealth.IsDead) break;

                transform.position += direction * (dashSpeed * Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        if (playerHealth == null || !playerHealth.IsDead)
        {
            SetExtraScriptsEnabled(true);
        }

        isDashing = false;
        dashCoroutine = null;
    }

    private void StopDash()
    {
        if (dashCoroutine != null)
        {
            StopCoroutine(dashCoroutine);
            dashCoroutine = null;
        }

        if (rb != null && !rb.isKinematic)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
#else
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
#endif
        }

        if (playerHealth == null || !playerHealth.IsDead)
        {
            SetExtraScriptsEnabled(true);
        }

        isDashing = false;
    }

    private void SetExtraScriptsEnabled(bool state)
    {
        if (scriptsToDisableDuringDash == null) return;

        foreach (MonoBehaviour script in scriptsToDisableDuringDash)
        {
            if (script != null && script != this)
            {
                script.enabled = state;
            }
        }
    }
}