using UnityEngine;

public class HitZoneVisual : MonoBehaviour
{
    [Header("Cài đặt Xoay")]
    [Tooltip("Tốc độ xoay (để số âm sẽ xoay cùng chiều kim đồng hồ)")]
    public float rotationSpeed = -40f;

    [Header("Cài đặt Nhịp đập (Scale)")]
    [Tooltip("Tốc độ phóng to thu nhỏ")]
    public float pulseSpeed = 4f;
    [Tooltip("Kích thước nhỏ nhất")]
    public float minScale = 0.95f;
    [Tooltip("Kích thước lớn nhất")]
    public float maxScale = 1.15f;

    [Header("Hiển thị vòng phán đoán PERFECT / GOOD / MISS")]
    [Tooltip("Tắt mặc định để không hiện vùng. Bật nếu muốn vẽ 3 vòng Vàng (Perfect) - Xanh (Good) - Đỏ (Miss)")]
    public bool showJudgmentRings = false;
    [Range(0.05f, 0.8f)] public float ringAlpha = 0.26f;

    private Vector3 originalScale;
    private HitZone linkedHitZone;
    private Transform ringRoot;

    private static Sprite cachedRingSprite;

    void Start()
    {
        originalScale = transform.localScale;
        linkedHitZone = GetComponent<HitZone>();
        if (linkedHitZone == null)
        {
            linkedHitZone = GetComponentInParent<HitZone>();
        }

        if (showJudgmentRings && linkedHitZone != null)
        {
            BuildJudgmentRings();
        }
    }

    void Update()
    {
        // 1. Xử lý hiệu ứng xoay liên tục
        transform.Rotate(0, 0, rotationSpeed * Time.deltaTime);

        // 2. Xử lý hiệu ứng phóng to thu nhỏ nhịp nhàng bằng sóng Sin
        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f;
        float currentScale = Mathf.Lerp(minScale, maxScale, pulse);
        transform.localScale = originalScale * currentScale;

        // Giữ 3 vòng hướng dẫn đứng yên ở kích thước thực trong World Space
        if (ringRoot != null)
        {
            Vector3 parentLossy = transform.lossyScale;
            float invX = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f;
            float invY = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f;
            ringRoot.localScale = new Vector3(invX, invY, 1f);
            ringRoot.rotation = Quaternion.identity;
        }
    }

    private void BuildJudgmentRings()
    {
        if (ringRoot != null) return;

        GameObject rootObj = new GameObject("JudgmentGuideRings");
        rootObj.transform.SetParent(transform, false);
        ringRoot = rootObj.transform;

        int baseOrder = 1;
        SpriteRenderer mainSr = GetComponentInChildren<SpriteRenderer>();
        if (mainSr != null)
        {
            baseOrder = mainSr.sortingOrder - 3;
        }

        // Vòng ngoài cùng: MISS ZONE (Đỏ)
        CreateRingChild("MissZoneRing", linkedHitZone.missRange, new Color(0.95f, 0.22f, 0.22f, ringAlpha * 0.7f), baseOrder);
        // Vòng giữa: GOOD ZONE (Xanh lá)
        CreateRingChild("GoodZoneRing", linkedHitZone.goodRange, new Color(0.2f, 0.92f, 0.45f, ringAlpha * 0.85f), baseOrder + 1);
        // Vòng trong cùng: PERFECT ZONE (Vàng)
        CreateRingChild("PerfectZoneRing", linkedHitZone.perfectRange, new Color(1f, 0.86f, 0.15f, ringAlpha), baseOrder + 2);
    }

    private void CreateRingChild(string ringName, float radiusInWorldUnits, Color color, int sortingOrder)
    {
        if (radiusInWorldUnits <= 0.05f) return;

        GameObject ringObj = new GameObject(ringName);
        ringObj.transform.SetParent(ringRoot, false);
        ringObj.transform.localScale = Vector3.one * radiusInWorldUnits;

        SpriteRenderer sr = ringObj.AddComponent<SpriteRenderer>();
        sr.sprite = GetHollowCircleSprite();
        sr.color = color;
        sr.sortingOrder = sortingOrder;
    }

    private static Sprite GetHollowCircleSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                if (dist > 1f)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else
                {
                    float border = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.92f) / 0.08f);
                    float fill = Mathf.Lerp(0.18f, 0.42f, dist);
                    float alpha = Mathf.Max(border, fill);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
        }
        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        return cachedRingSprite;
    }
}
