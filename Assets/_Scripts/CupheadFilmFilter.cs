using UnityEngine;
using UnityEngine.UI;

public class CupheadFilmFilter : MonoBehaviour
{
    public const string FILM_FILTER_PREF_KEY = "Settings_Film_Filter";

    public static CupheadFilmFilter Instance { get; private set; }

    [Header("Bật / Tắt & Cường độ tổng")]
    public bool enableFilmFilter = true;
    [Tooltip("Giữ nguyên lớp phủ phim khi chuyển từ HomeScene sang MainGameplay")]
    public bool persistAcrossScenes = true;
    [Tooltip("Thanh chỉnh độ đậm tổng thể của toàn bộ bộ lọc (0 = trong suốt hoàn toàn)")]
    [Range(0f, 1f)] public float masterOpacity = 0.45f;
    [Tooltip("Tốc độ đổi hạt nhiễu (12 FPS chuẩn hoạt hình vẽ tay, không gây mỏi mắt)")]
    [Range(6f, 24f)] public float filmFps = 12f;

    [Header("Hạt nhiễu phim siêu mảnh (Subtle Grain)")]
    [Range(0f, 0.2f)] public float grainOpacity = 0.03f;
    [Range(1.5f, 6f)] public float grainDensity = 3.5f;

    [Header("Vệt xước phim & Viền tối 4 góc (Tĩnh, không chớp giật)")]
    [Range(0f, 0.2f)] public float scratchesOpacity = 0.03f;
    [Range(0f, 0.5f)] public float vignetteOpacity = 0.16f;
    [Range(0f, 0.1f)] public float warmHazeOpacity = 0f;

    private Canvas overlayCanvas;
    private RawImage grainImage;
    private RawImage scratchImage;
    private Image vignetteImage;
    private Image warmHazeImage;

    private Texture2D[] grainFrames;
    private Texture2D scratchTexture;
    private Sprite vignetteSprite;

    private float frameTimer = 0f;
    private int currentGrainIndex = 0;
    private float scratchTimer = 0f;
    private Vector2 currentScratchOffset = Vector2.zero;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (persistAcrossScenes)
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        if (PlayerPrefs.HasKey(FILM_FILTER_PREF_KEY))
        {
            enableFilmFilter = PlayerPrefs.GetInt(FILM_FILTER_PREF_KEY, 1) == 1;
        }

        BuildProceduralTextures();
        BuildOverlayCanvas();
        ApplyFilterState();
    }

    public void SetFilmFilterEnabled(bool isEnabled)
    {
        enableFilmFilter = isEnabled;
        PlayerPrefs.SetInt(FILM_FILTER_PREF_KEY, isEnabled ? 1 : 0);
        ApplyFilterState();
    }

    private void ApplyFilterState()
    {
        if (overlayCanvas != null)
        {
            overlayCanvas.gameObject.SetActive(enableFilmFilter);
        }
    }

    private void BuildOverlayCanvas()
    {
        GameObject canvasObj = new GameObject("CupheadFilmOverlayCanvas");
        canvasObj.transform.SetParent(transform, false);

        overlayCanvas = canvasObj.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 500;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // 1. Lớp sương ấm tĩnh (mặc định 0 để không làm đục màu màn hình)
        warmHazeImage = CreateFullScreenImage(canvasObj.transform, "WarmHazeLayer");
        warmHazeImage.color = new Color(0.96f, 0.88f, 0.72f, warmHazeOpacity * masterOpacity);

        // 2. Lớp hạt nhiễu phim mảnh
        grainImage = CreateFullScreenRawImage(canvasObj.transform, "FilmGrainLayer");
        grainImage.texture = grainFrames[0];
        grainImage.color = new Color(1f, 1f, 1f, grainOpacity * masterOpacity);

        // 3. Lớp vệt xước phim mảnh (đổi vị trí chậm rãi, không chớp nháy)
        scratchImage = CreateFullScreenRawImage(canvasObj.transform, "FilmScratchesLayer");
        scratchImage.texture = scratchTexture;
        scratchImage.color = new Color(0.95f, 0.92f, 0.86f, scratchesOpacity * masterOpacity);

        // 4. Lớp viền tối sát 4 góc tĩnh (không nhấp nháy gây chớp màn hình)
        vignetteImage = CreateFullScreenImage(canvasObj.transform, "VignetteLayer");
        vignetteImage.sprite = vignetteSprite;
        vignetteImage.color = new Color(0.05f, 0.03f, 0.02f, vignetteOpacity * masterOpacity);
    }

    private Image CreateFullScreenImage(Transform parent, string objName)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = obj.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private RawImage CreateFullScreenRawImage(Transform parent, string objName)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        RawImage raw = obj.AddComponent<RawImage>();
        raw.raycastTarget = false;
        return raw;
    }

    void Update()
    {
        if (overlayCanvas != null && overlayCanvas.gameObject.activeSelf != enableFilmFilter)
        {
            ApplyFilterState();
        }

        if (!enableFilmFilter) return;

        // Giữ các lớp phủ nền hoàn toàn ổn định, không nhấp nháy độ sáng
        if (warmHazeImage != null)
        {
            warmHazeImage.color = new Color(0.96f, 0.88f, 0.72f, warmHazeOpacity * masterOpacity);
        }
        if (vignetteImage != null)
        {
            vignetteImage.color = new Color(0.05f, 0.03f, 0.02f, vignetteOpacity * masterOpacity);
        }

        float stepInterval = 1f / Mathf.Max(1f, filmFps);
        frameTimer += Time.unscaledDeltaTime;

        if (frameTimer >= stepInterval)
        {
            frameTimer %= stepInterval;
            StepFilmFrame();
        }
    }

    private void StepFilmFrame()
    {
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);

        // 1. Đổi khung hạt nhiễu nhẹ nhàng, không lật trục UV gây giật hình
        if (grainImage != null && grainFrames != null && grainFrames.Length > 0)
        {
            currentGrainIndex = (currentGrainIndex + 1) % grainFrames.Length;
            grainImage.texture = grainFrames[currentGrainIndex];

            float tileY = grainDensity;
            float tileX = grainDensity * aspect;
            grainImage.uvRect = new Rect(Random.value, Random.value, tileX, tileY);
            grainImage.color = new Color(1f, 1f, 1f, grainOpacity * masterOpacity);
        }

        // 2. Vệt xước chỉ dịch chuyển nhẹ sau mỗi ~0.45 giây thay vì chớp liên tục
        if (scratchImage != null)
        {
            scratchTimer += 1f / Mathf.Max(1f, filmFps);
            if (scratchTimer >= 0.45f)
            {
                scratchTimer = 0f;
                currentScratchOffset = new Vector2(Random.value, Random.value);
            }

            scratchImage.uvRect = new Rect(currentScratchOffset.x, currentScratchOffset.y, 1.5f, 1f);
            scratchImage.color = new Color(0.95f, 0.92f, 0.86f, scratchesOpacity * masterOpacity);
        }
    }

    private void BuildProceduralTextures()
    {
        int frameCount = 6;
        grainFrames = new Texture2D[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            grainFrames[i] = GenerateSeamlessSoftGrainTexture(256, 1930 + i * 79);
        }

        scratchTexture = GenerateFilmScratchesTexture(256, 256);
        vignetteSprite = GenerateSoftVignetteSprite(256);
    }

    private Texture2D GenerateSeamlessSoftGrainTexture(int size, int seed)
    {
        Random.State oldState = Random.state;
        Random.InitState(seed);

        float[,] raw = new float[size, size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                raw[x, y] = Random.value;
            }
        }

        Random.state = oldState;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            int ym1 = (y - 1 + size) % size;
            int yp1 = (y + 1) % size;

            for (int x = 0; x < size; x++)
            {
                int xm1 = (x - 1 + size) % size;
                int xp1 = (x + 1) % size;

                float sum =
                    raw[xm1, ym1] + raw[x, ym1] * 2f + raw[xp1, ym1] +
                    raw[xm1, y] * 2f + raw[x, y] * 4f + raw[xp1, y] * 2f +
                    raw[xm1, yp1] + raw[x, yp1] * 2f + raw[xp1, yp1];

                float smoothed = sum / 16f;
                float deviation = Mathf.Abs(smoothed - 0.5f) * 2f;
                float tone = smoothed > 0.5f ? 0.92f : 0.12f;
                float alpha = Mathf.Clamp01(Mathf.Pow(deviation, 2.2f) * 0.45f);

                tex.SetPixel(x, y, new Color(tone, tone * 0.97f, tone * 0.92f, alpha));
            }
        }

        tex.Apply();
        return tex;
    }

    private Texture2D GenerateFilmScratchesTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        Color clear = new Color(1f, 1f, 1f, 0f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                tex.SetPixel(x, y, clear);
            }
        }

        Random.State oldState = Random.state;
        Random.InitState(1935);

        // Chỉ tạo 2 sợi xước mảnh để không rối mắt
        for (int s = 0; s < 2; s++)
        {
            int scratchX = Random.Range(24, w - 24);
            float strength = Random.Range(0.2f, 0.45f);
            for (int y = 0; y < h; y++)
            {
                if (Random.value < 0.25f) continue;
                int wobble = Mathf.RoundToInt(Mathf.Sin(y * 0.06f + s) * 0.5f);
                int px = Mathf.Clamp(scratchX + wobble, 0, w - 1);
                tex.SetPixel(px, y, new Color(1f, 0.98f, 0.92f, strength));
            }
        }

        Random.state = oldState;
        tex.Apply();
        return tex;
    }

    private Sprite GenerateSoftVignetteSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                // Giữ 85% vùng trung tâm trong suốt hoàn toàn, chỉ tối rất nhẹ ở sát 4 góc
                float edgeFactor = Mathf.Clamp01((dist - 0.85f) / 0.58f);
                float alpha = Mathf.Pow(edgeFactor, 2.4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    void OnDestroy()
    {
        if (grainFrames != null)
        {
            for (int i = 0; i < grainFrames.Length; i++)
            {
                if (grainFrames[i] != null) Destroy(grainFrames[i]);
            }
        }
        if (scratchTexture != null) Destroy(scratchTexture);
        if (vignetteSprite != null)
        {
            if (vignetteSprite.texture != null) Destroy(vignetteSprite.texture);
            Destroy(vignetteSprite);
        }
    }
}