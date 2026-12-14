using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using TMPro;

public class Spawner : MonoBehaviour
{
    public static Spawner Instance { get; private set; }

    [Header("Danh sách Prefab Boss (Dùng làm dự phòng nếu chưa bật EndlessStageBossPool)")]
    public List<BossController> bossPrefabs = new List<BossController>();
    public bool randomBossSelection = true;
    public bool avoidSameBossTwice = true;

    [Header("Vị trí Spawn Boss")]
    [Tooltip("Để trống sẽ tự sinh Boss ngoài mép phải 20:9 và ngang mặt đất với Ground_Spawn")]
    public Transform bossSpawnPoint;
    [Tooltip("Tinh chỉnh cao/thấp thêm cho Boss nếu cần")]
    public float bossSpawnOffsetY = 0f;

    [Header("Tham chiếu Prefab Creeps & Vị trí Spawn")]
    public GameObject normalEnemyPrefab;
    public GameObject holdEnemyPrefab;
    public Transform groundSpawnPoint;
    public Transform airSpawnPoint;

    [Header("Tự động căn chỉnh vị trí Spawn cho khung hình 20:9")]
    [Tooltip("Tự động đẩy điểm spawn quái ra ngoài rìa phải màn hình 20:9")]
    public bool autoAdjustSpawnForScreenRatio = true;
    [Tooltip("Khoảng cách nằm ngoài mép phải camera (đơn vị World)")]
    public float rightOffscreenPadding = 1.6f;
    [Tooltip("Tự động căn trục Y của điểm spawn thẳng hàng với vòng tròn HitZone")]
    public bool syncSpawnYWithHitZone = true;

    [Header("Tắt bóng cho Enemy_Tap / quái sinh ra")]
    public bool disableShadowOnSpawnedEnemies = true;

    [Header("Cài đặt Spawn Creeps (Endless)")]
    public bool useAutoGenerate = true;
    [Range(0f, 1f)] public float holdNoteChance = 0.22f;
    [Range(0f, 0.5f)] public float doubleLaneChance = 0.12f;

    [Header("Giới hạn mật độ quái (Chống dày đặc & Drop FPS Mobile)")]
    [Tooltip("Số lượng quái thường tối đa được phép tồn tại cùng lúc trên màn hình")]
    [Range(1, 10)] public int maxActiveEnemiesOnScreen = 4;
    [Tooltip("Thời gian nghỉ cứng tối thiểu (giây) giữa 2 lần spawn, không bao giờ thấp hơn mức này")]
    [Range(0.3f, 2f)] public float hardMinSpawnDelay = 0.55f;
    [Tooltip("Thời gian nghỉ cộng thêm sau khi spawn quái 2 lane cùng lúc")]
    [Range(0f, 1.5f)] public float doubleLaneExtraDelay = 0.35f;

    [Header("Tăng tốc độ di chuyển của quái (Endless Scaling)")]
    public bool enableEndlessSpeedScaling = true;
    [Tooltip("Mức tăng hệ số tốc độ mỗi giây (VD: 0.012 = sau 50 giây quái nhanh hơn +60%)")]
    public float speedIncreasePerSecond = 0.012f;
    [Tooltip("Mức cộng thêm hệ số tốc độ mỗi khi hạ xong 1 Boss sang Wave mới")]
    public float speedIncreasePerWave = 0.12f;
    [Tooltip("Giới hạn trần hệ số tốc độ tối đa (VD: 2.3 = nhanh tối đa gấp 2.3 lần gốc)")]
    public float maxSpeedMultiplier = 2.3f;
    [Tooltip("Tích chọn để cả quái đang chạy trên màn hình cũng tăng tốc tức thì")]
    public bool updateActiveEnemiesRealtime = true;
    [Tooltip("Hiển thị thêm chỉ số tốc độ (SPD x1.25) lên thanh thông báo Wave")]
    public bool showSpeedOnWaveUI = true;

    [Header("Cân bằng nhịp độ & Ngưỡng Combo gọi Boss (Tối đa 60)")]
    public float startDelay = 0.9f;
    public float initialSpawnInterval = 1.05f;
    public float minSpawnInterval = 0.55f;
    public float spawnAccelerationPerWave = 0.05f;
    public float holdNoteExtraDelay = 0.35f;

    [Tooltip("Số Combo cần đạt để gọi Boss đầu tiên (Wave 1)")]
    [Range(5, 60)] public int baseComboToBoss = 15;
    [Tooltip("Số Combo tăng thêm cho mỗi Wave sau khi hạ Boss (VD: 15 -> 25 -> 35 -> 45 -> 55 -> 60)")]
    [Range(1, 30)] public int extraComboPerWave = 10;
    [Tooltip("Trần Combo tối đa để gọi Boss (không vượt quá 60)")]
    [Range(10, 60)] public int maxComboToBoss = 60;
    [Tooltip("Số quái thường tối thiểu cần đánh ở Wave mới trước khi Boss kế tiếp xuất hiện")]
    [Range(0, 20)] public int minCreepsBeforeBoss = 3;

    public int healOnBossDefeat = 1;

    [Header("UI Hiển thị tiến độ Wave")]
    public TextMeshProUGUI levelText;

    public float CurrentEnemySpeedMultiplier { get; private set; } = 1f;
    public int CurrentRequiredCombo => currentComboRequired;
    public bool IsBossWaveActive => isBossWaveActive;

    private int currentWaveIndex = 0;
    private int lastBossPrefabIndex = -1;
    private float currentBaseInterval;
    private int currentComboRequired;
    private int waveStartCombo = 0;
    private int enemiesKilledCount = 0;
    private float spawnTimer;
    private float activeEndlessTime = 0f;
    private float lastUiSpeedDisplayed = 1f;
    private int lastComboDisplayed = -1;
    private bool isSpawning = false;
    private bool isBossWaveActive = false;
    private bool lastWasDoubleLane = false;

    private readonly List<GameObject> activeEnemies = new List<GameObject>();
    private ScoreManager cachedScoreManager;
    private Func<int> comboGetter;
    private GameObject cleanNormalTemplate;
    private GameObject cleanHoldTemplate;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ResolveSpawnPoints();
        AlignSpawnPointsToScreenAndHitZone();
        ResolveScoreManagerComboGetter();
        PrepareCleanEnemyTemplates();

        if (LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null)
        {
            Sprite stageNormalBg = LevelSessionState.CurrentStageData.GetEffectiveBackground(false);
            if (stageNormalBg != null)
            {
                LevelSessionState.ApplyStageBackground(stageNormalBg);
            }
        }

        activeEnemies.Clear();
        currentWaveIndex = 0;
        lastBossPrefabIndex = -1;
        waveStartCombo = 0;
        activeEndlessTime = 0f;
        CurrentEnemySpeedMultiplier = 1f;
        lastUiSpeedDisplayed = 1f;
        lastComboDisplayed = -1;
        spawnTimer = startDelay;
        isSpawning = true;
        isBossWaveActive = false;
        lastWasDoubleLane = false;

        PrepareNextWave(currentWaveIndex);
    }

    private void ResolveSpawnPoints()
    {
        if (groundSpawnPoint == null)
        {
            GameObject gObj = GameObject.Find("Ground_Spawn") ?? GameObject.Find("Spawn_Ground");
            if (gObj != null) groundSpawnPoint = gObj.transform;
        }

        if (airSpawnPoint == null)
        {
            GameObject aObj = GameObject.Find("Air_Spawn") ?? GameObject.Find("Spawn_Air");
            if (aObj != null) airSpawnPoint = aObj.transform;
        }

        if (bossSpawnPoint == null)
        {
            GameObject bObj = GameObject.Find("Boss_Spawn") ?? GameObject.Find("Spawn_Boss");
            if (bObj != null) bossSpawnPoint = bObj.transform;
        }
    }

    private void AlignSpawnPointsToScreenAndHitZone()
    {
        if (syncSpawnYWithHitZone)
        {
            Transform groundHz = null;
            Transform airHz = null;

            GameObject gHzObj = GameObject.Find("HitZone_Ground");
            GameObject aHzObj = GameObject.Find("HitZone_Air");
            if (gHzObj != null) groundHz = gHzObj.transform;
            if (aHzObj != null) airHz = aHzObj.transform;

            if (groundHz == null || airHz == null)
            {
                GameObject hitZoneParent = GameObject.Find("HitZone");
                if (hitZoneParent != null && hitZoneParent.transform.childCount >= 2)
                {
                    Transform c0 = hitZoneParent.transform.GetChild(0);
                    Transform c1 = hitZoneParent.transform.GetChild(1);
                    if (c0.position.y >= c1.position.y)
                    {
                        airHz = c0;
                        groundHz = c1;
                    }
                    else
                    {
                        airHz = c1;
                        groundHz = c0;
                    }
                }
            }

            if (groundSpawnPoint != null && groundHz != null)
            {
                Vector3 pos = groundSpawnPoint.position;
                pos.y = groundHz.position.y;
                groundSpawnPoint.position = pos;
            }

            if (airSpawnPoint != null && airHz != null)
            {
                Vector3 pos = airSpawnPoint.position;
                pos.y = airHz.position.y;
                airSpawnPoint.position = pos;
            }
        }

        if (autoAdjustSpawnForScreenRatio)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                float halfWidth = cam.orthographicSize * cam.aspect;
                float targetRightX = cam.transform.position.x + halfWidth + Mathf.Max(0.5f, rightOffscreenPadding);

                if (groundSpawnPoint != null)
                {
                    Vector3 pos = groundSpawnPoint.position;
                    pos.x = targetRightX;
                    groundSpawnPoint.position = pos;
                }

                if (airSpawnPoint != null)
                {
                    Vector3 pos = airSpawnPoint.position;
                    pos.x = targetRightX;
                    airSpawnPoint.position = pos;
                }
            }
        }
    }

    private void PrepareCleanEnemyTemplates()
    {
        if (!disableShadowOnSpawnedEnemies) return;

        if (normalEnemyPrefab != null && normalEnemyPrefab.GetComponentInChildren<CharacterShadow>(true) != null)
        {
            cleanNormalTemplate = CreateShadowlessTemplate(normalEnemyPrefab, "CleanNormalEnemyTemplate");
        }

        if (holdEnemyPrefab != null && holdEnemyPrefab.GetComponentInChildren<CharacterShadow>(true) != null)
        {
            cleanHoldTemplate = CreateShadowlessTemplate(holdEnemyPrefab, "CleanHoldEnemyTemplate");
        }
    }

    private GameObject CreateShadowlessTemplate(GameObject sourcePrefab, string templateName)
    {
        GameObject template = Instantiate(sourcePrefab, new Vector3(9999f, 9999f, 0f), Quaternion.identity);
        template.name = templateName;

        CharacterShadow[] shadows = template.GetComponentsInChildren<CharacterShadow>(true);
        for (int i = 0; i < shadows.Length; i++)
        {
            if (shadows[i] != null)
            {
                shadows[i].enabled = false;
                Destroy(shadows[i]);
            }
        }

        string prefix = templateName + "_Shadow_";
        GameObject[] rootObjects = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            if (rootObjects[i] != null && rootObjects[i].name.StartsWith(prefix, StringComparison.Ordinal))
            {
                Destroy(rootObjects[i]);
            }
        }

        template.SetActive(false);
        return template;
    }

    void Update()
    {
        if (!isSpawning || !useAutoGenerate) return;
        if (GameFlowManager.Instance != null && !GameFlowManager.Instance.isPlaying) return;
        if (isBossWaveActive) return;

        float dt = Time.deltaTime;
        activeEndlessTime += dt;
        UpdateEndlessSpeedScaling();

        int waveCombo = GetWaveComboProgress();
        if (waveCombo != lastComboDisplayed)
        {
            lastComboDisplayed = waveCombo;
            UpdateWaveUI();
        }

        if (waveCombo >= currentComboRequired && enemiesKilledCount >= minCreepsBeforeBoss)
        {
            SpawnRandomBoss();
            return;
        }

        spawnTimer -= dt;
        if (spawnTimer <= 0f)
        {
            PruneInactiveEnemies();

            if (activeEnemies.Count >= maxActiveEnemiesOnScreen)
            {
                spawnTimer = 0.15f;
                return;
            }

            float extraDelay = SpawnRandomWave();
            float intervalScale = Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(1f, maxSpeedMultiplier, CurrentEnemySpeedMultiplier));
            float rawInterval = currentBaseInterval * intervalScale * UnityEngine.Random.Range(0.88f, 1.12f);

            spawnTimer = Mathf.Max(hardMinSpawnDelay, rawInterval) + extraDelay;
        }
    }

    private void PruneInactiveEnemies()
    {
        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            if (activeEnemies[i] == null || !activeEnemies[i].activeInHierarchy)
            {
                activeEnemies.RemoveAt(i);
            }
        }
    }

    public int CalculateRequiredComboForWave(int waveIdx)
    {
        int cappedMax = Mathf.Clamp(maxComboToBoss, 1, 60);
        int baseVal = Mathf.Clamp(baseComboToBoss, 1, cappedMax);
        int step = Mathf.Max(0, extraComboPerWave);
        return Mathf.Clamp(baseVal + (Mathf.Max(0, waveIdx) * step), 1, cappedMax);
    }

    private int GetWaveComboProgress()
    {
        int liveCombo = GetCurrentPlayerCombo();
        if (liveCombo < waveStartCombo)
        {
            waveStartCombo = liveCombo;
        }
        return Mathf.Max(0, liveCombo - waveStartCombo);
    }

    private void UpdateEndlessSpeedScaling()
    {
        if (!enableEndlessSpeedScaling)
        {
            CurrentEnemySpeedMultiplier = 1f;
            return;
        }

        float timeBonus = activeEndlessTime * speedIncreasePerSecond;
        float waveBonus = currentWaveIndex * speedIncreasePerWave;
        CurrentEnemySpeedMultiplier = Mathf.Clamp(1f + timeBonus + waveBonus, 1f, maxSpeedMultiplier);

        if (showSpeedOnWaveUI && Mathf.Abs(CurrentEnemySpeedMultiplier - lastUiSpeedDisplayed) >= 0.1f)
        {
            lastUiSpeedDisplayed = CurrentEnemySpeedMultiplier;
            UpdateWaveUI();
        }
    }

    private void PrepareNextWave(int waveIdx)
    {
        waveStartCombo = GetCurrentPlayerCombo();
        enemiesKilledCount = 0;
        currentComboRequired = CalculateRequiredComboForWave(waveIdx);
        currentBaseInterval = Mathf.Max(minSpawnInterval, initialSpawnInterval - (waveIdx * spawnAccelerationPerWave));
        lastComboDisplayed = 0;
        lastUiSpeedDisplayed = CurrentEnemySpeedMultiplier;
        UpdateEndlessSpeedScaling();
        UpdateWaveUI();
    }

    public void RegisterEnemyKill()
    {
        PruneInactiveEnemies();

        if (isBossWaveActive) return;

        enemiesKilledCount++;
        int waveCombo = GetWaveComboProgress();
        lastComboDisplayed = waveCombo;
        UpdateWaveUI();

        if (waveCombo >= currentComboRequired && enemiesKilledCount >= minCreepsBeforeBoss)
        {
            SpawnRandomBoss();
        }
    }

    private Vector3 GetBossSpawnPosition()
    {
        if (bossSpawnPoint != null)
        {
            return bossSpawnPoint.position + new Vector3(0f, bossSpawnOffsetY, 0f);
        }

        float spawnX = 13.5f;
        if (autoAdjustSpawnForScreenRatio)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                float halfWidth = cam.orthographicSize * cam.aspect;
                spawnX = Mathf.Max(13.5f, cam.transform.position.x + halfWidth + 2.5f);
            }
        }

        float groundY = groundSpawnPoint != null ? groundSpawnPoint.position.y : -2.2f;
        return new Vector3(spawnX, groundY + bossSpawnOffsetY, 0f);
    }

    private void SpawnRandomBoss()
    {
        Vector3 spawnPos = GetBossSpawnPosition();

        // Ưu tiên tự động import & random Boss + Background từ các Stage trong Endless Mode
        if (!LevelSessionState.IsStageMode && EndlessStageBossPool.Instance != null)
        {
            GameObject fallbackObj = (bossPrefabs != null && bossPrefabs.Count > 0 && bossPrefabs[0] != null)
                ? bossPrefabs[0].gameObject
                : null;

            BossController pooledBoss = EndlessStageBossPool.Instance.SpawnRandomEndlessBoss(
                currentWaveIndex,
                spawnPos,
                this,
                fallbackObj
            );

            if (pooledBoss != null)
            {
                isBossWaveActive = true;
                if (levelText != null)
                {
                    levelText.text = $"WAVE {currentWaveIndex + 1} - BOSS #{currentWaveIndex + 1}!";
                }
                return;
            }
        }

        // Dự phòng dùng danh sách Prefab kéo tay nếu chưa gắn EndlessStageBossPool
        if (bossPrefabs == null || bossPrefabs.Count == 0)
        {
            Debug.LogWarning("Chưa gán Base Boss Prefab vào EndlessStageBossPool hoặc Boss Prefabs trên GameManager!");
            return;
        }

        isBossWaveActive = true;
        if (levelText != null)
        {
            levelText.text = $"WAVE {currentWaveIndex + 1} - BOSS #{currentWaveIndex + 1}!";
        }

        int chosenIndex = 0;
        if (bossPrefabs.Count > 1)
        {
            if (randomBossSelection)
            {
                chosenIndex = UnityEngine.Random.Range(0, bossPrefabs.Count);
                if (avoidSameBossTwice && chosenIndex == lastBossPrefabIndex)
                {
                    chosenIndex = (chosenIndex + UnityEngine.Random.Range(1, bossPrefabs.Count)) % bossPrefabs.Count;
                }
            }
            else
            {
                chosenIndex = currentWaveIndex % bossPrefabs.Count;
            }
        }

        lastBossPrefabIndex = chosenIndex;
        BossController selectedPrefab = bossPrefabs[chosenIndex];

        if (selectedPrefab != null)
        {
            BossController activeBoss = Instantiate(selectedPrefab, spawnPos, Quaternion.identity);
            activeBoss.spawner = this;
            activeBoss.StartBossFight(currentWaveIndex);
        }
    }

    private void UpdateWaveUI()
    {
        if (levelText == null) return;

        int waveCombo = Mathf.Min(GetWaveComboProgress(), currentComboRequired);

        if (showSpeedOnWaveUI && enableEndlessSpeedScaling)
        {
            levelText.text = $"WAVE {currentWaveIndex + 1} | COMBO: {waveCombo}/{currentComboRequired} | SPD x{CurrentEnemySpeedMultiplier:F2}";
        }
        else
        {
            levelText.text = $"WAVE {currentWaveIndex + 1} | COMBO: {waveCombo}/{currentComboRequired}";
        }
    }

    private void ResolveScoreManagerComboGetter()
    {
        cachedScoreManager = ScoreManager.Instance != null
            ? ScoreManager.Instance
            : FindFirstObjectByType<ScoreManager>();

        if (cachedScoreManager == null)
        {
            comboGetter = null;
            return;
        }

        Type t = cachedScoreManager.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        string[] candidateNames = { "CurrentCombo", "Combo", "currentCombo", "combo", "comboCount", "currentStreak" };

        foreach (string name in candidateNames)
        {
            PropertyInfo prop = t.GetProperty(name, flags);
            if (prop != null && prop.PropertyType == typeof(int) && prop.GetGetMethod(true) != null)
            {
                comboGetter = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), cachedScoreManager, prop.GetGetMethod(true));
                return;
            }

            FieldInfo field = t.GetField(name, flags);
            if (field != null && field.FieldType == typeof(int))
            {
                FieldInfo capturedField = field;
                ScoreManager capturedTarget = cachedScoreManager;
                comboGetter = () => (int)capturedField.GetValue(capturedTarget);
                return;
            }
        }

        comboGetter = null;
    }

    private int GetCurrentPlayerCombo()
    {
        if (cachedScoreManager == null || comboGetter == null)
        {
            ResolveScoreManagerComboGetter();
        }
        return comboGetter != null ? comboGetter() : 0;
    }

    private float SpawnRandomWave()
    {
        if (normalEnemyPrefab == null) return 0f;

        bool canSpawnDouble = !lastWasDoubleLane && (activeEnemies.Count + 2 <= maxActiveEnemiesOnScreen);
        if (canSpawnDouble && UnityEngine.Random.value < doubleLaneChance)
        {
            lastWasDoubleLane = true;
            SpawnAtLane(groundSpawnPoint, false);
            SpawnAtLane(airSpawnPoint, false);
            return doubleLaneExtraDelay;
        }

        lastWasDoubleLane = false;
        Transform chosenLane = (UnityEngine.Random.value < 0.5f) ? groundSpawnPoint : airSpawnPoint;
        bool spawnHold = (holdEnemyPrefab != null) && (UnityEngine.Random.value < holdNoteChance);

        SpawnAtLane(chosenLane, spawnHold);

        return spawnHold ? holdNoteExtraDelay : 0f;
    }

    private void SpawnAtLane(Transform spawnPoint, bool isHold)
    {
        if (spawnPoint == null) return;

        GameObject templateToUse = isHold
            ? (cleanHoldTemplate != null ? cleanHoldTemplate : holdEnemyPrefab)
            : (cleanNormalTemplate != null ? cleanNormalTemplate : normalEnemyPrefab);

        if (templateToUse == null) return;

        GameObject enemyObj = Instantiate(templateToUse, spawnPoint.position, Quaternion.identity);
        if (!enemyObj.activeSelf)
        {
            enemyObj.SetActive(true);
        }

        activeEnemies.Add(enemyObj);

        EnemyMovement movement = enemyObj.GetComponent<EnemyMovement>();
        if (movement != null)
        {
            movement.ApplySpeedMultiplier(CurrentEnemySpeedMultiplier, updateActiveEnemiesRealtime);
        }
    }

    public void OnBossDefeated()
    {
        isBossWaveActive = false;
        spawnTimer = 1.0f;

        if (healOnBossDefeat > 0 && PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.Heal(healOnBossDefeat);
        }

        currentWaveIndex++;
        PrepareNextWave(currentWaveIndex);
    }

    public void StopSpawning()
    {
        isSpawning = false;
    }
}
