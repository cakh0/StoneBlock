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

    // Trạng thái Booster
    private CupheadBoosterType activeBooster = CupheadBoosterType.None;
    private float smokeBombCooldown = 0f;
    private bool parryShieldReady = false;
    private float parryShieldRechargeTimer = 0f;
    private int coffeeHitCounter = 0;

    public int CurrentHP => currentHP;
    public bool IsDead => isDead;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        activeBooster = LevelSessionState.EquippedBooster;

        if (activeBooster == CupheadBoosterType.ExtraHeart)
        {
            maxHP += 1;
        }
        else if (activeBooster == CupheadBoosterType.ParryShield)
        {
            parryShieldReady = true;
        }

        currentHP = maxHP;
        isDead = false;
        if (playerSprite != null) originalColor = playerSprite.color;
        UpdateHPUI();
    }

    void Update()
    {
        if (smokeBombCooldown > 0f)
        {
            smokeBombCooldown -= Time.deltaTime;
        }

        if (activeBooster == CupheadBoosterType.ParryShield && !parryShieldReady)
        {
            parryShieldRechargeTimer -= Time.deltaTime;
            if (parryShieldRechargeTimer <= 0f)
            {
                parryShieldReady = true;
                UpdateHPUI();
            }
        }
    }

    public void NotifySuccessfulHit()
    {
        if (activeBooster != CupheadBoosterType.CoffeeCharge || isDead) return;

        coffeeHitCounter++;
        if (coffeeHitCounter >= 12)
        {
            coffeeHitCounter = 0;
            if (currentHP < maxHP)
            {
                Heal(1);
            }
        }
    }

    public void TakeDamage(int amount = 1)
    {
        if (isDead) return;

        // Booster 2: Smoke Bomb né sát thương (hồi chiêu 6s)
        if (activeBooster == CupheadBoosterType.SmokeBomb && smokeBombCooldown <= 0f)
        {
            smokeBombCooldown = 6f;
            HitZone.SpawnFloatingJudgement(transform.position + Vector3.up * 1.1f, "DODGED!", new Color(0.65f, 0.85f, 1f, 1f));
            if (playerSprite != null)
            {
                StopAllCoroutines();
                StartCoroutine(FlashColor(new Color(0.55f, 0.55f, 0.65f, 0.55f), 0.25f));
            }
            return;
        }

        // Booster 3: Parry Shield chặn 1 đòn (tự hồi sau 15s)
        if (activeBooster == CupheadBoosterType.ParryShield && parryShieldReady)
        {
            parryShieldReady = false;
            parryShieldRechargeTimer = 15f;
            UpdateHPUI();
            HitZone.SpawnFloatingJudgement(transform.position + Vector3.up * 1.1f, "SHIELD BLOCK!", new Color(1f, 0.45f, 0.85f, 1f));
            if (playerSprite != null)
            {
                StopAllCoroutines();
                StartCoroutine(FlashColor(new Color(1f, 0.45f, 0.85f, 1f), 0.22f));
            }
            return;
        }

        currentHP = Mathf.Max(0, currentHP - amount);
        UpdateHPUI();

        if (!playerHurtEvent.IsNull)
        {
            RuntimeManager.PlayOneShot(playerHurtEvent);
        }

        // Sửa lỗi cũ: gọi trực tiếp ScoreManager.Instance thay vì SendMessage trên chính Player
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetCombo();
        }

        if (playerSprite != null)
        {
            StopAllCoroutines();
            StartCoroutine(FlashColor(damageFlashColor, flashDuration));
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
            string shieldTag = (activeBooster == CupheadBoosterType.ParryShield && parryShieldReady) ? " [SHIELD]" : "";
            hpText.text = $"HP: {currentHP}/{maxHP}{shieldTag}";
        }
    }

    private IEnumerator FlashColor(Color tint, float duration)
    {
        playerSprite.color = tint;
        yield return new WaitForSeconds(duration);
        playerSprite.color = originalColor;
    }
}
