using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using FMODUnity;

public class BossProjectile : MonoBehaviour
{
    private static readonly List<BossProjectile> ActiveProjectiles = new List<BossProjectile>(64);
    private static Transform cachedPlayerRoot;
    private static SpriteRenderer[] cachedPlayerBodyRenderers;
    private static Transform cachedAirLane;
    private static Transform cachedGroundLane;
    private static float cachedAirHitZoneRadius = 1.85f;
    private static float cachedGroundHitZoneRadius = 1.85f;
    private static float cachedScreenLeftExitX = -12.8f;
    private static bool sceneRefsCached = false;
    private static int lastParryFrame = -1;

    private float speed;
    private bool isParryable;
    private bool isAirBullet;
    private Transform bossTransform;
    private BossController bossController;
    private KeyCode parryKey;
    private EventReference parrySfxEvent;

    [Header("Bán kính bắt Parry tính từ tâm HitZone (o)")]
    [Tooltip("Tự động lấy theo Great Range của HitZone nếu có, hoặc dùng giá trị này")]
    public float hitZoneParryRadius = 1.85f;

    [Header("Thu gọn vùng va chạm trên Sprite Player (áp dụng cho đạn thường)")]
    [Range(0.2f, 1.2f)] public float playerHitboxScaleX = 0.72f;
    [Range(0.2f, 1.2f)] public float playerHitboxScaleY = 0.72f;

    [Header("Cho phép Parry đạn hồng")]
    public bool allowParry = true;

    private bool isReflected = false;
    private bool hasResolved = false;
    private SpriteRenderer spriteRenderer;

    void OnEnable()
    {
        if (!ActiveProjectiles.Contains(this))
        {
            ActiveProjectiles.Add(this);
        }
    }

    void OnDisable()
    {
        ActiveProjectiles.Remove(this);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void ResetSceneCache()
    {
        sceneRefsCached = false;
        cachedPlayerRoot = null;
        cachedPlayerBodyRenderers = null;
        cachedAirLane = null;
        cachedGroundLane = null;
        ActiveProjectiles.Clear();
    }

    private static void CachePlayerBodyRenderers(Transform playerRoot)
    {
        if (playerRoot == null)
        {
            cachedPlayerBodyRenderers = null;
            return;
        }

        List<SpriteRenderer> bodySrs = new List<SpriteRenderer>(4);

        PlayerAction pa = playerRoot.GetComponentInChildren<PlayerAction>(true);
        if (pa != null && pa.targetSpriteRenderer != null)
        {
            bodySrs.Add(pa.targetSpriteRenderer);
        }

        SpriteRenderer[] allSrs = playerRoot.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < allSrs.Length; i++)
        {
            SpriteRenderer sr = allSrs[i];
            if (sr == null || bodySrs.Contains(sr)) continue;

            if (sr.gameObject.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            bodySrs.Add(sr);
        }

        cachedPlayerBodyRenderers = bodySrs.ToArray();
    }

    private static void EnsureSceneRefsCached()
    {
        if (sceneRefsCached && cachedPlayerRoot != null) return;

        GameObject pObj = GameObject.Find("Player");
        if (pObj != null)
        {
            cachedPlayerRoot = pObj.transform;
            CachePlayerBodyRenderers(cachedPlayerRoot);
        }

        GameObject airHz = GameObject.Find("HitZone_Air") ?? GameObject.Find("Air_Spawn");
        GameObject groundHz = GameObject.Find("HitZone_Ground") ?? GameObject.Find("Ground_Spawn");

        if (airHz == null || groundHz == null)
        {
            GameObject hitZoneParent = GameObject.Find("HitZone");
            if (hitZoneParent != null && hitZoneParent.transform.childCount >= 2)
            {
                Transform c0 = hitZoneParent.transform.GetChild(0);
                Transform c1 = hitZoneParent.transform.GetChild(1);
                if (c0.position.y >= c1.position.y)
                {
                    if (airHz == null) airHz = c0.gameObject;
                    if (groundHz == null) groundHz = c1.gameObject;
                }
                else
                {
                    if (airHz == null) airHz = c1.gameObject;
                    if (groundHz == null) groundHz = c0.gameObject;
                }
            }
        }

        if (airHz != null)
        {
            cachedAirLane = airHz.transform;
            if (airHz.TryGetComponent<HitZone>(out HitZone hz))
                cachedAirHitZoneRadius = hz.greatRange;
        }

        if (groundHz != null)
        {
            cachedGroundLane = groundHz.transform;
            if (groundHz.TryGetComponent<HitZone>(out HitZone hz))
                cachedGroundHitZoneRadius = hz.greatRange;
        }

        Camera cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            float halfWidth = cam.orthographicSize * cam.aspect;
            cachedScreenLeftExitX = Mathf.Min(-12.8f, cam.transform.position.x - halfWidth - 1.5f);
        }
        else
        {
            cachedScreenLeftExitX = -12.8f;
        }

        sceneRefsCached = true;
    }

    public void Initialize(
        float moveSpeed,
        bool canParry,
        Sprite customSprite,
        Transform player,
        Transform boss,
        BossController controller,
        KeyCode assignedParryKey,
        EventReference sfxEvent,
        bool spawnedOnAirLane = false)
    {
        EnsureSceneRefsCached();

        if (player != null && cachedPlayerRoot != player)
        {
            cachedPlayerRoot = player;
            CachePlayerBodyRenderers(cachedPlayerRoot);
        }

        if (TryGetComponent<EnemyMovement>(out EnemyMovement leftoverEnemyMove))
        {
            Destroy(leftoverEnemyMove);
        }

        Collider2D[] cols = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < cols.Length; i++)
        {
            cols[i].enabled = false;
        }

        speed = moveSpeed;
        isParryable = allowParry && canParry;
        bossTransform = boss;
        bossController = controller;
        parryKey = assignedParryKey;
        parrySfxEvent = sfxEvent;

        isReflected = false;
        hasResolved = false;

        if (cachedAirLane != null && cachedGroundLane != null)
        {
            float distToAir = Mathf.Abs(transform.position.y - cachedAirLane.position.y);
            float distToGround = Mathf.Abs(transform.position.y - cachedGroundLane.position.y);
            isAirBullet = distToAir < distToGround;
        }
        else
        {
            isAirBullet = spawnedOnAirLane;
        }

        hitZoneParryRadius = isAirBullet ? cachedAirHitZoneRadius : cachedGroundHitZoneRadius;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = 15;

            if (customSprite != null)
            {
                spriteRenderer.sprite = customSprite;
                spriteRenderer.color = Color.white;
            }
            else
            {
                spriteRenderer.color = isParryable
                    ? new Color(1f, 0.25f, 0.8f, 1f)
                    : new Color(1f, 0.35f, 0.2f, 1f);
            }
        }

        if (isParryable)
        {
            transform.localScale *= 1.15f;
        }
    }

    private bool IsParryInputPressed()
    {
        if (MobileTouchInput.GetLaneDown(isAirBullet)) return true;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (parryKey == KeyCode.F && Keyboard.current.fKey.wasPressedThisFrame) return true;
            if (parryKey == KeyCode.J && Keyboard.current.jKey.wasPressedThisFrame) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(parryKey)) return true;
#endif
        return false;
    }

    void Update()
    {
        if (hasResolved) return;

        if (isReflected)
        {
            HandleReflectedMovement();
            return;
        }

        transform.position += Vector3.left * (speed * Time.deltaTime);

        if (!sceneRefsCached || cachedPlayerRoot == null)
        {
            EnsureSceneRefsCached();
        }

        if (cachedPlayerRoot != null)
        {
            float hitZoneX = cachedPlayerRoot.position.x + 1.8f;
            if (cachedAirLane != null && cachedGroundLane != null)
            {
                isAirBullet = Mathf.Abs(transform.position.y - cachedAirLane.position.y) <
                              Mathf.Abs(transform.position.y - cachedGroundLane.position.y);
                hitZoneX = isAirBullet ? cachedAirLane.position.x : cachedGroundLane.position.x;
            }

            if (isParryable)
            {
                // Đạn Parry: bấm đúng lúc trong vùng HitZone để phản đòn; không bấm trúng thì không trừ HP
                if (lastParryFrame != Time.frameCount && IsParryInputPressed())
                {
                    float distToHitZoneX = Mathf.Abs(transform.position.x - hitZoneX);
                    if (distToHitZoneX <= hitZoneParryRadius && IsClosestParryableToHitZone(hitZoneX))
                    {
                        lastParryFrame = Time.frameCount;
                        TriggerParry();
                        return;
                    }
                }
            }
            else
            {
                // Đạn thường: chạm trực tiếp vào Sprite nhân vật -> trừ 1 HP và biến mất ngay
                if (IsTouchingActivePlayerSprite())
                {
                    hasResolved = true;
                    if (spriteRenderer != null) spriteRenderer.enabled = false;
                    ApplyDamageToPlayer();
                    Destroy(gameObject);
                    return;
                }
            }
        }

        // Bay khuất hẳn khỏi mép trái màn hình 20:9 rồi biến mất
        if (transform.position.x <= cachedScreenLeftExitX)
        {
            hasResolved = true;
            Destroy(gameObject);
        }
    }

    private bool IsTouchingActivePlayerSprite()
    {
        if (cachedPlayerBodyRenderers == null || cachedPlayerBodyRenderers.Length == 0)
            return false;

        Vector3 bulletCenter = spriteRenderer != null ? spriteRenderer.bounds.center : transform.position;
        float bulletHalfX = spriteRenderer != null ? Mathf.Min(0.35f, spriteRenderer.bounds.extents.x * 0.65f) : 0.2f;
        float bulletHalfY = spriteRenderer != null ? Mathf.Min(0.35f, spriteRenderer.bounds.extents.y * 0.65f) : 0.2f;

        for (int i = 0; i < cachedPlayerBodyRenderers.Length; i++)
        {
            SpriteRenderer sr = cachedPlayerBodyRenderers[i];
            if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;

            Bounds b = sr.bounds;
            float playerHalfX = Mathf.Max(0.3f, b.extents.x * playerHitboxScaleX);
            float playerHalfY = Mathf.Max(0.35f, b.extents.y * playerHitboxScaleY);

            if (Mathf.Abs(bulletCenter.x - b.center.x) <= (playerHalfX + bulletHalfX) &&
                Mathf.Abs(bulletCenter.y - b.center.y) <= (playerHalfY + bulletHalfY))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsClosestParryableToHitZone(float hitZoneX)
    {
        float myDist = Mathf.Abs(transform.position.x - hitZoneX);

        for (int i = 0; i < ActiveProjectiles.Count; i++)
        {
            BossProjectile other = ActiveProjectiles[i];
            if (other == null || other == this) continue;
            if (other.isReflected || other.hasResolved || !other.isParryable) continue;
            if (other.isAirBullet != this.isAirBullet) continue;

            float otherDist = Mathf.Abs(other.transform.position.x - hitZoneX);
            if (otherDist < myDist - 0.001f)
            {
                return false;
            }
        }
        return true;
    }

    private void ApplyDamageToPlayer()
    {
        if (PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.TakeDamage(1);
        }
        else if (cachedPlayerRoot != null)
        {
            PlayerHealth ph = cachedPlayerRoot.GetComponentInChildren<PlayerHealth>();
            if (ph != null) ph.TakeDamage(1);
        }
    }

    private void TriggerParry()
    {
        isReflected = true;

        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.cyan;
        }

        if (!parrySfxEvent.IsNull)
        {
            float vol = GameFlowManager.Instance != null ? GameFlowManager.Instance.EffectiveGameplaySfxVolume : 1f;
            GameFlowManager.PlayFmodOneShot(parrySfxEvent, vol);
        }

        if (bossController != null)
        {
            bossController.TriggerParryHitstop();
        }
    }

    private void HandleReflectedMovement()
    {
        if (bossTransform == null)
        {
            hasResolved = true;
            Destroy(gameObject);
            return;
        }

        Vector3 dir = (bossTransform.position - transform.position).normalized;
        float returnSpeed = Mathf.Max(speed * 2.4f, 14f);
        transform.position += dir * returnSpeed * Time.deltaTime;
        transform.Rotate(0f, 0f, 720f * Time.deltaTime);

        if (Vector3.Distance(transform.position, bossTransform.position) < 0.9f)
        {
            hasResolved = true;
            if (bossController != null)
            {
                bossController.TakeBossDamage(1);
            }
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            Destroy(gameObject);
        }
    }
}