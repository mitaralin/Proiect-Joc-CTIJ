using UnityEngine;

[RequireComponent(typeof(Target))]
public class Enemy : MonoBehaviour
{
    enum State { Idle, Reaction, Telegraph, Cooldown }

    [Header("Referinte")]
    public LayerMask visionMask = ~0;
    public float eyeHeight = 0.6f;

    [Header("Vedere")]
    public float viewDistance = 60f;
    public float viewAngle = 140f;
    public float loseSightTime = 0.4f;

    [Header("Reactie")]
    public float reactionTime = 0.45f;
    public float telegraphTime = 0.5f;
    public float cooldown = 1.2f;
    public float turnSpeed = 120f;

    [Header("Precizie")]
    public float baseSpread = 0.4f;
    public float movingSpread = 4f;
    public float spreadStartSpeed = 4f;
    public float spreadMaxSpeed = 14f;

    [Header("Efecte")]
    public Color laserColor = new Color(1f, 0.1f, 0.1f);
    public float laserWidth = 0.03f;
    public Color tracerColor = new Color(1f, 0.3f, 0.2f);
    public float tracerWidth = 0.05f;
    public float tracerTime = 0.08f;
    public AudioSource audioSource;
    public AudioClip alertClip;
    public AudioClip shootClip;

    Target target;
    PlayerHealth player;
    State state;
    float timer;
    float lostTimer;
    Vector3 aimDir;
    LineRenderer laser;
    Material lineMaterial;

    Vector3 EyePos => transform.position + Vector3.up * eyeHeight;

    void Awake()
    {
        target = GetComponent<Target>();
        aimDir = transform.forward;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) lineMaterial = new Material(shader);

        CreateLaser();
    }

    void OnEnable()
    {
        PlayerHealth.OnPlayerRespawn += ResetState;
    }

    void OnDisable()
    {
        PlayerHealth.OnPlayerRespawn -= ResetState;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (!target.IsAlive)
        {
            ResetState();
            return;
        }

        if (player == null) player = PlayerHealth.Instance;
        if (player == null) return;

        if (player.IsDead)
        {
            if (state != State.Idle) ResetState();
            return;
        }

        bool tracking = state != State.Idle;
        bool sees = CanSeePlayer(tracking);

        switch (state)
        {
            case State.Idle:
                aimDir = transform.forward;
                if (sees)
                {
                    state = State.Reaction;
                    timer = reactionTime;
                    lostTimer = 0f;
                    laser.enabled = true;
                    PlaySound(alertClip);
                }
                break;

            case State.Reaction:
                if (sees) TrackPlayer(dt);
                UpdateLaser(0.4f);
                if (!UpdateSight(sees, dt)) break;
                timer -= dt;
                if (timer <= 0f)
                {
                    state = State.Telegraph;
                    timer = telegraphTime;
                }
                break;

            case State.Telegraph:
                if (sees) TrackPlayer(dt);
                float p = 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, telegraphTime));
                UpdateLaser(Mathf.Lerp(1f, 2.5f, p));
                if (!UpdateSight(sees, dt)) break;
                timer -= dt;
                if (timer <= 0f)
                {
                    Shoot();
                    laser.enabled = false;
                    state = State.Cooldown;
                    timer = cooldown;
                }
                break;

            case State.Cooldown:
                timer -= dt;
                if (timer <= 0f)
                {
                    if (sees)
                    {
                        state = State.Telegraph;
                        timer = telegraphTime;
                        laser.enabled = true;
                    }
                    else
                    {
                        ResetState();
                    }
                }
                break;
        }
    }

    bool CanSeePlayer(bool ignoreCone)
    {
        Vector3 from = EyePos;
        Vector3 to = player.AimPoint;
        Vector3 dir = to - from;
        float dist = dir.magnitude;

        if (dist > viewDistance || dist < 0.01f) return false;
        dir /= dist;

        if (!ignoreCone && Vector3.Angle(transform.forward, dir) > viewAngle * 0.5f) return false;

        if (Physics.Raycast(from, dir, out RaycastHit hit, dist + 0.5f, visionMask, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<PlayerHealth>() != null;

        return false;
    }

    bool UpdateSight(bool sees, float dt)
    {
        if (sees)
        {
            lostTimer = 0f;
            return true;
        }

        lostTimer += dt;
        if (lostTimer >= loseSightTime)
        {
            ResetState();
            return false;
        }
        return true;
    }

    void TrackPlayer(float dt)
    {
        Vector3 to = (player.AimPoint - EyePos).normalized;
        aimDir = Vector3.RotateTowards(aimDir, to, turnSpeed * Mathf.Deg2Rad * dt, 0f);

        Vector3 flat = new Vector3(aimDir.x, 0f, aimDir.z);
        if (flat.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(flat);
    }

    void Shoot()
    {
        float t = Mathf.InverseLerp(spreadStartSpeed, spreadMaxSpeed, player.Speed);
        float spread = baseSpread + movingSpread * t;
        Vector3 dir = ApplySpread(aimDir, spread);

        Vector3 origin = EyePos;
        Vector3 end = origin + dir * viewDistance;

        if (Physics.Raycast(origin, dir, out RaycastHit hit, viewDistance, visionMask, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;

            PlayerHealth hitPlayer = hit.collider.GetComponentInParent<PlayerHealth>();
            if (hitPlayer != null) hitPlayer.Kill();
        }

        SpawnTracer(origin, end);
        PlaySound(shootClip);
    }

    Vector3 ApplySpread(Vector3 dir, float degrees)
    {
        if (degrees <= 0.001f) return dir;

        Vector3 right = Vector3.Cross(Vector3.up, dir);
        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
        right.Normalize();
        Vector3 up = Vector3.Cross(dir, right);

        Vector2 o = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
        return (dir + right * o.x + up * o.y).normalized;
    }

    void CreateLaser()
    {
        GameObject go = new GameObject("Laser");
        go.transform.SetParent(transform, false);

        laser = go.AddComponent<LineRenderer>();
        if (lineMaterial != null) laser.sharedMaterial = lineMaterial;
        laser.positionCount = 2;
        laser.useWorldSpace = true;
        laser.startColor = laserColor;
        laser.endColor = laserColor;
        laser.startWidth = laserWidth;
        laser.endWidth = laserWidth;
        laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laser.enabled = false;
    }

    void UpdateLaser(float widthMultiplier)
    {
        Vector3 origin = EyePos;
        Vector3 end = origin + aimDir * viewDistance;

        if (Physics.Raycast(origin, aimDir, out RaycastHit hit, viewDistance, visionMask, QueryTriggerInteraction.Ignore))
            end = hit.point;

        laser.SetPosition(0, origin);
        laser.SetPosition(1, end);
        laser.startWidth = laserWidth * widthMultiplier;
        laser.endWidth = laserWidth * widthMultiplier;
    }

    void SpawnTracer(Vector3 start, Vector3 end)
    {
        GameObject go = new GameObject("EnemyTracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        if (lineMaterial != null) lr.sharedMaterial = lineMaterial;
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = tracerWidth;
        lr.endWidth = tracerWidth;
        lr.startColor = tracerColor;
        lr.endColor = tracerColor;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, tracerTime);
    }

    void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    void ResetState()
    {
        state = State.Idle;
        timer = 0f;
        lostTimer = 0f;
        aimDir = transform.forward;
        if (laser != null) laser.enabled = false;
    }
}