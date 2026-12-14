using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("UI References")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI comboText;

    [Header("Cấu hình hiển thị Combo")]
    [Tooltip("Tắt nếu muốn giữ hiển thị chuỗi COMBO ngay cả khi đang đánh Boss")]
    public bool hideComboDuringBoss = false;

    [Header("Cấu hình thanh máu Boss")]
    [Tooltip("Chiều rộng gọn của thanh máu Boss (px)")]
    public float compactBossBarWidth = 440f;

    private int currentScore = 0;
    private int currentCombo = 0;
    private int maxCombo = 0;

    private int perfectCount = 0;
    private int goodCount = 0;
    private int missCount = 0;

    private bool manualBossActive = false;
    private bool cachedBossActive = false;
    private float nextBossCheckTime = 0f;

    public int CurrentScore => currentScore;
    public int CurrentCombo => currentCombo;
    public int MaxCombo => maxCombo;
    public int PerfectCount => perfectCount;
    public int GoodCount => goodCount;
    public int MissCount => missCount;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ResetStats();
    }

    void Update()
    {
        if (Time.unscaledTime >= nextBossCheckTime)
        {
            nextBossCheckTime = Time.unscaledTime + 0.15f;
            bool nowBoss = CheckBossEncounterActive();
            if (nowBoss != cachedBossActive)
            {
                cachedBossActive = nowBoss;
                UpdateUI();
            }
        }
    }

    void LateUpdate()
    {
        CompactBossHealthSlider();
    }

    public void ResetStats()
    {
        currentScore = 0;
        currentCombo = 0;
        maxCombo = 0;
        perfectCount = 0;
        goodCount = 0;
        missCount = 0;
        UpdateUI();
    }

    public void SetBossEncounterActive(bool active)
    {
        manualBossActive = active;
        cachedBossActive = active || CheckBossEncounterActive();
        UpdateUI();
    }

    /// <summary>
    /// Ghi nhận kết quả đánh chuẩn nhịp (PERFECT hoặc GOOD) và nhân điểm theo Combo
    /// </summary>
    public void RegisterHit(HitJudgmentType judgment, int basePoints)
    {
        if (judgment == HitJudgmentType.Perfect)
        {
            perfectCount++;
        }
        else if (judgment == HitJudgmentType.Good)
        {
            goodCount++;
        }

        currentCombo++;
        if (currentCombo > maxCombo)
        {
            maxCombo = currentCombo;
        }

        // Mỗi 10 combo tăng 10% điểm thưởng
        float comboMultiplier = 1f + (currentCombo / 10) * 0.1f;
        currentScore += Mathf.RoundToInt(basePoints * comboMultiplier);
        UpdateUI();
    }

    /// <summary>
    /// Giữ tương thích ngược với các script cũ gọi AddScore(points)
    /// </summary>
    public void AddScore(int basePoints)
    {
        HitJudgmentType inferred = basePoints >= 100 ? HitJudgmentType.Perfect : HitJudgmentType.Good;
        RegisterHit(inferred, basePoints);
    }

    /// <summary>
    /// Gọi khi người chơi đánh lệch vào vùng đỏ hoặc để lọt quái
    /// </summary>
    public void RegisterMiss()
    {
        missCount++;
        ResetCombo();
    }

    public void ResetCombo()
    {
        currentCombo = 0;
        UpdateUI();
    }

    private bool CheckBossEncounterActive()
    {
        if (manualBossActive) return true;

        if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsPlayingBossTheme)
            return true;

        BossController activeBoss = FindFirstObjectByType<BossController>(FindObjectsInactive.Exclude);
        if (activeBoss != null && activeBoss.gameObject.activeInHierarchy)
            return true;

        return false;
    }

    private void UpdateUI()
    {
        if (scoreText != null)
        {
            scoreText.text = $"SCORE: {currentScore:D6}";
        }

        if (comboText != null)
        {
            bool hideForBoss = hideComboDuringBoss && (manualBossActive || cachedBossActive || CheckBossEncounterActive());
            comboText.gameObject.SetActive(!hideForBoss && currentCombo > 1);
            comboText.text = $"{currentCombo} COMBO!";
        }
    }

    private void CompactBossHealthSlider()
    {
        Slider[] sliders = FindObjectsByType<Slider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sliders.Length; i++)
        {
            Slider s = sliders[i];
            if (s == null || !s.gameObject.activeInHierarchy) continue;
            if (IsInsideSettingsOverlay(s.transform)) continue;

            RectTransform sliderRect = s.GetComponent<RectTransform>();
            if (sliderRect == null) continue;

            RectTransform parentRect = sliderRect.parent as RectTransform;
            bool hasDedicatedContainer = parentRect != null &&
                                         parentRect.GetComponent<Canvas>() == null &&
                                         parentRect.rect.height > 10f &&
                                         parentRect.rect.height < 260f &&
                                         parentRect.rect.width < 1200f;

            if (hasDedicatedContainer)
            {
                if (parentRect.rect.width > compactBossBarWidth + 20f || !Mathf.Approximately(parentRect.sizeDelta.x, compactBossBarWidth))
                {
                    parentRect.anchorMin = new Vector2(0.5f, parentRect.anchorMin.y);
                    parentRect.anchorMax = new Vector2(0.5f, parentRect.anchorMax.y);
                    parentRect.pivot = new Vector2(0.5f, parentRect.pivot.y);
                    parentRect.anchoredPosition = new Vector2(0f, parentRect.anchoredPosition.y);
                    parentRect.sizeDelta = new Vector2(compactBossBarWidth, parentRect.sizeDelta.y);
                }
            }
            else if (sliderRect.rect.width > compactBossBarWidth + 20f || !Mathf.Approximately(sliderRect.sizeDelta.x, compactBossBarWidth))
            {
                sliderRect.anchorMin = new Vector2(0.5f, sliderRect.anchorMin.y);
                sliderRect.anchorMax = new Vector2(0.5f, sliderRect.anchorMax.y);
                sliderRect.pivot = new Vector2(0.5f, sliderRect.pivot.y);
                sliderRect.anchoredPosition = new Vector2(0f, sliderRect.anchoredPosition.y);
                sliderRect.sizeDelta = new Vector2(compactBossBarWidth, sliderRect.sizeDelta.y);

                // Thu gọn luôn 2 nhãn tên Boss & Stage/BPM nằm ngay phía trên thanh máu nếu cùng cấp
                if (parentRect != null)
                {
                    float halfBar = compactBossBarWidth * 0.5f;
                    TextMeshProUGUI[] siblingTmps = parentRect.GetComponentsInChildren<TextMeshProUGUI>(false);
                    for (int t = 0; t < siblingTmps.Length; t++)
                    {
                        TextMeshProUGUI tmp = siblingTmps[t];
                        if (tmp == null || tmp == scoreText || tmp == comboText) continue;
                        if (tmp.transform.IsChildOf(sliderRect)) continue;

                        RectTransform trt = tmp.rectTransform;
                        if (Mathf.Abs(trt.anchoredPosition.y - sliderRect.anchoredPosition.y) <= 90f &&
                            Mathf.Abs(trt.anchoredPosition.x) > halfBar)
                        {
                            float sign = Mathf.Sign(trt.anchoredPosition.x);
                            trt.anchoredPosition = new Vector2(sign * (halfBar - trt.rect.width * 0.5f), trt.anchoredPosition.y);
                        }
                    }
                }
            }
        }
    }

    private bool IsInsideSettingsOverlay(Transform t)
    {
        Transform cur = t;
        while (cur != null)
        {
            if (cur.name == "VintageSettingsOverlay" || cur.GetComponent<CupheadSettingsUI>() != null)
                return true;
            cur = cur.parent;
        }
        return false;
    }
}
