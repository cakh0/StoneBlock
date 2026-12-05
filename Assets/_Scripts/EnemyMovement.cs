using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    [Header("Tốc độ di chuyển cơ bản của quái")]
    public float moveSpeed = 6.5f;
    [Tooltip("Giới hạn tốc độ tuyệt đối tối đa sau khi nhân hệ số Endless")]
    public float maxAbsoluteSpeed = 16f;

    [Header("Sát thương & Giới hạn hủy ngoài màn hình")]
    public int damageToPlayer = 1;
    [Tooltip("Tọa độ X khi quái vượt qua Player và gây sát thương")]
    public float passPlayerX = -6.2f;
    [Tooltip("Tọa độ X tự hủy khi ra khỏi mép trái màn hình")]
    public float destroyX = -11.5f;

    private float appliedMultiplier = 1f;
    private bool allowRealtimeSync = true;
    private bool hasDealtDamage = false;
    private bool isBossProjectile = false;

    public float EffectiveMoveSpeed => Mathf.Min(maxAbsoluteSpeed, moveSpeed * appliedMultiplier);

    void Start()
    {
        isBossProjectile = GetComponent<BossProjectile>() != null;
        if (!isBossProjectile && Spawner.Instance != null)
        {
            appliedMultiplier = Spawner.Instance.CurrentEnemySpeedMultiplier;
            allowRealtimeSync = Spawner.Instance.updateActiveEnemiesRealtime;
        }
    }

    public void ApplySpeedMultiplier(float multiplier, bool realtimeSync)
    {
        appliedMultiplier = Mathf.Max(1f, multiplier);
        allowRealtimeSync = realtimeSync;
    }

    void Update()
    {
        // Đạn của Boss tự di chuyển theo BossProjectile.cs
        if (isBossProjectile) return;

        if (GameFlowManager.Instance != null && !GameFlowManager.Instance.isPlaying)
            return;

        if (allowRealtimeSync && Spawner.Instance != null)
        {
            appliedMultiplier = Spawner.Instance.CurrentEnemySpeedMultiplier;
        }

        transform.position += Vector3.left * (EffectiveMoveSpeed * Time.deltaTime);

        if (!hasDealtDamage && transform.position.x <= passPlayerX)
        {
            hasDealtDamage = true;
            if (PlayerHealth.Instance != null)
            {
                PlayerHealth.Instance.TakeDamage(damageToPlayer);
            }
        }

        if (transform.position.x <= destroyX)
        {
            Destroy(gameObject);
        }
    }
}