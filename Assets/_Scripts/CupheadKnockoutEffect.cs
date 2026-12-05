using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class CupheadKnockoutEffect : MonoBehaviour
{
    public static CupheadKnockoutEffect Instance { get; private set; }

    [Header("Tự động kích hoạt khi hạ Boss / Chiến thắng")]
    public bool autoTriggerOnBossDefeat = true;
    [Tooltip("Kéo WinPanel từ Canvas vào đây nếu có màn hình Win tổng (tự tìm theo tên WinPanel nếu để trống)")]
    public GameObject winPanel;
    public bool interceptWinPanel = true;

    [Header("Trình tự: A KNOCKOUT! xong -> Kích hoạt VFX nổ của Boss")]
    [Tooltip("Thời gian hiển thị chữ A KNOCKOUT! trước khi kích hoạt VFX nổ riêng của Boss (giây)")]
    [Range(0.6f, 3.0f)] public float knockoutDurationBeforeExplosion = 1.45f;
    [Tooltip("Thời gian chờ sau khi Boss nổ rồi mới mở WinPanel (nếu là Boss cuối)")]
    public float postExplosionDelayBeforeWinPanel = 0.9f;
    [Tooltip("Xóa ngay toàn bộ đạn của Boss đang bay khi vừa Knockout")]
    public bool clearBossProjectilesOnKnockout = true;

    [Header("Nội dung & Bố cục chữ A KNOCKOUT!")]
    public string bannerText = "A KNOCKOUT!";
    public float bannerTiltAngle = 13.5f;
    public Color textFillColor = new Color(0.98f, 0.97f, 0.94f, 1f);
    public Color textOutlineColor = new Color(0.10f, 0.08f, 0.07f, 1f);
    public Color outerGlowColor = new Color(1f, 0.98f, 0.90f, 0.38f);
    public TMP_FontAsset customFont;

    [Header("Hitstop & Rung Camera")]
    public bool enableHitstop = true;
    [Range(0.02f, 0.5f)] public float hitstopTimeScale = 0.08f;
    public float hitstopDuration = 0.28f;
    public float knockoutShakeIntensity = 0.20f;
    [Range(0f, 0.8f)] public float whiteFlashAlpha = 0.40f;

    [Header("Âm thanh FMOD lúc hô KNOCKOUT (Tùy chọn)")]
    public EventReference knockoutBellSfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    private readonly HashSet<int> handledBossIds = new HashSet<int>();
    private readonly List<BossController> trackedBosses = new List<BossController>();

    private Canvas targetCanvas;
    private GameObject overlayRoot;
    private Image whiteFlashImage;
    private RectTransform bannerGroupRect;
    private CanvasGroup bannerCanvasGroup;

    private bool isSequenceRunning = false;
    private bool isSceneShuttingDown = false;
    private bool hasTriggeredForWinPanel = false;
    private bool modifiedTimeScale = false;
    private float bossScanTimer = 0f;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ResolveReferences();
        BuildKnockoutOverlay();
        if (overlayRoot != null) overlayRoot.SetActive(false);
    }

    /// <summary>
    /// Gọi hàm này trong BossController khi Boss hết máu:
    /// Giữ nguyên Boss trên màn hình, chạy xong A KNOCKOUT! rồi mới gọi onTriggerBossExplosionVfx.
    /// </summary>
    public static bool HoldBossForKnockout(BossController boss, Action onTriggerBossExplosionVfx)
    {
        if (Instance == null || boss == null) return false;
        return Instance.InternalHoldBossForKnockout(boss, onTriggerBossExplosionVfx);
    }

    private bool InternalHoldBossForKnockout(BossController boss, Action onTriggerBossExplosionVfx)
    {
        int id = boss.GetInstanceID();
        if (handledBossIds.Contains(id)) return true;

        handledBossIds.Add(id);
        trackedBosses.Remove(boss);

        // Ngừng di chuyển, ngừng bắn & tắt va chạm của Boss trong lúc đang chạy chữ A KNOCKOUT!
        foreach (Collider2D col in boss.GetComponentsInChildren<Collider2D>(true))
        {
            col.enabled = false;
        }
        foreach (MonoBehaviour mb in boss.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb != null && !(mb is CharacterShadow))
            {
                mb.enabled = false;
            }
        }
        foreach (Animator anim in boss.GetComponentsInChildren<Animator>(true))
        {
            anim.speed = 0f;
        }

        if (clearBossProjectilesOnKnockout)
        {
            ClearActiveBossProjectiles();
        }

        PlayKnockoutSound();
        StartCoroutine(KnockoutFirstThenBossVfxCoroutine(boss.gameObject, onTriggerBossExplosionVfx, false));
        return true;
    }

    private void ResolveReferences()
    {
        targetCanvas = ResolveMainHudCanvas();

        if (winPanel == null && targetCanvas != null)
        {
            Transform found = FindChildCaseInsensitive(targetCanvas.transform, "WinPanel");
            if (found != null) winPanel = found.gameObject;
        }

        if (customFont == null && targetCanvas != null)
        {
            TextMeshProUGUI existingTmp = targetCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existingTmp != null) customFont = existingTmp.font;
        }
    }

    private Canvas ResolveMainHudCanvas()
    {
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Canvas bestCanvas = null;
        int bestScore = int.MinValue;

        foreach (Canvas c in allCanvases)
        {
            if (c == null || !c.isRootCanvas) continue;
            if (c.gameObject.name == "CupheadFilmOverlayCanvas") continue;

            int score = 0;
            if (IsChildOfNamedObject(c.transform, "BG")) score -= 100;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) score += 20;
            if (FindChildCaseInsensitive(c.transform, "ScoreText") != null) score += 30;
            if (FindChildCaseInsensitive(c.transform, "GameOverPanel") != null) score += 25;
            if (c.gameObject.name == "Canvas") score += 15;

            if (score > bestScore)
            {
                bestScore = score;
                bestCanvas = c;
            }
        }

        return bestCanvas;
    }

    private bool IsChildOfNamedObject(Transform target, string ancestorName)
    {
        Transform current = target.parent;
        while (current != null)
        {
            if (string.Equals(current.name, ancestorName, StringComparison.OrdinalIgnoreCase))
                return true;
            current = current.parent;
        }
        return false;
    }

    private Transform FindChildCaseInsensitive(Transform parent, string targetName)
    {
        if (parent == null) return null;
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child != parent && string.Equals(child.name, targetName, StringComparison.OrdinalIgnoreCase))
                return child;
        }
        return null;
    }

    void Update()
    {
        if (isSceneShuttingDown || !autoTriggerOnBossDefeat) return;

        bossScanTimer -= Time.unscaledDeltaTime;
        if (bossScanTimer <= 0f)
        {
            bossScanTimer = 0.08f;
            ScanActiveBosses();
        }

        for (int i = trackedBosses.Count - 1; i >= 0; i--)
        {
            BossController boss = trackedBosses[i];
            if (boss == null)
            {
                trackedBosses.RemoveAt(i);
                continue;
            }

            int id = boss.GetInstanceID();
            if (handledBossIds.Contains(id))
            {
                trackedBosses.RemoveAt(i);
                continue;
            }

            if (IsBossHpDepleted(boss))
            {
                InternalHoldBossForKnockout(boss, () =>
                {
                    if (boss != null) Destroy(boss.gameObject);
                });
            }
        }
    }

    void LateUpdate()
    {
        if (!interceptWinPanel || winPanel == null) return;

        if (winPanel.activeSelf && !hasTriggeredForWinPanel && !isSequenceRunning)
        {
            hasTriggeredForWinPanel = true;
            winPanel.SetActive(false);
            PlayKnockoutSound();
            StartCoroutine(KnockoutFirstThenBossVfxCoroutine(null, null, true));
        }
        else if (!winPanel.activeSelf && !isSequenceRunning)
        {
            hasTriggeredForWinPanel = false;
        }
    }

    private void ScanActiveBosses()
    {
        BossController[] active = FindObjectsByType<BossController>(FindObjectsSortMode.None);
        for (int i = 0; i < active.Length; i++)
        {
            BossController boss = active[i];
            if (boss == null || !boss.gameObject.activeInHierarchy) continue;

            int id = boss.GetInstanceID();
            if (handledBossIds.Contains(id)) continue;

            if (!trackedBosses.Contains(boss) && !IsBossHpDepleted(boss))
            {
                trackedBosses.Add(boss);
            }
        }
    }

    private void ClearActiveBossProjectiles()
    {
        BossProjectile[] projectiles = FindObjectsByType<BossProjectile>(FindObjectsSortMode.None);
        for (int i = 0; i < projectiles.Length; i++)
        {
            if (projectiles[i] != null)
                Destroy(projectiles[i].gameObject);
        }
    }

    private bool IsBossHpDepleted(BossController boss)
    {
        if (boss == null) return true;

        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type t = boss.GetType();

        string[] boolDeadNames = { "isDead", "isDefeated", "dead" };
        for (int i = 0; i < boolDeadNames.Length; i++)
        {
            FieldInfo f = t.GetField(boolDeadNames[i], flags);
            if (f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(boss))
                return true;
        }

        string[] hpFieldNames = { "currentHealth", "currentHP", "hp", "health" };
        for (int i = 0; i < hpFieldNames.Length; i++)
        {
            FieldInfo f = t.GetField(hpFieldNames[i], flags);
            if (f != null)
            {
                if (f.FieldType == typeof(int) && (int)f.GetValue(boss) <= 0) return true;
                if (f.FieldType == typeof(float) && (float)f.GetValue(boss) <= 0f) return true;
            }
        }

        return false;
    }

    [ContextMenu("Chạy thử A KNOCKOUT! ngay")]
    public void PreviewKnockoutInPlayMode()
    {
        if (isSequenceRunning) return;
        if (overlayRoot == null)
        {
            ResolveReferences();
            BuildKnockoutOverlay();
        }
        PlayKnockoutSound();
        StartCoroutine(KnockoutFirstThenBossVfxCoroutine(null, null, false));
    }

    private void PlayKnockoutSound()
    {
        if (knockoutBellSfx.IsNull) return;

        float userSfx = PlayerPrefs.GetFloat(CupheadSettingsUI.SFX_PREF_KEY, 1f);
        if (userSfx <= 0.001f) return;

        EventInstance inst = RuntimeManager.CreateInstance(knockoutBellSfx);
        if (inst.isValid())
        {
            inst.setVolume(sfxVolume * userSfx);
            inst.start();
            inst.release();
        }
    }

    private IEnumerator KnockoutFirstThenBossVfxCoroutine(
        GameObject heldBossObj,
        Action onTriggerBossExplosionVfx,
        bool reopenWinPanelAfter)
    {
        isSequenceRunning = true;

        if (overlayRoot != null)
        {
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();
        }

        // ============================================================
        // BƯỚC 1: HIỆN CHỮ "A KNOCKOUT!" TRƯỚC (Boss đứng rung choáng, chưa nổ)
        // ============================================================
        if (enableHitstop && Time.timeScale > 0.25f)
        {
            Time.timeScale = hitstopTimeScale;
            modifiedTimeScale = true;
        }

        if (whiteFlashImage != null)
        {
            Color fc = whiteFlashImage.color;
            fc.a = whiteFlashAlpha;
            whiteFlashImage.color = fc;
        }

        Vector3 bossBasePos = heldBossObj != null ? heldBossObj.transform.position : Vector3.zero;
        SpriteRenderer[] bossRenderers = heldBossObj != null
            ? heldBossObj.GetComponentsInChildren<SpriteRenderer>(true)
            : Array.Empty<SpriteRenderer>();

        Color[] originalBossColors = new Color[bossRenderers.Length];
        for (int i = 0; i < bossRenderers.Length; i++)
        {
            originalBossColors[i] = bossRenderers[i] != null ? bossRenderers[i].color : Color.white;
        }

        Camera mainCam = Camera.main;
        Vector3 originalCamPos = mainCam != null ? mainCam.transform.position : Vector3.zero;

        float duration = Mathf.Max(0.6f, knockoutDurationBeforeExplosion);
        float elapsed = 0f;
        float slamDuration = 0.20f;
        float bounceDuration = 0.16f;
        float fadeOutStart = Mathf.Max(0.45f, duration - 0.28f);

        while (elapsed < duration)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            // Trả tốc độ game về 1.0 trước khi Boss phát nổ để VFX nổ riêng của Boss chạy đúng tốc độ chuẩn
            if (modifiedTimeScale && elapsed >= hitstopDuration)
            {
                if (Time.timeScale > 0f) Time.timeScale = 1f;
                modifiedTimeScale = false;
            }

            if (whiteFlashImage != null && whiteFlashImage.color.a > 0.001f)
            {
                Color fc = whiteFlashImage.color;
                fc.a = Mathf.MoveTowards(fc.a, 0f, dt * 2.5f);
                whiteFlashImage.color = fc;
            }

            // Rung nhẹ camera ở 0.3s đầu khi chữ đập xuống
            if (mainCam != null && Time.timeScale > 0f)
            {
                if (elapsed < 0.30f)
                {
                    float damper = 1f - (elapsed / 0.30f);
                    Vector2 camOffset = UnityEngine.Random.insideUnitCircle * (knockoutShakeIntensity * damper);
                    mainCam.transform.position = new Vector3(originalCamPos.x + camOffset.x, originalCamPos.y + camOffset.y, originalCamPos.z);
                }
                else
                {
                    mainCam.transform.position = originalCamPos;
                }
            }

            // Boss đứng nguyên tại chỗ, rung bần bật và nháy sáng báo hiệu sắp nổ
            if (heldBossObj != null)
            {
                float stunShake = Mathf.Lerp(0.05f, 0.16f, elapsed / duration);
                float sx = Mathf.Sin(elapsed * 78f) * stunShake;
                float sy = Mathf.Cos(elapsed * 64f) * (stunShake * 0.35f);
                heldBossObj.transform.position = bossBasePos + new Vector3(sx, sy, 0f);

                float flashPulse = (Mathf.Sin(elapsed * 30f) + 1f) * 0.5f;
                for (int i = 0; i < bossRenderers.Length; i++)
                {
                    if (bossRenderers[i] == null) continue;
                    if (bossRenderers[i].gameObject.name.ToLower().Contains("shadow")) continue;
                    bossRenderers[i].color = Color.Lerp(
                        originalBossColors[i],
                        new Color(1f, 0.72f, 0.65f, originalBossColors[i].a),
                        flashPulse * 0.6f
                    );
                }
            }

            // Chuyển động chữ "A KNOCKOUT!" kiểu Rubber Hose
            if (bannerGroupRect != null && bannerCanvasGroup != null)
            {
                if (elapsed <= slamDuration)
                {
                    float t = elapsed / slamDuration;
                    float ease = 1f - Mathf.Pow(1f - t, 3f);
                    float scale = Mathf.Lerp(2.45f, 0.90f, ease);
                    bannerGroupRect.localScale = new Vector3(scale * 1.06f, scale * 0.93f, 1f);
                    bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle + Mathf.Lerp(-5f, 2f, ease));
                    bannerCanvasGroup.alpha = Mathf.Clamp01(t * 3f);
                }
                else if (elapsed <= slamDuration + bounceDuration)
                {
                    float t = (elapsed - slamDuration) / bounceDuration;
                    float stretch = Mathf.Sin(t * Mathf.PI) * 0.09f;
                    bannerGroupRect.localScale = new Vector3(1f - stretch * 0.4f, 1f + stretch, 1f);
                    bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle + Mathf.Lerp(2f, 0f, t));
                    bannerCanvasGroup.alpha = 1f;
                }
                else
                {
                    float wobble = Mathf.Sin(elapsed * 20f) * 0.9f;
                    float pulse = 1f + Mathf.Sin(elapsed * 10f) * 0.018f;
                    bannerGroupRect.localScale = new Vector3(pulse, pulse, 1f);
                    bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle + wobble);

                    if (elapsed > fadeOutStart)
                    {
                        float fadeT = Mathf.Clamp01((elapsed - fadeOutStart) / (duration - fadeOutStart));
                        bannerCanvasGroup.alpha = 1f - fadeT;
                        bannerGroupRect.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, fadeT);
                    }
                    else
                    {
                        bannerCanvasGroup.alpha = 1f;
                    }
                }
            }

            yield return null;
        }

        if (modifiedTimeScale)
        {
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            modifiedTimeScale = false;
        }

        if (mainCam != null) mainCam.transform.position = originalCamPos;
        if (overlayRoot != null) overlayRoot.SetActive(false);

        // ============================================================
        // BƯỚC 2: CHỮ "A KNOCKOUT!" ĐÃ XONG -> KÍCH HOẠT VFX NỔ RIÊNG CỦA BOSS
        // ============================================================
        if (heldBossObj != null)
        {
            heldBossObj.transform.position = bossBasePos;
        }

        if (onTriggerBossExplosionVfx != null)
        {
            onTriggerBossExplosionVfx.Invoke();
        }
        else if (heldBossObj != null)
        {
            Destroy(heldBossObj);
        }

        // Nếu có WinPanel tổng, đợi VFX nổ riêng của Boss diễn xong rồi mới hiện bảng Win
        if (reopenWinPanelAfter && winPanel != null)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, postExplosionDelayBeforeWinPanel));
            winPanel.SetActive(true);
            winPanel.transform.SetAsLastSibling();
        }

        isSequenceRunning = false;
    }

    private void BuildKnockoutOverlay()
    {
        if (targetCanvas == null)
        {
            GameObject cObj = new GameObject("Canvas");
            targetCanvas = cObj.AddComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cObj.AddComponent<CanvasScaler>();
            cObj.AddComponent<GraphicRaycaster>();
        }

        Transform old = targetCanvas.transform.Find("CupheadKnockoutOverlay");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        overlayRoot = new GameObject("CupheadKnockoutOverlay");
        overlayRoot.transform.SetParent(targetCanvas.transform, false);
        RectTransform rootRect = overlayRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        whiteFlashImage = overlayRoot.AddComponent<Image>();
        whiteFlashImage.color = new Color(1f, 0.98f, 0.92f, 0f);
        whiteFlashImage.raycastTarget = false;

        GameObject groupObj = new GameObject("KnockoutBannerGroup");
        groupObj.transform.SetParent(overlayRoot.transform, false);
        bannerGroupRect = groupObj.AddComponent<RectTransform>();
        bannerGroupRect.anchorMin = new Vector2(0.5f, 0.5f);
        bannerGroupRect.anchorMax = new Vector2(0.5f, 0.5f);
        bannerGroupRect.sizeDelta = new Vector2(1820f, 440f);
        bannerGroupRect.anchoredPosition = new Vector2(0f, 15f);
        bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle);

        bannerCanvasGroup = groupObj.AddComponent<CanvasGroup>();
        bannerCanvasGroup.alpha = 0f;
        bannerCanvasGroup.blocksRaycasts = false;

        TextMeshProUGUI glowTmp = CreateBannerTmp("KnockoutGlowLayer", groupObj.transform, outerGlowColor, 1.025f);
        Outline glowOutline = glowTmp.gameObject.AddComponent<Outline>();
        glowOutline.effectColor = new Color(1f, 0.96f, 0.85f, 0.25f);
        glowOutline.effectDistance = new Vector2(10f, -10f);

        TextMeshProUGUI mainTmp = CreateBannerTmp("KnockoutMainText", groupObj.transform, textFillColor, 1f);
        Outline mainOutline = mainTmp.gameObject.AddComponent<Outline>();
        mainOutline.effectColor = textOutlineColor;
        mainOutline.effectDistance = new Vector2(6f, -6f);

        Shadow dropShadow = mainTmp.gameObject.AddComponent<Shadow>();
        dropShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
        dropShadow.effectDistance = new Vector2(12f, -14f);
    }

    private TextMeshProUGUI CreateBannerTmp(string objName, Transform parent, Color color, float scaleMultiplier)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one * scaleMultiplier;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (customFont != null) tmp.font = customFont;
        tmp.text = bannerText;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 110f;
        tmp.fontSizeMax = 240f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 3f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    void OnDisable()
    {
        isSceneShuttingDown = true;
    }

    void OnDestroy()
    {
        isSceneShuttingDown = true;
        if (modifiedTimeScale)
        {
            Time.timeScale = 1f;
            modifiedTimeScale = false;
        }
    }
}