using UnityEngine;
using FMODUnity;
using FMOD.Studio;

public class BossProjectile : MonoBehaviour
{
    [Header("Cấu hình di chuyển & Parry")]
    [Tooltip("Hệ số nhân tốc độ khi đạn bị phản ngược về phía Boss")]
    public float reflectSpeedMultiplier = 1.45f;
    [Tooltip("Tốc độ tối thiểu khi đạn bay ngược về Boss")]
    public float minReflectSpeed = 14f;
    [Tooltip("Bán kính bắt Parry (tự đồng bộ theo goodRange của HitZone nếu tìm thấy)")]
    public float parryWindowRadius = 1.75f;
    [Tooltip("Khoảng cách chạm Boss để kích nổ và gây sát thương")]
    public float bossImpactRadius = 0.85f;
    [Tooltip("Bật/tắt hiệu ứng vòng sáng & khựng khung hình ngay lúc Parry")]
    public bool enableParryEffect = false;

    private static Transform cachedAirHitZone;
    private static Transform cachedGroundHitZone;
    private static float cachedAirParryRadius = -1f;
    private static float cachedGroundParryRadius = -1f;
    private static float cachedAirPerfectRadius = 0.85f;
    private static float cachedGroundPerfectRadius = 0.85f;

    private float moveSpeed;
    private bool isParryable;
    private bool isReflected = false;
    private bool isAirLane;
    private bool hasResolvedPlayerPass = false;
    private float perfectWindowRadius = 0.85f;

    private Transform playerTransform;
    private Transform bossTransform;
    private Transform hitZoneTransform;
    private BossController bossController;
    private KeyCode parryKey;
    private EventReference parryEvent;
    private SpriteRenderer spriteRenderer;

    public static void ResetSceneCache()
    {
        cachedAirHitZone = null;
        cachedGroundHitZone = null;
        cachedAirParryRadius = -1f;
        cachedGroundParryRadius = -1f;
        cachedAirPerfectRadius = 0.85f;
        cachedGroundPerfectRadius = 0.85f;
    }

    void Awake()
    {
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
    }

    public void Initialize(
        float speed,
        bool isParry,
        Sprite bulletSprite,
        Transform player,
        Transform boss,
        BossController controller,
        KeyCode keyToUse,
        EventReference parrySfx,
        bool airLane)
    {
        moveSpeed = speed;
        isParryable = isParry;
        isReflected = false;
        hasResolvedPlayerPass = false;
        isAirLane = airLane;

        playerTransform = player;
        bossTransform = boss;
        bossController = controller;
        parryKey = keyToUse;
        parryEvent = parrySfx;

        EnemyMovement legacyMovement = GetComponent<EnemyMovement>();
        if (legacyMovement != null)
            legacyMovement.enabled = false;

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            if (bulletSprite != null)
                spriteRenderer.sprite = bulletSprite;

            spriteRenderer.flipX = false;
            spriteRenderer.sortingOrder = 15;
        }

        transform.rotation = Quaternion.identity;
        ResolveLaneHitZone();
    }

    private void ResolveLaneHitZone()
    {
        if (isAirLane)
        {
            if (cachedAirHitZone == null)
            {
                GameObject zoneObj = GameObject.Find("HitZone_Air");
                if (zoneObj != null)
                {
                    cachedAirHitZone = zoneObj.transform;
                    HitZone hz = zoneObj.GetComponent<HitZone>();
                    cachedAirParryRadius = hz != null ? hz.goodRange : parryWindowRadius;
                    cachedAirPerfectRadius = hz != null ? hz.perfectRange : 0.85f;
                }
            }

            hitZoneTransform = cachedAirHitZone;
            if (cachedAirParryRadius > 0f)
                parryWindowRadius = cachedAirParryRadius;
            perfectWindowRadius = cachedAirPerfectRadius;
        }
        else
        {
            if (cachedGroundHitZone == null)
            {
                GameObject zoneObj = GameObject.Find("HitZone_Ground");
                if (zoneObj != null)
                {
                    cachedGroundHitZone = zoneObj.transform;
                    HitZone hz = zoneObj.GetComponent<HitZone>();
                    cachedGroundParryRadius = hz != null ? hz.goodRange : parryWindowRadius;
                    cachedGroundPerfectRadius = hz != null ? hz.perfectRange : 0.85f;
                }
            }

            hitZoneTransform = cachedGroundHitZone;
            if (cachedGroundParryRadius > 0f)
                parryWindowRadius = cachedGroundParryRadius;
            perfectWindowRadius = cachedGroundPerfectRadius;
        }
    }

    void Update()
    {
        if (GameFlowManager.Instance != null && !GameFlowManager.Instance.isPlaying)
            return;

        if (isReflected)
        {
            UpdateReflectedFlight();
            return;
        }

        transform.position += Vector3.left * (moveSpeed * Time.deltaTime);
        transform.rotation = Quaternion.identity;

        // Không tranh chấp phím bấm khi Boss đang trong pha áp sát cận chiến
        if (!BossController.IsAnyBossInMeleeRush)
        {
            bool parryInputPressed = Input.GetKeyDown(parryKey) || MobileTouchInput.GetLaneDown(isAirLane);
            if (isParryable && parryInputPressed && IsClosestInParryWindow())
            {
                float zoneX = GetHitZoneX();
                float distX = Mathf.Abs(transform.position.x - zoneX);
                bool isPerfect = distX <= perfectWindowRadius;

                Vector3 popupPos = (hitZoneTransform != null ? hitZoneTransform.position : transform.position) + Vector3.up * 0.9f;
                HitZone.SpawnFloatingJudgement(
                    popupPos,
                    isPerfect ? "PERFECT!" : "GOOD",
                    isPerfect ? new Color(1f, 0.85f, 0.1f, 1f) : new Color(0.2f, 0.95f, 0.45f, 1f)
                );

                if (ScoreManager.Instance != null)
                {
                    ScoreManager.Instance.RegisterHit(
                        isPerfect ? HitJudgmentType.Perfect : HitJudgmentType.Good,
                        isPerfect ? 100 : 50
                    );
                }

                if (PlayerHealth.Instance != null)
                {
                    PlayerHealth.Instance.NotifySuccessfulHit();
                }

                ReflectTowardsBoss();
                return;
            }
        }

        CheckPlayerCollisionOrMiss();
    }

    private float GetHitZoneX()
    {
        if (hitZoneTransform != null) return hitZoneTransform.position.x;
        if (playerTransform != null) return playerTransform.position.x;
        return -5.5f;
    }

    private bool IsClosestInParryWindow()
    {
        float zoneX = GetHitZoneX();
        float myDistX = Mathf.Abs(transform.position.x - zoneX);
        if (myDistX > parryWindowRadius) return false;

        BossProjectile[] allBullets = FindObjectsByType<BossProjectile>(FindObjectsSortMode.None);
        foreach (BossProjectile other in allBullets)
        {
            if (other == null || other == this || other.isReflected || !other.isParryable) continue;
            if (other.isAirLane != isAirLane) continue;

            float otherDistX = Mathf.Abs(other.transform.position.x - zoneX);
            if (otherDistX < myDistX)
                return false;
        }

        return true;
    }

    public void ReflectTowardsBoss()
    {
        if (isReflected) return;
        isReflected = true;

        transform.rotation = Quaternion.identity;
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = !spriteRenderer.flipX;
        }

        PlayParrySound();

        if (enableParryEffect)
        {
            if (bossController != null)
                bossController.TriggerParryHitstop();

            RoarShockwave.Spawn(transform.position, new Color(1f, 0.45f, 0.85f, 0.95f), 4.5f, 0.25f);
        }
    }

    private void UpdateReflectedFlight()
    {
        Vector3 bossTargetPos = GetBossTargetPosition();
        float returnSpeed = Mathf.Max(moveSpeed * reflectSpeedMultiplier, minReflectSpeed);

        transform.position = Vector3.MoveTowards(
            transform.position,
            bossTargetPos,
            returnSpeed * Time.deltaTime
        );

        transform.rotation = Quaternion.identity;

        if (Vector2.Distance(transform.position, bossTargetPos) <= bossImpactRadius)
        {
            OnHitBoss(bossTargetPos);
        }
    }

    private Vector3 GetBossTargetPosition()
    {
        if (bossTransform != null)
        {
            if (bossController != null)
                return bossTransform.TransformPoint(bossController.mouthOffset);

            return bossTransform.position;
        }

        return new Vector3(6.2f, transform.position.y, 0f);
    }

    private void OnHitBoss(Vector3 impactPos)
    {
        if (bossController != null)
        {
            bossController.TakeBossDamage(1);
        }

        RoarShockwave.Spawn(impactPos, new Color(1f, 0.82f, 0.25f, 0.95f), 6.5f, 0.32f);
        GameObject burstObj = new GameObject("ParryImpactBurst");
        burstObj.transform.position = impactPos;
        BossExplosionBurstFX fx = burstObj.AddComponent<BossExplosionBurstFX>();
        fx.Play(0.75f);

        Destroy(gameObject);
    }

    private void CheckPlayerCollisionOrMiss()
    {
        if (!hasResolvedPlayerPass && playerTransform != null)
        {
            float dx = Mathf.Abs(transform.position.x - playerTransform.position.x);
            float dy = Mathf.Abs(transform.position.y - playerTransform.position.y);

            if (dx <= 0.55f && dy <= 0.75f)
            {
                hasResolvedPlayerPass = true;
                if (PlayerHealth.Instance != null)
                    PlayerHealth.Instance.TakeDamage(1);
                else
                    playerTransform.gameObject.SendMessage("TakeDamage", 1, SendMessageOptions.DontRequireReceiver);

                Destroy(gameObject);
                return;
            }
        }

        if (transform.position.x < -14f)
        {
            Destroy(gameObject);
        }
    }

    private void PlayParrySound()
    {
        if (parryEvent.IsNull) return;

        float vol = GameFlowManager.Instance != null
            ? GameFlowManager.Instance.EffectiveBossSfxVolume
            : 1f;

        if (vol <= 0.001f) return;

        EventInstance inst = RuntimeManager.CreateInstance(parryEvent);
        if (inst.isValid())
        {
            inst.setVolume(vol);
            inst.start();
            inst.release();
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (isReflected) return;

        if (other.CompareTag("Player"))
        {
            hasResolvedPlayerPass = true;
            if (PlayerHealth.Instance != null)
                PlayerHealth.Instance.TakeDamage(1);
            else
                other.gameObject.SendMessage("TakeDamage", 1, SendMessageOptions.DontRequireReceiver);

            Destroy(gameObject);
        }
    }
}
