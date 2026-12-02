using UnityEngine;

[DefaultExecutionOrder(-50)]
public class GrapplingHook : MonoBehaviour
{
    enum GrappleMode { Swing, Pull }

    [Header("Referinte")]
    public Camera playerCamera;
    public PlayerMovement movement;
    public LayerMask hookMask = ~0;
    public Transform ropeOrigin;

    [Header("Taste")]
    public KeyCode swingKey = KeyCode.Mouse1;
    public KeyCode pullKey = KeyCode.E;

    [Header("Tinta")]
    public float maxDistance = 45f;
    public float minDistance = 3f;
    public float aimRadius = 0.4f;

    [Header("General")]
    public float attachDelay = 0.06f;
    public bool breakIfBlocked = true;
    public float blockMargin = 1f;

    [Header("Pull (tasta E)")]
    public float pullSpeed = 32f;
    public float pullAcceleration = 100f;
    public float releaseDistance = 2.5f;
    public float arriveUpBoost = 7f;
    public float releaseSpeedMultiplier = 0.85f;
    public float maxGrappleTime = 2.5f;
    public float cooldown = 0.4f;

    [Header("Swing (click dreapta)")]
    public float swingAirControl = 15f;
    public float ropeCorrectionStrength = 8f;
    public float maxCorrectionSpeed = 40f;
    public float maxSwingSpeed = 40f;
    public float swingGroundDrag = 4f;
    public float reelSpeed = 12f;
    public float minRopeLength = 3f;
    public KeyCode reelInKey = KeyCode.LeftShift;
    public KeyCode reelOutKey = KeyCode.LeftControl;
    public float swingReleaseMultiplier = 1f;
    public float swingCooldown = 0.1f;

    [Header("Efecte")]
    public Color ropeColor = new Color(0.4f, 0.9f, 1f);
    public Color enemyColor = new Color(1f, 0.25f, 0.2f);
    public float ropeWidth = 0.04f;

    [Header("UI")]
    public bool showIndicator = true;
    public float indicatorSize = 28f;

    CharacterController controller;
    LineRenderer rope;

    bool grappling;
    bool pulling;
    GrappleMode activeMode;
    Vector3 anchor;
    Collider anchorCollider;
    Target anchorEnemy;
    float ropeLength;
    float grappleTimer;
    float attachTimer;
    float cooldownTimer;
    float ropeProgress;

    bool hasTarget;
    Vector3 candidatePoint;
    Collider candidateCollider;
    Target candidateTarget;

    void Awake()
    {
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();

        GameObject go = new GameObject("Rope");
        go.transform.SetParent(transform, false);
        rope = go.AddComponent<LineRenderer>();

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) rope.material = new Material(shader);

        rope.positionCount = 2;
        rope.useWorldSpace = true;
        rope.startWidth = ropeWidth;
        rope.endWidth = ropeWidth;
        rope.startColor = ropeColor;
        rope.endColor = ropeColor;
        rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rope.enabled = false;
    }

    void OnDisable()
    {
        if (movement != null) movement.velocityOverride = false;
        grappling = false;
        pulling = false;
        if (rope != null) rope.enabled = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        cooldownTimer -= dt;

        if (!movement.enabled)
        {
            hasTarget = false;
            if (grappling) StopGrapple(false);
            return;
        }

        bool pullDown = Input.GetKeyDown(pullKey);
        bool swingDown = Input.GetKeyDown(swingKey);
        bool anyHeld = Input.GetKey(pullKey) || Input.GetKey(swingKey);

        if (!grappling)
        {
            hasTarget = FindTarget(out candidatePoint, out candidateCollider);
            candidateTarget = hasTarget ? candidateCollider.GetComponentInParent<Target>() : null;

            if ((pullDown || swingDown) && cooldownTimer <= 0f && hasTarget)
                StartGrapple(candidatePoint, candidateTarget, pullDown);
        }
        else
        {
            hasTarget = false;
            if (!anyHeld || Input.GetKeyDown(movement.jumpKey)) StopGrapple(false);
            else UpdateGrapple(dt);
        }
    }

    void LateUpdate()
    {
        if (!grappling) return;

        Vector3 start = GetRopeStart();
        Vector3 end = Vector3.Lerp(start, anchor, ropeProgress);
        rope.SetPosition(0, start);
        rope.SetPosition(1, end);
    }

    bool FindTarget(out Vector3 point, out Collider col)
    {
        Transform cam = playerCamera.transform;

        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, maxDistance, hookMask,
                QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            col = hit.collider;
            return Vector3.Distance(cam.position, point) >= minDistance;
        }

        if (aimRadius > 0f && Physics.SphereCast(cam.position, aimRadius, cam.forward, out hit, maxDistance,
                hookMask, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            col = hit.collider;
            return Vector3.Distance(cam.position, point) >= minDistance;
        }

        point = Vector3.zero;
        col = null;
        return false;
    }

    void StartGrapple(Vector3 point, Target target, bool startWithPull)
    {
        grappling = true;
        pulling = false;
        grappleTimer = 0f;
        attachTimer = attachDelay;
        ropeProgress = 0f;
        activeMode = startWithPull ? GrappleMode.Pull : GrappleMode.Swing;

        if (target != null)
        {
            anchorCollider = candidateCollider;
            anchorEnemy = target;
            anchor = anchorCollider.bounds.center;
        }
        else
        {
            anchorCollider = null;
            anchorEnemy = null;
            anchor = point;
        }

        Color c = target != null ? enemyColor : ropeColor;
        rope.startColor = c;
        rope.endColor = c;
        rope.enabled = true;
    }

    void SwitchMode(GrappleMode wanted)
    {
        activeMode = wanted;

        if (wanted == GrappleMode.Pull)
            grappleTimer = 0f;
        else
            ropeLength = Mathf.Max(minRopeLength, Vector3.Distance(controller.bounds.center, anchor));
    }

    void UpdateGrapple(float dt)
    {
        ropeProgress = Mathf.Clamp01(ropeProgress + dt / Mathf.Max(0.01f, attachDelay));

        if (anchorCollider != null)
        {
            if (!anchorCollider.enabled || (anchorEnemy != null && !anchorEnemy.IsAlive))
            {
                StopGrapple(false);
                return;
            }
            anchor = anchorCollider.bounds.center;
        }

        GrappleMode wanted = Input.GetKey(pullKey) ? GrappleMode.Pull : GrappleMode.Swing;
        if (pulling && wanted != activeMode) SwitchMode(wanted);
        else if (!pulling) activeMode = wanted;

        if (!pulling)
        {
            attachTimer -= dt;
            if (attachTimer > 0f) return;

            pulling = true;
            movement.velocityOverride = true;
            movement.LeaveGround();
            ropeLength = Mathf.Max(minRopeLength, Vector3.Distance(controller.bounds.center, anchor));
        }

        grappleTimer += dt;

        Vector3 center = controller.bounds.center;
        Vector3 toAnchor = anchor - center;
        float dist = toAnchor.magnitude;

        if (dist < 0.01f)
        {
            StopGrapple(false);
            return;
        }

        Vector3 dir = toAnchor / dist;

        if (activeMode == GrappleMode.Pull)
        {
            if (dist <= releaseDistance)
            {
                StopGrapple(true);
                return;
            }

            if (grappleTimer > maxGrappleTime)
            {
                StopGrapple(false);
                return;
            }
        }

        if (dist > maxDistance * 1.5f)
        {
            StopGrapple(false);
            return;
        }

        if (breakIfBlocked && dist > blockMargin &&
            Physics.Raycast(center, dir, dist - blockMargin, hookMask, QueryTriggerInteraction.Ignore))
        {
            StopGrapple(false);
            return;
        }

        if (activeMode == GrappleMode.Pull) PullStep(dir, dt);
        else SwingStep(dir, dist, dt);
    }

    void PullStep(Vector3 dir, float dt)
    {
        Vector3 targetVelocity = dir * pullSpeed;
        movement.Velocity = Vector3.MoveTowards(movement.Velocity, targetVelocity, pullAcceleration * dt);
    }

    void SwingStep(Vector3 dir, float dist, float dt)
    {
        Vector3 v = movement.Velocity;
        v.y -= movement.gravity * dt;

        Vector2 input = movement.useExternalInput
            ? movement.externalMove
            : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        Vector3 wish = transform.right * input.x + transform.forward * input.y;
        if (wish.sqrMagnitude > 0.01f) v += wish.normalized * (swingAirControl * dt);

        if (Input.GetKey(reelInKey))
            ropeLength = Mathf.Max(minRopeLength, ropeLength - reelSpeed * dt);
        else if (Input.GetKey(reelOutKey))
            ropeLength = Mathf.Min(maxDistance, ropeLength + reelSpeed * dt);

        if (movement.IsGrounded)
        {
            if (v.y < 0f) v.y = 0f;
            float drag = Mathf.Max(0f, 1f - swingGroundDrag * dt);
            v.x *= drag;
            v.z *= drag;
        }

        if (dist > ropeLength)
        {
            float correction = Mathf.Min((dist - ropeLength) * ropeCorrectionStrength, maxCorrectionSpeed);
            float radial = Vector3.Dot(v, dir);
            if (radial < correction) v += dir * (correction - radial);
        }

        if (v.magnitude > maxSwingSpeed) v = v.normalized * maxSwingSpeed;

        movement.Velocity = v;
    }

    void StopGrapple(bool arrived)
    {
        if (pulling)
        {
            float mult = activeMode == GrappleMode.Swing ? swingReleaseMultiplier : releaseSpeedMultiplier;
            Vector3 v = movement.Velocity * mult;

            if (arrived && activeMode == GrappleMode.Pull && anchorCollider == null && arriveUpBoost > 0f
                && anchor.y > transform.position.y + 1f)
            {
                v.y = Mathf.Max(v.y, arriveUpBoost);
                movement.LeaveGround();
            }

            movement.Velocity = v;
            movement.velocityOverride = false;
        }

        grappling = false;
        pulling = false;
        anchorCollider = null;
        anchorEnemy = null;
        rope.enabled = false;
        cooldownTimer = activeMode == GrappleMode.Swing ? swingCooldown : cooldown;
    }

    Vector3 GetRopeStart()
    {
        if (ropeOrigin != null) return ropeOrigin.position;

        Transform cam = playerCamera.transform;
        return cam.position + cam.forward * 0.4f + cam.right * 0.25f - cam.up * 0.25f;
    }

    void OnGUI()
    {
        if (!showIndicator || !hasTarget) return;

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        float s = indicatorSize;
        float th = 2f;
        Texture2D tex = Texture2D.whiteTexture;

        GUI.color = candidateTarget != null ? enemyColor : ropeColor;
        GUI.DrawTexture(new Rect(cx - s, cy - s, s * 2f, th), tex);
        GUI.DrawTexture(new Rect(cx - s, cy + s - th, s * 2f, th), tex);
        GUI.DrawTexture(new Rect(cx - s, cy - s, th, s * 2f), tex);
        GUI.DrawTexture(new Rect(cx + s - th, cy - s, th, s * 2f), tex);
        GUI.color = Color.white;
    }
}