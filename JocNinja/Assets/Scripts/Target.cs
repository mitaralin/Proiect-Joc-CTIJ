using System.Collections;
using UnityEngine;

public class Target : MonoBehaviour
{
    public bool respawn = true;
    public float respawnTime = 2f;

    public bool IsAlive { get; private set; } = true;

    public void Kill()
    {
        if (!IsAlive) return;
        IsAlive = false;

        if (respawn) StartCoroutine(RespawnRoutine());
        else Destroy(gameObject);
    }

    IEnumerator RespawnRoutine()
    {
        SetVisible(false);
        yield return new WaitForSeconds(respawnTime);
        SetVisible(true);
        IsAlive = true;
    }

    void SetVisible(bool visible)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
        foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = visible;
    }
}