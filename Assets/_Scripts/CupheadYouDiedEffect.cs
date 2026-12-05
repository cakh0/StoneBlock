using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class CupheadYouDiedEffect : MonoBehaviour
{
    public static CupheadYouDiedEffect Instance { get; private set; }

    [Header("Tự động kích hoạt khi GameOverPanel bật")]
    [Tooltip("Kéo GameOverPanel từ Canvas vào đây (tự tìm theo tên GameOverPanel nếu để trống)")]
    public GameObject gameOverPanel;
    [Tooltip("Tự động chặn GameOverPanel trong lúc chiếu chữ YOU DIED!, sau đó mới hiện bảng điểm")]
    public bool interceptGameOverPanel = true;

    [Header("Nội dung & Kiểu chữ YOU DIED!")]
    public string bannerText = "YOU DIED!";
    public float bannerFontSize = 195f;
    public Color textFillColor = new Color(0.98f, 0.97f, 0.94f, 1f);
    public Color textOutlineColor = new Color(0.11f, 0.09f, 0.08f, 1f);
    public TMP_FontAsset customFont;

    [Header("Thời lượng & Độ tối nền")]
    [Tooltip("Tổng thời gian hiển thị YOU DIED! trước khi mở bảng GameOver")]
    public float totalBannerDuration = 2.25f;
    [Range(0f, 1f)] public float backdropDimAlpha = 0.62f;

    [Header("Hiệu ứng Linh hồn (Ghost) & Vòng khói bung ra")]
    public bool spawnGhostAndSmoke = true;
    [Tooltip("Để trống sẽ tự vẽ linh hồn hoạt hình cổ điển (hoặc kéo Sprite ghost riêng vào đây)")]
    public Sprite customGhostSprite;
    public float ghostFloatSpeed = 1.65f;
    public Vector2 ghostSize = new Vector2(1.45f, 1.45f);

    [Header("Âm thanh FMOD khi YOU DIED! (Tùy chọn)")]
    public EventReference youDiedAnnouncerSfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    private Canvas targetCanvas;
    private GameObject overlayRoot;
    private Image backdropImage;
    private RectTransform bannerRect;
    private TextMeshProUGUI bannerLabel;
    private CanvasGroup bannerCanvasGroup;

    private Transform playerTransform;
    private bool isSequenceRunning = false;
    private bool hasTriggeredForCurrentDeath = false;

    private static Sprite proceduralGhostSprite;
    private static Sprite proceduralSmokeSprite;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ResolveReferences();
        BuildYouDiedOverlay();
        if (overlayRoot != null) overlayRoot.SetActive(false);
    }

    private void ResolveReferences()
    {
        if (playerTransform == null)
        {
            GameObject pObj = GameObject.Find("Player");
            if (pObj != null) playerTransform = pObj.transform;
        }

        targetCanvas = ResolveMainHudCanvas();

        if (gameOverPanel == null && targetCanvas != null)
        {
            Transform found = FindChildCaseInsensitive(targetCanvas.transform, "GameOverPanel");
            if (found != null) gameOverPanel = found.gameObject;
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
            if (FindChildCaseInsensitive(c.transform, "GameOverPanel") != null) score += 40;
            if (FindChildCaseInsensitive(c.transform, "ScoreText") != null) score += 30;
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
            if (string.Equals(current.name, ancestorName, System.StringComparison.OrdinalIgnoreCase))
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
            if (child != parent && string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                return child;
        }
        return null;
    }

    void LateUpdate()
    {
        if (!interceptGameOverPanel || gameOverPanel == null) return;

        // Khi GameFlowManager bật GameOverPanel lúc Player chết, tạm ẩn bảng điểm để chiếu "YOU DIED!" trước
        if (gameOverPanel.activeSelf && !hasTriggeredForCurrentDeath && !isSequenceRunning)
        {
            hasTriggeredForCurrentDeath = true;
            gameOverPanel.SetActive(false);
            TriggerYouDied(playerTransform != null ? playerTransform.position : new Vector3(-4.5f, -1.5f, 0f));
        }
        else if (!gameOverPanel.activeSelf && !isSequenceRunning)
        {
            hasTriggeredForCurrentDeath = false;
        }
    }

    [ContextMenu("Chạy thử hiệu ứng YOU DIED ngay")]
    public void PreviewYouDiedInPlayMode()
    {
        Vector3 pos = playerTransform != null ? playerTransform.position : new Vector3(-4.5f, -1.5f, 0f);
        TriggerYouDied(pos);
    }

    public void TriggerYouDied(Vector3 deathWorldPosition)
    {
        if (isSequenceRunning) return;

        if (overlayRoot == null)
        {
            ResolveReferences();
            BuildYouDiedOverlay();
        }

        PlayYouDiedSound();
        StartCoroutine(YouDiedSequenceCoroutine(deathWorldPosition));
    }

    private void PlayYouDiedSound()
    {
        if (youDiedAnnouncerSfx.IsNull) return;

        float userSfx = PlayerPrefs.GetFloat(CupheadSettingsUI.SFX_PREF_KEY, 1f);
        if (userSfx <= 0.001f) return;

        EventInstance inst = RuntimeManager.CreateInstance(youDiedAnnouncerSfx);
        if (inst.isValid())
        {
            inst.setVolume(sfxVolume * userSfx);
            inst.start();
            inst.release();
        }
    }

    private IEnumerator YouDiedSequenceCoroutine(Vector3 deathWorldPos)
    {
        isSequenceRunning = true;

        if (overlayRoot != null)
        {
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();
        }

        // Sinh linh hồn bay lên + vòng khói cartoon tại vị trí nhân vật
        GameObject vfxGroup = null;
        SpriteRenderer ghostSr = null;
        List<SmokePuffNode> smokePuffs = new List<SmokePuffNode>();

        if (spawnGhostAndSmoke)
        {
            vfxGroup = new GameObject("CupheadDeathGhostAndSmoke");
            vfxGroup.transform.position = deathWorldPos + new Vector3(0f, 0.35f, 0f);

            // Tạo linh hồn nhỏ bay dần lên trời
            GameObject ghostObj = new GameObject("PlayerGhost");
            ghostObj.transform.SetParent(vfxGroup.transform, false);
            ghostObj.transform.localPosition = Vector3.zero;
            ghostObj.transform.localScale = new Vector3(ghostSize.x, ghostSize.y, 1f);

            ghostSr = ghostObj.AddComponent<SpriteRenderer>();
            ghostSr.sprite = customGhostSprite != null ? customGhostSprite : GetProceduralGhostSprite();
            ghostSr.sortingOrder = 40;
            ghostSr.color = new Color(1f, 1f, 1f, 0.92f);

            // Tạo vòng 14 cụm khói tròn bung nở xung quanh linh hồn
            Sprite smokeSpr = GetProceduralSmokeSprite();
            int puffCount = 14;
            for (int i = 0; i < puffCount; i++)
            {
                float angle = (i / (float)puffCount) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                GameObject puffObj = new GameObject($"SmokePuff_{i}");
                puffObj.transform.SetParent(vfxGroup.transform, false);
                puffObj.transform.localPosition = (Vector3)(dir * 0.45f);

                float baseScale = Random.Range(0.55f, 0.95f);
                puffObj.transform.localScale = Vector3.one * baseScale;

                SpriteRenderer puffSr = puffObj.AddComponent<SpriteRenderer>();
                puffSr.sprite = smokeSpr;
                puffSr.sortingOrder = 39;
                puffSr.color = new Color(0.95f, 0.94f, 0.90f, 0.85f);

                smokePuffs.Add(new SmokePuffNode
                {
                    transform = puffObj.transform,
                    renderer = puffSr,
                    direction = dir,
                    speed = Random.Range(0.75f, 1.35f),
                    startScale = baseScale
                });
            }
        }

        float elapsed = 0f;
        float slamDuration = 0.22f;
        float bounceDuration = 0.18f;
        float fadeOutStart = Mathf.Max(0.8f, totalBannerDuration - 0.35f);

        while (elapsed < totalBannerDuration)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            // 1. Nền tối dần nhanh lúc đầu
            if (backdropImage != null)
            {
                float dimT = Mathf.Clamp01(elapsed / 0.25f);
                float outT = elapsed > fadeOutStart ? Mathf.Clamp01((elapsed - fadeOutStart) / (totalBannerDuration - fadeOutStart)) : 0f;
                Color bgCol = backdropImage.color;
                bgCol.a = Mathf.Lerp(0f, backdropDimAlpha, dimT) * (1f - outT * 0.35f);
                backdropImage.color = bgCol;
            }

            // 2. Chữ "YOU DIED!" đập mạnh & nhún kiểu Rubber Hose
            if (bannerRect != null && bannerCanvasGroup != null)
            {
                if (elapsed <= slamDuration)
                {
                    float t = elapsed / slamDuration;
                    float ease = 1f - Mathf.Pow(1f - t, 3f);
                    float scale = Mathf.Lerp(2.35f, 0.90f, ease);
                    bannerRect.localScale = new Vector3(scale * 1.08f, scale * 0.92f, 1f);
                    bannerRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-4f, 1.5f, ease));
                    bannerCanvasGroup.alpha = Mathf.Clamp01(t * 2.5f);
                }
                else if (elapsed <= slamDuration + bounceDuration)
                {
                    float t = (elapsed - slamDuration) / bounceDuration;
                    float stretch = Mathf.Sin(t * Mathf.PI) * 0.08f;
                    bannerRect.localScale = new Vector3(1f - stretch * 0.5f, 1f + stretch, 1f);
                    bannerRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(1.5f, 0f, t));
                    bannerCanvasGroup.alpha = 1f;
                }
                else
                {
                    // Rung nhẹ kiểu vẽ tay 24fps
                    float wobbleAngle = Mathf.Sin(elapsed * 18f) * 0.85f;
                    float pulseScale = 1f + Mathf.Sin(elapsed * 9f) * 0.015f;
                    bannerRect.localScale = new Vector3(pulseScale, pulseScale, 1f);
                    bannerRect.localRotation = Quaternion.Euler(0f, 0f, wobbleAngle);

                    if (elapsed > fadeOutStart)
                    {
                        float fadeT = Mathf.Clamp01((elapsed - fadeOutStart) / (totalBannerDuration - fadeOutStart));
                        bannerCanvasGroup.alpha = 1f - fadeT;
                    }
                    else
                    {
                        bannerCanvasGroup.alpha = 1f;
                    }
                }
            }

            // 3. Linh hồn bay lên & vòng khói tan dần
            if (ghostSr != null)
            {
                ghostSr.transform.localPosition += Vector3.up * (ghostFloatSpeed * dt);
                float swayX = Mathf.Sin(elapsed * 5.2f) * 0.22f;
                Vector3 pos = ghostSr.transform.localPosition;
                pos.x = swayX;
                ghostSr.transform.localPosition = pos;

                float ghostFade = Mathf.Clamp01(1f - (elapsed / totalBannerDuration));
                Color gc = ghostSr.color;
                gc.a = 0.92f * ghostFade;
                ghostSr.color = gc;
            }

            for (int i = 0; i < smokePuffs.Count; i++)
            {
                SmokePuffNode node = smokePuffs[i];
                if (node.transform == null) continue;

                node.transform.localPosition += (Vector3)(node.direction * (node.speed * dt * 0.75f)) + Vector3.up * (0.45f * dt);
                float expand = 1f + elapsed * 0.45f;
                node.transform.localScale = Vector3.one * (node.startScale * expand);

                float smokeAlpha = Mathf.Clamp01(1f - (elapsed / (totalBannerDuration * 0.75f))) * 0.82f;
                Color sc = node.renderer.color;
                sc.a = smokeAlpha;
                node.renderer.color = sc;
            }

            yield return null;
        }

        if (vfxGroup != null) Destroy(vfxGroup);
        if (overlayRoot != null) overlayRoot.SetActive(false);

        isSequenceRunning = false;

        // Mở bảng GameOverPanel hiển thị điểm số và nút Restart
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverPanel.transform.SetAsLastSibling();
        }
    }

    private void BuildYouDiedOverlay()
    {
        if (targetCanvas == null)
        {
            GameObject cObj = new GameObject("Canvas");
            targetCanvas = cObj.AddComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cObj.AddComponent<CanvasScaler>();
            cObj.AddComponent<GraphicRaycaster>();
        }

        Transform old = targetCanvas.transform.Find("CupheadYouDiedOverlay");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        overlayRoot = new GameObject("CupheadYouDiedOverlay");
        overlayRoot.transform.SetParent(targetCanvas.transform, false);
        RectTransform rootRect = overlayRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        // Lớp nền tối mờ phía sau chữ
        backdropImage = overlayRoot.AddComponent<Image>();
        backdropImage.color = new Color(0.04f, 0.03f, 0.02f, 0f);
        backdropImage.raycastTarget = false;

        // Chữ khổng lồ "YOU DIED!" ở chính giữa màn hình
        GameObject textObj = new GameObject("YouDiedBannerText");
        textObj.transform.SetParent(overlayRoot.transform, false);
        bannerRect = textObj.AddComponent<RectTransform>();
        bannerRect.anchorMin = new Vector2(0.5f, 0.5f);
        bannerRect.anchorMax = new Vector2(0.5f, 0.5f);
        bannerRect.sizeDelta = new Vector2(1800f, 380f);
        bannerRect.anchoredPosition = new Vector2(0f, 20f);

        bannerCanvasGroup = textObj.AddComponent<CanvasGroup>();
        bannerCanvasGroup.alpha = 0f;
        bannerCanvasGroup.blocksRaycasts = false;

        bannerLabel = textObj.AddComponent<TextMeshProUGUI>();
        if (customFont != null) bannerLabel.font = customFont;
        bannerLabel.text = bannerText;
        bannerLabel.fontSize = bannerFontSize;
        bannerLabel.fontStyle = FontStyles.Bold;
        bannerLabel.characterSpacing = 4f;
        bannerLabel.alignment = TextAlignmentOptions.Center;
        bannerLabel.textWrappingMode = TextWrappingModes.NoWrap;
        bannerLabel.color = textFillColor;
        bannerLabel.raycastTarget = false;

        // Viền đen đậm + bóng đổ mềm đặc trưng chữ tiêu đề Cuphead
        Outline outline = textObj.AddComponent<Outline>();
        outline.effectColor = textOutlineColor;
        outline.effectDistance = new Vector2(6f, -6f);

        Shadow dropShadow = textObj.AddComponent<Shadow>();
        dropShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
        dropShadow.effectDistance = new Vector2(12f, -14f);
    }

    private static Sprite GetProceduralGhostSprite()
    {
        if (proceduralGhostSprite != null) return proceduralGhostSprite;

        int w = 128;
        int h = 128;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color bodyCol = new Color(0.84f, 0.90f, 0.94f, 0.95f);
        Color inkCol = new Color(0.14f, 0.16f, 0.20f, 1f);
        Color heartCol = new Color(0.86f, 0.22f, 0.26f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - w * 0.5f) / (w * 0.32f);
                float ny = (y - h * 0.55f) / (h * 0.34f);

                bool insideGhost = false;
                bool isBorder = false;

                if (ny >= 0f)
                {
                    float headDist = nx * nx + ny * ny;
                    insideGhost = headDist <= 1f;
                    isBorder = headDist <= 1f && headDist >= 0.84f;
                }
                else
                {
                    float tailTapering = Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(-ny / 1.1f));
                    float waveX = Mathf.Sin(ny * 5.5f) * 0.18f;
                    float dx = Mathf.Abs(nx - waveX);
                    insideGhost = ny >= -1.05f && dx <= tailTapering;
                    isBorder = insideGhost && (dx >= tailTapering - 0.13f || ny <= -0.95f);
                }

                if (!insideGhost)
                {
                    tex.SetPixel(x, y, clear);
                    continue;
                }

                Color pxCol = isBorder ? inkCol : bodyCol;

                // Vẽ trái tim nhỏ ở ngực linh hồn
                float hx = (x - w * 0.5f) / 11f;
                float hy = (y - h * 0.48f) / 11f;
                float heartEq = Mathf.Pow(hx * hx + hy * hy - 1f, 3f) - hx * hx * hy * hy * hy;
                if (heartEq <= 0f)
                {
                    pxCol = heartEq >= -0.35f ? inkCol : heartCol;
                }

                // Vẽ 2 mắt nhắm buồn
                float eyeY = (y - h * 0.66f);
                float leftEyeX = (x - w * 0.41f);
                float rightEyeX = (x - w * 0.59f);
                if (Mathf.Abs(eyeY + (leftEyeX * leftEyeX) * 0.08f) < 1.6f && Mathf.Abs(leftEyeX) < 7f)
                    pxCol = inkCol;
                if (Mathf.Abs(eyeY + (rightEyeX * rightEyeX) * 0.08f) < 1.6f && Mathf.Abs(rightEyeX) < 7f)
                    pxCol = inkCol;

                tex.SetPixel(x, y, pxCol);
            }
        }

        tex.Apply();
        proceduralGhostSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
        return proceduralGhostSprite;
    }

    private static Sprite GetProceduralSmokeSprite()
    {
        if (proceduralSmokeSprite != null) return proceduralSmokeSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float center = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / (center - 3f);
                if (dist > 1f)
                {
                    tex.SetPixel(x, y, new Color(0, 0, 0, 0));
                }
                else if (dist > 0.84f)
                {
                    tex.SetPixel(x, y, new Color(0.22f, 0.21f, 0.19f, 0.85f));
                }
                else
                {
                    tex.SetPixel(x, y, new Color(0.95f, 0.94f, 0.90f, 0.92f));
                }
            }
        }

        tex.Apply();
        proceduralSmokeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        return proceduralSmokeSprite;
    }

    private struct SmokePuffNode
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector2 direction;
        public float speed;
        public float startScale;
    }
}