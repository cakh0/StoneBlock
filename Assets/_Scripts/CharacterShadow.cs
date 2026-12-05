using UnityEngine;

[ExecuteAlways]
[DefaultExecutionOrder(200)]
public class CharacterShadow : MonoBehaviour
{
    [Header("Hình dáng & Độ đậm bóng Elip")]
    [Tooltip("Để trống sẽ tự tạo bóng elip đen viền mềm (hoặc kéo Sprite bóng riêng vào đây)")]
    public Sprite customShadowSprite;
    [Tooltip("Chiều rộng (X) và chiều cao (Y) của bóng elip")]
    public Vector2 shadowSize = new Vector2(1.8f, 0.42f);
    public Color shadowColor = Color.black;
    [Range(0f, 1f)] public float shadowOpacity = 0.6f;
    [Range(0.05f, 1f)] public float edgeSoftness = 0.45f;

    [Header("Vị trí dưới chân nhân vật / Boss")]
    [Tooltip("Tự tìm SpriteRenderer có hình của nhân vật/Boss nếu để trống")]
    public SpriteRenderer targetRenderer;
    [Tooltip("Tinh chỉnh dịch chuyển bóng theo X, Y so với bàn chân")]
    public Vector2 footOffset = new Vector2(0f, 0.04f);

    [Header("Hiệu ứng bóng khi nhảy / bay lên cao (Air Zone)")]
    [Tooltip("Giữ bóng bám trên mặt đất khi nhân vật/Boss bay lên làn trên")]
    public bool lockShadowOnGround = true;
    [Tooltip("Tự thu nhỏ và làm mờ nhẹ bóng khi nhân vật/Boss ở trên cao")]
    public bool scaleWithHeight = true;
    [Range(0.2f, 1f)] public float minScaleAtMaxHeight = 0.55f;

    [Header("Lớp hiển thị (Sorting Order)")]
    [Tooltip("Đặt bóng nằm ngay dưới lớp của nhân vật/Boss và nổi trên nền BG")]
    public int minimumCharacterOrder = 5;

    private Transform anchorTransform;
    private GameObject shadowObject;
    private SpriteRenderer shadowRenderer;

    private float restingRootY;
    private float baseLocalDeltaX;
    private float baseLocalFootY;
    private bool hasCalibratedBase = false;

    private static Sprite generatedEllipseSprite;
    private static float cachedSoftness = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitBossShadowWatcher()
    {
        if (FindFirstObjectByType<BossShadowAutoAttacher>() != null) return;

        GameObject watcherObj = new GameObject("BossShadowAutoAttacher");
        DontDestroyOnLoad(watcherObj);
        watcherObj.AddComponent<BossShadowAutoAttacher>();
    }

    void OnEnable()
    {
        hasCalibratedBase = false;
        CreateOrRefreshShadow();
    }

    void Start()
    {
        hasCalibratedBase = false;
        CreateOrRefreshShadow();
    }

    private Transform ResolveAnchorTransform()
    {
        // Nếu gắn nhầm trên object con VisualEffect, bám vào object cha Player để tránh rung theo FloatingEffect
        if (transform.parent != null && transform.parent.name == "Player")
            return transform.parent;

        return transform;
    }

    private SpriteRenderer FindValidCharacterRenderer()
    {
        if (targetRenderer != null && targetRenderer.sprite != null)
            return targetRenderer;

        Transform searchRoot = ResolveAnchorTransform();

        SpriteRenderer selfSr = searchRoot.GetComponent<SpriteRenderer>();
        if (selfSr != null && selfSr.enabled && selfSr.sprite != null)
            return selfSr;

        foreach (SpriteRenderer sr in searchRoot.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr != null && sr.enabled && sr.sprite != null && !sr.gameObject.name.ToLower().Contains("shadow"))
                return sr;
        }

        foreach (SpriteRenderer sr in searchRoot.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr != null && sr.sprite != null && !sr.gameObject.name.ToLower().Contains("shadow"))
                return sr;
        }

        return null;
    }

    private void CreateOrRefreshShadow()
    {
        anchorTransform = ResolveAnchorTransform();
        targetRenderer = FindValidCharacterRenderer();
        if (targetRenderer == null || anchorTransform == null) return;

        if (shadowObject == null)
        {
            shadowObject = new GameObject($"{anchorTransform.name}_Shadow_{GetInstanceID()}");
            shadowObject.hideFlags = HideFlags.DontSave;
            shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
        }
        else if (shadowRenderer == null)
        {
            shadowRenderer = shadowObject.GetComponent<SpriteRenderer>();
            if (shadowRenderer == null)
                shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
        }

        shadowRenderer.sprite = customShadowSprite != null
            ? customShadowSprite
            : GetProceduralEllipseSprite(edgeSoftness);

        CalibrateBaseFootOffsets();
        UpdateSortingAndTransform();
    }

    private void CalibrateBaseFootOffsets()
    {
        if (anchorTransform == null || targetRenderer == null || targetRenderer.sprite == null) return;

        Bounds b = targetRenderer.bounds;
        baseLocalDeltaX = b.center.x - anchorTransform.position.x;
        baseLocalFootY = b.min.y - anchorTransform.position.y;
        restingRootY = anchorTransform.position.y;
        hasCalibratedBase = true;
    }

    void LateUpdate()
    {
        if (anchorTransform == null || targetRenderer == null || targetRenderer.sprite == null || shadowObject == null)
        {
            CreateOrRefreshShadow();
            if (anchorTransform == null || targetRenderer == null || shadowObject == null) return;
        }

        bool shouldShow = anchorTransform.gameObject.activeInHierarchy && targetRenderer.enabled && targetRenderer.sprite != null;
        if (shadowObject.activeSelf != shouldShow)
        {
            shadowObject.SetActive(shouldShow);
        }
        if (!shouldShow) return;

        Sprite desiredSprite = customShadowSprite != null
            ? customShadowSprite
            : GetProceduralEllipseSprite(edgeSoftness);
        if (shadowRenderer.sprite != desiredSprite)
        {
            shadowRenderer.sprite = desiredSprite;
        }

        if (!hasCalibratedBase || !Application.isPlaying)
        {
            CalibrateBaseFootOffsets();
        }

        UpdateSortingAndTransform();
    }

    private void UpdateSortingAndTransform()
    {
        shadowRenderer.sortingLayerID = targetRenderer.sortingLayerID;
        if (targetRenderer.sortingOrder < minimumCharacterOrder)
        {
            targetRenderer.sortingOrder = minimumCharacterOrder;
        }
        shadowRenderer.sortingOrder = targetRenderer.sortingOrder - 1;

        float currentRootX = anchorTransform.position.x;
        float currentRootY = anchorTransform.position.y;

        if (Application.isPlaying && currentRootY < restingRootY - 0.01f)
        {
            restingRootY = currentRootY;
        }

        float footCenterX = currentRootX + baseLocalDeltaX + footOffset.x;
        float groundShadowY = restingRootY + baseLocalFootY + footOffset.y;
        float airFollowShadowY = currentRootY + baseLocalFootY + footOffset.y;

        float jumpHeight = Application.isPlaying ? Mathf.Max(0f, currentRootY - restingRootY) : 0f;
        float shadowY = (Application.isPlaying && lockShadowOnGround) ? groundShadowY : airFollowShadowY;

        float heightFactor = 1f;
        if (Application.isPlaying && lockShadowOnGround && scaleWithHeight && jumpHeight > 0.05f)
        {
            float t = Mathf.Clamp01(jumpHeight / 3.5f);
            heightFactor = Mathf.Lerp(1f, minScaleAtMaxHeight, t);
        }

        shadowObject.transform.position = new Vector3(
            footCenterX,
            shadowY,
            targetRenderer.transform.position.z
        );
        shadowObject.transform.rotation = Quaternion.identity;
        shadowObject.transform.localScale = new Vector3(
            shadowSize.x * heightFactor,
            shadowSize.y * heightFactor,
            1f
        );

        Color c = shadowColor;
        c.a = shadowOpacity * Mathf.Lerp(1f, 0.6f, 1f - heightFactor);
        shadowRenderer.color = c;
    }

    private static Sprite GetProceduralEllipseSprite(float softness)
    {
        if (generatedEllipseSprite != null && Mathf.Approximately(cachedSoftness, softness))
            return generatedEllipseSprite;

        cachedSoftness = softness;
        int width = 128;
        int height = 64;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float halfW = width * 0.5f;
        float halfH = height * 0.5f;
        float innerEdge = Mathf.Clamp(1f - softness, 0.05f, 0.98f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = (x - halfW + 0.5f) / halfW;
                float ny = (y - halfH + 0.5f) / halfH;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);

                float alpha;
                if (dist >= 1f)
                    alpha = 0f;
                else if (dist <= innerEdge)
                    alpha = 1f;
                else
                    alpha = Mathf.SmoothStep(1f, 0f, (dist - innerEdge) / (1f - innerEdge));

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        generatedEllipseSprite = Sprite.Create(
            tex,
            new Rect(0, 0, width, height),
            new Vector2(0.5f, 0.5f),
            64f
        );
        return generatedEllipseSprite;
    }

    void OnDisable()
    {
        DestroyShadowObject();
    }

    void OnDestroy()
    {
        DestroyShadowObject();
    }

    private void DestroyShadowObject()
    {
        if (shadowObject != null)
        {
            if (Application.isPlaying) Destroy(shadowObject);
            else DestroyImmediate(shadowObject);
            shadowObject = null;
        }
    }
}

public class BossShadowAutoAttacher : MonoBehaviour
{
    private float checkTimer = 0f;

    void Update()
    {
        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer > 0f) return;
        checkTimer = 0.2f;

        BossController[] activeBosses = FindObjectsByType<BossController>(FindObjectsSortMode.None);
        foreach (BossController boss in activeBosses)
        {
            if (boss == null) continue;
            if (boss.GetComponentInChildren<CharacterShadow>(true) == null)
            {
                CharacterShadow shadow = boss.gameObject.AddComponent<CharacterShadow>();
                shadow.shadowSize = new Vector2(2.4f, 0.48f);
                shadow.shadowOpacity = 0.62f;
            }
        }
    }
}