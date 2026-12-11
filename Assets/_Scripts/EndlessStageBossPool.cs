using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class EndlessStageBossPool : MonoBehaviour
{
    public static EndlessStageBossPool Instance { get; private set; }

    [Header("1. Prefab Boss gốc duy nhất (Dùng chung cho mọi Stage Boss)")]
    [Tooltip("Chỉ cần kéo 1 Prefab Boss cơ bản vào đây, hình ảnh, đạn & background sẽ tự nạp từ các Stage")]
    public GameObject baseBossPrefab;

    [Header("2. Danh sách Boss tự động Import từ thư mục Level")]
    [Tooltip("Đường dẫn thư mục chứa các Stage (mặc định: Assets/Level)")]
    public string stageFolderPath = "Assets/Level";
    [Tooltip("Tự động quét toàn bộ BossData trong thư mục Level")]
    public List<BossData> importedStageBosses = new List<BossData>();

    [Header("3. Tùy chỉnh Background & Endless Mode")]
    [Tooltip("Tự động đổi hình nền (Background) sang nền của Stage Boss đang đánh")]
    public bool changeBackgroundByBossStage = true;
    [Tooltip("Ưu tiên dùng nền Phase Boss (nếu Stage có cấu hình riêng), tắt để dùng nền chung của Stage")]
    public bool preferBossPhaseBackground = true;
    [Tooltip("Sau khi hạ Boss xong, tự trả lại Background gốc của Endless Mode")]
    public bool restoreDefaultBgAfterBossDefeat = true;
    [Tooltip("Không spawn lặp lại con Boss vừa đánh ở Wave trước")]
    public bool avoidConsecutiveDuplicate = true;

    private readonly List<BossData> shuffleBag = new List<BossData>();
    private BossData lastSpawnedBoss;

    private bool hasCapturedInitialBg = false;
    private Sprite initialEndlessSprite;
    private readonly Dictionary<SpriteRenderer, Sprite> initialWorldBgSprites = new Dictionary<SpriteRenderer, Sprite>();
    private readonly Dictionary<Image, Sprite> initialUiBgImages = new Dictionary<Image, Sprite>();

    void Awake()
    {
        Instance = this;
        EnsureBossPoolLoaded();
    }

    void Start()
    {
        CaptureInitialEndlessBackground();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        AutoImportFromLevelFolder();
    }

    [ContextMenu("Quét lại BossData từ thư mục Level")]
    public void AutoImportFromLevelFolder()
    {
        string normalizedFolder = string.IsNullOrWhiteSpace(stageFolderPath)
            ? "Assets/Level"
            : stageFolderPath.Trim().Replace("\\", "/");

        if (!normalizedFolder.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
        {
            normalizedFolder = "Assets/" + normalizedFolder.TrimStart('/');
        }

        string[] searchFolders = AssetDatabase.IsValidFolder(normalizedFolder)
            ? new string[] { normalizedFolder }
            : new string[] { "Assets" };

        string[] guids = AssetDatabase.FindAssets("t:BossData", searchFolders);
        List<BossData> found = new List<BossData>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!AssetDatabase.IsValidFolder(normalizedFolder) &&
                path.IndexOf("/level/", StringComparison.OrdinalIgnoreCase) < 0 &&
                !path.StartsWith("Assets/Level/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            BossData data = AssetDatabase.LoadAssetAtPath<BossData>(path);
            if (data != null && !found.Contains(data))
            {
                found.Add(data);
            }
        }

        found.Sort((a, b) => a.stageNumber.CompareTo(b.stageNumber));

        if (found.Count > 0)
        {
            importedStageBosses = found;
        }
    }
#endif

    public void EnsureBossPoolLoaded()
    {
        importedStageBosses.RemoveAll(b => b == null);

        if (importedStageBosses.Count == 0)
        {
            BossData[] resBosses = Resources.LoadAll<BossData>("");
            for (int i = 0; i < resBosses.Length; i++)
            {
                if (resBosses[i] != null && !importedStageBosses.Contains(resBosses[i]))
                {
                    importedStageBosses.Add(resBosses[i]);
                }
            }
            importedStageBosses.Sort((a, b) => a.stageNumber.CompareTo(b.stageNumber));
        }
    }

    public void CaptureInitialEndlessBackground()
    {
        if (hasCapturedInitialBg) return;

        GameObject bgRoot = GameObject.Find("BG");
        if (bgRoot != null)
        {
            SpriteRenderer[] srs = bgRoot.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i] != null && srs[i].sprite != null)
                {
                    initialWorldBgSprites[srs[i]] = srs[i].sprite;
                    if (initialEndlessSprite == null) initialEndlessSprite = srs[i].sprite;
                }
            }

            Image[] imgs = bgRoot.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < imgs.Length; i++)
            {
                if (imgs[i] != null && imgs[i].sprite != null)
                {
                    initialUiBgImages[imgs[i]] = imgs[i].sprite;
                    if (initialEndlessSprite == null) initialEndlessSprite = imgs[i].sprite;
                }
            }
        }

        if (initialEndlessSprite == null)
        {
            SpriteRenderer[] allSrs = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allSrs.Length; i++)
            {
                if (allSrs[i] == null || allSrs[i].sprite == null) continue;
                string lower = allSrs[i].gameObject.name.ToLowerInvariant();
                if (lower.Contains("bg") || lower.Contains("background"))
                {
                    initialWorldBgSprites[allSrs[i]] = allSrs[i].sprite;
                    if (initialEndlessSprite == null) initialEndlessSprite = allSrs[i].sprite;
                }
            }
        }

        hasCapturedInitialBg = true;
    }

    public void ApplyBackgroundFromStageBoss(BossData data)
    {
        if (!changeBackgroundByBossStage || data == null) return;

        CaptureInitialEndlessBackground();

        Sprite targetBg = data.GetEffectiveBackground(preferBossPhaseBackground);
        if (targetBg == null) targetBg = data.GetEffectiveBackground(false);
        if (targetBg == null) return;

        LevelSessionState.ApplyStageBackground(targetBg);

        foreach (var kvp in initialWorldBgSprites)
        {
            if (kvp.Key != null)
            {
                kvp.Key.sprite = targetBg;
            }
        }

        foreach (var kvp in initialUiBgImages)
        {
            if (kvp.Key != null)
            {
                kvp.Key.sprite = targetBg;
            }
        }
    }

    public void RestoreInitialEndlessBackground()
    {
        if (!changeBackgroundByBossStage || !restoreDefaultBgAfterBossDefeat || !hasCapturedInitialBg) return;

        if (initialEndlessSprite != null)
        {
            LevelSessionState.ApplyStageBackground(initialEndlessSprite);
        }

        foreach (var kvp in initialWorldBgSprites)
        {
            if (kvp.Key != null && kvp.Value != null)
            {
                kvp.Key.sprite = kvp.Value;
            }
        }

        foreach (var kvp in initialUiBgImages)
        {
            if (kvp.Key != null && kvp.Value != null)
            {
                kvp.Key.sprite = kvp.Value;
            }
        }
    }

    public BossData GetRandomStageBoss()
    {
        EnsureBossPoolLoaded();
        if (importedStageBosses.Count == 0) return null;

        if (importedStageBosses.Count == 1)
        {
            lastSpawnedBoss = importedStageBosses[0];
            return lastSpawnedBoss;
        }

        if (shuffleBag.Count == 0)
        {
            shuffleBag.AddRange(importedStageBosses);
            for (int i = shuffleBag.Count - 1; i > 0; i--)
            {
                int randIdx = UnityEngine.Random.Range(0, i + 1);
                BossData temp = shuffleBag[i];
                shuffleBag[i] = shuffleBag[randIdx];
                shuffleBag[randIdx] = temp;
            }

            if (avoidConsecutiveDuplicate && lastSpawnedBoss != null && shuffleBag[0] == lastSpawnedBoss)
            {
                int swapIdx = UnityEngine.Random.Range(1, shuffleBag.Count);
                BossData temp = shuffleBag[0];
                shuffleBag[0] = shuffleBag[swapIdx];
                shuffleBag[swapIdx] = temp;
            }
        }

        BossData picked = shuffleBag[0];
        shuffleBag.RemoveAt(0);
        lastSpawnedBoss = picked;
        return picked;
    }

    public BossController SpawnRandomEndlessBoss(int waveIndex, Vector3 spawnPosition, Spawner ownerSpawner, GameObject fallbackPrefab = null)
    {
        GameObject prefabToUse = baseBossPrefab != null ? baseBossPrefab : fallbackPrefab;
        if (prefabToUse == null)
        {
            Debug.LogWarning("[EndlessStageBossPool] Chưa gán Base Boss Prefab!");
            return null;
        }

        BossData randomStageData = GetRandomStageBoss();
        GameObject bossObj = Instantiate(prefabToUse, spawnPosition, Quaternion.identity);
        BossController bossCtrl = bossObj.GetComponent<BossController>();

        if (bossCtrl != null)
        {
            bossCtrl.spawner = ownerSpawner;
            if (randomStageData != null)
            {
                bossCtrl.ApplyBossData(randomStageData, changeBackgroundByBossStage);
                ApplyBackgroundFromStageBoss(randomStageData);
            }
            bossCtrl.StartBossFight(waveIndex);
        }

        return bossCtrl;
    }
}