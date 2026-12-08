using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BossProgressionManager : MonoBehaviour
{
    public static BossProgressionManager Instance { get; private set; }

    [Header("1. Ngưỡng Combo để gọi Boss (Tối đa 60)")]
    [Range(5, 60)] public int baseComboToSpawnBoss = 15;
    [Range(1, 30)] public int comboStepPerBoss = 10;
    [Range(10, 60)] public int maxComboToSpawnBoss = 60;

    [Tooltip("Số quái tối thiểu cần đánh sau khi hạ 1 Boss trước khi Boss kế tiếp xuất hiện (tránh gọi trùng ngay lập tức khi đang giữ 60 combo)")]
    [Range(1, 20)] public int minKillsCooldownAfterBoss = 5;

    [Header("2. Hàm phát triển Boss - Số lần Parry để diệt")]
    [Range(1, 20)] public int baseParriesToKill = 3;
    [Range(1, 10)] public int parryStepPerBoss = 2;
    [Range(2, 30)] public int maxParriesToKill = 12;

    [Header("3. Phát triển phụ trợ của Boss (Tùy chọn)")]
    public bool scaleBossAttackTempo = true;
    [Range(1f, 2f)] public float maxProjectileSpeedMultiplier = 1.35f;
    [Range(0.5f, 1f)] public float minFireIntervalMultiplier = 0.65f;

    [Header("4. Hiển thị tiến độ gọi Boss (Tùy chọn)")]
    public TextMeshProUGUI bossComboGoalText;
    public string goalFormat = "BOSS IN: {0}/{1} COMBO";

    // Trạng thái runtime của lượt chơi hiện tại
    public int BossEncounterIndex { get; private set; } = 1; // Boss tiếp theo là con thứ mấy (1, 2, 3...)
    public int CurrentRequiredCombo { get; private set; }
    public int CurrentRequiredParries { get; private set; }
    public bool IsBossAlive { get; private set; }

    private int killsSinceLastBoss = 999;
    private BossController trackedBoss;
    private BossController lastScaledBoss;

    void Awake()
    {
        Instance = this;
        BossEncounterIndex = 1;
        killsSinceLastBoss = 999;
        IsBossAlive = false;
        RecalculateNextBossRequirements();
    }

    void Update()
    {
        MonitorActiveBossLifecycle();
        UpdateGoalHudText();
    }

    /// <summary>
    /// Tính toán lại ngưỡng Combo gọi Boss (tối đa 60) và số lần Parry diệt Boss cho lần xuất hiện kế tiếp.
    /// </summary>
    public void RecalculateNextBossRequirements()
    {
        int cappedMaxCombo = Mathf.Clamp(maxComboToSpawnBoss, 1, 60);
        int rawCombo = baseComboToSpawnBoss + (BossEncounterIndex - 1) * comboStepPerBoss;
        CurrentRequiredCombo = Mathf.Clamp(rawCombo, 1, cappedMaxCombo);

        int cappedMaxParries = Mathf.Max(baseParriesToKill, maxParriesToKill);
        int rawParries = baseParriesToKill + (BossEncounterIndex - 1) * parryStepPerBoss;
        CurrentRequiredParries = Mathf.Clamp(rawParries, 1, cappedMaxParries);
    }

    /// <summary>
    /// Kiểm tra điều kiện đủ Combo để Spawner gọi Boss xuất hiện.
    /// </summary>
    public bool CanSummonBossNow()
    {
        if (IsBossAlive) return false;
        if (killsSinceLastBoss < minKillsCooldownAfterBoss) return false;

        int liveCombo = GetCurrentPlayerCombo();
        return liveCombo >= CurrentRequiredCombo;
    }

    /// <summary>
    /// Gọi mỗi khi hạ 1 quái thường (từ Spawner.RegisterEnemyKill).
    /// </summary>
    public void NotifyMinionKilled()
    {
        if (!IsBossAlive)
        {
            killsSinceLastBoss++;
        }
    }

    /// <summary>
    /// Áp dụng chỉ số phát triển (số lần Parry = HP Boss, tốc độ đạn) ngay khi Boss xuất hiện.
    /// </summary>
    public void OnBossSpawned(BossController boss)
    {
        if (boss == null) return;

        trackedBoss = boss;
        IsBossAlive = true;

        if (lastScaledBoss == boss) return;
        lastScaledBoss = boss;

        RecalculateNextBossRequirements();
        ApplyScalingToBossController(boss, CurrentRequiredParries);
    }

    /// <summary>
    /// Gọi khi Boss bị tiêu diệt để nâng bậc Boss tiếp theo.
    /// </summary>
    public void OnBossDefeated()
    {
        if (!IsBossAlive && trackedBoss == null) return;

        IsBossAlive = false;
        trackedBoss = null;
        killsSinceLastBoss = 0;

        BossEncounterIndex++;
        RecalculateNextBossRequirements();
    }

    public float GetCurrentSpeedMultiplier()
    {
        if (!scaleBossAttackTempo || maxParriesToKill <= baseParriesToKill) return 1f;
        float progress = Mathf.Clamp01((float)(CurrentRequiredParries - baseParriesToKill) / (maxParriesToKill - baseParriesToKill));
        return Mathf.Lerp(1f, maxProjectileSpeedMultiplier, progress);
    }

    public float GetCurrentFireIntervalMultiplier()
    {
        if (!scaleBossAttackTempo || maxParriesToKill <= baseParriesToKill) return 1f;
        float progress = Mathf.Clamp01((float)(CurrentRequiredParries - baseParriesToKill) / (maxParriesToKill - baseParriesToKill));
        return Mathf.Lerp(1f, minFireIntervalMultiplier, progress);
    }

    private void MonitorActiveBossLifecycle()
    {
        // Tự động phát hiện BossController nếu Spawner chưa gọi OnBossSpawned thủ công
        if (trackedBoss == null)
        {
            BossController activeBoss = FindFirstObjectByType<BossController>();
            if (activeBoss != null && activeBoss.gameObject.activeInHierarchy)
            {
                OnBossSpawned(activeBoss);
            }
            else if (IsBossAlive)
            {
                OnBossDefeated();
            }
        }
        else if (!trackedBoss.gameObject.activeInHierarchy)
        {
            OnBossDefeated();
        }
    }

    private void ApplyScalingToBossController(BossController boss, int targetParriesToKill)
    {
        Type t = boss.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        // 1. Gán Max HP và Current HP của Boss bằng đúng số lần Parry yêu cầu (mỗi lần Parry trừ 1 HP)
        string[] maxHpNames = { "maxHealth", "maxHP", "MaxHealth", "MaxHP", "totalHealth" };
        string[] curHpNames = { "currentHealth", "currentHP", "health", "hp", "CurrentHealth", "CurrentHP" };

        foreach (string name in maxHpNames)
        {
            FieldInfo f = t.GetField(name, flags);
            if (f != null && f.FieldType == typeof(int)) f.SetValue(boss, targetParriesToKill);

            PropertyInfo p = t.GetProperty(name, flags);
            if (p != null && p.CanWrite && p.PropertyType == typeof(int)) p.SetValue(boss, targetParriesToKill);
        }

        foreach (string name in curHpNames)
        {
            FieldInfo f = t.GetField(name, flags);
            if (f != null && f.FieldType == typeof(int)) f.SetValue(boss, targetParriesToKill);

            PropertyInfo p = t.GetProperty(name, flags);
            if (p != null && p.CanWrite && p.PropertyType == typeof(int)) p.SetValue(boss, targetParriesToKill);
        }

        // 2. Tăng nhẹ tốc độ đạn và nhịp bắn theo bậc phát triển của Boss (nếu bật)
        if (scaleBossAttackTempo)
        {
            float speedMult = GetCurrentSpeedMultiplier();
            float intervalMult = GetCurrentFireIntervalMultiplier();

            string[] speedNames = { "projectileSpeed", "bulletSpeed", "attackSpeed" };
            foreach (string name in speedNames)
            {
                FieldInfo f = t.GetField(name, flags);
                if (f != null && f.FieldType == typeof(float))
                {
                    float val = (float)f.GetValue(boss);
                    f.SetValue(boss, val * speedMult);
                }
            }

            string[] intervalNames = { "fireInterval", "attackInterval", "shootInterval", "spawnInterval" };
            foreach (string name in intervalNames)
            {
                FieldInfo f = t.GetField(name, flags);
                if (f != null && f.FieldType == typeof(float))
                {
                    float val = (float)f.GetValue(boss);
                    f.SetValue(boss, val * intervalMult);
                }
            }
        }

        // 3. Cập nhật thanh máu UI của Boss nếu BossController có Slider
        Slider hpSlider = boss.GetComponentInChildren<Slider>(true);
        if (hpSlider != null)
        {
            hpSlider.maxValue = targetParriesToKill;
            hpSlider.value = targetParriesToKill;
        }
    }

    public int GetCurrentPlayerCombo()
    {
        ScoreManager sm = ScoreManager.Instance != null ? ScoreManager.Instance : FindFirstObjectByType<ScoreManager>();
        if (sm == null) return 0;

        Type t = sm.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        string[] comboNames = { "CurrentCombo", "Combo", "currentCombo", "combo", "comboCount", "currentStreak" };

        foreach (string name in comboNames)
        {
            PropertyInfo prop = t.GetProperty(name, flags);
            if (prop != null && prop.PropertyType == typeof(int))
                return (int)prop.GetValue(sm);

            FieldInfo field = t.GetField(name, flags);
            if (field != null && field.FieldType == typeof(int))
                return (int)field.GetValue(sm);
        }

        return 0;
    }

    private void UpdateGoalHudText()
    {
        if (bossComboGoalText == null) return;

        if (IsBossAlive)
        {
            bossComboGoalText.text = $"BOSS #{BossEncounterIndex} - PARRY: {CurrentRequiredParries}x";
        }
        else
        {
            int cur = Mathf.Min(GetCurrentPlayerCombo(), CurrentRequiredCombo);
            bossComboGoalText.text = string.Format(goalFormat, cur, CurrentRequiredCombo);
        }
    }
}