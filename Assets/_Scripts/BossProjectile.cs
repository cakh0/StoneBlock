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

    [Header("Vùng va chạm trực tiếp với thân Player")]
    public float hitThresholdX = 0.65f;
    [Tooltip("Đủ rộng để khớp khoảng cách từ tâm chân Player lên tâm làn đạn")]
    public float hitThresholdY = 1.75f;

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

    public static void ResetSceneCache()
    {
        sceneRefsCached = false;
        cachedPlayerRoot = null;
        cachedAirLane = null;
        cachedGroundLane = null;
        ActiveProjectiles.Clear();
    }

    private static void EnsureSceneRefsCached()
    {
        if (sceneRefsCached && cachedPlayerRoot != null) return;

        GameObject pObj = GameObject.Find("Player");
        if (pObj != null) cachedPlayerRoot = pObj.transform;

        GameObject airHz = GameObject.Find("HitZone_Air") ?? GameObject.Find("Air_Spawn");
        if (airHz != null)
        {
            cachedAirLane = airHz.transform;
            if (airHz.TryGetComponent<HitZone>(out HitZone hz))
                cachedAirHitZoneRadius = hz.greatRange;
        }

        GameObject groundHz = GameObject.Find("HitZone_Ground") ?? GameObject.Find("Ground_Spawn");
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

        if (player != null) cachedPlayerRoot = player;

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
            Vector3 playerPos = cachedPlayerRoot.position;

            bool isSameLane = true;
            float hitZoneX = playerPos.x + 1.8f;

            if (cachedAirLane != null && cachedGroundLane != null)
            {
                isAirBullet = Mathf.Abs(transform.position.y - cachedAirLane.position.y) <
                              Mathf.Abs(transform.position.y - cachedGroundLane.position.y);

                bool playerInAir = Mathf.Abs(playerPos.y - cachedAirLane.position.y) <
                                   Mathf.Abs(playerPos.y - cachedGroundLane.position.y);

                isSameLane = (playerInAir == isAirBullet);
                hitZoneX = isAirBullet ? cachedAirLane.position.x : cachedGroundLane.position.x;
            }

            // 1. Đạn Parry: bấm đúng lúc trong vùng HitZone để phản đòn về Boss
            if (isParryable && lastParryFrame != Time.frameCount && IsParryInputPressed())
            {
                float distToHitZoneX = Mathf.Abs(transform.position.x - hitZoneX);
                if (distToHitZoneX <= hitZoneParryRadius && IsClosestParryableToHitZone(hitZoneX))
                {
                    lastParryFrame = Time.frameCount;
                    TriggerParry();
                    return;
                }
            }

            // 2. Chạm trực tiếp vào Player (cùng làn) -> trừ 1 HP và biến mất ngay
            float distX = Mathf.Abs(transform.position.x - playerPos.x);
            float distY = Mathf.Abs(transform.position.y - playerPos.y);

            if (isSameLane && distX <= hitThresholdX && distY <= hitThresholdY)
            {
                hasResolved = true;
                if (spriteRenderer != null) spriteRenderer.enabled = false;
                ApplyDamageToPlayer();
                Destroy(gameObject);
                return;
            }
        }

        // 3. Nếu người chơi né được (không chạm Player) -> bay khuất khỏi màn hình 20:9 rồi biến mất
        if (transform.position.x <= cachedScreenLeftExitX)
        {
            hasResolved = true;
            Destroy(gameObject);
        }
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

        HitZone.SpawnFloatingJudgement(
            transform.position + Vector3.up * 0.6f,
            "PARRY!",
            new Color(1f, 0.3f, 0.85f, 1f)
        );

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