using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Referinte")]
    public Transform cameraPivot;
    public Camera playerCamera;
    public LayerMask environmentMask = ~0;

    [Header("Look")]
    public float mouseSensitivity = 2f;
    public float maxPitch = 89f;
    public bool lockCursor = true;

    [Header("Taste")]
    public KeyCode jumpKey = KeyCode.Space;
    public KeyCode sprintKey = KeyCode.LeftShift;
    public KeyCode slideKey = KeyCode.LeftControl;
    public KeyCode slideKeyAlt = KeyCode.C;
    public KeyCode dashKey = KeyCode.Q;

    [Header("Viteze")]
    public float walkSpeed = 6f;
    public float sprintSpeed = 10f;
    public float crouchSpeed = 3f;

    [Header("Sol")]
    public float groundAccel = 12f;
    public float groundFriction = 8f;
    public float stopSpeed = 2f;
    public float groundStick = 1f;
    public float groundCheckDistance = 0.3f;

    [Header("Aer / Salt")]
    public float gravity = 28f;
    public float maxFallSpeed = 50f;
    public float jumpHeight = 1.4f;
    public float airAccel = 60f;
    public float airSpeedCap = 1f;
    public float coyoteTime = 0.1f;
    public float jumpBufferTime = 0.12f;
    public bool autoBhop = true;
    public float airLateralSpeed = 6f;
    public float airLateralAccel = 40f;

    [Header("Crouch / Slide")]
    public float standHeight = 2f;
    public float crouchHeight = 1.3f;
    public float slideHeight = 1f;
    public float heightChangeSpeed = 10f;
    public float slideStartSpeed = 8f;
    public float slideMinSpeed = 4f;
    public float slideBoost = 3.5f;
    public float maxSlideStartSpeed = 14f;
    public float slideDeceleration = 6f;
    public float slopeSlideMultiplier = 1f;
    public float slideSteerSpeed = 3f;
    public float slideSteerAccel = 6f;
    public float slideCooldown = 0.4f;
    public float slideBufferTime = 0.2f;

    [Header("Dash")]
    public float dashSpeed = 28f;
    public float dashDuration = 0.16f;
    public int maxDashCharges = 2;
    public float dashRechargeTime = 1.5f;
    public float dashCooldown = 0.15f;
    public float maxDashExitSpeed = 16f;

    [Header("Camera")]
    public float cameraTopOffset = 0.3f;
    public float baseFov = 90f;
    public float maxFovBoost = 18f;
    public float dashFovBoost = 12f;
    public float fovLerpSpeed = 8f;
    public float strafeTilt = 2.5f;
    public float tiltLerpSpeed = 10f;

    [Header("Mobile / Input extern")]
    public bool useExternalInput = false;
    public Vector2 externalMove;
    public Vector2 externalLook;
    public bool externalSprint;
    public bool externalJumpHeld;
    public bool externalSlideHeld;

    [Header("Debug")]
    public bool showDebug = true;
    public int debugFontSize = 28;

    [HideInInspector] public bool velocityOverride;

    CharacterController controller;

    Vector3 velocity;
    bool isGrounded;
    Vector3 groundNormal = Vector3.up;
    float timeSinceGrounded;
    float groundIgnoreTimer;

    float jumpBufferTimer;
    float slideBufferTimer;
    float slideCooldownTimer;

    bool isSliding;
    bool isCrouching;

    bool isDashing;
    float dashTimer;
    float dashCooldownTimer;
    float dashRechargeTimer;
    int dashCharges;
    Vector3 dashDir;
    float dashExitSpeed;

    float pitch;
    float currentRoll;

    Vector2 move;
    Vector2 look;
    bool jumpPressed, jumpHeld;
    bool sprintHeld;
    bool slidePressed, slideHeld;
    bool dashPressed;

    public float HorizontalSpeed => new Vector2(velocity.x, velocity.z).magnitude;
    public bool IsSliding => isSliding;
    public bool IsCrouching => isCrouching;
    public bool IsDashing => isDashing;
    public bool IsGrounded => isGrounded;
    public Vector3 Velocity
    {
        get => velocity;
        set => velocity = value;
    }

    public void Teleport(Vector3 position, float yaw)
    {
        controller.enabled = false;
        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        controller.enabled = true;
        velocity = Vector3.zero;
        velocityOverride = false;
        isSliding = false;
        isCrouching = false;
        isDashing = false;
        dashCharges = maxDashCharges;
    }

    public void LeaveGround()
    {
        groundIgnoreTimer = 0.1f;
        timeSinceGrounded = 999f;
        isGrounded = false;
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.minMoveDistance = 0f;
        controller.height = standHeight;
        controller.center = new Vector3(0f, standHeight * 0.5f, 0f);

        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (cameraPivot == null && playerCamera != null) cameraPivot = playerCamera.transform;

        dashCharges = maxDashCharges;
    }

    void Start()
    {
        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;

        ReadInput();
        HandleLook();
        UpdateTimers(dt);
        CheckGround(dt);
        HandleDashInput();
        HandleSlide();
        HandleCrouch();
        HandleMovement(dt);
        ApplyMovement(dt);
        UpdateHeight(dt);
        UpdateCamera(dt);
        ClearOneFrameInputs();
    }

    void ReadInput()
    {
        if (!useExternalInput)
        {
            move = Vector2.ClampMagnitude(
                new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
            look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));

            jumpHeld = Input.GetKey(jumpKey);
            if (Input.GetKeyDown(jumpKey)) jumpPressed = true;

            sprintHeld = Input.GetKey(sprintKey);

            slideHeld = Input.GetKey(slideKey) || Input.GetKey(slideKeyAlt);
            if (Input.GetKeyDown(slideKey) || Input.GetKeyDown(slideKeyAlt)) slidePressed = true;

            if (Input.GetKeyDown(dashKey)) dashPressed = true;

            if (lockCursor && Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
        else
        {
            move = Vector2.ClampMagnitude(externalMove, 1f);
            look = externalLook;
            sprintHeld = externalSprint;
            jumpHeld = externalJumpHeld;
            slideHeld = externalSlideHeld;
        }
    }

    void ClearOneFrameInputs()
    {
        jumpPressed = false;
        slidePressed = false;
        dashPressed = false;
        if (useExternalInput) externalLook = Vector2.zero;
    }

    public void PressJump() { jumpPressed = true; }
    public void PressDash() { dashPressed = true; }
    public void SetSlideHeld(bool held)
    {
        if (held && !externalSlideHeld) slidePressed = true;
        externalSlideHeld = held;
    }

    void HandleLook()
    {
        transform.Rotate(0f, look.x * mouseSensitivity, 0f);
        pitch = Mathf.Clamp(pitch - look.y * mouseSensitivity, -maxPitch, maxPitch);
    }

    void UpdateTimers(float dt)
    {
        if (jumpPressed || (autoBhop && jumpHeld)) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= dt;

        if (slidePressed) slideBufferTimer = slideBufferTime;
        else slideBufferTimer -= dt;

        slideCooldownTimer -= dt;
        groundIgnoreTimer -= dt;
        dashCooldownTimer -= dt;

        if (dashCharges < maxDashCharges)
        {
            dashRechargeTimer += dt;
            if (dashRechargeTimer >= dashRechargeTime)
            {
                dashCharges++;
                dashRechargeTimer = 0f;
            }
        }
    }

    void CheckGround(float dt)
    {
        isGrounded = false;
        groundNormal = Vector3.up;

        if (groundIgnoreTimer <= 0f)
        {
            float r = controller.radius;
            Vector3 origin = transform.position + Vector3.up * (r + 0.1f);
            float dist = r * 0.1f + 0.1f + groundCheckDistance;

            if (Physics.SphereCast(origin, r * 0.9f, Vector3.down, out RaycastHit hit, dist,
                    environmentMask, QueryTriggerInteraction.Ignore))
            {
                if (Vector3.Angle(hit.normal, Vector3.up) <= controller.slopeLimit)
                {
                    isGrounded = true;
                    groundNormal = hit.normal;
                }
            }
        }

        if (isGrounded) timeSinceGrounded = 0f;
        else timeSinceGrounded += dt;
    }

    void HandleDashInput()
    {
        if (velocityOverride) return;
        if (!dashPressed || isDashing || dashCharges <= 0 || dashCooldownTimer > 0f) return;

        Vector3 dir = GetWishDir();
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
        dir.Normalize();

        float preSpeed = HorizontalSpeed;
        dashExitSpeed = Mathf.Clamp(Mathf.Max(preSpeed, sprintSpeed), sprintSpeed, maxDashExitSpeed);

        dashDir = dir;
        isDashing = true;
        dashTimer = dashDuration;
        dashCharges--;
        dashCooldownTimer = dashCooldown;
        if (dashCharges == maxDashCharges - 1) dashRechargeTimer = 0f;

        if (isSliding && CanStand()) EndSlide();
    }

    void HandleSlide()
    {
        if (!isSliding)
        {
            if (!isDashing && isGrounded && slideBufferTimer > 0f && slideCooldownTimer <= 0f
                && HorizontalSpeed >= slideStartSpeed)
            {
                StartSlide();
            }
        }
        else
        {
            bool tooSlow = HorizontalSpeed < slideMinSpeed;
            bool airborne = timeSinceGrounded > 0.15f;
            if ((!slideHeld || tooSlow || airborne) && CanStand())
                EndSlide();
        }
    }

    void HandleCrouch()
    {
        if (isSliding || isDashing)
        {
            isCrouching = false;
            return;
        }

        if (slideHeld && isGrounded)
            isCrouching = true;
        else if (isCrouching && (!slideHeld || !isGrounded) && CanStand())
            isCrouching = false;
    }

    void StartSlide()
    {
        isSliding = true;
        isCrouching = false;
        slideBufferTimer = 0f;

        Vector3 h = new Vector3(velocity.x, 0f, velocity.z);
        float speed = h.magnitude;
        if (speed > 0.01f)
        {
            float newSpeed = Mathf.Min(speed + slideBoost, Mathf.Max(maxSlideStartSpeed, speed));
            h = h / speed * newSpeed;
            velocity.x = h.x;
            velocity.z = h.z;
        }
    }

    void EndSlide()
    {
        isSliding = false;
        slideCooldownTimer = slideCooldown;
    }

    bool CanStand()
    {
        if (controller.height >= standHeight - 0.01f) return true;

        float r = controller.radius * 0.95f;
        Vector3 origin = transform.position + Vector3.up * (controller.height - controller.radius);
        float dist = standHeight - controller.height + 0.02f;
        return !Physics.SphereCast(origin, r, Vector3.up, out _, dist,
            environmentMask, QueryTriggerInteraction.Ignore);
    }

    Vector3 GetWishDir()
    {
        Vector3 d = transform.right * move.x + transform.forward * move.y;
        if (d.sqrMagnitude > 1f) d.Normalize();
        return d;
    }

    void HandleMovement(float dt)
    {
        if (velocityOverride)
        {
            isDashing = false;
            isCrouching = false;
            if (isSliding && CanStand()) EndSlide();
            return;
        }

        if (isDashing)
        {
            velocity = dashDir * dashSpeed;
            dashTimer -= dt;
            if (dashTimer <= 0f)
            {
                isDashing = false;
                velocity = dashDir * dashExitSpeed;
            }
            return;
        }

        Vector3 h = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 wishDir = GetWishDir();
        float wishMag = wishDir.magnitude;
        Vector3 wishN = wishMag > 0.001f ? wishDir / wishMag : Vector3.zero;

        bool sprinting = sprintHeld && move.y > 0.1f && !isSliding && !isCrouching;
        float baseSpeed = isCrouching ? crouchSpeed : (sprinting ? sprintSpeed : walkSpeed);
        float wishSpeed = baseSpeed * wishMag;

        bool wantsJump = jumpBufferTimer > 0f && timeSinceGrounded <= coyoteTime;
        if (wantsJump && ((!isSliding && !isCrouching) || CanStand()))
        {
            if (isSliding) EndSlide();
            isCrouching = false;
            velocity.y = Mathf.Sqrt(2f * gravity * jumpHeight);
            jumpBufferTimer = 0f;
            timeSinceGrounded = 999f;
            groundIgnoreTimer = 0.1f;
            isGrounded = false;
        }

        if (isGrounded)
        {
            if (isSliding)
            {
                float speed = h.magnitude;
                if (speed > 0.001f)
                {
                    float newSpeed = Mathf.Max(0f, speed - slideDeceleration * dt);
                    h *= newSpeed / speed;
                }

                Vector3 slopeAccel = Vector3.ProjectOnPlane(Vector3.down * gravity, groundNormal);
                h += new Vector3(slopeAccel.x, 0f, slopeAccel.z) * (slopeSlideMultiplier * dt);

                h = Accelerate(h, wishN, slideSteerSpeed * wishMag, slideSteerAccel, dt);
            }
            else
            {
                float speed = h.magnitude;
                if (speed > 0.001f)
                {
                    float drop = Mathf.Max(speed, stopSpeed) * groundFriction * dt;
                    float newSpeed = Mathf.Max(0f, speed - drop);
                    h *= newSpeed / speed;
                }
                h = Accelerate(h, wishN, wishSpeed, groundAccel, dt);
            }

            float vy = -groundStick;
            if (groundNormal.y > 0.01f)
                vy += -(h.x * groundNormal.x + h.z * groundNormal.z) / groundNormal.y;
            velocity.y = vy;
        }
        else
        {
            velocity.y = Mathf.Max(velocity.y - gravity * dt, -maxFallSpeed);

            float cap = h.magnitude < walkSpeed ? walkSpeed : airSpeedCap;
            float airWish = Mathf.Min(wishSpeed, cap);
            h = Accelerate(h, wishN, airWish, airAccel, dt);

            float maxMag = Mathf.Max(h.magnitude, walkSpeed);
            Vector3 right = transform.right;
            float lateral = Vector3.Dot(h, right);
            float wantLat = move.x * airLateralSpeed;

            if (Mathf.Abs(move.x) > 0.01f && lateral * Mathf.Sign(move.x) < Mathf.Abs(wantLat))
            {
                float newLat = Mathf.MoveTowards(lateral, wantLat, airLateralAccel * dt);
                h += right * (newLat - lateral);

                if (h.magnitude > maxMag) h = h.normalized * maxMag;
            }
        }

        velocity.x = h.x;
        velocity.z = h.z;
    }

    static Vector3 Accelerate(Vector3 vel, Vector3 wishDir, float wishSpeed, float accel, float dt)
    {
        if (wishDir == Vector3.zero || wishSpeed <= 0f) return vel;
        float current = Vector3.Dot(vel, wishDir);
        float add = wishSpeed - current;
        if (add <= 0f) return vel;
        float accelSpeed = Mathf.Min(accel * wishSpeed * dt, add);
        return vel + wishDir * accelSpeed;
    }

    void ApplyMovement(float dt)
    {
        CollisionFlags flags = controller.Move(velocity * dt);

        if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f)
            velocity.y = 0f;

        if ((flags & CollisionFlags.Sides) != 0)
        {
            Vector3 actual = controller.velocity;
            if (isDashing)
            {
                if (new Vector2(actual.x, actual.z).magnitude < dashSpeed * 0.3f)
                    dashTimer = 0f;
            }
            else
            {
                velocity.x = actual.x;
                velocity.z = actual.z;
            }
        }
    }

    void UpdateHeight(float dt)
    {
        float target = isSliding ? slideHeight : (isCrouching ? crouchHeight : standHeight);
        if (target > controller.height && !CanStand()) target = controller.height;

        float h = Mathf.MoveTowards(controller.height, target, heightChangeSpeed * dt);
        controller.height = h;
        controller.center = new Vector3(0f, h * 0.5f, 0f);
    }

    void UpdateCamera(float dt)
    {
        if (cameraPivot == null) return;

        cameraPivot.localPosition = new Vector3(0f, controller.height - cameraTopOffset, 0f);

        float targetRoll = -move.x * strafeTilt * (isSliding ? 1.5f : 1f);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, dt * tiltLerpSpeed);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, currentRoll);

        if (playerCamera != null)
        {
            float speedT = Mathf.InverseLerp(walkSpeed, sprintSpeed * 1.6f, HorizontalSpeed);
            float targetFov = baseFov + speedT * maxFovBoost + (isDashing ? dashFovBoost : 0f);
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, dt * fovLerpSpeed);
        }
    }

    void OnGUI()
    {
        if (!showDebug) return;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = debugFontSize;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = Color.white;

        string state = isDashing ? "DASH" : isSliding ? "SLIDE" : isCrouching ? "CROUCH" : velocityOverride ? "GRAPPLE" : isGrounded ? "GROUND" : "AIR";
        float lineH = debugFontSize * 1.3f;

        GUI.Label(new Rect(15, 15, 900, lineH), $"Speed: {HorizontalSpeed:F1} m/s   State: {state}", style);
        GUI.Label(new Rect(15, 15 + lineH, 900, lineH), $"Dash charges: {dashCharges}/{maxDashCharges}", style);
    }
}