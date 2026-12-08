using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    [Header("Tốc độ di chuyển cơ bản của quái")]
    public float moveSpeed = 6.5f;
    [Tooltip("Giới hạn tốc độ tuyệt đối tối đa sau khi nhân hệ số Endless")]
    public float maxAbsoluteSpeed = 16f;

    [Header("Va chạm với Sprite Player")]
    public int damageToPlayer = 1;
    [Tooltip("Tỷ lệ thu gọn vùng va chạm theo chiều ngang của Sprite Player (0.75 = chạm sát thân mới tính)")]
    [Range(0.2f, 1.5f)] public float spriteHitboxScaleX = 0.75f;
    [Tooltip("Tỷ lệ thu gọn vùng va chạm theo chiều dọc của Sprite Player (0.75 = chỉ tính khi cùng làn)")]
    [Range(0.2f, 1.5f)] public float spriteHitboxScaleY = 0.75f;

    [Header("Giới hạn hủy khi chạy khuất màn hình (20:9)")]
    [Tooltip("Tọa độ X tự hủy sau khi chạy khuất hẳn khỏi mép trái màn hình 20:9")]
    public float destroyX = -12.8f;

    private static Transform cachedPlayerRoot;
    private static SpriteRenderer[] cachedPlayerRenderers;
    private static float cachedLeftExitX = -12.8f;
    private static bool exitBoundCached = false;

    private float appliedMultiplier = 1f;
    private bool allowRealtimeSync = true;
    private bool hasDealtDamage = false;
    private bool isBossProjectile = false;

    public float EffectiveMoveSpeed => Mathf.Min(maxAbsoluteSpeed, moveSpeed * appliedMultiplier);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetStaticCache()
    {
        cachedPlayerRoot = null;
        cachedPlayerRenderers = null;
        exitBoundCached = false;
    }

    void Start()
    {
        isBossProjectile = GetComponent<BossProjectile>() != null;
        if (!isBossProjectile && Spawner.Instance != null)
        {
            appliedMultiplier = Spawner.Instance.CurrentEnemySpeedMultiplier;
            allowRealtimeSync = Spawner.Instance.updateActiveEnemiesRealtime;
        }

        EnsurePlayerAndBoundsCached();
    }

    private void EnsurePlayerAndBoundsCached()
    {
        if (cachedPlayerRoot == null)
        {
            GameObject pObj = GameObject.Find("Player");
            if (pObj != null)
            {
                cachedPlayerRoot = pObj.transform;
                SpriteRenderer[] allSrs = cachedPlayerRoot.GetComponentsInChildren<SpriteRenderer>(true);
                List<SpriteRenderer> validSrs = new List<SpriteRenderer>(allSrs.Length);
                for (int i = 0; i < allSrs.Length; i++)
                {
                    if (allSrs[i] != null &&
                        allSrs[i].gameObject.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        validSrs.Add(allSrs[i]);
                    }
                }
                cachedPlayerRenderers = validSrs.ToArray();
            }
        }

        if (!exitBoundCached)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                float halfWidth = cam.orthographicSize * cam.aspect;
                cachedLeftExitX = Mathf.Min(destroyX, cam.transform.position.x - halfWidth - 1.7f);
            }
            else
            {
                cachedLeftExitX = destroyX;
            }
            exitBoundCached = true;
        }
    }

    public void ApplySpeedMultiplier(float multiplier, bool realtimeSync)
    {
        appliedMultiplier = Mathf.Max(1f, multiplier);
        allowRealtimeSync = realtimeSync;
    }

    void Update()
    {
        if (isBossProjectile) return;

        if (GameFlowManager.Instance != null && !GameFlowManager.Instance.isPlaying)
            return;

        if (allowRealtimeSync && Spawner.Instance != null)
        {
            appliedMultiplier = Spawner.Instance.CurrentEnemySpeedMultiplier;
        }

        transform.position += Vector3.left * (EffectiveMoveSpeed * Time.deltaTime);

        if (cachedPlayerRoot == null)
        {
            EnsurePlayerAndBoundsCached();
        }

        // 1. Va chạm trực tiếp vào Sprite Player (cùng làn) -> trừ HP và biến mất ngay
        if (!hasDealtDamage && IsTouchingActivePlayerSprite())
        {
            hasDealtDamage = true;
            HideRenderers();

            if (PlayerHealth.Instance != null)
            {
                PlayerHealth.Instance.TakeDamage(damageToPlayer);
            }

            Destroy(gameObject);
            return;
        }

        // 2. Không tap trúng và không chạm Player -> chạy khuất khỏi rìa trái màn hình 20:9 rồi trừ HP và biến mất
        float exitX = Mathf.Min(destroyX, cachedLeftExitX);
        if (transform.position.x <= exitX)
        {
            if (!hasDealtDamage)
            {
                hasDealtDamage = true;
                if (PlayerHealth.Instance != null)
                {
                    PlayerHealth.Instance.TakeDamage(damageToPlayer);
                }
            }

            Destroy(gameObject);
        }
    }

    private void HideRenderers()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null) renderers[i].enabled = false;
        }
    }

    private bool IsTouchingActivePlayerSprite()
    {
        Vector3 enemyPos = transform.position;

        if (cachedPlayerRenderers != null)
        {
            for (int i = 0; i < cachedPlayerRenderers.Length; i++)
            {
                SpriteRenderer sr = cachedPlayerRenderers[i];
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;

                Bounds b = sr.bounds;
                float hitHalfX = Mathf.Max(0.35f, b.extents.x * spriteHitboxScaleX);
                float hitHalfY = Mathf.Max(0.45f, b.extents.y * spriteHitboxScaleY);

                if (Mathf.Abs(enemyPos.x - b.center.x) <= hitHalfX &&
                    Mathf.Abs(enemyPos.y - b.center.y) <= hitHalfY)
                {
                    return true;
                }
            }
            return false;
        }

        if (cachedPlayerRoot != null)
        {
            Vector3 pPos = cachedPlayerRoot.position;
            return Mathf.Abs(enemyPos.x - pPos.x) <= 0.65f &&
                   Mathf.Abs(enemyPos.y - pPos.y) <= 0.85f;
        }

        return false;
    }
}