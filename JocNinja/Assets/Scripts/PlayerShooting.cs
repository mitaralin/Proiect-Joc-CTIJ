using System.Collections;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

public class PlayerShooting : MonoBehaviour
{
    [Header("Referinte")]
    public Camera playerCamera;
    public PlayerMovement movement;
    public LayerMask hitMask = ~0;
    public Transform weaponModel;
    public Transform muzzle;
    public AudioSource audioSource;
    public AudioClip shootClip;

    [Header("Tragere")]
    public float fireRate = 0.25f;
    public float range = 300f;
    public bool automatic = false;
    public int magazineSize = 10;
    public float reloadTime = 1.4f;
    public KeyCode reloadKey = KeyCode.R;

    [Header("Precizie")]
    public float baseSpread = 0f;
    public float maxSpread = 5f;
    public float spreadStartSpeed = 2f;
    public float spreadMaxSpeed = 10f;
    public float airSpread = 3f;
    public float slideSpreadMultiplier = 0.5f;
    public float crouchSpreadMultiplier = 0.5f;
    public float spreadRecoverSpeed = 20f;

    [Header("Efecte")]
    public bool showTracer = true;
    public float tracerTime = 0.05f;
    public float tracerWidth = 0.03f;
    public Color tracerColor = new Color(1f, 0.9f, 0.4f);
    public bool showImpact = true;
    public float weaponKickDistance = 0.06f;
    public float weaponKickReturnSpeed = 15f;

    [Header("UI")]
    public bool showCrosshair = true;
    public float crosshairLength = 10f;
    public float crosshairThickness = 2f;
    public float hitMarkerTime = 0.15f;
    public int uiFontSize = 32;

    int ammo;
    float nextFireTime;
    bool reloading;
    float currentSpread;
    float hitMarkerTimer;
    float kickOffset;
    Vector3 weaponStartPos;

    void Awake()
    {
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        ammo = magazineSize;
        if (weaponModel != null) weaponStartPos = weaponModel.localPosition;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        UpdateSpread(dt);
        hitMarkerTimer -= dt;

        if (Input.GetKeyDown(reloadKey) && !reloading && ammo < magazineSize)
            StartCoroutine(Reload());

        bool wantsFire = automatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
        if (wantsFire && !reloading && Time.time >= nextFireTime)
        {
            if (ammo > 0) Fire();
            else StartCoroutine(Reload());
        }

        UpdateWeaponKick(dt);
    }

    void UpdateSpread(float dt)
    {
        float t = Mathf.InverseLerp(spreadStartSpeed, spreadMaxSpeed, movement.HorizontalSpeed);
        float target = Mathf.Lerp(baseSpread, maxSpread, t);

        if (!movement.IsGrounded) target += airSpread;

        if (movement.IsSliding) target *= slideSpreadMultiplier;
        else if (movement.IsCrouching) target *= crouchSpreadMultiplier;

        currentSpread = Mathf.Lerp(currentSpread, target, 1f - Mathf.Exp(-spreadRecoverSpeed * dt));
    }

    void Fire()
    {
        ammo--;
        nextFireTime = Time.time + fireRate;

        Transform cam = playerCamera.transform;
        Vector3 origin = cam.position;
        Vector3 dir = ApplySpread(cam, currentSpread);
        Vector3 end = origin + dir * range;

        if (Physics.Raycast(origin, dir, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;

            Target target = hit.collider.GetComponentInParent<Target>();
            if (target != null && target.IsAlive)
            {
                target.Kill();
                hitMarkerTimer = hitMarkerTime;
            }
            else if (showImpact)
            {
                SpawnImpact(hit.point);
            }
        }

        if (showTracer) SpawnTracer(GetMuzzlePosition(cam), end);

        kickOffset = weaponKickDistance;

        if (audioSource != null && shootClip != null)
            audioSource.PlayOneShot(shootClip);
    }

    Vector3 ApplySpread(Transform cam, float spreadDegrees)
    {
        if (spreadDegrees <= 0.001f) return cam.forward;

        Vector2 offset = Random.insideUnitCircle * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
        return (cam.forward + cam.right * offset.x + cam.up * offset.y).normalized;
    }

    Vector3 GetMuzzlePosition(Transform cam)
    {
        if (muzzle != null) return muzzle.position;
        return cam.position + cam.forward * 0.5f + cam.right * 0.25f - cam.up * 0.2f;
    }

    void SpawnTracer(Vector3 start, Vector3 end)
    {
        GameObject go = new GameObject("Tracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) lr.material = new Material(shader);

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

    void SpawnImpact(Vector3 point)
    {
        GameObject impact = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(impact.GetComponent<Collider>());
        impact.transform.position = point;
        impact.transform.localScale = Vector3.one * 0.12f;
        Destroy(impact, 0.5f);
    }

    IEnumerator Reload()
    {
        reloading = true;
        yield return new WaitForSeconds(reloadTime);
        ammo = magazineSize;
        reloading = false;
    }

    void UpdateWeaponKick(float dt)
    {
        if (weaponModel == null) return;

        kickOffset = Mathf.Lerp(kickOffset, 0f, dt * weaponKickReturnSpeed);
        weaponModel.localPosition = weaponStartPos - Vector3.forward * kickOffset;
    }

    void OnGUI()
    {
        if (playerCamera == null) return;

        if (showCrosshair)
        {
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            float spreadPixels = Mathf.Tan(currentSpread * Mathf.Deg2Rad)
                / Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * cy;
            float gap = 4f + spreadPixels;

            GUI.color = hitMarkerTimer > 0f ? Color.red : Color.white;
            Texture2D tex = Texture2D.whiteTexture;
            float len = crosshairLength;
            float th = crosshairThickness;

            GUI.DrawTexture(new Rect(cx - th * 0.5f, cy - gap - len, th, len), tex);
            GUI.DrawTexture(new Rect(cx - th * 0.5f, cy + gap, th, len), tex);
            GUI.DrawTexture(new Rect(cx - gap - len, cy - th * 0.5f, len, th), tex);
            GUI.DrawTexture(new Rect(cx + gap, cy - th * 0.5f, len, th), tex);
            GUI.DrawTexture(new Rect(cx - th, cy - th, th * 2f, th * 2f), tex);
            GUI.color = Color.white;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = uiFontSize;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.LowerRight;
        style.normal.textColor = Color.white;

        string text = reloading ? "RELOAD" : ammo + " / " + magazineSize;
        GUI.Label(new Rect(Screen.width - 320, Screen.height - 80, 300, 60), text, style);
    }
}