using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class CupheadReadyIntro : MonoBehaviour
{
    public static CupheadReadyIntro Instance { get; private set; }

    [Header("Tự động chạy khi vào màn chơi")]
    public bool playOnStart = true;
    [Tooltip("Tạm giữ Spawner chưa thả quái cho đến khi chạy xong chữ Ready?")]
    public bool holdSpawnerDuringIntro = true;
    [Tooltip("Màn đen mở màn mượt ở 0.25s đầu tiên")]
    public bool fadeInFromBlack = true;

    [Header("Nội dung chữ mở màn (Giống Cuphead)")]
    public string readyText = "Ready?";
    [Range(0.5f, 7.0f)] public float readyDuration = 1.25f;
    [Tooltip("Bật thêm chữ hành động thứ 2 ngay sau Ready? (tắt nếu chỉ muốn hiện mỗi Ready?)")]
    public bool enableFollowUpText = true;
    public string followUpText = "WALLOP!";
    [Range(0.3f, 7.0f)] public float followUpDuration = 0.65f;

    [Header("Font & Hiệu ứng phát sáng kiểu phim 1930s")]
    [Tooltip("Kéo Font chữ viết tay/cổ điển vào đây (tự dùng font trên Canvas nếu để trống)")]
    public TMP_FontAsset customScriptFont;
    public bool useItalicSlant = true;
    public float bannerTiltAngle = 5.5f;
    public Color textCoreColor = new Color(0.99f, 0.98f, 0.95f, 1f);
    public Color innerGlowColor = new Color(1f, 1f, 1f, 0.48f);
    public Color outerHaloColor = new Color(1f, 0.97f, 0.88f, 0.26f);

    [Header("Âm thanh FMOD lúc vào trận (Tùy chọn)")]
    [Tooltip("Giọng hô mở màn / tiếng chuông lúc hiện Ready?")]
    public EventReference readyAnnouncerSfx;
    [Tooltip("Tiếng đập mạnh lúc hiện WALLOP! (tùy chọn)")]
    public EventReference wallopImpactSfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    private Canvas targetCanvas;
    private GameObject overlayRoot;
    private Image curtainFadeImage;
    private RectTransform bannerGroupRect;
    private CanvasGroup bannerCanvasGroup;
    private TextMeshProUGUI outerHaloTmp;
    private TextMeshProUGUI innerGlowTmp;
    private TextMeshProUGUI coreTextTmp;

    private bool isIntroPlaying = false;
    private float celJitterTimer = 0f;
    private Vector2 currentCelOffset = Vector2.zero;
    private float currentCelAngleOffset = 0f;

    public bool IsIntroPlaying => isIntroPlaying;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ResolveCanvasAndFont();
        BuildReadyOverlay();

        if (playOnStart)
        {
            PlayReadyIntro();
        }
        else if (overlayRoot != null)
        {
            overlayRoot.SetActive(false);
        }
    }

    [ContextMenu("Chạy thử hiệu ứng Ready? ngay")]
    public void PlayReadyIntro()
    {
        if (isIntroPlaying) return;

        if (overlayRoot == null)
        {
            ResolveCanvasAndFont();
            BuildReadyOverlay();
        }

        StartCoroutine(ReadySequenceCoroutine());
    }

    private void ResolveCanvasAndFont()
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

        targetCanvas = bestCanvas;

        if (customScriptFont == null && targetCanvas != null)
        {
            TextMeshProUGUI existingTmp = targetCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existingTmp != null) customScriptFont = existingTmp.font;
        }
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

    private void PlayFmodSfx(EventReference sfxRef)
    {
        if (sfxRef.IsNull) return;

        float userSfx = PlayerPrefs.GetFloat(CupheadSettingsUI.SFX_PREF_KEY, 1f);
        if (userSfx <= 0.001f) return;

        EventInstance inst = RuntimeManager.CreateInstance(sfxRef);
        if (inst.isValid())
        {
            inst.setVolume(sfxVolume * userSfx);
            inst.start();
            inst.release();
        }
    }

    private IEnumerator ReadySequenceCoroutine()
    {
        isIntroPlaying = true;

        Spawner levelSpawner = null;
        bool wasSpawnerEnabled = false;
        if (holdSpawnerDuringIntro)
        {
            levelSpawner = Spawner.Instance != null ? Spawner.Instance : FindFirstObjectByType<Spawner>();
            if (levelSpawner != null && levelSpawner.enabled)
            {
                wasSpawnerEnabled = true;
                levelSpawner.enabled = false;
            }
        }

        if (overlayRoot != null)
        {
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();
        }

        if (curtainFadeImage != null)
        {
            Color c = curtainFadeImage.color;
            c.a = fadeInFromBlack ? 1f : 0f;
            curtainFadeImage.color = c;
        }

        SetBannerDisplayText(readyText);
        PlayFmodSfx(readyAnnouncerSfx);

        float phase1Duration = Mathf.Max(0.45f, readyDuration);
        float elapsed = 0f;
        float popInTime = 0.22f;
        float exitTime = 0.16f;

        while (elapsed < phase1Duration)
        {
            if (Time.timeScale == 0f)
            {
                yield return null;
                continue;
            }

            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            UpdateHandDrawnCelJitter(dt);

            if (curtainFadeImage != null && curtainFadeImage.color.a > 0.001f)
            {
                Color cc = curtainFadeImage.color;
                cc.a = Mathf.MoveTowards(cc.a, 0f, dt * 3.6f);
                curtainFadeImage.color = cc;
            }

            if (bannerGroupRect != null && bannerCanvasGroup != null)
            {
                float scaleX = 1f;
                float scaleY = 1f;
                float alpha = 1f;

                if (elapsed <= popInTime)
                {
                    float t = elapsed / popInTime;
                    float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.14f;
                    float baseScale = Mathf.Lerp(0.45f, 1f, 1f - Mathf.Pow(1f - t, 3f)) * overshoot;
                    scaleX = baseScale * 1.03f;
                    scaleY = baseScale * 0.97f;
                    alpha = Mathf.Clamp01(t * 2.8f);
                }
                else if (elapsed >= phase1Duration - exitTime)
                {
                    float t = (elapsed - (phase1Duration - exitTime)) / exitTime;
                    float zoomOut = Mathf.Lerp(1f, 1.22f, t);
                    scaleX = zoomOut;
                    scaleY = zoomOut;
                    alpha = 1f - t;
                }
                else
                {
                    float breathe = 1f + Mathf.Sin(elapsed * 7.5f) * 0.018f;
                    scaleX = breathe;
                    scaleY = 1f - Mathf.Sin(elapsed * 7.5f) * 0.012f;
                    alpha = 1f;
                }

                bannerGroupRect.localScale = new Vector3(scaleX, scaleY, 1f);
                bannerGroupRect.anchoredPosition = new Vector2(0f, 10f) + currentCelOffset;
                bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle + currentCelAngleOffset);
                bannerCanvasGroup.alpha = alpha;
            }

            yield return null;
        }

        if (enableFollowUpText && !string.IsNullOrWhiteSpace(followUpText))
        {
            SetBannerDisplayText(followUpText);
            PlayFmodSfx(wallopImpactSfx);

            float phase2Duration = Mathf.Max(0.3f, followUpDuration);
            float p2Elapsed = 0f;
            float slamTime = 0.14f;
            float fadeTime = 0.18f;

            while (p2Elapsed < phase2Duration)
            {
                if (Time.timeScale == 0f)
                {
                    yield return null;
                    continue;
                }

                float dt = Time.unscaledDeltaTime;
                p2Elapsed += dt;
                UpdateHandDrawnCelJitter(dt);

                if (bannerGroupRect != null && bannerCanvasGroup != null)
                {
                    float scale = 1f;
                    float alpha = 1f;

                    if (p2Elapsed <= slamTime)
                    {
                        float t = p2Elapsed / slamTime;
                        scale = Mathf.Lerp(1.85f, 0.96f, 1f - Mathf.Pow(1f - t, 3f));
                        alpha = Mathf.Clamp01(t * 3.5f);
                    }
                    else if (p2Elapsed >= phase2Duration - fadeTime)
                    {
                        float t = (p2Elapsed - (phase2Duration - fadeTime)) / fadeTime;
                        scale = Mathf.Lerp(1f, 1.16f, t);
                        alpha = 1f - t;
                    }

                    bannerGroupRect.localScale = Vector3.one * scale;
                    bannerGroupRect.anchoredPosition = new Vector2(0f, 10f) + currentCelOffset * 1.3f;
                    bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle + 3f + currentCelAngleOffset);
                    bannerCanvasGroup.alpha = alpha;
                }

                yield return null;
            }
        }

        if (overlayRoot != null)
        {
            overlayRoot.SetActive(false);
        }

        if (wasSpawnerEnabled && levelSpawner != null)
        {
            levelSpawner.enabled = true;
        }

        isIntroPlaying = false;
    }

    private void UpdateHandDrawnCelJitter(float dt)
    {
        celJitterTimer += dt;
        if (celJitterTimer >= (1f / 24f))
        {
            celJitterTimer = 0f;
            currentCelOffset = new Vector2(
                UnityEngine.Random.Range(-2.2f, 2.2f),
                UnityEngine.Random.Range(-1.8f, 1.8f)
            );
            currentCelAngleOffset = UnityEngine.Random.Range(-0.45f, 0.45f);
        }
    }

    private void SetBannerDisplayText(string value)
    {
        if (outerHaloTmp != null) outerHaloTmp.text = value;
        if (innerGlowTmp != null) innerGlowTmp.text = value;
        if (coreTextTmp != null) coreTextTmp.text = value;
    }

    private void BuildReadyOverlay()
    {
        if (targetCanvas == null)
        {
            GameObject cObj = new GameObject("Canvas");
            targetCanvas = cObj.AddComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cObj.AddComponent<CanvasScaler>();
            cObj.AddComponent<GraphicRaycaster>();
        }

        Transform old = targetCanvas.transform.Find("CupheadReadyOverlay");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        overlayRoot = new GameObject("CupheadReadyOverlay");
        overlayRoot.transform.SetParent(targetCanvas.transform, false);
        RectTransform rootRect = overlayRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        curtainFadeImage = overlayRoot.AddComponent<Image>();
        curtainFadeImage.color = new Color(0f, 0f, 0f, 0f);
        curtainFadeImage.raycastTarget = false;

        GameObject groupObj = new GameObject("ReadyBannerGroup");
        groupObj.transform.SetParent(overlayRoot.transform, false);
        bannerGroupRect = groupObj.AddComponent<RectTransform>();
        bannerGroupRect.anchorMin = new Vector2(0.5f, 0.5f);
        bannerGroupRect.anchorMax = new Vector2(0.5f, 0.5f);
        bannerGroupRect.sizeDelta = new Vector2(1680f, 460f);
        bannerGroupRect.anchoredPosition = new Vector2(0f, 10f);
        bannerGroupRect.localRotation = Quaternion.Euler(0f, 0f, bannerTiltAngle);

        bannerCanvasGroup = groupObj.AddComponent<CanvasGroup>();
        bannerCanvasGroup.alpha = 0f;
        bannerCanvasGroup.blocksRaycasts = false;

        outerHaloTmp = CreateLayerTmp("ReadyOuterHalo", groupObj.transform, outerHaloColor, 1.045f);
        Outline outerOutline = outerHaloTmp.gameObject.AddComponent<Outline>();
        outerOutline.effectColor = new Color(1f, 0.98f, 0.90f, 0.22f);
        outerOutline.effectDistance = new Vector2(14f, -14f);

        innerGlowTmp = CreateLayerTmp("ReadyInnerGlow", groupObj.transform, innerGlowColor, 1.018f);
        Outline innerOutline = innerGlowTmp.gameObject.AddComponent<Outline>();
        innerOutline.effectColor = new Color(1f, 1f, 1f, 0.38f);
        innerOutline.effectDistance = new Vector2(7f, -7f);

        coreTextTmp = CreateLayerTmp("ReadyCoreText", groupObj.transform, textCoreColor, 1f);
        Outline coreEdge = coreTextTmp.gameObject.AddComponent<Outline>();
        coreEdge.effectColor = new Color(0.18f, 0.12f, 0.08f, 0.42f);
        coreEdge.effectDistance = new Vector2(3f, -3f);

        Shadow dropShadow = coreTextTmp.gameObject.AddComponent<Shadow>();
        dropShadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        dropShadow.effectDistance = new Vector2(8f, -10f);
    }

    private TextMeshProUGUI CreateLayerTmp(string objName, Transform parent, Color color, float scaleMult)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one * scaleMult;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (customScriptFont != null) tmp.font = customScriptFont;
        tmp.text = readyText;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 130f;
        tmp.fontSizeMax = 260f;
        tmp.fontStyle = useItalicSlant ? (FontStyles.Bold | FontStyles.Italic) : FontStyles.Bold;
        tmp.characterSpacing = 2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }
}