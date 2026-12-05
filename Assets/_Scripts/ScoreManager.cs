using UnityEngine;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("UI References")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI comboText;

    private int currentScore = 0;
    private int currentCombo = 0;

    public int CurrentScore => currentScore;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        currentScore = 0;
        currentCombo = 0;
        UpdateUI();
    }

    public void AddScore(int basePoints)
    {
        currentCombo++;
        float comboMultiplier = 1f + (currentCombo / 10) * 0.1f;
        currentScore += Mathf.RoundToInt(basePoints * comboMultiplier);
        UpdateUI();
    }

    public void ResetCombo()
    {
        currentCombo = 0;
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (scoreText != null)
        {
            scoreText.text = $"SCORE: {currentScore:D6}";
        }

        if (comboText != null)
        {
            comboText.gameObject.SetActive(currentCombo > 1);
            comboText.text = $"{currentCombo} COMBO!";
        }
    }
}