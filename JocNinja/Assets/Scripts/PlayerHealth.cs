using System;
using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }
    public static event Action OnPlayerRespawn;

    public Transform spawnPoint;
    public float respawnDelay = 0.6f;
    public float killHeight = -30f;
    public Color flashColor = new Color(1f, 0f, 0f, 0.55f);
    public int deathFontSize = 64;

    CharacterController controller;
    PlayerMovement movement;
    PlayerShooting shooting;
    Vector3 respawnPos;
    float respawnYaw;
    float flashAlpha;

    public bool IsDead { get; private set; }
    public float Speed => movement != null ? movement.HorizontalSpeed : 0f;
    public Vector3 AimPoint => transform.position + Vector3.up * (controller.height * 0.6f);

    void Awake()
    {
        Instance = this;
        controller = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        shooting = GetComponent<PlayerShooting>();
    }

    void Start()
    {
        if (spawnPoint != null)
        {
            respawnPos = spawnPoint.position;
            respawnYaw = spawnPoint.eulerAngles.y;
        }
        else
        {
            respawnPos = transform.position;
            respawnYaw = transform.eulerAngles.y;
        }
    }

    void Update()
    {
        if (!IsDead && transform.position.y < killHeight) Kill();

        if (flashAlpha > 0f)
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.deltaTime * flashColor.a / (respawnDelay + 0.3f));
    }

    public void SetCheckpoint(Vector3 position, float yaw)
    {
        respawnPos = position;
        respawnYaw = yaw;
    }

    public void Kill()
    {
        if (IsDead) return;
        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        IsDead = true;
        flashAlpha = flashColor.a;

        if (movement != null) movement.enabled = false;
        if (shooting != null) shooting.enabled = false;

        yield return new WaitForSeconds(respawnDelay);

        if (movement != null)
        {
            movement.Teleport(respawnPos, respawnYaw);
            movement.enabled = true;
        }
        if (shooting != null) shooting.enabled = true;

        IsDead = false;
        OnPlayerRespawn?.Invoke();
    }

    void OnGUI()
    {
        if (flashAlpha > 0.001f)
        {
            Color c = flashColor;
            c.a = flashAlpha;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (IsDead)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = deathFontSize;
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "ELIMINAT", style);
        }
    }
}