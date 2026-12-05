using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FMODUnity;

public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }

    [Header("Cài đặt Máu (HP)")]
    public int maxHP = 5;
    private int currentHP;

    [Header("UI Hiển thị HP")]
    public Slider hpSlider;
    public TextMeshProUGUI hpText;

    [Header("FMOD Âm thanh & Hiệu ứng")]
    public EventReference playerHurtEvent;
    public SpriteRenderer playerSprite;
    public Color damageFlashColor = new Color(1f, 0.3f, 0.3f, 1f);
    public float flashDuration = 0.15f;

    private Color originalColor = Color.white;
    private bool isDead = false;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        currentHP = maxHP;
        isDead = false;
        if (playerSprite != null) originalColor = playerSprite.color;
        UpdateHPUI();
    }

    public void TakeDamage(int amount = 1)
    {
        if (isDead) return;

        currentHP = Mathf.Max(0, currentHP - amount);
        UpdateHPUI();

        if (!playerHurtEvent.IsNull)
        {
            RuntimeManager.PlayOneShot(playerHurtEvent);
        }

        gameObject.SendMessage("ResetCombo", SendMessageOptions.DontRequireReceiver);

        if (playerSprite != null)
        {
            StopAllCoroutines();
            StartCoroutine(FlashRed());
        }

        if (currentHP <= 0)
        {
            isDead = true;
            if (GameFlowManager.Instance != null)
            {
                GameFlowManager.Instance.TriggerGameOver();
            }
        }
    }

    public void Heal(int amount = 1)
    {
        if (isDead) return;
        currentHP = Mathf.Min(maxHP, currentHP + amount);
        UpdateHPUI();
    }

    private void UpdateHPUI()
    {
        if (hpSlider != null)
        {
            hpSlider.maxValue = maxHP;
            hpSlider.value = currentHP;
        }
        if (hpText != null)
        {
            hpText.text = $"HP: {currentHP}/{maxHP}";
        }
    }

    private IEnumerator FlashRed()
    {
        playerSprite.color = damageFlashColor;
        yield return new WaitForSeconds(flashDuration);
        playerSprite.color = originalColor;
    }
}