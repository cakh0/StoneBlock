using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using FMODUnity;

public enum BossMoveStyle
{
    ClassicStaticX,
    CupheadDynamic,
    HoverFigureEight,
    AggressiveLunge
}

public enum CupheadBoosterType
{
    None = 0,
    ExtraHeart = 1,
    SmokeBomb = 2,
    ParryShield = 3,
    CoffeeCharge = 4
}

[CreateAssetMenu(fileName = "Level_01_Boss", menuName = "EatItBeatIt/Level & Boss Data")]
public class BossData : ScriptableObject
{
    [Header("1. Thiết lập Màn chơi (Level Environment)")]
    public int stageNumber = 1;
    public string levelTitle = "STAGE 1: CANDYLAND";
    [Tooltip("Hình nền của màn chơi ngay khi vào trận")]
    public Sprite levelBackground;
    [Tooltip("Hình nền riêng khi Boss xuất hiện (để trống nếu dùng chung Level Background)")]
    public Sprite bossFightBackground;
    public EventReference levelBgmEvent;
    public float enemySpawnInterval = 1.1f;
    public float timeBeforeBoss = 20f;

    [Header("2. Nhận diện & Ngoại hình Boss của Level")]
    public string bossName = "KING PIGZILLA";
    public string threatTitle = "THREAT LEVEL: KAIJU";
    public Sprite bossSprite;
    public Vector3 spriteScale = new Vector3(2.3f, 2.5f, 1f);
    public Vector2 mouthOffset = new Vector2(-0.9f, 0.35f);
    public Color shockwaveColor = new Color(1f, 0.88f, 0.35f, 0.95f);

    [Header("3. Di chuyển & Phase kiểu Cuphead")]
    public bool flyableBoss = false;
    public BossMoveStyle moveStyle = BossMoveStyle.CupheadDynamic;
    [Range(0.5f, 2.5f)] public float moveSpeedMultiplier = 1.0f;
    public bool enablePhase2Enrage = true;
    public Color phase2EnrageTint = new Color(1f, 0.45f, 0.35f, 1f);

    [Header("4. Nhịp điệu bài nhạc kiểu Muse Dash (Dễ -> Khó theo Stage)")]
    [Tooltip("Tốc độ nhịp BPM của bài nhạc màn này (80 BPM = chậm rãi, 170+ BPM = nhanh)")]
    [Range(60f, 220f)] public float songBpm = 110f;
    [Tooltip("Tỉ lệ nốt bay trên cao (làn Air - phím F)")]
    [Range(0.1f, 0.85f)] public float airNoteRatio = 0.42f;
    [Tooltip("Tỉ lệ ra nốt kép cả 2 làn trên & dưới cùng lúc (F + J)")]
    [Range(0f, 0.6f)] public float doubleNoteChance = 0.12f;
    [Tooltip("Tỉ lệ ra chuỗi nốt liên hoàn dồn dập theo phách nhạc")]
    [Range(0f, 0.8f)] public float streamBurstChance = 0.25f;
    [Tooltip("Tự động tăng nhẹ độ khó theo Stage Number (vẫn tôn trọng mức Song BPM bạn đã đặt)")]
    public bool autoScaleDifficultyByStage = true;

    [Header("5. Cơ chế Boss Lao Lên Cận Chiến (Muse Dash Rush)")]
    [Tooltip("Cho phép Boss lao lên sát HitZone và tung chuỗi đòn cận chiến theo nhịp")]
    public bool enableMeleeRush = true;
    [Tooltip("Số lượt bắn từ xa tối thiểu trước khi Boss lao lên áp sát")]
    [Range(1, 10)] public int shotsBeforeMeleeRush = 3;
    [Tooltip("Tỉ lệ kích hoạt pha lao lên cận chiến sau khi đủ lượt bắn")]
    [Range(0f, 1f)] public float meleeRushChance = 0.55f;
    [Tooltip("Số nhát đánh tối thiểu trong 1 chuỗi cận chiến")]
    [Range(2, 10)] public int meleeStrikesMin = 3;
    [Tooltip("Số nhát đánh tối đa trong 1 chuỗi cận chiến")]
    [Range(2, 12)] public int meleeStrikesMax = 5;

    [Header("6. Chỉ số chiến đấu của Boss")]
    public int maxHP = 12;
    public float fireInterval = 1.1f;
    public float bulletSpeed = 9.5f;
    [Range(0.1f, 0.8f)] public float parryChance = 0.35f;

    [Header("7. Đạn & Âm thanh riêng của Boss")]
    public Sprite normalBulletSprite;
    public Sprite parryBulletSprite;
    [Tooltip("Hệ số phóng to/thu nhỏ đạn riêng cho màn này (1 = mặc định, 0.5 = nhỏ một nửa, 2 = to gấp đôi)")]
    [Range(0.1f, 4f)] public float bulletScaleMultiplier = 1.0f;
    [Tooltip("Kích thước chuẩn (World Units) của viên đạn trên màn này (để 0 nếu dùng theo BossController)")]
    public float customBulletWorldSize = 0f;
    public EventReference customRoarEvent;
    [Tooltip("Âm thanh FMOD khi Boss trúng đòn (để trống nếu dùng mặc định trên Prefab)")]
    public EventReference customBossHitEvent;
    [Tooltip("Âm thanh FMOD khi Boss bị hạ gục / nổ Defeat (để trống nếu dùng mặc định trên Prefab)")]
    public EventReference customDefeatEvent;

    [Header("8. Phần thưởng EXP cày cấp kiểu Muse Dash")]
    [Tooltip("EXP thưởng cơ bản khi hạ gục Boss của màn này")]
    public int bossDefeatExp = 250;
    [Tooltip("EXP thưởng hoàn thành Stage (Stage Clear)")]
    public int stageClearExp = 400;
    [Tooltip("Hệ số nhân EXP riêng của Stage này (màn khó thưởng nhiều EXP hơn)")]
    [Range(0.5f, 3.0f)] public float stageExpMultiplier = 1.0f;

    public Sprite GetEffectiveBackground(bool isBossPhase)
    {
        if (isBossPhase && bossFightBackground != null)
            return bossFightBackground;
        return levelBackground;
    }

    public float GetDifficultyFactor()
    {
        return Mathf.Clamp01((Mathf.Max(1, stageNumber) - 1) / 6f);
    }

    public float GetEffectiveBpm()
    {
        float baseBpm = Mathf.Clamp(songBpm, 60f, 220f);
        if (!autoScaleDifficultyByStage) return baseBpm;

        float diff = GetDifficultyFactor();
        return Mathf.Clamp(baseBpm * Mathf.Lerp(1.0f, 1.20f, diff), 60f, 220f);
    }

    public float GetEffectiveBeatInterval(bool isPhase2)
    {
        float bpm = GetEffectiveBpm();
        float oneBeatSeconds = 60f / bpm;

        float diff = GetDifficultyFactor();
        float beatsPerShot = autoScaleDifficultyByStage
            ? Mathf.Lerp(1.70f, 1.15f, diff)
            : 1.50f;

        float bpmInterval = oneBeatSeconds * beatsPerShot;
        float interval = autoScaleDifficultyByStage
            ? bpmInterval
            : Mathf.Max(0.35f, (bpmInterval + fireInterval) * 0.5f);

        if (isPhase2) interval *= 0.85f;
        return Mathf.Clamp(interval, 0.36f, 2.2f);
    }

    public float GetEffectiveBulletSpeed(bool isPhase2)
    {
        float diff = GetDifficultyFactor();
        float stageBonus = autoScaleDifficultyByStage ? Mathf.Lerp(0f, 2.2f, diff) : 0f;
        float spd = Mathf.Max(4f, bulletSpeed + stageBonus);
        return isPhase2 ? spd * 1.12f : spd;
    }

    public float GetEffectiveDoubleNoteChance(bool isPhase2)
    {
        float diff = GetDifficultyFactor();
        float baseChance = autoScaleDifficultyByStage
            ? Mathf.Clamp01(doubleNoteChance + Mathf.Lerp(0f, 0.18f, diff))
            : doubleNoteChance;
        return isPhase2 ? Mathf.Clamp01(baseChance + 0.08f) : baseChance;
    }

    public float GetEffectiveExpMultiplier()
    {
        float stageScaling = 1f + (Mathf.Max(1, stageNumber) - 1) * 0.12f;
        return Mathf.Max(0.5f, stageExpMultiplier) * stageScaling;
    }
}

public static class LevelSessionState
{
    private const string UnlockedStageKey = "Cuphead_UnlockedStageIndex";
    private const string SelectedStageKey = "Cuphead_SelectedStageIndex";
    private const string EndlessModeKey = "Cuphead_IsEndlessMode";
    private const string EquippedBoosterKey = "Cuphead_EquippedBooster";

    public static List<BossData> RegisteredStages { get; private set; } = new List<BossData>();

    public static bool IsStageMode
    {
        get => RegisteredStages.Count > 0 && PlayerPrefs.GetInt(EndlessModeKey, 0) == 0;
        set => PlayerPrefs.SetInt(EndlessModeKey, value ? 0 : 1);
    }

    public static int SelectedStageIndex
    {
        get => Mathf.Max(0, PlayerPrefs.GetInt(SelectedStageKey, 0));
        set => PlayerPrefs.SetInt(SelectedStageKey, Mathf.Max(0, value));
    }

    public static int HighestUnlockedStageIndex
    {
        get => Mathf.Max(0, PlayerPrefs.GetInt(UnlockedStageKey, 0));
        set
        {
            int current = PlayerPrefs.GetInt(UnlockedStageKey, 0);
            if (value > current)
            {
                PlayerPrefs.SetInt(UnlockedStageKey, value);
                PlayerPrefs.Save();
            }
        }
    }

    public static CupheadBoosterType EquippedBooster
    {
        get => (CupheadBoosterType)Mathf.Clamp(PlayerPrefs.GetInt(EquippedBoosterKey, 0), 0, 4);
        set
        {
            PlayerPrefs.SetInt(EquippedBoosterKey, (int)value);
            PlayerPrefs.Save();
        }
    }

    public static BossData CurrentStageData
    {
        get
        {
            if (!IsStageMode || RegisteredStages == null || RegisteredStages.Count == 0)
                return null;

            int idx = Mathf.Clamp(SelectedStageIndex, 0, RegisteredStages.Count - 1);
            return RegisteredStages[idx];
        }
    }

    public static void RegisterStages(List<BossData> stages)
    {
        RegisteredStages.Clear();
        if (stages == null) return;

        for (int i = 0; i < stages.Count; i++)
        {
            if (stages[i] != null)
            {
                RegisteredStages.Add(stages[i]);
            }
        }

        if (RegisteredStages.Count > 0 && !PlayerPrefs.HasKey(EndlessModeKey))
        {
            IsStageMode = true;
        }
    }

    public static bool IsStageUnlocked(int index, bool overrideUnlockAll = false)
    {
        if (overrideUnlockAll) return true;
        return index <= HighestUnlockedStageIndex;
    }

    public static void MarkCurrentStageCleared()
    {
        if (!IsStageMode) return;

        int nextIndex = SelectedStageIndex + 1;
        HighestUnlockedStageIndex = nextIndex;

        if (nextIndex < RegisteredStages.Count)
        {
            SelectedStageIndex = nextIndex;
        }
        PlayerPrefs.Save();
    }

    public static string GetBoosterDisplayName(CupheadBoosterType booster)
    {
        switch (booster)
        {
            case CupheadBoosterType.ExtraHeart:
                return "EXTRA HEART (+1 HP)";
            case CupheadBoosterType.SmokeBomb:
                return "SMOKE BOMB (DODGE)";
            case CupheadBoosterType.ParryShield:
                return "PARRY SHIELD (BLOCK)";
            case CupheadBoosterType.CoffeeCharge:
                return "COFFEE (FAST SUPER)";
            default:
                return "NONE";
        }
    }

    public static void ApplyStageBackground(Sprite targetSprite)
    {
        if (targetSprite == null) return;

        Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform tr = allTransforms[i];
            if (tr == null) continue;

            string objName = tr.name;
            if (objName.IndexOf("bgm", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            bool isBgContainer =
                string.Equals(objName, "BG", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(objName, "Background", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(objName, "BG_Stage", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(objName, "StageBG", StringComparison.OrdinalIgnoreCase);

            if (!isBgContainer) continue;

            Image[] uiImages = tr.GetComponentsInChildren<Image>(true);
            for (int j = 0; j < uiImages.Length; j++)
            {
                if (uiImages[j] != null)
                {
                    uiImages[j].sprite = targetSprite;
                    uiImages[j].enabled = true;
                }
            }

            RawImage[] rawImages = tr.GetComponentsInChildren<RawImage>(true);
            for (int j = 0; j < rawImages.Length; j++)
            {
                if (rawImages[j] != null && targetSprite.texture != null)
                {
                    rawImages[j].texture = targetSprite.texture;
                    rawImages[j].enabled = true;
                }
            }

            SpriteRenderer[] renderers = tr.GetComponentsInChildren<SpriteRenderer>(true);
            for (int j = 0; j < renderers.Length; j++)
            {
                if (renderers[j] != null)
                {
                    renderers[j].sprite = targetSprite;
                    renderers[j].enabled = true;
                }
            }
        }

        Image[] allImages = UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allImages.Length; i++)
        {
            Image img = allImages[i];
            if (img != null && img.sprite != null &&
                img.sprite.name.StartsWith("BG_", StringComparison.OrdinalIgnoreCase))
            {
                img.sprite = targetSprite;
            }
        }

        SpriteRenderer[] allSrs = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allSrs.Length; i++)
        {
            SpriteRenderer sr = allSrs[i];
            if (sr != null && sr.sprite != null &&
                sr.sprite.name.StartsWith("BG_", StringComparison.OrdinalIgnoreCase))
            {
                sr.sprite = targetSprite;
            }
        }
    }
}
