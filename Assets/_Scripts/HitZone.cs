using System.Collections;
using UnityEngine;
using TMPro;
using FMODUnity;

public class HitZone : MonoBehaviour
{
    [Header("Phím điều khiển riêng của vùng này")]
    public KeyCode hitKey = KeyCode.None;

    [Header("Khoảng cách phán đoán (Hit Windows)")]
    public float perfectRange = 0.85f;
    public float greatRange = 1.75f;
    public float laneToleranceY = 1.4f;

    [Header("Giao diện chữ nổi PERFECT / GREAT / MISS")]
    public TMP_FontAsset judgementFont;
    public float judgementFontSize = 2.3f;

    [Header("FMOD Âm thanh đánh trúng")]
    public EventReference hitSfxEvent;
    [Range(0f, 1f)] public float localHitMultiplier = 1.0f;

    [Header("Tham chiếu UI & Nhân vật")]
    public GameObject hitPopupPrefab;
    public ScoreManager scoreManager;
    public MonoBehaviour playerAction;

    private static TMP_FontAsset sharedFont;
    private static float sharedFontSize = 2.3f;
    private bool isAirLane;
    private PlayerAction resolvedPlayerAction;

    private SpriteRenderer zoneSpriteRenderer;
    private Vector3 initialZoneScale;
    private Color initialZoneColor = Color.white;
    private Coroutine pulseCoroutine;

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

        zoneSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        initialZoneScale = transform.localScale;
        if (zoneSpriteRenderer != null)
        {
            initialZoneColor = zoneSpriteRenderer.color;
        }

        sharedFontSize = judgementFontSize;
        if (judgementFont != null)
        {
            sharedFont = judgementFont;
        }
        else if (sharedFont == null)
        {
            if (scoreManager != null && scoreManager.scoreText != null)
                sharedFont = scoreManager.scoreText.font;
            else
            {
                TextMeshProUGUI anyUiText = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                if (anyUiText != null) sharedFont = anyUiText.font;
            }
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

        // Nhận cả phím (F/J) lẫn chạm nửa màn hình trái (Air) / phải (Ground)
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

        // Gọi trực tiếp hàm đổi sprite & di chuyển vào HitZone trên PlayerAction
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

        foreach (EnemyMovement enemy in enemies)
        {
            if (enemy == null) continue;
            if (enemy.GetComponent<BossProjectile>() != null) continue;

            float distY = Mathf.Abs(enemy.transform.position.y - transform.position.y);
            if (distY > laneToleranceY) continue;

            float distX = Mathf.Abs(enemy.transform.position.x - transform.position.x);
            if (distX <= greatRange && distX < closestDistX)
            {
                closestDistX = distX;
                closestEnemy = enemy;
            }
        }

        if (closestEnemy != null)
        {
            bool isPerfect = closestDistX <= perfectRange;
            int points = isPerfect ? 100 : 50;
            string judgement = isPerfect ? "PERFECT!" : "GREAT!";
            Color popupColor = isPerfect ? new Color(1f, 0.85f, 0.1f, 1f) : new Color(0.2f, 0.95f, 0.6f, 1f);

            TriggerZoneVisualPulse(popupColor, 1.32f);

            if (!hitSfxEvent.IsNull)
            {
                float baseVol = GameFlowManager.Instance != null
                    ? GameFlowManager.Instance.EffectiveHitSfxVolume
                    : 0.35f;
                GameFlowManager.PlayFmodOneShot(hitSfxEvent, baseVol * localHitMultiplier);
            }

            if (scoreManager != null)
            {
                scoreManager.AddScore(points);
            }

            SpawnFloatingJudgement(transform.position + Vector3.up * 0.55f, judgement, popupColor);
            Destroy(closestEnemy.gameObject);

            if (Spawner.Instance != null)
            {
                Spawner.Instance.RegisterEnemyKill();
            }
        }
        else
        {
            // Hiệu ứng phản hồi khi chạm/bấm tại HitZone dù chưa trúng quái
            Color tapColor = isAirLane ? new Color(0.35f, 0.9f, 1f, 1f) : new Color(1f, 0.85f, 0.35f, 1f);
            TriggerZoneVisualPulse(tapColor, 1.18f);
        }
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
        if (sharedFont == null)
        {
            if (ScoreManager.Instance != null && ScoreManager.Instance.scoreText != null)
                sharedFont = ScoreManager.Instance.scoreText.font;
            else
            {
                TextMeshProUGUI anyUiText = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                if (anyUiText != null) sharedFont = anyUiText.font;
            }
        }

        GameObject popupObj = new GameObject("JudgementText");
        popupObj.transform.position = worldPos;

        TextMeshPro tmp = popupObj.AddComponent<TextMeshPro>();
        if (sharedFont != null) tmp.font = sharedFont;
        tmp.text = label;
        tmp.fontSize = sharedFontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.sortingOrder = 30;

        JudgementMover mover = popupObj.AddComponent<JudgementMover>();
        mover.StartFloat(tmp);
    }
}

public class JudgementMover : MonoBehaviour
{
    public void StartFloat(TextMeshPro tmp)
    {
        StartCoroutine(AnimateRoutine(tmp));
    }

    private IEnumerator AnimateRoutine(TextMeshPro tmp)
    {
        float duration = 0.5f;
        float elapsed = 0f;
        Color startColor = tmp.color;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            transform.position += Vector3.up * (1.0f * Time.deltaTime);
            tmp.color = new Color(startColor.r, startColor.g, startColor.b, 1f - t);
            yield return null;
        }

        Destroy(gameObject);
    }
}