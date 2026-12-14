using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using TMPro;
using FMODUnity;

public enum HitJudgmentType
{
    None,
    Perfect,
    Good,
    Miss
}

public class HitZone : MonoBehaviour
{
    public static HitZone ActiveAirZone { get; private set; }
    public static HitZone ActiveGroundZone { get; private set; }

    [Header("Phím điều khiển riêng của vùng này")]
    public KeyCode hitKey = KeyCode.None;

    [Header("Khoảng cách phán đoán (Hit Windows - Khớp Tutorial)")]
    [Tooltip("Vùng Vàng ở tâm HitZone: đánh chuẩn nhịp, điểm tối đa & tăng Combo")]
    public float perfectRange = 0.85f;

    [FormerlySerializedAs("greatRange")]
    [Tooltip("Vùng Xanh quanh vùng Vàng: đánh lệch nhịp nhẹ, giảm điểm")]
    public float goodRange = 1.75f;

    [Tooltip("Vùng Đỏ ngoài cùng: bấm quá sớm khi quái chưa tới tâm sẽ tính MISS")]
    public float missRange = 2.55f;

    [Tooltip("Dung sai theo trục Y để nhận diện quái cùng làn (Air / Ground)")]
    public float laneToleranceY = 1.4f;

    [Header("Điểm số & Phạt khi bấm hụt")]
    public int perfectScore = 100;
    public int goodScore = 50;
    [Tooltip("Bật nếu muốn bấm quá sớm ở vùng Đỏ cũng bị trừ 1 máu (mặc định chỉ reset Combo & hiện MISS)")]
    public bool damageOnEarlyMiss = false;

    [Header("Giao diện chữ nổi PERFECT / GOOD / MISS")]
    [Tooltip("Kéo TMP_FontAsset muốn dùng cho chữ PERFECT / GOOD / MISS. Để trống sẽ tự tìm font TMP trong scene.")]
    public TMP_FontAsset judgementFont;
    [Tooltip("Nếu bạn dùng UI TextMeshProUGUI thay vì World TextMeshPro, kéo font vào đây hoặc để trống để tự dò")]
    public TMP_FontAsset judgementUiFont;
    public float judgementFontSize = 3.2f;
    public Vector3 popupOffset = new Vector3(0f, 0.9f, 0f);

    [Header("FMOD Âm thanh")]
    public EventReference hitSfxEvent;
    public EventReference missSfxEvent;
    [Range(0f, 1f)] public float localHitMultiplier = 1.0f;

    [Header("Tham chiếu UI & Nhân vật")]
    public GameObject hitPopupPrefab;
    public ScoreManager scoreManager;
    public MonoBehaviour playerAction;

    private bool isAirLane;
    private PlayerAction resolvedPlayerAction;

    private SpriteRenderer zoneSpriteRenderer;
    private Vector3 initialZoneScale;
    private Color initialZoneColor = Color.white;
    private Coroutine pulseCoroutine;

    private static HitZone fallbackPopupOwner;

    // Giữ tương thích ngược nếu script khác gọi greatRange
    public float greatRange
    {
        get => goodRange;
        set => goodRange = value;
    }

    public bool IsAirLane => isAirLane;

    void Awake()
    {
        isAirLane = gameObject.name.ToLower().Contains("air");
        if (isAirLane)
            ActiveAirZone = this;
        else
            ActiveGroundZone = this;

        if (fallbackPopupOwner == null)
            fallbackPopupOwner = this;

        AutoResolveJudgementFont();
    }

    void OnDestroy()
    {
        if (ActiveAirZone == this) ActiveAirZone = null;
        if (ActiveGroundZone == this) ActiveGroundZone = null;
        if (fallbackPopupOwner == this) fallbackPopupOwner = null;
    }

    void Start()
    {
        isAirLane = gameObject.name.ToLower().Contains("air");

        if (hitKey == KeyCode.None)
        {
            hitKey = isAirLane ? KeyCode.F : KeyCode.J;
        }

        if (scoreManager == null)
        {
            scoreManager = ScoreManager.Instance != null
                ? ScoreManager.Instance
                : FindFirstObjectByType<ScoreManager>();
        }

        ResolvePlayerAction();
        AutoResolveJudgementFont();

        zoneSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        initialZoneScale = transform.localScale;
        if (zoneSpriteRenderer != null)
        {
            initialZoneColor = zoneSpriteRenderer.color;
        }
    }

    private void AutoResolveJudgementFont()
    {
        if (judgementFont == null)
        {
            if (hitPopupPrefab != null)
            {
                TextMeshPro prefabTmp = hitPopupPrefab.GetComponentInChildren<TextMeshPro>(true);
                if (prefabTmp != null && prefabTmp.font != null)
                {
                    judgementFont = prefabTmp.font;
                }
            }
        }

        if (judgementFont == null)
        {
            TextMeshPro anyWorldTmp = FindFirstObjectByType<TextMeshPro>(FindObjectsInactive.Include);
            if (anyWorldTmp != null && anyWorldTmp.font != null)
            {
                judgementFont = anyWorldTmp.font;
            }
        }

        if (judgementFont == null)
        {
            TextMeshProUGUI anyUiTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (anyUiTmp != null && anyUiTmp.font != null)
            {
                judgementFont = anyUiTmp.font;
            }
        }

        if (judgementUiFont == null)
        {
            judgementUiFont = judgementFont;
        }
    }

    private void ResolvePlayerAction()
    {
        if (playerAction is PlayerAction validPa)
        {
            resolvedPlayerAction = validPa;
            return;
        }

        resolvedPlayerAction = FindFirstObjectByType<PlayerAction>(FindObjectsInactive.Include);
        if (resolvedPlayerAction != null)
        {
            playerAction = resolvedPlayerAction;
        }
    }

    void Update()
    {
        if (GameFlowManager.Instance != null && !GameFlowManager.Instance.isPlaying)
            return;

        if (Input.GetKeyDown(hitKey) || MobileTouchInput.GetLaneDown(isAirLane))
        {
            CheckHit();
        }
    }

    private void CheckHit()
    {
        if (resolvedPlayerAction == null)
        {
            ResolvePlayerAction();
        }

        if (resolvedPlayerAction != null)
        {
            if (isAirLane)
                resolvedPlayerAction.AttackAir();
            else
                resolvedPlayerAction.AttackGround();
        }

        EnemyMovement[] enemies = FindObjectsByType<EnemyMovement>(FindObjectsSortMode.None);
        EnemyMovement closestEnemy = null;
        float closestDistX = float.MaxValue;
        float searchLimit = Mathf.Max(goodRange, missRange);

        foreach (EnemyMovement enemy in enemies)
        {
            if (enemy == null || enemy.HasMissedHitZone) continue;
            if (enemy.GetComponent<BossProjectile>() != null) continue;

            float distY = Mathf.Abs(enemy.transform.position.y - transform.position.y);
            if (distY > laneToleranceY) continue;

            float distX = Mathf.Abs(enemy.transform.position.x - transform.position.x);
            if (distX <= searchLimit && distX < closestDistX)
            {
                closestDistX = distX;
                closestEnemy = enemy;
            }
        }

        if (closestEnemy != null)
        {
            // 1. Vùng Vàng: PERFECT
            if (closestDistX <= perfectRange)
            {
                HandleSuccessfulHit(closestEnemy, HitJudgmentType.Perfect);
            }
            // 2. Vùng Xanh: GOOD
            else if (closestDistX <= goodRange)
            {
                HandleSuccessfulHit(closestEnemy, HitJudgmentType.Good);
            }
            // 3. Vùng Đỏ: MISS (Bấm quá sớm khi quái chưa vào tâm)
            else
            {
                HandleEarlyMiss(closestEnemy);
            }
        }
        else
        {
            // Không có quái trong tầm: chỉ tạo hiệu ứng gõ nhịp nhẹ
            Color tapColor = isAirLane ? new Color(0.35f, 0.9f, 1f, 1f) : new Color(1f, 0.85f, 0.35f, 1f);
            TriggerZoneVisualPulse(tapColor, 1.15f);
        }
    }

    private void HandleSuccessfulHit(EnemyMovement targetEnemy, HitJudgmentType judgment)
    {
        bool isPerfect = judgment == HitJudgmentType.Perfect;
        int points = isPerfect ? perfectScore : goodScore;
        string label = isPerfect ? "PERFECT!" : "GOOD";
        Color feedbackColor = isPerfect
            ? new Color(1f, 0.85f, 0.1f, 1f)   // Vàng
            : new Color(0.2f, 0.95f, 0.45f, 1f); // Xanh lá

        TriggerZoneVisualPulse(feedbackColor, isPerfect ? 1.35f : 1.24f);
        SpawnFloatingJudgement(transform.position + popupOffset, label, feedbackColor);

        if (!hitSfxEvent.IsNull)
        {
            float baseVol = GameFlowManager.Instance != null
                ? GameFlowManager.Instance.EffectiveHitSfxVolume
                : 0.35f;
            GameFlowManager.PlayFmodOneShot(hitSfxEvent, baseVol * localHitMultiplier);
        }

        if (scoreManager == null) scoreManager = ScoreManager.Instance;
        if (scoreManager != null)
        {
            scoreManager.RegisterHit(judgment, points);
        }

        if (PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.NotifySuccessfulHit();
        }

        Destroy(targetEnemy.gameObject);

        if (Spawner.Instance != null)
        {
            Spawner.Instance.RegisterEnemyKill();
        }
    }

    private void HandleEarlyMiss(EnemyMovement targetEnemy)
    {
        Color missColor = new Color(1f, 0.25f, 0.25f, 1f); // Đỏ
        TriggerZoneVisualPulse(missColor, 1.15f);
        SpawnFloatingJudgement(transform.position + popupOffset, "MISS", missColor);

        if (!missSfxEvent.IsNull)
        {
            float baseVol = GameFlowManager.Instance != null
                ? GameFlowManager.Instance.EffectiveHitSfxVolume
                : 0.35f;
            GameFlowManager.PlayFmodOneShot(missSfxEvent, baseVol * localHitMultiplier);
        }

        if (scoreManager == null) scoreManager = ScoreManager.Instance;
        if (scoreManager != null)
        {
            scoreManager.RegisterMiss();
        }

        if (damageOnEarlyMiss && PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.TakeDamage(1);
        }
    }

    /// <summary>
    /// Được EnemyMovement gọi ngay khi quái lọt qua khỏi vùng HitZone mà chưa bị đánh trúng
    /// </summary>
    public void NotifyEnemyMissed(Vector3 enemyWorldPos)
    {
        Color missColor = new Color(1f, 0.22f, 0.22f, 1f);
        TriggerZoneVisualPulse(missColor, 1.12f);
        SpawnFloatingJudgement(transform.position + popupOffset, "MISS", missColor);

        if (scoreManager == null) scoreManager = ScoreManager.Instance;
        if (scoreManager != null)
        {
            scoreManager.RegisterMiss();
        }
    }

    public static HitZone GetClosestZoneForY(float worldY)
    {
        if (ActiveAirZone != null && ActiveGroundZone != null)
        {
            float distAir = Mathf.Abs(worldY - ActiveAirZone.transform.position.y);
            float distGround = Mathf.Abs(worldY - ActiveGroundZone.transform.position.y);
            return distAir <= distGround ? ActiveAirZone : ActiveGroundZone;
        }

        if (ActiveGroundZone != null) return ActiveGroundZone;
        if (ActiveAirZone != null) return ActiveAirZone;

        HitZone[] zones = FindObjectsByType<HitZone>(FindObjectsSortMode.None);
        HitZone best = null;
        float minDist = float.MaxValue;
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null) continue;
            float d = Mathf.Abs(worldY - zones[i].transform.position.y);
            if (d < minDist)
            {
                minDist = d;
                best = zones[i];
            }
        }
        return best;
    }

    private void TriggerZoneVisualPulse(Color flashColor, float peakScaleMult)
    {
        if (pulseCoroutine != null)
        {
            StopCoroutine(pulseCoroutine);
        }
        pulseCoroutine = StartCoroutine(ZonePulseRoutine(flashColor, peakScaleMult));
    }

    private IEnumerator ZonePulseRoutine(Color flashColor, float peakScaleMult)
    {
        float duration = 0.16f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float wave = Mathf.Sin(t * Mathf.PI);

            transform.localScale = initialZoneScale * Mathf.Lerp(1f, peakScaleMult, wave);
            if (zoneSpriteRenderer != null)
            {
                zoneSpriteRenderer.color = Color.Lerp(initialZoneColor, flashColor, wave);
            }
            yield return null;
        }

        transform.localScale = initialZoneScale;
        if (zoneSpriteRenderer != null)
        {
            zoneSpriteRenderer.color = initialZoneColor;
        }
        pulseCoroutine = null;
    }

    public static void SpawnFloatingJudgement(Vector3 worldPos, string label, Color color)
    {
        HitZone owner = fallbackPopupOwner != null
            ? fallbackPopupOwner
            : FindFirstObjectByType<HitZone>();

        if (owner != null)
        {
            owner.AutoResolveJudgementFont();
        }

        GameObject popupObj = null;

        if (owner != null && owner.hitPopupPrefab != null)
        {
            popupObj = Instantiate(owner.hitPopupPrefab, worldPos, Quaternion.identity);
        }
        else
        {
            popupObj = new GameObject($"JudgementPopup_{label}");
            popupObj.transform.position = worldPos;

            TextMeshPro tmp = popupObj.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = owner != null ? owner.judgementFontSize : 3.2f;
            if (owner != null && owner.judgementFont != null)
            {
                tmp.font = owner.judgementFont;
            }
            tmp.sortingOrder = 50;
        }

        // Áp dụng font cho cả World TextMeshPro lẫn UI TextMeshProUGUI (kể cả khi dùng hitPopupPrefab)
        if (owner != null)
        {
            if (owner.judgementFont != null)
            {
                TextMeshPro[] worldTmps = popupObj.GetComponentsInChildren<TextMeshPro>(true);
                for (int i = 0; i < worldTmps.Length; i++)
                {
                    if (worldTmps[i] != null)
                    {
                        worldTmps[i].font = owner.judgementFont;
                        if (owner.hitPopupPrefab == null)
                            worldTmps[i].fontSize = owner.judgementFontSize;
                    }
                }
            }

            TMP_FontAsset uiFontToUse = owner.judgementUiFont != null ? owner.judgementUiFont : owner.judgementFont;
            if (uiFontToUse != null)
            {
                TextMeshProUGUI[] uiTmps = popupObj.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < uiTmps.Length; i++)
                {
                    if (uiTmps[i] != null)
                    {
                        uiTmps[i].font = uiFontToUse;
                        if (owner.hitPopupPrefab == null)
                            uiTmps[i].fontSize = owner.judgementFontSize;
                    }
                }
            }
        }

        HitPopup popup = popupObj.GetComponent<HitPopup>();
        if (popup == null)
        {
            popup = popupObj.AddComponent<HitPopup>();
        }

        popup.Setup(label, color);
    }
}
