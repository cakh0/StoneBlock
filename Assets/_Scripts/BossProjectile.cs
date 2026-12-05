using UnityEngine;
using FMODUnity;

public class BossProjectile : MonoBehaviour
{
    private float speed;
    private bool isParryable;
    private bool isAirBullet;
    private Transform playerRootTransform;
    private Transform activePlayerTransform;
    private Transform bossTransform;
    private Transform airLaneTransform;
    private Transform groundLaneTransform;
    private Transform laneHitZoneTransform;
    private BossController bossController;
    private KeyCode parryKey;
    private EventReference parrySfxEvent;

    [Header("Bán kính bắt Parry tính từ tâm HitZone (o)")]
    [Tooltip("Tự động lấy theo Great Range của HitZone nếu có, hoặc dùng giá trị này")]
    public float hitZoneParryRadius = 1.85f;

    [Header("Vùng va chạm gây mất máu với thân Player")]
    public float hitThresholdX = 0.45f;
    public float hitThresholdY = 0.55f;

    [Header("Cho phép Parry đạn hồng")]
    public bool allowParry = true;

    private static int lastParryFrame = -1;

    private bool isReflected = false;
    private bool hasHitPlayer = false;
    private bool hasPassedPlayer = false;
    private SpriteRenderer spriteRenderer;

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
        if (TryGetComponent<EnemyMovement>(out EnemyMovement leftoverEnemyMove))
        {
            Destroy(leftoverEnemyMove);
        }

        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
        {
            col.enabled = false;
        }

        speed = moveSpeed;
        isParryable = allowParry && canParry;
        isAirBullet = spawnedOnAirLane;
        playerRootTransform = player != null ? player : GameObject.Find("Player")?.transform;
        activePlayerTransform = ResolveActivePlayerTransform(playerRootTransform);
        bossTransform = boss;
        bossController = controller;
        parryKey = assignedParryKey;
        parrySfxEvent = sfxEvent;

        string hitZoneName = isAirBullet ? "HitZone_Air" : "HitZone_Ground";
        GameObject hzObj = GameObject.Find(hitZoneName);
        if (hzObj != null)
        {
            laneHitZoneTransform = hzObj.transform;
            HitZone hzScript = hzObj.GetComponent<HitZone>();
            if (hzScript != null)
            {
                hitZoneParryRadius = hzScript.greatRange;
            }
        }

        airLaneTransform = GameObject.Find("HitZone_Air")?.transform ?? GameObject.Find("Air_Spawn")?.transform;
        groundLaneTransform = GameObject.Find("HitZone_Ground")?.transform ?? GameObject.Find("Ground_Spawn")?.transform;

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

    private Transform ResolveActivePlayerTransform(Transform rootPlayer)
    {
        if (rootPlayer == null)
        {
            GameObject pObj = GameObject.Find("Player");
            if (pObj != null) rootPlayer = pObj.transform;
        }
        if (rootPlayer == null) return null;

        SpriteRenderer rootSr = rootPlayer.GetComponent<SpriteRenderer>();
        if (rootSr != null && rootSr.enabled) return rootPlayer;

        foreach (SpriteRenderer sr in rootPlayer.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr != null && sr.enabled) return sr.transform;
        }
        return rootPlayer;
    }

    void Update()
    {
        if (isReflected)
        {
            HandleReflectedMovement();
            return;
        }

        transform.position += Vector3.left * (speed * Time.deltaTime);

        if (activePlayerTransform == null)
        {
            activePlayerTransform = ResolveActivePlayerTransform(playerRootTransform);
        }

        if (activePlayerTransform != null && !hasHitPlayer && !hasPassedPlayer)
        {
            Vector3 playerPos = activePlayerTransform.position;

            // Tâm bắt Parry nằm đúng tại vòng tròn HitZone_Air hoặc HitZone_Ground
            float hitZoneX = laneHitZoneTransform != null
                ? laneHitZoneTransform.position.x
                : (playerPos.x + 1.8f);

            // 1. Chỉ cho phép Parry khi đạn nằm bên trong bán kính vòng tròn HitZone và chưa Parry viên nào khác trong frame này
            if (allowParry && isParryable && lastParryFrame != Time.frameCount && Input.GetKeyDown(parryKey))
            {
                float distToHitZoneX = Mathf.Abs(transform.position.x - hitZoneX);
                if (distToHitZoneX <= hitZoneParryRadius && IsClosestParryableToHitZone(hitZoneX))
                {
                    lastParryFrame = Time.frameCount;
                    TriggerParry();
                    return;
                }
            }

            // 2. Đạn đã bay qua sau lưng Player -> đánh dấu né thành công
            if (transform.position.x < playerPos.x - hitThresholdX)
            {
                hasPassedPlayer = true;
            }
            else
            {
                // 3. Kiểm tra va chạm gây mất máu khi cùng làn với Player
                bool isSameLane = true;
                if (airLaneTransform != null && groundLaneTransform != null)
                {
                    bool playerInAir = Mathf.Abs(playerPos.y - airLaneTransform.position.y) <
                                       Mathf.Abs(playerPos.y - groundLaneTransform.position.y);
                    isSameLane = (playerInAir == isAirBullet);
                }

                float distX = Mathf.Abs(transform.position.x - playerPos.x);
                float distY = Mathf.Abs(transform.position.y - playerPos.y);

                if (isSameLane && distX <= hitThresholdX && distY <= hitThresholdY)
                {
                    hasHitPlayer = true;
                    ApplyDamageToPlayer();
                    Destroy(gameObject);
                    return;
                }
            }
        }

        if (transform.position.x < -12f)
        {
            Destroy(gameObject);
        }
    }

    private bool IsClosestParryableToHitZone(float hitZoneX)
    {
        BossProjectile[] allBullets = FindObjectsByType<BossProjectile>(FindObjectsSortMode.None);
        float myDist = Mathf.Abs(transform.position.x - hitZoneX);

        foreach (BossProjectile other in allBullets)
        {
            if (other == null || other == this) continue;
            if (other.isReflected || other.hasHitPlayer || !other.isParryable) continue;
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
        else if (playerRootTransform != null)
        {
            PlayerHealth ph = playerRootTransform.GetComponentInChildren<PlayerHealth>();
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
            Destroy(gameObject);
            return;
        }

        Vector3 dir = (bossTransform.position - transform.position).normalized;
        float returnSpeed = Mathf.Max(speed * 2.4f, 14f);
        transform.position += dir * returnSpeed * Time.deltaTime;
        transform.Rotate(0f, 0f, 720f * Time.deltaTime);

        if (Vector3.Distance(transform.position, bossTransform.position) < 0.9f)
        {
            if (bossController != null)
            {
                bossController.TakeBossDamage(1);
            }
            Destroy(gameObject);
        }
    }
}