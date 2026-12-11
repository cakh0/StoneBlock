using System;
using System.Collections;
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

    [Tooltip("Số quái tối thiểu cần đánh sau khi hạ 1 Boss trước khi Boss kế tiếp xuất hiện")]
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

    public int BossEncounterIndex { get; private set; } = 1;
    public int CurrentRequiredCombo { get; private set; }
    public int CurrentRequiredParries { get; private set; }
    public bool IsBossAlive { get; private set; }

    private int killsSinceLastBoss = 999;
    private BossController trackedBoss;
    private BossController lastScaledBoss;

    private ScoreManager cachedScoreManager;
    private PropertyInfo cachedComboProp;
    private FieldInfo cachedComboField;
    private bool isComboReflectionCached = false;

    private float nextBossScanTime = 0f;
    private int lastHudCombo = -1;
    private int lastHudRequiredCombo = -1;
    private int lastHudParries = -1;
    private int lastHudBossIndex = -1;
    private bool lastHudBossAlive = false;

    void Awake()
    {
        Instance = this;
        BossEncounterIndex = 1;
        killsSinceLastBoss = 999;
        IsBossAlive = false;
        RecalculateNextBossRequirements();
    }

    void Start()
    {
        CacheScoreManagerReflection();
        ApplyStageEnvironmentIfSelected();
        StartCoroutine(ReapplyStageEnvironmentNextFrame());
    }

    private IEnumerator ReapplyStageEnvironmentNextFrame()
    {
        yield return null;
        ApplyStageEnvironmentIfSelected();
    }

    void Update()
    {
        MonitorActiveBossLifecycle();
        UpdateGoalHudText();
    }

    private void ApplyStageEnvironmentIfSelected()
    {
        if (!LevelSessionState.IsStageMode || LevelSessionState.CurrentStageData == null)
            return;

        BossData stageData = LevelSessionState.CurrentStageData;
        Sprite bgToApply = stageData.GetEffectiveBackground(IsBossAlive);
        if (bgToApply != null)
        {
            LevelSessionState.ApplyStageBackground(bgToApply);
        }

        if (!stageData.levelBgmEvent.IsNull && GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.SwitchToBossBGM(stageData.levelBgmEvent);
        }
    }

    public void RecalculateNextBossRequirements()
    {
        if (LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null)
        {
            CurrentRequiredCombo = Mathf.Clamp(baseComboToSpawnBoss, 5, 60);
            CurrentRequiredParries = Mathf.Max(1, LevelSessionState.CurrentStageData.maxHP);
            return;
        }

        int cappedMaxCombo = Mathf.Clamp(maxComboToSpawnBoss, 1, 60);
        int rawCombo = baseComboToSpawnBoss + (BossEncounterIndex - 1) * comboStepPerBoss;
        CurrentRequiredCombo = Mathf.Clamp(rawCombo, 1, cappedMaxCombo);

        int cappedMaxParries = Mathf.Max(baseParriesToKill, maxParriesToKill);
        int rawParries = baseParriesToKill + (BossEncounterIndex - 1) * parryStepPerBoss;
        CurrentRequiredParries = Mathf.Clamp(rawParries, 1, cappedMaxParries);
    }

    public bool CanSummonBossNow()
    {
        if (IsBossAlive) return false;
        if (killsSinceLastBoss < minKillsCooldownAfterBoss) return false;

        int liveCombo = GetCurrentPlayerCombo();
        return liveCombo >= CurrentRequiredCombo;
    }

    public void NotifyMinionKilled()
    {
        if (!IsBossAlive)
        {
            killsSinceLastBoss++;
        }
    }

    public void OnBossSpawned(BossController boss)
    {
        if (boss == null) return;

        trackedBoss = boss;
        IsBossAlive = true;

        if (lastScaledBoss == boss) return;
        lastScaledBoss = boss;

        if (LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null)
        {
            boss.ApplyBossData(LevelSessionState.CurrentStageData);
            RecalculateNextBossRequirements();
            return;
        }

        RecalculateNextBossRequirements();
        ApplyScalingToBossController(boss, CurrentRequiredParries);
    }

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
        if (trackedBoss != null)
        {
            if (!trackedBoss.gameObject.activeInHierarchy)
            {
                OnBossDefeated();
            }
            return;
        }

        if (Time.time < nextBossScanTime) return;
        nextBossScanTime = Time.time + 0.25f;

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

    private void ApplyScalingToBossController(BossController boss, int targetParriesToKill)
    {
        Type t = boss.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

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

        Slider hpSlider = boss.GetComponentInChildren<Slider>(true);
        if (hpSlider != null)
        {
            hpSlider.maxValue = targetParriesToKill;
            hpSlider.value = targetParriesToKill;
        }
    }

    private void CacheScoreManagerReflection()
    {
        cachedScoreManager = ScoreManager.Instance != null ? ScoreManager.Instance : FindFirstObjectByType<ScoreManager>();
        if (cachedScoreManager == null) return;

        Type t = cachedScoreManager.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        string[] comboNames = { "CurrentCombo", "Combo", "currentCombo", "combo", "comboCount", "currentStreak" };

        cachedComboProp = null;
        cachedComboField = null;

        foreach (string name in comboNames)
        {
            PropertyInfo prop = t.GetProperty(name, flags);
            if (prop != null && prop.PropertyType == typeof(int))
            {
                cachedComboProp = prop;
                break;
            }

            FieldInfo field = t.GetField(name, flags);
            if (field != null && field.FieldType == typeof(int))
            {
                cachedComboField = field;
                break;
            }
        }

        isComboReflectionCached = true;
    }

    public int GetCurrentPlayerCombo()
    {
        if (cachedScoreManager == null || !isComboReflectionCached)
        {
            CacheScoreManagerReflection();
            if (cachedScoreManager == null) return 0;
        }

        if (cachedComboProp != null)
            return (int)cachedComboProp.GetValue(cachedScoreManager);

        if (cachedComboField != null)
            return (int)cachedComboField.GetValue(cachedScoreManager);

        return 0;
    }

    private void UpdateGoalHudText()
    {
        if (bossComboGoalText == null) return;

        int curCombo = Mathf.Min(GetCurrentPlayerCombo(), CurrentRequiredCombo);

        if (curCombo == lastHudCombo &&
            CurrentRequiredCombo == lastHudRequiredCombo &&
            IsBossAlive == lastHudBossAlive &&
            BossEncounterIndex == lastHudBossIndex &&
            CurrentRequiredParries == lastHudParries)
        {
            return;
        }

        lastHudCombo = curCombo;
        lastHudRequiredCombo = CurrentRequiredCombo;
        lastHudBossAlive = IsBossAlive;
        lastHudBossIndex = BossEncounterIndex;
        lastHudParries = CurrentRequiredParries;

        if (IsBossAlive)
        {
            string label = LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null
                ? LevelSessionState.CurrentStageData.levelTitle
                : $"BOSS #{BossEncounterIndex}";
            bossComboGoalText.text = $"{label} - PARRY: {CurrentRequiredParries}x";
        }
        else
        {
            bossComboGoalText.text = string.Format(goalFormat, curCombo, CurrentRequiredCombo);
        }
    }
}